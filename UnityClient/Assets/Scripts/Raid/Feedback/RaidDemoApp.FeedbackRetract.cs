using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // v167 (user 2026-11-13: "FeedbackRetracted를 실제 Unity Presentation에 연결"): the presentation timeline reports the key of an
    // effect it showed for a prediction the server did not confirm (RaidPresentationTimeline.FeedbackRetracted). Here everything
    // the presentation still holds for that key is ended:
    //   - the pre-shown damage number and the contact flash (if still on screen), the hit stop it started, the mob hit flash
    //   - the world effects of a refused cast (its skill track)
    //   - the once-only records for that key, so the next real hit with the same key is shown
    // Sounds and effects that already finished are left alone. A re-timed press (plan B) raises no retraction, and a key the
    // confirmed state has passed is never retracted -- both are decided in the timeline.
    // The records kept per key are trimmed by age; [FX_AUDIT] reports their sizes and the hit / effect counts.
    public sealed partial class RaidDemoApp
    {
        readonly Dictionary<int, string> predictedMobHitKey = new Dictionary<int, string>();
        readonly Queue<KeyValuePair<string, float>> dawnFeedbackOrder = new Queue<KeyValuePair<string, float>>(),
            playedOrder = new Queue<KeyValuePair<string, float>>();
        readonly Dictionary<string, int> fxShownCount = new Dictionary<string, int>();
        readonly HashSet<string> fxOwnShown = new HashSet<string>(), fxOwnConfirmed = new HashSet<string>();
        readonly Dictionary<string, float> fxShownAt = new Dictionary<string, float>();
        int fxConfirmedStale;
        int fxFromPrediction, fxLostLogs, fxCancelledHolds, fxCaptureUntil, fxCaptures, fxRing;
        static readonly bool fxCapture = Array.IndexOf(Environment.GetCommandLineArgs(), "--test-capture-fx") >= 0;

        // v168 test hook (--test-capture-fx, off by default): keeps the last frames as PNGs in a ring of 24 (every 2nd frame) and
        //  freezes the ring for 8 frames after each retraction, so the frames before and after a retraction can be looked at.
        void CaptureFxFrames()
        {
            if (!fxCapture || !inGame || string.IsNullOrEmpty(smokeDirectory) || fxCaptures > 6000)
            {
                return; // v169: every frame, so a 100 ms fade (6 frames) can be followed
            }

            string folder = System.IO.Path.Combine(smokeDirectory, "fx");
            System.IO.Directory.CreateDirectory(folder);
            bool keep = Time.frameCount <= fxCaptureUntil;
            string name = keep ? "keep-" + Time.frameCount.ToString("D6") + ".png" : "ring-" + (fxRing++ % 24).ToString("D2") + ".png";

            if (keep && fxCaptureFrozen != fxCaptureUntil)
            {
                fxCaptureFrozen = fxCaptureUntil;

                foreach (var f in System.IO.Directory.GetFiles(folder, "ring-*.png"))
                {
                    try
                    {
                        System.IO.File.Copy(
                            f,
                            System.IO.Path.Combine(
                                folder,
                                "before-" + (fxCaptureUntil - 10).ToString("D6") + "-" + System.IO.Path.GetFileName(f)),
                            true);
                    }
                    catch (System.IO.IOException) { }
                }
            }

            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, name));
            fxCaptures++;
        }
        int fxCaptureFrozen;
        int fxRetracted,
            fxCancelledNumbers,
            fxCancelledFlashes,
            fxCancelledTracks,
            fxDuplicates,
            fxConfirmedOwn,
            fxConfirmedOwnUnshown,
            fxShown;
        float fxAuditAt;
        const float FxRecordSeconds = 30f;

        void OnFeedbackRetracted(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            fxRetracted++;
            dawnFeedback.Remove(key);
            predictedHitKeys.Remove(key);
            playedEvents.Remove(key);
            personalHit.Forget(key);
            fxShownCount.Remove(key);
            fxOwnShown.Remove(key);
            fxShownAt.Remove(key);
            // v169: what is still on screen fades out over RetractFadeSeconds; the records above are already free, so a new real hit
            //  with the same key is shown at once and independently of the fading one
            int numbers = 0, flashes = 0;
            float clock = Time.unscaledTime, hitClock = HitPresentationClock;

            foreach (var h in predictedHits)
            {
                if (h.FadeAt < 0 && h.Event.FeedbackKey == key)
                {
                    h.FadeAt = clock;
                    numbers++;
                }
            }

            foreach (var c in contacts)
            {
                if (c.FadeAt < 0 && c.Key == key)
                {
                    c.FadeAt = hitClock;
                    flashes++;
                }
            }

            bool hold = personalHit.CancelHold(key);                        // only the hit stop this hit itself started
            foreach (var party in partyHits.Values)
            {
                party.Forget(key);

                if (party.CancelHold(key))
                {
                    hold = true;
                }
            } // a party member's predicted contact
            if (hold)
            {
                fxCancelledHolds++;
            }

            int tracks = 0;
            var parts = key.Split('/');

            if (parts.Length >= 3 && parts[0] == "mob")
            {
                int mob;
                string last;

                if (int.TryParse(parts[1], out mob) && predictedMobHitKey.TryGetValue(mob, out last) && last == key)
                {
                    predictedMobHitAt.Remove(mob);
                    predictedMobHitSkill.Remove(mob);
                    predictedMobHitKey.Remove(mob);
                }
            }
            else if (parts.Length == 3 && parts[0] == "skill")
            {
                int actor, sequence;

                if (int.TryParse(parts[1], out actor) && int.TryParse(parts[2], out sequence))
                {
                    foreach (var t in skillTracks)
                    {
                        if (t.FadeAt < 0 && t.Actor == actor && t.Sequence == sequence)
                        {
                            t.FadeAt = clock;
                            tracks++;
                        }
                    }
                }
            }

            fxCancelledNumbers += numbers;
            fxCancelledFlashes += flashes;
            fxCancelledTracks += tracks;

            if (fxRetracted <= 300)
            {
                Debug.Log("[FX_RETRACT] key=" + key + " reason=" + net.Dawn.RetractReason + " predictedTick=" + net.Dawn.RetractPredictedTick + " confirmedTick=" + net.Dawn.RetractConfirmedTick + " owner=" + net.Dawn.RetractOwner + " numbers=" + numbers + " flashes=" + flashes + " tracks=" + tracks + " hold=" + (hold
                    ? 1
                    : 0) + " left: numbers=" + predictedHits.Count + " flashes=" + contacts.Count + " frame=" + Time.frameCount + " tick=" + (sim != null
                    ? sim.TickIndex
                    : 0));
            }

            fxCaptureUntil = Mathf.Max(fxCaptureUntil, Time.frameCount + 10);
        }

        // An effect passed the once-only gate and is being shown now.
        void NoteFeedbackShown(CombatEvent e)
        {
            fxShown++;
            float now = Time.unscaledTime;
            dawnFeedbackOrder.Enqueue(new KeyValuePair<string, float>(e.FeedbackKey, now));
            int n;
            fxShownCount.TryGetValue(e.FeedbackKey, out n);
            fxShownCount[e.FeedbackKey] = n + 1;

            if (n >= 1)
            {
                fxDuplicates++;

                if (fxDuplicates <= 50)
                {
                    Debug.Log("[FX_DUPLICATE] key=" + e.FeedbackKey);
                }
            }

            if (net != null && OwnContact(e, net.LocalPlayerId))
            {
                fxOwnShown.Add(e.FeedbackKey);
                fxShownAt[e.FeedbackKey] = now;
            }
        }

        // A confirmed event from the server's final state: was the local player's own hit shown?
        void NoteConfirmedEvent(CombatEvent ev)
        {
            if (net == null
                || !net.IsDawn
                || string.IsNullOrEmpty(ev.FeedbackKey)
                || !OwnContact(ev, net.LocalPlayerId)
                || !fxOwnConfirmed.Add(ev.FeedbackKey))
            {
                return;
            }

            if (sim != null && !ProjectDawn.Network.RaidPartyPresentationPolicy.Visible(ev, ViewedRoom))
            {
                return; // a hit in a room that is not on screen has nothing to show
            }

            fxConfirmedOwn++;
            // shown long before the hit really happened = it was shown for an earlier attempt that the server never executed
            float at;

            if (fxShownAt.TryGetValue(ev.FeedbackKey, out at) && (Time.unscaledTime - ev.Age) - at > 1f)
            {
                fxConfirmedStale++;

                if (fxConfirmedStale <= 50)
                {
                    Debug.Log("[FX_STALE] key=" + ev.FeedbackKey + " shownBeforeHitMs=" + (((Time.unscaledTime - ev.Age) - at) * 1000f).ToString(
                        "F0",
                        System.Globalization.CultureInfo.InvariantCulture));
                }
            }

            if (!fxOwnShown.Contains(ev.FeedbackKey) && !dawnFeedback.Contains(ev.FeedbackKey))
            {
                fxConfirmedOwnUnshown++;

                if (fxConfirmedOwnUnshown <= 50)
                {
                    Debug.Log("[FX_MISSING] key=" + ev.FeedbackKey + " visible=" + (sim == null
                        || ProjectDawn.Network.RaidPartyPresentationPolicy.Visible(
                            ev,
                            ViewedRoom)) + " room=" + ev.RoomId + " viewed=" + ViewedRoom + " played=" + playedEvents.Contains(ev.FeedbackKey) + " age=" + ev.Age.ToString(
                            "F2",
                            System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }

        // Per frame: forget records older than FxRecordSeconds (nothing that old can come back: a confirmed copy follows its
        // prediction within the replay window, one second) and report every 5 s.
        void TrimFeedbackRecords()
        {
            CaptureFxFrames();
            drawAlphaScale = 1f;
            ClearPresentationOnPlaceChange();
            float now = Time.unscaledTime;

            while (dawnFeedbackOrder.Count > 0 && now - dawnFeedbackOrder.Peek().Value > FxRecordSeconds)
            {
                string k = dawnFeedbackOrder.Dequeue().Key;
                dawnFeedback.Remove(k);
                fxShownCount.Remove(k);
                fxOwnShown.Remove(k);
                fxOwnConfirmed.Remove(k);
                predictedHitKeys.Remove(k);
                fxShownAt.Remove(k);
            }

            while (playedOrder.Count > 0 && now - playedOrder.Peek().Value > FxRecordSeconds)
            {
                playedEvents.Remove(playedOrder.Dequeue().Key);
            }

            if (!inGame || net == null || !net.IsDawn || now - fxAuditAt < 5f)
            {
                return;
            }

            fxAuditAt = now;
            Debug.Log("[FX_AUDIT] shown=" + fxShown + " fromPrediction=" + fxFromPrediction + " timelineRetracted=" + net.Dawn.TimelineRetracted + " duplicates=" + fxDuplicates + " retracted=" + fxRetracted + " cancelledNumbers=" + fxCancelledNumbers + " cancelledFlashes=" + fxCancelledFlashes + " cancelledTracks=" + fxCancelledTracks + " cancelledHolds=" + fxCancelledHolds
                + " confirmedOwnHits=" + fxConfirmedOwn + " lateFull=" + fxLateFull + " lateNumberOnly=" + fxLateReduced + " lateOmitted=" + fxLateOmitted + " placeClears=" + fxPlaceClears + " fading=" + FadingNow() + " confirmedOwnHitsNeverShown=" + fxConfirmedOwnUnshown + " confirmedOwnHitsShownTooEarly=" + fxConfirmedStale
                + " records: timeline=" + net.Dawn.FeedbackJournalSize + " unconfirmed=" + net.Dawn.FeedbackUnconfirmedSize + " dawnFeedback=" + dawnFeedback.Count + " played=" + playedEvents.Count + " predictedKeys=" + predictedHitKeys.Count + " numbers=" + predictedHits.Count + " flashes=" + contacts.Count + " tracks=" + skillTracks.Count
                + " heapMB=" + (GC.GetTotalMemory(false) >> 20));
        }

        // v169 (and v165): effects belong to the room and phase they were shown in. On a move to another room, the entry into the boss
        //  room or a phase change nothing of them stays: world effects of casts, damage numbers, flashes, mob hit flashes, hit stop.
        void ClearPresentationOnPlaceChange()
        {
            if (sim == null)
            {
                return;
            }

            long place = ((long)sim.NabelLocation << 40) ^ ((long)sim.NabelDungeonStep << 28) ^ ((long)sim.BakalPreludeRoom << 20) ^ ((long)sim.NabelStage << 12) ^ ((long)sim.Boss.Phase << 8) ^ (sim.BakalPrelude
                ? 4
                : 0) ^ (sim.NabelCorridor
                ? 2
                : 0) ^ (sim.PhaseTransitionActive
                ? 1
                : 0);

            if (place == trackPlace && trackPlaceKnown)
            {
                return;
            }

            if (trackPlaceKnown)
            {
                int left = skillTracks.Count + predictedHits.Count + contacts.Count;
                skillTracks.Clear();
                predictedHits.Clear();
                contacts.Clear();
                predictedMobHitAt.Clear();
                predictedMobHitSkill.Clear();
                predictedMobHitKey.Clear();
                personalHit.CancelHold();
                lateOmitted.Clear();
                fxPlaceClears++;

                if (fxPlaceClears <= 40)
                {
                    Debug.Log("[FX_PLACE] cleared=" + left + " tick=" + sim.TickIndex + " frame=" + Time.frameCount);
                }

                fxCaptureUntil = Mathf.Max(fxCaptureUntil, Time.frameCount + 10);
            }

            trackPlace = place;
            trackPlaceKnown = true;
        }
        int fxPlaceClears, fxLateFull, fxLateReduced, fxLateOmitted;
        readonly HashSet<string> lateOmitted = new HashSet<string>();

        // v169: a confirmed hit of the local player that no prediction showed. Returns true when the full feedback may play.
        bool LateOwnHit(CombatEvent ev)
        {
            var kind = ProjectDawn.Network.RaidPartyPresentationPolicy.Late(ev.Age);

            if (kind == ProjectDawn.Network.RaidPartyPresentationPolicy.LateFeedback.Full)
            {
                fxLateFull++;
                return true;
            }

            fxOwnShown.Add(ev.FeedbackKey);                                   // accounted for: shown reduced, or left out on purpose
            if (kind == ProjectDawn.Network.RaidPartyPresentationPolicy.LateFeedback.Reduced)
            {
                fxLateReduced++;
            }
            else
            {
                fxLateOmitted++;
                lateOmitted.Add(ev.FeedbackKey);
            }

            if (fxLateReduced + fxLateOmitted <= 60)
            {
                Debug.Log("[FX_LATE] key=" + ev.FeedbackKey + " age=" + ev.Age.ToString(
                    "F2",
                    System.Globalization.CultureInfo.InvariantCulture) + " shown=" + (kind == ProjectDawn.Network.RaidPartyPresentationPolicy.LateFeedback.Reduced
                    ? "numberOnly"
                    : "nothing"));
            }

            return false;
        }

        bool LateOmitted(CombatEvent ev) => lateOmitted.Count > 0
            && !string.IsNullOrEmpty(ev.FeedbackKey)
            && lateOmitted.Contains(ev.FeedbackKey);

        int FadingNow()
        {
            int n = 0;

            foreach (var h in predictedHits)
            {
                if (h.FadeAt >= 0)
                {
                    n++;
                }
            }

            foreach (var c in contacts)
            {
                if (c.FadeAt >= 0)
                {
                    n++;
                }
            }

            foreach (var t in skillTracks)
            {
                if (t.FadeAt >= 0)
                {
                    n++;
                }
            }

            return n;
        }

        void ResetFeedbackRecords()
        {
            lateOmitted.Clear();
            dawnFeedbackOrder.Clear();
            playedOrder.Clear();
            fxShownCount.Clear();
            fxOwnShown.Clear();
            fxOwnConfirmed.Clear();
            predictedMobHitKey.Clear();
            fxShownAt.Clear();
        }
    }
}
