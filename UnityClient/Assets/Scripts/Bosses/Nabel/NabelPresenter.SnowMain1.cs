using UnityEngine;
using RV = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-11-21 round 4: Nabel phase-1 snow main "혹한의 회랑" (server RaidSimulation.NabelSnowMain1.cs, art Tools/ImportNabelP1WeatherArt.py
    //  ids wx_sm_*). Everything is read from sim.NabelP1Wx (copied to the live display by DawnRaidTransport), the boss and the players.
    //  Original art: ice pillar Start / Loop / End + RingIce, fallattack AttackFall011_14 / _00, IceWindEatBead Start / Loop / End,
    //  BottomAttack IceThorns_02 / _00, IceThornRingMaker 7500ms IceThorns, WindCoverEffect Loop (+ Strong), LongSpear Ice Ready / Shoot,
    //  MapLineAttack Ice Ready / Attack, NabelPassive LineAttack / Crack, Laser Core / GravityLineIce_Laser07, FireShooter Loop.
    //  Warnings: the original SimpleWarning layers (RaidDemoApp.SimpleWarning.cs) with the data's sizes, times and colours.
    //  PROJECT INTERPRETATION (프로젝트 해석): SIMPLE WARNING AREA GENERATOR (30 / 24 random thorns in a 400 box, ArcRing counts) is drawn as a
    //  fixed pattern of copies; the remaining-count UI (NUMBERSET 14 - eat, MonsterFace 2527 gauge) is a text label under the weather slot
    //  (the engine UI art and the POS 13 -38 anchor are not identified); boss body ANIs of these actions are not imported yet (the boss
    //  keeps its idle clip).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            string nabelSm1CountText;
            int nabelSm1CountShown = -1;

            bool NabelSm1Show(int[] w) => w != null
                && w.Length >= RaidSimulation.WxLen
                && w[RaidSimulation.WxWeather] == RaidSimulation.NabelWeatherSnow;

            Vector2 SmPt(float x, float y) => A.ScreenPoint(NabelArena.ToWorld(x, y));

            float SmAge(int born) => (A.PresentationVisualTick - born) / 60f;

            // floor pass (from DrawNabelWeatherFloor)
            void DrawNabelSm1Floor(int[] w)
            {
                if (!NabelSm1Show(w))
                {
                    return;
                }

                float tick = A.PresentationVisualTick;

                for (int k = 0; k < 2; k++)
                {
                    int o = RaidSimulation.SmPil + k * 5;

                    if (w[o + 4] == 0)
                    {
                        continue;
                    }

                    float a = SmAge(w[o + 2]);
                    var at = SmPt(w[o], w[o + 1]);

                    if (a < RaidSimulation.SmPillarDelayMs / 1000f)
                    {
                        A.DrawSimpleWarningCircle(at, 380, a, RaidSimulation.SmPillarDelayMs / 1000f, 0, 4); // YELLOW 380, TIME 3100
                    }

                    float s = a - (RaidSimulation.SmPillarDelayMs + 200) / 1000f;

                    if (s >= 0 && s < 1f)
                    {
                        A.NfDraw("wx_sm_pillar_ring", s, at, 1f, 1, false);
                    }
                }

                for (int k = 0; k < 2; k++)
                {
                    RV px;
                    float age;

                    if (!A.sim.NabelSm1FlameAt(k, tick, out px, out age))
                    {
                        continue;
                    }

                    var at = SmPt(px.x, px.y);

                    if (age < RaidSimulation.SmFlameDelayMs / 1000f)
                    {
                        A.DrawSimpleWarningCircle(at, 500, age, RaidSimulation.SmFlameDelayMs / 1000f, 2f, 0);
                    }
                    else
                    {
                        A.NfDraw(
                            "wx_sm_fall_bottom",
                            age - RaidSimulation.SmFlameDelayMs / 1000f,
                            at + new Vector2(-20, -10),
                            1f,
                            1,
                            false);
                    }
                }

                for (int k = 0; k < 5; k++)
                {
                    RV px;
                    int dir;
                    float age;

                    if (!A.sim.NabelSm1ThornsAt(k, tick, out px, out dir, out age))
                    {
                        continue;
                    }

                    for (int g = 0; g < 9; g++)
                    {
                        A.NfDraw("wx_sm_thorn_bottom", age, SmPt(px.x + (g % 3 - 1) * 150, px.y + (g / 3 - 1) * 60), 1f, dir, false);
                    }
                }

                int act = w[RaidSimulation.SmAct], ms = act >= 0 ? A.sim.SmActMs(tick) : -1;
                var boss = SmPt(NabelArena.Px(A.sim.Boss.Position.x), NabelArena.Py(A.sim.Boss.Position.y));

                if (act == RaidSimulation.SmE71 && ms >= 2670)
                {
                    A.DrawSimpleWarningBox(boss, 1500, 500 * .29f, (ms - 2670) / 1000f, 1.4f, .2f, 0); // BOX 1500 x 500 JUMP MARK
                }

                if (act == RaidSimulation.SmE73 && ms >= 5330)
                {
                    A.DrawSimpleWarningBox(boss, 1500, 500 * .29f, (ms - 5330) / 1000f, 1.18f, .2f, 0);
                }

                if (act == RaidSimulation.SmE74 && ms >= 9870)
                {
                    A.DrawSimpleWarningCircle(
                        SmPt(RaidSimulation.NabelP1MapCenterX, RaidSimulation.NabelP1CenterY),
                        600,
                        (ms - 9870) / 1000f,
                        1.4f,
                        .2f,
                        1); // VIOLET 600
                }

                for (int k = 0; k < 11; k++)
                {
                    RV a, b;
                    float age;

                    if (!A.sim.NabelSm1RushAt(k, tick, out a, out b, out age))
                    {
                        continue;
                    }

                    Vector2 sa = SmPt(a.x, a.y), sb = SmPt(b.x, b.y), d = sb - sa;
                    float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    var m = GUI.matrix;

                    if (age < RaidSimulation.SmRushReadyMs / 1000f + .1f)
                    {
                        RotateLocal(ang, sa);
                        A.DrawSimpleWarningBox(sa + new Vector2(1500, 0), 3000, 100, age, RaidSimulation.SmRushReadyMs / 1000f, .1f, 0);
                        GUI.matrix = m;
                    }

                    float mv = age - RaidSimulation.SmRushReadyMs / 1000f;

                    if (mv >= 0)
                    {
                        float len = d.magnitude, s = Mathf.Min(len, mv * 7000f);
                        var head = sa + (len > 1 ? d / len : Vector2.right) * s;
                        RotateLocal(ang, head);
                        A.NfDraw("wx_sm_rush_crack", mv, head, 1f, 1, false);
                        A.NfDraw("wx_sm_rush_line", mv, head, 1f, 1, true);
                        GUI.matrix = m;
                    }
                }

                for (int sp = 0; sp < 9; sp++)
                {
                    RV px;
                    bool parry;
                    float age;

                    if (!A.sim.NabelSm1SpearAt(sp, tick, out px, out parry, out age))
                    {
                        continue;
                    }

                    int dir = w[RaidSimulation.SmSpDir];

                    if (age < (RaidSimulation.SmSpearWaitMs + 200) / 1000f)
                    {
                        A.DrawSimpleWarningBox(
                            SmPt(px.x + (20 + 1000) * dir, px.y),
                            2000,
                            80,
                            age,
                            (RaidSimulation.SmSpearWaitMs - 100) / 1000f,
                            .2f,
                            parry ? 1 : 0);
                    }
                }

                if (w[RaidSimulation.SmRing] >= 0)
                {
                    float age = SmAge(w[RaidSimulation.SmRing]);
                    DrawSm1Ring(age, false);
                }
            }

            // front pass (from DrawNabelWeatherFront)
            void DrawNabelSm1Front(int[] w)
            {
                if (!NabelSm1Show(w))
                {
                    return;
                }

                float tick = A.PresentationVisualTick;

                for (int k = 0; k < 2; k++)
                {
                    int o = RaidSimulation.SmPil + k * 5;

                    if (w[o + 4] == 0)
                    {
                        continue;
                    }

                    float a = SmAge(w[o + 2]) - RaidSimulation.SmPillarDelayMs / 1000f;

                    if (a < 0)
                    {
                        continue;
                    }

                    var at = SmPt(w[o], w[o + 1]);

                    if (w[o + 3] >= 0 && tick >= w[o + 3])
                    {
                        A.NfDraw("wx_sm_pillar_end", SmAge(w[o + 3]), at, .9f, 1, false);
                    }
                    else if (a < RaidSimulation.SmPillarStartMs / 1000f)
                    {
                        A.NfDraw("wx_sm_pillar_start", a, at, .9f, 1, false);
                    }
                    else
                    {
                        A.NfDraw("wx_sm_pillar_loop", a, at, .9f, 1, true);
                    }
                }

                for (int k = 0; k < 2; k++)
                {
                    RV px;
                    float age;

                    if (!A.sim.NabelSm1FlameAt(k, tick, out px, out age))
                    {
                        continue;
                    }

                    float t = age - RaidSimulation.SmFlameDelayMs / 1000f;

                    if (t < 0)
                    {
                        continue;
                    }

                    var at = SmPt(px.x, px.y);
                    A.NfDraw("wx_sm_fall_top", t, at + new Vector2(-20, -10), 1f, 1, false);

                    if (t > .15f)
                    {
                        A.NfDraw("wx_sm_fall_top", t - .15f, at + new Vector2(20, 5), 1f, 1, false);
                    }

                    if (t > .45f)
                    {
                        A.NfDraw("wx_sm_fall_top", t - .45f, at + new Vector2(-5, 5), 1f, 1, false);
                    }
                }

                for (int k = 0; k < 8; k++)
                {
                    RV px;
                    float age, eaten;

                    if (!A.sim.NabelSm1BeadAt(k, tick, out px, out age, out eaten))
                    {
                        continue;
                    }

                    var at = A.ScreenAt(NabelArena.ToWorld(px.x, px.y), 50);

                    if (eaten >= 0)
                    {
                        A.NfDraw("wx_sm_bead_end", eaten, at, 1f, 1, false);
                    }
                    else if (age < RaidSimulation.SmBeadStartMs / 1000f)
                    {
                        A.NfDraw("wx_sm_bead_start", age, at, 1f, 1, false);
                    }
                    else
                    {
                        A.DrawSimpleWarningCircleAt(SmPt(px.x, px.y), 160, 0, 1, 1, 3, true);
                        A.NfDraw("wx_sm_bead_loop", age, at, 1f, 1, true);
                    }
                }

                for (int k = 0; k < 5; k++)
                {
                    RV px;
                    int dir;
                    float age;

                    if (!A.sim.NabelSm1ThornsAt(k, tick, out px, out dir, out age))
                    {
                        continue;
                    }

                    for (int g = 0; g < 9; g++)
                    {
                        A.NfDraw("wx_sm_thorn_top", age, SmPt(px.x + (g % 3 - 1) * 150, px.y + (g / 3 - 1) * 60), 1f, dir, false);
                    }
                }

                for (int sp = 0; sp < 9; sp++)
                {
                    RV px;
                    bool parry;
                    float age;

                    if (!A.sim.NabelSm1SpearAt(sp, tick, out px, out parry, out age))
                    {
                        continue;
                    }

                    int dir = w[RaidSimulation.SmSpDir];
                    var at = SmPt(px.x, px.y);
                    float wait = RaidSimulation.SmSpearWaitMs / 1000f;
                    A.NfDraw(
                        age < wait ? "wx_sm_spear_ready" : "wx_sm_spear_shoot",
                        age < wait ? age : age - wait,
                        at,
                        1.4f,
                        dir,
                        age < wait);
                }

                for (int ln = 0; ln < 10; ln++)
                {
                    float x, age;

                    if (!A.sim.NabelSm1LineAt(ln, tick, out x, out age))
                    {
                        continue;
                    }

                    var at = SmPt(x, w[RaidSimulation.SmLnY] - 700);
                    var m = GUI.matrix;
                    RotateLocal(90f, at);

                    if (age < 1.14f)
                    {
                        A.NfDraw("wx_sm_line_ready", age, at, 1f, 1, false);
                    }
                    else
                    {
                        A.NfDraw("wx_sm_line_attack", age - 1.14f, at, 1f, 1, false);
                    }

                    GUI.matrix = m;
                }

                if (w[RaidSimulation.SmRing] >= 0)
                {
                    DrawSm1Ring(SmAge(w[RaidSimulation.SmRing]), true);
                }

                int pow = w[RaidSimulation.SmWindPow];

                if (w[RaidSimulation.SmWindOn] >= 0 && pow >= 5)
                {
                    var c = SmPt(RaidSimulation.NabelP1MapCenterX, RaidSimulation.NabelP1CenterY);
                    int face = w[RaidSimulation.SmWindDir] == 1 ? -1 : 1; // dir 1 -> FIX LEFT
                    A.NfDraw("wx_sm_wind_loop", Time.unscaledTime, c, 1f, face, true);

                    if (pow >= 10)
                    {
                        A.NfDraw("wx_sm_wind_strong", Time.unscaledTime, c, 1f, face, true);
                    }
                }

                int act = w[RaidSimulation.SmAct];

                if (act == RaidSimulation.SmE79)
                {
                    int ms = A.sim.SmActMs(tick);

                    for (int c = 0; c < 4; c++)
                    {
                        if (ms < SmCoreMs[c] || ms > 12380)
                        {
                            continue;
                        }

                        var at = SmPt(SmCoreX[c], SmCoreY[c]);
                        A.NfDraw("wx_sm_core", (ms - SmCoreMs[c]) / 1000f, at, 1f, 1, false);

                        if (w[RaidSimulation.SmSuccess] != 0 || ms < 5420)
                        {
                            continue;
                        }

                        for (int k = 0; k < 6; k++)
                        {
                            float t = (ms - 5420 - 60 * k) / 1000f;

                            if (t < 0 || t > 5.856f)
                            {
                                continue;
                            }

                            var m = GUI.matrix;
                            RotateLocal(-(SmCoreLa[c] + SmCoreOff[k]), at);
                            A.NfDraw("wx_sm_laser", t, at, 1f, 1, false);
                            GUI.matrix = m;
                        }
                    }

                    if (w[RaidSimulation.SmEat] >= RaidSimulation.SmEatMax && ms >= 6740 && ms < 8900)
                    {
                        A.NfDraw(
                            "wx_sm_shooter",
                            (ms - 6740) / 1000f,
                            SmPt(RaidSimulation.NabelP1MapCenterX, RaidSimulation.NabelP1CenterY + 100),
                            1f,
                            1,
                            true);
                    }
                }
            }
            static readonly int[] SmCoreX = { 420, 1200, 680, 960 },
                SmCoreY = { -50, -50, 80, 80 },
                SmCoreLa = { 30, -30, 15, -15 },
                SmCoreMs = { 2280, 3260, 3860, 4460 },
                SmCoreOff =
            {
                -160,
                -140,
                -120,
                -100,
                -80,
                -60
            }; // etc_79 laser cores (uid, rotate, laser_angle) and core Start's laser offsets
               // IceThornRingMaker ArcRing copies on the ellipse of each ring (SIZE outer, inner, count) around map (784, 430); Lv by the weather level
            static readonly int[][] SmRingArt =
            {
                new int[0],
                new[] { 1600, 1300, 40, 1800, 1600, 30 },
                new[] { 1300, 1100, 30, 1600, 1400, 20, 1900, 1700, 15 },
                new[] { 1100, 900, 20, 1400, 1200, 20, 1600, 1400, 25 }
            };

            void DrawSm1Ring(float age, bool top)
            {
                if (age < 0 || age > 9.6f)
                {
                    return;
                }

                int lv = Mathf.Clamp(A.sim.NabelP1Lv, 1, 3);
                var r = SmRingArt[lv];
                string id = top ? "wx_sm_ring_top" : "wx_sm_ring_bottom";

                for (int g = 0; g + 2 < r.Length; g += 3)
                {
                    float rad = (r[g] + r[g + 1]) * .25f;
                    int n = r[g + 2];

                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n;
                        A.NfDraw(
                            id,
                            age,
                            SmPt(RaidSimulation.NabelP1MapCenterX + Mathf.Cos(a) * rad, 430 + Mathf.Sin(a) * rad * .29f),
                            1f,
                            1,
                            false);
                    }
                }
            }

            // remaining count (NUMBERSET 14 - eat) while the pattern runs, under the weather slot
            void DrawNabelSm1Count(int[] w)
            {
                if (!NabelSm1Show(w)
                    || w[RaidSimulation.SmAct] < 0
                    || w[RaidSimulation.SmAct] == RaidSimulation.SmA4 && A.sim.SmActMs(A.PresentationVisualTick) < 3280)
                {
                    return;
                }

                int left = Mathf.Max(0, RaidSimulation.SmEatMax - w[RaidSimulation.SmEat]);

                if (left != nabelSm1CountShown)
                {
                    nabelSm1CountShown = left;
                    nabelSm1CountText = "혹한의 회랑 : " + left;
                }

                A.Label(
                    new Rect(40f / 1.5f, 268f / 1.5f, 180f / 1.5f, 22f / 1.5f + 2),
                    nabelSm1CountText,
                    12,
                    new Color(1f, 81 / 255f, 77 / 255f),
                    true,
                    TextAnchor.MiddleLeft);
            }
        }
    }
}
