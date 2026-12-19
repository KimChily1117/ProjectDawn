using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class SourceAudioCue
        {
            public string phase, tag;
            public float ms, leadMs, rate, voiceMin, voiceMax;
            public int hit, chargeRule;
        }

        [Serializable]
        sealed class SourceAudioEntry
        {
            public string key, contact, weaponHit;
            public SourceAudioCue[] cues;
            public string[] contactByHit;
            public float objectHitLeadMs, objectRate;
        }

        [Serializable]
        sealed class SourceAudioCharacter
        {
            public string job, hurt, jump, die;
        }

        [Serializable]
        sealed class SourceAudioFile
        {
            public int offset, size, channels, rate;
        }

        [Serializable]
        sealed class SourceAudioOption
        {
            public int index;
            public float weight;
        }

        [Serializable]
        sealed class SourceAudioRule
        {
            public string tag;
            public SourceAudioOption[] options;
        }

        [Serializable]
        sealed class SourceAudioBank
        {
            public SourceAudioEntry[] entries;
            public SourceAudioCharacter[] characters;
            public SourceAudioFile[] files;
            public SourceAudioRule[] rules;
        }

        sealed class SourceAudioTrack
        {
            public int actor, room, sequence;
            public SkillId skill;
            public float queued, objectStart, objectRate, voiceChoice;
            public bool committed, owned;
            public SourceAudioEntry row;
            public SkillDef def;
            public bool[] consumed;
            public float[] zoneStart, zoneRate;
        }
        readonly Dictionary<string, SourceAudioEntry> sourceAudioSkills = new Dictionary<string, SourceAudioEntry>();
        readonly Dictionary<string, SourceAudioCharacter> sourceAudioCharacters = new Dictionary<string, SourceAudioCharacter>();
        readonly Dictionary<string, SourceAudioRule> sourceAudioRules = new Dictionary<string, SourceAudioRule>();
        readonly List<SourceAudioTrack> sourceAudioTracks = new List<SourceAudioTrack>();
        AudioClip[] sourceAudioFiles;
        bool sourceAudioQa;
        float[] sourceClipPeaks;

        sealed class SourceVoiceProbe
        {
            public AudioSource source;
            public string label;
            public float started;
            public bool pending;
        }
        readonly List<SourceVoiceProbe> sourceVoiceProbes = new List<SourceVoiceProbe>();
        readonly float[] sourceOutputSamples = new float[512];

        SourceVoiceProbe GetSourceVoiceProbe()
        {
            foreach (var v in sourceVoiceProbes)
            {
                if (!v.pending && !v.source.isPlaying)
                {
                    return v;
                }
            }

            var probe = new SourceVoiceProbe { source = audioManager.CreateSource() };
            probe.source.playOnAwake = false;
            probe.source.volume = audioSource.volume;
            sourceVoiceProbes.Add(probe);
            return probe;
        }

        void MeasureTestJobVoices()
        {
            foreach (var probe in sourceVoiceProbes)
            {
                if (!probe.pending)
                {
                    continue;
                }

                probe.source.GetOutputData(sourceOutputSamples, 0);
                float peak = 0f;

                for (int j = 0; j < sourceOutputSamples.Length; j++)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(sourceOutputSamples[j]));
                }

                if (peak <= 0f && Time.realtimeSinceStartup - probe.started < .45f)
                {
                    continue;
                }

                Debug.Log("[TEST_JOB_AUDIO_OUTPUT] " + probe.label + " outputPeak=" + peak + " elapsed=" +
                                    (Time.realtimeSinceStartup - probe.started) + " dspTime=" + AudioSettings.dspTime + " playing=" + probe.source.isPlaying);
                probe.pending = false;
            }
        }

        void LoadTestJobAudio()
        {
            sourceAudioQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--dawn-job-audio-qa") >= 0;

            try
            {
                string dir = Path.Combine(Application.streamingAssetsPath, "PlayableJobs", "Audio");
                var doc = JsonUtility.FromJson<SourceAudioBank>(File.ReadAllText(Path.Combine(dir, "cues.json")));
                byte[] pcm = File.ReadAllBytes(Path.Combine(dir, "original.pcm"));
                sourceAudioFiles = new AudioClip[doc.files.Length];

                if (sourceAudioQa)
                {
                    sourceClipPeaks = new float[doc.files.Length];
                }

                for (int i = 0; i < doc.files.Length; i++)
                {
                    var f = doc.files[i];

                    if (f.channels < 1 || f.rate <= 0 || f.size <= 0 || f.size % (2 * f.channels) != 0 ||
                        f.offset < 0 || (long)f.offset + f.size > pcm.Length)
                    {
                        throw new InvalidDataException("PCM " + i);
                    }

                    var samples = new float[f.size / 2];

                    for (int j = 0, pos = f.offset; j < samples.Length; j++, pos += 2)
                    {
                        samples[j] = (short)(pcm[pos] | pcm[pos + 1] << 8) / 32768f;
                    }

                    if (sourceAudioQa)
                    {
                        foreach (float sample in samples)
                        {
                            sourceClipPeaks[i] = Mathf.Max(sourceClipPeaks[i], Mathf.Abs(sample));
                        }
                    }

                    AudioClip clip = AudioClip.Create("TestJob/" + i, samples.Length / f.channels, f.channels, f.rate, false);

                    if (!clip.SetData(samples, 0))
                    {
                        throw new InvalidDataException("AudioClip " + i);
                    }

                    sourceAudioFiles[i] = clip;
                }

                foreach (var e in doc.entries)
                {
                    sourceAudioSkills.Add(e.key, e);
                }

                foreach (var e in doc.characters)
                {
                    sourceAudioCharacters.Add(e.job, e);
                }

                foreach (var r in doc.rules)
                {
                    sourceAudioRules.Add(r.tag, r);
                }

                if (sourceAudioQa)
                {
                    Debug.Log("[TEST_JOB_AUDIO_BANK] clips=" + sourceAudioFiles.Length + " rows=" + sourceAudioSkills.Count);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("전투음 로딩 실패 " + e.Message);
            }
        }

        void PlayTestJobTag(string tag, PlayerState p, string action, string phase)
        {
            SourceAudioRule rule;

            if (string.IsNullOrEmpty(tag) || !sourceAudioRules.TryGetValue(tag, out rule))
            {
                return;
            }

            double r = soundRandom.NextDouble();

            foreach (var opt in rule.options)
            {
                r -= opt.weight;

                if (r > 0)
                {
                    continue;
                }

                // A silent branch is authored in audio.xml for some random voice groups.
                if (opt.index >= 0 && opt.index < sourceAudioFiles.Length && sourceAudioFiles[opt.index] != null)
                {
                    AudioClip clip = sourceAudioFiles[opt.index];
                    var probe = sourceAudioQa ? GetSourceVoiceProbe() : null;
                    var voice = probe == null ? audioSource : probe.source;
                    voice.PlayOneShot(
                        clip,
                        p.Id == net.LocalPlayerId
                            ? (phase == "contact" ? .65f : .7f)
                            : (phase == "contact" ? .25f : .4f)); // contact levels = Berserker hit sounds
                    if (probe != null)
                    {
                        probe.started = Time.realtimeSinceStartup;
                        probe.pending = true;
                        probe.label = "actor=" + p.Id + " action=" + action + " phase=" + phase + " tag=" + tag + " member=" + opt.index;
                        Debug.Log("[TEST_JOB_AUDIO] " + probe.label + " samples=" + clip.samples + " channels=" + clip.channels +
                            " seconds=" + clip.length + " sourcePeak=" + sourceClipPeaks[opt.index] + " dspTime=" +
                            AudioSettings.dspTime + " playing=" + voice.isPlaying);
                    }
                }

                return;
            }
        }

        static bool HasSourceWeapon(PlayerState p)
        {
            // The recorded weapon cues belong to the creation weapon's family (소검 / 스태프 / 너클). 2026-11-30: any weapon of that family
            //  plays them (the epic default replaced the creation weapon); the 5th id digit is the original [sub type] (Tools/RegisterNewJobWeapons.py).
            int sourceId = p.Job == CharacterJob.FemaleDarkTemplar ? 401000102 :
                p.Job == CharacterJob.FemaleElementalist ? 406030091 : 402000089;

            if (p.PcWeaponId == sourceId)
            {
                return true;
            }

            int weapon = p.PcWeaponId != 0 ? p.PcWeaponId : RaidPcLoadout.DefaultWeapon(p.Job);
            return weapon / 10000 % 10 == sourceId / 10000 % 10
                && weapon / 100000000 == 1
                && weapon / 1000000 % 100 == sourceId / 1000000 % 100;
        }

        string SourceAudioKey(PlayerState p, SkillId skill, int combo)
        {
            if (skill == SkillId.Basic && p.Job == CharacterJob.FemaleNenMaster && !RaidNenTiger.Active(p))
            {
                if (p.ActionAirborne)
                {
                    return "nenmaster_jumpattack";
                }

                if (p.RestoredNenDashBasic)
                {
                    return "nenmaster_dashattack";
                }
            }

            if (skill == SkillId.Basic)
            {
                return RaidNenTiger.Active(p) ? "nenmaster_tiger" + (RaidNenTiger.Step(p) + 1) :
                JobKey(p.Job) + "_basic" + (combo + 1);
            }

            string key = SkillBook.Get(skill).Key;

            if (p.Job == CharacterJob.FemaleNenMaster && key == "nenmaster_84" && p.RestoredNenChainStep > 1)
            {
                return key + "_v" + (p.RestoredNenChainStep - 1);
            }

            if (p.Job == CharacterJob.FemaleNenMaster && key == "nenmaster_17" && p.RestoredNenChainStep >= 8)
            {
                return key + "_v1";
            }

            if (p.Job == CharacterJob.FemaleDarkTemplar && p.RestoredDarkVariant > 0)
            {
                string branch = key + "_v" + p.RestoredDarkVariant;

                if (sourceAudioSkills.ContainsKey(branch))
                {
                    return branch;
                }
            }

            return key;
        }

        bool TryPlayTestJobEvent(CombatEvent ev)
        {
            bool personal = ev.Kind == "Skill" || ev.Kind == "Jump" || ev.Kind == "Damage" && ev.TargetId >= 0 || ev.Kind == "Defeat";
            bool contact = ev.Kind == "Damage" && ev.TargetId < 0 || ev.Kind == "NabelMobHit" || ev.Kind == "ProtoTcTowerHit";

            if (!personal && !contact)
            {
                return false;
            }

            var p = PlayerById(contact ? ev.SourceId : ev.Kind == "Defeat" ? net.LocalPlayerId : ev.TargetId);

            if (p == null || !IsImportedJob(p.Job))
            {
                return false;
            }

            if (contact)
            {
                // 2026-11-30: one contact sound per attacker per moment, the Berserker rule (RaidDemoApp.Sound.cs "Damage"):
                //  a hit on 24 mobs played 24 overlapping copies of the same tag.
                float previous;
                bool own = ev.SourceId == net.LocalPlayerId;

                if (hitSoundAt.TryGetValue(ev.SourceId, out previous) && Time.unscaledTime - previous <= (own ? .035f : .09f))
                {
                    return true;
                }

                hitSoundAt[ev.SourceId] = Time.unscaledTime;

                if (ev.Skill >= 0 && ev.Skill < SkillBook.Count)
                {
                    string key = SourceAudioKey(p, (SkillId)ev.Skill, ev.Combo);

                    if (p.ActionSequence != ev.SourceAction)
                    {
                        key = ev.Skill == (int)SkillId.Basic ? null : SkillBook.Get((SkillId)ev.Skill).Key;

                        foreach (var track in sourceAudioTracks)
                        {
                            if (track.actor == p.Id && track.room == ev.RoomId && track.sequence == ev.SourceAction && track.row != null)
                            {
                                key = track.row.key;
                                break;
                            }
                        }
                    }

                    SourceAudioEntry row;

                    if (key != null && sourceAudioSkills.TryGetValue(key, out row))
                    {
                        string sound = row.contactByHit != null && ev.HitIndex >= 0 && ev.HitIndex < row.contactByHit.Length ?
                            row.contactByHit[ev.HitIndex] : row.contact;
                        PlayTestJobTag(!string.IsNullOrEmpty(sound) ? sound : HasSourceWeapon(p) ? row.weaponHit : null, p, key, "contact");
                    }
                }

                return true;
            }

            if (ev.Kind == "Skill")
            {
                var skill = (SkillId)Mathf.RoundToInt(ev.Value);
                int sequence = p.ActionSequence;

                if (!string.IsNullOrEmpty(ev.FeedbackKey))
                {
                    int parsed;

                    if (int.TryParse(ev.FeedbackKey.Substring(ev.FeedbackKey.LastIndexOf('/') + 1), out parsed))
                    {
                        sequence = parsed;
                    }
                }

                foreach (var t in sourceAudioTracks)
                {
                    if (t.actor == p.Id && t.sequence == sequence && t.room == ev.RoomId)
                    {
                        return true;
                    }
                }

                sourceAudioTracks.Add(new SourceAudioTrack
                {
                    actor = p.Id,
                    room = ev.RoomId,
                    sequence = sequence,
                    skill = skill,
                    queued = Time.unscaledTime
                });
            }
            else
            {
                SourceAudioCharacter ch;

                if (sourceAudioCharacters.TryGetValue(JobKey(p.Job), out ch) && (ev.Kind != "Defeat" || p.Hp <= 0))
                {
                    PlayTestJobTag(ev.Kind == "Jump" ? ch.jump : ev.Kind == "Defeat" ? ch.die : ch.hurt, p, ch.job, ev.Kind);
                }
            }

            return true;
        }

        void UpdateTestJobAudio()
        {
            if (sourceAudioQa)
            {
                MeasureTestJobVoices();
            }

            for (int i = sourceAudioTracks.Count - 1; i >= 0; i--)
            {
                if (sim == null || !AdvanceTestJobAudio(sourceAudioTracks[i]))
                {
                    sourceAudioTracks.RemoveAt(i);
                }
            }
        }

        bool AdvanceTestJobAudio(SourceAudioTrack t)
        {
            var p = PlayerById(t.actor);

            if (p == null || t.room != ViewedRoom || p.RoomId != t.room)
            {
                return false;
            }

            bool owns = p.Hp > 0 && p.ActionDuration > 0 && p.ActionSequence == t.sequence && p.ActiveSkill == t.skill;

            if (!t.owned)
            {
                if (!owns)
                {
                    return p.ActionSequence <= t.sequence && Time.unscaledTime - t.queued < .55f;
                }

                if (!sourceAudioSkills.TryGetValue(SourceAudioKey(p, t.skill, p.BasicHitStep), out t.row))
                {
                    return false;
                }

                t.owned = true;
                t.voiceChoice = (float)soundRandom.NextDouble();
                t.def = SkillBook.For(p, t.skill);
                t.consumed = new bool[t.row.cues.Length];
                t.zoneStart = new float[t.consumed.Length];
                t.zoneRate = new float[t.consumed.Length];
            }

            float objectTime = float.NegativeInfinity;

            if (t.committed)
            {
                objectTime = (sim.Elapsed - t.objectStart) * t.objectRate;
            }
            else
            {
                foreach (var z in sim.Zones)
                {
                    if (!z.FromPlayer || z.RoomId != t.room || z.OwnerId != t.actor || z.SourceAction != t.sequence ||
                        z.Skill != (int)t.skill || z.HitIndex != 0)
                    {
                        continue;
                    }

                    float objectRate = t.row.objectRate > 0 ? t.row.objectRate : 1f;
                    // Hit delay is expressed in action seconds; ANI delays are in source milliseconds.
                    objectTime = z.Age * objectRate + t.row.objectHitLeadMs * .001f;

                    if (objectTime >= 0)
                    {
                        t.committed = true;
                        t.objectRate = Mathf.Max(.01f, z.PlaybackRate) * objectRate;
                        t.objectStart = sim.Elapsed - objectTime / t.objectRate;
                    }

                    break;
                }
            }

            float held = Mathf.Max(0, p.ActionDuration - t.def.Duration);
            float release = t.def.ReleaseAt + held;
            bool pending = false;

            for (int i = 0; i < t.consumed.Length; i++)
            {
                if (t.consumed[i])
                {
                    continue;
                }

                var cue = t.row.cues[i];

                if (cue.voiceMax > 0f && (t.voiceChoice < cue.voiceMin || t.voiceChoice >= cue.voiceMax))
                {
                    t.consumed[i] = true;
                    continue;
                }

                float age;

                if (cue.phase == "zone")
                {
                    if (t.zoneRate[i] > 0f)
                    {
                        age = (sim.Elapsed - t.zoneStart[i]) * t.zoneRate[i];
                    }
                    else
                    {
                        AttackZone found = null;

                        foreach (var z in sim.Zones)
                        {
                            if (z.FromPlayer && z.RoomId == t.room && z.OwnerId == t.actor && z.SourceAction == t.sequence &&
                                                        z.Skill == (int)t.skill && z.HitIndex == cue.hit)
                            {
                                found = z;
                                break;
                            }
                        }

                        if (found == null)
                        {
                            if (owns && p.ActionElapsed < p.ActionDuration)
                            {
                                pending = true;
                            }

                            continue;
                        }

                        float rate = cue.rate > 0 ? cue.rate : 1f;
                        age = found.Age * rate + cue.leadMs * .001f;

                        if (age >= 0f)
                        {
                            if (cue.chargeRule != 0 && (cue.chargeRule == 2) != (found.RestoredChargeFraction >= .9999f))
                            {
                                t.consumed[i] = true;
                                continue;
                            }

                            t.zoneRate[i] = Mathf.Max(.01f, found.PlaybackRate) * rate;
                            t.zoneStart[i] = sim.Elapsed - age / t.zoneRate[i];
                        }
                    }
                }
                else if (cue.phase == "object")
                {
                    if (!owns && !t.committed)
                    {
                        continue;
                    }

                    age = objectTime;
                }
                else
                {
                    if (!owns)
                    {
                        continue;
                    }

                    age = p.ActionElapsed;

                    switch (cue.phase)
                    {
                        case "weapon":
                            if (!HasSourceWeapon(p))
                            {
                                continue;
                            }

                            break;
                        case "release":
                            age -= release;
                            if (t.def.ChargeFullAt > 0 && !t.committed)
                            {
                                age = float.NegativeInfinity;
                            }

                            break;
                        case "finish":
                            age -= t.def.FinishAt;
                            break;
                        case "held":
                        case "full":
                            if (t.committed)
                            {
                                continue;
                            }

                            age = held <= 0 ? float.NegativeInfinity : cue.phase == "held" ? held :
                                                            held - (t.def.ChargeFullAt - t.def.ReleaseAt);
                            break;
                        case "body":
                            if (t.def.ReleaseAt > 0 && age >= release || t.def.FinishAt > 0 && age >= t.def.FinishAt)
                            {
                                continue;
                            }

                            break;
                    }
                }

                float late = age - cue.ms * .001f;

                if (late < -.0001f)
                {
                    pending = true;
                    continue;
                }

                t.consumed[i] = true;

                if (late <= .17f * Mathf.Max(1f, p.ActionRate))
                {
                    PlayTestJobTag(cue.tag, p, t.row.key, cue.phase);
                }
            }

            return pending;
        }
    }
}
