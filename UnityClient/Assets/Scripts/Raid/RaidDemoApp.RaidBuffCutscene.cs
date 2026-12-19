using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-07 (user: "바칼, 나벨 레이드 공격대 스킬 쓸 때 일러스트 애니메이션들 나온다"): the original raid-buff use illustrations
    //  (Tools/ImportRaidBuffCutscenes.py -> Resources/RaidBuffCutscenes, original resources only).
    //   Nabel  artificialgodbuff.cos [BUFF INFO] [ANIMATION PATH] Contents/2025/ArtificialGodRaid/Etc/Buff/<X>.ani + [SOUND TAG] (at the start)
    //          (the cos crosses two of them: AddDamage -> Restore.ani, Restore -> AddDamage.ani -- kept as written)
    //   Bakal  clientbakalresourcescript.cos [buff info] [index] 0..4 [ani] Contents/2022/BakalRaid/Npc/{Sarah,Rosa,Flo,Irine,Juvenil}.ani,
    //          the ANI frames' [PLAY SOUND OPTION] <tag> PLAY_MY_GLOBAL at their frame times
    //  Every frame: IMAGE POS -(1067, 600) + the IMG offset, i.e. the picture ends at the screen's bottom-right corner of the 1067 x 600
    //  screen; 40 ms frames (Bakal: + a 3000 ms empty last frame). One plain IMG layer each (no .als, no RGBA / blend tags).
    //  Triggered by the sim events RaidBuffUse (Nabel, value = RaidBuffRules index) / BakalBuffUse (value = BakalBuffRules index = the
    //  [buff info] index); shown on every client of the raid (user-confirmed 2026-12-07, with: one at a time / newest replaces / volume .65 /
    //  not tied to the skill cut-in option). 미확인 (NOT FOUND in the data): who sees it in the original, the engine's
    //  draw call / anchor for these ANIs (the corner follows from IMAGE POS + frame sizes, each frame ends exactly at x = 0 / y = 0),
    //  the cos [SOUND TAG] / [ani sound] second number, whether [ani sound] plays the voice a second time (played once here).
    //  Frames are decoded on the atlas pool's worker threads when the buff is used and released when the illustration ends; the
    //  illustration's clock starts once its first frame is ready (logged as [RAID_BUFF_CUT] wait=).
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class RbcFrame
        {
            public int file, delay, x, y, w, h, ms;
            public string[] sounds;
        }

        [Serializable]
        sealed class RbcCut
        {
            public string id, raid, ani, cosSound, resource;
            public int buff, lengthMs;
            public RbcFrame[] frames;
        }

        [Serializable]
        sealed class RbcSoundItem
        {
            public string name;
            public float prob;
        }

        [Serializable]
        sealed class RbcSound
        {
            public string tag;
            public RbcSoundItem[] items;
        }

        [Serializable]
        sealed class RbcDoc
        {
            public RbcCut[] cutscenes;
            public RbcSound[] sounds;
        }

        sealed class RbcPlay
        {
            public RbcCut cut;
            public float requested, start = -1f;
            public int lastSoundFrame = -1;
            public readonly Dictionary<int, Texture2D> tex = new Dictionary<int, Texture2D>();
        }

        RbcDoc rbcDoc;
        bool rbcLoaded;
        readonly Dictionary<string, RbcCut> rbcCuts = new Dictionary<string, RbcCut>();
        readonly Dictionary<string, RbcSound> rbcSounds = new Dictionary<string, RbcSound>();
        readonly Dictionary<string, AudioClip> rbcClips = new Dictionary<string, AudioClip>();
        readonly List<RbcPlay> rbcPlaying = new List<RbcPlay>();
        readonly Dictionary<string, float> rbcLastStart = new Dictionary<string, float>();
        static readonly bool RbcLog = Array.IndexOf(Environment.GetCommandLineArgs(), "--flow-auto") >= 0
            || Array.IndexOf(Environment.GetCommandLineArgs(), "--dawn-auto") >= 0;
        // QA (default OFF): PROJECT_DAWN_QA_RAIDBUFF_CUT=nabel_0,nabel_1,... plays those illustrations one after another (the first 3 s into a raid,
        //  then every 7 s) without using a buff; PROJECT_DAWN_QA_CUT_CAPTURE=1 saves rbcut-<id>-<ms>.png at 400 / 1200 / 2400 ms of every raid-buff
        //  illustration and ucut-<cut>-<ms>.png at 100 / 600 / 1200 ms of every Muse skill cut-in into --output (Capture).
        static readonly string[] RbcQa = (Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_RAIDBUFF_CUT")
            ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        static readonly bool RbcQaCapture = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_CUT_CAPTURE") == "1";
        static readonly int[] RbcShotMs = { 400, 1200, 2400 }, UcShotMs = { 100, 600, 1200 };
        int rbcQaNext;
        readonly HashSet<string> rbcShots = new HashSet<string>();

        void RbcShot(string name)
        {
            if (rbcShots.Add(name))
            {
                Capture(name);
                Debug.Log("[RAID_BUFF_CUT] capture " + name + " window=" + Screen.width + "x" + Screen.height);
            }
        }

        // QA only: the Muse skill cut-ins (RaidDemoApp.UltimateCutscene.cs) at fixed points of their own clock
        void ShotUltimateCuts()
        {
            if (!RbcQaCapture)
            {
                return;
            }

            float now = UltimateNow;

            foreach (var u in ultimatePlaying)
            {
                if (u.cut.job != "Muse" || u.cut.IsVideo)
                {
                    continue;
                }

                float ms = (now - u.start) * 1000f;

                foreach (int at in UcShotMs)
                {
                    if (ms >= at && ms < at + 200f)
                    {
                        RbcShot("ucut-" + u.cut.id + "-" + at + "-" + Mathf.FloorToInt(u.start) + ".png");
                    }
                }
            }
        }

        void LoadRaidBuffCuts()
        {
            if (rbcLoaded)
            {
                return;
            }

            rbcLoaded = true;
            var asset = Resources.Load<TextAsset>("RaidBuffCutscenes/cutscenes");

            if (asset == null)
            {
                Debug.Log("[RAID_BUFF_CUT] no Resources/RaidBuffCutscenes/cutscenes (run Tools/ImportRaidBuffCutscenes.py)");
                return;
            }

            rbcDoc = JsonUtility.FromJson<RbcDoc>(asset.text);

            foreach (var c in rbcDoc.cutscenes ?? new RbcCut[0])
            {
                rbcCuts[c.id] = c;
            }

            foreach (var s in rbcDoc.sounds ?? new RbcSound[0])
            {
                rbcSounds[s.tag] = s;
            }
        }

        string RbcFrameKey(RbcCut cut, int file) => cut.resource + file.ToString("D4");

        void StartRaidBuffCut(string id, string why)
        {
            LoadRaidBuffCuts();
            RbcCut cut;

            if (!rbcCuts.TryGetValue(id, out cut) || cut.frames == null || cut.frames.Length == 0)
            {
                return;
            }

            // a newer use replaces one still playing (one illustration on the screen at a time: the original's rule is 미확인)
            for (int i = rbcPlaying.Count - 1; i >= 0; i--)
            {
                EndRaidBuffCut(i, "replaced");
            }

            var play = new RbcPlay { cut = cut, requested = Time.unscaledTime };
            var asked = new HashSet<int>();

            foreach (var f in cut.frames)
            {
                if (f.file >= 0 && asked.Add(f.file))
                {
                    RequestAtlas(RbcFrameKey(cut, f.file), null, true);
                }
            }

            rbcPlaying.Add(play);
            Debug.Log("[RAID_BUFF_CUT] start id=" + id + " why=" + why + " frames=" + cut.frames.Length + " lengthMs=" + cut.lengthMs);

            if (flowMode)
            {
                FlowRecord("RaidBuffCutStart id=" + id + " why=" + why);
            }
        }

        void EndRaidBuffCut(int index, string reason)
        {
            var play = rbcPlaying[index];
            rbcPlaying.RemoveAt(index);

            foreach (var t in play.tex.Values)
            {
                if (t != null)
                {
                    Destroy(t);
                }
            }

            // frames still queued / decoding are dropped by the pool (nobody takes them)
            if (atlasPoolOn)
            {
                foreach (var f in play.cut.frames)
                {
                    if (f.file >= 0)
                    {
                        AtlasJob job;

                        if (atlasJobs.TryGetValue(RbcFrameKey(play.cut, f.file), out job))
                        {
                            job.Abandoned = true;
                        }

                        Texture2D left;

                        if (TakePooledAtlas(RbcFrameKey(play.cut, f.file), out left) && left != null)
                        {
                            Destroy(left);
                        }
                    }
                }
            }

            if (RbcLog)
            {
                Debug.Log("[RAID_BUFF_CUT] end id=" + play.cut.id + " reason=" + reason);
            }
        }

        Texture2D RbcTexture(RbcPlay play, int file, bool block)
        {
            Texture2D t;

            if (play.tex.TryGetValue(file, out t))
            {
                return t;
            }

            string key = RbcFrameKey(play.cut, file);

            if (atlasPoolOn)
            {
                // only a frame the workers have prepared: a frame still decoding is not read on the main thread (the last ready one stays up)
                if (!atlasPool.ContainsKey(key) && !block)
                {
                    return null;
                }

                if (!TakePooledAtlas(key, out t))
                {
                    if (!block)
                    {
                        return null;
                    }

                    t = LoadAtlasNow(key);
                }
            }
            else
            {
                t = LoadAtlasNow(key);
            }

            play.tex[file] = t;
            return t;
        }

        // sim events -> illustrations (called every drawn frame from DrawAwakeningCut)
        void UpdateRaidBuffCuts()
        {
            if (sim == null)
            {
                return;
            }

            for (int k = 0; k < sim.Events.Count; k++)
            {
                var ev = sim.Events[k];
                bool nabel = ev.Kind == "RaidBuffUse", bakal = ev.Kind == "BakalBuffUse";

                if (!nabel && !bakal || ev.Age > 2.5f)
                {
                    continue; // 2026-12-07: 2.5 s -- on the other members' screens the use arrives with the confirmed state, already older than the old .5 s window (4p run: p2..p4 never played it)
                }

                int i = (int)ev.Value;

                if (i < 0 || i > 4)
                {
                    continue;
                }

                // the predicted event and the confirmed one of the same use arrive a few frames apart with slightly different ages (Phase B
                //  run 1: nabel_0 started twice, 54 ms apart) -- one use = one illustration per player and buff within 1.5 s
                string key = ev.Kind + "/" + ev.TargetId + "/" + i;
                float last;

                if (rbcLastStart.TryGetValue(key, out last) && Time.unscaledTime - last < 4f)
                {
                    continue; // longer than the age window (a second use of one buff within 4 s is impossible: charges / 3 s shared cooldown)
                }

                rbcLastStart[key] = Time.unscaledTime;
                StartRaidBuffCut((nabel ? "nabel_" : "bakal_") + i, ev.Kind + " player=" + ev.TargetId);
            }

            if (rbcQaNext < RbcQa.Length && sim.Elapsed >= 3f + 7f * rbcQaNext)
            {
                StartRaidBuffCut(RbcQa[rbcQaNext].Trim(), "qa");
                rbcQaNext++;
            }
        }

        void PlayRaidBuffSound(string tag)
        {
            RbcSound s;

            if (string.IsNullOrEmpty(tag)
                || !rbcSounds.TryGetValue(tag, out s)
                || s.items == null
                || s.items.Length == 0
                || audioSource == null)
            {
                return;
            }

            // audio.xml RANDOM: one item by PROB (an item without a file = silence)
            float total = 0f;

            foreach (var it in s.items)
            {
                total += it.prob;
            }

            float roll = UnityEngine.Random.value * total;
            RbcSoundItem pick = s.items[s.items.Length - 1];

            foreach (var it in s.items)
            {
                if (roll < it.prob)
                {
                    pick = it;
                    break;
                }

                roll -= it.prob;
            }

            if (string.IsNullOrEmpty(pick.name))
            {
                return;
            }

            AudioClip clip;
            string res = "RaidBuffCutscenes/Sound/" + pick.name;

            if (!rbcClips.TryGetValue(res, out clip))
            {
                clip = Resources.Load<AudioClip>(res);
                rbcClips[res] = clip;
            }

            if (clip != null)
            {
                audioSource.PlayOneShot(clip, .65f); // same level as the skill cut-in sounds (RaidDemoApp.UltimateCutscene.cs)
            }
        }

        // drawn in the battle view after the skill cut-ins (RaidDemoApp.Berserker.cs DrawAwakeningCut)
        void DrawRaidBuffCuts()
        {
            UpdateRaidBuffCuts();
            ShotUltimateCuts();

            for (int n = rbcPlaying.Count - 1; n >= 0; n--)
            {
                var play = rbcPlaying[n];
                var frames = play.cut.frames;

                if (play.start < 0f)
                {
                    int first = -1;

                    foreach (var f in frames)
                    {
                        if (f.file >= 0)
                        {
                            first = f.file;
                            break;
                        }
                    }

                    // the first picture: wait for the workers, but never longer than the illustration itself (then read it here)
                    bool late = (Time.unscaledTime - play.requested) * 1000f >= play.cut.lengthMs;

                    if (first >= 0 && RbcTexture(play, first, late) == null)
                    {
                        continue;
                    }

                    play.start = Time.unscaledTime;

                    if (RbcLog)
                    {
                        Debug.Log("[RAID_BUFF_CUT] first-frame id=" + play.cut.id + " wait=" + ((play.start - play.requested) * 1000f).ToString("F0") + "ms");
                    }

                    if (play.cut.raid == "Nabel")
                    {
                        PlayRaidBuffSound(play.cut.cosSound); // artificialgodbuff.cos [SOUND TAG] <tag> 0
                    }
                }

                float ms = (Time.unscaledTime - play.start) * 1000f;

                if (ms >= play.cut.lengthMs)
                {
                    EndRaidBuffCut(n, "done");
                    continue;
                }

                int index = 0;

                while (index < frames.Length - 1 && frames[index + 1].ms <= ms)
                {
                    index++;
                }

                for (int k = play.lastSoundFrame + 1; k <= index; k++)
                {
                    if (frames[k].sounds != null)
                    {
                        foreach (var tag in frames[k].sounds)
                        {
                            PlayRaidBuffSound(tag);
                        }
                    }
                }

                play.lastSoundFrame = Mathf.Max(play.lastSoundFrame, index);

                // the frame's own picture, or (still decoding) the latest earlier one that is ready; IMAGE EX -1 = nothing
                if (frames[index].file < 0)
                {
                    continue;
                }

                Texture2D tex = null;
                RbcFrame shown = null;

                for (int k = index; k >= 0 && tex == null; k--)
                {
                    if (frames[k].file < 0)
                    {
                        break;
                    }

                    tex = RbcTexture(play, frames[k].file, false);

                    if (tex != null)
                    {
                        shown = frames[k];
                    }
                }

                if (tex == null)
                {
                    continue;
                }

                // 1067 x 600 screen -> the battle view, the same mapping as the skill cut-ins (DrawUltimateCuts)
                float sx = 1280f / 1067f, sy = 720f / 600f, ox = 0f;

                if (WindowViewW > 1280.5f)
                {
                    sx = sy = Mathf.Min(WindowViewW / 1067f, 800f / 600f);
                    ox = 640f - 1067f * .5f * sx;
                }

                TintTexture(tex, new Rect(ox + (1067f + shown.x) * sx, (600f + shown.y) * sy, shown.w * sx, shown.h * sy), Color.white);

                if (RbcQaCapture)
                {
                    foreach (int at in RbcShotMs)
                    {
                        if (ms >= at && ms < at + 200f)
                        {
                            RbcShot("rbcut-" + play.cut.id + "-" + at + "-" + Mathf.FloorToInt(play.start) + ".png");
                        }
                    }
                }
            }
        }
    }
}
