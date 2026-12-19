#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-20 (Research/SOLO-BUFF-RAIDBUFF-20261120.md). Three things, all server-authoritative and deterministic (TickIndex, sim state only):
    //
    // 1. "장기전 구제 드론" -- USER DECISION B (a project addition; values from the original prototype T20 appendage):
    //    when a Nabel boss form (stage x phase) has been fought for 60 s, one drone (the raid's own TeanaEngineerBot 109017374 art, room-mob HP)
    //    appears between the first living player and the boss. Killing it gives the whole party +65 % damage for 50 s
    //    (theprototype proc.act T20 B26: APPENDAGE 50000 ms EQUIPMENT PHYSICAL / MAGICAL ATTACK RATE 65, [SAME TYPE DELETE]) -- refresh only,
    //    and with T20's own +30 % the larger one counts (SAME TYPE DELETE: one appendage of the type at a time), never the product. The next drone
    //    comes 30 s after the buff ends, at most 2 per form. Visual / sound: raid_buff buff_add_damage (GuardianElecAura*, NABEL_BUFF_GUARDIAN_*).
    //    Bakal is unchanged (user decision E) -- the drone exists only in the Nabel raid.
    //
    // 2. Raid buffs, the backtick + 1..5 window (ORIGINAL data, Research/raid-buff-20261120/README.md):
    //      key Type            name            duration  max  start  recharge timer  effect
    //      1   Interfere       꿈의 간섭        60000     2    1      300 s (210/1000) enter another party's dungeon. One party here (user
    //                                                                                 2026-11-20 "간섭도 만들어서 테스트해볼수있게"): for 60 s the
    //                                                                                 board teleports from inside the field too (project mapping)
    //      2   Restore         조력자의 지원    0         2    1      900 s (211/1001) coins + revive skill refilled -> ReviveCharges back to 3 (usable any time)
    //      3   AddDamage       수호자의 염원    40000     2    0      900 s (212/1002) party damage x 1.20 (INT 120)
    //      4   Invincible      안개신의 보호    10000     2    1      600 s (213/1003) party invincible
    //      5   ClearNightmare  구원의 손길      1600      1    1      600 s (214/1004) leave the nightmare at once + teleport -> user 2026-11-20:
    //                                                                                 to the base camp with no retreat penalty, board open
    //    The script starts each recharge timer once at the raid start ([IS NOT MAX BUFF STACK] + [CHECK TIMER END] -> ADD BUFF USABLE COUNT 1);
    //    read literally: one charge per buff when its timer has ended and the stack is below max (whether the timer re-arms: 미확인).
    //    Who may press it is not in the data (미확인); 2026-12-07 user rule: party leaders only (IsPartyLeader below). Charges are raid-wide.
    //    Several damage-rate buffs (drone 1.65, T20 1.3, AddDamage 1.2): the largest counts (stacking of AddDamage with the others: 미확인).
    //
    // 3. Nightmare (악몽) after a retreat (ORIGINAL rule, etc/nabelnightmare.cos 2364709 + help text nabel_help_normal_5):
    //    "우측에 존재하는 몬스터 처치 시 체류 시간이 감소합니다." -- the project's retreat penalty (the user's 10 / 35 / 45 s board lock) is the
    //    stay; after a retreat the camp holds the nightmare monster 안개신의 무의식 (nightmare/subconsciousness.mob 109017367, attack x0,
    //    HP MAX x1500 = 60 x the TeanaEngineerBot's x25 -> 60 x RoomMobHp). [sub time per hp] 9000..1000 -> 15 each, 0 -> 300: every 10 % of its
    //    HP taken cuts the stay by 15 s, the kill by 300 s. The source has one per nightmare map (100012449 / 100012450); the camp is one room,
    //    so one stands there (spawn pos 746 305). Its stay's starting length in the original is server side (미확인); the project keeps the
    //    user's lock lengths.
    public static class ReliefDroneRules
    {
        public const int StartTicks = 60 * 60, BuffTicks = 50 * 60, RespawnTicks = 30 * 60, MaxPerForm = 2, BodyTicks = 90;
        public const float Rate = 1.65f;
    }

    public static class RaidBuffRules
    {
        public const int Interfere = 0, Restore = 1, AddDamage = 2, Invincible = 3, ClearNightmare = 4, Count = 5;
        public static readonly int[] MaxStack = { 2, 2, 2, 2, 1 },
            StartStack = { 1, 1, 0, 1, 1 },
            RechargeSeconds = { 300, 900, 900, 600, 600 },
            DurationMs =
        {
            60000,
            0,
            40000,
            10000,
            1600
        };
        public const float AddDamageRate = 1.2f;
        public const int RestoreReviveCharges = 3;
        // String/Etc.kor.str AG_Raid_Buff_<Type> / _Explain (n_string 4)
        public static readonly string[] Names = { "꿈의 간섭", "조력자의 지원", "수호자의 염원", "안개신의 보호", "구원의 손길" };
        public static readonly string[] Explain =
        {
            "60초간 다른 파티가 입장한 던전에\n진입 가능해집니다.",
            "코인과 부활 스킬 횟수가 충전됩니다.",
            "40초간 파티 데미지가 20% 증가합니다.",
            "10초간 파티가 무적상태가 됩니다.",
            "즉시 악몽 던전으로 이동하고\n순간이동을 사용할 수 있습니다."
        };
        // String/PassiveObject.kor.str ArtificialGod_*_1 (the notice when it starts)
        public static readonly string[] Notice =
        {
            "다른 파티의 꿈속을 간섭할 수 있게 됩니다.",
            "코인 사용과 부활 스킬이 보급됩니다.",
            "수호자의 염원이 발현되어 40초간 공격력이 20% 증가합니다.",
            "10초간 안개신의 보호로 무적 상태가 됩니다.",
            "악몽에서 깨어납니다."
        };

        public static int Stack(int packed, int i) => (packed >> (i * 4)) & 15;

        public static int WithStack(int packed, int i, int v) => (packed & ~(15 << (i * 4))) | ((Math.Max(0, Math.Min(15, v))) << (i * 4));

        public static int StartPacked()
        {
            int p = 0;

            for (int i = 0; i < Count; i++)
            {
                p = WithStack(p, i, StartStack[i]);
            }

            return p;
        }
    }

    public static class NightmareRules
    {
        public const int HpRatio = 1500 / 25;
        public const float StepSeconds = 15f, KillSeconds = 300f;
        public const int Steps = 9;
        public const float SpawnPx = 746f, SpawnPy = 305f;
    }

    public partial class RaidSimulation
    {
        // raidDifficulty 2 mapping (user decision A): a 1-player entry is the original Single difficulty; party-size scaling uses the players
        //  still in the raid (not departed)
        public bool RaidSingle => BattlePartySize == 1; // 2026-12-06 == Players.Count==1 for one party
        public int ActivePartyCount
        {
            get
            {
                int n = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].Departed)
                    {
                        n++;
                    }
                }

                return n;
            }
        }
        public const int MobNightmare = 40; // corridor-mob variant (>= 30: elite rules -- super armor, no pull)

        // ---- state (scalars only: MemberwiseClone copies them; checkpointed) ----
        public int ReliefFormKey = -1, ReliefFormTicks, ReliefSpawns, ReliefNextSpawnTick, ReliefBuffUntilTick, ReliefKills, ReliefTotalSpawns;
        public int RaidBuffStacks = RaidBuffRules.StartPacked(),
            RaidBuffRecharged,
            RaidBuffStartTick = -1,
            RaidBuffDamageUntilTick,
            RaidBuffInvincibleUntilTick,
            RaidBuffUses,
            RaidBuffInterfereUntilTick,
            RaidBuffGrants,
            RaidBuffLastGrant = -1;
        public bool RaidBuffInterfereActive => IsNabel && TickIndex < RaidBuffInterfereUntilTick;

        public bool ReliefBuffActive => IsNabel && TickIndex < ReliefBuffUntilTick;
        public bool RaidBuffDamageActive => IsNabel && TickIndex < RaidBuffDamageUntilTick;
        public bool RaidBuffInvincibleActive => IsNabel && TickIndex < RaidBuffInvincibleUntilTick;

        // the one attack-rate appendage that counts (see the header): T20 (+30 %), the drone (+65 %), 수호자의 염원 (+20 %)
        public float AttackRateBuff(PlayerState p)
        {
            float r = ProtoTcAttackRate(p);

            if (ReliefBuffActive)
            {
                r = Math.Max(r, ReliefDroneRules.Rate);
            }

            if (RaidBuffDamageActive)
            {
                r = Math.Max(r, RaidBuffRules.AddDamageRate);
            }

            if (BakalDamageActive)
            {
                r = Math.Max(r, BakalBuffRules.AddDamageRate);
            }

            return r;
        } // 2026-11-20 Bakal 비장의 한발 +20 %
        public int RaidBuffStack(int i) => RaidBuffRules.Stack(RaidBuffStacks, i);

        public int RaidBuffUseCount(int i) => RaidBuffRules.Stack(RaidBuffUses, i);

        // seconds until buff i's one recharge (-1: done / none)
        public float RaidBuffRechargeLeft(int i) => RaidBuffStartTick < 0 || (RaidBuffRecharged & (1 << i)) != 0
            ? -1
            : Math.Max(0, (RaidBuffStartTick + RaidBuffRules.RechargeSeconds[i] * 60 - TickIndex) * FixedStep);

        // 2026-12-07 user rule ("공격대 스킬은 파티장만 사용 가능"; 12p: each party's own leader, user-confirmed): the Nabel raid buffs and the Bakal
        //  commander buffs are pressed by a party leader only. Leader = the lowest seat of the slot's own party still in the raid (not departed,
        //  not disconnected; a seat away in another party's room (SeatAwayMask, marked Departed here) keeps it) -- the BakalPartyLeader rule per party (one party: the same seat). Server-authoritative (ApplyRaidBuffCommands /
        //  ApplyBakalBuffCommands drop other seats' presses); the client greys the buttons with the original disabled art. No refusal message:
        //  none was found in the original strings for these buffs (NOT FOUND).
        public int PartyLeaderOf(int slot)
        {
            int party = PartyOfSlot(slot), best = -1;

            for (int k = 0; k < Players.Count; k++)
            {
                var q = Players[k];
                bool away = q.Id >= 0 && q.Id < 31 && (SeatAwayMask >> q.Id & 1) != 0;

                if (q.Disconnected || q.Departed && !away || PartyOfSlot(q.Id) != party)
                {
                    continue;
                }

                if (best < 0 || q.Id < best)
                {
                    best = q.Id;
                }
            }

            return best;
        }

        public bool IsPartyLeader(int slot) => slot >= 0 && PartyLeaderOf(slot) == slot;

        public bool RaidBuffUsableBy(int slot, int i) => IsPartyLeader(slot) && RaidBuffUsable(i);

        public bool BakalBuffUsableBy(int slot, int i) => IsPartyLeader(slot) && BakalBuffUsable(i);

        public bool RaidBuffUsable(int i)
        {
            if (!IsNabel || Mode != EncounterMode.Fighting || i < 0 || i >= RaidBuffRules.Count || RaidBuffStack(i) <= 0)
            {
                return false;
            }

            if (i == RaidBuffRules.ClearNightmare)
            {
                return NabelRetreatLocked || (!NabelInCamp && !NabelTransition && !NabelPhaseTransitionActive);
            }

            return true;
        }

        void ResetRaidBuffs()
        {
            RaidBuffStacks = RaidBuffRules.StartPacked();
            RaidBuffRecharged = 0;
            RaidBuffStartTick = IsNabel ? TickIndex : -1;
            RaidBuffDamageUntilTick = RaidBuffInvincibleUntilTick = RaidBuffUses = RaidBuffInterfereUntilTick = RaidBuffGrants = 0;
            RaidBuffLastGrant = -1;
            ReliefFormKey = -1;
            ReliefFormTicks = ReliefSpawns = ReliefNextSpawnTick = ReliefBuffUntilTick = ReliefKills = ReliefTotalSpawns = 0;
        }

        void ApplyRaidBuffCommands(System.Collections.Generic.IReadOnlyList<PlayerCommand> commands)
        {
            if (!IsNabel || commands == null)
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

                var p = Players.Find(q => q.Id == c.PlayerId);

                if (p == null || p.Departed)
                {
                    continue;
                }

                int i = c.RaidBuff - 1;

                if (!RaidBuffUsableBy(p.Id, i))
                {
                    continue; // 2026-12-07: party leaders only
                }

                RaidBuffStacks = RaidBuffRules.WithStack(RaidBuffStacks, i, RaidBuffStack(i) - 1);
                RaidBuffUses = RaidBuffRules.WithStack(RaidBuffUses, i, RaidBuffUseCount(i) + 1);

                if (i == RaidBuffRules.Restore)
                {
                    ReviveCharges = Math.Max(ReviveCharges, RaidBuffRules.RestoreReviveCharges);
                }
                else if (i == RaidBuffRules.AddDamage)
                {
                    RaidBuffDamageUntilTick = TickIndex + RaidBuffRules.DurationMs[i] * 60 / 1000;
                }
                else if (i == RaidBuffRules.Invincible)
                {
                    RaidBuffInvincibleUntilTick = TickIndex + RaidBuffRules.DurationMs[i] * 60 / 1000;
                }
                else if (i == RaidBuffRules.Interfere)
                {
                    RaidBuffInterfereUntilTick = TickIndex + RaidBuffRules.DurationMs[i] * 60 / 1000;
                }
                else if (i == RaidBuffRules.ClearNightmare)
                {
                    RemoveNightmareMobs();

                    if (!NabelInCamp)
                    {
                        BeginNabelCamp();
                    }

                    NabelRetreatLockUntil = TickIndex;
                } // to the camp without a penalty, board open
                Emit("RaidBuffUse", p.Position, i, p.Id);
            }
        }

        void UpdateRaidBuffs()
        {
            if (!IsNabel)
            {
                return;
            }

            if (RaidBuffStartTick < 0)
            {
                RaidBuffStartTick = TickIndex;
            }

            // QA only (default off): PROJECT_DAWN_QA_TIME_LEFT=<s> starts the raid with that much of its time limit left (to show the timer's red state)
            if (QaTimeLeft > 0 && Elapsed <= 10f && Elapsed < TimeLimit - QaTimeLeft)
            {
                Elapsed = TimeLimit - QaTimeLeft; // (first combat tick; a QA start enters through transitions that skip this pass)
            }

            for (int i = 0; i < RaidBuffRules.Count; i++)
            {
                if ((RaidBuffRecharged & (1 << i)) != 0
                    || TickIndex < RaidBuffStartTick + RaidBuffRules.RechargeSeconds[i] * 60
                    || RaidBuffStack(i) >= RaidBuffRules.MaxStack[i])
                {
                    continue;
                }

                RaidBuffRecharged |= 1 << i;
                RaidBuffStacks = RaidBuffRules.WithStack(RaidBuffStacks, i, RaidBuffStack(i) + 1);
                Emit("RaidBuffCharge", Vector2.zero, i, -1);
            }

            if (RaidBuffInvincibleActive)
            {
                float left = (RaidBuffInvincibleUntilTick - TickIndex) * FixedStep;

                for (int k = 0; k < Players.Count; k++)
                {
                    var p = Players[k];

                    if (p.Hp > 0 && !p.Departed)
                    {
                        p.Invulnerable = Math.Max(p.Invulnerable, left);
                    }
                }
            }

            UpdateNabelNightmareRoom();
            UpdateReliefDrone();
        }

        // 2026-11-20 USER DECISION ("버프는 랜덤으로 지금 가지고있는거 다 제공해주면좋겠어 / 1,2,3,4,5 버프 다 써보고싶긴함"; project rule, the
        //  original charges by timers only): every named kill (Anima, Eldir; Nabel's ends the raid) grants one of six at random (server RNG):
        //  0..4 = one charge of raid buff 1..5 (capped at its data max), 5 = 파티 회복 (the field reward: full HP / MP of the living).
        //  QA: PROJECT_DAWN_QA_NAMED_BUFF=1..6 forces that grant (server only, default off).
        public const int NamedGrantCount = 6, NamedGrantHeal = 5;
        public static readonly int QaNamedBuff = ReadQaNamedBuff();
        public static readonly float QaTimeLeft = ReadQaTimeLeft();

        static float ReadQaTimeLeft()
        {
            try
            {
                return float.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_TIME_LEFT"), out float v) && v > 0 ? v : 0f;
            }
            catch
            {
                return 0f;
            }
        }

        static int ReadQaNamedBuff()
        {
            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_NAMED_BUFF");
                return int.TryParse(v, out int n) && n >= 1 && n <= NamedGrantCount ? n - 1 : -1;
            }
            catch
            {
                return -1;
            }
        }

        void GrantNamedRaidBuff()
        {
            if (!IsNabel)
            {
                return;
            }

            int pick = QaNamedBuff >= 0 ? QaNamedBuff : (int)(NextRandom() % NamedGrantCount);

            if (pick < RaidBuffRules.Count)
            {
                RaidBuffStacks = RaidBuffRules.WithStack(
                    RaidBuffStacks,
                    pick,
                    Math.Min(RaidBuffRules.MaxStack[pick], RaidBuffStack(pick) + 1));
                CountOwnRaidBuffGrant(pick);
            } // 2026-12-06 raid-wide (RaidSimulation.Interfere.cs)
            else
            {
                foreach (var p in Players)
                {
                    if (p.Hp > 0 && !p.Departed)
                    {
                        p.Hp = p.MaxHp;
                        p.Mp = p.MaxMp;
                    }
                }
            }

            RaidBuffGrants++;
            RaidBuffLastGrant = pick;
            Emit("RaidBuffGrant", Boss.Position, pick, -1);
        }

        // ---- relief drone ----
        bool ReliefFormFighting => IsNabel
            && Mode == EncounterMode.Fighting
            && !NabelCorridor
            && !NabelInCamp
            && !NabelTransition
            && !NabelPhaseTransitionActive
            && Boss.Hp > 0;

        NabelObjective ReliefDrone()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Kind == NabelObjectiveKind.ReliefDrone && o.Active)
                {
                    return o;
                }
            }

            return null;
        }

        void UpdateReliefDrone()
        {
            int key = ReliefFormFighting ? NabelStage * 10 + NabelBossPhase : -1;

            if (key != ReliefFormKey)
            {
                if (key >= 0 || !IsNabel || NabelCorridor || NabelInCamp)
                { // a new form (or the fight ended): the counters restart, an old drone leaves
                    EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.ReliefDrone);
                    ReliefFormTicks = ReliefSpawns = 0;
                    ReliefFormKey = key;
                }
            }

            for (int i = EldirObjects.Count - 1; i >= 0; i--)
            {
                var o = EldirObjects[i];

                if (o.Kind == NabelObjectiveKind.ReliefDrone && !o.Active && TickIndex - o.StateStartTick > ReliefDroneRules.BodyTicks)
                {
                    EldirObjects.RemoveAt(i);
                }
            }

            if (key < 0)
            {
                return;
            }

            ReliefFormTicks++;

            if (ReliefFormTicks < ReliefDroneRules.StartTicks
                || ReliefSpawns >= ReliefDroneRules.MaxPerForm
                || TickIndex < ReliefNextSpawnTick
                || ReliefBuffActive
                || ReliefDrone() != null)
            {
                return;
            }

            PlayerState anchor = null;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoomId)
                {
                    anchor = p;
                    break;
                }
            }

            if (anchor == null)
            {
                return;
            }

            var toBoss = Boss.Position - anchor.Position;
            float len = toBoss.magnitude;
            var at = len > .01f ? anchor.Position + toBoss * (Math.Min(1.4f, len * .5f) / len) : anchor.Position + new Vector2(1.4f, 0);
            var d = new NabelObjective
            {
                Id = EldirNextId++,
                Kind = NabelObjectiveKind.ReliefDrone,
                Position = at,
                Anchor = at,
                Destination = at,
                OwnerId = -1,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex,
                RoomId = BossRoomId,
                Variant = MobBot,
                Hp = RoomMobHp,
                MaxHp = RoomMobHp,
                Direction = toBoss.x < 0 ? -1 : 1
            };
            EldirObjects.Add(d);
            ReliefSpawns++;
            ReliefTotalSpawns++;
            Emit("ReliefDroneSpawn", at, ReliefSpawns, -1);
        }

        bool ReliefDroneReached(AttackZone box)
        {
            var d = ReliefDrone();
            return d != null && d.RoomId == box.RoomId && Intersects(box, d.Position, NabelMobHalf(MobBot));
        }

        void DamageReliefDrone(AttackZone zone)
        {
            var o = ReliefDrone();

            if (o == null || zone.RoomId != o.RoomId || HasHit(zone, -1000 - o.Id) || !Intersects(zone, o.Position, NabelMobHalf(MobBot)))
            {
                return;
            }

            float dealt = RaidHp.Hit(PartyAdjustedDamage(zone.Damage, Players.Find(p => p.Id == zone.OwnerId), zone)); // 2026-12-11 one rounded hit
            MarkHit(zone, -1000 - o.Id);
            SetOnDamageDealt(zone, Mathf.Min(o.Hp, dealt));
            o.Hp = Mathf.Max(0, o.Hp - dealt);

            if (zone.FromPlayer)
            {
                VpOnContact(zone, -1000 - o.Id);
                SetOnAttackSuccess(zone, o.Position);
            }

            o.State = 2;
            o.StateStartTick = TickIndex; // hit flash
            Emit("ReliefDroneHit", o.Position, dealt, zone.OwnerId);
            {
                var hitEv = Events[Events.Count - 1];
                hitEv.SourceId = zone.OwnerId;
                hitEv.Skill = zone.Skill;
                hitEv.SourceAction = zone.SourceAction;
                hitEv.HitIndex = zone.HitIndex;
                hitEv.Facing = zone.Facing;
                hitEv.FeedbackKey = $"relief/{o.Id}/{zone.OwnerId}/{zone.SourceAction}/{zone.HitIndex}";
            }

            if (o.Hp > 0)
            {
                return;
            }

            o.Active = false;
            o.State = MobDead;
            o.StateStartTick = TickIndex;
            ReliefKills++;
            ReliefBuffUntilTick = TickIndex + ReliefDroneRules.BuffTicks; // refresh only
            ReliefNextSpawnTick = ReliefBuffUntilTick + ReliefDroneRules.RespawnTicks;
            Emit("ReliefDroneDown", o.Position, o.Id, zone.OwnerId);
            Emit("ReliefBuffStart", Boss.Position, ReliefDroneRules.BuffTicks / 60, -1);
        }

        // ---- nightmare (after a retreat) ----
        void SpawnNightmareMob()
        {
            var at = NabelFieldToWorld(NightmareRules.SpawnPx, NightmareRules.SpawnPy);
            float hp = RoomMobHp * NightmareRules.HpRatio;
            NabelObjectives.Add(new NabelObjective
            {
                Id = NabelObjectives.Count + 1,
                Kind = NabelObjectiveKind.CorridorMob,
                OwnerId = -1,
                Position = at,
                Anchor = at,
                Destination = at,
                Required = 1,
                Hp = hp,
                MaxHp = hp,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex,
                NextActionTick = int.MaxValue,
                Variant = MobNightmare,
                Direction = -1,
                RoomId = BossRoomId,
                Counter = 0
            });
            Emit("NightmareSpawn", at, NabelRetreatLockSeconds, -1);
        }
        // 2026-11-20 round 2 (user: "후퇴 후에 베이스캠프는 악몽을 처치할수있는 새로운 방이 생겨야함 카운트 끝나면 초기베이스캠프방으로 이동"): the
        //  retreat lands in the original nightmare room (dungeon/nightmare.dgn 100004097, map 100012449 -- client art NabelArena/nightmare_room from
        //  Tools/ComposeNabelNightmareRoom.py) with the nightmare monster; the party fights there; when the count ends it moves to the base camp.
        public bool NabelInNightmare => IsNabel && NabelLocation == NabelNightmareRoom;

        void BeginNabelNightmareRoom()
        {
            NabelLocation = NabelNightmareRoom;

            foreach (var p in Players)
            {
                p.Position = new Vector2(-5 + p.Id * 1.2f, -.6f);
                p.Facing = 1;
            }

            Boss.PatternName = "악몽 · 우측의 몬스터를 처치하면 체류 시간이 줄어듭니다";
            SpawnNightmareMob();
            Emit("NabelNightmareRoom", Vector2.zero, NabelRetreatLockSeconds, -1);
        }

        void UpdateNabelNightmareRoom()
        {
            if (NabelInNightmare && !NabelRetreatLocked)
            {
                RemoveNightmareMobs();
                BeginNabelCamp();
            }
        }

        void RemoveNightmareMobs() => NabelObjectives.RemoveAll(o => o.Kind == NabelObjectiveKind.CorridorMob && o.Variant == MobNightmare);

        // called after a hit took HP from a nightmare mob
        void NightmareDamaged(NabelObjective o, int ownerId)
        {
            int steps = o.Hp <= 0
                ? NightmareRules.Steps
                : Math.Min(NightmareRules.Steps, (int)Math.Floor((1f - o.Hp / Math.Max(1f, o.MaxHp)) * 10f));
            float cut = 0;

            if (steps > o.Counter)
            {
                cut += (steps - o.Counter) * NightmareRules.StepSeconds;
                o.Counter = steps;
            }

            if (o.Hp <= 0)
            {
                cut += NightmareRules.KillSeconds;
            }

            if (cut <= 0)
            {
                return;
            }

            if (NabelRetreatLockUntil > TickIndex)
            {
                NabelRetreatLockUntil = Math.Max(TickIndex, NabelRetreatLockUntil - (int)Math.Round(cut * 60));
            }

            Emit("NightmareStayCut", o.Position, cut, ownerId);
        }
    }
}
