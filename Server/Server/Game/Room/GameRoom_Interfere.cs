using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;
using Server.Game.Object;

namespace Server.Game.Room
{
    // 2026-12-06 12-player alliance part B: Nabel 꿈의 간섭 room linking (Docs/architecture/alliance-12p-20261206.md section 3).
    //  ORIGINAL mode (default, section 3-1e): no seat moves -- the confirm schedules this party's own entry (ScheduleInterfereEntry) and
    //  ExchangeNabelShare shares the boss HP. Everything about seats / guests below is the JOINT mode (PROJECT_DAWN_INTERFERE_JOINT=1).
    //  Every Nabel alliance room simulates twelve seats: its own party first (slots 0..n-1, unchanged 4-player behaviour), the other
    //  parties' members after it, Away (RaidSimulation.Interfere.cs). Entering another party's dungeon moves the WHOLE connected party:
    //   home room  : seat away at the next unreplayed tick (EncounterEngine.ScheduleSeat, finalized HP/MP permille), binding revoked,
    //                player leaves the room object list; the room is kept alive while seats are away (KeepAliveForInterfere).
    //   target room: the same S_SceneMove + S_RaidStart{Resumed} path as a reconnect (CompleteRaidResume), seat present with the carried
    //                HP/MP, a new binding epoch, RaidIngress into THIS engine (guest inputs / frames run in the host engine).
    //  Back home the same way: on request (action 3 without a pending window), when the host dungeon ends or clears, or when the guest
    //  disconnects (the seat goes home present-but-disconnected and the home room's normal resume path takes over).
    public partial class GameRoom
    {
        readonly Dictionary<int, (ClientSession Session, int Party)> _interfereGuests = new Dictionary<int, (ClientSession, int)>();
        readonly HashSet<int> _interfereAwayHome = new HashSet<int>(); // own slots whose seat is in another party's room
        int _interfereSentUses = -1, _interfereSentGrants = -1, _interfereSentHeld = 0;
        static int _interfereTransfer = 1 << 28;

        public bool KeepAliveForInterfere
        {
            get
            {
                lock (_interfereAwayHome)
                {
                    return _interfereAwayHome.Count > 0;
                }
            }
        }

        bool InterfereGuest(Player player) => player != null
            && _interfereGuests.TryGetValue(player.Id, out var g)
            && ReferenceEquals(g.Session, player.Session);

        bool InterfereAway(int slot)
        {
            lock (_interfereAwayHome)
            {
                return _interfereAwayHome.Contains(slot);
            }
        }

        bool InterfereRoute(ClientSession session) => session.RaidRoute != null && session.RaidRoute.Room == this;

        // ---- encounter start: the other parties' seats (empty outside a Nabel alliance; squad / solo / one party unchanged) ----
        bool InterfereAllianceRoom(bool content) => content
            && _alliance != null
            && !_squad
            && RaidDefinitionId == RaidCatalog.Nabel
            && _alliance.InterfereEnabled;

        InterfereSeatProfile[] InterfereGuestSeats(bool content)
        {
            if (!InterfereAllianceRoom(content) || !_alliance.JointInterfere)
            {
                return Array.Empty<InterfereSeatProfile>(); // 2026-12-06 original mode (default): own seats only
            }

            var seats = new List<InterfereSeatProfile>();

            for (int q = 0; q < RaidAllianceSession.InterfereMaxParties; q++)
            {
                if (q != _allianceParty)
                {
                    seats.AddRange(_alliance.Members(q));
                }
            }

            int total = _alliance.Snapshot().TotalPlayers;

            if (_raidRoster.Length + seats.Count != total || total > DnfRaidDemo.InterfereRules.MaxSeats)
            {
                Console.WriteLine($"[INTERFERE_ROSTER_SKIPPED] room={RoomId} own={_raidRoster.Length} others={seats.Count} total={total}");
                return Array.Empty<InterfereSeatProfile>();
            }

            return seats.ToArray();
        }

