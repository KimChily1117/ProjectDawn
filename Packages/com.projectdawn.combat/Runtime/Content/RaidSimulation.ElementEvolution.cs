#nullable disable
using System;
using System.Runtime.CompilerServices;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public static partial class RaidVpEffects
    {
        static void ConfigureElementEvolution()
        {
            foreach (var id in JobSkills(CharacterJob.FemaleElementalist))
            {
                switch (SkillBook.Get(id).SourceListIndex)
                {
                    case 55:
                        Get(id, 1).Range = 1.20f;
                        break; // static[10] bolt size, not the cursor limits
                    case 59:
                        var stack = Get(id, 1);
                        stack.Charges = 2;
                        stack.ChargeSeconds = 9.5f;
                        stack.ChargeDamage = .5f;
                        break;
                }
            }
        }
    }

    public partial class PlayerState
    {
        public int ElementVeilUntil;
    }

    public sealed partial class NabelObjective
    {
        public int ElementBlindUntil, ElementShockUntil, ElementBurnUntil;
    }

    public static partial class SkillBook
    {
        static readonly ConditionalWeakTable<SkillDef, SkillDef[]> elementEvolutionCasts = new ConditionalWeakTable<SkillDef, SkillDef[]>();

        static SkillDef ElementEvolutionFor(PlayerState player, SkillDef cast)
        {
            int choice = RaidVpEffects.Choice(player, cast.Id);

            if (choice < 1 || choice > 2)
            {
                return cast;
            }

            switch (cast.SourceListIndex)
            {
                case 27:
                case 34:
                case 55:
                case 58:
                case 59:
                case 111:
                case 113:
                case 307:
                    return elementEvolutionCasts.GetValue(
                        cast,
                        s => new[] { ElementEvolutionForm(s, 1), ElementEvolutionForm(s, 2) })[choice - 1];
                default:
                    return cast;
            }
        }

        internal static float ElementDamageSum(SkillDef d)
        {
            float sum = 0;

            foreach (var h in d.Hits)
            {
                sum += h.Damage * Math.Max(1, h.Repeat);
            }

            return sum;
        }

        // restored attack on their new contacts before applying the chosen VP, buff and equipment.
        static V ElementHalf(float x, float y) => new V(x * 1.15f / 56f, y * 1.15f / 32f);

        static HitSpec[] ElementBursts(HitSpec template, int count, float total, float start, float interval)
        {
            var hits = new HitSpec[count];

            for (int i = 0; i < count; i++)
            {
                var hit = template.Copy();
                hit.Delay = start + i * interval;
                hit.Damage = total / count;
                hit.Repeat = 1;
                hit.Interval = 0;
                hits[i] = hit;
            }

            return hits;
        }

        static SkillDef ElementEvolutionForm(SkillDef src, int choice)
        {
            var d = src.Copy();
            d.Hits = Array.ConvertAll(src.Hits, h => h.Copy());
            var hits = d.Hits;
            int last = hits.Length - 1;
            float total = ElementDamageSum(src);
            bool first = choice == 1;

            switch (d.SourceListIndex)
            {
                case 27:
                    if (first)
                    {
                        foreach (var h in hits)
                        {
                            h.Delay = d.ReleaseAt + (h.Delay - d.ReleaseAt) / 1.7f;
                        }
                    }
                    else
                    {
                        d.Hits = ElementBursts(hits[last], 8, total, d.ReleaseAt + .650f, .20f);

                        foreach (var h in d.Hits)
                        {
                            h.Recovery = .48f;
                            h.Half = ElementHalf(400, 90);
                            h.Active = .20f;
                            h.Push = 150;
                            h.Lift = 50;
                            h.Reaction = HitReaction.Damage;
                        }
                    }
                    break;
                case 34:
                    if (first)
                    {
                        d.Hits = ElementBursts(hits[0], 1, total, hits[0].Delay, 0);
                        d.Hits[0].Recovery = 1.30f;
                    }
                    else
                    {
                        for (int i = 0; i < hits.Length; i++)
                        {
                            var h = hits[i];
                            h.Offset = ElementHalf(RaidSimulation.GateVpForwardPx, 0); // TheGateVP.obj x = static[32] 350
                            h.Half = ElementHalf(325, 70);
                            h.Recovery = i == 0 ? 1.85f : i == last ? 1.04f : 0f;
                            h.Delay = d.ReleaseAt + .28f + i * .170f;
                            h.Active = .170f;
                            h.Push = 50;
                            h.Lift = 150;
                        }
                    }

                    break;
                case 55:
                    d.Hits = ElementBursts(hits[0], first ? 1 : 6, total, first ? hits[0].Delay + .5f : d.ReleaseAt + .10f, .250f);
                    foreach (var h in d.Hits)
                    {
                        if (first)
                        {
                            h.Offset = new V(200f * 1.15f / 56f, 0f);
                        }
                        else
                        {
                            h.Half = ElementHalf(400, 80);
                            h.Active = .250f;
                        }
                    }
                    d.Duration = d.Lock = first ? d.Hits[0].Delay + .3f : d.ReleaseAt + .45f;
                    d.BodyStarts = new[] { 0f, d.ReleaseAt };
                    d.BodySequence = new[] { src.Clip, src.ReleaseClip };
                    break;
                case 58:
                    var blast = hits[last - 1]; // final entry is a zero-damage pull sensor
                    if (first)
                    {
                        // 2026-12-10 VP 점검: "다단히트 간격 46% 감소" of the base interval (static 2 = 150 ms -> 81 ms); was a fixed 80 ms
                        float step = (hits[1].Delay - hits[0].Delay) * (1f - .46f);

                        for (int i = 1; i < last - 1; i++)
                        {
                            hits[i].Delay = hits[0].Delay + i * step;
                        }

                        hits[last].Active -= 1f;
                        blast.Delay -= 1f;
                    }
                    else
                    {
                        d.Cooldown = 52.5f * src.Cooldown / Get(src.Id).Cooldown;
                        var hold = hits[last];
                        hold.Active = .30f + .48f + .24f;
                        hold.Half = ElementHalf(200, 50);
                        blast.Delay = hold.Delay + hold.Active;
                        blast.Active = .18f;
                        blast.Recovery = 1.18f;
                        blast.Half = hold.Half;
                        blast.Damage = total * 1.5f;
                        d.Hits = new[] { hold, blast };
                    }
                    break;
                case 59:
                    if (first)
                    {
                        float start = d.CastClockEnd;

                        float Compress(float t) => t <= start ? t : start + (t - start) * .8f;

                        foreach (var h in hits)
                        {
                            if (!h.CastClockRelease)
                            {
                                h.Delay = Compress(h.Delay);
                            }
                        }

                        d.Duration = d.Lock = Compress(d.Duration);
                        d.BodyStarts = Array.ConvertAll(src.BodyStarts, t => Compress(t));
                    }
                    else
                    {
                        d.Hits = ElementBursts(hits[0], 2, total, d.ReleaseAt + .06f, .90f);

                        foreach (var h in d.Hits)
                        {
                            h.Offset = ElementHalf(250, 0);
                            h.Half = ElementHalf(225, 60);
                        }

                        d.Hits[0].Damage = total * .25f;
                        d.Hits[1].Damage = total * .75f;
                        d.Hits[0].Active = .9f;
                        d.Hits[1].Active = .26f;
                        d.Hits[1].Recovery = 1f;
                        d.Duration = d.Lock = d.ReleaseAt + .72f;
                        //  (static[3] 800 ms, linear) from level[8] 100 to level[9] 120 % -> 1.00..1.20, pictures and boxes; position stays 250 px
                        d.FullChargeScale = 120f / 100f;
                    }
                    break;
                case 111:
                    if (first)
                    {
                        var field = hits[0];
                        field.Damage = 0;
                        field.Active = 4f;
                        hits[last].Delay += 2f;
                        hits[last].Damage = total;
                        d.Hits = new[] { field, hits[last] };
                    }
                    else
                    {
                        hits[0].Recovery = Math.Max(hits[0].Recovery, 2f - hits[0].Active);
                    }

                    break;
                case 307:
                    d.Hits[0].Recovery = 1.58f;
                    if (first)
                    {
                        d.Hits[0].Delay = d.ReleaseAt + 1.10f + .20f; // final growth stage timer, then explosion ANI contact
                    }

                    break;
                case 113:
                    if (!first)
                    {
                        d.Lock = d.Duration = d.ReleaseAt + .16f;
                    }

                    break;
            }

            return d;
        }
    }
}
