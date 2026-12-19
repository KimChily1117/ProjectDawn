using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;

namespace Server.Game.Room
{
    public partial class GameRoom
    {
        private static long _nextEncounter = DateTime.UtcNow.Ticks;
        private ClientSession[] _raidRoster;
        private readonly Dictionary<int, SessionBinding> _raidBindings = new Dictionary<int, SessionBinding>();
        private readonly RaidDelta _delta127 = new RaidDelta();
        private RaidCombatSession _raid;
        private bool _raidEnded;
        private Server.Game.Storage.ForestRecording _forestRecording;
#if NET10_0_OR_GREATER
        private Server.Game.Storage.BattleProbe _battleProbe;
#endif
        private long _lastRaidFrameTick = -1;
        // PROJECT RULE: opt-in local telemetry, using the already serialized authoritative snapshot.
        private static readonly bool TraceRaidFrames = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_SNAPSHOTS") == "1";
        private int _traceMaxBytes;
        private long _traceBossHp = -1;
        private long _raidWaitStarted;
        private readonly HashSet<InputKey> _awaitingHost = new HashSet<InputKey>();
        private readonly HostProposalHealth _hostHealth = new HostProposalHealth();
        private int _raidRejectLogs;

        private void LogRaidRejection(string message)
        {
            if (_raidRejectLogs < 32)
            {
                _raidRejectLogs++;
                Console.WriteLine(message);
            }
        }
        // 2026-12-01 Squad mode: one human + three server bots (RaidSquadBots.cs), no rewards. Bots live only in the simulation (no sessions).
        private bool _squad;
        public bool IsSquadPractice => _squad;
        private DnfRaidDemo.CharacterJob[] _squadJobs = Array.Empty<DnfRaidDemo.CharacterJob>();

        public bool UsesRaidCore
        {
            get; private set;
        }
        public int RaidDefinitionId { get; private set; } = RaidCatalog.Bakal;

        public bool ConfigureMatchedRaid(IReadOnlyList<ClientSession> roster, int contentId = RaidCatalog.Bakal)
        {
            lock (_updateGate)
            {
                if (roster == null || roster.Count < 1 || roster.Count > 4 || roster.Any(s => s?.MyPlayer == null
                    || s.RaidProtocolVersion < 1) || roster.Select(s => s.RaidProtocolVersion)
                    .Distinct()
                    .Count() != 1 ||
                    roster.Select(s => s.MyPlayer.Id).Distinct().Count() != roster.Count)
                {
                    throw new InvalidOperationException("Raid requires one to four distinct negotiated participants");
                }

                RaidDefinitionId = RaidCatalog.RequirePlayable(contentId);
                _squad = roster.Count == 1 && roster[0].SquadMode && roster[0].RaidProtocolVersion == 3 && RaidDefinitionId != RaidCatalog.Training;

                if (_squad)
                {
                    _squadJobs = DnfRaidDemo.SquadBots.Composition((DnfRaidDemo.CharacterJob)roster[0].MyPlayer.Info.Job);
                }

                _raidRoster = roster.ToArray();

                if (!InitializeParticipation())
                {
                    return false;
                }

                UsesRaidCore = true;
                _raidWaitStarted = Environment.TickCount64;
                return true;
            }
        }

        private bool IsRaidMember(Server.Game.Object.Player player) => !_raidEnded && player != null &&
            (_raidRoster != null && _raidRoster.Any(s => ReferenceEquals(s.MyPlayer, player)
                && ReferenceEquals(player.Session, s)) || InterfereGuest(player));

        // No shared alliance state or transfers for the steady-state Forest lane.
        private bool IndependentForest => UsesRaidCore && RaidDefinitionId == RaidCatalog.Ergon
            && (_alliance == null || _alliance.SingleParty);

        internal bool IndependentForestBattle => IndependentForest && _raid != null && !_raidEnded && !_raidClearWaiting
            && _raidRoster.All(s => s?.MyPlayer?.Room == this && !s.ConnectionClosed);

        // The socket callback may use an idle lane but never waits behind simulation.
        // Room ownership (including bind/revoke) stays serialized by the same update gate.
        internal void TryProcessForestIngress(RaidCombatSession combat)
        {
            if (!System.Threading.Monitor.TryEnter(_updateGate)) return;
            try
            {
                if (combat != _raid || !IndependentForestBattle || !_raid.Engine.DirectControls) return;
                _raid.Engine.PumpIngress();
                if (!_raid.Engine.IsAborted) DeliverAdmissions();
            }
            finally { System.Threading.Monitor.Exit(_updateGate); }
        }

        // A fight's clock runs from StartRaid on, so a burst of parties must not start one after another in
        // front of the fights that already run: Update only marks the room and RoomManager shares the starts.
        internal bool ForestStartPending { get; private set; }

        internal void StartForestLane()
        {
            if (!ForestStartPending || !System.Threading.Monitor.TryEnter(_updateGate)) return; // still waiting: marked again by the next Update
            try
            {
                ForestStartPending = false;
                if (_raid == null && !_raidEnded && _raidRoster.All(s => s.MyPlayer?.Room == this)) StartRaid();
            }
            finally { System.Threading.Monitor.Exit(_updateGate); }
        }

