using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // PROJECT RULE: one process can switch raids. Rebuild both working sets from
        // the destination each time, and keep the legacy path for paired measurements.
        static readonly bool StreamEnabled = Array.IndexOf(Environment.GetCommandLineArgs(), "--legacy-content-stream") < 0;
        readonly HashSet<string> streamKeep = new HashSet<string>();
        readonly HashSet<string> streamStage = new HashSet<string>();
        bool streamActive;
        int streamWindow = -1;
        float streamLargeAt, streamHistoryAt;

        static bool StreamFor(string raid) => StreamEnabled &&
            (raid == "raid1" || raid == "raid2" || raid == "raid3");

        IEnumerable<string> StreamCommon(string raid)
        {
            yield return "DamageFont/font";
            yield return "DamageFont/max";
            foreach (var job in PlanJobs())
            {
                if (job == CharacterJob.Berserker) yield return "Art/fx/rv_hellbenter_sword_normal";
                if (job != LocalJob && raid != "raid3")
                    foreach (var key in UltimateCutAtlases(job, true)) yield return key;
            }
            if (raid == "raid3") yield break;
            // Shared by the dragon intros despite its Nabel directory.
            if (raid == "raid1") yield return "NabelField/cinemascope";
            foreach (var key in WarningKeys) yield return key;
            if (raid == "raid2")
                foreach (var key in GuardKeys) yield return key;
        }

        void ResetContentStream(string raid)
        {
            streamKeep.Clear();
            streamStage.Clear();
            streamWindow = -1;
            streamLargeAt = streamHistoryAt = 0;
            streamActive = StreamFor(raid);
            if (streamActive)
                foreach (var key in StreamCommon(raid)) streamKeep.Add(key);
            Debug.Log("[CONTENT_STREAM] raid=" + raid + " enabled=" + streamActive + " common=" + streamKeep.Count);
        }

        // The old usage file recorded phase two in Bakal's first bucket. Reclassify
        // in memory, preserving relative first-use times and all unrelated keys.
        static float StreamStamp(string key, float stamp)
        {
            int stage;
            if (key.StartsWith("BakalOriginal/p2_", StringComparison.Ordinal)
                || key.StartsWith("BakalPhase2/", StringComparison.Ordinal)) stage = 5;
            else if (key.StartsWith("BakalOriginal/p1_", StringComparison.Ordinal)) stage = 4;
            else if (key.StartsWith("BakalDragons/hm_", StringComparison.Ordinal)
                || key.StartsWith("BakalDragons/v_hm_", StringComparison.Ordinal)) stage = 2;
            else if (key.StartsWith("BakalDragons/sp_", StringComparison.Ordinal)
                || key.StartsWith("BakalDragons/v_sp_", StringComparison.Ordinal)) stage = 3;
            else if (key.StartsWith("BakalDragons/sk_", StringComparison.Ordinal)
                || key.StartsWith("BakalDragons/v_sk_", StringComparison.Ordinal)) stage = 1;
            else return stamp;
            return stage * AtlasStageSpan + stamp % AtlasStageSpan;
        }

        void StreamPromote(string key)
        {
            if (!streamKeep.Contains(key) && streamStage.Add(key)) RequestAtlas(key, null, true);
        }

        void StreamEnter(int stage)
        {
            int old = atlasWantedFirst.Count;
            streamWindow = stage;
            streamStage.Clear();
            bool nabel = atlasUsageRaid == "raid2";
            bool bakal = atlasUsageRaid == "raid1";
            if (nabel && stage == 4)
                foreach (var key in SpearKeys) StreamPromote(key);
            if (bakal && stage >= 4)
                foreach (var key in TransitionKeys) StreamPromote(key);
            // The shipped Bakal list predates most P2 assets. Promote the jobs
            // already registered by the presenter, without parsing a second manifest.
            if (bakal && stage == 5)
                foreach (var effect in fx.Values)
                    if (effect?.resource != null && effect.resource.StartsWith("BakalOriginal/p2_", StringComparison.Ordinal))
                        StreamPromote(effect.resource);
            // Ordered by first draw. Nabel has a fixed successor, dragon order is chosen by the party.
            float from = stage * AtlasStageSpan;
            float end = from + AtlasStageSpan + ((nabel || bakal && stage == 4) && stage < 5 ? AtlasStageEarlySeconds : 0f);
            foreach (var pair in atlasRaidPlan)
            {
                if (pair.Value >= end) break;
                if (pair.Value >= from && (!bakal || stage != 0 || pair.Value < 15f)) StreamPromote(pair.Key);
            }
            // Move the new window ahead of stale priority requests without losing
            // callbacks. Started jobs are skipped by the normal dequeue path.
            int added = atlasWantedFirst.Count - old;
            if (added > 0)
                for (int i = 0; i < old; i++) atlasWantedFirst.Enqueue(atlasWantedFirst.Dequeue());
            AtlasHeldFirst(streamStage);
            if (atlasStagesOver.Count > 0) AtlasReleaseOverStages(256L << 20);
            Debug.Log("[CONTENT_STREAM] window=" + stage + " raid=" + atlasUsageRaid + " keys=" + streamStage.Count + " promoted=" + added);
        }

        // PROJECT RULE: the previous 5 ms hard cutoff could leave a decoded
        // 4 MiB tile waiting forever. Give the current stage one spaced upload
        // opportunity, still bounded to one tile, and back off after a slow frame.
        float StreamUploadLimit(float now)
        {
            if (!streamActive) return ErgonUploadLimit(now);
            if (now < streamLargeAt || Time.unscaledDeltaTime > .025f || probePrevUploadMs > 4f || probeUploadMs > 2f)
                return 5f;
            streamLargeAt = now + .05f;
            return 12f;
        }

        // Existing resource names, including assets absent from the first-use lists.
        static readonly string[] WarningKeys = {
            "SimpleWarning/circle1000",
            "SimpleWarning/circle200",
            "SimpleWarning/circle2000",
            "SimpleWarning/circle3000",
            "SimpleWarning/circle500",
            "SimpleWarning/line",
        };

        static readonly string[] GuardKeys = {
            "NabelGuardHud/guard_parts",
            "AnimaOriginalMechanics/anima_src_heal_132fd223",
            "AnimaOriginalMechanics/anima_src_base_circle_8a619931",
            "AnimaOriginalMechanics/anima_src_parring_circlewave_8653cde0",
            "AnimaOriginalMechanics/anima_src_parring_crosscore_dodge_b0022181",
            "AnimaOriginalMechanics/anima_src_parring_crosscore_normal_3e11e900",
            "AnimaOriginalMechanics/anima_src_parring_cube_e13c472a",
            "AnimaOriginalMechanics/anima_src_parring_directionalparticleglass_dodge_a10036e2",
            "AnimaOriginalMechanics/anima_src_parring_directionalparticleglass_normal_d60997e0",
            "AnimaOriginalMechanics/anima_src_parring_doughnutexring_7a85db94",
            "AnimaOriginalMechanics/anima_src_parring_waveexplosion_40350753",
            "NabelRaidBuff/helper",
            "NabelRaidBuff/shield_end",
            "NabelRaidBuff/shield_loop",
            "NabelRaidBuff/shield_start",
        };

        static readonly string[] SpearKeys = {
            "NabelP1Weather/notice_banner",
            "NabelPhase1/p1inc_wind",
            "NabelPhase1/p1spear_hit",
            "NabelPhase1/p1spear_loop",
            "NabelPhase1/p1spear_ready",
            "NabelPhase1/p1spear_shoot",
        };

        static readonly string[] TransitionKeys = {
            "BakalPhase2/descent",
            "BakalPhase2/eye_light",
            "BakalPhase2/face_fractal",
            "BakalPhase2/face_particle",
            "BakalPhase2/fall_background",
            "BakalPhase2/fire_face_a",
            "BakalPhase2/fire_face_b",
            "BakalPhase2/incoming",
            "BakalPhase2/rush_background",
            "BakalPhase2/screen",
            "BakalOriginal/p2_stay",
            "BakalOriginal/p2_move",
            "BakalOriginal/p2_normal1",
        };
    }
}
