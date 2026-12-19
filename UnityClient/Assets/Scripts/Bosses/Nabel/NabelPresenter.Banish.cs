using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v94 banish space ("기시감") of Nabel phase 2 -- server rules: RaidSimulation.NabelBanish.cs.
    //  Everything is drawn from original resources:
    //   map 100012635 / 100012636 (tiles + NormalMapWall / Circuit / Dodge / Filter / Turbine) -> NabelArena/100012635 (Tools/ComposeNabelSideMap.py)
    //   FallingMapNabel_0 motions = Nabel2_Phase.img frames with the ANI [RGBA] alpha (clips ban_*); its GLITCH shader is not reproduced
    //   gravity (attribute 3) variants of gravitycircleat / gravitycoreat / gravitycorelineat (same art + SEPIA) -> nf_g_*
    //   energyattack dome / punch / dashattack / spear, targetwarningobject, upbarrier Shield010 / BoomRadial002 / Move_Eff -> nf_ban_*
    //   UpBarrier TARGET CASTING [MY CASTING GAUGE] [EX GAUGE MODE]: the BossPatternGauge parts with [IMG] MonsterFace 2528, [COLOR] 255 0 0,
    //    REVERSE. Size and place measured on the guide footage (TTS guide 24:20, 1.2x): face 28 x 26, bar 126 x 12, 183 px above the feet.
    //    [USE PARTY FACE] (the player's own portrait) is not reproduced: the gauge shows the [IMG] the data names.
    //   Name string 57333013 is shown as "기시감", the text visible on the footage.
    //  Layers follow the source: BOTTOM stacks under the actors, NORMAL / COVER above. FLASH SCREEN 2000 / 120000 / 1000 RGBA 0 0 0 170
    //   (CLOSEBACK) darkens the map behind the actors once the side-map Nabel starts moving.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp

            sealed class NbFx
            {
                public string Id;
                public Vector2 At;
                public float Start, Scale = 1, Rot, Lift;
                public int Facing = 1, Room;
            }
            readonly List<NbFx> nbFx = new List<NbFx>();
            readonly HashSet<int> nbSeen = new HashSet<int>();
            readonly HashSet<long> nbCores = new HashSet<long>();
            static readonly string[] NbClip = { "ban_stay", "ban_move", "ban_select", "ban_seq0", "ban_seq1", "ban_seq2", "ban_end" };

            internal bool NabelBanViewing => A.sim != null
                && A.sim.IsNabel
                && A.sim.NabelArenaActive
                && (A.ViewedRoom == RaidSimulation.NabelBanRoomLeft || A.ViewedRoom == RaidSimulation.NabelBanRoomRight);

            internal static bool NbTag(AttackZone z) => !z.FromPlayer
                && z.Tag != null
                && z.Tag.StartsWith("NabelElBan", StringComparison.Ordinal);

            static bool NbKind(AttackZone z, string kind) => z.Tag.Length == 10 + kind.Length
                && z.Tag.EndsWith(kind, StringComparison.Ordinal);

            // The object a ray zone starts from, and its angle in the object's own (unmirrored) direction.
            static Vector2 NbOrigin(AttackZone z) => (Vector2)RaidSimulation.NabelLineOrigin(z);

            static float NbAngle(AttackZone z) => z.Facing >= 0 ? z.RotationDegrees : 180f - z.RotationDegrees;

            void NbDraw(string id, float age, Vector2 at, float sourceScale, int facing, float rot, bool loop, float alpha = 1f)
            {
                BkEffect e;

                if (age < 0 || !A.fx.TryGetValue(id, out e))
                {
                    return;
                }

                var saved = GUI.matrix;

                if (facing < 0)
                {
                    GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), at);
                }

                if (rot != 0)
                {
                    RotateLocal(-rot, at);
                }

                A.DrawEffect(id, age, at, sourceScale * A.NfK(id), 1, new Color(alpha, alpha, alpha, alpha), loop);
                GUI.matrix = saved;
            }

            void NbAdd(string id, Vector2 world, float scale, int facing, float rot)
            {
                nbFx.Add(new NbFx
                {
                    Id = id,
                    At = world,
                    Start = Time.unscaledTime,
                    Scale = scale,
                    Facing = facing,
                    Rot = rot,
                    Room = A.ViewedRoom
                });
            }

            // Behind the actors: the side map, the dark flash and the BOTTOM stacks.
            // Phase 4.5: the black base and the side map are GameObjects (dungeon map "nabel-side"); this draws the flash and the bottom stacks above them.
            void DrawNabelBanFloorOver()
            {
                A.LoadNabelFire();
                int r = RaidSimulation.NabelBanIndexOf(A.ViewedRoom), flash = A.sim.NabelBanFlashTick(r);

                if (flash >= 0)
                {
                    float a = Mathf.Clamp01((A.sim.TickIndex - flash) / 120f);
                    Fill(new Rect(-400, -300, 2400, 1500), new Color(0, 0, 0, 170f / 255f * a));
                }

                float now = Time.unscaledTime;

                foreach (var f in nbFx)
                {
                    if (f.Room == A.ViewedRoom && A.fx.ContainsKey(f.Id + "_b"))
                    {
                        NbDraw(f.Id + "_b", now - f.Start, A.ScreenPoint(f.At), f.Scale, f.Facing, f.Rot, false);
                    }
                }
            }

            internal float NabelBanBossWorldY()
            {
                float x, y, z, age;
                int facing, action;
                A.sim.NabelBanBossPose(RaidSimulation.NabelBanIndexOf(A.ViewedRoom), out x, out y, out z, out facing, out action, out age);
                return NabelArena.ToWorld(x, y).y;
            }

            // FallingMapNabel_0: the boss frames with the per-frame alpha of its own ANI.
            internal void DrawNabelBanBoss()
            {
                if (!NabelBanViewing)
                {
                    return;
                }

                A.LoadNabelFire();
                BkEffect body;

                if (!A.fx.TryGetValue("nf_body", out body))
                {
                    return;
                }

                float x, y, z, age;
                int facing, action;
                A.sim.NabelBanBossPose(RaidSimulation.NabelBanIndexOf(A.ViewedRoom), out x, out y, out z, out facing, out action, out age);
                NfClip clip;

                if (action < 0
                    || action >= NbClip.Length
                    || !A.nfClips.TryGetValue(NbClip[action], out clip)
                    || clip.frames == null
                    || clip.frames.Length == 0)
                {
                    return;
                }

                int idx;
                int frame = ClipFrame(clip, age, out idx);

                if (frame < 0)
                {
                    idx = clip.frames.Length - 1;
                    frame = clip.frames[idx];
                } // hold the last frame until the next action
                var at = A.ScreenPoint(NabelArena.ToWorld(x, y));
                at.y -= z;
                var sheet = A.GetSheet(body.resource, body.width, body.height, body.frames);
                int row;

                if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(frame, out row))
                {
                    return;
                }

                float alpha = clip.alpha != null && idx < clip.alpha.Length ? clip.alpha[idx] / 255f : 1f;

                if (alpha <= 0)
                {
                    return;
                }

                var saved = GUI.matrix;

                if (facing < 0)
                {
                    GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), at);
                }

                DrawRow(sheet, row, at + new Vector2(clip.px[idx], clip.py[idx]), 0, 0, 1f, new Color(1, 1, 1, alpha));
                GUI.matrix = saved;
            }

            // Players: the height of the grab (fall in, rise, return) lifts the sprite.
            internal void DrawNabelBanPlayer(PlayerState p)
            {
                float lift = A.sim != null && A.sim.IsNabel ? A.sim.NabelBanHeight(p.Id) : 0f;

                if (lift <= 0)
                {
                    A.DrawPlayer(p);
                    return;
                }

                var saved = GUI.matrix;
                GUI.matrix = saved * Matrix4x4.Translate(new Vector3(0, -lift, 0));
                A.DrawPlayer(p);
                GUI.matrix = saved;
            }

            Vector2 NbPlayerPoint(PlayerState p)
            {
                Vector2 shown;
                return A.ScreenPoint(A.displayPositions.TryGetValue(p.Id, out shown)
                    ? shown
                    : (Vector2)p.Position) - new Vector2(0, A.sim.NabelBanHeight(p.Id));
            }

            // Above the actors: objects of the side map, the barrier and its gauge, the map-move effect.
            void DrawNabelBanOver()
            {
                if (A.sim == null || !A.sim.IsNabel || !A.sim.NabelArenaActive)
                {
                    return;
                }

                A.LoadNabelFire();
                LoadNabelPhase2Landing(true);
                float now = Time.unscaledTime;
                nbFx.RemoveAll(f => now - f.Start > 3f);

                if (nbSeen.Count > 4096)
                {
                    nbSeen.Clear();
                }

                if (NabelBanViewing)
                {
                    nbCores.Clear();

                    foreach (var z in A.sim.Zones)
                    {
                        if (!NbTag(z) || z.RoomId != A.ViewedRoom || z.Age < 0)
                        {
                            continue;
                        }

                        var at = A.ScreenPoint(z.Center);
                        bool pending = z.Age < z.Telegraph;

                        if (NbKind(z, "GravityWarn"))
                        { // gravitycircleat attribute 3: start 450 ms -> loop -> end; POS z = Offset.y, o:scale = Offset.x
                            var c = at - new Vector2(0, z.Offset.y);

                            if (pending)
                            {
                                if (z.Age < .45f)
                                {
                                    NbDraw("nf_g_circle_start", z.Age, c, z.Offset.x, 1, 0, false);
                                }
                                else
                                {
                                    NbDraw("nf_g_circle_loop", z.Age - .45f, c, z.Offset.x, 1, 0, true);
                                }
                            }
                            else if (nbSeen.Add(z.Id))
                            {
                                nbFx.Add(new NbFx
                                {
                                    Id = "nf_g_circle_end",
                                    At = z.Center,
                                    Start = now,
                                    Scale = z.Offset.x,
                                    Room = A.ViewedRoom,
                                    Lift = z.Offset.y
                                });
                            }

                            continue;
                        }

                        if (NbKind(z, "Line"))
                        { // gravitycoreat start 1000 -> loop 600 -> end; gravitycorelineat start 1000 -> loop 600 -> endwait 1440 -> end
                            var o = A.ScreenPoint(NbOrigin(z));
                            float a = NbAngle(z);
                            long key = ((long)Mathf.RoundToInt(o.x * 4) << 32) ^ (uint)Mathf.RoundToInt(o.y * 4);

                            if (nbCores.Add(key))
                            {
                                if (z.Age < 1f)
                                {
                                    NbDraw("nf_g_core_start", z.Age, o, .7f, 1, 0, false);
                                }
                                else if (z.Age < 1.6f)
                                {
                                    NbDraw("nf_g_core_loop", z.Age - 1f, o, .7f, 1, 0, true);
                                }
                                else
                                {
                                    NbDraw("nf_g_core_end", z.Age - 1.6f, o, .7f, 1, 0, false);
                                }
                            }

                            if (pending)
                            {
                                if (z.Age < 1f)
                                {
                                    NbDraw("nf_g_line_start", z.Age, o, .7f, z.Facing, a, false);
                                }
                                else if (z.Age < 1.6f)
                                {
                                    NbDraw("nf_g_line_loop", z.Age - 1f, o, .7f, z.Facing, a, true);
                                }
                                else
                                {
                                    NbDraw("nf_g_line_endwait", z.Age - 1.6f, o, .7f, z.Facing, a, false);
                                }
                            }
                            else if (nbSeen.Add(z.Id))
                            {
                                nbFx.Add(new NbFx
                                {
                                    Id = "nf_g_line_end",
                                    At = NbOrigin(z),
                                    Start = now,
                                    Scale = .7f,
                                    Facing = z.Facing,
                                    Rot = a,
                                    Room = A.ViewedRoom
                                });
                            }

                            continue;
                        }

                        if (NbKind(z, "Spear"))
                        {
                            DrawNabelBanSpear(z, at, pending, now);
                            continue;
                        }

                        if (pending || !nbSeen.Add(z.Id))
                        {
                            continue;
                        }

                        if (NbKind(z, "Target") || NbKind(z, "Dome"))
                        {
                            NbAdd(
                                "nf_dome",
                                z.Center,
                                z.Radius * 56f / 300f,
                                1,
                                0);               // DomeExFire_00 (BOTTOM) / _07, scale size / 600
                        }
                        else if (NbKind(z, "PunchRect"))
                        {
                            NbAdd("nf_punch", NbOrigin(z), 1, z.Facing, 0);
                            NbAdd("nf_punch_side", NbOrigin(z), 1, z.Facing, 0);
                        } // PunchImpactWave(Side)Fire
                        else if (NbKind(z, "DashRect"))
                        {
                            NbAdd(
                                "nf_ban_dash",
                                NbOrigin(z),
                                1,
                                z.Facing,
                                NbAngle(z));                      // DashAttack_00 / _62, ROTATE BY DEGREE o:angle
                        }
                    }

                    foreach (var f in nbFx)
                    {
                        if (f.Room == A.ViewedRoom)
                        {
                            var p = A.ScreenAt(f.At, f.Lift);
                            NbDraw(f.Id, now - f.Start, p, f.Scale, f.Facing, f.Rot, false);
                        }
                    }

                    foreach (var e in A.sim.Events)
                    {
                        if (e.RoomId == A.ViewedRoom && e.Kind == "NabelBanGlitch")
                        {
                            int g = Clip50(e.Age, 14);

                            if (g >= 0)
                            {
                                N2lFrame("glitch1", g, A.ScreenAt(e.Position, e.Value), new Vector2(-133, -170));
                            }
                        }
                    }
                }

                // UpBarrier: Shield010 around the grabbed / waiting player, the gauge while it waits, End + BoomRadial when it lets go
                foreach (var p in A.sim.Players)
                {
                    if (p.Departed || p.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    int stage = A.sim.NabelBanStage(p.Id);

                    if (stage < RaidSimulation.BanFall || stage > RaidSimulation.BanUp)
                    {
                        continue;
                    }

                    var foot = NbPlayerPoint(p);
                    NbDraw("nf_ban_shield", A.sim.Elapsed, foot - new Vector2(0, 50), 1, 1, 0, true);

                    if (stage == RaidSimulation.BanFall || stage == RaidSimulation.BanWait)
                    {
                        DrawNabelBanGauge(foot, A.sim.NabelBanGauge(p.Id));
                    }
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (e.Kind == "NabelBanDown" && e.Age < 1.2f)
                    {
                        var at = A.ScreenPoint(e.Position);
                        NbDraw("nf_ban_shield_end", e.Age, at - new Vector2(0, 50 + Mathf.Max(0, e.Value - 600 * e.Age)), 1, 1, 0, false);
                        NbDraw("nf_ban_boom", e.Age, at - new Vector2(0, Mathf.Max(0, e.Value - 600 * e.Age)), 1, 1, 0, false);
                    }

                    // Move_Eff.ani on the COVER layer; the return one is [ONLY TARGET CLIENT]
                    if (e.Kind == "NabelBanEnter" && e.Age < .9f)
                    {
                        NbDraw("nf_ban_move_eff", e.Age, A.ScreenPoint(e.Position), 1, 1, 0, false);
                    }

                    if (e.Kind == "NabelBanReturn" && e.Age < .9f && e.TargetId == A.net.LocalPlayerId)
                    {
                        NbDraw("nf_ban_move_eff", e.Age, A.ScreenPoint(e.Position), 1, 1, 0, false);
                    }
                }
            }

            // energyattack spear (mode 6: flies from Offset to the target) / spear2 (mode 8: drops from z 400 on its own place).
            void DrawNabelBanSpear(AttackZone z, Vector2 dest, bool pending, float now)
            {
                bool own = z.Facing == 2;
                Vector2 from = own ? A.ScreenAt(z.Center, 400) : A.ScreenPoint(z.Offset); // dest = ScreenPoint(z.Center)
                                                                                          // v192h the angle from map px (z.Offset -> z.Center), not from the difference of two screen points
                float rot = own ? 90f : -MapDeg(MapPx(z.Center, 0) - MapPx(z.Offset, 0)); // SET ROTATE BY RADIAN o:angle (spear2: 90)
                if (pending)
                {
                    if (z.Age < 2.52f)
                    {
                        NbDraw(
                            "nf_ban_spear",
                            z.Age,
                            from,
                            1,
                            1,
                            rot,
                            false,
                            Mathf.Clamp01((z.Age - .1f) / 1f)); // SET ALPHA 0 -> 255 in 1000 ms after 100 ms
                    }
                    else
                    {
                        NbDraw(
                            "nf_ban_spear_move",
                            z.Age - 2.52f,
                            Vector2.Lerp(from, dest, Mathf.Clamp01((z.Age - 2.52f) / .12f)),
                            1,
                            1,
                            rot,
                            false);
                    }
                }
                else if (nbSeen.Add(z.Id))
                {
                    NbAdd("nf_ban_spear_exp", z.Center, 1, 1, 0); // exp frame 2: PillarExFire_00 (BOTTOM) / _08
                }
            }

            void DrawNabelBanGauge(Vector2 foot, float share)
            {
                if (A.UrReady)
                {
                    A.StampUrWorldGauge(foot, 3528, share, new Color32(255, 0, 0, 255), "기시감");
                    return;
                } // 4.9 follow-up 5: uGUI (RaidDemoApp.UiRaidHud.cs)
                if (!A.castGaugeLoaded)
                {
                    A.castGaugeLoaded = true;
                    var doc = Resources.Load<TextAsset>("BossPatternGauge/manifest");

                    if (doc != null)
                    {
                        foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                        {
                            A.fx[e.id] = e;
                        }
                    }
                }

                BkEffect fxe;

                if (!A.fx.TryGetValue("bpg_parts", out fxe))
                {
                    return;
                }

                var s = A.GetSheet(fxe.resource, fxe.width, fxe.height, fxe.frames);

                if (s.Texture == null)
                {
                    return;
                }

                int face, bg, fill;

                if (!s.ByFrame.TryGetValue(3528, out face) || !s.ByFrame.TryGetValue(1, out bg) || !s.ByFrame.TryGetValue(2, out fill))
                {
                    return;
                }

                const float faceW = 28, faceH = 26, barW = 126;
                float w = faceW + barW,
                    x = foot.x - w * .5f,
                    bottom = foot.y - 170,
                    top = bottom - faceH,
                    bk = barW / 88f,
                    barH = 10 * bk,
                    barY = bottom - barH;
                Fill(new Rect(x, top, faceW, faceH), Color.black);
                var r = s.Rows;
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(x + 1, top + 1, faceW - 2, faceH - 2),
                    s.Texture,
                    new Rect(
                        r[face + 1] / (float)s.Width,
                        1f - (r[face + 2] + r[face + 4] - 1.5f) / s.Height,
                        r[face + 3] / (float)s.Width,
                        (r[face + 4] - 3f) / s.Height));
                Outline(new Rect(x, top, faceW, faceH), new Color32(104, 96, 62, 255), 1);
                DrawRow(s, bg, new Vector2(x + faceW, barY), 0, 0, bk, Color.white);
                WorldDraw.BeginGroup(new Rect(x + faceW + bk, barY + bk, 86 * bk * Mathf.Clamp01(share), 8 * bk));
                DrawRow(s, fill, new Vector2(-bk, -bk), 0, 0, bk, new Color32(255, 0, 0, 255));
                WorldDraw.EndGroup(); // [COLOR] 255 0 0, REVERSE GAUGE
                A.Label(new Rect(x + faceW, top - 6, barW, barY - top + 6), "기시감", 13, Color.white, true, TextAnchor.MiddleCenter);
            }

            // Floor warnings ([CREATE SIMPLE WARNING]) of the side-map objects.
            bool DrawNabelBanWarning(AttackZone z)
            {
                if (!NbTag(z))
                {
                    return false;
                }

                if (z.Age < 0 || z.Age > z.Telegraph + .2f)
                {
                    return true;
                }

                var at = A.ScreenPoint(z.Center);
                int tone = z.GuardCue > 0 ? 1 : 0;
                float age = z.Age;

                if (NbKind(z, "Target"))
                { // CIRCLE size over warning_time + CIRCLE size x 0.5 over time x 0.5 [NO GAUGE], both following the target
                    A.DrawSimpleWarningCircle(at, z.Radius * 112, age, z.Telegraph, .2f, 1);
                    A.DrawSimpleWarningCircle(at, z.Radius * 56, age, z.Telegraph * .5f, .2f, 1, true);
                    return true;
                }

                if (NbKind(z, "Dome"))
                {
                    A.DrawSimpleWarningCircle(at, z.Radius * 112, age, z.Telegraph, .2f, 1);
                    return true;
                }

                if (NbKind(z, "Spear"))
                {
                    A.DrawSimpleWarningCircle(at, z.Radius * 112, age, 2.52f, .2f, tone);
                    return true;
                } // [TIME] 2520
                if (NbKind(z, "PunchRect") || NbKind(z, "DashRect"))
                { // BOX 2000 x 250 VIOLET / 2000 x size [ROTATE ANGLE] o:angle
                    var saved = GUI.matrix;
                    RotateLocal(-z.RotationDegrees, at);
                    A.DrawSimpleWarningBox(at, z.HalfSize.x * 112, z.HalfSize.y * 64, age, z.Telegraph, .2f, tone);
                    GUI.matrix = saved;
                    return true;
                }

                return true; // gravity circles and core lines have no SIMPLE WARNING: their own animation is the cue
            }

            // phase 5i: 32 lines moved to RaidDemoApp.NabelBots.cs
        }
    }
}
