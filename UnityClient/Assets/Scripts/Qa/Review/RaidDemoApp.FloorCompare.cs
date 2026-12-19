using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 4.5 verification switch (QA only, default OFF): --qa-floor-compare <dir>
    //  On live raid frames that show the GameObject backdrop, lay the SAME dungeon map layers a second time with IMGUI into a render texture (the
    //  pre-phase-4.5 draw, DrawFloorBackdropImgui) and render the world camera into another one, then compare the two pixel by pixel:
    //  [FLOOR_AB] key kind frame size max/mean channel difference, count of pixels off by more than 2, shake, and the camera matrix check
    //  [FLOOR_MATRIX] (computed BattleViewMatrix vs the real GUI.matrix at DrawRoomFloor). The first samples of every key are saved as <dir>/<key>-<n>-{imgui,view,diff}.png.
    //  Nothing here changes what is drawn to the screen.
    public sealed partial class RaidDemoApp
    {
        static string floorCompareDir;
        static bool floorCompareParsed;
        RenderTexture floorRtImgui, floorRtView;
        Texture2D floorReadA, floorReadB;
        float floorCompareNext;
        int floorCompareN, floorMatrixLogged;
        readonly Dictionary<string, int> floorCompareSaved = new Dictionary<string, int>();

        static bool FloorCompareOn
        {
            get
            {
                if (!floorCompareParsed)
                {
                    floorCompareParsed = true;
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "--qa-floor-compare");

                    if (i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        floorCompareDir = Path.GetFullPath(a[i + 1]);
                        Directory.CreateDirectory(floorCompareDir);
                    }
                }

                return floorCompareDir != null;
            }
        }

        // called from DrawRoomFloor after FloorBackdrop on a Repaint, with GUI.matrix still the battle view matrix
        void FloorCompareStep(FloorPick pick)
        {
            if (!FloorCompareOn
                || Event.current.type != EventType.Repaint
                || pick.Key == null
                || worldView == null
                || floorPresentedFrame != Time.frameCount)
            {
                return; // only frames the view was placed for
            }

            var real = GUI.matrix;
            var mine = BattleViewMatrix();
            float md = 0;

            for (int i = 0; i < 16; i++)
            {
                md = Mathf.Max(md, Mathf.Abs(real[i] - mine[i]));
            }

            if (md > 1e-3f && floorMatrixLogged++ < 40)
            {
                Debug.Log("[FLOOR_MATRIX] maxdiff=" + md.ToString(
                    "G6",
                    CultureInfo.InvariantCulture) + " key=" + pick.Key + " kind=" + pick.Kind + " frame=" + Time.frameCount);
            }

            var shake = DawnShake();
            bool shaking = shake.sqrMagnitude > .25f;

            if (Time.unscaledTime < floorCompareNext && !(shaking && floorCompareN % 3 == 0))
            {
                return;
            }

            floorCompareNext = Time.unscaledTime + .75f;
            floorCompareN++;
            int w = Screen.width, h = Screen.height;

            if (floorRtImgui == null || floorRtImgui.width != w || floorRtImgui.height != h)
            {
                if (floorRtImgui != null)
                {
                    floorRtImgui.Release();
                    Destroy(floorRtImgui);
                    floorRtView.Release();
                    Destroy(floorRtView);
                    Destroy(floorReadA);
                    Destroy(floorReadB);
                }

                floorRtImgui = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                floorRtView = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                floorReadA = new Texture2D(w, h, TextureFormat.RGBA32, false);
                floorReadB = new Texture2D(w, h, TextureFormat.RGBA32, false);
            }

            var previous = RenderTexture.active;

            try
            {
                RenderTexture.active = floorRtImgui;
                GL.Clear(true, true, Color.black);
                DrawFloorBackdropImgui(pick.Key);
                RenderTexture.active = previous;
                var cam = worldView.WorldCamera.Camera;
                cam.targetTexture = floorRtView;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = floorRtImgui;
                floorReadA.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                RenderTexture.active = floorRtView;
                floorReadB.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = previous;
            }

            var a = floorReadA.GetPixels32();
            var b = floorReadB.GetPixels32();
            int max = 0, over = 0, flipOver = 0;
            long sum = 0;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = a[y * w + x];
                    var q = b[y * w + x];
                    int d = Mathf.Max(Mathf.Abs(p.r - q.r), Mathf.Max(Mathf.Abs(p.g - q.g), Mathf.Abs(p.b - q.b)));
                    sum += Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b);

                    if (d > max)
                    {
                        max = d;
                    }

                    if (d > 2)
                    {
                        over++;
                    }
                }
            }

            double mean = sum / (3.0 * w * h);

            if (over > w * h / 50)
            { // diagnose an upside-down render texture
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        var p = a[y * w + x];
                        var q = b[(h - 1 - y) * w + x];

                        if (Mathf.Max(Mathf.Abs(p.r - q.r), Mathf.Max(Mathf.Abs(p.g - q.g), Mathf.Abs(p.b - q.b))) > 2)
                        {
                            flipOver++;
                        }
                    }
                }
            }

            Debug.Log("[FLOOR_AB] key=" + pick.Key + " kind=" + pick.Kind + " frame=" + Time.frameCount + " size=" + w + "x" + h + " max=" + max + " mean=" + mean.ToString(
                "F4",
                CultureInfo.InvariantCulture) + " over2=" + over + " flipOver2=" + flipOver
             + " shake=" + shake.x.ToString(
                 "F1",
                 CultureInfo.InvariantCulture) + "," + shake.y.ToString(
                     "F1",
                     CultureInfo.InvariantCulture) + " matrixDiff=" + md.ToString(
                         "G3",
                         CultureInfo.InvariantCulture) + " m=" + real.m00.ToString(
                             "G6",
                             CultureInfo.InvariantCulture) + "," + real.m03.ToString(
                                 "G6",
                                 CultureInfo.InvariantCulture) + "," + real.m13.ToString(
                                     "G6",
                                     CultureInfo.InvariantCulture) + " view=" + worldView.Background.LayerCount);
            int saved;
            floorCompareSaved.TryGetValue(pick.Key, out saved);

            if (saved < 2 || shaking && saved < 4 || max > 8 && saved < 6)
            {
                floorCompareSaved[pick.Key] = saved + 1;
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
                string stem = Path.Combine(floorCompareDir, pick.Key + "-" + saved + (shaking ? "-shake" : ""));

                try
                {
                    File.WriteAllBytes(stem + "-imgui.png", floorReadA.EncodeToPNG());
                    File.WriteAllBytes(stem + "-view.png", floorReadB.EncodeToPNG());
                    File.WriteAllBytes(stem + "-diff.png", diff.EncodeToPNG());
                }
                catch (IOException) { } // four clients of one run share the directory: a file another client is writing is skipped
                Destroy(diff);
            }
        }
    }
}
