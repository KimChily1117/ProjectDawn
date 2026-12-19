#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // action/2phase/attack_8/cube_defense_0..4 + passiveobject/2phase/attack_8 anima_sub,
    // other_cube/totem_cube, manager, antimatter. Spec: Research/anima-phase2-sector/ANIMA2-SPEC-20261109.md
    //  * Each player is alone in a personal room with a rotating cube (Dice objective, 4 fills).
    //  * The room's Anima clone aims an ARC RING (Min 150, Max 2200 px, warning 1500 ms; the aim follows
    //    the player for the first 500 ms, then locks) and sweeps it outward in 8 bands, 80 ms apart.
    //    The arc narrows with the player's fill count: 100/70/40/20 degrees (anima_custom_00).
    //    A cube inside a band is filled once per attack (cube_check disables after the first hit).
    //  * manager_custom_00 keeps dropping antimatter: every 1000 ms near the player (+-100,+-50 px)
    //    and every 400 ms at a random room position; 1000 ms rise, then a 1000 ms SIZE200 warning.
    // Pixel->world: until v131 the 1075 px half-span mapped onto Dawn's 9-unit arena half-width (119.4 px a unit); v132: the map
    // at 1:1 (56 x 32 px a unit) -- every length below keeps its map px. Damage values and the room orbit geometry remain Dawn tuning.
    public partial class RaidSimulation
    {
        public const int AnimaCubePulseTicks = 150, AnimaCubeWarningTicks = 90, AnimaCubeAimTicks = 30, AnimaCubeBands = 8;
        public const float AnimaCubeBandSeconds = .08f, AnimaCubeArcInner = 75f / Anima2PxX; // Min 150 (was .63 unit)
        public static float AnimaCubeArcStep => (AnimaLureRange - AnimaCubeArcInner) / AnimaCubeBands;

        public static float AnimaCubeArcAngle(int filled) => filled <= 0 ? 100f : filled == 1 ? 70f : filled == 2 ? 40f : 20f;
        public const int AnimaBombNearTicks = 60, AnimaBombRandomTicks = 24, AnimaBombRiseTicks = 60, AnimaBombFallTicks = 60;
        public const float AnimaBombRadius = 100f / Anima2PxX, // SIZE200 (was .84 unit)
          AnimaBombDamage = 10f;

        static float AnimaHeadingTo(Vector2 p, int facing) => p.sqrMagnitude > .000001f
            ? (float)(Math.Atan2(p.y, p.x) * 180 / Math.PI)
            : (facing < 0 ? 180f : 0f);

        void SpawnAnimaCubeArc(PlayerState p, NabelObjective cube)
        {
            int group = NabelMechanicPulse;
            float heading = AnimaHeadingTo(p.Position, p.Facing), angle = AnimaCubeArcAngle(cube.Progress);
            float end = 0;
            var warning = new AttackZone
            {
                Shape = ZoneShape.Sector,
                Center = Vector2.zero,
                Radius = AnimaLureRange,
                InnerRadius = AnimaCubeArcInner,
                RotationDegrees = heading,
                AngleDegrees = angle,
                Telegraph = AnimaCubeWarningTicks * FixedStep,
                ActiveTime = 0,
                Recovery = 0,
                Damage = 0,
                Tag = "NabelAnimaArcWarning",
                TargetId = p.Id,
                SourceAction = group
            };
            AddEnemy(warning, 0, ref end);
            warning.RoomId = p.RoomId;

            for (int i = 0; i < AnimaCubeBands; i++)
            {
                var band = new AttackZone
                {
                    Shape = ZoneShape.Sector,
                    Center = Vector2.zero,
                    Radius = AnimaCubeArcInner + (i + 1) * AnimaCubeArcStep,
                    InnerRadius = AnimaCubeArcInner + i * AnimaCubeArcStep,
                    RotationDegrees = heading,
                    AngleDegrees = angle,
                    Telegraph = AnimaCubeWarningTicks * FixedStep + i * AnimaCubeBandSeconds,
                    ActiveTime = FixedStep * 2,
                    Recovery = .6f,
                    Damage = 18,
                    Tag = "NabelAnimaLure",
                    TargetId = p.Id,
                    SourceAction = group,
                    HitIndex = i
                };
                AddEnemy(band, 0, ref end);
                band.RoomId = p.RoomId;
            }
        }

        void UpdateAnimaCubeDefense()
        {
            // TIME FOR ARC ANGLE TO FOLLOW TARGET = warning_time - 1000 ms: aim follows for the first 500 ms.
            foreach (var z in Zones.Where(z => (z.Tag == "NabelAnimaArcWarning" || z.Tag == "NabelAnimaLure")
                && z.Age >= 0
                && z.Age < AnimaCubeAimTicks * FixedStep))
            {
                var p = Players.FirstOrDefault(x => x.Id == z.TargetId && x.Hp > 0 && x.RoomId == z.RoomId);

                if (p != null)
                {
                    z.RotationDegrees = AnimaHeadingTo(p.Position, p.Facing);
                }
            }

            int t = TickIndex - NabelMechanicStartTick;

            if (t <= 0)
            {
                return;
            }

            foreach (var cube in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.Dice).ToArray())
            {
                var p = Players.FirstOrDefault(x => x.Id == cube.OwnerId && x.Hp > 0 && !x.Departed && x.RoomId == cube.RoomId);

                if (p == null)
                {
                    continue;
                }

                if (t % AnimaBombNearTicks == 0)
                {
                    SpawnAnimaBomb(
                        p.Position + new Vector2(
                            ((int)(NextRandom() % 201) - 100) / Anima2PxX,
                            ((int)(NextRandom() % 101) - 50) / Anima2PxY),
                        cube.RoomId);
                }

                if (t % AnimaBombRandomTicks == 0)
                {
                    SpawnAnimaBomb(
                        new Vector2(
                            (-8f + (NextRandom() % 1601) / 100f) * 119.4f / Anima2PxX,
                            (-2.5f + (NextRandom() % 501) / 100f) * 66.7f / Anima2PxY),
                        cube.RoomId);
                }
            }
        }

        void SpawnAnimaBomb(Vector2 at, int room)
        {
            at = Anima2RoomClamp(at); // v132 the map's movable box
            float end = 0;
            var bomb = Circle(at, AnimaBombRadius, AnimaBombFallTicks * FixedStep, .05f, .4f, AnimaBombDamage, "NabelAnimaBomb");
            AddEnemy(bomb, AnimaBombRiseTicks * FixedStep, ref end);
            bomb.RoomId = room;
        }
    }
}
