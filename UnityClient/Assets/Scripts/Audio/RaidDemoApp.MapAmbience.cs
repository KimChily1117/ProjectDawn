using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 (Research/sound-audit-20261212/AUDIT.md): the ambience ([sound] AMBIENT tag) of the original map each Nabel floor and each
        //  수련의 방 map is drawn from -- Resources/Sound/map_sounds.json (Tools/ImportRaidMapAudio.py; key = FloorKind name, or "Training" + the
        //  던전 설정 map index). The Bakal route keeps its own table (UpdateBakalAmbient, RaidDemoApp.BakalDragonFx.cs); 깨어난 숲 is not here.
        //  Same playback as the Bakal route: one looped source, the same tag keeps playing across a floor change, a new tag starts when the new
        //  floor is shown. Map music: only NabelField's M_FORGEDGOD_NORMAL is taken from here (UpdateNabelMusic); the other floors' tracks
        //  were already the maps' own (NabelAudio/Bgm, TrainingMusic).
        //  PROJECT RULE: volume .22 (the Bakal route ambience's); AMBIENT LOOP_DELAY is 0 for every tag used here (seamless loop).
        [Serializable]
        sealed class MaMap
        {
            public string key, map, music, musicResource, ambient;
        }

        [Serializable]
        sealed class MaDoc
        {
            public MaMap[] maps;
            public TsTag[] tags;
        }

        const float MapAmbienceVolume = .22f;
        MaDoc maDoc;
        bool maTried;
        AudioSource maSource;
        string maPlaying;

        MaMap MapSoundEntry(string key)
        {
            if (!maTried)
            {
                maTried = true;
                var text = Resources.Load<TextAsset>("Sound/map_sounds");
                maDoc = text != null ? JsonUtility.FromJson<MaDoc>(text.text) : null;

                if (maDoc == null)
                {
                    Debug.LogWarning("[MAP_AMB] Resources/Sound/map_sounds missing (Tools/ImportRaidMapAudio.py)");
                }
            }

            return key == null || maDoc?.maps == null ? null : Array.Find(maDoc.maps, m => m.key == key);
        }

        string MapSoundKey()
        {
            if (!inGame || sim == null || sim.Mode != EncounterMode.Fighting)
            {
                return null;
            }

            if (sim.IsTraining)
            {
                return "Training" + sim.TrainingMapIndex;
            }

            if (!sim.IsNabel || sim.NabelInNightmare)
            {
                return null;
            }

            var kind = FloorPickNow().Kind;
            return kind == FloorKind.None || kind == FloorKind.Generic || kind == FloorKind.NabelStage ? null : kind.ToString();
        }

        void UpdateMapAmbience()
        {
            if (audioManager == null)
            {
                return;
            }

            var entry = MapSoundEntry(MapSoundKey());
            string wanted = entry != null && !string.IsNullOrEmpty(entry.ambient) ? entry.ambient : null;

            if (wanted == maPlaying)
            {
                return;
            }

            maPlaying = wanted;

            if (maSource == null)
            {
                maSource = audioManager.CreateSource();
                maSource.loop = true;
                maSource.volume = MapAmbienceVolume;
            }

            maSource.Stop();
            TsTag tag = wanted != null && maDoc.tags != null ? Array.Find(maDoc.tags, t => t.tag == wanted) : null;
            string file = tag?.files != null && tag.files.Length > 0 ? tag.files[0] : null;
            var clip = string.IsNullOrEmpty(file) ? null : audioManager.LoadSound(file);

            if (clip == null)
            {
                if (wanted != null)
                {
                    Debug.Log("[MAP_AMB_MISSING] tag=" + wanted + " key=" + entry.key);
                }

                return;
            }

            maSource.clip = clip;
            maSource.volume = MapAmbienceVolume;
            maSource.Play();
            Debug.Log("[MAP_AMB_START] tag=" + wanted + " file=" + file + " key=" + entry.key + " map=" + entry.map + " tick=" + sim.TickIndex);
        }

        // town frames (RaidDemoApp.TownSound.cs): the raid frame (UpdateSounds) may not run any more after leaving, so stop here
        void StopMapAmbience()
        {
            if (maPlaying != null && maSource != null)
            {
                maSource.Stop();
                maPlaying = null;
            }
        }

        // the floor's own map music where the Nabel track list has none (NabelField: M_FORGEDGOD_NORMAL -> NabelAudio/Bgm/forgedgod_normal);
        //  returns the NabelAudio/Bgm track name UpdateNabelMusic plays, or null
        string NabelFloorMusic()
        {
            if (sim == null || !sim.IsNabel || sim.NabelInNightmare || FloorPickNow().Kind != FloorKind.NabelField)
            {
                return null;
            }

            const string dir = "NabelAudio/Bgm/";
            var entry = MapSoundEntry("NabelField");
            return entry?.musicResource != null && entry.musicResource.StartsWith(dir, StringComparison.Ordinal) ? entry.musicResource.Substring(dir.Length) : null;
        }
    }
}
