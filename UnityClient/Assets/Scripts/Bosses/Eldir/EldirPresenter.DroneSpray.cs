using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v188: presentation of Eldir phase 1's source normal attack 13 (attack_3_drone_laser_5.act; server RaidSimulation.EldirDroneSpray.cs).
    // Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/eldir-dronespray-20261114/stages.json):
    //   body    Normal_Casting_0 ([FRAME] 7 -> [SET FRAME] 0: frames 0-6 repeat) + ExCastingBlue start (800 ms) / loop
    //   drone   Appear_Air/Drone1Appear_Drone (until its frame 3) + Appear/Drone1Appear_Bottom (BOTTOM), at height 450 ->
    //           Drone_Direction_Down (type 0) / Drone_Direction_Up (type 1)
    //   warning [CREATE SIMPLE WARNING] BOX 1000 x 100 from (0, -20), [ROTATE ANGLE] -90 / 90, [TIME] 1420 + delay, [POST TIME] 900,
    //           Clositer_Red (type 1: [MAP EDGE CLIPPING Y POS] Map_End_U_Y - 50); CIRCLE 100, NO GAUGE, following the drone while it fires
    //   laser   Drone_Front = S_Laser/DronS_Front at (0, 0, -20), made again every 500 ms; Laser_Shot = Laser_Loop/DronLaserS_Back
    //           [SCALE] 2.1 x 1.5 ([CREATE FADE IN] 300); LaserSpark2_00 on the floor, made again every 150 ms
    // Not drawn: the ExCasting end effect (it is made when the action ends), the crack object 109130572, sounds.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            bool DrawEldirDroneSprayBody(Vector2 at)
            {
                AttackZone clock = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.EldirSpClock)
                    {
                        clock = zones[i];
                        break;
                    }
                }

                if (clock == null || clock.Age < 0)
                {
                    return false;
                }

                float age = clock.Age + A.PresentationExtrapolation();
                float face = clock.Facing < 0 ? -1f : 1f;

                if (age < .8f)
                {
                    A.AnimaClip("eldir_cast_ex_start_b", age, at, face, 1);
                }
                else
                {
                    A.AnimaClip("eldir_cast_ex_loop_b", age - .8f, at, face, 1);
                }

                bool drawn = A.AnimaClip("eldir_body_normal_casting_0", Mathf.Repeat(age, .84f), at, 1.05f * face, 1.05f);

                if (age < .8f)
                {
                    A.AnimaClip("eldir_cast_ex_start_n", age, at, face, 1);
                }
                else
                {
                    A.AnimaClip("eldir_cast_ex_loop_n", age - .8f, at, face, 1);
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = (int)(A.sim.TickIndex - clock.Age * 60f);

                    if (key != eldirSpCapKey)
                    {
                        eldirSpCapKey = key;
                        eldirSpCapSlot = -1;
                    }

                    if (slot != eldirSpCapSlot)
                    {
                        eldirSpCapSlot = slot;
                        Qa.Capture("eldir-sp-" + A.sim.TickIndex.ToString("000000") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }
            int eldirSpCapKey = -1, eldirSpCapSlot = -1;

            // seconds since the drone was made
            float EldirSprayLife(NabelObjective o)
            {
                float age = EbAge(o);
                return o.State == 0
                    ? age
                    : o.State == 1 ? age + EldirSprayRules.AppearTicks / 60f : age + (EldirSprayRules.AppearTicks + o.Required) / 60f;
            }

            void DrawEldirSprayGround(NabelObjective o)
            {
                var ground = A.ScreenPoint(o.Position);
                float age = EbAge(o);

                if (o.State == 0)
                {
                    A.AnimaClip("eldir_ld_appear_b", age, ground);
                }

                if (o.State < 2)
                { // the box from where the drone waits
                    float life = EldirSprayLife(o), time = (EldirSprayRules.WarnMs + o.Required * 1000f / 60f) / 1000f;

                    if (life <= time + EldirSprayRules.WarnPostMs / 1000f)
                    {
                        var px = RaidSimulation.EldirPx(o.Position);
                        float fromY = px.y + EldirSprayRules.WarnOffsetY,
                            length = EldirSprayRules.WarnLength,
                            dir = o.Counter == 0
                            ? 1f
                            : -1f;

                        if (o.Counter == 1)
                        {
                            length = Mathf.Min(length, fromY - (RaidSimulation.EldirRoomMinY - 50f));
                        }

                        // v192h length and direction in map px (straight down / up the map), drawn in map space and projected once
                        var a = A.ScreenPoint(RaidSimulation.EldirMap(px.x, fromY));
                        float len = Mathf.Abs(length);

                        if (len >= 1)
                        {
                            var saved = A.MapSpace(a);
                            RotateLocal(MapDeg(new Vector2(0, dir * length)), a);
                            A.DrawSimpleWarningBox(
                                a + new Vector2(len * .5f, 0),
                                len,
                                EbWarnPx(EldirSprayRules.WarnWidth),
                                life,
                                time,
                                EldirSprayRules.WarnPostMs / 1000f,
                                0);
                            GUI.matrix = saved;
                        }
                    }

                    return;
                }

                A.DrawSimpleWarningCircleAt(ground, EbWarnPx(EldirSprayRules.CircleSize), 0, Mathf.Clamp01(age / .1f), 1, 0); // NO GAUGE
                int n = (int)(age / .15f);

                for (int j = Mathf.Max(0, n - 6); j <= n; j++)
                {
                    A.AnimaClip("eldir_sp_spark", age - j * .15f, ground);
                }
            }

            void DrawEldirSprayCover(NabelObjective o)
            {
                var at = A.ScreenPoint(o.Position) - new Vector2(0, EldirSprayRules.DroneZ * EldirFitY);
                float age = EbAge(o);

                if (o.State == 0)
                {
                    A.AnimaClip("eldir_sp_appear", age, at);
                    return;
                }

                if (o.State == 2)
                {
                    var tint = A.animaClipTint;
                    A.animaClipTint = new Color(tint.r, tint.g, tint.b, tint.a * Mathf.Clamp01(age / .3f));
                    A.AnimaClip("eldir_sp_beam_back", age, at, 2.1f, 1.5f);
                    A.animaClipTint = tint;
                }

                A.AnimaClip(o.Counter == 0 ? "eldir_sp_down" : "eldir_sp_up", Mathf.Repeat(age, .2f), at);

                if (o.State == 2)
                {
                    A.AnimaClip("eldir_sp_front", Mathf.Repeat(age, .5f), at + new Vector2(0, 20 * EldirFitY));
                }
            }
        }
    }
}
