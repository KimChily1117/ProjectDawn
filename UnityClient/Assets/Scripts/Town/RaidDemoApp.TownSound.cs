using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 (user: "기 개발된 몬스터들도 소리가 조금 빠져있는데 이참에 다 조사해서 넣어버리자 환경음까지. 핸돈마이어는 특히 많이 누락"):
        //  the towns' original ambience and NPC voices (Research/sound-audit-20261212/AUDIT.md). Data: Resources/Sound/town_sounds.json
        //  (Tools/ImportTownAudio.py from the area .map [sound] tags and each placed NPC's .npc [field wav] / [popup wav], audio.xml RANDOM
        //  items + PROB and DELAY / DELAY_RANGE / LOOP_DELAY / LOOP_DELAY_RANGE). Sounds through RaidAudioManager only.
        //  - ambient: the area's AMBIENT tag, looped while the local player stands in that area (LOOP_DELAY 0 = seamless loop; > 0 = one
        //    play, then LOOP_DELAY +- LOOP_DELAY_RANGE seconds of silence). Music stays where it was (FlowMusic / SyncVillageMusic).
        //  - NPC field voice: each NPC of the area runs its [field wav] RANDOM on its own clock: first DELAY +- DELAY_RANGE s after the
        //    player enters the area, then every LOOP_DELAY +- LOOP_DELAY_RANGE s; a silent item (no TAG) plays nothing, as in audio.xml.
        //  - NPC popup voices ([popup wav] talk / farewell, the .npc's first / second entry): played when that NPC's window opens / closes.
        //    Only Seria (gate_seria_2 [NPC] 2) has a window with a [popup wav] today: her shop (RaidDemoApp.UiShop.cs, shopOpen) -- the
        //    Seria room's 22 Storage / 32 PostBox have none; Hendon / 아름골 NPCs have no window yet.
        //  PROJECT RULE (not in the data): delays read as seconds; a [field wav] RANDOM without delays (R_NPC_ROSELY_AMB_01) uses
        //  20 +- 5 s first / 25 +- 5 s between (about the other town NPCs' values); ambient volume .22 (the Bakal route ambience's); an NPC voice .6 at the
        //  player, fading linearly from 150 to 600 map px away (silent beyond); the Bakal public district has no ambience (its picture is
        //  not an original .map, 미확인). Each play is logged as [TOWN_SOUND] for the cue-count check.
        [Serializable]
        sealed class TsNpc
        {
            public int id, x, y;
            public string file, field, talk, farewell;
        }

        [Serializable]
        sealed class TsArea
        {
            public int area, originalArea;
            public string map, music, ambient;
            public TsNpc[] npcs;
        }

        [Serializable]
        sealed class TsTown
        {
            public string id;
            public TsArea[] areas;
        }

        [Serializable]
        sealed class TsTag
        {
            public string tag, kind;
            public string[] files;
            public float[] probs;
            public float delay, delayRange, loopDelay, loopDelayRange;
        }

        [Serializable]
        sealed class TsDoc
        {
            public TsTown[] towns;
            public TsTag[] tags;
        }

        const float TsAmbientVolume = .22f, TsNpcVolume = .6f, TsNpcNear = 150f, TsNpcFar = 600f, TsNpcDefaultDelay = 20f, TsNpcDefaultLoop = 25f, TsNpcDefaultRange = 5f;
        const int TsSeriaNpc = 2; // gate_seria_2.map [NPC] 2 = npc/seria.npc
        TsDoc tsDoc;
        bool tsTried;
        readonly Dictionary<string, TsTag> tsTags = new Dictionary<string, TsTag>();
        readonly System.Random tsRandom = new System.Random(); // not seeded: each session hears its own draw
        AudioSource tsAmbient, tsVoice;
        string tsTown;
        int tsArea = -1;
        TsArea tsAreaData;
        float tsAmbientNext = -1f;
        float[] tsNpcNext = new float[0];
        int tsPlays, tsRolls;
        bool tsShopWas;

        void UpdateTownSound()
        {
            if (audioManager == null)
            {
                return;
            }

            if (AtTown)
            {
                StopMapAmbience();
            }

            if (!TownSoundWhere(out string town, out int area, out float mapX, out float mapY))
            {
                if (tsTown != null)
                {
                    StopTownSound();
                }

                return;
            }

            if (!tsTried)
            {
                tsTried = true;
                var text = Resources.Load<TextAsset>("Sound/town_sounds");
                tsDoc = text != null ? JsonUtility.FromJson<TsDoc>(text.text) : null;

                if (tsDoc?.tags != null)
                {
                    foreach (var t in tsDoc.tags)
                    {
                        tsTags[t.tag] = t;
                    }
                }
                else
                {
                    Debug.LogWarning("[TOWN_SOUND] Resources/Sound/town_sounds missing (Tools/ImportTownAudio.py)");
                }
            }

            if (tsDoc?.towns == null)
            {
                return;
            }

            if (town != tsTown || area != tsArea)
            {
                EnterTownSoundArea(town, area);
            }

            if (tsAreaData == null)
            {
                return;
            }

            float now = Time.unscaledTime;

            // ambient with a LOOP_DELAY: one play, then the gap
            if (tsAmbientNext >= 0f && now >= tsAmbientNext && TsFind(tsAreaData.ambient, out var amb))
            {
                string file = TsPick(amb);
                var clip = file != null ? audioManager.LoadSound(file) : null;

                if (clip != null)
                {
                    tsAmbient.PlayOneShot(clip, TsAmbientVolume);
                    TownSoundLog("ambient", amb.tag, file, TsAmbientVolume);
                }

                tsAmbientNext = now + (clip != null ? clip.length : 0f) + TsSpan(amb.loopDelay, amb.loopDelayRange);
            }

            var npcs = tsAreaData.npcs ?? new TsNpc[0];

            for (int i = 0; i < npcs.Length && i < tsNpcNext.Length; i++)
            {
                if (tsNpcNext[i] < 0f || now < tsNpcNext[i] || !TsFind(npcs[i].field, out var tag))
                {
                    continue;
                }

                tsNpcNext[i] = now + (tag.loopDelay > 0f ? TsSpan(tag.loopDelay, tag.loopDelayRange) : TsSpan(TsNpcDefaultLoop, TsNpcDefaultRange));
                float d = Mathf.Sqrt((npcs[i].x - mapX) * (npcs[i].x - mapX) + (npcs[i].y - mapY) * (npcs[i].y - mapY));
                float volume = TsNpcVolume * Mathf.Clamp01(1f - (d - TsNpcNear) / (TsNpcFar - TsNpcNear));
                string file = TsPick(tag);
                tsRolls++;

                if (file == null || volume <= .01f)
                {
                    // a silent RANDOM item, or the NPC is out of earshot
                    Debug.Log("[TOWN_SOUND] roll npc " + npcs[i].id + " tag=" + tag.tag + " result=" + (file == null ? "silent" : "far") + " distance="
                              + Mathf.RoundToInt(d) + " n=" + tsRolls);
                    continue;
                }

                if (audioManager.PlaySound(tsVoice, file, volume))
                {
                    TownSoundLog("npc " + npcs[i].id, tag.tag, file, volume);
                }
            }

            UpdateTownPopupVoice(npcs);
        }

        // Seria's shop window opening / closing plays her [popup wav] talk / farewell at full NPC volume (the player stands at her).
        void UpdateTownPopupVoice(TsNpc[] npcs)
        {
            bool open = tsTown == "seria" && shopOpen;

            if (open == tsShopWas)
            {
                return;
            }

            tsShopWas = open;

            foreach (var n in npcs)
            {
                if (n.id != TsSeriaNpc || !TsFind(open ? n.talk : n.farewell, out var tag))
                {
                    continue;
                }

                string file = TsPick(tag);

                if (file != null && audioManager.PlaySound(tsVoice, file, TsNpcVolume))
                {
                    TownSoundLog(open ? "talk " + n.id : "farewell " + n.id, tag.tag, file, TsNpcVolume);
                }
            }
        }

        bool TownSoundWhere(out string town, out int area, out float mapX, out float mapY)
        {
            town = null;
            area = 0;
            mapX = mapY = 0f;

            if (!AtTown || flowMe?.PosInfo == null)
            {
                return false;
            }

            float x = flowMe.PosInfo.PosX, y = flowMe.PosInfo.PosY;

            if (!flowPublic)
            {
                town = "seria";
                mapX = x / TownTravelRules.SeriaPixel + TownTravelRules.SeriaOriginX;
                mapY = TownTravelRules.SeriaOriginY - (y - TownTravelRules.SeriaCameraY) / TownTravelRules.SeriaPixel;
                return true;
            }

            if (flowHendon)
            {
                town = "hendon";
                area = HendonTown.AreaOf(x);
                mapX = HendonTown.MapX(area, x);
                mapY = HendonTown.MapY(y);
                return true;
            }

            if (flowVillage)
            {
                town = "village";
                area = VillageOfLightTown.AreaOf(x);
                mapX = VillageOfLightTown.MapX(area, x);
                mapY = VillageOfLightTown.MapY(y);
                return true;
            }

            if (flowNabelDistrict)
            {
                town = "nabel";
                return true;
            }

            return false; // the Bakal public district: no original map identified (미확인)
        }

        void EnterTownSoundArea(string town, int area)
        {
            StopTownSound();
            tsTown = town;
            tsArea = area;
            tsAreaData = null;

            foreach (var t in tsDoc.towns)
            {
                if (t.id == town && t.areas != null)
                {
                    tsAreaData = Array.Find(t.areas, a => a.area == area);
                }
            }

            if (tsAreaData == null)
            {
                return;
            }

            if (tsAmbient == null)
            {
                tsAmbient = audioManager.CreateSource();
                tsVoice = audioManager.CreateSource();
            }

            float now = Time.unscaledTime;

            if (TsFind(tsAreaData.ambient, out var amb))
            {
                if (amb.loopDelay <= 0f)
                {
                    string file = TsPick(amb);
                    var clip = file != null ? audioManager.LoadSound(file) : null;

                    if (clip != null)
                    {
                        tsAmbient.clip = clip;
                        tsAmbient.loop = true;
                        tsAmbient.volume = TsAmbientVolume;
                        tsAmbient.Play();
                        TownSoundLog("ambient", amb.tag, file, TsAmbientVolume);
                    }
                }
                else
                {
                    tsAmbientNext = now + TsSpan(amb.delay, amb.delayRange);
                }
            }

            var npcs = tsAreaData.npcs ?? new TsNpc[0];
            tsNpcNext = new float[npcs.Length];

            for (int i = 0; i < npcs.Length; i++)
            {
                tsNpcNext[i] = !TsFind(npcs[i].field, out var tag) ? -1f
                    : now + (tag.delay > 0f || tag.loopDelay > 0f ? TsSpan(tag.delay, tag.delayRange) : TsSpan(TsNpcDefaultDelay, TsNpcDefaultRange));
            }

            Debug.Log("[TOWN_SOUND] enter town=" + town + " area=" + area + " map=" + tsAreaData.map + " ambient=" + tsAreaData.ambient
                      + " npcVoices=" + Array.FindAll(npcs, n => !string.IsNullOrEmpty(n.field)).Length);
        }

        void StopTownSound()
        {
            if (tsAmbient != null)
            {
                tsAmbient.Stop();
                tsAmbient.clip = null;
            }

            tsTown = null;
            tsArea = -1;
            tsAreaData = null;
            tsAmbientNext = -1f;
            tsNpcNext = new float[0];
        }

        bool TsFind(string name, out TsTag tag)
        {
            tag = null;
            return !string.IsNullOrEmpty(name) && tsTags.TryGetValue(name, out tag) && tag.files != null && tag.files.Length > 0;
        }

        // audio.xml RANDOM: PROB-weighted item; an item without a file is silence (null)
        string TsPick(TsTag tag)
        {
            float total = 0f;

            for (int i = 0; i < tag.files.Length; i++)
            {
                total += tag.probs != null && i < tag.probs.Length ? tag.probs[i] : 1f;
            }

            float r = (float)tsRandom.NextDouble() * total;

            for (int i = 0; i < tag.files.Length; i++)
            {
                r -= tag.probs != null && i < tag.probs.Length ? tag.probs[i] : 1f;

                if (r <= 0f)
                {
                    return string.IsNullOrEmpty(tag.files[i]) ? null : tag.files[i];
                }
            }

            return string.IsNullOrEmpty(tag.files[tag.files.Length - 1]) ? null : tag.files[tag.files.Length - 1];
        }

        float TsSpan(float value, float range) => Mathf.Max(0f, value + (float)(tsRandom.NextDouble() * 2 - 1) * range);

        void TownSoundLog(string what, string tag, string file, float volume)
        {
            tsPlays++;
            Debug.Log("[TOWN_SOUND] play " + what + " town=" + tsTown + " area=" + tsArea + " tag=" + tag + " file=" + file + " volume="
                      + volume.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " n=" + tsPlays);
        }
    }
}
