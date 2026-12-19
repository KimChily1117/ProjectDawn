#nullable disable
using System;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    // 2026-12-01 user playtest: "각성기 버서커를 제외하곤 1, 2, 3각 다 시전 시 무적이야".
    //  awakening .skl ([awakening] 1/2/3) of the female Dark Templar, Elementalist, female Nen Master and Muse shows the tooltip
    //  [special feature] "무적" and carries [tool Invincible] in [skill damage tool data]. The Berserker 1st awakenings hellbenter.skl
    //  (익스트림 오버킬) and overkillfinale.skl (오버킬 피날레) carry neither (their feature: "적 홀드, 제압" / summon only); the Berserker
    //  2nd bloodriven.skl and 3rd extreamblood.skl do. The engine's own invincibility window was not traced; the user's rule is "while
    //  being cast", so the caster stays invulnerable while that skill's action runs (ActionElapsed < ActionDuration). PlayerState.Invulnerable
    //  is already snapshot state (reflection codec) and every player hit path (2D zones, 3D boxes, Bakal / Nabel objects) checks it.
    public static class RaidAwakeningInvincible
    {
        // (job, skill-list index of the job's .lst) of the awakening skills whose .skl says "무적"
        static readonly int[] DarkTemplar = { 74, 104, 150 };      // doomsday / punishment / diesirae
        static readonly int[] Elementalist = { 74, 70, 391 };      // elementalshower / sestoelemento / cosmiccalamity
        static readonly int[] NenMaster = { 67, 26, 121 };         // nenflower / nenofbrilliance / doublelightningdragon
        public static bool Is(CharacterJob job, SkillDef def)
        {
            if (def == null)
            {
                return false;
            }

            switch (job)
            {
                case CharacterJob.Muse:
                    return def.Id == SkillId.MuseOnTheStage
                        || def.Id == SkillId.MuseIntro
                        || def.Id == SkillId.MuseFinale; // onthestage / introshineonme / finalespecialstory
                case CharacterJob.FemaleDarkTemplar:
                    return def.OwnerJob == job && Array.IndexOf(DarkTemplar, def.SourceListIndex) >= 0;
                case CharacterJob.FemaleElementalist:
                    return def.OwnerJob == job && Array.IndexOf(Elementalist, def.SourceListIndex) >= 0;
                case CharacterJob.FemaleNenMaster:
                    return def.OwnerJob == job && Array.IndexOf(NenMaster, def.SourceListIndex) >= 0;
                default:
                    return false; // Berserker: unchanged (see the header; the project keeps its v138 Lock-long protection)
            }
        }
    }

    public partial class RaidSimulation
    {
        // at the cast (same tick) and every tick while the awakening's action is live; 2 ticks so the refresh survives Down() of the next tick
        void HoldAwakeningInvincible(PlayerState p, SkillDef def)
        {
            if (p == null || p.Hp <= 0f || !RaidAwakeningInvincible.Is(p.Job, def))
            {
                return;
            }

            p.Invulnerable = Math.Max(p.Invulnerable, 2 * FixedStep);
        }

        void RefreshAwakeningInvincible(PlayerState p)
        {
            if (p == null || p.ActionDuration <= 0f || p.ActionElapsed >= p.ActionDuration)
            {
                return;
            }

            HoldAwakeningInvincible(p, SkillBook.Get(p.ActiveSkill));
        }
    }
}
