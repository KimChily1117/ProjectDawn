#nullable disable
using System;
using System.Collections.Generic;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public static partial class SkillBook
    {
        public static readonly SkillDef Showtime = Array.Find(
            All,
            d => d.OwnerJob == CharacterJob.FemaleElementalist && d.SourceListIndex == 2);
        static readonly Dictionary<SkillId, SkillDef> ShowtimeVariants = BuildShowtimeVariants();

        static Dictionary<SkillId, SkillDef> BuildShowtimeVariants()
        {
            var output = new Dictionary<SkillId, SkillDef>();

            if (Showtime == null)
            {
                return output;
            }

            foreach (var def in All)
            {
                if (!def.ShowtimeEligible || def.Kind != SkillKind.Active || def.SourceCastSeconds <= 0f || def.InputIndex < 0)
                {
                    continue;
                }

                float phase = Math.Min(def.SourceCastSeconds, def.ReleaseAt > 0f ? def.ReleaseAt : def.Duration);

                if (phase <= 0f)
                {
                    continue;
                }

                float time(float t) => t - Math.Min(phase, t) * (1f - 1f / (1f + Showtime.ShowtimeCastSpeed));

                var fast = def.Copy();
                fast.Cooldown *= 1f - Showtime.ShowtimeCooldownReduction;
                fast.Duration = time(def.Duration);
                fast.Lock = time(def.Lock);
                fast.ReleaseAt = time(def.ReleaseAt);
                fast.FinishAt = time(def.FinishAt);

                if (def.BodyStarts != null)
                {
                    fast.BodyStarts = Array.ConvertAll(def.BodyStarts, t => time(t));
                }

                fast.ChargeFullAt = def.ChargeFullAt * (1f - Showtime.ShowtimeChargeReduction);
                fast.Hits = Array.ConvertAll(def.Hits, h =>
                {
                    var hit = h.Copy();
                    hit.Delay = time(h.Delay);
                    return hit;
                });
                output.Add(def.Id, fast);
            }

            return output;
        }

        public static bool IsShowtimeAction(SkillId id) => ShowtimeVariants.ContainsKey(id);
    }

    public partial class RaidSimulation
    {
        static float BackstepSample(short[] points, float elapsed, int component)
        {
            float ms = elapsed * 1000f;

            for (int i = 3; i < points.Length; i += 3)
            {
                if (ms > points[i])
                {
                    continue;
                }

                int previous = i - 3;
                float blend = (ms - points[previous]) / (points[i] - points[previous]);
                return points[previous + component] + (points[i + component] - points[previous + component]) * RaidMath.Clamp(
                    blend,
                    0f,
                    1f);
            }

            return points[points.Length - 3 + component];
        }

        static int SourceBuffTicks(float seconds) => (int)Math.Ceiling(seconds / FixedStep - .0001f);

        bool SourceBuffActive(int until, float seconds) => until > TickIndex && TickIndex >= until - SourceBuffTicks(seconds);

        int JumpPowerBonusPoints(PlayerState player)
        {
            if (player.JumpPowerUntilTick <= TickIndex)
            {
                return 0;
            }

            var jump = Array.Find(SkillBook.All, s => s.OwnerJob == player.Job && s.JumpPowerBonus > 0f);
            return jump != null && SourceBuffActive(player.JumpPowerUntilTick, jump.BuffSeconds) ? RaidLeap.JumpPowerPoints : 0;
        }
    }
}
