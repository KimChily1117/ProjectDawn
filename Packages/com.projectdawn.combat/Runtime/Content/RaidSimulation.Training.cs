#nullable disable
using System;
using System.Collections.Generic;
using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-08 (user: "수련의방도 하나 만들어주라. 이참에 분석해서."): 수련의 방 = raid content 3 (RaidCatalog.Training).
    //  Original data: Research/training-room-20261208/REPORT.md -- dungeon 5000 poongjintrainingroom, map 36250 11100(0,0)start.map,
    //  monster 107010505 sandbag.mob ([category] [fixture], Sandbag.ai never acts or moves, no [neutralize info]).
    //   - room at 1:1: one world unit = 56 x 32 map px, world origin = the centre of [dungeon movable area] 205 143 1180 225
    //   - [static player start pos] 613 / 623 / 633 / 643, 255
    //   - sandbag body frames: [DAMAGE BOX] -53 -18 -1 107 36 159 -> a 107 x 36 px ground box (2D hit test)
    //  PROJECT RULES (미확인 in the original, see the report): the sandbag stands at DungeonRooms.Training "boss" (the summon position is
    //  engine-side); its gauge is the Bakal entry HP and fills again when emptied ("HP 무한대"; the absolute sandbag HP formula was not
    //  traced); TrainingReset = the window's 쿨타임초기화 + 입장상태초기화 buttons in one key.
    public partial class RaidSimulation
    {
        public bool IsTraining => ContentId == RaidCatalog.Training;

        public const float TrainingPxX = 56f, TrainingPxY = 32f, TrainingCentreX = 795f, TrainingCentreY = 255f;
        public static readonly Vector2 TrainingHurtHalf = new Vector2(53.5f / TrainingPxX, 18f / TrainingPxY);

        public static Vector2 TrainingMap(float mapX, float mapY) => new Vector2(
            (mapX - TrainingCentreX) / TrainingPxX,
            (TrainingCentreY - mapY) / TrainingPxY);

        public static Vector2 TrainingPx(Vector2 w) => new Vector2(w.x * TrainingPxX + TrainingCentreX, TrainingCentreY - w.y * TrainingPxY);

        public static Vector2 TrainingClamp(Vector2 w)
        {
            var room = DungeonRooms.Training;
            var p = TrainingPx(w);

            if (room.Inside(p.x, p.y))
            {
                return w;
            }

            room.Nearest(p.x, p.y, out float mx, out float my);
            return TrainingMap(mx, my);
        }

        // ---------------- 2026-12-09 던전 설정: the room's map (user: "맵도 바꿀수있어야하는거아니야?", "두 맵부터 하고") ----------------
        //  Original: etc/timetrainingdungeonlist.etc (Research/training-room-20261208/summon-list.md, the dungeon table):
        //   0 수련의 방            dungeon 5000      map 36250     map/poongjintrainingroom/11100(0,0)start.map
        //   1 만들어진 신 나벨      dungeon 100004554 map 100015073 contents/2025/artificialgodraid/dungeon/map/trainingroom/100015073.map
        //       [dungeon start area] 752 446 5 5, [sound] M_FORGEDGOD_NABEL_2PHASE, [map tile] rows 24..48 (TrainingGrids.Nabel100015073)
        //   2 기계 혁명 : 바칼 레이드 dungeon 100003149 map 100010116 contents/2022/bakalraid/dungeon/100003149_bakal/map/100007763_trainingmap.map
        //       [dungeon start area] 534 406 0 0, [sound] M_BAKAL_DRAGON_KING_2PHASE, [map tile] rows 20..47 (TrainingGrids.Bakal100010116)
        //  The other dungeons of the list are not built. PROJECT RULES (미확인 in the original): the monster stands 287 px to the right of the
        //  start point (the distance the room 36250 uses, DungeonRooms.Training start 613 / boss 900); the world origin of the two raid maps
        //  is map (784, 419) / (784, 445) (the middle column; the row keeps the 800 px frame inside the composed picture: Nabel's picture bottom
        //  on the frame's bottom, Bakal's picture top on the frame's top); 던전 설정 적용
        //  starts the room again (everyone at the start point, the default sandbag); [unlock collection group condition] (몬스터 도감 ★2)
        //  and the difficulty list are not applied.
        public const int TrainingMaps = 3;
        public static readonly string[] TrainingMapNames = { "수련의 방", "만들어진 신 나벨", "기계 혁명 : 바칼 레이드" };
        public static readonly int[] TrainingMapIds = { 36250, 100015073, 100010116 };
        public static readonly int[] TrainingDungeonIds = { 5000, 100004554, 100003149 };
        public const float TrainingMobAhead = 287f;
        public static readonly DragonGeo[] TrainingGeos =
        {
            new DragonGeo
            {
                MapW = 1568f, CentreX = TrainingCentreX, CentreY = TrainingCentreY, MinX = 205f, MaxX = 1385f, MinY = 143f, MaxY = 368f,
                StartX = 613f, StartY = 255f, SpawnX = 900f, SpawnY = 255f
            },
            new DragonGeo
            {
                MapW = 1568f, CentreX = 784f, CentreY = 419f, MinX = 112f, MaxX = 1472f, MinY = 288f, MaxY = 588f,
                StartX = 752f, StartY = 446f, SpawnX = 752f + TrainingMobAhead, SpawnY = 446f,
                Grid = TrainingGrids.Nabel100015073, Cols = TrainingGrids.Nabel100015073Cols, Rows = TrainingGrids.Nabel100015073Rows
            },
            new DragonGeo
            {
                MapW = 1568f, CentreX = 784f, CentreY = 445f, MinX = 0f, MaxX = 1568f, MinY = 240f, MaxY = 576f,
                StartX = 534f, StartY = 406f, SpawnX = 534f + TrainingMobAhead, SpawnY = 406f,
                Grid = TrainingGrids.Bakal100010116, Cols = TrainingGrids.Bakal100010116Cols, Rows = TrainingGrids.Bakal100010116Rows
            },
        };

        public int TrainingMapIndex => IsTraining && Training != null && Training.Length > TrMap && Training[TrMap] > 0 && Training[TrMap] < TrainingMaps
            ? Training[TrMap] : 0;
        public DragonGeo TrainingGeo => TrainingGeos[TrainingMapIndex];

        // world <-> the current map's px
        public Vector2 TrainingAt(float mapX, float mapY) => DragonRules.World(TrainingGeo, mapX, mapY);

        public Vector2 TrainingPxNow(Vector2 w) => DragonRules.Px(TrainingGeo, w);

        Vector2 TrainingMove(Vector2 from, Vector2 to)
        {
            int map = TrainingMapIndex;
            return map == 0 ? TrainingClamp(to) : DragonRules.Move(TrainingGeos[map], from, to);
        }

        void PlaceTrainingRoom()
        {
            Array.Clear(Training, 0, Training.Length);
            PlaceTrainingMap();
        }

        // everyone at the map's start point, the default sandbag ([default summon monster] 1), HP 무한대, 일반
        void PlaceTrainingMap()
        {
            var g = TrainingGeo;
            var room = DungeonRooms.Training; // map 0 keeps its editable points (ProjectDawn > 던전 맵 편집)
            bool first = TrainingMapIndex == 0;
            float sx = first ? room.PointX("start") : g.StartX, sy = first ? room.PointY("start") : g.StartY;
            Boss.Position = first ? TrainingMap(room.PointX("boss"), room.PointY("boss")) : DragonRules.World(g, g.SpawnX, g.SpawnY);
            Boss.PatternName = "샌드백";
            Boss.MaxHp = TrainingBossHp();
            Boss.Hp = Boss.MaxHp;
            Boss.Stagger = 0f;
            Training[TrKind] = 1;
            Training[TrHpPct] = 0;
            Training[TrProc] = 0;
            Training[TrTimerSec] = 0;
            Training[TrClockStart] = 0;
            Training[TrClockEnd] = 0;
            Training[TrEndKind] = 0;
            Training[TrDeadTick] = 0;
            Training[TrSummonTick] = TickIndex;

            foreach (var p in Players)
            {
                p.Position = DragonRules.World(g, sx + 10f * p.Id, sy);
                p.Facing = 1;
            }
        }

        long TrainingBossHp() => EntryBakalBossHp();

        // ---------------- 2026-12-09 소환 / 제거, 몬스터 HP, 스탑워치 / 타이머 (user: "수련의 방 미비된 기능 더 넣어보자") ----------------
        //  Original: ui/timetrainingroom/trainingdungeonmain.xui (btnSummon Insert / btnUnSummon Delete, btnSelectMonster,
        //  IDC_MONSTER_HPMAX "HP 무한대" / HP 100..10 %, IDC_PROC_TYPE_RADIO 일반 / 스탑워치 / 타이머 + cbTime), etc/timetrainingsummonlist.etc
        //  ([timer list] 10 / 15 / 20 / 25 / 30 / 40 / 60 s, direct input up to 300), tooltips time_training_text_03 "각종 설정과 수치는
        //  소환 시 적용됩니다.", _24 "몬스터 소환시 시간 기록을 시작하고, 제거 시 종료됩니다.", _26 "몬스터 소환시 지정한 시간만큼 시간이
        //  줄어듭니다.", _33 "수련 상대를 모두 제거합니다.". sandbag.mob [last action] Last.act = img frames 46..56 at 80 ms (880 ms).
        //  PROJECT RULES (미확인 in the original, REPORT "미확인" 1 / 2 / 12): one monster at a time, at DungeonRooms.Training "boss"
        //  (a summon replaces it); a finite gauge = the Bakal entry HP x the chosen percent; an emptied finite gauge plays Last and
        //  removes the monster (that also ends the stopwatch: "격파 시간"); the timer running out removes it ("데미지 결과").
        public const int TrainingLen = 11;
        public const int TrKind = 0, TrHpPct = 1, TrProc = 2, TrTimerSec = 3, TrClockStart = 4, TrClockEnd = 5, TrEndKind = 6, TrDeadTick = 7,
            TrSummonTick = 8, TrSeq = 9, TrMap = 10;
        public const int TrainingKinds = 2; // 1 샌드백 107010505, 2 황금 샌드백 109015152 (same .mob apart from name / face / image)
        public const int TrOpReset = 1, TrOpSummon = 3, TrOpRemove = 4, TrOpMap = 5; // TrOpMap: the map index in the kind bits 4..7
        public const int TrEndTimer = 1, TrEndKilled = 2, TrEndRemoved = 3;
        public const int TrainingLastTicks = 53; // Last.ani 11 frames x 80 ms
        public static readonly int[] TrainingTimerList = { 10, 15, 20, 25, 30, 40, 60 };
        public const int TrainingTimerMax = 300;
        public int[] Training = new int[TrainingLen];

        public bool TrainingMobHere => !IsTraining || Training[TrKind] != 0;
        public bool TrainingMobHittable => !IsTraining || Training[TrKind] != 0 && Training[TrDeadTick] == 0;
        public bool TrainingClockRunning => IsTraining && Training[TrClockStart] > 0 && Training[TrClockEnd] == 0;

        // op in bits 0..3; summon: kind bits 4..7, HP percent bits 8..14 (0 = 무한대), proc bits 15..16, timer seconds bits 17..25
        public static long TrainingOp(int op, int kind = 0, int hpPct = 0, int proc = 0, int timerSec = 0) =>
            (long)(op & 15) | ((long)(kind & 15) << 4) | ((long)(hpPct & 127) << 8) | ((long)(proc & 3) << 15) | ((long)(timerSec & 511) << 17);

        public static bool TrainingOpValid(long v)
        {
            if (v < 0 || v >= 1L << 26)
            {
                return false;
            }

            int op = (int)(v & 15), kind = (int)(v >> 4) & 15, hp = (int)(v >> 8) & 127, proc = (int)(v >> 15) & 3, sec = (int)(v >> 17) & 511;

            if (op == TrOpSummon)
            {
                return kind >= 1 && kind <= TrainingKinds && (hp == 0 || hp >= 10 && hp <= 100 && hp % 10 == 0) && proc <= 2
                    && (proc != 2 ? sec == 0 : sec >= 1 && sec <= TrainingTimerMax);
            }

            if (op == TrOpMap)
            {
                return kind < TrainingMaps && v == TrainingOp(TrOpMap, kind);
            }

            return (op == TrOpReset || op == TrOpRemove) && v == op;
        }

        void ApplyTrainingCommands(IReadOnlyList<PlayerCommand> commands)
        {
            if (!IsTraining)
            {
                return;
            }

            if (commands != null)
            {
                foreach (var c in commands)
                {
                    if (c == null || c.PlayerId < 0 || c.PlayerId >= Players.Count)
                    {
                        continue;
                    }

                    long v = c.TrainingOp != 0 ? c.TrainingOp : c.TrainingReset ? TrOpReset : 0;

                    if (v == 0 || !TrainingOpValid(v))
                    {
                        continue;
                    }

                    var p = Players[c.PlayerId];

                    if (p.Departed || p.Disconnected)
                    {
                        continue;
                    }

                    switch ((int)(v & 15))
                    {
                        case TrOpReset:
                            Array.Clear(p.Cooldowns, 0, p.Cooldowns.Length);
                            Array.Clear(p.ChargesUsed, 0, p.ChargesUsed.Length);
                            p.EnhancedBackstepUntil = 0;
                            p.NextPotionTick = 0;
                            p.Hp = p.MaxHp;
                            p.Mp = p.MaxMp;

                            if (Training[TrHpPct] == 0)
                            {
                                Boss.Hp = Boss.MaxHp; // a finite gauge keeps its damage (it is the stopwatch's target)
                            }

                            Emit("TrainingReset", p.Position, 0f, p.Id);
                            break;
                        case TrOpSummon:
                            TrainingSummon((int)(v >> 4) & 15, (int)(v >> 8) & 127, (int)(v >> 15) & 3, (int)(v >> 17) & 511, p.Id);
                            break;
                        case TrOpRemove:
                            TrainingRemove(TrEndRemoved, p.Id);
                            break;
                        case TrOpMap:
                            TrainingChangeMap((int)(v >> 4) & 15, p.Id);
                            break;
                    }
                }
            }

            // Last.act finished: the body is gone
            if (Training[TrDeadTick] > 0 && TickIndex - Training[TrDeadTick] >= TrainingLastTicks)
            {
                Training[TrKind] = 0;
                Training[TrDeadTick] = 0;
            }

            // 타이머: the chosen time ran out
            if (TrainingClockRunning && Training[TrProc] == 2 && TickIndex - Training[TrClockStart] >= Training[TrTimerSec] * 60)
            {
                TrainingRemove(TrEndTimer, -1);
            }
        }

        // 던전 설정 적용: the room starts again on the chosen map (a running clock ends as 제거)
        void TrainingChangeMap(int map, int by)
        {
            if (map < 0 || map >= TrainingMaps)
            {
                return;
            }

            TrainingRemove(TrEndRemoved, by);
            Training[TrMap] = map;
            PlaceTrainingMap();
            Training[TrSeq]++;

            foreach (var q in Players)
            {
                Array.Clear(q.Cooldowns, 0, q.Cooldowns.Length);
                Array.Clear(q.ChargesUsed, 0, q.ChargesUsed.Length);
                q.Hp = q.MaxHp;
                q.Mp = q.MaxMp;
            }

            Emit("TrainingMap", Boss.Position, map, by);
        }

        void TrainingSummon(int kind, int hpPct, int proc, int timerSec, int by)
        {
            var g = TrainingGeo;
            var room = DungeonRooms.Training;
            Boss.Position = TrainingMapIndex == 0 ? TrainingMap(room.PointX("boss"), room.PointY("boss")) : DragonRules.World(g, g.SpawnX, g.SpawnY);
            Boss.PatternName = kind == 2 ? "황금 샌드백" : "샌드백";
            Boss.MaxHp = hpPct == 0 ? TrainingBossHp() : RaidHp.PercentOf(TrainingBossHp(), hpPct); // 2026-12-11 integer HP
            Boss.Hp = Boss.MaxHp;
            Boss.Stagger = 0f;
            Training[TrKind] = kind;
            Training[TrHpPct] = hpPct;
            Training[TrProc] = proc;
            Training[TrTimerSec] = proc == 2 ? timerSec : 0;
            Training[TrClockStart] = proc != 0 ? TickIndex : 0;
            Training[TrClockEnd] = 0;
            Training[TrEndKind] = 0;
            Training[TrDeadTick] = 0;
            Training[TrSummonTick] = TickIndex;
            Training[TrSeq]++;
            Emit("TrainingSummon", Boss.Position, kind, by);
        }

        // how: TrEndTimer (time ran out), TrEndKilled (finite gauge emptied: Last plays first), TrEndRemoved (제거 / Delete)
        void TrainingRemove(int how, int by)
        {
            if (Training[TrKind] == 0 || Training[TrDeadTick] > 0 && how != TrEndRemoved)
            {
                return;
            }

            if (TrainingClockRunning)
            {
                Training[TrClockEnd] = TickIndex;
                Training[TrEndKind] = how;
            }

            if (how == TrEndKilled)
            {
                Training[TrDeadTick] = TickIndex;
            }
            else
            {
                Training[TrKind] = 0;
                Training[TrDeadTick] = 0;
            }

            Emit("TrainingRemove", Boss.Position, how, by);
        }

        // DamageBoss: the gauge after a hit
        void TrainingAfterDamage()
        {
            if (Boss.Hp > 0f)
            {
                return;
            }

            if (Training[TrHpPct] == 0)
            {
                Boss.Hp = Boss.MaxHp; // "HP 무한대": an emptied gauge fills again
            }
            else
            {
                TrainingRemove(TrEndKilled, -1);
            }
        }
    }
}
