using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 3 (Research/bakal-dragons-restore-20261209/R3-SPIRAZZI.md), client side of RaidSimulation.SpirazziRestore.cs:
    //  사룡 스피라찌 17 PoisonBreath / 21 ChaseDrop / 22 PoisonRain / 28 JumpDown. Art: Tools/ImportSpirazziRestore.py -> Resources/BakalDragons/
    //  spirazzirestore.json (bodies sp_r_*, effects sp_r_*). Reads only fields DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Boss). No
    //  LINQ / no allocation in the draw paths. Layers follow the acts' [DRAW LAYER] / [DRAW LAYER LEVEL]: level -1 behind the body, BOTTOM on the
    //  ground pass, COVER on the over pass. The JumpDown bigdroppoisons are the existing SpirazziDrop drawing (BakalPresenter.Round21.cs).
    //  PROJECT RULES / not drawn (labelled): poisonRain_Start's GliderRise_00 / _23 [OFFSET] 'o:map_left_x - getX ...' is drawn at the take-off point
    //  (the expression's result 미확인); the JumpDown acts' Cast/PoisonSockLoopBottom_00 + Wave066 (a [FRAME] 4 / 5 trigger whose owner 미확인) are not
    //  drawn; poisonrainmanager's TargetMaker.ani (a dummy) is not drawn; the loop sounds (PLAY SOUND 10 / 12) are played once (no loop channel).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        {
            // ================= body (DrawSpirazziBody hook; true = drawn) =================
            bool DrawSpirazziRestoreBody(int a, Vector2 p, int f, Color tint)
            {
                if (a < RaidSimulation.DragonActSpzPoisonBreath || a > RaidSimulation.DragonActSpzJumpDown)
                {
                    return false;
                }

                int sub = A.sim.DragonSub;
                float st = A.DragonSubAge;

                if (a == RaidSimulation.DragonActSpzPoisonBreath)
                {
                    if (sub == SpirazziRestoreRules.SubStart)
                    {
                        // frame 0 _09 (-1), frame 4 (480) _08 / _05 (-1), frame 9 (1540) _01 (-1); frame 1 (120) _12, frame 9 _18
                        SprAt("sp_r_bs09", st, 0f, p, f);
                        SprAt("sp_r_bs08", st, .48f, p, f);
                        SprAt("sp_r_bs05", st, .48f, p, f);
                        SprAt("sp_r_bs01", st, 1.54f, p, f);
                        A.DrawEffect("sp_r_bs", st, p, A.NfK("sp_r_bs"), f, tint, false);
                        SprAt("sp_r_bs12", st, .12f, p, f);
                        SprAt("sp_r_bs18", st, 1.54f, p, f);
                    }
                    else if (sub == SpirazziRestoreRules.SubLoop)
                    {
                        A.NfDraw("sp_r_bl01", st, p, 1, f, true); // ON SET ACTION _01 (-1)
                        A.DrawEffect("sp_r_bl", st, p, A.NfK("sp_r_bl"), f, tint, true);
                        A.NfDraw("sp_r_bl04", st, p, 1, f, true);
                    }
                    else
                    {
                        // frame 0 _17 / _22 (-1), frame 3 (660) _19 (-1); frame 0 _29, frame 3 _42 + PressureShockWave_15
                        SprAt("sp_r_be17", st, 0f, p, f);
                        SprAt("sp_r_be22", st, 0f, p, f);
                        SprAt("sp_r_be19", st, .66f, p, f);
                        A.DrawEffect("sp_r_be", st, p, A.NfK("sp_r_be"), f, tint, false);
                        SprAt("sp_r_be29", st, 0f, p, f);
                        SprAt("sp_r_be42", st, .66f, p, f);
                        SprAt("sp_r_bw15", st, .66f, p, f);
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSpzChaseDrop)
                {
                    string id = sub == SpirazziRestoreRules.SubStart ? "sp_r_cs" : sub == SpirazziRestoreRules.SubLoop ? "sp_r_cl" : "sp_r_ce";
                    A.DrawEffect(id, st, p, A.NfK(id), f, tint, sub == SpirazziRestoreRules.SubLoop);

                    if (sub == SpirazziRestoreRules.SubLoop)
                    {
                        A.NfDraw("sp_r_cprev", st, p, 1, f, false); // frame 0 ChaseDropPreview_05 (PARENT)
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSpzPoisonRain)
                {
                    if (sub == SpirazziRestoreRules.SubStart)
                    {
                        // frame 1 (120) PoisonRain_05 (-1), frame 3 (360) _02 / _09 (-1); frame 3 _20
                        SprAt("sp_r_pr05", st, .12f, p, f);
                        SprAt("sp_r_pr02", st, .36f, p, f);
                        SprAt("sp_r_pr09", st, .36f, p, f);
                        A.DrawEffect("sp_r_rs", st, p, A.NfK("sp_r_rs"), f, tint, false);
                        SprAt("sp_r_pr20", st, .36f, p, f);
                    }
                    else if (sub == SpirazziRestoreRules.SubLoop)
                    {
                        A.DrawEffect("sp_r_rl", st, p, A.NfK("sp_r_rl"), f, tint, true);
                    }
                    else
                    {
                        A.DrawEffect("sp_r_re", st, p, A.NfK("sp_r_re"), f, tint, false);
                    }

                    return true;
                }

                // 28 JumpDown
                if (sub == SpirazziRestoreRules.SubStart)
                {
                    // frame 7 (1760) GliderRise_02 (-1) / _09 / _14 / GliderLand_08 (80 %), Middle_13 (80 %)
                    SprAt("sp_r_js_r02", st, 1.76f, p, f);
                    A.DrawEffect("sp_r_js", st, p, A.NfK("sp_r_js"), f, tint, false);
                    SprAt("sp_r_js_r09", st, 1.76f, p, f);
                    SprAt("sp_r_js_r14", st, 1.76f, p, f);
                    SprAt("sp_r_js_l08", st, 1.76f, p, f, .8f);
                    SprAt("sp_r_js_m13", st, 1.76f, p, f, .8f);
                }
                else
                {
                    // frame 7 (800) GliderRise_02 (-1) / _09 / _14 / GliderLand_08 at PARENT -150, Middle_13
                    var q = SkasaOff(A.sim.Boss.Position, f, -150, 0);
                    SprAt("sp_r_je_r02", st, .8f, q, f);
                    A.DrawEffect("sp_r_je", st, p, A.NfK("sp_r_je"), f, tint, false);
                    SprAt("sp_r_je_r09", st, .8f, q, f);
                    SprAt("sp_r_je_r14", st, .8f, q, f);
                    SprAt("sp_r_je_l08", st, .8f, q, f);
                    SprAt("sp_r_je_m13", st, .8f, p, f);
                }

                return true;
            }

            void SprAt(string id, float st, float at, Vector2 p, int f, float scale = 1f)
            {
                if (st >= at)
                {
                    A.NfDraw(id, st - at, p, scale, f, false);
                }
            }

            Vector2 SprAim => G21Map(A.sim.DragonVar[SpirazziRestoreRules.VAimX], A.sim.DragonVar[SpirazziRestoreRules.VAimY]);
            Vector2 SprMid => G21Map(SpirazziRestoreRules.MapCenterX, SpirazziRestoreRules.MapCenterY);

            // ================= under the actors (DrawSpirazziGround hook): SIMPLE WARNINGs, BOTTOM layers, bottom objects =================
            void DrawSpirazziRestoreGround(int f)
            {
                if (A.sim == null || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom || A.sim.BakalDragon != DragonRules.Spirazzi)
                {
                    return;
                }

                int a = A.sim.DragonAction, sub = A.sim.DragonSub;
                var p = A.ScreenPoint(A.sim.Boss.Position);
                float st = A.DragonSubAge;

                if (a == RaidSimulation.DragonActSpzPoisonBreath)
                {
                    if (sub == SpirazziRestoreRules.SubLoop)
                    {
                        A.NfDraw("sp_r_bl00", st, p, 1, f, true); // ON SET ACTION BottomBreathLoop_00 (BOTTOM)
                    }
                    else if (sub == SpirazziRestoreRules.SubEnd)
                    {
                        // ON SET ACTION SIMPLE WARNING at PARENT SIZE (600 - 300) x 2 TIME 660; frame 0 _13 (BOTTOM), frame 3 PressureShockWave_00 (BOTTOM)
                        A.DrawSimpleWarningCircle(p, SpirazziRestoreRules.BreathWarnSize, st, SpirazziRestoreRules.BreathWarnTimeMs / 1000f, 0f, 0);
                        A.NfDraw("sp_r_be13", st, p, 1, f, false);
                        SprAt("sp_r_bw00", st, .66f, p, f);
                    }
                }
                else if (a == RaidSimulation.DragonActSpzPoisonRain)
                {
                    if (sub == SpirazziRestoreRules.SubStart)
                    {
                        SprAt("sp_r_pr00", st, .89f, p, f); // frame 6 (890) PoisonRain_00 (BOTTOM)
                        // frames 7..8 GliderRise_00 (BOTTOM) at the take-off (PROJECT RULE, see the header)
                        SprAt("sp_r_gr00", st, 1.32f, G21Map(A.sim.DragonVar[SpirazziRestoreRules.VFromX], A.sim.DragonVar[SpirazziRestoreRules.VFromY]), f);
                    }
                    else if (sub == SpirazziRestoreRules.SubLoop)
                    {
                        // after the move (CHECK TIME att_13_rain_time 6000): SIMPLE WARNING at (885, 230) SIZE 1500 TIME 1500 POST 300
                        A.DrawSimpleWarningCircle(
                            SprMid,
                            SpirazziRestoreRules.RainWarnSize,
                            st - SpirazziRestoreRules.RainTimeMs / 1000f,
                            SpirazziRestoreRules.RainWarnTimeMs / 1000f,
                            SpirazziRestoreRules.RainWarnPostMs / 1000f,
                            0);
                    }
                    else
                    {
                        // frames 0..2 PressureShockWave_00 (BOTTOM, map centre y - 100), frame 3 Crack_00 (BOTTOM)
                        A.NfDraw("sp_r_prwave", st, G21Map(SpirazziRestoreRules.MapCenterX, SpirazziRestoreRules.MapCenterY - 100f), 1, f, false);
                        SprAt("sp_r_prcrack", st, SpirazziRestoreRules.RainCrackMs / 1000f, SprMid, f);
                    }
                }
                else if (a == RaidSimulation.DragonActSpzJumpDown)
                {
                    if (sub == SpirazziRestoreRules.SubStart)
                    {
                        A.DrawSimpleWarningCircle(SprAim, SpirazziRestoreRules.JumpWarnSize, st, SpirazziRestoreRules.JumpWarnTimeMs / 1000f, SpirazziRestoreRules.JumpWarnPostMs / 1000f, 0);
                        SprAt("sp_r_js_m03", st, 1.76f, p, f, .8f); // frame 7 Middle_03 (BOTTOM 80 %)
                        SprAt("sp_r_js_w00", st, SpirazziRestoreRules.JumpLandMs / 1000f, SprAim, f, 1.5f); // frame 19 at TARGET (150 %)
                    }
                    else
                    {
                        A.DrawSimpleWarningCircle(SprMid, SpirazziRestoreRules.EndWarnSize, st, SpirazziRestoreRules.EndWarnTimeMs / 1000f, SpirazziRestoreRules.EndWarnPostMs / 1000f, 0);
                        SprAt("sp_r_je_m03", st, .8f, p, f);
                        SprAt("sp_r_je_w00", st, SpirazziRestoreRules.EndLandMs / 1000f, SprMid, f, 2f); // frame 20 at TARGET = mid_pos (200 %)
                    }
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.SpirazziRestoreKind(o.Kind))
                    {
                        continue;
                    }

                    float age = (now - o.SpawnTick) / 60f, sa = (now - o.StateStartTick) / 60f;
                    var c = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SpirazziPoisonCloud:
                            if (o.State == 1)
                            {
                                // Boom.act: SIMPLE WARNING 150 x 2 TIME 1120
                                A.DrawSimpleWarningCircle(c, SpirazziRestoreRules.BoomWarnSize, sa, SpirazziRestoreRules.BoomWarnMs / 1000f, 0f, 0);
                            }

                            break;
                        case NabelObjectiveKind.SpirazziChaseTarget:
                            {
                                float s0 = SpirazziRestoreRules.TargetStartMs / 1000f;
                                if (o.State == 1) A.NfDraw("sp_r_tgt_e", sa, c, 1, 1, false);
                                else A.NfDraw(age < s0 ? "sp_r_tgt_b" : "sp_r_tgt_l", age < s0 ? age : age - s0, c, 1, 1, age >= s0);
                                break;
                            }
                        case NabelObjectiveKind.SpirazziChaseDrop:
                            if (o.State == 0)
                            {
                                // SIMPLE WARNING 200 TIME 1200 POST 100 + the Basic act
                                A.DrawSimpleWarningCircle(c, SpirazziRestoreRules.DropWarnSize, age, SpirazziRestoreRules.DropWarnTimeMs / 1000f, SpirazziRestoreRules.DropWarnPostMs / 1000f, 0);
                                A.NfDraw("sp_r_cd_b", age, c, 1, 1, true);
                            }
                            else if (o.State == 2)
                            {
                                A.NfDraw("sp_r_cd_l", sa, c, 1, 1, true);
                            }
                            else if (o.State == 3)
                            {
                                A.NfDraw("sp_r_cd_e", sa, c, 1, 1, false);
                            }

                            break;
                    }
                }
            }

            // ================= over the actors (DrawDragon over list): normal-layer objects and COVER layers =================
            void DrawSpirazziRestoreOver()
            {
                if (A.sim == null || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom || A.sim.BakalDragon != DragonRules.Spirazzi)
                {
                    return;
                }

                int a = A.sim.DragonAction, sub = A.sim.DragonSub, f = A.sim.DragonFacing;
                var p = A.ScreenPoint(A.sim.Boss.Position);
                float st = A.DragonSubAge;

                if (a == RaidSimulation.DragonActSpzPoisonRain)
                {
                    if (sub == SpirazziRestoreRules.SubStart)
                    {
                        SprAt("sp_r_gr23", st, 1.32f, G21Map(A.sim.DragonVar[SpirazziRestoreRules.VFromX], A.sim.DragonVar[SpirazziRestoreRules.VFromY]), f); // COVER
                    }
                    else if (sub == SpirazziRestoreRules.SubEnd)
                    {
                        A.NfDraw("sp_r_prland", st, SprMid, 1, f, false); // frames 0..2 PoisonRainLand_02 at the map centre
                    }
                }
                else if (a == RaidSimulation.DragonActSpzJumpDown)
                {
                    if (sub == SpirazziRestoreRules.SubStart)
                    {
                        float l = SpirazziRestoreRules.JumpLandMs / 1000f;
                        SprAt("sp_r_js_w17", st, l, SprAim, f, 1.5f);
                        SprAt("sp_r_js_l08", st, l, p, f, 1.2f); // COVER 120 %
                    }
                    else
                    {
                        float l = SpirazziRestoreRules.EndLandMs / 1000f;
                        SprAt("sp_r_je_w17", st, l, SprMid, f, 2f);
                        SprAt("sp_r_je_l08", st, l, p, f, 1.2f); // COVER 120 %
                    }
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.SpirazziRestoreKind(o.Kind))
                    {
                        continue;
                    }

                    float age = (now - o.SpawnTick) / 60f, sa = (now - o.StateStartTick) / 60f;
                    var c = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SpirazziPoisonCloud:
                            A.NfDraw(o.State == 0 ? "sp_r_cloud" : "sp_r_boom", o.State == 0 ? age : sa, c, 1, o.Direction, o.State == 0);
                            break;
                        case NabelObjectiveKind.SpirazziChaseDrop:
                            if (o.State == 1)
                            {
                                A.NfDraw("sp_r_cd_d", sa, c, 1, 1, false);
                            }

                            break;
                        case NabelObjectiveKind.SpirazziChaseBomb:
                            A.NfDraw("sp_r_bomb", age, c, 1, 1, false);
                            break;
                    }
                }
            }

            // ================= sounds (RaidDemoApp.UpdateDragonCues) =================
            internal string DragonCueActSpr(int d, int a)
            {
                if (d != DragonRules.Spirazzi || a < RaidSimulation.DragonActSpzPoisonBreath || a > RaidSimulation.DragonActSpzJumpDown || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return null;
                }

                int sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActSpzPoisonBreath)
                {
                    return sub == SpirazziRestoreRules.SubStart ? "spr_bs" : sub == SpirazziRestoreRules.SubLoop ? "spr_bl" : "spr_be";
                }

                if (a == RaidSimulation.DragonActSpzChaseDrop)
                {
                    return sub == SpirazziRestoreRules.SubStart ? "spr_cs" : sub == SpirazziRestoreRules.SubLoop ? "spr_cl" : "spr_ce";
                }

                if (a == RaidSimulation.DragonActSpzPoisonRain)
                {
                    return sub == SpirazziRestoreRules.SubStart ? "spr_rs" : sub == SpirazziRestoreRules.SubLoop ? "spr_rl" : "spr_re";
                }

                return sub == SpirazziRestoreRules.SubStart ? "spr_js" : "spr_je";
            }

            int sprSoundTick = -1;

            // object sounds, each cue at most once per frame: Boom frame 1 (1120) R_SPIRAZZI_POISON_SMOG, chasedropbomb frame 0 R_SPIRAZZI_S_EXP,
            //  chasedrop Drop frame 2 (250) 'cd_drop', the JumpDown bigdroppoisons R_SPIRAZZI_POISON_SPLASH
            internal void UpdateSpirazziRestoreSounds()
            {
                if (A.sim == null || !A.inGame || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom || A.sim.BakalDragon != DragonRules.Spirazzi)
                {
                    sprSoundTick = -1;
                    return;
                }

                int now = A.sim.TickIndex, last = sprSoundTick;
                sprSoundTick = now;

                if (last < 0 || now <= last)
                {
                    return;
                }

                A.LoadDragonCues();

                if (A.dgCues == null)
                {
                    return;
                }

                bool smog = false, bomb = false, drop = false, splash = false;
                bool jump = A.sim.DragonAction == RaidSimulation.DragonActSpzJumpDown;
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.SpirazziPoisonCloud && o.State == 1)
                    {
                        smog |= SrCrossed(o.StateStartTick + DragonRules.Ticks(SpirazziRestoreRules.BoomHit0), last, now);
                    }
                    else if (o.Kind == NabelObjectiveKind.SpirazziChaseBomb)
                    {
                        bomb |= SrCrossed(o.SpawnTick, last, now);
                    }
                    else if (o.Kind == NabelObjectiveKind.SpirazziChaseDrop && o.State == 1)
                    {
                        drop |= SrCrossed(o.StateStartTick + DragonRules.Ticks(250), last, now);
                    }
                    else if (jump && o.Kind == NabelObjectiveKind.SpirazziDrop && o.Variant == 1)
                    {
                        splash |= SrCrossed(o.SpawnTick, last, now);
                    }
                }

                if (smog) G21Cue(DragonRules.Spirazzi, "spr_smog");
                if (bomb) G21Cue(DragonRules.Spirazzi, "spr_bomb");
                if (drop) G21Cue(DragonRules.Spirazzi, "cd_drop");
                if (splash) G21Cue(DragonRules.Spirazzi, "spr_splash");
            }
        }
    }
}