        void ConfigureInterfereSeats(CombatState initial, InterfereSeatProfile[] guests)
        {
            if (guests.Length == 0 && InterfereAllianceRoom(initial.Content != null) && !_alliance.JointInterfere)
            { // 2026-12-06 original mode
                initial.Content.Simulation.ConfigureAllianceParty(_allianceParty);
                Console.WriteLine($"[INTERFERE_ROSTER] room={RoomId} party={_allianceParty} mode=original seats={initial.Content.Simulation.Players.Count} bossHp={initial.Content.Simulation.Boss.MaxHp}");
                return;
            }

            if (guests.Length == 0)
            {
                return;
            }

            var sim = initial.Content.Simulation;
            int n = _raidRoster.Length;

            for (int g = 0; g < guests.Length; g++)
            {
                var profile = guests[g];
                var fighter = sim.Players[n + g];
                fighter.Look = profile.Look;
                fighter.Name = profile.Name;
                fighter.PhysicalAttack = profile.PhysicalAttack;
                fighter.MoveSpeedScale = profile.MoveSpeedScale;
                fighter.AttackSpeedScale = profile.AttackSpeedScale;
                fighter.EquipmentDefence = profile.ArmorDefence;

                foreach (var item in profile.Equipped)
                {
                    fighter.FarmGear.Include(item.Template, item.Reinforcement);
                }

                DnfRaidDemo.RaidPcLoadout.Apply(fighter);
            }

            var seatParty = Enumerable.Repeat(_allianceParty, n).Concat(guests.Select(g => _alliance.PartyOfPlayer(g.PlayerId))).ToArray();
            sim.ConfigureInterfereRoster(seatParty, _allianceParty);

            for (int i = 0; i < sim.Players.Count; i++)
            {
                var f = initial.Fighters[initial.Content.PlayerIds[i]];
                f.Hp = (int)sim.Players[i].Hp;
                f.MaxHp = (int)sim.Players[i].MaxHp;
            }

            Console.WriteLine($"[INTERFERE_ROSTER] room={RoomId} party={_allianceParty} seats={sim.Players.Count} parties={string.Join(",", seatParty)} bossHp={sim.Boss.MaxHp}");
        }

        // ---- per update (PublishAllianceProgress): remaining battle time for the confirm window, raid-wide raid-buff charges ----
        void ExchangeInterfere(DnfRaidDemo.RaidSimulation sim)
        {
            if (!_alliance.InterfereEnabled || !sim.IsNabel)
            {
                return;
            }

            _alliance.ReportRemaining(_allianceParty, (int)Math.Ceiling(Math.Max(0f, sim.TimeLimit - sim.Elapsed)));

            if (!sim.InterfereRoster)
            {
                return;
            }

            LogSharedBoss(sim);
            int held = _alliance.FieldReport(
                _allianceParty,
                sim.NabelHeldField); // 2026-12-06 option 1: one party's dungeon per battlefield
            ExchangeNabelShare(sim);

            if (held != _interfereSentHeld)
            {
                _interfereSentHeld = held;
                _raid.Engine.ScheduleHeldFields(held);
                Console.WriteLine($"[ALLIANCE_FIELDS] room={RoomId} party={_allianceParty} own={sim.NabelHeldField} heldByOthers={held}");
            }

            var (uses, grants) = _alliance.RaidBuffReport(_allianceParty, sim.RaidBuffUses, sim.RaidBuffOwnGrants);

            if (uses == _interfereSentUses && grants == _interfereSentGrants)
            {
                return;
            }

            _interfereSentUses = uses;
            _interfereSentGrants = grants;
            _raid.Engine.ScheduleRaidBuffShare(uses, grants);
        }
        // QA log (2026-12-06): while guest parties fight in this room, one line every 2 s -- the ONE boss HP of this instance and the damage
        //  each party dealt to it since the guests came (confirmed boss "Damage" events, deduplicated by their hit key)
        readonly HashSet<string> _sharedHitSeen = new HashSet<string>();
        readonly long[] _sharedDmg = new long[3];
        long _sharedLogAt;
        int _sharedGuests;

