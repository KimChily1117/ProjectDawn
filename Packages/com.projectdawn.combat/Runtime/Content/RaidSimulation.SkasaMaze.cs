#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 7 (user: "2페 맵전환같은거있지않나?" -> "넣기시작하자"): 냉룡 스카사 phase-2 main attack 10
    //  "2PhaseMain" -- the ice maze across the neighbouring maps. Report: Research/bakal-dragons-restore-20261209/R7-SKASA-MAZE.md; dumps
    //  r7/maze.txt (passive objects), r7/anis.txt (frame times), r7/maps.txt (100007439 / 440 / 441), r5/acts.txt (attack_10_* / groggy_2 / proc).
    //  Replaces round 5's PROJECT RULE "10 -> 9" (RaidSimulation.SkasaPhase2.cs SkmStartMain).
    // ---- maps (icedragon.dgn [map specification], greed BBAAAA / BBFFEE): cell (0,1) 100007439, (1,1) 100007440 (the boss room), (2,1)
    //  100007441; left <-> right connected. 439 / 441: 7 tiles = 1568 px, [map tile] + tile [pass type] walkable y 204..456 over the whole
    //  width (DragonGrids.Skasa439 / Skasa441, same generator as the other dragon maps). [pathgate pos] / [pathgate recognize range]:
    //  439 left (-150, 271) 30 200, right (1568, 281) 50 300; 440 left (-1, 262), right (3141, 263) 50 300; 441 left (-4, 289) 50 300,
    //  right (1730, 282) 30 200.
    //  Map index x below = the cell column (0 = 439, 1 = 440, 2 = 441). The boss's map is room 4 (BossRoom); the other two are rooms
    //  SideRoomBase + x (players / objects / zones / events swap ids when the boss changes map, as Hismar's RoarCenter does).
    // ---- the boss (r5/acts.txt attack_10_2phasemain_*.act, groggy_2.act; mob [attack info ex] 10 = Attack_06 bonus 250, [etc attack info
    //  ex] 17 = Attack_10 bonus 0) ----
    //  * 00_Dive (Attack12_Body 33 frames, [UNINTERRUPTIBLE]): ON SET o:2phase_main_pattern 9, NOTICE <7::Skasa_MainNotice_2>; frame 5 (600)
    //    Main_Pattern_State 1; frame 16 (1920) SIMPLE WARNING (415, 0) 700 TIME 1000 POST 100; frames 20..25 300 px forward; frame 26
    //    (3020..3140) body ATTACK BOX x3 (Attack_06 250); frame 31 (3620): boss in map (0,1) -> mazecreator 109086900 in map (1,1) at MAP
    //    (250, 300) FIX RIGHT, else (2900, 300) FIX LEFT (+ WarningMark_Bottom_00); frame 32 (3920) -> custom 15.
    //  * 01_MoveMap (Attack13_Body 21 frames 2980, [UNINTERRUPTIBLE]) ON SET: boss in (0,1): GATE (0,1) RIGHT ON, (1,1) RIGHT ON,
    //    Wall_Direction 1, FIX LEFT, MOVE MAP OBJECT POS 2 1 1000 350; else GATE (1,1) LEFT ON, (2,1) LEFT ON, Wall_Direction 2, FIX RIGHT,
    //    MOVE MAP OBJECT POS 0 1 500 350. Always ADD HIT CHECK APPENDAGE 1 1 (boss), CHARACTER REVIVE POS IN EACH MAP OFF. Frame 20 (2880) -> 16.
    //  * 02_Casting (Attack15Cast_Body loop 960): ON SET Phase_2_Pattern_State 1 + mazeblizzard 109086902 in map (1,1) at (1567, 200) USE MY
    //    DIRECTION; frame 7 (840 in each loop) with Phase_2_Pattern_State 2 -> custom 17.
    //  * proc trigger 1: Phase_2_Pattern_State 1 -> TARGET CASTING o:2phase_main_pattern_time (mob [create var] 30000; 27000 only on hard)
    //    <7::Skasa_breath> + Sara <8::Bakal_SaraSkasaHint3>; NEXT BEHAVIOR Phase_2_Pattern_State 2.
    //  * 03_Breath (Attack16_Body 48 frames 5760, 120 ms a frame): ON SET FLASH 500 / 4600 / 500, WHICH PLAYER FINAL DAMAGE APPENDAGE +100 %
    //    60000 + MOMENT MESSAGE <7::Skasa_damage_bonus>; frame 0 CHARACTER REVIVE POS IN EACH MAP (1400, 330) if the boss is in (0,1), (150, 330)
    //    if in (2,1); frame 1: boss APPENDAGE 10500 damage reduce -40 %, mazebreath 109086901 in (1,1) at (0, 350) RIGHT / (3135, 350) LEFT after
    //    100 ms, mazeblizzard_1 109086915 in the far map ((2,1) / (0,1)) at (775, 200) after 2000 ms; frames 1..44 body ATTACK BOX
    //    [549 -1000 -53 2134 2000 2000] (Attack_10 bonus 0), ATTACKRECT RESET every 200 ms; frame 47 (5640): every gate of the three maps
    //    OFF, REMOVE HIT CHECK APPENDAGE, Wall_Direction 0, custom 25.
    //  * Groggy_2: NOTICE Skasa_Groggy, TARGET CASTING 5000 -> Main_Pattern_State 2, SET STAND ACTION (no damage-reduce appendage).
    // ---- objects (r7/maze.txt) ----
    //  * mazecreator (empty.ani 11 frames x 100): frame k creates mazeicewallcreator 109086904 at PARENT +250k (USE MY DIRECTION); destroyed
    //    at Phase_2_Pattern_State 2.
    //  * mazeicewallcreator: at once 5 mazeicewall 109086905 at PARENT +100 / +75 / +50 / +25 / +0, MAP y 165 / 235 / 305 / 375 / 445; on
    //    maze_blizzard_start 0 -> 1: r(2)+1 of its walls in state 1 (Loop) -> custom 2 (End); then r(2)+1 of its walls in the basic action
    //    (Wait) -> SIMPLE WARNING 100 x 100 TIME 700 POST 100 + custom 0 (Start). Destroyed at Phase_2_Pattern_State 2.
    //  * mazeicewall ([width] 50 70): Wait (LIMIT 1 -> Start; Phase_2_Pattern_State 2 -> DESTROY); Start (IceWallBig_03 1600: the first time
    //    SET FRAME 1; ATTACK frames 2 / 3 (860..980) box [-25 -35 -20 50 70 60 / 112], MazeIceWall.atk -50; frame 4 (980) -> Loop); Loop (DO
    //    NOT PASS; while a character is within DISTANCE X < 52 and DISTANCE Y < 70 it stays PASS ALL; Phase_2_Pattern_State 2 -> smoke after
    //    2000, End after 4000); End (900) -> End2 (frame 3 at 250 PASS ALL, frame 4 at 740 SET STAND -> Wait).
    //  * mazeblizzard 109086902: Wait (Wind_Wait, frame 20 at 1200 -> Ready) -> Ready (Wind, ON SET maze_blizzard_start 1; frame 20 at 2000
    //    -> Blizzard) -> Blizzard (RightSnow_00: [LOOP END] 10 -> 2400 ms, ATTACK frames 60..2260 whole map, ATTACKRECT RESET every 300;
    //    ON REMOVE maze_blizzard_start 0; animation end -> Wait). Phase_2_Pattern_State 2 from any of them -> Loop (Blizzard_Loop [LOOP END]
    //    200 = 40400 ms, ATTACK 60..40260, RESET every 200; frame 29 Phase_2_Pattern_State 0 + DESTROY). MazeBlizzard.atk bonus 200.
    //  * mazeblizzard_1 109086915: Blizzard_Loop 40400, RESET every 200, destroy at the end (MazeBlizzard.atk 200).
    //  * mazebreath 109086901: empty.ani 5 x 200 ms, box [0 -2500 -2500 W 5000 5000] W = 600 / 1200 / 1800 / 2400 / 3500 (forward), RESET every
    //    100; BreathSideRoom_00 at 0 / 920 / 1840 / 2760 / 3680, DESTROY at 4600. MazeBreath.atk bonus 500.
    //  * hitcheckobject 109086921 (one per party member, follows it): Wall_Direction 1: a mazeicewall in state 1 or 2 IS IN AREA POS (+60, 0, 0)
    //    RANGE 80 40 300 of the player and HP > 0 -> ADD HIT CHECK APPENDAGE 2 0 on the player; removed when that is no longer true;
    //    Wall_Direction 2: POS (-60, 0, 0).
    // PROJECT RULES (labelled; 미확인 in the engine):
    //  * the three maps are rooms of the one boss sub room: map of the boss = room 4, the others SideRoomBase + x; a player crosses an open
    //    gate when within |dx| <= recognize x and |dy| <= recognize y / 2 of its [pathgate pos] and arrives 100 px inside the opposite gate of
    //    the next map (Hismar's RoarCenter rule). GATE ... ON opens that side only (one way).
    //  * a wall blocks a player's feet point inside its [width] rect (|dx| < 25, |dy| < 35 px) while it is DO NOT PASS; the PASS ALL hold of
    //    Loop trigger 1 uses DISTANCE X < 52 / Y < 70 to players of the maze map.
    //  * PARENT x offsets (mazecreator columns, the walls of a column) run along the object's facing. Each mazecreator frame trigger fires once.
    //  * IS TARGET STATE 1 / 2 = custom actions 1 (Loop) / 2 (End). IS IN AREA RANGE 80 40 = the full extents centred on the point (x +-40,
    //    y +-20). The player's HIT CHECK APPENDAGE 2 0 blocks the maze blizzard only (mazeblizzard 109086902); the mazebreath, mazeblizzard_1
    //    and the boss's own breath are not blocked. The boss's ADD HIT CHECK APPENDAGE 1 1 has no sim effect.
    //  * WHICH PLAYER (breath ON SET) = the living players in the boss's map; FINAL DAMAGE +100 % = x2 on their boss damage for 60 s. The boss's
    //    -40 % = x1.4 damage taken for 10.5 s (round 5 read -30 % as the x1.3 neutralize).
    //  * mazebreath's empty.ani does not loop: the last frame's box (W 3500) holds until the DESTROY at 4600.
    //  * CHARACTER REVIVE POS IN EACH MAP: a player revived after the breath's frame 0 (until the next MoveMap) comes back in the boss's map at
    //    that point. The boss's death pulls the players of the other maps into the boss's map (at the gate on their side).
    //  * leaving the room resets the maze: the boss goes back to (1,1) at its spawn point, gates off, every maze object removed.
    //  * casting / breath have no [UNINTERRUPTIBLE] line; like the other main acts a neutralize waits until they end.
    //  * QA only (default OFF): PROJECT_DAWN_QA_DRAGON=0:...:maze -> in phase 2 the 2PhaseMain comes 5 s after the main schedule restarts
    //    (server only; see RaidSimulation.QaDragon.cs).
    public static class SkasaMazeRules
    {
        // DragonVar slots (BakalVarietyRules.VLen 160 -> 192)
        public const int VMap = 160, // boss map x - 1 (0 = (1,1) 100007440)
            VGates = 161, // bit x * 2 + side (side 0 left, 1 right)
            VWallDir = 162, // Wall_Direction
            VP2State = 163, // Phase_2_Pattern_State
            VBlizz = 164, // maze_blizzard_start
            VCastTick = 165, // TARGET CASTING <7::Skasa_breath> start tick + 1 (0 = none)
            VBuffMask = 166, VBuffUntil = 167, // FINAL DAMAGE +100 % (player id bits)
            VTakenUntil = 168, // boss damage reduce -40 % until
            VMazes = 169, VSuccess = 170, VRevive = 171, // revive map + 1
            VShieldMask = 172, VBreathWin = 173, VBreathMask = 174, VBreathHits = 175, VBlizzHits = 176, VBlocked = 177, VOnce = 178,
            VLastBlizz = 179, VWalls = 180, VCrossings = 181, VWallHits = 182, VFails = 183, VQa = 184;
        // dragon actions
        public const int ActDive = 53, ActMoveMap = 54, ActCasting = 55, ActBreath = 56, ActGroggy = 57;
        public const int SideRoomBase = 6;
        // ---- the boss ----
        public const int DiveCreatorMs = 3620, DiveMs = 3920, MoveMapMs = 2880, CastLoopMs = 960, CastFrame7Ms = 840, CastMs = 30000;
        public const float CreatorY = 300f, CreatorLeftX = 250f, CreatorRightX = 2900f;
        public const float To2X = 1000f, To0X = 500f, ToY = 350f;
        public const float CastX = 1567f, CastY = 200f; // mazeblizzard
        public const int BreathMs = 5640, BreathHit0 = 120, BreathHit1 = 5400, BreathResetMs = 200, BreathTakenMs = 10500, BuffMs = 60000,
            MazeBreathAtMs = 220, FarAtMs = 2120;
        public static readonly short[] BreathBox = { 549, -1000, -53, 2134, 2000, 2000 };
        public const float BreathBonus = 0f, TakenRate = 1.4f, BuffRate = 2f;
        public const float ReviveX0 = 1400f, ReviveX2 = 150f, ReviveY = 330f; // boss in (0,1) / (2,1)
        public const float MazeBreathX0 = 0f, MazeBreathX1 = 3135f, MazeBreathY = 350f, FarX = 775f, FarY = 200f;
        public const int GroggyMs = 5000;
        // ---- objects ----
        public const int CreatorColumns = 11, CreatorEveryMs = 100;
        public const float ColumnStepPx = 250f;
        public static readonly float[] WallDx = { 100f, 75f, 50f, 25f, 0f };
        public static readonly float[] WallY = { 165f, 235f, 305f, 375f, 445f };
        public const float WallHalfW = 25f, WallHalfD = 35f, WallNearX = 52f, WallNearY = 70f;
        public const int WallFirstSkipMs = 800, WallHit0 = 860, WallHit1 = 980, WallLoopAt = 980, WallSmokeMs = 2000, WallEndAfterMs = 4000,
            WallEndMs = 900, WallPassMs = 250, WallEnd2Ms = 740, WallWarnSize = 100, WallWarnTimeMs = 700, WallWarnPostMs = 100;
        public static readonly short[] WallBox0 = { -25, -35, -20, 50, 70, 60 }, WallBox1 = { -25, -35, -20, 50, 70, 112 };
        public const float WallBonus = -50f;
        // wall states
        public const int WWait = 0, WStart = 1, WLoop = 2, WEnd = 3, WEnd2 = 4;
        // wall Counter bits
        public const int CStarted = 1, CSolid = 2, CTrig = 4, CSmoke = 16, CPending = 32, CFirst = 64, FlagMask = 255, HitShift = 8; // bits 8.. = players hit in this Start
        // blizzard
        public const int BWait = 0, BReady = 1, BBlizz = 2, BLoop = 3;
        public const int BlizzWaitMs = 1200, BlizzReadyMs = 2000, BlizzMs = 2400, BlizzHit0 = 60, BlizzHit1 = 2260, BlizzResetMs = 300,
            LoopMs = 40400, LoopHit1 = 40260, LoopResetMs = 200;
        public const float BlizzBonus = 200f;
        // mazebreath
        public static readonly float[] MazeBreathW = { 600f, 1200f, 1800f, 2400f, 3500f };
        public const int MazeBreathFrameMs = 200, MazeBreathResetMs = 100, MazeBreathLifeMs = 4600, MazeBreathFxEveryMs = 920;
        public const float MazeBreathBonus = 500f;
        // hit check
        public const float ShieldDx = 60f, ShieldHalfX = 40f, ShieldHalfY = 20f;
        // gates: [pathgate pos] / [pathgate recognize range] of 439 / 440 / 441 (left, right)
        public static readonly float[] GateX = { -150f, 1568f, -1f, 3141f, -4f, 1730f };
        public static readonly float[] GateY = { 271f, 281f, 262f, 263f, 289f, 282f };
        public static readonly float[] GateRangeX = { 30f, 50f, 50f, 50f, 50f, 30f };
        public static readonly float[] GateRangeY = { 200f, 300f, 300f, 300f, 300f, 200f };
        public const float ArriveInPx = 100f;
        public static readonly int[] MapIds = { 100007439, 100007440, 100007441 };
        // QA (server only, default OFF)
        public const int QaAfterMs = 5000;

        public static readonly DragonGeo Geo439 = SideGeo(DragonGrids.Skasa439, DragonGrids.Skasa439Cols, DragonGrids.Skasa439Rows);
        public static readonly DragonGeo Geo441 = SideGeo(DragonGrids.Skasa441, DragonGrids.Skasa441Cols, DragonGrids.Skasa441Rows);

        static DragonGeo SideGeo(string[] grid, int cols, int rows) => new DragonGeo
        {
            MapW = 1568f,
            CentreX = 784f,
            CentreY = 328f,
            MinX = 0f,
            MaxX = 1568f,
            MinY = 204f,
            MaxY = 456f,
            SpawnX = 784f,
            SpawnY = ToY,
            StartX = 187f,
            StartY = 289f, // [dungeon start area] 187 289
            HurtX = -149f,
            HurtY = -17f,
            HurtW = 482f,
            HurtD = 55f, // Skasa's body (DragonRules.Geo[0])
            Grid = grid,
            Cols = cols,
            Rows = rows
        };

        public static DragonGeo MapGeo(int x) => x == 0 ? Geo439 : x == 2 ? Geo441 : DragonRules.Geo[DragonRules.Skasa];
    }

    public partial class RaidSimulation
    {
        public const int DragonActSkasaMazeDive = SkasaMazeRules.ActDive,
            DragonActSkasaMoveMap = SkasaMazeRules.ActMoveMap,
            DragonActSkasaCasting = SkasaMazeRules.ActCasting,
            DragonActSkasaMazeBreath = SkasaMazeRules.ActBreath,
            DragonActSkasaGroggy2 = SkasaMazeRules.ActGroggy;
        public const string SkasaHitMazeWall = "SkasaMazeWallHit",
            SkasaHitMazeBlizzard = "SkasaMazeBlizzardHit",
            SkasaHitMazeBreath = "SkasaMazeBreathHit",
            SkasaHitMazeFar = "SkasaMazeFarHit",
            SkasaHitMazeBody = "SkasaBreathBodyHit";
        public static readonly bool QaSkasaMaze = (Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_DRAGON") ?? "").Contains(":maze");

        public static bool SkasaMazeKind(NabelObjectiveKind k) => k == NabelObjectiveKind.SkasaMazeCreator
            || k == NabelObjectiveKind.SkasaMazeColumn
            || k == NabelObjectiveKind.SkasaMazeWall
            || k == NabelObjectiveKind.SkasaMazeBlizzard
            || k == NabelObjectiveKind.SkasaMazeBreath
            || k == NabelObjectiveKind.SkasaMazeFarBlizzard;

        bool SkasaMazeUninterruptible => DragonAction == DragonActSkasaMazeDive
            || DragonAction == DragonActSkasaMoveMap
            || DragonAction == DragonActSkasaCasting
            || DragonAction == DragonActSkasaMazeBreath;

        public bool SkasaRoomActive => InDragonBossRoom && BakalDragon == DragonRules.Skasa;

        /// <summary>The cell column (0 = 100007439, 1 = 100007440, 2 = 100007441) Skasa stands in.</summary>
        public int SkasaBossMap => BakalDragon == DragonRules.Skasa && DragonVar != null && DragonVar.Length > SkasaMazeRules.VMap
            ? Math.Max(0, Math.Min(2, 1 + DragonVar[SkasaMazeRules.VMap]))
            : 1;

        public static bool SkasaSideRoom(int room) => room >= SkasaMazeRules.SideRoomBase && room < SkasaMazeRules.SideRoomBase + 3;

        /// <summary>The map a room id stands for in Skasa's boss room (-1 = not one of them).</summary>
        public int SkasaMapOfRoom(int room) => room == BossRoom ? SkasaBossMap : SkasaSideRoom(room) ? room - SkasaMazeRules.SideRoomBase : -1;

        public int SkasaRoomOfMap(int x) => x == SkasaBossMap ? BossRoom : SkasaMazeRules.SideRoomBase + x;

        public bool SkasaGateOpen(int x, int side) => (DragonVar[SkasaMazeRules.VGates] & (1 << (x * 2 + side))) != 0;

        public bool SkasaMazeShielded(PlayerState p) => (DragonVar[SkasaMazeRules.VShieldMask] & (1 << p.Id)) != 0;

        /// <summary>Breath ON SET FINAL DAMAGE APPENDAGE +100 % (x2 boss damage, 60 s) of this player.</summary>
        public float SkasaMazeDealt(PlayerState owner) => owner != null && BakalDragon == DragonRules.Skasa
            && TickIndex < DragonVar[SkasaMazeRules.VBuffUntil] && (DragonVar[SkasaMazeRules.VBuffMask] & (1 << owner.Id)) != 0
                ? SkasaMazeRules.BuffRate
                : 1f;

        /// <summary>Breath frame 1 APPENDAGE 10500 damage reduce -40 % (x1.4 damage taken).</summary>
        public float SkasaMazeTaken => InDragonBossRoom && BakalDragon == DragonRules.Skasa && TickIndex < DragonVar[SkasaMazeRules.VTakenUntil]
            ? SkasaMazeRules.TakenRate
            : 1f;

        public int SkasaMazeCastStartTick => DragonVar[SkasaMazeRules.VCastTick] - 1;

        bool SkasaMazeSideMove(PlayerState p) => p != null && SkasaRoomActive
            && (SkasaSideRoom(p.RoomId) || p.RoomId == BossRoom && SkasaBossMap == 1 && DragonVar[SkasaMazeRules.VWalls] > 0);

        // ArenaMoveFor: the player's own map (439 / 441 / the maze) + the maze walls
        Vector2 SkasaMazeMove(PlayerState p, Vector2 from, Vector2 to)
        {
            int x = SkasaMapOfRoom(p.RoomId);
            var g = SkasaMazeRules.MapGeo(x);
            var r = DragonRules.Move(g, from, to);

            if (x != 1 || DragonVar[SkasaMazeRules.VWalls] <= 0 || !SkasaWallBlocks(g, r) || SkasaWallBlocks(g, from))
            {
                return r;
            }

            var xo = DragonRules.Move(g, from, new Vector2(to.x, from.y));

            if (!SkasaWallBlocks(g, xo))
            {
                return xo;
            }

            var yo = DragonRules.Move(g, from, new Vector2(from.x, to.y));
            return SkasaWallBlocks(g, yo) ? from : yo;
        }

        /// <summary>True when a solid (DO NOT PASS) maze wall covers this world point of the maze map.</summary>
        public bool SkasaWallBlocks(DragonGeo g, Vector2 w)
        {
            var q = DragonRules.Px(g, w);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.SkasaMazeWall || (o.Counter & SkasaMazeRules.CSolid) == 0)
                {
                    continue;
                }

                if (Math.Abs(q.x - o.Anchor.x) < SkasaMazeRules.WallHalfW && Math.Abs(q.y - o.Anchor.y) < SkasaMazeRules.WallHalfD)
                {
                    return true;
                }
            }

            return false;
        }

        // ============================== rooms ==============================
        void SetSkasaBossMap(int to)
        {
            int from = SkasaBossMap;

            if (to == from)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                Players[i].RoomId = SkasaSwapRoom(Players[i].RoomId, from, to);
            }

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                EldirObjects[i].RoomId = SkasaSwapRoom(EldirObjects[i].RoomId, from, to);
            }

            for (int i = 0; i < Zones.Count; i++)
            {
                Zones[i].RoomId = SkasaSwapRoom(Zones[i].RoomId, from, to);
            }

            for (int i = 0; i < Events.Count; i++)
            {
                Events[i].RoomId = SkasaSwapRoom(Events[i].RoomId, from, to);
            }

            DragonVar[SkasaMazeRules.VMap] = to - 1;
        }

        static int SkasaSwapRoom(int room, int from, int to)
        {
            int x = room == BossRoom ? from : SkasaSideRoom(room) ? room - SkasaMazeRules.SideRoomBase : -1;
            return x < 0 ? room : x == to ? BossRoom : SkasaMazeRules.SideRoomBase + x;
        }

        void ClearSkasaMaze()
        {
            for (int s = SkasaMazeRules.VGates; s <= SkasaMazeRules.VQa; s++)
            {
                if (s != SkasaMazeRules.VMazes && s != SkasaMazeRules.VCrossings && s != SkasaMazeRules.VFails && s != SkasaMazeRules.VBuffMask
                    && s != SkasaMazeRules.VBuffUntil && s != SkasaMazeRules.VSuccess)
                {
                    DragonVar[s] = 0;
                }
            }

            EldirObjects.RemoveAll(o => SkasaMazeKind(o.Kind));
        }

        // BeginDragonRoom (every entry): the party enters (1,1); the boss is there (PROJECT RULE header)
        void SkasaMazeEnterRoom()
        {
            if (BakalDragon != DragonRules.Skasa)
            {
                return;
            }

            ClearSkasaMaze();
            DragonVar[SkasaMazeRules.VMap] = 0;
        }

        // LeaveCurrentBoss (before the stash): everyone back to room 4, the boss back to (1,1)
        void SkasaMazeLeave()
        {
            if (BakalDragon != DragonRules.Skasa)
            {
                return;
            }

            bool running = DragonAction == DragonActSkasaMazeDive || DragonAction == DragonActSkasaMoveMap || DragonAction == DragonActSkasaCasting
                || DragonAction == DragonActSkasaMazeBreath || DragonAction == DragonActSkasaGroggy2;

            for (int i = 0; i < Players.Count; i++)
            {
                if (SkasaSideRoom(Players[i].RoomId))
                {
                    Players[i].RoomId = BossRoom;
                }
            }

            if (SkasaBossMap != 1)
            {
                var g = DragonRules.Geo[DragonRules.Skasa];
                Boss.Position = DragonRules.World(g, g.SpawnX, g.SpawnY);
            }

            if (running)
            {
                DragonVar[SkasaPhase2Rules.VMainState] = 2; // the cut main restarts the proc schedule (T8)
            }

            ClearSkasaMaze();
            DragonVar[SkasaMazeRules.VMap] = 0;
        }

        // BeginDragonDeath: the players of the other maps join the boss's map at the gate on their side
        void SkasaMazeOnDeath()
        {
            if (BakalDragon != DragonRules.Skasa)
            {
                return;
            }

            int bx = SkasaBossMap;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SkasaSideRoom(p.RoomId))
                {
                    continue;
                }

                int x = p.RoomId - SkasaMazeRules.SideRoomBase;
                MoveSkasaMap(p, bx, x < bx ? 0 : 1);
            }

            int map = DragonVar[SkasaMazeRules.VMap];
            ClearSkasaMaze();
            DragonVar[SkasaMazeRules.VMap] = map;
        }

        // ApplyRevives: CHARACTER REVIVE POS IN EACH MAP (breath frame 0 .. the next MoveMap)
        void SkasaMazeRevived(PlayerState p)
        {
            if (!SkasaRoomActive || DragonVar[SkasaMazeRules.VRevive] == 0 || p.RoomId != BossRoom && !SkasaSideRoom(p.RoomId))
            {
                return;
            }

            int x = DragonVar[SkasaMazeRules.VRevive] - 1;
            var g = SkasaMazeRules.MapGeo(x);

            if (p.RoomId != SkasaRoomOfMap(x))
            {
                p.RoomId = SkasaRoomOfMap(x);
                p.RoomChangedTick = TickIndex;
            }

            p.Position = SnapWalkable(g, DragonRules.World(g, x == 0 ? SkasaMazeRules.ReviveX0 : SkasaMazeRules.ReviveX2, SkasaMazeRules.ReviveY));
            Emit("SkasaMazeRevivePos", p.Position, x, p.Id);
        }

        // a player walks through the gate into map x: 100 px inside the gate on that side (side 0 = it arrives at x's left gate)
        void MoveSkasaMap(PlayerState p, int x, int side)
        {
            var g = SkasaMazeRules.MapGeo(x);
            int k = x * 2 + side;
            float gx = SkasaMazeRules.GateX[k], gy = SkasaMazeRules.GateY[k];
            float px = side == 0 ? Math.Max(0f, gx) + SkasaMazeRules.ArriveInPx : Math.Min(g.MapW, gx) - SkasaMazeRules.ArriveInPx;
            p.RoomId = SkasaRoomOfMap(x);
            p.RoomChangedTick = TickIndex;
            p.Position = SnapWalkable(g, DragonRules.World(g, px, gy));
            p.Facing = side == 0 ? 1 : -1;
            p.AttackTime = p.LungeTime = p.DashTime = 0;
            p.JumpHeight = p.JumpVelocity = 0;
            p.Running = false;
            CancelPlayerAction(p);
            Emit("SkasaMazeGateEnter", p.Position, x, p.Id);
        }

        void UpdateSkasaMazeGates()
        {
            if (DragonVar[SkasaMazeRules.VGates] == 0 || BakalTravelBusy)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.Disconnected || DragonHeld(p.Id))
                {
                    continue;
                }

                int x = SkasaMapOfRoom(p.RoomId);

                if (x < 0)
                {
                    continue;
                }

                var q = DragonRules.Px(SkasaMazeRules.MapGeo(x), p.Position);

                for (int side = 0; side < 2; side++)
                {
                    int k = x * 2 + side, nx = x + (side == 0 ? -1 : 1);

                    if (nx < 0 || nx > 2 || !SkasaGateOpen(x, side))
                    {
                        continue;
                    }

                    if (Math.Abs(q.x - SkasaMazeRules.GateX[k]) > SkasaMazeRules.GateRangeX[k]
                        || Math.Abs(q.y - SkasaMazeRules.GateY[k]) > SkasaMazeRules.GateRangeY[k] * .5f)
                    {
                        continue;
                    }

                    MoveSkasaMap(p, nx, side == 0 ? 1 : 0);
                    DragonVar[SkasaMazeRules.VCrossings]++;
                    break;
                }
            }
        }

        void SetSkasaGates(int bits)
        {
            DragonVar[SkasaMazeRules.VGates] = bits;
            Emit("SkasaMazeGates", Boss.Position, bits, -1);
        }

        // ============================== the boss ==============================
        void StartSkasaMazeDive()
        {
            SkpAct(DragonActSkasaMazeDive);
            SkpStoreFrom();
            DragonVar[SkasaPhase2Rules.VMains]++;
            DragonVar[SkasaMazeRules.VMazes]++;
            DragonVar[SkasaPhase2Rules.V2Pat] = 9; // ON SET ACTION o:2phase_main_pattern 9
            Boss.PatternName = "메인 패턴 · 얼음 미로";
            Emit("SkasaMazeDive", Boss.Position, DragonFacing, -1); // NOTICE <7::Skasa_MainNotice_2>
        }

        void StepSkasaMazeDive()
        {
            int t = DragonSubMs;

            if (t >= SkasaPhase2Rules.DiveStateMs && SkpOnce(1))
            {
                DragonVar[SkasaPhase2Rules.VMainState] = 1; // frame 5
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

            if (t >= SkasaMazeRules.DiveCreatorMs && SkpOnce(4))
            {
                bool left = SkasaBossMap == 0; // frame 31: boss in (0,1) -> the columns run right from 250
                var at = new Vector2(left ? SkasaMazeRules.CreatorLeftX : SkasaMazeRules.CreatorRightX, SkasaMazeRules.CreatorY);
                var o = SpawnSkasaMazeObject(NabelObjectiveKind.SkasaMazeCreator, 1, at, left ? 1 : -1);
                Emit("SkasaMazeCreator", o.Position, o.Direction, -1); // + WarningMark_Bottom_00
            }

            if (t >= SkasaMazeRules.DiveMs)
            {
                StartSkasaMoveMap();
            }
        }

        void StartSkasaMoveMap()
        {
            SkpAct(DragonActSkasaMoveMap);
            ReleaseDragonGrab();
            bool from0 = SkasaBossMap == 0;
            DragonVar[SkasaMazeRules.VRevive] = 0; // CHARACTER REVIVE POS IN EACH MAP OFF

            if (from0)
            {
                SetSkasaGates(1 << (0 * 2 + 1) | 1 << (1 * 2 + 1)); // (0,1) RIGHT, (1,1) RIGHT
                DragonVar[SkasaMazeRules.VWallDir] = 1;
                DragonFacing = -1; // FIX LEFT
                SetSkasaBossMap(2);
                Boss.Position = DragonRules.World(SkasaMazeRules.Geo441, SkasaMazeRules.To2X, SkasaMazeRules.ToY);
            }
            else
            {
                SetSkasaGates(1 << (1 * 2 + 0) | 1 << (2 * 2 + 0)); // (1,1) LEFT, (2,1) LEFT
                DragonVar[SkasaMazeRules.VWallDir] = 2;
                DragonFacing = 1; // FIX RIGHT
                SetSkasaBossMap(0);
                Boss.Position = DragonRules.World(SkasaMazeRules.Geo439, SkasaMazeRules.To0X, SkasaMazeRules.ToY);
            }

            SkpStoreFrom();
            Emit("SkasaMazeMoveMap", Boss.Position, SkasaBossMap, -1);
        }

        void StepSkasaMoveMap()
        {
            if (DragonSubMs >= SkasaMazeRules.MoveMapMs)
            {
                StartSkasaCasting();
            }
        }

        void StartSkasaCasting()
        {
            SkpAct(DragonActSkasaCasting);
            DragonVar[SkasaMazeRules.VP2State] = 1; // ON SET: Phase_2_Pattern_State 1
            var o = SpawnSkasaMazeObject(NabelObjectiveKind.SkasaMazeBlizzard, 1, new Vector2(SkasaMazeRules.CastX, SkasaMazeRules.CastY), DragonFacing);
            o.State = SkasaMazeRules.BWait;
            Emit("SkasaMazeBlizzard", o.Position, o.Direction, -1);
            SkasaMazeProc(); // proc trigger 1 sees the state in the same tick
        }

        void StepSkasaCasting()
        {
            int t = DragonSubMs, prev = DragonRules.Ms(TickIndex - 1 - DragonSubTick);

            if (DragonVar[SkasaMazeRules.VP2State] != 2)
            {
                return;
            }

            int a = t - SkasaMazeRules.CastFrame7Ms, b = prev - SkasaMazeRules.CastFrame7Ms;

            if (a >= 0 && (b < 0 || a / SkasaMazeRules.CastLoopMs != b / SkasaMazeRules.CastLoopMs))
            {
                StartSkasaMazeBreath(); // frame 7 with Phase_2_Pattern_State 2
            }
        }

        void StartSkasaMazeBreath()
        {
            SkpAct(DragonActSkasaMazeBreath);
            DragonVar[SkasaMazeRules.VBreathWin] = -1;
            DragonVar[SkasaMazeRules.VBreathMask] = 0;
            int mask = 0, n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                mask |= 1 << p.Id;
                n++;
                Emit("SkasaMazeBuff", p.Position, SkasaMazeRules.BuffMs, p.Id); // FINAL DAMAGE +100 %, MOMENT MESSAGE <7::Skasa_damage_bonus>
            }

            DragonVar[SkasaMazeRules.VBuffMask] = mask;
            DragonVar[SkasaMazeRules.VBuffUntil] = mask != 0 ? TickIndex + DragonRules.Ticks(SkasaMazeRules.BuffMs) : 0;
            DragonVar[SkasaMazeRules.VSuccess] = n;
            DragonVar[SkasaMazeRules.VRevive] = 1 + SkasaBossMap; // frame 0
            Emit("SkasaMazeBreath", Boss.Position, n, -1); // FLASH SCREEN 500 / 4600 / 500
        }

        void StepSkasaMazeBreath()
        {
            int t = DragonSubMs;

            if (t >= SkasaMazeRules.BreathHit0 && SkpOnce(1))
            {
                DragonVar[SkasaMazeRules.VTakenUntil] = TickIndex + DragonRules.Ticks(SkasaMazeRules.BreathTakenMs); // frame 1 APPENDAGE -40 %
            }

            if (t >= SkasaMazeRules.MazeBreathAtMs && SkpOnce(2))
            {
                bool right = SkasaBossMap == 0;
                var at = new Vector2(right ? SkasaMazeRules.MazeBreathX0 : SkasaMazeRules.MazeBreathX1, SkasaMazeRules.MazeBreathY);
                var o = SpawnSkasaMazeObject(NabelObjectiveKind.SkasaMazeBreath, 1, at, right ? 1 : -1);
                Emit("SkasaMazeSideBreath", o.Position, o.Direction, -1);
            }

            if (t >= SkasaMazeRules.FarAtMs && SkpOnce(4))
            {
                int far = SkasaBossMap == 0 ? 2 : 0;
                var o = SpawnSkasaMazeObject(NabelObjectiveKind.SkasaMazeFarBlizzard, far, new Vector2(SkasaMazeRules.FarX, SkasaMazeRules.FarY), 1);
                Emit("SkasaMazeFarBlizzard", o.Position, far, -1);
            }

            if (t >= SkasaMazeRules.BreathHit0 && t < SkasaMazeRules.BreathHit1)
            {
                int win = t / SkasaMazeRules.BreathResetMs; // ATTACKRECT RESET every 200 ms

                if (win != DragonVar[SkasaMazeRules.VBreathWin])
                {
                    DragonVar[SkasaMazeRules.VBreathWin] = win;
                    DragonVar[SkasaMazeRules.VBreathMask] = 0;
                }

                var s = DragonRules.Px(CurrentDragonGeo, Boss.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];
                    int bit = 1 << p.Id;

                    if ((DragonVar[SkasaMazeRules.VBreathMask] & bit) != 0 || !CanBeHit(p) || !DragonBoxTouches(p, s, DragonFacing, SkasaMazeRules.BreathBox, -1))
                    {
                        continue;
                    }

                    DragonVar[SkasaMazeRules.VBreathMask] |= bit;
                    DragonVar[SkasaMazeRules.VBreathHits]++;
                    DragonHit(p, SkasaMazeRules.BreathBonus, SkasaHitMazeBody, win);
                }
            }

            if (t >= SkasaMazeRules.BreathMs)
            {
                SetSkasaGates(0); // frame 47: every gate OFF, REMOVE HIT CHECK APPENDAGE, Wall_Direction 0
                DragonVar[SkasaMazeRules.VWallDir] = 0;
                DragonVar[SkasaMazeRules.VShieldMask] = 0;
                StartSkasaGroggy2();
            }
        }

        void StartSkasaGroggy2()
        {
            SkpAct(DragonActSkasaGroggy2);
            DragonVar[SkasaPhase2Rules.VGroggys]++;
            Boss.PatternName = "그로기 · 공격 기회";
            Emit("SkasaGroggy2", Boss.Position, SkasaMazeRules.GroggyMs, -1); // NOTICE <7::Skasa_Groggy>, TARGET CASTING 5000
        }

        void StepSkasaGroggy2()
        {
            if (DragonSubMs >= SkasaMazeRules.GroggyMs)
            {
                DragonVar[SkasaPhase2Rules.VMainState] = 2; // NEXT BEHAVIOR: Main_Pattern_State 2, SET STAND ACTION
                HrEnd();
            }
        }

        bool StepSkasaMaze()
        {
            switch (DragonAction)
            {
                case DragonActSkasaMazeDive:
                    StepSkasaMazeDive();
                    return true;
                case DragonActSkasaMoveMap:
                    StepSkasaMoveMap();
                    return true;
                case DragonActSkasaCasting:
                    StepSkasaCasting();
                    return true;
                case DragonActSkasaMazeBreath:
                    StepSkasaMazeBreath();
                    return true;
                case DragonActSkasaGroggy2:
                    StepSkasaGroggy2();
                    return true;
            }

            return false;
        }

        // proc trigger 1 (TARGET CASTING <7::Skasa_breath>)
        void SkasaMazeProc()
        {
            if (DragonVar[SkasaMazeRules.VP2State] == 1 && DragonVar[SkasaMazeRules.VCastTick] == 0)
            {
                DragonVar[SkasaMazeRules.VCastTick] = TickIndex + 1;
                Emit("SkasaMazeCast", Boss.Position, SkasaMazeRules.CastMs, -1); // MAINTAIN MOVE MAP, SCREEN GAUGE, Monsterface 2209
                Emit("SkasaMazeSaraHint", Boss.Position, 5500, -1); // <8::Bakal_SaraSkasaHint3>
            }
            else if (DragonVar[SkasaMazeRules.VCastTick] > 0
                && TickIndex >= SkasaMazeCastStartTick + DragonRules.Ticks(SkasaMazeRules.CastMs))
            {
                DragonVar[SkasaMazeRules.VCastTick] = 0;
                DragonVar[SkasaMazeRules.VP2State] = 2; // NEXT BEHAVIOR
                Emit("SkasaMazeCastEnd", Boss.Position, 0, -1);
            }
        }

        // ============================== every tick in Skasa's boss room (UpdateDragon, before UpdateSkasaMain) ==============================
        void UpdateSkasaMaze()
        {
            if (!SkasaRoomActive)
            {
                return;
            }

            if (QaSkasaMaze && Boss.Phase >= 2 && DragonVar[SkasaPhase2Rules.V2Pat] == 10
                && (DragonVar[SkasaPhase2Rules.VProc] & SkasaPhase2Rules.P7) != 0
                && TickIndex >= DragonVar[SkasaPhase2Rules.VPatTime] + DragonRules.Ticks(SkasaMazeRules.QaAfterMs)
                && TickIndex < DragonVar[SkasaPhase2Rules.VPatTime] + DragonRules.Ticks(SkasaPhase2Rules.MainEveryMs))
            {
                DragonVar[SkasaPhase2Rules.VPatTime] = TickIndex - DragonRules.Ticks(SkasaPhase2Rules.MainEveryMs); // QA: due now
                DragonVar[SkasaMazeRules.VQa]++;
            }

            SkasaMazeProc();
            UpdateSkasaMazeGates();
            UpdateSkasaMazeShields();
            UpdateSkasaMazeObjects();
        }

        // hitcheckobject: the wall on the blizzard's side of the player (Wall_Direction 1: +60, 2: -60)
        void UpdateSkasaMazeShields()
        {
            int dir = DragonVar[SkasaMazeRules.VWallDir], mask = 0;

            if (dir != 0)
            {
                var g = SkasaMazeRules.MapGeo(1);
                float dx = dir == 1 ? SkasaMazeRules.ShieldDx : -SkasaMazeRules.ShieldDx;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Hp <= 0 || p.Departed || SkasaMapOfRoom(p.RoomId) != 1)
                    {
                        continue;
                    }

                    var q = DragonRules.Px(g, p.Position);

                    for (int k = 0; k < EldirObjects.Count; k++)
                    {
                        var o = EldirObjects[k];

                        if (!o.Active || o.Kind != NabelObjectiveKind.SkasaMazeWall || o.State != SkasaMazeRules.WLoop && o.State != SkasaMazeRules.WEnd)
                        {
                            continue;
                        }

                        if (Math.Abs(o.Anchor.x - (q.x + dx)) <= SkasaMazeRules.ShieldHalfX && Math.Abs(o.Anchor.y - q.y) <= SkasaMazeRules.ShieldHalfY)
                        {
                            mask |= 1 << p.Id;
                            break;
                        }
                    }
                }
            }

            DragonVar[SkasaMazeRules.VShieldMask] = mask;
        }

        NabelObjective SpawnSkasaMazeObject(NabelObjectiveKind kind, int map, Vector2 px, int dir)
        {
            var g = SkasaMazeRules.MapGeo(map);
            var o = SpawnDragonObject(kind, DragonRules.World(g, px.x, px.y), dir);
            o.Anchor = px; // map px of its own map
            o.RoomId = SkasaRoomOfMap(map);
            return o;
        }

        void SkzState(NabelObjective o, int s)
        {
            o.State = s;
            o.StateStartTick = TickIndex;
        }

        // a hit in any of the three maps (the zone lives in the player's room)
        void SkzHit(PlayerState p, float bonus, string tag, int src)
        {
            if (p.RoomId == BossRoom)
            {
                DragonHit(p, bonus, tag, src);
                return;
            }

            HismarRcHitRoom(p, bonus, tag, src);
        }

        bool SkzCanHit(PlayerState p, int map) => p.Hp > 0 && !p.Departed && p.Invulnerable <= 0f && !DragonHeld(p.Id) && SkasaMapOfRoom(p.RoomId) == map;

        // a 3-D overlap of a box (x forward by facing) with the player's [DAMAGE BOX]es, in map g
        bool SkzBoxTouches(PlayerState p, DragonGeo g, Vector2 ownerPx, int facing, short[] box)
        {
            if (dragonBoxes == null)
            {
                dragonBoxes = new RaidDamageBoxes.Box[8];
            }

            var q = DragonRules.Px(g, p.Position);
            float pz = p.JumpHeight * DragonRules.HeightPx;
            int n = PlayerDamageBoxes(p, dragonBoxes);
            float w = box[3], ax = facing > 0 ? ownerPx.x + box[0] : ownerPx.x - box[0] - w, ay = ownerPx.y + box[1], az = box[2], ad = box[4], ah = box[5];

            for (int k = 0; k < n; k++)
            {
                var dd = dragonBoxes[k];
                float bx = q.x + dd.X, by = q.y + dd.Y, bz = pz + dd.Z;

                if (ax + w >= bx && bx + dd.W >= ax && ay + ad >= by && by + dd.D >= ay && az + ah >= bz && bz + dd.H >= az)
                {
                    return true;
                }
            }

            return false;
        }

        void UpdateSkasaMazeObjects()
        {
            int blizz = DragonVar[SkasaMazeRules.VBlizz], p2 = DragonVar[SkasaMazeRules.VP2State];
            bool rising = blizz == 1 && DragonVar[SkasaMazeRules.VLastBlizz] == 0, dead = false;
            DragonVar[SkasaMazeRules.VLastBlizz] = blizz;
            int n = EldirObjects.Count, walls = 0;

            for (int i = 0; i < n; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !SkasaMazeKind(o.Kind))
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.StateStartTick), map = SkasaMapOfRoom(o.RoomId);
                var g = SkasaMazeRules.MapGeo(map < 0 ? 1 : map);

                switch (o.Kind)
                {
                    case NabelObjectiveKind.SkasaMazeCreator:
                        if (p2 == 2)
                        {
                            o.Active = false;
                            dead = true;
                            break;
                        }

                        for (int k = 0; k < SkasaMazeRules.CreatorColumns; k++)
                        {
                            if ((o.Counter & (1 << k)) == 0 && ms >= k * SkasaMazeRules.CreatorEveryMs)
                            {
                                o.Counter |= 1 << k;
                                SpawnSkasaMazeColumn(o.Anchor.x + o.Direction * SkasaMazeRules.ColumnStepPx * k, o.Direction, k);
                            }
                        }

                        break;
                    case NabelObjectiveKind.SkasaMazeColumn:
                        if (p2 == 2)
                        {
                            o.Active = false;
                            dead = true;
                            break;
                        }

                        if (rising)
                        {
                            SkasaColumnBlizzard(o);
                        }

                        break;
                    case NabelObjectiveKind.SkasaMazeWall:
                        if (StepSkasaMazeWall(o, ms, g, p2))
                        {
                            dead = true;
                        }
                        else
                        {
                            walls++;
                        }

                        break;
                    case NabelObjectiveKind.SkasaMazeBlizzard:
                        if (StepSkasaMazeBlizzard(o, ms, p2))
                        {
                            dead = true;
                        }

                        break;
                    case NabelObjectiveKind.SkasaMazeFarBlizzard:
                        if (ms >= SkasaMazeRules.LoopMs)
                        {
                            o.Active = false;
                            dead = true;
                            Emit("SkasaMazeFarEnd", o.Position, 0, -1);
                            break;
                        }

                        if (ms >= SkasaMazeRules.BlizzHit0 && ms < SkasaMazeRules.LoopHit1)
                        {
                            SkzWindowHits(o, ms, SkasaMazeRules.LoopResetMs, map, false, SkasaMazeRules.BlizzBonus, SkasaHitMazeFar);
                        }

                        break;
                    case NabelObjectiveKind.SkasaMazeBreath:
                        if (ms >= SkasaMazeRules.MazeBreathLifeMs)
                        {
                            o.Active = false;
                            dead = true;
                            break;
                        }

                        StepSkasaMazeBreathObject(o, ms, g, map);
                        break;
                }
            }

            DragonVar[SkasaMazeRules.VWalls] = walls;

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && SkasaMazeKind(o.Kind));
            }
        }

        void SpawnSkasaMazeColumn(float x, int dir, int k)
        {
            var c = SpawnSkasaMazeObject(NabelObjectiveKind.SkasaMazeColumn, 1, new Vector2(x, SkasaMazeRules.CreatorY), dir);
            c.Variant = k;

            for (int r = 0; r < SkasaMazeRules.WallY.Length; r++)
            {
                var w = SpawnSkasaMazeObject(NabelObjectiveKind.SkasaMazeWall, 1, new Vector2(x + dir * SkasaMazeRules.WallDx[r], SkasaMazeRules.WallY[r]), dir);
                w.OwnerId = c.Id;
                w.Variant = r;
                w.State = SkasaMazeRules.WWait;
            }
        }

        // maze_blizzard_start 0 -> 1: r(2)+1 Loop walls -> End, then r(2)+1 Wait walls -> warning + Start
        void SkasaColumnBlizzard(NabelObjective c)
        {
            SkasaPickWalls(c, SkasaMazeRules.WLoop, false);
            SkasaPickWalls(c, SkasaMazeRules.WWait, true);
        }

        void SkasaPickWalls(NabelObjective c, int state, bool rebuild)
        {
            int avail = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var w = EldirObjects[i];

                if (w.Active && w.Kind == NabelObjectiveKind.SkasaMazeWall && w.OwnerId == c.Id && w.State == state)
                {
                    avail |= 1 << w.Variant;
                }
            }

            int want = 1 + (int)(NextRandom() % 2u); // GET TARGET RANDOM r(2)+1

            for (int k = 0; k < want && avail != 0; k++)
            {
                int count = 0;

                for (int b = 0; b < 5; b++)
                {
                    count += (avail >> b) & 1;
                }

                int pick = (int)(NextRandom() % (uint)count), row = -1;

                for (int b = 0; b < 5; b++)
                {
                    if (((avail >> b) & 1) != 0 && pick-- == 0)
                    {
                        row = b;
                        break;
                    }
                }

                avail &= ~(1 << row);

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var w = EldirObjects[i];

                    if (!w.Active || w.Kind != NabelObjectiveKind.SkasaMazeWall || w.OwnerId != c.Id || w.Variant != row)
                    {
                        continue;
                    }

                    if (rebuild)
                    {
                        Emit("SkasaMazeWallWarn", w.Position, SkasaMazeRules.WallWarnSize, -1); // SIMPLE WARNING 100 x 100 TIME 700 POST 100
                        Events[Events.Count - 1].RoomId = w.RoomId;
                        w.Counter &= SkasaMazeRules.FlagMask & ~SkasaMazeRules.CFirst;
                        SkzState(w, SkasaMazeRules.WStart);
                    }
                    else
                    {
                        SkzState(w, SkasaMazeRules.WEnd);
                    }

                    break;
                }
            }
        }

        // returns true when the wall is destroyed
        bool StepSkasaMazeWall(NabelObjective o, int ms, DragonGeo g, int p2)
        {
            switch (o.State)
            {
                case SkasaMazeRules.WWait:
                    o.Counter &= ~SkasaMazeRules.CSolid;

                    if (p2 == 2)
                    {
                        o.Active = false; // Phase_2_Pattern_State 2 -> DESTROY
                        return true;
                    }

                    if ((o.Counter & SkasaMazeRules.CStarted) == 0)
                    {
                        o.Counter |= SkasaMazeRules.CStarted | SkasaMazeRules.CFirst; // LIMIT 1 -> Start (ON SET LIMIT 1 SET FRAME 1)
                        SkzState(o, SkasaMazeRules.WStart);
                    }

                    return false;
                case SkasaMazeRules.WStart:
                {
                    int local = ms + ((o.Counter & SkasaMazeRules.CFirst) != 0 ? SkasaMazeRules.WallFirstSkipMs : 0);

                    if (local >= SkasaMazeRules.WallHit0 && local < SkasaMazeRules.WallHit1)
                    {
                        var box = local < 920 ? SkasaMazeRules.WallBox0 : SkasaMazeRules.WallBox1;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            int bit = 1 << (SkasaMazeRules.HitShift + p.Id); // one hit per Start (no ATTACKRECT RESET)

                            if ((o.Counter & bit) != 0 || !SkzCanHit(p, 1) || !SkzBoxTouches(p, g, o.Anchor, o.Direction, box))
                            {
                                continue;
                            }

                            o.Counter |= bit;
                            DragonVar[SkasaMazeRules.VWallHits]++;
                            SkzHit(p, SkasaMazeRules.WallBonus, SkasaHitMazeWall, o.Id);
                        }
                    }

                    if (local >= SkasaMazeRules.WallLoopAt)
                    {
                        // Loop ON SET: DO NOT PASS + trigger 1 ON (checked below in the same pass)
                        o.Counter = (o.Counter | SkasaMazeRules.CSolid | SkasaMazeRules.CTrig) & ~(SkasaMazeRules.CSmoke | SkasaMazeRules.CPending);
                        SkzState(o, SkasaMazeRules.WLoop);
                        SkasaWallHold(o, g);
                    }

                    return false;
                }
                case SkasaMazeRules.WLoop:
                    SkasaWallHold(o, g);

                    if (p2 == 2 && (o.Counter & SkasaMazeRules.CPending) == 0)
                    {
                        o.Counter |= SkasaMazeRules.CPending;
                        o.NextActionTick = TickIndex;
                    }

                    if ((o.Counter & SkasaMazeRules.CPending) != 0)
                    {
                        int since = DragonRules.Ms(TickIndex - o.NextActionTick);

                        if (since >= SkasaMazeRules.WallSmokeMs && (o.Counter & SkasaMazeRules.CSmoke) == 0)
                        {
                            o.Counter |= SkasaMazeRules.CSmoke;
                            Emit("SkasaMazeWallSmoke", o.Position, 0, -1);
                            Events[Events.Count - 1].RoomId = o.RoomId;
                        }

                        if (since >= SkasaMazeRules.WallEndAfterMs)
                        {
                            SkzState(o, SkasaMazeRules.WEnd);
                        }
                    }

                    return false;
                case SkasaMazeRules.WEnd:
                    if (ms >= SkasaMazeRules.WallEndMs)
                    {
                        SkzState(o, SkasaMazeRules.WEnd2);
                    }

                    return false;
                case SkasaMazeRules.WEnd2:
                    if (ms >= SkasaMazeRules.WallPassMs)
                    {
                        o.Counter &= ~SkasaMazeRules.CSolid; // frame 3 PASS ALL
                    }

                    if (ms >= SkasaMazeRules.WallEnd2Ms)
                    {
                        o.Counter &= ~SkasaMazeRules.CPending;
                        SkzState(o, SkasaMazeRules.WWait); // frame 4 SET STAND ACTION
                    }

                    return false;
            }

            return false;
        }

        // Loop trigger 1: PASS ALL while a character is near; DO NOT PASS (and the trigger off) once none is
        void SkasaWallHold(NabelObjective o, DragonGeo g)
        {
            if ((o.Counter & SkasaMazeRules.CTrig) == 0)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || SkasaMapOfRoom(p.RoomId) != 1)
                {
                    continue;
                }

                var q = DragonRules.Px(g, p.Position);

                if (Math.Abs(q.x - o.Anchor.x) < SkasaMazeRules.WallNearX && Math.Abs(q.y - o.Anchor.y) < SkasaMazeRules.WallNearY)
                {
                    o.Counter &= ~SkasaMazeRules.CSolid;
                    return;
                }
            }

            o.Counter = (o.Counter | SkasaMazeRules.CSolid) & ~SkasaMazeRules.CTrig;
        }

        // returns true when destroyed
        bool StepSkasaMazeBlizzard(NabelObjective o, int ms, int p2)
        {
            if (p2 == 2 && o.State != SkasaMazeRules.BLoop)
            {
                if (o.State == SkasaMazeRules.BBlizz)
                {
                    DragonVar[SkasaMazeRules.VBlizz] = 0; // ON REMOVE ACTION
                }

                o.Counter = 0;
                o.NextActionTick = -1;
                SkzState(o, SkasaMazeRules.BLoop);
                Emit("SkasaMazeBlizzardLoop", o.Position, 0, -1);
                return false;
            }

            switch (o.State)
            {
                case SkasaMazeRules.BWait:
                    if (ms >= SkasaMazeRules.BlizzWaitMs)
                    {
                        SkzState(o, SkasaMazeRules.BReady);
                        DragonVar[SkasaMazeRules.VBlizz] = 1; // ON SET maze_blizzard_start 1
                        Emit("SkasaMazeBlizzardReady", o.Position, 0, -1);
                    }

                    break;
                case SkasaMazeRules.BReady:
                    if (ms >= SkasaMazeRules.BlizzReadyMs)
                    {
                        o.Counter = 0;
                        o.NextActionTick = -1;
                        SkzState(o, SkasaMazeRules.BBlizz);
                        Emit("SkasaMazeBlizzardGo", o.Position, 0, -1); // FLASH SCREEN 300 / 2000 / 300
                    }

                    break;
                case SkasaMazeRules.BBlizz:
                    if (ms >= SkasaMazeRules.BlizzHit0 && ms < SkasaMazeRules.BlizzHit1)
                    {
                        SkzWindowHits(o, ms, SkasaMazeRules.BlizzResetMs, 1, true, SkasaMazeRules.BlizzBonus, SkasaHitMazeBlizzard);
                    }

                    if (ms >= SkasaMazeRules.BlizzMs)
                    {
                        DragonVar[SkasaMazeRules.VBlizz] = 0; // ON REMOVE ACTION
                        SkzState(o, SkasaMazeRules.BWait); // animation end -> the basic action
                    }

                    break;
                case SkasaMazeRules.BLoop:
                    if (ms >= SkasaMazeRules.BlizzHit0 && ms < SkasaMazeRules.LoopHit1)
                    {
                        SkzWindowHits(o, ms, SkasaMazeRules.LoopResetMs, 1, true, SkasaMazeRules.BlizzBonus, SkasaHitMazeBlizzard);
                    }

                    if (ms >= SkasaMazeRules.LoopMs)
                    {
                        DragonVar[SkasaMazeRules.VP2State] = 0; // frame 29: Phase_2_Pattern_State 0 + DESTROY
                        o.Active = false;
                        Emit("SkasaMazeBlizzardEnd", o.Position, 0, -1);
                        return true;
                    }

                    break;
            }

            return false;
        }

        // a whole-map box: every player of the map once per ATTACKRECT RESET window (o.NextActionTick = window, o.Counter = hit ids)
        void SkzWindowHits(NabelObjective o, int ms, int resetMs, int map, bool shieldable, float bonus, string tag)
        {
            int win = ms / resetMs;

            if (win != o.NextActionTick)
            {
                o.NextActionTick = win;
                o.Counter = 0;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int bit = 1 << p.Id;

                if ((o.Counter & bit) != 0 || !SkzCanHit(p, map))
                {
                    continue;
                }

                o.Counter |= bit;

                if (shieldable && SkasaMazeShielded(p))
                {
                    DragonVar[SkasaMazeRules.VBlocked]++;
                    continue;
                }

                if (shieldable)
                {
                    DragonVar[SkasaMazeRules.VBlizzHits]++;
                }

                SkzHit(p, bonus, tag, o.Id);
            }
        }

        void StepSkasaMazeBreathObject(NabelObjective o, int ms, DragonGeo g, int map)
        {
            float w = SkasaMazeRules.MazeBreathW[Math.Min(4, ms / SkasaMazeRules.MazeBreathFrameMs)];
            int win = ms / SkasaMazeRules.MazeBreathResetMs;

            if (win != o.NextActionTick)
            {
                o.NextActionTick = win;
                o.Counter = 0;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int bit = 1 << p.Id;

                if ((o.Counter & bit) != 0 || !SkzCanHit(p, map))
                {
                    continue;
                }

                float dx = (DragonRules.Px(g, p.Position).x - o.Anchor.x) * o.Direction;

                if (dx < 0f || dx > w)
                {
                    continue;
                }

                o.Counter |= bit;
                DragonVar[SkasaMazeRules.VFails]++;
                SkzHit(p, SkasaMazeRules.MazeBreathBonus, SkasaHitMazeBreath, o.Id);
            }
        }
    }
}
