using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // Phase 4.8 (Docs/architecture/client-skeleton-20261204.md, section 4.8): layer 4 of DrawGame -- everything drawn after the actor band and before
    //  the HUD (Eldir / prototype / Anima 2 covers, front world objects, normal waves, Berserker foreground skill effects, Bakal / Skasa / Nabel pattern
    //  effects, the Bakal prelude monsters, warnings, telegraphs, hit / parry effects, the ultimate cut-ins, Nabel's world overlays, screen flashes and
    //  fades) -- is drawn by GameObjects: the cover pass, a second ActorPass (View/ActorPass.cs) that shares the actor pass's atlas pages. Its "actors"
    //  are the layer's sections (CoverSections: Covers, Skill effects, ...), so the scene view shows the layer grouped. Recording and drawing are the
    //  4.7e ones: every WorldDraw call of the band is a PartView (SpriteRenderer), the batcher draws them in call order onto the back buffer the moment
    //  the band ends (or right before a text label / an IMGUI stretch), so the HUD and windows (4.9) stay on top and nothing lags a frame.
    //  Left to IMGUI inside the band, in their call-order place (WorldDraw.Imgui / clip groups, View/WorldDraw.cs): text labels, the Nabel coop HUD and
    //  clear-QTE bar (HUD art: phase 4.9), every GUI.BeginGroup clip (gauge fills). After the band: the Nabel radial blur (a GrabPass shader on what is drawn).
    //  Switches (QA only, default OFF): --qa-cover-imgui = the band is painted by IMGUI like before phase 4.8 (A/B captures, FPS "before");
    //  --qa-cover-compare <dir> = same-frame A/B (below).
    public sealed partial class RaidDemoApp
    {
        static bool coverOffParsed, coverOff;

        static bool CoverPassOff
        {
            get
            {
                if (!coverOffParsed)
                {
                    coverOffParsed = true;
                    coverOff = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-cover-imgui") >= 0;
                }

                return coverOff;
            }
        }

        // the section of the cover layer the next pictures belong to (no-op while the cover pass does not record)
        static ActorPass.Scope Cover(int section)
        {
            return ActorPass.Actor(ActorKind.Cover, section);
        }

        void CoverBandBegin()
        {
            if (CoverPassOff || worldView == null || worldView.CoverPass == null)
            {
                return; // no shader / QA imgui: the band is IMGUI, exactly the old picture
            }

            WorldDraw.Begin(worldView.CoverPass);

            if (WorldDraw.Active)
            {
                CoverCompareBegin();
            }
        }

        void CoverBandEnd()
        {
            if (coverCmp)
            {
                CoverCompareEnd();
            }
            else if (ReferenceEquals(WorldDraw.Current, worldView != null ? worldView.CoverPass : null)
                || WorldDraw.Holding(worldView != null ? worldView.CoverPass : null))
            {
                WorldDraw.End();
            }
        }

        // ---------------- --qa-cover-compare <dir> ----------------
        //  As --qa-actor-compare (RaidDemoApp.ActorPass.cs) for the cover band: on sampled live frames the back buffer under the band (backdrop, ground band,
        //  actors, their labels: already drawn) is read first; every WorldDraw call of the band is recorded for the pass AND painted by IMGUI into texture A.
        //  At the end the pass is drawn onto the screen as usual (C = the back buffer read right after: the real path), again into texture B (the batcher)
        //  and into D (the SpriteRenderers through the pass camera). [COVER_AB] logs A-B, A-C, A-D; [COVER_PARTS] the sections' parts; the first samples
        //  of every floor are saved as <dir>/<kind>-<key>-p<n>-<i>-f<frame>-{imgui,view,real,camera,diff}.png. Text labels and the IMGUI stretches
        //  (coop HUD, clip groups) are not painted in a sampled frame (they would reach A only). Nothing else changes.
        static string coverCompareDir;
        static bool coverCompareParsed;
        RenderTexture coverRtA, coverRtB, coverRtD;
        Texture2D coverBase, coverReadA, coverReadB, coverReadC, coverReadD;
        float coverCompareNext;
        int coverCompareN;
        bool coverCmp;
        RenderTexture coverCmpPrevious;
        readonly Dictionary<string, int> coverCompareSaved = new Dictionary<string, int>(), coverCompareWorst = new Dictionary<string, int>();

        static bool CoverCompareOn
        {
            get
            {
                if (!coverCompareParsed)
                {
                    coverCompareParsed = true;
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "--qa-cover-compare");

                    if (i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        coverCompareDir = Path.GetFullPath(a[i + 1]);
                        Directory.CreateDirectory(coverCompareDir);
                    }
                }

                return coverCompareDir != null;
            }
        }

        void CoverCompareBegin()
        {
            coverCmp = false;

            if (!CoverCompareOn)
            {
                return;
            }

            var shake = DawnShake();
            bool shaking = shake.sqrMagnitude > .25f;

            if (Time.unscaledTime < coverCompareNext && !(shaking && coverCompareN % 3 == 0))
            {
                return;
            }

            coverCompareNext = Time.unscaledTime + .75f;
            coverCompareN++;
            int w = Screen.width, h = Screen.height;

            if (coverRtA == null || coverRtA.width != w || coverRtA.height != h)
            {
                if (coverRtA != null)
                {
                    coverRtA.Release();
                    Destroy(coverRtA);
                    coverRtB.Release();
                    Destroy(coverRtB);
                    coverRtD.Release();
                    Destroy(coverRtD);
                    Destroy(coverBase);
                    Destroy(coverReadA);
                    Destroy(coverReadB);
                    Destroy(coverReadC);
                    Destroy(coverReadD);
                }

                coverRtA = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                coverRtB = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                coverRtD = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                coverBase = new Texture2D(w, h, TextureFormat.RGBA32, false);
                coverReadA = new Texture2D(w, h, TextureFormat.RGBA32, false);
                coverReadB = new Texture2D(w, h, TextureFormat.RGBA32, false);
                coverReadC = new Texture2D(w, h, TextureFormat.RGBA32, false);
                coverReadD = new Texture2D(w, h, TextureFormat.RGBA32, false);
            }

            coverCmpPrevious = RenderTexture.active;
            RenderTexture.active = null;
            coverBase.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            coverBase.Apply(false); // what is under the band
            Graphics.Blit(coverBase, coverRtA);
            RenderTexture.active = coverRtA;
            worldView.CoverPass.Mirror = true;
            coverCmp = true;
        }

        void CoverCompareEnd()
        {
            coverCmp = false;
            var pass = worldView.CoverPass;
            RenderTexture.active = coverCmpPrevious;
            int quads = pass.QuadCount, parts = pass.PartsThisFrame;
            WorldDraw.End(); // the real draw onto the back buffer; the parts stay pending for the second render
            int w = Screen.width, h = Screen.height;
            var shake = DawnShake();
            bool shaking = shake.sqrMagnitude > .25f;
            var previous = RenderTexture.active;

            try
            {
                RenderTexture.active = null;
                coverReadC.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                Graphics.Blit(coverBase, coverRtB);
                pass.Render(coverRtB);
                Graphics.Blit(coverBase, coverRtD);
                pass.RenderCamera(coverRtD);
                RenderTexture.active = coverRtA;
                coverReadA.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                RenderTexture.active = coverRtB;
                coverReadB.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                RenderTexture.active = coverRtD;
                coverReadD.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = previous;
                pass.Mirror = false;
                pass.Reset();
            }

            var a = coverReadA.GetPixels32();
            var b = coverReadB.GetPixels32();
            var c = coverReadC.GetPixels32();
            var dd = coverReadD.GetPixels32();
            int maxB, overB, maxC, overC, maxD, overD;
            double meanB = GroundDiff(a, b, w, 0, out maxB, out overB),
                meanC = GroundDiff(a, c, w, 0, out maxC, out overC),
                meanD = GroundDiff(
                a,
                dd,
                w,
                0,
                out maxD,
                out overD);
            var pick = FloorPickNow();
            string stem0 = pick.Kind + "-" + (pick.Key ?? "none");
            Debug.Log("[COVER_AB] key=" + (pick.Key
                ?? "none") + " kind=" + pick.Kind + " frame=" + Time.frameCount + " size=" + w + "x" + h + " quads=" + quads + " parts=" + parts
             + " view: max=" + maxB + " mean=" + meanB.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overB
             + " real: max=" + maxC + " mean=" + meanC.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overC
             + " camera: max=" + maxD + " mean=" + meanD.ToString("F4", CultureInfo.InvariantCulture) + " over2=" + overD
             + " shake=" + shake.x.ToString(
                 "F1",
                 CultureInfo.InvariantCulture) + "," + shake.y.ToString(
                     "F1",
                     CultureInfo.InvariantCulture) + " players=" + sim.Players.Count + " scene=" + (sim.IsNabel
                         ? "nabel"
                         : "bakal") + " room=" + ViewedRoom + " jobs=" + ActorJobsLine());
            int saved;
            coverCompareSaved.TryGetValue(stem0, out saved);
            int worst;
            coverCompareWorst.TryGetValue(stem0, out worst);
            bool busy = quads >= 40; // frames with a lot in the band are the interesting ones: keep some even when they match
            bool worse = overB > Mathf.Max(2000, worst * 3 / 2) && saved < 14;

            if (overB > worst)
            {
                coverCompareWorst[stem0] = overB;
            }

            if (saved < 2 || worse)
            {
                Debug.Log("[COVER_PARTS] key=" + (pick.Key ?? "none") + " frame=" + Time.frameCount + pass.DescribeFrame());
            }

            if (saved < 2 || shaking && saved < 4 || busy && saved < 5 || (maxB > 8 || maxC > 8) && saved < 6 || worse)
            {
                coverCompareSaved[stem0] = saved + 1;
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
                string stem = Path.Combine(
                    coverCompareDir,
                    stem0 + "-p" + (net != null
                        ? net.LocalPlayerId + 1
                        : 0) + "-" + saved + "-f" + Time.frameCount + (shaking ? "-shake" : ""));

                try
                {
                    File.WriteAllBytes(stem + "-imgui.png", coverReadA.EncodeToPNG());
                    File.WriteAllBytes(stem + "-view.png", coverReadB.EncodeToPNG());
                    File.WriteAllBytes(stem + "-real.png", coverReadC.EncodeToPNG());
                    File.WriteAllBytes(stem + "-camera.png", coverReadD.EncodeToPNG());
                    File.WriteAllBytes(stem + "-diff.png", diff.EncodeToPNG());
                }
                catch (IOException) { } // four clients of one run share the directory
                Destroy(diff);
            }
        }
    }
}
