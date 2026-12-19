#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-12 은자 에르곤 극 2페이즈 STAGE 1 (user: "2페이즈 시작해"; Research/ergon-extreme-20261211/P2-SPEC.md, p2/sec-A2 .. sec-D2,
    //  notes p2/P2-STAGE1.md). This file: the 1 -> 2 handover, the phase-2 room / HP, ergon_phase_2 Proc.act's clock (T2 / T3 / T8 / T10 /
    //  T11 / T24), the flow actions E156 / E121 / E30 / E31, the two AIs (ai/Action1.lua moon, ai/Action2.lua sun) and the walk.
    //  The attacks: RaidSimulation.ErgonP2Acts.cs, their passive objects: RaidSimulation.ErgonP2Objects.cs.
    //
    // Handover (P2-SPEC §5-1): phase-1 HP 0 -> CheckEnd -> ErgonBeginPhaseShift: phase-1 Last_PhaseShift.act (8859 ms, changebody1pto2p_01.ani)
    //  -- f4 (990) TELEPORT MAP 963 254, f36 (5240) [PHASE SHIFT MAP] 1 (100012655, drawn by the client), f41 (8779) DIRECT MOVE NEXT PHASE ->
    //  PlaceErgonPhase2: dungeon 100004080 start map 100011751, monster 109016919 at its [monster] 839 260, the party in [dungeon start area]
    //  549 251 200 150, boss HP = the phase-2 share (RaidBalance.ErgonBossHp phase 2 = 37800 / 27800 of phase 1). Then Proc T2 (first boss
    //  update): TELEPORT MAP 963 254, INIT_DATA, main_pattern_value_0/1 = rr(0, 1), SET CUSTOM ACTION 156 (E156 wait, boss hidden and without a
    //  damage box) -> E121 incoming (10310 ms, SET BGM M_ERGON_HERMIT_2PHASE) -> the moon phase; the fight clock o:flow_time starts at E121 f57.
    // PROJECT RULES (flagged in P2-STAGE1.md):
    //  - USER DECISION 2026-12-12 ("원본대로면 잠구지않아도좋아"; was the Nabel-style freeze): the players act freely during the shift's 8779 ms
    //    CINEMATIC-SPEC §0 / §2). Only the boss timeline runs in StepErgonPhaseShift; the rest of the tick (players, CheckEnd without its
    //    boss-HP branch) goes on. The D2D loading between the dungeons is not modelled (0 s); the f41 move tick itself is skipped once;
    //  - [direct move keep state] all 0 is read as "a new dungeon": living players get full HP / MP; dead players are NOT revived (the sim has
    //    no generic revive; [player revive when phase change tag max count] 1 not built); buffs / cooldowns are kept (not built);
    //  - D2D arrival: E156 waits 3600 ms (109123396 turns the D2D effect off at 500 ms, the next 100 ms T3 tick turns T4 on, CHECK TIME EX 3000;
    //    the exact tick alignment is 미확인, sec-D2 §1-5);
    //  - think term 600 ms (the .mob carries 125 and 600; which one the parser keeps is 미확인), [init cooltime] from the first think and
    //    [cooltime] from the attack start (the phase-1 reading); a lua pick on cooldown falls through to the next `if` (the lua as written);
    //  - walk = the phase-1 project walk (BakalAiRules.WalkSpeed) toward target x -+ [keep range distance with target] 100;
    //  - T8 starts a personal no-hit challenge before T10 can start the main pattern.
    //    Energy punishment cancels the challenge. Giant and phase changes retain their own timers.
    // State: int[] ErgonP2Var (ErgonP2Rules.VLen, snapshot v122, Clone deep copy, DawnRaidTransport copy). The action clock / facing / move /
    //  per-act vars stay in ErgonAiVar (reset at the handover); P2 action ids are >= 1000 (ErgonP2Rules.Acts, found by ErgonRules.Get).
    public static partial class ErgonP2Rules
    {
        public const int MonsterId = 109016919, DungeonId = 100004080, MapId = 100011751, LightMapId = 100012217, ShiftMapId = 100012655,
            NextDungeonId = 100003877, FaceIndex = 2416; // ergon_phase_2.mob [face image] Monster/MonsterFace.img 2416
        public const int ThinkTicks = 36; // [think term] 600 (PROJECT RULE, header)
        public const int KeepRangePx = 100, KeepRangeSlackPx = 10; // [keep range distance with target] 100 0 0 0 (slack = phase 1's PROJECT RULE)
        public const int MapCenterX = 784, MapCenterY = 300; // .mob c:map_center_x / y (mapCenterX() / Y() engine values 미확인)
        public const int ProcX = 963, ProcY = 254; // Proc T2 B2 TELEPORT MAP c:map_x_7, c:map_y_3
        public const int D2DWaitMs = 3600; // E156 -> E121 after the D2D arrival (PROJECT RULE, header)
        public const int MiddleMs = 10000, MainMs = 40000, GiantMs = 70000, GiantWaitMs = 11000; // Proc T8 / T10 / T11 conditions
        public const float TakenRate = 1.605f; // Neutralize.act APPENDAGE 15000 DAMAGE REDUCE PERCENT RATE -60.5 (read as taken +60.5 %, 미확인)
        public const int NeutralizeMs = 15000; // Neutralize.act TARGET CASTING 15000 (the 400 ms loop's end is 미확인: PROJECT RULE)

        // action ids: 1000 + common, 1100 + [attack action definition] slot, 1200 + [etc action definition] index
        public const int ActStay = 1000, ActMove = 1001, ActNeutralize = 1002, ActLast = 1003, ActShift = 1004 /* phase-1 Last_PhaseShift */,
            ActA9 = 1109, ActA10 = 1110, ActA11 = 1111, ActA12 = 1112, ActA13 = 1113,
            ActE30 = 1230, ActE31 = 1231, ActE121 = 1321, ActE156 = 1356,
            // 2026-12-12 stage 2: the sun AI (Action2.lua) attacks and their etc chains (RaidSimulation.ErgonP2Sun.cs)
            ActA16 = 1116, ActA17 = 1117, ActA18 = 1118, ActA19 = 1119, ActA20 = 1120, ActA21 = 1121,
            ActE75 = 1275, ActE76 = 1276, ActE77 = 1277, ActE78 = 1278, ActE79 = 1279, ActE80 = 1280, ActE81 = 1281, ActE82 = 1282, ActE92 = 1292;
        // stage 1: the moon AI (Action1.lua); 13 = A10's chain. stage 2 (2026-12-12): the sun AI picks 17..21; 16 = A18's chain
        public static readonly int[] BuiltSlots = { 9, 10, 11, 12, 17, 18, 19, 20, 21 };
        public const int Slots = 36;

        // [attack action definition] 0..35 [init cooltime] / [cooltime] ms (ergon_phase_2.mob, P2-SPEC §2)
        public static readonly int[] InitCool =
        {
            60000, 10000, 10000, 10000, 12000, 12000, 12000, 12000, 7000, 1000, 1000, 1000, 1000, 10000, 10000, 10000, 1000, 1000, 1000, 1000,
            20000, 20000, 20000, 3000, 3000, 3000, 60000, 60000, 20000, 20000, 0, 0, 0, 0, 0, 0
        };
        public static readonly int[] Cool =
        {
            110000, 3000, 3000, 3000, 20000, 20000, 20000, 20000, 20000, 7000, 7000, 7000, 7000, 10000, 10000, 10000, 7000, 7000, 7000, 7000,
            3000, 3000, 3000, 15000, 15000, 30000, 110000, 20000, 3000, 3000, 0, 0, 0, 0, 0, 0
        };

        // BASE ANI [DELAY]s (p2/dump/boss-acts-all-anis.txt; the phase-1 Last_PhaseShift from dump/boss-acts-all-anis.txt). Hold = [UNINTERRUPTIBLE].
        public static readonly ErgonRules.Act[] Acts =
        {
            ErgonRules.NewAct(ActStay, "ergon2_stay", "은자 에르곤", "80x8", true), // common/stay.ani 640
            ErgonRules.NewAct(ActMove, "ergon2_move", "은자 에르곤", "100x8", true), // common/move.ani 800
            ErgonRules.NewAct(ActNeutralize, "ergon2_neutralize", "은자 에르곤 · 무력화", "200x2", true), // common/neutralize.ani 400 loop
            ErgonRules.NewAct(ActLast, "ergon2_last", "은자 에르곤", "160x6 140x6 160 140x2 1000 1500 5600 250", hold: true), // common/last 10590
            ErgonRules.NewAct(ActShift, "ergon_last_phaseshift", "은자 에르곤 · 변신",
                "144 96 500 250x4 120x14 80x2 120x11 240 100 680 700 59 80 2020 80", hold: true), // phase 1 phaseshift/changebody1pto2p_01.ani 8859
            ErgonRules.NewAct(ActE156, "ergon2_etc_156", "은자 에르곤", "80x8", true, true), // etc/etc_156.ani 640 loop
            ErgonRules.NewAct(ActE121, "ergon2_etc_121", "은자 에르곤 · 등장", "3550 140x15 90x2 100x16 120x24", hold: true), // 10310
            ErgonRules.NewAct(ActE30, "ergon2_etc_30", "은자 에르곤 · 달", "80x32", hold: true), // etc/etc_30.ani 2560
            ErgonRules.NewAct(ActE31, "ergon2_etc_30", "은자 에르곤 · 해", "80x32", hold: true), // Etc_31.act draws etc/etc_30.ani too
            ErgonRules.NewAct(ActA9, "ergon2_attack_9", "은자 에르곤 · 달 꼬리 휘두르기", "100 60x4 120x7 100 60x4 80 100x4 60x4 120x4 60x5 100x3", hold: true), // 3320
            ErgonRules.NewAct(ActA10, "ergon2_attack_10", "은자 에르곤 · 달 도장",
                "100x3 80x12 120x2 620 80 40 120 100x2 120 620 120x2 100 80x6 100x13 50x2 100x12 60 80x2 60 80x2 100 60 80x2 60 80x2", hold: true), // 7700
            ErgonRules.NewAct(ActA11, "ergon2_attack_11", "은자 에르곤 · 달 할퀴기",
                "100x10 120 240 120x2 250 60x2 80 100 120x2 100 60x5 120x2 160 80 580 60x2 100x2 120 100", hold: true), // 4390
            ErgonRules.NewAct(ActA12, "ergon2_attack_12", "은자 에르곤 · 달 발차기", "1400 80x3 60x2 80x2 120x16", hold: true), // 3840
            ErgonRules.NewAct(ActA13, "ergon2_attack_13", "은자 에르곤 · 달 브레스", "100x12 50x2 100x3 600 50", hold: true), // breathmoonbody_body.ani 2250
            // 2026-12-12 stage 2 -- the sun AI (p2/sec-A2-ai-normals.md §3; delays p2/dump/boss-acts-all-anis.txt)
            ErgonRules.NewAct(ActA16, "ergon2_attack_16", "은자 에르곤 · 해 꼬리", "120x8", true, true), // attack/attack_16.ani 960 LOOP (leaves at 1500)
            ErgonRules.NewAct(ActA17, "ergon2_attack_23", "은자 에르곤 · 해 도약", "100x15", hold: true), // Attack_17.act BASE attack/attack_23.ani 1500
            ErgonRules.NewAct(ActA18, "ergon2_attack_18", "은자 에르곤 · 해 덮치기", "320 100x8", hold: true), // 1120
            ErgonRules.NewAct(ActA19, "ergon2_attack_19", "은자 에르곤 · 해 착지", "320 60 80x2 60 80x2 60 80x2 60 80x2 100x8 140x8", hold: true), // 3120
            ErgonRules.NewAct(ActA20, "ergon2_attack_20", "은자 에르곤 · 해 도장",
                "60 80x2 60 80x2 100x3 120 600 60 300 120 100x3 120 2000 60 300 120 100x2", hold: true), // 5040
            ErgonRules.NewAct(ActA21, "ergon2_attack_21", "은자 에르곤 · 해 할퀴기",
                "60 80x2 60 80x2 100x3 120 1200 60 120x7 60 120 80x9 120x2 810x2 80x3 60x2 80x2 120x9", hold: true), // 7320 (leaves at 4910)
            ErgonRules.NewAct(ActE75, "ergon2_etc_75", "은자 에르곤 · 해 꼬리", "100 120x2 100 60x5 100x4", hold: true), // 1140
            ErgonRules.NewAct(ActE76, "ergon2_etc_76", "은자 에르곤 · 해 꼬리", "120x2 100 60x5 100x4", hold: true), // 1040
            ErgonRules.NewAct(ActE77, "ergon2_etc_77", "은자 에르곤 · 해 꼬리", "120x2 100 60x5 100x4", hold: true), // 1040
            ErgonRules.NewAct(ActE78, "ergon2_etc_78", "은자 에르곤 · 해 꼬리", "120x10 100 60x5 100x4", hold: true), // 2000
            ErgonRules.NewAct(ActE79, "ergon2_etc_79", "은자 에르곤 · 해 꼬리 연타", "120x12 100 120x2 100 60x3 120x5 100", hold: true), // 2760
            ErgonRules.NewAct(ActE80, "ergon2_etc_80", "은자 에르곤 · 해 꼬리 연타", "100 120x2 100 60x4 120x4 100", hold: true), // 1260
            ErgonRules.NewAct(ActE81, "ergon2_etc_81", "은자 에르곤 · 해 꼬리 연타", "100 120x2 100 60x4 120x4 100", hold: true), // 1260
            ErgonRules.NewAct(ActE82, "ergon2_etc_82", "은자 에르곤 · 해 꼬리 연타", "100x12 60x5 100x4", hold: true), // 1900
            ErgonRules.NewAct(ActE92, "ergon2_sunsomersaultkickbody_body", "은자 에르곤 · 해 공중제비", "80x3 60x2 80x2 1000", hold: true), // 1520
        };

        // ---- ErgonP2Var slots ----
        public const int PPhase = 0, // 0 phase 1, 1 Last_PhaseShift running, 2 phase 2, 3 Last, 4 phase 3
            PShiftTick = 1, PArrive = 2,
            PCur = 3, // c:current_phase 0 moon, 1 sun, 2 giant, 3 cinematic
            PPhaseTimer = 4, // o:phase_timer (tick; 0 = unset)
            PProcOn = 5, // Proc trigger bits (B8 / B10 / B11)
            PMainDuring = 6, PMiddle = 7, PMain = 8, PMainVal0 = 9, PMainVal1 = 10, PMoonMid = 11, PSunMid = 12,
            PGiantStart = 13, // c:giant_wait_start_timer (tick; 0 = never set by a main success)
            PEnergyMoon = 14, PEnergySun = 15, // c:current_moon_energy / current_sun_energy (stage 1: the hit check is not built, always 0)
            PSkipMiddle = 16, PSkipMain = 17, PSkipGiant = 18, PSkipNormal = 19,
            PIncoming = 20, PFlips = 21, PThinkInit = 22, PDefeated = 23, PLight = 24, PLastSkip = 25,
            PCool = 28 /* ..63: ready tick per slot 0..35 */,
            VLen = 192; // 2026-12-12 p3 B3: 128 -> 192 (phase-3 EX core / sphere / EX scratch 100-191, RaidSimulation.ErgonP3Ex.cs, snapshot v126); 2026-12-12 stage 3: 64 -> 128 (slots 64.. in RaidSimulation.ErgonP2Mains.cs, snapshot v123)
        // PROJECT RULE: these slots are phase-local. Placement and retry clear the array
        // before the phase-3 EX scratch area reuses it. Keep the snapshot layout unchanged.
        public const int PMidStarted = 128, PMidEligible = 129, PMidRound = 130, PMidCheck = 131,
            PBuffUntil = 132, PBuffPercent = 140, PMidSlot = 148; // eight seats per range in phases 1 and 2
        public const int MoonGazeMs = 2200, SunGazeMs = 2800;
        public const int B8 = 1 << 8, B10 = 1 << 10, B11 = 1 << 11;
    }

    public static partial class ErgonRules
    {
        public static Act NewAct(int id, string clip, string name, string delays, bool loop = false, bool hold = false) => A(id, clip, name, delays, loop, hold);
    }

    public partial class RaidSimulation
    {
        public int[] ErgonP2Var = NewErgonP2Var();

        public static int[] NewErgonP2Var() => new int[ErgonP2Rules.VLen];

        // ---------------- client / test hooks ----------------
        public int ErgonPhaseNow => ErgonPhase3 ? 3 : ErgonP2Var[ErgonP2Rules.PPhase] >= 2 ? 2 : 1;
        public bool ErgonShifting => ErgonToFinal || (IsErgon && ErgonP2Var[ErgonP2Rules.PPhase] == 1);
        public bool ErgonPhase2 => IsErgon && ErgonP2Var[ErgonP2Rules.PPhase] == 2;
        public int ErgonP2Cur => ErgonP2Var[ErgonP2Rules.PCur];
        public bool ErgonP2Light => ErgonP2Var[ErgonP2Rules.PLight] != 0; // [PHASE SHIFT MAP] -> 100012217 (sun)
        public int ErgonFaceNow => ErgonPhase3 ? 2417 : ErgonPhaseNow >= 2 ? ErgonP2Rules.FaceIndex : ErgonFaceIndex;
        public int ErgonP2Count(int slot) => ErgonP2Var[slot];

        // ms since o:phase_timer (o:flow_time); -1 before the first phase timer
        public int ErgonFlowMs => ErgonP2Var[ErgonP2Rules.PPhaseTimer] > 0 ? (int)((TickIndex - ErgonP2Var[ErgonP2Rules.PPhaseTimer]) * 1000L / 60) : -1;

        // the shift's map change: [PHASE SHIFT MAP] 1 at Last_PhaseShift f36 (5240 ms) -> 100012655
        public bool ErgonShiftMapShown => ErgonShifting && ErgonAiVar[ErgonRules.VAct] == ErgonP2Rules.ActShift
            && ErgonActMs >= ErgonRules.Get(ErgonP2Rules.ActShift).Start[36];

        // the phase-2 boss has no damage box in E156 (etc_156.ani) and none exists during the shift (Hp 0)
        bool ErgonNoHurtBox => IsErgon && (ErgonShifting || ErgonFinalNoBody /* 2026-12-12 p3: DAMAGE BOX from E21 f3 */ || (ErgonGiant && ErgonGiantMs < 5370)
            || ErgonP2Var[ErgonP2Rules.PPhase] >= 2 && ErgonAiVar[ErgonRules.VAct] == ErgonP2Rules.ActE156);

        // the walk room of the current map (map px geometry is the same 1568 x 600 sheet on all three maps)
        public static readonly DragonGeo ErgonGeo2 = new DragonGeo
        {
            MapW = 1568f, CentreX = 784f, CentreY = 365f,
            MinX = DungeonRooms.ErgonPhase2.MinX, MaxX = DungeonRooms.ErgonPhase2.MaxX,
            MinY = DungeonRooms.ErgonPhase2.MinY, MaxY = DungeonRooms.ErgonPhase2.MaxY,
            StartX = DungeonRooms.ErgonPhase2.PointX("start"), StartY = DungeonRooms.ErgonPhase2.PointY("start"),
            SpawnX = DungeonRooms.ErgonPhase2.PointX("boss"), SpawnY = DungeonRooms.ErgonPhase2.PointY("boss"),
            Room = DungeonRooms.ErgonPhase2
        };

        public static readonly DragonGeo ErgonGeo2Light = new DragonGeo
        {
            MapW = 1568f, CentreX = 784f, CentreY = 365f,
            MinX = DungeonRooms.ErgonPhase2Light.MinX, MaxX = DungeonRooms.ErgonPhase2Light.MaxX,
            MinY = DungeonRooms.ErgonPhase2Light.MinY, MaxY = DungeonRooms.ErgonPhase2Light.MaxY,
            StartX = DungeonRooms.ErgonPhase2Light.PointX("start"), StartY = DungeonRooms.ErgonPhase2Light.PointY("start"),
            Room = DungeonRooms.ErgonPhase2Light
        };

        public DragonGeo ErgonRoomGeo => ErgonPhase3 ? ErgonGeo3 : ErgonP2Var[ErgonP2Rules.PPhase] < 2 ? ErgonGeo : ErgonP2Var[ErgonP2Rules.PLight] != 0 ? ErgonGeo2Light : ErgonGeo2;

        // ---------------- 1 -> 2 handover ----------------
        // CheckEnd, phase-1 HP 0: Last_PhaseShift starts (idempotent; false in phase 2 or when already running)
        bool ErgonBeginPhaseShift()
        {
            var q = ErgonP2Var;

            if (!IsErgon || q[ErgonP2Rules.PPhase] != 0 || Boss.Hp > 0)
            {
                return false;
            }

            ErgonPhaseOneDefeated(); // VPhaseShift = 1, TARGET CASTING CANCEL, "ErgonPhaseShiftPending" 100004080 (RaidSimulation.ErgonMains.cs)
            q[ErgonP2Rules.PPhase] = 1;
            q[ErgonP2Rules.PShiftTick] = TickIndex;
            Zones.Clear();
            _hitTargets.Clear();
            ClearErgonObjects(); // Last_PhaseShift ON SET: the pillars / 109016955 / 63 passive kinds are destroyed
            Boss.Stagger = 0f;
            BeginErgonAct(ErgonP2Rules.ActShift, false); // no player freeze (user decision 2026-12-12, header)
            Emit("ErgonPhaseShift", Boss.Position, 2, -1);
            return true;
        }

        // Step (after StepNabelBossPhase): the shift's boss timeline; true (tick skipped) only on the f41 move tick
        bool StepErgonPhaseShift()
        {
            if (ErgonToFinal) return StepErgonFinalShift();
            if (!IsErgon || ErgonP2Var[ErgonP2Rules.PPhase] != 1)
            {
                return false;
            }

            var d = ErgonRules.Get(ErgonP2Rules.ActShift);
            double e = ErgonActMs, pe = ErgonPreviousActMs;

            if (ErFrame(d, 4, e, pe))
            {
                Boss.Position = ErgonAt(ErgonP2Rules.ProcX, ErgonP2Rules.ProcY); // f4 TELEPORT MAP c:map_x_7 963, c:map_y_3 254
            }

            if (ErFrame(d, 36, e, pe))
            {
                Emit("ErgonPhaseShiftMap", Boss.Position, ErgonP2Rules.ShiftMapId, -1); // f36 [PHASE SHIFT MAP] 1 -> 100012655
            }

            if (e >= d.Start[41])
            {
                Elapsed += FixedStep;
                PlaceErgonPhase2(); // f41 TILT GROUND D2D + [FOREST OF AWAKENING HARD DIRECT MOVE NEXT PHASE]
                return true;
            }

            return false; // the players' step runs (no lock, user decision 2026-12-12)
        }

        void PlaceErgonPhase2()
        {
            var q = ErgonP2Var;
            Array.Clear(q, 0, q.Length);
            q[ErgonP2Rules.PPhase] = 2;
            q[ErgonP2Rules.PArrive] = TickIndex;
            ErgonAiVar = NewErgonAiVar();
            ClearErgonObjects();
            Zones.Clear();
            _hitTargets.Clear();
            Boss.MaxHp = Boss.Hp = ErgonBossHp(); // RaidBalance.ErgonBossHp(phase 2) = the 37800 share
            Boss.Stagger = 0f;
            Boss.Position = ErgonAt(ErgonGeo2.SpawnX, ErgonGeo2.SpawnY); // [monster] 109016919 839 260 (Proc T2 moves it at once)
            Boss.PatternName = ErgonName;

            foreach (var p in Players)
            {
                p.Position = ErgonAt(ErgonGeo2.StartX + 10f * p.Id, ErgonGeo2.StartY);
                p.Facing = 1;

                if (p.Hp > 0f && !p.Departed)
                {
                    p.Hp = p.MaxHp; // [direct move keep state] HP / MP 0 (PROJECT RULE reading, header)
                    p.Mp = p.MaxMp;
                }
            }

            Emit("ErgonPhase2Start", Boss.Position, ErgonP2Rules.DungeonId, -1);
        }

        // CheckEnd, phase-2 HP 0: Last.act / E153 / E155 f14 DIRECT MOVE NEXT PHASE -> 100003877
        void ErgonPhaseTwoDefeated()
        {
            ErgonP2Var[ErgonP2Rules.PDefeated] = 1;
            ErgonCastCancel();
            Emit("ErgonPhaseShiftPending", Boss.Position, ErgonP2Rules.NextDungeonId, -1);
        }

        // PROJECT_DAWN_QA_START=4:2 (RaidSimulation.QaStart.cs): the phase-1 boss HP is 0 on the first tick, so the real Last_PhaseShift runs
        void ApplyErgonQaStart()
        {
            if (QaStartStage != ProjectDawn.Combat.RaidCatalog.Ergon || (QaStartPhase != 2 && QaStartPhase != 3) || TickIndex != 1 || !IsErgon || Mode != EncounterMode.Fighting
                || ErgonP2Var[ErgonP2Rules.PPhase] != 0)
            {
                return;
            }

            if (QaStartPhase == 3) PlaceErgonPhase2();
            Boss.Hp = 0;
            Emit("QaStartErgon", Boss.Position, QaStartPhase, -1);
        }

        // ---------------- phase-2 update (UpdateErgonAi when ErgonPhaseNow == 2) ----------------
        void UpdateErgonP2Ai()
        {
            if (!ErgonGiant) ErgonQaGiantStart(); // 2026-12-12 p2 giant: PROJECT_DAWN_QA_ERGON_GIANT (RaidSimulation.ErgonGiant.cs)
            if (ErgonGiant)
            {
                StepErgonGiant(); // 2026-12-12 p2 giant: E20 .. E21 timeline (RaidSimulation.ErgonGiant.cs)
                return;
            }
            var v = ErgonAiVar;

            if (v[ErgonRules.VInit] == 0 && !ErgonAiHold)
            {
                v[ErgonRules.VInit] = 1;
                ErgonP2ProcStart();
            }

            if (v[ErgonRules.VAct] >= 0)
            {
                StepErgonAct();
            }

            if (ErgonFlowMs >= 0) ErgonHeldBreak();

            if (!ErgonAiHold)
            {
                UpdateErgonP2Proc();
                if (ErgonGiant) return; // 2026-12-12 p2 giant: T11 started it this tick

                if (v[ErgonRules.VAct] < 0 && ErgonMiddleSlot == 0)
                {
                    ErgonP2IdleStep();
                }
            }

            UpdateErgonObjects();
        }

        // Proc T2 (LIMIT 1) + B2
        void ErgonP2ProcStart()
        {
            var q = ErgonP2Var;
            q[ErgonP2Rules.PCur] = 0; // INIT_DATA
            q[ErgonP2Rules.PEnergyMoon] = q[ErgonP2Rules.PEnergySun] = 0;
            q[ErgonP2Rules.PMainVal0] = ErRr(0, 1);
            q[ErgonP2Rules.PMainVal1] = ErRr(0, 1);
            q[ErgonP2Rules.PProcOn] = ErgonP2Rules.B8; // T8 starts enabled, T10 / T11 [ENABLE] OFF
            Boss.Position = ErgonAt(ErgonP2Rules.ProcX, ErgonP2Rules.ProcY);
            BeginErgonAct(ErgonP2Rules.ActE156, false);
        }

        // the moon / sun phase entry (E156 / E30 ON SET, E31 ON SET): phase timer, current phase, the middle pick (P2-SPEC §2)
        void ErgonP2PhaseEnter(int cur)
        {
            var q = ErgonP2Var;
            q[ErgonP2Rules.PPhaseTimer] = TickIndex;
            q[ErgonP2Rules.PCur] = cur;

            if (cur == 0)
            {
                q[ErgonP2Rules.PEnergyMoon] = 0;
                int[] pool = { 2, 3, 7 }; // randomRangeExcept(2, 8, 4, 6, 4, 5, 8)
                q[ErgonP2Rules.PMoonMid] = pool[ErLr(0, 3)];
            }
            else
            {
                q[ErgonP2Rules.PEnergySun] = 0;
                q[ErgonP2Rules.PSunMid] = ErRr(22, 24);
            }

            // QA only. Keep the normal RNG draw so subsequent choices remain reproducible.
            if (ErgonQaEnv("PROJECT_DAWN_QA_ERGON_GAZE") == "1")
                q[cur == 0 ? ErgonP2Rules.PMoonMid : ErgonP2Rules.PSunMid] = cur == 0 ? 7 : 22;
            Emit("ErgonP2Phase", Boss.Position, cur, -1);
        }

        void UpdateErgonP2Proc()
        {
            var q = ErgonP2Var;
            int on = q[ErgonP2Rules.PProcOn], cur = q[ErgonP2Rules.PCur], flow = ErgonFlowMs;
            bool idle = ErgonAiVar[ErgonRules.VAct] < 0, calm = idle && !ErgonInRecovery && (cur == 0 || cur == 1);

            if (flow < 0)
            {
                return;
            }

            UpdateErgonP2Mains();
            if (q[ErgonP2Rules.PPunishing] != 0)
            {
                if (q[ErgonP2Rules.PMidSlot] != 0) EndErgonMiddle(false);
                return;
            }

            if (q[ErgonP2Rules.PMidSlot] != 0)
            {
                StepErgonMiddle(idle);
                return;
            }

            if ((on & ErgonP2Rules.B8) != 0 && flow >= ErgonP2Rules.MiddleMs && q[ErgonP2Rules.PMainDuring] == 0 && calm)
            {
                q[ErgonP2Rules.PProcOn] &= ~ErgonP2Rules.B8;
                StartErgonMiddle(cur == 0 ? q[ErgonP2Rules.PMoonMid] : q[ErgonP2Rules.PSunMid]);
                return;
            }

            // T10 starts only after the middle challenge has ended.
            int qaPick = -1, mainMs = ErgonP2Rules.MainMs;

            if ((on & ErgonP2Rules.B10) != 0 && calm && flow >= ErgonP2Rules.MiddleMs)
            {
                qaPick = ErgonP2QaMain(cur, -1, out mainMs); // the env is read only while T10 waits
            }

            if ((on & ErgonP2Rules.B10) != 0 && flow >= mainMs && calm)
            {
                q[ErgonP2Rules.PProcOn] &= ~ErgonP2Rules.B10;
                q[ErgonP2Rules.PMain] = 1;
                int vs = cur == 0 ? ErgonP2Rules.PMainVal0 : ErgonP2Rules.PMainVal1;
                int slot = cur == 0 ? (q[vs] == 0 ? 0 : 1) : (q[vs] == 0 ? 26 : 28);

                if (qaPick >= 0)
                {
                    slot = qaPick; // PROJECT_DAWN_QA_ERGON_MAIN (default off)
                    q[vs] = slot == 0 || slot == 26 ? 0 : 1;
                }

                q[vs] ^= 1;

                if (!ErgonP2MainBegin(slot))
                {
                    ErgonP2Skip(ErgonP2Rules.PSkipMain, 2, slot);
                    q[ErgonP2Rules.PProcOn] |= ErgonP2Rules.B11;
                }

                return;
            }

            // T11: the giant (E20 ... E21, 89.58 s). then E21 (f0 PROC T8 ON, phase shift map, E30 / E31)
            int giantWait = q[ErgonP2Rules.PGiantStart] > 0 ? (int)((TickIndex - q[ErgonP2Rules.PGiantStart]) * 1000L / 60) : int.MaxValue;

            if ((on & ErgonP2Rules.B11) != 0 && flow >= ErgonP2Rules.GiantMs && q[ErgonP2Rules.PMainDuring] == 0 && giantWait > ErgonP2Rules.GiantWaitMs && calm)
            {
                ErgonStartGiant(cur); // 2026-12-12 p2 giant: Proc T11 B13 -> E20 (RaidSimulation.ErgonGiant.cs)
            }
        }

        // PROJECT RULE: personal rewards refresh instead of stacking. BossTakenRateHud
        // must stay the same for every observer, so apply this only to the damage owner.
        public int ErgonRewardTicks(int id) => IsErgon && !ErgonShifting && ErgonPhaseNow <= 2 && id >= 0 && id < 8
            ? Math.Max(0, ErgonP2Var[ErgonP2Rules.PBuffUntil + id] - TickIndex) : 0;

        public int ErgonRewardPercent(int id) => ErgonRewardTicks(id) > 0 ? ErgonP2Var[ErgonP2Rules.PBuffPercent + id] : 0;

        void GiveErgonReward(PlayerState player, int percent, int seconds)
        {
            int id = player.Id;
            if (id < 0 || id >= 8) return;
            ErgonP2Var[ErgonP2Rules.PBuffUntil + id] = TickIndex + seconds * 60;
            ErgonP2Var[ErgonP2Rules.PBuffPercent + id] = percent;
            Emit("ErgonReward", player.Position, percent, id);
        }

        public int ErgonMiddleSlot => ErgonPhase2 && !ErgonGiant ? ErgonP2Var[ErgonP2Rules.PMidSlot] : 0;
        public int ErgonGazeMs => ErgonMiddleSlot == 7 ? ErgonP2Rules.MoonGazeMs :
            ErgonMiddleSlot == 22 ? ErgonP2Rules.SunGazeMs : 0;
        public int ErgonGazeTicksLeft => ErgonGazeMs > 0 ? Math.Max(0, ErgonP2Var[ErgonP2Rules.PMidCheck] - TickIndex) : 0;

        public int ErgonMiddleRounds => ErgonMiddleSlot == 0 ? 0 : ErgonMiddleSlot == 7 ? 2 :
            ErgonMiddleSlot == 22 || ErgonMiddleSlot == 24 ? 3 : 1;

        public bool ErgonMiddleEligible(PlayerState p) => ErgonMiddleSlot != 0 && ErgonCanHit(p) &&
            (ErgonP2Var[ErgonP2Rules.PMidEligible] & (1 << p.Id)) != 0 &&
            ErgonP2Var[ErgonP2Rules.PHurt + (p.Id & 7)] < ErgonP2Var[ErgonP2Rules.PMidStarted];

        void StartErgonMiddle(int slot)
        {
            var q = ErgonP2Var;
            // E154 uses PMiddle as a completed/started flag even after interruption.
            q[ErgonP2Rules.PMiddle] = 1;
            q[ErgonP2Rules.PMidSlot] = slot;
            q[ErgonP2Rules.PMidStarted] = TickIndex;
            q[ErgonP2Rules.PMidEligible] = 0;
            foreach (var p in Players)
                if (ErgonCanHit(p)) q[ErgonP2Rules.PMidEligible] |= 1 << p.Id;
            q[ErgonP2Rules.PMidRound] = 0;
            Emit("ErgonMiddle", Boss.Position, slot, -1);
            BeginErgonMiddleRound(slot);
        }

        void BeginErgonMiddleRound(int slot)
        {
            // PROJECT RULE: use existing playable attacks for pressure while the middle
            // clips are unavailable. Their telegraphs and damage stay paired. The gaze
            // deadline is independent of the clip, measured on the server tick clock.
            int act = slot == 7 ? ErgonP2Rules.ActA9 : slot == 22 ? ErgonP2Rules.ActA20 :
                slot == 2 ? ErgonP2Rules.ActA12 : slot == 3 ? ErgonP2Rules.ActA11 :
                slot == 23 ? ErgonP2Rules.ActA21 : ErgonP2Rules.ActA19;
            ErgonP2Var[ErgonP2Rules.PMidRound]++;
            ErgonP2Var[ErgonP2Rules.PMidCheck] = ErgonGazeMs > 0 ? TickIndex + ErgonGazeMs * 60 / 1000 : 0;
            BeginErgonAct(act, true);
        }

        // The HUD uses the same horizontal tie break as the server.
        public bool ErgonGazeCorrect(PlayerState p)
        {
            bool facingBoss = Boss.Position.x >= p.Position.x ? p.Facing > 0 : p.Facing < 0;
            return ErgonGazeMs > 0 && facingBoss == (ErgonMiddleSlot == 7);
        }

        void StepErgonMiddle(bool idle)
        {
            var q = ErgonP2Var;
            int slot = q[ErgonP2Rules.PMidSlot], at = q[ErgonP2Rules.PMidCheck];
            if (at > 0 && TickIndex >= at)
            {
                q[ErgonP2Rules.PMidCheck] = 0;
                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || PlayerInvulnerable(p)) continue;
                    if (ErgonGazeCorrect(p)) continue;
                    q[ErgonP2Rules.PMidEligible] &= ~(1 << p.Id);
                    DragonHit(p, 200, "ErgonGaze", slot);
                }
            }
            if (!idle || q[ErgonP2Rules.PMidCheck] > 0) return;
            if (q[ErgonP2Rules.PMidRound] < ErgonMiddleRounds) BeginErgonMiddleRound(slot);
            else EndErgonMiddle(true);
        }

        void EndErgonMiddle(bool complete)
        {
            var q = ErgonP2Var;
            if (complete)
            {
                int bonus = ErgonPartyCount() > 1 ? 25 : 15;
                foreach (var p in Players)
                {
                    if (!ErgonMiddleEligible(p)) continue;
                    GiveErgonReward(p, bonus, 30);
                    ErgonP2EnergyAdd(-25);
                }
            }
            q[ErgonP2Rules.PMidSlot] = q[ErgonP2Rules.PMidCheck] = q[ErgonP2Rules.PMidEligible] = 0;
            q[ErgonP2Rules.PProcOn] |= ErgonP2Rules.B10;
        }

        void ErgonP2Skip(int counter, int what, int pick)
        {
            ErgonP2Var[counter]++;
            ErgonP2Var[ErgonP2Rules.PLastSkip] = what * 100 + pick;
            Emit("ErgonP2Skip", Boss.Position, what * 100 + pick, -1); // 1xx middle, 2xx main, 3xx giant, 4xx AI normal
        }

        // ---------------- idle: think + walk ----------------
        void ErgonP2IdleStep()
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var t = ErgonTarget();
            int cur = q[ErgonP2Rules.PCur];

            if (t == null || (cur != 0 && cur != 1))
            {
                v[ErgonRules.VWalking] = 0;
                return;
            }

            if (Math.Abs(t.Position.x - Boss.Position.x) > .05f)
            {
                v[ErgonRules.VFacing] = t.Position.x > Boss.Position.x ? 1 : -1;
            }

            if (q[ErgonP2Rules.PThinkInit] == 0)
            {
                q[ErgonP2Rules.PThinkInit] = 1;

                for (int i = 0; i < ErgonP2Rules.Slots; i++)
                {
                    q[ErgonP2Rules.PCool + i] = TickIndex + ErgonMsTicks(ErgonP2Rules.InitCool[i]);
                }
            }

            if (TickIndex % ErgonP2Rules.ThinkTicks == 0)
            {
                v[ErgonRules.VThinks]++;
                int pick = cur == 0 ? ErgonP2ThinkMoon() : ErgonP2ThinkSun();

                if (pick < 0)
                {
                    v[ErgonRules.VNoPick]++;
                }
                else if (Array.IndexOf(ErgonP2Rules.BuiltSlots, pick) < 0)
                {
                    ErgonP2Skip(ErgonP2Rules.PSkipNormal, 4, pick);
                }
                else
                {
                    q[ErgonP2Rules.PCool + pick] = TickIndex + ErgonMsTicks(ErgonP2Rules.Cool[pick]);
                    v[ErgonRules.VStarts]++;
                    v[ErgonRules.VSlotStarts + Math.Min(pick, 22)]++;
                    BeginErgonAct(1100 + pick, true);
                    return;
                }
            }

            var s = ErgonBossPx;
            var tp = ErgonPx(t.Position);
            float side = s.x >= tp.x ? 1 : -1;
            var goal = ErgonAt(tp.x + side * ErgonP2Rules.KeepRangePx, tp.y);
            var goalPx = ErgonPx(goal);

            if (Math.Abs(goalPx.x - s.x) > ErgonP2Rules.KeepRangeSlackPx || Math.Abs(goalPx.y - s.y) > ErgonP2Rules.KeepRangeSlackPx)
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

        bool ErgonP2Ready(int slot) => TickIndex >= ErgonP2Var[ErgonP2Rules.PCool + slot];

        bool ErPercent(int p) => NextRandom() % 100u < (uint)p; // Common:getrandomIsPercent(p)

        // ai/Action1.lua (moon): `if getrandomIsPercent(50) and not isSkillCooltime(n)` chains (P2-SPEC §3)
        int ErgonP2ThinkMoon()
        {
            if (ErHalf())
            {
                if (ErHalf() && ErgonP2Ready(9))
                {
                    return 9;
                }

                if (ErHalf() && ErgonP2Ready(10))
                {
                    return 10;
                }

                return -1;
            }

            if (ErHalf() && ErgonP2Ready(11))
            {
                return 11;
            }

            if (ErHalf() && ErgonP2Ready(12))
            {
                return 12;
            }

            return -1;
        }

        // ai/Action2.lua (sun): 50 % -> 34 % 20 / 33 % 18 / 33 % 17, else 50 % 21 / 50 % 19 (each its own roll)
        int ErgonP2ThinkSun()
        {
            if (ErHalf())
            {
                if (ErPercent(34) && ErgonP2Ready(20))
                {
                    return 20;
                }

                if (ErPercent(33) && ErgonP2Ready(18))
                {
                    return 18;
                }

                if (ErPercent(33) && ErgonP2Ready(17))
                {
                    return 17;
                }

                return -1;
            }

            if (ErHalf() && ErgonP2Ready(21))
            {
                return 21;
            }

            if (ErHalf() && ErgonP2Ready(19))
            {
                return 19;
            }

            return -1;
        }

        // ---------------- tests / QA ----------------
        // tests: the lua trees alone (no cooldowns touched): pick distribution
        public int ErgonP2TestThink(int cur) => cur == 0 ? ErgonP2ThinkMoon() : ErgonP2ThinkSun();

        // tests: start one phase-2 attack now (ignores the think / cooldown)
        public void ForceErgonP2Attack(int slot) => BeginErgonAct(1100 + slot, true);

        // tests: start the handover now (the phase-1 boss HP set to 0)
        public void ForceErgonPhaseShift()
        {
            Boss.Hp = 0;
            ErgonBeginPhaseShift();
        }
    }
}
