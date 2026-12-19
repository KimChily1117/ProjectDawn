using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v75 (user: 이펙트·모션). Nabel phase-2 fire presentation from Tools/ImportNabelFireArt.py:
    //  body = Nabel2_Phase.img frames on the source action timelines (fire_normal_0..3, middle, clear, p_change, groggy,
    //  stay/move) with the linked glow image; effects = precomposed source layers (dome / ring / core / bigexp / dash /
    //  casting) started when the server's zone turns active. Presentation only; geometry and damage stay server-side.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
          // phase 5i: 3 lines moved to RaidDemoApp.NabelShared.cs
            static readonly string[] NfBodyClip =
            {
                "fire_normal_0",
                "fire_normal_1",
                "fire_normal_2",
                "fire_normal_3",
                "fire_middle_0",
                "fire_clear",
                "fire_p_change",
                "firegroggy",
                "parryingussuccess",
                "clearstart",
                "clearend"
            };

            sealed class NfFx
            {
                public string Id;
                public Vector2 At;
                public float Start, Scale;
                public int Facing = 1;
            }
            readonly List<NfFx> nfFx = new List<NfFx>();
            readonly HashSet<int> nfSeenZones = new HashSet<int>();
            readonly HashSet<long> nfCoresDrawn = new HashSet<long>(), nfCoreEnds = new HashSet<long>();

            // phase 5i: 34 lines moved to RaidDemoApp.NabelShared.cs
            static int ClipFrame(NfClip c, float ageMs, out int index)
            {
                int acc = 0;
                index = -1;

                if (c == null || c.delays == null)
                {
                    return -1;
                }

                int total = c.delays.Sum();

                if (total <= 0)
                {
                    return -1;
                }

                if (c.loop)
                {
                    ageMs %= total;
                }
                else if (ageMs >= total)
                {
                    return -1;
                }

                for (int i = 0; i < c.delays.Length; i++)
                {
                    acc += c.delays[i];

                    if (ageMs < acc)
                    {
                        index = i;
                        return c.frames[i];
                    }
                }

                return -1;
            }

            int NabelFacing() => A.sim.Players.Where(p => p.Hp > 0 && !p.Departed)
                .OrderBy(p => ((Vector2)p.Position - (Vector2)A.sim.Boss.Position).sqrMagnitude)
                .Select(p => p.Position.x < A.sim.Boss.Position.x ? -1 : 1)
                .DefaultIfEmpty(-1)
                .First();

            bool DrawNabelFireBody(Vector2 at)
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 2 || A.sim.NabelBossPhase != 2)
                {
                    return false;
                }

                A.LoadNabelFire();
                BkEffect body;

                if (!A.fx.TryGetValue("nf_body", out body))
                {
                    return false;
                }

                if (DrawNabelFireMain2Body(at))
                {
                    return true; // v90 Fire_Main_2 body stacks
                }

                if (A.sim.NabelM0Hidden)
                {
                    return true;          // v91 Fire_Main_0: the boss is gone while its clone acts
                }

                NfClip clip = null;
                float age = (A.PresentationVisualTick - A.sim.NabelBodyClipTick) * 1000f / 60f;

                if (A.sim.NabelBodyClip >= 0 && A.sim.NabelBodyClip < NfBodyClip.Length)
                {
                    A.nfClips.TryGetValue(NfBodyClip[A.sim.NabelBodyClip], out clip);
                }

                int idx = -1;
                int frame = clip != null ? ClipFrame(clip, age, out idx) : -1;

                if (frame < 0)
                { // idle: stay (or move while dashing) loops
                    bool moving = A.sim.TickIndex < A.sim.BossMoveUntil;
                    A.nfClips.TryGetValue(moving ? "move" : "stay", out clip);
                    frame = ClipFrame(clip, A.sim.Elapsed * 1000f, out idx);

                    if (frame < 0)
                    {
                        return false;
                    }
                }

                const float s = 1f;
                int facing = A.sim.NabelArenaActive ? A.sim.NabelBossFacing : NabelFacing(); // source scale 1:1 on the source map
                at.y -= A.sim.NabelBossZ; // INTERPOLATION MOVE z (px)
                var sheet = A.GetSheet(body.resource, body.width, body.height, body.frames);
                int row;
                var point = at + new Vector2(clip.px[idx], clip.py[idx]) * s;
                var saved = GUI.matrix;

                if (facing < 0)
                {
                    GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), at);
                }

                if (sheet.Texture != null && sheet.ByFrame.TryGetValue(frame, out row))
                {
                    DrawRow(sheet, row, point, 0, 0, s, A.BossContactTint());
                }

                BkEffect eft;

                if (A.fx.TryGetValue("nf_body_eft", out eft))
                {
                    var es = A.GetSheet(eft.resource, eft.width, eft.height, eft.frames);

                    if (es.Texture != null && es.ByFrame.TryGetValue(frame, out row))
                    {
                        DrawRow(es, row, point, 0, 0, s / (eft.scale > 0 ? eft.scale : .4f), new Color(1, 1, 1, .85f));
                    }
                } // glow atlas stored at its manifest scale (2026-12-07: 1.0, Tools/ImportNabelHiRes.py; was 0.4)
                GUI.matrix = saved;

                // casting effect over the body at the start of each element action (CREATE_FIRE_CASTING_EFFECT, ~1.4 s)
                if (A.sim.NabelBodyClip >= 0 && A.sim.NabelBodyClip < 6 && age < 1400)
                {
                    var cast = at + new Vector2(45 * facing, -195) * s; // castingeffectobject: fire_start.act 260 ms -> fire_loop.act
                    if (age < 260)
                    {
                        A.NfDraw("nf_cast_start", age / 1000f, cast, 1, facing, false);
                    }
                    else
                    {
                        A.NfDraw("nf_cast_loop", (age - 260) / 1000f, cast, 1, facing, true);
                    }
                }

                if (A.sim.NabelBodyClip == 9 && age >= 2300)
                { // v95 clearstart.act f14: CastingEffectObject at MAP (x - 25, 1, 150), loop_time 6700
                    var cast = at + new Vector2(-25, -150);
                    float t = age - 2300;

                    if (t < 260)
                    {
                        A.NfDraw("nf_cast_start", t / 1000f, cast, 1, 1, false);
                    }
                    else if (t < 6700)
                    {
                        A.NfDraw("nf_cast_loop", (t - 260) / 1000f, cast, 1, 1, true);
                    }
                    else
                    {
                        A.NfDraw("nf_cast_end", (t - 6700) / 1000f, cast, 1, 1, false);
                    }
                }

                if (A.sim.TickIndex < A.sim.BossMoveUntil && A.sim.BossMoveSpeed > 6)
                {
                    A.NfDraw("nf_dash", A.sim.Elapsed, at + new Vector2(0, -120), 1, facing, true);
                }

                return true;
            }

            // v93 (user: 이펙트가 위에 올라옴): the stacks the source creates with [DRAW LAYER] BOTTOM (DomeExFire_00, DoughnutExFire_00,
            //  DomeBigExFire_Bottom00, DomeExWind_00, PunchImpactWave*_00, BoomDome034_04 / 005_00) are separate "<id>_b" atlases and are
            //  drawn here, under the actors; DrawNabelFireFx draws the NORMAL / COVER stacks above them.
            void DrawNabelFireFxFloor()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 2 || nfFx.Count == 0)
                {
                    return;
                }

                float now = Time.unscaledTime;

                foreach (var f in nfFx)
                {
                    if (A.fx.ContainsKey(f.Id + "_b"))
                    {
                        A.NfDraw(f.Id + "_b", now - f.Start, A.ScreenPoint(f.At), f.Scale, f.Facing, false);
                    }
                }
            }

            // Effects that start when a server zone turns active (dome / ring / core lines / big parry dome) + teleports.
            void DrawNabelFireFx()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 2 || NabelBanViewing)
                {
                    return;
                }

                A.LoadNabelFire();
                LoadNabelPhase2Landing(true); // v94: not in a banish room
                                              // v89: source scales (o:scale 0.7 for gravitycoreat / gravitycorelineat, domeattackat size / 600, ring size / 1000,
                                              //  domebigex size / 1800), one core per CoreAt (the server makes 3-4 line boxes x 3 end frames around the same centre).
                nfCoresDrawn.Clear();

                foreach (var z in A.sim.Zones)
                {
                    if (z.FromPlayer || z.Tag == null || !z.Tag.StartsWith("NabelEl", StringComparison.Ordinal) || z.RoomId != A.ViewedRoom)
                    {
                        continue; // v94: banish-room objects have their own pass
                    }

                    if (RaidSimulation.NabelP1SpearZone(z))
                    {
                        continue; // v107: phase-1 spears have their own pass (RaidDemoApp.NabelPhase1.cs)
                    }

                    bool line = z.Shape == ZoneShape.Box && z.RotationDegrees != 0 && z.Tag.EndsWith("Line", StringComparison.Ordinal);

                    if (line && z.Age >= 0 && z.Age < z.Telegraph)
                    {
                        var core = RaidSimulation.NabelLineOrigin(z); // v94: the line is a ray from its core
                        long key = ((long)Mathf.RoundToInt(core.x * 100) << 32) ^ (uint)Mathf.RoundToInt(core.y * 100);

                        if (nfCoresDrawn.Add(key))
                        { // gravitycoreat: start.act 1000 ms (Start ani 1140 ms) -> loop.act
                            var ca = A.ScreenPoint(core);

                            if (z.Age < 1.14f)
                            {
                                A.NfDraw("nf_core_start", z.Age, ca, .7f, 1, false);
                            }
                            else
                            {
                                A.NfDraw("nf_core_loop", z.Age - 1.14f, ca, .7f, 1, true);
                            }
                        }

                        // gravitycorelineat: start.act 1000 ms (Start ani) -> loop.act GravityLineFire_Line00 ROTATE BY DEGREE o:angle, SCALE o:scale 0.7
                        var la = A.ScreenPoint(core);
                        var save = GUI.matrix;
                        RotateLocal(-z.RotationDegrees, la);

                        if (z.Age < 1.14f)
                        {
                            A.NfDraw("nf_line_start", z.Age, la, .7f, 1, false);
                        }
                        else
                        {
                            A.NfDraw("nf_line_loop", z.Age - 1.14f, la, .7f, 1, true);
                        }

                        GUI.matrix = save;
                    }

                    if (z.Age >= 0 && z.Age < z.Telegraph && z.Tag.EndsWith("Gravity", StringComparison.Ordinal))
                    {
                        A.NfDraw("nf_gcircle_warning", z.Age, A.ScreenPoint(z.Center), z.Radius * 56f / 250f, 1, false, z.Telegraph);
                    }

                    if (z.Age < z.Telegraph || !nfSeenZones.Add(z.Id))
                    {
                        continue;
                    }

                    float px = z.Radius * 56f;
                    string id;
                    float scale = 1;
                    int facing = 1;
                    Vector2 at = z.Center;

                    if (z.Shape == ZoneShape.Donut)
                    {
                        id = "nf_ring";
                        scale = px / 500f;
                    }
                    else if (line)
                    {
                        var core = RaidSimulation.NabelLineOrigin(z);
                        long key = ((long)Mathf.RoundToInt(core.x * 100) << 32) ^ (uint)Mathf.RoundToInt(core.y * 100);

                        if (!nfCoreEnds.Add(key))
                        {
                            continue;
                        }

                        id = "nf_core_end";
                        scale = .7f;
                        at = core;
                    }
                    else if (z.Shape == ZoneShape.Box)
                    {
                        if (!z.Tag.EndsWith("Punch", StringComparison.Ordinal))
                        {
                            continue; // Heat / Building / safe boxes draw nothing here
                        }

                        id = "nf_punch";
                        at = A.sim.Boss.Position;
                        facing = z.Center.x < A.sim.Boss.Position.x ? -1 : 1; // energyattack punch from the boss toward the target
                    }
                    else if (z.Tag.EndsWith("DomeWhite", StringComparison.Ordinal))
                    {
                        id = "nf_fall_dome";
                        scale = px / 300f;
                    }
                    else if (z.Tag.EndsWith("FireRow", StringComparison.Ordinal))
                    {
                        id = "nf_firerow";
                        scale = 1;
                    } // FireExpObject exp.act (BoomDome034 / 005)
                    else if (z.Tag.EndsWith("Building", StringComparison.Ordinal)
                        || z.Tag.EndsWith("Heat", StringComparison.Ordinal)
                        || z.Tag.EndsWith("OrbExp", StringComparison.Ordinal)
                        || z.Tag.EndsWith("Spear", StringComparison.Ordinal)
                        || z.Tag.EndsWith("Bullet", StringComparison.Ordinal)
                        || z.Tag.EndsWith("MeteorAll", StringComparison.Ordinal)
                        || z.Tag.EndsWith("EraseAll", StringComparison.Ordinal)
                        || z.Tag.EndsWith("Sphere", StringComparison.Ordinal))
                    {
                        continue; // drawn by their own objects
                    }
                    else if (z.Radius > 6)
                    {
                        id = "nf_bigexp";
                        scale = px / 900f;
                    }
                    else
                    {
                        id = "nf_dome";
                        scale = px / 300f;
                    }

                    nfFx.Add(new NfFx { Id = id, At = at, Start = Time.unscaledTime, Scale = scale, Facing = facing });
                }

                if (nfSeenZones.Count > 4096)
                {
                    nfSeenZones.Clear();
                    nfCoreEnds.Clear();
                }

                float now = Time.unscaledTime;
                nfFx.RemoveAll(f => now - f.Start > 3f);

                foreach (var f in nfFx)
                {
                    A.NfDraw(f.Id, now - f.Start, A.ScreenPoint(f.At), f.Scale, f.Facing, false);
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.Kind == "NabelTeleport")
                    {
                        int g = Clip50(e.Age, 14);

                        if (g >= 0)
                        {
                            N2lFrame("glitch1", g, A.ScreenPoint(e.Position), new Vector2(-133, -170));
                        }
                    }
                }
            }
        }
    }
}
