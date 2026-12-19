using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-11-30 (user: "버프 걸때 애니메이션(컷신), 각성기 컷신 다 넣어줘" / "컷신 부분에 자막같은거 다 빼주고 원작처럼 각성기 컷신 수정"):
    //  the original skill cut-ins of all five jobs from the live etc/ultimateskillcutscene.etc (Tools/ImportUltimateCutscenes.py ->
    //   * awakening cut-ins: an ANI in the 1067x600 screen space at START POSITION moved by MOVE DIR (speed/100 px per ms, stays in ms),
    //     drawn until the ANI ends; started at skill use, or at the body ANI's [SKILL CUTSCENE] marker when [CHANGE CUTSCENE START] 1.
    //   * buff cut-ins: the Bink video scaled to the screen height (600 / video height), centred on the caster, top at the screen top,
    //     behind the caster; [FLIP TYPE] 1 mirrors it when the caster faces left.
    //  No text, band or tint of our own is drawn. Shown on the casting player's own screen only (the project's cut-in policy; the source
    //  marks only buff / 3rd-awakening entries [PLAY ONLY MY CHARACTER]). Entries marked [ONAIR ONLY] are not played (condition 미확인).
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        sealed class UcMove
        {
            public int x, y, stay, speed;
        }

        [Serializable]
        sealed class UcMarker
        {
            public string ani;
            public int frame, ms, value;
        }

        [Serializable]
        sealed class UcFrame
        {
            public int file, delay, x, y, w, h, r, g, b, a;
            public bool interpolate;
            public string sound;
        }

        [Serializable]
        sealed class UcVideo
        {
            public int width, height, frameCount;
            public float fps;
            public int[] crop;
        }

        [Serializable]
        sealed class UcCut
        {
            public string id, job, skillKey, widemode, resource, source;
            public int sourceSkill, cutsceneIndex, flipType, startX, startY;
            public bool changeStart, playOnlyMine, forceBehind, onAirOnly;
            public UcMove[] moves;
            public UcMarker[] markers;
            public UcFrame[] frames;
            public UcVideo video;
            [NonSerialized] public int lengthMs;
            public bool IsVideo => video != null && video.frameCount > 0;
        }

        [Serializable]
        sealed class UcDoc
        {
            public UcCut[] cutscenes;
        }

        sealed class UcPlay
        {
            public UcCut cut;
            public float start;
            public int caster, facing, lastSoundFrame = -1;
        }

        readonly Dictionary<string, List<UcCut>> ultimateCuts = new Dictionary<string, List<UcCut>>();
        readonly List<UcPlay> ultimatePlaying = new List<UcPlay>();
        readonly HashSet<string> ultimateStarted = new HashSet<string>();
        readonly Queue<string> ultimatePreload = new Queue<string>();
        bool ultimateLoaded;
        CharacterJob ultimatePreloadedJob = (CharacterJob)(-1);
        Matrix4x4 ultimateBattleView = Matrix4x4.identity; // the screen-space GUI matrix of the battle view (set by DrawGame)

        void LoadUltimateCuts()
        {
            if (ultimateLoaded)
            {
                return;
            }

            ultimateLoaded = true;
            var asset = Resources.Load<TextAsset>("UltimateCutscenes/cutscenes");

            if (asset == null)
            {
                return;
            }

            foreach (var cut in JsonUtility.FromJson<UcDoc>(asset.text).cutscenes ?? new UcCut[0])
            {
                int total = 0;

                foreach (var f in cut.frames ?? new UcFrame[0])
                {
                    total += f.delay;
                }

                cut.lengthMs = cut.IsVideo ? Mathf.RoundToInt(cut.video.frameCount * 1000f / Mathf.Max(1f, cut.video.fps)) : total;
                string key = cut.job + "/" + cut.skillKey;
                List<UcCut> list;

                if (!ultimateCuts.TryGetValue(key, out list))
                {
                    ultimateCuts[key] = list = new List<UcCut>();
                }

                list.Add(cut);
            }
        }

        // Decoding a frame on first display stalls that frame: the local job's cut-in frames are queued at raid start and decoded a few per frame.
        void PreloadUltimateCuts()
        {
            LoadUltimateCuts();
            var local = sim != null ? PlayerById(net == null ? 0 : net.LocalPlayerId) : null;

            if (local == null)
            {
                return;
            }

            // the local job's cut-ins first, then the party jobs' shared ones (1st / 2nd awakening play on every screen)
            int partyMask = 0;

            foreach (PlayerState q in sim.Players)
            {
                if (q != local)
                {
                    partyMask |= 1 << (int)q.Job;
                }
            }

            if (local.Job == ultimatePreloadedJob && partyMask == ultimatePreloadedParty)
            {
                return;
            }

            ultimatePreloadedJob = local.Job;
            ultimatePreloadedParty = partyMask;
            ultimatePreload.Clear();
            var seen = new HashSet<string>();

            foreach (var r in UltimateCutAtlases(local.Job, false))
            {
                if (seen.Add(r))
                {
                    ultimatePreload.Enqueue(r);
                }
            }

            foreach (CharacterJob j in Enum.GetValues(typeof(CharacterJob)))
            {
                if ((partyMask & (1 << (int)j)) != 0)
                {
                    foreach (var r in UltimateCutAtlases(j, true))
                    {
                        if (seen.Add(r))
                        {
                            ultimatePreload.Enqueue(r);
                        }
                    }
                }
            }
        }
        int ultimatePreloadedParty = -1;

        IEnumerable<string> UltimateCutAtlases(CharacterJob job, bool sharedOnly = false)
        {
            LoadUltimateCuts();

            foreach (var list in ultimateCuts.Values)
            {
                foreach (var cut in list)
                {
                    if (cut.job != job.ToString() || cut.onAirOnly || sharedOnly && cut.playOnlyMine)
                    {
                        continue;
                    }

                    if (cut.IsVideo)
                    {
                        for (int i = 0; i < cut.video.frameCount; i++)
                        {
                            yield return cut.resource + i.ToString("D4");
                        }
                    }
                    else
                    {
                        foreach (var f in cut.frames)
                        {
                            yield return cut.resource + f.file.ToString("D4");
                        }
                    }
                }
            }
        }

        void PumpUltimatePreload()
        {
            if (sim != null && sim.Players.Count > 0)
            {
                PreloadUltimateCuts(); // re-queues only when the local job or the party jobs change
            }

            // 2026-12-01 (flicker-stutter r2): with the atlas pool the file read + decode run on worker threads (RequestAtlas); the main thread only takes a
            //  frame that is already prepared, so no cut-in frame is decoded inside a fight frame. A frame still in flight goes to the back of the queue.
            int open = ultimatePreload.Count;

            for (int n = 0, taken = 0; n < open && taken < 3; n++)
            {
                string key = ultimatePreload.Dequeue();

                if (atlasPoolOn && !textures.ContainsKey(key) && !atlasPool.ContainsKey(key) && RequestAtlas(key, null, false))
                {
                    ultimatePreload.Enqueue(key);
                    continue;
                }

                UltimateTexture(key);
                taken++;
            }
        }

        Texture2D UltimateTexture(string key)
        {
            Texture2D texture;

            if (!textures.TryGetValue(key, out texture))
            {
                texture = LoadAtlas(key);
                textures[key] = texture;
            }

            return texture;
        }

        float UltimateNow => sim.Elapsed + PresentationExtrapolation();

        // Body clip + its local source time for the local player's current action (the clip the body renderer draws).
        bool UltimateBodyClip(PlayerState p, SkillDef def, float elapsed, out string clip, out float local)
        {
            clip = null;
            local = 0f;

            if (p.Job == CharacterJob.Berserker || p.Job == CharacterJob.Muse)
            {
                BpSkill s = p.Job == CharacterJob.Berserker ? PcSkillOf(p) : PcSkillByKey(MusePcKey(def));

                if (s == null || s.phases == null)
                {
                    return false;
                }

                for (int i = s.phases.Length - 1; i >= 0; i--)
                {
                    if (elapsed >= s.phases[i].start)
                    {
                        clip = s.phases[i].ani;
                        local = elapsed - s.phases[i].start;
                        return true;
                    }
                }

                return false;
            }

            if (!IsImportedJob(p.Job))
            {
                return false;
            }

            clip = SkillBook.BodyClip(SkillBook.For(p, p.ActiveSkill), elapsed, out local, p.ActionDuration);
            return !string.IsNullOrEmpty(clip);
        }

        static string MusePcKey(SkillDef def) => def.Key.StartsWith("muse_", StringComparison.Ordinal)
            ? def.Key
            : "muse_" + def.Key; // MusePc/manifest keys

        void StartUltimateCut(PlayerState p, UcCut cut, float sourceSecondsAgo, string tag)
        {
            string key = p.Id + "/" + p.ActionSequence + "/" + cut.id + "/" + tag;

            // 2026-11-30 (user: "원작처럼 파티원도"): entries without [PLAY ONLY MY CHARACTER] (1st / 2nd awakening cut-ins) also play
            //  on party members' screens; buff videos and 3rd awakenings ([PLAY ONLY MY CHARACTER] 1) stay on the caster's screen only.
            if (cut.playOnlyMine && p.Id != (net == null ? 0 : net.LocalPlayerId))
            {
                return;
            }

            if (!OptCutsceneAllowed(p.Id))
            {
                return; // 2026-12-06 option window 전체 / 파티원 스킬 컷신 이펙트 (RaidDemoApp.UiOption.cs)
            }

            if (!ultimateStarted.Add(key))
            {
                return;
            }

            float ago = sourceSecondsAgo / Mathf.Max(.01f, p.ActionRate);

            if (ago * 1000f >= cut.lengthMs)
            {
                return; // seen too late (snapshot gap): the cut-in would already be over
            }

            ultimatePlaying.Add(new UcPlay { cut = cut, start = UltimateNow - ago, caster = p.Id, facing = p.Facing });

            if (flowMode)
            {
                FlowRecord("UltimateCutStart actor=" + p.Id + " cut=" + cut.id);
            }
        }

        void UpdateUltimateCuts()
        {
            LoadUltimateCuts();
            PumpUltimatePreload();
            float now = UltimateNow;
            ultimatePlaying.RemoveAll(u => (now - u.start) * 1000f >= u.cut.lengthMs || PlayerById(u.caster) == null);

            if (ultimateStarted.Count > 512)
            {
                ultimateStarted.Clear();
            }

            foreach (PlayerState p in sim.Players)
            {
                if (!SkillBook.Valid(p.ActiveSkill) || p.ActionDuration <= 0 || p.Hp <= 0)
                {
                    continue;
                }

                SkillDef def = SkillBook.Get(p.ActiveSkill, p.Job);
                float elapsed = p.ActionElapsed + PresentationExtrapolation() * p.ActionRate;

                if (elapsed < 0 || elapsed >= p.ActionDuration)
                {
                    continue;
                }

                // Extreme Overkill: the cut-in belongs to the cast (summon press), not to the finishing press
                if (p.ActiveSkill == SkillId.ExtremeOverkill && p.ActionOverkillFinish)
                {
                    continue;
                }

                List<UcCut> list;

                if (p.Job == CharacterJob.Muse && p.ActiveSkill == SkillId.MuseEncore)
                {
                    // the encore body ANI's [SKILL CUTSCENE] 2 (frame 0) = cut-in index 2 of the awakening the encore follows
                    bool stage = p.Muse != null && p.Muse.EncoreSourceSkill == (int)SkillId.MuseOnTheStage;

                    if (ultimateCuts.TryGetValue("Muse/" + (stage ? "onthestage" : "finale"), out list))
                    {
                        foreach (var cut in list)
                        {
                            if (cut.cutsceneIndex == 2)
                            {
                                StartUltimateCut(p, cut, elapsed, "encore");
                            }
                        }
                    }

                    continue;
                }

                // 2026-12-07: MuseSkillBook keys are "muse_<key>" while the cut-in table (ImportUltimateCutscenes.py JOBS) uses "<key>" -- the
                //  lookup with def.Key never matched, so no Muse cut-in but the encore portraits (looked up by name above) ever played
                //  (FINALE Muse_68_1/3, On the Stage Muse_57_1, INTRO Muse_65_0, Lovely Tempo buff video Muse_48_0).
                string cutKey = p.Job == CharacterJob.Muse && def.Key.StartsWith("muse_", StringComparison.Ordinal)
                    ? def.Key.Substring(5)
                    : def.Key;

                if (!ultimateCuts.TryGetValue(p.Job + "/" + cutKey, out list))
                {
                    continue;
                }

                string clip = null;
                float local = 0f;
                bool haveClip = false;
                BpSkill phased = p.Job == CharacterJob.Berserker
                    ? PcSkillOf(p)
                    : p.Job == CharacterJob.Muse ? PcSkillByKey(MusePcKey(def)) : null;

                foreach (var cut in list)
                {
                    if (cut.onAirOnly)
                    {
                        continue; // [ONAIR ONLY] 1: condition 미확인 -> not played
                    }

                    if (!cut.changeStart)
                    {
                        StartUltimateCut(p, cut, elapsed, "use");
                        continue;
                    }

                    // 2026-12-07 (user: "뮤즈 진각성에서 컷신(일러스트)가 추가되었으면 좋겠어"): the FINALE (skill 68, Archer_Muse_neo_v1.ani) marker sits at
                    //  300 ms of finalespecialstoryready_first_body.ani, a clip that only lasts 360 ms -- the old test below needed a drawn frame
                    //  inside that 60 ms window WHILE the body clip was still that ANI, so a late snapshot / a slow frame / a corrected
                    //  ActionElapsed skipped the illustration for the whole cast. For the PC-scripted jobs (body phases known) the marker's time
                    //  in the action is phase start + marker ms: the cut-in starts once the action is past it (StartUltimateCut still drops
                    //  one seen after its own length), whatever clip is current by then.
                    if (phased != null && phased.phases != null)
                    {
                        foreach (var m in cut.markers ?? new UcMarker[0])
                        {
                            foreach (var ph in phased.phases)
                            {
                                if (!string.Equals(m.ani, ph.ani, StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }

                                float at = ph.start + m.ms * .001f;

                                if (elapsed >= at)
                                {
                                    StartUltimateCut(p, cut, elapsed - at, m.ani);
                                }
                            }
                        }

                        continue;
                    }

                    if (!haveClip)
                    {
                        haveClip = true;
                        UltimateBodyClip(p, def, elapsed, out clip, out local);
                    }

                    if (clip == null)
                    {
                        continue;
                    }

                    foreach (var m in cut.markers ?? new UcMarker[0])
                    {
                        if (string.Equals(m.ani, clip, StringComparison.OrdinalIgnoreCase) && local * 1000f >= m.ms)
                        {
                            StartUltimateCut(p, cut, local - m.ms * .001f, m.ani);
                        }
                    }
                }
            }
        }

        //  end time that is set when the stay is entered and is NOT reset after it (a later stay ends at that old time + its first stay).
        static Vector2 UltimateMovePosition(UcCut cut, float ms)
        {
            Vector2 pos = new Vector2(cut.startX, cut.startY);
            float now = 0f, endTime = 0f;
            int index = 0;
            var moves = cut.moves ?? new UcMove[0];

            for (int guard = 0; guard < 64 && index < moves.Length; guard++)
            {
                var m = moves[index];

                if (m.speed <= 0)
                {
                    if (endTime > 0f && endTime >= now)
                    {
                        if (endTime > ms)
                        {
                            break;
                        }

                        now = endTime + .001f;
                        continue;
                    }

                    if (endTime > 0f)
                    {
                        index++;
                    }

                    endTime = now + m.stay;

                    if (endTime <= 0f)
                    {
                        endTime = .001f;
                    }

                    continue;
                }

                Vector2 target = new Vector2(m.x, m.y);
                float dist = Vector2.Distance(pos, target), rate = m.speed * .01f;
                float need = dist / rate;

                if (now + need > ms)
                {
                    pos = Vector2.MoveTowards(pos, target, (ms - now) * rate);
                    break;
                }

                pos = target;
                now += need;
                index++;
            }

            return pos;
        }

        void DrawUltimateCuts()
        {
            float now = UltimateNow;

            foreach (var u in ultimatePlaying)
            {
                if (u.cut.IsVideo)
                {
                    continue; // buff videos are world objects (DrawUltimateBuffVideo)
                }

                float ms = (now - u.start) * 1000f;

                if (ms < 0 || ms >= u.cut.lengthMs)
                {
                    continue;
                }

                var frames = u.cut.frames;
                int index = 0;
                float at = 0f;

                while (index < frames.Length - 1 && at + frames[index].delay <= ms)
                {
                    at += frames[index].delay;
                    index++;
                }

                var f = frames[index];
                float t = frames[index].delay > 0 ? Mathf.Clamp01((ms - at) / frames[index].delay) : 0f;
                Vector2 framePos = new Vector2(f.x, f.y);
                Color c = new Color(f.r / 255f, f.g / 255f, f.b / 255f, f.a / 255f);

                if (f.interpolate && index + 1 < frames.Length)
                {
                    var n = frames[index + 1];
                    framePos = Vector2.Lerp(framePos, new Vector2(n.x, n.y), t);
                    c = Color.Lerp(c, new Color(n.r / 255f, n.g / 255f, n.b / 255f, n.a / 255f), t);
                }

                if (index > u.lastSoundFrame)
                {
                    for (int k = u.lastSoundFrame + 1; k <= index; k++)
                    {
                        if (!string.IsNullOrEmpty(frames[k].sound))
                        {
                            var name = PcSoundName(frames[k].sound);

                            if (name != null)
                            {
                                PlaySound(name, .65f);
                            }
                        }
                    }

                    u.lastSoundFrame = index;
                }

                Texture2D tex = UltimateTexture(u.cut.resource + f.file.ToString("D4"));

                if (tex == null)
                {
                    continue;
                }

                Vector2 p = UltimateMovePosition(u.cut, ms) + framePos;
                // 1067x600 source screen -> the 1280x720 battle view (16:10 and narrower windows).
                // 2026-12-06 16:9 round 2: a wider window is the original's 16:9 screen, where the 1067 x 600 cut-in space IS the whole screen,
                //  so the space is scaled to the window (16:9: x 1.333 from the window's left edge). With the old fixed 1280 x 720 mapping the
                //  parts a cut-in keeps off-screen showed in the wider window -- the red claw at the far left of the 1920 x 1080 Bakal road
                //  capture was the Berserker awakening cut-in ((tn)ghost_berserker.img, START POSITION / MOVE DIR x -400) waiting off-screen.
                float sx = 1280f / 1067f, sy = 720f / 600f, ox = 0f;

                if (WindowViewW > 1280.5f)
                {
                    sx = sy = Mathf.Min(WindowViewW / 1067f, 800f / 600f);
                    ox = 640f - 1067f * .5f * sx;
                }

                TintTexture(tex, new Rect(ox + p.x * sx, p.y * sy, f.w * sx, f.h * sy), c);
                RecordCutDraw(u.caster, -1, ms * .001f);

                if (flowMode && flowCutSeen.Add("ultimate-local/" + u.caster + "/" + u.cut.id + "/" + Mathf.FloorToInt(u.start * 10f)))
                {
                    FlowRecord("CutsceneShown actor=" + u.caster + " local=" + (net == null ? 0 : net.LocalPlayerId) + " cut=" + u.cut.id);
                }
            }
        }

        // Buff cut-in: called from DrawPlayer before the caster's body (behind the caster; source depth = caster - 50).
        void DrawUltimateBuffVideo(PlayerState p, Vector2 casterScreen)
        {
            if (ultimatePlaying.Count == 0)
            {
                return;
            }

            float now = UltimateNow;

            foreach (var u in ultimatePlaying)
            {
                if (u.caster != p.Id || !u.cut.IsVideo)
                {
                    continue;
                }

                var v = u.cut.video;
                int frame = Mathf.FloorToInt((now - u.start) * v.fps);

                if (frame < 0 || frame >= v.frameCount)
                {
                    continue;
                }

                Texture2D tex = UltimateTexture(u.cut.resource + frame.ToString("D4"));

                if (tex == null)
                {
                    continue;
                }

                Matrix4x4 world = GUI.matrix;
                Vector3 screen = ultimateBattleView.inverse.MultiplyPoint3x4(world.MultiplyPoint3x4(new Vector3(
                    casterScreen.x,
                    casterScreen.y,
                    0f)));
                float scale = 720f / v.height; // 600 / height in the 600-tall source screen
                bool flip = u.cut.flipType == 1 && u.facing < 0;
                float left = screen.x - v.width * scale * .5f, cropX = flip ? v.width - v.crop[2] : v.crop[0];
                var rect = new Rect(
                    left + cropX * scale,
                    v.crop[1] * scale,
                    (v.crop[2] - v.crop[0]) * scale,
                    (v.crop[3] - v.crop[1]) * scale);
                GUI.matrix = ultimateBattleView;
                var old = GUI.color;
                GUI.color = Color.white;
                WorldDraw.DrawTextureWithTexCoords(rect, tex, flip ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f));
                GUI.color = old;
                GUI.matrix = world;
                RecordCutDraw(u.caster, (int)p.ActiveSkill, now - u.start);
            }
        }
    }
}
