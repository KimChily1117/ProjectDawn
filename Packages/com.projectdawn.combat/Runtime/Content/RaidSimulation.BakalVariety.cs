#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-22 BAKAL-VARIETY round 1 (user-approved items 2..4; report Research/BAKAL-VARIETY-ROUND1-20261122.md, audit
    //  Research/BAKAL-PATTERN-MONOTONY-AUDIT-20261122.md). Server-authoritative, 60 Hz, deterministic (server RNG only), state in DragonVar
    //  (int[], checkpointed, deep-copied in Clone) + EldirObjects. Damage = DragonEngineBonus(.atk bonus) through DragonHit (round 24 rule).
    //  (skasa-wing-move.txt, skasa-anis.txt, skasa-mob.txt, spz-atk.txt, spz-dmgpos.txt, spz-anis*.txt, hm-rs*.txt, hm-default-atk.txt) and
    //
    // A. 냉룡 스카사 -- ai/default.ai pattern Action restored (Research/bakal-named-20261120/dragon-ai-tokens.txt):
    //    random 50 -> (random 30 -> area 500 100 150 150 ? (0 ready ? 0 : -1) : -1 ; else area 100 500 250 250 ? (1 ready ? 1 : -1) : -1)
    //    else random 50 -> (random 50 -> 2 cooling ? -1 : 3 cooling ? -1 : random 50 ? 2 : 3 ; else random 50 ? 4 : 5 (each -1 when cooling))
    //    else (random 50 -> random 50 ? 6 : 7 ; else random 50 ? 8 : 12) (each -1 when cooling).
    //    Built: 0 NormalAttack, 1 TailAttack, 2 WingAttack, 6 DiveAttack, 7 Skasa_Move. Not built: 3 Breath, 4 Roar, 5 IceBoom, 8 DiveBreath, 12 BreathExp.
    //    KEPT (user, rounds 19 / 20): every think that does not start 0 / 1 / 2 / 7 tries the dive (6), which starts as soon as attack 6's
    //    30 s cooltime has ended (TryStartSkasaDive) -- an unbuilt pick or a -1 therefore still leads to the dive rule as before.
    //    프로젝트 해석: attack 3 (Breath) is never started, so its cooltime is only its [init cooltime] 5000 ms (counted from the incoming like the
    //    others); WingAttack needs 3 out of cooltime exactly as the tree says.
    //    skasa.mob [cooltime] / [init cooltime]: 2 = 15000 / 5000, 3 = 15000 / 5000, 7 = 20000 / 5000.
    //  * WingAttack (attack 2 Attack_02_WingAttack_00_Jump.act -> SET CUSTOM ACTION 1 = etc Attack_02_WingAttack_01_Attack.act):
    //    jump: Attack11_Body.ani 13 frames 1970 ms; frame 0 trigger has no DO BEHAVIOR (its box warning is never made -- not drawn); frames 4..7
    //    (660 .. 1340 ms) INTERPOLATION MOVE TARGET OFFSET -700 0 100 PARABOLA (700 px BACK, z drawn only); frame 8 landing art; frame 12
    //    SET CUSTOM ACTION 1 END -> read as at the clip's end (1970 ms). attack: Attak02_Body.ani 15 frames 3360 ms; frame 0 SIMPLE WARNING BOX
    //    (0, 100) 1700 x 200, frame 3 (1150 ms) (0, -100) 1700 x 200, TIME 1050, POST 50; [ATTACK BOX] frame 4 (1270..1390) 3 0 -31 620 150 248
    //    and frame 10 (2450..2570) 3 -150 -31 620 150 248 with [etc attack info ex] Default.atk Attack_02 (bonus 150); the act has no
    //    [ATTACKRECT] RESET -> one body hit per player for the action (reading, the rule used for the other dragon bodies). Frame 5 (1390 ms) and
    //    frame 11 (2570 ms): 13 DELAY DO BEHAVIOURs 50 ms apart, each two wingslashexp 109086889 at PARENT x = 600 + 75 k and y = (80, 180) /
    //    (30, 130) (k even / odd), the second wave y = (-60, -160) / (-10, -110). WingSlashExp.act: IceBoom_02.ani [ATTACK BOX] frames 0..2
    //    (0..160 ms) -76 -35 -10 163 50 100 (frame 2 height 188), WingSlashExp.atk bonus 100, down; frame 0 SET DIRECTION r(2) LEFT / RIGHT
    //    (server RNG); frame 14 DESTROY (790 ms). [skasa freeze stack] 20 is not applied (freeze stack excluded, user decision round 1).
    //  * Skasa_Move (attack 7 Attack_07_Skasa_Move_00_Ready.act -> SET CUSTOM ACTION 8 = Attack_07_Skasa_Move_01_Attack.act):
    //    ready: Attack_07_Body.ani (00_ready) 9 frames; frame 0 SIMPLE WARNING BOX (0, 20) 1150 x 350, TIME 2000, POST 500; frame 7 shaking;
    //    frame 8 (2140 ms) -> attack. attack: [UNINTERRUPTIBLE]; Attack_07_Body.ani (00_attack) 15 frames 1566 ms; frame 6 INTERPOLATION MOVE
    //    TARGET frames 7..9 (126 .. 486 ms) OFFSET 500 0 100 PARABOLA (forward); frames 7..9 [ATTACK BOX] -264 -29 -61 551 75 460 with
    //    [etc attack info ex] Default.atk Attack_07 (bonus 100); frame 10 (486 ms) SET X SPEED 100, CHANGE ATTACKINFO Attack_07_1 (bonus 300),
    //    [ATTACKRECT] RESET, landing art at TARGET 150; frames 10..12 [ATTACK BOX] -425 -150 -61 1122 337 460; frame 13 (846 ms) SET X SPEED 0.
    //    프로젝트 해석: SET X SPEED 100 = 100 map px per second forward (the engine unit is 미확인).
    //
    // B. 사룡 스피라찌 -- Sparazzi_1Phase.lua area A lines 9 (Pressure), 12 (Bite_Start), 3 (Normal_Att_1) now built; sparazzi.mob [cooltime] /
    //    [init cooltime]: 3 = 5000 / 2500, 9 = 60000 / 5000, 12 = 30000 / 2500. The normal attacks' frame gachas now reach them.
    //  * Normal_Att_1 (Raid/Normal_Att_1.act, 00_Raid/Normal_Att_1.ani 9 frames 2760 ms): frame 1 (120 ms) SIMPLE WARNING (610, 20) 400, TIME
    //    1360, POST 100, GAUGE ALPHA 178; frame 3 (1480 ms) normalatt_0.obj 109085225 at (610, 20) with ARG 200 = hit_dist 200 (the Normal_Att_0
    //    object: NormalAtt_0.atk bonus 200, CHECK TIME EX 80 IMMEDIATE, [DISTANCE] <= hit_dist, z < 150) + damage_pos.obj ARG (0, 7) (size 0 = no
    //    hit, as for Normal_Att_2); frame 8 (2600 ms) gacha(4 10, 5 10, 6 10, 7 70): attack 1 Normal_Att_0 / 5 Normal_Att_2 / Bite_Start / none.
    //  * Bite_Start (Raid/Bite_Start.act, [UNINTERRUPTIBLE], 00_Raid/Back_Jump.ani 7 frames): frame 0 SIMPLE WARNING (-400, 0) 600, TIME 1000;
    //    frame 3 (940 ms) INTERPOLATION MOVE TARGET frames 3..5 (940 .. 1300 ms) OFFSET -400 0 80 PARABOLA (BACK, FIND MOVABLE POS / STOP MOVE
    //    UNABLE POS: clamped to the map); frame 6 (1300 ms) SET CUSTOM ACTION o:Bite_ETC_Num 12 = Raid/Bite.act. Back_Jump.ani frame 5 carries an
    //    [ATTACK BOX] but slot 12 of [attack info ex] is empty -> its damage is 미확인 and not applied.
    //  * Bite (Raid/Bite.act, 00_Raid/Bite.ani 13 frames 3060 ms, [etc attack info ex] Sparazzi.atk bite = bonus 100): frame 1 (120 ms) SIMPLE
    //    WARNING BOX (0, 0) (att_5_bite_distance 500 + 700) x 150, TIME 2000, POST 100; frame 6 (1960 ms) INTERPOLATION MOVE TARGET frames 7..10
    //    (2060 .. 2740 ms) OFFSET 500 0 0 ACCEL (forward) + trigger 3 ON until the move ends (NEXT BEHAVIOR 3): CHECK TIME 150 -> SHAKING +
    //    109085181 + random(2) (small / big drop poison) at (getX + dir 500 - (random(100) - 50), getY - (random(300) - 150)); [ATTACK BOX]
    //    frame 7 (2060..2220) -50 -100 -39 704 200 439, frame 8 (2220..2320) -50 -100 -39 786 200 439, frame 9 (2320..2420) 364 -100 -39 372 200
    //    314; CHECK TIME 80 [ATTACKRECT] RESET (a new hit window every 80 ms from the action start). READINGS: CHECK TIME counts from the action
    //    start (the drop ticks are its multiples while trigger 3 is on); ACCEL = u^2 over the move.
    //  * Pressure (Raid/Pressure.act, [UNINTERRUPTIBLE], 00_Raid/Pressure.ani 18 frames 4120 ms): frame 0 SIMPLE WARNING (200, 0) 800, TIME
    //    2000, POST 100, GAUGE ALPHA 178 + trigger 1 RESET / ON; CHECK TIME 2000: pressurecrack 109085177 (ARG 400) and pressurecrack_2nd
    //    109085178 at (200, 0), SHAKING 7 500. pressurecrack: damage_pos 109107644 ARG (hit_dist / 2 = 200, 6 = Pressure_Hit) at the crack ->
    //    players at [DISTANCE] < 200, z < 150 hit with Sparazzi.atk Normal_Att_0 (bonus 70) -- one check at the crack's frame, the reading of the
    //    BottomBreath crack (RaidSimulation.DragonGimmicks21.cs); its 60 ms LAST ATTACKSUCCESSES RESET re-hits are not modelled (as there).
    //    pressurecrack_2nd (WarningFloor_Circle.ani frames 0 / 40 / 80 ms + DELAY 100): CREATE PASSIVEOBJECT CIRCLE 15 x 109085174 + random(3)
    //    (BigTailThorn) at 400, 12 at 500, 15 x 109085171 + random(3) (SmallTailThorn) at 600, 18 at 700; Y AXIS RATE 0.29, EACH CREATE POS
    //    RANDOM 20 10 -> SpirazziThorn objects (the tail-thorn rule of round 21 / 22: warning 1200 ms, box 620 ms, bonus 100). Frame 14 damage_pos
    //    ARG (0, 6) = size 0, no hit. READINGS: the circle starts at angle 0 and steps 360 / count (as BbRings); the jitter is +-20 / +-10 px.
    //
    // C. 광룡 히스마 -- RoarShoot (attack 4, hismar.mob [cooltime] 20000 / [init cooltime] 0; reached through the .ai "other" group, HismarOtherGroup):
    //  * RoarShootReady.act (RoarShootReady_Body.ani 5 frames 640 ms): frame 0 -- x > mapCenterX facing right or x < mapCenterX facing left (the
    //    back to the centre) -> SET CUSTOM ACTION 48 RoarShootMoveBack at once; else frame 3 (420 ms) SIMPLE WARNING BOX (250, 1) 850 x 200 POST
    //    100 and (250, -+123) 850 x 46 YELLOW POST 500, TIME 1800, GAUGE ALPHA 15; frame 4 (560 ms) -> 25 RoarShoot.
    //  * RoarShootMoveBack.act (MoveBack.ani 8 frames): frame 0 target x = x - dir 370 (map left / right edge if beyond), y; frames 2..4 (940 ..
    //    1580 ms) INTERPOLATION MOVE TARGET to it (PARABOLA z 50, z drawn only); frame 5 (1580 .. 1720 ms) 30 px back + [ATTACK BOX] -350 -40 0
    //    700 80 30 | -260 -75 0 520 150 30 | -140 -100 0 280 200 30 = Default.atk MoveBack (bonus 30) (22 GaugePlusArea 109109445: berserk
    //    gauge, NOT BUILT); frame 6 (1720 ms) SIMPLE WARNING BOX (250, 0) 800 x 200 + (250, -+120) 800 x 40 YELLOW, TIME 1800; frame 7 (1860 ms) -> 25.
    //  * RoarShoot.act (RoarShoot_Body.ani 23 frames): FRAME SET 7 9 11 13 15 (1860 / 2100 / 2340 / 2580 / 2820 ms) HismarRoarShoot 109087020 at
    //    TARGET 500 1 MAP 150 (TARGET = Hismar, as the Roar's reading); frame 22 (4220 ms) SET STAND ACTION. HismarRoarShoot.act:
    //    RoarShootEffect_00.ani [ATTACK BOX] frames 0..1 (0..270 ms) -125 -100 -385 800 200 770 (z from the object's 150), CHECK TIME 200
    //    [ATTACKRECT] RESET, DESTROY at the end (1270 ms); HismarRoarShoot.atk bonus 80. NOT BUILT: frames 7 / 15 HismarWideExplosion_Area
    //    109109453 (no [attack info]; it only lays GaugePlusArea = berserk gauge), the phase-2 109107758, the berserk gauge appendage, setRestTime.
    public static class BakalVarietyRules
    {
        // DragonVar slots
        public const int VSkWingReady = 0, VSkMoveReady = 1, VSkBreathReady = 2, VSpAtt1Ready = 3, VSpBiteReady = 4, VSpPressReady = 5, VHmRsReady = 6;
        public const int VSkWings = 7,
            VSkMoves = 8,
            VSpAtt1s = 9,
            VSpBites = 10,
            VSpPresses = 11,
            VHmRss = 12,
            VFromX = 13,
            VFromY = 14,
            VToX = 15,
            VToY = 16,
            VMade = 17,
            VLen = 256; // restore round 8 192 -> 256: slots 192..255 = SpzMainRules (RaidSimulation.SpirazziMain.cs); restore round 7 160 -> 192: slots 160..191 = SkasaMazeRules (RaidSimulation.SkasaMaze.cs); restore round 6 128 -> 160: slots 128..159 = HismarP2Rules (RaidSimulation.HismarPhase2.cs); restore round 5 96 -> 128: slots 96..119 = SkasaPhase2Rules (RaidSimulation.SkasaPhase2.cs); restore round 4 64 -> 96: slots 64..95 = SpirazziPhase2Rules (RaidSimulation.SpirazziPhase2.cs); restore round 3 48 -> 64: slots 48..63 = SpirazziRestoreRules (RaidSimulation.SpirazziRestore.cs); 2026-12-09 24 -> 32: slots 18..27 = SkasaRestoreRules (RaidSimulation.SkasaRestore.cs); restore round 2 32 -> 48: slots 28..47 = HismarRestoreRules (RaidSimulation.HismarRestore.cs)
        // new dragon actions (DragonAction values; DragonSub = the sub-act)
        public const int ActSkWing = 19, ActSkMove = 20, ActSpAtt1 = 21, ActSpBite = 22, ActSpPress = 23, ActHmRs = 24;
        // ---- Skasa ----
        public const int SkWingCoolMs = 15000, SkWingInitMs = 5000, SkBreathInitMs = 5000, SkMoveCoolMs = 20000, SkMoveInitMs = 5000;
        public const int WingJumpMs = 1970,
            WingJump0 = 660,
            WingJump1 = 1340,
            WingAttackMs = 3360,
            WingBoxA0 = 1270,
            WingBoxA1 = 1390,
            WingBoxB0 = 2450,
            WingBoxB1 = 2570;
        public const float WingJumpPx = -700f, WingBonus = 150f;
        public static readonly short[] WingBoxA = { 3, 0, -31, 620, 150, 248 }, WingBoxB = { 3, -150, -31, 620, 150, 248 };
        public const int Wave1Ms = 1390, Wave2Ms = 2570, WaveEveryMs = 50, WaveSteps = 13;
        public const float WaveX0 = 600f, WaveDx = 75f;
        public static readonly short[] Wave1Y = { 80, 180, 30, 130 }, Wave2Y = { -60, -160, -10, -110 }; // (even k pair, odd k pair)
        public const int ExpHitMs = 160, ExpTallMs = 110, ExpLifeMs = 790;
        public const float ExpBonus = 100f;
        public static readonly short[] ExpBox = { -76, -35, -10, 163, 50, 100 }, ExpBoxTall = { -76, -35, -10, 163, 50, 188 };
        public const int MoveReadyMs = 2140, MoveAttackMs = 1566, MoveHop0 = 126, MoveHop1 = 486, MoveSlide0 = 486, MoveSlide1 = 846;
        public const float MoveHopPx = 500f, MoveSlidePxPerS = 100f, MoveBonusA = 100f, MoveBonusB = 300f;
        public static readonly short[] MoveBoxA = { -264, -29, -61, 551, 75, 460 }, MoveBoxB = { -425, -150, -61, 1122, 337, 460 };
        // ---- Spirazzi ----
        public const int SpAtt1CoolMs = 5000, SpAtt1InitMs = 2500, SpBiteCoolMs = 30000, SpBiteInitMs = 2500, SpPressCoolMs = 60000, SpPressInitMs = 5000;
        public const int Att1Ms = 2760, Att1WarnMs = 120, Att1WarnTimeMs = 1360, Att1HitMs = 1480, Att1ChainMs = 2600, Att1WarnSize = 400;
        public const float Att1HitX = 610f, Att1HitY = 20f, Att1HitDist = 200f;
        public const int BackJumpMs = 1300, BackJump0 = 940, BackJump1 = 1300, BackWarnSize = 600, BackWarnMs = 1000;
        public const float BackJumpPx = -400f;
        public const int BiteMs = 3060,
            BiteWarnMs = 120,
            BiteWarnTimeMs = 2000,
            BiteMove0 = 2060,
            BiteMove1 = 2740,
            BiteDropOn = 1960,
            BiteDropEveryMs = 150,
            BiteResetMs = 80;
        public const float BiteDist = 500f, BiteBonus = 100f, BiteWarnH = 150f;
        public const int BiteBox0 = 2060, BiteBox1 = 2220, BiteBox2 = 2320, BiteBox3 = 2420;
        public static readonly short[] BiteBoxF7 =
        {
            -50,
            -100,
            -39,
            704,
            200,
            439
        },
            BiteBoxF8 = { -50, -100, -39, 786, 200, 439 },
            BiteBoxF9 = { 364, -100, -39, 372, 200, 314 };
        public const int PressMs = 4120, PressCrackMs = 2000, PressWarnSize = 800, PressWarnMs = 2000;
        public const float PressX = 200f, PressRange = 200f, PressZ = 150f, PressBonus = 70f;
        public static readonly int[] RingAtMs = { 0, 40, 80, 180 }, RingCount = { 15, 12, 15, 18 }, RingDist = { 400, 500, 600, 700 };
        public static readonly bool[] RingBig =
        {
            true,
            true,
            false,
            false
        };
        public const float RingYRate = .29f, RingJitterX = 20f, RingJitterY = 10f;
        // ---- Hismar ----
        public const int HmRsCoolMs = 20000,
            HmRsInitMs = 0,
            RsReadyWarnMs = 420,
            RsReadyToShootMs = 560,
            RsMoveHop0 = 940,
            RsMoveHop1 = 1580,
            RsMoveStep1 = 1720,
            RsMoveWarnMs = 1720,
            RsMoveToShootMs = 1860;
        public const float RsMoveBackPx = 370f, RsMoveStepPx = 30f, RsMoveBonus = 30f;
        public static readonly short[] RsMoveBoxes = { -350, -40, 0, 700, 80, 30, -260, -75, 0, 520, 150, 30, -140, -100, 0, 280, 200, 30 };
        public static readonly int[] RsShotMs =
        {
            1860,
            2100,
            2340,
            2580,
            2820
        };
        public const int RsShootMs = 4220, RsShotHitMs = 270, RsShotResetMs = 200, RsShotLifeMs = 1270;
        public const float RsShotX = 500f, RsShotY = 1f, RsShotZ = 150f, RsShotBonus = 80f;
        public static readonly short[] RsShotBox = { -125, -100, -385 + 150, 800, 200, 770 };
        public const int SubReady = 0, SubMoveBack = 1, SubShoot = 2; // RoarShoot / also Skasa (0 jump-or-ready, 1 attack) and Bite (0 back jump, 1 bite)
    }

    public partial class RaidSimulation
    {
        public const int DragonActSkasaWing = BakalVarietyRules.ActSkWing,
            DragonActSkasaMove = BakalVarietyRules.ActSkMove,
            DragonActSpzAtt1 = BakalVarietyRules.ActSpAtt1,
         DragonActSpzBite = BakalVarietyRules.ActSpBite,
            DragonActSpzPressure = BakalVarietyRules.ActSpPress,
            DragonActHismarRoarShoot = BakalVarietyRules.ActHmRs;
        public const string SkasaHitWing = "SkasaWingHit",
            SkasaHitWingExp = "SkasaWingExpHit",
            SkasaHitMove = "SkasaMoveHit",
            SpirazziHitBite = "SpirazziBiteHit",
            SpirazziHitPress = "SpirazziPressureHit",
         HismarHitMoveBack = "HismarMoveBackHit",
            HismarHitRoarShoot = "HismarRoarShootHit";
        // ---- state: one int[] (Clone deep-copies it; RaidCheckpoint.DragonVar; DawnRaidTransport copies it in place) ----
        public int[] DragonVar = new int[BakalVarietyRules.VLen];

        public int DV(int i) => DragonVar[i];

        void ResetBakalVariety()
        {
            Array.Clear(DragonVar, 0, DragonVar.Length);
        }

        public static bool BakalVarietyKind(NabelObjectiveKind k) => k == NabelObjectiveKind.SkasaWingExp
            || k == NabelObjectiveKind.HismarRoarShoot;

        // [init cooltime]s of the new attacks (called with the round-20 / 21 init, at the incoming)
        void BakalVarietyInitCooltimes(int d)
        {
            int now = TickIndex;

            if (d == DragonRules.Skasa)
            {
                DragonVar[BakalVarietyRules.VSkWingReady] = now + DragonRules.Ticks(BakalVarietyRules.SkWingInitMs);
                DragonVar[BakalVarietyRules.VSkMoveReady] = now + DragonRules.Ticks(BakalVarietyRules.SkMoveInitMs);
                DragonVar[BakalVarietyRules.VSkBreathReady] = now + DragonRules.Ticks(BakalVarietyRules.SkBreathInitMs);
                SkasaRestoreInitCooltimes(); // 2026-12-09 restore round 1 (4 / 5 / 12)
            }
            else if (d == DragonRules.Spirazzi)
            {
                DragonVar[BakalVarietyRules.VSpAtt1Ready] = now + DragonRules.Ticks(BakalVarietyRules.SpAtt1InitMs);
                DragonVar[BakalVarietyRules.VSpBiteReady] = now + DragonRules.Ticks(BakalVarietyRules.SpBiteInitMs);
                DragonVar[BakalVarietyRules.VSpPressReady] = now + DragonRules.Ticks(BakalVarietyRules.SpPressInitMs);
                SpirazziRestoreInitCooltimes(); // 2026-12-09 restore round 3 (17 / 21 / 22 / 28)
            }
            else if (d == DragonRules.Hismar)
            {
                DragonVar[BakalVarietyRules.VHmRsReady] = now + DragonRules.Ticks(BakalVarietyRules.HmRsInitMs);
                HismarRestoreInitCooltimes(); // 2026-12-09 restore round 2 (0 / 2 / 6 / 7 / 9 / 12)
            }
        }

        bool DvReady(int slot) => TickIndex >= DragonVar[slot];

        void DvCool(int slot, int ms)
        {
            DragonVar[slot] = TickIndex + DragonRules.Ticks(ms);
        }
        /// <summary>[UNINTERRUPTIBLE] acts of this round: a neutralize break waits (the round-22 RoarCenter rule).</summary>
        bool BakalVarietyUninterruptible => DragonAction == DragonActSkasaMove && DragonSub == 1
            || DragonAction == DragonActSpzPressure
            || DragonAction == DragonActSpzBite && DragonSub == 0;

        void SetDvFrom()
        {
            var p = DragonRules.Px(CurrentDragonGeo, Boss.Position);
            DragonVar[BakalVarietyRules.VFromX] = (int)Math.Round(p.x);
            DragonVar[BakalVarietyRules.VFromY] = (int)Math.Round(p.y);
        }

        // x from the stored start point (map px) by f of dx (facing applied by the caller), y kept; clamped to the map
        void DvMoveX(float f, float dxPx)
        {
            var g = CurrentDragonGeo;
            Boss.Position = DragonRules.Clamp(
                g,
                DragonRules.World(
                    g,
                    DragonVar[BakalVarietyRules.VFromX] + dxPx * Math.Max(0f, Math.Min(1f, f)),
                    DragonVar[BakalVarietyRules.VFromY]));
        }

        static float Frac(int ms, int t0, int t1) => t1 <= t0 ? 1f : (ms - t0) / (float)(t1 - t0);

        // =========================== A. Skasa ===========================
        // default.ai pattern Action (see the header); -1 = nothing (an unbuilt pick returns its id and is treated like -1 by ThinkSkasa)
        int SkasaAiPick(PlayerState t)
        {
            if (NextRandom() % 100 < 50)
            {
                if (NextRandom() % 100 < 30)
                {
                    return DragonInArea(t, SkasaRules.AreaAFront, SkasaRules.AreaABack, SkasaRules.AreaAUp, SkasaRules.AreaADown)
                        && TickIndex >= DragonReady0
                        ? 0
                        : -1;
                }

                return DragonInArea(t, SkasaRules.AreaBFront, SkasaRules.AreaBBack, SkasaRules.AreaBUp, SkasaRules.AreaBDown)
                    && TickIndex >= DragonReady1
                    ? 1
                    : -1;
            }

            if (NextRandom() % 100 < 50)
            {
                if (NextRandom() % 100 < 50)
                {
                    if (!DvReady(BakalVarietyRules.VSkWingReady) || !DvReady(BakalVarietyRules.VSkBreathReady))
                    {
                        return -1;
                    }

                    return NextRandom() % 100 < 50 ? 2 : 3;
                }

                // 2026-12-09 restore round 1: 4 Roar / 5 IceBoom built; default.ai: (cooltime ? -1 : 4) / (cooltime ? -1 : 5)
                return NextRandom() % 100 < 50
                    ? (DvReady(SkasaRestoreRules.VRoarReady) ? 4 : -1)
                    : (DvReady(SkasaRestoreRules.VIceBoomReady) ? 5 : -1);
            }

            if (NextRandom() % 100 < 50)
            {
                return NextRandom() % 100 < 50
                    ? (SkasaAction1 ? -1 : TickIndex >= SkasaDiveReady ? 6 : -1) // round 5: pattern Action_1 answers -1 here
                    : (DvReady(BakalVarietyRules.VSkMoveReady) ? 7 : -1);
            }

            if (SkasaAction1)
            {
                return -1; // round 5: pattern Action_1 (proc T9 .. T10, the snowfall window): the 8 / 12 branch is -1
            }

            // 2026-12-09 restore round 1: 12 BreathExp built ((cooltime ? -1 : 12)); 8 DiveBreath NOT built -> still answers 8 (the dive rule)
            return NextRandom() % 100 < 50 ? 8 : (DvReady(SkasaRestoreRules.VBreathExpReady) ? 12 : -1);
        }

        void StartSkasaWing()
        {
            SetDragonAction(DragonActSkasaWing);
            SetDragonSub(0);
            SetDvFrom();
            DvCool(BakalVarietyRules.VSkWingReady, BakalVarietyRules.SkWingCoolMs);
            DragonVar[BakalVarietyRules.VSkWings]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("SkasaWingJump", Boss.Position, DragonFacing, -1);
        }

        void StepSkasaWing()
        {
            int t = DragonSubMs;

            if (DragonSub == 0)
            {
                if (t >= BakalVarietyRules.WingJump0)
                {
                    DvMoveX(Frac(t, BakalVarietyRules.WingJump0, BakalVarietyRules.WingJump1), DragonFacing * BakalVarietyRules.WingJumpPx);
                }

                if (t >= BakalVarietyRules.WingJumpMs)
                {
                    SetDragonSub(1);
                    DragonBodyHits = 0;
                    DragonVar[BakalVarietyRules.VMade] = 0;
                    Emit("SkasaWingAttack", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            if (t >= BakalVarietyRules.WingBoxA0 && t < BakalVarietyRules.WingBoxA1)
            {
                DragonBodyBoxes(BakalVarietyRules.WingBoxA, 0, BakalVarietyRules.WingBonus, SkasaHitWing);
            }
            else if (t >= BakalVarietyRules.WingBoxB0 && t < BakalVarietyRules.WingBoxB1)
            {
                DragonBodyBoxes(BakalVarietyRules.WingBoxB, 0, BakalVarietyRules.WingBonus, SkasaHitWing); // same hit list (no RESET)
            }

            // the two waves: 13 steps 50 ms apart, two objects each (VMade counts the steps made: 0..12 wave 1, 13..25 wave 2)
            while (DragonVar[BakalVarietyRules.VMade] < 2 * BakalVarietyRules.WaveSteps)
            {
                int n = DragonVar[BakalVarietyRules.VMade], wave = n / BakalVarietyRules.WaveSteps, k = n % BakalVarietyRules.WaveSteps;
                int at = (wave == 0 ? BakalVarietyRules.Wave1Ms : BakalVarietyRules.Wave2Ms) + k * BakalVarietyRules.WaveEveryMs;

                if (t < at)
                {
                    break;
                }

                var ys = wave == 0 ? BakalVarietyRules.Wave1Y : BakalVarietyRules.Wave2Y;
                int o = (k & 1) * 2;
                float x = BakalVarietyRules.WaveX0 + BakalVarietyRules.WaveDx * k;
                SpawnSkasaWingExp(x, ys[o]);
                SpawnSkasaWingExp(x, ys[o + 1]);
                DragonVar[BakalVarietyRules.VMade] = n + 1;
            }

            if (t >= BakalVarietyRules.WingAttackMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        void SpawnSkasaWingExp(float px, float py)
        {
            var o = SpawnDragonObject(NabelObjectiveKind.SkasaWingExp, DragonPoint(px, py), (NextRandom() & 1) == 0 ? -1 : 1);
            o.Counter = 0;
        } // SET DIRECTION r(2)
        void StartSkasaMove()
        {
            SetDragonAction(DragonActSkasaMove);
            SetDragonSub(0);
            DvCool(BakalVarietyRules.VSkMoveReady, BakalVarietyRules.SkMoveCoolMs);
            DragonVar[BakalVarietyRules.VSkMoves]++;
            Emit("SkasaMoveReady", Boss.Position, DragonFacing, -1);
        }

        void StepSkasaMove()
        {
            int t = DragonSubMs;

            if (DragonSub == 0)
            {
                if (t >= BakalVarietyRules.MoveReadyMs)
                {
                    SetDragonSub(1);
                    SetDvFrom();
                    DragonBodyHits = 0;
                    Emit("SkasaMoveAttack", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            if (t >= BakalVarietyRules.MoveHop0)
            {
                float dx = BakalVarietyRules.MoveHopPx * Math.Max(
                    0f,
                    Math.Min(1f, Frac(t, BakalVarietyRules.MoveHop0, BakalVarietyRules.MoveHop1)));

                if (t > BakalVarietyRules.MoveSlide0)
                {
                    dx += BakalVarietyRules.MoveSlidePxPerS * (Math.Min(
                        t,
                        BakalVarietyRules.MoveSlide1) - BakalVarietyRules.MoveSlide0) / 1000f;
                }

                DvMoveX(1f, DragonFacing * dx);
            }

            if (t >= BakalVarietyRules.MoveHop0 && t < BakalVarietyRules.MoveHop1)
            {
                DragonBodyBoxes(BakalVarietyRules.MoveBoxA, 0, BakalVarietyRules.MoveBonusA, SkasaHitMove);
            }
            else if (t >= BakalVarietyRules.MoveSlide0 && t < BakalVarietyRules.MoveSlide1)
            {
                DragonBodyBoxes(BakalVarietyRules.MoveBoxB, 1, BakalVarietyRules.MoveBonusB, SkasaHitMove); // RESET at frame 10
            }

            if (t >= BakalVarietyRules.MoveAttackMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        // =========================== B. Spirazzi ===========================
        bool TryStartSpzAtt1()
        {
            if (!DvReady(BakalVarietyRules.VSpAtt1Ready))
            {
                return false;
            }

            StartSpzAtt1();
            return true;
        }

        void StartSpzAtt1()
        {
            SetDragonAction(DragonActSpzAtt1);
            DvCool(BakalVarietyRules.VSpAtt1Ready, BakalVarietyRules.SpAtt1CoolMs);
            DragonVar[BakalVarietyRules.VSpAtt1s]++;
            Emit("SpirazziAtt1", Boss.Position, DragonFacing, -1);
        }

        void StepSpzAtt1(int ms)
        {
            if (DragonSub == 0 && ms >= BakalVarietyRules.Att1HitMs)
            {
                DragonSub = 1;
                var o = SpawnDragonObject(
                    NabelObjectiveKind.SpirazziHit0,
                    DragonPoint(BakalVarietyRules.Att1HitX, BakalVarietyRules.Att1HitY),
                    DragonFacing);
                o.Variant = 1;
                Emit("SpirazziHit", Boss.Position, 1, -1);
            }

            if (DragonSub == 1 && ms >= BakalVarietyRules.Att1ChainMs)
            {
                DragonSub = 2;
                uint r = NextRandom() % 100; // gacha(4,10, 5,10, 6,10, 7,70): attack 1 Normal_Att_0 / 5 Normal_Att_2 / Bite_Start / none
                if (r < 10)
                {
                    StartDragonAttack(0, SpirazziRules.Cool0Ms);
                    return;
                }

                if (r < 20)
                {
                    StartDragonAttack(1, SpirazziRules.Cool1Ms);
                    return;
                }

                if (r < 30)
                {
                    StartSpzBite();
                    return;
                }
            }

            if (ms >= BakalVarietyRules.Att1Ms)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        bool TryStartSpzBite()
        {
            if (!DvReady(BakalVarietyRules.VSpBiteReady))
            {
                return false;
            }

            StartSpzBite();
            return true;
        }

        void StartSpzBite()
        {
            SetDragonAction(DragonActSpzBite);
            SetDragonSub(0);
            SetDvFrom();
            DvCool(BakalVarietyRules.VSpBiteReady, BakalVarietyRules.SpBiteCoolMs);
            DragonVar[BakalVarietyRules.VSpBites]++;
            Emit("SpirazziBiteStart", Boss.Position, DragonFacing, -1);
        }

        void StepSpzBite()
        {
            int t = DragonSubMs;

            if (DragonSub == 0)
            {
                if (t >= BakalVarietyRules.BackJump0)
                {
                    DvMoveX(Frac(t, BakalVarietyRules.BackJump0, BakalVarietyRules.BackJump1), DragonFacing * BakalVarietyRules.BackJumpPx);
                }

                if (t >= BakalVarietyRules.BackJumpMs)
                {
                    SetDragonSub(1);
                    SetDvFrom();
                    DragonBodyHits = 0;
                    DragonVar[BakalVarietyRules.VMade] = 0;
                    Emit("SpirazziBite", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            if (t >= BakalVarietyRules.BiteMove0)
            {
                float u = Math.Max(0f, Math.Min(1f, Frac(t, BakalVarietyRules.BiteMove0, BakalVarietyRules.BiteMove1)));
                DvMoveX(1f, DragonFacing * BakalVarietyRules.BiteDist * u * u);
            } // ACCEL
              // trigger 3 (CHECK TIME 150, on from frame 6 until the move ends): one drop per tick of 150 ms
            int due = t < BakalVarietyRules.BiteDropOn
                ? 0
                : Math.Min(
                    BakalVarietyRules.BiteMove1,
                    t) / BakalVarietyRules.BiteDropEveryMs - BakalVarietyRules.BiteDropOn / BakalVarietyRules.BiteDropEveryMs;

            while (DragonVar[BakalVarietyRules.VMade] < due)
            {
                DragonVar[BakalVarietyRules.VMade]++;
                SpzBiteDrop();
            }

            // body boxes; CHECK TIME 80 [ATTACKRECT] RESET -> the window index since the action start is the segment (0..6 inside 2060..2420)
            if (t >= BakalVarietyRules.BiteBox0 && t < BakalVarietyRules.BiteBox3)
            {
                int seg = Math.Min(6, t / BakalVarietyRules.BiteResetMs - BakalVarietyRules.BiteBox0 / BakalVarietyRules.BiteResetMs);
                var box = t < BakalVarietyRules.BiteBox1
                    ? BakalVarietyRules.BiteBoxF7
                    : t < BakalVarietyRules.BiteBox2 ? BakalVarietyRules.BiteBoxF8 : BakalVarietyRules.BiteBoxF9;
                DragonBodyBoxes(box, seg, BakalVarietyRules.BiteBonus, SpirazziHitBite);
            }

            if (t >= BakalVarietyRules.BiteMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        void SpzBiteDrop()
        { // 109085181 + random(2) at (getX + dir 500 - (random(100) - 50), getY - (random(300) - 150)) -- the round-21 drop object
            var g = CurrentDragonGeo;
            var a = DragonRules.Px(g, Boss.Position);
            uint big = NextRandom() % 2;
            float x = a.x + DragonFacing * BakalVarietyRules.BiteDist - ((NextRandom() % 100) - 50f),
                y = a.y - ((NextRandom() % 300) - 150f);
            var o = SpawnDragonObject(NabelObjectiveKind.SpirazziDrop, DragonRules.World(g, x, y), DragonFacing);
            o.Variant = (int)big;
            o.Anchor = Boss.Position;
            o.Counter = 0;
        }

        bool TryStartSpzPressure()
        {
            if (!DvReady(BakalVarietyRules.VSpPressReady))
            {
                return false;
            }

            SetDragonAction(DragonActSpzPressure);
            DvCool(BakalVarietyRules.VSpPressReady, BakalVarietyRules.SpPressCoolMs);
            DragonVar[BakalVarietyRules.VSpPresses]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            var c = DragonPoint(BakalVarietyRules.PressX, 0f);
            DragonVar[BakalVarietyRules.VToX] = (int)Math.Round(DragonRules.Px(CurrentDragonGeo, c).x);
            DragonVar[BakalVarietyRules.VToY] = (int)Math.Round(DragonRules.Px(CurrentDragonGeo, c).y);
            Emit("SpirazziPressure", c, DragonFacing, -1);
            return true;
        }

        void StepSpzPressure(int ms)
        {
            var g = CurrentDragonGeo;
            var cp = new Vector2(DragonVar[BakalVarietyRules.VToX], DragonVar[BakalVarietyRules.VToY]);

            if (DragonSub == 0 && ms >= BakalVarietyRules.PressCrackMs)
            {
                DragonSub = 1;
                DragonSubTick = TickIndex;
                var c = DragonRules.World(g, cp.x, cp.y);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= BakalVarietyRules.PressZ)
                    {
                        continue;
                    }

                    if (SkasaRules.Distance(DragonRules.Px(g, p.Position), cp) < BakalVarietyRules.PressRange)
                    {
                        DragonHit(p, BakalVarietyRules.PressBonus, SpirazziHitPress, 9);
                    }
                }

                Emit("SpirazziPressureCrack", c, 0, -1);
            }

            if (DragonSub == 1)
            {
                int t = DragonSubMs;

                while (DragonVar[BakalVarietyRules.VMade] < BakalVarietyRules.RingAtMs.Length
                    && t >= BakalVarietyRules.RingAtMs[DragonVar[BakalVarietyRules.VMade]])
                {
                    int r = DragonVar[BakalVarietyRules.VMade]++;
                    int n = BakalVarietyRules.RingCount[r];
                    float dist = BakalVarietyRules.RingDist[r];

                    for (int k = 0; k < n; k++)
                    {
                        double ang = 2 * Math.PI * k / n;
                        float jx = (NextRandom() % 41) - BakalVarietyRules.RingJitterX,
                            jy = (NextRandom() % 21) - BakalVarietyRules.RingJitterY;
                        var w = DragonRules.World(
                            g,
                            cp.x + (float)Math.Cos(ang) * dist + jx,
                            cp.y + (float)Math.Sin(ang) * dist * BakalVarietyRules.RingYRate + jy);

                        if (!DragonRules.Walkable(g, w))
                        {
                            continue; // read as the thorns' map clamp (an object off the walkable map is not made; 미확인)
                        }

                        var th = SpawnDragonObject(NabelObjectiveKind.SpirazziThorn, w, 0);
                        th.Variant = BakalVarietyRules.RingBig[r] ? 0 : 3;
                        th.Counter = 0;
                    }
                }
            }

            if (ms >= BakalVarietyRules.PressMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        // =========================== C. Hismar RoarShoot ===========================
        bool TryStartHismarRoarShoot()
        {
            if (!DvReady(BakalVarietyRules.VHmRsReady))
            {
                return false;
            }

            SetDragonAction(DragonActHismarRoarShoot);
            DvCool(BakalVarietyRules.VHmRsReady, BakalVarietyRules.HmRsCoolMs);
            DragonVar[BakalVarietyRules.VHmRss]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            var g = CurrentDragonGeo;
            float x = DragonRules.Px(g, Boss.Position).x;

            if (x > g.CentreX && DragonFacing == 1 || x < g.CentreX && DragonFacing == -1)
            {
                BeginHismarMoveBack(); // frame 0: SET CUSTOM ACTION 48
            }
            else
            {
                SetDragonSub(BakalVarietyRules.SubReady);
                Emit("HismarRoarShootReady", Boss.Position, DragonFacing, -1);
            }

            return true;
        }

        void BeginHismarMoveBack()
        {
            SetDragonSub(BakalVarietyRules.SubMoveBack);
            SetDvFrom();
            DragonBodyHits = 0;
            var g = CurrentDragonGeo;
            float tx = DragonVar[BakalVarietyRules.VFromX] - DragonFacing * BakalVarietyRules.RsMoveBackPx;
            tx = Math.Max(g.MinX, Math.Min(g.MaxX, tx));
            DragonVar[BakalVarietyRules.VToX] = (int)Math.Round(tx);
            DragonVar[BakalVarietyRules.VToY] = DragonVar[BakalVarietyRules.VFromY];
            Emit("HismarRoarShootMoveBack", DragonRules.World(g, tx, DragonVar[BakalVarietyRules.VFromY]), DragonFacing, -1);
        }

        void StepHismarRoarShoot()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case BakalVarietyRules.SubReady:
                    if (t >= BakalVarietyRules.RsReadyToShootMs)
                    {
                        SetDragonSub(BakalVarietyRules.SubShoot);
                        DragonVar[BakalVarietyRules.VMade] = 0;
                        Emit("HismarRoarShoot", Boss.Position, DragonFacing, -1);
                    }
                    return;
                case BakalVarietyRules.SubMoveBack:
                    {
                        float fx = DragonVar[BakalVarietyRules.VFromX],
                            tx = DragonVar[BakalVarietyRules.VToX],
                            y = DragonVar[BakalVarietyRules.VFromY];

                        if (t >= BakalVarietyRules.RsMoveHop0)
                        {
                            float u = Math.Max(0f, Math.Min(1f, Frac(t, BakalVarietyRules.RsMoveHop0, BakalVarietyRules.RsMoveHop1)));
                            float x = fx + (tx - fx) * u;

                            if (t > BakalVarietyRules.RsMoveHop1)
                            {
                                x -= DragonFacing * BakalVarietyRules.RsMoveStepPx * Math.Max(
                                    0f,
                                    Math.Min(1f, Frac(t, BakalVarietyRules.RsMoveHop1, BakalVarietyRules.RsMoveStep1)));
                            }

                            Boss.Position = DragonRules.Clamp(g, DragonRules.World(g, x, y));
                        }

                        if (DragonSubTick + DragonRules.Ticks(BakalVarietyRules.RsMoveHop1) == TickIndex)
                        {
                            HismarGpRing(DragonRules.Px(g, Boss.Position)); // frame 5: 22 x GaugePlusArea (RaidSimulation.HismarBerserk.cs)
                        }

                        if (t >= BakalVarietyRules.RsMoveHop1 && t < BakalVarietyRules.RsMoveStep1)
                        {
                            DragonBodyBoxes(BakalVarietyRules.RsMoveBoxes, 0, BakalVarietyRules.RsMoveBonus, HismarHitMoveBack);
                        }

                        if (t >= BakalVarietyRules.RsMoveToShootMs)
                        {
                            SetDragonSub(BakalVarietyRules.SubShoot);
                            DragonVar[BakalVarietyRules.VMade] = 0;
                            Emit("HismarRoarShoot", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                case BakalVarietyRules.SubShoot:
                    while (DragonVar[BakalVarietyRules.VMade] < BakalVarietyRules.RsShotMs.Length
                        && t >= BakalVarietyRules.RsShotMs[DragonVar[BakalVarietyRules.VMade]])
                    {
                        DragonVar[BakalVarietyRules.VMade]++;

                        if (DragonVar[BakalVarietyRules.VMade] == 1 || DragonVar[BakalVarietyRules.VMade] == 5)
                        {
                            HismarGpRoarShoot(); // frames 7 / 15: 2 x HismarWideExplosion_Area (RaidSimulation.HismarBerserk.cs)
                        }

                        var o = SpawnDragonObject(
                            NabelObjectiveKind.HismarRoarShoot,
                            Boss.Position + new Vector2(
                                DragonFacing * BakalVarietyRules.RsShotX / DragonRules.PxX,
                                -BakalVarietyRules.RsShotY / DragonRules.PxY),
                            DragonFacing); // TARGET 500 1 (not clamped)
                        o.Counter = 0;
                        o.Progress = 0;
                    }
                    if (t >= BakalVarietyRules.RsShootMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return;
            }
        }

        // =========================== objects (every tick in a dragon boss room) ===========================
        void UpdateBakalVarietyObjects()
        {
            var g = CurrentDragonGeo;
            bool dead = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !BakalVarietyKind(o.Kind))
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.SpawnTick);
                var c = DragonRules.Px(g, o.Position);

                if (o.Kind == NabelObjectiveKind.SkasaWingExp)
                {
                    if (ms < BakalVarietyRules.ExpHitMs)
                    {
                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || !CanBeHit(p))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(
                                p,
                                c,
                                o.Direction,
                                ms < BakalVarietyRules.ExpTallMs ? BakalVarietyRules.ExpBox : BakalVarietyRules.ExpBoxTall,
                                -1))
                            {
                                o.Counter |= bit;
                                DragonHit(p, BakalVarietyRules.ExpBonus, SkasaHitWingExp, o.Id);
                            }
                        }
                    }

                    if (ms >= BakalVarietyRules.ExpLifeMs)
                    {
                        o.Active = false;
                        dead = true;
                    }
                }
                else
                { // HismarRoarShoot: frames 0..1 box, CHECK TIME 200 ATTACKRECT RESET
                    if (ms < BakalVarietyRules.RsShotHitMs)
                    {
                        int w = ms / BakalVarietyRules.RsShotResetMs;

                        if (w != o.Progress)
                        {
                            o.Progress = w;
                            o.Counter = 0;
                        }

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || !CanBeHit(p))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, c, o.Direction, BakalVarietyRules.RsShotBox, -1))
                            {
                                o.Counter |= bit;
                                DragonHit(p, BakalVarietyRules.RsShotBonus, HismarHitRoarShoot, o.Id);
                                HismarBerserkAdd(p, HismarBerserkRules.RoarShootHit);
                            }
                        }
                    } // hismarroarshoot.act ON ATTACK SUCCESS: berserk gauge + 3000
                    if (ms >= BakalVarietyRules.RsShotLifeMs)
                    {
                        o.Active = false;
                        dead = true;
                    }
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && BakalVarietyKind(o.Kind));
            }
        }
    }
}
