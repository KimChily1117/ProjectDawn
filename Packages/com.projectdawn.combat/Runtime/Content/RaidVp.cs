#nullable disable
using System;
namespace DnfRaidDemo
{
    // v137 (user 2026-11-12: "vp라는 시스템이 있을텐데 그거에따라 스킬이 달라질거야" -> "VP까지 같이", "뮤즈도 vp!"): the PC skill VP (스킬 특성)
    //  of each skill -- 0 = not chosen (the base skill), 1 / 2 = [variation point] intension1 / intension2 of its .skl
    //  (Research/pc-skills-20261112/vp.md, Tools/Research/pc_skill_vp.py).
    //  A player's choices reach the authoritative simulation once per encounter as one Controls input with the reserved button bit
    //  ButtonVpLoadout and the packed choices in the skill value (2 bits per VP skill, in the fixed order below). Servers that do not
    //  know the bit reject that one input, and the player keeps the base skills.
    public static class RaidVp
    {
        public const int ButtonVpLoadout = 1 << 20;
        // the skills that have a [variation point] in the PC data, in a fixed order (at most 32: 2 bits each in a long)
        public static readonly SkillId[] Skills = {
   SkillId.BloodyRave, SkillId.OutrageBreak, SkillId.BloodSword, SkillId.BloodBoom, SkillId.Rage, SkillId.BloodSnatch, SkillId.FatalBlood,
   SkillId.BrutalCrusher, SkillId.RagingFury, SkillId.Bloodlust, SkillId.GoreCross, SkillId.BloodScratch, SkillId.CruelEngage,
   SkillId.MuseDaCapo, SkillId.MusePowerForte, SkillId.MuseSoundOfMuse, SkillId.MuseDropTheBeat, SkillId.MuseDazzlingScene,
   SkillId.MuseSpecialOpening, SkillId.MuseVariationOfLight, SkillId.MuseNightDream, SkillId.MuseStreetPerformance, SkillId.MuseVivid,
   SkillId.MusePoppingSpectrum, SkillId.MuseCultureShock, SkillId.TripleSlash, SkillId.MoonlightSlash, SkillId.NormalWave };
        const long JobProfile = 1L << 56;
        // 2026-12-03 Nen Master skill-tree choice: bit 55 of a job-tagged pack = learned 환영폭쇄 (#69, standing illusion) instead of 의지를 담은 넨 (#119)
        const long NenIllusionBit = 1L << 55;

        public static bool NenStanding(long v) => v > 0 && (v & JobProfile) != 0 && (v & NenIllusionBit) != 0 && ValidPack(v);

        public static void Apply(long v, PlayerState p)
        {
            Unpack(v, p.SkillVp, p.Job);
            p.NenStandingIllusion = p.Job == CharacterJob.FemaleNenMaster && NenStanding(v);
        }
        const int MaxJobSkills = 16;

        static bool IsImported(CharacterJob job) => job == CharacterJob.FemaleDarkTemplar ||
            job == CharacterJob.FemaleElementalist || job == CharacterJob.FemaleNenMaster;

        public static bool HasVp(SkillId id)
        {
            foreach (var s in Skills)
            {
                if (s == id)
                {
                    return true;
                }
            }

            var d = SkillBook.Get(id);

            if (d == null || !d.OwnerJob.HasValue || !IsImported(d.OwnerJob.Value))
            {
                return false;
            }

            foreach (var s in RaidVpEffects.JobSkills(d.OwnerJob.Value))
            {
                if (s == id)
                {
                    return true;
                }
            }

            return false;
        }

        static System.Collections.Generic.IReadOnlyList<SkillId> Layout(CharacterJob job) =>
         IsImported(job) ? RaidVpEffects.JobSkills(job) : Skills;

        public static long Pack(int[] choices, CharacterJob job = CharacterJob.Berserker, bool nenStanding = false)
        {
            var layout = Layout(job);
            long v = 0;

            for (int i = 0; i < layout.Count; i++)
            {
                int s = (int)layout[i];
                int c = choices != null && s < choices.Length ? choices[s] : 0;

                if (c > 0 && c <= 2)
                {
                    v |= (long)c << (2 * i);
                }
            }

            if (nenStanding && job == CharacterJob.FemaleNenMaster)
            {
                v |= NenIllusionBit;
            }

            return IsImported(job) && v != 0 ? v | JobProfile : v;
        }

        public static bool ValidPack(long v)
        {
            if (v < 0)
            {
                return false;
            }

            bool tagged = (v & JobProfile) != 0;
            int width = tagged ? MaxJobSkills : Skills.Length;
            var body = v & ~JobProfile;

            if (tagged)
            {
                body &= ~NenIllusionBit;
            }

            if (body >> (2 * width) != 0)
            {
                return false;
            }

            for (int i = 0; i < width; i++)
            {
                if (((body >> (2 * i)) & 3) == 3)
                {
                    return false;
                }
            }

            return true;
        }

        public static void Unpack(long v, int[] choices, CharacterJob job = CharacterJob.Berserker)
        {
            if (choices == null)
            {
                return;
            }

            Array.Clear(choices, 0, choices.Length);
            var layout = Layout(job);

            if (v == 0
                || !ValidPack(v)
                || ((v & JobProfile) != 0) != IsImported(job)
                || (v & ~JobProfile & ~NenIllusionBit) >> (2 * layout.Count) != 0)
            {
                return;
            }

            for (int i = 0; i < layout.Count; i++)
            {
                int s = (int)layout[i];

                if (s < choices.Length)
                {
                    choices[s] = (int)((v >> (2 * i)) & 3);
                }
            }
        }
    }
}
