using System;
namespace ProjectDawn.Combat
{
    // Shared visual budget, not reward granting logic. SQL may finish before video.
    public static class RaidRewardPresentation
    {
        public const int CountStartMs = 2200, LeadMs = 5200, CardMs = 1800, ReturnHoldMs = 15000;

        public static int RevealMs(int count) => LeadMs + CardMs * Math.Max(1, Math.Min(4, count));

        public static int ResultMs(int count) => RevealMs(count) + ReturnHoldMs;
        public const int NabelLeadMs = 8000, NabelContributionMs = 7000;

        public const int LegionLeadMs = 480 + 400 + 400 + 400;

        public static int NabelRevealMs(int count) => NabelLeadMs + CardMs * Math.Max(1, Math.Min(4, count));

        public static int ResultMs(int count, int content) => content == RaidCatalog.Nabel
            ? NabelRevealMs(count) + NabelContributionMs + ReturnHoldMs
            : ResultMs(count);
    }
}
