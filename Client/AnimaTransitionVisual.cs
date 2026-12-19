using System;
namespace ProjectDawn.Network
{
    /// <summary>Cosmetic shots use the authoritative transition deadline.</summary>
    public static class AnimaTransitionVisual
    {
        public const float IncomingSeconds = 1.5f;

        public static float DurationSeconds(int ticks) => Math.Max(0, ticks) / 60f;

        public static float IncomingStartSeconds(int ticks) => Math.Max(0, DurationSeconds(ticks) - IncomingSeconds);

        public static float SwapSeconds(int ticks) => Math.Max(0, DurationSeconds(ticks) - 3f);

        public static bool IncomingActive(int elapsedTicks, int totalTicks)
            => elapsedTicks >= 0 && elapsedTicks < totalTicks && elapsedTicks / 60f >= IncomingStartSeconds(totalTicks);
    }
}