        private long _forestDue;
        internal void ServiceForestLane()
        {
            if (!IndependentForestBattle || !_raid.Engine.DirectControls) { Update(); return; }
            if (!System.Threading.Monitor.TryEnter(_updateGate)) return;
            try
            {
                _raid.Engine.PumpIngress();
                if (!_raid.Engine.IsAborted) DeliverAdmissions();
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                long period = System.Diagnostics.Stopwatch.Frequency / 60;
                if (_forestDue == 0)
                    _forestDue = now + period * (RoomId % 31) / 31;
                if (now < _forestDue && !_raid.Engine.IsAborted) return;
                // Keep the phase under variable load; simulation itself catches up all elapsed ticks.
                _forestDue += ((now - _forestDue) / period + 1) * period;
                Update();
            }
            finally { System.Threading.Monitor.Exit(_updateGate); }
        }

        private void DeliverAdmissions()
        {
            foreach (var receipt in _raid.Engine.DrainInputReceipts())
            {
                ClientSession sender = null;
                foreach (var member in _raidRoster)
                {
                    var route = member.RaidRoute;
                    if (route != null && route.Combat == _raid && route.Binding.Player == receipt.Input.Key.Player &&
                        route.Binding.Epoch == receipt.Input.Key.Epoch)
                    {
                        sender = member;
                        route.ObserveInput(member, receipt);
                        break;
                    }
                }
                if (receipt.Result != Admission.Admitted && receipt.Result != Admission.Duplicate)
                {
                    var mapping = _raidBindings.TryGetValue(receipt.Input.Key.Player, out var binding)
                        ? binding.CaptureClock(receipt.Input.ClockVersion)
                        : null;
                    LogRaidRejection($"[RAID_INPUT_REJECT] key={receipt.Input.Key} result={receipt.Result} receivedUs={receipt.ReceivedUs} clientUs={receipt.Input.ClientTimeUs} tick={receipt.EffectiveTick} clock={receipt.Input.ClockVersion} fallback={receipt.UsedReceiveTime} mappedAgeUs={(mapping == null ? -1 : receipt.ReceivedUs - receipt.Input.ClientTimeUs - mapping.OffsetUs)} allowanceUs={mapping?.MaxBackdateUs ?? 0} uncertaintyUs={mapping?.UncertaintyUs ?? 0} move={receipt.Input.MoveX},{receipt.Input.MoveY} encounter={_raid.Engine.EncounterId}");
                }

                var i = receipt.Input;

                if (RaidConfirmTrace.Enabled)
                {
                    RaidConfirmTrace.Line(
                        _raid.Engine.EncounterId,
                        $"I,{i.Key.Player},{i.Key.Sequence},{(i.Kind == InputKind.Controls && i.Value != 0 ? 1 : 0)},{i.ClientTimeUs},{receipt.ReceivedUs},{receipt.Result},{receipt.EffectiveTick},{_raid.NowUs},{(receipt.UsedReceiveTime ? 1 : 0)}");
                }

                if (receipt.Result == Admission.Admitted && (i.Kind == InputKind.Attack || i.Kind == InputKind.Controls))
                {
                    _awaitingHost.Add(i.Key);
                }

                var wire = new S_RaidInput
                {
                    Input = new C_RaidInput
                    {
                        Key = ToWire(i.Key),
                        ClientTimeUs = i.ClientTimeUs,
                        ClockVersion = i.ClockVersion,
                        Kind = (int)i.Kind,
                        Value = i.Value,
                        MoveX = i.MoveX,
                        MoveY = i.MoveY,
                        Buttons = i.Buttons
                    },
                    Result = (int)receipt.Result,
                    OriginalResult = (int)receipt.OriginalResult,
                    ReceivedUs = receipt.ReceivedUs,
                    EffectiveTick = receipt.EffectiveTick,
                    UsedReceiveTime = receipt.UsedReceiveTime
                };
                // Server approval replaces host relay. Remote guard prediction still needs button 64.
                if (_raid.Engine.DirectControls && sender != null && (i.Buttons & 64) == 0)
                    sender.Send(wire);
                else Broadcast(wire);
            }

            foreach (var receipt in _raid.Engine.DrainProposalReceipts())
            {
                if (receipt.Result != Admission.Admitted && receipt.Result != Admission.Duplicate)
                {
                    LogRaidRejection($"[RAID_PROPOSAL_REJECT] id={receipt.Proposal.Id} result={receipt.Result} receivedUs={receipt.ReceivedUs} tick={receipt.Proposal.StartTick} actor={receipt.Proposal.Actor} definition={receipt.Proposal.Definition} origin={receipt.Proposal.Origin}");
                }

                if (RaidConfirmTrace.Enabled)
                {
                    var tp = receipt.Proposal;

                    if (tp.Origin.HasValue)
                    {
                        RaidConfirmTrace.Line(
                            _raid.Engine.EncounterId,
                            $"P,{tp.Origin.Value.Player},{tp.Origin.Value.Sequence},{receipt.ReceivedUs},{receipt.Result},{_raid.NowUs}");
                    }
                    else
                    {
                        RaidConfirmTrace.Line(
                            _raid.Engine.EncounterId,
                            $"B,{tp.StartTick},{tp.Definition},{receipt.ReceivedUs},{receipt.Result},{_raid.NowUs}");
                    }
                }

                Broadcast(new S_RaidProposalResult
                {
                    Encounter = _raid.Engine.EncounterId,
                    Sequence = receipt.Proposal.Sequence,
                    Result = (int)receipt.Result
                });
            }
        }

