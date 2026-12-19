#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using DnfRaidDemo;
namespace ProjectDawn.Combat
{
    public sealed class RaidContentState
    {
        public const int HoldTicks = 6;
        public const int MoveTicks = 12;

        // A short renewal gap can extend movement only. Explicit neutral input
        // replaces the held command immediately, including during this grace.
        public static PlayerCommand MovementOnly(PlayerCommand held) =>
            new PlayerCommand { PlayerId = held.PlayerId, Move = held.Move, Run = held.Run };

        public RaidSimulation Simulation;
        public int[] PlayerIds { get; private set; }
        public readonly int BossId;
        public readonly int ContentId;
        public Dictionary<int, PlayerInput> Held = new Dictionary<int, PlayerInput>();
        public Dictionary<int, long> Lease = new Dictionary<int, long>();
        // v161: server direct pattern execution (see RaidContentRules.ServerPatterns). Engine-internal, never in the snapshot.
        public bool ServerPatterns = RaidContentRules.ServerPatterns();
        // 2026-12-01 Squad mode: bit i set = slot i is a server-controlled bot (RaidSquadBots.cs). Engine-internal like ServerPatterns (never in the snapshot).
        public int BotMask;
        // 2026-12-02 Squad mode: true = follow mode (bots overlap the human and do not attack), false = attack mode (default). Set by the human's SquadMode command; engine-internal, cloned with the state.
        public bool SquadFollow;

        public RaidContentState(
            int[] playerIds,
            int bossId,
            bool playIntro = false,
            int contentId = RaidCatalog.Bakal,
            bool bakalPrelude = false)
        {
            if (playerIds == null
                || playerIds.Length < 1
                || playerIds.Length > InterfereRules.MaxSeats
                || playerIds.Distinct().Count() != playerIds.Length
                || playerIds.Contains(bossId))
            {
                throw new ArgumentException("Invalid raid roster", nameof(playerIds));
            }

            ContentId = RaidCatalog.RequirePlayable(contentId);
            PlayerIds = (int[])playerIds.Clone();
            BossId = bossId;
            Simulation = new RaidSimulation(playerIds.Length, 42)
            {
                ContentId = ContentId,
                AutoBuffs = true,
                IntroEnabled = playIntro && ContentId == RaidCatalog.Bakal,
                NetworkPatternGate = true,
                RoomsEnabled = ContentId == RaidCatalog.Bakal,
                NabelEntryCorridor = ContentId == RaidCatalog.Nabel,
                BakalPreludeEnabled = bakalPrelude && ContentId == RaidCatalog.Bakal
            };
            Simulation.Start();
            // HP is frozen from this battle party's entry roster (1..4), never
            // the alliance total (up to 12), nor the currently connected count.
        }

        public RaidContentState Clone()
        {
            // No fresh simulation, RNG initialization or environment reads on checkpoint copy.
            var copy = (RaidContentState)MemberwiseClone();
            copy.PlayerIds = (int[])PlayerIds.Clone();
            copy.Simulation = Simulation.Clone();
            copy.Held = new Dictionary<int, PlayerInput>(Held);
            copy.Lease = new Dictionary<int, long>(Lease);
            return copy;
        }

        public int Slot(int id) => Array.IndexOf(PlayerIds, id);

        public static int Buttons(PlayerCommand c) => (c.Basic ? 1 : 0) | (c.Run ? 2 : 0) | (c.Jump ? 4 : 0) | (c.Dash ? 8 : 0) | (c.Revive
            ? 16
            : 0) | (c.Potion ? 32 : 0) | (c.Guard ? 64 : 0) | (c.SpecialTap
            ? 128
            : 0) | (c.TimingTap ? 256 : 0) | (c.SkillHold ? 512 : 0) | ((c.MuseNote & 3) << 10) | (c.CancelMusePerformance
            ? 4096
            : 0) | ((Math.Max(
                -1,
                Math.Min(30, c.NabelTravel)) + 1) << 13) | (c.NabelRetreat ? 1 << 18 : 0) | (c.BakalEnter ? 1 << 19 : 0) | (c.VpLoadout
            ? RaidVp.ButtonVpLoadout
            : 0) | (c.EquipmentCommand
            ? ButtonEquipmentCommand
            : 0) | ((Math.Max(0, Math.Min(7, c.RaidBuff))) << ButtonRaidBuffShift) | (c.NabelMount ? ButtonNabelMount : 0) | ((Math.Max(
                0,
                Math.Min(2, c.ElementPotentialSetting))) << 26) | ((Math.Max(0, Math.Min(2, c.SquadMode))) << 28) | (c.TrainingReset || c.TrainingOp != 0 ? ButtonTrainingReset : 0);