        void LogSharedBoss(DnfRaidDemo.RaidSimulation sim)
        {
            int guests = sim.GuestPartyMask;

            if (guests == 0 && _sharedGuests == 0)
            {
                return;
            }

            if (guests != 0 && _sharedGuests == 0)
            {
                Array.Clear(_sharedDmg, 0, 3);
                _sharedHitSeen.Clear();
            }

            foreach (var e in sim.Events)
            {
                if (e.Kind != "Damage" || e.TargetId != -1 || e.SourceId < 0 || e.SourceId >= sim.Players.Count)
                {
                    continue;
                }

                if (!_sharedHitSeen.Add(e.FeedbackKey + "|" + e.Value))
                {
                    continue;
                }

                int q = sim.PartyOfSlot(e.SourceId);

                if (q >= 0 && q < 3)
                {
                    _sharedDmg[q] += (long)e.Value;
                }
            }

            if (_sharedHitSeen.Count > 20000)
            {
                _sharedHitSeen.Clear();
            }

            bool end = guests == 0;

            if (end || Environment.TickCount64 >= _sharedLogAt)
            {
                _sharedLogAt = Environment.TickCount64 + 2000;
                Console.WriteLine($"[ALLIANCE_SHARED_HP] room={RoomId} owner={sim.InterfereOwnerParty} guests={guests} {(end ? "end " : "")}stage={sim.NabelStage} loc={sim.NabelLocation} bossHp={(long)sim.Boss.Hp}/{(long)sim.Boss.MaxHp} dmgByParty={_sharedDmg[0]},{_sharedDmg[1]},{_sharedDmg[2]}");
            }

            _sharedGuests = guests;
        }
        // 2026-12-06 original mode: this party's own damage per Nabel boss form -> the other parties' sum (RaidSimulation.NabelShare.cs)
        int[] _nabelShareSent;
        int _nabelShareLogs;

        void ExchangeNabelShare(DnfRaidDemo.RaidSimulation sim)
        {
            if (!sim.NabelShareOn || !_alliance.NabelShareEnabled)
            {
                return;
            }

            var own = sim.NabelOwnShare;
            var others = _alliance.NabelShareReport(_allianceParty, RoomId, _raid.Engine.EncounterId, own);

            if (_nabelShareSent != null && others.AsSpan().SequenceEqual(_nabelShareSent))
            {
                return;
            }

            _nabelShareSent = others;
            _raid.Engine.ScheduleNabelShare(others);

            if (_nabelShareLogs++ < 200)
            {
                Console.WriteLine($"[ALLIANCE_NABEL_SHARE] room={RoomId} party={_allianceParty} stage={sim.NabelStage} form={sim.NabelBossPhase} loc={sim.NabelLocation} own={string.Join(",", own)} others={string.Join(",", others)} bossHp={(long)sim.Boss.Hp}/{(long)sim.Boss.MaxHp}");
            }
        }

        void PollInterfereGuestClocks()
        {
            foreach (var g in _interfereGuests.Values)
            {
                if (InterfereRoute(g.Session))
                {
                    g.Session.RaidRoute.PollClock(g.Session);
                }
            }
        }

        // ---- C_RaidInterfere (ClientSession_Interfere.cs): 1 request, 2 accept the confirm window, 3 decline / return home ----
        internal void HandleInterfere(ClientSession session, int action, int target)
        {
            var player = session.MyPlayer;

            void Reply(string status, int party = -1, int seconds = 0) => session.Send(new S_RaidInterfere
            {
                Status = status,
                TargetParty = party,
                RemainingSeconds = seconds
            });

            if (player == null || player.Room != this || player.Session != session)
            {
                return;
            }

            if (_alliance == null || _raid == null || _raidEnded || _raidClearWaiting || !_alliance.InterfereEnabled)
            {
                Reply("NotNabel");
                return;
            }

            int party = _alliance.PartyOfPlayer(player.Id);

            if (party < 0)
            {
                Reply("NoParty");
                return;
            }

            long now = Environment.TickCount64;

            if (action == 1)
            {
                if (!_alliance.IsLeader(party, player.Id))
                {
                    Reply("NotLeader");
                    return;
                }

                if (party != _allianceParty)
                {
                    Reply(RaidAllianceSession.InterfereResult.Busy.ToString());
                    return;
                }

                var sim = _raid.Engine.FinalSnapshot.Content?.Simulation;
                bool unlocked = sim != null && sim.InterfereUnlocked(_alliance.MatchingMode);
                var r = _alliance.RequestInterfere(party, target, unlocked, now);

                if (r == RaidAllianceSession.InterfereResult.Ok)
                {
                    Reply("Confirm", target, _alliance.RemainingSeconds(target));
                }
                else
                {
                    Reply(r.ToString(), target);
                }

                return;
            }

            if (action == 2 || action == 3)
            {
                if (!_alliance.IsLeader(party, player.Id))
                {
                    Reply("NotLeader");
                    return;
                }

                var r = _alliance.AnswerInterfere(party, action == 2, now, out int to);

                if (action == 3 && r == RaidAllianceSession.InterfereResult.NoPending && to < 0 && party != _allianceParty)
                {
                    SendInterfereGuestsHome(party, "Return");
                    return;
                }

                if (r != RaidAllianceSession.InterfereResult.Ok)
                {
                    Reply(action == 3 && r == RaidAllianceSession.InterfereResult.NoPending ? "Declined" : r.ToString(), to);
                    return;
                }

                if (!_alliance.JointInterfere)
                { // 2026-12-06 original mode: this party's own simulation travels to the target's battlefield
                    int field = _alliance.InterfereTargetField(to); // the simulation checks the approach room + gate circle at the tick
                    long at = field >= 0 ? _raid.Engine.ScheduleInterfereEntry(field) : -1;
                    Console.WriteLine($"[INTERFERE_ENTRY] room={RoomId} party={party} to={to} field={field} tick={at}");
                    Reply(
                        at >= 0 ? "Entered" : RaidAllianceSession.InterfereResult.TargetNotFighting.ToString(),
                        to,
                        _alliance.RemainingSeconds(to));
                    return;
                }

                var host = RoomManager.Instance.Find(_alliance.RoomOf(to));

                if (host == null)
                {
                    _alliance.ReturnHome(party);
                    Reply(RaidAllianceSession.InterfereResult.TargetNotFighting.ToString(), to);
                    return;
                }

                MovePartyOut(host, to);
                return;
            }
        }

