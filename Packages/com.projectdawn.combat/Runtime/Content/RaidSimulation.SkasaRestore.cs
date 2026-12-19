#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 1 (Research/bakal-dragons-restore-20261209/INVENTORY.md 1-1 / 1-2, report R1-SKASA.md): the missing
    //  ORIGINAL phase-1 attacks of 냉룡 스카사 that default.ai pattern Action already picks -- 3 Breath, 4 Roar, 5 IceBoom, 12 BreathExp. Until this
    //  round ThinkSkasa handed those picks to the dive rule (TryStartSkasaDive). 8 DiveBreath stays on that fallback (not built this round).
    //  Server-authoritative, 60 Hz, deterministic (server RNG only). State: DragonVar slots 18..27 (BakalVarietyRules.VLen 24 -> 32; checkpointed,
    //  deep-copied in Clone, DawnRaidTransport copies it in place) + EldirObjects of the new NabelObjectiveKinds below. Damage = DragonEngineBonus(.atk
    //  [damage bonus]) through DragonHit (round 24 rule). Freeze stack ([skasa freeze stack]) and the .atk [active status] freeze are NOT applied
    //  (freeze stack excluded, user decision BAKAL-VARIETY round 1; the other Skasa objects do not apply statuses either).
    //  Research/bakal-skasa-impl-20261120/cache.pkl); skasa.mob [attack action] / [etc action] / [etc attack info ex] / [cooltime] / [init cooltime];
    //  dumps Research/bakal-dragons-restore-20261209/r1/*.txt.
    //  skasa.mob [cooltime] / [init cooltime] (ms): 3 = 15000 / 5000, 4 = 30000 / 5000, 5 = 20000 / 10000, 12 = 30000 / 15000.
    //
    //  * 3 Breath: Attack_03_Breath_00_Jump.act = the WingAttack jump (Attack11_Body.ani 13 frames 1970 ms; frame 0 trigger without DO BEHAVIOR ->
    //    its box warning is never made; frames 4..7 (660..1340 ms) INTERPOLATION MOVE TARGET OFFSET -700 0 100 PARABOLA = 700 px BACK; frame 12
    //    SET CUSTOM ACTION 2 END -> the clip's end, the round-1 reading) -> etc 2 Attack_03_Breath_01_Attack.act (Attack03_Body.ani 14 frames 4050
    //    ms): frame 0 SIMPLE WARNING BOX (200, 0) 1000 x 500 TIME 1450 POST 50 + RightWind_00 / _03 (BOTTOM, (500, -+1)); frames 7..11 (2000 / 2200 /
    //    2400 / 2600 / 2800 ms) three icefog 109086903 each at PARENT (300|500|700, 200), (400|600|800, 100), (500|700|900, 0), (600|800|1000, -100),
    //    (500|700|900, -200); body [ATTACK BOX] frames 8..11 with [ATTACKRECT] RESET at frames 9 / 10 / 11 (one hit per player per frame) and
    //    [etc attack info ex] slot 2 = Default.atk Attack_03 ([damage bonus] 0).
    //    icefog.obj: IceFog_Start (IceBoomFloor_Big_Start.ani 3 x 60 ms; frame 2 SET CUSTOM ACTION 0 = at 120 ms) -> IceFog.act (IceBoomFloor_Big.ani
    //    16 x 60 ms loop, [ATTACK BOX] -170 -51 -12 330 94 36 on every frame; CHECK TIME 300 [ATTACKRECT] RESET; dimValue(time) + 5000 -> End)
    //    -> IceFog_End (IceBoomFloor_Big_End.ani, frame 7 = 420 ms DESTROY). IceFog.atk [damage bonus] -50 (freeze 30 % 1000 ms not applied).
    //    미확인 / NOT APPLIED: frame 0 [PULL APPENDAGE] SPEED -20 0 VALIDTIME 500 on [WHICH PLAYER] (unit and direction of the pull unproven).
    //  * 4 Roar: Attack_04_Roar_00_Start.act (Attack8_SmapleBody.ani 4 frames 860 ms; frame 3 SET CUSTOM ACTION 3 END -> 860) -> etc 3
    //    Attack_04_Roar_01_Loop.act (looping 480 ms body): ON SET ACTION + CHECK TIME EX 1500 REPEAT 4 (fires at 1500 / 3000 / 4500 / 6000 ms):
    //    phase 1 (o:current_phase == 1; phase 2 is not built) one icewavecreator 109086894 -- facing right: MAP (0, legacyRandom(200, 400)) FIX RIGHT,
    //    facing left: MAP (1560, legacyRandom(200, 400)) FIX LEFT; CHECK TIME 8000 -> etc 4 Attack_04_Roar_02_End.act (440 ms) -> stand.
    //    icewavecreator.act: ON SET ACTION WHICH PASSIVE IS INDEX 109086896 (icewavedummypos; proc.act creates it at MAP (mapCenterX(), 300) when
    //    none exists) -> INTERPOLATION MOVE TARGET to it + OFFSET 780 legacyRandom(-225, 225) (USE MY DIRECTION BASE), TIME 2000 (UNIFORM);
    //    empty.ani 2 x 150 ms loop: frame 0 icewave 109086895 at PARENT (legacyRandom(-100, 100), legacyRandom(-80, 0)), frame 1 at
    //    (legacyRandom(-100, 100), legacyRandom(0, 80)); CHECK TIME 2500 DESTROY -> 17 icewaves per creator.
    //    icewave.obj: IceWave_Warning (SIMPLE WARNING circle 190 TIME 950 POST 50 + IceBoomFloor.ani; CHECK TIME 1000 -> IceWave.act) -> IceBoom_00.ani
    //    8 frames: [ATTACK BOX] frames 1..3 (50..830 ms) -63 -25 -17 137 50 137, frame 7 (1530 ms) DESTROY; IceWave.atk [damage bonus] 50.
    //  * 5 IceBoom: Attack_05_IceBoom.act (SkasaIceBombCasting_Body.ani 14 x 120 ms = 1680): frame 5 (600 ms) phase 1 [GET TARGET RANDOM] 2 players ->
    //    iceboom 109086906 at each TARGET, FOLLOWING TARGET 1 1 0; frame 13 SET CUSTOM ACTION 23 END -> etc 23 Attack_05_IceBoom_01_Exp.act
    //    (Attack23_Body.ani 30 x 120 = 3600 ms): CHECK TIME EX 200 REPEAT 7 -> three skasawarningpassive_2 109086933 at MAP (rr(20, mapCenterX() * 2 -
    //    20), rr(150, mapCenterY() * 2 - 20)) per fire (200 .. 1400 ms).
    //    iceboom.obj: IceBoom_Start (SkasaIceBombStart_00.ani 13 x 60; frame 12 SET CUSTOM ACTION 0 = 720 ms) -> IceBoom_Loop (SIMPLE WARNING 500
    //    BLUE following, TIME 2900 POST 100; dimValue(time) + 3000 -> etc 1) -> IceBoom_Explosion (Front00.ani 17 x 60): IS IN FRAME 3 (180..240 ms)
    //    WHICH PLAYER NOT IS MOVE PARENT, [DISTANCE] < 250, ZPOS < 300, IS LAST ATTACKSUCCESS 0 -> hit (IceBoom.atk [damage bonus] 350); frame 16
    //    (960 ms) DESTROY. READING: the bomb's move parent = the followed target -> the carrier itself is not hit (only the players near it).
    //    skasawarningpassive_2.obj (Skasa_Warning_Passive_2.act, Skasa_Warning_Passive_0.ani 34 x 100 = 3400 ms, destroyed at the animation's end):
    //    ON SET ACTION another 109086933 at [DISTANCE] < 200 -> DESTROY (the new one is not made); frame 1 SIMPLE WARNING circle 450 TIME 1400 POST
    //    100; frame 16 (1600 ms) skasaicebombpassive_0 109086932 at its position. Ice_Bomb.act (IceGlacierBoom_15.ani 7 frames): IS IN FRAME 1
    //    (60..120 ms) WHICH ENEMY [DISTANCE] < 223 (no height check), IS LAST ATTACKSUCCESS 0 -> hit (Ice_Bomb_0.atk [damage bonus] 200); frame 6
    //    (1430 ms) DESTROY.
    //  * 12 BreathExp: Attack_12_BreathExp_00_Jump.act (Attack11_Body.ani 17 frames 2360 ms): frame 4 [WHICH] TARGET -> CHECKUP OBJECT 1 =
    //    INTERPOLATION MOVE TARGET frames 4..7 (610..1290 ms) OFFSET 700 0 200 PARABOLA USE MY DIRECTION BASE -> READING (the icewavecreator
    //    pattern above): Skasa lands 700 px past the target (the target's point at 610 ms, clamped to the map; z 200 drawn only); ON REMOVE ACTION
    //    SET FIX DIRECTION to the other side (turn); frame 16 SET CUSTOM ACTION 22 END -> etc 22 Attack_12_BreathExp_01_Attack.act (Attack03_Body.ani
    //    25 frames 6250 ms, no [ATTACK BOX]): frame 0 SIMPLE WARNING BOX (200, 0) 1300 x 500 TIME 1950 POST 50; frames 6..15 / 17..21 (1800 +
    //    200 k ms) one skasatargetpassive_5_move 109086925 each at POS (0|100|200|100|0|0|100|200|100|0|0|100|200|100|0, 200|100|0|-100|-200|-200|..).
    //    109086925: Etc_Skasa_Target_Passive_5_Move.act -- SET SPEED X AXIS 1500 (forward); CHECK TIME 170 one 109086926 at (0, legacyRandom(-10,
    //    10)) while trigger 3 is on (CHECK TIME EX 1000 REPEAT 1 turns it off -> 5 marks); CHECK TIME EX 1400 REPEAT 1 DESTROY.
    //    109086926 (skasatargetpassive_10.obj): Skasa_Target_Passive_10.act frame 1 (100 ms) SET CUSTOM ACTION 0 -> Etc_Skasa_Target_Passive_Exp_10.act
    //    (BigIceCrackExp_28_Damage.ani 20 frames 1540 ms, [ATTACK BOX] frames 0..2 (0..180 ms) -280 -20 0 560 40 290 | -100 -80 0 200 160 290 |
    //    -200 -60 0 400 120 290, ON END ANIMATION DESTROY); Etc_Skasa_Target_Passive_10.atk [damage bonus] 150; SET DIRECTION RANDOM (server RNG).
    //    NOT DRAWN (labelled): frame 0 FLASH SCREEN (TIME VALUE 4000 2500 2000, black 200 -- the meaning of the three times is 미확인), the CHECK TIME
    //    EX 1100 REPEAT 2 Sub_Attack03_02 animation object at TARGET.
    // PROJECT RULES (minimal readings, marked 프로젝트 해석 where the data does not prove them):
    //  * [CHECK TIME] N = elapsed > N, [CHECK TIME EX] N = elapsed >= N (RaidSimulation.Anima2Low.cs ENGINE-Q6-GEOM 4); REPEAT counts the fires.
    //  * SET CUSTOM ACTION without END at frame n = at frame n's start; with END = at the clip's end (round-1 reading).
    //  * SET SPEED X AXIS 1500 = 1500 map px per second forward (engine unit 미확인, the Skasa_Move SET X SPEED reading).
    //  * mapCenterX() = map width / 2, mapCenterY() = the walkable band's centre (DragonGeo.CentreY; HismarRoarCenter's reading) -- 미확인.
    //  * legacyRandom(a, b) / rr(a, b) = a + NextRandom() % (b - a + 1) (ends included, 미확인 -- the existing SpawnSkasaBoom reading).
    //  * passive objects are NOT clamped to the walkable map (the original places them by offset; the ones off the band reach nobody).
    public static class SkasaRestoreRules
    {
        // DragonVar slots (BakalVarietyRules.VLen = 32)
        public const int VRoarReady = 18,
            VIceBoomReady = 19,
            VBreathExpReady = 20,
            VBreaths = 21,
            VRoars = 22,
            VIceBooms = 23,
            VBreathExps = 24,
            VMade2 = 25,
            VTarget0 = 26,
            VTarget1 = 27;
        // dragon actions (DragonAction values; DragonSub = the sub-act)
        public const int ActBreath = 25, ActRoar = 26, ActIceBoom = 27, ActBreathExp = 28;
        // ---- cooltimes (skasa.mob) ----
        public const int BreathCoolMs = 15000, RoarCoolMs = 30000, RoarInitMs = 5000, IceBoomCoolMs = 20000, IceBoomInitMs = 10000, BreathExpCoolMs = 30000, BreathExpInitMs = 15000;
        // ---- 3 Breath ----
        public const int BreathAttackMs = 4050, BreathWarnTimeMs = 1450, BreathWarnPostMs = 50;
        public const float BreathWarnX = 200f, BreathWarnW = 1000f, BreathWarnH = 500f, BreathBonus = 0f;
        public static readonly int[] BreathBoxMs = { 2200, 2400, 2600, 2800, 3000 }; // frames 8..11 (RESET at 9 / 10 / 11)
        public static readonly short[][] BreathBoxes =
        {
            new short[] { 347, -12, -28, 293, 139, 138 },
            new short[] { 347, -68, -28, 466, 195, 138 },
            new short[] { 421, -68, -28, 477, 195, 138 },
            new short[] { 512, -131, -28, 516, 258, 138 }
        };
        public static readonly int[] FogAtMs = { 2000, 2200, 2400, 2600, 2800 };
        public static readonly short[] FogX = { 300, 500, 700, 400, 600, 800, 500, 700, 900, 600, 800, 1000, 500, 700, 900 }, FogY = { 200, 100, 0, -100, -200 };
        public const int FogStartMs = 120, FogLoopMs = 5000, FogEndMs = 420, FogResetMs = 300;
        public const float FogBonus = -50f;
        public static readonly short[] FogBox = { -170, -51, -12, 330, 94, 36 };
        // ---- 4 Roar ----
        public const int RoarStartMs = 860, RoarLoopMs = 8000, RoarEndMs = 440;
        public static readonly int[] RoarCreatorMs = { 0, 1500, 3000, 4500, 6000 };
        public const float CreatorLeftX = 0f, CreatorRightX = 1560f, CreatorY0 = 200f, CreatorY1 = 400f, DummyY = 300f, CreatorOffsetX = 780f, CreatorOffsetY = 225f;
        public const int CreatorMoveMs = 2000, CreatorLifeMs = 2500, CreatorEveryMs = 150;
        public const float WaveJitterX = 100f, WaveJitterY = 80f;
        public const int WaveWarnMs = 1000, WaveWarnSize = 190, WaveWarnTimeMs = 950, WaveWarnPostMs = 50, WaveHit0 = 50, WaveHit1 = 830, WaveLifeMs = 1530;
        public const float WaveBonus = 50f;
        public static readonly short[] WaveBox = { -63, -25, -17, 137, 50, 137 };
        // ---- 5 IceBoom ----
        public const int CastMs = 1680, CastTargetMs = 600, CastTargets = 2, ExpMs = 3600, ExpEveryMs = 200, ExpRepeat = 7, ExpPerFire = 3;
        public const int BombStartMs = 720, BombLoopMs = 3000, BombHit0 = 180, BombHit1 = 240, BombLifeMs = 960, BombWarnSize = 500, BombWarnTimeMs = 2900, BombWarnPostMs = 100;
        public const float BombRange = 250f, BombZ = 300f, BombBonus = 350f;
        public const float GlacierX0 = 20f, GlacierY0 = 150f, GlacierEdge = 20f, WarnDedupe = 200f;
        public const int WarnCircleAtMs = 100, WarnCircleSize = 450, WarnCircleTimeMs = 1400, WarnCirclePostMs = 100, GlacierAtMs = 1600, WarnLifeMs = 3400;
        public const int GlacierHit0 = 60, GlacierHit1 = 120, GlacierLifeMs = 1430;
        public const float GlacierRange = 223f, GlacierBonus = 200f;
        // ---- 12 BreathExp ----
        public const int BxJumpMs = 2360, BxMove0 = 610, BxMove1 = 1290, BxAttackMs = 6250, BxWarnTimeMs = 1950, BxWarnPostMs = 50;
        public const float BxJumpPx = 700f, BxJumpZ = 200f, BxWarnX = 200f, BxWarnW = 1300f, BxWarnH = 500f;
        public static readonly int[] MoverMs = { 1800, 2000, 2200, 2400, 2600, 2800, 3000, 3200, 3400, 3600, 4000, 4200, 4400, 4600, 4800 };
        public static readonly short[] MoverX = { 0, 100, 200, 100, 0, 0, 100, 200, 100, 0, 0, 100, 200, 100, 0 },
            MoverY = { 200, 100, 0, -100, -200, -200, -100, 0, 100, 200, 200, 100, 0, -100, -200 };
        public const float MoverSpeed = 1500f, MarkJitterY = 10f, MarkBonus = 150f;
        public const int MarkEveryMs = 170, MarkStopMs = 1000, MoverLifeMs = 1400, MarkExpAtMs = 100, MarkHitMs = 180, MarkExpLifeMs = 1540;
        public static readonly short[] MarkBoxes = { -280, -20, 0, 560, 40, 290, -100, -80, 0, 200, 160, 290, -200, -60, 0, 400, 120, 290 };
        public const int SubJump = 0, SubAttack = 1, SubStart = 0, SubLoop = 1, SubEnd = 2, SubCast = 0, SubExp = 1;
    }

    public partial class RaidSimulation
    {
        public const int DragonActSkasaBreath = SkasaRestoreRules.ActBreath,
            DragonActSkasaRoar = SkasaRestoreRules.ActRoar,
            DragonActSkasaIceBoom = SkasaRestoreRules.ActIceBoom,
            DragonActSkasaBreathExp = SkasaRestoreRules.ActBreathExp;
        public const string SkasaHitBreath = "SkasaBreathHit",
            SkasaHitIceFog = "SkasaIceFogHit",
            SkasaHitIceWave = "SkasaIceWaveHit",
            SkasaHitIceBomb = "SkasaIceBombHit",
            SkasaHitGlacier = "SkasaGlacierHit",
            SkasaHitBreathMark = "SkasaBreathExpHit";

        public static bool SkasaRestoreKind(NabelObjectiveKind k) => k == NabelObjectiveKind.SkasaIceFog
            || k == NabelObjectiveKind.SkasaIceWaveCreator
            || k == NabelObjectiveKind.SkasaIceWave
            || k == NabelObjectiveKind.SkasaIceBomb
            || k == NabelObjectiveKind.SkasaIceBombWarn
            || k == NabelObjectiveKind.SkasaIceGlacier
            || k == NabelObjectiveKind.SkasaBreathMover
            || k == NabelObjectiveKind.SkasaBreathMark;

        // [init cooltime]s (called from BakalVarietyInitCooltimes at the incoming); Breath's own init stays in VSkBreathReady (round 1)
        void SkasaRestoreInitCooltimes()
        {
            DvCool(SkasaRestoreRules.VRoarReady, SkasaRestoreRules.RoarInitMs);
            DvCool(SkasaRestoreRules.VIceBoomReady, SkasaRestoreRules.IceBoomInitMs);
            DvCool(SkasaRestoreRules.VBreathExpReady, SkasaRestoreRules.BreathExpInitMs);
        }

        // a point relative to the dragon's feet (x forward by facing, y down in map px), NOT clamped (passive objects keep their offsets)
        Vector2 SkasaRawPoint(float px, float py) => Boss.Position + new Vector2(DragonFacing * px / DragonRules.PxX, -py / DragonRules.PxY);

        static float SrFrac(int ms, int t0, int t1) => t1 <= t0 ? 1f : Math.Max(0f, Math.Min(1f, (ms - t0) / (float)(t1 - t0)));

        int SrRange(int a, int b) => a + (int)(NextRandom() % (uint)(b - a + 1)); // legacyRandom / rr: ends included (미확인)

        // =========================== 3 Breath ===========================
        void StartSkasaBreath()
        {
            SetDragonAction(DragonActSkasaBreath);
            SetDragonSub(SkasaRestoreRules.SubJump);
            SetDvFrom();
            DvCool(BakalVarietyRules.VSkBreathReady, SkasaRestoreRules.BreathCoolMs);
            DragonVar[SkasaRestoreRules.VBreaths]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("SkasaBreathJump", Boss.Position, DragonFacing, -1);
        }

        void StepSkasaBreath()
        {
            int t = DragonSubMs;

            if (DragonSub == SkasaRestoreRules.SubJump)
            {
                if (t >= BakalVarietyRules.WingJump0)
                {
                    DvMoveX(SrFrac(t, BakalVarietyRules.WingJump0, BakalVarietyRules.WingJump1), DragonFacing * BakalVarietyRules.WingJumpPx);
                }

                if (t >= BakalVarietyRules.WingJumpMs)
                {
                    SetDragonSub(SkasaRestoreRules.SubAttack);
                    DragonBodyHits = 0;
                    DragonVar[BakalVarietyRules.VMade] = 0;
                    Emit("SkasaBreath", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            // body [ATTACK BOX] frames 8..11, [ATTACKRECT] RESET at 9 / 10 / 11 -> one segment per frame
            for (int f = 0; f < 4; f++)
            {
                if (t >= SkasaRestoreRules.BreathBoxMs[f] && t < SkasaRestoreRules.BreathBoxMs[f + 1])
                {
                    DragonBodyBoxes(SkasaRestoreRules.BreathBoxes[f], f, SkasaRestoreRules.BreathBonus, SkasaHitBreath);
                }
            }

            // frames 7..11: three icefog each (VMade = waves made)
            while (DragonVar[BakalVarietyRules.VMade] < SkasaRestoreRules.FogAtMs.Length && t >= SkasaRestoreRules.FogAtMs[DragonVar[BakalVarietyRules.VMade]])
            {
                int w = DragonVar[BakalVarietyRules.VMade]++;

                for (int k = 0; k < 3; k++)
                {
                    var o = SpawnDragonObject(
                        NabelObjectiveKind.SkasaIceFog,
                        SkasaRawPoint(SkasaRestoreRules.FogX[w * 3 + k], SkasaRestoreRules.FogY[w]),
                        DragonFacing);
                    o.Counter = 0;
                    o.Progress = -1;
                }
            }

            if (t >= SkasaRestoreRules.BreathAttackMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        // =========================== 4 Roar ===========================
        void StartSkasaRoar()
        {
            SetDragonAction(DragonActSkasaRoar);
            SetDragonSub(SkasaRestoreRules.SubStart);
            DvCool(SkasaRestoreRules.VRoarReady, SkasaRestoreRules.RoarCoolMs);
            DragonVar[SkasaRestoreRules.VRoars]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("SkasaRoarStart", Boss.Position, DragonFacing, -1);
        }

        void StepSkasaRoar()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case SkasaRestoreRules.SubStart:
                    if (t >= SkasaRestoreRules.RoarStartMs)
                    {
                        SetDragonSub(SkasaRestoreRules.SubLoop);
                        DragonVar[BakalVarietyRules.VMade] = 0;
                        Emit("SkasaRoar", Boss.Position, DragonFacing, -1);
                        StepSkasaRoar(); // ON SET ACTION: the first creator at once
                    }
                    return;
                case SkasaRestoreRules.SubLoop:
                    while (DragonVar[BakalVarietyRules.VMade] < SkasaRestoreRules.RoarCreatorMs.Length
                        && t >= SkasaRestoreRules.RoarCreatorMs[DragonVar[BakalVarietyRules.VMade]])
                    {
                        DragonVar[BakalVarietyRules.VMade]++;
                        SpawnSkasaWaveCreator();
                    }
                    if (t > SkasaRestoreRules.RoarLoopMs)
                    {
                        SetDragonSub(SkasaRestoreRules.SubEnd);
                        Emit("SkasaRoarEnd", Boss.Position, DragonFacing, -1);
                    }
                    return;
                default:
                    if (t >= SkasaRestoreRules.RoarEndMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return;
            }
        }

        void SpawnSkasaWaveCreator()
        {
            var g = CurrentDragonGeo;
            int dir = DragonFacing > 0 ? 1 : -1; // IS DIRECTION RIGHT -> MAP x 0 FIX RIGHT, else MAP x 1560 FIX LEFT
            float y0 = SrRange((int)SkasaRestoreRules.CreatorY0, (int)SkasaRestoreRules.CreatorY1);
            var at = DragonRules.World(g, dir > 0 ? SkasaRestoreRules.CreatorLeftX : SkasaRestoreRules.CreatorRightX, y0);
            float dy = SrRange(-(int)SkasaRestoreRules.CreatorOffsetY, (int)SkasaRestoreRules.CreatorOffsetY);
            var o = SpawnDragonObject(NabelObjectiveKind.SkasaIceWaveCreator, at, dir);
            o.Anchor = at;
            o.Destination = DragonRules.World(g, g.MapW * .5f + dir * SkasaRestoreRules.CreatorOffsetX, SkasaRestoreRules.DummyY + dy); // dummy (mapCenterX, 300) + OFFSET
            o.Counter = 0;
        }

        // =========================== 5 IceBoom ===========================
        void StartSkasaIceBoom()
        {
            SetDragonAction(DragonActSkasaIceBoom);
            SetDragonSub(SkasaRestoreRules.SubCast);
            DvCool(SkasaRestoreRules.VIceBoomReady, SkasaRestoreRules.IceBoomCoolMs);
            DragonVar[SkasaRestoreRules.VIceBooms]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            DragonVar[SkasaRestoreRules.VTarget0] = DragonVar[SkasaRestoreRules.VTarget1] = -1;
            Emit("SkasaIceBoomCast", Boss.Position, DragonFacing, -1);
        }

        void StepSkasaIceBoom()
        {
            int t = DragonSubMs;

            if (DragonSub == SkasaRestoreRules.SubCast)
            {
                if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= SkasaRestoreRules.CastTargetMs)
                {
                    DragonVar[BakalVarietyRules.VMade] = 1;
                    SkasaIceBoomTargets();
                }

                if (t >= SkasaRestoreRules.CastMs)
                {
                    SetDragonSub(SkasaRestoreRules.SubExp);
                    DragonVar[BakalVarietyRules.VMade] = 0;
                    Emit("SkasaIceBoomExp", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            // CHECK TIME EX 200 REPEAT 7: three warning passives per fire
            while (DragonVar[BakalVarietyRules.VMade] < SkasaRestoreRules.ExpRepeat
                && t >= (DragonVar[BakalVarietyRules.VMade] + 1) * SkasaRestoreRules.ExpEveryMs)
            {
                DragonVar[BakalVarietyRules.VMade]++;

                for (int k = 0; k < SkasaRestoreRules.ExpPerFire; k++)
                {
                    SpawnSkasaIceBombWarn();
                }
            }

            if (t >= SkasaRestoreRules.ExpMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        // frame 5 [GET TARGET RANDOM] 2 (server RNG among the living players in the boss room)
        void SkasaIceBoomTargets()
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

            for (int k = 0; k < SkasaRestoreRules.CastTargets && n > 0; k++)
            {
                int j = (int)(NextRandom() % (uint)n);
                var p = Players[pool[j]];
                pool[j] = pool[--n];
                DragonVar[k == 0 ? SkasaRestoreRules.VTarget0 : SkasaRestoreRules.VTarget1] = p.Id;
                var o = SpawnDragonObject(NabelObjectiveKind.SkasaIceBomb, p.Position, DragonFacing);
                o.Variant = p.Id; // FOLLOWING TARGET 1 1 0: the carrier
                o.Counter = 0;
                Emit("SkasaIceBomb", p.Position, 0, p.Id);
            }
        }

        void SpawnSkasaIceBombWarn()
        {
            var g = CurrentDragonGeo;
            float x = SrRange((int)SkasaRestoreRules.GlacierX0, (int)(g.MapW - SkasaRestoreRules.GlacierEdge)),
                y = SrRange((int)SkasaRestoreRules.GlacierY0, (int)(g.CentreY * 2f - SkasaRestoreRules.GlacierEdge));
            var px = new Vector2(x, y);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var e = EldirObjects[i];

                if (e.Active && e.Kind == NabelObjectiveKind.SkasaIceBombWarn && e.Variant == 0 && SkasaRules.Distance(DragonRules.Px(g, e.Position), px) < SkasaRestoreRules.WarnDedupe)
                {
                    return; // ON SET ACTION: another 109086933 within 200 -> DESTROY (never drawn)
                }
            }

            var o = SpawnDragonObject(NabelObjectiveKind.SkasaIceBombWarn, DragonRules.World(g, x, y), DragonFacing);
            o.State = 0;
        }

        // =========================== 12 BreathExp ===========================
        void StartSkasaBreathExp()
        {
            SetDragonAction(DragonActSkasaBreathExp);
            SetDragonSub(SkasaRestoreRules.SubJump);
            SetDvFrom();
            DvCool(SkasaRestoreRules.VBreathExpReady, SkasaRestoreRules.BreathExpCoolMs);
            DragonVar[SkasaRestoreRules.VBreathExps]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            DragonVar[BakalVarietyRules.VToX] = DragonVar[BakalVarietyRules.VFromX];
            DragonVar[BakalVarietyRules.VToY] = DragonVar[BakalVarietyRules.VFromY];
            Emit("SkasaBreathExpJump", Boss.Position, DragonFacing, -1);
        }

        void StepSkasaBreathExp()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            if (DragonSub == SkasaRestoreRules.SubJump)
            {
                if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= SkasaRestoreRules.BxMove0)
                {
                    DragonVar[BakalVarietyRules.VMade] = 1; // frame 4: the target's point + 700 forward (USE MY DIRECTION BASE)
                    var tg = DragonTarget();
                    var tp = tg != null ? DragonRules.Px(g, tg.Position) : DragonRules.Px(g, Boss.Position);
                    var dst = DragonRules.Px(g, DragonRules.Clamp(g, DragonRules.World(g, tp.x + DragonFacing * SkasaRestoreRules.BxJumpPx, tp.y)));
                    DragonVar[BakalVarietyRules.VToX] = (int)Math.Round(dst.x);
                    DragonVar[BakalVarietyRules.VToY] = (int)Math.Round(dst.y);
                    Emit("SkasaBreathExpLeap", DragonRules.World(g, dst.x, dst.y), DragonFacing, -1);
                }

                if (t >= SkasaRestoreRules.BxMove0)
                {
                    float u = SrFrac(t, SkasaRestoreRules.BxMove0, SkasaRestoreRules.BxMove1);
                    float fx = DragonVar[BakalVarietyRules.VFromX], fy = DragonVar[BakalVarietyRules.VFromY];
                    Boss.Position = DragonRules.Clamp(
                        g,
                        DragonRules.World(g, fx + (DragonVar[BakalVarietyRules.VToX] - fx) * u, fy + (DragonVar[BakalVarietyRules.VToY] - fy) * u));
                }

                if (t >= SkasaRestoreRules.BxJumpMs)
                {
                    DragonFacing = -DragonFacing; // ON REMOVE ACTION: SET FIX DIRECTION to the other side
                    SetDragonSub(SkasaRestoreRules.SubAttack);
                    DragonVar[BakalVarietyRules.VMade] = 0;
                    Emit("SkasaBreathExp", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            while (DragonVar[BakalVarietyRules.VMade] < SkasaRestoreRules.MoverMs.Length && t >= SkasaRestoreRules.MoverMs[DragonVar[BakalVarietyRules.VMade]])
            {
                int k = DragonVar[BakalVarietyRules.VMade]++;
                var at = SkasaRawPoint(SkasaRestoreRules.MoverX[k], SkasaRestoreRules.MoverY[k]);
                var o = SpawnDragonObject(NabelObjectiveKind.SkasaBreathMover, at, DragonFacing);
                o.Anchor = at;
                o.Counter = 0;
            }

            if (t >= SkasaRestoreRules.BxAttackMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        // =========================== objects (every tick in a dragon boss room) ===========================
        void UpdateSkasaRestoreObjects()
        {
            var g = CurrentDragonGeo;
            bool dead = false;
            int count = EldirObjects.Count; // objects made this tick (icewaves, marks, glaciers) start next tick

            for (int i = 0; i < count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !SkasaRestoreKind(o.Kind))
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.SpawnTick);
                var c = DragonRules.Px(g, o.Position);

                switch (o.Kind)
                {
                    case NabelObjectiveKind.SkasaIceFog:
                        {
                            int a = ms - SkasaRestoreRules.FogStartMs;

                            if (a >= 0 && a < SkasaRestoreRules.FogLoopMs)
                            {
                                int w = a / SkasaRestoreRules.FogResetMs; // CHECK TIME 300 [ATTACKRECT] RESET

                                if (w != o.Progress)
                                {
                                    o.Progress = w;
                                    o.Counter = 0;
                                }

                                SrBoxHits(o, c, SkasaRestoreRules.FogBox, SkasaRestoreRules.FogBonus, SkasaHitIceFog);
                            }

                            if (a >= SkasaRestoreRules.FogLoopMs + SkasaRestoreRules.FogEndMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.SkasaIceWaveCreator:
                        {
                            float u = SrFrac(ms, 0, SkasaRestoreRules.CreatorMoveMs);
                            o.Position = o.Anchor + (o.Destination - o.Anchor) * u;

                            while (o.Counter * SkasaRestoreRules.CreatorEveryMs <= ms && o.Counter * SkasaRestoreRules.CreatorEveryMs <= SkasaRestoreRules.CreatorLifeMs)
                            {
                                bool upper = (o.Counter & 1) == 0; // frame 0: y -80..0, frame 1: y 0..80
                                float dx = SrRange(-(int)SkasaRestoreRules.WaveJitterX, (int)SkasaRestoreRules.WaveJitterX),
                                    dy = upper ? SrRange(-(int)SkasaRestoreRules.WaveJitterY, 0) : SrRange(0, (int)SkasaRestoreRules.WaveJitterY);
                                var p = DragonRules.Px(g, o.Position);
                                var w = SpawnDragonObject(NabelObjectiveKind.SkasaIceWave, DragonRules.World(g, p.x + o.Direction * dx, p.y + dy), o.Direction);
                                w.Counter = 0;
                                w.State = 0;
                                o.Counter++;
                            }

                            if (ms > SkasaRestoreRules.CreatorLifeMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.SkasaIceWave:
                        {
                            if (o.State == 0 && ms > SkasaRestoreRules.WaveWarnMs)
                            {
                                o.State = 1;
                                o.StateStartTick = TickIndex;
                            }

                            if (o.State == 1)
                            {
                                int a = DragonRules.Ms(TickIndex - o.StateStartTick);

                                if (a >= SkasaRestoreRules.WaveHit0 && a < SkasaRestoreRules.WaveHit1)
                                {
                                    SrBoxHits(o, c, SkasaRestoreRules.WaveBox, SkasaRestoreRules.WaveBonus, SkasaHitIceWave);
                                }

                                if (a >= SkasaRestoreRules.WaveLifeMs)
                                {
                                    o.Active = false;
                                    dead = true;
                                }
                            }

                            break;
                        }
                    case NabelObjectiveKind.SkasaIceBomb:
                        {
                            PlayerState carrier = null;

                            for (int k = 0; k < Players.Count; k++)
                            {
                                if (Players[k].Id == o.Variant)
                                {
                                    carrier = Players[k];
                                }
                            }

                            if (carrier != null && carrier.RoomId == o.RoomId && !carrier.Departed)
                            {
                                o.Position = carrier.Position; // FOLLOWING TARGET 1 1 0 (x, y)
                                c = DragonRules.Px(g, o.Position);
                            }

                            int a = ms - SkasaRestoreRules.BombStartMs - SkasaRestoreRules.BombLoopMs; // explosion action time

                            if (a >= SkasaRestoreRules.BombHit0 && a < SkasaRestoreRules.BombHit1)
                            {
                                for (int k = 0; k < Players.Count; k++)
                                {
                                    var p = Players[k];
                                    int bit = 1 << p.Id;

                                    if ((o.Counter & bit) != 0 || p.Id == o.Variant || !CanBeHit(p))
                                    {
                                        continue; // NOT IS MOVE PARENT: the carrier is not hit
                                    }

                                    if (p.JumpHeight * DragonRules.HeightPx < SkasaRestoreRules.BombZ
                                        && SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SkasaRestoreRules.BombRange)
                                    {
                                        o.Counter |= bit;
                                        DragonHit(p, SkasaRestoreRules.BombBonus, SkasaHitIceBomb, o.Id);
                                    }
                                }
                            }

                            if (a >= SkasaRestoreRules.BombLifeMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.SkasaIceBombWarn:
                        if (o.State == 0 && ms >= SkasaRestoreRules.GlacierAtMs)
                        {
                            o.State = 1;
                            var gl = SpawnDragonObject(NabelObjectiveKind.SkasaIceGlacier, o.Position, o.Direction);
                            gl.Counter = 0;
                            gl.Variant = o.Variant; // round 5: Variant 1 = skasawarningpassive_2_2 -> skasaicebombpassive_2 (no [attack info], no hit)
                        }

                        if (ms >= SkasaRestoreRules.WarnLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaIceGlacier:
                        if (o.Variant == 0 && ms >= SkasaRestoreRules.GlacierHit0 && ms < SkasaRestoreRules.GlacierHit1)
                        {
                            for (int k = 0; k < Players.Count; k++)
                            {
                                var p = Players[k];
                                int bit = 1 << p.Id;

                                if ((o.Counter & bit) != 0 || !CanBeHit(p))
                                {
                                    continue;
                                }

                                if (SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SkasaRestoreRules.GlacierRange)
                                {
                                    o.Counter |= bit; // no height check (the checkup has no ZPOS)
                                    DragonHit(p, SkasaRestoreRules.GlacierBonus, SkasaHitGlacier, o.Id);
                                }
                            }
                        }

                        if (ms >= SkasaRestoreRules.GlacierLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaBreathMover:
                        {
                            float run = SkasaRestoreRules.MoverSpeed * Math.Min(ms, SkasaRestoreRules.MoverLifeMs) / 1000f;
                            o.Position = o.Anchor + new Vector2(o.Direction * run / DragonRules.PxX, 0);

                            // CHECK TIME 170 (elapsed > 170 k) while trigger 3 is on (off at CHECK TIME EX 1000)
                            while ((o.Counter + 1) * SkasaRestoreRules.MarkEveryMs < ms && (o.Counter + 1) * SkasaRestoreRules.MarkEveryMs < SkasaRestoreRules.MarkStopMs)
                            {
                                o.Counter++;
                                var p = DragonRules.Px(g, o.Position);
                                float dy = SrRange(-(int)SkasaRestoreRules.MarkJitterY, (int)SkasaRestoreRules.MarkJitterY);
                                var m = SpawnDragonObject(NabelObjectiveKind.SkasaBreathMark, DragonRules.World(g, p.x, p.y + dy), (NextRandom() & 1) == 0 ? -1 : 1);
                                m.Counter = 0; // SET DIRECTION RANDOM
                            }

                            if (ms >= SkasaRestoreRules.MoverLifeMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.SkasaBreathMark:
                        {
                            int a = ms - SkasaRestoreRules.MarkExpAtMs;

                            if (a >= 0 && a < SkasaRestoreRules.MarkHitMs)
                            {
                                SrBoxHits(o, c, SkasaRestoreRules.MarkBoxes, SkasaRestoreRules.MarkBonus, SkasaHitBreathMark);
                            }

                            if (a >= SkasaRestoreRules.MarkExpLifeMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && SkasaRestoreKind(o.Kind));
            }
        }

        // an object's [ATTACK BOX]es: one hit per player per hit list (o.Counter bits)
        void SrBoxHits(NabelObjective o, Vector2 c, short[] boxes, float bonus, string tag)
        {
            for (int k = 0; k < Players.Count; k++)
            {
                var p = Players[k];
                int bit = 1 << p.Id;

                if ((o.Counter & bit) != 0 || !CanBeHit(p))
                {
                    continue;
                }

                if (DragonBoxTouches(p, c, o.Direction, boxes, -1))
                {
                    o.Counter |= bit;
                    DragonHit(p, bonus, tag, o.Id);
                }
            }
        }
    }
}
