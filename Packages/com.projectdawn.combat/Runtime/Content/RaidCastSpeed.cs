#nullable disable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
namespace DnfRaidDemo
{
    // 2026-11-30 (user: "이동 공격 캐스팅 속도들 방어구 스텟 영향받도록 수정"): equipment cast speed on the source casting phases.
    //  Which skills: a skill whose .skl has a dungeon [casting time] (SourceCastMs, Tools/ImportSkillCastTimes.py) and whose built timeline
    //  opens with exactly that phase (ReleaseAt == [casting time]: the job builders cut the cast motion -- '...cast' / 'cast_body' ANIs --
    //  to castingMs, then the release motion). The rest of such an action, and every other action, keeps the attack-speed clock.
    //  How: the whole action still advances at ActionRate (attack speed); the casting phase [0, ReleaseAt) of the def is stretched by
    //  ActionCastScale = attack rate / cast rate, latched at the cast (RaidSimulation.BeginPlayerAction), so that phase lasts
    //  ReleaseAt / cast rate in world time. Same clock transform as Memorize (RaidElementMemorize.cs).
    //  미확인: the engine formula of cast speed (the rate = 1 + % convention is the project's attack-speed rule), the level interpolation of
    //  [casting time] (two values), and skills whose builders start the cast motion elsewhere (they are left on attack speed).
    public static partial class SkillBook
    {
        static class CastScaleCache
        {
            internal static readonly ConditionalWeakTable<SkillDef, Dictionary<int, SkillDef>> ByDef = new ConditionalWeakTable<SkillDef, Dictionary<int, SkillDef>>();
        }

        public static int SourceCastMilliseconds(SkillDef d)
        {
            int ms;
            return d != null && d.SourcePath != null && SourceCastMs.TryGetValue(d.SourcePath, out ms) ? ms : 0;
        }

        // the def's timeline opens with the source casting phase
        public static bool HasCastPhase(SkillDef d)
        {
            int ms = SourceCastMilliseconds(d);
            return ms > 0 && d.ReleaseAt > 0f && Math.Abs(d.ReleaseAt * 1000f - ms) < .5f;
        }

        public static bool HasCastPhase(CharacterJob job, SkillId id)
        {
            if (id == SkillId.Basic || !Valid(id))
            {
                return false;
            }

            var d = Get(id);
            return d.OwnerJob == job && HasCastPhase(d);
        }

        // 1e-4 steps: the latched factor is exactly representable the same way on the server and every client
        public static float QuantizeCastScale(float k) => (float)Math.Round(k * 10000f) / 10000f;

        internal static SkillDef CastScaled(PlayerState p, SkillId id, SkillDef d)
        {
            if (p == null || d == null || p.ActiveSkill != id || p.ActionCastScale == 1f || p.ActionCastScale <= 0f || d.ReleaseAt <= 0f)
            {
                return d;
            }

            // 2026-12-10 Nen Master skills whose state setter gives the body phases different rates (cast speed / fixed 100 %,
            //  RaidSimulation.NenCastWindows): the cast-speed phases are stretched, wherever they are in the action
            float[] windows = p.Job == CharacterJob.FemaleNenMaster ? RaidSimulation.NenCastWindows(d) : null;

            if (windows == null && !HasCastPhase(p.Job, id))
            {
                return d;
            }

            int key = (int)Math.Round(p.ActionCastScale * 10000f);
            var map = CastScaleCache.ByDef.GetValue(d, _ => new Dictionary<int, SkillDef>());
            lock (map)
            {
                SkillDef s;

                if (!map.TryGetValue(key, out s))
                {
                    s = windows != null ? ScaleWindows(d, key / 10000f, windows) : ScaleCastPhase(d, key / 10000f);
                    map[key] = s;
                }

                return s;
            }
        }

        static SkillDef ScaleCastPhase(SkillDef source, float k)
        {
            var d = source.Copy();
            float cast = source.ReleaseAt;
            // 2026-12-01 round 3: CastClockEnd extends the corrected window past the cast bar (a cast-speed timer after the release)
            float end = Math.Max(cast, source.CastClockEnd);

            float castOnly(float t) => t - Math.Min(t, cast) * (1f - k);

            float clock(float t) => t - Math.Min(t, end) * (1f - k);

            d.ReleaseAt = castOnly(cast);
            d.CastClockEnd = source.CastClockEnd > 0f ? clock(source.CastClockEnd) : 0f;
            d.Duration = clock(source.Duration);
            d.Lock = clock(source.Lock);
            d.FinishAt = clock(source.FinishAt);

            if (source.ChargeFullAt > 0f)
            {
                d.ChargeFullAt = castOnly(source.ChargeFullAt);
            }

            if (source.DarkSearchAt > 0f)
            {
                d.DarkSearchAt = clock(source.DarkSearchAt);
            }

            if (source.BodyStarts != null)
            {
                d.BodyStarts = Array.ConvertAll(source.BodyStarts, t => t <= cast + .00001f ? castOnly(t) : clock(t));
            }

            d.Hits = Array.ConvertAll(
                source.Hits,
                h =>
            {
                var hit = h.Copy();
                hit.Delay = h.CastClockRelease ? castOnly(h.Delay) : clock(h.Delay);

                // 2026-12-10 a detached object (HitSpec.Detach): its creation time moves with the cast, its own time after that does not
                if (h.Detach >= 0f)
                {
                    hit.Detach = h.CastClockRelease ? castOnly(h.Detach) : clock(h.Detach);
                    hit.Delay = hit.Detach + (h.Delay - h.Detach);
                }

                return hit;
            });
            return d;
        }

        // windows = [from, to) pairs in the def's own time (to = float.MaxValue: to the end); those parts are stretched by k
        static SkillDef ScaleWindows(SkillDef source, float k, float[] windows)
        {
            var d = source.Copy();

            float clock(float t)
            {
                float inside = 0f;

                for (int i = 0; i + 1 < windows.Length; i += 2)
                {
                    inside += Math.Max(0f, Math.Min(t, windows[i + 1]) - windows[i]);
                }

                return t - inside * (1f - k);
            }

            d.ReleaseAt = clock(source.ReleaseAt);
            d.Duration = clock(source.Duration);
            d.Lock = clock(source.Lock);
            d.FinishAt = clock(source.FinishAt);

            if (source.ChargeFullAt > 0f)
            {
                d.ChargeFullAt = clock(source.ChargeFullAt);
            }

            if (source.BodyStarts != null)
            {
                d.BodyStarts = Array.ConvertAll(source.BodyStarts, clock);
            }

            d.Hits = Array.ConvertAll(
                source.Hits,
                h =>
            {
                var hit = h.Copy();

                if (h.Detach >= 0f)
                {
                    hit.Detach = clock(h.Detach);
                    hit.Delay = hit.Detach + (h.Delay - h.Detach);
                }
                else
                {
                    hit.Delay = clock(h.Delay);
                }

                return hit;
            });
            return d;
        }
    }
}
