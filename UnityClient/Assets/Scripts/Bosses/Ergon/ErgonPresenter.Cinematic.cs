using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 은자 에르곤 극 -- the start / phase-change cinematics, client side (Research/ergon-extreme-20261211/cinematic/CINEMATIC-SPEC.md,
        //  appendage suspend are the sim's, RaidSimulation.ErgonCinematic.cs). Presenter slots (BossPresenterBase):
        //     UI/HUD/Animation/cinematic_00/01 + cinematic_close00/01.ani, drawn by RaidDemoApp.DrawNabelCinemaScope). The main HUD stays
        //       phase 1 Incoming_Extreme  START f3 (6020 ms)  END f34 (9760 ms)
        //       phase 1 Last_PhaseShift   START f0            -- the dungeon move at f41 ends it at once: the next dungeon starts without the
        //                                                        character's appendages ([direct move keep state] buff 0; reading -- whether
        //                                                        the scope appendage survives the move is 미확인)
        //       phase 2 E121              START f18 (5830 ms) END f57 (10190 ms) -- the close runs on o:flow_time after E121 ends (10310 ms)
        //     [HOLD TIME] 4000, PARENT MAP ONLY: the camera goes to the boss in 1000 ms and stays 4000 ms. PROJECT RULE (미확인 in the engine):
        //     linear move, the hold counted after the move, the way back in the same 1000 ms. x only (the room camera is x-only).
        //   - music (ErgonMusic, ErgonPresenter.Sound.cs): PROJECT RULE (user decision 2026-12-12): from the phase-2 arrival until E121's
        //     SET BGM M_ERGON_HERMIT_2PHASE no music -- 100011751 has no [sound] list, what the original plays there is 미확인.
        // The incoming saturation change runs after the ground pass in RaidDemoApp.ErgonTimeField.
        // Its luminance curve is a project approximation. Exact camera object offsets remain unknown.
        internal sealed partial class ErgonPresenter
        {
            // PROJECT RULE: keep the original action clocks, focus and zoom values.
            // Ease camera starts/stops and carry the camera release beyond E121.
            static float IncomingEase(float t)
            {
                t = Mathf.Clamp01(t);
                return t * t * (3f - 2f * t);
            }

            const float ScopeSeconds = .8f;
            const string IntroArt = "ergon_a_x_animation_incoming_extreme_";
            int arrivalStart = -1, arrivalDirection;
            Vector2 arrivalWorld;

            // PROJECT RULE: the five independent objects have their own lifetime.
            // Anchor them to the spawn point even when the actor starts walking.
            void IncomingObjects(RaidSimulation sim, bool ground, float ex)
            {
                if (sim.ErgonPhase3 || sim.ErgonShifting || sim.ErgonToFinal)
                {
                    arrivalStart = -1;
                    return;
                }
                if (sim.ErgonPhase2)
                {
                    arrivalStart = -1;
                    if (!ground || sim.ErgonP2Count(ErgonP2Rules.PFlips) != 0) return;
                    bool entry = sim.ErgonAction == ErgonP2Rules.ActE121;
                    float sec = sim.ErgonActionSeconds + ex;
                    float end = entry ? sec - FrameSeconds(ErgonP2Rules.ActE121, 57)
                        : sim.ErgonFlowMs < 0 ? -1f : sim.ErgonFlowMs * .001f + ex;
                    float loop = sec - FrameSeconds(ErgonP2Rules.ActE121, 34);
                    if (end >= 0 && end < .38f)
                        ErFull("ergon2_moonscenehowlingend_00", end, A.ScreenPoint(sim.Boss.Position), sim.ErgonFacing, false);
                    else if (entry && loop >= 0 && end < 0)
                        ErFull("ergon2_moonscenehowlingloop_00", loop, A.ScreenPoint(sim.Boss.Position), sim.ErgonFacing, true);
                    return;
                }
                if (sim.ErgonAction == ErgonRules.ActIncoming)
                {
                    arrivalStart = sim.TickIndex - Mathf.RoundToInt(sim.ErgonActionSeconds * 60f);
                    arrivalWorld = sim.Boss.Position;
                    arrivalDirection = sim.ErgonFacing;
                }
                if (arrivalStart < 0 || sim.TickIndex < arrivalStart) return;
                float t = (sim.TickIndex - arrivalStart) / 60f + ex;
                float mist = t - FrameSeconds(ErgonRules.ActIncoming, 2);
                float a = t - FrameSeconds(ErgonRules.ActIncoming, 14);
                var at = A.ScreenPoint(arrivalWorld);
                if (!ground && mist >= 0 && mist < 1.38f)
                    ErFull(IntroArt + "hermitergon01_04_full", mist, at, arrivalDirection, false);
                if (a < 0 || a >= 5.7f) return;
                if (ground)
                {
                    ErFull(IntroArt + "extreamphasechangebottom_00_full", a, at, arrivalDirection, false);
                    if (a < 4.55f) ErFull(IntroArt + "extreamphasechangeback_00_full", a, at - Vector2.up, arrivalDirection, false);
                }
                else
                {
                    if (a < 3.49f) ErFull(IntroArt + "extreamphasechangefront_00_full", a, at + Vector2.up, arrivalDirection, false);
                    if (a < 5.07f) ErFull(IntroArt + "extreamphasechangecover_00_full", a, at, arrivalDirection, false);
                }
            } // cinematic_00 / cinematic_close00 ANI length

            int cineLogScope = -2, cineLogLock = -1, cineLogSilent = -1, cineLogCam = -1;

            // 0..1 open between START at `start` and END at `end` (seconds on one clock), -1 outside
            static float Scope(float t, float start, float end)
            {
                if (t < start)
                {
                    return -1f;
                }

                if (t < end)
                {
                    return Mathf.Clamp01((t - start) / ScopeSeconds);
                }

                return t < end + ScopeSeconds ? 1f - Mathf.Clamp01((t - end) / ScopeSeconds) : -1f;
            }

            static float FrameSeconds(int act, int frame)
            {
                var d = ErgonRules.Get(act);
                return d != null && frame < d.Start.Length ? (float)(d.Start[frame] / 1000.0) : 0f;
            }

            float ErgonScope(RaidSimulation sim)
            {
                if (sim.Mode != EncounterMode.Fighting)
                {
                    return -1f;
                }

                if (sim.ErgonPhase3)
                    return P3Scope(sim); // 2026-12-12 p3: 550 .. 5890 and 10000 .. 12000 (ErgonPresenter.P3.cs)

                int act = sim.ErgonAction;
                float t = sim.ErgonActionSeconds + A.PresentationExtrapolation();

                if (act == ErgonRules.ActIncoming)
                {
                    return Scope(t, FrameSeconds(act, ErgonCinemaRules.IncomingLockFrom), FrameSeconds(act, ErgonCinemaRules.IncomingLockTo));
                }

                if (sim.ErgonShifting && act == ErgonP2Rules.ActShift)
                {
                    return Scope(t, 0f, float.MaxValue); // f0 B0 START; removed with the f41 dungeon move
                }

                if (act == ErgonP2Rules.ActE121)
                {
                    return Scope(t, FrameSeconds(act, ErgonCinemaRules.E121LockFrom), FrameSeconds(act, ErgonCinemaRules.E121LockTo));
                }

                // E121 ended at 10310 ms while the END closing (f57 10190 + 800) still runs: o:flow_time started at f57
                if (sim.ErgonPhase2 && sim.ErgonP2Count(ErgonP2Rules.PIncoming) != 0)
                {
                    float flow = sim.ErgonFlowMs / 1000f;

                    if (flow >= 0f && flow < ScopeSeconds && sim.ErgonP2Count(ErgonP2Rules.PFlips) == 0)
                    {
                        return 1f - flow / ScopeSeconds;
                    }
                }

                return -1f;
            }

            public override float CinemaScopeOpen()
            {
                var sim = A.sim;

                if (sim == null || !sim.IsErgon)
                {
                    return -1f;
                }

                float k = ErgonScope(sim);
                CineLog(sim, k);
                return k;
            }

            // Incoming_Extreme [ZOOM IT PLUS]: 4500 + move 1000, hold 4000, back 1000 (header)
            public override bool CameraOverride(out Vector2 focus, out float weight, out float zoom)
            {
                focus = Vector2.zero;
                weight = 0f;
                zoom = 1f;
                var sim = A.sim;

                if (sim == null || !sim.IsErgon || sim.Mode != EncounterMode.Fighting)
                {
                    return false;
                }

                if (sim.ErgonPhase3)
                {
                    bool active = P3Camera(sim, out focus, out weight, out zoom);
                    if (active && sim.ErgonFinalMs < RaidSimulation.ErgonFinalBattleMs + 1000)
                        weight = IncomingEase(weight);
                    return active;
                }
                if (GiantCamera(sim, out focus, out weight, out zoom))
                {
                    return true; // 2026-12-12 p2 giant: giantcamera2 / giantcamera (ErgonPresenter.P2Giant.cs)
                }
                if (sim.ErgonAction == ErgonP2Rules.ActE121)
                {
                    float s = sim.ErgonActionSeconds + A.PresentationExtrapolation();
                    float open = FrameSeconds(ErgonP2Rules.ActE121, ErgonCinemaRules.E121LockFrom);
                    float close = FrameSeconds(ErgonP2Rules.ActE121, ErgonCinemaRules.E121LockTo);
                    // Hold the existing wide shot before the reveal, then ease in to
                    // the boss and out to the original map framing before f57.
                    float reveal = IncomingEase((s - open) / .8f) * IncomingEase((close - s) / .8f);
                    focus = Vector2.Lerp(new Vector2(720, 370), RaidSimulation.ErgonPx(sim.Boss.Position), reveal);
                    zoom = Mathf.Lerp(.8f, 1f, reveal);
                    weight = IncomingEase(s / .05f) * IncomingEase(1f - (s - close));
                    return weight > 0f;
                }
                if (sim.ErgonPhase2 && sim.ErgonP2Count(ErgonP2Rules.PIncoming) != 0
                    && sim.ErgonP2Count(ErgonP2Rules.PFlips) == 0 && sim.ErgonFlowMs >= 0 && sim.ErgonFlowMs < 1000)
                {
                    focus = new Vector2(720, 370);
                    zoom = .8f;
                    weight = IncomingEase(1f - sim.ErgonFlowMs * .001f - A.PresentationExtrapolation());
                    return weight > 0f;
                }
                if (sim.ErgonAction != ErgonRules.ActIncoming)
                {
                    return ErgonMainCamera(sim, out focus, out weight, out zoom); // 2026-12-12 p2 stage 3: A0 atk_0_camera (ErgonPresenter.P2Mains.cs)
                }

                const float start = 4.5f, move = 1f, hold = 4f;
                float t = sim.ErgonActionSeconds + A.PresentationExtrapolation();

                if (t < start)
                {
                    return false;
                }

                weight = t < start + move ? (t - start) / move
                    : t < start + move + hold ? 1f
                    : 1f - Mathf.Clamp01((t - start - move - hold) / move);
                focus = RaidSimulation.ErgonPx(sim.Boss.Position);
                weight = IncomingEase(weight);
                zoom = 1f; // [ZOOM RATE] 100 x 0.01
                int on = weight > 0f ? 1 : 0;

                if (on != cineLogCam)
                {
                    cineLogCam = on;
                    Debug.Log("[ERGON_CINEMA] zoomitplus=" + on + " tick=" + sim.TickIndex + " act_ms=" + (sim.ErgonActionSeconds * 1000f).ToString("0"));
                }

                return weight > 0f;
            }

            // PROJECT RULE (user decision 2026-12-12): phase-2 arrival .. E121 SET BGM -> no music
            internal static bool ErgonCinemaSilence(RaidSimulation sim) => sim.ErgonPhase2 && sim.ErgonP2Count(ErgonP2Rules.PIncoming) == 0;

            // state changes for the run logs (scope open / closed, the sim's arrow-only lock, the music silence)
            void CineLog(RaidSimulation sim, float k)
            {
                int scope = k < 0f ? -1 : k >= 1f ? 1 : 0, lk = sim.ErgonArrowOnly ? 1 : 0, sil = ErgonCinemaSilence(sim) ? 1 : 0;

                if (scope != cineLogScope)
                {
                    cineLogScope = scope;
                    Debug.Log("[ERGON_CINEMA] scope=" + scope + " act=" + sim.ErgonAction + " act_ms=" + (sim.ErgonActionSeconds * 1000f).ToString("0") + " tick=" + sim.TickIndex);
                }

                if (lk != cineLogLock)
                {
                    cineLogLock = lk;
                    Debug.Log("[ERGON_CINEMA] arrow_only=" + lk + " suspend=" + (sim.ErgonAppendagesSuspended ? 1 : 0) + " act=" + sim.ErgonAction
                        + " act_ms=" + (sim.ErgonActionSeconds * 1000f).ToString("0") + " tick=" + sim.TickIndex);
                }

                if (sil != cineLogSilent)
                {
                    cineLogSilent = sil;
                    Debug.Log("[ERGON_CINEMA] bgm_silent=" + sil + " tick=" + sim.TickIndex);
                }
            }
        }
    }
}
