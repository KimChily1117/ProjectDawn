#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 3 (Research/bakal-dragons-restore-20261209/INVENTORY.md, report R3-SPIRAZZI.md): the missing ORIGINAL
    //  phase-1 attacks of 사룡 스피라찌 that Sparazzi_1Phase.lua already names -- 17 7_Poison_Breath, 21 ChaseDrop (standalone; until now only
    //  FBreath borrowed its art), 22 PoisonRain, 28 16_JumpDown. Until this round SpirazziLines treated them as "in cooltime" (next line).
    //  Server-authoritative, 60 Hz, deterministic (server RNG only). State: DragonVar slots 48..63 (BakalVarietyRules.VLen 48 -> 64; checkpointed,
    //  deep-copied in Clone, DawnRaidTransport copies it in place) + EldirObjects of the new NabelObjectiveKinds below. Damage = DragonEngineBonus(.atk
    //  [damage bonus]) through DragonHit. NOT built: phase 2 (o:cur_phase == 2 thorn circles of JumpDown_End), the main cycle (PoisonFume ->
    //  PoisonSock -> Glider, PoisonRain_End's main-pattern Spin), the poison appendage stack ([active status] poison of the .atk files), 13 TailStamp
    //  (no caller found: no SET ATTACK ACTION 13 / TailStamp_Start / setAction(13) anywhere in sparazzi/), 25 SpawnZombie / 26 ZombieFrenzy
    //  (spawnzombiesmoke SUMMON MONSTER 109015051 / 109015052 and zombiefrenzymanager drive real monsters; the dragon fight has no add-monster
    //  system -> those lines stay "in cooltime", the lua falls through to the next line).
    //  r3/*.txt (mob, atk, acts, objs, objs2, zombie). sparazzi.mob [cooltime] / [init cooltime] (ms): 17 = 80000 / 7500, 21 = 80000 / 4500,
    //  22 = 45000 / 7500, 28 = 60000 / 10000 (13 = 20000 / 3000, 25 = 75000 / 4500, 26 = 60000 / 6000 not built). Vars: Damage_Area_Size_Pressure 600,
    //  Damage_Area_Size_M_Jump 800, Poison_Breath_Count_Max 20, att_12_drop_time 6000, att_13_rain_time 6000, map_center_x 885, map_center_y 230,
    //  map_left_x 0, map_right_x 1770, map_top_y 0, map_bot_y 460. Sparazzi.atk: Poison_cloud_poison 50, Poison_cloud_bomb 300, Normal_Att_0 70
    //  (damage_pos etc attack info 6 = Pressure_Hit), Normal_Att_LAND 70 (etc attack info 10 = Land_Hit); chasedropbomb.atk 200,
    //  pressurecrack_hit.atk 300, bigdroppoison.atk 75 (the existing SpirazziDrop rule, RaidSimulation.DragonGimmicks21.cs).
    //
    //  * 17 PoisonBreath ([UNINTERRUPTIBLE] start): 7_Poison_Breath_Start (Poison_Breath_S_Body.ani 13 frames 2140 ms) frame 12 (1980 ms) -> etc 20
    //    8_Poison_Breath_Loop (720 ms loop): CHECK TIME 400 -> Poison_Breath_Count + 1 and one poison_cloud 109107657 at (150, 30) with
    //    8way/ThrowStone_<rs(1..8)>.ptl; CHECK TIME 200 count >= 20 -> etc 21 9_Poison_Breath_End (2760 ms): ON SET ACTION SIMPLE WARNING at PARENT,
    //    SIZE (600 - 300) x 2, TIME 660; frame 3 (660 ms) every summoned cloud -> Boom (SET CUSTOM ACTION 1) + damage_pos ARG (300, 6) Pressure_Hit.
    //    poison_cloud Cloud.act (PoisonCloud_01.ani 1120 loop): CHECK TIME 120 IS END MAP RANGE 50 5 -> a new rs(0..7) particle; CHECK TIME 120
    //    players with IS DAMAGE ENABLE, [DISTANCE] < 100, z < 100 -> APPEND HIT (Poison_cloud_poison 50) and the cloud -> Boom; CHECK TIME 1200 no
    //    player within 2000 -> DESTROY. Boom.act (PoisonCloudLast_00.ani 17 frames 2320 ms): stop particle, SIMPLE WARNING 150 x 2 TIME 1120; IS IN
    //    FRAME 1 5 (1120 .. 1660 ms) players not yet hit, [DISTANCE] < 150, z < 100 -> APPEND HIT (Poison_cloud_bomb 300); frame 16 (2260) DESTROY.
    //  * 21 ChaseDrop (every act [UNINTERRUPTIBLE]): Raid/ChaseDrop_Start (ChaseDrop_Start.ani 1640): frame 0 GET TARGET RANDOM max(1, alive / 2)
    //    -> chasedroptarget 109085186 following each; frame 8 (1520) -> etc 28 ChaseDrop_Loop: CHECK TIME 300 (from ON SET ACTION until CHECK TIME
    //    att_12_drop_time - 1500 = 4500 turns it off) a chasedrop 109085187 at every target, ARG is_remain_bottom 1; CHECK TIME 6000 -> etc 29
    //    ChaseDrop_End (3240): frame 7 (1140) every chasedrop -> chasedropbomb 109085188 at it + the drop's End. chasedroptarget: Start (260, frame 1
    //    -> Loop); Loop CHECK TIME 120 players within 100 without a target get one; leaves when Spirazzi is in neither the attack nor etc 28 (End
    //    ChaseDropTarget_02.ani frame 24 = 1440 ms DESTROY). chasedrop: SIMPLE WARNING 200, TIME 1200 POST 100; CHECK TIME 1200 -> Drop
    //    (PoisonRainBottomStart_00.ani 710: frame 0 ATTACKRECT ON, frame 2 OFF, frame 3 (650) -> Loop if is_remain_bottom else End); End
    //    (PoisonRainBottomEnd_00.ani, frame 1 = 500 ms DESTROY). chasedropbomb: PoisonRainExplosion_00.ani 840 ms, [ATTACK BOX] frame 0 (0 .. 60)
    //    -79 -60 -23 145 120 204 (200); frame 9 (760) DESTROY.
    //  * 22 PoisonRain ([UNINTERRUPTIBLE] Start / Loop): Raid/PoisonRain_Start (poisonRain_Start.ani 2240): frames 7..8 (1320 .. 1840) ACCEL to
    //    (map_right_x if x < map_center_x else map_left_x, map_center_y); frame 11 (2120) -> etc 30 PoisonRain_Loop: ON SET ACTION x < centre ->
    //    move to map_right_x over att_13_rain_time 6000 + poisonrainmanager 109085180 at the centre (FIX LEFT), else to map_left_x (FIX RIGHT); after
    //    the move (NEXT BEHAVIOR 3) SIMPLE WARNING at (885, 230) SIZE 1500 TIME 1500 POST 300; CHECK TIME 6000 the manager DESTROYs; CHECK TIME
    //    7500 -> etc 31 PoisonRain_End (poisonRain_End.ani 1280): frames 0..2 (0 .. 120) REVERSE ACCEL x to map_center_x (SET DIRECTION TO MAP XPOS);
    //    frame 3 (120) players at [DISTANCE] < 750 -> pressurecrack_hit 109085179 at each (bonus 300, destroyed ON ATTACK SUCCESS); frame 7 Spin only
    //    in the main pattern (not built) -> stand at 1280. poisonrainmanager (TargetMaker.ani 8 x 260 = 2080 loop): frames 1..6 + DELAY DO
    //    BEHAVIOR make chasedrops (ARG is_remain_bottom 0, harmless) at legacyRandom points of 6 map regions (x 0-590 / 590-1080 / 1080-1770,
    //    y 0-230 / 230-460), MOVABLE POS ONLY.
    //  * 28 JumpDown: 16_JumpDown_Start (JumpDown2.ani 29 frames 4360): frame 0 GET TARGET RANDOM 1 -> (JumpDown2_X, _Y) = the target's point, no
    //    player -> (rr(-500, 500), rr(-200, 200)); SIMPLE WARNING there SIZE (800 - 100) x 2 TIME 2300 POST 300; frame 19 (2440) TELEPORT there +
    //    damage_pos ARG (700, 10) Land_Hit; frame 20 (2480) trigger 10 RESET / ON: LIMIT 5 CHECK TIME 60 a bigdroppoison 109085182 ARG (2 = PARABOLA,
    //    getX - random(700) + 350, getY - (random(500) - 250), z, create_swamp 100); frame 21 (3080) -> etc 38 17_JumpDown_End (JumpDown.ani 29
    //    frames 5260): frame 0 SIMPLE WARNING at mid_pos SIZE 800 x 2 TIME 2800 POST 300 (mid_pos 109107642 is made by raid/proc.act at (map_center_x,
    //    map_center_y)); frame 17 (2940) SET DIRECTION LEFT; frame 19 (3020) TELEPORT (map_center_x + 200, map_center_y); frame 20 (3180) damage_pos
    //    ARG (800, 10) at mid_pos + LIMIT 10 CHECK TIME 60 bigdroppoison from PARENT 200; frame 18 thorn circles only in phase 2 (not built).
    //    Land_Hit.act: frame 0 players with IS DAMAGE ENABLE, [DISTANCE] < size, z < 150 -> APPEND HIT (Normal_Att_LAND 70).
    // PROJECT RULES (minimal readings, marked 프로젝트 해석 where the data does not prove them):
    //  * round-1 / 2 readings: [CHECK TIME] N = elapsed > N (repeating), SET CUSTOM ACTION at frame n = at frame n's start, rr / random / legacyRandom
    //    ends included, ACCEL = u^2, REVERSE ACCEL = 1 - (1 - u)^2, default = linear; z (fly / PARABOLA / TELEPORT z) is drawn only; [DISTANCE] =
    //    SkasaRules.Distance (y / 0.29).
    //  * damage_pos Pressure_Hit / Land_Hit: one hit per player at the object's frame 0 (the round-20 / BAKAL-VARIETY Pressure reading; the 60 ms
    //    LAST ATTACKSUCCESSES RESET re-hits and Pressure_Hit's ON ATTACK SUCCESS gacha are not modelled). Its 'TARGET' position inside a 'ME' behaviour
    //    is read as Spirazzi's own point (PoisonBreath End = Spirazzi, JumpDown Start = the landing point = the warning centre, JumpDown End = mid_pos).
    //  * poison_cloud motion (.ptl semantics 미확인): [move variable 1] a b of a straight-line axis = a speed in map px / s going a -> b over [changing
    //    term] 1000 ms and back ([ping pong]); x 100 -> -100, y -100 constant, rotated by [rotation angle] (45 x k, the map plane), x mirrored by
    //    Spirazzi's facing; [random range] 50 not applied; the cloud is clamped to the map rectangle; IS END MAP RANGE 50 5 = within 50 px of the
    //    map's x ends or 5 px of its y ends.
    //    hits). MOVABLE POS ONLY = a point off the walkable map is not made (as the thorns). The manager's frame triggers fire on every loop of
    //    TargetMaker.ani; a DELAY DO BEHAVIOR past the manager's DESTROY does not fire.
    //  * PoisonRain_End [ATTACK BOX] frames 0..2: the act has no [etc attack info] for etc 31 and the .mob no default -> no hit (미확인).
    //  * pressurecrack_hit (10 px box on the player, destroyed on its hit) = one hit on every damageable player within 750.
    public static class SpirazziRestoreRules
    {
        // DragonVar slots (BakalVarietyRules.VLen = 64)
        public const int VBreathReady = 48,
            VChaseReady = 49,
            VRainReady = 50,
            VJumpReady = 51,
            VBreaths = 52,
            VChases = 53,
            VRains = 54,
            VJumps = 55,
            VCount = 56, // PoisonBreath count / drops made / done flags
            VSeg = 57, // window counter of the current sub-act
            VAimX = 58, // JumpDown landing point / PoisonRain start-move edge (map px)
            VAimY = 59,
            VFromX = 60, // move start (map px)
            VFromY = 61,
            VToX = 62, // PoisonRain loop move end x
            VDone = 63; // one-shot flags of the current sub-act
        // dragon actions (DragonAction values; DragonSub = the sub-act)
        public const int ActPoisonBreath = 35, ActChaseDrop = 36, ActPoisonRain = 37, ActJumpDown = 38;
        // ---- cooltimes (sparazzi.mob) ----
        public const int BreathCoolMs = 80000, BreathInitMs = 7500, ChaseCoolMs = 80000, ChaseInitMs = 4500, RainCoolMs = 45000, RainInitMs = 7500, JumpCoolMs = 60000, JumpInitMs = 10000;
        // mob vars (map px)
        public const float MapCenterX = 885f, MapCenterY = 230f, MapLeft = 0f, MapRight = 1770f, MapTop = 0f, MapBot = 460f;
        public const int SubStart = 0, SubLoop = 1, SubEnd = 2;
        // ---- 17 PoisonBreath ----
        public const int BreathStartMs = 1980, BreathCloudEveryMs = 400, BreathCountMax = 20, BreathEndHitMs = 660, BreathEndMs = 2760;
        public const float CloudX = 150f, CloudY = 30f;
        public const float BreathPressRange = 300f, BreathPressZ = 150f, BreathPressBonus = 70f; // damage_pos ARG (600 - 300, 6); Normal_Att_0
        public const int BreathWarnSize = 600, BreathWarnTimeMs = 660;
        // poison_cloud 109107657
        public const float CloudSpeed = 100f, CloudRange = 100f, CloudZ = 100f, CloudBonus = 50f, CloudFar = 2000f, CloudEdgeX = 50f, CloudEdgeY = 5f;
        public const int CloudTermMs = 1000, CloudCheckMs = 120, CloudFarEvery = 10, CloudDirs = 8; // CHECK TIME 1200 = every 10th 120 window
        public const int BoomWarnMs = 1120, BoomHit0 = 1120, BoomHit1 = 1660, BoomLifeMs = 2260, BoomWarnSize = 300;
        public const float BoomRange = 150f, BoomZ = 100f, BoomBonus = 300f;
        // ---- 21 ChaseDrop ----
        public const int ChaseStartMs = 1520, ChaseDropEveryMs = 300, ChaseDropOffMs = 4500, ChaseLoopMs = 6000, ChaseBombMs = 1140, ChaseEndMs = 3240;
        public const int TargetStartMs = 200, TargetCheckMs = 120, TargetEndLifeMs = 1440;
        public const float TargetSpreadRange = 100f;
        public const int DropWarnSize = 200, DropWarnTimeMs = 1200, DropWarnPostMs = 100, DropAtMs = 1200, DropLoopAtMs = 650, DropEndLifeMs = 500;
        public const int BombHit1 = 60, BombLifeMs = 760;
        public const float BombBonus = 200f;
        public static readonly short[] BombBox = { -79, -60, -23, 145, 120, 204 };
        // ---- 22 PoisonRain ----
        public const int RainMove0 = 1320, RainMove1 = 1840, RainStartMs = 2120, RainTimeMs = 6000, RainEndAtMs = 7500, RainEndMove1 = 120, RainCrackMs = 120, RainEndMs = 1280;
        public const int RainWarnSize = 1500, RainWarnTimeMs = 1500, RainWarnPostMs = 300;
        public const float RainCrackRange = 750f, RainCrackBonus = 300f;
        // poisonrainmanager: TargetMaker.ani 8 x 260 loop; (ms in the cycle, region) of frames 1..6 + their DELAY DO BEHAVIORs
        public const int ManagerCycleMs = 2080;
        public static readonly short[] ManagerEvents =
        {
            260, 0, 740, 3, 1040, 5, // frame 1: 0, delay 480 -> 3, delay 780 -> 5
            520, 1, 880, 4, 680, 2, // frame 2: 1, 360 -> 4, 160 -> 2
            780, 1, 960, 2, 1300, 3, // frame 3: 1, 180 -> 2, 520 -> 3
            1040, 3, 1220, 4, 1560, 1, // frame 4: 3, 180 -> 4, 520 -> 1
            1300, 4, 1540, 2, 1660, 0, // frame 5: 4, 240 -> 2, 360 -> 0
            1560, 5, 2080, 3, 2280, 2 // frame 6: 5, 520 -> 3, 720 -> 2
        };
        // regions (x0, x1, y0, y1) of behaviours 0..5
        public static readonly short[] ManagerRegions = { 0, 590, 0, 230, 590, 1080, 0, 230, 1080, 1770, 0, 230, 0, 590, 230, 460, 590, 1080, 230, 460, 1080, 1770, 230, 460 };
        // ---- 28 JumpDown ----
        public const int JumpLandMs = 2440, JumpDropMs = 2480, JumpDropEveryMs = 60, JumpDrops = 5, JumpStartEndMs = 3080;
        public const int JumpWarnSize = 1400, JumpWarnTimeMs = 2300, JumpWarnPostMs = 300;
        public const float JumpLandRange = 700f, JumpNoPlayerX = 500f, JumpNoPlayerY = 200f;
        public const int EndFaceMs = 2940, EndTeleportMs = 3020, EndLandMs = 3180, EndDrops = 10, JumpEndMs = 5260;
        public const int EndWarnSize = 1600, EndWarnTimeMs = 2800, EndWarnPostMs = 300;
        public const float EndLandRange = 800f, EndTeleportDx = 200f, EndDropX = 200f;
        public const float LandZ = 150f, LandBonus = 70f; // Normal_Att_LAND
        public const int DropSpreadX = 700, DropSpreadY = 500;
    }

    public partial class RaidSimulation
    {
        public const int DragonActSpzPoisonBreath = SpirazziRestoreRules.ActPoisonBreath,
            DragonActSpzChaseDrop = SpirazziRestoreRules.ActChaseDrop,
            DragonActSpzPoisonRain = SpirazziRestoreRules.ActPoisonRain,
            DragonActSpzJumpDown = SpirazziRestoreRules.ActJumpDown;
        public const string SpirazziHitCloud = "SpirazziPoisonCloudHit",
            SpirazziHitCloudBoom = "SpirazziCloudBoomHit",
            SpirazziHitBreathPress = "SpirazziBreathPressureHit",
            SpirazziHitChaseBomb = "SpirazziChaseBombHit",
            SpirazziHitRainCrack = "SpirazziRainCrackHit",
            SpirazziHitJumpLand = "SpirazziJumpDownLandHit";

        public static bool SpirazziRestoreKind(NabelObjectiveKind k) => k == NabelObjectiveKind.SpirazziPoisonCloud
            || k == NabelObjectiveKind.SpirazziChaseTarget
            || k == NabelObjectiveKind.SpirazziChaseDrop
            || k == NabelObjectiveKind.SpirazziChaseBomb
            || k == NabelObjectiveKind.SpirazziRainManager;

        // [UNINTERRUPTIBLE] acts of this round (7_Poison_Breath_Start, every ChaseDrop act, PoisonRain_Start / _Loop)
        bool SpirazziRestoreUninterruptible => DragonAction == DragonActSpzPoisonBreath && DragonSub == SpirazziRestoreRules.SubStart
            || DragonAction == DragonActSpzChaseDrop
            || DragonAction == DragonActSpzPoisonRain && DragonSub != SpirazziRestoreRules.SubEnd;

        // [init cooltime]s (called from BakalVarietyInitCooltimes at Spirazzi's incoming)
        void SpirazziRestoreInitCooltimes()
        {
            DvCool(SpirazziRestoreRules.VBreathReady, SpirazziRestoreRules.BreathInitMs);
            DvCool(SpirazziRestoreRules.VChaseReady, SpirazziRestoreRules.ChaseInitMs);
            DvCool(SpirazziRestoreRules.VRainReady, SpirazziRestoreRules.RainInitMs);
            DvCool(SpirazziRestoreRules.VJumpReady, SpirazziRestoreRules.JumpInitMs);
            SpirazziPhase2InitCooltimes(); // 2026-12-09 restore round 4 (0 / 2 / 4 / 8 / 14, RaidSimulation.SpirazziPhase2.cs)
        }

        // Sparazzi_1Phase.lua lines of this round: true = started (in cooltime -> false = the next line)
        bool TryStartSpirazziRestore(int pick)
        {
            switch (pick)
            {
                case 17:
                    if (!DvReady(SpirazziRestoreRules.VBreathReady)) return false;
                    StartSpzPoisonBreath();
                    return true;
                case 21:
                    if (!DvReady(SpirazziRestoreRules.VChaseReady)) return false;
                    StartSpzChaseDrop();
                    return true;
                case 22:
                    if (!DvReady(SpirazziRestoreRules.VRainReady)) return false;
                    StartSpzPoisonRain();
                    return true;
                case 28:
                    if (!DvReady(SpirazziRestoreRules.VJumpReady)) return false;
                    StartSpzJumpDown();
                    return true;
            }

            return false;
        }

        void SpzrBegin(int action, int readySlot, int coolMs, int countSlot, string emit)
        {
            SetDragonAction(action);
            DvCool(readySlot, coolMs);
            DragonVar[countSlot]++;
            SpzrSub(SpirazziRestoreRules.SubStart);
            Emit(emit, Boss.Position, DragonFacing, -1);
        }

        void SpzrSub(int sub)
        {
            SetDragonSub(sub);
            DragonVar[SpirazziRestoreRules.VSeg] = 0;
            DragonVar[SpirazziRestoreRules.VCount] = 0;
            DragonVar[SpirazziRestoreRules.VDone] = 0;
        }

        // windows of a repeating [CHECK TIME] n passed at t ms (elapsed > n k)
        static int SpzrWindows(int t, int every) => t <= 0 ? 0 : (t - 1) / every;

        bool SpzrOnce(int bit)
        {
            if ((DragonVar[SpirazziRestoreRules.VDone] & bit) != 0)
            {
                return false;
            }

            DragonVar[SpirazziRestoreRules.VDone] |= bit;
            return true;
        }

        // damage_pos (Pressure_Hit / Land_Hit): players with IS DAMAGE ENABLE, [DISTANCE] < range and z < zMax, one hit each (PROJECT RULE)
        void SpzrAreaHit(Vector2 cPx, float range, float zMax, float bonus, string tag, int src)
        {
            var g = CurrentDragonGeo;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= zMax)
                {
                    continue;
                }

                if (SkasaRules.Distance(DragonRules.Px(g, p.Position), cPx) < range)
                {
                    DragonHit(p, bonus, tag, src);
                }
            }
        }

        // a bigdroppoison 109085182 (move_type 2) from `fromPx` to (x0 - random(700) + 350, y0 - (random(500) - 250)): the round-21 SpirazziDrop (big)
        void SpzrBigDrop(Vector2 fromPx, float x0, float y0)
        {
            var g = CurrentDragonGeo;
            float x = x0 - NextRandom() % (uint)SpirazziRestoreRules.DropSpreadX + SpirazziRestoreRules.DropSpreadX / 2,
                y = y0 - ((NextRandom() % (uint)SpirazziRestoreRules.DropSpreadY) - SpirazziRestoreRules.DropSpreadY / 2);
            var o = SpawnDragonObject(NabelObjectiveKind.SpirazziDrop, DragonRules.World(g, x, y), DragonFacing);
            o.Variant = 1;
            o.Anchor = DragonRules.World(g, fromPx.x, fromPx.y);
            o.Counter = 0;
        }

        // =========================== 17 PoisonBreath ===========================
        void StartSpzPoisonBreath()
        {
            SpzrBegin(DragonActSpzPoisonBreath, SpirazziRestoreRules.VBreathReady, SpirazziRestoreRules.BreathCoolMs, SpirazziRestoreRules.VBreaths, "SpirazziPoisonBreathStart");
        }

        void StepSpzPoisonBreath()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case SpirazziRestoreRules.SubStart:
                    if (t >= SpirazziRestoreRules.BreathStartMs)
                    {
                        SpzrSub(SpirazziRestoreRules.SubLoop);
                        Emit("SpirazziPoisonBreathLoop", Boss.Position, DragonFacing, -1);
                    }

                    return;
                case SpirazziRestoreRules.SubLoop:
                    {
                        int w = SpzrWindows(t, SpirazziRestoreRules.BreathCloudEveryMs);

                        while (DragonVar[SpirazziRestoreRules.VSeg] < w)
                        {
                            DragonVar[SpirazziRestoreRules.VSeg]++;
                            DragonVar[SpirazziRestoreRules.VCount]++; // Breath_Count_UP
                            var o = SpawnDragonObject(NabelObjectiveKind.SpirazziPoisonCloud, SkasaRawPoint(SpirazziRestoreRules.CloudX, SpirazziRestoreRules.CloudY), DragonFacing);
                            o.Variant = (int)(NextRandom() % SpirazziRestoreRules.CloudDirs); // rs(3 .. 10) = ThrowStone_1 .. _8
                            o.State = 0;
                            o.Counter = 0;
                            o.Progress = 0;
                            o.NextActionTick = TickIndex; // particle start
                        }

                        if (DragonVar[SpirazziRestoreRules.VCount] >= SpirazziRestoreRules.BreathCountMax)
                        {
                            SpzrSub(SpirazziRestoreRules.SubEnd);
                            Emit("SpirazziPoisonBreathEnd", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                default:
                    if (t >= SpirazziRestoreRules.BreathEndHitMs && SpzrOnce(1))
                    {
                        // frame 3: every summoned cloud -> Boom; damage_pos (300, 6) Pressure_Hit
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.SpirazziPoisonCloud && o.State == 0)
                            {
                                SpzrBoom(o);
                            }
                        }

                        SpzrAreaHit(HrPx(), SpirazziRestoreRules.BreathPressRange, SpirazziRestoreRules.BreathPressZ, SpirazziRestoreRules.BreathPressBonus, SpirazziHitBreathPress, DragonActSpzPoisonBreath);
                        Emit("SpirazziPoisonBreathPressure", Boss.Position, DragonFacing, -1);
                    }

                    if (t >= SpirazziRestoreRules.BreathEndMs)
                    {
                        HrEnd();
                    }

                    return;
            }
        }

        void SpzrBoom(NabelObjective o)
        {
            o.State = 1;
            o.StateStartTick = TickIndex;
            o.Counter = 0;
        }

        // the cloud's speed (map px / s) at `ms` since its particle started (PROJECT RULE reading, see the header)
        static Vector2 SpzrCloudVelocity(int dirIndex, int facing, int ms)
        {
            int u = ms % (2 * SpirazziRestoreRules.CloudTermMs);
            float f = u < SpirazziRestoreRules.CloudTermMs ? u / (float)SpirazziRestoreRules.CloudTermMs : (2 * SpirazziRestoreRules.CloudTermMs - u) / (float)SpirazziRestoreRules.CloudTermMs;
            float vx = SpirazziRestoreRules.CloudSpeed - 2f * SpirazziRestoreRules.CloudSpeed * f, vy = -SpirazziRestoreRules.CloudSpeed;
            double r = dirIndex * 45 * Math.PI / 180.0;
            float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            float rx = vx * c - vy * s, ry = vx * s + vy * c;
            return new Vector2(facing < 0 ? -rx : rx, ry);
        }

        // =========================== 21 ChaseDrop ===========================
        void StartSpzChaseDrop()
        {
            SpzrBegin(DragonActSpzChaseDrop, SpirazziRestoreRules.VChaseReady, SpirazziRestoreRules.ChaseCoolMs, SpirazziRestoreRules.VChases, "SpirazziChaseDropStart");
            // frame 0: GET TARGET RANDOM max(1, partyAliveMemberCount() / 2) -> a chasedroptarget following each
            int alive = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                {
                    alive++;
                }
            }

            int want = Math.Max(1, alive / 2), picked = 0;

            for (int i = 0; i < Players.Count && picked < want; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                // selection sampling: each remaining eligible player is taken with probability (want - picked) / (eligible left)
                int left = 0;

                for (int k = i; k < Players.Count; k++)
                {
                    var q = Players[k];

                    if (q.Hp > 0 && !q.Departed && q.RoomId == BossRoom)
                    {
                        left++;
                    }
                }

                if (NextRandom() % (uint)left < (uint)(want - picked))
                {
                    SpzrTargetOn(p);
                    picked++;
                }
            }
        }

        void SpzrTargetOn(PlayerState p)
        {
            var o = SpawnDragonObject(NabelObjectiveKind.SpirazziChaseTarget, p.Position, DragonFacing);
            o.OwnerId = p.Id;
            o.State = 0;
            o.Progress = 0;
        }

        void StepSpzChaseDrop()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case SpirazziRestoreRules.SubStart:
                    if (t >= SpirazziRestoreRules.ChaseStartMs)
                    {
                        SpzrSub(SpirazziRestoreRules.SubLoop);
                        Emit("SpirazziChaseDropLoop", Boss.Position, DragonFacing, -1);
                    }

                    return;
                case SpirazziRestoreRules.SubLoop:
                    {
                        // CHECK TIME 300 while trigger 1 is on (off at CHECK TIME 4500, the later trigger of the same tick)
                        int w = Math.Min(SpzrWindows(t, SpirazziRestoreRules.ChaseDropEveryMs), SpirazziRestoreRules.ChaseDropOffMs / SpirazziRestoreRules.ChaseDropEveryMs);

                        while (DragonVar[SpirazziRestoreRules.VSeg] < w)
                        {
                            DragonVar[SpirazziRestoreRules.VSeg]++;
                            int n = EldirObjects.Count;

                            for (int i = 0; i < n; i++)
                            {
                                var tg = EldirObjects[i];

                                if (tg.Active && tg.Kind == NabelObjectiveKind.SpirazziChaseTarget)
                                {
                                    SpzrChaseDrop(tg.Position, 1);
                                }
                            }
                        }

                        if (t > SpirazziRestoreRules.ChaseLoopMs)
                        {
                            SpzrSub(SpirazziRestoreRules.SubEnd);
                            Emit("SpirazziChaseDropEnd", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                default:
                    if (t >= SpirazziRestoreRules.ChaseBombMs && SpzrOnce(1))
                    {
                        // frame 7: every chasedrop -> a chasedropbomb at it + the drop's End
                        int n = EldirObjects.Count;

                        for (int i = 0; i < n; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.SpirazziChaseDrop && o.State != 3)
                            {
                                var b = SpawnDragonObject(NabelObjectiveKind.SpirazziChaseBomb, o.Position, 1);
                                b.Counter = 0;
                                o.State = 3;
                                o.StateStartTick = TickIndex;
                            }
                        }

                        Emit("SpirazziChaseDropBomb", Boss.Position, DragonFacing, -1);
                    }

                    if (t >= SpirazziRestoreRules.ChaseEndMs)
                    {
                        HrEnd();
                    }

                    return;
            }
        }

        void SpzrChaseDrop(Vector2 at, int remain)
        {
            var o = SpawnDragonObject(NabelObjectiveKind.SpirazziChaseDrop, at, 1);
            o.Variant = remain; // is_remain_bottom
            o.State = 0;
        }

        // =========================== 22 PoisonRain ===========================
        void StartSpzPoisonRain()
        {
            SpzrBegin(DragonActSpzPoisonRain, SpirazziRestoreRules.VRainReady, SpirazziRestoreRules.RainCoolMs, SpirazziRestoreRules.VRains, "SpirazziPoisonRainStart");
            var b = HrPx();
            DragonVar[SpirazziRestoreRules.VFromX] = (int)Math.Round(b.x);
            DragonVar[SpirazziRestoreRules.VFromY] = (int)Math.Round(b.y);
            DragonVar[SpirazziRestoreRules.VAimX] = (int)(b.x < SpirazziRestoreRules.MapCenterX ? SpirazziRestoreRules.MapRight : SpirazziRestoreRules.MapLeft);
            DragonVar[SpirazziRestoreRules.VAimY] = (int)SpirazziRestoreRules.MapCenterY;
        }

        void StepSpzPoisonRain()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case SpirazziRestoreRules.SubStart:
                    if (t >= SpirazziRestoreRules.RainMove0)
                    {
                        float u = HrAccel(SrFrac(t, SpirazziRestoreRules.RainMove0, SpirazziRestoreRules.RainMove1));
                        float x0 = DragonVar[SpirazziRestoreRules.VFromX], y0 = DragonVar[SpirazziRestoreRules.VFromY];
                        HrSetPx(x0 + (DragonVar[SpirazziRestoreRules.VAimX] - x0) * u, y0 + (DragonVar[SpirazziRestoreRules.VAimY] - y0) * u, true);
                    }

                    if (t >= SpirazziRestoreRules.RainStartMs)
                    {
                        SpzrSub(SpirazziRestoreRules.SubLoop);
                        var b = HrPx();
                        bool left = b.x < SpirazziRestoreRules.MapCenterX;
                        DragonVar[SpirazziRestoreRules.VFromX] = (int)Math.Round(b.x);
                        DragonVar[SpirazziRestoreRules.VFromY] = (int)Math.Round(b.y);
                        DragonVar[SpirazziRestoreRules.VToX] = (int)(left ? SpirazziRestoreRules.MapRight : SpirazziRestoreRules.MapLeft);
                        var g = CurrentDragonGeo;
                        var m = SpawnDragonObject(
                            NabelObjectiveKind.SpirazziRainManager,
                            DragonRules.World(g, SpirazziRestoreRules.MapCenterX, SpirazziRestoreRules.MapCenterY),
                            left ? -1 : 1); // FIX LEFT / RIGHT
                        m.Progress = 0;
                        Emit("SpirazziPoisonRainLoop", Boss.Position, DragonFacing, -1);
                    }

                    return;
                case SpirazziRestoreRules.SubLoop:
                    {
                        float x0 = DragonVar[SpirazziRestoreRules.VFromX];
                        HrSetPx(x0 + (DragonVar[SpirazziRestoreRules.VToX] - x0) * SrFrac(t, 0, SpirazziRestoreRules.RainTimeMs), DragonVar[SpirazziRestoreRules.VFromY], true);

                        if (t > SpirazziRestoreRules.RainTimeMs && SpzrOnce(1))
                        {
                            // CHECK TIME att_13_rain_time: the manager DESTROYs
                            for (int i = 0; i < EldirObjects.Count; i++)
                            {
                                var o = EldirObjects[i];

                                if (o.Active && o.Kind == NabelObjectiveKind.SpirazziRainManager)
                                {
                                    o.Active = false;
                                }
                            }

                            EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.SpirazziRainManager);
                        }

                        if (t > SpirazziRestoreRules.RainEndAtMs)
                        {
                            SpzrSub(SpirazziRestoreRules.SubEnd);
                            var b = HrPx();
                            DragonVar[SpirazziRestoreRules.VFromX] = (int)Math.Round(b.x);

                            if (Math.Abs(SpirazziRestoreRules.MapCenterX - b.x) > .5f)
                            {
                                DragonFacing = SpirazziRestoreRules.MapCenterX > b.x ? 1 : -1; // SET DIRECTION TO MAP XPOS
                            }

                            Emit("SpirazziPoisonRainEnd", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                default:
                    {
                        float x0 = DragonVar[SpirazziRestoreRules.VFromX];
                        float u = HrRevAccel(SrFrac(t, 0, SpirazziRestoreRules.RainEndMove1));
                        HrSetPx(x0 + (SpirazziRestoreRules.MapCenterX - x0) * u, HrPx().y, true);

                        if (t >= SpirazziRestoreRules.RainCrackMs && SpzrOnce(1))
                        {
                            // frame 3: players at [DISTANCE] < 750 -> a pressurecrack_hit at each (one hit)
                            var c = HrPx();
                            var g = CurrentDragonGeo;

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (CanBeHit(p) && SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SpirazziRestoreRules.RainCrackRange)
                                {
                                    DragonHit(p, SpirazziRestoreRules.RainCrackBonus, SpirazziHitRainCrack, DragonActSpzPoisonRain);
                                }
                            }

                            Emit("SpirazziPoisonRainLand", Boss.Position, DragonFacing, -1);
                        }

                        if (t >= SpirazziRestoreRules.RainEndMs)
                        {
                            HrEnd();
                        }

                        return;
                    }
            }
        }

        // =========================== 28 JumpDown ===========================
        void StartSpzJumpDown()
        {
            SpzrBegin(DragonActSpzJumpDown, SpirazziRestoreRules.VJumpReady, SpirazziRestoreRules.JumpCoolMs, SpirazziRestoreRules.VJumps, "SpirazziJumpDownStart");
            var g = CurrentDragonGeo;
            var t = HrRandomPlayer();
            Vector2 aim;

            if (t != null)
            {
                aim = DragonRules.Px(g, t.Position);
            }
            else
            {
                aim = new Vector2(SrRange(-(int)SpirazziRestoreRules.JumpNoPlayerX, (int)SpirazziRestoreRules.JumpNoPlayerX), SrRange(-(int)SpirazziRestoreRules.JumpNoPlayerY, (int)SpirazziRestoreRules.JumpNoPlayerY));
            }

            aim = DragonRules.Px(g, DragonRules.Clamp(g, DragonRules.World(g, aim.x, aim.y)));
            DragonVar[SpirazziRestoreRules.VAimX] = (int)Math.Round(aim.x);
            DragonVar[SpirazziRestoreRules.VAimY] = (int)Math.Round(aim.y);
        }

        void StepSpzJumpDown()
        {
            int t = DragonSubMs;

            if (DragonSub == SpirazziRestoreRules.SubStart)
            {
                float ax = DragonVar[SpirazziRestoreRules.VAimX], ay = DragonVar[SpirazziRestoreRules.VAimY];

                if (t >= SpirazziRestoreRules.JumpLandMs && SpzrOnce(1))
                {
                    HrSetPx(ax, ay, true); // frame 19 TELEPORT
                    SpzrAreaHit(new Vector2(ax, ay), SpirazziRestoreRules.JumpLandRange, SpirazziRestoreRules.LandZ, SpirazziRestoreRules.LandBonus, SpirazziHitJumpLand, DragonActSpzJumpDown);
                    Emit("SpirazziJumpDownLand", Boss.Position, DragonFacing, -1);
                }

                SpzrDrops(t, SpirazziRestoreRules.JumpDropMs, SpirazziRestoreRules.JumpDrops, 0f);

                if (t >= SpirazziRestoreRules.JumpStartEndMs)
                {
                    SpzrSub(SpirazziRestoreRules.SubEnd);
                    Emit("SpirazziJumpDownEnd", Boss.Position, DragonFacing, -1);
                }

                return;
            }

            if (t >= SpirazziRestoreRules.EndFaceMs && SpzrOnce(1))
            {
                DragonFacing = -1; // frame 17 SET DIRECTION LEFT
            }

            if (t >= SpirazziRestoreRules.EndTeleportMs && SpzrOnce(2))
            {
                HrSetPx(SpirazziRestoreRules.MapCenterX + SpirazziRestoreRules.EndTeleportDx, SpirazziRestoreRules.MapCenterY, true);
            }

            if (t >= SpirazziRestoreRules.EndLandMs && SpzrOnce(4))
            {
                SpzrAreaHit(
                    new Vector2(SpirazziRestoreRules.MapCenterX, SpirazziRestoreRules.MapCenterY),
                    SpirazziRestoreRules.EndLandRange,
                    SpirazziRestoreRules.LandZ,
                    SpirazziRestoreRules.LandBonus,
                    SpirazziHitJumpLand,
                    DragonActSpzJumpDown);
                Emit("SpirazziJumpDownEndLand", Boss.Position, DragonFacing, -1);
            }

            SpzrDrops(t, SpirazziRestoreRules.EndLandMs, SpirazziRestoreRules.EndDrops, SpirazziRestoreRules.EndDropX);

            if (t >= SpirazziRestoreRules.JumpEndMs)
            {
                HrEnd();
            }
        }

        // trigger RESET / ON at `from`, LIMIT `limit`, CHECK TIME 60: a bigdroppoison from PARENT `offX` each fire
        void SpzrDrops(int t, int from, int limit, float offX)
        {
            if (t < from)
            {
                return;
            }

            int w = Math.Min(limit, SpzrWindows(t - from, SpirazziRestoreRules.JumpDropEveryMs));

            while (DragonVar[SpirazziRestoreRules.VCount] < w)
            {
                DragonVar[SpirazziRestoreRules.VCount]++;
                var b = HrPx();
                SpzrBigDrop(new Vector2(b.x + DragonFacing * offX, b.y), b.x, b.y);
            }
        }

        // =========================== objects ===========================
        void UpdateSpirazziRestoreObjects()
        {
            var g = CurrentDragonGeo;
            bool dead = false;
            int count = EldirObjects.Count;

            for (int i = 0; i < count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !SpirazziRestoreKind(o.Kind))
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.SpawnTick);

                switch (o.Kind)
                {
                    case NabelObjectiveKind.SpirazziPoisonCloud:
                        dead |= SpzrStepCloud(o, g, ms);
                        break;
                    case NabelObjectiveKind.SpirazziChaseTarget:
                        {
                            var p = Players.Find(q => q.Id == o.OwnerId);

                            if (p != null && o.State == 0)
                            {
                                o.Position = p.Position; // FOLLOWING TARGET 1 1 1
                            }

                            // the Loop act (from frame 1 of Start = 200 ms): CHECK TIME 120 spread / leave checks
                            int w = SpzrWindows(ms - SpirazziRestoreRules.TargetStartMs, SpirazziRestoreRules.TargetCheckMs);

                            while (o.Progress < w && o.State == 0)
                            {
                                o.Progress++;

                                if (DragonAction != DragonActSpzChaseDrop || DragonSub == SpirazziRestoreRules.SubEnd)
                                {
                                    o.State = 1; // the boss left the attack and etc 28 -> ChaseDropTarget_End
                                    o.StateStartTick = TickIndex;
                                    break;
                                }

                                SpzrSpreadTarget(o, g);
                            }

                            if (o.State == 1 && DragonRules.Ms(TickIndex - o.StateStartTick) >= SpirazziRestoreRules.TargetEndLifeMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.SpirazziChaseDrop:
                        {
                            int sm = DragonRules.Ms(TickIndex - o.StateStartTick);

                            if (o.State == 0 && ms > SpirazziRestoreRules.DropAtMs)
                            {
                                o.State = 1; // CHECK TIME 1200 -> Drop (harmless)
                                o.StateStartTick = TickIndex;
                            }
                            else if (o.State == 1 && sm >= SpirazziRestoreRules.DropLoopAtMs)
                            {
                                o.State = o.Variant == 1 ? 2 : 3; // frame 3: is_remain_bottom 1 -> Loop, 0 -> End
                                o.StateStartTick = TickIndex;
                            }
                            else if (o.State == 3 && sm >= SpirazziRestoreRules.DropEndLifeMs)
                            {
                                o.Active = false;
                                dead = true;
                            }

                            break;
                        }
                    case NabelObjectiveKind.SpirazziChaseBomb:
                        if (ms < SpirazziRestoreRules.BombHit1)
                        {
                            SrBoxHits(o, DragonRules.Px(g, o.Position), SpirazziRestoreRules.BombBox, SpirazziRestoreRules.BombBonus, SpirazziHitChaseBomb);
                        }

                        if (ms >= SpirazziRestoreRules.BombLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SpirazziRainManager:
                        {
                            // CHECK TIME 1000: Spirazzi not in PoisonRain_Loop -> DESTROY
                            if (ms > 1000 && (DragonAction != DragonActSpzPoisonRain || DragonSub != SpirazziRestoreRules.SubLoop))
                            {
                                o.Active = false;
                                dead = true;
                                break;
                            }

                            int last = o.Progress;
                            o.Progress = ms;
                            var ev = SpirazziRestoreRules.ManagerEvents;
                            var rg = SpirazziRestoreRules.ManagerRegions;

                            for (int c = 0; c * SpirazziRestoreRules.ManagerCycleMs <= ms; c++)
                            {
                                for (int e = 0; e < ev.Length; e += 2)
                                {
                                    int at = c * SpirazziRestoreRules.ManagerCycleMs + ev[e];

                                    if (at > last && at <= ms)
                                    {
                                        int r = ev[e + 1] * 4;
                                        var w = DragonRules.World(g, SrRange(rg[r], rg[r + 1]), SrRange(rg[r + 2], rg[r + 3]));

                                        if (DragonRules.Walkable(g, w))
                                        {
                                            SpzrChaseDrop(w, 0); // MOVABLE POS ONLY (off the map = not made)
                                        }
                                    }
                                }
                            }

                            break;
                        }
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && SpirazziRestoreKind(o.Kind));
            }
        }

        // chasedroptarget Loop: players within 100 of this target that no target follows get one
        void SpzrSpreadTarget(NabelObjective o, DragonGeo g)
        {
            var c = DragonRules.Px(g, o.Position);

            for (int k = 0; k < Players.Count; k++)
            {
                var p = Players[k];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || p.Id == o.OwnerId)
                {
                    continue;
                }

                if (SkasaRules.Distance(DragonRules.Px(g, p.Position), c) >= SpirazziRestoreRules.TargetSpreadRange)
                {
                    continue;
                }

                bool has = false;

                for (int j = 0; j < EldirObjects.Count; j++)
                {
                    var e = EldirObjects[j];

                    if (e.Active && e.Kind == NabelObjectiveKind.SpirazziChaseTarget && e.OwnerId == p.Id)
                    {
                        has = true;
                        break;
                    }
                }

                if (!has)
                {
                    SpzrTargetOn(p);
                }
            }
        }

        // poison_cloud: Cloud (State 0, drifting) / Boom (State 1); true = destroyed
        bool SpzrStepCloud(NabelObjective o, DragonGeo g, int ms)
        {
            if (o.State == 1)
            {
                int bm = DragonRules.Ms(TickIndex - o.StateStartTick);

                if (bm >= SpirazziRestoreRules.BoomHit0 && bm < SpirazziRestoreRules.BoomHit1)
                {
                    var c = DragonRules.Px(g, o.Position);

                    for (int k = 0; k < Players.Count; k++)
                    {
                        var p = Players[k];
                        int bit = 1 << p.Id;

                        if ((o.Counter & bit) != 0 || !CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= SpirazziRestoreRules.BoomZ)
                        {
                            continue;
                        }

                        if (SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SpirazziRestoreRules.BoomRange)
                        {
                            o.Counter |= bit;
                            DragonHit(p, SpirazziRestoreRules.BoomBonus, SpirazziHitCloudBoom, o.Id);
                        }
                    }
                }

                if (bm >= SpirazziRestoreRules.BoomLifeMs)
                {
                    o.Active = false;
                    return true;
                }

                return false;
            }

            // drift
            var v = SpzrCloudVelocity(o.Variant, o.Direction, DragonRules.Ms(TickIndex - o.NextActionTick));
            var q = DragonRules.Px(g, o.Position);
            o.Position = DragonRules.Clamp(g, DragonRules.World(g, q.x + v.x * FixedStep, q.y + v.y * FixedStep));
            int w = SpzrWindows(ms, SpirazziRestoreRules.CloudCheckMs);

            while (o.Progress < w)
            {
                o.Progress++;
                var c = DragonRules.Px(g, o.Position);

                // CHECK TIME 120: IS END MAP RANGE 50 5 -> a new rs(0 .. 7) particle
                if (c.x <= g.MinX + SpirazziRestoreRules.CloudEdgeX || c.x >= g.MaxX - SpirazziRestoreRules.CloudEdgeX
                    || c.y <= g.MinY + SpirazziRestoreRules.CloudEdgeY || c.y >= g.MaxY - SpirazziRestoreRules.CloudEdgeY)
                {
                    o.Variant = (int)(NextRandom() % SpirazziRestoreRules.CloudDirs);
                    o.NextActionTick = TickIndex;
                }

                // CHECK TIME 120: players touching -> APPEND HIT (each) + Boom
                bool touched = false;

                for (int k = 0; k < Players.Count; k++)
                {
                    var p = Players[k];

                    if (!CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= SpirazziRestoreRules.CloudZ)
                    {
                        continue;
                    }

                    if (SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SpirazziRestoreRules.CloudRange)
                    {
                        DragonHit(p, SpirazziRestoreRules.CloudBonus, SpirazziHitCloud, o.Id);
                        touched = true;
                    }
                }

                if (touched)
                {
                    SpzrBoom(o);
                    Emit("SpirazziPoisonCloudBoom", o.Position, 0, -1);
                    return false;
                }

                // CHECK TIME 1200: no player within 2000 -> DESTROY
                if (o.Progress % SpirazziRestoreRules.CloudFarEvery == 0)
                {
                    bool near = false;

                    for (int k = 0; k < Players.Count; k++)
                    {
                        var p = Players[k];

                        if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom && SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SpirazziRestoreRules.CloudFar)
                        {
                            near = true;
                            break;
                        }
                    }

                    if (!near)
                    {
                        o.Active = false;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
