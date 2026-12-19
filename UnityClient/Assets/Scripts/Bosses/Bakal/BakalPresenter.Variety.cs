using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-22 BAKAL-VARIETY round 1 (Research/BAKAL-VARIETY-ROUND1-20261122.md), client side of RaidSimulation.BakalVariety.cs: 냉룡 스카사
    //  WingAttack / Skasa_Move, 사룡 스피라찌 Normal_Att_1 / Bite_Start + Bite / Pressure, 광룡 히스마 RoarShoot (+ MoveBack). Art:
    //  Tools/ImportBakalVariety.py -> Resources/BakalDragons/variety.json (bodies sk_v_* / sp_v_* / hm_v_*, effects). Reads only fields
    //  DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Boss). No LINQ / no allocation in the draw paths.
    //  Timings / positions are the acts' (see the sim file's header); z arcs of the jumps (PARABOLA z offsets 100 / 100 / 80 / 50) are drawn here only.
    //  Not drawn (labelled): the sounds of these acts (no cue entries yet), HismarWideExplosion_Area's moving Slash_Normal (berserk gauge, not built),
    //  pressurecrack_2nd's WarningFloor layers (their images compose to an empty atlas).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            const float BvAlpha178 = 178f / 255f, BvAlpha15 = 15f / 255f, BvAlpha70 = 70f / 255f;

            Vector2 BvFrom => DragonRules.World(
                A.sim.CurrentDragonGeo,
                A.sim.DragonVar[BakalVarietyRules.VFromX],
                A.sim.DragonVar[BakalVarietyRules.VFromY]);

            Vector2 BvTo => DragonRules.World(
                A.sim.CurrentDragonGeo,
                A.sim.DragonVar[BakalVarietyRules.VToX],
                A.sim.DragonVar[BakalVarietyRules.VToY]);

            static float BvArc(float t, float t0, float t1, float h)
            {
                if (t < t0 || t > t1 || t1 <= t0)
                {
                    return 0f;
                }

                float u = (t - t0) / (t1 - t0);
                return 4f * h * u * (1f - u);
            }

            // ================= bodies (hooks in DrawSkasaBoss / DrawHismarBody / DrawSpirazziBody; true = drawn) =================
            bool DrawBakalVarietyBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a < RaidSimulation.DragonActSkasaWing || a > RaidSimulation.DragonActHismarRoarShoot)
                {
                    return false;
                }

                int sub = A.sim.DragonSub;
                float st = A.DragonSubAge;

                if (a == RaidSimulation.DragonActSkasaWing)
                {
                    if (sub == 0)
                    {
                        var q = p - new Vector2(0, BvArc(st, .66f, 1.34f, 100f));

                        if (st >= 1.34f)
                        {
                            A.NfDraw("sk_v_wjump_s", st - 1.34f, q, 1, f, false); // SUB ANI start 8 depth -1
                        }

                        A.DrawEffect("sk_v_wjump", st, q, A.NfK("sk_v_wjump"), f, tint, false);

                        if (st >= .66f)
                        {
                            A.NfDraw("sk_v_wjump_fx", st - .66f, A.ScreenPoint(BvFrom), 1, f, false);
                        }

                        if (st >= 1.34f)
                        {
                            A.NfDraw("sk_v_wjump_land", st - 1.34f, p, 1, f, false);
                        }
                    }
                    else
                    {
                        A.NfDraw("sk_v_wattack_back", st, p, 1, f, false);
                        A.DrawEffect("sk_v_wattack", st, p, A.NfK("sk_v_wattack"), f, tint, false);
                        A.NfDraw("sk_v_wattack_front", st, p, 1, f, false);
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSkasaMove)
                {
                    if (sub == 0)
                    {
                        A.DrawEffect("sk_v_mready", st, p, A.NfK("sk_v_mready"), f, tint, false);
                    }
                    else
                    {
                        A.DrawEffect(
                            "sk_v_mattack",
                            st,
                            p - new Vector2(0, BvArc(st, .126f, .486f, 100f)),
                            A.NfK("sk_v_mattack"),
                            f,
                            tint,
                            false);
                        A.NfDraw("sk_v_mhop", st, A.ScreenPoint(BvFrom), 1, f, false);

                        if (st >= .486f)
                        {
                            var land = SkasaOff(A.sim.Boss.Position, f, 150, 0);
                            A.NfDraw("sk_v_mland_back", st - .486f, land, 1.25f, f, false);
                            A.NfDraw("sk_v_mland_f", st - .486f, land, 1.25f, f, false);
                        }
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSpzAtt1)
                {
                    if (t >= 2.28f)
                    {
                        A.NfDraw("sp_v_att1_bb", t - 2.28f, p, 1, f, false);
                    }

                    if (t >= 2.44f)
                    {
                        A.NfDraw("sp_v_att1_bf", t - 2.44f, p, 1, f, false); // level -1 (behind)
                    }

                    A.DrawEffect("sp_v_att1", t, p, A.NfK("sp_v_att1"), f, tint, false);

                    if (t >= 1.48f)
                    {
                        A.NfDraw("sp_v_att1_dust", t - 1.48f, p, 1, f, false);
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSpzBite)
                {
                    if (sub == 0)
                    {
                        var q = p - new Vector2(0, BvArc(st, .94f, 1.3f, 80f));

                        if (st >= .94f)
                        {
                            A.NfDraw("sp_v_bs_dust", st - .94f, q, 1, f, false);
                        }

                        A.DrawEffect("sp_v_backjump", st, q, A.NfK("sp_v_backjump"), f, tint, false);
                    }
                    else
                    {
                        if (st < 1.2f)
                        {
                            A.NfDraw("sp_v_bs_land_b", st, A.ScreenPoint(BvFrom), 1, f, false);
                        }

                        if (st >= .96f)
                        {
                            A.NfDraw("sp_v_bite_smoke_b", st - .96f, p, 1, f, false);
                        }

                        if (st >= 1.96f)
                        {
                            A.NfDraw("sp_v_bite_crack_b", st - 1.96f, A.ScreenPoint(BvFrom), 1, f, false);
                        }

                        if (st >= 2.32f)
                        {
                            A.NfDraw("sp_v_bite_end_b", st - 2.32f, p, 1, f, false);
                        }

                        A.DrawEffect("sp_v_bite", st, p, A.NfK("sp_v_bite"), f, tint, false);

                        if (st < 1.2f)
                        {
                            A.NfDraw("sp_v_bs_land_f", st, A.ScreenPoint(BvFrom), 1, f, false);
                        }

                        if (st >= .96f)
                        {
                            A.NfDraw("sp_v_bite_smoke_f", st - .96f, p, 1, f, false);
                        }

                        if (st >= 1.96f)
                        {
                            A.NfDraw("sp_v_bite_crack_f", st - 1.96f, A.ScreenPoint(BvFrom), 1, f, false);
                            A.NfDraw("sp_v_bite_body", st - 1.96f, p, 1, f, false);
                        }

                        if (st >= 2.32f)
                        {
                            A.NfDraw("sp_v_bite_end_f", st - 2.32f, p, 1, f, false);
                        }
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSpzPressure)
                {
                    A.DrawEffect("sp_v_pressure", t, p, A.NfK("sp_v_pressure"), f, tint, false);
                    return true;
                }

                // Hismar RoarShoot
                if (sub == BakalVarietyRules.SubReady)
                {
                    A.DrawEffect("hm_v_rsready", st, p, A.NfK("hm_v_rsready"), f, tint, false);
                    A.NfDraw("hm_v_rsready_s", st, p, 1, f, false);
                }
                else if (sub == BakalVarietyRules.SubMoveBack)
                {
                    var q = p - new Vector2(0, BvArc(st, .94f, 1.58f, 50f));
                    A.DrawEffect("hm_v_moveback", st, q, A.NfK("hm_v_moveback"), f, tint, false);

                    if (st >= 1.58f)
                    {
                        var d = SkasaOff(A.sim.Boss.Position, f, -30, 0);
                        A.NfDraw("hm_v_mb_dustb", st - 1.58f, d, 1, f, false);
                        A.NfDraw("hm_v_mb_dustf", st - 1.58f, d, 1, f, false);
                    }
                }
                else
                {
                    A.DrawEffect("hm_v_rshoot", st, p, A.NfK("hm_v_rshoot"), f, tint, false);
                    A.NfDraw("hm_v_rshoot_s1", st, p, 1, f, false);

                    if (st >= .48f)
                    {
                        A.NfDraw("hm_v_rshoot_s2", st - .48f, p, 1, f, false);
                    }

                    if (st >= 1.86f)
                    {
                        A.NfDraw("hm_v_flyrush", st - 1.86f, p, 1, f, false);
                    }
                }

                return true;
            }

            // ================= under the actors (DrawSkasaGround hook): SIMPLE WARNINGs and BOTTOM layers =================
            void DrawBakalVarietyGround(int f)
            {
                if (A.sim == null || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                int a = A.sim.DragonAction;
                var b = A.sim.Boss;
                float t = A.SkasaAge, st = A.DragonSubAge;
                int sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActSkasaWing)
                {
                    if (sub == 0 && st >= 1.34f)
                    {
                        A.NfDraw("sk_v_wjump_landb", st - 1.34f, A.ScreenPoint(b.Position), 1, f, false);
                    }

                    if (sub == 1)
                    {
                        A.DrawSimpleWarningBox(SkasaOff(b.Position, f, 850, 100), 1700, 200, st, 1.05f, .05f, 0);
                        A.DrawSimpleWarningBox(SkasaOff(b.Position, f, 850, -100), 1700, 200, st - 1.15f, 1.05f, .05f, 0);
                    }
                }
                else if (a == RaidSimulation.DragonActSkasaMove)
                {
                    if (sub == 0)
                    {
                        A.DrawSimpleWarningBox(SkasaOff(b.Position, f, 575, 20), 1150, 350, st, 2f, .5f, 0);
                    }
                    else if (st >= .486f)
                    {
                        A.NfDraw("sk_v_mland_b", st - .486f, SkasaOff(b.Position, f, 150, 0), 1.25f, f, false);
                    }
                }
                else if (a == RaidSimulation.DragonActSpzAtt1)
                {
                    A.DrawSimpleWarningCircleAlpha(
                        SkasaOff(b.Position, f, 610, 20),
                        BakalVarietyRules.Att1WarnSize,
                        t - .12f,
                        1.36f,
                        .1f,
                        0,
                        BvAlpha178,
                        1f);
                }
                else if (a == RaidSimulation.DragonActSpzBite)
                {
                    if (sub == 0)
                    {
                        A.DrawSimpleWarningCircleAlpha(
                            SkasaOff(BvFrom, f, -400, 0),
                            BakalVarietyRules.BackWarnSize,
                            st,
                            1f,
                            0f,
                            0,
                            BvAlpha178,
                            1f);
                    }
                    else
                    {
                        A.DrawSimpleWarningBox(SkasaOff(BvFrom, f, 600, 0), 1200, 150, st - .12f, 2f, .1f, 0, false, BvAlpha178, 1f);

                        if (st >= 1.96f)
                        {
                            A.NfDraw("sp_v_bite_crack_bt", st - 1.96f, A.ScreenPoint(BvFrom), 1, f, false);
                        }

                        if (st >= 2.32f)
                        {
                            A.NfDraw("sp_v_bite_end_bt", st - 2.32f, A.ScreenPoint(b.Position), 1, f, false);
                        }
                    }
                }
                else if (a == RaidSimulation.DragonActSpzPressure)
                {
                    var c = A.ScreenPoint(BvTo);
                    A.DrawSimpleWarningCircleAlpha(c, BakalVarietyRules.PressWarnSize, t, 2f, .1f, 0, BvAlpha178, 1f);

                    if (t >= 2f)
                    {
                        A.NfDraw("sp_v_crack", t - 2f, c, 1, f, false);

                        if (t >= 3.16f)
                        {
                            A.NfDraw("sp_v_crack2_wb", t - 3.16f, c, 1, f, false);
                        }
                    }
                } // pressurecrack (layer bottom); 2nd frame 5 = 1160 ms
                else if (a == RaidSimulation.DragonActHismarRoarShoot)
                {
                    if (sub == BakalVarietyRules.SubReady)
                    {
                        BvRoarShootBoxes(b.Position, f, st - .42f, 850, 200, 46, 123);
                    }
                    else if (sub == BakalVarietyRules.SubMoveBack)
                    {
                        var tgt = A.ScreenPoint(DragonRules.World(
                            A.sim.CurrentDragonGeo,
                            A.sim.DragonVar[BakalVarietyRules.VToX],
                            A.sim.DragonVar[BakalVarietyRules.VFromY]));
                        A.NfDraw("hm_v_mb_warn", st, tgt, 1, 1, false);
                        A.DrawSimpleWarningCircleAlpha(tgt, 700, st, .86f, .1f, 0, BvAlpha70, 1f);

                        if (st >= 1.58f)
                        {
                            A.NfDraw("hm_v_mb_bottom", st - 1.58f, SkasaOff(b.Position, f, -30, 0), 1, f, false);
                        }

                        BvRoarShootBoxes(b.Position, f, st - 1.72f, 800, 200, 40, 120);
                    }
                    else if (st >= 1.86f)
                    {
                        A.NfDraw("hm_v_flyrush_b", st - 1.86f, A.ScreenPoint(b.Position), 1, f, false);
                    }
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || o.Kind != NabelObjectiveKind.SkasaWingExp)
                    {
                        continue;
                    }

                    A.NfDraw("sk_v_exp_b", (now - o.SpawnTick) / 60f, A.ScreenPoint(o.Position), 1, o.Direction, false);
                }
            }

            // RoarShootReady frame 3 / MoveBack frame 6: the main box (POST 100) and two YELLOW side bars (POST 500), TIME 1800, GAUGE ALPHA 15
            void BvRoarShootBoxes(Vector2 at, int f, float age, float w, float h, float barH, float barY)
            {
                if (age < 0f)
                {
                    return;
                }

                float cx = 250f + w * .5f;
                A.DrawSimpleWarningBox(SkasaOff(at, f, cx, 0), w, h, age, 1.8f, .1f, 0, false, BvAlpha15, 1f);
                A.DrawSimpleWarningBox(SkasaOff(at, f, cx, -barY), w, barH, age, 1.8f, .5f, 4, false, BvAlpha15, 1f);
                A.DrawSimpleWarningBox(SkasaOff(at, f, cx, barY), w, barH, age, 1.8f, .5f, 4, false, BvAlpha15, 1f);
            }

            // ================= over the actors (DrawSkasaOver hook): objects =================
            void DrawBakalVarietyOver()
            {
                if (A.sim == null || !A.sim.InDragonBossRoom)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.SkasaWingExp)
                    {
                        A.NfDraw("sk_v_exp", (now - o.SpawnTick) / 60f, A.ScreenPoint(o.Position), 1, o.Direction, false);
                    }
                    else if (o.Kind == NabelObjectiveKind.HismarRoarShoot)
                    {
                        A.NfDraw(
                            "hm_v_shot",
                            (now - o.SpawnTick) / 60f,
                            A.ScreenPoint(o.Position) - new Vector2(0, BakalVarietyRules.RsShotZ),
                            1,
                            o.Direction,
                            false);
                    }
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActSpzPressure && A.ViewedRoom == RaidSimulation.BossRoom)
                {
                    float t = A.SkasaAge;

                    if (t >= 2f)
                    {
                        A.NfDraw("sp_v_crack_n", t - 2f, A.ScreenPoint(BvTo), 1, A.sim.DragonFacing, false);
                    }

                    if (t >= 3.16f)
                    {
                        A.NfDraw("sp_v_crack2_w", t - 3.16f, A.ScreenPoint(BvTo), 1, A.sim.DragonFacing, false);
                    }
                }
            }
            // ================= QA captures (--flow-auto / --dawn-auto runs, called from BakalQaCaptures): one PNG per new action at a telling moment =================
            int bvQaShots;
            static readonly string[] BvQaName =
            {
                "bvar-skasa-wing",
                "bvar-skasa-move",
                "bvar-spirazzi-att1",
                "bvar-spirazzi-bite",
                "bvar-spirazzi-pressure",
                "bvar-hismar-roarshoot"
            };
            static readonly float[] BvQaSubAge =
            {
                1.6f,
                .55f,
                1.6f,
                2.1f,
                2.3f,
                2.0f
            }; // wing waves, move landing, att1 hit, bite lunge, pressure crack, the shots
            static readonly int[] BvQaSub = { 1, 1, -1, 1, -1, BakalVarietyRules.SubShoot };

            internal void BvQaCaptures()
            {
                if (!A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                int a = A.sim.DragonAction - RaidSimulation.DragonActSkasaWing;

                if (a < 0 || a > 5 || (bvQaShots & (1 << a)) != 0)
                {
                    return;
                }

                float age = BvQaSub[a] < 0 ? A.SkasaAge : (A.sim.DragonSub == BvQaSub[a] ? A.DragonSubAge : -1f);

                if (age < BvQaSubAge[a] || age > BvQaSubAge[a] + .5f)
                {
                    return;
                }

                bvQaShots |= 1 << a;
                Qa.Capture(BvQaName[a] + ".png");
                Debug.Log("[BAKAL_QA_CAPTURE] " + BvQaName[a] + ".png tick=" + A.sim.TickIndex + " act=" + A.sim.DragonAction + " sub=" + A.sim.DragonSub);
            }
        }
    }
}
