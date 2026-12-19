#nullable disable
using System;
using System.Collections.Concurrent;
namespace DnfRaidDemo
{
    // 2026-12-02 (user: "아이템에 다 들어가 있는 스킬 쿨타임 감소 옵션 ... 적용해줘야 할듯"): the cool time options of the WORN pieces and the weapon.
    //  Data: RaidCooldownData (Tools/ImportCooldownOptions.py, top-level .equ tags only).
    //   [skill cooltime reduce] -N (all skills), [skill cooltime reduce rate] 50/85/100 P (awakening tier 1/2/3), [skill cooltime recovery] N.
    //   (1 + P/100); recovery speed adds up and divides: factor = PROD(1 + all/100) x PROD(1 + tier/100) / (1 + SUM(recovery)/100).
    //  No cap is applied (none in the data). The 115 set-point 16207 awakening cut (RaidSetEffects.SkillCooldownRate) multiplies on top.
    //  Deterministic: derived only from PcSetId / PcWeaponId (+ the skill's kind / tier); nothing is stored on the player.
    public static class RaidCooldownOptions
    {
        // 2026-12-02 PROJECT RULE (user): every character gets a flat 30 % skill cool time cut on all skills except awakenings (those keep the
        //  original cool times). Change this one constant to retune. 2026-12-11: the flat cut is OFF by default (PROJECT_DAWN_FLAT_COOLDOWN=1
        //  turns it back on); the per-item options are the cool time rule (original port, user 2026-12-11; the 서약 lines were removed the same day).
        public const float ProjectFlatReduction = 0.30f;
        public static volatile bool Flat = ReadFlat();

        static bool ReadFlat()
        {
            try
            {
                return Environment.GetEnvironmentVariable("PROJECT_DAWN_FLAT_COOLDOWN") == "1"; // 2026-12-11 default OFF (user: "아이템 옵션을 원작 이식으로"), =1 restores the flat cut
            }
            catch
            {
                return false;
            }
        } // QA / legacy exact-cooldown tests
        public const float AwakeningCap = 0.30f;
        public static readonly float ProjectFlatFactor = 1f - ProjectFlatReduction;
        public static volatile bool Enabled = ReadEnabled();

        static bool ReadEnabled()
        {
            try
            {
                return Environment.GetEnvironmentVariable("PROJECT_DAWN_COOLDOWN_OPTIONS") != "0";
            }
            catch
            {
                return true;
            }
        } // 2026-12-10 user "쿨감은 둘 다 적용": per-item options default ON together with the flat rule; =0 off; tests switch it for before / after measurements
        static readonly ConcurrentDictionary<(int, int, int, RaidPcLoadout.EquippedParts), float[]> Cache = new ConcurrentDictionary<(int, int, int, RaidPcLoadout.EquippedParts), float[]>();

        // [0] = all skills, [1..3] = awakening tier 1..3 factors
        public static float[] Factors(CharacterJob job, int set, int weapon, RaidPcLoadout.EquippedParts parts = default)
        {
            var key = ((int)job, set, weapon, parts); // 2026-12-17 + the pieces: one Individual id covers every mixed outfit
            float[] f;

            if (Cache.TryGetValue(key, out f))
            {
                return f;
            }

            f = Compute(job, set, weapon, parts);
            Cache[key] = f;
            return f;
        }

        static float[] Compute(CharacterJob job, int set, int weapon, RaidPcLoadout.EquippedParts parts)
        {
            float all = 1f, any = 1f, rec = 0f;
            float[] tier = { 1f, 1f, 1f };
            var ids = RaidPcLoadout.WornPieces(set, parts);
            ids.Add(RaidPcLoadout.ResolveWeapon(job, weapon));

            foreach (int id in ids)
            {
                float[] o;

                if (!RaidCooldownData.ById.TryGetValue(id, out o))
                {
                    continue;
                }

                all *= 1f + o[0] / 100f;
                any *= o.Length > 5 ? 1f + o[5] / 100f : 1f;
                rec += o[1];

                for (int t = 0; t < 3; t++)
                {
                    tier[t] *= 1f + o[2 + t] / 100f;
                }
            }

            //  product) for every skill, / (1 + recovery sum / 100) for non-awakening skills ([0] = the non-awakening factor)
            float div = 1f + rec / 100f;
            return new[] { all * any / div, all * tier[0] / div, all * tier[1] / div, all * tier[2] / div };
        }
        // awakening-only gear factor: just the [skill cooltime reduce rate] tier values of the worn pieces (the general reduce / recovery tags are not proven to touch awakenings -> not applied here)
        static readonly ConcurrentDictionary<(int, int, int, int, RaidPcLoadout.EquippedParts), float> TierCache = new ConcurrentDictionary<(int, int, int, int, RaidPcLoadout.EquippedParts), float>();

