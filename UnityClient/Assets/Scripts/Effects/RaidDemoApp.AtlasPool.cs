using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using UnityEngine;

namespace DnfRaidDemo
{
    // v162 (user 2026-11-12: "스프라이트를 틈틈히 로딩 시켜놓자. POOL에 올려놔야할거같아 ... 차라리 로딩씬을 오래가져가고",
    //  "멀티 스레딩을 이용해서 로딩을 뒤에서 계속 하는 기능"):
    // Atlases used to be decoded (PNG -> pixels, on the main thread) the first time they were drawn, which stalls that frame.
    //  - worker threads decode PNG bytes into pixel rows (DawnPngDecoder); the main thread only uploads the finished pixels
    //  - decoded atlases wait in a pool; LoadAtlas takes them from there, and only falls back to the old synchronous decode
    //    for an atlas nobody asked for in advance
    //  - what a raid actually drew is remembered per raid and read ahead next time
    // 2026-11-21 (user: raid start loading slow for Bakal and Nabel, "전투 리소스를 준비하고 있습니다 571 / 1321"; Nabel's matching window
    //  late): measured in the user's own player.log (11-21 02:35..02:58):
    //   * the learned lists were polluted: everything drawn in town / matching after a raid was credited to that raid (the Bakal list had
    //     650 Anima + 137 Nabel fire atlases = 1324 entries), so Bakal read ahead mostly Nabel art;
    //   * unclaimed pool textures were never released (pool 2.5-4.6 GB), and once the pool passed its budget nothing new was read: the
    //     Nabel loading screen then waited the full 18 s with ready=0 / 345;
    //   * decoded-but-not-uploaded pixels were not counted (managed heap 2.3 GB).
    //  Now: lists v2 (first-use second + per-job lists, looks not learned), the loading screen waits only for what the raid draws in its
    //  first seconds (bounded by the server's scene-ready limit), the rest streams during the raid and is prepared from town onward
    //  (RaidDemoApp.AtlasPrewarm.cs), uploads are cost-predicted and time-sliced per frame, unclaimed atlases are released, in-flight
    //  pixels count against the budget.
    // --no-atlas-pool turns all of it off (the old path).
    public sealed partial class RaidDemoApp
    {
        sealed class AtlasJob
        {
            public string Resource;
            public ResourceRequest Request;
            public byte[] Png, Pixels;
            public int Width, Height;
            public int TileOffset, TileX, TileY;
            public Texture2D TileTarget;
            public bool Red, Abandoned, Missing, Started, Counted;
            public volatile int State; // 0 reading, 1 decoding, 2 decoded, 3 failed
            public Action<Texture2D> Ready;
            public float DecodeMs;
            public long Bytes;
            public string File; // 2026-11-29: a PNG on disk (StreamingAssets job effect pages), read on the worker thread instead of Resources
        }
        // A job effect page is at most 2048 x 2048 (BuildPlayableJobEffects.py page_size); its header is only read on the worker.
        const long AtlasFilePageBytes = 2048L * 2048 * 4;

        // Read-ahead for an atlas kept as a PNG file. key is the pool name (TakePooledAtlas(key) hands it over).
        bool RequestAtlasFile(string key, string path)
        {
            if (!atlasPoolOn || atlasMissing.Contains(key) || atlasPool.ContainsKey(key))
            {
                return false;
            }

            AtlasJob job;

            if (atlasJobs.TryGetValue(key, out job) && !job.Abandoned)
            {
                return true;
            }

            job = new AtlasJob { Resource = key, File = path };
            atlasJobs[key] = job;
            atlasWanted.Enqueue(job);
            atlasRequested++;
            return true;
        }
        static readonly bool atlasPoolOn = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-atlas-pool") < 0
            && Array.IndexOf(
                Environment.GetCommandLineArgs(),
                "--qa-headless-dummy") < 0; // 2026-12-06: no worker decode in a headless dummy seat
        static readonly Dictionary<string, Texture2D> atlasPool = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, AtlasJob> atlasJobs = new Dictionary<string, AtlasJob>();
        static readonly Queue<AtlasJob> atlasWanted = new Queue<AtlasJob>(), atlasWantedFirst = new Queue<AtlasJob>();
        static readonly List<AtlasJob> atlasReadingJobs = new List<AtlasJob>();
        static readonly BlockingCollection<AtlasJob> atlasWork = new BlockingCollection<AtlasJob>();
        static readonly ConcurrentQueue<AtlasJob> atlasDecoded = new ConcurrentQueue<AtlasJob>();
        static readonly HashSet<string> atlasMissing = new HashSet<string>();
        static Thread[] atlasThreads;
        static long atlasPoolBytes, atlasInflightBytes;
        static int atlasRequested, atlasFinished, atlasPoolHits, atlasPoolLate, atlasReleased;
        static long atlasReleasedBytes;
        // Keep a conservative RGBA-equivalent limit even for BC3. This keeps
        // speculative read-ahead from expanding fourfold when tiles are enabled.
        // ATLAS_TILES reports the actual encoded payload separately.
        const long AtlasPoolBudget = 1536L << 20;
        const int AtlasReadsAtOnce = 4;
        static float atlasUploadMs, atlasDecodeThreadMs;
        static int atlasUploads;
        // 2026-11-21: measured main-thread upload cost (ms per MB, moving average; 7114 ms / 4.6 GB in the user's log = ~1.5)
        static float atlasMsPerMB = 1.5f;
        static int WorkerCount => Mathf.Clamp(Environment.ProcessorCount - 2, 1, 4);

        // One line when the process starts, so a log shows at once whether this build has the pool and whether it is on.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AnnounceAtlasPool()
        {
            Debug.Log("[ATLAS_POOL] start build=v162+prewarm20261121 enabled=" + atlasPoolOn + " workerThreads=" + WorkerCount + " cores=" + Environment.ProcessorCount + " budgetMB=" + (AtlasPoolBudget >> 20) + " qaDummy=" + Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_DUMMY") + " headlessDummy=" + QaHeadlessDummy + " usageFolder=" + Application.persistentDataPath);
        }

        // Called by ProjectDawn.App.AssetManager.Init (phase 2); PumpAtlasPool still calls StartAtlasThreads itself for runs without AppRoot.
        public static void StartAtlasPool()
        {
            if (atlasPoolOn)
            {
                StartAtlasThreads();
            }
        }

        static void StartAtlasThreads()
        {
            if (atlasThreads != null)
            {
                return;
            }

            InitAtlasTiles();
            atlasThreads = new Thread[WorkerCount];

            for (int i = 0; i < atlasThreads.Length; i++)
            {
                atlasThreads[i] = new Thread(AtlasWorker)
                {
                    IsBackground = true,
                    Name = "Dawn atlas decode " + i,
                    Priority = System.Threading.ThreadPriority.BelowNormal
                };
                atlasThreads[i].Start();
            }
        }

        static void AtlasWorker()
        {
            foreach (var job in atlasWork.GetConsumingEnumerable())
            {
                try
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();

                    if (job.File != null && !job.Abandoned)
                    {
                        job.Png = System.IO.File.ReadAllBytes(job.File);
                    }

                    if (!job.Abandoned) job.Png = AvatarAtlasHeader(job.Resource, job.Png);
                    var pixels = job.Abandoned
                        ? null
                        : TryReadTiles(job) ?? DawnPngDecoder.DecodeRgba(job.Png, out job.Width, out job.Height);

                    if (pixels != null && job.Red)
                    {
                        RedBloodPalette(pixels);
                    }

                    job.DecodeMs = (float)watch.Elapsed.TotalMilliseconds;
                    job.Png = null;
                    job.Pixels = pixels;
                    job.State = pixels != null ? 2 : 3;
                }
                catch (Exception)
                {
                    job.Png = null;
                    job.Pixels = null;
                    job.State = 3;
                }

                atlasDecoded.Enqueue(job);
            }
        }