        private void UpdateRaid()
        {
            if (!UsesRaidCore || _raidEnded)
            {
                return;
            }

            PublishAllianceProgress();

            if (UpdateRaidLifecycle())
            {
                return;
            }

            if (_raid == null)
            {
                if (_raidRoster.Any(s => s.MyPlayer?.Room != this))
                {
                    if (Environment.TickCount64 - _raidWaitStarted > 30000)
                    {
                        EndRaid("SceneReadyTimeout");
                    }

                    return;
                }

                if (_enemys.Count != 1)
                {
                    EndRaid("BossRosterInvalid");
                    return;
                }

                if (RoomManager.ForestWorkers > 1 && IndependentForest)
                {
                    ForestStartPending = true;
                    return;
                }

                StartRaid();
            }

            foreach (var session in _raidRoster)
            {
                if (InterfereRoute(session))
                {
                    session.RaidRoute.PollClock(session);
                }
            }

            PollInterfereGuestClocks();
            long pumpStartUs = RaidConfirmTrace.Enabled ? _raid.NowUs : 0;
            _raid.UpdateOnRoomThread();

            if (RaidConfirmTrace.Enabled)
            {
                RaidConfirmTrace.Line(
                    _raid.Engine.EncounterId,
                    $"U,{pumpStartUs},{_raid.NowUs - pumpStartUs},{_raid.Engine.ServerApprovedInputs}");
            }

            if (_raid.Engine.IsAborted)
            {
                EndRaid(_raid.Engine.AbortReason);
                return;
            }

            DeliverAdmissions();

            var events = _raid.DrainFinalEventsOnRoomThread();

            foreach (var e in events)
            {
                RecordRaidContribution(e);

                if (RaidConfirmTrace.Enabled && e.Kind.StartsWith("Content", StringComparison.Ordinal))
                {
                    RaidConfirmTrace.Line(
                        _raid.Engine.EncounterId,
                        $"E,{e.Sequence},{e.EvaluatedTick},{e.Kind},{e.Target},{e.Damage},{e.HpAfter}");
                }

                if (e.Kind == "ContentNabelClearQteInput")
                {
                    Console.WriteLine($"[QTE_RECV] tick={e.EvaluatedTick} fighter={e.Target} phase={e.Damage / 10} x={(e.Damage % 10 & 1) != 0} space={(e.Damage % 10 & 2) != 0}"); // 2026-11-21 Nabel QTE input diagnostics
                }

                if (!e.Origin.HasValue)
                {
                    continue;
                }

                if (e.Kind == "ActionCommitted" && _awaitingHost.Remove(e.Origin.Value))
                {
                    _hostHealth.Progress(e.EvaluatedTick * _raid.TickUs);
                }
                else if ((e.Kind == "InputRejected" || e.Kind == "ActionRejected") && _awaitingHost.Remove(e.Origin.Value))
                {
                    _hostHealth.Omitted();
                }
            }

            if (_raid.Engine.FinalizedThroughTick == _lastRaidFrameTick && events.Length == 0) return;
            var state = _raid.Engine.DirectControls ? _raid.Engine.OwnerFinal : _raid.Engine.FinalSnapshot;

            if (state.Content != null)
            {
                _setLog.Log(state.Content.Simulation); // 2026-11-20 [SET_*] server log lines (set options)
            }

            if (state.Content != null)
            {
                ObserveForestPhase(state.Content.Simulation);
                LogRaidProgress(state.Content.Simulation); // 2026-11-20 [RAID_PROGRESS] whole-raid time per segment (playtime)
            }

            _lastRaidFrameTick = state.Tick;

            if (RaidConfirmTrace.Enabled)
            {
                RaidConfirmTrace.Line(
                    _raid.Engine.EncounterId,
                    $"F,{state.Tick},{_raid.NowUs},{_raid.Engine.EarlyFinalizedTicks},{_raid.Engine.CurrentTick},{(state.Content != null ? state.Content.Simulation.SelectionOrdinal : -1)},{(state.Content != null && state.Content.ServerPatterns ? 1 : 0)},{_raid.Engine.LateInputsRetimed}");
            }

            var frame = new S_RaidFrame
            {
                Encounter = _raid.Engine.EncounterId,
                FinalizedTick = state.Tick,
                ServerTimeUs = _raid.NowUs
            };

            foreach (var fighter in state.Fighters.Values.OrderBy(f => f.Id))
            {
                frame.Fighters.Add(ToWire(fighter));

                if (_players.TryGetValue(fighter.Id, out var player))
                {
                    player.ApplyRaidState(fighter.Hp, fighter.MaxHp, fighter.X / 1000f);
                }

                if (_enemys.TryGetValue(fighter.Id, out var enemy))
                {
                    enemy.ApplyRaidState(fighter.Hp, fighter.MaxHp, fighter.X / 1000f);
                }
            }

            var wireEvents = events.Select(e => new RaidEvent
            {
                Sequence = e.Sequence,
                EvaluatedTick = e.EvaluatedTick,
                Kind = e.Kind,
                Key = e.Key,
                Origin = e.Origin.HasValue ? ToWire(e.Origin.Value) : null,
                Target = e.Target,
                Damage = e.Damage,
                HpAfter = e.HpAfter
            }).ToArray();

            if (state.Content != null)
            {
                byte[] encoded;
                if (state.Content.Simulation.IsErgon && _raidRoster.All(s=>s != null && s.RaidDelta127))
                    encoded = _delta127.Encode(state.Content.Simulation,state.Tick,false,out _,_raidRoster.All(s=>s.BlockDelta));
                else
                {
                    _delta127.Reset();
                    encoded = RaidSnapshotCodec.Encode(state.Content.Simulation);
                }
                frame.Content = Google.Protobuf.ByteString.CopyFrom(encoded);
                _forestRecording?.Observe(state.Content.Simulation, state.Tick);
#if NET10_0_OR_GREATER
                _battleProbe?.Observe(state.Content.Simulation,encoded.Length);
#endif
                if (TraceRaidFrames)
                {
                    var sim = state.Content.Simulation;
                    if (frame.Content.Length > _traceMaxBytes || _traceBossHp != sim.Boss.Hp || sim.TickIndex % 60 == 0)
                    {
                        _traceBossHp = sim.Boss.Hp;
                        _traceMaxBytes = Math.Max(_traceMaxBytes, frame.Content.Length);
                        Console.WriteLine($"[QA_SNAPSHOT] content={sim.ContentId} tick={sim.TickIndex} members={sim.Players.Count} p3={sim.ErgonPhase3} hp={_traceBossHp}/{sim.Boss.MaxHp} bytes={frame.Content.Length} max={_traceMaxBytes}");
                    }
                }
            }

            // Keep packets inside the transport's ushort frame limit. 2026-11-20 (FrameCapacityExceeded, Research/FRAME-CAPACITY-FIX-20261120.md):
            //  committed events that do not fit go ahead in events-only S_RaidFrames of the same FinalizedTick (no fighters / content / preview;
            //  the client applies their events in Sequence order and keeps its Latest frame); the last packet carries the rest + fighters +
            //  content, so the snapshot is applied once, after all of its events. Only a frame whose state alone cannot fit still ends the raid.
            if (!SendRaidFrame(frame, wireEvents))
            {
                return;
            }

            if (state.Content != null)
            {
                if (!_raid.Engine.ServerDrivenForest)
                {
                var preview = _raid.Engine.PreviewSnapshot.Content.Simulation;
                var plan = new S_RaidFrame
                {
                    Encounter = frame.Encounter,
                    FinalizedTick = frame.FinalizedTick,
                    ServerTimeUs = frame.ServerTimeUs,
                    Preview = Google.Protobuf.ByteString.CopyFrom(RaidSnapshotCodec.Encode(preview))
                };

                if (plan.CalculateSize() > RaidFrameLimit)
                {
                    Console.WriteLine($"[RAID_FRAME_CAPACITY] tick={plan.FinalizedTick} preview={plan.Preview.Length} limit={RaidFrameLimit}");
                    EndRaid("PreviewCapacityExceeded");
                    return;
                }

                _raidRoster[0].Send(plan);
                }

                if (events.Any(e => e.Kind == "ContentPatternMissing" || e.Kind == "ContentRoomPatternMissing"))
                {
                    EndRaid("HostPatternProposalMissing");
                    return;
                }

                if (state.Content.Simulation.Mode == DnfRaidDemo.EncounterMode.Defeat)
                {
                    EndRaid("Defeat");
                    return;
                }
            }

            // 2026-12-06 12p 꿈의 간섭: while the host seat (slot 0) is in another party's room nobody here can propose; the room is kept alive
            //  (KeepAliveForInterfere) and the silence clock restarts at every frame, so the host's return is not judged by the time it was away.
            if (InterfereAway(0))
            {
                _hostHealth.Progress(state.Tick * _raid.TickUs);
            }

            if (_hostHealth.Failed(state.Tick * _raid.TickUs))
            {
                EndRaid("HostProposalOmissions");
                return;
            }

            // A content boss may have zero HP during an authoritative phase transition.
            // Only final content victory may start rewards; legacy encounters retain HP clearing.
            if (state.Content != null ? state.Content.Simulation.Mode == DnfRaidDemo.EncounterMode.Victory
                : state.Fighters.Values.Where(f => f.IsBoss).All(f => f.Hp <= 0))
            {
                BeginRaidClear();
            }
        }

