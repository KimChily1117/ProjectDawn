using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Fractional visual time only. It never advances authoritative damage or input clocks.
        float PresentationVisualTick => sim == null ? 0 : sim.TickIndex + PresentationExtrapolation() * 60f;
        int AnimaSourceSnapshotTick => net != null && net.IsDawn ? net.Dawn.ConfirmedTick : sim.TickIndex;
    }
}
