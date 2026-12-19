using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 6: Nabel phase-1 snow main "서리 태풍" (server RaidSimulation.NabelSnowMain2.cs, art Tools/ImportNabelP1WeatherArt.py
    //  ids wx_s2_*). Everything comes from sim.NabelP1Wx (live display list), the boss and the players. Original art: cube AttributeFire_01
    //  (+ loop / tonabel), Exp_00, landing AttributeFireExFront_03 / ExBottom_01 (50 %), Green_Pin / Red_Pin, ParryingSuccess_00, tornado ice
    //  Start / Loop / End body + bottom, CastRingIce Start / Loop / End, SymbolIce, IceThornRingMaker 4500ms IceThorns, etc_7 Wind_05.
    //  Warnings (original SimpleWarning layers): tornado CIRCLE 340 Clositer_Red (no gauge), cube Green CIRCLE 200 / Red 300 on the
    //  local player's screen only (Red for lastSeat).
    //  PROJECT INTERPRETATION (프로젝트 해석): IceThornRingMaker AREA GENERATOR copies drawn as fixed rings (as for 혹한의 회랑); the pin sits
    //  on the cube; the NUMBERSET (remain / 1000) is our label at the data's UI point (334, 459) of the 800 x 600 UI (font / background art
    //  not identified: background.ani is an empty 1 x 1 frame here). Round 7: the 51 s boss gauge (MonsterFace 2527) and the pick-up gauge
    //  (Harlem_Assault MonsterFace 0) use the original gauge parts; the aim ARC RING is drawn. Round 8: NOTICE banners with 영상 문구 (RaidDemoApp.NabelNotice.cs),
    //  moment messages / gauge captions with 영상 문구 (below).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            string s2RemainText;
            int s2RemainShown = -1;

            static bool NabelSm2Show(int[] w) => w != null && w.Length >= RaidSimulation.WxLen;

            float S2Age(int tick) => (A.PresentationVisualTick - tick) / 60f;
            int S2LocalId => A.net != null ? A.net.LocalPlayerId : 0;
            // 2026-12-06 12-player interfere: every party has its own cube; this client draws its own party's (RaidSimulation.S2PartyView)
            int[] s2ViewScratch;

            int[] S2View(int[] w) => A.sim != null ? A.sim.S2PartyView(S2LocalId, ref s2ViewScratch) : w;

            static Vector2 S2TorPx(int[] w) => new Vector2(w[RaidSimulation.S2TorX] / 100f, w[RaidSimulation.S2TorY] / 100f);

            void DrawNabelSm2Floor(int[] w)
            {
                if (!NabelSm2Show(w))
                {
                    return;
                }

                w = S2View(w);
                int tor = w[RaidSimulation.S2Tor];

                if (tor >= 0)
                {
                    var tp = S2TorPx(w);
                    var at = SmPt(tp.x, tp.y);
                    float a = S2Age(w[RaidSimulation.S2TorTick]);

                    if (tor == RaidSimulation.TorEnd || tor == RaidSimulation.TorEndDisable)
                    {
                        A.NfDraw("wx_s2_tor_bend", a, at, 1f, 1, false);
                    }
                    else
                    {
                        float born = S2Age(w[RaidSimulation.S2TorBorn]);
                        A.DrawSimpleWarningCircleAt(
                            at,
                            RaidSimulation.S2TorWarn,
                            0,
                            Mathf.Clamp01(born / .2f),
                            1,
                            0,
                            false); // Create Warning CIRCLE 340, TIME 45000, no gauge
                        if (born < .3f)
                        {
                            A.NfDraw("wx_s2_tor_bstart", born, at, 1f, 1, false);
                        }
                        else
                        {
                            A.NfDraw("wx_s2_tor_bloop", born - .3f, at, 1f, 1, true);
                        }
                    }
                }

                int cube = w[RaidSimulation.S2Cube];

                // round 7 Create Aim: SIMPLE WARNING ARC RING SIZE 450 30, ARC RING SIZE 400 on the cube, TIME FOR ARC ANGLE TO FOLLOW TARGET; Asrahan_White
                //  while the tornado waits (Loop_Disable), Clositer_Red while it chases. 프로젝트 해석: 450 / 400 = outer / inner diameter, 30 = the arc's
                //  span in degrees, the arc points from the cube toward the tornado.
                if (cube >= 0
                    && cube != RaidSimulation.CubeFail
                    && (tor == RaidSimulation.TorLoopDisable || tor == RaidSimulation.TorStart || tor == RaidSimulation.TorLoop))
                {
                    var cw = NabelArena.ToWorld(w[RaidSimulation.S2Cx], w[RaidSimulation.S2Cy]);
                    var tp2 = S2TorPx(w);
                    var d = (Vector2)NabelArena.ToWorld(tp2.x, tp2.y) - (Vector2)cw;
                    A.DrawSimpleWarningArc(
                        A.ScreenPoint(cw),
                        450,
                        400,
                        Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg,
                        30,
                        1f,
                        99999f,
                        .2f,
                        tor == RaidSimulation.TorLoopDisable ? 2 : 0);
                }

                if (cube == RaidSimulation.CubeSet)
                {
                    var at = SmPt(w[RaidSimulation.S2Cx], w[RaidSimulation.S2Cy]);
                    bool red = S2LocalId == w[RaidSimulation.S2LastSeat];
                    A.DrawSimpleWarningCircleAt(at, red ? 300 : 200, 0, 1, 1, red ? 0 : 3, false);
                    float a = S2Age(w[RaidSimulation.S2CubeTick]);

                    if (w[RaidSimulation.S2Drops] == 0 && w[RaidSimulation.S2Picks] == 0 && a < 1.26f)
                    {
                        A.NfDraw("wx_s2_cube_land_bottom", a, at, .5f, 1, false);
                    }
                }

                if (w[RaidSimulation.S2Thorn] >= 0)
                {
                    DrawS2Thorns(S2Age(w[RaidSimulation.S2Thorn]), false);
                }
            }

            void DrawNabelSm2Front(int[] w)
            {
                if (!NabelSm2Show(w))
                {
                    return;
                }

                w = S2View(w);
                int tor = w[RaidSimulation.S2Tor];

                if (tor >= 0)
                {
                    var tp = S2TorPx(w);
                    var at = SmPt(tp.x, tp.y);
                    float a = S2Age(w[RaidSimulation.S2TorTick]);

                    if (tor == RaidSimulation.TorStart)
                    {
                        A.NfDraw("wx_s2_tor_start", a, at, 1f, 1, false);
                    }
                    else if (tor == RaidSimulation.TorLoop)
                    {
                        A.NfDraw("wx_s2_tor_loop", a, at, 1f, 1, true);
                    }
                    else if (tor == RaidSimulation.TorEnd)
                    {
                        A.NfDraw("wx_s2_tor_end", a, at, 1f, 1, false);
                    }
                } // Loop_Disable / End_Disable: DUMMY (only the floor art)
                int cube = w[RaidSimulation.S2Cube];

                if (cube >= 0)
                {
                    var at = A.ScreenAt(NabelArena.ToWorld(w[RaidSimulation.S2Cx], w[RaidSimulation.S2Cy]), w[RaidSimulation.S2Cz]);
                    float a = S2Age(w[RaidSimulation.S2CubeTick]);

                    if (cube == RaidSimulation.CubeFail)
                    {
                        A.NfDraw("wx_s2_cube_exp", a, at, 1f, 1, false);
                    }
                    else if (cube == RaidSimulation.CubeWaitPermanent)
                    {
                        A.NfDraw("wx_s2_cube_perm", a, at, 1f, 1, true);
                    }
                    else if (cube == RaidSimulation.CubeToNabel)
                    {
                        A.NfDraw("wx_s2_cube_tonabel", a, at, 1f, 1, false);
                    }
                    else
                    {
                        A.NfDraw("wx_s2_cube", Time.unscaledTime, at, 1f, 1, true);
                    }

                    if (cube == RaidSimulation.CubeSet)
                    {
                        A.NfDraw(S2LocalId == w[RaidSimulation.S2LastSeat] ? "wx_s2_pin_red" : "wx_s2_pin_green", a, at, 1f, 1, true);

                        if (w[RaidSimulation.S2Drops] == 0 && w[RaidSimulation.S2Picks] == 0 && a < 1.08f)
                        {
                            A.NfDraw("wx_s2_cube_land_front", a, SmPt(w[RaidSimulation.S2Cx], w[RaidSimulation.S2Cy] + 1), .5f, 1, false);
                        }
                    }

                    if (cube == RaidSimulation.CubeFail && w[RaidSimulation.S2Success] != 0 && a < 1f)
                    {
                        A.NfDraw(
                            "wx_s2_hit_nabel",
                            a,
                            A.ScreenAt(A.sim.Boss.Position, A.sim.NabelBossZ + 80),
                            1f,
                            1,
                            false); // ToNabel f14 HitEffect
                    }
                }

                int act = w[RaidSimulation.S2Act];

                if (act == RaidSimulation.S2ActA7 || act == RaidSimulation.S2ActCube)
                {
                    int ms = A.sim.S2ActMs(A.PresentationVisualTick);

                    if (act == RaidSimulation.S2ActA7 && ms >= 2160)
                    {
                        float t = (ms - 2160) / 1000f; // f15 CastingEff POS 120 0 100 (looptime 2700) + MagicCircle POS 0 -1 100 following the boss
                        var boss = A.sim.Boss.Position;
                        DrawS2Cast(t, 2.7f, S2BossAt(120, 0, 100));

                        if (t < 2.52f)
                        {
                            A.NfDraw("wx_s2_symbol", t, A.ScreenAt(boss, A.sim.NabelBossZ + 100), 1f, 1, false);
                        }
                    }
                }

                if (act == RaidSimulation.S2ActE7)
                {
                    int ms = A.sim.S2ActMs(A.PresentationVisualTick);
                    var boss = A.sim.Boss.Position;

                    if (ms >= 1800)
                    {
                        DrawS2Cast((ms - 1800) / 1000f, 2f, S2BossAt(7, 1, 160)); // f10 CastingEffect POS 7 1 160, looptime 2000
                    }

                    if (ms >= 4250 && ms < 11260)
                    {
                        A.NfDraw(
                            "wx_s2_wind",
                            (ms - 4250) / 1000f,
                            A.ScreenAt(boss, A.sim.NabelBossZ),
                            1f,
                            1,
                            true); // f32 Wind (COVER), deleted at f105
                    }

                    if (ms >= 4420 && ms < 11260)
                    {
                        A.NfDraw("wx_s2_wind", (ms - 4420) / 1000f, A.ScreenAt(boss, A.sim.NabelBossZ + 20), 1.1f, 1, true);
                    }
                }

                if (w[RaidSimulation.S2Thorn] >= 0)
                {
                    DrawS2Thorns(S2Age(w[RaidSimulation.S2Thorn]), true);
                }
            }

            Vector2 S2BossAt(float x, float y, float z) => A.ScreenAt(
                NabelArena.ToWorld(
                    NabelArena.Px(A.sim.Boss.Position.x) + x * (A.sim.NabelBossFacing < 0 ? -1 : 1),
                    NabelArena.Py(A.sim.Boss.Position.y) + y),
                A.sim.NabelBossZ + z); // POS x y z from the boss (x by its facing)
            void DrawS2Cast(float t, float loop, Vector2 at)
            {
                if (t < 0)
                {
                    return;
                }

                if (t < .18f)
                {
                    A.NfDraw("wx_s2_cast_start", t, at, 1f, 1, false);
                }
                else if (t < .18f + loop)
                {
                    A.NfDraw("wx_s2_cast_loop", t - .18f, at, 1f, 1, true);
                }
                else if (t < .98f + loop)
                {
                    A.NfDraw("wx_s2_cast_end", t - .18f - loop, at, 1f, 1, false);
                }
            }
            // IceThornRingMaker ARG 3 Center at map (784, 430): G1 (10, 0) SIZE 500 360 100 x 8, G2 (10, 0) 1000 360 500 x 15, G3 (10, 10) / G4 (30, -20) /
            //  G5 (-20, 0) 1500 120 900 x 15 from 0 / 120 / 240 deg; started at 0 / 60 / 90 / 120 / 150 ms (copies on the ring's mid ellipse)
            static readonly int[] S2Gen =
            {
                10,
                0,
                500,
                360,
                100,
                8,
                0,
                0,
                10,
                0,
                1000,
                360,
                500,
                15,
                0,
                60,
                10,
                10,
                1500,
                120,
                900,
                15,
                0,
                90,
                30,
                -20,
                1500,
                120,
                900,
                15,
                120,
                120,
                -20,
                0,
                1500,
                120,
                900,
                15,
                240,
                150
            };

            void DrawS2Thorns(float age, bool top)
            {
                if (age < 0 || age > 5.7f)
                {
                    return;
                }

                string id = top ? "wx_s2_thorn_top" : "wx_s2_thorn_bottom";

                for (int g = 0; g < S2Gen.Length; g += 8)
                {
                    float t = age - S2Gen[g + 7] / 1000f;

                    if (t < 0)
                    {
                        continue;
                    }

                    float rad = (S2Gen[g + 2] + S2Gen[g + 4]) * .25f,
                        arc = S2Gen[g + 3] * Mathf.Deg2Rad,
                        start = S2Gen[g + 6] * Mathf.Deg2Rad;
                    int n = S2Gen[g + 5];

                    for (int i = 0; i < n; i++)
                    {
                        float a = start + arc * (n > 1 && S2Gen[g + 3] < 360 ? i / (float)(n - 1) : i / (float)n);
                        A.NfDraw(
                            id,
                            t,
                            SmPt(
                                RaidSimulation.NabelP1MapCenterX + S2Gen[g] + Mathf.Cos(a) * rad,
                                430 + S2Gen[g + 1] + Mathf.Sin(a) * rad * .29f),
                            1f,
                            1,
                            false);
                    }
                }
            }

            // NUMBERSET IMAGE DRAW (c:attack_7_cube_casting_remain_time / 1000) at UI (334, 459) of the 800 x 600 UI, colour 255 251 180
            void DrawNabelSm2Count(int[] w)
            {
                if (NabelSm2Show(w))
                {
                    w = S2View(w);
                }

                if (!NabelSm2Show(w) || w[RaidSimulation.S2Start] < 0 || w[RaidSimulation.S2Act] == RaidSimulation.S2ActE7)
                {
                    return;
                }

                // round 8 (영상 문구, y5wM7MB6TSA 29:45): the video shows only the number above the 51 s gauge, and the gauge carries the caption
                //  "서리 태풍" ([NAME] None in the data) -- the label moved to the gauge, the number stands alone.
                int left = w[RaidSimulation.S2Remain] / 1000;

                if (left != s2RemainShown)
                {
                    s2RemainShown = left;
                    s2RemainText = left.ToString();
                }

                var np = DnfUi(
                    334 + 66,
                    459 + 4); // NUMBERSET POS 334 459 + text offset 66 4 in the 800 x 600 UI (DnfUi: the mapping the other source gauges use)
                A.Label(
                    new Rect(np.x - 100, np.y - 11, 200f, 22f),
                    s2RemainText,
                    14,
                    new Color(1f, 251 / 255f, 180 / 255f),
                    true,
                    TextAnchor.MiddleCenter);
                // round 7: attack_7 f39 TARGET CASTING 51000 [SCREEN GAUGE] [REVERSE GAUGE] [EX GAUGE MODE] [IMG] Monster/MonsterFace.img 2527, [COLOR] 255 0 0
                //  ([NAME] None: no caption)
                float t = (A.PresentationVisualTick - w[RaidSimulation.S2Start]) / (RaidSimulation.S2CastMax * .06f);

                if (t >= 0 && t <= 1)
                {
                    A.DrawSourceScreenGauge(3527, 1f - t, new Color32(255, 0, 0, 255), "서리 태풍"); // caption = 영상 문구
                }

                DrawNabelSm2Moments(w);
            }
            // round 8: MOMENT MESSAGEs (TEXT None in the data; 영상 문구 from y5wM7MB6TSA 29:59 / 30:01 / 30:08):
            //  "Nabel Cube Attack" red SPEED 30 COVER (T_Slow, every 500 ms on the carrier) = "코어가 주변의 온기를 흡수합니다";
            //  "Nabel Cube Attack" green SPEED 20 (parry protection, 1000 ms) = "열기가 차오릅니다!";
            //  "Nabel Cube Noti" red SPEED 30 ONLY TARGET OFFSET 0 -30 (CantPickup, every 500 ms, lastSeat within 150) =
            //  "마지막으로 코어를 들고 있던 플레이어는 다시 코어를 습득할 수 없습니다!".
            //  프로젝트 해석: the message sits over the player's head and rises SPEED px / s through each 500 ms repeat.
            const string S2MsgSlow = "코어가 주변의 온기를 흡수합니다", S2MsgGuard = "열기가 차오릅니다!", S2MsgNoPick = "마지막으로 코어를 들고 있던 플레이어는 다시 코어를 습득할 수 없습니다!";

            void DrawNabelSm2Moments(int[] w)
            {
                float now = A.PresentationVisualTick;
                int cube = w[RaidSimulation.S2Cube];
                PlayerState carrier = null, last = null;

                for (int i = 0; i < A.sim.Players.Count; i++)
                {
                    var p = A.sim.Players[i];

                    if (p.Id == w[RaidSimulation.S2Carrier])
                    {
                        carrier = p;
                    }

                    if (p.Id == w[RaidSimulation.S2LastSeat])
                    {
                        last = p;
                    }
                }

                if (cube == RaidSimulation.CubeFollow && carrier != null && w[RaidSimulation.S2GetTick] >= 0)
                {
                    bool guard = w[RaidSimulation.S2Protect] > now;
                    float since = (now - (guard ? w[RaidSimulation.S2Protect] - 60 : w[RaidSimulation.S2GetTick])) / 60f;

                    if (guard || since >= .5f)
                    {
                        float rise = (guard ? 20f : 30f) * (guard ? Mathf.Min(since, 1f) : since % .5f);
                        var head = A.ScreenAt(carrier.Position, 150) - new Vector2(0, rise);
                        A.Label(
                            new Rect(head.x - 200, head.y - 10, 400, 20),
                            guard ? S2MsgGuard : S2MsgSlow,
                            13,
                            guard ? new Color(0, 1, 0) : new Color(1, 0, 0),
                            true,
                            TextAnchor.MiddleCenter);
                    }
                }

                if (cube == RaidSimulation.CubeSet && last != null && last.Id == S2LocalId)
                {
                    float dx = NabelArena.Px(last.Position.x) - w[RaidSimulation.S2Cx],
                        dy = (NabelArena.Py(last.Position.y) - w[RaidSimulation.S2Cy]) / .29f; // the server's S2Dist
                    if (dx * dx + dy * dy <= RaidSimulation.S2PickR * RaidSimulation.S2PickR)
                    {
                        float rise = 30f * ((now / 60f) % .5f);
                        var head = A.ScreenAt(last.Position, 150) - new Vector2(0, 30 + rise);
                        A.Label(
                            new Rect(head.x - 300, head.y - 10, 600, 20),
                            S2MsgNoPick,
                            13,
                            new Color(1, 0, 0),
                            true,
                            TextAnchor.MiddleCenter);
                    }
                }
            }

            // round 7: the pick-up TARGET CASTING 400 [MY CASTING GAUGE] over the casting player: [IMG] Monster/Harlem_Assault/MonsterFace.img 0
            //  (USE TARGET FACE), [COLOR] 0 255 0 -- the same original gauge parts and layout as the other MY CASTING GAUGEs (DrawEldirCheckGauge).
            void DrawNabelSm2PickGauge(int[] w)
            {
                if (NabelSm2Show(w))
                {
                    w = S2View(w);
                }

                if (!NabelSm2Show(w) || w[RaidSimulation.S2Pick] < 0 || w[RaidSimulation.S2Cube] != RaidSimulation.CubeSet)
                {
                    return;
                }

                PlayerState p = null;

                for (int i = 0; i < A.sim.Players.Count; i++)
                {
                    if (A.sim.Players[i].Id == w[RaidSimulation.S2Pick])
                    {
                        p = A.sim.Players[i];
                    }
                }

                if (p == null)
                {
                    return;
                }

                float share = 1f - (w[RaidSimulation.S2PickEnd] - A.PresentationVisualTick) / (RaidSimulation.S2PickMs * .06f);

                if (A.UrReady)
                {
                    A.StampUrWorldGauge(A.ScreenPoint(p.Position), 4000, share, new Color32(0, 255, 0, 255), "코어를 줍는 중");
                    return;
                } // 4.9 follow-up 5: uGUI
                if (!A.castGaugeLoaded)
                {
                    A.castGaugeLoaded = true;
                    var doc = Resources.Load<TextAsset>("BossPatternGauge/manifest");

                    if (doc != null)
                    {
                        foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                        {
                            A.fx[e.id] = e;
                        }
                    }
                }

                BkEffect fxe;

                if (!A.fx.TryGetValue("bpg_parts", out fxe))
                {
                    return;
                }

                var s = A.GetSheet(fxe.resource, fxe.width, fxe.height, fxe.frames);

                if (s.Texture == null)
                {
                    return;
                }

                int face, bg, fill;

                if (!s.ByFrame.TryGetValue(4000, out face) || !s.ByFrame.TryGetValue(1, out bg) || !s.ByFrame.TryGetValue(2, out fill))
                {
                    return;
                }

                var foot = A.ScreenPoint(p.Position);
                const float faceW = 28, faceH = 26, barW = 126;
                float x = foot.x - (faceW + barW) * .5f,
                    bottom = foot.y - 170,
                    top = bottom - faceH,
                    bk = barW / 88f,
                    barH = 10 * bk,
                    barY = bottom - barH;
                Fill(new Rect(x, top, faceW, faceH), Color.black);
                var r = s.Rows;
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(x + 1, top + 1, faceW - 2, faceH - 2),
                    s.Texture,
                    new Rect(
                        r[face + 1] / (float)s.Width,
                        1f - (r[face + 2] + r[face + 4] - 1.5f) / s.Height,
                        r[face + 3] / (float)s.Width,
                        (r[face + 4] - 3f) / s.Height));
                Outline(new Rect(x, top, faceW, faceH), new Color32(104, 96, 62, 255), 1);
                DrawRow(s, bg, new Vector2(x + faceW, barY), 0, 0, bk, Color.white);
                WorldDraw.BeginGroup(new Rect(x + faceW + bk, barY + bk, 86 * bk * Mathf.Clamp01(share), 8 * bk));
                DrawRow(s, fill, new Vector2(-bk, -bk), 0, 0, bk, new Color32(0, 255, 0, 255));
                WorldDraw.EndGroup();
                A.Label(
                    new Rect(x + faceW + 2, top - 2, barW, faceH - barH),
                    "코어를 줍는 중",
                    11,
                    Color.white,
                    false,
                    TextAnchor.MiddleLeft); // round 8 caption = 영상 문구 (29:44)
            }
        }
    }
}