        // Everything from the saved equipment to S_RaidStart. Touches this room, its roster and locked caches only.
        private void StartRaid()
        {
            bool content = _raidRoster[0].RaidProtocolVersion == 3;
            var interfereSeats = InterfereGuestSeats(content); // 2026-12-06 Nabel 꿈의 간섭: the other parties' seats (empty otherwise)
            var timing = content ? RaidContentRules.Timing() : IntegrationRules.Timing();
            var initial = new CombatState();

            foreach (var player in _players.Values)
            {
                initial.Fighters.Add(player.Id, new FighterState
                {
                    Id = player.Id,
                    X = 0,
                    Hp = (int)player.HP,
                    MaxHp = (int)player.MaxHP
                });
            }

            var boss = _enemys.Values.Single();

            for (int b = 0; b < _squadJobs.Length; b++)
            {
                initial.Fighters.Add(
                    DnfRaidDemo.SquadBots.BotId(b),
                    new FighterState { Id = DnfRaidDemo.SquadBots.BotId(b), X = 0, Hp = 1000, MaxHp = 1000 });
            }

            foreach (var seat in interfereSeats)
            {
                initial.Fighters.Add(seat.PlayerId, new FighterState { Id = seat.PlayerId, X = 0, Hp = 0, MaxHp = 1000 });
            }

            initial.Fighters.Add(boss.Id, new FighterState
            {
                Id = boss.Id,
                IsBoss = true,
                X = -2000,
                Hp = (int)boss.HP,
                MaxHp = (int)boss.MaxHP
            });

            if (content)
            {
                initial.Content = new RaidContentState(
                    _raidRoster.Select(s => s.MyPlayer.Id)
                        .Concat(Enumerable.Range(0, _squadJobs.Length).Select(DnfRaidDemo.SquadBots.BotId))
                        .Concat(interfereSeats.Select(g => g.PlayerId))
                        .ToArray(),
                    boss.Id,
                    playIntro: true,
                    contentId: RaidDefinitionId,
                    bakalPrelude: true);
                initial.Content.Simulation.PcLoadout = true; // v140 a later restart re-applies the PC equipment numbers
                initial.Content.Simulation.ConfigureJobs(_raidRoster.Select(s => (DnfRaidDemo.CharacterJob)s.MyPlayer.Info.Job)
                    .Concat(_squadJobs)
                    .Concat(interfereSeats.Select(g => (DnfRaidDemo.CharacterJob)g.Job))
                    .ToArray());

                for (int b = 0; b < _squadJobs.Length; b++)
                {
                    initial.Content.BotMask |= 1 << (_raidRoster.Length + b);
                }

                // PC equipment round 2: each fighter's equipped set token and PC weapon (RaidPcLoadout; 0 / unknown = the job default)
                var qaSets = SetQa.Assign(_raidRoster.Select(s => (DnfRaidDemo.CharacterJob)s.MyPlayer.Info.Job)
                    .ToArray()); // 2026-11-20 QA only (PROJECT_DAWN_QA_SETS), default off
                var loadSets = _raidRoster.Select((s, i) => qaSets != null && qaSets[i] != 0
                    ? qaSets[i]
                    : Server.Game.Object.PcLoadoutItems.EquippedSet(s.MyPlayer))
                    .ToArray();
                var loadWeapons = _raidRoster.Select((s, i) => qaSets != null && qaSets[i] != 0
                    ? DnfRaidDemo.RaidPcLoadout.SetWeapon(
                        (DnfRaidDemo.CharacterJob)s.MyPlayer.Info.Job,
                        DnfRaidDemo.RaidPcLoadout.SetById(qaSets[i]))
                    : Server.Game.Object.PcLoadoutItems.EquippedWeapon(s.MyPlayer))
                    .ToArray();

                if (qaSets != null)
                {
                    Console.WriteLine("[SET_QA] sets=" + string.Join(",", loadSets) + " weapons=" + string.Join(
                        ",",
                        loadWeapons) + " procAlways=" + SetQa.ProcAlways);
                }

                initial.Content.Simulation.ConfigureLoadouts(
                    loadSets.Concat(new int[_squadJobs.Length]).Concat(interfereSeats.Select(g => g.Set)).ToArray(),
                    loadWeapons.Concat(new int[_squadJobs.Length]).Concat(interfereSeats.Select(g => g.Weapon)).ToArray());
            }

            if (content)
            {
                var elements = Server.Game.Object.WeaponElementEnchant.PartyElements(
                    _raidRoster.Select(s => s.MyPlayer.PlayerDbId).ToArray());
                for (int slot = 0; slot < _raidRoster.Length; slot++)
                {
                    var owner = _raidRoster[slot].MyPlayer;
                    owner.RefreshAdditionalStat();
                    var fighter = initial.Content.Simulation.Players[slot];
                    fighter.Look = owner.Info.Appearance;
                    fighter.Name = owner.Info.Name;
                    fighter.PhysicalAttack = owner.PhysicalAttack;
                    fighter.MoveSpeedScale = owner.MoveSpeedScale;
                    fighter.AttackSpeedScale = owner.AttackSpeedScale;
                    fighter.EquipmentDefence = owner.ArmorDefence;

                    // v140 (user 2026-11-12 "장비까지 다 가지고오자"): a job with an original PC equipment set fights with its numbers
                    //  (RaidPcLoadout), supplemented by equipped farm items and weapon reinforcement.
                    foreach (var item in owner.Inven.Items.Values)
                    {
                        if (item.Equipped)
                        {
                            fighter.FarmGear.Include(item.TemplateId, item.Info.Reinforcement);
                        }
                    }

                    DnfRaidDemo.RaidPcLoadout.Apply(fighter);
                    BeginRaidCubes(slot, owner, fighter); // 2026-12-11 무색 큐브 조각 carried
                    fighter.ElEnchant = elements[slot]; // 2026-12-11 속성부여
                    Console.WriteLine("[PC_LOADOUT] Player=" + owner.Id + " Job=" + fighter.Job + " Set=" + fighter.PcSetId + " Weapon=" + fighter.PcWeaponId + " Damage=" + fighter.PcDamageFactor.ToString("0.0000") + " Tiers=" + fighter.PcSetTiers + " AttackTermPoints=" + (DnfRaidDemo.RaidPcLoadout.AttackTerm(
                        null,
                        fighter) * DnfRaidDemo.RaidSkillRates.OriginalPerSim).ToString("0")); // 2026-11-20 original-% damage: weapon x (1 + stat / 250)
                                                                                              // A fresh encounter must not advertise dead HP from the previous raid.
                    initial.Fighters[owner.Id].Hp = (int)fighter.Hp;
                    initial.Fighters[owner.Id].MaxHp = (int)fighter.MaxHp;
                }
            }

            if (content)
            {
                for (int b = 0; b < _squadJobs.Length; b++)
                { // Squad bots: job default set / weapon (0 = default), original names, no look of their own
                    var bot = initial.Content.Simulation.Players[_raidRoster.Length + b];
                    bot.Name = DnfRaidDemo.SquadBots.BotName(_squadJobs[b]);
                    bot.Look = "";
                    DnfRaidDemo.RaidPcLoadout.Apply(bot);
                    initial.Fighters[DnfRaidDemo.SquadBots.BotId(b)].Hp = (int)bot.Hp;
                    initial.Fighters[DnfRaidDemo.SquadBots.BotId(b)].MaxHp = (int)bot.MaxHp;
                    Console.WriteLine("[SQUAD_BOT] slot=" + (_raidRoster.Length + b) + " job=" + bot.Job + " set=" + bot.PcSetId + " weapon=" + bot.PcWeaponId);
                }
            }

            if (content)
            {
                ConfigureInterfereSeats(initial, interfereSeats);
            }

            bool continued = content && BeginForestPhase(initial.Content);

            if (content)
            {
                initial.Fighters[boss.Id].Hp = (int)initial.Content.Simulation.Boss.Hp;
                initial.Fighters[boss.Id].MaxHp = (int)initial.Content.Simulation.Boss.MaxHp;
            }

            long encounter = Interlocked.Increment(ref _nextEncounter);
            _raid = new RaidCombatSession(
                encounter,
                _raidRoster[0].MyPlayer.Id,
                1,
                timing,
                content ? RaidContentRules.Create() : IntegrationRules.Create(),
                initial);
            _alliance?.Bind(_allianceParty, RoomId, encounter);
            byte[] opening = content ? RaidSnapshotCodec.Encode(initial.Content.Simulation) : null;
            if (content && initial.Content.Simulation.IsErgon && !initial.Content.Simulation.PracticeInvulnerable)
            {
                _forestRecording = continued ? null : Server.Game.Storage.ForestRecording.Start(
                    _raidRoster.Select(p => p.MyPlayer.Info.Name).ToArray(), _squad, _raid.Engine);
#if NET10_0_OR_GREATER
                if (Server.Game.Storage.CombatLog.Enabled && !initial.Content.Simulation.PracticeInvulnerable)
                {
                    _battleProbe = new Server.Game.Storage.BattleProbe(_squad);
                    _battleProbe.Observe(initial.Content.Simulation,opening.Length);
                }
#endif
            }

            foreach (var session in _raidRoster)
            {
                // Start with receive-time fallback; only server-issued measured leases enable backdating.
                var binding = new SessionBinding(session.MyPlayer.Id, 1, 1, 0, false);
                _raidBindings.Add(binding.Player, binding);
                _raid.BindAuthenticatedParticipant(binding);
            }

            foreach (var session in _raidRoster)
            {
                session.RaidRoute = new RaidIngress(
                    this,
                    _raid,
                    _raidBindings[session.MyPlayer.Id],
                    session.RaidClockSync)
                {
                    HostRosterSize = Math.Max(4, _raidRoster.Length + interfereSeats.Length)
                };
                var start = new S_RaidStart
                {
                    Alliance = _alliance?.Snapshot(),
                    PartyIndex = _allianceParty,
                    RaidContentId = RaidDefinitionId,
                    Version = content ? 3 : 1,
                    Encounter = encounter,
                    Self = session.MyPlayer.Id,
                    Host = _raid.Engine.HostPlayer,
                    HostEpoch = 1,
                    ClockVersion = 1,
                    ReceiveTimeOnly = true,
                    ClockSync = session.RaidClockSync, ServerControls = _raid.Engine.DirectControls,
                    TickUs = timing.TickUs,
                    InputGraceUs = timing.InputGraceUs,
                    ProposalGraceUs = timing.ProposalGraceUs,
                    FinalizationDelayUs = timing.FinalizationDelayUs,
                    Ruleset = content ? RaidContentRules.Id : IntegrationRules.Id
                };

                if (content)
                {
                    start.Content = Google.Protobuf.ByteString.CopyFrom(opening);
                    start.PlayerSlots.AddRange(initial.Content.PlayerIds);
                }

                start.Fighters.AddRange(initial.Fighters.Values.OrderBy(f => f.Id).Select(ToWire));
                session.Send(start);
            }

            Console.WriteLine($"[RAID_CORE] Started Encounter={encounter} Room={RoomId} Host={_raid.Engine.HostPlayer} Players={_raidRoster.Length}");
            {
                var policy = RaidContentRules.Timing();
                Console.WriteLine($"[RAID_SWITCHES] earlyFinal={policy.EarlyFinalization} hostSelfApproval={policy.HostSelfApproval} serverInputApproval={policy.ServerInputApproval} serverPatterns={RaidContentRules.ServerPatterns()} lateInputRetimeUs={policy.LateInputRetimeUs}");
            }
        }

