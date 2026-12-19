#nullable disable
using System.Collections.Generic;
namespace DnfRaidDemo
{
    // 2026-12-01 hit-sync diagnostic (user: "뭐에 공격해서 맞았는지 식별이 안돼"): read-only view of the once-per-target record UpdateZones keeps
    //  (_hitTargets, already part of every checkpoint / snapshot as HitRecords). Nothing here changes a rule, an event or a snapshot byte.
    //  A client compares two successive confirmed states: an enemy area that has reached a player in the newer one and not in the older
    //  one is the area that hit (guard / barrier outcomes mark the same way). Used by RaidDemoApp.HitSync.cs (--trace-hit-sync / F2) and
    //  Research/hit-sync-20261201/HitSyncLab.
    public partial class RaidSimulation
    {
        public bool ZoneHasHit(int zoneId, int targetId)
        {
            HashSet<int> targets;
            return _hitTargets.TryGetValue(zoneId, out targets) && targets.Contains(targetId);
        }
    }
}
