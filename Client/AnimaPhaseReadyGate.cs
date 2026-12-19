using DnfRaidDemo;
namespace ProjectDawn.Network
{
    // Display/input gate only: confirmed state and server tick remain untouched.
    public static class AnimaPhaseReadyGate
    {
        public const long SnapshotTimeoutUs = 120000000;

        public static bool Awaiting(RaidSimulation confirmed, int displayedTick, bool connected) =>
            connected && confirmed != null && confirmed.Mode == EncounterMode.Fighting && confirmed.IsNabel &&
            confirmed.NabelStage == 0 && confirmed.NabelBossPhase == 1 && confirmed.NabelPhaseTransitionStartTick >= 0 &&
            confirmed.TickIndex < confirmed.NabelPhaseTransitionUntil && displayedTick >= confirmed.NabelPhaseTransitionUntil;

        public static bool SnapshotTimedOut(long nowUs, long lastFrameUs) =>
            nowUs >= lastFrameUs && nowUs - lastFrameUs >= SnapshotTimeoutUs;
    }
}
