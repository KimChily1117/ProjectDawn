#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // action/2phase/attack_9/cube_big_survive_0..6 + passiveobject/2phase/attack_9 (Safe_Cube orb, Shield,
    // WarningMask, BigCube, Manager, Antimatter). Three rounds, each ending in a ScreenKick that strikes every
    // player who has neither a Shield nor a big cube to themself:
    //  * round 1: 1 WarningMask/BigCube (mode 0) + 3 orbs; round 2: 2 cubes (modes 1,2) + 2 orbs;
    //    round 3: 3 cubes (modes 3,4,5) + 1 orb. Orb spawn boxes are the ACT rr() ranges.
    //  * WarningMask circle: starts at the map centre, Clositer_Red SIZE 450 growing to x1.5, 2600 ms, moves for
    //    2000 ms by mode (0 left, 1 right, 2 left-up, 3 right-up, 4 down, 5 stays). BigCube falls 2400 ms (+80 ms
    //    slam) onto it and strikes DIAMETER 600. Landed: exactly one player inside the cube footprint is
    //    invincible (IMPROVED INVINCIBLE 150 ms every 100 ms); two or more are all shoved out (SUPER DAMAGE).
    //  * Safe_Cube orb: GREEN SIZE 110; the nearest player within 50 px without an orb/shield takes it -> Shield.
    //    Orbs vanish after 10000 ms; shields end at the kick.
    //  * Manager: every 400 ms one antimatter in each map half (x 100-646 / 846-1493, y 228-515) unless within
    //    300 px of a cube; every 1500 ms two random players are targeted. Antimatter: scale rr(220,300) diameter,
    //    1400 ms warning then a 200 ms drop. Kick times follow the HSBC screen-effect spans (4910/4580/5180 ms).
    // Pixel->world uses the attack_10 mapping (centre 778,412; v132: 56 / 32 px per unit, the map at 1:1). Damage is Dawn tuning.
    public partial class RaidSimulation
    {
        public static readonly int[] AnimaSurviveSpawnTicks = { 18, 0, 0 }, AnimaSurviveKickTicks = { 306, 258, 306 };
        public const int AnimaSurviveRoundGapTicks = 36, AnimaSurviveMoveTicks = 120, AnimaSurviveLandTicks = 149, AnimaSurviveOrbLifeTicks = 600;
        public const int AnimaSurviveDropTicks = 24, AnimaSurviveTargetTicks = 90, AnimaSurviveBombDelayTicks = 42;
        public const float AnimaSurviveLandRadiusPx = 300f, AnimaSurviveOrbPickPx = 50f, AnimaSurviveBombAvoidPx = 300f;
        public const float AnimaSurviveKickDamage = 60f, AnimaSurviveLandDamage = 24f, AnimaSurviveBombDamage = 10f;
        public static readonly Vector2 AnimaSurviveCubeHalf = new Vector2(140f / Anima2PxX, 110f / Anima2PxY);

        public static int AnimaSurviveRoundStart(int round)
        {
            int t = AnimaSurviveSpawnTicks[0];

            for (int r = 0; r < round; r++)
            {
                t += AnimaSurviveKickTicks[r] + AnimaSurviveRoundGapTicks;
            }

            return t;
        }
        public static int AnimaSurviveTotalTicks => AnimaSurviveRoundStart(2) + AnimaSurviveKickTicks[2] + 60;

        // Floor-circle footprint. v132: the source floor depth 0.29 (as every 1:1 room's CIRCLE / [DISTANCE]; until v131 a Dawn 0.5 ellipse).
        public static Vector2 AnimaSurviveEllipse(float radiusPx) => new Vector2(radiusPx / Anima2PxX, radiusPx * .29f / Anima2PxY);

        int AnimaSurviveRr(int a, int b) => a + (int)(NextRandom() % (uint)(b - a + 1));

        Vector2 AnimaSurvivePx(float x, float y) => AnimaFindPixelToWorld(x, y);

        void SetupAnimaSurvive()
        {
            NabelObjectives.Clear();
            NabelMechanicPulse = -1;
            NabelMechanicEndTick = TickIndex + AnimaSurviveTotalTicks;
            NabelMechanicNextPulse = TickIndex + AnimaSurviveRoundStart(0);
        }

        void SpawnAnimaSurviveRound(int round)
        {
            int[][] modes = { new[] { 0 }, new[] { 1, 2 }, new[] { 3, 4, 5 } };

            foreach (int mode in modes[round])
            {
                float x = 778, y = 412;

                if (mode == 0 || mode == 2)
                {
                    x = Mathf.Clamp(x - AnimaSurviveRr(200, 800), 200, 1400);
                }

                if (mode == 1 || mode == 3)
                {
                    x = Mathf.Clamp(x + AnimaSurviveRr(200, 800), 200, 1400);
                }

                if (mode == 4)
                {
                    x = Mathf.Clamp(x + AnimaSurviveRr(-200, 200), 200, 1400);
                }

                if (mode <= 1)
                {
                    y = Mathf.Clamp(y + AnimaSurviveRr(-100, 100), 240, 520);
                }
                else if (mode <= 3)
                {
                    y = Mathf.Clamp(y + AnimaSurviveRr(-100, 100), 240, 380);
                }
                else if (mode == 4)
                {
                    y = Mathf.Clamp(y + AnimaSurviveRr(100, 200), 453, 516);
                }

                var cube = new NabelObjective
                {
                    Id = NabelObjectives.Count + 1,
                    Kind = NabelObjectiveKind.AnimaSurviveCube,
                    Anchor = Vector2.zero,
                    Position = Vector2.zero,
                    Destination = AnimaSurvivePx(x, y),
                    OwnerId = -1,
                    Required = 0,
                    Hp = 1,
                    MaxHp = 1,
                    SpawnTick = TickIndex,
                    StateStartTick = TickIndex,
                    Variant = mode,
                    Direction = round
                };
                NabelObjectives.Add(cube);
                float end = 0;
                var land = Ellipse(
                    Vector2.zero,
                    AnimaSurviveEllipse(AnimaSurviveLandRadiusPx),
                    AnimaSurviveLandTicks * FixedStep,
                    FixedStep * 2,
                    .3f,
                    AnimaSurviveLandDamage,
                    "NabelAnimaBigCubeLand");
                land.SourceAction = cube.Id;
                AddEnemy(land, 0, ref end);
                land.RoomId = BossRoom;
            }

            int orbs = 3 - round;

            for (int i = 0; i < orbs; i++)
            {
                Vector2 at;

                if (round == 0)
                {
                    at = i == 0
                        ? AnimaSurvivePx(AnimaSurviveRr(215, 557), AnimaSurviveRr(225, 330))
                        : i == 1
                            ? AnimaSurvivePx(AnimaSurviveRr(1031, 1379), AnimaSurviveRr(225, 330))
                            : AnimaSurvivePx(AnimaSurviveRr(215, 1379), AnimaSurviveRr(450, 514));
                }
                else if (round == 1)
                {
                    at = i == 0
                        ? AnimaSurvivePx(AnimaSurviveRr(215, 557), AnimaSurviveRr(225, 330))
                        : AnimaSurvivePx(AnimaSurviveRr(1031, 1379), AnimaSurviveRr(225, 330));
                }
                else
                {
                    at = AnimaSurvivePx(AnimaSurviveRr(490, 1128), AnimaSurviveRr(292, 486));
                }

                NabelObjectives.Add(new NabelObjective
                {
                    Id = NabelObjectives.Count + 1,
                    Kind = NabelObjectiveKind.AnimaSurviveOrb,
                    Position = at,
                    Anchor = at,
                    Destination = at,
                    OwnerId = -1,
                    Required = 0,
                    Hp = 1,
                    MaxHp = 1,
                    SpawnTick = TickIndex,
                    StateStartTick = TickIndex,
                    Direction = round
                });
            }

            Emit("NabelAnimaSurviveRound", Boss.Position, round, -1);
        }
        // Regular (non-groggy) pattern, but the original keeps all three kick rounds running: no stagger cut-off.
        public bool AnimaSurviveRunning => IsNabel && NabelMechanicKind == 2 && TickIndex < NabelMechanicEndTick;

        public bool AnimaSurviveProtected(int playerId) => NabelMechanicKind == 2 && NabelObjectives.Any(o => o.Active && (
         o.Kind == NabelObjectiveKind.AnimaSurviveOrb && o.State == 1 && o.OwnerId == playerId ||
         o.Kind == NabelObjectiveKind.AnimaSurviveCube && o.State == 1 && o.Counter == playerId + 1));

        void UpdateAnimaSurvive()
        {
            int t = TickIndex - NabelMechanicStartTick;
            int round = -1;

            for (int r = 2; r >= 0; r--)
            {
                if (t >= AnimaSurviveRoundStart(r))
                {
                    round = r;
                    break;
                }
            }

            if (round > NabelMechanicPulse)
            {
                NabelMechanicPulse = round;
                SpawnAnimaSurviveRound(round);
            }

            if (round < 0)
            {
                return;
            }

            int roundT = t - AnimaSurviveRoundStart(round);

            // WarningMask movement (2000 ms) carries the falling cube and its landing strike.
            foreach (var cube in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSurviveCube))
            {
                int age = TickIndex - cube.SpawnTick;

                if (cube.State == 0)
                {
                    float k = Mathf.Clamp(age / (float)AnimaSurviveMoveTicks, 0f, 1f);
                    cube.Position = cube.Anchor + (cube.Destination - cube.Anchor) * k;
                    var land = Zones.FirstOrDefault(z => z.Tag == "NabelAnimaBigCubeLand" && z.SourceAction == cube.Id);

                    if (land != null)
                    {
                        land.Center = cube.Position;
                    }

                    if (age >= AnimaSurviveLandTicks)
                    {
                        cube.State = 1;
                        cube.StateStartTick = TickIndex;
                        Emit("NabelAnimaBigCubeLanded", cube.Position, cube.Id, -1);
                    }

                    continue;
                }

                // BigCube custom_01: one occupant hides (invincible), a crowd is shoved out.
                var inside = Players.Where(p => p.Hp > 0
                    && !p.Departed
                    && p.RoomId == BossRoom
                    && Math.Abs(p.Position.x - cube.Position.x) <= AnimaSurviveCubeHalf.x
                    && Math.Abs(p.Position.y - cube.Position.y) <= AnimaSurviveCubeHalf.y)
                    .ToArray();

                if (inside.Length == 1)
                {
                    cube.Counter = inside[0].Id + 1;
                    inside[0].Invulnerable = Mathf.Max(inside[0].Invulnerable, .25f);
                }
                else if (inside.Length > 1)
                {
                    cube.Counter = 0;

                    foreach (var p in inside)
                    {
                        var away = p.Position - cube.Position;

                        if (away.sqrMagnitude < .0001f)
                        {
                            away = new Vector2(p.Id % 2 == 0 ? -1 : 1, 0);
                        }

                        p.Position = ArenaMove(
                            p.Position,
                            cube.Position + away.normalized * (AnimaSurviveCubeHalf.x + 34f / Anima2PxX)); // v132 the room box; 34 px past the edge (was .6 unit)p.StunTime=.2f;CancelPlayerAction(p);
                        Emit("NabelAnimaBigCubePush", p.Position, cube.Id, p.Id);
                    }
                }
                else
                {
                    cube.Counter = 0;
                }
            }

            // Safe_Cube orbs: nearest unshielded player within 50 px.
            foreach (var orb in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSurviveOrb && o.State == 0)
                .ToArray())
            {
                if (TickIndex - orb.SpawnTick >= AnimaSurviveOrbLifeTicks)
                {
                    orb.Active = false;
                    continue;
                }

                var taker = Players.Where(p => p.Hp > 0
                    && !p.Departed
                    && p.RoomId == BossRoom
                    && !AnimaSurviveProtected(p.Id)
                    && AnimaFindPixelDistance(p.Position, orb.Position) <= AnimaSurviveOrbPickPx)
                 .OrderBy(p => AnimaFindPixelDistance(p.Position, orb.Position)).FirstOrDefault();

                if (taker != null)
                {
                    orb.State = 1;
                    orb.OwnerId = taker.Id;
                    orb.StateStartTick = TickIndex;
                    Emit("NabelAnimaSurviveShield", taker.Position, orb.Id, taker.Id);
                }
            }

            foreach (var orb in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSurviveOrb && o.State == 1))
            {
                var owner = Players.FirstOrDefault(p => p.Id == orb.OwnerId);

                if (owner != null)
                {
                    orb.Position = owner.Position;
                }
            }

            // Manager: antimatter rain and two targeted players, until the round's kick.
            if (roundT < AnimaSurviveKickTicks[round])
            {
                if (roundT % AnimaSurviveDropTicks == 0)
                {
                    SpawnAnimaSurviveBomb(AnimaSurvivePx(AnimaSurviveRr(100, 646), AnimaSurviveRr(228, 515)));
                    SpawnAnimaSurviveBomb(AnimaSurvivePx(AnimaSurviveRr(846, 1493), AnimaSurviveRr(228, 515)));
                }

                if (roundT % AnimaSurviveTargetTicks == 0)
                {
                    var alive = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom).ToList();

                    for (int n = 0; n < 2 && alive.Count > 0; n++)
                    {
                        var p = alive[(int)(NextRandom() % (uint)alive.Count)];
                        alive.Remove(p);
                        SpawnAnimaSurviveBomb(p.Position + new Vector2(
                            AnimaSurviveRr(-200, 200) / Anima2PxX,
                            AnimaSurviveRr(-100, 100) / Anima2PxY));
                    }
                }
            }

            if (roundT == AnimaSurviveKickTicks[round])
            {
                AnimaSurviveKick(round);
            }

            if (roundT == AnimaSurviveKickTicks[round] + 3)
            {
                AnimaSurviveClearRound();
            }
        }

        void SpawnAnimaSurviveBomb(Vector2 at)
        {
            foreach (var c in NabelObjectives)
            {
                if (c.Active
                    && c.Kind == NabelObjectiveKind.AnimaSurviveCube
                    && AnimaFindPixelDistance(c.Position, at) < AnimaSurviveBombAvoidPx)
                {
                    return;
                }
            }

            at = Anima2RoomClamp(at); // v132 the map's movable box (was +-8.6 x +-2.7 units)
            float diameter = AnimaSurviveRr(220, 300), end = 0;
            var bomb = Circle(at, diameter * .5f / Anima2PxX, 1.6f, .05f, .4f, AnimaSurviveBombDamage, "NabelAnimaBomb");
            AddEnemy(bomb, AnimaSurviveBombDelayTicks * FixedStep, ref end);
            bomb.RoomId = BossRoom;
        }

        // ScreenKick: three APPEND HITs on everyone without a Shield (or a cube of their own), then the round clears.
        void AnimaSurviveKick(int round)
        {
            float end = 0;
            var kick = Box(Anima2RoomCentre, Anima2RoomHalf, 0, FixedStep * 2, .4f, AnimaSurviveKickDamage, "NabelAnimaKick");
            AddEnemy(kick, 0, ref end);
            kick.RoomId = BossRoom;
            Emit("NabelAnimaKick", Boss.Position, round, -1);
        }

        // Called one tick after the kick resolved: shields burst, cubes explode, orbs fade.
        void AnimaSurviveClearRound()
        {
            foreach (var o in NabelObjectives.Where(o => o.Active
                && (o.Kind == NabelObjectiveKind.AnimaSurviveCube || o.Kind == NabelObjectiveKind.AnimaSurviveOrb)))
            {
                o.Active = false;
                Emit(
                    o.Kind == NabelObjectiveKind.AnimaSurviveCube ? "NabelAnimaBigCubeEnd" : "NabelAnimaSurviveShieldEnd",
                    o.Position,
                    o.Id,
                    o.OwnerId);
            }
        }
    }
}
