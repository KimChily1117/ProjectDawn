using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-11-21 (user: "전투 리소스를 준비하고 있습니다 571 / 1321" slow for Bakal and Nabel, Nabel's matching window late):
    // background incremental loading from town onward. While the player is in town or waiting in matching, the atlases of the town
    // district's raid (learned list v2, RaidDemoApp.AtlasPool.cs) are read and decoded on the worker threads a few at a time; uploads are
    // time-sliced (one per frame, only when its predicted cost fits ~4 ms; bigger ones stay decoded and go up on the loading screen), so a
    // town frame stays well under 6.9 ms (144 fps). The raid loading screen then waits only for the critical part of the same plan.
    //  Plan order: raid entries first drawn in the first 15 s, the same for the party's job lists, the party's looks, the art the loading
    //  screen / first raid frame reads at once (cut-ins, Muse warm-up set, Nabel entry art), then everything else by first use.
    //  --no-atlas-prewarm turns the town part off (the loading screen still uses the plan).
    public sealed partial class RaidDemoApp
    {
        static readonly bool atlasPrewarmOn = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-atlas-prewarm") < 0
            && Array.IndexOf(
                Environment.GetCommandLineArgs(),
                "--qa-headless-dummy") < 0; // the argument itself: static fields of other partial files may not be set yet
        // 2026-12-06 12p QA: a dummy seat (--qa-headless-dummy -batchmode -nographics, Run-Nabel4Trace -RealSeats) draws nothing, so it reads / decodes no atlas
        //  ahead (pool workers, prewarm, Nabel read-ahead): eleven such processes beside one real client left no CPU for the room hosts' proposals.
        internal static readonly bool QaHeadlessDummy = Array.IndexOf(
            Environment.GetCommandLineArgs(),
            "--qa-headless-dummy") >= 0; // the runner passes it with -batchmode (Unity hides -batchmode from the args; Application.isBatchMode cannot run in a static initializer)
        const long AtlasTownInflightCap = 512L << 20; // decoded pixels kept in RAM while in town (uploaded later on the loading screen)
        float atlasCampLongAt; // 2026-12-07: next long upload in the raid's start area (RaidDemoApp.cs camp pump)
        bool prewarmRewardMusic;
        string prewarmKey;
        List<string> prewarmOrder;
        int prewarmContent, prewarmJob, prewarmParty, prewarmListVersion;
        int prewarmIndex, prewarmCountdown, prewarmRequested;
        float prewarmEnteredAt = -1, prewarmBegin;
        static int atlasListVersion;

        // The plan for a raid: critical first. Allocates; called when the plan changes and on the loading screen, never per frame.
        List<string> AtlasPlanOrder(string raid, out int criticalCount, out int listed)
        {
            var order = new List<string>();
            var seen = new HashSet<string>();
            listed = 0;
            var keys = new List<string> { raid };

            // 2026-12-01 nabel-stutter: only the two jobs that have a learned list -- an imported job (Nen Master, Elementalist ...) used to pull in the
            //  Berserker list (1.07 GB of BerserkerPc art it never draws, held in the pool for the whole raid); its own effect pages are read by PlayableJobEffects
            foreach (var job in PlanJobs())
            {
                if (job != CharacterJob.Muse && job != CharacterJob.Berserker)
                {
                    continue;
                }

                string k = job == CharacterJob.Muse ? "job-muse" : "job-berserker";

                if (!keys.Contains(k))
                {
                    keys.Add(k);
                }
            }

            var timed = new List<KeyValuePair<string, float>>();
            var rest = new List<KeyValuePair<string, float>>();

            foreach (var key in keys)
            {
                var list = ReadAtlasList(key);
                listed += list.Count;

                foreach (var kv in list)
                {
                    (kv.Value >= 0 && kv.Value <= AtlasCriticalSeconds ? timed : rest).Add(kv);
                }
            }

            timed.Sort((a, b) => a.Value.CompareTo(b.Value));

            foreach (var kv in timed)
            {
                if (seen.Add(kv.Key))
                {
                    order.Add(kv.Key);
                }
            }

            // looks: the party in matching / on the loading screen, else my own
            var looks = new List<string>();

            if (matchingMembers != null && matchingMembers.Length > 0 && (AtMatching || AtLoading))
            {
                foreach (var m in matchingMembers)
                {
                    looks.Add(m.Appearance);
                }
            }
            else
            {
                looks.Add(flowMe != null && !string.IsNullOrEmpty(flowMe.Appearance) ? flowMe.Appearance : localLook);
            }

            foreach (var look in looks)
            {
                foreach (var r in LookAtlases(look))
                {
                    if (seen.Add(r))
                    {
                        order.Add(r);
                    }
                }
            }

            // read at once on the loading screen (cut-ins, PreloadCutscenes; Muse warm-up, WarmMuseOriginalBeforeAdmission) or by the
            //  first raid frame (Nabel: LoadNabelArt's GetSheet / LoadAtlas calls)
            foreach (var r in UltimateCutAtlases(LocalJob))
            {
                if (seen.Add(r))
                {
                    order.Add(r); // 2026-11-30 original cut-ins of the local job (RaidDemoApp.UltimateCutscene.cs)
                }
            }

            if (AtLoading)
            {
                PrepareMuseOriginalWarmup();

                foreach (var e in museWarmQueue)
                {
                    if (seen.Add(e.resource))
                    {
                        order.Add(e.resource);
                    }
                }
            } // its manifests are read on the loading screen anyway
            if (raid == "raid" + ProjectDawn.Combat.RaidCatalog.Nabel)
            {
                foreach (var r in NabelEntryAtlases())
                {
                    if (seen.Add(r))
                    {
                        order.Add(r);
                    }
                }
            }

            if (raid == "raid" + ProjectDawn.Combat.RaidCatalog.Ergon)
            {
                foreach (var r in ErgonEntryAtlases())
                {
                    if (seen.Add(r))
                    {
                        order.Add(r);
                    }
                }
            } // 2026-12-11 Ergon stage 2 (coordinator: [HITCH] 596 ms at the first N3 art): the whole Ergon manifest before the fight

            criticalCount = order.Count;

            // 2026-12-01: the party jobs' shared cut-ins (1st / 2nd awakening play on every screen), only for jobs really in the party -- not critical, read right after
            foreach (var pj in PlanJobs())
            {
                if (pj != LocalJob)
                {
                    foreach (var r in UltimateCutAtlases(pj, true))
                    {
                        if (seen.Add(r))
                        {
                            order.Add(r);
                        }
                    }
                }
            }

            var later = new List<KeyValuePair<string, float>>();

            foreach (var kv in rest)
            {
                if (kv.Value >= 0)
                {
                    later.Add(kv);
                }
            }

            later.Sort((a, b) => a.Value.CompareTo(b.Value));

            foreach (var kv in later)
            {
                if (seen.Add(kv.Key))
                {
                    order.Add(kv.Key); // first drawn after the critical window, earliest first
                }
            }

            foreach (var kv in rest)
            {
                if (kv.Value < 0 && seen.Add(kv.Key))
                {
                    order.Add(kv.Key); // unknown time (migrated v1 entries) last
                }
            }

            return order;
        }

        // 2026-12-06 no-loading entry: what the first raid frames read at once whatever the list says -- the party's looks (or my own), the
        //  local job's cut-ins (PreloadCutscenes in the Ready action), the Muse warm-up set, the Nabel entry art (LoadNabelArt on the first
        //  HUD frame). The same groups AtlasPlanOrder puts after the timed part of its critical set. Allocates; once per entry.
        List<string> AtlasEntrySet(string raid)
        {
            var order = new List<string>();
            var seen = new HashSet<string>();
            var looks = new List<string>();

            if (matchingMembers != null && matchingMembers.Length > 0 && (AtMatching || AtLoading))
            {
                foreach (var m in matchingMembers)
                {
                    looks.Add(m.Appearance);
                }
            }
            else
            {
                looks.Add(flowMe != null && !string.IsNullOrEmpty(flowMe.Appearance) ? flowMe.Appearance : localLook);
            }

            foreach (var look in looks)
            {
                foreach (var r in LookAtlases(look))
                {
                    if (seen.Add(r))
                    {
                        order.Add(r);
                    }
                }
            }

            foreach (var r in UltimateCutAtlases(LocalJob))
            {
                if (seen.Add(r))
                {
                    order.Add(r);
                }
            }

            if (AtLoading)
            {
                PrepareMuseOriginalWarmup();

                foreach (var e in museWarmQueue)
                {
                    if (seen.Add(e.resource))
                    {
                        order.Add(e.resource);
                    }
                }
            }

            if (raid == "raid" + ProjectDawn.Combat.RaidCatalog.Nabel)
            {
                foreach (var r in NabelEntryAtlases())
                {
                    if (seen.Add(r))
                    {
                        order.Add(r);
                    }
                }
            }

            if (raid == "raid" + ProjectDawn.Combat.RaidCatalog.Ergon)
            {
                foreach (var r in ErgonEntryAtlases())
                {
                    if (seen.Add(r))
                    {
                        order.Add(r);
                    }
                }
            } // 2026-12-11 Ergon stage 2 (coordinator: [HITCH] 596 ms at the first N3 art): the whole Ergon manifest before the fight

            // Use the existing loading deadline and worker queue for first-cast
            // sheets while matching. The confirmed party gets its full skill plan on entry.
            if (PlanJobs().Contains(CharacterJob.Berserker))
                foreach (var key in ErgonAtlasPlan.BerserkerCombatResources())
                    if (seen.Add(key)) order.Add(key);

            if (StreamFor(raid))
                foreach (var key in StreamCommon(raid))
                    if (seen.Add(key)) order.Add(key);

            return order;
        }

        List<CharacterJob> PlanJobs()
        {
            var jobs = new List<CharacterJob> { LocalJob };

            if (matchingMembers != null && (AtMatching || AtLoading))
            {
                foreach (var m in matchingMembers)
                {
                    var j = (CharacterJob)m.Job;

                    if (!jobs.Contains(j))
                    {
                        jobs.Add(j);
                    }
                }
            }

            return jobs;
        }

        List<string> LookAtlases(string look)
        {
            var list = new List<string>();

            if (string.IsNullOrEmpty(look))
            {
                return list;
            }

            List<BkLayer> layers = IsMuseLook(look) ? (MusePcReady ? MuseLayersFor(look) : null) : (bk != null ? LayersFor(look) : null);

            if (layers != null)
            {
                foreach (var l in layers)
                {
                    if (!string.IsNullOrEmpty(l.resource))
                    {
                        list.Add(l.resource);
                    }
                }
            }

            return list;
        }
        // The atlases LoadNabelArt reads at once (GetSheet / LoadAtlas, not SheetSoon): AnimaOriginalSlash, the phase-2 transition sheet and
        //  the three LoadAtlas calls (RaidDemoApp.Nabel.cs / NabelCinematic.cs / AnimaOriginalSlash.cs -- read here, not changed).
        static List<string> nabelEntryAtlases;

        static List<string> NabelEntryAtlases()
        {
            if (nabelEntryAtlases != null)
            {
                return nabelEntryAtlases;
            }

            var list = new List<string>();
            var slash = Resources.Load<TextAsset>("AnimaOriginalSlash/manifest");

            if (slash != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(slash.text).effects ?? new BkEffect[0])
                {
                    list.Add(e.resource);
                }

                Resources.UnloadAsset(slash);
            }

            var cine = Resources.Load<TextAsset>("NabelCinematic/manifest");

            if (cine != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(cine.text).effects ?? new BkEffect[0])
                {
                    if (e.id == "nabel_phase2_transition" && !NabelPhase2HdAvailable)
                    {
                        list.Add(e.resource);
                    }
                }

                Resources.UnloadAsset(cine);
            } // 2026-12-07: the old transition atlas only without NabelCinematicHd
            list.Add("NabelCinematic/phase2_background");
            list.Add("NabelExpansionExtra/anima2_stage");
            list.Add("NabelExpansionExtra/eldir2_stage");
            return nabelEntryAtlases = list;
        }

        // 2026-12-11 깨어난 숲 (극) (raid content 4): every atlas of Resources/Ergon/manifest (Tools/ImportErgonArt.py: the boss bodies, the
        //  stage 1-2 objects and explosions). ErgonPresenter.LoadArt only queues them with SheetSoon on the first boss frame, so the first
        //  use of an attack's art decoded in the fight (QA log [HITCH] 596 ms at the first N3 clip); they are now part of the raid4 entry set,
        //  with the shared SimpleWarning sheets.
        static List<string> ergonEntryAtlases;

        static List<string> ErgonEntryAtlases()
        {
            if (ergonEntryAtlases != null)
            {
                return ergonEntryAtlases;
            }

            var list = new List<string>();
            var doc = Resources.Load<TextAsset>("Ergon/manifest");

            if (doc != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects ?? new BkEffect[0])
                {
                    list.Add(e.resource);
                }

                Resources.UnloadAsset(doc);
            }

            // PROJECT RULE: the actor draws the composited entry pages before the first
            // attack. The base manifest above only contains their low-resolution fallback.
            list.Add("Ergon/full/ergon_incoming_full");
            list.Add("Ergon/full/ergon_rest_full");

            // every Ergon pattern draws its [CREATE SIMPLE WARNING] through the shared original warning sheets (the stage-2 QA run's first
            //  N1 arc decoded SimpleWarning/circle200 in the fight: [HITCH] 579 ms)
            foreach (var r in new[] { "SimpleWarning/circle200", "SimpleWarning/circle500", "SimpleWarning/circle1000", "SimpleWarning/circle2000",
                "SimpleWarning/circle3000", "SimpleWarning/line" })
            {
                list.Add(r);
            }

            // Move the first-use uploads under the existing entry deadline. The
            // current fight should never have to synchronously decode these sheets.
            foreach (var key in ErgonAtlasPlan.EntryResources(false))
                if (!list.Contains(key)) list.Add(key);
            return ergonEntryAtlases = list;
        }

        // Every frame from SampleFrameRate, before the pump. Login / character select / town / matching.
        void UpdateAtlasPrewarm()
        {
            if (AtTown)
            {
                raidSceneMoveAt = -1; // a raid move that never became a transition (disconnect) must not shorten the next wait
            }

            if (!atlasPoolOn || !atlasPrewarmOn || !flowMode)
            {
                return;
            }

            bool town = (AtTown || AtMatching) && !flowBusy && flowMe != null;
            // 2026-11-21 (user): from the login / character-select screens on -- no raid is chosen there yet, so the menu plan is what
            //  both raids draw + the job lists of the listed characters (all jobs on the login screen) + their looks + the cut-ins
            bool menu = (AtLoginScreen || AtCharacters) && !flowBusy;

            if (!town && !menu)
            {
                prewarmEnteredAt = -1;
                return;
            }

            float now = Time.realtimeSinceStartup;

            if (prewarmEnteredAt < 0)
            {
                prewarmEnteredAt = now;
            }

            if (now - prewarmEnteredAt < 1f)
            {
                return; // let the town scene settle first
            }

            // the matching countdown art, one texture a frame (FlowMatch's PreloadCountdownArt then finds them loaded)
            if (prewarmCountdown < 34)
            {
                if (prewarmCountdown < 30)
                {
                    RewardTexture("countdown", prewarmCountdown);
                }
                else
                {
                    RewardTexture(
                        "bakal_message",
                        prewarmCountdown == 30 ? 0 : prewarmCountdown == 31 ? 1 : prewarmCountdown == 32 ? 2 : 7);
                }

                prewarmCountdown++;
            }
            // 2026-12-07 no-loading polish: the Ready step's own work moves to town (one frame each, after the countdown art): the result
            //  music (read in the background since this round) and the district raid's clear video player (RaidDemoApp.ClearCinematic.cs).
            else if (!menu && AtTown && !AtMatching && !flowBusy)
            {
                if (!prewarmRewardMusic)
                {
                    prewarmRewardMusic = true;
                    PreloadRewardMusic();
                }
                else
                {
                    WarmClearCinematicInTown(FlowTownContentId);
                }
            }

            // plan identity without building a string each frame
            // PROJECT RULE: the training door sits in public Hendon, where the
            // default raid selector still points to Bakal until confirmation.
            bool atTrainingDoor = StreamEnabled && !menu && flowPublic && flowHendon && flowMe?.PosInfo != null
                && HendonTown.TrainingDoorAt(flowMe.PosInfo.PosX, flowMe.PosInfo.PosY);
            int content = menu ? 0 : atTrainingDoor ? ProjectDawn.Combat.RaidCatalog.Training : FlowTownContentId,
                job = menu
                ? MenuSignature()
                : (int)LocalJob,
                party = AtMatching ? MatchingSignature() : 0;

            if (prewarmOrder == null
                || content != prewarmContent
                || job != prewarmJob
                || party != prewarmParty
                || atlasListVersion != prewarmListVersion)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                prewarmContent = content;
                prewarmJob = job;
                prewarmParty = party;
                prewarmListVersion = atlasListVersion;
                string raid = menu ? "menu" : "raid" + content;
                prewarmKey = raid;
                int critical, listed;
                prewarmOrder = menu ? AtlasMenuPlan(out critical, out listed) : AtlasPlanOrder(raid, out critical, out listed);
                prewarmIndex = 0;
                prewarmRequested = 0;
                prewarmBegin = now;
                // 2026-12-07 no-loading polish (Phase B: only 25-34 of 132-171 entry atlases were ready when the entry began): the entry set
                //  (AtlasEntrySet: the party's looks in matching, the local cut-ins, the Nabel entry art) goes first and to the priority queue.
                //  Before, it sat behind the 545-601 timed atlases of the plan, and the town read-ahead stops once 512 MB of big decoded
                //  atlases wait for their upload, so it was rarely reached. Decoded entry atlases wait in RAM and go up under the black screen
                //  (about 0.3-0.4 ms per MB); the plan rebuilds when the matching party is known (countdown), so the party's looks follow.
                int entryCount = 0;

                if (SeamlessEntry && !menu)
                {
                    var entry = AtlasEntrySet(raid);
                    var inEntry = new HashSet<string>(entry);

                    foreach (var r in prewarmOrder)
                    {
                        if (!inEntry.Contains(r))
                        {
                            entry.Add(r);
                        }
                    }

                    prewarmOrder = entry;
                    entryCount = inEntry.Count;

                    for (int i = 0; i < entryCount; i++)
                    {
                        RequestAtlas(prewarmOrder[i], null, true);
                    }

                    prewarmIndex = entryCount;
                }

                AtlasReleaseExcept(new HashSet<string>(prewarmOrder), "prewarm " + raid);
                Debug.Log("[ATLAS_PREWARM] plan raid=" + raid + " stage=" + FlowStageName + " listed=" + listed + " order=" + prewarmOrder.Count + " critical=" + critical + " entryFirst=" + entryCount + " planMs=" + watch.Elapsed.TotalMilliseconds.ToString(
                    "F1",
                    System.Globalization.CultureInfo.InvariantCulture) + " " + AtlasPoolStatus());
            }

            if (prewarmOrder == null)
            {
                return;
            }

            // a few at a time: the worker threads stay busy, the queue stays short (the loading screen can still put its critical set first)
            while (prewarmIndex < prewarmOrder.Count && atlasWanted.Count + atlasWantedFirst.Count + atlasReadingJobs.Count + atlasWork.Count < 6
                   && atlasPoolBytes + atlasInflightBytes < AtlasPoolBudget && atlasInflightBytes < AtlasTownInflightCap)
            {
                if (RequestAtlas(prewarmOrder[prewarmIndex++], null, false))
                {
                    prewarmRequested++;
                }
            }

            if (prewarmIndex == prewarmOrder.Count && prewarmBegin > 0 && atlasJobs.Count == 0)
            {
                Debug.Log("[ATLAS_PREWARM] done raid=" + prewarmKey + " requested=" + prewarmRequested + " seconds=" + (now - prewarmBegin).ToString(
                    "F1",
                    System.Globalization.CultureInfo.InvariantCulture) + " " + AtlasPoolStatus());
                prewarmBegin = 0;
            }
        }

        int MenuSignature()
        {
            int h = AtLoginScreen ? 7 : 11;

            for (int i = 0; i < flowCharacters.Count; i++)
            {
                var c = flowCharacters[i];
                h = h * 31 + c.Job;

                if (c.Appearance != null)
                {
                    h = h * 31 + c.Appearance.GetHashCode();
                }
            }

            return h;
        }

        // Login / character select: atlases both raids draw (each list's critical part first), the listed characters' job lists and looks,
        //  the cut-in frames. Once a town district is entered its own plan replaces this one (what both share stays).
        List<string> AtlasMenuPlan(out int criticalCount, out int listed)
        {
            var order = new List<string>();
            var seen = new HashSet<string>();
            listed = 0;
            var a = ReadAtlasList("raid" + ProjectDawn.Combat.RaidCatalog.Bakal);
            var b = ReadAtlasList("raid" + ProjectDawn.Combat.RaidCatalog.Nabel);
            listed = a.Count + b.Count;
            var inB = new Dictionary<string, float>();

            foreach (var kv in b)
            {
                inB[kv.Key] = kv.Value;
            }

            var common = new List<KeyValuePair<string, float>>();

            foreach (var kv in a)
            {
                float t;

                if (inB.TryGetValue(kv.Key, out t))
                {
                    common.Add(new KeyValuePair<string, float>(kv.Key, kv.Value < 0 ? t : t < 0 ? kv.Value : Mathf.Min(kv.Value, t)));
                }
            }

            var jobs = new List<CharacterJob>();

            if (AtLoginScreen || flowCharacters.Count == 0)
            {
                jobs.Add(CharacterJob.Berserker);
                jobs.Add(CharacterJob.Muse);
            }
            else
            {
                foreach (var c in flowCharacters)
                {
                    var j = (CharacterJob)c.Job;

                    if (!jobs.Contains(j))
                    {
                        jobs.Add(j);
                    }
                }
            }

            var jobLists = new List<List<KeyValuePair<string, float>>>();

            foreach (var j in jobs)
            {
                if (j != CharacterJob.Muse && j != CharacterJob.Berserker)
                {
                    continue;
                }

                var l = ReadAtlasList(j == CharacterJob.Muse ? "job-muse" : "job-berserker");
                listed += l.Count;
                jobLists.Add(l);
            } // 2026-12-01: imported jobs have no learned list
            var timed = new List<KeyValuePair<string, float>>();

            foreach (var kv in common)
            {
                if (kv.Value >= 0 && kv.Value <= AtlasCriticalSeconds)
                {
                    timed.Add(kv);
                }
            }

            foreach (var l in jobLists)
            {
                foreach (var kv in l)
                {
                    if (kv.Value >= 0 && kv.Value <= AtlasCriticalSeconds)
                    {
                        timed.Add(kv);
                    }
                }
            }

            timed.Sort((x, y) => x.Value.CompareTo(y.Value));

            foreach (var kv in timed)
            {
                if (seen.Add(kv.Key))
                {
                    order.Add(kv.Key);
                }
            }

            foreach (var c in flowCharacters)
            {
                foreach (var r in LookAtlases(c.Appearance))
                {
                    if (seen.Add(r))
                    {
                        order.Add(r);
                    }
                }
            }

            foreach (var r in UltimateCutAtlases(LocalJob))
            {
                if (seen.Add(r))
                {
                    order.Add(r); // 2026-11-30 original cut-ins of the local job (RaidDemoApp.UltimateCutscene.cs)
                }
            }

            criticalCount = order.Count;

            foreach (var kv in common)
            {
                if (seen.Add(kv.Key))
                {
                    order.Add(kv.Key);
                }
            }

            foreach (var l in jobLists)
            {
                foreach (var kv in l)
                {
                    if (seen.Add(kv.Key))
                    {
                        order.Add(kv.Key);
                    }
                }
            }

            return order;
        }

        int MatchingSignature()
        {
            if (matchingMembers == null)
            {
                return 1;
            }

            int h = matchingMembers.Length + 1;

            for (int i = 0; i < matchingMembers.Length; i++)
            {
                var m = matchingMembers[i];
                h = h * 31 + m.Job;

                if (m.Appearance != null)
                {
                    h = h * 31 + m.Appearance.GetHashCode();
                }
            }

            return h;
        }
        // The loading screen's deadline: the server ends the raid with SceneReadyTimeout 30 s after it started waiting (GameRoom_Raid.cs);
        //  that clock starts about when S_SceneMove is sent, and the client holds S_SceneMove through the 4 s matching countdown. C_SceneReady
        //  goes out after the atlas wait, the bounded Muse warm-up, the Nabel music decode and PrepareClearCinematic / PreloadCutscenes /
        //  PrepareDawnHud, so the atlas wait ends 20 s after S_SceneMove arrived at the latest (18 s of its own at most, as before).
        float raidSceneMoveAt = -1;

        float RaidLoadingDeadline(float ownSeconds)
        {
            float now = Time.realtimeSinceStartup, own = now + ownSeconds;
            return raidSceneMoveAt > 0 ? Mathf.Min(own, raidSceneMoveAt + 20f) : own;
        }
    }
}