        public const int RaidFrameLimit = 60000;
        long _raidProgressKey = long.MinValue;

        // 2026-11-20 (user "레이드 전체를 즐기는데 4~5분정도로 단축"): one line whenever the raid's segment changes (boss stage / phase, battlefield,
        //  corridor, prelude room, cinematic, untargetable, boss alive), so a real run's time per segment can be read from server.log.
        private void LogRaidProgress(DnfRaidDemo.RaidSimulation sim)
        {
            long key = sim.NabelStage | (long)sim.NabelBossPhase << 4 | (long)(sim.NabelLocation + 1 & 0xff) << 8 | (sim.NabelCorridor
                ? 1L
                : 0) << 16 | (sim.BakalPrelude ? 1L : 0) << 17
                | (long)(sim.BakalPreludeRoom & 0xf) << 18 | (sim.CinematicActive ? 1L : 0) << 22 | (sim.BossUntargetable
                    ? 1L
                    : 0) << 23 | (sim.Boss.Hp > 0 ? 1L : 0) << 24
                | (long)(sim.Boss.Phase & 0xf) << 25 | (long)sim.Mode << 29 | (sim.BakalGateOpen ? 1L : 0) << 33 | (sim.NabelCorridor
                    && sim.NabelObjectives.Exists(o => o.Active && o.Kind == DnfRaidDemo.NabelObjectiveKind.CorridorMob)
                    ? 1L
                    : 0) << 34;
            // 2026-11-20 relief drone / raid buffs / retreats in the same line (RaidSimulation.RaidBuffs.cs)
            key ^= (long)(sim.ReliefTotalSpawns & 0xf) << 35 ^ (long)(sim.ReliefKills & 0xf) << 39 ^ (long)(sim.RaidBuffUses & 0xfffff) << 43 ^ (long)(sim.NabelRetreatCount & 0xf) << 59;
            // 2026-11-20 Bakal route / Skasa / HP lock / commander buffs (RaidSimulation.BakalRoute.cs, .Skasa.cs)
            key ^= (long)(sim.BakalLocation & 0x3) << 1 ^ (long)(sim.BakalSubRoom & 0x3) << 5 ^ (long)(sim.DragonAction & 0x7) << 9 ^ (sim.SkasaDead
                ? 1L
                : 0) << 12
                ^ (sim.BakalHpLocked ? 1L : 0) << 13 ^ (long)(sim.BakalBuffUses & 0xff) << 50 ^ (long)(sim.DragonBreaks & 0x3) << 61
                ^ (long)(sim.BakalDragon & 0x3) << 14 ^ (long)(sim.DragonDeadMask & 0x7) << 16 ^ (long)(sim.BakalRetreatCount & 0xf) << 19 ^ (sim.BakalRetreatLocked
                    ? 1L
                    : 0) << 23; // round 10 dragons / round 15 retreat
            key ^= (long)(sim.DragonAction >> 3 & 0x1) << 24 ^ (sim.BakalAccelActive
                ? 1L
                : 0) << 25 ^ (long)(sim.BakalAccelCount & 0xf) << 26 ^ (long)(sim.BakalRoadRoomMask & 0xf) << 30 ^ (long)(sim.DragonSub & 0x7) << 40; // round 19 / round 20 gimmick stages Skasa dive / 공략 가속 / walked road rooms
            if (key == _raidProgressKey)
            {
                return;
            }

            _raidProgressKey = key;
            Console.WriteLine($"[RAID_PROGRESS] tick={sim.TickIndex} s={sim.TickIndex / 60.0:F1} content={sim.ContentId} stage={sim.NabelStage} phase={sim.NabelBossPhase} bossPhase={sim.Boss.Phase} loc={sim.NabelLocation} corridor={sim.NabelCorridor} mobs={(key >> 34 & 1)} prelude={sim.BakalPrelude} room={sim.BakalPreludeRoom} gate={sim.BakalGateOpen} cinematic={sim.CinematicActive} untargetable={sim.BossUntargetable} bossHp={sim.Boss.Hp:F0}/{sim.Boss.MaxHp:F0} mode={sim.Mode} drones={sim.ReliefTotalSpawns} droneKills={sim.ReliefKills} reliefBuff={(sim.ReliefBuffActive ? 1 : 0)} raidBuffUses={sim.RaidBuffUses:x5} raidBuffStacks={sim.RaidBuffStacks:x5} retreats={sim.NabelRetreatCount} bakalLoc={sim.BakalLocation} sub={sim.BakalSubRoom} dragon={sim.BakalDragon} dragonAct={sim.DragonAction} dragonsDead={sim.DragonDeadMask} skasaDead={sim.SkasaDead} dragonBreaks={sim.DragonBreaks} bakalRetreats={sim.BakalRetreatCount} retreatLock={sim.BakalRetreatLockSeconds:F1} hpLock={(sim.BakalHpLocked ? 1 : 0)} lockGrade={sim.BakalLockGrade} bakalHp={sim.BakalHpFraction:F3} tickets={sim.BakalBuffTickets:x5} buffUses={sim.BakalBuffUses} lastBuff={sim.BakalBuffLastUse} grant={sim.BakalBuffGrantA}/{sim.BakalBuffGrantB} accel={(sim.BakalAccelActive ? 1 : 0)} accelCount={sim.BakalAccelCount} accelKind={sim.BakalAccelLastKind} skasaDives={sim.SkasaDives} markEvades={sim.SkasaMarkEvades} markHits={sim.SkasaMarkHits} roadMask={sim.BakalRoadRoomMask} hismarKoFails={sim.HismarKoFails} spirazziBreaths={sim.SpirazziBreaths} breathEvades={sim.SpirazziBreathEvades} elapsed={sim.Elapsed:F1}/{sim.TimeLimit:F0}");
        }
        int _raidSplitFrames; // events-only packets sent so far (log)
        // Sends one finalized frame, splitting its committed events over events-only packets when the whole would exceed RaidFrameLimit.
        private bool SendRaidFrame(S_RaidFrame frame, RaidEvent[] wireEvents)
        {
            var chunks = RaidFrameSplitter.Split(frame, wireEvents, RaidFrameLimit, out var composition);

            if (chunks == null)
            {
                Console.WriteLine($"[RAID_FRAME_CAPACITY] {composition}");
                EndRaid("FrameCapacityExceeded");
                return false;
            }

            if (chunks.Count > 1)
            {
                _raidSplitFrames += chunks.Count - 1;

                if (_raidSplitFrames <= 20 || _raidSplitFrames % 100 == 0)
                {
                    Console.WriteLine($"[RAID_FRAME_SPLIT] packets={chunks.Count} totalSplit={_raidSplitFrames} {composition}");
                }
            }

            foreach (var chunk in chunks)
            {
                // These bytes are immutable. Each socket tracks partial sends independently.
                var payload = Google.Protobuf.MessageExtensions.ToByteArray(chunk);
                var packet = new byte[payload.Length + 4];
                BitConverter.TryWriteBytes(packet.AsSpan(),checked((ushort)packet.Length));
                BitConverter.TryWriteBytes(packet.AsSpan(2),(ushort)MsgId.SRaidFrame);
                payload.CopyTo(packet,4);
                foreach (var p in _players.Values) p.Session.Send(new ArraySegment<byte>(packet));
            }

            return true;
        }

