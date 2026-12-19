#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 2 (Research/bakal-dragons-restore-20261209/INVENTORY.md 2-1 .. 2-4, report R2-HISMAR.md): the missing
    //  ORIGINAL phase-1 attacks of 광룡 히스마 that hismar.ai pattern Action already picks -- 0 Slash (Right / Left chain), 2 JumpAttack, 6 WhipTail,
    //  7 WingAttack, 9 Rush, 12 FlyRush. Until this round ThinkHismar returned -1 for 0 / 6 and dropped 2 / 7 / 9 / 12 of HismarOtherGroup.
    //  Server-authoritative, 60 Hz, deterministic (server RNG only). State: DragonVar slots 28..47 (BakalVarietyRules.VLen 32 -> 48; checkpointed,
    //  deep-copied in Clone, DawnRaidTransport copies it in place) + EldirObjects of the new NabelObjectiveKinds below. Damage = DragonEngineBonus(.atk
    //  [damage bonus]) through DragonHit. Phase 2 (c:phase == 2 branches: WhipTailSecond, RushSecondFinish, PhaseSecondAttackDummy / Explosion,
    //  RushStoneSecondBlast) is not built.
    //  [etc attack info] / [cooltime] / [init cooltime] / vars; dumps Research/bakal-dragons-restore-20261209/r2/*.txt (mob, atk, acts, objs, objs2,
    //  anis1, anis2). hismar.mob [cooltime] / [init cooltime] (ms): 0 = 20000 / 0, 2 = 10000 / 0, 6 = 15000 / 0, 7 = 25000 / 15000, 9 = 25000 / 20000,
    //  12 = 30000 / 20000. Default.atk [damage bonus]: SlashRight / SlashLeft 50, JumpAttack 40, WhipTail 10, MoveBack 30 (WingAttack's etc attack info),
    //  RushMove -40, FlyRush_1 200, FlyRush_2 -10. Passive .atk: HismarWhipTail 12, HismarWhipTailExplosion 60, HismarWingAttack 30,
    //  HismarRushStoneBlast 100, HismarFlyRushGround -81, HismarFlyRushGroundExplosion 25. [active status] (slow / bleeding of the fly-rush ground) and
    //  [damage reaction] are not applied (no dragon object applies statuses; round-1 rule).
    //
    //  * 0 Slash: SlashReady.act frame 0 randomRange(0, 1) == 0 -> etc 66 SlashRightReady (startPattern 0) else etc 67 SlashLeftReady (startPattern 1);
    //    the Ready acts (SlashRightReady.ani / SlashLeftReady.ani 5 frames 640 ms) frame 4 (560 ms) -> etc 20 SlashRight / 21 SlashLeft.
    //    SlashRight.ani 11 frames 2000 ms: [ATTACK BOX] frames 5 / 6 (1000 .. 1120 ms, no RESET -> one hit list), frame 5 two HismarSlash_Area
    //    109109444 at (150, 98) / (150, -108) ARG slash_angle -15; frame 10 (1920 ms): startPattern 0 -> etc 21 SlashLeft, else stand. SlashLeft.ani
    //    12 frames 2220 ms: [ATTACK BOX] frames 4 / 5 (1000 .. 1120 ms), frame 5 (1060 ms) two 109109444 at (150, -98) / (150, 108) ARG 15; frame 11
    //    (2140 ms): startPattern 1 -> etc 20, else stand. So both chains are Ready 560 + Right 1920 + Left 2140 / Ready 560 + Left 2140 + Right 1920.
    //  * 2 JumpAttack: JumpAttackReady.ani (640) frame 0 GET TARGET 1 DISTANCE HIGH (the farthest player) -> HismarTargetDummy 109087018 at it;
    //    the target behind -> etc 27 JumpAttackRotate (Rotate.ani 450, frame 2 = 310 ms SET DIRECTION REVERSE + etc 28), else frame 4 (560) -> etc 28.
    //    JumpAttack.ani 16 frames 2420 ms ([UNINTERRUPTIBLE]): frames 4..7 (900 .. 1340 ms) INTERPOLATION MOVE TARGET to the dummy OFFSET -350 0 100
    //    PARABOLA USE MY DIRECTION BASE (lands 350 px short of the target point; z 100 drawn only); [ATTACK BOX] frame 8 (1340 .. 1400) / frames 9..10
    //    (1400 .. 1520, RESET at frame 9); frame 8 two HismarJumpAttack_Area 109109447 at (0, +-123) ARG 0; frame 15 (2340) stand.
    //  * 6 WhipTail: WhipTailReady.ani 5 x 150 = 750 ms, ON END ANIMATION -> etc 26 WhipTail.ani 11 frames 1780: [ATTACK BOX] frame 7 (1440 .. 1520)
    //    -715 -50 0 610 100 200; frame 7 HismarWhipTailDummy 109087021 at Hismar + 50 forward, two HismarTailArea_Generator 109109455 at (50, +-98)
    //    ARG 180; frame 10 (1700) phase 1 -> stand (etc 68 WhipTailSecond is phase 2 only). WhipTailDummy.ani 4 frames 1700 ms: frame 0 (0 .. 240)
    //    [ATTACK BOX] -847 -75 0 608 150 180 (HismarWhipTail.atk 12), frame 2 (1152 .. 1392) RESET + CHANGE ATTACKINFO HismarWhipTailExplosion.atk (60)
    //    box -919 -75 0 680 150 204; destroyed at the animation's end.
    //  * 7 WingAttack: WingAttackReady.act frame 0: (x >= mapCenterX and facing right) or (x < mapCenterX and facing left) -> etc 34 WingAttackRotate
    //    (450, 310 ms reverse + etc 35), else frame 4 (660 ms) -> etc 35. WingAttack.ani 13 frames 2240 ([UNINTERRUPTIBLE]): frame 0 dummy at
    //    x - dir x 370 (dir 1 and x - 300 <= map_left -> map_left; dir -1 and x + 300 >= map_right -> map_right), y kept; frame 3 (1220 ms) HismarWingAttack
    //    109093368 at Hismar USE MY DIRECTION; frames 3..9 (1220 .. 1880) PARABOLA to the dummy (OFFSET 0 0 50); frame 10 (1880 .. 2020) body boxes (Default
    //    MoveBack.atk 30) + GaugePlusArea CIRCLE 22 x 390; frame 12 (2160) stand. HismarWingAttack.act: INTERPOLATION MOVE TARGET OFFSET 1500 0 0 USE MY
    //    DIRECTION BASE TIME 1000, Dummy.ani 2 x 80 ms loop ([ATTACK BOX] -100 -200 0 200 400 30 / 80), CHECK TIME 100 ATTACKRECT RESET, CHECK TIME 1000
    //    DESTROY. NOT APPLIED (미확인): frame 3 [WIND APPENDAGE] 10 0 0 0 500 (push unit / direction unproven).
    //  * 9 Rush: RushReady.act ON SET ACTION rushCount = 0, (x < mapCenterX, facing right) or (x >= mapCenterX, facing left) -> etc 2 RushStart, else etc 4
    //    RushRotate (through enable-off triggers -> the same moment). RushStart.ani 1300 ms: frame 0 rushCount 0 / 2 / 4 -> the corner on Hismar's half
    //    (y >= mapCenterY -> bottom), 1 / 3 -> the other half: facing right (map_right_x - 20, map_bot_y - 20 | map_top_y + 20), left (map_left_x + 20,
    //    ...); SIMPLE WARNINGs toward it (rushDistance x 140 + two x 50 YELLOW at +-95, TIME 800 POST 100); frame 4 (1220) -> etc 3 RushMove
    //    ([UNINTERRUPTIBLE], ACTION SPEED TYPE 4): ON SET ACTION rushCount + 1, SET SPEED X rushXSpeed 1000, x 1.1 (X AXIS only) at 200 / 400 / 600 ms;
    //    CHECK TIME 10 IS END MAP RANGE CHECK 300 0 or ON MOVE COLLISION -> etc 4 RushRotate; CHECK TIME 100: ATTACKRECT RESET + 2 GaugePlusArea at
    //    (0, -+100); CHECK TIME 100: [WHICH PLAYER] IS IN POINT AREA (a quad 350 px along the rush, 140 wide) -> APPEND HIT AT DAMAGER POS (RushMove -40).
    //    RushRotate (Rush_Rotate.ani): frame 2 (120 ms) SET DIRECTION REVERSE, rushCount >= rushMaxCount 3 -> etc 5 RushFinish else etc 2. RushFinish
    //    (RushEnd.ani 13 frames 1560 ms): [ATTACK BOX] frames 0..2 (0 .. 340, CHECK TIME 200 RESET) 0 -70 0 334 140 309 (RushMove -40); frame 0 SET SPEED
    //    X 300 + HismarRushStoneBlast 109087025 at (400, 1); frame 3 (340) X 200 then x 0.9 at +70 .. +420; frame 4 (640) X 100; frame 10 (1200) X 0;
    //    frame 11 (1340) stand. RushStoneBlast: RushFinishFront_23.ani 3 frames 1600 ms, [ATTACK BOX] frame 1 (560 .. 960) 0 -80 0 560 160 330 (100).
    //  * 12 FlyRush: FlyRushReady.ani 15 frames 1920 ([UNINTERRUPTIBLE]): frame 5 (580) trigger 3 on (CHECK TIME 100 every character +200 berserk) until
    //    frame 12 (1560); frame 14 (1840): startY = top + (bot - top) / 4 if randomRange(0, 100) >= 50 else top + (bot - top) / 4 x 3; x < mapCenterX
    //    -> startX = map_left_x (facing right -> etc 37 FlyRushStart, left -> etc 36 FlyRushRotate), else startX = map_right_x (facing right -> 36,
    //    left -> 37). FlyRushRotate 450 (310 reverse + 37). FlyRushStart.ani 16 frames 2000: frames 3..6 (420 .. 800) ACCEL move to (startX, startY)
    //    z 1000; frame 7 (800) [GET TARGET RANDOM] 1 -> HismarFlyRushTarget 109106055 at (mapCenterX, target y) FOLLOWING TARGET 0 1 0 (chase warnings);
    //    frame 15 (1920) -> etc 38 FlyRushMove_0 (1200): frame 0 startY = the target object's y (< top + 10 -> top + 5, > bot - 10 -> bot - 5), TELEPORT
    //    (x, startY, 1000) ALLOW OUT MAP, the target -> ChaseEnd (REMOVE MOVE PARENT, destroyed 1500 ms later); frames 0..3 (0 .. 1120) OFFSET -900 0
    //    (out of the map); frame 4 (1120) -> etc 39 FlyRushMove_1 (390): frames 0..2 (0 .. 320) REVERSE ACCEL OFFSET 1500 0 z -> 0, [ATTACK BOX]es
    //    frames 0..3 (FlyRush_1 200, no RESET); frame 3 (320) -> etc 40 FlyRushMove_2 (1060): ON SET ACTION HismarFlyRushGroundGenerator 109107759 at
    //    (map_center_x, Hismar y) ARG map_left_x, map_right_x, dir, now, flyRushGroundRemainTime 5000; frames 0..6 (0 .. 980) ACCEL OFFSET 700;
    //    [ATTACK BOX] every frame (FlyRush_2 -10), CHECK TIME 300 RESET; frame 7 (980) -> etc 41 FlyRushEnd (780, frame 2 = 700 -> etc 42
    //    FlyRushEndRotate: 310 reverse + stand).
    //    GroundGenerator: ON SET ACTION three columns at createXOffset 100 / 380 / 660, then CHECK TIME 240 one more (+280 each) until map_left +
    //    offset > map_right (6 columns); a column = 2 HismarFlyRushGround 109106054 at (x + rr(-20, 20), y +-35) + 2 HismarFlyRush_Area_Generator
    //    109109454 at (x + rr(-20, 20) -+ 150, y -+ 90); plus HismarFlyRushGroundLineUp / Down 109107771 / 2 at (mapCenterX - 900 x dir, y -+ 75).
    //    FlyRushGround: Start (FlyRushBottomStart_00.ani 500 ms, box -150 -35 0 300 70 30) -> Loop (FlyRushBottomLoop_00, CHECK TIME 200 RESET) until
    //    startTime + remainTime <= dungeonTime() -> End (FlyRushBottomEnd_00.ani 1360 ms, frame 0 (0 .. 160) box -150 -40 0 300 80 200 explosion 25).
    // PROJECT RULES (minimal readings, marked 프로젝트 해석 where the data does not prove them):
    //  * round-1 readings: [CHECK TIME] N = elapsed > N (repeating for ATTACKRECT RESET / spawners), [CHECK TIME EX] N = >= N; SET CUSTOM ACTION
    //    without END at frame n = at frame n's start; SET SPEED = map px per second; mapCenterX() = map width / 2, mapCenterY() = DragonGeo.CentreY;
    //    rr / randomRange(a, b) = a + NextRandom() % (b - a + 1); passive objects are not clamped; an object faces like its creator unless told.
    //  * INTERPOLATION frames a..b = from frame a's start to frame b's end; ACCEL = u^2, REVERSE ACCEL = 1 - (1 - u)^2, default / PARABOLA = linear
    //    on the map (the z arc is drawn only). Hismar's z (FlyRush 1000) does not change who its boxes reach (미확인).
    //  * Rush (미확인 engine angle / tan sign): Hismar moves in a straight line toward the corner target (x 1000 px/s forward, y = the slope to the
    //    target), the x 1.1 steps scale x only (as written). ON MOVE COLLISION = the map rectangle clamps Hismar's y; IS END MAP RANGE CHECK 300 0 =
    //    Hismar within 300 px of the map's x end it is moving to. RushRotate keeps Hismar still (the engine's speed carry-over through the turn is
    //    미확인). The point-area hit = every player inside the quad at each CHECK TIME 100 fire (one hit per fire).
    //  * FlyRushReady frame 14 ends with an unconditional DO BEHAVIOR 'ME' 1 (Start) after the branch: which SET CUSTOM ACTION wins is 미확인 -> the
    //    branch is used (Rotate when facing the near wall).
    //  * HismarFlyRush_Area_Generator (HismarFlyCatch_Area_Generator.act, time limit 150): CHECK TIME EX 40 REPEAT 3 IMMEDIATE read as fires at 0 / 40 /
    //    80 ms, speed (1800, 0) forward by Hismar's facing (rotate ARG unset = 0).
    //  * GaugePlusArea [ARG] scale_bottom (1 / 1.2) only scales the drawn ring (미확인) -> the 100 px range is kept.
    public static class HismarRestoreRules
    {
        // DragonVar slots (BakalVarietyRules.VLen = 48)
        public const int VSlashReady = 28,
            VJumpReady = 29,
            VWhipReady = 30,
            VWingReady = 31,
            VRushReady = 32,
            VFlyReady = 33,
            VSlashes = 34,
            VJumps = 35,
            VWhips = 36,
            VWings = 37,
            VRushes = 38,
            VFlyRushes = 39,
            VPattern = 40, // Slash startPattern / Rush rushCount
            VAimX = 41, // Jump target dummy / Wing dummy / Rush corner / FlyRush start point (map px)
            VAimY = 42,
            VWarnDir = 43, // facing when the warnings were made
            VRushVy = 44, // RushMove y speed (px/s)
            VRushMul = 45, // RushMove x multiplier x 1000
            VSeg = 46, // last hit / spawner window
            VDist = 47; // Rush rushDistance (px)
        // dragon actions (DragonAction values; DragonSub = the sub-act)
        public const int ActSlash = 29, ActJump = 30, ActWhip = 31, ActWing = 32, ActRush = 33, ActFlyRush = 34;
        // ---- cooltimes (hismar.mob) ----
        public const int SlashCoolMs = 20000, JumpCoolMs = 10000, WhipCoolMs = 15000, WingCoolMs = 25000, WingInitMs = 15000, RushCoolMs = 25000, RushInitMs = 20000, FlyCoolMs = 30000, FlyInitMs = 20000;
        // ---- 0 Slash ----
        public const int SubReadyR = 0, SubReadyL = 1, SubRight = 2, SubLeft = 3;
        public const int SlashReadyMs = 560, RightMs = 1920, LeftMs = 2140, RightBox0 = 1000, LeftBox0 = 1000, SlashBox1 = 1120, RightAreaMs = 1000, LeftAreaMs = 1060;
        public const float SlashBonus = 50f;
        public static readonly short[] RightBoxes =
        {
            260, -40, -110, 60, 152, 500, 318, -30, -110, 60, 152, 440, 376, -20, -110, 60, 152, 420, 434, -10, -110, 60, 152, 400,
            493, 0, -110, 60, 152, 380, 551, 10, -110, 60, 152, 330, 612, 20, -110, 60, 152, 300
        };
        public static readonly short[] LeftBoxes =
        {
            260, -110, -110, 60, 152, 500, 318, -120, -110, 60, 152, 440, 376, -130, -110, 60, 152, 420, 434, -140, -110, 60, 152, 400,
            493, -150, -110, 60, 152, 380, 551, -160, -110, 60, 152, 330, 612, -170, -110, 60, 152, 300
        };
        // HismarSlash_Area 109109444: speed (trunc(2000 cos A), trunc(-1500 sin A)), time limit 250, CHECK TIME 40 -> GaugePlusArea (no MOVABLE POS ONLY)
        public const int SlashAreaLifeMs = 250, SlashAreaEveryMs = 40;
        public const float SlashAreaX = 150f, SlashAreaSpeedX = 2000f, SlashAreaSpeedY = -1500f;
        // SlashRight: (150, 98) / (150, -108) ARG -15; SlashLeft: (150, -98) / (150, 108) ARG 15
        public static readonly short[] RightAreaY = { 98, -108 }, LeftAreaY = { -98, 108 };
        public const int RightAngle = -15, LeftAngle = 15;
        // SIMPLE WARNINGs (frame 0 of SlashRight / SlashLeft): POS (240, y) ROTATE ANGLE -+10, 400 x 150 (POST 100) + two 400 x 46 YELLOW (Right POST 500)
        public const int SlashWarnTimeMs = 1200, SlashWarnPostMs = 100, SlashWarnPostYMs = 500;
        public const float SlashWarnX = 240f, SlashWarnW = 400f, SlashWarnH = 150f, SlashWarnYH = 46f;
        // ---- 2 JumpAttack ----
        public const int SubReady = 0, SubRotate = 1, SubAttack = 2;
        public const int JumpReadyMs = 560, RotateFlipMs = 310, JumpMove0 = 900, JumpMove1 = 1340, JumpBox0 = 1340, JumpBox1 = 1400, JumpBox2 = 1520, JumpEndMs = 2340;
        public const float JumpBonus = 40f, JumpOffsetX = 350f, JumpZ = 100f, JumpAreaY = 123f;
        public static readonly short[] JumpBoxF8 = { 122, -80, 0, 398, 160, 280 }, JumpBoxF9 = { 122, -80, 0, 473, 160, 280, 122, -80, 0, 507, 160, 280 };
        // HismarJumpAttack_Area 109109447: speed (trunc(2000 cos A), trunc(-1000 sin A)), time limit 350, CHECK TIME 50, MOVABLE POS ONLY
        public const int JumpAreaLifeMs = 350, JumpAreaEveryMs = 50;
        public const float JumpAreaSpeedX = 2000f;
        // warnings (JumpAttackReady.act frame 0, TIME 1500 POST 100): TARGET -230 (500 x 200, +-123 500 x 46 YELLOW) / rotate TARGET -277 (507 x 160)
        public const int JumpWarnTimeMs = 1500, JumpWarnPostMs = 100;
        public const float JumpWarnX = -230f, JumpWarnW = 500f, JumpWarnH = 200f, JumpWarnRotX = -277f, JumpWarnRotW = 507f, JumpWarnRotH = 160f, JumpWarnYW = 500f, JumpWarnYH = 46f;
        // ---- 6 WhipTail ----
        public const int WhipReadyMs = 750, WhipBox0 = 1440, WhipBox1 = 1520, WhipEndMs = 1700, WhipObjMs = 1440;
        public const float WhipBonus = 10f, WhipDummyX = 50f, WhipAreaX = 50f, WhipAreaY = 98f;
        public static readonly short[] WhipBox = { -715, -50, 0, 610, 100, 200 };
        public const int DummyHit0 = 0, DummyHit1 = 240, DummyExp0 = 1152, DummyExp1 = 1392, DummyLifeMs = 1700;
        public const float DummyBonus = 12f, DummyExpBonus = 60f;
        public static readonly short[] DummyBox = { -847, -75, 0, 608, 150, 180 }, DummyExpBox = { -919, -75, 0, 680, 150, 204 };
        // HismarTailArea_Generator 109109455 ARG 180: speed (trunc(2000 cos A), trunc(700 sin A)), time limit 400, CHECK TIME 40, MOVABLE POS ONLY
        public const int TailAreaLifeMs = 400, TailAreaEveryMs = 40;
        public const float TailAreaSpeedX = 2000f;
        // warnings (WhipTailReady.act frame 0, TIME 1800): PARENT -810 700 x 150 POST 100, -810 +-98 700 x 46 POST 500 YELLOW
        public const int WhipWarnTimeMs = 1800, WhipWarnPostMs = 100, WhipWarnPostYMs = 500;
        public const float WhipWarnX = -810f, WhipWarnW = 700f, WhipWarnH = 150f, WhipWarnYH = 46f, WhipWarnY = 98f;
        // ---- 7 WingAttack ----
        public const int WingReadyMs = 660, WingObjMs = 1220, WingMove0 = 1220, WingMove1 = 1880, WingBox0 = 1880, WingBox1 = 2020, WingEndMs = 2160;
        public const float WingBonus = 30f, WingBackPx = 370f, WingEdgePx = 300f, WingZ = 50f;
        public static readonly short[] WingBoxes = { -350, -40, 0, 700, 80, 50, -260, -80, 0, 520, 160, 50, -140, -110, 0, 280, 220, 50 };
        public const int WindMoveMs = 1000, WindLifeMs = 1000, WindResetMs = 100, WindFrameMs = 80;
        public const float WindPx = 1500f, WindBonus = 30f;
        public static readonly short[] WindBoxF0 = { -100, -200, 0, 200, 400, 30 }, WindBoxF1 = { -100, -200, 0, 200, 400, 80 };
        // warnings: rotate PARENT -1500 1500 x 400 TIME 1400 POST 100; else PARENT 0 1500 x 400 TIME 1800 POST 100; WingAttack frame 0 circle 700 TIME 1460 POST 100
        public const int WingWarnRotTimeMs = 1400, WingWarnTimeMs = 1800, WingWarnPostMs = 100, WingCircleTimeMs = 1460, WingCircleSize = 700;
        public const float WingWarnW = 1500f, WingWarnH = 400f;
        // ---- 9 Rush ----
        public const int SubStart = 0, SubMove = 1, SubRushRotate = 2, SubFinish = 3;
        public const int RushMax = 3, RushStartMs = 1220, RushRotateMs = 120, RushFinishMs = 1340, RushWindowMs = 100, RushEndCheckMs = 10;
        public const float RushSpeedX = 1000f, RushMul = 1.1f, RushEndRange = 300f, RushCornerIn = 20f, RushQuadLen = 350f, RushQuadHalf = 70f, RushAreaY = 100f, RushBonus = -40f;
        public static readonly int[] RushMulMs = { 200, 400, 600 };
        public const int RushWarnTimeMs = 800, RushWarnPostMs = 100;
        public const float RushWarnH = 140f, RushWarnYH = 50f, RushWarnY = 95f;
        public static readonly short[] RushEndBox = { 0, -70, 0, 334, 140, 309 };
        public const int RushEndBox1 = 340, RushEndReset = 200, StoneHit0 = 560, StoneHit1 = 960, StoneLifeMs = 1600;
        public const float StoneX = 400f, StoneY = 1f, StoneBonus = 100f;
        public static readonly short[] StoneBox = { 0, -80, 0, 560, 160, 330 };
        // ---- 12 FlyRush ----
        public const int SubFlyReady = 0, SubFlyRotate = 1, SubFlyStart = 2, SubMove0 = 3, SubMove1 = 4, SubMove2 = 5, SubFlyEnd = 6, SubFlyEndRotate = 7;
        public const int FlyReadyMs = 1840, FlyFeedFromMs = 580, FlyFeedToMs = 1560, FlyFeedAdd = 200, FlyRotateMs = 310, FlyStartMs = 1920, FlyStart0 = 420, FlyStart1 = 800,
            FlyTargetMs = 800, Move0Ms = 1120, Move1Ms = 320, Move2Ms = 980, FlyEndMs = 700, FlyEndRotateMs = 310;
        public const float FlyZ = 1000f, Move0Px = -900f, Move1Px = 1500f, Move2Px = 700f;
        public static readonly short[][] Move1Boxes =
        {
            new short[] { -280, -50, 0, 680, 100, 453 },
            new short[] { -311, -50, 45, 746, 100, 329 },
            new short[] { -353, -50, 18, 760, 100, 293 }
        };
        public static readonly int[] Move1BoxMs = { 0, 60, 120, 320 };
        public static readonly short[][] Move2Boxes =
        {
            new short[] { -250, -50, 0, 679, 100, 282 },
            new short[] { -196, -50, 0, 658, 100, 241 },
            new short[] { -202, -50, 0, 666, 100, 236 },
            new short[] { -208, -50, 0, 664, 100, 232 },
            new short[] { -208, -50, 0, 670, 100, 248 },
            new short[] { -193, -50, 0, 652, 100, 264 },
            new short[] { -247, -50, 0, 674, 100, 282 }
        };
        public const int Move2FrameMs = 140, Move2ResetMs = 300;
        public const float Fly1Bonus = 200f, Fly2Bonus = -10f;
        // hismar.mob vars (map px)
        public const float MapLeft = 0f, MapRight = 1567f, MapTop = 125f, MapBot = 450f, GenCentreX = 670f;
        public const int TargetEndMs = 1500, TargetWarnTimeMs = 2000, TargetWarnPostMs = 100;
        public const float TargetWarnX = -750f, TargetWarnW = 1800f, TargetWarnH = 150f, TargetWarnYH = 40f, TargetWarnY = 95f;
        // ground generator
        public const float GenWidth = 280f, GenHeight = 35f, GenOffset0 = 100f, GenRandomX = 20f, GenAreaX = 150f, GenAreaY = 90f, LineX = 900f, LineY = 75f;
        public const int GenEveryMs = 240, GroundRemainMs = 5000, GroundStartMs = 500, GroundResetMs = 200, GroundEndMs = 1360, GroundExpMs = 160, LineStartMs = 528, LineEndMs = 520;
        public const float GroundBonus = -81f, GroundExpBonus = 25f, FlyAreaSpeed = 1800f;
        public static readonly short[] GroundBox = { -150, -35, 0, 300, 70, 30 }, GroundExpBox = { -150, -40, 0, 300, 80, 200 };
        public static readonly int[] FlyAreaMs = { 0, 40, 80 };
    }

    public partial class RaidSimulation
    {
        public const int DragonActHismarSlash = HismarRestoreRules.ActSlash,
            DragonActHismarJump = HismarRestoreRules.ActJump,
            DragonActHismarWhip = HismarRestoreRules.ActWhip,
            DragonActHismarWing = HismarRestoreRules.ActWing,
            DragonActHismarRush = HismarRestoreRules.ActRush,
            DragonActHismarFlyRush = HismarRestoreRules.ActFlyRush;
        public const string HismarHitSlash = "HismarSlashHit",
            HismarHitJump = "HismarJumpAttackHit",
            HismarHitWhip = "HismarWhipTailHit",
            HismarHitWhipDummy = "HismarWhipTailDummyHit",
            HismarHitWing = "HismarWingAttackHit",
            HismarHitWind = "HismarWingWindHit",
            HismarHitRush = "HismarRushHit",
            HismarHitStone = "HismarRushStoneHit",
            HismarHitFlyRush = "HismarFlyRushHit",
            HismarHitGround = "HismarFlyRushGroundHit";

        public static bool HismarRestoreKind(NabelObjectiveKind k) => k == NabelObjectiveKind.HismarWhipDummy
            || k == NabelObjectiveKind.HismarWingWind
            || k == NabelObjectiveKind.HismarRushStone
            || k == NabelObjectiveKind.HismarFlyTarget
            || k == NabelObjectiveKind.HismarFlyGroundGen
            || k == NabelObjectiveKind.HismarFlyGround
            || k == NabelObjectiveKind.HismarFlyLine;

        // [UNINTERRUPTIBLE] acts of this round (jumpattack / jumpattackrotate, wingattack / wingattackrotate, every Rush and FlyRush act)
        bool HismarRestoreUninterruptible => DragonAction == DragonActHismarJump && DragonSub != HismarRestoreRules.SubReady
            || DragonAction == DragonActHismarWing && DragonSub != HismarRestoreRules.SubReady
            || DragonAction == DragonActHismarRush
            || DragonAction == DragonActHismarFlyRush;

        // [init cooltime]s (called from BakalVarietyInitCooltimes at Hismar's incoming); 0 / 2 / 6 start ready
        void HismarRestoreInitCooltimes()
        {
            DragonVar[HismarRestoreRules.VSlashReady] = TickIndex;
            DragonVar[HismarRestoreRules.VJumpReady] = TickIndex;
            DragonVar[HismarRestoreRules.VWhipReady] = TickIndex;
            DvCool(HismarRestoreRules.VWingReady, HismarRestoreRules.WingInitMs);
            DvCool(HismarRestoreRules.VRushReady, HismarRestoreRules.RushInitMs);
            DvCool(HismarRestoreRules.VFlyReady, HismarRestoreRules.FlyInitMs);
        }

        // hismar.ai picks of this round: true = started (the pick is in cooltime -> the ai returns -1 -> false)
        bool TryStartHismarRestore(int pick)
        {
            switch (pick)
            {
                case 0:
                    if (!DvReady(HismarRestoreRules.VSlashReady)) return false;
                    StartHismarSlash();
                    return true;
                case 2:
                    if (!DvReady(HismarRestoreRules.VJumpReady) || HrFarthest() == null) return false;
                    StartHismarJump();
                    return true;
                case 6:
                    if (!DvReady(HismarRestoreRules.VWhipReady)) return false;
                    StartHismarWhip();
                    return true;
                case 7:
                    if (!DvReady(HismarRestoreRules.VWingReady)) return false;
                    StartHismarWing();
                    return true;
                case 9:
                    if (!DvReady(HismarRestoreRules.VRushReady)) return false;
                    StartHismarRush();
                    return true;
                case 12:
                    if (!DvReady(HismarRestoreRules.VFlyReady)) return false;
                    StartHismarFlyRush();
                    return true;
            }

            return false;
        }

        Vector2 HrPx() => DragonRules.Px(CurrentDragonGeo, Boss.Position);

        void HrSetPx(float x, float y, bool clamp)
        {
            var g = CurrentDragonGeo;
            var w = DragonRules.World(g, x, y);
            Boss.Position = clamp ? DragonRules.Clamp(g, w) : w;
        }

        void HrEnd()
        {
            SetDragonAction(DragonActStay);
            DragonNextThink = TickIndex;
        }

        static float HrAccel(float u) => u * u;
        static float HrRevAccel(float u) => 1f - (1f - u) * (1f - u);

        // an area spawner object (Slash / JumpAttack / TailArea): ARG rotate A, speed (trunc(sx cos A) mirrored by facing, trunc(sy sin A)) px/s
        void HrGpArea(float offX, float offY, int angle, float sx, float sy, int everyMs, int lifeMs, bool movable)
        {
            var b = HrPx();
            double r = angle * Math.PI / 180.0;
            float vx = (float)Math.Truncate(sx * Math.Cos(r)), vy = (float)Math.Truncate(sy * Math.Sin(r));

            if (DragonFacing < 0)
            {
                vx = -vx;
            }

            HismarGpLine(new Vector2(b.x + DragonFacing * offX, b.y + offY), vx, vy, 0, 0, everyMs, lifeMs, movable);
        }

        // the farthest living player of the boss room (GET TARGET 1 DISTANCE HIGH)
        PlayerState HrFarthest()
        {
            PlayerState best = null;
            float d = -1f;
            var g = CurrentDragonGeo;
            var s = HrPx();

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                var q = DragonRules.Px(g, p.Position);
                float dd = (q.x - s.x) * (q.x - s.x) + (q.y - s.y) * (q.y - s.y);

                if (dd > d)
                {
                    d = dd;
                    best = p;
                }
            }

            return best;
        }

        PlayerState HrRandomPlayer()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return null;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom && k-- == 0)
                {
                    return p;
                }
            }

            return null;
        }

        // =========================== 0 Slash ===========================
        void StartHismarSlash()
        {
            int pat = (int)(NextRandom() % 2u); // randomRange(0, 1)
            SetDragonAction(DragonActHismarSlash);
            SetDragonSub(pat == 0 ? HismarRestoreRules.SubReadyR : HismarRestoreRules.SubReadyL);
            DvCool(HismarRestoreRules.VSlashReady, HismarRestoreRules.SlashCoolMs);
            DragonVar[HismarRestoreRules.VSlashes]++;
            DragonVar[HismarRestoreRules.VPattern] = pat;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("HismarSlashReady", Boss.Position, DragonFacing, -1);
        }

        void StepHismarSlash()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case HismarRestoreRules.SubReadyR:
                case HismarRestoreRules.SubReadyL:
                    if (t >= HismarRestoreRules.SlashReadyMs)
                    {
                        HrSlashSub(DragonSub == HismarRestoreRules.SubReadyR ? HismarRestoreRules.SubRight : HismarRestoreRules.SubLeft);
                    }

                    return;
                case HismarRestoreRules.SubRight:
                    if (t >= HismarRestoreRules.RightBox0 && t < HismarRestoreRules.SlashBox1)
                    {
                        DragonBodyBoxes(HismarRestoreRules.RightBoxes, 0, HismarRestoreRules.SlashBonus, HismarHitSlash);
                    }

                    if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= HismarRestoreRules.RightAreaMs)
                    {
                        DragonVar[BakalVarietyRules.VMade] = 1;

                        for (int k = 0; k < 2; k++)
                        {
                            HrGpArea(HismarRestoreRules.SlashAreaX, HismarRestoreRules.RightAreaY[k], HismarRestoreRules.RightAngle, HismarRestoreRules.SlashAreaSpeedX,
                                HismarRestoreRules.SlashAreaSpeedY, HismarRestoreRules.SlashAreaEveryMs, HismarRestoreRules.SlashAreaLifeMs, false);
                        }
                    }

                    if (t >= HismarRestoreRules.RightMs)
                    {
                        if (DragonVar[HismarRestoreRules.VPattern] == 0) HrSlashSub(HismarRestoreRules.SubLeft);
                        else HrEnd();
                    }

                    return;
                default:
                    if (t >= HismarRestoreRules.LeftBox0 && t < HismarRestoreRules.SlashBox1)
                    {
                        DragonBodyBoxes(HismarRestoreRules.LeftBoxes, 1, HismarRestoreRules.SlashBonus, HismarHitSlash);
                    }

                    if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= HismarRestoreRules.LeftAreaMs)
                    {
                        DragonVar[BakalVarietyRules.VMade] = 1;

                        for (int k = 0; k < 2; k++)
                        {
                            HrGpArea(HismarRestoreRules.SlashAreaX, HismarRestoreRules.LeftAreaY[k], HismarRestoreRules.LeftAngle, HismarRestoreRules.SlashAreaSpeedX,
                                HismarRestoreRules.SlashAreaSpeedY, HismarRestoreRules.SlashAreaEveryMs, HismarRestoreRules.SlashAreaLifeMs, false);
                        }
                    }

                    if (t >= HismarRestoreRules.LeftMs)
                    {
                        if (DragonVar[HismarRestoreRules.VPattern] == 1) HrSlashSub(HismarRestoreRules.SubRight);
                        else HrEnd();
                    }

                    return;
            }
        }

        void HrSlashSub(int sub)
        {
            SetDragonSub(sub);
            DragonBodyHits = 0;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit(sub == HismarRestoreRules.SubRight ? "HismarSlashRight" : "HismarSlashLeft", Boss.Position, DragonFacing, -1);
        }

        // =========================== 2 JumpAttack ===========================
        void StartHismarJump()
        {
            var tg = HrFarthest();
            var g = CurrentDragonGeo;
            var tp = DragonRules.Px(g, tg.Position);
            var b = HrPx();
            SetDragonAction(DragonActHismarJump);
            DvCool(HismarRestoreRules.VJumpReady, HismarRestoreRules.JumpCoolMs);
            DragonVar[HismarRestoreRules.VJumps]++;
            DragonVar[HismarRestoreRules.VAimX] = (int)Math.Round(tp.x); // HismarTargetDummy 109087018 at the target
            DragonVar[HismarRestoreRules.VAimY] = (int)Math.Round(tp.y);
            DragonVar[HismarRestoreRules.VWarnDir] = DragonFacing;
            DragonVar[BakalVarietyRules.VMade] = 0;
            bool behind = tp.x >= b.x && DragonFacing < 0 || tp.x < b.x && DragonFacing > 0;
            SetDragonSub(behind ? HismarRestoreRules.SubRotate : HismarRestoreRules.SubReady);
            Emit("HismarJumpReady", Boss.Position, DragonFacing, -1);
        }

        void StepHismarJump()
        {
            int t = DragonSubMs;

            if (DragonSub == HismarRestoreRules.SubReady || DragonSub == HismarRestoreRules.SubRotate)
            {
                bool rot = DragonSub == HismarRestoreRules.SubRotate;

                if (t >= (rot ? HismarRestoreRules.RotateFlipMs : HismarRestoreRules.JumpReadyMs))
                {
                    if (rot)
                    {
                        DragonFacing = -DragonFacing;
                    }

                    SetDragonSub(HismarRestoreRules.SubAttack);
                    SetDvFrom();
                    DragonBodyHits = 0;
                    var dst = DragonRules.Px(CurrentDragonGeo, DragonRules.Clamp(CurrentDragonGeo, DragonRules.World(
                        CurrentDragonGeo,
                        DragonVar[HismarRestoreRules.VAimX] - DragonFacing * HismarRestoreRules.JumpOffsetX,
                        DragonVar[HismarRestoreRules.VAimY])));
                    DragonVar[BakalVarietyRules.VToX] = (int)Math.Round(dst.x);
                    DragonVar[BakalVarietyRules.VToY] = (int)Math.Round(dst.y);
                    Emit("HismarJumpAttack", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            if (t >= HismarRestoreRules.JumpMove0)
            {
                float u = SrFrac(t, HismarRestoreRules.JumpMove0, HismarRestoreRules.JumpMove1);
                float fx = DragonVar[BakalVarietyRules.VFromX], fy = DragonVar[BakalVarietyRules.VFromY];
                HrSetPx(fx + (DragonVar[BakalVarietyRules.VToX] - fx) * u, fy + (DragonVar[BakalVarietyRules.VToY] - fy) * u, true);
            }

            if (t >= HismarRestoreRules.JumpBox0 && t < HismarRestoreRules.JumpBox1)
            {
                DragonBodyBoxes(HismarRestoreRules.JumpBoxF8, 0, HismarRestoreRules.JumpBonus, HismarHitJump);
            }
            else if (t >= HismarRestoreRules.JumpBox1 && t < HismarRestoreRules.JumpBox2)
            {
                DragonBodyBoxes(HismarRestoreRules.JumpBoxF9, 1, HismarRestoreRules.JumpBonus, HismarHitJump);
            }

            if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= HismarRestoreRules.JumpBox0)
            {
                DragonVar[BakalVarietyRules.VMade] = 1; // frame 8: two HismarJumpAttack_Area at (0, +-123) ARG 0
                HrGpArea(0f, HismarRestoreRules.JumpAreaY, 0, HismarRestoreRules.JumpAreaSpeedX, 0f, HismarRestoreRules.JumpAreaEveryMs, HismarRestoreRules.JumpAreaLifeMs, true);
                HrGpArea(0f, -HismarRestoreRules.JumpAreaY, 0, HismarRestoreRules.JumpAreaSpeedX, 0f, HismarRestoreRules.JumpAreaEveryMs, HismarRestoreRules.JumpAreaLifeMs, true);
            }

            if (t >= HismarRestoreRules.JumpEndMs)
            {
                HrEnd();
            }
        }

        // =========================== 6 WhipTail ===========================
        void StartHismarWhip()
        {
            SetDragonAction(DragonActHismarWhip);
            SetDragonSub(HismarRestoreRules.SubReady);
            DvCool(HismarRestoreRules.VWhipReady, HismarRestoreRules.WhipCoolMs);
            DragonVar[HismarRestoreRules.VWhips]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("HismarWhipTailReady", Boss.Position, DragonFacing, -1);
        }

        void StepHismarWhip()
        {
            int t = DragonSubMs;

            if (DragonSub == HismarRestoreRules.SubReady)
            {
                if (t >= HismarRestoreRules.WhipReadyMs)
                {
                    SetDragonSub(HismarRestoreRules.SubAttack);
                    DragonBodyHits = 0;
                    Emit("HismarWhipTail", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            if (t >= HismarRestoreRules.WhipBox0 && t < HismarRestoreRules.WhipBox1)
            {
                DragonBodyBoxes(HismarRestoreRules.WhipBox, 0, HismarRestoreRules.WhipBonus, HismarHitWhip);
            }

            if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= HismarRestoreRules.WhipObjMs)
            {
                DragonVar[BakalVarietyRules.VMade] = 1;
                var o = SpawnDragonObject(NabelObjectiveKind.HismarWhipDummy, SkasaRawPoint(HismarRestoreRules.WhipDummyX, 0), DragonFacing);
                o.Counter = 0;
                o.Progress = 0;
                HrGpArea(HismarRestoreRules.WhipAreaX, HismarRestoreRules.WhipAreaY, 180, HismarRestoreRules.TailAreaSpeedX, 700f, HismarRestoreRules.TailAreaEveryMs, HismarRestoreRules.TailAreaLifeMs, true);
                HrGpArea(HismarRestoreRules.WhipAreaX, -HismarRestoreRules.WhipAreaY, 180, HismarRestoreRules.TailAreaSpeedX, 700f, HismarRestoreRules.TailAreaEveryMs, HismarRestoreRules.TailAreaLifeMs, true);
            }

            if (t >= HismarRestoreRules.WhipEndMs)
            {
                HrEnd();
            }
        }

        // =========================== 7 WingAttack ===========================
        void StartHismarWing()
        {
            var b = HrPx();
            float cx = CurrentDragonGeo.MapW * .5f;
            bool rot = b.x >= cx && DragonFacing > 0 || b.x < cx && DragonFacing < 0;
            SetDragonAction(DragonActHismarWing);
            SetDragonSub(rot ? HismarRestoreRules.SubRotate : HismarRestoreRules.SubReady);
            DvCool(HismarRestoreRules.VWingReady, HismarRestoreRules.WingCoolMs);
            DragonVar[HismarRestoreRules.VWings]++;
            DragonVar[HismarRestoreRules.VWarnDir] = DragonFacing;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("HismarWingReady", Boss.Position, DragonFacing, -1);
        }

        void StepHismarWing()
        {
            int t = DragonSubMs;

            if (DragonSub != HismarRestoreRules.SubAttack)
            {
                bool rot = DragonSub == HismarRestoreRules.SubRotate;

                if (t >= (rot ? HismarRestoreRules.RotateFlipMs : HismarRestoreRules.WingReadyMs))
                {
                    if (rot)
                    {
                        DragonFacing = -DragonFacing;
                    }

                    SetDragonSub(HismarRestoreRules.SubAttack);
                    SetDvFrom();
                    DragonBodyHits = 0;
                    DragonVar[BakalVarietyRules.VMade] = 0;
                    // frame 0: the dummy behind Hismar (370 px), at the map end when within 300 of it
                    float x = DragonVar[BakalVarietyRules.VFromX];
                    float tx = x - DragonFacing * HismarRestoreRules.WingBackPx;

                    if (DragonFacing > 0 && x - HismarRestoreRules.WingEdgePx <= HismarRestoreRules.MapLeft)
                    {
                        tx = HismarRestoreRules.MapLeft;
                    }
                    else if (DragonFacing < 0 && x + HismarRestoreRules.WingEdgePx >= HismarRestoreRules.MapRight)
                    {
                        tx = HismarRestoreRules.MapRight;
                    }

                    var dst = DragonRules.Px(CurrentDragonGeo, DragonRules.Clamp(CurrentDragonGeo, DragonRules.World(CurrentDragonGeo, tx, DragonVar[BakalVarietyRules.VFromY])));
                    DragonVar[BakalVarietyRules.VToX] = (int)Math.Round(dst.x);
                    DragonVar[BakalVarietyRules.VToY] = (int)Math.Round(dst.y);
                    Emit("HismarWingAttack", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= HismarRestoreRules.WingObjMs)
            {
                DragonVar[BakalVarietyRules.VMade] = 1; // frame 3: the wind object at Hismar, USE MY DIRECTION
                var o = SpawnDragonObject(NabelObjectiveKind.HismarWingWind, Boss.Position, DragonFacing);
                o.Anchor = Boss.Position;
                o.Destination = Boss.Position + new Vector2(DragonFacing * HismarRestoreRules.WindPx / DragonRules.PxX, 0);
                o.Counter = 0;
                o.Progress = 0;
            }

            if (t >= HismarRestoreRules.WingMove0)
            {
                float u = SrFrac(t, HismarRestoreRules.WingMove0, HismarRestoreRules.WingMove1);
                float fx = DragonVar[BakalVarietyRules.VFromX], fy = DragonVar[BakalVarietyRules.VFromY];
                HrSetPx(fx + (DragonVar[BakalVarietyRules.VToX] - fx) * u, fy + (DragonVar[BakalVarietyRules.VToY] - fy) * u, true);
            }

            if (t >= HismarRestoreRules.WingBox0 && t < HismarRestoreRules.WingBox1)
            {
                DragonBodyBoxes(HismarRestoreRules.WingBoxes, 0, HismarRestoreRules.WingBonus, HismarHitWing);
            }

            if (DragonVar[BakalVarietyRules.VMade] == 1 && t >= HismarRestoreRules.WingBox0)
            {
                DragonVar[BakalVarietyRules.VMade] = 2;
                HismarGpRing(HrPx()); // frame 10: GaugePlusArea CIRCLE 22 x 390, OFFSET 0 0
            }

            if (t >= HismarRestoreRules.WingEndMs)
            {
                HrEnd();
            }
        }

        // =========================== 9 Rush ===========================
        void StartHismarRush()
        {
            var b = HrPx();
            float cx = CurrentDragonGeo.MapW * .5f;
            bool start = b.x < cx && DragonFacing > 0 || b.x >= cx && DragonFacing < 0;
            SetDragonAction(DragonActHismarRush);
            DvCool(HismarRestoreRules.VRushReady, HismarRestoreRules.RushCoolMs);
            DragonVar[HismarRestoreRules.VRushes]++;
            DragonVar[HismarRestoreRules.VPattern] = 0; // rushCount
            Emit("HismarRushReady", Boss.Position, DragonFacing, -1);

            if (start)
            {
                HrRushStart();
            }
            else
            {
                SetDragonSub(HismarRestoreRules.SubRushRotate);
            }
        }

        void HrRushStart()
        {
            var g = CurrentDragonGeo;
            var b = HrPx();
            int n = DragonVar[HismarRestoreRules.VPattern];
            bool bottom = b.y >= g.CentreY;

            if ((n & 1) == 1)
            {
                bottom = !bottom; // rushCount 1 / 3: the other half
            }

            float tx = DragonFacing > 0 ? HismarRestoreRules.MapRight - HismarRestoreRules.RushCornerIn : HismarRestoreRules.MapLeft + HismarRestoreRules.RushCornerIn,
                ty = bottom ? HismarRestoreRules.MapBot - HismarRestoreRules.RushCornerIn : HismarRestoreRules.MapTop + HismarRestoreRules.RushCornerIn;
            float dx = Math.Max(1f, Math.Abs(tx - b.x));
            SetDragonSub(HismarRestoreRules.SubStart);
            DragonBodyHits = 0;
            DragonVar[HismarRestoreRules.VAimX] = (int)Math.Round(tx);
            DragonVar[HismarRestoreRules.VAimY] = (int)Math.Round(ty);
            DragonVar[HismarRestoreRules.VRushVy] = (int)Math.Round(HismarRestoreRules.RushSpeedX * (ty - b.y) / dx);
            DragonVar[HismarRestoreRules.VDist] = (int)Math.Round(Math.Sqrt((tx - b.x) * (tx - b.x) + (ty - b.y) * (ty - b.y)));
            DragonVar[HismarRestoreRules.VWarnDir] = DragonFacing;
            Emit("HismarRushStart", Boss.Position, DragonFacing, -1);
        }

        void StepHismarRush()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case HismarRestoreRules.SubStart:
                    if (t >= HismarRestoreRules.RushStartMs)
                    {
                        SetDragonSub(HismarRestoreRules.SubMove);
                        DragonVar[HismarRestoreRules.VPattern]++;
                        DragonVar[HismarRestoreRules.VRushMul] = 1000;
                        DragonVar[HismarRestoreRules.VSeg] = 0;
                        DragonVar[BakalVarietyRules.VMade] = 0;
                        Emit("HismarRushMove", Boss.Position, DragonFacing, -1);
                    }

                    return;
                case HismarRestoreRules.SubMove:
                    {
                        // x 1.1 at 200 / 400 / 600 ms (X AXIS only)
                        while (DragonVar[BakalVarietyRules.VMade] < HismarRestoreRules.RushMulMs.Length && t >= HismarRestoreRules.RushMulMs[DragonVar[BakalVarietyRules.VMade]])
                        {
                            DragonVar[BakalVarietyRules.VMade]++;
                            DragonVar[HismarRestoreRules.VRushMul] = (int)Math.Round(DragonVar[HismarRestoreRules.VRushMul] * HismarRestoreRules.RushMul);
                        }

                        float vx = DragonFacing * HismarRestoreRules.RushSpeedX * DragonVar[HismarRestoreRules.VRushMul] / 1000f, vy = DragonVar[HismarRestoreRules.VRushVy];
                        var b = HrPx();
                        float nx = b.x + vx * FixedStep, ny = b.y + vy * FixedStep;
                        var c = DragonRules.Px(g, DragonRules.Clamp(g, DragonRules.World(g, nx, ny)));
                        Boss.Position = DragonRules.World(g, c.x, c.y);
                        bool collide = Math.Abs(c.y - ny) > .01f || Math.Abs(c.x - nx) > .01f;
                        // CHECK TIME 100 (repeating): ATTACKRECT RESET + 2 GaugePlusArea at (0, -+100) + the point-area hit
                        int w = t <= 0 ? 0 : (t - 1) / HismarRestoreRules.RushWindowMs; // elapsed > 100 k

                        if (w > DragonVar[HismarRestoreRules.VSeg])
                        {
                            DragonVar[HismarRestoreRules.VSeg] = w;
                            HismarGpAt(TickIndex, c.x, c.y - HismarRestoreRules.RushAreaY);
                            HismarGpAt(TickIndex, c.x, c.y + HismarRestoreRules.RushAreaY);
                            HrRushQuadHits(c, vx, vy);
                        }

                        bool end = t > HismarRestoreRules.RushEndCheckMs
                            && (DragonFacing > 0 ? c.x >= g.MapW - HismarRestoreRules.RushEndRange : c.x <= HismarRestoreRules.RushEndRange);

                        if (end || collide)
                        {
                            SetDragonSub(HismarRestoreRules.SubRushRotate);
                            Emit("HismarRushImpact", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                case HismarRestoreRules.SubRushRotate:
                    if (t >= HismarRestoreRules.RushRotateMs)
                    {
                        DragonFacing = -DragonFacing; // frame 2 SET DIRECTION REVERSE

                        if (DragonVar[HismarRestoreRules.VPattern] >= HismarRestoreRules.RushMax)
                        {
                            SetDragonSub(HismarRestoreRules.SubFinish);
                            DragonBodyHits = 0;
                            SetDvFrom();
                            var o = SpawnDragonObject(NabelObjectiveKind.HismarRushStone, SkasaRawPoint(HismarRestoreRules.StoneX, HismarRestoreRules.StoneY), DragonFacing);
                            o.Counter = 0;
                            Emit("HismarRushFinish", Boss.Position, DragonFacing, -1);
                        }
                        else
                        {
                            HrRushStart();
                        }
                    }

                    return;
                default:
                    {
                        // RushFinish: [ATTACK BOX] 0 .. 340 (RESET at 200); SET SPEED X 300 / 200 (x 0.9 at +70 .. +420 from 340) / 100 at 640 / 0 at 1200
                        if (t < HismarRestoreRules.RushEndBox1)
                        {
                            DragonBodyBoxes(HismarRestoreRules.RushEndBox, t < HismarRestoreRules.RushEndReset ? 0 : 1, HismarRestoreRules.RushBonus, HismarHitRush);
                        }

                        float run = HrFinishRun(t);
                        HrSetPx(DragonVar[BakalVarietyRules.VFromX] + DragonFacing * run, DragonVar[BakalVarietyRules.VFromY], true);

                        if (t >= HismarRestoreRules.RushFinishMs)
                        {
                            HrEnd();
                        }

                        return;
                    }
            }
        }

        // px travelled after t ms of RushFinish (piecewise speeds, integrated per ms)
        public static float HrFinishRun(int t)
        {
            float run = 0f;

            for (int ms = 0; ms < Math.Min(t, 1200); ms++)
            {
                float v;

                if (ms < 340)
                {
                    v = 300f;
                }
                else if (ms < 640)
                {
                    v = 200f;

                    for (int k = 410; k <= ms && k < 640; k += 70)
                    {
                        v *= .9f;
                    }
                }
                else
                {
                    v = 100f;

                    for (int k = 690; k <= ms && k <= 760; k += 70)
                    {
                        v *= .9f;
                    }
                }

                run += v / 1000f;
            }

            return run;
        }

        // IS IN POINT AREA: the quad 350 px along the rush direction, 140 wide, from Hismar's feet
        void HrRushQuadHits(Vector2 c, float vx, float vy)
        {
            var g = CurrentDragonGeo;
            float len = (float)Math.Sqrt(vx * vx + vy * vy);

            if (len < 1e-3f)
            {
                return;
            }

            float ux = vx / len, uy = vy / len;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!CanBeHit(p) || p.RoomId != BossRoom)
                {
                    continue;
                }

                var q = DragonRules.Px(g, p.Position);
                float dx = q.x - c.x, dy = q.y - c.y;
                float s = Math.Abs(ux) < 1e-3f ? -1f : dx / (ux * HismarRestoreRules.RushQuadLen);

                if (s >= 0f && s <= 1f && Math.Abs(dy - s * HismarRestoreRules.RushQuadLen * uy) <= HismarRestoreRules.RushQuadHalf)
                {
                    DragonHit(p, HismarRestoreRules.RushBonus, HismarHitRush, 0);
                }
            }
        }

        // =========================== 12 FlyRush ===========================
        void StartHismarFlyRush()
        {
            SetDragonAction(DragonActHismarFlyRush);
            SetDragonSub(HismarRestoreRules.SubFlyReady);
            DvCool(HismarRestoreRules.VFlyReady, HismarRestoreRules.FlyCoolMs);
            DragonVar[HismarRestoreRules.VFlyRushes]++;
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("HismarFlyRushReady", Boss.Position, DragonFacing, -1);
        }

        void StepHismarFlyRush()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case HismarRestoreRules.SubFlyReady:
                    {
                        int e = TickIndex - DragonSubTick - DragonRules.Ticks(HismarRestoreRules.FlyFeedFromMs);

                        if (e > 0 && e % DragonRules.Ticks(HismarBerserkRules.CheckMs) == 0 && t < HismarRestoreRules.FlyFeedToMs)
                        {
                            HismarFeedAll(HismarRestoreRules.FlyFeedAdd); // trigger 3 (frames 5..12), CHECK TIME 100 -> +200 (the WideExplosionReady reading)
                        }

                        if (t >= HismarRestoreRules.FlyReadyMs)
                        {
                            float top = HismarRestoreRules.MapTop, bot = HismarRestoreRules.MapBot;
                            float sy = SrRange(0, 100) >= 50 ? top + (bot - top) / 4f : top + (bot - top) / 4f * 3f;
                            var b = HrPx();
                            bool left = b.x < g.MapW * .5f;
                            DragonVar[HismarRestoreRules.VAimX] = (int)(left ? HismarRestoreRules.MapLeft : HismarRestoreRules.MapRight);
                            DragonVar[HismarRestoreRules.VAimY] = (int)Math.Round(sy);
                            bool start = left ? DragonFacing > 0 : DragonFacing < 0;

                            if (start)
                            {
                                HrFlySub(HismarRestoreRules.SubFlyStart);
                            }
                            else
                            {
                                HrFlySub(HismarRestoreRules.SubFlyRotate);
                            }
                        }

                        return;
                    }
                case HismarRestoreRules.SubFlyRotate:
                    if (t >= HismarRestoreRules.FlyRotateMs)
                    {
                        DragonFacing = -DragonFacing;
                        HrFlySub(HismarRestoreRules.SubFlyStart);
                    }

                    return;
                case HismarRestoreRules.SubFlyStart:
                    if (t >= HismarRestoreRules.FlyStart0)
                    {
                        float u = HrAccel(SrFrac(t, HismarRestoreRules.FlyStart0, HismarRestoreRules.FlyStart1));
                        float fx = DragonVar[BakalVarietyRules.VFromX], fy = DragonVar[BakalVarietyRules.VFromY];
                        HrSetPx(fx + (DragonVar[HismarRestoreRules.VAimX] - fx) * u, fy + (DragonVar[HismarRestoreRules.VAimY] - fy) * u, false);
                    }

                    if (DragonVar[BakalVarietyRules.VMade] == 0 && t >= HismarRestoreRules.FlyTargetMs)
                    {
                        DragonVar[BakalVarietyRules.VMade] = 1;
                        var p = HrRandomPlayer();

                        if (p != null)
                        {
                            var q = DragonRules.Px(g, p.Position);
                            var o = SpawnDragonObject(NabelObjectiveKind.HismarFlyTarget, DragonRules.World(g, g.MapW * .5f, q.y), DragonFacing);
                            o.Variant = p.Id; // FOLLOWING TARGET 0 1 0
                            o.State = 0;
                            Emit("HismarFlyRushTarget", p.Position, 0, p.Id);
                        }
                    }

                    if (t >= HismarRestoreRules.FlyStartMs)
                    {
                        // FlyRushMove_0 frame 0: startY = the target object's y, clamped; TELEPORT (x, startY); the target -> ChaseEnd
                        float sy = DragonVar[HismarRestoreRules.VAimY];

                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.HismarFlyTarget && o.State == 0)
                            {
                                float y = DragonRules.Px(g, o.Position).y;
                                sy = y < HismarRestoreRules.MapTop + 10f ? HismarRestoreRules.MapTop + 5f : y > HismarRestoreRules.MapBot - 10f ? HismarRestoreRules.MapBot - 5f : y;
                                o.State = 1;
                                o.StateStartTick = TickIndex;
                            }
                        }

                        HrSetPx(HrPx().x, sy, false);
                        HrFlySub(HismarRestoreRules.SubMove0);
                    }

                    return;
                case HismarRestoreRules.SubMove0:
                    HrSetPx(DragonVar[BakalVarietyRules.VFromX] + DragonFacing * HismarRestoreRules.Move0Px * SrFrac(t, 0, HismarRestoreRules.Move0Ms), DragonVar[BakalVarietyRules.VFromY], false);

                    if (t >= HismarRestoreRules.Move0Ms)
                    {
                        HrFlySub(HismarRestoreRules.SubMove1);
                    }

                    return;
                case HismarRestoreRules.SubMove1:
                    HrSetPx(DragonVar[BakalVarietyRules.VFromX] + DragonFacing * HismarRestoreRules.Move1Px * HrRevAccel(SrFrac(t, 0, HismarRestoreRules.Move1Ms)), DragonVar[BakalVarietyRules.VFromY], false);

                    for (int f = 0; f < 3; f++)
                    {
                        if (t >= HismarRestoreRules.Move1BoxMs[f] && t < HismarRestoreRules.Move1BoxMs[f + 1])
                        {
                            DragonBodyBoxes(HismarRestoreRules.Move1Boxes[f], 0, HismarRestoreRules.Fly1Bonus, HismarHitFlyRush); // no RESET: one hit list
                        }
                    }

                    if (t >= HismarRestoreRules.Move1Ms)
                    {
                        HrFlySub(HismarRestoreRules.SubMove2);
                        HrFlyGroundGenerator();
                    }

                    return;
                case HismarRestoreRules.SubMove2:
                    {
                        HrSetPx(DragonVar[BakalVarietyRules.VFromX] + DragonFacing * HismarRestoreRules.Move2Px * HrAccel(SrFrac(t, 0, HismarRestoreRules.Move2Ms)), DragonVar[BakalVarietyRules.VFromY], false);
                        int f = Math.Min(HismarRestoreRules.Move2Boxes.Length - 1, t / HismarRestoreRules.Move2FrameMs);
                        int w = Math.Min(4, t <= HismarRestoreRules.Move2ResetMs ? 0 : (t - 1) / HismarRestoreRules.Move2ResetMs); // CHECK TIME 300 RESET (elapsed > 300 k)

                        if (t < HismarRestoreRules.Move2Ms)
                        {
                            DragonBodyBoxes(HismarRestoreRules.Move2Boxes[f], 1 + w, HismarRestoreRules.Fly2Bonus, HismarHitFlyRush);
                        }

                        if (t >= HismarRestoreRules.Move2Ms)
                        {
                            HrFlySub(HismarRestoreRules.SubFlyEnd);
                        }

                        return;
                    }
                case HismarRestoreRules.SubFlyEnd:
                    if (t >= HismarRestoreRules.FlyEndMs)
                    {
                        HrFlySub(HismarRestoreRules.SubFlyEndRotate);
                    }

                    return;
                default:
                    if (t >= HismarRestoreRules.FlyEndRotateMs)
                    {
                        DragonFacing = -DragonFacing;
                        // back on the map (the move ends inside it; a clamp guards an odd start)
                        Boss.Position = DragonRules.Clamp(g, Boss.Position);
                        HrEnd();
                    }

                    return;
            }
        }

        void HrFlySub(int sub)
        {
            SetDragonSub(sub);
            SetDvFrom();
            DragonVar[BakalVarietyRules.VMade] = 0;
            Emit("HismarFlyRush" + sub, Boss.Position, DragonFacing, -1);
        }

        // FlyRushMove_2 ON SET ACTION: HismarFlyRushGroundGenerator at (map_center_x, Hismar y)
        void HrFlyGroundGenerator()
        {
            var g = CurrentDragonGeo;
            var b = HrPx();
            var o = SpawnDragonObject(NabelObjectiveKind.HismarFlyGroundGen, DragonRules.World(g, HismarRestoreRules.GenCentreX, b.y), DragonFacing);
            o.Counter = 0; // columns made
            o.NextActionTick = TickIndex + DragonRules.Ticks(HismarRestoreRules.GroundRemainMs); // moveStartTime + remainTime

            for (int k = 0; k < 2; k++)
            {
                // LineUp / LineDown at (mapCenterX - 900 x dir, y -+ 75)
                var l = SpawnDragonObject(
                    NabelObjectiveKind.HismarFlyLine,
                    DragonRules.World(g, g.MapW * .5f - HismarRestoreRules.LineX * DragonFacing, b.y + (k == 0 ? -HismarRestoreRules.LineY : HismarRestoreRules.LineY)),
                    DragonFacing);
                l.Variant = k;
                l.NextActionTick = TickIndex + DragonRules.Ticks(HismarRestoreRules.GroundRemainMs);
            }

            for (int k = 0; k < 3; k++)
            {
                HrFlyColumn(o);
            }
        }

        void HrFlyColumn(NabelObjective gen)
        {
            var g = CurrentDragonGeo;
            float y = DragonRules.Px(g, gen.Position).y, off = HismarRestoreRules.GenOffset0 + gen.Counter * HismarRestoreRules.GenWidth;
            int dir = gen.Direction;
            float baseX = dir > 0 ? HismarRestoreRules.MapLeft + off : HismarRestoreRules.MapRight - off;
            int rnd = (int)HismarRestoreRules.GenRandomX;
            gen.Counter++;

            for (int k = 0; k < 2; k++)
            {
                float x = baseX + SrRange(-rnd, rnd);
                var o = SpawnDragonObject(NabelObjectiveKind.HismarFlyGround, DragonRules.World(g, x, y + (k == 0 ? HismarRestoreRules.GenHeight : -HismarRestoreRules.GenHeight)), dir);
                o.Counter = 0;
                o.Progress = -1;
                o.State = 0;
                o.NextActionTick = gen.NextActionTick;
            }

            for (int k = 0; k < 2; k++)
            {
                // HismarFlyRush_Area_Generator at (x + rr -+ 150, y -+ (2 x 35 + 20)): GaugePlusArea at 0 / 40 / 80 ms, 1800 px/s forward
                float x = baseX + SrRange(-rnd, rnd) - dir * HismarRestoreRules.GenAreaX;
                float ay = y + (k == 0 ? -HismarRestoreRules.GenAreaY : HismarRestoreRules.GenAreaY);

                for (int j = 0; j < HismarRestoreRules.FlyAreaMs.Length; j++)
                {
                    int ms = HismarRestoreRules.FlyAreaMs[j];
                    HismarGpAt(TickIndex + HismarGpTicks(ms), x + DragonFacing * HismarRestoreRules.FlyAreaSpeed * ms / 1000f, ay);
                }
            }
        }

        // =========================== objects (every tick in a dragon boss room) ===========================
        void UpdateHismarRestoreObjects()
        {
            var g = CurrentDragonGeo;
            bool dead = false;
            int count = EldirObjects.Count;

            for (int i = 0; i < count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !HismarRestoreKind(o.Kind))
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.SpawnTick);
                var c = DragonRules.Px(g, o.Position);

                switch (o.Kind)
                {
                    case NabelObjectiveKind.HismarWhipDummy:
                        if (ms >= HismarRestoreRules.DummyHit0 && ms < HismarRestoreRules.DummyHit1)
                        {
                            SrBoxHits(o, c, HismarRestoreRules.DummyBox, HismarRestoreRules.DummyBonus, HismarHitWhipDummy);
                        }
                        else if (ms >= HismarRestoreRules.DummyExp0 && ms < HismarRestoreRules.DummyExp1)
                        {
                            if (o.Progress == 0)
                            {
                                o.Progress = 1; // frame 2: ATTACKRECT RESET + CHANGE ATTACKINFO
                                o.Counter = 0;
                            }

                            SrBoxHits(o, c, HismarRestoreRules.DummyExpBox, HismarRestoreRules.DummyExpBonus, HismarHitWhipDummy);
                        }

                        if (ms >= HismarRestoreRules.DummyLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.HismarWingWind:
                        {
                            o.Position = o.Anchor + (o.Destination - o.Anchor) * SrFrac(ms, 0, HismarRestoreRules.WindMoveMs);
                            c = DragonRules.Px(g, o.Position);
                            int w = ms <= HismarRestoreRules.WindResetMs ? 0 : (ms - 1) / HismarRestoreRules.WindResetMs; // CHECK TIME 100 RESET

                            if (w != o.Progress)
                            {
                                o.Progress = w;
                                o.Counter = 0;
                            }

                            var box = (ms / HismarRestoreRules.WindFrameMs & 1) == 0 ? HismarRestoreRules.WindBoxF0 : HismarRestoreRules.WindBoxF1;
                            SrBoxHits(o, c, box, HismarRestoreRules.WindBonus, HismarHitWind);

                            if (ms > HismarRestoreRules.WindLifeMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.HismarRushStone:
                        if (ms >= HismarRestoreRules.StoneHit0 && ms < HismarRestoreRules.StoneHit1)
                        {
                            SrBoxHits(o, c, HismarRestoreRules.StoneBox, HismarRestoreRules.StoneBonus, HismarHitStone);
                        }

                        if (ms >= HismarRestoreRules.StoneLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.HismarFlyTarget:
                        if (o.State == 0)
                        {
                            for (int k = 0; k < Players.Count; k++)
                            {
                                var p = Players[k];

                                if (p.Id == o.Variant && p.RoomId == o.RoomId && !p.Departed)
                                {
                                    o.Position = DragonRules.World(g, c.x, DragonRules.Px(g, p.Position).y); // FOLLOWING TARGET 0 1 0 (y only)
                                }
                            }
                        }
                        else if (DragonRules.Ms(TickIndex - o.StateStartTick) > HismarRestoreRules.TargetEndMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.HismarFlyGroundGen:
                        {
                            // CHECK TIME 240 (repeating): one column; map_left + offset > map_right -> destroyed
                            while (o.Counter >= 3 && ms > (o.Counter - 2) * HismarRestoreRules.GenEveryMs
                                && HismarRestoreRules.GenOffset0 + o.Counter * HismarRestoreRules.GenWidth <= HismarRestoreRules.MapRight)
                            {
                                HrFlyColumn(o);
                            }

                            if (HismarRestoreRules.GenOffset0 + o.Counter * HismarRestoreRules.GenWidth > HismarRestoreRules.MapRight)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.HismarFlyGround:
                        {
                            if (o.State == 0 && ms >= HismarRestoreRules.GroundStartMs)
                            {
                                o.State = 1; // Start ends -> Loop
                                o.StateStartTick = TickIndex;
                                o.Counter = 0;
                                o.Progress = 0;
                            }

                            if (o.State == 1 && TickIndex >= o.NextActionTick)
                            {
                                o.State = 2; // startTime + remainTime <= dungeonTime() -> End
                                o.StateStartTick = TickIndex;
                                o.Counter = 0;
                            }

                            int a = DragonRules.Ms(TickIndex - o.StateStartTick);

                            if (o.State == 0)
                            {
                                SrBoxHits(o, c, HismarRestoreRules.GroundBox, HismarRestoreRules.GroundBonus, HismarHitGround);
                            }
                            else if (o.State == 1)
                            {
                                int w = a <= HismarRestoreRules.GroundResetMs ? 0 : (a - 1) / HismarRestoreRules.GroundResetMs;

                                if (w != o.Progress)
                                {
                                    o.Progress = w;
                                    o.Counter = 0;
                                }

                                SrBoxHits(o, c, HismarRestoreRules.GroundBox, HismarRestoreRules.GroundBonus, HismarHitGround);
                            }
                            else
                            {
                                if (a < HismarRestoreRules.GroundExpMs)
                                {
                                    SrBoxHits(o, c, HismarRestoreRules.GroundExpBox, HismarRestoreRules.GroundExpBonus, HismarHitGround);
                                }

                                if (a >= HismarRestoreRules.GroundEndMs)
                                {
                                    o.Active = false;
                                    dead = true;
                                }
                            }

                            break;
                        }
                    case NabelObjectiveKind.HismarFlyLine:
                        if (TickIndex >= o.NextActionTick + DragonRules.Ticks(HismarRestoreRules.LineEndMs))
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && HismarRestoreKind(o.Kind));
            }
        }
    }
}
