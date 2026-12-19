#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 22 (user decision 2026-11-21: "add the second Hismar arena map and the green gate exactly as the original, and implement
    //  RoarCenter faithfully (players escape through the gate to the side arena). Original map ids/backgrounds, door/gate rules server-authoritative.")
    //  Report: Research/BAKAL-SKASA-IMPL-20261120.md "22라운드 (히스마 RoarCenter)". Dumps: Research/bakal-skasa-impl-20261120/r21/hismar-roarcenter.txt,
    //  hismar-ai-mob.txt, hismar-passive-index-map.txt; r22h/maps-457-458.txt (maps + bakal_pathgate), r22h/strings.txt. Server-authoritative,
    //  deterministic, scalars + one EldirObjects entry (Clone copies scalars; NabelObjective is cloned per element), checkpointed, display whitelist.
    //
    // MAPS (100003152_maddragon.dgn [maze info] size 2 3, greed BBAA / BBEE / BBAA (2 chars a cell, letter - 'A' = 1 right / 2 up / 4 left /
    //  8 down -- the round-10 reading): cell (0,1) = boss map 100007456 has a RIGHT door, cell (1,1) = map 100007457 a LEFT door; [map
    //  specification] boss 0 1 100007456, map 1 1 100007457). The project keeps the party's room id for the map the boss stands in
    //  (RaidSimulation.BossRoom = 4) and puts the other arena map in HismarSideRoom (5); HismarBossMap says which original map room 4 is
    //  (0 = 100007456 cell (0,1), 1 = 100007457 cell (1,1)). When the boss changes maps (RoarCenterFly frame 15 MOVE MAP OBJECT POS) the two
    //  room ids swap, so every existing "p.RoomId == BossRoom" rule keeps meaning "in the boss's map".
    //  * 100007457: 7 tiles = 1568 px (Phase1_Tile_sub_00..06), [map tile] -> DragonGrids.Hismar457 (walkable y 204..456, rows 17..37,
    //    Tools/Research/dragon_room_grids.py), [dungeon start area] 187 289, [pathgate pos] left (0, 339), [pathgate recognize range] 50 300.
    //  * 100007456: [pathgate pos] right (1564, 313), [pathgate recognize range] 50 300 (the [pathgate pos] order left / right / up / down is
    //    the project's Nabel reading, NabelCells.cs). The other two pairs (456 left (693, 585) / 457 right (624, 613), range 30 200) lead
    //    nowhere in the maze and are not used (미확인).
    //  * the gate object: [pathgate object] 109106182 = Contents/2022/BakalRaid/Passive/bakal_pathgate/Bakal_PathGate.obj ("패스게이트(마법진
    //    모양, 오픈시에만 출력됨)"): basic GreenOpen.act (-> GreenClose.act while IS GATE ENABLE == 0), etc 0 RedClose.act, 1 GreenOpen,
    //    2 YellowOpen, 3 GreenClose. Gate state per cell here: 0 = green, gate disabled (the boss room's doors are shut while the boss lives --
    //    READING, 미확인: the engine's default), 1 = GREEN + GATE ENABLE all ON (RoarCenterStart), 2 = RED + DUNGEON MODE + all OFF
    //    (RoarCenterLoop at count 26; DUNGEON MODE's meaning 미확인). A cell's gate keeps its last state (nothing in the data resets it).
    //  * crossing (READINGS, 미확인 -- the engine's gate code was not read): a living player inside the open gate's recognize range (|x - gate x|
    //    <= 50, |y - gate y| <= 150) moves to the other map at once, alone (DNF gates are per player; the Bakal door quorum is a project rule
    //    for the route doors only); he arrives 100 px inside the other map's gate (snapped to its walkable grid).
    //
    // RoarCenter = hismar.mob [attack action] 14 RoarCenterReady.act, reached only from proc.act (the .ai tree never returns 14):
    //  proc.act (r21/hismar-ai-mob.txt) -- triggers are switched on by ME 4 when the incoming ends (incomming.act frame 30 -> trigger 11 -> ME 4)
    //  * trigger 0 (CHECK TIME 100): first run sets fallStoneCreateTime = dungeonTime(), interval 10000; afterwards, when time + 10000 <= now
    //    and a character is in the map: o:fallStoneCreateCount + 3 (all three branches add 3), time = now. GET TARGET 3 DISTANCE HIGH ->
    //    hismarstoneareawarning 109093365 on them: NOT BUILT (the fall-stone areas 109093363 = slow / bleeding ground that explode at
    //    RoarCenterEnd; they belong to the 광폭 (berserk dragon) system, kept out as for rounds 10..21).
    //  * trigger 8: count >= o:fallStoneMaxCount 27 -> triggers 7 / 8 off, 9 on, BerserkReadyEffect (RoarCenterReadySideEffect_00, client);
    //    trigger 7 (o:berserkDragonGauge >= 6) is the berserk gauge: NOT BUILT. trigger 9: CHECK TIME 3000 -> 9 off, 10 on. trigger 10: IS
    //    TARGET STATE 0 (the project reading: standing = DragonActStay) and c:phase 1 -> 10 / 14 / 15 off, SET ATTACK ACTION 14.
    //  * 13 (pattern UI hismarShoutReady = count / 27 %, "광룡의 외침 준비") and 14 / 15 (the 20 s Roar = attack 8 RoarReady): the UI is the
    //    client's (visible while trigger 0 is on); Roar is NOT BUILT (as before). 16 (HP <= 50 % in RoarCenterLoop -> PhaseShiftRoarCenter /
    //    phase 2): NOT IN SCOPE (this project has no Hismar phase 2).
    //  acts (r21/hismar-roarcenter.txt; frame start ms from the ANI DELAYs):
    //  * RoarCenterReady (Ready.ani 5 frames): frame 0 roarCenterLoopCount = 0, proc triggers 0 / 14 / 15 off, REMOVE PATTERN UI; if
    //    (x < mapCenterX and dir 1) or (x > mapCenterX and dir -1) -- i.e. FACING the centre -- ME 0: R_HISMAR_SKILL_01, NOTICE
    //    "이곳이 너희의 무덤이 되리라!" (7::Bakal_HismarMain1, 2000 + 500 ms), SET CUSTOM ACTION 29 RoarCenterRotate at once. Otherwise
    //    frame 3 (420 ms, LIMIT 1) 주베닐 dialog (8::Bakal_JuvenilMeetCombat) and frame 4 (560 ms) -> 30 RoarCenterMove. (RoarCenterMove is a
    //    BACK jump: MoveBack art.) RoarCenterRotate (Rotate.ani): frame 2 (310 ms) SET DIRECTION REVERSE -> 30.
    //  * RoarCenterMove (Move.ani 8 frames): frame 0 hismartargetdummy 109087018 at (mapCenterX, mapCenterY), SIMPLE WARNING 700 (TIME 860,
    //    POST 100, GAUGE ALPHA 70) + WarningCircleThin1000_00 (BOTTOM); frame 2 (940 ms) INTERPOLATION MOVE TARGET to the dummy, frames 2..4
    //    (to 1580 ms), PARABOLA, z offset 80 (z not simulated; x / y uniform -- READING); frame 4 MoveBack dust art; frame 5 (1580 .. 1720 ms)
    //    [ATTACK BOX] -350 -40 0 700 80 30 | -260 -75 0 520 150 30 | -140 -100 0 280 200 30 = Default.atk MoveBack (bonus 30, down; the mob's
    //    [etc attack info ex] pair 30), and 22 x GaugePlusArea 109109445 (berserk gauge: NOT BUILT); frame 7 (1860 ms) -> 31.
    //  * RoarCenterStart (Start.ani 9 frames): frame 0 BAKAL PATHGATE GREEN + GATE ENABLE (mapX, 1) LEFT / RIGHT / UP / DOWN ON (the boss's
    //    cell), stone areas on every character (NOT BUILT); frame 8 (1120 ms) DELETE BerserkReadyEffect -> 32.
    //  * RoarCenterLoop (Loop.ani, loops): ON SET roarCenterLoopCount + 1 (= 1), RoarCenterLoop_00 art + R_HISMAR_VIOLENT_ROAR_LOOP, TARGET
    //    CASTING 20000 ms ("광룡의 외침"); CHECK TIME 770: count > o:raorCenterLoopMaxCount 26 -> 33 RoarCenterEnd; count == 26 -> count + 1,
    //    RoarCenterCover_00 (ONLY THIS MAP), DELETE RoarCenterLoop, trigger 4 -> BAKAL PATHGATE RED DUNGEON MODE + GATE ENABLE (mapX, 1) all
    //    OFF; else count + 1. With the first check at 770 ms: the gate shuts at 26 x 770 = 20020 ms, End at 27 x 770 = 20790 ms. CHECK TIME
    //    EX 12000 ABSOLUTE: 주베닐 "놈이 심상치 않다! 일대가 초토화될거다! 대피해라!" (client). CHECK TIME 100 berserk gauge +200: NOT BUILT.
    //  * RoarCenterEnd (End.ani 4 frames): ON SET fallStoneCreateCount = 0 (the stone areas' explosion: NOT BUILT); frame 0 HismarAllAttack
    //    109107762 at (mapCenterX, mapCenterY), ARG 0 -> HismarAllAttack.act / DummyAllAttack.ani: frame 0 (0..800 ms) [ATTACK BOX] -1500 -400
    //    0 3000 800 500 (the whole map, z 0..500), CHECK TIME 100 ATTACKRECT RESET (a player can be hit again every 100 ms: up to 8 hits),
    //    DESTROY at frame 1 (800 ms); HismarAllAttack.atk bonus 1000, down, [stuck] -1000 (the stuck value is not applied); frame 3 (420 ms) -> 51.
    //  * RoarCenterFly (Fly.ani 16 frames x 140 ms): frame 0 CHARACTER REVIVE POS IN EACH MAP -> the other map ((1,1) at 120 340 when the boss
    //    is in map 0, (0,1) at 1435 300 when in map 1); frame 3 (420 ms) HismarKillDropStoneGenerator 109107763 at the map centre, the boss
    //    lifts off (frames 3..6 offset -300 0 900 ACCEL "USE ME X POSITION" read as 300 px back along its facing, 미확인; frames 7..10 z 1200,
    //    11..14 NAME HIDE) -- READING: untargetable from 420 ms until RoarCenterLand frame 10 (1460 ms, CHANGE LAYER NORMAL); frame 15 (2100
    //    ms) TELEPORT USE MAP POS + MOVE MAP OBJECT POS to the other map at (260, 60) (from map 0) / (1260, 60) (from map 1) -> 52.
    //  * RoarCenterLand (Land.ani 17 frames): frame 0 TELEPORT (260, 60) facing RIGHT in map 1 / (1260, 60) facing LEFT in map 0, SIMPLE
    //    WARNING BOX (750, 500) ROTATE 90, 350 x 700, TIME 2000 (client); frame 1 (500 ms) REVIVE POS OFF; INTERPOLATION MOVE TARGETs along
    //    the facing (ACCEL = 2u - u^2, the project reading; [FRAME] a b = start of a .. end of b): f1..3 (500..800) +350, f4..7 (800..1260) +100,
    //    f8..9 (1260..1460) +20 / +50 y, f10..11 (1460..1660) +120 y (UNIFORM), f12..13 (1660..1860) +60 y, f14..15 (1860..2560) +40 y -> the
    //    landing point (730, 330) in map 1 / (790, 330) in map 0; frame 14 (1860..2260 ms) [ATTACK BOX] -300 -250 -50 600 500 1000 =
    //    Default.atk WideExplosion (bonus 130, down; pair 52), proc triggers 0 / 7 / 8 / 13 / 14 on again; frame 16 (2560 ms) SET ATTACK ACTION
    //    8 = RoarReady: NOT BUILT -> stand (the round-10 rule for unbuilt attacks).
    //  * HismarKillDropStoneGenerator (DummyLoop): CHECK TIME 100 -> 4 x HismarKillDropStone 109107764 at MAP legacyRandom(0, 1567) /
    //    legacyRandom(125, 460), z 600; CHECK TIME 500: no player in the map -> DESTROY. HismarKillDropStone: selector SIMPLE WARNING 200 (TIME
    //    1000, POST 100, GAUGE ALPHA 70), CHECK TIME 1000 -> type randomRange(0, 2) -> A / B / C (DropStone_5 / 6 / 7.ani): [FRAME] 0 0 (400 ms)
    //    z to 20 ACCEL; destroyed (Stone_00 art, R_HISMAR_ROCK_DROP_02) once z <= 80 / 60 / 50; [ATTACK BOX] -85 -30 -81 164 60 153 /
    //    -63 -30 -63 119 60 117 / -51 -30 -50 96 60 92 (z relative to the stone); HismarKillDropStone.atk bonus 30, stun 100 20 1000.
    //    PROJECT RULES (labelled): the stones are not objects of their own -- their places / types come from a deterministic hash of (generator
    //    id, wave, index) uniform over the same ranges (not the engine's legacyRandom stream), so the snapshot carries one generator; a stone's
    //    hit is judged on the tick it is destroyed (z <= its threshold; its box then spans the standing player -- the earlier frames only reach
    //    players jumping above ~150 px). The status effects (stun) are not applied (as the other dragon attacks).
    //  OTHER PROJECT RULES: mapCenterX() = map width / 2 = 784 (round 21 reading); mapCenterY() = the walkable band's centre (204 + 456) / 2 =
    //   330 (미확인; the Land path ends at y 330 too); a neutralize break during RoarCenter waits until the action ends ([UNINTERRUPTIBLE],
    //   the gauge stops just below 100 %); leaving the boss room cancels a running RoarCenter (counter 0, proc as after Land) and puts the boss
    //   back into map 0 (re-entry is through the start room into cell (0,1)); after the kill the players of the other map join the boss's map
    //   (the original moves the party to the field; here they walk out as in round 8). NETCODE: ordinary simulation state, no switch changes.
    public static class HismarRcRules
    {
        public const int ProcEveryMs = 100, StoneIntervalMs = 10000, StoneAdd = 3, StoneMax = 27, ReadyWaitMs = 3000;
        public const int ReadyDialogMs = 420, ReadyToMoveMs = 560, RotateFlipMs = 310;
        public const int MoveJumpFrom = 940, MoveJumpTo = 1580, MoveHitFrom = 1580, MoveHitTo = 1720, MoveToStartMs = 1860, MoveWarnMs = 860;
        public const int StartToLoopMs = 1120;
        public const int LoopEveryMs = 770, LoopMax = 26, LoopCastMs = 20000, LoopDialogMs = 12000;
        public const int EndToFlyMs = 420, AllMs = 800, AllResetMs = 100;
        public const int FlyLiftMs = 420, FlyBackTo = 980, FlyTeleportMs = 2100;
        public const int LandReviveOffMs = 500,
            LandHitFrom = 1860,
            LandHitTo = 2260,
            LandShowMs = 1460,
            LandProcOnMs = 1860,
            LandEndMs = 2560,
            LandWarnMs = 2000;
        public const float CentreX = 784f, CentreY = 240f, FlyBackPx = 300f;
        public const float To1X = 260f, To1Y = 60f, To0X = 1260f, To0Y = 60f, Revive1X = 120f, Revive1Y = 340f, Revive0X = 1435f, Revive0Y = 300f;
        public const float Gate0X = 1564f, Gate0Y = 313f, Gate1X = 0f, Gate1Y = 339f, GateRangeX = 50f, GateRangeY = 300f, ArriveInPx = 100f;
        public const float MoveBonus = 30f, LandBonus = 130f, AllBonus = 1000f, StoneBonus = 30f;
        public static readonly short[] MoveBoxes = { -350, -40, 0, 700, 80, 30, -260, -75, 0, 520, 150, 30, -140, -100, 0, 280, 200, 30 };
        public static readonly short[] LandBox = { -300, -250, -50, 600, 500, 1000 };
        public static readonly short[] AllBox = { -1500, -400, 0, 3000, 800, 500 };
        // Land INTERPOLATION MOVE TARGETs: from ms, to ms, dx (along the facing), dy, ACCEL (1) / UNIFORM (0)
        public static readonly int[] LandMoves =
        {
            500,
            800,
            350,
            0,
            1,
            800,
            1260,
            100,
            0,
            1,
            1260,
            1460,
            20,
            50,
            1,
            1460,
            1660,
            0,
            120,
            0,
            1660,
            1860,
            0,
            60,
            1,
            1860,
            2560,
            0,
            40,
            1
        };
        // kill drop stones
        public const int GenEveryMs = 100, GenPerWave = 4, GenCheckMs = 500, StoneWarnMs = 1000, StoneFallMs = 400;
        public const float StoneZ0 = 600f, StoneZ1 = 20f, StoneMaxX = 1567f, StoneMinY = 125f, StoneMaxY = 460f;
        public static readonly float[] StoneKillZ = { 80f, 60f, 50f };
        public static readonly short[][] StoneBoxes =
        {
            new short[] { -85, -30, -81, 164, 60, 153 },
            new short[] { -63, -30, -63, 119, 60, 117 },
            new short[] { -51, -30, -50, 96, 60, 92 }
        };
        public static readonly int[] StoneKillTicks = KillTicks(); // first fall tick with z <= threshold (A 17, B 18, C 19)
        public static int StoneLifeTicks => DragonRules.Ticks(StoneWarnMs) + DragonRules.Ticks(StoneFallMs) + 1;
        public const int SubReady = 0, SubRotate = 1, SubMove = 2, SubStart = 3, SubLoop = 4, SubEnd = 5, SubFly = 6, SubLand = 7;
        public const int GateShut = 0, GateOpen = 1, GateRed = 2;
        public const int P0 = 1, P8 = 2, P9 = 4, P10 = 8, PStarted = 16; // proc triggers 0 / 8 / 9 / 10 on; ME 4 has run
        public static float Accel(float u) => u <= 0f ? 0f : u >= 1f ? 1f : 2f * u - u * u;

        public static float StoneZ(int fallTick)
        {
            float u = Math.Min(1f, fallTick / (float)DragonRules.Ticks(StoneFallMs));
            return StoneZ0 - (StoneZ0 - StoneZ1) * Accel(u);
        }

        static int[] KillTicks()
        {
            var r = new int[3];

            for (int t = 0; t < 3; t++)
            {
                int k = 0;

                while (k < DragonRules.Ticks(StoneFallMs) && StoneZ(k) > StoneKillZ[t])
                {
                    k++;
                }

                r[t] = k;
            }

            return r;
        }
        // 100007457 (cell (1,1)): same 1568 px frame as 456 (the transforms match), its own walkable grid
        public static readonly DragonGeo Geo457 = new DragonGeo
        {
            MapW = 1568f,
            CentreX = 784f,
            CentreY = 328f,
            MinX = 0f,
            MaxX = 1568f,
            MinY = 204f,
            MaxY = 456f,
            SpawnX = 1037f,
            SpawnY = 300f,
            StartX = 187f,
            StartY = 289f,
            HurtX = -208f,
            HurtY = -50f,
            HurtW = 578f,
            HurtD = 100f,
            Grid = DragonGrids.Hismar457,
            Cols = DragonGrids.Hismar457Cols,
            Rows = DragonGrids.Hismar457Rows
        };

        public static DragonGeo MapGeo(int map) => map == 1 ? Geo457 : DragonRules.Geo[DragonRules.Hismar];
        public static readonly int[] MapIds = { 100007456, 100007457 };

        public static float GateX(int map) => map == 0 ? Gate0X : Gate1X;

        public static float GateY(int map) => map == 0 ? Gate0Y : Gate1Y;

        // deterministic stone of a generator wave (PROJECT RULE above): MAP x 0..1567, y 125..460, type 0..2
        public static void Stone(int genId, int wave, int k, out float x, out float y, out int type)
        {
            uint h = Mix((uint)genId, (uint)wave, (uint)k);
            x = h % 1568u;
            h = Mix(h, 0x9e3779b9u, (uint)k);
            y = StoneMinY + h % 336u;
            h = Mix(h, 0x85ebca6bu, (uint)wave);
            type = (int)(h % 3u);
        }

        static uint Mix(uint a, uint b, uint c)
        {
            uint h = a * 2654435761u ^ b * 2246822519u ^ c * 3266489917u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return h;
        }
    }

    public partial class RaidSimulation
    {
        public const int DragonActRoarCenter = 17, HismarSideRoom = 5;
        public const string HismarHitRcMove = "HismarRcMoveHit",
            HismarHitRcAll = "HismarRcAllHit",
            HismarHitRcLand = "HismarRcLandHit",
            HismarHitRcStone = "HismarRcStoneHit";
        // ---- state (scalars; checkpointed; display whitelist) ----
        public int HismarBossMap,
            HismarGate0,
            HismarGate1,
            HismarRcProc,
            HismarRcProcTick,
            HismarRcStoneTime = -1,
            HismarRcCount,
            HismarRcWaitTick = -1;
        public int HismarRcAllTick = -1,
            HismarRcWin = -1,
            HismarRcWinMask,
            HismarRcAllMask,
            HismarRcRevive = -1,
            HismarRcs,
            HismarRcEscapes,
            HismarRcAllHits;
        public float HismarRcFromX, HismarRcFromY;

        public static bool HismarRcObjectKind(NabelObjectiveKind k) => k == NabelObjectiveKind.HismarKillStoneGen
            || HismarR23Kind(k); // round 23: + stone area / Roar objects (RaidSimulation.HismarRound23.cs)
        bool HismarRoomActive => InDragonBossRoom && BakalDragon == DragonRules.Hismar;

        // the original map (0 = 100007456, 1 = 100007457) a room id stands for in the Hismar boss room
        public int HismarMapOfRoom(int room) => room == HismarSideRoom ? 1 - HismarBossMap : HismarBossMap;

        public int HismarGateState(int map) => map == 0 ? HismarGate0 : HismarGate1;

        void SetHismarGate(int map, int state)
        {
            if (map == 0)
            {
                HismarGate0 = state;
            }
            else
            {
                HismarGate1 = state;
            }

            Emit(
                "HismarRcGate",
                DragonRules.World(HismarRcRules.MapGeo(map), HismarRcRules.GateX(map), HismarRcRules.GateY(map)),
                map * 4 + state,
                -1);
        }

        public bool HismarSideRoomActive(PlayerState p) => p != null && p.RoomId == HismarSideRoom && HismarRoomActive;
        public DragonGeo HismarSideGeo => HismarRcRules.MapGeo(1 - HismarBossMap);

        public bool HismarRcUntargetable => HismarRoomActive
            && DragonAction == DragonActRoarCenter
            && (DragonSub == HismarRcRules.SubFly && DragonSubMs >= HismarRcRules.FlyLiftMs || DragonSub == HismarRcRules.SubLand && DragonSubMs < HismarRcRules.LandShowMs);
        public bool HismarRcPatternUi => HismarRoomActive && (HismarRcProc & HismarRcRules.P0) != 0;
        public int HismarRcLoopCount => DragonAction == DragonActRoarCenter && DragonSub == HismarRcRules.SubLoop ? DragonSubCount : 0;

        void ResetHismarRoarCenter()
        {
            HismarBossMap = HismarGate0 = HismarGate1 = HismarRcProc = HismarRcProcTick = HismarRcCount = HismarRcWinMask = HismarRcAllMask = HismarRcs = HismarRcEscapes = HismarRcAllHits = 0;
            HismarRcStoneTime = HismarRcWaitTick = HismarRcAllTick = HismarRcWin = HismarRcRevive = -1;
            HismarRcFromX = HismarRcFromY = 0;
            ResetHismarRound23(); // round 23
            if (Players != null)
            {
                HismarBerserkClearAll(); // 2026-12-03
            }
        }

        // BeginDragonRoom (boss room, every entry): the party enters cell (0,1); the boss room = map 0 (PROJECT RULE in the header)
        void HismarRcEnterRoom()
        {
            HismarBossMap = 0;
            HismarGate0 = HismarGate1 = HismarRcRules.GateShut;
            HismarRcAllTick = HismarRcWin = HismarRcRevive = -1;
            HismarRcWinMask = 0;
        }

        // LeaveCurrentBoss: a running RoarCenter is cancelled; everybody back to room 4
        void HismarRcLeave()
        {
            if (BakalDragon != DragonRules.Hismar)
            {
                return;
            }

            HismarP2Leave(); // 2026-12-09 restore round 6: transition / RoarFront / pit (RaidSimulation.HismarPhase2.cs)
            HismarBerserkClearAll(); // 2026-12-03 gauges only live while the party is in Hismar's boss room
            if (DragonAction == DragonActRoarCenter)
            {
                HismarRcCount = 0;
                HismarRcProc = HismarRcRules.PStarted | HismarRcRules.P0 | HismarRcRules.P8 | HismarR23Rules.P14;
                HismarRcProcTick = TickIndex;
            } // round 23: + trigger 14 (as after Land)
            if (DragonAction == DragonActRoar)
            {
                HismarRcProc |= HismarR23Rules.P14; // round 23: a Roar cut by leaving re-arms trigger 14 (as RoarEnd frame 4)
            }

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].RoomId == HismarSideRoom)
                {
                    Players[i].RoomId = BossRoom;
                }
            }

            HismarRcEnterRoom();
        }

        // BeginDragonDeath: the players of the other map join the boss's map at its gate (PROJECT RULE)
        void HismarRcOnDeath()
        {
            if (BakalDragon != DragonRules.Hismar)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.RoomId != HismarSideRoom)
                {
                    continue;
                }

                MoveHismarMap(p, HismarBossMap);
            }

            HismarRcAllTick = HismarRcRevive = -1;
            HismarRcProc &= HismarRcRules.PStarted;
        }

        // ApplyRevives: CHARACTER REVIVE POS IN EACH MAP (RoarCenterFly frame 0 .. RoarCenterLand frame 1)
        void HismarRcRevived(PlayerState p)
        {
            if (!HismarRoomActive || HismarRcRevive < 0 || p.RoomId != BossRoom && p.RoomId != HismarSideRoom)
            {
                return;
            }

            int map = HismarRcRevive;
            bool to1 = map == 1;

            if (HismarMapOfRoom(p.RoomId) != map)
            {
                p.RoomId = map == HismarBossMap ? BossRoom : HismarSideRoom;
                p.RoomChangedTick = TickIndex;
            }

            p.Position = SnapWalkable(
                HismarRcRules.MapGeo(map),
                DragonRules.World(
                    HismarRcRules.MapGeo(map),
                    to1 ? HismarRcRules.Revive1X : HismarRcRules.Revive0X,
                    to1 ? HismarRcRules.Revive1Y : HismarRcRules.Revive0Y));
            Emit("HismarRcRevivePos", p.Position, map, p.Id);
        }

        // ---- every tick in the Hismar boss room (UpdateDragon, before the boss steps) ----
        void UpdateHismarRoarCenter()
        {
            if (!HismarRoomActive)
            {
                return;
            }

            UpdateHismarRcGates();
            UpdateHismarRcAll();
            UpdateHismarRcStones();
            UpdateHismarR23Objects(); // round 23: stone areas / Roar objects
            if (CurrentDragonDead || DragonAction == DragonActNone || DragonAction == DragonActIncoming || DragonAction == DragonActLast)
            {
                return;
            }

            // ME 4 (incoming end): triggers 0 / 8 / 14 on (+ 13 / 5 / 7 -- the UI / rotate / berserk gauge are not here; round 23: 14 = Roar)
            if ((HismarRcProc & HismarRcRules.PStarted) == 0)
            {
                HismarRcProc = HismarRcRules.PStarted | HismarRcRules.P0 | HismarRcRules.P8 | HismarR23Rules.P14;
                HismarRcProcTick = TickIndex;
            }

            int now = DragonRules.Ms(TickIndex);

            if ((HismarRcProc & HismarRcRules.P0) != 0
                && TickIndex > HismarRcProcTick
                && (TickIndex - HismarRcProcTick) % DragonRules.Ticks(HismarRcRules.ProcEveryMs) == 0)
            { // trigger 0
                if (HismarRcStoneTime < 0)
                {
                    HismarRcStoneTime = now;
                }
                else if (HismarRcStoneTime + HismarRcRules.StoneIntervalMs <= now && HismarRcCharactersHere() > 0)
                {
                    HismarRcCount += HismarRcRules.StoneAdd;
                    HismarRcStoneTime = now;
                    Emit("HismarRcFallStone", Boss.Position, HismarRcCount, -1);
                    HismarStoneWarnsOnFarthest();
                } // round 23: GET TARGET 3 DISTANCE HIGH -> 109093365 (RaidSimulation.HismarRound23.cs)
            }

            if ((HismarRcProc & HismarRcRules.P8) != 0 && HismarRcCount >= HismarRcRules.StoneMax)
            { // trigger 8 (-> ME 10)
                HismarRcProc = (HismarRcProc & ~HismarRcRules.P8) | HismarRcRules.P9;
                HismarRcWaitTick = TickIndex;
                Emit("HismarRcBerserkReady", Boss.Position, HismarRcCount, -1);
            }

            if ((HismarRcProc & HismarRcRules.P9) != 0
                && TickIndex >= HismarRcWaitTick + DragonRules.Ticks(HismarRcRules.ReadyWaitMs)) // trigger 9 (CHECK TIME 3000 -> ME 11)
            {
                HismarRcProc = (HismarRcProc & ~HismarRcRules.P9) | HismarRcRules.P10;
            }

            if ((HismarRcProc & HismarRcRules.P10) != 0 && DragonAction == DragonActStay)
            { // trigger 10 (IS TARGET STATE 0, c:phase 1 -> ME 12)
                HismarRcProc &= ~HismarRcRules.P10;

                if (Boss.Phase >= 2)
                {
                    BeginHismarRoarFront(); // 2026-12-09 restore round 6: c:phase 2 -> B13 SET ATTACK ACTION 15 (RaidSimulation.HismarPhase2.cs)
                }
                else
                {
                    BeginHismarRoarCenter();
                }
            }

            UpdateHismarRoarProc(now); // round 23: triggers 14 / 15 -> Roar (attack 8)
        }

        int HismarRcCharactersHere()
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

            return n;
        }

        void BeginHismarRoarCenter()
        {
            SetDragonAction(DragonActRoarCenter);
            SetDragonSub(HismarRcRules.SubReady);
            DragonSubCount = 0;
            HismarRcs++;
            HismarRcProc &= ~(HismarRcRules.P0 | HismarR23Rules.P14 | HismarR23Rules.P15); // Ready frame 0: proc triggers 0 / 14 / 15 off, REMOVE PATTERN UI (round 23: 14 / 15)
            var b = DragonRules.Px(CurrentDragonGeo, Boss.Position);
            bool rotate = b.x < HismarRcRules.CentreX && DragonFacing == 1 || b.x > HismarRcRules.CentreX && DragonFacing == -1;
            Emit("HismarRcReady", Boss.Position, rotate ? 1 : 0, -1);

            if (rotate)
            {
                SetDragonSub(HismarRcRules.SubRotate);
                Emit("HismarRcNotice", Boss.Position, 0, -1);
            } // ME 0 (NOTICE + SET CUSTOM ACTION 29)
        }

        void StepHismarRoarCenter()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case HismarRcRules.SubReady:
                    if (DragonSubTick + DragonRules.Ticks(HismarRcRules.ReadyDialogMs) == TickIndex)
                    {
                        Emit("HismarRcDialog", Boss.Position, 0, -1); // frame 3 LIMIT 1
                    }

                    if (t >= HismarRcRules.ReadyToMoveMs)
                    {
                        BeginHismarRcMove();
                    }

                    return;
                case HismarRcRules.SubRotate:
                    if (t >= HismarRcRules.RotateFlipMs)
                    {
                        DragonFacing = -DragonFacing;
                        BeginHismarRcMove();
                    }
                    return;
                case HismarRcRules.SubMove:
                    {
                        if (t >= HismarRcRules.MoveJumpFrom)
                        {
                            float u = Lerp01(
                                t,
                                HismarRcRules.MoveJumpFrom,
                                HismarRcRules.MoveJumpTo); // to the dummy (map centre), x / y uniform
                            Boss.Position = DragonRules.World(
                                g,
                                HismarRcFromX + (HismarRcRules.CentreX - HismarRcFromX) * u,
                                HismarRcFromY + (HismarRcRules.CentreY - HismarRcFromY) * u);
                        }

                        if (t >= HismarRcRules.MoveHitFrom && t < HismarRcRules.MoveHitTo)
                        {
                            DragonBodyBoxes(HismarRcRules.MoveBoxes, 0, HismarRcRules.MoveBonus, HismarHitRcMove);
                        }

                        if (DragonSubTick + DragonRules.Ticks(HismarRcRules.MoveHitFrom) == TickIndex)
                        {
                            HismarGpRing(DragonRules.Px(g, Boss.Position)); // frame 5: 22 x GaugePlusArea (RaidSimulation.HismarBerserk.cs)
                        }

                        if (t >= HismarRcRules.MoveToStartMs)
                        {
                            SetDragonSub(HismarRcRules.SubStart);
                            SetHismarGate(HismarBossMap, HismarRcRules.GateOpen);
                            Emit("HismarRcStart", Boss.Position, HismarBossMap, -1);
                            HismarStoneWarnsOnAll();
                        } // round 23: RoarCenterStart frame 0 behaviour 1 (a stone-area warning on every character)
                        return;
                    }
                case HismarRcRules.SubStart:
                    if (t >= HismarRcRules.StartToLoopMs)
                    {
                        SetDragonSub(HismarRcRules.SubLoop);
                        DragonSubCount = 1;
                        Emit("HismarRcLoop", Boss.Position, HismarBossMap, -1);
                    }
                    return;
                case HismarRcRules.SubLoop:
                    {
                        {
                            int d = TickIndex - DragonSubTick;

                            if (d > 0 && d % DragonRules.Ticks(HismarBerserkRules.CheckMs) == 0)
                            {
                                HismarFeedAll(HismarBerserkRules.LoopAdd);
                            }
                        } // CHECK TIME 100 -> berserk gauge +200 (RaidSimulation.HismarBerserk.cs)
                        int due = t / HismarRcRules.LoopEveryMs; // CHECK TIME 770: check n at n x 770 ms; DragonSubCount = roarCenterLoopCount = checks done + 1
                        while (DragonSubCount - 1 < due)
                        {
                            int n = DragonSubCount;

                            if (n > HismarRcRules.LoopMax)
                            {
                                BeginHismarRcEnd();
                                return;
                            }

                            DragonSubCount++;

                            if (n == HismarRcRules.LoopMax)
                            {
                                SetHismarGate(HismarBossMap, HismarRcRules.GateRed);
                                Emit("HismarRcCover", Boss.Position, HismarBossMap, -1);
                            }
                        }

                        return;
                    }
                case HismarRcRules.SubEnd:
                    if (t >= HismarRcRules.EndToFlyMs)
                    {
                        SetDragonSub(HismarRcRules.SubFly);
                        var a = DragonRules.Px(g, Boss.Position);
                        HismarRcFromX = a.x;
                        HismarRcFromY = a.y;
                        HismarRcRevive = 1 - HismarBossMap;
                        Emit("HismarRcFly", Boss.Position, HismarRcRevive, -1);
                    }
                    return;
                case HismarRcRules.SubFly:
                    {
                        if (DragonSubTick + DragonRules.Ticks(HismarRcRules.FlyLiftMs) == TickIndex)
                        { // frame 3: the kill-stone generator at the map centre of the boss's (old) map
                            var o = SpawnDragonObject(
                                NabelObjectiveKind.HismarKillStoneGen,
                                DragonRules.World(g, HismarRcRules.CentreX, HismarRcRules.CentreY),
                                0);
                            o.State = 0;
                            o.Counter = 0;
                            o.Variant = HismarBossMap;
                            Emit("HismarRcKillStones", o.Position, o.Id, -1);
                        }

                        if (t >= HismarRcRules.FlyLiftMs)
                        {
                            float u = HismarRcRules.Accel(Lerp01(t, HismarRcRules.FlyLiftMs, HismarRcRules.FlyBackTo));
                            Boss.Position = DragonRules.World(g, HismarRcFromX - DragonFacing * HismarRcRules.FlyBackPx * u, HismarRcFromY);
                        }

                        if (t >= HismarRcRules.FlyTeleportMs)
                        {
                            HismarRcTeleport();
                        }

                        return;
                    }
                case HismarRcRules.SubLand:
                    {
                        if (DragonSubTick + DragonRules.Ticks(HismarRcRules.LandReviveOffMs) == TickIndex)
                        {
                            HismarRcRevive = -1; // frame 1: REVIVE POS OFF
                        }

                        float dx = 0, dy = 0;
                        var m = HismarRcRules.LandMoves;

                        for (int k = 0; k < m.Length; k += 5)
                        {
                            float u = Lerp01(t, m[k], m[k + 1]);

                            if (m[k + 4] == 1)
                            {
                                u = HismarRcRules.Accel(u);
                            }

                            dx += m[k + 2] * u;
                            dy += m[k + 3] * u;
                        }

                        Boss.Position = DragonRules.World(g, HismarRcFromX + DragonFacing * dx, HismarRcFromY + dy);

                        if (t >= HismarRcRules.LandHitFrom && t < HismarRcRules.LandHitTo)
                        {
                            DragonBodyBoxes(HismarRcRules.LandBox, 1, HismarRcRules.LandBonus, HismarHitRcLand);
                        }

                        if (DragonSubTick + DragonRules.Ticks(HismarRcRules.LandProcOnMs) == TickIndex)
                        { // frame 14: proc triggers 0 / 7 / 8 / 13 / 14 on
                            HismarRcProc = HismarRcRules.PStarted | HismarRcRules.P0 | HismarRcRules.P8 | HismarR23Rules.P14;
                            HismarRcProcTick = TickIndex;
                            Emit("HismarRcLandHit", Boss.Position, HismarBossMap, -1);
                        } // round 23: + 14
                        if (DragonSubTick + DragonRules.Ticks(HismarBerserkRules.LandResetMs) == TickIndex)
                        {
                            HismarBerserkResetAll(); // 2026-12-03 RoarCenterLand frame 5: RESET COUNT 100
                        }

                        if (t >= HismarRcRules.LandEndMs)
                        {
                            DragonFacing = HismarBossMap == 1 ? 1 : -1;
                            BeginHismarRoar();
                        } // frame 16: SET DIRECTION RIGHT (map 1) / LEFT (map 0) + SET ATTACK ACTION 8 (round 23 Roar)
                        return;
                    }
            }
        }

        void BeginHismarRcMove()
        {
            SetDragonSub(HismarRcRules.SubMove);
            var a = DragonRules.Px(CurrentDragonGeo, Boss.Position);
            HismarRcFromX = a.x;
            HismarRcFromY = a.y;
            Emit("HismarRcMove", DragonRules.World(CurrentDragonGeo, HismarRcRules.CentreX, HismarRcRules.CentreY), DragonFacing, -1);
        }

        void BeginHismarRcEnd()
        {
            SetDragonSub(HismarRcRules.SubEnd);
            HismarRcCount = 0; // ON SET resetFallStoneCount
            HismarStoneDestroyAll(); // round 23: ON SET ACTION every 109093363 -> custom 3 DestroyExplosion
            HismarRcAllTick = TickIndex;
            HismarRcWin = -1;
            HismarRcWinMask = 0;
            HismarRcAllMask = 0;
            Emit("HismarRcAllAttack", DragonRules.World(CurrentDragonGeo, HismarRcRules.CentreX, HismarRcRules.CentreY), HismarBossMap, -1);
        }

        // RoarCenterFly frame 15: the boss to the other map; the room ids swap (header)
        void HismarRcTeleport()
        {
            ReleaseDragonGrab();
            HismarGpN = 0; // the floor areas are 1.5 s old at most; they stay in the old map
            int from = HismarBossMap, to = 1 - from;
            HismarBossMap = to;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.RoomId == BossRoom)
                {
                    p.RoomId = HismarSideRoom;
                }
                else if (p.RoomId == HismarSideRoom)
                {
                    p.RoomId = BossRoom;
                }
            }

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.RoomId == BossRoom)
                {
                    o.RoomId = HismarSideRoom;
                }
                else if (o.RoomId == HismarSideRoom)
                {
                    o.RoomId = BossRoom;
                }
            }

            for (int i = 0; i < Zones.Count; i++)
            {
                var z = Zones[i];

                if (z.RoomId == BossRoom)
                {
                    z.RoomId = HismarSideRoom;
                }
                else if (z.RoomId == HismarSideRoom)
                {
                    z.RoomId = BossRoom;
                }
            }

            for (int i = 0; i < Events.Count; i++)
            {
                var e = Events[i];

                if (e.RoomId == BossRoom)
                {
                    e.RoomId = HismarSideRoom;
                }
                else if (e.RoomId == HismarSideRoom)
                {
                    e.RoomId = BossRoom;
                }
            }

            var g = CurrentDragonGeo; // now the new map's
            bool to1 = to == 1;
            HismarRcFromX = to1 ? HismarRcRules.To1X : HismarRcRules.To0X;
            HismarRcFromY = to1 ? HismarRcRules.To1Y : HismarRcRules.To0Y;
            Boss.Position = DragonRules.World(g, HismarRcFromX, HismarRcFromY);
            DragonFacing = to1 ? 1 : -1; // Land frame 0: TELEPORT + SET DIRECTION RIGHT / LEFT
            SetDragonSub(HismarRcRules.SubLand);
            Emit("HismarRcTeleport", Boss.Position, to, -1);
        }

        // ---- the gates ----
        void UpdateHismarRcGates()
        {
            if (BakalTravelBusy)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.Disconnected || DragonHeld(p.Id) || p.RoomId != BossRoom && p.RoomId != HismarSideRoom)
                {
                    continue;
                }

                int map = HismarMapOfRoom(p.RoomId);

                if (HismarGateState(map) != HismarRcRules.GateOpen)
                {
                    continue;
                }

                var q = DragonRules.Px(HismarRcRules.MapGeo(map), p.Position);

                if (Math.Abs(q.x - HismarRcRules.GateX(map)) > HismarRcRules.GateRangeX
                    || Math.Abs(q.y - HismarRcRules.GateY(map)) > HismarRcRules.GateRangeY * .5f)
                {
                    continue;
                }

                MoveHismarMap(p, 1 - map);
                HismarRcEscapes++;
            }
        }

        // a player walks through the gate into the other map: 100 px inside its gate (PROJECT RULE)
        void MoveHismarMap(PlayerState p, int map)
        {
            var g = HismarRcRules.MapGeo(map);
            float gx = HismarRcRules.GateX(map), gy = HismarRcRules.GateY(map);
            float x = gx < g.CentreX ? gx + HismarRcRules.ArriveInPx : gx - HismarRcRules.ArriveInPx;
            p.RoomId = map == HismarBossMap ? BossRoom : HismarSideRoom;
            p.RoomChangedTick = TickIndex;
            p.Position = SnapWalkable(g, DragonRules.World(g, x, gy));
            p.Facing = gx < g.CentreX ? 1 : -1;
            p.AttackTime = p.LungeTime = p.DashTime = 0;
            p.JumpHeight = p.JumpVelocity = 0;
            p.Running = false;
            CancelPlayerAction(p);
            Emit("HismarRcGateEnter", p.Position, map, p.Id);
        }

        // ---- the all-attack (HismarAllAttack 109107762, 0..800 ms, a new hit window every 100 ms) ----
        void UpdateHismarRcAll()
        {
            if (HismarRcAllTick < 0)
            {
                return;
            }

            int ms = DragonRules.Ms(TickIndex - HismarRcAllTick);

            if (ms >= HismarRcRules.AllMs)
            {
                HismarRcAllTick = -1;
                HismarRcWin = -1;
                return;
            }

            int w = ms / HismarRcRules.AllResetMs;

            if (w != HismarRcWin)
            {
                HismarRcWin = w;
                HismarRcWinMask = 0;
            }

            var c = new Vector2(HismarRcRules.CentreX, HismarRcRules.CentreY);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int bit = 1 << p.Id;

                if ((HismarRcWinMask & bit) != 0 || !CanBeHit(p))
                {
                    continue;
                }

                if (!DragonBoxTouches(p, c, 1, HismarRcRules.AllBox, -1))
                {
                    continue;
                }

                HismarRcWinMask |= bit;
                HismarRcAllMask |= bit;
                HismarRcAllHits++;
                DragonHit(p, HismarRcRules.AllBonus, HismarHitRcAll, 20);
                Emit("HismarRcAllHit", p.Position, w, p.Id);
            }
        }

        // ---- the kill drop stones (one generator object, stones derived: header) ----
        void UpdateHismarRcStones()
        {
            bool dead = false;
            int six = DragonRules.Ticks(HismarRcRules.GenEveryMs), warn = DragonRules.Ticks(HismarRcRules.StoneWarnMs);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.HismarKillStoneGen)
                {
                    continue;
                }

                int age = TickIndex - o.SpawnTick;

                if (o.State == 0 && age > 0 && age % DragonRules.Ticks(HismarRcRules.GenCheckMs) == 0)
                { // CHECK TIME 500: no player in the map -> DESTROY (the stones in flight keep falling)
                    bool any = false;

                    for (int k = 0; k < Players.Count; k++)
                    {
                        var p = Players[k];

                        if (p.Hp > 0 && !p.Departed && p.RoomId == o.RoomId)
                        {
                            any = true;
                            break;
                        }
                    }

                    if (!any)
                    {
                        o.State = 1;
                        o.StateStartTick = TickIndex;
                        Emit("HismarRcKillStonesEnd", o.Position, o.Id, -1);
                    }
                }

                int lastWave = o.State == 0 ? int.MaxValue : (o.StateStartTick - o.SpawnTick) / six; // waves spawn at 100 ms x w (w >= 1)
                var g = HismarRcRules.MapGeo(HismarMapOfRoom(o.RoomId));

                for (int type = 0; type < 3; type++)
                {
                    int rel = age - warn - HismarRcRules.StoneKillTicks[type];

                    if (rel < six || rel % six != 0)
                    {
                        continue;
                    }

                    int w = rel / six;

                    if (w > lastWave)
                    {
                        continue;
                    }

                    for (int k = 0; k < HismarRcRules.GenPerWave; k++)
                    {
                        float sx, sy;
                        int st;
                        HismarRcRules.Stone(o.Id, w, k, out sx, out sy, out st);

                        if (st != type)
                        {
                            continue;
                        }

                        float z = HismarRcRules.StoneZ(HismarRcRules.StoneKillTicks[type]);
                        var b = HismarRcRules.StoneBoxes[type];
                        var c = new Vector2(sx, sy);

                        for (int n = 0; n < Players.Count; n++)
                        {
                            var p = Players[n];

                            if (p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId || p.Invulnerable > 0f || DragonHeld(p.Id))
                            {
                                continue;
                            }

                            var q = DragonRules.Px(g, p.Position);

                            if (Math.Abs(q.x - sx) > 220f || Math.Abs(q.y - sy) > 120f)
                            {
                                continue;
                            }

                            var box = new short[] { b[0], b[1], (short)Math.Round(z + b[2]), b[3], b[4], b[5] };

                            if (DragonBoxTouches(p, c, 1, box, -1))
                            {
                                HismarRcHitRoom(p, HismarRcRules.StoneBonus, HismarHitRcStone, o.Id);
                            }
                        }
                    }
                }

                if (o.State == 1 && TickIndex > o.StateStartTick + HismarRcRules.StoneLifeTicks + six)
                {
                    o.Active = false;
                    dead = true;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.HismarKillStoneGen);
            }
        }

        // DragonHit for a player in either Hismar map (the zone lives in the player's room)
        void HismarRcHitRoom(PlayerState p, float bonus, string tag, int src)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, DragonEngineBonus(bonus), tag);
            z.TargetId = p.Id;
            z.SourceAction = src;
            AddEnemy(z, 0, ref end);
            z.RoomId = p.RoomId; // round 24: engine (100 + bonus) % (RaidSimulation.Dragons.cs)
        }
    }
}
