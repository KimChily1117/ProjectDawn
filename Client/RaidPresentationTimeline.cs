using System;
using System.Collections.Generic;
using System.Linq;
using DnfRaidDemo;
using ProjectDawn.Combat;
using SimEvent = DnfRaidDemo.CombatEvent;

namespace ProjectDawn.Network
{
    // Display-only projection of server-confirmed schedules. Never publishes combat state.
    public sealed class RaidPresentationTimeline
    {
        private sealed class LocalInput
        {
            public long Sequence, Tick;
            public PlayerCommand Command;
            public bool Rejected;
        }
        private readonly int slot;
        private readonly Dictionary<long, LocalInput> inputs = new Dictionary<long, LocalInput>();

        private sealed class RemoteGuard
        {
            public int Slot;
            public long Epoch, Sequence, Tick;
        }
        private readonly Dictionary<string, RemoteGuard> remoteGuards = new Dictionary<string, RemoteGuard>();

        private static string RemoteKey(int actor, long epoch, long sequence) => actor + "/" + epoch + "/" + sequence;

        // A server-admitted input is not a hit confirmation; used solely by disposable presentation.
        public void TrackRemoteGuard(int actor, long epoch, long sequence, long tick)
        {
            if (actor < 0 || actor == slot || tick < 1)
            {
                return;
            }

            var key = RemoteKey(actor, epoch, sequence);

            if (remoteGuards.Count >= 512 && !remoteGuards.ContainsKey(key))
            {
                return;
            }

            remoteGuards[key] = new RemoteGuard { Slot = actor, Epoch = epoch, Sequence = sequence, Tick = tick };
        }

        public void RejectRemoteGuard(int actor, long epoch, long sequence) => remoteGuards.Remove(RemoteKey(actor, epoch, sequence));
        private readonly HashSet<int> activated = new HashSet<int>();
        private readonly HashSet<string> feedback = new HashSet<string>();
        public const int MaxProjectionTicks = 60;
        public event Action<SimEvent> Feedback;
        // v166 (user 2026-11-13, found by RollbackSeedTests): an effect shown for a prediction that the replay no longer produces --
        //  its input was refused -- is taken out of the once-only journal, so the next real hit (same action number on the restored
        //  state, hence the same key) is shown again. FeedbackRetracted tells the presentation which shown effect was a misprediction.
        //  A key is judged only while it is still ahead of the confirmed state and inside this frame's replay.
        public event Action<string> FeedbackRetracted;
        // v170 (user 2026-11-13: "이미 서버에서 결정된 보스 패턴을 클라이언트 예측 재시뮬레이션에서도 정확히 시작"), switch PredictPatterns (off):
        //  the replay used to step with "no approved pattern", so a pattern whose start tick lay inside the replay never started
        //  in the prediction. With the switch on, a pattern (and a room mark round) that the CONFIRMED state has already selected is
        //  started at its tick with the program the server itself builds (RaidContentRules.PatternProgram / RoomProgram). Nothing is
        //  selected here: a selection the replay makes by itself is never executed. Display only -- HP and damage stay confirmed.
        //  Every predicted start is checked against the confirmed one when it arrives; a different program (a host running another
        //  script while the server does not build the programs itself) turns the prediction off for the rest of the raid.
        public bool PredictPatterns;

        public bool PatternPredictionOff
        {
            get; private set;
        }
        public string PatternPredictionOffReason { get; private set; } = "";

        public int PredictedPatternStarts
        {
            get; private set;
        }

        public int PatternsConfirmedEqual
        {
            get; private set;
        }

        public int PatternsMismatched
        {
            get; private set;
        }

        public int PatternsNotStarted
        {
            get; private set;
        }

        public int PredictedRoomRounds
        {
            get; private set;
        }
        // set by the last projection: a pattern start inside the replay that the confirmed state does not show yet
        public int ShownPredictedPatternTick { get; private set; } = -1;
        public int ShownPredictedPattern { get; private set; } = -1;

        public int ShownPredictedZones
        {
            get; private set;
        }
        private readonly Dictionary<int, (int Pattern, string Program)> predictedPatterns = new Dictionary<int, (int, string)>();
        // v176 (user 2026-11-13: "예측 확장 진행"), switch PredictLowAttacks (off): Anima phase 1's low / mid attacks are started by the
        //  simulation's own scheduler (RaidSimulation.AnimaAi), so the replay already starts them at their tick -- the display merely
        //  did not take the areas the replay created. With the switch on, the areas (clock zone = the body ANI's clock, warnings) a
        //  running low / mid attack creates inside the replay are shown at once. Display only, exactly like the v170 pattern areas:
        //  hits, guards and activation feedback still come from the confirmed area when it arrives.
        //  Not taken: the four area kinds aimed at where the other players stand at that moment (the replay has no inputs of theirs --
        //  NabelContentTests LowAttackReplayStudy: BcReturn 76 of 109 different, ClLine 6 of 26; every other tag 0 different).
        //  Each predicted attack start (its clock zone) is settled against the confirmed state: equal / different / never started
        //  (cancelled by a neutralize or groggy the replay could not know).
        public bool PredictLowAttacks;

        public int PredictedLowStarts
        {
            get; private set;
        }

        public int LowConfirmedEqual
        {
            get; private set;
        }

        public int LowMismatched
        {
            get; private set;
        }

        public int LowNotStarted
        {
            get; private set;
        }

        public int ShownPredictedLowZones
        {
            get; private set;
        }
        private readonly Dictionary<string, (int Tick, string Shape)> predictedLow = new Dictionary<string, (int, string)>();

        public static bool LowAttackArea(string tag) => tag != null
            && tag.StartsWith("AnimaWl", StringComparison.Ordinal)
            && tag != RaidSimulation.AnimaBcReturn
            && tag != RaidSimulation.AnimaBcReturnParry
            && tag != RaidSimulation.AnimaClLine
            && tag != RaidSimulation.AnimaClLineParry;

        static bool LowClock(string tag) => tag.EndsWith("Clock", StringComparison.Ordinal);

