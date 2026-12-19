using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v73 (user): the local player's own hits are pre-shown -- damage font and hit feel (contact flash, hit stop,
    // shake, mob flash/flinch) -- from the presentation timeline's predicted contacts. HP, kills and every combat
    // decision still come only from the server-confirmed snapshot; the confirmed copy of a pre-shown hit (same
    // FeedbackKey) does not draw its number again.
    public sealed partial class RaidDemoApp
    {
        sealed class PredictedHit
        {
            public CombatEvent Event;
            public float At, FadeAt = -1;
        }
        readonly List<PredictedHit> predictedHits = new List<PredictedHit>();
        readonly HashSet<string> predictedHitKeys = new HashSet<string>();
        readonly Dictionary<int, float> predictedMobHitAt = new Dictionary<int, float>();

        static bool OwnContact(CombatEvent e, int local) => e.SourceId == local
            && e.Value > 0
            && (e.Kind == "NabelMobHit" || e.Kind == "ProtoTcTowerHit" || e.Kind == "Damage" && e.TargetId < 0); // v205 + tower hits
        void OnPredictedHit(CombatEvent e)
        {
            if (net == null || !OwnContact(e, net.LocalPlayerId) || string.IsNullOrEmpty(e.FeedbackKey))
            {
                return;
            }

            if (!predictedHitKeys.Add(e.FeedbackKey))
            {
                return;
            }

            // v167: trimmed by age in TrimFeedbackRecords (clearing all of it let confirmed copies draw their number twice)
            predictedHits.Add(new PredictedHit { Event = e.Clone(), At = Time.unscaledTime });

            if (predictedHits.Count > 96)
            {
                predictedHits.RemoveAt(0);
            }

            if (e.Kind == "NabelMobHit")
            {
                var parts = e.FeedbackKey.Split('/');
                int mob;

                if (parts.Length > 1 && int.TryParse(parts[1], out mob))
                {
                    predictedMobHitAt[mob] = Time.unscaledTime;
                    predictedMobHitSkill[mob] = e.Skill;
                    predictedMobHitKey[mob] = e.FeedbackKey;
                }
            }
        }

        // Confirmed copies of pre-shown own hits skip their number (the feel already played).
        bool PreShown(CombatEvent ev) => !string.IsNullOrEmpty(ev.FeedbackKey) && predictedHitKeys.Contains(ev.FeedbackKey);

        void DrawPredictedHits()
        {
            if (predictedHits.Count == 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            predictedHits.RemoveAll(h => now - h.At > 1.6f
                || h.FadeAt >= 0 && now - h.FadeAt >= ProjectDawn.Network.RaidPartyPresentationPolicy.RetractFadeSeconds);

            foreach (var h in predictedHits)
            {
                var copy = h.Event.Clone();
                copy.Age = now - h.At;

                if (copy.RoomId != ViewedRoom)
                {
                    continue;
                }

                drawAlphaScale = h.FadeAt >= 0
                    ? ProjectDawn.Network.RaidPartyPresentationPolicy.RetractAlpha(now - h.FadeAt)
                    : 1f; // v169: a retracted number fades out
                if (copy.Kind == "NabelMobHit" || copy.Kind == "ProtoTcTowerHit")
                {
                    DrawMobDamage(copy);
                }
                else
                {
                    DrawOriginalDamage(copy, ScreenPoint(copy.Position));
                }

                drawAlphaScale = 1f;
            }
        }
        // v73 (user): confirmed HP arrives in steps from four players; bars drain smoothly toward it (heals/resets snap).
        readonly Dictionary<int, float> smoothHp = new Dictionary<int, float>();
        int smoothHpFrame = -1;
        readonly HashSet<int> smoothHpTouched = new HashSet<int>();

        float SmoothHp(int key, float ratio)
        {
            if (smoothHpFrame != Time.frameCount)
            {
                smoothHpFrame = Time.frameCount;
                smoothHpTouched.Clear();
            }

            float v;

            if (!smoothHp.TryGetValue(key, out v) || ratio > v + .0001f)
            {
                smoothHp[key] = ratio;
                return ratio;
            }

            if (smoothHpTouched.Add(key))
            {
                v = Mathf.Lerp(v, ratio, 1 - Mathf.Exp(-9f * Time.unscaledDeltaTime));
            }

            if (v - ratio < .0005f)
            {
                v = ratio;
            }

            smoothHp[key] = v;
            return v;
        }

        // Mob flinch/flash for a pre-shown own hit, before the server's stun state arrives.
        bool PredictedMobHit(int mobId, out float age)
        {
            float at;
            age = 0;

            if (!predictedMobHitAt.TryGetValue(mobId, out at))
            {
                return false;
            }

            age = Time.unscaledTime - at;
            return age < .3f;
        }
    }
}
