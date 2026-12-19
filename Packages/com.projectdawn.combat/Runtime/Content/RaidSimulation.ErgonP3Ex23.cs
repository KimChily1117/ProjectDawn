#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈 EX2 (slot 15: Attack_Ex_2_00 -> E46 -> E47 -> E48 -> E49) and EX3 (slot 16: Attack_Ex_3_00 -> E55
    //  -> E56 -> E57 -> E58) (Research/ergon-extreme-20261211/p3/sec-B3-ex.md §3-2 / §3-3; frame / trigger details from p3/dump/
    //  boss-acts-annotated.txt and p3/tools/b3_po.py). Boss acts here, the object rows in RaidSimulation.ErgonP3Ex23b.cs.
    //  State: the per-act vars VA..VH (below at each act), rows ErgonP3Obj 360-381. Shared rows reused: Bullet / FanGen / LineBoom / TbLine /
    //  TbCircle / MoveTarget (ErgonP3Common.cs), NaShot4 109119007 (ErgonP3NormalsA.cs), ExpBullet 109119279 / Detonator (ErgonP3NormalsB.cs;
    //  EX3's bullet_manager 109122925 has exactly the trigger set of 109119278, so it runs as a Detonator row).
    //
    //  Readings of this file (each marked at its use):
    //   - frame times are the BASE ANI [DELAY] sums; inner loops are written out (E46 (20,25,2) -> its frames after 25 move by 12 in the table:
    //     f27 @3760, f31 @4580, f34 @9740, 9800 ms; the spec's 2560 / 3380 / 8540 ignore the loop). A15 [FRAME] 9 / 11 are @2140 / @2320
    //     (the spec's 1140 / 2240 are frames 8 / 10);
    //   - PROJECT RULE B3-E23-1: an INTERPOLATION without [STOP MOVE UNABLE POS] is not clamped to the walk area (E57 f11 carries the flag
    //     to stop at the edge, so the others do not stop): E48 goes to the move target MAP (775, 100) (y 100 is above the walk area 180..576);
    //   - PROJECT RULE B3-E23-2: in [POS] `MAP` x y the MAP label covers x only; y is relative to the creator: thrust avatars at the manager
    //     y +- Avatar_Y (미확인 sec-B3 §6-3 12), the A15 deer_0 start at the boss y - 120 (the spec wrote MAP -120; display only, the deer runs
    //     to MAP (Move_X, Move_Y));
    //   - the chase (E55 f3 / E56 f5 / E57 f3): SET SPEED X 300 until the first CHECK TIME 50, then Speed += Accel_Base 15 (cos, -0.5 sin) of
    //     getAngle(boss, target, dir) every 50 ms; x speeds follow the boss direction, the walk area clamps the boss (map collision);
    //   - the sword avatars: T1 CHECK TIME EX 600 REPEAT 6 is turned off at the teleport 3200 ms later -> 5 avatars per act (600 .. 3000);
    //   - "SET TOP PARENT" makes the boss the parent: children of a destroyed manager stay (DESTROY WHEN PARENT DIE = the boss).
    //  Not built (no project mechanism): poison (ring_exp), bleeding (Attack_3_Sword / Avatar_Blade / Attack_Ex_3_Thrust), lightning
    //   (bullet_boom), HP LOSS APPENDAGE k x grade (core: stored, not applied), NAME HIDE, z moves (floating, z 80 / 120 / 350), SHAKING,
    //   FLASH SCREEN, RADIAL BLUR, SIMPLE WARNINGs / AREA GENERATORs (the client draws them from the acts / rows), SET NEUTRALIZE LIMIT 0.
    public static partial class ErgonP3Rules
    {
        public const int X23A15 = 3115, X23E46 = 3246, X23E47 = 3247, X23E48 = 3248, X23E49 = 3249;
        public const int X23A16 = 3116, X23E55 = 3255, X23E56 = 3256, X23E57 = 3257, X23E58 = 3258;

        // E46 inner loop (20,25,2): ANI frame f >= 26 sits at table index f + 12
        public static int X23E46Frame(int f) => f >= 26 ? f + 12 : f;

        const string NameX23 = "조화를 이룬 자"; // <7::Ergon_Phase_3_MainPattern_2 / _3> strings are 미확인 (sec-B3 §6-1 15): the boss name stays

        public static readonly ErgonRules.Act[] ActsEx23 =
        {
            // A15 attack_ex_2_00 5120: f1 100, f4 760, f9 2140, f11 2320, f15 5060
            ErgonRules.NewAct(X23A15, "ergon3_attack_ex_2_00", NameX23, "100 80x2 500 80x2 120 100 1000 100 80x4 2500 60", hold: true),
            // E46 attack_ex_2_01 35 fr 8600, (20,25,2) -> 9800: f2 160, f5 400, f16 1100, f27 3760, f31 4580, f34 9740
            ErgonRules.NewAct(X23E46, "ergon3_attack_ex_2_01", NameX23, "80x5 60x10 100x2 500 100x20 60x2 600 80x4 5000 60", hold: true),
            // E47 attack_ex_2_02 10320: f1 100, f12 800, f18 1860, f21 4000, f25 10260
            ErgonRules.NewAct(X23E47, "ergon3_attack_ex_2_02", NameX23, "100 60x10 100x2 500 100x2 200 60x2 2000 80 100 80x2 6000 60", hold: true),
            // E48 attack_ex_2_03 32 fr, (27,30,9999) written out: f1 100, f13 900, f14 1300, f16 1500, f21 4100, f23 4260, f26 4540; leaves by T6
            ErgonRules.NewAct(X23E48, "ergon3_attack_ex_2_03", NameX23, "100 60x10 100x2 400 100x2 200 1500 400 200 300 80x3 100x2 700 100x40000 100", hold: true),
            // E49 attack_ex_2_04 5190: f4 400, f12 2070, f19 4190
            ErgonRules.NewAct(X23E49, "ergon3_attack_ex_2_04", NameX23, "100x4 80x3 150 80 100 1000 100x2 120 500 150x2 1000 100 1000", hold: true),
            // A16 attack_ex_3_00 4320: f1 100, f4 760, f13 2020, f23 3020, f28 3520, f35 4220
            ErgonRules.NewAct(X23A16, "ergon3_attack_ex_3_00", NameX23, "100 80x2 500 80x2 120 100x4 500 80 100x23", hold: true),
            // E55 attack_ex_3_01 8600: f3 1280, f6 4480, f11 6300, f12 6360, f13 6420, f14 6480, f21 8500
            ErgonRules.NewAct(X23E55, "ergon3_attack_ex_3_01", NameX23, "200 80 1000 100x2 3000 100x2 120 1000 500 60x5 100 1500 100x4", hold: true),
            // E56 attack_ex_3_02 8220: f5 1440, f8 4640, f12 5940, f13 6020, f14 6100, f17 6880, f18 6960, f19 7040, f26 8120
            ErgonRules.NewAct(X23E56, "ergon3_attack_ex_3_02", NameX23, "200 80x3 1000 100x2 3000 100x3 1000 80x3 400 300 80x3 500 100x6", hold: true),
            // E57 attack_ex_3_03 39 fr, (31,38,999) written out: f3 2280, f6 5480, f10 6360, f11 6560, f14 6880, f20 7240, f21 7320, f25 7780; leaves by T10
            ErgonRules.NewAct(X23E57, "ergon3_attack_ex_3_03", NameX23, "200 80 2000 100x2 3000 100x2 80 600 200 100 120 100 60x6 80x2 200 100 80x4 100x8003", hold: true),
            // E58 attack_ex_3_04 4940: f1 200, f8 760, f11 1000, f13 1500, f20 3640, f23 4840
            ErgonRules.NewAct(X23E58, "ergon3_attack_ex_3_04", NameX23, "200 80x10 400 100 1240 100x4 400 100x3 1000 100", hold: true),
        };
    }

    public static partial class ErgonP3Obj
    {
        // EX2 / EX3 rows (P = the .obj ARG values x100 unless noted; Cur = the object's action, Cnt = the tick it started)
        public const int X23Deer0 = 360;     // 109120503 deer_0: P0 Move_X, P1 Move_Y, P2 / P3 start; Cur 0 Deer_Move / 1 Deer_Last
        public const int X23Ring0 = 361;     // 109120505 expring_0 (the boss picks it): P0 Size, P1 Ring_Angle, P2 Ring_Time; Cur 0 Start / 1 Loop / 2 Activate / 3 Last
        public const int X23Deer1 = 362;     // 109120504 deer_1: P0..P9 args, P10 Angle_Current, P11 Angle_Unit; Cur 0..2 route / 10..12 route waiting its Init / 3 Last;
                                             //  Aux = Move_Time_End tick, Hit = speed x x8 (own direction), Aux2 = speed y x8
        public const int X23Ring1 = 363;     // 109120506 expring_1 (self-timed): P0 Ring_Time, P1 Size, P2 Ring_Angle; Cur 0 Start / 1 Loop / 2 Last
        public const int X23Staff2 = 364;    // 109120196 ex_2 staff: P0 Route; Cur 0 Loop / 1 Casting / 2 Rotate / 3 Rotate_End; Aux2 = Rotate f2 teleport done
        public const int X23BulletMgr = 365; // 109120186 bulletmanager: P0 Shot_Route, P1 Shot_Max, P2 Create_X, P3 Create_X_Interval; Aux = shots
        public const int X23Deer2Mgr = 366;  // 109122928 deer_2_manager: P0..P4 Order_0..4, P5 / P6 Create_X / Y, P7 Ring_Start, P8 Ring_Time_Start; Aux = Deer_Num
        public const int X23Deer2Mark = 367; // 109123372 deer_2_target: P0 Order_Num, P1 Ring_Time, P2 Ring_Scale
        public const int X23Deer2 = 368;     // 109120187 deer_2: P0 Deer_Num, P1 Ring_Time, P2 Ring_Size, P3 / P4 start, P5 / P6 target, P7 Angle_Current; Cur 0 Move / 1 Last
        public const int X23Staff3 = 369;    // 109122921 ex_3 staff (display): f1 1200 makes the 6 staff avatars, f2 1300 DESTROY
        public const int X23StaffFan = 370;  // 109122922 staff avatar (display): P0 Start_Angle, P1 / P2 start; Cur 0 Start / 1 End
        public const int X23Sword = 371;     // 109122923 sword avatar: P0 Avatar_Num; Aux = Speed_X x8 (the Y AXIS takes Speed_X too, original)
        public const int X23Slash = 372;     // 109123564 attackobject (circle cut, 80 ms): P0 Distance_In
        public const int X23Slash2 = 373;    // 109123565 attackobject_second (ring cut, 80 ms): P0 Distance_In, P1 Distance_Out
        public const int X23StaffMgr = 374;  // 109122926 staff_manager: P0 Create_Num_Max, P1 Pattern_Time, P2 Staff_Shoot_Time, P3 Staff_Shoot_Num, P4 Staff_Angle,
                                             //  P5 Angle_Unit, P6 Staff_Angle_Unit; Aux = Create_Num, Aux2 = shoots made
        public const int X23RingStaff = 375; // 109122924 staff_avatar_0 (mines): Cur 0 Start / 1 Shot / 2 End; Hit = speed x x8, Aux2 = speed y x8
        public const int X23ShootWarn = 376; // 109123543 staff_shootwarning: P0 Target_ID (player id), P1 Target_Angle; Aux 0 / 1 angle set / 2 shoot made
        public const int X23Shoot = 377;     // 109123544 staff_shoot: P0 Start_Angle, P1 Speed_Base, P2 / P3 Previous_X / Y; Cur 0 Start / 1 Shoot
        public const int X23ThrustMgr = 378; // 109122929 thrustmanager: P0 Avatar_Num_Max, P1 Avatar_X, P2 Avatar_Dir, P3 Avatar_Y; Aux = pairs, Aux2 = seconds
        public const int X23Thrust = 379;    // 109122930 thrust avatar: P0 Avatar_Dir, P1 start x
        public const int X23LastStaff = 380; // 109123547 laststaff (display): Cur 0 Start / 1 End
        public const int X23LastFan = 381;   // 109123546 laststaff_avatar (display): P0 / P1 start, P2 / P3 the laststaff, P4 RandomAngle
        public const int X23Last = 399;
    }

    public partial class RaidSimulation
    {
        // ================= boss acts =================
        bool ErgonP3Ex23Step(int id, ErgonRules.Act d, double e, double pe)
        {
            switch (id)
            {
                case ErgonP3Rules.X23A15:
                case ErgonP3Rules.X23E46:
                case ErgonP3Rules.X23E47:
                case ErgonP3Rules.X23E48:
                case ErgonP3Rules.X23E49:
                    StepX2E23(id, d, e, pe);
                    return true;
                case ErgonP3Rules.X23A16:
                case ErgonP3Rules.X23E55:
                case ErgonP3Rules.X23E56:
                case ErgonP3Rules.X23E57:
                case ErgonP3Rules.X23E58:
                    StepX3E23(id, d, e, pe);
                    return true;
            }

            return false;
        }

        // ON SET ACTION + the frame-0 triggers
        void ErgonP3Ex23Enter(int id)
        {
            switch (id)
            {
                case ErgonP3Rules.X23A15:
                    SpawnErgonMoveTarget(775, 180, id); // T1 ON SET: move_target 109119013 MAP (775, 180) ARG getCurrentActionIndex()
                    break;
                case ErgonP3Rules.X23E47:
                    ErgonKillKind(ErgonP3Obj.X23BulletMgr); // T6 f0: the E46 bulletmanager 109120186 -> DESTROY
                    StaffCustomE23(1); // T4 f0: staff 109120196 custom 0 (Casting)
                    break;
                case ErgonP3Rules.X23E48:
                    // T0 ON SET: move_target MAP (775, 100, z 350); T12 f0: the bulletmanager -> DESTROY; T7 f0: staff custom 0
                    SpawnErgonMoveTarget(775, 100, id);
                    ErgonKillKind(ErgonP3Obj.X23BulletMgr);
                    StaffCustomE23(1);
                    break;
                case ErgonP3Rules.X23A16:
                    SpawnErgonMoveTarget(775, 300, id); // T0 ON SET: move_target MAP (775, 300)
                    break;
                case ErgonP3Rules.X23E55:
                    StaffManagerE23(6000); // T8 f0 Staff_Update + 109122926 MAP (775, 300) ARG (RingStaff, 6000, 800, Shoot)
                    break;
                case ErgonP3Rules.X23E56:
                case ErgonP3Rules.X23E57:
                    StaffManagerE23(8000); // T9 / T8 f0: ARG (RingStaff, 8000, 800, Shoot)
                    break;
                case ErgonP3Rules.X23E58:
                    SpawnErgonMoveTarget(775, 300, id); // T6 f0: move_target MAP (775, 300)
                    break;
            }
        }

        // ---------------- EX2 ----------------
        void StepX2E23(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;

            switch (id)
            {
                case ErgonP3Rules.X23A15:
                    if (ErFrame(d, 1, e, pe))
                    {
                        MoveToMarkE23(d, id, 1, 6); // T2 f1: SET DIRECTION TO CHECKUP + INTERPOLATION f1..6 (100 -> 1040) ACCEL, ZPOS ZERO
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        // T0 f11 (2320): notice <7::Ergon_Phase_3_MainPattern_2>; deer_0 x 2: POS `MAP` 575 -120 FIX RIGHT ARG 1250 250 /
                        //  `MAP` 975 -120 FIX LEFT ARG 150 250 (only x carries MAP: y = the boss y - 120, B3-E23-2; the deer runs to MAP (Move_X, Move_Y))
                        float dy = b.y - 120;
                        ErgonSpawn(ErgonP3Obj.X23Deer0, 575, dy, 1, 1250, 250, 575, dy);
                        ErgonSpawn(ErgonP3Obj.X23Deer0, 975, dy, -1, 150, 250, 975, dy);
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        ErgonChain(ErgonP3Rules.X23E46); // T5 f15 (5060) -> E46
                    }

                    return;
                case ErgonP3Rules.X23E46:
                case ErgonP3Rules.X23E47:
                    {
                        bool first = id == ErgonP3Rules.X23E46;
                        int fPick = first ? 5 : 1, fPickEnd = first ? 15 : 11, fLine = first ? 16 : 12;

                        if (first && ErFrame(d, 2, e, pe))
                        {
                            ErgonSpawn(ErgonP3Obj.X23Staff2, b.x + ErDir * 80, b.y, ErDir); // T4 f2 (160): staff 109120196 POS 80 0 80
                        }

                        if (first && ErFrame(d, 5, e, pe))
                        {
                            StaffCustomE23(1); // T5 f5 (400): staff custom 0 (Casting)
                        }

                        if (ErFrame(d, fPick, e, pe))
                        {
                            // T0 f5 (400) / f1 (100): GET TARGET RANDOM 1 of the summoned 109120505 -> SET DIRECTION TO CHECKUP + INTERPOLATION f5..15
                            //  (400 -> 1100) / f1..11 (100 -> 800) OFFSET 0 80 0 ACCEL; DELAY 600 -> that ring custom 1 (Activate)
                            int r = RandomRowE23(ErgonP3Obj.X23Ring0);

                            if (r >= 0)
                            {
                                v[ErgonRules.VA] = r + 1;
                                v[ErgonRules.VB] = ErgonObjField(r, ErgonObjRules.Born);
                                v[ErgonRules.VC] = TickIndex + ErgonMsTicks(600);
                                float rx = ErgonObjX(r), ry = ErgonObjY(r);
                                FaceXE23(rx);
                                ErgonMoveTo(d, fPick, fPickEnd, new Vector2(rx, ry + 80), 1);
                            }
                        }

                        if (v[ErgonRules.VC] != 0 && TickIndex >= v[ErgonRules.VC])
                        {
                            int r = v[ErgonRules.VA] - 1;
                            v[ErgonRules.VC] = 0;

                            if (r >= 0 && ErgonObjKind(r) == ErgonP3Obj.X23Ring0 && ErgonObjField(r, ErgonObjRules.Born) == v[ErgonRules.VB])
                            {
                                ActivateRing0E23(r);
                            }
                        }

                        if (ErFrame(d, fLine, e, pe))
                        {
                            // T1 f16 (1100) / f12 (800): x <= 775 -> RIGHT else LEFT; Update_Line (Angle rr(-90, 90)); two timebomb_line 109119282
                            v[ErgonRules.VFacing] = b.x <= 775 ? 1 : -1;
                            TimeLinesE23(ErRr(-90, 90));
                        }

                        int fDeer = first ? ErgonP3Rules.X23E46Frame(27) : 18;

                        if (ErFrame(d, fDeer, e, pe))
                        {
                            // T2 f27 (3760) / f18 (1860): deer_1 109120504 POS 0 -80 0 (E46) / 120 -80 0 (E47), FIX RIGHT when x <= 775 else LEFT
                            int dd = b.x <= 775 ? 1 : -1;
                            float ox = first ? 0 : 120;
                            float[] args = first
                                ? new float[] { 2000, 200, 0, 40, 2000, 250, -30, 0, 0, 0 }
                                : new float[] { 1500, 150, 0, -30, 2000, 300, 30, 1500, 180, 100 };
                            SpawnDeer1E23(b.x + ErDir * ox, b.y - 80, dd, args);
                        }

                        int fShot = first ? ErgonP3Rules.X23E46Frame(31) : 21;

                        if (ErFrame(d, fShot, e, pe))
                        {
                            // T6 f31 (4580) ARG 1 5 / T5 f21 (4000) ARG 0 5: bulletmanager 109120186 POS 0 FIX RIGHT
                            SpawnBulletMgrE23(b.x, b.y, first ? 1 : 0, 5);
                        }

                        int fNext = first ? ErgonP3Rules.X23E46Frame(34) : 25;

                        if (ErFrame(d, fNext, e, pe))
                        {
                            ErgonChain(first ? ErgonP3Rules.X23E47 : ErgonP3Rules.X23E48); // T3 f34 (9740) -> E47 / f25 (10260) -> E48
                        }

                        return;
                    }
                case ErgonP3Rules.X23E48:
                    if (ErFrame(d, 1, e, pe))
                    {
                        // T1 f1: the move target (Attack_ID == this action) -> SET DIRECTION TO CHECKUP + INTERPOLATION f1..10 (100 -> 700) ACCEL
                        //  (no STOP MOVE UNABLE POS: not clamped, PROJECT RULE B3-E23-1); CHANGE FLOATING HEIGHT 1 (z 350: client)
                        int m = ErgonP3Find(ErgonP3Obj.MoveTarget, id);

                        if (m >= 0)
                        {
                            FaceXE23(ErgonObjX(m));
                            v[ErgonRules.VB] = (int)Math.Round(b.x * 16);
                            v[ErgonRules.VC] = (int)Math.Round(b.y * 16);
                            v[ErgonRules.VD] = (int)Math.Round(ErgonObjX(m) * 16);
                            v[ErgonRules.VE] = (int)Math.Round(ErgonObjY(m) * 16);
                            v[ErgonRules.VF] = 1;
                        }
                    }

                    if (v[ErgonRules.VF] == 1)
                    {
                        double u = Math.Max(0, Math.Min(1, (e - d.Start[1]) / (d.Start[11] - d.Start[1]))), k = 2 * u - u * u;
                        float x = (float)(v[ErgonRules.VB] / 16.0 + (v[ErgonRules.VD] - v[ErgonRules.VB]) / 16.0 * k);
                        float y = (float)(v[ErgonRules.VC] / 16.0 + (v[ErgonRules.VE] - v[ErgonRules.VC]) / 16.0 * k);
                        Boss.Position = ErgonAt(x, y);

                        if (u >= 1)
                        {
                            v[ErgonRules.VF] = 2;
                        }
                    }

                    if (ErFrame(d, 13, e, pe))
                    {
                        v[ErgonRules.VFacing] = 1; // T2 f13 (900): SET DIRECTION RIGHT, INTERPOLATION 300 ms z + 60 (client)
                    }

                    if (ErFrame(d, 16, e, pe))
                    {
                        TimeLinesE23(90); // T4 f16 (1500): Update_Line with Angle 90 -> two vertical lines at the boss x -+ 750
                    }

                    if (ErFrame(d, 21, e, pe))
                    {
                        StaffCustomE23(2); // T8 f21 (4100): staff custom 1 (Rotate)
                    }

                    if (ErFrame(d, 23, e, pe))
                    {
                        SpawnDeer2MgrE23(b.x, b.y); // T5 f23 (4260): deer_2_manager 109122928 POS 0 0 0
                    }

                    if (ErFrame(d, 26, e, pe))
                    {
                        v[ErgonRules.VA] = TickIndex; // T11 f26 (4540): T6 ON (CHECK TIME 20000 -> custom 49); CastingAuraOut_00 z 80
                    }

                    if (v[ErgonRules.VA] != 0 && (TickIndex - v[ErgonRules.VA]) * 1000.0 / 60.0 >= 20000 - 1e-6)
                    {
                        ErgonChain(ErgonP3Rules.X23E49); // T6 -> SET CUSTOM ACTION 49 (the body keeps looping f27..30 until then)
                    }

                    // T10 f31 (109122927 custom 0) is never reached (the loop) and 109122927 is not in the dump (미확인 sec-B3 §6-3 1)
                    return;
                default: // E49
                    if (ErFrame(d, 4, e, pe))
                    {
                        StaffCustomE23(3); // T2 f4 (400): staff custom 2 (Rotate_End); Grab_Effect
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonP3ExEnd(); // T0 f12 (2070): Update_Action_Num + judge 109123368 + PROC T7; T5 HP LOSS APPENDAGE OFF
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct(); // no next action -> the waiting action
                    }

                    return;
            }
        }

        // Update_Line: (750 cos(A + 90), -750 sin(A + 90)) and (A - 90); timebomb_line POS (X, Y - 80) FIX RIGHT ARG 3000 500 A 1000
        //  (POS x follows the boss direction, the B2 reading; the line angle itself is not mirrored: 미확인 sec-B3 §6-3 4)
        void TimeLinesE23(int angle)
        {
            var b = ErgonBossPx;
            int dir = ErDir;

            for (int n = 0; n < 2; n++)
            {
                double a = (angle + (n == 0 ? 90 : -90)) * Math.PI / 180;
                float x = (float)(750 * Math.Cos(a)), y = (float)(-750 * Math.Sin(a));
                SpawnErgonTbLine(b.x + dir * x, b.y + y - 80, -1, 3000, 500, angle, 1000);
            }
        }

        // SET CUSTOM ACTION n on the staff 109120196 (cur = n + 1: 1 Casting, 2 Rotate, 3 Rotate_End)
        void StaffCustomE23(int cur)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP3Obj.X23Staff2)
                {
                    ErgonP3StateE23(i, cur);
                }
            }
        }

        // ---------------- EX3 ----------------
        void StepX3E23(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;

            switch (id)
            {
                case ErgonP3Rules.X23A16:
                    if (ErFrame(d, 1, e, pe))
                    {
                        MoveToMarkE23(d, id, 1, 7); // T1 f1: SET DIRECTION TO CHECKUP + INTERPOLATION f1..7 (100 -> 1140) ACCEL ZPOS ZERO
                    }

                    if (ErFrame(d, 13, e, pe))
                    {
                        ErgonSpawn(ErgonP3Obj.X23Staff3, b.x + ErDir * 60, b.y, ErDir); // T4 f13 (2020): staff 109122921 POS 60 0 140
                    }

                    if (ErFrame(d, 35, e, pe))
                    {
                        ErgonChain(ErgonP3Rules.X23E55); // T5 f35 (4220) -> E55
                    }

                    return;
                case ErgonP3Rules.X23E55:
                case ErgonP3Rules.X23E56:
                case ErgonP3Rules.X23E57:
                    {
                        int fChase = id == ErgonP3Rules.X23E56 ? 5 : 3, fPort = id == ErgonP3Rules.X23E56 ? 8 : 6;

                        if (ErFrame(d, fChase, e, pe))
                        {
                            ChaseStartE23();
                        }

                        ChaseStepE23();

                        if (ErFrame(d, fPort, e, pe))
                        {
                            ChaseEndE23(id == ErgonP3Rules.X23E57);
                        }

                        if (id == ErgonP3Rules.X23E55)
                        {
                            for (int f = 11; f <= 13; f++)
                            {
                                if (ErFrame(d, f, e, pe))
                                {
                                    SlashE23(false); // T6 FRAME SET 11 12 13: attackobject 109123564 ARG 350
                                }
                            }

                            if (ErFrame(d, 14, e, pe))
                            {
                                ErgonSpawn(ErgonP3Obj.Detonator, b.x, b.y, 1); // T7 f14 (6480): bullet_manager 109122925
                            }

                            if (ErFrame(d, 21, e, pe))
                            {
                                ErgonChain(ErgonP3Rules.X23E56); // T9 f21 (8500) -> 56
                            }
                        }
                        else if (id == ErgonP3Rules.X23E56)
                        {
                            for (int f = 12; f <= 14; f++)
                            {
                                if (ErFrame(d, f, e, pe))
                                {
                                    SlashE23(false); // T6 FRAME SET 12 13 14: attackobject ARG 350
                                }
                            }

                            for (int f = 17; f <= 19; f++)
                            {
                                if (ErFrame(d, f, e, pe))
                                {
                                    SlashE23(true); // T11 FRAME SET 17 18 19: attackobject_second 109123565 ARG 350 800
                                }
                            }

                            if (ErFrame(d, 18, e, pe))
                            {
                                ErgonSpawn(ErgonP3Obj.Detonator, b.x, b.y, 1); // T8 f18 (6960): bullet_manager 109122925
                            }

                            if (ErFrame(d, 26, e, pe))
                            {
                                ErgonChain(ErgonP3Rules.X23E57); // T10 f26 (8120) -> 57
                            }
                        }
                        else
                        {
                            StepThrustE23(d, e, pe);
                        }

                        return;
                    }
                default: // E58
                    if (ErFrame(d, 1, e, pe))
                    {
                        // T0 f1 (200): SET DIRECTION TO CHECKUP + INTERPOLATION f1..8 (200 -> 840) PARABOLA z 120 (ground track linear, the E20 precedent)
                        int m = ErgonP3Find(ErgonP3Obj.MoveTarget, id);

                        if (m >= 0)
                        {
                            FaceXE23(ErgonObjX(m));
                            ErgonMoveTo(d, 1, 8, new Vector2(ErgonObjX(m), ErgonObjY(m)), 0);
                        }
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        SpawnLastStaffE23(b.x + ErDir * 60, b.y - 120); // T5 f11 (1000): laststaff 109123547 POS 60 -120 0
                    }

                    if (ErFrame(d, 20, e, pe))
                    {
                        ErgonP3ExEnd(); // T4 f20 (3640): Update_Action_Num + judge 109123368 + PROC T7; T8 HP LOSS APPENDAGE OFF
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct();
                    }

                    return;
            }
        }

        // E57 after the teleport: thrustmanager, the dash and its body ATTACK BOX, the bullet manager, the wait for the manager's end
        void StepThrustE23(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;

            if (ErFrame(d, 10, e, pe))
            {
                ErgonSpawn(ErgonP3Obj.X23ThrustMgr, b.x, b.y, ErDir, 5); // T12 f10 (6360): thrustmanager 109122929 POS 0 ARG 5
            }

            if (ErFrame(d, 11, e, pe))
            {
                // T4 f11 (6560): INTERPOLATION f11..12 (-> 6780) OFFSET -750 ACCEL, STOP MOVE UNABLE POS (the walk clamp)
                ErgonMoveTo(d, 11, 12, new Vector2(b.x - ErDir * 750, b.y), 1);
            }

            if (ErFrame(d, 14, e, pe))
            {
                // T5 f14 (6880): INTERPOLATION f14..21 (-> 7400) OFFSET 1450 ACCEL ZPOS ZERO (no STOP MOVE UNABLE POS: not clamped, B3-E23-1)
                MoveFreeE23(b.x + ErDir * 1450, b.y);
            }

            MoveFreeStepE23(d, e);

            if (e >= d.Start[14] && e < d.Start[20])
            {
                // body ATTACK BOX f14..f19 (6880 .. 7240) -16 -50 1 300 100 400, once per target: Attack_Ex_3_Thrust bonus 200; T6 crystal -> stack + 30
                //  (+ HP loss 3 x grade); T13 gauge -10n / -3n (Ex_On); bleeding 100: not built
                foreach (var p in Players)
                {
                    int bit = 1 << (p.Id & 31);

                    if ((v[ErgonRules.VG] & bit) != 0 || !ErgonCanHit(p) || !BodyBoxHitsB(p, -16, -50, 1, 300, 100, 400))
                    {
                        continue;
                    }

                    if (ErgonP3Hurt(-1, p, 200, 30, 3, 10, 3, "ergon3_ex3_thrust"))
                        v[ErgonRules.VG] |= bit;
                }
            }

            if (ErFrame(d, 21, e, pe))
            {
                ErgonSpawn(ErgonP3Obj.Detonator, b.x, b.y, 1); // T7 f21 (7320): bullet_manager 109122925
            }

            if (ErFrame(d, 25, e, pe))
            {
                v[ErgonRules.VFacing] = -ErDir; // T9 f25 (7780): SET DIRECTION REVERSE + T10 ON
                v[ErgonRules.VH] = 1;
            }

            if (v[ErgonRules.VH] == 1 && ErgonP3Find(ErgonP3Obj.X23ThrustMgr) < 0)
            {
                ErgonChain(ErgonP3Rules.X23E58); // T10 (every update): no summoned 109122929 -> SET CUSTOM ACTION 58
            }
        }

        // ---- the chase (E55 T0 / E56 T0 / E57 T0): VA target id + 1, VB / VC Speed_X / Y x100, VD 1 once T2 ran, VE chase start tick ----
        void ChaseStartE23()
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;
            var t = NearestE23(b.x, b.y); // GET TARGET 1 DISTANCE LOW (characters), SAVE TARGET OBJECT 0; Init_Speed

            v[ErgonRules.VA] = t != null ? t.Id + 1 : 0;
            v[ErgonRules.VB] = v[ErgonRules.VC] = v[ErgonRules.VD] = 0;
            v[ErgonRules.VE] = TickIndex; // T1 / T2 ON (NAME HIDE ON, TeleportStart, SET SPEED X 300 in B0 before B1 turns the boss)

            if (t != null)
            {
                FaceXE23(ErgonPx(t.Position).x); // B1 SET DIRECTION TO CHECKUP
            }
        }

        void ChaseStepE23()
        {
            var v = ErgonAiVar;

            if (v[ErgonRules.VE] == 0)
            {
                return;
            }

            double age = (TickIndex - v[ErgonRules.VE]) * 1000.0 / 60.0, prev = PrevB(age);
            var b = ErgonBossPx;
            int dir = ErDir;

            if (ErEvery(age, prev, 600, false) && Math.Round(age / 600) <= 6)
            {
                // T1 CHECK TIME EX 600 REPEAT 6: sword avatar 109122923 POS rr(-100, 100) rr(-50, 50) 0 ARG rs(0, 1)
                int k = ErRr(0, 1);
                ErgonSpawn(ErgonP3Obj.X23Sword, b.x + dir * ErRr(-100, 100), b.y + ErRr(-50, 50), dir, k);
            }

            var t = ErgonP3PlayerById(v[ErgonRules.VA] - 1);

            if (ErEvery(age, prev, 50, false) && t != null)
            {
                // T2 CHECK TIME 50: LOAD TARGET 0 -> Update_Speed (Accel_Base 15) -> SET SPEED X / Y
                var c = ErgonPx(t.Position);
                double a = AngleB(b.x, b.y, c.x, c.y, dir) * Math.PI / 180;
                v[ErgonRules.VB] += (int)Math.Round(15 * Math.Cos(a) * 100);
                v[ErgonRules.VC] += (int)Math.Round(15 * -.5 * Math.Sin(a) * 100);
                v[ErgonRules.VD] = 1;
            }

            float sx = v[ErgonRules.VD] == 0 ? 300 : v[ErgonRules.VB] / 100f, sy = v[ErgonRules.VD] == 0 ? 0 : v[ErgonRules.VC] / 100f;
            var g = ErgonRoomGeo;
            float x = Math.Max(g.MinX, Math.Min(g.MaxX, b.x + dir * sx * FixedStep)), y = Math.Max(g.MinY, Math.Min(g.MaxY, b.y + sy * FixedStep));
            Boss.Position = ErgonAt(x, y);
        }

        // T3 at the teleport frame: TELEPORT to the saved target (0, -1) / E57 MAP x 50 at the target y + SET DIRECTION RIGHT; NAME HIDE OFF,
        //  speed 0, T1 / T2 OFF; SIMPLE WARNING CIRCLE 900 / 700 + RING 1600 / 700 / E57 BOX 1550 x 100 (client)
        void ChaseEndE23(bool thrust)
        {
            var v = ErgonAiVar;
            var t = ErgonP3PlayerById(v[ErgonRules.VA] - 1);
            v[ErgonRules.VE] = 0;

            if (t != null)
            {
                var c = ErgonPx(t.Position);
                Boss.Position = thrust ? ErgonAt(50, c.y) : ErgonAt(c.x, c.y - 1);
            }

            if (thrust)
            {
                v[ErgonRules.VFacing] = 1;
            }
        }

        // FRAME SET: 109123564 ARG 350 / 109123565 ARG 350 800 at the boss (POS 0 0 0); ON SET: crystals at [DISTANCE] <= In (In < d <= Out)
        //  -> stack + 8 + APPEND HIT (Attack_3_Sword bonus 0) + HP loss 1 x grade; T2 gauge -4n / -1n (Ex_On). Three rows = up to three hits
        //  (no IS LAST ATTACKSUCCESS: 미확인 sec-B3 §6-3 10, kept as written)
        void SlashE23(bool ring)
        {
            var b = ErgonBossPx;
            int i = ring ? ErgonSpawn(ErgonP3Obj.X23Slash2, b.x, b.y, ErDir, 350, 800) : ErgonSpawn(ErgonP3Obj.X23Slash, b.x, b.y, ErDir, 350);

            if (i < 0)
            {
                return;
            }

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var c = CrystalB(p);
                int dd = ErgonEngineDistance(c.x - b.x, c.y - b.y);

                if (ring ? dd > 350 && dd <= 800 : dd <= 350)
                {
                    ErgonP3Hurt(i, p, 0, 8, 1, 4, 1, ring ? "ergon3_ex3_ring_cut" : "ergon3_ex3_cut");
                }
            }
        }

        // Staff_Update (RingStaff = rr(1, 3), Shoot = 6 - RingStaff) + staff_manager 109122926 MAP (775, 300) ARG (RingStaff, time, 800, Shoot)
        void StaffManagerE23(int patternMs)
        {
            int ring = ErRr(1, 3), shoot = 6 - ring;
            int unit = 360 / shoot;
            ErgonSpawn(ErgonP3Obj.X23StaffMgr, 775, 300, ErDir, ring, patternMs, 800, shoot, ErRr(0, unit), 360f / ring, unit);
        }

        // ---------------- helpers ----------------
        // SET DIRECTION TO CHECKUP + INTERPOLATION fa..fb to the move target of this action (Attack_ID == the action index)
        void MoveToMarkE23(ErgonRules.Act d, int id, int fa, int fb)
        {
            int m = ErgonP3Find(ErgonP3Obj.MoveTarget, id);

            if (m >= 0)
            {
                FaceXE23(ErgonObjX(m));
                ErgonMoveTo(d, fa, fb, new Vector2(ErgonObjX(m), ErgonObjY(m)), 1);
            }
        }

        void FaceXE23(float x)
        {
            var b = ErgonBossPx;

            if (Math.Abs(x - b.x) > .5f)
            {
                ErgonAiVar[ErgonRules.VFacing] = x > b.x ? 1 : -1;
            }
        }

        // an unclamped ACCEL interpolation (PROJECT RULE B3-E23-1) in VB..VE (x16), VF 1 = on
        void MoveFreeE23(float tx, float ty)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;
            v[ErgonRules.VB] = (int)Math.Round(b.x * 16);
            v[ErgonRules.VC] = (int)Math.Round(b.y * 16);
            v[ErgonRules.VD] = (int)Math.Round(tx * 16);
            v[ErgonRules.VE] = (int)Math.Round(ty * 16);
            v[ErgonRules.VF] = 1;
            v[ErgonRules.VMoveOn] = 0;
        }

        void MoveFreeStepE23(ErgonRules.Act d, double e)
        {
            var v = ErgonAiVar;

            if (v[ErgonRules.VF] != 1)
            {
                return;
            }

            double u = Math.Max(0, Math.Min(1, (e - d.Start[14]) / (d.Start[22] - d.Start[14]))), k = 2 * u - u * u;
            float x = (float)(v[ErgonRules.VB] / 16.0 + (v[ErgonRules.VD] - v[ErgonRules.VB]) / 16.0 * k);
            float y = (float)(v[ErgonRules.VC] / 16.0 + (v[ErgonRules.VE] - v[ErgonRules.VC]) / 16.0 * k);
            Boss.Position = ErgonAt(x, y);

            if (u >= 1)
            {
                v[ErgonRules.VF] = 2;
            }
        }

        // GET TARGET 1 DISTANCE LOW among the characters, [DISTANCE] from (x, y)
        PlayerState NearestE23(float x, float y)
        {
            PlayerState best = null;
            int bd = 0;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var c = ErgonPx(p.Position);
                int dd = ErgonEngineDistance(c.x - x, c.y - y);

                if (best == null || dd < bd)
                {
                    best = p;
                    bd = dd;
                }
            }

            return best;
        }

        // GET TARGET RANDOM 1 among the live rows of a kind
        int RandomRowE23(int kind)
        {
            int n = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return -1;
            }

            int pick = ErRr(0, n - 1), seen = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind && seen++ == pick)
                {
                    return i;
                }
            }

            return -1;
        }

        void ErgonP3StateE23(int i, int cur)
        {
            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cur] = cur;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
        }

        // tests
        public int TestX23Find(int kind) => ErgonP3Find(kind);
    }
}
