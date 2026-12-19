#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-11-30 Bakal ORIGINAL patterns, stage 2: the passive objects the original normal attacks, CastMeteo / TimeBomb and Meteor_1 create.
    //  Specs (every number below): Research/bakal-patterns-20261130/P1-NORMAL-SPEC.md 6-1..6-11, P2-NORMAL-SPEC.md P1..P14,
    //  MAIN-PATTERNS-INVENTORY.md 1.7 / B.7 and the dumps (summonmeteotarget / summonmeteo / summonmeteo2 / summonmeteo3 / firebottom .act / .ani).
    //  State: int[] BakalObj (Cap slots x Stride ints, snapshot v83 as the live entries only, Clone deep copy, DawnRaidTransport copy).
    //  Coordinates: map px relative to the room centre (x right, y DOWN = map y), stored x16; z px x16. World <-> px = RaidSimulation.BakalPx.
    //  Hits: each object's original [ATTACK BOX]es (x y z w d h, x mirrored by the object's direction) against the player's current DAMAGE BOXes in
    //  3D (the dragons' / stage-1 body rule); one hit per player until the object's [ATTACKRECT] RESET; damage = DragonEngineBonus(.atk bonus).
    //  Not applied (미확인, flagged): the .atk [burn] statuses (U27), OBJECT SCALE UPDATE on boxes (U9: boxes unscaled), step_fire damage
    //  (U12: Exp_Step.atk missing -> visual only), WildCannon_1 default attack info (U4).
    //  Engine readings used (P1 spec header / P2 spec 0): [CHECK TIME] N fires when elapsed > N from the spawn tick (U19: first evaluation =
    //  the spawn tick), then every N; SET REVOLUTION angle += RPM*0.006 deg/ms after a linear 200 ms ZERO TO RPM ramp, x = cx + trunc(cos a R),
    //  y = cy + trunc(sin a R 0.29); STARTUP CURRENT POSITION radius = the ellipse-corrected start distance; START ANGLE (when given) = the start
    //  angle (U10 / U11 precedence 미확인 -> project reading); SET SPEED px/s integer-truncated, x negated when the object faces left.
    //  PROJECT RULE (no gameplay effect): a static hazard spawned so far outside the project room (x beyond 804 px / y beyond 176 px from the
    //  centre) that none of its boxes can reach the floor is not created (the project room is the Dawn box 1008 x 192 px, the original maps are
    //  1340-1568 x ~300 px; MOVABLE POS ONLY objects use the room box as their movable area).
    public static class BakalObjRules
    {
        public const int Cap = 140, Stride = 28; // packed checkpoint = live x 29 ints <= 4060 (codec array limit 4096)
        public const int OK = 0,
            ORoom = 1,
            OX = 2,
            OY = 3,
            OZ = 4,
            ODir = 5,
            OAct = 6,
            OActTick = 7,
            OBorn = 8,
            OHits = 9,
            OReset = 10,
            OP0 = 11,
            OP1 = 12,
            OP2 = 13,
            OP3 = 14,
            OP4 = 15,
         ONext = 16,
            ONext2 = 17,
            OVX = 18,
            OVY = 19,
            OCX = 20,
            OCY = 21,
            OR0 = 22,
            OAng = 23,
            OScale = 24,
            OOwner = 25,
            OCount = 26,
            OSpare = 27;
        public const int Fx = 16; // sub-pixel
                                  // kinds
        public const int Fire1 = 1,
            Fire2 = 2,
            Step = 3,
            Pillar1 = 4,
            Pillar2 = 5,
            FireSmall = 6,
            Half = 7,
            CircleOut1 = 8,
            CircleOut2 = 9,
            Line1 = 10,
            Line2 = 11,
            Curve = 12,
            Stone = 13,
         StoneFire1 = 14,
            DashBottom = 15,
            BreathMove = 16,
            BreathExp = 17,
            Mark = 18,
            Meteor = 19,
            TargetMeteor = 20,
            StoneFire2 = 21;
        public const float RoomHalfXPx = 504f, RoomHalfYPx = 96f, CullXPx = 804f, CullYPx = 176f;

        static short[] S(params short[] v) => v;
        // [ATTACK BOX] rows (x y z w d h)
        public static readonly short[] FireExp = S(
            -60,
            -25,
            0,
            120,
            50,
            220,
            -75,
            -20,
            0,
            150,
            40,
            220);          // normal_fire / step_fire / p1 firepillar Exp f1-f5
        public static readonly short[] Pillar2Exp = S(
            -100,
            -20,
            0,
            200,
            40,
            185);                            // p2 firepillar Explosion f0-f5
        public static readonly short[] FireSmallLoop = S(
            -91,
            -15,
            0,
            177,
            30,
            88);                           // firebottomsmall Loop (every frame)
        public static readonly short[] StoneA = S(
            165,
            -57,
            0,
            180,
            100,
            100),
            StoneB = S(165, -57, 0, 491, 100, 152);// bottomstone f0 / f1-f3
        public static readonly short[] StoneFire1Loop = S(
            -265,
            -15,
            0,
            521,
            45,
            106,
            -231,
            -40,
            0,
            450,
            90,
            140,
            -157,
            -60,
            0,
            297,
            134,
            162);
        public static readonly short[] StoneFire2Loop = S(
            -177,
            -19,
            5,
            351,
            49,
            106,
            -158,
            -28,
            5,
            308,
            62,
            140,
            -131,
            -34,
            5,
            263,
            76,
            162);
        public static readonly short[] DashBottomBox = S(-110, -15, 0, 221, 40, 83);
        public static readonly short[] BreathExpBox = S(-102, -15, 0, 199, 30, 214, -62, -25, 0, 121, 50, 239);
        public static readonly short[] MeteorHit = S(
            -1000,
            -1000,
            -1000,
            2000,
            2000,
            2000),
            MeteorFloor = S(-1000, -500, 0, 2000, 1000, 150); // summonmeteo(2/3) f4-f5 / Loop.ani
                                                              // summonmeteo variants: 1 summonmeteo 109105642 (CastMeteo mark), 2 summonmeteo2 109105669 (side rooms), 3 summonmeteo3 109105670 (nobody in
                                                              //  Bakal's room): Base ANI f4 (hit) / f24 (-> Loop) starts, SIMPLE WARNING size / time
        public static int MeteorHitMs(int v) => v == 2 ? 5180 : v == 3 ? 1680 : 1480;

        public static int MeteorLoopMs(int v) => v == 2 ? 6380 : v == 3 ? 2880 : 2680;

        public static int MeteorWarnPx(int v) => v == 1 ? 200 : 500;

        public static int MeteorWarnMs(int v) => v == 2 ? 5000 : v == 3 ? 1500 : 1200;
        // phase-2 meteospawner launch points of Bakal's arena (1,5) (P2 spec P10, row (1,5) = (0,5)); map px, y < 0 above the map
        public static readonly short[] LaunchX =
        {
            296,
            369,
            470,
            506,
            636,
            651,
            703,
            703,
            728,
            787,
            827,
            920,
            1035,
            1024,
            1084,
            1168,
            1237,
            1312,
            1332,
            1403,
            1545
        };
        public static readonly short[] LaunchY =
        {
            -157,
            -78,
            -121,
            -204,
            -114,
            -209,
            -157,
            -157,
            -25,
            -69,
            -165,
            -167,
            -44,
            -152,
            -160,
            -137,
            -193,
            -67,
            -155,
            -98,
            -137
        };

        // map origins: phase 1 room (1,1) summonmeteo o:map_center 670 / 310; phase 2 arena (1,5) mapposdummy 109105727 at 819 / 393 (map 100007763)
        public static int OriginX(int phase) => phase == 2 ? 819 : 670;

        public static int OriginY(int phase) => phase == 2 ? 393 : 310;

        public static bool Static(int k) => k == Fire1
            || k == Fire2
            || k == Step
            || k == Pillar1
            || k == Pillar2
            || k == FireSmall
            || k == Stone
            || k == StoneFire1
            || k == DashBottom
            || k == BreathExp
            || k == StoneFire2;

        public static float Bonus(int k) => k == Fire1
            ? -60
            : k == Fire2
                ? -30
                : k == Pillar1
                    ? 100
                    : k == Pillar2
                        ? 50
                        : k == FireSmall
                            ? -75
                            : k == Stone ? 250 : k == StoneFire1 || k == StoneFire2 ? -50 : k == DashBottom ? -60 : k == BreathExp ? 50 : 0;

        public static string Tag(int k) => "BakalObj" + k;
    }

    public partial class RaidSimulation
    {
        public int[] BakalObj = new int[BakalObjRules.Cap * BakalObjRules.Stride];
        public int BakalObjDropped; // spawns refused because every slot was busy (diagnostic; checkpointed through BakalAiVar)
        public int BakalObjCount()
        {
            int n = 0;

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                if (BakalObj[i * BakalObjRules.Stride] != 0)
                {
                    n++;
                }
            }

            return n;
        }

        public int BakalObjKind(int slot) => BakalObj[slot * BakalObjRules.Stride];

        public int BakalObjGet(int slot, int field) => BakalObj[slot * BakalObjRules.Stride + field];

        public Vector2 BakalObjWorld(int slot)
        {
            int b = slot * BakalObjRules.Stride;
            return BakalWorld(
                BakalObj[b + BakalObjRules.OX] / (float)BakalObjRules.Fx,
                BakalObj[b + BakalObjRules.OY] / (float)BakalObjRules.Fx);
        }

        public float BakalObjAgeMs(
            int slot,
            float tick) => (tick - BakalObj[slot * BakalObjRules.Stride + BakalObjRules.OBorn]) * 1000f / 60f;

        public float BakalObjActMs(
            int slot,
            float tick) => (tick - BakalObj[slot * BakalObjRules.Stride + BakalObjRules.OActTick]) * 1000f / 60f;

        void ClearBakalObjects()
        {
            Array.Clear(BakalObj, 0, BakalObj.Length);
        }
        bool BakalObjectsLive => IsBakalContent && !InDragonBossRoom && !LegacyDawnPatterns;

        // ---- random (server RNG through NextRandom, as the AI): legacyRandom(a,b) = a .. b-1, rr(a,b) = a .. b ----
        int BkLr(int a, int b) => b <= a ? a : a + (int)(NextRandom() % (uint)(b - a));

        int BkRr(int a, int b) => b <= a ? a : a + (int)(NextRandom() % (uint)(b - a + 1));

        // spawn; px / py / pz in room map px; returns the slot or -1
        int BakalObjSpawn(
            int kind,
            int room,
            float px,
            float py,
            float pz,
            int dir,
            int p0 = 0,
            int p1 = 0,
            int p2 = 0,
            int p3 = 0,
            int p4 = 0)
        {
            if (BakalObjRules.Static(kind) && (Math.Abs(px) > BakalObjRules.CullXPx || Math.Abs(py) > BakalObjRules.CullYPx))
            {
                return -1; // PROJECT RULE (header)
            }

            int s = -1;

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                if (BakalObj[i * BakalObjRules.Stride] == 0)
                {
                    s = i;
                    break;
                }
            }

            if (s < 0)
            {
                BakalObjDropped++;
                BakalAiVar[BakalAiRules.VObjDropped]++;
                return -1;
            }

            int b = s * BakalObjRules.Stride;
            Array.Clear(BakalObj, b, BakalObjRules.Stride);
            var o = BakalObj;
            o[b] = kind;
            o[b + BakalObjRules.ORoom] = room;
            o[b + BakalObjRules.OX] = (int)Math.Round(px * BakalObjRules.Fx);
            o[b + BakalObjRules.OY] = (int)Math.Round(py * BakalObjRules.Fx);
            o[b + BakalObjRules.OZ] = (int)Math.Round(pz * BakalObjRules.Fx);
            o[b + BakalObjRules.ODir] = dir < 0 ? -1 : 1;
            o[b + BakalObjRules.OBorn] = TickIndex;
            o[b + BakalObjRules.OActTick] = TickIndex;
            o[b + BakalObjRules.OP0] = p0;
            o[b + BakalObjRules.OP1] = p1;
            o[b + BakalObjRules.OP2] = p2;
            o[b + BakalObjRules.OP3] = p3;
            o[b + BakalObjRules.OP4] = p4;
            o[b + BakalObjRules.OOwner] = -1;
            InitBakalObj(s, b);
            return s;
        }

        // ON SET ACTION work of the makers / movers
        void InitBakalObj(int s, int b)
        {
            var o = BakalObj;
            int k = o[b];

            switch (k)
            {
                case BakalObjRules.Half:
                case BakalObjRules.CircleOut1:
                case BakalObjRules.CircleOut2:
                    {
                        // SET REVOLUTION around Bakal (WHICH MONSTER IS INDEX 109014482 / 109014483 -> the boss, its position at registration = now)
                        var c = BakalPx(Boss.Position);
                        o[b + BakalObjRules.OCX] = (int)Math.Round(c.x * BakalObjRules.Fx);
                        o[b + BakalObjRules.OCY] = (int)Math.Round(c.y * BakalObjRules.Fx);
                        float dx = o[b + BakalObjRules.OX] / (float)BakalObjRules.Fx - c.x,
                            dy = (o[b + BakalObjRules.OY] / (float)BakalObjRules.Fx - c.y) / (o[b + BakalObjRules.OP1] * .01f);
                        o[b + BakalObjRules.OR0] = (int)Math.Round(Math.Sqrt(dx * dx + dy * dy) * BakalObjRules.Fx);
                        double a0 = Math.Atan2(dy, dx) * 180.0 / Math.PI;

                        if (k != BakalObjRules.Half)
                        {
                            a0 = o[b + BakalObjRules.OP4]; // START ANGLE given (U10 / U11 project reading)
                        }

                        o[b + BakalObjRules.OAng] = (int)Math.Round(a0 * 1000.0);
                        o[b + BakalObjRules.OScale] = k == BakalObjRules.CircleOut2 ? 900 : 700;
                        o[b + BakalObjRules.ONext] = k == BakalObjRules.Half ? 60 : 200;
                        break;
                    }
                case BakalObjRules.Line1:
                case BakalObjRules.Line2:
                    {
                        double r = o[b + BakalObjRules.OP0] * Math.PI / 180.0;
                        int sp = o[b + BakalObjRules.OP1];
                        int vx = (int)(sp * Math.Cos(r)), vy = (int)((k == BakalObjRules.Line1 ? -.29 : .29) * sp * Math.Sin(r));
                        o[b + BakalObjRules.OVX] = vx * o[b + BakalObjRules.ODir];
                        o[b + BakalObjRules.OVY] = vy;
                        o[b + BakalObjRules.OScale] = k == BakalObjRules.Line1 ? 800 : 900;
                        o[b + BakalObjRules.ONext] = k == BakalObjRules.Line1 ? 60 : 120;
                        break;
                    }
                case BakalObjRules.Curve:
                    {
                        o[b + BakalObjRules.OAng] = o[b + BakalObjRules.OP0] * 1000;
                        BakalCurveSpeed(b);
                        o[b + BakalObjRules.OScale] = 900;
                        o[b + BakalObjRules.ONext] = 160;
                        o[b + BakalObjRules.ONext2] = 50;
                        break;
                    }
                case BakalObjRules.BreathMove:
                    {
                        int t = o[b + BakalObjRules.OP0];
                        o[b + BakalObjRules.OVX] = 300 * o[b + BakalObjRules.ODir];
                        o[b + BakalObjRules.OVY] = t == 1 ? -40 : t == 2 ? -70 : t == 3 ? 40 : 70;
                        o[b + BakalObjRules.ONext] = 300;
                        break;
                    }
                case BakalObjRules.FireSmall:
                case BakalObjRules.StoneFire1:
                case BakalObjRules.StoneFire2:
                case BakalObjRules.DashBottom:
                    o[b + BakalObjRules.ONext] = 300;
                    break;
            }
        }

        // fire_maker_curve Init / Update_speed: x_speed = speed cos(rotate), y_speed = 0.29 speed sin(rotate); SET SPEED truncates, x by the facing
        void BakalCurveSpeed(int b)
        {
            var o = BakalObj;
            double r = o[b + BakalObjRules.OAng] / 1000.0 * Math.PI / 180.0;
            int sp = o[b + BakalObjRules.OP1];
            o[b + BakalObjRules.OVX] = (int)(sp * Math.Cos(r)) * o[b + BakalObjRules.ODir];
            o[b + BakalObjRules.OVY] = (int)(.29 * sp * Math.Sin(r));
        }

        void BakalObjAct(int b, int act)
        {
            BakalObj[b + BakalObjRules.OAct] = act;
            BakalObj[b + BakalObjRules.OActTick] = TickIndex;
            BakalObj[b + BakalObjRules.OHits] = 0;
            BakalObj[b + BakalObjRules.OReset] = 0;
            BakalObj[b + BakalObjRules.ONext] = 300;
        }

        void BakalObjKill(int b)
        {
            Array.Clear(BakalObj, b, BakalObjRules.Stride);
        }

        float BkPx(int b, int f) => BakalObj[b + f] / (float)BakalObjRules.Fx;
        bool BakalBossInMap => Boss.Hp > 0 && BakalBossHere;

        void UpdateBakalObjects()
        {
            if (!BakalObjectsLive)
            {
                return;
            }

            if (!BakalBossHere || Boss.Hp <= 0)
            {
                if (BakalObjCount() > 0)
                {
                    ClearBakalObjects();
                }

                return;
            }

            var o = BakalObj;

            for (int s = 0; s < BakalObjRules.Cap; s++)
            {
                int b = s * BakalObjRules.Stride;
                int k = o[b];

                if (k == 0)
                {
                    continue;
                }

                float age = (TickIndex - o[b + BakalObjRules.OBorn]) * 1000f / 60f,
                    e = (TickIndex - o[b + BakalObjRules.OActTick]) * 1000f / 60f;
                int act = o[b + BakalObjRules.OAct], room = o[b + BakalObjRules.ORoom], dir = o[b + BakalObjRules.ODir];

                switch (k)
                {
                    case BakalObjRules.Fire1:
                    case BakalObjRules.Fire2:
                    case BakalObjRules.Step:
                    case BakalObjRules.Pillar1:
                        {
                            // Base: CHECK TIME 1000 (normal_fire) / 400 (step_fire) / 1300 (p1 firepillar) -> Exp; Exp f1-f5 (50-300 ms) boxes, FRAME 21 (1050) DESTROY
                            int w = k == BakalObjRules.Step ? 400 : k == BakalObjRules.Pillar1 ? 1300 : 1000;

                            if (act == 0)
                            {
                                if (age > w)
                                {
                                    BakalObjAct(b, 1);
                                }

                                break;
                            }

                            if (e >= 50 && e < 300 && k != BakalObjRules.Step)
                            {
                                BakalObjHitBoxes(b, BakalObjRules.FireExp, 0, BakalObjRules.Bonus(k));
                            }

                            if (e >= 1050)
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.Pillar2:
                        {
                            // Base: CHECK TIME o:warning_time -> Explosion; f0 creates firebottomsmall (ARG o:bottom_time); f0-f5 (0-168 ms) box; FRAME 35 (980) DESTROY
                            if (act == 0)
                            {
                                if (age > o[b + BakalObjRules.OP0])
                                {
                                    BakalObjAct(b, 1);
                                    BakalObjSpawn(
                                        BakalObjRules.FireSmall,
                                        room,
                                        BkPx(b, BakalObjRules.OX),
                                        BkPx(b, BakalObjRules.OY),
                                        0,
                                        dir,
                                        o[b + BakalObjRules.OP1]);
                                }

                                break;
                            }

                            if (e < 168)
                            {
                                BakalObjHitBoxes(b, BakalObjRules.Pillar2Exp, 0, BakalObjRules.Bonus(k));
                            }

                            if (e >= 980)
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.FireSmall:
                    case BakalObjRules.StoneFire1:
                    case BakalObjRules.StoneFire2:
                        {
                            // Base 600 (FRAME 10) -> Loop: boxes every frame, RESET every 300, CHECK TIME bottom_time (firebottomsmall) / 7000 / 2500 -> End;
                            //  no Bakal in the map -> End; End FRAME 11 (660) DESTROY
                            int life = k == BakalObjRules.FireSmall
                                ? o[b + BakalObjRules.OP0]
                                : k == BakalObjRules.StoneFire1 ? 7000 : 2500;

                            if (act == 0)
                            {
                                if (e >= 600)
                                {
                                    BakalObjAct(b, 1);
                                }

                                break;
                            }

                            if (act == 1)
                            {
                                if (e > life || !BakalBossInMap)
                                {
                                    BakalObjAct(b, 2);
                                    break;
                                }

                                if (e > o[b + BakalObjRules.ONext])
                                {
                                    o[b + BakalObjRules.ONext] += 300;
                                    o[b + BakalObjRules.OHits] = 0;
                                }

                                BakalObjHitBoxes(
                                    b,
                                    k == BakalObjRules.FireSmall
                                        ? BakalObjRules.FireSmallLoop
                                        : k == BakalObjRules.StoneFire1 ? BakalObjRules.StoneFire1Loop : BakalObjRules.StoneFire2Loop,
                                    0,
                                    BakalObjRules.Bonus(k));
                                break;
                            }

                            if (e >= 660)
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.DashBottom:
                        {
                            // f0 (0-1700) box, CHECK TIME 300 RESET, FRAME 3 (2250) DESTROY
                            if (age > o[b + BakalObjRules.ONext])
                            {
                                o[b + BakalObjRules.ONext] += 300;
                                o[b + BakalObjRules.OHits] = 0;
                            }

                            if (age < 1700)
                            {
                                BakalObjHitBoxes(b, BakalObjRules.DashBottomBox, 0, BakalObjRules.Bonus(k));
                            }

                            if (age >= 2250)
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.Stone:
                        {
                            // f0 (0-50) / f1-f3 (50-300) boxes (one hit), FRAME 4 (300) -> bottomstonefire at PARENT 400 (front); FRAME 7 DESTROY (U21: f6 / f7 have no
                            //  DELAY -> project reading: destroyed at f6's start 2120)
                            if (age < 50)
                            {
                                BakalObjHitBoxes(b, BakalObjRules.StoneA, 0, BakalObjRules.Bonus(k));
                            }
                            else if (age < 300)
                            {
                                BakalObjHitBoxes(b, BakalObjRules.StoneB, 0, BakalObjRules.Bonus(k));
                            }

                            if (act == 0 && age >= 300)
                            {
                                o[b + BakalObjRules.OAct] = 1;
                                BakalObjSpawn(
                                    BakalObjRules.StoneFire1,
                                    room,
                                    BkPx(b, BakalObjRules.OX) + 400 * dir,
                                    BkPx(b, BakalObjRules.OY),
                                    0,
                                    dir);
                            }

                            if (age >= 2120)
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.BreathExp:
                        {
                            // Base FRAME 1 (700) -> Exp; Exp f0-f4 (0-200) boxes; FRAME 18 (800) DESTROY
                            if (act == 0)
                            {
                                if (age >= 700)
                                {
                                    BakalObjAct(b, 1);
                                }

                                break;
                            }

                            if (e < 200)
                            {
                                BakalObjHitBoxes(b, BakalObjRules.BreathExpBox, 0, BakalObjRules.Bonus(k));
                            }

                            if (e >= 800)
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.BreathMove:
                        {
                            BakalObjMove(b);

                            if (age > o[b + BakalObjRules.ONext])
                            {
                                o[b + BakalObjRules.ONext] += 300;
                                BakalObjSpawn(
                                    BakalObjRules.BreathExp,
                                    room,
                                    BkPx(b, BakalObjRules.OX),
                                    BkPx(b, BakalObjRules.OY) + BkLr(-40, 40),
                                    0,
                                    dir);
                            }

                            if (age > 10000)
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.Half:
                    case BakalObjRules.CircleOut1:
                    case BakalObjRules.CircleOut2:
                        {
                            BakalObjRevolve(b, age);
                            int step = k == BakalObjRules.Half ? 60 : 200;

                            if (age > o[b + BakalObjRules.ONext])
                            {
                                o[b + BakalObjRules.ONext] += step;
                                o[b + BakalObjRules.OScale] = (int)Math.Round(o[b + BakalObjRules.OScale] * (k == BakalObjRules.Half
                                    ? 1.05
                                    : 1.08));
                                BakalObjSpawn(
                                    k == BakalObjRules.CircleOut2 ? BakalObjRules.Fire2 : BakalObjRules.Fire1,
                                    room,
                                    BkPx(b, BakalObjRules.OX) + BkLr(-30, 30) * dir,
                                    BkPx(b, BakalObjRules.OY) + BkLr(-20, 20),
                                    0,
                                    dir,
                                    o[b + BakalObjRules.OScale]);
                            }

                            if (age > o[b + BakalObjRules.OP2])
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.Line1:
                    case BakalObjRules.Line2:
                        {
                            BakalObjMove(b);
                            int step = k == BakalObjRules.Line1 ? 60 : 120;

                            if (age > o[b + BakalObjRules.ONext])
                            {
                                o[b + BakalObjRules.ONext] += step;
                                o[b + BakalObjRules.OScale] = (int)Math.Round(o[b + BakalObjRules.OScale] * (k == BakalObjRules.Line1
                                    ? 1.1
                                    : 1.08));
                                BakalObjSpawn(
                                    k == BakalObjRules.Line1 ? BakalObjRules.Fire1 : BakalObjRules.Fire2,
                                    room,
                                    BkPx(b, BakalObjRules.OX) + BkLr(-30, 30) * dir,
                                    BkPx(b, BakalObjRules.OY) + BkLr(-20, 20),
                                    0,
                                    dir,
                                    o[b + BakalObjRules.OScale]);
                            }

                            if (age > o[b + BakalObjRules.OP2])
                            {
                                BakalObjKill(b);
                            }

                            break;
                        }
                    case BakalObjRules.Curve:
                        {
                            BakalObjMove(b);
                            bool dead = false;

                            if (age > o[b + BakalObjRules.ONext])
                            {
                                o[b + BakalObjRules.ONext] += 160; // T1: Update_scale, SET SPEED (current speeds), normal_fire
                                o[b + BakalObjRules.OScale] = (int)Math.Round(o[b + BakalObjRules.OScale] * 1.07);
                                BakalObjSpawn(
                                    BakalObjRules.Fire2,
                                    room,
                                    BkPx(b, BakalObjRules.OX) + BkLr(-20, 20) * dir,
                                    BkPx(b, BakalObjRules.OY) + BkLr(-12, 12),
                                    0,
                                    dir,
                                    o[b + BakalObjRules.OScale]);
                            }

                            if (age > o[b + BakalObjRules.ONext2])
                            {
                                o[b + BakalObjRules.ONext2] += 50; // T2: rotate += curve_rate (speeds applied at the next T1), Update_time -> T3
                                o[b + BakalObjRules.OAng] += o[b + BakalObjRules.OP3] * 1000;
                                int vx = o[b + BakalObjRules.OVX], vy = o[b + BakalObjRules.OVY];
                                BakalCurveSpeed(b);
                                o[b + BakalObjRules.OSpare] = 1;
                                // SET SPEED happens only in T1: keep moving with the old speeds until then
                                int nvx = o[b + BakalObjRules.OVX], nvy = o[b + BakalObjRules.OVY];
                                o[b + BakalObjRules.OVX] = vx;
                                o[b + BakalObjRules.OVY] = vy;
                                o[b + BakalObjRules.OR0] = nvx;
                                o[b + BakalObjRules.OCX] = nvy;

                                if (age > o[b + BakalObjRules.OP2])
                                {
                                    dead = true;
                                }
                            }

                            if (dead)
                            {
                                BakalObjKill(b);
                                break;
                            }

                            break;
                        }
                    case BakalObjRules.Mark:
                        UpdateBakalMark(b, age, e);
                        break;
                    case BakalObjRules.Meteor:
                        UpdateBakalMeteorObj(b, age, e);
                        break;
                    case BakalObjRules.TargetMeteor:
                        UpdateBakalTargetMeteor(b, age, e);
                        break;
                    default:
                        if (!UpdateBakalMainObject(s, b, k, age, e))
                        {
                            BakalObjKill(b);
                        }

                        break; // 2026-12-01 stage 3 pattern objects (BakalMainObjects.cs)
                }
            }
        }

        // fire_maker_curve: the T1 firing applies the speeds T2 computed (stored in OR0 / OCX until then)
        void BakalCurveApply(int b)
        {
            var o = BakalObj;

            if (o[b + BakalObjRules.OSpare] != 1)
            {
                return;
            }

            o[b + BakalObjRules.OVX] = o[b + BakalObjRules.OR0];
            o[b + BakalObjRules.OVY] = o[b + BakalObjRules.OCX];
            o[b + BakalObjRules.OSpare] = 0;
        }

        void BakalObjMove(int b)
        {
            var o = BakalObj;

            if (o[b] == BakalObjRules.Curve)
            {
                float age = (TickIndex - o[b + BakalObjRules.OBorn]) * 1000f / 60f;

                if (age > o[b + BakalObjRules.ONext])
                {
                    BakalCurveApply(b);
                }
            }

            o[b + BakalObjRules.OX] += (int)Math.Round(o[b + BakalObjRules.OVX] * BakalObjRules.Fx / 60.0);
            o[b + BakalObjRules.OY] += (int)Math.Round(o[b + BakalObjRules.OVY] * BakalObjRules.Fx / 60.0);
        }

        void BakalObjRevolve(int b, float age)
        {
            var o = BakalObj;
            int k = o[b];
            double rpm = o[b + BakalObjRules.OP0], t = age;
            double deg = t < 200 ? .006 * rpm * t * t / 400.0 : .006 * rpm * (t - 100); // ZERO TO RPM 200
            double a = (o[b + BakalObjRules.OAng] / 1000.0 + deg) * Math.PI / 180.0, r = o[b + BakalObjRules.OR0] / (double)BakalObjRules.Fx;

            if (k != BakalObjRules.Half)
            {
                double lim = o[b + BakalObjRules.OP2];
                double u = lim > 0 ? Math.Max(0, Math.Min(1, (t - 1) / lim)) : 1;
                r += (o[b + BakalObjRules.OP3] - r) * u;
            } // CHANGE RADIUS 1 max time 1
            double ell = o[b + BakalObjRules.OP1] * .01;
            o[b + BakalObjRules.OX] = o[b + BakalObjRules.OCX] + (int)Math.Truncate(Math.Cos(a) * r) * BakalObjRules.Fx;
            o[b + BakalObjRules.OY] = o[b + BakalObjRules.OCY] + (int)Math.Truncate(Math.Sin(a) * r * ell) * BakalObjRules.Fx;
        }
        RaidDamageBoxes.Box[] bakalObjBoxes;

        // one hit per player until the object's RESET (OHits mask); the object's room only
        void BakalObjHitBoxes(int b, short[] boxes, float zAdd, float bonus)
        {
            var o = BakalObj;
            float sx = BkPx(b, BakalObjRules.OX), sy = BkPx(b, BakalObjRules.OY), sz = BkPx(b, BakalObjRules.OZ) + zAdd;
            int dir = o[b + BakalObjRules.ODir], room = o[b + BakalObjRules.ORoom];
            int mask = o[b + BakalObjRules.OHits];
            BakalBoxHits(room, sx, sy, sz, dir, boxes, ref mask, bonus, BakalObjRules.Tag(o[b]), 9000 + o[b]);
            o[b + BakalObjRules.OHits] = mask;
        }

        // the shared 3D box test (map px, x mirrored by dir) -> a targeted enemy hit per new player
        void BakalBoxHits(int room, float sx, float sy, float sz, int dir, short[] boxes, ref int mask, float bonus, string tag, int src)
        {
            if (bakalObjBoxes == null)
            {
                bakalObjBoxes = new RaidDamageBoxes.Box[8];
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int bit = 1 << (p.Id & 31);

                if ((mask & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != room)
                {
                    continue;
                }

                var q = BakalPx(p.Position);
                float pz = p.JumpHeight * BakalAiRules.HeightPx;
                int n = PlayerDamageBoxes(p, bakalObjBoxes);
                bool hit = false;

                for (int bb = 0; bb + 5 < boxes.Length && !hit; bb += 6)
                {
                    float w = boxes[bb + 3],
                        ax = dir > 0
                        ? sx + boxes[bb]
                        : sx - boxes[bb] - w,
                        ay = sy + boxes[bb + 1],
                        az = sz + boxes[bb + 2],
                        ad = boxes[bb + 4],
                        ah = boxes[bb + 5];

                    for (int kk = 0; kk < n; kk++)
                    {
                        var db = bakalObjBoxes[kk];
                        float bx = q.x + db.X, by = q.y + db.Y, bz = pz + db.Z;

                        if (ax + w >= bx && bx + db.W >= ax && ay + ad >= by && by + db.D >= ay && az + ah >= bz && bz + db.H >= az)
                        {
                            hit = true;
                            break;
                        }
                    }
                }

                if (!hit)
                {
                    continue;
                }

                mask |= bit;

                if (float.IsNaN(bonus))
                {
                    Emit("BakalHitNoDamage", p.Position, src, p.Id);
                    continue;
                } // default attack info (damage 미확인)
                float end = 0;
                var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, DragonEngineBonus(bonus) * BakalSoloHazardScale(src), tag);
                z.TargetId = p.Id;
                z.SourceAction = src;
                AddEnemy(z, 0, ref end);
                z.RoomId = room;
                Emit("BakalHit", p.Position, src, p.Id);
            }
        }

        // ---------------- CastMeteo / TimeBomb objects ----------------
        // summonmeteotarget 109105641 (ARG bottom_time delay_time; FOLLOWING TARGET the player): Base Mark_01 FRAME 11 (720) -> Loop: CHECK TIME
        //  delay_time -> summonmeteo 109105642 at the mark (ARG bottom_time), End; the player dead -> the meteor at once; no Bakal -> End only;
        //  End FRAME 12 (720) DESTROY. OOwner = the player id.
        void UpdateBakalMark(int b, float age, float e)
        {
            var o = BakalObj;
            PlayerState p = null;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == o[b + BakalObjRules.OOwner])
                {
                    p = Players[i];
                }
            }

            if (o[b + BakalObjRules.OAct] < 2 && p != null)
            {
                var q = BakalPx(p.Position);
                o[b + BakalObjRules.OX] = (int)Math.Round(q.x * BakalObjRules.Fx);
                o[b + BakalObjRules.OY] = (int)Math.Round(q.y * BakalObjRules.Fx);
                o[b + BakalObjRules.ORoom] = p.RoomId;
            }

            switch (o[b + BakalObjRules.OAct])
            {
                case 0:
                    if (e >= 720)
                    {
                        BakalObjAct(b, 1);
                    }

                    break;
                case 1:
                    {
                        bool dead = p == null || p.Hp <= 0 || p.Departed;

                        if (!BakalBossInMap)
                        {
                            BakalObjAct(b, 2);
                            break;
                        }

                        if (e > o[b + BakalObjRules.OP1] || dead)
                        {
                            int m = BakalObjSpawn(
                                BakalObjRules.Meteor,
                                o[b + BakalObjRules.ORoom],
                                BkPx(b, BakalObjRules.OX),
                                BkPx(b, BakalObjRules.OY),
                                0,
                                1,
                                o[b + BakalObjRules.OP0],
                                1);
                            Emit(
                                "BakalMeteorDrop",
                                BakalObjWorld(b / BakalObjRules.Stride),
                                o[b + BakalObjRules.ORoom],
                                o[b + BakalObjRules.OOwner]);
                            BakalObjAct(b, 2);
                        }

                        break;
                    }
                default:
                    if (e >= 720)
                    {
                        BakalObjKill(b);
                    }

                    break;
            }
        }

        // summonmeteo / 2 / 3 (P0 bottom_time, P1 variant): f4-f5 whole-room hit (200, once), f24 -> Loop: whole-floor box (z <= 150) -25 with RESET
        //  every 300, CHECK TIME bottom_time -> End (FRAME 0 DESTROY). The 3 firebottom 109105643 (map centre and +-600) are drawn by the client from
        //  this object (they have no attack info; their Loop ends when this meteor is gone).
        void UpdateBakalMeteorObj(int b, float age, float e)
        {
            var o = BakalObj;
            int v = o[b + BakalObjRules.OP1];

            if (o[b + BakalObjRules.OAct] == 0)
            {
                int h = BakalObjRules.MeteorHitMs(v);

                if (age >= h && age < h + 120)
                {
                    BakalObjHitBoxes(b, BakalObjRules.MeteorHit, 0, 200);
                }

                if (age >= BakalObjRules.MeteorLoopMs(v))
                {
                    BakalObjAct(b, 1);
                }

                return;
            }

            if (e > o[b + BakalObjRules.OP0])
            {
                BakalObjKill(b);
                return;
            }

            if (e > o[b + BakalObjRules.ONext])
            {
                o[b + BakalObjRules.ONext] += 300;
                o[b + BakalObjRules.OHits] = 0;
            }

            BakalObjHitBoxes(b, BakalObjRules.MeteorFloor, 0, -25);
        }

        // phase-2 targetmeteor 109105730 (P2 spec P11): created at a launch point (OX / OY) with its destination (P0 / P1, px x16); Base FRAME 0 ->
        //  Start (StarA, FRAME 19 = 1140) -> Loop: INTERPOLATION to the destination over frames 0..32 (1980 ms), EASING EXPO IN (U6: curve 미확인 ->
        //  project reading u' = 2^(10(u-1)), 0 at u = 0) -> Explosion: FRAME 0 bottomstonefire 109105631 at the destination; IS IN FRAME 0..6 (0-420)
        //  players with [DISTANCE] < 220 (trunc(sqrt(dx^2 + trunc(dy / 0.29)^2))) take bonus 300 (APPEND HIT; U8 -> once per player); FRAME 20 DESTROY.
        void UpdateBakalTargetMeteor(int b, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct];

            if (act == 0)
            {
                if (e >= 1140)
                {
                    BakalObjAct(b, 1);
                    o[b + BakalObjRules.OCX] = o[b + BakalObjRules.OX];
                    o[b + BakalObjRules.OCY] = o[b + BakalObjRules.OY];
                }

                return;
            }

            if (act == 1)
            {
                double u = Math.Min(1.0, e / 1980.0), w = u <= 0 ? 0 : Math.Pow(2, 10 * (u - 1));
                o[b + BakalObjRules.OX] = o[b + BakalObjRules.OCX] + (int)Math.Round((o[b + BakalObjRules.OP0] - o[b + BakalObjRules.OCX]) * w);
                o[b + BakalObjRules.OY] = o[b + BakalObjRules.OCY] + (int)Math.Round((o[b + BakalObjRules.OP1] - o[b + BakalObjRules.OCY]) * w);

                if (e >= 1980)
                {
                    o[b + BakalObjRules.OX] = o[b + BakalObjRules.OP0];
                    o[b + BakalObjRules.OY] = o[b + BakalObjRules.OP1];
                    BakalObjAct(b, 2);
                    BakalObjSpawn(
                        BakalObjRules.StoneFire2,
                        o[b + BakalObjRules.ORoom],
                        BkPx(b, BakalObjRules.OX),
                        BkPx(b, BakalObjRules.OY),
                        0,
                        1);
                }

                return;
            }

            if (e < 420)
            {
                float sx = BkPx(b, BakalObjRules.OX), sy = BkPx(b, BakalObjRules.OY);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];
                    int bit = 1 << (p.Id & 31);

                    if ((o[b + BakalObjRules.OHits] & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != o[b + BakalObjRules.ORoom])
                    {
                        continue;
                    }

                    var q = BakalPx(p.Position);
                    double dx = q.x - sx, dy = Math.Truncate((q.y - sy) / .29);

                    if ((int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy)) >= 220)
                    {
                        continue;
                    }

                    o[b + BakalObjRules.OHits] |= bit;
                    float end = 0;
                    var z = Circle(
                        p.Position,
                        .2f,
                        0,
                        FixedStep * 3,
                        0,
                        DragonEngineBonus(300) * BakalSoloHazardScale(9000 + BakalObjRules.TargetMeteor),
                        BakalObjRules.Tag(BakalObjRules.TargetMeteor));
                    z.TargetId = p.Id;
                    z.SourceAction = 9000 + BakalObjRules.TargetMeteor;
                    AddEnemy(z, 0, ref end);
                    z.RoomId = o[b + BakalObjRules.ORoom];
                    Emit("BakalHit", p.Position, 9000 + BakalObjRules.TargetMeteor, p.Id);
                }
            }

            if (e >= 1200)
            {
                BakalObjKill(b);
            }
        }

        // checkpoint helpers: live entries only (slot-major), restored into the same slots
        public int[] BakalObjPacked()
        {
            int n = BakalObjCount();
            var a = new int[n * (BakalObjRules.Stride + 1)];
            int j = 0;

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == 0)
                {
                    continue;
                }

                a[j++] = i;
                Array.Copy(BakalObj, b, a, j, BakalObjRules.Stride);
                j += BakalObjRules.Stride;
            }

            return a;
        }

        public static int[] BakalObjUnpack(int[] packed)
        {
            var o = new int[BakalObjRules.Cap * BakalObjRules.Stride];

            if (packed == null)
            {
                return o;
            }

            for (int j = 0; j + BakalObjRules.Stride < packed.Length + 1
                && j + BakalObjRules.Stride + 1 <= packed.Length; j += BakalObjRules.Stride + 1)
            {
                int i = packed[j];

                if (i < 0 || i >= BakalObjRules.Cap)
                {
                    continue;
                }

                Array.Copy(packed, j + 1, o, i * BakalObjRules.Stride, BakalObjRules.Stride);
            }

            return o;
        }
    }
}