        public const int ButtonTrainingReset = 1 << 30; // 2026-12-08 수련의 방 쿨타임초기화; 2026-12-09 with this bit the skills value is a RaidSimulation.TrainingOp (sent as its own input, like the VP loadout)

        public static PlayerCommand Command(PlayerInput i, int slot, bool edges = true) => CommandButtons(
            slot,
            new RaidVector(i.MoveX / 1000f, i.MoveY / 1000f),
            i.Value,
            i.Buttons,
            edges);

        public static PlayerCommand CommandButtons(
            int slot,
            RaidVector move,
            long skills,
            int buttons,
            bool edges = true) => new PlayerCommand
            {
                PlayerId = slot,
                Move = move,
                ElementPotentialSetting = edges ? (buttons >> 26) & 3 : 0,
                Skills = edges && (buttons & (RaidVp.ButtonVpLoadout | ButtonTrainingReset)) == 0 ? skills : 0,
                TrainingOp = edges && (buttons & ButtonTrainingReset) != 0 && (buttons & RaidVp.ButtonVpLoadout) == 0 ? skills : 0, // 2026-12-09: bit 30 carries a RaidSimulation.TrainingOp value
                VpLoadout = edges && (buttons & RaidVp.ButtonVpLoadout) != 0,
                VpPacked = edges && (buttons & RaidVp.ButtonVpLoadout) != 0 ? skills : 0,
                Basic = (buttons & 1) != 0,
                Run = (buttons & 2) != 0,
                SkillHold = (buttons & 512) != 0,
                Jump = edges && (buttons & 4) != 0,
                Dash = edges && (buttons & 8) != 0,
                Revive = edges && (buttons & 16) != 0,
                Potion = edges && (buttons & 32) != 0,
                Guard = edges && (buttons & 64) != 0,
                SpecialTap = edges && (buttons & 128) != 0,
                TimingTap = edges && (buttons & 256) != 0,
                MuseNote = edges ? (buttons >> 10) & 3 : 0,
                CancelMusePerformance = edges && (buttons & 4096) != 0,
                NabelTravel = edges ? ((buttons >> 13) & 31) - 1 : -1,
                NabelRetreat = edges && (buttons & (1 << 18)) != 0,
                BakalEnter = edges && (buttons & (1 << 19)) != 0,
                EquipmentCommand = edges && (buttons & ButtonEquipmentCommand) != 0,
                RaidBuff = edges ? (buttons >> ButtonRaidBuffShift) & 7 : 0,
                NabelMount = edges && (buttons & ButtonNabelMount) != 0,
                TrainingReset = false,
                SquadMode = edges ? (buttons >> 28) & 3 : 0
            };
        public const int ButtonEquipmentCommand = 1 << 21; // 2026-11-20 [장비 옵션 조작키]
        public const int ButtonNabelMount = 1 << 25; // 2026-11-21 round 15: 전류 폭우 ridable mount (Z next to a ridable)
        public const int ButtonRaidBuffShift = 22; // 2026-11-20 raid buff window: bits 22..24 = buff 1..5 (RaidSimulation.RaidBuffs.cs)
    }

    public static class RaidContentRules
    {
        public const string Id = "dawn-raid-alliance-v82";
        public const int ControlsDefinition = 100;

