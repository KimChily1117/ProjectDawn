#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

#if !UNITY_5_3_OR_NEWER
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Server")]
#endif
namespace ProjectDawn.Combat
{
    // Receive methods may be called by network threads. Pump and binding changes belong to the room thread.
    // Time is stamped inside the same lock that enqueues; draining that lock yields a trustworthy watermark.
    public sealed class EncounterEngine
    {
        private sealed class Envelope
        {
            public long Received;
            public SessionBinding Session = null!;
            public ClockMapping? Clock;
            public PlayerInput? Input;
            public HostProposal? Proposal;
        }
        private readonly object _inboxLock = new object();
        private readonly Queue<Envelope> _inbox = new Queue<Envelope>();
        private readonly Func<long> _clock;
        private readonly TimingPolicy _timing;
        private readonly CombatRules _rules;
        private readonly Dictionary<int, SessionBinding> _sessions = new Dictionary<int, SessionBinding>();
        // 2026-12-12 hp-regression: retain the full identity ledger for retries and out-of-order
        // input. Replaying an encounter needs only the unfinalized suffix in admission order.
        private readonly List<InputReceipt> _pendingInputs = new List<InputReceipt>();
        private readonly List<HostProposal> _pendingProposals = new List<HostProposal>();
        private readonly Dictionary<(int Player, long Epoch), (long Sequence, long TimeUs, long Tick)> _admittedMax =
            new Dictionary<(int, long), (long, long, long)>();

        private readonly Dictionary<InputKey, InputReceipt> _records = new Dictionary<InputKey, InputReceipt>();
        private readonly Dictionary<int, (long Epoch, long Sequence, long Tick)> _lastRetimed = new Dictionary<int, (long, long, long)>();
        public int LateInputsRetimed;
        // Only the authoritative Forest mints all controls. Keep recent receipts for exact
        // retransmissions, plus a per-stream floor so an expired command cannot run twice.
        private readonly Queue<InputKey> _history = new Queue<InputKey>();
        private readonly Dictionary<(int Player,long Epoch),long> _retired =
            new Dictionary<(int Player,long Epoch),long>();
        public int RetainedInputs => _records.Count;
        public bool DirectControls => ServerDrivenForest && _timing.HostSelfApproval;
        private void RetireInputs()
        {
            while (_history.Count > 1024)
            {
                var key = _history.Peek();
                var record = _records[key];
                if (record.Result == Admission.Admitted)
                {
                    if (record.EffectiveTick > _final.Tick || _unanswered.Contains(key)) break;
                    var stream = (key.Player,key.Epoch);
                    _retired.TryGetValue(stream,out long previous);
                    _retired[stream] = Math.Max(previous,key.Sequence);
                    if (_implicitApprovals > 0) _implicitApprovals--;
                }
                _records.Remove(key);
                _history.Dequeue();
            }
        }

        private int _implicitApprovals;
        private readonly Dictionary<string, (HostProposal Proposal, Admission Result)> _proposals = new Dictionary<string, (HostProposal, Admission)>();
        private readonly Queue<InputReceipt> _receipts = new Queue<InputReceipt>();
        private readonly Queue<(HostProposal Proposal, Admission Result, long ReceivedUs)> _proposalReceipts = new Queue<(HostProposal, Admission, long)>();
        private readonly Queue<CombatEvent> _committed = new Queue<CombatEvent>();
        // v136 early finalization: each participant's latest admitted input tick, and admitted inputs still waiting for the host's answer
        private readonly Dictionary<int, long> _latestInputTick = new Dictionary<int, long>();
        private readonly HashSet<InputKey> _unanswered = new HashSet<InputKey>();

        public int EarlyFinalizedTicks
        {
            get; private set;
        }

        public int ServerApprovedInputs
        {
            get; private set;
        }   // v160 plan A: approvals minted for participants other than the host
        private long _serverApprovalSequence;
        private CombatState _final, _preview;
        private long _lastReceived, _lastPump, _eventSequence;
        private bool _overflow;

        public long EncounterId
        {
            get;
        }

        public int HostPlayer
        {
            get;
        }

        public long HostEpoch
        {
            get;
        }
        public long FinalizedThroughTick => _final.Tick;
        public long CurrentTick => _preview.Tick;
        public long EventSequence => _eventSequence;
        private readonly SortedDictionary<long, Dictionary<int, (bool Connected, bool Departed)>> _presence = new SortedDictionary<long, Dictionary<int, (bool, bool)>>();

        public void Revoke(int player) => _sessions.Remove(player);

        // Server lifecycle changes enter the same replay timeline as combat, never rewrite finalized ticks.
        public void SetPresence(int player, bool connected, bool departed)
        {
            if (IsAborted || !_final.Fighters.ContainsKey(player))
            {
                return;
            }

            long tick = Math.Max(CurrentTick, _clock() / _timing.TickUs) + 1;

            if (!_presence.TryGetValue(tick, out var changes))
            {
                _presence[tick] = changes = new Dictionary<int, (bool, bool)>();
            }

            changes[player] = (connected, departed);
        }

