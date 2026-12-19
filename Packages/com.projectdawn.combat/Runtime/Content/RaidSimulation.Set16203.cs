#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): 16203 찬란한 황금향 set equipment skills.
    //   etc/115lvability/equipmentsetpointtable/16203/epic.etc, appendage/equipment/115lv_equipment/golden_land/*.apd,
    //   passiveobject/equipmentpassiveobject/115lv_equipment/golden_land/epic/** (.obj/.act/.atk), frame times 16203/ani_detail.txt.
    //  Everything hangs on the 강화/증폭 sums of `equipment upgrade info` appendages ([etc data] 0 `upgrade`):
    //   ap 41711 all 11 slots (coat shoulder pants shoes waist amulet wrist ring support magic stone earring, cap 132),
    //   ap 41712 armour 5 (coat shoulder pants shoes waist), ap 41793 accessories 3 (amulet wrist ring), ap 41794 special 3 (support magic stone
    //   earring). Every block also needs [not my appendage] 42528, which nothing in epic.etc gives (always true).
    //   all     per 11 (11..132): ap 41796..41807 `skill data up` [all] [skill scale data] % +2 .. +24 (스킬 범위)
    //   armour  per 5 (5..60):    ap 41809/41810/41822..41829/41811/41808 physical / magical damage reduce percent 1 .. 12
    //   acc     per 3 (3..36):    [unique stat by condition] 0 `skill attack bonus rate` % 1 .. 12 (최종 데미지)
    //   special per 3 (3..36):    [unique stat by condition] 1/2/3 attack / cast / move speed + 20 .. 240 (0.1 % -> +2 .. +24 %)
    //   all >= 121 / >= 132:      [unique stat by condition] 4 `skill attack bonus rate` % 2 / 4
    //   [buff option] (buffer jobs; text <37::16203_set2200_buff_basic> "11마다 스킬 쿨타임 2% 감소 (각성기 제외, 최대 12중첩), 110 이상일 때
    //    11마다 버프력 +750 (최대 2중첩)"): all per 11 -> ap 41830..41841 [all] [cooltime] % -2 .. -24 ([int data] -1 -1 1 = awakenings
    //    excluded, as 16205 ap 41653), all >= 121 / >= 132 -> ap 41861 / 41862 `equipment buff` 750 / 1500 (버프력: not modelled, no use).
    //  실버 러시 ([simulator object damage] 162030 348400 / 10000 ms): [attack success] 1 [start cooltime on equip] 10000 [cooltime] 10000 ->
    //   [passive object] grade dummy by the all sum (< 88: 109128200, 88..109: 109128201, 110..131: 109128202, >= 132: 109128203) ->
    //   epic_grade.obj 109128110 at the "PRIORITY HIGH" enemy ([FOLLOWING TARGET]), custom action = grade:
    //    MagicCircle{A,B,B,C}_Loop01.ani (frame 0 900 ms, then 50 ms frames: frame k at 900 + 50 (k - 1) ms) creates coins at frames
    //    grade 1: 50 | grade 2: 10 30 50 | grade 3: 10 20 30 40 50 | grade 4: 5 10 .. 60 (109128111 Coin / 109132801 Coin2 / 109132800 Coin3 /
    //    109132799 Coin4), each coin.act frame 20 (Coin_00.ani 20 ms frames -> 400 ms): enemies within 150 px [APPEND HIT AT DAMAGER POS];
    //    Low_grade{,2,3,4}.atk [equipment object damage] 232300 / 85167 / 58080 / 29033 ([no element]) -> 23,230 / 25,550 / 29,040 / 34,840 %.
    //  Damage: N / 1000 x RaidPcLoadout.AttackTerm per hit (the 16208 / 16204 rule); zones SetSpellTag, SourceAction = -1 - po (no element,
    //   no [attack success] recursion).
    //  PROJECT DATA (stated, not guessed): this project's 115 armour / accessory / special pieces carry no 강화/증폭 value (only the farm weapon
    //   has a reinforcement, RaidPcLoadout.FarmEquipment; same as 샛별의 숨소리 in RaidSimulation.PieceEffects.cs) -> every sum is 0 -> the
    //   tier effects are all off and 실버 러시 is grade 1, exactly what the original does at +0. The tables below take the sums, so a later
    //   per-piece 강화/증폭 only has to fill UpgradeSum.
    //  기본값 (미확인): "PRIORITY HIGH" = the boss in the room, else the nearest mob, else the enemy just hit; the circle follows a boss target
    //   (mob targets: fixed at the spawn point).
    //  Not here (shared files; proposed diffs in the 2026-12-11 report, all 0 at sum 0): 스킬 범위 % (RaidSetEffects.TierRange) and the speeds
    //   (RaidPcLoadout speed sums) -- RaidGoldenLand.RangePercent / SpeedPercent give the values. Event: SetSilverRush (value = grade).
    public static class RaidGoldenLand
    {
        public const int Set = 16203;
        public const int All = 0, Armour = 1, Accessory = 2, Special = 3;
        public const int SilverCoolMs = 10000, CoinHitMs = 400, AllCap = 132;
        public const float CoinRangePx = 150f;
        public static readonly int[] CoinPo = { 109128111, 109132801, 109132800, 109132799 };
        public static readonly float[] CoinRate = { 232300f / 1000f, 85167f / 1000f, 58080f / 1000f, 29033f / 1000f };
        public static readonly int[][] CircleFrames =
        {
            new[] { 50 },
            new[] { 10, 30, 50 },
            new[] { 10, 20, 30, 40, 50 },
            new[] { 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60 },
        };

        // SetSkillI: 0 init, 1 silver ready tick, 2 circle start tick + 1 (0 none), 3 grade (0..3), 4 follows the boss, 5 room;
        //  SetSkillF: 0 / 1 circle position
        public const int IInit = 0, IReady = 1, IStart = 2, IGrade = 3, IBoss = 4, IRoom = 5;

        public static bool Worn(PlayerState p) => p != null && RaidPcLoadout.EffectSet(p) == Set;

        // 강화/증폭 sum of a slot group -- PROJECT DATA: no piece reinforcement exists for these slots (see the header) -> 0
        public static int UpgradeSum(PlayerState p, int group) => 0;

        public static int CircleFrameMs(int frame) => frame <= 0 ? 0 : 900 + 50 * (frame - 1);

        public static int Grade(int allSum) => allSum >= 132 ? 3 : allSum >= 110 ? 2 : allSum >= 88 ? 1 : 0;

        static int Steps(int sum, int step, int max) => Math.Min(max, Math.Max(0, sum / step));

        public static float RangePercent(int allSum) => 2f * Steps(allSum, 11, 12);

        public static float DamageReducePercent(int armourSum) => Steps(armourSum, 5, 12);

        public static float SpeedPercent(int specialSum) => 2f * Steps(specialSum, 3, 12);

        // acc 1..12 % x all-sum >= 121 (2 %) / >= 132 (4 %), each a 최종 데미지 product (Namuwiki 4.8, as RaidPcLoadout)
        public static float FinalRate(int accSum, int allSum) => (1f + Steps(accSum, 3, 12) / 100f)
            * (allSum >= 132 ? 1.04f : allSum >= 121 ? 1.02f : 1f);

        // [buff option]: buffer jobs only, non-awakening skills
        public static float BufferCooldownRate(int allSum) => 1f - 2f * Steps(allSum, 11, 12) / 100f;

        public static float BufferPower(int allSum) => allSum >= 132 ? 1500f : allSum >= 121 ? 750f : 0f;
    }

    public partial class RaidSimulation
    {
        partial void Tick16203(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            var I = p.SetSkillI;

            if (I[RaidGoldenLand.IInit] == 0)
            { // [start cooltime on equip] 10000
                I[RaidGoldenLand.IInit] = 1;
                I[RaidGoldenLand.IReady] = TickIndex + RaidSetEffects.Ticks(RaidGoldenLand.SilverCoolMs);
            }

            if (I[RaidGoldenLand.IStart] == 0)
            {
                return;
            }

            if (p.Hp <= 0f || p.Departed)
            {
                I[RaidGoldenLand.IStart] = 0;
                return;
            }

            int age = TickIndex - (I[RaidGoldenLand.IStart] - 1);
            int grade = I[RaidGoldenLand.IGrade];
            var frames = RaidGoldenLand.CircleFrames[grade];
            bool followBoss = I[RaidGoldenLand.IBoss] != 0 && Boss.Hp > 0f;
            var at = followBoss ? Boss.Position : new Vector2(p.SetSkillF[0], p.SetSkillF[1]);
            float rate = RaidGoldenLand.CoinRate[grade];

            for (int i = 0; i < frames.Length; i++)
            {
                if (age != RaidSetEffects.Ticks(RaidGoldenLand.CircleFrameMs(frames[i]) + RaidGoldenLand.CoinHitMs))
                {
                    continue;
                }

                AddZone(new AttackZone
                {
                    Center = at,
                    HalfSize = new Vector2(
                        RaidGoldenLand.CoinRangePx * RaidPcSkills.HitScale / RaidPcSkills.PxX,
                        RaidGoldenLand.CoinRangePx * RaidPcSkills.HitScale / RaidPcSkills.PxY),
                    Shape = ZoneShape.Ellipse,
                    Telegraph = 0f,
                    ActiveTime = FixedStep,
                    Recovery = 0f,
                    Damage = rate * RaidPcLoadout.AttackTerm(this, p),
                    Tag = SetSpellTag,
                    FromPlayer = true,
                    RoomId = I[RaidGoldenLand.IRoom],
                    OwnerId = p.Id,
                    SourceAction = -1 - RaidGoldenLand.CoinPo[grade],
                    HitIndex = i,
                    Skill = -1,
                    Facing = p.Facing,
                    Age = 0f
                });
            }

            if (age >= RaidSetEffects.Ticks(RaidGoldenLand.CircleFrameMs(frames[frames.Length - 1]) + RaidGoldenLand.CoinHitMs))
            {
                I[RaidGoldenLand.IStart] = 0;
            }
        }

        // 실버 러시: [attack success] 1 [cooltime] 10000
        partial void Hit16203(PlayerState p, AttackZone zone, Vector2 target)
        {
            var I = p.SetSkillI;

            if (I[RaidGoldenLand.IInit] == 0 || TickIndex < I[RaidGoldenLand.IReady])
            {
                return;
            }

            I[RaidGoldenLand.IReady] = TickIndex + RaidSetEffects.Ticks(RaidGoldenLand.SilverCoolMs);
            int grade = RaidGoldenLand.Grade(RaidGoldenLand.UpgradeSum(p, RaidGoldenLand.All));
            bool boss = p.RoomId == BossRoomId && Boss.Hp > 0f && !BossUntargetable && Boss.TransitionTime <= 0f;
            var at = target;

            if (boss)
            {
                at = Boss.Position;
            }
            else
            {
                var near = SetEnemiesNear(p, float.MaxValue);
                float best = float.MaxValue;

                foreach (var v in near)
                {
                    float d = SetDistancePx(p, v);

                    if (d < best)
                    {
                        best = d;
                        at = v;
                    }
                }
            }

            I[RaidGoldenLand.IStart] = TickIndex + 1;
            I[RaidGoldenLand.IGrade] = grade;
            I[RaidGoldenLand.IBoss] = boss ? 1 : 0;
            I[RaidGoldenLand.IRoom] = p.RoomId;
            p.SetSkillF[0] = at.x;
            p.SetSkillF[1] = at.y;
            var e = Emit2("SetSilverRush", at, grade + 1, -1);
            e.SourceId = p.Id;
            e.RoomId = p.RoomId;
        }

        // armour sum: physical / magical damage reduce percent 1 .. 12
        partial void Incoming16203(PlayerState p, ref float damage)
        {
            float pct = RaidGoldenLand.DamageReducePercent(RaidGoldenLand.UpgradeSum(p, RaidGoldenLand.Armour));

            if (pct > 0f)
            {
                damage *= 1f - pct / 100f;
            }
        }
    }

    public static partial class RaidSetSkills
    {
        static partial void Final16203(PlayerState p, ref float f)
        {
            f *= RaidGoldenLand.FinalRate(
                RaidGoldenLand.UpgradeSum(p, RaidGoldenLand.Accessory),
                RaidGoldenLand.UpgradeSum(p, RaidGoldenLand.All));
        }

        static partial void Cool16203(PlayerState p, SkillDef d, ref float r)
        {
            if (d == null || !RaidBalance.IsBuffer(p.Job) || d.Kind == SkillKind.Awakening || RaidAwakeningLink.TierOf(d) > 0)
            {
                return;
            }

            r *= RaidGoldenLand.BufferCooldownRate(RaidGoldenLand.UpgradeSum(p, RaidGoldenLand.All));
        }
    }
}