        // Most of these attacks open toward the side of the boss the CLOSEST player stands on (RaidSimulation.ClosestAlivePlayer), and the
        //  replay only knows where the other players were at the confirmed tick (RollbackSeedTests LowAttackPrediction: without this
        //  rule 2 of 7 predicted starts were mirrored). So an attack is only shown early while that side cannot change within the
        //  replayed ticks: the closest player is farther from the boss's x than anybody can run in that time, and nobody on the other
        //  side can become the closest. Otherwise the attack appears with the confirmed state, as before.
        public int LowHeldBack
        {
            get; private set;
        }
        private readonly HashSet<string> heldLow = new HashSet<string>();
        // v177 (user 2026-11-13: "화면이 점멸"): an area shown early must stay until the confirmed state takes over. Two things made it
        //  come and go: the side rule was asked again every frame (latched per attack now: settledLow), and a display tick that
        //  stepped back before the area's creation tick dropped it for that frame (carried over now: lastLow, until the confirmed
        //  state has reached its creation tick or shows a neutralize / groggy).
        private readonly HashSet<string> settledLow = new HashSet<string>();
        private Dictionary<string, (AttackZone Zone, int Created, int Target)> lastLow = new Dictionary<string, (AttackZone, int, int)>();

        public int LowCarriedOver
        {
            get; private set;
        }

        static bool LowAimSettled(RaidSimulation final, int ticks)
        {
            float margin = ticks * RaidSimulation.FixedStep * RaidDashAttack.RunSpeed * 1.6f;
            PlayerState closest = null;
            float best = float.MaxValue;

            foreach (var p in final.Players)
            {
                if (p.Hp <= 0 || p.RoomId != RaidSimulation.BossRoom)
                {
                    continue;
                }

                float d = (p.Position - final.Boss.Position).magnitude;

                if (d < best)
                {
                    best = d;
                    closest = p;
                }
            }

            if (closest == null)
            {
                return false;
            }

            float dx = closest.Position.x - final.Boss.Position.x;

            if (Math.Abs(dx) <= margin)
            {
                return false;
            }

            foreach (var p in final.Players)
            {
                if (p == closest || p.Hp <= 0 || p.RoomId != RaidSimulation.BossRoom)
                {
                    continue;
                }

                bool other = (p.Position.x - final.Boss.Position.x < 0) != (dx < 0)
                    || Math.Abs(p.Position.x - final.Boss.Position.x) <= margin;

                if (other && (p.Position - final.Boss.Position).magnitude - best <= 2 * margin)
                {
                    return false;
                }
            }

            return true;
        }

        static int LowBirth(int tick, AttackZone z) => tick - (int)Math.Round(z.Age / RaidSimulation.FixedStep);

        static string LowShape(AttackZone z) => z.Facing + "/" + Math.Round(z.Center.x * 50) + "/" + Math.Round(z.Center.y * 50);

        private static string Steps(BossPatternStep[] steps) => string.Join(";", steps.Select(s => s.Kind + "," + s.Tick + "," + s.Target));

        // v167b: a shown effect stays 'unconfirmed' until the confirmed state itself carries its event (then it is real), or until
        //  it is known not to have happened: the press that caused it was refused, or the replay has not produced it for
        //  FeedbackGraceTicks of confirmed progress (a refusal can reach the client after the confirmed state has passed the tick).
        //  A press the server moved to a later tick is neither: its effects wait for the replay at the new tick.
        //  v167c: the same key can be predicted again for a NEW attempt -- a press was lost and a later press starts the same
        //  action number. It is a new attempt when another press starts the action and the effect would now fall more than
        //  FeedbackGraceTicks after the tick it was shown at: the earlier showing is retracted and the effect is shown again.
        //  v168: a timeout needs evidence -- a confirmed state from the time its event would still have been listed (events stay 1.6 s)
        //  was looked at and did not have it. After a delivery gap longer than that nothing can be said: the entry is dropped quietly.
        private sealed class ShownEffect
        {
            public int Tick, ShownTick, MissingSince = -1;
            public long Owner;
            public bool Moved, Looked;
        }
        public const int ConfirmedEventTicks = 90;

        public int UndecidedFeedback
        {
            get; private set;
        }
        private readonly Dictionary<string, ShownEffect> unconfirmedFeedback = new Dictionary<string, ShownEffect>();
        private readonly HashSet<long> refusedInputs = new HashSet<long>();
        private readonly Dictionary<long, int> movedInputs = new Dictionary<long, int>();
        // 30 ticks = 0.5 s: longer than the latest a re-timed press can be applied (plan B: 0.35 s) plus its acknowledgement
        public const int FeedbackGraceTicks = 30;

        public int RetractedFeedback
        {
            get; private set;
        }
        // v168 measurement: why the last retraction happened -- "Refused" (its press was refused), "Timeout" (the confirmed state went
        //  FeedbackGraceTicks past the predicted tick without the event), "NewAttempt" (another press, much later, same key)
        public string LastRetractReason { get; private set; } = "";

        public int LastRetractPredictedTick
        {
            get; private set;
        }

        public int LastRetractConfirmedTick
        {
            get; private set;
        }

        public long LastRetractOwner
        {
            get; private set;
        }
        private readonly Queue<KeyValuePair<string, int>> feedbackOrder = new Queue<KeyValuePair<string, int>>();
        public int FeedbackJournalSize => feedback.Count;
        public int FeedbackUnconfirmedSize => unconfirmedFeedback.Count;
        public event Action<AttackZone, long, long, PlayerState> Activated;
        // 2026-12-01 nabel-stutter (default off, client arg --predict-solo-mobs): in a one-player raid the mob rooms' monsters are
        //  drawn from the projection on the display tick (NabelObjectivePresentation.ApplyMobs). Display only.
        public bool PredictSoloMobs;

        public int DisplayTick
        {
            get; private set;
        }

        public bool Clamped
        {
            get; private set;
        }

        public RaidPresentationTimeline(int localSlot)
        {
            slot = localSlot;
        }

        public void Track(long sequence, long tick, PlayerCommand command)
        {
            inputs[sequence] = new LocalInput { Sequence = sequence, Tick = tick, Command = Copy(command, true) };

            if (inputs.Count > 512)
            {
                throw new InvalidOperationException("Prediction input history exceeded bound");
            }
        }

        public void Acknowledge(long sequence, long tick, bool accepted)
        {
            if (!accepted)
            {
                refusedInputs.Add(sequence);
            }

            if (inputs.TryGetValue(sequence, out var input))
            {
                if (!accepted)
                {
                    rejectedSince = true;
                }
                else if (input.Tick != tick)
                {
                    retimedSince = true;
                    movedInputs[sequence] = (int)(tick - input.Tick);
                }

                input.Rejected = !accepted;

                if (accepted)
                {
                    input.Tick = tick;
                }
            }
        }

