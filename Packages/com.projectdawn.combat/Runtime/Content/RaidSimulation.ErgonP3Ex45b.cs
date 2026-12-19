#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈 EX5 object rows (split of RaidSimulation.ErgonP3Ex45.cs; rules / PROJECT RULES / 미확인 there)
    public partial class RaidSimulation
    {
        // ---------------- EX5 rows ----------------
        // 109122936: Start (f12 @960 -> Loop); Loop CHECK TIME 600 + DELAY 300; Calling CHECK TIME 100 x 20 at the target; End f12 @960 DESTROY
        bool StepEx5Field(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = Ex45Ph(i), pph = ph - Tick45;

            switch (cur)
            {
                case 0:
                    if (ph >= 960)
                    {
                        Ex45State(i, 1);
                    }

                    return true;
                case 1:
                    if (ErEvery(ph, pph, 600, false))
                    {
                        Ex5Meteor(ErRr(100, 775), ErRr(200, 600), ErRr(50, 70), Ex45Rr(120, 70), 2000); // FIX RIGHT, ARG rr(50, 70) rr(120, 70)
                        ErgonObj[b + ErgonObjRules.Aux] = TickIndex + ErgonP3Ticks(300);
                    }

                    if (ErgonObj[b + ErgonObjRules.Aux] != 0 && TickIndex >= ErgonObj[b + ErgonObjRules.Aux])
                    {
                        ErgonObj[b + ErgonObjRules.Aux] = 0;
                        Ex5Meteor(ErRr(775, 1655), ErRr(200, 600), ErRr(50, 70), Ex45Rr(120, 70), 2000);
                    }

                    return true;
                case 2:
                    if (ErgonObjP(i, 0) < 20 && ErEvery(ph, pph, 100, false))
                    {
                        ErgonSetP(i, 0, ErgonObjP(i, 0) + 1); // Calling_Max 20
                        var t = ErgonP3PlayerById(ErgonObj[b + ErgonObjRules.Aux2] - 1);

                        if (t != null && !t.Departed)
                        {
                            var c = ErgonPx(t.Position);
                            int dx = ErRr(-60, 60), dy = ErRr(-40, 40);
                            Ex5Meteor(c.x + dx, c.y + dy, ErRr(90, 110), ErRr(80, 100), 1000); // ARG rr(90, 110) rr(80, 100) 1000 0
                        }
                    }

                    return true;
                default:
                    return ph < 960;
            }
        }

        int Ex45Rr(int a, int b) => a <= b ? ErRr(a, b) : ErRr(b, a); // P45-8

        // 109119288 ARG Size Angle Distance: the body 109119289 starts at (D cos A, z D sin A) and falls over Time = D x 0.5
        void Ex5Meteor(float x, float y, float size, float angle, float distance)
        {
            double r = angle * Math.PI / 180;
            float time = distance * .5f;
            ErgonSpawn(ErgonP3Obj.Ex5Meteor, x, y, 1, size, angle, distance, time, distance * (float)Math.Cos(r), distance * (float)Math.Sin(r), time);
        }

        // the falling body now: (x offset, z) and the remaining InterTime (P45-12)
        // Display advances only the current segment. At a slow/resume boundary the
        // server has already saved the new origin and remaining time in P3..P5.
        public void Ex5MeteorBody(int i, out float ox, out float oz, out double remain, double aheadMs = 0)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);
            double k = cur == 1 ? 20 : 1, ph = Ex45Ph(i) + Math.Max(0, aheadMs), r0 = ErgonObjP(i, 3);
            double u = r0 <= 0 ? 1 : Math.Min(1, ph / (r0 * k));
            float x0 = ErgonObjP(i, 4), z0 = ErgonObjP(i, 5);
            ox = x0 + (0 - x0) * (float)u;
            oz = z0 + (20 - z0) * (float)u; // OFFSET 0 0 20
            remain = r0 - ph / k;
        }

        void Ex5MeteorSlow(int i, bool slow)
        {
            Ex5MeteorBody(i, out float ox, out float oz, out double remain);
            Ex45State(i, slow ? 1 : 0);
            ErgonSetP(i, 3, (float)Math.Max(0, remain));
            ErgonSetP(i, 4, ox);
            ErgonSetP(i, 5, oz);
        }

        public float ErgonMeteorRadius(int i) => 145f * ErgonObjP(i, 0) / 100f;

        // Normal and special meteors use the same projected ground radius. P6
        // keeps the original fall duration when P3 is rebased on a speed change.
        public float ErgonMeteorTravelLeft(int i, float aheadMs)
        {
            if (ErgonObjKind(i) == ErgonP3Obj.MeteorWarn)
                return Math.Max(0, 1 - (ErgonObjMs(i) + aheadMs) / 1000f);
            Ex5MeteorBody(i, out _, out _, out double remain, aheadMs);
            return (float)Math.Max(0, Math.Min(1, remain / Math.Max(1, ErgonObjP(i, 6))));
        }

        bool StepEx5Meteor(int i)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);
            double ph = Ex45Ph(i);

            if (cur == 2)
            {
                return ph < 960; // MeteorEx_05 f16 DESTROY
            }

            Ex5MeteorBody(i, out float ox, out float oz, out double remain);

            if (remain <= 1e-6)
            {
                // Meteor_Last f0 -> Boom f0 (R_ERGON_3RD_METEOR): DISTANCE <= 145 x Scale -> stack 25, meteor.atk 200, HP loss 3, gauge -10 / -3
                Ex45State(i, 2);
                float x = ErgonObjX(i), y = ErgonObjY(i), r = ErgonMeteorRadius(i);

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p))
                    {
                        continue;
                    }

                    var c = Ex45Crystal(p);

                    if (ErgonEngineDistance(c.x - x, c.y - y) <= r)
                    {
                        ErgonP3Hurt(i, p, 200, 25, 3, 10, 3, "ergon3_ex5_meteor");
                    }
                }

                return true;
            }

            // Meteor_Slow T7 CHECK TIME 50: no time circle / line holds the body -> SET STAND ACTION
            if (cur == 1 && ErEvery(ph, ph - Tick45, 50, false) && !ErgonP3InAnyTimeBullet(ErgonObjX(i) + ox, ErgonObjY(i) - oz))
            {
                Ex5MeteorSlow(i, false);
            }

            return true;
        }

        public bool IsEx5SlowLine(int row)
        {
            // Check both stored generations. Row numbers can be recycled during the same attack.
            if (row < 0 || row >= ErgonObjRules.Cap || ErgonP2Var[ErgonP3Rules.P45Tb] > ErgonObjRules.Cap) return false;
            int parent = Ex45Ref(ErgonP3Rules.P45Tb, ErgonP3Rules.P45TbBorn, ErgonP3Obj.Ex5TimeBullet);
            return parent >= 0 && Ex5Line(parent) == row;
        }

        // EX5: the literal 10 s parent cap removed the line before Chase_Off.
        // Keep the moving anchor for the start delay and its actual line duration.
        // Release just before the generic line Boom, independent of row iteration order.
        bool StepEx5TimeBullet(int i, double age)
        {
            int b = i * ErgonObjRules.Stride;

            int l = Ex5Line(i);
            if (l < 0 || age + Tick45 >= ErgonObjP(l, 3) + ErgonObjP(l, 0))
            {
                Ex5KillLine(i);
                return false;
            }

            int axis = (int)Math.Round(ErgonObjP(i, 3)), who = ErgonObj[b + ErgonObjRules.Aux] - 1;

            if (who >= 0)
            {
                var p = ErgonP3PlayerById(who);

                if (p != null && !p.Departed)
                {
                    var c = ErgonPx(p.Position);
                    ErgonSetRowPos(i, axis == 0 ? c.x : ErgonObjX(i), axis == 0 ? ErgonObjY(i) : c.y); // SET MOVE PARENT WITH AXIS 1 0 0 / 0 1 1
                }
            }

            ErgonSetRowPos(l, ErgonObjX(i), ErgonObjY(i) + (axis == 1 ? -80 : 0)); // the line FOLLOWING TARGET 1 1 1

            int lb = l * ErgonObjRules.Stride;

            if (ErgonObj[lb + ErgonObjRules.Cur] == 1)
            {
                double lph = (TickIndex - ErgonObj[lb + ErgonObjRules.Cnt]) * 1000.0 / 60.0;

                if (ErEvery(lph, lph - Tick45, 100, true))
                {
                    for (int r = 0; r < ErgonObjRules.Cap; r++)
                    {
                        if (ErgonObjKind(r) != ErgonP3Obj.Ex5Meteor || ErgonObjField(r, ErgonObjRules.Cur) != 0)
                        {
                            continue;
                        }

                        Ex5MeteorBody(r, out float ox, out float oz, out double remain);

                        if (remain > 1e-6 && ErgonP3PointInTb(l, ErgonObjX(r) + ox, ErgonObjY(r) - oz))
                        {
                            Ex5MeteorSlow(r, true); // custom 1 Meteor_Slow (Slow_Effect)
                        }
                    }
                }
            }

            return true;
        }

        // 109122934: Start (opposite of the boss, f0-9 INTERP -700 PARABOLA, f12 @1000 -> Loop_0); Attack_0 / Attack_1 (f1 @100 fan, f5 @420 -> next loop)
        bool StepEx5Avatar(int i, double age)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = Ex45Ph(i);

            if (cur == 0)
            {
                double u = Math.Min(1, age / 800);
                float fx = ErgonObjP(i, 0);
                ErgonSetRowPos(i, fx + (ErgonObjP(i, 2) - fx) * (float)u, ErgonObjP(i, 1)); // x linear (z 80 parabola: client)

                if (age >= 1000)
                {
                    Ex45State(i, 1);
                }

                return true;
            }

            if (cur == 2 || cur == 4)
            {
                if (ph >= 100 && ErgonObj[b + ErgonObjRules.Aux] == 0)
                {
                    ErgonObj[b + ErgonObjRules.Aux] = 1;
                    var t = Ex5Holder(); // HAVE FOLLOWING OBJECT PASSIVE 109122935

                    if (t != null)
                    {
                        float x = ErgonObjX(i), y = ErgonObjY(i);
                        int dir = ErgonObj[b + ErgonObjRules.Dir];
                        var c = ErgonPx(t.Position);
                        float a = Ex45Angle(x + 50, y - 80, c.x, c.y - 80, dir);

                        if (cur == 2)
                        {
                            SpawnErgonFan(x + 50 * dir, y - 80, 0, dir, a - 45, a + 45, 3, 600, 100); // Attack_0 ARG A-45 A+45 3 600 100
                        }
                        else
                        {
                            SpawnErgonFan(x + 50 * dir, y - 80, 0, dir, a + 45, a - 45, 3, 600, 100); // Attack_1 ARG A+45 A-45 3 600 100
                        }
                    }
                }

                if (ph >= 420)
                {
                    Ex45State(i, cur == 2 ? 3 : 1); // f5 -> Loop_1 / Loop_0
                }
            }

            return true;
        }

        // 109123367: Start (z +120, f2 @700 -> Loop); Loop CHECK TIME 300 top / bottom bullets; End (E63 f0) f3 @600 DESTROY
        bool StepEx5Staff(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = Ex45Ph(i);
            var bp = ErgonBossPx;
            ErgonSetRowPos(i, bp.x, bp.y + 1); // POS TARGET 0 1 80, FOLLOW AXIS TO TARGET

            switch (cur)
            {
                case 0:
                    if (ph >= 700)
                    {
                        Ex45State(i, 1);
                    }

                    return true;
                case 1:
                    if (ErEvery(ph, ph - Tick45, 300, false))
                    {
                        bool top = ErgonObj[b + ErgonObjRules.Aux] == 0;
                        ErgonObj[b + ErgonObjRules.Aux] = top ? 1 : 0;
                        float x = ErRr(50, 1550);

                        if (top)
                        {
                            SpawnErgonBullet(x, -200, 0, 1, ErRr(80, 100), 400, 8000); // MAP rr(50, 1550) / -200 ARG rr(80, 100) 400 8000
                        }
                        else
                        {
                            SpawnErgonBullet(x, 600, 0, 1, ErRr(-100, -80), 400, 8000); // MAP rr(50, 1550) / 600 ARG rr(-100, -80) 400 8000
                        }
                    }

                    return true;
                default:
                    return ph < 600;
            }
        }

        // 109123373: Warning 3000 (BOX Width x Height, FOA_RED) -> Loop: CHECK TIME 400 IS IN RECT AREA (feet) -> stack 30, att_5_attack.atk 50; T7 7000 DESTROY
        public void Ex5FloorFootprint(int i, out float length, out float width)
        {
            int inset = (int)Math.Round(ErgonObjP(i, 0)) == 1 ? 5 : 0;
            length = Math.Max(0, ErgonObjP(i, 3) - inset);
            width = Math.Max(0, ErgonObjP(i, 4) - inset);
        }

        bool StepEx5Floor(int i)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);
            double ph = Ex45Ph(i);

            if (cur == 0)
            {
                if (ph >= ErgonP3Rules.Ex5FloorIntroMs)
                {
                    Ex45State(i, 1);
                }

                return true;
            }

            if (ErEvery(ph, ph - Tick45, ErgonP3Rules.Ex5FloorPulseMs, false))
            {
                Ex5FloorFootprint(i, out float w, out float h);
                if (w <= 0 || h <= 0) return false;
                float x = ErgonObjX(i), y = ErgonObjY(i), ang = ErgonObjP(i, 1);

                foreach (var p in Players)
                {
                    if (ErgonCanHit(p) && ErgonGroundInRect(p, x, y, ang, 1, w, h))
                    {
                        ErgonP3Hurt(i, p, 50, 30, 2, 10, 3, "ergon3_ex5_floor", false); // HP LOSS 2, gauge -10 / -3 (P45-10 re-hit)
                    }
                }
            }

            return ph < ErgonP3Rules.Ex5FloorLifeMs;
        }

        // 109123548 effect (Start 960 / f15 @900 -> Loop; End when the floors end at 3000 + 7000; End f15 @900 DESTROY) + mask 109123556
        bool StepEx5FloorFx(int i, double age)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);
            double ph = Ex45Ph(i);

            if (cur == 0 && ph >= 900)
            {
                Ex45State(i, 1);
            }
            else if (cur == 1 && age >= 10000)
            {
                Ex45State(i, 2);
            }
            else if (cur == 2 && ph >= 900)
            {
                return false;
            }

            return true;
        }
    }
}
