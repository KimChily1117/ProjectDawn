using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v90 "재해" (Fire_Main_2) presentation. Every picture is the object's own original stack (action [MOTION] BASE ANI + SUB ANI
    //  or .ani.als, composed by Tools/AlsCompose.py) and every floor cue is the object's own CREATE SIMPLE WARNING:
    //   FireRange / FireRange2   start.act -> FireAreaLoop -> End.act, SET ROTATE BY RADIAN o:angle, mirrored by its direction
    //   FireBlackHole (fire orb)  Start -> Loop AttributeFire, YELLOW CIRCLE 150 (NO GAUGE), floating height 100;
    //                             destroy: End/AttributeFire_04, End.act: + Effect/FinishExFire_Back00
    //   FireMainTarget (blue orb) MarbleIceStart -> MarbleIceLoop, GREEN CIRCLE 100 with a 3000 ms gauge, floating height 50
    //   FireMainUserGetObject     MarbleIceBigLoopBack / Front on the carrier, End on release
    //   FireBlackSpearEx / Des    red CIRCLE 250 (TIME 2720) + NO GAUGE circle 250 x follow/warning while it follows,
    //                             SpearFire start / wait / move from (Nabel x, y - 300), Exp PillarExFire
    //  Rules stay server-side (RaidSimulation.NabelFireMain2.cs). Not shown: the orb [hp gage], SHAKING.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            internal const int M2R = RaidSimulation.NabelM2Rec;
            bool M2Any => A.sim != null && A.sim.IsNabel && A.sim.NabelM2Obj != null && A.sim.NabelM2Active;

            float M2StateAge(int b) => (A.sim.TickIndex - (int)A.sim.NabelM2Obj[b + 5]) / 60f;

            float M2Life(int b) => (A.sim.TickIndex - (int)A.sim.NabelM2Obj[b + 6]) / 60f;

            Vector2 M2Screen(float px, float py) => A.ScreenPoint(NabelArena.ToWorld(px, py));

            // Below the actors: floor warnings and the back half of a carried orb.
            void DrawNabelFireMain2Floor()
            {
                if (!M2Any)
                {
                    return;
                }

                A.LoadNabelFire();
                var o = A.sim.NabelM2Obj;

                for (int b = 0; b + M2R <= o.Count; b += M2R)
                {
                    int type = (int)o[b], state = (int)o[b + 4];
                    var at = M2Screen(o[b + 2], o[b + 3]);

                    if (type == 2 && state <= 1)
                    {
                        A.DrawSimpleWarningCircleAt(at, 150, 0, 1, 1, 4);                 // YELLOW, NO GAUGE, follows the orb
                    }
                    else if (type == 3 && state == 1)
                    {
                        A.DrawSimpleWarningCircle(at, 100, M2StateAge(b), 3f, .2f, 3); // GREEN, 3000 ms gauge
                    }
                    else if (type == 4 && state != 2)
                    {
                        float life = M2Life(b);
                        A.DrawSimpleWarningCircle(at, 250, life, 2.72f, .2f, 0);

                        if (life < 1.92f)
                        {
                            A.DrawSimpleWarningCircleAt(
                                at,
                                250f * 1920f / 2720f,
                                0,
                                1,
                                1,
                                0);          // second circle: NO GAUGE, SIZE 250 x rate, TIME follow_time
                        }
                    }
                }

                for (int i = 0; i < A.sim.Players.Count && i < A.sim.NabelM2Carry.Length; i++)
                {
                    if (A.sim.NabelM2Carrying(i))
                    {
                        A.NfDraw(
                            "nf_carry_back",
                            (A.sim.TickIndex - A.sim.NabelM2Carry[i]) / 60f,
                            A.ScreenPoint(A.sim.Players[i].Position),
                            1,
                            1,
                            true);
                    }
                }
            }

            // Above the actors: walls ([layer] [cover]), orbs, spears, the front half of a carried orb.
            void DrawNabelFireMain2Over()
            {
                if (A.sim == null || !A.sim.IsNabel || NabelBanViewing)
                {
                    return;
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.Kind == "NabelM2CarryEnd")
                    {
                        A.LoadNabelFire();
                        A.NfDraw("nf_carry_end", e.Age, A.ScreenPoint(e.Position), 1, 1, false);
                    }
                }

                if (!M2Any)
                {
                    return;
                }

                A.LoadNabelFire();
                var o = A.sim.NabelM2Obj;

                for (int b = 0; b + M2R <= o.Count; b += M2R)
                {
                    int type = (int)o[b], state = (int)o[b + 4];
                    var at = M2Screen(o[b + 2], o[b + 3]);
                    float age = M2StateAge(b);

                    if (type == 1)
                    {
                        var saved = GUI.matrix;

                        if (o[b + 8] < 0)
                        {
                            GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), at);
                        }

                        RotateLocal(-o[b + 7], at);

                        if (state == 0)
                        {
                            A.NfDraw("nf_wall_start", age, at, 1, 1, false);
                        }
                        else if (state == 4)
                        {
                            A.NfDraw("nf_wall_end", age, at, 1, 1, false);
                        }
                        else
                        {
                            A.NfDraw("nf_wall_loop", M2Life(b), at, 1, 1, true);
                        }

                        GUI.matrix = saved;
                    }
                    else if (type == 2)
                    {
                        var up = at - new Vector2(0, 100 * A.MapFitY); // [floating height] 100 (map px)
                        if (state == 0)
                        {
                            A.NfDraw("nf_forb_start", age, up, 1, 1, false);
                        }
                        else if (state == 1)
                        {
                            A.NfDraw("nf_forb_loop", age, up, 1, 1, true);
                        }
                        else
                        {
                            A.NfDraw("nf_forb_gone", age, up, 1, 1, false);

                            if (state == 3)
                            {
                                A.NfDraw("nf_forb_exp", age, at, 1, 1, false);
                            }
                        }
                    }
                    else if (type == 3)
                    {
                        var up = at - new Vector2(0, 50 * A.MapFitY);  // [floating height] 50 (map px)
                        if (state == 0)
                        {
                            A.NfDraw("nf_borb_start", age, up, 1, 1, false);
                        }
                        else if (state == 1)
                        {
                            A.NfDraw("nf_borb_loop", age, up, 1, 1, true);
                        }
                        else
                        {
                            A.NfDraw("nf_borb_end", age, up, 1, 1, false);
                        }
                    }
                    else if (type == 4)
                    {
                        float life = M2Life(b);
                        var from = M2Screen(o[b + 9], o[b + 10]);

                        if (state == 2)
                        {
                            A.NfDraw("nf_spear_exp", age, at, 1, 1, false);
                            continue;
                        }

                        Vector2 pos = from;

                        if (state == 3)
                        {
                            float total = Mathf.Max(1, (int)o[b + 8] - (int)o[b + 5]) / 60f;
                            pos = Vector2.Lerp(from, at, Mathf.Clamp01(age / total));
                        }

                        float deg = MapDeg(new Vector2(
                            o[b + 2] - o[b + 9],
                            o[b + 3] - o[b + 10])); // SET CUSTOM ROTATE toward the warning (v192h map px, start -> warning)
                        var saved = GUI.matrix;
                        RotateLocal(deg, pos);

                        if (state == 3)
                        {
                            A.NfDraw("nf_spear_move", age, pos, 1, 1, true);
                        }
                        else if (life < .72f)
                        {
                            A.NfDraw("nf_spear_start", life, pos, 1, 1, false);
                        }
                        else
                        {
                            A.NfDraw("nf_spear_wait", life - .72f, pos, 1, 1, true);
                        }

                        GUI.matrix = saved;

                        if (life >= 1.22f && state != 3)
                        {
                            A.NfDraw("nf_spear_cast", life - 1.22f, pos, 1, 1, false); // wait.act: follow_time - 700 ms
                        }
                    }
                }

                for (int i = 0; i < A.sim.Players.Count && i < A.sim.NabelM2Carry.Length; i++)
                {
                    if (A.sim.NabelM2Carrying(i))
                    {
                        A.NfDraw(
                            "nf_carry_front",
                            (A.sim.TickIndex - A.sim.NabelM2Carry[i]) / 60f,
                            A.ScreenPoint(A.sim.Players[i].Position),
                            1,
                            1,
                            true);
                    }
                }
            }

            // Fire_Main_2 body: fire_main_2_0 / _1 / _2 [MOTION] stacks (Fire0NabelBody_13 + SUB ANI) once the boss has teleported up.
            bool DrawNabelFireMain2Body(Vector2 at)
            {
                if (A.sim == null || !A.sim.NabelM2Active || A.sim.NabelM2[1] > 2)
                {
                    return false;
                }

                float ph = (A.sim.TickIndex - A.sim.NabelM2[2]) / 60f;
                string id = null;
                float t = 0;
                bool loop = false;

                if (A.sim.NabelM2[1] == 0)
                {
                    if (ph < 1.2f)
                    {
                        return false;
                    }

                    id = "nf_m2_body_in";
                    t = ph - 1.2f;
                }
                else if (A.sim.NabelM2[1] == 1)
                {
                    id = "nf_m2_body";
                    t = ph;
                    loop = true;
                }
                else
                {
                    id = "nf_m2_body_out";
                    t = ph;
                }

                if (!A.fx.ContainsKey(id))
                {
                    return false;
                }

                at.y -= A.sim.NabelBossZ;
                A.NfDraw(id, t, at, 1, A.sim.NabelBossFacing, loop);
                return true;
            }
            // phase 5i: 14 lines moved to RaidDemoApp.NabelBots.cs
        }
    }
}
