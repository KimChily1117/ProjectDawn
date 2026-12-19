using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class JobFxFrame
        {
            public int sprite, ms;
            public float px, py, sx, sy, rotation;
            public int[] rgba;
            public bool interp, additive;
            public string flip;
        }

        [Serializable]
        sealed class JobFxLayer
        {
            public string path;
            public bool loop;
            public int operation;
            public JobFxFrame[] frames;
            // 2026-12-01 ANI inner loop ([LOOP START] frame .. [LOOP END] frame): frames loopStart..loopStop-1 play loopRepeat + 1 times,
            //  then the following frames; loopStop 0 = none (Tools/BuildPlayableJobEffects.py exports it only for a part with innerLoop)
            public int loopStart, loopStop, loopRepeat;
        }

        [Serializable]
        sealed class JobFxAttachment
        {
            public int start, end, depth;
            public string layer;
        }

        [Serializable]
        sealed class JobFxMotion
        {
            public string job, name, source;
            public int duration;
            public JobFxAttachment[] attachments;
        }

        [Serializable]
        sealed class JobFxPreview
        {
            public string key, job;
            public string[] clips;
        }

        [Serializable]
        sealed class JobFxObject
        {
            public string key, motion, track, trigger, anchor, recordedOverlay, projection;
            public int duration, firstHitMs, delayMs, hitIndex, assimilateMode, thunderMode, chargeRequirement, gateElementMask;
            public float scale, rate;
            public float[] offsetPx, originOffsetPx;
            public bool atZoneCenter, moveWithZone, followParent, perZone, cover, clipByDuration;
            // 2026-11-30 engine-attached effects (Tools/BindEngineEffects.py manual bindings):
            //  anchorSpawn    the caster position is copied when the effect first shows (the engine copies the position at creation)
            //  aimTarget      turned toward the nearest enemy at that moment; stretchPerPx = x scale per px of that distance
            //  localOnly      drawn only on the owner's own screen
            //  untilActionEnd removed when the owner's action (this cast) ends -- phases whose length depends on input
            public bool anchorSpawn, aimTarget, localOnly, untilActionEnd;
            public float stretchPerPx;
            // 2026-12-02 flyMs: the object itself flies in a straight line from its creation point to the aimed target over that many ms
            //  (Dark Tracer bullet 0x6813d17: move struct = const[12] 100 ms on all three axes, type 2 = linear 14731cd90, removed when the queue empties)
            public float flyMs;
            // 2026-12-02 approachPx / approachMs: the object is created that far behind (x, mirrored by the facing) and above (z) its drawn point
            //  and moves in a straight line at constant speed to it over approachMs, turned along that line (Halloween Buster meteor: landing
            public float approachMs;
            public float[] approachPx;
            // 2026-11-30 round 2 triggers:
            //  buffOff      the skill's buff/stance ended (sim event BuffOff: Value = skill, TargetId = owner) -- e.g. Shadow Hiding end
            //  objectEnd    the skill's object was removed without its attack (sim event ObjectEnd) -- e.g. a grade-0 Nen Flower
            //  objectState  an object entered engine state objectState with grade objectGrade (Nen Flower: 3 = start of a grade,
            //               read from RaidSimulation.NenFlowerPresentation); placed at the object, age from that moment
            //  gateElementMask on an action track: drawn only when this cast's gate element matches (checked when it first shows)
            public int objectState, objectGrade;
            //  kept only while the caller reports the object still in objectState; duration 0 = no own end (a looping part)
            public bool whileState;
            //  engine gate index shifts each crystal by 100 ms x index and the target order is unverified); worldOffset = offsetPx
            //  is added as it is, not mirrored by the facing (the crystal spread is a plain x add)
            public bool singleGate, worldOffset;
            // 2026-12-01 casterZ: an anchorSpawn track created at the caster's height (engine: z = caster z + offset, e.g. 광휘의 넨
            public bool casterZ;
            // 2026-12-01 basicStep: a 뇌명 (nenmaster_79) basic-attack track drawn only for the tiger zone of that step
            public int basicStep;
            // 2026-12-01 layer = the original .obj [layer] of an ordinary object track (Tools/BuildPlayableJobEffects.py track_layer):
            //  "normal" = drawn in the y-sorted actor pass at the object's ground y (BeginJobSummons / DrawJobSummonsTo),
            //  "bottom" (and no value) = the floor pass under the actors as before
            public string layer;
            //  y offset such as y+1 at creation): CNRDObjectManager::sort 1459b8d10 sorts ascending on map y + order, stable, and
            //  effects are appended after the characters -> drawn in the y-sorted pass at sort key (ground y, order, creation)
            //  owner by key sign) is given a fraction of a pixel (key x 0.01) so it sits right behind / in front of its owner
            public float order;
            //  pickCount / pickIndex / pickSlot / pickGroup  the engine picks one of pickCount original variants with RAND() per object
            //     (Restraint Vespers A/B/C 146f24df6, Immaculate Death SwordFall1..5 146f224b4 / SwordBottom1..3 146f23082): drawn only
            //     when this cast's pick is pickIndex; pickSlot n > 0 = the n-th of distinct picks, 0 = one independent pick per zone
            //  zoneVariant   drawn only for the cast variant zone.RestoredDarkVariant == zoneVariant (Shadow Harvest air cast)
            //  screenAnchor  cover-layer effect placed at that fraction of the original 1067 x 600 screen (Punishment 145e72249)
            public int pickCount, pickIndex, pickSlot, pickGroup, zoneVariant;
            public bool fixedFacing;
            public float[] screenAnchor;
            //  engine's charge display (CNMage update 143520f20, character layers 145b126e0) is drawn while the cast is HELD after its
            //  cast time: chargePhase 1 = MagicOnCharge (from def.ReleaseAt until def.ChargeFullAt or the release), 2 = MagicFullCharge
            //  (from def.ChargeFullAt until the release); both play on the world clock (speed 100), age from their own start.
            //  The sim extends a hold only for skills with ChargeFullAt > ReleaseAt (UpdateObjectCharge: release = ReleaseAt + held,
            //  held = ActionDuration - Duration); a cast without a hold draws nothing, as in the engine (released in the frame the bar ends).
            //  untilRelease = an action track removed when that release comes (Sunburst's floor layer, removed by sub-state 1).
            public int chargePhase;
            public bool untilRelease;
            //  fadeOutMs [a, b]  the whole track alpha 1 -> 0 linearly between a and b ms of its clock, removed at b (Elemental Curtain)
            //  remoteOnly        drawn only on screens other than the owner's (the opposite of localOnly)
            //  trigger playerState: stateRule marks the rule of the per-player state layer (DrawElementStateTracks): appear / stay / activate /
            //     activateEnd / burnApply (Elemental Chain marks, element markElement, markEntry 4 = the normal-blend dark layer), runeApply /
            //     runeCast / runeOff / runeChangeOn / runeOn / runeChangeOff (Mighty Rune, element runeElement); bothPasses = drawn before and after the body
            //  trigger bodySegment: segments = body segment indices of the owner's action (SkillDef.BodySequence); untilSegmentEnd = removed with it
            //  trigger zoneTick: Arctic Fist ice crystals, one per tick (tickMs, ellipse radius tickRadiusPx / tickRadiusYPx), tickVariant = the ANI
            //  trigger actionEnd: started when the owner's action ends (naturalEnd: only when it ran out)
            //  gateHeightPx / followTarget / alphaCap*  The Gate: lifted over the target (target z + height key + gateHeightPx), re-placed on the
            //     target every frame, alpha capped at 255 x (1 - u)^2 from alphaCapStartMs over alphaCapDurationMs
            //  astralCursor / scaleByAstralRadiusPer  Astral Storm: placed at the caster + cursor, scale = radius / per
            public int[] fadeOutMs, segments;
            public bool remoteOnly, bothPasses, followTarget, untilSegmentEnd, astralCursor, naturalEnd;
            //  14731ce60(0, 6.28, rand() % 100, 99)). The original draws it with rand(); this client uses a fixed seed per cast and flower instead
            //  (project rule: no per-client random), so every screen shows the same turn.
            public bool randomRotation;
            public string stateRule, drawAfter;
            public int markElement,
                markEntry,
                runeElement,
                lastElement,
                gateHeightPx,
                tickMs,
                tickVariant,
                tickRadiusPx,
                tickRadiusYPx,
                alphaCapStartMs,
                alphaCapDurationMs;
            public float scaleByAstralRadiusPer;
            // 2026-12-10 VP-only engine tracks (Tools/BindEngineEffects.py vp_rows, Research/newjob-vp-engine-fx-20261210/SPEC.md):
            //  vp 1 / 2   drawn only when the caster chose that VP for the skill (RaidVpEffects.Choice); 0 = always
            //  replaces   base track ids of the same skill (wildcard *) not drawn for a cast with that VP; "client:" entries name
            //             hand-coded drawings that were removed in code and are ignored here
            //  2026-12-10 round 3 (SPEC.md section 7):
            //  elementPotential 1 / 2   a zone track drawn only for a cast with / without Elemental Potential (the engine picks the
            //             ...P_00 path from the object's creation flag, AttackZone.RestoredElementPotential)
            //  a vp zone track is also drawn for the hand-drawn VP objects (CustomElementObject): Arctic Fist VP2 floor layers, scaled with
            //             the pillar by ElementTrackScale (zone half size / skill half size = the charge scale 1.00..1.20)
            //  trigger objectState 2 on nenmaster_110 = the 광룡십삼장 VP2 clone entering state 2 (UpdateNenDragonCloneTracks)
            //  round 4: hitBranch 1 / 2 on a darktemplar_71 action track = 다크 크루얼 VP2 success / fail (RaidSimulation.DarkCruelVp2State,
            //             decided when the 480 ms first body ends = the track's delayMs)
            public int vp, elementPotential, hitBranch;
            public string[] replaces;
            // 2026-12-10 round 5 (SPEC.md section 9): trigger zoneScatter = engine-timed random spawns around a zone object, started
            //  leadMs (firstHitMs) before zone hit 0 (RaidDemoApp.ElementEvolution StartElementScatter); trigger clientDrawn = the ANI only
            //  scatter [tickMs, ticks, perTick, radiusPx]   timer 140149400(tickMs, ticks, 1, 1): fires at once, then every tickMs
            //  scatterScale [min %, range]   scatterFall [ms, xMin, xRange, zMin, zRange]   scatterY [range, minus]
            //  scatterPartScale [min %, range] + scatterEveryMs   the lantern's particle timer   scatterRole   which engine object the row is
            public int[] scatter, scatterScale, scatterFall, scatterY, scatterPartScale;
            public int scatterEveryMs;
            public string scatterRole;
            [NonSerialized] public int index, darkEvolution;
            // bit v set = a vp-v track of the same skill replaces this base track (computed in ReadImportedVpReplacements)
            [NonSerialized] public int vpHiddenMask;
        }
        const int ImportedBuffOffBinding = -1000,
            ImportedObjectEndBinding = -1001,
            ImportedSegmentBinding = -1002,
            ImportedActionEndBinding = -1003;
        readonly List<JobFxObject> importedStateTracks = new List<JobFxObject>();
        bool importedStateMarks, importedStateRunes, importedStateSpheres;
        readonly float[] importedRuneOnSeconds = { .66f, .66f, .66f, .66f };

        static int ImportedObjectStateBinding(int state, int grade) => -2000 - 10 * state - grade;

        sealed class ImportedObjectTrack
        {
            public JobFxObject source;
            public CharacterJob job;
            public int room, facing, owner, sequence, zoneId;
            public float zoneAge, airHeight;
            public Vector2 at;
            public float started, rate, scale, offsetScale;
            public bool shown;
            public float aimDeg, stretch = 1f;
            public Vector2 flyDelta;
            public int target = int.MinValue;
            public Vector2 cursor;
            public float radius; // The Gate target / Astral Storm cursor
            public int seed; // randomRotation: (owner, sequence, discriminator) hash
            // round 5 zoneScatter instance: lifeMs = own lifetime (ANI repeats every loopMs), fallPx (x behind, z above) covered in fallMs
            public float lifeMs, loopMs, fallMs;
            public Vector2 fallPx;
            public long serial; // r5 creation order (first visible frame) for same-key ties, like the engine's append order
        }
        long importedTrackSerial;
        readonly Dictionary<(string key, int index), List<JobFxObject>> importedObjects =
            new Dictionary<(string, int), List<JobFxObject>>();
        readonly Dictionary<(int owner, int sequence, int track, int zone), ImportedObjectTrack> importedObjectTracks =
            new Dictionary<(int, int, int, int), ImportedObjectTrack>();
        readonly HashSet<(int, int, int, int)> importedLiveObjects = new HashSet<(int, int, int, int)>();
        readonly List<(int, int, int, int)> importedExpired = new List<(int, int, int, int)>();
        RaidSimulation importedLastSim;
        float importedLastTime;

        [Serializable]
        sealed class JobRecordedBody
        {
            public string key;
            public bool preferred;
            public int durationMs;
            public int[] ms, frames;
        }
        readonly Dictionary<string, JobRecordedBody> jobRecordedBodies = new Dictionary<string, JobRecordedBody>();

        int ImportedRecordedBody(string key, float seconds)
        {
            ReadJobEffects();
            JobRecordedBody track;

            if (!jobRecordedBodies.TryGetValue(key, out track) || !track.preferred || track.ms.Length == 0)
            {
                return -1;
            }

            float ms = seconds * 1000;

            if (ms < track.ms[0] || ms >= track.durationMs)
            {
                return -1;
            }

            int i = Array.BinarySearch(track.ms, Mathf.FloorToInt(ms));
            return track.frames[i < 0 ? ~i - 1 : i];
        }

        [Serializable]
        sealed class JobFxDoc
        {
            public string[] imageNames;
            public int[] imageFrames;
            public JobRecordedBody[] recordedBodies;
            public JobFxObject[] objects;
            public JobFxMotion[] motions;
            public JobFxLayer[] layers;
            public JobFxPreview[] preview;
            public int[] sprites;
        }
        bool jobFxRead;
        JobFxDoc jobFx;
        readonly Dictionary<string, JobFxMotion> importedStacks = new Dictionary<string, JobFxMotion>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, JobFxLayer> importedLayers = new Dictionary<string, JobFxLayer>();
        readonly Dictionary<string, JobFxPreview> importedPreviews = new Dictionary<string, JobFxPreview>();
        readonly Dictionary<int, Texture2D> importedPages = new Dictionary<int, Texture2D>();
        readonly Dictionary<int, int> importedPageUse = new Dictionary<int, int>();
        readonly List<int> importedColdPages = new List<int>();
        Material jobAdditive;
        string jobPreviewKey = "";
        int jobPreviewIndex;
        float jobPreviewStart;

        void ReadJobEffects()
        {
            if (jobFxRead)
            {
                return;
            }

            jobFxRead = true;

            try
            {
                jobFx = JsonUtility.FromJson<JobFxDoc>(File.ReadAllText(ImportedJobPath("original-effects.json")));

                if (jobFx.recordedBodies != null)
                {
                    foreach (var b in jobFx.recordedBodies)
                    {
                        jobRecordedBodies[b.key] = b;
                    }
                }

                if (jobFx.objects != null)
                {
                    for (int i = 0; i < jobFx.objects.Length; i++)
                    {
                        var item = jobFx.objects[i];
                        item.index = i;
                        List<JobFxObject> tracks;

                        if (item.trigger == "playerState")
                        {
                            importedStateTracks.Add(item);

                            if (item.stateRule == "appear")
                            {
                                importedStateMarks = true;
                            }

                            if (item.stateRule == "runeOff")
                            {
                                importedStateRunes = true;
                            }

                            if (item.stateRule == "sphereLoop")
                            {
                                importedStateSpheres = true;
                            }

                            if (item.stateRule == "runeChangeOn" && item.runeElement >= 0 && item.runeElement < 4)
                            {
                                importedRuneOnSeconds[item.runeElement] = item.duration * .001f;
                            }

                            continue;
                        }

                        var binding = (item.key, item.trigger == "contact" ? -3 - item.hitIndex : item.trigger == "skillEvent" ? -2 : item.trigger == "action" ? -1 :
                            item.trigger == "bodySegment" ? ImportedSegmentBinding : item.trigger == "actionEnd" ? ImportedActionEndBinding :
                            item.trigger == "buffOff" ? ImportedBuffOffBinding : item.trigger == "objectEnd" ? ImportedObjectEndBinding :
                            item.trigger == "objectState" ? ImportedObjectStateBinding(item.objectState, item.objectGrade) : item.hitIndex);

                        if (!importedObjects.TryGetValue(binding, out tracks))
                        {
                            importedObjects[binding] = tracks = new List<JobFxObject>();
                        }

                        tracks.Add(item);
                    }
                }

                foreach (var motion in jobFx.motions)
                {
                    importedStacks[motion.job + "/" + motion.name] = motion;
                }

                ReadImportedVpReplacements();
                ReadDarkEvolutionTracks();

                foreach (var layer in jobFx.layers)
                {
                    importedLayers[layer.path] = layer;
                }

                foreach (var preview in jobFx.preview)
                {
                    if (preview.clips.Length > 0)
                    {
                        importedPreviews[preview.key] = preview;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("Playable job effects: " + e.Message);
            }
        }
        // 2026-11-30: pages are GPU-ready DXT5 files (Tools/BuildJobFxDxt.py). A worker thread reads them; the main thread only
        //  uploads (about 1 ms a page, a quarter of the RGBA memory). The PNG read (45-70 ms a page, Player.log [JOB_FX] sync) is the
        //  fallback when a .dxt5 file is missing. Pages stay while the job-effect budget allows and leave least-recently-drawn first.
        // The three imported jobs share pages. A large card can keep all of them.
        long ImportedPageBudget => (SystemInfo.graphicsMemorySize >= 7680 ? 2496L : 1280L) << 20;
        long importedPageBytes;
        readonly Dictionary<int, long> importedPageSize = new Dictionary<int, long>();
        readonly Dictionary<int, float> importedPageSeen = new Dictionary<int, float>();
        readonly System.Collections.Concurrent.ConcurrentQueue<int> importedDxtWanted = new System.Collections.Concurrent.ConcurrentQueue<int>();
        readonly System.Collections.Concurrent.ConcurrentQueue<KeyValuePair<int, byte[]>> importedDxtRead = new System.Collections.Concurrent.ConcurrentQueue<KeyValuePair<int, byte[]>>();
        readonly HashSet<int> importedDxtQueued = new HashSet<int>();
        readonly System.Threading.SemaphoreSlim importedDxtSignal = new System.Threading.SemaphoreSlim(0);
        System.Threading.Thread importedDxtThread;
        string importedDxtFolder;
        int importedDxtState; // 0 unknown, 1 DXT5 files present, -1 PNG only
        int importedDxtUploads, importedDxtSyncReads;

        bool ImportedDxt
        {
            get
            {
                if (importedDxtState == 0)
                {
                    importedDxtFolder = Path.Combine(Application.streamingAssetsPath, "PlayableJobs");
                    importedDxtState = File.Exists(Path.Combine(importedDxtFolder, "original-fx-0.dxt5")) ? 1 : -1;
                    Debug.Log("[JOB_FX] dxt5=" + (importedDxtState > 0));
                }

                return importedDxtState > 0;
            }
        }

        static byte[] ReadDxtFile(string folder, int n)
        {
            var blocks = IndexedBC7("S/PlayableJobs/original-fx-" + n + ".png");
            if (blocks != null) return blocks;
            string path = Path.Combine(folder, "original-fx-" + n + ".dxt5");

            if (!File.Exists(path))
            {
                return null;
            }

            byte[] all = File.ReadAllBytes(path);
            return all.Length > 12 && all[0] == (byte)'D' && all[1] == (byte)'X' && all[2] == (byte)'T' && all[3] == (byte)'5' ? all : null;
        }

        void ImportedDxtWorker()
        {
            string folder = importedDxtFolder;

            while (true)
            {
                importedDxtSignal.Wait();
                int n;

                while (importedDxtWanted.TryDequeue(out n))
                {
                    byte[] data = null;

                    try
                    {
                        data = ReadDxtFile(folder, n);
                    }
                    catch (Exception) { }

                    importedDxtRead.Enqueue(new KeyValuePair<int, byte[]>(n, data));
                }
            }
        }

        // Ask the reader thread for a page (no-op when it is resident or already asked).
        void WantImportedPage(int n)
        {
            if (!ImportedDxt)
            {
                return;
            }

            Texture2D t;

            if (importedPages.TryGetValue(n, out t) && t != null || !importedDxtQueued.Add(n))
            {
                return;
            }

            if (importedDxtThread == null)
            {
                importedDxtThread = new System.Threading.Thread(ImportedDxtWorker)
                {
                    IsBackground = true,
                    Name = "Dawn job fx reader",
                    Priority = System.Threading.ThreadPriority.BelowNormal
                };
                importedDxtThread.Start();
            }

            importedDxtWanted.Enqueue(n);
            importedDxtSignal.Release();
        }

        Texture2D UploadDxtPage(int n, byte[] all)
        {
            int w = BitConverter.ToInt32(all, 4), h = BitConverter.ToInt32(all, 8);
            if (all[0] == (byte)'B')
            {
                var page = UploadBC7(all, true);
                if (page != null)
                {
                    KeepImportedPage(n, page, (long)page.width * page.height);
                    importedDxtUploads++;
                    bc7Job++;
                }
                return page;
            }
            var t = new Texture2D(w, h, TextureFormat.DXT5, false);
            var raw = t.GetRawTextureData<byte>();

            if (all.Length - 12 < raw.Length)
            {
                Destroy(t);
                return null;
            }

            Unity.Collections.NativeArray<byte>.Copy(all, 12, raw, 0, raw.Length);
            t.Apply(false, true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            KeepImportedPage(n, t, (long)w * h);
            importedDxtUploads++;
            return t;
        }

        void KeepImportedPage(int n, Texture2D t, long bytes)
        {
            TrimImportedPages(bytes);
            importedPages[n] = t;
            importedPageSize[n] = bytes;
            importedPageBytes += bytes;
            importedPageSeen[n] = Time.realtimeSinceStartup;
        }

        // Make room for `need` more bytes: drop the least recently drawn pages, never one drawn in the last two seconds.
        void TrimImportedPages(long need)
        {
            while (importedPageBytes + need > ImportedPageBudget)
            {
                int oldest = -1;
                float at = Time.realtimeSinceStartup - 2f;

                foreach (var kv in importedPageSeen)
                {
                    Texture2D have;

                    if (kv.Value < at && importedPages.TryGetValue(kv.Key, out have) && have != null)
                    {
                        oldest = kv.Key;
                        at = kv.Value;
                    }
                }

                if (oldest < 0)
                {
                    return;
                }

                Destroy(importedPages[oldest]);
                importedPages.Remove(oldest);
                importedPageBytes -= importedPageSize[oldest];
                importedPageSize.Remove(oldest);
                importedPageSeen.Remove(oldest);
                importedPageUse.Remove(oldest);
            }
        }

        // Main thread, once a frame (RaidDemoApp.Update, the raid loading screen): upload what the reader finished, within `budgetMs`.
        void PumpImportedDxt(float budgetMs)
        {
            FillImportedWarm();
            if (importedDxtRead.IsEmpty)
            {
                return;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            KeyValuePair<int, byte[]> item;

            while (watch.Elapsed.TotalMilliseconds < budgetMs && importedDxtRead.TryDequeue(out item))
            {
                importedDxtQueued.Remove(item.Key);
                Texture2D have;

                if (item.Value == null || importedPages.TryGetValue(item.Key, out have) && have != null)
                {
                    continue;
                }

                UploadDxtPage(item.Key, item.Value);
            }
        }

        Texture2D ImportedFxPage(int n)
        {
            Texture2D t;
            importedPageUse[n] = Time.frameCount;
            importedPageSeen[n] = Time.realtimeSinceStartup;

            if (importedPages.TryGetValue(n, out t) && t != null)
            {
                return t;
            }

            importedAsked.Remove(n);

            if (ImportedDxt)
            {
                // Not read ahead in time: read it here (a few ms, no decode) rather than skip the frame.
                try
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var all = ReadDxtFile(importedDxtFolder, n);

                    if (all != null && (t = UploadDxtPage(n, all)) != null)
                    {
                        importedDxtSyncReads++;

                        if (watch.Elapsed.TotalMilliseconds > 4)
                        {
                            Debug.Log("[JOB_FX] dxt sync page=" + n + " ms=" + watch.Elapsed.TotalMilliseconds.ToString(
                                "F1",
                                System.Globalization.CultureInfo.InvariantCulture) + " sync=" + importedDxtSyncReads + " uploads=" + importedDxtUploads);
                        }

                        return t;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("Playable job effect page " + n + ": " + e.Message);
                }
            }

            // PNG fallback (no .dxt5 for this page)
            if (TakePooledAtlas(JobFxPageKey(n), out t))
            {
                KeepImportedPage(n, t, (long)t.width * t.height * 4);
                importedPooledPages++;
                return t;
            }

            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                t = new Texture2D(2, 2, TextureFormat.RGBA32, false);

                if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref t, File.ReadAllBytes(ImportedJobPath("original-fx-" + n + ".png"))))
                {
                    Destroy(t);
                    importedPages[n] = null;
                    return null;
                }

                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Bilinear;
                KeepImportedPage(n, t, (long)t.width * t.height * 4);
                importedSyncPages++;
                Debug.Log("[JOB_FX] sync page=" + n + " ms=" + watch.Elapsed.TotalMilliseconds.ToString(
                    "F1",
                    System.Globalization.CultureInfo.InvariantCulture) + " pooled=" + importedPooledPages + " sync=" + importedSyncPages);
                return t;
            }
            catch (Exception e)
            {
                Debug.LogError("Playable job effect atlas " + n + ": " + e.Message);
            }

            importedPages[n] = null;
            return null;
        }

        // Bound the reader backlog separately from the resident DXT cache.
        readonly Queue<int> importedWarm = new Queue<int>();
        int ImportedWarmLeft => importedWarm.Count + importedDxtQueued.Count;

        void FillImportedWarm()
        {
            while (importedWarm.Count > 0 && importedDxtQueued.Count < 12)
                WantImportedPage(importedWarm.Dequeue());
        }

        long WarmImportedJobData()
        {
            importedWarm.Clear();
            var jobs = PlanJobs();
            if (QaHeadlessDummy || !jobs.Exists(IsImportedJob)) return 0;

            ReadJobEffects();
            FindRecordedOverlay(null);
            if (IsImportedJob(LocalJob)) ImportedAppearance(LocalJob);
            if (jobFx == null || jobFx.motions == null || !ImportedDxt) return 0;

            var seen = new HashSet<int>();
            long bytes = 0;
            int deferred = 0;
            foreach (var partyJob in jobs)
            {
                if (!IsImportedJob(partyJob)) continue;
                string job = JobKey(partyJob);
                var count = new Dictionary<int, int>();
                foreach (var motion in jobFx.motions)
                {
                    if (motion.job != job) continue;
                    foreach (int page in StackPages(motion))
                    {
                        count.TryGetValue(page, out int c);
                        count[page] = c + 1;
                    }
                }

                var pages = new List<int>(count.Keys);
                pages.Sort((x, y) => count[y] != count[x] ? count[y].CompareTo(count[x]) : x.CompareTo(y));
                foreach (int page in pages)
                {
                    if (!seen.Add(page)) continue;
                    // A 2048-square DXT5 page takes at most 4 MiB.
                    long size = importedPageSize.TryGetValue(page, out long resident) ? resident : 4L << 20;
                    if (bytes + size > ImportedPageBudget)
                    {
                        deferred++;
                        continue;
                    }
                    bytes += size;
                    if (resident > 0) importedPageSeen[page] = Time.realtimeSinceStartup;
                    else importedWarm.Enqueue(page);
                }
            }
            Debug.Log("[JOB_FX] party pages=" + seen.Count + " queued=" + importedWarm.Count + " deferred=" + deferred);
            FillImportedWarm();
            return bytes;
        }

        static string JobFxPageKey(int n) => "file:PlayableJobs/original-fx-" + n;
        int importedPooledPages, importedSyncPages;
        // Pages asked from the pool and not drawn yet. Capped so job effects cannot use up the fight's read-ahead allowance.
        const int ImportedAskedLimit = 16;
        readonly HashSet<int> importedAsked = new HashSet<int>();
        readonly List<int> importedAskedGone = new List<int>();
        readonly Dictionary<JobFxMotion, int[]> importedStackPages = new Dictionary<JobFxMotion, int[]>();
        readonly Dictionary<JobFxMotion, int> importedStackSeen = new Dictionary<JobFxMotion, int>();

        // The pages a motion's layers use, in the order the motion first shows them.
        int[] StackPages(JobFxMotion stack)
        {
            int[] pages;

            if (importedStackPages.TryGetValue(stack, out pages))
            {
                return pages;
            }

            var first = new Dictionary<int, int>();

            foreach (var link in stack.attachments)
            {
                JobFxLayer layer;

                if (!importedLayers.TryGetValue(link.layer, out layer))
                {
                    continue;
                }

                int at = link.start;

                foreach (var f in layer.frames)
                {
                    if (f.sprite >= 0)
                    {
                        int page = jobFx.sprites[7 * f.sprite], known;

                        if (!first.TryGetValue(page, out known) || at < known)
                        {
                            first[page] = at;
                        }
                    }

                    at += f.ms;
                }
            }

            pages = new int[first.Count];
            first.Keys.CopyTo(pages, 0);
            Array.Sort(pages, (a, b) => first[a] != first[b] ? first[a].CompareTo(first[b]) : a.CompareTo(b));
            return importedStackPages[stack] = pages;
        }

        // Called while a motion is drawn: when it starts (or after a pause) its pages are read and decoded off the main thread.
        void RequestStackPages(JobFxMotion stack)
        {
            int seen;
            bool running = importedStackSeen.TryGetValue(stack, out seen) && Time.frameCount - seen <= 2;
            importedStackSeen[stack] = Time.frameCount;

            if (running && Time.frameCount % 30 != 0)
            {
                return;
            }

            if (ImportedDxt)
            {
                foreach (int page in StackPages(stack))
                {
                    WantImportedPage(page);
                }

                return;
            }

            if (importedAsked.Count > 0)
            {
                importedAskedGone.Clear();

                foreach (int page in importedAsked)
                {
                    string key = JobFxPageKey(page);

                    if (AtlasReadyOrGone(key) && !atlasPool.ContainsKey(key))
                    {
                        importedAskedGone.Add(page);
                    }
                }

                foreach (int page in importedAskedGone)
                {
                    importedAsked.Remove(page);
                }
            }

            foreach (int page in StackPages(stack))
            {
                Texture2D loaded;

                if (importedPages.TryGetValue(page, out loaded) && loaded != null || importedAsked.Contains(page))
                {
                    continue;
                }

                if (importedAsked.Count >= ImportedAskedLimit)
                {
                    break;
                }

                if (RequestAtlasFile(JobFxPageKey(page), ImportedJobPath("original-fx-" + page + ".png")))
                {
                    importedAsked.Add(page);
                }
            }
        }

        // the nearest enemy in the track's room at its first visible frame: angle in screen degrees (facing-relative) and stretch
        void ImportedAim(ImportedObjectTrack t)
        {
            Vector2 from = ImportedTrackAt(t), best = from;
            float bestD = float.MaxValue;

            if (t.room == sim.BossRoomId && sim.Boss.Hp > 0 && !sim.BossUntargetable)
            {
                float d = ((Vector2)sim.CurrentBossHurtCentre - from).sqrMagnitude;

                if (d < bestD)
                {
                    bestD = d;
                    best = sim.CurrentBossHurtCentre;
                }
            }

            foreach (var o in sim.NabelObjectives)
            {
                if (o.RoomId != t.room || o.Hp <= 0)
                {
                    continue;
                }

                float d = ((Vector2)o.Position - from).sqrMagnitude;

                if (d < bestD)
                {
                    bestD = d;
                    best = o.Position;
                }
            }

            if (bestD == float.MaxValue)
            {
                return;
            }

            var a = ScreenPoint(from);
            var b = ScreenPoint(best);
            var dir = b - a;

            if (dir.sqrMagnitude < 1f)
            {
                return;
            }

            float deg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            t.aimDeg = t.facing > 0 ? deg : deg - 180f;
            t.flyDelta = dir;

            if (t.source.stretchPerPx > 0)
            {
                t.stretch = Mathf.Max(.01f, dir.magnitude / 1.15f * t.source.stretchPerPx);
            }
        }

        // [LOOP START] .. [LOOP END] N: the section plays N + 1 times, then the frames after it (engine-confirmed, ani-inner-loop-rule)
        static float InnerLoopTime(JobFxLayer layer, float ms)
        {
            float pre = 0, sec = 0;

            for (int i = 0; i < layer.frames.Length; i++)
            {
                if (i < layer.loopStart)
                {
                    pre += layer.frames[i].ms;
                }
                else if (i < layer.loopStop)
                {
                    sec += layer.frames[i].ms;
                }
            }

            if (sec <= 0f || ms < pre + sec)
            {
                return ms;
            }

            float r = ms - pre - sec, more = layer.loopRepeat * sec;
            return r < more ? pre + r % sec : pre + sec + (r - more);
        }

        void DrawImportedLayers(
            CharacterJob job,
            string motion,
            float seconds,
            Vector2 foot,
            float scale,
            int facing,
            Color tint,
            bool front,
            float aimDeg = 0f,
            float stretch = 1f,
            float alphaCap = 1f)
        {
            if (!ProjectDawn.View.WorldDraw.Painting)
            {
                return;
            }

            ReadJobEffects();
            JobFxMotion stack;

            if (!importedStacks.TryGetValue(JobKey(job) + "/" + motion, out stack))
            {
                return;
            }

            RequestStackPages(stack);

            foreach (var link in stack.attachments)
            {
                float ms = seconds * 1000 - link.start;
                JobFxLayer layer;

                if (ms < 0
                    || link.end > 0 && seconds * 1000 >= link.end
                    || (link.depth >= 0) != front
                    || !importedLayers.TryGetValue(link.layer, out layer)
                    || layer.frames.Length == 0)
                {
                    continue;
                }

                if (layer.loopStop > 0)
                {
                    ms = InnerLoopTime(layer, ms);
                }
                else if (layer.loop)
                {
                    int duration = 0;

                    foreach (var f in layer.frames)
                    {
                        duration += f.ms;
                    }

                    if (duration > 0)
                    {
                        ms %= duration;
                    }
                }

                int index = 0;

                while (index < layer.frames.Length - 1 && ms >= layer.frames[index].ms)
                {
                    ms -= layer.frames[index].ms;
                    index++;
                }

                var frame = layer.frames[index];
                var next = layer.frames[Mathf.Min(index + 1, layer.frames.Length - 1)];

                if (frame.sprite < 0)
                {
                    continue;
                }

                int i = 7 * frame.sprite;
                float u = frame.interp ? Mathf.Clamp01(ms / Mathf.Max(1, frame.ms)) : 0;
                var rate = new Vector2(Mathf.Lerp(frame.sx, next.sx, u), Mathf.Lerp(frame.sy, next.sy, u));

                // A collapsed ANI layer has no drawable area at this time, including interpolated zero crossings.
                if (rate.x == 0f || rate.y == 0f || stretch == 0f || scale == 0f)
                {
                    continue;
                }

                var r = jobFx.sprites;
                var page = ImportedFxPage(r[i]);

                if (page == null)
                {
                    continue;
                }

                var uv = new Rect(
                    r[i + 1] / (float)page.width,
                    1 - (r[i + 2] + r[i + 4]) / (float)page.height,
                    r[i + 3] / (float)page.width,
                    r[i + 4] / (float)page.height);
                float x = Mathf.Lerp(frame.px, next.px, u), y = Mathf.Lerp(frame.py, next.py, u);
                var rect = new Rect(foot.x + (x + r[i + 5]) * scale, foot.y + (y + r[i + 6]) * scale, r[i + 3] * scale, r[i + 4] * scale);

                if (galleryOriginalDraws && jobFx.imageFrames != null && frame.sprite * 2 + 1 < jobFx.imageFrames.Length)
                {
                    CaptureOriginalSkillDraw(jobFx.imageNames[jobFx.imageFrames[frame.sprite * 2]], jobFx.imageFrames[frame.sprite * 2 + 1],
                                        motion, foot, scale, facing, x, y);
                }

                var saved = GUI.matrix;
                var old = GUI.color;

                try
                {
                    // Local-space composition, AlsCompose order: FLIP TYPE, then IMAGE ROTATE / IMAGE RATE
                    // ([OPERATION] 1 = rate first), then the caster's facing. The call made last acts first.
                    if (aimDeg != 0)
                    {
                        RotateLocal(aimDeg, foot); // 2026-11-30 aimed engine effects: world rotation, then the stretch along the aim
                    }

                    if (stretch != 1f)
                    {
                        ScaleLocal(new Vector2(stretch, 1), foot);
                    }

                    if (facing < 0)
                    {
                        ScaleLocal(new Vector2(-1, 1), foot);
                    }

                    float angle = -Mathf.Lerp(frame.rotation, next.rotation, u) * Mathf.Rad2Deg;

                    if (layer.operation == 1 && angle != 0)
                    {
                        RotateLocal(angle, foot);
                    }

                    ScaleLocal(rate, foot);

                    if (layer.operation != 1 && angle != 0)
                    {
                        RotateLocal(angle, foot);
                    }

                    if (!string.IsNullOrEmpty(frame.flip))
                    {
                        ScaleLocal(
                            new Vector2(
                                frame.flip == "ALL" || frame.flip == "HORIZON" ? -1 : 1,
                                frame.flip == "ALL" || frame.flip == "VERTICAL" ? -1 : 1),
                            foot);
                    }

                    var color = new Color(Mathf.Lerp(
                        frame.rgba[0],
                        next.rgba[0],
                        u) / 255f, Mathf.Lerp(frame.rgba[1], next.rgba[1], u) / 255f,
                                            Mathf.Lerp(
                                                frame.rgba[2],
                                                next.rgba[2],
                                                u) / 255f, Mathf.Lerp(frame.rgba[3], next.rgba[3], u) / 255f) * tint;

                    if (alphaCap < 1f)
                    {
                        color.a = Mathf.Min(color.a, alphaCap * tint.a);
                    }

                    if (frame.additive)
                    {
                        if (jobAdditive == null)
                        {
                            var sh = Resources.Load<Shader>("Shaders/AlphaAdditive");

                            if (sh != null)
                            {
                                jobAdditive = new Material(sh);
                            }
                        }

                        if (jobAdditive != null)
                        {
                            WorldDraw.DrawTexture(rect, page, uv, 0, 0, 0, 0, color, jobAdditive);
                        }
                    }
                    else
                    {
                        GUI.color = color;
                        WorldDraw.DrawTextureWithTexCoords(rect, page, uv, true);
                    }
                }
                finally
                {
                    GUI.color = old;
                    GUI.matrix = saved;
                }
            }
        }

        float ImportedPartyEffectAlpha(int owner) => FxAlphaFor(owner); // 2026-12-06 option window 캐릭터 / 파티원 스킬 이펙트 투명도 (was 1 / .25)
        // 2026-12-01 one of item.pickCount original variants for this cast: a deterministic stand-in for the engine's per-object RAND()
        //  (148e8ec00, which is not synchronised between clients either). pickSlot 0 = an independent pick per zone; pickSlot n = the
        //  n-th element of one shuffle per cast (distinct picks: Immaculate Death re-rolls an index another sword already has).
        static int ImportedPick(int owner, AttackZone zone, JobFxObject item)
        {
            uint h = (uint)(owner + 1) * 73856093u ^ (uint)zone.SourceAction * 19349663u ^ (uint)item.pickGroup * 83492791u;

            if (item.pickSlot <= 0)
            {
                h ^= (uint)zone.Id * 2654435761u;
            }

            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            int n = Mathf.Min(item.pickCount, 16);

            if (item.pickSlot <= 0)
            {
                return (int)(h % (uint)n);
            }

            ulong order = 0;

            for (int i = 0; i < n; i++)
            {
                order |= (ulong)i << (4 * i); // identity, 4 bits an entry
            }

            for (int i = 0; i < item.pickSlot && i < n; i++)
            { // Fisher-Yates prefix up to the wanted slot
                h = h * 1664525u + 1013904223u;
                int j = i + (int)((h >> 8) % (uint)(n - i));
                ulong a = order >> (4 * i) & 15UL, b = order >> (4 * j) & 15UL;
                order = order & ~(15UL << (4 * i)) & ~(15UL << (4 * j)) | b << (4 * i) | a << (4 * j);
            }

            return (int)(order >> (4 * Mathf.Min(item.pickSlot - 1, n - 1)) & 15UL);
        }

        // a point of the original 1067 x 600 screen (fractions) in this client's screen: the DnfUi mapping (800 x 600 UI space centred
        //  in that screen, RaidDemoApp.EldirNumbers.cs)
        static Vector2 ImportedScreenPoint(float fx, float fy) => DnfUi(fx * 1067f - 133.5f, fy * 600f);

        // 2026-12-01 Shadow Hiding loop = body motion 0xba ATShadowHidingBottomLoop_00.ani with its .als (the avatar is not drawn:
        //  avatardrawexception.etc [invalid frames] -1). false when the effect data has no "@hide/loop" stack (older data).
        bool DrawDarkHideLoop(PlayerState p, float age, Vector2 foot)
        {
            ReadJobEffects();

            if (!importedStacks.ContainsKey("darktemplar/@hide/loop"))
            {
                return false;
            }

            DrawImportedLayers(
                CharacterJob.FemaleDarkTemplar,
                "@hide/loop",
                Mathf.Repeat(age, 3.6f),
                foot,
                1.15f,
                p.Facing,
                new Color(1, 1, 1, ImportedPartyEffectAlpha(p.Id)),
                true);
            return true;
        }
        readonly Dictionary<int, int> darkMirrorSince = new Dictionary<int, int>();

        Vector2 ImportedTrackAt(ImportedObjectTrack t)
        {
            Vector2 at = t.source.followParent && t.owner < sim.Players.Count ? (Vector2)sim.Players[t.owner].Position : t.at;
            float[] offset = t.source.originOffsetPx;

            if (offset != null && offset.Length == 2)
            {
                at += new Vector2(offset[0] * t.facing * 1.15f / 56f, offset[1] * 1.15f / 32f);
            }

            return at;
        }

        Vector2 ImportedZonePosition(JobFxObject item, AttackZone zone)
        {
            Vector2 at = item.atZoneCenter ? zone.Center : zone.Center - zone.Offset;

            if (item.projection == "darkRayMuzzle")
            {
                at.x -= zone.HalfSize.x * zone.Facing;
            }

            if (item.projection == "nenChargeBall")
            {
                at.x -= RaidSimulation.NenBallBoxOffsetPx(zone) * zone.Facing / RaidPcSkills.PxX;
            }

            return at;
        }

        // 2026-12-10 VP-only engine tracks: mark every base track (vp 0) that a vp track of the same skill names in its replaces
        void ReadImportedVpReplacements()
        {
            if (jobFx.objects == null)
            {
                return;
            }

            var byKey = new Dictionary<string, List<JobFxObject>>();

            foreach (var item in jobFx.objects)
            {
                if (!byKey.TryGetValue(item.key, out var list))
                {
                    byKey[item.key] = list = new List<JobFxObject>();
                }

                list.Add(item);
            }

            foreach (var item in jobFx.objects)
            {
                if (item.vp <= 0 || item.replaces == null)
                {
                    continue;
                }

                foreach (var pattern in item.replaces)
                {
                    if (string.IsNullOrEmpty(pattern) || pattern.StartsWith("client:", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var match = new System.Text.RegularExpressions.Regex(
                        "^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$");
                    bool any = false;

                    foreach (var other in byKey[item.key])
                    {
                        if (other.vp == 0 && other.track != null && match.IsMatch(other.track))
                        {
                            other.vpHiddenMask |= 1 << item.vp;
                            any = true;
                        }
                    }

                    if (!any)
                    {
                        Debug.LogWarning("[JOBFX] VP track " + item.track + " replaces " + pattern + ": no base track");
                    }
                }
            }
        }

        // true = not drawn for this cast: a vp track whose VP the caster did not choose, or a base track replaced by the chosen VP
        static bool ImportedVpHidden(PlayerState owner, SkillDef def, JobFxObject item)
        {
            if (item.vp == 0 && item.vpHiddenMask == 0)
            {
                return false;
            }

            int choice = RaidVpEffects.Choice(owner, def.Id);
            return item.vp != 0 ? choice != item.vp : choice > 0 && (item.vpHiddenMask & (1 << choice)) != 0;
        }

        void UpdateImportedTracks(
            PlayerState owner,
            int sequence,
            SkillDef def,
            AttackZone zone,
            CombatEvent castEvent = null,
            bool contact = false)
        {
            if (!contact && castEvent == null && UpdateNenEvolutionArt(owner, def, zone))
            {
                return;
            }

            List<JobFxObject> definitions;

            if (def == null)
            {
                return;
            }

            // hand-drawn VP objects (RaidDemoApp.ElementEvolution): their base tracks are not drawn, the engine's own vp tracks are
            bool customObject = zone != null && CustomElementObject(def.SourceListIndex, zone.ElementEvolution);

            int trackHit = zone != null && def.SourceListIndex == 111 && zone.ElementEvolution == 1 && zone.HitIndex == 1
                ? def.Hits.Length - 1
                : zone?.HitIndex ?? -1;

            if (def == null
                || def.Key == "elementalist_56"
                || !importedObjects.TryGetValue(
                    (def.Key, contact ? -3 - castEvent.HitIndex : castEvent != null ? -2 : zone == null ? -1 : trackHit),
                    out definitions))
            {
                return;
            }

            foreach (var item in definitions)
            {
                if (customObject && item.vp == 0)
                {
                    continue;
                }

                if (item.trigger == "zoneTick")
                {
                    if (zone != null)
                    {
                        StartImportedField(owner, sequence, def, zone, item);
                    }

                    continue;
                }

                if (item.trigger == "clientDrawn")
                {
                    continue; // drawn by RaidDemoApp.ElementEvolution (초월의 크리스탈 VP2 runes)
                }

                if (item.trigger == "zoneScatter")
                {
                    if (zone != null && !ImportedVpHidden(owner, def, item))
                    {
                        StartElementScatter(owner, sequence, def, zone, item);
                    }

                    continue;
                }

                if (ImportedVpHidden(owner, def, item))
                {
                    continue;
                }

                if (item.elementPotential != 0 && (zone == null || zone.RestoredElementPotential != (item.elementPotential == 1)))
                {
                    continue;
                }

                if (item.hitBranch != 0 && (zone != null || owner.ActionSequence != sequence || RaidSimulation.DarkCruelVp2State(owner) != item.hitBranch))
                {
                    continue;
                }

                // vp tracks are the engine's own VP drawing: the hand-made Dark Templar VP rules apply to the base tracks only
                if (item.vp == 0 && def.OwnerJob == CharacterJob.FemaleDarkTemplar && !DarkEvolutionTrack(owner, def, zone, item))
                {
                    continue;
                }

                if (zone != null
                    && (zone.RestoredAssimilate != item.assimilateMode || def.Key == "elementalist_307" && item.track == "crystal" || def.Key == "elementalist_111" && zone.ElementEvolution == 1 && item.track == "curtain-circle"))
                {
                    continue;
                }

                if (item.basicStep != 0 && (zone == null || zone.Skill != (int)SkillId.Basic || zone.PlainBasicStep != item.basicStep))
                {
                    continue;
                }

                if (zone != null && item.zoneVariant != 0 && zone.RestoredDarkVariant != item.zoneVariant)
                {
                    continue;
                }

                if (zone != null && item.pickCount > 1 && ImportedPick(owner.Id, zone, item) != item.pickIndex)
                {
                    continue;
                }

                if (zone != null && def.Key == "elementalist_55" && zone.RestoredElementPotential != (item.thunderMode == 1))
                {
                    continue;
                }

                // Night Hollow: the engine draws ElementalPotential/Shockwave2_dodge under EP, not Shockwave1_dodge (EP variant out of scope)
                if (zone != null
                    && def.Key == "elementalist_58"
                    && zone.RestoredElementPotential
                    && item.track != null
                    && item.track.Contains("shockwave1_dodge"))
                {
                    continue;
                }

                if (zone != null && item.gateElementMask != 0 && RaidSimulation.GateElementMask(zone) != item.gateElementMask)
                {
                    continue;
                }

                if (zone != null && item.singleGate && !zone.RestoredSingleGate)
                {
                    continue;
                }

                // Keep Out: the A path (hit 1) exists only after a grab; until the sensor (hit 0) is resolved both paths still exist
                if (zone != null && def.Key == "elementalist_365" && zone.HitIndex == 1 && ImportedKeepOutUnresolved(zone))
                {
                    continue;
                }

                if (zone != null && item.chargeRequirement != 0 &&
                                    (zone.RestoredChargeFraction >= .9999f) != (item.chargeRequirement == 2))
                {
                    continue;
                }

                bool attachedToAction = item.trigger == "action";
                float chargeAge = 0f;

                if (attachedToAction && (item.chargePhase != 0 || item.untilRelease))
                {
                    float held = Mathf.Max(
                        0f,
                        owner.ActionDuration - def.Duration),
                        release = def.ReleaseAt + held,
                        heldAt = owner.ActionElapsed;
                    bool canCharge = def.ChargeFullAt > def.ReleaseAt;

                    if (heldAt > release + .0001f)
                    {
                        continue;
                    }

                    if (item.chargePhase == 1)
                    {
                        if (!canCharge || held <= .0001f || heldAt < def.ReleaseAt || heldAt >= def.ChargeFullAt)
                        {
                            continue;
                        }

                        chargeAge = heldAt - def.ReleaseAt;
                    }
                    else if (item.chargePhase == 2)
                    {
                        if (!canCharge || held <= .0001f || heldAt < def.ChargeFullAt)
                        {
                            continue;
                        }

                        chargeAge = heldAt - def.ChargeFullAt;
                    }
                }

                int discriminator = item.perZone && zone != null ? zone.Id : -1;
                int trackSequence = sequence;

                if (contact)
                {
                    trackSequence = ~Mathf.RoundToInt((sim.Elapsed - castEvent.Age) / RaidSimulation.FixedStep);
                    discriminator = castEvent.TargetId;

                    // Mob events encode the objective ID in the authoritative feedback key.
                    if (castEvent.Kind == "NabelMobHit" && castEvent.FeedbackKey.StartsWith("mob/", StringComparison.Ordinal))
                    {
                        int separator = castEvent.FeedbackKey.IndexOf('/', 4), mob;

                        if (separator > 4 && int.TryParse(castEvent.FeedbackKey.Substring(4, separator - 4), out mob))
                        {
                            discriminator = -1000 - mob;
                        }
                    }
                }

                var id = (owner.Id, trackSequence, item.index, discriminator);
                ImportedObjectTrack active;

                if (importedObjectTracks.TryGetValue(id, out active))
                {
                    if (zone != null)
                    {
                        if (def.OwnerJob == CharacterJob.FemaleElementalist)
                        {
                            active.scale = item.scale * ElementTrackScale(owner, def, zone, item);
                        }

                        active.zoneAge = zone.Age;

                        if (!item.casterZ)
                        {
                            active.airHeight = ImportedZoneAirHeight(zone, item);
                        }

                        if (item.moveWithZone)
                        {
                            active.at = ImportedZonePosition(item, zone);
                        }
                    }

                    importedLiveObjects.Add(id);
                    continue;
                }

                float age = (castEvent != null
                    ? castEvent.Age
                    : attachedToAction
                        ? (item.chargePhase != 0 ? chargeAge : owner.ActionElapsed)
                        : zone.Age + item.firstHitMs * .001f) - item.delayMs * .001f;

                // The Gate cast_<element>_cast: the element is known once a direction was chosen (it is stored on this cast's gates)
                if (attachedToAction && item.gateElementMask != 0 && (age < 0 || ImportedActionGateMask(owner) != item.gateElementMask))
                {
                    continue;
                }

                float sourceRate = Mathf.Max(.01f, item.rate);

                if (age < 0 && zone != null || ImportedClipped(item) && age * sourceRate >= item.duration * .001f)
                {
                    continue;
                }

                float playback = Mathf.Max(
                    .01f,
                    castEvent != null || item.chargePhase != 0 ? 1f : attachedToAction ? owner.ActionRate : zone.PlaybackRate);
                float range = zone != null
                    && def.ChargeFullAt > 0
                    && item.hitIndex >= 0
                    && item.hitIndex < def.Hits.Length
                    && def.Hits[item.hitIndex].Half.x > 0 ?
                    Mathf.Clamp(zone.HalfSize.x / def.Hits[item.hitIndex].Half.x, 1f, def.FullChargeScale) : 1f;

                if (item.projection == "darkMirrorBurst" && zone != null)
                {
                    range = zone.HalfSize.x / 5.13392857f;
                }

                if (zone != null && def.OwnerJob == CharacterJob.FemaleElementalist)
                {
                    range = ElementTrackScale(owner, def, zone, item);
                }

                if (item.projection == "nenChargeBall")
                {
                    range = 1f; // Its source size is constant while the hitbox animates.
                }

                float offsetScale = 1f;

                if (zone != null && def.Key == "nenmaster_67")
                {
                    int grade = RaidSimulation.NenFlowerGrade(zone.RestoredNenFlowerPower);

                    if (grade == 0)
                    {
                        continue;
                    }

                    offsetScale = grade == 3 ? 1f / .6f : grade == 2 ? .8f / .6f : 1f;
                    range *= offsetScale;
                }

                Vector2 position = castEvent != null
                    ? (Vector2)castEvent.Position
                    : zone == null ? (Vector2)owner.Position : ImportedZonePosition(item, zone);
                importedObjectTracks.Add(id, new ImportedObjectTrack
                {
                    source = item,
                    job = owner.Job,
                    room = zone == null ? owner.RoomId : zone.RoomId,
                    facing = item.fixedFacing ? 1 : castEvent != null ? castEvent.Facing : zone == null ? owner.Facing : zone.Facing,
                    owner = owner.Id,
                    sequence = sequence,
                    zoneId = zone == null ? -1 : zone.Id,
                    zoneAge = zone == null ? 0 : zone.Age,
                    at = position,
                    airHeight = zone != null ? ImportedZoneAirHeight(zone, item) : 0,
                    target = zone != null ? zone.TargetId : int.MinValue,
                    started = sim.Elapsed - age / playback,
                    rate = playback * sourceRate,
                    scale = item.scale * range,
                    offsetScale = offsetScale,
                    stretch = item.projection == "darkRayMuzzle" ? 1f / item.scale : 1f
                });
                importedLiveObjects.Add(id);
            }
        }

        // the track's height above the floor (source px; drawn x 1.15): the Air Lantern origin, or a falling The Gate crystal's sim z
        //  (2026-11-30 engine fall: zone.GateZ is map px from the floor -> / 1.15 so the drawn offset equals the map height)
        //  so the lift is GateZ0 + gateHeightPx - 100); unknown target key (GateZ0 < 0) = not drawn (-1e6); followTarget tracks are lifted per frame
        static bool ImportedClipped(JobFxObject s) => (!s.moveWithZone || s.clipByDuration)
            && !(s.duration == 0 && (s.untilActionEnd || s.untilSegmentEnd));

        static float ImportedZoneAirHeight(AttackZone zone, JobFxObject item) =>
            item.gateHeightPx > 0 && zone.RestoredGate ? (item.followTarget
                ? 0f
                : zone.GateZ0 < 0f ? -1e6f : (zone.GateZ0 + item.gateHeightPx - 100f) / 1.15f) :
            zone.RestoredAirLantern ? zone.RestoredLanternHeightPx : zone.RestoredGate
                && zone.GateIndex >= 0
                && item.moveWithZone ? zone.GateZ / 1.15f :
            SkillBook.Valid((SkillId)zone.Skill) && SkillBook.Get((SkillId)zone.Skill).CasterLift != null
                ? zone.BoxHeightPx / 1.15f
                : 0f;
        bool ImportedKeepOutUnresolved(AttackZone zone)
        {
            foreach (var z in sim.Zones)
            {
                if (z.FromPlayer
                    && z.OwnerId == zone.OwnerId
                    && z.SourceAction == zone.SourceAction
                    && z.Skill == zone.Skill
                    && z.HitIndex == 0)
                {
                    return true;
                }
            }

            return false;
        }

        // The element mask of the owner's current The Gate cast, read from its gates (0 when this cast has no gate).
        int ImportedActionGateMask(PlayerState owner)
        {
            foreach (var z in sim.Zones)
            {
                if (z.RestoredGate && z.FromPlayer && z.OwnerId == owner.Id && z.SourceAction == owner.ActionSequence)
                {
                    return RaidSimulation.GateElementMask(z);
                }
            }

            return 0;
        }

        // Tracks keyed on a moment that is not a zone or the owner's action (buffOff / objectEnd / objectState): placed at `at`,
        //  `age` seconds after that moment. One instance per (owner, sequence, track, discriminator).
        //  inState: the object is still in that state; whileState tracks are started / kept only then
        void StartImportedMomentTracks(
            PlayerState owner,
            int sequence,
            SkillDef def,
            int binding,
            int discriminator,
            float age,
            Vector2 at,
            int facing,
            int room,
            bool inState = true)
        {
            List<JobFxObject> definitions;

            if (def == null || !importedObjects.TryGetValue((def.Key, binding), out definitions))
            {
                return;
            }

            foreach (var item in definitions)
            {
                if (item.whileState && !inState || ImportedVpHidden(owner, def, item))
                {
                    continue;
                }

                var id = (owner.Id, sequence, item.index, discriminator);

                if (importedObjectTracks.ContainsKey(id))
                {
                    importedLiveObjects.Add(id);
                    continue;
                }

                float local = age - item.delayMs * .001f, rate = Mathf.Max(.01f, item.rate);

                if ((!item.whileState || item.duration > 0) && local * rate >= item.duration * .001f)
                {
                    continue;
                }

                importedObjectTracks.Add(id, new ImportedObjectTrack
                {
                    source = item,
                    job = owner.Job,
                    room = room,
                    facing = facing < 0 ? -1 : 1,
                    owner = owner.Id,
                    sequence = sequence,
                    zoneId = -1,
                    at = at,
                    started = sim.Elapsed - local,
                    rate = rate,
                    scale = item.scale,
                    offsetScale = 1f,
                    seed = unchecked(owner.Id * 73856093 ^ sequence * 19349663 ^ discriminator * 83492791)
                });
                importedLiveObjects.Add(id);
            }
        }

        //  object enters state 2 at its creation when it stands on the floor and adds LightDragonThirteenVpStartDust_00 at its own position
        //  (floor layer, rate 100). Read-only use of the sim clone (PlayerState.NenDragonClone*): objectState 2 tracks of nenmaster_110.
        SkillDef nenDragonSkill;
        bool nenDragonLooked;

        void UpdateNenDragonCloneTracks()
        {
            if (!nenDragonLooked)
            {
                nenDragonLooked = true;

                foreach (var d in SkillBook.All)
                {
                    if (d != null && d.Key == "nenmaster_110")
                    {
                        nenDragonSkill = d;
                        break;
                    }
                }
            }

            if (nenDragonSkill == null || !importedObjects.ContainsKey((nenDragonSkill.Key, ImportedObjectStateBinding(2, 0))))
            {
                return;
            }

            foreach (var p in sim.Players)
            {
                if (p.Job != CharacterJob.FemaleNenMaster || p.Departed || !p.NenDragonCloneGrounded || !sim.NenDragonCloneAlive(p))
                {
                    continue;
                }

                StartImportedMomentTracks(
                    p,
                    ~p.NenDragonCloneBornTick,
                    SkillBook.Get(nenDragonSkill.Id, p.Job),
                    ImportedObjectStateBinding(2, 0),
                    -1,
                    (sim.TickIndex - p.NenDragonCloneBornTick) * RaidSimulation.FixedStep,
                    (Vector2)p.NenDragonClonePos,
                    p.NenDragonCloneFacing,
                    p.NenDragonCloneRoom);
            }
        }

        // randomRotation: rand() % 100 -> lerp(0, 2pi, r / 99) in the engine; here r comes from the track's seed (degrees)
        static float SeededRotationDeg(int seed)
        {
            uint h = unchecked((uint)seed * 2654435761u);
            h ^= h >> 15;
            h = unchecked(h * 2246822519u);
            h ^= h >> 13;
            return (h % 100u) / 99f * 360f;
        }

        void DrawImportedWorldObjects(bool cover)
        {
            if (!cover)
            {
                importedYSorted.Clear();
            }

            if (!ProjectDawn.View.WorldDraw.Painting || sim == null)
            {
                return;
            }

            if (importedObjectTracks.Count == 0 && !sim.Players.Exists(p => IsImportedJob(p.Job)))
            {
                return;
            }

            if (!cover)
            {
                ReadJobEffects();

                // A replay replaces its snapshot on every sample. Only a seek
                // or rewind invalidates effects that span consecutive frames.
                if (importedLastSim == null || (forestReader == null && importedLastSim != sim) || sim.Elapsed < importedLastTime)
                {
                    importedObjectTracks.Clear();
                    importedFields.Clear();
                    elementScatters.Clear();
                    importedActionMemo.Clear();
                    elementStates.Clear();
                }

                importedLastSim = sim;
                importedLastTime = sim.Elapsed;
                importedLiveObjects.Clear();

                foreach (var owner in sim.Players)
                {
                    if (!owner.Departed
                        && owner.Hp > 0
                        && owner.ActionDuration > 0
                        && owner.ActionElapsed < owner.ActionDuration
                        && IsImportedJob(owner.Job))
                    {
                        var running = SkillBook.Get(owner.ActiveSkill, owner.Job);
                        UpdateImportedTracks(owner, owner.ActionSequence, running, null);
                        UpdateImportedSegments(owner, running);
                    }
                }

                UpdateImportedActionEnds();
                UpdateImportedFields();
                UpdateElementScatters();
                UpdateNenDragonCloneTracks();

                foreach (var ev in sim.Events)
                {
                    if (ev.Kind == "BuffOff" || ev.Kind == "ObjectEnd")
                    {
                        if (ev.TargetId < 0 || ev.TargetId >= sim.Players.Count)
                        {
                            continue;
                        }

                        var who = sim.Players[ev.TargetId];
                        int id = Mathf.RoundToInt(ev.Value);

                        if (!IsImportedJob(who.Job) || id < SkillBook.LegacySkillCount || id >= SkillBook.Count)
                        {
                            continue;
                        }

                        int endTick = Mathf.RoundToInt((sim.Elapsed - ev.Age) / RaidSimulation.FixedStep);
                        StartImportedMomentTracks(who, ~endTick, SkillBook.Get((SkillId)id, who.Job),
                            ev.Kind == "BuffOff"
                                ? ImportedBuffOffBinding
                                : ImportedObjectEndBinding, ev.Kind == "BuffOff" ? -1 : ev.HitIndex,
                            ev.Age, (Vector2)ev.Position, ev.Facing, ev.RoomId);
                        continue;
                    }

                    if (ev.Kind == "NabelMobHit" || ev.Kind == "Damage" && ev.TargetId < 0)
                    {
                        if (ev.SourceId < 0 || ev.SourceId >= sim.Players.Count || ev.Skill < SkillBook.LegacySkillCount ||
                            ev.Skill >= SkillBook.Count || ev.Value <= 0)
                        {
                            continue;
                        }

                        var source = sim.Players[ev.SourceId];
                        var spell = SkillBook.Get((SkillId)ev.Skill, source.Job);

                        if (!importedObjects.ContainsKey((spell.Key, -3 - ev.HitIndex)))
                        {
                            continue;
                        }

                        var origin = sim.Zones.Find(z => z.FromPlayer && z.OwnerId == source.Id && z.SourceAction == ev.SourceAction &&
                                                    z.Skill == ev.Skill && z.HitIndex == ev.HitIndex && z.RoomId == ev.RoomId);

                        // Match the authoritative specialization. A late snapshot may no longer contain its hit zone.
                        if (origin != null)
                        {
                            UpdateImportedTracks(source, ev.SourceAction, spell, origin, ev, true);
                        }

                        continue;
                    }

                    if (ev.Kind != "Skill" || ev.TargetId < 0 || ev.TargetId >= sim.Players.Count)
                    {
                        continue;
                    }

                    var owner = sim.Players[ev.TargetId];
                    int skill = Mathf.RoundToInt(ev.Value);

                    if (!IsImportedJob(owner.Job) || skill < 0 || skill >= SkillBook.Count)
                    {
                        continue;
                    }

                    int castTick = Mathf.RoundToInt((sim.Elapsed - ev.Age) / RaidSimulation.FixedStep);
                    UpdateImportedTracks(owner, ~castTick, SkillBook.Get((SkillId)skill, owner.Job), null, ev);
                }

                foreach (var zone in sim.Zones)
                {
                    if (!zone.FromPlayer
                        || zone.HitIndex < 0
                        || zone.Skill < 0
                        || zone.Skill >= SkillBook.Count
                        || zone.OwnerId < 0
                        || zone.OwnerId >= sim.Players.Count)
                    {
                        continue;
                    }

                    var owner = sim.Players[zone.OwnerId];

                    if (IsImportedJob(owner.Job) && !RaidSimulation.IsSmallDragonZone(zone))
                    {
                        UpdateImportedTracks(owner, zone.SourceAction, SkillBook.Get((SkillId)zone.Skill, owner.Job), zone);
                    }

                    if (zone.Age >= 0f && RaidSimulation.IsSmallDragonZone(zone))
                    {
                        UpdateSmallDragonBursts(owner, zone); // 2026-12-10 광룡십삼장 ExplosionSmall_02 at each dragon's target
                    }

                    // 2026-12-01 뇌명 basic attacks (tiger zones, PlainBasicStep 20..26): the engine attaches NenMonsterWhiteTigerAttack*_00
                    if (owner.Job == CharacterJob.FemaleNenMaster && zone.Skill == (int)SkillId.Basic && zone.PlainBasicStep >= 20 && zone.PlainBasicStep <= 26 &&
                        NenTigerSkill() != null)
                    {
                        UpdateImportedTracks(owner, zone.SourceAction, NenTigerSkill(), zone);
                    }

                    if (owner.Job == CharacterJob.FemaleNenMaster && zone.Skill >= SkillBook.LegacySkillCount)
                    {
                        //  grade 0 adds SeedCover_Front/Bottom, grade g adds NenFlower<g>StartCover_00 (age = time in that grade)
                        var spell = SkillBook.Get((SkillId)zone.Skill, owner.Job);
                        ProjectDawn.Combat.RaidVector flowerAt = default(ProjectDawn.Combat.RaidVector);
                        int grade = 0;
                        float flowerAge = 0f, gradeAge = 0f, endAge = 0f;
                        //  round 4: effects attached to the flower (StartCover, Loop_Bottom) die on its next state change (1469dd690):
                        //  state 3 = gradeAge < start ANI length, state 4 = after it, until a grade rise (3 again) or the End clip (5)
                        bool flowerShown = spell.Key == "nenmaster_67"
                            && sim.NenFlowerPresentation(zone, out flowerAt, out grade, out flowerAge, out gradeAge, out endAge);

                        // 2026-12-03 Throw.ani: the seed's own animation (nenflowerseed_00) has the marker CreateThrowEffect on its frame 1 (50 ms);
                        //  handler 140b9bd20 adds nenflower/throw.ani at the seed object (1469a5820) with a random turn. The seed flies for 0.5 s
                        //  (state 2), so the effect stays where the seed was at 50 ms.
                        if (flowerShown && flowerAge >= .05f)
                        {
                            StartImportedMomentTracks(
                                owner,
                                zone.SourceAction,
                                spell,
                                ImportedObjectStateBinding(2, 0),
                                zone.Id,
                                flowerAge - .05f,
                                (Vector2)sim.NenFlowerAnchorAtAge(zone, .05f),
                                zone.Facing,
                                zone.RoomId);
                        }

                        if (flowerShown && flowerAge >= .5f)
                        {
                            float birth = flowerBirthDurations[grade];
                            StartImportedMomentTracks(owner, zone.SourceAction, spell, ImportedObjectStateBinding(
                                3,
                                grade), zone.Id, gradeAge, (Vector2)flowerAt, zone.Facing, zone.RoomId,
                                endAge < 0 && gradeAge < birth);

                            if (endAge < 0 && gradeAge >= birth)
                            {
                                StartImportedMomentTracks(
                                    owner,
                                    zone.SourceAction,
                                    spell,
                                    ImportedObjectStateBinding(4, grade),
                                    zone.Id,
                                    gradeAge - birth,
                                    (Vector2)flowerAt,
                                    zone.Facing,
                                    zone.RoomId);
                            }
                        }
                    }
                }
            }

            if (cover)
            {
                foreach (var p in sim.Players)
                {
                    DrawNenGreatDragon(p); // 2026-12-10 광룡십삼장 great dragon, attached to the caster / the VP2 clone
                }

                foreach (var zone in sim.Zones)
                {
                    DrawNenEvolutionTravel(zone);

                    if (zone.RoomId != ViewedRoom || !RaidSimulation.IsSmallDragonZone(zone) ||
                        zone.Age < -.08f || zone.Age >= 0f)
                    {
                        continue;
                    }

                    DrawSmallDragonLanding(zone);
                }
            }

            if (cover)
            {
                foreach (var impact in sim.Events)
                {
                    if (impact.Skill < SkillBook.LegacySkillCount || impact.Skill >= SkillBook.Count || impact.Value <= 0 ||
                        impact.Age < 0 || impact.Age >= FxSpan(.58f) || impact.RoomId != ViewedRoom ||
                        !(impact.Kind == "NabelMobHit" || impact.Kind == "Damage" && impact.TargetId < 0))
                    {
                        continue;
                    }

                    var skill = SkillBook.Get((SkillId)impact.Skill);

                    if (skill.Key != "elementalist_16")
                    {
                        continue;
                    }

                    DrawImportedLayers(CharacterJob.FemaleElementalist, "@source/passiveobject/character/mage/animation/basicelement/frosthead/frosthead_hit.ani",
                                        FxAge(impact.Age), ScreenPoint(impact.Position), 1.15f, impact.Facing, new Color(
                                            1,
                                            1,
                                            1,
                                            ImportedPartyEffectAlpha(impact.SourceId)), true); // 2026-12-03 effect playback rate
                }
            }

            //  buffed character with order +1 / -1; 145ffb0d0 swaps them for BuffLoopFront_00 / BuffLoopBack_00 when the 300 ms start
            //  animation has ended): y-sorted right in front of / behind the character while the sim's mirror buff is on
            if (!cover)
            {
                foreach (var p in sim.Players)
                {
                    int since;

                    if (p.Departed || p.Hp <= 0 || p.RestoredDarkMirrorCharges <= 0 || p.RestoredDarkMirrorUntil <= sim.TickIndex)
                    {
                        darkMirrorSince.Remove(p.Id);
                        continue;
                    }

                    if (!darkMirrorSince.TryGetValue(p.Id, out since) || since > sim.TickIndex)
                    {
                        darkMirrorSince[p.Id] = since = sim.TickIndex;
                    }

                    if (p.RoomId != ViewedRoom)
                    {
                        continue;
                    }

                    float buffAge = (sim.TickIndex - since) * RaidSimulation.FixedStep;
                    bool looping = buffAge >= FxSpan(.3f); // 2026-12-03 effect playback rate: the 300 ms start animation plays over 300 ms / rate
                    var ground = (Vector2)p.Position;
                    var foot = ScreenPoint(ground);
                    foot.y -= RaidSimulation.PlayerHeightPx(p);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        importedYSorted.Add(new JobWorldActor
                        {
                            motion = side > 0
                                ? (looping ? "@mirror/buffloopfront" : "@mirror/buffstartfront")
                                : (looping ? "@mirror/buffloopback" : "@mirror/buffstartback"),
                            at = ground,
                            sortY = ground.y - side / RaidPcSkills.PxY,
                            serial = ++importedTrackSerial,
                            age = looping ? FxAge(buffAge) - .3f : FxAge(buffAge),
                            facing = p.Facing,
                            track = true,
                            foot = foot,
                            job = CharacterJob.FemaleDarkTemplar,
                            scale = 1.15f,
                            stretch = 1f,
                            alpha = ImportedPartyEffectAlpha(p.Id)
                        });
                    }
                }
            }

            //  buff display table): looped on the character while the tiger stance is on -- front over the body, back under it
            foreach (var p in sim.Players)
            {
                if (p.Departed || p.Hp <= 0 || p.RoomId != ViewedRoom || !RaidNenTiger.Active(p))
                {
                    continue;
                }

                string buffMotion = NenTigerBuffMotion(cover
                    ? "nenmaster_79_eng_nenmonsterwhitetigerbufffront_00"
                    : "nenmaster_79_eng_nenmonsterwhitetigerbuffback_00");

                if (buffMotion == null)
                {
                    continue;
                }

                var foot = ScreenPoint(p.Position);
                foot.y -= RaidSimulation.PlayerHeightPx(p);
                DrawImportedLayers(
                    CharacterJob.FemaleNenMaster,
                    buffMotion,
                    FxAge(sim.Elapsed),
                    foot,
                    1.15f,
                    p.Facing,
                    new Color(1, 1, 1, ImportedPartyEffectAlpha(p.Id)),
                    true);
            }

            DrawElementEvolutionObjects(cover);
            importedExpired.Clear();

            foreach (var pair in importedObjectTracks)
            {
                var t = pair.Value;
                float age = (sim.Elapsed - t.started) * t.rate;
                // 2026-12-03 effect playback rate (RaidDemoApp.EffectPlayback.cs): the frames of every imported effect object are picked from
                //  frameAge (age x rate). A free-standing object's visible window (clip length cut, fade-out, alpha cap) is stretched by the
                //  same factor (cutAge); an object bound to a sim zone / state / action keeps its sim lifetime and just plays slower.
                //  Flight / approach movement stays on the sim clock (age) so a projectile still reaches the place its hit is computed for.
                bool simBound = t.source.moveWithZone
                    || t.source.whileState
                    || t.source.chargePhase != 0
                    || t.source.untilRelease
                    || t.source.untilSegmentEnd
                    || t.source.untilActionEnd;
                // Body-attached awakening layers already use the caster's clock, including PlayerTempo.
                // Applying the optional FX slowdown again pushes the foreground past the finishing pose.
                bool awakeningLayer = t.source.key == "nenmaster_121" && t.source.trigger == "action" && t.source.followParent;
                if (awakeningLayer && t.owner >= 0 && t.owner < sim.Players.Count)
                {
                    var actor = sim.Players[t.owner];
                    if (actor.ActionSequence == t.sequence && actor.ActionElapsed < actor.ActionDuration)
                    {
                        age = (actor.ActionElapsed - t.source.delayMs * .001f) * Mathf.Max(.01f, t.source.rate);
                        t.started = sim.Elapsed - age / Mathf.Max(.01f, t.rate);
                    }
                }
                float frameAge = awakeningLayer ? age : FxAge(age), cutAge = simBound ? age : frameAge;

                if ((t.source.moveWithZone || t.source.whileState || t.source.chargePhase != 0 || t.source.untilRelease || t.source.untilSegmentEnd) && !importedLiveObjects.Contains(pair.Key) ||
                   (t.lifeMs > 0f
                       ? age * 1000f >= t.lifeMs
                       : ImportedClipped(t.source) && (!t.source.whileState || t.source.duration > 0) && cutAge >= t.source.duration * .001f))
                {
                    importedExpired.Add(pair.Key);
                    continue;
                }

                if (t.lifeMs > 0f && t.loopMs > 0f && age > 0f)
                { // zoneScatter object ([LOOP] 1 ANI for its own lifetime, on the sim clock like its movement)
                    frameAge = age % (t.loopMs * .001f);
                }

                if (age < 0)
                {
                    if ((t.source.trigger == "action" || t.source.trigger == "bodySegment") && !importedLiveObjects.Contains(pair.Key))
                    {
                        importedExpired.Add(pair.Key);
                    }

                    continue;
                }

                float fade = 1f;

                if (t.source.fadeOutMs != null && t.source.fadeOutMs.Length == 2)
                { // whole track alpha 1 -> 0 between a and b ms, removed at b
                    float ms = cutAge * 1000f;

                    if (ms >= t.source.fadeOutMs[1])
                    {
                        importedExpired.Add(pair.Key);
                        continue;
                    }

                    if (ms > t.source.fadeOutMs[0])
                    {
                        fade = 1f - (ms - t.source.fadeOutMs[0]) / Mathf.Max(1f, t.source.fadeOutMs[1] - t.source.fadeOutMs[0]);
                    }
                }

                float cap = 1f;

                if (t.source.alphaCapDurationMs > 0 && cutAge * 1000f > t.source.alphaCapStartMs)
                {
                    float u = Mathf.Clamp01((cutAge * 1000f - t.source.alphaCapStartMs) / t.source.alphaCapDurationMs);
                    cap = Mathf.Max(.0001f, (1f - u) * (1f - u));
                }

                if (t.source.projection == "nenOrbit" && t.owner >= 0 && t.owner < sim.Players.Count &&
                    sim.Players[t.owner].RestoredNenOrbitUntil > sim.TickIndex)
                {
                    continue;
                }

                if (t.source.untilActionEnd && (t.owner < 0 || t.owner >= sim.Players.Count || sim.Players[t.owner].ActionSequence != t.sequence && t.sequence >= 0 ||
                                    sim.Players[t.owner].ActionElapsed >= sim.Players[t.owner].ActionDuration))
                {
                    importedExpired.Add(pair.Key);
                    continue;
                }

                if (t.source.localOnly && net != null && net.Role != NetworkRole.Offline && net.LocalPlayerId != t.owner)
                {
                    continue;
                }

                if (t.source.remoteOnly && (net == null || net.Role == NetworkRole.Offline || net.LocalPlayerId == t.owner))
                {
                    continue;
                }

                if (t.source.astralCursor && t.source.trigger == "action" && t.owner >= 0 && t.owner < sim.Players.Count)
                { // the sim cursor, read every frame
                    var caster = sim.Players[t.owner];
                    t.cursor = new Vector2(caster.RestoredAstralAimX, caster.RestoredAstralAimY);
                    t.radius = caster.RestoredAstralRadius;
                }

                if (t.source.astralCursor && t.radius <= 0f)
                {
                    continue;
                }

                if (t.source.followTarget && t.target != int.MinValue)
                { // The Gate: the engine sets the gate on the target every frame
                    int key = sim.GateTargetHeight(t.target);

                    if (key < 0)
                    {
                        continue;
                    }

                    MonsterPose pose;

                    if (sim.MonsterBodyPose(t.target, out pose))
                    {
                        t.at = (Vector2)pose.Position;
                        t.airHeight = (pose.HeightPx + key + t.source.gateHeightPx) / 1.15f;
                    }
                    else if (t.airHeight <= 0f)
                    {
                        t.airHeight = (key + t.source.gateHeightPx) / 1.15f;
                    }
                }

                if (t.airHeight < -1e5f)
                {
                    continue;
                }

                if (!t.shown)
                { // the first visible frame: copy the caster position / aim at the nearest enemy (engine: at creation)
                    t.shown = true;
                    t.serial = ++importedTrackSerial;

                    if (t.source.anchorSpawn && t.owner >= 0 && t.owner < sim.Players.Count)
                    {
                        t.at = sim.Players[t.owner].Position;
                    }

                    if (t.source.casterZ && t.owner >= 0 && t.owner < sim.Players.Count)
                    {
                        t.airHeight = RaidSimulation.PlayerHeightPx(sim.Players[t.owner]) / 1.15f; // map px -> source px (drawn x 1.15)
                    }

                    if (t.source.aimTarget)
                    {
                        ImportedAim(t);
                    }

                    if (t.source.randomRotation)
                    {
                        t.aimDeg = SeededRotationDeg(t.seed);
                    }
                }

                if (t.source.followParent && t.source.casterZ && t.owner >= 0 && t.owner < sim.Players.Count)
                {
                    t.airHeight = RaidSimulation.PlayerHeightPx(sim.Players[t.owner]) / 1.15f;
                }

                // 2026-12-01 an original [normal] object is sorted with the actors by its ground y (collected in the first pass,
                //  drawn by DrawJobSummonsTo); [bottom] / no layer keep the floor (cover false) or cover pass
                bool ySorted = t.source.layer == "normal" && string.IsNullOrEmpty(t.source.recordedOverlay);

                if (t.room != ViewedRoom || (ySorted ? cover : string.IsNullOrEmpty(t.source.recordedOverlay) && t.source.cover != cover))
                {
                    continue;
                }

                Vector2 anchor = ScreenPoint(ImportedTrackAt(t));
                anchor.y -= t.airHeight * 1.15f;

                // 2026-12-01 cover-layer effect created at a screen point (Punishment BrushLine / BlackScreenSplit, 140fdb980 / 140fdba90)
                if (t.source.screenAnchor != null && t.source.screenAnchor.Length == 2)
                {
                    anchor = ImportedScreenPoint(t.source.screenAnchor[0], t.source.screenAnchor[1]);
                }

                if (t.source.projection == "nenOrbit")
                {
                    anchor.y += RaidNenOrbit.Point(t.source.hitIndex, t.zoneAge).y * 1.15f;
                }

                if (t.source.offsetPx != null && t.source.offsetPx.Length == 2)
                {
                    anchor += new Vector2(
                        t.source.offsetPx[0] * (t.source.worldOffset ? 1 : t.facing),
                        t.source.offsetPx[1]) * (1.15f * t.offsetScale);
                }

                if (t.source.astralCursor)
                {
                    anchor += t.cursor * 1.15f;
                }

                if (t.source.flyMs > 0f)
                {
                    anchor += t.flyDelta * Mathf.Clamp01(age * 1000f / t.source.flyMs);
                }

                if (t.fallMs > 0f)
                { // zoneScatter lantern: linear start -> target (14731cd90), rotated along the flight (1427cb140 @1427cbbff)
                    var behind = new Vector2(-t.fallPx.x * t.facing, -t.fallPx.y) * 1.15f;
                    anchor += behind * (1f - Mathf.Clamp01(age * 1000f / t.fallMs));
                    float fallDeg = Mathf.Atan2(-behind.y, -behind.x) * Mathf.Rad2Deg;
                    t.aimDeg = t.facing > 0 ? fallDeg : fallDeg - 180f;
                }
                else if (t.source.approachMs > 0f && t.source.approachPx != null && t.source.approachPx.Length == 2)
                {
                    var behind = new Vector2(-t.source.approachPx[0] * t.facing, -t.source.approachPx[1]) * (1.15f * t.offsetScale);
                    anchor += behind * (1f - Mathf.Clamp01(age * 1000f / t.source.approachMs));
                    float fallDeg = Mathf.Atan2(-behind.y, -behind.x) * Mathf.Rad2Deg;
                    t.aimDeg = t.facing > 0 ? fallDeg : fallDeg - 180f;
                }

                if (!string.IsNullOrEmpty(t.source.recordedOverlay))
                {
                    var overlay = FindRecordedOverlay(t.source.recordedOverlay);
                    var frame = RecordedAtTime(overlay, frameAge);

                    if (frame != null)
                    {
                        DrawRecordedOverlay(
                            overlay,
                            frame,
                            anchor,
                            1.15f * t.scale,
                            t.facing,
                            new Color(1, 1, 1, ImportedPartyEffectAlpha(t.owner)),
                            cover);
                    }

                    if (t.source.cover != cover)
                    {
                        continue;
                    }
                }

                bool frostBounce = t.source.key == "elementalist_16"
                    && t.source.track == "frost-head"
                    && RaidSimulation.FrostHeadBouncing(t.zoneAge);
                string motion = frostBounce
                    ? "@source/passiveobject/character/mage/animation/basicelement/frosthead/frosthead_jump.ani"
                    : t.source.motion ?? ("@" + t.source.key);

                if (ySorted)
                {
                    var ground = ImportedTrackAt(t);
                    // map y grows toward the camera while world y grows away from it: key = map y + order -> world y - order/PxY
                    importedYSorted.Add(new JobWorldActor
                    {
                        motion = motion,
                        at = ground,
                        sortY = ground.y - t.source.order / RaidPcSkills.PxY,
                        serial = t.serial,
                        age = frostBounce ? t.zoneAge % .433f : frameAge,
                        facing = t.facing,
                        track = true,
                        foot = anchor,
                        job = t.job,
                        scale = 1.15f * t.scale,
                        aimDeg = t.aimDeg,
                        stretch = t.stretch,
                        alpha = ImportedPartyEffectAlpha(t.owner) * fade,
                        alphaCap = cap < 1f ? cap : 0f
                    });
                    continue;
                }

                float drawScale = t.source.astralCursor && t.source.scaleByAstralRadiusPer > 0f
                    ? t.radius / t.source.scaleByAstralRadiusPer
                    : t.scale;
                DrawImportedLayers(t.job, motion, frostBounce ? t.zoneAge % .433f : frameAge, anchor, 1.15f * drawScale, t.facing,
                    new Color(1, 1, 1, ImportedPartyEffectAlpha(t.owner) * fade), true, t.aimDeg, t.stretch, cap);
            }

            foreach (var id in importedExpired)
            {
                importedObjectTracks.Remove(id);
            }
        }

        // ---- 2026-12-01 (effects-complete elementalist r3) ----------------------------------------------------------------------------
        // bodySegment: the engine sub-state = the body segment of the owner's action (SkillDef.BodySequence / BodyStarts, with the hold-charge
        //  shift of SkillBook.BodyClip); one track per (owner, action sequence, track, segment), its age = time inside that segment on the
        //  action clock, re-read every frame (Thunder Calling / Arctic Fist move the action clock).
        static int ImportedBodySegment(SkillDef def, float elapsed, float actionDuration, out float begins)
        {
            begins = 0f;

            if (def == null || def.BodySequence == null || def.BodyStarts == null || def.BodySequence.Length != def.BodyStarts.Length)
            {
                return -1;
            }

            for (int phase = def.BodyStarts.Length - 1; phase >= 0; phase--)
            {
                float b = def.BodyStarts[phase];

                if (phase > 0 && b >= def.ReleaseAt && def.ChargeFullAt > 0f)
                {
                    b += Mathf.Max(0f, actionDuration - def.Duration);
                }

                if (elapsed < b)
                {
                    continue;
                }

                begins = b;
                return phase;
            }

            return -1;
        }

        void UpdateImportedSegments(PlayerState owner, SkillDef def)
        {
            List<JobFxObject> definitions;

            if (def == null || !importedObjects.TryGetValue((def.Key, ImportedSegmentBinding), out definitions))
            {
                return;
            }

            float begins;
            int segment = ImportedBodySegment(def, owner.ActionElapsed, owner.ActionDuration, out begins);

            if (segment < 0)
            {
                return;
            }

            foreach (var item in definitions)
            {
                if (item.segments == null || Array.IndexOf(item.segments, segment) < 0 || ImportedVpHidden(owner, def, item))
                {
                    continue;
                }

                var id = (owner.Id, owner.ActionSequence, item.index, segment);
                float age = owner.ActionElapsed - begins - item.delayMs * .001f, playback = Mathf.Max(.01f, owner.ActionRate);
                ImportedObjectTrack active;

                if (importedObjectTracks.TryGetValue(id, out active))
                {
                    active.started = sim.Elapsed - age / playback;
                    importedLiveObjects.Add(id);
                    continue;
                }

                if (age < 0f)
                {
                    continue;
                }

                importedObjectTracks.Add(id, new ImportedObjectTrack
                {
                    source = item,
                    job = owner.Job,
                    room = owner.RoomId,
                    facing = owner.Facing,
                    owner = owner.Id,
                    sequence = owner.ActionSequence,
                    zoneId = -1,
                    at = owner.Position,
                    started = sim.Elapsed - age / playback,
                    rate = playback * Mathf.Max(.01f, item.rate),
                    scale = item.scale,
                    offsetScale = 1f
                });
                importedLiveObjects.Add(id);
            }
        }

        // actionEnd: started when the owner's action ends (also on a cancel unless naturalEnd), at the last position / cursor
        sealed class ImportedActionMemo
        {
            public bool active;
            public int sequence, facing, room;
            public SkillDef def;
            public float elapsed, duration, radius;
            public Vector2 position, cursor;
        }
        readonly Dictionary<int, ImportedActionMemo> importedActionMemo = new Dictionary<int, ImportedActionMemo>();

        void UpdateImportedActionEnds()
        {
            foreach (var p in sim.Players)
            {
                if (!IsImportedJob(p.Job))
                {
                    continue;
                }

                ImportedActionMemo m;

                if (!importedActionMemo.TryGetValue(p.Id, out m))
                {
                    importedActionMemo[p.Id] = m = new ImportedActionMemo();
                }

                bool active = !p.Departed && p.Hp > 0 && p.ActionDuration > 0 && p.ActionElapsed < p.ActionDuration;

                if (m.active && (!active || p.ActionSequence != m.sequence) && m.def != null)
                {
                    List<JobFxObject> definitions;
                    bool natural = m.duration - m.elapsed <= .1f;

                    if (importedObjects.TryGetValue((m.def.Key, ImportedActionEndBinding), out definitions))
                    {
                        foreach (var item in definitions)
                        {
                            if (item.naturalEnd && !natural || ImportedVpHidden(p, m.def, item))
                            {
                                continue;
                            }

                            var id = (p.Id, -5000000 - m.sequence, item.index, -1);

                            if (importedObjectTracks.ContainsKey(id))
                            {
                                continue;
                            }

                            importedObjectTracks.Add(id, new ImportedObjectTrack
                            {
                                source = item,
                                job = p.Job,
                                room = m.room,
                                facing = m.facing < 0 ? -1 : 1,
                                owner = p.Id,
                                sequence = -5000000 - m.sequence,
                                zoneId = -1,
                                at = m.position,
                                started = sim.Elapsed,
                                rate = Mathf.Max(.01f, item.rate),
                                scale = item.scale,
                                offsetScale = 1f,
                                cursor = m.cursor,
                                radius = m.radius
                            });
                        }
                    }
                }

                if (active)
                {
                    m.active = true;
                    m.sequence = p.ActionSequence;
                    m.def = SkillBook.Get(p.ActiveSkill, p.Job);
                    m.elapsed = p.ActionElapsed;
                    m.duration = p.ActionDuration;
                    m.position = p.Position;
                    m.facing = p.Facing;
                    m.room = p.RoomId;
                    m.cursor = new Vector2(p.RestoredAstralAimX, p.RestoredAstralAimY);
                    m.radius = p.RestoredAstralRadius;
                }
                else
                {
                    m.active = false;
                }
            }
        }

        // zoneTick (Arctic Fist ice crystals, CNArcticPiste 1468cb3d0 -> 1468c04f0): the field exists from zone hit 0 - lead; from hit 0 (state 3) a
        //  tick fires at creation + tickMs x k until hit 7 + 100 ms; each tick makes ONE crystal at a random point of the field ellipse (x sign - for odd k,
        //  y sign - for odd k / 2), ANI by rand & 1, flipped by rand & 1. The engine rand is not reproducible: a hash of (owner, action sequence, k)
        //  stands in for it (deterministic on every client).
        sealed class ImportedField
        {
            public int owner, sequence, fired, room, facing;
            public SkillDef def;
            public float birth;
            public Vector2 centre;
        }
        readonly Dictionary<(int, int), ImportedField> importedFields = new Dictionary<(int, int), ImportedField>();
        readonly List<(int, int)> importedFieldsGone = new List<(int, int)>();

        void StartImportedField(PlayerState owner, int sequence, SkillDef def, AttackZone zone, JobFxObject item)
        {
            var key = (owner.Id, sequence);

            if (importedFields.ContainsKey(key) || zone.Age < 0f)
            {
                return;
            }

            importedFields[key] = new ImportedField
            {
                owner = owner.Id,
                sequence = sequence,
                def = def,
                birth = sim.Elapsed - zone.Age - item.firstHitMs * .001f,
                centre = ImportedZonePosition(item, zone),
                room = zone.RoomId,
                facing = zone.Facing
            };
        }

        static uint ImportedHash(uint h)
        {
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return h;
        }

        void UpdateImportedFields()
        {
            if (importedFields.Count == 0)
            {
                return;
            }

            importedFieldsGone.Clear();

            foreach (var pair in importedFields)
            {
                var f = pair.Value;
                List<JobFxObject> definitions;
                float t = sim.Elapsed - f.birth;
                bool ended = t > 20f || !importedObjects.TryGetValue((f.def.Key, 0), out definitions);

                if (!ended)
                {
                    foreach (var z in sim.Zones)
                    {
                        if (z.FromPlayer && z.OwnerId == f.owner && z.SourceAction == f.sequence && z.HitIndex == 7 && z.Age >= .1f)
                        {
                            ended = true;
                            break;
                        }
                    }

                    if (!ended && f.owner < sim.Players.Count && sim.Players[f.owner].ActionSequence != f.sequence)
                    {
                        ended = true;
                    }
                }

                if (ended)
                {
                    importedFieldsGone.Add(pair.Key);
                    continue;
                }

                importedObjects.TryGetValue((f.def.Key, 0), out definitions);
                int tickMs = 0;

                foreach (var item in definitions)
                {
                    if (item.trigger == "zoneTick")
                    {
                        tickMs = item.tickMs;
                        break;
                    }
                }

                if (tickMs <= 0)
                {
                    continue;
                }

                int due = Mathf.Min(60, Mathf.FloorToInt(t * 1000f / tickMs));

                while (f.fired < due)
                {
                    int k = ++f.fired;
                    uint s = ImportedHash((uint)(f.owner + 1) * 73856093u ^ (uint)f.sequence * 19349663u ^ (uint)k * 83492791u);

                    if (s == 0)
                    {
                        s = 1u;
                    }

                    foreach (var item in definitions)
                    {
                        if (item.trigger != "zoneTick")
                        {
                            continue;
                        }

                        int radius = item.tickRadiusPx, radiusY = item.tickRadiusYPx;
                        float dx = 0, dy = 0;
                        bool placed = false;

                        for (int tries = 0; tries < 10 && !placed; tries++)
                        {
                            s ^= s << 13;
                            s ^= s >> 17;
                            s ^= s << 5;
                            float rx = (int)(s % (uint)Mathf.Max(1, radius));
                            s ^= s << 13;
                            s ^= s >> 17;
                            s ^= s << 5;
                            float ry = (int)(s % (uint)Mathf.Max(1, radiusY));

                            if ((int)Mathf.Sqrt(rx * rx + (int)(ry / .29f) * (int)(ry / .29f)) <= radius)
                            {
                                dx = rx;
                                dy = ry;
                                placed = true;
                            }
                        }

                        s ^= s << 13;
                        s ^= s >> 17;
                        s ^= s << 5;
                        int variant = (int)(s & 1u);
                        s ^= s << 13;
                        s ^= s >> 17;
                        s ^= s << 5;
                        bool flip = (s & 1u) == 0;

                        if (!placed || item.tickVariant != variant)
                        {
                            continue;
                        }

                        if ((k & 1) == 1)
                        {
                            dx = -dx;
                        }

                        if (((k / 2) & 1) == 1)
                        {
                            dy = -dy;
                        }

                        var id = (f.owner, f.sequence, item.index, 1000 + k);

                        if (importedObjectTracks.ContainsKey(id))
                        {
                            continue;
                        }

                        importedObjectTracks.Add(id, new ImportedObjectTrack
                        {
                            source = item,
                            job = CharacterJob.FemaleElementalist,
                            room = f.room,
                            facing = flip ? -1 : 1,
                            owner = f.owner,
                            sequence = f.sequence,
                            zoneId = -1,
                            at = f.centre + new Vector2(dx * 1.15f / 56f, dy * 1.15f / 32f),
                            started = sim.Elapsed,
                            rate = Mathf.Max(.01f, item.rate),
                            scale = item.scale,
                            offsetScale = 1f
                        });
                    }
                }
            }

            foreach (var key in importedFieldsGone)
            {
                importedFields.Remove(key);
            }
        }

        //  directly with 141e43fc0: screen offsets, never mirrored, no character scale) and 142233870 (runes, both passes) ----------------
        sealed class ElementStateMemory
        {
            public RaidSimulation sim;
            public int frame = -1;
            public bool burn, rune;
            public float burnSince = -100f, runeSince = -100f;
            // 2026-12-03: lastBit / lastSince = the last cast element (RestoredLastElement 1/2/4/8) and when it last changed (glyph + Activate restart);
            //  sphereSince = the first Mighty Rune application with Assimilate learned (the engine loads the sphere set once per rune object)
            public int lastBit;
            public float lastSince = -100f, sphereSince = -100f;
            public readonly float[] activateSince = { -100f, -100f, -100f, -100f };
            public readonly bool[] lit = new bool[4], runeLit = new bool[4];
            public readonly float[] litSince = new float[4], unlitSince = new float[4], runeLitSince = new float[4], runeUnlitSince = new float[4];
        }
        readonly Dictionary<int, ElementStateMemory> elementStates = new Dictionary<int, ElementStateMemory>();
        const float MarkAppearSeconds = .32f, MarkEndSeconds = .16f, RuneBaseDelay = .16f, SphereStartSeconds = .24f;

        ElementStateMemory UpdateElementState(PlayerState p)
        {
            ElementStateMemory m;

            if (!elementStates.TryGetValue(p.Id, out m) || m.sim != sim)
            {
                m = new ElementStateMemory { sim = sim };

                for (int i = 0; i < 4; i++)
                {
                    m.litSince[i] = m.unlitSince[i] = m.runeLitSince[i] = m.runeUnlitSince[i] = -100f;
                }

                elementStates[p.Id] = m;
            }

            if (m.frame == Time.frameCount)
            {
                return m;
            }

            m.frame = Time.frameCount;
            float now = sim.Elapsed;

            if (p.RestoredElementBurn && !m.burn)
            {
                m.burnSince = now;

                for (int i = 0; i < 4; i++)
                {
                    m.lit[i] = false;
                    m.litSince[i] = m.unlitSince[i] = -100f;
                }
            }

            m.burn = p.RestoredElementBurn;

            if (p.RestoredMightyRune && !m.rune)
            {
                m.runeSince = now;

                for (int i = 0; i < 4; i++)
                {
                    m.runeLit[i] = false;
                    m.runeLitSince[i] = m.runeUnlitSince[i] = -100f;
                }
            }

            if (p.RestoredMightyRune && !m.rune && m.sphereSince < -50f)
            {
                m.sphereSince = now;
            }

            m.rune = p.RestoredMightyRune;

            if (p.RestoredLastElement != m.lastBit)
            {
                m.lastBit = p.RestoredLastElement;
                m.lastSince = now;
                int le = m.lastBit == 1 ? 0 : m.lastBit == 2 ? 1 : m.lastBit == 4 ? 2 : m.lastBit == 8 ? 3 : -1;

                if (le >= 0)
                {
                    m.activateSince[le] = now;
                }
            }

            for (int e = 0; e < 4; e++)
            {
                bool lit = p.RestoredElementMarkUntil[e] > sim.TickIndex;

                if (lit && !m.lit[e])
                {
                    m.litSince[e] = now;
                }
                else if (!lit && m.lit[e])
                {
                    m.unlitSince[e] = now;
                }

                m.lit[e] = lit;
                bool bit = ((p.RestoredRuneMarks >> e) & 1) != 0;

                if (bit && !m.runeLit[e])
                {
                    m.runeLitSince[e] = now;
                }
                else if (!bit && m.runeLit[e])
                {
                    m.runeUnlitSince[e] = now;
                }

                m.runeLit[e] = bit;
            }

            return m;
        }

        bool ElementStateAge(JobFxObject it, PlayerState p, ElementStateMemory m, float now, out float age)
        {
            age = 0f;
            int e = Mathf.Clamp(
                it.stateRule != null
                    && (it.stateRule.StartsWith("rune", StringComparison.Ordinal) || it.stateRule.StartsWith(
                        "sphere",
                        StringComparison.Ordinal))
                    ? it.runeElement
                    : it.markElement,
                0,
                3);

            switch (it.stateRule)
            {
                case "burnApply": // Elemental Chain Start.ani at the buff application (no Mighty Rune)
                    if (!p.RestoredElementBurn || p.RestoredMightyRune)
                    {
                        return false;
                    }

                    age = now - m.burnSince;
                    return age < it.duration * .001f;
                case "appear":
                case "stay":
                case "activate":
                case "activateEnd":
                    {
                        if (!p.RestoredElementBurn || p.RestoredMightyRune)
                        {
                            return false;
                        }

                        bool lit = m.lit[e];

                        if (it.markEntry == 4 && lit)
                        {
                            return false; // the normal-blend dark layer draws nothing while the dark mark is lit
                        }

                        bool recentEnd = !lit && m.unlitSince[e] >= m.burnSince && now - m.unlitSince[e] < MarkEndSeconds;
                        bool appearing = !lit && m.litSince[e] < m.burnSince && now - m.burnSince < MarkAppearSeconds;

                        switch (it.stateRule)
                        {
                            case "activate":
                                if (!lit)
                                {
                                    return false;
                                }

                                age = now - m.litSince[e];
                                return true;
                            case "activateEnd":
                                if (!recentEnd)
                                {
                                    return false;
                                }

                                age = now - m.unlitSince[e];
                                return true;
                            case "appear":
                                if (!appearing)
                                {
                                    return false;
                                }

                                age = now - m.burnSince;
                                return true;
                            default:
                                if (lit || recentEnd || appearing)
                                {
                                    return false;
                                }

                                age = now;
                                return true;
                        }
                    }
                case "runeApply": // runecast_01 at the buff application
                    if (!p.RestoredMightyRune)
                    {
                        return false;
                    }

                    age = now - m.runeSince;
                    return age < it.duration * .001f;
            }

            //  (burn or rune), restarted whenever the last cast element changes; the 700 ms ANI (200 ms fade in, 500 ms frame) then holds its last frame
            if (it.stateRule == "lastElement")
            {
                if (!(p.RestoredElementBurn || p.RestoredMightyRune) || p.RestoredLastElement != (1 << e))
                {
                    return false;
                }

                age = Mathf.Min(now - m.lastSince, it.duration * .001f - .001f);
                return true;
            }

            //  restarts when the last element becomes that element
            if (it.stateRule != null && it.stateRule.StartsWith("sphere", StringComparison.Ordinal))
            {
                if (!p.RestoredMightyRune || p.RestoredPreAssimilateProfile || m.sphereSince < -50f)
                {
                    return false;
                }

                float sinceLoad = now - m.sphereSince;

                switch (it.stateRule)
                {
                    case "sphereStart":
                        age = sinceLoad;
                        return age < it.duration * .001f;
                    case "sphereLoop":
                        age = sinceLoad - SphereStartSeconds;
                        return age >= 0f;
                    case "sphereActivate":
                        age = now - m.activateSince[e];
                        return age >= 0f && age < it.duration * .001f;
                }

                return false;
            }

            if (!p.RestoredMightyRune || !p.RestoredPreAssimilateProfile)
            {
                return false; // the assimilate spheres replace these when Assimilate is learned
            }

            float since = now - m.runeSince;
            bool on = m.runeLit[e];

            switch (it.stateRule)
            {
                case "runeCast":
                    age = since;
                    return age < it.duration * .001f;
                case "runeOff":
                    if (since < RuneBaseDelay || on && now - m.runeLitSince[e] >= importedRuneOnSeconds[e])
                    {
                        return false;
                    }

                    age = now;
                    return true;
                case "runeChangeOn":
                    if (!on)
                    {
                        return false;
                    }

                    age = now - m.runeLitSince[e];
                    return age < it.duration * .001f;
                case "runeOn":
                    if (!on || now - m.runeLitSince[e] < importedRuneOnSeconds[e])
                    {
                        return false;
                    }

                    age = now;
                    return true;
                case "runeChangeOff":
                    if (on || m.runeUnlitSince[e] < m.runeSince)
                    {
                        return false;
                    }

                    age = now - m.runeUnlitSince[e];
                    return age < it.duration * .001f;
            }

            return false;
        }

        // front = after the body and its layer effects (cover tracks), else before them; bothPasses tracks draw in both. foot = the drawn foot
        //  point (jump height included); offsets are screen offsets x 1.15, not mirrored, and the ANI is not flipped by the facing either
        void DrawElementStateTracks(PlayerState p, Vector2 foot, bool front)
        {
            if (p.Job != CharacterJob.FemaleElementalist
                || p.Hp <= 0
                || p.Departed
                || p.RoomId != ViewedRoom
                || !ProjectDawn.View.WorldDraw.Painting)
            {
                return;
            }

            ReadJobEffects();

            if (importedStateTracks.Count == 0)
            {
                return;
            }

            var m = UpdateElementState(p);
            float now = sim.Elapsed;
            var tint = new Color(1, 1, 1, ImportedPartyEffectAlpha(p.Id));

            for (int i = 0; i < importedStateTracks.Count; i++)
            {
                var it = importedStateTracks[i];
                float age;

                if (it.stateRule != null && it.stateRule.StartsWith("sphere", StringComparison.Ordinal))
                {
                    // sphere orbit (142232fb0): period 5400 ms, phase = t - 1350 e, x = trunc(60 sin), y = trunc(60 cos x 0.29) + trunc(sin x B) (B = +20 -> -20 -> +20,
                    //  2700 ms a leg from the set load), centre height -H/2 (offsetPx y); cos >= 0 = front pass; never mirrored by the facing
                    float t = (now - m.sphereSince) * 1000f,
                        P = 5400f,
                        phase = ((t - 1350f * it.runeElement) % P + P) % P,
                        th = 6.2831853f * phase / P,
                        sn = Mathf.Sin(th);
                    float tb = (t % P + P) % P, bb = tb < 2700f ? 20f - 40f * tb / 2700f : -20f + 40f * (tb - 2700f) / 2700f;
                    bool orbitFront = ((1350f + phase) % P) < 2700f;

                    if (orbitFront != front || !ElementStateAge(it, p, m, now, out age))
                    {
                        continue;
                    }

                    var orbit = new Vector2((int)(60f * sn), (int)(60f * Mathf.Cos(th) * .29f) + (int)(sn * bb));
                    DrawImportedLayers(
                        p.Job,
                        it.motion,
                        age,
                        foot + (orbit + new Vector2(it.offsetPx[0], it.offsetPx[1])) * 1.15f,
                        1.15f * it.scale,
                        1,
                        tint,
                        true);
                    continue;
                }

                if (!(it.bothPasses || it.cover == front) || !ElementStateAge(it, p, m, now, out age))
                {
                    continue;
                }

                DrawImportedLayers(
                    p.Job,
                    it.motion,
                    age,
                    foot + new Vector2(it.offsetPx[0], it.offsetPx[1]) * 1.15f,
                    1.15f * it.scale,
                    1,
                    tint,
                    true);
            }
        }
        SkillDef nenTigerSkill;
        bool nenTigerLooked;

        SkillDef NenTigerSkill()
        {
            if (!nenTigerLooked)
            {
                nenTigerLooked = true;

                foreach (var d in SkillBook.All)
                {
                    if (d != null && d.Key == "nenmaster_79")
                    {
                        nenTigerSkill = d;
                        break;
                    }
                }
            }

            return nenTigerSkill;
        }
        readonly Dictionary<string, string> nenTigerBuffMotions = new Dictionary<string, string>();

        string NenTigerBuffMotion(string track)
        {
            string motion;

            if (nenTigerBuffMotions.TryGetValue(track, out motion))
            {
                return motion;
            }

            ReadJobEffects();

            foreach (var list in importedObjects.Values)
            {
                foreach (var item in list)
                {
                    if (item.track == track)
                    {
                        motion = item.motion;
                        break;
                    }
                }
            }

            if (importedObjects.Count > 0)
            {
                nenTigerBuffMotions[track] = motion;
            }

            return motion;
        }
        const string NenObjectRoot = "@source/passiveobject/character/fighter/animation/";

        // Retain a source one-shot beyond its short collision window. Each clone and each
        // explosion has a separate authoritative zone ID, including simultaneous party casts.
        // Moving tracks take a fixed launch point. The draw loop applies the elapsed flight exactly once.
        void NenSourceTrack(
            PlayerState owner,
            AttackZone zone,
            string motion,
            int duration,
            int part,
            float age,
            Vector2 at,
            float scale = 1f,
            float flightSpeed = 0f,
            float heightPx = 0f,
            string root = NenObjectRoot)
        {
            if (age < 0 || age * 1000f >= duration)
            {
                return;
            }

            var id = (owner.Id, zone.SourceAction, -1000 - part, zone.Id);

            if (!importedObjectTracks.ContainsKey(id))
            {
                var source = new JobFxObject
                {
                    key = SkillBook.Get((SkillId)zone.Skill).Key,
                    motion = root + motion,
                    track = motion,
                    trigger = "zone",
                    cover = true,
                    duration = duration,
                    rate = 1
                };
                float rate = Mathf.Max(.01f, zone.PlaybackRate);
                Vector2 fly = Vector2.zero;

                if (flightSpeed > 0f)
                {
                    var velocity = new Vector2(zone.Facing * flightSpeed, 0f);
                    source.flyMs = duration;
                    fly = ScreenPoint(at + velocity * (duration / 1000f)) - ScreenPoint(at);
                }

                importedObjectTracks.Add(id, new ImportedObjectTrack
                {
                    source = source,
                    job = owner.Job,
                    owner = owner.Id,
                    sequence = zone.SourceAction,
                    zoneId = zone.Id,
                    room = zone.RoomId,
                    facing = zone.Facing,
                    at = at,
                    rate = rate,
                    scale = scale,
                    offsetScale = 1f,
                    started = sim.Elapsed - age / rate,
                    airHeight = heightPx,
                    flyDelta = fly
                });
            }

            importedLiveObjects.Add(id);
        }

        bool UpdateNenEvolutionArt(PlayerState owner, SkillDef def, AttackZone zone)
        {
            if (def == null || def.OwnerJob != CharacterJob.FemaleNenMaster || zone == null)
            {
                return false;
            }

            int vp = RaidVpEffects.Choice(owner, def.Id);

            if (vp == 0)
            {
                return false;
            }

            float range = RaidVpEffects.Of(owner, def.Id).Range;

            switch (def.SourceListIndex)
            {
                case 16:
                    if (vp == 1)
                    {
                        if (zone.HitIndex == 0)
                        {
                            // The first pulse is 140 ms into flight. Its center includes the hit-box offset
                            // even before it activates. Recover the cast origin, never the owner's current pose.
                            float flightAge = zone.Age + (def.Hits[0].Delay - def.ReleaseAt);
                            Vector2 torso = zone.Center - zone.Offset;
                            torso.x += zone.Facing * RaidSimulation.NenFieldTorsoX;
                            NenSourceTrack(owner, zone, "energyfield/energyfield.ani", 350, 0,
                                flightAge, torso, RaidSimulation.NenFieldScale * range,
                                flightSpeed: RaidSimulation.NenFieldSpeed, heightPx: RaidSimulation.NenFieldHeightPx);
                        }
                    }
                    else
                    {
                        NenSourceTrack(owner, zone, "energyfield/energyfieldtalismanend_00.ani", 1080, 0, zone.Age, zone.Center);
                    }

                    return true;
                case 24:
                    if (vp == 1)
                    {
                        if (zone.HitIndex < 2)
                        {
                            Vector2 origin = zone.Center - zone.Offset;
                            origin.y += (zone.HitIndex == 0 ? -20f : 20f) / RaidPcSkills.PxY;
                            NenSourceTrack(
                                owner,
                                zone,
                                "inhaleenergyball/inhaledenergytalismanattack_04.ani",
                                1600,
                                0,
                                zone.Age,
                                origin,
                                range);
                        }
                    }
                    else if (zone.HitIndex == 4)
                    {
                        NenSourceTrack(owner, zone, "inhaleenergyball/vp/inhaledenergyvpballattackend_00.ani", 640, 0,
                                                zone.Age - zone.ActiveTime, zone.Center);
                    }

                    return true;
                case 25:
                    if (vp != 2)
                    {
                        return false;
                    }

                    NenSourceTrack(owner, zone, "saintillusion/vp2/saintillusionvpex03back_00.ani", 650, 0, zone.Age, zone.Center);
                    return true;
                case 110:
                    if (zone.HitIndex != 5)
                    {
                        return false;
                    }

                    NenSourceTrack(owner, zone, vp == 1 ? "lightdragonthirteen/vp/lightdragonthirteenexplosionlargvp_00.ani" :
                                            "lightdragonthirteen/lightdragonthirteenexplosionlarge_00.ani", 1380, 0, zone.Age,
                                            // 2026-12-10 VP2: the LastExp object's own point (zone centre minus the attack box centre, like the base
                                            //  row's offsetPx 59.8); VP1's combined strike keeps its centre
                                            vp == 2
                                                ? (Vector2)zone.Center - new Vector2(SkillBook.Get(def.Id).Hits[5].Offset.x * (zone.Facing < 0 ? -1 : 1),
                                                    SkillBook.Get(def.Id).Hits[5].Offset.y)
                                                : (Vector2)zone.Center,
                                            1.1f * range);
                    return true;
                default:
                    return false;
            }
        }

        void DrawNenEvolutionTravel(AttackZone zone)
        {
            if (!zone.FromPlayer || zone.RoomId != ViewedRoom || zone.OwnerId < 0 || zone.OwnerId >= sim.Players.Count ||
                zone.Skill < SkillBook.LegacySkillCount || zone.Skill >= SkillBook.Count)
            {
                return;
            }

            var def = SkillBook.Get((SkillId)zone.Skill);
            var owner = sim.Players[zone.OwnerId];

            if (def.OwnerJob != CharacterJob.FemaleNenMaster)
            {
                return;
            }

            int vp = RaidVpEffects.Choice(owner, def.Id);

            if (vp == 0)
            {
                return;
            }

            float age = zone.Age;
            float scale = 1f;
            var anchor = ScreenPoint(zone.Center);
            string motion;

            if (def.SourceListIndex == 16 && vp == 2 && age >= -.47f && age < 0)
            {
                motion = "energyfield/energyfieldtalismanloop_00.ani";
                age += .47f;
            }
            else if (def.SourceListIndex == 24 && vp == 2 && age >= 0 && age < zone.ActiveTime)
            {
                motion = "inhaleenergyball/vp/inhaledenergyvpballattack_00.ani";
            }
            else if (def.SourceListIndex == 110 && vp == 1 && zone.HitIndex == 5 && age < 0)
            {
                // A following impact zone is only repositioned once active. During travel its center
                // is still at the cast site, so project the moving caster until the strike takes over.
                var cast = SkillBook.ForUnscaled(owner, def.Id);
                if (owner.ActionSequence != zone.SourceAction || owner.ActiveSkill != def.Id ||
                    owner.Hp <= 0f || owner.StunTime > 0f || cast.AdvanceUntil <= 0f || age < -cast.AdvanceUntil)
                    return;
                float extra = PresentationExtrapolation() + owner.ActionPresentationLead;
                float progress = Mathf.Clamp01(1f + (age + extra * zone.PlaybackRate) / cast.AdvanceUntil);
                var origin = (Vector2)owner.Position + (Vector2)zone.Offset * progress;
                anchor = ScreenAt(origin, RaidSimulation.SkillElevation(owner, extra) * RaidPlayerAttackBoxes.JumpPx);
                motion = "lightdragonthirteen/vp/lightdragonthirteenvpdragonmove_00.ani";
                if (!importedStacks.TryGetValue(JobKey(owner.Job) + "/" + NenObjectRoot + motion, out var flight))
                    return;
                age = progress * Mathf.Max(0, flight.duration - 1) * .001f;
                scale = 1.1f;
            }
            else
            {
                return;
            }

            DrawImportedLayers(owner.Job, NenObjectRoot + motion, def.SourceListIndex == 110 ? age : FxAge(age), anchor, 1.15f * scale, zone.Facing,

                            new Color(1, 1, 1, ImportedPartyEffectAlpha(zone.OwnerId)), true);
        }

        // 2026-12-10 광룡십삼장 dragons as the engine draws them (Research/nen-vp-clones-20261210/SPEC.md §10.2, §10.3, §11).
        //  Small dragon (object 26235, Shoot_Dragon.ani): 14373f070 makes five per NenHit flag at parent x +/- 51, parent y, parent z - 3 and
        //   turns each by a = atan2(0 - z, target x - x) (14699d7e0, whole degrees; mirrored for the other facing). oncreate 143746c49:
        //   141e72ef0 sets the ANI's frame-0 delay to static[15] = 80 ms and 14374bcb0 asks one linear move over that ANI time to
        //   (target x -/+ cos(360 - a) x 183 x size, target y, z = sin(360 - a) x 183 x size): the 183 px sprite's head reaches the floor
        //   target. When its ANI ends 14373ed10 adds LightDragonThirteenExplosionSmall_02 (SmallVp_02 for the VP2 clone's dragons) at the
        //   target with the dragon's facing and size. The targets are RaidSimulation.NenDragonPlaces.
        //  Great dragon (26237): RaidSimulation.NenGreatDragonAt; parent x +/- 52, z - 8, attached to the parent; DragonStart / Move / End
        //   keep their own IMAGE POS / RATE 1.32 / ROTATE -40 deg; object size static[11] x 0.01 = 1.10.
        readonly float[] nenDragonX = new float[RaidSimulation.NenSmallDragonsPerFlag], nenDragonY = new float[RaidSimulation.NenSmallDragonsPerFlag];
        readonly int[] nenDragonSize = new int[RaidSimulation.NenSmallDragonsPerFlag];
        const string NenDragonBurst = "nenmaster_110_eng_lightdragonthirteenexplosionsmall_02",
            NenDragonBurstVp = "nenmaster_110_eng_lightdragonthirteenexplosionsmallvp_02";

        // the parent (caster or VP2 clone) of a small-dragon strike zone, its height in map px and the five targets (world)
        //  no zone for them: they are drawn from the caster's zone, with the clone as the parent (2026-12-10).
        bool SmallDragonParent(PlayerState owner, AttackZone zone, bool cloneSide, out Vector2 parent, out float heightPx, out bool clone, out int vp)
        {
            var def = SkillBook.Get((SkillId)zone.Skill);
            vp = RaidVpEffects.Choice(owner, def.Id);
            parent = default(Vector2);
            heightPx = 0f;
            clone = false;

            // the caster's variant: the VP2 strike uses the MiniExpVp box (another centre)
            var hits = SkillBook.For(owner, def.Id).Hits;

            if (zone.HitIndex < 0 || zone.HitIndex >= hits.Length)
            {
                return false;
            }

            var hit = hits[zone.HitIndex];
            int f = zone.Facing < 0 ? -1 : 1;
            // zone centre = parent + static[7] forward + the attack box centre (RaidSimulation.AimNenDragons)
            var centre = (Vector2)zone.Center;
            parent = new Vector2(
                centre.x - f * (hit.Offset.x + RaidSimulation.NenDragonForwardPx(vp) * RaidPcSkills.HitScale / RaidPcSkills.PxX),
                centre.y - hit.Offset.y);
            clone = cloneSide;

            if (cloneSide)
            {
                if (vp != 2 || owner.NenDragonCloneAction != zone.SourceAction || owner.NenDragonCloneRoom != zone.RoomId)
                {
                    return false;
                }

                parent = (Vector2)owner.NenDragonClonePos;
            }

            float extra = PresentationExtrapolation();

            if (clone)
            {
                float age = (sim.TickIndex - owner.NenDragonCloneBornTick) * RaidSimulation.FixedStep + extra;
                RaidSimulation.NenDragonCloneAt(owner, age, out _, out _, out float h);
                heightPx = Mathf.Max(0f, h) * 65f;
            }
            else
            {
                heightPx = RaidSimulation.SkillElevation(owner, extra + owner.ActionPresentationLead) * 65f;
            }

            RaidSimulation.NenDragonPlaces(owner.Id, zone.SourceAction, zone.HitIndex + (clone ? 8 : 0), vp, nenDragonX, nenDragonY, nenDragonSize);
            return true;
        }

        Vector2 SmallDragonTarget(Vector2 parent, int facing, int i) => parent + new Vector2(
            facing * nenDragonX[i] * RaidPcSkills.HitScale / RaidPcSkills.PxX,
            -nenDragonY[i] * RaidPcSkills.HitScale / RaidPcSkills.PxY); // source y grows down the screen, world y away from the camera

        void DrawSmallDragonLanding(AttackZone zone)
        {
            var owner = sim.Players[zone.OwnerId];

            DrawSmallDragonLanding(zone, false);
            DrawSmallDragonLanding(zone, true);
        }

        void DrawSmallDragonLanding(AttackZone zone, bool cloneSide)
        {
            var owner = sim.Players[zone.OwnerId];

            if (!SmallDragonParent(owner, zone, cloneSide, out var parent, out float heightPx, out _, out _))
            {
                return;
            }

            int f = zone.Facing < 0 ? -1 : 1;
            float u = Mathf.Clamp01((zone.Age + .08f) / .08f);
            var tint = new Color(1, 1, 1, ImportedPartyEffectAlpha(zone.OwnerId));
            float z0 = heightPx / RaidPcSkills.HitScale + RaidSimulation.NenSmallDragonZPx; // source px
            var start = parent + new Vector2(f * RaidSimulation.NenSmallDragonXPx * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);

            for (int i = 0; i < RaidSimulation.NenSmallDragonsPerFlag; i++)
            {
                float size = nenDragonSize[i] * .01f;
                // 360 - a = trunc(atan2(z, dx) in degrees) (14699d7e0 with the y scaling off)
                int turn = (int)(Mathf.Atan2(z0, nenDragonX[i] - RaidSimulation.NenSmallDragonXPx) * 57.2958f);
                float rad = turn * Mathf.Deg2Rad;
                int back = (int)(Mathf.Cos(rad) * RaidSimulation.NenSmallDragonLengthPx * size);
                int up = (int)(Mathf.Sin(rad) * RaidSimulation.NenSmallDragonLengthPx * size);
                var end = SmallDragonTarget(parent, f, i) - new Vector2(f * back * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f);
                var at = ScreenAt(Vector2.Lerp(start, end, u), Mathf.Lerp(z0, up, u) * RaidPcSkills.HitScale);
                // the object's turn: clockwise on screen by 360 - a for the right facing, mirrored with the facing flip
                DrawImportedLayers(CharacterJob.FemaleNenMaster, NenObjectRoot + "lightdragonthirteen/shoot_dragon.ani",
                    0f, at, 1.15f * size, f, tint, true, f > 0 ? turn : -turn);
            }

            if (skillGallery && galleryOriginalDraws && !cloneSide)
            {
                CaptureOriginalSkillDraw(
                    "dawn-dragon-flight",
                    zone.HitIndex,
                    "",
                    ScreenPoint(zone.Center),
                    1.15f,
                    1,
                    0,
                    0,
                    true);
            }
        }

        void UpdateSmallDragonBursts(PlayerState owner, AttackZone zone)
        {
            UpdateSmallDragonBursts(owner, zone, false);
            UpdateSmallDragonBursts(owner, zone, true);
        }

        void UpdateSmallDragonBursts(PlayerState owner, AttackZone zone, bool cloneSide)
        {
            if (zone.RoomId != ViewedRoom || !SmallDragonParent(owner, zone, cloneSide, out var parent, out _, out bool clone, out _))
            {
                return;
            }

            string motion = clone ? NenDragonBurstVp : NenDragonBurst;
            JobFxMotion stack;

            if (!importedStacks.TryGetValue(JobKey(CharacterJob.FemaleNenMaster) + "/@nenmaster_110/" + motion, out stack))
            {
                return;
            }

            int f = zone.Facing < 0 ? -1 : 1;

            for (int i = 0; i < RaidSimulation.NenSmallDragonsPerFlag; i++)
            {
                NenSourceTrack(owner, zone, motion, stack.duration, (clone ? 20 : 10) + i, zone.Age, SmallDragonTarget(parent, f, i),
                    nenDragonSize[i] * .01f, root: "@nenmaster_110/");
            }
        }

        void DrawNenGreatDragon(PlayerState p)
        {
            if (p.Job != CharacterJob.FemaleNenMaster || p.Departed || p.RoomId != ViewedRoom)
            {
                return;
            }

            float extra = PresentationExtrapolation() + p.ActionPresentationLead;

            if (!RaidSimulation.NenGreatDragonAt(p, extra, out int state, out float clip))
            {
                return;
            }

            string motion = NenObjectRoot + (state == 2 ? "lightdragonthirteen/lightdragonthirteendragonstart_00.ani"
                : state == 3 ? "lightdragonthirteen/lightdragonthirteendragonmove_00.ani"
                : "lightdragonthirteen/lightdragonthirteendragonend_00.ani");
            int f = p.Facing < 0 ? -1 : 1;
            var tint = new Color(1, 1, 1, ImportedPartyEffectAlpha(p.Id));
            float dx = f * RaidSimulation.NenGreatDragonXPx * RaidPcSkills.HitScale / RaidPcSkills.PxX;
            float dz = RaidSimulation.NenGreatDragonZPx * RaidPcSkills.HitScale;
            var at = (Vector2)p.Position + new Vector2(dx, 0f);
            DrawImportedLayers(p.Job, motion, clip, ScreenAt(at, RaidSimulation.SkillElevation(p, extra) * 65f + dz), 1.15f * 1.1f, f, tint, true);

            // VP2: the clone's own dragon (14373eab0 with the clone as parent), same states; it stays where the clone ends
            if (RaidVpEffects.Choice(p, SkillBook.Get(p.ActiveSkill).Id) == 2 && p.NenDragonCloneRoom == ViewedRoom
                && p.NenDragonCloneAction == p.ActionSequence)
            {
                float age = (sim.TickIndex - p.NenDragonCloneBornTick) * RaidSimulation.FixedStep + PresentationExtrapolation();
                string key = RaidSimulation.NenDragonCloneAt(p, age, out _, out float forward, out float height);
                int cf = p.NenDragonCloneFacing < 0 ? -1 : 1;
                var cat = (Vector2)p.NenDragonClonePos;
                cat.x += cf * (key != null ? forward : RaidSimulation.NenDragonMovePx * RaidPcSkills.HitScale / RaidPcSkills.PxX)
                    + cf * RaidSimulation.NenGreatDragonXPx * RaidPcSkills.HitScale / RaidPcSkills.PxX;
                DrawImportedLayers(p.Job, motion, clip, ScreenAt(cat, Mathf.Max(0f, key != null ? height : 0f) * 65f + dz), 1.15f * 1.1f, cf,
                    tint, true);
            }
        }
        static readonly string[] hodorMotions ={"@hodor/stay","@hodor/move","@hodor/attack1","@hodor/chargeattack",
            "@hodor/throw","@hodor/triplethrow","@hodor/fivethrow"};

        struct JobWorldActor
        {
            public PlayerState owner;
            public string motion;
            public Vector2 at;
            public float age, height;
            public int facing, order;
            // 2026-12-01 a [normal] object track (DrawImportedWorldObjects): its screen anchor, scale, aim and alpha precomputed there
            public bool track;
            public Vector2 foot;
            public CharacterJob job;
            public float scale, aimDeg, stretch, alpha;
            public float alphaCap; // The Gate closing fade: 0 = none, else the cap on every frame's alpha (0..1)
            public float sortY;
            public long serial; // r5: sort key (world y - order/PxY; = at.y for the other actors), creation order
        }
        readonly List<JobWorldActor> importedYSorted = new List<JobWorldActor>();

        sealed class DarkMarkTrack
        {
            public PlayerState owner;
            public int room, started, ends, caster, target;
            public bool current;
            public Vector2 at;
        }
        readonly List<JobWorldActor> jobSummons = new List<JobWorldActor>();
        readonly List<DarkMarkTrack> renderedDarkMarks = new List<DarkMarkTrack>();
        readonly HashSet<int> seenDarkMarkOwners = new HashSet<int>();
        static readonly float[] flowerBirthDurations = { .05f, .36f, .24f, .54f };
        static readonly string[] flowerBirth = { "@flower/0start", "@flower/1start", "@flower/2start", "@flower/3start" };
        static readonly string[] flowerIdle = { "@flower/0loop", "@flower/1loop", "@flower/2loop", "@flower/3loop" };
        static readonly string[] flowerEnd = { "@flower/0end", "@flower/1end", "@flower/2end", "@flower/3end" };
        int nextJobSummon, lastMarkTick;
        RaidSimulation markedSimulation;

        void RegisterJobActor(PlayerState p, string motion, Vector2 at, float age, int facing, float height = 0)
        {
            jobSummons.Add(new JobWorldActor
            {
                owner = p,
                motion = motion,
                order = jobSummons.Count,
                at = at,
                sortY = at.y,
                age = Mathf.Max(0, age),
                facing = facing,
                height = height
            });
        }

        bool TryDarkMarkPosition(int target, int room, out Vector2 at)
        {
            if (target == -1 && room == sim.BossRoomId && !sim.NabelCorridor && sim.Boss.Hp > 0 && !sim.BossUntargetable)
            {
                at = sim.Boss.Position;
                return true;
            }

            var victim = sim.NabelObjectives.Find(o => o.Active && o.Hp > 0 && o.RoomId == room &&
                o.Kind == NabelObjectiveKind.CorridorMob && -1000 - o.Id == target);
            at = victim != null ? (Vector2)victim.Position : Vector2.zero;
            return victim != null;
        }

        void RegisterDarkMark(PlayerState p)
        {
            Vector2 at;

            if (p.RestoredDarkMarkUntil <= sim.TickIndex || p.RestoredDarkMarkRoom != p.RoomId ||
                !TryDarkMarkPosition(p.RestoredDarkMarkTarget, p.RoomId, out at))
            {
                return;
            }

            var mark = renderedDarkMarks.Find(m => m.caster == p.Id
                && m.target == p.RestoredDarkMarkTarget
                && m.room == p.RoomId
                && m.current);

            if (mark == null)
            {
                mark = new DarkMarkTrack
                {
                    caster = p.Id,
                    owner = p,
                    target = p.RestoredDarkMarkTarget,
                    room = p.RoomId,
                    current = true,
                    started = Mathf.Min(sim.TickIndex, p.RestoredDarkMarkUntil - Mathf.RoundToInt(10f / RaidSimulation.FixedStep))
                };
                renderedDarkMarks.Add(mark);
            }

            mark.at = at;
            mark.ends = p.RestoredDarkMarkUntil;
            mark.owner = p;
            seenDarkMarkOwners.Add(p.Id);
        }

        void RenderableMarks()
        {
            for (int i = renderedDarkMarks.Count - 1; i >= 0; i--)
            {
                var m = renderedDarkMarks[i];

                if (m.current && (!seenDarkMarkOwners.Contains(m.caster) || m.owner.RestoredDarkMarkTarget != m.target))
                {
                    m.current = false;
                    m.ends = Mathf.Min(m.ends, sim.TickIndex);
                }

                float age = (sim.TickIndex - (m.current ? m.started : m.ends)) * RaidSimulation.FixedStep;

                if (!m.current && age >= 1.08f)
                {
                    renderedDarkMarks.RemoveAt(i);
                    continue;
                }

                if (m.room != ViewedRoom)
                {
                    continue;
                }

                Vector2 target;

                if (TryDarkMarkPosition(m.target, m.room, out target))
                {
                    m.at = target;
                }

                //  ATStigmaMarkLoop_00); the birth effect ATStigmaBirthEffect_01 (146f1e4e0, 1140 ms, order 10) plays over it once
                RegisterJobActor(m.owner, m.current ? "@mark/loop" : "@mark/end", m.at, age, 1);

                if (m.current && age < 1.14f)
                {
                    RegisterJobActor(m.owner, "@mark/birth", m.at, age, 1);
                }
            }
        }
        static readonly string[][] iceFenceMotions ={
            new[]{"@ice/back2","@ice/back1"},new[]{"@ice/back2","@ice/back1"},
            new[]{"@ice/side2","@ice/side1"},new[]{"@ice/side2","@ice/side1"},
            new[]{"@ice/front2","@ice/front1","@ice/front3"}};

        void RegisterIceFence(PlayerState p)
        {
            if (p.RestoredIceFenceRoom != ViewedRoom || p.RestoredIceFenceUntil <= sim.TickIndex)
            {
                return;
            }

            float age = 2.960f - (p.RestoredIceFenceUntil - sim.TickIndex) * RaidSimulation.FixedStep;

            for (int i = 0; i < iceFenceMotions.Length; i++)
            {
                if (p.RestoredIceFenceHp[i] <= 0)
                {
                    continue;
                }

                var at = RaidSimulation.IceFencePosition(p, i);
                int facing = (i == 1 || i == 3 ? -1 : 1) * p.RestoredIceFenceFacing;

                foreach (string layer in iceFenceMotions[i])
                {
                    RegisterJobActor(p, layer, at, age, facing, 1);
                }
            }
        }

        void RegisterJihadTarget(PlayerState p)
        {
            if (p.RestoredLateJihadStage < 1 || p.RoomId != ViewedRoom || p.ActionDuration <= 0 || p.ActionElapsed >= p.ActionDuration ||
                SkillBook.Get(p.ActiveSkill, p.Job).SourceListIndex != 105)
            {
                return;
            }

            float elapsed = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;

            if (elapsed < .363f)
            {
                return;
            }

            ReadJobEffects();
            JobFxMotion start, end;

            if (!importedStacks.TryGetValue("darktemplar/@jihad/start", out start)
                || !importedStacks.TryGetValue("darktemplar/@jihad/end", out end))
            {
                return;
            }

            string name;
            float age;

            if (p.RestoredLateJihadStage == 1)
            {
                age = elapsed - .363f;
                name = age < start.duration * .001f ? "@jihad/start" : "@jihad/loop";

                if (name == "@jihad/loop")
                {
                    age -= start.duration * .001f;
                }
            }
            else
            {
                age = elapsed - (.665f + p.RestoredLateJihadExtra);

                if (age < 0 || age >= end.duration * .001f)
                {
                    return;
                }

                name = "@jihad/end";
            }

            RegisterJobActor(p, name, p.RestoredLateJihadPoint, age, p.ActionFacing);
        }

        void BeginJobSummons()
        {
            jobSummons.Clear();
            nextJobSummon = 0;

            if (!ProjectDawn.View.WorldDraw.Painting)
            {
                return;
            }

            if (markedSimulation != sim || sim.TickIndex < lastMarkTick)
            {
                renderedDarkMarks.Clear();
            }

            markedSimulation = sim;
            lastMarkTick = sim.TickIndex;
            seenDarkMarkOwners.Clear();

            foreach (var p in sim.Players)
            {
                if (p.Departed)
                {
                    continue;
                }

                if (p.Job == CharacterJob.FemaleDarkTemplar)
                {
                    RegisterDarkMark(p);
                    RegisterJihadTarget(p);
                    continue;
                }

                if (p.Job != CharacterJob.FemaleElementalist)
                {
                    continue;
                }

                RegisterIceFence(p);

                if (p.RestoredDecoyUntil > sim.TickIndex && p.RestoredDecoyRoom == ViewedRoom)
                {
                    RegisterJobActor(
                        p,
                        "@decoy",
                        p.RestoredDecoyOrigin,
                        30f - (p.RestoredDecoyUntil - sim.TickIndex) * RaidSimulation.FixedStep,
                        1,
                        1f);
                }

                if (p.RestoredHodorActive
                    && p.RestoredHodorRoom == ViewedRoom
                    && p.RestoredHodorAnimation >= 0
                    && p.RestoredHodorAnimation < hodorMotions.Length)
                {
                    RegisterJobActor(p, hodorMotions[p.RestoredHodorAnimation], p.RestoredHodorPosition,
                                        (sim.TickIndex - p.RestoredHodorStartTick) * RaidSimulation.FixedStep, p.RestoredHodorFacing);
                }
            }

            RenderableMarks();

            foreach (var z in sim.Zones)
            {
                if (!z.FromPlayer || z.RoomId != ViewedRoom || z.OwnerId < 0 || z.OwnerId >= sim.Players.Count || z.Skill < SkillBook.LegacySkillCount ||
                    z.Skill >= SkillBook.Count || SkillBook.Get((SkillId)z.Skill).Key != "nenmaster_67")
                {
                    continue;
                }

                ProjectDawn.Combat.RaidVector anchor;
                int grade;
                float age, gradeAge, endAge;

                if (!sim.NenFlowerPresentation(z, out anchor, out grade, out age, out gradeAge, out endAge))
                {
                    continue;
                }

                string motion;
                float time;

                if (age < .5f)
                {
                    motion = "@flower/seed";
                    time = age;
                }
                else if (endAge >= 0)
                {
                    motion = flowerEnd[grade];
                    time = endAge;
                }
                else if (gradeAge < flowerBirthDurations[grade])
                {
                    motion = flowerBirth[grade];
                    time = gradeAge;
                }
                else
                {
                    motion = flowerIdle[grade];
                    time = gradeAge - flowerBirthDurations[grade];
                }

                RegisterJobActor(sim.Players[z.OwnerId], motion, anchor, time, z.Facing);
            }

            // [normal] object tracks from DrawImportedWorldObjects(false) this frame (same ground y as an actor: over it, DrawJobSummonsTo)
            for (int i = 0; i < importedYSorted.Count; i++)
            {
                var a = importedYSorted[i];
                a.order = jobSummons.Count;
                jobSummons.Add(a);
            }

            importedYSorted.Clear();
            jobSummons.Sort(CompareJobSummons);
        }
        // farthest first; at the same key the other world actors before engine/object tracks, tracks by creation order
        static readonly Comparison<JobWorldActor> CompareJobSummons = (a, b) =>
            a.sortY != b.sortY
                ? b.sortY.CompareTo(a.sortY)
                : a.track != b.track ? (a.track ? 1 : -1) : a.track ? a.serial.CompareTo(b.serial) : a.order.CompareTo(b.order);

        void DrawJobSummonsTo(float depth)
        {
            // a [normal] object track at the same ground y as the actor is drawn after (over) it: CNRDObjectManager::sort
            //  1459b8d10 is a stable ascending sort on y + order and objects are appended after the characters
            while (nextJobSummon < jobSummons.Count && (jobSummons[nextJobSummon].sortY > depth ||
                  jobSummons[nextJobSummon].sortY == depth && !jobSummons[nextJobSummon].track))
            {
                var actor = jobSummons[nextJobSummon++];
                using var summonScope = ProjectDawn.View.ActorPass.Actor(
                    ProjectDawn.View.ActorKind.Summon,
                    nextJobSummon - 1); // Phase 4.7: one ActorView per drawn summon / job world object
                if (ProjectDawn.View.ActorPass.Active != null)
                {
                    ProjectDawn.View.ActorPass.Foot(actor.track ? actor.foot : ScreenPoint(actor.at));
                }

                if (actor.track)
                {
                    DrawImportedLayers(
                        actor.job,
                        actor.motion,
                        actor.age,
                        actor.foot,
                        actor.scale,
                        actor.facing,
                        new Color(1, 1, 1, actor.alpha),
                        true,
                        actor.aimDeg,
                        actor.stretch,
                        actor.alphaCap > 0f ? actor.alphaCap : 1f);
                    continue;
                }

                var foot = ScreenPoint(actor.at);
                foot.y -= actor.height * 1.15f;
                DrawImportedLayers(actor.owner.Job, actor.motion, actor.age, foot, 1.15f, actor.facing,
                    new Color(1, 1, 1, ImportedPartyEffectAlpha(actor.owner.Id)), true);
            }
        }
    }
}