        // Same arithmetic as ApplyRedBloodPalette, on raw RGBA bytes.
        static void RedBloodPalette(byte[] p)
        {
            for (int i = 0; i + 3 < p.Length; i += 4)
            {
                if (p[i + 3] == 0)
                {
                    continue;
                }

                byte brightness = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2]));
                p[i] = Math.Max((byte)160, brightness);
                p[i + 1] = (byte)(p[i + 1] * .22f);
                p[i + 2] = (byte)(p[i + 2] * .18f);
            }
        }

        // RGBA bytes an atlas file will decode to, from its PNG header (after the AvatarPc "DRW1" rows); 0 = unknown
        static long AtlasPixelBytes(byte[] data)
        {
            if (data == null)
            {
                return 0;
            }

            int at = 0;

            if (data.Length >= 8 && data[0] == (byte)'D' && data[1] == (byte)'R' && data[2] == (byte)'W' && data[3] == (byte)'1')
            {
                at = 8 + 2 * BitConverter.ToInt32(data, 4);
            }

            if (at < 0 || at + 24 > data.Length || data[at] != 0x89 || data[at + 1] != 0x50)
            {
                return 0;
            }

            long w = (data[at + 16] << 24) | (data[at + 17] << 16) | (data[at + 18] << 8) | data[at + 19],
                h = (data[at + 20] << 24) | (data[at + 21] << 16) | (data[at + 22] << 8) | data[at + 23];
            return w > 0 && h > 0 ? w * h * 4 : 0;
        }

        // Ask for an atlas ahead of its first draw. Safe to call for one that is already loaded, requested or missing.
        //  first = read before the ordinary queue (the loading screen's critical set, the Nabel art LoadNabelArt reads at once).
        void RequestAtlas(string resource, Action<Texture2D> ready = null) => RequestAtlas(resource, ready, false);

        bool RequestAtlas(string resource, Action<Texture2D> ready, bool first)
        {
            if (!atlasPoolOn || string.IsNullOrEmpty(resource) || atlasMissing.Contains(resource))
            {
                return false;
            }

            if (sheets.ContainsKey(resource) || textures.ContainsKey(resource) || atlasPool.ContainsKey(resource)
                || skillVram.ContainsKey(resource) || skillRam.ContainsKey(resource))
            {
                return false;
            }

            AtlasJob job;

            if (atlasJobs.TryGetValue(resource, out job))
            {
                if (!job.Abandoned)
                {
                    if (ready != null && job.Ready == null)
                    {
                        job.Ready = ready;
                    }

                    if (first && !job.Started)
                    {
                        atlasWantedFirst.Enqueue(job); // promoted; the ordinary queue skips it once started
                    }

                    return true;
                }
                // released earlier (AtlasReleaseExcept) and still finishing: a fresh job replaces it (the old one only cleans up)
            }

            job = new AtlasJob { Resource = resource, Red = UsesRedBloodPalette(resource), Ready = ready };
            atlasJobs[resource] = job;
            (first ? atlasWantedFirst : atlasWanted).Enqueue(job);
            atlasRequested++;
            return true;
        }
        int AtlasPending => atlasJobs.Count;

        static bool AtlasReadyOrGone(string resource)
        {
            AtlasJob job;
            return !atlasJobs.TryGetValue(resource, out job) || job.Abandoned;
        }

        // Main thread, every frame (or the loading screen's loop).
        //  budgetMs     time this frame may spend on uploads
        //  maxUploadMs  an atlas whose predicted upload is longer waits for a quieter moment (the loading screen takes anything)
        //  maxUploads   uploads this frame at most
        //  inflightCap  read-ahead pauses while this many bytes are read / decoded but not uploaded (RAM), the priority queue excepted
        void PumpAtlasPool(float budgetMs, float maxUploadMs, int maxUploads, long inflightCap = long.MaxValue)
        {
            if (!atlasPoolOn || atlasJobs.Count == 0 && atlasDecoded.IsEmpty && atlasHeld.Count == 0)
            {
                return;
            }

            StartAtlasThreads();

            // PROJECT RULE: when four clients enter the transition at once, prevent
            // several large TextAsset.bytes copies from landing on the same Update.
            // Keep the loading screen and other stages on their existing read policy.
            bool paceArrival = maxUploads == 1 && atlasLoadCombat && sim != null && sim.IsErgon
                && StagedFinal && ergonWarmWindow == ErgonAtlasPlan.Window.FinalArrival;
            // the priority queue (loading screen's critical set) may go half a budget over; read-ahead stops at the budget
            int readLimit = streamActive && atlasLoadCombat && maxUploads == 1 ? 2 : AtlasReadsAtOnce;
            while (atlasReadingJobs.Count < readLimit
                && atlasPoolBytes + atlasInflightBytes < AtlasPoolBudget + (AtlasPoolBudget >> 1))
            {
                if (paceArrival && (atlasReadingJobs.Count != 0 || Time.unscaledTime < ergonNextRead)) break;
                AtlasJob job = null;

                // 2026-12-01: in a raid the priority queue now also carries a new stage's art (AtlasEnterStage) -- decoded pixels that
                //  wait for their upload stay bounded there too (twice the read-ahead cap; the loading screen passes no cap)
                if (inflightCap != long.MaxValue && atlasInflightBytes >= (inflightCap << 1))
                {
                    break;
                }

                while (job == null && atlasWantedFirst.Count > 0)
                {
                    var j = atlasWantedFirst.Dequeue();

                    if (!j.Started)
                    {
                        job = j;
                    }
                }

                if (job == null && (atlasPoolBytes + atlasInflightBytes >= AtlasPoolBudget || atlasInflightBytes >= inflightCap))
                {
                    break; // inflightCap: decoded pixels waiting in RAM
                }

                // PROJECT RULE: avoid uploading every old room while fighting.
                // Keep ordinary read-ahead moving at low rate
                // after servicing current-stage and shared priority requests.
                bool history = job == null && streamActive && atlasLoadCombat && maxUploads == 1
                    && streamWindow >= 0 && (sim.IsNabel && !sim.NabelInCamp || atlasUsageRaid == "raid1");
                if (history && Time.unscaledTime < streamHistoryAt) break;
                while (job == null && atlasWanted.Count > 0)
                {
                    var j = atlasWanted.Dequeue();

                    if (!j.Started)
                    {
                        job = j;
                    }
                }

                if (job == null)
                {
                    break;
                }

                job.Started = true;
                if (history && !job.Abandoned)
                    streamHistoryAt = Time.unscaledTime + (sim.BakalPrelude ? .06f : .15f);

                if (job.Abandoned)
                {
                    FinishAtlas(job);
                    continue;
                }

                if (job.File != null)
                {
                    job.Bytes = AtlasFilePageBytes;
                    job.Counted = true;
                    atlasInflightBytes += job.Bytes;
                    job.State = 1;
                    atlasWork.Add(job);
                    continue;
                }

                job.Request = Resources.LoadAsync<TextAsset>(job.Resource);
                atlasReadingJobs.Add(job);
                if (paceArrival) ergonNextRead = Time.unscaledTime + .075f;
            }

            for (int i = atlasReadingJobs.Count - 1; i >= 0; i--)
            {
                var job = atlasReadingJobs[i];

                if (!job.Request.isDone)
                {
                    continue;
                }

                atlasReadingJobs.RemoveAt(i);
                var data = job.Request.asset as TextAsset;
                job.Request = null;

                if (data == null || job.Abandoned)
                {
                    if (data != null)
                    {
                        Resources.UnloadAsset(data);
                    }
                    else
                    {
                        job.Missing = true;
                    }

                    job.State = 3;
                    atlasDecoded.Enqueue(job);
                    continue;
                }

                job.Png = data.bytes;
                Resources.UnloadAsset(data);
                job.Bytes = AtlasPixelBytes(job.Png);
                job.Counted = true;
                atlasInflightBytes += job.Bytes;
                job.State = 1;
                atlasWork.Add(job);
            }

            // decoded atlases waiting for a quieter frame stay in atlasHeld (main thread list, no re-queueing / allocation per frame)
            long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
            int uploads = 0;

            for (int i = 0; i < atlasHeld.Count; i++)
            {
                var job = atlasHeld[i];

                if (!job.Abandoned && job.Pixels != null && !AtlasUploadFits(job, stamp, budgetMs, maxUploadMs, maxUploads, uploads))
                {
                    continue;
                }

                if (!job.Abandoned && job.Pixels != null)
                {
                    uploads++;
                    if ((!skillRamOnly.Contains(job.Resource) || job.Ready != null) && !PumpAtlasTile(job)) continue;
                }

                atlasHeld.RemoveAt(i--);
                FinishAtlas(job);
            }

            int count = atlasDecoded.Count;
            AtlasJob done;

            while (count-- > 0 && atlasDecoded.TryDequeue(out done))
            {
                if (done.State == 2 && !done.Abandoned && done.Pixels != null)
                {
                    if (!AtlasUploadFits(done, stamp, budgetMs, maxUploadMs, maxUploads, uploads))
                    {
                        atlasHeld.Add(done);
                        continue;
                    }

                    uploads++;
                    if ((!skillRamOnly.Contains(done.Resource) || done.Ready != null) && !PumpAtlasTile(done))
                    {
                        atlasHeld.Add(done);
                        continue;
                    }
                }

                FinishAtlas(done);
            }
        }
        static readonly List<AtlasJob> atlasHeld = new List<AtlasJob>();
        // 2026-12-07 polish round 3 (measurement p2r-on-nabel: 140 of 141 entry atlases ready, the wait still 1.1-2.0 s): the town keeps up to
        //  512 MB of big decoded atlases waiting for an upload (atlasHeld), and the entry wait uploaded them in that order before the last entry
        //  atlas. Held jobs of the wait set move to the front (stable; no allocation when nothing moves).
        static readonly List<AtlasJob> atlasHeldScratch = new List<AtlasJob>();

        static void AtlasHeldFirst(HashSet<string> first)
        {
            int n = 0;

            for (int i = 0; i < atlasHeld.Count; i++)
            {
                if (first.Contains(atlasHeld[i].Resource))
                {
                    n++;
                }
            }

            if (n == 0 || n == atlasHeld.Count)
            {
                return;
            }

            atlasHeldScratch.Clear();

            foreach (var j in atlasHeld)
            {
                if (first.Contains(j.Resource))
                {
                    atlasHeldScratch.Add(j);
                }
            }

            foreach (var j in atlasHeld)
            {
                if (!first.Contains(j.Resource))
                {
                    atlasHeldScratch.Add(j);
                }
            }

            atlasHeld.Clear();
            atlasHeld.AddRange(atlasHeldScratch);
            atlasHeldScratch.Clear();
        }

        // too long for this kind of frame, or this frame's slice is used up -> waits
        bool AtlasUploadFits(AtlasJob job, long stamp, float budgetMs, float maxUploadMs, int maxUploads, int uploads)
        {
            int partBytes = job.TileOffset == 0 ? job.Pixels.Length :
                Math.Min(TileEdge, job.Width - job.TileX) * Math.Min(TileEdge, job.Height - job.TileY);
            float predicted = partBytes / 1048576f * atlasMsPerMB,
                spent = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - stamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            if (streamActive && atlasLoadCombat && maxUploads == 1)
            {
                if (skillRamOnly.Contains(job.Resource) && job.Ready == null) return spent <= budgetMs;
                if ((job.TileOffset != 0 && partBytes >= (3 << 20)) || predicted > 5f)
                {
                    if (maxUploadMs <= 5f || !(streamStage.Contains(job.Resource) || streamKeep.Contains(job.Resource)
                        || job.Ready != null || sim.BakalPrelude || sim.NabelInCamp)) return false;
                    if (job.TileOffset != 0) predicted = Math.Min(predicted, 12f);
                }
            }
            // Do not consume a reserved combat upload slot on deferred usage-history
            // tiles. A partially uploaded page is published only after its final tile.
            if (maxUploads == 1 && atlasLoadCombat && StagedFinal && sim != null && sim.IsErgon
                && job.TileOffset != 0 && partBytes >= (3 << 20) && !D2DStill.CoversScreen)
            {
                if (maxUploadMs <= 5f || !ergonWarmSet.Contains(job.Resource)) return false;
            }
            // A large-upload slot belongs to the current window. An unrelated page
            // from the usage history can wait in RAM until needed.
            if (predicted > 5f && maxUploads == 1 && atlasLoadCombat && sim != null && sim.IsErgon
                && !ergonWarmSet.Contains(job.Resource) && !D2DStill.CoversScreen) return false;
            return predicted <= maxUploadMs && uploads < maxUploads && (uploads == 0 || spent + predicted <= budgetMs);
        }

        // the old call shape (budget, largest single upload in bytes)
        void PumpAtlasPool(float budgetMs, long largestUploadBytes) => PumpAtlasPool(
            budgetMs,
            largestUploadBytes == long.MaxValue ? float.MaxValue : largestUploadBytes / 1048576f * atlasMsPerMB,
            int.MaxValue);

        void FinishAtlas(AtlasJob job)
        {
            AtlasJob current;

            if (atlasJobs.TryGetValue(job.Resource, out current) && ReferenceEquals(current, job))
            {
                atlasJobs.Remove(job.Resource);
            }

            atlasFinished++;

            if (job.Counted)
            {
                job.Counted = false;
                atlasInflightBytes -= job.Bytes;
            }

            if (job.Abandoned)
            {
                DiscardTiles(job);
                job.Pixels = null;
                return;
            }

            if (job.State != 2)
            {
                atlasMissing.Add(job.Resource);
                return;
            } // not there / not an RGBA PNG: the old path reads it when drawn
            // 2026-11-20: an atlas larger than the GPU limit (or a bad header) made Texture2D throw here, which ended the raid loading
            //  coroutine (no SceneReady -> SceneReadyTimeout). Such an atlas goes back to the old path, which logs it as missing.
            int limit = SystemInfo.maxTextureSize;

            if (job.Width <= 0 || job.Height <= 0 || job.Width > limit || job.Height > limit)
            {
                job.Pixels = null;
                atlasMissing.Add(job.Resource);
                Debug.Log("[ATLAS_POOL] skip " + job.Resource + " size=" + job.Width + "x" + job.Height + " limit=" + limit);
                return;
            }

            if (skillRamOnly.Contains(job.Resource) && job.Ready == null)
            {
                skillRam[job.Resource] = job;
                return;
            }

            Texture2D texture;

            try
            {
                texture = UploadAtlas(job);
            }
            catch (Exception e)
            {
                job.Pixels = null;
                atlasMissing.Add(job.Resource);
                Debug.Log("[ATLAS_POOL] skip " + job.Resource + " " + e.GetType().Name);
                return;
            }

            if (skillReserve.Contains(job.Resource) && job.Ready == null)
            {
                skillVram[job.Resource] = texture;
                return;
            }

            atlasPool[job.Resource] = texture;
            atlasPoolBytes += (long)job.Width * job.Height * 4;

            // 2026-12-06: a ready callback (SheetSoon) builds the sheet ahead of its first draw -- not a use; GetSheet records the first
            //  real draw of such a sheet (Sheet.UseUnnoted). Before this the eager queues (LoadAnimaMechanicArt: 156-170 Anima atlases)
            //  were learned as "drawn in the first 2 s" and became part of the loading screen's critical set.
            if (job.Ready != null)
            {
                atlasNoteDeferred = true;

                try
                {
                    job.Ready(texture);
                }
                finally
                {
                    atlasNoteDeferred = false;
                }
            }
        }

        static Texture2D UploadAtlas(AtlasJob job)
        {
            if (job.TileOffset != 0) return TakeAtlasTiles(job);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // 2026-11-21: created uninitialized (the pixels are written right after; no zero fill of the CPU copy)
            var texture = new Texture2D(job.Width, job.Height, TextureFormat.RGBA32, 1, false, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.LoadRawTextureData(job.Pixels);
            texture.Apply(false, true);
            float ms = (float)watch.Elapsed.TotalMilliseconds, mb = job.Pixels.Length / 1048576f;
            job.Pixels = null;

            if (mb >= .25f)
            {
                atlasMsPerMB = Mathf.Clamp(atlasMsPerMB * .8f + ms / mb * .2f, .1f, 20f);
            }

            probeUploadMs += ms;
            atlasUploadMs += ms;
            atlasDecodeThreadMs += job.DecodeMs;
            atlasUploads++;
            return texture;
        }

        // LoadAtlas asks here first. A pooled atlas is handed over; one that is decoded but not uploaded yet is uploaded now;
        // one still being read or decoded is abandoned and the caller decodes it the old way (the frame needs it now).
        static bool TakePooledAtlas(string resource, out Texture2D texture)
        {
            texture = null;

            if (!atlasPoolOn)
            {
                return false;
            }

            if (atlasPool.TryGetValue(resource, out texture))
            {
                atlasPool.Remove(resource);
                atlasPoolBytes -= (long)texture.width * texture.height * 4;
                atlasPoolHits++;
                return true;
            }

            if (skillVram.TryGetValue(resource, out texture))
            {
                skillVram.Remove(resource);
                atlasPoolHits++;
                return true;
            }

            AtlasJob job;
            if (skillRam.TryGetValue(resource, out job)) skillRam.Remove(resource);
            else if (!atlasJobs.TryGetValue(resource, out job) || job.Abandoned)
            {
                return false;
            }

            if (job.State == 2 && job.Pixels != null)
            {
                // 2026-12-07 (user: 보안 시스템 구축 broken): FinishAtlas's size guard was missing here. The prototype's des_background light
                //  (AnimaOriginalMechanics/anima_src_light_dbe65e7e, 2048 x 20638 > maxTextureSize 16384) was taken decoded-but-not-uploaded,
                //  Texture2D threw inside DrawGame's ground band and the rest of the raid frame (actors / covers / warnings) was skipped for ~20 s.
                //  Now the job is dropped like FinishAtlas does (missing -> LoadAtlasNow, which refuses an oversized PNG too).
                job.Abandoned = true;
                int limit = SystemInfo.maxTextureSize;

                if (job.Width <= 0 || job.Height <= 0 || job.Width > limit || job.Height > limit)
                {
                    job.Pixels = null;
                    atlasMissing.Add(resource);
                    Debug.Log("[ATLAS_POOL] skip " + resource + " size=" + job.Width + "x" + job.Height + " limit=" + limit + " (taken)");
                    return false;
                }

                try
                {
                    texture = UploadAtlas(job);
                }
                catch (Exception e)
                {
                    job.Pixels = null;
                    texture = null;
                    atlasMissing.Add(resource);
                    Debug.Log("[ATLAS_POOL] skip " + resource + " " + e.GetType().Name + " (taken)");
                    return false;
                }

                atlasPoolHits++;
                return true;
            }

            job.Abandoned = true;
            atlasPoolLate++;
            return false;
        }

        // 2026-11-21: release what was prepared but is not wanted any more (a raid's unclaimed read-ahead after it ends, the other raid's
        //  list when the town district changes). Only textures nobody took are destroyed (a taken one belongs to its sheet); jobs still
        //  reading / decoding are abandoned (their pixels are dropped when they finish).
        void AtlasReleaseExcept(HashSet<string> keep, string reason, Func<string, bool> scope = null)
        {
            if (!atlasPoolOn)
            {
                return;
            }

            List<string> drop = null;
            long bytes = 0;

            foreach (var kv in atlasPool)
            {
                if ((keep == null || !keep.Contains(kv.Key)) && (scope == null || scope(kv.Key)))
                {
                    (drop ?? (drop = new List<string>())).Add(kv.Key);
                }
            }

            if (drop != null)
            {
                foreach (var name in drop)
                {
                    var t = atlasPool[name];
                    atlasPool.Remove(name);
                    long b = (long)t.width * t.height * 4;
                    atlasPoolBytes -= b;
                    bytes += b;
                    Destroy(t);
                    atlasReleased++;
                }
            }

            int abandoned = 0;

            foreach (var job in atlasJobs.Values)
            {
                if (!job.Abandoned && (keep == null || !keep.Contains(job.Resource)) && (scope == null || scope(job.Resource)))
                {
                    job.Abandoned = true;
                    abandoned++;
                }
            }

            atlasReleasedBytes += bytes;

            if (drop != null || abandoned > 0)
            {
                Debug.Log("[ATLAS_POOL] release reason=" + reason + " textures=" + (drop != null
                    ? drop.Count
                    : 0) + " MB=" + (bytes >> 20) + " abandonedJobs=" + abandoned + " poolMB=" + (atlasPoolBytes >> 20) + " inflightMB=" + (atlasInflightBytes >> 20) + " kept=" + atlasPool.Count);
            }
        }

        // The loading screen's critical set must not wait behind read-ahead that filled the budget: unclaimed textures outside `protect`
        //  are released (latest in the plan first) until `need` bytes fit. Queued jobs stay queued (they hold no memory until read).
        void AtlasMakeRoom(HashSet<string> protect, List<string> order, long need)
        {
            long before = atlasPoolBytes + atlasInflightBytes;
            int dropped = 0;

            for (int i = order.Count - 1; i >= 0 && atlasPoolBytes + atlasInflightBytes + need > AtlasPoolBudget; i--)
            {
                Texture2D t;
                string name = order[i];

                if (protect.Contains(name) || !atlasPool.TryGetValue(name, out t))
                {
                    continue;
                }

                atlasPool.Remove(name);
                long b = (long)t.width * t.height * 4;
                atlasPoolBytes -= b;
                atlasReleasedBytes += b;
                atlasReleased++;
                Destroy(t);
                dropped++;
            }

            if (atlasPoolBytes + atlasInflightBytes + need > AtlasPoolBudget)
            {
                var other = new List<string>();

                foreach (var kv in atlasPool)
                {
                    if (!protect.Contains(kv.Key))
                    {
                        other.Add(kv.Key);
                    }
                }

                foreach (var name in other)
                {
                    if (atlasPoolBytes + atlasInflightBytes + need <= AtlasPoolBudget)
                    {
                        break;
                    }

                    var t = atlasPool[name];
                    atlasPool.Remove(name);
                    long b = (long)t.width * t.height * 4;
                    atlasPoolBytes -= b;
                    atlasReleasedBytes += b;
                    atlasReleased++;
                    Destroy(t);
                    dropped++;
                }
            }

            Debug.Log("[ATLAS_POOL] makeRoom freedMB=" + ((before - atlasPoolBytes - atlasInflightBytes) >> 20) + " dropped=" + dropped + " " + AtlasPoolStatus());
        }

        string AtlasPoolStatus() => "poolMB=" + (atlasPoolBytes >> 20) + " pooled=" + atlasPool.Count + " inflightMB=" + (atlasInflightBytes >> 20) + " jobs=" + atlasJobs.Count + " msPerMB=" + atlasMsPerMB.ToString(
            "F2",
            CultureInfo.InvariantCulture) + " released=" + atlasReleased + "/" + (atlasReleasedBytes >> 20) + "MB";

        // ---------- what a raid drew, remembered for the next loading screen (v2, 2026-11-21) ----------
        // atlas-usage-v2-raid<N>.txt / atlas-usage-v2-job-<job>.txt: "<seconds>\t<resource>", seconds = first use after the raid started
        //  (0 = on the loading screen, -1 = unknown: migrated from a v1 list). Looks (AvatarPc / AvatarImport / Art avatar + weapon layers)
        //  are not learned: the party's actual looks are requested in matching. Recording runs from the raid loading screen to the
        //  transition out only (v1 kept recording in town and matching and credited that to the last raid).
        // 2026-12-07 polish round 2: the seamless fade-out (FlowManager.RunSeamless) pauses the main-thread atlas work (read requests, uploads,
        //  job-effect DXT uploads, the Muse warm-up decode) until the destination scene is active; the worker threads keep decoding.
        internal static bool atlasFadePause;
        static string atlasUsageRaid;
        static bool atlasRecording;
        static float atlasRaidStartAt = -1, atlasRecordBegin;
        static readonly List<string> atlasUsed = new List<string>();
        static readonly List<float> atlasUsedAt = new List<float>();
        static readonly HashSet<string> atlasUsedSet = new HashSet<string>();
        static bool atlasNoteDeferred; // inside a pool ready callback (FinishAtlas)
        static void NoteAtlasUse(string resource)
        {
            if (atlasNoteDeferred || !atlasRecording || !atlasUsedSet.Add(resource))
            {
                return;
            }

            atlasUsed.Add(resource);
            atlasUsedAt.Add(AtlasStamp());
        }
        const float AtlasCriticalSeconds = 15f;
        // 2026-12-01 nabel-stutter (user: "나벨에서 버벅 거리는 느낌"; measured in the user's own Player.log 13:12: Nabel clear 432 s,
        //  353 atlases decoded on the main thread in the fight = 9.5 s frozen, 52 frames of 50-578 ms; Bakal 39 / 1.2 s). Causes found:
        //   * the v2 lists keep the EARLIEST raid second an atlas was ever drawn at, and the unattended QA clients (QA start straight
        //     into a late boss phase, forced patterns) write the same files: 838 of the 1629 Nabel entries had become "first 15 s" =
        //     2.7 GB of "critical" art against a 1.5 GB pool (loading screen timed out at 14.5 s with 96 unread, pool 2.3 GB);
        //   * 498 of them were the cut-in frames of EVERY job (learned into the raid list) = 751 MB;
        //   * during the raid the read-ahead is a plain FIFO that stops at the budget, and art that was prepared but never drawn
        //     (random patterns) holds the budget for good: 1503 jobs were still waiting when the raid ended.
        //  Now (lists v3): the stored number is STAGE x 1000 + seconds since that stage began (AtlasStamp), so a QA start records the
        //  right stage; unattended clients do not write lists; cut-ins are not learned (the plan asks for the local job's); a new
        //  stage puts its own art first and, when the budget is full, releases prepared art of stages that are over.
        const float AtlasStageSpan = 1000f;
        static int atlasStage;
        static float atlasStageBeganAt = -1;

        static float AtlasStamp() => atlasRaidStartAt < 0
            ? 0f
            : atlasStage * AtlasStageSpan + Mathf.Clamp(
                Time.realtimeSinceStartup - (atlasStageBeganAt < 0 ? atlasRaidStartAt : atlasStageBeganAt),
                0f,
                AtlasStageSpan - 1f);
        static readonly bool atlasUnattended = (Array.IndexOf(
            Environment.GetCommandLineArgs(),
            "--flow-auto") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "--dawn-auto") >= 0)
            && Array.IndexOf(Environment.GetCommandLineArgs(), "--atlas-learn") < 0;

        static bool AtlasNeverLearned(string resource) => resource.StartsWith("UltimateCutscenes/", StringComparison.Ordinal);

        static string AtlasListPath(string key) => Path.Combine(Application.persistentDataPath, "atlas-usage-v3-" + key + ".txt");

        static string AtlasListV2Path(string key) => Path.Combine(Application.persistentDataPath, "atlas-usage-v2-" + key + ".txt");

        static string AtlasListV1Path(string raid) => Path.Combine(Application.persistentDataPath, "atlas-usage-" + raid + ".txt");

        // which learned list an atlas belongs to: null = not learned (a look layer), "job-berserker" / "job-muse", else the raid
        static string AtlasListOf(string resource, string raid)
        {
            if (resource.StartsWith(
                JobAvatarPrefix,
                StringComparison.Ordinal) || resource.StartsWith("AvatarPc/", StringComparison.Ordinal) || resource.StartsWith(
                    "AvatarImport/",
                    StringComparison.Ordinal)
                || resource.StartsWith(
                    "Art/avatar/",
                    StringComparison.Ordinal) || resource.StartsWith("Art/weapon/", StringComparison.Ordinal))
            {
                return null;
            }

            if (AtlasNeverLearned(resource))
            {
                return null; // 2026-12-01: cut-in frames belong to a job, the plan asks for the local job's (UltimateCutAtlases)
            }

            if (resource.StartsWith("BerserkerPc/", StringComparison.Ordinal))
            {
                return "job-berserker";
            }

            if (resource.StartsWith("MusePc/", StringComparison.Ordinal) || resource.StartsWith("MuseOriginal/", StringComparison.Ordinal))
            {
                return "job-muse";
            }

            return raid;
        }

        // one list file: "<number>\t<resource>" lines, first mention wins
        static void ReadAtlasLines(string[] lines, List<KeyValuePair<string, float>> list, HashSet<string> seen, bool keepTimes)
        {
            foreach (var line in lines)
            {
                int tab = line.IndexOf('\t');
                float t = -1;
                string name;

                if (tab > 0)
                {
                    if (!float.TryParse(line.Substring(0, tab), NumberStyles.Float, CultureInfo.InvariantCulture, out t))
                    {
                        t = -1;
                    }

                    name = line.Substring(tab + 1).Trim();
                }
                else
                {
                    name = line.Trim();
                }

                name = ErgonAtlasPlan.SharedResource(name);
                if (name.Length > 0 && !AtlasNeverLearned(name) && seen.Add(name))
                {
                    list.Add(new KeyValuePair<string, float>(name, keepTimes ? t : -1));
                }
            }
        }

        // v1 migration: the v1 Bakal list carried the Nabel art drawn in town / matching after it (and the reverse); the other raid's
        //  art folders are left out (folder names are the content: Anima*, Nabel*, Eldir* = Nabel raid, Bakal* = Bakal raid).
        static bool AtlasForeignToRaid(string raid, string resource)
        {
            if (raid == "raid1")
            {
                return resource.StartsWith("Anima", StringComparison.Ordinal)
                    || resource.StartsWith("Nabel", StringComparison.Ordinal)
                    || resource.StartsWith("Eldir", StringComparison.Ordinal);
            }

            if (raid == "raid2")
            {
                return resource.StartsWith("Bakal", StringComparison.Ordinal);
            }

            return false;
        }
        static readonly Dictionary<string, List<KeyValuePair<string, float>>> atlasListCache = new Dictionary<string, List<KeyValuePair<string, float>>>();

        static List<KeyValuePair<string, float>> ReadAtlasList(string key)
        {
            List<KeyValuePair<string, float>> list;

            if (atlasListCache.TryGetValue(key, out list))
            {
                return list;
            }

            list = new List<KeyValuePair<string, float>>();
            var seen = new HashSet<string>();

            try
            {
                // 2026-12-01 lists v3 (stage x 1000 + seconds, see AtlasStamp): what this player's own raids drew
                if (File.Exists(AtlasListPath(key)))
                {
                    ReadAtlasLines(File.ReadAllLines(AtlasListPath(key)), list, seen, true);
                }
            }
            catch (IOException) { }

            // the shipped seed (Resources/AtlasPreload/<key>, same line format; Tools/Research/build_atlas_seed.py writes it from real
            //  played raids) adds what this player's list does not know yet
            var seed = Resources.Load<TextAsset>("AtlasPreload/" + key);

            if (seed != null)
            {
                ReadAtlasLines(seed.text.Split('\n'), list, seen, true);
            }

            // the v2 list of earlier builds (raid seconds, polluted by QA starts: see above) only adds what neither knows -- a job list
            //  keeps its seconds (a skill is used from the first stage on), a raid list's leftovers come last (unknown time), and a
            //  raid without a seed keeps the old order
            try
            {
                if (File.Exists(AtlasListV2Path(key)))
                {
                    ReadAtlasLines(
                        File.ReadAllLines(AtlasListV2Path(key)),
                        list,
                        seen,
                        seed == null || !key.StartsWith("raid", StringComparison.Ordinal));
                }
            }
            catch (IOException) { }

            // 2026-12-07 polish round 2 (Bakal boss art decoded in the fight): this player's own list can carry a wrong stage -- a QA start
            //  into a late phase recorded the boss art as "stage 0, 1 s" (this PC: 71 of the 309 Bakal "first 15 s" entries are stage 1-4
            //  art per the shipped seed), so it filled the loading / camp budget ahead of the art really drawn first. Where the seed knows
            //  an atlas at another stage, the seed's number wins; art of the other raid (folder names) is dropped from a raid list.
            if (seed != null && key.StartsWith("raid", StringComparison.Ordinal))
            {
                var seedAt = new Dictionary<string, float>();
                var seedOnly = new List<KeyValuePair<string, float>>();
                ReadAtlasLines(seed.text.Split('\n'), seedOnly, new HashSet<string>(), true);

                foreach (var kv in seedOnly)
                {
                    if (kv.Value >= 0)
                    {
                        seedAt[kv.Key] = kv.Value;
                    }
                }

                int fixedStage = 0, foreign = 0;
                var clean = new List<KeyValuePair<string, float>>(list.Count);

                foreach (var kv in list)
                {
                    if (AtlasForeignToRaid(key, kv.Key))
                    {
                        foreign++;
                        continue;
                    }

                    float s, v = kv.Value;

                    if (v >= 0 && seedAt.TryGetValue(kv.Key, out s) && (int)(v / AtlasStageSpan) != (int)(s / AtlasStageSpan))
                    {
                        v = s;
                        fixedStage++;
                    }

                    // the seed has the same pollution for the Bakal body / pattern art (BakalOriginal at "stage 0, 0.3-5 s"): that folder is
                    //  drawn by the Bakal stage only (RaidDemoApp.BakalOriginal*.cs), so a stage-0 time is read as the same second of stage 4
                    if (v >= 0 && v < AtlasStageSpan && kv.Key.StartsWith("BakalOriginal/", StringComparison.Ordinal))
                    {
                        v += 4 * AtlasStageSpan;
                        fixedStage++;
                    }

                    clean.Add(v == kv.Value ? kv : new KeyValuePair<string, float>(kv.Key, v));
                }

                list = clean;
                Debug.Log("[ATLAS_POOL] list key=" + key + " entries=" + list.Count + " seedStageFixed=" + fixedStage + " foreignDropped=" + foreign);
            }

            atlasListCache[key] = list;
            return list;
        }

        static void MigrateAtlasV1(string raid)
        {
            if (!File.Exists(AtlasListV1Path(raid)))
            {
                return;
            }

            var lists = new Dictionary<string, List<KeyValuePair<string, float>>>();
            int foreign = 0, looks = 0;

            foreach (var line in File.ReadAllLines(AtlasListV1Path(raid)))
            {
                var name = line.Trim();

                if (name.Length == 0)
                {
                    continue;
                }

                if (AtlasForeignToRaid(raid, name))
                {
                    foreign++;
                    continue;
                }

                string key = AtlasListOf(name, raid);

                if (key == null)
                {
                    looks++;
                    continue;
                }

                List<KeyValuePair<string, float>> l;

                if (!lists.TryGetValue(key, out l))
                {
                    lists[key] = l = new List<KeyValuePair<string, float>>();
                }

                l.Add(new KeyValuePair<string, float>(name, -1));
            }

            foreach (var kv in lists)
            {
                MergeAtlasList(kv.Key, kv.Value);
                atlasListCache.Remove(kv.Key);
            }

            Debug.Log("[ATLAS_POOL] migrate v1 raid=" + raid + " foreignDropped=" + foreign + " looksDropped=" + looks + " lists=" + lists.Count);
        }

        // known entries keep their earliest time; new ones are appended
        static int MergeAtlasList(string key, List<KeyValuePair<string, float>> add)
        {
            var known = new List<KeyValuePair<string, float>>();
            var at = new Dictionary<string, int>();

            try
            {
                if (File.Exists(AtlasListPath(key)))
                {
                    foreach (var line in File.ReadAllLines(AtlasListPath(key)))
                    {
                        int tab = line.IndexOf('\t');

                        if (tab <= 0)
                        {
                            continue;
                        }

                        float t;

                        if (!float.TryParse(line.Substring(0, tab), NumberStyles.Float, CultureInfo.InvariantCulture, out t))
                        {
                            t = -1;
                        }

                        string name = line.Substring(tab + 1).Trim();

                        if (name.Length == 0 || at.ContainsKey(name))
                        {
                            continue;
                        }

                        at[name] = known.Count;
                        known.Add(new KeyValuePair<string, float>(name, t));
                    }
                }
                // 2026-12-01: the first v3 file of a key starts from what is known without it (shipped seed + the v2 leftovers)
                else
                {
                    foreach (var kv in ReadAtlasList(key))
                    {
                        if (!at.ContainsKey(kv.Key))
                        {
                            at[kv.Key] = known.Count;
                            known.Add(kv);
                        }
                    }
                }
            }
            catch (IOException) { }

            int added = 0;
            bool changed = false;

            foreach (var kv in add)
            {
                int i;

                if (at.TryGetValue(kv.Key, out i))
                {
                    float old = known[i].Value;

                    if (kv.Value >= 0 && (old < 0 || kv.Value < old - .5f))
                    {
                        known[i] = new KeyValuePair<string, float>(kv.Key, kv.Value);
                        changed = true;
                    }

                    continue;
                }

                at[kv.Key] = known.Count;
                known.Add(kv);
                added++;
                changed = true;
            }

            if (changed)
            {
                var lines = new string[known.Count];

                for (int i = 0; i < known.Count; i++)
                {
                    lines[i] = known[i].Value.ToString("F1", CultureInfo.InvariantCulture) + "\t" + known[i].Key;
                }

                try
                {
                    File.WriteAllLines(AtlasListPath(key), lines);
                }
                catch (IOException) { }
            }

            atlasListCache.Remove(key);

            if (changed)
            {
                atlasListVersion++;
            }

            return added;
        }

        void SaveAtlasUsage()
        {
            ReportFrameProbe();

            if (atlasUploads > 0)
            {
                Debug.Log("[ATLAS_POOL] work uploads=" + atlasUploads + " workerDecodeMs=" + atlasDecodeThreadMs.ToString(
                    "F0",
                    CultureInfo.InvariantCulture) + " mainUploadMs=" + atlasUploadMs.ToString(
                        "F0",
                        CultureInfo.InvariantCulture) + " worker=" + (atlasThreads != null
                    ? atlasThreads[0].Name + " x" + atlasThreads.Length
                    : "none") + " " + AtlasPoolStatus());
            }

            bool was = atlasRecording;
            atlasRecording = false;

            if (!was || atlasUsageRaid == null || atlasUsed.Count == 0)
            {
                atlasUsed.Clear();
                atlasUsedAt.Clear();
                atlasUsedSet.Clear();
                return;
            }

            var lists = new Dictionary<string, List<KeyValuePair<string, float>>>();

            for (int i = 0; i < atlasUsed.Count; i++)
            {
                string key = AtlasListOf(atlasUsed[i], atlasUsageRaid);

                if (key == null)
                {
                    continue;
                }

                List<KeyValuePair<string, float>> l;

                if (!lists.TryGetValue(key, out l))
                {
                    lists[key] = l = new List<KeyValuePair<string, float>>();
                }

                l.Add(new KeyValuePair<string, float>(atlasUsed[i], atlasUsedAt[i]));
            }

            var report = new System.Text.StringBuilder();

            // 2026-12-01: an unattended QA client (forced patterns, QA start) reads the lists but does not teach them (--atlas-learn: it does)
            if (atlasUnattended)
            {
                report.Append(" not learned (unattended client)");
            }
            else
            {
                foreach (var kv in lists)
                {
                    report.Append(' ')
                        .Append(kv.Key)
                        .Append("+")
                        .Append(MergeAtlasList(kv.Key, kv.Value))
                        .Append('/')
                        .Append(kv.Value.Count);
                }
            }

            Debug.Log("[ATLAS_POOL] usage raid=" + atlasUsageRaid + " drawn=" + atlasUsed.Count + " lists:" + report + " hits=" + atlasPoolHits + " late=" + atlasPoolLate + " combatLoads=" + atlasLoadsCombat + " combatMs=" + atlasLoadCombatMs.ToString(
                "F0",
                CultureInfo.InvariantCulture));
            atlasUsed.Clear();
            atlasUsedAt.Clear();
            atlasUsedSet.Clear();
        }

        // Unclaimed party skill sheets have their own reservation. A stage change may
        // evict boss art, but should never force a second decode on the first cast.
        static readonly Dictionary<string, Texture2D> skillVram = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, AtlasJob> skillRam = new Dictionary<string, AtlasJob>();
        static readonly HashSet<string> skillReserve = new HashSet<string>();
        static readonly HashSet<string> skillRamOnly = new HashSet<string>();

        void PlanSkillSheets(List<string> critical, HashSet<string> wanted, long dxtBytes)
        {
            var jobs = PlanJobs();
            if (jobs.Contains(CharacterJob.Berserker)) LoadBerserkerPc();
            if (jobs.Contains(CharacterJob.Muse))
            {
                LoadMusePc();
                LoadMuseOriginalArt();
            }

            var effects = new List<BkEffect>();
            var seen = new HashSet<string>();
            foreach (var job in jobs) // own job first
            {
                if (job != CharacterJob.Berserker && job != CharacterJob.Muse) continue;
                foreach (var e in fx.Values)
                {
                    if (e == null || string.IsNullOrEmpty(e.resource)) continue;
                    bool match = job == CharacterJob.Berserker
                        ? e.resource.StartsWith("BerserkerPc/", StringComparison.Ordinal)
                            || (streamActive && atlasUsageRaid == "raid3" && (e.resource.StartsWith("Art/fx/bk_", StringComparison.Ordinal)
                                || e.resource.StartsWith("Art/fx/rv_", StringComparison.Ordinal)))
                        : e.resource.StartsWith("MusePc/", StringComparison.Ordinal)
                            || e.resource.StartsWith("MuseOriginal/", StringComparison.Ordinal);
                    if (match && seen.Add(e.resource)) effects.Add(e);
                }
            }

            foreach (var key in new List<string>(skillVram.Keys))
                if (!seen.Contains(key))
                {
                    Destroy(skillVram[key]);
                    skillVram.Remove(key);
                }
            foreach (var key in new List<string>(skillRam.Keys))
                if (!seen.Contains(key)) skillRam.Remove(key);

            // Leave most VRAM for the level, actors, the transient atlas pool and render targets.
            // With ample system RAM decode the overflow now, upload it only on demand.
            // The 8 GiB test card reached 7 GiB dedicated in the Bakal approach
            // with just the local 1.8 GiB job. Use RAM for the rest of the party.
            long card = Math.Max(0L, SystemInfo.graphicsMemorySize);
            long gpu = (Math.Max(card / 4, card - 6144L) << 20) - Math.Max(dxtBytes, importedPageBytes);
            long ram = Math.Min(5632L, Math.Max(0L, SystemInfo.systemMemorySize - 8192L) / 4) << 20;
            foreach (var kv in sheets)
                if (kv.Value.Texture != null && (kv.Key.StartsWith("BerserkerPc/", StringComparison.Ordinal)
                    || kv.Key.StartsWith("MusePc/", StringComparison.Ordinal) || kv.Key.StartsWith("MuseOriginal/", StringComparison.Ordinal)))
                    gpu -= (long)kv.Value.Texture.width * kv.Value.Texture.height * 4;
            foreach (var t in skillVram.Values) gpu -= (long)t.width * t.height * 4;
            foreach (var item in skillRam.Values) ram -= item.Bytes;

            var required = new HashSet<string>(critical);
            skillReserve.Clear();
            skillRamOnly.Clear();
            int deferred = 0;
            foreach (var e in effects)
            {
                string key = e.resource;
                if (sheets.ContainsKey(key)) continue;
                long bytes = (long)e.width * e.height * 4;
                if (!skillVram.ContainsKey(key) && !skillRam.ContainsKey(key))
                {
                    if (atlasPool.TryGetValue(key, out var t))
                    {
                        atlasPool.Remove(key);
                        atlasPoolBytes -= (long)t.width * t.height * 4;
                        skillVram.Add(key, t);
                        gpu -= bytes;
                    }
                    else if (gpu >= bytes || required.Contains(key)) gpu -= bytes;
                    else if (ram >= bytes)
                    {
                        ram -= bytes;
                        skillRamOnly.Add(key);
                    }
                    else
                    {
                        deferred++;
                        continue;
                    }
                }
                skillReserve.Add(key);
                wanted.Add(key);
                if (required.Add(key)) critical.Add(key);
            }
            Debug.Log("[SKILL_WARM] jobs=" + string.Join(",", jobs) + " png=" + effects.Count
                + " scheduled=" + skillReserve.Count + " deferred=" + deferred + " cpuOnly=" + skillRamOnly.Count
                + " ramMB=" + SystemInfo.systemMemorySize + " vramMB=" + SystemInfo.graphicsMemorySize);
        }

        // ---------- raid loading screen ----------
        public int AtlasPreloadTotal
        {
            get; private set;
        }
        public int AtlasPreloadDone => Mathf.Clamp(AtlasPreloadTotal - Mathf.Max(0, atlasPreloadOpen()), 0, AtlasPreloadTotal);
        Func<int> atlasPreloadOpen = () => 0;
        bool atlasPreloadShown;
        // Everything the raid is known to draw is requested (critical first); the screen waits for the critical set only -- what the
        //  raid drew in its first AtlasCriticalSeconds, the party's looks, and the art the first raid frame reads at once -- until
        //  `deadline` (realtime; set from the server's scene-ready limit). The rest keeps streaming during the raid.
        // ---------- 2026-12-01 stage read-ahead during the raid (see AtlasStamp) ----------
        static readonly Dictionary<string, float> atlasRaidStamp = new Dictionary<string, float>(); // the raid list: resource -> stage x 1000 + seconds
        static readonly List<KeyValuePair<string, float>> atlasRaidPlan = new List<KeyValuePair<string, float>>(); // the same, earliest first
        static readonly HashSet<int> atlasStagesOver = new HashSet<int>();
        static int atlasStageCandidate = -1;
        static float atlasStageCandidateAt, atlasRelieveAt;
        const float AtlasStageEarlySeconds = 20f;

        // Nabel raid: boss x 2 + phase (Anima 1/2, Eldir, Proto, Nabel 1/2 = 0..5; camp / field / mob rooms count to the boss they lead to).
        //  Bakal raid: camp and king's road 0, the dragon dungeons 1..3, Bakal 4.
        int AtlasStageOf()
        {
            if (streamActive && sim.IsTraining) return 0;
            if (streamActive && !sim.IsNabel && sim.BakalLocation == BakalRouteRules.LocBakal
                && (sim.PhaseTransitionActive || sim.Boss.Phase >= 2)) return 5;
            if (sim.IsNabel)
            {
                return Mathf.Clamp(sim.NabelStage, 0, 3) * 2 + (sim.NabelBossPhase == 2 ? 1 : 0);
            }

            return sim.BakalLocation == BakalRouteRules.LocBakal
                ? 4
                : sim.BakalLocation == BakalRouteRules.LocDragon ? 1 + Mathf.Clamp(sim.BakalDragon, 0, 2) : 0;
        }

        // Every frame from SampleFrameRate. A stage counts once the confirmed raid state has shown it for a quarter second (the display
        //  simulation holds default values before the first snapshot).
        void TrackAtlasStage()
        {
            if (!atlasRecording
                || atlasRaidStartAt < 0
                || !inGame
                || sim == null
                || net == null
                || !net.IsDawn
                || net.Dawn == null
                || net.Dawn.ConfirmedTick < 1
                || sim.Mode != EncounterMode.Fighting)
            {
                atlasStageCandidate = -1;
                return;
            }

            float now = Time.realtimeSinceStartup;
            int stage = AtlasStageOf();

            if (streamActive && atlasPoolOn && streamWindow < 0 && stage == atlasStage)
                StreamEnter(stage);

            if (stage == atlasStage)
            {
                atlasStageCandidate = -1;
            }
            else if (stage != atlasStageCandidate)
            {
                atlasStageCandidate = stage;
                atlasStageCandidateAt = now;
            }
            else if (now - atlasStageCandidateAt >= .25f)
            {
                atlasStagesOver.Add(atlasStage);
                atlasStagesOver.Remove(stage);
                atlasStage = stage;
                atlasStageBeganAt = now;
                atlasStageCandidate = -1;

                if (atlasPoolOn)
                {
                    AtlasEnterStage(stage);
                }
            }

            // the budget is full of prepared art while more is waiting: art of stages that are over makes room (twice a second at most)
            if (atlasPoolOn
                && now >= atlasRelieveAt
                && atlasStagesOver.Count > 0
                && atlasWanted.Count + atlasWantedFirst.Count > 0
                && atlasPoolBytes + atlasInflightBytes >= AtlasPoolBudget)
            {
                atlasRelieveAt = now + .5f;
                AtlasReleaseOverStages(256L << 20);
            }
        }

        // A stage begins: its own art goes to the priority queue (earliest first use first), then the first seconds of the next stage
        //  (Nabel raid: the order is fixed); what is still queued for stages that are over goes to the end of the ordinary queue. Jobs
        //  that are not from the raid list (looks, job skills, manifest requests with a callback) keep their place.
        void AtlasEnterStage(int stage)
        {
            // Keep learned timings compatible, but do not promote the entire Bakal stage-4
            // bucket on Ergon entry. ErgonReadAhead promotes the current phase instead.
            if (sim.IsErgon) return;
            if (streamActive)
            {
                StreamEnter(stage);
                return;
            }
            int own = 0, next = 0, moved = 0;
            float from = stage * AtlasStageSpan, to = from + AtlasStageSpan, upTo = sim.IsNabel ? to + AtlasStageEarlySeconds : to;

            foreach (var kv in atlasRaidPlan)
            {
                if (kv.Value < from)
                {
                    continue;
                }

                if (kv.Value >= upTo)
                {
                    break;
                }

                if (RequestAtlas(kv.Key, null, true))
                {
                    if (kv.Value < to)
                    {
                        own++;
                    }
                    else
                    {
                        next++;
                    }
                }
            }

            if (atlasWanted.Count > 1 && atlasStagesOver.Count > 0)
            {
                var keep = new List<AtlasJob>(atlasWanted.Count);
                var last = new List<AtlasJob>();

                foreach (var job in atlasWanted)
                {
                    float stamp;

                    if (!job.Started
                        && job.Ready == null
                        && atlasRaidStamp.TryGetValue(job.Resource, out stamp)
                        && atlasStagesOver.Contains((int)(stamp / AtlasStageSpan)))
                    {
                        last.Add(job);
                    }
                    else
                    {
                        keep.Add(job);
                    }
                }

                if (last.Count > 0)
                {
                    atlasWanted.Clear();

                    foreach (var job in keep)
                    {
                        atlasWanted.Enqueue(job);
                    }

                    foreach (var job in last)
                    {
                        atlasWanted.Enqueue(job);
                    }

                    moved = last.Count;
                }
            }

            Debug.Log("[ATLAS_POOL] stage raid=" + atlasUsageRaid + " stage=" + stage + " raidSeconds=" + (Time.realtimeSinceStartup - atlasRaidStartAt).ToString(
                "F1",
                CultureInfo.InvariantCulture) + " queuedFirst=" + own + " nextStageEarly=" + next + " overStagesLast=" + moved + " late=" + atlasPoolLate + " combatLoads=" + atlasLoadsCombat + " " + AtlasPoolStatus());
        }

        // Prepared (pooled, never drawn) art of stages that are over is destroyed, earliest first, until `room` bytes fit under the budget.
        void AtlasReleaseOverStages(long room)
        {
            int dropped = 0;
            long bytes = 0;

            foreach (var kv in atlasRaidPlan)
            {
                if (atlasPoolBytes + atlasInflightBytes + room <= AtlasPoolBudget)
                {
                    break;
                }

                Texture2D t;

                if (streamActive && (streamKeep.Contains(kv.Key) || streamStage.Contains(kv.Key))) continue;
                if (sim != null && sim.IsErgon && ErgonAtlasPlan.SharedAcrossPhases(kv.Key)) continue;
                if (!atlasStagesOver.Contains((int)(kv.Value / AtlasStageSpan)) || !atlasPool.TryGetValue(kv.Key, out t))
                {
                    continue;
                }

                atlasPool.Remove(kv.Key);
                long b = (long)t.width * t.height * 4;
                atlasPoolBytes -= b;
                atlasReleasedBytes += b;
                bytes += b;
                atlasReleased++;
                Destroy(t);
                dropped++;
            }

            if (dropped > 0)
            {
                Debug.Log("[ATLAS_POOL] stageRelease stage=" + atlasStage + " textures=" + dropped + " MB=" + (bytes >> 20) + " " + AtlasPoolStatus());
            }
        }
        // 2026-12-07 polish round 2: Bakal prelude (camp + king's road, RaidDemoApp.cs camp pump): the opening art of the Bakal stage (stage 4,
        //  first 45 s per the list) goes to the FRONT of the ordinary queue (inside the pool budget, not the 1.5x priority allowance), then
        //  the first 15 s of each dragon stage. When the budget is full and some of it is still unread, pooled art that was prepared but never
        //  drawn is released, latest list time first (never the targets, never the first 15 s of stage 0). Twice a second at most.
        List<string> atlasPreludeTargets;
        float atlasPreludeNextAt;

        void UpdateAtlasPrelude()
        {
            if (!atlasPoolOn || sim == null || sim.IsNabel || sim.IsTraining || !sim.BakalPrelude)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;

            if (atlasPreludeTargets == null)
            {
                atlasPreludeTargets = new List<string>();

                foreach (var kv in atlasRaidPlan)
                {
                    if (kv.Value >= 4 * AtlasStageSpan && kv.Value < 4 * AtlasStageSpan + 45f)
                    {
                        atlasPreludeTargets.Add(kv.Key);
                    }
                }

                for (int st = 1; st <= 3; st++)
                {
                    foreach (var kv in atlasRaidPlan)
                    {
                        if (kv.Value >= st * AtlasStageSpan && kv.Value < st * AtlasStageSpan + 15f)
                        {
                            atlasPreludeTargets.Add(kv.Key);
                        }
                    }
                }

                int requested = 0;

                foreach (var name in atlasPreludeTargets)
                {
                    if (RequestAtlas(name, null, false))
                    {
                        requested++;
                    }
                }

                var front = new List<AtlasJob>();
                var set = new HashSet<string>(atlasPreludeTargets);
                var rest = new List<AtlasJob>();

                foreach (var job in atlasWanted)
                {
                    (set.Contains(job.Resource) ? front : rest).Add(job);
                }

                front.Sort((a, b) => atlasPreludeTargets.IndexOf(a.Resource).CompareTo(atlasPreludeTargets.IndexOf(b.Resource)));
                atlasWanted.Clear();

                foreach (var job in front)
                {
                    atlasWanted.Enqueue(job);
                }

                foreach (var job in rest)
                {
                    atlasWanted.Enqueue(job);
                }

                Debug.Log("[ATLAS_POOL] prelude bakalOpening targets=" + atlasPreludeTargets.Count + " queuedFront=" + front.Count + " requested=" + requested + " " + AtlasPoolStatus());
            }

            if (now < atlasPreludeNextAt)
            {
                return;
            }

            atlasPreludeNextAt = now + .5f;
            int open = 0;

            foreach (var name in atlasPreludeTargets)
            {
                if (!atlasPool.ContainsKey(name) && !AtlasReadyOrGone(name))
                {
                    open++;
                }
            }

            if (open == 0 || atlasReadingJobs.Count > 0 || atlasPoolBytes + atlasInflightBytes < AtlasPoolBudget)
            {
                return;
            }

            var keep = new HashSet<string>(atlasPreludeTargets);
            int dropped = 0;
            long bytes = 0;

            for (int i = atlasRaidPlan.Count - 1; i >= 0 && atlasPoolBytes + atlasInflightBytes + (128L << 20) > AtlasPoolBudget; i--)
            {
                var kv = atlasRaidPlan[i];
                Texture2D t;

                if ((streamActive && streamKeep.Contains(kv.Key)) || keep.Contains(kv.Key) || kv.Value < AtlasCriticalSeconds || !atlasPool.TryGetValue(kv.Key, out t))
                {
                    continue;
                }

                atlasPool.Remove(kv.Key);
                long b = (long)t.width * t.height * 4;
                atlasPoolBytes -= b;
                atlasReleasedBytes += b;
                bytes += b;
                atlasReleased++;
                Destroy(t);
                dropped++;
            }

            if (dropped > 0)
            {
                Debug.Log("[ATLAS_POOL] prelude makeRoom open=" + open + " textures=" + dropped + " MB=" + (bytes >> 20) + " " + AtlasPoolStatus());
            }
        }

        void ResetAtlasStages(string raid)
        {
            atlasPreludeTargets = null;
            atlasPreludeNextAt = 0;
            atlasStage = 0;
            atlasStageBeganAt = -1;
            atlasStageCandidate = -1;
            atlasRelieveAt = 0;
            atlasStagesOver.Clear();
            atlasRaidStamp.Clear();
            ResetContentStream(raid);
            atlasRaidPlan.Clear();

            foreach (var kv in ReadAtlasList(raid))
            {
                if (kv.Value >= 0 && !atlasRaidStamp.ContainsKey(kv.Key))
                {
                    float stamp = streamActive && raid == "raid1" ? StreamStamp(kv.Key, kv.Value) : kv.Value;
                    atlasRaidStamp[kv.Key] = stamp;
                    atlasRaidPlan.Add(new KeyValuePair<string, float>(kv.Key, stamp));
                }
            }

            atlasRaidPlan.Sort((a, b) => a.Value.CompareTo(b.Value));
        }

        // 2026-12-06 no-loading entry (entryOnly, SeamlessEntry): the wait set is only the entry set (AtlasEntrySet: the party's looks, the
        //  local job's cut-ins, the Muse warm-up set, the art LoadNabelArt reads at once) -- both raids open in a non-combat camp, so what the
        //  first 15 s of the learned list say (inflated by eager SheetSoon queues, see NoteAtlasUse) streams in the camp instead. The whole
        //  plan is still requested in its order; decoded pixels are flushed for at most half a second (the screen is black meanwhile).
        System.Collections.IEnumerator PreloadRaidAtlases(string raid, float deadline, bool entryOnly = false)
        {
            SaveAtlasUsage();
            atlasUsageRaid = raid;
            atlasRecording = true;
            atlasRaidStartAt = -1;
            atlasRecordBegin = Time.realtimeSinceStartup;
            ResetAtlasStages(raid);
            long dxtBytes = WarmImportedJobData();
            if (!atlasPoolOn)
            {
                yield break;
            }

            int criticalCount, listed;
            var order = AtlasPlanOrder(raid, out criticalCount, out listed);
            var wanted = new HashSet<string>(order);
            var critical = entryOnly ? AtlasEntrySet(raid) : order.GetRange(0, criticalCount);

            if (streamActive)
                foreach (var key in streamKeep)
                    if (!critical.Contains(key)) critical.Add(key);

            foreach (var name in critical)
            {
                wanted.Add(name);
            }

            // Use the confirmed destination (not the town selection). Unity resource reads
            // stay on its thread; the existing atlas workers receive compressed image bytes.
            var opening = new List<string>();
            PrepareCommonHeal();
            if (commonHeal != null)
            {
                string heal = fx[HealKey].resource;
                wanted.Add(heal);
                opening.Add(heal);
            }
            if (raid == "raid" + ProjectDawn.Combat.RaidCatalog.Ergon)
            {
                // Warm the tracks without starting or switching playback. First LoadSound
                // at the phase-3 cue blocked the update loop for ~200 ms on the test PC.
                if (audioManager != null && !QaHeadlessDummy)
                    foreach (var music in new[] { "bgm_ambient_music_01", "bgm_ambient_music_03",
                        "ergon/bgm_ergon_hermit_1phase", "ergon/bgm_ergon_hermit_2phase",
                        "ergon/bgm_ergon_hermit_2phase_effect", "ergon/bgm_ergon_hermit_3phase" })
                    {
                        var clip = audioManager.LoadSound(music);
                        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                    }
                // PROJECT RULE: build the two small metadata lookups while loading.
                // P3ClipMs and P3Composite retain their lazy path for direct previews.
                if (!QaHeadlessDummy && !LegacyFrameGui)
                {
                    _ = BossViews; // The lazy presenter set owns ErgonView, also on direct phase entry.
                    ErgonView.PreparePhase3Metadata();
                    ErgonView.PrepareGiantAmbience();
                }
                ChangeErgonSegment(ErgonAtlasPlan.Segment.Opening, -1);
                ergonWarmWindow = ErgonAtlasPlan.Window.None;
                foreach (var key in ErgonAtlasPlan.EntryResources(PlanJobs().Contains(CharacterJob.Berserker)))
                {
                    wanted.Add(key);
                    if (!critical.Contains(key)) opening.Add(key);
                }
            }

            // Include the approach mobs even on a character with no learned usage file.
            if (raid == "raid" + ProjectDawn.Combat.RaidCatalog.Bakal)
                foreach (var actor in new[] { "dragonsoldier", "drake", "drakerider", "drakesoldier" })
                    foreach (var move in new[] { "walk", "idle", "attack", "hit", "down" })
                    {
                        string key = "NabelCorridor/" + actor + "_" + move;
                        wanted.Add(key);
                        if (!critical.Contains(key)) critical.Add(key);
                    }
            PlanSkillSheets(critical, wanted, dxtBytes);
            AtlasReleaseExcept(wanted, entryOnly ? "raidEntry" : "raidLoading");

            foreach (var name in critical)
            {
                RequestAtlas(name, null, true);
            }

            foreach (var name in opening) RequestAtlas(name, null, true);

            if (entryOnly)
            {
                foreach (var name in order)
                {
                    RequestAtlas(name, null, false);
                }
            } // already requested ones keep their place
            else
            {
                for (int i = criticalCount; i < order.Count; i++)
                {
                    RequestAtlas(order[i], null, false);
                }
            }

            var open = new List<string>();
            int decodedAtStart = 0;
            AtlasJob startJob;

            foreach (var name in critical)
            {
                if (!AtlasReadyOrGone(name))
                {
                    open.Add(name);

                    if (atlasJobs.TryGetValue(name, out startJob) && startJob.State == 2 && startJob.Pixels != null)
                    {
                        decodedAtStart++;
                    }
                }
            }

            AtlasPreloadTotal = critical.Count + ImportedWarmLeft;
            atlasPreloadOpen = () =>
            {
                int n = ImportedWarmLeft;

                foreach (var name in open)
                {
                    if (!AtlasReadyOrGone(name))
                    {
                        n++;
                    }
                }

                return n;
            };
            atlasPreloadShown = true;
            float begin = Time.realtimeSinceStartup;
            Debug.Log("[ATLAS_POOL] preload begin raid=" + raid + (entryOnly
                ? " entryOnly=True planCritical=" + criticalCount
                : "") + " listed=" + listed + " wanted=" + wanted.Count + " critical=" + critical.Count + " criticalReadyAtStart=" + (critical.Count - open.Count) + " decodedAtStart=" + decodedAtStart + " deadlineS=" + (deadline - begin).ToString(
                    "F1",
                    CultureInfo.InvariantCulture) + " " + AtlasPoolStatus());
            var protect = new HashSet<string>(critical);
            float nextRoom = 0;

            while (atlasPreloadOpen() > 0 && Time.realtimeSinceStartup < deadline)
            {
                // the budget is full (read-ahead from town) while critical atlases are still unread: make room (at most twice a second)
                if (Time.realtimeSinceStartup >= nextRoom
                    && atlasReadingJobs.Count == 0
                    && atlasWork.Count == 0
                    && atlasDecoded.IsEmpty
                    && atlasHeld.Count == 0
                    && atlasPoolBytes + atlasInflightBytes >= AtlasPoolBudget)
                {
                    nextRoom = Time.realtimeSinceStartup + .5f;
                    AtlasMakeRoom(protect, order, 256L << 20);
                }

                if (entryOnly)
                {
                    AtlasHeldFirst(protect); // 2026-12-07 round 3: the entry atlases' uploads before the town's held big ones
                }

                PumpAtlasPool(10f, float.MaxValue, 64);
                PumpImportedDxt(10f);
                yield return null;
            }

            // what is decoded already (town read-ahead kept the big ones decoded in RAM) goes up now, still on the loading screen
            // The entry wait includes decoded RAM reservations as well as uploads. The seamless
            //  path flushes nothing more under the black screen -- the 0.5 s flush of other decoded atlases was most of the 0.51-0.57 s
            //  prepareS of the measurement round; the camp pump takes them.
            float flushUntil = entryOnly ? Time.realtimeSinceStartup : Mathf.Min(deadline, Time.realtimeSinceStartup + 3f);

            while ((!atlasDecoded.IsEmpty || atlasHeld.Count > 0) && Time.realtimeSinceStartup < flushUntil)
            {
                PumpAtlasPool(10f, float.MaxValue, 64);
                yield return null;
            }

            long vram = 0, ram = 0;
            foreach (var t in skillVram.Values) vram += (long)t.width * t.height * 4;
            foreach (var item in skillRam.Values) ram += item.Bytes;
            Debug.Log("[SKILL_WARM] gpuPages=" + skillVram.Count + " gpuMB=" + (vram >> 20)
                + " cpuPages=" + skillRam.Count + " cpuMB=" + (ram >> 20)
                + " dxtMB=" + (importedPageBytes >> 20) + " dxtPending=" + ImportedWarmLeft);
            atlasPreloadShown = false;
            Debug.Log("[ATLAS_POOL] preload raid=" + raid + (entryOnly
                ? " entryOnly=True"
                : "") + " critical=" + AtlasPreloadTotal + " ready=" + AtlasPreloadDone + " seconds=" + (Time.realtimeSinceStartup - begin).ToString(
                "F1",
                CultureInfo.InvariantCulture) + " timedOut=" + (atlasPreloadOpen() > 0) + " threads=" + (atlasThreads != null
                ? atlasThreads.Length
                : 0) + " " + AtlasPoolStatus());
        }
    }
}
