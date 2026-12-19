#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 -- STAGE 1 of the original patterns (Research/ergon-extreme-20261211/P1-SPEC.md §1-§5, sec-A-normal.md;
    //  notes Research/ergon-extreme-20261211/stage1/STAGE1.md). This file: the action clock, ai/ergon_idle.lua, action/proc.act and the walk.
    //  The attack timelines are RaidSimulation.ErgonActs.cs, the passive objects RaidSimulation.ErgonObjects.cs.
    //
    // AI (ergon_idle.lua, P1-SPEC §3): [think term] 600 ms, only while the boss is idle (stand / walk; the Bakal / Eldir reading of when a
    //  think runs). The tree's eight 50 % branches pick slot 1 / 3 / 5 / 4 / 10 / 18 / 15 or nothing (25 %); a pick on cooltime does
    //  NOTHING that think (no other slot is tried). `math.random(100)` is computed and unused by the lua (not drawn here: our RNG is not
    //  the engine's). [init cooltime] counts from the first think of the fight, [cooltime] restarts when the attack starts (the Bakal
    //  reading). All seven AI slots are built in stage 1.
    // proc.act (P1-SPEC §4): T0 (first boss update: tables, Incoming_Extreme, T2), the three timers main 65 s (T2-T4) / pillar 30 s (T5-T7) /
    //  normal 25 s (T8-T10) with their state values 1 / 2 / 3 and gates, T25 EXTEND_PILLAR_TIMER, the wipe rule T26 / T27. Evaluated every
    //  tick in trigger order before the AI think (PROJECT RULE: the AI / Proc order on one tick is 미확인). pattern_pause is always 0
    //  (T19 / T20 have no caller). "no emblempillar 109119044" is always true in stage 1 (no pillar object is built).
    //  PROJECT RULE (stage 1 stand-in, no pattern replaced): a Proc pick whose attack is NOT BUILT is skipped and counted (VSkipPillar /
    //  VSkipNormal / VSkipMain / VSkipEscape + Emit "ErgonProcSkip") and the scheduler continues with the timer restart that the original
    //  attack's own end performs (data): pillar picks -> PROC T5 (Crush_BigRock_x_2), normal-pool picks -> PROC T8 (their Rest / Rest_Short
    //  f23 / f9 with pattern_state 3; MP2 also T25 from MainPattern_2_5), main picks -> PROC T2 + T25 (MP_1_4 / 1_5 / 3_5 / 4_7 / 4_7_Groggy).
    //  Without it an unbuilt pick would freeze its timer at state 3 / 2 and block the whole normal pool (T10 needs pillar_pattern_state < 2).
    // Movement (P1-SPEC §3, 미확인 destination rule 11 / move method 0): PROJECT RULE = the Bakal stage-1 walk: an idle boss walks toward
    //  (target x -+ 150 px, target y) -- [keep range distance with target] 150 10 -- at the project boss walk speed 4.2 world units / s
    //  (BakalAiRules.WalkSpeed; [move speed] 650 meaning 미확인), stopping within 10 px of that point. Target = the nearest living player.
    //  Facing: an idle boss and an attack start face the target (PROJECT RULE, as Bakal: the .mob / .act have no direction rule for it).
    // Stage 2 (Research/ergon-extreme-20261211/stage2/STAGE2.md): the Proc normal-pool attacks 0 / 2 / 6 / 7 / 8 / 9 / 14
    //  (RaidSimulation.ErgonActs2.cs / ErgonObjects2.cs) and Neutralize (RaidSimulation.ErgonNeutralize.cs). Still not built (counted /
    //  listed): the pillar pool 11 / 12 / 17, the mains 13 / 19 / 20 (MP1 / MP3 / MP4), Escape (etc 43), the hidden gimmick monster, the
    //  phase change (phase order 1 -> 2 -> 3), followobject 109119090, Incoming_Extreme's key lock / camera / notices, SUB ANI layers, sounds.
    // Stage 3 (Research/ergon-extreme-20261211/stage3/STAGE3.md): the pillar pool 11 / 12 / 17 (RaidSimulation.ErgonPillars.cs: crash rocks,
    //  emblempillar, the hidden gimmick monster 109016955, the mark emblemfinder_extreme), the mains 13 / 19 / 20 with the Proc judges
    //  T11-T24 and Escape (etc 43) (RaidSimulation.ErgonMains.cs). The stage-1 skip counters stay as the fallback of a pick that cannot start.
    // State: int[] ErgonAiVar (ErgonRules.VLen, snapshot v118, v119 = 112 slots, v120 = 128 slots, Clone deep copy, DawnRaidTransport copy).
    public static partial class ErgonRules
    {
        public const int ThinkTicks = 36; // [think term] 600
        public const float PxX = 56f, PxY = 32f, HeightPx = 65f, Rate = .29f; // the room scale (DragonRules) and the engine y rate 0.29
        public const int MapXStart = 0, MapXEnd = 1567, MapYStart = 113, MapYEnd = 570, MapXCenter = 769, MapYCenter = 315; // dgn create var
        public const int KeepRangePx = 150, KeepRangeSlackPx = 10; // [keep range distance with target] 150 10 0 0
        public const int MainMs = 65000, PillarMs = 30000, PatternMs = 25000, ExtendPillarMs = 28500, ExtendPatternMs = 23500, WipeMs = 4500;

        // action ids: the .act files built in stage 1 (attacks = 100 + [attack action definition] slot)
        public const int ActStay = 0, ActMove = 1, ActIncoming = 2, ActRest = 3, ActRestShort = 4,
            ActN1 = 101, ActN3 = 103, ActN4 = 104, ActN5 = 105, ActN9 = 110, ActN7 = 115, ActN8 = 118,
            ActNeutralize = 5, // stage 2: Neutralize.act (RaidSimulation.ErgonNeutralize.cs)
            // stage 2 normal-pool picks (100 + slot) and their chained [etc action]s (200 + custom index, P1-SPEC 2-2)
            ActN0 = 100, ActN2 = 102, ActN6 = 106, ActSS1 = 107, ActOP1 = 108, ActOP2 = 109, ActMP2 = 114,
            ActSS1_2 = 204, ActSS1_3 = 205, ActSS1_4 = 206, ActOP1_2 = 209, ActOP1_3 = 210, ActOP2_2 = 211, ActN6_2 = 216, ActN6_3 = 217,
            ActMP2_1 = 218 /* .. ActMP2_5 = 222 */, ActOP2_3 = 223, ActN2_1 = 242;
        public static readonly int[] AiSlots = { 1, 3, 4, 5, 10, 15, 18 };

        // [attack action definition] slots 0..22: [init cooltime] / [cooltime] ms (ergon_phase_1.mob, P1-SPEC 2-1)
        public static readonly int[] InitCool = { 5000, 5000, 5000, 5000, 5000, 0, 0, 5000, 5000, 5000, 5000, 0, 0, 0, 0, 5000, 0, 0, 5000, 0, 0, 0, 0 };
        public static readonly int[] Cool = { 20000, 20000, 20000, 20000, 20000, 0, 0, 15000, 15000, 15000, 18000, 0, 0, 0, 0, 15000, 0, 0, 15000, 0, 0, 0, 0 };
        public const int Slots = 23;

        // proc.act B13..B20 -> attack slot; pattern_pillar 8..10 -> B8..B10 -> slot
        public static readonly int[] NormalPool = { 0, 2, 5, 6, 7, 8, 9, 14 };
        public static readonly int[] PillarPool = { 11, 12, 17 };

        // BASE ANI [DELAY]s (Research/ergon-extreme-20261211/dump/boss-acts-all-anis.txt; none of these ANIs has [LOOP START] / [LOOP END])
        public sealed class Act
        {
            public int Id, TotalMs;
            public string Clip, Name;
            public bool Loop, Hold; // Hold = [UNINTERRUPTIBLE] (the neutralize gauge waits at 99.9, ErgonNeutralize.cs)
            public int[] Start; // frame start ms (sum of the DELAYs before it); Start[Frames] = TotalMs

            public int Frames => Start.Length - 1;

            public int FrameAt(double ms)
            {
                if (Loop && TotalMs > 0)
                {
                    ms %= TotalMs;
                }

                for (int f = Frames - 1; f >= 0; f--)
                {
                    if (ms >= Start[f])
                    {
                        return f;
                    }
                }

                return 0;
            }
        }

        static Act A(int id, string clip, string name, string delays, bool loop = false, bool hold = false)
        {
            var d = new List<int>();

            foreach (var tok in delays.Split(' '))
            {
                int x = tok.IndexOf('x');
                int v = int.Parse(x < 0 ? tok : tok.Substring(0, x));
                int n = x < 0 ? 1 : int.Parse(tok.Substring(x + 1));

                for (int i = 0; i < n; i++)
                {
                    d.Add(v);
                }
            }

            var start = new int[d.Count + 1];

            for (int i = 0; i < d.Count; i++)
            {
                start[i + 1] = start[i] + d[i];
            }

            return new Act { Id = id, Clip = clip, Name = name, Start = start, TotalMs = start[d.Count], Loop = loop, Hold = hold };
        }

        public static readonly Act[] Acts =
        {
            A(ActStay, "ergon_stay", "은자 에르곤", "120x12", true), // stay/stay.ani 1440
            A(ActMove, "ergon_move", "은자 에르곤", "120x6", true), // move/move.ani 720
            A(ActIncoming, "ergon_incoming", "은자 에르곤 · 등장", "4500 1400 120x12 80 100 870 80x3 40x2 80x10 140 110 90 460x2 80", hold: true), // 10850
            A(ActRest, "ergon_rest", "은자 에르곤", "120x5 240 120x4 180 90x10 120x2 180 240"), // rest/rest.ani 3060
            A(ActRestShort, "ergon_rest_short", "은자 에르곤", "120x2 240 120x4 180 120x2"), // rest_short/rest.ani 1380
            A(ActN1, "ergon_attack_normal_1", "은자 에르곤 · 회전 십자", "120x4 150x48 80"), // 7760
            A(ActN3, "ergon_attack_normal_3", "은자 에르곤 · 휩쓸기", "500 1040 100 80 60x2 120 500 120 60x3 150x2 60x12 100 80x2 120x3 60x4 90x3 120x2 180x2 160x2 80x2"), // 5990
            A(ActN4, "ergon_attack_normal_4", "은자 에르곤 · 분신 사선", "120 60x10 240 100 80 60x2 80 120x3 80 60x2 80 120 60x13 180x13 480 300 800 40x3 400 100 60 100 800 900 120 60x2 500x2 150 40x3 500 60x2 150 50 60x4 70 80 90 120x2 980 100x6 120x4 80"), // 14470
            A(ActN5, "ergon_attack_normal_5", "은자 에르곤 · 중앙 십자", "120x30 480 120x26 480 120x26 480 120x26 480 80"), // 14960
            A(ActN9, "ergon_attack_normal_9", "은자 에르곤 · 고리 도약", "80x6 120 60x14 240 100 80 60x2 80x2 120x2 420 80 60x2 80 120 240 800 60x2 120 300 350 80x3 530 60x2 300 50 60 70 80 90 70 80 90 120x2 760 100x6 120x4 80"), // 9070
            A(ActN7, "ergon_attack_normal_7", "은자 에르곤 · 휩쓸기", "500 1020 120 80x3 100x2 500 80 60x2 120x2 60x12 100 80x2 120x3 60x4 90x3 120x2 180x2 160x2 80x2"), // 5950
            A(ActN8, "ergon_attack_normal_8", "은자 에르곤 · 부채꼴 고리", "120 60x10 240 100 80 86x2 115 600x2 120x2 80x2 86x2 115 80 120 180x2 500 80"), // 4454
            // ---- stage 2 (boss-acts-all-anis.txt; hold = the .act [UNINTERRUPTIBLE]) ----
            A(ActNeutralize, "ergon_neutralize", "은자 에르곤 · 무력화", "120x5 15000"), // neutralize/groggy.ani 15600
            A(ActN0, "ergon_attack_normal_0", "은자 에르곤 · 바위 고리", "120x4 150x12 180 150 80 60x2 120 250x2 800 250x4 300 150 80 60x2 120 80x2 250 80 300 500 80", hold: true), // 7370
            A(ActN2, "ergon_attack_normal_2", "은자 에르곤 · 돌무더기", "500x2 80x6 120 180 120 80x2 360 80x3 600 100 60 160 120x2 500x2 80", hold: true), // 4900
            A(ActN2_1, "ergon_attack_normal_2_1", "은자 에르곤 · 돌무더기", "500x2 80x6 120 180 120 80x2 360 80x3 600 100 60 160 120x2 500x2"), // 4820
            A(ActN6, "ergon_attack_normal_6", "은자 에르곤 · 지진", "100x7 120x3 80x2 100 120x5 80", hold: true), // 2000
            A(ActN6_2, "ergon_attack_normal_6_2", "은자 에르곤 · 지진", "120x3", true, true), // 360 loop
            A(ActN6_3, "ergon_attack_normal_6_3", "은자 에르곤 · 지진", "120x8 240 120 1240 80"), // 2640
            A(ActSS1, "ergon_attack_stoneshower_1", "은자 에르곤 · 돌 소나기", "90 260 190 100x4 80x2 120x2 130 50 20 70 90x2 80 70x2 90 360 100 80", hold: true), // 2640
            A(ActSS1_2, "ergon_attack_stoneshower_1_2", "은자 에르곤 · 돌 소나기", SsLoop, hold: true), // 6310
            A(ActSS1_3, "ergon_attack_stoneshower_1_3", "은자 에르곤 · 돌 소나기", SsLoop, hold: true), // 6310
            A(ActSS1_4, "ergon_attack_stoneshower_1_4", "은자 에르곤 · 돌 소나기", "120 160 180 160x2 170 100x2 90"), // 1240
            A(ActOP1, "ergon_attack_onepiece_1", "은자 에르곤 · 일격", "120x11 240 100 200 80", hold: true), // 1940
            A(ActOP1_2, "ergon_attack_onepiece_1_2", "은자 에르곤 · 일격", "120 80x3 600x2 100 60 160 120x2 80", hold: true), // 2200
            A(ActOP1_3, "ergon_attack_onepiece_1_3", "은자 에르곤 · 일격", "800x2 120x8 600 120 360 480 100x6 120x6 80"), // 5520
            A(ActOP2, "ergon_attack_onepiece_2", "은자 에르곤 · 일격", "120x11 240 100 200 80", hold: true), // 1940
            A(ActOP2_2, "ergon_attack_onepiece_2_2", "은자 에르곤 · 일격", "60 120 80 600 120 80x3 180x2 60 120 80 600 120 80x3 180x2", hold: true), // 3160
            A(ActOP2_3, "ergon_attack_onepiece_2_3", "은자 에르곤 · 일격", "800x2 120x8 600 120 360 480 100x6 120x6 80"), // 5520
            A(ActMP2, "ergon_attack_mainpattern_2", "은자 에르곤 · 지진 연쇄", "120x8 560 80 1320 190 80", hold: true), // 3190
            A(ActMP2_1, "ergon_attack_mainpattern_2_1", "은자 에르곤 · 지진 연쇄", "160 120x3 600x2 100 60 160 120 3000 80", hold: true), // 5240
            A(ActMP2_1 + 1, "ergon_attack_mainpattern_2_2", "은자 에르곤 · 지진 연쇄", "100 80 60x2 80 120" + Mp22Body + " 60x3 100 120x5 80", hold: true), // 9020
            A(ActMP2_1 + 2, "ergon_attack_mainpattern_2_3", "은자 에르곤 · 지진 연쇄", "100 60x5 120 80 60 80 560 120x2 60 100 500 60 80 120 500 120 80 120x5 60 100x4 1500 80", hold: true), // 5800
            A(ActMP2_1 + 3, "ergon_attack_mainpattern_2_4", "은자 에르곤 · 지진 연쇄", "120 60x47 100 80x2 1000 120 80", hold: true), // 4400
            A(ActMP2_1 + 4, "ergon_attack_mainpattern_2_5", "은자 에르곤 · 지진 연쇄", "100 60x5 120 80 60 80 500 120x2 60 100 500 60 80 120 500 120 80 120x5 60 100x4 1000 80", hold: true), // 5240
        };

        // attack_stoneshower_1_2 / 1_3: bigstonecastingloop_02.ani (55 frames, 6310); attack_mainpattern_2_2: 18 repeats of "100 60x2 80 120"
        const string SsLoop = "130 120x3 130 120x3 130 120x3 130 120x2 110 120 110x3 120 110x3 120 110x3 120 110x3 120 110x3 120 110x3 120 110x3 120 110x3 120 110x3 120 110 80";
        const string Mp22Body = " 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120 100 60x2 80 120"; // a const: Acts (above) is initialised first

        public static Act Get(int id)
        {
            for (int i = 0; i < Acts.Length; i++)
            {
                if (Acts[i].Id == id)
                {
                    return Acts[i];
                }
            }

            for (int i = 0; i < Acts3.Length; i++) // stage 3 (RaidSimulation.ErgonMains.cs)
            {
                if (Acts3[i].Id == id)
                {
                    return Acts3[i];
                }
            }

            for (int i = 0; id >= 1000 && i < ErgonP2Rules.MainActs.Length; i++) // 2026-12-12 phase 2 stage 3 mains (RaidSimulation.ErgonP2Mains.cs)
            {
                if (ErgonP2Rules.MainActs[i].Id == id)
                {
                    return ErgonP2Rules.MainActs[i];
                }
            }

            for (int i = 0; id >= 1000 && i < ErgonP2Rules.MainActs2.Length; i++) // 2026-12-12 phase 2 stage 4 mains (RaidSimulation.ErgonP2Mains2.cs)
            {
                if (ErgonP2Rules.MainActs2[i].Id == id)
                {
                    return ErgonP2Rules.MainActs2[i];
                }
            }

            for (int i = 0; id >= 1000 && i < ErgonP2Rules.Acts.Length; i++) // 2026-12-12 phase 2 (RaidSimulation.ErgonP2.cs)
            {
                if (ErgonP2Rules.Acts[i].Id == id)
                {
                    return ErgonP2Rules.Acts[i];
                }
            }

            if (id >= 3000) return ErgonP3Rules.Get(id); // 2026-12-12 p3: phase-3 actions (RaidSimulation.ErgonP3.cs)

            return null;
        }

        // ---- AI var slots ----
        public const int VInit = 0, VAct = 1, VTick = 2, VFacing = 3, VWalking = 4,
            VMoveOn = 5, VMoveA = 6, VMoveB = 7, VFromX = 8, VFromY = 9, VToX = 10, VToY = 11, VMoveType = 12, // INTERPOLATION (map px x16)
            VProcOn = 13, // proc.act trigger enable bits (T0..T27)
            VMainTimer = 14, VMainState = 15, VCoreTimer = 16, VPillarState = 17, VPatternTimer = 18, VPatternState = 19, // ticks / states
            VSel0 = 20 /* ..27 pattern_select_0..7 */, VPil0 = 28 /* ..30 */, VMainSel0 = 31, VMainSel1 = 32,
            VTotalCount = 33, VCountdown = 34, VWipeSince = 35, VEscapeUsed = 36,
            VThinks = 37, VNoPick = 38, VCoolWaits = 39, VStarts = 40, VSkipPillar = 41, VSkipNormal = 42, VSkipMain = 43, VSkipEscape = 44,
            VThinkInit = 45,
            VCool = 46 /* ..68: ready tick per slot 0..22 */,
            VSlotStarts = 69 /* ..91 per slot */,
            VA = 92, VB = 93, VC = 94, VD = 95, VE = 96, VF = 97, VG = 98, VH = 99, // per-act vars (angle_count, target_x, teleport x / y, timers)
            VObjDropped = 100, VLastHits = 101,
            // stage 2 (snapshot v119; a v118 array of 104 restores into the first 104)
            VBreaks = 102, VRecoverUntil = 103, VVulnUntil = 104, // neutralize (ErgonNeutralize.cs; ticks)
            VMp2 = 105 /* ..109 o:main_pattern_2_1..2_5 */, VOpX = 110, VOpY = 111, // MP2 order, OnePiece target_x / y_pos (across chained actions)
            // stage 3 (snapshot v120; a v119 array of 112 restores into the first 112, RaidSimulation.ErgonMains.cs)
            VMsi = 112, // c:moon_stone_index
            VMp1State = 113, VMp3State = 114, VMp4State = 115, // c:main_pattern_1 / 3 / 4_state (0 idle, 1 running, 2 a pillar exploded, 3 success, 4 failed)
            VMpCount = 116, VMpTotal = 117, // o:main_pattern_x_pillar_count (the NUMBERSET) and the pillars needed (total_count / 4)
            VCastStart = 118, VCastMs = 119, VCastName = 120, VCastPausedAt = 121, // the boss screen casting gauge (TARGET CASTING SCREEN GAUGE)
            VEscapeTick = 122, VMainSlot = 123, VPhaseShift = 124, // Escape start tick, the running main slot (13 / 19 / 20), HP-0 phase hook
            // p1done (snapshot v121): slot 125 was the stage-3 VSkipQuake13 counter (type 13 is built now)
            VMp4Dist = 125, // o:main_pattern_4_distance (MP4_4 INIT 1500 / T1 -100, MP4_6 T1 +100)
            VTlCount = 126, VTlNext = 127, // MP4_5 targetlineattacker burst left / next tick ms; MP4_6 T1 next ms (RaidSimulation.ErgonField.cs)
            VLen = 128;

        // proc trigger bits
        public const int T3 = 1 << 3, T4 = 1 << 4, T6 = 1 << 6, T7 = 1 << 7, T10 = 1 << 10, T26 = 1 << 26, T27 = 1 << 27,
            T12 = 1 << 12, T13 = 1 << 13, T14 = 1 << 14, T16 = 1 << 16, T17 = 1 << 17, T18 = 1 << 18, T22 = 1 << 22, T23 = 1 << 23, T24 = 1 << 24,
            MainJudgeBits = T12 | T13 | T14 | T16 | T17 | T18 | T22 | T23 | T24; // stage 3 (T11 / T15 / T21 are one-pass starts, ErgonMains.cs)
    }

    public partial class RaidSimulation
    {
        public int[] ErgonAiVar = NewErgonAiVar();

        // tests / QA only (never set by the game, not in the snapshot): hold the lua think, the walk and proc.act; a started action and the
        //  objects keep running (ForceErgonAttack drives one attack in isolation)
        public bool ErgonAiHold;

        public static int[] NewErgonAiVar()
        {
            var v = new int[ErgonRules.VLen];
            v[ErgonRules.VAct] = -1;
            v[ErgonRules.VFacing] = -1;
            return v;
        }

        void ResetErgonAi()
        {
            ErgonAiVar = NewErgonAiVar();
            ClearErgonObjects();
        }

        public int ErgonAiCount(int slotVar) => ErgonAiVar[slotVar];
        public ErgonRules.Act ErgonActDef => ErgonRules.Get(ErgonAction);
        public bool ErgonIdle => ErgonPhase3 ? !ErgonFinalIntro && ErgonAiVar[ErgonRules.VAct] < 0 /* 2026-12-12 p3 */ : !ErgonGiant && ErgonAiVar[ErgonRules.VAct] < 0; // 2026-12-12 p2 giant: not idle during the giant
        bool ErgonFighting => IsErgon && Mode == EncounterMode.Fighting && Boss.Hp > 0;

        static int ErgonMsTicks(double ms) => (int)Math.Round(ms * 60 / 1000.0);

        // ---- random (server RNG): legacyRandom(a, b) = a .. b-1, rr(a, b) = a .. b (ENGINE-Q7-EXPR) ----
        int ErLr(int a, int b) => b <= a ? a : a + (int)(NextRandom() % (uint)(b - a));

        int ErRr(int a, int b) => b <= a ? a : a + (int)(NextRandom() % (uint)(b - a + 1));

        bool ErHalf() => NextRandom() % 2u == 0; // getrandomIsPercent(50)

        // ---- map px <-> world ----
        public static Vector2 ErgonMapAt(float x, float y) => ErgonAt(x, y);

        Vector2 ErgonBossPx => ErgonPx(Boss.Position);

        PlayerState ErgonTarget()
        {
            PlayerState best = null;
            float bd = float.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoomId)
                {
                    continue;
                }

                float d = (p.Position - Boss.Position).sqrMagnitude;

                if (d < bd)
                {
                    bd = d;
                    best = p;
                }
            }

            return best;
        }

        int ErgonAliveCount()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Hp > 0 && !Players[i].Departed && Players[i].RoomId == BossRoomId)
                {
                    n++;
                }
            }

            return n;
        }

        // called every combat tick from Step next to UpdateBakalAi
        void UpdateErgonAi()
        {
            if (!ErgonFighting)
            {
                return;
            }

            if (ErgonPhase3)
            {
                UpdateErgonFinalAi();
                return;
            }

            if (ErgonPhase2)
            {
                UpdateErgonP2Ai(); // 2026-12-12 phase 2 (RaidSimulation.ErgonP2.cs)
                return;
            }

            var v = ErgonAiVar;

            if (v[ErgonRules.VInit] == 0 && !ErgonAiHold)
            {
                v[ErgonRules.VInit] = 1;
                ErgonProcStart(); // proc.act T0 (LIMIT 1)
            }

            if (v[ErgonRules.VAct] >= 0)
            {
                StepErgonAct();
            }

            ErgonHeldBreak();

            if (!ErgonAiHold)
            {
                UpdateErgonProc();

                if (v[ErgonRules.VAct] < 0)
                {
                    ErgonIdleStep();
                }
            }

            UpdateErgonObjects();
            UpdateErgonOcc(); // p1done: MP4 quakeoccupation rows (RaidSimulation.ErgonField.cs)
        }

        // ---------------- actions ----------------
        void BeginErgonAct(int id, bool faceTarget)
        {
            var v = ErgonAiVar;
            var d = ErgonRules.Get(id);
            v[ErgonRules.VAct] = id;
            v[ErgonRules.VTick] = TickIndex;
            v[ErgonRules.VWalking] = 0;
            v[ErgonRules.VMoveOn] = 0;

            for (int i = ErgonRules.VA; i <= ErgonRules.VH; i++)
            {
                v[i] = 0;
            }

            var t = ErgonTarget();

            if (faceTarget && t != null && Math.Abs(t.Position.x - Boss.Position.x) > .001f)
            {
                v[ErgonRules.VFacing] = t.Position.x > Boss.Position.x ? 1 : -1;
            }

            ErgonActionChanged();
            Boss.PatternName = d != null ? d.Name : ErgonName;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = d != null ? d.TotalMs / 1000f : 0;
            Emit("ErgonAct", Boss.Position, id, -1);
            ErgonActEnter(id); // ON SET ACTION + frame 0 (RaidSimulation.ErgonActs.cs)
        }

        void EndErgonAct()
        {
            var v = ErgonAiVar;
            v[ErgonRules.VAct] = -1;
            v[ErgonRules.VTick] = TickIndex;
            v[ErgonRules.VMoveOn] = 0;
            ErgonActionChanged();
            Boss.PatternName = ErgonName;
        }

        // SET ATTACK ACTION / SET CUSTOM ACTION n from inside an action, or the action's end
        void ErgonChain(int id)
        {
            if (id < 0)
            {
                EndErgonAct();
            }
            else
            {
                BeginErgonAct(id, false);
            }
        }

        // elapsed ms of the current action this tick and the previous tick
        // Compute both edges from integer ticks. Subtracting a fractional step
        // from tick 31 produces 499.99999999999994 and replays the 500 ms cue.
        double ErgonActMs => (TickIndex - ErgonAiVar[ErgonRules.VTick]) * 1000.0 / 60.0;
        double ErgonPreviousActMs => (TickIndex - ErgonAiVar[ErgonRules.VTick] - 1) * 1000.0 / 60.0;

        void StepErgonAct()
        {
            var v = ErgonAiVar;
            int id = v[ErgonRules.VAct];
            var d = ErgonRules.Get(id);

            if (d == null)
            {
                EndErgonAct();
                return;
            }

            double e = ErgonActMs, pe = ErgonPreviousActMs;
            StepErgonMove(e);

            if (ErgonActStep(id, d, e, pe))
            {
                return; // the action chained / ended inside
            }

            if (v[ErgonRules.VAct] == id && e >= d.TotalMs && !d.Loop) // stage 2: a looping action (Normal_6_2) leaves only by its own trigger
            {
                EndErgonAct(); // a non-looping ANI without SET ATTACK / CUSTOM ACTION returns to the waiting action (ENGINE-Q7-EXPR)
            }
        }

        // frame f of the current action starts on this tick
        bool ErFrame(ErgonRules.Act d, int f, double e, double pe) => f < d.Start.Length && pe < d.Start[f] && e >= d.Start[f];

        // ---- [INTERPOLATION MOVE TARGET] [FRAME] a b: from the start of frame a to the start of frame b + 1 (NOTES 189-206) ----
        // type 0 linear, 1 ACCEL 2u - u^2, 2 CIRC OUT sqrt(1 - (1 - u)^2), 3 EASING QUINT IN u^5, 4 EASING QUART IN u^4
        void ErgonMoveTo(ErgonRules.Act d, int fa, int fb, Vector2 toPx, int type)
        {
            var v = ErgonAiVar;
            var from = ErgonBossPx;
            v[ErgonRules.VMoveOn] = 1;
            v[ErgonRules.VMoveA] = d.Start[fa];
            v[ErgonRules.VMoveB] = d.Start[Math.Min(fb + 1, d.Frames)];
            v[ErgonRules.VFromX] = (int)Math.Round(from.x * 16);
            v[ErgonRules.VFromY] = (int)Math.Round(from.y * 16);
            var g = ErgonRoomGeo; // 2026-12-12 the current map's room (phase 2: 100011751 / 100012217)
            var to = new Vector2(Mathf.Clamp(toPx.x, g.MinX, g.MaxX), Mathf.Clamp(toPx.y, g.MinY, g.MaxY));
            v[ErgonRules.VToX] = (int)Math.Round(to.x * 16);
            v[ErgonRules.VToY] = (int)Math.Round(to.y * 16);
            v[ErgonRules.VMoveType] = type;
        }

        void StepErgonMove(double e)
        {
            var v = ErgonAiVar;

            if (v[ErgonRules.VMoveOn] == 0 || e < v[ErgonRules.VMoveA])
            {
                return;
            }

            double span = Math.Max(1, v[ErgonRules.VMoveB] - v[ErgonRules.VMoveA]);
            double u = Math.Min(1, (e - v[ErgonRules.VMoveA]) / span);
            int mt = v[ErgonRules.VMoveType];
            double k = mt == 1 ? 2 * u - u * u : mt == 2 ? Math.Sqrt(1 - (1 - u) * (1 - u)) : mt == 3 ? Math.Pow(u, 5) : mt == 4 ? Math.Pow(u, 4) : mt == 5 ? 1 - Math.Pow(1 - u, 5) : u; // 3 QUINT IN, 4 QUART IN (stage 2), 5 QUINT OUT (stage 3)
            float x = (float)(v[ErgonRules.VFromX] / 16.0 + (v[ErgonRules.VToX] - v[ErgonRules.VFromX]) / 16.0 * k);
            float y = (float)(v[ErgonRules.VFromY] / 16.0 + (v[ErgonRules.VToY] - v[ErgonRules.VFromY]) / 16.0 * k);
            Boss.Position = ErgonAt(x, y);

            if (u >= 1)
            {
                v[ErgonRules.VMoveOn] = 0;
            }
        }

        // ---------------- idle: the lua think and the walk ----------------
        void ErgonIdleStep()
        {
            var v = ErgonAiVar;
            var t = ErgonTarget();

            if (t == null)
            {
                v[ErgonRules.VWalking] = 0;
                return;
            }

            if (Math.Abs(t.Position.x - Boss.Position.x) > .05f)
            {
                v[ErgonRules.VFacing] = t.Position.x > Boss.Position.x ? 1 : -1;
            }

            if (v[ErgonRules.VThinkInit] == 0)
            {
                v[ErgonRules.VThinkInit] = 1;

                for (int i = 0; i < ErgonRules.Slots; i++)
                {
                    v[ErgonRules.VCool + i] = TickIndex + ErgonMsTicks(ErgonRules.InitCool[i]); // [init cooltime] from the first think
                }
            }

            if (TickIndex % ErgonRules.ThinkTicks == 0)
            {
                v[ErgonRules.VThinks]++;
                int pick = ErgonThink();

                if (pick < 0)
                {
                    v[ErgonRules.VNoPick]++;
                }
                else if (TickIndex < v[ErgonRules.VCool + pick])
                {
                    v[ErgonRules.VCoolWaits]++; // isSkillCooltime -> Idle:setAction(-1): nothing this think
                }
                else
                {
                    ErgonStartAttack(pick);
                    return;
                }
            }

            // PROJECT RULE walk (header)
            var s = ErgonBossPx;
            var q = ErgonPx(t.Position);
            float side = s.x >= q.x ? 1 : -1;
            var goal = ErgonAt(q.x + side * ErgonRules.KeepRangePx, q.y);
            var goalPx = ErgonPx(goal);

            if (Math.Abs(goalPx.x - s.x) > ErgonRules.KeepRangeSlackPx || Math.Abs(goalPx.y - s.y) > ErgonRules.KeepRangeSlackPx)
            {
                var delta = goal - Boss.Position;
                Boss.Position = ErgonMove(Boss.Position, Boss.Position + delta.normalized * Mathf.Min(delta.magnitude, BakalAiRules.WalkSpeed * FixedStep));
                v[ErgonRules.VWalking] = 1;
            }
            else
            {
                v[ErgonRules.VWalking] = 0;
            }
        }

        // ai/ergon_idle.lua action(): returns the attack slot or -1 (P1-SPEC §3 tree)
        int ErgonThink()
        {
            if (ErHalf())
            { // A
                if (ErHalf())
                { // A1
                    if (ErHalf())
                    {
                        return 1;
                    }

                    return ErHalf() ? 3 : 5;
                }

                if (ErHalf())
                {
                    return ErHalf() ? 4 : 10;
                }

                return ErHalf() ? 18 : 15;
            }

            if (ErHalf())
            { // B1
                if (ErHalf())
                {
                    return ErHalf() ? 18 : 15;
                }

                return ErHalf() ? 4 : 1;
            }

            return -1; // B: return
        }

        static int ErgonSlotAct(int slot)
        {
            switch (slot)
            {
                case 1: return ErgonRules.ActN1;
                case 3: return ErgonRules.ActN3;
                case 4: return ErgonRules.ActN4;
                case 5: return ErgonRules.ActN5;
                case 10: return ErgonRules.ActN9;
                case 15: return ErgonRules.ActN7;
                case 18: return ErgonRules.ActN8;
                case 0: return ErgonRules.ActN0; // stage 2: the Proc normal pool
                case 2: return ErgonRules.ActN2;
                case 6: return ErgonRules.ActN6;
                case 7: return ErgonRules.ActSS1;
                case 8: return ErgonRules.ActOP1;
                case 9: return ErgonRules.ActOP2;
                case 14: return ErgonRules.ActMP2;
                case 11: return ErgonRules.ActCBR1; // stage 3: the pillar pool (RaidSimulation.ErgonPillars.cs)
                case 12: return ErgonRules.ActCBR2;
                case 17: return ErgonRules.ActCBR4;
                case 13: return ErgonRules.ActMP1; // stage 3: the mains (RaidSimulation.ErgonMains.cs)
                case 19: return ErgonRules.ActMP3;
                case 20: return ErgonRules.ActMP4;
                default: return -1; // 16 Crush_BigRock_3: no caller in the data (P1-SPEC §6 #9)
            }
        }

        public static bool ErgonSlotBuilt(int slot) => ErgonSlotAct(slot) >= 0;

        // SET ATTACK ACTION slot: [cooltime] restarts at the start (Bakal reading). false = not built (caller counts it)
        bool ErgonStartAttack(int slot)
        {
            int id = ErgonSlotAct(slot);

            if (id < 0)
            {
                return false;
            }

            var v = ErgonAiVar;
            v[ErgonRules.VCool + slot] = TickIndex + ErgonMsTicks(ErgonRules.Cool[slot]);
            v[ErgonRules.VStarts]++;
            v[ErgonRules.VSlotStarts + slot]++;
            BeginErgonAct(id, true);
            return true;
        }

        // QA / tests: start a built AI slot now
        public bool ForceErgonAttack(int slot)
        {
            if (!ErgonFighting || !ErgonSlotBuilt(slot))
            {
                return false;
            }

            ErgonAiVar[ErgonRules.VInit] = 1; // no proc.act start: the attack runs alone
            return ErgonStartAttack(slot);
        }

        // tests: one ergon_idle.lua action() draw from the sim RNG (slot or -1)
        public int ErgonThinkSample() => ErgonThink();

        // ---------------- proc.act ----------------
        bool ErgonProc(int bit) => (ErgonAiVar[ErgonRules.VProcOn] & bit) != 0;

        void ErgonProcSet(int bit, bool on)
        {
            if (on)
            {
                ErgonAiVar[ErgonRules.VProcOn] |= bit;
            }
            else
            {
                ErgonAiVar[ErgonRules.VProcOn] &= ~bit;
            }
        }

        public int ErgonMainState => ErgonAiVar[ErgonRules.VMainState];
        public int ErgonPillarState => ErgonAiVar[ErgonRules.VPillarState];
        public int ErgonPatternState => ErgonAiVar[ErgonRules.VPatternState];
        public int ErgonTotalCount => ErgonAiVar[ErgonRules.VTotalCount];
        public int ErgonCountdownMs => ErgonAiVar[ErgonRules.VCountdown];

        // randomRange(lo, hi) then randomRangeExcept for the rest = a uniform order of lo..hi
        void ErgonShuffle(int at, int lo, int hi)
        {
            var v = ErgonAiVar;
            int n = hi - lo + 1;

            for (int i = 0; i < n; i++)
            {
                int left = n - i, k = (int)(NextRandom() % (uint)left), pick = -1;

                for (int c = lo; c <= hi; c++)
                {
                    bool used = false;

                    for (int j = 0; j < i; j++)
                    {
                        used |= v[at + j] == c;
                    }

                    if (!used && k-- == 0)
                    {
                        pick = c;
                        break;
                    }
                }

                v[at + i] = pick;
            }
        }

        void ErgonProcStart()
        {
            var v = ErgonAiVar;
            ErgonShuffle(ErgonRules.VSel0, 13, 20); // RANDOM_SELECT_0..7
            ErgonShuffle(ErgonRules.VPil0, 8, 10); // RANDOM_PILLAR_0..2
            v[ErgonRules.VMainSel0] = 4;
            v[ErgonRules.VMainSel1] = 5;
            v[ErgonRules.VProcOn] = ErgonRules.T26; // T26 starts enabled (wipe watch)
            v[ErgonRules.VWipeSince] = -1;
            // B0: followobject 109119090 x4 (not built), SET CUSTOM ACTION 0 = Incoming_Extreme, T2 ON
            BeginErgonAct(ErgonRules.ActIncoming, false);
            ErgonMainTimerStart();
        }

        void ErgonMainTimerStart() // T2: INIT_MAIN_TIMER -> T3 ON
        {
            ErgonAiVar[ErgonRules.VMainTimer] = TickIndex;
            ErgonAiVar[ErgonRules.VMainState] = 1;
            ErgonProcSet(ErgonRules.T4, false);
            ErgonProcSet(ErgonRules.T3, true);
        }

        void ErgonPillarTimerStart() // T5: INIT_PILLAR_TIMER -> T6 ON
        {
            ErgonAiVar[ErgonRules.VCoreTimer] = TickIndex;
            ErgonAiVar[ErgonRules.VPillarState] = 1;
            ErgonProcSet(ErgonRules.T7, false);
            ErgonProcSet(ErgonRules.T6, true);
        }

        void ErgonPatternTimerStart() // T8: INIT_PATTERN_TIMER -> T9 -> WAITING_PATTERN_TIMER (2) -> T10 ON
        {
            ErgonAiVar[ErgonRules.VPatternTimer] = TickIndex;
            ErgonAiVar[ErgonRules.VPatternState] = 2;
            ErgonProcSet(ErgonRules.T10, true);
        }

        void ErgonNormalWaitOn() // T9 ON (Incoming f34): WAITING_PATTERN_TIMER -> T10 ON
        {
            ErgonAiVar[ErgonRules.VPatternState] = 2;
            ErgonProcSet(ErgonRules.T10, true);
        }

        // T25 EXTEND_PILLAR_TIMER -> B29: T5 OFF, T6 ON, T7 OFF, T8 OFF, T9 ON (-> state 2, T10 ON), T10 OFF, T25 OFF
        void ErgonExtendPillarTimer()
        {
            var v = ErgonAiVar;
            v[ErgonRules.VCoreTimer] = TickIndex - ErgonMsTicks(ErgonRules.ExtendPillarMs);
            v[ErgonRules.VPatternTimer] = TickIndex - ErgonMsTicks(ErgonRules.ExtendPatternMs);
            v[ErgonRules.VPillarState] = 1;
            v[ErgonRules.VPatternState] = 1;
            ErgonProcSet(ErgonRules.T7, false);
            ErgonProcSet(ErgonRules.T6, true);
            ErgonProcSet(ErgonRules.T10, false);
            ErgonNormalWaitOn(); // T9 ON (its own pass: WAITING_PATTERN_TIMER, T10 ON)
        }

        // Rest f23 / Rest_Short f9 (and Neutralize f0): pattern_state == 3 -> PROC T8 ON
        void ErgonRestPatternHook()
        {
            if (ErgonAiVar[ErgonRules.VPatternState] == 3)
            {
                ErgonPatternTimerStart();
            }
        }

        bool ErgonProcBossFree => ErgonAiVar[ErgonRules.VAct] < 0 && !ErgonInRecovery; // IS TARGET STATE 0 (stand / walk), [IS NEUTRALIZE RECOVERY STATE] FALSE

        void UpdateErgonProc()
        {
            var v = ErgonAiVar;
            int now = TickIndex, alive = ErgonAliveCount();

            // T3: main_pattern_timer + 65000 <= dungeonTime()
            if (ErgonProc(ErgonRules.T3) && v[ErgonRules.VMainTimer] + ErgonMsTicks(ErgonQaMainMs()) <= now) // QA switch only (ErgonMains.cs); 65000 otherwise
            {
                v[ErgonRules.VMainState] = 2;
                ErgonProcSet(ErgonRules.T3, false);
                ErgonProcSet(ErgonRules.T4, true);
            }

            // T4: main pick; stage 3: [CHECKUP] no emblempillar 109119044 exists (ErgonPillarCount)
            if (ErgonProc(ErgonRules.T4) && ErgonProcBossFree && alive > 0 && ErgonPillarCount(-1) == 0)
            {
                if (v[ErgonRules.VMainSel0] != -1)
                {
                    v[ErgonRules.VMainState] = 3;
                    v[ErgonRules.VMainSel0] = -1;
                    ErgonProcSet(ErgonRules.T4, false);
                    int pick = ErgonQaMainPick(ErHalf() ? 13 : 19); // B4 randomSelect(13, 19)

                    if (!ErgonStartAttack(pick))
                    {
                        ErgonProcUnbuilt(pick, 2);
                    }
                }
                else if (v[ErgonRules.VMainSel1] != -1)
                {
                    v[ErgonRules.VMainState] = 3;
                    v[ErgonRules.VMainSel1] = -1;
                    ErgonProcSet(ErgonRules.T4, false);

                    if (!ErgonStartAttack(20)) // B5 MP4
                    {
                        ErgonProcUnbuilt(20, 2);
                    }
                }
                else
                {
                    v[ErgonRules.VMainSel0] = 4;
                    v[ErgonRules.VMainSel1] = 5; // refill; nothing runs this pass
                }
            }

            // T6: core_pattern_timer + 30000 <= dungeonTime()
            if (ErgonProc(ErgonRules.T6) && v[ErgonRules.VCoreTimer] + ErgonMsTicks(ErgonQaPillarMs()) <= now) // QA switch only; 30000 otherwise
            {
                v[ErgonRules.VPillarState] = 2;
                ErgonProcSet(ErgonRules.T6, false);
                ErgonProcSet(ErgonRules.T7, true);
            }

            // T7: pillar pick
            if (ErgonProc(ErgonRules.T7) && v[ErgonRules.VMainState] < 2 && ErgonProcBossFree && alive > 0)
            {
                int at = -1;

                for (int i = 0; i < 3 && at < 0; i++)
                {
                    if (v[ErgonRules.VPil0 + i] != -1)
                    {
                        at = i;
                    }
                }

                if (at < 0)
                {
                    ErgonShuffle(ErgonRules.VPil0, 8, 10);
                }
                else
                {
                    int b = ErgonQaPillarPick(v[ErgonRules.VPil0 + at]);
                    v[ErgonRules.VPillarState] = 3;
                    v[ErgonRules.VPil0 + at] = -1;
                    ErgonProcSet(ErgonRules.T7, false);
                    int slot = ErgonRules.PillarPool[b - 8]; // B8 / B9 / B10 -> 11 / 12 / 17 (stage 3)

                    if (!ErgonStartAttack(slot))
                    {
                        ErgonProcUnbuilt(slot, 0);
                    }
                }
            }

            // T10: normal pick
            if (ErgonProc(ErgonRules.T10) && v[ErgonRules.VPatternTimer] + ErgonMsTicks(ErgonRules.PatternMs) <= now
                && v[ErgonRules.VMainState] < 2 && v[ErgonRules.VPillarState] < 2 && ErgonProcBossFree && alive > 0)
            {
                int at = -1;

                for (int i = 0; i < 8 && at < 0; i++)
                {
                    if (v[ErgonRules.VSel0 + i] != -1)
                    {
                        at = i;
                    }
                }

                if (at < 0)
                {
                    ErgonShuffle(ErgonRules.VSel0, 13, 20);
                }
                else
                {
                    int b = v[ErgonRules.VSel0 + at], slot = ErgonRules.NormalPool[b - 13];
                    v[ErgonRules.VPatternState] = 3;
                    v[ErgonRules.VSel0 + at] = -1;
                    ErgonProcSet(ErgonRules.T10, false);

                    if (!ErgonStartAttack(slot))
                    {
                        ErgonProcUnbuilt(slot, 1);
                    }
                }
            }

            // T26 / T27 wipe watch: partyAliveMemberCount() == 0 (reviving players: none in the sim) for CHECK TIME EX 4500
            if (ErgonProc(ErgonRules.T26))
            {
                if (alive > 0)
                {
                    v[ErgonRules.VWipeSince] = -1;
                }
                else if (v[ErgonRules.VWipeSince] < 0)
                {
                    v[ErgonRules.VWipeSince] = now;
                }
                else if (now - v[ErgonRules.VWipeSince] >= ErgonMsTicks(ErgonRules.WipeMs))
                {
                    ErgonProcSet(ErgonRules.T26, false); // B30
                    ErgonProcSet(ErgonRules.T27, true);
                }
            }

            if (ErgonProc(ErgonRules.T27))
            {
                if (alive > 0)
                {
                    ErgonProcSet(ErgonRules.T27, false); // B32: T26 ON again
                    ErgonProcSet(ErgonRules.T26, true);
                    v[ErgonRules.VWipeSince] = -1;
                }
                else if (ErgonProcBossFree)
                {
                    ErgonProcSet(ErgonRules.T27, false);

                    if (v[ErgonRules.VEscapeUsed] == 0)
                    {
                        v[ErgonRules.VEscapeUsed] = 1; // B31 does not turn T26 on again: once per fight (sec-E 2-4)
                        BeginErgonAct(ErgonRules.ActEscape, false); // B31 SET CUSTOM ACTION 43 (stage 3, ErgonMains.cs)
                    }
                }
            }

            UpdateErgonMainJudge(); // stage 3: T11-T18 / T21-T24 (RaidSimulation.ErgonMains.cs)
        }

        // PROJECT RULE (header): an unbuilt Proc pick is counted and its timer continues as the original action's end would restart it.
        //  pool 0 = pillar, 1 = normal, 2 = main
        void ErgonProcUnbuilt(int slot, int pool)
        {
            var v = ErgonAiVar;
            Emit("ErgonProcSkip", Boss.Position, slot, -1);

            if (pool == 0)
            {
                v[ErgonRules.VSkipPillar]++;
                ErgonPillarTimerStart(); // Crush_BigRock_x_2: PROC T5 ON
            }
            else if (pool == 1)
            {
                v[ErgonRules.VSkipNormal]++;
                ErgonPatternTimerStart(); // Rest f23 / Rest_Short f9 with pattern_state 3: PROC T8 ON

                if (slot == 14)
                {
                    ErgonExtendPillarTimer(); // MainPattern_2_5: PROC T25 ON
                }
            }
            else
            {
                v[ErgonRules.VSkipMain]++;
                ErgonMainTimerStart(); // the main patterns' end actions: PROC T2 ON + T25 ON
                ErgonExtendPillarTimer();
            }
        }

        // Incoming_Extreme ON SET: partyMemberCount() > 1 -> SET_PARTY_BALANCE 6 / 60000, else SET_SOLO_BALANCE 4 / 50000
        void ErgonIncomingBalance()
        {
            bool party = ErgonPartyMode;
            ErgonAiVar[ErgonRules.VTotalCount] = party ? 6 : 4;
            ErgonAiVar[ErgonRules.VCountdown] = party ? 60000 : 50000;
        }
    }
}
