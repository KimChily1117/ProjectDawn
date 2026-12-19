using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 11: Nabel phase-1 heat main "작열 2" (HEAT_PATTERN_1; server RaidSimulation.NabelHeatMain2.cs, art
    //  Tools/ImportNabelP1WeatherArt.py ids wx_h2_*, spec Research/nabel-p1-20261121/SPEC-HEAT-2.md). Everything comes from sim.NabelP1Wx
    //  (live display list) and the players. Original art: bluebarrier HexagonStartBack_07 / StartFront_00 / LoopBack_00 / LoopFront_00 / Exp_02
    //  (0.7), stackcountdisplay Slot / Icon, bottomexp PlillarExFire start / loop / exp, punchwave PunchImpactWaveFire_00 + SideFire_00,
    //  maplineattack GravityLineFire ready / attack, nabelpassive LineAttack_00 (rush heads, also attack_19's rush), doughnutexp DoughnutExFire
    //  inner / outer at the maker's o:inner_n / o:outer_n scales, etc_34 BigBoom FinishExGravity back / bottom (50 %); the custom controller's
    //  walls = the weather wall art (wx_heat_start / wx_heat_loop) turned by their angle. Warnings (SimpleWarning, source sizes / times):
    //  attack_19 violet BOX 2000 x 120 (1000 / 200), etc_29 red BOX 1330 x 300 at -50 (4500 / 200), nabelpassive PunchWave BOX 840 x 210 at +80
    //  (2040 / 200; violet for is_parrying), FireRushReady red BOX 3000 x 100 (1800 / 100), etc_34 VIOLET CIRCLE 800 (830 / 200), doughnutmaker
    //  rings (2000 / 200). Not drawn: magic circle / normal-map objects, screen flashes, the MassDomeExp rings, the barrier hit flash.
    //  No allocation per frame.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            float H2Age(int tick) => (A.PresentationVisualTick - tick) / 60f;
            static readonly float[] H2DnInnerScale = { .1f, .7f, 1.3f, 2f, 2.5f }, H2DnOuterScale = { .4f, .7f, 1f, 1.27f, 1.7f };

            void DrawNabelH2Floor(int[] w)
            {
                if (w == null || w.Length < RaidSimulation.WxLen)
                {
                    return;
                }

                int act = w[RaidSimulation.H2Act], ms = act >= 0 ? A.sim.H2ActMs(A.PresentationVisualTick) : -1;
                var boss = A.ScreenPoint(A.sim.Boss.Position);

                if (act == RaidSimulation.H2ActA19 && ms >= 2760)
                {
                    A.DrawSimpleWarningBox(boss, 2000, 120 * .29f, (ms - 2760) / 1000f, 1f, .2f, 1);
                }

                if (act == RaidSimulation.H2E29 && ms >= 1500)
                {
                    A.DrawSimpleWarningBox(
                        boss + new Vector2(-50 * A.sim.NabelBossFacing, 0),
                        1330,
                        300 * .29f,
                        (ms - 1500) / 1000f,
                        4.5f,
                        .2f,
                        0);
                }

                if (act == RaidSimulation.H2E34 && ms >= 8100)
                {
                    A.DrawSimpleWarningCircle(
                        SmPt(RaidSimulation.NabelP1MapCenterX, RaidSimulation.H2CenterY),
                        800,
                        (ms - 8100) / 1000f,
                        .83f,
                        .2f,
                        1);
                }

                if (act == RaidSimulation.H2E34 && ms >= 8930 && ms < 10200)
                {
                    A.NfDraw("wx_h2_boom_bottom", (ms - 8930) / 1000f, boss, 1f, A.sim.NabelBossFacing, false);
                }

                // doughnutmaker warnings (Warning1..4) and DoughnutExp art (Create1..4)
                int dn = w[RaidSimulation.H2Dn + 2];

                if (dn >= 0)
                {
                    var c = SmPt(w[RaidSimulation.H2Dn], w[RaidSimulation.H2Dn + 1]);
                    float a = H2Age(dn);
                    // PROJECT RULE: only the next impact owns the warning fill.
                    // The previous explosion can play out without filling the new gaps.
                    float period = RaidSimulation.H2WarningPeriodMs * .001f;
                    int wave = Mathf.FloorToInt(a / period);
                    if (wave >= 0 && wave < RaidSimulation.H2DnRings.Length)
                    {
                        int mask = 0;
                        foreach (int band in RaidSimulation.H2DnRings[wave]) mask |= 1 << band;
                        for (int n = 0; mask != 0; n++)
                        {
                            if ((mask & (1 << n)) == 0) continue;
                            int first = n;
                            mask &= ~(1 << n);
                            while ((mask & (1 << (n + 1))) != 0) mask &= ~(1 << ++n);
                            int outer = RaidSimulation.H2WarningDiameter(n);
                            float age = a - wave * period;
                            if (first == 0) A.DrawSimpleWarningCircle(c, outer, age, period, 0, 0);
                            else A.DrawSimpleWarningRing(c, outer, RaidSimulation.H2WarningDiameter(first - 1), age, period, 0, 0);
                        }
                    }

                    for (int f = 0; f < 4; f++)
                    {
                        float e = a - period * (f + 1);

                        if (e < 0 || e > 1.1f)
                        {
                            continue;
                        }

                        var rings = RaidSimulation.H2DnRings[f];

                        for (int r = 0; r < rings.Length; r++)
                        {
                            int n = rings[r];
                            A.NfDraw("wx_h2_donut_inner", e, c, H2DnInnerScale[n], 1, false);
                            A.NfDraw("wx_h2_donut_outer", e, c, H2DnOuterScale[n], 1, false);
                        }
                    }
                }

                // bottomexps
                for (int m = 0; m < 2; m++)
                {
                    for (int j = 0; j < 10; j++)
                    {
                        float x, y;
                        int st, born;

                        if (!A.sim.H2MakeLineObj(m, j, out x, out y, out st, out born))
                        {
                            continue;
                        }

                        if (A.PresentationVisualTick < born)
                        {
                            continue;
                        }

                        H2DrawBexp(x, y, 1f, st);
                    }
                }

                for (int n = 0; n < 2; n++)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        float x, y;
                        int st;

                        if (!A.sim.H2LineExpObj(n, k, out x, out y, out st))
                        {
                            continue;
                        }

                        H2DrawBexp(x, y, .65f / .7f, st);
                    }
                }

                // punch waves
                int bp = w[RaidSimulation.H2Bp + 3];

                if (bp >= 0)
                {
                    float a = H2Age(bp);
                    var at = SmPt(w[RaidSimulation.H2Bp], w[RaidSimulation.H2Bp + 1]);
                    int d = w[RaidSimulation.H2Bp + 2];

                    if (a < 1.8f)
                    {
                        A.NfDraw("wx_h2_punch_side", a, at, 1f, d, false);
                        A.NfDraw("wx_h2_punch_center", a, at, 1f, d, false);
                    }
                }

                for (int f = 0; f < 4; f++)
                {
                    float x, y;
                    int d, born;
                    bool violet;

                    if (!A.sim.H2SmallPunch(f, out x, out y, out d, out violet, out born))
                    {
                        continue;
                    }

                    float a = H2Age(born);
                    var at = SmPt(x, y);

                    if (a >= .6f)
                    {
                        A.DrawSimpleWarningBox(at + new Vector2(420 * d, 0), 840, 210 * .29f, a - .6f, 2.04f, .2f, violet ? 1 : 0);
                    }

                    float p = a - RaidSimulation.H2PunchMs / 1000f;

                    if (p >= 0 && p < 1.8f)
                    {
                        A.NfDraw("wx_h2_punch_side", p, at, .7f, d, false);
                        A.NfDraw("wx_h2_punch_center", p, at, .7f, d, false);
                    }
                }

                // maplineattack lines (linemaker VerticalLine_2, angle -90 from y - 500)
                for (int k = 0; k < 7; k++)
                {
                    float x, age;

                    if (!A.sim.H2LineAt(k, A.PresentationVisualTick, out x, out age))
                    {
                        continue;
                    }

                    var at = SmPt(x, w[RaidSimulation.H2TargetY] - 500);
                    var mm = GUI.matrix;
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

                // etc_8 fire rushes
                for (int k = 0; k < 8; k++)
                {
                    ProjectDawn.Combat.RaidVector a, b;
                    float age;

                    if (!A.sim.H2RushAt(k, A.PresentationVisualTick, out a, out b, out age))
                    {
                        continue;
                    }

                    var sa = SmPt(a.x, a.y);
                    var sb = SmPt(b.x, b.y);
                    float ang = Mathf.Atan2(sb.y - sa.y, sb.x - sa.x) * Mathf.Rad2Deg;
                    var mm = GUI.matrix;
                    float ready = RaidSimulation.H2RushReadyMs / 1000f;

                    if (age < ready + .1f)
                    {
                        RotateLocal(ang, sa);
                        A.DrawSimpleWarningBox(sa + new Vector2(1500, 0), 3000, 100, age, ready, .1f, 0);
                        GUI.matrix = mm;
                    }

                    float mv = age - ready;

                    if (mv >= 0)
                    {
                        var head = Vector2.Lerp(
                            sa,
                            sb,
                            Mathf.Min(
                                1f,
                                mv * RaidSimulation.H2RushSpeed / Mathf.Max(
                                    1f,
                                    Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)))));
                        RotateLocal(ang, head);
                        A.NfDraw("wx_h2_rush_crack", mv, head, 1f, 1, false);
                        A.NfDraw("wx_h2_rush_line", mv, head, 1f, 1, true);
                        GUI.matrix = mm;
                    }
                }
            }

            void H2DrawBexp(float x, float y, float k, int startTick)
            {
                float a = H2Age(startTick);

                if (a < 0)
                {
                    return;
                }

                var at = SmPt(x, y);
                float s0 = RaidSimulation.H2BexpStartMs / 1000f, s1 = s0 + RaidSimulation.H2BexpLoopMs / 1000f;

                if (a < s0)
                {
                    A.NfDraw("wx_h2_bexp_start", a, at, k, 1, false);
                }
                else if (a < s1)
                {
                    A.NfDraw("wx_h2_bexp_loop", a - s0, at, k, 1, false);
                }
                else if (a < s1 + 1.08f)
                {
                    A.NfDraw("wx_h2_bexp_exp", a - s1, at, k, 1, false);
                }
            }

            void DrawNabelH2Front(int[] w)
            {
                if (w == null || w.Length < RaidSimulation.WxLen)
                {
                    return;
                }

                for (int k = 0; k < RaidSimulation.H2WallN; k++)
                {
                    int o = RaidSimulation.H2Wall + k * RaidSimulation.H2WallW, st = w[o];

                    if (st <= 0 || st == RaidSimulation.H2WallEnd)
                    {
                        continue;
                    }

                    var at = SmPt(w[o + 3], w[o + 4]);
                    float a = H2Age(w[o + 1]);
                    bool start = st == RaidSimulation.H2WallStart;
                    var m = GUI.matrix;
                    RotateLocal(-w[o + 2] / 100f, at);
                    A.NfDraw(start ? "wx_heat_start" : "wx_heat_loop", a, at, 1f, 1, !start);
                    GUI.matrix = m;
                }

                int act = w[RaidSimulation.H2Act];

                if (act == RaidSimulation.H2ActA19)
                {
                    int ms = A.sim.H2ActMs(A.PresentationVisualTick);

                    if (ms >= 3800 && ms < 4480)
                    {
                        A.NfDraw("wx_h2_rush_line", (ms - 3800) / 1000f, A.ScreenAt(A.sim.Boss.Position, 15f), 1f, 1, true);
                    }
                }

                if (act == RaidSimulation.H2E34)
                {
                    int ms = A.sim.H2ActMs(A.PresentationVisualTick);

                    if (ms >= 8930 && ms < 10200)
                    {
                        A.NfDraw(
                            "wx_h2_boom_back",
                            (ms - 8930) / 1000f,
                            A.ScreenPoint(A.sim.Boss.Position),
                            1f,
                            A.sim.NabelBossFacing,
                            false);
                    }
                }

                for (int i = 0; i < A.sim.Players.Count; i++)
                {
                    var p = A.sim.Players[i];
                    int o;
                    var bw = A.sim.H2BarRec(p.Id, out o);

                    if (bw == null)
                    {
                        continue;
                    }

                    int st = bw[o];

                    if (st <= 0)
                    {
                        continue; // 2026-12-06 guest slots too (12-player interfere)
                    }

                    float a = H2Age(bw[o + 1]);
                    var at = A.ScreenAt(p.Position, 55f);

                    if (st == RaidSimulation.H2BarStart)
                    {
                        A.NfDraw("wx_h2_bar_start_back", a, at, 1f, 1, false);
                        A.NfDraw("wx_h2_bar_start_front", a - .06f, at, 1f, 1, false);
                    }
                    else if (st == RaidSimulation.H2BarEnd)
                    {
                        A.NfDraw("wx_h2_bar_end", a, at, 1f, 1, false);
                    }
                    else
                    {
                        A.NfDraw("wx_h2_bar_loop_back", a, at, 1f, 1, true);
                        A.NfDraw("wx_h2_bar_loop_front", a, at, 1f, 1, true);
                    }

                    if (st == RaidSimulation.H2BarEnd)
                    {
                        continue;
                    }

                    var top = A.ScreenAt(p.Position, 160f);
                    int stack = bw[o + 2]; // stackcountdisplay: max 3 -> start_x -12, offset 12
                    for (int s = 0; s < RaidSimulation.H2BarMax; s++)
                    {
                        var sp = top + new Vector2((-12 + 12 * s) * A.MapFitY, 0);
                        A.NfDraw("wx_h2_stack_slot", 0, sp, 1f, 1, true);

                        if (s < stack)
                        {
                            A.NfDraw("wx_h2_stack_icon", 0, sp, 1f, 1, true);
                        }
                    }
                }
            }
        }
    }
}
