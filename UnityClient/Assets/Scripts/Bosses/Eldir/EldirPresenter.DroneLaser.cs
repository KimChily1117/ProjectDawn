using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v186: presentation of Eldir phase 1's source normal attack 8 (group D_L; server RaidSimulation.EldirDroneLaser.cs).
    // Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/eldir-dronelaser-20261114/stages.json):
    //   body   Normal_Casting_0 (D_L_0; D_L_4: frames 0-6 repeat until 3000 ms, then the rest) | Hook_Air_Start / Move / End |
    //          Air_Scanner_0 (D_L_1) -> Air_Scanner_1 (D_L_2, loop) -> Air_Scanner_2 (D_L_3), 120 px up
    //   drone  Drone1Appear_Drone + Drone1Appear_Bottom (BOTTOM) -> Drone_By_Angle (round) / Drone_By_Angle_R (corner), held on the
    //          frame of its number ([SET FRAME] o:Drone_Laser_Frame), at z 50 -> Drone_Destroy/Drone1Appear_* when it is removed
    //   warning  [CREATE SIMPLE WARNING] BOX 1500 x 50, 1500 ms (+ 1000 ms), Clositer_Red, from the drone along the laser's angle
    //   laser    DronS_02 + DronLaserS_Back ([SCALE PERCENT] 200) turned to the laser's angle, from the warning's end until the laser ends
    // Not drawn: Effect/Chaser.ani under the corner drones (its image pack is not in the install: Artifacts/.../missing.json), the laser's
    //   spark object (109130577 LaserSpark_02 at the laser's far end), the scanner SUB ANIs, the TARGET CASTING gauge, sounds.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            int eldirDlCapKey = -1, eldirDlCapSlot = -1;

            bool DrawEldirDroneLaserBody(Vector2 at)
            {
                AttackZone clock = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.EldirDlClock)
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
                int phase = clock.SourceAction;
                string clip;
                float t = age, lift = 0, h = EldirLaserRules.HookHeight;

                switch (phase)
                {
                    case 1:
                        clip = "eldir_body_normal_casting_0";
                        break;
                    case 2:
                        clip = "eldir_body_hook_air_start";
                        lift = h * Mathf.Clamp01((age - .69f) / .24f);
                        break;
                    case 3:
                        clip = "eldir_body_hook_air_move";
                        t = Mathf.Repeat(age, 1.44f);
                        lift = h;
                        break;
                    case 4:
                        clip = "eldir_body_air_scanner_0";
                        lift = h;
                        break;
                    case 5:
                        clip = "eldir_body_air_scanner_1";
                        t = Mathf.Repeat(age, .72f);
                        lift = h;
                        break;
                    case 6:
                        clip = "eldir_body_air_scanner_2";
                        lift = h;
                        break;
                    case 7:
                        clip = "eldir_body_hook_air_end";
                        lift = h * (1 - Mathf.Clamp01(age / .36f));
                        break;
                    case 8:
                        clip = "eldir_body_normal_casting_0";
                        t = age < 3f ? Mathf.Repeat(age, .84f) : .48f + (age - 3f);
                        break; // [FRAME] 7 -> [SET FRAME] 0 until 3000 ms
                    default:
                        return false;
                }

                bool cast = phase == 1 || phase == 8 && age < 3.72f;

                if (cast)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip("eldir_cast_start_b", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_loop_b", age - .8f, at, face, 1);
                    }
                }
                else if (phase == 2)
                {
                    A.AnimaClip("eldir_cast_end_b", age, at, face, 1);
                }
                else if (phase == 8)
                {
                    A.AnimaClip("eldir_cast_end_b", age - 3.72f, at, face, 1);
                }

                bool drawn = A.AnimaClip(clip, t, at - new Vector2(0, lift * EldirFitY), 1.05f * face, 1.05f);

                if (cast)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip("eldir_cast_start_n", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_loop_n", age - .8f, at, face, 1);
                    }
                }
                else if (phase == 2)
                {
                    A.AnimaClip("eldir_cast_end_n", age, at, face, 1);
                }
                else if (phase == 8)
                {
                    A.AnimaClip("eldir_cast_end_n", age - 3.72f, at, face, 1);
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = (int)(A.sim.TickIndex - clock.Age * 60f) * 16 + phase;

                    if (key != eldirDlCapKey)
                    {
                        eldirDlCapKey = key;
                        eldirDlCapSlot = -1;
                    }

                    if (slot != eldirDlCapSlot)
                    {
                        eldirDlCapSlot = slot;
                        Qa.Capture("eldir-dl-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // floor parts: the appear ring and the warning boxes (called with the other ground parts)
            void DrawEldirLaserGround()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 1)
                {
                    return;
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.EldirLaserDrone)
                    {
                        continue;
                    }

                    if (o.Variant == 2)
                    {
                        DrawEldirSprayGround(o);
                        continue;
                    } // v188 attack 13 (EldirPresenter.DroneSpray.cs)
                    var at = A.ScreenPoint(o.Position);
                    float age = EbAge(o);

                    if (o.State == 0)
                    {
                        A.AnimaClip("eldir_ld_appear_b", age, at);
                        continue;
                    }

                    if (o.State != 1)
                    {
                        continue;
                    }

                    bool corner = o.Variant == 1;

                    if (corner && o.Required == 0)
                    {
                        continue;
                    }

                    float t = corner ? (A.PresentationVisualTick - o.Required) / 60f : age;

                    if (t < 0 || t > 2.5f)
                    {
                        continue;
                    }

                    var axis = EldirLaserRules.Axis(corner, o.Progress);
                    var px = RaidSimulation.EldirPx(o.Position);
                    // v192h the box runs Length map px along the axis (map px), drawn in map space and projected once
                    float len = EldirLaserRules.Length * new Vector2(axis.x, axis.y).magnitude;

                    if (len < 1)
                    {
                        continue;
                    }

                    var saved = A.MapSpace(at);
                    RotateLocal(MapDeg(new Vector2(axis.x, axis.y)), at);
                    A.DrawSimpleWarningBox(at + new Vector2(len * .5f, 0), len, EbWarnPx(EldirLaserRules.Width), t, 1.5f, 1f, 0);
                    GUI.matrix = saved;
                }
            }

            // drones and beams (over the actors)
            void DrawEldirLaserCover()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 1)
                {
                    return;
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.EldirLaserDrone)
                    {
                        continue;
                    }

                    if (o.Variant == 2)
                    {
                        DrawEldirSprayCover(o);
                        continue;
                    } // v188
                    var ground = A.ScreenPoint(o.Position);
                    var at = ground - new Vector2(0, EldirLaserRules.DroneZ * EldirFitY);
                    float age = EbAge(o);
                    bool corner = o.Variant == 1;

                    if (o.State == 0)
                    {
                        A.AnimaClip("eldir_ld_appear", age, at);
                        continue;
                    }

                    A.AnimaClip(corner ? "eldir_ld_body_r" : "eldir_ld_body", o.Direction * .8f + .01f, at); // held on frame = its number
                    if (o.State != 1 || corner && o.Required == 0)
                    {
                        continue;
                    }

                    float t = (corner ? (A.PresentationVisualTick - o.Required) / 60f : age) - EldirLaserRules.WarnTicks / 60f;
                    float off = ((corner
                        ? EldirLaserRules.CornerOffTicks
                        : EldirLaserRules.RoundOffTicks) - EldirLaserRules.WarnTicks) / 60f;

                    if (t < 0 || t > off)
                    {
                        continue;
                    }

                    var axis = EldirLaserRules.Axis(corner, o.Progress);
                    var px = RaidSimulation.EldirPx(o.Position);
                    var d = new Vector2(axis.x, axis.y);

                    if (d.sqrMagnitude < .0001f)
                    {
                        continue; // v192h the beam's direction in map px
                    }

                    var saved = A.MapSpace(at);
                    RotateLocal(MapDeg(d), at);
                    A.AnimaClip("eldir_ld_beam_back", t, at, 2f, 2f);
                    A.AnimaClip("eldir_ld_beam", t, at);
                    GUI.matrix = saved;
                }
            }

            bool EldirLaserZone(AttackZone z)
            {
                var t = z.Tag;
                return t != null
                    && (t == RaidSimulation.EldirDlClock || t == RaidSimulation.EldirDroneLaserHit || t == RaidSimulation.EldirSpClock);
            }
        }
    }
}
