using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-11 은자 에르곤 극 1페이즈 stage 2 -- the stage-2 passive objects of RaidSimulation.ErgonObj (RaidSimulation.ErgonObjects2.cs)
        //  on the same presenter slots as ErgonPresenter.Objects.cs (Warnings / CoverEffects; map space through MapSpace, offsets in map px,
        //  boxes turned with RotateLocal). Each warning is the object's own [CREATE SIMPLE WARNING] (dump/objects-annotated.txt):
        //   - bigrock Basic f4 / Loop ON SET: CIRCLE 700 (COPY SCALE PARENT), TIME 1500 + waiting_delay / waiting_delay + 600, POST 200
        //   - groundmiddlerock Shot ON SET: CIRCLE 300 at the landing point, TIME 700, POST 200
        //   - ergonclone OnePiece: ARC 2000 x 60 ROTATE clone_angle, TIME 1500, POST 200; StoneSignal: BOX 1000 x 50 TIME 2060 POST 200,
        //     ROTATE circleToEllipseAngle(-clone_angle, 0.29), following the clone
        //   - quakeshape 0_MoveStraight: clipped remaining path plus the live 50 px cell
        //     6_Decrease_Ring: CIRCLE radius x 2, TIME delay, POST 200, FOLLOWING TARGET
        //   - the boss's RING warnings (WarnRing, Attack_Normal_6_2 / 0): RING outer / inner TIME POST, following the boss
        //  Clips: bigrock Basic / Loop (Wait.act uses the same Loop.ani) / End, groundmiddlerock Basic / Loop / Shot, rockexplosion small /
        //  middle / big (COPY SCALE), bigenergyexplosion Explosion, clone OnePiece / OnePiece_Under / StoneSignal.
        //  ErgonPresenter.Impacts.cs draws the separate BOTTOM / NORMAL effects for the shape generators,
        //  chasingmolequake and BigEnergy (its base Warning ANI is empty).
        internal sealed partial class ErgonPresenter
        {
            // true when the kind is a stage-2 kind (drawn here)
            bool DrawErgonWarning2(RaidSimulation sim, int i, int k, Vector2 at, float age, int dir, float x, float y)
            {
                if (IsErgonP2Kind(k))
                {
                    return DrawErgonWarningP2(sim, i, k, at, age, dir, x, y); // 2026-12-12 phase-2 kinds 40-51 (ErgonPresenter.P2.cs)
                }

                float P(int n) => sim.ErgonObjP(i, n);

                switch (k)
                {
                    case ErgonObjRules.BigRock:
                    {
                        int from = sim.ErgonObjField(i, ErgonObjRules.Aux2);

                        if (from >= 0)
                        {
                            float scale = P(2) > 0 ? P(2) : 1f;
                            float wAge = age - from / 1000f;
                            A.DrawSimpleWarningCircle(at, 700 * scale, wAge, Mathf.Max(.001f, sim.ErgonObjField(i, ErgonObjRules.Cur) / 1000f), .2f, 0);
                        }

                        return true;
                    }
                    case ErgonObjRules.MiddleRock:
                    {
                        float shot = (int)Mathf.Round(P(3)) >= 0 ? RaidSimulation.ErgonMidShotAt(P(2)) : RaidSimulation.ErgonMidShotMs;

                        if (age * 1000f >= shot)
                        {
                            var l = sim.ErgonMidLanding(i);
                            A.DrawSimpleWarningCircle(at + new Vector2(l.x - x, l.y - y), 300, age - shot / 1000f, .7f, .2f, 0);
                        }

                        return true;
                    }
                    case ErgonObjRules.WarnRing:
                        A.DrawSimpleWarningRing(at, P(0), P(1), age, Mathf.Max(.001f, P(2) / 1000f), P(3) / 1000f, 0);
                        return true;
                    case ErgonObjRules.RockBoom:
                    case ErgonObjRules.Mole:
                    case ErgonObjRules.BigEnergy:
                        return true;
                    case ErgonObjRules.Quake:
                    {
                        int type = (int)P(0);

                        if (type == 0)
                        {
                            float a = P(5) * Mathf.Deg2Rad, ux = Mathf.Cos(a), uy = -Mathf.Sin(a);
                            RaidSimulation.ErgonQuakeLine(x, y, P(5), out float sx, out float sy, out float len);
                            double ms = (sim.TickIndex - sim.ErgonObjField(i, ErgonObjRules.Born)) * (1000.0 / 60.0);
                            float d = RaidSimulation.ErgonQuakeLineDistance(ms, P(6));
                            if (d > len || len <= 0) return true;
                            float width = P(1) - 5f;
                            var origin = at + new Vector2(sx - x, sy - y);
                            // Keep the remaining path visible until the last 50 px cell is judged.
                            float front = Mathf.Max(0, d - 25f);
                            float remaining = len + 25f - front;
                            var start = origin + new Vector2(ux, uy) * front;
                            float delay = Mathf.Max(.001f, P(6) * .001f);
                            ErgonBox(start, remaining * ux, remaining * uy, remaining, width, Mathf.Min(age, delay), delay, .1f);
                            if (d >= 0f)
                            {
                                var saved = GUI.matrix;
                                try
                                {
                                    RotateLocal(-P(5), start);
                                    Fill(new Rect(start.x, start.y - width * .5f, 50f, width), Alpha(HazardEdge, .6f));
                                    Fill(new Rect(start.x + 47f, start.y - width * .5f, 3f, width), HazardClock);
                                }
                                finally { GUI.matrix = saved; }
                            }
                            return true;
                        }

                        if (type == 6)
                        {
                            A.DrawSimpleWarningCircle(at, P(1) * 2, age, Mathf.Max(.001f, P(6) / 1000f), .2f, 0);
                            return true;
                        }

                        return false;
                    }
                    case ErgonObjRules.Clone:
                    {
                        int action = (int)P(0);

                        if (action == 1)
                        {
                            A.DrawSimpleWarningArc(at, 2000, 0, RaidSimulation.ErgonWorldAngle(P(1), dir), 60, age, 1.5f, .2f, 0, false);
                            return true;
                        }

                        if (action == 5)
                        {
                            var s = sim.ErgonSignalAt(i, age * 1000f);
                            float e = RaidSimulation.ErgonCircleToEllipse(-P(1), ErgonRules.Rate) * Mathf.Deg2Rad;
                            ErgonBox(at + new Vector2(s.x - x, s.y - y), dir * 1000 * Mathf.Cos(e), -1000 * Mathf.Sin(e), 1000, 50, age, 2.06f, .2f);
                            return true;
                        }

                        return action == 2;
                    }
                }

                return DrawErgonWarning3(sim, i, k, at, age, dir, x, y); // stage 3 kinds (ErgonPresenter.Objects3.cs)
            }

            static readonly string[] BoomClip = { "ergon_rock_explosion_small", "ergon_rock_explosion_middle", "ergon_rock_explosion_big" };

            // true when the kind is drawn here
            bool DrawErgonCover2(RaidSimulation sim, int i, int k, float ms, float x, float y, int dir)
            {
                if (IsErgonP2Kind(k))
                {
                    return DrawErgonCoverP2(sim, i, k, ms, x, y, dir); // 2026-12-12 phase-2 kinds 40-51 (ErgonPresenter.P2.cs)
                }

                switch (k)
                {
                    case ErgonObjRules.BigRock:
                    {
                        int state = sim.ErgonObjField(i, ErgonObjRules.Cnt);
                        float scale = sim.ErgonObjP(i, 2) > 0 ? sim.ErgonObjP(i, 2) : 1f, t = (ms - sim.ErgonObjField(i, ErgonObjRules.Aux)) / 1000f;
                        string clip = state == 0 ? "ergon_bigrock_basic" : state == 3 ? "ergon_bigrock_end" : "ergon_bigrock_loop";
                        A.DrawEffect(clip, state == 0 ? ms / 1000f : t, ErScreen(x, y), scale, dir, Color.white, state == 1 || state == 2);
                        return true;
                    }
                    case ErgonObjRules.MiddleRock:
                    {
                        float back = sim.ErgonObjP(i, 1), wait = sim.ErgonObjP(i, 2), height = sim.ErgonObjP(i, 4);
                        bool target = (int)Mathf.Round(sim.ErgonObjP(i, 3)) >= 0;
                        float shot = target ? RaidSimulation.ErgonMidShotAt(wait) : RaidSimulation.ErgonMidShotMs, u = RaidSimulation.ErgonMidRise(ms);
                        var p = A.ScreenAt(RaidSimulation.ErgonAt(x - dir * back * u, y), height * u);

                        if (ms < RaidSimulation.ErgonMidShotMs)
                        {
                            A.DrawEffect("ergon_middlerock_basic", ms / 1000f, p, 1f, dir, Color.white, false);
                        }
                        else if (ms < shot)
                        {
                            A.DrawEffect("ergon_middlerock_loop", (ms - RaidSimulation.ErgonMidShotMs) / 1000f, p, 1f, dir, Color.white, true);
                        }
                        else
                        {
                            // Shot f1..4: QUINT from the risen rock to the authoritative impact point.
                            var landing = sim.ErgonMidLanding(i);
                            float flight = Mathf.InverseLerp(700, RaidSimulation.ErgonMidBoomMs, ms - shot);
                            float progress = 1 - Mathf.Pow(1 - flight, 5);
                            p = Vector2.Lerp(p, ErScreen(landing.x, landing.y), progress);
                            A.DrawEffect("ergon_middlerock_shot", (ms - shot) / 1000f, p, 1f, dir, Color.white, false);
                        }

                        return true;
                    }
                    case ErgonObjRules.RockBoom:
                    {
                        int type = Mathf.Clamp((int)sim.ErgonObjP(i, 0), 0, 2);
                        float scale = sim.ErgonObjP(i, 1) > 0 ? sim.ErgonObjP(i, 1) : 1f;
                        A.DrawEffect(BoomClip[type], ms / 1000f, ErScreen(x, y), scale, 1, Color.white, false);
                        return true;
                    }
                    case ErgonObjRules.BigEnergy:
                        if (ms >= RaidSimulation.ErgonEnergyWarnMs)
                        {
                            float scale = sim.ErgonObjP(i, 0) > 0 ? sim.ErgonObjP(i, 0) : 1f;
                            A.DrawEffect("ergon_energy_explosion", (ms - RaidSimulation.ErgonEnergyWarnMs) / 1000f, ErScreen(x, y), scale, 1, Color.white, false);
                        }

                        return true;
                    case ErgonObjRules.Mole:
                    case ErgonObjRules.WarnRing:
                        return true;
                    case ErgonObjRules.Clone:
                    {
                        int action = (int)sim.ErgonObjP(i, 0);

                        if (action == 1)
                        {
                            A.DrawEffect("ergon_clone_onepiece", ms / 1000f, ErScreen(x, y), 1f, dir, Color.white, false);
                            return true;
                        }

                        if (action == 2)
                        {
                            A.DrawEffect("ergon_clone_onepiece_under", ms / 1000f, ErScreen(x, y), 1f, dir, Color.white, false);
                            return true;
                        }

                        if (action == 5)
                        {
                            var s = sim.ErgonSignalAt(i, ms);
                            A.DrawEffect("ergon_clone_stonesignal", ms / 1000f, ErScreen(s.x, s.y), 1f, dir, Color.white, false);
                            return true;
                        }

                        return false;
                    }
                }

                return DrawErgonCover3(sim, i, k, ms, x, y, dir); // stage 3 kinds (ErgonPresenter.Objects3.cs)
            }
        }
    }
}