        public void Reject(long sequence)
        {
            refusedInputs.Add(sequence);

            if (inputs.TryGetValue(sequence, out var input))
            {
                input.Rejected = true;
                rejectedSince = true;
            }
        }
        // v164 measurement only (user 2026-11-12: "위치 튐이 스킬 강제 이동인지, 서버 권위 위치 보정인지, 시뮬레이션 불일치인지 분류"):
        //  every projection replays from the confirmed state, so the local character's predicted position for a tick can change
        //  between two projections. CorrectionDistance is the largest such change of this projection (same tick, old vs new
        //  prediction); ConfirmError is the distance between the confirmed position and what had been predicted for that tick.
        //  Nothing here feeds back into the prediction.
        private Dictionary<int, RaidVector> lastPath = new Dictionary<int, RaidVector>();
        private bool rejectedSince, retimedSince;

        public float CorrectionDistance
        {
            get; private set;
        }

        public int CorrectionTick
        {
            get; private set;
        }
        public string CorrectionReason { get; private set; } = "";

        public float ConfirmError
        {
            get; private set;
        }

        public int ConfirmTick
        {
            get; private set;
        }

        // ticks re-simulated by the last projection and the size of the local input history it replays from
        public int ReplayTicks
        {
            get; private set;
        }

        public int PendingInputs
        {
            get; private set;
        }

        public long TrackedTick(long sequence) => inputs.TryGetValue(sequence, out var input) ? input.Tick : -1;

        private static float Gap(RaidVector a, RaidVector b)
        {
            float x = a.x - b.x, y = a.y - b.y;
            return (float)Math.Sqrt(x * x + y * y);
        }

        RaidSimulation.ProjectionBuffer replayBuffer, displayBuffer;

        // Public snapshots stay independently owned even after later projections.
        public RaidSimulation Project(RaidSimulation final, long serverTick) => ProjectCore(final, serverTick, false);

        // PROJECT RULE: the transport consumes this result synchronously. Never give the
        // speculative tick and the confirmed display copy the same mutable array.
        public RaidSimulation ProjectFrame(RaidSimulation final, long serverTick)
        {
            if (replayBuffer == null)
            {
                replayBuffer = new RaidSimulation.ProjectionBuffer();
                displayBuffer = new RaidSimulation.ProjectionBuffer();
            }
            return ProjectCore(final, serverTick, true);
        }

