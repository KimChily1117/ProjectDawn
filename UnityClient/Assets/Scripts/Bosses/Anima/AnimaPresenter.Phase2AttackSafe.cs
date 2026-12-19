using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-01 hit-sync round 2: Anima phase 2 low groups -- Cube_Attack (attack 18 / 19) and Safe_Zone (attack 24 / 25): the ORIGINAL bodies (cubes, booms, floors,
    //  boss body ANIs, casting cubes, teleports, laser) drawn from the server objects of RaidSimulation.Anima2LowB.cs, on the v214 helpers of
    //  RaidDemoApp.Anima2Low.cs. Hooks (called from RaidDemoApp.Anima2Low.cs): the floor pass, the cover pass, the boss-attached effects of the
    //  clock code, the boss body clip of the clock code and its [SUB ANI].
    //  what is not drawn): Research/hit-sync-20261201/ANIMA2-ATTACK-SAFE-CLIENT.md.
    //  path: a2l_r_cube (attack_0 basic AnimaCube02_00), a2l_r_start_bottom (AnimaCubeStart02_03), a2_cube_loop (EnergeCube02_Loop_00), a2l_r_change
    //  (02Cube_Change_00), a2_anti_boom / a2_anti_bottom (EnergeCube02Boom_00 / _Bottom_00), a2l_tp_start / a2l_tp_end, a2l_cc_* (castingcube);
    //  the circle_warning ring is drawn from Resources/SimpleWarning sw_circle1000 (the same WarningFloor_Thin_Circle1000.img, v84).
    //  Timing: every clip runs on the object's State / StateStartTick / SpawnTick or the clock's age at the display tick (PresentationVisualTick).
    // The a2s_ effect stages are drawn by A2sClip (below), not by the shared per-layer drawer, for three data facts the shared drawer does not have:
    //  * IMAGE RATE scales about the ANIMATION ORIGIN (Tools/AlsCompose.py rule). Data cases in these stacks: Flooring2Phase_04 / _05 draw a quarter
    //    hexagon at IMAGE POS -500 -500 that grows from RATE 0.0146 -- it only stays at the centre about the origin; AnimaLaser_42 / _65 (IMAGE POS 1779,
    //    RATE 0.7) land on the beam (AnimaLaser_18..23, x -178 .. 1568) only about the origin; the shared drawer's canvas-centre pivot puts them elsewhere.
    //  * [FLIP TYPE] ALL (Flooring2Phase_04 / _05; all five WarningCircleThin1000 layers) = the quarter image mirrored into the four quadrants about
    //    the origin -- the v84 SimpleWarning reading of the same quarter sheets (engine rule unread: ENGINE-Q7-MOVE, spec SZ8).
    //  * [LOOP START] .. [LOOP END] N inside an ANI (Flooring2Phase_00..06 / _13.._15, N 90): the section plays N + 1 times (engine-confirmed v171),
    //    per layer. Flooring2Phase_07.._12 carry [LOOP END] 90 without a [LOOP START] (loader start index -1; the frame setter's behaviour for it is
    //    unread): played once, not repeated -- marked.
    // Readings (not engine-confirmed, each marked at its place and in the notes): SIMPLE WARNING AREA GENERATOR placement = the v214 A2RingBooms
    //  reading (one ring at the band's middle, items AUTO CREATE DISTANCE[0] apart, 6..24, alternate steps half a step turned, 0.29 deep, MOVABLE POS
    //  ONLY = the room box), SCALE RANGE = a fixed hash per item; the bigcube's TYPE Circle generator has no precedent -- drawn with the same reading
    //  applied to SIZE 600 0 as outer 600 / inner 0 (switch A2sCircleGenerator); a [CREATE ANIMATION OBJECT] without [DRAW LAYER] = NORMAL, an
    //  object's [layer] [bottom] = the floor pass; [BATCH RELATIVE DELAY] 0.8 = every delay x 0.8; an effect that does not follow stays where its
    //  parent is when this client first sees its moment; [SUB ANI] f a = starts at the base ANI's frame a (ENGINE-Q7-MOVE), time-based, last frame held.
    // Not drawn (no rule / no shader -- nothing is substituted): safe_warning 109128893 (WarningBox_Line + FIGURE SHADER EFFECT ARC REVERSE -- the
    //  engine's figure shader is unread, spec SZ6); SET ALPHA 0 3000 / 255 5000 of circle_warning (drawn at the ANI's own alpha); the anticubes'
    //  [ROTATION] 0 dir x 360 (how the object rotation turns the picture is unread, ENGINE-Q7-MOVE 1-3); SCREEN EFFECT HSBC (no engine shader);
    //  sounds; MAP EDGE CLIPPING. The bigcube is drawn at the server's z (1000 for one tick, then 0 during custom_00: CA10 as the server reads it).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            const bool A2sCircleGenerator = true; // bigcube custom_01 [SIMPLE WARNING AREA GENERATOR] TYPE Circle drawn with the Ring reading (false: not drawn)
                                                  // ---------------- a2s_ clips: origin-pivot IMAGE RATE, [FLIP TYPE] ALL, per-layer inner loops ----------------
            sealed class A2sInfo
            {
                public AnimaSlashStage Stage;
                public float[] LoopFrom, LoopLen;
                public bool[] Quad;
                public float Len;
            }
            readonly Dictionary<string, A2sInfo> a2sInfos = new Dictionary<string, A2sInfo>();
            // Flooring2Phase_00.ani + its 15 ALS layers in stage order (ALS depth): [LOOP START] ms / section ms of each layer's own frames, 0 = no repeat
            static readonly float[] A2sFloorFrom = { 400, 0, 0, 0, 0, 400, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                A2sFloorLen =
            {
                1920,
                1920,
                1920,
                1920,
                1920,
                2000,
                1920,
                0,
                0,
                0,
                0,
                0,
                0,
                1920,
                1920,
                1920
            };
            const int A2sLoopPlays = 91; // [LOOP END] 90
            A2sInfo A2sGet(string id)
            {
                A2sInfo info;

                if (a2sInfos.TryGetValue(id, out info))
                {
                    return info;
                }

                A.LoadAnimaMechanicArt();
                info = new A2sInfo();
                AnimaSlashStage st;

                if (A.animaSourceClips.TryGetValue(id, out st) && st.layers != null && st.layers.Length > 0)
                {
                    info.Stage = st;

                    foreach (var l in st.layers)
                    {
                        if (!l.loop)
                        {
                            info.Len = Mathf.Max(info.Len, (l.delayMs + l.durationMs) / 1000f);
                        }
                    }

                    if (id == "a2s_floor" && st.layers.Length == A2sFloorLen.Length)
                    {
                        info.LoopFrom = A2sFloorFrom;
                        info.LoopLen = A2sFloorLen;
                        info.Quad = new bool[st.layers.Length];
                        info.Quad[4] = info.Quad[5] = true; // Flooring2Phase_04 / _05 [FLIP TYPE] ALL
                    }
                }

                a2sInfos[id] = info;
                return info;
            }

            float A2sLen(string id) => A2sGet(id).Len;

            // the stage at t seconds; (sx, sy) = object scale (sx < 0: facing left)
            bool A2sClip(string id, float t, Vector2 at, float sx = 1, float sy = 1)
            {
                if (Event.current.type != EventType.Repaint || t < 0)
                {
                    return false;
                }

                var info = A2sGet(id);

                if (info.Stage == null)
                {
                    return false;
                }

                var layers = info.Stage.layers;
                float ms = t * 1000f;

                for (int i = 0; i < layers.Length; i++)
                {
                    var l = layers[i];

                    if (l.frames == null || l.frames.Length == 0)
                    {
                        continue;
                    }

                    float m = ms;

                    if (l.parentCycleMs > 0)
                    {
                        m %= l.parentCycleMs;
                    }

                    if (m < l.delayMs)
                    {
                        continue;
                    }

                    m -= l.delayMs;

                    if (l.loop && l.durationMs > 0)
                    {
                        m %= l.durationMs;
                    }
                    else if (info.LoopLen != null && info.LoopLen[i] > 0 && m >= info.LoopFrom[i])
                    {
                        float a = info.LoopFrom[i], len = info.LoopLen[i];
                        m = m - a < A2sLoopPlays * len ? a + (m - a) % len : m - (A2sLoopPlays - 1) * len;
                    }

                    if (info.Quad != null && info.Quad[i])
                    {
                        A2sLayer(l, m, at, sx, sy);
                        A2sLayer(l, m, at, -sx, sy);
                        A2sLayer(l, m, at, sx, -sy);
                        A2sLayer(l, m, at, -sx, -sy);
                    }
                    else
                    {
                        A2sLayer(l, m, at, sx, sy);
                    }
                }

                return true;
            }

            // a one-shot clip (an animation object ends with its ANI); rate: [BATCH RELATIVE DELAY] d = 1 / d
            bool A2sOnce(string id, float t, Vector2 at, float sx = 1, float sy = 1, float rate = 1)
            {
                if (t < 0 || t * rate >= A2sLen(id))
                {
                    return false;
                }

                return A2sClip(id, t * rate, at, sx, sy);
            }

            // one layer at its own ms. As DrawAnimaSlashLayer (same materials, tint, uv, interpolation), with the sprite placed at
            //  (IMAGE POS + trim offset) x IMAGE RATE from the animation origin, the rotation mirrored with a mirrored draw, and frames that add nothing skipped.
            void A2sLayer(AnimaSlashLayer layer, float ms, Vector2 point, float fitX, float fitY)
            {
                var frames = layer.frames;
                int index = 0;

                for (int i = 1; i < frames.Length && frames[i].startMs <= ms + .01f; i++)
                {
                    index = i;
                }

                var f = frames[index];

                if (f.skip || f.image < 0)
                {
                    return;
                }

                AnimaSlashFrame next = null;

                if (f.interpolate && (index + 1 < frames.Length || layer.loop))
                {
                    next = frames[(index + 1) % frames.Length];
                }

                if (f.a <= 0 && (next == null || next.a <= 0))
                {
                    return; // fully transparent
                }

                BkEffect effect;

                if (!A.fx.TryGetValue(string.IsNullOrEmpty(f.effect) ? layer.effect : f.effect, out effect))
                {
                    return;
                }

                var sheet = A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                int row;

                if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(f.image, out row))
                {
                    return;
                }

                var tint = new Color(f.r / 255f, f.g / 255f, f.b / 255f, f.a / 255f);
                float sx = f.scaleX, sy = f.scaleY, x = f.x, y = f.y, rotation = f.rotation;

                if (next != null)
                {
                    float t = Mathf.Clamp01((ms - f.startMs) / Mathf.Max(1, f.durationMs));
                    tint = Color.Lerp(tint, new Color(next.r / 255f, next.g / 255f, next.b / 255f, next.a / 255f), t);
                    sx = Mathf.Lerp(sx, next.scaleX, t);
                    sy = Mathf.Lerp(sy, next.scaleY, t);
                    x = Mathf.Lerp(x, next.x, t);
                    y = Mathf.Lerp(y, next.y, t);
                    rotation = Mathf.Lerp(rotation, next.rotation, t);
                }

                tint *= A.animaClipTint;
                var r = sheet.Rows;
                var rect = new Rect(
                    point.x + (x + r[row + 5]) * sx * fitX,
                    point.y + (y + r[row + 6]) * sy * fitY,
                    r[row + 3] * sx * fitX,
                    r[row + 4] * sy * fitY);
                var uv = new Rect(
                    r[row + 1] / (float)sheet.Width,
                    1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                    r[row + 3] / (float)sheet.Width,
                    r[row + 4] / (float)sheet.Height);

                if (rect.width < 0)
                {
                    rect.x += rect.width;
                    rect.width = -rect.width;
                    uv.x += uv.width;
                    uv.width = -uv.width;
                }

                if (rect.height < 0)
                {
                    rect.y += rect.height;
                    rect.height = -rect.height;
                    uv.y += uv.height;
                    uv.height = -uv.height;
                }

                if (f.flipX)
                {
                    uv.x += uv.width;
                    uv.width = -uv.width;
                }

                if (f.flipY)
                {
                    uv.y += uv.height;
                    uv.height = -uv.height;
                }

                var savedMatrix = GUI.matrix;

                if (Mathf.Abs(rotation) > .00001f)
                {
                    RotateLocal(
                        -ProjectDawn.Network.AnimaSourceVisualRules.RotationDegrees(rotation) * (fitX * fitY < 0 ? -1f : 1f),
                        point);
                }

                if (f.colorize || f.monochrome)
                {
                    if (A.animaColorize == null)
                    {
                        var shader = Resources.Load<Shader>("AnimaOriginalMechanics/Colorize");

                        if (shader != null)
                        {
                            A.animaColorize = new Material(shader);
                        }
                    }

                    if (A.animaColorize != null)
                    {
                        A.animaColorize.SetVector("_Hsl", new Vector4(f.hue / 360f, f.saturation / 100f, f.lightness / 100f, 0));
                        A.animaColorize.SetVector(
                            "_Mono",
                            new Vector4(f.monoR / 255f, f.monoG / 255f, f.monoB / 255f, f.monochrome ? 1 : 0));
                        A.animaColorize.SetFloat("_Additive", f.additive ? 1 : 0);
                        WorldDraw.DrawTexture(rect, sheet.Texture, uv, 0, 0, 0, 0, tint, A.animaColorize);
                    }
                }
                else if (f.additive)
                {
                    if (A.museAlphaAdditive == null)
                    {
                        var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                        if (shader != null)
                        {
                            A.museAlphaAdditive = new Material(shader);
                        }
                    }

                    if (A.museAlphaAdditive != null)
                    {
                        WorldDraw.DrawTexture(rect, sheet.Texture, uv, 0, 0, 0, 0, tint, A.museAlphaAdditive);
                    }
                }
                else
                {
                    GUI.color = tint;
                    WorldDraw.DrawTextureWithTexCoords(rect, sheet.Texture, uv);
                    GUI.color = Color.white;
                }

                GUI.matrix = savedMatrix;
            }

            // ---------------- animation objects of a2s_ stages that stay where they were made (the laser) ----------------
            struct A2sFx
            {
                public long Key;
                public string Id;
                public Vector2 World;
                public float Z, Start, Rate;
                public int Face;
            }
            readonly A2sFx[] a2sFx = new A2sFx[8];
            int a2sFxN;

            void A2sAdd(long key, string id, Vector2 world, float z, float start, int face, float rate)
            {
                for (int i = 0; i < a2sFxN; i++)
                {
                    if (a2sFx[i].Key == key)
                    {
                        return;
                    }
                }

                float age = (A.PresentationVisualTick - start) / 60f;

                if (a2sFxN >= a2sFx.Length || age < -2f || age * rate >= A2sLen(id))
                {
                    return;
                }

                a2sFx[a2sFxN++] = new A2sFx
                {
                    Key = key,
                    Id = id,
                    World = world,
                    Z = z,
                    Start = start,
                    Rate = rate,
                    Face = face < 0 ? -1 : 1
                };
            }

            void A2sExpire()
            {
                int n = 0;

                for (int i = 0; i < a2sFxN; i++)
                {
                    var e = a2sFx[i];
                    float age = (A.PresentationVisualTick - e.Start) / 60f;

                    if (age < -2f || age * e.Rate >= A2sLen(e.Id))
                    {
                        continue;
                    }

                    a2sFx[n++] = e;
                } // age < -2: left from an earlier raid clock
                for (int i = n; i < a2sFxN; i++)
                {
                    a2sFx[i] = default(A2sFx);
                }

                a2sFxN = n;
            }

            // ---------------- SIMPLE WARNING AREA GENERATOR, the v214 A2RingBooms reading ----------------
            // one generator call: SIZE outer / inner (diameters), AUTO CREATE DISTANCE[0] dist, SCALE RANGE lo .. hi; step = the object's k-th call, t = its age
            void A2sGenerated(
                NabelObjective o,
                int gen,
                string id,
                float outer,
                float inner,
                float dist,
                float lo,
                float hi,
                int step,
                float t)
            {
                if (Event.current.type != EventType.Repaint || t < 0)
                {
                    return;
                }

                var c = RaidSimulation.Anima2Px(o.Position);
                float rad = (outer + inner) * .25f;
                int m = Mathf.Clamp(Mathf.RoundToInt(2 * Mathf.PI * rad / dist), 6, 24);

                for (int j = 0; j < m; j++)
                {
                    float th = 2 * Mathf.PI * (j + .5f * (step & 1)) / m,
                        x = c.x + rad * Mathf.Cos(th),
                        y = c.y + rad * .29f * Mathf.Sin(th);

                    if (x < RaidSimulation.Anima2RoomMinX
                        || x > RaidSimulation.Anima2RoomMaxX
                        || y < RaidSimulation.Anima2RoomMinY
                        || y > RaidSimulation.Anima2RoomMaxY)
                    {
                        continue; // MOVABLE POS ONLY
                    }

                    float s = lo + (hi - lo) * AlHash(o.Id, gen * 64 + step, j);
                    A2sClip(id, t, A.ScreenAt(RaidSimulation.AnimaFindPixelToWorld(x, y), 0), s, s);
                }
            }

            // circle_warning custom_00 T1 [CHECK TIME EX] Speed_Interval 50 [REPEAT] 30 [IMMEDIATE]: the k-th pass (Current_Size 500 + 170 (k + 1)) is
            //  StateStartTick + 1 + 3 k (server A2Fire). B1: Ring generators CubeDown/EnergeCube02_Loop_00 (NORMAL, 0.8 .. 0.9, 120) and
            //  Floor/EnergeCube02Boom_00 (NORMAL, 0.8 .. 0.9, 150); B2: Effect/Flooring2Phase_00 (BOTTOM, 0.9 .. 1.0, 200) + SHAKING 2 300. SIZE Current,
            //  Current - 170. [DESTROY WHEN PARENT DIE] [DESTROY WHEN ACTION CHANGE]: the items go with the object (drawn only while it is in custom_00).
            void A2sSafeRings(NabelObjective o, bool bottom)
            {
                for (int k = 0; k < 30; k++)
                {
                    float tk = o.StateStartTick + 1 + 3 * k, t = (A.PresentationVisualTick - tk) / 60f;

                    if (t < 0)
                    {
                        break;
                    }

                    float cur = 500f + 170f * (k + 1);

                    if (bottom)
                    {
                        A2sGenerated(o, 2, "a2s_floor", cur, cur - 170f, 200f, .9f, 1f, k, t);

                        if (t < .3f)
                        {
                            A2Shake((1L << 60) + ((long)o.Id * 4096 + (o.StateStartTick & 4095)) * 64 + k, 2, 300);
                        }
                    }
                    else
                    {
                        if (t < A2sLen("a2s_ring_cube"))
                        {
                            A2sGenerated(o, 0, "a2s_ring_cube", cur, cur - 170f, 120f, .8f, .9f, k, t);
                        }

                        if (t < A2sLen("a2s_ring_boom"))
                        {
                            A2sGenerated(o, 1, "a2s_ring_boom", cur, cur - 170f, 150f, .8f, .9f, k, t);
                        }
                    }
                }
            }
            // circle_warning's BASE ANI Box/Circle/WarningCircleThin1000_ring00.ani + ALS (02 depth -3, 03 -2, 04 -1, ring01 10001): every layer one frame of
            //  WarningFloor_Thin_Circle1000.img at IMAGE POS -600 -180, IMAGE RATE 0.4, LINEARDODGE, FLIP TYPE ALL; OBJECT SCALE o:C_Scale (3 -> 1) = the
            //  clip scale (v214 reading). 0.4 x 523 px = radius 209 at scale 1 (the damage radius 200). Layer 03 (frame 0, RGBA 0 0 0 204) adds black: nothing.
            static readonly Color32 A2sCircleRed = new Color32(200, 0, 0, 150),
                A2sCircleWhite = new Color32(
                255,
                255,
                255,
                255),
                A2sCircleWhite150 = new Color32(255, 255, 255, 150);

            void A2sSafeCircleArt(Vector2 c, float scale)
            {
                if (Event.current.type != EventType.Repaint || scale <= 0)
                {
                    return;
                }

                A.LoadSimpleWarning();
                Sheet s;

                if (!A.swSheets.TryGetValue("circle1000", out s) || s == null || s.Texture == null)
                {
                    return;
                }

                bool quarter = s.ByFrame.ContainsKey(101);
                float k = .4f * scale;
                const float cx = 600f, cy = 180f; // -IMAGE POS = the ellipse centre in the image canvas
                A.SwLayerDraw(s, quarter, cx, cy, 4, c, k, A2sCircleRed, true);      // 02: frame 4, RGBA 200 0 0 150
                A.SwLayerDraw(s, quarter, cx, cy, 1, c, k, A2sCircleWhite, true);    // 04: frame 1, no RGBA
                A.SwLayerDraw(s, quarter, cx, cy, 0, c, k, A2sCircleRed, true);      // ring00: frame 0, RGBA 200 0 0 150
                A.SwLayerDraw(s, quarter, cx, cy, 1, c, k, A2sCircleWhite150, true); // ring01: frame 1, RGBA 255 255 255 150
            }

            // ---------------- floor pass: BOTTOM parts ----------------
            void DrawAnima2AttackSafeGround()
            {
                A2sExpire();
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2AttackAnti: // antimatter 109129115 (attack_6): no OBJECT SCALE in its acts -> the cube clips at 1
                            if (o.State == 0)
                            {
                                A2Add(
                                    A2ObjKey(o, 0, 0),
                                    "a2l_r_start_bottom",
                                    o.Position,
                                    0,
                                    o.SpawnTick,
                                    face,
                                    0);                    // basic ON SET: AnimaCubeStart02_03 BOTTOM, POS TARGET 0 0 MAP 0, MY DIRECTION
                            }
                            else if (o.State == 1)
                            {
                                A2Add(
                                    A2ObjKey(o, 1, 0),
                                    "a2l_r_change",
                                    o.Position,
                                    o.StartHeight,
                                    o.StateStartTick,
                                    face,
                                    0);   // custom_00 ON SET: 02Cube_Change_00 BOTTOM, POS TARGET 0 0 TARGET 0
                            }
                            else if (o.State == 2)
                            {
                                float sc = o.Hp > 0
                                    ? o.Hp
                                    : 1f;                                                                  // custom_01 ON SET (the boss's f27 -- the hit tick): SCALE PERCENT o:scale x 100
                                A2Add(
                                    A2ObjKey(o, 2, 1),
                                    "a2_anti_bottom",
                                    o.Position,
                                    0,
                                    o.StateStartTick,
                                    face,
                                    0,
                                    sc);                            // EnergeCube02Boom_Bottom_00 BOTTOM, POS TARGET 0 0 MAP 0
                                A2Add(A2ObjKey(o, 2, 2), "a2_anti_boom", o.Position, 0, o.StateStartTick, face, 2, sc);
                            }                             // EnergeCube02Boom_00 (NORMAL), POS TARGET 0 0 MAP 0
                            break;
                        case NabelObjectiveKind.Anima2AttackBig: // bigcube 109128881 custom_01 (DUMMY ANI): LIMIT 1 pass (the update after the landing) -> AREA GENERATOR TYPE Circle,
                                                                 // BOTTOM PATH Attack_11/Effect/Flooring2Phase_00, SCALE RANGE 0.9 .. 1.0, SIZE 600 0, AUTO CREATE DISTANCE 180 90 0, DESTROY WHEN ACTION CHANGE / PARENT DIE
                            if (A2sCircleGenerator && o.State == 2)
                            {
                                A2sGenerated(
                                    o,
                                    3,
                                    "a2s_floor",
                                    600f,
                                    0f,
                                    180f,
                                    .9f,
                                    1f,
                                    0,
                                    (A.PresentationVisualTick - (o.StateStartTick + 1)) / 60f);
                            }

                            break;
                        case NabelObjectiveKind.Anima2SafeCircle: // circle_warning 109128894, [layer] [bottom]; basic and custom_00 share the BASE ANI
                                                                  // Order inside the BOTTOM layer is not in the data: the ring is drawn over the generated floors, or the first floor ring (centres at radius
                                                                  //  292, patches about 420 x 160) would cover the safe circle's only mark -- marked in the notes.
                            if (o.State == 1)
                            {
                                A2sSafeRings(o, true);
                            }

                            A2sSafeCircleArt(A.ScreenAt(o.Position, 0), o.Hp);
                            break;
                        case NabelObjectiveKind.Anima2SafeLaser: // laser_warning 109128895, [layer] [bottom]; basic / custom_00 = DUMMY ANI (its warning box: RaidDemoApp.Anima2LowB.cs)
                            if (o.State >= 2)
                            {
                                A2sClip(
                                    "a2s_laser_cube",
                                    A.PnsAge(o),
                                    A.ScreenAt(o.Position, o.StartHeight),
                                    face,
                                    1); // custom_01 / custom_02 BASE Basic/EnergeCube02_Loop_00 (LOOP), z + 70
                            }

                            if (o.State == 3)
                            {
                                A2sAdd(
                                    A2ObjKey(o, 3, 1),
                                    "a2s_laser",
                                    o.Position,
                                    o.StartHeight,
                                    o.StateStartTick,
                                    face,
                                    1f / .8f); // custom_02 ON SET: Laser/AnimaLaser_00 POS TARGET 0 0 0, MY DIRECTION, BATCH RELATIVE DELAY 0.8
                            }

                            break;
                    }
                }
            }

            // ---------------- after the actors: NORMAL parts ----------------
            void DrawAnima2AttackSafeCover()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2AttackAnti:
                            {
                                var at = A.ScreenAt(o.Position, o.StartHeight);

                                if (o.State == 0)
                                {
                                    A.AnimaClip(
                                        "a2l_r_cube",
                                        A.PnsAge(o),
                                        at,
                                        face,
                                        1);          // basic BASE attack_0/Basic/AnimaCube02_00 (LOOP), rising to z 70
                                }
                                else if (o.State == 1)
                                {
                                    A.AnimaClip(
                                        "a2_cube_loop",
                                        A.PnsAge(o),
                                        at,
                                        face,
                                        1);   // custom_00 BASE attack_0/Basic/EnergeCube02_Loop_00 (LOOP); custom_01 = DUMMY ANI
                                }

                                break;
                            }
                        case NabelObjectiveKind.Anima2AttackMini: // anticube 109129116 basic / custom_00 BASE attack_0/Basic/EnergeCube02_Loop_00; custom_01 DUMMY. The hop is the server's position / z
                            if (o.State <= 1)
                            {
                                A.AnimaClip("a2_cube_loop", A.PnsAge(o), A.ScreenAt(o.Position, o.StartHeight), face, 1);
                            }

                            break;
                        case NabelObjectiveKind.Anima2AttackBig: // basic = DUMMY ANI (only its warnings); custom_00 BASE Attack_6/Basic/EnergeCube02_Loop_00 for the 500 ms move
                            if (o.State == 1)
                            {
                                A2sClip("a2s_big_cube", A.PnsAge(o), A.ScreenAt(o.Position, o.StartHeight), face, 1);
                            }

                            break;
                        case NabelObjectiveKind.Anima2SafeCircle:
                            if (o.State == 1)
                            {
                                A2sSafeRings(o, false);
                            }

                            break;
                    }
                }

                for (int i = 0; i < a2sFxN; i++)
                {
                    var e = a2sFx[i];
                    A2sOnce(e.Id, (A.PresentationVisualTick - e.Start) / 60f, A.ScreenAt(e.World, e.Z), e.Face, 1, e.Rate);
                }
            }

            // ---------------- effects attached to the boss by the clock code ----------------
            void A2AttackSafeBoss(AttackZone clock, int code, float age, float z, int face, int st, Vector2 boss)
            {
                switch (code)
                {
                    case 118: // Cube_Attack_0
                        if (A2Due(age, 1400, .6f + 1f + .72f))
                        {
                            A2Casting(
                                A2ClockKey(st, code, 8),
                                boss,
                                face,
                                25,
                                z + 120,
                                st + 1400 * .06f,
                                1000); // f12: castingcube POS 25 0 120, ARG 1000
                        }

                        if (A2Artifact)
                        { // f7 / f10 need the artifactcube (WHICH PASSIVE 109129070, CHECKED NO > 0)
                            if (A2Due(age, 700, A.PnsLen("a2l_tp_start")))
                            {
                                A2Add(
                                    A2ClockKey(st, code, 1),
                                    "a2l_tp_start",
                                    A2Off(boss, 5 * face, 0),
                                    z + 85,
                                    st + 42,
                                    face,
                                    2);  // f7 (700): Teleport/Start/Start_00_01 POS TARGET 5 0 85, MY DIRECTION
                            }

                            if (A2Due(age, 1200, A.PnsLen("a2l_tp_end")))
                            {
                                A2Add(
                                    A2ClockKey(st, code, 2),
                                    "a2l_tp_end",
                                    A2Off(boss, 5 * face, 0),
                                    z + 85,
                                    st + 72,
                                    face,
                                    2);    // f10 (1200): after TELEPORT MAP 660 390 0, End_14_01 POS TARGET 5 0 85
                            }
                        }
                        break;
                    case 119: // Cube_Attack_1
                        if (A2Due(age, 700, .6f + 1.8f + .72f))
                        {
                            A2Casting(
                                A2ClockKey(st, code, 8),
                                boss,
                                face,
                                50,
                                z + 150,
                                st + 700 * .06f,
                                1800); // f8: castingcube POS 50 0 150, ARG 1800
                        }

                        if (A2Due(age, 2900, .15f))
                        {
                            A2Shake(A2ClockKey(st, code, 5), 5, 150);                                         // f10: SHAKING 5 150
                        }

                        break;
                    case 124: // Safe_Zone_0
                        if (A2Due(age, 240, .6f + 2.5f + .72f))
                        {
                            A2Casting(
                                A2ClockKey(st, code, 8),
                                boss,
                                face,
                                -10,
                                z + 120,
                                st + 240 * .06f,
                                2500); // f2: castingcube POS -10 0 120, ARG 2500
                        }

                        break;
                    case 125: // Safe_Zone_1
                        if (A2Artifact)
                        {
                            if (A2Due(age, 400, A.PnsLen("a2l_tp_start")))
                            {
                                A2Add(
                                    A2ClockKey(st, code, 1),
                                    "a2l_tp_start",
                                    A2Off(boss, 5 * face, 0),
                                    z + 85,
                                    st + 24,
                                    face,
                                    2); // f4 (400): Start_00_01 POS TARGET 5 0 85
                            }

                            if (A2Due(age, 900, A.PnsLen("a2l_tp_end")))
                            {
                                A2Add(
                                    A2ClockKey(st, code, 2),
                                    "a2l_tp_end",
                                    A2Off(boss, 5 * face, 0),
                                    z + 85,
                                    st + 54,
                                    face,
                                    2);     // f6 (900): End_14_01 POS TARGET 5 0 85 (after the f5 TELEPORT onto the laser)
                            }
                        }
                        if (A2Due(age, 1660, .3f) && A2sHas(NabelObjectiveKind.Anima2SafeLaser))
                        {
                            A2Shake(A2ClockKey(st, code, 5), 15, 300); // f9: SHAKING 15 300, in the trigger that needs laser_warning
                        }

                        break;
                }
            }

            bool A2sHas(NabelObjectiveKind kind)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Active && list[i].Kind == kind)
                    {
                        return true;
                    }
                }

                return false;
            }

            // ---------------- the boss body ----------------
            static string A2AttackSafeBodyId(int code)
            {
                switch (code)
                {
                    case 118:
                        return "a2s_b_a6_0";  // Cube_Attack_0: Attack_6/Attack_6_0.ani (5300 ms; f9 RGBA alpha 0 = hidden for the teleport)
                    case 119:
                        return "a2s_b_a6_1";  // Cube_Attack_1: Attack_6/Attack_6_1.ani (6250 ms)
                    case 124:
                        return "a2s_b_a11_0"; // Safe_Zone_0: Attack_11/Attack_11_0.ani (3700 ms)
                    case 125:
                        return "a2s_b_a11_1"; // Safe_Zone_1: Attack_11/Attack_11_1.ani (2380 ms; f5 alpha 0)
                }

                return null;
            }

            void A2AttackSafeBodySub(int code, float age, Vector2 pos, float s, int face)
            {
                if (code == 119)
                {
                    if (age >= .48f)
                    {
                        A.AnimaClip("a2s_b_a6_1s", age - .48f, pos, s * face, s);
                    }
                } // [SUB ANI] Attack_6_1_sub.ani 6 1: from the base ANI's f6 (480 ms)
                else if (code == 125)
                {
                    A.AnimaClip("a2s_b_a11_1s", age, pos, s * face, s);               // [SUB ANI] Attack_11_1_sub.ani 0 1
                }
            }
        }
    }
}
