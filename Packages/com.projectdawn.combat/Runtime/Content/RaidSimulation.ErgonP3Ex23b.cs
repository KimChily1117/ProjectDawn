#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- the EX2 / EX3 object rows (ErgonP3Obj 360-381; boss acts in RaidSimulation.ErgonP3Ex23.cs; sec-B3-ex.md §3-2-6 / §3-3,
    //  dumps p3/tools/b3_po.py <id>). Clocks: age = ms since the row's birth, ph = ms since its last action change (StateB / PhaseB);
    //  CHECK TIME timers count from the enabling action change. Angles as ErgonP3Common.cs (0 = +x mirrored by the row Dir, + = up).
    //  Rows created by MAP-placed managers keep Dir 1 (PROJECT RULE B3-E23-3: the manager's direction is not set by any trigger).
    public static partial class ErgonP3Rules
    {
        // The warning spans the swept hit box on active simulation ticks, not the full animation.
        public const int X23StaffRadius = 30, X23StaffStartMs = 1000, X23StaffFlightMs = 2000;
        public const int X23StaffSpeed = 500, X23StaffAccelMs = 50;
        public static float X23StaffAccelerate(float speed) => Math.Min(1200, speed * 1.1f);
        public static readonly float X23StaffRange = StaffTravel();

        static float StaffTravel()
        {
            float speed = X23StaffSpeed, distance = 0;
            for (int tick = 1; tick < X23DueTick(X23StaffFlightMs); tick++)
            {
                if (tick % X23DueTick(X23StaffAccelMs) == 0)
                    speed = (float)Math.Round(X23StaffAccelerate(speed) * 100) / 100;
                distance += speed * RaidSimulation.FixedStep;
            }
            return distance;
        }

        public const int X23SwordRadius = 250;
        public static int X23SwordHitMs(bool second) => second ? 1590 : 1090;
        public const int X23ThrustStartMs = 930, X23ThrustEndMs = 1350;
        public const int X23ThrustOffset = -16, X23ThrustWidth = 300, X23ThrustDepth = 100;
        public static int X23DueTick(int ms) => (ms * 60 + 999) / 1000;
        public static float X23ThrustTravel(double ms)
        {
            double u = (ms - X23ThrustStartMs) / (X23ThrustEndMs - X23ThrustStartMs);
            return 1450f * (float)Math.Max(0, Math.Min(1, u));
        }
    }

    public partial class RaidSimulation
    {
        int ErgonP3Ex23ObjStep(int i, int k)
        {
            if (k < ErgonP3Obj.X23Deer0 || k > ErgonP3Obj.X23Last)
            {
                return -1;
            }

            double age = (TickIndex - ErgonObjField(i, ErgonObjRules.Born)) * 1000.0 / 60.0, prev = PrevB(age);
            bool keep;

            switch (k)
            {
                case ErgonP3Obj.X23Deer0: keep = StepDeer0E23(i, age); break;
                case ErgonP3Obj.X23Ring0: keep = StepRingE23(i, age, true); break;
                case ErgonP3Obj.X23Deer1: keep = StepDeer1E23(i, age, prev); break;
                case ErgonP3Obj.X23Ring1: keep = StepRingE23(i, age, false); break;
                case ErgonP3Obj.X23Staff2: keep = StepStaff2E23(i); break;
                case ErgonP3Obj.X23BulletMgr: keep = StepBulletMgrE23(i, age, prev); break;
                case ErgonP3Obj.X23Deer2Mgr: keep = StepDeer2MgrE23(i, age, prev); break;
                case ErgonP3Obj.X23Deer2Mark: keep = true; break; // a dummy loop; deer_2 destroys it at its Deer_Last_2
                case ErgonP3Obj.X23Deer2: keep = StepDeer2E23(i, age); break;
                case ErgonP3Obj.X23Staff3: keep = StepStaff3E23(i, age, prev); break;
                case ErgonP3Obj.X23StaffFan: keep = StepTwoStateE23(i, 800, 380); break; // Start f3 @800 -> End, End f2 @380 DESTROY
                case ErgonP3Obj.X23Sword: keep = StepSwordE23(i, age, prev); break;
                case ErgonP3Obj.X23Slash:
                case ErgonP3Obj.X23Slash2: keep = age < 80; break; // dummy.ani 80 ms, the hit is checked at ON SET (SlashE23)
                case ErgonP3Obj.X23StaffMgr: keep = StepStaffMgrE23(i, age, prev); break;
                case ErgonP3Obj.X23RingStaff: keep = StepRingStaffE23(i); break;
                case ErgonP3Obj.X23ShootWarn: keep = StepShootWarnE23(i, age); break;
                case ErgonP3Obj.X23Shoot: keep = StepShootE23(i); break;
                case ErgonP3Obj.X23ThrustMgr: keep = StepThrustMgrE23(i, age, prev); break;
                case ErgonP3Obj.X23Thrust: keep = StepThrustE23(i, age); break;
                case ErgonP3Obj.X23LastStaff: keep = StepTwoStateE23(i, 1200, 680); break; // Start f1 @1200 -> End, End f3 @680 DESTROY
                case ErgonP3Obj.X23LastFan: keep = StepLastFanE23(i, age); break;
                default: keep = false; break;
            }

            return keep ? 1 : 0;
        }

        // Cur 0 for `startMs` (from birth) -> Cur 1 for `endMs` -> DESTROY (display rows)
        bool StepTwoStateE23(int i, double startMs, double endMs)
        {
            double ph = PhaseB(i);

            if (ErgonObjField(i, ErgonObjRules.Cur) == 0)
            {
                if (ph >= startMs - 1e-6)
                {
                    StateB(i, 1);
                }

                return true;
            }

            return ph < endMs - 1e-6;
        }

        // ================= EX2 =================

        // ---- 109120503 deer_0: Deer_Move INTERP f0..14 (0 -> 1340) ACCEL to MAP (Move_X, Move_Y) -> Deer_Last (f0 expring_0 ARG 150 rr(0, 360);
        //      f4 @400 DESTROY) ----
        bool StepDeer0E23(int i, double age)
        {
            if (ErgonObjField(i, ErgonObjRules.Cur) == 0)
            {
                double k = AccelB(age / 1340.0);
                float sx = ErgonObjP(i, 2), sy = ErgonObjP(i, 3), tx = ErgonObjP(i, 0), ty = ErgonObjP(i, 1);
                ErgonSetRowPos(i, (float)(sx + (tx - sx) * k), (float)(sy + (ty - sy) * k));

                if (age >= 1340 - 1e-6)
                {
                    StateB(i, 1);
                    ErgonSpawn(ErgonP3Obj.X23Ring0, tx, ty, ErgonObjField(i, ErgonObjRules.Dir), 150, ErRr(0, 360), 4000);
                }

                return true;
            }

            return PhaseB(i) < 400 - 1e-6;
        }

        // the boss SET CUSTOM ACTION 1 on expring_0 (Activate): End = now + Ring_Time
        void ActivateRing0E23(int r) => StateB(r, 2);

        // ---- 109120505 expring_0 (ring0 = true): Start 1200 -> Loop (waits for the boss) -> Activate (Ring_Time) -> Last;
        //      109120506 expring_1: Start 1200 -> Loop (Ring_Time) -> Last. Last f0: crystals farther than 125 x Size / 100 -> ring_exp
        //      (bonus 65, stack +30, HP loss 3 x grade); expring_0 gauge -15n / -5n without the Ex_On check, expring_1 with it; f6 @960 DESTROY.
        //      Poison 100 (ring_exp.atk) is not built.
        bool StepRingE23(int i, double age, bool ring0)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);
            double ph = PhaseB(i);
            int active = ring0 ? 2 : 1, last = ring0 ? 3 : 2; // expring_0: 1 Loop (waits), 2 Activate; expring_1: 1 Loop (timed)
            float time = ring0 ? ErgonObjP(i, 2) : ErgonObjP(i, 0), size = ring0 ? ErgonObjP(i, 0) : ErgonObjP(i, 1);

            if (cur == 0)
            {
                if (ph >= 1200 - 1e-6)
                {
                    StateB(i, 1); // expring_start f2 (300 900) -> Loop
                }

                return true;
            }

            if (cur == active)
            {
                if (ph >= time - 1e-6)
                {
                    StateB(i, last);
                    float x = ErgonObjX(i), y = ErgonObjY(i), r = 125 * size / 100;

                    foreach (var p in Players)
                    {
                        if (!ErgonCanHit(p) || CrystalDistanceB(p, x, y) <= r)
                        {
                            continue;
                        }

                        if (ring0)
                        {
                            if (ErgonP3Hurt(i, p, 65, 30, 3, 0, 0, "ergon3_ex2_ring_exp0"))
                                ErgonP3ExGaugeMinus(15, 5, needExOn: false); // expring_0: no c:Attack_Ex_On check (sec-B3 §3-2-6)
                        }
                        else
                        {
                            ErgonP3Hurt(i, p, 65, 30, 3, 15, 5, "ergon3_ex2_ring_exp1");
                        }
                    }
                }

                return true;
            }

            if (cur == last)
            {
                return ph < 960 - 1e-6;
            }

            return true; // expring_0 Loop: no exit until the boss activates it
        }

        // deer_1 109120504 at (x, y) facing dir, ARG (MoveTime_0, Speed_0, Start_Angle_0, Last_Angle_0, MoveTime_1, Speed_1, Last_Angle_1,
        //  MoveTime_2, Speed_2, Last_Angle_2); ON SET Move_Init_0 + T3 ON
        void SpawnDeer1E23(float x, float y, int dir, float[] a)
        {
            int i = ErgonSpawn(ErgonP3Obj.X23Deer1, x, y, dir, a);

            if (i >= 0)
            {
                InitDeer1RouteE23(i, 0);
            }
        }

        // Move_Init_r: Angle_Unit = (Last_r - Angle_Current) / (MoveTime_r x 0.01) (route 0 starts at Start_Angle_0); End = now + MoveTime_r.
        //  MoveTime 0 (E46 route 2): the division by zero is 미확인 (sec-B3 §6-3 2) -> PROJECT RULE unit 0 (the segment ends at its first
        //  T3 tick and only the display angle could differ)
        void InitDeer1RouteE23(int i, int r)
        {
            int b = i * ErgonObjRules.Stride;
            float time = ErgonObjP(i, r == 0 ? 0 : r == 1 ? 4 : 7), last = ErgonObjP(i, r == 0 ? 3 : r == 1 ? 6 : 9);

            if (r == 0)
            {
                ErgonSetP(i, 10, ErgonObjP(i, 2));
            }

            ErgonSetP(i, 11, time != 0 ? (last - ErgonObjP(i, 10)) / (time * .01f) : 0);
            ErgonObj[b + ErgonObjRules.Aux] = TickIndex + ErgonMsTicks(time);
            StateB(i, r); // T3 enabled now (CHECK TIME 100 counts from here)
        }

        // ---- deer_1: T3 every 100 ms: Angle += Unit; now < End -> SET SPEED Speed_r x (cos, -sin) USE MY DIRECTION; else T1 / T2 next update
        //      (Move_Init of the next route) or B6 (speed 0 -> Deer_Last_1, f4 @400 DESTROY). T6 every 800 ms from birth while moving:
        //      Ring_Size -= 3 -> expring_1 at the deer ARG 3000 Ring_Size Angle_Current ----
        bool StepDeer1E23(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];

            if (cur == 3)
            {
                return PhaseB(i) < 400 - 1e-6;
            }

            if (cur >= 11)
            {
                InitDeer1RouteE23(i, cur - 10); // T1 / T2 (enabled on the previous update) run now
                cur = cur - 10;
            }
            else
            {
                double ph = PhaseB(i);

                if (ErEvery(ph, PrevB(ph), 100, false))
                {
                    float ang = ErgonObjP(i, 10) + ErgonObjP(i, 11);
                    ErgonSetP(i, 10, ang);

                    if (TickIndex < ErgonObj[b + ErgonObjRules.Aux])
                    {
                        float speed = ErgonObjP(i, cur == 0 ? 1 : cur == 1 ? 5 : 8);
                        double a = ang * Math.PI / 180;
                        ErgonObj[b + ErgonObjRules.Hit] = (int)Math.Round(speed * Math.Cos(a) * 8);
                        ErgonObj[b + ErgonObjRules.Aux2] = (int)Math.Round(-speed * Math.Sin(a) * 8);
                    }
                    else if (cur < 2)
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = cur + 11; // B4 / B5: T3 off, T1 / T2 on (the speed stays)
                    }
                    else
                    {
                        ErgonObj[b + ErgonObjRules.Hit] = ErgonObj[b + ErgonObjRules.Aux2] = 0; // B6
                        StateB(i, 3);
                    }
                }
            }

            float x = ErgonObjX(i) + dir * ErgonObj[b + ErgonObjRules.Hit] / 8f * FixedStep, y = ErgonObjY(i) + ErgonObj[b + ErgonObjRules.Aux2] / 8f * FixedStep;
            ErgonSetRowPos(i, x, y);

            if (ErgonObj[b + ErgonObjRules.Cur] != 3 && ErEvery(age, prev, 800, false))
            {
                int n = (int)Math.Round(age / 800);
                ErgonSpawn(ErgonP3Obj.X23Ring1, x, y, dir, 3000, 100 - 3 * n, ErgonObjP(i, 10));
            }

            return true;
        }

        // ---- 109120196 ex_2 staff: Loop / Casting (custom 0: stays) / Rotate (custom 1: f2 @400 MAP (775, -80) + RIGHT; f3 @700 T1 every 800 ms
        //      IMMEDIATE: route 0 Start rr(20, 40) -> moon_0_dummy ARG (Start, Start - 200, 10, 175, 125, 0, 0), route 1 Start rr(-220, -200)
        //      -> (Start, Start + 200, ...), alternating) / Rotate_End (custom 2: f1 @280 DESTROY) ----
        bool StepStaff2E23(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = PhaseB(i), pph = PrevB(ph);

            if (cur == 3)
            {
                return ph < 280 - 1e-6;
            }

            if (cur != 2)
            {
                return true;
            }

            if (ph >= 400 - 1e-6 && pph < 400 - 1e-6)
            {
                ErgonSetRowPos(i, 775, -80);
                ErgonObj[b + ErgonObjRules.Dir] = 1;
            }

            if (ErEvery(ph - 700, pph - 700, 800, true))
            {
                int route = ErgonObjField(i, ErgonObjRules.P0) != 0 ? 1 : 0;
                int start = route == 0 ? ErRr(20, 40) : ErRrB(-200, -220);
                SpawnErgonFan(775, -80, 0, 1, start, route == 0 ? start - 200 : start + 200, 10, 175, 125, 0, 0);
                ErgonSetP(i, 0, 1 - route);
            }

            return true;
        }

        // bulletmanager 109120186 ARG (Shot_Route, Shot_Max) at the boss: x <= 775 -> Create_X 100 step +200, else 1450 step -200
        void SpawnBulletMgrE23(float x, float y, int route, int max)
        {
            ErgonSpawn(ErgonP3Obj.X23BulletMgr, x, y, 1, route, max, x <= 775 ? 100 : 1450, x <= 775 ? 200 : -200);
        }

        // ---- bulletmanager Route_0: CHECK TIME EX 1000 REPEAT Shot_Max IMMEDIATE: Create_X += step, Create_Y = rr(-150, -100) (route 0) /
        //      rr(550, 600) (route 1) -> 109119007 at MAP (Create_X, Create_Y) ARG rr(60, 80) 2 200 ----
        bool StepBulletMgrE23(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride;

            if (ErgonObj[b + ErgonObjRules.Aux] < (int)ErgonObjP(i, 1) && ErEvery(age, prev, 1000, true))
            {
                ErgonObj[b + ErgonObjRules.Aux]++;
                float cx = ErgonObjP(i, 2) + ErgonObjP(i, 3);
                ErgonSetP(i, 2, cx);
                float cy = ErgonObjP(i, 0) == 0 ? ErRr(-150, -100) : ErRr(550, 600);
                ErgonSpawn(ErgonP3Obj.NaShot4, cx, cy, 1, ErRr(60, 80), 2, 200);
            }

            return true; // destroyed by the boss (E47 / E48 f0)
        }

        // deer_2_manager 109122928 at the boss (E48 f23): Order_0..4 = a permutation of 0..4; ON SET: deer target 0
        void SpawnDeer2MgrE23(float x, float y)
        {
            var o = new float[] { 0, 1, 2, 3, 4 };

            for (int n = 4; n > 0; n--)
            {
                int j = ErRr(0, n);
                (o[n], o[j]) = (o[j], o[n]);
            }

            int i = ErgonSpawn(ErgonP3Obj.X23Deer2Mgr, x, y, ErDir, o[0], o[1], o[2], o[3], o[4]);

            if (i >= 0)
            {
                Deer2CreateE23(i, 0);
            }
        }

        // PROJECT RULE: one target per shuffled direction. A sixth spawn reused the
        // last offsets and scheduled another hit at the same spot (QA 24:02).
        const int Deer2Directions = 5;

        void Deer2CreateE23(int m, int num)
        {
            int b = m * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            float mx = ErgonObjX(m), my = ErgonObjY(m);
            int ring = (int)Math.Round(ErgonObjP(m, num));
            int d = ring == 0 || ring == 4 ? ErRr(450, 600) : ring == 2 ? ErRr(150, 250) : ErRr(250, 450);
            double a = (-18 - 36 * ring) * Math.PI / 180;
            ErgonSetP(m, 5, (float)(d * Math.Cos(a)));
            ErgonSetP(m, 6, (float)(-d * Math.Sin(a)));
            float tx = mx + dir * ErgonObjP(m, 5), ty = my + ErgonObjP(m, 6), time = 5000 + 3000 * num, size = 150 - 25 * num;
            int mark = ErgonSpawn(ErgonP3Obj.X23Deer2Mark, tx, ty, dir, num, time, size);
            int deer = ErgonSpawn(ErgonP3Obj.X23Deer2, mx, my, dir, num, time, size, mx, my, tx, ty, 0);

            if (deer >= 0 && mark >= 0)
            {
                ErgonObj[deer * ErgonObjRules.Stride + ErgonObjRules.Aux] = mark + 1;
                ErgonObj[deer * ErgonObjRules.Stride + ErgonObjRules.Aux2] = ErgonObjField(mark, ErgonObjRules.Born);
            }

            ErgonObj[b + ErgonObjRules.Aux] = num;
        }

        // Release the manager one interval after the last target. The deer own their marks.
        bool StepDeer2MgrE23(int i, double age, double prev)
        {
            if (ErEvery(age, prev, 200, false))
            {
                int num = ErgonObjField(i, ErgonObjRules.Aux);

                if (num + 1 < Deer2Directions)
                {
                    Deer2CreateE23(i, num + 1);
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        // ---- 109120187 deer_2: INTERP f0..15 (0 -> 1340) UNIFORM to its target -> Deer_Last_2 (f0 expring_1 ARG Ring_Time Ring_Size
        //      Angle_Current (0: deer_2 never sets it), the target destroyed; f4 @400 DESTROY) ----
        bool StepDeer2E23(int i, double age)
        {
            int b = i * ErgonObjRules.Stride;

            if (ErgonObj[b + ErgonObjRules.Cur] == 0)
            {
                double u = Math.Min(1, age / 1340.0);
                float sx = ErgonObjP(i, 3), sy = ErgonObjP(i, 4), tx = ErgonObjP(i, 5), ty = ErgonObjP(i, 6);
                ErgonSetRowPos(i, (float)(sx + (tx - sx) * u), (float)(sy + (ty - sy) * u));

                if (u >= 1 - 1e-9)
                {
                    StateB(i, 1);
                    ErgonSpawn(ErgonP3Obj.X23Ring1, tx, ty, ErgonObj[b + ErgonObjRules.Dir], ErgonObjP(i, 1), ErgonObjP(i, 2), ErgonObjP(i, 7));
                    int mark = ErgonObj[b + ErgonObjRules.Aux] - 1;

                    if (mark >= 0 && ErgonObjKind(mark) == ErgonP3Obj.X23Deer2Mark && ErgonObjField(mark, ErgonObjRules.Born) == ErgonObj[b + ErgonObjRules.Aux2])
                    {
                        ErgonKill(mark);
                    }
                }

                return true;
            }

            return PhaseB(i) < 400 - 1e-6;
        }

        // ================= EX3 =================

        // ---- 109122921 ex_3 staff (display): f1 @1200 six staff avatars 109122922 POS 0 0 100 ARG 0 / 60 / ... / 300; f2 @1300 DESTROY ----
        bool StepStaff3E23(int i, double age, double prev)
        {
            if (age >= 1200 - 1e-6 && prev < 1200 - 1e-6)
            {
                float x = ErgonObjX(i), y = ErgonObjY(i);
                int dir = ErgonObjField(i, ErgonObjRules.Dir);

                for (int n = 0; n < 6; n++)
                {
                    ErgonSpawn(ErgonP3Obj.X23StaffFan, x, y, dir, 60 * n, x, y); // INTERP f0..1 OFFSET (500 cos, -500 sin) ACCEL: client
                }
            }

            return age < 1300 - 1e-6;
        }

        // ---- 109122923 sword avatar: Avatar_0 (f1 @400, f6 @1090 hit, f13 @1990 DESTROY) / Avatar_1 (f1 @900, f6 @1590, f15 @2650);
        //      in frame 0 every 100 ms: nearest character -> Speed_X = 100 cos(getAngle(.., dir)), SET SPEED X Speed_X, Y Speed_X (the original
        //      Y AXIS reads Speed_X, kept); f1 speed 0; f6 characters at [DISTANCE] <= 250 -> Avatar_Blade (bonus 50, stack +25,
        //      HP loss 3 x grade, gauge -10n / -3n Ex_On); bleeding not built ----
        bool StepSwordE23(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            bool one = ErgonObjP(i, 0) != 0;
            double f1 = one ? 900 : 400, hit = ErgonP3Rules.X23SwordHitMs(one), end = one ? 2650 : 1990;
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (age < f1 - 1e-6)
            {
                if (ErEvery(age, prev, 100, false))
                {
                    var t = NearestE23(x, y);

                    if (t != null)
                    {
                        var c = ErgonPx(t.Position);
                        ErgonObj[b + ErgonObjRules.Aux] = (int)Math.Round(100 * Math.Cos(AngleB(x, y, c.x, c.y, dir) * Math.PI / 180) * 8);
                    }
                }

                float sx = ErgonObj[b + ErgonObjRules.Aux] / 8f;
                ErgonSetRowPos(i, x + dir * sx * FixedStep, y + sx * FixedStep);
            }

            if (age >= hit - 1e-6 && prev < hit - 1e-6)
            {
                foreach (var p in Players)
                {
                    var q = ErgonPx(p.Position);

                    if (ErgonCanHit(p) && ErgonEngineDistance(q.x - x, q.y - y) <= ErgonP3Rules.X23SwordRadius)
                    {
                        ErgonP3Hurt(i, p, 50, 25, 3, 10, 3, "ergon3_ex3_avatar");
                    }
                }
            }

            return age < end - 1e-6;
        }

        // ---- 109122926 staff_manager: T1 CHECK TIME EX 500 IMMEDIATE while Create_Num < Max: ring staff 109122924 at (d cos a, -0.5 d sin a),
        //      d rr(500, 650), a rr(Unit (n - 1), Unit n); T2 CHECK TIME EX Shoot_Time REPEAT Shoot_Num IMMEDIATE: a random crystal,
        //      Staff_Angle += Staff_Angle_Unit, shootwarning at (800 cos, -800 sin) ARG its id; T3 Pattern_Time DESTROY ----
        bool StepStaffMgrE23(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (age >= ErgonObjP(i, 1) - 1e-6)
            {
                return false;
            }

            if (ErgonObj[b + ErgonObjRules.Aux] < (int)ErgonObjP(i, 0) && ErEvery(age, prev, 500, true))
            {
                int n = ++ErgonObj[b + ErgonObjRules.Aux], unit = (int)Math.Round(ErgonObjP(i, 5));
                int d = ErRr(500, 650);
                double a = ErRr(unit * (n - 1), unit * n) * Math.PI / 180;
                ErgonSpawn(ErgonP3Obj.X23RingStaff, x + dir * (float)(d * Math.Cos(a)), y - .5f * (float)(d * Math.Sin(a)), dir);
            }

            if (ErgonObj[b + ErgonObjRules.Aux2] < (int)ErgonObjP(i, 3) && ErEvery(age, prev, ErgonObjP(i, 2), true))
            {
                ErgonObj[b + ErgonObjRules.Aux2]++;
                var t = RandomCrystalB();

                if (t != null)
                {
                    float ang = ErgonObjP(i, 4) + ErgonObjP(i, 6);
                    ErgonSetP(i, 4, ang);
                    double a = ang * Math.PI / 180;
                    ErgonSpawn(ErgonP3Obj.X23ShootWarn, x + dir * (float)(800 * Math.Cos(a)), y - (float)(800 * Math.Sin(a)), dir, t.Id);
                }
            }

            return true;
        }

        // ---- 109122924 ring staff (mine): Start f4 @2500 -> Shot: every 200 ms 109119279 at (100 cos a, -100 sin a), a = rr(-180, 180),
        //      ARG rr(a - 10, a + 10) 100 2000; every 100 ms nearest crystal -> speed 50 toward (x, y - z) (else 0); 4000 -> End (f2 @380 DESTROY) ----
        bool StepRingStaffE23(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];
            double ph = PhaseB(i), pph = PrevB(ph);

            if (cur == 0)
            {
                if (ph >= 2500 - 1e-6)
                {
                    StateB(i, 1);
                }

                return true;
            }

            if (cur == 2)
            {
                return ph < 380 - 1e-6;
            }

            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (ErEvery(ph, pph, 200, false))
            {
                int a = ErRrB(180, -180);
                double r = a * Math.PI / 180;
                SpawnExpBulletB(x + dir * (float)(100 * Math.Cos(r)), y - (float)(100 * Math.Sin(r)), dir, ErRr(a - 10, a + 10), 100, 2000);
            }

            if (ph >= 4000 - 1e-6)
            {
                StateB(i, 2);
                return true;
            }

            if (ErEvery(ph, pph, 100, false))
            {
                var t = CrystalByDistanceB(x, y, false);

                if (t != null)
                {
                    var c = CrystalB(t);
                    double a = AngleB(x, y, c.x, c.y - CrystalZB(t), dir) * Math.PI / 180;
                    ErgonObj[b + ErgonObjRules.Hit] = (int)Math.Round(50 * Math.Cos(a) * 8);
                    ErgonObj[b + ErgonObjRules.Aux2] = (int)Math.Round(-50 * Math.Sin(a) * 8);
                }
                else
                {
                    ErgonObj[b + ErgonObjRules.Hit] = ErgonObj[b + ErgonObjRules.Aux2] = 0;
                }
            }

            ErgonSetRowPos(i, x + dir * ErgonObj[b + ErgonObjRules.Hit] / 8f * FixedStep, y + ErgonObj[b + ErgonObjRules.Aux2] / 8f * FixedStep);
            return true;
        }

        // ---- 109123543 shootwarning: first update (LIMIT 1) Target_Angle = getAngle to its crystal (x, y - z); BOX 1700 x 100 (client);
        //      next update staff shoot 109123544 ARG Target_Angle; DELAY 2000 -> End (DESTROY). A missing crystal: the trigger never runs,
        //      the dummy is removed (PROJECT RULE B3-E23-5, no visual) ----
        bool StepShootWarnE23(int i, double age)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            float x = ErgonObjX(i), y = ErgonObjY(i);

            switch (ErgonObj[b + ErgonObjRules.Aux])
            {
                case 0:
                    {
                        var t = ErgonP3PlayerById((int)Math.Round(ErgonObjP(i, 0)));

                        if (t == null || !ErgonCanHit(t))
                        {
                            return false;
                        }

                        var c = CrystalB(t);
                        ErgonSetP(i, 1, AngleB(x, y, c.x, c.y - CrystalZB(t), dir));
                        ErgonObj[b + ErgonObjRules.Aux] = 1;
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                        return true;
                    }
                case 1:
                    ErgonSpawn(ErgonP3Obj.X23Shoot, x, y, dir, ErgonObjP(i, 1), ErgonP3Rules.X23StaffSpeed, x, y);
                    ErgonObj[b + ErgonObjRules.Aux] = 2;
                    return true;
                default:
                    return (TickIndex - ErgonObj[b + ErgonObjRules.Cnt]) * 1000.0 / 60.0 < 2000 - 1e-6;
            }
        }

        // ---- 109123544 staff shoot: Start f1 @1000 -> Shoot: speed 500 along Start_Angle (SET SPEED X / Y), every 50 ms x 1.1 (cap 1200);
        //      every update a 109119279 ARG rr(a - 190, a - 170) rr(100, 120) 2000 each 125 px moved; every update circle r 30 on the crystals
        //      -> stack +20 + Shoot_Staff (bonus 100), HP loss 2 x grade, gauge -10n / -3n (Ex_On), once per target; 2000 -> DESTROY ----
        bool StepShootE23(int i)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            double ph = PhaseB(i), pph = PrevB(ph);

            if (ErgonObj[b + ErgonObjRules.Cur] == 0)
            {
                if (ph >= ErgonP3Rules.X23StaffStartMs - 1e-6)
                {
                    StateB(i, 1);
                    ErgonSetP(i, 2, ErgonObjX(i));
                    ErgonSetP(i, 3, ErgonObjY(i));
                }

                return true;
            }

            if (ph >= ErgonP3Rules.X23StaffFlightMs - 1e-6)
            {
                return false;
            }

            if (ErEvery(ph, pph, ErgonP3Rules.X23StaffAccelMs, false))
            {
                ErgonSetP(i, 1, ErgonP3Rules.X23StaffAccelerate(ErgonObjP(i, 1)));
            }

            float ang = ErgonObjP(i, 0), v = ErgonObjP(i, 1);
            double a = ang * Math.PI / 180;
            float x = ErgonObjX(i) + dir * (float)(v * Math.Cos(a)) * FixedStep, y = ErgonObjY(i) - (float)(v * Math.Sin(a)) * FixedStep;
            ErgonSetRowPos(i, x, y);
            float px = ErgonObjP(i, 2), py = ErgonObjP(i, 3);

            if (Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) >= 125)
            {
                ErgonSetP(i, 2, x);
                ErgonSetP(i, 3, y);
                int ai = (int)Math.Round(ang);
                SpawnExpBulletB(x, y, dir, ErRr(ai - 190, ai - 170), ErRr(100, 120), 2000);
            }

            foreach (var p in Players)
            {
                if (ErgonExProjectileTouches(p, x, y, ErgonP3Rules.X23StaffRadius))
                {
                    ErgonP3Hurt(i, p, 100, 20, 2, 10, 3, "ergon3_ex3_shoot");
                }
            }

            return true;
        }

        // ---- 109122929 thrustmanager ARG Avatar_Num_Max (5): boss dir 1 -> X 0 dir 1, else X 1550 dir -1; CHECK TIME EX 400 REPEAT Max (not
        //      IMMEDIATE): the other side, Avatar_Y += 100 -> thrust avatar at MAP X, y + Avatar_Y (PROJECT RULE B3-E23-2: y from the manager),
        //      DELAY 200 another at y - Avatar_Y; CHECK TIME 4000 DESTROY ----
        bool StepThrustMgrE23(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride;
            float y = ErgonObjY(i);

            if (age >= 4000 - 1e-6)
            {
                return false;
            }

            if (ErgonObj[b + ErgonObjRules.Aux] < (int)ErgonObjP(i, 0) && ErEvery(age, prev, 400, false))
            {
                ErgonObj[b + ErgonObjRules.Aux]++;
                bool right = ErgonObjP(i, 2) > 0;
                ErgonSetP(i, 3, ErgonObjP(i, 3) + 100);
                ErgonSetP(i, 1, right ? 1550 : 0);
                ErgonSetP(i, 2, right ? -1 : 1);
                SpawnThrustE23(ErgonObjP(i, 1), y + ErgonObjP(i, 3), (int)ErgonObjP(i, 2));
            }

            int made = ErgonObj[b + ErgonObjRules.Aux2];

            if (made < ErgonObj[b + ErgonObjRules.Aux] && age >= 400 * (made + 1) + 200 - 1e-6)
            {
                ErgonObj[b + ErgonObjRules.Aux2]++;
                SpawnThrustE23(ErgonObjP(i, 1), y - ErgonObjP(i, 3), (int)ErgonObjP(i, 2));
            }

            return true;
        }

        // T5 ON SET: getY() <= -50 -> DESTROY at once (the row is not made)
        void SpawnThrustE23(float x, float y, int dir)
        {
            if (y > -50)
            {
                ErgonSpawn(ErgonP3Obj.X23Thrust, x, y, dir, dir, x);
            }
        }

        // ---- 109122930 thrust avatar: f5 @930 INTERP f5..11 (-> 1350) UNIFORM +1450 x dir; ATTACK BOX -16 -50 1 300 100 400 at f5..f11 once per
        //      target -> Avatar_Blade (bonus 50), stack +25 (no HP loss), gauge -10n / -3n WITHOUT the Ex_On check; f16 @2030 DESTROY ----
        bool StepThrustE23(int i, double age)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            float sx = ErgonObjP(i, 1), y = ErgonObjY(i);
            float x = sx + dir * ErgonP3Rules.X23ThrustTravel(age);
            ErgonSetRowPos(i, x, y);

            if (age >= ErgonP3Rules.X23ThrustStartMs - 1e-6 && age < ErgonP3Rules.X23ThrustEndMs - 1e-6)
            {
                foreach (var p in Players)
                {
                    int bit = 1 << (p.Id & 31);

                    if (!ErgonCanHit(p) || (ErgonObj[b + ErgonObjRules.Hit] & bit) != 0 || !BoxHitsE23(p, x, y, dir,
                        ErgonP3Rules.X23ThrustOffset, -ErgonP3Rules.X23ThrustDepth / 2, 1,
                        ErgonP3Rules.X23ThrustWidth, ErgonP3Rules.X23ThrustDepth, 400))
                    {
                        continue;
                    }

                    if (ErgonP3Hurt(i, p, 50, 25, 0, 0, 0, "ergon3_ex3_thrust_avatar"))
                        ErgonP3ExGaugeMinus(10, 3, needExOn: false);
                }
            }

            return age < 2030 - 1e-6;
        }

        // laststaff 109123547 at (x, y): ON SET six laststaff avatars 109123546 on a circle r 700 (CREATE PASSIVEOBJECT CIRCLE, Y rate 1;
        //  the first angle 0 = 미확인)
        void SpawnLastStaffE23(float x, float y)
        {
            ErgonSpawn(ErgonP3Obj.X23LastStaff, x, y, ErDir);

            for (int n = 0; n < 6; n++)
            {
                double a = n * 60 * Math.PI / 180;
                float sx = x + (float)(700 * Math.Cos(a)), sy = y - (float)(700 * Math.Sin(a));
                ErgonSpawn(ErgonP3Obj.X23LastFan, sx, sy, ErDir, sx, sy, x, y, ErRr(0, 359));
            }
        }

        // ---- laststaff avatar (display): INTERP f0..3 (-> 1160) ACCEL to the laststaff, f3 DESTROY ----
        bool StepLastFanE23(int i, double age)
        {
            double k = AccelB(age / 1160.0);
            float sx = ErgonObjP(i, 0), sy = ErgonObjP(i, 1), tx = ErgonObjP(i, 2), ty = ErgonObjP(i, 3);
            ErgonSetRowPos(i, (float)(sx + (tx - sx) * k), (float)(sy + (ty - sy) * k));
            return age < 1160 - 1e-6;
        }

        // an object [ATTACK BOX] (x, y, z, w, d, h) at (cx, cy), x mirrored by dir, against the player's damage boxes (BodyBoxHitsB's test)
        bool BoxHitsE23(PlayerState p, float cx, float cy, int dir, float ox, float oy, float oz, float w, float d, float h)
        {
            float x0 = dir > 0 ? cx + ox : cx - ox - w, x1 = x0 + w, y0 = cy + oy, y1 = y0 + d, z0 = oz, z1 = oz + h;
            var boxes = GiantBoxes;
            int n = PlayerDamageBoxes(p, boxes);
            var q = ErgonPx(p.Position);
            float pz = ErgonPz(p);

            for (int k = 0; k < n; k++)
            {
                var bx = boxes[k];
                float px0 = q.x + bx.X, px1 = px0 + bx.W, py0 = q.y + bx.Y, py1 = py0 + bx.D, pz0 = pz + bx.Z, pz1 = pz0 + bx.H;

                if (px0 <= x1 && px1 >= x0 && py0 <= y1 && py1 >= y0 && pz0 <= z1 && pz1 >= z0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