        // home room thread: every connected member of this room's own party goes to `host` (the alliance already counts the seats there)
        void MovePartyOut(GameRoom host, int to)
        {
            var final = _raid.Engine.FinalSnapshot.Content;
            int moved = 0;

            for (int slot = 0; slot < _raidRoster.Length; slot++)
            {
                var session = _raidRoster[slot];
                var player = _raidPlayers[slot];

                if (session.ConnectionClosed
                    || session.IsTransferring
                    || player.Room != this
                    || player.Session != session
                    || !InterfereRoute(session))
                {
                    continue;
                }

                if (_participation.Members[slot].State != RaidParticipation.Status.Connected)
                {
                    continue;
                }

                int seat = final.Slot(player.Id);
                int hp = final.Simulation.SeatHpPermille(seat), mp = final.Simulation.SeatMpPermille(seat);
                _raid.Engine.ScheduleSeat(player.Id, false, hp, mp);
                _raid.Engine.Revoke(player.Id);
                session.RaidRoute = null;
                lock (_interfereAwayHome)
                {
                    _interfereAwayHome.Add(slot);
                }

                LeaveRoom(player.Id, false);
                SendInterfereSceneMove(session, host, hp, mp, "Moving", to);
                moved++;
            }

            Console.WriteLine($"[INTERFERE_MOVE] from={_allianceParty} room={RoomId} to={to} hostRoom={host.RoomId} seats={moved}");

            if (moved == 0)
            {
                _alliance.ReturnHome(_allianceParty);
            }
        }

        void SendInterfereSceneMove(ClientSession session, GameRoom target, int hp, int mp, string status, int targetParty)
        {
            session.InterfereMove = true;
            session.InterfereHp = hp;
            session.InterfereMp = mp;
            session.IsTransferring = true;
            session.PendingRoomId = target.RoomId;
            session.PendingRoomType = target.RoomType;
            session.PendingTransferId = System.Threading.Interlocked.Increment(ref _interfereTransfer);
            session.PendingSceneType = SceneType.SceneBakal;
            session.Send(new S_RaidInterfere
            {
                Status = status,
                TargetParty = targetParty,
                RemainingSeconds = _alliance.RemainingSeconds(targetParty)
            });
            session.Send(new S_SceneMove
            {
                TargetRoomId = target.RoomId,
                TargetRoomType = target.RoomType,
                TransferId = session.PendingTransferId,
                SceneType = session.PendingSceneType
            });
        }

        // host room thread: the guests of `party` go home (request, host dungeon ended / cleared)
        internal void SendInterfereGuestsHome(int party, string reason)
        {
            foreach (var pair in _interfereGuests.Where(g => g.Value.Party == party).ToArray())
            {
                SendInterfereGuestHome(pair.Key, reason);
            }
        }