        RaidSimulation ProjectCore(RaidSimulation final, long serverTick, bool transient)
        {
            if (final.Mode != EncounterMode.Fighting)
            {
                return final.Clone();
            }

            long wanted = Math.Max(final.TickIndex, serverTick);
            Clamped = wanted > final.TickIndex + MaxProjectionTicks;
            int target = (int)Math.Min(wanted, final.TickIndex + MaxProjectionTicks);
            // Preserve the last held input before the snapshot; all older input decisions are in the snapshot.
            var held = inputs.Values.Where(i => !i.Rejected && i.Tick <= final.TickIndex)
                .OrderBy(i => i.Tick)
                .ThenBy(i => i.Sequence)
                .LastOrDefault();

            foreach (var key in inputs.Where(p => p.Value.Tick <= final.TickIndex && p.Value != held).Select(p => p.Key).ToArray())
            {
                inputs.Remove(key);
            }

            var pending = inputs.Values.Where(i => !i.Rejected && i.Tick > final.TickIndex).GroupBy(i => i.Tick)
                            .ToDictionary(g => g.Key, g => g.OrderBy(i => i.Sequence).ToArray());

            foreach (var key in remoteGuards.Where(p => p.Value.Tick <= final.TickIndex).Select(p => p.Key).ToArray())
            {
                remoteGuards.Remove(key);
            }

            var guardInputs = remoteGuards.Values.Where(g => g.Slot < final.Players.Count && g.Tick > final.TickIndex && g.Tick <= target)
                            .GroupBy(g => g.Tick).ToDictionary(g => g.Key, g => g.OrderBy(v => v.Slot).ThenBy(v => v.Sequence).ToArray());
            var replayedGuards = new HashSet<int> { slot };

            // A snapshot may finalize the input several ticks before its impact.
            // Continue predicting from an actually active, confirmed perfect guard;
            // a later cancelled/expired snapshot automatically removes this proof.
            foreach (var actor in final.Players.Where(p => p.Id != slot && p.Guard.LastPressTick >= 0 &&
                p.Guard.LastPressTick <= final.TickIndex && p.Guard.ActiveUntil > final.TickIndex && p.Guard.PerfectUntil > final.TickIndex))
            {
                replayedGuards.Add(actor.Id);
            }

            var prediction = transient ? replayBuffer.CopyOf(final) : final.Clone();
            var path = new Dictionary<int, RaidVector>();
            float worst = 0;
            int worstTick = 0;
            var produced = new HashSet<string>();
            long acting = 0; // the last replayed press that can start an action
            // v170: settle earlier predicted pattern starts against this confirmed state
            ShownPredictedPatternTick = -1;
            ShownPredictedPattern = -1;
            ShownPredictedZones = 0;

            if (predictedPatterns.Count > 0)
            {
                foreach (var known in predictedPatterns.ToArray())
                {
                    if (final.ProgramPattern >= 0 && final.ProgramStart == known.Key)
                    {
                        if (final.ProgramPattern == known.Value.Pattern && Steps(final.ProgramSteps) == known.Value.Program)
                        {
                            PatternsConfirmedEqual++;
                        }
                        else
                        {
                            PatternsMismatched++;
                            PatternPredictionOff = true;
                            PatternPredictionOffReason = "confirmed pattern " + final.ProgramPattern + " [" + Steps(final.ProgramSteps) + "] at tick " + known.Key + " differs from the predicted " + known.Value.Pattern + " [" + known.Value.Program + "]";
                        }

                        predictedPatterns.Remove(known.Key);
                    }
                    else if (final.TickIndex > known.Key + 60)
                    {
                        PatternsNotStarted++;
                        predictedPatterns.Remove(known.Key);
                    } // the server did not start it (phase change, stagger ...)
                }
            }

            bool patterns = PredictPatterns && !PatternPredictionOff;
            bool roomPredicted = false;
            int patternStartedAt = -1;
            bool low = PredictLowAttacks && final.IsNabel && final.NabelStage == 0 && final.NabelBossPhase == 1;
            ShownPredictedLowZones = 0;
            HashSet<int> finalZones = low ? new HashSet<int>(final.Zones.Select(z => z.Id)) : null;
            Dictionary<int, string> lowKeys = low ? new Dictionary<int, string>() : null;
            Dictionary<string, int> lowCount = low ? new Dictionary<string, int>() : null;
            Dictionary<int, int> lowCreated = low ? new Dictionary<int, int>() : null;

            if (predictedLow.Count > 0)
            {
                foreach (var known in predictedLow.ToArray())
                { // settle earlier predicted attack starts
                    AttackZone seen = null;

                    foreach (var z in final.Zones)
                    {
                        if (!z.FromPlayer
                            && z.Tag != null
                            && known.Key.StartsWith(z.Tag, StringComparison.Ordinal)
                            && z.Tag + "|" + LowBirth(final.TickIndex, z) == known.Key)
                        {
                            seen = z;
                            break;
                        }
                    }

                    if (seen != null)
                    {
                        if (LowShape(seen) == known.Value.Shape)
                        {
                            LowConfirmedEqual++;
                        }
                        else
                        {
                            LowMismatched++;
                        }

                        predictedLow.Remove(known.Key);
                    }
                    else if (final.TickIndex > known.Value.Tick + 30)
                    {
                        LowNotStarted++;
                        predictedLow.Remove(known.Key);
                    }
                }
            }

            // warning areas a running pattern creates inside the replay (the confirmed state does not have them yet)
            HashSet<int> knownZones = patterns || low
                ? new HashSet<int>(final.Zones.Select(z => z.Id))
                : null,
                patternZones = patterns || low ? new HashSet<int>() : null;
            var starter = new Dictionary<int, long>();
            int actionBefore = slot < final.Players.Count
                ? final.Players[slot].ActionSequence
                : 0; // action number -> the press that started it in this replay
            ConfirmTick = final.TickIndex;
            ConfirmError = slot < final.Players.Count && lastPath.TryGetValue(final.TickIndex, out var foreseen)
                ? Gap(foreseen, final.Players[slot].Position)
                : 0;

            if (slot < final.Players.Count)
            {
                path[final.TickIndex] = final.Players[slot].Position;
            }

            var splitVisual = new AnimaSplitVisualPrediction(final, slot);
            // The first rendered frame may be a few ticks after impact. Audit the
            // pose at impact, before a short dodge immunity expires in that gap.
            var activationStates = new Dictionary<int, PlayerState>();

            if (final.TickIndex >= target - 4)
            {
                activationStates[final.TickIndex] = prediction.Players[slot].Clone();
            }

            int personalTarget = target;
            // v118 (user 2026-11-11: 반응성 때문에 원작 느낌으로, 서버랑 검사해서 롤백): monsters hit by the local player's own
            //  predicted contacts are shown in their predicted state (HP, hit stun, push, launch, death) at once.
            var ownMobHits = new HashSet<int>();
            long ownBossDamage = 0; // 2026-12-11 integer boss HP (RaidHp): each predicted own hit is a whole number

            // Keep local jump height on the same tick as enemy activation, never one tick ahead.
            for (int tick = final.TickIndex + 1; tick <= personalTarget; tick++)
            {
                PlayerCommand command = held != null && tick <= held.Tick + RaidContentState.HoldTicks
                    ? Copy(held.Command, false)
                    : held != null && tick <= held.Tick + RaidContentState.MoveTicks
                    ? RaidContentState.MovementOnly(held.Command)
                    : new PlayerCommand { PlayerId = slot };

                if (pending.TryGetValue(tick, out var next))
                {
                    foreach (var input in next)
                    {
                        held = input;

                        if (input.Command.Skills != 0
                            || input.Command.Basic
                            || input.Command.Jump
                            || input.Command.Dash
                            || input.Command.Guard
                            || input.Command.MuseNote != 0)
                        {
                            acting = input.Sequence;
                        }

                        var edge = Copy(input.Command, true);
                        MuseNoteInputQueue.Enqueue(prediction.Players[slot], edge.MuseNote);
                        command = MuseNoteInputQueue.Merge(command, edge);
                    }
                }

                MuseNoteInputQueue.Consume(prediction.Players[slot], command, tick, prediction.CinematicActive);
                var splitZones = !Clamped && splitVisual.Track ? splitVisual.Before(prediction) : null;
                var commands = new List<PlayerCommand> { command };

                if (guardInputs.TryGetValue(tick, out var remote))
                {
                    foreach (var guard in remote)
                    {
                        replayedGuards.Add(guard.Slot);

                        if (!commands.Any(c => c.PlayerId == guard.Slot))
                        {
                            commands.Add(new PlayerCommand { PlayerId = guard.Slot, Guard = true });
                        }
                    }
                }

                int approved = -1;
                string program = "", roomProgram = "";

                if (patterns)
                {
                    // the same conditions the server step checks, and only for a selection that is in the confirmed state
                    if (!prediction.IsNabelPatternLocked(tick) && prediction.PendingPattern >= 0 && prediction.PendingPatternTick == tick &&
                       final.PendingPattern == prediction.PendingPattern && final.PendingPatternTick == tick && final.SelectionOrdinal == prediction.SelectionOrdinal)
                    {
                        approved = prediction.PendingPattern;
                        program = RaidContentRules.PatternProgram(prediction, prediction.BattlePartySize);
                        patternStartedAt = tick;
                    }

                    if (prediction.RoomsEnabled && prediction.PendingRoomMarkTick == tick && final.PendingRoomMarkTick == tick)
                    {
                        roomProgram = RaidContentRules.RoomProgram(prediction);
                        roomPredicted = roomProgram.Length > 0;
                    }
                }

                prediction.NetworkTick(commands.ToArray(), approved, program, roomProgram);

                if (approved >= 0)
                {
                    if (prediction.ProgramPattern == approved && prediction.ProgramStart == tick)
                    {
                        if (!predictedPatterns.ContainsKey(tick))
                        {
                            predictedPatterns[tick] = (approved, program);
                            PredictedPatternStarts++;
                        }
                    }
                    else
                    {
                        patternStartedAt = -1; // the simulation refused it (not expected): nothing predicted
                    }
                }

                if (patterns || low)
                {
                    bool running = patterns
                        && prediction.ProgramPattern >= 0,
                        lowRunning = low && prediction.AnimaLowRunning,
                        lowSettled = false;

                    if (lowRunning)
                    { // the running attack's clock: confirmed = its side is known; started inside the replay = the side was chosen from
                        //  positions (tick of its start - confirmed tick) old
                        AttackZone clock = null;

                        foreach (var c in prediction.Zones)
                        {
                            if (!c.FromPlayer
                                && c.Age >= 0
                                && LowAttackArea(c.Tag)
                                && LowClock(c.Tag)
                                && (clock == null || c.Age < clock.Age))
                            {
                                clock = c;
                            }
                        }

                        if (clock != null)
                        {
                            string attack = clock.Tag + "|" + LowBirth(tick, clock);
                            lowSettled = finalZones.Contains(clock.Id)
                                || settledLow.Contains(attack)
                                || LowAimSettled(final, Math.Max(0, LowBirth(tick, clock) - final.TickIndex));

                            if (lowSettled)
                            {
                                settledLow.Add(attack);
                            }
                        }
                    }

                    foreach (var z in prediction.Zones)
                    {
                        if (knownZones.Add(z.Id) && !z.FromPlayer)
                        {
                            if (running && z.Tag != "RoomBurn" && z.Tag != "RoomMeteorImpact" && z.Tag != "ChargeTrail")
                            {
                                patternZones.Add(z.Id);
                            }
                            else if (lowRunning && LowAttackArea(z.Tag))
                            {
                                if (!lowSettled)
                                {
                                    if (LowClock(z.Tag) && heldLow.Add(z.Tag + "|" + LowBirth(tick, z)))
                                    {
                                        LowHeldBack++;
                                    }

                                    continue;
                                }

                                patternZones.Add(z.Id);
                                {
                                    string k0 = z.Tag + "|" + tick + "|" + z.SourceAction;
                                    lowCount.TryGetValue(k0, out int n);
                                    lowCount[k0] = n + 1;
                                    lowKeys[z.Id] = k0 + "|" + n;
                                    lowCreated[z.Id] = tick;
                                }

                                if (LowClock(z.Tag))
                                {
                                    string key = z.Tag + "|" + LowBirth(tick, z);

                                    if (!predictedLow.ContainsKey(key))
                                    {
                                        predictedLow[key] = (tick, LowShape(z));
                                        PredictedLowStarts++;
                                    }
                                }
                            }
                        }
                    }
                }

                // the start of a pattern / room mark round, named by its tick, goes through the same once-only journal as every effect
                if (patterns && (approved >= 0 || roomPredicted))
                {
                    foreach (var e in prediction.Events)
                    {
                        if (e.Age == 0 && RaidPartyPresentationPolicy.PatternStart(e))
                        {
                            string key = RaidPartyPresentationPolicy.PatternKey(e.Kind, tick);
                            produced.Add(key);

                            if (!unconfirmedFeedback.TryGetValue(key, out var started))
                            {
                                unconfirmedFeedback[key] = started = new ShownEffect { ShownTick = tick };
                            }

                            started.Tick = tick;
                            started.MissingSince = -1;

                            if (feedback.Add(key))
                            {
                                feedbackOrder.Enqueue(new KeyValuePair<string, int>(key, tick));
                                var copy = e.Clone();
                                copy.FeedbackKey = key;
                                Feedback?.Invoke(copy);

                                if (e.Kind == "RoomPattern")
                                {
                                    PredictedRoomRounds++;
                                }
                            }
                        }
                    }
                }

                {
                    int actionNow = prediction.Players[slot].ActionSequence;

                    if (actionNow != actionBefore)
                    {
                        starter[actionNow] = acting;
                        actionBefore = actionNow;
                    }
                }
                {
                    var at = prediction.Players[slot].Position;
                    path[tick] = at;

                    if (lastPath.TryGetValue(tick, out var was))
                    {
                        float gap = Gap(was, at);

                        if (gap > worst)
                        {
                            worst = gap;
                            worstTick = tick;
                        }
                    }
                }

                if (splitZones != null)
                {
                    splitVisual.Observe(prediction, splitZones, replayedGuards);
                }

                if (tick >= target - 4)
                {
                    activationStates[tick] = prediction.Players[slot].Clone();
                }

                // Remote contact is cosmetic and comes only from already-confirmed attack zones.
                // HP and the final hit result still come from the authoritative snapshot.
                foreach (var e in prediction.Events)
                {
                    if (e.Age == 0 && e.Kind == "Damage" && e.SourceId == slot && e.TargetId < 0 && e.Value > 0)
                    {
                        ownBossDamage += RaidHp.Round(e.Value);
                    }
                }

                foreach (var e in prediction.Events)
                {
                    if (e.Age == 0 && RaidPartyPresentationPolicy.PredictMobContact(e, slot))
                    {
                        int mob = RaidPartyPresentationPolicy.MobOfContact(e);

                        if (mob >= 0)
                        {
                            ownMobHits.Add(mob);
                        }
                    }
                }

                foreach (var e in prediction.Events.Where(e => RaidPartyPresentationPolicy.PredictFeedback(e, slot, Clamped)))
                {
                    if (!string.IsNullOrEmpty(e.FeedbackKey))
                    {
                        produced.Add(e.FeedbackKey);
                        // the press that started the action this effect belongs to (own effects); 0 = not known in this replay
                        long owner = 0;

                        if (e.SourceId == slot || e.Kind == "Skill" && e.TargetId == slot)
                        {
                            starter.TryGetValue(e.Kind == "Skill" ? prediction.Players[slot].ActionSequence : e.SourceAction, out owner);
                        }

                        if (!unconfirmedFeedback.TryGetValue(e.FeedbackKey, out var entry))
                        {
                            unconfirmedFeedback[e.FeedbackKey] = entry = new ShownEffect { ShownTick = tick, Owner = owner };
                        }
                        else if (owner != 0
                            && entry.Owner != 0
                            && owner != entry.Owner
                            && tick - entry.ShownTick > FeedbackGraceTicks
                            && feedback.Contains(e.FeedbackKey))
                        {
                            // another press, much later: a new attempt of the same action number
                            LastRetractReason = "NewAttempt";
                            LastRetractPredictedTick = entry.ShownTick;
                            LastRetractConfirmedTick = final.TickIndex;
                            LastRetractOwner = entry.Owner;
                            feedback.Remove(e.FeedbackKey);
                            RetractedFeedback++;
                            FeedbackRetracted?.Invoke(e.FeedbackKey);
                            entry.ShownTick = tick;
                            entry.Owner = owner;
                            entry.Moved = false;
                        }
                        else if (owner != 0 && entry.Owner == 0)
                        {
                            entry.Owner = owner;
                        }

                        if (entry.Tick != tick)
                        {
                            entry.Looked = false;
                        }

                        entry.Tick = tick;
                        entry.MissingSince = -1;

                        if (feedback.Add(e.FeedbackKey))
                        {
                            feedbackOrder.Enqueue(new KeyValuePair<string, int>(e.FeedbackKey, tick));
                            entry.ShownTick = tick;
                            Feedback?.Invoke(e.Clone());
                        }
                    }
                }
            }

            // v167: the journal is trimmed by age -- a key 600 ticks (10 s) behind the confirmed state can never be replayed again
            while (feedbackOrder.Count > 0 && feedbackOrder.Peek().Value < final.TickIndex - 600)
            {
                var old = feedbackOrder.Dequeue().Key;

                if (!unconfirmedFeedback.ContainsKey(old))
                {
                    feedback.Remove(old);
                }
            }

            var confirmedNow = new HashSet<string>();

            foreach (var e in final.Events)
            {
                if (!string.IsNullOrEmpty(e.FeedbackKey))
                {
                    confirmedNow.Add(e.FeedbackKey);
                }
            }

            foreach (var e in final.Events)
            {
                if (RaidPartyPresentationPolicy.PatternStart(e))
                {
                    confirmedNow.Add(RaidPartyPresentationPolicy.PatternKey(
                        e.Kind,
                        final.TickIndex - (int)Math.Round(e.Age / RaidSimulation.FixedStep)));
                }
            }

            foreach (var shown in unconfirmedFeedback.ToArray())
            {
                var s = shown.Value;

                if (confirmedNow.Contains(shown.Key))
                {
                    unconfirmedFeedback.Remove(shown.Key);
                    continue;
                }   // it is in the confirmed state: real
                if (produced.Contains(shown.Key))
                {
                    continue;                                                 // still predicted
                }

                // a clamped (stale) replay does not predict other players' contacts at all, and a tick beyond this frame's
                //  replay was not looked at -- neither absence says anything
                if (Clamped || s.Tick > personalTarget)
                {
                    continue;
                }

                bool refused = refusedInputs.Contains(s.Owner);

                if (!refused && !s.Moved && movedInputs.TryGetValue(s.Owner, out var shift) && shift > 0)
                {
                    s.Tick += shift + 2;
                    s.Moved = true;
                    s.MissingSince = -1;
                    continue;
                } // re-timed, not refused
                if (!refused)
                {
                    if (final.TickIndex >= s.Tick && final.TickIndex - s.Tick <= ConfirmedEventTicks)
                    {
                        s.Looked = true;   // this state would list the event if it had happened
                    }
                    else if (final.TickIndex - s.Tick > ConfirmedEventTicks && !s.Looked)
                    {
                        unconfirmedFeedback.Remove(shown.Key);
                        UndecidedFeedback++;
                        continue;
                    } // too old to tell: keep what was shown
                    if (s.MissingSince < 0)
                    {
                        s.MissingSince = final.TickIndex;
                    }

                    // counted from the tick the effect was predicted for, never from the press: a later hit of a multi-hit cast is
                    //  not 'missing' before its own tick has come, and a press applied a little later still brings it
                    if (final.TickIndex - Math.Max(s.MissingSince, s.Tick) < FeedbackGraceTicks)
                    {
                        continue;
                    }
                }

                LastRetractReason = refused ? "Refused" : "Timeout";
                LastRetractPredictedTick = s.Tick;
                LastRetractConfirmedTick = final.TickIndex;
                LastRetractOwner = s.Owner;
                unconfirmedFeedback.Remove(shown.Key);
                feedback.Remove(shown.Key);
                RetractedFeedback++;
                FeedbackRetracted?.Invoke(shown.Key);
            }

            if (refusedInputs.Count > 2048)
            {
                refusedInputs.Clear();
            }

            if (movedInputs.Count > 2048)
            {
                movedInputs.Clear();
            }

            CorrectionDistance = worst;
            CorrectionTick = worstTick;
            ReplayTicks = personalTarget - final.TickIndex;
            PendingInputs = inputs.Count;
            CorrectionReason = worst <= 0
                ? ""
                : rejectedSince ? "InputRejected" : retimedSince ? "InputRetimed" : ConfirmError > .001f ? "ServerState" : "Replay";
            rejectedSince = retimedSince = false;
            lastPath = path;
            var display = transient ? displayBuffer.CopyOf(final) : final.Clone();
            display.Players[slot] = prediction.Players[slot].Clone();
            display.Players[slot].Hp = final.Players[slot].Hp;
            display.Players[slot].MaxHp = final.Players[slot].MaxHp;
            // Local note cursor/gauge may be predicted; party power/status is only confirmed.
            display.Players[slot].MuseBuffs = final.Players[slot].MuseBuffs.Clone();
            display.Players[slot].MusePowerUntilTick = final.Players[slot].MusePowerUntilTick;
            display.Players[slot].MuseSpeedUntilTick = final.Players[slot].MuseSpeedUntilTick;
            display.Players[slot].MusePowerSource = final.Players[slot].MusePowerSource;
            display.Players[slot].MuseSpeedSource = final.Players[slot].MuseSpeedSource;
            display.Players[slot].PotionCharges = final.Players[slot].PotionCharges;
            display.Players[slot].NextPotionTick = final.Players[slot].NextPotionTick;
            // A confirmed remote cast has a known start time. Advance its cosmetic clock,
            // not its HP, ordinary movement, cooldowns, inputs or combat decisions.
            float lead = (target - final.TickIndex) * RaidSimulation.FixedStep;
            int paused = final.PhaseTransitionStartTick >= 0
                ? Math.Max(
                    0,
                    Math.Min(
                        target,
                        final.PhaseTransitionStartTick + RaidSimulation.PhaseTransitionTicks) - Math.Max(
                            final.TickIndex,
                            final.PhaseTransitionStartTick))
                : 0;
            lead = Math.Max(0, lead - paused * RaidSimulation.FixedStep);

            if (paused > 0)
            {
                display.NextRoomMarkTick = prediction.NextRoomMarkTick;
                display.MarkDeadline = prediction.MarkDeadline;
                display.RoomFires = prediction.RoomFires.Select(f => f.Clone()).ToList();
                display.Boss.TransitionTime = prediction.Boss.TransitionTime;
            }

            foreach (var actor in display.Players.Where(p => p.Id != slot))
            {
                actor.ActionPresentationLead = 0;

                if (actor.Hp <= 0 || actor.ActionDuration <= 0)
                {
                    continue;
                }

                // The approved skill lunge has a known velocity and delay. Project only that
                // displacement, never unreceived directional input or speculative knockback.
                bool outrage = actor.ActiveSkill == SkillId.OutrageBreak && actor.OutrageSequence > 0
                    && actor.OutrageSequence == actor.ActionSequence && actor.SkillLeapAge >= 0f && actor.StunTime <= 0f;

                if (outrage)
                {
                    float age = Math.Min(actor.ActionDuration, actor.ActionElapsed + lead * actor.ActionRate);

                    if (actor.SkillLeapAge < RaidOutrage.Impact)
                    {
                        actor.Position = RaidOutrage.FlightPosition(
                            actor.OutrageOrigin,
                            actor.OutrageLanding,
                            actor.SkillLeapAge + lead * actor.ActionRate);
                    }

                    actor.SkillLeapAge += lead * actor.ActionRate;
                    actor.ActionElapsed = age;
                    // The displayed leap and body are already on the projected clock.
                    continue;
                }

                float delay = actor.LungeDelay, remaining = actor.LungeTime, lungeSpeed = actor.LungeSpeed;
                bool stagedLunge = actor.Job == CharacterJob.Berserker && actor.ActionDuration > 0 && !actor.ActionDashAttack
                    && !actor.ActionFrenzy && SkillBook.For(actor, actor.ActiveSkill)?.Lunges != null;

                for (int step = 0; step < target - final.TickIndex - paused; step++)
                {
                    if (delay > 0)
                    {
                        delay = Math.Max(0, delay - RaidSimulation.FixedStep);
                    }
                    else if (remaining > 0 && actor.StunTime <= 0)
                    {
                        // 2026-12-11 a slowing lunge (PlayerState.LungeDecel) is led as the simulation steps it: a staged move
                        //  (SkillDef.Lunges, RaidPcLunge.StepDistance) by the tick's mean speed, the others by the tick's start speed
                        float span = RaidSimulation.FixedStep, distance = lungeSpeed * span;

                        if (stagedLunge)
                        {
                            span = Math.Min(span, remaining);

                            if (actor.LungeDecel != 0)
                            {
                                span = Math.Min(span, lungeSpeed / actor.LungeDecel);
                            }

                            distance = span <= 0 ? 0 : lungeSpeed * span - .5f * actor.LungeDecel * span * span;
                        }

                        actor.Position = new RaidVector(
                            Math.Max(-9, Math.Min(9, actor.Position.x + distance)),
                            actor.Position.y);
                        remaining = Math.Max(0, remaining - RaidSimulation.FixedStep);

                        if (actor.LungeDecel != 0)
                        {
                            float slowed = lungeSpeed - actor.LungeDecel * RaidSimulation.FixedStep;

                            if (slowed * lungeSpeed <= 0)
                            {
                                lungeSpeed = 0;
                                remaining = 0;
                            }
                            else
                            {
                                lungeSpeed = slowed;
                            }
                        }
                    }
                }

                float elapsed = actor.ActionElapsed;
                actor.ActionElapsed = Math.Min(actor.ActionDuration, elapsed + lead * actor.ActionRate);
                actor.ActionPresentationLead = Math.Max(0, actor.ActionElapsed - elapsed);
            }

            display.TickIndex = target;
            display.Elapsed = prediction.Elapsed;
            // A future render tick with an old ball state clamps every arc to its end,
            // then jumps when a snapshot arrives. Advance timer-driven visual states
            // on that same tick; newly split/broken/claimed objectives remain confirmed.
            NabelObjectivePresentation.Apply(final, prediction, display);

            if (!Clamped)
            {
                NabelObjectivePresentation.ApplyMobs(final, prediction, display, ownMobHits, PredictSoloMobs && final.Players.Count == 1);
            }

            // The boss HP bar follows the local player's own predicted hits; a kill is only ever shown once confirmed.
            //  Only the local player's own contacts count: a remote player's confirmed zone stays cosmetic until its HP arrives.
            if (!Clamped && final.Boss.Hp > 0 && ownBossDamage > 0)
            {
                display.Boss.Hp = Math.Max(1L, final.Boss.Hp - ownBossDamage);
            }

            if (!Clamped && splitVisual.Scope)
            {
                splitVisual.Apply(prediction, display, lead);
            }

            // Render the target-following warning and its ball from the same
            // cosmetic projection; authoritative collision stays on the server.
            foreach (var z in display.Zones.Where(z => !z.FromPlayer && z.Tag == "NabelAnimaSplitLanding"))
            {
                var ball = display.NabelObjectives.FirstOrDefault(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaSphere
                    && o.Id == z.SourceAction
                    && o.RoomId == z.RoomId);

                if (ball != null
                    && (ball.State == RaidSimulation.AnimaSplitBounce || ball.State == RaidSimulation.AnimaSplitHalfStartup || ball.State == RaidSimulation.AnimaSplitLanding))
                {
                    z.Center = ball.Destination;
                }
            }

            display.Boss.Position = prediction.Boss.Position;
            display.BossMoveUntil = prediction.BossMoveUntil;
            display.Boss.ActionElapsed = Math.Min(display.Boss.ActionDuration, display.Boss.ActionElapsed + lead);
            // v170: a pattern the replay started and the confirmed state does not have yet -- the boss is shown in the predicted pattern
            //  (its HP, stagger and phase stay confirmed)
            bool patternShown = patternStartedAt >= 0
                && !Clamped
                && prediction.ProgramPattern >= 0
                && prediction.ProgramStart == patternStartedAt
                && !(final.ProgramPattern >= 0 && final.ProgramStart == patternStartedAt);

            if (patternShown)
            {
                var boss = prediction.Boss.Clone();
                boss.Hp = display.Boss.Hp;
                boss.MaxHp = final.Boss.MaxHp;
                boss.Stagger = final.Boss.Stagger;
                boss.StaggerTime = final.Boss.StaggerTime;
                boss.Phase = final.Boss.Phase;
                boss.TransitionTime = display.Boss.TransitionTime;
                display.Boss = boss;
                display.ProgramPattern = prediction.ProgramPattern;
                display.ProgramStart = prediction.ProgramStart;
                display.ProgramIndex = prediction.ProgramIndex;
                display.ProgramSteps = prediction.ProgramSteps.Select(p => new BossPatternStep
                {
                    Kind = p.Kind,
                    Tick = p.Tick,
                    Target = p.Target
                })
                    .ToArray();
                display.BossMoveTarget = prediction.BossMoveTarget;
                ShownPredictedPatternTick = patternStartedAt;
                ShownPredictedPattern = prediction.ProgramPattern;
            }

            if (roomPredicted && !Clamped && final.MarkTargets.Length == 0)
            {
                display.MarkTargets = (int[])prediction.MarkTargets.Clone();
                display.MarkTarget = prediction.MarkTarget;
                display.MarkDeadline = prediction.MarkDeadline;
            }

            display.Events.RemoveAll(e => e.Kind == "MeteorImpact" || e.Kind == "StompImpact");
            // Player skill areas are cosmetic predictions; enemy areas are exclusively from confirmed schedules.
            display.Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == slot);
            display.Zones.AddRange(prediction.Zones.Where(z => z.FromPlayer && z.OwnerId == slot).Select(z => z.Clone()));

