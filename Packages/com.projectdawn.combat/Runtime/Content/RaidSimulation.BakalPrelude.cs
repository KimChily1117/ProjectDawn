#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v72 (user): Bakal is its own dungeon. The party first clears a separate mob dungeon (two rooms joined by a door,
    // the raid's own dragon soldiers / drakes from contents/2022/bakalraid/monster/normal), then the party leader is asked
    // "입장하시겠습니까?" and, on confirm, the whole party moves dungeon-to-dungeon into Bakal, whose intro then plays.
    // Room count, mob HP and damage are Dawn tuning (no source data); mob AI reuses the Nabel corridor mobs.
    public partial class RaidSimulation
    {
        public const int MobDragonSoldier = 20, MobDrake = 21, MobDrakeSoldier = 22, MobDrakeRider = 23, MobDragonSoldierBoss = 30;
        // v98 (user: 바칼 잡몹방도 원작 조사 후 한 무리로). Source: 왕의 길 100003160_kingsroad maps 0 / 2 / 3 (the same maps as
        //  the backdrops), [monster] lists -- Research/bakal-source-20261110/kingsroad-dump.txt. Each room holds the dragon army
        //  as one group of eight: two each of drake_rider 109014492, drake_soldier 491, drake 490, dragon_soldier 525,
        //  listed here as (index-109014000, x, y). The maps also place the Skies Legion (soldier_01..04, Irine) and its
        //  barricade walls (109014800..808, 109015260, 109014485): allies, not built. The v72 rosters (5-6 mobs, an elite
        //  dragon soldier in the last room) and the v96 waves were Dawn inventions and are gone.
        public static readonly int[][] BakalPreludeMobs ={
   new[]{492,1466,188, 491,1164,183, 490,1151,256, 525,1458,349, 492,1582,293, 491,1342,281, 490,1249,361, 525,1315,180},  // 100007497
   new[]
   {
       492,
       1254,
       211,
       491,
       1062,
       221,
       490,
       960,
       263,
       525,
       1267,
       356,
       492,
       1391,
       300,
       491,
       1169,
       313,
       490,
       1109,
       339,
       525,
       1124,
       187
   },   // 100007498 (2026-11-20 decision 2: the original 4 maps)
   new[]{492,1336,203, 491,1128,222, 490,1026,264, 525,1333,357, 492,1457,301, 491,1235,314, 490,1175,340, 525,1190,188},  // 100007499
   new[]{492,1216,204, 491,1002,215, 490,900,257, 525,1207,350, 492,1331,294, 491,1109,307, 490,1049,333, 525,1064,181}};  // 100007500
        public static int BakalPreludeMobCount(int room) => BakalPreludeMobs[room].Length / 3 * RoomMobCopies; // v99
        public static int BakalMobKind(int source) => source == 490
            ? MobDrake
            : source == 491 ? MobDrakeSoldier : source == 492 ? MobDrakeRider : MobDragonSoldier;

        // The Dawn room is the 1280 px centre view of the 1792 px map (map x 256..1536, map y = screen y - 309;
        //  Tools/ComposeBakalRaidMap.runtime_view) and does not scroll: map px -> world.
        public static Vector2 BakalRoomToWorld(float px, float py) => new Vector2((px - 896f) / 56f, -(py - 256f) / 32f);
        public const float BakalRoomWalkRightPx = 1316f; // world x 7.5, the corridor mobs' right limit
                                                         // A formation that reaches past the view is moved left as a whole, just enough for its rightmost member to stand on the limit.
        public static float BakalFormationShiftPx(int room)
        {
            float max = 0;
            var m = BakalPreludeMobs[room];

            for (int i = 0; i + 2 < m.Length; i += 3)
            {
                max = Math.Max(max, m[i + 1]);
            }

            return Math.Max(0, max - BakalRoomWalkRightPx);
        }
        // Room backdrops: the raid's own 왕의 길 (100003160_kingsroad) maps 0, 2, 3 (Tools/ComposeBakalRaidMap.py).
        public static readonly int[] BakalPreludeMaps =
        {
            100007497,
            100007498,
            100007499,
            100007500
        }; // 2026-11-20: the road's four maps (22 / 21 / 20 / 19)
           // DNF room move (user): everyone alive must stand in the door to move; with 3+ inside a 5 s countdown starts and
           // moves the whole party when it ends. Leaving the door (fewer than 3) cancels the countdown.
        public const int BakalDoorCountdownTicks = 300, BakalDoorQuorum = 3;
        public int BakalDoorCountdownStartTick = -1;

        public static bool InBakalDoor(PlayerState p) => p.Position.x >= NabelCorridorExitX;
        public int BakalDoorInside => Players.Count(p => p.Hp > 0 && !p.Departed && !p.Disconnected && InBakalDoor(p));
        public int BakalDoorNeeded => Players.Count(p => p.Hp > 0 && !p.Departed && !p.Disconnected);

        public int BakalDoorSecondsLeft => BakalDoorCountdownStartTick < 0
            ? -1
            : Math.Max(0, (BakalDoorCountdownStartTick + BakalDoorCountdownTicks - TickIndex + 59) / 60);
        public const int BakalDungeonMoveTicks = 162; // source monsterdead MapChange_00.ani: 2.7 s
        public bool BakalPreludeEnabled, BakalPrelude, BakalGateOpen;
        public int BakalPreludeRoom, BakalDungeonMoveTick = -1, EncounterIntroStartTick;
        public bool BakalDungeonMoving => BakalDungeonMoveTick >= 0 && TickIndex < BakalDungeonMoveTick + BakalDungeonMoveTicks;
        // Party leader = lowest remaining slot (the host seat when present).
        public int BakalPartyLeader => Players.Where(p => !p.Departed && !p.Disconnected).Select(p => p.Id).DefaultIfEmpty(0).Min();

        public bool BakalPreludeRoomCleared => BakalPrelude
            && BakalLocation == BakalRouteRules.LocRoad
            && !NabelObjectives.Any(o => o.Active && o.Kind == NabelObjectiveKind.CorridorMob);

        // 2026-11-20 (decision 3): the raid starts in the original camp (RaidSimulation.BakalRoute.cs); its right-edge area leads to the road.
        void BeginBakalPrelude()
        {
            BakalPrelude = true;
            BakalGateOpen = false;
            BakalDungeonMoveTick = -1;
            BakalDoorCountdownStartTick = -1;
            BakalRoomMoveTick = BakalRoomArrivedTick = -1;
            RoomsEnabled = false;
            BakalRoadCleared = false;
            BakalRoadRoomMask = 0;
            BeginBakalCamp();
        }

        void BeginBakalPreludeRoom(int room, Vector2 came)
        {
            Zones.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            CancelBossAction();
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = 1e6f;
            NabelCorridor = true;
            NabelBossRoomCleared = false;
            NabelCorridorStartTick = TickIndex;
            NabelCorridorClearTick = -1;
            BakalPreludeRoom = room;
            BakalDoorCountdownStartTick = -1;
            Boss.Position = new Vector2(40, 0);
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = 0;
            NabelObjectives.RemoveAll(o => o.Kind == NabelObjectiveKind.CorridorMob);
            ArriveParty(came);
            BakalRoadDoorCode = 0;

            if (BakalRouteEnabled && (BakalRoadCleared || (BakalRoadRoomMask & (1 << room)) != 0))
            {
                // round 19 walking routes: the road was cleared once -- its rooms stay empty with their doors open (the original rooms keep no respawn
                //  rule in the data; PROJECT RULE: no mobs again), the last room's board opens as at the first clear
                NabelCorridorClearTick = TickIndex;

                if (room >= BakalPreludeMobs.Length - 1)
                {
                    BakalGateOpen = true;
                }

                Boss.PatternName = "왕의 길 " + (room + 1) + "/" + BakalPreludeMobs.Length + (room == 1
                    ? " · 위 = 사룡 스피라찌 / 아래 = 광룡 히스마 / 오른쪽 = 다음 방"
                    : room >= BakalPreludeMobs.Length - 1 ? " · 오른쪽 = 폭룡왕 바칼 / 위·아래 = 냉룡 스카사" : " · 오른쪽 문으로 이동");
                Emit("BakalPreludeRoom", Vector2.zero, room, -1);
                return;
            }

            {
                int r = Math.Max(0, Math.Min(BakalPreludeMobs.Length - 1, room));
                var m = BakalPreludeMobs[r];
                float shift = BakalFormationShiftPx(r);

                for (int i = 0; i + 2 < m.Length; i += 3)
                {
                    SpawnRoomMobs(BakalMobKind(m[i]), BakalRoomToWorld(m[i + 1] - shift, m[i + 2]), i / 3, -1);
                }
            }
            Boss.PatternName = "왕의 길 " + (room + 1) + "/" + BakalPreludeMobs.Length + " · 잔당 처치";
            Emit("BakalPreludeRoom", Vector2.zero, room, -1);
        }

        // Called from UpdateNabelCorridor when a prelude room is cleared.
        void OnBakalPreludeRoomCleared()
        {
            BakalRoadRoomMask |= 1 << BakalPreludeRoom; // round 19: a cleared road room stays empty when walked through again
            if (BakalPreludeRoom < BakalPreludeMobs.Length - 1)
            {
                Boss.PatternName = BakalPreludeRoom == 1 && BakalRouteEnabled
                    ? "방 정리 완료 · 오른쪽 = 다음 방 / 위 = 사룡 스피라찌 / 아래 = 광룡 히스마"
                    : "방 정리 완료 · 오른쪽 문으로 이동";
                Emit("BakalPreludeDoor", Vector2.zero, BakalPreludeRoom, -1);
                return;
            }

            BakalGateOpen = true;
            BakalRoadCleared = true;
            Boss.PatternName = "왕의 길 클리어 · 상황판 또는 문(오른쪽 = 바칼 / 위·아래 = 스카사)"; // 2026-11-20 the board (compressed route); round 19 side doors
            Emit("BakalGateOpen", Vector2.zero, BakalPartyLeader, -1);
        }

        void UpdateBakalPreludeDoor()
        {
            if (!BakalPrelude
                || BakalLocation != BakalRouteRules.LocRoad
                || BakalGateOpen
                || NabelCorridorClearTick < 0
                || BakalPreludeRoom >= BakalPreludeMobs.Length - 1)
            {
                return;
            }

            int inside = BakalDoorInside, needed = BakalDoorNeeded;

            if (needed > 0 && inside >= needed)
            {
                StartBakalRoomMove();
                return;
            }

            if (inside >= Math.Min(BakalDoorQuorum, needed) && needed > BakalDoorQuorum - 1)
            {
                if (BakalDoorCountdownStartTick < 0)
                {
                    BakalDoorCountdownStartTick = TickIndex;
                    Emit("BakalDoorCountdown", Vector2.zero, inside, -1);
                }
                else if (TickIndex >= BakalDoorCountdownStartTick + BakalDoorCountdownTicks)
                {
                    StartBakalRoomMove();
                }
            }
            else if (BakalDoorCountdownStartTick >= 0 && BakalRoadDoorCode == 0)
            {
                BakalDoorCountdownStartTick = -1;
                Emit("BakalDoorCountdownCancel", Vector2.zero, inside, -1);
            } // round 19: a side door's countdown is not this door's
        }
        // v72 (user): every move (room and dungeon) fades through black. The party freezes while the screen fades out
        // (BakalFadeTicks), the next room is entered at black, and the client fades back in from BakalRoomArrivedTick.
        public const int BakalFadeTicks = 24;
        public int BakalRoomMoveTick = -1, BakalRoomArrivedTick = -1;

        void FreezePartyForMove()
        {
            foreach (var p in Players)
            {
                CancelPlayerAction(p);
                p.AttackTime = p.DashTime = p.LungeTime = p.LungeDelay = 0;
                p.JumpHeight = p.JumpVelocity = 0;
                p.Running = false;
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }
        }

        void StartBakalRoomMove()
        {
            if (BakalRoomMoveTick >= 0)
            {
                return;
            }

            BakalRoomMoveTick = TickIndex;
            BakalDoorCountdownStartTick = -1;
            Zones.Clear();
            FreezePartyForMove();
            Emit("BakalRoomMove", Vector2.zero, BakalPreludeRoom + 1, -1);
        }

        bool StepBakalRoomMove()
        {
            if (BakalRoomMoveTick < 0 || !BakalPrelude || BakalLocation != BakalRouteRules.LocRoad)
            {
                return false;
            }

            if (TickIndex < BakalRoomMoveTick + BakalFadeTicks)
            {
                return true;
            }

            BakalRoomMoveTick = -1;
            BeginBakalPreludeRoom(BakalPreludeRoom + 1, new Vector2(1, 0));
            BakalRoomArrivedTick = TickIndex;
            return true;
        }

        // 0 = clear, 1 = black: shared server time, so every client fades in step.
        public float BakalFadeAlpha
        {
            get
            {
                if (BakalRoomMoveTick >= 0)
                {
                    return Mathf.Clamp(((TickIndex - BakalRoomMoveTick)) / (float)BakalFadeTicks, 0f, 1f);
                }

                if (BakalDungeonMoveTick >= 0 && (BakalPrelude || BakalMoveDest >= 0))
                {
                    return Mathf.Clamp(((TickIndex - BakalDungeonMoveTick)) / (float)BakalFadeTicks, 0f, 1f);
                }

                int arrived = BakalArrivedTick >= 0
                    ? BakalArrivedTick
                    : BakalPrelude ? BakalRoomArrivedTick : (BakalDungeonMoveTick >= 0 ? EncounterIntroStartTick : -1);

                if (BakalPrelude && BakalRoomArrivedTick > arrived)
                {
                    arrived = BakalRoomArrivedTick;
                }

                if (arrived >= 0 && TickIndex < arrived + BakalFadeTicks)
                {
                    return 1f - Mathf.Clamp(((TickIndex - arrived)) / (float)BakalFadeTicks, 0f, 1f);
                }

                return 0f;
            }
        }

        void ApplyBakalEnterCommands(System.Collections.Generic.IReadOnlyList<PlayerCommand> commands)
        {
            if (!BakalPrelude || !BakalGateOpen || BakalDungeonMoveTick >= 0 || commands == null)
            {
                return;
            }

            var leader = FindCommand(commands, BakalPartyLeader);

            if (leader == null || !leader.BakalEnter)
            {
                return;
            }

            if (BakalRouteEnabled)
            {
                StartBakalTravel(BakalRouteRules.DestBakal);
                return;
            } // 2026-11-20: the old confirm = board travel to Bakal
            BakalDungeonMoveTick = TickIndex;
            Zones.Clear();
            FreezePartyForMove();
            Boss.PatternName = "바칼 레이드 던전으로 이동 중";
            Emit("BakalDungeonMove", Vector2.zero, BakalDungeonMoveTicks, BakalPartyLeader);
        }

        // Dungeon move: nothing runs behind the loading screen; at the end the party is in the Bakal dungeon.
        bool StepBakalDungeonMove()
        {
            if (BakalDungeonMoveTick < 0 || !BakalPrelude || BakalMoveDest >= 0 || BakalRouteEnabled)
            {
                return false; // the route's moves: StepBakalTravelMove
            }

            if (TickIndex < BakalDungeonMoveTick + BakalDungeonMoveTicks)
            {
                return true;
            }

            EnterBakalDungeon();
            return true;
        }

        void EnterBakalDungeon()
        {
            // 2026-11-20: Bakal can be entered more than once (board travel; it keeps its HP / phase, dgn [direct move keep state]); the intro plays once
            bool first = !BakalEnteredOnce;
            LeaveCurrentBoss();
            BakalLocation = BakalRouteRules.LocBakal;
            BakalSubRoom = 0;
            BakalBossRoom = BossRoom; /* 2026-12-01 stage 4: every (re-)entry finds Bakal in (1,1) / (1,5) */
            BakalEnteredOnce = true;
            BakalArrivedTick = TickIndex;

            if (BakalRouteEnabled)
            {
                BakalDungeonMoveTick = -1;
            }

            BakalPrelude = false;
            BakalGateOpen = false;
            NabelCorridor = false;
            NabelCorridorClearTick = -1;
            NabelObjectives.RemoveAll(o => o.Kind == NabelObjectiveKind.CorridorMob);
            Zones.Clear();
            _hitTargets.Clear();
            FreezePartyForMove(); // v165: as the room moves do
            RoomsEnabled = true;
            ResetRooms();
            NextRoomMarkTick = TickIndex + 300 + (IntroEnabled && first ? EncounterIntroTicks : 0);

            if (first)
            {
                EncounterIntroStartTick = TickIndex;
            }
            else
            {
                EncounterIntroStartTick = TickIndex - EncounterIntroTicks - 1;
            }

            if (BakalRouteEnabled)
            {
                StartBakalTimer();
            }
            else
            {
                TimeLimit += Elapsed;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.Position = new Vector2(-4f, Players.Count == 1 ? 0f : Players.Count == 2 ? (i == 0 ? -.8f : .8f) : (i - 1.5f) * .8f);
                p.RoomId = BossRoom;
                p.Facing = 1;

                if (p.Hp > 0)
                {
                    p.Hp = p.MaxHp;
                    p.Mp = p.MaxMp;
                }

                p.RoomChangedTick = TickIndex;
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }

            Boss.Position = new Vector2(4f, 0f);
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = 0;
            _patternRemaining = 1.1f;
            _lastPattern = -1;
            Boss.PatternName = IntroEnabled && first ? "폭룡왕 조우" : "전투 시작";

            if (BakalHpLocked)
            {
                Boss.PatternName = "폭룡왕의 체력 잠금 · 냉룡 스카사를 처치해야 합니다";
            }

            Emit("BakalDungeonEnter", Boss.Position, first ? 0 : 1, -1);
        }
    }
}
