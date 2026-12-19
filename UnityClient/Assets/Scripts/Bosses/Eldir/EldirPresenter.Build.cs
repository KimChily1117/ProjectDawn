using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v135 (user: "구조물 진행"): Eldir phase-1 structures drawn only with original parts (Tools/ImportEldirBuild.py), following the
    //  server's EldirObjects (RaidSimulation.EldirBuild.cs). Layers as the source's [DRAW LAYER]: BOTTOM parts and SIMPLE WARNINGs on the
    //  ground pass, NORMAL bodies sorted with the actors by floor y, COVER parts (radial pulse, the arc's chain line) over the actors.
    //   drone (z 300): Drone_Appear_B (Drone1Appear_Drone + _Bottom), Drone_Build.ani, scan DronScan_08 + _00 (2600 ms), Drone_Out_B.
    //   build_up: Start_Build_Up / Building / Cancel / Destroy stacks + CREATE SIMPLE WARNING CIRCLE 230 GREEN [NO GAUGE] (Building).
    //   tower: Energy_Tower_Start (+ TowerAppear_Front / _Back / _Bottom), Energy_Tower (Tower_Set), Arc / Radial / Hammer _0 _1 _2, End.
    //     Arc: Ark_Loop/LoopSphere_00 at the tower; arc_strike CIRCLE Arc_Exp_Radius*2 = 110 Clositer_Red (800 + 200 ms) following its
    //       player, then Exp_Arc (ArchArrowCrack_04 + _00 at o:Arc_Exp_Scale 0.5, BOTTOM) and ADD CHAIN LINE ANI ArcLightningLine_00
    //       from the arc_attack (the tower, z 200) to the strike (800 ms, LENGTH RATE 400, APPLY ANI ANGLE).
    //     Radial: radial_pulse at z 185 over the tower, o:Scale 2, ROTATE BY DEGREE o:Rotate: CirclePulseStart _02 (COVER) / _00 (COVER, -1)
    //       for Loop_Time 2000 ms (Enable_Loop 0: no loop), then CirclePulseBoom _03 (COVER) / _00 (NORMAL, -1).
    //     Hammer: Hammer_Tower.ani (2900 ms) frame 0 Bottom_RingAttack_Shadow (BOTTOM) + CIRCLE 430 Gravity_Hammer Clositer_Red (1500 + 200,
    //       GAUGE / BG ALPHA 50), frame 5 Hammer_Loop TowerLoop_04 (NORMAL) / _00 (BOTTOM) and hammer_attack TowerRing_00 ([bottom] layer,
    //       OBJECT SCALE o:Start_Scale 0.2 -> 100 % over 1800 ms).
    // Not drawn yet: the Pulse_Stack [ADD PATTERN UI] [DUNGEON GAUGE] (its image is engine-side and not identified yet), the build_up's
    //  TARGET CASTING gauge, sounds.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            bool eldirBuildLoaded;

            void LoadEldirBuildArt()
            {
                if (eldirBuildLoaded)
                {
                    return;
                }

                eldirBuildLoaded = true;
                var m = Resources.Load<TextAsset>("EldirBuild/manifest");

                if (m != null)
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(m.text).effects)
                    {
                        A.fx[e.id] = e; // sheets load on first draw (DrawEffect)
                    }
                }
            }

            bool EldirBuildShown => A.sim != null
                && A.sim.IsNabel
                && A.sim.EldirObjects != null
                && A.sim.EldirObjects.Count > 0
                && A.ViewedRoom == RaidSimulation.BossRoom;

            float EbAge(NabelObjective o) => (A.PresentationVisualTick - o.StateStartTick) / 60f;

            bool Eb(string id, float t, Vector2 at, bool loop, float k = 1f)
            {
                string key = "eb_" + id;
                return A.DrawEffect(key, t, at, A.EsK(key) * k, 1, Color.white, loop);
            }

            // a source animation drawn turned by deg (screen degrees, y down) and stretched along its x by sx, around 'at'
            void EbTurned(string id, float t, Vector2 at, float deg, float sx, float k, bool loop)
            {
                var saved = GUI.matrix;
                GUI.matrix = saved * Matrix4x4.TRS(
                    at,
                    Quaternion.Euler(0, 0, deg),
                    Vector3.one) * Matrix4x4.Scale(new Vector3(sx, 1, 1)) * Matrix4x4.TRS(
                    -(Vector3)at,
                    Quaternion.identity,
                    Vector3.one);
                Eb(id, t, at, loop, k);
                GUI.matrix = saved;
            }

            static float EbWarnPx(float sourcePx) => sourcePx; // camera space = map px (RaidDemoApp.SimpleWarning.cs)

            // ---- ground pass (after the room floor, before the actors) ----
            void DrawEldirBuildGround()
            {
                if (!EldirBuildShown)
                {
                    return;
                }

                LoadEldirBuildArt();
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(o.Position);
                    float age = EbAge(o);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.EldirPulseBomb:
                            DrawEldirPulseGround(o, at, age);
                            break; // v184 EldirPresenter.BuildAttack.cs
                        case NabelObjectiveKind.EldirDrone:
                            if (o.State == 0)
                            {
                                Eb("drone_appear_b", age, at, false);
                            }
                            else if (o.State == 4)
                            {
                                Eb("drone_scan_b", age, at, false);
                            }
                            else if (o.State == 7)
                            {
                                Eb("drone_out_b", age, at, false);
                            }

                            break;
                        case NabelObjectiveKind.EldirBuildUp:
                            if (o.State == 0)
                            {
                                Eb("bu_start_b", age, at, false);
                            }
                            else if (o.State == 1)
                            {
                                Eb("bu_loop_b", age, at, true);
                                // Building: CIRCLE 230 GREEN [NO GAUGE], [TIME] o:Build_Up_Time [POST TIME] 500 -- the ring and its fill, no growing copy
                                A.DrawSimpleWarningCircleAt(
                                    at,
                                    EbWarnPx(EldirBuildRules.BuildUpWarnSize),
                                    0,
                                    Mathf.Clamp01(age / SwAppear),
                                    1,
                                    3);
                            }
                            else if (o.State == 2)
                            {
                                Eb("bu_cancel_b", age, at, false);
                            }
                            else if (o.State == 3)
                            {
                                Eb("bu_destroy_b", age, at, false);
                            }

                            break;
                        case NabelObjectiveKind.EldirTower:
                            if (o.State == 0)
                            {
                                Eb("t_start_b", age, at, false);
                            }
                            else if (o.State == 2 && o.Variant == 2)
                            {
                                Eb("t_ham_change_b", age, at, false);
                            }
                            else if (o.State == 3 && o.Variant == 2)
                            {
                                float since = A.PresentationVisualTick - o.StateStartTick,
                                    cycleTicks = Mathf.Repeat(
                                    since,
                                    EldirBuildRules.HammerLoopTicks);
                                int cycle = Mathf.FloorToInt(since / EldirBuildRules.HammerLoopTicks);
                                float c = cycleTicks / 60f, hit = EldirBuildRules.HammerHitTicks / 60f;

                                // the cycle's frame 0 only runs while ammo is left: cycles after the last hit show nothing new
                                if (cycle < EldirBuildRules.HammerAmmo)
                                {
                                    Eb("t_ham_shadow", c, at, false);
                                    A.DrawSimpleWarningCircleAlpha(
                                        at,
                                        EbWarnPx(EldirBuildRules.HammerWarnSize),
                                        c,
                                        EldirBuildRules.HammerWarnTicks / 60f,
                                        .2f,
                                        0,
                                        .5f,
                                        .5f);

                                    if (c >= hit)
                                    {
                                        Eb("t_ham_b", c - hit, at, false);
                                    }
                                }
                            }
                            else if (o.State == 6)
                            {
                                Eb("t_end_b", age, at, false);
                            }

                            break;
                        case NabelObjectiveKind.EldirArcStrike:
                            if (o.State == 0)
                            {
                                A.DrawSimpleWarningCircle(
                                    at,
                                    EbWarnPx(EldirBuildRules.ArcStrikeRadius * 2),
                                    age,
                                    EldirBuildRules.ArcWarnTicks / 60f,
                                    .2f,
                                    0);
                            }
                            else
                            {
                                Eb("arc_crack_b", age, at, false, .5f);
                            }

                            break;
                        case NabelObjectiveKind.EldirHammerRing:
                            {
                                // OBJECT SCALE o:Start_Scale (0.2) -> 100 % over 1800 ms
                                float k = Mathf.Lerp(.2f, 1f, Mathf.Clamp01(age / 1.8f));
                                Eb("ham_ring", age, at, false, k);
                                break;
                            }
                    }
                }
            }

            // ---- bodies, sorted with the actors (floor y, far to near) ----
            readonly List<NabelObjective> ebOrder = new List<NabelObjective>();
            int ebNext;
            static readonly System.Comparison<NabelObjective> EbFarFirst = (a, b) => b.Position.y.CompareTo(a.Position.y);

            void BeginEldirBuildActors()
            {
                ebOrder.Clear();
                ebNext = 0;

                if (!EldirBuildShown)
                {
                    return;
                }

                LoadEldirBuildArt();
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active
                        && (o.Kind == NabelObjectiveKind.EldirDrone || o.Kind == NabelObjectiveKind.EldirBuildUp || o.Kind == NabelObjectiveKind.EldirTower || o.Kind == NabelObjectiveKind.EldirArcStrike || o.Kind == NabelObjectiveKind.EldirRadialPulse || o.Kind == NabelObjectiveKind.EldirPulseBomb || o.Kind == NabelObjectiveKind.EldirHep))
                    {
                        ebOrder.Add(o);
                    }
                }

                ebOrder.Sort(EbFarFirst);
            }

            // draws every body standing at floor y >= y that is not drawn yet (pass float.MinValue for the rest)
            void DrawEldirBuildActorsTo(float y)
            {
                while (ebNext < ebOrder.Count && ebOrder[ebNext].Position.y >= y)
                {
                    var o = ebOrder[ebNext++];
                    using (ProjectDawn.View.ActorPass.Actor(ProjectDawn.View.ActorKind.Structure, ebNext - 1))
                    {
                        ProjectDawn.View.ActorPass.Foot(A.ScreenPoint(o.Position));
                        DrawEldirBuildBody(o);
                    }
                }
            } // Phase 4.7: one ActorView per structure
            void DrawEldirBuildBody(NabelObjective o)
            {
                var at = A.ScreenPoint(o.Position);
                float age = EbAge(o);

                switch (o.Kind)
                {
                    case NabelObjectiveKind.EldirPulseBomb:
                    case NabelObjectiveKind.EldirHep:
                        DrawEldirPulseBody(o);
                        break; // v184
                    case NabelObjectiveKind.EldirDrone:
                        {
                            var air = at - new Vector2(0, EldirBuildRules.DroneZ);
                            float life = (A.PresentationVisualTick - o.SpawnTick) / 60f;

                            if (o.State == 0)
                            {
                                if (!Eb("drone_appear", age, air, false))
                                {
                                    Eb("drone", life, air, true);
                                }
                            }
                            else if (o.State == 7)
                            {
                                Eb("drone_out", age, air, false);
                            }
                            else
                            {
                                Eb("drone", life, air, true);

                                if (o.State == 4)
                                {
                                    Eb("drone_scan", age, air, false);
                                }
                            }

                            break;
                        }
                    case NabelObjectiveKind.EldirBuildUp:
                        if (o.State == 0)
                        {
                            Eb("bu_start_back", age, at, false);
                            Eb("bu_start", age, at, false);
                        }
                        else if (o.State == 1)
                        {
                            Eb("bu_loop_back", age, at, false);
                            Eb("bu_loop", age, at, true);
                        }
                        else if (o.State == 2)
                        {
                            Eb("bu_cancel_back", age, at, false);
                            Eb("bu_cancel", age, at, false);
                        }
                        else
                        {
                            Eb("bu_destroy", age, at, false);
                        }

                        break;
                    case NabelObjectiveKind.EldirTower:
                        switch (o.State)
                        {
                            case 0:
                                Eb("t_start_back", age, at, false);
                                Eb("t_start", age, at, false);
                                Eb("t_start_front", age, at, false);
                                break;
                            case 1:
                                Eb("t_idle", age, at, true);
                                break;
                            case 2:
                                if (o.Variant == 0)
                                {
                                    Eb("t_arc_ready", age, at, false);
                                }
                                else if (o.Variant == 1)
                                {
                                    Eb("t_rad_ready", age, at, false);
                                }
                                else
                                {
                                    Eb("t_ham_change", age, at, false);
                                    Eb("t_ham_change_n", age, at, false);
                                }
                                break;
                            case 3:
                                if (o.Variant == 0)
                                {
                                    Eb("t_arc", age, at, true);
                                    Eb("t_sphere", age, at, true);
                                }
                                else if (o.Variant == 1)
                                {
                                    Eb("t_rad", age, at, true);
                                }
                                else
                                {
                                    float cycleTicks = Mathf.Repeat(
                                        A.PresentationVisualTick - o.StateStartTick,
                                        EldirBuildRules.HammerLoopTicks),
                                        c = cycleTicks / 60f,
                                        hit = EldirBuildRules.HammerHitTicks / 60f;
                                    Eb("t_ham", c, at, false); // Hammer_Tower.ani: 2900 ms loop
                                    if (c >= hit)
                                    {
                                        Eb("t_ham_n", c - hit, at, false);
                                    }
                                }
                                break;
                            case 4:
                                if (o.Variant == 0)
                                {
                                    Eb("t_arc_end", age, at, false);
                                }
                                else if (o.Variant == 1)
                                {
                                    Eb("t_rad_end", age, at, false);
                                }
                                else
                                {
                                    Eb("t_ham_revert", age, at, false);
                                    Eb("t_ham_revert_n", age, at, false);
                                }
                                break;
                            default:
                                Eb("t_end_back", age, at, false);
                                Eb("t_end", age, at, false);
                                Eb("t_end_n", age, at, false);
                                break;
                        }
                        break;
                    case NabelObjectiveKind.EldirArcStrike:
                        if (o.State == 1)
                        {
                            Eb("arc_crack", age, at, false); // Exp_Arc [MOTION] ArchArrowCrack_04
                        }

                        break;
                    case NabelObjectiveKind.EldirRadialPulse:
                        if (o.State == 1)
                        {
                            var up = at - new Vector2(0, 185 * A.MapFitY);
                            var ms = A.MapSpace(up);
                            EbTurned("rp_boom_n", age, up, o.Variant, 1, 2, false);
                            GUI.matrix = ms;
                        } // CirclePulseBoom_00 (NORMAL, level -1); v192h z / turn in map px
                        break;
                }
            }

            // ---- cover pass (over the actors) ----
            void DrawEldirBuildCover()
            {
                if (!EldirBuildShown)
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

                    if (o.Kind == NabelObjectiveKind.EldirRadialPulse)
                    {
                        var at = A.ScreenAt(o.Position, 185); // [POS] 0 0 185 over the tower, [USE OBJECT ZPOS]
                        var ms = A.MapSpace(at); // v192h the turn is a map-px angle: drawn in map space, projected once
                        if (o.State == 0)
                        {
                            EbTurned("rp_start_n", age, at, o.Variant, 1, 2, false);
                            EbTurned("rp_start_c", age, at, o.Variant, 1, 2, false);
                        }
                        else
                        {
                            EbTurned("rp_boom_c", age, at, o.Variant, 1, 2, false);
                        }

                        GUI.matrix = ms;
                    }
                    else if (o.Kind == NabelObjectiveKind.EldirArcStrike && o.State == 1)
                    {
                        // ADD CHAIN LINE ANI: from the arc_attack over the tower (MAP 200) to the strike, 800 ms, the ani's 400 px stretched to the distance
                        Vector2 src = o.Anchor;
                        float srcZ = 200;

                        if (o.Variant == 1)
                        {
                            srcZ = EldirArcRules.DroneZ; // v192: an attack-20 drone's arc_attack (its height 50, it follows the drone)
                            for (int k = 0; k < list.Count; k++)
                            {
                                var dr = list[k];

                                if (dr.Active && dr.Id == o.Direction && dr.Kind == NabelObjectiveKind.EldirArcDrone)
                                {
                                    src = dr.Position;
                                    break;
                                }
                            }
                        }

                        var from = A.ScreenPoint(src) - new Vector2(0, srcZ * EldirFitY);
                        //  v192g/h the distance in map px (MapLen), drawn in map space and projected once (MapSpace)
                        float deg, len = MapLen(src, srcZ, o.Position, 0, out deg);

                        if (len > 1 && age < .8f)
                        {
                            var ms = A.MapSpace(from);
                            EbTurned("arc_line", age, from, deg, 1f, len / 400f, false);
                            GUI.matrix = ms;
                        } // EbTurned: sx stretches x only, k is the uniform scale
                    }
                }
            }
        }
    }
}
