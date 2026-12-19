using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-30 Bakal ORIGINAL patterns, stage 2 (sim: RaidSimulation.BakalObjects.cs / BakalAi2.cs). Draws, for the viewed room only:
    //  * every live passive object with its original art (Resources/BakalOriginal, Tools/ImportBakalOriginal.py: nf_exp / fp1_exp / fp2_exp(+bottom) /
    //    fbs_* / bsf1_* / bsf2_* / dpb / bstone / bse_exp / mark_* / meteor / meteor2 / meteor3 / meteor_bottom / meteor_floor / fb_* / tm_*) at the
    //    object's own action clock, and its [CREATE SIMPLE WARNING] with the original SimpleWarning layers (DrawSimpleWarningBox / Circle):
    //    SIZE w 0 -> circle of diameter w; w x h without [TYPE] -> BOX (stage-1 reading, U7 / U2 미확인).
    //  * the animation objects an action creates (DrawBakalActionObjects, called from the body draw) at their frame.
    //  Makers / movers (fire_maker_*, breathesideexpmovement) are dummies in the original (dummy.ani / move.ani) and are not drawn.
    //  The self-drawn room-meteor visuals (mark ellipse / countdown / banner, the 9 x 3 fire-sea grid, the RoomBurn rectangle) no longer appear
    //  in the Bakal fight: the sim never creates MarkTargets / RoomFires / RoomBurn there (RaidSimulation.Rooms.cs BakalOriginalMeteor).
    //  Reads only BakalObj / BakalAiVar (copied by DawnRaidTransport). No allocation in the draw path.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
          // 2026-12-07 (user: "바칼 불바다 되었을 때 몬스터가 가려지는 이슈 ... 레이어 뒤쪽으로"): the original draw layers. DrawBakalObjects runs twice:
          //  * floor pass (DrawBakalObjectsFloor, ground band of DrawGame, under every actor): the pictures the original draws on the BOTTOM layer --
          //    objects whose .obj says [layer] [bottom] (firebottom = the CastMeteo fire sea x3, firebottomsmall, bottomstonefire p1 / p2, dashpunchbottom,
          //    colosseum p1 / p2, colosseumstarter, summonsoulmaker, pattern2_trigger, bottomemblem, farbreathmeteor, fevertime flamefield / flamefieldbundle /
          //    areaattackobject) and the [CREATE ANIMATION OBJECT]s with [DRAW LAYER] BOTTOM (summonmeteo BakalMeteor_00 = meteor_bottom, p2 firepillar
          //    BakalStompExplosion_00 = fp2_exp_bottom, targetmeteor Explosion_01 = tm_exp_bottom). Evidence: Research/bakal-patterns-20261130/LAYER-FIRE-SEA-20261207.md.
          //  * cover pass (DrawBakalObjects, Warnings section): everything else ([layer] [normal] objects, SIMPLE WARNINGs), unchanged.
          //  The fire floors' own [CREATE ANIMATION OBJECT] BakalEmber_04 / DashAttack03BottomFire_06 (no [DRAW LAYER] = NORMAL) are y-sorted with the
          //  actors (DrawBakalEmbersTo, actor band) at their object's y.
            bool bkFloorPass;

            void DrawBakalObjectsFloor()
            {
                bkFloorPass = true;

                try
                {
                    DrawBakalObjects();
                }
                finally
                {
                    bkFloorPass = false;
                }
            }

            bool BkF(
                string id,
                float age,
                Vector2 point,
                float sourceScale,
                int facing,
                bool loop) => bkFloorPass && A.NfDraw(id, age, point, sourceScale, facing, loop); // BOTTOM layer picture
            bool BkN(
                string id,
                float age,
                Vector2 point,
                float sourceScale,
                int facing,
                bool loop) => !bkFloorPass && A.NfDraw(id, age, point, sourceScale, facing, loop); // NORMAL / COVER picture (cover pass)
            // The shared draw passes run in the forest too. Do not enqueue the
            // entire Bakal manifest just because its object array is allocated.
            bool SkipBakalObjects() => A.sim == null || A.sim.IsNabel || A.sim.IsErgon ||
                (A.streamActive && A.sim.IsTraining) || A.sim.InDragonBossRoom || A.sim.BakalObj == null;

            void DrawBakalObjects()
            {
                if (SkipBakalObjects())
                {
                    return;
                }

                LoadBakalOriginal();

                if (!bakalOriginalOk)
                {
                    return;
                }

                float tick = A.PresentationVisualTick;

                for (int s = 0; s < BakalObjRules.Cap; s++)
                {
                    int k = A.sim.BakalObjKind(s);

                    if (k == 0 || A.sim.BakalObjGet(s, BakalObjRules.ORoom) != A.ViewedRoom)
                    {
                        continue;
                    }

                    var w = A.sim.BakalObjWorld(s);
                    float z = A.sim.BakalObjGet(s, BakalObjRules.OZ) / (float)BakalObjRules.Fx;
                    float age = Mathf.Max(0, A.sim.BakalObjAgeMs(s, tick) / 1000f), e = Mathf.Max(0, A.sim.BakalObjActMs(s, tick) / 1000f);
                    int act = A.sim.BakalObjGet(s, BakalObjRules.OAct), dir = A.sim.BakalObjGet(s, BakalObjRules.ODir);
                    var at = A.ScreenAt(w, z);

                    switch (k)
                    {
                        case BakalObjRules.Fire1:
                        case BakalObjRules.Fire2:
                        case BakalObjRules.Step:
                        case BakalObjRules.Pillar1:
                            {
                                float size = k == BakalObjRules.Pillar1
                                    ? 1f
                                    : Mathf.Max(.1f, A.sim.BakalObjGet(s, BakalObjRules.OP0) / 1000f);

                                if (k == BakalObjRules.Step)
                                {
                                    size = .8f;
                                }

                                if (act == 0)
                                {
                                    float ww = k == BakalObjRules.Pillar1 ? 250 : 200 * size,
                                        time = k == BakalObjRules.Step
                                        ? .4f
                                        : k == BakalObjRules.Pillar1 ? 1.3f : 1f;
                                    BkWarnBox(w, dir, ww, 100, age, time, .2f);
                                }
                                else
                                {
                                    BkN(
                                        k == BakalObjRules.Pillar1 ? "bko_fp1_exp" : "bko_nf_exp",
                                        e,
                                        at,
                                        k == BakalObjRules.Pillar1 ? 1f : size,
                                        dir,
                                        false);
                                }

                                break;
                            }
                        case BakalObjRules.Pillar2:
                            if (act == 0)
                            {
                                BkWarnBox(
                                    w,
                                    dir,
                                    200,
                                    100,
                                    age,
                                    Mathf.Max(.05f, (A.sim.BakalObjGet(s, BakalObjRules.OP0) - 200) / 1000f),
                                    .2f);
                            }
                            else
                            {
                                BkF("bko_fp2_exp_bottom", e, at, 1, dir, false);
                                BkN("bko_fp2_exp", e, at, 1, dir, false);
                            }
                            break;
                        case BakalObjRules.FireSmall:
                            BkF(act == 0 ? "bko_fbs_base" : act == 1 ? "bko_fbs_loop" : "bko_fbs_end", e, at, 1, dir, act == 1);
                            break;
                        case BakalObjRules.StoneFire1:
                            BkF(act == 0 ? "bko_bsf1_base" : act == 1 ? "bko_bsf1_loop" : "bko_bsf1_end", e, at, 1, dir, act == 1);
                            break;
                        case BakalObjRules.StoneFire2:
                            BkF(act == 0 ? "bko_bsf2_base" : act == 1 ? "bko_bsf2_loop" : "bko_bsf2_end", e, at, 1, dir, act == 1);
                            break;
                        case BakalObjRules.DashBottom:
                            BkF("bko_dpb", age, at, 1, dir, false);
                            break;
                        case BakalObjRules.Stone:
                            BkN("bko_bstone", age, at, 1, dir, false);
                            break;
                        case BakalObjRules.BreathExp:
                            if (act == 0)
                            {
                                BkWarnCircle(w, 200, age, .5f, .2f);
                            }
                            else
                            {
                                BkN("bko_bse_exp", e, at, 1, dir, false);
                            }

                            break;
                        case BakalObjRules.Mark:
                            if (act == 0)
                            {
                                BkN("bko_mark_base", e, at, 1, 1, false);
                            }
                            else if (act == 1)
                            {
                                BkN("bko_mark_circle", e, at, 1, 1, true);
                                BkN("bko_mark_loop", e, at, 1, 1, true);
                                BkWarnCircle(w, 200, e, A.sim.BakalObjGet(s, BakalObjRules.OP1) / 1000f, 0f);
                            }
                            else
                            {
                                BkN("bko_mark_end", e, at, 1, 1, false);
                            }

                            break;
                        case BakalObjRules.Meteor:
                            {
                                int v = A.sim.BakalObjGet(s, BakalObjRules.OP1);
                                float hit = BakalObjRules.MeteorHitMs(v) / 1000f;

                                if (act == 0)
                                {
                                    BkWarnCircle(w, BakalObjRules.MeteorWarnPx(v), age, BakalObjRules.MeteorWarnMs(v) / 1000f, .2f);
                                    BkN(v == 2 ? "bko_meteor2" : v == 3 ? "bko_meteor3" : "bko_meteor", age, at, 1, 1, false);
                                }

                                if (age >= hit)
                                {
                                    BkF("bko_meteor_bottom", age - hit, at, 1, 1, false);

                                    // summonmeteo f4: 3 x firebottom 109105643 at the map centre (= the room origin) and +-600 (Base 680 ms -> Loop)
                                    for (int i = -1; i <= 1; i++)
                                    {
                                        var fp = A.ScreenAt(new ProjectDawn.Combat.RaidVector(i * 600f / BakalAiRules.PxX, 0f), 0);
                                        float t = age - hit;
                                        BkF(t < .68f ? "bko_fb_base" : "bko_fb_loop", t < .68f ? t : t - .68f, fp, 1, 1, t >= .68f);
                                    }
                                }

                                if (act == 1)
                                {
                                    BkN("bko_meteor_floor", e, at, 1, 1, true);
                                }

                                break;
                            }
                        case BakalObjRules.TargetMeteor:
                            {
                                var dest = RaidSimulation.BakalWorld(
                                    A.sim.BakalObjGet(s, BakalObjRules.OP0) / (float)BakalObjRules.Fx,
                                    A.sim.BakalObjGet(s, BakalObjRules.OP1) / (float)BakalObjRules.Fx);
                                BkWarnCircle(
                                    dest,
                                    440,
                                    age,
                                    3f,
                                    .3f); // meteospawner B21 at the destination (no TYPE 440 x 100; the hit is DISTANCE < 220 -> drawn as the 440 circle)
                                if (act == 0)
                                {
                                    BkN("bko_tm_start", e, at, 1, 1, false);
                                }
                                else if (act == 1)
                                {
                                    BkN("bko_tm_loop", e, at, 1, 1, false);
                                }
                                else
                                {
                                    var dp = A.ScreenAt(dest, 0);
                                    BkF("bko_tm_exp_bottom", e, dp, 1, 1, false);
                                    BkN("bko_tm_exp", e, dp, 1, 1, false);
                                }

                                break;
                            }
                        default:
                            DrawBakalMainObject(s, k, w, z, age, e, act, dir, at);
                            break; // 2026-12-01 stage 3 main-pattern objects (RaidDemoApp.BakalMains.cs)
                    }
                }
            }
            // ---- NORMAL-layer animation objects of the [bottom] fire floors, y-sorted with the actors (actor band of DrawGame) ----
            //  firebottom / firebottomsmall / bottomstonefire Base / Loop / End.act each create BakalEmber_04.ani ([POS] TARGET 0 TARGET 0 PARENT 0) and
            //  dashpunchbottom Base.act DashAttack03BottomFire_06.ani, all without [DRAW LAYER] (= NORMAL: Research/hit-sync-20261201/ANIMA2-NORMAL-KICK-CLIENT.md
            //  reading 6). They play on the same clocks the fused pictures used before 2026-12-07 (only the layer changed). An entry at the same y as an actor
            //  is drawn after it (objects are appended after the characters, stable y sort: RaidDemoApp.PlayableJobEffects.cs DrawJobSummonsTo).
            const int BkEmberCap = BakalObjRules.Cap * 3;
            readonly int[] bkEmberSlot = new int[BkEmberCap], bkEmberSub = new int[BkEmberCap];
            readonly float[] bkEmberY = new float[BkEmberCap];
            int bkEmberCount, bkEmberNext;

            void BeginBakalEmbers()
            {
                bkEmberCount = bkEmberNext = 0;

                if (SkipBakalObjects())
                {
                    return;
                }

                LoadBakalOriginal();

                if (!bakalOriginalOk)
                {
                    return;
                }

                float tick = A.PresentationVisualTick;

                for (int s = 0; s < BakalObjRules.Cap; s++)
                {
                    int k = A.sim.BakalObjKind(s);

                    if (k == 0 || A.sim.BakalObjGet(s, BakalObjRules.ORoom) != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (k == BakalObjRules.FireSmall
                        || k == BakalObjRules.StoneFire1
                        || k == BakalObjRules.StoneFire2
                        || k == BakalObjRules.DashBottom)
                    {
                        BkEmberAdd(s, 0, A.sim.BakalObjWorld(s).y);
                    }
                    else if (k == BakalObjRules.Meteor)
                    {
                        float age = Mathf.Max(0, A.sim.BakalObjAgeMs(s, tick) / 1000f);

                        if (age >= BakalObjRules.MeteorHitMs(A.sim.BakalObjGet(s, BakalObjRules.OP1)) / 1000f)
                        {
                            for (int i = -1; i <= 1; i++)
                            {
                                BkEmberAdd(s, i, 0f); // the three firebottoms sit on the room origin's y
                            }
                        }
                    }
                }
            }

            void BkEmberAdd(int s, int sub, float y)
            {
                if (bkEmberCount >= BkEmberCap)
                {
                    return;
                }

                int j = bkEmberCount++;

                while (j > 0 && bkEmberY[j - 1] < y)
                {
                    bkEmberSlot[j] = bkEmberSlot[j - 1];
                    bkEmberSub[j] = bkEmberSub[j - 1];
                    bkEmberY[j] = bkEmberY[j - 1];
                    j--;
                } // descending y = the actors' order; stable
                bkEmberSlot[j] = s;
                bkEmberSub[j] = sub;
                bkEmberY[j] = y;
            }

            void DrawBakalEmbersTo(float y)
            {
                while (bkEmberNext < bkEmberCount && bkEmberY[bkEmberNext] > y)
                {
                    int n = bkEmberNext++;
                    using (ProjectDawn.View.ActorPass.Actor(ProjectDawn.View.ActorKind.Structure, BkEmberSlotBase + n))
                    using (A.FxSlow())
                    {
                        DrawBakalEmber(bkEmberSlot[n], bkEmberSub[n]);
                    }
                }
            }
            const int BkEmberSlotBase = 1 << 16; // ActorPass slots apart from the Eldir structures' (their draw index)
            void DrawBakalEmber(int s, int sub)
            {
                float tick = A.PresentationVisualTick;
                int k = A.sim.BakalObjKind(s);
                var w = A.sim.BakalObjWorld(s);
                float z = A.sim.BakalObjGet(s, BakalObjRules.OZ) / (float)BakalObjRules.Fx;
                float age = Mathf.Max(0, A.sim.BakalObjAgeMs(s, tick) / 1000f), e = Mathf.Max(0, A.sim.BakalObjActMs(s, tick) / 1000f);
                int act = A.sim.BakalObjGet(s, BakalObjRules.OAct), dir = A.sim.BakalObjGet(s, BakalObjRules.ODir);
                var at = A.ScreenAt(w, z);

                switch (k)
                {
                    case BakalObjRules.FireSmall:
                        BkFoot(at);
                        A.NfDraw(act == 0 ? "bko_fbs_base_e" : act == 1 ? "bko_fbs_loop_e" : "bko_fbs_end_e", e, at, 1, dir, act == 1);
                        break;
                    case BakalObjRules.StoneFire1:
                        BkFoot(at);
                        A.NfDraw(act == 0 ? "bko_bsf1_base_e" : act == 1 ? "bko_bsf1_loop_e" : "bko_bsf1_end_e", e, at, 1, dir, act == 1);
                        break;
                    case BakalObjRules.StoneFire2:
                        BkFoot(at);
                        A.NfDraw(act == 0 ? "bko_bsf2_base_e" : act == 1 ? "bko_bsf2_loop_e" : "bko_bsf2_end_e", e, at, 1, dir, act == 1);
                        break;
                    case BakalObjRules.DashBottom:
                        BkFoot(at);
                        A.NfDraw("bko_dpb_e", age, at, 1, dir, false);
                        break;
                    case BakalObjRules.Meteor:
                        {
                            float t = age - BakalObjRules.MeteorHitMs(A.sim.BakalObjGet(s, BakalObjRules.OP1)) / 1000f;

                            if (t < 0)
                            {
                                break;
                            }

                            var fp = A.ScreenAt(new ProjectDawn.Combat.RaidVector(sub * 600f / BakalAiRules.PxX, 0f), 0);
                            BkFoot(fp);
                            A.NfDraw(t < .68f ? "bko_fb_base_e" : "bko_fb_loop_e", t < .68f ? t : t - .68f, fp, 1, 1, t >= .68f);
                            break;
                        }
                }
            }

            void BkFoot(Vector2 at)
            {
                if (ProjectDawn.View.ActorPass.Active != null)
                {
                    ProjectDawn.View.ActorPass.Foot(at);
                }
            }

            void BkWarnBox(ProjectDawn.Combat.RaidVector origin, int dir, float w, float h, float age, float time, float post)
            {
                if (bkFloorPass || age < 0 || age > time + post)
                {
                    return;
                }

                var c = origin + new ProjectDawn.Combat.RaidVector(dir * w * .5f / BakalAiRules.PxX, 0f);
                var at = A.ScreenAt(c, 0);
                var saved = A.MapSpace(at);
                A.DrawSimpleWarningBox(at, w, h, age, time, post, 0);
                GUI.matrix = saved;
            }

            void BkWarnCircle(ProjectDawn.Combat.RaidVector centre, float diameter, float age, float time, float post)
            {
                if (bkFloorPass || age < 0 || age > time + post)
                {
                    return;
                }

                var at = A.ScreenAt(centre, 0);
                var saved = A.MapSpace(at);
                A.DrawSimpleWarningCircle(at, diameter, age, time, post, 0);
                GUI.matrix = saved;
            }

            // [CREATE ANIMATION OBJECT]s of the stage-2 actions, at the frame that creates them (clip time t, s)
            void DrawBakalActionObjects(string key, float t, RaidDamageBoxes.Clip c, Vector2 foot, int f)
            {
                float F(int n) => n < c.Frames ? c.StartMs[n] / 1000f : c.TotalMs / 1000f;

                switch (key)
                {
                    case "p1_dashpunch1":
                        A.NfDraw("bko_dp1_stomp", t, foot, 1, f, false);
                        if (t >= F(8))
                        {
                            A.NfDraw("bko_dp1_floorwave", t - F(8), foot, 1, f, false);
                        }

                        break;
                    case "p2_tbreath1":
                        if (t >= F(24))
                        {
                            A.NfDraw("bko_tb1_stomp", t - F(24), foot, 1, f, false);
                        }

                        break;
                    case "p2_tbreath12":
                    case "p2_breath":
                        if (t >= F(10))
                        {
                            A.NfDraw("bko_tb12_burst", t - F(10), foot, 1, f, false);
                        }

                        break;
                    case "p2_cannon1":
                        if (t >= F(14))
                        {
                            A.NfDraw("bko_wc_start", t - F(14), foot, 1, f, false);
                        }

                        break;
                    case "p2_jump":
                        if (t >= F(2))
                        {
                            A.NfDraw("bko_wc_start", t - F(2), foot, 1, f, false);
                        }

                        break;
                    case "p2_cannon12":
                        if (t >= F(7))
                        {
                            A.NfDraw("bko_wc_counter", t - F(7), foot, 1, f, false);
                        }

                        break;
                    case "p2_jumpland":
                        if (t >= F(2))
                        {
                            A.NfDraw("bko_jump_land", t - F(2), foot, 1, f, false);
                        }

                        break;
                }
            }
        }
    }
}
