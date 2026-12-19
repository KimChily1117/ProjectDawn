#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 stage 2 -- the passive objects of the normal-pool picks 0 / 2 / 6 / 7 / 8 / 9 / 14 (sec-A-normal.md,
    //  sec-B §2-§4, sec-D D1-D3; notes Research/ergon-extreme-20261211/stage2/STAGE2.md §3). Same table / geometry / hit rules as stage 1
    //  (RaidSimulation.ErgonObjects.cs header). New kinds:
    //   BigRock 12 (bigrock 109119064: P0 waiting_delay, P1 is_directly, P2 scale; Cnt = state 0 Basic / 1 Wait / 2 Loop / 3 End, Aux = the
    //     state's start ms, Aux2 = the warning's start ms (-1 none), Cur = its TIME ms),
    //   RockBoom 13 (rockexplosion 109119049: P0 type 0 small / 1 middle / 2 big, P1 scale),
    //   MiddleRock 14 (groundmiddlerock 109119067 / groundtargetmiddlerock 109119082: P0 distance, P1 back_distance, P2 waiting_delay
    //     (-1 = straight to Shot), P3 target seat (-1 = the ground rock), P4 height, P5 shooting_angle; Aux / Aux2 = the landing point),
    //   Mole 15 (chasingmolequake 109119066 Straight),
    //   BigEnergy 16 (bigenergyexplosion 109119083: P0 scale),
    //   WarnRing 17 (a boss [CREATE SIMPLE WARNING] RING: P0 outer, P1 inner, P2 TIME, P3 POST).
    //  Clone actions 1 OnePiece / 2 OnePiece_Under / 5 StoneSignal and quakeshape types 0 MoveStraight / 6 Decrease_Ring are added to the
    //  stage-1 kinds (ErgonCloneStep2 / ErgonQuakeStep2).
    //  ATTACK CIRCLE / SPHERE boxes are tested on the player's foot point the stage-1 way: an ellipse of the box's half width x half depth
    //  around the box centre, Z inside the box height (PROJECT RULE, as the stage-1 small explosion).
    //  PROJECT RULES (STAGE2.md): the bigrock / explosion [SCALE] scales the attack box (COPY SCALE PARENT on the warning says the same);
    //  the mole's MOVE TO TARGET ACTION XY SPEED 1500 1500 is map px / s per axis toward the boss and it is destroyed on arrival (미확인);
    //  a Decrease_Ring follows its player until its delay, then stays; MoveStraight's hit rect is centred on the moving point and stops at
    //  the far clamp; groundtargetmiddlerock's rise box has no attack info (no hit).
    public partial class RaidSimulation
    {
        // ---- rockexplosion (data: smallexplosion / middleexplosion / bigexplosion .act ATTACK CIRCLE, f0-f4 / f0-f2, .atk bonus) ----
        static readonly float[][] ErgonBoomBox =
        {
            new float[] { -50, -14, 0, 100, 28, 50, 250, 150, 970 }, // small: x y z w d h, hit until ms, bonus, life (ThrowStoneExplosionSmall_04 970)
            new float[] { -110, -15, 0, 220, 30, 110, 250, 200, 1160 }, // middle (ThrowStoneExplosionMiddle_04 1160)
            new float[] { -350, -72, 0, 700, 144, 124, 150, 500, 1180 }, // big (BigStoneExplosion_06 1180)
        };

        public static float ErgonBoomLifeMs(int type) => ErgonBoomBox[Math.Max(0, Math.Min(2, type))][8];

        // a foot-point ellipse test of an ATTACK CIRCLE / SPHERE box (x y z w d h) at (cx, cy) scaled, facing dir
        bool ErgonBoxHits(PlayerState p, float cx, float cy, float bx, float by, float bz, float bw, float bd, float bh, float scale, int dir)
        {
            var q = ErgonPx(p.Position);
            float hx = bw * .5f * scale, hy = bd * .5f * scale, ox = (bx + bw * .5f) * scale * dir, oy = (by + bd * .5f) * scale, pz = ErgonPz(p);
            float ex = (q.x - cx - ox) / Math.Max(1f, hx), ey = (q.y - cy - oy) / Math.Max(1f, hy);
            return ex * ex + ey * ey <= 1f && pz >= bz * scale && pz <= (bz + bh) * scale;
        }

        void ErgonSpawnBoom(float x, float y, int type, float scale) => ErgonSpawn(ErgonObjRules.RockBoom, x, y, 1, type, scale);

        void ErgonBoomStep(int i, double ms, float x, float y)
        {
            int type = (int)ErgonObjP(i, 0);
            float scale = ErgonObjP(i, 1) > 0 ? ErgonObjP(i, 1) : 1f;
            var b = ErgonBoomBox[Math.Max(0, Math.Min(2, type))];

            if (ms < b[6])
            {
                foreach (var p in Players)
                {
                    if (ErgonCanHit(p) && ErgonBoxHits(p, x, y, b[0], b[1], b[2], b[3], b[4], b[5], scale, 1))
                    {
                        ErgonObjHit(i, p, b[7], type == 0 ? "ErgonRockSmall" : type == 1 ? "ErgonRockMiddle" : "ErgonRockBig");
                    }
                }
            }

            if (ms >= b[8])
            {
                ErgonKill(i); // the explosion ANI's whole length (stage-1 next-list 7: the small one was cut at 1570)
            }
        }

        // ---- bigrock: Basic (3830, f4 = 2830 warning if is_directly, f8 -> Wait / Loop), Loop (CHECK TIME EX waiting_delay -> End,
        //  ON SET warning if !is_directly), End f5 (600) -> big rockexplosion (COPY SCALE), End.ani 630 ----
        public const int ErgonBigRockBasicMs = 3830, ErgonBigRockWarnMs = 2830, ErgonBigRockEndBoomMs = 600, ErgonBigRockEndMs = 630;

        int ErgonSpawnBigRock(float x, float y, int dir, float wait, bool directly, float scale)
        {
            int i = ErgonSpawn(ErgonObjRules.BigRock, x, y, dir, wait, directly ? 1 : 0, scale);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2] = -1;
            }

            return i;
        }

        void ErgonBigRockState(int i, int state, double ms)
        {
            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cnt] = state;
            ErgonObj[b + ErgonObjRules.Aux] = (int)Math.Round(ms);

            if (state == 2 && ErgonObjP(i, 1) < 1)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = (int)Math.Round(ms); // Loop ON SET: CIRCLE 700 TIME waiting_delay + 600 POST 200
                ErgonObj[b + ErgonObjRules.Cur] = (int)Math.Round(ErgonObjP(i, 0) + 600);
            }
        }

        // SET CUSTOM ACTION 1 on every bigrock (StoneShower_1_2 f50 / 1_3 f30 WHICH PASSIVE IS INDEX 109119064)
        void ErgonBigRocksToLoop()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonObjRules.BigRock && ErgonObjField(i, ErgonObjRules.Cnt) < 2)
                {
                    ErgonBigRockState(i, 2, ErgonObjMs(i));
                }
            }
        }

        bool ErgonBigRockExists()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonObjRules.BigRock)
                {
                    return true;
                }
            }

            return false;
        }

        void ErgonBigRockStep(int i, double ms, double pms, float x, float y)
        {
            int b = i * ErgonObjRules.Stride, state = ErgonObj[b + ErgonObjRules.Cnt];
            float wait = ErgonObjP(i, 0), scale = ErgonObjP(i, 2) > 0 ? ErgonObjP(i, 2) : 1f;
            bool directly = ErgonObjP(i, 1) >= 1;
            double t = ms - ErgonObj[b + ErgonObjRules.Aux];

            switch (state)
            {
                case 0:
                    if (directly && pms < ErgonBigRockWarnMs && ms >= ErgonBigRockWarnMs)
                    {
                        ErgonObj[b + ErgonObjRules.Aux2] = ErgonBigRockWarnMs; // f4: CIRCLE 700 TIME 1500 + waiting_delay POST 200
                        ErgonObj[b + ErgonObjRules.Cur] = (int)Math.Round(1500 + wait);
                    }

                    if (ms >= ErgonBigRockBasicMs)
                    {
                        ErgonBigRockState(i, directly ? 2 : 1, ErgonBigRockBasicMs);
                    }

                    break;
                case 2:
                    if (t >= wait)
                    {
                        ErgonBigRockState(i, 3, ms);
                    }

                    break;
                case 3:
                    if (t >= ErgonBigRockEndBoomMs && t - (ms - pms) < ErgonBigRockEndBoomMs)
                    {
                        ErgonSpawnBoom(x, y, 2, scale);
                    }

                    if (t >= ErgonBigRockEndMs)
                    {
                        ErgonKill(i);
                    }

                    break;
            }
        }

        // ---- groundmiddlerock / groundtargetmiddlerock: Basic 2330 (f1 1500 rise INTERP f1-2 CIRC OUT to (-back_distance, 0, height),
        //  f3 2250 -> Shot or Loop), Loop (target: CHECK TIME 100 refresh, waiting_delay -> Shot), Shot (warning CIRCLE 300 TIME 700 POST 200
        //  at the landing point, a middle rockexplosion at +1020, Shot.ani 1330) ----
        public const int ErgonMidRiseMs = 1500, ErgonMidShotMs = 2250, ErgonMidBoomMs = 1020, ErgonMidShotLifeMs = 1330;

        void ErgonSpawnMiddleRock(float x, float y, int dir, float distance, float back, float wait, int seat)
        {
            float height = ErLr(220, 420); // Basic ON SET GET_RANDOM_HEIGHT legacyRandom(220, 420)
            float sa = (float)(Math.Atan2(distance, height) * 180.0 / Math.PI); // radianToDegree(atan2(distance, height))
            int i = ErgonSpawn(ErgonObjRules.MiddleRock, x, y, dir, distance, back, wait, seat, height, sa);

            if (i >= 0)
            {
                int b = i * ErgonObjRules.Stride;
                // the ground rock lands distance x cos(shooting_angle) ahead of the risen point (Shot ON SET warning POS / INTERP f1-4)
                float land = x + dir * (-back + distance * (float)Math.Cos(sa * Math.PI / 180.0));
                ErgonObj[b + ErgonObjRules.Aux] = (int)Math.Round(land * 8);
                ErgonObj[b + ErgonObjRules.Aux2] = (int)Math.Round(y * 8);
            }
        }

        // shot start ms of a middle rock (the Loop wait included)
        public static float ErgonMidShotAt(float wait) => ErgonMidShotMs + Math.Max(0f, wait);

        public Vector2 ErgonMidLanding(int i) => new Vector2(ErgonObjField(i, ErgonObjRules.Aux) / 8f, ErgonObjField(i, ErgonObjRules.Aux2) / 8f);

        // the risen rock's offset (map px forward, height) at ms in Basic (CIRC OUT f1-2)
        public static float ErgonMidRise(double ms) => ms < ErgonMidRiseMs ? 0f : (float)Math.Sqrt(1 - Math.Pow(1 - Math.Min(1.0, (ms - ErgonMidRiseMs) / (ErgonMidShotMs - ErgonMidRiseMs)), 2));

        void ErgonMiddleRockStep(int i, double ms, double pms, float x, float y, int dir)
        {
            int b = i * ErgonObjRules.Stride, seat = (int)Math.Round(ErgonObjP(i, 3));
            float back = ErgonObjP(i, 1), wait = ErgonObjP(i, 2), height = ErgonObjP(i, 4);
            bool target = seat >= 0;

            // rise box (-60, -15, 0, 120, 30, 60) on f1-f2, GroundMiddleRock.atk bonus 300 (the target rock's box has no attack info)
            if (!target && ms >= ErgonMidRiseMs && ms < ErgonMidShotMs)
            {
                float u = ErgonMidRise(ms), rx = x + dir * -back * u, rz = height * u;

                foreach (var p in Players)
                {
                    if (ErgonCanHit(p) && ErgonBoxHits(p, rx, y, -60, -15, rz, 120, 30, 60, 1f, dir))
                    {
                        ErgonObjHit(i, p, 300, "ErgonRockRise");
                    }
                }
            }

            // groundtargetmiddlerock Loop: CHECK TIME 100 -> the target's position
            if (target && ms >= ErgonMidShotMs && ms < ErgonMidShotAt(wait) && (int)(ms / 100) != (int)(pms / 100))
            {
                foreach (var p in Players)
                {
                    if (p.Id == seat && ErgonCanHit(p))
                    {
                        var q = ErgonPx(p.Position);
                        ErgonObj[b + ErgonObjRules.Aux] = (int)Math.Round(q.x * 8);
                        ErgonObj[b + ErgonObjRules.Aux2] = (int)Math.Round(q.y * 8);
                    }
                }
            }

            float shot = target ? ErgonMidShotAt(wait) : ErgonMidShotMs;

            if (ms >= shot + ErgonMidBoomMs && pms < shot + ErgonMidBoomMs)
            {
                var l = ErgonMidLanding(i);
                ErgonSpawnBoom(l.x, l.y, 1, 1f);
            }

            if (ms >= shot + ErgonMidShotLifeMs)
            {
                ErgonKill(i);
            }
        }

        // ---- chasingmolequake Straight: toward the boss at 1500 / 1500 px/s, DISTANCE < 50 APPEND HIT, reset every 250 ms, bonus 400 ----
        void ErgonMoleStep(int i, double ms, float x, float y)
        {
            int b = i * ErgonObjRules.Stride;
            var s = ErgonBossPx;
            float step = 1500f / 60f, dx = s.x - x, dy = s.y - y;
            float nx = x + Math.Sign(dx) * Math.Min(Math.Abs(dx), step), ny = y + Math.Sign(dy) * Math.Min(Math.Abs(dy), step);
            ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(nx * 8);
            ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(ny * 8);
            int window = (int)(ms / 250);

            if (window != ErgonObj[b + ErgonObjRules.Cnt])
            {
                ErgonObj[b + ErgonObjRules.Cnt] = window;
                ErgonObj[b + ErgonObjRules.Hit] = 0;
            }

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - nx, q.y - ny) < 50)
                {
                    ErgonObjHit(i, p, 400, "ErgonMole");
                }
            }

            bool arrived = Math.Abs(s.x - nx) < .5f && Math.Abs(s.y - ny) < .5f; // PROJECT RULE (header)
            bool edge = nx < ErgonRules.MapXStart + 50 || nx > ErgonRules.MapXEnd - 50 || ny < ErgonRules.MapYStart - 50 || ny > ErgonRules.MapYEnd + 50;

            if (arrived || edge || ms >= 10000)
            {
                ErgonKill(i);
            }
        }

        // ---- bigenergyexplosion: Warning 2100 (f20 = 2000 -> Explosion), Explosion f0-f1 ATTACK SPHERE (-337, -15, -95, 686, 30, 176),
        //  BigEnergyExplosion.atk bonus 400, RiseExplosionBig_06 1180 ----
        public const int ErgonEnergyWarnMs = 2000, ErgonEnergyHitMs = 100, ErgonEnergyLifeMs = 1180;

        void ErgonEnergyStep(int i, double ms, float x, float y)
        {
            float scale = ErgonObjP(i, 0) > 0 ? ErgonObjP(i, 0) : 1f;

            if (ms >= ErgonEnergyWarnMs && ms < ErgonEnergyWarnMs + ErgonEnergyHitMs)
            {
                foreach (var p in Players)
                {
                    if (ErgonCanHit(p) && ErgonBoxHits(p, x, y, -337, -15, -95, 686, 30, 176, scale, 1))
                    {
                        ErgonObjHit(i, p, 400, "ErgonEnergy");
                    }
                }
            }

            if (ms >= ErgonEnergyWarnMs + ErgonEnergyLifeMs)
            {
                ErgonKill(i);
            }
        }

        // ---- ergonclone actions 1 / 2 / 5 (P0 action, P1 clone_angle (object space), P2 distance) ----
        // OnePiece (2640): ARC warning 2000 x 60 at clone_angle TIME 1500 POST 200; dash 500 QUINT OUT f1..; hit 1560-2120 DISTANCE <= 1000 and
        //  CHECK ANGLE (clone_angle, 60), reset every 100 ms, OnePiece.atk bonus 200
        public const int ErgonOnePieceHitFrom = 1560, ErgonOnePieceHitTo = 2120, ErgonOnePieceLife = 2640, ErgonUnderLife = 2140,
            ErgonSignalMoleMs = 2060, ErgonSignalLife = 3460, ErgonSignalMoveMs = 580;

        void ErgonCloneStep2(int i, int action, double ms, double pms)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObjDir(i);
            float x = ErgonObjX(i), y = ErgonObjY(i), w = ErgonWorldAngle(ErgonObjP(i, 1), dir);

            if (action == 1)
            {
                if (ms >= ErgonOnePieceHitFrom && ms < ErgonOnePieceHitTo)
                {
                    int window = (int)((ms - ErgonOnePieceHitFrom) / 100);

                    if (window != ErgonObj[b + ErgonObjRules.Cnt])
                    {
                        ErgonObj[b + ErgonObjRules.Cnt] = window;
                        ErgonObj[b + ErgonObjRules.Hit] = 0;
                    }

                    foreach (var p in Players)
                    {
                        if (!ErgonCanHit(p))
                        {
                            continue;
                        }

                        var q = ErgonPx(p.Position);

                        if (ErgonEngineDistance(q.x - x, q.y - y) <= 1000 && ErgonAngleIn(ErgonEngineAngle(q.x - x, q.y - y), w, 60))
                        {
                            ErgonObjHit(i, p, 200, "ErgonOnePiece");
                        }
                    }
                }

                if (ms >= ErgonOnePieceLife)
                {
                    ErgonKill(i);
                }

                return;
            }

            if (action == 2)
            {
                // OnePiece_Under ON SET: lineattacker at 1500 toward clone_angle, ARG (1500, 180, clone_angle + 180, 2000) (time 30 / deltapos 100 defaults)
                if (pms < 0)
                {
                    double r = w * Math.PI / 180.0;
                    ErgonSpawn(ErgonObjRules.Line, x + 1500f * (float)Math.Cos(r), y - 1500f * ErgonRules.Rate * (float)Math.Sin(r), 1, 1500, 180, w + 180, 2000, 30, 100);
                }

                if (ms >= ErgonUnderLife)
                {
                    ErgonKill(i);
                }

                return;
            }

            // StoneSignal: f0 INTERP f0-6 ACCEL OFFSET (-distance cos a, -distance 0.29 sin a) USE MY DIRECTION BASE; f10 (2060) the mole
            //  (ARG 0 1, Straight); f20 (3460) DESTROY
            if (ms >= ErgonSignalMoleMs && pms < ErgonSignalMoleMs)
            {
                var at = ErgonSignalAt(i, ms);
                ErgonSpawn(ErgonObjRules.Mole, at.x, at.y, dir, 0, 1);
            }

            if (ms >= ErgonSignalLife)
            {
                ErgonKill(i);
            }
        }

        public Vector2 ErgonSignalAt(int i, double ms)
        {
            float a = ErgonObjP(i, 1) * (float)Math.PI / 180f, dist = ErgonObjP(i, 2);
            double u = Math.Min(1.0, Math.Max(0.0, ms / ErgonSignalMoveMs));
            float k = (float)(2 * u - u * u);
            return new Vector2(ErgonObjX(i) + ErgonObjDir(i) * -dist * (float)Math.Cos(a) * k, ErgonObjY(i) - dist * ErgonRules.Rate * (float)Math.Sin(a) * k);
        }

        // ---- quakeshape type 0 MoveStraight / 6 Decrease_Ring (P0 type, P1 radius, P2 direction, P3 timer, P4 fast_angle, P5 angle, P6 delay,
        //  P7 post_delay, P8 target seat for type 6) ----
        // quakeshape ARG order: type, radius, direction, angle, timer, fast_angle, delay, post_delay (create var defaults 3 / 400 / -1 / 45 /
        //  150 / 8 / 3000 / 200)
        int ErgonSpawnQuake(float x, float y, float type, float radius = 400, float direction = -1, float angle = 45, float timer = 150,
            float fast = 8, float delay = 3000, float post = 200, int seat = -1)
        {
            return ErgonSpawn(ErgonObjRules.Quake, x, y, 1, type, radius, direction, timer, fast, angle, delay, post, seat);
        }

        // circleToEllipseAngle(a, r) = the angle of (cos a, r sin a)
        public static float ErgonCircleToEllipse(float a, float r)
        {
            double t = a * Math.PI / 180.0, d = Math.Atan2(r * Math.Sin(t), Math.Cos(t)) * 180.0 / Math.PI;
            return (float)(d < 0 ? d + 360 : d);
        }

        // MoveStraight INIT_CLAMP: the line through (x, y) along (cos a, -sin a) (map px) clipped to the map rect widened by 1000 |sin a| / 300
        //  |cos a|; returns the back point and the length to the far point
        public static void ErgonQuakeLine(float x, float y, float angle, out float sx, out float sy, out float len)
        {
            double a = angle * Math.PI / 180.0, ux = Math.Cos(a), uy = -Math.Sin(a);
            double x0 = ErgonRules.MapXStart - 1000 * Math.Abs(Math.Sin(a)), x1 = ErgonRules.MapXEnd + 1000 * Math.Abs(Math.Sin(a));
            double y0 = ErgonRules.MapYStart - 300 * Math.Abs(Math.Cos(a)), y1 = ErgonRules.MapYEnd + 300 * Math.Abs(Math.Cos(a));
            double lo = -1e6, hi = 1e6;
            Slab(x, ux, x0, x1, ref lo, ref hi);
            Slab(y, uy, y0, y1, ref lo, ref hi);

            if (hi < lo)
            {
                lo = hi = 0;
            }

            sx = (float)(x + ux * lo);
            sy = (float)(y + uy * lo);
            len = (float)(hi - lo);

            static void Slab(double p, double u, double a0, double a1, ref double lo, ref double hi)
            {
                if (Math.Abs(u) < 1e-9)
                {
                    return;
                }

                double t0 = (a0 - p) / u, t1 = (a1 - p) / u;
                lo = Math.Max(lo, Math.Min(t0, t1));
                hi = Math.Min(hi, Math.Max(t0, t1));
            }
        }

        // the moving point's distance from the back point at ms (after delay: += deltapos 50 every 25 ms, IMMEDIATE)
        public static float ErgonQuakeLineDistance(double ms, float delay) => ms < delay ? -1f : 50f * (1 + (int)((ms - delay) / 25));

        void ErgonQuakeStep2(int i, int type, double ms, double pms, float x, float y)
        {
            int b = i * ErgonObjRules.Stride;
            float radius = ErgonObjP(i, 1), timer = Math.Max(1, ErgonObjP(i, 3)), angle = ErgonObjP(i, 5), delay = ErgonObjP(i, 6);

            if (type == 0)
            {
                ErgonQuakeLine(x, y, angle, out float sx, out float sy, out float len);
                float dist = ErgonQuakeLineDistance(ms, delay);

                if (dist >= 0 && dist <= len)
                {
                    int window = (int)((ms - delay) / 100);

                    if (window != ErgonObj[b + ErgonObjRules.Cnt])
                    {
                        ErgonObj[b + ErgonObjRules.Cnt] = window;
                        ErgonObj[b + ErgonObjRules.Hit] = 0; // 100 ms LAST ATTACKSUCCESSES RESET
                    }

                    double a = angle * Math.PI / 180.0;
                    float ux = (float)Math.Cos(a), uy = -(float)Math.Sin(a), cx = sx + ux * dist, cy = sy + uy * dist;

                    foreach (var p in Players)
                    {
                        if (!ErgonCanHit(p))
                        {
                            continue;
                        }

                        var q = ErgonPx(p.Position);
                        float rx = q.x - cx, ry = q.y - cy, along = rx * ux + ry * uy, cross = -rx * uy + ry * ux;

                        if (Math.Abs(along) <= 25 && Math.Abs(cross) <= (radius - 5) * .5f) // IS IN RECT AREA deltapos 50 x (radius - 5)
                        {
                            ErgonObjHit(i, p, ErgonObjRules.BonusQuake, "ErgonQuakeLine");
                        }
                    }
                }

                if (ms >= delay + 5000)
                {
                    ErgonKill(i);
                }

                return;
            }

            // type 6 Decrease_Ring
            int seat = (int)Math.Round(ErgonObjP(i, 8));

            if (ms < delay)
            {
                foreach (var p in Players)
                {
                    if (p.Id == seat && ErgonCanHit(p))
                    {
                        var q = ErgonPx(p.Position); // FOLLOWING TARGET until delay (PROJECT RULE), then SET MOVE PARENT
                        ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(q.x * 8);
                        ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(q.y * 8);
                    }
                }

                return;
            }

            int n = 1 + (int)((ms - delay) / timer);
            float speed = (radius - 200f) / 1000f * timer, cur = Math.Max(radius - n * speed, 200f);
            float spoke = n * ErgonObjP(i, 2) * ErgonObjP(i, 4) % 360f;
            ErgonObj[b + ErgonObjRules.Cur] = (int)Math.Round(cur * 100);
            ErgonObj[b + ErgonObjRules.Aux] = (int)Math.Round(spoke * 100);
            int w = (int)((ms - delay) / 250);

            if (w != ErgonObj[b + ErgonObjRules.Cnt])
            {
                ErgonObj[b + ErgonObjRules.Cnt] = w;
                ErgonObj[b + ErgonObjRules.Hit] = 0; // 250 ms reset
            }

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= 5)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                int d = ErgonEngineDistance(q.x - x, q.y - y);

                if (d <= cur - 50 || d > cur + 50)
                {
                    continue;
                }

                float ang = ErgonEngineAngle(q.x - x, q.y - y);

                for (int k = 0; k < 3; k++)
                {
                    if (ErgonAngleIn(ang, spoke + 120 * k, 15)) // direction_angle 15 (create var)
                    {
                        ErgonObjHit(i, p, ErgonObjRules.BonusQuake, "ErgonQuakeRing");
                        break;
                    }
                }
            }

            if (cur <= 200f && ErgonObj[b + ErgonObjRules.Aux2] == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = (int)Math.Round(ms);
                ErgonSpawn(ErgonObjRules.BigEnergy, x, y, 1, cur / 400f); // ARG (0, 1), SCALE radius / 400
            }

            if (ErgonObj[b + ErgonObjRules.Aux2] > 0 && ms >= ErgonObj[b + ErgonObjRules.Aux2] + 2000)
            {
                ErgonKill(i);
            }
        }

        // ---- RING warning of the boss (display only) ----
        void ErgonWarnRing(float x, float y, float outer, float inner, float time, float post)
        {
            int i = ErgonSpawn(ErgonObjRules.WarnRing, x, y, 1, outer, inner, time, post);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Flags] = ErgonObjRules.FlagFollowBoss;
            }
        }
    }
}
