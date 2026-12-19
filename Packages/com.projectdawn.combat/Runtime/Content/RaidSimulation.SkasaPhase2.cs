#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 5 (user: "3룡 패턴 복구하고. 2페이즈가 아마있을텐데 그거까지구현하자."): 냉룡 스카사 phase 2 + her
    //  proc.act main schedule (1PhaseMain / WeatherChange / telephone). Report: Research/bakal-dragons-restore-20261209/R5-SKASA-PHASE2.md;
    //  DragonActPhaseShift with DragonSub = the three acts, EnterDragonPhaseTwo, DragonLastMs.
    // ---- phase 2 (skasa/action/incoming.act, proc.act, neutralize.act, change_phase_jump.act, change_phase.act, change_phase_dive.act) ----
    //  * incoming.act frame 0: HP <= 50 % -> current_phase 2, skasa_p2.img, LAST Last_Phase2.act at once (no transition).
    //  * incoming.act frame 12 (1480): current_phase 1 -> HP LIMIT ON 50 PERCENT (round 1 did not apply it).
    //  * proc T12 (no CHECK TIME, every tick): Incoming_End 1, current_phase != 2, 0 < HP <= 50 %, IS TARGET STATE 0 (stand) -> T12 OFF,
    //    SET CUSTOM ACTION 20 (Change_Phase_Jump).
    //  * neutralize.act (no CHECK TIME): current_phase != 2 and 0 < HP <= 50 % -> T1 OFF, the neutralize -30 % appendage removed
    //    (DragonVulnUntil = now), SET CUSTOM ACTION 20.
    //  * 1PhaseMain_01_Trace T8: current_phase 1 and 0 < HP <= 50 % -> TARGET CASTING CANCEL, Main_Pattern_State 2, SET CUSTOM ACTION 24
    //    (Change_Phase_Dive, Change_Phase_Dive/Attack06_Body 14 frames: ON SET ACTION faces RIGHT if x < mapCenterX else LEFT, every icefloor
    //    109086890 / icepillar 109086893 -> custom 1 (end); frame 1 hit trigger has no DO BEHAVIOR (no hit); frames 6..9 (1440..2160)
    //    INTERPOLATION 200 forward (z 200 parabola); frame 13 (2520) SET CUSTOM ACTION 20 (no END -> at the frame start)).
    //  * Change_Phase_Jump (Change_Phase/Attack11_Body 13 frames 1920 ms, [UNINTERRUPTIBLE]): ON SET ACTION players USABLE KEY SET ARROW KEY,
    //    CINEMA SCOPE START, NOTICE <7::Skasa_Change_Phase> 2000, every snowfall 109086911 -> custom 1; frames 4..7 (660..1340) INTERPOLATION
    //    MOVE TARGET to icewavedummypos (mapCenterX, 300) OFFSET 0 105 (z 150 parabola), NAME HIDE ON; frame 8 (1340) every player SUPER DAMAGE
    //    PUSH VELOCITY 700 PUSH TIME 800 (no damage); frame 12 SET CUSTOM ACTION 6 'END' (-> 1920).
    //  * Change_Phase (Change_Phase.ani 29 frames 4520 ms, [UNINTERRUPTIBLE]): frame 4 (560) current_phase 2, HP LIMIT OFF, BASE ANIMATION
    //    IMG PATH CHANGE skasa_p2.img, LAST Last_Phase2.act; frames 15 / 17 / 19 / 21 (1960 / 2360 / 2760 / 3160) WaveEnd_00 animation
    //    objects (no attack); ON REMOVE ACTION: keys back, cinema scope end, name hide off.
    //  * Last_Phase2.act: Last_Phase2.ani 10 frames 3160 ms (DragonPhaseRules.Last2Ms).
    // ---- proc.act main schedule (pattern_time = the tick B9 ran; Main_Pattern_State = VMainState) ----
    //  * T13 Incoming_End -> B9; T8 Main_Pattern_State 2 -> B9 (T7 / T9 / T10 / T11 ON, pattern_time = now, state 0).
    //  * T7 pattern_time + 70000 <= now at stand: phase 1 B7 (T7 OFF, T14 ON, pattern_start_time = now, ATTACK 9 1PhaseMain);
    //    phase 2 B8 (ATTACK o:2phase_main_pattern: 10 first, 9 / 10 alternate -- 1PhaseMain dive in phase 2 sets it to 10, 2PhaseMain dive to 9).
    //  * T14 pattern_start_time + 5000, state 0, stand -> B7 / B8 again; T15 state 1 -> T14 OFF.
    //  * T9 pattern_time + 35000 at stand -> T9 OFF, AI pattern Action_1, ATTACK 11 WeatherChange; T10 + 50000 -> AI pattern Action.
    //  * T11 pattern_time + 30000 -> telephone 109086912 at MAP (legacyRandom(100, 1450), legacyRandom(200, 400), z 500), T18 (Sara hint) ON.
    // ---- 1PhaseMain (attack 9) ----
    //  * Dive (Attack12_Body 33 frames 4020): frame 5 (600) Main_Pattern_State 1; frame 16 (1920) SIMPLE WARNING (415, 0) 700 TIME 1000 POST
    //    100; frames 20..25 (2480..3020) 300 forward (z 150 parabola); frame 26 (3020..3140) body ATTACK BOX x3 (Attack_06 [damage bonus] 250);
    //    frame 32 (3920) SET CUSTOM ACTION 12.
    //  * Trace (Attack_05.ani loop, [UNINTERRUPTIBLE], TARGET CASTING 16000 <7::Skasa_Roar>): T1 +12000 -> custom 13; T2 CHECK TIME 500 nearest
    //    player with DISTANCE > 150 -> MOVE TO TARGET ACTION XY SPEED 500 200; T3 CHECK TIME 100 no icefloor within 150 -> icefloor at self;
    //    T4 +10000 -> T3 / T5 / T6 OFF; T5 CHECK TIME 100 icicle at MAP (legacyRandom(800, 2250), legacyRandom(200, 400), z 1500); T6 CHECK
    //    TIME 500 one random player -> icicle at TARGET + (legacyRandom(500, 1000), legacyRandom(-50, 50)), z 1500; T7 CHECK TIME 3500 behaviours
    //    7 / 8 / 9 in a random order (randomRange(7, 9) then randomRangeExcept) -> icepillar 109086893 at MAP x legacyRandom(100, 400) /
    //    (500, 900) / (1000, 1300), y legacyRandom(200, 400); T8 = the phase-2 branch above.
    //  * Attack (Attack06_Body 14 frames, custom 13): faces RIGHT if x < mapCenterX else LEFT; SIMPLE WARNING (0, 0) 650 TIME 950 POST 50;
    //    every icefloor -> custom 1; IS IN FRAME 1 (1000..1120) enemies DISTANCE < 325, ZPOS < 150, one hit each (Attack_06 250); frames 6..9
    //    200 forward; frame 13 (2520) -> custom 14.
    //  * Roar (Attack23_Body 38 frames 4560): frame 3 (360) + DELAY 200 .. 1400: 8 x 12 skasawarningpassive_2_2 109086927 (3 at rr(20, cx - 20)
    //    x rr(150, 300), 3 at rr(20, cx - 20) x rr(300, 450), 3 at rr(cx - 20, 2cx - 20) x rr(150, 300), 3 at rr(cx - 20, 2cx - 20) x
    //    rr(300, 450)); frame 9 NOTICE Skasa_MainPattern1Finish; frame 14 (1680) blizzard 109086891 at (cx, cy); frame 37 (4440)
    //    Main_Pattern_State 2, SET CUSTOM ACTION 21 (Groggy).
    //  * Groggy (groggy.act): APPENDAGE 10000 damage reduce -30 % (= DragonVulnUntil, the neutralize x1.3), TARGET CASTING 10000 -> NEXT
    //    BEHAVIOR Main_Pattern_State 2, SET STAND ACTION.
    // ---- WeatherChange (attack 11, Attack23_Body 16 frames 2040) ----
    //  * frame 0 Sara <8::Bakal_SaraSkasaHint2>; ON SET NOTICE <7::Skasa_SnowNotice>; frame 10 (1200) snowfall 109086911 at (cx, cy), ARG
    //    current_phase. Snowfall: Start 100 -> Loop (TARGET CASTING 15000) -> End (destroy frame 6, 300); ARG phase 2: icicle every 300 ms at
    //    the random map point and every 500 ms near a random player.
    //  * AI pattern Action_1 (default.ai): the Action tree with 6 DiveAttack and the 8 / 12 branch -> -1.
    // ---- objects ----
    //  * icefloor 109086890: Start (frame 3 -> custom 0 at 180) -> Loop (box -120 -30 -15 250 60 30 every frame, CHECK TIME 500 ATTACKRECT
    //    RESET, 14400 -> End) -> End (destroy frame 10, 1200). icefloor.atk [damage bonus] -60.
    //  * icicle 109086892: SET SPEED X -750 Z -1500 from z 1500 (FIX DIRECTION RIGHT) -> lands after 1000 ms at x - 750; SIMPLE WARNING
    //    (-750, 0) 140 TIME 850 POST 50; Exp: IS IN FRAME 0..1 (0..110) DISTANCE < 70, ZPOS < 100, one hit each (icicle.atk 0); destroy
    //    frame 16 (880).
    //  * icepillar 109086893: Start (GREEN SIMPLE WARNING 400 x 100 TIME 500 POST 5400; frame 21 (1700) -> Loop) -> Loop (4000, or an icefloor
    //    in state 0 (its Loop) within 300 -> End) -> End (destroy frame 6, 360). No attack.
    //  * skasawarningpassive_2_2 109086927 = the round-1 SkasaIceBombWarn ANI (Skasa_Warning_Passive_0.ani: circle 450 TIME 1400, frame 16
    //    -> skasaicebombpassive_2 109086928); ON SET ACTION destroys itself when more than one 109086933 is within 200. Its explosion
    //    skasaicebombpassive_2.obj has NO [attack info] (skasaicebombpassive_0.obj has Ice_Bomb_0.atk): not a sim hit (Variant 1).
    //  * blizzard 109086891: RightSnow_00.ani frames 3..22 whole-map ATTACK BOX ([LOOP START] 4 .. [LOOP END] 6 at 22), frame 29 DESTROY
    //    (2460 ms with the inner loop), blizzard.atk [damage bonus] 300 magic.
    //  * telephone 109086912: Parachute (z 500, Z speed -100 -> lands at 5000) -> Telephone: the nearest player within 50 (z < 50) without
    //    the SKASA TELEPHONE APPENDAGE gets it, the phone is picked up.
    // PROJECT RULES (labelled; 미확인 in the engine):
    //  * (round 5 skipped 2PhaseMain; round 7 builds it: RaidSimulation.SkasaMaze.cs -- phase 2 alternates 10 / 9 as the original.)
    //  * the freeze system (SKASA FREEZE APPENDAGE stacks, FREEZE STATE, CHANGE FREEZE TYPE, the frame-37 FINAL DAMAGE +100 % 60 s to frozen
    //    players, SKASA TELEPHONE APPENDAGE) stays out (round 1 user decision). The blizzard hits only players the freeze does not protect --
    //    which players that is cannot be decided without it: the blizzard is drawn, its hit is NOT applied (BlizzardHits = false).
    //  * snowfall ACTIVE STATUS SLOW 100.0 100 1000 50 0: no player slow status in the sim -> not applied.
    //  * MOVE TO TARGET ACTION XY SPEED 500 200: every 500 ms the target is re-picked; between picks Skasa walks toward its current position
    //    at 500 px/s in x and 200 px/s in y, stopping inside 150.
    //  * SUPER DAMAGE push direction = away from Skasa's x (the round-4 Spirazzi reading); y unchanged.
    //  * TARGET-relative offsets are map +x (FIX DIRECTION RIGHT). legacyRandom / rr / randomRange = SrRange (ends included).
    //  * proc order in one tick: the phase-2 branches (T12 / neutralize / trace T8) run before T7 / T9 (UpdateDragonPhase is first).
    //  * T18 (Sara <8::Bakal_SaraSkasaHint>) is emitted when T11 turns it on.
    public static class SkasaPhase2Rules
    {
        // DragonVar slots (BakalVarietyRules.VLen 96 -> 128)
        public const int VPatTime = 96,
            VPatStart = 97,
            VMainState = 98,
            VProc = 99,
            V2Pat = 100,
            VAction1 = 101,
            VTrFlags = 102,
            VPillars = 103,
            VPillarOrder = 104,
            VMoveId = 105,
            VMains = 106,
            VOnce = 107,
            VFromX = 108,
            VFromY = 109,
            VPushMask = 110,
            VBatches = 111,
            VWeathers = 112,
            VPhones = 113,
            VSkips = 114,
            VGroggys = 115,
            VShifts = 116,
            VHitMask = 117,
            VTraces = 118,
            VRoars = 119;
        // VProc bits (proc triggers on)
        public const int P7 = 1, P9 = 2, P10 = 4, P11 = 8, P14 = 16, PStarted = 32;
        // dragon actions (DragonAction values)
        public const int ActDive = 45, ActTrace = 46, ActAttack = 47, ActRoar = 48, ActWeather = 49, ActGroggy = 50;
        // the transition's sub-acts (DragonActPhaseShift + DragonSub)
        public const int SubDive = 0, SubJump = 1, SubChange = 2;
        // ---- phase 2 ----
        public const int Gate0Ms = 0, GateMs = 1480;
        public const int CdMs = 2520, CdMove0 = 1440, CdMove1 = 2160;
        public const float CdJumpPx = 200f;
        public const int JumpMs = 1920, JumpMove0 = 660, JumpMove1 = 1340, PushMs = 1340, PushTimeMs = 800;
        public const float DummyY = 300f, JumpOffsetY = 105f, PushSpeed = 700f;
        public const int ChangeMs = 4520, ChangePhaseMs = 560, Last2Ms = 3160;
        public static readonly int[] WaveMs = { 1960, 2360, 2760, 3160 };
        public const int PushSlots = 16;
        // ---- proc ----
        public const int MainEveryMs = 70000, RetryMs = 5000, WeatherAfterMs = 35000, Action1EndMs = 50000, PhoneAfterMs = 30000;
        // ---- 1PhaseMain ----
        public const int DiveMs = 3920, DiveStateMs = 600, DiveWarnMs = 1920, DiveWarnSize = 700, DiveWarnTimeMs = 1000, DiveWarnPostMs = 100;
        public const float DiveWarnX = 415f, DiveMovePx = 300f, DiveBonus = 250f;
        public const int DiveMove0 = 2480, DiveMove1 = 3020, DiveBox0 = 3020, DiveBox1 = 3140;
        public static readonly short[] DiveBoxes = { -210, -40, -26, 650, 80, 280, -95, -60, -25, 444, 120, 289, 12, -90, -25, 234, 180, 289 };
        public const int TraceMs = 12000, TraceCastMs = 16000, MoveEveryMs = 500, FloorEveryMs = 100, SpawnStopMs = 10000, IcicleMapEveryMs = 100,
            IcicleTargetEveryMs = 500, PillarEveryMs = 3500, Pillars = 3;
        public const float MoveMinPx = 150f, MoveSpeedX = 500f, MoveSpeedY = 200f, FloorGapPx = 150f;
        public const int AttackMs = 2520, AttackHit0 = 1000, AttackHit1 = 1120, AttackMove0 = 1440, AttackMove1 = 2160, AttackWarnSize = 650,
            AttackWarnTimeMs = 950, AttackWarnPostMs = 50;
        public const float AttackRange = 325f, AttackZ = 150f, AttackBonus = 250f, AttackJumpPx = 200f;
        public const int RoarBatch0 = 360, RoarBatchEveryMs = 200, RoarBatches = 8, RoarBlizzardMs = 1680, RoarEndMs = 4440, RoarFinishNoticeMs = 1080;
        public const int GroggyMs = 10000;
        // ---- WeatherChange ----
        public const int WeatherMs = 2040, SnowAtMs = 1200;
        // ---- objects ----
        public const int FloorStartMs = 180, FloorLoopMs = 14400, FloorEndMs = 1200, FloorResetMs = 500;
        public static readonly short[] FloorBox = { -120, -30, -15, 250, 60, 30 };
        public const float FloorBonus = -60f;
        public const int IcicleFallMs = 1000, IcicleHitMs = 110, IcicleLifeMs = 880, IcicleWarnSize = 140, IcicleWarnTimeMs = 850, IcicleWarnPostMs = 50;
        public const float IcicleDx = -750f, IcicleRange = 70f, IcicleZMax = 100f, IcicleBonus = 0f;
        public const int IcicleMapX0 = 800, IcicleMapX1 = 2250, IcicleMapY0 = 200, IcicleMapY1 = 400, IcicleTgtX0 = 500, IcicleTgtX1 = 1000, IcicleTgtY = 50;
        public const int PillarStartMs = 1700, PillarLoopMs = 4000, PillarEndMs = 360, PillarY0 = 200, PillarY1 = 400;
        public static readonly int[] PillarX = { 100, 400, 500, 900, 1000, 1300 };
        public const float PillarFloorGap = 300f;
        public const int BlizzardLifeMs = 2460;
        public const float BlizzardBonus = 300f;
        public const bool BlizzardHits = false; // PROJECT RULE (header): the freeze decides who is hit
        public const int SnowStartMs = 100, SnowLoopMs = 15000, SnowEndMs = 300, SnowIcicleMapEveryMs = 300, SnowIcicleTargetEveryMs = 500;
        public const int PhoneFallMs = 5000, PhoneX0 = 100, PhoneX1 = 1450, PhoneY0 = 200, PhoneY1 = 400;
        public const float PhonePickRange = 50f, PhonePickZ = 50f;
        public const int WarnDedupeCount = 1; // CHECKED NO > 1
        // object states (NabelObjective.State)
        public const int SStart = 0, SLoop = 1, SEnd = 2;
    }

    public partial class RaidSimulation
    {
        public const int DragonActSkasaMainDive = SkasaPhase2Rules.ActDive,
            DragonActSkasaMainTrace = SkasaPhase2Rules.ActTrace,
            DragonActSkasaMainAttack = SkasaPhase2Rules.ActAttack,
            DragonActSkasaMainRoar = SkasaPhase2Rules.ActRoar,
            DragonActSkasaWeather = SkasaPhase2Rules.ActWeather,
            DragonActSkasaGroggy = SkasaPhase2Rules.ActGroggy;
        public const string SkasaHitMainDive = "SkasaMainDiveHit",
            SkasaHitMainAttack = "SkasaMainAttackHit",
            SkasaHitIceFloor = "SkasaIceFloorHit",
            SkasaHitIcicle = "SkasaIcicleHit";

        public static bool SkasaPhase2Kind(NabelObjectiveKind k) => k == NabelObjectiveKind.SkasaIceFloor
            || k == NabelObjectiveKind.SkasaIcicle
            || k == NabelObjectiveKind.SkasaIcePillar
            || k == NabelObjectiveKind.SkasaBlizzard
            || k == NabelObjectiveKind.SkasaSnowfall
            || k == NabelObjectiveKind.SkasaTelephone;

        /// <summary>[UNINTERRUPTIBLE] main acts (dive / trace / attack / roar / WeatherChange): a neutralize break waits.</summary>
        bool SkasaMainUninterruptible => InDragonBossRoom && BakalDragon == DragonRules.Skasa
            && (DragonAction == DragonActSkasaMainDive
                || DragonAction == DragonActSkasaMainTrace
                || DragonAction == DragonActSkasaMainAttack
                || DragonAction == DragonActSkasaMainRoar
                || DragonAction == DragonActSkasaWeather
                || SkasaMazeUninterruptible); // 2026-12-09 restore round 7 (RaidSimulation.SkasaMaze.cs)

        /// <summary>AI pattern Action_1 (snowfall window): DiveAttack and the 8 / 12 branch answer -1.</summary>
        public bool SkasaAction1 => DragonVar[SkasaPhase2Rules.VAction1] != 0;

        bool SkpOnce(int bit)
        {
            if ((DragonVar[SkasaPhase2Rules.VOnce] & bit) != 0)
            {
                return false;
            }

            DragonVar[SkasaPhase2Rules.VOnce] |= bit;
            return true;
        }

        void SkpSub(int sub)
        {
            SetDragonSub(sub);
            DragonVar[SkasaPhase2Rules.VOnce] = 0;
        }

        void SkpAct(int act)
        {
            SetDragonAction(act);
            SetDragonSub(0);
            DragonVar[SkasaPhase2Rules.VOnce] = 0;
            DragonVar[SkasaPhase2Rules.VHitMask] = 0;
            DragonBodyHits = 0;
        }

        float SkpCx => CurrentDragonGeo.MapW * .5f;

        float SkpCy => CurrentDragonGeo.CentreY;

        void SkpFaceCentre()
        {
            DragonFacing = HrPx().x < SkpCx ? 1 : -1; // XPOS < mapCenterX -> SET FIX DIRECTION RIGHT, else LEFT
        }

        // INTERPOLATION MOVE TARGET forward dx px (facing) from the stored start point over [t0, t1]
        void SkpMoveForward(int t, int t0, int t1, float dx)
        {
            if (t < t0 || t > t1 + 20)
            {
                return;
            }

            float u = SrFrac(t, t0, t1);
            HrSetPx(DragonVar[SkasaPhase2Rules.VFromX] + DragonFacing * dx * u, DragonVar[SkasaPhase2Rules.VFromY], true);
        }

        void SkpStoreFrom()
        {
            var b = HrPx();
            DragonVar[SkasaPhase2Rules.VFromX] = (int)Math.Round(b.x);
            DragonVar[SkasaPhase2Rules.VFromY] = (int)Math.Round(b.y);
        }

        // ============================== phase 2 ==============================
        // incoming.act frame 0 / frame 12 (called from DragonPhaseGate for Skasa)
        void SkasaPhaseGate(int ms)
        {
            const int gate0 = DragonPhaseRules.FGate0;

            if ((Boss.DragonPhaseFlags & gate0) == 0)
            {
                Boss.DragonPhaseFlags |= gate0;

                if (Boss.Phase < 2 && Boss.Hp > 0f && DragonAtPhaseLimit(DragonRules.Skasa))
                {
                    Boss.DragonPhaseFlags |= DragonPhaseRules.FGateDone;
                    EnterDragonPhaseTwo(DragonRules.Skasa, false); // frame 0: current_phase 2, skasa_p2.img, Last_Phase2.act
                    return;
                }
            }

            if ((Boss.DragonPhaseFlags & DragonPhaseRules.FGateDone) != 0 || ms < SkasaPhase2Rules.GateMs)
            {
                return;
            }

            Boss.DragonPhaseFlags |= DragonPhaseRules.FGateDone;

            if (Boss.Phase < 2)
            {
                Boss.DragonPhaseFlags |= DragonPhaseRules.FHpLimit; // frame 12: HP LIMIT ON 50 PERCENT
            }
        }

        // proc T12 / neutralize.act / trace T8 (UpdateDragonPhase, phase 1 only, after the incoming)
        void UpdateSkasaPhase()
        {
            if (!DragonAtPhaseLimit(DragonRules.Skasa))
            {
                return;
            }

            if (DragonAction == DragonActNeutralize)
            {
                DragonVulnUntil = TickIndex; // the neutralize -30 % damage reduce appendage is deleted
                BeginSkasaShift(false);
                return;
            }

            if (DragonAction == DragonActSkasaMainTrace)
            {
                DragonVar[SkasaPhase2Rules.VMainState] = 2; // T8: TARGET CASTING CANCEL, Main_Pattern_State 2, custom 24
                Emit("SkasaCastCancel", Boss.Position, 0, -1);
                BeginSkasaShift(true);
                return;
            }

            if (DragonAction == DragonActStay)
            {
                BeginSkasaShift(false); // proc T12
            }
        }

        void BeginSkasaShift(bool dive)
        {
            SetDragonAction(DragonActPhaseShift);
            DragonVar[SkasaPhase2Rules.VShifts]++;
            DragonVar[SkasaPhase2Rules.VMoveId] = 0;
            Emit("DragonPhaseShift", Boss.Position, DragonRules.Skasa, -1);

            if (dive)
            {
                SkpSub(SkasaPhase2Rules.SubDive);
                SkpFaceCentre();
                SkpStoreFrom();
                SkpEndObjects(NabelObjectiveKind.SkasaIceFloor);
                SkpEndObjects(NabelObjectiveKind.SkasaIcePillar);
                Emit("SkasaShiftDive", Boss.Position, DragonFacing, -1);
            }
            else
            {
                BeginSkasaJump();
            }
        }

        void BeginSkasaJump()
        {
            SkpSub(SkasaPhase2Rules.SubJump);
            SkpStoreFrom();
            DragonVar[SkasaPhase2Rules.VPushMask] = 0;
            SkpEndObjects(NabelObjectiveKind.SkasaSnowfall);
            Emit("SkasaShiftJump", Boss.Position, DragonFacing, -1); // NOTICE <7::Skasa_Change_Phase>, cinema scope, arrow keys only
        }

        void StepSkasaShift()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case SkasaPhase2Rules.SubDive:
                    SkpMoveForward(t, SkasaPhase2Rules.CdMove0, SkasaPhase2Rules.CdMove1, SkasaPhase2Rules.CdJumpPx);

                    if (t >= SkasaPhase2Rules.CdMs)
                    {
                        BeginSkasaJump();
                    }

                    return;
                case SkasaPhase2Rules.SubJump:
                    if (t >= SkasaPhase2Rules.JumpMove0 && t <= SkasaPhase2Rules.JumpMove1 + 20)
                    {
                        float u = SrFrac(t, SkasaPhase2Rules.JumpMove0, SkasaPhase2Rules.JumpMove1);
                        float x0 = DragonVar[SkasaPhase2Rules.VFromX], y0 = DragonVar[SkasaPhase2Rules.VFromY];
                        float x1 = SkpCx, y1 = SkasaPhase2Rules.DummyY + SkasaPhase2Rules.JumpOffsetY;
                        HrSetPx(x0 + (x1 - x0) * u, y0 + (y1 - y0) * u, true);
                    }

                    if (t >= SkasaPhase2Rules.PushMs && SkpOnce(1))
                    {
                        SkpPushStart();
                        Emit("SkasaShiftLand", Boss.Position, DragonFacing, -1);
                    }

                    if (t >= SkasaPhase2Rules.PushMs && t < SkasaPhase2Rules.PushMs + SkasaPhase2Rules.PushTimeMs)
                    {
                        SkpPush();
                    }

                    if (t >= SkasaPhase2Rules.JumpMs)
                    {
                        SkpSub(SkasaPhase2Rules.SubChange);
                        Emit("SkasaShiftChange", Boss.Position, DragonFacing, -1);
                    }

                    return;
                default:
                    if (t < SkasaPhase2Rules.PushTimeMs - (SkasaPhase2Rules.JumpMs - SkasaPhase2Rules.PushMs))
                    {
                        SkpPush(); // PUSH TIME 800 from 1340 runs 220 ms into Change_Phase
                    }

                    if (t >= SkasaPhase2Rules.ChangePhaseMs && SkpOnce(1))
                    {
                        EnterDragonPhaseTwo(DragonRules.Skasa, true); // frame 4: current_phase 2, HP LIMIT OFF, skasa_p2.img, Last_Phase2.act
                    }

                    for (int i = 0; i < SkasaPhase2Rules.WaveMs.Length; i++)
                    {
                        if (t >= SkasaPhase2Rules.WaveMs[i] && SkpOnce(2 << i))
                        {
                            Emit("SkasaShiftWave", Boss.Position, i, -1);
                        }
                    }

                    if (t >= SkasaPhase2Rules.ChangeMs)
                    {
                        Emit("SkasaShiftEnd", Boss.Position, DragonFacing, -1);
                        HrEnd();
                    }

                    return;
            }
        }

        void SkpPushStart()
        {
            var g = CurrentDragonGeo;
            float bx = HrPx().x;
            int mask = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id >= SkasaPhase2Rules.PushSlots || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                float px = DragonRules.Px(g, p.Position).x;

                if (px < bx || (px == bx && DragonFacing > 0))
                {
                    mask |= 1 << p.Id;
                }

                mask |= 1 << (p.Id + 16);
            }

            DragonVar[SkasaPhase2Rules.VPushMask] = mask;
        }

        void SkpPush()
        {
            var g = CurrentDragonGeo;
            int mask = DragonVar[SkasaPhase2Rules.VPushMask];

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id >= SkasaPhase2Rules.PushSlots || (mask & (1 << (p.Id + 16))) == 0 || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                float dir = (mask & (1 << p.Id)) != 0 ? -1f : 1f;
                var q = DragonRules.Px(g, p.Position);
                p.Position = DragonRules.Clamp(g, DragonRules.World(g, q.x + dir * SkasaPhase2Rules.PushSpeed * FixedStep, q.y));
            }
        }

        // ============================== proc.act schedule ==============================
        // T13 (Incoming_End) -> B9; called at the incoming hand-over
        void SkasaMainOnIncomingEnd()
        {
            if (DragonVar[SkasaPhase2Rules.V2Pat] == 0)
            {
                DragonVar[SkasaPhase2Rules.V2Pat] = 10; // [create var] 2phase_main_pattern 10
            }

            SkmB9();
        }

        void SkmB9()
        {
            DragonVar[SkasaPhase2Rules.VProc] = SkasaPhase2Rules.PStarted | SkasaPhase2Rules.P7 | SkasaPhase2Rules.P9 | SkasaPhase2Rules.P10 | SkasaPhase2Rules.P11
                | (DragonVar[SkasaPhase2Rules.VProc] & SkasaPhase2Rules.P14);
            DragonVar[SkasaPhase2Rules.VPatTime] = TickIndex;
            DragonVar[SkasaPhase2Rules.VMainState] = 0;
        }

        bool SkmDue(int fromSlot, int ms) => TickIndex >= DragonVar[fromSlot] + DragonRules.Ticks(ms);

        // runs in UpdateDragon after UpdateDragonPhase, before the step
        void UpdateSkasaMain()
        {
            if (BakalDragon != DragonRules.Skasa || CurrentDragonDead || DragonAction == DragonActNone || DragonAction == DragonActIncoming
                || DragonAction == DragonActLast || Boss.Hp <= 0f)
            {
                return;
            }

            int pr = DragonVar[SkasaPhase2Rules.VProc];

            if ((pr & SkasaPhase2Rules.PStarted) == 0)
            {
                return;
            }

            if (DragonVar[SkasaPhase2Rules.VMainState] == 2)
            {
                SkmB9(); // T8
                pr = DragonVar[SkasaPhase2Rules.VProc];
            }

            if (DragonVar[SkasaPhase2Rules.VMainState] == 1)
            {
                pr &= ~SkasaPhase2Rules.P14; // T15
            }

            bool stand = DragonAction == DragonActStay;

            if ((pr & SkasaPhase2Rules.P7) != 0 && stand && SkmDue(SkasaPhase2Rules.VPatTime, SkasaPhase2Rules.MainEveryMs))
            {
                pr = (pr & ~SkasaPhase2Rules.P7) | SkasaPhase2Rules.P14; // B7 / B8
                DragonVar[SkasaPhase2Rules.VProc] = pr;
                DragonVar[SkasaPhase2Rules.VPatStart] = TickIndex;
                SkmStartMain();
                return;
            }

            if ((pr & SkasaPhase2Rules.P14) != 0 && stand && DragonVar[SkasaPhase2Rules.VMainState] == 0
                && SkmDue(SkasaPhase2Rules.VPatStart, SkasaPhase2Rules.RetryMs))
            {
                DragonVar[SkasaPhase2Rules.VPatStart] = TickIndex; // T14 retry
                DragonVar[SkasaPhase2Rules.VProc] = pr;
                SkmStartMain();
                return;
            }

            if ((pr & SkasaPhase2Rules.P11) != 0 && SkmDue(SkasaPhase2Rules.VPatTime, SkasaPhase2Rules.PhoneAfterMs))
            {
                pr &= ~SkasaPhase2Rules.P11;
                SpawnSkasaTelephone();
            }

            if ((pr & SkasaPhase2Rules.P10) != 0 && SkmDue(SkasaPhase2Rules.VPatTime, SkasaPhase2Rules.Action1EndMs))
            {
                pr &= ~SkasaPhase2Rules.P10;
                DragonVar[SkasaPhase2Rules.VAction1] = 0; // B11: AI pattern Action
            }

            if ((pr & SkasaPhase2Rules.P9) != 0 && stand && SkmDue(SkasaPhase2Rules.VPatTime, SkasaPhase2Rules.WeatherAfterMs))
            {
                pr &= ~SkasaPhase2Rules.P9;
                DragonVar[SkasaPhase2Rules.VProc] = pr;
                DragonVar[SkasaPhase2Rules.VAction1] = 1; // B10: AI pattern Action_1
                StartSkasaWeather();
                return;
            }

            DragonVar[SkasaPhase2Rules.VProc] = pr;
        }

        void SkmStartMain()
        {
            if (Boss.Phase >= 2 && DragonVar[SkasaPhase2Rules.V2Pat] == 10)
            {
                StartSkasaMazeDive(); // 2026-12-09 restore round 7: ATTACK 10 2PhaseMain (RaidSimulation.SkasaMaze.cs; was round 5's 10 -> 9 skip)
                return;
            }

            StartSkasaMainDive();
        }

        // ============================== 1PhaseMain ==============================
        void StartSkasaMainDive()
        {
            SkpAct(DragonActSkasaMainDive);
            SkpStoreFrom();
            DragonVar[SkasaPhase2Rules.VMains]++;

            if (Boss.Phase >= 2)
            {
                DragonVar[SkasaPhase2Rules.V2Pat] = 10; // ON SET ACTION: current_phase 2 -> o:2phase_main_pattern 10
            }

            Boss.PatternName = "메인 패턴 · 얼음 추적";
            Emit("SkasaMainDive", Boss.Position, DragonFacing, -1); // NOTICE <7::Skasa_MainPattern1>
        }

        void StepSkasaMainDive()
        {
            int t = DragonSubMs;

            if (t >= SkasaPhase2Rules.DiveStateMs && SkpOnce(1))
            {
                DragonVar[SkasaPhase2Rules.VMainState] = 1; // frame 5: Main_Pattern_State 1
            }

            if (t >= SkasaPhase2Rules.DiveWarnMs && SkpOnce(2))
            {
                Emit("SkasaMainDiveWarn", SkasaRawPoint(SkasaPhase2Rules.DiveWarnX, 0), SkasaPhase2Rules.DiveWarnSize, -1);
            }

            SkpMoveForward(t, SkasaPhase2Rules.DiveMove0, SkasaPhase2Rules.DiveMove1, SkasaPhase2Rules.DiveMovePx);

            if (t >= SkasaPhase2Rules.DiveBox0 && t < SkasaPhase2Rules.DiveBox1)
            {
                DragonBodyBoxes(SkasaPhase2Rules.DiveBoxes, 0, SkasaPhase2Rules.DiveBonus, SkasaHitMainDive);
            }

            if (t >= SkasaPhase2Rules.DiveMs)
            {
                StartSkasaMainTrace();
            }
        }

        void StartSkasaMainTrace()
        {
            SkpAct(DragonActSkasaMainTrace);
            DragonVar[SkasaPhase2Rules.VTrFlags] = 0;
            DragonVar[SkasaPhase2Rules.VPillars] = 0;
            DragonVar[SkasaPhase2Rules.VMoveId] = 0;
            DragonVar[SkasaPhase2Rules.VTraces]++;
            // T7 order: randomRange(7, 9), then randomRangeExcept for the second; the third is the one left
            int a = SrRange(7, 9), b = SrRange(7, 8);

            if (b >= a)
            {
                b++;
            }

            int c = 24 - a - b;
            DragonVar[SkasaPhase2Rules.VPillarOrder] = (a - 7) | ((b - 7) << 2) | ((c - 7) << 4);
            Emit("SkasaMainTrace", Boss.Position, SkasaPhase2Rules.TraceCastMs, -1); // TARGET CASTING 16000 <7::Skasa_Roar>
        }

        void StepSkasaMainTrace()
        {
            int t = DragonSubMs, from = DragonSubTick;

            if (t >= SkasaPhase2Rules.TraceMs)
            {
                StartSkasaMainAttack(); // T1
                return;
            }

            if (DragonWindowCrossed(from, SkasaPhase2Rules.MoveEveryMs))
            {
                SkpPickMoveTarget(); // T2
            }

            SkpMoveTowardTarget();

            if (t < SkasaPhase2Rules.SpawnStopMs) // T4: +10000 -> T3 / T5 / T6 OFF
            {
                if (DragonWindowCrossed(from, SkasaPhase2Rules.FloorEveryMs) && !SkpAnyNear(NabelObjectiveKind.SkasaIceFloor, HrPx(), SkasaPhase2Rules.FloorGapPx, -1))
                {
                    SpawnSkasaIceFloor(Boss.Position); // T3
                }

                if (DragonWindowCrossed(from, SkasaPhase2Rules.IcicleMapEveryMs))
                {
                    SpawnSkasaIcicleMap(); // T5
                }

                if (DragonWindowCrossed(from, SkasaPhase2Rules.IcicleTargetEveryMs))
                {
                    SpawnSkasaIcicleTarget(); // T6
                }
            }

            if (DragonWindowCrossed(from, SkasaPhase2Rules.PillarEveryMs) && DragonVar[SkasaPhase2Rules.VPillars] < SkasaPhase2Rules.Pillars)
            {
                int k = DragonVar[SkasaPhase2Rules.VPillars]++;
                int beh = (DragonVar[SkasaPhase2Rules.VPillarOrder] >> (k * 2)) & 3; // 0..2 = behaviour 7..9
                var g = CurrentDragonGeo;
                float x = SrRange(SkasaPhase2Rules.PillarX[beh * 2], SkasaPhase2Rules.PillarX[beh * 2 + 1]),
                    y = SrRange(SkasaPhase2Rules.PillarY0, SkasaPhase2Rules.PillarY1);
                var o = SpawnDragonObject(NabelObjectiveKind.SkasaIcePillar, DragonRules.World(g, x, y), 1);
                o.State = SkasaPhase2Rules.SStart;
            }
        }

        void SkpPickMoveTarget()
        {
            var g = CurrentDragonGeo;
            var s = HrPx();
            int best = 0;
            float bd = float.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                float d = SkasaRules.Distance(DragonRules.Px(g, p.Position), s);

                if (d > SkasaPhase2Rules.MoveMinPx && d < bd)
                {
                    bd = d;
                    best = p.Id + 1;
                }
            }

            DragonVar[SkasaPhase2Rules.VMoveId] = best;
        }

        void SkpMoveTowardTarget()
        {
            int id = DragonVar[SkasaPhase2Rules.VMoveId] - 1;

            if (id < 0)
            {
                return;
            }

            PlayerState t = null;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == id)
                {
                    t = Players[i];
                    break;
                }
            }

            if (t == null || t.Hp <= 0 || t.Departed || t.RoomId != BossRoom)
            {
                DragonVar[SkasaPhase2Rules.VMoveId] = 0;
                return;
            }

            var g = CurrentDragonGeo;
            var s = HrPx();
            var q = DragonRules.Px(g, t.Position);

            if (SkasaRules.Distance(q, s) <= SkasaPhase2Rules.MoveMinPx)
            {
                return;
            }

            float dx = q.x - s.x, dy = q.y - s.y;
            float sx = Math.Min(Math.Abs(dx), SkasaPhase2Rules.MoveSpeedX * FixedStep) * Math.Sign(dx),
                sy = Math.Min(Math.Abs(dy), SkasaPhase2Rules.MoveSpeedY * FixedStep) * Math.Sign(dy);

            if (Math.Abs(dx) > .5f)
            {
                DragonFacing = dx > 0 ? 1 : -1;
            }

            HrSetPx(s.x + sx, s.y + sy, true);
        }

        void StartSkasaMainAttack()
        {
            SkpAct(DragonActSkasaMainAttack);
            DragonVar[SkasaPhase2Rules.VMoveId] = 0;
            SkpFaceCentre();
            SkpStoreFrom();
            SkpEndObjects(NabelObjectiveKind.SkasaIceFloor);
            Emit("SkasaMainAttack", Boss.Position, SkasaPhase2Rules.AttackWarnSize, -1);
        }

        void StepSkasaMainAttack()
        {
            int t = DragonSubMs;

            if (t >= SkasaPhase2Rules.AttackHit0 && t < SkasaPhase2Rules.AttackHit1)
            {
                var g = CurrentDragonGeo;
                var c = HrPx();

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];
                    int bit = 1 << p.Id;

                    if ((DragonVar[SkasaPhase2Rules.VHitMask] & bit) != 0 || !CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= SkasaPhase2Rules.AttackZ)
                    {
                        continue;
                    }

                    if (SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SkasaPhase2Rules.AttackRange)
                    {
                        DragonVar[SkasaPhase2Rules.VHitMask] |= bit;
                        DragonHit(p, SkasaPhase2Rules.AttackBonus, SkasaHitMainAttack, DragonActSkasaMainAttack);
                    }
                }
            }

            SkpMoveForward(t, SkasaPhase2Rules.AttackMove0, SkasaPhase2Rules.AttackMove1, SkasaPhase2Rules.AttackJumpPx);

            if (t >= SkasaPhase2Rules.AttackMs)
            {
                SkpAct(DragonActSkasaMainRoar);
                DragonVar[SkasaPhase2Rules.VRoars]++;
                DragonVar[SkasaPhase2Rules.VBatches] = 0;
                Emit("SkasaMainRoar", Boss.Position, DragonFacing, -1);
            }
        }

        void StepSkasaMainRoar()
        {
            int t = DragonSubMs;

            while (DragonVar[SkasaPhase2Rules.VBatches] < SkasaPhase2Rules.RoarBatches
                && t >= SkasaPhase2Rules.RoarBatch0 + DragonVar[SkasaPhase2Rules.VBatches] * SkasaPhase2Rules.RoarBatchEveryMs)
            {
                DragonVar[SkasaPhase2Rules.VBatches]++;
                SkpRoarBatch();
            }

            if (t >= SkasaPhase2Rules.RoarFinishNoticeMs && SkpOnce(1))
            {
                Emit("SkasaMainFinishNotice", Boss.Position, 0, -1); // <7::Skasa_MainPattern1Finish>
            }

            if (t >= SkasaPhase2Rules.RoarBlizzardMs && SkpOnce(2))
            {
                var o = SpawnDragonObject(NabelObjectiveKind.SkasaBlizzard, DragonRules.World(CurrentDragonGeo, SkpCx, SkpCy), DragonFacing);
                o.State = 0;
            }

            if (t >= SkasaPhase2Rules.RoarEndMs)
            {
                DragonVar[SkasaPhase2Rules.VBatches] = 0;
                DragonVar[SkasaPhase2Rules.VMainState] = 2; // frame 37: Main_Pattern_State 2, custom 21
                StartSkasaGroggy();
            }
        }

        void SkpRoarBatch()
        {
            var g = CurrentDragonGeo;
            int cx = (int)SkpCx;

            for (int k = 0; k < 12; k++)
            {
                bool right = k >= 6, low = (k / 3) % 2 == 1;
                float x = right ? SrRange(cx - 20, cx * 2 - 20) : SrRange(20, cx - 20);
                float y = low ? SrRange(300, 450) : SrRange(150, 300);
                var at = DragonRules.World(g, x, y);
                int near = 0;

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var e = EldirObjects[i];

                    if (e.Active && e.Kind == NabelObjectiveKind.SkasaIceBombWarn && e.Variant == 0
                        && SkasaRules.Distance(DragonRules.Px(g, e.Position), new Vector2(x, y)) < SkasaRestoreRules.WarnDedupe)
                    {
                        near++;
                    }
                }

                if (near > SkasaPhase2Rules.WarnDedupeCount)
                {
                    continue; // ON SET ACTION: more than one 109086933 within 200 -> DESTROY
                }

                var o = SpawnDragonObject(NabelObjectiveKind.SkasaIceBombWarn, at, DragonFacing);
                o.State = 0;
                o.Variant = 1; // skasawarningpassive_2_2 -> skasaicebombpassive_2 (no attack info)
            }
        }

        void StartSkasaGroggy()
        {
            SkpAct(DragonActSkasaGroggy);
            DragonVar[SkasaPhase2Rules.VGroggys]++;
            DragonVulnUntil = TickIndex + DragonRules.Ticks(SkasaPhase2Rules.GroggyMs); // APPENDAGE 10000 damage reduce -30 %
            Boss.PatternName = "그로기 · 공격 기회";
            Emit("SkasaGroggy", Boss.Position, SkasaPhase2Rules.GroggyMs, -1); // NOTICE <7::Skasa_Groggy>, TARGET CASTING 10000
        }

        void StepSkasaGroggy()
        {
            if (DragonSubMs >= SkasaPhase2Rules.GroggyMs)
            {
                DragonVar[SkasaPhase2Rules.VMainState] = 2; // NEXT BEHAVIOR: Main_Pattern_State 2, SET STAND ACTION
                HrEnd();
            }
        }

        // ============================== WeatherChange ==============================
        void StartSkasaWeather()
        {
            SkpAct(DragonActSkasaWeather);
            DragonVar[SkasaPhase2Rules.VWeathers]++;
            Emit("SkasaWeather", Boss.Position, DragonFacing, -1); // NOTICE <7::Skasa_SnowNotice>, Sara <8::Bakal_SaraSkasaHint2>
        }

        void StepSkasaWeather()
        {
            int t = DragonSubMs;

            if (t >= SkasaPhase2Rules.SnowAtMs && SkpOnce(1))
            {
                var o = SpawnDragonObject(NabelObjectiveKind.SkasaSnowfall, DragonRules.World(CurrentDragonGeo, SkpCx, SkpCy), 1);
                o.State = SkasaPhase2Rules.SStart;
                o.Variant = Boss.Phase >= 2 ? 2 : 1; // ARG VAR o:current_phase
            }

            if (t >= SkasaPhase2Rules.WeatherMs)
            {
                HrEnd();
            }
        }

        // ============================== objects ==============================
        void SpawnSkasaIceFloor(Vector2 at)
        {
            var o = SpawnDragonObject(NabelObjectiveKind.SkasaIceFloor, at, 1);
            o.State = SkasaPhase2Rules.SStart;
            o.Counter = 0;
        }

        void SpawnSkasaIcicle(float x, float y)
        {
            var g = CurrentDragonGeo;
            var o = SpawnDragonObject(NabelObjectiveKind.SkasaIcicle, DragonRules.World(g, x + SkasaPhase2Rules.IcicleDx, y), 1);
            o.Anchor = DragonRules.World(g, x, y); // the spawn point (z 1500)
            o.State = 0;
            o.Counter = 0;
        }

        void SpawnSkasaIcicleMap()
        {
            float x = SrRange(SkasaPhase2Rules.IcicleMapX0, SkasaPhase2Rules.IcicleMapX1), y = SrRange(SkasaPhase2Rules.IcicleMapY0, SkasaPhase2Rules.IcicleMapY1);
            SpawnSkasaIcicle(x, y);
        }

        void SpawnSkasaIcicleTarget()
        {
            int n = 0;
            int[] pool = new int[Players.Count];

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                {
                    pool[n++] = i;
                }
            }

            if (n == 0)
            {
                return;
            }

            var t = Players[pool[(int)(NextRandom() % (uint)n)]];
            var q = DragonRules.Px(CurrentDragonGeo, t.Position);
            float dx = SrRange(SkasaPhase2Rules.IcicleTgtX0, SkasaPhase2Rules.IcicleTgtX1), dy = SrRange(-SkasaPhase2Rules.IcicleTgtY, SkasaPhase2Rules.IcicleTgtY);
            SpawnSkasaIcicle(q.x + dx, q.y + dy);
        }

        void SpawnSkasaTelephone()
        {
            var g = CurrentDragonGeo;
            float x = SrRange(SkasaPhase2Rules.PhoneX0, SkasaPhase2Rules.PhoneX1), y = SrRange(SkasaPhase2Rules.PhoneY0, SkasaPhase2Rules.PhoneY1);
            var o = SpawnDragonObject(NabelObjectiveKind.SkasaTelephone, DragonRules.World(g, x, y), 1);
            o.State = 0;
            DragonVar[SkasaPhase2Rules.VPhones]++;
            Emit("SkasaTelephone", o.Position, 0, -1);
            Emit("SkasaSaraHint", o.Position, 1, -1); // T18 <8::Bakal_SaraSkasaHint> LIFE TIME 5500
        }

        bool SkpAnyNear(NabelObjectiveKind kind, Vector2 px, float range, int state)
        {
            var g = CurrentDragonGeo;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var e = EldirObjects[i];

                if (e.Active && e.Kind == kind && (state < 0 || e.State == state) && SkasaRules.Distance(DragonRules.Px(g, e.Position), px) < range)
                {
                    return true;
                }
            }

            return false;
        }

        // SET CUSTOM ACTION 1 (End) on every object of a kind
        void SkpEndObjects(NabelObjectiveKind kind)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind && o.State != SkasaPhase2Rules.SEnd)
                {
                    o.State = SkasaPhase2Rules.SEnd;
                    o.StateStartTick = TickIndex;
                }
            }
        }

        void SkpState(NabelObjective o, int s)
        {
            o.State = s;
            o.StateStartTick = TickIndex;
            o.Counter = 0;
        }

        // the main acts' steps (UpdateDragonStep, after the switch)
        bool StepSkasaPhase2()
        {
            switch (DragonAction)
            {
                case DragonActSkasaMainDive:
                    StepSkasaMainDive();
                    return true;
                case DragonActSkasaMainTrace:
                    StepSkasaMainTrace();
                    return true;
                case DragonActSkasaMainAttack:
                    StepSkasaMainAttack();
                    return true;
                case DragonActSkasaMainRoar:
                    StepSkasaMainRoar();
                    return true;
                case DragonActSkasaWeather:
                    StepSkasaWeather();
                    return true;
                case DragonActSkasaGroggy:
                    StepSkasaGroggy();
                    return true;
            }

            return false;
        }

        void UpdateSkasaPhase2Objects()
        {
            if (BakalDragon != DragonRules.Skasa)
            {
                return;
            }

            var g = CurrentDragonGeo;
            bool dead = false;
            int n = EldirObjects.Count; // objects spawned this pass start next tick

            for (int i = 0; i < n; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !SkasaPhase2Kind(o.Kind))
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.StateStartTick);
                var c = DragonRules.Px(g, o.Position);

                switch (o.Kind)
                {
                    case NabelObjectiveKind.SkasaIceFloor:
                        if (o.State == SkasaPhase2Rules.SStart)
                        {
                            if (ms >= SkasaPhase2Rules.FloorStartMs)
                            {
                                SkpState(o, SkasaPhase2Rules.SLoop);
                            }
                        }
                        else if (o.State == SkasaPhase2Rules.SLoop)
                        {
                            if (DragonWindowCrossed(o.StateStartTick, SkasaPhase2Rules.FloorResetMs))
                            {
                                o.Counter = 0; // CHECK TIME 500 ATTACKRECT RESET
                            }

                            for (int k = 0; k < Players.Count; k++)
                            {
                                var p = Players[k];
                                int bit = 1 << p.Id;

                                if ((o.Counter & bit) != 0 || !CanBeHit(p) || !DragonBoxTouches(p, c, 1, SkasaPhase2Rules.FloorBox, -1))
                                {
                                    continue;
                                }

                                o.Counter |= bit;
                                DragonHit(p, SkasaPhase2Rules.FloorBonus, SkasaHitIceFloor, o.Id);
                            }

                            if (ms >= SkasaPhase2Rules.FloorLoopMs)
                            {
                                SkpState(o, SkasaPhase2Rules.SEnd);
                            }
                        }
                        else if (ms >= SkasaPhase2Rules.FloorEndMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaIcicle:
                        if (o.State == 0)
                        {
                            if (ms >= SkasaPhase2Rules.IcicleFallMs)
                            {
                                SkpState(o, 1); // ZPOS <= 0 -> Exp
                                ms = 0;
                            }
                            else
                            {
                                break;
                            }
                        }

                        if (ms < SkasaPhase2Rules.IcicleHitMs)
                        {
                            for (int k = 0; k < Players.Count; k++)
                            {
                                var p = Players[k];
                                int bit = 1 << p.Id;

                                if ((o.Counter & bit) != 0 || !CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= SkasaPhase2Rules.IcicleZMax)
                                {
                                    continue;
                                }

                                if (SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SkasaPhase2Rules.IcicleRange)
                                {
                                    o.Counter |= bit;
                                    DragonHit(p, SkasaPhase2Rules.IcicleBonus, SkasaHitIcicle, o.Id);
                                }
                            }
                        }

                        if (ms >= SkasaPhase2Rules.IcicleLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaIcePillar:
                        if (o.State == SkasaPhase2Rules.SStart)
                        {
                            if (ms >= SkasaPhase2Rules.PillarStartMs)
                            {
                                SkpState(o, SkasaPhase2Rules.SLoop);
                            }
                        }
                        else if (o.State == SkasaPhase2Rules.SLoop)
                        {
                            if (ms >= SkasaPhase2Rules.PillarLoopMs || SkpAnyNear(NabelObjectiveKind.SkasaIceFloor, c, SkasaPhase2Rules.PillarFloorGap, SkasaPhase2Rules.SLoop))
                            {
                                SkpState(o, SkasaPhase2Rules.SEnd);
                            }
                        }
                        else if (ms >= SkasaPhase2Rules.PillarEndMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaBlizzard:
                        if (ms >= SkasaPhase2Rules.BlizzardLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaSnowfall:
                        if (o.State == SkasaPhase2Rules.SStart)
                        {
                            if (ms >= SkasaPhase2Rules.SnowStartMs)
                            {
                                SkpState(o, SkasaPhase2Rules.SLoop);
                                Emit("SkasaSnowCast", o.Position, SkasaPhase2Rules.SnowLoopMs, -1); // TARGET CASTING 15000 <7::Skasa_Snow>
                            }
                        }
                        else if (o.State == SkasaPhase2Rules.SLoop)
                        {
                            if (o.Variant == 2)
                            {
                                if (DragonWindowCrossed(o.StateStartTick, SkasaPhase2Rules.SnowIcicleMapEveryMs))
                                {
                                    SpawnSkasaIcicleMap();
                                }

                                if (DragonWindowCrossed(o.StateStartTick, SkasaPhase2Rules.SnowIcicleTargetEveryMs))
                                {
                                    SpawnSkasaIcicleTarget();
                                }
                            }

                            if (ms >= SkasaPhase2Rules.SnowLoopMs)
                            {
                                SkpState(o, SkasaPhase2Rules.SEnd);
                            }
                        }
                        else if (ms >= SkasaPhase2Rules.SnowEndMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaTelephone:
                        if (o.State == 0)
                        {
                            if (ms >= SkasaPhase2Rules.PhoneFallMs)
                            {
                                SkpState(o, 1); // landed: Telephone
                            }

                            break;
                        }

                        PlayerState best = null;
                        float bd = SkasaPhase2Rules.PhonePickRange;

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];

                            if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || p.JumpHeight * DragonRules.HeightPx >= SkasaPhase2Rules.PhonePickZ)
                            {
                                continue;
                            }

                            float d = SkasaRules.Distance(DragonRules.Px(g, p.Position), c);

                            if (d < bd)
                            {
                                bd = d;
                                best = p;
                            }
                        }

                        if (best != null)
                        {
                            o.Active = false; // SKASA TELEPHONE APPENDAGE (not applied, header) -> picked up
                            dead = true;
                            Emit("SkasaTelephonePick", o.Position, 0, best.Id);
                        }

                        break;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && SkasaPhase2Kind(o.Kind));
            }
        }
    }
}
