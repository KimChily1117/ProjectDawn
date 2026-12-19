using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v195: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Dash_Attack group (server RaidSimulation.ProtoDashAttack.cs; spec
    //  Research/prototype-ai-20261115/DASH-ATTACK-SPEC.md, NORMAL-SLASH-SPEC.md). Draws only what the server syncs: the clock zone ProtoNsClock
    //  (SourceAction 30 + action: 0 Attack_On, 1 / 2 / 3 Dash_Attack_0 / 1 / 2, 6 Dash_Attack_3, 4 Dash_Attack_Parry, 5 Attack_Off; Facing; Offset =
    //  (boss z px, Parrying_Attack); Age), the event ProtoDashAngle (Dash_Angle deg, positive = screen up) and the EldirObjects kinds
    //  ProtoDashWarning / ProtoTargetObject / ProtoPulseDrone (ProtoDroneManager has no picture: its BASE ANI is pulsedrone dummy.ani). Clips
    //  imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/proto-dashattack-20261115/stages.json, 51 stages, ids pda_*; the Attack_On /
    //  Off bodies, Dash_Effect Boost_00 / Boost_Dodge / BoostStartSmoke_00 / BoostEndSmoke_00 and JustFrameEffect clips are the v194 pns_* stages);
    //  every placement is the act script's own [CREATE ANIMATION OBJECT] / [CREATE SIMPLE WARNING] (action/46464x, pobj/469076-469079,
    //  590420-590425, 594255).
    //   body    the actions' BASE ANIs on the clock's age (original frame order / DELAY / IMAGE POS), at the boss's floor point lifted by the synced z.
    //   _0/_1/_2  f0 Casting_00 (TARGET 0 -1 0, follows); f1 (3000, only when the dash happened = ProtoDashAngle) Boost_00 (TARGET 0 1 100, ROTATE
    //           o:Dash_Angle, follows), Boost_Dodge (follows), BoostStartSmoke_00 (BOTTOM, MAP 0); T10 every o:Drill_Term ms (clamp(100 cos A, 20, 60),
    //           IMMEDIATE) from f1 until f7 DownAttack_16 (NORMAL) + DownAttack_03 (BOTTOM) where the boss is; f7 (3690) CIRCLE 600 NO GAUGE 1000 +
    //           200 where the boss is; f10 (4490) Slash_0 / 2 / 3_00 (follows) + _Bottom_00 (BOTTOM).
    //   _3      f1 / f15 / f25 / f35 (1000 / 3900 / 5300 / 6700, when the line existed) Boost_00 / Boost_Dodge / BoostStartSmoke_00 as above; f11 /
    //           f21 / f31 / f41 CloakSpinB_11 (NORMAL) + CloakSpinB_00 (BOTTOM, MAP 0); FRAME SET 13 23 33 43 CloakSpinBHit_Slash (TARGET 0 1 60,
    //           follows); FRAME SET 18 28 38 Dash_Effect/BoostEndSmoke_00 (TARGET 0 0 MAP 0, NORMAL).
    //   Parry   f0 Counter_Effect_00 / _Cover_00 (TARGET 30 1 70); T4 [CHECK TIME] 150 on at f5 (650), off at f6 (1150): JustFrameEffect
    //           BoostEndSmoke_00 (BOTTOM) at 800 / 950 / 1100.
    //   warning dash BOX o:Dash_Distance x 100 from the boss's floor point along the synced angle (Hp), TIME 3000 + 200, red (ProtoDashWarning).
    //   target_object  Start: TargetFront_01 (TARGET 0 2 MAP 0, x / y follow), TargetMark_00 (z o:Target_Height, follows), TargetStartBottom_00
    //           (BOTTOM); Loop: TargetMark_Loop_00 + TargetLoopBottom_00 (deleted at End); End: TargetMark_End_00 + TargetEndBottom_00.
    //   pulse_drone  bodies DronS_Start / DronS_Loop / DronS_Dron (+ SUB ANI Back -1, 02..07, Front 7; DronS_05 from frame 2 = 500 ms) /
    //           DronS_Destroy / DronS_End at the synced position and z, the synced random direction; Start: Drone1Appear_18 (follows),
    //           Warning_Bottom/DronScan_00 (MAP 0, x / y follow, DELETE FADE OUT 200 at Shot / Destroy); Loop: DronS_Loop_Front_00 (y 1),
    //           DronS_Loop_Back_00 (y -1), DronScan_06 (x / y follow) -- deleted at Shot / Destroy; Shot: DronLaserS_Back (follows),
    //           DronLaserSBottom_00 (BOTTOM, MAP 0), Warning_Bottom/DronScanUser_00 (MAP 0, CREATE FADE IN 200); Destroy: PulseHit_00 and
    //           PulseHit_Smoke (y -1) at 80 / 160 / 240 / 320 / 400 ms ([CHECK TIME EX] 80 [REPEAT] 5) where the drone is; End f4 (470)
    //           Drone1Disappear_11.
    // Readings (not engine-confirmed): as v194 (an effect that does not follow is placed where its object is on the frame this client first
    //  sees its moment; BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER parts in the cover pass); the Boost rotation uses the
    //  target_object's o:Target_Height = t:objectHeight() x 0.6 with the project's player height PlayerObjectHeightPx (125).
    //  background_object, the converter's TARGET CASTING gauge, sounds, SHAKING, FLASH SCREEN.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PdaBodyIds =
            {
                "pns_body_on",
                "pda_body_0",
                "pda_body_1",
                "pda_body_2",
                "pda_body_p",
                "pns_body_off",
                "pda_body_3"
            };
            static readonly string[] PdaSlash = { "pda_fx_slash0", "pda_fx_slash2", "pda_fx_slash3" },
                PdaSlashBottom =
            {
                "pda_fx_slash0_b",
                "pda_fx_slash2_b",
                "pda_fx_slash3_b"
            };
            static readonly int[] Pda3Dash =
            {
                1000,
                3900,
                5300,
                6700
            },
                Pda3Spin = { 3360, 4760, 6160, 7560 },
                Pda3Hit = { 3520, 4920, 6320, 7720 },
                Pda3End = { 4140, 5540, 6940 },
                PdaParrySmoke = { 800, 950, 1100 };
            const string PdaBoost = "pns_dash_boost_00", PdaDodge = "pns_dash_boost_dodge", PdaStartSmoke = "pns_dash_booststartsmoke_00";
            const float PdaTargetHeight = PlayerObjectHeightPx * .6f, PspTargetHeightNoParent = 60f; // v196 target_object Init_Non: o:Target_Height = 60
            static readonly string[] PdaDronSubs =
            {
                "pda_dr_02",
                "pda_dr_03",
                "pda_dr_04",
                "pda_dr_05",
                "pda_dr_06",
                "pda_dr_07",
                "pda_dr_front"
            };
            static readonly float[] PdaDronSubStart = { 0, 0, 0, .5f, 0, 0, 0 };
            static readonly string[] PdaCrackLast = { "pda_sl_hitcrack_last_01", "pda_sl_hitcrack_last_02", "pda_sl_hitcrack_last_03" };
            const int ProtoDaGroupClient = RaidSimulation.ProtoDaGroup, PdaVioletLineMs = 4360; // slash_change_violet B1 (205 != 1): TIME 4360
                                                                                                // Dash_Angle of the dash that started at the action's ms (the server's ProtoDashAngle event of that moment); NaN when there was none
            float PdaAngle(AttackZone clock, int ms)
            {
                float want = clock.Age - ms / 1000f;
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];

                    if (e.Kind == "ProtoDashAngle" && Mathf.Abs(e.Age - want) < .12f)
                    {
                        return e.Value;
                    }
                }

                return float.NaN;
            }

            static float PdaDrillTermMs(float deg) => Mathf.Clamp(
                100f * Mathf.Cos(deg * Mathf.Deg2Rad),
                20f,
                60f); // clamp(100 * cos(degreeToRadian(o:Dash_Angle)), 20, 60)
                      // ---------------- the body (actor pass; called from DrawProtoNsBody for group 3) ----------------
            int pdaCapKey = -1, pdaCapSlot = -1;

            bool DrawProtoDaBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 6)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                PnsConverterCast(body, face, false);

                if (a >= 1 && a <= 3)
                {
                    A.PnsOnce(
                        "pda_fx_casting",
                        age,
                        A.ScreenAt(A.sim.Boss.Position, z),
                        face,
                        1); // B0 Casting_00 TARGET 0 -1 0 (behind the body), follows
                }

                bool drawn = A.AnimaClip(PdaBodyIds[a], age, body, 1.05f * face, 1.05f);

                if (a >= 1 && a <= 3)
                {
                    PdaBoostFollow(clock, 3000, age, z, face);
                    A.PnsOnce(PdaSlash[a - 1], age - 4.49f, body, face, 1); // B6 Slash_k_00 TARGET 0 1 0, follows
                }
                else if (a == 6)
                {
                    for (int k = 0; k < Pda3Dash.Length; k++)
                    {
                        PdaBoostFollow(clock, Pda3Dash[k], age, z, face);
                    }

                    for (int k = 0; k < Pda3Hit.Length; k++)
                    {
                        A.PnsOnce(
                            "pda_fx_cloakspinbhit_slash",
                            age - Pda3Hit[k] / 1000f,
                            A.ScreenAt(A.sim.Boss.Position, z + 60),
                            face,
                            1); // B26 TARGET 0 1 60
                    }
                }

                PnsConverterCast(body, face, true);

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 32 + phase;

                    if (key != pdaCapKey)
                    {
                        pdaCapKey = key;
                        pdaCapSlot = -1;
                    }

                    if (slot != pdaCapSlot)
                    {
                        pdaCapSlot = slot;
                        Qa.Capture("proto-da-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // B2 / B3: Boost_00 (TARGET 0 1 100, ROTATE BY DEGREE o:Dash_Angle, MY DIRECTION, follows) and Boost_Dodge (follows) -- only when the dash ran
            void PdaBoostFollow(AttackZone clock, int ms, float age, float z, int face)
            {
                float t = age - ms / 1000f;

                if (t < 0 || t >= A.PnsLen(PdaBoost))
                {
                    return;
                }

                float deg = PdaAngle(clock, ms);

                if (float.IsNaN(deg))
                {
                    return;
                }

                A.PnsTurned(PdaBoost, t, A.ScreenAt(A.sim.Boss.Position, z + 100), face, deg);
                A.PnsOnce(PdaDodge, t, A.ScreenAt(A.sim.Boss.Position, z), face, 1);
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PdaAddFx(AttackZone clock)
            {
                int phase = clock.SourceAction, a = phase - 30;

                if (a < 0 || a > 6)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 64 + phase) * 256) + (1L << 52);
                var boss = (Vector2)A.sim.Boss.Position;

                if (a >= 1 && a <= 3)
                {
                    if (PdaDue(age, 3000, PdaStartSmoke) && !float.IsNaN(PdaAngle(clock, 3000)))
                    {
                        PnsAdd(baseKey, PdaStartSmoke, boss, 0, startTick + 180, face, 0); // BOTTOM MAP 0
                    }

                    float deg = PdaAngle(clock, 3000);

                    if (!float.IsNaN(deg))
                    { // T10 [CHECK TIME EX] o:Drill_Term [IMMEDIATE], on at f1 (3000), off at f7 (3690)
                        float dt = PdaDrillTermMs(deg);
                        int k = 0;

                        for (float ms = 3000; ms < 3690 && k < 60; ms += dt, k++)
                        {
                            if (age < ms / 1000f)
                            {
                                break;
                            }

                            if (PdaDue(age, ms, "pda_fx_downattack_16"))
                            {
                                PnsAdd(baseKey + 2 + 2 * k, "pda_fx_downattack_16", boss, z, startTick + ms * .06f, face, 2);
                            }

                            if (PdaDue(age, ms, "pda_fx_downattack_03"))
                            {
                                PnsAdd(baseKey + 3 + 2 * k, "pda_fx_downattack_03", boss, z, startTick + ms * .06f, face, 0);
                            }
                        }
                    }

                    if (PdaDue(age, 4490, PdaSlashBottom[a - 1]))
                    {
                        PnsAdd(
                            baseKey + 200,
                            PdaSlashBottom[a - 1],
                            boss,
                            z,
                            startTick + 4490 * .06f,
                            face,
                            0); // B6 _Bottom_00 TARGET 0 1 0 BOTTOM
                    }

                    // f7 B5: CIRCLE 600 NO GAUGE where the boss is (does not follow)
                    if (age >= 3.69f && pdaCircleKey != startTick)
                    {
                        pdaCircleKey = startTick;
                        pdaCirclePos = boss;
                    }
                }
                else if (a == 6)
                {
                    for (int k = 0; k < Pda3Dash.Length; k++)
                    {
                        if (PdaDue(age, Pda3Dash[k], PdaStartSmoke) && !float.IsNaN(PdaAngle(clock, Pda3Dash[k])))
                        {
                            PnsAdd(baseKey + 10 + k, PdaStartSmoke, boss, 0, startTick + Pda3Dash[k] * .06f, face, 0);
                        }
                    }

                    for (int k = 0; k < Pda3Spin.Length; k++)
                    { // B4 / B5 / B27 / B19: CloakSpinB_11 TARGET 0 1 0, CloakSpinB_00 TARGET 0 1 MAP 0 BOTTOM
                        if (PdaDue(age, Pda3Spin[k], "pda_fx_cloakspinb_11"))
                        {
                            PnsAdd(baseKey + 20 + k, "pda_fx_cloakspinb_11", boss, z, startTick + Pda3Spin[k] * .06f, face, 2);
                        }

                        if (PdaDue(age, Pda3Spin[k], "pda_fx_cloakspinb_00"))
                        {
                            PnsAdd(baseKey + 30 + k, "pda_fx_cloakspinb_00", boss, 0, startTick + Pda3Spin[k] * .06f, face, 0);
                        }
                    }

                    for (int k = 0; k < Pda3End.Length; k++)
                    {
                        if (PdaDue(age, Pda3End[k], "pns_dash_boostendsmoke_00"))
                        {
                            PnsAdd(
                                baseKey + 40 + k,
                                "pns_dash_boostendsmoke_00",
                                boss,
                                0,
                                startTick + Pda3End[k] * .06f,
                                face,
                                2); // B22 TARGET 0 0 MAP 0
                        }
                    }
                }
                else if (a == 4)
                {
                    if (PdaDue(age, 0, "pns_jf_counter_effect_00"))
                    {
                        var w = PnsOff(boss, face * 30f, 0); // B3 TARGET 30 1 70
                        PnsAdd(baseKey + 50, "pns_jf_counter_effect_00", w, z + 70, startTick, face, 2);
                        PnsAdd(baseKey + 51, "pns_jf_counter_effect_cover_00", w, z + 70, startTick, face, 3);
                    }

                    for (int k = 0; k < PdaParrySmoke.Length; k++)
                    {
                        if (PdaDue(age, PdaParrySmoke[k], "pns_jf_boostendsmoke_00"))
                        {
                            PnsAdd(baseKey + 60 + k, "pns_jf_boostendsmoke_00", boss, z, startTick + PdaParrySmoke[k] * .06f, face, 0);
                        }
                    }
                }
            }

            bool PdaDue(float age, float ms, string id)
            {
                float t = age - ms / 1000f;
                return t >= 0 && t < A.PnsLen(id);
            }
            int pdaCircleKey = int.MinValue;
            Vector2 pdaCirclePos;

            // ---------------- floor pass: BOTTOM parts, warnings (called at the end of DrawProtoNsGround) ----------------
            void DrawProtoDaGround(AttackZone clock)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoTargetObject:
                            {
                                var at = A.ScreenAt(o.Position, 0);
                                A.PnsOnce(
                                    "pda_to_targetstartbottom_00",
                                    A.PnsLife(o),
                                    at,
                                    face,
                                    1);                  // Start B1, BOTTOM, x / y follow
                                if (o.State == 1)
                                {
                                    A.PnsOnce(
                                        "pda_to_targetloopbottom_00",
                                        A.PnsAge(o),
                                        at,
                                        face,
                                        1);       // Loop ON SET ACTION (Loop_Effect)
                                }
                                else if (o.State == 2)
                                {
                                    A.PnsOnce("pda_to_targetendbottom_00", A.PnsAge(o), at, face, 1);  // End B0
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoPulseDrone:
                            if (o.State == 1)
                            {
                                A.PnsOnce(
                                    "pda_dr_loop_back_00",
                                    A.PnsAge(o),
                                    A.ScreenAt(o.Position, o.StartHeight),
                                    face,
                                    1); // Loop: TARGET 0 -1 0, follows (behind)
                            }

                            break;
                    }
                }

                // warnings
                if (clock != null && clock.Age >= 0)
                {
                    int a = clock.SourceAction - 30;

                    if (a >= 1 && a <= 3 && pdaCircleKey == Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f))
                    {
                        A.DrawSimpleWarningCircleAlpha(
                            A.ScreenAt(pdaCirclePos, 0),
                            600,
                            clock.Age + A.PresentationExtrapolation() - 3.69f,
                            1f,
                            .2f,
                            0,
                            0f,
                            1f); // B5 CIRCLE 600 TIME 1000 POST 200 NO GAUGE
                    }
                }

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoDashWarning)
                    {
                        continue;
                    }

                    // BOX o:Dash_Distance x 100 from the boss's floor point (POS XY PARENT 0 0) along the angle (positive = up), TIME 3000, POST 200
                    float deg = o.Hp, len = o.MaxHp, r = deg * Mathf.Deg2Rad;
                    var centre = PnsOff(o.Position, len * .5f * Mathf.Cos(r), -len * .5f * Mathf.Sin(r));
                    var at = A.ScreenAt(centre, 0);
                    var saved = A.MapSpace(at);
                    RotateLocal(-deg, at);
                    A.DrawSimpleWarningBox(at, len, o.Variant, A.PnsLife(o), o.Required / 1000f, ProtoDashRules.WarnPostMs / 1000f, 0);
                    GUI.matrix = saved;
                }
            }

            // ---------------- per object: effects made on a state's entry that stay where they were made (called from PnsObjectFx) ----------------
            void PdaObjectFx()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoPulseDrone)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    if (o.State == 2)
                    { // Shot f0: DronLaserSBottom_00 (BOTTOM, MAP 0), Warning_Bottom/DronScanUser_00 (TARGET 0 1 MAP 0, CREATE FADE IN 200)
                        PnsAdd(PnsObjKey(o, 2, 0), "pda_dr_laser_bottom_00", o.Position, 0, o.StateStartTick, face, 0);
                        PnsAdd(PnsObjKey(o, 2, 1), "pda_dr_wb_scanuser_00", o.Position, 0, o.StateStartTick, face, 2, 1, 0, 200);
                    }
                    else if (o.State == 3)
                    { // Destroy f0 PulseHit_00 (TARGET 0 1 0); [CHECK TIME EX] 80 [REPEAT] 5: PulseHit_Smoke (TARGET 0 -1 0)
                        PnsAdd(PnsObjKey(o, 3, 0), "pda_dr_pulsehit_00", o.Position, o.StartHeight, o.StateStartTick, face, 2);
                        float age = A.PnsAge(o);

                        for (int k = 1; k <= 5; k++)
                        {
                            if (age < k * .08f)
                            {
                                break;
                            }

                            PnsAdd(
                                PnsObjKey(o, 3, k),
                                "pda_dr_pulsehit_smoke",
                                o.Position,
                                o.StartHeight,
                                o.StateStartTick + k * 4.8f,
                                face,
                                1);
                        }
                    }
                    else if (o.State == 4 && A.PnsAge(o) >= .47f)
                    {
                        PnsAdd(
                            PnsObjKey(o, 4, 0),
                            "pda_dr_disappear_11",
                            o.Position,
                            o.StartHeight,
                            o.StateStartTick + 28.2f,
                            face,
                            2); // End f4 (470)
                    }
                }
            }

            // ---------------- cover pass: NORMAL parts and the drones (called from DrawProtoNsCover) ----------------
            void DrawProtoDaCover()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;
                    float age = A.PnsAge(o), life = A.PnsLife(o);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.ProtoTargetObject:
                            {
                                // v196: TARGET o:Target_Height is above the object's own z (Spinning_0's object: POS MAP 80, no move parent -> Init_Non Target_Height 60)
                                float mark = o.StartHeight + (o.OwnerId < 0 ? PspTargetHeightNoParent : PdaTargetHeight);
                                A.PnsOnce(
                                    "pda_to_targetfront_01",
                                    life,
                                    A.ScreenAt(PnsOff(o.Position, 0, 2), 0),
                                    face,
                                    1);         // Start: TARGET 0 2 MAP 0, x / y follow
                                A.PnsOnce(
                                    "pda_to_targetmark_00",
                                    life,
                                    A.ScreenAt(o.Position, mark),
                                    face,
                                    1);                   // Start: TARGET 0 1 o:Target_Height, follows
                                if (o.State == 1)
                                {
                                    A.PnsOnce("pda_to_targetmark_loop_00", age, A.ScreenAt(o.Position, mark), face, 1);
                                }
                                else if (o.State == 2)
                                {
                                    A.PnsOnce("pda_to_targetmark_end_00", age, A.ScreenAt(o.Position, mark), face, 1);
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoPulseDrone:
                            PdaDrone(o, face, age, life);
                            break;
                    }
                }
            }

            void PdaDrone(NabelObjective o, int face, float age, float life)
            {
                var at = A.ScreenAt(o.Position, o.StartHeight);
                // Start's Warning_Bottom/DronScan_00 (MAP 0, x / y follow) lives until Shot / Destroy deletes it (DELETE FADE OUT 200)
                float scanAlpha = o.State <= 1 ? 1f : (o.State == 2 || o.State == 3) ? 1f - Mathf.Clamp01(age / .2f) : 0f;

                if (scanAlpha > 0)
                {
                    var keep = A.animaClipTint;
                    A.animaClipTint = new Color(1, 1, 1, scanAlpha);
                    A.PnsOnce("pda_dr_wb_scan_00", life, A.ScreenAt(o.Position, 0), face, 1);
                    A.animaClipTint = keep;
                }

                switch (o.State)
                {
                    case 0:
                        A.AnimaClip("pda_dr_start", age, at, face, 1);
                        A.PnsOnce("pda_dr_appear_18", age, at, face, 1);
                        break;
                    case 1:
                        A.AnimaClip("pda_dr_loop", age, at, face, 1);
                        A.PnsOnce("pda_dr_loop_front_00", age, at, face, 1);
                        A.PnsOnce("pda_dr_scan_06", age, at, face, 1);
                        break;
                    case 2:
                    case 4:
                        {
                            float shot = o.State == 2 ? age : ProtoDashRules.DroneShotEndMs / 1000f + age; // Shot -> End (custom 3 at 845)
                            if (o.State == 2)
                            {
                                A.PnsOnce("pda_dr_back", age, at, face, 1);
                                A.AnimaClip("pda_dr_dron", age, at, face, 1);

                                for (int k = 0; k < PdaDronSubs.Length; k++)
                                {
                                    A.PnsOnce(PdaDronSubs[k], age - PdaDronSubStart[k], at, face, 1);
                                }
                            }
                            else
                            {
                                A.AnimaClip("pda_dr_end", age, at, face, 1);
                            }

                            A.PnsOnce("pda_dr_laser_back", shot, at, face, 1); // Shot f0 DronLaserS_Back TARGET 0 1 0, follows
                            break;
                        }
                    case 3:
                        A.AnimaClip("pda_dr_destroy", age, at, face, 1);
                        break;
                }
            }
        }
    }
}
