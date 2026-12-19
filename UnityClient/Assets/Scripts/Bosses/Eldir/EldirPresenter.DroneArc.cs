using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v192: presentation of Eldir phase 1's source normal attacks 19 / 20 (group D_A; server RaidSimulation.EldirDroneArc.cs).
    // Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/eldir-dronearc-20261114/stages.json; the hook air bodies, the
    //  casting effects, the drone appear, the arc strike and the hammer ring come from the earlier imports):
    //   body   19: Normal_Casting_0 (frames 0-6 looped, 840 ms) with NormalCasting effects, then the rest of the ANI and NormalCasting end;
    //          20: Normal_Casting_0 + ExCasting | Hook_Air_Start / Move / End | Extra_Casting + TwoHandCasting | Scan_Survival_Loop |
    //              Extra_Casting_End; Lesser_Groggy: Groggy.ani (frames 0-6 looped until 3900 ms, then frames 8-9)
    //   large drone  Drone2Appear_Drone + _Bottom (BOTTOM) -> Stay -> Move, height 250
    //   sphere   Ark_Start/StartSphere_00 (720 ms) -> Ark_Loop/LoopSphere_00, [SCALE PERCENT] 30, at its z (25); Clositer_Red CIRCLE 100
    //            NO GAUGE following it; ArcLightningLine_00 chain to its large drone ([LENGTH RATE] 400, [CALCULATE TYPE] 1 = both axes x distance / 400)
    //   drone (20)   Appear_Air/Drone1Appear_Drone + Appear/Drone1Appear_Bottom -> Drone_Arc + Ark_Loop/LoopSphere_00 (30 %) and a red
    //            CIRCLE 100 NO GAUGE following it -> Drone_Destroy/Drone1Appear_Drone + _Bottom; height 50
    //   warnings D_A_2: VIOLET CIRCLE 600 for frames 0-6 (1110 ms) + 200 ms, [GAUGE ALPHA] 200 [BG ALPHA] 60
    // Not drawn: the casting gauges, the Lesser_Groggy screen gauge and its flash / shake, sounds.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
          //  projected vertical difference (map y - z) = MapLen (RaidDemoApp.MapSpace.cs); [DISTANCE OFFSET] absent = 0, [PARENT/TARGET OFFSET] 0 0 0.
            int eldirDaCapKey = -1, eldirDaCapSlot = -1;

            bool DrawEldirDroneArcBody(Vector2 at)
            {
                AttackZone clock = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.EldirDaClock)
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
                float t = age, lift = 0, h = EldirArcRules.HookHeight;
                string cast = null;
                float castAge = age;
                bool castEnd = false;

                switch (phase)
                {
                    case 10:
                        clip = "eldir_body_normal_casting_0";
                        t = Mathf.Repeat(age, .85f);
                        cast = "eldir_cast_";
                        break; // frames 0-6, [SET FRAME] 0 on frame 7 (51 ticks)
                    case 11:
                        clip = "eldir_body_normal_casting_0";
                        t = clock.RotationDegrees / 1000f + age;
                        cast = "eldir_cast_";
                        castAge = age + 1f;
                        castEnd = t >= 1.2f;
                        break;
                    case 1:
                        clip = "eldir_body_normal_casting_0";
                        cast = "eldir_cast_ex_";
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
                        clip = "eldir_body_hook_air_end";
                        lift = h * (1 - Mathf.Clamp01(age / .36f));
                        break;
                    case 5:
                        clip = "eldir_body_extra_casting";
                        cast = "eldir_cast_th_";
                        castAge = age * (.8f / 1.15f);
                        break; // TwoHandCasting loop from 1150 ms
                    case 6:
                        clip = "eldir_body_scan_survival_loop";
                        t = Mathf.Repeat(age, 1.2f);
                        break;
                    case 7:
                        clip = "eldir_body_extra_casting_end";
                        break;
                    case 20:
                        clip = "eldir_body_groggy";
                        t = age < 3.9f ? Mathf.Repeat(age, 1.2f) : 1.36f + (age - 3.9f);
                        break;
                    default:
                        return false;
                }

                if (cast != null && !castEnd)
                {
                    if (castAge < .8f)
                    {
                        A.AnimaClip(cast + "start_b", castAge, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip(cast + "loop_b", castAge - .8f, at, face, 1);
                    }
                }

                if (castEnd)
                {
                    A.AnimaClip("eldir_cast_end_b", t - 1.2f, at, face, 1);
                }

                bool drawn = A.AnimaClip(clip, t, at - new Vector2(0, lift * EldirFitY), 1.05f * face, 1.05f);

                if (cast != null && !castEnd)
                {
                    if (castAge < .8f)
                    {
                        A.AnimaClip(cast + "start_n", castAge, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip(cast + "loop_n", castAge - .8f, at, face, 1);
                    }
                }

                if (castEnd)
                {
                    A.AnimaClip("eldir_cast_end_n", t - 1.2f, at, face, 1);
                }

                // --capture-anima-states: a screenshot every 500 ms of each phase (QA only)
                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = (int)(A.sim.TickIndex - clock.Age * 60f) * 32 + phase;

                    if (key != eldirDaCapKey)
                    {
                        eldirDaCapKey = key;
                        eldirDaCapSlot = -1;
                    }

                    if (slot != eldirDaCapSlot)
                    {
                        eldirDaCapSlot = slot;
                        Qa.Capture("eldir-darc-" + A.sim.TickIndex.ToString("000000") + "-p" + phase + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // floor: BOTTOM parts and warnings
            void DrawEldirArcGround()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 1)
                {
                    return;
                }

                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    var z = zones[i];

                    if (z.Tag != RaidSimulation.EldirDaClock || z.SourceAction != 5)
                    {
                        continue;
                    }

                    float age = z.Age + A.PresentationExtrapolation();
                    A.DrawSimpleWarningCircleAlpha(
                        A.ScreenPoint(A.sim.Boss.Position),
                        EbWarnPx(EldirArcRules.SlamWarnSize),
                        age,
                        1.11f,
                        .2f,
                        1,
                        2f,
                        .6f);
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    float age = EbAge(o);
                    var at = A.ScreenPoint(o.Position);

                    if (o.Kind == NabelObjectiveKind.EldirLargeDrone)
                    {
                        if (o.State == 0)
                        {
                            A.AnimaClip("eldir_lg_appear_b", age, at, o.Direction < 0 ? -1 : 1, 1);
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.EldirArcSphere)
                    {
                        A.DrawSimpleWarningCircleAt(at, EbWarnPx(100), 0, 1, 1, 0); // NO GAUGE, following
                    }
                    else if (o.Kind == NabelObjectiveKind.EldirArcDrone)
                    {
                        if (o.State == 0)
                        {
                            A.AnimaClip("eldir_ld_appear_b", age, at);
                        }
                        else if (o.State == 1)
                        {
                            A.DrawSimpleWarningCircleAt(at, EbWarnPx(100), 0, 1, 1, 0);
                        }
                        else
                        {
                            A.AnimaClip("eldir_da_out_b", age, at);
                        }
                    }
                }
            }

            // bodies in the air (over the actors)
            void DrawEldirArcCover()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 1)
                {
                    return;
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    float age = EbAge(o);
                    float face = o.Direction < 0 ? -1f : 1f;

                    if (o.Kind == NabelObjectiveKind.EldirLargeDrone)
                    {
                        var at = A.ScreenPoint(o.Position) - new Vector2(0, EldirArcRules.LargeZ * EldirFitY);

                        if (o.State == 0)
                        {
                            A.AnimaClip("eldir_lg_appear", age, at, face, 1);
                        }
                        else if (o.State == 1)
                        {
                            A.AnimaClip("eldir_lg_stay", Mathf.Repeat(age, .6f), at, face, 1);
                        }
                        else
                        {
                            A.AnimaClip("eldir_lg_move", Mathf.Repeat(age, .6f), at, face, 1);
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.EldirArcSphere)
                    {
                        var at = A.ScreenPoint(o.Position) - new Vector2(0, o.StartHeight * EldirFitY);
                        float life = (A.PresentationVisualTick - o.SpawnTick) / 60f;

                        // ADD CHAIN LINE ANI to its large drone
                        for (int k = 0; k < list.Count; k++)
                        {
                            var d = list[k];

                            if (!d.Active || d.Id != o.OwnerId || d.Kind != NabelObjectiveKind.EldirLargeDrone)
                            {
                                continue;
                            }

                            float deg, len = MapLen(o.Position, o.StartHeight, d.Position, EldirArcRules.LargeZ, out deg);

                            if (len > 1)
                            {
                                var ms = A.MapSpace(at);
                                A.EldirClipTurned("eldir_da_line", Mathf.Repeat(life, 1.5f), at, deg, len / 400f, len / 400f);
                                GUI.matrix = ms;
                            }

                            break;
                        }

                        if (life < .72f)
                        {
                            A.AnimaClip("eldir_da_sphere_start", life, at, .3f, .3f);
                        }
                        else
                        {
                            A.AnimaClip("eldir_da_sphere", life - .72f, at, .3f, .3f);
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.EldirArcDrone)
                    {
                        var at = A.ScreenPoint(o.Position) - new Vector2(0, EldirArcRules.DroneZ * EldirFitY);

                        if (o.State == 0)
                        {
                            A.AnimaClip("eldir_ld_appear", age, at, face, 1);
                        }
                        else if (o.State == 1)
                        {
                            A.AnimaClip("eldir_da_drone", Mathf.Repeat(age, .5f), at, face, 1);
                            A.AnimaClip("eldir_da_drone_sphere", age, at, .3f, .3f);
                        }
                        else
                        {
                            A.AnimaClip("eldir_da_out", age, at, face, 1);
                        }
                    }
                }
            }

            bool EldirDaGroggyClock()
            {
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.EldirDaClock)
                    {
                        return zones[i].SourceAction == 20;
                    }
                }

                return false;
            }

            bool EldirArcZone(AttackZone z)
            {
                var t = z.Tag;
                return t != null
                    && (t == RaidSimulation.EldirDaClock || t == RaidSimulation.EldirDaSlam || t == RaidSimulation.EldirArcSphereHit || t == RaidSimulation.EldirArcDroneHit);
            }
        }
    }
}
