using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 13: Nabel phase-1 rain mains -- 전류 폭우 (WATER_MAIN_1) / 내려치는 빛 (WATER_MAIN_2); server RaidSimulation.NabelWaterMain.cs,
    //  specs Research/nabel-p1-20261121/SPEC-WATER-1.md / SPEC-WATER-2.md. Reads sim.NabelP1Wx (live display list: DawnRaidTransport copies the
    //  whole array) and the players. Only the original SimpleWarning art (RaidDemoApp.SimpleWarning.cs) with the source sizes / times / colours:
    //  spear CreateWarning YELLOW CIRCLE 300 (wait - 200 / 200, following the target until wait x 0.8), warningmark W1 VIOLET 360 (no gauge,
    //  BG ALPHA 0, 1300 / 200) + 500 (1800 / 200), warningmark W0 Clositer_Red 240 (no gauge, 1400 / 200) + 400 (2350 / 200), etc_54 BOX
    //  1000 x 160 (1300 / 200), etc_55 BOX 800 x 190 at PARENT 20 (2000 / 200). The object art (ShortSpear Thunder, SpearHitThunder,
    //  GravityCircleSmallThunder, punchwave Thunder, RingLightning rings, landing / leap effects, magic circle, rain screen effect) is not imported
    //  yet -> not drawn (no stand-ins). No allocation per frame.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            // 2026-12-10 (user: 내려치는 빛 구체 놓을 곳 노란 화살표 가이드 없음). patternbigthunder base.act (p1-weather-objs-dump.txt):
            //  f0 Warning CustomWarningNabelYellow_00 at the tile (BOTTOM, IS WARNING); f1 (100 ms) an arrow TileElectricalConductNotic_<Left|Right|Up|Down>
            //  for each neighbour tile (x -/+ 1, y -/+ 1) in WetLoop (IS ETC ACTION 2); CheckLeft.. every 100 ms: that neighbour in action 0 -> the
            //  arrow is deleted (never made again); Attack f0 DeleteArrow. The arrow points where the gravity ball must go to cut the conduction.
            //  프로젝트 해석: "WetLoop" = RainTileWet (the sim keeps no WetStart / WetLoop split); "action 0" = not wet.
            readonly int[] btGuideStart = { -1, -1, -1 };
            readonly int[] btGuideMask = new int[3];
            static readonly string[] BtArrow = { "wx_w_bt_left", "wx_w_bt_right", "wx_w_bt_up", "wx_w_bt_down" };
            static readonly int[] BtDx = { -1, 1, 0, 0 }, BtDy = { 0, 0, -1, 1 };

            void DrawBigThunderGuide(int k, int tile, int startTick, ProjectDawn.Combat.RaidVector at, float age)
            {
                var pt = SmPt(at.x, at.y);
                A.NfDraw("wx_w_bt_warn", age, pt, 1f, 1, false);

                if (age < .1f || tile < 0)
                {
                    return;
                }

                int x0 = tile % RaidSimulation.RainCols, y0 = tile / RaidSimulation.RainCols;

                if (btGuideStart[k] != startTick)
                { // f1: arrows towards the wet neighbours at this moment
                    btGuideStart[k] = startTick;
                    btGuideMask[k] = 0;

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x0 + BtDx[d], ny = y0 + BtDy[d];

                        if (nx >= 0 && nx < RaidSimulation.RainCols && ny >= 0 && ny < RaidSimulation.RainRows && A.sim.RainTileWet(nx + ny * RaidSimulation.RainCols))
                        {
                            btGuideMask[k] |= 1 << d;
                        }
                    }
                }

                for (int d = 0; d < 4; d++)
                {
                    if ((btGuideMask[k] & (1 << d)) == 0)
                    {
                        continue;
                    }

                    int nx = x0 + BtDx[d], ny = y0 + BtDy[d];

                    if (!A.sim.RainTileWet(nx + ny * RaidSimulation.RainCols))
                    { // CheckLeft..: the neighbour left WetLoop -> DeleteLeftArrow (not made again)
                        btGuideMask[k] &= ~(1 << d);
                        continue;
                    }

                    A.NfDraw(BtArrow[d], age - .1f, pt, 1f, 1, true);
                }
            }

            void WDrawCircle(Vector2 at, float age, float exp)
            { // smallscreencircle Thunder: Start (frame 6) -> Loop -> End at exp_time
                if (age < 0)
                {
                    return;
                }

                if (age < exp)
                {
                    A.NfDraw(age < .4f ? "wx_w_sc_start" : "wx_w_sc_loop", age < .4f ? age : age - .4f, at, 1f, 1, age >= .4f);
                }
                else
                {
                    A.NfDraw("wx_w_sc_end", age - exp, at, 1f, 1, false);
                }
            }

            void DrawNabelWaterFloor(int[] w)
            {
                if (w == null || w.Length < RaidSimulation.WxLen)
                {
                    return;
                }

                float now = A.PresentationVisualTick;

                // 전류 폭우: thunder spears
                for (int k = 0; k < 2; k++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    float age;

                    if (!A.sim.NabelW1SpearAt(k, now, out at, out age))
                    {
                        continue;
                    }

                    float a = age - RaidSimulation.WSpearStartMs / 1000f, t = (RaidSimulation.WSpearWait - 200) / 1000f;

                    if (a < 0)
                    {
                        continue;
                    }

                    A.DrawSimpleWarningCircle(SmPt(at.x, at.y), 300, a, t, .2f, 4);
                }

                int m = w[RaidSimulation.W1Mark];

                if (m >= 0 && w[RaidSimulation.W1Act] == RaidSimulation.WA23)
                {
                    var c = SmPt(w[RaidSimulation.W1Mark + 1], w[RaidSimulation.W1Mark + 2]);
                    float a = (now - w[RaidSimulation.W1Mark + 3]) / 60f;
                    A.DrawSimpleWarningCircle(c, 360, a, 1.3f, .2f, 1, true);
                    A.DrawSimpleWarningCircle(c, 500, a, 1.8f, .2f, 1);
                }

                // 내려치는 빛
                int act = w[RaidSimulation.W2Act];
                int r = w[RaidSimulation.W2Mark];

                if (r >= 0 && act == RaidSimulation.WE50)
                {
                    var c = SmPt(w[RaidSimulation.W2Mark + 1], w[RaidSimulation.W2Mark + 2]);
                    float a = (now - w[RaidSimulation.W2Mark + 3]) / 60f;
                    A.DrawSimpleWarningCircle(c, 240, a, 1.4f, .2f, 0, true);
                    A.DrawSimpleWarningCircle(c, 400, a, 2.35f, .2f, 0);
                }

                if (act == RaidSimulation.WE54)
                {
                    int ms = A.sim.WActMs(RaidSimulation.W2Act, now), f2 = RaidSimulation.F54[2];

                    if (ms >= f2)
                    {
                        A.DrawSimpleWarningBox(A.ScreenPoint(A.sim.Boss.Position), 1000, 160 * .29f, (ms - f2) / 1000f, 1.3f, .2f, 0);
                    }
                }

                // round 14 (original art wx_w_*, Tools/ImportNabelP1WeatherArt.py): spears, small screen circles, punch, big thunders, beads, gravity balls
                for (int k = 0; k < 2; k++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    float age;

                    if (!A.sim.NabelW1SpearAt(k, now, out at, out age))
                    {
                        continue;
                    }

                    var sp = SmPt(at.x, at.y);
                    float t0 = RaidSimulation.WSpearStartMs / 1000f,
                        t1 = t0 + RaidSimulation.WSpearWait / 1000f,
                        t2 = t1 + RaidSimulation.WSpearShootMs / 1000f;
                    var up = A.ScreenAt(NabelArena.ToWorld(at.x, at.y), 180f);

                    if (age < t0)
                    {
                        A.NfDraw("wx_w_spear_ready", age, up, 1f, 1, false);
                    }
                    else if (age < t1)
                    {
                        A.NfDraw("wx_w_spear_loop", age - t0, up, 1f, 1, true);
                    }
                    else if (age < t2)
                    {
                        A.NfDraw("wx_w_spear_shoot", age - t1, up, 1f, 1, false);
                    }
                    else
                    {
                        A.NfDraw("wx_w_spear_hit", age - t2, sp, 1f, 1, false);
                    }
                }

                for (int n = 0, nmax = A.sim.W1CircleMax; n < nmax; n++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    int st;

                    if (!A.sim.NabelW1CircleAt(n, out at, out st))
                    {
                        continue; /* 2026-12-06 up to twelve (interfere) */
                    }

                    WDrawCircle(SmPt(at.x, at.y), (now - st) / 60f, 1.8f);
                }

                for (int c = 0; c < 6; c++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    float age;

                    if (!A.sim.NabelW2CircleAt(c, now, out at, out age))
                    {
                        continue;
                    }

                    WDrawCircle(SmPt(at.x, at.y), age, RaidSimulation.W2ScExp[c] / 1000f);
                }

                int pw = w[RaidSimulation.W2Pw + 3];

                if (pw >= 0)
                {
                    float a = (now - pw) / 60f;
                    var at = SmPt(w[RaidSimulation.W2Pw], w[RaidSimulation.W2Pw + 1]);
                    int d = w[RaidSimulation.W2Pw + 2];

                    if (a < 1.8f)
                    {
                        A.NfDraw("wx_w_punch_side", a, at, .6f, d, false);
                        A.NfDraw("wx_w_punch_center", a, at, .6f, d, false);
                    }
                }

                int dep = w[RaidSimulation.W2Deploy];

                if (dep != 0)
                {
                    for (int i = 0; i < 15; i++)
                    {
                        if ((dep & (1 << i)) != 0 && A.sim.RainTileWet(i))
                        {
                            var c = RaidSimulation.RainTilePx(i);
                            A.NfDraw("wx_w_gb_deploy", now / 60f, SmPt(c.x, c.y), 1f, 1, true);
                        }
                    }
                }

                for (int k = 0; k < 3; k++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    int st;

                    if (A.sim.NabelW2BigAt(k, out at, out st))
                    {
                        float a = (now - st) / 60f - RaidSimulation.BigWaitMs / 1000f;

                        if (a >= 0)
                        {
                            A.NfDraw("wx_w_big_stroke", a, SmPt(at.x, at.y), 1f, 1, false);
                        }
                        else
                        {
                            DrawBigThunderGuide(k, w[RaidSimulation.W2Big + k * 2], st, at, a + RaidSimulation.BigWaitMs / 1000f);
                        }
                    }

                    if (A.sim.NabelW2BeadAt(k, out at, out st))
                    {
                        float a = (now - st) / 60f, s0 = RaidSimulation.BeadStartMs / 1000f;
                        var up = A.ScreenAt(NabelArena.ToWorld(at.x, at.y), 100f);

                        if (a < s0)
                        {
                            A.NfDraw("wx_w_bead_start", a, up, 1f, 1, false);
                        }
                        else
                        {
                            A.NfDraw("wx_w_bead_wait", a - s0, up, 1f, 1, true);
                        }
                    }
                }

                for (int g = 0; g < RaidSimulation.W2GbN; g++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    int st, stTick, seat;

                    if (!A.sim.NabelW2BallAt(g, out at, out st, out stTick, out seat))
                    {
                        continue;
                    }

                    float a = (now - stTick) / 60f;

                    if (st == RaidSimulation.GbSet)
                    {
                        A.DrawSimpleWarningCircle(
                            SmPt(at.x, at.y),
                            160,
                            a,
                            RaidSimulation.GbSetMs / 1000f,
                            .2f,
                            3); // CreateGreen CIRCLE 160 (8000 / 200)
                    }

                    var pos = st == RaidSimulation.GbFollow ? A.ScreenAt(NabelArena.ToWorld(at.x, at.y), 100f) : SmPt(at.x, at.y);

                    if (st == RaidSimulation.GbStart)
                    {
                        A.NfDraw("wx_w_gb_start", a, pos, .4f, 1, false);
                    }
                    else if (st == RaidSimulation.GbFollow)
                    {
                        A.NfDraw("wx_w_gb_follow", a, pos, .4f, 1, true);
                    }
                    else if (st == RaidSimulation.GbEnd)
                    {
                        if (a >= RaidSimulation.GbEndHitMs / 1000f - .06f)
                        {
                            A.NfDraw("wx_w_gb_exp", a - RaidSimulation.GbEndHitMs / 1000f + .06f, pos, .4f, 1, false);
                        }
                        else
                        {
                            A.NfDraw("wx_w_gb_loop", a, pos, .4f, 1, true);
                        }
                    }
                    else if (st != RaidSimulation.GbConduct || a < 1.2f)
                    {
                        A.NfDraw("wx_w_gb_loop", a, pos, .4f, 1, true);
                    }
                }

                // round 15: ridables / beads (beads only for riders: TARGET CLIENT SET VISIBLITY), maplineattack Thunder, rain cloud, landing / leap, RingLightning
                int me = A.net != null ? A.net.LocalPlayerId : -1;
                bool riding = A.sim.NabelW1RiderOf(me) >= 0;

                for (int ri = 0; ri < RaidSimulation.RdN; ri++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    int st, stT, seat, eat;

                    if (!A.sim.NabelW1RidableAt(ri, out at, out st, out stT, out seat, out eat))
                    {
                        continue;
                    }

                    float a = (now - stT) / 60f;
                    var c = SmPt(at.x, at.y);

                    if (st == RaidSimulation.RdWarn)
                    {
                        A.DrawSimpleWarningCircle(c, 250, a, 1.9f, .2f, 1);
                    }
                    else if (st == RaidSimulation.RdLand)
                    {
                        A.NfDraw(
                            "wx_w_rd_land",
                            a,
                            A.ScreenAt(NabelArena.ToWorld(at.x, at.y), 70f + 50f * Mathf.Clamp01(a / .36f)),
                            .8f,
                            1,
                            false);
                    }
                    else if (st == RaidSimulation.RdShoot)
                    {
                        A.NfDraw("wx_w_rd_last", a, A.ScreenAt(NabelArena.ToWorld(at.x, at.y), 120f), .96f, 1, false);
                    }
                    else
                    {
                        if (seat < 0)
                        {
                            A.DrawSimpleWarningCircleAlpha(c, 150, a, 99f, .2f, 3, 0f, 125f / 255f);
                        }

                        A.NfDraw("wx_w_rd_stay", now / 60f, A.ScreenAt(NabelArena.ToWorld(at.x, at.y), 120f), .8f, 1, true);
                    }
                }

                if (riding)
                {
                    for (int b = 0; b < RaidSimulation.BdN; b++)
                    {
                        ProjectDawn.Combat.RaidVector at;
                        int st, stT;

                        if (!A.sim.NabelW1BeadAt(b, out at, out st, out stT))
                        {
                            continue;
                        }

                        float a = (now - stT) / 60f;
                        var up = A.ScreenAt(NabelArena.ToWorld(at.x, at.y), 50f);
                        A.NfDraw(
                            st == RaidSimulation.BdStart ? "wx_w_bd_start" : st == RaidSimulation.BdLoop ? "wx_w_bd_loop" : "wx_w_bd_eat",
                            a,
                            up,
                            1f,
                            1,
                            st == RaidSimulation.BdLoop);
                    }
                }

                for (int k = 0; k < RaidSimulation.WLineN; k++)
                {
                    ProjectDawn.Combat.RaidVector at;
                    int ang;
                    float ra, aa;

                    if (!A.sim.NabelW2LineAt(k, now, out at, out ang, out ra, out aa))
                    {
                        continue;
                    }

                    var lp = SmPt(at.x, at.y);
                    var mm = GUI.matrix;
                    RotateLocal(ang, lp);

                    if (aa >= 0)
                    {
                        A.NfDraw("wx_w_line_attack", aa, lp, 1f, 1, false);
                    }
                    else if (ra < RaidSimulation.WLineReadyMs / 1000f)
                    {
                        A.NfDraw("wx_w_line_ready", ra, lp, 1f, 1, false);
                    }
                    else
                    {
                        A.NfDraw("wx_w_line_loop", ra, lp, 1f, 1, true);
                    }

                    GUI.matrix = mm;
                }

                if (act == RaidSimulation.WA26)
                {
                    int ms = A.sim.WActMs(RaidSimulation.W2Act, now);
                    A.NfDraw("wx_w_raincloud", ms / 1000f, A.ScreenAt(A.sim.Boss.Position, 200f), 1.5f, A.sim.NabelBossFacing, true);
                } // Rain: RainCloudSpark_00 150 %, z 200
                if (act == RaidSimulation.WE50 || w[RaidSimulation.W1Act] == RaidSimulation.WA23)
                {
                    int slot = act == RaidSimulation.WE50 ? RaidSimulation.W2Act : RaidSimulation.W1Act;
                    int[] f = act == RaidSimulation.WE50 ? RaidSimulation.F50 : RaidSimulation.F23;
                    int ms = A.sim.WActMs(slot, now);

                    if (ms >= f[1] && ms < f[1] + 1000)
                    {
                        var b0 = A.ScreenPoint(A.sim.Boss.Position);
                        A.NfDraw("wx_w_leap1", (ms - f[1]) / 1000f, b0, 1f, A.sim.NabelBossFacing, false);
                    }

                    if (ms >= f[4] && ms < f[4] + 1200)
                    {
                        var b0 = A.ScreenPoint(A.sim.Boss.Position);
                        A.NfDraw("wx_w_landing0", (ms - f[4]) / 1000f, b0, 1f, A.sim.NabelBossFacing, false);
                        A.NfDraw("wx_w_landing7", (ms - f[4]) / 1000f, b0, 1f, A.sim.NabelBossFacing, false);
                    }
                }

                int ring = w[RaidSimulation.W1Ring];

                if (ring >= 0)
                {
                    float a = (now - ring) / 60f;

                    for (int f = 0; f < 30; f += 5)
                    {
                        float e = a - f * .15f;

                        if (e >= 0 && e < 1.74f)
                        {
                            A.NfDraw("wx_w_ring", e, A.ScreenPoint(A.sim.Boss.Position), 1f, 1, false);
                        }
                    }
                } // generator rings drawn at the centre only
                if (act == RaidSimulation.WE55)
                {
                    int ms = A.sim.WActMs(RaidSimulation.W2Act, now), f3 = RaidSimulation.F55[3];

                    if (ms >= f3)
                    {
                        A.DrawSimpleWarningBox(
                            A.ScreenPoint(A.sim.Boss.Position) + new Vector2(20 * A.sim.NabelBossFacing * A.MapFitY, 0),
                            800,
                            190 * .29f,
                            (ms - f3) / 1000f,
                            2f,
                            .2f,
                            0);
                    }
                }
            }
        }
    }
}
