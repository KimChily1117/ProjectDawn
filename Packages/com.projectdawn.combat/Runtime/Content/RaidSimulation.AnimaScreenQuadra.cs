#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // action/2phase/attack_7/screen_quadra.act + passiveobject/2phase/ScreenAttack (109129109) + ScreenGuided (109129110).
    //  * Cast (Attack_7_1.ani, 6780 ms, UNINTERRUPTIBLE): Anima leaps to rr(400,1000) x rr(320,450) px over frames 1-6;
    //    o:att_7_angle = random 0..45. At frame 12 (1620 ms) one ScreenAttack per party seat 0..3 FOLLOWS its target with
    //    o:angle = -90/+90/0/180 + att_7_angle and o:time 10000, and its ScreenGuided cube is thrown to Anima +120 y /
    //    -120 y / +200 x / -200 x px (ypos clamped 260..550, uniform 180 ms move, ready on frame 3).
    //  * ScreenGuided: GREEN SIMPLE WARNING SIZE 200 + chain line, ONLY for its seat. Every 100 ms the ScreenAttack checks
    //    its ready cube within 100 px: it teleports onto the cube and stops following (target fixed).
    //  * ScreenAttack start 480 ms -> loop o:time 10000 ms -> end (gold line). End frame 1 (1200 ms): RECT 2000x2000 at
    //    o:angle with no offset = the half plane on the o:angle side of the line (source rotation is CCW on screen; the
    //    sprite line itself runs perpendicular). With all four lines fixed the outward half planes leave only the
    //    rotated square around Anima safe; an unfixed line passes through its wandering target instead.
    //  * Hits apply BURST unless the player is PARRYING -> Dawn: GuardCue 2 (Tab blocks). Damage is Dawn tuning.
    // Pixel<->world uses the attack_10 mapping (centre 778,412; v132: 56 / 32 px per unit, the map at 1:1 -- was 119.4 / 66.7; world y up).
    public partial class RaidSimulation
    {
        public const int AnimaScreenKind = 11;
        public const int AnimaScreenLeapTicks = 36, AnimaScreenSpawnTicks = 97, AnimaScreenStartTicks = 29, AnimaScreenLoopTicks = 600;
        public const int AnimaScreenHitTicks = 72, AnimaScreenTailTicks = 48, AnimaScreenGuidedReadyTicks = 11, AnimaScreenCheckTicks = 6;
        // Until v131 Dawn drew actors at about twice the source-pixel scale of the squeezed arena and the line/cube art kept that factor;
        //  v132: the map is 1:1, the art is drawn at its own size.
        public const float AnimaScreenVisualScale = 1f;
        // User rule (v64): the four lines always close a diamond (a square turned 45 degrees). Each cube is a diamond vertex
        // (top/bottom/left/right, same distance), its line runs along the next edge: source seat angles -90/+90/0/180 with
        // att_7_angle fixed at 45 are exactly the edge normals. Lines are dealt to the vertices round-robin, so a party of
        // four takes one each and a solo player must plug all four. The radius uses the arena's full depth (Dawn's arena is
        // much shallower than the source map), and Anima lands on the depth centre so every vertex is reachable.
        // v65 (user): the diamond is three times larger (vertex 519 px). Its top/bottom vertices then lie beyond Dawn's
        // shallow arena, so each cube sits on its own edge at the reachable depth +/-AnimaScreenCubeDepthPx instead; the line
        // through it along that edge closes the same diamond.
        public const float AnimaScreenDiamondPx = 173f * 3f, AnimaScreenCubeDepthPx = 140f, AnimaScreenCentreY = 412f;
        public const float AnimaScreenFixPx = 100f, AnimaScreenDamage = 35f;
        public const string AnimaScreenLineTag = "NabelAnimaScreenLine";
        public static int AnimaScreenEndAt => AnimaScreenSpawnTicks + AnimaScreenStartTicks + AnimaScreenLoopTicks;
        public static int AnimaScreenTotalTicks => AnimaScreenEndAt + AnimaScreenHitTicks + AnimaScreenTailTicks;
        public static readonly float[] AnimaScreenSeatAngle = { -90f, 90f, 0f, 180f };
        public static readonly Vector2[] AnimaScreenSeatOffsetPx ={ // map px, +y down: bottom->right, top->left, right->top, left->bottom edges
   new Vector2(AnimaScreenDiamondPx-AnimaScreenCubeDepthPx,AnimaScreenCubeDepthPx),new Vector2(
       -(AnimaScreenDiamondPx-AnimaScreenCubeDepthPx),
       -AnimaScreenCubeDepthPx),
   new Vector2(AnimaScreenDiamondPx-AnimaScreenCubeDepthPx,-AnimaScreenCubeDepthPx),new Vector2(
       -(AnimaScreenDiamondPx-AnimaScreenCubeDepthPx),
       AnimaScreenCubeDepthPx)};
        // Diamond vertex each line runs toward (map px, +y down), for tests and QA.
        public static readonly Vector2[] AnimaScreenNextVertexPx =
        {
            new Vector2(AnimaScreenDiamondPx, 0),
            new Vector2(-AnimaScreenDiamondPx, 0),
            new Vector2(0, -AnimaScreenDiamondPx),
            new Vector2(0, AnimaScreenDiamondPx)
        }; // map px, +y down
        public int AnimaScreenAngle;
        public Vector2 AnimaScreenBossFrom, AnimaScreenBossTo;
        public bool AnimaScreenRunning => IsNabel && NabelMechanicKind == AnimaScreenKind && TickIndex < NabelMechanicEndTick;

        static float AnimaScreenPxX(Vector2 w) => w.x * Anima2PxX + Anima2CentreX;

        static float AnimaScreenPxY(Vector2 w) => Anima2CentreY - w.y * Anima2PxY;

        public static Vector2 AnimaScreenNormal(float degrees)
        {
            double r = degrees * Math.PI / 180;
            return new Vector2((float)Math.Cos(r), (float)Math.Sin(r));
        }

        // Signed distance (px, y-up) of the far edge of a hurtbox past the line along o:angle; >0 means inside the struck half.
        public static float AnimaScreenSide(Vector2 line, float degrees, Vector2 target, Vector2 halfSize)
        {
            var n = AnimaScreenNormal(degrees);
            float dx = (target.x - line.x) * Anima2PxX, dy = (target.y - line.y) * Anima2PxY;
            return dx * n.x + dy * n.y + Math.Abs(n.x) * halfSize.x * Anima2PxX + Math.Abs(n.y) * halfSize.y * Anima2PxY;
        }

        public static bool AnimaScreenIntersects(AttackZone zone, Vector2 target, Vector2 halfSize) => AnimaScreenSide(
            zone.Center,
            zone.RotationDegrees,
            target,
            halfSize) > 0f;

        int AnimaScreenRr(int a, int b) => a + (int)(NextRandom() % (uint)(b - a + 1));

        void BeginAnimaScreen()
        {
            ClearNabelMechanic();
            ClearEnemyZones();
            CancelBossProgram();
            PendingPattern = -1;
            PendingPatternTick = 0;
            NabelMechanicKind = AnimaScreenKind;
            NabelMechanicStartTick = TickIndex;
            NabelMechanicEndTick = TickIndex + AnimaScreenTotalTicks;
            NabelMechanicNextPulse = TickIndex + AnimaScreenSpawnTicks;
            NabelMechanicPulse = 0;
            AnimaScreenBossFrom = Boss.Position;
            AnimaScreenBossTo = AnimaFindPixelToWorld(AnimaScreenRr(520, 1040), AnimaScreenCentreY);
            AnimaScreenAngle = 45;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = 6.78f;
            Boss.PatternName = "절반으로 갈라진 타겟 · 초록 바닥에 들어가 선을 고정";
            _patternRemaining = AnimaScreenTotalTicks * FixedStep + AnimaOpenerFollowGap;
            Emit("NabelMechanicStart", Boss.Position, AnimaScreenKind, -1);
        }

        void SpawnAnimaScreenLines()
        {
            var seats = Players.Where(p => p.Hp > 0 && !p.Departed).OrderBy(p => p.Id).ToArray();

            if (seats.Length == 0)
            {
                return;
            }

            float bx = AnimaScreenPxX(Boss.Position), by = AnimaScreenPxY(Boss.Position);

            for (int i = 0; i < 4; i++)
            {
                var p = seats[i % seats.Length];
                var off = AnimaScreenSeatOffsetPx[i];
                int angle = (int)AnimaScreenSeatAngle[i] + AnimaScreenAngle;
                var at = AnimaFindPixelToWorld(bx + off.x, by + off.y);
                var cube = new NabelObjective
                {
                    Id = NabelObjectives.Count + 1,
                    Kind = NabelObjectiveKind.AnimaScreenCube,
                    OwnerId = p.Id,
                    Position = at,
                    Anchor = p.Position,
                    Destination = at,
                    Required = 1,
                    Hp = 1,
                    MaxHp = 1,
                    SpawnTick = TickIndex,
                    StateStartTick = TickIndex,
                    Direction = angle,
                    Variant = i,
                    RoomId = p.RoomId
                };
                NabelObjectives.Add(cube);
                NabelObjectives.Add(new NabelObjective
                {
                    Id = NabelObjectives.Count + 1,
                    Kind = NabelObjectiveKind.AnimaScreenLine,
                    OwnerId = p.Id,
                    Position = p.Position,
                    Anchor = p.Position,
                    Destination = p.Position,
                    Required = 0,
                    Hp = 1,
                    MaxHp = 1,
                    SpawnTick = TickIndex,
                    StateStartTick = TickIndex,
                    Direction = angle,
                    Variant = i,
                    Counter = cube.Id,
                    RoomId = p.RoomId
                });
            }

            NabelMechanicRequired = 4;
            NabelMechanicProgress = 0;
            Emit("NabelAnimaScreenSpawn", Boss.Position, AnimaScreenAngle, -1);
        }

        void UpdateAnimaScreen()
        {
            int age = TickIndex - NabelMechanicStartTick;

            if (age <= AnimaScreenLeapTicks)
            {
                Boss.Position = AnimaScreenBossFrom + (AnimaScreenBossTo - AnimaScreenBossFrom) * (age / (float)AnimaScreenLeapTicks);
            }

            if (age == AnimaScreenSpawnTicks)
            {
                SpawnAnimaScreenLines();
            }

            if (age < AnimaScreenSpawnTicks)
            {
                return;
            }

            foreach (var line in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaScreenLine))
            {
                var cube = NabelObjectives.FirstOrDefault(o => o.Id == line.Counter);
                var p = Players.FirstOrDefault(x => x.Id == line.OwnerId);

                if (line.State == 0 && TickIndex - line.StateStartTick >= AnimaScreenStartTicks)
                {
                    line.State = 1;
                    line.StateStartTick = TickIndex;
                }

                bool fixedLine = line.Progress > 0;

                if (!fixedLine && line.State < 2 && p != null && p.Hp > 0 && !p.Departed)
                {
                    line.Position = p.Position;
                }

                // custom_01: CHECK TIME 100 -> ready cube within 100 px -> teleport onto it, stop following.
                if (!fixedLine && line.State == 1 && cube != null && TickIndex - cube.SpawnTick >= AnimaScreenGuidedReadyTicks && (TickIndex - line.StateStartTick) % AnimaScreenCheckTicks == 0 &&
                   AnimaFindPixelDistance(line.Position, cube.Position) <= AnimaScreenFixPx)
                {
                    line.Position = cube.Position;
                    line.Progress = 1;
                    cube.Progress = 1;
                    cube.State = 1;
                    cube.StateStartTick = TickIndex;
                    NabelMechanicProgress++;
                    Emit("NabelAnimaScreenFix", cube.Position, cube.Id, line.OwnerId);
                }
            }

            if (age == AnimaScreenEndAt)
            {
                float end = 0;

                foreach (var line in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaScreenLine))
                {
                    line.State = 2;
                    line.StateStartTick = TickIndex;
                    var z = new AttackZone
                    {
                        Shape = ZoneShape.Box,
                        Center = line.Position,
                        HalfSize = new Vector2(20, 20),
                        RotationDegrees = line.Direction,
                        Telegraph = AnimaScreenHitTicks * FixedStep,
                        ActiveTime = FixedStep * 3,
                        Recovery = .2f,
                        Damage = AnimaScreenDamage,
                        Tag = AnimaScreenLineTag,
                        GuardCue = 2,
                        SourceAction = line.Id
                    };
                    AddEnemy(z, 0, ref end);
                    z.RoomId = line.RoomId;
                }

                Emit("NabelAnimaScreenEnd", Boss.Position, AnimaScreenAngle, -1);
            }

            if (age == AnimaScreenEndAt + AnimaScreenHitTicks)
            {
                foreach (var cube in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaScreenCube))
                {
                    cube.State = 2;
                    cube.StateStartTick = TickIndex;
                }

                Emit("NabelAnimaScreenBurst", Boss.Position, NabelMechanicProgress, -1);
            }
        }
    }
}
