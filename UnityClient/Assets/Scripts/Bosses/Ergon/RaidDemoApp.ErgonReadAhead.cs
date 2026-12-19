using System;
using System.Collections.Generic;
using ProjectDawn.Combat;
using UnityEngine;
using ErgonSegment = DnfRaidDemo.ErgonAtlasPlan.Segment;
using ErgonWindow = DnfRaidDemo.ErgonAtlasPlan.Window;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        static readonly bool legacyStream = Array.IndexOf(Environment.GetCommandLineArgs(), "--legacy-ergon-stream") >= 0;
        ErgonWindow ergonWarmWindow;
        bool StagedFinal => !legacyStream && (ergonWarmWindow == ErgonWindow.FinalArrival || ergonWarmWindow == ErgonWindow.Final
            || (ergonWarmWindow == ErgonWindow.Ex && (ergonWarmEx == 1 || ergonWarmEx == 4 || ergonWarmEx == 6)));
        int ergonWarmTick, ergonWarmEx, ergonWarmNormal = -1;
        bool ergonWarmSun;
        float ergonNextLargeUpload, ergonNextRead;
        readonly HashSet<string> ergonWarmSet = new HashSet<string>();
        readonly List<string> ergonWarmOrder = new List<string>();

        ErgonSegment ergonSegment;
        int ergonResidentEx = -1;
        readonly Queue<string> ergonRetiring = new Queue<string>();
        long ergonReclaimed;

        void ChangeErgonSegment(ErgonSegment active, int ex)
        {
            if (active == ErgonSegment.Final && ex < 0) ex = ergonResidentEx;
            if (active == ergonSegment && ex == ergonResidentEx) return;
            bool retryGiant = ergonSegment == ErgonSegment.Giant && active == ErgonSegment.Main;
            ergonSegment = active;
            ergonResidentEx = ex;
            if (active == ErgonSegment.Outside) ergonWarmWindow = ErgonWindow.None;

            // Drop stale worker requests and unclaimed pages first. Re-evaluate the pending
            // list on every change, including a replay rewind or an immediate re-entry.
            bool Old(string key) => ErgonAtlasPlan.Retired(key, active, ex) ||
                retryGiant && (key.StartsWith("Ergon/full/ergon2_g_", StringComparison.Ordinal) ||
                               key.StartsWith("Ergon/full/ergon2_giantscratch_", StringComparison.Ordinal));
            if (active != ErgonSegment.Opening) AtlasReleaseExcept(null, "ergon-" + active, Old);
            ergonRetiring.Clear();
            float after = Time.unscaledTime + 2f;
            foreach (var pair in sheets)
            {
                if (!Old(pair.Key))
                {
                    pair.Value.ErgonRetireAfter = 0;
                    continue;
                }
                pair.Value.ErgonRetireAfter = after;
                ergonRetiring.Enqueue(pair.Key);
            }
            Debug.Log($"[ERGON_STREAM] active={active} ex={ex} retiring={ergonRetiring.Count} reclaimedMB={ergonReclaimed >> 20}");
        }

        // PROJECT RULE: a late draw extends a sheet's grace period in GetSheet. Release
        // at most two textures per Update, including while back in town. No forced GC.
        void RetireErgonSheets(float now)
        {
            int count = Math.Min(2, ergonRetiring.Count);
            while (count-- > 0)
            {
                string key = ergonRetiring.Dequeue();
                if (!sheets.TryGetValue(key, out var sheet) || sheet.ErgonRetireAfter == 0) continue;
                if (now < sheet.ErgonRetireAfter)
                {
                    ergonRetiring.Enqueue(key);
                    continue;
                }
                sheets.Remove(key);
                var tex = sheet.Texture;
                if (tex != null && !textures.ContainsKey(key))
                {
                    ergonReclaimed += 4L * tex.width * tex.height;
                    Destroy(tex);
                }
            }
        }

        // PROJECT RULE: a 4K page exceeds the normal 5 ms limit. Give held pages an occasional
        // upload slot rather than leaving them in RAM until several are needed in one frame.
        float ErgonUploadLimit(float now)
        {
            if (!sim.IsErgon || atlasHeld.Count == 0 || now < ergonNextLargeUpload) return 5f;
            // Opening pages were already reserved on entry. Do not force large
            // speculative uploads from later phases into the first fight.
            if (ergonWarmWindow == ErgonWindow.Opening && !D2DStill.CoversScreen) return 5f;
            // No subsequent casts during the exit. Do not spend its frames
            // promoting speculative attack textures that can no longer play.
            if (sim.ErgonP3InLast) return 5f;
            // PROJECT RULE: one 4 MiB compressed tile per slot. Leave the frame after a
            // costly upload or a slow frame free; draw-time fallback is always available.
            if (StagedFinal && !D2DStill.CoversScreen)
            {
                if (Time.unscaledDeltaTime > .025f || probePrevUploadMs > 4f || probeUploadMs > 2f) return 5f;
                bool returning = ergonWarmWindow == ErgonWindow.Final && sim.Boss.Hp * 5L <= sim.Boss.MaxHp;
                ergonNextLargeUpload = now + (returning ? .25f : .05f);
            }
            else ergonNextLargeUpload = now + (D2DStill.CoversScreen || ergonWarmWindow == ErgonWindow.Wipe ? .04f : .20f);
            return float.MaxValue; // the pump still permits just one upload
        }

        static int ErgonNormalGroup(int act)
        {
            switch (act)
            {
                case ErgonP3Rules.NaA1: case ErgonP3Rules.NaE2: case ErgonP3Rules.NaE3: return 1;
                case ErgonP3Rules.NaA2: case ErgonP3Rules.NaE4: return 2;
                case ErgonP3Rules.NaA3: case ErgonP3Rules.NaE5: case ErgonP3Rules.NaE6: return 3;
                case ErgonP3Rules.Act8_00: case ErgonP3Rules.Act8_01: case ErgonP3Rules.Act8_02:
                case ErgonP3Rules.Act8_03: case ErgonP3Rules.Act8_04: return 8;
                case ErgonP3Rules.NaA4: case ErgonP3Rules.NaE7: case ErgonP3Rules.NaE68: return 4;
                case ErgonP3Rules.NaA5: case ErgonP3Rules.NaE8: return 5;
                case ErgonP3Rules.Act7_00: case ErgonP3Rules.Act7_01: case ErgonP3Rules.Act7_02: return 7;
                case ErgonP3Rules.Act9_00: case ErgonP3Rules.Act9_01: case ErgonP3Rules.Act9_02:
                case ErgonP3Rules.Act10_00: case ErgonP3Rules.Act10_01: case ErgonP3Rules.Act10_02: return 9;
                case ErgonP3Rules.Act11_00: case ErgonP3Rules.Act11_01: return 11;
                default: return -1;
            }
        }

        void ErgonReadAhead()
        {
            if (!atlasPoolOn || !sim.IsErgon || sim.ErgonRetryPending || sim.Mode != EncounterMode.Fighting || !fx.ContainsKey("ergon2_g_prod_start"))
            {
                ergonWarmWindow = ErgonWindow.None;
                return;
            }

            int slot = sim.ErgonPhase3 ? sim.ErgonP2Var[ErgonP3Rules.PNext] : 0;
            bool pre = sim.ErgonPhase3 && sim.ErgonAction == ErgonP3Rules.ActPre;
            int ex = ErgonAtlasPlan.ExIndex(legacyStream ? 0 : sim.ErgonP3ExSlot, slot, legacyStream || pre,
                ErgonP3Rules.ExSlotFirst, ErgonP3Rules.ExSlotLast);
            ErgonWindow next = ErgonAtlasPlan.Select(sim.ErgonToFinal || sim.ErgonPhase3, sim.ErgonShifting,
                sim.ErgonPhase2, sim.ErgonAction == ErgonP2Rules.ActE121 ? 0 : sim.ErgonFlowMs,
                sim.ErgonGiantMs, ex);
            if (sim.ErgonPhase3 && (sim.ErgonAction == ErgonP3Rules.ActEnd00 || sim.ErgonAction == ErgonP3Rules.ActEnd01))
                next = ErgonWindow.Wipe;
            if (!legacyStream && next == ErgonWindow.Final && (sim.ErgonToFinal || sim.ErgonFinalIntro))
                next = ErgonWindow.FinalArrival;
            bool sun = sim.ErgonGiant ? sim.ErgonGiantSun : sim.ErgonPhase2 && sim.ErgonP2Cur == 1;
            var active = sim.ErgonPhase3 ? ErgonSegment.Final : sim.ErgonToFinal
                ? (sim.ErgonGiantLast ? ErgonSegment.Giant : ErgonSegment.Main)
                : sim.ErgonGiant ? ErgonSegment.Giant : sim.ErgonPhase2 ? ErgonSegment.Main : ErgonSegment.Opening;
            if (active != ergonSegment || (ex >= 0 && ex != ergonResidentEx)) ChangeErgonSegment(active, ex);
            int normal = !legacyStream && next == ErgonWindow.Final ? ErgonNormalGroup(sim.ErgonAction) : -1;
            // The start pages have already been claimed when the line is active.
            // Queue the detonation separately to keep both plans under the pool budget.
            if ((normal == 2 && (sim.ErgonAction == ErgonP3Rules.NaE4 || sim.ErgonActionSeconds >= 3.2f)) ||
                (normal == 3 && sim.ErgonAction == ErgonP3Rules.NaE6 && sim.ErgonActionSeconds >= 2f))
                normal = 20;
            // Finish pages need not displace active attack pages early in the fight.
            if (!legacyStream && normal < 0 && next == ErgonWindow.Final && sim.Boss.Hp * 5L <= sim.Boss.MaxHp)
                normal = ErgonAtlasPlan.FinalPoseGroup;
            bool ex6Finish = !legacyStream && next == ErgonWindow.Ex && ex == 6 &&
                (sim.ErgonAction == ErgonP3Rules.X6E16 || sim.ErgonAction == ErgonP3Rules.X6E17 || sim.ErgonAction == ErgonP3Rules.X6E18);
            if (ex6Finish) normal = ErgonAtlasPlan.Ex6FinishGroup;
            bool sameWindow = next == ergonWarmWindow && sun == ergonWarmSun && ex == ergonWarmEx && sim.TickIndex >= ergonWarmTick;
            if (sameWindow && (normal < 0 || normal == ergonWarmNormal)) return;

            ergonWarmTick = sim.TickIndex;
            ergonWarmSun = sun;
            ergonWarmEx = ex;
            var previous = ergonWarmWindow;
            ergonWarmWindow = next;
            ergonNextRead = 0;
            if (next == ErgonWindow.Wipe) ergonNextLargeUpload = 0;
            // A new normal in the same window only promotes its own extras. Leave
            // common requests alone, and never unclaim a sheet still being drawn.
            if (!sameWindow) ergonWarmSet.Clear();
            else
                foreach (string id in ErgonAtlasPlan.NormalExtras(ergonWarmNormal))
                    if (fx.TryGetValue(id, out var oldExtra)) ergonWarmSet.Remove(oldExtra.resource);
            ergonWarmNormal = normal;
            ergonWarmOrder.Clear();
            long need = 0;

            void Add(BkEffect effect)
            {
                string key = effect.resource;
                if (string.IsNullOrEmpty(key) || sheets.ContainsKey(key) || textures.ContainsKey(key)
                    || !ergonWarmSet.Add(key)) return;
                if (atlasPool.ContainsKey(key)) return;
                if (!atlasJobs.TryGetValue(key, out var job) || !job.Counted)
                    need += 4L * effect.width * effect.height;
                ergonWarmOrder.Add(key);
            }

            void Include(ErgonWindow window)
            {
                foreach (string id in ErgonAtlasPlan.Clips(window, sun, legacyStream))
                    if (fx.TryGetValue(id, out var effect)) Add(effect);
            }

            if (normal >= 0)
                foreach (string id in ErgonAtlasPlan.NormalExtras(normal))
                    if (fx.TryGetValue(id, out var extra)) Add(extra);

            // The look-ahead clock can select GiantIntro while the player is still
            // fighting the marking pattern. Keep those sheets until the actual cut.
            if (!legacyStream && active == ErgonSegment.Main && (next == ErgonWindow.Main || next == ErgonWindow.GiantIntro))
            {
                foreach (string id in ErgonAtlasPlan.MarkClips.Split(' '))
                    if (fx.TryGetValue("ergon2_" + id, out var stamp)) Add(stamp);
                if (fx.TryGetValue("ergon2_neutralizeergon2p_00", out var broken)) Add(broken);
            }
            if (!legacyStream && next == ErgonWindow.Ex && !ex6Finish)
            {
                void IncludeEffect(string id)
                {
                    if (fx.TryGetValue("ergon3_a_passiveobject_" + id, out var layer)) Add(layer);
                }
                if (pre)
                    foreach (string id in ErgonAtlasPlan.PreClips.Split(' '))
                        if (fx.TryGetValue("ergon3_" + id, out var cast)) Add(cast);
                // These detached layers do not share the main motion prefix scanned below.
                if (ex == 0 || ex == 1 || ex == 2 || ex == 5 || ex == 6)
                {
                    IncludeEffect("moon_0_bulletwarningstart_00");
                    IncludeEffect("moon_0_bulletwarningshoot_00");
                }
                switch (ex)
                {
                    case 0:
                        IncludeEffect("attack_ex_0_avatar_dasheffect_00");
                        break;
                    case 1:
                        IncludeEffect("attack_ex_1_rainline_water_area_start_00");
                        IncludeEffect("attack_ex_1_rainline_water_area_loop_00");
                        IncludeEffect("attack_ex_1_rainline_water_area_end_00");
                        IncludeEffect("attack_ex_1_wateranimal_animal_move_0");
                        break;
                    case 2:
                        IncludeEffect("attack_ex_2_expring_exeffect_00");
                        IncludeEffect("attack_ex_2_deer_0_alteregoappear_00");
                        IncludeEffect("attack_ex_2_deer_0_alteregodisappear_00");
                        IncludeEffect("attack_ex_2_deer_0_deer_bullet_1");
                        break;
                    case 3:
                        IncludeEffect("attack_ex_3_staff_shoot_speed_effect_00");
                        IncludeEffect("attack_ex_3_staff_last_weaponspin_02");
                        IncludeEffect("attack_ex_3_staff_last_last_effect");
                        break;
                    case 4:
                        // A replay or late join can skip the dungeon's shared warning preload.
                        // LoadSimpleWarning opens the whole set on the first beam, even for a line.
                        if (!swLoaded)
                            foreach (string warning in WarningKeys)
                                if (!sheets.ContainsKey(warning) && ergonWarmSet.Add(warning) && !atlasPool.ContainsKey(warning))
                                    ergonWarmOrder.Add(warning);
                        foreach (string id in ErgonAtlasPlan.Ex4Priority())
                            if (fx.TryGetValue(id, out var beamOrImpact)) Add(beamOrImpact);
                        break;
                    case 5:
                        IncludeEffect("attack_ex_5_meteor_field_meteorfield_start_effect_00");
                        IncludeEffect("attack_ex_5_wave_prohibitedareaupwave_00");
                        break;
                    case 6:
                        // Keep the pull ahead of the capped, prefix-based EX sweep.
                        foreach (string id in ErgonAtlasPlan.Ex6Priority.Split(' '))
                            if (fx.TryGetValue("ergon3_" + id, out var layer6)) Add(layer6);
                        IncludeEffect("attack_ex_6_bead_bulletwarningshoot_00");
                        break;
                }
                if (ex == 1)
                    foreach (string id in ErgonAtlasPlan.Ex1Clips.Split(' '))
                        if (fx.TryGetValue("ergon3_" + id, out var firstVolley)) Add(firstVolley);
                if (ex == 6)
                {
                    IncludeEffect("attack_ex_6_blackhole_pull_end_effect_00");
                    IncludeEffect("attack_ex_6_blackhole_blackhole_shot_00");
                }
            }
            if (!legacyStream && next == ErgonWindow.Ex && ex == 5)
            {
                foreach (string id in ErgonAtlasPlan.MeteorClips.Split(' '))
                    if (fx.TryGetValue("ergon3_" + id, out var meteor)) Add(meteor);
                foreach (string id in ErgonAtlasPlan.Ex5Clips.Split(' '))
                    if (fx.TryGetValue("ergon3_" + id, out var line)) Add(line);
            }

            // A direct phase entry or late join can miss the preceding preparation window.
            if (next == ErgonWindow.GiantEarly && previous != ErgonWindow.GiantIntro) Include(ErgonWindow.GiantIntro);
            if (next == ErgonWindow.Ex && previous != ErgonWindow.Final && (legacyStream || (ex != 1 && ex != 4 && ex != 6))) Include(ErgonWindow.Final);
            if (!sameWindow && !sim.ErgonP3InLast) Include(next);
            if (next == ErgonWindow.Ex && !ex6Finish)
            {
                string body = "ergon3_attack_ex_" + ex + "_";
                string layer = "ergon3_a_attack_ex_" + ex + "_";
                string obj = "ergon3_po_attack_ex_" + ex + "_";
                // Only walk the table on a confirmed EX change. Keep room for warnings and
                // character skills. The normal draw path remains available for any cold page.
                foreach (var pair in fx)
                    if (pair.Key.StartsWith(body, StringComparison.Ordinal) && need < (384L << 20)) Add(pair.Value);
                foreach (var pair in fx)
                    if ((pair.Key.StartsWith(layer, StringComparison.Ordinal) || pair.Key.StartsWith(obj, StringComparison.Ordinal))
                        && need < (768L << 20)) Add(pair.Value);
            }

            // PROJECT RULE: the previous batch is often about to be drawn. The old make-room
            // pass evicted the giant arrival during GiantEarly and the main attack during
            // GiantIntro, just before their first frame. Protect only resident pages.
            // With both complete plans pinned the combined RGBA-equivalent
            // footprint can stall the priority queue before the giant even starts.
            // Keep the tail that still draws across this transition. Claimed
            // sheets never enter AtlasMakeRoom.
            if (next == ErgonWindow.GiantIntro && previous == ErgonWindow.Main)
            {
                // The tail swing can land after GiantIntro starts prefetching.
                string sky = sun ? "sun" : "moon";
                foreach (string part in new[] { "body", "front", "back", "bottom" })
                    if (fx.TryGetValue("ergon2_tailswing" + sky + "_" + part, out var swing)) Add(swing);
                foreach (string tail in ErgonAtlasPlan.GiantTransition.Split(' '))
                    if (fx.TryGetValue("ergon2_" + tail, out var art)) Add(art);
            }
            else if (previous != next && previous != ErgonWindow.None)
                foreach (string id in ErgonAtlasPlan.Clips(previous, sun, legacyStream))
                    if (fx.TryGetValue(id, out var page) && atlasPool.ContainsKey(page.resource))
                        ergonWarmSet.Add(page.resource);

            // A small new request used to evict already decoded warnings and job
            // sheets when other priority jobs had pushed us over the nominal cap.
            if (next == ErgonWindow.Opening)
            {
                foreach (string key in ErgonEntryAtlases()) ergonWarmSet.Add(key);
                foreach (string key in ErgonAtlasPlan.EntryResources(true)) ergonWarmSet.Add(key);
            }
            // Only unclaimed pool textures can be reclaimed. Never drop an active effect sheet.
            if (need != 0 && next != ErgonWindow.Opening && atlasPoolBytes + atlasInflightBytes + need > AtlasPoolBudget)
            {
                // Never trade the shared warning sheets for a larger phase window.
                // In-flight retired jobs may still be counted until the worker finishes.
                foreach (string key in atlasPool.Keys)
                    if (ErgonAtlasPlan.SharedAcrossPhases(key)) ergonWarmSet.Add(key);
                AtlasMakeRoom(ergonWarmSet, ergonWarmOrder, Math.Min(need, AtlasPoolBudget));
            }
            int queuedBefore = atlasWantedFirst.Count;
            foreach (var key in ergonWarmOrder) RequestAtlas(key, null, true);
            // Promote the just-confirmed window ahead of speculative queued jobs, preserving
            // order within each group. Already-started work is never interrupted.
            if ((StagedFinal || (!legacyStream && next == ErgonWindow.Ex && ex == 5)) && atlasWantedFirst.Count > queuedBefore)
                for (int i = 0; i < queuedBefore; i++) atlasWantedFirst.Enqueue(atlasWantedFirst.Dequeue());
            AtlasHeldFirst(ergonWarmSet);
            Debug.Log($"[ERGON_STREAM] window={next} sun={sun} ex={ex} queued={ergonWarmOrder.Count} newMB={need >> 20} tick={sim.TickIndex} normal={normal}");
        }
    }
}