        private void ApplyPresence(CombatState work, long tick)
        {
            if (_presence.TryGetValue(tick, out var changes))
            {
                ApplyPresence(work, changes);
            }
        }

        internal static void ApplyPresence(CombatState work, Dictionary<int, (bool Connected, bool Departed)> changes)
        {
            foreach (var pair in changes)
            {
                if (work.Content != null)
                {
                    var c = work.Content;
                    var p = c.Simulation.Players[c.Slot(pair.Key)];
                    p.Disconnected = !pair.Value.Connected;
                    p.Departed = pair.Value.Departed;
                    c.Held.Remove(pair.Key);
                    c.Lease.Remove(pair.Key);

                    if (p.Departed)
                    {
                        p.Hp = 0;
                        p.AttackTime = p.ActionDuration = p.DashTime = 0;
                        c.Simulation.Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == p.Id);
                    }
                }

                if (pair.Value.Departed)
                {
                    work.Fighters[pair.Key].Hp = 0;
                }
            }
        }
        // 2026-12-06 alliance HP share (RaidSimulation.AllianceShare.cs): the server alliance's values for this party enter the replay
        //  timeline like a presence change -- at the next unreplayed tick, never into a finalized one. Values: on, busy mask, others' ppm x4.
        private readonly SortedDictionary<long, int[]> _allianceShare = new SortedDictionary<long, int[]>();

        public int AllianceShareUpdates
        {
            get; private set;
        }

        public void ScheduleAllianceShare(int on, int busyMask, int[] othersPpm)
        {
            if (IsAborted || othersPpm == null || othersPpm.Length != 4)
            {
                return;
            }

            long tick = Math.Max(CurrentTick, _clock() / _timing.TickUs) + 1;
            _allianceShare[tick] = new[] { on, busyMask, othersPpm[0], othersPpm[1], othersPpm[2], othersPpm[3] };
            AllianceShareUpdates++;
        }

        private void ApplyAllianceShare(CombatState work, long tick)
        {
            if (work.Content == null || !_allianceShare.TryGetValue(tick, out var v))
            {
                return;
            }

            work.Content.Simulation.SetAllianceShare(v[0], v[1], new[] { v[2], v[3], v[4], v[5] });
        }
        // 2026-12-06 interfere seat moves (RaidSimulation.Interfere.cs): a seat leaves / enters this encounter at the next unreplayed tick,
        //  carrying its HP / MP permille. Several moves may share a tick (a whole party). Raid-buff share: the other parties' packed uses / grants.
        private readonly SortedDictionary<long, List<int[]>> _seatMoves = new SortedDictionary<long, List<int[]>>();
        private readonly SortedDictionary<long, int[]> _raidBuffShare = new SortedDictionary<long, int[]>();

        public int SeatMoves
        {
            get; private set;
        }

        public long ScheduleSeat(int player, bool present, int hpPermille, int mpPermille)
        {
            if (IsAborted || !_final.Fighters.ContainsKey(player))
            {
                return -1;
            }

            long tick = Math.Max(CurrentTick, _clock() / _timing.TickUs) + 1;

            if (!_seatMoves.TryGetValue(tick, out var list))
            {
                _seatMoves[tick] = list = new List<int[]>();
            }

            list.Add(new[] { player, present ? 1 : 0, hpPermille, mpPermille });
            SeatMoves++;
            return tick;
        }

        public void ScheduleRaidBuffShare(int othersUses, int othersGrants)
        {
            if (IsAborted)
            {
                return;
            }

            long tick = Math.Max(CurrentTick, _clock() / _timing.TickUs) + 1;
            _raidBuffShare[tick] = new[] { othersUses, othersGrants };
        }
        // 2026-12-06 user decision (option 1): the battlefields other parties hold (RaidSimulation.SetHeldFields), at the next unreplayed tick
        private readonly SortedDictionary<long, int> _heldFields = new SortedDictionary<long, int>();

        public void ScheduleHeldFields(int mask)
        {
            if (IsAborted)
            {
                return;
            }

            long tick = Math.Max(CurrentTick, _clock() / _timing.TickUs) + 1;
            _heldFields[tick] = mask;
        }
        // 2026-12-06 original 꿈의 간섭 mode (RaidSimulation.NabelShare.cs): the other parties' boss HP ppm x6, and this party's own entry into
        //  its own boss room from the held battlefield's gate (after the interfere confirm window) -- both at the next unreplayed tick
        private readonly SortedDictionary<long, int[]> _nabelShare = new SortedDictionary<long, int[]>();
        private readonly SortedDictionary<long, int[]> _interfereEntry = new SortedDictionary<long, int[]>();

