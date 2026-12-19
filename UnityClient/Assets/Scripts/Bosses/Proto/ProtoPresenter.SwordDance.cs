using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v203: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Sword_Dance group (server RaidSimulation.ProtoSwordDance.cs; spec
    //  Research/prototype-ai-20261115/SWORD-DANCE-SPEC.md 2-7 and 9). Draws only what the server syncs: the clock zone ProtoNsClock (SourceAction
    //  110 + action, 110..125: 0 Attack_On, 1 _0, 2 _1, 3 _1_1, 4 _1_Parry, 5 Attack_Off, 6 _2, 7 _2_1, 8 _2_Parry, 9 _3, 10 _3_1, 11 _3_Parry, 12 _4,
    //  13 _4_Parry, 14 _5, 15 Groggy; Facing; Offset = (boss z px, checker); RotationDegrees = o:Dash_Angle; Age), the events ProtoSdDash (Dash_Angle
    //  at each dash), ProtoSdLaserTargetEnd / ProtoSdDroneEnd (where an object went), and the EldirObjects kinds ProtoSdTarget / ProtoSdLaserTarget /
    //  ProtoSdDrone / ProtoSdWarnCircle / ProtoSdWarnLine (ProtoSdPull has no picture). drill_circle, target_warning, laser_tracer_bottom,
    //  slash_line_disc / _bottom and normal_slash_ring_effecter are drawn by the v194 / v196 / v199 / v200 code from their synced fields. Clips
    //  imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/proto-sworddance-20261115/stages.json, 45 stages, ids psd_*; the Groggy body's
    //  [LOOP START] f11 .. [LOOP END] 11 f16 expanded by Artifacts/proto-sworddance-20261115/expand_groggy_loop.py -> 12800 ms, the engine's
    //  N + 1 rule); Attack_On / Off, Dash_Effect Boost_00 / Boost_Dodge / BoostBack_00 / BoostBack_Dodge / BoostStart / End / UpSmoke_00,
    //  Normal_Slash Slash_1..3_00 / _Bottom_00 / Slash_Last_0_00 / Normal_Slash_illustion, Slash PileBunker*, JustFrameEffect are the v194 pns_*
    //  stages, Slash_Last_00 / _Bottom_00 the v202 pol_* stages, Full_Circuit CastingFront_* the v200 pls_* stages and target_set the v195 pda_to_*
    //  (action/464689-464703, pobj/469076-469081, 586335-586336, 586349-586351, 595258-595259).
    //   body    the actions' BASE ANIs sowrddance_0_00 .. _5 / _groggy (+ SUB sowrddance_groggy_0, layer 1) on the clock's age (original frame order /
    //           DELAY / IMAGE POS), at the boss's floor point lifted by the synced z.
    //   _0      f3 (560) Boost_00 (TARGET 0 1 100, ROTATE o:Dash_Angle, follows) + Boost_Dodge (follows) + BoostStartSmoke_00 (MAP 0, BOTTOM; B0 MY
    //           OPPOSITE while facing right / B1 MY DIRECTION while facing left = left both); f5 (840) BoostEndSmoke_00; f6 (1040) BoostUpSmoke_00
    //           (MAP 0); f9 (1500) BoostUp_00 / BoostUp_Dodge (follow); f14 (2220) CastingFront_Start_00, 2580 CastingFront_Loop_00 until B12 deletes
    //           it at f24 (3020), then CastingFront_End_00 (TARGET 0 1 0).
    //   _1      dashes f3 / f14 / f22 (1160 / 3080 / 4240): Boost_00 (ROTATE the dash's Dash_Angle) + Boost_Dodge + BoostStartSmoke_00; f5 (1440)
    //           BoostEndSmoke_00; slashes f9 Slash_2, f16 Slash_3, f24 Slash_1, f30 Slash_3 twice (B14 + B15) -- _00 FOLLOW AXIS 1 1 0, _Bottom_00
    //           BOTTOM; warnings f6 / f28 CIRCLE 500 PARENT 100 0 VIOLET (following the boss), f10 / f19 CIRCLE 500 on target_sworddance (following).
    //   _1_1    f0 CIRCLE 1000 TIME 1120 POST 200 VIOLET (following); f3 Slash_Last_00 + _Bottom_00.
    //   parries f0 Counter_Effect_00 / _Cover_00 (TARGET 30 1 70); JustFrameEffect BoostEndSmoke_00 on T4 [CHECK TIME] 150 while it is on (_2 800-1120,
    //           _3 400-1000, _4 240-1040; _1_Parry's smoke trigger stays off, spec 4-5).
    //   _2      f3 (700) Boost_00 ROTATE Dash_Angle + 180, BoostBack_Dodge, BoostStartSmoke_00 (MY OPPOSITE); f5 BoostEndSmoke_00 (MY OPPOSITE);
    //           f7 (1100) PileBunkerStart_06 (TARGET 0 2 0) / _03 (0 1 0) / _00 (0 -1 0); f10 (1420) PileBunkerEnd_03 (follows) / _00 (0 -1 0).
    //   _2_1    f4 (680) BoostUpSmoke_00 (TARGET 0 1 MAP 0); f10 (1750) DrillLastHitA_01, DrillLastHitB_01 (follows) until B6 deletes Drill_Loop at
    //           f14 (1910); then DrillLastHitC_31 (0 1 0) / _26 (0 -1 0) / _Bottom (MAP 0, BOTTOM).
    //   _3      f0 BoostBack_00 (ROTATE 0) / BoostBack_Dodge (follow) / BoostStartSmoke_00 (MY OPPOSITE); f3 (570) BoostUpSmoke_00 (BOTTOM) + T3
    //           Normal_Slash_illustion every 80 ms until f7 (7 of them, TARGET 0 -1 0); f7 (1072) CloakSpinBHit_Slash (MAP 100, follows x / y) and,
    //           at the target_warning (Warning_ID 2), CloakSpinBHit_15 (TARGET 0 2 MAP 0) / _00 (BOTTOM).
    //   _3_1    f0 CIRCLE 500 TIME 1000 POST 200 VIOLET + BOX 1000 x 60 NO GAUGE Clositer_Red ROTATE 0 / 20 / -20 / 180 / 200 / 160 (not following);
    //           f5 (1000) CloakSpinBHit_Slash / _15 / _00 at the boss.
    //   _4      dashes f4 / f16 / f27 (1280 / 2620 / 3900) Boost_00 + Boost_Dodge + BoostStartSmoke_00; f7 (1600) BoostEndSmoke_00; f9 / f21 / f32
    //           CloakSpinA_11 (follows x / y) / CloakSpinA_00 (BOTTOM).
    //   _5      f0 CIRCLE 2000 TIME 1480 POST 500 Clositer_Red (not following); f5 (1480) Slash_Last_0_00.
    //   Groggy  f0 Incomming_Casting_03 (follows, until the action changes); f10 (1220) Change_Effect_00, Groggy_Loop_Front_00 / _Bottom_00 (ID
    //           Groggy_Loop, deleted at f17), f17 (12120) Groggy_End_Front_00 / _Bottom_00; f10 TARGET CASTING 10000 screen gauge (EX GAUGE
    //           MonsterFace.img 2544, [COLOR] 0 255 0, REVERSE GAUGE; the v86 BossPatternGauge parts, RaidDemoApp.NabelElementHud.cs). The 220 %
    //           banner is the existing vulnerable banner (NabelVulnerableRate from EldirGroggyRatePct, RaidDemoApp.NabelObjectives.cs).
    //   target_sworddance  Start: TargetFront_01 (TARGET 0 2 MAP 0, x / y follow), TargetMark_00 (z o:Target_Height, follows), TargetStartBottom_00
    //           (BOTTOM); Loop: TargetMark_Loop_00 / TargetLoopBottom_00 (follow); End: TargetMark_End_00 / TargetEndBottom_00 where it is.
    //   laser_sworddance_target  Start: Target/TargetStartBottom_00 (follows); Loop: Target/TargetLoopBottom_00 (follows); End (ON SET ACTION,
    //           DESTROY at once): Target/TargetEndBottom_00 where it went (event ProtoSdLaserTargetEnd).
    //   laser_sworddance  Start: LaserCircle/Bottom_Laser_Start_00 (BOTTOM, CREATE FADE IN 300, DELETE FADE OUT 300 at the action change) +
    //           LaserCharge_Robot_Start (follows) until the shot (> 1700): LaserC_Start_00 + Robot_Shot (ID Loop_Drone, follows, until the drone
    //           goes); Loop: LaserC_00 (follows x / y), every 300 ms PulseExpHalfSphere_Front (SCALE 120, follows) + PulseExpHalfSphere_00 (BOTTOM);
    //           T6 / T7 end (event ProtoSdDroneEnd): LaserC_End_00 + Robot_Last where it went.
    //   sworddance_warning_circle  CIRCLE Distance TIME Warning_Time POST 1000 + CIRCLE Distance_In TIME Follow_Time POST 100 BG ALPHA 0, VIOLET
    //   sworddance_warning_line  BOX Distance_Height x Distance_Width (1200 x 100) from the line's position, TIME 1100 POST 1000 VIOLET, at the
    //           synced box angle (ArcHeight; [TIME FOR BOX ANGLE TO FOLLOW TARGET]: direction forced right) or, without a target, ROTATE 0 in its FIX
    //           DIRECTION; same missing BASE ANI.
    // Readings (not engine-confirmed): as v194-v202 (an effect that does not follow is placed where the boss / object is on the frame this client
    //  first sees its moment; BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER parts with the body / in the cover pass; NORMAL-layer
    //  passive objects in the cover pass); effects made by DESTROY WHEN ACTION CHANGE objects that do not follow (CastingFront_Loop_00, Change_Effect_00,
    //  Groggy_Loop_*) are drawn at the boss's current point: the boss does not move while they live (z 120 hover / Groggy); a Boost_00 is turned by the
    //  ProtoSdDash value of its dash (else the clock's Dash_Angle); the groggy gauge uses the other TARGET CASTING gauges' layout ([GAUGE COORD] -20
    //  -30 / [SCREEN GAUGE] 3 not applied: their placement rule is unread).
    // Not drawn (reported): the SwordDance UI ([NUMBERSET IMAGE DRAW START] remaining-parry number + [TARGET CASTING] 100 with [USER NAME
    //  SUBSTITUTION] / [USE PARTY FACE]: spec [미확인 5], ENGINE-Q2-TARGET-SCRIPT 8 -- no layout in the data); the TARGET CASTING [NAME] strings
    //  (0x36e13fd / 0x299701d unresolved); the parry checker ANIs (_4's Timing_02 / Timing_00 / Guard_* -- no checker drawing exists in the client,
    //  the parries' white flash); [MAP EDGE CLIPPING Y POS].
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PsdBodyIds ={"pns_body_on","psd_body_0","psd_body_1","psd_body_11","psd_body_1p","pns_body_off","psd_body_2","psd_body_21",
   "psd_body_2p","psd_body_3","psd_body_31","psd_body_3p","psd_body_4","psd_body_4p","psd_body_5","psd_body_groggy"};
            const int PsdBase = ProtoSwordDanceRules.SrcBase, ProtoSdGroupClient = RaidSimulation.ProtoSdGroup;
            static readonly int[] Psd1Dash = { 1160, 3080, 4240 }, Psd4Dash = { 1280, 2620, 3900 }, Psd4Slash = { 1820, 3160, 4440 };

            // ---------------- effects that stay where they were made: one row per [CREATE ANIMATION OBJECT] (a = action, ms from its start) ----------------
            // Layer 0 BOTTOM, 1 behind the body (TARGET y < 0), 2 NORMAL, 3 COVER. Face 1 MY DIRECTION, -1 MY OPPOSITE DIRECTION, 0 = left (_0's B0 / B1).
            //  MapZero: z MAP 0, else the boss's z (+ Dz). Spot 1: at the target_warning (Warning_ID 2) instead of the boss.
            struct PsdFx
            {
                public int A, Ms, Layer, Face, Spot;
                public string Id;
                public float Dx, Dy, Dz;
                public bool MapZero;
            }

            static PsdFx Pf(
                int a,
                int ms,
                string id,
                int layer,
                int face = 1,
                bool mapZero = false,
                float dy = 0,
                float dz = 0,
                float dx = 0,
                int spot = 0) =>
             new PsdFx { A = a, Ms = ms, Id = id, Layer = layer, Face = face, MapZero = mapZero, Dy = dy, Dz = dz, Dx = dx, Spot = spot };
            static readonly PsdFx[] PsdTable = PsdBuildTable();

            static PsdFx[] PsdBuildTable()
            {
                var t = new System.Collections.Generic.List<PsdFx>();
                const string start = "pns_dash_booststartsmoke_00",
                    end = "pns_dash_boostendsmoke_00",
                    up = "pns_dash_boostupsmoke_00",
                    jf = "pns_jf_boostendsmoke_00";
                // _0 (464689)
                t.Add(Pf(1, 560, start, 0, 0, true));
                t.Add(Pf(1, 840, end, 0, 1, true));
                t.Add(Pf(1, 1040, up, 2, 1, true));
                t.Add(Pf(1, 2220, "pls_cast_front_start", 2, 1, false, 1));
                t.Add(Pf(1, 3020, "pls_cast_front_end", 2, 1, false, 1));

                // _1 (464690)
                for (int k = 0; k < 3; k++)
                {
                    t.Add(Pf(2, Psd1Dash[k], start, 0, 1, true));
                }

                t.Add(Pf(2, 1440, end, 0, 1, false, 1));
                t.Add(Pf(2, 2240, "pns_fx_slash2_b", 0));
                t.Add(Pf(2, 3250, "pns_fx_slash3_b", 0));
                t.Add(Pf(2, 4410, "pns_fx_slash1_b", 0));
                t.Add(Pf(2, 5430, "pns_fx_slash3_b", 0));
                t.Add(Pf(2, 5430, "pns_fx_slash3_b", 0)); // B14 + B15: the same block twice
                                                          // _1_1 (464691)
                t.Add(Pf(3, 1120, "pol_fx_slashlast", 2, 1, false, 1));
                t.Add(Pf(3, 1120, "pol_fx_slashlast_b", 0, 1, false, 1));

                // parries (464692 / 464695 / 464698 / 464700): Counter_Effect TARGET 30 1 70; T4 [CHECK TIME] 150 smoke
                foreach (int a in new[] { 4, 8, 11, 13 })
                {
                    t.Add(Pf(a, 0, "pns_jf_counter_effect_00", 2, 1, false, 1, 70, 30));
                    t.Add(Pf(a, 0, "pns_jf_counter_effect_cover_00", 3, 1, false, 1, 70, 30));
                }

                for (int ms = 950; ms < 1120; ms += 150)
                {
                    t.Add(Pf(8, ms, jf, 0, 1, false, 1));   // _2_Parry T4 on f4 (800), off f7 (1120)
                }

                for (int ms = 550; ms < 1000; ms += 150)
                {
                    t.Add(Pf(11, ms, jf, 0, 1, false, 1));  // _3_Parry T4 on f4 (400), off f7 (1000)
                }

                for (int ms = 390; ms < 1040; ms += 150)
                {
                    t.Add(Pf(13, ms, jf, 0, 1, false, 1));  // _4_Parry T4 on f4 (240), off f7 (1040)
                }

                // _2 (464693)
                t.Add(Pf(6, 700, start, 0, -1, true));
                t.Add(Pf(6, 900, end, 0, -1, false, 1));
                t.Add(Pf(6, 1100, "pns_pilebunkerstart_06", 2, 1, false, 2));
                t.Add(Pf(6, 1100, "pns_pilebunkerstart_03", 2, 1, false, 1));
                t.Add(Pf(6, 1100, "pns_pilebunkerstart_00", 1, 1, false, -1));
                t.Add(Pf(6, 1420, "pns_pilebunkerend_00", 1, 1, false, -1));
                // _2_1 (464694)
                t.Add(Pf(7, 680, up, 2, 1, true, 1));
                t.Add(Pf(7, 1750, "psd_fx_lasthita", 2, 1, false, 1));
                t.Add(Pf(7, 1910, "psd_fx_lasthitc31", 2, 1, false, 1));
                t.Add(Pf(7, 1910, "psd_fx_lasthitc26", 1, 1, false, -1));
                t.Add(Pf(7, 1910, "psd_fx_lasthitc_b", 0, 1, true));
                // _3 (464696)
                t.Add(Pf(9, 0, start, 0, -1, true));
                t.Add(Pf(9, 570, up, 0, 1, false, 1));

                for (int k = 0; k < 7; k++)
                {
                    t.Add(Pf(
                        9,
                        570 + 80 * k,
                        "pns_illusion",
                        1,
                        1,
                        false,
                        -1)); // T3 [CHECK TIME EX] 80 [REPEAT] 10 [IMMEDIATE], off at f7 (1072)
                }

                t.Add(Pf(9, 1072, "psd_fx_cloakb_15", 2, 1, true, 2, 0, 0, 1));
                t.Add(Pf(9, 1072, "psd_fx_cloakb_00", 0, 1, true, 0, 0, 0, 1)); // CK B7 on the warning
                                                                                // _3_1 (464697)
                t.Add(Pf(10, 1000, "psd_fx_cloakb_15", 2, 1, true, 2));
                t.Add(Pf(10, 1000, "psd_fx_cloakb_00", 0, 1, true));

                // _4 (464699)
                for (int k = 0; k < 3; k++)
                {
                    t.Add(Pf(12, Psd4Dash[k], start, 0, 1, true));
                    t.Add(Pf(12, Psd4Slash[k], "psd_fx_cloaka_00", 0));
                }

                t.Add(Pf(12, 1600, end, 0, 1, false, 1));
                // _5 (464701)
                t.Add(Pf(14, 1480, "pns_fx_last0", 2, 1, false, 1));
                return t.ToArray();
            }

            // the Dash_Angle of the dash that started at the action's ms (the server's ProtoSdDash event of that moment), else the clock's o:Dash_Angle
            float PsdAngle(AttackZone clock, int ms)
            {
                float want = clock.Age - ms / 1000f;
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];

                    if (e.Kind == "ProtoSdDash" && Mathf.Abs(e.Age - want) < .12f)
                    {
                        return e.Value;
                    }
                }

                return clock.RotationDegrees;
            }

            // an effect that follows the boss (x / y, and z when zFollow) from fromMs, deleted at untilMs
            void PsdFollow(string id, float age, int fromMs, int untilMs, float z, int face)
            {
                float t = age - fromMs / 1000f;

                if (t < 0 || t >= (untilMs - fromMs) / 1000f)
                {
                    return;
                }

                A.PnsOnce(id, t, A.ScreenAt(A.sim.Boss.Position, z), face, 1);
            }

            void PsdBoost(AttackZone clock, float age, int ms, float z, int face, string boost, string dodge, float add)
            {
                float t = age - ms / 1000f;

                if (t < 0)
                {
                    return;
                }

                A.PnsTurned(
                    boost,
                    t,
                    A.ScreenAt(A.sim.Boss.Position, z + 100),
                    face,
                    PsdAngle(clock, ms) + add); // TARGET 0 1 100, ROTATE BY DEGREE, follows
                A.PnsOnce(dodge, t, A.ScreenAt(A.sim.Boss.Position, z), face, 1);                              // TARGET 0 1 0, follows
            }
            // ---------------- the body (actor pass; called from DrawProtoNsBody for SourceAction 110..125) ----------------
            int psdCapKey = -1, psdCapSlot = -1;

            bool DrawProtoSdBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 15)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var boss = A.sim.Boss.Position;
                var body = A.ScreenAt(boss, z);
                PnsConverterCast(body, face, false);
                bool drawn = A.AnimaClip(PsdBodyIds[a], age, body, 1.05f * face, 1.05f);

                switch (a)
                {
                    case 1: // _0
                        PsdBoost(clock, age, 560, z, face, "pns_dash_boost_00", "pns_dash_boost_dodge", 0);
                        PsdFollow("psd_dash_boostup_00", age, 1500, int.MaxValue, z, face);
                        PsdFollow("psd_dash_boostup_dodge", age, 1500, int.MaxValue, z, face); // f9 B5 TARGET 0 0 0, follow
                        PsdFollow(
                            "pls_cast_front_loop",
                            age,
                            2580,
                            3020,
                            z,
                            face); // B11 Casting_Loop (TARGET 0 1 0), deleted by B12 at f24
                        break;
                    case 2: // _1
                        for (int k = 0; k < 3; k++)
                        {
                            PsdBoost(clock, age, Psd1Dash[k], z, face, "pns_dash_boost_00", "pns_dash_boost_dodge", 0);
                        }

                        PsdFollow("pns_fx_slash2", age, 2240, int.MaxValue, z, face);
                        PsdFollow("pns_fx_slash3", age, 3250, int.MaxValue, z, face); // FOLLOW AXIS 1 1 0
                        PsdFollow("pns_fx_slash1", age, 4410, int.MaxValue, z, face);
                        PsdFollow("pns_fx_slash3", age, 5430, int.MaxValue, z, face);
                        PsdFollow("pns_fx_slash3", age, 5430, int.MaxValue, z, face); // B14 + B15
                        break;
                    case 6: // _2: Boost_00 ROTATE o:Dash_Angle + 180, BoostBack_Dodge; f10 PileBunkerEnd_03 follows
                        PsdBoost(clock, age, 700, z, face, "pns_dash_boost_00", "pns_dash_boostback_dodge", 180);
                        PsdFollow("pns_pilebunkerend_03", age, 1420, int.MaxValue, z, face);
                        break;
                    case 7:
                        PsdFollow("psd_fx_lasthitb", age, 1750, 1910, z, face);
                        break; // _2_1 B4 Drill_Loop (follows), deleted by B6 at f14
                    case 9: // _3: BoostBack_00 ROTATE 0 (TARGET 0 1 100) + BoostBack_Dodge, follow; f7 CloakSpinBHit_Slash MAP 100, follows x / y
                        A.PnsOnce("pns_dash_boostback_00", age, A.ScreenAt(boss, z + 100), face, 1);
                        A.PnsOnce("pns_dash_boostback_dodge", age, body, face, 1);
                        PsdFollow("psd_fx_cloakb_slash", age, 1072, int.MaxValue, 100, face);
                        break;
                    case 10:
                        PsdFollow("psd_fx_cloakb_slash", age, 1000, int.MaxValue, 100, face);
                        break; // _3_1 B6
                    case 12: // _4
                        for (int k = 0; k < 3; k++)
                        {
                            PsdBoost(clock, age, Psd4Dash[k], z, face, "pns_dash_boost_00", "pns_dash_boost_dodge", 0);
                            PsdFollow("psd_fx_cloaka_11", age, Psd4Slash[k], int.MaxValue, z, face);
                        }
                        break;
                    case 15: // Groggy: SUB sowrddance_groggy_0 (layer 1); f0 Incomming_Casting_03 (follows); f10 Change_Effect_00 / Groggy_Loop_Front_00 (deleted at f17); f17 End_Front
                        A.PnsOnce("psd_body_groggy0", age, body, 1.05f * face, 1.05f);
                        A.PnsOnce("psd_fx_incoming", age, body, face, 1);
                        PsdFollow("psd_gr_change_effect_00", age, 1220, int.MaxValue, z, face);
                        PsdFollow("psd_gr_groggy_loop_front_00", age, 1220, ProtoSwordDanceRules.GroggyEndAtMs, z, face);
                        PsdFollow("psd_gr_groggy_end_front_00", age, ProtoSwordDanceRules.GroggyEndAtMs, int.MaxValue, z, face);
                        break;
                }

                PnsConverterCast(body, face, true);

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 128 + (phase - PsdBase);

                    if (key != psdCapKey)
                    {
                        psdCapKey = key;
                        psdCapSlot = -1;
                    }

                    if (slot != psdCapSlot)
                    {
                        psdCapSlot = slot;
                        Qa.Capture("proto-sd-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("000") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PsdAddFx(AttackZone clock)
            {
                int phase = clock.SourceAction, a = phase - PsdBase;

                if (a < 0 || a > 15)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 128 + a) * 256) + (1L << 61);
                var boss = (Vector2)A.sim.Boss.Position;
                var table = PsdTable;

                for (int i = 0; i < table.Length; i++)
                {
                    var e = table[i];

                    if (e.A != a || !PdaDue(age, e.Ms, e.Id))
                    {
                        continue;
                    }

                    Vector2 at = boss;

                    if (e.Spot == 1)
                    {
                        var w = PsdWarning();

                        if (w == null)
                        {
                            continue;
                        }

                        at = w.Position;
                    }

                    int f = e.Face == 0 ? -1 : e.Face * face;
                    var world = PnsOff(at, face * e.Dx, e.Dy);
                    PnsAdd(baseKey + i, e.Id, world, e.MapZero || e.Spot == 1 ? e.Dz : z + e.Dz, startTick + e.Ms * .06f, f, e.Layer);
                }
            }

            NabelObjective PsdFirst(NabelObjectiveKind k)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Kind == k)
                    {
                        return o;
                    }
                }

                return null;
            }

            NabelObjective PsdWarning()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoTargetWarning && o.Variant == 2)
                    {
                        return o;
                    }
                }

                return null;
            }

            // ---------------- per object: effects made on a state's entry / where an object went (called with the other ObjectFx) ----------------
            void PsdObjectFx()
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

                    if (o.Kind == NabelObjectiveKind.ProtoSdTarget && o.State == 2)
                    { // Target_Object_End f0: TargetMark_End_00 (TARGET 0 1 o:Target_Height) + TargetEndBottom_00 (MAP 0, BOTTOM)
                        PnsAdd(
                            PnsObjKey(o, 2, 0),
                            "pda_to_targetmark_end_00",
                            PnsOff(o.Position, 0, 1),
                            o.StartHeight + PdaTargetHeight,
                            o.StateStartTick,
                            face,
                            2);
                        PnsAdd(PnsObjKey(o, 2, 1), "pda_to_targetendbottom_00", o.Position, 0, o.StateStartTick, face, 0);
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoSdDrone)
                    {
                        if (o.State == 0 && o.Required == 1)
                        {
                            PnsAdd(
                                PnsObjKey(o, 0, 0),
                                "psd_dr_laserc_start_00",
                                o.Position,
                                o.StartHeight,
                                o.StateStartTick + ProtoSwordDanceRules.DroneShotMs * .06f,
                                face,
                                2); // T1 B1 TARGET 0 0 0
                        }
                        else if (o.State == 1)
                        {
                            float age = A.PnsAge(o);
                            int n = (int)(age / (ProtoSwordDanceRules.DroneBottomMs / 1000f)); // Loop T1 [CHECK TIME EX] Bottom_Term [IMMEDIATE]: PulseExpHalfSphere_00 (BOTTOM)
                            long key = (1L << 62) + ((long)o.Id << 12) + n;
                            PnsAdd(
                                key,
                                "psd_dr_pulseexphalfsphere_00",
                                o.Position,
                                0,
                                o.StateStartTick + n * ProtoSwordDanceRules.DroneBottomMs * .06f,
                                face,
                                0);
                        }
                    }
                }

                // where an object went: laser_sworddance_target End (Target/TargetEndBottom_00), laser_sworddance T6 / T7 (LaserC_End_00 + Robot_Last)
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];
                    bool lt = e.Kind == "ProtoSdLaserTargetEnd", dr = !lt && e.Kind == "ProtoSdDroneEnd";

                    if (!lt && !dr)
                    {
                        continue;
                    }

                    float tick = A.sim.TickIndex - e.Age * 60f;
                    long key = (1L << 62) + (1L << 44) + ((long)(int)e.Value << 2);

                    if (lt)
                    {
                        PnsAdd(key, "psd_lt_targetendbottom_00", e.Position, 0, tick, 1, 2);
                    }
                    else
                    {
                        PnsAdd(key + 1, "psd_dr_laserc_end_00", e.Position, 0, tick, 1, 2);
                        PnsAdd(key + 2, "psd_dr_robot_last", PnsOff(e.Position, 0, -1), 0, tick, 1, 2);
                    }
                }
            }

            // ---------------- floor pass: BOTTOM object parts (called from DrawProtoNsGround after PnsDrawFx(0, 1)) ----------------
            void DrawProtoSdGroundParts(AttackZone clock)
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

                    if (o.Kind == NabelObjectiveKind.ProtoSdTarget)
                    {
                        var at = A.ScreenAt(o.Position, 0); // TargetStartBottom_00 / TargetLoopBottom_00 (MAP 0, BOTTOM, follow x / y)
                        if (o.State == 0)
                        {
                            A.PnsOnce("pda_to_targetstartbottom_00", A.PnsLife(o), at, face, 1);
                        }
                        else if (o.State == 1)
                        {
                            A.AnimaClip("pda_to_targetloopbottom_00", A.PnsAge(o), at, face, 1);
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoSdDrone)
                    { // Start_Warning: Bottom_Laser_Start_00 (TARGET 0 0 0, BOTTOM, CREATE FADE IN 300 / DELETE FADE OUT 300)
                        float life = A.PnsLife(o), alpha = o.State == 0 ? Mathf.Clamp01(life / .3f) : 1f - Mathf.Clamp01(A.PnsAge(o) / .3f);

                        if (alpha > 0)
                        {
                            var keep = A.animaClipTint;
                            A.animaClipTint = new Color(1, 1, 1, alpha);
                            A.AnimaClip("psd_dr_bottom_laser_start_00", life, A.ScreenAt(o.Position, o.StartHeight), face, 1);
                            A.animaClipTint = keep;
                        }
                    }
                }

                if (clock == null || clock.Age < 0 || clock.SourceAction - PsdBase != 15)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation();
                int f = clock.Facing < 0 ? -1 : 1;
                PsdFollow2(
                    "psd_gr_groggy_loop_bottom_00",
                    age,
                    1220,
                    ProtoSwordDanceRules.GroggyEndAtMs,
                    f);   // Groggy B1 (BOTTOM, TARGET 0 0 0), deleted at f17
                PsdFollow2("psd_gr_groggy_end_bottom_00", age, ProtoSwordDanceRules.GroggyEndAtMs, int.MaxValue, f); // f17 B3
            }

            void PsdFollow2(string id, float age, int fromMs, int untilMs, int face)
            {
                float t = age - fromMs / 1000f;

                if (t < 0 || t >= (untilMs - fromMs) / 1000f)
                {
                    return;
                }

                A.PnsOnce(id, t, A.ScreenAt(A.sim.Boss.Position, 0), face, 1);
            }
            // ---------------- floor pass: SIMPLE WARNINGs (called at the end of DrawProtoNsGround) ----------------
            int psd31Key = int.MinValue, psd5Key = int.MinValue, psd31Face = 1;
            float psd31Start = -1e9f, psd5Start = -1e9f;
            Vector2 psd31Pos, psd5Pos;
            static readonly float[] Psd31Box = { 0, 20, -20, 180, 200, 160 };

            void DrawProtoSdGround(AttackZone clock)
            {
                if (clock != null && clock.Age >= 0)
                {
                    int a = clock.SourceAction - PsdBase;
                    float age = clock.Age + A.PresentationExtrapolation();
                    int face = clock.Facing < 0 ? -1 : 1;
                    int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                    var front = A.ScreenAt(PnsOff(A.sim.Boss.Position, face * 100f, 0), 0);

                    if (a == 2)
                    { // _1: f6 / f28 CIRCLE 500 PARENT 100 0 TIME 600 / 780 POST 100 VIOLET, following the boss; f10 / f19 on target_sworddance TIME 950 / 980
                        A.DrawSimpleWarningCircle(front, 500, age - 1.64f, .6f, .1f, 1);
                        A.DrawSimpleWarningCircle(front, 500, age - 4.65f, .78f, .1f, 1);
                        var t = PsdFirst(NabelObjectiveKind.ProtoSdTarget);

                        if (t != null)
                        {
                            var c = A.ScreenAt(t.Position, 0);
                            A.DrawSimpleWarningCircle(c, 500, age - 2.3f, .95f, .1f, 1);
                            A.DrawSimpleWarningCircle(c, 500, age - 3.43f, .98f, .1f, 1);
                        }
                    }
                    else if (a == 3)
                    {
                        A.DrawSimpleWarningCircle(
                            A.ScreenAt(A.sim.Boss.Position, 0),
                            1000,
                            age,
                            1.12f,
                            .2f,
                            1); // _1_1 f0 CIRCLE 1000 following
                    }
                    else if (a == 10 && psd31Key != startTick)
                    {
                        psd31Key = startTick;
                        psd31Start = startTick;
                        psd31Pos = A.sim.Boss.Position;
                        psd31Face = face;
                    } // _3_1 f0 B1, not following
                    else if (a == 14 && psd5Key != startTick)
                    {
                        psd5Key = startTick;
                        psd5Start = startTick;
                        psd5Pos = A.sim.Boss.Position;
                    } // _5 f0 B1, not following
                }

                {
                    float life = (A.PresentationVisualTick - psd31Start) / 60f;

                    if (life >= 0 && life <= 1.2f)
                    {
                        A.DrawSimpleWarningCircle(
                            A.ScreenAt(psd31Pos, 0),
                            500,
                            life,
                            1f,
                            .2f,
                            1); // CIRCLE 500 TIME 1000 POST 200 VIOLET (DRAW DEPTH LEVEL 1)
                        for (int k = 0; k < Psd31Box.Length; k++)
                        { // BOX SIZE 1000 60 POS PARENT 0 0 ROTATE ANGLE r: forward 1000 from the boss, mirrored facing left; NO GAUGE
                            float deg = Psd31Box[k], r = deg * Mathf.Deg2Rad;
                            var at = A.ScreenAt(PnsOff(psd31Pos, psd31Face * 500f * Mathf.Cos(r), -500f * Mathf.Sin(r)), 0);
                            var saved = A.MapSpace(at);
                            RotateLocal(-psd31Face * deg, at);
                            A.DrawSimpleWarningBox(at, 1000, 60, life, 1f, .2f, 0, true);
                            GUI.matrix = saved;
                        }
                    }
                }
                {
                    float life = (A.PresentationVisualTick - psd5Start) / 60f;

                    if (life >= 0 && life <= 1.98f)
                    {
                        A.DrawSimpleWarningCircle(A.ScreenAt(psd5Pos, 0), 2000, life, 1.48f, .5f, 0);
                    }
                } // CIRCLE 2000 TIME 1480 POST 500
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.ProtoSdWarnCircle)
                    { // warning_circle B1 (Parry_On 1, VIOLET) / B0
                        var c = A.ScreenAt(o.Position, 0);
                        float life = A.PnsLife(o);
                        int tone = o.Variant == 1 ? 1 : 0;
                        A.DrawSimpleWarningCircle(c, o.MaxHp, life, o.Required / 1000f, 1f, tone);
                        A.DrawSimpleWarningCircleAlpha(c, o.Hp, life, o.Progress / 1000f, .1f, tone, 1f, 0f);
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoSdWarnLine)
                    { // warning_line B0 / B1: BOX length x width from the line's position, ROTATE, VIOLET
                        bool tracked = o.Counter != 0;
                        int dir = tracked ? 1 : (o.Direction < 0 ? -1 : 1);
                        float deg = tracked ? o.ArcHeight : 0f, r = deg * Mathf.Deg2Rad, len = o.MaxHp;
                        var at = A.ScreenAt(PnsOff(o.Position, dir * len * .5f * Mathf.Cos(r), -len * .5f * Mathf.Sin(r)), 0);
                        var saved = A.MapSpace(at);
                        RotateLocal(-dir * deg, at);
                        A.DrawSimpleWarningBox(at, len, o.Variant, A.PnsLife(o), o.Required / 1000f, 1f, 1);
                        GUI.matrix = saved;
                    }
                }
            }

            // ---------------- cover pass: [normal] objects ----------------
            void DrawProtoSdCover()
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
                        case NabelObjectiveKind.ProtoSdTarget:
                            {
                                float mark = o.StartHeight + PdaTargetHeight;
                                var m = A.ScreenAt(PnsOff(o.Position, 0, 1), mark);

                                if (o.State == 0)
                                {
                                    A.PnsOnce(
                                        "pda_to_targetfront_01",
                                        life,
                                        A.ScreenAt(PnsOff(o.Position, 0, 2), 0),
                                        face,
                                        1); // Start B1: TargetFront_01 TARGET 0 2 MAP 0
                                    A.PnsOnce("pda_to_targetmark_00", life, m, face, 1);
                                }                                                 // TargetMark_00 TARGET 0 1 o:Target_Height
                                else if (o.State == 1)
                                {
                                    A.AnimaClip(
                                        "pda_to_targetmark_loop_00",
                                        age,
                                        m,
                                        face,
                                        1);                          // Loop ON SET ACTION Loop_Effect
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoSdLaserTarget:
                            {
                                var at = A.ScreenAt(o.Position, 0);

                                if (o.State == 0)
                                {
                                    A.PnsOnce("psd_lt_targetstartbottom_00", life, at, face, 1);     // Start T0 B0 (follows)
                                }
                                else
                                {
                                    A.AnimaClip("psd_lt_targetloopbottom_00", age, at, face, 1);             // Loop ON SET ACTION (follows)
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoSdDrone:
                            {
                                var at = A.ScreenAt(o.Position, o.StartHeight);
                                var back = A.ScreenAt(PnsOff(o.Position, 0, -1), o.StartHeight);
                                float shot = ProtoSwordDanceRules.DroneShotMs / 1000f,
                                    since = o.State == 0
                                    ? life - shot
                                    : ProtoSwordDanceRules.DroneWaitMs / 1000f - shot + age; // time since the shot (T1 > 1700)
                                if (o.State == 0 && o.Required == 0)
                                {
                                    A.PnsOnce(
                                        "psd_dr_lasercharge_robot_start",
                                        life,
                                        back,
                                        face,
                                        1); // Start_Drone TARGET 0 -1 0, follows, deleted at the shot
                                }

                                if (o.Required == 1 || o.State == 1)
                                {
                                    A.AnimaClip(
                                        "psd_dr_robot_shot",
                                        Mathf.Max(0, since),
                                        back,
                                        face,
                                        1); // Loop_Drone (follows) until the drone goes
                                }

                                if (o.State == 1)
                                {
                                    A.AnimaClip(
                                        "psd_dr_laserc_00",
                                        age,
                                        A.ScreenAt(o.Position, 0),
                                        face,
                                        1);       // Loop B0 Laser_Loop TARGET 0 0 MAP 0, follows x / y
                                    const float step = ProtoSwordDanceRules.DroneBottomMs / 1000f;

                                    for (int k = (int)(age / step); k >= 0; k--)
                                    {
                                        float t = age - k * step;

                                        if (t >= A.PnsLen("psd_dr_pulseexphalfsphere_front"))
                                        {
                                            break; // T1 PulseExpHalfSphere_Front SCALE 120, follows
                                        }

                                        A.PnsOnce("psd_dr_pulseexphalfsphere_front", t, A.ScreenAt(o.Position, 0), face * 1.2f, 1.2f);
                                    }
                                }

                                break;
                            }
                    }
                }
            }

            // ---------------- HUD: Groggy f10 TARGET CASTING 10000 (called from DrawNabelElementHud) ----------------
            internal void DrawProtoSdGroggyGauge()
            {
                if (!PnsPhase)
                {
                    return;
                }

                var clock = PnsClock();

                if (clock == null || clock.SourceAction != PsdBase + 15)
                {
                    return;
                }

                float t = (clock.Age - ProtoSwordDanceRules.GroggyAtMs / 1000f) / (ProtoSwordDanceRules.GroggyAppendageMs / 1000f);

                if (t < 0 || t > 1)
                {
                    return;
                }

                A.DrawSourceScreenGauge(
                    3544,
                    1f - t,
                    new Color32(0, 255, 0, 255),
                    ""); // [EX GAUGE MODE] [IMG] Monster/MonsterFace.img 2544, [COLOR] 0 255 0, [REVERSE GAUGE]; [NAME] unresolved
            }

            void ResetProtoSdClient()
            {
                psd31Key = psd5Key = int.MinValue;
                psd31Start = psd5Start = -1e9f;
            }
        }
    }
}
