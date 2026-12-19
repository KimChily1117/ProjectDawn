using System;
using System.Runtime.CompilerServices;
namespace DnfRaidDemo
{
    public static partial class SkillBook
    {
        static class ElementCastCache
        {
            internal static readonly ConditionalWeakTable<SkillDef, SkillDef> BySource = new ConditionalWeakTable<SkillDef, SkillDef>();
        }

        internal static SkillDef Memorize(SkillDef source)
        {
            if (source.SourceListIndex == 14
                || source.OwnerJob != CharacterJob.FemaleElementalist
                || source.ReleaseAt <= 0f
                || source.Kind == SkillKind.Awakening)
            {
                return source;
            }

            return ElementCastCache.BySource.GetValue(source, ApplyMemorize);
        }

        static SkillDef ApplyMemorize(SkillDef source)
        {
            // Actual SKL with a casting phase; physical releases and movement skills keep their own clocks.
            bool profession;

            switch (source.SourceListIndex)
            {
                case 2:
                case 11:
                case 15:
                case 16:
                case 17:
                case 18:
                case 25:
                case 28:
                case 33:
                case 34:
                case 37:
                case 70:
                case 74:
                case 111:
                case 113:
                case 175:
                case 307:
                case 390:
                case 391:
                    profession = false;
                    break;
                case 26:
                case 27:
                case 29:
                case 31:
                case 55:
                case 56:
                case 57:
                case 58:
                case 59:
                    profession = true;
                    break;
                default:
                    return source;
            }

            var d = source.Copy();
            // USER DECISION 2026-12-11 "메모라이즈를 원본 형태로": the +45 % cast speed (castspeedup.skl Lv1 col 0 = 450) is no longer a
            //  division of the casting phase here (was x 1 / 1.45, multiplied on top of every other cast %); it is added to the cast-speed
            //  reaches the casting phase / CastClockEnd timer through RaidCastSpeed.cs. What stays here: the profession skills' cast-bar
            //  x 0.8 (-20 %) and the charge columns below (-20 % / -28 %).
            float factor = profession ? .8f : 1f;
            float cast = source.ReleaseAt;

            float castOnly(float t) => t - Math.Min(t, cast) * (1f - factor);

            float clock(float t) => castOnly(t);

            d.ReleaseAt = clock(cast);

            if (source.CastClockEnd > 0f)
            {
                d.CastClockEnd = clock(source.CastClockEnd);
            }

            d.Duration = clock(source.Duration);
            d.Lock = clock(source.Lock);
            d.FinishAt = clock(source.FinishAt);
            bool lesser = d.SourceListIndex >= 15 && d.SourceListIndex <= 18;

            if (source.ChargeFullAt > 0f)
            {
                float charging = Math.Max(0f, source.ChargeFullAt - cast);
                d.ChargeFullAt = d.ReleaseAt + charging * (profession || lesser ? .8f : 1f) * (lesser ? .72f : 1f);
            }

            if (source.BodyStarts != null)
            {
                d.BodyStarts = Array.ConvertAll(source.BodyStarts, t => clock(t));
            }

            d.Hits = Array.ConvertAll(
                source.Hits,
                h =>
            {
                var hit = h.Copy();
                hit.Delay = h.CastClockRelease ? castOnly(h.Delay) : clock(h.Delay);
                return hit;
            });
            return d;
        }
    }
}
