using System;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    // ANI Start_00_04 / Loop_00_05 / End_00_06. See Research/anima-original-code-20261107.
    // Object defaults are evidence, not proof that every caller supplies these values.
    public static class AnimaSlashRules
    {
        public const string Tag = "NabelAnimaSplitLine";
        public const float DefaultAngleDegrees = 60f;
        public const float DefaultLoopSeconds = .8f;
        public const float OriginalLength = 2000f, OriginalThickness = 20f;
        public const float OriginalOffsetX = -1000f, OriginalOffsetY = 0f;
        // attack_8_1.act overrides the object defaults; engravedanima_1phase.mob sets 3000 ms.
        public const float SplitLoopSeconds = 2f;
        public const int SplitIntervalTicks = 180, SplitMinAngle = 70, SplitMaxAngle = 110;
        // before its source animation starts. The 480 ms finality horizon otherwise skips
        // the whole 300 ms Start when current-time presentation first receives the zone.
        public const float NetworkAnnouncementSeconds = .65f;
        // half_basic.act only switches to eligible ETC action 0 at FRAME 28.
        // ANI 2440085: 28 * 40 ms = 1120 ms, rounded up on Dawn's 60 Hz clock.
        public const int ChildReadyTicks = 68;
        public const float StartSeconds = .3f; // Start ACT changes action on frame 5, not ANI end (360 ms).
        public const float EndHitStart = 1.2f, EndHitEnd = 1.38f, EndDestroy = 1.56f;
        public const float ActiveSeconds = EndHitEnd - EndHitStart;
        public const float RecoverySeconds = EndDestroy - EndHitEnd;

        // Dawn presentation conversion, NOT a recovered original-game unit conversion.
        // Separate X/Y scales retain the original angle in the existing 56:32 ground projection.
        public const float PixelsPerWorldX = 56f, PixelsPerWorldY = 32f;
        // Both source ANI damage boxes are [-34,-5,-34,66,10,68]. This is
        // their 2D centred X/Y approximation; native Z, origin and IMAGE RATE
        // interaction remain unverified and are intentionally not assumed here.
        public static readonly RaidVector SphereDamageHalfSize = new RaidVector(33f / PixelsPerWorldX, 5f / PixelsPerWorldY);

        public static float AngleDegrees(AttackZone zone) => zone.RotationDegrees;

        public static float EndStartsAt(AttackZone zone) => zone.Telegraph - EndHitStart;

        public static float LoopSeconds(AttackZone zone) => Math.Max(0f, EndStartsAt(zone) - StartSeconds);

        public static AttackZone Create(
            RaidVector center,
            float damage,
            float angleDegrees = DefaultAngleDegrees,
            float loopSeconds = DefaultLoopSeconds)
        {
            return new AttackZone
            {
                Center = center,
                HalfSize = new RaidVector(OriginalLength / (2f * PixelsPerWorldX), OriginalThickness / (2f * PixelsPerWorldY)),
                Shape = ZoneShape.Box,
                Tag = Tag,
                GuardCue = 2,
                Damage = damage,
                RotationDegrees = angleDegrees,
                Telegraph = StartSeconds + loopSeconds + EndHitStart,
                ActiveTime = ActiveSeconds,
                Recovery = RecoverySeconds
            };
        }

        // OBB versus AABB SAT in original-pixel space. Testing all four axes prevents
        // diagonal corners of the old enclosing box from becoming invisible hit areas.
        public static bool Intersects(AttackZone zone, RaidVector target, RaidVector halfSize, float epsilon)
        {
            var delta = target - zone.Center;
            float x = delta.x * PixelsPerWorldX, y = delta.y * PixelsPerWorldY;
            float hx = Math.Abs(halfSize.x) * PixelsPerWorldX, hy = Math.Abs(halfSize.y) * PixelsPerWorldY;
            double radians = AngleDegrees(zone) * Math.PI / 180.0;
            float c = (float)Math.Cos(radians), s = (float)Math.Sin(radians);
            float ac = Math.Abs(c), ass = Math.Abs(s);
            float a = OriginalLength * .5f, b = OriginalThickness * .5f;
            // Native RECT pivot semantics remain unverified. Keep Dawn's centred Y footprint;
            // the recovered X offset -1000 and length 2000 put its horizontal centre at zero.
            float centerX = OriginalOffsetX + a, centerY = OriginalOffsetY;
            x -= centerX * c - centerY * s;
            y -= centerX * s + centerY * c;
            float e = epsilon * Math.Max(PixelsPerWorldX, PixelsPerWorldY);
            return Math.Abs(x) <= a * ac + b * ass + hx + e
                && Math.Abs(y) <= a * ass + b * ac + hy + e
                && Math.Abs(x * c + y * s) <= a + hx * ac + hy * ass + e
                && Math.Abs(-x * s + y * c) <= b + hx * ass + hy * ac + e;
        }

        public static string EffectAt(AttackZone zone, out float localSeconds)
        {
            if (zone.Age < StartSeconds)
            {
                localSeconds = zone.Age;
                return "anima1_slash_start";
            }

            if (zone.Age < EndStartsAt(zone))
            {
                localSeconds = zone.Age - StartSeconds;
                return "anima1_slash_loop";
            }

            localSeconds = zone.Age - EndStartsAt(zone);
            return "anima1_slash_end";
        }

        // Base ANI frame schedule. Composite manifests may provide finer layer-change boundaries.
        public static int BaseFrame(string effect, float seconds)
        {
            int ms = (int)Math.Floor(Math.Max(0, seconds) * 1000f + .01f);

            if (effect == "anima1_slash_start")
            {
                return Math.Min(4, ms / 60);
            }

            if (effect == "anima1_slash_loop")
            {
                return 0;
            }

            if (ms < 180)
            {
                return 0;
            }

            if (ms < 1200)
            {
                return 1;
            }

            return Math.Min(7, 2 + (ms - 1200) / 60);
        }
    }
}