            foreach (var zone in display.Zones.Where(z => z.FromPlayer && z.OwnerId != slot).ToArray())
            {
                zone.Age += lead * zone.PlaybackRate;

                if (zone.Follow)
                {
                    var owner = display.Players.FirstOrDefault(p => p.Id == zone.OwnerId);

                    if (owner != null)
                    {
                        zone.Center = owner.Position + zone.Offset;
                    }
                }

                if (zone.Age >= zone.Telegraph + zone.ActiveTime + zone.Recovery)
                {
                    display.Zones.Remove(zone);
                }
            }

            foreach (var zone in display.Zones.Where(z => !z.FromPlayer).ToArray())
            {
                int activationTick = final.TickIndex;
                bool crossing = zone.Age >= zone.Telegraph;

                if (crossing)
                {
                    activationTick = final.TickIndex - (int)Math.Floor((zone.Age - zone.Telegraph) / RaidSimulation.FixedStep);
                }

                for (int tick = final.TickIndex + 1; tick <= target; tick++)
                {
                    if (final.PhaseTransitionStartTick >= 0
                        && tick > final.PhaseTransitionStartTick
                        && tick <= final.PhaseTransitionStartTick + RaidSimulation.PhaseTransitionTicks)
                    {
                        continue;
                    }

                    float previous = zone.Age;
                    zone.Age += RaidSimulation.FixedStep;

                    if (zone.Tag == "NabelAnimaSplitLanding" && previous < zone.Telegraph && zone.Age < zone.Telegraph &&
                       zone.Telegraph - zone.Age <= RaidSimulation.CollisionEpsilon)
                    {
                        zone.Age = zone.Telegraph;
                    }

                    if (previous < zone.Telegraph && zone.Age >= zone.Telegraph)
                    {
                        activationTick = tick;
                        crossing = true;
                    }

                    if (zone.Age >= zone.Telegraph && zone.Age < zone.Telegraph + zone.ActiveTime && zone.Velocity.sqrMagnitude > 0)
                    {
                        zone.Center += zone.Velocity * RaidSimulation.FixedStep;
                    }
                }

                if (crossing && activated.Add(zone.Id) && !display.CinematicActive && !Clamped && target - activationTick <= 4)
                {
                    if (activationStates.TryGetValue(activationTick, out var atImpact))
                    {
                        Activated?.Invoke(zone.Clone(), activationTick, target, atImpact);
                    }

                    if (RaidSimulation.IsStompZone(zone))
                    {
                        Feedback?.Invoke(new SimEvent
                        {
                            RoomId = zone.RoomId,
                            Kind = "StompImpact",
                            Position = display.Boss.Position,
                            Value = zone.Id,
                            TargetId = -1,
                            FeedbackKey = "stomp/" + zone.Id
                        });
                    }

                    if (zone.Tag == "DawnMeteorImpact" || zone.Tag == "RoomMeteorImpact")
                    {
                        Feedback?.Invoke(new SimEvent
                        {
                            RoomId = zone.RoomId,
                            Kind = "MeteorImpact",
                            Position = zone.Center,
                            Value = zone.Id,
                            TargetId = -1,
                            FeedbackKey = "meteor/" + zone.Id
                        });
                    }
                }

                if (zone.Age >= zone.Telegraph + zone.ActiveTime + zone.Recovery)
                {
                    display.Zones.Remove(zone);
                }
            }

