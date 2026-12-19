#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-20 Bakal raid redesign (user decisions 1..18, Research/BAKAL-ORIGINAL-MAP-SKASA-20261120.md "사용자 결정"; progress report
    //  Research/BAKAL-SKASA-IMPL-20261120.md). Server-authoritative, deterministic (TickIndex, sim RNG only), scalars only (Clone() copies them).
    //
    // ORIGINAL (contents/2022/bakalraid): the 800 x 600 situation board (xui/main/bakalmainfull.xui, Bakal_GameNavigation.img) holds 54 cells
    //  (etc/bakal.etc [LOCATIONS]); the party starts in the operation camp 52 (map/town/camp1.map), walks into its right-edge dungeon area
    //  ([town movable area] 1293 207 50 120 [move dungeon info] 100003160) to the kings road 22..19 (dungeon 100003160, maps 497..500), and
    //  reaches Bakal 24 only through the basilisk hatchery 23 and the ice dragon 26 only through the gerda hatchery 25.
    //
    // PROJECT RULES (not in the original data, decided by the user):
    //  * COMPRESSED ROUTE (decision 1): after the kings road the party leader picks Bakal or a dragon (round 10: Skasa / Hismar / Spirazzi) on the board and the party moves there
    //    directly; the cells between (hatcheries 23 / 25, fields, roads) are SKIPPED -- the hatcheries are only drawn on the board (decision 4).
    //    The board travel is the original dungeon move (monsterdead MapChange_00.ani, 2.7 s) with the party leader's confirm (decision 5).
    //  * The board opens: at the end of the kings road, in the camp once the road is cleared, in a dragon's room after its death, and in
    //    Bakal while its HP lock holds (a locked Bakal has nothing left to do there; the original walks back through the cells instead).
    //  * SKASA IS AWAKE FROM THE START (decision 11; the original's first dragon wakes at 0 min, bakal.etc [AWAKE RANDOM DRAGON] 0 900 1800).
    //  * No region debuff (10), no freeze stack (12), no Bakal rage / fail (14: the 600 s limit stays), no last Bakal dungeon 165 (15).
    //  * The 600 s limit starts at the first dungeon entry after the road (Bakal or Skasa) -- as it started at the Bakal entry before.
    //
    // HP LOCK (decision 6, ORIGINAL rule bakal.etc [BAKAL HP UNLOCK GRADE] 3, grade -> 55 / 30 / 10 %, one grade per dragon kill): the grade is
    //  the number of LIVING dragons (round 10: Skasa, Hismar, Spirazzi -> 55 / 30 / 10 %, each kill one grade, the original rule).
    //  Only when the route exists (BakalPreludeEnabled); without it Skasa cannot be reached and no lock applies.
    //
    // COMMANDER BUFFS (decisions 7..9; etc/bakalbuff.cos [RAID BUFF] list, in data order):
    //   0 RaidBuffAllImmune    고귀한 의무 (사라 웨인)   COOLTIME 60  DURATION 60   -> project mapping: down / stagger immunity (no hit reaction)
    //   1 RaidBuffAddCoin      권의지계 (로자 유르겐)    COOLTIME 60  DURATION 0    SERVER VALUE 3 -> project mapping: revive charges +3
    //   2 RaidBuffAddDamage    비장의 한발 (스핏파이어 플로) COOLTIME 30 DURATION 30 APPENDAGE 20 -> damage +20 % for 30 s (original)
    //   (window index 4) RaidBuffCampTeleport 퇴로 확보 (주베닐)        COOLTIME 600 DURATION 0    -> project mapping: back to the camp + board, no penalty
    //   (window index 3) RaidBuffInvincible   천계의 염원 (이리네)      COOLTIME 300 DURATION 10   -> invincible 10 s (original)
    //  [RAID BUFF COOLTIME] 3000 = the shared 3 s cooldown ("공용 쿨타임 %d 초"). They are use-tickets kept in the buff window, usable only in a
    //  dungeon ("던전에서만 사용가능합니다"). Start: one 퇴로 확보 (bakal.etc [ADD BAKAL RAID BUFF] 4 1 = [buff info] index 4 Juvenil, decision 7).
    //  A dragon kill gives BUFF COUNT 2 of the five (weights 200000 each): decision 9 = two DIFFERENT ones (the original's duplicate rule is
    //  미확인). Stack maximum 미확인 (held here up to 15, the packing limit). Any party member may use one (who may press it: 미확인).
    public static class BakalRouteRules
    {
        // round 10: LocDragon = a dragon dungeon (which one: RaidSimulation.BakalDragon); LocSkasa stays as its old name
        public const int LocCamp = 0, LocRoad = 1, LocBakal = 2, LocDragon = 3, LocSkasa = LocDragon;
        public const int DestRoad = 0, DestBakal = 1, DestSkasa = 2, DestHismar = 3, DestSpirazzi = 4;

        public static int DestDragon(int d) => DestSkasa + d;

        public static int DragonOfDest(int dest) => dest - DestSkasa;
        // board cells (bakal.etc [LOCATIONS] / bakalmainfull.xui slot_NN): the camp, the kings road, the two hatcheries on the compressed
        //  route (drawn only), Bakal and Skasa
        public const int CellCamp = 52, CellBakal = 24, CellSkasa = 26, CellHismar = 40, CellSpirazzi = 12, CellBasilisk = 23, CellGerda = 25;
        public static readonly int[] RoadCells = { 22, 21, 20, 19 };
        public static readonly int[] LockPercent = { 0, 10, 30, 55 }; // [BAKAL HP UNLOCK GRADE] 0..3
                                                                      // the Skasa dungeon's rooms (dungeon 100003150, maze 3 x 2): start map (0,0) 100007445 -> (0,1) 100007439 -> boss map (1,1) 100007440
                                                                      //  (round 10: every dragon's rooms are in DragonRules.Maps / BossRoom)
        public static readonly int[] SkasaMaps = { 100007445, 100007439, 100007440 };
        public const int SkasaBossRoom = 2;
        public const string CampMap = "camp1";
    }

    public static class BakalBuffRules
    {
        // window order = clientbakalresourcescript.cos [buff info] [index] 0 Sarah / 1 Rosa / 2 Flo / 3 Irine / 4 Juvenil (확인); [ADD BAKAL RAID BUFF] 4 1
        //  = index 4 = Juvenil = 퇴로 확보 (확인 through that table)
        public const int AllImmune = 0, AddCoin = 1, AddDamage = 2, Invincible = 3, CampTeleport = 4, Count = 5;
        public static readonly int[] CoolSeconds = { 60, 60, 30, 300, 600 }, DurationSeconds = { 60, 0, 30, 10, 0 };
        public const int SharedCoolMs = 3000, AddCoinCharges = 3, StartTicket = CampTeleport, GrantCount = 2, MaxTickets = 15;
        public const float AddDamageRate = 1.2f;
        // String table 20: BakalRaid_Order_<Npc>Name / Desc / MomentMsg
        public static readonly string[] Names = { "고귀한 의무", "권의지계", "비장의 한발", "천계의 염원", "퇴로 확보" };
        public static readonly string[] Npc = { "사라 웨인", "로자 유르겐", "스핏파이어 플로", "이리네", "주베닐" };
        public static readonly string[] Desc ={"사라 웨인이 모험가를 격려합니다.\n60초간 모든 상태이상 면역이 됩니다.\n(용의 상태이상 공격은 막을 수 없습니다.)",
   "로자 유르겐이 즉시 보급을 진행합니다.\n코인 사용제한 횟수가 3개 추가됩니다.","스핏파이어 플로가 모험가를 원호사격합니다.\n30초간 데미지가 20% 증가합니다.",
   "연합 사령관 이리네가 연합군을 위해 기도합니다.\n10초간 무적 상태가됩니다.","주베닐이 작전상 후퇴를 지원합니다.\n페널티 없이 즉시 귀환합니다."}; // String table 20 BakalRaid_Order_*Desc (values filled in)
        public static int Tickets(int packed, int i) => (packed >> (i * 4)) & 15;

        public static int WithTickets(int packed, int i, int v) => (packed & ~(15 << (i * 4))) | (Math.Max(
            0,
            Math.Min(MaxTickets, v)) << (i * 4));

        public static int StartPacked() => WithTickets(0, StartTicket, 1);
    }

    // ROUND 19 PROJECT RULE "공략 가속" (user 2026-11-21: a party that succeeds at a dragon-fight mechanic gets "피해 ×2.25" for 30 s; not original
    //  data -- the original Bakal raid has no such buff). Triggers (exactly these, all server-side in the dragon boss rooms):
    //   KindNeutralize 0 -- a dragon's neutralize gauge breaks (DragonGauge -> DragonNeutralize; Skasa / Hismar / Spirazzi)
    //   KindDiveMark   1 -- Skasa's dive mark (RaidSimulation.SkasaDive.cs) strikes and its marked player, alive in the room, is not hit because
    //                       they were inside their own Tab-dodge i-frames (a marked attack evaded)
    //   (parry success on a dragon: NOT a trigger -- guard / parry exists only in the Nabel raid (DamagePlayer: IsNabel && NabelAttackGuardable),
    //    so no dragon attack can be parried; Hismar / Spirazzi have no breath / marked gimmick built in this minimal version)
    //  Refresh only: a new success resets the 30 s, it never stacks or extends past 30 s. The factor multiplies the party's damage to the boss in
    //  DamageBoss (all players, Bakal or dragon, while it lasts), AFTER the zone's own damage -- so it multiplies with every other buff:
    //  commander 비장의 한발 +20 % (zone damage via AttackRateBuff), Berserker / Muse buffs, set options, dragon neutralize vulnerability x1.3
    //  (DragonVulnerable) -> e.g. 2.25 x 1.2 x 1.3 = 3.51 during a neutralize with 비장의 한발. It also feeds the neutralize gauge (DragonGauge
    //  takes the dealt amount). Visual / sound: the original raid buff buff_add_damage aura (artificialgod raid_buff GuardianElecAura, client
    //  ids rb_aura_*) and NABEL_BUFF_GUARDIAN_START, the same art as the Nabel relief drone's +65 %.
    public static class BakalAccelRules
    {
        public const float Rate = 2.25f;
        public const int Ticks = 30 * 60,
            KindNeutralize = 0,
            KindDiveMark = 1,
            KindHismarKnockOut = 2,
            KindSpirazziBreath = 3,
            KindSpirazziLR = 4,
            KindSpirazziBB = 5; // round 21: + 4 LRBreath evaded, 5 BottomBreath evaded (project rules, RaidSimulation.DragonGimmicks21.cs)
                                // round 20 (user Q-A): + 2 Hismar KnockOut fails into the wall (nobody caught -> 3 s groggy, the original fail branch), + 3 Spirazzi
                                //  NearAttBreath evaded (someone stood in the warning, the shockwave hit nobody -- project rule); RaidSimulation.DragonGimmicks.cs.
        public static readonly string[] Names = { "용 무력화", "스카사 표식 회피", "히스마 돌진 유도", "스피라찌 브레스 회피", "스피라찌 좌우 브레스 회피", "스피라찌 바닥 브레스 회피" };
    }

    public partial class RaidSimulation
    {
        public int BakalAccelUntil, BakalAccelStartTick = -1, BakalAccelCount, BakalAccelLastKind = -1; // round 19 공략 가속 (scalars, checkpointed)
        public bool BakalAccelActive => !IsNabel && TickIndex < BakalAccelUntil;
        public float BakalAccelRate => BakalAccelActive ? BakalAccelRules.Rate : 1f;

        void GrantBakalAccel(int kind)
        {
            if (IsNabel || Mode != EncounterMode.Fighting)
            {
                return;
            }

            BakalAccelUntil = TickIndex + BakalAccelRules.Ticks;
            BakalAccelStartTick = TickIndex;
            BakalAccelCount++;
            BakalAccelLastKind = kind; // refresh only
            Emit("BakalAccel", Boss.Position, kind, -1);
        }
        // ---- state (scalars + two BossState stashes; checkpointed, the stashes deep-copied in Clone) ----
        public int BakalLocation = BakalRouteRules.LocBakal, BakalSubRoom, BakalMoveDest = -1, BakalArrivedTick = -1, BakalLockNoticeTick = -1;
        public int DragonFromLoc = BakalRouteRules.LocBakal, DragonMoveDoor; // round 8 walk-out (RaidSimulation.Dragons.cs)
        public bool BakalRoadCleared, BakalEnteredOnce, BakalTimerStarted, BakalStashed; // round 10: SkasaDead / SkasaEnteredOnce / SkasaStashed are bits of the Dragon* masks
        public BossState BakalStash = new BossState(), SkasaStash = new BossState();
        public int BakalBuffTickets = BakalBuffRules.StartPacked(),
            BakalBuffShared,
            BakalBuffReady0,
            BakalBuffReady1,
            BakalBuffReady2,
            BakalBuffReady3,
            BakalBuffReady4;
        public int BakalImmuneUntil,
            BakalDamageUntil,
            BakalInvincibleUntil,
            BakalBuffGrantA = -1,
            BakalBuffGrantB = -1,
            BakalBuffGrantTick = -1,
            BakalBuffLastUse = -1,
            BakalBuffLastUseTick = -1,
            BakalBuffUses;

        public bool BakalRouteEnabled => !IsNabel && BakalPreludeEnabled;
        public bool InDragon => !IsNabel && BakalLocation == BakalRouteRules.LocDragon;
        public bool InDragonBossRoom => InDragon && BakalSubRoom == CurrentDragonBossRoom;
        public bool InBakalCamp => !IsNabel && BakalPrelude && BakalLocation == BakalRouteRules.LocCamp;
        // Bakal itself is the boss in play (not parked in the stash while the party is elsewhere)
        public bool BakalBossHere => IsBakalContent && BakalLocation == BakalRouteRules.LocBakal; // 2026-12-11 IsBakalContent (RaidSimulation.Ergon.cs)

        // the map the party stands on (client backdrop): camp1 = 0, kings road 497..500, the dragon rooms (DragonRules.Maps), Bakal 3 x 3 (the client picks the room)
        public int BakalCurrentMapId => IsNabel ? 0 : BakalLocation == BakalRouteRules.LocCamp ? 0 : BakalLocation == BakalRouteRules.LocRoad ? BakalPreludeMaps[Math.Max(
            0,
            Math.Min(BakalPreludeMaps.Length - 1, BakalPreludeRoom))]
         : BakalLocation == BakalRouteRules.LocDragon
             ? DragonRules.Maps[BakalDragon][Math.Max(0, Math.Min(DragonRules.Maps[BakalDragon].Length - 1, BakalSubRoom))]
             : 0;

        void ResetBakalRoute()
        {
            BakalLocation = BakalRouteRules.LocBakal;
            BakalSubRoom = 0;
            BakalMoveDest = -1;
            BakalArrivedTick = -1;
            BakalLockNoticeTick = -1;
            BakalRoadCleared = BakalEnteredOnce = BakalTimerStarted = BakalStashed = false;
            BakalStash = new BossState();
            BakalBuffTickets = BakalBuffRules.StartPacked();
            BakalBuffShared = BakalBuffReady0 = BakalBuffReady1 = BakalBuffReady2 = BakalBuffReady3 = BakalBuffReady4 = 0;
            BakalImmuneUntil = BakalDamageUntil = BakalInvincibleUntil = BakalBuffUses = 0;
            BakalBuffGrantA = BakalBuffGrantB = BakalBuffGrantTick = BakalBuffLastUse = BakalBuffLastUseTick = -1;
            ResetDragons();
            BakalRetreatCount = BakalRetreatLockUntil = 0;
            BakalAccelUntil = BakalAccelCount = 0;
            BakalAccelStartTick = BakalAccelLastKind = -1;
            BakalRoadDoorCode = BakalRoadRoomMask = 0;
        }

        // ---- HP lock ----
        public int BakalLockGrade => BakalRouteEnabled
            ? DragonsAlive
            : 0; // round 10: the three dragons -> 55 / 30 / 10 % (bakal.etc, original)
        public float BakalLockFraction => BakalLockPercent / 100f;
        public int BakalLockPercent => BakalRouteRules.LockPercent[Math.Max(0, Math.Min(3, BakalLockGrade))]; // 2026-12-11 the integer lock line: RaidHp.PercentOf(MaxHp, this)
        BossState BakalBossState => InDragonBossRoom ? BakalStash : Boss;

        public bool BakalHpLocked => BakalLockGrade > 0
            && BakalBossState.MaxHp > 0
            && BakalBossState.Hp <= RaidHp.PercentOf(BakalBossState.MaxHp, BakalLockPercent)
            && (BakalEnteredOnce || BakalBossHere);
        public float BakalHpFraction => BakalBossState.MaxHp > 0 ? (float)RaidHp.Fraction(BakalBossState.Hp, BakalBossState.MaxHp) : 1f; // 2026-12-11 double: long / long would truncate

        // ---- retreat (user 2026-11-21 "얘네도 베이스캠프로 이동하는 후퇴기능과 나벨처럼 패널티 부여 (그리고 스킬로 무사귀환가능하게 해줘야함)") ----
        //  ORIGINAL data checked (bakal.etc): no Bakal retreat / camp-return penalty value. It has [ON GIVEUP DUNGEON] <dragon dungeon> -> the
        //  Bakal-anger timers (rage is not built, decision 14), [MEMBER RETRY TIME] 480 per dungeon (meaning 미확인 -- asked), [REVIVAL TIME]
        //  15 30 45 60, and [KICK OUT DUNGEON NO PENALTY] (so a normal leave has an engine penalty, not in the data). No nightmare room exists for
        //  Bakal. PROJECT RULE: the Nabel retreat -- the party goes to the camp (주둔지) and stays there NabelRetreatPenaltyFor(count) = 10 / 35 / 45 /
        //  +10 s (the board and the camp exit stay shut; the party can move and act in the camp). 퇴로 확보 (commander buff 4) is the penalty-free
        //  return (its original text "페널티 없이 즉시 귀환합니다").
        public int BakalRetreatCount, BakalRetreatLockUntil;
        public bool BakalRetreatLocked => !IsNabel && TickIndex < BakalRetreatLockUntil;
        public float BakalRetreatLockSeconds => BakalRetreatLocked ? (BakalRetreatLockUntil - TickIndex) * FixedStep : 0;

        public bool BakalCanRetreat => BakalRouteEnabled
            && Mode == EncounterMode.Fighting
            && !InBakalCamp
            && !BakalTravelBusy
            && !IntroActive
            && !PhaseTransitionActive
            && !DragonCinematic;

        public bool BakalRetreat()
        {
            if (!BakalCanRetreat)
            {
                return false;
            }

            BeginBakalCamp();
            BakalRetreatCount++;
            BakalRetreatLockUntil = TickIndex + NabelRetreatPenaltyFor(BakalRetreatCount) * 60;
            Boss.PatternName = "작전 주둔지 · 후퇴 페널티";
            Emit("BakalRetreat", Vector2.zero, BakalRetreatCount, -1);
            return true;
        }

        // ---- board ----
        public bool BakalTravelBusy => BakalDungeonMoveTick >= 0 && TickIndex < BakalDungeonMoveTick + BakalDungeonMoveTicks
            || BakalRoomMoveTick >= 0;

        public bool BakalBoardOpen
        {
            get
            {
                if (!BakalRouteEnabled || Mode != EncounterMode.Fighting || BakalTravelBusy || PhaseTransitionActive || IntroActive)
                {
                    return false;
                }

                if (BakalLocation == BakalRouteRules.LocCamp)
                {
                    return BakalRoadCleared && !BakalRetreatLocked;
                }

                if (BakalLocation == BakalRouteRules.LocRoad)
                {
                    return BakalGateOpen;
                }

                if (BakalLocation == BakalRouteRules.LocDragon)
                {
                    return CurrentDragonDead && DragonAction == DragonActNone;
                }

                return BakalHpLocked && DragonsAlive > 0; // in Bakal: only while the lock holds
            }
        }

        public bool BakalCanTravelTo(int dest)
        {
            if (!BakalBoardOpen || AllianceDestBusy(dest))
            {
                return false; // 2026-12-06 [PARTY MAX] 1 (RaidSimulation.AllianceShare.cs)
            }

            if (dest == BakalRouteRules.DestBakal)
            {
                return BakalLocation != BakalRouteRules.LocBakal;
            }

            int d = BakalRouteRules.DragonOfDest(dest);

            if (d >= 0 && d < DragonRules.Count)
            {
                return !DragonIsDead(d) && !(BakalLocation == BakalRouteRules.LocDragon && BakalDragon == d);
            }

            return false;
        }

        // The party leader's choice on the board (PlayerCommand.NabelTravel in the Bakal raid = a destination code).
        void ApplyBakalTravelCommands(System.Collections.Generic.IReadOnlyList<PlayerCommand> commands)
        {
            if (!BakalRouteEnabled || commands == null)
            {
                return;
            }

            for (int k = 0; k < commands.Count; k++)
            {
                var rc = commands[k];

                if (rc != null && rc.NabelRetreat && BakalRetreat())
                {
                    return;
                }
            } // any member, as in Nabel
            var leader = FindCommand(commands, BakalPartyLeader);

            if (leader == null || leader.NabelTravel < 0)
            {
                return;
            }

            StartBakalTravel(leader.NabelTravel);
        }

        public bool StartBakalTravel(int dest)
        {
            if (AllianceDestBusy(dest) && BakalBoardOpen)
            {
                AllianceBusyNotice(dest);
                return false;
            }

            if (!BakalCanTravelTo(dest))
            {
                return false;
            }

            BakalMoveDest = dest;
            BakalDungeonMoveTick = TickIndex;
            Zones.Clear();
            _hitTargets.Clear();
            FreezePartyForMove();
            int dd = BakalRouteRules.DragonOfDest(dest);
            Boss.PatternName = dd >= 0 && dd < DragonRules.Count ? DragonRules.Names[dd] + "의 던전으로 이동 중" : "폭룡왕 바칼의 던전으로 이동 중";
            Emit("BakalTravel", Vector2.zero, dest, -1);
            return true;
        }

        // ---- camp (주둔지, decision 3: the original camp map) ----
        void BeginBakalCamp()
        {
            LeaveCurrentBoss();
            BakalLocation = BakalRouteRules.LocCamp;
            BakalSubRoom = 0;
            BakalPrelude = true;
            BakalGateOpen = false;
            RoomsEnabled = false;
            ResetRooms();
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
            NabelCorridorClearTick = TickIndex;
            BakalDoorCountdownStartTick = -1;
            NabelObjectives.RemoveAll(o => o.Kind == NabelObjectiveKind.CorridorMob);
            EldirObjects.RemoveAll(o => DragonObjectKind(o.Kind));
            Boss.Position = new Vector2(40, 0);
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = 0;
            ArriveParty(new Vector2(1, 0));
            Boss.PatternName = BakalRoadCleared ? "작전 주둔지 · 상황판에서 목적지 선택 또는 오른쪽 길로 걸어서 이동" : "작전 주둔지 · 오른쪽 길로 이동하면 왕의 길";
            BakalArrivedTick = TickIndex;
            Emit("BakalCamp", Vector2.zero, BakalRoadCleared ? 1 : 0, -1);
        }

        // The camp's right-edge dungeon area (camp1.map [town movable area] ... [move dungeon info] 100003160): the room-door rule of the road
        //  (everyone alive inside, or 3+ for 5 s) -> the dungeon move to the kings road. Once the road is cleared the board is used instead.
        //  Round 19 (user 2026-11-21 "walk from the camp to the dragons"): the area also works once the road is cleared -- the party walks back
        //  through the cleared road rooms (no mobs, doors open) to the side doors below.
        void UpdateBakalCampDoor()
        {
            UpdateBakalRoadSideDoors(); // round 19 walking routes (the road's side doors), every tick like this one
            if (!InBakalCamp || BakalTravelBusy || BakalRetreatLocked)
            {
                return;
            }

            int inside = BakalDoorInside, needed = BakalDoorNeeded;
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

            BakalDoorCountdownStartTick = -1;
            BakalMoveDest = BakalRouteRules.DestRoad;
            BakalDungeonMoveTick = TickIndex;
            Zones.Clear();
            FreezePartyForMove();
            Boss.PatternName = "왕의 길로 이동 중";
            Emit("BakalTravel", Vector2.zero, BakalRouteRules.DestRoad, -1);
        }

        // Invariant: outside a dragon's boss room the Boss object IS Bakal (fighting, or parked off-screen while the party is elsewhere); in
        //  a dragon's room Bakal waits in BakalStash. A dragon keeps its state in its stash while the party is away (dgn [direct move keep state]).
        void LeaveCurrentBoss()
        {
            if (InDragonBossRoom)
            {
                HismarRcLeave(); // round 22: cancel a running RoarCenter, everyone back to room 4 (RaidSimulation.HismarRoarCenter.cs)
                SpzMainLeave(); // 2026-12-09 restore round 8: Spirazzi's side maps / main reset (RaidSimulation.SpirazziMain.cs)
                SkasaMazeLeave(); // 2026-12-09 restore round 7: the maze is reset, Skasa back to (1,1) (RaidSimulation.SkasaMaze.cs)
            }

            if (InDragonBossRoom)
            {
                int d = BakalDragon;

                if (!CurrentDragonDead)
                {
                    SetDragonStash(d, Boss.Clone());
                    DragonStashedMask |= 1 << d;
                }

                Boss = BakalStash.Clone();
                BakalStashed = false;
            }

            Boss.Position = new Vector2(40, 0);
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = Boss.TransitionTime = 0;
            CancelBossAction();
            DragonAction = DragonActNone;
            EldirObjects.RemoveAll(o => DragonObjectKind(o.Kind));
        }

        void StartBakalTimer()
        {
            if (BakalTimerStarted)
            {
                return;
            }

            BakalTimerStarted = true;
            TimeLimit += Elapsed;
        }

        // ---- round 19 walking routes (user 2026-11-21: walk from the camp to the three dragons, and from a dragon on to Bakal) ----
        //  ORIGINAL board graph (bakal.etc [LOCATIONS] MOVABLE LOCATION, bakalmainfull.xui positions, [shortcut info]):
        //   camp 52 - road 22 - 21 - 20 - 19;  21 - 6 (Swan field, map 465: RIGHT door -> poison dragon dungeon, shortcut) and 21 - 34 (Eclair field,
        //   map 488: RIGHT door -> mad dragon dungeon 456, shortcut);  19 - 23 (basilisk hatchery) - 24 Bakal;  19 - 14 north area ... 18 - 25 (gerda
        //   hatchery) - 26 Skasa and 19 - 41 south area ... 45 - 25 - 26;  every dragon cell touches only its hatchery (26 - 25, 40 - 47, 12 - 7).
        //  PROJECT RULE (cells skipped, as the board's compressed route): each side door of a road room leads to the next IMPLEMENTED place along
        //   the original direction (board positions: 6 / 14 above the road, 34 / 41 below it, 23 to the right of 19):
        //   road room 2 (map 498 = cell 21): UP -> 사룡 스피라찌 (via 6 / map 465 shortcut), DOWN -> 광룡 히스마 (via 34 / map 488 shortcut)
        //   road room 4 (map 500 = cell 19): RIGHT -> 폭룡왕 바칼 (via 23), UP -> 냉룡 스카사 (via 14..18, 25), DOWN -> 냉룡 스카사 (via 41..45, 25)
        //  A door opens once its room is cleared; a dead dragon's door stays shut. The party enters at the dragon's start room as the board travel
        //  does (the original shortcut maps lead into 447 / 456 -- not built). Each walk = the original dungeon move (MapChange_00, 2.7 s), with
        //  the room-door rule (everyone alive inside, or 3+ for 5 s). The board teleport stays as it is.
        //  From a dragon: the start room's outer (UP) door leads on to Bakal (dragon cell -> hatchery -> ... -> 23 -> 24, cells skipped) --
        //  RaidSimulation.Dragons.cs StepDragonRoomMove (was: back to the route cell the party came from).
        public int BakalRoadDoorCode; // the side door whose walk / countdown is running (client display), 0 none
        public int BakalRoadRoomMask; // road rooms cleared once (bit = room), they stay empty when walked through again
        public bool InBakalRoad => !IsNabel && BakalPrelude && BakalLocation == BakalRouteRules.LocRoad;

        public int BakalRoadSideDest(int code)
        {
            if (!InBakalRoad)
            {
                return -1;
            }

            int r = BakalPreludeRoom;

            if (r == 1)
            {
                return code == 2 ? BakalRouteRules.DestSpirazzi : code == 4 ? BakalRouteRules.DestHismar : -1;
            }

            if (r == BakalPreludeMobs.Length - 1)
            {
                return code == 1 ? BakalRouteRules.DestBakal : code == 2 || code == 4 ? BakalRouteRules.DestSkasa : -1;
            }

            return -1;
        }

        public bool BakalRoadSideDoorOpen(int code)
        {
            if (!BakalRouteEnabled || !InBakalRoad || Mode != EncounterMode.Fighting || NabelCorridorClearTick < 0)
            {
                return false;
            }

            int dest = BakalRoadSideDest(code);

            if (dest < 0)
            {
                return false;
            }

            if (dest == BakalRouteRules.DestBakal)
            {
                return true;
            }

            int d = BakalRouteRules.DragonOfDest(dest);
            return d >= 0 && d < DragonRules.Count && !DragonIsDead(d);
        }

        public static bool AtRoomEdge(PlayerState p, int code) => code == 1
            ? p.Position.x >= NabelCorridorExitX
            : code == 3 ? p.Position.x <= -NabelCorridorExitX : code == 2 ? p.Position.y >= 2.6f : code == 4 && p.Position.y <= -2.6f;

        int BakalEdgeInside(int code)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && !p.Disconnected && AtRoomEdge(p, code))
                {
                    n++;
                }
            }

            return n;
        }
        static readonly int[] RoadSideCodes = { 1, 2, 4 };

        void UpdateBakalRoadSideDoors()
        {
            if (!InBakalRoad || BakalTravelBusy || BakalRoomMoveTick >= 0)
            {
                return;
            }

            if (BakalPreludeRoom < BakalPreludeMobs.Length - 1 && BakalEdgeInside(1) > 0)
            {
                if (BakalRoadDoorCode != 0)
                {
                    BakalRoadDoorCode = 0;
                }

                return;
            } // the right door to the next room has priority (UpdateBakalPreludeDoor)
            int best = 0, inside = 0;

            for (int k = 0; k < RoadSideCodes.Length; k++)
            {
                int code = RoadSideCodes[k];

                if (!BakalRoadSideDoorOpen(code))
                {
                    continue;
                }

                int n = BakalEdgeInside(code);

                if (n > inside)
                {
                    inside = n;
                    best = code;
                }
            }

            if (best == 0)
            {
                if (BakalRoadDoorCode != 0 && BakalDoorCountdownStartTick >= 0)
                {
                    BakalDoorCountdownStartTick = -1;
                    Emit("BakalDoorCountdownCancel", Vector2.zero, 0, -1);
                }

                BakalRoadDoorCode = 0;
                return;
            }

            if (BakalRoadDoorCode != best && BakalRoadDoorCode != 0)
            {
                BakalDoorCountdownStartTick = -1;
            }

            BakalRoadDoorCode = best;
            int needed = BakalDoorNeeded;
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

            BakalDoorCountdownStartTick = -1;
            StartBakalWalk(BakalRoadSideDest(best));
        }

        // a walked dungeon move (the board's travel without the board): MapChange_00 2.7 s, then StepBakalTravelMove enters the destination
        bool StartBakalWalk(int dest)
        {
            if (dest < 0 || BakalTravelBusy)
            {
                return false;
            }

            if (AllianceDestBusy(dest))
            {
                AllianceBusyNotice(dest);
                return false;
            } // 2026-12-06 [PARTY MAX] 1
            BakalMoveDest = dest;
            BakalDungeonMoveTick = TickIndex;
            Zones.Clear();
            _hitTargets.Clear();
            FreezePartyForMove();
            int dd = BakalRouteRules.DragonOfDest(dest);
            Boss.PatternName = dd >= 0 && dd < DragonRules.Count ? DragonRules.Names[dd] + "의 던전으로 걸어서 이동 중" : "폭룡왕 바칼의 던전으로 걸어서 이동 중";
            Emit("BakalWalkTravel", Vector2.zero, dest, -1);
            return true;
        }

        bool StepBakalTravelMove()
        {
            if (BakalDungeonMoveTick < 0 || BakalMoveDest < 0)
            {
                return false;
            }

            if (TickIndex < BakalDungeonMoveTick + BakalDungeonMoveTicks)
            {
                return true;
            }

            int dest = BakalMoveDest;
            BakalMoveDest = -1;

            if (AllianceDestBusy(dest))
            {
                AllianceBusyNotice(dest);
                BakalDungeonMoveTick = -1;
                LeaveCurrentBoss();
                BeginBakalRoad();
                return true;
            } // 2026-12-06 two parties set out at once: the later claim turns back to the road
            if (dest == BakalRouteRules.DestRoad)
            {
                BakalDungeonMoveTick = -1;
                BeginBakalRoad();
            }
            else if (dest >= BakalRouteRules.DestSkasa && dest < BakalRouteRules.DestSkasa + DragonRules.Count)
            {
                EnterDragonDungeon(BakalRouteRules.DragonOfDest(dest));
            }
            else
            {
                EnterBakalDungeon();
            }

            return true;
        }

        void BeginBakalRoad()
        {
            BakalLocation = BakalRouteRules.LocRoad;
            BakalPrelude = true;
            BakalGateOpen = false;
            BakalRoomMoveTick = -1;
            BeginBakalPreludeRoom(0, new Vector2(1, 0));
            BakalArrivedTick = BakalRoomArrivedTick = TickIndex;
        }

        // ---- commander buffs ----
        public int BakalBuffTicket(int i) => BakalBuffRules.Tickets(BakalBuffTickets, i);

        public int BakalBuffReadyTick(int i) => i == 0
            ? BakalBuffReady0
            : i == 1 ? BakalBuffReady1 : i == 2 ? BakalBuffReady2 : i == 3 ? BakalBuffReady3 : BakalBuffReady4;

        void SetBakalBuffReady(int i, int t)
        {
            if (i == 0)
            {
                BakalBuffReady0 = t;
            }
            else if (i == 1)
            {
                BakalBuffReady1 = t;
            }
            else if (i == 2)
            {
                BakalBuffReady2 = t;
            }
            else if (i == 3)
            {
                BakalBuffReady3 = t;
            }
            else
            {
                BakalBuffReady4 = t;
            }
        }

        public float BakalBuffCoolLeft(int i) => Math.Max(0, Math.Max(BakalBuffReadyTick(i), BakalBuffShared) - TickIndex) * FixedStep;
        public float BakalBuffSharedLeft => Math.Max(0, BakalBuffShared - TickIndex) * FixedStep;
        public bool BakalImmuneActive => !IsNabel && TickIndex < BakalImmuneUntil;
        public bool BakalDamageActive => !IsNabel && TickIndex < BakalDamageUntil;
        public bool BakalInvincibleActive => !IsNabel && TickIndex < BakalInvincibleUntil;
        // "던전에서만 사용가능합니다": not in the camp, not during a move / cinematic
        public bool BakalInDungeon => BakalRouteEnabled ? BakalLocation != BakalRouteRules.LocCamp : !IsNabel;

        public bool BakalBuffUsable(int i)
        {
            if (IsNabel
                || Mode != EncounterMode.Fighting
                || i < 0
                || i >= BakalBuffRules.Count
                || BakalBuffTicket(i) <= 0
                || !BakalInDungeon)
            {
                return false;
            }

            if (BakalTravelBusy || IntroActive || PhaseTransitionActive || DragonCinematic)
            {
                return false;
            }

            if (TickIndex < BakalBuffShared || TickIndex < BakalBuffReadyTick(i))
            {
                return false;
            }

            if (i == BakalBuffRules.CampTeleport && !BakalRouteEnabled)
            {
                return false;
            }

            return true;
        }

        void ApplyBakalBuffCommands(System.Collections.Generic.IReadOnlyList<PlayerCommand> commands)
        {
            if (IsNabel || commands == null)
            {
                return;
            }

            for (int k = 0; k < commands.Count; k++)
            {
                var c = commands[k];

                if (c == null || c.RaidBuff <= 0)
                {
                    continue;
                }

                PlayerState p = null;

                for (int j = 0; j < Players.Count; j++)
                {
                    if (Players[j].Id == c.PlayerId)
                    {
                        p = Players[j];
                        break;
                    }
                }

                if (p == null || p.Departed)
                {
                    continue;
                }

                int i = c.RaidBuff - 1;

                if (!BakalBuffUsableBy(p.Id, i))
                {
                    continue; // 2026-12-07: party leaders only (RaidSimulation.RaidBuffs.cs)
                }

                BakalBuffTickets = BakalBuffRules.WithTickets(BakalBuffTickets, i, BakalBuffTicket(i) - 1);
                BakalBuffUses++;
                BakalBuffLastUse = i;
                BakalBuffLastUseTick = TickIndex;
                BakalBuffShared = TickIndex + BakalBuffRules.SharedCoolMs * 60 / 1000;
                SetBakalBuffReady(i, TickIndex + BakalBuffRules.CoolSeconds[i] * 60);
                Emit("BakalBuffUse", p.Position, i, p.Id);

                if (i == BakalBuffRules.AllImmune)
                {
                    BakalImmuneUntil = TickIndex + BakalBuffRules.DurationSeconds[i] * 60;
                }
                else if (i == BakalBuffRules.AddCoin)
                {
                    ReviveCharges += BakalBuffRules.AddCoinCharges;
                }
                else if (i == BakalBuffRules.AddDamage)
                {
                    BakalDamageUntil = TickIndex + BakalBuffRules.DurationSeconds[i] * 60;
                }
                else if (i == BakalBuffRules.Invincible)
                {
                    BakalInvincibleUntil = TickIndex + BakalBuffRules.DurationSeconds[i] * 60;
                }
                else if (i == BakalBuffRules.CampTeleport)
                {
                    BeginBakalCamp();
                    Emit("BakalCampReturn", Vector2.zero, 0, -1);
                    return;
                } // "파티가 작전 주둔지로 복귀하였습니다."
            }
        }

        void UpdateBakalBuffs()
        {
            if (IsNabel || !BakalInvincibleActive)
            {
                return;
            }

            float left = (BakalInvincibleUntil - TickIndex) * FixedStep;

            for (int k = 0; k < Players.Count; k++)
            {
                var p = Players[k];

                if (p.Hp > 0 && !p.Departed)
                {
                    p.Invulnerable = Math.Max(p.Invulnerable, left);
                }
            }
        }

        // dragon kill: two DIFFERENT buffs of the five, equal weights (decision 9), server RNG
        void GrantBakalDragonBuffs()
        {
            int a = (int)(NextRandom() % BakalBuffRules.Count);
            int b = (int)(NextRandom() % (BakalBuffRules.Count - 1));

            if (b >= a)
            {
                b++;
            }

            BakalBuffTickets = BakalBuffRules.WithTickets(BakalBuffTickets, a, BakalBuffTicket(a) + 1);
            BakalBuffTickets = BakalBuffRules.WithTickets(BakalBuffTickets, b, BakalBuffTicket(b) + 1);
            BakalBuffGrantA = a;
            BakalBuffGrantB = b;
            BakalBuffGrantTick = TickIndex;
            Emit("BakalBuffGrant", Boss.Position, a * 8 + b, -1);
        }

        void UpdateBakalLockNotice()
        {
            if (!BakalBossHere || !BakalHpLocked || BakalLockNoticeTick >= 0)
            {
                return;
            }

            BakalLockNoticeTick = TickIndex;
            Emit("BakalHpLock", Boss.Position, BakalLockFraction * 100f, -1);
            Boss.PatternName = "폭룡왕의 체력 잠금 · 용을 처치해야 합니다 (상황판 이동 가능)";
        }
    }
}
