using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 10: Nabel phase-1 heat main "작열 1" (HEAT_PATTERN_2; server RaidSimulation.NabelHeatMain1.cs, art
    //  Tools/ImportNabelP1WeatherArt.py ids wx_h1_*, spec Research/nabel-p1-20261121/SPEC-HEAT-1.md section 7). Everything comes from
    //  sim.NabelP1Wx (live display list) and the players. Original art: fakeredorb SakuretsuObject Start / Loop / End, fakeredorbbead
    //  MarbleIce Start / Loop / BigLoopFront / EndFront + SafetyzoneLoopFront (RootLight), reinforceheatarea FireAreaEnhanced Start / Loop / End,
    //  the custom controller's heatareas = the weather wall art (wx_heat_start / wx_heat_loop) turned by [SET ROTATE BY RADIAN] angle,
    //  smallscreencircle GravityCircleSmallFire Start / Loop / End, etc_39 DoughnutExFire_00 (75 %) / PunchImpactWaveSideFire_00, attack_11
    //  Landing_00 (BOTTOM) / Landing_07. Warnings (original SimpleWarning layers): orb BEAD_DIST CIRCLE 200 YELLOW (no gauge) while the
    //  orb is in progress, bead CIRCLE 120 GREEN (root_dist x 2) until it is picked up.
    //  Not drawn: MassDomeExp ring generators (the fail explosion), bigfirepillar, castingeffect, laser / firedroplight / linemaker
    //  (their attacks are not built), the FakeBarrier show-only barrier.
    //  No allocation per frame (ids are constants).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            float H1Age(int tick) => (A.PresentationVisualTick - tick) / 60f;

            void DrawNabelH1Floor(int[] w)
            {
                if (w == null || w.Length < RaidSimulation.WxLen)
                {
                    return;
                }

                int orb = w[RaidSimulation.H1Orb];

                if (orb == RaidSimulation.H1OrbLoop
                    && w[RaidSimulation.H1Orb + 15] != 0
                    && w[RaidSimulation.H1Orb + 14] != 0) // StartAction CREATE SIMPLE WARNING BEAD_DIST, deleted by START_LAST
                {
                    A.DrawSimpleWarningCircleAt(
                        SmPt(A.sim.H1OrbXf, w[RaidSimulation.H1Orb + 3]),
                        RaidSimulation.H1BeadOrbR * 2,
                        0,
                        1,
                        1,
                        4,
                        false);
                }

                for (int b = 0; b < RaidSimulation.H1BeadN; b++)
                {
                    int o = RaidSimulation.H1Bead + b * RaidSimulation.H1BeadW, st = w[o];

                    if (st == RaidSimulation.H1BeadBase || st == RaidSimulation.H1BeadWait)
                    {
                        A.DrawSimpleWarningCircleAt(
                            SmPt(w[o + 2], w[o + 3]),
                            RaidSimulation.H1BeadRootR * 2,
                            0,
                            Mathf.Clamp01(H1Age(w[o + 1]) / .2f),
                            1,
                            3,
                            false);
                    }
                }

                int act = w[RaidSimulation.H1Act];

                if (act == RaidSimulation.H1ActA11)
                {
                    int ms = A.sim.H1ActMs(A.PresentationVisualTick);

                    if (ms >= 4100 && ms < 5500)
                    {
                        A.NfDraw(
                            "wx_h1_land_bottom",
                            (ms - 4100) / 1000f,
                            SmPt(w[RaidSimulation.H1PostX], w[RaidSimulation.H1PostY]),
                            1f,
                            A.sim.NabelBossFacing,
                            false);
                    }
                }

                if (act == RaidSimulation.H1ActSub && w[RaidSimulation.H1Sub] == 39)
                {
                    int ms = A.sim.H1ActMs(A.PresentationVisualTick);

                    if (ms >= 2471 && ms < 3600)
                    {
                        A.NfDraw(
                            "wx_h1_donut",
                            (ms - 2471) / 1000f,
                            SmPt(w[RaidSimulation.H1Hx], w[RaidSimulation.H1Hy]),
                            .75f,
                            A.sim.NabelBossFacing,
                            false);
                    }

                    if (ms >= 3231 && ms < 4400)
                    {
                        A.NfDraw(
                            "wx_h1_punch",
                            (ms - 3231) / 1000f,
                            SmPt(w[RaidSimulation.H1Hx], w[RaidSimulation.H1Hy]),
                            1f,
                            A.sim.NabelBossFacing,
                            false);
                    }
                }

                for (int k = 0; k < 5; k++)
                {
                    float x, age;

                    if (!A.sim.H1LineAt(k, A.PresentationVisualTick, out x, out age))
                    {
                        continue;
                    }

                    var at = SmPt(x, w[RaidSimulation.H1Ln + 4] - 500);
                    var mm = GUI.matrix; // round 11: etc_84 lines (art wx_h2_line_*)
                    RotateLocal(90f, at);

                    if (age < 1.14f)
                    {
                        A.NfDraw("wx_h2_line_ready", age, at, 1f, 1, false);
                    }
                    else
                    {
                        A.NfDraw("wx_h2_line_attack", age - 1.14f, at, 1f, 1, false);
                    }

                    GUI.matrix = mm;
                }
            }

            void DrawNabelH1Front(int[] w)
            {
                if (w == null || w.Length < RaidSimulation.WxLen)
                {
                    return;
                }

                // custom controller heatareas (Start until frame 20, then the Loop stack for Loop / Move_Frame / Attach, End not drawn separately)
                for (int k = 0; k < RaidSimulation.H1WallN; k++)
                {
                    int o = RaidSimulation.H1Wall + k * RaidSimulation.H1WallW, st = w[o];

                    if (st <= 0 || st == RaidSimulation.H1WallEnd)
                    {
                        continue;
                    }

                    var px = A.sim.H1WallPx(k, A.PresentationVisualTick);
                    var at = SmPt(px.x, px.y);
                    float a = H1Age(w[o + 1]);
                    bool start = st == RaidSimulation.H1WallStart;
                    var m = GUI.matrix;
                    RotateLocal(-w[o + 2], at);
                    A.NfDraw(start ? "wx_heat_start" : "wx_heat_loop", a, at, 1f, 1, !start);
                    GUI.matrix = m;
                }

                int rf = w[RaidSimulation.H1Rf];

                if (rf > 0)
                {
                    var at = SmPt(A.sim.H1RfX, RaidSimulation.NabelP1CenterY);
                    float a = H1Age(w[RaidSimulation.H1Rf + 1]);
                    int dir = w[RaidSimulation.H1Rf + 3];

                    if (rf == RaidSimulation.H1RfStart)
                    {
                        A.NfDraw("wx_h1_rf_start", a, at, 1f, dir, false);
                    }
                    else if (rf == RaidSimulation.H1RfEnd)
                    {
                        A.NfDraw("wx_h1_rf_end", a, at, 1f, dir, false);
                    }
                    else
                    {
                        A.NfDraw("wx_h1_rf_loop", Time.unscaledTime, at, 1f, dir, true);
                    }
                }

                int orb = w[RaidSimulation.H1Orb];

                if (orb > 0)
                {
                    var at = SmPt(A.sim.H1OrbXf, w[RaidSimulation.H1Orb + 3]);
                    float a = H1Age(w[RaidSimulation.H1Orb + 1]);
                    int dir = w[RaidSimulation.H1Orb + 16];

                    if (orb == RaidSimulation.H1OrbBase)
                    {
                        A.NfDraw("wx_h1_orb_start", a, at, 1f, dir, false);
                    }
                    else if (orb == RaidSimulation.H1OrbLast)
                    {
                        A.NfDraw("wx_h1_orb_end", a, at, 1f, dir, false);
                    }
                    else
                    {
                        A.NfDraw("wx_h1_orb_loop", a, at, 1f, dir, true);
                    }
                }

                for (int b = 0; b < RaidSimulation.H1BeadN; b++)
                {
                    int o = RaidSimulation.H1Bead + b * RaidSimulation.H1BeadW, st = w[o];

                    if (st <= 0)
                    {
                        continue;
                    }

                    var at = A.ScreenAt(NabelArena.ToWorld(w[o + 2], w[o + 3]), w[o + 4]);
                    float a = H1Age(w[o + 1]);

                    if (st == RaidSimulation.H1BeadBase)
                    {
                        A.NfDraw("wx_h1_bead_start", a, at, 1f, 1, false);
                        A.NfDraw("wx_h1_bead_light", a, SmPt(w[o + 2], w[o + 3]), 1f, 1, true);
                    }
                    else if (st == RaidSimulation.H1BeadWait)
                    {
                        A.NfDraw("wx_h1_bead_loop", a, at, 1f, 1, true);
                        A.NfDraw("wx_h1_bead_light", a + .18f, SmPt(w[o + 2], w[o + 3]), 1f, 1, true);
                    }
                    else if (st == RaidSimulation.H1BeadRoot)
                    {
                        A.NfDraw("wx_h1_bead_follow", a, at, 1f, 1, true);
                    }
                    else
                    {
                        A.NfDraw("wx_h1_bead_end", a, at, 1f, 1, false);
                    }
                }

                int cs = w[RaidSimulation.H1Circle];

                if (cs > 0)
                {
                    float a = H1Age(w[RaidSimulation.H1Circle + 1]);
                    Vector2 at;
                    PlayerState p = null;

                    if (cs == 1)
                    {
                        for (int i = 0; i < A.sim.Players.Count; i++)
                        {
                            if (A.sim.Players[i].Id == w[RaidSimulation.H1Circle + 2])
                            {
                                p = A.sim.Players[i]; // following the target (z 70) until the release
                            }
                        }
                    }

                    at = p != null
                        ? A.ScreenAt(p.Position, 70f)
                        : A.ScreenAt(NabelArena.ToWorld(w[RaidSimulation.H1Circle + 3], w[RaidSimulation.H1Circle + 4]), 70f);
                    float exp = RaidSimulation.H1CircleExp / 1000f;

                    if (a < .53f)
                    {
                        A.NfDraw("wx_h1_circle_start", a, at, 1f, 1, false);
                    }
                    else if (a < exp)
                    {
                        A.NfDraw("wx_h1_circle_loop", a - .53f, at, 1f, 1, true);
                    }
                    else
                    {
                        A.NfDraw("wx_h1_circle_end", a - exp, at, 1f, 1, false);
                    }
                }

                if (w[RaidSimulation.H1Act] == RaidSimulation.H1ActA11)
                {
                    int ms = A.sim.H1ActMs(A.PresentationVisualTick);

                    if (ms >= 4100 && ms < 5400)
                    {
                        A.NfDraw(
                            "wx_h1_land_front",
                            (ms - 4100) / 1000f,
                            SmPt(w[RaidSimulation.H1PostX], w[RaidSimulation.H1PostY]),
                            1f,
                            A.sim.NabelBossFacing,
                            false);
                    }
                }
            }
        }
    }
}