            // v170: the warning areas a running pattern created inside the replay -- of a predicted start and of a confirmed start alike:
            //  the program runs by itself once started, the confirmed state merely has not reached that tick. They are already at the
            //  displayed tick. Their impacts stay cosmetic: activation feedback fires when the confirmed area arrives.
            var nowLow = low ? new Dictionary<string, (AttackZone, int, int)>() : null;

            if ((patterns || low) && !Clamped && patternZones.Count > 0)
            {
                foreach (var z in prediction.Zones)
                {
                    if (!patternZones.Contains(z.Id) || display.Zones.Any(d => d.Id == z.Id))
                    {
                        continue;
                    }

                    if (z.Age >= z.Telegraph + z.ActiveTime + z.Recovery)
                    {
                        continue;
                    }

                    var shownZone = z.Clone();
                    display.Zones.Add(shownZone);

                    if (LowAttackArea(z.Tag))
                    {
                        ShownPredictedLowZones++;

                        if (low && lowKeys.TryGetValue(z.Id, out var lk))
                        {
                            nowLow[lk] = (shownZone, lowCreated[z.Id], target);
                        }
                    }
                    else
                    {
                        ShownPredictedZones++;
                    }
                }
            }

            if (low)
            { // v177: areas shown in the last frame that this replay did not reach (the display tick stepped back)
                if (!Clamped && final.Boss.StaggerTime <= 0 && !final.NabelMechanicVulnerable)
                {
                    foreach (var was in lastLow)
                    {
                        if (nowLow.ContainsKey(was.Key) || final.TickIndex >= was.Value.Created)
                        {
                            continue; // shown again, or the confirmed state decides now
                        }

                        var kept = was.Value.Zone.Clone();
                        kept.Age += (target - was.Value.Target) * RaidSimulation.FixedStep;

                        if (kept.Age >= kept.Telegraph + kept.ActiveTime + kept.Recovery)
                        {
                            continue;
                        }

                        display.Zones.Add(kept);
                        nowLow[was.Key] = (kept, was.Value.Created, target);
                        LowCarriedOver++;
                        ShownPredictedLowZones++;
                    }
                }

                lastLow = nowLow;
            }
            else if (lastLow.Count > 0)
            {
                lastLow.Clear();
            }