        private RaidFighter ToWire(FighterState f) => new RaidFighter
        {
            Id = f.Id,
            X = f.X,
            Hp = f.Hp,
            MaxHp = f.MaxHp,
            JumpHeight = f.JumpHeight,
            IsBoss = f.IsBoss,
            Epoch = _raidBindings.TryGetValue(f.Id, out var b) ? b.Epoch : 0
        };

        private static RaidInputKey ToWire(InputKey k) => new RaidInputKey
        {
            Encounter = k.Encounter,
            Player = k.Player,
            Epoch = k.Epoch,
            Sequence = k.Sequence
        };

        // Called on the room queue; an interrupted validation run never grants rewards.
        internal void OnRaidDisconnected(ClientSession session)
        {
            session.RaidRoute = null;
            int slot = Array.IndexOf(_raidRoster, session);

            if (_raidEnded)
            {
                return;
            }

            if (InterfereDisconnected(session))
            {
                return; // 2026-12-06 Nabel 꿈의 간섭: guest seats / seats away (GameRoom_Interfere.cs)
            }

            for (int i = 0; i < _raidResuming.Length; i++)
            {
                if (_raidResuming[i] == session)
                {
                    _raidResuming[i] = null;
                    session.ClearPendingTransfer();
                    session.RaidResumePending = false;
                    return;
                }
            }

            if (slot < 0)
            {
                return;
            }

            if (_raidClearWaiting)
            {
                return; // Eligibility was frozen when the server finalized the clear.
            }

            if (_raid == null || slot == 0)
            {
                EndRaid("HostDisconnected");
                return;
            }

            _participation.Disconnect(slot, session.DisconnectedAtMs);
            _raid.Engine.Revoke(_raidPlayers[slot].Id);
            _raid.Engine.SetPresence(_raidPlayers[slot].Id, false, false);
        }

