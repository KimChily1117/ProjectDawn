#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // action/2phase/attack_10/find_cube_0..3 + passiveobject/2phase/attack_10 main_manager, floor/manager,
    // engravedanima_sub, find_manager, find_antimatter, target_warning, safe_cube, shield/checker.
    //  * main_custom_00: seats 0/2 move to map 6 and seats 1/3 to map 7, at x 677/879, y 412 (two per dark map).
    //  * floor/manager: six distinct safe-cube cells per map, grid_x 3..8 (all distinct), grid_y 2..5
    //    (distinct within cubes 1-3 and within 4-6). Tile (gx,row) sits at x -124-78(row-1)+200gx, y 130+70row.
    //    Cubes 0-2 belong to the map's first player, 3-5 to the second, found in order (c:cube_count_Np).
    //  * Every 2500 ms (find_manager life) the sub-Anima sends a finder cube: a YELLOW ARC RING (size 250,
    //    20 deg, min 150, 1900 ms) points from the player to the player's hidden cube, and target_warning puts a
    //    red SIZE200 circle on the player that follows for 1300 ms and bursts at 2000 ms.
    //  * safe_cube basic: standing within 130 px for 500 ms raises the WarningBox_LineUp2 pillar (leave 80 px cancels).
    //  * The burst landing on the hidden cube finds it (floor turns violet). Three finds -> checker success, shield.
    //  * Main2_Time 40000 ms. Timeout: players without a shield take the fail attack; groggy if anyone succeeded.
    // Pixel->world: map centre 778, 412; v132: 56 x 32 px per unit (the source map at 1:1, RaidSimulation.AnimaLow.cs Anima2*;
    //  until v131 119.4 / 66.7).
    public partial class RaidSimulation
    {
        public const int AnimaFindTicks = 2400, AnimaFindPulseTicks = 150, AnimaFindFirstPulseTicks = 90, AnimaFindRequired = 3;
        public const int AnimaFindFollowTicks = 78, AnimaFindHintTicks = 30;
        public const float AnimaFindBoomSeconds = 2f, AnimaFindBoomRadius = 100f / Anima2PxX, AnimaFindDamage = 12f, AnimaFindFailDamage = 30f;
        public const float AnimaFindHintPixels = 130f, AnimaFindHintOutPixels = 80f, AnimaFindHitPixels = 130f;
        public static readonly int[] AnimaFindRooms = { 3, 5 };

        public static Vector2 AnimaFindPixelToWorld(float x, float y) => new Vector2(
            (x - Anima2CentreX) / Anima2PxX,
            (Anima2CentreY - y) / Anima2PxY);

        public static float AnimaFindPixelDistance(Vector2 a, Vector2 b)
        {
            float dx = (a.x - b.x) * Anima2PxX, dy = (a.y - b.y) * Anima2PxY;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public static Vector2 AnimaFindCellWorld(int gx, int row) => AnimaFindPixelToWorld(
            -124f - 78f * (row - 1) + 200f * gx,
            130f + 70f * row);

        // Deterministic stand-in for the manager's randomRange/randomRangeExcept draws, seeded by the server.
        public static void AnimaFindCell(int seed, int cube, out int gx, out int row)
        {
            uint s = (uint)seed * 2654435761u + 12345u;

            uint Next()
            {
                s = s * 1103515245u + 12345u;
                return s >> 8;
            }

            int[] xs = { 3, 4, 5, 6, 7, 8 };

            for (int i = 5; i > 0; i--)
            {
                int j = (int)(Next() % (uint)(i + 1));
                (xs[i], xs[j]) = (xs[j], xs[i]);
            }

            int[] a = { 2, 3, 4, 5 }, b = { 2, 3, 4, 5 };

            for (int i = 3; i > 0; i--)
            {
                int j = (int)(Next() % (uint)(i + 1));
                (a[i], a[j]) = (a[j], a[i]);
            }

            for (int i = 3; i > 0; i--)
            {
                int j = (int)(Next() % (uint)(i + 1));
                (b[i], b[j]) = (b[j], b[i]);
            }

            gx = xs[cube];
            row = cube < 3 ? a[cube] : b[cube - 3];
        }

        // Objective layout: Direction = slot in the map (0/1), Variant = map seed, Progress = cubes found.
        public static Vector2 AnimaFindCubePosition(NabelObjective o, int index)
        {
            AnimaFindCell(o.Variant, o.Direction * 3 + Math.Min(index, 2), out int gx, out int row);
            return AnimaFindCellWorld(gx, row);
        }

        void SetupAnimaFind()
        {
            int[] seeds = { (int)(NextRandom() & 0x7fffffff), (int)(NextRandom() & 0x7fffffff) };

            for (int i = 0; i < NabelObjectives.Count; i++)
            {
                var o = NabelObjectives[i];
                var p = Players[o.OwnerId];
                int map = p.Id % 2, slot = p.Id / 2 % 2;
                o.RoomId = AnimaFindRooms[map];
                o.Direction = slot;
                o.Variant = seeds[map];
                o.Required = AnimaFindRequired;
                o.Anchor = o.Position = o.Destination = AnimaFindCubePosition(o, 0);
                NabelMoveRoom(p, o.RoomId);
                p.Position = AnimaFindPixelToWorld(slot == 0 ? 677f : 879f, 412f);
            }

            NabelMechanicEndTick = TickIndex + AnimaFindTicks;
            NabelMechanicNextPulse = TickIndex + AnimaFindFirstPulseTicks;
        }

        void UpdateAnimaFind()
        {
            // target_warning: the red circle follows its player for 1300 ms, then holds its spot.
            foreach (var z in Zones.Where(z => z.Tag == "NabelAnimaFindBoom" && z.Age < AnimaFindFollowTicks * FixedStep))
            {
                var p = Players.FirstOrDefault(x => x.Id == z.TargetId && x.Hp > 0 && x.RoomId == z.RoomId);

                if (p != null)
                {
                    z.Center = p.Position;
                }
            }

            foreach (var o in NabelObjectives.Where(o => o.Active))
            {
                var p = Players.FirstOrDefault(x => x.Id == o.OwnerId);

                if (p == null)
                {
                    continue;
                }

                float d = p.RoomId == o.RoomId && p.Hp > 0 ? AnimaFindPixelDistance(p.Position, o.Position) : float.MaxValue;

                // safe_cube DISTANCE CHECK <=130 -> TARGET CASTING 500 ms -> pillar; DISTANCE >80 cancels.
                if (o.State == 0 && d <= AnimaFindHintPixels)
                {
                    o.State = 1;
                    o.StateStartTick = TickIndex;
                }
                else if (o.State == 1 && d > AnimaFindHintOutPixels)
                {
                    o.State = 0;
                }
                else if (o.State == 1 && TickIndex - o.StateStartTick >= AnimaFindHintTicks)
                {
                    o.State = 2;
                    o.StateStartTick = TickIndex;
                }
                else if (o.State == 2 && d > AnimaFindHintOutPixels)
                {
                    o.State = 0;
                    o.StateStartTick = TickIndex;
                }
            }

            if (TickIndex < NabelMechanicNextPulse)
            {
                return;
            }

            NabelMechanicNextPulse = TickIndex + AnimaFindPulseTicks;
            NabelMechanicPulse++;

            foreach (var o in NabelObjectives.Where(o => o.Active))
            {
                var p = Players.FirstOrDefault(x => x.Id == o.OwnerId && x.Hp > 0 && !x.Departed && x.RoomId == o.RoomId);

                if (p == null)
                {
                    continue;
                }

                float end = 0;
                var z = Circle(
                    p.Position,
                    AnimaFindBoomRadius,
                    AnimaFindBoomSeconds,
                    FixedStep * 2,
                    1f,
                    AnimaFindDamage,
                    "NabelAnimaFindBoom");
                z.TargetId = p.Id;
                z.SourceAction = NabelMechanicPulse;
                AddEnemy(z, 0, ref end);
                z.RoomId = o.RoomId;
            }
        }

        bool ResolveAnimaFindImpact(AttackZone zone)
        {
            if (zone.Tag != "NabelAnimaFindBoom")
            {
                return false;
            }

            foreach (var o in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaFindCube).ToArray())
            {
                if (zone.RoomId != o.RoomId || (zone.TargetId >= 0 && zone.TargetId != o.OwnerId && zone.SourceAction > 0))
                {
                    continue;
                }

                if (HasHit(zone, -1000 - o.Id) || AnimaFindPixelDistance(zone.Center, o.Position) > AnimaFindHitPixels)
                {
                    continue;
                }

                MarkHit(zone, -1000 - o.Id);
                Emit("NabelAnimaFindCube", o.Position, o.Progress, o.OwnerId);
                Events[Events.Count - 1].RoomId = o.RoomId;
                o.State = 0;
                o.StateStartTick = TickIndex;
                AdvanceNabelObjective(o);

                if (o.Active)
                {
                    o.Position = o.Destination = AnimaFindCubePosition(o, o.Progress);
                }
                else
                {
                    Emit("NabelAnimaFindShield", Players[o.OwnerId].Position, o.OwnerId, o.OwnerId);
                    Events[Events.Count - 1].RoomId = o.RoomId;
                }

                if (!NabelMajorMechanicActive)
                {
                    break;
                }
            }

            return true;
        }

        // find_cube_2: timeout. Shieldless players are struck; any success still sends Anima to groggy.
        bool FinishAnimaFindTimeout()
        {
            if (NabelMechanicKind != 1 || !NabelObjectives.Any(o => o.Kind == NabelObjectiveKind.AnimaFindCube && !o.Active))
            {
                return false;
            }

            foreach (var o in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaFindCube))
            {
                var p = Players.FirstOrDefault(x => x.Id == o.OwnerId && x.Hp > 0 && !x.Departed);

                if (p == null)
                {
                    continue;
                }

                p.Hp = Mathf.Max(1, p.Hp - AnimaFindFailDamage);
                Emit("NabelAnimaFindFail", p.Position, AnimaFindFailDamage, p.Id);
            }

            CompleteNabelMechanic();
            return true;
        }
    }
}