            foreach (var wave in display.Zones.Where(z => z.Tag == "NabelAnimaTrackerWave"))
            {
                float pixels = 735f * Math.Max(0, Math.Min(2, wave.Age));
                wave.Radius = (pixels + 30) / RaidSimulation.AnimaTrackerPixelsX;
                wave.InnerRadius = Math.Max(0, (pixels - 30) / RaidSimulation.AnimaTrackerPixelsX);
            }

            // These trail patches are derived only from a charge already committed in this snapshot.
            // They predict its visible path; authoritative HP remains the final snapshot's HP.
            foreach (var trail in prediction.Zones.Where(z => z.Tag == "ChargeTrail"))
            {
                if (final.Zones.Any(z => z.Tag == "BossCharge" && z.Id == trail.SourceAction) && !display.Zones.Any(z => z.Id == trail.Id))
                {
                    display.Zones.Add(trail.Clone());
                }
            }

            DisplayTick = target;
            return display;
        }

        private static PlayerCommand Copy(PlayerCommand c, bool edges) => RaidContentState.CommandButtons(
            c.PlayerId,
            c.Move,
            c.VpLoadout ? c.VpPacked : c.TrainingOp != 0 ? c.TrainingOp : c.Skills, // 2026-12-09 a training-room op rides the same way
            RaidContentState.Buttons(c),
            edges); // v137 a VP loadout carries its choices in the skill value
    }
}