        // Input -> server (160ms budget), then server -> host -> server (300ms,
        // including jitter and dispatch/replay stalls observed with four rendered clients).
        // Finality remains strictly after both ingress deadlines; personal visuals
        // are predicted immediately and never publish HP or damage to the server.
        // v136: plus early finalization -- a tick is final as soon as every active participant's later input and the host's answer to
        //  every input up to it are in (solo / LAN: tens of ms instead of 480 ms); the deadlines above remain the fallback.
        //  Server-side switches for A/B checks: PROJECT_DAWN_EARLY_FINAL=0 / PROJECT_DAWN_HOST_SELF_APPROVAL=0 turn either off.
        // v160 plan A: PROJECT_DAWN_SERVER_INPUT_APPROVAL=1 turns the server's direct approval of participants' inputs ON (default off:
        //  the host approves them, as before). Independent of the two switches above.
        public static TimingPolicy Timing() => new TimingPolicy(16667, 160000, 300000, 480000, 0, maxRecords: 262144,
            earlyFinalization: !Off("PROJECT_DAWN_EARLY_FINAL"), hostSelfApproval: !Off("PROJECT_DAWN_HOST_SELF_APPROVAL"),
            serverInputApproval: On("PROJECT_DAWN_SERVER_INPUT_APPROVAL"), lateInputRetimeUs: LateInputRetimeUs());

        // v163 plan B: PROJECT_DAWN_LATE_INPUT_RETIME=1 re-times a late momentary input (see TimingPolicy.LateInputRetimeUs) when it is at
        //  most RaidSimulation.InputBufferSeconds (0.35 s, the time the game itself keeps a press alive) late; a larger number is that many ms.
        public static long LateInputRetimeUs()
        {
            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_LATE_INPUT_RETIME");

                if (string.IsNullOrEmpty(v) || v == "0")
                {
                    return 0;
                }

                if (v == "1")
                {
                    return (long)(RaidSimulation.InputBufferSeconds * 1000000f);
                }

                return long.TryParse(v, out var ms) && ms > 1 && ms <= 2000 ? ms * 1000 : 0;
            }
            catch
            {
                return 0;
            }
        }

        // v161: PROJECT_DAWN_SERVER_PATTERNS=1 -- the server itself supplies the execution program of the pattern the simulation
        //  selected (and of the room marks) at its tick, so a missing / late 1P proposal no longer ends the raid. The program is the
        //  one the stock host Lua emits (PatternEquivalenceTests); a 1P proposal is still admitted and judged, but only as a copy:
        //  committed when it equals the server's program, rejected otherwise, and never executed a second time. Default off.
        public static bool ServerPatterns() => On("PROJECT_DAWN_SERVER_PATTERNS");

        public static string PatternProgram(RaidSimulation sim, int playerCount) => sim.IsNabel
            ? NabelPatternRules.Program(sim.PendingPattern, sim.SelectionOrdinal, playerCount, sim.NabelStage, sim.NabelBossPhase)
            : BossPatternProgram.Default(
                sim.PendingPattern,
                sim.SelectionOrdinal,
                36,
                sim.SelectionRoll,
                sim.SelectionAliveMask,
                sim.SelectionPreviousMarkMask,
                playerCount);

        public static string RoomProgram(RaidSimulation sim) => BossPatternProgram.RoomMarks(
            sim.RoomSelectionRoll,
            sim.RoomSelectionAliveMask,
            sim.RoomSelectionPreviousMarkMask);