        void SendInterfereGuestHome(int playerId, string reason, bool disconnected = false)
        {
            if (!_interfereGuests.TryGetValue(playerId, out var guest))
            {
                return;
            }

            _interfereGuests.Remove(playerId);
            var session = guest.Session;
            var player = session.MyPlayer;
            int hp = 1000, mp = 1000;
            var final = _raid?.Engine.FinalSnapshot.Content;

            if (final != null)
            {
                int seat = final.Slot(playerId);
                hp = final.Simulation.SeatHpPermille(seat);
                mp = final.Simulation.SeatMpPermille(seat);
            }

            if (_raid != null && !_raid.Engine.IsAborted)
            {
                _raid.Engine.ScheduleSeat(playerId, false, hp, mp);
                _raid.Engine.Revoke(playerId);
            }

            if (InterfereRoute(session))
            {
                session.RaidRoute = null;
            }

            if (player != null && player.Room == this)
            {
                LeaveRoom(playerId, false);
            }

            var home = RoomManager.Instance.Find(_alliance.RoomOf(guest.Party));

            if (!_interfereGuests.Values.Any(g => g.Party == guest.Party))
            {
                _alliance.ReturnHome(guest.Party);
            }

            Console.WriteLine($"[INTERFERE_HOME] party={guest.Party} player={playerId} hostRoom={RoomId} reason={reason} disconnected={disconnected} hp={hp}");

            if (home == null)
            {
                return;
            }

            if (disconnected)
            {
                session.InterfereMove = false;
                home.Push(() => home.ReclaimInterfereSeat(session, hp, mp));
                return;
            }

            SendInterfereSceneMove(session, home, hp, mp, "Returning", guest.Party);
        }

        // RoomTransferService.TryEnterPendingRoom (C_SceneReady): the seat arrives in this room, as a guest or back home
        internal void CompleteInterfereEntry(ClientSession session)
        {
            if (!session.InterfereMove)
            {
                return;
            }

            session.InterfereMove = false;
            var player = session.MyPlayer;
            int slot = _raidPlayers == null ? -1 : Array.IndexOf(_raidPlayers, player);
            bool home = slot >= 0 && ReferenceEquals(_raidRoster[slot], session);
            int party = _alliance?.PartyOfPlayer(player?.Id ?? 0) ?? -1;

            if (session.ConnectionClosed || player == null || party < 0)
            {
                session.ClearPendingTransfer();
                return;
            }

            if (_raid == null || _raidEnded || _raidClearWaiting)
            {
                session.ClearPendingTransfer();

                if (home)
                {
                    lock (_interfereAwayHome)
                    {
                        _interfereAwayHome.Remove(slot);
                    }

                    session.IsTransferring = true;
                    session.PendingRoomId = RoomId; // StartRaidReturnToTownTransfer takes actors pending to this room
                    session.Send(new S_RaidEnded
                    {
                        Encounter = _raid?.Engine.EncounterId ?? 0,
                        Reason = _raidClearWaiting ? "Clear" : "Ended"
                    });
                    RaidResumeRegistry.Remove(player.PlayerDbId, this);
                    RoomTransferService.Instance.StartRaidReturnToTownTransfer(this, new[] { session });
                }
                else
                {
                    var homeRoom = RoomManager.Instance.Find(_alliance.RoomOf(party));
                    _alliance.ReturnHome(party);

                    if (homeRoom != null)
                    {
                        SendInterfereSceneMove(session, homeRoom, session.InterfereHp, session.InterfereMp, "Returning", party);
                    }
                }

                return;
            }

            session.ClearPendingTransfer();
            session.ResumeIngame();
            session.BindChat(this);

            if (home)
            {
                lock (_interfereAwayHome)
                {
                    _interfereAwayHome.Remove(slot);
                }
            }
            else
            {
                _interfereGuests[player.Id] = (session, party);
            }

            EnterRoom(player);
            _raid.Engine.ScheduleSeat(player.Id, true, session.InterfereHp, session.InterfereMp);
            var binding = new SessionBinding(
                player.Id,
                (_raidBindings.TryGetValue(player.Id, out var old) ? old.Epoch : 0) + 1,
                1,
                0,
                false);
            _raidBindings[player.Id] = binding;
            _raid.BindAuthenticatedParticipant(binding);
            var start = InterfereStart(session, player.Id);
            session.Send(new S_EnterGame { Player = player.Info.Clone() });
            session.Send(start);
            session.RaidRoute = new RaidIngress(
                this,
                _raid,
                binding,
                session.RaidClockSync)
            {
                HostRosterSize = DnfRaidDemo.InterfereRules.MaxSeats
            };
            session.Send(new S_RaidInterfere
            {
                Status = home ? "Home" : "Entered",
                TargetParty = _allianceParty,
                RemainingSeconds = _alliance.RemainingSeconds(_allianceParty)
            });
            Console.WriteLine($"[INTERFERE_ENTER] room={RoomId} party={_allianceParty} player={player.Id} home={home} epoch={binding.Epoch} hp={session.InterfereHp}");
        }

