#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v211 (2026-11-19): Anima phase 2 (NabelStage 0, NabelBossPhase 2) picks its attacks by the source rule -- replaces the v66 stand-in
    //  (Lua pool {0,1,2} at random, never the previous one twice, 30 s NabelPatternGap, first pick always 0 after the opener, v68) and the v62
    //  opener (screen_quadra = the 2nd action of mid 20's chain, kind 11; it is no longer scheduled -- the code stays for mid 2).
    //  ENGINE-Q7-EXPR-20261119.md (rr / randomRange both ends included, randomRangeExcept, arraySize / arrayAt, IS TARGET STATES OR -2 -1 0 =
    //  state 0 only, SET GROUP ACTION n = index within the group, a non-looping ANI's end -> state 0 = idle, PROC context runs every tick after
    //  the action context), ENGINE-Q-TRIGGER-20261115.md 4 ([CHECK TIME] base = first evaluation after ON, OFF / action start reset it;
    //  fire: elapsed > N ([CHECK TIME]) or >= N ([CHECK TIME EX]), base += N).
    //
    // Selection: AI/2Phase_Action.lua only does Idle:setAction(-1) -- no attack area, no bundles, no probabilities. proc.act decides alone:
    //   T4 / T5 / T14 (LIMIT 1) shuffle the low / mid / high orders: randomRange(0,n-1) then randomRangeExcept(0,n-1,k,previous...) -> a
    //     permutation. Action_Array has 8 slots ([create array var] 8 values) but only slots 0..6 are written, slot 7 keeps 0.
    //   T6 (OFF until Custom_00 f0): [CHECK TIME] o:think_term*0.5 (> 500 ms); IF the boss is idle (state 0) and not recovering from a
    //     neutralize: high (high_ready && high_cnt < 2 && remaining >= 60 s) -> B13 (T6 / T7 OFF, T15 ON); ELSE IF idle: mid (mid_ready) -> B12
    //     (T6 / T7 OFF, T12 ON); ELSE (no state check in the data) -> B7 (T7 ON).
    //   T7: [CHECK TIME EX] 1000 + idle: Attack_cnt < arraySize - 1 (7) -> B8 SET GROUP ACTION low arrayAt(Action_Array, Attack_cnt),
    //     Attack_cnt++; else B8 (slot 7 = 0 -> low 0 = attack 0 Cube_Relive), B9 (T4 RESET -> new shuffle next pass), Attack_cnt = 0.
    //     -> every cycle = the 7 low attacks in random order + one more Cube_Relive (engine-confirmed, ENGINE-Q7-EXPR 1-8).
    //   T8 / T9 (ON from the first pass): [CHECK TIME EX] 25000 / 45000 -> mid_ready / high_ready = 1, the trigger turns itself OFF.
    //   T12 / T15: [CHECK TIME EX] 1000 + idle -> SET GROUP ACTION mid arrayAt(Middle_Array, mid_cnt) / high arrayAt(High_Array, high_cnt),
    //     ready = 0, cnt++ (mid: the 3rd one resets mid_cnt to 0 and reshuffles via T5 RESET; high_cnt only grows -> at most 2 highs, the
    //     second one is the other pattern).
    //   T17: [CHECK TIME EX] 100 [IMMEDIATE]: o:anima_phase_2_remain_time = getNabelRemainKickTime(5); 0 < remain <= 5 -> B20 Kick (etc 20).
    //     getNabelRemainKickTime(5)'s target is NOT engine-confirmed (P9): the project's remaining raid time TimeLimit - Elapsed stands in, as in
    //     the prototype scheduler (RaidSimulation.ProtoAi.cs) and the phase-1 one (RaidSimulation.AnimaAi.cs).
    //   The last actions turn PROC triggers back on (spec 2-4): a mid's end -> T6, T8; a high's end (Cube_Defense_3, Find_Cube_2 / _3) -> T6, T8,
    //     T9 + attack_reset (mid / high ready 0); Groogy_Loop's end -> T6, T8, T9 + attack_reset. SET TRIGGER ENABLE ON on a trigger that is
    //     already on keeps its base (only OFF resets it).
    // Groups and what runs here:
    //   low  {attack 0 Cube_Relive, 3 Cube_Line, 5 Cube_Survive, 7 Cube_Normal, 15 Cube_Kick, 18 Cube_Attack, 24 Safe_Zone} -- none is built yet:
    //        the pick is made and counted (Anima2Unbuilt, event "Anima2Unbuilt" value = attack) and the boss stays idle, so the next T7 / T6
    //        follows by the source rule (the prototype's way, v194). The rotation itself is the source's.
    //        v212: slots 0 / 1 / 2 (Cube_Relive / Cube_Line / Cube_Survive) are built (RaidSimulation.Anima2Low.cs): the pick starts the group
    //        (Anima2Run = 100 + slot, clock SourceAction 100 + attack) and its last action's ANI end makes the boss idle again (no low action
    //        touches a PROC trigger, spec 2-4); only slots 3..6 are still counted as unbuilt.
    //        v213: slots 3..6 (Cube_Normal / Cube_Kick / Cube_Attack / Safe_Zone) are built too (RaidSimulation.Anima2LowB.cs) -- every low pick
    //        starts its group now; the Anima2Unbuilt path stays for safety only.
    //   mid  {8 Cube_Big_Survive = kind 2 (v61, built), 16 Screen_Star (not built), 20 Screen_triangle -> 21 Screen_quadra -> 22 Screen_Star
    //        (not built; 21 exists as the v62 kind 11 code)}. An unbuilt mid is counted and -- because its chain's last action (the one that turns
    //        PROC T6 / T8 on) does not exist -- T6 / T8 are turned on at the pick tick (marked: the source does it at the chain's end).
    //   high {23 Cube_Defense = kind 0 (v58), 31 Find_Cube = kind 1 (v59)} -- both built.
    //   A built group is started through the existing pattern pipeline: Anima2Pick -> AnimaAiScheduled -> NabelPatternRules.Select / the host
    //   Lua's ctx.anima_pick (identical rule) -> BeginNabelNamedMechanic (the same request / proposal / 36-tick program lead as phase 1).
    // Opening (spec 2-3): proc T0 (first pass) -> Incoming_0 (etc 0, incoming.ani 22 f 4700 ms, UNINTERRUPTIBLE): f0 TELEPORT to (c:centermapX
    //   760, c:centermapY 390); f12 (3320) artifactcube 109129070 + NAME HIDE OFF; f21 (4550) SET CUSTOM ACTION 14 -> Custom_00 (custom_00.ani
    //   37 f 7350 ms, UNINTERRUPTIBLE): f0 PROC T6 ON; f6 / f14 / f20 / f27 (650 / 1050 / 1350 / 1700 ms) PARTY TARGET INDEX o:cus_00_count ->
    //   party member k gets a ScreenAttack 109129109 with ARG 1 (o:type -> it creates its ScreenGuided 109129110), o:angle 45 / 135 / 225 / 315,
    //   o:time 8000, guide target = Anima's (x+200, y) / (x-100, y-100) / (x-200, y) / (x+100, y+100) map px, its seat; f31 (2000) castingcube
    //   109129118 ARG 3700; f32 (5000) every ScreenAttack -> custom action 2 (end: frame 1 = +1200 ms: CHECK RECT 2000 x 2000 at o:angle = the
    //   half plane, APPEND HIT, BURST unless parrying -> Dawn GuardCue 2 as in v62); f34 (6250) ScreenKick effect + SHAKING 5 500; end (7350) ->
    //   idle. The ScreenAttack / ScreenGuided objects are the ones the v62 code rebuilt (same follow / 100 px fix / half-plane rules, objective
    //   kinds AnimaScreenLine / AnimaScreenCube, constants AnimaScreen*); only the ARG values and the moments differ.
    //   Not confirmed (marked): PARTY TARGET [CHECK NEXT] -- a missing k-th member gives no line here (no wrap-around); the two APPEND HITs of
    //   the end are one hit zone as in v62; the boss facing (SET DIRECTION RIGHT) is carried only on the clock zone (Facing 1).
    // Groggy (spec 5 / groogy.act / groogy_loop.act): Groogy (etc 2, groogy_0.ani: f4 at 600 ms -> Groogy_Loop) then Groogy_Loop TARGET CASTING
    //   o:groogy_time 15000 -> NEXT BEHAVIOR -> stand + PROC T6 / T8 / T9 ON + attack_reset. APPENDAGE o:groogy_time PHYSICAL / MAGICAL DAMAGE
    //   REDUCE PERCENT RATE -1 * o:groggy_bonus_rate from Groogy_Loop's start. o:groggy_bonus_rate (normal difficulty): Cube_Defense_4 (every
    //   player done -> the project's kind-0 success) 75; Find_Cube_2 / _3 by o:att_10_success_num: 1 -> 0, 2 -> 25, 3 -> 50, 4 -> 75, 0 ->
    //   unchanged; neutralize.act 75. Rate reading = v192e (100 - (-75) = 175 %, EldirGroggyRatePct); THE ENGINE FORMULA IS UNCONFIRMED.
    //   Here: the project's vulnerable window (NabelVulnerableUntilTick) opens at the success (the boss is locked in Groogy) with rate 100 %
    //   for the 600 ms of Groogy (no appendage yet), then (100 + bonus) % for 15000 ms. Replaces NabelGroggyTicks 1500 (25 s) x 1.5 for
    //   Anima phase 2 only. The success / timeout decisions of kinds 0 / 1 stay as v58 / v59 built them.
    //   Not applied (open): neutralize.act's own APPENDAGE 10000 ms RATE -75 -- the project's neutralize keeps its 3.5 s / x1.3 (Dawn tuning);
    //   only o:groggy_bonus_rate = 75 is kept for a later groggy.
    // Client contract (visuals come later): clock zone Tag "Anima2Clock" at (100, 100), radius 0, damage 0, Telegraph = the action's length,
    //   SourceAction = 1 Incoming_0 (4550 ms until Custom_00), 2 Custom_00 (7350), 3 Groogy (600), 4 Groogy_Loop (15000), 5 Kick (to the raid's
    //   end; Kick.ani length not read); Facing 1. Opening line hit zones: Tag AnimaScreenLineTag, SourceAction = the line objective's Id (v62
    //   scheme). Events (targetId -1 unless noted): Anima2Incoming, Anima2ArtifactCube, Anima2Custom00, Anima2OpenLine (value angle, target =
    //   the line's player), Anima2OpenFix (value cube id, target = owner), Anima2CastingCube (value 3700), Anima2OpenLineEnd, Anima2OpenBurst,
    //   Anima2Custom00Kick, Anima2OpenEnd, Anima2Pick (value = source attack number), Anima2Unbuilt (value = attack), Anima2GroupStart (value =
    //   kind), Anima2MidEnd, Anima2HighEnd, Anima2Groggy (value = rate %), Anima2GroggyLoop, Anima2GroggyEnd, Anima2Neutralize (value 75),
    //   Anima2Kick.
    // QA only (default OFF): PROJECT_DAWN_QA_ANIMA2_ATTACK=low<n>|mid<n>|high<n> on the process that runs the simulation (the LOCAL SERVER ONLY,
    //   Tools/Research/Run-Nabel4Trace.ps1 -Anima2Attack low3): low n -> every T7 pick is low n (Action_Array / Attack_cnt advance as usual);
    //   mid n / high n -> the T12 / T15 pick is that slot and only the FIRST T8 / T9 wait is 5000 ms instead of 25000 / 45000. Unset: the source
    //   rule above, nothing else changes.
    public partial class RaidSimulation
    {
        public const int Anima2HalfThinkMs = 500,
            Anima2ThinkMs = 1000,
            Anima2MidTimerMs = 25000,
            Anima2HighTimerMs = 45000,
            Anima2RemainPassMs = 100,
            Anima2QaFirstMs = 5000;
        public const int Anima2IncomingSwitchMs = 4550,
            Anima2ArtifactCubeMs = 3320,
            Anima2Custom00Ms = 7350,
            Anima2Custom00CastingMs = 2000,
            Anima2Custom00LinesEndMs = 5000,
            Anima2Custom00KickMs = 6250;
        public const int Anima2GroogyLeadMs = 600, Anima2GroogyLoopMs = 15000, Anima2KickSeconds = 5, Anima2HighMinRemainSeconds = 60, Anima2HighMax = 2;
        public const int Anima2LowSlots = 8, Anima2LowKinds = 7, Anima2MidKinds = 3, Anima2HighKinds = 2, Anima2CastingCubeArg = 3700;
        public const float Anima2CentreMapX = 760f, Anima2CentreMapY = 390f; // c:centermapX / c:centermapY
        public static readonly int[] Anima2LowAttacks =
        {
            0,
            3,
            5,
            7,
            15,
            18,
            24
        },
            Anima2MidAttacks = { 8, 16, 20 },
            Anima2HighAttacks = { 23, 31 };
        public static readonly int[] Anima2MidKind =
        {
            2,
            -1,
            -1
        }, Anima2HighKind = { 0, 1 }; // project NabelMechanicKind of each group slot, -1 = not built yet
        public static readonly int[] Anima2Custom00LineMs = { 650, 1050, 1350, 1700 }, Anima2Custom00Angle = { 45, 135, 225, 315 };
        public static readonly Vector2[] Anima2Custom00GuidePx =
        {
            new Vector2(200, 0),
            new Vector2(-100, -100),
            new Vector2(-200, 0),
            new Vector2(100, 100)
        }; // map px, +y down
        public static readonly int[] Anima2ShieldBonus =
        {
            -1,
            0,
            25,
            50,
            75
        }; // Normal_<n>_shield; -1 = n 0: o:groggy_bonus_rate unchanged
        public const string Anima2ClockTag = "Anima2Clock";
        public const int Anima2ClockIncoming = 1, Anima2ClockCustom00 = 2, Anima2ClockGroogy = 3, Anima2ClockGroogyLoop = 4, Anima2ClockKick = 5;
        // Anima2Run: what the boss is doing for the scheduler (-1 = nothing of ours = idle when nothing else runs)
        public const int Anima2RunMid = 200, Anima2RunHigh = 300, Anima2RunOpen = 400, Anima2RunGroggy = 500, Anima2RunKick = 600;
        // Anima2Proc bits: 1 = proc started; trigger on-bits; reshuffle pending (T4 / T5 / T14 RESET); QA first T8 / T9 fired
        public const int Anima2Started = 1,
            Anima2T6 = 1 << 6,
            Anima2T7 = 1 << 7,
            Anima2T8 = 1 << 8,
            Anima2T9 = 1 << 9,
            Anima2T12 = 1 << 12,
            Anima2T15 = 1 << 15,
            Anima2T17 = 1 << 17;
        public const int Anima2ShuffleLow = 1 << 20,
            Anima2ShuffleMid = 1 << 21,
            Anima2ShuffleHigh = 1 << 22,
            Anima2QaT8Done = 1 << 24,
            Anima2QaT9Done = 1 << 25;
        // state (checkpointed; scalars only -- Clone() needs no deep copy). Trigger bases: tick x 1000 (= ms x 60), -1 = not captured yet.
        public int Anima2Proc,
            Anima2Base6 = -1,
            Anima2Base7 = -1,
            Anima2Base8 = -1,
            Anima2Base9 = -1,
            Anima2Base12 = -1,
            Anima2Base15 = -1,
            Anima2Base17 = -1;
        public int Anima2MidReady, Anima2HighReady, Anima2AttackCnt, Anima2MidCnt, Anima2HighCnt, Anima2LowArray, Anima2MidArray, Anima2HighArray;
        public int Anima2Run = -1,
            Anima2RunTick,
            Anima2RunSeen,
            Anima2Pick = -1,
            Anima2GroggyBonus,
            Anima2GroggyLoopTick = -1,
            Anima2RemainMs = 99999000,
            Anima2Cus00Count;
        public int Anima2LowPicks, Anima2MidPicks, Anima2HighPicks, Anima2Unbuilt, Anima2LastAttack = -1;

        bool Anima2AiActive => IsNabel
            && NabelStage == 0
            && NabelBossPhase == 2
            && !NabelCorridor
            && !NabelInCamp
            && Mode == EncounterMode.Fighting;
        public bool Anima2SchedulerActive => Anima2AiActive;

        public int Anima2LowAt(int i) => (Anima2LowArray >> (3 * i)) & 7; // slot 7 is never written: 0
        public int Anima2MidAt(int i) => (Anima2MidArray >> (2 * i)) & 3;

        public int Anima2HighAt(int i) => (Anima2HighArray >> i) & 1;
        public bool Anima2OpenRunning => Anima2AiActive && Anima2Run == Anima2RunOpen;

        // [UNINTERRUPTIBLE] Incoming_0 / Custom_00 / Groogy / Groogy_Loop / Kick: no neutralize (RaidSimulation.cs ProtectedVolleyActive)
        bool Anima2Protected => Anima2AiActive
            && (Anima2Run == Anima2RunOpen || Anima2Run == Anima2RunGroggy || Anima2Run == Anima2RunKick);

        // IS TARGET STATES OR -2 -1 0 (state 0: standing or walking) + IS NEUTRALIZE RECOVERY STATE FALSE (the project's neutralize = StaggerTime)
        bool Anima2Idle => Anima2Run < 0
            && Anima2Pick < 0
            && NabelMechanicKind < 0
            && !NabelMechanicVulnerable
            && ProgramPattern < 0
            && PendingPattern < 0
            && Boss.StaggerTime <= 0
            && Boss.TransitionTime <= 0;

        void ResetAnima2Ai()
        {
            Anima2Proc = 0;
            Anima2Base6 = Anima2Base7 = Anima2Base8 = Anima2Base9 = Anima2Base12 = Anima2Base15 = Anima2Base17 = -1;
            Anima2MidReady = Anima2HighReady = Anima2AttackCnt = Anima2MidCnt = Anima2HighCnt = Anima2LowArray = Anima2MidArray = Anima2HighArray = 0;
            Anima2Run = -1;
            Anima2RunTick = Anima2RunSeen = 0;
            Anima2Pick = -1;
            Anima2GroggyBonus = 0;
            Anima2GroggyLoopTick = -1;
            Anima2RemainMs = 99999000;
            Anima2Cus00Count = 0;
            Anima2LowPicks = Anima2MidPicks = Anima2HighPicks = Anima2Unbuilt = 0;
            Anima2LastAttack = -1;
            ResetAnima2Low(); // v212 (RaidSimulation.Anima2Low.cs)
        }
        // QA switch, read once: PROJECT_DAWN_QA_ANIMA2_ATTACK=low<n>|mid<n>|high<n> (server only, default OFF)
        public static readonly int Anima2QaGroup = ReadAnima2Qa(out Anima2QaSlotRead);
        static int Anima2QaSlotRead;
        public static int Anima2QaSlot => Anima2QaSlotRead;

        static int ReadAnima2Qa(out int slot)
        {
            slot = -1;

            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ANIMA2_ATTACK");

                if (string.IsNullOrWhiteSpace(v))
                {
                    return 0;
                }

                v = v.Trim().ToLowerInvariant().Replace(":", "").Replace(" ", "");
                int group = v.StartsWith("low") ? 1 : v.StartsWith("mid") ? 2 : v.StartsWith("high") ? 3 : 0;

                if (group == 0)
                {
                    return 0;
                }

                string n = v.Substring(group == 1 ? 3 : group == 2 ? 3 : 4);
                int max = group == 1 ? Anima2LowKinds : group == 2 ? Anima2MidKinds : Anima2HighKinds;

                if (!int.TryParse(n, out int s) || s < 0 || s >= max)
                {
                    return 0;
                }

                slot = s;
                return group;
            }
            catch
            {
                slot = -1;
                return 0;
            }
        }

        // [CHECK TIME] (strict) / [CHECK TIME EX] (>=): base captured at the first evaluation after ON; fire -> base += interval
        bool Anima2CheckTime(ref int b, int intervalMs, bool ex, bool immediate = false)
        {
            int now = TickIndex * 1000;

            if (b < 0)
            {
                b = now;

                if (immediate)
                {
                    return true;
                }
            }

            int elapsed = now - b, interval = intervalMs * 60;
            bool fire = ex ? elapsed >= interval : elapsed > interval;

            if (fire)
            {
                b += interval;
            }

            return fire;
        }

        void Anima2On(int bit)
        {
            Anima2Proc |= bit;
        }

        void Anima2Off(int bit)
        { // SET TRIGGER ENABLE OFF: the base goes back to "not captured"
            Anima2Proc &= ~bit;

            if (bit == Anima2T6)
            {
                Anima2Base6 = -1;
            }
            else if (bit == Anima2T7)
            {
                Anima2Base7 = -1;
            }
            else if (bit == Anima2T8)
            {
                Anima2Base8 = -1;
            }
            else if (bit == Anima2T9)
            {
                Anima2Base9 = -1;
            }
            else if (bit == Anima2T12)
            {
                Anima2Base12 = -1;
            }
            else if (bit == Anima2T15)
            {
                Anima2Base15 = -1;
            }
            else if (bit == Anima2T17)
            {
                Anima2Base17 = -1;
            }
        }

        bool Anima2IsOn(int bit) => (Anima2Proc & bit) != 0;

        // randomRange(0, n-1), then randomRangeExcept(0, n-1, k, the previous values): candidates ascending, candidates[random mod count]
        int Anima2Shuffle(int n, int bits)
        {
            int packed = 0, used = 0;

            for (int k = 0; k < n; k++)
            {
                int r = (int)(NextRandom() % (uint)(n - k)), v = 0;

                for (int c = 0; c < n; c++)
                {
                    if (((used >> c) & 1) != 0)
                    {
                        continue;
                    }

                    if (r == 0)
                    {
                        v = c;
                        break;
                    }

                    r--;
                }

                used |= 1 << v;
                packed |= v << (bits * k);
            }

            return packed;
        }

        void Anima2Clock(int code, int ms)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == Anima2ClockTag)
                {
                    RemoveZone(Zones[i]);
                }
            }

            if (code <= 0)
            {
                return;
            }

            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, ms / 1000f + FixedStep, .02f, .02f, 0, Anima2ClockTag);
            clock.SourceAction = code;
            clock.Facing = 1;
            AddEnemy(clock, 0, ref end);
        }

        // called from BeginNabelPattern (phase-2 branch) when the scheduled group's mechanic begins
        void Anima2GroupStarted(int pattern)
        {
            if (!Anima2AiActive)
            {
                return;
            }

            Anima2Pick = -1;
            Anima2RunSeen = 1;
            Anima2Run = pattern == 2
                ? Anima2RunMid
                : Anima2RunHigh + (pattern == 1
                    ? 1
                    : 0); // kind 2 = mid 0, kinds 0 / 1 = high 0 / 1 (also when a fixture forced the pattern)
            Anima2RunTick = TickIndex;
            Emit("Anima2GroupStart", Boss.Position, pattern, -1);
        }

        // called from CompleteNabelMechanic: a high pattern succeeded -> Groogy -> Groogy_Loop
        void Anima2BeginGroggy(int kind)
        {
            if (!Anima2AiActive || (kind != 0 && kind != 1))
            {
                return;
            }

            if (kind == 0)
            {
                Anima2GroggyBonus = 75; // Cube_Defense_4 NORMAL_SETTING (every player done)
            }
            else
            {
                int done = Math.Min(
                    4,
                    NabelObjectives.Count(o => o.Kind == NabelObjectiveKind.AnimaFindCube && !o.Active)); // o:att_10_success_num
                if (Anima2ShieldBonus[done] >= 0)
                {
                    Anima2GroggyBonus = Anima2ShieldBonus[done];
                }

                // Find_Cube_2 / _3 f27 PROC_AI_SETTING (before GROGGY_GO): attack_reset, PROC T6 / T8 / T9 ON
                Anima2MidReady = Anima2HighReady = 0;
                Anima2On(Anima2T6 | Anima2T8 | Anima2T9);
            }

            Anima2Run = Anima2RunGroggy;
            Anima2RunTick = TickIndex;
            Anima2RunSeen = 0;
            Anima2GroggyLoopTick = TickIndex + MsTicks(Anima2GroogyLeadMs);
            NabelVulnerableUntilTick = Anima2GroggyLoopTick + MsTicks(Anima2GroogyLoopMs);
            EldirGroggyUntil = NabelVulnerableUntilTick;
            EldirGroggyRatePct = 100 + Anima2GroggyBonus;
            Boss.PatternName = NabelPatternRules.Name(0, 2) + " · 그로기 (받는 피해 " + EldirGroggyRatePct + "%)";
            Anima2Clock(Anima2ClockGroogy, Anima2GroogyLeadMs);
            Emit("Anima2Groggy", Boss.Position, EldirGroggyRatePct, -1);
        }

        // called from BeginStagger: neutralize.act (normal difficulty) sets o:groggy_bonus_rate 75; proc triggers are not touched
        void Anima2Neutralized()
        {
            if (!Anima2AiActive)
            {
                return;
            }

            Anima2GroggyBonus = 75;
            Emit("Anima2Neutralize", Boss.Position, 75, -1);
            Anima2LowNeutralized(); // v212: a low group's action is cut; neutralize.act's [CHECK TIME] 100 list destroys its objects
        }

        void Anima2BeginOpen()
        {
            Anima2Run = Anima2RunOpen;
            Anima2RunTick = TickIndex;
            Anima2RunSeen = 0;
            Anima2Cus00Count = 0;
            Boss.Position = AnimaFindPixelToWorld(
                Anima2CentreMapX,
                Anima2CentreMapY); // Incoming_0 f0 TELEPORT MAP c:centermapX c:centermapY
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = Anima2IncomingSwitchMs / 1000f;
            Boss.PatternName = NabelPatternRules.Name(0, 2) + " · 등장";
            Anima2Clock(Anima2ClockIncoming, Anima2IncomingSwitchMs);
            Emit("Anima2Incoming", Boss.Position, 0, -1);
        }

        // Incoming_0 -> Custom_00 and Custom_00's ScreenAttack / ScreenGuided objects (action context, before the proc pass)
        void UpdateAnima2Open()
        {
            if (Anima2Run != Anima2RunOpen)
            {
                return;
            }

            int t = TickIndex - Anima2RunTick, c0 = MsTicks(Anima2IncomingSwitchMs), c = t - c0;

            if (t == MsTicks(Anima2ArtifactCubeMs))
            {
                Anima2Proc |= Anima2Artifact;
                Emit("Anima2ArtifactCube", Boss.Position, 0, -1);
            } // f12: artifactcube 109129070 + NAME HIDE OFF (v212: the low groups' teleports need it)
            if (c < 0)
            {
                return;
            }

            if (c == 0)
            { // Incoming_0 f21: SET CUSTOM ACTION 14 -> Custom_00; its f0 turns PROC T6 on
                Boss.ActionSequence++;
                Boss.ActionElapsed = 0;
                Boss.ActionDuration = Anima2Custom00Ms / 1000f;
                Boss.PatternName = NabelPatternRules.Name(0, 2) + " · 절반으로 갈라진 타겟";
                Anima2Clock(Anima2ClockCustom00, Anima2Custom00Ms);
                Anima2On(Anima2T6);
                Emit("Anima2Custom00", Boss.Position, 0, -1);
            }

            for (int k = 0; k < Anima2Custom00LineMs.Length; k++)
            {
                if (c == MsTicks(Anima2Custom00LineMs[k]))
                {
                    Anima2SpawnOpenLine(k);
                }
            }

            if (c == MsTicks(Anima2Custom00CastingMs))
            {
                Emit("Anima2CastingCube", Boss.Position, Anima2CastingCubeArg, -1); // f31 castingcube ARG 3700
            }

            int endAt = MsTicks(Anima2Custom00LinesEndMs), hitAt = endAt + AnimaScreenHitTicks;

            foreach (var line in NabelObjectives.Where(o => o.Active
                && o.Kind == NabelObjectiveKind.AnimaScreenLine
                && o.SpawnTick >= Anima2RunTick))
            {
                var cube = NabelObjectives.FirstOrDefault(o => o.Id == line.Counter);
                var p = Players.FirstOrDefault(x => x.Id == line.OwnerId);

                if (line.State == 0 && TickIndex - line.StateStartTick >= AnimaScreenStartTicks)
                {
                    line.State = 1;
                    line.StateStartTick = TickIndex;
                } // custom_00 f5 -> custom_01
                bool fixedLine = line.Progress > 0;

                if (!fixedLine && line.State < 2 && p != null && p.Hp > 0 && !p.Departed)
                {
                    line.Position = p.Position; // FOLLOWING TARGET
                }

                // custom_01: CHECK TIME 100 -> its ready ScreenGuided within 100 px -> TELEPORT onto it, REMOVE MOVE PARENT TARGET
                if (!fixedLine && line.State == 1 && cube != null && TickIndex - cube.SpawnTick >= AnimaScreenGuidedReadyTicks && (TickIndex - line.StateStartTick) % AnimaScreenCheckTicks == 0 &&
                   AnimaFindPixelDistance(line.Position, cube.Position) <= AnimaScreenFixPx)
                {
                    line.Position = cube.Position;
                    line.Progress = 1;
                    cube.Progress = 1;
                    cube.State = 1;
                    cube.StateStartTick = TickIndex;
                    Emit("Anima2OpenFix", cube.Position, cube.Id, line.OwnerId);
                }
            }

            if (c == endAt)
            { // f32: every ScreenAttack -> custom action 2 (end); end frame 1 (+1200 ms) strikes the half plane on the o:angle side
                float end = 0;
                int n = 0;

                foreach (var line in NabelObjectives.Where(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaScreenLine
                    && o.SpawnTick >= Anima2RunTick))
                {
                    line.State = 2;
                    line.StateStartTick = TickIndex;
                    n++;
                    var z = new AttackZone
                    {
                        Shape = ZoneShape.Box,
                        Center = line.Position,
                        HalfSize = new Vector2(20, 20),
                        RotationDegrees = line.Direction,
                        Telegraph = AnimaScreenHitTicks * FixedStep,
                        ActiveTime = FixedStep * 3,
                        Recovery = .2f,
                        Damage = AnimaScreenDamage,
                        Tag = AnimaScreenLineTag,
                        GuardCue = 2,
                        SourceAction = line.Id
                    };
                    AddEnemy(z, 0, ref end);
                    z.RoomId = line.RoomId;
                }

                Emit("Anima2OpenLineEnd", Boss.Position, n, -1);
            }

            if (c == hitAt)
            { // the end's frame 1 also sends each ScreenGuided to custom action 3 (burst)
                foreach (var cube in NabelObjectives.Where(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaScreenCube
                    && o.SpawnTick >= Anima2RunTick))
                {
                    cube.State = 2;
                    cube.StateStartTick = TickIndex;
                }

                Emit("Anima2OpenBurst", Boss.Position, 0, -1);
            }

            if (c == MsTicks(Anima2Custom00KickMs))
            {
                Emit("Anima2Custom00Kick", Boss.Position, 0, -1); // f34 ScreenKick effect + SHAKING 5 500
            }

            if (c == hitAt + AnimaScreenTailTicks)
            {
                NabelObjectives.RemoveAll(o => (o.Kind == NabelObjectiveKind.AnimaScreenLine || o.Kind == NabelObjectiveKind.AnimaScreenCube)
                    && o.SpawnTick >= Anima2RunTick);
            }

            if (c >= MsTicks(Anima2Custom00Ms))
            { // Custom_00 (non-looping) ends -> state 0 = idle (engine-confirmed, ENGINE-Q7-EXPR)
                NabelObjectives.RemoveAll(o => (o.Kind == NabelObjectiveKind.AnimaScreenLine || o.Kind == NabelObjectiveKind.AnimaScreenCube)
                    && o.SpawnTick >= Anima2RunTick);
                Anima2Run = -1;
                Anima2Clock(0, 0);
                Boss.PatternName = NabelPatternRules.Name(0, 2);
                Emit("Anima2OpenEnd", Boss.Position, 0, -1);
            }
        }

        // Custom_00 f6 / f14 / f20 / f27: PARTY TARGET INDEX o:cus_00_count -> ScreenAttack ARG 1, angle, 8000, guide x / y, seat
        void Anima2SpawnOpenLine(int k)
        {
            var party = Players.Where(p => p.Hp > 0 && !p.Departed).OrderBy(p => p.Id).ToArray();

            if (Anima2Cus00Count >= party.Length)
            {
                return; // CHECKED NO > 0 fails: nothing (o:cus_00_count does not grow) -- [CHECK NEXT] not confirmed
            }

            var p = party[Anima2Cus00Count];
            Anima2Cus00Count++;
            int angle = Anima2Custom00Angle[Anima2Cus00Count - 1];
            var off = Anima2Custom00GuidePx[Anima2Cus00Count - 1]; // ACTION_SET: cus_00_base = cus_00_count = k + 1 -> behaviour k + 1
            float bx = AnimaScreenPxX(Boss.Position), by = AnimaScreenPxY(Boss.Position), gy = by + off.y;

            if (gy <= 260f)
            {
                gy = 260f;
            }
            else if (gy >= 560f)
            {
                gy = 550f; // screenguided basic.act POS_CHECK: ypos <= 260 -> 260, >= 560 -> 550
            }

            var at = AnimaFindPixelToWorld(bx + off.x, gy);
            var cube = new NabelObjective
            {
                Id = NabelObjectives.Count + 1,
                Kind = NabelObjectiveKind.AnimaScreenCube,
                OwnerId = p.Id,
                Position = at,
                Anchor = p.Position,
                Destination = at,
                Required = 1,
                Hp = 1,
                MaxHp = 1,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex,
                Direction = angle,
                Variant = k,
                RoomId = p.RoomId
            };
            NabelObjectives.Add(cube);
            NabelObjectives.Add(new NabelObjective
            {
                Id = NabelObjectives.Count + 1,
                Kind = NabelObjectiveKind.AnimaScreenLine,
                OwnerId = p.Id,
                Position = p.Position,
                Anchor = p.Position,
                Destination = p.Position,
                Required = 0,
                Hp = 1,
                MaxHp = 1,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex,
                Direction = angle,
                Variant = k,
                Counter = cube.Id,
                RoomId = p.RoomId
            });
            Emit("Anima2OpenLine", p.Position, angle, p.Id);
        }

        // the groups' last actions (PROC re-enables) and the groggy (action context, before the proc pass)
        void Anima2TrackRun()
        {
            if (Anima2Run >= Anima2RunMid && Anima2Run < Anima2RunOpen)
            {
                if (Anima2Pick >= 0 || Anima2RunSeen == 0 || NabelMechanicKind >= 0)
                {
                    return;
                }

                if (Anima2Run < Anima2RunHigh)
                {
                    Anima2On(Anima2T6 | Anima2T8);
                    Emit("Anima2MidEnd", Boss.Position, Anima2Run - Anima2RunMid, -1);
                } // Cube_Big_Survive_6: PROC T6, T8 ON
                else
                {
                    Anima2MidReady = Anima2HighReady = 0;
                    Anima2On(Anima2T6 | Anima2T8 | Anima2T9);
                    Emit("Anima2HighEnd", Boss.Position, Anima2Run - Anima2RunHigh, -1);
                } // Cube_Defense_3 / Find_Cube_2 / _3
                Anima2Run = -1;
                return;
            }

            if (Anima2Run == Anima2RunGroggy)
            {
                if (Anima2RunSeen == 0 && Anima2GroggyLoopTick >= 0 && TickIndex >= Anima2GroggyLoopTick)
                {
                    Anima2RunSeen = 1;
                    Anima2Clock(Anima2ClockGroogyLoop, Anima2GroogyLoopMs);
                    Emit("Anima2GroggyLoop", Boss.Position, EldirGroggyRatePct, -1);
                }

                if (NabelMechanicVulnerable)
                {
                    return;
                }

                // Groogy_Loop TARGET CASTING end -> NEXT BEHAVIOR: SET STAND ACTION, attack_reset, PROC T6 / T8 / T9 ON (TARGET CASTING end reception: EQ2-T 2, unconfirmed)
                Anima2MidReady = Anima2HighReady = 0;
                Anima2On(Anima2T6 | Anima2T8 | Anima2T9);
                Anima2Run = -1;
                Anima2GroggyLoopTick = -1;
                Anima2Clock(0, 0);
                Boss.PatternName = NabelPatternRules.Name(0, 2);
                Emit("Anima2GroggyEnd", Boss.Position, 0, -1);
            }
        }

        void Anima2Kick()
        { // B20 SET CUSTOM ACTION 20 (Kick, UNINTERRUPTIBLE): T17 OFF; Kick.act destroys the pattern objects
            Anima2Off(Anima2T17);
            Anima2LowKicked(); // v212: a low group's action is cut; kick.act's [CHECK TIME] 100 list destroys its objects
            ClearNabelMechanic();
            ClearEnemyZones();
            CancelBossProgram();
            PendingPattern = -1;
            PendingPatternTick = 0;
            Anima2Pick = -1;
            Anima2GroggyLoopTick = -1;
            Anima2Run = Anima2RunKick;
            Anima2RunTick = TickIndex;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = Anima2KickSeconds;
            Boss.PatternName = NabelPatternRules.Name(0, 2) + " · 시간 초과";
            Anima2Clock(Anima2ClockKick, Anima2KickSeconds * 1000);
            Emit("Anima2Kick", Boss.Position, Anima2RemainMs / 1000f, -1);
        }

        void Anima2PickLow()
        { // B8 SET GROUP ACTION low arrayAt(Action_Array, Attack_cnt)
            int slot = Anima2LowAt(Anima2AttackCnt);

            if (Anima2QaGroup == 1)
            {
                slot = Anima2QaSlot; // QA only (default OFF)
            }

            int attack = Anima2LowAttacks[slot];
            Anima2LowPicks++;
            Anima2LastAttack = attack;
            Emit("Anima2Pick", Boss.Position, attack, -1);

            if (Anima2LowBuilt[slot])
            {
                Anima2LowBegin(slot);
                return;
            } // v212: Cube_Relive / Cube_Line / Cube_Survive (RaidSimulation.Anima2Low.cs); v213: 3..6 (Anima2LowB.cs)
            Anima2Unbuilt++;
            Emit("Anima2Unbuilt", Boss.Position, attack, -1); // not built yet (slots 3..6) -- the boss stays idle
        }

        void Anima2PickMid()
        { // B15: T12 OFF + SET GROUP ACTION mid arrayAt(Middle_Array, mid_cnt)
            Anima2Off(Anima2T12);
            int slot = Anima2MidCnt < Anima2MidKinds ? Anima2MidAt(Anima2MidCnt) : 0;

            if (Anima2QaGroup == 2)
            {
                slot = Anima2QaSlot;
            }

            int attack = Anima2MidAttacks[slot];
            Anima2MidPicks++;
            Anima2LastAttack = attack;
            Emit("Anima2Pick", Boss.Position, attack, -1);
            int kind = Anima2MidKind[slot];

            if (kind >= 0)
            {
                Anima2Pick = kind;
                Anima2Run = Anima2RunMid + slot;
                Anima2RunSeen = 0;
                Anima2RunTick = TickIndex;
                return;
            }

            Anima2Unbuilt++;
            Emit("Anima2Unbuilt", Boss.Position, attack, -1);
            Anima2On(Anima2T6 | Anima2T8); // the chain's last action (not built) would turn PROC T6 / T8 on -- here at the pick tick (marked)
        }

        void Anima2PickHigh()
        { // B17: T15 OFF + SET GROUP ACTION high arrayAt(High_Array, high_cnt)
            Anima2Off(Anima2T15);
            int slot = Anima2HighCnt < Anima2HighKinds
                ? Anima2HighAt(Anima2HighCnt)
                : 0; // arrayAt beyond the size = 0 (ENGINE-Q7-EXPR 1-8)
            if (Anima2QaGroup == 3)
            {
                slot = Anima2QaSlot;
            }

            int attack = Anima2HighAttacks[slot];
            Anima2HighPicks++;
            Anima2LastAttack = attack;
            Emit("Anima2Pick", Boss.Position, attack, -1);
            Anima2Pick = Anima2HighKind[slot];
            Anima2Run = Anima2RunHigh + slot;
            Anima2RunSeen = 0;
            Anima2RunTick = TickIndex;
        }

        // once per tick while Anima phase 2 fights (RaidSimulation.cs, after the action context)
        void UpdateAnima2Ai()
        {
            if (!Anima2AiActive)
            {
                Anima2LowGone();
                return;
            } // v212: the low groups' objects go with their top parent
            if (NabelTransition || NabelPhaseTransitionActive || Boss.Hp <= 0)
            {
                Anima2LowGone();
                _patternRemaining = Mathf.Max(_patternRemaining, 1f);
                return;
            }

            UpdateAnima2Open();
            UpdateAnima2LowBoss(); // v212: a built low group's boss action context (RaidSimulation.Anima2Low.cs)
            Anima2TrackRun();

            // ---- PROC pass: proc.act triggers in number order ----
            if (!Anima2IsOn(Anima2Started))
            { // the first pass: T0 (players in the map) -> Incoming_0; T4 / T5 / T14 shuffle; T8 / T9 / T17 are ON
                Anima2Proc |= Anima2Started | Anima2T8 | Anima2T9 | Anima2T17 | Anima2ShuffleLow | Anima2ShuffleMid | Anima2ShuffleHigh;

                if (Players.Any(p => !p.Departed))
                {
                    Anima2BeginOpen();
                }
            }

            if (Anima2IsOn(Anima2ShuffleLow))
            {
                Anima2Proc &= ~Anima2ShuffleLow;
                Anima2LowArray = Anima2Shuffle(Anima2LowKinds, 3);
            } // T4: slots 0..6, slot 7 stays 0
            if (Anima2IsOn(Anima2ShuffleMid))
            {
                Anima2Proc &= ~Anima2ShuffleMid;
                Anima2MidArray = Anima2Shuffle(Anima2MidKinds, 2);
            } // T5
            if (Anima2IsOn(Anima2ShuffleHigh))
            {
                Anima2Proc &= ~Anima2ShuffleHigh;
                Anima2HighArray = Anima2Shuffle(Anima2HighKinds, 1);
            } // T14 (T14 < T15 but its RESET only matters after the 2nd high)
            if (Anima2IsOn(Anima2T6) && Anima2CheckTime(ref Anima2Base6, Anima2HalfThinkMs, false))
            {
                bool idle = Anima2Idle;

                if (idle && Anima2HighReady == 1 && Anima2HighCnt < Anima2HighMax && Anima2RemainMs >= Anima2HighMinRemainSeconds * 1000)
                {
                    Anima2Off(Anima2T6);
                    Anima2Off(Anima2T7);
                    Anima2On(Anima2T15);
                } // B13
                else if (idle && Anima2MidReady == 1)
                {
                    Anima2Off(Anima2T6);
                    Anima2Off(Anima2T7);
                    Anima2On(Anima2T12);
                } // B12
                else
                {
                    Anima2On(Anima2T7); // B7 (the data has no state check on this branch)
                }
            }

            if (Anima2IsOn(Anima2T7) && Anima2CheckTime(ref Anima2Base7, Anima2ThinkMs, true) && Anima2Idle)
            {
                if (Anima2AttackCnt < Anima2LowSlots - 1)
                {
                    Anima2PickLow();
                    Anima2AttackCnt++;
                }
                else
                {
                    Anima2PickLow();
                    Anima2Proc |= Anima2ShuffleLow;
                    Anima2AttackCnt = 0;
                } // B8 (slot 7 = 0), B9 T4 RESET
            }

            if (Anima2IsOn(Anima2T8)
                && Anima2CheckTime(
                    ref Anima2Base8,
                    Anima2QaGroup == 2 && !Anima2IsOn(Anima2QaT8Done) ? Anima2QaFirstMs : Anima2MidTimerMs,
                    true))
            {
                Anima2Proc |= Anima2QaT8Done;
                Anima2MidReady = 1;
                Anima2Off(Anima2T8);
            } // B10
            if (Anima2IsOn(Anima2T9)
                && Anima2CheckTime(
                    ref Anima2Base9,
                    Anima2QaGroup == 3 && !Anima2IsOn(Anima2QaT9Done) ? Anima2QaFirstMs : Anima2HighTimerMs,
                    true))
            {
                Anima2Proc |= Anima2QaT9Done;
                Anima2HighReady = 1;
                Anima2Off(Anima2T9);
            } // B11
              // T10 (CHECK TIME 100, mid_cnt >= 3) never fires: mid_cnt goes back to 0 at 2 (T12's else branch); T11 / T13 are empty; T16 is hard only
            if (Anima2IsOn(Anima2T12) && Anima2CheckTime(ref Anima2Base12, Anima2ThinkMs, true) && Anima2Idle)
            {
                if (Anima2MidCnt < Anima2MidKinds - 1)
                {
                    Anima2PickMid();
                    Anima2MidCnt++;
                    Anima2MidReady = 0;
                }
                else
                {
                    Anima2PickMid();
                    Anima2Proc |= Anima2ShuffleMid;
                    Anima2MidCnt = 0;
                    Anima2MidReady = 0;
                } // B15, B16 T5 RESET
            }

            if (Anima2IsOn(Anima2T15) && Anima2CheckTime(ref Anima2Base15, Anima2ThinkMs, true) && Anima2Idle)
            {
                if (Anima2HighCnt < Anima2HighKinds - 1)
                {
                    Anima2PickHigh();
                    Anima2HighCnt++;
                    Anima2HighReady = 0;
                }
                else
                {
                    Anima2PickHigh();
                    Anima2Proc |= Anima2ShuffleHigh;
                    Anima2HighCnt++;
                    Anima2HighReady = 0;
                } // B17, B18 T14 RESET, high_cnt++ (not reset)
            }

            if (Anima2IsOn(Anima2T17) && Anima2CheckTime(ref Anima2Base17, Anima2RemainPassMs, true, true))
            { // DUNGEON_KICK_TIMEOUT
                float left = TimeLimit - Elapsed;
                Anima2RemainMs = (int)Math.Max(0, Math.Min(99999000.0, left * 1000.0));

                if (left > 0 && left <= Anima2KickSeconds)
                {
                    Anima2Kick();
                }
            }

            UpdateAnima2LowObjects(); // v212: the low groups' passive objects, after the boss (action context, then PROC)
            _patternRemaining = Anima2Pick >= 0 ? 0f : Mathf.Max(_patternRemaining, 1f);
        }
    }
}
