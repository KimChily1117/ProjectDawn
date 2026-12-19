#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 6 (user: "3룡 패턴 복구하고. 2페이즈가 아마있을텐데 그거까지구현하자."): 광룡 히스마 phase 2 and its
    //  2026-11-30 cache; acts.txt / anis.txt / anis2.txt / objs*.txt). Uses the round-4 frame (RaidSimulation.DragonPhase.cs): the Hismar row of
    //  DragonPhaseRules, DragonActPhaseShift with DragonSub = PhaseShiftRoarCenter / PhaseShiftReady / PhaseShift, DragonVar slots 128..159.
    // ---- the trigger (proc.act) ----
    //  * T2 (once at the proc start, LIMIT 1): HP <= 50 % -> B7; c:hismarComeIn 0 -> comeIn 1 + B3 = HP LIMIT ON 50 PERCENT + incomming (47).
    //    => the limit is on from the incoming's frame 0 (GateMs 0). The re-entry branch (B4) is the round-22 proc restart.
    //  * T4 (no ENABLE tag = on from the proc start; CHECK TIME 100): c:phase 1, HP rate <= 50, IS TARGET STATE 0 -> B7: triggers 4 / 16 / 0 /
    //    13 / 5 / 6 / 7 / 8 / 9 / 10 / 14 / 15 OFF, SET CUSTOM ACTION 53 PhaseShiftReady.
    //  * T16 (CHECK TIME 100): c:phase 1, HP rate <= 50, getCurrentActionIndex() == 20032 (RoarCenterLoop), the characters in the boss's map ==
    //    partyMemberCount() -> B19: the same triggers OFF, SET CUSTOM ACTION 74 PhaseShiftRoarCenter (4 frames 500 ms; frame 3 (280) -> 53).
    // ---- PhaseShiftReady (19 frames; frame 18 at 2680 ms SET CUSTOM ACTION 63 -> the effective length is 2680) ----
    //  * frame 0: getMapX() 0 -> every player NOT in the boss's map: MOVE MAP (0, y) at (1435, 300); getMapX() 1 -> MOVE MAP (1, 1) at (120, 340)
    //    (PROJECT RULE mapping: the side room (5) -> the boss room (4) at that point of the boss's map); BAKAL PATHGATE RED DUNGEON MODE + GATE
    //    ENABLE -1 -1 all OFF (both cells here); proc 0 / 13 / 14 / 15 OFF; TARGET CASTING CANCEL; REMOVE PATTERN UI hismarShoutReady; DELETE
    //    BerserkReadyEffect; NAME HIDE ON; CINEMA SCOPE START; USABLE KEY SET ARROW KEY (players); REMOVE CATEGORY FIXTURE; FLASH SCREEN black
    //    150; Broken_Middle map object -> custom 0 (client); SUSPEND APPENDAGE USE TIMER ON / NEUTRALIZE SHIELD ACTIVE FORCE CHANGE (미확인, not
    //    applied).
    //  * frame 6 (1000) NOTICE <7::Bakal_HismarPhaseShift>; frame 7 (1140) FlyRushRoar_00 art + T5 ON (CHECK TIME 100: berserk gauge +500 to every
    //    character, shaking); frame 14 (2120) T5 OFF; frame 18 (2680) 주베닐 <8::Bakal_JuvenilHismaPhaseShift> 4500 ms + SET CUSTOM ACTION 63.
    // ---- PhaseShift (67 frames 6650 ms, [IGNORE HIT STUN] [UNINTERRUPTIBLE], SUPERARMOR, no ATTACK BOX) ----
    //  * frame 0: c:phase = 2; gates RED / OFF; HismarTargetDummy 109087018 at (o:map_center_x 670, o:map_center_y 325).
    //  * moves: f2..3 (200..400) -300 along the facing (z 1000) ACCEL; f4..10 (400..1400) +300 ACCEL; f11..13 (1400..1520) to the dummy ACCEL.
    //  * frame 11 (1400): fallStoneCreateCount = 0; every 109093363 (stone area) -> custom 3 (DestroyExplosion); every 109106054 (FlyRushGround) ->
    //    custom 2 (End); players with the berserk appendage RESET COUNT 100.
    //  * frame 14 (1520): SHAKING; Drop art; passive 109085325 (SceneChange_Stone/Manager.obj, art); every player SUPER DOWN (PUSH ASIDE 10, LIFT
    //    UP 800, IGNORE INVINCIBLE -- no damage; the forced down is not simulated, 미확인).
    //  * frame 15 (1600): FLASH SCREEN; [PHASE SHIFT MAP] 1 -> the boss map's [phase shift map] phase 1 = 100007458 (both 456 and 457 name it;
    //    [hide pathgate] 1): the floor becomes 458 (DragonGrids.Hismar458, walkable 156..456).
    //  * frame 30 (2650): BASE ANIMATION IMG PATH CHANGE hismar_2p.img (the body art; client).
    //  * z: f18..39 1300, f40..41 (2950..3190) down to 0; frame 42 (3190) SHAKING / WideExplosionDown art.
    //  * frame 50 (4270) T24 ON (CHECK TIME 100 berserk gauge +450); frame 62 (5950) HP LIMIT OFF, T24 OFF, USABLE KEY RELEASE, CINEMA SCOPE END,
    //    NAME HIDE OFF; frame 66 (6510) proc T11 ON -> B4 (triggers 0 / 13 / 5 / 7 / 8 / 14 ON); the ANI ends at 6650 -> stand.
    // ---- the phase-2 schedule ----
    //  * T0 / T8 / T9 as phase 1 (RaidSimulation.HismarRoarCenter.cs); T10: c:phase 2 -> B13 (triggers 10 / 14 / 15 OFF, SET ATTACK ACTION 15
    //    RoarFrontReady). The stone areas have no phase branch (hismarstoneareawarning.act): they stay as in phase 1.
    // ---- RoarFront (attack 15; every act [UNINTERRUPTIBLE] [IGNORE HIT STUN]) ----
    //  * Ready (1200 ANI; f7 1120 -> etc 13): NOTICE <7::Bakal_HismarMain2>, proc 0 / 14 / 15 OFF, ADD CATEGORY FIXTURE; z up to 1500 over f3..6.
    //  * Move (f9 1260 -> etc 14): frame 0 roarFrontSafePlace = randomRange(0, 3), stoneCount 0, minX 200, T4 ON: every update (no CHECK TIME)
    //    while count <= 3: HismarSafePlaceDropStone 109107768 at MAP (legacyRandom(minX, minX + 290), legacyRandom(200, 400), z 600), ARG
    //    isSafePlace = (safe == count); count + 1, minX + 290 (o:roarFrontStoneXInterval). Frame 9 SET DIRECTION RIGHT.
    //  * Landing (1200; f8 1120 -> 15): TELEPORT (mapCenterX(), 75, z 1500), z -> 0 over f0..3 (0..560); frame 5 (700) shaking.
    //  * Start (1260; f8 1180 -> 16). Loop (RoarFrontLoop.ani loops): ON SET 50 % T17 (sequence A) else T18 (B); T1 CHECK TIME EX 1500 after
    //    18900 -> etc 17 (=> 20400 ms). Sequence A: T4 0, T2 1500, T3 3000, T5 4500, T6 6000, T8 7500, T10 9000, T11 11000, T7 12500, T9 14000,
    //    T15 16000, T14 18000; B: T5 0, T7 1500, T2 3000, T9 4500, T12 6000, T13 8000, T3 9500, T4 11000, T6 12500, T8 14000, T15 16000, T14 18000.
    //    T2 rings (CREATE PASSIVEOBJECT CIRCLE 109087034, MOVABLE POS ONLY, Y AXIS RATE unset = 0.29): 14 @ 360, +150 ms 28 @ 760, +300 ms
    //    44 @ 1160; T3 22 @ 560, 36 @ 960, 44 @ 1360. Straight generators 109107766 (ARG angle, base, max, L, R, T, B + 50, random) and curve
    //    generators 109107767 (ARG startAngle, angleInterval, angleAdd, ignoreCount, ...) at the offsets of HismarP2Rules.Gens.
    //  * End (500; frame 0 every 109093367 pit -> custom 2 Safe; f3 420 -> 18). EndBack (1540; f9 1460 -> 19).
    //  * Finish (2500): f0 TELEPORT MAP (-100, mapCenterY(), z 1000) + mapCenterX() over f0..3; f6 (940) pits -> custom 1 (Stuck); f8 (1060)
    //    SHAKING, HismarAllAttack 109107762 ARG 1 (AllAttackSecond: DummyAllAttackSecond.ani frame 0 1800 ms [ATTACK BOX] -1500 -400 0 3000 800
    //    500, ATTACKRECT RESET 200, HismarAllAttack.atk 1000) at (mapCenterX(), mapCenterY()), fallStoneCreateCount 0, every 109093363 -> custom 3,
    //    groggyTime 16000, characters not hidden (IS TARGET STATE 9 / invisible) RESET COUNT 300; f15 (2360) pits -> custom 3 (End), proc 7 / 8
    //    ON, REMOVE CATEGORY FIXTURE, groggyTime > 0 -> etc 61 Groggy.
    //  * Groggy (groggy.act, [UNINTERRUPTIBLE]): TARGET CASTING 16000 <7::Hismar_Groggy>; groggyStartTime + groggyTime <= now -> berserk RESET
    //    COUNT 100, proc 0 / 13 / 14 ON, SET ATTACK ACTION 8 (Roar).
    // ---- RoarFront objects ----
    //  * HismarSafePlaceDropStone (basic = the fall act, DropStone_5.ani: z 600 -> 20 ACCEL over frame 0 = the round-22 kill stone A): z <= 80 ->
    //    destroyed; isSafePlace 1 -> StoneSafe_00 art + HismarBlastPit 109093367; else Stone_00 art. HismarSafePlaceDropStone.atk bonus 30 (stun,
    //    not applied). Its warning act is not in the obj (unused).
    //  * HismarRoarBlast 109087034: frame 0 -> SoundBlast (RoarSoundBlastDummy 850 ms, SIMPLE WARNING 170 TIME 850 POST 100; no attack) -> frame 1
    //    StoneBlast (RoarStoneBlast_00.ani: frame 5 700..850 ms [ATTACK BOX] -65 -25 0 130 50 140 | -100 -13 0 200 26 140, destroyed at 1400;
    //    HismarRoarStoneBlast.atk bonus 30, down). => a hit window [1550, 1700) ms after the blast is made, one hit per player per blast.
    //  * HismarBlastPit 109093367: Start (SafeZoneStart_00 900 ms -> frame 1 custom 1) / Stuck (loop) / Safe / End (SafeZoneEnd_00 1820 ms,
    //    destroyed at the end). Start / Stuck / Safe: a 109093363 within 150 -> DESTROY. Safe: CHECK TIME 100 players DISTANCE <= 70, ZPOS <= 0,
    //    visible -> UNBEATABLE 5000, BEGIN GRAB, SET VISIBILITY 0, SET POS to the pit; CHECK TIME EX 10000 -> End. End frame 0: the hidden players
    //    within 100 -> END GRAB, SET VISIBILITY 1, berserk gauge + 10000.
    // PROJECT RULES (labelled; 미확인 in the engine):
    //  * MOVE MAP mapping above; DragonPhaseKeyFilter keeps only movement from Ready frame 0 to PhaseShift frame 62 (8630 ms).
    //  * T4's / T16's 100 ms grid = Boss.DragonProcTick (set at the incoming's start); "characters in the map" = non-departed players in room 4.
    //  * untargetable while the boss is above the floor (HismarP2Rules.BossZ > 0: PhaseShift 200..1400 / 1750..3190, RoarFront Ready 560 ..
    //    Landing 560, EndBack 420 .. Finish 500); BossZ reads OFFSET z without USE ZPOS OFFSET as the absolute height (미확인).
    //  * blasts are not objects of their own: one generator object per ring / straight / curve line, each point's place and time a pure
    //    function of the generator (randomRange of the straight lines = a hash of (generator id, point), as the round-22 kill stones); a player
    //    is hit by a point once (per player the last point index hit is kept, 8 bits each in Counter (ids % 8 < 4) / NextActionTick (>= 4)).
    //  * a stone's hit is judged on the tick it is destroyed (the round-22 kill-stone rule); MOVE DISABLE APPENDAGE 70 / LAND INSIDE TRAP of the
    //    pit (Start / Stuck) and the stun / down statuses are not applied (as every dragon status); RESET COUNT 300 uses the 100 ms lerp.
    //  * a hidden player is pinned to the pit, keeps no input (the grab rule, ConsumeDragonGrab) and is Invulnerable 5000 ms.
    //  * leaving the room: during PhaseShiftRoarCenter / Ready the transition restarts on return (T4 armed again); during PhaseShift it completes
    //    at once (phase 2, floor 458, body, HP LIMIT OFF, B4); a RoarFront / Groggy is cancelled (proc 0 / 8 / 14 on, as after the Groggy).
    //  * the phase-2 variants of the ordinary acts (WhipTailSecond, RushSecondFinish, WideExplosionFinish*, WideExplosionDownSecond,
    //    HismarPhaseSecond* objects -- hismar.mob etc 64 / 65 / 68..73) are NOT built this round: phase 2 keeps the phase-1 acts.
    public static class HismarP2Rules
    {
        // DragonVar slots (BakalVarietyRules.VLen 128 -> 160)
        public const int VFlags = 128,
            VOnce = 129,
            VSafe = 130,
            VStones = 131,
            VSeq = 132,
            VFired = 133,
            VFeedTick = 134,
            VHidden = 135,
            VAll2Tick = 136,
            VAll2Win = 137,
            VAll2Mask = 138,
            VShifts = 139,
            VRfs = 140,
            VGroggys = 141,
            VPitSaves = 142,
            VBlastHits = 143,
            VFromX = 144,
            VFromY = 145,
            VViaRc = 146,
            VStoneHits = 147,
            VAllHits = 148;
        // VFlags bits
        public const int FMap458 = 1, FBody2 = 2;
        // DragonSub of DragonActPhaseShift (Hismar)
        public const int SubRc = 0, SubReady = 1, SubShift = 2;
        // dragon actions
        public const int ActRoarFront = 51, ActGroggy = 52;
        // RoarFront subs
        public const int RfReady = 0, RfMove = 1, RfLanding = 2, RfStart = 3, RfLoop = 4, RfEnd = 5, RfEndBack = 6, RfFinish = 7;
        // ---- transition ----
        public const int LimitPercent = 50, ProcEveryMs = 100;
        public const int RcShiftMs = 280;
        public const int ReadyMs = 2680, ReadyNoticeMs = 1000, ReadyFeedOnMs = 1140, ReadyFeedOffMs = 2120, ReadyFeedAdd = 500;
        public const int ShiftBack0 = 200, ShiftBack1 = 400, ShiftFwd1 = 1400, ShiftToDummy1 = 1520, ShiftResetMs = 1400, ShiftDownMs = 1520,
            ShiftMapMs = 1600, ShiftBodyMs = 2650, ShiftLandMs = 3190, ShiftFeedOnMs = 4270, ShiftFeedOffMs = 5950, ShiftFeedAdd = 450,
            ShiftLimitOffMs = 5950, ShiftProcOnMs = 6510, ShiftMs = 6650;
        // the boss's z (PROJECT RULE reading of the acts' INTERPOLATION MOVE TARGET: OFFSET z without USE ZPOS OFFSET = the absolute height,
        //  MOVE TYPE ACCEL = u^2 as HismarRestore, none = linear): PhaseShift f2..3 (200..400) -> 1000, f4..10 (400..1400) -> 0, f18..19
        //  (1750..1950) -> 1300 (f20..39 hold 1300), f40..41 (2950..3190) -> 0; RoarFrontReady f3..6 (560..980) -> 1500; Move 1500; Landing
        //  1500 until f4 (560) -> 0; EndBack f3..5 (420..840) -> 1000, f6..8 1000; Finish TELEPORT z 1000, f0..3 (0..500) -> 0
        public static float BossZ(bool shift, int sub, int t)
        {
            float A(float u) => u * u;
            float F(int a, int c) => c <= a ? 1f : Math.Max(0f, Math.Min(1f, (t - a) / (float)(c - a)));

            if (shift)
            {
                if (sub != SubShift)
                {
                    return 0f;
                }

                return t < 200 ? 0f
                    : t < 400 ? 1000f * A(F(200, 400))
                    : t < 1400 ? 1000f * (1f - A(F(400, 1400)))
                    : t < 1750 ? 0f
                    : t < 1950 ? 1300f * F(1750, 1950)
                    : t < 2950 ? 1300f
                    : t < 3190 ? 1300f * (1f - F(2950, 3190)) : 0f;
            }

            switch (sub)
            {
                case RfReady: return t < 560 ? 0f : 1500f * A(F(560, 980));
                case RfMove: return 1500f;
                case RfLanding: return t < LandGroundMs ? 1500f : 0f;
                case RfEndBack: return t < 420 ? 0f : 1000f * A(F(420, 840));
                case RfFinish: return t < FinishMoveMs ? 1000f * (1f - A(F(0, FinishMoveMs))) : 0f;
                default: return 0f;
            }
        }

        public const float ShiftBackPx = 300f, DummyX = 670f, DummyY = 325f; // o:map_center_x / o:map_center_y (hismar.mob create var)
        public const int ArrowOnlyMs = ReadyMs + ShiftLimitOffMs; // 8630
        public const float Revive0X = 1435f, Revive0Y = 300f, Revive1X = 120f, Revive1Y = 340f;
        // ---- RoarFront ----
        public const int ReadyToMoveMs = 1120, MoveToLandMs = 1260, LandGroundMs = 560, LandShakeMs = 700, LandToStartMs = 1120,
            StartToLoopMs = 1180, LoopMs = 20400, EndToBackMs = 420, BackToFinishMs = 1460, FinishMoveMs = 500, FinishStuckMs = 940,
            FinishAllMs = 1060, FinishEndMs = 2360, GroggyMs = 16000;
        public const float LandX = 784f, LandY = 75f, FinishFromX = -100f, StoneMinX0 = 200f, StoneStepX = 290f, StoneMinY = 200f, StoneMaxY = 400f;
        public const int Stones = 4;
        public const float MapL = 0f, MapR = 1567f, MapT = 125f, MapB = 450f + 50f; // o:map_left_x / right / top / bot + 50
        // the all-attack (second)
        public const int All2Ms = 1800, All2ResetMs = 200;
        public const float All2Bonus = 1000f, StoneBonus = 30f, BlastBonus = 30f;
        public static readonly short[] All2Box = { -1500, -400, 0, 3000, 800, 500 };
        // blasts
        public const int BlastWarnMs = 850, BlastHitFrom = 850 + 700, BlastHitTo = 850 + 850, BlastLifeMs = 850 + 1400, GenEveryMs = 50, CurveCount = 15;
        public const float CurveStep = 150f, YRate = .29f;
        public static readonly short[] BlastBoxes = { -65, -25, 0, 130, 50, 140, -100, -13, 0, 200, 26, 140 };
        // pit
        public const int PitStartMs = 900, PitCheckMs = 100, PitSafeMaxMs = 10000, PitEndMs = 1820, PitInRange = 70, PitOutRange = 100, PitAreaRange = 150,
            PitUnbeatableMs = 5000, PitGauge = 10000;
        public const int PitStart = 0, PitStuck = 1, PitSafe = 2, PitEnd = 3;
        // generator kinds (NabelObjective.Variant)
        public const int GenRing = 0, GenStraight = 1, GenCurve = 2;
        // loop triggers: (sequence, trigger, ms) -- A then B
        public static readonly int[] SeqA = { 4, 0, 2, 1500, 3, 3000, 5, 4500, 6, 6000, 8, 7500, 10, 9000, 11, 11000, 7, 12500, 9, 14000, 15, 16000, 14, 18000 };
        public static readonly int[] SeqB = { 5, 0, 7, 1500, 2, 3000, 9, 4500, 12, 6000, 13, 8000, 3, 9500, 4, 11000, 6, 12500, 8, 14000, 15, 16000, 14, 18000 };
        // ring behaviours: trigger, delay ms, count, distance
        public static readonly int[] Rings = { 2, 0, 14, 360, 2, 150, 28, 760, 2, 300, 44, 1160, 3, 0, 22, 560, 3, 150, 36, 960, 3, 300, 44, 1360 };
        // generators: trigger, kind, offset x, offset y, a0 (angle / startAngle), a1 (base / angleInterval), a2 (max / angleAdd), a3 (random / ignoreCount)
        public static readonly int[] Gens = Build();
        // 100007458: 7 tiles = 1568 px (Phase2_Tile_00..06), DragonGrids.Hismar458 (walkable y 156..456, Tools/Research/dragon_room_grids.py);
        //  the same frame as 456 / 457 (centre 784 / 328) so the world positions do not move when the floor changes
        public static readonly DragonGeo Geo458 = new DragonGeo
        {
            MapW = 1568f,
            CentreX = 784f,
            CentreY = 328f,
            MinX = 0f,
            MaxX = 1568f,
            MinY = 156f,
            MaxY = 456f,
            SpawnX = 1037f,
            SpawnY = 300f,
            StartX = 187f,
            StartY = 289f,
            HurtX = -208f,
            HurtY = -50f,
            HurtW = 578f,
            HurtD = 100f,
            Grid = DragonGrids.Hismar458,
            Cols = DragonGrids.Hismar458Cols,
            Rows = DragonGrids.Hismar458Rows
        };

        static int[] Build()
        {
            var l = new System.Collections.Generic.List<int>();
            void S(int trig, int ox, int oy, int angle, int b, int max, int rnd) => l.AddRange(new[] { trig, GenStraight, ox, oy, angle, b, max, rnd });
            void C(int trig, int a0, int iv, int add, int ign) => l.AddRange(new[] { trig, GenCurve, 0, 0, a0, iv, add, ign });
            S(4, 0, 0, 10, 100, 13, 0);
            S(4, 0, 0, 30, 70, 13, 0);
            S(4, 0, 0, 90, 50, 13, 0);
            S(4, 0, 0, 150, 70, 13, 0);
            S(4, 0, 0, 170, 100, 13, 0);
            S(5, 0, 0, 25, 100, 13, 0);
            S(5, 0, 0, 55, 70, 13, 0);
            S(5, 0, 0, 125, 70, 13, 0);
            S(5, 0, 0, 155, 100, 13, 0);
            foreach (int x in new[] { -510, -340, -170, 0, 170 }) S(10, x, 0, 120, 50, 13, 20);
            foreach (int x in new[] { 170, 340, 510, 680, 850 }) S(11, x, 0, 120, 50, 13, 20);
            foreach (int x in new[] { -850, -680, -510, -340, -170 }) S(12, x, 0, 60, 50, 13, 20);
            foreach (int x in new[] { -170, 0, 170, 340, 510 }) S(13, x, 0, 60, 50, 13, 20);
            for (int x = -680; x <= 680; x += 170) S(14, x, 0, 90, 50, 5, 10);
            for (int x = -680; x <= 680; x += 170) S(15, x, 500, 90, -50, 6, 10);
            foreach (int a in new[] { -10, 20, 50, 80, 110 }) C(6, a, 13, 0, 7);
            foreach (int a in new[] { 5, 35, 65, 95, 125 }) C(7, a, 13, 0, 7);
            foreach (int a in new[] { 50, 80, 110, 140, 170 }) C(8, a, -13, 0, 7);
            foreach (int a in new[] { 65, 95, 125, 155 }) C(9, a, -13, 0, 7);
            C(9, 185, -13, 0, 8);
            return l.ToArray();
        }

        // deterministic randomRange(0, r) of a straight line's point k (PROJECT RULE in the header)
        public static int Rand(int genId, int k, int r)
        {
            if (r <= 0)
            {
                return 0;
            }

            uint h = (uint)genId * 2654435761u ^ (uint)k * 2246822519u ^ 0x27d4eb2fu;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return (int)(h % (uint)(r + 1));
        }

        public static int PointCount(NabelObjective o) => o.Variant == GenRing ? o.Progress : o.Variant == GenStraight ? o.Direction + 1 : CurveCount;

        // the tick offset (from SpawnTick) at which point k is made
        public static int PointTicks(NabelObjective o, int k) => o.Variant == GenRing ? 0 : DragonRules.Ticks(GenEveryMs * (k + 1));

        // point k of a generator in map px (Anchor = the start in map px); false = not made (outside the rectangle / not movable is checked by the caller)
        public static bool Point(NabelObjective o, int k, out float x, out float y)
        {
            float sx = o.Anchor.x, sy = o.Anchor.y;

            switch (o.Variant)
            {
                case GenRing:
                    {
                        int n = Math.Max(1, o.Progress);
                        double a = (int)Math.Truncate(k / (double)n * 360.0) * Math.PI / 180.0;
                        x = sx + (float)Math.Truncate(Math.Cos(a) * o.Required);
                        y = sy + (float)Math.Truncate(Math.Sin(a) * o.Required * YRate);
                        return true;
                    }
                case GenStraight:
                    {
                        double d = 0;

                        for (int i = 1; i <= k; i++)
                        {
                            d += o.Required + Rand(o.Id, i, o.State);
                        }

                        double a = o.Progress * Math.PI / 180.0;
                        x = sx + (float)(d * Math.Cos(a));
                        y = sy + (float)(d * Math.Sin(a));
                        return x >= MapL && x <= MapR && y >= MapT && y <= MapB; // isInRectArea(L, T, R, B)
                    }
                default:
                    {
                        double cx = sx, cy = sy, ang = o.Progress, iv = o.Required;

                        for (int i = 0; i <= k; i++)
                        {
                            double a = ang * Math.PI / 180.0;
                            cx += CurveStep * Math.Cos(a);
                            cy += CurveStep * Math.Sin(a) * YRate;
                            iv += o.Direction;

                            if (i < o.State)
                            {
                                ang += iv;
                            }
                        }

                        x = (float)cx;
                        y = (float)cy;
                        return true;
                    }
            }
        }
    }

    public partial class RaidSimulation
    {
        public const int DragonActHismarRoarFront = HismarP2Rules.ActRoarFront, DragonActHismarGroggy = HismarP2Rules.ActGroggy;
        public const string HismarHitRfStone = "HismarRfStoneHit", HismarHitRfBlast = "HismarRfBlastHit", HismarHitRfAll = "HismarRfAllHit";

        public static bool HismarPhase2Kind(NabelObjectiveKind k) => k == NabelObjectiveKind.HismarRfStone
            || k == NabelObjectiveKind.HismarRfGen
            || k == NabelObjectiveKind.HismarRfPit;

        bool HismarP2Room => InDragonBossRoom && BakalDragon == DragonRules.Hismar;

        /// <summary>the boss room floor is 100007458 ([PHASE SHIFT MAP] 1 at PhaseShift frame 15).</summary>
        public bool HismarPhaseMap => BakalDragon == DragonRules.Hismar && (DragonVar[HismarP2Rules.VFlags] & HismarP2Rules.FMap458) != 0;

        /// <summary>the body draws from hismar_2p.img (PhaseShift frame 30).</summary>
        public bool HismarBody2 => BakalDragon == DragonRules.Hismar && (DragonVar[HismarP2Rules.VFlags] & HismarP2Rules.FBody2) != 0;

        public int HismarRoarFronts => DragonVar[HismarP2Rules.VRfs];
        public int HismarPhaseShifts => DragonVar[HismarP2Rules.VShifts];
        public int HismarPitSaves => DragonVar[HismarP2Rules.VPitSaves];
        public int HismarHiddenMask => DragonVar[HismarP2Rules.VHidden];

        public bool HismarPitHidden(PlayerState p) => p != null && p.Id >= 0 && p.Id < 31 && BakalDragon == DragonRules.Hismar
            && (DragonVar[HismarP2Rules.VHidden] & (1 << p.Id)) != 0;

        bool HismarP2Uninterruptible => HismarP2Room && (DragonAction == DragonActHismarRoarFront || DragonAction == DragonActHismarGroggy);

        /// <summary>the boss's height (px) in the phase-2 acts: INTERPOLATION MOVE TARGET z of PhaseShift / RoarFront* (HismarP2Rules.BossZ).</summary>
        public float HismarP2BossZ => !HismarP2Room ? 0f
            : DragonAction == DragonActPhaseShift ? HismarP2Rules.BossZ(true, DragonSub, DragonSubMs)
            : DragonAction == DragonActHismarRoarFront ? HismarP2Rules.BossZ(false, DragonSub, DragonSubMs) : 0f;

        // PROJECT RULE: not targetable while above the floor (the engine's height rule for attacks on a flying monster is 미확인)
        public bool HismarP2Untargetable => HismarP2BossZ > 0f;

        // the arrow-key window: PhaseShiftReady frame 0 .. PhaseShift frame 62
        bool HismarArrowOnly => DragonSub == HismarP2Rules.SubReady || DragonSub == HismarP2Rules.SubShift && DragonSubMs < HismarP2Rules.ShiftLimitOffMs;

        bool H2Once(int bit)
        {
            if ((DragonVar[HismarP2Rules.VOnce] & bit) != 0)
            {
                return false;
            }

            DragonVar[HismarP2Rules.VOnce] |= bit;
            return true;
        }

        void H2Sub(int sub)
        {
            SetDragonSub(sub);
            DragonVar[HismarP2Rules.VOnce] = 0;
        }

        void H2StoreFrom()
        {
            var b = HrPx();
            DragonVar[HismarP2Rules.VFromX] = (int)Math.Round(b.x);
            DragonVar[HismarP2Rules.VFromY] = (int)Math.Round(b.y);
        }

        // ============================== trigger ==============================
        // proc T2 (DragonPhaseGate for Hismar, the incoming's frame 0): HP LIMIT ON 50 + T4 armed
        void HismarPhaseGate(int ms)
        {
            if ((Boss.DragonPhaseFlags & DragonPhaseRules.FGateDone) != 0)
            {
                return;
            }

            Boss.DragonPhaseFlags |= DragonPhaseRules.FGateDone;

            if (Boss.Phase >= 2)
            {
                return;
            }

            Boss.DragonPhaseFlags |= DragonPhaseRules.FHpLimit | DragonPhaseRules.FProcHp; // B3 HP LIMIT ON 50 PERCENT; T4 / T16 on (no ENABLE tag)
            Boss.DragonProcTick = TickIndex;
        }

        // PROJECT RULE: at half HP, interrupt even neutralize and active patterns.
        // Keep the existing entry gate, map transfer, camera and phase-two unlock times.
        bool HismarHalfReached => InDragonBossRoom && BakalDragon == DragonRules.Hismar
            && !CurrentDragonDead && Boss.Phase == 1 && Boss.Hp > 0
            && DragonAction != DragonActPhaseShift && DragonAction != DragonActIncoming
            && DragonAction != DragonActNone && DragonAction != DragonActLast
            && (Boss.DragonPhaseFlags & DragonPhaseRules.FProcHp) != 0 && DragonAtPhaseLimit(DragonRules.Hismar);

        void UpdateHismarPhase()
        {
            if (!HismarHalfReached) return;
            bool viaRc = DragonAction == DragonActRoarCenter && DragonSub == HismarRcRules.SubLoop && HismarPartyInBossMap();
            Boss.StaggerTime = Boss.Stagger = Boss.AttackTime = 0f;
            ReleaseDragonGrab();
            ClearEnemyZones();
            EldirObjects.RemoveAll(o => DragonObjectKind(o.Kind));
            HismarB7(viaRc);
        }

        bool HismarPartyInBossMap()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!p.Departed && p.RoomId != BossRoom)
                {
                    return false;
                }
            }

            return true;
        }

        // B7 / B19: triggers 4 / 16 / 0 / 13 / 5 / 6 / 7 / 8 / 9 / 10 / 14 / 15 OFF, SET CUSTOM ACTION 53 (B7) / 74 (B19)
        void HismarB7(bool viaRoarCenter)
        {
            Boss.DragonPhaseFlags &= ~(DragonPhaseRules.FProcHp | DragonPhaseRules.FProcShift);
            HismarRcProc &= HismarRcRules.PStarted;
            HismarRcAllTick = HismarRcWin = HismarRcRevive = -1; // the RoarCenter cut at its Loop: no all-attack / revive point is left
            DragonVar[HismarP2Rules.VShifts]++;
            DragonVar[HismarP2Rules.VViaRc] = viaRoarCenter ? 1 : 0;
            SetDragonAction(DragonActPhaseShift);
            Emit("DragonPhaseShift", Boss.Position, DragonRules.Hismar, -1);

            if (viaRoarCenter)
            {
                H2Sub(HismarP2Rules.SubRc);
                Emit("HismarP2RoarCenterShift", Boss.Position, HismarBossMap, -1);
            }
            else
            {
                BeginHismarReady();
            }
        }

        void BeginHismarReady()
        {
            H2Sub(HismarP2Rules.SubReady);
            // frame 0: MOVE MAP for the players outside the boss's map (PROJECT RULE mapping, header)
            var g = HismarRcRules.MapGeo(HismarBossMap);
            bool to1 = HismarBossMap == 1;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Departed || p.RoomId != HismarSideRoom)
                {
                    continue;
                }

                p.RoomId = BossRoom;
                p.RoomChangedTick = TickIndex;
                p.Position = SnapWalkable(
                    g,
                    DragonRules.World(g, to1 ? HismarP2Rules.Revive1X : HismarP2Rules.Revive0X, to1 ? HismarP2Rules.Revive1Y : HismarP2Rules.Revive0Y));
                p.AttackTime = p.LungeTime = p.DashTime = 0;
                p.JumpHeight = p.JumpVelocity = 0;
                p.Running = false;
                CancelPlayerAction(p);
                Emit("HismarP2MoveMap", p.Position, HismarBossMap, p.Id);
            }

            // BAKAL PATHGATE RED DUNGEON MODE + GATE ENABLE -1 -1 all OFF
            SetHismarGate(0, HismarRcRules.GateRed);
            SetHismarGate(1, HismarRcRules.GateRed);
            Emit("HismarP2Ready", Boss.Position, HismarBossMap, -1); // cast cancel, pattern UI off, cinema scope, arrow keys, flash, Broken_Middle
        }

        // ============================== transition ==============================
        void StepHismarShift()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case HismarP2Rules.SubRc:
                    if (t >= HismarP2Rules.RcShiftMs)
                    {
                        BeginHismarReady(); // PhaseShiftRoarCenter frame 3 -> 53
                    }

                    return;
                case HismarP2Rules.SubReady:
                    {
                        if (t >= HismarP2Rules.ReadyNoticeMs && H2Once(1))
                        {
                            Emit("HismarP2Notice", Boss.Position, 0, -1); // <7::Bakal_HismarPhaseShift>
                        }

                        if (t >= HismarP2Rules.ReadyFeedOnMs && H2Once(2))
                        {
                            DragonVar[HismarP2Rules.VFeedTick] = TickIndex; // T5 ON
                            Emit("HismarP2Roar", Boss.Position, 0, -1); // FlyRushRoar_00
                        }

                        if (t > HismarP2Rules.ReadyFeedOnMs && t < HismarP2Rules.ReadyFeedOffMs
                            && DragonWindowCrossed(DragonVar[HismarP2Rules.VFeedTick], HismarP2Rules.ProcEveryMs))
                        {
                            HismarFeedAll(HismarP2Rules.ReadyFeedAdd);
                        }

                        if (t >= HismarP2Rules.ReadyMs)
                        {
                            BeginHismarShiftAct();
                        }

                        return;
                    }
                default:
                    StepHismarShiftAct(t);
                    return;
            }
        }

        void BeginHismarShiftAct()
        {
            H2Sub(HismarP2Rules.SubShift);
            H2StoreFrom();
            Boss.Phase = 2; // frame 0: c:phase = 2 (HP LIMIT stays until frame 62)
            Emit("DragonPhaseTwo", Boss.Position, DragonRules.Hismar * 2 + 1, -1);
            Emit("HismarP2Juvenil", Boss.Position, 0, -1); // Ready frame 18: <8::Bakal_JuvenilHismaPhaseShift> 4500 ms
            Emit("HismarP2Shift", DragonRules.World(CurrentDragonGeo, HismarP2Rules.DummyX, HismarP2Rules.DummyY), HismarBossMap, -1);
        }

        void StepHismarShiftAct(int t)
        {
            float fx = DragonVar[HismarP2Rules.VFromX], fy = DragonVar[HismarP2Rules.VFromY];

            // INTERPOLATION MOVE TARGETs (ACCEL = u^2, the round-2 reading): -300 / +300 along the facing, then to the dummy
            if (t <= HismarP2Rules.ShiftFwd1 + 20)
            {
                float back = HrAccel(SrFrac(t, HismarP2Rules.ShiftBack0, HismarP2Rules.ShiftBack1)) - HrAccel(SrFrac(t, HismarP2Rules.ShiftBack1, HismarP2Rules.ShiftFwd1));
                HrSetPx(fx - DragonFacing * HismarP2Rules.ShiftBackPx * back, fy, false);
            }
            else if (t <= HismarP2Rules.ShiftToDummy1 + 20)
            {
                float u = HrAccel(SrFrac(t, HismarP2Rules.ShiftFwd1, HismarP2Rules.ShiftToDummy1));
                HrSetPx(fx + (HismarP2Rules.DummyX - fx) * u, fy + (HismarP2Rules.DummyY - fy) * u, false);
            }

            if (t >= HismarP2Rules.ShiftResetMs && H2Once(1))
            { // frame 11
                HismarRcCount = 0;
                HismarStoneDestroyAll();
                HismarFlyGroundEndAll();
                HismarBerserkResetAll();
            }

            if (t >= HismarP2Rules.ShiftDownMs && H2Once(2))
            {
                Emit("HismarP2Down", Boss.Position, 0, -1); // frame 14: SHAKING, Drop art, SceneChange_Stone manager, SUPER DOWN (not simulated)
            }

            if (t >= HismarP2Rules.ShiftMapMs && H2Once(4))
            { // frame 15: [PHASE SHIFT MAP] 1 -> 100007458
                DragonVar[HismarP2Rules.VFlags] |= HismarP2Rules.FMap458;
                HismarClampPartyTo458();
                Emit("HismarP2Map", Boss.Position, 100007458, -1);
            }

            if (t >= HismarP2Rules.ShiftBodyMs && H2Once(8))
            {
                DragonVar[HismarP2Rules.VFlags] |= HismarP2Rules.FBody2; // frame 30: hismar_2p.img
                Emit("HismarP2Body", Boss.Position, 0, -1);
            }

            if (t >= HismarP2Rules.ShiftLandMs && H2Once(16))
            {
                Emit("HismarP2Land", Boss.Position, 0, -1); // frame 42: SHAKING 10 1000, WideExplosionDown art
            }

            if (t >= HismarP2Rules.ShiftFeedOnMs && H2Once(32))
            {
                DragonVar[HismarP2Rules.VFeedTick] = TickIndex; // T24 ON
            }

            if (t > HismarP2Rules.ShiftFeedOnMs && t < HismarP2Rules.ShiftFeedOffMs
                && DragonWindowCrossed(DragonVar[HismarP2Rules.VFeedTick], HismarP2Rules.ProcEveryMs))
            {
                HismarFeedAll(HismarP2Rules.ShiftFeedAdd);
            }

            if (t >= HismarP2Rules.ShiftLimitOffMs && H2Once(64))
            {
                Boss.DragonPhaseFlags &= ~(DragonPhaseRules.FHpLimit | DragonPhaseRules.FProcHp | DragonPhaseRules.FProcShift | DragonPhaseRules.FTurnOff);
                Emit("HismarP2Release", Boss.Position, 0, -1); // HP LIMIT OFF, keys back, cinema scope end, name hide off
            }

            if (t >= HismarP2Rules.ShiftProcOnMs && H2Once(128))
            {
                HismarB4(); // frame 66: proc T11 -> B4
            }

            if (t >= HismarP2Rules.ShiftMs)
            {
                Emit("HismarP2ShiftEnd", Boss.Position, 0, -1);
                HrEnd();
            }
        }

        // B4: proc triggers 0 / 13 / 5 / 7 / 8 / 14 ON (0 / 8 / 14 are simulated)
        void HismarB4()
        {
            HismarRcProc = HismarRcRules.PStarted | HismarRcRules.P0 | HismarRcRules.P8 | HismarR23Rules.P14;
            HismarRcProcTick = TickIndex;
        }

        // every 109106054 -> custom 2 (End)
        void HismarFlyGroundEndAll()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.HismarFlyGround && o.State != 2)
                {
                    o.State = 2;
                    o.StateStartTick = TickIndex;
                    o.Counter = 0;
                }
            }
        }

        // the floor changes under the party: whoever stands on a cell 458 does not walk is snapped to its walkable grid (PROJECT RULE)
        void HismarClampPartyTo458()
        {
            var g = CurrentDragonGeo;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.RoomId == BossRoom && !p.Departed && !DragonRules.Walkable(g, p.Position))
                {
                    p.Position = SnapWalkable(g, p.Position);
                }
            }
        }

        // leaving the boss room (HismarRcLeave, before the stash): see the header
        void HismarP2Leave()
        {
            ReleaseHismarHidden(false);
            DragonVar[HismarP2Rules.VAll2Tick] = 0;

            if (DragonAction == DragonActPhaseShift)
            {
                if (DragonSub == HismarP2Rules.SubShift)
                {
                    Boss.Phase = 2;
                    DragonVar[HismarP2Rules.VFlags] |= HismarP2Rules.FMap458 | HismarP2Rules.FBody2;
                    Boss.DragonPhaseFlags &= ~(DragonPhaseRules.FHpLimit | DragonPhaseRules.FProcHp | DragonPhaseRules.FProcShift | DragonPhaseRules.FTurnOff);
                    HismarB4();
                }
                else
                {
                    Boss.DragonPhaseFlags |= DragonPhaseRules.FProcHp; // T4 armed again: the transition restarts on return
                    HismarB4();
                }
            }
            else if (DragonAction == DragonActHismarRoarFront || DragonAction == DragonActHismarGroggy)
            {
                HismarRcCount = 0;
                HismarB4();
            }
        }

        // a re-entry after phase 2 (the incoming is not replayed): the floor / body follow the boss's phase
        void HismarP2OnEnter()
        {
            if (BakalDragon == DragonRules.Hismar && Boss.Phase >= 2)
            {
                DragonVar[HismarP2Rules.VFlags] |= HismarP2Rules.FMap458 | HismarP2Rules.FBody2;
            }
        }

        // ============================== RoarFront ==============================
        // proc T10 in phase 2 -> B13 (10 / 14 / 15 OFF, SET ATTACK ACTION 15)
        void BeginHismarRoarFront()
        {
            HismarRcProc &= ~(HismarRcRules.P10 | HismarR23Rules.P14 | HismarR23Rules.P15);
            SetDragonAction(DragonActHismarRoarFront);
            H2Sub(HismarP2Rules.RfReady);
            DragonVar[HismarP2Rules.VRfs]++;
            HismarRcProc &= ~HismarRcRules.P0; // Ready ON SET: proc 0 / 14 / 15 OFF, REMOVE PATTERN UI, TARGET CASTING CANCEL
            Emit("HismarRfReady", Boss.Position, DragonFacing, -1); // NOTICE <7::Bakal_HismarMain2>, ADD CATEGORY FIXTURE
        }

        void StepHismarRoarFront()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case HismarP2Rules.RfReady:
                    if (t >= HismarP2Rules.ReadyToMoveMs)
                    {
                        H2Sub(HismarP2Rules.RfMove);
                        DragonVar[HismarP2Rules.VSafe] = SrRange(0, 3); // roarFrontSafePlace = randomRange(0, 3)
                        DragonVar[HismarP2Rules.VStones] = 0;
                        Emit("HismarRfMove", Boss.Position, DragonVar[HismarP2Rules.VSafe], -1);
                    }

                    return;
                case HismarP2Rules.RfMove:
                    {
                        int k = DragonVar[HismarP2Rules.VStones];

                        if (k < HismarP2Rules.Stones)
                        { // T4 (every update): one stone a tick while count <= 3
                            float minX = HismarP2Rules.StoneMinX0 + k * HismarP2Rules.StoneStepX;
                            float x = SrRange((int)minX, (int)(minX + HismarP2Rules.StoneStepX)), y = SrRange((int)HismarP2Rules.StoneMinY, (int)HismarP2Rules.StoneMaxY);
                            var g = CurrentDragonGeo;
                            var o = SpawnDragonObject(NabelObjectiveKind.HismarRfStone, DragonRules.World(g, x, y), 1);
                            o.Anchor = new Vector2(x, y);
                            o.Variant = DragonVar[HismarP2Rules.VSafe] == k ? 1 : 0;
                            o.State = 0;
                            DragonVar[HismarP2Rules.VStones] = k + 1;
                            Emit("HismarRfStone", o.Position, o.Id, o.Variant);
                        }

                        if (t >= HismarP2Rules.MoveToLandMs)
                        {
                            DragonFacing = 1; // frame 9 SET DIRECTION RIGHT
                            H2Sub(HismarP2Rules.RfLanding);
                            HrSetPx(HismarP2Rules.LandX, HismarP2Rules.LandY, false); // Landing frame 0 TELEPORT (mapCenterX(), 75, 1500)
                            Emit("HismarRfLanding", Boss.Position, 0, -1);
                        }

                        return;
                    }
                case HismarP2Rules.RfLanding:
                    if (t >= HismarP2Rules.LandShakeMs && H2Once(1))
                    {
                        Emit("HismarRfLand", Boss.Position, 0, -1);
                    }

                    if (t >= HismarP2Rules.LandToStartMs)
                    {
                        H2Sub(HismarP2Rules.RfStart);
                    }

                    return;
                case HismarP2Rules.RfStart:
                    if (t >= HismarP2Rules.StartToLoopMs)
                    {
                        H2Sub(HismarP2Rules.RfLoop);
                        DragonVar[HismarP2Rules.VSeq] = SrRange(0, 1); // ON SET: randomRange -> T17 (A) / T18 (B)
                        DragonVar[HismarP2Rules.VFired] = 0;
                        Emit("HismarRfLoop", Boss.Position, DragonVar[HismarP2Rules.VSeq], -1);
                    }

                    return;
                case HismarP2Rules.RfLoop:
                    StepHismarRfLoop(t);
                    return;
                case HismarP2Rules.RfEnd:
                    if (t >= HismarP2Rules.EndToBackMs)
                    {
                        H2Sub(HismarP2Rules.RfEndBack);
                        H2StoreFrom();
                    }

                    return;
                case HismarP2Rules.RfEndBack:
                    if (t >= HismarP2Rules.BackToFinishMs)
                    {
                        H2Sub(HismarP2Rules.RfFinish);
                        Emit("HismarRfFinish", Boss.Position, 0, -1);
                    }

                    return;
                default:
                    StepHismarRfFinish(t);
                    return;
            }
        }

        void StepHismarRfLoop(int t)
        {
            var seq = DragonVar[HismarP2Rules.VSeq] == 0 ? HismarP2Rules.SeqA : HismarP2Rules.SeqB;

            for (int i = 0; i < seq.Length; i += 2)
            {
                int trig = seq[i], bit = 1 << trig;

                if ((DragonVar[HismarP2Rules.VFired] & bit) != 0 || t < seq[i + 1])
                {
                    continue;
                }

                DragonVar[HismarP2Rules.VFired] |= bit;
                Emit("HismarRfTrigger", Boss.Position, trig, -1);
                HismarRfFire(trig, 0);
            }

            // the rings' DELAY DO BEHAVIOR 150 / 300 after their trigger
            for (int i = 0; i < seq.Length; i += 2)
            {
                int trig = seq[i];

                if (trig != 2 && trig != 3)
                {
                    continue;
                }

                for (int d = 150, b = 0; d <= 300; d += 150, b++)
                {
                    int bit = 1 << (16 + (trig - 2) * 2 + b);

                    if ((DragonVar[HismarP2Rules.VFired] & bit) == 0 && t >= seq[i + 1] + d)
                    {
                        DragonVar[HismarP2Rules.VFired] |= bit;
                        HismarRfFire(trig, d);
                    }
                }
            }

            if (t >= HismarP2Rules.LoopMs)
            { // T1 (18900 + CHECK TIME EX 1500) -> etc 17 RoarFrontEnd
                H2Sub(HismarP2Rules.RfEnd);
                HismarPitsTo(HismarP2Rules.PitSafe); // End frame 0: every pit -> custom 2 (Safe)
                Emit("HismarRfEnd", Boss.Position, 0, -1);
            }
        }

        // one loop trigger's objects (delay = the ring behaviour's DELAY DO BEHAVIOR)
        void HismarRfFire(int trig, int delay)
        {
            var b = HrPx();
            var g = CurrentDragonGeo;
            var r = HismarP2Rules.Rings;

            for (int i = 0; i < r.Length; i += 4)
            {
                if (r[i] != trig || r[i + 1] != delay)
                {
                    continue;
                }

                var o = SpawnDragonObject(NabelObjectiveKind.HismarRfGen, Boss.Position, DragonFacing);
                o.Variant = HismarP2Rules.GenRing;
                o.Anchor = new Vector2(b.x, b.y);
                o.Progress = r[i + 2];
                o.Required = r[i + 3];
            }

            if (delay != 0)
            {
                return;
            }

            var s = HismarP2Rules.Gens;

            for (int i = 0; i < s.Length; i += 8)
            {
                if (s[i] != trig)
                {
                    continue;
                }

                float x = b.x + DragonFacing * s[i + 2], y = b.y + s[i + 3];
                var o = SpawnDragonObject(NabelObjectiveKind.HismarRfGen, DragonRules.World(g, x, y), DragonFacing);
                o.Variant = s[i + 1];
                o.Anchor = new Vector2(x, y);
                o.Progress = s[i + 4];
                o.Required = s[i + 5];
                o.Direction = s[i + 6];
                o.State = s[i + 7];
            }
        }

        void StepHismarRfFinish(int t)
        {
            // frame 0 TELEPORT MAP (-100, mapCenterY()) + mapCenterX() over f0..3 (ACCEL)
            if (t <= HismarP2Rules.FinishMoveMs + 20)
            {
                float u = HrAccel(SrFrac(t, 0, HismarP2Rules.FinishMoveMs));
                HrSetPx(HismarP2Rules.FinishFromX + HismarRcRules.CentreX * u, HismarRcRules.CentreY, false);
            }

            if (t >= HismarP2Rules.FinishStuckMs && H2Once(1))
            {
                HismarPitsTo(HismarP2Rules.PitStuck); // frame 6
            }

            if (t >= HismarP2Rules.FinishAllMs && H2Once(2))
            { // frame 8
                DragonVar[HismarP2Rules.VAll2Tick] = TickIndex + 1;
                DragonVar[HismarP2Rules.VAll2Win] = -1;
                DragonVar[HismarP2Rules.VAll2Mask] = 0;
                HismarRcCount = 0;
                HismarStoneDestroyAll();

                for (int i = 0; i < Players.Count; i++)
                {
                    if (!HismarPitHidden(Players[i]))
                    {
                        HismarBerserkReset(Players[i]); // RESET COUNT 300 (the 100 ms lerp, header)
                    }
                }

                Emit("HismarRfAll", DragonRules.World(CurrentDragonGeo, HismarRcRules.CentreX, HismarRcRules.CentreY), 0, -1);
            }

            if (t >= HismarP2Rules.FinishEndMs)
            { // frame 15
                HismarPitsTo(HismarP2Rules.PitEnd);
                HismarRcProc |= HismarRcRules.P8; // proc 7 / 8 ON
                SetDragonAction(DragonActHismarGroggy);
                DragonVar[HismarP2Rules.VGroggys]++;
                Emit("HismarGroggy", Boss.Position, HismarP2Rules.GroggyMs, -1); // NOTICE / TARGET CASTING 16000 <7::Hismar_Groggy>
            }
        }

        void StepHismarGroggy()
        {
            if (DragonRules.Ms(TickIndex - DragonActionTick) < HismarP2Rules.GroggyMs)
            {
                return;
            }

            HismarBerserkResetAll(); // RESET COUNT 100
            HismarRcProc |= HismarRcRules.P0 | HismarR23Rules.P14; // proc 0 / 13 / 14 ON
            HismarRcProcTick = TickIndex;
            Emit("HismarGroggyEnd", Boss.Position, 0, -1);
            BeginHismarRoar(); // SET ATTACK ACTION 8
        }

        // ============================== objects ==============================
        void HismarPitsTo(int state)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.HismarRfPit || o.State == HismarP2Rules.PitEnd)
                {
                    continue;
                }

                HismarPitSet(o, state);
            }
        }

        void HismarPitSet(NabelObjective o, int state)
        {
            o.State = state;
            o.StateStartTick = TickIndex;

            if (state == HismarP2Rules.PitEnd)
            {
                ReleaseHismarHidden(true); // End frame 0: END GRAB, SET VISIBILITY 1, berserk gauge + 10000
            }

            Emit("HismarRfPit", o.Position, o.Id, state);
        }

        void ReleaseHismarHidden(bool gauge)
        {
            int m = DragonVar[HismarP2Rules.VHidden];

            if (m == 0)
            {
                return;
            }

            DragonVar[HismarP2Rules.VHidden] = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id >= 31 || (m & (1 << p.Id)) == 0)
                {
                    continue;
                }

                if (gauge)
                {
                    HismarBerserkAdd(p, HismarP2Rules.PitGauge);
                }

                Emit("HismarRfPitOut", p.Position, 0, p.Id);
            }
        }

        bool HismarPitHittable(PlayerState p) => CanBeHit(p) && !HismarPitHidden(p);

        // every tick in the Hismar boss room (UpdateDragon, with the other object updates)
        void UpdateHismarPhase2Objects()
        {
            if (!HismarP2Room)
            {
                return;
            }

            var g = CurrentDragonGeo;
            UpdateHismarAll2(g);
            bool dead = false;
            int n = EldirObjects.Count;

            for (int i = 0; i < n; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !HismarPhase2Kind(o.Kind))
                {
                    continue;
                }

                switch (o.Kind)
                {
                    case NabelObjectiveKind.HismarRfStone:
                        {
                            int age = TickIndex - o.SpawnTick;

                            if (age < HismarRcRules.StoneKillTicks[0])
                            {
                                break;
                            }

                            // z <= 80: destroyed; the hit on this tick (header)
                            float z = HismarRcRules.StoneZ(HismarRcRules.StoneKillTicks[0]);
                            var b = HismarRcRules.StoneBoxes[0];
                            var box = new short[] { b[0], b[1], (short)Math.Round(z + b[2]), b[3], b[4], b[5] };

                            for (int k = 0; k < Players.Count; k++)
                            {
                                var p = Players[k];

                                if (HismarPitHittable(p) && DragonBoxTouches(p, o.Anchor, 1, box, -1))
                                {
                                    DragonVar[HismarP2Rules.VStoneHits]++;
                                    DragonHit(p, HismarP2Rules.StoneBonus, HismarHitRfStone, o.Id);
                                }
                            }

                            if (o.Variant == 1)
                            {
                                var pit = SpawnDragonObject(NabelObjectiveKind.HismarRfPit, o.Position, 1);
                                pit.Anchor = o.Anchor;
                                pit.State = HismarP2Rules.PitStart;
                                Emit("HismarRfPit", pit.Position, pit.Id, HismarP2Rules.PitStart);
                            }

                            o.Active = false;
                            dead = true;
                            Emit("HismarRfStoneLand", o.Position, o.Id, o.Variant);
                            break;
                        }
                    case NabelObjectiveKind.HismarRfGen:
                        if (!UpdateHismarRfGen(o, g))
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    default:
                        if (!UpdateHismarPit(o, g))
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                }
            }

            // hidden players stay at the pit (SET POS FORCE / grab)
            int hid = DragonVar[HismarP2Rules.VHidden];

            if (hid != 0)
            {
                NabelObjective pit = null;

                for (int i = 0; i < EldirObjects.Count && pit == null; i++)
                {
                    if (EldirObjects[i].Active && EldirObjects[i].Kind == NabelObjectiveKind.HismarRfPit)
                    {
                        pit = EldirObjects[i];
                    }
                }

                if (pit == null)
                {
                    ReleaseHismarHidden(false);
                }
                else
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (HismarPitHidden(p))
                        {
                            p.Position = pit.Position;
                            p.JumpHeight = p.JumpVelocity = 0;
                        }
                    }
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && HismarPhase2Kind(o.Kind));
            }
        }

        // a generator: its points' hit windows; false when its last point is gone
        bool UpdateHismarRfGen(NabelObjective o, DragonGeo g)
        {
            int count = HismarP2Rules.PointCount(o), last = 0;

            for (int k = 0; k < count; k++)
            {
                int made = o.SpawnTick + HismarP2Rules.PointTicks(o, k);
                last = made;
                int age = DragonRules.Ms(TickIndex - made);

                if (TickIndex < made || age < HismarP2Rules.BlastHitFrom || age >= HismarP2Rules.BlastHitTo)
                {
                    continue;
                }

                float x, y;

                if (!HismarRfPointMade(o, k, g, out x, out y))
                {
                    continue;
                }

                var c = new Vector2(x, y);

                for (int j = 0; j < Players.Count; j++)
                {
                    var p = Players[j];

                    if (!HismarPitHittable(p) || HismarRfLastHit(o, p) > k)
                    {
                        continue;
                    }

                    var q = DragonRules.Px(g, p.Position);

                    if (Math.Abs(q.x - x) > 160f || Math.Abs(q.y - y) > 80f || !DragonBoxTouches(p, c, 1, HismarP2Rules.BlastBoxes, -1))
                    {
                        continue;
                    }

                    HismarRfSetLastHit(o, p, k + 1);
                    DragonVar[HismarP2Rules.VBlastHits]++;
                    DragonHit(p, HismarP2Rules.BlastBonus, HismarHitRfBlast, o.Id);
                }
            }

            return TickIndex < last + DragonRules.Ticks(HismarP2Rules.BlastLifeMs);
        }

        /// <summary>point k of a RoarFront generator in map px; false = not made (outside the straight line's rectangle / a ring point off the floor).</summary>
        public bool HismarRfPointMade(NabelObjective o, int k, DragonGeo g, out float x, out float y)
        {
            if (!HismarP2Rules.Point(o, k, out x, out y))
            {
                return false;
            }

            return o.Variant != HismarP2Rules.GenRing || DragonRules.Walkable(g, DragonRules.World(g, x, y)); // MOVABLE POS ONLY
        }

        // per player the index + 1 of the last point that hit him (8 bits; ids % 8 < 4 in Counter, else NextActionTick)
        static int HismarRfLastHit(NabelObjective o, PlayerState p)
        {
            int s = ((p.Id % 8) + 8) % 8;
            int v = s < 4 ? o.Counter : o.NextActionTick;
            return ((v >> ((s & 3) * 8)) & 255) - 1;
        }

        static void HismarRfSetLastHit(NabelObjective o, PlayerState p, int value)
        {
            int s = ((p.Id % 8) + 8) % 8, sh = (s & 3) * 8, mask = ~(255 << sh), v = (value & 255) << sh;

            if (s < 4)
            {
                o.Counter = (o.Counter & mask) | v;
            }
            else
            {
                o.NextActionTick = (o.NextActionTick & mask) | v;
            }
        }

        // HismarBlastPit: false = destroyed
        bool UpdateHismarPit(NabelObjective o, DragonGeo g)
        {
            int ms = DragonRules.Ms(TickIndex - o.StateStartTick);

            if (o.State == HismarP2Rules.PitEnd)
            {
                return ms < HismarP2Rules.PitEndMs;
            }

            if (o.State == HismarP2Rules.PitStart && ms >= HismarP2Rules.PitStartMs)
            {
                HismarPitSet(o, HismarP2Rules.PitStuck); // frame 1 -> custom 1
                ms = 0;
            }

            // CHECK TIME 100: a stone area (109093363) within 150 -> DESTROY
            if (DragonWindowCrossed(o.StateStartTick, HismarP2Rules.PitCheckMs) && HismarPitNearArea(o, g))
            {
                ReleaseHismarHidden(false);
                Emit("HismarRfPitBroken", o.Position, o.Id, -1);
                return false;
            }

            if (o.State == HismarP2Rules.PitSafe)
            {
                if (ms >= HismarP2Rules.PitSafeMaxMs)
                {
                    HismarPitSet(o, HismarP2Rules.PitEnd); // CHECK TIME EX 10000 -> custom 3
                    return true;
                }

                if (DragonWindowCrossed(o.StateStartTick, HismarP2Rules.PitCheckMs))
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || p.Id < 0 || p.Id >= 31 || HismarPitHidden(p) || p.JumpHeight > 0f)
                        {
                            continue;
                        }

                        if (SkasaRules.Distance(DragonRules.Px(g, p.Position), o.Anchor) > HismarP2Rules.PitInRange)
                        {
                            continue;
                        }

                        DragonVar[HismarP2Rules.VHidden] |= 1 << p.Id; // UNBEATABLE 5000, BEGIN GRAB, SET VISIBILITY 0, SET POS FORCE
                        p.Invulnerable = Math.Max(p.Invulnerable, HismarP2Rules.PitUnbeatableMs / 1000f);
                        p.AttackTime = p.LungeTime = p.DashTime = 0;
                        p.Running = false;
                        CancelPlayerAction(p);
                        p.Position = o.Position;
                        DragonVar[HismarP2Rules.VPitSaves]++;
                        Emit("HismarRfPitIn", o.Position, o.Id, p.Id);
                    }
                }
            }

            return true;
        }

        bool HismarPitNearArea(NabelObjective pit, DragonGeo g)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var a = EldirObjects[i];

                if (a.Active && a.Kind == NabelObjectiveKind.HismarStoneArea && a.RoomId == pit.RoomId
                    && SkasaRules.Distance(DragonRules.Px(g, a.Position), pit.Anchor) <= HismarP2Rules.PitAreaRange)
                {
                    return true;
                }
            }

            return false;
        }

        // HismarAllAttack ARG 1 = AllAttackSecond: 0..1800 ms the whole-map box, a new hit window every 200 ms
        void UpdateHismarAll2(DragonGeo g)
        {
            int at = DragonVar[HismarP2Rules.VAll2Tick] - 1;

            if (at < 0 || TickIndex < at)
            {
                return;
            }

            int ms = DragonRules.Ms(TickIndex - at);

            if (ms >= HismarP2Rules.All2Ms)
            {
                DragonVar[HismarP2Rules.VAll2Tick] = 0;
                return;
            }

            int w = ms <= 0 ? 0 : (ms - 1) / HismarP2Rules.All2ResetMs;

            if (w != DragonVar[HismarP2Rules.VAll2Win])
            {
                DragonVar[HismarP2Rules.VAll2Win] = w;
                DragonVar[HismarP2Rules.VAll2Mask] = 0;
            }

            var c = new Vector2(HismarRcRules.CentreX, HismarRcRules.CentreY);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id >= 31 || (DragonVar[HismarP2Rules.VAll2Mask] & (1 << p.Id)) != 0 || !HismarPitHittable(p))
                {
                    continue;
                }

                if (DragonBoxTouches(p, c, 1, HismarP2Rules.All2Box, -1))
                {
                    DragonVar[HismarP2Rules.VAll2Mask] |= 1 << p.Id;
                    DragonVar[HismarP2Rules.VAllHits]++;
                    DragonHit(p, HismarP2Rules.All2Bonus, HismarHitRfAll, -1);
                }
            }
        }
    }
}
