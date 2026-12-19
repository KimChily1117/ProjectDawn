using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 sound audit round 2 item 4: a monster hit on a player plays the original .atk [hit wav] of that attack. The sim sends
        //  "MonHitWav" (Value = index into RaidSimulation.HitWavTags, TargetId = the player) next to the "Damage" event of the same hit
        //  (RaidSimulation.HitWav.cs; table and evidence from Tools/ImportHitWavAudio.py). The "Damage" case asks MonHitWavFor first:
        //  when a MonHitWav for the same player and the same moment (same Age) is in sim.Events, that tag replaces the generic
        //  sqrswda_hit_ (index 0 = the .atk has no [hit wav] -> no hit sound, as in the data); the MonHitWav event itself plays nothing, so
        //  freshness and de-duplication stay those of the Damage event. Zones without evidence keep the generic sound (미확인).
        //  Data: Resources/Sound/hit_wavs.json tags (audio.xml RANDOM rows; files under Sound/hit/).
        //  PROJECT RULE (not in the data): volume local .6 / others .35 (as ErgonPresenter.Sound.cs).
        [Serializable]
        sealed class HwDoc
        {
            public TsTag[] tags;
        }

        HwDoc hwDoc;
        bool hwTried;
        readonly Dictionary<string, TsTag> hwTags = new Dictionary<string, TsTag>();
        readonly System.Random hwRandom = new System.Random();
        int hwPlays;

        // true when a MonHitWav covers this Damage event (the caller then skips the generic hit sound)
        bool MonHitWavFor(CombatEvent damage, bool localVictim)
        {
            if (sim == null || sim.IsErgon || sim.Events == null)
            {
                return false;
            }

            CombatEvent hit = null;

            foreach (var e in sim.Events)
            {
                if (e.Kind == "MonHitWav" && e.TargetId == damage.TargetId && Mathf.Abs(e.Age - damage.Age) < .001f)
                {
                    hit = e;
                    break;
                }
            }

            if (hit == null)
            {
                return false;
            }

            int index = Mathf.RoundToInt(hit.Value);

            if (index <= 0 || index >= RaidSimulation.HitWavTags.Length)
            {
                return true; // the original .atk has no [hit wav]
            }

            string tagName = RaidSimulation.HitWavTags[index];
            string file = HwPick(tagName);

            if (file != null && audioManager != null && audioManager.PlaySound(audioSource, file, localVictim ? .6f : .35f))
            {
                hwPlays++;

                if (hwPlays <= 200 || hwPlays % 50 == 0)
                {
                    Debug.Log("[MON_HIT_WAV] play target=" + damage.TargetId + " tag=" + tagName + " file=" + file + " n=" + hwPlays);
                }
            }

            return true;
        }

        string HwPick(string tagName)
        {
            if (!hwTried)
            {
                hwTried = true;
                var text = Resources.Load<TextAsset>("Sound/hit_wavs");
                hwDoc = text != null ? JsonUtility.FromJson<HwDoc>(text.text) : null;

                foreach (var t in hwDoc?.tags ?? new TsTag[0])
                {
                    hwTags[t.tag] = t;
                }
            }

            if (!hwTags.TryGetValue(tagName, out var tag) || tag.files == null || tag.files.Length == 0)
            {
                return null;
            }

            float total = 0f;

            for (int i = 0; i < tag.files.Length; i++)
            {
                total += tag.probs != null && i < tag.probs.Length ? tag.probs[i] : 1f;
            }

            float r = (float)hwRandom.NextDouble() * total;

            for (int i = 0; i < tag.files.Length; i++)
            {
                r -= tag.probs != null && i < tag.probs.Length ? tag.probs[i] : 1f;

                if (r <= 0f)
                {
                    return string.IsNullOrEmpty(tag.files[i]) ? null : tag.files[i]; // an item without a file is silence (audio.xml)
                }
            }

            return string.IsNullOrEmpty(tag.files[tag.files.Length - 1]) ? null : tag.files[tag.files.Length - 1];
        }
    }
}
