#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈 EX6 objects (rules / PROJECT RULES: RaidSimulation.ErgonP3Ex6.cs header).
    //
    // ---- X6Volley emitter rows (PROJECT RULE X6-6). The client copies Ex6VolleyCount / Ex6VolleyShape / Ex6VolleyBullet as they are. ----
    //  One row = one blackhole_bm volley (route 0-5) or one ring 109119281 with Pre_Delay 0 made by blackhole_bm. Fields (P = x100):
    //   X8 / Y8 origin (blackhole_bm position), P0 A (deg), P1 U (deg), P2 speed (px / s), P3 n (ticks with shots), P4 type, P5 k0, P6 D (px),
    //   P7 / P8 the pull point, Cnt = tick of the first shot, Aux = spent bits (bit j = bullet j hit a player / eaten), Aux2 = pull tick c
    //   (0 = not pulled), Cur = stand tick u - c (0 = none).
    //  Bullet j -> (t = shot tick offset, phi = velocity angle in map px, y down: v0 = speed (cos phi, sin phi)):
    //   type 0 (routes 0 / 1 / 2 / 5): t = j, phi = A + U (k0 + j)                     (Update_Angle before / after the Bullet_Num + 1)
    //   type 1 (route 3):  j = 0: t = 0, phi = A; j >= 1: t = (j + 1) / 2, phi = A + U t (j odd) / A - U t (j even); count 2n - 1
    //   type 2 (route 4):  t = 0, phi = A + {0, 180, 90, 270}[j]; count 4
    //   type 3 (ring):     t = j, ang = A + 359 / n (j + 1), phi = -ang (109119281: ARG -Angle), spawned D px along phi; count n
    //  s = Cnt + t. Position at tick T >= s:
    //   not pulled (c == 0, or s > c, or T <= c): P = O + D (cos phi, sin phi) + v0 (T - s) / 60
    //   pulled (Bullet_Pulling_Phase_2): Pc = position at c; e = unit vector Pc -> (P7, P8) (zero if closer than 1e-4);
    //    ticks (c, c + 24] move with v0; at every c + 24 m (m = 1, 2, ...) while Pull_Speed < 400: saved *= 0.5, Pull_Speed = min(Pull_Speed
    //    x 1.3, 400) (start 50), velocity = Pull_Speed e + saved (saved starts at v0); after u = c + Cur (Cur > 0): velocity v0 again.
    //  A bullet is spent when its bit is set; the row dies when every bullet is spent or 30000 ms after its last shot tick.
    public partial class RaidSimulation
    {
        // blackhole_bm route data (109123371 create vars): Bullet_Max, Interval_Time, Ring_Time, ring count (the ARG value: 8 literal for
        //  routes 0 / 1, Route_n_Ring_Num for 2-4), bullet speed, ring speed; route 5 / 6 have no ring trigger
        static readonly int[] X6RouteMax = { 8, 10, 3, 3, 1, 15, 3 }, X6RouteInterval = { 200, 200, 150, 900, 400, 200, 1100 },
            X6RouteRingTime = { 2500, 2500, 900, 900, 1000, 0, 0 }, X6RouteRingNum = { 8, 8, 8, 12, 8, 0, 0 };
        static readonly float[] X6RouteSpeed = { 250, 350, 300, 300, 300, 300, 150 }, X6RouteRingSpeed = { 350, 250, 250, 250, 250, 0, 0 };

        // ---------------- volley formula (shared with the client) ----------------
        public static int Ex6VolleyCount(int type, int n) => type == 1 ? 2 * n - 1 : type == 2 ? 4 : n;

        public static void Ex6VolleyShape(int type, float a, float u, int k0, int n, int j, out int t, out float phi)
        {
            switch (type)
            {
                case 1:
                    t = (j + 1) / 2;
                    phi = j == 0 ? a : a + ((j & 1) == 1 ? u * t : -u * t);
                    return;
                case 2:
                    t = 0;
                    phi = a + (j == 1 ? 180 : j == 2 ? 90 : j == 3 ? 270 : 0);
                    return;
                case 3:
                    t = j;
                    phi = -(a + 359f / Math.Max(1, n) * (j + 1));
                    return;
                default:
                    t = j;
                    phi = a + u * (k0 + j);
                    return;
            }
        }

        // the position of bullet j of the volley row at o[b ..] on tick `tick`; false = not shot yet / spent / no such bullet
        public static bool Ex6VolleyBullet(int[] o, int b, int j, int tick, out float x, out float y) =>
            Ex6VolleyBullet(o, b, j, tick, out x, out y, out _);

        // The emitter can predate even its first shot. Share the exact per-shot clock with the renderer.
        public static bool Ex6VolleyBullet(int[] o, int b, int j, int tick, out float x, out float y, out int shotTick)
        {
            x = y = 0;
            shotTick = 0;
            int p0 = b + ErgonObjRules.P0;
            int n = (int)Math.Round(o[p0 + 3] / 100f), type = (int)Math.Round(o[p0 + 4] / 100f), k0 = (int)Math.Round(o[p0 + 5] / 100f);

            if (j < 0 || j >= Ex6VolleyCount(type, n) || j > 30 || ((o[b + ErgonObjRules.Aux] >> j) & 1) != 0)
            {
                return false;
            }

            Ex6VolleyShape(type, o[p0] / 100f, o[p0 + 1] / 100f, k0, n, j, out int t, out float phi);
            int s = o[b + ErgonObjRules.Cnt] + t;
            shotTick = s;

            if (tick < s)
            {
                return false;
            }

            double r = phi * Math.PI / 180, cs = Math.Cos(r), sn = Math.Sin(r), sp = o[p0 + 2] / 100.0, dist = o[p0 + 6] / 100.0;
            double ox = o[b + ErgonObjRules.X8] / 8.0 + dist * cs, oy = o[b + ErgonObjRules.Y8] / 8.0 + dist * sn;
            double v0x = sp * cs, v0y = sp * sn;
            int c = o[b + ErgonObjRules.Aux2], stand = o[b + ErgonObjRules.Cur];

            if (c == 0 || s > c || tick <= c)
            {
                x = (float)(ox + v0x * (tick - s) / 60.0);
                y = (float)(oy + v0y * (tick - s) / 60.0);
                return true;
            }

            double px = ox + v0x * (c - s) / 60.0, py = oy + v0y * (c - s) / 60.0;
            double dx = o[p0 + 7] / 100.0 - px, dy = o[p0 + 8] / 100.0 - py, len = Math.Sqrt(dx * dx + dy * dy);
            double ux = len > 1e-4 ? dx / len : 0, uy = len > 1e-4 ? dy / len : 0;
            int u = stand > 0 ? c + stand : 0, end = u != 0 && tick > u ? u : tick;
            double ps = ErgonP3Rules.X6BulletPullBase, svx = v0x, svy = v0y, vx = v0x, vy = v0y;
            int k = c, m = 0;

            while (k < end)
            {
                int seg = c + 24 * (m + 1), to = Math.Min(seg, end);
                px += vx * (to - k) / 60.0;
                py += vy * (to - k) / 60.0;
                k = to;

                if (k != seg)
                {
                    break;
                }

                m++;

                if (ps < 400)
                {
                    svx *= .5;
                    svy *= .5;
                    ps = Math.Min(ps * 1.3, 400);
                    vx = ps * ux + svx;
                    vy = ps * uy + svy;
                }
                else
                {
                    px += vx * (end - k) / 60.0; // B20: the speed stays
                    py += vy * (end - k) / 60.0;
                    k = end;
                }
            }

            if (u != 0 && tick > u)
            {
                px += v0x * (tick - u) / 60.0; // T13: the pull object is gone -> SET STAND ACTION (orbit_bullet Init: the ARG speed again)
                py += v0y * (tick - u) / 60.0;
            }

            x = (float)px;
            y = (float)py;
            return true;
        }

        // ---------------- blackhole 109120512 ----------------
        int X6SpawnHole(float x, float y)
        {
            // Init_Route: Route_0 = (rr(1300, 1500), rr(150, 350)), Route_1 = (rr(50, 250), rr(250, 450)); Route_2 (775, 300), Route_3 (775, -150)
            int i = ErgonSpawn(ErgonP3Obj.X6Hole, x, y, 1, ErRr(1300, 1500), ErRr(150, 350), ErRr(50, 250), ErRr(250, 450));
            X6SetState(i, X6HStart);
            return i;
        }

        void X6HoleSet(int i, int cur)
        {
            X6SetState(i, cur);
            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2] = 0;
            Emit("ErgonP3Ex6Hole", ErgonAt(ErgonObjX(i), ErgonObjY(i)), cur, -1);
        }

        // Loop / Move / Pull / Pull_Last destroy 109119009 within 100 every update (Shot / Start / Move_Last / End do not)
        static bool X6HoleEats(int cur) => cur == X6HLoop || cur == X6HMove || cur == X6HPull || cur == X6HPullLast;

        // Movement can absorb bullets without damaging players. Only these states hurt.
        public static int X6HoleDamagePercent(int state) => state == X6HLoop ? 15 :
            state == X6HPull || state == X6HShot || state == X6HPullLast ? 10 : 0;

        // Local rule for the visible core: only its centre crossing the hazard edge counts.
        // Do not let a foot, cape or pose-dependent body box trigger a drain outside the ring.
        public bool Ex6HoleTouches(PlayerState p, float x, float y) =>
            ErgonP3HasCrystal(p) && !PlayerInvulnerable(p) && CrystalInBand(p, x, y, 0, ErgonP3Rules.X6HoleRadius);

        int X6HoleStep(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], age = X6StateAge(i);

            switch (cur)
            {
                case X6HStart:
                    if (age >= X6Ticks(3240))
                    {
                        X6HoleSet(i, X6HLoop); // blackhole_start f12 -> Loop
                    }

                    break;
                case X6HMove:
                case X6HMoveLast:
                    // BlackHoleCoreMove_03 (1546): f10@728 TELEPORT to Route_n (o:Route 0 -> 1 -> 2) / Route_3, f21@1506 -> Loop / Pull_Last
                    if ((ErgonObj[b + ErgonObjRules.Aux2] & 1) == 0 && age >= X6Ticks(728))
                    {
                        ErgonObj[b + ErgonObjRules.Aux2] |= 1;
                        float tx = 775, ty = -150;

                        if (cur == X6HMove)
                        {
                            int route = ErgonObj[b + ErgonObjRules.Aux];
                            tx = route == 0 ? ErgonObjP(i, 0) : route == 1 ? ErgonObjP(i, 2) : 775;
                            ty = route == 0 ? ErgonObjP(i, 1) : route == 1 ? ErgonObjP(i, 3) : 300;
                            ErgonObj[b + ErgonObjRules.Aux] = route + 1;
                        }

                        ErgonSetRowPos(i, tx, ty);
                    }

                    if (age >= X6Ticks(1506))
                    {
                        X6HoleSet(i, cur == X6HMove ? X6HLoop : X6HPullLast);
                    }

                    break;
                case X6HPull:
                    if (age > 0 && age % 6 == 0 && ErgonP3Find(ErgonP3Obj.X6Pull) < 0)
                    {
                        Emit("ErgonP3Ex6HolePullEnd", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 0, -1); // BLACK_HOLE_END_ST, Pull_End_Effect_00
                        X6HoleSet(i, X6HLoop);
                    }

                    break;
                case X6HShot:
                    X6HoleShot(i, b, age);
                    break;
                case X6HEnd:
                    if (age >= X6Ticks(960))
                    {
                        return 0; // blackhole_end f9 DESTROY
                    }

                    break;
            }

            cur = ErgonObj[b + ErgonObjRules.Cur];
            age = X6StateAge(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);

            // CHECK TIME 100: target boxes within 75 -> ADD STACK GAUGE + RESTORE HP (Loop +20 / -15 %, Pull 0 / -10 %, Shot +20 / -10 %,
            //  Pull_Last +20 / -10 %); HP LOSS 2 x grade 미확인; the no-box APPEND HIT (bonus 50) never runs (every player has a box)
            if (age > 0 && age % 6 == 0)
            {
                int stack = cur == X6HPull ? 0 : 20;
                int hp = X6HoleDamagePercent(cur);

                if (hp > 0)
                {
                    foreach (var p in Players)
                    {
                        if (Ex6HoleTouches(p, x, y))
                        {
                            ErgonP3AddStack(p, stack);
                            X6HpCut(p, hp);
                        }
                    }
                }
            }

            if (X6HoleEats(cur))
            {
                X6EatBullets(x, y, ErgonP3Rules.X6EatRadius);
            }

            return 1;
        }

        // blackhole_shot: ON SET Phase_1_Route rr(0, 5) -> bm; Phase_1_Time 4000 -> Phase_InterTime 1000 -> bm (randomRangeExcept) -> 4500 end
        void X6HoleShot(int i, int b, int age)
        {
            int bits = ErgonObj[b + ErgonObjRules.Aux2];

            if ((bits & 1) == 0)
            {
                bits |= 1;
                int r1 = ErRr(0, 5);
                ErgonSetP(i, 4, r1);
                X6SpawnBm(i, r1);
            }

            if ((bits & 2) == 0 && age >= X6Ticks(4000))
            {
                bits |= 2;
            }

            if ((bits & 6) == 2 && age >= X6Ticks(5000))
            {
                bits |= 4;
                int r1 = (int)Math.Round(ErgonObjP(i, 4)), r2 = ErRr(0, 4);

                if (r2 >= r1)
                {
                    r2++; // randomRangeExcept(0, Route_Max, 1, Phase_1_Route)
                }

                ErgonSetP(i, 5, r2);
                X6SpawnBm(i, r2);
            }

            if ((bits & 12) == 4 && age >= X6Ticks(9500))
            {
                bits |= 8; // T3: the shot animation (T4, +40 deg per 1000 ms) stops
            }

            ErgonObj[b + ErgonObjRules.Aux2] = bits;
        }

        void X6EatBullets(float x, float y, float r)
        {
            for (int k = 0; k < ErgonObjRules.Cap; k++)
            {
                int kind = ErgonObjKind(k);

                if (kind != ErgonP3Obj.Bullet && kind != ErgonP3Obj.X6PullBullet)
                {
                    continue;
                }

                float dx = ErgonObjX(k) - x, dy = ErgonObjY(k) - y;

                if (dx * dx + dy * dy < r * r)
                {
                    ErgonKill(k);
                }
            }
        }

        // ---------------- blackhole_bm 109123371 ----------------
        void X6SpawnBm(int hole, int route)
        {
            int i = ErgonSpawn(ErgonP3Obj.X6Bm, ErgonObjX(hole), ErgonObjY(hole), 1, route);

            if (i < 0)
            {
                return;
            }

            int b = i * ErgonObjRules.Stride;
            // Init: Start_Angle rr(0, 360) (route 4: Route_4_Angle_Interval rs(-20, 20)); Init_RingTime (routes 0-4): Ring_Time_End, rr(0, 60)
            ErgonSetP(i, 1, ErRr(0, 360));

            if (route == 4)
            {
                ErgonSetP(i, 2, ErHalf() ? -20 : 20);
            }

            if (route <= 4)
            {
                ErRr(0, 60);
                ErgonObj[b + ErgonObjRules.Aux] = TickIndex + X6Ticks(X6RouteRingTime[route]);
            }

            ErgonObj[b + ErgonObjRules.Aux2] = TickIndex + X6Ticks(X6RouteInterval[route]); // B0 turns T2 (CHECK TIME EX interval) on
        }

        int X6BmStep(int i)
        {
            int b = i * ErgonObjRules.Stride, now = TickIndex;
            int hole = ErgonP3Find(ErgonP3Obj.X6Hole);

            if (hole < 0)
            {
                return 0; // DESTROY WHEN PARENT DIE
            }

            ErgonSetRowPos(i, ErgonObjX(hole), ErgonObjY(hole)); // FOLLOWING TARGET 1 1 1
            float x = ErgonObjX(i), y = ErgonObjY(i);
            int route = (int)Math.Round(ErgonObjP(i, 0)), end = ErgonObj[b + ErgonObjRules.Born] + X6Ticks(5000); // Route_Time 5000 -> DESTROY

            // T1: Ring_Time_End <= now -> Init_RingTime (rr(0, 60)) + 109119281 ARG (start, start + 359, n, speed, 100, 0, 25000)
            if (ErgonObj[b + ErgonObjRules.Aux] != 0 && now >= ErgonObj[b + ErgonObjRules.Aux])
            {
                float start = ErRr(0, 60);
                ErgonObj[b + ErgonObjRules.Aux] = now + X6Ticks(X6RouteRingTime[route]);
                int rn = X6RouteRingNum[route];
                X6SpawnVolley(x, y, 3, start, 359f / rn, 0, rn, X6RouteRingSpeed[route], 100, now + 1);
            }

            // T2 Reset_Angle -> T3 one shot per tick from the next tick (PROJECT RULE X6-1) -> after Bullet_Max T2 again (CHECK TIME EX)
            if (now >= ErgonObj[b + ErgonObjRules.Aux2])
            {
                int n = X6RouteMax[route], type = 0, k0 = 0;
                ErgonObj[b + ErgonObjRules.Aux2] = now + n + 1 + X6Ticks(X6RouteInterval[route]);
                float start = ErgonObjP(i, 1), a = start, u = 0;

                switch (route)
                {
                    case 0:
                        a = X6Cycle(start + 40);
                        u = 360f / n;
                        k0 = 1;
                        break;
                    case 1:
                        a = X6Cycle(start + 10);
                        u = 360f / n;
                        k0 = 1;
                        break;
                    case 2:
                    case 3:
                        {
                            // GET TARGET RANDOM 1 (target box) -> 360 - getAngle(me, target (x, y - z), dir) (PROJECT RULE X6-11 when nobody)
                            var t = new PlayerState[1];

                            if (ErgonP3RandomTargets(t, 1) > 0)
                            {
                                var q = ErgonPx(t[0].Position);
                                a = 360 - X6Angle(x, y, q.x, q.y, 1);
                            }

                            u = route == 2 ? 360f / n : 30;
                            type = route == 2 ? 0 : 1;
                            break;
                        }
                    case 4:
                        a = start + ErgonObjP(i, 2);
                        type = 2;
                        break;
                    default:
                        a = start + 12;
                        u = 360f / n;
                        break;
                }

                ErgonSetP(i, 1, a);
                int shots = Math.Min(n, end - now); // T3 runs before T4's DESTROY on the last tick

                if (shots > 0)
                {
                    X6SpawnVolley(x, y, type, a, u, k0, shots, X6RouteSpeed[route], 0, now + 1);
                }
            }

            return now >= end ? 0 : 1;
        }

        int X6SpawnVolley(float x, float y, int type, float a, float u, int k0, int n, float speed, float dist, int firstTick)
        {
            int i = ErgonSpawn(ErgonP3Obj.X6Volley, x, y, 1, a, u, speed, n, type, k0, dist);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cnt] = firstTick;
            }

            return i;
        }

        int X6VolleyStep(int i)
        {
            int b = i * ErgonObjRules.Stride, now = TickIndex;
            int n = (int)Math.Round(ErgonObjP(i, 3)), type = (int)Math.Round(ErgonObjP(i, 4));
            int count = Ex6VolleyCount(type, n);

            if (now - ErgonObj[b + ErgonObjRules.Cnt] >= X6Ticks(30000) + n)
            {
                return 0; // [time limite] 30000 (every bullet)
            }

            int hole = ErgonP3Find(ErgonP3Obj.X6Hole);
            bool eats = hole >= 0 && X6HoleEats(ErgonObj[hole * ErgonObjRules.Stride + ErgonObjRules.Cur]);
            float hx = eats ? ErgonObjX(hole) : 0, hy = eats ? ErgonObjY(hole) : 0, er = ErgonP3Rules.X6EatRadius;
            int c = ErgonObj[b + ErgonObjRules.Aux2], u = c != 0 && ErgonObj[b + ErgonObjRules.Cur] > 0 ? c + ErgonObj[b + ErgonObjRules.Cur] : 0;
            int mask = ErgonObj[b + ErgonObjRules.Aux];

            for (int j = 0; j < count && j <= 30; j++)
            {
                if (!Ex6VolleyBullet(ErgonObj, b, j, now, out float x, out float y, out int s))
                {
                    continue;
                }

                if (eats && (x - hx) * (x - hx) + (y - hy) * (y - hy) < er * er)
                {
                    mask |= 1 << j;
                    continue;
                }

                int from = u != 0 && now >= u ? u : c != 0 && s <= c && now >= c ? c : s; // the bullet's current action clock

                if ((now - from) % 6 != 0)
                {
                    continue; // T8 CHECK TIME EX 100 IMMEDIATE
                }

                foreach (var p in Players)
                {
                    if (ErgonExProjectileTouches(p, x, y, ErgonP3Rules.BulletRadius))
                    {
                        if (!ErgonP3Hurt(i, p, ErgonP3Rules.BulletBonus, ErgonP3Rules.BulletStack, 3, 9, 3, "ergon3_bullet", false)) continue;
                        Emit("ErgonP3BulletHit", ErgonAt(x, y), 0, p.Id);
                        mask |= 1 << j;
                        break;
                    }
                }
            }

            ErgonObj[b + ErgonObjRules.Aux] = mask;
            int full = count >= 31 ? int.MaxValue : (1 << count) - 1;
            return (mask & full) == full ? 0 : 1;
        }

        // ---------------- pull 109120517 ----------------
        int X6SpawnPull(float startMs, float pullMs, int phase)
        {
            int h = ErgonP3Find(ErgonP3Obj.X6Hole);

            if (h < 0)
            {
                return -1; // "the blackhole exists" condition
            }

            float x = ErgonObjX(h), y = ErgonObjY(h);
            int i = ErgonSpawn(ErgonP3Obj.X6Pull, x, y, 1, startMs, pullMs, phase);
            X6SetState(i, 0);
            ErgonCastStart(ErgonP3Rules.X6CastPullStart, (int)startMs); // TARGET CASTING Pull_Start_Time <7::Ergon_phase_3_PullStart>
            Emit("ErgonP3Ex6Pull", ErgonAt(x, y), (int)startMs, -1); // BLACK_HOLE_APPEAR, FLASH SCREEN 3000 / (start + pulling - 4000) / 3000
            return i;
        }

        int X6PullStep(int i)
        {
            int b = i * ErgonObjRules.Stride, now = TickIndex, age = X6StateAge(i);
            int h = ErgonP3Find(ErgonP3Obj.X6Hole);

            if (h >= 0)
            {
                ErgonSetRowPos(i, ErgonObjX(h), ErgonObjY(h)); // FOLLOWING TARGET 1 1 1
            }

            float x = ErgonObjX(i), y = ErgonObjY(i);
            int startMs = (int)Math.Round(ErgonObjP(i, 0)), pullMs = (int)Math.Round(ErgonObjP(i, 1)), phase = (int)Math.Round(ErgonObjP(i, 2));
            var q = ErgonP2Var;

            if (ErgonObj[b + ErgonObjRules.Cur] == 0)
            {
                // Start: animation rate 4000 / Pull_Start_Time -> f2 (4000) at Pull_Start_Time -> Pull
                if (age >= X6Ticks(startMs))
                {
                    X6SetState(i, 1);
                    ErgonCastStart(ErgonP3Rules.X6CastPull, pullMs); // TARGET CASTING Pulling_Time <7::Ergon_phase_3_Pull>

                    if (h >= 0)
                    {
                        X6HoleSet(h, X6HPull); // f0: blackhole custom 2
                    }

                    // T5 CHECK TIME 50 (IS IN FRAME 0) PULL APPENDAGE VALIDTIME 150 (PROJECT RULES X6-3 / X6-10)
                    q[ErgonP3Rules.X6PullFrom] = now + X6Ticks(50);
                    q[ErgonP3Rules.X6PullUntil] = now + X6Ticks((pullMs - 1) / 50 * 50 + 150);
                    q[ErgonP3Rules.X6PullX8] = (int)Math.Round(x * 8);
                    q[ErgonP3Rules.X6PullY8] = (int)Math.Round(y * 8);
                    Emit("ErgonP3Ex6Pulling", ErgonAt(x, y), pullMs, -1); // SHAKING 4 500, BLACK_HOLE_START_ST + LOOP_ST
                }

                return 1;
            }

            q[ErgonP3Rules.X6PullX8] = (int)Math.Round(x * 8);
            q[ErgonP3Rules.X6PullY8] = (int)Math.Round(y * 8);

            // T1 CHECK TIME 100 (IS IN FRAME 0): bullets with isPulled 0 -> Bullet_Pulling (phase 0) / Bullet_Pulling_Phase_2 (phase 1)
            if (age > 0 && age % 6 == 0 && age < X6Ticks(pullMs))
            {
                X6CatchBullets(phase, x, y);
            }

            // Pull: animation rate 4000 / Pulling_Time -> f2 (4040) DESTROY
            if (age >= X6Ticks((int)(4040L * pullMs / 4000)))
            {
                if (ErgonAiVar[ErgonRules.VCastName] == ErgonP3Rules.X6CastPull)
                {
                    ErgonCastCancel();
                }

                if (phase == 1)
                {
                    X6StandVolleys();
                }

                Emit("ErgonP3Ex6PullEnd", ErgonAt(x, y), 0, -1);
                return 0;
            }

            return 1;
        }

        void X6CatchBullets(int phase, float hx, float hy)
        {
            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                int b = r * ErgonObjRules.Stride, k = ErgonObj[b];

                if (phase == 0 && k == ErgonP3Obj.Bullet && ErgonObj[b + ErgonObjRules.Cur] != 2)
                {
                    X6PullBulletInit(r, hx, hy);
                }
                else if (phase == 1 && k == ErgonP3Obj.X6Volley && ErgonObj[b + ErgonObjRules.Aux2] == 0 && ErgonObj[b + ErgonObjRules.Cnt] <= TickIndex)
                {
                    ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
                    ErgonSetP(r, 7, hx);
                    ErgonSetP(r, 8, hy);
                }
            }
        }

        // phase 1: T13 CHECK TIME 100 (on the bullet's Pulling clock): the pull object is gone -> SET STAND ACTION
        void X6StandVolleys()
        {
            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                int b = r * ErgonObjRules.Stride;

                if (ErgonObj[b] == ErgonP3Obj.X6Volley && ErgonObj[b + ErgonObjRules.Aux2] != 0 && ErgonObj[b + ErgonObjRules.Cur] == 0)
                {
                    int off = TickIndex - ErgonObj[b + ErgonObjRules.Aux2];
                    ErgonObj[b + ErgonObjRules.Cur] = Math.Max(6, (off + 5) / 6 * 6);
                }
            }
        }

        void X6PullPlayers()
        {
            var q = ErgonP2Var;
            int from = q[ErgonP3Rules.X6PullFrom];

            if (from == 0 || TickIndex > q[ErgonP3Rules.X6PullUntil])
            {
                return;
            }

            int k = TickIndex - from;

            if (k <= 0 || k % 2 != 0)
            {
                return;
            }

            int dt = DragonRules.Ms(2);
            float sx = (int)(ErgonP3Rules.X6PullSpeedX * dt / 30f), sy = (int)(ErgonP3Rules.X6PullSpeedY * dt / 30f), md = ErgonP3Rules.X6PullMin;
            float tx = q[ErgonP3Rules.X6PullX8] / 8f, ty = q[ErgonP3Rules.X6PullY8] / 8f;
            var g = ErgonRoomGeo;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || PlayerInvulnerable(p))
                {
                    continue;
                }

                var c = ErgonPx(p.Position);
                float x = c.x, y = c.y;
                float nx = tx > x ? Math.Min(x + sx, tx) : Math.Max(x - sx, tx), ny = ty > y ? Math.Min(y + sy, ty) : Math.Max(y - sy, ty);
                bool ax = Math.Abs(x - tx) < md, ay = Math.Abs(y - ty) < md;

                if (ax && ay)
                {
                    continue;
                }

                if (PullFree(g, ax ? x : nx, ay ? y : ny))
                {
                    p.Position = ErgonAt(ax ? x : nx, ay ? y : ny);
                }
                else if (!ax && PullFree(g, nx, y))
                {
                    p.Position = ErgonAt(nx, y);
                }
                else if (!ay && PullFree(g, x, ny))
                {
                    p.Position = ErgonAt(x, ny);
                }
            }
        }

        // ---------------- a bullet caught by a phase-0 pull (Bullet_Pulling) ----------------
        void X6PullBulletInit(int r, float hx, float hy)
        {
            int b = r * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            double a = ErgonObjP(r, 0) * Math.PI / 180;
            float sp = ErgonObjP(r, 1);
            // Init_Bullet_Pull: saved = the bullet's speed, Pull_Speed = Pull_Speed_Base 50, angle to the blackhole
            ErgonObj[b + ErgonObjRules.K] = ErgonP3Obj.X6PullBullet;
            ErgonObj[b + ErgonObjRules.Cur] = 0;
            ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
            X6PullAim(r, (float)(dir * Math.Cos(a) * sp), (float)(Math.Sin(a) * sp), ErgonP3Rules.X6BulletPullBase, hx, hy);
        }

        void X6PullAim(int r, float svx, float svy, float ps, float hx, float hy)
        {
            float dx = hx - ErgonObjX(r), dy = hy - ErgonObjY(r);
            double len = Math.Sqrt(dx * dx + dy * dy);
            float ux = len > 1e-4 ? (float)(dx / len) : 0, uy = len > 1e-4 ? (float)(dy / len) : 0;
            ErgonSetP(r, 5, svx);
            ErgonSetP(r, 6, svy);
            ErgonSetP(r, 7, ps);
            ErgonSetP(r, 8, ps * ux + svx);
            ErgonSetP(r, 9, ps * uy + svy);
        }

        int X6PullBulletStep(int i)
        {
            int b = i * ErgonObjRules.Stride, now = TickIndex;

            if (ErgonObj[b + ErgonObjRules.Cur] == 2)
            {
                return now - ErgonObj[b + ErgonObjRules.Cnt] < ErgonP3Rules.BulletLastMs * 60 / 1000 ? 1 : 0; // bullet_last
            }

            if (ErgonObjMs(i) >= 30000)
            {
                return 0;
            }

            int age = now - ErgonObj[b + ErgonObjRules.Aux2];

            // T2 CHECK TIME 500 (the blackhole exists): saved x 0.6, Pull_Speed = clamp(x 1.4, 0, 400), re-aim
            if (age > 0 && age % 30 == 0)
            {
                int h = ErgonP3Find(ErgonP3Obj.X6Hole);

                if (h >= 0)
                {
                    X6PullAim(i, ErgonObjP(i, 5) * .6f, ErgonObjP(i, 6) * .6f, Math.Min(ErgonObjP(i, 7) * 1.4f, 400f), ErgonObjX(h), ErgonObjY(h));
                }
            }

            float x = ErgonObjX(i) + ErgonObjP(i, 8) * FixedStep, y = ErgonObjY(i) + ErgonObjP(i, 9) * FixedStep;
            ErgonSetRowPos(i, x, y);

            // T4 / T5 CHECK TIME 1000: out of (-100, -250) .. (1600, 650) -> Out_Time; back inside -> off; T6 -> custom 0 (Last)
            if (age > 0 && age % 60 == 0)
            {
                bool outside = x < -100 || x > 1600 || y < -250 || y > 650;

                if (outside && ErgonObj[b + ErgonObjRules.Cnt] == 0)
                {
                    ErgonObj[b + ErgonObjRules.Cnt] = now;
                }
                else if (!outside)
                {
                    ErgonObj[b + ErgonObjRules.Cnt] = 0;
                }
            }

            int outAt = ErgonObj[b + ErgonObjRules.Cnt];

            if (outAt != 0 && (now - outAt) * 1000f / 60f >= ErgonObjP(i, 3))
            {
                ErgonObj[b + ErgonObjRules.Cur] = 2;
                ErgonObj[b + ErgonObjRules.Cnt] = now;
                return 1;
            }

            // T8 CHECK TIME EX 100 IMMEDIATE: target box within 13 -> stack +20, APPEND HIT (120), gauge -9n / -3n; the bullet is spent
            if (age % 6 == 0)
            {
                float z = ErgonObjP(i, 4);

                foreach (var p in Players)
                {
                    if (ErgonExProjectileTouches(p, x, y - z, ErgonP3Rules.BulletRadius))
                    {
                        if (!ErgonP3Hurt(i, p, ErgonP3Rules.BulletBonus, ErgonP3Rules.BulletStack, 3, 9, 3, "ergon3_bullet")) continue;
                        Emit("ErgonP3BulletHit", ErgonAt(x, y), 0, p.Id);
                        return 0;
                    }
                }
            }

            return 1;
        }

        // ---------------- avatars 109120514 / 109120515 + manager 109120516 ----------------
        void X6SpawnAvatar(float x, float y, int variant, float ax, float ay)
        {
            // ON SET: avatar_0 X > 0 -> RIGHT (else LEFT), REVERSE at f4; avatar_1 X > 0 -> LEFT (else RIGHT); both end facing the boss
            int dir = variant == 0 ? (ax > 0 ? 1 : -1) : (ax > 0 ? -1 : 1);
            X6SetState(ErgonSpawn(ErgonP3Obj.X6Avatar, x, y, dir, ax, ay, x, y, variant), 0);
        }

        int X6AvatarStep(int i)
        {
            int b = i * ErgonObjRules.Stride;
            double ms = X6StateAge(i) * 1000.0 / 60.0;

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    {
                        // Start (80 400 80 60 80x2 200 100x2): f0-3 (0-620) 90 % ACCEL, f4-5 (620-780) 10 % ACCEL, f8@1080 -> Loop
                        double u = Math.Min(1, ms / 620), w = ms < 620 ? 0 : Math.Min(1, (ms - 620) / 160);
                        double k = .9 * (2 * u - u * u) + .1 * (2 * w - w * w);
                        ErgonSetRowPos(i, ErgonObjP(i, 2) + (float)(ErgonObjP(i, 0) * k), ErgonObjP(i, 3) + (float)(ErgonObjP(i, 1) * k));

                        if (ErgonObjP(i, 4) < .5f && ms >= 620 && (ErgonObj[b + ErgonObjRules.Aux] & 1) == 0)
                        {
                            ErgonObj[b + ErgonObjRules.Aux] |= 1;
                            ErgonObj[b + ErgonObjRules.Dir] = -ErgonObj[b + ErgonObjRules.Dir]; // avatar_0 B5 SET DIRECTION REVERSE
                        }

                        if (ms >= 1080)
                        {
                            X6SetState(i, 1);
                        }

                        return 1;
                    }
                case 2:
                    return ms < 960 ? 1 : 0; // Attack (100x5 60 300 100 60): f7@860 TREE_GROW, f8@960 DESTROY
            }

            return 1;
        }

        // Attack f0: target = the boss (PROJECT RULE X6-7) -> 109119281 POS 100 -60 ARG (a + 90, a - 90, 8, 300, 100) (Pre_Delay 1000)
        void X6AvatarAttack(int i)
        {
            X6SetState(i, 2);
            int dir = ErgonObjDir(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);
            var bp = ErgonBossPx;
            float a = X6Angle(x, y, bp.x, bp.y, dir);
            SpawnErgonFan(x + 100 * dir, y - 60, 0, dir, a + 90, a - 90, 8, 300, 100);
        }

        int X6AvatarMgrStep(int i)
        {
            int b = i * ErgonObjRules.Stride, live = 0, idle = 0;

            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                if (ErgonObjKind(r) == ErgonP3Obj.X6Avatar)
                {
                    live++;

                    if (ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Cur] == 1)
                    {
                        idle++;
                    }
                }
            }

            if (live == 0)
            {
                return 0; // T0: no 109120514 / 109120515 -> DESTROY
            }

            int age = X6StateAge(i);

            // Attack T1 CHECK TIME 100: Cool_End <= now and an avatar in etc 0 (Loop) -> Reset_Time, one at random -> custom 1 (Attack)
            if (ErgonObj[b + ErgonObjRules.Cur] == 1 && age > 0 && age % 6 == 0 && TickIndex >= ErgonObj[b + ErgonObjRules.Aux2] && idle > 0)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = TickIndex + X6Ticks((int)Math.Round(ErgonObjP(i, 0)));
                int pick = ErRr(0, idle - 1), seen = 0;

                for (int r = 0; r < ErgonObjRules.Cap; r++)
                {
                    if (ErgonObjKind(r) == ErgonP3Obj.X6Avatar && ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Cur] == 1 && seen++ == pick)
                    {
                        X6AvatarAttack(r);
                        break;
                    }
                }
            }

            return 1;
        }

        // ---------------- avatar_2 109120520 ----------------
        void X6SpawnAvatar2(float x, float y)
        {
            // Avatar_Dummy ON SET: rs(0, 1, 2) -> Loop_n (R_ERGON_3RD_EGO_APPEAR + AlterEgoCreate_02)
            int i = ErgonSpawn(ErgonP3Obj.X6Avatar2, x, y, 1, Array.Empty<float>());
            X6SetState(i, ErRr(0, 2));
        }

        int X6Avatar2Step(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], age = X6StateAge(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (cur > 2)
            {
                return age < X6Ticks(660) ? 1 : 0; // Attack_n (100 80x2 100 200 100 80): f5@560 TREE_GROW, f6@660 DESTROY
            }

            // T0 CHECK TIME 100: face the nearest character
            if (age > 0 && age % 6 == 0)
            {
                X6FaceRow(i, X6Nearest(x, y, false));
            }

            // T2 CHECK TIME 1500 -> Attack_n: f0 nearest character angle -> 109119281 POS 100 -60 ARG (a + 60, a - 60, 6, 300, 100), then face it
            if (age >= X6Ticks(1500))
            {
                X6SetState(i, 3 + cur);
                var p = X6Nearest(x, y, false);
                int dir = ErgonObjDir(i);
                float a = 0;

                if (p != null)
                {
                    var q = ErgonPx(p.Position);
                    a = X6Angle(x, y, q.x, q.y, dir);
                }

                SpawnErgonFan(x + 100 * dir, y - 60, 0, dir, a + 60, a - 60, 6, 300, 100);
                X6FaceRow(i, p);
            }

            return 1;
        }

        void X6FaceRow(int i, PlayerState p)
        {
            if (p == null)
            {
                return;
            }

            float px = ErgonPx(p.Position).x, x = ErgonObjX(i);

            if (Math.Abs(px - x) > .001f)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Dir] = px > x ? 1 : -1;
            }
        }

        // ---------------- staff 109120518 ----------------
        int X6StaffStep(int i)
        {
            int b = i * ErgonObjRules.Stride, age = X6StateAge(i), dir = ErgonObjDir(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    if (age >= X6Ticks(380))
                    {
                        X6SetState(i, 1); // staff_start (300 80x2) f2 -> Rotate
                    }

                    return 1;
                case 1:
                    {
                        // Rotate f1@500: Start_Angle_Staff 0, T1 CHECK TIME EX 800 IMMEDIATE: angle += 60 -> 109119281 POS 0 0
                        //  ARG (angle, angle + 360, 10, 300, 150, 1000)
                        int f1 = X6Ticks(500);

                        if (age >= f1 && (age - f1) % 48 == 0)
                        {
                            float a = ErgonObjP(i, 0) + 60;
                            ErgonSetP(i, 0, a);
                            SpawnErgonFan(x, y, 0, dir, a, a + 360, 10, 300, 150, 1000);
                        }

                        return 1;
                    }
                default:
                    {
                        // Wait (200x2 100 20): INTERPOLATION f0-2 (0-500) to the boss OFFSET -120 -80 ACCEL, f3@500 DESTROY
                        double u = Math.Min(1, age * 1000.0 / 60.0 / 500), k = 2 * u - u * u;
                        float fx = ErgonObjP(i, 1), fy = ErgonObjP(i, 2);
                        ErgonSetRowPos(i, fx + (ErgonObjP(i, 3) - fx) * (float)k, fy + (ErgonObjP(i, 4) - fy) * (float)k);
                        return age < X6Ticks(500) ? 1 : 0;
                    }
            }
        }

        void X6StaffWait(int i)
        {
            var bp = ErgonBossPx;
            int dir = ErgonObjDir(i);
            ErgonSetP(i, 1, ErgonObjX(i));
            ErgonSetP(i, 2, ErgonObjY(i));
            ErgonSetP(i, 3, bp.x - 120 * dir);
            ErgonSetP(i, 4, bp.y - 80);
            X6SetState(i, 2);
        }

        // ---------------- bead 109120519 ----------------
        void X6OrbSet(int i, int cur)
        {
            int b = i * ErgonObjRules.Stride;
            X6SetState(i, cur);

            if (cur == 2)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = 1; // Loop_Shot ON SET: T0 on (CHECK TIME EX 800)
                ErgonObj[b + ErgonObjRules.Hit] = TickIndex;
            }
            else
            {
                ErgonObj[b + ErgonObjRules.Aux2] = 0;
            }

            if (cur == 3)
            {
                ErgonSetP(i, 2, 0); // Last f0: Reset_Last (angle 0) + B0
                X6OrbLast(i, 0);
            }
        }

        // bead_last B0: 109119009 LEVEL -1 POS 0 -1 0 ARG (angle + 0 / 60 / 120 / 180 / 240, 300, 0, 1)
        void X6OrbLast(int i, float a)
        {
            int dir = ErgonObjDir(i);
            float x = ErgonObjX(i), y = ErgonObjY(i) - 1;

            for (int k = 0; k < 5; k++)
            {
                SpawnErgonBullet(x, y, 0, dir, a + 60 * k, 300, 0, 1);
            }
        }

        int X6OrbStep(int i)
        {
            int b = i * ErgonObjRules.Stride, age = X6StateAge(i), dir = ErgonObjDir(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    if (age >= X6Ticks(900))
                    {
                        X6SetState(i, 1); // bead_start f15 (900) -> Loop
                    }

                    return 1;
                case 2:
                    {
                        int bits = ErgonObj[b + ErgonObjRules.Aux2];

                        if ((bits & 4) == 0 && age >= X6Ticks(8200))
                        {
                            bits = 4; // T2 CHECK TIME 8200: End_Bullet, T0 / T1 off
                        }

                        // T0 CHECK TIME EX 800: Reset (count 0, Speed_Base + 30, Start_Angle cycle + 60) -> T1 on (evaluated this update)
                        if ((bits & 1) != 0 && TickIndex - ErgonObj[b + ErgonObjRules.Hit] >= X6Ticks(800))
                        {
                            ErgonObj[b + ErgonObjRules.Hit] = TickIndex;
                            ErgonObj[b + ErgonObjRules.Aux] = 0;
                            ErgonSetP(i, 0, ErgonObjP(i, 0) + 30);
                            ErgonSetP(i, 1, X6Cycle(ErgonObjP(i, 1) + 60));
                            bits |= 2;
                        }

                        // T1: Bullet_Num < 10 -> + 1, angle = 36 n + Start_Angle, 109119009 POS 0 -1 0 ARG (angle, Speed_Base, 0, 1); else T1 off
                        if ((bits & 2) != 0)
                        {
                            int nb = ErgonObj[b + ErgonObjRules.Aux];

                            if (nb < 10)
                            {
                                nb++;
                                ErgonObj[b + ErgonObjRules.Aux] = nb;
                                SpawnErgonBullet(x, y - 1, 0, dir, 36 * nb + ErgonObjP(i, 1), ErgonObjP(i, 0), 0, 1);
                            }
                            else
                            {
                                bits &= ~2;
                            }
                        }

                        ErgonObj[b + ErgonObjRules.Aux2] = bits;
                        return 1;
                    }
                case 3:
                    // T1 CHECK TIME EX 200 REPEAT 3: angle + 30 -> B0; [on end of animation] bead_last 1020
                    if (age > 0 && age % 12 == 0 && age <= 36)
                    {
                        float a = ErgonObjP(i, 2) + 30;
                        ErgonSetP(i, 2, a);
                        X6OrbLast(i, a);
                    }

                    return age < X6Ticks(1020) ? 1 : 0;
            }

            return 1;
        }

        // ---------------- timebomb_ring 109119283 ----------------
        bool X6InBand(PlayerState p, float x, float y, float inner, float outer)
        {
            return CrystalInBand(p, x, y, inner, outer);
        }

        void X6RingBullets(float x, float y, float inner, float outer, int from, int to)
        {
            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                int b = r * ErgonObjRules.Stride;

                if (ErgonObj[b] != ErgonP3Obj.Bullet || ErgonObj[b + ErgonObjRules.Cur] != from)
                {
                    continue;
                }

                float dx = ErgonObjX(r) - x, dy = ErgonObjY(r) - y - ErgonObjP(r, 4), d2 = dx * dx + dy * dy;

                if (d2 >= inner * inner && d2 <= outer * outer &&
                    (to != 0 || !ErgonP3InAnyTimeBullet(ErgonObjX(r), ErgonObjY(r), ErgonObjP(r, 4))))
                {
                    ErgonObj[b + ErgonObjRules.Cur] = to;
                }
            }
        }

        int X6TbRingStep(int i)
        {
            int b = i * ErgonObjRules.Stride, age = X6StateAge(i);
            float x = ErgonObjX(i), y = ErgonObjY(i), inner = ErgonObjP(i, 1), outer = inner * 1.5f; // Circle_Out_Scale = In x 1.5

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    // TimeBulletRing_Start (960 480 60x8 0) at rate 1920 / Start_Delay: f9 (1860) -> Loop
                    if (age >= X6Ticks((int)Math.Round(1860 * ErgonObjP(i, 2) / 1920)))
                    {
                        X6SetState(i, 1);
                    }

                    return 1;
                case 1:
                    {
                        // T2 CHECK TIME EX 200 IMMEDIATE: target boxes in In .. Out -> SLOW 100 -1 1000 50 50
                        if (age % 12 == 0)
                        {
                            foreach (var p in Players)
                            {
                                if (ErgonP3HasCrystal(p) && X6InBand(p, x, y, inner, outer))
                                {
                                    ErgonP3Slow(p);
                                }
                            }
                        }

                        // T3 CHECK TIME 50: bullets (GetSpeed 1) in the band -> custom 1 (Slow)
                        if (age > 0 && age % 3 == 0)
                        {
                            X6RingBullets(x, y, inner, outer, 0, 1);
                        }

                        // T1 CHECK TIME 100: TimeBomb_Current += 100 -> >= End (Time) -> custom 1 (Boom)
                        if (age > 0 && age % 6 == 0 && age * 1000 >= ErgonObjP(i, 0) * 60)
                        {
                            X6SetState(i, 2);
                            int n = 0;

                            // Boom f0: target boxes in the band -> timebomb_hold_object ARG 2000 (no ADD STACK here); gauge -20 / -5 x n once
                            foreach (var p in Players)
                            {
                                if (ErgonP3HasCrystal(p) && X6InBand(p, x, y, inner, outer))
                                {
                                    if (ErgonP3TimeHold(p, 0)) n++;
                                }
                            }

                            if (n > 0)
                            {
                                ErgonP3ExGaugeMinus(20, 5 * n);
                            }

                            X6RingBullets(x, y, inner, outer, 1, 0); // T3: Slow bullets in the band -> SET STAND ACTION
                            Emit("ErgonP3TimeBoom", ErgonAt(x, y), 2, -1);
                        }

                        return 1;
                    }
                default:
                    return age < X6Ticks(1080) ? 1 : 0; // TimeBulletRing_Last_00 (60x8 600 80) f9 DESTROY
            }
        }

        // ---------------- safe zone 109120528 / invincible 109120529 ----------------
        void X6SpawnSafe(float x, float y, float tx, float ty)
        {
            float spline = ErHalf() ? -100 : 100; // Init_PreObject: Spline_Y rs(-100, 100)
            X6SetState(ErgonSpawn(ErgonP3Obj.X6Safe, x, y, 1, 100, 14000, tx, ty, x, y, spline), 0);
        }

        int X6SafeStep(int i)
        {
            int b = i * ErgonObjRules.Stride, age = X6StateAge(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);
            double ms = age * 1000.0 / 60.0;

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    {
                        // Pre: INTERPOLATION TIME 1000 SPLINE (guide Move_X x 0.5, Spline_Y) to Target (PROJECT RULE X6-9) -> NEXT BEHAVIOR -> custom 0
                        float fx = ErgonObjP(i, 4), fy = ErgonObjP(i, 5), mx = ErgonObjP(i, 2) - fx, my = ErgonObjP(i, 3) - fy;
                        double u = Math.Min(1, ms / 1000);
                        ErgonSetRowPos(i, fx + (float)(2 * u * (1 - u) * mx * .5 + u * u * mx), fy + (float)(2 * u * (1 - u) * ErgonObjP(i, 6) + u * u * my));

                        if (ms >= 1000)
                        {
                            X6SetState(i, 1); // Crack_Start: R_ERGON_3RD_MAGIC_CIRCLE
                        }

                        return 1;
                    }
                case 1:
                    if (age >= X6Ticks(600))
                    {
                        X6SetState(i, 2); // safezonestart (60x11) f10 -> Loop
                    }

                    return 1;
                case 2:
                    // Loop: T3 CHECK TIME 100 bullets within Distance 100 -> DESTROY; Crack_Time later -> Crack_End
                    if (age > 0 && age % 6 == 0)
                    {
                        X6EatBullets(x, y, 100);
                    }

                    if (age >= X6Ticks((int)Math.Round(ErgonObjP(i, 1))))
                    {
                        X6SetState(i, 3);
                        X6SafeEnd(i, x, y);
                    }

                    return 1;
                default:
                    return age < X6Ticks(840) ? 1 : 0; // safezonelast (60x8 360 80) f9 DESTROY
            }
        }

        // Crack_End f0: the nearest target box within Distance 100 -> its player gets 109120529 ARG 5000 (CIRCLE_EXP, SHAKING 1 150)
        void X6SafeEnd(int i, float x, float y)
        {
            PlayerState best = null;
            float bd = ErgonP3Rules.SafeCrystalRadius * ErgonP3Rules.SafeCrystalRadius;

            foreach (var p in Players)
            {
                if (!ErgonP3HasCrystal(p))
                {
                    continue;
                }

                float d = CrystalDistanceSquared(p, x, y);

                if (d <= bd)
                {
                    bd = d;
                    best = p;
                }
            }

            if (best != null)
            {
                X6GiveInvincible(best, 5000);
            }

            Emit("ErgonP3Ex6SafeEnd", ErgonAt(x, y), best != null ? best.Id : -1, -1);
        }

        // 109120529: BEGIN GRAB MAXTIME Time + IMPROVED INVINCIBLE (PROJECT RULE X6-8)
        void X6GiveInvincible(PlayerState p, int ms)
        {
            var q = ErgonPx(p.Position);
            int r = ErgonSpawn(ErgonP3Obj.X6Invincible, q.x, q.y + 1, 1, ms);

            if (r >= 0)
            {
                ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id + 1;
            }

            p.Invulnerable = Math.Max(p.Invulnerable, ms / 1000f);
            p.StunTime = Math.Max(p.StunTime, ms / 1000f);
            Emit("ErgonP3Ex6Invincible", p.Position, ms, p.Id);
        }

        int X6InvincibleRow(PlayerState p)
        {
            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                if (ErgonObjKind(r) == ErgonP3Obj.X6Invincible && ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Aux] == p.Id + 1)
                {
                    return r;
                }
            }

            return -1;
        }

        int X6InvincibleStep(int i)
        {
            var p = ErgonP3PlayerById(ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] - 1);

            if (p == null || p.Departed)
            {
                return 0;
            }

            var q = ErgonPx(p.Position);
            ErgonSetRowPos(i, q.x, q.y + 1); // POS 0 1 0 FOLLOWING TARGET 1 0 0
            return ErgonObjMs(i) < ErgonObjP(i, 0) ? 1 : 0;
        }
    }
}
