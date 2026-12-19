using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // v162 measurement (user 2026-11-12: "프레임 정지 분석 ... 리소스 파일 읽기 / 이미지 디코딩 / Texture2D 생성·업로드 / GC / 기타를 구분"):
    // every frame's length is kept while a raid is on screen, and a frame longer than 50 ms is logged with what the main thread
    // spent inside it: atlas file read, PNG decode, texture upload, Update, OnGUI, and whether a garbage collection ran.
    // What is left over (frame - update - gui) is rendering / presentation / anything outside the scripts.
    //   [HITCH] ...        one line per long frame
    //   [FRAME_STATS] ...  mean / P95 / P99 / max per phase, written when a raid ends or the game closes
    public sealed partial class RaidDemoApp
    {
        static float probeReadMs, probeDecodeMs, probeUploadMs;
        static int probeAtlases;
        static string probeFirst, probeStack;
        long probeUpdateTicks, probeGuiTicks;
        internal static readonly bool FrameCosts = Array.IndexOf(Environment.GetCommandLineArgs(), "--frame-costs") >= 0;
        static readonly bool LegacyFrameGui = Array.IndexOf(Environment.GetCommandLineArgs(), "--legacy-frame-gui") >= 0;
        long groundTicks, actorTicks, coverTicks, hudTicks;
        long guiSamples, guiTotal, guiPeak;

        static void FinishBand(ref long start, ref long total)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            total += now - start;
            start = now;
        }

        void SampleFrameGui()
        {
            double scale = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            guiSamples++;
            guiTotal += probeGuiTicks;
            guiPeak = Math.Max(guiPeak, probeGuiTicks);
            if (probeGuiTicks * scale < 12.0) return;
            long rest = probeGuiTicks - groundTicks - actorTicks - coverTicks - hudTicks;
            Debug.Log(FormattableString.Invariant($"[GUI_SLOW] tick={sim?.TickIndex ?? -1} ms={probeGuiTicks * scale:F2} ground={groundTicks * scale:F2} actors={actorTicks * scale:F2} cover={coverTicks * scale:F2} hud={hudTicks * scale:F2} other={rest * scale:F2}"));
        }
        int probeGc0 = -1, probeGc1, probeGc2, probeHitches;
        readonly List<float> probeRaid = new List<float>(), probeLoading = new List<float>(), probeTown = new List<float>();
        int probeTownHitches; // 2026-11-21 town / matching frames too
        float probeRaidRead, probeRaidDecode, probeRaidUpload;
        int probeRaidAtlases, probeRaidGc;

        // Called at the start of Update: Time.unscaledDeltaTime is the frame that just ended, the accumulators were filled inside it.
        static readonly bool gpuTrace = Array.IndexOf(Environment.GetCommandLineArgs(), "--gpu-trace") >= 0;
        readonly FrameTiming[] lastTiming = gpuTrace ? new FrameTiming[1] : null;
        readonly List<FrameTiming> measuredTimings = gpuTrace ? new List<FrameTiming>(4096) : null;
        ulong previousTiming;
        int captureCalls, busyUploads, uploadFrames;
        double uploadWorst;

        // PROJECT RULE: timings arrive asynchronously. Keep their distribution separate
        // from the previous Update's hitch log; never attribute them to that simulation tick.
        void CaptureRaidTiming()
        {
            if (probeUploadMs > 0f)
            {
                uploadFrames++;
                if (probeUploadMs >= 8f) busyUploads++;
                uploadWorst = Math.Max(uploadWorst, probeUploadMs);
            }
            FrameTimingManager.CaptureFrameTimings();
            if (++captureCalls <= 5 || FrameTimingManager.GetLatestTimings(1, lastTiming) == 0) return;
            var timing = lastTiming[0];
            if (timing.cpuFrameTime <= 0 || (timing.frameStartTimestamp != 0 && timing.frameStartTimestamp <= previousTiming)) return;
            previousTiming = timing.frameStartTimestamp;
            if (measuredTimings.Count < 65536) measuredTimings.Add(timing);
        }

        void ReportRaidTiming()
        {
            if (captureCalls > 60)
            {
                Debug.Log(FormattableString.Invariant($"[RAID_GPU] legacy={legacyStream} enabled={FrameTimingManager.IsFeatureEnabled()} calls={captureCalls} samples={measuredTimings.Count} uploadFrames={uploadFrames} upload8={busyUploads} uploadMaxMs={uploadWorst:F3}"));
                void Summarize(string key, Func<FrameTiming,double> select)
                {
                    var values = new List<double>(measuredTimings.Count);
                    double sum = 0;
                    int above = 0, positive = 0;
                    foreach (var frame in measuredTimings)
                    {
                        double ms = select(frame);
                        if (double.IsNaN(ms) || double.IsInfinity(ms) || ms < 0) continue;
                        values.Add(ms);
                        sum += ms;
                        if (ms >= 8) above++;
                        if (ms > 0) positive++;
                    }
                    int n = values.Count;
                    if (n == 0) return;
                    values.Sort();
                    Debug.Log(FormattableString.Invariant($"[RAID_TIME] metric={key} n={n} positive={positive} meanMs={sum/n:F4} p95Ms={values[(int)Math.Ceiling(.95*n)-1]:F4} p99Ms={values[(int)Math.Ceiling(.99*n)-1]:F4} maxMs={values[n-1]:F4} over8={above}"));
                }
                Summarize("gpu", t => t.gpuFrameTime);
                Summarize("present", t => t.cpuMainThreadPresentWaitTime);
                Summarize("render", t => t.cpuRenderThreadFrameTime);
            }
            captureCalls = busyUploads = uploadFrames = 0;
            previousTiming = 0;
            uploadWorst = 0;
            measuredTimings.Clear();
        }

        void ProbeFrame()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            bool raid = atlasLoadCombat, loading = AtLoading;

            if (probeGc0 >= 0 && (raid || loading))
            {
                (raid ? probeRaid : probeLoading).Add(ms);

                if (raid)
                {
                    if (gpuTrace) CaptureRaidTiming();
                    if (FrameCosts) SampleFrameGui();
                    probeRaidRead += probeReadMs;
                    probeRaidDecode += probeDecodeMs;
                    probeRaidUpload += probeUploadMs;
                    probeRaidAtlases += probeAtlases;
                    probeRaidGc += gc0 - probeGc0;
                }

                if (ms > 50f && raid && probeHitches < 400)
                {
                    probeHitches++;
                    double update = probeUpdateTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency,
                        gui = probeGuiTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    Debug.Log(FormattableString.Invariant($"[HITCH] ms={ms:F0} updateMs={update:F0} guiMs={gui:F0} otherMs={Math.Max(0, ms - update - gui):F0} atlases={probeAtlases} readMs={probeReadMs:F0} decodeMs={probeDecodeMs:F0} uploadMs={probeUploadMs:F0} gc={gc0 - probeGc0}/{gc1 - probeGc1}/{gc2 - probeGc2} heapMB={GC.GetTotalMemory(false) >> 20} scene={(sim != null && sim.NabelCorridor ? "mobroom" : "boss")} tick={(sim != null ? sim.TickIndex : 0)} first={probeFirst ?? "-"}")
                        // 2026-12-01 nabel-stutter: context for the stalls outside the scripts (the user's own log has 100 / 200 ms ones: otherMs)
                        + FormattableString.Invariant($" prevUploadMs={probePrevUploadMs:F0} asyncReads={atlasReadingJobs.Count} held={atlasHeld.Count} poolMB={atlasPoolBytes >> 20} inflightMB={atlasInflightBytes >> 20} stage={atlasStage} focus={(Application.isFocused ? 1 : 0)} full={Screen.fullScreenMode} frame={Time.frameCount}"));

                    if (probeStack != null)
                    {
                        Debug.Log("[HITCH_STACK] " + probeStack);
                    }
                }
            }

            // 2026-11-21: town / matching frames (background read-ahead runs there): stats + frames slower than 144 fps' 6.9 ms x 3
            bool town = !raid
                && !loading
                && flowMode
                && (AtTown || AtMatching || AtLoginScreen || AtCharacters); // menu screens count as town (read-ahead runs there too)
            if (probeGc0 >= 0 && town)
            {
                if (probeTown.Count < 200000)
                {
                    probeTown.Add(ms);
                }

                if (ms > 20f && probeTownHitches < 400)
                {
                    probeTownHitches++;
                    double update = probeUpdateTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency,
                        gui = probeGuiTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    Debug.Log(FormattableString.Invariant($"[HITCH_TOWN] ms={ms:F0} stage={FlowStageName} updateMs={update:F0} guiMs={gui:F0} atlases={probeAtlases} decodeMs={probeDecodeMs:F0} uploadMs={probeUploadMs:F0} gc={gc0 - probeGc0}/{gc1 - probeGc1}/{gc2 - probeGc2} heapMB={GC.GetTotalMemory(false) >> 20} poolMB={atlasPoolBytes >> 20} inflightMB={atlasInflightBytes >> 20} first={probeFirst ?? "-"}"));
                }
            }

            if (probeGc0 >= 0)
            {
                CampProbeFrame(ms, raid);
            }

            if (probeGc0 >= 0)
            {
                StutterProbeFrame(ms, gc0 - probeGc0);
            }

            probePrevUploadMs = probePrevUploadMs * .5f + probeUploadMs; // uploads of the last frames (the render thread finishes them later)
            probeGc0 = gc0;
            probeGc1 = gc1;
            probeGc2 = gc2;
            probeUpdateTicks = probeGuiTicks = 0;
            groundTicks = actorTicks = coverTicks = hudTicks = 0;
            probeReadMs = probeDecodeMs = probeUploadMs = 0;
            probeAtlases = 0;
            probeFirst = null;
            probeStack = null;
        }
        static float probePrevUploadMs;
        // 2026-12-06 no-loading entry Phase B: the non-combat start area (Nabel base camp, Bakal prelude) is where the art the entry no
        //  longer waits for streams in. One [CAMP_FRAMES] line when the party leaves it: frame time and main-thread work (Update + OnGUI,
        //  what a 60 fps capped QA client still shows) against the 144 fps floor (6.94 ms), sync atlas loads, upload / decode ms.
        int campFrames, campFrameOver, campWorkOver, campSync;
        float campMs, campMax, campWorkMax, campUpload, campDecode, campBegan = -1;

        void CampProbeFrame(float ms, bool raid)
        {
            bool camp = raid
                && sim != null
                && (sim.NabelInCamp || sim.BakalPrelude)
                && net != null
                && net.IsDawn
                && net.Dawn != null
                && net.Dawn.ConfirmedTick > 0;

            if (camp)
            {
                float work = (float)((probeUpdateTicks + probeGuiTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);

                if (campFrames == 0)
                {
                    campBegan = Time.realtimeSinceStartup;
                }

                campFrames++;
                campMs += ms;

                if (ms > campMax)
                {
                    campMax = ms;
                }

                if (ms > 1000f / 144f)
                {
                    campFrameOver++;
                }

                if (work > campWorkMax)
                {
                    campWorkMax = work;
                }

                if (work > 1000f / 144f)
                {
                    campWorkOver++;
                }

                campUpload += probeUploadMs;
                campDecode += probeDecodeMs;
                campSync += probeAtlases;
                return;
            }

            if (campFrames == 0)
            {
                return;
            }

            Debug.Log(FormattableString.Invariant($"[CAMP_FRAMES] seconds={Time.realtimeSinceStartup - campBegan:F1} frames={campFrames} meanMs={campMs / campFrames:F2} maxMs={campMax:F0} framesOver144={campFrameOver} ({100f * campFrameOver / campFrames:F1}%) workMaxMs={campWorkMax:F1} workOver144={campWorkOver} ({100f * campWorkOver / campFrames:F1}%) syncAtlases={campSync} decodeMs={campDecode:F0} uploadMs={campUpload:F0} seamless={SeamlessEntry} {AtlasPoolStatus()}"));
            campFrames = campFrameOver = campWorkOver = campSync = 0;
            campMs = campMax = campWorkMax = campUpload = campDecode = 0;
        }
        // 2026-12-01 nabel-stutter (user: "나벨에서 버벅 거리는 느낌 ... sync가 안맞는 느낌"), switch --stutter-probe (default off):
        //  one [STUTTER] line for every 5 s of a running raid, so smoothness can be compared between raids / stages / builds:
        //   frame time      p50 / p95 / p99 / max and the frames over 25 / 50 / 100 ms, garbage collections
        //   displayStep     how many simulation ticks the DISPLAYED state advanced between two frames (1 = even; 2+ = ticks never
        //                   shown: skippedTicks; back = the display tick went backwards)
        //   confirmStep     the tick step between two CONFIRMED states that reached the screen and the longest wait for one --
        //                   everything drawn straight from the confirmed state moves in these steps
        //   lead            displayed tick - confirmed tick (how old the confirmed state is)
        //   + in the window: position corrections, refused inputs / proposals, level-change sends, atlases decoded in the fight
        static readonly bool stutterProbe = Array.IndexOf(Environment.GetCommandLineArgs(), "--stutter-probe") >= 0;
        readonly List<float> stFrames = new List<float>();
        readonly int[] stDisplayStep = new int[5], stConfirmStep = new int[6];
        float stWindowAt = -1, stConfirmAt, stConfirmGapMax;
        int stLastDisplay = -1,
            stLastConfirmed,
            stBack,
            stSkipped,
            stLeadMax,
            stLeadN,
            stOver25,
            stOver50,
            stOver100,
            stGc,
            stCorr0,
            stRej0,
            stLvl0,
            stSync0,
            stLate0;
        long stLeadSum;

        void StutterProbeFrame(float ms, int gc)
        {
            if (!stutterProbe)
            {
                return;
            }

            bool live = atlasLoadCombat
                && net != null
                && net.IsDawn
                && net.Dawn != null
                && net.Dawn.ConfirmedTick > 0
                && sim.Mode == EncounterMode.Fighting;

            if (!live)
            {
                stLastDisplay = -1;
                return;
            }

            float now = Time.unscaledTime;
            int display = sim.TickIndex, confirmed = net.Dawn.ConfirmedTick;

            if (stWindowAt < 0)
            {
                stWindowAt = now;
                stCorr0 = net.Dawn.Corrections;
                stRej0 = net.Dawn.Rejections;
                stLvl0 = net.Dawn.LevelChangeSends;
                stSync0 = atlasLoadsCombat;
                stLate0 = atlasPoolLate;
            }

            stFrames.Add(ms);

            if (ms > 25f)
            {
                stOver25++;
            }

            if (ms > 50f)
            {
                stOver50++;
            }

            if (ms > 100f)
            {
                stOver100++;
            }

            stGc += gc;

            if (stLastDisplay >= 0)
            {
                int d = display - stLastDisplay, c = confirmed - stLastConfirmed, lead = display - confirmed;

                if (d < 0)
                {
                    stBack++;
                }
                else
                {
                    stDisplayStep[Mathf.Min(d, 4)]++;

                    if (d > 1)
                    {
                        stSkipped += d - 1;
                    }
                }

                if (c > 0)
                {
                    stConfirmStep[Mathf.Min(c, 5)]++;
                    stConfirmGapMax = Mathf.Max(stConfirmGapMax, (now - stConfirmAt) * 1000f);
                    stConfirmAt = now;
                }

                stLeadSum += lead;
                stLeadN++;

                if (lead > stLeadMax)
                {
                    stLeadMax = lead;
                }
            }
            else
            {
                stConfirmAt = now;
            }

            stLastDisplay = display;
            stLastConfirmed = confirmed;

            if (now - stWindowAt < 5f)
            {
                return;
            }

            stFrames.Sort();
            int n = stFrames.Count;
            Func<double, float> q = p => stFrames[Mathf.Clamp((int)Math.Ceiling(p * n) - 1, 0, n - 1)];
            Debug.Log(FormattableString.Invariant($"[STUTTER] raid={(sim.IsTraining ? "training" : sim.IsErgon ? "ergon" : sim.IsNabel ? "nabel" : "bakal")} stage={atlasStage} scene={(sim.NabelCorridor ? "mobroom" : "boss")} tick={display} frames={n} p50Ms={q(.5):F2} p95Ms={q(.95):F2} p99Ms={q(.99):F2} maxMs={stFrames[n - 1]:F0} over25={stOver25} over50={stOver50} over100={stOver100} gc={stGc}")
                + FormattableString.Invariant($" displayStep1/2/3/4+={stDisplayStep[1]}/{stDisplayStep[2]}/{stDisplayStep[3]}/{stDisplayStep[4]} back={stBack} skippedTicks={stSkipped} confirmStep1/2/3/4/5+={stConfirmStep[1]}/{stConfirmStep[2]}/{stConfirmStep[3]}/{stConfirmStep[4]}/{stConfirmStep[5]} confirmGapMaxMs={stConfirmGapMax:F0} leadMean={(stLeadN > 0 ? stLeadSum / (double)stLeadN : 0):F2} leadMax={stLeadMax}")
                + FormattableString.Invariant($" corrections={net.Dawn.Corrections - stCorr0} rejections={net.Dawn.Rejections - stRej0} levelSends={net.Dawn.LevelChangeSends - stLvl0} idleSendMs={net.Dawn.IdleSendMs:F0} syncAtlases={atlasLoadsCombat - stSync0} late={atlasPoolLate - stLate0} poolMB={atlasPoolBytes >> 20} objectives={sim.NabelObjectives.Count} zones={sim.Zones.Count}"));
            stFrames.Clear();
            Array.Clear(stDisplayStep, 0, stDisplayStep.Length);
            Array.Clear(stConfirmStep, 0, stConfirmStep.Length);
            stWindowAt = -1;
            stBack = stSkipped = stLeadMax = stLeadN = stOver25 = stOver50 = stOver100 = stGc = 0;
            stLeadSum = 0;
            stConfirmGapMax = 0;
        }

        static string ProbeLine(string phase, List<float> v)
        {
            if (v.Count == 0)
            {
                return "[FRAME_STATS] phase=" + phase + " frames=0";
            }

            var s = new List<float>(v);
            s.Sort();
            double sum = 0;
            int over50 = 0, over100 = 0, over250 = 0;

            foreach (var x in s)
            {
                sum += x;

                if (x > 50)
                {
                    over50++;
                }

                if (x > 100)
                {
                    over100++;
                }

                if (x > 250)
                {
                    over250++;
                }
            }

            Func<double, float> q = p => s[Math.Min(s.Count - 1, Math.Max(0, (int)Math.Ceiling(p * s.Count) - 1))];
            return FormattableString.Invariant($"[FRAME_STATS] phase={phase} frames={s.Count} seconds={sum / 1000:F1} meanMs={sum / s.Count:F2} p95Ms={q(.95):F1} p99Ms={q(.99):F1} maxMs={s[s.Count - 1]:F0} over50={over50} over100={over100} over250={over250}");
        }

        static string Under(List<float> v, float limitMs)
        {
            int n = 0;

            foreach (var x in v)
            {
                if (x > limitMs)
                {
                    n++;
                }
            }

            return v.Count == 0 ? "0" : (100.0 * n / v.Count).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        void ReportFrameProbe()
        {
            if (probeRaid.Count == 0 && probeLoading.Count == 0 && probeTown.Count == 0)
            {
                return;
            }

            if (probeTown.Count > 0)
            {
                Debug.Log(ProbeLine(
                    "town",
                    probeTown) + FormattableString.Invariant($" under144={Under(probeTown, 1000f / 144f)} processMB={System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 >> 20} managedHeapMB={GC.GetTotalMemory(false) >> 20} unityAllocatedMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} ") + AtlasPoolStatus());
                probeTown.Clear();
            }

            Debug.Log(ProbeLine("loading", probeLoading) + FormattableString.Invariant($" under144={Under(probeLoading, 1000f / 144f)}"));
            Debug.Log(ProbeLine(
                "raid",
                probeRaid) + FormattableString.Invariant($" pool={(atlasPoolOn ? "on" : "off")} syncAtlases={probeRaidAtlases} readMs={probeRaidRead:F0} decodeMs={probeRaidDecode:F0} uploadMs={probeRaidUpload:F0} gc0={probeRaidGc} poolHits={atlasPoolHits} poolLate={atlasPoolLate} requested={atlasRequested} finished={atlasFinished} poolMB={atlasPoolBytes >> 20}")
                + FormattableString.Invariant($" managedHeapMB={GC.GetTotalMemory(false) >> 20} unityAllocatedMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} unityReservedMB={UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20} processMB={System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 >> 20}"));
            if (guiSamples > 0)
            {
                double scale = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                Debug.Log(FormattableString.Invariant($"[GUI_COST] legacy={LegacyFrameGui} frames={guiSamples} meanMs={guiTotal * scale / guiSamples:F3} maxMs={guiPeak * scale:F2}"));
                guiSamples = guiTotal = guiPeak = 0;
            }
            if (gpuTrace) ReportRaidTiming();
            if (probeRaid.Count > 60) ReportAtlasTiles();
            probeRaid.Clear();
            probeLoading.Clear();
            probeRaidRead = probeRaidDecode = probeRaidUpload = 0;
            probeRaidAtlases = probeRaidGc = 0;
        }
    }
}
