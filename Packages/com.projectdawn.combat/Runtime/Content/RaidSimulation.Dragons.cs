#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-20 round 10: the Bakal raid's three dragons share one dungeon / room / door / AI / neutralize / death frame (moved here from
    //  RaidSimulation.Skasa.cs). Report: Research/BAKAL-SKASA-IMPL-20261120.md "10라운드". Per-dragon attack code:
    //  RaidSimulation.Skasa.cs (냉룡 스카사), RaidSimulation.Hismar.cs (광룡 히스마), RaidSimulation.Spirazzi.cs (사룡 스피라찌).
    //
    // ORIGINAL (contents/2022/bakalraid, cache Research/bakal-skasa-impl-20261120/cache.pkl, dumps r10/):
    //  * dungeons (.dgn [maze info] / [map specification] / [start map] / [boss map]):
    //      100003150 icedragon  : start (0,0) 100007445, start link (0,1) 100007439, boss (1,1) 100007440
    //      100003152 maddragon  : start (0,0) 100007459, start link = boss (0,1) 100007456
    //      100003151 poisondragon: start (0,0) 100007446, start link = boss (1,2) 100007451
    //    ([start map] x y X Y: the start map and the cell its gate leads to. Skasa's walk 445 -> 439 -> 440 is the round-1 reading.)
    //  * board cells (bakal.etc [LOCATIONS] / [shortcut info]): Skasa 26, Hismar 40, Spirazzi 12 (handover note; slotdragon positions).
    //  * every dragon .mob: [HP MAX] * 42893 (= 0.287 x Bakal's 149454), [neutralize info] [hp percent gauge] 150.0, [gauge recovery time]
    //    20000, [destroy gauge increase rate] 1.75; [allow damage state info] 0 15000 (Skasa, Hismar) / 0 20000 (Spirazzi); the neutralize
    //    act's APPENDAGE 20000 ms DAMAGE REDUCE -30 % (Spirazzi: o:neutralize_buff_rate 30 / o:neutralize_buff_time 20000).
    //  * kill texts String 7 Bakal_SkasaDie / Bakal_HismarDie / Bakal_SparazziDie; bakalmonster.cos BUFF COUNT 2 for all three.
    // PROJECT RULES (labelled):
    //  * the room doors follow the Skasa rooms of round 8: the start room's forward door is "down" (its gate leads to the start-link cell),
    //    its outer door "up" (to the route cell the party came from, the hatcheries are skipped); a boss room's back door is its left edge
    //    (the party enters at [dungeon start area] 187 289). The original moves the party to the field after a kill ([BAKAL DUNGEON START
    //    MOVEMAP] in Hismar / Spirazzi last.act); here the doors open instead, as for Skasa.
    //  * an attack this minimal version does not build is treated as "in cooltime" (the .ai tree returns -1 = nothing, a .lua chain falls
    //    through to its next line), as for Skasa in round 1.
    //  * the neutralize gauge uses the Nabel rule (user 2026-11-20 Q1), for all three dragons.
    public sealed class DragonGeo
    {
        public float MapW, CentreX, CentreY, MinX, MaxX, MinY, MaxY, SpawnX, SpawnY, StartX, StartY, HurtX, HurtY, HurtW, HurtD;
        public int SpawnFacing = -1;
        public string[] Grid;
        public int Cols, Rows;
        // 2026-12-08: a room from DungeonRooms (editable in ProjectDawn > 던전 맵 편집); several rectangles = their union
        public DungeonRooms.Room Room;
    }

    public static class DragonRules
    {
        public const int Skasa = 0, Hismar = 1, Spirazzi = 2, Count = 3;
        public const float PxX = 56f, PxY = 32f, VulnRate = 1.3f, GaugePercent = 150f, GaugeIncrease = 1.75f, HeightPx = 65f;
        // PROJECT RULE (user 2026-11-21: dragon neutralize should happen 1-2 times per fight): dealt damage counts x GaugeDepletionRate toward the
        //  gauge. The gauge SIZE keeps the source shape ([hp percent gauge] 150 % of max HP x [destroy gauge increase rate] 1.75 per break); at
        //  rate 1 the first break needed 150 % of max HP and was never reached. Tuned with the harness full-run (Research/BAKAL-SKASA-IMPL-20261120.md
        //  round 18). Not original data.
        public const float GaugeDepletionRate = 6f;
        public const int GaugeRecoveryMs = 20000, VulnMs = 20000;
        public static readonly string[] Names = { "냉룡 스카사", "광룡 히스마", "사룡 스피라찌" };
        public static readonly string[] DieText = { "냉룡 스카사 처치!", "광룡 히스마 처치!", "사룡 스피라찌 봉인!" }; // String 7 Bakal_*Die
        public static readonly int[] DungeonIds = { 100003150, 100003152, 100003151 };
        public static readonly int[] BoardCells = { 26, 40, 12 };
        public static readonly int[][] Maps =
        {
            new[] { 100007445, 100007439, 100007440 },
            new[] { 100007459, 100007456 },
            new[] { 100007446, 100007451 }
        };
        public static readonly int[] BossRoom = { 2, 1, 1 };
        // incoming: the time the incoming act hands over to the stand action (Skasa incoming.act frame 30 = 4180 ms; Hismar incomming.act
        //  frame 30 = 6040 ms SET STAND ACTION; Spirazzi raid/incomming.act frame 45 = 5460 ms SET VISIBLITY / SET ATTACK ACTION SpawnZombie
        //  (not built -> stand)); last: Last.ani 1680 / Last.ani 3520 / Last_1phase.ani 2420 ms; neutralize = [allow damage state info]
        public static readonly int[] IncomingMs = { 4180, 6040, 5460 },
            LastMs = { 1680, 3520, 2420 },
            NeutralizeMs =
        {
            15000,
            15000,
            20000
        };
        public static readonly DragonGeo[] Geo ={
   // 100007440: 14 tiles = 3136 px, walkable y 200..456 (a rectangle: IceDragon tiles rows 0..9, [map tile] rows 38..39); bakalmonster.cos
   //  POSITION 1300 300, [fix direction] left; stay.ani [DAMAGE BOX] -149 -17 -50 482 55 428 (the round-1 value).
   //  PROJECT RULE (user 2026-11-21 round 19 "맵이 오른쪽으로 너무 비어있던데 오른쪽 맨끝에 있다가 ..."): Skasa starts at the far right
   //  of the 3136 px room (SkasaRules.FarRightX = 2800, its 149 px rear hurtbox and the tail inside the map) instead of POSITION 1300 300;
   //  the dive (RaidSimulation.SkasaDive.cs) then brings it to the party.
   new DragonGeo
   {
       MapW=3136f,
       CentreX=1568f,
       CentreY=328f,
       MinX=DungeonRooms.Skasa.MinX,
       MaxX=DungeonRooms.Skasa.MaxX,
       MinY=DungeonRooms.Skasa.MinY,
       MaxY=DungeonRooms.Skasa.MaxY,
       SpawnX=DungeonRooms.Skasa.PointX("spawn"), // SkasaRules.FarRightX (project rule) unless edited
       SpawnY=DungeonRooms.Skasa.PointY("spawn"),
       StartX=DungeonRooms.Skasa.PointX("start"),
       StartY=DungeonRooms.Skasa.PointY("start"),
       Room=DungeonRooms.Skasa,
       HurtX=-149f,
       HurtY=-17f,
       HurtW=482f,
       HurtD=55f
   },
   // 100007456: 7 tiles = 1568 px (o:map_right_x 1567), DragonGrids.Hismar456 (y 204..456); spawn = where incomming.act lands: TELEPORT MAP
   //  960 60 then the INTERPOLATION MOVE TARGET offsets (42 + 25 + 40 - 50 + 20, 20 + 55 + 75 + 90) = (1037, 300), SET DIRECTION LEFT at
   //  frame 30; stay.ani [DAMAGE BOX] -208 -50 0 578 100 364
   new DragonGeo
   {
       MapW=1568f,
       CentreX=784f,
       CentreY=328f,
       MinX=0f,
       MaxX=1568f,
       MinY=204f,
       MaxY=456f,
       SpawnX=1037f,
       SpawnY=300f,
       StartX=187f,
       StartY=289f,
       HurtX=-208f,
       HurtY=-50f,
       HurtW=578f,
       HurtD=100f,
       Grid=DragonGrids.Hismar456,
       Cols=DragonGrids.Hismar456Cols,
       Rows=DragonGrids.Hismar456Rows
   },
   // 100007451: 8 tiles = 1792 px, DragonGrids.Spirazzi451 (y 12..456; [dungeon movable area] 1 -3 1790 470); raid/incomming.act starts
   //  at TELEPORT MAP o:incomming_x 1355 MAP o:map_top_y 0 and at frame 35 (4080 ms) TELEPORTs to MAP o:incomming_x MAP o:map_center_y
   //  (1355, 230), SET DIRECTION LEFT at frame 45; 00_Raid/Stay.ani [DAMAGE BOX] -235 -110 -92 700 172 454
   new DragonGeo
   {
       MapW=1792f,
       CentreX=896f,
       CentreY=328f,
       MinX=0f,
       MaxX=1792f,
       MinY=12f,
       MaxY=456f,
       SpawnX=1355f,
       SpawnY=230f,
       StartX=187f,
       StartY=289f,
       HurtX=-235f,
       HurtY=-110f,
       HurtW=700f,
       HurtD=172f,
       Grid=DragonGrids.Spirazzi451,
       Cols=DragonGrids.Spirazzi451Cols,
       Rows=DragonGrids.Spirazzi451Rows
   }};

        public static Vector2 World(DragonGeo g, float px, float py) => new Vector2((px - g.CentreX) / PxX, (g.CentreY - py) / PxY);

        public static Vector2 Px(DragonGeo g, Vector2 w) => new Vector2(w.x * PxX + g.CentreX, g.CentreY - w.y * PxY);

        public static bool Walkable(DragonGeo g, Vector2 w)
        {
            var p = Px(g, w);

            if (g.Grid == null && g.Room != null && g.Room.Multi)
            {
                return g.Room.Inside(p.x, p.y);
            }

            if (g.Grid == null)
            {
                return p.x >= g.MinX && p.x <= g.MaxX && p.y >= g.MinY && p.y <= g.MaxY;
            }

            int c = (int)Math.Floor(p.x / 16f), r = (int)Math.Floor(p.y / 12f);
            return c >= 0 && c < g.Cols && r >= 0 && r < g.Rows && g.Grid[r][c] == '1';
        }

        public static Vector2 Clamp(DragonGeo g, Vector2 w)
        {
            var p = Px(g, w);

            if (g.Room != null && g.Room.Multi)
            {
                if (g.Room.Inside(p.x, p.y))
                {
                    return w;
                }

                g.Room.Nearest(p.x, p.y, out float mx, out float my);
                return World(g, mx, my);
            }

            return World(g, Math.Max(g.MinX, Math.Min(g.MaxX, p.x)), Math.Max(g.MinY, Math.Min(g.MaxY, p.y)));
        }

        // like NabelArena.Move: keep the step on a walkable cell, else slide along one axis
        public static Vector2 Move(DragonGeo g, Vector2 from, Vector2 to)
        {
            if (g.Grid == null)
            {
                return Clamp(g, to);
            }

            if (Walkable(g, to))
            {
                return to;
            }

            var xOnly = new Vector2(to.x, from.y);

            if (Walkable(g, xOnly))
            {
                return xOnly;
            }

            var yOnly = new Vector2(from.x, to.y);

            if (Walkable(g, yOnly))
            {
                return yOnly;
            }

            return Walkable(g, from) ? from : World(g, g.StartX, g.StartY);
        }

        public static int Ms(int ticks) => (int)((long)ticks * 1000 / 60);

        public static int Ticks(int ms) => ms * 60 / 1000;
    }

    public partial class RaidSimulation
    {
        public const int DragonActNone = 0,
            DragonActIncoming = 1,
            DragonActStay = 2,
            DragonActAttack0 = 3,
            DragonActAttack1 = 4,
            DragonActTurn = 5,
            DragonActNeutralize = 6,
            DragonActLast = 7;
        public const int DragonActDive = 8, DragonActEmerge = 9; // round 19: Skasa attack 6 DiveAttack (dive / emerge), RaidSimulation.SkasaDive.cs
        public const int DragonActGimmick = 10; // round 20: Hismar KnockOut / Spirazzi NearAttBreath (RaidSimulation.DragonGimmicks.cs), stage in DragonSub
                                                // ---- state (scalars + three BossState stashes; checkpointed, the stashes deep-copied in Clone) ----
                                                //  The Dragon* action fields belong to the dragon of the room the party is in (one dragon fight at a time); the per-dragon state that
                                                //  survives leaving the room is the stash (HP / gauge), the masks and DragonBreaksPacked.
        public int BakalDragon, DragonDeadMask, DragonEnteredMask, DragonStashedMask, DragonBreaksPacked, DragonSub, DragonSubTick, DragonSubCount;
        public int DragonAction,
            DragonActionTick,
            DragonFacing = -1,
            DragonReady0,
            DragonReady1,
            DragonNextThink,
            DragonTurnReady,
            DragonGaugeLockUntil,
            DragonBreaks,
            DragonVulnUntil;
        public int DragonBodyHits, DragonEntryTick = -1, DragonDeathTick = -1, DragonThinks, DragonTurns, DragonAttack0s, DragonAttack1s;
        public BossState HismarStash = new BossState(), SpirazziStash = new BossState();

        public bool SkasaDead
        {
            get => (DragonDeadMask & 1) != 0; set => DragonDeadMask = value ? DragonDeadMask | 1 : DragonDeadMask & ~1;
        }

        public bool SkasaEnteredOnce
        {
            get => (DragonEnteredMask & 1) != 0; set => DragonEnteredMask = value ? DragonEnteredMask | 1 : DragonEnteredMask & ~1;
        }

        public bool SkasaStashed
        {
            get => (DragonStashedMask & 1) != 0; set => DragonStashedMask = value ? DragonStashedMask | 1 : DragonStashedMask & ~1;
        }

        public bool DragonIsDead(int d) => (DragonDeadMask & (1 << d)) != 0;

        public int DragonsAlive
        {
            get
            {
                int n = 0;

                for (int d = 0; d < DragonRules.Count; d++)
                {
                    if (!DragonIsDead(d))
                    {
                        n++;
                    }
                }

                return n;
            }
        }
        public bool CurrentDragonDead => DragonIsDead(BakalDragon);

        public DragonGeo CurrentDragonGeo => BakalDragon == DragonRules.Skasa && SkasaBossMap != 1
            ? SkasaMazeRules.MapGeo(SkasaBossMap) // 2026-12-09 restore round 7: 2PhaseMain MoveMap (100007439 / 100007441, RaidSimulation.SkasaMaze.cs)
            : HismarPhaseMap
            ? HismarP2Rules.Geo458 // 2026-12-09 restore round 6: PhaseShift frame 15 [PHASE SHIFT MAP] 1 (RaidSimulation.HismarPhase2.cs)
            : BakalDragon == DragonRules.Hismar && HismarBossMap == 1
            ? HismarRcRules.Geo457
            : DragonRules.Geo[Math.Max(
                0,
                Math.Min(DragonRules.Count - 1, BakalDragon))]; // round 22: the boss's map (100007457 after RoarCenterFly)
        public int CurrentDragonBossRoom => DragonRules.BossRoom[Math.Max(0, Math.Min(DragonRules.Count - 1, BakalDragon))];

        public BossState DragonStash(int d) => d == DragonRules.Hismar
            ? HismarStash
            : d == DragonRules.Spirazzi ? SpirazziStash : SkasaStash;

        void SetDragonStash(int d, BossState b)
        {
            if (d == DragonRules.Hismar)
            {
                HismarStash = b;
            }
            else if (d == DragonRules.Spirazzi)
            {
                SpirazziStash = b;
            }
            else
            {
                SkasaStash = b;
            }
        }
        public bool DragonCinematic => InDragonBossRoom && DragonAction == DragonActIncoming;
        public float DragonActionSeconds => (TickIndex - DragonActionTick) * FixedStep;
        public bool DragonVulnerable => InDragonBossRoom && TickIndex < DragonVulnUntil;

        public long DragonMaxHpFor(long bakalMaxHp) => RaidHp.FromTable((float)((float)bakalMaxHp / RaidBalance.BakalSoloHpFactor(Players.Count) * RaidBalance.DragonHpPerBakalHp)); // 2026-12-11 integer HP (same float math as before, then RaidHp rounding) // 2026-12-01: the solo Bakal x .7 is Bakal's only // all three; 2026-11-21 user playtime (RaidBalance.DragonPlaytimeFactor), was .mob 42893 / 149454
        public long SkasaMaxHpFor(long bakalMaxHp) => DragonMaxHpFor(bakalMaxHp);

        public Vector2 CurrentBossHurtCentre
        {
            get
            {
                if (!InDragonBossRoom)
                {
                    return Boss.Position;
                }

                var g = CurrentDragonGeo;
                return Boss.Position + new Vector2(
                    DragonFacing * (g.HurtX + g.HurtW * .5f) / DragonRules.PxX,
                    -(g.HurtY + g.HurtD * .5f) / DragonRules.PxY);
            }
        }

        public Vector2 DragonHurtHalfSize
        {
            get
            {
                var g = CurrentDragonGeo;
                return new Vector2(g.HurtW * .5f / DragonRules.PxX, g.HurtD * .5f / DragonRules.PxY);
            }
        }

        public static bool DragonObjectKind(NabelObjectiveKind k) => SkasaObjectKind(k)
            || HismarObjectKind(k)
            || SpirazziObjectKind(k)
            || DragonGimmick21Kind(k)
            || BakalVarietyKind(k) // round 21; 2026-11-22 BAKAL-VARIETY
            || SkasaRestoreKind(k) // 2026-12-09 restore round 1 (RaidSimulation.SkasaRestore.cs)
            || HismarRestoreKind(k) // 2026-12-09 restore round 2 (RaidSimulation.HismarRestore.cs)
            || SpirazziRestoreKind(k) // 2026-12-09 restore round 3 (RaidSimulation.SpirazziRestore.cs)
            || SpirazziPhase2Kind(k) // 2026-12-09 restore round 4 (RaidSimulation.SpirazziPhase2.cs)
            || SkasaPhase2Kind(k) // 2026-12-09 restore round 5 (RaidSimulation.SkasaPhase2.cs)
            || HismarPhase2Kind(k) // 2026-12-09 restore round 6 (RaidSimulation.HismarPhase2.cs)
            || SkasaMazeKind(k) // 2026-12-09 restore round 7 (RaidSimulation.SkasaMaze.cs)
            || SpzMainKind(k); // 2026-12-09 restore round 8 (RaidSimulation.SpirazziMain.cs)

        void ResetDragons()
        {
            BakalDragon = DragonRules.Skasa;
            DragonDeadMask = DragonEnteredMask = DragonStashedMask = DragonBreaksPacked = DragonSub = DragonSubTick = DragonSubCount = 0;
            SkasaStash = new BossState();
            HismarStash = new BossState();
            SpirazziStash = new BossState();
            DragonAction = DragonActNone;
            DragonActionTick = DragonReady0 = DragonReady1 = DragonNextThink = DragonTurnReady = DragonGaugeLockUntil = DragonBreaks = DragonVulnUntil = 0;
            DragonFacing = -1;
            DragonBodyHits = DragonThinks = DragonTurns = DragonAttack0s = DragonAttack1s = 0;
            DragonEntryTick = DragonDeathTick = -1;
            SkasaBoomsMade = SkasaCrackMade = SkasaNormals = SkasaTails = 0;
            SkasaLungeFromX = 0;
            DragonLungeFromX = 0;
            ResetSkasaDive(); // round 19
            ResetDragonGimmicks(); // round 20
            ResetHismarRoarCenter(); // round 22 (RaidSimulation.HismarRoarCenter.cs)
            ResetBakalVariety(); // 2026-11-22 BAKAL-VARIETY round 1
        }

        // ---- the dragon dungeons: start room(s) -> boss room ----
        void EnterDragonDungeon(int d)
        {
            DragonFromLoc = BakalLocation == BakalRouteRules.LocDragon
                ? DragonFromLoc
                : BakalLocation; // where the walk-out leads back to (round 8)
            LeaveCurrentBoss();
            BakalDragon = d;
            BakalLocation = BakalRouteRules.LocDragon;
            BakalPrelude = false;
            BakalGateOpen = false;
            RoomsEnabled = false;
            ResetRooms();
            BakalDungeonMoveTick = -1;
            NabelObjectives.RemoveAll(o => o.Kind == NabelObjectiveKind.CorridorMob);
            StartBakalTimer();

            foreach (var p in Players)
            {
                if (p.Hp > 0)
                {
                    p.Hp = p.MaxHp;
                    p.Mp = p.MaxMp;
                } // as the Bakal entry does
            }

            BeginDragonRoom(0, new Vector2(1, 0));
            Emit("DragonDungeonEnter", Vector2.zero, d * 2 + (CurrentDragonDead ? 1 : 0), -1);
        }
        static readonly string[] DragonStartRoomText = { "냉룡 스카사의 던전 · 아래쪽 길로 이동", "광룡 히스마의 던전 · 아래쪽 길로 이동", "사룡 스피라찌의 던전 · 아래쪽 길로 이동" };

        void BeginDragonRoom(int room, Vector2 came)
        {
            Zones.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            CancelBossAction();
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = 1e6f;
            BakalSubRoom = room;
            BakalDoorCountdownStartTick = -1;
            BakalArrivedTick = TickIndex;
            ReleaseDragonGrab(); // round 21
            SkasaMazeEnterRoom(); // 2026-12-09 restore round 7: the party enters (1,1) with the boss (RaidSimulation.SkasaMaze.cs)
            SpzMainEnterRoom(); // 2026-12-09 restore round 8: Spirazzi proc T0 / T2 / T4 (RaidSimulation.SpirazziMain.cs)
            int d = BakalDragon;
            var g = CurrentDragonGeo;

            if (room < CurrentDragonBossRoom)
            {
                NabelCorridor = true;
                NabelCorridorStartTick = TickIndex;
                NabelCorridorClearTick = TickIndex; // empty start rooms: the door is open at once
                Boss.Position = new Vector2(40, 0);
                ArriveParty(came);
                Boss.PatternName = d == DragonRules.Skasa && room == 1 ? "냉룡 스카사의 던전 · 오른쪽 길로 이동" : DragonStartRoomText[d];
                Emit("DragonRoom", Vector2.zero, d * 8 + room, -1);
                return;
            }

            NabelCorridor = false;
            NabelCorridorClearTick = -1;
            HismarRcEnterRoom(); // round 22: the party enters cell (0,1)
            BakalStash = Boss.Clone();
            BakalStashed = true;
            bool dead = CurrentDragonDead, fresh = (DragonStashedMask & (1 << d)) == 0;

            if (fresh)
            {
                var b = new BossState { Hp = DragonMaxHpFor(BakalStash.MaxHp), Phase = 1, PatternName = DragonRules.Names[d] };
                b.MaxHp = b.Hp;
                Boss = b;
            }
            else
            {
                Boss = DragonStash(d).Clone();
            }

            Boss.Position = dead ? new Vector2(40, 0) : fresh ? DragonRules.World(g, g.SpawnX, g.SpawnY) : Boss.Position;

            if (fresh && !dead && (DragonEnteredMask & (1 << d)) == 0)
            {
                Boss.Position = DragonIncomingPoint(d, 0);
            }

            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = Boss.TransitionTime = 0;
            HismarP2OnEnter(); // 2026-12-09 restore round 6: a phase-2 Hismar keeps the 458 floor / 2p body (RaidSimulation.HismarPhase2.cs)
            DragonBreaks = (DragonBreaksPacked >> (d * 4)) & 15;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.Position = DragonRules.World(g, g.StartX - 28f * i, g.StartY);
                p.RoomId = BossRoom;
                p.Facing = 1;
                p.JumpHeight = p.JumpVelocity = 0;
                p.RoomChangedTick = TickIndex;
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }

            DragonEntryTick = TickIndex;
            DragonFacing = g.SpawnFacing;
            DragonBodyHits = 0;
            DragonSub = 0;
            DragonSubCount = 0;

            if (dead)
            {
                DragonAction = DragonActNone;
                Boss.PatternName = DragonRules.Names[d] + " 처치 · 상황판에서 목적지 선택";
            }
            else if ((DragonEnteredMask & (1 << d)) == 0)
            {
                DragonEnteredMask |= 1 << d;
                SetDragonAction(DragonActIncoming);
                DragonInitCooltimes(d);
                Boss.PatternName = DragonRules.Names[d];
            }
            else
            {
                SetDragonAction(DragonActStay);
                Boss.PatternName = DragonRules.Names[d];
            }

            Emit("DragonRoom", Boss.Position, d * 8 + room, -1);
        }

        // [init cooltime] of the two built attacks (Skasa 3000 / 3000; Hismar attack 3 = 0, attack 5 = 10000; Spirazzi attack 1 = 2500, 5 = 3500)
        void DragonInitCooltimes(int d)
        {
            int a = d == DragonRules.Skasa
                ? SkasaRules.InitCoolMs
                : d == DragonRules.Hismar ? HismarRules.InitCool0Ms : SpirazziRules.InitCool0Ms;
            int b = d == DragonRules.Skasa
                ? SkasaRules.InitCoolMs
                : d == DragonRules.Hismar ? HismarRules.InitCool1Ms : SpirazziRules.InitCool1Ms;
            DragonReady0 = TickIndex + DragonRules.Ticks(a);
            DragonReady1 = TickIndex + DragonRules.Ticks(b);
            DragonTurnReady = TickIndex;
            DragonGimmickInitCooltimes(d); // round 20
        }

        void SetDragonAction(int a)
        {
            if (a != DragonActEmerge)
            {
                SkasaMarkTarget = -1; // round 19: the dive mark lives only in the emerge action
            }

            DragonAction = a;
            DragonActionTick = TickIndex;
            DragonBodyHits = 0;
            DragonSub = 0;
            DragonSubTick = TickIndex;
            SkasaBoomsMade = 0;
            SkasaCrackMade = 0;

            if (a == DragonActAttack0 || a == DragonActAttack1)
            {
                SkasaLungeFromX = Boss.Position.x;
                DragonLungeFromX = Boss.Position.x;
            }
        }
        // the start rooms' forward door: "down" for every dragon; Skasa's 439 -> "right" (round 1)
        public Vector2 DragonDoorDirection => DragonForwardDoor == 1 ? new Vector2(1, 0) : new Vector2(0, -1);

        // round 8 walk-out (user 2026-11-20 "걸어서도 나갈 수 있게"): once the dragon is dead the rooms' doors also lead back; door codes 1 right
        //  2 up 3 left 4 down. Skasa: 440 left -> 439, 439 up -> 445, 445 up -> out; Hismar: 456 left -> 459, 459 up -> out; Spirazzi: 451 left
        //  -> 446, 446 up -> out (PROJECT RULE above).
        public static Vector2 DragonDoorVector(int code) => code == 1
            ? new Vector2(1, 0)
            : code == 2 ? new Vector2(0, 1) : code == 3 ? new Vector2(-1, 0) : code == 4 ? new Vector2(0, -1) : Vector2.zero;
        public bool DragonBackDoorOpen => InDragon && CurrentDragonDead && DragonAction == DragonActNone;

        public int DragonForwardDoor => BakalSubRoom >= CurrentDragonBossRoom
            ? 0
            : BakalDragon == DragonRules.Skasa && BakalSubRoom == 1 ? 1 : 4;
        public int DragonBackDoor => !DragonBackDoorOpen ? 0 : BakalSubRoom == CurrentDragonBossRoom ? 3 : 2;

        public bool InDragonDoorCode(PlayerState p, int code)
        {
            if (code == 0)
            {
                return false;
            }

            if (InDragonBossRoom)
            {
                return code == 3 && DragonRules.Px(CurrentDragonGeo, p.Position).x <= CurrentDragonGeo.MinX + 40f;
            }

            return code == 1
                ? p.Position.x >= NabelCorridorExitX
                : code == 3 ? p.Position.x <= -NabelCorridorExitX : code == 2 ? p.Position.y >= 2.6f : p.Position.y <= -2.6f;
        }

        public bool InDragonDoor(PlayerState p) => InDragonDoorCode(p, DragonForwardDoor);

        int DragonInsideCode(int code)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && !p.Disconnected && InDragonDoorCode(p, code))
                {
                    n++;
                }
            }

            return n;
        }
        public int DragonDoorInside => DragonInsideCode(DragonForwardDoor);

        void UpdateDragonDoor()
        {
            if (!InDragon || BakalTravelBusy)
            {
                return;
            }

            int fwd = DragonForwardDoor, back = DragonBackDoor;
            int fi = DragonInsideCode(fwd), bi = DragonInsideCode(back);
            int code = bi > fi ? back : fwd;

            if (code == 0)
            {
                return;
            }

            int inside = Math.Max(fi, bi), needed = BakalDoorNeeded;
            bool go = needed > 0 && inside >= needed;

            if (!go && inside >= Math.Min(BakalDoorQuorum, needed) && needed > BakalDoorQuorum - 1)
            {
                if (BakalDoorCountdownStartTick < 0)
                {
                    BakalDoorCountdownStartTick = TickIndex;
                    Emit("BakalDoorCountdown", Vector2.zero, inside, -1);
                }
                else if (TickIndex >= BakalDoorCountdownStartTick + BakalDoorCountdownTicks)
                {
                    go = true;
                }
            }
            else if (!go && BakalDoorCountdownStartTick >= 0)
            {
                BakalDoorCountdownStartTick = -1;
                Emit("BakalDoorCountdownCancel", Vector2.zero, inside, -1);
            }

            if (!go)
            {
                return;
            }

            DragonMoveDoor = code;
            BakalRoomMoveTick = TickIndex;
            BakalDoorCountdownStartTick = -1;
            Zones.Clear();
            FreezePartyForMove();
            Emit("BakalRoomMove", Vector2.zero, code == fwd ? BakalSubRoom + 1 : BakalSubRoom - 1, -1);
        }

        bool StepDragonRoomMove()
        {
            if (BakalRoomMoveTick < 0 || !InDragon)
            {
                return false;
            }

            if (TickIndex < BakalRoomMoveTick + BakalFadeTicks)
            {
                return true;
            }

            BakalRoomMoveTick = -1;
            int code = DragonMoveDoor;
            DragonMoveDoor = 0;
            var came = DragonDoorVector(code);

            if (code == DragonForwardDoor && BakalSubRoom < CurrentDragonBossRoom)
            {
                BeginDragonRoom(BakalSubRoom + 1, came);
                return true;
            }

            if (BakalSubRoom == CurrentDragonBossRoom)
            {
                LeaveCurrentBoss();
                BeginDragonRoom(BakalSubRoom - 1, came);
                Emit("DragonWalkBack", Vector2.zero, BakalSubRoom, -1);
                return true;
            }

            if (BakalSubRoom > 0)
            {
                BeginDragonRoom(BakalSubRoom - 1, came);
                Emit("DragonWalkBack", Vector2.zero, BakalSubRoom, -1);
                return true;
            }

            // the start room's outer door. Round 19 PROJECT RULE (user 2026-11-21 "from the dragons walk on to Bakal"): it leads on to Bakal along
            //  the original board graph (dragon cell -> its hatchery 25 / 47 / 7 -> areas / fields -> basilisk hatchery 23 -> Bakal 24; the cells
            //  between are skipped, RaidSimulation.BakalRoute.cs "walking routes"). Round 8 led it back to the cell the party came from
            //  (DragonFromLoc, kept for the log only).
            Emit("DragonWalkOut", Vector2.zero, BakalRouteRules.LocBakal, -1);
            BakalMoveDest = BakalRouteRules.DestBakal;
            BakalDungeonMoveTick = TickIndex - BakalDungeonMoveTicks;
            StepBakalTravelMove();
            return true;
        }
        // the incoming holds the room (no timers / input) like the Bakal intro
        // the incoming's own moves (x / y map px; the z offsets of the INTERPOLATION MOVE TARGETs are not simulated):
        //  Hismar incomming.act: TELEPORT MAP 960 60 (frame 0), frame 3 (2480..2560 ms) +42, frame 4 (2560..2660) +25, frame 8 (3140) TELEPORT +40 +20,
        //  frame 9 (3240..3340) -50 +55, frame 10 (3340..3440) +75, frames 11..12 (3440..3640) +20 +90 -> (1037, 300).
        //  Spirazzi raid/incomming.act: (1355, 0) until frame 35 (4080 ms), then TELEPORT (1355, 230). Skasa: POSITION 1300 300 throughout.
        static readonly int[] HismarIncomingKeys =
        {
            0,
            960,
            60,
            2480,
            960,
            60,
            2560,
            1002,
            60,
            2660,
            1027,
            60,
            3140,
            1027,
            60,
            3141,
            1067,
            80,
            3240,
            1067,
            80,
            3340,
            1017,
            135,
            3440,
            1017,
            210,
            3640,
            1037,
            300
        };

        public Vector2 DragonIncomingPoint(int d, int ms)
        {
            var g = DragonRules.Geo[d];

            if (d == DragonRules.Spirazzi)
            {
                return DragonRules.World(g, g.SpawnX, ms < SpirazziRules.IncomingTeleportMs ? 0f : g.SpawnY);
            }

            if (d != DragonRules.Hismar)
            {
                return DragonRules.World(g, g.SpawnX, g.SpawnY);
            }

            var k = HismarIncomingKeys;
            int i = 0;

            while (i + 3 < k.Length && ms >= k[i + 3])
            {
                i += 3;
            }

            if (i + 3 >= k.Length)
            {
                return DragonRules.World(g, k[i + 1], k[i + 2]);
            }

            float f = Math.Max(0f, Math.Min(1f, (ms - k[i]) / (float)Math.Max(1, k[i + 3] - k[i])));
            return DragonRules.World(g, k[i + 1] + (k[i + 4] - k[i + 1]) * f, k[i + 2] + (k[i + 5] - k[i + 2]) * f);
        }

        bool StepDragonIncoming()
        {
            if (!DragonCinematic)
            {
                return false;
            }

            if (BakalDragon != DragonRules.Skasa)
            {
                Boss.Position = DragonIncomingPoint(BakalDragon, DragonRules.Ms(TickIndex - DragonActionTick));
            }

            DragonPhaseGate(DragonRules.Ms(TickIndex - DragonActionTick)); // 2026-12-09 restore round 4: incomming.act frame 35 HP LIMIT ON / phase 2 (RaidSimulation.DragonPhase.cs)

            if (DragonRules.Ms(TickIndex - DragonActionTick) >= DragonRules.IncomingMs[BakalDragon])
            {
                if (BakalDragon == DragonRules.Hismar || BakalDragon == DragonRules.Spirazzi)
                {
                    DragonFacing = -1; // SET DIRECTION LEFT at the hand-over
                }

                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
                Emit("DragonIncomingEnd", Boss.Position, BakalDragon, -1);

                if (BakalDragon == DragonRules.Skasa)
                {
                    SkasaMainOnIncomingEnd(); // round 5: proc T13 -> B9 (RaidSimulation.SkasaPhase2.cs)
                }
                return false;
            }

            if (BakalDragon == DragonRules.Hismar)
            {
                UpdateHismarBerserk(); // UpdateDragon does not run during the cinematic: the incoming feed (+400 / 100 ms) lives here
            }

            return true;
        }

        // ---- AI / actions (every tick in the boss room) ----
        public float DragonLungeFromX;

        PlayerState DragonTarget()
        {
            PlayerState best = null;
            float d = float.MaxValue;
            var g = CurrentDragonGeo;
            var s = DragonRules.Px(g, Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                var q = DragonRules.Px(g, p.Position);
                float dd = (q.x - s.x) * (q.x - s.x) + (q.y - s.y) * (q.y - s.y);

                if (dd < d)
                {
                    d = dd;
                    best = p;
                }
            }

            return best;
        }

        // [is target in attack area] front back up down (map px, front by facing)
        bool DragonInArea(PlayerState p, float front, float back, float up, float down)
        {
            if (p == null)
            {
                return false;
            }

            var g = CurrentDragonGeo;
            var s = DragonRules.Px(g, Boss.Position);
            var q = DragonRules.Px(g, p.Position);
            float dx = (q.x - s.x) * DragonFacing, dy = q.y - s.y;
            return dx <= front && dx >= -back && dy >= -up && dy <= down;
        }

        bool DragonInFront(PlayerState p)
        {
            var g = CurrentDragonGeo;
            return (DragonRules.Px(g, p.Position).x - DragonRules.Px(g, Boss.Position).x) * DragonFacing >= 0;
        }

        bool DragonAnyInSight()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed)
                {
                    continue;
                }

                if (DragonInFront(p))
                {
                    return true;
                }
            }

            return false;
        }

        void UpdateDragon()
        {
            if (!InDragonBossRoom || Mode != EncounterMode.Fighting)
            {
                return;
            }

            UpdateSkasaObjects();
            UpdateHismarObjects();
            UpdateSpirazziObjects();
            UpdateDragonGimmicks21(); // round 21 objects
            UpdateBakalVarietyObjects(); // 2026-11-22 BAKAL-VARIETY round 1 (Skasa wingslashexp, Hismar RoarShoot)
            UpdateSkasaRestoreObjects(); // 2026-12-09 restore round 1 (Skasa Breath / Roar / IceBoom / BreathExp objects)
            UpdateHismarRestoreObjects(); // 2026-12-09 restore round 2 (Hismar WhipTail / WingAttack / Rush / FlyRush objects)
            UpdateSpirazziRestoreObjects(); // 2026-12-09 restore round 3 (Spirazzi poison clouds, ChaseDrop targets / drops / bombs, PoisonRain manager)
            UpdateHismarPhase2Objects(); // 2026-12-09 restore round 6 (Hismar RoarFront stones / blast generators / pits / AllAttackSecond, RaidSimulation.HismarPhase2.cs)
            UpdateSkasaPhase2Objects(); // 2026-12-09 restore round 5 (Skasa icefloor / icicle / icepillar / blizzard / snowfall / telephone, RaidSimulation.SkasaPhase2.cs)
            UpdateSpirazziPhase2Objects(); // 2026-12-09 restore round 4 (Spirazzi phase-2 TailPut targets, RaidSimulation.SpirazziPhase2.cs)
            UpdateHismarRoarCenter(); // round 22: proc fall-stone counter, gates, all-attack, kill stones (RaidSimulation.HismarRoarCenter.cs)
            UpdateHismarBerserk(); // 2026-12-03 Hismar berserk gauge (RaidSimulation.HismarBerserk.cs)
            UpdateDragonPhase(); // 2026-12-09 restore round 4: HP LIMIT / proc T11 / T12 / the groggy branch (RaidSimulation.DragonPhase.cs)
            UpdateSkasaMaze(); // 2026-12-09 restore round 7: 2PhaseMain proc trigger 1 (cast), gates, hit check, maze objects (RaidSimulation.SkasaMaze.cs)
            UpdateSpzMain(); // 2026-12-09 restore round 8: Spirazzi proc T2..T10, gates, energy balls, zombies, poison (RaidSimulation.SpirazziMain.cs)
            UpdateSkasaMain(); // 2026-12-09 restore round 5: Skasa proc.act T7 / T8 / T9 / T10 / T11 / T14 (RaidSimulation.SkasaPhase2.cs)
            UpdateDragonStep();
            UpdateDragonGrab(); // round 21: the grab follows the boss after its step (KnockOut carry / throw, FlyCatch hold)
        }

        void UpdateDragonStep()
        {
            if (CurrentDragonDead || DragonAction == DragonActNone)
            {
                return;
            }

            if (Boss.Hp <= 0f && DragonAction != DragonActLast)
            {
                BeginDragonDeath();
                return;
            }

            int ms = DragonRules.Ms(TickIndex - DragonActionTick), d = BakalDragon;

            switch (DragonAction)
            {
                case DragonActLast:
                    if (ms >= DragonLastMs(d)) // 2026-12-09 restore round 4: phase 2 = Last_2Phase.act (RaidSimulation.DragonPhase.cs)
                    {
                        DragonDeadMask |= 1 << d;
                        DragonDeathTick = TickIndex;
                        DragonAction = DragonActNone;
                        Boss.Position = new Vector2(40, 0);
                        Emit(
                            "DragonDie",
                            DragonRules.World(CurrentDragonGeo, CurrentDragonGeo.SpawnX, CurrentDragonGeo.SpawnY),
                            d,
                            -1); // Bakal_*Die / Bakal_*DieMsg
                        GrantBakalDragonBuffs();
                        Boss.PatternName = DragonRules.Names[d] + " 처치 · 상황판에서 목적지 선택";
                    }
                    return;
                case DragonActNeutralize:
                    if (ms >= DragonRules.NeutralizeMs[d])
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;

                        if (d == DragonRules.Hismar)
                        {
                            HismarBerserkResetAll();
                        }
                    }
                    return; // 2026-12-03 groggy.act: o:groggyStartTime + o:groggyTime <= dungeonTime() -> RESET COUNT 100
                case DragonActTurn:
                    StepDragonTurn(d, ms);
                    return;
                case DragonActAttack0:
                    if (d == DragonRules.Skasa)
                    {
                        StepSkasaNormal(ms);
                    }
                    else if (d == DragonRules.Hismar)
                    {
                        StepHismarSwing(ms);
                    }
                    else
                    {
                        StepSpirazziAtt0(ms);
                    }

                    return;
                case DragonActAttack1:
                    if (d == DragonRules.Skasa)
                    {
                        StepSkasaTail(ms);
                    }
                    else if (d == DragonRules.Hismar)
                    {
                        StepHismarChomp(ms);
                    }
                    else
                    {
                        StepSpirazziAtt2(ms);
                    }

                    return;
                case DragonActDive:
                    StepSkasaDive(ms);
                    return;
                case DragonActGimmick:
                    if (d == DragonRules.Hismar)
                    {
                        StepHismarKnockOut();
                    }
                    else if (d == DragonRules.Spirazzi)
                    {
                        StepSpirazziBreath(ms);
                    }

                    return; // round 20 (RaidSimulation.DragonGimmicks.cs)
                case DragonActEmerge:
                    StepSkasaEmerge(ms);
                    return;
                case DragonActWideExp:
                    StepHismarWideExp();
                    return;   // round 21 (RaidSimulation.DragonGimmicks21.cs)
                case DragonActFlyCatch:
                    StepHismarFlyCatch();
                    return;
                case DragonActLRBreath:
                    StepSpirazziLR();
                    return;
                case DragonActBottomBreath:
                    StepSpirazziBB();
                    return;
                case DragonActFBreath:
                    StepSpirazziFB();
                    return;      // round 22 (RaidSimulation.DragonGimmicks22.cs)
                case DragonActSwampSock:
                    StepSpirazziSS();
                    return;
                case DragonActRoarCenter:
                    StepHismarRoarCenter();
                    return; // round 22 (RaidSimulation.HismarRoarCenter.cs)
                case DragonActRoar:
                    StepHismarRoar();
                    return; // round 23 Roar (RaidSimulation.HismarRound23.cs)
                case DragonActSkasaWing:
                    StepSkasaWing();
                    return; // 2026-11-22 BAKAL-VARIETY round 1 (RaidSimulation.BakalVariety.cs)
                case DragonActSkasaMove:
                    StepSkasaMove();
                    return;
                case DragonActSkasaBreath:
                    StepSkasaBreath();
                    return; // 2026-12-09 restore round 1 (RaidSimulation.SkasaRestore.cs)
                case DragonActSkasaRoar:
                    StepSkasaRoar();
                    return;
                case DragonActSkasaIceBoom:
                    StepSkasaIceBoom();
                    return;
                case DragonActSkasaBreathExp:
                    StepSkasaBreathExp();
                    return;
                case DragonActHismarSlash:
                    StepHismarSlash();
                    return; // 2026-12-09 restore round 2 (RaidSimulation.HismarRestore.cs)
                case DragonActHismarJump:
                    StepHismarJump();
                    return;
                case DragonActHismarWhip:
                    StepHismarWhip();
                    return;
                case DragonActHismarWing:
                    StepHismarWing();
                    return;
                case DragonActHismarRush:
                    StepHismarRush();
                    return;
                case DragonActHismarFlyRush:
                    StepHismarFlyRush();
                    return;
                case DragonActSpzPoisonBreath:
                    StepSpzPoisonBreath();
                    return; // 2026-12-09 restore round 3 (RaidSimulation.SpirazziRestore.cs)
                case DragonActSpzChaseDrop:
                    StepSpzChaseDrop();
                    return;
                case DragonActSpzPoisonRain:
                    StepSpzPoisonRain();
                    return;
                case DragonActSpzJumpDown:
                    StepSpzJumpDown();
                    return;
                case DragonActSpzAtt1:
                    StepSpzAtt1(ms);
                    return;
                case DragonActSpzBite:
                    StepSpzBite();
                    return;
                case DragonActSpzPressure:
                    StepSpzPressure(ms);
                    return;
                case DragonActHismarRoarShoot:
                    StepHismarRoarShoot();
                    return;
                case DragonActHismarRoarFront:
                    StepHismarRoarFront();
                    return; // 2026-12-09 restore round 6 (RaidSimulation.HismarPhase2.cs)
                case DragonActHismarGroggy:
                    StepHismarGroggy();
                    return;
                case DragonActPhaseShift:
                    StepDragonPhaseShift(ms);
                    return; // 2026-12-09 restore round 4 (RaidSimulation.DragonPhase.cs)
            }

            if (StepSpzMain())
            {
                return; // 2026-12-09 restore round 8 Spirazzi PoisonFume / PoisonSock / Glider / SpawnZombie / ZombieFrenzy (RaidSimulation.SpirazziMain.cs)
            }

            if (StepSkasaMaze())
            {
                return; // 2026-12-09 restore round 7 Skasa 2PhaseMain (RaidSimulation.SkasaMaze.cs)
            }

            if (StepSkasaPhase2())
            {
                return; // 2026-12-09 restore round 5 Skasa 1PhaseMain / WeatherChange / Groggy (RaidSimulation.SkasaPhase2.cs)
            }

            if (StepSpirazziPhase2(ms))
            {
                return; // 2026-12-09 restore round 4 Spirazzi 0_Left / 1_Right / 2_Double / 4_Pressure / TailPut (RaidSimulation.SpirazziPhase2.cs)
            }

            // stay: the turn rule, then the AI think every [think term]
            if (d == DragonRules.Skasa)
            {
                ThinkSkasa();
            }
            else if (d == DragonRules.Hismar)
            {
                ThinkHismar();
            }
            else
            {
                ThinkSpirazzi();
            }
        }

        void StepDragonTurn(int d, int ms)
        {
            if (d == DragonRules.Skasa)
            {
                if (ms >= SkasaRules.TurnMs)
                {
                    DragonFacing = -DragonFacing;
                    DragonTurnReady = DragonActionTick + DragonRules.Ticks(SkasaRules.TurnFlagMs + SkasaRules.TurnCoolMs);
                    SetDragonAction(DragonActStay);
                    DragonNextThink = TickIndex;
                }

                return;
            }

            int flip = d == DragonRules.Hismar ? HismarRules.TurnFlipMs : SpirazziRules.TurnFlipMs;

            if (ms >= flip)
            {
                DragonFacing = -DragonFacing;
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            } // SET DIRECTION REVERSE + SET STAND ACTION
        }

        void BeginDragonTurn()
        {
            SetDragonAction(DragonActTurn);
            DragonTurns++;
            Emit("DragonTurn", Boss.Position, DragonFacing, -1);
        }

        void StartDragonAttack(int which, int coolMs)
        {
            SetDragonAction(which == 0 ? DragonActAttack0 : DragonActAttack1);

            if (which == 0)
            {
                DragonReady0 = TickIndex + DragonRules.Ticks(coolMs);
                DragonAttack0s++;
            }
            else
            {
                DragonReady1 = TickIndex + DragonRules.Ticks(coolMs);
                DragonAttack1s++;
            }

            Emit(which == 0 ? "DragonAttack0" : "DragonAttack1", Boss.Position, BakalDragon * 2 + (DragonFacing > 0 ? 1 : 0), -1);
        }
        static RaidDamageBoxes.Box[] dragonBoxes;

        // a 3-D overlap of attack boxes (x forward by facing, map px from the owner's feet) with the player's current [DAMAGE BOX]es
        bool DragonBoxTouches(PlayerState p, Vector2 ownerPx, int facing, short[] boxes, int boxIndex)
        {
            if (dragonBoxes == null)
            {
                dragonBoxes = new RaidDamageBoxes.Box[8];
            }

            var q = DragonRules.Px(CurrentDragonGeo, p.Position);
            float pz = p.JumpHeight * DragonRules.HeightPx;
            int n = PlayerDamageBoxes(p, dragonBoxes);

            for (int b = boxIndex < 0 ? 0 : boxIndex; b < (boxIndex < 0 ? boxes.Length / 6 : boxIndex + 1); b++)
            {
                float bxw = boxes[b * 6 + 3],
                    ax = facing > 0
                    ? ownerPx.x + boxes[b * 6]
                    : ownerPx.x - boxes[b * 6] - bxw,
                    ay = ownerPx.y + boxes[b * 6 + 1],
                    az = boxes[b * 6 + 2],
                    ad = boxes[b * 6 + 4],
                    ah = boxes[b * 6 + 5];

                for (int k = 0; k < n; k++)
                {
                    var dd = dragonBoxes[k];
                    float bx = q.x + dd.X, by = q.y + dd.Y, bz = pz + dd.Z;

                    if (ax + bxw >= bx && bx + dd.W >= ax && ay + ad >= by && by + dd.D >= ay && az + ah >= bz && bz + dd.H >= az)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // body [ATTACK BOX]es of one segment: one hit per player per segment (4 bits each, segment 0..6)
        void DragonBodyBoxes(short[] boxes, int segment, float bonus, string tag)
        {
            var s = DragonRules.Px(CurrentDragonGeo, Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int bit = 1 << (segment * 4 + p.Id);

                if ((DragonBodyHits & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                if (!DragonBoxTouches(p, s, DragonFacing, boxes, -1))
                {
                    continue;
                }

                DragonBodyHits |= bit;
                DragonHit(p, bonus, tag, segment);
            }
        }

        // Round 24 (user decision Q-U 2026-11-21): ONE damage rule for every dragon / Bakal-dragon-gimmick .atk [damage bonus] (Skasa, Hismar,
        //  150 % -> 21 rule (NabelDamagePerBonus). Every converted .atk has [weapon damage apply] 1 and no [damage]; the [weapon damage apply] 0
        //  ones (Default.atk KnockOutMove, HismarRoarGround.atk, both bonus -100) give 0 either way and are not sim hits. Call sites keep the
        //  raw .atk bonus number. Was Bonus(bonus) (raw bonus x 21/150) until round 24.
        public static float DragonEngineBonus(float bonus) => Bonus(Math.Max(0f, 100f + bonus));

        void DragonHit(PlayerState p, float bonus, string tag, int src)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, DragonEngineBonus(bonus), tag);
            z.TargetId = p.Id;
            z.SourceAction = src;
            AddEnemy(z, 0, ref end);
            z.RoomId = BossRoom;
        }

        NabelObjective SpawnDragonObject(NabelObjectiveKind kind, Vector2 at, int dir)
        {
            var o = new NabelObjective
            {
                Id = EldirNextId++,
                Kind = kind,
                Position = at,
                Anchor = at,
                Destination = at,
                OwnerId = -1,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex,
                RoomId = BossRoom,
                Direction = dir
            };
            EldirObjects.Add(o);
            return o;
        }

        // an object point relative to the dragon's feet (x forward by facing, y down in map px), clamped to the map rectangle
        Vector2 DragonPoint(float px, float py)
        {
            var g = CurrentDragonGeo;
            return DragonRules.Clamp(g, Boss.Position + new Vector2(DragonFacing * px / DragonRules.PxX, -py / DragonRules.PxY));
        }

        // ---- neutralize / death ----
        // called from DamageBoss with the dealt amount. PROJECT RULE (user 2026-11-20 answer Q1): the dragons' neutralize uses the Nabel rule
        //  (gauge = [hp percent gauge] % of max HP in dealt damage, x [destroy gauge increase rate] per break). The original PC skills carry no
        //  neutralize values (only equipment .atk do, Research/bakal-skasa-impl-20261120/r8/neutralize-tags*.txt); the engine's reduction rule
        //  was not found (round 7).
        void DragonGauge(float amount)
        {
            if (DragonAction == DragonActNeutralize
                || DragonAction == DragonActLast
                || DragonAction == DragonActIncoming
                || TickIndex < DragonGaugeLockUntil
                || Boss.Hp <= 0)
            {
                return;
            }

            Boss.Stagger += 100f * amount * DragonRules.GaugeDepletionRate / (Math.Max(
                1f,
                Boss.MaxHp) * DragonRules.GaugePercent / 100f * (float)Math.Pow(
                DragonRules.GaugeIncrease,
                DragonBreaks));

            if (Boss.Stagger < 100f)
            {
                return;
            }

            if (DragonAction == DragonActRoarCenter || DragonAction == DragonActRoar || BakalVarietyUninterruptible || HismarRestoreUninterruptible || SpirazziRestoreUninterruptible
                || DragonPhaseUninterruptible) // 2026-12-09 restore round 4: ShiftTo2Phase / TailPut (RaidSimulation.DragonPhase.cs)
            {
                Boss.Stagger = 99.9f;
                return;
            } /* 2026-11-22: + the [UNINTERRUPTIBLE] acts of RaidSimulation.BakalVariety.cs (Skasa_Move attack, Pressure, Bite_Start) */ // round 22 PROJECT RULE: RoarCenter is [UNINTERRUPTIBLE]; the break waits until it ends (round 23: Roar's four acts too)
            Boss.Stagger = 0;
            DragonBreaks++;
            DragonBreaksPacked = (DragonBreaksPacked & ~(15 << (BakalDragon * 4))) | (Math.Min(15, DragonBreaks) << (BakalDragon * 4));
            DragonVulnUntil = TickIndex + DragonRules.Ticks(DragonRules.VulnMs);
            DragonGaugeLockUntil = TickIndex + DragonRules.Ticks(DragonRules.GaugeRecoveryMs);
            SetDragonAction(DragonActNeutralize);
            Boss.PatternName = "무력화 · 공격 기회";
            Emit("DragonNeutralize", Boss.Position, BakalDragon * 16 + DragonBreaks, -1);
            GrantBakalAccel(BakalAccelRules.KindNeutralize); // round 19 project rule: a dragon neutralize (groggy break) is a mechanic success
        }

        void BeginDragonDeath()
        {
            HismarBerserkClearAll(); // 2026-12-03 last.act [HISMAR BERSERK DRAGON APPENDAGE OFF]
            HismarRcOnDeath(); // round 22: the other arena map's players join the boss's map
            SpzMainOnDeath(); // 2026-12-09 restore round 8: the side-map players join the boss map (RaidSimulation.SpirazziMain.cs)
            SkasaMazeOnDeath(); // 2026-12-09 restore round 7: the maze / far map players join Skasa's map (RaidSimulation.SkasaMaze.cs)
            Zones.Clear();
            _hitTargets.Clear();
            EldirObjects.RemoveAll(o => DragonObjectKind(o.Kind));
            SetDragonAction(DragonActLast);
            Boss.Stagger = 0;
            Boss.PatternName = DragonRules.DieText[BakalDragon];
            Emit("DragonLast", Boss.Position, BakalDragon, -1);
        }
    }
}
