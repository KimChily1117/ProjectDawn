using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-21 round 20 (Research/BAKAL-SKASA-IMPL-20261120.md "20라운드"), client side of RaidSimulation.DragonGimmicks.cs:
    //  광룡 히스마 KnockOut (body hk_* + hm_turn / hm_neutralize, the CHAIN LINE warning as the original yellow SIMPLE WARNING line art rotated
    //  Hismar -> dummy, Crash_13 / KnockOutEnd_06 / StoneDust layers) and 사룡 스피라찌 NearAttBreath (sb_breath, SIMPLE WARNING 1000 gauge alpha
    //  178, SpawnZombie smoke layers, PressureShockWave). Art: Tools/ImportDragonGimmicks.py -> Resources/BakalDragons/gimmick.json.
    //  Reads only fields DawnRaidTransport copies. No LINQ / no allocation in the draw paths.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            static readonly string[] HismarKoBody =
            {
                "hk_ready",
                "hm_turn",
                "hk_start",
                "hk_move",
                "hk_end",
                "hk_fail",
                "hm_neutralize",
                "hm_turn"
            }; // round 21: + 7 KnockOutRotateEnd (Rotate.ani)
               // returns true when it drew Hismar's body
            bool DrawHismarKnockOutBody(int a, Vector2 p, int f, Color tint)
            {
                if (a != RaidSimulation.DragonActGimmick)
                {
                    return false;
                }

                int sub = Mathf.Clamp(A.sim.DragonSub, 0, HismarKoBody.Length - 1);
                float st = A.DragonSubAge;
                string body = HismarKoBody[sub];
                bool loop = sub == RaidSimulation.HismarKoRules.SubMove || sub == RaidSimulation.HismarKoRules.SubGroggy;
                A.DrawEffect(body, st, p, A.NfK(body), f, tint, loop);

                if (sub == RaidSimulation.HismarKoRules.SubMove)
                {
                    A.NfDraw("gm_ko_dust_a", st, p, 1, f, false);
                    A.NfDraw("gm_ko_stone_a", st, p, 1, f, false);
                    A.NfDraw("gm_ko_dust_b", st, p, 1, f, false);
                    A.NfDraw("gm_ko_stone_b", st, p, 1, f, false);
                }
                else if (sub == RaidSimulation.HismarKoRules.SubEnd)
                {
                    A.NfDraw(
                        "gm_ko_end",
                        st,
                        SkasaOff(new Vector2(A.sim.HismarKoFromX, A.sim.HismarKoFromY), f, 100, 0),
                        1,
                        f,
                        false); // PARENT 100 0
                }
                else if (sub == RaidSimulation.HismarKoRules.SubFail)
                {
                    A.NfDraw("gm_ko_crash", st, A.ScreenPoint(new Vector2(A.sim.HismarKoFromX, A.sim.HismarKoFromY)), 1, f, false);
                }

                return true;
            }

            // the CHAIN LINE APPENDAGE (TIME 3000 from Ready frame 1): the original WarningFloor_Thin_Line art (SystemSimpleWarning "line" sheet) as a
            //  yellow box rotated from Hismar to the dummy; height = the catch parallelogram's 190 px (the chain line's own width is 미확인)
            void DrawHismarKnockOutGround()
            {
                if (A.sim.DragonAction != RaidSimulation.DragonActGimmick)
                {
                    return;
                }

                int sub = A.sim.DragonSub;

                if (sub > RaidSimulation.HismarKoRules.SubMove)
                {
                    return;
                }

                float since = (A.PresentationVisualTick - A.sim.DragonActionTick) / 60f - .14f;

                if (since < 0f)
                {
                    return;
                }

                var a = A.ScreenPoint(A.sim.Boss.Position);
                var b = A.ScreenPoint(new Vector2(A.sim.HismarKoTx, A.sim.HismarKoTy));

                if (sub == RaidSimulation.HismarKoRules.SubMove)
                {
                    var d = new Vector2(A.sim.HismarKoUx, A.sim.HismarKoUy);
                    b = a + d * 900f;
                }

                var v = b - a;
                float len = v.magnitude;

                if (len < 4f)
                {
                    return;
                }

                var saved = GUI.matrix;
                RotateLocal(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, a);
                A.DrawSimpleWarningBox(
                    a + new Vector2(len * .5f, 0),
                    len,
                    190f,
                    since,
                    RaidSimulation.HismarKoRules.WarnLineMs / 1000f,
                    .2f,
                    4);
                GUI.matrix = saved;
            }

            bool DrawSpirazziBreathBody(int a, Vector2 p, int f, float t, Color tint)
            {
                if (a != RaidSimulation.DragonActGimmick)
                {
                    return false;
                }

                A.DrawEffect("sb_breath", t, p, A.NfK("sb_breath"), f, tint, false);

                if (t >= .12f)
                {
                    A.NfDraw("gm_sb_smoke11", t - .12f, p, 1, f, false);
                }

                if (t >= 1.54f)
                {
                    A.NfDraw("gm_sb_smoke20", t - 1.54f, p, 1, f, false);
                    A.NfDraw("gm_sb_smoke26", t - 1.54f, p + new Vector2(0, -50), 1, f, false);
                }

                return true;
            }

            void DrawSpirazziBreathGround(Vector2 p, int f, float t)
            {
                if (A.sim.DragonAction != RaidSimulation.DragonActGimmick)
                {
                    return;
                }

                var c = A.ScreenPoint(new Vector2(A.sim.SpirazziBreathX, A.sim.SpirazziBreathY));
                A.DrawSimpleWarningCircleAlpha(
                    c,
                    RaidSimulation.SpirazziBreathRules.WarnSize,
                    t,
                    RaidSimulation.SpirazziBreathRules.WarnMs / 1000f,
                    RaidSimulation.SpirazziBreathRules.WarnPostMs / 1000f,
                    0,
                    178f / 255f,
                    1f);

                if (t >= 1.54f)
                {
                    A.NfDraw("gm_sb_smoke03", t - 1.54f, p, 1, f, false);
                    A.NfDraw("gm_sb_wave", t - 1.54f, c, 1, f, false);
                }
            }
            // banner on the two gimmick successes (the 공략 가속 HUD line is DrawBakalAccelHud)
        }
    }
}
