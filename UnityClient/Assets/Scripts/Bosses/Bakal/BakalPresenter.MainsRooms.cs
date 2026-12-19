using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-01 Bakal ORIGINAL stage 4 (sim: RaidSimulation.BakalMainsP2Rooms.cs): FarBreath / FeverTime objects and HUD, the fever soldiers.
    //  Art: Resources/BakalOriginal "bko_m4_*" / "bko_ss2_*" (Tools/ImportBakalOriginal.py --stage4, the original action stacks); warnings are the
    //  engine [CREATE SIMPLE WARNING]s (DrawSimpleWarningBox / Circle). The rotated ball warnings (ROTATE 80 / 100) are drawn axis-aligned (flagged).
    //  The [BAKAL FEVERTIME] engine gauge is not drawn (its look is 미확인); the fever race shows the local seat's record / goal as a number
    //  (as the NUMBERSET value). No allocation in the draw path.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            void DrawBakalMainObject4(
                int s,
                int k,
                ProjectDawn.Combat.RaidVector w,
                float z,
                float age,
                float e,
                int act,
                int dir,
                Vector2 at,
                int p0)
            {
                float px = BakalAiRules.PxX;

                switch (k)
                {
                    case BakalMainRules4.FbMeteor:
                        if (act == 0)
                        {
                            BkWarnCircle(w, 200, age, 2f, .1f);
                        }
                        else
                        {
                            BkF("bko_m4_fbmeteor_drop", e, at, 1, 1, false);
                            DrawFbMeteorFall(s, e, at, dir);
                        }
                        break;
                    case BakalMainRules4.FbBall:
                        {
                            if (act == 0)
                            {
                                int dx = A.sim.BakalObjGet(s, BakalObjRules.OP1), dy = A.sim.BakalObjGet(s, BakalObjRules.OP2);

                                if (p0 <= 2)
                                {
                                    float cx = dx + (p0 == 0 ? -80 : p0 == 2 ? 80 : 0);
                                    BkWarnBox(new ProjectDawn.Combat.RaidVector((cx - 200) / px, 0), 1, 400, 400, age, 2f, .5f);
                                }
                                else
                                {
                                    BkWarnBox(
                                        new ProjectDawn.Combat.RaidVector(-BakalMainRules4.FbOriginX / px, -dy / BakalAiRules.PxY),
                                        1,
                                        2000,
                                        200,
                                        age,
                                        2f,
                                        .5f);
                                }

                                DrawFbBallTrail(s, p0, age, e, act, dir);
                                BkN("bko_m4_ball_base", age, A.ScreenAt(w, z), 1, 1, true);
                            }
                            else if (p0 <= 2)
                            {
                                DrawFbBallTrail(s, p0, age, e, act, dir);
                                BkN("bko_m4_ball_down", e, A.ScreenAt(w, z), 1, 1, true);
                            }

                            break;
                        }
                    case BakalMainRules4.FbSpread:
                        BkN(p0 == 1 ? "bko_m4_spread_r" : "bko_m4_spread_l", age, at, 1, 1, false);
                        break;
                    case BakalMainRules4.FbLandCrash:
                        if (act == 0)
                        {
                            BkWarnCircle(w, 650, age, 2.4f, .3f);
                        }
                        else
                        {
                            BkN("bko_m4_landcrash", e, at, 1, 1, false);
                        }

                        break;
                    case BakalMainRules4.FvWave:
                        if (act == 1)
                        {
                            BkN("bko_m4_wave_start", e, at, 1, dir, false);
                        }
                        else if (act == 2)
                        {
                            BkN(dir < 0 ? "bko_m4_wave_l" : "bko_m4_wave_r", e, at, 1, 1, true);
                        }

                        break;
                    case BakalMainRules4.FvField:
                        BkF(
                            act == 3
                                ? "bko_m4_field_wait"
                                : act == 0 ? "bko_m4_field_start" : act == 1 ? "bko_m4_field_loop" : "bko_m4_field_end",
                            e,
                            at,
                            1,
                            1,
                            act == 1 || act == 3);
                        break;
                    case BakalMainRules4.FvBundle:
                        BkF(
                            act == 0
                                ? (p0 == 2 ? "bko_m4_bundle_start_2" : "bko_m4_bundle_start_1")
                                : act == 1
                                    ? (p0 == 2 ? "bko_m4_bundle_loop_2" : "bko_m4_bundle_loop_1")
                                    : (p0 == 2 ? "bko_m4_bundle_end_2" : "bko_m4_bundle_end_1"),
                            e,
                            at,
                            1,
                            dir,
                            act == 1);
                        break;
                    case BakalMainRules4.FvMeteor:
                        if (act == 0)
                        {
                            BkWarnCircle(w, 200, e, 1f, .1f);
                        }
                        else if (act == 2)
                        {
                            if (e >= 20f)
                            {
                                BkWarnCircle(w, 200, e - 20f, 1f, .2f);
                            }
                        }
                        else
                        {
                            BkN("bko_m4_smallmeteor_drop", e, at, 1, 1, false);
                        }

                        break;
                    case BakalMainRules4.FvArea:
                        if (act == 1)
                        {
                            BkF("bko_m4_area_attack", e, at, 1, 1, false);
                        }

                        break;
                    case BakalMainRules4.FvSoul:
                        BkN(age < .5f ? "bko_m4_soul_start" : "bko_m4_soul_loop", age < .5f ? age : age - .5f, at, 1, 1, age >= .5f);
                        break;
                }
            }

            // ---- 2026-12-07 (user: "기존 메테오 모양이 아니네?"): the FarBreath meteor / fireball animation objects (Research/bakal-patterns-20261130/METEOR-SHAPE-20261207.md) ----
            //  farbreathmeteor Drop.act f0 creates SmallMeteor_02 (MeteorD = the falling meteor; POS PARENT 0 PARENT 0 MAP 0, DIRECTION TYPE RANDOM,
            //  ROTATE BY DEGREE legacyRandom(0, 20)) and SmallMeteor_03 (+ ALS 04..07, ExplosionA; FOLLOW PARENT DIRECTION). Neither has [DRAW LAYER]
            //  (= NORMAL), so they stay in the cover pass while the [bottom] object's own crack (bko_m4_fbmeteor_drop) is in the floor pass.
            //  The random picks are a fixed hash of the object's slot and birth tick (same on every client, stable across frames).
            //  Rotation sign: positive = counter-clockwise on screen, applied after the left / right mirror (Research/hit-sync-20261201/ANIMA2-NORMAL-KICK-CLIENT.md 3-4).
            static uint BkHash(int a, int b)
            {
                uint h = (uint)a * 2654435761u ^ (uint)b * 2246822519u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return h;
            }

            void DrawFbMeteorFall(int s, float e, Vector2 at, int dir)
            {
                if (bkFloorPass)
                {
                    return;
                }

                uint h = BkHash(A.sim.BakalObjGet(s, BakalObjRules.OBorn), s);
                int facing = (h & 1u) == 0 ? 1 : -1;
                float deg = (h >> 1) % 20u;
                var saved = GUI.matrix;
                RotateLocal(-deg, at);
                A.NfDraw("bko_m4_fbmeteor_fall", e, at, 1, facing, false);
                GUI.matrix = saved;
                A.NfDraw("bko_m4_fbmeteor_exp", e, at, 1, dir, false);
            }
            //  farbreathball trail: Base.act CHECK TIME 100 and VerticalDown.act CHECK TIME 120 each raise o:scale_var by 0.03 (from 0.5, max 3.0) and
            //  create BreathB_00.ani (bko_m4_ball_trail, 1260 ms, no loop) at the ball's position of that moment ([POS] PARENT, no FOLLOWING), [SCALE]
            //  o:scale_var, [ROTATE BY RADIAN] random(360), FOLLOW PARENT DIRECTION, DESTROY WHEN PARENT DIE (drawn only while the ball is drawn).
            //  HorizonSpread.act (types 3 / 4 after landing) creates none. Positions follow the sim's flight (RaidSimulation.BakalMainsP2Rooms.cs FbBall):
            //  the flight start (OCX / OCY, overwritten at landing) is kept per slot from the flight frames.
            //  Not applied: Base.act [OBJECT SCALE] 3.0 'flying_time - 500' 10000 100 (meaning 미확인, spec U9). The puffs' CLOSEBACK / LEVEL 1 layers are
            //  drawn just before the ball in the same pass.
            readonly int[] fbBallBorn = new int[BakalObjRules.Cap];
            readonly float[] fbBallSx = new float[BakalObjRules.Cap], fbBallSy = new float[BakalObjRules.Cap];
            readonly bool[] fbBallHas = new bool[BakalObjRules.Cap];
            const int FbTrailBase = 19; // Base.act CHECK TIME 100 inside the 2000 ms flight: 100 .. 1900 ms
            void DrawFbBallTrail(int s, int type, float age, float e, int act, int dir)
            {
                if (bkFloorPass)
                {
                    return;
                }

                int born = A.sim.BakalObjGet(s, BakalObjRules.OBorn);

                if (act == 0)
                {
                    fbBallBorn[s] = born;
                    fbBallHas[s] = true;
                    fbBallSx[s] = A.sim.BakalObjGet(s, BakalObjRules.OCX) / (float)BakalObjRules.Fx;
                    fbBallSy[s] = A.sim.BakalObjGet(s, BakalObjRules.OCY) / (float)BakalObjRules.Fx;
                }

                bool start = fbBallHas[s] && fbBallBorn[s] == born;
                float dx = A.sim.BakalObjGet(
                    s,
                    BakalObjRules.OP1),
                    dy = A.sim.BakalObjGet(s, BakalObjRules.OP2),
                    apex = A.sim.BakalObjGet(s, BakalObjRules.OP3);
                float ageMs = age * 1000f, actAt = act == 0 ? float.MaxValue : ageMs - e * 1000f;

                if (start)
                {
                    for (int k = 1; k <= FbTrailBase; k++)
                    {
                        float tk = 100f * k;

                        if (tk > ageMs || tk >= actAt)
                        {
                            break;
                        }

                        float pa = (ageMs - tk) / 1000f;

                        if (pa >= 1.26f)
                        {
                            continue;
                        }

                        float u = tk / 2000f, x, y, zz;

                        if (type <= 2)
                        {
                            x = fbBallSx[s] + (dx - fbBallSx[s]) * u;
                            y = fbBallSy[s] + (dy - fbBallSy[s]) * u;
                            zz = 380 + (60 - 380) * u;
                        }
                        else
                        {
                            float a = 2 * u - u * u;
                            x = fbBallSx[s] + (dx - fbBallSx[s]) * a;
                            y = fbBallSy[s] + (dy - fbBallSy[s]) * a;
                            zz = 380 * (1 - u) + (int)(Mathf.Sin(Mathf.PI * u) * apex);
                        }

                        DrawFbPuff(s, born, k, pa, x, y, zz, Mathf.Min(.5f + .03f * k, 3f), dir);
                    }
                }

                if (act != 0 && type <= 2)
                {
                    float shift = type == 0 ? -150 : type == 2 ? 150 : 0;

                    for (int j = 1; j <= 8; j++)
                    {
                        float ej = 120f * j;

                        if (ej > e * 1000f)
                        {
                            break;
                        }

                        float pa = e - ej / 1000f;

                        if (pa >= 1.26f)
                        {
                            continue;
                        }

                        float u = ej / 1000f;
                        DrawFbPuff(
                            s,
                            born,
                            FbTrailBase + j,
                            pa,
                            dx + shift * u,
                            dy + 570 * u,
                            60 * (1 - u),
                            Mathf.Min(.5f + .03f * (FbTrailBase + j), 3f),
                            dir);
                    }
                }
            }

            void DrawFbPuff(int s, int born, int n, float pa, float x, float y, float zz, float scale, int dir)
            {
                var p = A.ScreenAt(RaidSimulation.BakalWorld(x, y), zz);
                float deg = (BkHash(born * 64 + n, s) % 360u) * Mathf.Rad2Deg % 360f; // random(360) radians
                var saved = GUI.matrix;
                RotateLocal(-deg, p);
                A.NfDraw("bko_m4_ball_trail", pa, p, scale, dir, false);
                GUI.matrix = saved;
            }

            void DrawBakalSoldier2(int s, float age, float e, int act, int dir, Vector2 at)
            {
                bool special = A.sim.BakalObjGet(s, BakalObjRules.OP2) == 2;
                string key = act == 8
                    ? (e < 1.3f ? "bko_ss2_etc_incoming_1" : "bko_ss2_etc_incoming_1_2")
                    : act == 9
                        ? (special ? "bko_ss2_last_special" : "bko_ss2_last")
                        : act == 1 ? "bko_ss2_attack_0" : act == 3 ? "bko_ss2_attack_2" : "bko_ss2_stay";
                BkN(key, act == 8 && e >= 1.3f ? e - 1.3f : act == 0 ? age : e, at, 1, dir, act == 0);
            }

            // FarBreath count (pattern UI farbreath_count, <7::Bakal_Farbreath_count>), the fever race number and the fever / soul buff moment texts
            void DrawBakalStage4Hud(int seat, float now)
            {
                var v = A.sim.BakalMainVar;

                if (v[BakalMainRules2.NumOn] != 0 && v[BakalMainRules2.NumKind] == BakalMainRules4.NumFarBreath)
                {
                    var c = DnfUi(400, 110);
                    A.Label(
                        new Rect(c.x - 150, c.y, 300, 22),
                        BakalMainRules2.Text(34),
                        15,
                        new Color32(255, 120, 80, 255),
                        true,
                        TextAnchor.MiddleCenter);
                }

                if (A.sim.BakalFeverMode && seat >= 0 && A.sim.BakalFeverGoal > 0)
                {
                    var c = DnfUi(400, 470);
                    int pct = Mathf.Clamp(Mathf.FloorToInt(A.sim.BakalFeverRecord(seat) * 100f / A.sim.BakalFeverGoal), 0, 100);
                    A.Label(new Rect(c.x - 60, c.y, 120, 26), pct + "%", 20, new Color32(255, 236, 170, 255), true, TextAnchor.UpperCenter);
                }

                if (seat >= 0 && seat < 4 && v[BakalMainRules2.PFeverUntil + seat] > now)
                {
                    var c = DnfUi(400, 170);
                    A.Label(
                        new Rect(c.x - 150, c.y, 300, 22),
                        BakalMainRules2.Text(43).Replace("%d%", "60%"),
                        14,
                        new Color32(0, 255, 0, 255),
                        true,
                        TextAnchor.MiddleCenter);
                }
            }
        }
    }
}
