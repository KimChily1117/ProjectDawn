#nullable disable
using System;
using System.Collections.Concurrent;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    // 2026-12-02 (user: "아포칼립스 류 (3각 1각) 링크해서 쿨타임 공유하고, 1각은 따로 돌고 3각은 따로 돌도록"): the original 3rd ("진(眞)") awakening cool time link.
    //  [explain] (ExtreamBlood, FinaleSpecialStory, MoonLightDance, Alcatraz, ... 82 explains carry the 링크 lines) ends with
    //   "[진(眞) 각성기] 진(眞) 각성기 시전 시, 링크한 스킬의 쿨타임이 함께 적용됩니다. / 링크한 스킬이 쿨타임인 경우, 진(眞) 각성기를 사용할 수 없습니다."
    //  i.e. casting the 3rd awakening puts the LINKED awakening on its own cool time too, and while the linked awakening is cooling down the 3rd cannot be
    //  cast. Each skill keeps its own timer (1st 50..160 s, 3rd 270 s). The .skl files carry no link tag (the link is engine / character data); the choice
    //  (1st or 2nd awakening) is not stored in the data -- the user chose the 1st awakening (2026-12-02). The Muse (Finale <-> On the Stage) has had the same
    //  rule since v208 in RaidSimulation.MusePerformance.cs and is left on that path.
    public static class RaidAwakeningLink
    {
        static readonly ConcurrentDictionary<int, SkillDef> Cache = new ConcurrentDictionary<int, SkillDef>();
        //  defs mostly carry Kind Active + Tier 0, so the tier comes from the job's list index (same lists as RaidAwakeningInvincible); Berserker uses its Tier.
        static readonly int[][] Lists =
        {
            null,
            null,
            new[] { 74, 104, 150 },
            new[] { 74, 70, 391 },
            new[] { 67, 26, 121 }
        }; // by CharacterJob: DT / Elementalist / Nen = 1st / 2nd / 3rd
        public static int TierOf(SkillDef d)
        {
            if (d == null)
            {
                return 0;
            }

            if (d.OwnerJob.HasValue)
            {
                int j = (int)d.OwnerJob.Value;

                if (j >= 0 && j < Lists.Length && Lists[j] != null)
                {
                    int k = Array.IndexOf(Lists[j], d.SourceListIndex);
                    return k >= 0 ? k + 1 : 0;
                }
            }

            return d.Kind == SkillKind.Awakening ? d.Tier : 0;
        }

        public static bool IsThird(SkillDef d) => d != null
            && (d.Id == SkillId.MuseFinale || TierOf(d) == 3 && d.OwnerJob != CharacterJob.Muse);

        // the 1st awakening a job's 3rd awakening is linked to (Muse: FINALE <-> On the Stage, v208)
        public static SkillDef First(CharacterJob job)
        {
            if (job == CharacterJob.Muse)
            {
                return SkillBook.Get(SkillId.MuseOnTheStage);
            }

            SkillDef r;

            if (Cache.TryGetValue((int)job, out r))
            {
                return r;
            }

            foreach (var d in SkillBook.SkillsForJob(job))
            {
                if (d != null && TierOf(d) == 1 && SkillBook.CanUse(job, d.Id))
                {
                    r = d;
                    break;
                }
            }

            Cache[(int)job] = r;
            return r;
        }

        public static SkillDef Linked(PlayerState p, SkillDef d) => p != null && IsThird(d) ? First(p.Job) : null;

        // 2026-12-02 r2: the wait the UI shows for a 3rd awakening = its own timer, or the linked 1st awakening's remaining time if that is longer (the cast is refused meanwhile)
        public static float WaitLeft(PlayerState p, SkillDef d)
        {
            if (p == null || d == null)
            {
                return 0f;
            }

            float own = p.Cooldowns[(int)d.Id];
            var f = Linked(p, d);
            return f == null ? own : Math.Max(own, p.Cooldowns[(int)f.Id]);
        }
    }

    public partial class RaidSimulation
    {
        // true while the 3rd awakening's linked 1st awakening is cooling down (the cast is refused)
        bool AwakeningLinkBlocked(PlayerState p, SkillDef d)
        {
            if (!RaidAwakeningLink.IsThird(d))
            {
                return false;
            }

            var first = RaidAwakeningLink.First(p.Job);
            return first != null && p.Cooldowns[(int)first.Id] > 0f;
        }

        // 2026-12-02 r2 (user: "3각을 쓰면 1각 쿨은 1각 사용한 것처럼 쿨이 돌아서 3각 쓰고 1각 그 사이에 쓰고 3각 쓸 수 있도록"): casting the 3rd awakening puts the 1st
        //  awakening on ITS OWN cool time (as if the 1st had been cast; the 1st's cool time reduction applies). The 1st cast touches nothing else; the 3rd keeps its own
        //  timer, so 3rd -> 1st -> 3rd works as soon as the 3rd's own timer is done and the 1st is not cooling at that moment. Muse: RaidSimulation.MusePerformance.cs, same rule.
        internal void ApplyAwakeningLink(PlayerState p, SkillDef d)
        {
            if (p != null && d != null && d.Id == SkillId.MuseOnTheStage)
            {
                p.Muse.StageCdTrimmed = 0f; // a new cool time cycle of On the Stage: the 25 s trim cap starts again
            }

            if (p == null || d == null || !RaidAwakeningLink.IsThird(d))
            {
                return;
            }

            var first = RaidAwakeningLink.First(p.Job);

            if (first == null)
            {
                return;
            }

            float cd = first.Cooldown * RaidSetEffects.SkillCooldownRate(p, first);

            if (cd > p.Cooldowns[(int)first.Id] && first.Id == SkillId.MuseOnTheStage)
            {
                p.Muse.StageCdTrimmed = 0f; // FINALE starts the linked On the Stage cycle as if it had been cast
            }

            p.Cooldowns[(int)first.Id] = Math.Max(p.Cooldowns[(int)first.Id], cd);
        }
    }
}
