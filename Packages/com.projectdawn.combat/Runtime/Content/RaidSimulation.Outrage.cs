#nullable disable
using System;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public static class RaidOutrage
    {
        // The shipped Dawn body track starts the slash at 391 ms and marks the shockwave at 991 ms.
        public const float Takeoff = .391f;
        public const float Impact = .991f;

        // (50 px). The up/down key is never read and the slash state moves x and z only, so the depth never changes.
        public const float NeutralPx = 130f, ForwardPx = 300f, BackPx = 50f;

        public static RaidVector LandingOffset(int facing, float moveX, float moveY)
        {
            float horizontal = Math.Abs(moveX) <= .01f ? NeutralPx : moveX * facing > 0f ? ForwardPx : BackPx;
            return new RaidVector(facing * horizontal * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);
        }

        static float Progress(float age) => RaidMath.Clamp((age - Takeoff) / (Impact - Takeoff), 0f, 1f);

        public static RaidVector FlightPosition(RaidVector origin, RaidVector landing, float sourceAge)
            => origin + (landing - origin) * Progress(sourceAge);

        public static float Height(float sourceAge)
        {
            float t = Progress(sourceAge);
            return 4f * t * (1f - t) * 150f * RaidPcSkills.HitScale / 65f;
        }
    }

    public partial class RaidSimulation
    {
        RaidVector FindOutrageLanding(PlayerState player, RaidVector move)
        {
            var origin = player.OutrageOrigin;
            var delta = RaidOutrage.LandingOffset(player.ActionFacing, move.x, move.y);
            // Sweep the route; testing only its endpoint can jump across holes in a walkable grid.
            int steps = Math.Max(1, (int)Math.Ceiling(delta.magnitude / .10f));
            var last = origin;

            for (int i = 1; i <= steps; i++)
            {
                var next = origin + delta * ((float)i / steps);
                var allowed = ArenaMoveFor(player, last, next);

                if (allowed != next)
                {
                    return allowed;
                }

                last = next;
            }

            return last;
        }

        void AdvanceOutrage(PlayerState player, RaidVector move)
        {
            if (player.OutrageSequence == 0 || player.OutrageSequence != player.ActionSequence ||
                player.SkillLeapKind != SkillId.OutrageBreak || player.SkillLeapAge < RaidOutrage.Takeoff)
            {
                return;
            }

            float age = player.SkillLeapAge;
            float previous = age - FixedStep * player.ActionRate;

            if (previous >= RaidOutrage.Impact)
            {
                return;
            }

            // The engine decides the distance once, from the key held when the ready ANI ends (no key = 130 px).
            // The landing set at cast is only the preview until then.
            if (previous < RaidOutrage.Takeoff)
            {
                player.OutrageLanding = FindOutrageLanding(player, move);

                foreach (var zone in Zones)
                {
                    if (zone.FromPlayer
                        && zone.OwnerId == player.Id
                        && zone.SourceAction == player.OutrageSequence
                        && zone.Skill == (int)SkillId.OutrageBreak)
                    {
                        zone.Center = player.OutrageLanding + zone.Offset;
                    }
                }
            }

            player.Position = RaidOutrage.FlightPosition(player.OutrageOrigin, player.OutrageLanding, age);
        }
    }
}