        S_RaidStart InterfereStart(ClientSession session, int player)
        {
            var state = _raid.Engine.FinalSnapshot;
            var timing = RaidContentRules.Timing();
            var start = new S_RaidStart
            {
                Alliance = _alliance?.Snapshot(),
                PartyIndex = _alliance?.PartyOfPlayer(player) ?? _allianceParty,
                RaidContentId = RaidDefinitionId,
                Version = session.RaidProtocolVersion,
                Encounter = _raid.Engine.EncounterId,
                Self = player,
                Host = _raid.Engine.HostPlayer,
                HostEpoch = _raid.Engine.HostEpoch,
                ClockVersion = 1,
                ReceiveTimeOnly = true,
                ClockSync = session.RaidClockSync,
                TickUs = timing.TickUs,
                InputGraceUs = timing.InputGraceUs,
                ProposalGraceUs = timing.ProposalGraceUs,
                FinalizationDelayUs = timing.FinalizationDelayUs,
                Ruleset = RaidContentRules.Id,
                EventSequence = _raid.Engine.EventSequence,
                ServerTimeUs = _raid.NowUs,
                Resumed = true
            };
            start.Fighters.AddRange(state.Fighters.Values.OrderBy(f => f.Id).Select(ToWire));

            if (state.Content != null)
            {
                start.Content = ByteString.CopyFrom(RaidSnapshotCodec.Encode(state.Content.Simulation));
                start.PlayerSlots.AddRange(state.Content.PlayerIds);
            }

            return start;
        }

        // ---- disconnects ----
        // OnRaidDisconnected hook (both rooms). True = handled here.
        bool InterfereDisconnected(ClientSession session)
        {
            if (session.InterfereMove)
            { // dropped while loading into this room: the seat goes home present-but-disconnected
                session.InterfereMove = false;
                session.ClearPendingTransfer();
                int party = _alliance?.PartyOfPlayer(session.MyPlayer?.Id ?? 0) ?? -1;

                if (party < 0)
                {
                    return true;
                }

                if (party == _allianceParty)
                {
                    ReclaimInterfereSeat(session, session.InterfereHp, session.InterfereMp);
                    return true;
                }

                _alliance.ReturnHome(party);
                var home = RoomManager.Instance.Find(_alliance.RoomOf(party));
                home?.Push(() => home.ReclaimInterfereSeat(session, session.InterfereHp, session.InterfereMp));
                return true;
            }

            var player = session.MyPlayer;

            if (player != null && _interfereGuests.TryGetValue(player.Id, out var g) && ReferenceEquals(g.Session, session))
            {
                SendInterfereGuestHome(player.Id, "Disconnected", disconnected: true);
                return true;
            }

            int slot = Array.IndexOf(_raidRoster ?? Array.Empty<ClientSession>(), session);
            return slot >= 0 && InterfereAway(slot); // the guest room owns it until the seat comes back
        }

        // home room thread: the seat is present again but its client is gone -> the normal disconnect / resume path (RaidParticipation)
        internal void ReclaimInterfereSeat(ClientSession session, int hp, int mp)
        {
            int slot = _raidRoster == null ? -1 : Array.IndexOf(_raidRoster, session);

            if (slot < 0)
            {
                return;
            }

            lock (_interfereAwayHome)
            {
                _interfereAwayHome.Remove(slot);
            }

            var player = _raidPlayers[slot];

            if (player.Room != this)
            {
                EnterRoom(player);
            }

            if (_raid != null && !_raidEnded)
            {
                _raid.Engine.ScheduleSeat(player.Id, true, hp, mp);
            }

            Console.WriteLine($"[INTERFERE_RECLAIM] room={RoomId} slot={slot} player={player.Id} hp={hp}");
            OnRaidDisconnected(session);
        }

        // host room end / clear: guests go home first (their own dungeon may still be running)
        void InterfereHostEnding(string reason)
        {
            if (_interfereGuests.Count == 0)
            {
                return;
            }

            foreach (int id in _interfereGuests.Keys.ToArray())
            {
                SendInterfereGuestHome(id, reason);
            }
        }
    }
}
