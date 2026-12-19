using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 22 (Research/BAKAL-SKASA-IMPL-20261120.md "22라운드"), client side of RaidSimulation.DragonGimmicks22.cs. Art:
    //  Tools/ImportDragonGimmicks22.py -> Resources/BakalDragons/gimmick.json (bodies sp_fb_* / sp_ss_*, effects sp_g_fb_* / sp_g_ss_* /
    //  sp_g_st{a,b,c}_* / sp_g_bt{b,c}_*); sounds: Tools/ImportBakalDragonAudio.py cues fb_* / ss_* (+ 'ss_draw' looped here). Dumps:
    //  Research/bakal-skasa-impl-20261120/r21/sparazzi-fbreath.txt, spz-sock.txt, sparazzi-swamp.txt.
    //  * 사룡 스피라찌 FBreath: Start (parabola z 50 over f1..6 = 160..800 ms while the sim lifts the boss to y 150), Loop (the expanded 3 x 1600 ms
    //    inner loop + f10), End body clips; Start f1 SIMPLE WARNING BOX (PARENT 150 / 450, ROTATE 90, 500 x 750, TIME 1500 POST 1000, GAUGE ALPHA
    //    178, not following) and the Loop's NO GAUGE box (following, destroyed with the action); the acts' animation objects at their frames
    //    (Start: ON SET ACTION _35 / _41 (-1), f4 _24 (-1) / _52, f8 _49, f10 _22 (BOTTOM) / _48 / FrontAttract_00 (PARENT 150 -300), f14 _65,
    //    f16 _02 (BOTTOM); Loop: ON SET ACTION Start_00 (BOTTOM) / Loop_70 (with the action), f0 of each pass Loop_31 (BOTTOM) / _113 / _131;
    //    End f0 End_14 (BOTTOM) / _17 (-1) / _30 / _34). NOT DRAWN: the PoisonRainManager's ChaseDrops (not simulated, user Q-I) and the
    //    FBreath NOTICE text.
    //  * SwampSock: Start (back jump, parabola z 50 over f3..5) / PoisonSpout / Ready / Loop / End bodies, MidJump = the round-21 6_MidJump
    //    drawing; Start f2 Redey_14 (take-off) / f6 Redey_13, PoisonSpout f4 Smoke053 (PARENT 50, z 600), Ready f4 Redey_14 / f5 SwampSock_17
    //    (-1) / _21, Loop SwampSock_05 (-1) / _09, End f0 SwampSock_01 + (swamps alive) SwampSockPoison_00 (BOTTOM) / _11 at the manager.
    //    Sucked swamps (SpirazziSwamp State 4): BigPoisonSwamp loop + its SIMPLE WARNING 200 (NO GAUGE, GAUGE ALPHA 10), the SavePoint mark
    //    Target003_00 at Anchor and the CHAIN LINE link.ani from the SavePoint to the moving swamp; thorn-line summons (SpirazziThorn Variant 2)
    //    are invisible in the original (dummy_loop): nothing drawn; line thorns Variant 3 (SmallTailThorn, warning 80) / 4 (BigTailThorn,
    //    warning 150), TIME 1200 POST 300 GAUGE ALPHA 178; PoisonSpout drops (SpirazziDrop during SwampSock, Anchor = the PARENT 50 start).
    //  READINGS (미확인): the swamp's OBJECT SCALE (random(2) + 2) at 3800 ms over 1000 ms is drawn only, factor = 2 + (Id & 1) (the sim does not
    //  know the random pick); which thorn letter A..C (random(6)) = Id % 3; the thorn start's [ROTATION] -10 + random(20) = a hash of the Id;
    //  the chain line runs from the SavePoint toward the swamp with the ani's 400 px stretched in x only (no [CALCULATE TYPE]); the chain shows
    //  until sock_time (5000 ms, REMOVE CHAIN LINE APPENDAGE ALL), the mark until the thorn summon reaches it (4000 + 800 ms); PoisonSpout drops
    //  fly z 600 -> 0 (the sim lands them on the floor; the original's z_dest = random(500) + 200 is not drawn); the loop / thorn timings
    //  follow the sim (thorn Start 350 ms small / 620 ms big, End 220 ms).
    //  Reads only fields DawnRaidTransport copies. No LINQ / no allocation in the draw paths (constant strings, scalar trackers).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            int g22FbStartTick = -1,
                g22FbLoopTick = -1,
                g22FbEndTick = -1,
                g22FbFacing = 1,
                g22SsStartTick = -1,
                g22SsLandTick = -1,
                g22SsSpoutTick = -1,
                g22SsReadyTick = -1,
                g22SsEndTick = -1,
                g22SsFacing = 1,
                g22FrontFrame = -1;
            float g22FbX;
            bool g22SsPoison, g22Drawing;
            Vector2 g22FbAt, g22SsLand, g22SsAt;
            AudioSource g22DrawSrc;
            // [part 0 start, 1 loop, 2 end, 3 crack start, 4 crack loop, 5 crack end] for SmallTailThorn A..C (0..2) and BigTailThorn A..C (3..5)
            static readonly string[,] G22ThornIds ={
   {"sp_g_sta_start","sp_g_sta_loop","sp_g_sta_end","sp_g_sta_cstart","sp_g_sta_cloop","sp_g_sta_cend"},
   {"sp_g_stb_start","sp_g_stb_loop","sp_g_stb_end","sp_g_stb_cstart","sp_g_stb_cloop","sp_g_stb_cend"},
   {"sp_g_stc_start","sp_g_stc_loop","sp_g_stc_end","sp_g_stc_cstart","sp_g_stc_cloop","sp_g_stc_cend"},
   {"sp_g_th_start","sp_g_th_loop","sp_g_th_end","sp_g_th_cstart","sp_g_th_cloop","sp_g_th_cend"},
   {"sp_g_btb_start","sp_g_btb_loop","sp_g_btb_end","sp_g_btb_cstart","sp_g_btb_cloop","sp_g_btb_cend"},
   {"sp_g_btc_start","sp_g_btc_loop","sp_g_btc_end","sp_g_btc_cstart","sp_g_btc_cloop","sp_g_btc_cend"}};
            static readonly float[] G22ThornSy = { 1.15f, 1.15f, 1.15f, 1f, 1.1f, 1.2f }; // Start.act INTERPOLATION MOVE [SCALE] 1 y

            bool G22Spz => A.sim != null && A.sim.BakalDragon == DragonRules.Spirazzi;

            void G22Track()
            {
                if (!G22Spz)
                {
                    return;
                }

                int a = A.sim.DragonAction, sub = A.sim.DragonSub, st = A.sim.DragonSubTick;

                if (a == RaidSimulation.DragonActFBreath)
                {
                    if (sub == RaidSimulation.SpzFbRules.SubStart)
                    {
                        if (g22FbStartTick != st)
                        {
                            g22FbStartTick = st;
                            g22FbFacing = A.sim.DragonFacing;
                            g22FbX = DragonRules.Px(A.sim.CurrentDragonGeo, A.sim.Boss.Position).x;
                        }
                    }
                    else if (sub == RaidSimulation.SpzFbRules.SubLoop)
                    {
                        if (g22FbLoopTick != st)
                        {
                            g22FbLoopTick = st;
                            g22FbAt = A.sim.Boss.Position;
                        }
                    }
                    else if (g22FbEndTick != st)
                    {
                        g22FbEndTick = st;
                        g22FbAt = A.sim.Boss.Position;
                    }
                }
                else if (a == RaidSimulation.DragonActSwampSock)
                {
                    if (sub == RaidSimulation.SpzSsRules.SubStart)
                    {
                        if (g22SsStartTick != st)
                        {
                            g22SsStartTick = st;
                            g22SsFacing = A.sim.DragonFacing;
                        }

                        return;
                    }

                    if (g22SsLandTick != g22SsStartTick)
                    {
                        g22SsLandTick = g22SsStartTick;
                        g22SsLand = A.sim.Boss.Position;
                    } // the landing point (after FIND MOVABLE POS)
                    if (sub == RaidSimulation.SpzSsRules.SubSpout)
                    {
                        if (g22SsSpoutTick != st)
                        {
                            g22SsSpoutTick = st;
                        }
                    }
                    else if (sub == RaidSimulation.SpzSsRules.SubReady)
                    {
                        if (g22SsReadyTick != st)
                        {
                            g22SsReadyTick = st;
                            g22SsFacing = A.sim.DragonFacing;
                        }
                    }
                    else if (sub == RaidSimulation.SpzSsRules.SubEnd && g22SsEndTick != st)
                    {
                        g22SsEndTick = st;
                        g22SsAt = A.sim.Boss.Position;
                        g22SsPoison = G22AnySwamp();
                    }
                }
            }

            bool G22AnySwamp()
            {
                var l = A.sim.EldirObjects;

                for (int k = 0; k < l.Count; k++)
                {
                    var o = l[k];

                    if (o.Active && o.Kind == NabelObjectiveKind.SpirazziSwamp && o.State != 2 && o.State != 3)
                    {
                        return true;
                    }
                }

                return false;
            }

            // the FBreath Start position at ms (x kept, y from SpzFbFromY to the top + 150 over 160..800 ms)
            Vector2 G22FbAt(float ms)
            {
                float u = Mathf.Clamp01((ms - RaidSimulation.SpzFbRules.MoveFrom) / (RaidSimulation.SpzFbRules.MoveTo - RaidSimulation.SpzFbRules.MoveFrom));
                return G21Map(g22FbX, A.sim.SpzFbFromY + (RaidSimulation.SpzFbRules.TopY - A.sim.SpzFbFromY) * u);
            }

            // inner-loop passes of FBreath_Loop that really started (the action can end early)
            float G22FbLoopLen(float age)
            {
                if (A.sim.DragonAction == RaidSimulation.DragonActFBreath && A.sim.DragonSub == RaidSimulation.SpzFbRules.SubLoop)
                {
                    return age;
                }

                return g22FbEndTick > g22FbLoopTick ? (g22FbEndTick - g22FbLoopTick) / 60f : 0f;
            }

            // ================= body (returns true when it drew the dragon) =================
            bool DrawSpirazziGimmick22Body(int a, Vector2 p, int f, float t, Color tint)
            {
                if (!G22Spz)
                {
                    return false;
                }

                G22Track();
                G22Behind(p, f);

                if (a != RaidSimulation.DragonActFBreath && a != RaidSimulation.DragonActSwampSock)
                {
                    return false;
                }

                int sub = A.sim.DragonSub;
                float st = A.DragonSubAge, ms = st * 1000f;

                if (a == RaidSimulation.DragonActFBreath)
                {
                    if (sub == RaidSimulation.SpzFbRules.SubStart)
                    {
                        A.DrawEffect(
                            "sp_fb_start",
                            st,
                            p - new Vector2(0, SkasaArcZ(ms, RaidSimulation.SpzFbRules.MoveFrom, RaidSimulation.SpzFbRules.MoveTo, 50f)),
                            A.NfK("sp_fb_start"),
                            f,
                            tint,
                            false);
                    }
                    else if (sub == RaidSimulation.SpzFbRules.SubLoop)
                    {
                        A.DrawEffect("sp_fb_loop", st, p, A.NfK("sp_fb_loop"), f, tint, false);
                    }
                    else
                    {
                        A.DrawEffect("sp_fb_end", st, p, A.NfK("sp_fb_end"), f, tint, false);
                    }
                }
                else if (sub == RaidSimulation.SpzSsRules.SubMid)
                {
                    G22MidBody(p, f, st, tint);
                }
                else if (sub == RaidSimulation.SpzSsRules.SubStart)
                {
                    A.DrawEffect(
                        "sp_ss_start",
                        st,
                        p - new Vector2(0, SkasaArcZ(ms, RaidSimulation.SpzSsRules.JumpFrom, RaidSimulation.SpzSsRules.JumpTo, 50f)),
                        A.NfK("sp_ss_start"),
                        f,
                        tint,
                        false);
                }
                else if (sub == RaidSimulation.SpzSsRules.SubSpout)
                {
                    A.DrawEffect("sp_ss_spout", st, p, A.NfK("sp_ss_spout"), f, tint, false);
                }
                else if (sub == RaidSimulation.SpzSsRules.SubReady)
                {
                    A.DrawEffect("sp_ss_ready", st, p, A.NfK("sp_ss_ready"), f, tint, false);
                }
                else if (sub == RaidSimulation.SpzSsRules.SubLoop)
                {
                    A.DrawEffect("sp_ss_loop", st, p, A.NfK("sp_ss_loop"), f, tint, true);
                }
                else
                {
                    A.DrawEffect("sp_ss_end", st, p, A.NfK("sp_ss_end"), f, tint, false);
                }

                G22Front(p, f);
                g22FrontFrame = Time.frameCount;
                return true;
            }

            // layer level -1 objects (drawn before the body; they outlive their sub-action)
            void G22Behind(Vector2 p, int f)
            {
                if (g22FbStartTick >= 0)
                {
                    float s = G21Age(g22FbStartTick);

                    if (s < 1.6f)
                    {
                        var p0 = G22FbAt(0f);
                        A.NfDraw("sp_g_fb_s35", s, p0, 1, g22FbFacing, false);
                        A.NfDraw("sp_g_fb_s41", s, p0, 1, g22FbFacing, false);

                        if (s >= .6f)
                        {
                            A.NfDraw("sp_g_fb_s24", s - .6f, G22FbAt(600f), 1, g22FbFacing, false);
                        }
                    }
                }

                if (g22FbEndTick >= 0)
                {
                    float e = G21Age(g22FbEndTick);

                    if (e < 2.8f)
                    {
                        A.NfDraw("sp_g_fb_e17", e, A.ScreenPoint(g22FbAt) + new Vector2(0, -1), 1, g22FbFacing, false);
                    }
                }

                if (g22SsReadyTick >= 0)
                {
                    float r = G21Age(g22SsReadyTick) - .64f;

                    if (r >= 0f && r < .5f)
                    {
                        A.NfDraw("sp_g_ss_17", r, p, 1, g22SsFacing, false);
                    }
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActSwampSock && A.sim.DragonSub == RaidSimulation.SpzSsRules.SubLoop)
                {
                    A.NfDraw("sp_g_ss_05", A.DragonSubAge, p, 1, f, true);
                }
            }

            // layer level 0 objects (after the body; from the over pass when another body was drawn)
            void G22Front(Vector2 p, int f)
            {
                if (g22FbStartTick >= 0)
                {
                    float s = G21Age(g22FbStartTick);

                    if (s < 4.5f)
                    {
                        int d = g22FbFacing;

                        if (s >= .6f)
                        {
                            A.NfDraw("sp_g_fb_s52", s - .6f, G22FbAt(600f), 1, d, false);
                        }

                        if (s >= .96f)
                        {
                            A.NfDraw("sp_g_fb_s49", s - .96f, G22FbAt(960f), 1, d, false);
                        }

                        if (s >= 1.28f)
                        {
                            var top = G22FbAt(1280f);
                            A.NfDraw("sp_g_fb_s48", s - 1.28f, top, 1, d, false);
                            A.NfDraw(
                                "sp_g_fb_attract",
                                s - 1.28f,
                                G21Map(g22FbX + d * 150f, RaidSimulation.SpzFbRules.TopY - 300f),
                                1,
                                d,
                                false);
                        } // PARENT 150 PARENT -300
                        if (s >= 2.16f)
                        {
                            A.NfDraw("sp_g_fb_s65", s - 2.16f, G22FbAt(2160f), 1, d, false);
                        }
                    }
                }

                if (g22FbLoopTick >= 0)
                {
                    float l = G21Age(g22FbLoopTick);

                    if (l < 7.5f)
                    {
                        var at = A.ScreenPoint(g22FbAt);
                        float len = G22FbLoopLen(l);

                        for (int k = 0; k < 3; k++)
                        {
                            float q = l - k * 1.6f;

                            if (q < 0f || q > 2.7f || len < k * 1.6f)
                            {
                                continue;
                            }

                            A.NfDraw("sp_g_fb_l113", q, at, 1, g22FbFacing, false);
                            A.NfDraw("sp_g_fb_l131", q, at, 1, g22FbFacing, false);
                        }
                    }

                    if (A.sim.DragonAction == RaidSimulation.DragonActFBreath && A.sim.DragonSub == RaidSimulation.SpzFbRules.SubLoop)
                    {
                        A.NfDraw("sp_g_fb_l70", A.DragonSubAge, p, 1, f, true);
                    }
                } // FOLLOW AXIS, with the action
                if (g22FbEndTick >= 0)
                {
                    float e = G21Age(g22FbEndTick);

                    if (e < 2f)
                    {
                        var at = A.ScreenPoint(g22FbAt);
                        A.NfDraw("sp_g_fb_e30", e, at, 1, g22FbFacing, false);
                        A.NfDraw("sp_g_fb_e34", e, at, 1, g22FbFacing, false);
                    }
                }

                if (g22SsStartTick >= 0)
                {
                    float s = G21Age(g22SsStartTick);

                    if (s >= .4f && s < 1.3f)
                    {
                        A.NfDraw(
                            "sp_g_ss_r14",
                            s - .4f,
                            G21Map(A.sim.SpzSsFromX, A.sim.SpzSsFromY),
                            1,
                            g22SsFacing,
                            false); // f2 at the take-off point
                    }

                    if (s >= .84f && s < 2f)
                    {
                        A.NfDraw(
                            "sp_g_ss_r13",
                            s - .84f,
                            g22SsLandTick == g22SsStartTick ? A.ScreenPoint(g22SsLand) : p,
                            1,
                            g22SsFacing,
                            false);
                    }
                }

                if (g22SsSpoutTick >= 0)
                {
                    float s = G21Age(g22SsSpoutTick) - .76f;

                    if (s >= 0f && s < 1.1f)
                    {
                        A.NfDraw(
                            "sp_g_ss_smoke",
                            s,
                            SkasaOff(g22SsLand, g22SsFacing, 50f, 0f) + new Vector2(0, -600f),
                            1,
                            g22SsFacing,
                            false);
                    }
                } // PARENT 50 0, z 600
                if (g22SsReadyTick >= 0)
                {
                    float r = G21Age(g22SsReadyTick);

                    if (r >= .48f && r < 1.3f)
                    {
                        A.NfDraw("sp_g_ss_r14", r - .48f, p, 1, g22SsFacing, false);
                    }

                    if (r >= .64f && r < 1.65f)
                    {
                        A.NfDraw("sp_g_ss_21", r - .64f, p, 1, g22SsFacing, false);
                    }
                }

                int a = A.sim.DragonAction, sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActSwampSock && sub == RaidSimulation.SpzSsRules.SubLoop)
                {
                    A.NfDraw("sp_g_ss_09", A.DragonSubAge, p, 1, f, true);
                }

                if (g22SsEndTick >= 0)
                {
                    float e = G21Age(g22SsEndTick);

                    if (e < .2f)
                    {
                        A.NfDraw("sp_g_ss_01", e, A.ScreenPoint(g22SsAt), 1, g22SsFacing, false);
                    }

                    if (g22SsPoison && e < .9f)
                    {
                        A.NfDraw("sp_g_ss_p11", e, G21Map(A.sim.SpzSsMgrX, A.sim.SpzSsMgrY), 1, g22SsFacing, false);
                    }
                } // PARENT 330 = the manager
            }

            // 6_MidJump after SwampSock_End (the round-21 LRBreath MidJump drawing)
            void G22MidBody(Vector2 p, int f, float st, Color tint)
            {
                var at = p - new Vector2(0, SkasaArcZ(st * 1000f, 1060f, 2300f, 2000f));

                if (st >= 1.06f)
                {
                    A.NfDraw("sp_g_mj_rise02", st - 1.06f, p, 1, f, false);
                }

                A.DrawEffect("sp_lr_mid", st, at, A.NfK("sp_lr_mid"), f, tint, false);

                if (st >= 1.06f)
                {
                    A.NfDraw("sp_g_mj_rise09", st - 1.06f, p + new Vector2(0, -1), 1, f, false);
                    A.NfDraw("sp_g_mj_rise14", st - 1.06f, p, 1, f, false);
                    A.NfDraw("sp_g_mj_land08", st - 1.06f, p, .8f, f, false);
                }
            }

            // ================= under the actors (BOTTOM layers, SIMPLE WARNINGs) =================
            void DrawSpirazziGimmick22Ground(int f)
            {
                if (!G22Spz)
                {
                    return;
                }

                G22Track();
                int a = A.sim.DragonAction, sub = A.sim.DragonSub;
                float st = A.DragonSubAge;
                var p = A.ScreenPoint(A.sim.Boss.Position);
                var g = A.sim.CurrentDragonGeo;

                // FBreath warnings: Start f1 (not following, TIME 1500 POST 1000), Loop (following, NO GAUGE, with the action)
                if (g22FbStartTick >= 0)
                {
                    float s = G21Age(g22FbStartTick);

                    if (a == RaidSimulation.DragonActFBreath && sub == RaidSimulation.SpzFbRules.SubStart)
                    {
                        G22FbBox(g22FbX, A.sim.SpzFbFromY, g22FbFacing, s - .16f, 1.5f, 1f, false);
                    }

                    if (s < 4.5f)
                    {
                        if (s >= 1.28f)
                        {
                            A.NfDraw("sp_g_fb_s22", s - 1.28f, G22FbAt(1280f) + new Vector2(0, -1), 1, g22FbFacing, false);
                        }

                        if (s >= 2.42f)
                        {
                            A.NfDraw("sp_g_fb_s02", s - 2.42f, G22FbAt(2420f) + new Vector2(0, -1), 1, g22FbFacing, false);
                        }
                    }
                }

                if (a == RaidSimulation.DragonActFBreath && sub == RaidSimulation.SpzFbRules.SubLoop)
                {
                    var b = DragonRules.Px(g, A.sim.Boss.Position);
                    G22FbBox(b.x, b.y, f, 1f + st, 1f, 100000f, true);
                }

                if (g22FbLoopTick >= 0)
                {
                    float l = G21Age(g22FbLoopTick);

                    if (l < 7.5f)
                    {
                        var at = A.ScreenPoint(g22FbAt);
                        float len = G22FbLoopLen(l);

                        if (l < 1.2f)
                        {
                            A.NfDraw("sp_g_fb_s00", l, at, 1, g22FbFacing, false);
                        }

                        for (int k = 0; k < 3; k++)
                        {
                            float q = l - k * 1.6f;

                            if (q < 0f || q > 2.6f || len < k * 1.6f)
                            {
                                continue;
                            }

                            A.NfDraw("sp_g_fb_l31", q, at, 1, g22FbFacing, false);
                        }
                    }
                }

                if (g22FbEndTick >= 0)
                {
                    float e = G21Age(g22FbEndTick);

                    if (e < 2f)
                    {
                        A.NfDraw("sp_g_fb_e14", e, A.ScreenPoint(g22FbAt), 1, g22FbFacing, false);
                    }
                }

                DrawSpirazziChaseDropGround(); // round 24: PoisonRainManager ChaseDrops, visual only (RaidDemoApp.BakalRound24.cs)
                                               // SwampSock: End's SwampSockPoison_00 at the manager, the MidJump warning / shock wave
                if (g22SsEndTick >= 0 && g22SsPoison)
                {
                    float e = G21Age(g22SsEndTick);

                    if (e < .9f)
                    {
                        A.NfDraw("sp_g_ss_p00", e, G21Map(A.sim.SpzSsMgrX, A.sim.SpzSsMgrY), 1, g22SsFacing, false);
                    }
                }

                if (a == RaidSimulation.DragonActSwampSock && sub == RaidSimulation.SpzSsRules.SubMid)
                {
                    var mid = G21Map(RaidSimulation.SpzLrRules.CentreX, RaidSimulation.SpzLrRules.CentreY);
                    A.DrawSimpleWarningCircleAlpha(mid, 1600, st - 1.06f, 1.0f, .3f, 0, G21GaugeA, 1f);

                    if (st >= 2.3f)
                    {
                        A.NfDraw("sp_g_mj_wave00", st - 2.3f, mid, 1.5f, f, false);
                    }
                }

                var list = A.sim.EldirObjects;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.SpirazziSwamp && o.State == 4)
                    { // BigPoisonSwamp_Loop_Sock + SavePoint mark / chain line
                        float age = G21Age(o.StateStartTick);
                        var at = A.ScreenPoint(o.Position);
                        var sp = A.ScreenPoint(o.Anchor);

                        if (age < (RaidSimulation.SpzSsRules.SpreadMs + RaidSimulation.SpzSsRules.LineMs) / 1000f)
                        {
                            A.NfDraw("sp_g_ss_mark", age, sp, 1, 1, true);
                        }

                        if (age < RaidSimulation.SpzSsRules.SockMs / 1000f)
                        {
                            G22Chain(sp, at, age);
                        }

                        float big = 2f + (o.Id & 1),
                            sc = age < 3.8f
                            ? 1f
                            : 1f + (big - 1f) * Mathf.Clamp01(age - 3.8f); // OBJECT SCALE (random(2) + 2) over 1000 ms, drawn only
                        A.NfDraw("sp_g_sw_loop", age, at, sc, 1, true);
                        A.DrawSimpleWarningCircleAlpha(at, 200, 1f + age, 1f, 100000f, 0, 0f, 10f / 255f);
                    }
                    else if (o.Kind == NabelObjectiveKind.SpirazziThorn && o.Variant >= 3)
                    { // line thorns: warning, then the crack layers (BOTTOM)
                        float age = G21Age(o.SpawnTick);
                        var at = A.ScreenPoint(o.Position);
                        int row = G22ThornRow(o);
                        bool small = o.Variant == 3;
                        A.DrawSimpleWarningCircleAlpha(at, small ? 80 : 150, age, 1.2f, .3f, 0, G21GaugeA, 1f);
                        float sd = small ? .35f : .62f, life = RaidSimulation.SpzSwampRules.ThornLifeMs / 1000f;
                        int dir = (o.Id & 1) == 0 ? 1 : -1;

                        if (age >= 1.2f && age < 1.2f + sd)
                        {
                            A.NfDraw(G22ThornIds[row, 3], age - 1.2f, at, 1, dir, false);
                        }
                        else if (age >= 1.2f + sd && age < life - .22f)
                        {
                            A.NfDraw(G22ThornIds[row, 4], age - 1.2f - sd, at, 1, dir, true);
                        }
                        else if (age >= life - .22f)
                        {
                            A.NfDraw(G22ThornIds[row, 5], age - life + .22f, at, 1, dir, false);
                        }
                    }
                }
            }

            int G22ThornRow(NabelObjective o) => (o.Variant == 3 ? 0 : 3) + (int)((uint)o.Id % 3u);

            // FBreath's SIMPLE WARNING BOX: [POS XY] PARENT 150 PARENT 450 from (x, y) map px, [ROTATE ANGLE] 90 (up; 180 - 90 mirrored), [SIZE] 500 along x 750 across
            void G22FbBox(float x, float y, int d, float age, float time, float post, bool noGauge)
            {
                var c = G21Map(x + d * 150f, y + 450f - 250f);
                var saved = GUI.matrix;
                RotateLocal(90f, c);
                A.DrawSimpleWarningBox(c, 500f, 750f, age, time, post, 0, noGauge, G21GaugeA);
                GUI.matrix = saved;
            }

            // CHAIN LINE APPENDAGE link.ani: the ani's 400 px stretched in x to the SavePoint -> swamp distance ([LENGTH RATE] 400 1.0, [Y SCALE] 1.0)
            void G22Chain(Vector2 a, Vector2 b, float age)
            {
                var dv = b - a;
                float len = dv.magnitude;

                if (len < 2f)
                {
                    return;
                }

                float deg = Mathf.Atan2(dv.y, dv.x) * Mathf.Rad2Deg;
                var saved = GUI.matrix;
                GUI.matrix = saved * Matrix4x4.TRS(
                    a,
                    Quaternion.Euler(0f, 0f, deg),
                    new Vector3(len / 400f, 1f, 1f)) * Matrix4x4.TRS(-(Vector3)a, Quaternion.identity, Vector3.one);
                A.NfDraw("sp_g_ss_link", age, a, 1, 1, true);
                GUI.matrix = saved;
            }

            // ================= above the actors =================
            void DrawDragonGimmick22Over()
            {
                if (A.sim == null || !A.sim.InDragonBossRoom || !G22Spz)
                {
                    return;
                }

                int f = A.sim.DragonFacing, a = A.sim.DragonAction;
                float st = A.DragonSubAge;
                var p = A.ScreenPoint(A.sim.Boss.Position);

                if (g22FrontFrame != Time.frameCount)
                {
                    G22Front(p, f); // the round-22 body was not drawn this frame: the lingering front layers here
                }

                DrawSpirazziChaseDropOver(); // round 24: ChaseDrop_23 (RaidDemoApp.BakalRound24.cs)
                if (a == RaidSimulation.DragonActSwampSock && A.sim.DragonSub == RaidSimulation.SpzSsRules.SubMid && st >= 2.3f)
                {
                    A.NfDraw(
                        "sp_g_mj_wave17",
                        st - 2.3f,
                        G21Map(RaidSimulation.SpzLrRules.CentreX, RaidSimulation.SpzLrRules.CentreY),
                        1.5f,
                        f,
                        false);
                    A.NfDraw("sp_g_mj_land08", st - 2.3f, p, 1.2f, f, false);
                }

                var list = A.sim.EldirObjects;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.SpirazziDrop && o.State == 0 && a == RaidSimulation.DragonActSwampSock)
                    { // PoisonSpout drop: PARENT 50 z 600 -> the drop point
                        float age = G21Age(o.SpawnTick), u = Mathf.Clamp01(age / (RaidSimulation.SpzSwampRules.DropMs / 1000f));
                        A.NfDraw(
                            o.Variant == 1 ? "sp_g_drop_b" : "sp_g_drop_s",
                            age,
                            Vector2.Lerp(A.ScreenPoint(o.Anchor), A.ScreenPoint(o.Position), u) + new Vector2(0, -600f * (1f - u)),
                            1,
                            o.Direction,
                            true);
                    }
                    else if (o.Kind == NabelObjectiveKind.SpirazziThorn && o.Variant >= 3)
                    {
                        float age = G21Age(o.SpawnTick);

                        if (age < 1.2f)
                        {
                            continue;
                        }

                        var at = A.ScreenPoint(o.Position);
                        int row = G22ThornRow(o);
                        float sd = o.Variant == 3 ? .35f : .62f, life = RaidSimulation.SpzSwampRules.ThornLifeMs / 1000f;
                        int dir = (o.Id & 1) == 0 ? 1 : -1;
                        float rot = -10f + G21Hash((uint)o.Id, 22u, 5u) % 20u, sy = G22ThornSy[row];
                        var saved = GUI.matrix;
                        GUI.matrix = saved * Matrix4x4.TRS(
                            at,
                            Quaternion.Euler(0f, 0f, rot),
                            new Vector3(1f, sy, 1f)) * Matrix4x4.TRS(-(Vector3)at, Quaternion.identity, Vector3.one);

                        if (age < 1.2f + sd)
                        {
                            A.NfDraw(G22ThornIds[row, 0], age - 1.2f, at, 1, dir, false);
                        }
                        else if (age < life - .22f)
                        {
                            A.NfDraw(G22ThornIds[row, 1], age - 1.2f - sd, at, 1, dir, true);
                        }
                        else
                        {
                            A.NfDraw(G22ThornIds[row, 2], age - life + .22f, at, 1, dir, false);
                        }

                        GUI.matrix = saved;
                    }
                }
            }

            // ================= grabbed characters (Hismar KnockOut GRAB ON [ROTATE] 20, FlyCatch [ROTATE] 90) =================
            //  stage 1 carry / 2 thrown: 20, stage 4 FlyCatch hold: 90, stage 3 (falling after GRAB OFF): none. Counter-clockwise for the grab
            //  object facing right, mirrored for left (grab object = DragonGrabDir for KnockOut, Hismar's facing for FlyCatch). Pivot = the
            //  character's centre (PlayerObjectHeightPx / 2 over the foot) -- the engine's pivot is 미확인; the KnockOut object's own reversal at
            //  RotateEnd (Reverse.act) is not mirrored here (미확인).
            void G22GrabTilt(int id, Vector2 foot)
            {
                if (A.sim == null || !A.sim.DragonHeld(id))
                {
                    return;
                }

                int stage = A.sim.DragonGrabStage;
                float deg;
                int dir;

                if (stage == RaidSimulation.DragonGrabRules.StageCarry || stage == RaidSimulation.DragonGrabRules.StageThrown)
                {
                    deg = 20f;
                    dir = A.sim.DragonGrabDir < 0 ? -1 : 1;
                }
                else if (stage == RaidSimulation.DragonGrabRules.StageHold)
                {
                    deg = 90f;
                    dir = A.sim.DragonFacing < 0 ? -1 : 1;
                }
                else
                {
                    return;
                }

                RotateLocal(-deg * dir, foot - new Vector2(0, PlayerObjectHeightPx * .5f)); // GUI angles run clockwise on screen
            }

            // ================= sounds =================
            internal string DragonCueAct22(int d, int a)
            {
                if (d != DragonRules.Spirazzi)
                {
                    return null;
                }

                int sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActFBreath)
                {
                    return sub == RaidSimulation.SpzFbRules.SubStart
                        ? "fb_start"
                        : sub == RaidSimulation.SpzFbRules.SubLoop ? "fb_loop" : "fb_end";
                }

                if (a == RaidSimulation.DragonActSwampSock)
                {
                    return sub == RaidSimulation.SpzSsRules.SubStart ? "ss_start" : sub == RaidSimulation.SpzSsRules.SubSpout ? "ss_spout" : sub == RaidSimulation.SpzSsRules.SubReady ? "ss_ready"
                    : sub == RaidSimulation.SpzSsRules.SubLoop ? "ss_loop" : sub == RaidSimulation.SpzSsRules.SubEnd ? "ss_end" : "lr_mid";
                }

                return null;
            }

            // SwampSock_Loop ON SET ACTION PLAY SOUND 13 R_SPIRAZZI_DRAW_ST_LOOP (looped) until SwampSock_End's STOP SOUND 13
            internal void UpdateGimmick22Sounds()
            {
                UpdateSpirazziChaseDropSounds(); // round 24 (RaidDemoApp.BakalRound24.cs)
                bool want = A.inGame && A.sim != null && A.sim.InDragonBossRoom && A.sim.Mode == EncounterMode.Fighting && A.sim.BakalDragon == DragonRules.Spirazzi
                 && A.sim.DragonAction == RaidSimulation.DragonActSwampSock && A.sim.DragonSub == RaidSimulation.SpzSsRules.SubLoop;

                if (want == g22Drawing)
                {
                    return;
                }

                g22Drawing = want;

                if (!want)
                {
                    if (g22DrawSrc != null)
                    {
                        g22DrawSrc.Stop();
                    }

                    return;
                }

                if (g22DrawSrc == null)
                {
                    if (A.audioManager == null)
                    {
                        return;
                    }

                    g22DrawSrc = A.audioManager.CreateSource();
                    g22DrawSrc.playOnAwake = false;
                    g22DrawSrc.loop = true;
                    g22DrawSrc.volume = .7f;
                }

                A.LoadDragonCues();
                var n = A.DgPick("R_SPIRAZZI_DRAW_ST_LOOP");

                if (n == null)
                {
                    return;
                }

                var clip = A.audioManager.LoadSound(n);

                if (clip == null)
                {
                    return;
                }

                g22DrawSrc.clip = clip;
                g22DrawSrc.Play();
            }
        }
    }
}
