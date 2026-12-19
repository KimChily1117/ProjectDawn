using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 rounds 8 / 9 (user: 공지 문구는 영상에서 읽어 원본 배너에): the boss NOTICE banners whose [SPEECH] string ids do not resolve
    //  ("None" / UNKNOWN 0x…). The TEXT is read from the reference video y5wM7MB6TSA (영상 문구, Research/NABEL-P1-WEATHER-ICE-PORTAL-20261121.md
    //  8차 AE / 9차 AJ tables); everything else is data: [ANI PATH] …/MonsterCutscene_*.ani -> ArtificialGodRaid/UI/MonsterCutscene/MonsterCutscene.img
    //  frame 0 Nabel (nabel_1phase MonsterCutscene_01, IMAGE EX 0 0), 2 Eldir (theprototype MonsterCutscene_0_00 / engravedeldirh MonsterCutscene_01),
    //  3 the prototype (theprototype MonsterCutscene_00 / _1_00), 5 Anima phase 2 (IMAGE EX 0 5) -- Tools/ImportNoticeBanners.py -> wx_notice_banner;
    //  [TIME], [FADE OUT TIME], [OFFSET] y, [RGB], [DELETE ALL MESSAGE] (the newest notice replaces the shown one), the trigger frames.
    //  Slide anis (Nabel / Anima / engravedeldirh _01): IMAGE POS x 500 -> 10 (Anima 0) -> -10 -> -12 at 0 / 200 / 700 / 900 ms, INTERPOLATION.
    //  Prototype anis (_0_00, _00, _1_00): IMAGE POS 0, RGBA alpha 0 -> 255 over the first 200 ms (INTERPOLATION).
    //  PROJECT INTERPRETATION (프로젝트 해석, measured on the video, not in the data): the banner is drawn opaque for the whole TIME and fades
    //   over FADE OUT TIME (the slide ani's own RGBA 0 / 128 LINEARDODGE flash and MonsterCutscene_00's ALS glitch layers are not drawn);
    //   screen space = the video's UI canvas 1385 x 779 (1 UI px = 1.386 px at 1080p), text centre y = 297.5 + OFFSET y, banner top = text
    //   centre - 76, centred on the screen.
    //  Display only: reads NabelP1Wx (live display list), sim.Events (Anima2* / ProtoFzNotice / ProtoTcNotice, kept 1.6 s) and the phase
    //  transition clock. No allocation per frame.
    public sealed partial class RaidDemoApp
    {
        struct MnDef
        {
            public int Img;
            public bool Slide;
            public float PosX1, Time, Fade;
            public int OffY;
            public bool Red;
            public string Text;
            public bool NoFadeIn;
            public int PosY;
        } // 2026-12-07 PosY = IMAGE POS y - (-70), NoFadeIn = one opaque frame (nabel_2phase Notice.ani)
        const int MnSm1A4 = 0,
            MnSm1E1 = 1,
            MnSm1E77 = 2,
            MnSm1E79Ok = 3,
            MnSm2N1 = 4,
            MnSm2N2 = 5,
            MnSm2Ok = 6,
            MnA2Incoming = 7,
            MnA2Survive = 8,
            MnA2Find = 9,
         MnA2Sub = 10,
            MnA2FindOk = 11,
            MnA2Defense = 12,
            MnA2Star = 13,
            MnA2Tri1 = 14,
            MnA2Tri2 = 15,
            MnA2Kick = 16,
         MnPfzPre = 17,
            MnPfzStart = 18,
            MnPfzFail0 = 19,
            MnPfzOk = 20,
            MnPtcLast2 = 21,
            MnPtcGroggy = 22,
            MnPInc0 = 23,
            MnPInc28 = 24,
            MnEldirLast = 25,
            MnH1N1 = 26,
            MnH1N2 = 27,
            MnH1Ok = 28,
            MnH2N1 = 29,
            MnH2Ok = 30,
            MnW1N1 = 31,
            MnW2N1 = 32,
            MnW2N2 = 33,
            MnW2Ok = 34,
            MnPMsg1 = 35,
            MnN2s21 = 36,
            MnN2s22 = 37,
            MnN2s41 = 38,
            MnN2s42 = 39;

        static MnDef Mn(int img, bool slide, float x1, float time, float fade, int off, bool red, string text) => new MnDef
        {
            Img = img,
            Slide = slide,
            PosX1 = x1,
            Time = time,
            Fade = fade,
            OffY = off,
            Red = red,
            Text = text
        };
        static readonly MnDef[] MnDefs ={
   // Nabel phase 1 (nabel_1phase action dumps Research/nabel-p1-20261121/p1-attack-dump.txt / p1-etc-dump.txt)
   Mn(0,true,10,3.5f,.5f,50,false,"추위는 반응을 느려지게 만들죠"),          // attack_4 f0 Notice (혹한의 회랑) 28:32
   Mn(0,true,10,4f,.5f,50,false,"방심했다간 금새 휘말릴 거에요"),            // etc_1 f0 Notice 28:34
   Mn(0,true,10,4f,.5f,50,false,"저항할 수록 힘겨워질 거에요"),              // etc_77 f0 Notice 28:52 / 29:08
   Mn(0,true,10,4f,.5f,50,false,"당신을 지지해줄 것을 찾아냈군요"),          // etc_79 f10 NoticeSuccess 29:11
   Mn(0,true,10,3f,1f,-20,false,"거센 바람이 당신의 뒤를 쫓을 거에요"),      // attack_7 f0 Notice1 (서리 태풍) 29:39
   Mn(0,true,10,3f,1f,-20,false,"어디로 향해야할지 알 것 같나요?"),         // attack_7 f31 Notice2 29:43 (first word half hidden by the video's caption)
   Mn(0,true,10,3f,1f,-20,false,"흔들릴지언정 부러지진 않는군요"),           // etc_7 f0 NoticeSuccess 30:41
   // Anima phase 2 (Research/anima-original-code-20261107/anima-decoded 2phase acts; mapping approved by the user 2026-11-21)
   Mn(5,true,0,4f,1f,50,false,"이번에는 어쩌면..."),                        // incoming_0 ON SET ACTION (VO MEET_02) 25:11
   Mn(5,true,0,4f,1f,50,false,"내 타겟에 손대지 마."),                      // cube_big_survive_0 ON SET ACTION (16_1) 25:46
   Mn(5,true,0,4f,1f,50,false,"아직도 '희망'이 있다고 믿어?"),              // find_cube_0 f3 TELEPORT (21_1) 26:12
   Mn(5,true,0,4f,1f,50,false,"그 희망과 같이 사라지게 해줄게."),           // engravedanima_sub attack_0_1 f1 (21_2) 26:15
   Mn(5,true,0,4f,1f,50,false,"...우쭐대지마. 잠깐 미뤄진 것 뿐이야."),     // find_cube_2 f3 CASTING_VOICE (21_4) 26:52
   Mn(5,true,0,4f,1f,50,false,"이것도 막아낼 수 있으려나?"),                // cube_defense_0 first NOTICE (22_1) 25:13
   Mn(5,true,0,4f,1f,50,false,"도저히 말이 안 통하네."),                    // screen_star_0 (15_1) 25:55 -- pattern not built: no trigger yet
   Mn(5,true,0,4f,1f,50,false,"우리에게 진정한 의미의 가족은 없어."),       // screen_triangle (17_1) 26:55 -- pattern not built
   Mn(5,true,0,4f,1f,50,false,"이용하는 쪽과 이용 당하는 쪽뿐."),           // screen_triangle second line 26:58 -- pattern not built
   Mn(
       5,
       true,
       0,
       4f,
       1f,
       50,
       false,
       "두번은 통하지 않을거야"),                    // custom/kick ON SET ACTION SETTING (VO DIE_01_2) 27:17 (end of the phase)
   // the prototype (Research/prototype-ai-20261115/FRENZY-SPEC.md, TOWER-CALLING-SPEC.md, action/*.act.txt)
   Mn(2,false,0,3f,1f,50,false,"아직 완전한 기술이 아니어서... 쓰지 않으려 했지만..."), // Frenzy_Start_Pre f0 (0x5a5dfa5, _0_00) 20:23
   Mn(3,false,0,3f,1f,50,true,"최종 전투 모드, 가동"),                      // Frenzy_Start_1 f10 2160 ms (0x5a5decd red, _00) 20:26
   Mn(3,false,0,3f,1f,50,true,"순순히 돌아갈 순 없을 거에요."),             // Frenzy_Last_Fail_0 f25 1360 ms (0x5a5d25b red, _00) 20:56
   Mn(
       2,
       false,
       0,
       1f,
       .2f,
       50,
       true,
       "...!"),                                     // Frenzy_Last_Success f0 (0x36dfe27 red, _0_00, 1000 / 200) 20:59
   Mn(3,false,0,3f,1f,50,true,"과학자의 실험실에 침입한 대가를 치르게 해드리죠."), // Tower_Attack_Last_2 f0 (0x5a62fed red, _00) 21:40
   Mn(2,false,0,1f,.2f,50,true,"...!"),                                     // Tower_Attack_Last_Groggy f13 680 ms (0x36dfe27) 21:45
   Mn(2,false,0,3f,1f,50,false,"설마 이것까지 꺼내게 만들 줄은..."),        // theprototype incomming f0 (0x5a5e57b, _0_00, VO MEET_01) 19:56
   Mn(3,false,0,3f,1f,50,false,"메인 시스템 전투 모드 기동"),               // incomming f28 (0x5a5e5ed, _1_00, VO OP_MEET_01_2) 20:01
   Mn(2,true,10,3.5f,.5f,0,false,"대단하군요. 아니마도 처음부터 이 정도까진..."), // engravedeldirh last.act f0 Normal_Clear (DIE_01, no OFFSET) 19:51
   // round 10: 작열 1 (HEAT_PATTERN_2, Research/nabel-p1-20261121/SPEC-HEAT-1.md section 0)
   Mn(0,true,10,3f,1f,-20,false,"밀려나서 도착한 곳에"),                     // attack_11 f0 Notice (3000 / 1000, OFFSET 0 -20), video 30:46..31:30
   Mn(0,true,10,3f,1f,-20,false,"낙원이 있을 수 없다고 했어요"),             // attack_11 f9 (1900 ms) Notice2
   Mn(
       0,
       true,
       10,
       3f,
       1f,
       -20,
       false,
       "헤쳐나갈 길을 찾았나요?"),                  // etc_81 f0 NoticeSuccess (etc_36 NoticeFail / NoticeFail2: no video line)
   // round 11: 작열 2 (HEAT_PATTERN_1, SPEC-HEAT-2.md)
   Mn(0,true,10,3f,1f,-20,false,"감정은 날씨를 움직이죠"),                  // attack_19 f0 Notice (MonsterCutscene_01, 3000 / 1000, OFFSET 0 -20)
   // round 12: etc_62 f0 SuccessNotice (any bluebarrier left; MonsterCutscene_01, 3000 / 1000, OFFSET 0 -20). 영상 문구: y5wM7MB6TSA 33:44.5..33:46.5
   //  and 1IS47DG3Rcg 29:40..29:41 (both runs kept barriers). FailNotice: neither video shows a failed run -> not drawn (asked).
   Mn(0,true,10,3f,1f,-20,false,"당신은 그걸 조절할 수 있나요?"),
   // round 13 (SPEC-WATER-1 / -2). 영상 문구 (y5wM7MB6TSA): attack_20 f0 Notice (전류 폭우, MonsterCutscene_01, 4000 / 500, OFFSET 0 -20) 34:48..34:51
   Mn(0,true,10,4f,.5f,-20,false,"상승하는 기류를 만들어보죠"),
   // 영상 문구: attack_26 f0 Notice (내려치는 빛, 2000 / 1000) 34:08..34:10, f22 (2640 ms) Notice2 (3000 / 1000) 34:11..34:13
   Mn(0,true,10,2f,1f,-20,false,"서둘러 움직이지 않으면"),
   Mn(0,true,10,3f,1f,-20,false,"머물 수 있는 곳이 점점 줄어들거예요"),
   // 영상 문구: etc_57 f20 NoticeSuccess (electric shoots >= 2; 2000 / 1000) 34:31..34:32 (the guide's run made 2 orbs). etc_57 Notice (fail),
   //  etc_41 Notice1 / Notice2, etc_42 Notice: not assigned (34:48 / 35:27 line "당신은... 어째서 쓰러지지 않는 거죠?" seen once, owner unknown -> asked)
   Mn(0,true,10,2f,1f,-20,false,"마치 알고 있다는 듯이 움직이는군요"),
   // 2026-12-07 the [SPEECH] strings themselves (<7::id> = Research/ui-layer-20261206/raw/strings/7.txt), not video text:
   // theprototype Incomming_Repeat.act frame 3 (2100 ms) NOTICE <7::Prototype_Msg_1> (7.txt line 18787), MonsterCutscene_1_00.ani (img 3, IMAGE POS 0,
   //  200 ms alpha fade-in), TIME 3000, FADE OUT 1000, OFFSET 0 50, RGB 255 255 255
   Mn(3,false,0,3f,1f,50,false,"프로토타입 인스톨 완료"),
   // nabel_2phase incoming_second.act (o:incoming_random_value rr(1,2)): frame 0 / frame 1 (1500 ms) NOTICEs, ANI PATH ../Notice/Notice.ani =
   //  MonsterCutscene.img frame 1, IMAGE POS 18 -67, one frame (no fade-in); TIME 2000 / 3000, FADE OUT 1000, OFFSET 0 50, white (7.txt 18854-18859)
   new MnDef
   {
       Img=1,
       PosX1=18,
       Time=2f,
       Fade=1f,
       OffY=50,
       Text="아젤리아..",
       NoFadeIn=true,
       PosY=3
   },                       // <7::Nabel_Incoming_Second_2_1>, VO NABEL_2ND_VO_SKILL_11_5
   new MnDef
   {
       Img=1,
       PosX1=18,
       Time=3f,
       Fade=1f,
       OffY=50,
       Text="미안해요, 난 어쩔 수 없었어요...",
       NoFadeIn=true,
       PosY=3
   },  // <7::Nabel_Incoming_Second_2_2>, VO _11_6
   new MnDef
   {
       Img=1,
       PosX1=18,
       Time=2f,
       Fade=1f,
       OffY=50,
       Text="모리..",
       NoFadeIn=true,
       PosY=3
   },                           // <7::Nabel_Incoming_Second_4_1>, VO _11_9
   new MnDef
   {
       Img=1,
       PosX1=18,
       Time=3f,
       Fade=1f,
       OffY=50,
       Text="당신을 떠올릴 때마다 혼란스러워요.",
       NoFadeIn=true,
       PosY=3
   }}; // <7::Nabel_Incoming_Second_4_2>, VO _11_11
        const int MnFindNoticeMs = 460;     // Attack_10_0.ani DELAY 180 + 160 + 120 = frame 3
        const int MnFindOkNoticeMs = 600;   // Attack_10_2.ani 3 x 200 = frame 3 (프로젝트 해석: the success moment = find_cube_2's start)
        const int MnSubNoticeMs = 3000;     // 영상 해석: the sub-Anima's attack_0_1 notice came 3 s after find_cube_0's (26:12 -> 26:15); its start is not modelled
        const int MnFzOkNoticeMs = 0, MnPincF28Ms = 6682; // incomming f28 (the existing OP_VO_MEET_01_2 cue time)
        int mnDef = -1, mnTick = int.MinValue, mnA2Group = -1;
        bool mnArtTried;

        void MnTrigger(int def, int tick)
        {
            if (tick > mnTick || (tick == mnTick && def != mnDef))
            {
                mnDef = def;
                mnTick = tick;
            }
        }

        // HUD pass (RaidDemoApp.cs, beside NabelView.DrawNabelP1IncomingScreen) and over the phase cinematic (RaidDemoApp.cs DrawAppGui)
        void DrawMonsterNotices()
        {
            NabelView.QaIncomingShots(); // 2026-12-07 QA only (PROJECT_DAWN_QA_INC2_SHOTS, default off; RaidDemoApp.NabelIncomingSecond.cs)
            if (sim == null || !sim.IsNabel)
            {
                mnDef = -1;
                mnTick = int.MinValue;
                mnA2Group = -1;
                return;
            }

            float now = PresentationVisualTick;

            if (mnTick > now + 6)
            {
                mnTick = int.MinValue; // went back in time (a new run / restore)
            }

            var w = sim.NabelPhase1Active ? sim.NabelP1Wx : null;

            if (w != null && w.Length >= RaidSimulation.WxLen)
            {
                int a = w[RaidSimulation.SmAct], t0 = w[RaidSimulation.SmActTick];

                if (a == RaidSimulation.SmA4)
                {
                    MnTrigger(MnSm1A4, t0);
                }
                else if (a == RaidSimulation.SmE1)
                {
                    MnTrigger(MnSm1E1, t0);
                }
                else if (a == RaidSimulation.SmE77)
                {
                    MnTrigger(MnSm1E77, t0);
                }
                else if (a == RaidSimulation.SmE79)
                {
                    int at = t0 + RaidSimulation.MsTicksI(2080);

                    if (now >= at && w[RaidSimulation.SmEat] >= RaidSimulation.SmEatMax)
                    {
                        MnTrigger(MnSm1E79Ok, at);
                    }
                } // NoticeFail: no video line
                int b = w[RaidSimulation.S2Act], s0 = w[RaidSimulation.S2ActTick];

                if (b == RaidSimulation.S2ActA7)
                {
                    MnTrigger(MnSm2N1, s0);
                    int at = s0 + RaidSimulation.MsTicksI(4080);

                    if (now >= at)
                    {
                        MnTrigger(MnSm2N2, at);
                    }
                }
                else if (b == RaidSimulation.S2ActE7 && w[RaidSimulation.S2Success] != 0)
                {
                    MnTrigger(MnSm2Ok, s0); // NoticeFail: no video line
                }

                int h = w[RaidSimulation.H1Act], h0 = w[RaidSimulation.H1ActTick]; // round 10: 작열 1
                if (h == RaidSimulation.H1ActA11)
                {
                    MnTrigger(MnH1N1, h0);
                    int at = h0 + RaidSimulation.MsTicksI(1900);

                    if (now >= at)
                    {
                        MnTrigger(MnH1N2, at);
                    }
                }
                else if (h == RaidSimulation.H1ActE81)
                {
                    MnTrigger(MnH1Ok, h0);
                }

                if (w[RaidSimulation.H2Act] == RaidSimulation.H2ActA19)
                {
                    MnTrigger(MnH2N1, w[RaidSimulation.H2ActTick]); // round 11: 작열 2
                }
                else if (w[RaidSimulation.H2Act] == RaidSimulation.H2E62 && w[RaidSimulation.H2Success] != 0)
                {
                    MnTrigger(MnH2Ok, w[RaidSimulation.H2ActTick]); // round 12: etc_62 f0 SuccessNotice
                }

                if (w[RaidSimulation.W1Act] == RaidSimulation.WA20)
                {
                    MnTrigger(MnW1N1, w[RaidSimulation.W1Tick]); // round 13: 전류 폭우
                }

                int wa = w[RaidSimulation.W2Act], wt = w[RaidSimulation.W2Tick]; // round 13: 내려치는 빛
                if (wa == RaidSimulation.WA26)
                {
                    MnTrigger(MnW2N1, wt);
                    int at = wt + RaidSimulation.MsTicksI(RaidSimulation.F26[22]);

                    if (now >= at)
                    {
                        MnTrigger(MnW2N2, at);
                    }
                }
                else if (wa == RaidSimulation.WE57 && w[RaidSimulation.W2Notice] == 1)
                {
                    int at = wt + RaidSimulation.MsTicksI(RaidSimulation.F57[20]);

                    if (now >= at)
                    {
                        MnTrigger(MnW2Ok, at);
                    }
                }
            }

            // the Eldir -> prototype transition (RaidDemoApp.NabelCinematic.cs DrawNamedNabelTransition stage 1): last.act f0, then incomming.act
            if (sim.NabelPhaseTransitionActive && sim.NabelStage == 1)
            {
                int t0 = sim.NabelPhaseTransitionStartTick;

                if (sim.Elapsed >= 180f)
                {
                    MnTrigger(
                        MnEldirLast,
                        t0); // dungeonTime() >= 180000 -> Normal_Clear (프로젝트 해석: fight time for dungeonTime; Fast_Clear's line is not in the video)
                }

                int inc = t0 + RaidSimulation.MsTicksI(Mathf.RoundToInt(RaidSimulation.NabelEldirIncomingStartSeconds * 1000));

                if (sim.NabelEnteredWithInterfere)
                {
                    inc = int.MaxValue / 2; // 2026-12-07 Incomming_Repeat speaks <7::Prototype_Msg_1> at its frame 3 instead (below)
                }

                if (now >= inc)
                {
                    MnTrigger(MnPInc0, inc);
                }

                int f28 = inc + RaidSimulation.MsTicksI(MnPincF28Ms);

                if (now >= f28)
                {
                    MnTrigger(MnPInc28, f28);
                }
            }

            // 2026-12-07 Incomming_Repeat frame 3 (2100 ms): the sim's transition ends on that very tick, so this is checked outside the active window
            if (sim.NabelStage == 1 && sim.NabelEnteredWithInterfere && sim.NabelPhaseTransitionStartTick >= 0)
            {
                int at = sim.NabelPhaseTransitionStartTick + RaidSimulation.MsTicksI(Mathf.RoundToInt(RaidSimulation.NabelEldirIncomingStartSeconds * 1000)) + RaidSimulation.MsTicksI(2100);

                if (now >= at)
                {
                    MnTrigger(MnPMsg1, at);
                }
            }

            // 2026-12-07 nabel_2phase incoming_second.act (RaidSimulation.NabelIncomingSecond.cs): frame 0 and frame 1 (1500 ms) notices of the picked pair
            if (sim.NabelSecondIncomingRoom)
            {
                int s0 = sim.NabelSecondIncomingStartTick;
                bool two = sim.NabelSecondIncomingPick == 2;
                MnTrigger(two ? MnN2s41 : MnN2s21, s0);
                int f1 = s0 + RaidSimulation.MsTicksI(1500);

                if (now >= f1)
                {
                    MnTrigger(two ? MnN2s42 : MnN2s22, f1);
                }
            }

            for (int i = 0; i < sim.Events.Count; i++)
            {
                var e = sim.Events[i];
                int t = Mathf.RoundToInt(now - e.Age * 60f), v = Mathf.RoundToInt(e.Value);

                switch (e.Kind)
                {
                    case "Anima2Incoming":
                        MnTrigger(MnA2Incoming, t);
                        break;
                    case "Anima2GroupStart":
                        mnA2Group = v;
                        if (v == 2)
                        {
                            MnTrigger(MnA2Survive, t);
                        }
                        else if (v == 0)
                        {
                            MnTrigger(MnA2Defense, t);
                        }
                        else if (v == 1)
                        {
                            int f3 = t + RaidSimulation.MsTicksI(MnFindNoticeMs), sub = f3 + RaidSimulation.MsTicksI(MnSubNoticeMs);

                            if (now >= f3)
                            {
                                MnTrigger(MnA2Find, f3);
                            }

                            if (now >= sub && mnA2Group == 1)
                            {
                                MnTrigger(MnA2Sub, sub);
                            }
                        }
                        break;
                    case "Anima2Groggy":
                        if (mnA2Group == 1)
                        {
                            int f3 = t + RaidSimulation.MsTicksI(MnFindOkNoticeMs);

                            if (now >= f3)
                            {
                                MnTrigger(MnA2FindOk, f3);
                            }
                        }
                        break;
                    case "Anima2Kick":
                        MnTrigger(MnA2Kick, t);
                        break;
                    case "ProtoFzNotice":
                        MnTrigger(v == 0 ? MnPfzPre : v == 1 ? MnPfzStart : v == 2 ? MnPfzFail0 : MnPfzOk, t);
                        break;
                    case "ProtoTcNotice":
                        if (v == 2)
                        {
                            MnTrigger(MnPtcLast2, t);
                        }
                        else if (v == 3)
                        {
                            MnTrigger(MnPtcGroggy, t);
                        }

                        break; // 0 / 1 / 5 / 6 and the penalty: not in the video
                }
            }

            // the sub-Anima line fires 3 s after find_cube_0's even after the GroupStart event (1.6 s) has gone
            if (mnDef == MnA2Find)
            {
                int sub = mnTick + RaidSimulation.MsTicksI(MnSubNoticeMs);

                if (now >= sub)
                {
                    MnTrigger(MnA2Sub, sub);
                }
            }

            if (mnDef < 0)
            {
                return;
            }

            var d = MnDefs[mnDef];
            float age = (now - mnTick) / 60f;

            if (age < 0 || age > d.Time + d.Fade)
            {
                return;
            }

            if (!mnArtTried && !fx.ContainsKey("wx_notice_banner"))
            {
                mnArtTried = true;
                var doc = Resources.Load<TextAsset>("NabelP1Weather/manifest");

                if (doc != null)
                {
                    foreach (var e in JsonUtility.FromJson<NfDoc>(doc.text).effects)
                    {
                        if (e.id == "wx_notice_banner")
                        {
                            fx[e.id] = e;
                        }
                    }
                }
            }

            float alpha = age > d.Time ? 1f - (age - d.Time) / d.Fade : d.NoFadeIn ? 1f : Mathf.Clamp01(age / .2f);
            float ms = age * 1000f,
                px = !d.Slide
                ? d.PosX1
                : ms < 200
                    ? Mathf.Lerp(500, d.PosX1, ms / 200f)
                    : ms < 700 ? Mathf.Lerp(d.PosX1, -10, (ms - 200) / 500f) : ms < 900 ? Mathf.Lerp(-10, -12, (ms - 700) / 200f) : -12;
            const float s = 720f / 779f;
            float ty = 297.5f + d.OffY;
            BkbPart("wx_notice_banner", d.Img, new Vector2(640 + (px - 400) * s, (ty - 77 + d.PosY) * s), s, new Color(1, 1, 1, alpha));
            Label(
                new Rect(240, ty * s - 12, 800, 24),
                d.Text,
                16,
                d.Red ? new Color(1, 0, 0, alpha) : new Color(1, 1, 1, alpha),
                false,
                TextAnchor.MiddleCenter);
        }
    }
}