        public void ScheduleNabelShare(int[] othersPpm)
        {
            if (IsAborted || othersPpm == null || othersPpm.Length != 6)
            {
                return;
            }

            long tick = Math.Max(CurrentTick, _clock() / _timing.TickUs) + 1;
            _nabelShare[tick] = (int[])othersPpm.Clone();
        }

        public long ScheduleInterfereEntry(int field)
        {
            if (IsAborted)
            {
                return -1;
            }

            long tick = Math.Max(CurrentTick, _clock() / _timing.TickUs) + 1;
            _interfereEntry[tick] = new[] { field };
            return tick;
        }

        private void ApplySeatMoves(CombatState work, long tick)
        {
            if (work.Content != null && _nabelShare.TryGetValue(tick, out var share))
            {
                work.Content.Simulation.SetNabelShare(share);
            }

            if (work.Content != null && _interfereEntry.TryGetValue(tick, out var entry))
            {
                work.Content.Simulation.ApplyInterfereEntry(entry[0]);
            }

            if (work.Content != null && _heldFields.TryGetValue(tick, out var held))
            {
                work.Content.Simulation.SetHeldFields(held);
            }

            if (work.Content != null && _raidBuffShare.TryGetValue(tick, out var b))
            {
                work.Content.Simulation.SetRaidBuffShare(b[0], b[1]);
            }

            if (!_seatMoves.TryGetValue(tick, out var list))
            {
                return;
            }

            foreach (var m in list)
            {
                if (work.Content != null)
                {
                    var c = work.Content;
                    int slot = c.Slot(m[0]);

                    if (slot < 0)
                    {
                        continue;
                    }

                    c.Held.Remove(m[0]);
                    c.Lease.Remove(m[0]);
                    c.Simulation.ApplySeatMove(slot, m[1] != 0, m[2], m[3]);

                    if (work.Fighters.TryGetValue(m[0], out var f))
                    {
                        f.Hp = m[1] != 0 ? Math.Max(1, f.MaxHp * Math.Max(1, m[2]) / 1000) : 0;
                    }
                }
            }
        }

        public string? AbortReason
        {
            get; private set;
        }
        public bool IsAborted => AbortReason != null;

        public int ReplayPasses
        {
            get; private set;
        }

        public int ReplayTicksLastPump
        {
            get; private set;
        }
        // Borrow for synchronous, read-only room serialization only. Never queue or expose this state.
        internal CombatState OwnerFinal => _final;
        public CombatState FinalSnapshot => _final.Clone();
        public CombatState PreviewSnapshot => _preview.Clone();

        public EncounterEngine(long encounterId, int hostPlayer, long hostEpoch, TimingPolicy timing,
            CombatRules rules, CombatState initial, Func<long> monotonicClockUs)
        {
            if (encounterId <= 0 || hostEpoch <= 0 || initial.Tick != 0 ||
                !initial.Fighters.TryGetValue(hostPlayer, out var host) || host.IsBoss ||
                initial.Fighters.Values.Count(x => !x.IsBoss) < 1 || initial.Fighters.Values.Count(x => !x.IsBoss) > 12)
            {
                throw new ArgumentException("A new one-to-four-player encounter and a roster host are required.");
            }

            EncounterId = encounterId;
            HostPlayer = hostPlayer;
            HostEpoch = hostEpoch;
            _timing = timing;
            _rules = rules;
            _clock = monotonicClockUs;
            _final = initial.Clone();
            _preview = initial.Clone();
        }

        public void Bind(SessionBinding session)
        {
            if (!_final.Fighters.TryGetValue(session.Player, out var p) || p.IsBoss || session.Epoch < 1 ||
                session.ClockVersion < 1)
            {
                throw new ArgumentException("Session must belong to the starting roster.");
            }

            if (_sessions.TryGetValue(session.Player, out var previous) && session.Epoch <= previous.Epoch)
            {
                throw new InvalidOperationException("Rebinding must revoke the previous connection epoch.");
            }

            _sessions[session.Player] = session;
        }

        public bool ReceiveInput(SessionBinding authenticatedSession, PlayerInput input) =>
            Enqueue(new Envelope { Session = authenticatedSession, Input = input });

        public bool ReceiveProposal(SessionBinding authenticatedSession, HostProposal proposal) =>
            Enqueue(new Envelope { Session = authenticatedSession, Proposal = proposal });

        private bool Enqueue(Envelope envelope)
        {
            lock (_inboxLock)
            {
                long now = _clock();

                if (now < 0 || now < _lastReceived)
                {
                    _overflow = true;
                    return false;
                }

                _lastReceived = now;

                if (_inbox.Count >= _timing.MaxPending)
                {
                    _overflow = true;
                    return false;
                }

                envelope.Received = now;

                if (envelope.Input.HasValue)
                {
                    envelope.Clock = envelope.Session.CaptureClock(envelope.Input.Value.ClockVersion);
                }

                _inbox.Enqueue(envelope);
                return true;
            }
        }

