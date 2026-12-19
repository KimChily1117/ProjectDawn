#nullable disable
using System;
namespace DnfRaidDemo
{
    // USER DECISION 2026-11-20 (verbatim): "스킬 값을 원작 %로 재구성" -- every player hit is the original skill % at the level a Lv115
    //  character has, times the original attack term; the simulation's damage unit is the original damage number / 1000 (report
    //  Research/SKILL-DAMAGE-ORIGINAL-20261120.md; OriginalPerSim below). So the set options' [absolute damage] numbers enter as they are (/1000).
    //  hit = rate (original % / 100, RaidSkillRates.Generated.cs from Tools/ImportPcSkillDamage.py) x AttackTerm x the buff multipliers.
    //   item "physical attack" sources other than the weapon, 기본기 숙련 (basicattackup.skl 150 %).
    public static partial class RaidSkillRates
    {
        // Representation: one simulation damage unit = OriginalPerSim original damage points (1,000). The sim keeps float HP and the shared
        //  int mirrors (RaidContentState fighters / content events, the server's room state) far below 2^31 that way: a four-player boss is
        //  ~1e8 units instead of ~1e11 points. Every number shown to the player is unit x OriginalPerSim = the original number
        //  (DnfStats.DamageScale); set [absolute damage] values enter divided by it (exact powers of ten).
        // USER DECISION 2026-12-01 (set points absolute + per-piece 115 final damage, then "보스 HP를 목표 시간에 맞춤"): the default loadout's
        //  damage grew x511.5 (16201 x4.942 x 11 pieces x103.498). Numeric safety: float boss HP near 1e11 has a ULP of ~8,000, larger than a
        //  basic hit, and the int mirrors above would overflow -- so the UNIT moves instead of the storage: 1 sim unit = 500,000 original points
        //  (was 1,000). Sim magnitudes stay where they were (16201 x1.023), no field / codec change; displays (DnfStats.ScaledDamage, long)
        //  show unit x 500,000 = the original-scale number. Absolute [absolute damage] / caps divided by it become tiny, as in the original.
        public const float OriginalPerSim = 500000f;

        // 미확인 (user 2026-11-20: keep, not verified now): (1) the level growth of [damage] = the old [level info] column ratio L / 1 (the
        //  engine rule was not found); (2) 파워 포르테 / 사운드 오브 뮤즈 ([level info] 0) take the median per-level slope of the Muse's other
        //  actives; (3) 오버킬 피날레 stays Lv1 ([awakening maximum level] 1; a link to 헬벤터's level is not known); (4) MuseBasic = column 0.
        public static float[] AttackTotals(string key)
        {
            float[] v;
            return key != null && attackTotals.TryGetValue(key, out v) ? v : null;
        }

        // Triple Slash ([damage info] attack1 code 4 = slashes 1-4, attack2 = the 5th, one hit): every slash entry has two boxes, so a box of
        //  slashes 1-4 carries attack1 / 4 / 2; the 5th slash keeps only its first box at attack2 -> its scale on that box
        public static float TripleSlashBox
        {
            get
            {
                var t = AttackTotals("tripleslash");
                return t != null ? t[0] / 8f : 0f;
            }
        }

        public static float TripleSlashFifthScale
        {
            get
            {
                var t = AttackTotals("tripleslash");
                return t != null && t[0] > 0f ? t[1] / (t[0] / 8f) : 1f;
            }
        }
        // Berserker basic attacks. Frenzy on (a raid starts with it): frenzy.skl [damage info] basicattack1..4 (code 2 = two hits) and
        //  basicattackdash, Lv20 (its [level info] columns 19-24 do not grow: 58 / 69 / 82 / 91 at every level).
        //  Frenzy off: character/swordman/attackinfo/attack1..3.atk / dashattack.atk [damage bonus] 81 / 140 / 188 / 124 -> 1 + bonus / 100.
        public static readonly float[] PlainBasic = { 1.81f, 2.40f, 2.88f };
        public const float PlainDash = 2.24f;

        public static float FrenzyHit(int step)
        {
            var t = AttackTotals("frenzy");
            return t != null ? t[Math.Max(0, Math.Min(3, step))] / 2f : 0f;
        }

        public static float FrenzyDash
        {
            get
            {
                var t = AttackTotals("frenzy");
                return t != null ? t[4] : PlainDash;
            }
        }
        // Muse basic arrow (passiveobject/character/archer/attackinfo/feastofsound.atk: [weapon damage apply] 0, no [damage bonus] -- the %
        //  comes from native code with FeastOfSound.skl [level info]; which column is which combo step is 미확인): column 0 = 172 % per arrow.
        public const float MuseBasic = 1.72f;

        // the rate of one hit of the current basic action (0 = not a basic action of a PC job: the definition's own value)
        public static float BasicHit(PlayerState p)
        {
            if (p == null || p.ActiveSkill != SkillId.Basic)
            {
                return 0f;
            }

            if (p.Job == CharacterJob.Muse)
            {
                return MuseBasic;
            }

            if (p.Job != CharacterJob.Berserker)
            {
                return 0f;
            }

            if (p.ActionDashAttack)
            {
                return p.FrenzyTime > 0f ? FrenzyDash : PlainDash;
            }

            if (p.ActionFrenzy)
            {
                return FrenzyHit(p.BasicHitStep);
            }

            return PlainBasic[Math.Max(0, Math.Min(2, p.BasicHitStep))];
        }

        // a Muse skill: its hit groups take the attack totals in order (a group's repeats share its total); a definition with fewer groups
        //  than attacks takes the cast total over its hits
        internal static void ApplyMuse(SkillDef d)
        {
            var t = d == null ? null : AttackTotals(d.Key);

            if (t == null || d.Hits == null || d.Hits.Length == 0)
            {
                return;
            }

            if (d.Hits.Length == t.Length)
            {
                for (int i = 0; i < t.Length; i++)
                {
                    d.Hits[i].Damage = t[i] / Math.Max(1, d.Hits[i].Repeat);
                }

                return;
            }

            float total = 0f;

            foreach (var v in t)
            {
                total += v;
            }

            int n = 0;

            foreach (var h in d.Hits)
            {
                n += Math.Max(1, h.Repeat);
            }

            foreach (var h in d.Hits)
            {
                h.Damage = total / Math.Max(1, n);
            }
        }
    }
}
