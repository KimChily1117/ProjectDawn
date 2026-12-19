using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class MuseCutDocument
        {
            public MuseCut[] cutscenes;
        }

        [Serializable]
        sealed class MuseCut
        {
            public string id;
            public MuseCutFrame[] frames;
        }

        [Serializable]
        sealed class MuseCutFrame
        {
            public int index;
            public string effect;
            public int[] size, offset, canvas, atlasRect;
        }

        [Serializable]
        sealed class MuseAudioDocument
        {
            public MuseAudioEntry[] entries;
        }

        [Serializable]
        sealed class MuseAudioEntry
        {
            public string id, resource;
            public MuseAudioCue[] sourceCues;
        }

        [Serializable]
        sealed class MuseAudioCue
        {
            public string ani, cue;
            public float startMs;
        }
        readonly Dictionary<string, MuseCut> museOriginalCuts = new Dictionary<string, MuseCut>();
        readonly Dictionary<string, AudioClip> museOriginalSounds = new Dictionary<string, AudioClip>();
        MuseAudioEntry[] museOriginalAudio = Array.Empty<MuseAudioEntry>();
        bool museOriginalCutsLoaded;
        const float MuseCutPreviewFps = 24f; // Dawn presentation value; original native FPS is not recovered.

        void LoadMuseOriginalAudio()
        {
            var asset = Resources.Load<TextAsset>("MuseOriginal/audio");

            if (asset != null)
            {
                museOriginalAudio = JsonUtility.FromJson<MuseAudioDocument>(asset.text).entries ?? Array.Empty<MuseAudioEntry>();
            }
        }

        bool PlayMuseOriginalSound(string resource, float volume)
        {
            if (!museOriginalSounds.TryGetValue(resource, out var clip))
            {
                clip = Resources.Load<AudioClip>(resource);
                museOriginalSounds[resource] = clip;
            }

            // The existing AudioManager owns AudioListener volume/mute, including --mute.
            if (clip == null || audioSource == null)
            {
                return false;
            }

            audioSource.PlayOneShot(clip, volume);
            return true;
        }

        void ScheduleMuseSourceAudio(string ani, float offset, CombatEvent ev, SkillId skill, PlayerState actor)
        {
            foreach (var entry in museOriginalAudio)
            {
                foreach (var cue in entry.sourceCues ?? Array.Empty<MuseAudioCue>())
                {
                    if (string.Equals(cue.ani, ani, StringComparison.OrdinalIgnoreCase))
                    {
                        ScheduleSkill(
                            entry.resource,
                            offset + cue.startMs * .001f,
                            actor.Id == net.LocalPlayerId ? .65f : .25f,
                            ev,
                            skill,
                            actor);
                    }
                }
            }
        }

        bool ScheduleMuseOriginalSkillAudio(CombatEvent ev, SkillId skill, PlayerState actor)
        {
            LoadMuseOriginalArt();
            const string prefix = "character/archer/animation/";

            if (skill == SkillId.MuseFinale)
            {
                ScheduleMuseSourceAudio(prefix + "finalespecialstoryready_first_body.ani", 0, ev, skill, actor);
                ScheduleMuseSourceAudio(prefix + "finalespecialstoryabody_first_body.ani", .36f, ev, skill, actor);
                ScheduleMuseSourceAudio(prefix + "finalespecialstorybbody_first_body.ani", 1.44f, ev, skill, actor);
            }
            else if (skill == SkillId.MuseOnTheStage)
            {
                ScheduleMuseSourceAudio(prefix + "onthestagea_coverbody.ani", 0, ev, skill, actor);
                ScheduleMuseSourceAudio(prefix + "onthestageb01_body.ani", .42f, ev, skill, actor);
                ScheduleMuseSourceAudio(prefix + "onthestageb02_body.ani", 4f, ev, skill, actor);
            }
            else if (skill == SkillId.MuseEncore)
            {
                bool stage = actor.Muse != null && actor.Muse.EncoreSourceSkill == (int)SkillId.MuseOnTheStage;
                ScheduleMuseSourceAudio(
                    prefix + (stage ? "onthestageencorebody_body.ani" : "finalespecialstoryencorebody_body.ani"),
                    0,
                    ev,
                    skill,
                    actor);
            }
            else if (MusePcReady)
            {
                // v155 (user 2026-11-12: "스킬 음성이 따로 들어가는거같은데" -> "연결진행"): every other Muse skill plays the [PLAY SOUND] tags of
                //  its PC body ANIs and spawned objects at their source times (effect and voice are separate tags: R_AR_* / RG_AR_* are the
                //  voice groups), bound like the Berserker's (Tools/ImportMusePcAudio.py). A group's take is random (its native branch
                //  rule sits in the encrypted audio.dat: assumption). Basic attacks: the clip's entry, spread over the Dawn action length.
                bool air = actor.ActionAirborne || actor.JumpHeight > .01f;
                string key = skill == SkillId.Basic
                    ? (air
                        ? "musefx_air_attack"
                        : actor.BasicComboStep == 1 ? "musefx_basic2" : actor.BasicComboStep == 2 ? "musefx_basic3" : "musefx_basic")
                    : SkillBook.Valid(skill) ? MusePcSkillKey(actor, skill) : null; // 2026-12-10 round 2: the chosen VP2 pattern's own chain
                BpSkill s;
                // 2026-12-10 round 2 (Research/muse-vp-patterns-20261210/SPEC.md chapter 9): the VP2 pattern's own sounds.
                //  PlayStartEffectSound DROP_THE_BEAT_MUSIC_ST, PlayEndVoiceSound silent. 스페셜 오프닝 (1445811fb, static 7):
                //  PlayVoiceSound AR_VO_SPECIAL_OPENING_VP2_01.
                bool vp2 = key != null && key.EndsWith("_vp2", StringComparison.Ordinal);

                if (key != null && musePcSkills.TryGetValue(key, out s))
                {
                    PcSoundCast(actor);
                    float volume = actor.Id == net.LocalPlayerId ? .7f : .42f,
                        k = skill == SkillId.Basic && s.length > 0 && actor.ActionDuration > 0
                        ? actor.ActionDuration / s.length
                        : 1f;

                    // 2026-12-03: archer.chr [jump attack sound] R_AR_JUMP_ATK (audio.xml: AR_JUMP_ATK_01/02) plays with the airborne basic attack
                    if (skill == SkillId.Basic && air)
                    {
                        var jv = PcSoundName("R_AR_JUMP_ATK");

                        if (jv != null)
                        {
                            ScheduleSkill(jv, 0f, volume, ev, skill, actor);
                        }
                    }

                    foreach (var ph in s.phases ?? new BpPhase[0])
                    {
                        foreach (var snd in ph.sounds ?? new BpSound[0])
                        {
                            var name = PcSoundName(snd.tag);

                            if (name != null)
                            {
                                ScheduleSkill(name, snd.time * k, volume, ev, skill, actor);
                            }
                        }
                    }

                    foreach (var sp in s.spawns ?? new BpSpawn[0])
                    {
                        foreach (var snd in sp.sounds ?? new BpSound[0])
                        {
                            var name = PcSoundName(snd.tag);

                            if (name != null)
                            {
                                ScheduleSkill(name, (sp.time + snd.time) * k, volume, ev, skill, actor);
                            }
                        }
                    }

                    // voices the engine plays from body-ANI events instead of tags (which group each event plays is read from the file names: assumption)
                    MuseEventSound(
                        s,
                        "dropthebeatstart_body.ani",
                        0f,
                        vp2 ? "AR_VO_DROP_THE_BEAT_VP2_01" : "RG_AR_DROP_THE_BEAT_01",
                        volume,
                        ev,
                        skill,
                        actor);   // PlayStartVoiceSound
                    MuseEventSound(
                        s,
                        "dropthebeatstart_body.ani",
                        0f,
                        vp2 ? "DROP_THE_BEAT_MUSIC_ST" : "DROP_THE_BEAT_CAST",
                        volume,
                        ev,
                        skill,
                        actor);      // PlayStartEffectSound
                    if (!vp2)
                    {
                        MuseEventSound(
                            s,
                            "dropthebeatend_body.ani",
                            .21f,
                            "RG_AR_DROP_THE_BEAT_02",
                            volume,
                            ev,
                            skill,
                            actor);   // PlayEndVoiceSound
                    }

                    MuseEventSound(
                        s,
                        "specialopeningsolobody_04.ani",
                        0f,
                        vp2 ? "AR_VO_SPECIAL_OPENING_VP2_01" : "R_AR_SPECIAL_OPENING",
                        volume,
                        ev,
                        skill,
                        actor); // PlayVoiceSound
                }
            }

            return true;
        }

        void MuseEventSound(BpSkill s, string ani, float at, string tag, float volume, CombatEvent ev, SkillId skill, PlayerState actor)
        {
            foreach (var ph in s.phases ?? new BpPhase[0])
            {
                if (ph.ani == ani)
                {
                    var name = PcSoundName(tag);

                    if (name != null)
                    {
                        ScheduleSkill(name, ph.start + at, volume, ev, skill, actor);
                    }

                    return;
                }
            }
        }

        void LoadMuseOriginalCuts()
        {
            if (!museOriginalCutsLoaded)
            {
                museOriginalCutsLoaded = true;
                var asset = Resources.Load<TextAsset>("MuseOriginal/cutscenes");

                if (asset != null)
                {
                    foreach (var cut in JsonUtility.FromJson<MuseCutDocument>(asset.text).cutscenes ?? Array.Empty<MuseCut>())
                    {
                        museOriginalCuts[cut.id] = cut;
                    }
                }
            }
        }

        bool DrawMuseOriginalCutFrame(string id, float age, float duration, Rect viewport)
        {
            if (age < 0 || age >= duration)
            {
                return false;
            }

            LoadMuseOriginalCuts();

            if (!museOriginalCuts.TryGetValue(id, out var c) || c.frames == null || c.frames.Length == 0)
            {
                return false;
            }

            int index = Mathf.Min(c.frames.Length - 1, Mathf.FloorToInt(age * MuseCutPreviewFps));
            var f = c.frames[index];

            if (!fx.TryGetValue(f.effect, out var effect))
            {
                return false;
            }

            var sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);

            if (sheet.Texture == null || !sheet.ByFrame.TryGetValue(f.index, out var row))
            {
                return false;
            }

            var r = sheet.Rows;
            float scale = Mathf.Min(viewport.width / Mathf.Max(1, f.canvas[0]), viewport.height / Mathf.Max(1, f.canvas[1]));
            var at = new Vector2(viewport.center.x - f.canvas[0] * scale * .5f, viewport.center.y - f.canvas[1] * scale * .5f);
            var rect = new Rect(at.x + f.offset[0] * scale, at.y + f.offset[1] * scale, f.size[0] * scale, f.size[1] * scale);
            var uv = new Rect(
                r[row + 1] / (float)sheet.Width,
                1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                r[row + 3] / (float)sheet.Width,
                r[row + 4] / (float)sheet.Height);
            var old = GUI.color;
            GUI.color = Color.white;
            WorldDraw.DrawTextureWithTexCoords(rect, sheet.Texture, uv);
            GUI.color = old;
            return true;
        }

        bool DrawMuseOriginalAwakening(PlayerState p)
        {
            if (p.Job != CharacterJob.Muse)
            {
                return false;
            }

            bool cinematic = p.ActiveSkill == SkillId.MuseFinale
                || p.ActiveSkill == SkillId.MuseOnTheStage
                || p.ActiveSkill == SkillId.MuseIntro
                || p.ActiveSkill == SkillId.MuseEncore;

            if (!cinematic)
            {
                return true;
            }

            if (p.Id != (net?.LocalPlayerId ?? 0))
            {
                if (flowMode && flowCutSeen.Add("muse-remote/" + p.Id + "/" + p.ActionSequence))
                {
                    FlowRecord("MuseCutsceneSuppressed actor=" + p.Id + " local=" + net.LocalPlayerId + " world_fx=retained");
                }

                return true;
            }

            LoadMuseOriginalArt();
            float age = EffectAge(p);
            bool drawn = false;
            var center = new Vector2(640, 390);
            const float fit = 1.05f;

            if (p.ActiveSkill == SkillId.MuseFinale)
            {
                if (age >= .36f && age < 7.02f)
                {
                    Fill(new Rect(0, 0, 1280, 720), new Color(.035f, .025f, .07f, 1));

                    if (age < 1.44f)
                    {
                        DrawMuseOriginalStage("muse_finale_background_a", age - .36f, center, fit);
                        DrawMuseOriginalStage("muse_finale_cover_a", age - .36f, center, fit);
                    }
                    else
                    {
                        float t = age - 1.44f;
                        DrawMuseOriginalStage("muse_finale_background_b", t, center, fit);
                        DrawMuseOriginalStage("muse_finale_floor", t, center, fit);
                        DrawMuseOriginalStage("muse_finale_band_bass", t, center, fit);
                        DrawMuseOriginalStage("muse_finale_band_drums", t, center, fit);
                        DrawMuseOriginalStage("muse_finale_band_keyboard", t, center, fit);
                        DrawMuseOriginalStage("muse_finale_body_self", t, center, fit);
                        DrawMuseOriginalStage("muse_finale_cover_b", t, center, fit);
                        DrawMuseOriginalStage("muse_finale_subtitle", t, center, fit);
                    }

                    drawn = true;
                }
                // 2026-11-30: the cut-in illustration (ready frame 5 [SKILL CUTSCENE] 1 -> Archer_Muse_neo_v1.ani) is played by RaidDemoApp.UltimateCutscene.cs
            }
            else if (p.ActiveSkill == SkillId.MuseOnTheStage)
            {
                if (age < 4.82f)
                {
                    Fill(new Rect(0, 0, 1280, 720), new Color(.02f, .015f, .06f, .85f));
                    DrawMuseOriginalStage("muse_stage_background", age, center, 1.1f);
                    // v153 (user 2026-11-12: "온더스테이지는 일단 컷신(살려줘)"): the stage timeline's avatar layer (ac_body, image -1) was never drawn,
                    //  so the cut-in had no dancer -- the PC body chain (with its layers and floor shadow) plays on the stage, avatar origin -234 vs -248
                    DrawMuseOriginalStage("muse_stage_body", age - .42f, center, 1.1f);
                    DrawMuseOriginalStage("muse_stage_cover", age - .42f, center, 1.1f);
                    drawn = true;
                    // the cover stage holds the full-screen backdrop colour (its layer 0) and the screen shapes: the dancer stands over it
                    //  (onthestagea_coverbody.ani is the avatar on that screen) -- drawn last: assumption about the order inside the cover
                    DrawMusePcSkill(p, center + new Vector2(15.4f, 0), 1.1f, 1, Color.white);
                }
                // 2026-11-30: onthestageb01_body.ani frame 0 [SKILL CUTSCENE] 1 = ultimateskillcutscene.etc skill 57 index 1 (Archer_Muse.Ani, the
                //  first-awakening portrait; the earlier archer_muse_neo was the Finale's picture) -- played by RaidDemoApp.UltimateCutscene.cs
            }
            else if (p.ActiveSkill == SkillId.MuseIntro)
            {
                if (age < 3.78f)
                {
                    Fill(new Rect(0, 0, 1280, 720), new Color(.02f, .02f, .055f, .65f));
                    DrawMuseOriginalStage("muse_introshineonme_self", age, center, 1.05f);
                    DrawMuseOriginalStage("muse_introshineonme_cover", age, center, 1.05f);
                    drawn = true;
                }
                // 2026-11-30: introshineonmeeffect_body.ani frame 9 [SKILL CUTSCENE] 1 -> skill 65 Archer_Trendsetter.ani, played by RaidDemoApp.UltimateCutscene.cs
            }
            else
            {
                // 2026-11-30: the encore portrait ([SKILL CUTSCENE] 2 -> Archer_Muse_Encore.Ani / Neo_Archer_Muse_Encore.Ani) is played by
                //  RaidDemoApp.UltimateCutscene.cs with its original slide, no longer in a 500x410 box at a tuned speed
            }

            if (drawn)
            {
                RecordCutDraw(p.Id, (int)p.ActiveSkill, age);

                if (flowMode && flowCutSeen.Add("muse-local/" + p.Id + "/" + p.ActionSequence))
                {
                    FlowRecord("MuseCutsceneShown actor=" + p.Id + " local_only=true skill=" + p.ActiveSkill);
                }
            }

            return true;
        }
    }
}
