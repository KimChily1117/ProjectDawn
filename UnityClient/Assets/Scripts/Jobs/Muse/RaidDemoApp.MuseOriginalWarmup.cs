using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Shared awakening and the commonly used party heal are warmed on peers;
        // the remaining PC atlases stay lazy.
        static readonly string[] MuseWarmWorldStages ={
            "muse_finale_body_party","muse_finale_floor","muse_finale_end","muse_finale_encore",
            "muse_stage_body_party","muse_stage_floor","muse_stage_finish",
            "muse_nightdream_back","muse_nightdream_front"
        };
        static readonly string[] MuseWarmLocalStages ={
            "muse_finale_background_a","muse_finale_cover_a","muse_finale_background_b",
            "muse_finale_band_bass","muse_finale_band_drums","muse_finale_band_keyboard",
            "muse_finale_body_self","muse_finale_cover_b","muse_finale_subtitle",
            "muse_stage_background","muse_stage_body","muse_stage_cover"
        };
        static readonly string[] MuseWarmLocalCuts = { "archer_muse_neo", "archer_muse_encore", "neo_archer_muse_encore" };
        readonly Queue<BkEffect> museWarmQueue = new Queue<BkEffect>();
        readonly HashSet<string> museWarmResources = new HashSet<string>(StringComparer.Ordinal);
        bool museWarmWorldQueued, museWarmLocalQueued;
        int museWarmDecodeFrame = -1, museWarmDecoded, museWarmFailed, museWarmReported = -1;
        float museWarmTotalMs, museWarmMaxMs;

        void QueueMuseWarmEffect(string id)
        {
            if (string.IsNullOrEmpty(id) || !fx.TryGetValue(id, out var effect) || string.IsNullOrEmpty(effect.resource))
            {
                return;
            }

            if (museWarmResources.Add(effect.resource))
            {
                museWarmQueue.Enqueue(effect);
            }
        }

        void QueueMuseWarmStages(string[] ids)
        {
            foreach (var id in ids)
            {
                if (!museOriginalStages.TryGetValue(id, out var stage))
                {
                    continue;
                }

                foreach (var layer in stage.layers ?? Array.Empty<MuseOriginalLayer>())
                {
                    if (layer.maskOnly)
                    {
                        continue;
                    }

                    foreach (var frame in layer.frames ?? Array.Empty<AnimaSlashFrame>())
                    {
                        if (frame.skip || frame.image < 0)
                        {
                            continue;
                        }

                        QueueMuseWarmEffect(string.IsNullOrEmpty(frame.effect) ? layer.effect : frame.effect);
                    }
                }
            }
        }

        void PrepareMuseOriginalWarmup()
        {
            LoadMuseOriginalArt();

            if (!museWarmWorldQueued)
            {
                museWarmWorldQueued = true;
                QueueMuseWarmStages(MuseWarmWorldStages);
            }

            // The selected slots survive scene loading, where flowMe is intentionally cleared.
            if (!museWarmLocalQueued && (LocalJob == CharacterJob.Muse || slotsJob == CharacterJob.Muse))
            {
                museWarmLocalQueued = true;
                QueueMuseWarmStages(MuseWarmLocalStages); // 2026-11-30: cut-in frames come from UltimateCutscenes (prewarm list)
            }
        }

        void UpdateMuseOriginalWarmup()
        {
            // Never insert a warmup decode into a running combat frame. Network polling runs first.
            if (inGame && sim != null && sim.Mode == EncounterMode.Fighting)
            {
                return;
            }

            if (atlasFadePause)
            {
                return; // 2026-12-07: not during the seamless fade-out (one synchronous sheet decode a frame)
            }

            PrepareMuseOriginalWarmup();

            while (museWarmQueue.Count > 0)
            {
                var effect = museWarmQueue.Peek();

                if (sheets.ContainsKey(effect.resource))
                {
                    museWarmQueue.Dequeue();
                    continue;
                }

                if (museWarmDecodeFrame == Time.frameCount)
                {
                    return;
                }

                museWarmDecodeFrame = Time.frameCount;
                museWarmQueue.Dequeue();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                float elapsed = (float)watch.Elapsed.TotalMilliseconds;
                museWarmTotalMs += elapsed;
                museWarmMaxMs = Mathf.Max(museWarmMaxMs, elapsed);
                museWarmDecoded++;

                if (sheet.Texture == null)
                {
                    museWarmFailed++;
                }

                if (museWarmQueue.Count > 0)
                {
                    return;
                }
            }

            if (museWarmReported != museWarmResources.Count)
            {
                museWarmReported = museWarmResources.Count;
                Debug.Log("[MUSE_WARMUP] ready resources=" + museWarmResources.Count + " decoded=" + museWarmDecoded + " failed=" + museWarmFailed +
                    " local_cutscene=" + museWarmLocalQueued + " total_ms=" + museWarmTotalMs.ToString("F1") + " max_frame_ms=" + museWarmMaxMs.ToString("F1"));
            }
        }

        IEnumerator WarmMuseOriginalBeforeAdmission()
        {
            PrepareMuseOriginalWarmup();

            // C_SceneReady is sent only after this bounded queue. Update keeps polling while yielded.
            while (museWarmQueue.Count > 0)
            {
                UpdateMuseOriginalWarmup();

                if (museWarmQueue.Count > 0)
                {
                    yield return null;
                }
            }
        }
    }
}
