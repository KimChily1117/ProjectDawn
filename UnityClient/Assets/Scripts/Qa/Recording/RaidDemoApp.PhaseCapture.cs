using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Only local QA. Capture the final framebuffer, including the full-screen fade, without audio or desktop content.
        bool PhaseCaptureRequested => flowAuto && ErgonRouteQa &&
            Array.IndexOf(Environment.GetCommandLineArgs(), "--local-flow") >= 0 &&
            Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-capture-entry") >= 0;

        IEnumerator RecordRaidEntry()
        {
            var wait = new WaitForEndOfFrame();
            while (!AtMatching) yield return wait;
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            int n = 0;
            double start = Time.realtimeSinceStartupAsDouble, next = start, arrival = -1;
            string dir = Path.Combine(smokeDirectory, "entry");
            Directory.CreateDirectory(dir);
            string raw = Path.Combine(dir, "game.rgb");
            if (File.Exists(raw)) yield break;
            using (var data = new FileStream(raw, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 1048576))
            using (var rows = new StreamWriter(Path.Combine(dir, "times.csv")))
            {
                rows.WriteLine("frame,seconds,raid,tick,fade,width,height");
                while (n < 1300)
                {
                    yield return wait;
                    double now = Time.realtimeSinceStartupAsDouble;
                    if (now - start > 38 || (arrival >= 0 && now - arrival > 11)) break;
                    if (now < next) continue;
                    if (AtRaid && arrival < 0) arrival = now;
                    if (tex.width != Screen.width || tex.height != Screen.height) break;
                    tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0,false);
                    byte[] bytes = tex.GetRawTextureData();
                    data.Write(bytes,0,bytes.Length);
                    rows.WriteLine(FormattableString.Invariant($"{n},{now-start:F6},{(AtRaid ? 1 : 0)},{sim?.TickIndex ?? 0},{flowFade:F4},{tex.width},{tex.height}"));
                    if (n++ % 30 == 0) rows.Flush();
                    next = Math.Max(next + 1.0/60.0,now);
                }
            }
            Destroy(tex);
            Debug.Log($"[ENTRY_CAPTURE] frames={n} arrived={arrival>=0}");
            Application.Quit(arrival >= 0 ? 0 : 1);
        }
    }
}
