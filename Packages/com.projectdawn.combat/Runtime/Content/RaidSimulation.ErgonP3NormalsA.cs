#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B2 -- 은자 에르곤 극 3페이즈: the AI slots 0..6 (A0-A6) and their etc chains, from
    //  Research/ergon-extreme-20261211/p3/sec-A3a-normals-0-6.md (§n below = that file). Obj kinds 220-238, ErgonP2Var 76-78.
    //  Delays = the BASE ANI DELAYs with the [LOOP END] inner sections expanded (N + 1 plays); an act left by a trigger is ended here.
    //  Timing words: "Tn" / "Bn" = the act's trigger / behavior, "f@ms" = frame start. One engine update = one sim tick (1/60 s);
    //  CHECK TIME compares with >= (as ErEvery); a CHECK TIME n < 16.7 ms runs once per tick.
    //  PROJECT RULES (this file):
    //   PR-A1 a slot chain's end goes to the waiting action through BeginErgonAct(ActStay) (EndErgonAct leaves VAct -1, which the
    //         phase-3 think never leaves: StepErgonFinalThink needs VAct == ActStay).
    //   PR-A2 the boss z (floating height, INTERP z) is not modelled: o:getZ() = 0 everywhere.
    //   PR-A3 target boxes (109119017, the crystals) are the players (as the shared foundation: ErgonP3RandomTargets).
    //   PR-A4 a frame-0 trigger of an act runs in its ON SET ACTION (ErFrame never sees frame 0 of a chained act).
    //   PR-A5 a trigger enabled by another trigger is first evaluated on the next tick (A0 T2, A2 T3 / T4, A4 T8, 109120507 T1 / T2 / T3).
    //   PR-A6 109119008 chases with speed 200 x clamp(d, 1, 500) / 250 straight toward (t.x, t.y - 80) (getAngle + SET SPEED read as
    //         "toward the target"; the dir-mirror of getAngle(.., o:getDir()) under SET SPEED without USE MY DIRECTION is 미확인).
    //   PR-A7 109119032 laser length: blocked by Loop time-bullet circles only; the timebomb_line end-cap formula (T8) is not built (미확인).
    //  미확인 (not built / reading kept): status effects ([lightning] boom.atk, [poison] ring_exp.atk) — no project mechanism;
    //   laser rotation (A5 Angle_Speed 0, A6 Target_ID 0 -> no turn, §8-3 / §9-4 #12); 109119005 Create_X_1 = 0 (§6-2 #8);
    //   109119300 first TELEPORT basis = itself (#9); E68 T4 + T7 = one hit (#10); 109119007 Max + 1 shots (#11);
    //   109119008 dummy-point 109119007 does not follow; 109123375 without its circle waits (time limit 20000 assumed).
    public static partial class ErgonP3Rules
    {
        public const int NaA0 = 3100, NaA1 = 3101, NaA2 = 3102, NaA3 = 3103, NaA4 = 3104, NaA5 = 3105, NaA6 = 3106;
        public const int NaE0 = 3200, NaE1 = 3201, NaE2 = 3202, NaE3 = 3203, NaE4 = 3204, NaE5 = 3205, NaE6 = 3206, NaE7 = 3207, NaE8 = 3208,
            NaE19 = 3219, NaE20 = 3220, NaE65 = 3265, NaE68 = 3268;
        // ErgonCastName ids (TARGET CASTING TIME, <7::Ergon_phase_3_Casting_0 / _60 / _61>): 300 + the string key number
        public const int NaCast0 = 300, NaCast60 = 360, NaCast61 = 361;
        // ErgonP2Var 76..87 (slots 0-6): o:Attack_1_Route, o:Attack_5_TimeBomb_ID (row + 1) and that row's born tick
        public const int PNaRoute1 = 76, PNaA5Circle = 77, PNaA5Born = 78;

        public const int BeadDropStartMs = 660, BeadFallMs = 1320, BeadFallY = 400, BeadImpactRadius = 350;

        public static readonly ErgonRules.Act[] ActsNormalA =
        {
            // A0 attack_0/attack_0_00_body.ani 480, inner (1,4,99) -> left by TARGET CASTING TIME 2500 (§3-1)
            ErgonRules.NewAct(NaA0, "ergon3_attack_0_00", "조화를 이룬 자", "80 100x400"),
            // E0 attack_0_01_body.ani 1060, f9@1000 -> E1 (§3-2)
            ErgonRules.NewAct(NaE0, "ergon3_attack_0_01", "조화를 이룬 자", "300 100 80x2 60x4 200 60"),
            // E1 attack_0_02_body.ani 2400, f19@2300 -> E65 (§3-3)
            ErgonRules.NewAct(NaE1, "ergon3_attack_0_02", "조화를 이룬 자", "500 80x3 60 80x3 300 100 60 100x9"),
            // E65 attack_0_03_body.ani 2540, inner (13,20,2) -> 4140 (§3-4)
            ErgonRules.NewAct(NaE65, "ergon3_attack_0_03", "조화를 이룬 자", "400 80x5 200 100 80x3 300 100x25"),
            // A1 attack_1_00_body.ani 3000, f10@2940 -> E2 (§4-1)
            ErgonRules.NewAct(NaA1, "ergon3_attack_1_00", "조화를 이룬 자", "80 1800 100x2 500 80x2 70x2 60x2"),
            // E2 moon_1/moon_1_01.ani 1200, inner (3,8,99) -> left when the bead reports Loop_End (§4-2)
            ErgonRules.NewAct(NaE2, "ergon3_attack_1_01", "조화를 이룬 자", "100x2 400 100x600"),
            // E3 moon_1/moon_1_02.ani 4560, inner (15,22,3) -> 7440 (§4-3)
            ErgonRules.NewAct(NaE3, "ergon3_attack_1_02", "조화를 이룬 자", "100 300 60x2 100 120 2000 80 200 100x5 80 120x32"),
            // A2 attack_2_00_body.ani 2360, inner (12,15,99) -> left by T4 (f12 + 1000 + 2000 = 4960) (§5-1)
            ErgonRules.NewAct(NaA2, "ergon3_attack_2_00", "조화를 이룬 자", "500 100 80 100x2 80x2 200 100x2 400 120 100x400"),
            // E4 attack_2_01_body.ani 8720 (§5-2)
            ErgonRules.NewAct(NaE4, "ergon3_attack_2_01", "조화를 이룬 자", "200 100 400 100 3000 1000 100 80 1200 80 60 100x2 2000 100x2"),
            // A3 attack_3_00_body.ani 2680, f10@2600 -> E5 (§6-1)
            ErgonRules.NewAct(NaA3, "ergon3_attack_3_00", "조화를 이룬 자", "100 300 80x2 500 80x3 300 1000 80"),
            // E5 attack_3_01_body.ani 480 LOOP -> left when 109119005 is gone (§6-2)
            ErgonRules.NewAct(NaE5, "ergon3_attack_3_01", "조화를 이룬 자", "120x4", true),
            // E6 attack_3_02_body.ani 3760 (§6-3)
            ErgonRules.NewAct(NaE6, "ergon3_attack_3_02", "조화를 이룬 자", "80x2 1000 120x12 200 120x8"),
            // A4 attack_4_00_body.ani 2700, inner (15,16,1000) -> left by T8 CHECK TIME 5000 after f14@2380 (§7-1)
            ErgonRules.NewAct(NaA4, "ergon3_attack_4_00", "조화를 이룬 자", "400 40 500 80 100 80x4 200 80x3 500 80 120x2002"),
            // E7 attack_4_01_body.ani 3500, f17@3420 -> E68 (§7-2)
            ErgonRules.NewAct(NaE7, "ergon3_attack_4_01", "조화를 이룬 자", "80 220 80x14 2000 80"),
            // E68 attack_4_02_body.ani 3260, atk Attack_Ex_4 (§7-3)
            ErgonRules.NewAct(NaE68, "ergon3_attack_4_02", "조화를 이룬 자", "100x3 220 100 220 100x2 200 120 50 100x2 600 1000 50"),
            // A5 attack_5_00_body.ani 2430, f16@2330 -> E8 (§8-1)
            ErgonRules.NewAct(NaA5, "ergon3_attack_5_00", "조화를 이룬 자", "100 120x4 60 500 80 500 50 100x4 60 100x2"),
            // E8 attack_5_01_body.ani 9180 (§8-2)
            ErgonRules.NewAct(NaE8, "ergon3_attack_5_01", "조화를 이룬 자", "500 100 200 60x3 2000 100x3 3000 100x3 2500 100"),
            // A6 attack_6_00_body.ani 3800, f16@3720 -> E19 (§9-1)
            ErgonRules.NewAct(NaA6, "ergon3_attack_6_00", "조화를 이룬 자", "100 500 80x7 200 2000 80 60x2 80x3"),
            // E19 attack_6_01_body.ani 640, inner (2,5,1000) -> left at f2@320 + TARGET CASTING 6000 = 6320 (§9-2)
            ErgonRules.NewAct(NaE19, "ergon3_attack_6_01", "조화를 이룬 자", "200 120 80x4004"),
            // E20 attack_6_02_body.ani 3540 (§9-3)
            ErgonRules.NewAct(NaE20, "ergon3_attack_6_02", "조화를 이룬 자", "200 100 500 100 80x3 100 2000 100x3"),
        };
    }

    // obj kinds of slots 0-6 (220-259). Fields: Cur = state, Cnt = state start tick (unless noted), P = ARG / vars (x 100)
    public static partial class ErgonP3Obj
    {
        public const int NaAvatar0 = 220;    // 109123562 attack_0_avatar: Cur 0 Start / 1 Loop / 2 Attack; P0..P3 to / from; Aux bits 1 init, 2 reversed, 4 ring
        public const int NaBead1 = 221;      // 109119018 attack_1_bead: Cur 0 Start / 1 Loop / 2 Drop_0 / 3 Drop_1; Aux = o:Loop_End; P0 start angle, P1 route, P2 shot, P4 volleys, P5 drop y
        public const int NaBoom1 = 222;      // 109119019 attack_1_boom (1440): Cnt = FRAME SET hits done, Aux = boom_out made
        public const int NaBoomOut1 = 223;   // 109120185 attack_1_boom_out (1550): Cnt = FRAME SET hits done
        public const int NaAnimal1 = 224;    // 109119300 attack_1_animal: P0 Move_Time, P1 Speed, P2 Parent_Angle, P3 Start_Distance, P4 angle, P5 / P6 speed, P7 updates, P8 circle born; Aux2 circle + 1
        public const int NaBulletMgr2 = 225; // 109123559 attack_2_bulletmanager: P0 Shot_Start, P1 Shot_End; Cnt = shots
        public const int NaBead2 = 226;      // 109120508 attack_2_bead: Cur 0 Start / 1 Loop / 2 Last; P0 start angle, P1 shot, P2 volleys
        public const int NaTbMgr3 = 227;     // 109119005 attack_3_timebulletmanager: P0 Angle; P1 / P2 line + 1, P3 / P4 line born; Aux bits 1 lines, 2 avatars
        public const int NaAvatar3 = 228;    // 109119006 attack_3_avatar: P0 Angle, P1 Move_X, P2 Move_Y, P3 Route, P4 / P5 from; Aux bits 1 init, 2 manager
        public const int NaBulletMgr3 = 229; // 109120507 attack_3_bulletmanager: P0 Line_Angle, P1 Bullet_Term, P2 Route, P3 Shoot_Speed, P4 Bullet_Num_Max, P5 Bullet_Num, P6 Shoot_Num, P7 Target_Angle
        public const int NaArea4 = 230;      // 109119008 attack_4_dummy_area: Cur 0 Start / 1 Loop / 2 End; P0 TimeBomb_Num_Max, P1 Num, P2 TimeBomb_Distance, P3 Bullet, P4 Area_Angle, P5 / P6 speed, P7 volleys, P8 speed updates
        public const int NaShot4 = 231;      // 109119007 attack_4_dummyshot_object: P0 TimeBomb_Scale, P1 Bullet_Num_Max, P2 Shot_Speed, P3 Bullet_Num, P4 checks; Aux = followed id + 1; Aux2 = init
        public const int NaTeleport4 = 232;  // 109123558 attack_4_teleport_object: P0 Following_Time, P1 Warning_Time; Aux = followed id + 1 (warning CIRCLE 600 drawn by the client)
        public const int NaDroneMgr5 = 233;  // 109119021 attack_5_drone_manager: P0 Target_ID, P1 Drone_Num_Max, P2 Start_Angle, P3 made; Aux = followed id + 1
        public const int NaDrone = 234;      // 109119031 chase_drone: Cur 0 Start / 1 Loop (find) / 2 delay / 3 pre / 4 move / 5 post / 6 End / 7 Off; P0..P10 ARG, P11 from y -> Start_Angle; Aux2 laser + 1
        public const int NaLaser = 235;      // 109119032 chase_laser: P0 Target_ID, P1 angle, P2 Angle_Unit_Max, P3 Pre, P4 Move, P5 Post, P6 length; Cur 0 on / 1 Laser_End; Aux = 50 ms checks
        public const int NaDeer5 = 236;      // 109123375 attack_5_deer: P0 Target_ID (row + 1), P1 / P2 from, P3 circle born; Cur 0 run / 1 Last; Aux bits 1 init, 2 ring
        public const int NaExpRing = 237;    // 109120189 attack_9_exp_ring: P0 Ring_Time, P1 Size, P2 circle born; Aux = circle + 1; Cur 0 Start / 1 Loop / 2 Last; Aux2 = hit done
        public const int NaDroneMgr6 = 238;  // 109119022 attack_6_drone_manager_0: Cur 0 Manager_0 / 1 Manager_1; P0 groups made, P1 Manager_1 checks
        public const int NaFirst = 220, NaLast = 238;
    }

    public partial class RaidSimulation
    {
        // ---------------- the boss chains ----------------

        // the chain step of an act of this file; true = handled
        bool ErgonP3NormalAStep(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;
            int dir = ErDir;

            switch (id)
            {
                case ErgonP3Rules.NaA0:
                    if (v[ErgonRules.VD] == 0)
                    {
                        // T2 (enabled by T3 f0, PR-A5) B3: 2 random target boxes -> 109119280 ARG 6000 150 2000 5000, FOLLOWING; B3 turns T2 off
                        v[ErgonRules.VD] = 1;
                        var two = new PlayerState[2];
                        int n = ErgonP3RandomTargets(two, 2);

                        for (int k = 0; k < n; k++)
                        {
                            var px = ErgonPx(two[k].Position);
                            SpawnErgonTbCircle(px.x, px.y, two[k].Id, 6000, 150, 2000, 5000);
                        }
                    }

                    if (e >= 2500)
                    {
                        ErNaCastEnd(ErgonP3Rules.NaCast0);
                        BeginErgonAct(ErgonP3Rules.NaE0, false); // T0 B0 TARGET CASTING TIME 2500 -> NEXT BEHAVIOR 1 -> B2 CUSTOM 0
                    }

                    return true;
                case ErgonP3Rules.NaE0:
                case ErgonP3Rules.NaE1:
                    ErNaTrace();

                    if (ErFrame(d, 3, e, pe))
                    {
                        ErNaFaceTo(ErNaByX(false)); // T4 f3 (E0 480 / E1 660): face the nearest (X) character again
                    }

                    if (ErFrame(d, 4, e, pe))
                    {
                        // E0 T2 f4@560: 109119281 POS 50 PARENT -80 ARG -60 60 8 600 100 / E1 f4@740: ARG 60 -60 10 600 150 (Pre_Delay 1000, Out 5000)
                        if (id == ErgonP3Rules.NaE0)
                        {
                            SpawnErgonFan(b.x + 50 * dir, b.y - 80, 0, dir, -60, 60, 8, 600, 100);
                        }
                        else
                        {
                            SpawnErgonFan(b.x + 50 * dir, b.y - 80, 0, dir, 60, -60, 10, 600, 150);
                        }
                    }

                    if (id == ErgonP3Rules.NaE0 && ErFrame(d, 9, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE1, false); // T3 f9@1000 CUSTOM 1
                    }
                    else if (id == ErgonP3Rules.NaE1 && ErFrame(d, 19, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE65, false); // f19@2300 CUSTOM 65
                    }

                    return true;
                case ErgonP3Rules.NaE65:
                    if (ErFrame(d, 8, e, pe))
                    {
                        SpawnErgonRingSeq(b.x + 80 * dir, b.y - 80, 0, dir, 0); // T4 f8@1100: 109120509 POS 80 -80 0 (no ARG -> Direction 0)
                    }

                    return ErNaEnd(d, e); // 4140
                case ErgonP3Rules.NaA1:
                    if (ErFrame(d, 3, e, pe))
                    {
                        int m = ErgonP3Find(ErgonP3Obj.MoveTarget, ErgonP3Rules.NaA1);

                        if (m >= 0)
                        {
                            // T1 f3@1980: face the marker, INTERP f3-5 (1980-2660) OFFSET 0 ACCEL
                            ErNaFaceX(ErgonObjX(m));
                            ErgonMoveTo(d, 3, 5, new Vector2(ErgonObjX(m), ErgonObjY(m)), 1);
                        }
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE2, false); // T3 f10@2940 CUSTOM 2
                    }

                    return true;
                case ErgonP3Rules.NaE2:
                    if (ErFrame(d, 3, e, pe))
                    {
                        ErgonSpawn(ErgonP3Obj.NaBead1, b.x - 20 * dir, b.y - 300, dir); // T1 f3@600 LIMIT 1: 109119018 POS -20 -300 MAP 0
                    }

                    if (ErEvery(e, pe, 3000, false))
                    {
                        ErNaAnimal(); // T3 CHECK TIME EX 3000 (IMMEDIATE one in the ON SET ACTION)
                    }

                    if (ErEvery(e, pe, 100, false))
                    {
                        int k = ErgonP3Find(ErgonP3Obj.NaBead1);

                        if (k >= 0 && ErgonObjField(k, ErgonObjRules.Aux) == 1)
                        {
                            BeginErgonAct(ErgonP3Rules.NaE3, false); // T2 100 ms: t:Loop_End == 1 -> T3 off, CUSTOM 3
                        }
                    }

                    return true;
                case ErgonP3Rules.NaE3:
                    return ErNaEnd(d, e); // 7440
                case ErgonP3Rules.NaA2:
                    if (ErFrame(d, 8, e, pe))
                    {
                        // T8 B9 f8@1240: 4 x 109123559 MAP (0,-200) 10 -100 / (0,600) -10 100 / (1550,-200) -80 -190 / (1550,600) -170 -280
                        ErgonSpawn(ErgonP3Obj.NaBulletMgr2, 0, -200, 1, 10, -100);
                        ErgonSpawn(ErgonP3Obj.NaBulletMgr2, 0, 600, 1, -10, 100);
                        ErgonSpawn(ErgonP3Obj.NaBulletMgr2, 1550, -200, 1, -80, -190);
                        ErgonSpawn(ErgonP3Obj.NaBulletMgr2, 1550, 600, 1, -170, -280);
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        v[ErgonRules.VD] = TickIndex; // T7 f12@1960: T3 ON
                    }

                    if (v[ErgonRules.VD] > 0 && TickIndex - v[ErgonRules.VD] >= ErNaTicks(1000))
                    {
                        // T3 CHECK TIME 1000 (PR-A5): rs(10, 11) -> B10 lines MAP (775,-150) / (775,650) angle 0 or B11 (200,350) / (1400,350) angle 90,
                        //  ARG 6000 200 a 1000; B4 turns T4 on
                        v[ErgonRules.VD] = 0;

                        if (ErRr(10, 11) == 10)
                        {
                            SpawnErgonTbLine(775, -150, -1, 6000, 200, 0, 1000);
                            SpawnErgonTbLine(775, 650, -1, 6000, 200, 0, 1000);
                        }
                        else
                        {
                            SpawnErgonTbLine(200, 350, -1, 6000, 200, 90, 1000);
                            SpawnErgonTbLine(1400, 350, -1, 6000, 200, 90, 1000);
                        }

                        v[ErgonRules.VE] = TickIndex;
                    }

                    if (v[ErgonRules.VE] > 0 && TickIndex - v[ErgonRules.VE] >= ErNaTicks(2000))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE4, false); // T4 CHECK TIME 2000 CUSTOM 4
                    }

                    return true;
                case ErgonP3Rules.NaE4:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonMoveTo(d, 1, 2, new Vector2(b.x - 30 * dir, b.y), 1); // T0 f1@200 INTERP f1-2 OFFSET -30 ACCEL
                    }

                    if (ErFrame(d, 3, e, pe))
                    {
                        ErgonSpawn(ErgonP3Obj.NaBead2, b.x + 70 * dir, b.y - 110, dir); // T1 f3@700: 109120508 POS 70 -110 0
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        int k = ErgonP3Find(ErgonP3Obj.NaBead2);

                        if (k >= 0)
                        {
                            ErNaState(k, 2); // T2 f9@6180: CHECKUP CUSTOM 1 (bead_last)
                        }
                    }

                    return ErNaEnd(d, e); // 8720
                case ErgonP3Rules.NaA3:
                    if (ErFrame(d, 2, e, pe))
                    {
                        int m = ErgonP3Find(ErgonP3Obj.MoveTarget, ErgonP3Rules.NaA3);

                        if (m >= 0)
                        {
                            ErgonMoveTo(d, 2, 6, new Vector2(ErgonObjX(m), ErgonObjY(m)), 1); // T1 f2@400 INTERP f2-6 (400-1220) ACCEL
                        }
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE5, false); // T4 f10@2600 CUSTOM 5
                    }

                    return true;
                case ErgonP3Rules.NaE5:
                    if (ErEvery(e, pe, 100, false) && ErgonP3Find(ErgonP3Obj.NaTbMgr3) < 0)
                    {
                        BeginErgonAct(ErgonP3Rules.NaE6, false); // T1 100 ms: no 109119005 -> CUSTOM 6
                    }

                    return true;
                case ErgonP3Rules.NaE6:
                    if (ErFrame(d, 1, e, pe))
                    {
                        var one = new PlayerState[1];

                        if (ErgonP3RandomTargets(one, 1) == 1)
                        {
                            var px = ErgonPx(one[0].Position);
                            SpawnErgonTbCircle(px.x, px.y, one[0].Id, 5000, 150, 1500, 2000); // T2 f1@80: ARG 5000 150 1500 2000
                        }
                    }

                    if (ErFrame(d, 3, e, pe))
                    {
                        v[ErgonRules.VFacing] = ErRr(0, 1) == 0 ? -1 : 1; // T0 f3@1160: rs(0, 1) -> SET DIRECTION LEFT / RIGHT
                    }

                    if (ErFrame(d, 4, e, pe))
                    {
                        // T1 f4@1280: dir 1 -> B2 109120507 MAP (400,100) FIX RIGHT ARG 90 50 2 700 10 + 109119282 MAP (200,350) ARG 1000 200 90 1000;
                        //  dir -1 -> B3 (1150,100) ARG 270 50 2 700 10 + (1350,350) ARG 1000 200 270 1000
                        if (ErDir > 0)
                        {
                            ErgonSpawn(ErgonP3Obj.NaBulletMgr3, 400, 100, 1, 90, 50, 2, 700, 10);
                            SpawnErgonTbLine(200, 350, -1, 1000, 200, 90, 1000);
                        }
                        else
                        {
                            ErgonSpawn(ErgonP3Obj.NaBulletMgr3, 1150, 100, 1, 270, 50, 2, 700, 10);
                            SpawnErgonTbLine(1350, 350, -1, 1000, 200, 270, 1000);
                        }
                    }

                    return ErNaEnd(d, e); // 3760
                case ErgonP3Rules.NaA4:
                    if (ErFrame(d, 1, e, pe))
                    {
                        // T0 f1@400: random character -> 109119013 POS 0 -80 0 following it (the row is moved here: the shared follow drops the -80)
                        var t = ErgonRandomPlayer();

                        if (t != null)
                        {
                            var px = ErgonPx(t.Position);
                            int m = SpawnErgonMoveTarget(px.x, px.y - 80, ErgonP3Rules.NaA4);
                            v[ErgonRules.VE] = t.Id + 1;
                            v[ErgonRules.VF] = m + 1;
                        }
                    }

                    ErNaA4Marker();

                    if (ErFrame(d, 2, e, pe) && v[ErgonRules.VE] > 0)
                    {
                        // T1 f2@440: INTERP f2-3 (440-1020) to the marker OFFSET -80 80 ACCEL, tracing (marker = player - 80 -> y + 0)
                        var t = ErgonP3PlayerById(v[ErgonRules.VE] - 1);

                        if (t != null)
                        {
                            ErNaTraceStart(d, 2, 3, t, -80, 0);
                        }
                    }

                    ErNaTrace();

                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonSpawn(ErgonP3Obj.NaArea4, b.x + 100 * dir, b.y - 80, dir, 8); // T6 f4@1020: 109119008 POS 100 -80 0 ARG 8
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        v[ErgonRules.VD] = TickIndex; // T7 f14@2380: T8 ON
                    }

                    if (v[ErgonRules.VD] > 0 && TickIndex - v[ErgonRules.VD] >= ErNaTicks(5000))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE7, false); // T8 CHECK TIME 5000 CUSTOM 7
                    }

                    return true;
                case ErgonP3Rules.NaE7:
                    if (ErFrame(d, 2, e, pe))
                    {
                        int k = ErgonP3Find(ErgonP3Obj.NaArea4);

                        if (k >= 0)
                        {
                            ErNaState(k, 2); // T0 f2@300: CHECKUP CUSTOM 1 (Dummy_Area_End)
                        }
                    }

                    if (ErFrame(d, 16, e, pe))
                    {
                        // T4 f16@1420: GET TARGET 1 DISTANCE X HIGH -> 109123558 POS TARGET 0 0 MAP 0 FOLLOWING 2000, gauge through the E68 landing tick
                        var t = ErNaByX(true);

                        if (t != null)
                        {
                            var px = ErgonPx(t.Position);
                            int m = ErgonSpawn(ErgonP3Obj.NaTeleport4, px.x, px.y, 1, 2000, ErgonDropWarningTicks() * (1000f / 60f));

                            if (m >= 0)
                            {
                                ErgonObj[m * ErgonObjRules.Stride + ErgonObjRules.Aux] = t.Id + 1;
                            }
                        }
                    }

                    if (ErFrame(d, 17, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE68, false); // T3 f17@3420 CUSTOM 68
                    }

                    return true;
                case ErgonP3Rules.NaE68:
                    if (ErFrame(d, 6, e, pe))
                    {
                        int k = ErgonP3Find(ErgonP3Obj.NaTeleport4);

                        if (k >= 0)
                        {
                            Boss.Position = ErgonDropCenter(k); // T1 f6@840 TELEPORT to 109123558
                        }
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        // T3 f11@1410: 109119281 POS 0 PARENT -40 ARG 90 450 20 400 80; T7 ALL ENEMY DISTANCE <= 300 APPEND HIT Attack_Ex_4 (100),
                        //  T6 ON ATTACK SUCCESS ADD STACK GAUGE APPENDAGE 30, HP LOSS 3 x grade (T4 + T7 double hit 미확인 -> one hit)
                        SpawnErgonFan(b.x, b.y - 40, 0, dir, 90, 450, 20, 400, 80);

                        foreach (var p in Players)
                        {
                            if (!ErgonCanHit(p))
                            {
                                continue;
                            }

                            var px = ErgonPx(p.Position);

                            if (ErgonEngineDistance(px.x - b.x, px.y - b.y) <= 300)
                            {
                                ErgonP3Hurt(-1, p, 100, 30, 3, 0, 0, "ergon3_drop");
                            }
                        }
                    }

                    return ErNaEnd(d, e); // 3260
                case ErgonP3Rules.NaA5:
                    if (ErFrame(d, 6, e, pe))
                    {
                        // T0 f6@640: random character -> face, INTERP f6-7 (640-1220) OFFSET -150 tracing
                        var t = ErgonRandomPlayer();

                        if (t != null)
                        {
                            ErNaFaceTo(t);
                            ErNaTraceStart(d, 6, 7, t, -150, 0);
                        }
                    }

                    ErNaTrace();

                    if (ErFrame(d, 10, e, pe))
                    {
                        // T2 f10@1770: nearest target box (DISTANCE LOW) -> face, 109119280 ARG 6000 160 800 4000 5
                        var t = ErNaNearest(b.x, b.y);

                        if (t != null)
                        {
                            ErNaFaceTo(t);
                            var px = ErgonPx(t.Position);
                            SpawnErgonTbCircle(px.x, px.y, t.Id, 6000, 160, 800, 4000, 5);
                        }
                    }

                    if (ErFrame(d, 16, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE8, false); // T3 f16@2330 CUSTOM 8
                    }

                    return true;
                case ErgonP3Rules.NaE8:
                    if (ErFrame(d, 3, e, pe))
                    {
                        var q = ErgonP2Var;
                        // T5 f3@800: nearest character -> 109119021 POS 0 -60 0 FOLLOWING ARG o:Attack_5_TimeBomb_ID 10 rr(0, 90)
                        var t = ErNaNearest(b.x, b.y);

                        if (t != null)
                        {
                            var px = ErgonPx(t.Position);
                            int m = ErgonSpawn(ErgonP3Obj.NaDroneMgr5, px.x, px.y - 60, dir, q[ErgonP3Rules.PNaA5Circle], 10, ErRr(0, 90));

                            if (m >= 0)
                            {
                                ErgonObj[m * ErgonObjRules.Stride + ErgonObjRules.Aux] = t.Id + 1;
                            }
                        }

                        // T6: the 109119280 with the largest t:Circle_Scale exists -> 109123375 POS PARENT 100, PARENT -80 ARG Attack_5_TimeBomb_ID
                        if (ErNaBiggestCircle() >= 0)
                        {
                            ErgonSpawn(ErgonP3Obj.NaDeer5, b.x + 100 * dir, b.y - 80, dir, q[ErgonP3Rules.PNaA5Circle], 0, 0, q[ErgonP3Rules.PNaA5Born]);
                        }
                    }

                    return ErNaEnd(d, e); // 9180
                case ErgonP3Rules.NaA6:
                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonCastStart(ErgonP3Rules.NaCast60, 2000); // T0 f9@1160 TARGET CASTING 2000 <7::Ergon_phase_3_Casting_60>
                    }

                    if (pe < 1160 + 2000 && e >= 1160 + 2000)
                    {
                        ErNaCastEnd(ErgonP3Rules.NaCast60);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonSpawn(ErgonP3Obj.NaDroneMgr6, b.x + 60 * dir, b.y - 240, dir); // T1 f11@3360: 109119022 POS TARGET 60, TARGET -240 (basis 미확인: the boss)
                    }

                    if (ErFrame(d, 16, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.NaE19, false); // T2 f16@3720 CUSTOM 19
                    }

                    return true;
                case ErgonP3Rules.NaE19:
                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonCastStart(ErgonP3Rules.NaCast61, 6000); // T2 f2@320 LIMIT 1 TARGET CASTING 6000 <7::Ergon_phase_3_Casting_61>
                    }

                    if (pe < 4200 && e >= 4200)
                    {
                        // f1@200 T1 / T3 DELAY 4000: 109119280 POS 0 -100 0 ARG 3000 200 2000 0 10 + 3 x MAP points ARG 3000 100 2000 0 11
                        SpawnErgonTbCircle(b.x, b.y - 100, -1, 3000, 200, 2000, 0, 10);
                        SpawnErgonTbCircle(ErRr(100, 300), ErRr(250, 350), -1, 3000, 100, 2000, 0, 11);
                        SpawnErgonTbCircle(ErRr(1250, 1450), ErRr(250, 350), -1, 3000, 100, 2000, 0, 11);
                        SpawnErgonTbCircle(ErRr(675, 875), ErRr(-50, 0), -1, 3000, 100, 2000, 0, 11);
                    }

                    if (e >= 320 + 6000)
                    {
                        ErNaCastEnd(ErgonP3Rules.NaCast61);
                        BeginErgonAct(ErgonP3Rules.NaE20, false); // NEXT B3: T1 off, CUSTOM 20
                    }

                    return true;
                case ErgonP3Rules.NaE20:
                    if (ErFrame(d, 4, e, pe))
                    {
                        // f4@900: T1 each 109119280 Attack_ID 10 -> 109119025 ARG 20 200 0; T2 each Attack_ID 11 -> ARG 10 100 0
                        for (int i = 0; i < ErgonObjRules.Cap; i++)
                        {
                            if (ErgonObjKind(i) != ErgonP3Obj.TbCircle)
                            {
                                continue;
                            }

                            int aid = (int)Math.Round(ErgonObjP(i, 4));

                            if (aid == 10)
                            {
                                SpawnErgonRingFixed(ErgonObjX(i), ErgonObjY(i), 0, 1, 20, 200, 0);
                            }
                            else if (aid == 11)
                            {
                                SpawnErgonRingFixed(ErgonObjX(i), ErgonObjY(i), 0, 1, 10, 100, 0);
                            }
                        }
                    }

                    return ErNaEnd(d, e); // 3540
            }

            return false;
        }

        // ON SET ACTION (+ frame 0, PR-A4) of an act of this file
        void ErgonP3NormalAEnter(int id)
        {
            var d = ErgonP3Rules.Get(id);
            var b = ErgonBossPx;
            int dir = ErDir;

            switch (id)
            {
                case ErgonP3Rules.NaA0:
                    ErgonCastStart(ErgonP3Rules.NaCast0, 2500); // T0 B0 TARGET CASTING TIME 2500 <7::Ergon_phase_3_Casting_0>
                    break;
                case ErgonP3Rules.NaE0:
                case ErgonP3Rules.NaE1:
                {
                    // T0 f0: GET TARGET 1 DISTANCE X LOW -> face, INTERP f0-2 OFFSET 340 ACCEL tracing the target
                    var t = ErNaByX(false);

                    if (t != null)
                    {
                        ErNaFaceTo(t);
                        ErNaTraceStart(d, 0, 2, t, 340, 0);
                    }

                    break;
                }
                case ErgonP3Rules.NaE65:
                    ErgonMoveTo(d, 0, 3, new Vector2(b.x - 300 * dir, b.y), 1); // f0 INTERP f0-3 (0-640) OFFSET -300 ACCEL
                    ErgonSpawn(ErgonP3Obj.NaAvatar0, b.x, b.y, dir); // f0 109123562 POS 0 0 0 ARG o:getDir()
                    break;
                case ErgonP3Rules.NaA1:
                    SpawnErgonMoveTarget(ErRr(450, 1050), 250, ErgonP3Rules.NaA1); // ON SET ACTION: 109119013 MAP rr(450,1050), MAP 250
                    break;
                case ErgonP3Rules.NaE2:
                    ErNaAnimal(); // B0 f0 T3 ON -> CHECK TIME EX 3000 IMMEDIATE
                    break;
                case ErgonP3Rules.NaE3:
                {
                    int k = ErgonP3Find(ErgonP3Obj.NaBead1);

                    if (k >= 0)
                    {
                        // The falling bead can be offset from the boss. Both stages advance on full simulation ticks.
                        int ticks = ErNaTicks(ErgonP3Rules.BeadDropStartMs) + ErNaTicks(ErgonP3Rules.BeadFallMs);
                        ErgonWarn(ErgonObjX(k), ErgonObjY(k) + ErgonP3Rules.BeadFallY + 1, 2 * ErgonP3Rules.BeadImpactRadius,
                            ticks * (1000f / 60f), 400, false, false);
                        ErNaState(k, 2); // T0 f0: CHECKUP CUSTOM 1 (bead -> drop_0)
                    }

                    break;
                }
                case ErgonP3Rules.NaA2:
                {
                    int m = SpawnErgonMoveTarget(ErRr(665, 775), ErRr(250, 455), ErgonP3Rules.NaA2); // ON SET ACTION: 109119013 MAP rr(665,775), rr(250,455)

                    if (m >= 0)
                    {
                        ErgonMoveTo(d, 0, 2, new Vector2(ErgonObjX(m), ErgonObjY(m)), 1); // T1 f0 INTERP f0-2 to the marker ACCEL
                    }

                    break;
                }
                case ErgonP3Rules.NaE4:
                    ErgonKillKind(ErgonP3Obj.NaBulletMgr2); // T5 f0: every 109123559 DESTROY
                    break;
                case ErgonP3Rules.NaA3:
                    SpawnErgonMoveTarget(ErRr(675, 875), ErRr(250, 350), ErgonP3Rules.NaA3); // ON SET ACTION: 109119013 MAP rr(675,875), rr(250,350)
                    break;
                case ErgonP3Rules.NaE5:
                {
                    ErgonSpawn(ErgonP3Obj.NaTbMgr3, b.x, b.y - 80, dir, ErRr(-5, 5)); // ON SET ACTION: 109119005 POS 0 -80 0 ARG rr(-5, 5)
                    var two = new PlayerState[2];
                    int n = ErgonP3RandomTargets(two, 2);

                    for (int k = 0; k < n; k++)
                    {
                        var px = ErgonPx(two[k].Position);
                        SpawnErgonTbCircle(px.x, px.y, two[k].Id, 6000, 150, 2000, 4000); // T2 ON SET ACTION: ARG 6000 150 2000 4000
                    }

                    break;
                }
                case ErgonP3Rules.NaE8:
                {
                    var q = ErgonP2Var;
                    int m = SpawnErgonMoveTarget(b.x - 300 * dir, 250, ErgonP3Rules.NaE8); // ON SET ACTION: 109119013 POS -300 MAP 250 0
                    int c = ErgonP3Find(ErgonP3Obj.TbCircle, 5, 4); // T4: the 109119280 with Attack_ID 5 -> o:Attack_5_TimeBomb_ID
                    q[ErgonP3Rules.PNaA5Circle] = c + 1;
                    q[ErgonP3Rules.PNaA5Born] = c >= 0 ? ErgonObjField(c, ErgonObjRules.Born) : 0;

                    if (m >= 0)
                    {
                        ErgonMoveTo(d, 0, 1, new Vector2(ErgonObjX(m), ErgonObjY(m)), 1); // T1 f0 INTERP f0-1 (0-600) to the marker
                    }

                    break;
                }
            }
        }

        // ---- boss helpers ----
        static int ErNaTicks(double ms) => (int)Math.Ceiling(ms * 60 / 1000 - 1e-6);

        // PR-A1: the slot chain's BASE ANI end -> [waiting action] Stay
        bool ErNaEnd(ErgonRules.Act d, double e)
        {
            if (e >= d.TotalMs)
            {
                BeginErgonAct(ErgonP3Rules.ActStay, false);
                Boss.PatternName = ErgonP3Name;
            }

            return true;
        }

        void ErNaCastEnd(int name)
        {
            if (ErgonAiVar[ErgonRules.VCastName] == name)
            {
                ErgonCastCancel();
            }
        }

        // The warning starts at E7 frame 16, changes action at frame 17 and
        // lands at E68 frame 11. Each action advances in whole combat ticks.
        public static int ErgonDropWarningTicks()
        {
            var frames = ErgonRules.Get(ErgonP3Rules.NaE7).Start;
            int TickAt(double ms) => (int)Math.Ceiling(ms * 60.0 / 1000.0 - 1e-6);
            return TickAt(frames[17]) - TickAt(frames[16])
                + TickAt(ErgonRules.Get(ErgonP3Rules.NaE68).Start[11]);
        }

        public Vector2 ErgonDropCenter(int row) =>
            ErgonAt(ErNaClampX(ErgonObjX(row)), ErNaClampY(ErgonObjY(row)));

        float ErNaClampX(float x)
        {
            var g = ErgonRoomGeo;
            return Math.Max(g.MinX, Math.Min(g.MaxX, x));
        }

        float ErNaClampY(float y)
        {
            var g = ErgonRoomGeo;
            return Math.Max(g.MinY, Math.Min(g.MaxY, y));
        }

        void ErNaFaceX(float x)
        {
            float bx = ErgonBossPx.x;

            if (Math.Abs(x - bx) > .001f)
            {
                ErgonAiVar[ErgonRules.VFacing] = x > bx ? 1 : -1;
            }
        }

        void ErNaFaceTo(PlayerState t)
        {
            if (t != null)
            {
                ErNaFaceX(ErgonPx(t.Position).x);
            }
        }

        // GET TARGET 1 DISTANCE X LOW / HIGH (characters): the nearest / farthest |dx| from the boss
        PlayerState ErNaByX(bool high)
        {
            float bx = ErgonBossPx.x;
            PlayerState best = null;
            float bd = 0;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                float dx = Math.Abs(ErgonPx(p.Position).x - bx);

                if (best == null || (high ? dx > bd : dx < bd))
                {
                    best = p;
                    bd = dx;
                }
            }

            return best;
        }

        // GET TARGET 1 DISTANCE LOW: the nearest by the engine [DISTANCE] (floor ellipse) from (x, y)
        PlayerState ErNaNearest(float x, float y)
        {
            PlayerState best = null;
            int bd = int.MaxValue;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var px = ErgonPx(p.Position);
                int dd = ErgonEngineDistance(px.x - x, px.y - y);

                if (dd < bd)
                {
                    best = p;
                    bd = dd;
                }
            }

            return best;
        }

        // INTERPOLATION toward a CHECKUP target with OFFSET (ox in the boss direction, oy), traced every tick (VA = id + 1, VB / VC = offset)
        void ErNaTraceStart(ErgonRules.Act d, int fa, int fb, PlayerState t, int ox, int oy)
        {
            var v = ErgonAiVar;
            v[ErgonRules.VA] = t.Id + 1;
            v[ErgonRules.VB] = ox;
            v[ErgonRules.VC] = oy;
            var px = ErgonPx(t.Position);
            ErgonMoveTo(d, fa, fb, new Vector2(px.x + ErDir * ox, px.y + oy), 1);
        }

        void ErNaTrace()
        {
            var v = ErgonAiVar;

            if (v[ErgonRules.VA] == 0 || v[ErgonRules.VMoveOn] == 0)
            {
                return;
            }

            var t = ErgonP3PlayerById(v[ErgonRules.VA] - 1);

            if (t == null || t.Departed)
            {
                return;
            }

            var px = ErgonPx(t.Position);
            v[ErgonRules.VToX] = (int)Math.Round(ErNaClampX(px.x + ErDir * v[ErgonRules.VB]) * 16);
            v[ErgonRules.VToY] = (int)Math.Round(ErNaClampY(px.y + v[ErgonRules.VC]) * 16);
        }

        // A4: 109119013 POS 0 -80 0 follows its player
        void ErNaA4Marker()
        {
            var v = ErgonAiVar;
            int m = v[ErgonRules.VF] - 1;

            if (m < 0 || ErgonObjKind(m) != ErgonP3Obj.MoveTarget)
            {
                return;
            }

            var t = ErgonP3PlayerById(v[ErgonRules.VE] - 1);

            if (t != null && !t.Departed)
            {
                var px = ErgonPx(t.Position);
                ErgonSetRowPos(m, px.x, px.y - 80);
            }
        }

        // E2 T3: o:Attack_1_Route 0 -> 1 + B3 (RIGHT), else -> 0 + B4 (LEFT): 109119300 POS PARENT 0, PARENT -160 ARG 6000 120 rr(-200,-90) rr(300,400)
        void ErNaAnimal()
        {
            var q = ErgonP2Var;
            int dirA;

            if (q[ErgonP3Rules.PNaRoute1] == 0)
            {
                q[ErgonP3Rules.PNaRoute1] = 1;
                dirA = 1;
            }
            else
            {
                q[ErgonP3Rules.PNaRoute1] = 0;
                dirA = -1;
            }

            var b = ErgonBossPx;
            ErgonSpawn(ErgonP3Obj.NaAnimal1, b.x, b.y - 160, dirA, 6000, 120, ErRr(-200, -90), ErRr(300, 400));
        }

        int ErNaBiggestCircle()
        {
            int best = -1;
            float bs = float.MinValue;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP3Obj.TbCircle && ErgonObjP(i, 1) > bs)
                {
                    bs = ErgonObjP(i, 1);
                    best = i;
                }
            }

            return best;
        }

        // ---------------- object rows ----------------
        double ErNaStMs(int i) => (TickIndex - ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cnt]) * 1000.0 / 60.0;

        void ErNaState(int i, int s)
        {
            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cur] = s;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
        }

        bool ErNaRowIs(int i, int kind, int born) => i >= 0 && i < ErgonObjRules.Cap && ErgonObjKind(i) == kind && ErgonObjField(i, ErgonObjRules.Born) == born;

        static double ErNaRad(double deg) => deg * Math.PI / 180.0;

        // object rows of this file: 1 keep, 0 kill, -1 not mine
        int ErgonP3NormalAObjStep(int i, int k)
        {
            if (k < ErgonP3Obj.NaFirst || k > ErgonP3Obj.NaLast)
            {
                return -1;
            }

            int b = i * ErgonObjRules.Stride;

            switch (k)
            {
                case ErgonP3Obj.NaAvatar0: return ErNaAvatar0(i, b) ? 1 : 0;
                case ErgonP3Obj.NaBead1: return ErNaBead1(i, b) ? 1 : 0;
                case ErgonP3Obj.NaBoom1: return ErNaBoom(i, b, false) ? 1 : 0;
                case ErgonP3Obj.NaBoomOut1: return ErNaBoom(i, b, true) ? 1 : 0;
                case ErgonP3Obj.NaAnimal1: return ErNaAnimalStep(i, b) ? 1 : 0;
                case ErgonP3Obj.NaBulletMgr2:
                {
                    // T1 CHECK TIME EX 1000 REPEAT 3 IMMEDIATE, Direction 0 / 1 alternating: 109119281 ARG (Start, End, 5 / 4, 200, 0, 0, 2000); T2 CHECK TIME 5000 DESTROY
                    double age = ErgonObjMs(i);

                    while (ErgonObj[b + ErgonObjRules.Cnt] < 3 && age >= 1000.0 * ErgonObj[b + ErgonObjRules.Cnt])
                    {
                        int n = ErgonObj[b + ErgonObjRules.Cnt] % 2 == 0 ? 5 : 4;
                        SpawnErgonFan(ErgonObjX(i), ErgonObjY(i), 0, 1, ErgonObjP(i, 0), ErgonObjP(i, 1), n, 200, 0, 0, 2000);
                        ErgonObj[b + ErgonObjRules.Cnt]++;
                    }

                    return age < 5000 ? 1 : 0;
                }
                case ErgonP3Obj.NaBead2: return ErNaBead2(i, b) ? 1 : 0;
                case ErgonP3Obj.NaTbMgr3: return ErNaTbMgr3(i, b) ? 1 : 0;
                case ErgonP3Obj.NaAvatar3: return ErNaAvatar3(i, b) ? 1 : 0;
                case ErgonP3Obj.NaBulletMgr3: return ErNaBulletMgr3(i, b) ? 1 : 0;
                case ErgonP3Obj.NaArea4: return ErNaArea4(i, b) ? 1 : 0;
                case ErgonP3Obj.NaShot4: return ErNaShot4(i, b) ? 1 : 0;
                case ErgonP3Obj.NaTeleport4:
                {
                    // ON SET ACTION: SIMPLE WARNING CIRCLE 600, TIME Warning_Time, POST 1000, following; Following_Time later REMOVE MOVE PARENT
                    double age = ErgonObjMs(i);
                    var t = ErgonP3PlayerById(ErgonObj[b + ErgonObjRules.Aux] - 1);

                    if (t != null && !t.Departed && age < ErgonObjP(i, 0))
                    {
                        var px = ErgonPx(t.Position);
                        ErgonSetRowPos(i, px.x, px.y);
                    }

                    return age < 20000 ? 1 : 0; // [time limite] 20000
                }
                case ErgonP3Obj.NaDroneMgr5: return ErNaDroneMgr5(i, b) ? 1 : 0;
                case ErgonP3Obj.NaDrone: return ErNaDrone(i, b) ? 1 : 0;
                case ErgonP3Obj.NaLaser: return ErNaLaser(i, b) ? 1 : 0;
                case ErgonP3Obj.NaDeer5: return ErNaDeer(i, b) ? 1 : 0;
                case ErgonP3Obj.NaExpRing: return ErNaExpRing(i, b) ? 1 : 0;
                case ErgonP3Obj.NaDroneMgr6: return ErNaDroneMgr6(i, b) ? 1 : 0;
            }

            return 0;
        }

        // 109123562: Start 820 (80x7 100x2 60) INTERP f0-5 (0-480) OFFSET 300 rs(-120, 120) ACCEL, f6@480 REVERSE, f9@760 -> Loop;
        //  Loop CHECK TIME 500 -> Attack (100 80x4 200x2): f2@180 109120509 POS 80 -80 ARG 1, f6@620 DESTROY
        bool ErNaAvatar0(int i, int b)
        {
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            int aux = ErgonObj[b + ErgonObjRules.Aux];

            if ((aux & 1) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] = aux |= 1;
                ErNaState(i, 0);
                ErgonSetP(i, 0, ErgonObjX(i) + 300 * dir);
                ErgonSetP(i, 1, ErgonObjY(i) + (ErRr(0, 1) == 0 ? -120 : 120)); // rs(-120, 120)
                ErgonSetP(i, 2, ErgonObjX(i));
                ErgonSetP(i, 3, ErgonObjY(i));
            }

            double st = ErNaStMs(i);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                {
                    double u = Math.Min(1, st / 480), kk = 2 * u - u * u;
                    ErgonSetRowPos(i, (float)(ErgonObjP(i, 2) + (ErgonObjP(i, 0) - ErgonObjP(i, 2)) * kk), (float)(ErgonObjP(i, 3) + (ErgonObjP(i, 1) - ErgonObjP(i, 3)) * kk));

                    if (st >= 480 && (aux & 2) == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] = aux | 2;
                        ErgonObj[b + ErgonObjRules.Dir] = -dir; // T1 f6 SET DIRECTION REVERSE
                    }

                    if (st >= 760)
                    {
                        ErNaState(i, 1); // T2 f9 CUSTOM 0
                    }

                    return true;
                }
                case 1:
                    if (st >= 500)
                    {
                        ErNaState(i, 2); // CHECK TIME 500 CUSTOM 1
                    }

                    return true;
                default:
                    if (st >= 180 && (aux & 4) == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] = aux | 4;
                        SpawnErgonRingSeq(ErgonObjX(i) + 80 * dir, ErgonObjY(i) - 80, 0, dir, 1);
                    }

                    return st < 620;
            }
        }

        // 109119018: Start f15@900 -> Loop: CHECK TIME EX 800 IMMEDIATE start angle rr(105,165) (route 0 -> 1) / rr(195,255) (-> 0), then 18 bullets
        //  one per update, angle 20 n + start, speed 300 + 350 (1 - |cos 20 n|), ARG (angle, speed, 0, 1); CHECK TIME 8200 -> Loop_End = 1, T0 / T1 off.
        //  Drop_0 (E3): f11@660 -> Drop_1: INTERP f0-21 (0-1320) OFFSET 0 400 UNIFORM, f22@1320 109119019 POS 0 1 0 + DESTROY
        bool ErNaBead1(int i, int b)
        {
            double st = ErNaStMs(i);
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            float x = ErgonObjX(i), y = ErgonObjY(i);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    if (ErgonObjMs(i) >= 900) // f15@900 (spawned by the boss step: age 0 on its first update)
                    {
                        ErNaState(i, 1);
                        ErgonSetP(i, 2, 18);
                        ErgonSetP(i, 4, 0);
                    }

                    return true;
                case 1:
                    if (ErgonObj[b + ErgonObjRules.Aux] != 0)
                    {
                        return true;
                    }

                    if (st >= 800.0 * ErgonObjP(i, 4))
                    {
                        if (Math.Round(ErgonObjP(i, 1)) == 0)
                        {
                            ErgonSetP(i, 0, ErRr(105, 165));
                            ErgonSetP(i, 1, 1);
                        }
                        else
                        {
                            ErgonSetP(i, 0, ErRr(195, 255));
                            ErgonSetP(i, 1, 0);
                        }

                        ErgonSetP(i, 2, 0);
                        ErgonSetP(i, 4, ErgonObjP(i, 4) + 1);
                    }

                    if (ErgonObjP(i, 2) < 18)
                    {
                        int n = (int)Math.Round(ErgonObjP(i, 2)) + 1;
                        ErgonSetP(i, 2, n);
                        float angle = 20 * n + ErgonObjP(i, 0);
                        float speed = 300 + 350 * (1 - (float)Math.Abs(Math.Cos(ErNaRad(20 * n))));
                        SpawnErgonBullet(x, y - 1, 0, dir, angle, speed, 0, 1);
                    }

                    if (st >= 8200)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] = 1; // T2 End_Bullet
                    }

                    return true;
                case 2:
                    if (st >= ErgonP3Rules.BeadDropStartMs)
                    {
                        ErNaState(i, 3);
                        ErgonSetP(i, 5, y);
                    }

                    return true;
                default:
                {
                    double u = Math.Min(1, st / ErgonP3Rules.BeadFallMs);
                    float ny = (float)(ErgonObjP(i, 5) + ErgonP3Rules.BeadFallY * u);
                    ErgonSetRowPos(i, x, ny);

                    if (st >= ErgonP3Rules.BeadFallMs)
                    {
                        ErgonSpawn(ErgonP3Obj.NaBoom1, x, ny + 1, dir);
                        return false;
                    }

                    return true;
                }
            }
        }

        // 109119019 (1440): f0 109120185 + FRAME SET 0 1 2 3 (0 60 120 180): ALL ENEMY DISTANCE <= 350 -> stack 15 + APPEND HIT boom.atk 69, gauge -10 / -3, HP LOSS 2
        // 109120185 (1550): FRAME SET 1 2 3 4 (1250 1310 1370 1430): DISTANCE >= 300 -> the same (boom.atk 69). [lightning] 100 -1 3000 56: not built (미확인)
        bool ErNaBoom(int i, int b, bool outer)
        {
            double age = ErgonObjMs(i);
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if (!outer && ErgonObj[b + ErgonObjRules.Aux] == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] = 1;
                ErgonSpawn(ErgonP3Obj.NaBoomOut1, x, y, ErgonObj[b + ErgonObjRules.Dir]);
            }

            double first = outer ? 1250 : 0;

            while (ErgonObj[b + ErgonObjRules.Cnt] < 4 && age >= first + 60.0 * ErgonObj[b + ErgonObjRules.Cnt])
            {
                ErgonObj[b + ErgonObjRules.Cnt]++;

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p))
                    {
                        continue;
                    }

                    var px = ErgonPx(p.Position);
                    int dd = ErgonEngineDistance(px.x - x, px.y - y);

                    if (outer ? dd >= 300 : dd <= ErgonP3Rules.BeadImpactRadius)
                    {
                        ErgonP3Hurt(i, p, 69, 15, 2, 10, 3, outer ? "ergon3_boom_out" : "ergon3_boom", false);
                    }
                }
            }

            return age < (outer ? 1550 : 1440);
        }

        // 109119300: Start (f8@640 -> Loop): f0 109119280 POS 0 0 0 FOLLOWING ARG (Move_Time, 90, 600, Move_Time + 800); T2 LIMIT 1 TELEPORT
        //  (1.5 D cos PA, -D sin PA) (basis = itself, 미확인 #9). Loop: angle PA + 120 .. +40 over Move_Time, CHECK TIME 100: angle += unit,
        //  speed (Speed cos, -Speed sin) USE MY DIRECTION; Move_Time over -> End (f6@360 DESTROY). The circle follows this row (moved here).
        bool ErNaAnimalStep(int i, int b)
        {
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            float moveTime = ErgonObjP(i, 0);

            if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 1;
                ErNaState(i, 0);
                int c = SpawnErgonTbCircle(ErgonObjX(i), ErgonObjY(i), -1, moveTime, 90, 600, moveTime + 800);

                if (c >= 0)
                {
                    ErgonObj[b + ErgonObjRules.Aux2] = c + 1;
                    ErgonSetP(i, 8, ErgonObjField(c, ErgonObjRules.Born));
                }

                double pa = ErNaRad(ErgonObjP(i, 2));
                float dd = ErgonObjP(i, 3);
                ErgonSetRowPos(i, ErgonObjX(i) + dir * 1.5f * dd * (float)Math.Cos(pa), ErgonObjY(i) - dd * (float)Math.Sin(pa));
            }

            double st = ErNaStMs(i);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    if (st >= 640)
                    {
                        ErNaState(i, 1); // Move_Init
                        ErgonSetP(i, 4, ErgonObjP(i, 2) + 120);
                        ErgonSetP(i, 5, 0);
                        ErgonSetP(i, 6, 0);
                        ErgonSetP(i, 7, 0);
                    }

                    break;
                case 1:
                    if (st >= 100.0 * (ErgonObjP(i, 7) + 1))
                    {
                        ErgonSetP(i, 7, ErgonObjP(i, 7) + 1);
                        float ang = ErgonObjP(i, 4) + 40f / (moveTime * .01f);
                        ErgonSetP(i, 4, ang);

                        if (st >= moveTime)
                        {
                            ErNaState(i, 2);
                            ErgonSetP(i, 5, 0);
                            ErgonSetP(i, 6, 0);
                        }
                        else
                        {
                            float sp = ErgonObjP(i, 1);
                            ErgonSetP(i, 5, dir * sp * (float)Math.Cos(ErNaRad(ang)));
                            ErgonSetP(i, 6, -sp * (float)Math.Sin(ErNaRad(ang)));
                        }
                    }

                    ErgonSetRowPos(i, ErgonObjX(i) + ErgonObjP(i, 5) * FixedStep, ErgonObjY(i) + ErgonObjP(i, 6) * FixedStep);
                    break;
                default:
                    if (st >= 360)
                    {
                        return false;
                    }

                    break;
            }

            int ci = ErgonObj[b + ErgonObjRules.Aux2] - 1;

            if (ErNaRowIs(ci, ErgonP3Obj.TbCircle, (int)Math.Round(ErgonObjP(i, 8))) && ErgonObjMs(ci) < moveTime + 800)
            {
                ErgonSetRowPos(ci, ErgonObjX(i), ErgonObjY(i)); // FOLLOWING 1 1 1 for Move_Time + 800
            }

            return true;
        }

        // 109120508: Start f15@900 -> Loop: CHECK TIME EX 600 REPEAT 6 IMMEDIATE, start angle + 12.5, 8 bullets (45 n + start, 300, 0) one per update;
        //  Last (E4 f9): f0 109120509 (Direction 0), f16@960 DESTROY
        bool ErNaBead2(int i, int b)
        {
            double st = ErNaStMs(i);
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            float x = ErgonObjX(i), y = ErgonObjY(i);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    if (ErgonObjMs(i) >= 900) // f15@900
                    {
                        ErNaState(i, 1);
                        ErgonSetP(i, 1, 8);
                        ErgonSetP(i, 2, 0);
                    }

                    return ErgonObjMs(i) < 100000;
                case 1:
                    if (ErgonObjP(i, 2) < 6 && st < 4000 && st >= 600.0 * ErgonObjP(i, 2))
                    {
                        ErgonSetP(i, 0, ErgonObjP(i, 0) + 12.5f);
                        ErgonSetP(i, 1, 0);
                        ErgonSetP(i, 2, ErgonObjP(i, 2) + 1);
                    }

                    if (ErgonObjP(i, 1) < 8)
                    {
                        int n = (int)Math.Round(ErgonObjP(i, 1)) + 1;
                        ErgonSetP(i, 1, n);
                        SpawnErgonBullet(x, y - 1, 0, dir, 45 * n + ErgonObjP(i, 0), 300);
                    }

                    return ErgonObjMs(i) < 100000;
                default:
                    if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] |= 1;
                        SpawnErgonRingSeq(x, y, 0, dir, 0);
                    }

                    return st < 960;
            }
        }

        // 109119005: ON SET ACTION 2 x 109119282 at Create_0 = ((D+L) cos(A+90), -(D+L) sin(A+90)) and Create_1 = (0 [미확인 #8], -(D+L) sin(A-90)),
        //  ARG (7000, 400, A, 2000); DELAY 2000: 2 x 109119006 ARG (A, .95 D cos(A+-90), -.95 D sin(A+-90), route 0 / 1); 100 ms: no line -> DESTROY
        bool ErNaTbMgr3(int i, int b)
        {
            const float dist = 325, len = 400;
            float a = ErgonObjP(i, 0), x = ErgonObjX(i), y = ErgonObjY(i);
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            double age = ErgonObjMs(i);

            if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 1;
                float r = dist + len;
                int l0 = SpawnErgonTbLine(x + dir * r * (float)Math.Cos(ErNaRad(a + 90)), y - r * (float)Math.Sin(ErNaRad(a + 90)), -1, 7000, 400, a, 2000);
                int l1 = SpawnErgonTbLine(x, y - r * (float)Math.Sin(ErNaRad(a - 90)), -1, 7000, 400, a, 2000);
                ErgonSetP(i, 1, l0 + 1);
                ErgonSetP(i, 2, l1 + 1);
                ErgonSetP(i, 3, l0 >= 0 ? ErgonObjField(l0, ErgonObjRules.Born) : -1);
                ErgonSetP(i, 4, l1 >= 0 ? ErgonObjField(l1, ErgonObjRules.Born) : -1);
            }

            if (age >= 2000 && (ErgonObj[b + ErgonObjRules.Aux] & 2) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 2;
                float m = .95f * dist;
                ErgonSpawn(ErgonP3Obj.NaAvatar3, x, y, dir, a, m * (float)Math.Cos(ErNaRad(a + 90)), -m * (float)Math.Sin(ErNaRad(a + 90)), 0);
                ErgonSpawn(ErgonP3Obj.NaAvatar3, x, y, dir, a, m * (float)Math.Cos(ErNaRad(a - 90)), -m * (float)Math.Sin(ErNaRad(a - 90)), 1);
            }

            if (ErEvery(age, age - 1000.0 / 60.0, 100, false))
            {
                bool any = ErNaRowIs((int)Math.Round(ErgonObjP(i, 1)) - 1, ErgonP3Obj.TbLine, (int)Math.Round(ErgonObjP(i, 3)))
                    || ErNaRowIs((int)Math.Round(ErgonObjP(i, 2)) - 1, ErgonP3Obj.TbLine, (int)Math.Round(ErgonObjP(i, 4)));

                if (!any)
                {
                    return false;
                }
            }

            return age < 20000;
        }

        // 109119006 (1740): INTERP f0-2 (0-580) (Move_X, Move_Y) ACCEL; f8@1220 109120507 FIX RIGHT ARG (Angle, 120, Route); f13@1660 DESTROY
        bool ErNaAvatar3(int i, int b)
        {
            double age = ErgonObjMs(i);
            int dir = ErgonObj[b + ErgonObjRules.Dir];

            if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 1;
                ErgonSetP(i, 4, ErgonObjX(i));
                ErgonSetP(i, 5, ErgonObjY(i));
            }

            double u = Math.Min(1, age / 580), kk = 2 * u - u * u;
            ErgonSetRowPos(i, (float)(ErgonObjP(i, 4) + dir * ErgonObjP(i, 1) * kk), (float)(ErgonObjP(i, 5) + ErgonObjP(i, 2) * kk));

            if (age >= 1220 && (ErgonObj[b + ErgonObjRules.Aux] & 2) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 2;
                ErgonSpawn(ErgonP3Obj.NaBulletMgr3, ErgonObjX(i), ErgonObjY(i), 1, ErgonObjP(i, 0), 120, ErgonObjP(i, 3), 300, 8);
            }

            return age < 1660;
        }

        // 109120507: T0 LIMIT 1 Target_Angle = Line_Angle -90 (route 0 / 2) / +90 (route 1); T1 (10 ms) route 0 / 2: 1 line_boom at 0, route 1: a pair at
        //  +-0.5 Term; T2 (10 ms) Bullet_Num + 1 -> a pair at +-k Term (route 1: +-(k + .5) Term) until Bullet_Num_Max; T3 Shoot_Term 1000: Shoot_Num < 2 ->
        //  + 1, route 0 <-> 1 (2 stays), again; else DESTROY. Each = 109120195 ARG (Target_Angle, Shoot_Speed, 1000). Defaults Speed 300, Max 8.
        bool ErNaBulletMgr3(int i, int b)
        {
            float x = ErgonObjX(i), y = ErgonObjY(i);
            int route = (int)Math.Round(ErgonObjP(i, 2));
            float term = ErgonObjP(i, 1), la = ErgonObjP(i, 0), ta = ErgonObjP(i, 7), speed = ErgonObjP(i, 3);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    ErgonSetP(i, 7, route == 1 ? la + 90 : la - 90);
                    ErNaState(i, 1);
                    return true;
                case 1:
                    if (route == 1)
                    {
                        ErNaPair(x, y, la, term * .5f, ta, speed);
                    }
                    else
                    {
                        SpawnErgonLineBoom(x, y, 0, 1, ta, speed, 1000);
                    }

                    ErgonSetP(i, 5, 0);
                    ErNaState(i, 2);
                    return true;
                case 2:
                {
                    int num = (int)Math.Round(ErgonObjP(i, 5));

                    if (num < (int)Math.Round(ErgonObjP(i, 4)))
                    {
                        num++;
                        ErgonSetP(i, 5, num);
                        ErNaPair(x, y, la, term * (route == 1 ? num + .5f : num), ta, speed);
                    }
                    else
                    {
                        ErNaState(i, 3);
                    }

                    return true;
                }
                default:
                    if (ErNaStMs(i) >= 1000)
                    {
                        if (ErgonObjP(i, 6) < 2)
                        {
                            ErgonSetP(i, 6, ErgonObjP(i, 6) + 1);

                            if (route == 0 || route == 1)
                            {
                                ErgonSetP(i, 2, 1 - route);
                            }

                            ErNaState(i, 1);
                            return true;
                        }

                        return false;
                    }

                    return true;
            }
        }

        void ErNaPair(float x, float y, float lineAngle, float off, float ta, float speed)
        {
            float cx = off * (float)Math.Cos(ErNaRad(lineAngle)), cy = -off * (float)Math.Sin(ErNaRad(lineAngle));
            SpawnErgonLineBoom(x + cx, y + cy, 0, 1, ta, speed, 1000);
            SpawnErgonLineBoom(x - cx, y - cy, 0, 1, ta, speed, 1000);
        }

        // 109119008: Start f3@2130 -> Loop: Init (Num 0, Area 500, TB_Distance 50); T5 CHECK TIME 50 chase (PR-A6); T1 CHECK TIME EX 1000 IMMEDIATE:
        //  target boxes within distance(o, t.x, t.y - t.z) <= 500 -> Update_TimeBomb + 109119007 on 2 random of them (FOLLOWING), else Update_TimeBomb_Dummy +
        //  109119007 at (Dummy_X, Dummy_Y); T2 Num > Max -> off. End (E7 f2): f0 speed 0 + 109119280 POS 0 0 0 ARG 4000 500 500 0, f1@420 DESTROY
        bool ErNaArea4(int i, int b)
        {
            double st = ErNaStMs(i);
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            float x = ErgonObjX(i), y = ErgonObjY(i);

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    if (ErgonObjMs(i) >= 2130) // f3@2130
                    {
                        ErNaState(i, 1);
                        ErgonSetP(i, 1, 0);
                        ErgonSetP(i, 2, 50);
                        ErgonSetP(i, 7, 0);
                        ErgonSetP(i, 8, 0);
                    }

                    return ErgonObjMs(i) < 20000;
                case 1:
                {
                    if (st >= 50.0 * (ErgonObjP(i, 8) + 1))
                    {
                        // T5 Update_Speed: GET TARGET 1 DISTANCE LOW (characters), distance(o, t.x, t.y - 80), Accel = clamp(d, 1, 500) / 250
                        ErgonSetP(i, 8, ErgonObjP(i, 8) + 1);
                        var t = ErNaNearest(x, y);
                        float vx = 0, vy = 0;

                        if (t != null)
                        {
                            var px = ErgonPx(t.Position);
                            float dx = px.x - x, dy = px.y - 80 - y, dd = (float)Math.Sqrt(dx * dx + dy * dy);

                            if (dd > 0)
                            {
                                float sp = 200 * Math.Max(1, Math.Min(500, dd)) / 250;
                                vx = sp * dx / dd;
                                vy = sp * dy / dd;
                            }
                        }

                        ErgonSetP(i, 5, vx);
                        ErgonSetP(i, 6, vy);
                    }

                    if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0 && st >= 1000.0 * ErgonObjP(i, 7))
                    {
                        ErgonSetP(i, 7, ErgonObjP(i, 7) + 1);
                        ErNaAreaShot(i, dir, x, y);

                        if (ErgonObjP(i, 1) > ErgonObjP(i, 0))
                        {
                            ErgonObj[b + ErgonObjRules.Aux] |= 1; // T2 B3: T5 / T1 / T2 OFF
                            ErgonSetP(i, 5, 0);
                            ErgonSetP(i, 6, 0);
                        }
                    }

                    ErgonSetRowPos(i, x + ErgonObjP(i, 5) * FixedStep, y + ErgonObjP(i, 6) * FixedStep);
                    return ErgonObjMs(i) < 20000;
                }
                default:
                    if ((ErgonObj[b + ErgonObjRules.Aux] & 2) == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] |= 2;
                        SpawnErgonTbCircle(x, y, -1, 4000, 500, 500, 0);
                    }

                    return st < 420;
            }
        }

        void ErNaAreaShot(int i, int dir, float x, float y)
        {
            var near = new PlayerState[Players.Count];
            int n = 0;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var px = ErgonPx(p.Position);
                float dx = px.x - x, dy = px.y - ErgonPz(p) - y;

                if (dx * dx + dy * dy <= 500f * 500f)
                {
                    near[n++] = p;
                }
            }

            // Update_TimeBomb(_Dummy): Num + 1, TB_Distance + 10, Bullet = trunc(TB_Distance / 25), Area_Angle = cycle(rr(a, a + 180), 0, 360)
            float tb = ErgonObjP(i, 2) + 10;
            int a0 = (int)Math.Round(ErgonObjP(i, 4));
            int area = ((ErRr(a0, a0 + 180) % 360) + 360) % 360;
            ErgonSetP(i, 1, ErgonObjP(i, 1) + 1);
            ErgonSetP(i, 2, tb);
            ErgonSetP(i, 3, (float)Math.Truncate(tb / 25));
            ErgonSetP(i, 4, area);
            float bullets = ErgonObjP(i, 3);

            if (n > 0)
            {
                // GET TARGET RANDOM 2 -> CHECKUP OBJECT B2: 109119007 POS 0 0 TARGET 0 at each box, FOLLOWING 1 1 1, ARG (TB_Distance, Bullet)
                for (int k = 0; k < 2 && n > 0; k++)
                {
                    int pick = ErRr(0, n - 1);
                    var p = near[pick];
                    near[pick] = near[n - 1];
                    n--;
                    var px = ErgonPx(p.Position);
                    int s = ErgonSpawn(ErgonP3Obj.NaShot4, px.x, px.y, dir, tb, bullets, 400);

                    if (s >= 0)
                    {
                        ErgonObj[s * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id + 1;
                    }
                }
            }
            else
            {
                // B7: Dummy_Distance rr(150, 500 - TB_Distance), (D cos a, -D sin a) (the dummy point does not follow: 미확인)
                int dd = ErRr(150, 500 - (int)tb);
                double r = ErNaRad(area);
                ErgonSpawn(ErgonP3Obj.NaShot4, x + dir * dd * (float)Math.Cos(r), y - dd * (float)Math.Sin(r), dir, tb, bullets, 400);
            }
        }

        // 109119007: f0 109119280 POS 0 1 TARGET 0 ARG 3000 Scale 1000 3000 FOLLOWING; T1 CHECK TIME 200: characters at DISTANCE >= Scale -> the nearest,
        //  Shot_Angle = rr(T - 90, T + 90) with T = getAngle(o, t.x, t.y - 80, dir), else rr(0, 360); 109120195 POS (Scale cos, -Scale sin) ARG (angle, 400, 1000);
        //  T2 Bullet_Num > Max -> DESTROY (Max + 1 shots, 미확인 #11)
        bool ErNaShot4(int i, int b)
        {
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            int who = ErgonObj[b + ErgonObjRules.Aux] - 1;
            var fp = who >= 0 ? ErgonP3PlayerById(who) : null;

            if (fp != null && !fp.Departed)
            {
                var px = ErgonPx(fp.Position);
                ErgonSetRowPos(i, px.x, px.y);
            }

            float x = ErgonObjX(i), y = ErgonObjY(i), scale = ErgonObjP(i, 0);

            if (ErgonObj[b + ErgonObjRules.Aux2] == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = 1;
                ErNaState(i, 0);
                SpawnErgonTbCircle(x, y + 1, who, 3000, scale, 1000, 3000);
            }

            if (ErNaStMs(i) >= 200.0 * (ErgonObjP(i, 4) + 1))
            {
                ErgonSetP(i, 4, ErgonObjP(i, 4) + 1);
                PlayerState t = null;
                int bd = int.MaxValue;

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p))
                    {
                        continue;
                    }

                    var px = ErgonPx(p.Position);
                    int dd = ErgonEngineDistance(px.x - x, px.y - y);

                    if (dd >= scale && dd < bd)
                    {
                        bd = dd;
                        t = p;
                    }
                }

                int shot;

                if (t != null)
                {
                    var tp = ErgonPx(t.Position);
                    double aw = Math.Atan2(-(tp.y - 80 - y), tp.x - x) * 180 / Math.PI;
                    int ta = (int)Math.Round(dir > 0 ? aw : 180 - aw);
                    shot = ErRr(ta - 90, ta + 90);
                }
                else
                {
                    shot = ErRr(0, 360);
                }

                ErgonSetP(i, 3, ErgonObjP(i, 3) + 1);
                double r = ErNaRad(shot);
                SpawnErgonLineBoom(x + dir * scale * (float)Math.Cos(r), y - scale * (float)Math.Sin(r), 0, dir, shot, ErgonObjP(i, 2), 1000);

                if (ErgonObjP(i, 3) > ErgonObjP(i, 1))
                {
                    return false;
                }
            }

            return ErgonObjMs(i) < 20000;
        }

        // 109119021: one drone per update, n = 1..Max: angle 360 / Max n + Start_Angle, POS 0 0 0, 109119031 ARG (Target_ID 0 1000 1000 3000 0 X Y 0 0 20)
        //  with X / Y = 500 (cos, -sin); then DESTROY. Follows its character (POS 0 -60 0).
        bool ErNaDroneMgr5(int i, int b)
        {
            var t = ErgonP3PlayerById(ErgonObj[b + ErgonObjRules.Aux] - 1);

            if (t != null && !t.Departed)
            {
                var px = ErgonPx(t.Position);
                ErgonSetRowPos(i, px.x, px.y - 60);
            }

            int max = (int)Math.Round(ErgonObjP(i, 1));
            int n = (int)Math.Round(ErgonObjP(i, 3)) + 1;
            ErgonSetP(i, 3, n);
            double a = ErNaRad(360.0 / Math.Max(1, max) * n + ErgonObjP(i, 2));
            ErgonSpawn(ErgonP3Obj.NaDrone, ErgonObjX(i), ErgonObjY(i), 1, ErgonObjP(i, 0), 0, 1000, 1000, 3000, 0,
                500 * (float)Math.Cos(a), -500 * (float)Math.Sin(a), 0, 0, 20);
            return n < max;
        }

        // 109119022: Drone_Manager_0 at 0 / 500 / 1000 ms the 10 drones (MAP), ARG 0 20 800 0 1500 0 X Y 1 1; then Drone_Manager_1:
        //  CHECK TIME 500 one random Off drone -> Loop; CHECK TIME 100 no drone -> DESTROY
        static readonly float[] NaA6Drones = { 50, 250, 1477, 250, 292, -100, 292, 600, 1258, -100, 1258, 600, 533, 250, 775, -100, 1016, 250, 775, 600 };
        static readonly int[] NaA6Groups = { 0, 2, 6, 10 };

        bool ErNaDroneMgr6(int i, int b)
        {
            double age = ErgonObjMs(i);

            if (ErgonObj[b + ErgonObjRules.Cur] == 0)
            {
                int g = (int)Math.Round(ErgonObjP(i, 0));

                while (g < 3 && age >= 500.0 * g)
                {
                    for (int k = NaA6Groups[g]; k < NaA6Groups[g + 1]; k++)
                    {
                        ErgonSpawn(ErgonP3Obj.NaDrone, ErgonObjX(i), ErgonObjY(i), 1, 0, 20, 800, 0, 1500, 0, NaA6Drones[2 * k], NaA6Drones[2 * k + 1], 1, 1, 0);
                    }

                    g++;
                    ErgonSetP(i, 0, g);
                }

                if (g >= 3)
                {
                    ErNaState(i, 1); // B2 end: CUSTOM 0 -> Drone_Manager_1
                    ErgonSetP(i, 1, 0);
                }

                return true;
            }

            double st = ErNaStMs(i);
            int drones = 0, off = 0;

            for (int k = 0; k < ErgonObjRules.Cap; k++)
            {
                if (ErgonObjKind(k) == ErgonP3Obj.NaDrone)
                {
                    drones++;

                    if (ErgonObjField(k, ErgonObjRules.Cur) == 7)
                    {
                        off++;
                    }
                }
            }

            if (st >= 500.0 * (ErgonObjP(i, 1) + 1))
            {
                ErgonSetP(i, 1, ErgonObjP(i, 1) + 1);

                if (off > 0)
                {
                    int pick = ErRr(0, off - 1);

                    for (int k = 0; k < ErgonObjRules.Cap; k++)
                    {
                        if (ErgonObjKind(k) == ErgonP3Obj.NaDrone && ErgonObjField(k, ErgonObjRules.Cur) == 7 && pick-- == 0)
                        {
                            ErNaState(k, 1);
                            break;
                        }
                    }
                }
            }

            return !(ErEvery(st, st - 1000.0 / 60.0, 100, false) && drones == 0);
        }

        // 109119031: Start (500 60x2 540 60): INTERP f0-1 (0-560) OFFSET (X, Y) / map (X, Y) ACCEL, f4@1160 -> Loop (Use_Wait 0) / Off (1).
        //  Loop T0 LIMIT 1: Target_ID != 0 -> that passive, 0 -> the nearest target box; Start_Angle = getAngle(o, t.x, t.y - t.z, 1) + rs(-Gap, Gap);
        //  none -> End. Start_Delay -> 109119032 ARG (Target_ID, Start_Angle, Angle_Speed, Pre, Move, Post); Pre + 500 -> Move -> Post -> End (f7@1200 DESTROY)
        bool ErNaDrone(int i, int b)
        {
            float x = ErgonObjX(i), y = ErgonObjY(i);

            if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 1;
                ErNaState(i, 0);
                bool map = Math.Round(ErgonObjP(i, 8)) == 1;
                ErgonSetP(i, 6, map ? ErgonObjP(i, 6) : x + ErgonObjP(i, 6));
                ErgonSetP(i, 7, map ? ErgonObjP(i, 7) : y + ErgonObjP(i, 7));
                ErgonSetP(i, 8, x);
                ErgonSetP(i, 11, y);
            }

            double st = ErNaStMs(i);
            int cur = ErgonObj[b + ErgonObjRules.Cur];

            if (cur >= 2 && cur <= 5 && ErgonAliveCount() == 0)
            {
                ErNaState(i, 6); // T8 1000 ms: no target box -> End
                return true;
            }

            switch (cur)
            {
                case 0:
                {
                    double u = Math.Min(1, st / 560), kk = 2 * u - u * u;
                    ErgonSetRowPos(i, (float)(ErgonObjP(i, 8) + (ErgonObjP(i, 6) - ErgonObjP(i, 8)) * kk), (float)(ErgonObjP(i, 11) + (ErgonObjP(i, 7) - ErgonObjP(i, 11)) * kk));

                    if (st >= 1160)
                    {
                        ErNaState(i, Math.Round(ErgonObjP(i, 9)) == 0 ? 1 : 7);
                    }

                    return true;
                }
                case 1:
                {
                    int id = (int)Math.Round(ErgonObjP(i, 0));
                    float tx, ty;

                    if (id != 0)
                    {
                        if (!ErNaRowIs(id - 1, ErgonP3Obj.TbCircle, ErgonP2Var[ErgonP3Rules.PNaA5Born]))
                        {
                            ErNaState(i, 6);
                            return true;
                        }

                        tx = ErgonObjX(id - 1);
                        ty = ErgonObjY(id - 1);
                    }
                    else
                    {
                        var t = ErNaNearest(x, y);

                        if (t == null)
                        {
                            ErNaState(i, 6);
                            return true;
                        }

                        var px = ErgonPx(t.Position);
                        tx = px.x;
                        ty = px.y - ErgonP3CrystalHeight(t);
                    }

                    float ang = (float)(Math.Atan2(-(ty - y), tx - x) * 180 / Math.PI);
                    float gap = ErgonObjP(i, 10);

                    if (gap != 0)
                    {
                        ang += ErRr(0, 1) == 0 ? -gap : gap; // rs(-Gap, Gap): one of the two values (§0-3)
                    }

                    ErgonSetP(i, 11, ang);
                    ErNaState(i, 2);
                    return true;
                }
                case 2:
                    if (st >= ErgonObjP(i, 2))
                    {
                        // Initialise P6 before the first laser update so the spawn frame already stops at the blocker.
                        ErgonDroneAim(i, out float angle, out float length);
                        int l = ErgonSpawn(ErgonP3Obj.NaLaser, x, y, 1, ErgonObjP(i, 0), angle, ErgonObjP(i, 1), ErgonObjP(i, 3), ErgonObjP(i, 4), ErgonObjP(i, 5), length);
                        ErgonObj[b + ErgonObjRules.Aux2] = l + 1;
                        ErNaState(i, 3);
                    }

                    return true;
                case 3:
                    if (st >= ErgonObjP(i, 3) + 500)
                    {
                        ErNaState(i, 4);
                    }

                    return true;
                case 4:
                    if (st >= ErgonObjP(i, 4))
                    {
                        ErNaState(i, 5);
                    }

                    return true;
                case 5:
                    if (st >= ErgonObjP(i, 5))
                    {
                        ErNaState(i, 6);
                    }

                    return true;
                case 6:
                    return st < 1200;
                default:
                    return ErgonObjMs(i) < 20000; // Off: waits for 109119022 (time limit 20000)
            }
        }

        // 109119032: Pre -> Move -> Post with T4 CHECK TIME EX 50 (not IMMEDIATE): RECT (length, 5) at the angle -> stack 5 + APPEND HIT laser.atk -30,
        //  HP LOSS 1 x grade, gauge -4 / -1; length 2000 cut by Loop time-bullet circles, 1 when the origin is inside one (PR-A7); Laser_End f6@360 DESTROY
        bool ErNaLaser(int i, int b)
        {
            float x = ErgonObjX(i), y = ErgonObjY(i), ang = ErgonObjP(i, 1);

            if (ErgonObj[b + ErgonObjRules.Cur] == 1)
            {
                return ErNaStMs(i) < 360;
            }

            double age = ErgonObjMs(i), total = ErgonObjP(i, 3) + ErgonObjP(i, 4) + ErgonObjP(i, 5);
            float len = ErNaLaserLength(x, y, ang);
            ErgonSetP(i, 6, len);

            if (age >= total)
            {
                ErNaState(i, 1);
                return true;
            }

            if (age >= 50.0 * (ErgonObj[b + ErgonObjRules.Aux] + 1))
            {
                ErgonObj[b + ErgonObjRules.Aux]++;

                foreach (var p in Players)
                {
                    if (ErgonEx1BeamTouches(p, x, y, ang, len))
                    {
                        ErgonP3Hurt(i, p, -30, 5, 1, 4, 1, "ergon3_laser", false);
                    }
                }
            }

            return true;
        }

        // During the windup the direction is locked, but a moving circle can still intercept the shot.
        public bool ErgonDroneAim(int row, out float angle, out float length)
        {
            angle = length = 0;
            if (ErgonObjKind(row) != ErgonP3Obj.NaDrone || ErgonObjField(row, ErgonObjRules.Cur) != 2)
                return false;
            angle = ErgonObjP(row, 11);
            length = ErNaLaserLength(ErgonObjX(row), ErgonObjY(row), angle);
            return length > 1f;
        }

        // The three beam types share one path to the nearest live blocker.
        // P6 is the length from the base of the beam, in map units.
        float ErNaLaserLength(float x, float y, float angle) => ErgonBeamLength(x, y, angle, false);

        // 109123375: Deer_Bullet T0 LIMIT 1: the circle -> INTERP TIME 1000 OFFSET 0 UNIFORM tracing it -> Last (540): f0 109120189 at the circle FOLLOWING
        //  ARG 5000 1.2 0 0 0, f4@400 DESTROY
        bool ErNaDeer(int i, int b)
        {
            int c = (int)Math.Round(ErgonObjP(i, 0)) - 1;
            bool has = ErNaRowIs(c, ErgonP3Obj.TbCircle, (int)Math.Round(ErgonObjP(i, 3)));

            if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0)
            {
                if (!has)
                {
                    return ErgonObjMs(i) < 20000; // waits (time limit 미확인)
                }

                ErgonObj[b + ErgonObjRules.Aux] |= 1;
                ErNaState(i, 0);
                ErgonSetP(i, 1, ErgonObjX(i));
                ErgonSetP(i, 2, ErgonObjY(i));
            }

            double st = ErNaStMs(i);

            if (ErgonObj[b + ErgonObjRules.Cur] == 0)
            {
                if (has)
                {
                    double u = Math.Min(1, st / 1000);
                    float fx = ErgonObjP(i, 1), fy = ErgonObjP(i, 2);
                    ErgonSetRowPos(i, (float)(fx + (ErgonObjX(c) - fx) * u), (float)(fy + (ErgonObjY(c) - fy) * u));
                }

                if (st >= 1000)
                {
                    ErNaState(i, 1);
                }

                return true;
            }

            if ((ErgonObj[b + ErgonObjRules.Aux] & 2) == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 2;
                float rx = has ? ErgonObjX(c) : ErgonObjX(i), ry = has ? ErgonObjY(c) : ErgonObjY(i);
                int r = ErgonSpawn(ErgonP3Obj.NaExpRing, rx, ry, 1, 5000, 1.2f, has ? ErgonObjField(c, ErgonObjRules.Born) : -1);

                if (r >= 0 && has)
                {
                    ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Aux] = c + 1;
                }
            }

            return st < 400;
        }

        // 109120189: Start f2@1200 -> Loop: Ring_Time (flash at End - 2000, client) -> Last (1040): FRAME SET 0 target boxes at distance > 150 x Size
        //  -> stack 30 + APPEND HIT ring_exp.atk 200, HP LOSS 3 x grade ([poison] not built, 미확인); f6@960 DESTROY. Follows the circle.
        bool ErNaExpRing(int i, int b)
        {
            int c = ErgonObj[b + ErgonObjRules.Aux] - 1;

            if (ErNaRowIs(c, ErgonP3Obj.TbCircle, (int)Math.Round(ErgonObjP(i, 2))))
            {
                ErgonSetRowPos(i, ErgonObjX(c), ErgonObjY(c));
            }

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    if (ErgonObjMs(i) >= 1200)
                    {
                        ErNaState(i, 1);
                    }

                    return true;
                case 1:
                    if (ErNaStMs(i) >= ErgonObjP(i, 0))
                    {
                        ErNaState(i, 2);
                    }

                    return true;
                default:
                    if (ErgonObj[b + ErgonObjRules.Aux2] == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Aux2] = 1;
                        float x = ErgonObjX(i), y = ErgonObjY(i), r = 150 * ErgonObjP(i, 1);

                        foreach (var p in Players)
                        {
                            if (!ErgonCanHit(p))
                            {
                                continue;
                            }

                            if (CrystalDistanceSquared(p, x, y) > r * r)
                            {
                                ErgonP3Hurt(i, p, 200, 30, 3, 0, 0, "ergon3_ring");
                            }
                        }
                    }

                    return ErNaStMs(i) < 960;
            }
        }
    }
}
