using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        AudioClip[] animaWarmMusic;

        void PreloadAnimaMusic()
        {
            if (animaWarmMusic != null)
            {
                return;
            }

            // Two 1:57.74 stereo clips; the additional decoded 2P clip is roughly
            // 40 MiB per process. This runs while preparing matching, never in combat.
            animaWarmMusic = new AudioClip[2];

            for (int i = 0; i < 2; i++)
            {
                var clip = Resources.Load<AudioClip>("NabelAudio/Bgm/forgedgod_anima_" + (i + 1) + "phase");
                animaWarmMusic[i] = clip;

                if (clip != null)
                {
                    clip.LoadAudioData();
                }
            }
        }

        void UpdateNabelMusic()
        {
            bool phaseTransition = sim.NabelPhaseTransitionActive || AnimaPhaseAwaiting;
            string phase = (sim.NabelBossPhase == 2 || phaseTransition) ? "2phase" : "1phase";
            string track = sim.Mode != EncounterMode.Fighting
                ? null
                : NabelFloorMusic() is string floorTrack
                    ? floorTrack // 2026-12-12 raid field rooms: their maps' M_FORGEDGOD_NORMAL (RaidDemoApp.MapAmbience.cs)
                : sim.NabelStage == 0
                    ? "forgedgod_anima_" + phase
                    : sim.NabelStage == 1
                        ? "forgedgod_eldirh_" + phase
                        : sim.NabelPhaseTransitionActive
                            ? "forgedgod_nabel_2phase_shift"
                            : sim.NabelBossPhase == 2 ? "forgedgod_nabel_2phase" : "forgedgod_nabel_1phase";
            string wanted = track == null ? null : "NabelAudio/Bgm/" + track;

            // Keep the same 2P track through the short snapshot wait and update looping
            // when combat becomes confirmed, without restarting the music.
            if (wanted == bgmName)
            {
                if (bgm.clip != null)
                {
                    bgm.loop = !phaseTransition;
                }

                return;
            }

            bgmName = wanted;
            bgm.Stop();

            if (wanted == null)
            {
                return;
            }

            bgm.clip = Resources.Load<AudioClip>(wanted);
            bgm.loop = !phaseTransition;
            bgm.volume = .32f;

            if (bgm.clip != null)
            {
                if (flowMusic != null)
                {
                    flowMusic.Stop();
                }

                if (sim.NabelPhaseTransitionActive)
                {
                    bgm.time = Mathf.Clamp(
                        (sim.TickIndex - sim.NabelPhaseTransitionStartTick) * RaidSimulation.FixedStep,
                        0,
                        Mathf.Max(0, bgm.clip.length - .01f));
                }

                bgm.Play();
                Debug.Log("[NABEL_BGM] " + track + " tick=" + sim.TickIndex);
            }
        }
        // v115 (user: 연출 사운드 포함): the scripts' [PLAY SOUND EX] [SOUND TAG] cues, from the already imported original packs
        //  (Resources/NabelAudio/Sfx|Vo, Tools/ImportNabelAudio.py). A tag is the file name in lower case; a tag starting with
        //  "R_" names a random set (<name>_01, _02, ... or _1, _2, ...). Each cue plays once per "scene" (its start tick).
        //  Assumed, not read from the game's sound table: that mapping itself (every tag used here has a file of that name).
        readonly System.Collections.Generic.HashSet<string> nabelCuePlayed = new System.Collections.Generic.HashSet<string>();
        readonly System.Collections.Generic.Dictionary<string, AudioClip[]> nabelCueClips = new System.Collections.Generic.Dictionary<string, AudioClip[]>();

        AudioClip[] NabelCueClips(string tag)
        {
            AudioClip[] found;

            if (nabelCueClips.TryGetValue(tag, out found))
            {
                return found;
            }

            string name = tag.ToLowerInvariant();
            bool random = name.StartsWith("r_");

            if (random)
            {
                name = name.Substring(2);
            }

            var list = new System.Collections.Generic.List<AudioClip>();

            foreach (var dir in new[] { "NabelAudio/Sfx/", "NabelAudio/Vo/" })
            {
                var one = Resources.Load<AudioClip>(dir + name);

                if (one != null)
                {
                    list.Add(one);
                }

                if (random)
                {
                    for (int i = 1; i <= 8; i++)
                    {
                        var c = Resources.Load<AudioClip>(dir + name + "_0" + i) ?? Resources.Load<AudioClip>(dir + name + "_" + i);

                        if (c != null)
                        {
                            list.Add(c);
                        }
                    }
                }
            }

            found = list.ToArray();
            nabelCueClips[tag] = found;
            return found;
        }

        // Plays "tag" once when the scene clock passes "at" (seconds); "scene" identifies this run of the scene.
        void NabelCue(string scene, string tag, float age, float at, float volume = .6f)
        {
            if (age < at || age > at + .3f || audioSource == null)
            {
                return;
            }

            if (!nabelCuePlayed.Add(scene + "|" + tag + "|" + at))
            {
                return;
            }

            if (nabelCuePlayed.Count > 4096)
            {
                nabelCuePlayed.Clear();
            }

            var clips = NabelCueClips(tag);

            if (clips.Length == 0)
            {
                return;
            }

            audioSource.PlayOneShot(clips[UnityEngine.Random.Range(0, clips.Length)], volume);
        }

        bool PlayNabelEvent(CombatEvent ev)
        {
            if (ev.Kind == "NabelMechanicSuccess")
            {
                var success = Resources.Load<AudioClip>("NabelAudio/Sfx/" + (sim.NabelStage == 0
                    ? "engraved_anima_cube_return_success"
                    : "engraved_eldirh_popup_clear_st"));

                if (success != null)
                {
                    audioSource.PlayOneShot(success, .6f);
                }

                return true;
            }

            if (ev.Kind == "Parry")
            {
                var clip = Resources.Load<AudioClip>("NabelAudio/Sfx/nabel_custom_parrying_success_st");

                if (clip != null)
                {
                    audioSource.PlayOneShot(clip, ev.TargetId == net.LocalPlayerId ? .65f : .25f);
                }

                return true;
            }

            // Imported voices remain unbound until their actual dialogue and cue are verified.
            // In particular, never reuse Bakal's greeting/roar for these bosses.
            return ev.Kind == "Start"
                || ev.Kind == "Pattern"
                || ev.Kind == "Stagger"
                || ev.Kind == "Phase"
                || ev.Kind == "Victory"
                || ev.Kind.StartsWith("Nabel");
        }
    }
}
