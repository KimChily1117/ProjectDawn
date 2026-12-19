using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // Original client sounds (SoundPacks / Music, read-only copies in Resources/Sound) driven by
    // simulation events. Which sound plays when is demo design; the game's own sound scripts are in the
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class SoundList
        {
            public string[] names;
        }

        struct Cue
        {
            public float At, Volume, Start, Rate, ActionTime, Lock;
            // 2026-12-11 ObjectDelay >= 0: the sound of an object the cast creates at ActionTime (cast clock) and that then runs on
            //  real time (a detached / self-timed spawn, RaidDemoApp.BerserkerPc.cs): played ObjectDelay real seconds after the creation.
            //  PrevAge: the cast clock at the last update (a cue the clock jumped over is dropped, not played late).
            public float ObjectDelay, PrevAge;
            public bool FuryObjectClock;
            public string Name;
            public bool Skill;
            public int Actor, Sequence, Room;
        }

        static string At(float time, string name) => time.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + name;

        static readonly Dictionary<SkillId, string[]> SkillSounds = new Dictionary<SkillId, string[]>
        {
            { SkillId.BloodSword, new[] { "0:bloodsword_ready", "0:sm_blood_blastex", ".40:blood_sword_exp_" } },
            { SkillId.GoreCross, new[] { "0:gore_cross_01", At(RaidSkillMotionTiming.Gore,"gorecross_cross"), ".4:gore_cross_02" } },
            {
                SkillId.RagingFury,
                new[] { "0:sm_blood", At(RaidRagingFury.Launch,"p_bloodexp"), At(RaidRagingFury.Eruption,"bloodblastex_loop") }
            },
            {
                SkillId.Rage,
                new[]
                {
                    "0:rage_start",
                    At(RaidSkillMotionTiming.RageSlash,"rage_hack"),
                    At(RaidSkillMotionTiming.RageSlash+RaidSkillMotionTiming.RageInterval,"rage_hack"),
                    At(RaidSkillMotionTiming.RageSlash+2*RaidSkillMotionTiming.RageInterval,"rage_hack"),
                    At(RaidSkillMotionTiming.RageSlash+3*RaidSkillMotionTiming.RageInterval,"rage_hack"),
                    At(RaidSkillMotionTiming.RageFinish,"rage_finish")
                }
            },
            {
                SkillId.BloodyRave,
                new[]
                {
                    "0:sm_bloody_rave_01_1",
                    "0:bloody_rave_cast",
                    ".99:sm_bloody_rave_02",
                    At(RaidSkillMotionTiming.RaveFinish,"bloody_rave_slash")
                }
            },
            {
                SkillId.OutrageBreak,
                new[]
                {
                    "0:out_rage_break_cast",
                    ".3:outrage_swing",
                    At(RaidSkillMotionTiming.OutrageSlam,"outrage_crash"),
                    At(RaidSkillMotionTiming.OutrageEruption,"out_rage_break_exp"),
                    "1.08:out_rage_break_exp",
                    "1.26:out_rage_break_exp",
                    "1.44:out_rage_break_exp"
                }
            },
            {
                SkillId.BloodBoom,
                new[]
                {
                    "0:sm_bloodboom_01",
                    "0:bloodboom_cast_01",
                    ".55:sm_bloodboom_02",
                    At(RaidSkillMotionTiming.BloodBoom,"bloodboom_exp")
                }
            },
            { SkillId.Bloodlust, new[] { "0:blood_lust_cast", At(RaidSkillMotionTiming.Bloodlust,"blood_lust_shot") } },
            {
                SkillId.BrutalCrusher,
                new[] { "0:brutal_crusher_cast", ".6:brutal_crusher_swish", At(RaidSkillMotionTiming.BrutalSlam,"brutal_crusher_exp") }
            },
            {
                SkillId.BloodScratch,
                new[]
                {
                    "0:sm_blood_scratch_01",
                    At(RaidSkillMotionTiming.ScratchFirst,"blood_scratch_01"),
                    At(RaidSkillMotionTiming.ScratchSecond,"blood_scratch_02")
                }
            },
            {
                SkillId.CruelEngage,
                new[]
                {
                    At(RaidSkillMotionTiming.CruelFirst,"cruel_engage_01"),
                    At(RaidSkillMotionTiming.CruelSecond,"cruel_engage_02"),
                    At(RaidSkillMotionTiming.CruelFinish,"cruel_engage_finish")
                }
            },
            { SkillId.ExtremeOverkill, new[] { "0:extreme_overkill_blood_rise" } },
            {
                SkillId.BloodSnatch,
                new[]
                {
                    "0:bloodsnatch_dash",
                    At(RaidSkillMotionTiming.SnatchGrab,"bloodsnatch_grab"),
                    ".5:bloodsnatch_jump",
                    ".94:sm_bloodsnatch_02",
                    At(RaidSkillMotionTiming.SnatchSlam,"bloodsnatch_strike")
                }
            },
            {
                SkillId.FatalBlood,
                new[]
                {
                    "0:sm_fatalblood_01",
                    "0:fatalblood_appear",
                    At(RaidSkillMotionTiming.FatalFirst,"fatalblood_atk_01"),
                    At(RaidSkillMotionTiming.FatalSecond,"fatalblood_atk_02"),
                    ".81:sm_fatalblood_03",
                    At(RaidSkillMotionTiming.FatalFinish,"fatalblood_atk_03")
                }
            },
            {
                SkillId.BloodRiven,
                new[]
                {
                    "0:sm_bloodriven_01",
                    "0:bloodriven_cast",
                    ".4:bloodriven_change",
                    ".9:sm_bloodriven_02",
                    ".95:bloodriven_atk",
                    "1.15:bloodriven_exp"
                }
            },
            {
                SkillId.RampantMadness,
                new[]
                {
                    ".1:rampantmadness_01",
                    At(RaidSkillMotionTiming.RampantSlam,"rampantmadness_02"),
                    At(RaidSkillMotionTiming.RampantSlash,"rampantmadness_03")
                }
            },
            { SkillId.Destruction, new[] { "0:sm_extreamblood_01_1", ".3:extreamblood_swish_01", ".65:extreamblood_swish_02", "1:extreamblood_swish_03", "1.35:extreamblood_swish_04",
                "2:extreamblood_put", "2.05:sm_extreamblood_02_1", "4.8:extreamblood_jump", "5.3:bloodriven_exp" } },
        };
        static readonly string[] OverkillFinisherSounds =
        {
            ".14:extreme_overkill_blood",
            RaidOverkillTiming.Impact.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":extreme_overkill_blood_fin"
        };

        // Weapon swing/hit file prefixes per weapon kind (SoundPacks/sounds_char_swordman_weapon).
        static readonly Dictionary<string, string> WeaponSound = new Dictionary<string, string>
        { { "lswd", "sqrswd" }, { "katana", "kat" }, { "sswd", "minswd" }, { "club", "stick" }, { "beamswd", "beamswd" } };

        readonly Dictionary<string, List<string>> prefixCache = new Dictionary<string, List<string>>();
        readonly List<Cue> cues = new List<Cue>();
        string[] soundNames = new string[0];
        AudioSource bgm;
        string bgmName;
        int bgmStarts;
        float lastBossVoice;
        readonly System.Random soundRandom = new System.Random(7);

        void LoadSounds()
        {
            LoadTestJobAudio();
            TextAsset list = Resources.Load<TextAsset>("Sound/sounds");

            if (list != null)
            {
                soundNames = JsonUtility.FromJson<SoundList>(list.text).names ?? new string[0];
            }

            // Decode skill voices and effects during loading, never at the first cast.
            foreach (var cuesForSkill in SkillSounds.Values)
            {
                foreach (var cue in cuesForSkill)
                {
                    string key = cue.Substring(cue.IndexOf(':') + 1);

                    foreach (string name in soundNames)
                    {
                        if (name != key && !(key.EndsWith("_", StringComparison.Ordinal) && name.StartsWith(key, StringComparison.Ordinal)))
                        {
                            continue;
                        }

                        var clip = audioManager.LoadSound(name);

                        if (clip != null)
                        {
                            clip.LoadAudioData();
                        }
                    }
                }
            }

            // Avoid loading/decoding the contact bank on the first successful hit.
            foreach (string name in soundNames)
            {
                if (name.Contains("_hit_") || name.StartsWith("blood_sword_exp_") || name == "extreme_overkill_blood_fin")
                {
                    audioManager.LoadSound(name);
                }
            }

            for (int i = 0; i < contactVoices.Length; i++)
            {
                var voice = audioManager.CreateSource();
                voice.playOnAwake = false;
                voice.priority = 16;
                contactVoices[i] = voice;
            }

            bgm = audioManager.CreateSource();
            bgm.playOnAwake = false;
            bgm.loop = true;
            bgm.volume = .32f;

            // Decode before encounter admission so the opening image does not wait on disk I/O.
            foreach (string name in new[] { "bgm_bakal_dragon_king_1phase", "bgm_bakal_dragon_king_2phase" })
            {
                var music = audioManager.LoadSound(name);

                if (music != null)
                {
                    music.LoadAudioData();
                }
            }
        }

        string Pick(string name)
        {
            if (!name.EndsWith("_"))
            {
                return name;
            }

            List<string> matches;

            if (!prefixCache.TryGetValue(name, out matches))
            {
                matches = new List<string>();

                foreach (string candidate in soundNames)
                {
                    if (candidate.StartsWith(name))
                    {
                        matches.Add(candidate);
                    }
                }

                prefixCache[name] = matches;
            }

            return matches.Count == 0 ? null : matches[soundRandom.Next(matches.Count)];
        }

        // Swing files are "<kind><a|b|c>[_NN].ogg"; hit files contain "_hit".
        string Swing(string stem)
        {
            var matches = new List<string>();

            foreach (string candidate in soundNames)
            {
                if (candidate.StartsWith(stem) && !candidate.Contains("hit") && !candidate.Contains("touch")
                                && (candidate.Length == stem.Length || candidate[stem.Length] == '_'))
                {
                    matches.Add(candidate);
                }
            }

            return matches.Count == 0 ? null : matches[soundRandom.Next(matches.Count)];
        }

        bool PlaySound(string name, float volume = .7f)
        {
            if (name != null && name.StartsWith("MuseOriginal/Audio/", StringComparison.Ordinal))
            {
                return PlayMuseOriginalSound(name, volume);
            }

            name = name == null ? null : Pick(name);

            if (name == null)
            {
                return false;
            }

            if (name.StartsWith("sm_ac_berserker_", StringComparison.Ordinal))
            {
                return false;
            }

            if (!audioManager.PlaySound(audioSource, name, volume))
            {
                return false;
            }

            return true;
        }

        void Schedule(string name, float delay, float volume = .7f)
        {
            cues.Add(new Cue { At = Time.unscaledTime + Mathf.Max(0, delay), Name = name, Volume = volume });
        }

        void ScheduleSkill(string name, float actionTime, float volume, CombatEvent ev, SkillId skill, PlayerState actor, float objectDelay = -1f)
        {
            // A predicted Skill event can arrive before sim is replaced by the new
            // display snapshot. Its key identifies the cast even in that one-frame gap.
            int sequence = actor != null ? actor.ActionSequence : 0;

            if (!string.IsNullOrEmpty(ev.FeedbackKey))
            {
                int slash = ev.FeedbackKey.LastIndexOf('/');

                if (slash >= 0)
                {
                    int.TryParse(ev.FeedbackKey.Substring(slash + 1), out sequence);
                }
            }

            bool current = actor != null && actor.ActionSequence == sequence && actor.ActiveSkill == skill;
            float rate = current
                ? actor.ActionRate
                : RaidActionTempo.Rate(
                    skill,
                    actor == null ? 1f : actor.AttackSpeedScale * MuseRules.SpeedMultiplier(actor, sim.TickIndex));
            rate = Mathf.Max(.1f, rate);
            float age = current ? actor.ActionElapsed : Mathf.Max(0, ev.Age) * rate;
            // Do not replay every missed windup/strike sound in one burst after a late event.
            bool fury = skill == SkillId.RagingFury;
            float cueAge = fury ? RaidRagingFury.EffectAge(age / rate, rate) : age;

            if (objectDelay >= 0f && cueAge >= actionTime)
            {
                // the object already exists: its sound is due objectDelay real seconds after its creation
                float since = (cueAge - actionTime) / rate;

                if (since - objectDelay <= .13f)
                {
                    cues.Add(new Cue { At = Time.unscaledTime + Mathf.Max(0f, objectDelay - since), Name = name, Volume = volume });
                }

                return;
            }

            if (cueAge - actionTime > .13f * (fury ? 1f : rate))
            {
                return;
            }

            cues.Add(new Cue
            {
                Skill = true,
                ObjectDelay = objectDelay,
                PrevAge = age,
                Actor = ev.TargetId,
                Sequence = sequence,
                Room = ev.RoomId,
                Start = sim.Elapsed - age / rate,
                Rate = rate,
                ActionTime = actionTime,
                Lock = fury ? RaidRagingFury.Shoot : SkillBook.Get(skill).Lock,
                FuryObjectClock = fury,
                Name = name,
                Volume = volume
            });
        }

        void UpdateSounds()
        {
            UpdateTestJobAudio();

            for (int i = cues.Count - 1; i >= 0; i--)
            {
                var cue = cues[i];

                if (!cue.Skill)
                {
                    if (Time.unscaledTime >= cue.At)
                    {
                        PlaySound(cue.Name, cue.Volume);
                        cues.RemoveAt(i);
                    }

                    continue;
                }

                var actor = sim == null ? null : PlayerById(cue.Actor);

                if (actor == null || actor.Hp <= 0 || actor.RoomId != cue.Room || cue.Room != ViewedRoom)
                {
                    cues.RemoveAt(i);
                    continue;
                }

                bool owns = actor.ActionSequence == cue.Sequence && actor.ActionDuration > 0;
                float age = (sim.Elapsed + PresentationExtrapolation() - cue.Start) * cue.Rate;

                if (owns && actor.ActionElapsed < actor.ActionDuration)
                {
                    cue.Rate = actor.ActionRate;
                    cue.Start = sim.Elapsed - actor.ActionElapsed / Mathf.Max(.1f, actor.ActionRate);
                    age = actor.ActionElapsed + PresentationExtrapolation() * actor.ActionRate;
                    cues[i] = cue;
                }

                // A dodge/replacement before the action commits also cancels its future
                // audio; already emitted world effects may finish after normal recovery.
                if (!owns && actor.ActionSequence >= cue.Sequence && age < cue.Lock - .025f)
                {
                    cues.RemoveAt(i);
                    continue;
                }

                if (cue.FuryObjectClock)
                {
                    age = RaidRagingFury.EffectAge(age / cue.Rate, cue.Rate);
                }

                // 2026-12-11 the cast clock jumped over this cue in one update (Blood Scratch's re-press skips the rest of the first
                //  body, RaidSimulation.HopSmash.cs TickBloodScratchSecond): the skipped part's sounds never play
                bool jumped = owns && cue.ObjectDelay < 0f && !cue.FuryObjectClock && cue.PrevAge < cue.ActionTime
                    && age - cue.PrevAge > .2f && age - cue.ActionTime > .13f * Mathf.Max(.1f, cue.Rate);

                if (jumped)
                {
                    cues.RemoveAt(i);
                    continue;
                }

                if (age >= cue.ActionTime)
                {
                    if (cue.ObjectDelay >= 0f)
                    {
                        // the object is created now; from here its sound waits on real time, whatever the cast clock does
                        float since = (age - cue.ActionTime) / Mathf.Max(.1f, cue.Rate);
                        cue.Skill = false;
                        cue.At = Time.unscaledTime + Mathf.Max(0f, cue.ObjectDelay - since);
                        cues[i] = cue;
                        continue;
                    }

                    PlaySound(cue.Name, cue.Volume);
                    cues.RemoveAt(i);
                    continue;
                }

                cue.PrevAge = age;
                cues[i] = cue;
            }

            UpdateBakalMusic();
            UpdateDragonCues();
            UpdateBakalAmbient(); // round 10 / 12 (RaidDemoApp.BakalDragonFx.cs)
            UpdateMapAmbience(); // 2026-12-12 Nabel floors + 수련의 방 maps' AMBIENT tags (RaidDemoApp.MapAmbience.cs)
            UpdateRoomMobSounds(); // 2026-12-12 Bakal mob dungeon mobs' act sounds (RaidDemoApp.RoomMobSound.cs)
            AnimaView?.SoundTick(); // 2026-12-12 Nabel raid bosses' body sounds from the sim pose (RaidDemoApp.BossPoseSound.cs); null before the presenter set exists
            EldirView?.SoundTick();
            ProtoView?.SoundTick();
            NabelView?.SoundTick();
        }

        // 2026-12-09 수련의 방 던전 설정: each map's [sound] music tag -- M_PVP_PRACTICE, M_FORGEDGOD_NABEL_2PHASE, M_BAKAL_DRAGON_KING_2PHASE
        static readonly string[] TrainingMusic = { "bgm_pvp_practice", "NabelAudio/Bgm/forgedgod_nabel_2phase", "bgm_bakal_dragon_king_2phase" };

        void UpdateBakalMusic()
        {
            if (bgm == null)
            {
                return;
            }

            if (inGame && sim != null && sim.IsNabel)
            {
                UpdateNabelMusic();
                return;
            }

            bgm.loop = true;
            string wanted = !inGame || sim == null || sim.IsNabel || sim.Mode != EncounterMode.Fighting ? null
                : sim.IsErgon ? ErgonPresenter.ErgonMusic(sim) // then incoming_extreme M_ERGON_HERMIT_1PHASE at 5900 ms (ErgonPresenter.Sound.cs); 2026-12-11 깨어난 숲 (극) map 100011750 [sound] M_AMBIENT_MUSIC_01 (music/ambient_music_01.ogg, Tools/ImportErgonArt.py)
                : sim.IsTraining ? TrainingMusic[sim.TrainingMapIndex] // 2026-12-08 수련의 방 map [sound] M_PVP_PRACTICE (music/pvp_practice.ogg); 2026-12-09 the chosen map's [sound]
                : sim.BakalRouteEnabled ? BakalRouteMusic() // round 12: every route room's map [sound] music tag (RaidDemoApp.BakalDragonFx.cs)
                : sim.PhaseTwoBattlefieldActive ? "bgm_bakal_dragon_king_2phase" : "bgm_bakal_dragon_king_1phase";
            float volume = sim != null && sim.IntroActive ? .44f : Time.unscaledTime < duckUntil ? .23f : .32f;
            bgm.volume = Mathf.MoveTowards(bgm.volume, volume, Time.unscaledDeltaTime * 1.2f);

            if (wanted != bgmName)
            {
                bgmName = wanted;
                bgm.Stop();

                if (wanted != null)
                {
                    AudioClip clip = wanted.StartsWith("NabelAudio/", System.StringComparison.Ordinal)
                        ? Resources.Load<AudioClip>(wanted) // the Nabel raid's own music folder (RaidDemoApp.NabelAudio.cs)
                        : audioManager.LoadSound(wanted);

                    if (clip == null)
                    {
                        Debug.Log("[BAKAL_BGM_MISSING] track=" + wanted + " tick=" + (sim != null
                            ? sim.TickIndex
                            : -1)); // round 12 diagnostics
                    }

                    if (clip != null)
                    {
                        if (flowMusic != null)
                        {
                            flowMusic.Stop();
                        }

                        bgm.clip = clip;
                        bgm.volume = volume;
                        bgm.Play();
                        bgmStarts++;
                        Debug.Log("[BAKAL_BGM_START] track=" + wanted + " tick=" + sim.TickIndex + " intro=" + sim.IntroActive + " starts=" + bgmStarts + " volume=" + volume);
                    }
                }
            }
        }

        string WeaponKind(PlayerState p)
        {
            string weapon;

            if (!ParseLook(string.IsNullOrEmpty(p.Look) ? bk.defaultLook : p.Look).TryGetValue("weapon", out weapon))
            {
                return "lswd";
            }

            int colon = weapon.IndexOf(':');
            return colon > 0 ? weapon.Substring(0, colon) : weapon;
        }

        PlayerState PlayerById(int id)
        {
            foreach (PlayerState p in sim.Players)
            {
                if (p.Id == id)
                {
                    return p;
                }
            }

            return null;
        }

        // Returns true when an original sound covered the event (otherwise the synthesized cue plays).
        bool PlayOriginal(CombatEvent ev)
        {
            if (TryPlayTestJobEvent(ev))
            {
                return true;
            }

            if (sim.IsNabel && PlayRaidBuffEvent(ev))
            {
                return true; // 2026-11-20 raid buffs (RaidDemoApp.RaidBuff.cs)
            }

            if (sim.IsErgon && ev.Kind.StartsWith("Ergon", StringComparison.Ordinal))
            {
                var ergon = BossViews != null ? ErgonView : null;
                return ergon != null && ergon.ErgonEvent(ev); // 2026-12-11 Ergon p1done: [hit wav] + notices (ErgonPresenter.Sound.cs)
            }

            if (!sim.IsNabel && (ev.Kind == "HismarCrash" || ev.Kind == "HismarKnockOutCatch"))
            {
                DragonEventSound(ev);
                return true;
            } // round 21: + the KnockOut catch (ko_catch, HISMAR_RUSH_GRAB) // round 10
            if (!sim.IsNabel && BakalView.DragonEventSound21(ev))
            {
                return true; // round 21 (RaidDemoApp.BakalRound21.cs)
            }

            if (sim.IsNabel && PlayNabelEvent(ev))
            {
                return true;
            }

            if (ev.Kind == "MonHitWav")
            {
                return true; // 2026-12-12: played with its Damage event (RaidDemoApp.HitWav.cs)
            }

            if (ev.Kind == "Heal")
            {
                PlaySound("hp_recovered", ev.TargetId == net.LocalPlayerId ? .6f : .3f);
                return true;
            }

            float back = -ev.Age;
            bool phase2 = sim.Boss.Phase == 2 && !sim.InDragon; // 2026-12-09 restore round 4: a dragon's phase 2 is not Bakal's

            switch (ev.Kind)
            {
                case "Skill":
                    {
                        PlayerState p = PlayerById(ev.TargetId);
                        var skill = (SkillId)Mathf.RoundToInt(ev.Value);

                        if (p != null && p.Job == CharacterJob.Muse)
                        {
                            return ScheduleMuseOriginalSkillAudio(ev, skill, p);
                        }

                        if (p != null && IsImportedJob(p.Job))
                        {
                            return true;
                        }

                        if (skill == SkillId.Basic && p != null)
                        {
                            string weapon;
                            WeaponSound.TryGetValue(WeaponKind(p), out weapon);
                            string letter = p.BasicComboStep == 0 ? "a" : p.BasicComboStep == 1 ? "b" : "c";
                            PlaySound(Swing((weapon ?? "sqrswd") + letter) ?? Swing((weapon ?? "sqrswd") + "a"), .5f);

                            if (soundRandom.NextDouble() < .35)
                            {
                                PlaySound("sm_" + (Mathf.Min(p.BasicComboStep, 2) + 1) + "atk_berserker_", .6f);
                            }

                            // 2026-12-03: swordman.chr [jump attack sound] R_SM_JUMP_ATK (audio.xml: SM_JUMP_ATK_01/02 50 % each) at the start of an airborne basic attack
                            if (p.ActionAirborne || p.JumpHeight > .01f)
                            {
                                PlaySound(PcSoundName("R_SM_JUMP_ATK"), p.Id == net.LocalPlayerId ? .6f : .35f);
                            }
                            // swordman.chr [dash attack sound] SM_THRUST: the Berserker's running basic attack (sim ActionDashAttack)
                            else if (p.ActionDashAttack)
                            {
                                PlaySound(PcSoundName("SM_THRUST"), p.Id == net.LocalPlayerId ? .6f : .35f);
                            }

                            return true;
                        }

                        if (p != null && SchedulePcSkillSounds(ev, skill, p))
                        {
                            return true; // v138 original [PLAY SOUND] timeline
                        }

                        string[] list;

                        if (!SkillSounds.TryGetValue(skill, out list))
                        {
                            return false;
                        }

                        if (skill == SkillId.ExtremeOverkill && p != null && p.ActionOverkillFinish)
                        {
                            list = OverkillFinisherSounds;
                        }

                        foreach (string item in list)
                        {
                            int colon = item.IndexOf(':');
                            string sound = item.Substring(colon + 1);

                            // Personal impact accents fire at contact, not at a fixed cast timer or on a miss.
                            if ((skill == SkillId.BloodSword && sound == "blood_sword_exp_"
                                || skill == SkillId.ExtremeOverkill && sound == "extreme_overkill_blood_fin"))
                            {
                                continue;
                            }

                            ScheduleSkill(sound, float.Parse(item.Substring(0, colon), System.Globalization.CultureInfo.InvariantCulture),
                                                        ev.TargetId == net.LocalPlayerId ? .7f : .42f, ev, skill, p);
                        }

                        return true;
                    }
                case "Damage":
                    if (ev.TargetId >= 0)
                    {
                        bool localVictim = ev.TargetId == net.LocalPlayerId;
                        if (!sim.IsErgon && !MonHitWavFor(ev, localVictim)) // 2026-12-12: the .atk [hit wav] when evidenced (RaidDemoApp.HitWav.cs)
                        {
                            PlaySound("sqrswda_hit_", localVictim ? .5f : .3f); // Ergon: the .atk [hit wav] comes as "ErgonHitWav" (ErgonPresenter.Sound.cs)
                        }

                        // 2026-12-03: Muse = archer.chr [damage sound] R_AR_DMG (was silent); Berserker keeps swordman.chr R_SM_DMG (sm_dmg_01..03)
                        if (PlayerById(ev.TargetId)?.Job == CharacterJob.Muse)
                        {
                            PlaySound(PcSoundName("R_AR_DMG"), localVictim ? .65f : .38f);
                            return true;
                        }

                        return PlaySound("sm_dmg_", localVictim ? .65f : .38f);
                    }
                    if (PlayerById(ev.SourceId)?.Job == CharacterJob.Muse)
                    {
                        return true;
                    }

                    float previous;
                    hitSoundAt.TryGetValue(ev.SourceId, out previous);
                    bool own = ev.SourceId == net.LocalPlayerId;
                    if (!hitSoundAt.ContainsKey(ev.SourceId) || Time.unscaledTime - previous > (own ? .035f : .09f))
                    {
                        hitSoundAt[ev.SourceId] = Time.unscaledTime;
                        PlayerState attacker = PlayerById(ev.SourceId);
                        string weapon;
                        WeaponSound.TryGetValue(attacker != null ? WeaponKind(attacker) : "lswd", out weapon);

                        if (!PlayPersonalContactSound(ev, weapon))
                        {
                            PlaySound((weapon ?? "sqrswd") + "a_hit_", own ? .65f : .25f);
                        }
                    }
                    if (sim.ContentId == ProjectDawn.Combat.RaidCatalog.Bakal && Time.unscaledTime - lastBossVoice > 2.6f && soundRandom.NextDouble() < .3)
                    {
                        lastBossVoice = Time.unscaledTime;
                        PlaySound(phase2 ? "bakal_dragon_dmg_" : "bakal_human_dmg_", .55f);
                    }
                    return true;
                case "MeteorImpact":
                    return PlaySound("bakal_dragon_meteor_exp_", .85f);
                case "Jump": // 2026-12-03: Muse = archer.chr [jump start sound] R_AR_JUMP (was silent)
                    if (PlayerById(ev.TargetId)?.Job == CharacterJob.Muse)
                    {
                        PlaySound(PcSoundName("R_AR_JUMP"), .45f);
                        return true;
                    }
                    return PlaySound("sm_jump", .45f);
                case "Start":
                    return sim.ContentId != ProjectDawn.Combat.RaidCatalog.Bakal || PlaySound("bakal_human_meet_", .8f);
                case "Stagger":
                    PlaySound(phase2 ? "bakal_dragon_shield_break" : "bakal_human_groggy", .8f);
                    return false;
                case "Phase":
                    if (sim.PhaseTransitionStartTick >= 0)
                    {
                        return true; // Shared cinematic clock owns these cues.
                    }

                    PlaySound("bakal_dragon_incoming_appear", .8f);
                    Schedule("bakal_dragon_roar_01", .5f + back, .9f);
                    return true;
                case "StompImpact":
                    if (BakalView.PoseSoundsOwnBakal)
                    {
                        return true; // 2026-12-12 sound audit: the stomp clip's own frame sounds play it (BakalPresenter.Sound.cs)
                    }

                    return PlaySound(phase2 ? "bakal_dragon_fire_stomp_impact" : "bakal_human_warstomp_exp", .85f);
                case "Pattern":
                    {
                        if (BakalView.PoseSoundsOwnBakal)
                        {
                            return true; // 2026-12-12 sound audit: the original action clip's frame sounds replace these stand-ins (BakalPresenter.Sound.cs)
                        }

                        if (Time.unscaledTime - lastBossVoice > 1.2f)
                        {
                            lastBossVoice = Time.unscaledTime;
                            PlaySound(phase2 ? "bakal_dragon_skill_" : "bakal_human_skill_", .75f);
                        }

                        string[] phase1 =
                        {
                            "bakal_human_firebreath_",
                            "bakal_dragon_meteor_cast",
                            "bakal_human_pattern_ready",
                            "bakal_human_attack_wind_",
                            "bakal_fever_start",
                            "bakal_human_earth_attack"
                        };
                        string[] phase2Sfx =
                        {
                            "bakal_dragon_breath_shout",
                            "bakal_dragon_meteor_cast",
                            "bakal_dragon_pattern2_ready",
                            "bakal_dragon_pattern1_wing",
                            "bakal_fever_start",
                            "bakal_dragon_fire_stomp_attack"
                        };

                        if (Mathf.RoundToInt(ev.Value) == DawnPatternRules.Meteor)
                        {
                            return PlaySound("bakal_dragon_meteor_cast", .6f);
                        }

                        int index = Mathf.Clamp(Mathf.RoundToInt(ev.Value), 0, 5);

                        if (index == 5)
                        {
                            return true; // Foot-contact cue comes from StompImpact, not pattern preparation.
                        }

                        PlaySound((phase2 ? phase2Sfx : phase1)[index], .6f);
                        return true;
                    }
                case "Victory":
                    return PlaySound(phase2 ? "bakal_dragon_incoming_fall" : "bakal_human_groggy", .9f);
                case "Defeat": // 2026-12-03: Muse = archer.chr [die sound] R_AR_DIE (it played the swordman's sm_die)
                    if (PlayerById(net.LocalPlayerId)?.Job == CharacterJob.Muse)
                    {
                        PlaySound(PcSoundName("R_AR_DIE"), .8f);
                        return true;
                    }
                    return PlaySound("sm_die", .8f);
            }

            return false;
        }
    }
}
