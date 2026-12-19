using ProjectDawn.View;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v84 [CREATE SIMPLE WARNING] from the original layers (Resources/SimpleWarning, Tools/ImportSimpleWarning.py).
    // dump: Research/nabel-patterns-20261109/simplewarning-als-dump.txt), bottom -> top:
    //   01  frame 6  RGBA 150,0,15,45    normal       full size
    //   00  frame 5  RGBA 75,3,3,140     normal       grows 0.01 -> 1
    //   02  frame 4  RGBA 166,0,0,89     LINEARDODGE  grows
    //   03  frame 0  RGBA 255,0,0,21->255 LINEARDODGE full size, fades in
    //   04  frame 1  white               LINEARDODGE  full size
    //   05  frame 0  RGBA 182,0,0,255    LINEARDODGE  grows
    //   06  frame 1  white               LINEARDODGE  grows
    //   ring00 frame 0 RGBA 255,0,0,255  LINEARDODGE  full size;  ring01 frame 1 white 0->255 LINEARDODGE full size
    //  ALS timeline 244 ms appear (growing layers hidden) -> 1220 ms grow -> 122 ms hold -> 122 ms fade.
    //  Engine mapping of [TIME]: appear stays 244 ms and the growth takes TIME - 244 ms -- measured on the original footage
    //  (nabel.mp4 5:56, fire_clear CENTER WARNING SIZE 2000 TIME 5000: growth starts 0.27 s after it appears and the width grows
    //  750 px/s at 1.78x = 4.75 s for the full size). [POST TIME] is split hold / fade like the ALS 122 / 122 (inferred).
    //  VIOLET: no original colour table found yet -> substitute matched to the footage ring 192,47,206 (user decision 2026-11-09).
    //  TYPE RING / BOX layer stacks are not in the data: RING draws the full-size ring layers at the outer and inner size,
    //  BOX uses warningfloor_thin_line frames 6 (fill) / 5 (line) with the circle's colours (see the direction doc 5.1).
    public sealed partial class RaidDemoApp
    {
        readonly Dictionary<string, Sheet> swSheets = new Dictionary<string, Sheet>();
        // PROJECT RULE: green objective markers used to be painted underneath
        // later red layers. Defer their original art (including its transform)
        // to the end of the warning pass. Never erase an independent hit area.
        struct PendingSw
        {
            public Matrix4x4 Matrix;
            public Vector2 Center;
            public float Width, Height, Grow, Appear, Fade, Gauge, Background;
            public int Kind;
            public bool Edge;
        }
        readonly List<PendingSw> swMarkers = new List<PendingSw>(16);
        readonly HashSet<(Vector2, float, float, int, Vector4, Matrix4x4)> swDrawn =
            new HashSet<(Vector2, float, float, int, Vector4, Matrix4x4)>();
        bool swCollect;

        void BeginWarningLayers()
        {
            swMarkers.Clear();
            swDrawn.Clear();
            swCollect = sim.IsNabel || (sim.InDragonBossRoom && sim.BakalDragon == DragonRules.Skasa);
        }

        bool QueueWarning(int shape, int tone, Vector2 c, float w, float h, float progress, float appear, float fade,
            bool edge, float gauge = 1f, float bg = 1f)
        {
            if (!swCollect || swArcOn || swClipOn) return false;
            // Identical per-player warnings at the same time occupy a single layer.
            // Preserve independent timers, ring edges, colors and transforms.
            var matrix = GUI.matrix;
            if (gauge == 1f && bg == 1f &&
                !swDrawn.Add((c, w, h, shape * 32 + tone * 2 + (edge ? 1 : 0), new Vector4(progress, appear, fade, 0), matrix))) return true;
            if (tone != 3) return false;
            swMarkers.Add(new PendingSw { Matrix = matrix, Center = c, Width = w, Height = h, Kind = shape,
                Grow = progress, Appear = appear, Fade = fade, Edge = edge, Gauge = gauge, Background = bg });
            return true;
        }

        void FinishWarningLayers()
        {
            swCollect = false;
            if (swMarkers.Count == 0) return;
            var saved = GUI.matrix;
            try
            {
                foreach (var m in swMarkers)
                {
                    GUI.matrix = m.Matrix;
                    if (m.Kind == 0)
                        DrawSimpleWarningCircleAt(m.Center, m.Width, m.Grow, m.Appear, m.Fade, 3, m.Edge, m.Height);
                    else if (m.Kind == 1)
                        DrawSimpleWarningCircleAlpha(m.Center, m.Width, m.Grow, m.Appear, m.Fade, 3, m.Gauge, m.Background, m.Height);
                    else
                        DrawSimpleWarningBox(m.Center, m.Width, m.Height, m.Grow, m.Appear, m.Fade, 3, m.Edge, m.Gauge, m.Background);
                }
            }
            finally { GUI.matrix = saved; swMarkers.Clear(); }
        }

        bool swLoaded;
        static readonly int[] SwCircleSizes = { 200, 500, 1000, 2000, 3000 };
        const float SwAppear = .244f;

        struct SwLayerDef
        {
            public int Frame;
            public Color32 Red, Violet, Foa;
            public bool Add, Grow;
            public float FadeFrom;
        }

        static SwLayerDef SwL(
            int frame,
            byte r,
            byte g,
            byte b,
            byte a,
            byte vr,
            byte vg,
            byte vb,
            bool add,
            bool grow,
            float fadeFrom = 1,
            long foa = -1) =>
         new SwLayerDef
         {
             Frame = frame,
             Red = new Color32(r, g, b, a),
             Violet = new Color32(vr, vg, vb, a),
             Foa = foa < 0 ? new Color32(r, g, b, a) : new Color32((byte)(foa >> 24), (byte)(foa >> 16), (byte)(foa >> 8), (byte)foa),
             Add = add,
             Grow = grow,
             FadeFrom = fadeFrom
         };
        static readonly SwLayerDef[] SwLayers ={
   SwL(6,150,0,15,45, 113,0,150,false,false,1,0x49000033L),
   SwL(5,75,3,3,140, 56,2,75,false,true,1,0x9614148CL),
   SwL(4,166,0,0,89, 125,30,134,true,true),
   SwL(0,255,0,0,255, 192,47,206,true,false,21/255f),
   SwL(1,255,255,255,255, 255,255,255,true,false),
   SwL(0,182,0,0,255, 137,34,147,true,true),
   SwL(1,255,255,255,255, 255,255,255,true,true,1,0),
   SwL(0,255,0,0,255, 192,47,206,true,false,1,0),
   SwL(1,255,255,255,255, 255,255,255,true,false,0,0),
  };

        // tone 0 Clositer_Red (source ALS values), 1 VIOLET, 2 Asrahan_White, 3 GREEN, 4 YELLOW. Only the red values are sourced; the other
        //  tones keep each layer's brightness and swap the hue (substitutes until the engine colour table is found).
        // refvideo fill (2026-12-12, Research/ergon-extreme-20261211/refvideo/REFCOMPARE.md F1-F4): tone 6 = FOA_RED (은자 에르곤 극, every
        //  [CREATE SIMPLE WARNING] there is `FOA_RED`). The engine's colour table is not in the data (미확인: the name has no definition in
        //  boxes, 4:25 circles): the same layer images, timing and growth as Clositer_Red, but (a) the growing gauge (layer 05, the solid frame)
        //  is a light red 150 20 20 at the ALS alpha 140 instead of the dark 75 3 3 -- reference: background 81 95 115 -> 127 55 63 inside the
        //  grown fill, ours was ~77 44 53, so the growth was hard to tell from the static tint; (b) no white line on the growing front (layer 06)
        //  and (c) the duplicated full-size edge pair ring00 / ring01 is left out -- the reference outline is one thin line and the fill edge
        //  shows no white ring; (d) the static fill under the gauge (layer 01) is a dark 73 0 0 at alpha 51 (9:09 boxes before their gauge:
        //  background 243 234 170 -> 209 187 125). Values packed as 0xRRGGBBAA in SwL's last argument (0 = the layer is not drawn).
        const int SwToneFoa = 6;
        // the red that tone 0 means while a boss presenter draws its warnings: 0 Clositer_Red (default), SwToneFoa (Ergon's warning pass,
        //  SwRedTone / SwRedToneEnd around it). Static: one draw thread; every other boss keeps 0.
        static int swRedTone;

        public void SwRedTone(bool foa)
        {
            swRedTone = foa ? SwToneFoa : 0;
        }

        static Color SwTone(SwLayerDef l, int tone)
        {
            if (tone == 0)
            {
                tone = swRedTone;
            }

            if (tone == 0)
            {
                return l.Red;
            }

            if (tone == SwToneFoa)
            {
                return l.Foa;
            }

            if (tone == 1)
            {
                return l.Violet;
            }

            float v = Mathf.Max(l.Red.r, Mathf.Max(l.Red.g, l.Red.b)) / 255f, a = l.Red.a / 255f;

            if (tone == 5)
            {
                return new Color(
                    v * .1f,
                    v * .08f,
                    v * .14f,
                    Mathf.Min(
                        1,
                        a * 1.4f)); // v128 Asrahan_Black (returning cubes): dark lines, white layers included, as on the source footage
            }

            if (l.Red.r == 255 && l.Red.g == 255 && l.Red.b == 255)
            {
                return new Color(1, 1, 1, a);
            }

            return tone == 2 ? new Color(v, v, v, a) : tone == 4 ? new Color(v, v * .82f, v * .12f, a) : new Color(v * .2f, v, v * .35f, a);
        }

        void LoadSimpleWarning()
        {
            if (swLoaded)
            {
                return;
            }

            swLoaded = true;
            var doc = Resources.Load<TextAsset>("SimpleWarning/manifest");

            if (doc == null)
            {
                return;
            }

            foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
            {
                swSheets[e.id.Substring(3)] = GetSheet(e.resource, e.width, e.height, e.frames);
            }
        }

        Material SwAdditive()
        {
            if (museAlphaAdditive == null)
            {
                var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");

                if (shader != null)
                {
                    museAlphaAdditive = new Material(shader);
                }
            }

            return museAlphaAdditive;
        }

        void SwBlit(Sheet s, int row, Rect rect, Color color, bool add)
        {
            var r = s.Rows;
            float w = r[row + 3], h = r[row + 4];
            var uv = new Rect(r[row + 1] / (float)s.Width, 1f - (r[row + 2] + h) / s.Height, w / s.Width, h / s.Height);

            if (swArcOn || swClipOn)
            { // v133c ARC RING: the same layer cut to the arc (SimpleWarning/ArcMasked); refvideo: cut at the MAP EDGE CLIPPING line
                if (Event.current.type != EventType.Repaint)
                {
                    return;
                }

                var m = SwArcMaterial(add);

                if (m == null)
                {
                    return;
                }

                m.SetVector("_UvRect", new Vector4(uv.x, uv.y, uv.width, uv.height));
                m.SetVector("_QuadRect", new Vector4(rect.x, rect.y, rect.width, rect.height));
                m.SetVector("_Center", swArcOn ? swArcCenter : Vector4.zero);
                m.SetVector("_Radii", swArcOn ? swArcRadii : new Vector4(1, 1, 0, 0));
                m.SetVector("_Arc", swArcOn ? swArcAngles : new Vector4(0, 7, 0, 0)); // 7 rad > the whole turn: no arc cut
                var g = GUI.matrix;
                m.SetVector("_Clip", swClipOn ? new Vector4(g.m10, g.m11, g.m13, swClipY) : new Vector4(0, 0, 0, -1e9f));
                WorldDraw.DrawTexture(rect, s.Texture, uv, 0, 0, 0, 0, color, m);
                return;
            }

            if (add)
            {
                if (Event.current.type != EventType.Repaint)
                {
                    return;
                }

                var m = SwAdditive();

                if (m == null)
                {
                    return;
                }

                WorldDraw.DrawTexture(rect, s.Texture, uv, 0, 0, 0, 0, color, m);
            }
            else
            {
                GUI.color = color;
                WorldDraw.DrawTextureWithTexCoords(rect, s.Texture, uv);
                GUI.color = Color.white;
            }
        }

        // One layer about the ellipse centre. Whole-ellipse sheets (200 / 500) have one frame; quarter sheets (1000+) have the
        // importer's mirrored copies at frame +100 / +200 / +300.
        void SwLayerDraw(Sheet s, bool quarter, float cx, float cy, int frame, Vector2 c, float k, Color color, bool add, float depth = 1)
        {
            for (int q = 0; q < (quarter ? 4 : 1); q++)
            {
                int row;

                if (!s.ByFrame.TryGetValue(frame + q * 100, out row))
                {
                    continue;
                }

                var r = s.Rows;
                var rect = new Rect(c.x + (r[row + 5] - cx) * k, c.y + (r[row + 6] - cy) * k * depth, r[row + 3] * k, r[row + 4] * k * depth);
                SwBlit(s, row, quarter ? SwSnapEdges(rect) : rect, color, add);
            }
        }

        // 2026-12-11 (Ergon p1done seam fix): the four quarters share their inner edges. The quad snap (QuadGeometry mode 3 = round origin,
        //  round size) rounds each quarter's far edge on its own, so two neighbours could overlap (a brighter 1 px cross at the centre) or
        //  leave a gap. Snap both edges in screen pixels here (round each edge; the same value for the shared edge) and hand back a rect that
        //  mode 3 keeps unchanged. Rotated GUI matrices (b / d != 0) are left as they were.
        static Rect SwSnapEdges(Rect rect)
        {
            var m = GUI.matrix;

            if (m.m01 != 0f || m.m10 != 0f || Mathf.Abs(m.m00) < 1e-6f || Mathf.Abs(m.m11) < 1e-6f)
            {
                return rect;
            }

            float x0 = Mathf.Round(m.m00 * rect.xMin + m.m03), x1 = Mathf.Round(m.m00 * rect.xMax + m.m03);
            float y0 = Mathf.Round(m.m11 * rect.yMin + m.m13), y1 = Mathf.Round(m.m11 * rect.yMax + m.m13);
            float gx0 = (x0 - m.m03) / m.m00, gx1 = (x1 - m.m03) / m.m00, gy0 = (y0 - m.m13) / m.m11, gy1 = (y1 - m.m13) / m.m11;
            return Rect.MinMaxRect(Mathf.Min(gx0, gx1), Mathf.Min(gy0, gy1), Mathf.Max(gx0, gx1), Mathf.Max(gy0, gy1));
        }

        // Sheet whose nominal diameter is the smallest one >= the wanted diameter (else the largest); returns the scale.
        bool SwPick(float diameterPx, out Sheet sheet, out bool quarter, out float cx, out float cy, out float k)
        {
            LoadSimpleWarning();
            sheet = null;
            quarter = false;
            cx = cy = k = 0;
            float bestD = 0;

            foreach (int size in SwCircleSizes)
            {
                Sheet t;
                int row;

                if (!swSheets.TryGetValue("circle" + size, out t) || t.Texture == null || !t.ByFrame.TryGetValue(1, out row))
                {
                    continue;
                }

                bool q = t.ByFrame.ContainsKey(101);
                float lw = t.Rows[row + 3], lh = t.Rows[row + 4], d = q ? lw * 2 : lw;

                if (sheet != null && bestD >= diameterPx)
                {
                    break;
                }

                sheet = t;
                quarter = q;
                bestD = d;
                cx = t.Rows[row + 5] + (q ? lw : lw * .5f);
                cy = t.Rows[row + 6] + (q ? lh : lh * .5f);
            }

            if (sheet == null)
            {
                return false;
            }

            k = diameterPx / bestD;
            return true;
        }

        static float SwFade(float age, float time, float post)
        {
            float hold = post * .5f;
            return age <= time + hold ? 1 : Mathf.Clamp01(1 - (age - time - hold) / Mathf.Max(.001f, post - hold));
        }

        // diameterPx in map px (camera space = map px). age / time / post in seconds ([TIME], [POST TIME]).
        // depth: vertical stretch of the 0.29-deep source ellipse for zones whose hit area uses another floor ratio (non-source geometry).
        void DrawSimpleWarningCircle(
            Vector2 c,
            float diameterPx,
            float age,
            float time,
            float post,
            int tone,
            bool ringOnly = false,
            float depth = 1)
        {
            if (age < 0 || age > time + post)
            {
                return;
            }

            float appear = Mathf.Min(SwAppear, time * .5f), fade = SwFade(age, time, post);
            float grow = age < appear ? 0 : Mathf.Lerp(.01f, 1, Mathf.Clamp01((age - appear) / Mathf.Max(.001f, time - appear)));
            DrawSimpleWarningCircleAt(c, diameterPx, grow, Mathf.Clamp01(age / appear), fade, tone, ringOnly, depth);
        }

        // v135 [GAUGE ALPHA] / [BG ALPHA] (percent / 100): the growing copy and the fill under the edges at those alphas, the edges as they are.
        void DrawSimpleWarningCircleAlpha(
            Vector2 c,
            float diameterPx,
            float age,
            float time,
            float post,
            int tone,
            float gaugeAlpha,
            float bgAlpha,
            float depth = 1)
        {
            if (age >= 0 && age <= time + post && QueueWarning(1, tone, c, diameterPx, depth, age, time, post, false, gaugeAlpha, bgAlpha)) return;
            if (age < 0 || age > time + post)
            {
                return;
            }

            float appear = Mathf.Min(SwAppear, time * .5f), fade = SwFade(age, time, post);
            float grow = age < appear ? 0 : Mathf.Lerp(.01f, 1, Mathf.Clamp01((age - appear) / Mathf.Max(.001f, time - appear)));
            Sheet s;
            bool quarter;
            float cx, cy, k;

            if (diameterPx < 2 || fade <= 0 || !SwPick(diameterPx, out s, out quarter, out cx, out cy, out k))
            {
                return;
            }

            foreach (var l in SwLayers)
            {
                if (l.Grow && grow <= 0)
                {
                    continue;
                }

                Color col = SwTone(l, tone);
                col.a *= Mathf.Lerp(l.FadeFrom, 1, Mathf.Clamp01(age / appear)) * fade * (l.Grow ? gaugeAlpha : l.Frame > 1 ? bgAlpha : 1f);
                SwLayerDraw(s, quarter, cx, cy, l.Frame, c, l.Grow ? k * Mathf.Max(.01f, grow) : k, col, l.Add, depth);
            }
        }

        // grow 0..1 = size of the growing copy (0 hides it), appear 0..1 = fade-in of the static ring, fade 0..1 = overall alpha.
        void DrawSimpleWarningCircleAt(
            Vector2 c,
            float diameterPx,
            float grow,
            float appear,
            float fade,
            int tone,
            bool ringOnly = false,
            float depth = 1)
        {
            if (QueueWarning(0, tone, c, diameterPx, depth, grow, appear, fade, ringOnly)) return;
            Sheet s;
            bool quarter;
            float cx, cy, k;

            if (diameterPx < 2 || fade <= 0 || !SwPick(diameterPx, out s, out quarter, out cx, out cy, out k))
            {
                return;
            }

            foreach (var l in SwLayers)
            {
                if (l.Grow && (ringOnly || grow <= 0))
                {
                    continue;
                }

                if (ringOnly && l.Frame > 1)
                {
                    continue;
                }

                Color col = SwTone(l, tone);
                col.a *= Mathf.Lerp(l.FadeFrom, 1, appear) * fade;
                SwLayerDraw(s, quarter, cx, cy, l.Frame, c, l.Grow ? k * Mathf.Max(.01f, grow) : k, col, l.Add, depth);
            }
        }

        // PROJECT RULE: a single non-additive pass matches the Skasa ring hit
        // test in map pixels. Alpha stays zero on the inside, even at full charge.
        void DrawSkasaWarningBand(Vector2 c, float age, float windup, float active)
        {
            if (Event.current.type != EventType.Repaint) return;
            float rx = SkasaDiveRules.RingMax, ry = rx * .29f;
            float inner = SkasaDiveRules.RingMin / rx;
            var m = SwArcMaterial(false);
            if (m == null)
            {
                DrawSimpleWarningRing(c, rx * 2, SkasaDiveRules.RingMin * 2, age, windup, active, 0);
                return;
            }
            float grow = Mathf.Clamp01(age / windup);
            var box = new Rect(c.x - rx - 4, c.y - ry - 4, rx * 2 + 8, ry * 2 + 8);
            m.SetVector("_UvRect", new Vector4(0, 0, 1, 1));
            m.SetVector("_QuadRect", new Vector4(box.x, box.y, box.width, box.height));
            m.SetVector("_Center", new Vector4(c.x, c.y, 0, 0));
            m.SetVector("_Radii", new Vector4(rx, ry, inner, Mathf.Lerp(inner, 1, grow)));
            m.SetVector("_Arc", new Vector4(0, 7, Mathf.Clamp01(age / .10f), 2));
            m.SetVector("_Clip", new Vector4(0, 0, 0, -1e9f));
            WorldDraw.DrawTexture(box, Texture2D.whiteTexture, new Rect(0, 0, 1, 1), 0, 0, 0, 0, Color.white, m);
        }

        // RING: both edges, and (v128, as on the source footage 22:29 of the reference) the gauge fill growing from the inner edge to
        //  the outer one over the warning time.
        // refvideo fill 2026-12-12 (Research/ergon-extreme-20261211/refvideo/REFCOMPARE.md F3): the gauge is cut to the band -- nothing inside the
        //  inner edge (ArcMasked.shader with the whole turn and the inner radius, as the ARC gauge). Before, the gauge was a whole ellipse, so a
        //  ring tinted its hole and concentric rings with staggered [TIME] (Ergon moon-stone / Shower rings, Nabel heat main 2) all looked
        //  filled at once instead of one band after another. A TYPE RING warning has no area inside its inner size; shared by every boss.
        void DrawSimpleWarningRing(Vector2 c, float outerPx, float innerPx, float age, float time, float post, int tone)
        {
            DrawSimpleWarningCircle(c, outerPx, age, time, post, tone, true);
            DrawSimpleWarningCircle(c, innerPx, age, time, post, tone, true);

            if (age < 0 || age > time + post || outerPx < 2)
            {
                return;
            }

            float appear = Mathf.Min(
                SwAppear,
                time * .5f),
                fade = SwFade(age, time, post),
                t = Mathf.Clamp01((age - appear) / Mathf.Max(.001f, time - appear));
            Sheet s;
            bool quarter;
            float cx, cy, k;

            if (!SwPick(outerPx, out s, out quarter, out cx, out cy, out k))
            {
                return;
            }

            float grow = Mathf.Lerp(Mathf.Clamp01(innerPx / outerPx), 1, t);
            int ringRow;
            // A missing mask must never turn an annulus into a solid disk.
            if (innerPx > 0 && (swArcOn || innerPx >= outerPx || !s.ByFrame.ContainsKey(1))) return;
            bool hole = s.ByFrame.TryGetValue(1, out ringRow) && innerPx > 0;

            if (hole)
            {
                float rx = outerPx * .5f, ry = rx * s.Rows[ringRow + 4] / Mathf.Max(1f, s.Rows[ringRow + 3]);
                swArcOn = true;
                swArcCenter = new Vector4(c.x, c.y, 0, 0);
                swArcAngles = new Vector4(0, 7, 0, 0); // the whole turn
                swArcRadii = new Vector4(rx, ry, Mathf.Clamp01(innerPx / outerPx), 0);
            }

            try
            {
                foreach (var l in SwLayers)
                {
                    if (!l.Grow)
                    {
                        continue;
                    }

                    Color col = SwTone(l, tone);
                    col.a *= fade;
                    SwLayerDraw(s, quarter, cx, cy, l.Frame, c, k * grow, col, l.Add);
                }
            }
            finally
            {
                if (hole)
                {
                    swArcOn = false;
                }
            }
        }
        // v133c TYPE ARC RING (SIZE outer / inner, an angle): the engine's arc shape is not in the data -- the original circle layers are
        //  cut to the arc (ArcMasked.shader): the ring edges at the outer and inner size, the gauge growing from the inner edge to the outer
        //  one over [TIME] (as RING). headingDeg / spanDeg in world degrees (x right, y up); diameters in map px.
        bool swArcOn;
        Vector4 swArcCenter, swArcRadii, swArcAngles;
        // refvideo 2026-12-12 (Research/ergon-extreme-20261211/refvideo/REFCOMPARE.md R2): [CREATE SIMPLE WARNING] [MAP EDGE CLIPPING Y POS] y --
        //  the warning is not drawn above the screen line of map y (reference 8:44, refcompare/r2-mp4-1-lines-*.png: the MP4_1 line warnings
        //  stop at one horizontal line under the shore, never over the sky). Between SwClip(screenY) and SwClipEnd() every layer goes through
        //  ArcMasked.shader with that line (screen px, y down, the y of GUI.matrix * point); the arc cut is independent of it.
        bool swClipOn;
        float swClipY;

        void SwClip(float screenY)
        {
            swClipOn = true;
            swClipY = screenY;
        }

        void SwClipEnd()
        {
            swClipOn = false;
        }
        Material swArcNormal, swArcAdd;

        Material SwArcMaterial(bool add)
        {
            if (swArcNormal == null)
            {
                var sh = Resources.Load<Shader>("SimpleWarning/ArcMasked");

                if (sh == null)
                {
                    return null;
                }

                swArcNormal = new Material(sh);
                swArcNormal.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                swArcNormal.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                swArcNormal.SetFloat("_Additive", 0);
                swArcAdd = new Material(sh);
                swArcAdd.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                swArcAdd.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                swArcAdd.SetFloat("_Additive", 1);
            }

            return add ? swArcAdd : swArcNormal;
        }

        // worldDepth: stretch the 0.29-deep sheet so the arc covers the server's sector (world units, x 56 / y WorldScreenY px); the angles
        //  are then world angles.
        void DrawSimpleWarningArc(
            Vector2 c,
            float outerPx,
            float innerPx,
            float headingDeg,
            float spanDeg,
            float age,
            float time,
            float post,
            int tone,
            bool worldDepth = true)
        {
            if (age < 0 || age > time + post || outerPx < 2)
            {
                return;
            }

            Sheet s;
            bool quarter;
            float cx, cy, k;

            if (!SwPick(outerPx, out s, out quarter, out cx, out cy, out k))
            {
                return;
            }

            int row;

            if (!s.ByFrame.TryGetValue(1, out row))
            {
                return;
            }

            float lw = s.Rows[row + 3], lh = s.Rows[row + 4], ratio = lh / Mathf.Max(1f, lw);
            float depth = worldDepth
                ? WorldScreenY / (56f * ratio)
                : 1f,
                rx = outerPx * .5f,
                ry = rx * ratio * depth,
                a0 = (headingDeg - spanDeg * .5f) * Mathf.Deg2Rad;
            swArcOn = true;
            swArcCenter = new Vector4(c.x, c.y, 0, 0);
            swArcAngles = new Vector4(a0, spanDeg * Mathf.Deg2Rad, 0, 0);
            // edges: the full-size ring layers at the outer size (kept outside the inner radius) and at the inner size
            swArcRadii = new Vector4(rx, ry, Mathf.Clamp01(innerPx / outerPx) - .02f, 0);
            DrawSimpleWarningCircle(c, outerPx, age, time, post, tone, true, depth);
            swArcRadii = new Vector4(rx, ry, 0, 0);
            DrawSimpleWarningCircle(c, innerPx, age, time, post, tone, true, depth);
            // the gauge: every growing layer, from the inner edge to the outer one
            float appear = Mathf.Min(
                SwAppear,
                time * .5f),
                fade = SwFade(age, time, post),
                t = Mathf.Clamp01((age - appear) / Mathf.Max(.001f, time - appear));
            float grow = Mathf.Lerp(Mathf.Clamp01(innerPx / outerPx), 1, t);
            swArcRadii = new Vector4(rx, ry, Mathf.Clamp01(innerPx / outerPx), 0);

            foreach (var l in SwLayers)
            {
                if (!l.Grow)
                {
                    continue;
                }

                Color col = SwTone(l, tone);
                col.a *= fade;
                SwLayerDraw(s, quarter, cx, cy, l.Frame, c, k * grow, col, l.Add, depth);
            }

            // the static fill under the gauge, between the edges
            foreach (var l in SwLayers)
            {
                if (l.Grow || l.Frame <= 1)
                {
                    continue;
                }

                Color col = SwTone(l, tone);
                col.a *= fade * Mathf.Clamp01(age / Mathf.Max(.001f, appear));
                SwLayerDraw(s, quarter, cx, cy, l.Frame, c, k, col, l.Add, depth);
            }

            swArcOn = false;
        }

        // A floor ellipse of the server's geometry (w x h screen px) as a source CIRCLE warning: the sheet stretched to h (depth) --
        //  grow 0..1 the gauge copy (0 = none). tone as SwTone.
        void DrawSimpleWarningEllipse(Vector2 c, float w, float h, float grow, int tone, float fade = 1)
        {
            Sheet s;
            bool quarter;
            float cx, cy, k;

            if (w < 2 || !SwPick(w, out s, out quarter, out cx, out cy, out k))
            {
                return;
            }

            int row;

            if (!s.ByFrame.TryGetValue(1, out row))
            {
                return;
            }

            float ratio = s.Rows[row + 4] / Mathf.Max(1f, s.Rows[row + 3]);
            DrawSimpleWarningCircleAt(c, w, grow, 1, fade, tone, false, h / Mathf.Max(1f, w * ratio));
        }

        // BOX: warningfloor_thin_line -- frame 6 fill (450 x 75) stretched over the box, frame 5 line (450 x 2) on the long edges.
        // v200: gaugeAlpha / bgAlpha = [GAUGE ALPHA] / [BG ALPHA] (percent / 100) as DrawSimpleWarningCircleAlpha: the fill (frame 6) at bgAlpha, the
        //  growing copy at gaugeAlpha, the edges as they are; defaults keep the earlier look. The two edges are drawn without an array (no allocation).
        // Moon explosions share a radius in Ergon's distance space. Keep only the
        // visible arcs of their union, so a stack of effects cannot fill the gap.
        readonly Vector2[] moonOcclusion = new Vector2[ErgonObjRules.Cap * 2];

        void DrawMoonEdge(Vector2 at, float from, float to, float strength)
        {
            if (to - from < .001f) return;
            const float r = ErgonP2ObjRules.MoonExpRadius;
            swArcOn = true;
            swArcCenter = new Vector4(at.x, at.y, 0, 0);
            swArcAngles = new Vector4(from, to - from, 0, 0);
            swArcRadii = new Vector4(r, r * ErgonRules.Rate, 0, 0);
            try { DrawSimpleWarningCircleAt(at, 2 * r, 0, 1, strength, 0, true); }
            finally { swArcOn = false; }
        }

        void DrawMoonBoundary(RaidSimulation s, int i, Vector2 at, float age)
        {
            if (Event.current.type != EventType.Repaint) return;
            float impact = s.ErgonMoonExpImpactMs(i);
            if (s.ErgonObjMs(i) > impact + 100) return;
            const float diameter = 2 * ErgonP2ObjRules.MoonExpRadius;
            const float turn = 2 * Mathf.PI;
            float x = s.ErgonObjX(i), y = s.ErgonObjY(i);
            int count = 0;
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (j == i || s.ErgonObjKind(j) != ErgonP2ObjRules.MoonExp ||
                    s.ErgonObjMs(j) > s.ErgonMoonExpImpactMs(j) + 100) continue;
                float dx = s.ErgonObjX(j) - x;
                if (Mathf.Abs(dx) >= diameter) continue;
                float dy = (y - s.ErgonObjY(j)) / ErgonRules.Rate;
                float d2 = dx * dx + dy * dy;
                if (d2 >= diameter * diameter) continue;
                if (d2 == 0) { if (j < i) return; continue; }
                float a = Mathf.Atan2(dy, dx);
                float half = Mathf.Acos(Mathf.Clamp01(Mathf.Sqrt(d2) / diameter));
                float start = Mathf.Repeat(a - half, turn), end = start + 2 * half;
                moonOcclusion[count++] = new Vector2(start, Mathf.Min(turn, end));
                if (end > turn) moonOcclusion[count++] = new Vector2(0, end - turn);
            }
            // Each disc touches only a few neighbours. Sort the reused scratch
            // ranges in place, then draw the complement of the covered angles.
            for (int k = 1; k < count; ++k)
            {
                Vector2 v = moonOcclusion[k];
                int j = k;
                while (j > 0 && moonOcclusion[j - 1].x > v.x)
                {
                    moonOcclusion[j] = moonOcclusion[j - 1];
                    --j;
                }
                moonOcclusion[j] = v;
            }
            float strength = Mathf.Lerp(.58f, 1, Mathf.InverseLerp(impact - 600, impact, age * 1000));
            float cursor = 0;
            for (int k = 0; k < count; ++k)
            {
                Vector2 range = moonOcclusion[k];
                if (cursor < range.x) DrawMoonEdge(at, cursor, range.x, strength);
                cursor = Mathf.Max(cursor, range.y);
            }
            DrawMoonEdge(at, cursor, turn, strength);
        }

        void DrawErgonFork(Vector2 at, int dir, float length, float width, float age, float time, float post)
        {
            if (age < 0 || age >= time + post) return;
            LoadSimpleWarning();
            if (!swSheets.TryGetValue("line", out var sheet) || sheet.Texture == null ||
                !sheet.ByFrame.TryGetValue(6, out int fill)) return;
            const float rad = 15f * Mathf.Deg2Rad;
            float half = width * .5f, height = length * Mathf.Sin(rad) + half + 6;
            float appear = Mathf.Min(SwAppear, time * .5f);
            float grow = Mathf.Clamp01((age - appear) / Mathf.Max(.001f,time-appear));
            var bounds = new Rect(at.x - (dir<0 ? length : 0) - half, at.y-height, length+width, 2*height);
            var oldCenter=swArcCenter; var oldRadii=swArcRadii; var oldAngles=swArcAngles; bool oldOn=swArcOn;
            try
            {
                swArcOn=true;
                swArcCenter=new Vector4(at.x,at.y,dir,half);
                swArcRadii=new Vector4(Mathf.Cos(rad),Mathf.Sin(rad),length,grow);
                swArcAngles=new Vector4(0,0,SwFade(age,time,post),1);
                SwBlit(sheet,fill,bounds,Color.white,false);
            }
            finally
            {
                swArcCenter=oldCenter; swArcRadii=oldRadii; swArcAngles=oldAngles; swArcOn=oldOn;
            }
        }

        void DrawSimpleWarningBox(
            Vector2 c,
            float widthPx,
            float heightPx,
            float age,
            float time,
            float post,
            int tone,
            bool noGauge = false,
            float gaugeAlpha = 1f,
            float bgAlpha = 1f)
        {
            if (age >= 0 && age <= time + post && QueueWarning(2, tone, c, widthPx, heightPx, age, time, post, noGauge, gaugeAlpha, bgAlpha)) return;
            LoadSimpleWarning();
            Sheet s;

            if (age < 0 || age > time + post || !swSheets.TryGetValue("line", out s) || s.Texture == null)
            {
                return;
            }

            int fill, line;

            if (!s.ByFrame.TryGetValue(6, out fill) || !s.ByFrame.TryGetValue(5, out line))
            {
                return;
            }

            float appear = Mathf.Min(SwAppear, time * .5f),
                fade = SwFade(age, time, post),
                grow = age < appear
                ? 0
                : Mathf.Clamp01((age - appear) / Mathf.Max(.001f, time - appear));
            var box = new Rect(c.x - widthPx * .5f, c.y - heightPx * .5f, widthPx, heightPx);
            SwBlit(s, fill, box, SwBoxTint(SwLayers[0], tone, fade * bgAlpha), false);

            if (grow > 0 && !noGauge)
            {
                SwBlit(
                    s,
                    fill,
                    new Rect(box.x, c.y - heightPx * grow * .5f, widthPx, heightPx * grow),
                    SwBoxTint(SwLayers[1], tone, fade * gaugeAlpha),
                    false);
            }

            SwBoxEdge(s, line, box.x, box.y, widthPx, tone, fade);
            SwBoxEdge(s, line, box.x, box.yMax, widthPx, tone, fade);
        }

        static Color SwBoxTint(SwLayerDef l, int tone, float alpha)
        {
            Color col = SwTone(l, tone);
            col.a *= alpha;
            return col;
        }

        void SwBoxEdge(Sheet s, int line, float x, float y, float widthPx, int tone, float fade)
        {
            SwBlit(s, line, new Rect(x, y - 2, widthPx, 4), SwBoxTint(SwLayers[3], tone, fade), true);
            SwBlit(s, line, new Rect(x, y - 1, widthPx, 2), SwBoxTint(SwLayers[4], tone, fade), true);
        }
    }
}
