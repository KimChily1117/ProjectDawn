using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v199: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Dril_Drop group (server RaidSimulation.ProtoDrilDrop.cs; spec
    //  Research/prototype-ai-20261115/DRIL-DROP-SPEC.md 2-6 and 10, NORMAL-SLASH-SPEC.md). Draws only what the server syncs: the clock zone
    //  ProtoNsClock (SourceAction 60 + action: 0 Attack_On, 1 / 2 / 3 Dril_Drop_0 / 1 / 2, 4 Drill_Drop_Parry, 5 Attack_Off; Facing; Offset = (boss
    //  z px, Parrying_Attack); Age -- every _1 re-entry is a new clock), the event ProtoDrillDash (Dash_Angle deg, positive = screen up, at the
    //  dash start) and the EldirObjects kinds ProtoDrillLine / ProtoDrillCircle / ProtoDrillCrack (pulse_bullet = ProtoPulseBullet, drawn by the
    //  v194 code). Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/proto-drildrop-20261115/stages.json, 35 stages, ids
    //  pdd_*; Attack_On / Off, Dash_Effect BoostUpSmoke_00 and JustFrameEffect Counter_Effect_00 / _Cover_00 / BoostEndSmoke_00 are the v194 pns_*
    //  (action/464613-464615, 464647, pobj/580428-580432).
    //   body    the actions' BASE ANIs dril_drop_0 / 1 / 2 / parry on the clock's age (original frame order / DELAY / IMAGE POS), at the boss's
    //           floor point lifted by the synced z (Pre's Stay.ani is never a clock action: Pre changes action on its frame 0).
    //   _0      f3 (1700) BoostUp_Drill_00 + BoostUpSmoke_00 (TARGET 0 -1 MAP 0, MY DIRECTION); f7 (2150) CloakSpinBHit_Slash (TARGET 0 1 0,
    //           follows); f11 (2470) Drop_Effect DrillDropB_01 (follows) until f15 deletes it; f15 (2690) Drill_Effect DrillDropC_02 (follows) until
    //           f34 (3890) deletes it, DriilStartHit_01 (TARGET 0 1 0); T5 [CHECK TIME] o:Drill_Term while it runs (2690-3650) DriilMoveDust_00.
    //   _1      f7 (820) Drop_Effect_0 DrillDropA_01 (follows) until f8; f8 (920) Drop_Effect DrillDropB_01 (follows) until f11; f11 (1100)
    //           DriilStartHit_01, Drill_Effect DrillDropC_02 until f30 (2300); T3 (1100-2060) DriilMoveDust_00 every o:Drill_Term.
    //   _2      f11 (2520) Drop_Effect_0 DrillLastHitA_01 (follows) -- deleted at f12 when Drop_Effect is made; f12 (2580) DrillLastHitB_01 (follows)
    //           until f15; f15 (2700) DrillLastHitC_31 (TARGET 0 1 0), DrillLastHitC_26 (TARGET 0 -1 0), DrillLastHitC_Bottom (TARGET 0 -1 0,
    //           BOTTOM); f31 (3780) DrillDropD_01 (follows, DESTROY WHEN ACTION CHANGE).
    //   Parry   f0 Counter_Effect_00 / _Cover_00 (TARGET 30 1 70, COVER); T4 [CHECK TIME] 150 on at f4 (480), off at f7 (1280): JustFrameEffect
    //           BoostEndSmoke_00 (TARGET 0 1 0, BOTTOM) at 630 / 780 / 930 / 1080 / 1230.
    //   drill_line   BOX o:Line_Distance (1500) x 100 from the line's position along the synced box angle (ArcHeight, FIX DIRECTION RIGHT),
    //           TIME Warning_Time, POST 1000, Clositer_Red, from the warning's creation tick (NextActionTick).
    //   drill_circle CIRCLE o:Distance (800) TIME 2700 POST 1000 + CIRCLE Distance_In TIME Follow_Time (1720) POST 100 BG ALPHA 0, both following
    //           the object; Clositer_Red / VIOLET (Violet_On 1).
    //   drill_crack  Crack_Start: DrillCrack_Start_00 + SUB ANI _01-_05, f0 DrillCrack_Start_Effect_00 (TARGET 0 1 0); Crack_Loop: DrillCrack_Loop_00
    //           + SUB _01-_03 (loop); Crack_Boom: DrillCrack_00 (its ALS stack) + SUB _01-_05, f0 DrillCrack_Boom_Effect_00 (TARGET 0 1 0) -- the
    //           object (and its own ANIs) goes at f4 (480), the animation object outlives it. Layer [bottom] -> floor pass.
    // Readings (not engine-confirmed): as v194-v198 (an effect that does not follow is placed where the boss / object is on the frame this client
    //  first sees its moment; BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER parts in the cover pass); DrillCrack_00.ani.als links
    //  _01-_05 itself and the act lists the same files as SUB ANIs -- both are drawn, as the data says; o:Drill_Term from the synced Dash_Angle
    //  (clamp(70 X / Y, 40, 100), X = 1500 cos A, Y = -1500 sin A, truncated, as the server).
    //  (as v194-v198); warning_dummy.ani (no image); background_object Attack_Loop / Attack_Crash, sounds, SHAKING, FLASH SCREEN.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PddBodyIds = { "pns_body_on", "pdd_body_0", "pdd_body_1", "pdd_body_2", "pdd_body_p", "pns_body_off" };
            static readonly string[] PddCrackStart =
            {
                "pdd_cr_start_00",
                "pdd_cr_start_01",
                "pdd_cr_start_02",
                "pdd_cr_start_03",
                "pdd_cr_start_04",
                "pdd_cr_start_05"
            },
             PddCrackLoop = { "pdd_cr_loop_00", "pdd_cr_loop_01", "pdd_cr_loop_02", "pdd_cr_loop_03" },
             PddCrackBoom = { "pdd_cr_boom_00", "pdd_cr_boom_01", "pdd_cr_boom_02", "pdd_cr_boom_03", "pdd_cr_boom_04", "pdd_cr_boom_05" };
            static readonly int[] PddParrySmoke = { 630, 780, 930, 1080, 1230 };
            const int ProtoDdGroupClient = RaidSimulation.ProtoDdGroup;

            // Dash_Angle of the dash that started at the action's ms (the server's ProtoDrillDash event of that moment); NaN when there was none
            float PddAngle(AttackZone clock, int ms)
            {
                float want = clock.Age - ms / 1000f;
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];

                    if (e.Kind == "ProtoDrillDash" && Mathf.Abs(e.Age - want) < .12f)
                    {
                        return e.Value;
                    }
                }

                return float.NaN;
            }

            // Update_Line: Drill_Term = clamp(70 x X / Y, 40, 100); [CHECK TIME] interval = max(1, (int)Drill_Term) ms (as ProtoDrilRules / ProtoDdCrackTimer)
            static int PddTermMs(float deg)
            {
                double r = deg * Math.PI / 180,
                    x = ProtoDrilRules.DashDistance * Math.Cos(r),
                    y = ProtoDrilRules.DashDistance * -1 * Math.Sin(r);
                return Math.Max(1, ProtoDrilRules.Trunc(ProtoDrilRules.Clamp(70 * (x / y), 40, 100)));
            }

            // an effect that follows the boss and is deleted at untilMs (DELETE ANIMATION OBJECT / DESTROY WHEN ACTION CHANGE)
            void PddFollow(string id, float age, int fromMs, int untilMs, float z, int face)
            {
                float t = age - fromMs / 1000f;

                if (t < 0 || t >= (untilMs - fromMs) / 1000f)
                {
                    return;
                }

                A.PnsOnce(id, t, A.ScreenAt(A.sim.Boss.Position, z), face, 1);
            }
            // ---------------- the body (actor pass; called from DrawProtoNsBody for group 6) ----------------
            int pddCapKey = -1, pddCapSlot = -1;

            bool DrawProtoDdBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 5)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                PnsConverterCast(body, face, false);
                bool drawn = A.AnimaClip(PddBodyIds[a], age, body, 1.05f * face, 1.05f);

                if (a == 1)
                {
                    PddFollow(
                        "pdd_fx_cloakb",
                        age,
                        2150,
                        int.MaxValue,
                        z,
                        face);          // f7 T9 B12 CloakSpinBHit_Slash TARGET 0 1 0, FOLLOW AXIS
                    PddFollow("pdd_fx_dropb", age, 2470, 2690, z, face);                   // f11 ME B5 Drop_Effect, deleted by f15 B6
                    PddFollow("pdd_fx_dropc", age, 2690, ProtoDrilRules.Step0Ms, z, face); // f15 B6 Drill_Effect, deleted by f34 B9
                }
                else if (a == 2)
                {
                    PddFollow("pdd_fx_dropa", age, 820, 920, z, face);                     // f7 ME B9 Drop_Effect_0, deleted by f8 B10
                    PddFollow("pdd_fx_dropb", age, 920, 1100, z, face);                    // f8 B10 Drop_Effect, deleted by f11 B3
                    PddFollow("pdd_fx_dropc", age, 1100, ProtoDrilRules.Step1Ms, z, face); // f11 B3 Drill_Effect, deleted by f30 B6 / B7
                }
                else if (a == 3)
                {
                    PddFollow("pdd_fx_lasthita", age, 2520, 2580, z, face);                // f11 T7 B8 Drop_Effect_0 (replaced at f12)
                    PddFollow("pdd_fx_lasthitb", age, 2580, 2700, z, face);                // f12 T8 B9 Drop_Effect, deleted by f15 B5
                    PddFollow(
                        "pdd_fx_dropd",
                        age,
                        3780,
                        ProtoDrilRules.Step2Ms,
                        z,
                        face); // f31 T9 B10 DrillDropD_01, DESTROY WHEN ACTION CHANGE (f37)
                }

                PnsConverterCast(body, face, true);

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 64 + phase;

                    if (key != pddCapKey)
                    {
                        pddCapKey = key;
                        pddCapSlot = -1;
                    }

                    if (slot != pddCapSlot)
                    {
                        pddCapSlot = slot;
                        Qa.Capture("proto-dd-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PddAddFx(AttackZone clock)
            {
                int phase = clock.SourceAction, a = phase - 60;

                if (a < 1 || a > 4)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 64 + phase) * 256) + (1L << 56);
                var boss = (Vector2)A.sim.Boss.Position;

                if (a == 1)
                {
                    if (PdaDue(age, 1700, "pdd_fx_boostup_drill"))
                    {
                        PnsAdd(
                            baseKey + 1,
                            "pdd_fx_boostup_drill",
                            boss,
                            0,
                            startTick + 1700 * .06f,
                            face,
                            1);           // f3 B2 TARGET 0 -1 MAP 0
                    }

                    if (PdaDue(age, 1700, "pns_dash_boostupsmoke_00"))
                    {
                        PnsAdd(baseKey + 2, "pns_dash_boostupsmoke_00", boss, 0, startTick + 1700 * .06f, face, 1);
                    }

                    PddDash(clock, baseKey + 10, age, z, face, startTick, 2690, 3650);
                }
                else if (a == 2)
                {
                    PddDash(clock, baseKey + 10, age, z, face, startTick, 1100, 2060);
                }
                else if (a == 3)
                {
                    float t0 = startTick + 2700 * .06f;

                    if (PdaDue(age, 2700, "pdd_fx_lasthitc31"))
                    {
                        PnsAdd(baseKey + 1, "pdd_fx_lasthitc31", boss, z, t0, face, 2);    // f15 B5 TARGET 0 1 0
                    }

                    if (PdaDue(age, 2700, "pdd_fx_lasthitc26"))
                    {
                        PnsAdd(baseKey + 2, "pdd_fx_lasthitc26", boss, z, t0, face, 1);    // TARGET 0 -1 0
                    }

                    if (PdaDue(age, 2700, "pdd_fx_lasthitc_b"))
                    {
                        PnsAdd(baseKey + 3, "pdd_fx_lasthitc_b", boss, z, t0, face, 0);    // TARGET 0 -1 0, BOTTOM
                    }
                }
                else
                {
                    if (PdaDue(age, 0, "pns_jf_counter_effect_00"))
                    {
                        var w = PnsOff(boss, face * 30f, 0); // B3 TARGET 30 1 70
                        PnsAdd(baseKey + 1, "pns_jf_counter_effect_00", w, z + 70, startTick, face, 2);
                        PnsAdd(baseKey + 2, "pns_jf_counter_effect_cover_00", w, z + 70, startTick, face, 3);
                    }

                    for (int k = 0; k < PddParrySmoke.Length; k++)
                    {
                        if (PdaDue(age, PddParrySmoke[k], "pns_jf_boostendsmoke_00"))
                        {
                            PnsAdd(
                                baseKey + 10 + k,
                                "pns_jf_boostendsmoke_00",
                                boss,
                                z,
                                startTick + PddParrySmoke[k] * .06f,
                                face,
                                0); // T4 B4 BOTTOM
                        }
                    }
                }
            }

            // the dash start (DriilStartHit_01, TARGET 0 1 0) and T5 / T3 [CHECK TIME] o:Drill_Term -> DriilMoveDust_00 (TARGET 0 1 0) until the trigger is
            //  switched off -- only when the dash ran (ProtoDrillDash)
            void PddDash(AttackZone clock, long key, float age, float z, int face, int startTick, int dashMs, int offMs)
            {
                float deg = PddAngle(clock, dashMs);

                if (float.IsNaN(deg))
                {
                    return;
                }

                var boss = (Vector2)A.sim.Boss.Position;

                if (PdaDue(age, dashMs, "pdd_fx_starthit"))
                {
                    PnsAdd(key, "pdd_fx_starthit", boss, z, startTick + dashMs * .06f, face, 2);
                }

                int dt = PddTermMs(deg);

                for (int k = 1; k < 200; k++)
                {
                    int ms = dashMs + k * dt;

                    if (ms > offMs || age < ms / 1000f)
                    {
                        break; // fires once more than dt has passed since the last one
                    }

                    if (PdaDue(age, ms, "pdd_fx_movedust"))
                    {
                        PnsAdd(key + k, "pdd_fx_movedust", boss, z, startTick + ms * .06f, face, 2);
                    }
                }
            }

            // ---------------- floor pass: crack floor parts, the warnings (called at the end of DrawProtoNsGround) ----------------
            void DrawProtoDdGround()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoDrillCrack)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;
                    var at = A.ScreenAt(o.Position, 0);
                    float t = A.PnsAge(o);

                    if (o.State == 0)
                    {
                        for (int k = 0; k < PddCrackStart.Length; k++)
                        {
                            A.PnsOnce(PddCrackStart[k], t, at, face, 1);       // Crack_Start BASE + SUB ANI
                        }
                    }
                    else if (o.State == 1)
                    {
                        for (int k = 0; k < PddCrackLoop.Length; k++)
                        {
                            A.AnimaClip(PddCrackLoop[k], t, at, face, 1);   // Crack_Loop (LOOP)
                        }
                    }
                    else
                    {
                        for (int k = 0; k < PddCrackBoom.Length; k++)
                        {
                            A.PnsOnce(PddCrackBoom[k], t, at, face, 1);                   // Crack_Boom
                        }
                    }
                }

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.ProtoDrillLine)
                    {
                        if (o.State == 0 || o.NextActionTick < 0)
                        {
                            continue; // T0 has not made the warning yet (no player)
                        }

                        // BOX SIZE o:Line_Distance 100, POS XY PARENT 0 0, ROTATE ANGLE (box angle; FIX DIRECTION RIGHT), TIME Warning_Time, POST 1000
                        float deg = o.ArcHeight, len = ProtoDrilRules.LineLength, r = deg * Mathf.Deg2Rad;
                        var at = A.ScreenAt(PnsOff(o.Position, len * .5f * Mathf.Cos(r), -len * .5f * Mathf.Sin(r)), 0);
                        float life = (A.PresentationVisualTick - o.NextActionTick) / 60f;
                        var saved = A.MapSpace(at);
                        RotateLocal(-deg, at);
                        A.DrawSimpleWarningBox(
                            at,
                            len,
                            ProtoDrilRules.LineWidth,
                            life,
                            o.Required / 1000f,
                            ProtoDrilRules.LinePostMs / 1000f,
                            0);
                        GUI.matrix = saved;
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoDrillCircle)
                    {
                        // B0 / B1: CIRCLE Distance TIME Warning_Time POST 1000 + CIRCLE Distance_In TIME Follow_Time POST 100 BG ALPHA 0; Clositer_Red / VIOLET
                        var c = A.ScreenAt(o.Position, 0);
                        float life = A.PnsLife(o);
                        int tone = o.Variant == 1 ? 1 : 0;
                        A.DrawSimpleWarningCircle(c, o.MaxHp, life, o.Required / 1000f, ProtoDrilRules.CirclePostMs / 1000f, tone);
                        A.DrawSimpleWarningCircleAlpha(c, o.Hp, life, o.Progress / 1000f, .1f, tone, 1f, 0f);
                    }
                }
            }

            // ---------------- per object: effects made on a state's entry that stay where they were made (called from PnsObjectFx's pass) ----------------
            void PddObjectFx()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoDrillCrack)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    if (o.State == 0)
                    {
                        PnsAdd(
                            PnsObjKey(o, 0, 0),
                            "pdd_cr_start_effect_00",
                            o.Position,
                            0,
                            o.StateStartTick,
                            face,
                            2);     // Crack_Start f0 T0 B0
                    }
                    else if (o.State == 2)
                    {
                        PnsAdd(
                            PnsObjKey(o, 2, 0),
                            "pdd_cr_boom_effect_00",
                            o.Position,
                            0,
                            o.StateStartTick,
                            face,
                            2); // Crack_Boom f0 T0 B0
                    }
                }
            }
        }
    }
}
