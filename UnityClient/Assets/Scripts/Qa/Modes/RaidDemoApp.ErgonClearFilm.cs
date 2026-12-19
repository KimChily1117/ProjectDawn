using System;
using System.IO;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Offline only. Re-simulate recorded commands up to the handoff point.
        // From there the usual keyboard and fixed-step path owns the character.
        string trialKey;
        int trialSkip, trialStart;
        int[] trialInputs;
        bool trialPaused, trialCheck;
        int trialWarm;
        // Live offline render profiling: no per-frame logging, capture or forced frame clock.
        // Replay only command inputs. The simulation still advances through the regular frame path.
        struct ErgonFrameSample
        {
            public int frame, tick, action, step, forced;
            public float ms, read, decode, upload, updateMs, guiMs;
            public int collections;
        }
        ErgonFrameSample[] trialFrames;
        bool trialPre;
        int trialFrameCount, trialExStart, trialExpectedSlot;

        PlayerCommand ErgonProfileCommand()
        {
            if (trialExStart < 0)
            {
                if (sim.ErgonP3ExSlot == 0) return ErgonClearTrial.Input(4);
                if (sim.ErgonP3ExSlot != trialExpectedSlot)
                {
                    Debug.LogError($"Wrong EX for {trialKey}: slot {sim.ErgonP3ExSlot}");
                    Application.Quit(2);
                    return ErgonClearTrial.Input(4);
                }
                trialExStart = sim.ErgonP2Var[ErgonP3Rules.PExStart];
            }
            int step = sim.TickIndex - trialExStart;
            return ErgonClearTrial.Input((uint)step < (uint)trialInputs.Length ? trialInputs[step] : 4);
        }

        void SampleErgonPlay()
        {
            // Record the completed frame before the frame counters are cleared.
            int step = trialExStart < 0 ? -1 : sim.TickIndex-trialExStart;
            if (trialWarm++ > 0)
                trialFrames[trialFrameCount++] = new ErgonFrameSample {
                    frame=Time.frameCount-1, tick=sim.TickIndex, action=sim.ErgonAction, step=step,
                    ms=Time.unscaledDeltaTime*1000f, read=probeReadMs, decode=probeDecodeMs,
                    upload=probeUploadMs, forced=tileForced,
                    updateMs=(float)(probeUpdateTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency),
                    guiMs=(float)(probeGuiTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency),
                    collections=probeGc0 < 0 ? 0 : GC.CollectionCount(0) - probeGc0
                };
            if (trialWarm == 8) trialPaused=false;
            if (step < trialInputs.Length && trialFrameCount < trialFrames.Length &&
                sim.Mode == EncounterMode.Fighting && sim.Players[0].Hp > 0) return;
            trialPaused=true;
            using (var output = new StreamWriter(Path.Combine(smokeDirectory,"frames.csv")))
            {
                output.WriteLine("frame,tick,action,step,ms,readMs,decodeMs,uploadMs,forced,updateMs,guiMs,gc0");
                for (int n=0; n<trialFrameCount; ++n)
                {
                    var s=trialFrames[n];
                    output.WriteLine(FormattableString.Invariant($"{s.frame},{s.tick},{s.action},{s.step},{s.ms:F3},{s.read:F3},{s.decode:F3},{s.upload:F3},{s.forced},{s.updateMs:F3},{s.guiMs:F3},{s.collections}"));
                }
            }
            bool success = step>=trialInputs.Length && sim.Players[0].Hp>0;
            Debug.Log($"[ERGON_PROFILE] {trialKey} pre={trialPre} steps={step} frames={trialFrameCount} success={success} state={ErgonClearTrial.Sample(sim,4)}");
            trialFrames=null;
            Application.Quit(success ? 0 : 2);
        }

        bool BeginErgonPlay(string[] args)
        {
            int i = Array.IndexOf(args, "--qa-ergon-play");
            if (i < 0) return false;
            if (i + 3 >= args.Length || !int.TryParse(args[i + 2], out trialSkip) ||
                trialSkip < 0 || trialSkip >= ErgonClearTrial.MaxTicks)
                throw new ArgumentException("--qa-ergon-play <key> <skip ticks> <input csv>");
            trialKey = args[i + 1];
            if (!System.Text.RegularExpressions.Regex.IsMatch(trialKey, @"^[123]-(attack|normal|middle|giant|main|ex)-[0-9]{1,2}$"))
                throw new ArgumentException("Invalid case name");
            int measure = Array.IndexOf(args,"--qa-ergon-profile");
            int length = trialSkip;
            if (measure >= 0)
            {
                if (measure+1>=args.Length || !int.TryParse(args[measure+1],out length) ||
                    length<1 || length>ErgonClearTrial.MaxTicks || trialSkip!=0 ||
                    !trialKey.StartsWith("3-ex-",StringComparison.Ordinal))
                    throw new ArgumentException("Profile requires a phase 3 EX recording from step zero");
                trialPre=Array.IndexOf(args,"--qa-ergon-pre")>=0;
                trialFrames=new ErgonFrameSample[(length+600)*6];
            }
            trialInputs = new int[length];
            if (length > 0)
            {
                using var reader = File.OpenText(args[i + 3]);
                if (reader.ReadLine() != "input,tick,action,hp,x,y,ex,judge,reward,objects")
                    throw new InvalidDataException("Invalid recording");
                for (int t = 0; t < length; t++)
                    trialInputs[t] = int.Parse((reader.ReadLine() ?? "").Split(',')[0], CultureInfo.InvariantCulture);
            }
            trialCheck = Array.IndexOf(args, "--qa-ergon-play-check") >= 0;
            RestartErgonPlay(trialSkip);
            return true;
        }

        void RestartErgonPlay(int skip)
        {
            string[] parts = trialKey.Split('-');
            var next = ErgonClearTrial.Start(int.Parse(parts[0]), parts[1], int.Parse(parts[2]), trialPre);
            trialExpectedSlot = ErgonP3Rules.ExSlotFirst + int.Parse(parts[2]);
            trialExStart = trialPre ? -1 : next.TickIndex;
            trialStart = next.TickIndex;
            var input = new PlayerCommand[1];
            for (int t = 0; t < skip; t++)
            {
                input[0] = ErgonClearTrial.Input(trialInputs[t]);
                next.Tick(RaidSimulation.FixedStep, input);
            }
            if (next.Mode != EncounterMode.Fighting || next.Players[0].Hp <= 0 || next.PracticeInvulnerable)
                throw new InvalidDataException("Handoff requires a live character");
            ergonFilm = true;
            try { Begin(NetworkRole.Offline); }
            finally { ergonFilm = false; }
            if (!inGame || !sim.IsErgon) throw new InvalidOperationException("Offline entry failed");
            sim = next;
            trialPaused = true;
            trialWarm = 0;
            ResetSkillCommandInput();
            potionPressed = false;
            Debug.Log($"[ERGON_HANDOFF] {trialKey} skip={skip} state={ErgonClearTrial.Sample(sim,4)}");
        }

        void UpdateErgonPlay()
        {
            if (trialKey == null || !inGame || net.Role != NetworkRole.Offline) return;
            if (trialFrames != null) { SampleErgonPlay(); return; }
            if (trialCheck)
            {
                if (++trialWarm == 20)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(smokeDirectory, "ready.png"));
                }
                if (trialWarm == 32) trialPaused = false;
                if (trialWarm > 32 && sim.TickIndex >= trialStart + trialSkip + 60)
                {
                    Debug.Log($"[ERGON_CONTROL] {trialKey} state={ErgonClearTrial.Sample(sim,4)}");
                    trialCheck = false;
                    Application.Quit();
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.F8)) RestartErgonPlay(trialSkip);
            else if (Input.GetKeyDown(KeyCode.F10)) RestartErgonPlay(0);
            else if (Input.GetKeyDown(KeyCode.F9)) trialPaused = !trialPaused;
        }

        void DrawErgonPlay()
        {
            if (trialKey == null || !inGame || net.Role != NetworkRole.Offline) return;
            string state = trialPaused ? "READY" : "PLAY";
            var label = new GUIContent($"{state}  {trialKey}  {(sim.TickIndex-trialStart)/60f:F2}s    F9 Play/Pause    F8 Retry    F10 Restart");
            var size = GUI.skin.box.CalcSize(label);
            float center = GUI.matrix.inverse.MultiplyPoint3x4(new Vector3(Screen.width * .5f, 0, 0)).x;
            GUI.Box(new Rect(center - size.x * .5f - 10, 3, size.x + 20, size.y + 5), label);
        }

        // Offline QA only. A schedule line is "phase-kind-slot,video|check".
        // Rebuild the encounter from the input tape. Never restore positions or HP
        // from expected data. Feed the presenter a separate, read-only projection.
        IEnumerator ReplayErgonClear(string dir, string schedule)
        {
            var wait = new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var view = new RaidSimulation.ProjectionBuffer();
            var input = new PlayerCommand[1];
            var ci = CultureInfo.InvariantCulture;
            tickInterpolation = false;
            Time.captureFramerate = 30;
            int mismatches = 0;
            using (var report = new StreamWriter(Path.Combine(dir, "verified.csv")))
            {
                report.WriteLine("pattern,ticks,frames,mismatch,firstMismatch,hp,action,judge");
                foreach (string line in File.ReadLines(schedule))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] request = line.Split(',');
                    string key = request[0];
                    string[] parts = key.Split('-');
                    if (parts.Length != 3 || !System.Text.RegularExpressions.Regex.IsMatch(key, @"^[123]-(attack|normal|middle|giant|main|ex)-[0-9]{1,2}$"))
                        throw new InvalidDataException("Invalid QA case");
                    bool video = request[1] == "video";
                    string folder = Path.Combine(dir, key);
                    if (video) Directory.CreateDirectory(folder);
                    var run = ErgonClearTrial.Start(int.Parse(parts[0]), parts[1], int.Parse(parts[2]));
                    int n = 0, frames = 0, bad = 0, first = 0;
                    var rows = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(schedule), key + ".csv"));
                    if (rows.Length < 2 || rows.Length > ErgonClearTrial.MaxTicks + 1) throw new InvalidDataException("QA length");
                    if (video)
                    {
                        // Let the new camera and render bands settle before frame 0.
                        sim = view.CopyOf(run);
                        for (int warm = 0; warm < 5; warm++) { accumulator = -1f / 120f; yield return wait; }
                    }
                    for (int t = 1; t < rows.Length; ++t)
                    {
                        var e = rows[t].Split(',');
                        int code = int.Parse(e[0], ci);
                        input[0] = ErgonClearTrial.Input(code);
                        run.Tick(RaidSimulation.FixedStep, input);
                        var p = run.Players[0];
                        var pos = RaidSimulation.ErgonPx(p.Position);
                        if (run.PracticeInvulnerable || run.TickIndex != int.Parse(e[1], ci) ||
                            run.ErgonAction != int.Parse(e[2], ci) || Math.Abs(p.Hp - float.Parse(e[3], ci)) > .01f ||
                            Math.Abs(pos.x - float.Parse(e[4], ci)) > .1f || Math.Abs(pos.y - float.Parse(e[5], ci)) > .1f ||
                            run.ErgonP3ExGauge != int.Parse(e[6], ci) || run.ErgonP2Var[ErgonP3Rules.PJudgeLast] != int.Parse(e[7], ci) ||
                            run.ErgonRewardTicks(0) != int.Parse(e[8], ci) || run.ErgonObjLiveCount() != int.Parse(e[9], ci))
                        {
                            if (++bad == 1)
                            {
                                first = t;
                                Debug.LogWarning($"[CLEAR_DIFF] {key} step={t} expected={rows[t]} actual={ErgonClearTrial.Sample(run,code)}");
                            }
                        }
                        n++;
                        if (!video || (t % 2 != 0 && t + 1 < rows.Length)) continue;
                        sim = view.CopyOf(run);
                        accumulator = -1f / 120f;
                        yield return wait;
                        tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                        File.WriteAllBytes(Path.Combine(folder, $"{frames++:D5}.jpg"), tex.EncodeToJPG(92));
                    }
                    mismatches += bad;
                    report.WriteLine(FormattableString.Invariant($"{key},{n},{frames},{bad},{first},{run.Players[0].Hp:F3},{run.ErgonAction},{run.ErgonP2Var[ErgonP3Rules.PJudgeLast]}"));
                    report.Flush();
                    Debug.Log($"[CLEAR_REPLAY] {key} ticks={n} frames={frames} differences={bad}");
                    accumulator = -1f / 120f;
                    yield return wait;
                }
            }
            Destroy(tex);
            Application.Quit(mismatches == 0 ? 0 : 2);
        }
    }
}