        public void Abort(string reason)
        {
            if (IsAborted)
            {
                return;
            }

            AbortReason = reason;
            _preview = _final.Clone();
        }

        private bool Active(SessionBinding binding) => _sessions.TryGetValue(binding.Player, out var active) &&
            ReferenceEquals(binding, active);

        public bool ServerDrivenForest => _timing.ServerInputApproval && _final.Content?.ServerPatterns == true && _final.Content.ContentId == RaidCatalog.Ergon;

        public void Pump() => PumpCore(false);
        public void PumpServer() => PumpCore(ServerDrivenForest);
        public void PumpIngress()
        {
            List<Envelope> incoming;
            long watermark;
            lock (_inboxLock)
            {
                watermark = _clock();

                if (_overflow || watermark < _lastReceived || watermark < _lastPump)
                {
                    Abort("Ingress capacity or monotonic-clock violation");
                }

                if (_inbox.Count == 0 && !IsAborted) { _lastPump = watermark; return; }
                incoming = _inbox.ToList();
                _inbox.Clear();
            }

            if (IsAborted)
            {
                return;
            }

            _lastPump = watermark;

            foreach (var envelope in incoming)
            {
                if (_records.Count + _proposals.Count + _implicitApprovals >= _timing.MaxRecords)
                {
                    Abort("Encounter command ledger capacity exceeded");
                    return;
                }

                if (envelope.Input.HasValue)
                {
                    AdmitInput(envelope);
                }
                else
                {
                    AdmitProposal(envelope);
                }

                if (_receipts.Count + _proposalReceipts.Count >= _timing.MaxRecords)
                {
                    Abort("Undrained response capacity exceeded");
                    return;
                }
            }

        }

        private void PumpCore(bool committedOnly)
        {
            PumpIngress();
            if (IsAborted) return;
            long watermark = _lastPump;

            long current = watermark / _timing.TickUs;
            long span = current - _final.Tick;

            if (span < 0 || span > _timing.MaxReplayTicks)
            {
                Abort("Bounded replay budget exceeded");
                return;
            }

            // In a single Forest with unchanged seats, readiness does not depend on speculative combat.
            if (committedOnly && _presence.Count == 0 && _seatMoves.Count == 0 &&
                (span == 0 || (watermark < _timing.FinalDeadline(_final.Tick+1)
                    && !EarlyReady(_final,_final.Tick+1,watermark))))
            {
                ReplayTicksLastPump = 0;
                return;
            }

            var inputs = _pendingInputs.Where(x => x.EffectiveTick > _final.Tick)
                .GroupBy(x => x.EffectiveTick).ToDictionary(x => x.Key, x => (IReadOnlyList<InputReceipt>)x.ToArray());
            var proposals = _pendingProposals.Where(x => x.StartTick > _final.Tick)
                .GroupBy(x => x.StartTick).ToDictionary(x => x.Key, x => (IReadOnlyList<HostProposal>)x.ToArray());
            var work = _final.Clone();
            ReplayTicksLastPump = checked((int)span);
            ReplayPasses++;
            bool finalizing = true;

            for (long tick = _final.Tick + 1; tick <= current; tick++)
            {
                if (committedOnly && _presence.Count == 0 && _seatMoves.Count == 0
                    && watermark < _timing.FinalDeadline(tick) && !EarlyReady(work,tick,watermark)) break;
                ApplySeatMoves(work, tick); // 2026-12-06 before presence: a seat reclaimed present-but-disconnected keeps Disconnected
                ApplyPresence(work, tick);
                ApplyAllianceShare(work, tick);
                inputs.TryGetValue(tick, out var tickInputs);
                proposals.TryGetValue(tick, out var tickProposals);
                var events = CombatStep.Run(work, tick, tickInputs ?? Array.Empty<InputReceipt>(),
                    tickProposals ?? Array.Empty<HostProposal>(), _rules);
                // The inbox watermark covers both input and proposal deadlines, including all queued envelopes.
                // Ticks finalize strictly in order: once one waits, every later tick of this pass waits too.
                bool deadline = watermark >= _timing.FinalDeadline(tick);

                if (finalizing && (deadline || EarlyReady(work, tick, watermark)))
                {
                    if (!deadline)
                    {
                        EarlyFinalizedTicks++;
                    }

                    // Keep a checkpoint only at a possible boundary with speculative work.
                    // Published snapshots are still defensive copies; the next Pump forks before writing.
                    bool nextCertain = tick < current && (watermark >= _timing.FinalDeadline(tick + 1)
                        || GuaranteedEarly(tick + 1));
                    bool prechecked = committedOnly && _presence.Count == 0 && _seatMoves.Count == 0;
                    if (_log != null)
                    {
                        LogTick(tick, tickInputs, tickProposals);
                    }

                    _final = tick == current || nextCertain || prechecked ? work : work.Clone();

                    foreach (var ev in events)
                    {
                        _committed.Enqueue(ev.Commit(++_eventSequence));
                    }

                    if (_committed.Count >= _timing.MaxRecords)
                    {
                        Abort("Undrained final event capacity exceeded");
                        return;
                    }
                }
                else
                {
                    finalizing = false;
                    // A fully authoritative Forest needs no speculative host proposal preview.
                    if (committedOnly) break;
                }
            }

            _preview = work;
            _pendingInputs.RemoveAll(r => r.EffectiveTick <= _final.Tick);
            _pendingProposals.RemoveAll(proposal => proposal.StartTick <= _final.Tick);

            while (_allianceShare.Count > 0)
            {
                long first = FirstKey(_allianceShare);

                if (first > _final.Tick)
                {
                    break;
                }

                _allianceShare.Remove(first);
            }

            while (_seatMoves.Count > 0)
            {
                long first = FirstKey(_seatMoves);

                if (first > _final.Tick)
                {
                    break;
                }

                _seatMoves.Remove(first);
            }

            while (_raidBuffShare.Count > 0)
            {
                long first = FirstKey(_raidBuffShare);

                if (first > _final.Tick)
                {
                    break;
                }

                _raidBuffShare.Remove(first);
            }

            while (_heldFields.Count > 0)
            {
                long first = FirstKey(_heldFields);

                if (first > _final.Tick)
                {
                    break;
                }

                _heldFields.Remove(first);
            }

            while (_nabelShare.Count > 0)
            {
                long first = FirstKey(_nabelShare);

                if (first > _final.Tick)
                {
                    break;
                }

                _nabelShare.Remove(first);
            }

            while (_interfereEntry.Count > 0)
            {
                long first = FirstKey(_interfereEntry);

                if (first > _final.Tick)
                {
                    break;
                }

                _interfereEntry.Remove(first);
            }

            if (_unanswered.Count > 0)
            {
                _unanswered.RemoveWhere(k => !_records.TryGetValue(k, out var r) || r.EffectiveTick <= _final.Tick);
            }
        }

