using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 2 (Research/bakal-dragons-restore-20261209/R2-HISMAR.md), client side of RaidSimulation.HismarRestore.cs:
    //  광룡 히스마 0 Slash / 2 JumpAttack / 6 WhipTail / 7 WingAttack / 9 Rush / 12 FlyRush. Art: Tools/ImportHismarRestore.py ->
    //  Resources/BakalDragons/hismarrestore.json (bodies hm_r_*, effects); the Rotate acts (JumpAttackRotate / WingAttackRotate / FlyRushRotate /
    //  FlyRushEndRotate = Rotate.ani) reuse hm_turn, FlyRushRoar_00 reuses hm_g_we_roar, the WingAttack circle reuses hm_v_mb_warn (the same ANIs).
    //  Reads only fields DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Boss). No LINQ / no allocation in the draw paths.
    //  Layers: ground = the SIMPLE WARNINGs, the BOTTOM animation objects, the fly-rush ground (Start / Loop / End) and warning lines, the whip dummy
    //  bottom, the stone blast bottom; over = the whip dummy front / back / explosion, the wing stones, the stone blast, the ground explosions, the
    //  rush smokes.
    //  PROJECT RULES (labelled): an [ANIMATION FILE] POS 'PARENT' y of 1 / -1 / 44 / 45 / -45 / -100 is read as a draw-order offset (the art at the
    //  parent's y, rounds 21 / R1); HismarWingAttack's four WingAttackStone_04 at PARENT (100 / 120, +-150 / +-50) are read as map offsets (their
    //  spread); a BOX warning's POS is its near edge along the facing at creation (R1); ROTATE ANGLE a is drawn as -a x facing degrees on screen
    //  (the slash boxes' own slope); the jump / wing / fly z arcs are drawn here only. NOT DRAWN (미확인): FlyRushMove_1 frame 3 RushCover_00 at
    //  'TARGET' 150 (which target is unproven), FlyRushReady frame 14 / RushRotate frame 0 [SHAKING], the GaugePlusArea rings stay the 2026-12-06
    //  drawing (A.DrawHismarGaugeAreas).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        {
            // slash warnings (SlashRight.act / SlashLeft.act frame 0): y of the main box and the two yellow bars, POST of the bars
            static readonly float[] HrSlashRightY = { 20f, -80f, 120f }, HrSlashLeftY = { -20f, 80f, -120f };

            static float HrAccelC(float u) => u * u;

            static float HrRevAccelC(float u) => 1f - (1f - u) * (1f - u);

            static float HrFrac(float t, float t0, float t1) => t1 <= t0 ? 1f : Mathf.Clamp01((t - t0) / (t1 - t0));

            float HrActAge => (A.PresentationVisualTick - A.sim.DragonActionTick) / 60f;

            Vector2 HrAim => DragonRules.World(
                A.sim.CurrentDragonGeo,
                A.sim.DragonVar[HismarRestoreRules.VAimX],
                A.sim.DragonVar[HismarRestoreRules.VAimY]);

            // Hismar's z (px) in the restored acts (drawn only; the sim keeps the map position)
            float HrZ(int a, int sub, float st)
            {
                if (a == RaidSimulation.DragonActHismarJump && sub == HismarRestoreRules.SubAttack)
                {
                    return BvArc(st, .9f, 1.34f, HismarRestoreRules.JumpZ); // frames 4..7 PARABOLA OFFSET z 100
                }

                if (a == RaidSimulation.DragonActHismarWing && sub == HismarRestoreRules.SubAttack)
                {
                    return BvArc(st, 1.22f, 1.88f, HismarRestoreRules.WingZ); // frames 3..9 PARABOLA OFFSET z 50
                }

                if (a != RaidSimulation.DragonActHismarFlyRush)
                {
                    return 0f;
                }

                if (sub == HismarRestoreRules.SubFlyStart)
                {
                    return HismarRestoreRules.FlyZ * HrAccelC(HrFrac(st, .42f, .8f)); // frames 3..6 ACCEL z 1000
                }

                if (sub == HismarRestoreRules.SubMove0)
                {
                    return HismarRestoreRules.FlyZ;
                }

                if (sub == HismarRestoreRules.SubMove1)
                {
                    return HismarRestoreRules.FlyZ * (1f - HrRevAccelC(HrFrac(st, 0f, .32f))); // frames 0..2 REVERSE ACCEL z -> 0
                }

                return 0f;
            }

            // ================= body (DrawHismarBody hook; true = drawn) =================
            bool DrawHismarRestoreBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a < RaidSimulation.DragonActHismarSlash || a > RaidSimulation.DragonActHismarFlyRush)
                {
                    return false;
                }

                A.LoadBakalSkasaArt();
                int sub = A.sim.DragonSub;
                float st = A.DragonSubAge;
                var q = p - new Vector2(0, HrZ(a, sub, st));

                if (a == RaidSimulation.DragonActHismarSlash)
                {
                    if (sub == HismarRestoreRules.SubReadyR || sub == HismarRestoreRules.SubReadyL)
                    {
                        bool r = sub == HismarRestoreRules.SubReadyR;
                        A.NfDraw(r ? "hm_r_srr_b" : "hm_r_slr_b", st, p, 1, f, false); // SUB ANI ReadyGlow_Back (0, -1)
                        A.DrawEffect(r ? "hm_r_srready" : "hm_r_slready", st, p, A.NfK(r ? "hm_r_srready" : "hm_r_slready"), f, tint, false);
                        A.NfDraw(r ? "hm_r_srr_f" : "hm_r_slr_f", st, p, 1, f, false); // ReadyGlow_Front (0, 1)
                    }
                    else if (sub == HismarRestoreRules.SubRight)
                    {
                        A.NfDraw("hm_r_sr_b", st, p, 1, f, false);
                        A.DrawEffect("hm_r_sr", st, p, A.NfK("hm_r_sr"), f, tint, false);
                        A.NfDraw("hm_r_sr_f", st, p, 1, f, false); // Glow_Front + Glow_Front_00 (start 2)

                        if (st >= 1f)
                        {
                            A.NfDraw("hm_r_sr_fx", st - 1f, p, 1, f, false); // frame 5 SlashRightFront_11 (PARENT 0 45)
                            A.NfDraw("hm_r_sr_fx0", st - 1f, p, 1, f, false); // SlashRightFront_Front_0_00 (PARENT 0 44)
                        }
                    }
                    else
                    {
                        if (st >= 1.06f)
                        {
                            A.NfDraw("hm_r_sl_fx", st - 1.06f, p, 1, f, false); // frame 5 SlashLeftFront_01 (PARENT 0 -45)
                        }

                        A.DrawEffect("hm_r_sl", st, p, A.NfK("hm_r_sl"), f, tint, false);

                        if (st >= .28f)
                        {
                            A.NfDraw("hm_r_sl_f", st - .28f, p, 1, f, false); // SUB ANI SlashLeftGlow_Front start 2 (280 ms)
                        }
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActHismarJump)
                {
                    if (sub == HismarRestoreRules.SubRotate)
                    {
                        A.DrawEffect("hm_turn", st, p, A.NfK("hm_turn"), f, tint, false);
                    }
                    else if (sub == HismarRestoreRules.SubReady)
                    {
                        A.NfDraw("hm_r_jr_b", st, p, 1, f, false);
                        A.DrawEffect("hm_r_jready", st, p, A.NfK("hm_r_jready"), f, tint, false);
                        A.NfDraw("hm_r_jr_f", st, p, 1, f, false);
                    }
                    else
                    {
                        if (st >= 1.34f)
                        {
                            A.NfDraw("hm_r_wed_b", st - 1.34f, p, 1, f, false); // frame 8 WideExplosionDownBack_00 (level -45)
                        }

                        A.NfDraw("hm_r_j_b", st, q, 1, f, false);
                        A.DrawEffect("hm_r_jump", st, q, A.NfK("hm_r_jump"), f, tint, false);
                        A.NfDraw("hm_r_j_f", st, q, 1, f, false);

                        if (st >= 1.34f)
                        {
                            A.NfDraw("hm_r_j_fx", st - 1.34f, p, 1, f, false); // JumpAttackFront_12 (PARENT 0 45)
                            A.NfDraw("hm_r_wed_f", st - 1.34f, p, 1, f, false); // WideExplosionDownFront_00 (level 45)
                        }
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActHismarWhip)
                {
                    bool ready = sub == HismarRestoreRules.SubReady;
                    A.DrawEffect(ready ? "hm_r_wtready" : "hm_r_wt", st, p, A.NfK(ready ? "hm_r_wtready" : "hm_r_wt"), f, tint, false);

                    if (ready)
                    {
                        A.NfDraw("hm_r_wtr_glow", st, p, 1, f, false); // ADD LAYER ANIMATION 1 WhipTailReady_Glow_1p
                    }
                    else if (st >= 1.44f)
                    {
                        A.NfDraw("hm_r_wt_glow", st - 1.44f, p, 1, f, false); // frame 7 ADD LAYER ANIMATION 1 WhipTailGlow_1p_00
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActHismarWing)
                {
                    if (sub == HismarRestoreRules.SubRotate)
                    {
                        A.DrawEffect("hm_turn", st, p, A.NfK("hm_turn"), f, tint, false);
                    }
                    else if (sub == HismarRestoreRules.SubReady)
                    {
                        A.DrawEffect("hm_r_wgready", st, p, A.NfK("hm_r_wgready"), f, tint, false);
                        A.NfDraw("hm_r_wgr_glow", st, p, 1, f, false); // SUB ANI WingAttackReadyGlow_00 (0, 1)
                    }
                    else
                    {
                        if (st >= 1.22f && st < 1.88f)
                        {
                            A.NfDraw("hm_r_wg_b", st - 1.22f, q, 1, f, false); // frame 3 WingAttackBack_00 (level -45)
                        }

                        if (st >= 1.88f)
                        {
                            A.NfDraw("hm_r_wed_b", st - 1.88f, p, 1, f, false); // frame 10 WideExplosionDownBack_00
                        }

                        A.DrawEffect("hm_r_wg", st, q, A.NfK("hm_r_wg"), f, tint, false);
                        A.NfDraw("hm_r_wg_glow", st, q, 1, f, false); // SUB ANI WingAttackGlow_00 (0, 1)

                        if (st >= 1.22f && st < 1.88f)
                        {
                            A.NfDraw("hm_r_wg_f", st - 1.22f, q, 1, f, false); // frame 3 WingAttackFront_00 (level 45)
                        }

                        if (st >= 1.88f)
                        {
                            A.NfDraw("hm_r_wed_f", st - 1.88f, p, 1, f, false); // frame 10 WideExplosionDownFront_00
                        }
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActHismarRush)
                {
                    if (sub == HismarRestoreRules.SubStart)
                    {
                        A.DrawEffect("hm_r_rstart", st, p, A.NfK("hm_r_rstart"), f, tint, false);
                    }
                    else if (sub == HismarRestoreRules.SubMove)
                    {
                        A.DrawEffect("hm_r_rmove", st, p, A.NfK("hm_r_rmove"), f, tint, true);
                        // ON SET ACTION RushLine_00 (FOLLOW AXIS TO TARGET, ROTATE BY DEGREE angle / 180 - angle): drawn unmirrored along the rush
                        float vx = f * HismarRestoreRules.RushSpeedX, vy = A.sim.DragonVar[HismarRestoreRules.VRushVy];
                        var saved = GUI.matrix;
                        RotateLocal(Mathf.Atan2(vy, vx) * Mathf.Rad2Deg, p);
                        A.NfDraw("hm_r_rline", st, p, 1, 1, true);
                        GUI.matrix = saved;
                    }
                    else if (sub == HismarRestoreRules.SubRushRotate)
                    {
                        A.DrawEffect("hm_r_rrot", st, p, A.NfK("hm_r_rrot"), f, tint, false);
                        A.NfDraw("hm_r_rboom", st, p, 1, f, false); // frame 0 Rush_Boom_00 (PARENT 0 1)
                    }
                    else
                    {
                        A.DrawEffect("hm_r_rend", st, p, A.NfK("hm_r_rend"), f, tint, false);
                    }

                    return true;
                }

                // 12 FlyRush
                switch (sub)
                {
                    case HismarRestoreRules.SubFlyReady:
                        A.DrawEffect("hm_r_fready", st, p, A.NfK("hm_r_fready"), f, tint, false);

                        if (st >= .58f)
                        {
                            A.NfDraw("hm_r_fr_normal", st - .58f, p, 1, f, false); // frame 5 FlyRushReadyNormal (level 1)
                            A.NfDraw("hm_g_we_roar", st - .58f, SkasaOff(A.sim.Boss.Position, f, 475, 0) + new Vector2(0, -130), 1, f, false); // FlyRushRoar_00 PARENT 475 MAP 130
                        }

                        break;
                    case HismarRestoreRules.SubFlyRotate:
                    case HismarRestoreRules.SubFlyEndRotate:
                        A.DrawEffect("hm_turn", st, p, A.NfK("hm_turn"), f, tint, false);
                        break;
                    case HismarRestoreRules.SubFlyStart:
                        A.DrawEffect("hm_r_fstart", st, q, A.NfK("hm_r_fstart"), f, tint, false);

                        if (st >= .42f)
                        {
                            A.NfDraw("hm_r_fs_normal", st - .42f, p, 1, f, false); // frame 3 FlyRushStartNormal_06 (PARENT 0 1)
                        }

                        break;
                    case HismarRestoreRules.SubMove0:
                        A.DrawEffect("hm_r_fm0", st, q, A.NfK("hm_r_fm0"), f, tint, false);
                        break;
                    case HismarRestoreRules.SubMove1:
                        A.DrawEffect("hm_r_fm1", st, q, A.NfK("hm_r_fm1"), f, tint, false);
                        break;
                    case HismarRestoreRules.SubMove2:
                        A.NfDraw("hm_r_fdust", st, SkasaOff(BvFrom, f, 400, 0), 1, f, false); // ON SET ACTION FlyRushDust_00 (PARENT 400 0, level 45)
                        A.DrawEffect("hm_r_fm2", st, p, A.NfK("hm_r_fm2"), f, tint, false);
                        break;
                    default:
                        A.DrawEffect("hm_r_fend", st, p, A.NfK("hm_r_fend"), f, tint, false);
                        break;
                }

                return true;
            }

            // a BOX warning whose POS is its near edge along facing fw (R1), optionally rotated (ROTATE ANGLE, degrees, around the POS)
            void HrBox(Vector2 at, int fw, float x, float y, float w, float h, float age, float time, float post, int tone, float angle)
            {
                var pivot = SkasaOff(at, fw, x, y);
                var c = pivot + new Vector2(fw * w * .5f, 0);

                if (angle == 0f)
                {
                    A.DrawSimpleWarningBox(c, w, h, age, time, post, tone, false, BvAlpha15, 1f);
                    return;
                }

                var saved = GUI.matrix;
                RotateLocal(-angle * fw, pivot);
                A.DrawSimpleWarningBox(c, w, h, age, time, post, tone, false, BvAlpha15, 1f);
                GUI.matrix = saved;
            }

            // ================= under the actors (DrawHismarGround hook, after the RoarCenter map check) =================
            void DrawHismarRestoreGround(int f)
            {
                if (A.sim == null || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                int a = A.sim.DragonAction, sub = A.sim.DragonSub;
                var b = A.sim.Boss;
                float st = A.DragonSubAge, at = HrActAge;
                int fw = A.sim.DragonVar[HismarRestoreRules.VWarnDir];
                fw = fw < 0 ? -1 : 1;
                const float T12 = HismarRestoreRules.SlashWarnTimeMs / 1000f, P1 = .1f, P5 = .5f;

                if (a == RaidSimulation.DragonActHismarSlash)
                {
                    if (sub == HismarRestoreRules.SubRight)
                    {
                        // SlashRight.act frame 0: main (240, 20) 400 x 150 POST 100, yellow (240, -80) / (240, 120) 400 x 46 POST 500, ROTATE ANGLE -10
                        HrBox(b.Position, f, HismarRestoreRules.SlashWarnX, HrSlashRightY[0], HismarRestoreRules.SlashWarnW, HismarRestoreRules.SlashWarnH, st, T12, P1, 0, -10f);
                        HrBox(b.Position, f, HismarRestoreRules.SlashWarnX, HrSlashRightY[1], HismarRestoreRules.SlashWarnW, HismarRestoreRules.SlashWarnYH, st, T12, P5, 4, -10f);
                        HrBox(b.Position, f, HismarRestoreRules.SlashWarnX, HrSlashRightY[2], HismarRestoreRules.SlashWarnW, HismarRestoreRules.SlashWarnYH, st, T12, P5, 4, -10f);

                        if (st >= 1f)
                        {
                            A.NfDraw("hm_r_sr_bot", st - 1f, SkasaOff(b.Position, f, 120, 0), 1, f, false); // frame 5 SlashRightBottom_00 (BOTTOM, PARENT 120)
                        }
                    }
                    else if (sub == HismarRestoreRules.SubLeft)
                    {
                        // SlashLeft.act frame 0: main (240, -20) 400 x 150, yellow (240, 80) / (240, -120) 400 x 46, all POST 100, ROTATE ANGLE 10
                        HrBox(b.Position, f, HismarRestoreRules.SlashWarnX, HrSlashLeftY[0], HismarRestoreRules.SlashWarnW, HismarRestoreRules.SlashWarnH, st, T12, P1, 0, 10f);
                        HrBox(b.Position, f, HismarRestoreRules.SlashWarnX, HrSlashLeftY[1], HismarRestoreRules.SlashWarnW, HismarRestoreRules.SlashWarnYH, st, T12, P1, 4, 10f);
                        HrBox(b.Position, f, HismarRestoreRules.SlashWarnX, HrSlashLeftY[2], HismarRestoreRules.SlashWarnW, HismarRestoreRules.SlashWarnYH, st, T12, P1, 4, 10f);

                        if (st >= 1.06f)
                        {
                            A.NfDraw("hm_r_sl_bot", st - 1.06f, SkasaOff(b.Position, f, 210, 0), 1, f, false); // frame 5 SlashLeftBottom_00 (BOTTOM, PARENT 210)
                        }
                    }
                }
                else if (a == RaidSimulation.DragonActHismarJump)
                {
                    // JumpAttackReady.act / JumpAttackRotate.act frame 0 at TARGET (the dummy), TIME 1500 POST 100, GAUGE ALPHA 15
                    bool rot = A.sim.DragonVar[HismarRestoreRules.VWarnDir] != A.sim.DragonFacing || sub == HismarRestoreRules.SubRotate;
                    float wx = rot ? HismarRestoreRules.JumpWarnRotX : HismarRestoreRules.JumpWarnX;
                    float tw = HismarRestoreRules.JumpWarnTimeMs / 1000f;
                    HrBox(HrAim, fw, wx, 0, rot ? HismarRestoreRules.JumpWarnRotW : HismarRestoreRules.JumpWarnW, rot ? HismarRestoreRules.JumpWarnRotH : HismarRestoreRules.JumpWarnH, at, tw, P1, 0, 0f);
                    HrBox(HrAim, fw, wx, HismarRestoreRules.JumpAreaY, HismarRestoreRules.JumpWarnYW, HismarRestoreRules.JumpWarnYH, at, tw, P1, 4, 0f);
                    HrBox(HrAim, fw, wx, -HismarRestoreRules.JumpAreaY, HismarRestoreRules.JumpWarnYW, HismarRestoreRules.JumpWarnYH, at, tw, P1, 4, 0f);

                    if (sub == HismarRestoreRules.SubAttack && st >= 1.34f)
                    {
                        A.NfDraw("hm_r_mb_bot", st - 1.34f, SkasaOff(b.Position, f, -30, 0), 1, f, false); // frame 8 MoveBackBottom_02 (BOTTOM, PARENT -30)

                        if (st >= 1.4f)
                        {
                            A.NfDraw("hm_r_j_bot", st - 1.4f, A.ScreenPoint(b.Position), 1, f, false); // frame 9 JumpAttackBottom_01 (BOTTOM)
                        }
                    }
                }
                else if (a == RaidSimulation.DragonActHismarWhip)
                {
                    // WhipTailReady.act frame 0: PARENT -810 700 x 150 POST 100, -810 +-98 700 x 46 YELLOW POST 500, TIME 1800
                    float tw = HismarRestoreRules.WhipWarnTimeMs / 1000f;
                    HrBox(b.Position, f, HismarRestoreRules.WhipWarnX, 0, HismarRestoreRules.WhipWarnW, HismarRestoreRules.WhipWarnH, at, tw, P1, 0, 0f);
                    HrBox(b.Position, f, HismarRestoreRules.WhipWarnX, -HismarRestoreRules.WhipWarnY, HismarRestoreRules.WhipWarnW, HismarRestoreRules.WhipWarnYH, at, tw, P5, 4, 0f);
                    HrBox(b.Position, f, HismarRestoreRules.WhipWarnX, HismarRestoreRules.WhipWarnY, HismarRestoreRules.WhipWarnW, HismarRestoreRules.WhipWarnYH, at, tw, P5, 4, 0f);
                }
                else if (a == RaidSimulation.DragonActHismarWing)
                {
                    // WingAttackReady.act PARENT 0 / WingAttackRotate.act PARENT -1500: 1500 x 400, TIME 1800 / 1400, POST 100 (facing at the action's start)
                    bool rot = A.sim.DragonVar[HismarRestoreRules.VWarnDir] != A.sim.DragonFacing || sub == HismarRestoreRules.SubRotate;
                    float wt = (rot ? HismarRestoreRules.WingWarnRotTimeMs : HismarRestoreRules.WingWarnTimeMs) / 1000f;
                    HrBox(b.Position, fw, rot ? -HismarRestoreRules.WingWarnW : 0f, 0, HismarRestoreRules.WingWarnW, HismarRestoreRules.WingWarnH, at, wt, P1, 0, 0f);

                    if (sub == HismarRestoreRules.SubAttack)
                    {
                        // WingAttack.act frame 0: the circle 700 at (targetXPos, targetYPos) TIME 1460 POST 100 GAUGE ALPHA 70 + WarningCircleThin1000_00 (BOTTOM)
                        var tgt = A.ScreenPoint(BvTo);
                        A.NfDraw("hm_v_mb_warn", st, tgt, 1, 1, false);
                        A.DrawSimpleWarningCircleAlpha(tgt, HismarRestoreRules.WingCircleSize, st, HismarRestoreRules.WingCircleTimeMs / 1000f, P1, 0, BvAlpha70, 1f);

                        if (st >= 1.88f)
                        {
                            A.NfDraw("hm_r_mb_bot", st - 1.88f, SkasaOff(b.Position, f, -30, 0), 1, f, false); // frame 10 MoveBackBottom_02 (BOTTOM, PARENT -30)
                        }
                    }
                }
                else if (a == RaidSimulation.DragonActHismarRush)
                {
                    if (sub == HismarRestoreRules.SubStart)
                    {
                        // RushStart.act frame 0: PARENT 0 0, ROTATE ANGLE angle (dir 1) / 180 - angle (dir -1), rushDistance x 140 + x 50 YELLOW at +-95,
                        //  TIME 800 POST 100: drawn from Hismar toward the corner target
                        var p0 = A.ScreenPoint(b.Position);
                        var v = A.ScreenPoint(HrAim) - p0;
                        float len = v.magnitude, tw = HismarRestoreRules.RushWarnTimeMs / 1000f;

                        if (len > 4f)
                        {
                            var saved = GUI.matrix;
                            RotateLocal(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, p0);
                            var c = p0 + new Vector2(len * .5f, 0);
                            A.DrawSimpleWarningBox(c, len, HismarRestoreRules.RushWarnH, st, tw, P1, 0, false, BvAlpha15, 1f);
                            A.DrawSimpleWarningBox(c + new Vector2(0, -HismarRestoreRules.RushWarnY), len, HismarRestoreRules.RushWarnYH, st, tw, P1, 4, false, BvAlpha15, 1f);
                            A.DrawSimpleWarningBox(c + new Vector2(0, HismarRestoreRules.RushWarnY), len, HismarRestoreRules.RushWarnYH, st, tw, P1, 4, false, BvAlpha15, 1f);
                            GUI.matrix = saved;
                        }
                    }
                    else if (sub == HismarRestoreRules.SubRushRotate)
                    {
                        A.NfDraw("hm_r_rbot", st, A.ScreenPoint(b.Position), 1, f, false); // frame 0 Rush_Bottom_00 (BOTTOM)
                    }
                }
                else if (a == RaidSimulation.DragonActHismarFlyRush)
                {
                    if (sub == HismarRestoreRules.SubFlyReady && st >= .58f)
                    {
                        A.NfDraw("hm_r_fr_bot", st - .58f, A.ScreenPoint(b.Position), 1, f, false); // frame 5 FlyRushReadyBottom_00 (BOTTOM)
                    }
                    else if (sub == HismarRestoreRules.SubFlyStart && st >= .42f)
                    {
                        A.NfDraw("hm_r_fs_bot", st - .42f, A.ScreenPoint(BvFrom), 1, f, false); // frame 3 FlyRushStartBottom_01 (BOTTOM, where it took off)
                    }
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.HismarRestoreKind(o.Kind))
                    {
                        continue;
                    }

                    float age = (now - o.SpawnTick) / 60f;
                    var c = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.HismarWhipDummy:
                            A.NfDraw("hm_r_wd_bot", age, c, 1, o.Direction, false); // frame 0 WhipTailBottom_00 (BOTTOM)
                            break;
                        case NabelObjectiveKind.HismarRushStone:
                            A.NfDraw("hm_r_stone_b", age, c, 1, o.Direction, false); // ON SET ACTION RushFinishBottom_00 (BOTTOM)
                            break;
                        case NabelObjectiveKind.HismarFlyTarget:
                            {
                                // HismarFlyRushTargetChase.act: PARENT -750 1800 x 150 + -750 +-95 1800 x 40 YELLOW, FOLLOWING TARGET, TIME 2000 POST 100
                                float tw = HismarRestoreRules.TargetWarnTimeMs / 1000f;
                                int d = o.Direction < 0 ? -1 : 1;
                                HrBox(o.Position, d, HismarRestoreRules.TargetWarnX, 0, HismarRestoreRules.TargetWarnW, HismarRestoreRules.TargetWarnH, age, tw, P1, 0, 0f);
                                HrBox(o.Position, d, HismarRestoreRules.TargetWarnX, HismarRestoreRules.TargetWarnY, HismarRestoreRules.TargetWarnW, HismarRestoreRules.TargetWarnYH, age, tw, P1, 4, 0f);
                                HrBox(o.Position, d, HismarRestoreRules.TargetWarnX, -HismarRestoreRules.TargetWarnY, HismarRestoreRules.TargetWarnW, HismarRestoreRules.TargetWarnYH, age, tw, P1, 4, 0f);
                                break;
                            }
                        case NabelObjectiveKind.HismarFlyGround:
                            {
                                float sa = o.State == 0 ? age : (now - o.StateStartTick) / 60f;
                                A.NfDraw(o.State == 0 ? "hm_r_g_start" : o.State == 1 ? "hm_r_g_loop" : "hm_r_g_end", sa, c, 1, o.Direction, o.State == 1);
                                break;
                            }
                        case NabelObjectiveKind.HismarFlyLine:
                            {
                                // LineUp (Variant 0) / LineDown (1): Start 528 ms -> Loop until the remain time -> End 520 ms
                                bool up = o.Variant == 0;
                                float s0 = HismarRestoreRules.LineStartMs / 1000f, e = (now - o.NextActionTick) / 60f;
                                string id = e >= 0f ? (up ? "hm_r_lu_e" : "hm_r_ld_e") : age < s0 ? (up ? "hm_r_lu_s" : "hm_r_ld_s") : up ? "hm_r_lu_l" : "hm_r_ld_l";
                                A.NfDraw(id, e >= 0f ? e : age < s0 ? age : age - s0, c, 1, o.Direction, e < 0f && age >= s0);
                                break;
                            }
                    }
                }
            }

            // rush smokes (RushMove frames 0 / 2 / 3 RushSmokeA_00, left where made): a small client ring of (place, tick)
            readonly Vector2[] hrSmokeAt = new Vector2[12];
            readonly float[] hrSmokeTick = new float[12];
            int hrSmokeNext, hrSmokeSub = -1, hrSmokeMade;

            void HrTrackSmokes()
            {
                if (A.sim.DragonAction != RaidSimulation.DragonActHismarRush || A.sim.DragonSub != HismarRestoreRules.SubMove)
                {
                    hrSmokeSub = -1;
                    return;
                }

                if (hrSmokeSub != A.sim.DragonSubTick)
                {
                    hrSmokeSub = A.sim.DragonSubTick;
                    hrSmokeMade = 0;
                }

                float st = A.DragonSubAge;

                // RushMove.ani frames 0 / 2 / 3 start at 0 / 160 / 240 ms (the first pass; the loop's later passes are not drawn, 미확인)
                while (hrSmokeMade < 3 && st >= (hrSmokeMade == 0 ? 0f : hrSmokeMade == 1 ? .16f : .24f))
                {
                    hrSmokeAt[hrSmokeNext] = A.sim.Boss.Position;
                    hrSmokeTick[hrSmokeNext] = A.PresentationVisualTick;
                    hrSmokeNext = (hrSmokeNext + 1) % hrSmokeAt.Length;
                    hrSmokeMade++;
                }
            }

            // ================= over the actors (DrawSkasaOver hook, after the RoarCenter map check) =================
            void DrawHismarRestoreOver()
            {
                if (A.sim == null || !A.sim.InDragonBossRoom || A.sim.BakalDragon != DragonRules.Hismar)
                {
                    return;
                }

                float now = A.PresentationVisualTick;
                HrTrackSmokes();

                for (int k = 0; k < hrSmokeAt.Length; k++)
                {
                    float sa = (now - hrSmokeTick[k]) / 60f;

                    if (hrSmokeTick[k] > 0f && sa >= 0f && sa < .8f && A.ViewedRoom == RaidSimulation.BossRoom)
                    {
                        A.NfDraw("hm_r_rsmoke", sa, A.ScreenPoint(hrSmokeAt[k]), 1, A.sim.DragonFacing, false);
                    }
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.HismarRestoreKind(o.Kind))
                    {
                        continue;
                    }

                    float age = (now - o.SpawnTick) / 60f;
                    var c = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.HismarWhipDummy:
                            A.NfDraw("hm_r_wd_b", age, c, 1, o.Direction, false); // frame 0 WhipTailBack_12 (PARENT 0 -1)
                            A.NfDraw("hm_r_wd_f", age, c, 1, o.Direction, false); // WhipTailFront_03 (PARENT 0 1)

                            if (age >= HismarRestoreRules.DummyExp0 / 1000f)
                            {
                                A.NfDraw("hm_r_wd_exp", age - HismarRestoreRules.DummyExp0 / 1000f, c, 1, o.Direction, false); // frame 2 WhipTailExplosion_16
                            }

                            break;
                        case NabelObjectiveKind.HismarWingWind:
                            {
                                // CHECK TIME 230: four WingAttackStone_04 at PARENT (100, 150) / (120, 50) / (120, -50) / (100, -150), left where made
                                float sa = age - .23f;

                                if (sa >= 0f)
                                {
                                    var at = o.Anchor + (o.Destination - o.Anchor) * Mathf.Clamp01(.23f / (HismarRestoreRules.WindMoveMs / 1000f));
                                    int d = o.Direction < 0 ? -1 : 1;
                                    A.NfDraw("hm_r_wstone", sa, SkasaOff(at, d, 100, 150), 1, d, false);
                                    A.NfDraw("hm_r_wstone", sa, SkasaOff(at, d, 120, 50), 1, d, false);
                                    A.NfDraw("hm_r_wstone", sa, SkasaOff(at, d, 120, -50), 1, d, false);
                                    A.NfDraw("hm_r_wstone", sa, SkasaOff(at, d, 100, -150), 1, d, false);
                                }

                                break;
                            }
                        case NabelObjectiveKind.HismarRushStone:
                            A.NfDraw("hm_r_stone", age, c, 1, o.Direction, false); // RushFinishFront_23
                            break;
                        case NabelObjectiveKind.HismarFlyGround:
                            if (o.State == 2)
                            {
                                A.NfDraw("hm_r_g_exp", (now - o.StateStartTick) / 60f, c, 1, o.Direction, false); // End FlyRushExplosion_12
                            }

                            break;
                    }
                }
            }

            // ================= sounds (RaidDemoApp.UpdateDragonCues): the body ANIs' sounds by sub-act, the act / object sounds =================
            internal string DragonCueActHr(int d, int a)
            {
                if (d != DragonRules.Hismar || a < RaidSimulation.DragonActHismarSlash || a > RaidSimulation.DragonActHismarFlyRush || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return null;
                }

                int sub = A.sim.DragonSub;

                switch (a)
                {
                    case RaidSimulation.DragonActHismarSlash:
                        return sub == HismarRestoreRules.SubRight ? "hr_sl_right" : sub == HismarRestoreRules.SubLeft ? "hr_sl_left" : "hr_sl_ready";
                    case RaidSimulation.DragonActHismarJump:
                        return sub == HismarRestoreRules.SubReady ? "hr_jp_ready" : sub == HismarRestoreRules.SubAttack ? "hr_jp_attack" : null;
                    case RaidSimulation.DragonActHismarWhip:
                        return sub == HismarRestoreRules.SubReady ? "hr_wt_ready" : "hr_wt_attack";
                    case RaidSimulation.DragonActHismarWing:
                        return sub == HismarRestoreRules.SubReady ? "hr_wg_ready" : sub == HismarRestoreRules.SubRotate ? "hr_wg_rotate" : "hr_wg_attack";
                    case RaidSimulation.DragonActHismarRush:
                        return sub == HismarRestoreRules.SubStart ? "hr_ru_start" : sub == HismarRestoreRules.SubMove ? "hr_ru_move" : sub == HismarRestoreRules.SubFinish ? "hr_ru_finish" : null;
                    default:
                        return sub == HismarRestoreRules.SubFlyReady ? "hr_fr_ready"
                            : sub == HismarRestoreRules.SubFlyStart ? "hr_fr_start"
                            : sub == HismarRestoreRules.SubMove0 ? "hr_fr_move0"
                            : sub == HismarRestoreRules.SubMove2 ? "hr_fr_move2" : null;
                }
            }

            int hrSoundTick = -1;

            // the Rush's start (RushReady.ani), each RushMove -> RushRotate turn (HISMAR_RUSH_IMPACT), each wing wind's spawn (HISMAR_WING_IMPACT)
            internal void UpdateHismarRestoreSounds()
            {
                if (A.sim == null || !A.inGame || !A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom || A.sim.BakalDragon != DragonRules.Hismar)
                {
                    hrSoundTick = -1;
                    return;
                }

                int now = A.sim.TickIndex, last = hrSoundTick;
                hrSoundTick = now;

                if (last < 0 || now <= last)
                {
                    return;
                }

                A.LoadDragonCues();

                if (A.dgCues == null)
                {
                    return;
                }

                if (A.sim.DragonAction == RaidSimulation.DragonActHismarRush)
                {
                    if (SrCrossed(A.sim.DragonActionTick, last, now))
                    {
                        G21Cue(DragonRules.Hismar, "hr_ru_ready");
                    }

                    if (A.sim.DragonSub == HismarRestoreRules.SubRushRotate && A.sim.DragonVar[HismarRestoreRules.VPattern] > 0 && SrCrossed(A.sim.DragonSubTick, last, now))
                    {
                        G21Cue(DragonRules.Hismar, "hr_ru_impact"); // rushCount > 0: this turn ends a RushMove
                    }
                }

                var list = A.sim.EldirObjects;
                bool wind = false;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.HismarWingWind && o.RoomId == A.ViewedRoom)
                    {
                        wind |= SrCrossed(o.SpawnTick, last, now);
                    }
                }

                if (wind)
                {
                    G21Cue(DragonRules.Hismar, "hr_wind");
                }
            }
        }
    }
}
