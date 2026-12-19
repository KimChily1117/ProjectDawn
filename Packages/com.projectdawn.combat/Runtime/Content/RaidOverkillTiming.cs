namespace DnfRaidDemo
{
    // Shared authored timing. Source ANI landing pose is frame 80 at 0.60s;
    // Dawn compresses its wind-up/swing, not its later ground effect playback.
    public static class RaidOverkillTiming
    {
        public const float Impact = .30f;
        public const float FlashDelay = 2f / 60f;
        public const float Flash = Impact + FlashDelay;
        public const float Pillar = .42f;
        public const float Duration = .85f;

        public static float SourceTime(float age)
        {
            if (age <= .14f)
            {
                return age / .14f * .36f;
            }

            if (age <= Impact)
            {
                return .36f + (age - .14f) / (Impact - .14f) * .24f;
            }

            return .60f + (age - Impact) / (Duration - Impact) * .56f;
        }
    }
}