        private ActionLog? _log;

        // Call before the first pump.
        public ActionLog StartLog()
        {
            if (_final.Tick != 0)
            {
                throw new InvalidOperationException("The fight already runs");
            }

            return _log = new ActionLog(_final);
        }

        public ActionLog? DetachLog()
        {
            var log = _log;
            _log = null;
            return log;
        }

        private void LogTick(long tick, IReadOnlyList<InputReceipt>? inputs, IReadOnlyList<HostProposal>? proposals)
        {
            if (_seatMoves.ContainsKey(tick) || _allianceShare.ContainsKey(tick) || _raidBuffShare.ContainsKey(tick)
                || _heldFields.ContainsKey(tick) || _nabelShare.ContainsKey(tick) || _interfereEntry.ContainsKey(tick))
            {
                _log!.Fail("alliance event");
                return;
            }

            _presence.TryGetValue(tick, out var changes);
            _log!.Add(tick, changes, inputs, proposals);
        }

        private static long FirstKey<T>(SortedDictionary<long, T> d)
        {
            foreach (var k in d.Keys)
            {
                return k;
            }

            return long.MaxValue;
        }

        // v136: tick is provably complete -- its time has passed, every active participant has an admitted input for a later tick
        //  (an earlier-tick input from them can no longer be admitted: per-player inputs are monotonic in sequence and tick), and the
        //  host has answered (admitted or not) every admitted input up to it. Boss / room proposals are only admitted for ticks after
        //  their arrival, so none can still arrive for a tick whose time has passed.
        // Conservative subset of EarlyReady independent of presence/seat changes in the next step.
        // Called only for a tick <= current (its End is covered by watermark).
        private bool GuaranteedEarly(long tick)
        {
            if (!_timing.EarlyFinalization || _unanswered.Count != 0) return false;
            foreach (var player in _sessions.Keys)
                if (!_latestInputTick.TryGetValue(player, out var latest) || latest <= tick) return false;
            return true;
        }

        private bool EarlyReady(CombatState work, long tick, long watermark)
        {
            if (!_timing.EarlyFinalization || watermark < _timing.End(tick))
            {
                return false;
            }

            foreach (var pair in _sessions)
            {
                int player = pair.Key;

                if (!work.Fighters.TryGetValue(player, out var fighter) || fighter.IsBoss)
                {
                    continue;
                }

                if (work.Content != null)
                {
                    int slot = work.Content.Slot(player);

                    if (slot >= 0)
                    {
                        var p = work.Content.Simulation.Players[slot];

                        if (p.Departed || p.Disconnected)
                        {
                            continue;
                        }
                    }
                }

                if (!_latestInputTick.TryGetValue(player, out var latest) || latest <= tick)
                {
                    return false;
                }
            }

            foreach (var key in _unanswered)
            {
                if (_records.TryGetValue(key, out var r) && r.EffectiveTick <= tick)
                {
                    return false;
                }
            }

            return true;
        }

