using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-07 nabel_2phase incoming_second.act (custom action 53: c:phase_1_clear == 0), the server clock is
    //  RaidSimulation.NabelIncomingSecond.cs (NabelSecondIncomingStartTick, 505 ticks = Landing_07.ani 8420 ms). Art: Resources/NabelIncoming2
    //  (Tools/ImportNabelFireArt.py n2s_* -> Tools/SplitNabelFieldArt.py inc2). Source (Research/nabel-interfere-gate-20261207/short-entry-dump.txt):
    //   0 ms     body = the action's [MOTION] (Landing_07 + 16 sub layers; frames 0-1 = 5000 ms with nothing drawn), [SET DIRECTION] LEFT;
    //            IncomingNpc.obj 109130551 mode o:incoming_random_value (1 = Mode_1 + Mode_1_Dodge, 2 = Mode_2 + _Dodge) at MAP mapCenterX(), y / z of
    //            the boss (POS `MAP` mapCenterX() 0 0), destroyed at frame 3; IncomingCamera.obj 109130585 mode_0 (100 ms frames):
    //            f50 (5000 ms) ZOOM RATE 0.85 in 100 ms, f51 (5100) 0.78 in 2200 ms, f69 (6900) NABEL_ZOOM_ST_01 + INOUT RADIAL BLUR 100 ms
    //            PARAM 10 10 x y z 1.0, f73 (7300) NABEL_ZOOM_ST_02 + ZOOM RATE 1.5 in 100 ms + RADIAL BLUR 250 ms; destroyed by the action's
    //            frame 36 (8320 ms) -> the camera returns (PROJECT READING: at once, no restore time in the data).
    //   5100 ms  (frame 3) [SHAKING] 7 1000, NABEL_LAND_FIRE_EXP + LandingExFire_13 (normal) / LandingExFire_00 ([DRAW LAYER] BOTTOM) at
    //            (mapCenterX(), boss y), NABEL_WEATHER_CHANGE_ACTIVE_FIRE_ST + WeatherChangeActiveFire_00 ([DRAW LAYER] COVER), MY DIRECTION.
    //  Notices + voices: RaidDemoApp.NabelNotice.cs (MnN2s*) and the cues below.
    //  NOT DRAWN: ScreenFXGlass01_06 / _39 and the Break glass (their layers are DISTORT-only, AlsCompose has no distortion pass: the atlases
    //   came out empty and were dropped), [FLASH SCREEN] black 0 / 5200 / 1000 on [LAYER] DISTANTBACK (the composed arena has no distant-back
    //   layer to put it under), [SCREEN EFFECT GLITCH] 5000 ms, CUSTOM TIME CONTROL speed 50 for 700 ms, [NAME HIDE ON] until frame 3, the
    //   Nabel2_Phase_eft.img LINK IMAGE glow; sound LOPES_PHASE_GLASS_BREAK_ST is not in the project's sound set.
    //  Display only, no allocation per frame (the cue scene string is made once per run).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            bool n2sLoaded;
            int n2sSceneStart = int.MinValue;
            string n2sScene;

            void LoadNabelIncoming2()
            {
                if (n2sLoaded)
                {
                    return;
                }

                n2sLoaded = true;
                var doc = Resources.Load<TextAsset>("NabelIncoming2/manifest");

                if (doc == null)
                {
                    return;
                }

                foreach (var e in JsonUtility.FromJson<NfDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    var c = e;

                    if (atlasPoolOn && A.inGame && !A.sheets.ContainsKey(c.resource) && !atlasMissing.Contains(c.resource))
                    {
                        A.RequestAtlas(
                            c.resource,
                            _ => A.GetSheet(c.resource, c.width, c.height, c.frames),
                            true); // read before the ordinary queue
                    }
                    else
                    {
                        A.GetSheet(c.resource, c.width, c.height, c.frames);
                    }
                }
            }

            // Phase B 2026-12-07 (capture inc2-12p-23b: n2s_landfire / _weather decoded on the main thread at 5.1 s = a 989 ms freeze, the pool was
            //  busy with player atlases): a piece whose atlas is still on the worker pool is skipped instead of decoded in the frame, and the set is
            //  asked for as soon as this party stands on Nabel's battlefield with the first form already dead in the shared HP (the room ahead starts
            //  with incoming_second).
            bool N2sDraw(string id, float age, Vector2 point, float scale, int facing, bool loop)
            {
                BkEffect e;

                if (!A.fx.TryGetValue(id, out e))
                {
                    return false;
                }

                if (!A.sheets.ContainsKey(e.resource) && !AtlasReadyOrGone(e.resource))
                {
                    return false;
                }

                return A.NfDraw(id, age, point, scale, facing, loop);
            }
            // capture inc2-12p-23c: with the pool busy (12 seats' player atlases) the big n2s atlases sat decoded in atlasHeld waiting for a "quiet"
            //  frame that never came, so body / landing fire / weather were never drawn. While the banner plays (0.5 .. 4.9 s, the body's frames 0-1
            //  are empty) one decoded n2s atlas per frame is uploaded at once (an upload, ~0.1 s for the largest; the decode stays on the worker).
            static readonly string[] N2sForceOrder = { "nf_n2s_body", "nf_n2s_landfire_b", "nf_n2s_landfire", "nf_n2s_weather" };

            void N2sForceHeldUpload()
            {
                for (int k = 0; k < N2sForceOrder.Length; k++)
                {
                    BkEffect e;

                    if (!A.fx.TryGetValue(N2sForceOrder[k], out e) || A.sheets.ContainsKey(e.resource))
                    {
                        continue;
                    }

                    for (int i = 0; i < atlasHeld.Count; i++)
                    {
                        var job = atlasHeld[i];

                        if (job.Resource != e.resource || job.Abandoned || job.Pixels == null)
                        {
                            continue;
                        }

                        atlasHeld.RemoveAt(i);
                        A.FinishAtlas(job);
                        return;
                    }
                }
            }

            void PreloadNabelIncoming2()
            {
                if (n2sLoaded
                    || A.sim == null
                    || !A.sim.IsNabel
                    || !A.sim.NabelShareOn
                    || A.sim.NabelLocation != RaidSimulation.NabelBossField(2))
                {
                    return;
                }

                if (A.sim.NabelSharedLeftPpm(4) <= 0)
                {
                    LoadNabelIncoming2();
                }
            }

            // seconds into incoming_second, -1 when this room did not start with it or it is over
            float N2sAge
            {
                get
                {
                    if (A.sim == null || !A.sim.IsNabel || !A.sim.NabelSecondIncomingRoom)
                    {
                        return -1;
                    }

                    float t = (A.PresentationVisualTick - A.sim.NabelSecondIncomingStartTick) / 60f;
                    return t < 0 || t >= RaidSimulation.NabelInc2Ms / 1000f ? -1 : t;
                }
            }

            // IncomingCamera mode_0 zoom rate (x the arena's own zoom, NabelCombatZoom)
            internal float NabelSecondIncomingZoom
            {
                get
                {
                    float t = N2sAge;

                    if (t < 0 || t >= RaidSimulation.NabelInc2Frame36Ms / 1000f)
                    {
                        return 1;
                    }

                    float z = CinStep(1f, .85f, t, 5f, .1f);
                    z = CinStep(z, .78f, t, 5.1f, 2.2f);
                    z = CinStep(z, 1.5f, t, 7.3f, .1f);
                    return z;
                }
            }

            Vector2 N2sCentre => A.ScreenPoint(NabelArena.ToWorld(
                RaidSimulation.NabelInc2CentreX + 50f,
                RaidSimulation.NabelInc2CentreY)); // mapCenterX() at the boss's y
                                                   // boss actor slot (DrawNabelBoss): the action's body + the objects that live until frame 3
            bool DrawNabelSecondIncomingBody(Vector2 at)
            {
                float t = N2sAge;

                if (t < 0)
                {
                    return false;
                }

                LoadNabelIncoming2();
                int start = A.sim.NabelSecondIncomingStartTick, pick = A.sim.NabelSecondIncomingPick;

                if (start != n2sSceneStart)
                {
                    n2sSceneStart = start;
                    n2sScene = "n2s" + start;
                }

                const float f3 = RaidSimulation.NabelInc2Frame3Ms / 1000f;
                A.NabelCue(n2sScene, pick == 2 ? "NABEL_2ND_VO_SKILL_11_9" : "NABEL_2ND_VO_SKILL_11_5", t, 0, .8f);
                A.NabelCue(
                    n2sScene,
                    pick == 2 ? "NABEL_2ND_VO_SKILL_11_11" : "NABEL_2ND_VO_SKILL_11_6",
                    t,
                    1.5f,
                    .8f); // frame 1 = Landing_07 DELAY 1500
                A.NabelCue(n2sScene, "NABEL_LAND_FIRE_EXP", t, f3);
                A.NabelCue(n2sScene, "NABEL_WEATHER_CHANGE_ACTIVE_FIRE_ST", t, f3);
                A.NabelCue(n2sScene, "NABEL_ZOOM_ST_01", t, 6.9f);
                A.NabelCue(n2sScene, "NABEL_ZOOM_ST_02", t, 7.3f);

                if (t >= .5f && t < 4.9f)
                {
                    N2sForceHeldUpload();
                }

                if (t < f3)
                {
                    N2sDraw(pick == 2 ? "nf_n2s_npc2" : "nf_n2s_npc1", t, N2sCentre, 1f, 1, true);
                }

                N2sDraw("nf_n2s_body", t, at - new Vector2(0, A.sim.NabelBossZ), 1f, -1, false); // [SET DIRECTION] LEFT
                if (t >= f3)
                {
                    N2sDraw("nf_n2s_landfire", t - f3, N2sCentre, 1f, -1, false);
                }

                if (t >= f3 && t < f3 + 1f)
                {
                    bool running = Time.unscaledTime < A.dawnShakeUntil;
                    float until = Time.unscaledTime + (f3 + 1f - t);
                    A.dawnShakePower = running ? Mathf.Max(7, A.dawnShakePower) : 7;
                    A.dawnShakeUntil = running ? Mathf.Max(until, A.dawnShakeUntil) : until;
                } // [SHAKING] 7 1000
                A.NabelRadialBlur(t, 6.9f, .1f, 10f, 10f, at, 1f);
                A.NabelRadialBlur(t, 7.3f, .25f, 10f, 10f, at, 1f); // the camera object sits on the boss (POS 0 0 0)
                return true;
            }

            // ground band (FloorKind.NabelArena): LandingExFire_00 on [DRAW LAYER] BOTTOM
            void DrawNabelSecondIncomingFloor()
            {
                float t = N2sAge, f3 = RaidSimulation.NabelInc2Frame3Ms / 1000f;

                if (t < f3)
                {
                    return;
                }

                LoadNabelIncoming2();
                N2sDraw("nf_n2s_landfire_b", t - f3, N2sCentre, 1f, -1, false);
            }
            // QA only (client env PROJECT_DAWN_QA_INC2_SHOTS=1, default OFF; with --capture-anima-states for whole frames): one capture as the clock
            //  passes each mark -- incoming_second (qa-inc2-*.png, seconds from its start) and Eldir's Incomming_Repeat (qa-rep-*.png, seconds from
            //  the repeat's start = transition start + NabelEldirIncomingStartSeconds). [QA_INC2] lines name the state.
            static readonly bool QaInc2Shots = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_INC2_SHOTS") == "1";
            static readonly float[] QaInc2Marks =
            {
                .3f,
                1f,
                1.7f,
                3f,
                4.9f,
                5.15f,
                5.5f,
                6f,
                6.95f,
                7.35f,
                7.8f,
                8.3f,
                8.6f,
                10f
            },
                QaRepMarks = { 1f, 2.2f, 2.8f, 3.5f, 4.5f };
            int qaInc2Next, qaInc2Start = int.MinValue, qaRepNext, qaRepStart = int.MinValue;

            internal void QaIncomingShots()
            {
                if (!QaInc2Shots || A.sim == null || !A.sim.IsNabel || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                if (A.sim.NabelSecondIncomingRoom)
                {
                    int s0 = A.sim.NabelSecondIncomingStartTick;

                    if (s0 != qaInc2Start)
                    {
                        qaInc2Start = s0;
                        qaInc2Next = 0;
                    }

                    float t = (A.PresentationVisualTick - s0) / 60f;

                    if (qaInc2Next < QaInc2Marks.Length && t >= QaInc2Marks[qaInc2Next])
                    {
                        string name = "qa-inc2-" + qaInc2Next.ToString("00") + "-" + t.ToString("0.00") + "s.png";
                        qaInc2Next++;
                        Qa.Capture(name);
                        Debug.Log("[QA_INC2] " + name + " pick=" + A.sim.NabelSecondIncomingPick + " active=" + A.sim.NabelSecondIncomingActive + " zoom=" + NabelSecondIncomingZoom.ToString("0.000") + " combatZoom=" + A.NabelCombatZoom.ToString("0.000") + " notice=" + A.mnDef + " phase=" + A.sim.NabelBossPhase + " mode=" + A.sim.NabelMode + " pattern=" + A.sim.Boss.PatternName + " hp=" + A.sim.Boss.Hp.ToString("0") + "/" + A.sim.Boss.MaxHp.ToString("0"));
                    }
                }

                if (A.sim.NabelStage == 1 && A.sim.NabelEnteredWithInterfere && A.sim.NabelPhaseTransitionStartTick >= 0)
                {
                    int s0 = A.sim.NabelPhaseTransitionStartTick;

                    if (s0 != qaRepStart)
                    {
                        qaRepStart = s0;
                        qaRepNext = 0;
                    }

                    float t = (A.PresentationVisualTick - s0) / 60f - RaidSimulation.NabelEldirIncomingStartSeconds;

                    if (qaRepNext < QaRepMarks.Length && t >= QaRepMarks[qaRepNext])
                    {
                        string name = "qa-rep-" + qaRepNext.ToString("00") + "-" + t.ToString("0.00") + "s.png";
                        qaRepNext++;
                        Qa.Capture(name);
                        Debug.Log("[QA_INC2] " + name + " repeat notice=" + A.mnDef + " transition=" + A.sim.NabelPhaseTransitionActive + " phase=" + A.sim.NabelBossPhase);
                    }
                }
            }

            // Nabel effect cover pass: WeatherChangeActiveFire_00 on [DRAW LAYER] COVER
            void DrawNabelSecondIncomingOver()
            {
                PreloadNabelIncoming2();
                float t = N2sAge, f3 = RaidSimulation.NabelInc2Frame3Ms / 1000f;

                if (t < f3)
                {
                    return;
                }

                LoadNabelIncoming2();
                N2sDraw("nf_n2s_weather", t - f3, N2sCentre, 1f, -1, false);
            }
        }
    }
}
