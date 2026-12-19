using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 sound audit round 2 (Research/sound-audit-20261212/README.md): the Nabel raid bosses' original body sounds, played from the
        //  pose the simulation already reports (RaidMonsterPose.cs sim.MonsterBodyPose(-1): the boss's original body ANI = clip id, its frame
        //  in file order, ms into the ANI). Data: Resources/Sound/nabel_boss_sounds.json (Tools/ImportNabelBossAudio.py): per (clip, frame) the
        //  ANI's own [PLAY SOUND] and the unconditional act sounds ([SOUND] / [SOUND EX] pairs, [FRAME] / [ON SET ACTION] triggers -> ME
        //  behaviours -> [SOUND TAG]) of the act(s) whose BASE ANI the clip is. Tags the client already plays by hand (NabelCue, Resources.Load)
        //  are not in the table. The presenters call BossPoseSoundTick from their Sound partials (Bosses/<Boss>/<Boss>Presenter.Sound.cs).
        //  Read-only on the sim (no new state, no sim change); sounds through RaidAudioManager sources (mute = the listener volume);
        //  NabelAudio/* files load by their Resources path (as NabelCueClips), Sound/* names through audioManager.LoadSound.
        //  Frame stepping: a cue plays when its frame is entered (the frames passed since the last update, so a slow frame skips nothing);
        //  a new clip / a restart (ms went back) starts from frame 0; a frame index going back while ms keeps going (an in-ANI repeat
        //  section) re-enters that frame for the ANI's own [PLAY SOUND] (src "ani"); an act cue (src "act": [SOUND] pairs, [FRAME] /
        //  [ON SET ACTION] triggers) plays once per run -- a looping body ANI ([LOOP], ClipMs keeps counting) does not re-run the act's
        //  triggers (ON SET ACTION is once per action; [FRAME] triggers on later loop passes 미확인 -> once, PROJECT RULE). A run is identified by its start on the sim clock
        //  (TickIndex - ClipMs): a client rollback / replay that moves ClipMs back a little is the same run and replays nothing.
        //  PROJECT RULE (not in the data): volume .6 (NabelCue's default); a clip first seen more than 300 ms in (joining late, a snapshot
        //  jump) plays only the frames from then on; at most 4 cue sounds a frame; a loop sound tag (..._LOOP, [ID] n) plays once (the client
        //  has no [STOP SOUND] id bookkeeping).
        // 2026-12-12 round 3 (Research/sound-audit-20261212/CONDITIONAL.md): src "cond" = a sound of a conditional trigger the importer
        //  judged with Tools/SoundActConditions.py (engine rules ENGINE-Q-TRIGGER-20261115.md). Extra fields, all from the original act:
        //   ms >= 0      a [CHECK TIME] / [CHECK TIME EX] timer: first fire ms after the run start (frame -1, ON SET ACTION) or after the start
        //                of the frame whose [FRAME] trigger switches it on (frame >= 0); period = the timer's interval, count = [REPEAT]
        //                (0 = every period while the clip runs). PROJECT RULE: "elapsed > N" vs ">= N" is the same client frame.
        //   limit        [LIMIT] n: at most n plays per fight (the project's reading "once per boss life", NabelSnowMain1.cs) -- kept per
        //                raid (the sim instance) and cue.
        //   cond         "name=v1|v2&name2=v" over values the client sim already has: diff (raidDifficulty() = sim.RaidSingle ? 2 : 0),
        //                and presenter-supplied names (weather = sim.NabelP1Weather). An unknown name plays nothing.
        //   rgrp / rval / rdom   a random variable of the act (o:sound_rand = random(n) / rr / rs ...): one draw per run and variable from
        //                rdom (uniform; ENGINE-Q7-EXPR-20261119.md); the cue plays when the draw is rval. PROJECT RULE: the draw is the
        //                client's own (seeded by the run start tick, the clip and the variable, so every client hears the same line); the
        //                server never draws it (the sim has no such variable).
        [Serializable]
        sealed class BpsCue
        {
            public string boss, clip, tag, src, cond, rgrp;
            public int frame, ms, period, count, limit, rval;
            public int[] rdom;
        }

        [Serializable]
        sealed class BpsDoc
        {
            public BpsCue[] cues;
            public TsTag[] tags;
        }

        const float BpsVolume = .6f, BpsLateMs = 300f, BpsSameRunMs = 150f;
        const int BpsMaxPerFrame = 4;
        BpsDoc bpsDoc;
        bool bpsTried;
        readonly Dictionary<string, List<BpsCue>> bpsByClip = new Dictionary<string, List<BpsCue>>();
        readonly Dictionary<string, AudioClip> bpsClips = new Dictionary<string, AudioClip>();
        AudioSource bpsSource;
        string bpsClip;
        int bpsFrame = -1, bpsPlays;
        float bpsMs = -1f, bpsStart = float.MinValue;
        readonly HashSet<BpsCue> bpsPlayed = new HashSet<BpsCue>(); // act cues already played in this run
        readonly Dictionary<BpsCue, int> bpsFired = new Dictionary<BpsCue, int>(); // timer cues: fires in this run
        readonly Dictionary<BpsCue, int> bpsLimitUsed = new Dictionary<BpsCue, int>(); // [LIMIT] cues: plays in this raid
        readonly Dictionary<string, int> bpsDraws = new Dictionary<string, int>(); // random variables drawn in this run
        object bpsLimitRaid;
        int bpsCondPlays;

        // vars: the presenter's runtime values for cond names (null -> unknown); diff is answered here.
        internal void BossPoseSoundTick(string boss, Func<string, int?> vars = null)
        {
            if (sim == null || audioManager == null || !sim.MonsterBodyPose(-1, out var pose) || pose.Assumed || pose.Clip == null)
            {
                bpsClip = null;
                return;
            }

            if (!bpsTried)
            {
                bpsTried = true;
                var text = Resources.Load<TextAsset>("Sound/nabel_boss_sounds");
                bpsDoc = text != null ? JsonUtility.FromJson<BpsDoc>(text.text) : null;

                if (bpsDoc?.cues != null)
                {
                    foreach (var c in bpsDoc.cues)
                    {
                        if (!bpsByClip.TryGetValue(c.clip, out var list))
                        {
                            bpsByClip[c.clip] = list = new List<BpsCue>();
                        }

                        list.Add(c);
                    }

                    foreach (var t in bpsDoc.tags ?? new TsTag[0])
                    {
                        tsTags[t.tag] = t; // shared tag rows (RaidDemoApp.TownSound.cs TsFind / TsPick)
                    }
                }
                else
                {
                    Debug.LogWarning("[BOSS_SOUND] Resources/Sound/nabel_boss_sounds missing (Tools/ImportNabelBossAudio.py)");
                }
            }

            string id = pose.Clip.Id;
            int frame = pose.Frame;
            float ms = pose.ClipMs, start = sim.TickIndex * (1000f / 60f) - ms; // the clip run's start on the sim clock
            int from;

            if (id != bpsClip || Mathf.Abs(start - bpsStart) > BpsSameRunMs)
            {
                from = 0; // a new clip or the same ANI started again
                bpsStart = start;
                bpsPlayed.Clear();
                bpsFired.Clear();
                bpsDraws.Clear();

                if (ms > BpsLateMs && pose.Clip.StartMs != null)
                {
                    from = frame; // joined late: from the current frame on

                    while (from > 0 && pose.Clip.StartMs[from - 1] >= ms - BpsLateMs)
                    {
                        from--;
                    }
                }
            }
            else if (ms < bpsMs)
            {
                from = int.MaxValue; // a rollback / replay moved the clock back a little: nothing new, keep what was played
                frame = Math.Max(frame, bpsFrame);
                ms = bpsMs;
            }
            else if (frame < bpsFrame)
            {
                from = frame; // an in-ANI repeat section went back (the clock went on): re-enter this frame
            }
            else
            {
                from = bpsFrame + 1;
            }

            bool rolledBack = from == int.MaxValue;
            bpsClip = id;
            bpsFrame = frame;
            bpsMs = ms;

            if (!ReferenceEquals(bpsLimitRaid, sim))
            {
                bpsLimitRaid = sim; // a new raid: [LIMIT] counts start again
                bpsLimitUsed.Clear();
            }

            if (bpsDoc == null || !bpsByClip.TryGetValue(id, out var cues))
            {
                return;
            }

            int budget = BpsMaxPerFrame;

            foreach (var c in cues)
            {
                if (c.boss != boss || budget <= 0)
                {
                    continue;
                }

                if (c.ms >= 0)
                {
                    if (rolledBack || !BpsTimerDue(c, pose.Clip.StartMs, ms))
                    {
                        continue; // a timer cue: [CHECK TIME] fires counted on the run's own clock
                    }
                }
                else if (from > frame || c.frame < from || c.frame > frame)
                {
                    continue;
                }

                if (!TsFind(c.tag, out var tag) || !BpsCondOk(c, id, vars))
                {
                    continue;
                }

                if (c.src != "ani" && c.ms < 0 && !bpsPlayed.Add(c))
                {
                    continue; // an act cue: once per run
                }

                if (c.limit > 0)
                {
                    bpsLimitUsed.TryGetValue(c, out int used);

                    if (used >= c.limit)
                    {
                        continue;
                    }

                    bpsLimitUsed[c] = used + 1;
                }

                string file = TsPick(tag);

                if (file == null)
                {
                    continue; // a silent RANDOM item
                }

                budget--;

                if (bpsSource == null)
                {
                    bpsSource = audioManager.CreateSource();
                }

                var clip = BpsLoad(file);

                if (clip != null)
                {
                    bpsSource.PlayOneShot(clip, BpsVolume);
                    bpsPlays++;
                    bpsCondPlays += c.src == "cond" ? 1 : 0;
                    Debug.Log("[BOSS_SOUND] boss=" + boss + " clip=" + id + " frame=" + c.frame + " src=" + c.src + " tag=" + c.tag + " file=" + file + " n=" + bpsPlays
                        + (c.src == "cond" ? " ms=" + c.ms + (c.cond != null ? " cond=" + c.cond : "") + (c.rgrp != null ? " rand=" + c.rgrp + ":" + c.rval : "")
                            + (c.limit > 0 ? " limit=" + c.limit : "") + " condN=" + bpsCondPlays : ""));
                }
            }
        }

        // A timer cue's next fire is due when the run's clock passed it. Fires missed by more than BpsLateMs
        //  (joining late) are skipped without a sound, like late frames.
        bool BpsTimerDue(BpsCue c, int[] startMs, float ms)
        {
            float anchor = c.frame < 0 ? 0f : startMs != null && c.frame < startMs.Length ? startMs[c.frame] : -1f;

            if (anchor < 0f)
            {
                return false;
            }

            bpsFired.TryGetValue(c, out int n);

            while (c.count <= 0 || n < c.count)
            {
                float at = anchor + c.ms + n * (float)Math.Max(c.period, 0);

                if (at > ms)
                {
                    return false;
                }

                n++;
                bpsFired[c] = n;

                if (at >= ms - BpsLateMs)
                {
                    return true;
                }

                if (c.period <= 0)
                {
                    return false;
                }
            }

            return false;
        }

        bool BpsCondOk(BpsCue c, string clip, Func<string, int?> vars)
        {
            if (!string.IsNullOrEmpty(c.cond))
            {
                foreach (var term in c.cond.Split('&'))
                {
                    int eq = term.IndexOf('=');

                    if (eq <= 0)
                    {
                        return false;
                    }

                    string name = term.Substring(0, eq);
                    int? v = name == "diff" ? (sim.RaidSingle ? 2 : 0) : vars?.Invoke(name);

                    if (v == null || Array.IndexOf(term.Substring(eq + 1).Split('|'), v.Value.ToString()) < 0)
                    {
                        return false;
                    }
                }
            }

            if (!string.IsNullOrEmpty(c.rgrp) && c.rdom != null && c.rdom.Length > 0)
            {
                string key = clip + "|" + c.rgrp;

                if (!bpsDraws.TryGetValue(key, out int draw))
                {
                    uint h = 2166136261u; // FNV-1a over run start tick + clip + variable: the same draw on every client

                    foreach (char ch in Mathf.RoundToInt(bpsStart * .06f) + "|" + key)
                    {
                        h = (h ^ ch) * 16777619u;
                    }

                    bpsDraws[key] = draw = c.rdom[(int)(h % (uint)c.rdom.Length)];
                }

                return draw == c.rval;
            }

            return true;
        }

        AudioClip BpsLoad(string file)
        {
            if (!file.StartsWith("NabelAudio/", StringComparison.Ordinal))
            {
                return audioManager.LoadSound(file);
            }

            if (!bpsClips.TryGetValue(file, out var clip))
            {
                bpsClips[file] = clip = Resources.Load<AudioClip>(file);
            }

            return clip;
        }
    }
}