        static bool Off(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name) == "0";
            }
            catch
            {
                return false;
            }
        }

        static bool On(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name) == "1";
            }
            catch
            {
                return false;
            }
        }

        public static CombatRules Create() => new CombatRules(new[] { new AttackDefinition(100, false, false, 0, 0) }
            .Concat(Enumerable.Range(0, 9).Select(p => new AttackDefinition(201 + p, true, false, 0, 0))));
    }

    internal static class RaidContentStep
    {
        public static List<CombatEvent> Run(
            CombatState state,
            long tick,
            IReadOnlyList<InputReceipt> inputs,
            IReadOnlyList<HostProposal> proposals)
        {
            var c = state.Content!;
            var sim = c.Simulation;
            var result = new List<CombatEvent>();
            var commands = new Dictionary<int, PlayerCommand>();
            var claimed = new HashSet<InputKey>();
            var approvedInputs = new List<PlayerInput>();

            if (sim.CinematicActive)
            {
                c.Held.Clear();
                c.Lease.Clear();

                foreach (var player in sim.Players)
                {
                    MuseNoteInputQueue.Clear(player);
                }
            }

            foreach (var pair in c.Held)
            {
                if (c.Lease[pair.Key] >= tick)
                {
                    commands[pair.Key] = RaidContentState.Command(pair.Value, c.Slot(pair.Key), false);
                }
                else if (tick <= c.Lease[pair.Key] + RaidContentState.MoveTicks - RaidContentState.HoldTicks &&
                         (pair.Value.MoveX != 0 || pair.Value.MoveY != 0))
                {
                    commands[pair.Key] = RaidContentState.MovementOnly(RaidContentState.Command(pair.Value, c.Slot(pair.Key), false));
                }
            }

            int approved = -1;
            string program = "", roomProgram = "";
            bool roomApproved = false;
            // v161 (switch): the same conditions a 1P proposal is checked against decide whether the server executes at this tick.
            bool serverBoss = c.ServerPatterns
                && !sim.IsNabelPatternLocked(tick)
                && sim.PendingPattern >= 0
                && sim.PendingPatternTick == tick;
            string serverProgram = serverBoss ? RaidContentRules.PatternProgram(sim, sim.BattlePartySize) : "";
            string serverRoomProgram = c.ServerPatterns && sim.RoomsEnabled && sim.PendingRoomMarkTick == tick
                ? RaidContentRules.RoomProgram(sim)
                : "";

            foreach (var p in proposals.OrderBy(p => p.Sequence))
            {
                bool valid = false;

                if (p.Actor == c.BossId && !p.Origin.HasValue)
                {
                    if (p.Definition == 208)
                    {
                        valid = sim.RoomsEnabled
                            && sim.PendingRoomMarkTick == tick
                            && !roomApproved
                            && BossPatternProgram.ValidRoomMarks(
                                p.Program,
                                sim.RoomSelectionRoll,
                                sim.RoomSelectionAliveMask,
                                sim.RoomSelectionPreviousMarkMask)
                            && (!c.ServerPatterns || p.Program == serverRoomProgram);

                        if (valid)
                        {
                            roomApproved = true;
                            roomProgram = p.Program;
                        }
                    }
                    else
                    {
                        valid = !sim.IsNabelPatternLocked(tick)
                            && sim.PendingPattern >= 0
                            && sim.PendingPatternTick == tick
                            && p.Definition == 201 + sim.PendingPattern
                            && approved < 0
                            && (sim.IsNabel
                                ? NabelPatternRules.Valid(
                                    p.Program,
                                    sim.PendingPattern,
                                    sim.SelectionOrdinal,
                                    sim.BattlePartySize,
                                    sim.NabelStage,
                                    sim.NabelBossPhase)
                                : BossPatternProgram.Valid(
                                    p.Program,
                                    sim.PendingPattern,
                                    sim.SelectionOrdinal,
                                    sim.SelectionRoll,
                                    sim.SelectionAliveMask,
                                    sim.SelectionPreviousMarkMask,
                                    sim.BattlePartySize))
                            && (!c.ServerPatterns || p.Program == serverProgram);

                        if (valid)
                        {
                            approved = p.Definition - 201;
                            program = p.Program;
                        }
                    }
                }
                // v136: the host's explicit copy of an already approved input (host self-approval) is a duplicate, not a rejection
                else if (p.Origin.HasValue && p.Definition == 100 && claimed.Contains(p.Origin.Value))
                {
                    continue;
                }
                else if (p.Origin.HasValue && p.Definition == 100 && c.Slot(p.Actor) >= 0 && claimed.Add(p.Origin.Value))
                {
                    var r = inputs.FirstOrDefault(x => x.Input.Key.Equals(p.Origin.Value) && x.Input.Kind == InputKind.Controls);
                    valid = r != null
                        && r.Input.Key.Player == p.Actor
                        && !sim.Players[c.Slot(p.Actor)].Departed
                        && !sim.Players[c.Slot(p.Actor)].Disconnected;

                    if (valid && r != null && (!sim.CinematicActive || (r.Input.Buttons & RaidVp.ButtonVpLoadout) != 0)) // 2026-12-10: a VP loadout is not dropped by a cinematic
                    {
                        approvedInputs.Add(r.Input);
                    }
                }

                result.Add(new CombatEvent(0, tick, valid ? "ActionCommitted" : "ActionRejected", p.Id, p.Origin));
            }

            if (serverBoss)
            {
                approved = sim.PendingPattern;
                program = serverProgram;
            }

            if (serverRoomProgram.Length > 0)
            {
                roomProgram = serverRoomProgram;
            }

            foreach (var input in inputs)
            {
                if (!claimed.Contains(input.Input.Key))
                {
                    result.Add(new CombatEvent(0, tick, "InputRejected", input.Input.Key.ToString(), input.Input.Key));
                }
            }

            // Host proposal arrival order cannot reorder a participant's note sequence.
            foreach (var input in approvedInputs.OrderBy(i => i.Key))
            {
                int actor = input.Key.Player, slot = c.Slot(actor);
                c.Held[actor] = input;
                c.Lease[actor] = tick + RaidContentState.HoldTicks;
                var command = RaidContentState.Command(input, slot);
                MuseNoteInputQueue.Enqueue(sim.Players[slot], command.MuseNote);

                if (command.SquadMode != 0 && c.BotMask != 0 && (c.BotMask >> slot & 1) == 0)
                {
                    c.SquadFollow = command.SquadMode == 2; // 2026-12-02 the human sets the squad mode (absolute, so a resend is harmless)
                }

                commands[actor] = commands.TryGetValue(actor, out var previous) ? MuseNoteInputQueue.Merge(previous, command) : command;
            }

            if (c.BotMask != 0)
            {
                for (int slot = 0; slot < c.PlayerIds.Length; slot++)
                {
                    if ((c.BotMask >> slot & 1) != 0)
                    {
                        // Squad mode: the bot's command is a pure function of the state at the start of this tick
                        SquadBots.Prepare(sim, slot, c.BotMask, c.SquadFollow);
                        commands[c.PlayerIds[slot]] = SquadBots.Command(sim, slot, c.BotMask, c.SquadFollow);
                    }
                }
            }

            for (int slot = 0; slot < c.PlayerIds.Length; slot++)
            {
                int actor = c.PlayerIds[slot];
                bool hasCommand = commands.TryGetValue(actor, out var command);
                command = command ?? new PlayerCommand { PlayerId = slot };
                MuseNoteInputQueue.Consume(sim.Players[slot], command, sim.TickIndex + 1, sim.CinematicActive);

                if (hasCommand || command.MuseNote != 0)
                {
                    commands[actor] = command;
                }
            }

            sim.NetworkTick(commands.OrderBy(p => p.Key).Select(p => p.Value).ToArray(), approved, program, roomProgram);

            if (sim.CinematicActive)
            {
                c.Held.Clear();
                c.Lease.Clear();

                foreach (var player in sim.Players)
                {
                    MuseNoteInputQueue.Clear(player);
                }
            }

            int eventIndex = 0;

            foreach (var e in sim.Events.Where(e => e.Age == 0))
            {
                if (e.TargetId >= c.PlayerIds.Length)
                {
                    continue; // 2026-12-09 guard: an event target must be the boss (-1) or a player slot; never crash the room on a bad one
                }

                int target = e.TargetId < 0 ? c.BossId : c.PlayerIds[e.TargetId];
                int hp = e.TargetId < 0 ? (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, sim.Boss.Hp)) : (int)Math.Ceiling(sim.Players[e.TargetId].Hp); // 2026-12-11 integer boss HP
                result.Add(new CombatEvent(0, tick, "Content" + e.Kind, $"content/{tick}/{eventIndex++}", null, target,
                    (int)Math.Ceiling(e.Value), hp, e.SourceId, sim.NabelStage));
            }

            for (int slot = 0; slot < c.PlayerIds.Length; slot++)
            {
                var f = state.Fighters[c.PlayerIds[slot]];
                var p = sim.Players[slot];
                f.X = (int)(p.Position.x * 1000);
                f.Hp = (int)Math.Ceiling(p.Hp);
                f.MaxHp = (int)Math.Ceiling(p.MaxHp);
                f.JumpHeight = (int)(p.JumpHeight * 1000);
            }

            var boss = state.Fighters[c.BossId];
            boss.Hp = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, sim.Boss.Hp)); // 2026-12-11 integer boss HP (< 2^31 by the table)
            boss.MaxHp = (int)Math.Min(int.MaxValue, sim.Boss.MaxHp);
            boss.X = (int)(sim.Boss.Position.x * 1000);
            return result;
        }
    }
}




