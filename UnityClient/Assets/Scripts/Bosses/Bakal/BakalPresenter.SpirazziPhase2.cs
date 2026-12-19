using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 4 (Research/bakal-dragons-restore-20261209/R4-PHASE2-SPIRAZZI.md), client side of
    //  RaidSimulation.DragonPhase.cs / .SpirazziPhase2.cs: 사룡 스피라찌 ShiftTo2Phase and the phase-2 attacks 0_Left / 1_Right / 2_Double /
    //  4_Pressure / TailPut. Art: Tools/ImportSpirazziPhase2.py -> Resources/BakalDragons/spirazziphase2.json (bodies sp2_*, 2p copies sp2x_<id>,
    //  effects sp2_*). The phase-2 body image (sparazzi_2p.img) is RaidDemoApp.SpirazziPhase2Body: DrawEffect swaps a Spirazzi body clip <id> for
    //  sp2x_<id> while Spirazzi is in phase 2. Reads only fields DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Boss incl. the
    //  DragonPhase* fields). No LINQ / no allocation in the draw paths. Layers follow the acts' [DRAW LAYER] / [DRAW LAYER LEVEL].
    //  PROJECT RULES / not drawn (labelled): 4_Pressure's PressureShockWave_00 / _17 [POS] 'TARGET' are drawn at Spirazzi (the hit's PARENT
    //  0 0; the act's target 미확인); LINK IMAGE INDEX ID 99 (sparazzi_2p_dodge.img) and the CLOSEBACK phase-2 decor are not drawn; the
    //  pressurecrack object of the transition draws nothing of its own here.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        {
            bool Sp2Here => A.sim != null && A.sim.InDragonBossRoom && A.ViewedRoom == RaidSimulation.BossRoom && A.sim.BakalDragon == DragonRules.Spirazzi;

            // ================= body (DrawSpirazziBody hook; true = drawn) =================
            bool DrawSpirazziPhase2Body(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a == RaidSimulation.DragonActPhaseShift)
                {
                    // frame 2 (240) PoisonRain_05 (-1), frame 4 (480) _02 / _09 (-1); the body; frame 4 _20, frame 24 (5520) PoisonFume_14, frame 25
                    //  (5640) _13 + PoisonFumeWave_04 (525 0 50), frame 36 (7320) PoisonFumdEnd_04 (-1) / _11
                    SprAt("sp_r_pr05", t, .24f, p, f);
                    SprAt("sp_r_pr02", t, .48f, p, f);
                    SprAt("sp_r_pr09", t, .48f, p, f);
                    SprAt("sp2_fe04", t, 7.32f, p, f);
                    A.DrawEffect("sp2_shift", t, p, A.NfK("sp2_shift"), f, tint, false);
                    SprAt("sp_r_pr20", t, .48f, p, f);
                    SprAt("sp2_f14", t, 5.52f, p, f);
                    SprAt("sp2_f13", t, 5.64f, p, f);
                    SprAt("sp2_fw04", t, 5.64f, SkasaOff(A.sim.Boss.Position, f, 525, 50), f);
                    SprAt("sp2_fe11", t, 7.32f, p, f);
                    return true;
                }

                if (a < RaidSimulation.DragonActSpzLeft || a > RaidSimulation.DragonActSpzTailPut)
                {
                    return false;
                }

                float st = A.DragonSubAge;

                switch (a)
                {
                    case RaidSimulation.DragonActSpzLeft:
                        SprAt("sp2_l_end_b", t, 4.78f, p, f); // frame 6 NomalAttack02_00 (-1)
                        A.DrawEffect("sp2_left", t, p, A.NfK("sp2_left"), f, tint, false);
                        SprAt("sp2_l_dust", t, 2f, p, f); // frame 3 NomalAttack02_14
                        SprAt("sp2_l_end_f", t, 4.94f, p, f); // frame 7 _10
                        break;
                    case RaidSimulation.DragonActSpzRight:
                        SprAt("sp2_r_end_b", t, 4.76f, p, f); // frame 9 NomalAttack01_00 (-1)
                        A.DrawEffect("sp2_right", t, p, A.NfK("sp2_right"), f, tint, false);
                        SprAt("sp2_r_dust", t, 2f, p, f); // frame 6 NomalAttack01_14
                        SprAt("sp2_r_end_f", t, 4.92f, p, f); // frame 10 _11
                        break;
                    case RaidSimulation.DragonActSpzDouble:
                        SprAt("sp_att2_start_b", t, 2f, p, f); // frame 4 NomalAttack03_16 (-1)
                        SprAt("sp_att2_end_b", t, 3f, p, f); // frame 9 _13 (-1)
                        A.DrawEffect("sp2_double", t, p, A.NfK("sp2_double"), f, tint, false);
                        SprAt("sp_att2_start_f", t, 2f, p, f); // frame 4 _27
                        SprAt("sp_att2_end_f", t, 3f, p, f); // frame 9 _19
                        break;
                    case RaidSimulation.DragonActSpzPress2:
                        A.DrawEffect("sp2_press", t, p, A.NfK("sp2_press"), f, tint, false);
                        break;
                    default:
                        {
                            int sub = A.sim.DragonSub;
                            string id = sub == SpirazziPhase2Rules.SubStart ? "sp2_ts" : sub == SpirazziPhase2Rules.SubLoop ? "sp2_tl" : "sp2_te";
                            A.DrawEffect(id, st, p, A.NfK(id), f, tint, sub == SpirazziPhase2Rules.SubLoop);

                            if (sub == SpirazziPhase2Rules.SubStart)
                            {
                                SprAt("sp2_ts13", st, .72f, p, f); // frame 5 TailPutStart_13
                            }
                            else if (sub == SpirazziPhase2Rules.SubLoop)
                            {
                                A.NfDraw("sp2_tl02", st, p, 1, f, true); // ON SET ACTION TailPutLoop_02
                            }
                            else
                            {
                                A.NfDraw("sp2_te08", st, p, 1, f, false); // frame 0 TailPutEnd_08
                            }

                            break;
                        }
                }

                return true;
            }

            // ================= under the actors (DrawSpirazziGround hook): SIMPLE WARNINGs, BOTTOM layers =================
            void DrawSpirazziPhase2Ground(int f)
            {
                if (!Sp2Here)
                {
                    return;
                }

                int a = A.sim.DragonAction;
                var bw = A.sim.Boss.Position;
                var p = A.ScreenPoint(bw);
                float t = A.SkasaAge;

                switch (a)
                {
                    case RaidSimulation.DragonActPhaseShift:
                        // frame 7 (1010) PoisonRain_00 (BOTTOM); frames 8..9 GliderRise_00 (BOTTOM) at the take-off; NEXT BEHAVIOR 2 (2100) SIMPLE
                        //  WARNING at the map centre 800 TIME 1200 POST 100; 3480 PressureShockWave_00 (BOTTOM) at the map centre; frame 25 (5640)
                        //  PoisonFume_10 (BOTTOM), frame 36 (7320) PoisonFumdEnd_00 (BOTTOM)
                        SprAt("sp_r_pr00", t, 1.01f, p, f);
                        SprAt("sp_r_gr00", t, 1.44f, G21Map(A.sim.DragonVar[SpirazziPhase2Rules.VFromX], A.sim.DragonVar[SpirazziPhase2Rules.VFromY]), f);
                        A.DrawSimpleWarningCircle(SprMid, SpirazziPhase2Rules.ShiftWarnSize, t - SpirazziPhase2Rules.ShiftWarnMs / 1000f,
                            SpirazziPhase2Rules.ShiftWarnTimeMs / 1000f, SpirazziPhase2Rules.ShiftWarnPostMs / 1000f, 0);
                        SprAt("sp_r_prwave", t, SpirazziPhase2Rules.ShiftCrackMs / 1000f, SprMid, f);
                        SprAt("sp2_f10", t, 5.64f, p, f);
                        SprAt("sp2_fe00", t, 7.32f, p, f);
                        break;
                    case RaidSimulation.DragonActSpzLeft:
                        // frame 0 SIMPLE WARNING PARENT (610, 0) SIZE 700 TIME 2000 POST 0 (FOLLOWING); frame 3 ShockWave / TailStamp (BOTTOM, 610 20)
                        A.DrawSimpleWarningCircle(SkasaOff(bw, f, SpirazziPhase2Rules.LeftX, SpirazziPhase2Rules.LeftY), SpirazziPhase2Rules.ClawRange * 2, t, SpirazziPhase2Rules.WarnMs / 1000f, 0f, 0);
                        SprAt("sp2_l_wave", t, 2f, SkasaOff(bw, f, 610, 20), f);
                        SprAt("sp2_l_stamp", t, 2f, SkasaOff(bw, f, 610, 20), f);
                        break;
                    case RaidSimulation.DragonActSpzRight:
                        A.DrawSimpleWarningCircle(SkasaOff(bw, f, SpirazziPhase2Rules.RightX, SpirazziPhase2Rules.RightY), SpirazziPhase2Rules.ClawRange * 2, t, SpirazziPhase2Rules.WarnMs / 1000f, 0f, 0);
                        SprAt("sp2_r_stamp", t, 2f, SkasaOff(bw, f, 600, 100), f);
                        SprAt("sp2_r_wave", t, 2f, SkasaOff(bw, f, 600, 100), f);
                        break;
                    case RaidSimulation.DragonActSpzDouble:
                        // the warning (650, 0) 800 follows the dragon (before the 80 px lunge); frame 4 ShockWave (620 10) / TailStamp (620 -20, 590 50);
                        //  frame 8 (2840) NomalAttack03_08 (BOTTOM)
                        A.DrawSimpleWarningCircle(SkasaOff(bw, f, SpirazziPhase2Rules.DoubleWarnX, 0), SpirazziPhase2Rules.DoubleRange * 2, t, SpirazziPhase2Rules.WarnMs / 1000f, 0f, 0);
                        SprAt("sp_att2_wave", t, 2f, SkasaOff(bw, f, 620, 10), f);
                        SprAt("sp2_d_stamp", t, 2f, SkasaOff(bw, f, 620, -20), f);
                        SprAt("sp2_d_stamp", t, 2f, SkasaOff(bw, f, 590, 50), f);
                        SprAt("sp_att2_end_bb", t, 2.84f, p, f);
                        break;
                    case RaidSimulation.DragonActSpzPress2:
                        A.DrawSimpleWarningCircle(p, SpirazziPhase2Rules.PressRange * 2, t, SpirazziPhase2Rules.WarnMs / 1000f, 0f, 0);
                        SprAt("sp2_p_wave", t, 2.04f, p, f); // frame 7 PressureShockWave_00 (BOTTOM)
                        break;
                    case RaidSimulation.DragonActSpzTailPut:
                        {
                            float st = A.DragonSubAge;
                            int sub = A.sim.DragonSub;

                            if (sub == SpirazziPhase2Rules.SubStart) SprAt("sp2_ts00", st, .72f, p, f); // frame 5 TailPutStart_00 (BOTTOM -1)
                            else if (sub == SpirazziPhase2Rules.SubLoop) A.NfDraw("sp2_tl00", st, p, 1, f, true); // TailPutLoop_00 (BOTTOM -1)
                            else A.NfDraw("sp2_te02", st, p, 1, f, false); // TailPutEnd_02 (BOTTOM -1)

                            break;
                        }
                }
            }

            // ================= over the actors (DrawDragon over list): COVER layers and the tailputtargets =================
            void DrawSpirazziPhase2Over()
            {
                if (!Sp2Here)
                {
                    return;
                }

                int a = A.sim.DragonAction, f = A.sim.DragonFacing;
                float t = A.SkasaAge;

                if (a == RaidSimulation.DragonActPhaseShift)
                {
                    SprAt("sp_r_gr23", t, 1.44f, G21Map(A.sim.DragonVar[SpirazziPhase2Rules.VFromX], A.sim.DragonVar[SpirazziPhase2Rules.VFromY]), f); // COVER
                }
                else if (a == RaidSimulation.DragonActSpzPress2)
                {
                    SprAt("sp2_p_wave17", t, 2.04f, A.ScreenPoint(A.sim.Boss.Position), f); // frame 7 PressureShockWave_17
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.RoomId == A.ViewedRoom && o.Kind == NabelObjectiveKind.SpirazziTailTarget)
                    {
                        A.NfDraw("sp2_target", (now - o.SpawnTick) / 60f, A.ScreenPoint(o.Position), 1, 1, true); // tailputtarget_basic.act
                    }
                }
            }

            // ================= sounds (RaidDemoApp.UpdateDragonCues) =================
            internal string DragonCueActSp2(int d, int a)
            {
                if (d != DragonRules.Spirazzi || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return null;
                }

                switch (a)
                {
                    case RaidSimulation.DragonActPhaseShift: return "sp2_shift";
                    case RaidSimulation.DragonActSpzLeft: return "sp2_left";
                    case RaidSimulation.DragonActSpzRight: return "sp2_right";
                    case RaidSimulation.DragonActSpzDouble: return "sp2_double";
                    case RaidSimulation.DragonActSpzPress2: return "sp2_press";
                    case RaidSimulation.DragonActSpzTailPut:
                        {
                            int sub = A.sim.DragonSub;
                            return sub == SpirazziPhase2Rules.SubStart ? "sp2_ts" : sub == SpirazziPhase2Rules.SubLoop ? "sp2_tl" : "sp2_te";
                        }
                }

                return null;
            }
        }

        // ================= the phase-2 body image: Spirazzi body clip <id> -> sp2x_<id> (sparazzi_2p.img) =================
        readonly System.Collections.Generic.Dictionary<string, string> sp2BodyMap = new System.Collections.Generic.Dictionary<string, string>();

        string SpirazziPhase2Body(string id)
        {
            if (sim == null || id == null || id.Length < 3 || id[0] != 's' || !sim.DragonPhaseTwo || sim.BakalDragon != DragonRules.Spirazzi
                || (id[1] != 'p' && id[1] != 'b') || id.StartsWith("sp2", System.StringComparison.Ordinal))
            {
                return id;
            }

            string to;

            if (!sp2BodyMap.TryGetValue(id, out to))
            {
                string x = "sp2x_" + id; // once per id
                to = fx.ContainsKey(x) ? x : id;

                if (fx.Count > 0)
                {
                    sp2BodyMap[id] = to; // after the manifests are in
                }
            }

            return to;
        }
    }
}
