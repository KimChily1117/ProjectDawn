using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-20 rounds 11 / 12 (Research/BAKAL-SKASA-IMPL-20261120.md): the dragons' original "Incoming" presentation, their sound cues,
    //  and the original music / ambience of every Bakal-route room. Reads only fields DawnRaidTransport copies (BakalDragon, Dragon*,
    //  BakalLocation, BakalSubRoom, BakalPreludeRoom, Boss, Events). No LINQ / no allocation per frame (fixed tables, cached strings).
    //
    // INCOMING (each dragon's incoming act, dumps Research/bakal-skasa-impl-20261120/r10/*-incoming*.txt):
    //  * [CINEMA SCOPE] START / END: Skasa on set / remove action (0 .. 4.18 s), Hismar frames 0 / 29 (0 .. 5.90 s), Spirazzi on set action /
    //    frame 10 (0 .. 3.22 s) -- drawn with the engine bars already used for Nabel (hud.img 54, RaidDemoApp.NabelScreenFx.cs).
    //  * [NOTICE] [SPEECH] <7::Skasa_Incoming> / <7::Bakal_HismarMeet> / <7::Sparazzi_Raid_incomming_0> with [ANI PATH] Skasa_Notice_00.ani
    //    (MachineRevolution MonsterCutscene #2, RGBA alpha 100 / 150 / 200 / 255 over 300 ms) / notice.ani (Bakal_MonsterCutscene #3 / #4),
    //    [TIME] 2000 / 1700 / 2000, [FADE OUT TIME] 500 / 400 / 700, at Skasa frame 14 (1.72 s), Hismar frame 17 (4.22 s), Spirazzi frame 3
    //    (1.48 s). The ani [IMAGE POS] is -13 -67 on an 800-wide UI canvas.
    //  * [BAKAL DIALOG MSG STYLE] [POS] 1 0 70 [RIGHT SIDE]: [TITLE] / [MSG] String 8 Bakal_SaraName + Bakal_SaraMeetSkasa (frame 0, 4.5 s) and
    //    Bakal_SaraMeetCombat (frame 29 = 4.06 s, 5.5 s); Bakal_JuvenilName + Bakal_JuvenilMeetHisma (frame 1 = 1.0 s, 3.5 s, NPC IMAGE INDEX 2);
    //    Bakal_RosaName + Bakal_RosaMeetSparazzi (frame 0, 2.0 s, NPC IMAGE INDEX 4); [SOUND TAG] voices (bakal_dragon_sounds.json). Box art:
    //    BakalRaid/UI/Bakal_Message/Bakal_Message.img #0 (box) + #1 / #2 (frame lines).
    //  * [SHAKING] power ms at the trigger frames (Dawn's screen shake, as RaidDemoApp.Anima2Low.cs A2Shake).
    //  미확인 (asked): where the engine puts the NOTICE banner and the dialog box on screen (the anchor is engine code); which portrait
    //   NPC IMAGE INDEX selects (not drawn). The banner uses UI y 170 as its anchor and the box the right edge at UI y 70 (the [POS] values).
    //   Not drawn: SCREEN EFFECT INOUT RADIAL BLUR (no engine shader here), Hismar's camera object, the SUPER DAMAGE pushes.
    public sealed partial class RaidDemoApp
    {
        struct DgNotice
        {
            public int Dragon, Frame;
            public float At, Time, Fade;
            public string Speech;
            public bool Ramp;
        }

        struct DgDialog
        {
            public int Dragon;
            public float At, Life;
            public string Title, Msg;
        }

        struct DgShake
        {
            public int Dragon, Act;
            public float At, Power, Ms;
        }
        static readonly DgNotice[] DgNotices ={
   new DgNotice{Dragon=0,Frame=2,At=1.72f,Time=2.0f,Fade=.5f,Speech="여기가 어디라고 발을 들이느냐!",Ramp=true},
   new DgNotice{Dragon=1,Frame=3,At=4.22f,Time=1.7f,Fade=.4f,Speech="나의 외침에 세상이 무릎꿇을 것이다!"},
   new DgNotice{Dragon=2,Frame=4,At=1.48f,Time=2.0f,Fade=.7f,Speech="제 발로 죽음을 찾아왔군."}};
        static readonly DgDialog[] DgDialogs ={
   new DgDialog{Dragon=0,At=0f,Life=4.5f,Title="사라 웨인",Msg="이 진동은..!\n조심하세요! 밑에서 옵니다!"},
   new DgDialog{Dragon=0,At=4.06f,Life=5.5f,Title="사라 웨인",Msg="큭… 무시무시한 한기군요. 조심하세요,\n녀석의 공격에 당하면 얼어붙고 말거예요."},
   new DgDialog{Dragon=1,At=1.0f,Life=3.5f,Title="주베닐",Msg="광룡 히스마.. 온다!"},
   new DgDialog{Dragon=2,At=0f,Life=2.0f,Title="로자 유르겐",Msg="저기 멀리있는 것은.."}};
        static readonly float[] DgScopeEnd = { 4.18f, 5.90f, 3.22f };
        // [SHAKING] power ms by action (Act: 1 incoming, 3 attack 0, 4 attack 1) and time in the action (Hismar's swing: in the SwingTail sub-action)
        static readonly DgShake[] DgShakes ={
   new DgShake
   {
       Dragon=0,
       Act=1,
       At=1.48f,
       Power=5,
       Ms=500
   },new DgShake{Dragon=0,Act=1,At=2.44f,Power=5,Ms=500},new DgShake{Dragon=0,Act=1,At=3.20f,Power=3,Ms=300},
   new DgShake
   {
       Dragon=1,
       Act=1,
       At=1.08f,
       Power=1,
       Ms=1000
   },new DgShake{Dragon=1,Act=1,At=2.48f,Power=4,Ms=1100},new DgShake{Dragon=1,Act=1,At=2.76f,Power=3,Ms=100},
   new DgShake{Dragon=1,Act=1,At=3.14f,Power=6,Ms=100},new DgShake
   {
       Dragon=1,
       Act=1,
       At=3.44f,
       Power=10,
       Ms=100
   },new DgShake{Dragon=1,Act=1,At=3.64f,Power=8,Ms=700},
   new DgShake
   {
       Dragon=1,
       Act=1,
       At=4.22f,
       Power=10,
       Ms=1300
   },new DgShake{Dragon=1,Act=3,At=1.12f,Power=7,Ms=200},new DgShake{Dragon=1,Act=4,At=1.40f,Power=3,Ms=300},
   new DgShake{Dragon=2,Act=1,At=2.00f,Power=3,Ms=400},new DgShake{Dragon=2,Act=1,At=3.22f,Power=4,Ms=500},new DgShake
   {
       Dragon=2,
       Act=1,
       At=3.74f,
       Power=10,
       Ms=200
   },
   new DgShake
   {
       Dragon=2,
       Act=1,
       At=4.74f,
       Power=10,
       Ms=500
   },new DgShake{Dragon=2,Act=3,At=1.52f,Power=6,Ms=300},new DgShake{Dragon=2,Act=4,At=1.46f,Power=6,Ms=400},
   // 2026-12-09 restore round 4 (Spirazzi phase 2 acts' [SHAKING]): ShiftTo2Phase frame 5 (600) 5 200, frame 8 (1440) 8 300, NEXT BEHAVIOR 6 (3480) 8 500;
   //  0_Left frame 3 / 1_Right frame 6 (2000) 6 300, 2_Double frame 4 (2000) 6 400, 4_Pressure CHECK TIME 2000 5 500, TailPut_Start frame 5 (720) 7 200,
   //  TailPut_Loop ON SET ACTION 3 5000
   new DgShake{Dragon=2,Act=RaidSimulation.DragonActPhaseShift,At=.6f,Power=5,Ms=200},new DgShake{Dragon=2,Act=RaidSimulation.DragonActPhaseShift,At=1.44f,Power=8,Ms=300},
   new DgShake{Dragon=2,Act=RaidSimulation.DragonActPhaseShift,At=3.48f,Power=8,Ms=500},new DgShake{Dragon=2,Act=RaidSimulation.DragonActSpzLeft,At=2f,Power=6,Ms=300},
   new DgShake{Dragon=2,Act=RaidSimulation.DragonActSpzRight,At=2f,Power=6,Ms=300},new DgShake{Dragon=2,Act=RaidSimulation.DragonActSpzDouble,At=2f,Power=6,Ms=400},
   new DgShake{Dragon=2,Act=RaidSimulation.DragonActSpzPress2,At=2f,Power=5,Ms=500},new DgShake{Dragon=2,Act=RaidSimulation.DragonActSpzTailPut,At=.72f,Power=7,Ms=200},
   new DgShake{Dragon=2,Act=RaidSimulation.DragonActSpzTailPut,At=.74f,Power=3,Ms=5000}};
        // 2026-12-09 restore round 4: ShiftTo2Phase frame 0 NOTICE <7::Sparazzi_Raid_Shift_phase> (notice.ani = MonsterCutscene #4, TIME 2000, FADE OUT 700)
        static readonly DgNotice SpirazziShiftNotice = new DgNotice { Dragon = 2, Frame = 4, At = 0f, Time = 2.0f, Fade = .7f, Speech = SpirazziPhase2Rules.ShiftNotice };
        // 2026-12-09 fix (live capture: every dragon showed the Spirazzi line): DragonActPhaseShift is shared by the three dragons, so the notice is
        //  per dragon -- Skasa Change_Phase_Jump frame 0 NOTICE <7::Skasa_Change_Phase> 2000 ms; Hismar PhaseShiftReady frame 6 (1000 ms) NOTICE
        //  <7::Bakal_HismarPhaseShift> (strings: Research/ui-layer-20261206/raw/strings/7.txt, r10/dragon-strings.txt). Portrait frame / fade as each
        //  dragon's incoming notice (PROJECT RULE: the shift acts' own notice.ani fade values are not read for Skasa / Hismar, 미확인).
        static readonly DgNotice[] DragonShiftNotices =
        {
            new DgNotice { Dragon = 0, Frame = 2, At = 0f, Time = 2.0f, Fade = .5f, Speech = "네 녀석들과 놀아주는 건 여기 까지다!" },
            new DgNotice { Dragon = 1, Frame = 3, At = 1.0f, Time = 1.7f, Fade = .4f, Speech = "하찮은 녀석들이 발악을 하는구나!" },
            SpirazziShiftNotice
        };
        int dgShakeKey = -1, dgIncomingEntry = -2;
        long dgShakeDone;

        // called from DrawBakalRouteNotices (the HUD pass)
        void DrawDragonIncoming()
        {
            if (sim == null || !sim.InDragonBossRoom)
            {
                return;
            }

            int d = Mathf.Clamp(sim.BakalDragon, 0, 2), a = sim.DragonAction;
            float t = SkasaAge;
            // shakes: once per (action start, entry)
            int key = sim.DragonActionTick * 8 + a;

            if (key != dgShakeKey)
            {
                dgShakeKey = key;
                dgShakeDone = 0;
            }

            float shakeT = a == RaidSimulation.DragonActAttack0 && d == DragonRules.Hismar
                ? (sim.DragonSub == 1 || sim.DragonSub == 3 ? DragonSubAge : -1)
                : t;

            for (int i = 0; i < DgShakes.Length; i++)
            {
                var s = DgShakes[i];

                if (s.Dragon != d || s.Act != a || (dgShakeDone & (1L << i)) != 0 || shakeT < s.At || shakeT > s.At + .5f)
                {
                    continue;
                }

                if (Event.current.type != EventType.Repaint)
                {
                    continue;
                }

                dgShakeDone |= 1L << i;
                bool running = Time.unscaledTime < dawnShakeUntil;
                float until = Time.unscaledTime + s.Ms / 1000f;
                dawnShakePower = running ? Mathf.Max(s.Power, dawnShakePower) : s.Power;
                dawnShakeUntil = running ? Mathf.Max(until, dawnShakeUntil) : until;
            }

            if (a == RaidSimulation.DragonActIncoming)
            {
                dgIncomingEntry = sim.DragonEntryTick; // this entry played the incoming
            }

            if (a == RaidSimulation.DragonActPhaseShift)
            {
                // 2026-12-09 restore round 4: ShiftTo2Phase CINEMA SCOPE START frame 0 .. END frame 21 (4600) + the NOTICE
                NabelCinemaScope(t, 0, SpirazziPhase2Rules.ScopeEndMs / 1000f);
                var shiftNotice = DragonShiftNotices[Mathf.Clamp(sim.BakalDragon, 0, 2)];
                DrawDragonNotice(shiftNotice, t - shiftNotice.At);
                return;
            }

            float since = (PresentationVisualTick - sim.DragonEntryTick) / 60f; // the incoming started at the room entry
            if (a != RaidSimulation.DragonActIncoming
                && !(dgIncomingEntry == sim.DragonEntryTick
                    && sim.DragonEntryTick >= 0
                    && since < 10.5f
                    && a != RaidSimulation.DragonActLast))
            {
                return;
            }

            if (a == RaidSimulation.DragonActIncoming)
            {
                NabelCinemaScope(t, 0, DgScopeEnd[d]);
            }
            else
            {
                NabelCinemaScope(since, 0, DgScopeEnd[d]); // the closing bars after the hand-over
            }

            for (int i = 0; i < DgNotices.Length; i++)
            {
                var n = DgNotices[i];

                if (n.Dragon == d)
                {
                    DrawDragonNotice(n, since - n.At);
                }
            }

            for (int i = 0; i < DgDialogs.Length; i++)
            {
                var g = DgDialogs[i];

                if (g.Dragon == d)
                {
                    DrawDragonDialog(g, since - g.At);
                }
            }
        }

        void DrawDragonNotice(DgNotice n, float age)
        {
            if (age < 0 || age > n.Time + n.Fade)
            {
                return;
            }

            float alpha = age > n.Time ? 1f - (age - n.Time) / n.Fade : 1f;

            if (n.Ramp)
            {
                alpha *= age < .1f
                    ? 100 / 255f
                    : age < .2f ? 150 / 255f : age < .3f ? 200 / 255f : 1f; // skasa_notice_00.ani frames 0..2 RGBA alpha
            }

            const float k = 1280f / 1067f;
            var at = DnfUi(-13, 170 - 67);
            BkbPart("dg_cut", n.Frame, at, k, new Color(1, 1, 1, alpha));
            var c = DnfUi(400, 170);
            Label(new Rect(c.x - 400, c.y - 14, 800, 28), n.Speech, 20, new Color(1, 1, 1, alpha), true, TextAnchor.MiddleCenter);
        }

        void DrawDragonDialog(DgDialog g, float age)
        {
            if (age < 0 || age > g.Life)
            {
                return;
            }

            float alpha = Mathf.Clamp01(age / .2f) * Mathf.Clamp01((g.Life - age) / .3f);
            const float k = 1280f / 1067f;
            var at = DnfUi(800 - 380, 70);
            var tint = new Color(1, 1, 1, alpha);
            BkbPart("dg_msg", 0, at, k, tint);
            BkbPart("dg_msg", 1, at, k, tint);
            BkbPart("dg_msg", 2, at, k, tint);
            Label(new Rect(at.x + 16, at.y + 4, 380 * k - 32, 18), g.Title, 13, new Color(1, .86f, .55f, alpha), true);
            Label(new Rect(at.x + 16, at.y + 20, 380 * k - 32, 48), g.Msg, 12, new Color(1, 1, 1, alpha), false);
        }

        // ---------------- sound cues (Tools/ImportBakalDragonAudio.py -> Resources/Sound/bakal_dragon_sounds.json) ----------------
        [System.Serializable]
        class DgCue
        {
            public int dragon;
            public string act;
            public int ms;
            public string tag;
        }

        [System.Serializable]
        class DgTag
        {
            public string tag;
            public string[] names;
            public float[] probs;
        }

        [System.Serializable]
        class DgCueDoc
        {
            public DgCue[] cues;
            public DgTag[] tagList;
        }
        DgCue[] dgCues;
        Dictionary<string, List<KeyValuePair<string, float>>> dgTags;
        bool dgCuesLoaded;

        void LoadDragonCues()
        {
            if (dgCuesLoaded)
            {
                return;
            }

            dgCuesLoaded = true;
            var t = Resources.Load<TextAsset>("Sound/bakal_dragon_sounds");

            if (t == null)
            {
                return;
            }

            var doc = JsonUtility.FromJson<DgCueDoc>(t.text);
            dgCues = doc.cues;
            dgTags = new Dictionary<string, List<KeyValuePair<string, float>>>();
            var tagLists = new List<DgTag>();

            if (doc.tagList != null)
            {
                tagLists.AddRange(doc.tagList);
            }

            // 2026-12-12 sound audit: the dragon actions without a body pose (Tools/ImportBakalBodySounds.py, BakalPresenter.Sound.cs DragonCueActSa)
            var audit = Resources.Load<TextAsset>("Sound/bakal_dragon_sounds_audit");

            if (audit != null)
            {
                var more = JsonUtility.FromJson<DgCueDoc>(audit.text);

                if (more.cues != null)
                {
                    var all = new List<DgCue>(dgCues ?? new DgCue[0]);
                    all.AddRange(more.cues);
                    dgCues = all.ToArray();
                }

                if (more.tagList != null)
                {
                    tagLists.AddRange(more.tagList);
                }
            }

            {
                foreach (var g in tagLists)
                {
                    var list = new List<KeyValuePair<string, float>>();

                    for (int i = 0; i < g.names.Length && i < g.probs.Length; i++)
                    {
                        list.Add(new KeyValuePair<string, float>(g.names[i] ?? "", g.probs[i]));
                    }

                    dgTags[g.tag] = list;
                }
            }

            if (dgCues != null)
            {
                var unique = streamActive ? new HashSet<string>() : null;
                foreach (var c in dgCues)
                {
                    List<KeyValuePair<string, float>> l;

                    if (dgTags.TryGetValue(c.tag, out l))
                    {
                        foreach (var kv in l)
                        {
                            if (kv.Key.Length > 0)
                            {
                                if (unique != null)
                                {
                                    if (unique.Add(kv.Key)) dragonCueQueue.Enqueue(kv.Key);
                                    continue;
                                }
                                var clip = audioManager.LoadSound(kv.Key);

                                if (clip != null)
                                {
                                    clip.LoadAudioData();
                                }
                            }
                        }
                    }
                }
            }
            if (dragonCueQueue.Count > 0) Debug.Log("[DRAGON_WARM] queued=" + dragonCueQueue.Count);
        }

        string DgPick(string tag)
        {
            List<KeyValuePair<string, float>> l;

            if (dgTags == null || !dgTags.TryGetValue(tag, out l) || l.Count == 0)
            {
                return null;
            }

            float r = (float)soundRandom.NextDouble() * 100f, acc = 0;

            foreach (var kv in l)
            {
                acc += kv.Value;

                if (r < acc)
                {
                    return kv.Key.Length > 0 ? kv.Key : null;
                }
            } // the rest of 100 % = silence
            return null;
        }
        int dgCueKey = int.MinValue;

        // called from UpdateSounds: schedules the cues of the action that just started (Hismar's SwingTail by its sub-action)
        // PROJECT RULE: stage non-musical cue assets before the party reaches
        // the dragon room. Keep cue selection, timing and actual playback untouched.
        readonly Queue<string> dragonCueQueue = new Queue<string>();
        float nextDragonCueWarm;
        void UpdateDragonCues()
        {
            if (streamActive && inGame && sim != null && sim.IsBakalContent && audioManager != null)
            {
                LoadDragonCues();
                if (dragonCueQueue.Count > 0 && Time.unscaledTime >= nextDragonCueWarm && Time.unscaledDeltaTime < .025f)
                {
                    nextDragonCueWarm = Time.unscaledTime + .075f;
                    var clip = audioManager.LoadSound(dragonCueQueue.Dequeue());
                    if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                    if (dragonCueQueue.Count == 0) Debug.Log("[DRAGON_WARM] ready tick=" + sim.TickIndex);
                }
            }
            if (inGame)
            {
                BakalView.UpdateBakalAccelSound(); // round 19 공략 가속 start sound (RaidDemoApp.BakalRound19.cs)
            }

            BakalView.UpdateGimmick22Sounds(); // round 22 SwampSock draw loop (starts / stops itself)
            BakalView.UpdateHismarRcSounds(); // round 22 Hismar RoarCenter roar loop + kill-stone drops (RaidDemoApp.BakalRound22Hismar.cs)
            BakalView.UpdateHismarR23Sounds(); // round 23 stone-area drops + the Roar hint voice (RaidDemoApp.BakalRound23Hismar.cs)
            BakalView.UpdateSkasaRestoreSounds(); // 2026-12-09 restore round 1 object sounds (BakalPresenter.SkasaRestore.cs)
            BakalView.UpdateHismarRestoreSounds(); // 2026-12-09 restore round 2 Rush start / impacts, wing wind (BakalPresenter.HismarRestore.cs)
            BakalView.UpdateSpirazziRestoreSounds(); // 2026-12-09 restore round 3 cloud smog, bombs, drops, splashes (BakalPresenter.SpirazziRestore.cs)
            BakalView.UpdatePoseSounds(); // 2026-12-12 sound audit: original body-clip frame sounds, Bakal + dragon base actions (BakalPresenter.Sound.cs)
            if (sim == null || !inGame || !sim.InDragonBossRoom || sim.Mode != EncounterMode.Fighting)
            {
                dgCueKey = int.MinValue;
                return;
            }

            LoadDragonCues();

            if (dgCues == null)
            {
                return;
            }

            BakalView.UpdateGimmick21Sounds(); // round 21 object sounds
            int d = sim.BakalDragon, a = sim.DragonAction;
            string act = null;
            int startTick = sim.DragonActionTick;

            if (a == RaidSimulation.DragonActIncoming)
            {
                act = "incoming";
            }
            else if (a == RaidSimulation.DragonActLast)
            {
                act = "last";
            }
            else if (a == RaidSimulation.DragonActDive)
            {
                act = "dive";
            }
            else if (a == RaidSimulation.DragonActEmerge)
            {
                act = "emerge"; // round 19 Skasa DiveAttack
            }
            else if (a == RaidSimulation.DragonActGimmick)
            {
                if (d == DragonRules.Spirazzi)
                {
                    act = "breath";
                }
                else if (d == DragonRules.Hismar)
                {
                    int sb = sim.DragonSub;
                    act = sb == 0
                        ? "ko_ready"
                        : sb == 2 ? "ko_start" : sb == 3 ? "ko_move" : sb == 4 ? "ko_end" : sb == 5 ? "ko_fail" : null;
                    startTick = sim.DragonSubTick;
                }
            } // round 20
            else if (a == RaidSimulation.DragonActAttack0)
            {
                act = d == DragonRules.Hismar
                    ? (sim.DragonSub == 0 || sim.DragonSub == 2 ? "ready" : "swing")
                    : d == DragonRules.Spirazzi ? "att0" : null;
            }
            else if (a == RaidSimulation.DragonActAttack1)
            {
                act = d == DragonRules.Hismar ? "chomp" : d == DragonRules.Spirazzi ? "att2" : null;
            }

            if (d == DragonRules.Hismar && a == RaidSimulation.DragonActAttack0)
            {
                startTick = sim.DragonSubTick;
            }

            if (act == null)
            {
                act = BakalView.DragonCueAct21(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // round 21 (RaidDemoApp.BakalRound21.cs)
            if (act == null)
            {
                act = BakalView.DragonCueAct22(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // round 22 (RaidDemoApp.BakalRound22.cs)
            if (act == null)
            {
                act = BakalView.DragonCueActRc(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // round 22 Hismar RoarCenter (RaidDemoApp.BakalRound22Hismar.cs)
            if (act == null)
            {
                act = BakalView.DragonCueActR23(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // round 23 Hismar Roar (RaidDemoApp.BakalRound23Hismar.cs)
            if (act == null)
            {
                act = BakalView.DragonCueActSr(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // 2026-12-09 restore round 1 Skasa Breath / Roar / IceBoom / BreathExp (BakalPresenter.SkasaRestore.cs)
            if (act == null)
            {
                act = BakalView.DragonCueActHr(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // 2026-12-09 restore round 2 Hismar Slash / JumpAttack / WhipTail / WingAttack / Rush / FlyRush (BakalPresenter.HismarRestore.cs)
            if (act == null)
            {
                act = BakalView.DragonCueActSpr(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // 2026-12-09 restore round 3 Spirazzi PoisonBreath / ChaseDrop / PoisonRain / JumpDown (BakalPresenter.SpirazziRestore.cs)
            if (act == null)
            {
                act = BakalView.DragonCueActSp2(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // 2026-12-09 restore round 4 Spirazzi ShiftTo2Phase / phase-2 attacks (BakalPresenter.SpirazziPhase2.cs)
            if (act == null)
            {
                act = BakalView.DragonCueActSa(d, a);

                if (act != null)
                {
                    startTick = sim.DragonSubTick;
                }
            } // 2026-12-12 sound audit: Skasa Wing / Move / mains / weather / maze / phase shift / groggy, Hismar phase 2 / RoarShoot, Spirazzi main etc. (BakalPresenter.Sound.cs)
            int key = act == null ? -1 : (startTick * 8 + d) * 8 + a;

            if (key == dgCueKey)
            {
                return;
            }

            dgCueKey = key;

            if (act == null)
            {
                return;
            }

            float age = (sim.TickIndex - startTick) / 60f;

            foreach (var c in dgCues)
            {
                if (c.dragon != d || c.act != act)
                {
                    continue;
                }

                float delay = c.ms / 1000f - age;

                if (delay < -.15f)
                {
                    continue;
                }

                var name = DgPick(c.tag);
                Debug.Log("[DRAGON_SOUND] act dragon=" + d + " act=" + act + " ms=" + c.ms + " tag=" + c.tag + " file=" + (name ?? "silent"));

                if (name != null)
                {
                    Schedule(name, delay, .75f);
                }
            }
        }

        // Hismar's ground crash (SmallGroundCrash_00.ani frame 0 R_HISMAR_GROUND_EXP)
        void DragonEventSound(CombatEvent ev)
        {
            if (ev.Kind != "HismarCrash" && ev.Kind != "HismarKnockOutCatch" || ev.Age > .1f)
            {
                return;
            }

            LoadDragonCues();

            if (dgCues == null)
            {
                return;
            }

            string want = ev.Kind == "HismarCrash" ? "crash" : "ko_catch"; // round 20: + the KnockOut catch (HISMAR_RUSH_GRAB)
            foreach (var c in dgCues)
            {
                if (c.dragon == 1 && c.act == want)
                {
                    var name = DgPick(c.tag);

                    if (name != null)
                    {
                        PlaySound(name, .7f);
                    }
                }
            }
        }

        // ---------------- room music + ambience (map [sound] tags) ----------------
        //  camp1 M_BAKAL_BASECAMP / AMB_BASECAMP_01; kings road 497..500 M_BAKAL_READY / AMB_LIMITED_AREA_01; Skasa 445 M_BAKAL_READY, 439 / 440
        //  M_BAKAL_ICE_DRAGON (AMB_ICE_AREA_02); Hismar 459 M_BAKAL_READY, 456 M_BAKAL_VIOLENT_DRAGON (AMB_VIOLENT_AREA_02); Spirazzi 446
        //  M_BAKAL_DEATH_DRAGON_AREA (AMB_DEATH_AREA_01), 451 M_BAKAL_DEATH_DRAGON (AMB_DEATH_AREA_02). Bakal's rooms have no music tag (the
        //  dragon-king tracks come from the Bakal script, as before) and AMB_CASTLE_01 (430..438) / AMB_CASTLE_OUTSIDE_FIRE (931, 759..767).
        //  Transition: the same tag keeps playing across a room change (the road, 445 -> 439); a new tag starts when the new room is shown.
        string BakalRouteMusic()
        {
            if (sim.InBakalCamp)
            {
                return "bgm_bakal_basecamp";
            }

            if (sim.BakalLocation == BakalRouteRules.LocRoad)
            {
                return "bgm_bakal_ready";
            }

            if (sim.InDragon)
            {
                int d = sim.BakalDragon, room = sim.BakalSubRoom;

                if (d == DragonRules.Skasa)
                {
                    return room == 0 ? "bgm_bakal_ready" : "bgm_bakal_ice_dragon";
                }

                if (d == DragonRules.Hismar)
                {
                    return room == 0 ? "bgm_bakal_ready" : "bgm_bakal_violent_dragon";
                }

                return room == 0 ? "bgm_bakal_death_dragon_area" : "bgm_bakal_death_dragon";
            }

            return sim.PhaseTwoBattlefieldActive ? "bgm_bakal_dragon_king_2phase" : "bgm_bakal_dragon_king_1phase";
        }

        string BakalRouteAmbient()
        {
            if (sim.InBakalCamp)
            {
                return "amb_basecamp_01";
            }

            if (sim.BakalLocation == BakalRouteRules.LocRoad)
            {
                return "amb_limited_area_01";
            }

            if (sim.InDragon)
            {
                int d = sim.BakalDragon;
                return d == DragonRules.Skasa
                    ? "amb_ice_area_02"
                    : d == DragonRules.Hismar ? "amb_violent_area_02" : sim.BakalSubRoom == 0 ? "amb_death_area_01" : "amb_death_area_02";
            }

            return sim.PhaseTwoBattlefieldActive || sim.PhaseTransitionActive ? "amb_castle_outside_fire" : "amb_castle_01";
        }
        AudioSource ambSource;
        string ambName;

        void UpdateBakalAmbient()
        {
            if (ambSource == null)
            {
                if (audioManager == null)
                {
                    return;
                }

                ambSource = audioManager.CreateSource();
                ambSource.playOnAwake = false;
                ambSource.loop = true;
                ambSource.volume = .22f;
            }

            string wanted = !inGame
                || sim == null
                || sim.IsNabel
                || sim.Mode != EncounterMode.Fighting
                || !sim.BakalRouteEnabled
                || sim.BakalTravelBusy
                ? null
                : BakalRouteAmbient();

            if (wanted == ambName)
            {
                return;
            }

            ambName = wanted;
            ambSource.Stop();

            if (wanted == null)
            {
                return;
            }

            var clip = audioManager.LoadSound(wanted);

            if (clip == null)
            {
                return;
            }

            ambSource.clip = clip;
            ambSource.Play();
            Debug.Log("[BAKAL_AMB_START] track=" + wanted + " tick=" + sim.TickIndex);
        }
    }
}
