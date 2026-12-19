using System;
using System.Collections.Generic;
using System.Reflection;
using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-11 은자 에르곤 극 1페이즈 p1done -- the boss's original sounds and notices (no new IMGUI; sounds through RaidAudioManager):
        //  - act cues: Resources/Ergon/sound_cues.json (Tools/BuildErgonSoundCues.py from Research/ergon-extreme-20261211/p1done/ergon-sounds.json:
        //    every boss .act [SOUND EX] / [PLAY SOUND] / ANI [PLAY SOUND] cue with a known ms, audio.xml tags -> Resources/Sound/ergon/*.ogg with
        //    the RANDOM probabilities). Played when the sim's action clock (ErgonAction / ErgonActionSeconds) passes the cue's ms.
        //  - object cues ([SOUND EX] frame 0 of the object acts): quakeoccupation burst / End R_ERGON_1ST_WARNING_AREA_EXP, aircrashrock Basic
        //    R_ERGON_1ST_ROCK_CAST / Explosion R_ERGON_1ST_ROCK_EXP_L, kinesis Rise (riseexplosion SmallExplosion) R_ERGON_1ST_ROCK_RAIN_APPEAR_S.
        //    PROJECT RULE: quakeoccupation loop.act's [PLAY SOUND] has no frame in the dump (expression caller, 미확인): played at the burst.
        //  - hits: the sim's "ErgonHitWav" event (RaidSimulation.ErgonHitWav: the .atk [hit wav], 0 R_MON_STONE_HIT / 1 R_MON_FIRE_HIT).
        //  - music: incoming_extreme.act [PLAY SOUND] M_ERGON_HERMIT_1PHASE at 5900 ms (ErgonMusic; before it the map's ambient track).
        //  - notices: each act's [NOTICE] [SPEECH] <7::Ergon_Phase_1_*> (string/monster.kor.str, Research/ergon-extreme-20261211/stage3/
        //    ergon_strings.txt) at its trigger frame, [TIME] / [FADE OUT TIME] from the dump; the CHECK TIME / random ones come as the sim's
        //    "ErgonNotice" event (value 0..2 Make_MoonStone, 11 MainPattern_1_1, 12 MainPattern_1_2, 32 MainPattern_3_2). Shown on the uGUI
        //    raid notice (StampUrNotice). Not drawn: the [ANI PATH] Hermitage_Notice.ani banner (no uGUI slot for an animated plate yet;
        //    imported as ergon_a_x_animation_notice_hermitage_notice_full) and the fade (the uGUI notice has no alpha) -- listed in P1DONE.md.
        internal sealed partial class ErgonPresenter
        {
            [Serializable]
            sealed class ErCue
            {
                public string act;
                public int ms;
                public string tag;
            }

            [Serializable]
            sealed class ErTag
            {
                public string tag;
                public string[] files;
                public float[] probs;
            }

            [Serializable]
            sealed class ErCueDoc
            {
                public ErCue[] cues;
                public ErTag[] tags;
                public ErEvCue[] events; // 2026-12-12 p3 B5 (Tools/BuildErgonP3SoundCues.py): sim Emit name (+ value) -> tag
                public ErSpawnCue[] spawns; // 2026-12-12 p3 B5: ErgonObj row kind -> tag at ms after its Born
            }

            [Serializable]
            sealed class ErEvCue
            {
                public string emit;
                public int value;
                public string tag;
            }

            [Serializable]
            sealed class ErSpawnCue
            {
                public int kind;
                public int ms;
                public string tag;
            }

            readonly struct ErNotice
            {
                public readonly string Act, Text;
                public readonly int Frame, TimeMs, FadeMs;

                public ErNotice(string act, int frame, string text, int timeMs, int fadeMs)
                {
                    Act = act;
                    Frame = frame;
                    Text = text;
                    TimeMs = timeMs;
                    FadeMs = fadeMs;
                }
            }

            // dump/boss-acts-annotated.txt [NOTICE] blocks whose trigger is a [FRAME] (or ON SET ACTION = frame 0)
            static readonly ErNotice[] ErNotices =
            {
                new ErNotice("attack_mainpattern_1", 1, "세계의 중심.", 5000, 2000), // Ergon_Phase_1_MainPattern_1
                new ErNotice("attack_mainpattern_1_4", 10, "자네는 그것을 지켜야 하네.", 5000, 2000), // MainPattern_1_3
                new ErNotice("attack_mainpattern_1_5", 8, "음... 버티기가 힘들군.", 5000, 2000), // Groggy
                new ErNotice("attack_mainpattern_1_5", 18, "계속해보지!", 3000, 2000), // GroggyRecovery
                new ErNotice("attack_mainpattern_3", 1, "내면의 깊이", 5000, 2000), // MainPattern_3
                new ErNotice("attack_mainpattern_3_2", 0, "깊이를 넘어선 의미", 3000, 2000), // MainPattern_3_1
                new ErNotice("attack_mainpattern_3_5", 10, "오직 자네만이 알 수 있네.", 5000, 2000), // MainPattern_3_3
                new ErNotice("attack_mainpattern_4", 0, "준비되었는가?", 5000, 2000), // MainPattern_4
                new ErNotice("attack_mainpattern_4_1", 40, "자네의 결단이 곧 열쇠가 될 것이네.", 5000, 2000), // MainPattern_4_1
                new ErNotice("attack_mainpattern_4_2", 23, "외면했던 현실에 맞서주게.", 5000, 2000), // MainPattern_4_2
                new ErNotice("attack_mainpattern_4_3", 10, "고통은 폭풍처럼 짙게 드리워졌으니.", 5000, 2000), // MainPattern_4_3
                new ErNotice("attack_mainpattern_4_4", 6, "이제", 5000, 2000), // MainPattern_4_4
                new ErNotice("attack_mainpattern_4_5", 50, "그 폭풍을 넘어", 5000, 2000), // MainPattern_4_5
                new ErNotice("attack_mainpattern_4_6", 9, "새로운 계절이 올 것이네!", 5000, 2000), // MainPattern_4_6
                new ErNotice("attack_mainpattern_4_7", 15, "무거운 짐을 지게 해 미안하군.", 5000, 2000), // MainPattern_4_7
                new ErNotice("attack_mainpattern_4_7_groggy", 0, "음... 버티기가 힘들군.", 5000, 2000), // Groggy
                new ErNotice("neutralize", 0, "음... 버티기가 힘들군.", 5000, 2000), // Groggy
                new ErNotice("escape", 16, "이대로는 힘들겠군. 다시...", 1500, 800), // Escape
                new ErNotice("incoming_extreme", 1, "자네도 느껴지는가.", 3000, 2000), // Extreme_Incoming_1
                new ErNotice("incoming_extreme", 16, "이 불길한 기운을", 3000, 2000), // Extreme_Incoming_1_2
                new ErNotice("incoming_extreme", 33, "서둘러 몰아내야 하네!", 3000, 2000), // Extreme_Incoming_1_3
            };

            static string ErEventNotice(int value, out int timeMs)
            {
                timeMs = 5000;

                switch (value)
                {
                    case 0: return "두려움과 마주하게!"; // Make_MoonStone_0
                    case 1: return "보이는게 전부는 아닐세."; // Make_MoonStone_1
                    case 2: return "진짜 문제는... 저 독기 너머에 있네."; // Make_MoonStone_2
                    case 11: timeMs = 3000; return "중심을 넘어선 심부."; // MainPattern_1_1
                    case 12: return "그 의미를 아는가?"; // MainPattern_1_2
                    case 32: return "그 본질을 아는가?"; // MainPattern_3_2
                    // 2026-12-12 p2 stage 3 (p2s3/ergon_p2_strings.txt; RaidSimulation.ErgonP2Mains.cs): A0 ON SET NOTICE Voice_5, E152 ON SET
                    //  Energy_End_1, atk0_aura MOMENT MESSAGE Aura2 / Aura4 (the holder only)
                    case 205: return "어둠은 빛을 감싸고 있다네."; // Ergon_Phase_2_Extreme_Voice_5
                    case 201: return "...서둘러주게. 시간이 많지 않네."; // Ergon_Phase_2_Energy_End_1
                    case 302: timeMs = 3000; return "해의 기운이 스며드는 것이 느껴집니다."; // Ergon_Phase_2_Aura2
                    case 304: timeMs = 3000; return "해의 기운이 사라지는 것이 느껴집니다."; // Ergon_Phase_2_Aura4
                    // 2026-12-12 p2 stage 4 (RaidSimulation.ErgonP2Mains2.cs): A26 / A28 NOTICE Voice_7, E33 / E34 rr(2, 3) Energy_End_2 / _1,
                    //  atk28_aura MoonAuraStart MOMENT MESSAGE Aura3 / MoonAuraEnd Aura00 (the holder only)
                    case 207: return "빛은 어둠을 비춰준다네."; // Ergon_Phase_2_Extreme_Voice_7
                    case 202: return "이대로는... 위험하네!"; // Ergon_Phase_2_Energy_End_2
                    case 303: timeMs = 3000; return "달의 기운이 스며드는 것이 느껴집니다."; // Ergon_Phase_2_Aura3
                    case 300: timeMs = 3000; return "달의 기운이 해의 기운을 정화합니다."; // Ergon_Phase_2_Aura00
                    case 401: timeMs = 0; return "온 몸이 녹아내리는 것 같군."; // 2026-12-12 p2 giant: E29 B6 Ergon_Phase_2_Giant_End [TIME] 2000, no [FADE OUT TIME] (+2000 below)
                    default: return null;
                }
            }

            static Dictionary<int, string> erActFiles;
            Dictionary<string, List<ErCue>> erCues;
            Dictionary<string, ErTag> erTags;
            readonly System.Random erRandom = new System.Random(1211);
            int erLastAct = -1, erFrame = -1, erLastRoomTick = -1;
            float erLastMs = -1;
            // c3_strings, End_00 B4..9 in ErgonP3EndNotice order. VO tags use the same index.
            static readonly string[] P3EndLines =
            {
                "침착하게. 아직 기회가 있으니...",
                "좀 더 신중하게 움직여주게",
                "이곳에서 자네를 계속 기다리겠네.",
                "조금 더 날카로워져야겠군.",
                "너무 오래 기다리게 하지 말아주게.",
                "거의 다 된 것 같네. 조금만 더..."
            };

            string erNoticeText;
            float erNoticeAt, erNoticeLife;
            readonly int[] erOccExp = new int[ErgonOccRules.Cap], erOccEnd = new int[ErgonOccRules.Cap], erRowAux = new int[ErgonObjRules.Cap],
                erSunRing = new int[ErgonObjRules.Cap];
            readonly HashSet<string> erPlayedThisFrame = new HashSet<string>();
            Dictionary<string, List<ErEvCue>> erEvents; // 2026-12-12 p3 B5
            Dictionary<int, List<ErSpawnCue>> erSpawns;
            int erWarnDue = -1;
            bool erJoining;
            readonly Queue<string> erWarm = new Queue<string>();
            ResourceRequest erWarmRequest;
            string erWarmName;
            bool erWarmStarted;
            readonly int[] erSpawnBorn = new int[ErgonObjRules.Cap];
            readonly float[] erSpawnMs = new float[ErgonObjRules.Cap];

            // ActXxx constant -> its .act file name (ErgonRules field names; the MP2_1 + n picks without a constant use their clip)
            static string ErActFile(int act)
            {
                if (erActFiles == null)
                {
                    erActFiles = new Dictionary<int, string>();

                    foreach (var f in typeof(ErgonRules).GetFields(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (f.IsLiteral && f.FieldType == typeof(int) && f.Name.StartsWith("Act", StringComparison.Ordinal))
                        {
                            int id = (int)f.GetRawConstantValue();

                            if (!erActFiles.ContainsKey(id))
                            {
                                erActFiles[id] = ErActName(f.Name.Substring(3));
                            }
                        }
                    }

                    // 2026-12-12 phase 2 (p2 stage 2): ErgonP2Rules ActAn / ActEn / ActStay .. -> "p2/attack_n" / "p2/etc_n" / "p2/stay" (the cue
                    //  table's phase-2 act names, Tools/BuildErgonSoundCues.py from p2s2/ergon-p2-sounds.json). ActShift is phase 1's Last_PhaseShift:
                    //  left to the clip fallback below (its phase-1 cues).
                    foreach (var f in typeof(ErgonP2Rules).GetFields(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (!f.IsLiteral || f.FieldType != typeof(int) || !f.Name.StartsWith("Act", StringComparison.Ordinal) || f.Name == "ActShift")
                        {
                            continue;
                        }

                        string n = f.Name.Substring(3);
                        int id = (int)f.GetRawConstantValue();

                        if (n.Length > 1 && char.IsDigit(n[1]) && (n[0] == 'A' || n[0] == 'E'))
                        {
                            erActFiles[id] = (n[0] == 'A' ? "p2/attack_" : "p2/etc_") + n.Substring(1);
                        }
                        else
                        {
                            erActFiles[id] = "p2/" + n.ToLowerInvariant();
                        }
                    }
                }

                if (erActFiles.TryGetValue(act, out var name))
                {
                    return name;
                }

                string clip = ErgonRules.Get(act)?.Clip;

                if (clip != null && clip.StartsWith("ergon3_", StringComparison.Ordinal))
                {
                    return "p3/" + clip.Substring(7); // 2026-12-12 p3 B5: phase-3 clips are "ergon3_<act file>" (sound_cues.json "p3/<act file>")
                }

                return clip != null && clip.StartsWith("ergon_", StringComparison.Ordinal) ? clip.Substring(6) : null;
            }

            static string ErActName(string n)
            {
                switch (n)
                {
                    case "Incoming": return "incoming_extreme";
                    case "MP4Groggy": return "attack_mainpattern_4_7_groggy";
                    case "MP1_3End": return "attack_mainpattern_1_3_end";
                    case "RestShort": return "rest_short";
                }

                if (n.StartsWith("CBR", StringComparison.Ordinal))
                {
                    return "attack_crush_bigrock_" + n.Substring(3);
                }

                if (n.StartsWith("MP", StringComparison.Ordinal))
                {
                    return "attack_mainpattern_" + n.Substring(2);
                }

                if (n.StartsWith("SS", StringComparison.Ordinal))
                {
                    return "attack_stoneshower_" + n.Substring(2);
                }

                if (n.StartsWith("OP", StringComparison.Ordinal))
                {
                    return "attack_onepiece_" + n.Substring(2);
                }

                if (n.Length > 1 && n[0] == 'N' && char.IsDigit(n[1]))
                {
                    return "attack_normal_" + n.Substring(1);
                }

                return n.ToLowerInvariant();
            }

            void LoadCues()
            {
                if (erCues != null)
                {
                    return;
                }

                erCues = new Dictionary<string, List<ErCue>>();
                erTags = new Dictionary<string, ErTag>();
                erEvents = new Dictionary<string, List<ErEvCue>>();
                erSpawns = new Dictionary<int, List<ErSpawnCue>>();
                var doc = Resources.Load<TextAsset>("Ergon/sound_cues");

                if (doc == null)
                {
                    Debug.LogWarning("[ERGON] Resources/Ergon/sound_cues missing (Tools/BuildErgonSoundCues.py)");
                    return;
                }

                var d = JsonUtility.FromJson<ErCueDoc>(doc.text);

                foreach (var c in d.cues)
                {
                    if (!erCues.TryGetValue(c.act, out var list))
                    {
                        erCues[c.act] = list = new List<ErCue>();
                    }

                    list.Add(c);
                }

                foreach (var t in d.tags)
                {
                    erTags[t.tag] = t;
                }

                if (d.events != null)
                {
                    foreach (var e in d.events)
                    {
                        if (!erEvents.TryGetValue(e.emit, out var list))
                        {
                            erEvents[e.emit] = list = new List<ErEvCue>();
                        }

                        list.Add(e);
                    }
                }

                if (d.spawns != null)
                {
                    foreach (var c in d.spawns)
                    {
                        if (!erSpawns.TryGetValue(c.kind, out var list))
                        {
                            erSpawns[c.kind] = list = new List<ErSpawnCue>();
                        }

                        list.Add(c);
                    }
                }
            }

            // an audio.xml tag: one of its files by the RANDOM probabilities; once per tag per frame
            bool ErPlay(string tag, float volume = .6f)
            {
                LoadCues();

                if (tag == null || !erTags.TryGetValue(tag, out var t) || t.files == null || t.files.Length == 0 || !erPlayedThisFrame.Add(tag))
                {
                    return false;
                }

                int pick = 0;

                if (t.files.Length > 1 && t.probs != null && t.probs.Length == t.files.Length)
                {
                    float sum = 0;

                    foreach (float p in t.probs)
                    {
                        sum += p;
                    }

                    float r = (float)erRandom.NextDouble() * sum;

                    for (pick = 0; pick < t.files.Length - 1 && (r -= t.probs[pick]) > 0; pick++)
                    {
                    }
                }

                return A.audioManager.PlaySound(A.audioSource, t.files[pick], volume);
            }

            // once per rendered frame from PatternHud: act cues, object cues, notices
            void WarmFinalSounds()
            {
                if (!erWarmStarted)
                {
                    erWarmStarted = true;
                    var queued = new HashSet<string>();
                    void Add(string file)
                    {
                        if (!string.IsNullOrEmpty(file) && queued.Add(file)) erWarm.Enqueue(file);
                    }
                    if (erTags.TryGetValue("ERGON_3RD_TIME_BULLET_LOCK", out var warning) && warning.files != null)
                        foreach (var file in warning.files) Add(file);
                    foreach (var pair in erTags)
                        if (pair.Key.Contains("ERGON_3RD_") && pair.Value.files != null)
                            foreach (var file in pair.Value.files) Add(file);
                }
                if (erWarmRequest != null)
                {
                    if (!erWarmRequest.isDone) return;
                    if (erWarmRequest.asset != null) A.audioManager.LoadSound(erWarmName);
                    erWarmRequest = null;
                }
                if (erWarm.Count == 0) return;
                erWarmName = erWarm.Dequeue();
                erWarmRequest = Resources.LoadAsync<AudioClip>("Sound/" + erWarmName);
            }

            void ErgonSoundTick(RaidSimulation sim)
            {
                if (erFrame == Time.frameCount)
                {
                    return;
                }

                erFrame = Time.frameCount;
                erPlayedThisFrame.Clear();
                LoadCues();

                if (sim.ErgonPhase2 || sim.ErgonPhase3) WarmFinalSounds();
                erJoining = erLastRoomTick < 0 || sim.TickIndex < erLastRoomTick;
                if (erJoining)
                {
                    erLastAct = -1;
                    Array.Clear(erSpawnBorn, 0, erSpawnBorn.Length);
                    erWarnDue = -1;
                }
                if (sim.ErgonPhase3 && sim.TickIndex != erLastRoomTick)
                {
                    int count = ErgonRingClock.Collect(sim, entryClocks);
                    if (ErgonRingClock.TakeWarning(entryClocks, count, sim.TickIndex, ref erWarnDue))
                        ErPlay("ERGON_3RD_TIME_BULLET_LOCK", .75f);
                }
                else if (!sim.ErgonPhase3) erWarnDue = -1;

                erLastRoomTick = sim.TickIndex;
                int act = sim.ErgonAction;
                float ms = sim.ErgonActionSeconds * 1000f;

                if (act != erLastAct || ms < erLastMs)
                {
                    erLastMs = erLastAct >= 0 ? -1 : ms; // first frame after joining: nothing already passed
                    erLastAct = act;
                }

                string file = ErActFile(act);

                if (file != null)
                {
                    if (erCues.TryGetValue(file, out var list))
                    {
                        foreach (var c in list)
                        {
                            if (c.ms > erLastMs && c.ms <= ms)
                            {
                                ErPlay(c.tag, .7f);
                            }
                        }
                    }

                    var def = ErgonRules.Get(act);

                    foreach (var n in ErNotices)
                    {
                        if (n.Act == file && def != null && n.Frame < def.Start.Length)
                        {
                            int at = def.Start[n.Frame];

                            if (at > erLastMs && at <= ms)
                            {
                                ErShowNotice(n.Text, n.TimeMs + n.FadeMs);
                            }
                        }
                    }
                }

                erLastMs = ms;
                ErgonObjectSounds(sim);
            }

            void ErShowNotice(string text, int lifeMs)
            {
                erNoticeText = text;
                erNoticeAt = Time.unscaledTime;
                erNoticeLife = lifeMs / 1000f;
            }

            void ErgonNoticeStamp()
            {
                if (erNoticeText != null && Time.unscaledTime - erNoticeAt <= erNoticeLife)
                {
                    A.StampUrNotice(erNoticeText, null);
                }
            }

            void ErgonObjectSounds(RaidSimulation sim)
            {
                if (!sim.ErgonPhase3 && sim.ErgonOcc != null)
                {
                    for (int i = 0; i < ErgonOccRules.Cap; i++)
                    {
                        int b = i * ErgonOccRules.Stride, st = sim.ErgonOcc[b + ErgonOccRules.St], exp = sim.ErgonOcc[b + ErgonOccRules.ExpTick];

                        if (exp > 0 && exp != erOccExp[i])
                        {
                            ErPlay("R_ERGON_1ST_WARNING_AREA_EXP", .45f);
                        }

                        erOccExp[i] = exp;
                        int end = st == ErgonOccRules.End ? sim.ErgonOcc[b + ErgonOccRules.Tick] : 0;

                        if (end > 0 && end != erOccEnd[i])
                        {
                            ErPlay("R_ERGON_1ST_WARNING_AREA_EXP", .45f);
                        }

                        erOccEnd[i] = end;
                    }
                }

                if (sim.ErgonObj == null)
                {
                    return;
                }

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);
                    ErgonSpawnSounds(sim, i, k);
                    if (sim.ErgonPhase3) continue;

                    // 2026-12-12 phase 2: a sunexp ring reaching Exp2 (1420 ms): exp2.act ON SET o:sound 0 -> R_ERGON_2ND_SUN_IMPACT (ALLOW OVERLAP),
                    //  1 -> ERGON_2ND_SUN_EXP_ST (IS GLOBAL); once per ring row (ErPlay plays a tag once per frame anyway)
                    if (k == ErgonP2ObjRules.SunRing)
                    {
                        int born = sim.ErgonObjField(i, ErgonObjRules.Born);

                        if (sim.ErgonObjMs(i) >= ErgonP2SunRules.ExpMs && erSunRing[i] != born)
                        {
                            erSunRing[i] = born;
                            ErPlay(Mathf.RoundToInt(sim.ErgonObjP(i, 2)) == 1 ? "ERGON_2ND_SUN_EXP_ST" : "R_ERGON_2ND_SUN_IMPACT", .45f);
                        }
                    }

                    if (k != ErgonObjRules.AirCrash && k != ErgonObjRules.Kinesis)
                    {
                        erRowAux[i] = 0;
                        continue;
                    }

                    int aux = sim.ErgonObjField(i, ErgonObjRules.Aux);

                    if (aux == erRowAux[i])
                    {
                        continue;
                    }

                    erRowAux[i] = aux;
                    int st = sim.ErgonObjField(i, ErgonObjRules.Cur);

                    if (k == ErgonObjRules.AirCrash)
                    {
                        ErPlay(st == ErgonObjRules.AcBasic ? "R_ERGON_1ST_ROCK_CAST" : st == ErgonObjRules.AcExplosion ? "R_ERGON_1ST_ROCK_EXP_L" : null);
                    }
                    else if (st == 1)
                    {
                        ErPlay("R_ERGON_1ST_ROCK_RAIN_APPEAR_S", .45f);
                    }
                }
            }

            // 2026-12-12 p3 B5: an object row's first-act cues (sound_cues.json "spawns"), at ms after the row's Born; a new Born restarts them
            void ErgonSpawnSounds(RaidSimulation sim, int i, int k)
            {
                if (k == 0 || erSpawns == null || !erSpawns.TryGetValue(k, out var list))
                {
                    erSpawnBorn[i] = 0;
                    return;
                }

                int born = sim.ErgonObjField(i, ErgonObjRules.Born);
                float ms = sim.ErgonObjMs(i);

                if (born != erSpawnBorn[i])
                {
                    erSpawnBorn[i] = born;
                    erSpawnMs[i] = erJoining && ms > 100 ? ms : -1; // joined mid-row: nothing already passed
                }

                foreach (var c in list)
                {
                    if (c.ms > erSpawnMs[i] && c.ms <= ms)
                    {
                        ErPlay(c.tag, .45f);
                    }
                }

                erSpawnMs[i] = ms;
            }

            // RaidDemoApp.PlayOriginal: the sim's Ergon events
            internal bool ErgonEvent(CombatEvent ev)
            {
                var sim = A.sim;

                if (sim == null || !sim.IsErgon)
                {
                    return false;
                }

                if (ev.Kind == "ErgonReward" && sim.ErgonPhase2 && A.net != null && ev.TargetId == A.net.LocalPlayerId)
                {
                    ErShowNotice($"30초 동안 최종 데미지 {(int)ev.Value}% 증가", 3000);
                    return true;
                }
                if (ev.Kind == "ErgonHitWav")
                {
                    bool local = A.net != null && ev.TargetId == A.net.LocalPlayerId;
                    // RaidSimulation.ErgonHitWav: 0 stone, 1 fire, 2026-12-12 phase 2: 2 dark (sunexp), 3 blunt (moonslash / moonslashattackobject),
                    //  4 arrow (atk9_tailattack / atk7_attackobject / moonexp)
                    int w = (int)ev.Value;
                    // 2026-12-12 p3 B5: 5 light, 6 water, 7 sword, 8 energie (RaidSimulation.ErgonP3HitWav, the phase-3 .atk [hit wav])
                    ErPlay(w == 1 ? "R_MON_FIRE_HIT" : w == 2 ? "R_MON_DARK_HIT" : w == 3 ? "R_MON_BLUNT_HIT" : w == 4 ? "R_MON_ARROW_HIT"
                        : w == 5 ? "R_MON_LIGHT_HIT" : w == 6 ? "R_MON_WATER_HIT" : w == 7 ? "R_MON_SWORD_HIT" : w == 8 ? "R_ENERGIE_HIT" : "R_MON_STONE_HIT", local ? .6f : .35f);
                    return true;
                }

                if (ev.Kind == "ErgonP2Snd")
                {
                    ErgonP2MainSound(ev);
                    return true;
                }

                if (ev.Kind == "ErgonGiantSnd")
                {
                    GiantSound(ev); // 2026-12-12 p2 giant (ErgonPresenter.P2Giant.cs)
                    return true;
                }

                if (ev.Kind == "ErgonNotice")
                {
                    string text = ErEventNotice((int)ev.Value, out int timeMs);

                    if (text != null)
                    {
                        ErShowNotice(text, timeMs + 2000); // [FADE OUT TIME] 2000 (all of them)
                    }

                    return true;
                }

                // NOTICE [TIME] + [FADE OUT TIME] from End_00, Bonus and Judge.
                // Continue into the sound dispatcher so a speech line does not swallow its voice.
                if (ev.Kind == "ErgonP3EndNotice" && (uint)(int)ev.Value < P3EndLines.Length)
                    ErShowNotice(P3EndLines[(int)ev.Value], 2000 + 1000);
                else if (ev.Kind == "ErgonP3BonusWindow")
                    ErShowNotice("에르곤이 힘을 회복합니다", 2000 + 500);
                else if (ev.Kind == "ErgonP3JudgeNotice")
                    ErShowNotice("에르곤의 마력이 더 강력해집니다", 2000 + 500);

                // 2026-12-12 p3 B5: sound_cues.json "events" (sim Emit name + value -> tag)
                LoadCues();

                if (erEvents != null && erEvents.TryGetValue(ev.Kind, out var cues))
                {
                    bool played = false;

                    foreach (var c in cues)
                    {
                        if (c.value < 0 || c.value == (int)ev.Value)
                        {
                            played |= ErPlay(c.tag, .5f);
                        }
                    }

                    return played;
                }

                return false;
            }

            // 2026-12-12 p2 stage 3: the moon main 0 objects' sounds (RaidSimulation.ErgonP2Mains.cs "ErgonP2Snd" value; objects-annotated.txt
            //  [PLAY SOUND EX] / [SOUND EX] tags). ERGON_2ND_MOON_SPHERE_EXP / ERGON_2ND_SUN_WOLF_DISAPPEAR / ERGON_2ND_SUN_SPHERE_ABSORB are not in
            //  audio.xml (only their R_ twins, which the same objects also play) -> the R_ tag (미확인: the engine's fallback for a missing tag)
            void ErgonP2MainSound(CombatEvent ev)
            {
                bool local = A.net != null && ev.TargetId == A.net.LocalPlayerId;

                switch ((int)ev.Value)
                {
                    case 1: // atk_0_moonsphere End (IS GLOBAL)
                    case 2: // atk0_moonball Exp / End
                        ErPlay("R_ERGON_2ND_MOON_SPHERE_EXP", .5f);
                        break;
                    case 3: // atk0_aura AuraEnd
                        ErPlay("R_ERGON_2ND_MOON_SPHERE_EXP_S", local ? .6f : .35f);
                        break;
                    case 4: // sunphasemoonfox Incoming
                        ErPlay("R_ERGON_2ND_MOON_WOLF_APPEAR", .45f);
                        break;
                    case 5: // sunphasemoonfox Dash
                        ErPlay("R_ERGON_2ND_WOLF_RUN", .4f);
                        break;
                    case 6: // sunphasemoonfox End
                        ErPlay("R_ERGON_2ND_MOON_WOLF_DISAPPEAR", .45f);
                        break;
                    case 7: // atk_0_sunfox Incoming
                        ErPlay("R_ERGON_2ND_SUN_WOLF_APPEAR", .45f);
                        break;
                    case 8: // atk_0_sunfox seat hit + atk0_aura AuraStart (MOMENT MESSAGE Aura2 to the holder)
                        ErPlay("R_ERGON_2ND_SUN_WOLF_IMPACT", local ? .6f : .35f);
                        ErPlay("R_ERGON_2ND_SUN_SPHERE_ABSORB", local ? .6f : .35f);

                        if (local)
                        {
                            ErShowNotice(ErEventNotice(302, out int t2), t2 + 2000);
                        }

                        break;
                    case 9: // atk0_aura AuraDestroy (MOMENT MESSAGE Aura4 to the holder)
                        if (local)
                        {
                            ErShowNotice(ErEventNotice(304, out int t4), t4 + 2000);
                        }

                        break;
                    case 10: // atk_0_sunfox End
                        ErPlay("R_ERGON_2ND_SUN_WOLF_DISAPPEAR", .45f);
                        break;
                    // 2026-12-12 p2 stage 4 (RaidSimulation.ErgonP2Mains2.cs): the stage-4 objects' [PLAY SOUND EX] / [SOUND EX] tags
                    case 11: // atk1_moonball Start
                        ErPlay("R_ERGON_2ND_MOON_SPHERE_LOOP_START", .4f);
                        break;
                    case 12: // atk27_sunball / atk28_sunball Start
                        ErPlay("R_ERGON_2ND_SUN_SPHERE_LOOP_START", .45f); // ERGON_2ND_SUN_SPHERE_LOOP_START has no file in audio.xml -> its R_ twin (미확인, as stage 3)
                        break;
                    case 13: // atk27_sunball Loop1..3 (AddCount)
                        ErPlay("R_ERGON_2ND_SUN_SPHERE_LOOP", .45f); // no file -> R_ twin (미확인)
                        break;
                    case 14: // atk1_targeting MoonExp / SunExp ON SET
                        ErPlay("ERGON_2ND_GROUND_IMPACT_S", .5f);
                        break;
                    case 15: // atk1_targeting MoonExp f2
                        ErPlay("ERGON_2ND_MOON_EXP_S_ST", .5f);
                        break;
                    case 16: // atk1_targeting MoonExp f6
                        ErPlay("ERGON_2ND_MOON_EXP_M_ST", .5f);
                        break;
                    case 17: // atk28_aura MoonAuraStart (MOMENT MESSAGE Aura3 to the holder)
                        ErPlay("R_ERGON_2ND_MOON_SPHERE_ABSORB", local ? .6f : .35f);

                        if (local)
                        {
                            ErShowNotice(ErEventNotice(303, out int t3), t3 + 2000);
                        }

                        break;
                    case 18: // atk27_sunball Exp
                        ErPlay("R_ERGON_2ND_SUN_SPHERE_EXP", .6f);
                        break;
                    case 19: // atk28_sunball Loop0 absorb
                        ErPlay("R_ERGON_2ND_SUN_SPHERE_EXP", .5f); // ERGON_2ND_SUN_SPHERE_EXP: no file -> R_ twin (미확인)
                        break;
                    case 23: // atk_27_attackfox_0 Attack_0
                        ErPlay("R_ERGON_2ND_SUN_CLAW_S", .45f);
                        break;
                    case 24: // atk28_aura MoonAuraEnd (MOMENT MESSAGE Aura00 to the holder)
                        ErPlay("R_ERGON_2ND_SUN_SPHERE_EXP_S", local ? .6f : .35f);

                        if (local)
                        {
                            ErShowNotice(ErEventNotice(300, out int t0), t0 + 2000);
                        }

                        break;
                    case 25: // atk28_tornado Start
                        ErPlay("R_ERGON_2ND_TORNADO_LOOP_START", .35f);
                        break;
                    case 26: // atk28_tornado End
                        ErPlay("R_ERGON_2ND_TORNADO_LOOP_END", .35f); // no file -> R_ twin (미확인)
                        break;
                    case 27: // drop_object Basic / Custom_0
                        ErPlay("ERGON_2ND_TORNADO_IMPACT", local ? .6f : .35f);
                        ErPlay("R_ERGON_2ND_TORNADO_WHIRL", local ? .5f : .3f);
                        break;
                    case 30: // E33 / E34 rr(2, 3) = 2
                        ErPlay("ERGON_2ND_VO_SKILL_19_1", .8f);
                        break;
                    case 31:
                        ErPlay("ERGON_2ND_VO_SKILL_19_2", .8f);
                        break;
                }
            }

            // incoming_extreme.act [PLAY SOUND] M_ERGON_HERMIT_1PHASE at 5900 ms; before it the map's [sound] M_AMBIENT_MUSIC_01
            internal static string ErgonMusic(RaidSimulation sim)
            {
                if (sim.ErgonPhase3) return P3Music(sim); // 2026-12-12 p3: M_AMBIENT_MUSIC_03 -> E21 f1 M_ERGON_HERMIT_3PHASE (ErgonPresenter.P3.cs)
                // 2026-12-12 phase 2: E121 ON SET `SET BGM M_ERGON_HERMIT_2PHASE` (music\ergon_hermit_2phase.ogg, Tools/ImportErgonP2Art.py).
                //  Last_PhaseShift keeps the phase-1 track; 2026-12-12 PROJECT RULE (user decision): from the phase-2 arrival until E121 no music
                //  (100011751 has no [sound]; what the original plays there is 미확인).
                if (sim.ErgonGiant && sim.ErgonGiantMs >= 2200 && sim.ErgonGiantMs < 89580)
                {
                    return "ergon/bgm_ergon_hermit_2phase_effect"; // 2026-12-12 p2 giant: moon / sunobject End 2200 SET BGM M_ERGON_HERMIT_2PHASE_EFFECT_FADE .. E21
                }

                if (sim.ErgonPhase2 && sim.ErgonP2Count(ErgonP2Rules.PIncoming) != 0)
                {
                    return "ergon/bgm_ergon_hermit_2phase";
                }

                if (ErgonCinemaSilence(sim))
                {
                    return null; // 2026-12-12 PROJECT RULE (user decision): phase-2 arrival .. E121 silent (ErgonPresenter.Cinematic.cs)
                }

                if (sim.ErgonShifting || sim.ErgonPhase2)
                {
                    return "ergon/bgm_ergon_hermit_1phase";
                }

                return sim.ErgonAction == ErgonRules.ActIncoming && sim.ErgonActionSeconds < 5.9f ? "bgm_ambient_music_01" : "ergon/bgm_ergon_hermit_1phase";
            }
        }
    }
}
