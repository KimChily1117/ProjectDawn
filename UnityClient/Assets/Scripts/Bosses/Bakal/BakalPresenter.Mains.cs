using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-01 Bakal ORIGINAL main patterns, stage 3 (sim: RaidSimulation.BakalMainCore.cs / BakalMainsP1.cs / BakalMainsP2.cs / BakalMainObjects.cs).
    //  Draws, from BakalMainVar / BakalObj (both copied by DawnRaidTransport) only:
    //  * the pattern objects of the viewed room with their original action stacks (Resources/BakalOriginal "bko_m3_*" / "bko_ss_*",
    //    Tools/ImportBakalOriginal.py --stage3) and their [CREATE SIMPLE WARNING]s (DrawSimpleWarningCircle / Box);
    //  * the HUD: Bakal's [TARGET CASTING] screen gauge (DrawSourceScreenGauge, MonsterFace.img 2197 = 3197, String 7 name), each player's
    //    own [MY CASTING GAUGE] (soul looting, starter select) one row above it, the NUMBERSET value at UI 400 / 440, the [NOTICE] banner
    //    (Bakal_MonsterCutscene, as the dragons' notices) with the String 7 speech, the operator [BAKAL DIALOG MSG STYLE] box (String 8).
    //  Not drawn / not imported (flagged in the handoff): the NUMBERSET TagTournament_font + SoulCountAura.ani (the value is drawn as text),
    //   the party faces of USE PARTY FACE gauges (Bakal's face is used), minimap icons, chain lines (WarningFloor_LineBottom), the pump
    //   checkers' / clones' art (not in the cache), sounds. The WildCannonMap solo dummy is the owner's avatar (DrawAvatar, stand frame).
    //  No allocation in the draw path (texts are the sim's static table).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            static readonly string[] BkColor = { "blue", "violet", "red", "yellow" };
            static readonly string[][] BkMapEmblem = Bk3("bko_m3_mapemblem_"), BkMapEmblem2 = Bk3("bko_m3_mapemblem2_");

            static string[][] Bk3(string pre)
            {
                var a = new string[4][];

                for (int c = 0; c < 4; c++)
                {
                    a[c] = new[] { pre + BkColor[c] + "_start", pre + BkColor[c] + "_loop", pre + BkColor[c] + "_end" };
                }

                return a;
            }
            static readonly string[] BkUserEmblem =
            {
                "bko_m3_useremblem_blue_loop",
                "bko_m3_useremblem_violet_loop",
                "bko_m3_useremblem_red_loop",
                "bko_m3_useremblem_yellow_loop"
            };
            static readonly string[] BkUserEmblem2 =
            {
                "bko_m3_useremblem2_blue_loop",
                "bko_m3_useremblem2_violet_loop",
                "bko_m3_useremblem2_red_loop",
                "bko_m3_useremblem2_yellow_loop"
            };
            static readonly string[] BkBottomEmblem =
            {
                "bko_m3_bottomemblem_blue_loop",
                "bko_m3_bottomemblem_violet_loop",
                "bko_m3_bottomemblem_red_loop",
                "bko_m3_bottomemblem_yellow_loop"
            };

            // called from DrawBakalObjects for kinds >= 22
            void DrawBakalMainObject(
                int s,
                int k,
                ProjectDawn.Combat.RaidVector w,
                float z,
                float age,
                float e,
                int act,
                int dir,
                Vector2 at)
            {
                int p0 = A.sim.BakalObjGet(s, BakalObjRules.OP0);

                switch (k)
                {
                    case BakalMainRules3.Soldier:
                        {
                            if (A.sim.BakalObjGet(s, BakalObjRules.OP2) != 0)
                            {
                                DrawBakalSoldier2(s, age, e, act, dir, at);
                                break;
                            } // 2026-12-01 stage 4 fever soldiers (RaidDemoApp.BakalMainsRooms.cs)
                            string key = act == 9
                                ? "bko_ss_last"
                                : act == 1
                                    ? "bko_ss_attack_0"
                                    : act == 2 ? "bko_ss_attack_1" : act == 3 ? "bko_ss_attack_2" : "bko_ss_stay";
                            BkN(key, act == 0 ? age : e, at, 1, dir, act == 0);
                            break;
                        }
                    case BakalMainRules3.Soul:
                        BkN(
                            act == 0
                                ? "bko_m3_soul_start"
                                : act == 1
                                    ? "bko_m3_soul_loop"
                                    : act == 2 ? "bko_m3_soul_lock" : act == 3 ? "bko_m3_soul_end" : "bko_m3_soul_end_fail",
                            act == 0 ? age : e,
                            at,
                            1,
                            1,
                            act == 1 || act == 2);
                        break;
                    case BakalMainRules3.SoldierMaker:
                        BkN(
                            act == 0
                                ? "bko_m3_summonsoldiermaker_base"
                                : act == 1 ? "bko_m3_summonsoldiermaker_loop" : "bko_m3_summonsoldiermaker_end",
                            act == 0 ? age : e,
                            at,
                            1,
                            1,
                            act == 1);
                        break;
                    case BakalMainRules3.SoulMaker:
                        if (act == 0)
                        {
                            BkWarnCircle(w, 500, age - .16f, 1f, .2f);
                            BkF("bko_m3_summonsoulmaker_base", age, at, 1, 1, false);
                        }
                        else
                        {
                            BkF(
                                act == 1
                                    ? "bko_m3_summonsoulmaker_start"
                                    : act == 2 ? "bko_m3_summonsoulmaker_loop" : "bko_m3_summonsoulmaker_end",
                                e,
                                at,
                                1,
                                1,
                                act == 2);
                        }

                        break;
                    case BakalMainRules3.SwordSelect:
                        if (act == 0)
                        {
                            BkWarnCircle(w, 220, age, 1f, .07f);
                            BkF("bko_m3_pattern2_trigger_base", age, at, 1, 1, false);
                        }
                        else
                        {
                            BkF(
                                act == 1
                                    ? "bko_m3_pattern2_trigger_start"
                                    : act == 2 ? "bko_m3_pattern2_trigger_loop" : "bko_m3_pattern2_trigger_end",
                                e,
                                at,
                                1,
                                1,
                                act == 2);
                        }

                        break;
                    case BakalMainRules3.Colosseum1:
                        BkF(
                            age < 1.15f ? "bko_m3_colosseum_base" : "bko_m3_colosseum_loop",
                            age < 1.15f ? age : age - 1.15f,
                            at,
                            1,
                            1,
                            age >= 1.15f);
                        break;
                    case BakalMainRules3.SmallMeteor:
                        if (act == 0)
                        {
                            BkWarnBox(
                                w + new ProjectDawn.Combat.RaidVector(-(p0 == 2 ? 100 : 125) / BakalAiRules.PxX, 0),
                                1,
                                p0 == 2 ? 200 : 250,
                                100,
                                age,
                                1.2f,
                                .2f);
                            BkN("bko_m3_smallmeteoshower_base", age, at, 1, 1, false);
                        }
                        else
                        {
                            BkN("bko_m3_smallmeteoshower_exp", e, at, 1, 1, false);
                        }

                        break;
                    case BakalMainRules3.MeteorFollow:
                        if (act == 1)
                        {
                            BkWarnCircle(w, 190, (e * 1000f % 3000f) / 1000f, 3f, .2f);
                        }

                        BkN(
                            act == 0
                                ? "bko_m3_smallmeteoshower2_target_base"
                                : act == 1 ? "bko_m3_smallmeteoshower2_target_loop" : "bko_m3_smallmeteoshower2_target_end",
                            e,
                            at,
                            1,
                            1,
                            act == 1);
                        break;
                    case BakalMainRules3.MapEmblem:
                        {
                            int c = Mathf.Clamp(p0, 0, 3);
                            var keys = A.sim.BakalObjGet(s, BakalObjRules.OP1) == 2 ? BkMapEmblem2 : BkMapEmblem;
                            var top = A.ScreenAt(w, z);
                            BkN(keys[c][act == 0 ? 0 : act == 1 ? 1 : 2], act == 0 ? age : e, top, 1, 1, act == 1);

                            if (act == 1 && A.sim.BakalMainStat(BakalMainRules2.BmC0 + 6) == 1)
                            {
                                BkWarnCircle(
                                    w,
                                    500,
                                    (A.PresentationVisualTick - A.sim.BakalMainStat(BakalMainRules2.StepTick)) / 60f % 1.65f,
                                    1.5f,
                                    .15f);
                            }

                            break;
                        }
                    case BakalMainRules3.UserEmblem:
                        {
                            int c = Mathf.Clamp(p0, 0, 3);
                            var keys = A.sim.BakalObjGet(s, BakalObjRules.OP1) == 2 ? BkUserEmblem2 : BkUserEmblem;

                            if (act < 2)
                            {
                                BkN(keys[c], age, at, 1, 1, true);
                            }

                            break;
                        }
                    case BakalMainRules3.BottomEmblem:
                        if (act == 0)
                        {
                            BkF(BkBottomEmblem[Mathf.Clamp(p0, 0, 3)], age, at, 1, 1, true);
                        }

                        break;
                    case BakalMainRules3.EmblemBarrier:
                        {
                            bool p2 = p0 == 2;
                            BkN(
                                act == 1
                                    ? (p2 ? "bko_m3_p2emblembarrier_end" : "bko_m3_emblembarrier_end")
                                    : age < .6f
                                        ? (p2 ? "bko_m3_p2emblembarrier_start" : "bko_m3_emblembarrier_start")
                                        : (p2 ? "bko_m3_p2emblembarrier_loop" : "bko_m3_emblembarrier_loop"),
                                act == 1 ? e : age < .6f ? age : age - .6f,
                                at,
                                1,
                                1,
                                act == 0 && age >= .6f);
                            break;
                        }
                    case BakalMainRules3.MapPortal:
                        BkN(
                            act == 0 ? "bko_m3_mapportal_start" : act == 1 ? "bko_m3_mapportal_loop" : "bko_m3_mapportal_end",
                            e,
                            at,
                            1,
                            1,
                            act == 1);
                        break;
                    case BakalMainRules3.Bead:
                        BkN(
                            act == 0 ? "bko_m3_bead_loop" : act == 1 ? "bko_m3_bead_end" : "bko_m3_bead_exp",
                            act == 0 ? age : e,
                            A.ScreenAt(w, z),
                            1,
                            1,
                            act == 0);
                        break;
                    case BakalMainRules3.BeadMark:
                        BkN("bko_m3_beadmark_loop", age, at, 1, 1, true);
                        break;
                    case BakalMainRules3.BeadPrison:
                        BkN(
                            act == 0 ? (e < .5f ? "bko_m3_beadprison_start" : "bko_m3_beadprison_loop") : "bko_m3_beadprison_end",
                            act == 0 && e >= .5f ? e - .5f : e,
                            at,
                            1,
                            1,
                            act == 0 && e >= .5f);
                        break;
                    case BakalMainRules3.BigFireball:
                        BkN(act == 0 ? "bko_m3_bigfireball_base" : "bko_m3_bigfireball_loop", e, at, 1, 1, act == 1);
                        break;
                    case BakalMainRules3.FireballTarget:
                        BkN(
                            act == 0
                                ? "bko_m3_bigfireball_target_base"
                                : act == 1
                                    ? "bko_m3_bigfireball_target_start"
                                    : act == 2
                                        ? "bko_m3_bigfireball_target_loop"
                                        : act == 3 ? "bko_m3_bigfireball_target_end" : "bko_m3_bigfireball_target_fail",
                            e,
                            at,
                            1,
                            1,
                            act == 0 || act == 2);
                        break;
                    case BakalMainRules3.FlyingSoul:
                        BkN("bko_m3_summonsoldiersoul_base", age, at, 1, 1, false);
                        break;
                    case BakalMainRules3.SuperMeteor:
                        BkN(
                            act == 0
                                ? "bko_m3_p2supermeteo_loop"
                                : e < 1.5f ? "bko_m3_p2supermeteo_falling" : "bko_m3_p2supermeteo_explosion",
                            act == 0 ? age : e < 1.5f ? e : e - 1.5f,
                            at,
                            1,
                            1,
                            act == 0);
                        break;
                    case BakalMainRules3.Colosseum2:
                        BkF(
                            act == 3 ? "bko_m3_p2colosseum_end" : age < 1.15f ? "bko_m3_p2colosseum_base" : "bko_m3_p2colosseum_loop",
                            act == 3 ? e : age < 1.15f ? age : age - 1.15f,
                            at,
                            1,
                            1,
                            act != 3 && age >= 1.15f);
                        break;
                    case BakalMainRules3.ColStarter:
                        if (act == 0)
                        {
                            BkWarnCircle(w, 220, age, 1f, .07f);
                        }

                        BkF(
                            act == 0
                                ? "bko_m3_p2colosseumstarter_base"
                                : act == 1
                                    ? "bko_m3_p2colosseumstarter_loop"
                                    : act == 4 ? "bko_m3_p2colosseumstarter_follow_loop" : "bko_m3_p2colosseumstarter_barrior_loop",
                            act == 0 ? age : e,
                            at,
                            1,
                            1,
                            act != 0);
                        break;
                    case BakalMainRules3.WcmDummy:
                        {
                            int owner = A.sim.BakalObjGet(s, BakalObjRules.OOwner);
                            PlayerState op = null;

                            for (int i = 0; i < A.sim.Players.Count; i++)
                            {
                                if (A.sim.Players[i].Id == owner)
                                {
                                    op = A.sim.Players[i];
                                }
                            }

                            if (op != null && !bkFloorPass)
                            {
                                A.DrawAvatar(op.Look, 0, at, 1f, dir, Color.white);
                            }

                            BkN("bko_m3_p2grabtimer_loop", age, at, 1, 1, true);
                            break;
                        }
                    default:
                        DrawBakalMainObject4(s, k, w, z, age, e, act, dir, at, p0);
                        break; // 2026-12-01 stage 4 kinds 49.. (RaidDemoApp.BakalMainsRooms.cs)
                }
            }

            // ---- HUD ----
            void DrawBakalMainHud()
            {
                if (A.sim == null || A.sim.IsNabel || A.sim.InDragonBossRoom || A.sim.BakalMainVar == null || !A.sim.BakalBossHere)
                {
                    return;
                }

                var v = A.sim.BakalMainVar;
                float now = A.PresentationVisualTick;
                // Bakal's TARGET CASTING (reverse gauges count down)
                int kind = v[BakalMainRules2.CastKind], len = v[BakalMainRules2.CastLen];

                if (kind != 0 && len > 0)
                {
                    float t = Mathf.Clamp01((now - v[BakalMainRules2.CastStart]) * 1000f / 60f / len);

                    if (kind == BakalMainRules2.CastReverse)
                    {
                        t = 1 - t;
                    }

                    A.DrawSourceScreenGauge(3197, t, new Color32(255, 0, 0, 255), BakalMainRules2.Text(v[BakalMainRules2.CastText]));
                }

                // the local player's own MY CASTING GAUGE, one row above
                int seat = -1;

                for (int i = 0; i < A.sim.Players.Count; i++)
                {
                    if (A.sim.Players[i].Id == A.net.LocalPlayerId)
                    {
                        seat = i;
                    }
                }

                if (A.sim.BakalPersonalCast(seat, out float frac, out int ptext))
                {
                    var saved = GUI.matrix;
                    GUI.matrix = Matrix4x4.Translate(new Vector3(0, -48, 0)) * saved;
                    A.DrawSourceScreenGauge(3197, frac, new Color32(0, 255, 0, 255), BakalMainRules2.Text(ptext));
                    GUI.matrix = saved;
                }

                if (A.sim.BakalFireballCast(out int fbRoom, out float fbFrac) && fbRoom == A.ViewedRoom)
                {
                    var saved = GUI.matrix;
                    GUI.matrix = Matrix4x4.Translate(new Vector3(0, -96, 0)) * saved;
                    A.DrawSourceScreenGauge(3197, fbFrac, new Color32(255, 255, 255, 255), BakalMainRules2.Text(24));
                    GUI.matrix = saved;
                }

                // NUMBERSET (value only; TagTournament_font / SoulCountAura.ani not imported)
                if (v[BakalMainRules2.NumOn] != 0)
                {
                    var c = DnfUi(400, 440);
                    string txt = v[BakalMainRules2.NumVal].ToString();
                    A.Label(new Rect(c.x - 61, c.y + 1, 120, 30), txt, 24, Color.black, true, TextAnchor.UpperCenter);
                    A.Label(new Rect(c.x - 60, c.y, 120, 30), txt, 24, new Color32(255, 236, 170, 255), true, TextAnchor.UpperCenter);
                }

                // NOTICE (MonsterCutscene banner, 2000 ms + FADE OUT 500) and the operator dialog (5500 ms)
                int nt = v[BakalMainRules2.NoticeText];

                if (nt > 0)
                {
                    float age = (now - v[BakalMainRules2.NoticeTick]) / 60f;

                    if (age < 2.5f)
                    {
                        A.DrawDragonNotice(
                            new DgNotice { Dragon = -1, Frame = 3, At = 0, Time = 2f, Fade = .5f, Speech = BakalMainRules2.Text(nt) },
                            age);
                    }
                }

                int dt = v[BakalMainRules2.DialogText];

                if (dt > 0)
                {
                    float age = (now - v[BakalMainRules2.DialogTick]) / 60f;

                    if (age < 5.5f)
                    {
                        A.DrawDragonDialog(
                            new DgDialog
                            {
                                Dragon = -1,
                                At = 0,
                                Life = 5.5f,
                                Title = "",
                                Msg = BakalMainRules2.Text(dt).Replace("\\n", "\n")
                            },
                            age);
                    }
                }

                // the local player's damage buff (moment message <7::Bakal_damage_bonus> while it lasts)
                DrawBakalStage4Hud(seat, now); // 2026-12-01 stage 4 (RaidDemoApp.BakalMainsRooms.cs)
                if (seat >= 0 && A.sim.BakalFinalDamageOn(seat))
                {
                    var c = DnfUi(400, 150);
                    A.Label(
                        new Rect(c.x - 150, c.y, 300, 22),
                        BakalMainRules2.Text(21),
                        14,
                        new Color32(0, 255, 0, 255),
                        true,
                        TextAnchor.MiddleCenter);
                }
            }
        }
    }
}
