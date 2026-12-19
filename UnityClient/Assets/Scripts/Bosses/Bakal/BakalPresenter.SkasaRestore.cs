using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 1 (Research/bakal-dragons-restore-20261209/R1-SKASA.md), client side of RaidSimulation.SkasaRestore.cs:
    //  냉룡 스카사 3 Breath / 4 Roar / 5 IceBoom / 12 BreathExp. Art: Tools/ImportSkasaRestore.py -> Resources/BakalDragons/skasarestore.json
    //  (bodies sk_r_*, effects); the Breath jump is the WingAttack jump (identical ANIs) and reuses sk_v_wjump*. Reads only fields DawnRaidTransport
    //  copies (Dragon*, DragonVar, EldirObjects, Boss). No LINQ / no allocation in the draw paths. Layers follow the .obj [layer] / [DRAW LAYER]:
    //  ground = icefog, iceboom start / loop / explosion bottom, skasawarningpassive_2, the BOTTOM animation objects and the SIMPLE WARNINGs; over =
    //  icewave, the iceboom explosion (CHANGE LAYER NORMAL), Ice_Bomb, skasatargetpassive_5_move / _10.
    //  PROJECT RULES / not drawn (labelled): the iceboom SIMPLE WARNING [COLOR] BLUE is drawn with tone 0 (no engine BLUE table, 미확인); the BreathExp
    //  frame 0 FLASH SCREEN and its CHECK TIME EX 1100 Sub2 animation at TARGET; Ice_Bomb's random SET DIRECTION REVERSE (drawn facing the warn's
    //  direction); BigIceCrack_Bottom's BATCH RELATIVE DELAY 0.3 / DELETE FADE OUT 1000 (unit 미확인, drawn from the explosion's start); the z arcs
    //  of the jumps (PARABOLA z 100 / 200) are drawn here only.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        {
            // ================= body (DrawSkasaBoss hook; true = drawn) =================
            bool DrawSkasaRestoreBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a < RaidSimulation.DragonActSkasaBreath || a > RaidSimulation.DragonActSkasaBreathExp)
                {
                    return false;
                }

                int sub = A.sim.DragonSub;
                float st = A.DragonSubAge;

                if (a == RaidSimulation.DragonActSkasaBreath)
                {
                    if (sub == SkasaRestoreRules.SubJump)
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
                        A.DrawEffect("sk_r_battack", st, p, A.NfK("sk_r_battack"), f, tint, false);
                        A.NfDraw("sk_r_battack_front", st, p, 1, f, false);
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSkasaRoar)
                {
                    if (sub == SkasaRestoreRules.SubStart)
                    {
                        if (st >= .12f)
                        {
                            A.NfDraw("sk_r_rstart_back", st - .12f, p, 1, f, false); // SUB ANI start 1 (120 ms) depth -1
                        }

                        A.DrawEffect("sk_r_rstart", st, p, A.NfK("sk_r_rstart"), f, tint, false);

                        if (st >= .12f)
                        {
                            A.NfDraw("sk_r_rstart_front", st - .12f, p, 1, f, false);
                        }
                    }
                    else if (sub == SkasaRestoreRules.SubLoop)
                    {
                        A.NfDraw("sk_r_wave_b", st, p, 1, f, false); // frame 0 Wave_Back (PARENT 0 -1)
                        A.DrawEffect("sk_r_rloop", st, p, A.NfK("sk_r_rloop"), f, tint, false);
                        A.NfDraw("sk_r_wave_f", st, p, 1, f, false); // Wave_Front01 (PARENT 0 0)
                    }
                    else
                    {
                        A.DrawEffect("sk_r_rend", st, p, A.NfK("sk_r_rend"), f, tint, false);
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActSkasaIceBoom)
                {
                    if (sub == SkasaRestoreRules.SubCast)
                    {
                        A.NfDraw("sk_r_icast_back", st, p, 1, f, false);
                        A.DrawEffect("sk_r_icast", st, p, A.NfK("sk_r_icast"), f, tint, false);
                        A.NfDraw("sk_r_icast_front", st, p, 1, f, false);
                        return true;
                    }

                    if (st >= .12f)
                    {
                        A.NfDraw("sk_r_iexp_back", st - .12f, p, 1, f, false); // SUB ANI start 1
                    }

                    SrIexpRoar(st, p, f, "sk_r_iexp_roar_b");
                    A.DrawEffect("sk_r_iexp", st, p, A.NfK("sk_r_iexp"), f, tint, false);

                    if (st >= .12f)
                    {
                        A.NfDraw("sk_r_iexp_front", st - .12f, p, 1, f, false);
                    }

                    SrIexpRoar(st, p, f, "sk_r_iexp_roar_f");
                    return true;
                }

                // 12 BreathExp
                if (sub == SkasaRestoreRules.SubJump)
                {
                    var q = p - new Vector2(0, BvArc(st, .61f, 1.29f, SkasaRestoreRules.BxJumpZ));

                    if (st >= 2.24f)
                    {
                        A.NfDraw("sk_r_turn0", st - 2.24f, q, 1, f, false); // frame 16 Turn_00 (PARENT 0 -1)
                    }

                    if (st >= 1.29f)
                    {
                        A.NfDraw("sk_r_bxjump_s", st - 1.29f, q, 1, f, false); // SUB ANI start 8 depth -1
                    }

                    A.DrawEffect("sk_r_bxjump", st, q, A.NfK("sk_r_bxjump"), f, tint, false);

                    if (st >= .61f)
                    {
                        A.NfDraw("sk_r_bxjump_fx", st - .61f, A.ScreenPoint(BvFrom), 1, f, false);
                    }

                    if (st >= 1.29f)
                    {
                        A.NfDraw("sk_r_bxjump_land", st - 1.29f, p, 1, f, false);
                    }

                    if (st >= 1.92f)
                    {
                        A.NfDraw("sk_r_turn9", st - 1.92f, q, 1, f, false); // frame 13 Turn_09 (PARENT 0 1)
                    }
                }
                else
                {
                    A.DrawEffect("sk_r_bxattack", st, p, A.NfK("sk_r_bxattack"), f, tint, false);
                    A.NfDraw("sk_r_bxattack_front", st, p, 1, f, false); // Attack03_Body.ani's ALS layers
                }

                return true;
            }

            // IceBoom Exp frames 14 / 18 / 22 (1680 / 2160 / 2640 ms): Attack23_03 (PARENT 0 1) / Attack23_01 (PARENT 0 -1)
            void SrIexpRoar(float st, Vector2 p, int f, string id)
            {
                for (int k = 0; k < 3; k++)
                {
                    float at = 1.68f + .48f * k;

                    if (st >= at)
                    {
                        A.NfDraw(id, st - at, p, 1, f, false);
                    }
                }
            }

            // ================= under the actors (DrawSkasaGround hook): SIMPLE WARNINGs, BOTTOM layers, bottom-layer objects =================
            void DrawSkasaRestoreGround(int f)
            {
                if (A.sim == null || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                int a = A.sim.DragonAction, sub = A.sim.DragonSub;
                var b = A.sim.Boss;
                float st = A.DragonSubAge;

                if (a == RaidSimulation.DragonActSkasaBreath)
                {
                    if (sub == SkasaRestoreRules.SubJump && st >= 1.34f)
                    {
                        A.NfDraw("sk_v_wjump_landb", st - 1.34f, A.ScreenPoint(b.Position), 1, f, false);
                    }
                    else if (sub == SkasaRestoreRules.SubAttack)
                    {
                        // frame 0 SIMPLE WARNING BOX (200, 0) 1000 x 500 TIME 1450 POST 50 (x = the box's near edge); RightWind_00 / _03 (BOTTOM, PARENT 500)
                        A.DrawSimpleWarningBox(
                            SkasaOff(b.Position, f, SkasaRestoreRules.BreathWarnX + SkasaRestoreRules.BreathWarnW * .5f, 0),
                            SkasaRestoreRules.BreathWarnW,
                            SkasaRestoreRules.BreathWarnH,
                            st,
                            SkasaRestoreRules.BreathWarnTimeMs / 1000f,
                            SkasaRestoreRules.BreathWarnPostMs / 1000f,
                            0);
                        var w = SkasaOff(b.Position, f, 500, 0);
                        A.NfDraw("sk_r_bwind0", st, w, 1, f, false);
                        A.NfDraw("sk_r_bwind3", st, w, 1, f, false);
                    }
                }
                else if (a == RaidSimulation.DragonActSkasaBreathExp)
                {
                    if (sub == SkasaRestoreRules.SubJump && st >= 1.29f)
                    {
                        A.NfDraw("sk_r_bxjump_landb", st - 1.29f, A.ScreenPoint(b.Position), 1, f, false);
                    }
                    else if (sub == SkasaRestoreRules.SubAttack)
                    {
                        A.DrawSimpleWarningBox(
                            SkasaOff(b.Position, f, SkasaRestoreRules.BxWarnX + SkasaRestoreRules.BxWarnW * .5f, 0),
                            SkasaRestoreRules.BxWarnW,
                            SkasaRestoreRules.BxWarnH,
                            st,
                            SkasaRestoreRules.BxWarnTimeMs / 1000f,
                            SkasaRestoreRules.BxWarnPostMs / 1000f,
                            0);
                    }
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.SkasaRestoreKind(o.Kind))
                    {
                        continue;
                    }

                    float age = (now - o.SpawnTick) / 60f;
                    var c = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SkasaIceFog:
                            {
                                float s0 = SkasaRestoreRules.FogStartMs / 1000f, s1 = s0 + SkasaRestoreRules.FogLoopMs / 1000f;
                                A.NfDraw(age < s0 ? "sk_r_fog_start" : age < s1 ? "sk_r_fog" : "sk_r_fog_end", age < s0 ? age : age < s1 ? age - s0 : age - s1, c, 1, o.Direction, false);
                                break;
                            }
                        case NabelObjectiveKind.SkasaIceWave:
                            if (o.State == 0)
                            {
                                A.DrawSimpleWarningCircle(c, SkasaRestoreRules.WaveWarnSize, age, SkasaRestoreRules.WaveWarnTimeMs / 1000f, SkasaRestoreRules.WaveWarnPostMs / 1000f, 0);
                                A.NfDraw("sk_r_iw_floor", age, c, 1, o.Direction, false);
                            }

                            break;
                        case NabelObjectiveKind.SkasaIceBomb:
                            {
                                float l0 = SkasaRestoreRules.BombStartMs / 1000f, l1 = l0 + SkasaRestoreRules.BombLoopMs / 1000f;

                                if (age < l0)
                                {
                                    A.NfDraw("sk_r_bomb_start", age, c, 1, o.Direction, false);
                                }
                                else if (age < l1)
                                {
                                    // PROJECT RULE: [COLOR] BLUE drawn with tone 0 (미확인 engine colour)
                                    A.DrawSimpleWarningCircle(c, SkasaRestoreRules.BombWarnSize, age - l0, SkasaRestoreRules.BombWarnTimeMs / 1000f, SkasaRestoreRules.BombWarnPostMs / 1000f, 0);
                                    A.NfDraw("sk_r_bomb_loop", age - l0, c, 1, o.Direction, false);
                                }
                                else
                                {
                                    A.NfDraw("sk_r_bomb_exp_b", age - l1, c, 1, o.Direction, false);
                                }

                                break;
                            }
                        case NabelObjectiveKind.SkasaIceBombWarn:
                            A.NfDraw("sk_r_warnp", age, c, 1, o.Direction, false);
                            A.DrawSimpleWarningCircle(
                                c,
                                SkasaRestoreRules.WarnCircleSize,
                                age - SkasaRestoreRules.WarnCircleAtMs / 1000f,
                                SkasaRestoreRules.WarnCircleTimeMs / 1000f,
                                SkasaRestoreRules.WarnCirclePostMs / 1000f,
                                0);
                            break;
                        case NabelObjectiveKind.SkasaIceGlacier:
                            A.NfDraw("sk_r_glacier_b", age, c, 1, o.Direction, false);
                            break;
                        case NabelObjectiveKind.SkasaBreathMark:
                            {
                                float e = age - SkasaRestoreRules.MarkExpAtMs / 1000f;

                                if (e >= 0f)
                                {
                                    A.NfDraw("sk_r_mark_b", e, c, .6f, o.Direction, false); // OBJECT SCALE 0.6
                                    A.NfDraw("sk_r_mark_expb", e, c, .6f, o.Direction, false);
                                }

                                break;
                            }
                    }
                }
            }

            // ================= over the actors (DrawSkasaOver hook): normal-layer objects =================
            void DrawSkasaRestoreOver()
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

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.SkasaRestoreKind(o.Kind))
                    {
                        continue;
                    }

                    float age = (now - o.SpawnTick) / 60f;
                    var c = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SkasaIceWave:
                            if (o.State == 1)
                            {
                                A.NfDraw("sk_r_iw", (now - o.StateStartTick) / 60f, c, 1, o.Direction, false);
                            }

                            break;
                        case NabelObjectiveKind.SkasaIceBomb:
                            {
                                float l1 = (SkasaRestoreRules.BombStartMs + SkasaRestoreRules.BombLoopMs) / 1000f;

                                if (age >= l1)
                                {
                                    A.NfDraw("sk_r_bomb_exp_back", age - l1, c, 1, o.Direction, false); // Back00 (PARENT 0 -2)
                                    A.NfDraw("sk_r_bomb_exp", age - l1, c, 1, o.Direction, false);
                                }

                                break;
                            }
                        case NabelObjectiveKind.SkasaIceGlacier:
                            A.NfDraw("sk_r_glacier", age, c, 1, o.Direction, false);
                            break;
                        case NabelObjectiveKind.SkasaBreathMover:
                            A.NfDraw("sk_r_mover", age, c, 1, o.Direction, false);
                            break;
                        case NabelObjectiveKind.SkasaBreathMark:
                            {
                                float e = age - SkasaRestoreRules.MarkExpAtMs / 1000f;
                                A.NfDraw(e < 0f ? "sk_r_mark_pre" : "sk_r_mark_exp", e < 0f ? age : e, c, .6f, o.Direction, false);
                                break;
                            }
                    }
                }
            }

            // ================= sounds (RaidDemoApp.UpdateDragonCues): the acts' [SOUND EX] by sub-act, object sounds at their frames =================
            internal string DragonCueActSr(int d, int a)
            {
                if (d != DragonRules.Skasa || a < RaidSimulation.DragonActSkasaBreath || a > RaidSimulation.DragonActSkasaBreathExp || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return null;
                }

                int sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActSkasaBreath)
                {
                    return sub == SkasaRestoreRules.SubJump ? "sr_br_jump" : "sr_br_attack";
                }

                if (a == RaidSimulation.DragonActSkasaRoar)
                {
                    return sub == SkasaRestoreRules.SubStart ? "sr_ro_start" : sub == SkasaRestoreRules.SubLoop ? "sr_ro_loop" : null;
                }

                if (a == RaidSimulation.DragonActSkasaIceBoom)
                {
                    return sub == SkasaRestoreRules.SubCast ? "sr_ib_cast" : "sr_ib_exp";
                }

                return sub == SkasaRestoreRules.SubJump ? "sr_bx_jump" : "sr_bx_attack";
            }

            int srSoundTick = -1;

            // each cue at most once per frame (85 icewaves / 75 marks would stack the same sample)
            internal void UpdateSkasaRestoreSounds()
            {
                if (A.sim == null || !A.inGame || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    srSoundTick = -1;
                    return;
                }

                int now = A.sim.TickIndex, last = srSoundTick;
                srSoundTick = now;

                if (last < 0 || now <= last)
                {
                    return;
                }

                A.LoadDragonCues();

                if (A.dgCues == null)
                {
                    return;
                }

                bool spawn = false, wexp = false, bstart = false, bloop = false, bexp = false, mexp = false;
                var list = A.sim.EldirObjects;
                int loop = DragonRules.Ticks(SkasaRestoreRules.BombStartMs), exp = DragonRules.Ticks(SkasaRestoreRules.BombStartMs + SkasaRestoreRules.BombLoopMs);

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.SkasaIceWave && o.State == 1)
                    {
                        spawn |= SrCrossed(o.StateStartTick, last, now);
                        wexp |= SrCrossed(o.StateStartTick + DragonRules.Ticks(830), last, now); // IceBoom_00 frame 4 (830 ms)
                    }
                    else if (o.Kind == NabelObjectiveKind.SkasaIceBomb)
                    {
                        bstart |= SrCrossed(o.SpawnTick, last, now);
                        bloop |= SrCrossed(o.SpawnTick + loop, last, now);
                        bexp |= SrCrossed(o.SpawnTick + exp, last, now);
                    }
                    else if (o.Kind == NabelObjectiveKind.SkasaBreathMark)
                    {
                        mexp |= SrCrossed(o.SpawnTick + DragonRules.Ticks(SkasaRestoreRules.MarkExpAtMs), last, now);
                    }
                }

                if (spawn) G21Cue(DragonRules.Skasa, "sr_iw_spawn");
                if (wexp) G21Cue(DragonRules.Skasa, "sr_iw_exp");
                if (bstart) G21Cue(DragonRules.Skasa, "sr_bomb_start");
                if (bloop) G21Cue(DragonRules.Skasa, "sr_bomb_loop");
                if (bexp) G21Cue(DragonRules.Skasa, "sr_bomb_exp");
                if (mexp) G21Cue(DragonRules.Skasa, "sr_mark_exp");
            }

            static bool SrCrossed(int at, int last, int now) => at > last && at <= now;
        }
    }
}