        private void AdmitInput(Envelope envelope)
        {
            PlayerInput input = envelope.Input!.Value;
            var stream = (input.Key.Player, input.Key.Epoch);
            _admittedMax.TryGetValue(stream, out var high);
            bool afterAll = input.Key.Sequence > high.Sequence;
            Admission result = Admission.Admitted;
            long tick = 0;
            bool fallback = false;

            if (input.Key.Encounter != EncounterId)
            {
                result = Admission.WrongEncounter;
            }
            else if (!Active(envelope.Session) || input.Key.Player != envelope.Session.Player || input.Key.Epoch != envelope.Session.Epoch)
            {
                result = Admission.WrongSession;
            }
            else if (_records.TryGetValue(input.Key, out var original))
            {
                _receipts.Enqueue(new InputReceipt(input, input.Equals(original.Input) ? Admission.Duplicate : Admission.Conflict,
                    original.ReceivedUs, original.EffectiveTick, original.UsedReceiveTime, original.Result));
                return;
            }
            else if (_retired.TryGetValue(stream,out long floor) && input.Key.Sequence <= floor)
            {
                _receipts.Enqueue(new InputReceipt(input,Admission.TooLate,envelope.Received,0,false));
                return;
            }
            else if (input.Key.Sequence < 1 || input.ClientTimeUs < 0 || !Enum.IsDefined(
                typeof(InputKind),
                input.Kind) || (_final.Content != null && input.Kind != InputKind.Controls) ||
                (input.Kind == InputKind.Controls && (_final.Content == null || ((input.Buttons & DnfRaidDemo.RaidVp.ButtonVpLoadout) != 0
                    ? !DnfRaidDemo.RaidVp.ValidPack(input.Value)
                    : (input.Buttons & RaidContentState.ButtonTrainingReset) != 0 ? !DnfRaidDemo.RaidSimulation.TrainingOpValid(input.Value) // 2026-12-09: with bit 30 the value is a 수련의 방 op
                    : !RaidInputValues.IsSkillMask(
                        input.Value,
                        DnfRaidDemo.SkillBook.InputBitCount)) || input.MoveX < -1000 || input.MoveX > 1000 || input.MoveY < -1000 || input.MoveY > 1000 || input.Buttons < 0 /* 2026-12-08: bit 30 = 수련의 방 TrainingReset, so only the sign bit is refused */ || ((input.Buttons >> 26) & 3) == 3 || ((input.Buttons >> 28) & 3) == 3)) || // 2026-11-20: bits 22..24 = raid buff 1..5 (RaidContentState.ButtonRaidBuffShift); 2026-11-21 bit 25 = Nabel ridable mount
                (input.Kind == InputKind.Move && (input.Value < -1 || input.Value > 1)) ||
                (input.Kind == InputKind.Jump && input.Value != 0) ||
                (input.Kind == InputKind.Attack && (!RaidInputValues.IsInt32(input.Value) || !_rules.TryAttack(
                    (int)input.Value,
                    out var attack) || attack.FromBoss)))
            {
                result = Admission.Invalid;
            }
            else if (envelope.Clock == null)
            {
                result = Admission.ClockMismatch;
            }
            else
            {
                try
                {
                    var clock = envelope.Clock!;
                    fallback = !clock.Trusted || envelope.Received >= clock.ExpiresUs;
                    long mapped = fallback ? envelope.Received : checked(input.ClientTimeUs + clock.OffsetUs);

                    if (mapped < 0)
                    {
                        result = Admission.Invalid;
                    }
                    else if (mapped > checked(envelope.Received + Math.Max(_timing.FutureToleranceUs, clock.UncertaintyUs)))
                    {
                        result = Admission.FutureTimestamp;
                    }
                    else if (!fallback && envelope.Received - mapped > clock.MaxBackdateUs)
                    {
                        result = Admission.TooLate;
                    }
                    else
                    {
                        mapped = Math.Min(mapped, envelope.Received);
                        tick = _timing.TickAt(mapped);

                        // Switching estimates may only move a later input forward, never behind an accepted input.
                        // None of the earlier estimates can raise a tick already at the maximum.
                        if (tick < high.Tick)
                        {
                            foreach (var prior in _records.Values.Where(x => x.Result == Admission.Admitted && x.Input.Key.Player == input.Key.Player &&
                                x.Input.Key.Epoch == input.Key.Epoch && x.Input.Key.Sequence < input.Key.Sequence &&
                                x.Input.ClockVersion != input.ClockVersion && x.Input.ClientTimeUs <= input.ClientTimeUs))
                            {
                                tick = Math.Max(tick, prior.EffectiveTick);
                            }
                        }

                        if (tick <= _final.Tick || envelope.Received >= _timing.InputDeadline(tick))
                        {
                            result = Admission.TooLate;
                        }
                        // v163: an input that is admissible by itself and follows a re-timed one (same connection, in order) may not
                        //  land before it. One that is late by itself stays refused -- this never rescues a late movement packet.
                        else if (_timing.LateInputRetimeUs > 0
                            && _lastRetimed.TryGetValue(input.Key.Player, out var moved)
                            && moved.Epoch == input.Key.Epoch
                            && moved.Sequence < input.Key.Sequence)
                        {
                            tick = Math.Max(tick, moved.Tick);
                        }

                        // Only the append case has no successor. Reordered packets still use
                        // the original pairwise comparisons, including retimed inputs.
                        if (result != Admission.TooLate && afterAll)
                        {
                            if (input.ClientTimeUs < high.TimeUs || tick < high.Tick)
                                result = Admission.SequenceTimeConflict;
                        }
                        else if (result != Admission.TooLate)
                        {
                            foreach (var other in _records.Values.Where(x => x.Result == Admission.Admitted &&
                                x.Input.Key.Player == input.Key.Player && x.Input.Key.Epoch == input.Key.Epoch))
                            {
                                bool earlier = other.Input.Key.Sequence < input.Key.Sequence;

                                if ((earlier && (other.Input.ClientTimeUs > input.ClientTimeUs || other.EffectiveTick > tick)) ||
                                    (!earlier && (other.Input.ClientTimeUs < input.ClientTimeUs || other.EffectiveTick < tick)))
                                {
                                    result = Admission.SequenceTimeConflict;
                                    break;
                                }
                            }
                        }
                    }
                }
                catch (OverflowException)
                {
                    result = Admission.Invalid;
                }
            }

            // v163 plan B (switch): a late momentary press is not thrown away -- it takes effect at the tick it arrived in.
            if (result == Admission.TooLate && _timing.LateInputRetimeUs > 0 && input.Kind == InputKind.Controls && envelope.Clock != null &&
                (input.Value != 0 || (input.Buttons & ~(1 | 2 | 512)) != 0)) // basic / run / skill hold are levels, the next input repeats them
            {
                var clock = envelope.Clock!;
                bool untimed = !clock.Trusted || envelope.Received >= clock.ExpiresUs;
                long lateUs = untimed ? 0 : envelope.Received - (input.ClientTimeUs + clock.OffsetUs);

                if (lateUs <= _timing.LateInputRetimeUs)
                {
                    long moved = Math.Max(_final.Tick + 1, _timing.TickAt(envelope.Received));
                    bool ordered = true;

                    if (afterAll) moved = Math.Max(moved, high.Tick);
                    else
                    {
                        foreach (var other in _records.Values)
                        {
                            if (other.Result != Admission.Admitted
                                || other.Input.Key.Player != input.Key.Player
                                || other.Input.Key.Epoch != input.Key.Epoch)
                            {
                                continue;
                            }

                            if (other.Input.Key.Sequence < input.Key.Sequence)
                            {
                                moved = Math.Max(moved, other.EffectiveTick);
                            }
                            else if (other.EffectiveTick < _timing.TickAt(envelope.Received))
                            {
                                ordered = false; // a later input already took effect earlier: stays refused
                            }
                        }
                    }

                    if (ordered && envelope.Received < _timing.InputDeadline(moved))
                    {
                        tick = moved;
                        result = Admission.Admitted;
                        fallback = true;
                        LateInputsRetimed++;
                        _lastRetimed[input.Key.Player] = (input.Key.Epoch, input.Key.Sequence, moved);
                    }
                }
            }

            var receipt = new InputReceipt(input, result, envelope.Received, tick, fallback);

            if (result == Admission.Admitted)
            {
                _pendingInputs.Add(receipt);
                _admittedMax[stream] = (Math.Max(high.Sequence, input.Key.Sequence),
                    Math.Max(high.TimeUs, input.ClientTimeUs), Math.Max(high.Tick, tick));
                int player = input.Key.Player;
                _latestInputTick[player] = _latestInputTick.TryGetValue(player, out var latest) ? Math.Max(latest, tick) : tick;

                if (_timing.ServerInputApproval && player != HostPlayer && input.Kind == InputKind.Controls)
                {
                    // v160 plan A: the approval the host would send for this participant's input, minted here at the same tick. Its own
                    //  negative sequence range (below the host self-approvals, which use -input sequence) never meets a real proposal.
                    var approval = new HostProposal(
                        EncounterId,
                        HostEpoch,
                        -(1L << 40) - (++_serverApprovalSequence),
                        tick,
                        player,
                        100,
                        input.Key);
                    // Server-minted negative IDs cannot be submitted by a valid host. The input
                    // ledger still handles duplicate controls and we still charge the full budget.
                    if (ServerDrivenForest) _implicitApprovals++;
                    else _proposals.Add(approval.Id, (approval, Admission.Admitted));
                    _pendingProposals.Add(approval);
                    ServerApprovedInputs++;
                }
                else if (_timing.HostSelfApproval && player == HostPlayer && input.Kind == InputKind.Controls)
                {
                    // v136 host self-approval: the same proposal the host would send for its own input, minted here (negative sequence:
                    //  never collides with a real host proposal); the host's later explicit copy is ignored as a duplicate.
                    var self = new HostProposal(EncounterId, HostEpoch, -input.Key.Sequence, tick, player, 100, input.Key);

                    if (DirectControls || !_proposals.ContainsKey(self.Id))
                    {
                        if (ServerDrivenForest) _implicitApprovals++;
                        else _proposals.Add(self.Id, (self, Admission.Admitted));
                        _pendingProposals.Add(self);
                    }
                }
                else if (input.Kind == InputKind.Attack || input.Kind == InputKind.Controls)
                {
                    _unanswered.Add(input.Key);
                }
            }

            // Unauthenticated keys cannot reserve another player's legitimate input identity.
            if (result != Admission.WrongEncounter && result != Admission.WrongSession)
            {
                _records.Add(input.Key, receipt);
                if (DirectControls)
                {
                    _history.Enqueue(input.Key);
                    RetireInputs();
                }
            }

            _receipts.Enqueue(receipt);
        }

