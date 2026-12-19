using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 21 (Research/BAKAL-SKASA-IMPL-20261120.md "21라운드"), client side of RaidSimulation.DragonGimmicks21.cs. Art:
    //  Tools/ImportDragonGimmicks21.py -> Resources/BakalDragons/gimmick.json (ids hm_we_* / hm_fc_* / sp_lr_* / sp_bb_* bodies, hm_g_* / sp_g_*
    //  effects); sounds: Tools/ImportBakalDragonAudio.py cues (we_* / fc_* / lr_* / bb_* + event cues). Dumps: Research/bakal-skasa-impl-20261120/r21/.
    //  * 광룡 히스마 KnockOutRotateEnd lines / dust (MY OPPOSITE DIRECTION, frames 0 / 1 of Rotate.ani), the wall-hit object 109087030
    //    (HismarKnockOutWallHit_1.act MOTION) at the "HismarKnockOutWallHit" event, at the thrown object's z.
    //  * WideExplosion: Ready / Start / Down body clips (Rotate = hm_turn), the boss z from the acts' INTERPOLATION MOVE TARGETs (Start f3..8
    //    ACCEL -50 0 300, f9 -30 0 900 at SPEED 400; Down: TELEPORT z 1200, f0..1 to the ground), Start f0's ten SIMPLE WARNING boxes (TIME 2000,
    //    POST 1000, GAUGE ALPHA 15; dir 1 / -1 variants), FlyRushRoar_00, the Start / Down layers and the explosion objects (Bottom_00 + Front_00).
    //  * FlyCatch: body clips, z (Start f3..6 ACCEL +150, then to the dummy's z 250; Wait f7..11 +60; Down f0..1 +40 (+400 when it turns), f2..7
    //    to z 0), the RockOn 400 warning (TIME 2000, following for 600 ms, destroyed at 2100) and the second 700 warning + WarningCircleThin1000_00
    //    (CHECK TIME 600 branch), the Down / Success layers.
    //  * 사룡 스피라찌 LRBreath: Back_Jump (parabola z 80 over f3..5), Ready (box PARENT 480, 1270 x 460, TIME 2700, GAUGE ALPHA 178) and Loop (the
    //    same box NO GAUGE for the loop) layers, the lrbreath_samemap cover per pass (0 / 1440 / 2880 ms) with its LRBreathPoisonFloor spots
    //    (CHECK TIME 120: xPos + 100, 300 ms later two spots at PARENT 700 + random(xPos), y random in the top / bottom half, until frame 15),
    //    MidJump (parabola z 2000 over f7..14, warning 1600 at Mid_Pos (885, 230) f7 TIME 1000 POST 300, f15 PressureShockWave x1.5, GliderLand_08).
    //  * BottomBreath: Start / Loop / End layers, warning 800 at PARENT 200 (TIME 1000 POST 100 GAUGE ALPHA 178), the pressure crack (round-20
    //    gm_sb_wave) at f9; swamps (Start / Loop + SIMPLE WARNING 200 NO GAUGE GAUGE ALPHA 10 / End), drops (PoisonThrowBall flight 500 ms from
    //    PARENT 550 to the drop point, z_dest = random(100) + 150 read as 200; splash at "SpirazziDropLand"), tail thorns (warning 150 TIME 1200
    //    POST 300 GAUGE ALPHA 178, then Start / Loop / End + crack layers). SafeZones are invisible in the original: nothing drawn.
    //  READINGS (미확인): GAUGE ALPHA n drawn as n / 255 like round 20; a SIMPLE WARNING BOX starts at [POS XY] and runs [SIZE] x along [ROTATE
    //  ANGLE] (counter-clockwise, 90 = up, mirrored 180 - a for dir -1), [SIZE] y centred across it; z of the thrown wall-hit object = the sim's
    //  DragonGrabZ at the event; the FlyCatch climb to the dummy is drawn in proportion to the sim's horizontal progress.
    //  Reads only fields DawnRaidTransport copies. No LINQ / no allocation in the draw paths (constant strings, scalar trackers).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
          // presentation-only trackers (what the original's animation objects keep after their parent action changes)
            int g21KoRotTick = -1,
                g21KoRotDir = 1,
                g21WeStartTick = -1,
                g21WeStartDir = 1,
                g21WeDownTick = -1,
                g21FcStartTick = -1,
                g21FcWaitTick = -1,
                g21FcWaitFacing = 1,
                g21FcDownTick = -1;
            int g21BbStartTick = -1, g21WallDir = 1, g21WeExpHeard = -1, g21ThornHeard = -1;
            float g21WeGmX, g21WeGmY, g21FcMoveDist = 1f, g21WallZ;
            bool g21FcMoveRec;
            Vector2 g21KoRotAt, g21WeDownAt, g21FcTakeoff, g21BbCrack;
            CombatEvent g21WallEv;
            const float G21GaugeA = 178f / 255f, G21Gauge70 = 70f / 255f, G21Gauge15 = 15f / 255f;

            Vector2 G21Map(float x, float y) => A.ScreenPoint(DragonRules.World(A.sim.CurrentDragonGeo, x, y));

            float G21Age(int tick) => (A.PresentationVisualTick - tick) / 60f;

            static uint G21Hash(uint a, uint b, uint c)
            {
                uint h = a * 2654435761u ^ b * 2246822519u ^ c * 3266489917u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return h;
            }

            void G21TrackHismar()
            {
                int a = A.sim.DragonAction, sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActGimmick
                    && sub == RaidSimulation.HismarKoRules.SubRotateEnd
                    && g21KoRotTick != A.sim.DragonSubTick)
                {
                    g21KoRotTick = A.sim.DragonSubTick;
                    g21KoRotDir = -A.sim.DragonFacing;
                    g21KoRotAt = A.sim.Boss.Position;
                }

                if (a == RaidSimulation.DragonActWideExp)
                {
                    if (sub == RaidSimulation.HismarWeRules.SubStart && g21WeStartTick != A.sim.DragonSubTick)
                    {
                        g21WeStartTick = A.sim.DragonSubTick;
                        g21WeStartDir = A.sim.DragonFacing;
                        g21WeGmX = A.sim.HismarGmX;
                        g21WeGmY = A.sim.HismarGmY;
                    }

                    if (sub == RaidSimulation.HismarWeRules.SubDown && g21WeDownTick != A.sim.DragonSubTick)
                    {
                        g21WeDownTick = A.sim.DragonSubTick;
                        g21WeDownAt = A.sim.Boss.Position;
                    }
                }

                if (a == RaidSimulation.DragonActFlyCatch)
                {
                    if (sub == RaidSimulation.HismarFcRules.SubStart)
                    {
                        if (g21FcStartTick != A.sim.DragonSubTick)
                        {
                            g21FcStartTick = A.sim.DragonSubTick;
                            g21FcMoveRec = false;
                            g21FcTakeoff = A.sim.Boss.Position;
                        }

                        if (A.DragonSubAge * 1000f < RaidSimulation.HismarFcRules.StartMoveMs)
                        {
                            g21FcTakeoff = A.sim.Boss.Position;
                        }
                        else if (!g21FcMoveRec)
                        {
                            g21FcMoveRec = true;
                            g21FcMoveDist = Mathf.Max(1f, G21FcDummyDist());
                        }
                    }
                    else if (sub == RaidSimulation.HismarFcRules.SubWait)
                    {
                        g21FcWaitTick = A.sim.DragonSubTick;
                        g21FcWaitFacing = A.sim.DragonFacing;
                    }
                    else if (sub == RaidSimulation.HismarFcRules.SubDown)
                    {
                        g21FcDownTick = A.sim.DragonSubTick;
                    }
                }
            }

            float G21FcDummyDist()
            {
                var b = DragonRules.Px(A.sim.CurrentDragonGeo, A.sim.Boss.Position);
                float dx = b.x - A.sim.HismarFcDummyX, dy = b.y - RaidSimulation.HismarFcRules.DummyY;
                return Mathf.Sqrt(dx * dx + dy * dy);
            }

            void G21TrackSpirazzi()
            {
                if (A.sim.DragonAction == RaidSimulation.DragonActBottomBreath && A.sim.DragonSub == RaidSimulation.SpzBbRules.SubStart)
                {
                    g21BbStartTick = A.sim.DragonSubTick;
                    g21BbCrack = new Vector2(A.sim.SpzGmX, A.sim.SpzGmY);
                } // world units (DragonPoint)
            }

            // boss z (map px, screen up) and the dir-relative x drift of the acts' INTERPOLATION MOVE TARGETs
            float G21HismarZ(int a, int sub, float ms, out float dx)
            {
                dx = 0f;

                if (a == RaidSimulation.DragonActWideExp)
                {
                    if (sub == RaidSimulation.HismarWeRules.SubStart)
                    {
                        if (ms < 540f)
                        {
                            return 0f;
                        }

                        if (ms < 1080f)
                        {
                            float f = (ms - 540f) / 540f;
                            dx = -50f * f * f;
                            return 300f * f * f;
                        }            // f3..8 ACCEL (-50, 0, 300)
                        float g = Mathf.Min(1f, (ms - 1080f) / 2251f);
                        dx = -50f - 30f * g;
                        return 300f + 900f * g;       // f9 (-30, 0, 900) at SPEED 400 px/s (path 900.5 px)
                    }

                    if (sub == RaidSimulation.HismarWeRules.SubDown)
                    {
                        return ms < 300f ? 1200f * (1f - ms / 300f) : 0f; // TELEPORT z 1200, f0..1 to z 0
                    }

                    return 0f;
                }

                if (a == RaidSimulation.DragonActFlyCatch)
                {
                    float climb = 0f;

                    if (sub == RaidSimulation.HismarFcRules.SubStart)
                    {
                        if (ms < 240f)
                        {
                            return 0f;
                        }

                        if (ms < 480f)
                        {
                            float f = (ms - 240f) / 240f;
                            return 150f * f * f;
                        }       // f3..6 ACCEL +150
                        if (ms < RaidSimulation.HismarFcRules.StartMoveMs)
                        {
                            return 150f;
                        }

                        climb = g21FcMoveRec ? 1f - Mathf.Clamp01(G21FcDummyDist() / g21FcMoveDist) : 0f;
                        return 150f + 100f * climb; // toward the dummy at z 250
                    }

                    if (sub == RaidSimulation.HismarFcRules.SubWait)
                    {
                        climb = g21FcMoveRec ? 1f - Mathf.Clamp01(G21FcDummyDist() / g21FcMoveDist) : 1f;
                        float z = 150f + 100f * climb;

                        if (ms >= 980f)
                        {
                            float f = Mathf.Clamp01((ms - 980f) / 560f);
                            z += 60f * f * f;
                        }                // f7..11 ACCEL +60
                        return z;
                    }

                    if (sub == RaidSimulation.HismarFcRules.SubDown)
                    {
                        float top = 310f,
                            rise = A.sim.DragonFacing != g21FcWaitFacing
                            ? 400f
                            : 40f;               // f0..1 ACCEL +40 (+400 with SET DIRECTION REVERSE)
                        if (ms < 300f)
                        {
                            float f = ms / 300f;
                            return top + rise * f * f;
                        }

                        if (ms < 340f)
                        {
                            return top + rise;
                        }

                        if (ms < 520f)
                        {
                            return (top + rise) * (1f - (ms - 340f) / 180f);                              // f2..7 USE ZPOS ZERO
                        }
                    }
                }

                return 0f;
            }

            // ================= bodies (round-21 actions; returns true when it drew the dragon) =================
            bool DrawHismarGimmick21Body(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a == RaidSimulation.DragonActWideExp)
                {
                    int sub = A.sim.DragonSub;
                    float st = A.DragonSubAge, dx;
                    float z = G21HismarZ(a, sub, st * 1000f, out dx);
                    var at = p + new Vector2(f * dx, -z);
                    float dt = g21WeDownTick >= 0
                        ? G21Age(g21WeDownTick) - .3f
                        : -1f; // WideExplosionDown.act frame 1 layers stay where the slam was
                    if (dt >= 0f && dt < 3f)
                    {
                        A.NfDraw(
                            "hm_g_we_dback",
                            dt,
                            A.ScreenPoint(g21WeDownAt) + new Vector2(0, -1),
                            1,
                            f,
                            false); // PARENT 0 PARENT -1 (behind)
                    }

                    string body = sub == RaidSimulation.HismarWeRules.SubReady
                        ? "hm_we_ready"
                        : sub == RaidSimulation.HismarWeRules.SubRotate
                            ? "hm_turn"
                            : sub == RaidSimulation.HismarWeRules.SubStart ? "hm_we_start" : "hm_we_down";
                    A.DrawEffect(body, st, at, A.NfK(body), f, tint, false);

                    if (sub == RaidSimulation.HismarWeRules.SubReady && st >= .42f)
                    {
                        A.NfDraw(
                            "hm_g_we_roar",
                            st - .42f,
                            SkasaOff(A.sim.Boss.Position, f, 350, 0) + new Vector2(0, -300),
                            1,
                            f,
                            false); // f3 PARENT 350 MAP 300
                    }

                    if (sub == RaidSimulation.HismarWeRules.SubStart && st >= .54f)
                    {
                        A.NfDraw("hm_g_we_sfront", st - .54f, p, 1, f, false);
                    }

                    if (dt >= 0f && dt < 3f)
                    {
                        A.NfDraw("hm_g_we_dfront", dt, A.ScreenPoint(g21WeDownAt) + new Vector2(0, 1), 1, f, false);
                    }

                    return true;
                }

                if (a == RaidSimulation.DragonActFlyCatch)
                {
                    int sub = A.sim.DragonSub;
                    float st = A.DragonSubAge, dx;
                    float z = G21HismarZ(a, sub, st * 1000f, out dx);
                    var at = p - new Vector2(0, z);
                    bool down = sub == RaidSimulation.HismarFcRules.SubDown;
                    float dt = down || sub == RaidSimulation.HismarFcRules.SubSuccess
                        ? (g21FcDownTick >= 0 ? G21Age(g21FcDownTick) - .52f : -1f)
                        : -1f;

                    if (down && dt >= 0f)
                    {
                        A.NfDraw("hm_g_fc_sub_b", dt, at, 1, f, false);             // SUB ANI FlyCatchDown_00 start 8 depth -1
                    }

                    if (dt >= 0f && dt < 3f)
                    {
                        A.NfDraw("hm_g_fc_dustb", dt, p, 1, f, false);            // frame 9 layer -45
                    }

                    if (sub == RaidSimulation.HismarFcRules.SubStart)
                    {
                        A.DrawEffect("hm_fc_start", st, at, A.NfK("hm_fc_start"), f, tint, false);
                    }
                    else if (sub == RaidSimulation.HismarFcRules.SubWait)
                    {
                        A.DrawEffect("hm_fc_wait", st, at, A.NfK("hm_fc_wait"), f, tint, false);
                    }
                    else if (down)
                    {
                        A.DrawEffect("hm_fc_down", st, at, A.NfK("hm_fc_down"), f, tint, false);
                    }
                    else if (st < .44f)
                    {
                        A.DrawEffect("hm_fc_sstart", st, at, A.NfK("hm_fc_sstart"), f, tint, false);
                        A.NfDraw("hm_g_fc_ss", st, at, 1, f, false);
                    }
                    else if (st < 2.44f)
                    {
                        A.DrawEffect("hm_fc_sloop", st - .44f, at, A.NfK("hm_fc_sloop"), f, tint, true);
                        A.NfDraw("hm_g_fc_sl", st - .44f, at, 1, f, true);
                    }
                    else
                    {
                        A.DrawEffect("hm_fc_send", st - 2.44f, at, A.NfK("hm_fc_send"), f, tint, false);
                        A.NfDraw("hm_g_fc_se", st - 2.44f, at, 1, f, false);
                    }

                    if (down && dt >= 0f)
                    {
                        A.NfDraw("hm_g_fc_sub_f", dt, at, 1, f, false);             // SUB ANI FlyCatchDown_01 start 8 depth 1
                    }

                    if (dt >= 0f && dt < 3f)
                    {
                        A.NfDraw("hm_g_fc_dfront", dt, p, 1, f, false);
                        A.NfDraw("hm_g_fc_dustf", dt, p, 1, f, false);
                    } // frame 8 / 9 (both 520 ms)
                    if (sub == RaidSimulation.HismarFcRules.SubStart && st >= .24f)
                    {
                        A.NfDraw("hm_g_we_sfront", st - .24f, A.ScreenPoint(g21FcTakeoff), 1, f, false); // f3 WideExplosionStartFront_06
                    }

                    return true;
                }

                return false;
            }

            bool DrawSpirazziGimmick21Body(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a == RaidSimulation.DragonActLRBreath)
                {
                    int sub = A.sim.DragonSub;
                    float st = A.DragonSubAge, ms = st * 1000f;

                    if (sub == RaidSimulation.SpzLrRules.SubStart)
                    {
                        var at = p - new Vector2(0, SkasaArcZ(ms, 940f, 1300f, 80f));

                        if (st >= .94f)
                        {
                            A.NfDraw(
                                "sp_g_jump_back",
                                st - .94f,
                                G21Map(A.sim.SpzGmX, A.sim.SpzGmY),
                                1,
                                f,
                                false); // f3 at the take-off point (SpzGmX/Y = start px)
                        }

                        if (st >= 1.3f)
                        {
                            A.NfDraw("sp_g_land_b", st - 1.3f, p, 1, f, false);
                        }

                        A.DrawEffect("sp_lr_jump", st, at, A.NfK("sp_lr_jump"), f, tint, false);

                        if (st >= 1.3f)
                        {
                            A.NfDraw("sp_g_land_f", st - 1.3f, p, 1, f, false);
                        }
                    }
                    else if (sub == RaidSimulation.SpzLrRules.SubReady)
                    {
                        A.NfDraw("sp_g_lr_r03", st, p, 1, f, false);

                        if (st >= 1.3f)
                        {
                            A.NfDraw("sp_g_lr_r11", st - 1.3f, p, 1, f, false);
                        }

                        if (st >= 1.46f)
                        {
                            A.NfDraw("sp_g_lr_r00", st - 1.46f, p, 1, f, false);
                            A.NfDraw("sp_g_lr_r04", st - 1.46f, p, 1, f, false);
                            A.NfDraw("sp_g_lr_r06", st - 1.46f, p, 1, f, false);
                        }

                        if (st >= 2.46f)
                        {
                            A.NfDraw("sp_g_lr_r03b", st - 2.46f, p, 1, f, false);
                        }

                        A.DrawEffect("sp_lr_ready", st, p, A.NfK("sp_lr_ready"), f, tint, false);
                        A.NfDraw("sp_g_lr_r12", st, p, 1, f, false);

                        if (st >= 2.46f)
                        {
                            A.NfDraw("sp_g_lr_r12b", st - 2.46f, p, 1, f, false);
                        }
                    }
                    else if (sub == RaidSimulation.SpzLrRules.SubLoop)
                    {
                        A.NfDraw("sp_g_lr_s17", st, p, 1, f, false);

                        if (st >= 4.32f)
                        {
                            A.NfDraw("sp_g_lr_e13", st - 4.32f, p, 1, f, false);
                        }

                        A.DrawEffect("sp_lr_loop", st, p, A.NfK("sp_lr_loop"), f, tint, false);
                        A.NfDraw("sp_g_lr_s19", st, p, 1, f, false);

                        if (st >= 1.44f)
                        {
                            A.NfDraw(
                                "sp_g_lr_l01",
                                st < 2.88f ? st - 1.44f : st - 2.88f,
                                p,
                                1,
                                f,
                                false); // trigger 3: Loop_01 at each later pass
                        }

                        if (st >= 4.32f)
                        {
                            A.NfDraw("sp_g_lr_e22", st - 4.32f, p, 1, f, false);
                        }
                    }
                    else
                    {
                        var at = p - new Vector2(0, SkasaArcZ(ms, 1060f, 2300f, 2000f));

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

                    return true;
                }

                if (a == RaidSimulation.DragonActBottomBreath)
                {
                    int sub = A.sim.DragonSub;
                    float st = A.DragonSubAge;

                    if (sub == RaidSimulation.SpzBbRules.SubStart)
                    {
                        A.NfDraw("sp_g_bb_s09", st, p, 1, f, false);

                        if (st >= .48f)
                        {
                            A.NfDraw("sp_g_bb_s08", st - .48f, p, 1, f, false);
                        }

                        if (st >= 1.54f)
                        {
                            A.NfDraw("sp_g_bb_s01", st - 1.54f, p, 1, f, false);
                        }

                        A.DrawEffect("sp_bb_start", st, p, A.NfK("sp_bb_start"), f, tint, false);

                        if (st >= .12f)
                        {
                            A.NfDraw("sp_g_bb_s12", st - .12f, p, 1, f, false);
                        }

                        if (st >= .48f)
                        {
                            A.NfDraw("sp_g_bb_s17", st - .48f, p, 1, f, false);
                        }

                        if (st >= 1.54f)
                        {
                            A.NfDraw("sp_g_bb_s18", st - 1.54f, p, 1, f, false);
                        }
                    }
                    else if (sub == RaidSimulation.SpzBbRules.SubLoop)
                    {
                        A.NfDraw("sp_g_bb_l01", st, p, 1, f, true);
                        A.DrawEffect("sp_bb_loop", st, p, A.NfK("sp_bb_loop"), f, tint, true);
                        A.NfDraw("sp_g_bb_l04", st, p, 1, f, true);
                    }
                    else
                    {
                        A.NfDraw("sp_g_bb_e17", st, p, 1, f, false);
                        A.NfDraw("sp_g_bb_e22", st, p, 1, f, false);

                        if (st >= .66f)
                        {
                            A.NfDraw("sp_g_bb_e19", st - .66f, p, 1, f, false);
                        }

                        A.DrawEffect("sp_bb_end", st, p, A.NfK("sp_bb_end"), f, tint, false);
                        A.NfDraw("sp_g_bb_e29", st, p, 1, f, false);

                        if (st >= .66f)
                        {
                            A.NfDraw("sp_g_bb_e42", st - .66f, p, 1, f, false);
                        }
                    }

                    return true;
                }

                return false;
            }

            // [SET SHADOW OBJECT] 0 at WideExplosionStart frame 9 (1080 ms) .. WideExplosionDown frame 0 (SET SHADOW OBJECT 1)
            bool DragonGm21NoShadow() => A.sim.BakalDragon == DragonRules.Hismar
                && A.sim.DragonAction == RaidSimulation.DragonActWideExp
                && A.sim.DragonSub == RaidSimulation.HismarWeRules.SubStart
                && A.DragonSubAge >= 1.08f;

            // ================= under the actors (BOTTOM layers, SIMPLE WARNINGs) =================
            void DrawHismarGimmick21Ground(int f)
            {
                G21TrackHismar();
                int a = A.sim.DragonAction;
                var p = A.ScreenPoint(A.sim.Boss.Position);

                if (g21KoRotTick >= 0)
                {
                    float age = G21Age(g21KoRotTick) - .16f;

                    if (age >= 0f && age < 3f)
                    {
                        A.NfDraw("hm_g_rot_dust", age, A.ScreenPoint(g21KoRotAt), 1, g21KoRotDir, false);
                    }
                } // frame 1 (160 ms) BOTTOM
                if (a == RaidSimulation.DragonActWideExp)
                {
                    if (g21WeStartTick >= 0)
                    {
                        float age = G21Age(g21WeStartTick);

                        if (age < 3.1f)
                        {
                            DrawWideExpWarnings(age);
                        }

                        if (age >= .54f && age < 3f)
                        {
                            A.NfDraw("hm_g_we_sbottom", age - .54f, p, 1, f, false);
                        }
                    }

                    float dt = g21WeDownTick >= 0 ? G21Age(g21WeDownTick) - .3f : -1f;

                    if (dt >= 0f && dt < 3f)
                    {
                        A.NfDraw("hm_g_we_dbottom", dt, A.ScreenPoint(g21WeDownAt), 1, f, false);
                    }
                }

                if (a == RaidSimulation.DragonActFlyCatch)
                {
                    int sub = A.sim.DragonSub;

                    if (sub == RaidSimulation.HismarFcRules.SubStart && A.DragonSubAge >= .24f)
                    {
                        A.NfDraw("hm_g_we_sbottom", A.DragonSubAge - .24f, A.ScreenPoint(g21FcTakeoff), 1, f, false);
                    }

                    if ((sub == RaidSimulation.HismarFcRules.SubWait || sub == RaidSimulation.HismarFcRules.SubDown) && g21FcWaitTick >= 0)
                    {
                        float age = G21Age(g21FcWaitTick);

                        if (age < 2.1f)
                        {
                            A.DrawSimpleWarningCircleAlpha(
                                G21Map(A.sim.HismarGmX, A.sim.HismarGmY),
                                400,
                                age,
                                2.0f,
                                .1f,
                                0,
                                G21Gauge70,
                                1f); // RockOn: FOLLOWING TARGET, destroyed at 2100
                        }

                        if (age >= .6f)
                        { // trigger 3 (CHECK TIME 600): dir 1: x <= 400 -> (+400, 1200) else (-400, 1500); dir -1: x >= 1167 -> (-400, 1500) else (+400, 1200)
                            bool plus = g21FcWaitFacing > 0 ? A.sim.HismarGmX <= 400f : A.sim.HismarGmX < 1167f;
                            float time = plus ? 1.2f : 1.5f;
                            var at = G21Map(A.sim.HismarGmX + (plus ? 400f : -400f), A.sim.HismarGmY);
                            A.DrawSimpleWarningCircleAlpha(at, 700, age - .6f, time, .1f, 0, G21Gauge70, 1f);
                            A.NfDraw("hm_g_fc_warn", age - .6f, at, 1, 1, false);
                        }
                    }

                    if ((sub == RaidSimulation.HismarFcRules.SubDown || sub == RaidSimulation.HismarFcRules.SubSuccess)
                        && g21FcDownTick >= 0)
                    {
                        float dt = G21Age(g21FcDownTick) - .52f;

                        if (dt >= 0f && dt < 3f)
                        {
                            A.NfDraw("hm_g_fc_target", dt, SkasaOff(A.sim.Boss.Position, f, 430, -25), 1, f, false);
                            A.NfDraw("hm_g_fc_dbottom", dt, p, 1, f, false);
                        }
                    }
                }

                var list = A.sim.EldirObjects;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.Kind != NabelObjectiveKind.HismarWideExp || o.Variant != 0 || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    A.NfDraw("hm_g_we_exp_b", G21Age(o.SpawnTick), A.ScreenPoint(o.Position), 1, 1, false);
                }
            }

            // WideExplosionStart.act frame 0 (ME 3 dir 1 / ME 4 dir -1): ten boxes from the slam point (map px), TIME 2000 POST 1000 GAUGE ALPHA 15
            void DrawWideExpWarnings(float age)
            {
                float x = g21WeGmX,
                    y = g21WeGmY,
                    L = 0f,
                    R = RaidSimulation.HismarWeRules.MapW,
                    T = RaidSimulation.HismarWeRules.MapTop,
                    B = RaidSimulation.HismarWeRules.MapBottom,
                    cx = R * .5f; // mapCenterX() = width / 2 (sim reading)
                bool right = g21WeStartDir > 0;
                float sx = right ? 90f : 100f, sy = right ? 55f : 60f;
                G21Box(right ? cx - 750f : cx + 750f, y, right ? 0 : 180, 1500f, 120f, 0, age);
                G21Box(x + sx, y + 80f, 0, R - x - sx, 43f, 4, age);
                G21Box(x - sx, y + 80f, 180, x - L - sx, 43f, 4, age);
                G21Box(x + sx, y - 80f, 0, R - x - sx, 43f, 4, age);
                G21Box(x - sx, y - 80f, 180, x - L - sx, 43f, 4, age);
                G21Box(x, B, 90, B - T, 300f, 0, age);
                G21Box(x + 210f, y + sy, 270, B - y - sy, 120f, 4, age);
                G21Box(x - 210f, y + sy, 270, B - y - sy, 120f, 4, age);
                G21Box(x + 210f, y - sy, 90, y - T - sy, 120f, 4, age);
                G21Box(x - 210f, y - sy, 90, y - T - sy, 120f, 4, age);
            }

            // a box from (ax, ay) along angle deg (0 right, 90 up, 180 left, 270 down) of length len, width w (map px); the gauge grows across the box
            void G21Box(float ax, float ay, int deg, float len, float w, int tone, float age)
            {
                if (len < 2f)
                {
                    return;
                }

                float ex = ax + (deg == 0 ? len : deg == 180 ? -len : 0f), ey = ay + (deg == 90 ? -len : deg == 270 ? len : 0f);
                var c = G21Map((ax + ex) * .5f, (ay + ey) * .5f);

                if (deg == 0 || deg == 180)
                {
                    A.DrawSimpleWarningBox(c, len, w, age, 2.0f, 1.0f, tone, false, G21Gauge15);
                    return;
                }

                var saved = GUI.matrix;
                RotateLocal(90f, c);
                A.DrawSimpleWarningBox(c, len, w, age, 2.0f, 1.0f, tone, false, G21Gauge15);
                GUI.matrix = saved;
            }

            void DrawSpirazziGimmick21Ground(int f)
            {
                G21TrackSpirazzi();
                int a = A.sim.DragonAction, sub = A.sim.DragonSub;
                float st = A.DragonSubAge;
                var p = A.ScreenPoint(A.sim.Boss.Position);

                if (a == RaidSimulation.DragonActLRBreath)
                {
                    var box = SkasaOff(
                        A.sim.Boss.Position,
                        f,
                        480f + 635f,
                        0f); // POS XY PARENT 480, SIZE map_right_x - 500 (1270) x map_bot_y - map_top_y (460)
                    if (sub == RaidSimulation.SpzLrRules.SubReady)
                    {
                        A.DrawSimpleWarningBox(box, 1270f, 460f, st, 2.7f, 0f, 0, false, G21GaugeA);
                    }
                    else if (sub == RaidSimulation.SpzLrRules.SubLoop)
                    {
                        A.DrawSimpleWarningBox(
                            box,
                            1270f,
                            460f,
                            1f + st,
                            1f,
                            100000f,
                            0,
                            true,
                            G21GaugeA); // NO GAUGE, POST TIME 100000, destroyed with the action
                        A.NfDraw("sp_g_lr_s14", st, p, 1, f, false);

                        if (st >= 4.32f)
                        {
                            A.NfDraw("sp_g_lr_e02", st - 4.32f, p, 1, f, false);
                        }

                        var b = DragonRules.Px(A.sim.CurrentDragonGeo, A.sim.Boss.Position);

                        for (int c = 0; c < 3; c++)
                        {
                            for (int k = 1; k <= 13; k++)
                            {
                                for (int j = 0; j < 2; j++)
                                { // per cover object c: CHECK TIME 120 -> xPos + 100, DELAY 300 -> two spots (until frame 15 = 1670 ms)
                                    float age = st - c * 1.44f - .12f * k - .3f;

                                    if (age < 0f || age > 1.65f)
                                    {
                                        continue;
                                    }

                                    uint h = G21Hash((uint)A.sim.DragonActionTick, (uint)(c * 16 + k), (uint)j);
                                    float x = b.x + f * (700f + h % (uint)(100 * k)),
                                        y = j == 0
                                        ? (h >> 8) % 230u
                                        : 230f + (h >> 8) % 230u,
                                        sc = 1f + ((h >> 16) % 5u) * .1f;
                                    A.NfDraw("sp_g_lr_floor", age, G21Map(x, y), sc, ((h >> 20) & 1u) == 0 ? 1 : -1, false);
                                }
                            }
                        }
                    }
                    else if (sub == RaidSimulation.SpzLrRules.SubMid)
                    {
                        var mid = G21Map(RaidSimulation.SpzLrRules.CentreX, RaidSimulation.SpzLrRules.CentreY);
                        A.DrawSimpleWarningCircleAlpha(mid, 1600, st - 1.06f, 1.0f, .3f, 0, G21GaugeA, 1f);

                        if (st >= 2.3f)
                        {
                            A.NfDraw("sp_g_mj_wave00", st - 2.3f, mid, 1.5f, f, false);
                        }
                    }
                }

                if (a == RaidSimulation.DragonActBottomBreath)
                {
                    if (sub == RaidSimulation.SpzBbRules.SubStart)
                    {
                        A.DrawSimpleWarningCircleAlpha(
                            A.ScreenPoint(new Vector2(A.sim.SpzGmX, A.sim.SpzGmY)),
                            800,
                            st,
                            1.0f,
                            .1f,
                            0,
                            G21GaugeA,
                            1f);
                    }
                    else if (sub == RaidSimulation.SpzBbRules.SubLoop)
                    {
                        A.NfDraw("sp_g_bb_l00", st, p, 1, f, true);
                    }
                    else
                    {
                        A.NfDraw("sp_g_bb_e13", st, p, 1, f, false);
                    }

                    if (g21BbStartTick >= 0)
                    {
                        float ca = G21Age(g21BbStartTick) - 1.54f;

                        if (ca >= 0f && ca < 2f)
                        {
                            A.NfDraw("gm_sb_wave", ca, A.ScreenPoint(g21BbCrack), 1, f, false);
                        }
                    } // f9 pressurecrack ARG 800
                }

                var list = A.sim.EldirObjects;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(o.Position);

                    if (o.Kind == NabelObjectiveKind.SpirazziSwamp)
                    {
                        float age = G21Age(o.StateStartTick);

                        if (o.State == 0)
                        {
                            A.NfDraw("sp_g_sw_start", age, at, 1, 1, false);
                        }
                        else if (o.State == 1)
                        {
                            A.NfDraw("sp_g_sw_loop", age, at, 1, 1, true);
                            A.DrawSimpleWarningCircleAlpha(at, 200, 1f + age, 1f, 100000f, 0, 0f, 10f / 255f);
                        }
                        else if (o.State != 4)
                        {
                            A.NfDraw("sp_g_sw_end", age, at, 1, 1, false);
                        }
                    } // State 4 = round-22 SwampSock suction (RaidDemoApp.BakalRound22.cs)
                    else if (o.Kind == NabelObjectiveKind.SpirazziThorn && o.Variant < 2)
                    {
                        float age = G21Age(o.SpawnTick); // Variant 2..4 = round 22
                        A.DrawSimpleWarningCircleAlpha(at, 150, age, 1.2f, .3f, 0, G21GaugeA, 1f);
                        int dir = (o.Id & 1) == 0 ? 1 : -1;
                        float life = RaidSimulation.SpzSwampRules.ThornLifeMs / 1000f;

                        if (age >= 1.2f && age < 1.82f)
                        {
                            A.NfDraw("sp_g_th_cstart", age - 1.2f, at, 1, dir, false);
                        }
                        else if (age >= 1.82f && age < life - .22f)
                        {
                            A.NfDraw("sp_g_th_cloop", age - 1.82f, at, 1, dir, true);
                        }
                        else if (age >= life - .22f)
                        {
                            A.NfDraw("sp_g_th_cend", age - life + .22f, at, 1, dir, false);
                        }
                    }
                }

                var evs = A.sim.Events; // drop splash: SmallDropPoison_Hit / BigDropPoison_Hit (CHANGE LAYER BOTTOM, frame 34 destroy)
                for (int k = 0; k < evs.Count; k++)
                {
                    var ev = evs[k];

                    if (ev.Age > 1.2f || ev.RoomId != A.ViewedRoom || ev.Kind != "SpirazziDropLand")
                    {
                        continue;
                    }

                    A.NfDraw(ev.Value > .5f ? "sp_g_drophit_b" : "sp_g_drophit_s", ev.Age, A.ScreenPoint(ev.Position), 1, 1, false);
                }
            }

            // ================= above the actors =================
            void DrawDragonGimmick21Over()
            {
                if (A.sim == null || !A.sim.InDragonBossRoom)
                {
                    return;
                }

                int f = A.sim.DragonFacing;

                if (A.sim.BakalDragon == DragonRules.Hismar)
                {
                    if (g21KoRotTick >= 0)
                    {
                        float age = G21Age(g21KoRotTick);
                        var at = A.ScreenPoint(g21KoRotAt);

                        if (age < 3f)
                        {
                            A.NfDraw("hm_g_rot_line1", age, at, 1, g21KoRotDir, false);
                        }

                        if (age >= .16f && age < 3f)
                        {
                            A.NfDraw("hm_g_rot_line2", age - .16f, at, 1, g21KoRotDir, false);
                        }
                    }

                    var evs = A.sim.Events;

                    for (int k = 0; k < evs.Count; k++)
                    {
                        var ev = evs[k];

                        if (ev.Age > 1f || ev.RoomId != A.ViewedRoom || ev.Kind != "HismarKnockOutWallHit")
                        {
                            continue;
                        }

                        if (!ReferenceEquals(ev, g21WallEv))
                        {
                            g21WallEv = ev;
                            g21WallZ = A.sim.DragonGrabZ;
                            g21WallDir = A.sim.DragonGrabDir == 0 ? 1 : A.sim.DragonGrabDir;
                        } // POS 0 1 o:getZ()
                        A.NfDraw("hm_g_wallhit", ev.Age, A.ScreenPoint(ev.Position) + new Vector2(0, -g21WallZ), 1, g21WallDir, false);
                    }

                    var list = A.sim.EldirObjects;

                    for (int k = 0; k < list.Count; k++)
                    {
                        var o = list[k];

                        if (!o.Active || o.Kind != NabelObjectiveKind.HismarWideExp || o.Variant != 0 || o.RoomId != A.ViewedRoom)
                        {
                            continue;
                        }

                        A.NfDraw("hm_g_we_exp_f", G21Age(o.SpawnTick), A.ScreenPoint(o.Position), 1, 1, false);
                    }
                }
                else if (A.sim.BakalDragon == DragonRules.Spirazzi)
                {
                    int a = A.sim.DragonAction, sub = A.sim.DragonSub;
                    float st = A.DragonSubAge;
                    var p = A.ScreenPoint(A.sim.Boss.Position);

                    if (a == RaidSimulation.DragonActLRBreath && sub == RaidSimulation.SpzLrRules.SubLoop)
                    {
                        for (int c = 0; c < 3; c++)
                        {
                            float age = st - c * 1.44f;

                            if (age >= 0f)
                            {
                                A.NfDraw("sp_g_lr_cover", age, p, 1, f, false);
                            }
                        } // lrbreath_samemap (layer cover) per pass
                    }

                    if (a == RaidSimulation.DragonActLRBreath && sub == RaidSimulation.SpzLrRules.SubMid && st >= 2.3f)
                    {
                        A.NfDraw(
                            "sp_g_mj_wave17",
                            st - 2.3f,
                            G21Map(RaidSimulation.SpzLrRules.CentreX, RaidSimulation.SpzLrRules.CentreY),
                            1.5f,
                            f,
                            false);
                        A.NfDraw("sp_g_mj_land08", st - 2.3f, p, 1.2f, f, false);
                    } // COVER 120 %
                    var list = A.sim.EldirObjects;

                    for (int k = 0; k < list.Count; k++)
                    {
                        var o = list[k];

                        if (!o.Active || o.RoomId != A.ViewedRoom)
                        {
                            continue;
                        }

                        if (o.Kind == NabelObjectiveKind.SpirazziDrop
                            && o.State == 0
                            && A.sim.DragonAction != RaidSimulation.DragonActSwampSock)
                        {
                            float age = G21Age(o.SpawnTick), u = Mathf.Clamp01(age / (RaidSimulation.SpzSwampRules.DropMs / 1000f));
                            Vector2 from = A.ScreenPoint(o.Anchor) + new Vector2(
                                o.Direction * 550f,
                                0f),
                                to = A.ScreenPoint(o.Position); // PARENT 550 -> (x_dest, y_dest, z_dest)
                            A.NfDraw(
                                o.Variant == 1 ? "sp_g_drop_b" : "sp_g_drop_s",
                                age,
                                Vector2.Lerp(from, to, u) + new Vector2(0, -200f * u),
                                1,
                                o.Direction,
                                true);
                        }
                        else if (o.Kind == NabelObjectiveKind.SpirazziThorn && o.Variant < 2)
                        {
                            float age = G21Age(o.SpawnTick), life = RaidSimulation.SpzSwampRules.ThornLifeMs / 1000f;
                            int dir = (o.Id & 1) == 0 ? 1 : -1;
                            var at = A.ScreenPoint(o.Position);

                            if (age >= 1.2f && age < 1.82f)
                            {
                                A.NfDraw("sp_g_th_start", age - 1.2f, at, 1, dir, false);
                            }
                            else if (age >= 1.82f && age < life - .22f)
                            {
                                A.NfDraw("sp_g_th_loop", age - 1.82f, at, 1, dir, true);
                            }
                            else if (age >= life - .22f)
                            {
                                A.NfDraw("sp_g_th_end", age - life + .22f, at, 1, dir, false);
                            }
                        }
                    }
                }
            }

            // ================= sounds =================
            // act name of the round-21 action for UpdateDragonCues (the cues are timed from the sub-action start)
            internal string DragonCueAct21(int d, int a)
            {
                int sub = A.sim.DragonSub;

                if (d == DragonRules.Hismar)
                {
                    if (a == RaidSimulation.DragonActWideExp)
                    {
                        return sub == RaidSimulation.HismarWeRules.SubReady
                            ? "we_ready"
                            : sub == RaidSimulation.HismarWeRules.SubStart
                                ? "we_start"
                                : sub == RaidSimulation.HismarWeRules.SubDown ? "we_down" : null;
                    }

                    if (a == RaidSimulation.DragonActFlyCatch)
                    {
                        return sub == RaidSimulation.HismarFcRules.SubStart
                            ? "fc_start"
                            : sub == RaidSimulation.HismarFcRules.SubWait
                                ? "fc_wait"
                                : sub == RaidSimulation.HismarFcRules.SubDown ? "fc_down" : "fc_successstart";
                    }
                }
                else if (d == DragonRules.Spirazzi)
                {
                    if (a == RaidSimulation.DragonActLRBreath)
                    {
                        return sub == RaidSimulation.SpzLrRules.SubStart
                            ? "lr_start"
                            : sub == RaidSimulation.SpzLrRules.SubReady
                                ? "lr_ready"
                                : sub == RaidSimulation.SpzLrRules.SubLoop ? "lr_loop" : "lr_mid";
                    }

                    if (a == RaidSimulation.DragonActBottomBreath)
                    {
                        return sub == RaidSimulation.SpzBbRules.SubStart
                            ? "bb_start"
                            : sub == RaidSimulation.SpzBbRules.SubLoop ? "bb_loop" : "bb_end";
                    }
                }

                return null;
            }

            void G21Cue(int d, string act)
            {
                foreach (var c in A.dgCues)
                {
                    if (c.dragon == d && c.act == act)
                    {
                        var n = A.DgPick(c.tag);

                        if (n != null)
                        {
                            A.PlaySound(n, .7f);
                        }
                    }
                }
            }

            // object-driven sounds: each new explosion's WideExplosionBottom_00 f0 R_HISMAR_BOMBER_EXP (once per frame), each tail thorn's start R_SPIRAZZI_SOAR
            internal void UpdateGimmick21Sounds()
            {
                var list = A.sim.EldirObjects;
                bool exp = false, thorn = false;

                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.HismarWideExp && o.Variant == 0 && o.Id > g21WeExpHeard)
                    {
                        g21WeExpHeard = o.Id;

                        if ((A.sim.TickIndex - o.SpawnTick) < 12)
                        {
                            exp = true;
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.SpirazziThorn && o.Id > g21ThornHeard && A.sim.TickIndex - o.SpawnTick >= 72)
                    {
                        g21ThornHeard = o.Id;

                        if (A.sim.TickIndex - o.SpawnTick < 84)
                        {
                            thorn = true;
                        }
                    }
                }

                if (exp)
                {
                    G21Cue(DragonRules.Hismar, "we_exp");
                }

                if (thorn)
                {
                    G21Cue(DragonRules.Spirazzi, "thorn");
                }
            }

            // event sounds (PlayOriginal): the throw's GRAB OFF HISMAR_RUSH_GRAB_BODYFALL, the drops' throw / landing
            internal bool DragonEventSound21(CombatEvent ev)
            {
                string want = ev.Kind == "HismarKnockOutWallHit"
                    ? "ko_wallhit"
                    : ev.Kind == "SpirazziPoisonDrops" ? "drop_throw" : ev.Kind == "SpirazziDropLand" ? "drop_land" : null;

                if (want == null)
                {
                    return false;
                }

                if (ev.Age > .1f)
                {
                    return true;
                }

                A.LoadDragonCues();

                if (A.dgCues == null)
                {
                    return true;
                }

                G21Cue(want == "ko_wallhit" ? DragonRules.Hismar : DragonRules.Spirazzi, want);
                return true;
            }
        }
    }
}
