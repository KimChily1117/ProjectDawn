using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 4.6 (Docs/architecture/client-skeleton-20261204.md, section 4.6): the ground band of DrawGame -- everything drawn between the backdrop and the
    //  y-sorted actor pass (room fires, doors, mark gauges, Skasa ground, imported ground objects, the Eldir / prototype / Anima 2 ground passes, the
    //  zone loop with its warnings) -- is drawn by GameObjects. The drawing code itself is unchanged: its picture calls go through WorldDraw (View/), and while
    //  GroundBandBegin ... GroundBandEnd is recording, WorldDraw hands each call (with GUI.matrix, GUI.color and the material) to the world draw pass
    //  (View/WorldDrawPass.cs) instead of IMGUI. GroundBandEnd draws the pass onto the back buffer on the spot, so everything IMGUI drew before stays under
    //  it and everything IMGUI draws after (the actors, covers, effects, HUD: later phases) lands on top -- the same order as before.
    //  Text stays IMGUI (Label): WorldDraw.BeginImgui paints the band so far first, so a label keeps its place in the order (UI phase 4.9 moves it).
    //  Switches (QA only, default OFF): --qa-ground-imgui = the band is painted by IMGUI like before phase 4.6 (A/B captures, FPS "before");
    //  --qa-ground-compare <dir> = same-frame A/B, see RaidDemoApp.GroundCompare below.
    public sealed partial class RaidDemoApp
    {
        static bool groundOffParsed, groundOff;

        static bool GroundPassOff
        {
            get
            {
                if (!groundOffParsed)
                {
                    groundOffParsed = true;
                    groundOff = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-ground-imgui") >= 0;
                }

                return groundOff;
            }
        }

        void GroundBandBegin()
        {
            if (GroundPassOff || worldView == null || worldView.GroundPass == null)
            {
                return; // first floor frame / no shader: the band is IMGUI this frame, exactly the old picture
            }

            WorldDraw.Begin(worldView.GroundPass);
        }

        void GroundBandEnd()
        {
            if (groundCmp)
            {
                GroundCompareEnd();
            }
            else
            {
                WorldDraw.End();
            }
        }

        // ---------------- --qa-ground-compare <dir> ----------------
        //  On sampled live frames the band is laid TWICE from one execution: every WorldDraw call is recorded for the pass AND painted by IMGUI into a render
        //  texture (A) that holds the IMGUI backdrop first (the pre-4.6 picture). At the end the pass is drawn onto the screen as usual (C is read back from the
        //  back buffer: the real path) and again into a second texture (B) on top of the world camera's backdrop. [GROUND_AB] logs the channel differences
        //  A-B and A-C; the first samples of every floor kind are saved as <dir>/<kind>-<key>-<n>-{imgui,view,real,diff}.png. Text labels are not painted in a
        //  sampled frame (they would go to A only). Nothing else changes.
        static string groundCompareDir;
        static bool groundCompareParsed;
        RenderTexture groundRtA, groundRtB;
        Texture2D groundReadA, groundReadB, groundReadC;
        float groundCompareNext;
        int groundCompareN, groundProbeDone;
        bool groundCmp;
        FloorPick groundCmpPick;
        RenderTexture groundCmpPrevious;
        readonly Dictionary<string, int> groundCompareSaved = new Dictionary<string, int>();
        static bool GroundCompareFull => Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-ground-compare-full") >= 0;

        static bool GroundCompareOn
        {
            get
            {
                if (!groundCompareParsed)
                {
                    groundCompareParsed = true;
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "--qa-ground-compare");

                    if (i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        groundCompareDir = Path.GetFullPath(a[i + 1]);
                        Directory.CreateDirectory(groundCompareDir);
                    }
                }

                return groundCompareDir != null;
            }
        }

        // DrawRoomFloor, after the backdrop step (GUI.matrix is still the battle view matrix, the pass is recording)
        void GroundCompareBegin(FloorPick pick)
        {
            groundCmp = false;

            if (!GroundCompareOn
                || !WorldDraw.Active
                || pick.Key == null
                || worldView == null
                || worldView.GroundPass == null
                || floorPresentedFrame != Time.frameCount)
            {
                return; // only frames the backdrop view was placed for
            }

            var shake = DawnShake();
            bool shaking = shake.sqrMagnitude > .25f;

            if (Time.unscaledTime < groundCompareNext && !(shaking && groundCompareN % 3 == 0))
            {
                return;
            }

            groundCompareNext = Time.unscaledTime + .75f;
            groundCompareN++;
            int w = Screen.width, h = Screen.height;

            if (groundRtA == null || groundRtA.width != w || groundRtA.height != h)
            {
                if (groundRtA != null)
                {
                    groundRtA.Release();
                    Destroy(groundRtA);
                    groundRtB.Release();
                    Destroy(groundRtB);
                    Destroy(groundReadA);
                    Destroy(groundReadB);
                    Destroy(groundReadC);
                }

                groundRtA = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                groundRtB = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                groundReadA = new Texture2D(w, h, TextureFormat.RGBA32, false);
                groundReadB = new Texture2D(w, h, TextureFormat.RGBA32, false);
                groundReadC = new Texture2D(w, h, TextureFormat.RGBA32, false);
            }

            if (groundProbeDone == 0)
            {
                groundProbeDone = 1;
                GroundProbeDisabledDim();
                GroundProbeSnap();
            }

            groundCmpPrevious = RenderTexture.active;
            RenderTexture.active = groundRtA;
            GL.Clear(true, true, Color.black);

            if (GroundCompareFull)
            {
                DrawFloorBackdropImgui(pick.Key); // --qa-ground-compare-full: the pre-4.5 backdrop (raw IMGUI) under the IMGUI band
            }
            else
            { // default: the backdrop view itself under the IMGUI band, so the difference is the band alone (the backdrop against IMGUI is the 4.5 check, --qa-floor-compare)
                var cam = worldView.WorldCamera.Camera;
                cam.targetTexture = groundRtA;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = groundRtA;
            }

            worldView.GroundPass.Mirror = true;
            groundCmp = true;
            groundCmpPick = pick;
        }

        // one-off: what GUI.enabled = false does to an IMGUI texture draw (measured: nothing, the pass ignores GUI.enabled)
        void GroundProbeDisabledDim()
        {
            int w = Screen.width, h = Screen.height;
            var previous = RenderTexture.active;
            var saved = GUI.matrix;
            var color = GUI.color;
            bool enabled = GUI.enabled;

            try
            {
                RenderTexture.active = groundRtA;
                GL.Clear(true, true, Color.black);
                GUI.matrix = Matrix4x4.identity;
                GUI.color = Color.white;
                GUI.enabled = false;
                GUI.DrawTexture(new Rect(0, 0, 64, 64), Texture2D.whiteTexture);
                GUI.enabled = true;
                GUI.DrawTexture(new Rect(64, 0, 64, 64), Texture2D.whiteTexture);
                groundReadA.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                var off = groundReadA.GetPixel(32, h - 32);
                var on = groundReadA.GetPixel(96, h - 32);
                Debug.Log("[GROUND_AB] disabledProbe off=" + off.r.ToString(
                    "F3",
                    CultureInfo.InvariantCulture) + " on=" + on.r.ToString(
                        "F3",
                        CultureInfo.InvariantCulture) + " (white over black; half alpha = .5)");
            }
            finally
            {
                GUI.enabled = enabled;
                GUI.color = color;
                GUI.matrix = saved;
                RenderTexture.active = previous;
            }
        }

        void GroundCompareEnd()
        {
            groundCmp = false;
            var pass = worldView.GroundPass;
            var pick = groundCmpPick;
            RenderTexture.active = groundCmpPrevious;
            int quads = pass.QuadCount;
            WorldDraw.End(); // the real draw onto the back buffer; the batches stay for the second render
            int w = Screen.width, h = Screen.height;
            var shake = DawnShake();
            bool shaking = shake.sqrMagnitude > .25f;
            var previous = RenderTexture.active;

            try
            {
                // C: the back buffer as it is right now (world camera backdrop + the pass); read before anything else is drawn to the screen
                RenderTexture.active = null;
                groundReadC.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                // B: the world camera's backdrop, then the pass camera, both into the texture
                var cam = worldView.WorldCamera.Camera;
                cam.targetTexture = groundRtB;
                cam.Render();
                cam.targetTexture = null;
                pass.Render(groundRtB);
                RenderTexture.active = groundRtA;
                groundReadA.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                RenderTexture.active = groundRtB;
                groundReadB.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = previous;
                pass.Mirror = false;
                pass.Reset();
            }

            var a = groundReadA.GetPixels32();
            var b = groundReadB.GetPixels32();
            var c = groundReadC.GetPixels32();
            // C also holds what IMGUI drew before the band (the non-Dawn vignette strip under the first 720 rows): leave those rows out of the real compare
            int skipRows = net != null && net.IsDawn
                ? 0
                : Mathf.Max(
                    0,
                    Mathf.RoundToInt(h - (h - 800 * Mathf.Min(w / 1280f, h / 800f)) * .5f - 720 * Mathf.Min(w / 1280f, h / 800f)));
            int maxB, overB, maxC, overC;
            double meanB = GroundDiff(a, b, w, 0, out maxB, out overB), meanC = GroundDiff(a, c, w, skipRows, out maxC, out overC);
            string stem0 = pick.Kind + "-" + pick.Key;
            Debug.Log("[GROUND_AB] key=" + pick.Key + " kind=" + pick.Kind + " frame=" + Time.frameCount + " size=" + w + "x" + h + " quads=" + quads + " batches=" + pass.BatchCount
             + " view: max=" + maxB + " mean=" + meanB.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overB
             + " real: max=" + maxC + " mean=" + meanC.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overC
             + " shake=" + shake.x.ToString(
                 "F1",
                 CultureInfo.InvariantCulture) + "," + shake.y.ToString(
                     "F1",
                     CultureInfo.InvariantCulture) + " zones=" + sim.Zones.Count + " scene=" + (sim.IsNabel
                         ? "nabel"
                         : "bakal") + " room=" + ViewedRoom);
            int saved;
            groundCompareSaved.TryGetValue(stem0, out saved);

            if (saved < 2 || shaking && saved < 4 || (maxB > 8 || maxC > 8) && saved < 6)
            {
                groundCompareSaved[stem0] = saved + 1;
                var diff = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var d32 = new Color32[w * h];

                for (int i = 0; i < d32.Length; i++)
                {
                    int d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Max(Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b)));
                    byte v = (byte)Mathf.Min(255, d * 16);
                    d32[i] = new Color32(v, v, v, 255);
                }

                diff.SetPixels32(d32);
                diff.Apply(false);
                string stem = Path.Combine(groundCompareDir, stem0 + "-" + saved + (shaking ? "-shake" : ""));

                try
                {
                    File.WriteAllBytes(stem + "-imgui.png", groundReadA.EncodeToPNG());
                    File.WriteAllBytes(stem + "-view.png", groundReadB.EncodeToPNG());
                    File.WriteAllBytes(stem + "-real.png", groundReadC.EncodeToPNG());
                    File.WriteAllBytes(stem + "-diff.png", diff.EncodeToPNG());
                }
                catch (IOException) { } // four clients of one run share the directory
                Destroy(diff);
            }
        }

        // rows counted from the bottom (the texture's origin) below skipBottom are left out: skipBottom = rows of the bottom strip IMGUI paints on its own
        static double GroundDiff(Color32[] a, Color32[] b, int w, int skipBottom, out int max, out int over)
        {
            max = 0;
            over = 0;
            long sum = 0;

            for (int i = skipBottom * w; i < a.Length; i++)
            {
                var p = a[i];
                var q = b[i];
                int dr = Mathf.Abs(p.r - q.r), dg = Mathf.Abs(p.g - q.g), db = Mathf.Abs(p.b - q.b);
                int d = Mathf.Max(dr, Mathf.Max(dg, db));
                sum += dr + dg + db;

                if (d > max)
                {
                    max = d;
                }

                if (d > 2)
                {
                    over++;
                }
            }

            return sum / (3.0 * Mathf.Max(1, a.Length - skipBottom * w));
        }

        // one-off: how IMGUI places a textured quad at fractional positions / scales. A 32 x 32 point-filtered texture whose texel (x, y) is the colour
        //  (8x, 8y, 128) is drawn by IMGUI and by the pass with each corner placement mode (WorldDrawPass.AddQuad snapMode) over many matrices and rects;
        //  a pixel counts as wrong when its colour differs at all (coverage and texel choice both show). [GROUND_PROBE] lines and a SUMMARY per variant.
        void GroundProbeSnap()
        {
            int w = Screen.width, h = Screen.height;
            var previous = RenderTexture.active;
            var saved = GUI.matrix;
            var color = GUI.color;
            var probe = WorldDrawPass.Create(
                worldView.transform,
                "Probe pass",
                ProjectDawn.App.AssetManager.LoadWorldShader("WorldAlpha"),
                0);

            if (probe == null)
            {
                return;
            }

            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[32 * 32];

            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    px[y * 32 + x] = new Color32((byte)(x * 8), (byte)(255 - y * 8), 128, 255); // texture row 0 = the bottom
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false);
            var shader = Resources.Load<Shader>("Shaders/AlphaAdditive");
            var mat = shader != null ? new Material(shader) : null;
            float[] scales = { 1f, .75f, 1.15f, 1.6f };
            Vector2[] offs = { new Vector2(0, 0), new Vector2(.3f, .6f), new Vector2(41.5f, 17.25f), new Vector2(.5f, .5f) };
            Rect[] rects =
            {
                new Rect(10, 10, 32, 32),
                new Rect(10.25f, 10.5f, 32, 32),
                new Rect(10.75f, 10.25f, 13.6f, 7.3f),
                new Rect(20.5f, 12.5f, 40.2f, 26.8f),
                new Rect(33.2f, 9.8f, 24.4f, 24.4f),
                new Rect(5.6f, 5.6f, 3.1f, 2.2f)
            };
            const int Variants = 4;
            int cases = 0;
            long[] wrong = new long[2 * Variants];
            int[] casesWrong = new int[2 * Variants];
            string[] names =
            {
                "gui:none",
                "gui:round",
                "gui:floorceil",
                "gui:roundSize",
                "gfx:none",
                "gfx:round",
                "gfx:floorceil",
                "gfx:roundSize"
            };

            try
            {
                foreach (float s in scales)
                {
                    foreach (var o in offs)
                    {
                        foreach (var r in rects)
                        {
                            var m = Matrix4x4.TRS(new Vector3(o.x, o.y, 0), Quaternion.identity, new Vector3(s, s, 1));
                            RenderTexture.active = groundRtA;
                            GL.Clear(true, true, Color.black);
                            GUI.matrix = m;
                            GUI.color = Color.white;
                            GUI.DrawTexture(r, tex);
                            groundReadA.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                            var ga = groundReadA.GetPixels32();
                            Color32[] gb = null;

                            if (mat != null)
                            {
                                RenderTexture.active = groundRtA;
                                GL.Clear(true, true, Color.black);
                                GUI.matrix = m;
                                Graphics.DrawTexture(r, tex, new Rect(0, 0, 1, 1), 0, 0, 0, 0, Color.white, mat);
                                groundReadA.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                                gb = groundReadA.GetPixels32();
                            }

                            string line = "";

                            for (int variant = 0; variant < 2 * Variants; variant++)
                            {
                                bool gfx = variant >= Variants;

                                if (gfx && mat == null)
                                {
                                    continue;
                                }

                                RenderTexture.active = groundRtB;
                                GL.Clear(true, true, Color.black);
                                GUI.matrix = m;
                                probe.BeginRecording();
                                probe.AddQuad(tex, r, new Rect(0, 0, 1, 1), Color.white, gfx ? mat : null, variant % Variants);
                                probe.Render(groundRtB);
                                probe.Reset();
                                probe.EndRecording();
                                RenderTexture.active = groundRtB;
                                groundReadB.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                                var pb = groundReadB.GetPixels32();
                                var refPx = gfx ? gb : ga;
                                int bad = 0;

                                for (int y = h - 180; y < h; y++)
                                {
                                    for (int x = 0; x < 180; x++)
                                    {
                                        int i = y * w + x;

                                        if (refPx[i].r != pb[i].r || refPx[i].g != pb[i].g || refPx[i].b != pb[i].b)
                                        {
                                            bad++;
                                        }
                                    }
                                }

                                wrong[variant] += bad;

                                if (bad > 0)
                                {
                                    casesWrong[variant]++;
                                }

                                line += " " + names[variant].Substring(4, Mathf.Min(3, names[variant].Length - 4)) + "=" + bad;
                            }

                            Debug.Log("[GROUND_PROBE] scale=" + s + " off=(" + o.x + "," + o.y + ") rect=(" + r.x + "," + r.y + "," + r.width + "," + r.height + ") wrongPixels gui[none round floor roundSize]/gfx:" + line);
                            cases++;
                        }
                    }
                }

                for (int v = 0; v < 2 * Variants; v++)
                {
                    Debug.Log("[GROUND_PROBE] SUMMARY " + names[v] + " cases=" + cases + " casesWithWrongPixels=" + casesWrong[v] + " wrongPixels=" + wrong[v]);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                GUI.matrix = saved;
                GUI.color = color;
                Destroy(probe.gameObject);
                Destroy(tex);

                if (mat != null)
                {
                    Destroy(mat);
                }
            }
        }
    }
}
