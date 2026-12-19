using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v202: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Overload group (server RaidSimulation.ProtoOverload.cs; spec
    //  Research/prototype-ai-20261115/OVERLOAD-SPEC.md 2-12 and 14). Draws only what the server syncs: the clock zone ProtoNsClock (SourceAction
    //  90 + action, 90..100 -- 100 = Overload_2_End is still group 9: 0 Attack_On, 1 OverLoad_0, 2 OverLoad_1, 3 OverLoad_2, 4 Overload_Parry, 5
    //  Attack_Off, 6 Overload_Loop, 7 / 8 / 9 Overload_2_1 / 2_2 / 2_3, 10 Overload_2_End; Facing; Offset = (boss z px, Parrying_Attack);
    //  InnerRadius = the TARGET CASTING time left in ms; Age), the events ProtoOlDash (Dash_Angle) and ProtoOlSphereHit (target = the hit player),
    //  and the EldirObjects kinds ProtoOlAttack / ProtoOlShock / ProtoOlSphere / ProtoOlField (ProtoOlManager and ProtoOlWave have no picture: their
    //  BASE ANIs Overload_Warning / ShockWave/Dummy carry no image). scrren_slash_thin, screen_slash_ex, ring_slash, pulse_bullet, the converter and
    //  normal_slash_ring_effecter are drawn by the v194 / v196 code from their synced fields. Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py
    //  Artifacts/proto-overload-20261115/stages.json, 67 stages, ids pol_*); Attack_On / Off, Dash_Effect Boost_00 / Boost_Dodge / BoostStartSmoke_00 /
    //  BoostEndSmoke_00, JustFrameEffect, Normal_Slash Slash_0..2_00 / _Bottom_00 are the v194 pns_* stages, Spinning Spin_Loop_Effect_00 / FrontDust_00
    //  [CREATE ANIMATION OBJECT] / [SUB ANI] / [CREATE SIMPLE WARNING] (action/464672-464681, pobj/589440-589460).
    //   body    the actions' BASE ANIs overload_0 / _1 (LOOP) / _2 / overload_parry / overload_loop (LOOP) / overload_2_0 / 2_1 / 2_2 / 2_4 on the
    //           clock's age (original frame order / DELAY / IMAGE POS), at the boss's floor point lifted by the synced z.
    //   _0      f0 Dash_Front_Body (ID Dash_Body, TARGET 0 0 0, follows, deleted at f4 680), Boost_00 (TARGET 0 1 100, ROTATE BY DEGREE o:Dash_Angle =
    //           the ProtoOlDash value, follows) and Boost_Dodge (follows) twice (B0 / B1 and B7 both make them), BoostStartSmoke_00 (MAP 0, BOTTOM)
    //           MY OPPOSITE DIRECTION (B0 / B1) and MY DIRECTION (B7); f3 (640) BoostEndSmoke_00 (opposite, BOTTOM); f5 (1180) Overload_Start_00 (TARGET
    //           0 1 0) / _Back_00 (0 -1 0) / _Bottom_00 (BOTTOM); f6 (1240) CIRCLE 900 TIME 5000 POST 200 Clositer_Red where the boss is (it outlives
    //           the action: DESTROY WHEN PARENT DIE only).
    //   _2      f1 (1500) Overload_End_00 (TARGET 0 1 0) / _End_Back_00 (0 -1 0) / Overload_Last_Bottom_00 (BOTTOM).
    //   _2 f9 -> the TARGET CASTING 12000 screen gauge: [EX GAUGE MODE] face MonsterFace.img 2544, [COLOR] 255 0 0, filling over the cast (the
    //           v86 BossPatternGauge parts, RaidDemoApp.NabelElementHud.cs), from the clock's InnerRadius.
    //   2_1     f3 / f10 / f15 / f21 (700 / 2240 / 3200 / 4240) Normal_Slash Slash_0_00 / _1_00 / _2_00 / _1_00 (TARGET 0 1 0) + Slash_0_Bottom_00 /
    //           _1_Bottom_00 / _2_Bottom_00 / _1_Bottom_01 (BOTTOM).
    //   2_2     f0 CIRCLE 500 TIME 1200 POST 1540 Clositer_Red; f3-f23 (1200-2740) Spin_Loop_Effect_00 (NORMAL, deleted at f23); 1200 / 1700 / 2200 /
    //           2700 FrontDust_00 (NORMAL) + SpinCrackA_00 (BOTTOM); f23 Slash_2_00 + Slash_2_Bottom_00.
    //   2_3     f5 (540) Overload_Start trio; f46 (3800) Overload_End_00 / _End_Back_00 / Overload_Last_Bottom_00.
    //   End     f1 (1000) Parrying_Attack 1: RING 1200 / 600 Clositer_Red + CIRCLE 600 VIOLET NO GAUGE, else CIRCLE 1200 Clositer_Red NO GAUGE, TIME
    //           2340 POST 200 (they outlive a parry: DESTROY WHEN PARENT DIE); f5 (3340) Slash_Last_00 (TARGET 0 1 0) + Slash_Last_Bottom_00 (BOTTOM).
    //   Parry   f0 Slash_Last_00 / _Bottom_00, Counter_Effect_00 / _Cover_00 (TARGET 30 1 70); T3 / T4 [CHECK TIME] 150 until f5 (440):
    //           JustFrameEffect BoostEndSmoke_00 (BOTTOM) at 150 / 300.
    //   overload_attack  Warning: CIRCLE 300 TIME o:Warning_Time POST 200 (fixed: not following; tracking: FOLLOWING + CIRCLE 200 TIME
    //           o:Following_Time BG ALPHA 0), at the synced (followed) position; Overload_Attack: MapAttackObject_Body + SUB _05 (layer -1) / _07
    //           (layer 1); f0 MapAttackObject_08 (TARGET 0 1 MAP 0) + OverLoad_Bottom_00 (BOTTOM); 582 OverLoad_Attack_End_00 (TARGET 0 1 MAP 0) --
    //           animation objects that outlive the DESTROY at 702.
    //   overload_electricshock  BoomDome029_05 (no image) + SUB _06.._27 (layers 1..22) until the DESTROY at f15 (1730); f0 BoomDome029_00 (MAP 0, BOTTOM).
    //   overload_arcsphere  Start: ArcSphere_Start_00 + SUB _01 / _02; f0 AttackFall001_00 (TARGET 0 1 0), SignGround016_00 (TARGET 0 1 MAP 0, FOLLOW
    //           1 1 0, DESTROY WHEN PARENT DIE), overload_tracker's TrackerStart DronS_Start (POS 0 1 0 on the sphere, z = the sphere's, SET DIRECTION
    //           RIGHT); Loop / End: ArcSphere_Loop_00 + SUB _01 / _02 (LOOP) at the synced orbit point / z; Loop T2 on a hit: ArcSphere/PulseHit_00 on
    //           the hit player (TARGET, FOLLOW 1 1 1; event ProtoOlSphereHit); End T1 (past 2300): ArcSphere_00 (TARGET 0 1 0) where the sphere was.
    //   overload_shockfield  Warning: RING 3000 / 1000 TIME 1200 POST 200 Clositer_Red; Start: overload_fieldmask's FloorElectricRing_01 (MAP 0,
    //           BOTTOM, CREATE FADE IN 420, DELETE FADE OUT 480 when the mask goes at ShockField_End 420 / with its parent).
    // Readings (not engine-confirmed): as v194-v201 (an effect that does not follow is placed where the boss / object is on the frame this client
    //  first sees its moment; BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER parts in the cover pass; passive objects of layer
    //  [normal] in the cover pass); two animation objects with the same [ANIMATION ID] made on one frame (_0's Dash_Body from B0 / B1 and B7) are
    //  drawn once (as v200), the ID-less duplicates twice; the sphere's End restarts its (same) Loop ANI at the action change.
    // Not drawn (reported): [CREATE SIMPLE WARNING] [TYPE] ARC (2_1's three 1000 x 60 arcs and overload_electricwave's 2000 x Range arc) -- the
    //  renderer has ARC RING only and the ARC drawing rule (what SIZE's two values are, DIRECTION RIGHT, ROTATE sign) is unconfirmed (spec [미확인
    //  12]; ENGINE-Q2-MOVE-GEOM 4 confirms the hit area only); overload_electricwave's [SIMPLE WARNING AREA GENERATOR] ArcRing lightning
    //  (Lightning_Exp_Normal_00 / _Bottom_00 spacing [AUTO CREATE DISTANCE] 80 40 0 unconfirmed, spec [미확인 13]); the tracker's Tracker loop
    //  (DronS_Loop_0..7 chosen from circleToEllipseAngle(getAngle(...), 0.3), whose formula is unconfirmed, spec [미확인 20]); overload_shockfield's
    //  FloorElectric_Start / FloorElectric / FloorElectric_End floor (drawn through [ADD TARGET SHADER MASK OBJECT] OUT with the fieldmask's
    //  Ring_Mask 1000px mask -- the client has no shader-mask pass, and unmasked it would cover the safe circle); the casting gauge's [NAME]
    //  (0x5a5fcef resolves only to the key Eldirh_Phase_2_Overload_Casting, the display text is not in the readable tables); [MAP EDGE CLIPPING Y
    //  POS]; sounds / voices, SHAKING, FLASH SCREEN; the parry checker ANI.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PolBodyIds =
            {
                "pns_body_on",
                "pol_body_0",
                "pol_body_1",
                "pol_body_2",
                "pol_body_p",
                "pns_body_off",
                "pol_body_loop",
                "pol_body_21",
                "pol_body_22",
                "pol_body_23",
                "pol_body_end"
            };
            static readonly string[] PolShockSub ={"pol_sh_06","pol_sh_07","pol_sh_08","pol_sh_09","pol_sh_10","pol_sh_11","pol_sh_12","pol_sh_13","pol_sh_14","pol_sh_15","pol_sh_16",
   "pol_sh_17","pol_sh_18","pol_sh_19","pol_sh_20","pol_sh_21","pol_sh_22","pol_sh_23","pol_sh_24","pol_sh_25","pol_sh_26","pol_sh_27"};
            static readonly int[] Pol21SlashMs = { 700, 2240, 3200, 4240 };
            static readonly string[] Pol21Slash = { "pns_fx_slash0", "pns_fx_slash1", "pns_fx_slash2", "pns_fx_slash1" },
                Pol21SlashB =
            {
                "pns_fx_slash0_b",
                "pns_fx_slash1_b",
                "pns_fx_slash2_b",
                "pol_fx_slash1_b1"
            };
            static readonly int[] Pol22CrackMs = { 1200, 1700, 2200, 2700 }, PolParrySmoke = { 150, 300 };
            const int ProtoOlGroupClient = RaidSimulation.ProtoOlGroup, PolBase = 90;
            // ---------------- the last Dash_Angle (event ProtoOlDash) by sim tick ----------------
            int polDashTick = int.MinValue;
            float polDashDeg;

            void PolTrackEvents()
            {
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];

                    if (e.Kind == "ProtoOlDash")
                    {
                        int tick = Mathf.RoundToInt(A.sim.TickIndex - e.Age * 60f);

                        if (tick > polDashTick)
                        {
                            polDashTick = tick;
                            polDashDeg = e.Value;
                        }
                    }
                    else if (e.Kind == RaidSimulation.ProtoOlSphereHit && e.TargetId >= 0)
                    {
                        PolAddPulseHit(Mathf.RoundToInt(A.sim.TickIndex - e.Age * 60f), e.TargetId);
                    }
                }
            }
            // ---------------- the body (actor pass; called from DrawProtoNsBody for group 9) ----------------
            int polCapKey = -1, polCapSlot = -1;

            bool DrawProtoOlBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 10)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                PnsConverterCast(body, face, false);
                bool drawn = A.AnimaClip(PolBodyIds[a], age, body, 1.05f * face, 1.05f);

                if (a == 1)
                { // _0 f0 B0 / B1 + B7
                    PspWindow(
                        "pls_dash_front_body",
                        age,
                        0f,
                        .68f,
                        body,
                        face);                                         // Dash_Body TARGET 0 0 0, follows; f4 DELETE
                    if (polDashTick >= startTick - 2 && polDashTick <= startTick + 4)
                    {
                        var up = A.ScreenAt(A.sim.Boss.Position, z + 100);
                        A.PnsTurned("pns_dash_boost_00", age, up, face, polDashDeg);
                        A.PnsTurned("pns_dash_boost_00", age, up, face, polDashDeg);
                    } // Boost_00 TARGET 0 1 100 ROTATE o:Dash_Angle x 2
                    A.PnsOnce("pns_dash_boost_dodge", age, body, face, 1);
                    A.PnsOnce("pns_dash_boost_dodge", age, body, face, 1);  // Boost_Dodge TARGET 0 1 0, follows, x 2
                }
                else if (a == 8 && age >= 1.2f && age < 2.74f)
                {
                    A.AnimaClip("psp_fx_spinloop", age - 1.2f, body, face, 1);            // 2_2 f3 Spin_Loop (NORMAL), deleted at f23
                }

                PnsConverterCast(body, face, true);

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = startTick * 128 + phase;

                    if (key != polCapKey)
                    {
                        polCapKey = key;
                        polCapSlot = -1;
                    }

                    if (slot != polCapSlot)
                    {
                        polCapSlot = slot;
                        Qa.Capture("proto-ol-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("000") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PolAddFx(AttackZone clock)
            {
                PolTrackEvents();
                int phase = clock.SourceAction, a = phase - PolBase;

                if (a < 0 || a > 10)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 64 + phase) * 256) + (1L << 59);
                var boss = (Vector2)A.sim.Boss.Position;
                const string start = "pns_dash_booststartsmoke_00", end = "pns_dash_boostendsmoke_00";

                if (a == 1)
                {
                    if (PdaDue(age, 0, start))
                    {
                        PnsAdd(baseKey + 1, start, boss, 0, startTick, -face, 0);
                        PnsAdd(baseKey + 2, start, boss, 0, startTick, face, 0);
                    } // B0 / B1 MY OPPOSITE, B7 MY DIRECTION, BOTTOM MAP 0
                    if (PdaDue(age, 640, end))
                    {
                        PnsAdd(
                            baseKey + 3,
                            end,
                            boss,
                            0,
                            startTick + 640 * .06f,
                            -face,
                            0);                   // f3 B3 MY OPPOSITE, BOTTOM MAP 0
                    }

                    PolStartTrio(baseKey + 4, age, 1180, boss, z, startTick, face);                                          // f5 B9
                }
                else if (a == 3)
                {
                    PolEndTrio(baseKey + 10, age, 1500, boss, z, startTick, face);                              // _2 f1 B3
                }
                else if (a == 7)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        int ms = Pol21SlashMs[k];

                        if (PdaDue(age, ms, Pol21Slash[k]))
                        {
                            PnsAdd(baseKey + 20 + 2 * k, Pol21Slash[k], boss, z, startTick + ms * .06f, face, 2);    // TARGET 0 1 0
                        }

                        if (PdaDue(age, ms, Pol21SlashB[k]))
                        {
                            PnsAdd(baseKey + 21 + 2 * k, Pol21SlashB[k], boss, z, startTick + ms * .06f, face, 0);
                        }
                    } // TARGET 0 0 0 BOTTOM
                }
                else if (a == 8)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        int ms = Pol22CrackMs[k]; // T2 [CHECK TIME EX] 500 [IMMEDIATE] -> B2
                        if (PdaDue(age, ms, "psp_fx_frontdust"))
                        {
                            PnsAdd(baseKey + 30 + 2 * k, "psp_fx_frontdust", boss, z, startTick + ms * .06f, face, 2);
                        }

                        if (PdaDue(age, ms, "psp_fx_spincracka"))
                        {
                            PnsAdd(baseKey + 31 + 2 * k, "psp_fx_spincracka", boss, z, startTick + ms * .06f, face, 0);
                        }
                    }

                    if (PdaDue(age, 2740, "pns_fx_slash2"))
                    {
                        PnsAdd(baseKey + 40, "pns_fx_slash2", boss, z, startTick + 2740 * .06f, face, 2);       // f23 B3 NORMAL
                    }

                    if (PdaDue(age, 2740, "pns_fx_slash2_b"))
                    {
                        PnsAdd(baseKey + 41, "pns_fx_slash2_b", boss, z, startTick + 2740 * .06f, face, 0);   // BOTTOM
                    }
                }
                else if (a == 9)
                {
                    PolStartTrio(baseKey + 50, age, 540, boss, z, startTick, face);                                           // f5 B0
                    PolEndTrio(baseKey + 55, age, 3800, boss, z, startTick, face);                                            // f46 B2
                }
                else if (a == 10)
                {
                    if (PdaDue(age, 3340, "pol_fx_slashlast"))
                    {
                        PnsAdd(baseKey + 60, "pol_fx_slashlast", boss, z, startTick + 3340 * .06f, face, 2);       // f5 B2 TARGET 0 1 0
                    }

                    if (PdaDue(age, 3340, "pol_fx_slashlast_b"))
                    {
                        PnsAdd(baseKey + 61, "pol_fx_slashlast_b", boss, z, startTick + 3340 * .06f, face, 0);   // BOTTOM
                    }
                }
                else if (a == 4)
                {
                    if (PdaDue(age, 0, "pol_fx_slashlast"))
                    {
                        PnsAdd(baseKey + 70, "pol_fx_slashlast", boss, z, startTick, face, 2);                    // B0
                    }

                    if (PdaDue(age, 0, "pol_fx_slashlast_b"))
                    {
                        PnsAdd(baseKey + 71, "pol_fx_slashlast_b", boss, z, startTick, face, 0);
                    }

                    if (PdaDue(age, 0, "pns_jf_counter_effect_00"))
                    {
                        var w = PnsOff(boss, face * 30f, 0); // B2 TARGET 30 1 70
                        PnsAdd(baseKey + 72, "pns_jf_counter_effect_00", w, z + 70, startTick, face, 2);
                        PnsAdd(baseKey + 73, "pns_jf_counter_effect_cover_00", w, z + 70, startTick, face, 3);
                    }

                    for (int k = 0; k < PolParrySmoke.Length; k++)
                    {
                        if (PdaDue(age, PolParrySmoke[k], "pns_jf_boostendsmoke_00"))
                        {
                            PnsAdd(
                                baseKey + 74 + k,
                                "pns_jf_boostendsmoke_00",
                                boss,
                                z,
                                startTick + PolParrySmoke[k] * .06f,
                                face,
                                0); // T3 / T4 BOTTOM
                        }
                    }
                }
            }

            // Overload_Start_00 (TARGET 0 1 0) / _Back_00 (TARGET 0 -1 0) / _Bottom_00 (BOTTOM), ID Overload_Loop
            void PolStartTrio(long key, float age, int ms, Vector2 boss, float z, int startTick, int face)
            {
                if (PdaDue(age, ms, "pol_fx_start_00"))
                {
                    PnsAdd(key, "pol_fx_start_00", boss, z, startTick + ms * .06f, face, 2);
                }

                if (PdaDue(age, ms, "pol_fx_start_back_00"))
                {
                    PnsAdd(key + 1, "pol_fx_start_back_00", boss, z, startTick + ms * .06f, face, 1);
                }

                if (PdaDue(age, ms, "pol_fx_start_bottom_00"))
                {
                    PnsAdd(key + 2, "pol_fx_start_bottom_00", boss, z, startTick + ms * .06f, face, 0);
                }
            }

            // Overload_End_00 (TARGET 0 1 0) / _End_Back_00 (TARGET 0 -1 0) / Overload_Last_Bottom_00 (BOTTOM)
            void PolEndTrio(long key, float age, int ms, Vector2 boss, float z, int startTick, int face)
            {
                if (PdaDue(age, ms, "pol_fx_end_00"))
                {
                    PnsAdd(key, "pol_fx_end_00", boss, z, startTick + ms * .06f, face, 2);
                }

                if (PdaDue(age, ms, "pol_fx_end_back_00"))
                {
                    PnsAdd(key + 1, "pol_fx_end_back_00", boss, z, startTick + ms * .06f, face, 1);
                }

                if (PdaDue(age, ms, "pol_fx_last_bottom_00"))
                {
                    PnsAdd(key + 2, "pol_fx_last_bottom_00", boss, z, startTick + ms * .06f, face, 0);
                }
            }

            // ---------------- per object: effects made on a state's entry, and what an object leaves when it goes ----------------
            struct PolSeen
            {
                public int Id, Dir;
                public Vector2 World;
                public float Z, Age;
                public bool Mark;
            }
            readonly PolSeen[] polSpheres = new PolSeen[48];
            int polSphereN;

            void PolObjectFx()
            {
                for (int i = 0; i < polSphereN; i++)
                {
                    polSpheres[i].Mark = false;
                }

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
                        case NabelObjectiveKind.ProtoOlAttack:
                            if (o.State == 1)
                            { // Overload_Attack T0 f0 B0: MapAttackObject_08 (TARGET 0 1 MAP 0) + OverLoad_Bottom_00 (MAP 0, BOTTOM); T1 582 B1: OverLoad_Attack_End_00
                                PnsAdd(PnsObjKey(o, 1, 0), "pol_at_mao_08", o.Position, 0, o.StateStartTick, face, 2);
                                PnsAdd(PnsObjKey(o, 1, 1), "pol_at_overload_bottom_00", o.Position, 0, o.StateStartTick, face, 0);
                                PnsAdd(
                                    PnsObjKey(o, 1, 2),
                                    "pol_at_overload_attack_end_00",
                                    o.Position,
                                    0,
                                    o.StateStartTick + 582 * .06f,
                                    face,
                                    2);
                            }
                            break;
                        case NabelObjectiveKind.ProtoOlShock:
                            PnsAdd(PnsObjKey(o, 0, 0), "pol_sh_00", o.Position, 0, o.SpawnTick, face, 0);
                            break; // f0 BoomDome029_00 MAP 0 BOTTOM
                        case NabelObjectiveKind.ProtoOlSphere:
                            {
                                PnsAdd(
                                    PnsObjKey(o, 0, 0),
                                    "pol_sp_attackfall001_00",
                                    o.Position,
                                    ProtoOverloadRules.SphereStartZ,
                                    o.SpawnTick,
                                    face,
                                    2); // Start T1 B1 TARGET 0 1 0 (z = the sphere's 50)
                                int slot = -1;

                                for (int k = 0; k < polSphereN; k++)
                                {
                                    if (polSpheres[k].Id == o.Id)
                                    {
                                        slot = k;
                                        break;
                                    }
                                }

                                if (slot < 0)
                                {
                                    if (polSphereN >= polSpheres.Length)
                                    {
                                        break;
                                    }

                                    slot = polSphereN++;
                                }

                                polSpheres[slot] = new PolSeen
                                {
                                    Id = o.Id,
                                    Dir = face,
                                    World = o.Position,
                                    Z = o.StartHeight,
                                    Age = o.State == 2 ? A.PnsAge(o) : -1f,
                                    Mark = true
                                };
                                break;
                            }
                    }
                }

                // a sphere gone since the last frame after its End's 2300 ms: ArcSphere_End T1 B1 ArcSphere_00 (TARGET 0 1 0) where it was (not after a neutralize cut)
                int n = 0;

                for (int i = 0; i < polSphereN; i++)
                {
                    var s = polSpheres[i];

                    if (s.Mark)
                    {
                        polSpheres[n++] = s;
                        continue;
                    }

                    if (s.Age >= ProtoOverloadRules.SphereEndMs / 1000f - .1f)
                    {
                        PnsAdd((1L << 60) + s.Id, "pol_sp_arcsphere_00", s.World, s.Z, A.sim.TickIndex, s.Dir, 2);
                    }
                }

                for (int i = n; i < polSphereN; i++)
                {
                    polSpheres[i] = default(PolSeen);
                }

                polSphereN = n;
            }

            // ---------------- ArcSphere/PulseHit_00 on the hit player (TARGET, FOLLOW AXIS 1 1 1) ----------------
            struct PolHit
            {
                public int Tick, Player;
            }
            readonly PolHit[] polHits = new PolHit[16];
            int polHitN;

            void PolAddPulseHit(int tick, int player)
            {
                for (int i = 0; i < polHitN; i++)
                {
                    if (polHits[i].Tick == tick && polHits[i].Player == player)
                    {
                        return;
                    }
                }

                if (polHitN >= polHits.Length)
                {
                    for (int i = 1; i < polHitN; i++)
                    {
                        polHits[i - 1] = polHits[i];
                    }

                    polHitN--;
                }

                polHits[polHitN++] = new PolHit { Tick = tick, Player = player };
            }

            void PolDrawPulseHits()
            {
                int n = 0;

                for (int i = 0; i < polHitN; i++)
                {
                    var h = polHits[i];
                    float t = (A.PresentationVisualTick - h.Tick) / 60f;

                    if (t >= A.PnsLen("pol_sp_pulsehit_00"))
                    {
                        continue;
                    }

                    polHits[n++] = h;

                    if (t < 0)
                    {
                        continue;
                    }

                    Vector2 at;

                    if (!PolPlayerPoint(h.Player, out at))
                    {
                        continue;
                    }

                    A.PnsOnce("pol_sp_pulsehit_00", t, at, 1, 1);
                }

                polHitN = n;
            }

            bool PolPlayerPoint(int id, out Vector2 at)
            {
                at = default(Vector2);
                var ps = A.sim.Players;

                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i];

                    if (p.Id != id)
                    {
                        continue;
                    }

                    Vector2 shown;

                    if (!A.displayPositions.TryGetValue(p.Id, out shown))
                    {
                        shown = p.Position;
                    }

                    float h;

                    if (!A.displayHeights.TryGetValue(p.Id, out h))
                    {
                        h = p.JumpHeight;
                    }

                    at = A.ScreenAt(shown, h * ProtoSlashRules.HeightPx);
                    return true;
                }

                return false;
            }
            // ---------------- floor pass: BOTTOM object parts (called from DrawProtoNsGround after PnsDrawFx(0, 1)) ----------------
            int polRingId = -1;
            float polRingStart, polRingEnd = -1;
            Vector2 polRingPos;

            void DrawProtoOlGroundParts()
            {
                var list = A.sim.EldirObjects;
                bool fieldSeen = false;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.ProtoOlSphere) // SignGround016_00 TARGET 0 1 MAP 0, FOLLOW AXIS 1 1 0, DESTROY WHEN PARENT DIE (LOOP)
                    {
                        A.AnimaClip("pol_sp_signground016_00", A.PnsLife(o), A.ScreenAt(o.Position, 0), o.Direction < 0 ? -1 : 1, 1);
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoOlField)
                    {
                        if (o.State >= 1 && polRingId != o.Id)
                        {
                            polRingId = o.Id;
                            polRingStart = o.State == 1 ? o.StateStartTick : A.PresentationVisualTick;
                            polRingEnd = -1;
                            polRingPos = o.Position;
                        } // fieldmask made on Start's LIMIT 1
                        if (o.Id == polRingId)
                        {
                            fieldSeen = true;

                            if (o.State == 3 && polRingEnd < 0)
                            {
                                polRingEnd = o.StateStartTick + ProtoOverloadRules.FieldStartMs * .06f;
                            }
                        } // ShockField_End f1 (420): fieldmask DESTROY
                    }
                }

                if (polRingId >= 0)
                {
                    if (!fieldSeen && polRingEnd < 0)
                    {
                        polRingEnd = A.PresentationVisualTick; // the field (and its mask) went without ShockField_End (a neutralize cut)
                    }

                    float t = (A.PresentationVisualTick - polRingStart) / 60f, alpha = Mathf.Clamp01(t / .42f);                 // CREATE FADE IN 420
                    if (polRingEnd >= 0)
                    {
                        float d = (A.PresentationVisualTick - polRingEnd) / 60f;

                        if (d >= .48f)
                        {
                            polRingId = -1;
                            return;
                        }

                        if (d > 0)
                        {
                            alpha *= 1f - d / .48f;
                        }
                    } // DELETE FADE OUT 480
                    if (t >= 0 && alpha > 0)
                    {
                        var keep = A.animaClipTint;
                        A.animaClipTint = new Color(1, 1, 1, alpha);
                        A.AnimaClip("pol_fd_floorelectricring_01", t, A.ScreenAt(polRingPos, 0), 1, 1);
                        A.animaClipTint = keep;
                    }
                }
            }
            // ---------------- floor pass: SIMPLE WARNINGs (called at the end of DrawProtoNsGround) ----------------
            int polWarnKey = int.MinValue, polEndKey = int.MinValue, polEndTone;
            float polWarnStart = -1e9f, polEndStart = -1e9f;
            Vector2 polWarnPos, polEndPos;

            void DrawProtoOlGround(AttackZone clock)
            {
                if (clock != null && clock.Age >= 0)
                {
                    int a = clock.SourceAction - PolBase;
                    float age = clock.Age + A.PresentationExtrapolation();
                    int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);

                    if (a == 1 && age >= 1.24f && polWarnKey != startTick)
                    {
                        polWarnKey = startTick;
                        polWarnStart = startTick + 1240 * .06f;
                        polWarnPos = A.sim.Boss.Position;
                    } // _0 f6 B5, not following
                    if (a == 10 && age >= 1f && polEndKey != startTick)
                    {
                        polEndKey = startTick;
                        polEndStart = startTick + 1000 * .06f;
                        polEndPos = A.sim.Boss.Position;
                        polEndTone = clock.Offset.y >= 1 ? 1 : 0;
                    } // End f1 B0 / B1
                    if (a == 8)
                    {
                        A.DrawSimpleWarningCircle(
                            A.ScreenAt(A.sim.Boss.Position, 0),
                            500,
                            age,
                            1.2f,
                            1.54f,
                            0);         // 2_2 f0 B0 CIRCLE 500 TIME 1200 POST 1540
                    }
                }

                {
                    float life = (A.PresentationVisualTick - polWarnStart) / 60f;

                    if (life >= 0 && life <= 5.2f)
                    {
                        A.DrawSimpleWarningCircle(A.ScreenAt(polWarnPos, 0), ProtoOverloadRules.WarnSize, life, 5f, .2f, 0);
                    }
                } // CIRCLE 900 TIME 5000 POST 200
                {
                    float life = (A.PresentationVisualTick - polEndStart) / 60f;

                    if (life >= 0 && life <= 2.54f)
                    {
                        var c = A.ScreenAt(polEndPos, 0);

                        if (polEndTone == 1)
                        {
                            A.DrawSimpleWarningRing(
                                c,
                                ProtoOverloadRules.RingDiameter,
                                ProtoOverloadRules.RingInner,
                                life,
                                2.34f,
                                .2f,
                                0); // RING 1200 / 600 Clositer_Red
                            A.DrawSimpleWarningCircleAlpha(c, ProtoOverloadRules.RingInner, life, 2.34f, .2f, 1, 0f, 1f);
                        }                                   // CIRCLE 600 VIOLET NO GAUGE
                        else
                        {
                            A.DrawSimpleWarningCircleAlpha(c, ProtoOverloadRules.RingDiameter, life, 2.34f, .2f, 0, 0f, 1f);
                        }
                    }
                }                           // CIRCLE 1200 Clositer_Red NO GAUGE
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.ProtoOlAttack)
                    { // overload_warning.act B0 (fixed) / B1 (tracking, FOLLOWING TARGET)
                        var c = A.ScreenAt(o.Position, 0);
                        float life = A.PnsLife(o);
                        A.DrawSimpleWarningCircle(
                            c,
                            300,
                            life,
                            o.Required / 1000f,
                            .2f,
                            0);                                   // CIRCLE Warning_Size_Out 300 TIME Warning_Time POST 200
                        if (o.Variant == 1)
                        {
                            A.DrawSimpleWarningCircleAlpha(
                                c,
                                300f * ProtoOverloadRules.TrackFollowMs / ProtoOverloadRules.TrackWarnMs,
                                life,
                                o.Hp / 1000f,
                                .2f,
                                0,
                                1f,
                                0f); // CIRCLE Warning_Size_In TIME Following_Time BG ALPHA 0
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoOlField
                        && o.State <= 1) // ShockField_Warning B0 RING 3000 / 1000 TIME 1200 POST 200
                    {
                        A.DrawSimpleWarningRing(
                            A.ScreenAt(o.Position, 0),
                            3000,
                            ProtoOverloadRules.FieldSafe * 2,
                            A.PnsLife(o),
                            ProtoOverloadRules.FieldWarnMs / 1000f,
                            .2f,
                            0);
                    }
                }
            }

            // ---------------- cover pass: [normal] objects ----------------
            void DrawProtoOlCover()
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
                        case NabelObjectiveKind.ProtoOlAttack:
                            if (o.State == 1)
                            {
                                var at = A.ScreenAt(o.Position, o.StartHeight);
                                float t = A.PnsAge(o); // MapAttackObject_Body + SUB _05 (layer -1) / _07 (layer 1)
                                A.PnsOnce("pol_at_mao_05", t, at, face, 1);
                                A.PnsOnce("pol_at_mao_body", t, at, face, 1);
                                A.PnsOnce("pol_at_mao_07", t, at, face, 1);
                            }
                            break;
                        case NabelObjectiveKind.ProtoOlShock:
                            {
                                var at = A.ScreenAt(o.Position, o.StartHeight);
                                float t = A.PnsLife(o); // BoomDome029_05 (no image) + SUB _06.._27
                                for (int k = 0; k < PolShockSub.Length; k++)
                                {
                                    A.PnsOnce(PolShockSub[k], t, at, face, 1);
                                }

                                break;
                            }
                        case NabelObjectiveKind.ProtoOlSphere:
                            {
                                var at = A.ScreenAt(o.Position, o.StartHeight);

                                if (o.State == 0)
                                {
                                    float t = A.PnsAge(o);
                                    A.PnsOnce("pol_sp_arcsphere_start_00", t, at, face, 1);
                                    A.PnsOnce("pol_sp_arcsphere_start_01", t, at, face, 1);
                                    A.PnsOnce("pol_sp_arcsphere_start_02", t, at, face, 1);
                                }
                                else
                                {
                                    float t = A.PnsAge(o);
                                    A.AnimaClip("pol_sp_arcsphere_loop_00", t, at, face, 1);
                                    A.AnimaClip("pol_sp_arcsphere_loop_01", t, at, face, 1);
                                    A.AnimaClip("pol_sp_arcsphere_loop_02", t, at, face, 1);
                                }

                                A.PnsOnce(
                                    "pol_tr_start",
                                    A.PnsLife(o),
                                    at,
                                    1,
                                    1); // overload_tracker TrackerStart (POS 0 1 0, USE OBJECT ZPOS, SET DIRECTION RIGHT); its Tracker loop is not drawn (header)
                                break;
                            }
                    }
                }

                PolDrawPulseHits();
            }

            // ---------------- HUD: the TARGET CASTING 12000 screen gauge (called from DrawNabelElementHud) ----------------
            internal void DrawProtoOlCastGauge()
            {
                if (!PnsPhase)
                {
                    return;
                }

                var clock = PnsClock();

                if (clock == null || clock.SourceAction < PolBase || clock.SourceAction > PolBase + 10 || clock.InnerRadius <= 0)
                {
                    return;
                }

                float t = 1f - clock.InnerRadius / ProtoOverloadRules.CastMs;

                if (t < 0 || t > 1)
                {
                    return;
                }

                A.DrawSourceScreenGauge(
                    3544,
                    t,
                    new Color32(255, 0, 0, 255),
                    ""); // [EX GAUGE MODE] [IMG] Monster/MonsterFace.img 2544, [COLOR] 255 0 0; [NAME] unresolved (header)
            }

            void ResetProtoOlClient()
            {
                polSphereN = 0;
                polHitN = 0;
                polRingId = -1;
                polWarnStart = polEndStart = -1e9f;
                polWarnKey = polEndKey = int.MinValue;
            }
        }
    }
}
