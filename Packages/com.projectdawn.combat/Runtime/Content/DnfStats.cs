#nullable disable
using System;
namespace DnfRaidDemo
{
    // v72 (user): DNF character stats and formulas, shared by server and client. Groundwork for moving damage and the
    // Muse buffs onto stats: today the simulation keeps its balance units (authority, tests and HP stay as they are) and
    // these sheets drive presentation (damage numbers, character window) plus the buff formulas below, which mirror the
    // shape of MuseRules.DamageMultiplier so the switch can be made later without changing results.
    public struct DnfStatSheet
    {
        public int Level;
        public float Strength, Intelligence, Vitality, Spirit;
        public float PhysicalAttack, MagicalAttack, IndependentAttack;
        public float PhysicalDefense, MagicalDefense;
        public float AttackSpeed, CastSpeed, MoveSpeed;          // percent
        public float PhysicalCrit, MagicalCrit;                // percent
        public float ElementalBoost;                           // highest element
        public float DamageUp, CritDamageUp, AdditionalDamage, AllAttack, SkillAttack; // item options (fractions; SkillAttack = product)
        public float HpMax, MpMax;
        public bool Magical;
    }

    public static class DnfStats
    {
        // Display scale for HP / damage numbers (user: x1000 ~ x10000 for numeric impact). Simulation units x this.
        // x40000: ordinary skill hits land in the millions, close to the original 9,999,999 max plate (user).
        public const float NumberScale = 40000f;

        public static long Scaled(float simValue) => (long)Math.Round(Math.Max(0, simValue) * (double)NumberScale);
        // 2026-11-20 "스킬 값을 원작 %로 재구성": damage the players deal and the HP it drains (bosses, mobs, towers, shields) are in original
        //  damage points / OriginalPerSim (500,000 since 2026-12-01, was 1000), so they show x OriginalPerSim = the original number. Player HP / damage taken keep NumberScale.
        public const float DamageScale = RaidSkillRates.OriginalPerSim;

        public static long ScaledDamage(float simValue) => (long)Math.Round(Math.Max(0, simValue) * (double)DamageScale);
        // 2026-12-11 integer enemy HP (RaidHp): a boss HP number is scaled without passing through float
        public static long ScaledDamage(long simValue) => (long)Math.Round(Math.Max(0L, simValue) * (double)DamageScale);

        // Level-115 endgame-like sheets (Dawn presentation constants).
        public static DnfStatSheet For(CharacterJob job) => job == CharacterJob.Muse
         ? new DnfStatSheet
         {
             Level = 115,
             Strength = 1180,
             Intelligence = 5640,
             Vitality = 3020,
             Spirit = 6890,
             PhysicalAttack = 2410,
             MagicalAttack = 6820,
             IndependentAttack = 3650,
             PhysicalDefense = 31800,
             MagicalDefense = 36400,
             AttackSpeed = 48.6f,
             CastSpeed = 82.4f,
             MoveSpeed = 41.2f,
             PhysicalCrit = 41.5f,
             MagicalCrit = 88.2f,
             ElementalBoost = 262,
             DamageUp = .62f,
             CritDamageUp = .55f,
             AdditionalDamage = .40f,
             AllAttack = .36f,
             SkillAttack = 1.9f,
             Magical = true
         }
         : new DnfStatSheet
         {
             Level = 115,
             Strength = 6150,
             Intelligence = 1240,
             Vitality = 3480,
             Spirit = 1310,
             PhysicalAttack = 7240,
             MagicalAttack = 2050,
             IndependentAttack = 4280,
             PhysicalDefense = 38200,
             MagicalDefense = 29900,
             AttackSpeed = 71.3f,
             CastSpeed = 54.0f,
             MoveSpeed = 46.8f,
             PhysicalCrit = 97.0f,
             MagicalCrit = 38.4f,
             ElementalBoost = 288,
             DamageUp = .78f,
             CritDamageUp = .66f,
             AdditionalDamage = .52f,
             AllAttack = .44f,
             SkillAttack = 2.35f,
             Magical = false
         };

        public static DnfStatSheet WithHp(DnfStatSheet s)
        {
            s.HpMax = HpMax(s);
            s.MpMax = MpMax(s);
            return s;
        }

        // DNF-style pools: base by level + stat contribution (vitality -> HP, spirit -> MP).
        public static float HpMax(DnfStatSheet s) => s.Level * 2000f + s.Vitality * 180f;

        public static float MpMax(DnfStatSheet s) => s.Level * 450f + s.Spirit * 32f;

        public static float MainStat(DnfStatSheet s) => s.Magical ? s.Intelligence : s.Strength;

        // 방어율: def / (def + 200 x level)
        public static float DefenseRate(float defense, int level) => defense / (defense + 200f * Math.Max(1, level));

        // Damage multiplier on a 100% skill hit: 독립공격력 x (1+주스탯/250) x 옵션곱 x (1.05+속강 x .0045) x 크리
        public static double HitMultiplier(DnfStatSheet s, bool crit, float targetDefenseRate = .14f) =>
         s.IndependentAttack * (1 + MainStat(s) / 250.0) * (1 + s.DamageUp) * (1 + s.CritDamageUp) * (1 + s.AdditionalDamage) * (1 + s.AllAttack) * s.SkillAttack
         * (1.05 + s.ElementalBoost * .0045) * (1 - targetDefenseRate) * (crit ? 1.5 : 1);

        public static float CritChance(DnfStatSheet s) => Math.Min(100, s.Magical ? s.MagicalCrit : s.PhysicalCrit);

        // ---- Buffer formulas (Muse), prepared for the switch from fixed bonuses to stats ----
        // Stat buff gain grows with the buffer's spirit (and intelligence for this job): base x (1 + spirit/665).
        public static float BuffStatGain(
            float baseGain,
            DnfStatSheet buffer) => baseGain * (1 + (buffer.Spirit + buffer.Intelligence * .5f) / 665f);

        // Attack buff gain: base x (1 + spirit/2200).
        public static float BuffAttackGain(float baseGain, DnfStatSheet buffer) => baseGain * (1 + buffer.Spirit / 2200f);

        // Damage factor a stat/attack buff gives the target: (1 + stat/(250+mainStat)) x (1 + attack/attackStat).
        public static float BuffDamageFactor(float statGain, float attackGain, DnfStatSheet target) =>
         (1 + statGain / (250f + MainStat(target))) * (1 + attackGain / Math.Max(
             1f,
             target.Magical ? target.MagicalAttack : target.PhysicalAttack));
    }
}
