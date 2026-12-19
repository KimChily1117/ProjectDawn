using System;
namespace DnfRaidDemo
{
    // Shared contact markers drive damage windows, visual cues and source-pose retiming.
    // Values are Dawn-authored; source frame selection is not proof of original damage callbacks.
    public static class RaidSkillMotionTiming
    {
        public const float Gore = .18f, Bloodlust = .25f;
        public const float ScratchFirst = .10f, ScratchSecond = .36f;
        public const float CruelFirst = .16f, CruelSecond = .36f, CruelFinish = .65f;
        public const float RageDown = .15f, RageSlash = .40f, RageInterval = .18f, RageFinish = 1.30f;
        public const float RaveFinish = 1.03f, BloodSwordImpact = .40f;
        public const float OutrageSlam = .55f, OutrageEruption = .90f;
        public const float SnatchGrab = .22f, SnatchSlam = 1.02f, BrutalSlam = .82f;
        public const float BloodBoom = .60f;
        public const float FatalFirst = .32f, FatalSecond = .54f, FatalFinish = .86f;
        public const float RampantSlam = .30f, RampantSlash = .75f;

        public static float Map(float age, float end, float sourceEnd, float impact, float sourceImpact)
        {
            if (end <= 0 || sourceEnd <= 0)
            {
                return 0;
            }

            age = Math.Max(0, Math.Min(end, age));

            if (impact <= 0 || impact >= end)
            {
                return age / end * sourceEnd;
            }

            return age <= impact ? age / impact * sourceImpact :
                            sourceImpact + (age - impact) / (end - impact) * (sourceEnd - sourceImpact);
        }

        public static float BloodSword(float age) => Map(age, .52f, .885f, BloodSwordImpact, .50f);

        static float Piecewise(float age, float[] target, float[] source)
        {
            if (age <= 0)
            {
                return 0;
            }

            for (int i = 1; i < target.Length; i++)
            {
                if (age <= target[i])
                {
                    return source[i - 1] + (age - target[i - 1]) / (target[i] - target[i - 1]) * (source[i] - source[i - 1]);
                }
            }

            return source[source.Length - 1];
        }
        static readonly float[] RageTarget =
        {
            0,
            RageDown,
            RageSlash,
            RageSlash + RageInterval,
            RageSlash + 2 * RageInterval,
            RageSlash + 3 * RageInterval,
            RageFinish,
            1.65f
        };
        static readonly float[] RageSource = { 0, .10f, .39f, .552f, .75f, .92f, 1.38f, 1.65f };
        static readonly float[] FatalTarget = { 0, FatalFirst, FatalSecond, FatalFinish, 1.3f };
        static readonly float[] FatalSource = { 0, .20f, .58f, .92f, 1.3f };
        static readonly float[] ScratchTarget = { 0, ScratchFirst, ScratchSecond, .65f };
        static readonly float[] ScratchSource = { 0, .09f, .39f, .65f };
        // First fully extended contact poses, followed by the remaining recovery frames.
        // In particular Blood Boom used to reach recovery frame 84 before its burst at .60.
        static readonly float[] CruelTarget = { 0, CruelFirst, CruelSecond, CruelFinish, .85f };
        static readonly float[] CruelSource = { 0, .09375f, .36f, .60f, .85f };
        static readonly float[] SnatchTarget = { 0, SnatchGrab, SnatchSlam, 1.4f };
        static readonly float[] SnatchSource = { 0, .225f, .96f, 1.4f };
        static readonly float[] BoomTarget = { 0, BloodBoom, 1.1f };
        static readonly float[] BoomSource = { 0, .36f, 1.1f };
        static readonly float[] RampantTarget = { 0, RampantSlam, RampantSlash, 1.5f };
        static readonly float[] RampantSource = { 0, .27f, .65f, 1.5f };

        public static float Pc(string clip, float age)
        {
            if (clip == "sk_rage")
            {
                return Piecewise(age, RageTarget, RageSource);
            }

            if (clip == "sk_fatalblood")
            {
                return Piecewise(age, FatalTarget, FatalSource);
            }

            if (clip == "sk_scratch")
            {
                return Piecewise(age, ScratchTarget, ScratchSource);
            }

            if (clip == "sk_cruel")
            {
                return Piecewise(age, CruelTarget, CruelSource);
            }

            if (clip == "sk_bloodsnatch")
            {
                return Piecewise(age, SnatchTarget, SnatchSource);
            }

            if (clip == "sk_bloodboom")
            {
                return Piecewise(age, BoomTarget, BoomSource);
            }

            if (clip == "sk_rampant")
            {
                return Piecewise(age, RampantTarget, RampantSource);
            }

            return age;
        }
    }
}