        public void RequestRaidReturn(ClientSession session, long encounter)
        {
            int slot = Array.IndexOf(_raidRoster, session);

            if (_raidEnded || _raid == null || slot < 0 || session.MyPlayer?.Room != this || _raid.Engine.EncounterId != encounter)
            {
                return;
            }

            if (_raidClearWaiting)
            {
                if (_raidRewardSaved && _clearCinemaReleased)
                {
                    ReturnClearedParticipant(slot);
                }

                return;
            }

            if (slot == 0)
            {
                EndRaid("PartyReturn_NoRewards");
                return;
            }

            if (_participation.Leave(slot))
            {
                RemoveRaidParticipant(slot);
                session.Send(new S_RaidEnded { Encounter = encounter, Reason = "VoluntaryLeave" });
                RoomTransferService.Instance.StartRaidReturnToTownTransfer(this, new[] { session });
            }
        }

        private void EndRaid(string reason)
        {
            if (_raidEnded)
            {
                return;
            }

            _raidEnded = true;
            _forestRecording?.Abort();
            _forestRecording = null;
#if NET10_0_OR_GREATER
            _battleProbe?.End(reason);
            _battleProbe = null;
#endif
            InterfereHostEnding(reason);

            for (int c = 0; c < _raidCubeStart.Length; c++)
            {
                SettleRaidCubes(c); // 2026-12-11 무색 큐브 조각 used in the raid
            }

            if (!_raidClearWaiting)
            {
                _alliance?.Finish(_allianceParty, RoomId, false);
            }

            var endedState = _raid?.Engine.FinalSnapshot;
            Console.WriteLine($"[RAID_ENDED] encounter={_raid?.Engine.EncounterId ?? 0} room={RoomId} reason={reason} tick={endedState?.Tick ?? 0} hostMissing={_hostHealth.Missing} lastHostProgressUs={_hostHealth.LastProgressUs}");
            _raid?.AbortOnRoomThread(reason);
            State = "RaidEnded";

            foreach (var session in _raidRoster.Where((s, i) => !_raidResultsReturned[i]
                && !InterfereAway(i)
                && _participation.Members[i].State != RaidParticipation.Status.Left
                && _participation.Members[i].State != RaidParticipation.Status.Expired))
            {
                RaidResumeRegistry.Remove(session.MyPlayer.PlayerDbId, this);
                session.RaidRoute = null;
                session.Send(new S_RaidEnded { Encounter = _raid?.Engine.EncounterId ?? 0, Reason = reason });
            }

            foreach (var pending in _raidResuming.Where(s => s != null))
            {
                pending.RaidResumePending = false;
                pending.ClearPendingTransfer();
                pending.Send(new S_RaidResume { Status = "EncounterEnded" });
            }

            RoomTransferService.Instance.StartRaidReturnToTownTransfer(
                this,
                _raidRoster.Where((s, i) => !_raidResultsReturned[i]
                    && !InterfereAway(i)
                    && _participation.Members[i].State != RaidParticipation.Status.Left
                    && _participation.Members[i].State != RaidParticipation.Status.Expired)
                    .ToArray());
        }
    }
}
