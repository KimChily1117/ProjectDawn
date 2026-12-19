using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly Dictionary<string, Vector2> pathQaSafeCache = new Dictionary<string, Vector2>();
        static readonly Vector2[] pathQaPolygon =
        {
            new Vector2(170, 135),
            new Vector2(-30, 135),
            new Vector2(-155, -110),
            new Vector2(45, -110)
        };
        static readonly Vector2[] pathQaMargin =
        {
            Vector2.zero,
            new Vector2(.14f, 0),
            new Vector2(-.14f, 0),
            new Vector2(0, .14f),
            new Vector2(0, -.14f)
        };

        // Same documented source point-area as the server, used only to steer the
        // rehearsal bots. Never writes a tile, clock, mark, player or combat result.
        static bool PathQaContains(Vector2 world, int cell)
        {
            var origin = RaidSimulation.AnimaPathSourcePosition(cell);
            Vector2 point = RaidSimulation.AnimaLowPx(world) - origin; // v128 room map px
            bool positive = false, negative = false;

            for (int i = 0; i < pathQaPolygon.Length; i++)
            {
                var a = pathQaPolygon[i];
                var b = pathQaPolygon[(i + 1) % pathQaPolygon.Length];
                float cross = (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x);
                positive |= cross > .001f;
                negative |= cross < -.001f;
            }

            return !(positive && negative);
        }

        bool PathQaRedSafePoint(int cell, int[] protectedCells, out Vector2 point)
        {
            string key = cell + ":" + string.Join(",", protectedCells);

            if (pathQaSafeCache.TryGetValue(key, out point))
            {
                return !float.IsNaN(point.x);
            }

            var center = (Vector2)RaidSimulation.AnimaCellPosition(cell);
            float best = float.MaxValue;
            point = new Vector2(float.NaN, float.NaN);

            // Test a small surrounding cross too: small movement/replication differences at
            // the lock frame should not turn a previously placed yellow tile purple.
            for (int ix = -7; ix <= 8; ix++)
            {
                for (int iy = -8; iy <= 8; iy++)
                {
                    var candidate = center + new Vector2(ix * .2f, iy * .2f);

                    if (candidate.x < -8.6f || candidate.x > 8.6f || candidate.y < -2.7f || candidate.y > 2.7f)
                    {
                        continue;
                    }

                    bool valid = true;

                    foreach (var offset in pathQaMargin)
                    {
                        var q = candidate + offset;

                        if (!PathQaContains(q, cell))
                        {
                            valid = false;
                            break;
                        }

                        foreach (int c in protectedCells)
                        {
                            if (PathQaContains(q, c))
                            {
                                valid = false;
                                break;
                            }
                        }

                        if (!valid)
                        {
                            break;
                        }
                    }

                    float cost = (candidate - center).sqrMagnitude;

                    if (valid && cost < best)
                    {
                        best = cost;
                        point = candidate;
                    }
                }
            }

            pathQaSafeCache[key] = point;
            return !float.IsNaN(point.x);
        }

        // Automation uses ordinary controls, with no edits to HP, objectives or authority state.
        Vector2 NabelQaRoomGoal(PlayerState p, int room, Vector2 inside)
        {
            if (p.RoomId == room)
            {
                return inside;
            }

            var queue = new Queue<int>();
            queue.Enqueue(p.RoomId);
            var parent = new Dictionary<int, int> { { p.RoomId, -1 } };

            while (queue.Count > 0)
            {
                int r = queue.Dequeue();

                if (r == room)
                {
                    break;
                }

                foreach (var d in new[] { new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(0, 1) })
                {
                    int n = RaidSimulation.NeighborRoom(r, d.x, d.y);

                    if (n < 0 || parent.ContainsKey(n) || !sim.CanNabelTravel(p.Id, n))
                    {
                        continue;
                    }

                    parent[n] = r;
                    queue.Enqueue(n);
                }
            }

            if (!parent.ContainsKey(room))
            {
                return Vector2.zero;
            }

            int step = room;

            while (parent[step] != p.RoomId)
            {
                step = parent[step];
            }

            int dx = step % 3 - p.RoomId % 3, dy = step / 3 - p.RoomId / 3;
            return dx != 0 ? new Vector2(dx * 9.2f, 0) : new Vector2(0, -dy * 3.1f);
        }

        Vector2 NabelQaCoopGoal(PlayerState p, Vector2 fallback)
        {
            if (sim.NabelCorridor)
            {
                // Mob room QA: stand just left of the nearest mob (facing it) and fight; once cleared, walk out the right exit.
                var mob = sim.NabelObjectives.Where(RaidSimulation.NabelMobFightable)
                    .OrderBy(o => ((Vector2)o.Position - (Vector2)p.Position).sqrMagnitude)
                    .FirstOrDefault();

                // Approach from the side the bot is on, so the last step faces the mob.
                if (mob != null)
                {
                    return (Vector2)mob.Position + new Vector2(p.Position.x < mob.Position.x ? -.85f : .85f, (p.Id - 1.5f) * .12f);
                }

                if (sim.BakalPrelude && !sim.BakalGateOpen && sim.BakalPreludeRoom < RaidSimulation.BakalPreludeMobs.Length - 1)
                {
                    return p.Id == 3
                        && sim.BakalPreludeRoom == 0
                        && (sim.BakalDoorCountdownStartTick < 0 || sim.TickIndex - sim.BakalDoorCountdownStartTick < 150)
                        ? new Vector2(5.5f, .5f)
                        : new Vector2(
                            9.5f,
                            (p.Id - 1.5f) * .5f); // v72 Bakal mob dungeon: next room door (QA: slot 3 joins late in room 1 to show the countdown)
                }

                // 2026-11-20: a cleared field room -> walk to the portal toward the next boss battlefield (no retreat; RaidDemoApp.NabelBoard.cs)
                if (!sim.NabelInCamp && sim.NabelPortalsOpen && !sim.NabelGateOpen && !qaRetreatRoute)
                {
                    int f = NabelQaNextBossField();
                    int d = f >= 0 ? NabelQaFirstPortal(sim.NabelCell, RaidSimulation.NabelCellOfField(f)) : -1;

                    if (d >= 0)
                    {
                        return (Vector2)RaidSimulation.NabelPortalPoint(sim.NabelCell, d) + new Vector2(0, (p.Id - 1.5f) * .15f);
                    }
                }

                return (Vector2)p.Position; // cleared room / camp: the host bot picks the next battlefield on the board
            }

            if (sim.NabelMechanicKind == 2 && sim.NabelStage == 0)
            {
                // cube_big_survive QA: shielded players stay put; others take a free orb, else hide alone in a landed cube.
                if (sim.AnimaSurviveProtected(p.Id))
                {
                    var mine = sim.NabelObjectives.FirstOrDefault(o => o.Active
                        && o.Kind == NabelObjectiveKind.AnimaSurviveCube
                        && o.Counter == p.Id + 1);
                    return mine != null ? (Vector2)mine.Position : (Vector2)p.Position;
                }

                var orb = sim.NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSurviveOrb && o.State == 0)
                    .OrderBy(o => ((Vector2)o.Position - (Vector2)p.Position).sqrMagnitude)
                    .FirstOrDefault();
                var cubes = sim.NabelObjectives.Where(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaSurviveCube
                    && o.State == 1
                    && o.Counter == 0)
                    .OrderBy(o => o.Id)
                    .ToArray();
                int rank = sim.Players.Count(q => q.Id < p.Id && !sim.AnimaSurviveProtected(q.Id));

                if (orb != null
                    && rank < sim.NabelObjectives.Count(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSurviveOrb && o.State == 0))
                {
                    return orb.Position;
                }

                if (cubes.Length > 0)
                {
                    return cubes[Mathf.Min(rank, cubes.Length - 1)].Position;
                }

                return fallback;
            }

            if (sim.NabelMechanicKind == RaidSimulation.AnimaScreenKind)
            {
                // screen_quadra QA: step onto the own green cube to fix the line, then wait inside the square around Anima.
                // A player may carry several lines (round-robin over the four vertices): plug the nearest unfixed one next.
                var open = sim.NabelObjectives.Where(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaScreenLine
                    && o.OwnerId == p.Id
                    && o.Progress == 0)
                 .Select(o => sim.NabelObjectives.FirstOrDefault(c => c.Id == o.Counter)).Where(c => c != null)
                 .OrderBy(c => ((Vector2)c.Position - (Vector2)p.Position).sqrMagnitude).FirstOrDefault();

                // Recording pacing: hold ~2.5 s so the green cube, marker and chain line are visible before fixing.
                if (open != null)
                {
                    return sim.TickIndex - open.SpawnTick < 150 ? (Vector2)p.Position : (Vector2)open.Position;
                }

                return (Vector2)sim.Boss.Position + new Vector2((p.Id - 1.5f) * .25f, -.2f);
            }

            if (sim.NabelMechanicKind == 1)
            {
                // find_cube QA: walk toward the yellow arrow's hidden cell; the dodge rule steps off once the burst locks.
                var cube = sim.NabelObjectives.FirstOrDefault(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaFindCube
                    && o.OwnerId == p.Id);
                return cube != null ? (Vector2)cube.Position : (Vector2)p.Position;
            }

            if (sim.NabelMechanicKind == 8)
            {
                var sphere = sim.NabelObjectives.FirstOrDefault(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaSphere
                    && o.OwnerId == p.Id);

                if (sphere != null)
                {
                    return new Vector2(sphere.Direction % 2 == 1 ? -2 : 2, 0);
                }

                var tokens = sim.NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSplitPickup).ToArray();

                if (tokens.Length > 0)
                {
                    return tokens[p.Id % tokens.Length].Position;
                }

                // Only the two designated owners chase/handle spheres. Others avoid hazards
                // through the shared movement scorer instead of following another owner's ball.
                return sim.Boss.Position + new Vector2(-1.6f, 0);
            }

            if (sim.NabelMechanicKind == 9)
            {
                // Source staggered41-tile board: eight intermediate cells are enough to link the two fixed ends.
                int[] planned = { 0, 8, 17, 26, 35, 36, 37, 38, 39, 40 };

                if (sim.NabelMechanicPulse == 1)
                {
                    return RaidSimulation.AnimaCellPosition(RaidSimulation.AnimaPathStartCell);
                }

                if (sim.NabelMechanicPulse >= 2)
                {
                    var shield = sim.NabelObjectives.FirstOrDefault(o => o.Kind == NabelObjectiveKind.AnimaPathShield && o.OwnerId == p.Id);

                    if (shield == null)
                    {
                        return fallback;
                    }

                    if (shield.Active)
                    {
                        return RaidSimulation.AnimaCellPosition(RaidSimulation.AnimaPathEndCell);
                    }

                    if (shield.Progress < 0)
                    {
                        return RaidSimulation.AnimaCellPosition(RaidSimulation.AnimaPathStartCell);
                    }

                    var route = sim.AnimaYellowRoute();
                    int index = System.Array.IndexOf(route, shield.Progress);

                    if (route.Length == 0)
                    {
                        return RaidSimulation.AnimaCellPosition(RaidSimulation.AnimaPathStartCell);
                    }

                    if (index < 0)
                    {
                        index = Enumerable.Range(0, route.Length)
                            .OrderBy(i => ((Vector2)RaidSimulation.AnimaCellPosition(route[i]) - p.Position).sqrMagnitude)
                            .First();
                    }

                    return RaidSimulation.AnimaCellPosition(route[Mathf.Min(index + 1, route.Length - 1)]);
                }

                var following = sim.NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaPathMarker && o.State == 0)
                    .OrderBy(o => o.OwnerId)
                    .ToArray();
                var mark = following.FirstOrDefault(o => o.OwnerId == p.Id);
                int upcomingCycle = (sim.NabelMechanicNextPulse - sim.NabelMechanicStartTick) / RaidSimulation.AnimaPathMarkCadenceTicks - 1;
                int color = mark != null ? mark.Direction : upcomingCycle % 3 == 2 ? 1 : 0;
                var protectedCells = sim.NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPathTile
                    && (o.State == 2 || o.State == 3)
                    && o.Direction != RaidSimulation.AnimaPathStartCell
                    && o.Direction != RaidSimulation.AnimaPathEndCell)
                    .Select(o => o.Direction)
                    .OrderBy(i => i)
                    .ToArray();
                var wanted = planned.Where(cell => cell != RaidSimulation.AnimaPathStartCell && cell != RaidSimulation.AnimaPathEndCell)
                  .Select(cell => sim.NabelObjectives.First(o => o.Kind == NabelObjectiveKind.AnimaPathTile && o.Direction == cell))
                  .Where(o => color == 0 ? (o.State == 4 || o.State == 5) : o.State == 1)
                  .Select(o =>
                  {
                      Vector2 at = o.Position;
                      bool safe = color != 0
                      || PathQaRedSafePoint(o.Direction, protectedCells, out at);
                      return new
                      {
                          o,
                          at,
                          safe
                      };
                  })
                  .Where(x => x.safe).Take(2).ToArray();

                // Excess red goes to the top-right, clear of the planned diagonal/bottom path.
                if (wanted.Length == 0)
                {
                    return new Vector2(7.8f, 2.8f);
                }

                if (mark == null)
                {
                    // Preposition after lock while the locked projectile finishes its source animation.
                    Vector2 a = wanted[0].at, b = wanted[wanted.Length - 1].at;
                    return (a + b) * .5f;
                }

                if (wanted.Length == 1)
                {
                    return wanted[0].at;
                }

                int slot = System.Array.FindIndex(following, o => o.OwnerId == p.Id);

                if (following.Length >= 2)
                {
                    var first = sim.Players.First(x => x.Id == following[0].OwnerId);
                    var second = sim.Players.First(x => x.Id == following[1].OwnerId);
                    float direct = ((Vector2)first.Position - wanted[0].at).sqrMagnitude + ((Vector2)second.Position - wanted[1].at).sqrMagnitude;
                    float reverse = ((Vector2)first.Position - wanted[1].at).sqrMagnitude + ((Vector2)second.Position - wanted[0].at).sqrMagnitude;

                    if (reverse < direct)
                    {
                        slot = 1 - slot;
                    }
                }

                return wanted[Mathf.Clamp(slot, 0, wanted.Length - 1)].at;
            }

            if (sim.NabelMechanicKind == 7)
            {
                var tracker = sim.NabelObjectives.FirstOrDefault(o => o.Kind == NabelObjectiveKind.AnimaTracker
                    && o.Active
                    && o.OwnerId == p.Id);

                if (tracker != null)
                {
                    var target = sim.NabelObjectives.First(o => o.Id == tracker.Direction);
                    return target.Position;
                }

                var pickup = sim.NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaPickup && o.Active)
                    .OrderBy(o => (o.Position - p.Position).sqrMagnitude)
                    .FirstOrDefault();

                if (pickup != null)
                {
                    return pickup.Position;
                }
            }

            if (sim.NabelMechanicKind == 0)
            {
                var o = sim.NabelObjectives.FirstOrDefault(x => x.Active && x.RoomId == p.RoomId)
                    ?? sim.NabelObjectives.FirstOrDefault(x => x.Active);

                if (o != null)
                {
                    var future = (Vector2)RaidSimulation.AnimaOrbitPosition(
                        o.OwnerId,
                        sim.Players.Count,
                        sim.NabelMechanicNextPulse + RaidSimulation.AnimaLureTelegraph * 60,
                        sim.NabelMechanicStartTick);
                    return NabelQaRoomGoal(p, o.RoomId, future.normalized * 1.8f);
                }
            }

            if (sim.NabelMechanicKind == 1 && p.Id == sim.NabelMechanicTargetId)
            {
                var o = sim.NabelObjectives.FirstOrDefault(x => x.Active && x.Id == sim.NabelMechanicProgress + 1);

                if (o != null)
                {
                    return o.Position;
                }
            }

            if (sim.NabelMechanicKind == 4)
            {
                if (p.Id == sim.NabelMechanicTargetId && sim.Players.Count > 1)
                {
                    return Vector2.zero;
                }

                var danger = sim.Zones.Where(z => z.Tag == "NabelTowerExplosion" && z.Age < z.Telegraph + z.ActiveTime)
                    .Select(z => z.RoomId)
                    .Distinct()
                    .ToArray();

                if (danger.Contains(p.RoomId))
                {
                    int safe = Enumerable.Range(0, 9)
                        .Where(r => r != 4 && !danger.Contains(r))
                        .OrderBy(r => Mathf.Abs(r % 3 - p.RoomId % 3) + Mathf.Abs(r / 3 - p.RoomId / 3))
                        .FirstOrDefault();
                    return NabelQaRoomGoal(p, safe, Vector2.zero);
                }

                var o = sim.NabelObjectives.Where(x => x.Active)
                    .OrderBy(x => Mathf.Abs(x.RoomId % 3 - p.RoomId % 3) + Mathf.Abs(x.RoomId / 3 - p.RoomId / 3))
                    .FirstOrDefault();

                if (o != null)
                {
                    return NabelQaRoomGoal(p, o.RoomId, o.Position + new Vector2(-1, 0));
                }
            }

            if (sim.NabelMechanicKind == 6)
            {
                return sim.NabelCoop.QtePhase == 0 ? Vector2.zero : sim.Boss.Position + new Vector2(-1.3f, (p.Id - 1.5f) * .6f);
            }

            return fallback;
        }
    }
}