        private void AdmitProposal(Envelope envelope)
        {
            var p = envelope.Proposal!.Value;
            Admission result = Admission.Admitted;

            if (p.Encounter != EncounterId)
            {
                result = Admission.WrongEncounter;
            }
            else if (!Active(envelope.Session) || envelope.Session.Player != HostPlayer || p.HostEpoch != HostEpoch)
            {
                result = Admission.WrongHost;
            }
            else if (_proposals.TryGetValue(p.Id, out var original))
            {
                _proposalReceipts.Enqueue((p, p.Equals(original.Proposal) ? Admission.Duplicate : Admission.Conflict, envelope.Received));
                return;
            }
            // v136: with host self-approval the host's own explicit copy for its own input is a duplicate of the server-minted approval
            //  (often arriving after that tick is already final) -- never a rejection
            else if (p.Origin.HasValue && p.Definition == 100 && p.Actor == p.Origin.Value.Player &&
                (p.Actor == HostPlayer
                    ? _timing.HostSelfApproval
                    : _timing.ServerInputApproval) &&   // v160 plan A: the same for every participant
                _records.TryGetValue(
                    p.Origin.Value,
                    out var selfInput) && selfInput.Result == Admission.Admitted && selfInput.Input.Kind == InputKind.Controls)
            {
                _proposalReceipts.Enqueue((p, Admission.Duplicate, envelope.Received));
                return;
            }
            else if (p.Sequence < 1 || p.StartTick < 1 || !_final.Fighters.TryGetValue(p.Actor, out var actor) ||
                !_rules.TryAttack(p.Definition, out var def) || def.FromBoss != actor.IsBoss ||
                (actor.IsBoss && p.Origin.HasValue) || (!actor.IsBoss && (!p.Origin.HasValue ||
                    p.Origin.Value.Player != p.Actor || p.Origin.Value.Encounter != EncounterId)))
            {
                result = Admission.Invalid;
            }
            else
            {
                try
                {
                    long receiveTick = _timing.TickAt(envelope.Received);

                    if (p.StartTick > receiveTick + _timing.MaxFutureTicks)
                    {
                        result = Admission.Invalid;
                    }
                    else if (p.StartTick <= _final.Tick || envelope.Received >= _timing.ProposalDeadline(p.StartTick))
                    {
                        result = Admission.TooLate;
                    }
                    // Boss telegraphs are scheduled in the future, never invented as past damage.
                    else if (actor.IsBoss && p.StartTick <= receiveTick)
                    {
                        result = Admission.TooLate;
                    }
                }
                catch (OverflowException)
                {
                    result = Admission.Invalid;
                }
            }

            if (result != Admission.WrongEncounter && result != Admission.WrongHost)
            {
                _proposals.Add(p.Id, (p, result));
                if (result == Admission.Admitted) _pendingProposals.Add(p);
            }

            if (result != Admission.WrongEncounter && result != Admission.WrongHost && p.Origin.HasValue)
            {
                _unanswered.Remove(p.Origin.Value);
            }

            _proposalReceipts.Enqueue((p, result, envelope.Received));
        }

        public InputReceipt[] DrainInputReceipts()
        {
            var result = _receipts.ToArray();
            _receipts.Clear();
            return result;
        }

        public (HostProposal Proposal, Admission Result, long ReceivedUs)[] DrainProposalReceipts()
        {
            var result = _proposalReceipts.ToArray();
            _proposalReceipts.Clear();
            return result;
        }

        public CombatEvent[] DrainCommittedEvents()
        {
            var result = _committed.ToArray();
            _committed.Clear();
            return result;
        }
    }
}