        public static float TierGear(CharacterJob job, int set, int weapon, int tier, RaidPcLoadout.EquippedParts parts = default)
        {
            var key = ((int)job, set, weapon, tier, parts);
            float f;

            if (TierCache.TryGetValue(key, out f))
            {
                return f;
            }

            f = 1f;
            var ids = RaidPcLoadout.WornPieces(set, parts);
            ids.Add(RaidPcLoadout.ResolveWeapon(job, weapon));

            foreach (int id in ids)
            {
                float[] o;

                if (RaidCooldownData.ById.TryGetValue(id, out o))
                {
                    f *= 1f + o[1 + tier] / 100f;                       // [skill cooltime reduce rate] tier (its engine consumer: 미확인)
                    f *= o.Length > 5 ? 1f + o[5] / 100f : 1f;
                }
            }

            TierCache[key] = f;
            return f;
        }

        // 2026-12-10 user: "쿨감은 둘 다 적용" -- the flat project cut AND the worn pieces' / weapon's own options multiply.
        //  Non-awakening skills: (1 - ProjectFlatReduction) x gear factor [0] (all-skill reduce x / recovery), floored at the original
        //  70 % cap (etc.kor.str EquipOptionDictionary 1_9 / 1_11: reduce + recovery at most 70 %). Basic attack: never.
        //  Awakenings: the original "각성기 제외" -- neither the flat cut nor the general reduce; only the gear's [skill cooltime reduce
        //  rate] tier values (TierGear), with the same cap. 2026-12-02 Nen Master / Dark Templar 1st+3rd awakenings (generated Kind
        //  Active) count as awakenings too. Switches: PROJECT_DAWN_FLAT_COOLDOWN=0 / PROJECT_DAWN_COOLDOWN_OPTIONS=0.
        public static float Factor(PlayerState p, SkillDef d)
        {
            if (p == null || d == null || d.Id == SkillId.Basic)
            {
                return 1f;
            }

            bool gear = Enabled && (p.PcSetId != 0 || p.PcWeaponId != 0);
            int at = RaidAwakeningLink.TierOf(d);

            if (at < 0 || at > 3)
            {
                at = 0;
            }

            if (d.Kind == SkillKind.Awakening || at > 0)
            {
                return !gear || at == 0 ? 1f : Math.Max(AwakeningCap, TierGear(p.Job, p.PcSetId, p.PcWeaponId, at, p.FarmGear.Parts));
            }

            // 2026-12-11 (user: "쿨감 API 기반 ... 아이템 옵션은 원작 이식"): the flat project cut is OFF by default; the worn gear's options and the
            //  reference loadout's CooldownRate (1 since the user removed the 서약 lines, 2026-12-11) multiplies -- the rule the live status follows (Neople API:
            //  magic stone 15 % + 서약 18.5 % + 22.1 % -> 쿨타임 감소 46.1, + 28.4 % -> 50.4, 15 + 18.5 -> 30.7). Awakenings: 미확인 whether the
            //  서약 lines touch them -> not applied (same as the general reduce tag).
            float f = (Flat ? ProjectFlatFactor : 1f) * (gear ? Factors(p.Job, p.PcSetId, p.PcWeaponId, p.FarmGear.Parts)[0] : 1f) * RaidReferenceLoadout.Of(p.Job).CooldownRate;
            return Math.Max(AwakeningCap, f);
        }
    }
}
