#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B2 -- 은자 에르곤 극 3페이즈: normal slots 7-12 and their etc-action chains (Research/ergon-extreme-20261211/p3/
    //  sec-A3b-normals-7-12.md; the dumps p3/dump/boss-acts-annotated.txt and objects-annotated.txt for the frame / trigger details).
    //  State: ErgonP2Var 88-91 (below), the per-act vars VA..VH, rows ErgonP3Obj 260-283. Hits go through ErgonP3Hurt (ErgonP3Common.cs).
    //
    //  Readings of this file (each marked at its use):
    //   - [CHECK TIME] t fires when the elapsed time reaches t (ErEvery, the foundation's reading); a timer a trigger turns on later counts
    //     from that moment (A10 E37 T4, A11 T2: the spec's 미확인 4 reading 4780);
    //   - getAngle(x1, y1, x2, y2, dir) = atan2(-(y2 - y1), (x2 - x1) dir) in degrees, no 0.29 rate (PROJECT RULE); the formula
    //     distance() is plain Euclid (미확인 9 reading); [DISTANCE] / GET TARGET DISTANCE use ErgonEngineDistance (0.29);
    //   - the crystal 109119017 sits at its owner (x, y + 1) with z = the owner's z + half the top of its damage boxes (PROJECT RULE,
    //     ErgonP3Common.cs "half the owner's height"); a crystal hit = the owner's own damage boxes (foundation rule);
    //   - rr(a, b) with a > b (원문 rr(120, 70), rr(A-170, A-190)) draws from b..a (PROJECT RULE: ErRr returns a there);
    //   - an APPEND HIT evaluated "every update" re-hits every sim tick (sec-A3b §0-3; staff 109119290, split staff 109120523);
    //   - a created object's POS x follows its creator's direction; objects with FIX DIRECTION RIGHT move with dir 1 (ENGINE-Q-PASSIVE-TARGET);
    //   - [INTERPOLATION MOVE TARGET] [FRAME] a b runs from Start[a] to Start[b + 1] (ErgonMoveTo / NOTES 189-206), ACCEL = 2u - u^2.
    //  Not built (no mechanism / no data): the Attack_12 bleed (ergon_3.atk 출혈), bullet_boom 감전 / ring_exp 중독 status, the time-bullet
    //  slow of the meteor 109119289 / bullet manager 109120194 (their Slow acts), the boss z lifts (E28 T7 z + 60), display-only
    //  SIMPLE WARNINGs / AREA GENERATOR / FLASH SCREEN (the client draws them from the rows / acts).
    public static partial class ErgonP3Rules
    {
        // ids: A n = 3100 + n, E n = 3200 + n
        public const int Act7_00 = 3107, Act7_01 = 3250, Act7_02 = 3251;
        public const int Act8_00 = 3108, Act8_01 = 3231, Act8_02 = 3232, Act8_03 = 3233, Act8_04 = 3234;
        public const int Act9_00 = 3109, Act9_01 = 3229, Act9_02 = 3230;
        public const int Act10_00 = 3110, Act10_01 = 3237, Act10_02 = 3238;
        public const int Act11_00 = 3111, Act11_01 = 3228;
        public const int Act12_00 = 3112, Act12_01 = 3235, Act12_02 = 3236;

        // Shared by collision and warning paths. Round each independent action to simulation ticks.
        public const int Beam7DelayMs = 420, Beam7Length = 2000, Beam7Width = 150, Beam7Offset = -10;
        public const int Staff8AimMs = 3000, Staff8AvatarDelayMs = 100, Staff8Radius = 50;
        public const int Staff8MinX = -100, Staff8MaxX = 1600, Staff8MinY = -250, Staff8MaxY = 650;
        public const int Slam11WaitMs = 3000, Slam11Radius = 400;
        public const int Dash12TrackMs = 2000, Dash12Depth = 200, SplitStaffRadius = 30;
        static int FrameTickB(int act, int frame) => (Get(act).Start[frame] * 60 + 999) / 1000;
        public static float Staff8BossDelayMs => FrameTickB(Act8_02, 3) * (1000f / 60f);
        public static float Slam11WarningMs => Slam11WaitMs +
            (FrameTickB(Act11_00, 15) - FrameTickB(Act11_00, 12) + FrameTickB(Act11_01, 7)) * (1000f / 60f);
        public static float Dash12WarningMs => Dash12TrackMs + FrameTickB(Act12_02, 4) * (1000f / 60f);
        public static float Dash12EndMs => Dash12TrackMs + FrameTickB(Act12_02, 9) * (1000f / 60f);

        // ErgonP2Var slots of this file (88-99)
        public const int PB7SpeedY = 88;  // A7 o:Attack_7_Speed_Y (px/s) for E50 T4
        public const int PB8Route = 89;   // A8 o:Attack_8_Route (0..2)
        public const int PB8Target = 90;  // A8 o:Attack_8_Target_ID = player id + 1
        public const int PB8Angle = 91;   // A8 o:Attack_8_Angle x 100

        // TARGET CASTING <7::Ergon_phase_3_Casting_7> / _9 (string body 미확인 8): ErgonCastName ids
        public const int CastP3Slot7 = 307, CastP3Slot9 = 309;

        const string NameB = "조화를 이룬 자"; // the slots have no original pattern name (sec-A3b §8): the boss name stays

        // BASE ANI [DELAY]s (boss-acts-annotated.txt). Inner loops (s, e, N) play N + 1 times and are written out; the acts with a huge N
        //  leave by their trigger (A7_00 cast -> E50, E50 laser End -> E51, A9_00 cast -> E29, E37 deer gone -> E38, A11_00 T2 -> E28).
        public static readonly ErgonRules.Act[] ActsNormalB =
        {
            ErgonRules.NewAct(Act7_00, "ergon3_attack_7_00", NameB, "80 120 500 80 60x2 80x12 200 80x4 400 80 100 150 120x4000"), // 31 fr 3590, (27,30,999)
            ErgonRules.NewAct(Act7_01, "ergon3_attack_7_01", NameB, "80x2 600 120x4004"), // 7 fr 1240, (3,6,1000)
            ErgonRules.NewAct(Act7_02, "ergon3_attack_7_02", NameB, "100 500 120x3 500 100x2"), // 1660
            ErgonRules.NewAct(Act8_00, "ergon3_attack_8_00", NameB, "200 80x8 200 80 120 80 300 80x6 200x3 20x2"), // 2740
            ErgonRules.NewAct(Act8_01, "ergon3_attack_8_01", NameB, "144x4", true), // 576 LOOP
            ErgonRules.NewAct(Act8_02, "ergon3_attack_8_02", NameB, "100 80x5 300 100x3"), // 1100
            ErgonRules.NewAct(Act8_03, "ergon3_attack_8_03", NameB, "100x4 25x2"), // 450
            ErgonRules.NewAct(Act8_04, "ergon3_attack_8_04", NameB, "100x2 600 100 200 60x2 1000 300"), // 2520
            ErgonRules.NewAct(Act9_00, "ergon3_attack_9_00", NameB, "400 100x400"), // 5 fr 800, (1,4,99)
            ErgonRules.NewAct(Act9_01, "ergon3_attack_9_01", NameB, "80 500 100 60x3"), // 860
            ErgonRules.NewAct(Act9_02, "ergon3_attack_9_02", NameB, "100 60 100 300 100x2 200 80 120 300 80x3 120 80x2 400 120x3 100 150x64 120x2"), // 4280, (21,28,7) -> 12680
            ErgonRules.NewAct(Act10_00, "ergon3_attack_10_00", NameB, "80x4 500 80x7 300 60"), // 1740
            ErgonRules.NewAct(Act10_01, "ergon3_attack_10_01", NameB, "80x7 120 100x400"), // 12 fr 1080, (8,11,99)
            ErgonRules.NewAct(Act10_02, "ergon3_attack_10_02", NameB, "80x2 3000 80x3 60 80x3 2000 80 200"), // 5980
            ErgonRules.NewAct(Act11_00, "ergon3_attack_11_00", NameB, "80x8 200 80x3 100x2 500 80x2" + RepB(" 100 80", 1001)), // 19 fr 2120, (17,18,1000)
            ErgonRules.NewAct(Act11_01, "ergon3_attack_11_01", NameB, "80x3 200 60x2 80 60x4 100 300 500 80 440 200 80x3"), // 2740
            ErgonRules.NewAct(Act12_00, "ergon3_attack_12_00", NameB, "100 800 80 100x4 80 400 100x2 200 80x3 200 80x4 100"), // 3120
            ErgonRules.NewAct(Act12_01, "ergon3_attack_12_01", NameB, "100x2", true), // 200 LOOP
            ErgonRules.NewAct(Act12_02, "ergon3_attack_12_02", NameB, "800 60 80x2 60 100x2 80x3 1000 100x12"), // 3720
        };

        static string RepB(string s, int n)
        {
            var b = new System.Text.StringBuilder(s.Length * n);

            for (int i = 0; i < n; i++)
            {
                b.Append(s);
            }

            return b.ToString();
        }
    }

    public static partial class ErgonP3Obj
    {
        // rows of slots 7-12 (P = the .obj ARG values x100). Cur = the object's action, Cnt = the tick it started.
        public const int BigLaser = 260;     // 109120193: P0 Laser_Time, P1 Warning_Time, P2 Start_Angle, P3 Start_Distance; Cur 0 Warning / 1 Start / 2 Loop / 3 End
        public const int LaserBullets = 261; // 109120194 attack_7_bulletmanager: P0 Start_Angle, P1 End_Angle, P2 Bullet_Num_Max, P3 start x; Aux = Bullet_Num
        public const int DroneMgr = 262;     // 109123542 attack_7_dronemanager: Aux = drones made (3 per summon)
        public const int Drone = 263;        // 109119031 chase_drone: P0 Target_ID, P1 Angle_Speed, P2 Start_Delay, P3 Pre, P4 Move, P5 Post, P6 X_Pos, P7 Y_Pos,
                                             //  P8 / P9 start x / y, P10 Start_Angle, P11 Time_End (ms after Loop); Cur 0 Start / 1 Loop / 2 Pre / 3 Move / 4 Post / 5 End; Aux = Loop tick
        public const int ChaseLaser = 264;   // 109119032 chase_laser: P0 Target_ID, P1 angle, P2 Angle_Unit_Max, P3 Pre, P4 Move, P5 Post, P6 length; Cur 0 on / 1 Laser_End
        public const int MeteorMgr = 265;    // 109119287 meteor manager: Cur 0 Start / 1 Loop / 2 End; Aux = the 300 ms DELAY tick
        public const int MeteorWarn = 266;   // 109119288 meteor_warning (+ meteor 109119289): P0 Size, P1 Angle; Cur 0 fall / 1 Boom
        public const int Avatar8 = 267;      // 109119292 A8 avatar: P0 Attack_Num, P1 Move_X, P2 Move_Y, P3 Target_Angle, P4 / P5 start; Cur 0 Start / 1 wait / 2 wait_shoot / 3 att_shoot
        public const int Staff8 = 268;       // 109119290 A8 staff: P0 angle
        public const int ExpBullet = 269;    // 109119279 boombullet: P0 Start_Angle, P1 Speed_Base, P2 Bullet_Time, P3 speed now; Cur 0 Loop / 1 End
        public const int Detonator = 270;    // 109119278 attack_11_bulletmanager
        public const int MoveTarget9 = 271;  // 109120188 attack_9_avatar_move_target: P0 Move_Route
        public const int Avatar9 = 272;      // 109120190 A9 avatar: P0 / P1 start, P2 / P3 destination; Cur 0 avatar_00 / 1 avatar_01 / 2 avatar_02; Aux = ring made
        public const int ExpRing = 273;      // 109120189 attack_9_exp_ring: P0 Ring_Time, P1 Size, P2 Destination_X, P3 Destination_Y, P4 Ring_Angle; Cur 0 Start / 1 Loop / 2 Last
        public const int RingBullets = 274;  // 109120191 A9 bullet manager: P0 Target_Distance, P1 Start_Angle; Aux = Bullet_Shot_Num, Aux2 = Bullet_Num; Cur 0 T1 / 1 T2 / 2 T3
        public const int Deer = 275;         // 109120525 attack_10_avatar: P0 X_Speed, P1 Y_Speed_Unit, P2 Y_Speed, P3 Angle, P4 Ring_Size, P5 Term; Cur 0 / 1 Last; Aux = rings
        public const int Spiral = 276;       // 109120526 attack_10_bulletdummy: P0 Start_Angle, P1 Current_Angle, P2 Circle_Radius; Cur 0 / 1 (Init_2); Aux = Point_Num
        public const int StaffStart11 = 277; // 109119030 attack_11_staff_start: P0 Move_X, P1 Move_Y (unread), P2 / P3 start; Aux = traced player id + 1
        public const int Staff11 = 278;      // 109119277 attack_11_staff: P0 Start_Angle, P1 My_Angle_Start, P2 Speed_Base, P3 My_Angle; Cur 0 Rotate / 1 Return / 2 Return_Limit; Aux = drops
        public const int Warn11 = 279;       // 109119276 attack_11_warning_object: P0 Following_Time, P1 Warning_Time; Aux = followed player id + 1
        public const int Staff12 = 280;      // 109120522 attack_12_staff: Cur 0 Rotate / 1 Return; Aux bit 1 = Return f2 done
        public const int StaffWarn12 = 281;  // 109123540 attack_12_staff_warning: P0 Target_ID, P1 Attack_ID, P2 Target_Angle
        public const int SplitStaff = 282;   // 109120523 attack_12_staff_split: P0 Start_Angle, P1 Attack_Num, P2 / P3 destination, P4 / P5 start, P6 speed; Cur 0 Start / 1 Rotate
        public const int HWarn12 = 283;      // 109120524 attack_12_warning: Aux = followed player id + 1, Aux2 = custom 36 sent
        public const int NormalBLast = 299;
    }

    public partial class RaidSimulation
    {
        // ================= boss acts =================
        // the chain step of an act of this file; true = handled (the act's end is handled here too)
        bool ErgonP3NormalBStep(int id, ErgonRules.Act d, double e, double pe)
        {
            switch (id)
            {
                case ErgonP3Rules.Act7_00:
                case ErgonP3Rules.Act7_01:
                case ErgonP3Rules.Act7_02:
                    StepB7(id, d, e, pe);
                    return true;
                case ErgonP3Rules.Act8_00:
                case ErgonP3Rules.Act8_01:
                case ErgonP3Rules.Act8_02:
                case ErgonP3Rules.Act8_03:
                case ErgonP3Rules.Act8_04:
                    StepB8(id, d, e, pe);
                    return true;
                case ErgonP3Rules.Act9_00:
                case ErgonP3Rules.Act9_01:
                case ErgonP3Rules.Act9_02:
                    StepB9(id, d, e, pe);
                    return true;
                case ErgonP3Rules.Act10_00:
                case ErgonP3Rules.Act10_01:
                case ErgonP3Rules.Act10_02:
                    StepB10(id, d, e, pe);
                    return true;
                case ErgonP3Rules.Act11_00:
                case ErgonP3Rules.Act11_01:
                    StepB11(id, d, e, pe);
                    return true;
                case ErgonP3Rules.Act12_00:
                case ErgonP3Rules.Act12_01:
                case ErgonP3Rules.Act12_02:
                    StepB12(id, d, e, pe);
                    return true;
            }

            return false;
        }

        // ON SET ACTION (+ the frame-0 triggers) of an act of this file
        void ErgonP3NormalBEnter(int id)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var b = ErgonBossPx;

            switch (id)
            {
                case ErgonP3Rules.Act7_00:
                    v[ErgonRules.VA] = ErRr(0, 1); // T4 ON SET: o:Attack_7_Route = rs(0, 1)
                    break;
                case ErgonP3Rules.Act8_00:
                    q[ErgonP3Rules.PB8Route] = 0; // ON SET: Attack_8_Route = 0, move target MAP(775, 150) (used at f1)
                    break;
                case ErgonP3Rules.Act8_01:
                    EnterB8Aim();
                    break;
                case ErgonP3Rules.Act8_02:
                    // f0: the avatars with Attack_Num == Route -> custom 2 (att_shoot)
                    ForRowsB(ErgonP3Obj.Avatar8, i =>
                    {
                        if ((int)Math.Round(ErgonObjP(i, 0)) == q[ErgonP3Rules.PB8Route])
                        {
                            StateB(i, 3);
                        }
                    });
                    break;
                case ErgonP3Rules.Act8_04:
                    ErgonKillKind(ErgonP3Obj.Avatar8); // f0: every avatar 109119292 -> DESTROY (AlterEgoCreate_02)
                    break;
                case ErgonP3Rules.Act9_00:
                    // f0 B0: TARGET CASTING 3000 (SCREEN GAUGE 1) -> NEXT BEHAVIOR 1 -> T1 -> custom 29; 3 move targets 109120188 ARG 0 / 1 / 2
                    ErgonCastStart(ErgonP3Rules.CastP3Slot9, 3000);
                    v[ErgonRules.VE] = TickIndex + ErgonMsTicks(3000);
                    ErgonSpawn(ErgonP3Obj.MoveTarget9, ErRr(550, 750), ErRr(400, 650), 1, 0);
                    ErgonSpawn(ErgonP3Obj.MoveTarget9, ErRr(250, 350), ErRr(300, 450), 1, 1);
                    ErgonSpawn(ErgonP3Obj.MoveTarget9, ErRr(950, 1050), ErRr(300, 450), 1, 2);
                    // f0 T2 B3: time-bullet circles 109119280 ARG 10000 100 3000 10000 at MAP (775, -150), (100, 500), (1500, 500)
                    //  (y -150 is outside the walk area: kept as written, 미확인 10)
                    SpawnErgonTbCircle(775, -150, -1, 10000, 100, 3000, 10000);
                    SpawnErgonTbCircle(100, 500, -1, 10000, 100, 3000, 10000);
                    SpawnErgonTbCircle(1500, 500, -1, 10000, 100, 3000, 10000);
                    break;
                case ErgonP3Rules.Act9_01:
                    {
                        int i = ErgonSpawn(ErgonP3Obj.Avatar9, b.x, b.y, ErDir, b.x, b.y, b.x, b.y); // f0: avatar 109120190 POS 0 0 0
                        if (i >= 0) EnterAvatar9B(i, 0);
                    }
                    break;
                case ErgonP3Rules.Act10_00:
                    v[ErgonRules.VA] = ErRr(0, 1); // f0 rs(0, 1): B0 move target MAP(1050, 350) / B1 MAP(350, 350)
                    break;
                case ErgonP3Rules.Act12_02:
                    EnterB12Dash();
                    break;
            }
        }

        // ---------------- slot 7: Attack_7_00 -> E50 Attack_7_01 -> E51 Attack_7_02 ----------------
        void StepB7(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var b = ErgonBossPx;

            if (id == ErgonP3Rules.Act7_00)
            {
                if (ErFrame(d, 4, e, pe))
                {
                    // T0 f4 (780): Route 0 -> Y_Pos 200, Speed_Y 50; Route 1 -> 550, -40. getX() <= 775 -> move target MAP(200, Y) + T5 (f9 RIGHT),
                    //  else MAP(1450, Y) + T6 (f9 LEFT)
                    int y = v[ErgonRules.VA] == 0 ? 200 : 550;
                    q[ErgonP3Rules.PB7SpeedY] = v[ErgonRules.VA] == 0 ? 50 : -40;
                    bool left = b.x <= 775;
                    v[ErgonRules.VB] = left ? 1 : -1;
                    v[ErgonRules.VC] = left ? 200 : 1450;
                    v[ErgonRules.VD] = y;
                }

                if (ErFrame(d, 9, e, pe))
                {
                    v[ErgonRules.VFacing] = v[ErgonRules.VB] < 0 ? -1 : 1; // T5 / T6 f9 SET DIRECTION
                    ErgonMoveTo(d, 9, 16, new Vector2(v[ErgonRules.VC], v[ErgonRules.VD]), 1); // T1 f9: INTERPOLATION f9..16 (1140 -> 1780) ACCEL
                }

                if (ErFrame(d, 19, e, pe))
                {
                    // T7 f19 (2060): moon_0_dummy 109119281 POS 50 -80 0 ARG -120 120 12 400 100 (Pre_Delay 1000, Out_Time 5000 defaults)
                    SpawnErgonFan(b.x + ErDir * 50, b.y - 80, 0, ErDir, -120, 120, 12, 400, 100);
                }

                if (ErFrame(d, 25, e, pe))
                {
                    // T2 f25 (2860): big laser 109120193 POS 120 -120 0 FOLLOWING TARGET 0 1 0 ARG 5000 3000 (+ Start_Angle 10, Start_Distance -180)
                    //  + TARGET CASTING 3000 -> NEXT BEHAVIOR 4 -> T3 -> B5 SET CUSTOM ACTION 50
                    ErgonSpawn(ErgonP3Obj.BigLaser, b.x + ErDir * 120, b.y - 120, ErDir, 5000, 3000, 10, -180);
                    ErgonCastStart(ErgonP3Rules.CastP3Slot7, 3000);
                    v[ErgonRules.VE] = TickIndex + ErgonMsTicks(3000);
                }

                if (v[ErgonRules.VE] != 0 && TickIndex >= v[ErgonRules.VE])
                {
                    ErgonCastCancel(); // the casting ends (미확인 13: the trigger delay after the 3000 ms gauge)
                    ErgonChain(ErgonP3Rules.Act7_01);
                }

                return; // the body loops f27..f30 (inner loop 999) until the cast ends
            }

            if (id == ErgonP3Rules.Act7_01)
            {
                if (ErFrame(d, 1, e, pe))
                {
                    v[ErgonRules.VA] = 1; // T1 f1: T2 (laser IS ETC ACTION 2) and T5 (no laser) on
                }

                if (ErFrame(d, 3, e, pe))
                {
                    ErgonSpawn(ErgonP3Obj.DroneMgr, b.x, b.y, ErDir); // T3 f3 LIMIT 1 (760): drone manager 109123542 POS 0 0 0
                    v[ErgonRules.VB] = TickIndex; // + T4 on: CHECK TIME 100 SET SPEED Y = o:Attack_7_Speed_Y
                }

                if (v[ErgonRules.VA] != 0)
                {
                    int laser = ErgonP3Find(ErgonP3Obj.BigLaser);

                    if (laser < 0 || ErgonObjField(laser, ErgonObjRules.Cur) == 3)
                    {
                        ErgonChain(ErgonP3Rules.Act7_02); // B2: SET SPEED Y 0 -> E51
                        return;
                    }
                }

                if (v[ErgonRules.VB] != 0 && TickIndex - v[ErgonRules.VB] >= ErgonMsTicks(100))
                {
                    // the boss slides along map y at Attack_7_Speed_Y px/s (50 down / -40 up); the walk area clamps it (PROJECT RULE)
                    var g = ErgonRoomGeo;
                    float ny = Math.Max(g.MinY, Math.Min(g.MaxY, b.y + q[ErgonP3Rules.PB7SpeedY] * FixedStep));
                    Boss.Position = ErgonAt(b.x, ny);
                }

                return;
            }

            if (e >= d.TotalMs)
            {
                EndErgonAct(); // E51: no trigger -> [waiting action]
            }
        }

        // ---------------- slot 8: Attack_8_00 -> E31 -> E32 -> E33 (x 2) -> E34 ----------------
        void StepB8(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var b = ErgonBossPx;

            switch (id)
            {
                case ErgonP3Rules.Act8_00:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonMoveTo(d, 1, 8, new Vector2(775, 150), 1); // T1 f1: INTERPOLATION f1..8 (200 -> 840) ACCEL to MAP(775, 150)
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        // f14 (1620): meteor manager 109119287 MAP(775, -250), avatar manager 109119293 POS 0 0 0
                        ErgonSpawn(ErgonP3Obj.MeteorMgr, 775, -250, 1);
                        SpawnAvatars8B(b.x, b.y);
                    }

                    if (ErFrame(d, 24, e, pe))
                    {
                        ErgonChain(ErgonP3Rules.Act8_01); // f24 (2720) -> E31
                    }

                    return;
                case ErgonP3Rules.Act8_01:
                    if (pe < 2000 && e >= 2000)
                    {
                        AimB8(); // T3 CHECK TIME 2000: the angle is read once more, then stays
                    }

                    if (!AnyCrystalB())
                    {
                        ErgonChain(ErgonP3Rules.Act8_04); // T5 CHECK TIME 100: no living player -> E34
                        return;
                    }

                    if (e >= ErgonP3Rules.Staff8AimMs)
                    {
                        ErgonChain(ErgonP3Rules.Act8_02); // T1 CHECK TIME 3000 -> E32
                    }

                    return;
                case ErgonP3Rules.Act8_02:
                    if (ErFrame(d, 3, e, pe))
                    {
                        // f3 (260): Route += 1, SHAKING 3 200, staff 109119290 POS 0 -80 0 ARG Attack_8_Angle FIX RIGHT
                        q[ErgonP3Rules.PB8Route]++;
                        ErgonSpawn(ErgonP3Obj.Staff8, b.x, b.y - 80, 1, q[ErgonP3Rules.PB8Angle] / 100f);
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonChain(ErgonP3Rules.Act8_03); // f9 (1000) -> E33
                    }

                    return;
                case ErgonP3Rules.Act8_03:
                    if (ErFrame(d, 5, e, pe))
                    {
                        ErgonChain(q[ErgonP3Rules.PB8Route] < 2 ? ErgonP3Rules.Act8_01 : ErgonP3Rules.Act8_04); // f5 (425): Route < Route_Max 2
                    }

                    return;
                default: // E34
                    if (ErFrame(d, 5, e, pe))
                    {
                        // f5 (1100): detonator 109119278, meteor manager -> action 1 (End)
                        ErgonSpawn(ErgonP3Obj.Detonator, b.x, b.y, 1);
                        ForRowsB(ErgonP3Obj.MeteorMgr, i =>
                        {
                            if (ErgonObjField(i, ErgonObjRules.Cur) != 2)
                            {
                                StateB(i, 2);
                            }
                        });
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct();
                    }

                    return;
            }
        }

        // E31 ON SET: a random crystal -> Attack_8_Target_ID / Attack_8_Angle (from the boss (x, y - 80)), the avatars of this route -> wait_shoot
        void EnterB8Aim()
        {
            var q = ErgonP2Var;
            var t = RandomCrystalB();
            q[ErgonP3Rules.PB8Target] = t != null ? t.Id + 1 : 0;
            AimB8();

            ForRowsB(ErgonP3Obj.Avatar8, i =>
            {
                if ((int)Math.Round(ErgonObjP(i, 0)) == q[ErgonP3Rules.PB8Route])
                {
                    StateB(i, 2);
                    AimAvatar8B(i);
                }
            });
        }

        void AimB8()
        {
            var q = ErgonP2Var;
            var t = ErgonP3PlayerById(q[ErgonP3Rules.PB8Target] - 1);

            if (t == null)
            {
                return;
            }

            var b = ErgonBossPx;
            var c = CrystalB(t);
            float a = AngleB(b.x, b.y - 80, c.x, c.y, 1); // getAngle(o:getX(), o:getY() - 80, t:getX(), t:getY(), 1)
            q[ErgonP3Rules.PB8Angle] = (int)Math.Round(a * 100);
            ErgonAiVar[ErgonRules.VFacing] = Math.Abs(a) >= 90 ? -1 : 1; // T2: abs(angle) >= 90 -> LEFT, else RIGHT
        }

        // avatar manager 109119293: rs(0, 1) -> 4 avatars 109119292 ARG (Attack_Num, Move_X, Move_Y)
        void SpawnAvatars8B(float x, float y)
        {
            int r = ErRr(0, 1);
            int[] mx = { 50, 450, 1150, 1550 }, my = { 200, 600, 600, 200 };

            for (int k = 0; k < 4; k++)
            {
                int num = (k & 1) == 0 ? (r == 0 ? 1 : 0) : (r == 0 ? 0 : 1); // B0: 1 0 1 0, B1: 0 1 0 1
                ErgonSpawn(ErgonP3Obj.Avatar8, x, y, ErDir, num, mx[k], my[k], 0, x, y);
            }
        }

        // ---------------- slot 9: Attack_9_00 (cast 3000) -> E29 -> E30 ----------------
        void StepB9(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;

            switch (id)
            {
                case ErgonP3Rules.Act9_00:
                    if (v[ErgonRules.VE] != 0 && TickIndex >= v[ErgonRules.VE])
                    {
                        ErgonCastCancel();
                        ErgonChain(ErgonP3Rules.Act9_01); // casting end -> B1 -> T1 -> B2 SET CUSTOM ACTION 29
                    }

                    return;
                case ErgonP3Rules.Act9_01:
                    if (ErFrame(d, 5, e, pe))
                    {
                        ErgonChain(ErgonP3Rules.Act9_02); // f5 (800) -> E30
                    }

                    return;
                default: // E30
                    if (ErFrame(d, 1, e, pe))
                    {
                        // ON SET move target 109119013 MAP(775, 350); T1 f1: SET DIRECTION TO CHECKUP + INTERPOLATION f1..5 (100 -> 760) ACCEL
                        if (Math.Abs(775 - b.x) > .5f)
                        {
                            v[ErgonRules.VFacing] = 775 > b.x ? 1 : -1;
                        }

                        ErgonMoveTo(d, 1, 5, new Vector2(775, 350), 1);
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        // T4 f10 (1460): every summoned time-bullet circle 109119280 -> bullet manager 109120191 FOLLOWING TARGET
                        int dir = ErDir;

                        // its ON SET: Target_Distance = the nearest circle's Circle_Scale, Start_Angle = rr(0, Angle_Unit 45)
                        ForRowsB(ErgonP3Obj.TbCircle, i => ErgonSpawn(ErgonP3Obj.RingBullets, ErgonObjX(i), ErgonObjY(i), dir, ErgonObjP(i, 1), ErRr(0, 45)));
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct();
                    }

                    return;
            }
        }

        // ---------------- slot 10: Attack_10_00 -> E37 (deer) -> E38 ----------------
        void StepB10(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;

            switch (id)
            {
                case ErgonP3Rules.Act10_00:
                    if (ErFrame(d, 2, e, pe))
                    {
                        // T1 f2: SET DIRECTION TO CHECKUP + INTERPOLATION f2..6 (160 -> 980) ACCEL to the move target
                        var to = v[ErgonRules.VA] == 0 ? new Vector2(1050, 350) : new Vector2(350, 350);

                        if (Math.Abs(to.x - b.x) > .5f)
                        {
                            v[ErgonRules.VFacing] = to.x > b.x ? 1 : -1;
                        }

                        ErgonMoveTo(d, 2, 6, to, 1);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        v[ErgonRules.VFacing] = b.x >= 775 ? -1 : 1; // T2 f11: x >= 775 -> LEFT, < 775 -> RIGHT
                    }

                    if (ErFrame(d, 13, e, pe))
                    {
                        ErgonChain(ErgonP3Rules.Act10_01); // T3 f13 (1680) -> E37
                    }

                    return;
                case ErgonP3Rules.Act10_01:
                    if (ErFrame(d, 2, e, pe))
                    {
                        // T0 f2 (160): x >= 775 -> LEFT else RIGHT; deer 109120525 POS 0 -100 0 ARG 450 rr(-10, 15); T1 on
                        v[ErgonRules.VFacing] = b.x >= 775 ? -1 : 1;
                        ErgonSpawn(ErgonP3Obj.Deer, b.x, b.y - 100, ErDir, 450, ErRr(-10, 15), 0, 0, 1.5f, 0);
                        v[ErgonRules.VA] = TickIndex;
                    }

                    if (ErFrame(d, 7, e, pe))
                    {
                        v[ErgonRules.VB] = TickIndex; // T2 f7 (560): T3 (1000, Casting_Pre_00) and T4 (2000) on
                    }

                    if (v[ErgonRules.VB] != 0 && TickIndex - v[ErgonRules.VB] == ErgonMsTicks(2000))
                    {
                        // T4 CHECK TIME 2000: x <= 775 -> timebomb_line 109119282 MAP(1263, 350), else MAP(288, 350); ARG 7000 300 90 2000
                        float lx = b.x <= 775 ? 1263 : 288;
                        SpawnErgonTbLine(lx, 350, -1, 7000, 300, 90, 2000);
                    }

                    if (v[ErgonRules.VA] != 0)
                    {
                        double since = (TickIndex - v[ErgonRules.VA]) * 1000.0 / 60.0;

                        // T1 CHECK TIME 100 (from f2): no summoned 109120525 -> E38
                        if (ErEvery(since, PrevB(since), 100, false) && ErgonP3Find(ErgonP3Obj.Deer) < 0)
                        {
                            ErgonChain(ErgonP3Rules.Act10_02);
                        }
                    }

                    return;
                default: // E38
                    if (ErFrame(d, 7, e, pe))
                    {
                        // T0 f7 (3460): bullet dummy 109120526 POS 0 -80 0; its Init: Start_Angle = Current_Angle = rr(-100, -90), Circle_Radius 30
                        int sa = ErRr(-100, -90);
                        ErgonSpawn(ErgonP3Obj.Spiral, b.x, b.y - 80, ErDir, sa, sa, 30);
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct();
                    }

                    return;
            }
        }

        // ---------------- slot 11: Attack_11_00 -> E28 Attack_11_01 ----------------
        void StepB11(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;

            if (id == ErgonP3Rules.Act11_00)
            {
                if (ErFrame(d, 6, e, pe))
                {
                    var t = RandomCrystalB(); // T4 f6 (480): face one random character

                    if (t != null && Math.Abs(ErgonPx(t.Position).x - b.x) > .5f)
                    {
                        v[ErgonRules.VFacing] = ErgonPx(t.Position).x > b.x ? 1 : -1;
                    }
                }

                if (ErFrame(d, 10, e, pe))
                {
                    // T0 f10 (920): staff start 109119030 POS 100 -100 0 ARG 300 200
                    ErgonSpawn(ErgonP3Obj.StaffStart11, b.x + ErDir * 100, b.y - 100, ErDir, 300, 200, b.x + ErDir * 100, b.y - 100);
                }

                if (ErFrame(d, 12, e, pe))
                {
                    // T3 f12 (1080): one random character -> warning 109119276 POS 0 0 MAP 0, FOLLOWING TARGET 1 1 0, ARG 3000 4000
                    var t = RandomCrystalB();

                    if (t != null)
                    {
                        var c = ErgonPx(t.Position);
                        int i = ErgonSpawn(ErgonP3Obj.Warn11, c.x, c.y, 1, 3000, ErgonP3Rules.Slam11WarningMs);

                        if (i >= 0)
                        {
                            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = t.Id + 1;
                        }
                    }
                }

                if (ErFrame(d, 15, e, pe))
                {
                    v[ErgonRules.VA] = TickIndex; // T1 f15 (1780): T2 on
                }

                // T2 CHECK TIME 3000 -> SET CUSTOM ACTION 28 (counted from T1 turning it on: 1780 + 3000 = 4780, 미확인 4 reading)
                if (v[ErgonRules.VA] != 0 && TickIndex - v[ErgonRules.VA] >= ErgonMsTicks(ErgonP3Rules.Slam11WaitMs))
                {
                    ErgonChain(ErgonP3Rules.Act11_01);
                }

                return;
            }

            // E28
            if (ErFrame(d, 2, e, pe))
            {
                // T0 f2 (160): SET DIRECTION TO the warning + TRACE INTERPOLATION f2..4 (160 -> 500) ACCEL; T4 f2: every staff 109119277 -> Return
                int w = ErgonP3Find(ErgonP3Obj.Warn11);

                if (w >= 0)
                {
                    float wx = ErgonObjX(w), wy = ErgonObjY(w);

                    if (Math.Abs(wx - b.x) > .5f)
                    {
                        v[ErgonRules.VFacing] = wx > b.x ? 1 : -1;
                    }

                    ErgonMoveTo(d, 2, 4, new Vector2(wx, wy), 1);
                }

                ForRowsB(ErgonP3Obj.Staff11, i =>
                {
                    if (ErgonObjField(i, ErgonObjRules.Cur) == 0)
                    {
                        StateB(i, 1);
                    }
                });
            }

            if (ErFrame(d, 7, e, pe) || ErFrame(d, 8, e, pe) || ErFrame(d, 9, e, pe))
            {
                // T2 FRAME SET 7 8 9: ALL ENEMY [DISTANCE] <= 400, IS DAMAGE ENABLE -> APPEND HIT (Attack_11 bonus 30); T9 success: stack +10, HP loss 1
                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p))
                    {
                        continue;
                    }

                    var c = ErgonPx(p.Position);

                    if (ErgonEngineDistance(c.x - b.x, c.y - b.y) <= ErgonP3Rules.Slam11Radius)
                    {
                        ErgonP3Hurt(-1, p, 30, 10, 1, 0, 0, "ergon3_attack_11", false);
                    }
                }
            }

            if (ErFrame(d, 8, e, pe))
            {
                ErgonSpawn(ErgonP3Obj.Detonator, b.x, b.y, 1); // T5 f8 (700): detonator 109119278
            }

            if (e >= d.TotalMs)
            {
                EndErgonAct();
            }
        }

        // ---------------- slot 12: Attack_12_00 -> E35 (wait) -> E36 Attack_12_02 ----------------
        void StepB12(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var b = ErgonBossPx;

            switch (id)
            {
                case ErgonP3Rules.Act12_00:
                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonSpawn(ErgonP3Obj.Staff12, b.x + ErDir * 80, b.y - 100, ErDir); // T0 f4 (1080): staff 109120522 POS 80 -100 0
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ForRowsB(ErgonP3Obj.Staff12, i =>
                        {
                            if (ErgonObjField(i, ErgonObjRules.Cur) == 0)
                            {
                                StateB(i, 1); // T1 f9 (1860): staff -> action 0 (Return)
                            }
                        });
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        // T2 f15 (2500): one random character -> warning 109120524 POS MAP 775, (character y), MAP 0, FOLLOWING TARGET 0 1 0
                        var t = RandomCrystalB();

                        if (t != null)
                        {
                            int i = ErgonSpawn(ErgonP3Obj.HWarn12, 775, ErgonPx(t.Position).y, 1);

                            if (i >= 0)
                            {
                                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = t.Id + 1;
                            }
                        }
                    }

                    if (ErFrame(d, 16, e, pe))
                    {
                        // T3 f16 (2700): INTERPOLATION f16..19 (-> 3020) OFFSET -100 0 0 ACCEL USE MY DIRECTION BASE: 100 px back
                        ErgonMoveTo(d, 16, 19, new Vector2(b.x - ErDir * 100, b.y), 1);
                    }

                    if (ErFrame(d, 20, e, pe))
                    {
                        ErgonChain(ErgonP3Rules.Act12_01); // T4 f20 (3020) -> E35
                    }

                    return;
                case ErgonP3Rules.Act12_01:
                    return; // E35: no trigger; warning 109120524 T1 (its 2000 ms) sets custom 36
                default: // E36
                    if (ErFrame(d, 4, e, pe))
                    {
                        // T5 f4 (1020): INTERPOLATION f4..8 (1020 -> 1440) OFFSET 1250 0 0 ACCEL USE MY DIRECTION BASE
                        ErgonMoveTo(d, 4, 8, new Vector2(b.x + ErDir * 1250, b.y), 1);
                    }

                    if (e >= d.Start[4] && e < d.Start[9])
                    {
                        // body ATTACK BOX f4..f8 (-16, -100, 1, 300, 200, 400), once per target (Attack_12: bonus 200; T7 success: stack +30, HP loss 3)
                        foreach (var p in Players)
                        {
                            int bit = 1 << (p.Id & 31);

                            if ((v[ErgonRules.VA] & bit) != 0 || !ErgonCanHit(p) || !BodyBoxHitsB(p, -16, -ErgonP3Rules.Dash12Depth * .5f, 1, 300, ErgonP3Rules.Dash12Depth, 400))
                            {
                                continue;
                            }

                            if (ErgonP3Hurt(-1, p, 200, 30, 3, 0, 0, "ergon3_attack_12"))
                                v[ErgonRules.VA] |= bit;
                        }
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonSpawn(ErgonP3Obj.Detonator, b.x, b.y, 1); // T6 f9 (1440): detonator 109119278
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct();
                    }

                    return;
            }
        }

        // E36 f0: the warning 109120524 -> boss getX() <= 775: RIGHT + INTERPOLATION f0..2 (0 -> 940) OFFSET -775 from the warning, else LEFT + 775
        void EnterB12Dash()
        {
            var v = ErgonAiVar;
            var d = ErgonP3Rules.Get(ErgonP3Rules.Act12_02);
            var b = ErgonBossPx;
            int w = ErgonP3Find(ErgonP3Obj.HWarn12);
            v[ErgonRules.VA] = 0;

            if (w < 0)
            {
                return;
            }

            bool right = b.x <= 775;
            v[ErgonRules.VFacing] = right ? 1 : -1;
            ErgonMoveTo(d, 0, 2, new Vector2(ErgonObjX(w) + (right ? -775 : 775), ErgonObjY(w)), 1);
        }

        // ================= object rows (kinds 260-299): 1 keep, 0 kill, -1 not mine =================
        int ErgonP3NormalBObjStep(int i, int k)
        {
            if (k < ErgonP3Obj.BigLaser || k > ErgonP3Obj.NormalBLast)
            {
                return -1;
            }

            // the age in double ms (ErgonObjMs is float: its age - 1000.0 / 60 on the second tick is a hair below 0 and re-fires IMMEDIATE timers)
            double age = (TickIndex - ErgonObjField(i, ErgonObjRules.Born)) * 1000.0 / 60.0, prev = PrevB(age);
            bool keep;

            switch (k)
            {
                case ErgonP3Obj.BigLaser: keep = StepBigLaserB(i); break;
                case ErgonP3Obj.LaserBullets: keep = StepLaserBulletsB(i, age, prev); break;
                case ErgonP3Obj.DroneMgr: keep = StepDroneMgrB(i, age, prev); break;
                case ErgonP3Obj.Drone: keep = StepDroneB(i, age, prev); break;
                case ErgonP3Obj.ChaseLaser: keep = StepChaseLaserB(i, age, prev); break;
                case ErgonP3Obj.MeteorMgr: keep = StepMeteorMgrB(i, age); break;
                case ErgonP3Obj.MeteorWarn: keep = StepMeteorB(i, age); break;
                case ErgonP3Obj.Avatar8: keep = StepAvatar8B(i, age); break;
                case ErgonP3Obj.Staff8: keep = StepStaff8B(i, age, prev); break;
                case ErgonP3Obj.ExpBullet: keep = StepExpBulletB(i, age, prev); break;
                case ErgonP3Obj.Detonator: keep = StepDetonatorB(age, prev); break;
                case ErgonP3Obj.MoveTarget9: keep = age < 30000; break; // [time limite] 30000
                case ErgonP3Obj.Avatar9: keep = StepAvatar9B(i); break;
                case ErgonP3Obj.ExpRing: keep = StepExpRingB(i); break;
                case ErgonP3Obj.RingBullets: keep = StepRingBulletsB(i, age, prev); break;
                case ErgonP3Obj.Deer: keep = StepDeerB(i, age, prev); break;
                case ErgonP3Obj.Spiral: keep = StepSpiralB(i, age, prev); break;
                case ErgonP3Obj.StaffStart11: keep = StepStaffStartB(i, age); break;
                case ErgonP3Obj.Staff11: keep = StepStaff11B(i, age, prev); break;
                case ErgonP3Obj.Warn11: keep = StepWarn11B(i, age); break;
                case ErgonP3Obj.Staff12: keep = StepStaff12B(i); break;
                case ErgonP3Obj.StaffWarn12: keep = StepStaffWarn12B(i, age); break;
                case ErgonP3Obj.SplitStaff: keep = StepSplitStaffB(i, age); break;
                case ErgonP3Obj.HWarn12: keep = StepHWarn12B(i, age); break;
                default: keep = false; break;
            }

            return keep ? 1 : 0;
        }

        // ---- 109120193 big laser: Warning (Warning_Time) -> Start (BigLaserStart_00 f8 420, f9 1740) -> Loop (Laser_Time) -> End (f5 1200 DESTROY) ----
        bool StepBigLaserB(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];
            double ph = PhaseB(i), pph = PrevB(ph);
            float x = ErgonObjX(i);

            if (Boss.Hp > 0)
            {
                ErgonSetRowPos(i, x, ErgonBossPx.y - 120); // FOLLOWING TARGET 0 1 0: y follows the boss (POS 120 -120 0)
            }

            float y = ErgonObjY(i);

            switch (cur)
            {
                case 0:
                    if (ph >= ErgonObjP(i, 1))
                    {
                        StateB(i, 1); // Warning_Time -> Start (etc 0)
                    }

                    return true;
                case 1:
                    if (ph >= ErgonP3Rules.Beam7DelayMs && pph < ErgonP3Rules.Beam7DelayMs)
                    {
                        // Start f8: Start_Angle = rr(-30, 0), T2 / T3 on, bullet manager 109120194 POS Start_Distance 0 0 ARG (SA, 1080 + SA, 20)
                        ErgonSetP(i, 2, ErRr(-30, 0));
                        SpawnLaserBulletsB(i, x, y, dir);
                    }

                    if (ph >= ErgonP3Rules.Beam7DelayMs && ErEvery(ph - ErgonP3Rules.Beam7DelayMs, pph - ErgonP3Rules.Beam7DelayMs, 200, true))
                    {
                        BigLaserHitB(i, x, y, dir); // T2 CHECK TIME EX 200 IMMEDIATE
                    }

                    if (ph >= 1740)
                    {
                        StateB(i, 2); // f9 -> Loop (etc 1); its ON SET timers start now (the IMMEDIATE one fires this update)
                        ErgonObj[b + ErgonObjRules.Aux] = 0;
                        BigLaserLoopB(i, b, 0, -1000.0 / 60.0, x, y, dir);
                    }

                    return true;
                case 2:
                    BigLaserLoopB(i, b, ph, pph, x, y, dir);
                    return true;
                default:
                    return ph < 1200; // BigLaserEnd_00 f5 DESTROY
            }
        }

        void BigLaserLoopB(int i, int b, double ph, double pph, float x, float y, int dir)
        {
            if (ph >= ErgonObjP(i, 0))
            {
                StateB(i, 3); // CHECK TIME Laser_Time -> End (etc 2)
                return;
            }

            if (ErEvery(ph, pph, 200, false))
            {
                BigLaserHitB(i, x, y, dir); // CHECK TIME EX 200
            }

            // CHECK TIME EX 1200 REPEAT 2 IMMEDIATE: Start_Angle += 20, Start_Distance += 60, a new bullet manager
            if (ErgonObj[b + ErgonObjRules.Aux] < 2 && ErEvery(ph, pph, 1200, true))
            {
                ErgonObj[b + ErgonObjRules.Aux]++;
                ErgonSetP(i, 2, ErgonObjP(i, 2) + 20);
                ErgonSetP(i, 3, ErgonObjP(i, 3) + 60);
                SpawnLaserBulletsB(i, x, y, dir);
            }
        }

        void SpawnLaserBulletsB(int i, float x, float y, int dir)
        {
            float sa = ErgonObjP(i, 2), sd = ErgonObjP(i, 3);
            float mx = x + dir * sd;
            ErgonSpawn(ErgonP3Obj.LaserBullets, mx, y, dir, sa, 1080 + sa, 20, mx);
        }

        // RECT Width 2000 x Height 150, ANGLE 0, POS OFFSET -10 0 on the crystals: stack +20 + APPEND HIT (biglaser.atk 50), HP loss 2
        void BigLaserHitB(int i, float x, float y, int dir)
        {
            foreach (var p in Players)
            {
                if (ErgonCanHit(p) && CrystalInRect(p, x, y, 0, dir, ErgonP3Rules.Beam7Length, ErgonP3Rules.Beam7Width, ErgonP3Rules.Beam7Offset))
                {
                    ErgonP3Hurt(i, p, 50, 20, 2, 0, 0, "ergon3_biglaser", false);
                }
            }
        }

        // ---- 109120194: forward 1500 px over 100 x Max ms (UNIFORM, my direction); CHECK TIME 100: line_boom while Bullet_Num <= Max ----
        bool StepLaserBulletsB(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];
            float max = ErgonObjP(i, 2), x0 = ErgonObjP(i, 3);
            double span = 100 * max;
            ErgonSetRowPos(i, x0 + dir * 1500f * (float)Math.Min(1, age / span), ErgonObjY(i));

            if (!ErEvery(age, prev, 100, false))
            {
                return true;
            }

            int n = ErgonObj[b + ErgonObjRules.Aux];

            if (n > max)
            {
                return false; // Bullet_Num > Max -> DESTROY (21 line booms: 0..20 compared)
            }

            n = ++ErgonObj[b + ErgonObjRules.Aux];
            float sa = ErgonObjP(i, 0), interval = (ErgonObjP(i, 1) - sa) / max;
            float angle = interval * n + sa, plus = interval * n; // Angle = Angle_Interval x n + Start_Angle; Plus_Angle += Angle_Interval
            double pr = plus * Math.PI / 180;
            float k = 1f - (float)Math.Abs(Math.Cos(pr));
            float speed = 200 + 150 * k, dist = 40 + 40 * k;
            float cx = dist * (float)Math.Cos(pr), cy = -dist * (float)Math.Sin(pr);
            SpawnErgonLineBoom(ErgonObjX(i) + dir * cx, ErgonObjY(i) + cy, 0, dir, angle, speed, 500); // LEVEL -1, ARG (Angle, Speed, 500)
            return true;
        }

        // ---- 109123542: CHECK TIME EX 2000 REPEAT 3 IMMEDIATE: a random crystal, Base_Angle rr(0, 119), 3 chase drones; 10000 DESTROY ----
        bool StepDroneMgrB(int i, double age, double prev)
        {
            if (age >= 10000)
            {
                return false;
            }

            int b = i * ErgonObjRules.Stride;

            if (ErgonObj[b + ErgonObjRules.Aux] < 9 && ErEvery(age, prev, 2000, true))
            {
                var t = RandomCrystalB();

                if (t != null)
                {
                    var c = CrystalB(t);
                    int ba = ErRr(0, 119);

                    for (int k = 0; k < 3; k++)
                    {
                        double a = (ba + 120 * k) * Math.PI / 180;
                        // ARG (Target_ID, Angle_Speed 0, Start_Delay 1500, Pre 0, Move 2000, Post 0, 300 cos, -300 sin, Use_Map_Pos 0, Use_Wait 0)
                        ErgonSpawn(ErgonP3Obj.Drone, c.x, c.y, 1, t.Id, 0, 1500, 0, 2000, 0, 300 * (float)Math.Cos(a), -300 * (float)Math.Sin(a), c.x, c.y);
                    }
                }

                ErgonObj[b + ErgonObjRules.Aux] += 3;
            }

            return true;
        }

        // ---- 109119031 chase drone (A7 values): Start 1220 (f0..1 INTERP OFFSET (X_Pos, Y_Pos) ACCEL, f4 1160 -> Loop) -> Start_Delay -> laser
        //       -> Pre + 500 -> Move -> Post -> End (f7 1200 DESTROY); [time limit] 20000 ----
        bool StepDroneB(int i, double age, double prev)
        {
            if (age >= 20000)
            {
                return false;
            }

            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = PhaseB(i);

            if (cur == 0)
            {
                double u = AccelB(age / 560); // INTERPOLATION FRAME 0 1 = Start[0]..Start[2] (0 -> 560)
                ErgonSetRowPos(i, ErgonObjP(i, 8) + ErgonObjP(i, 6) * (float)u, ErgonObjP(i, 9) + ErgonObjP(i, 7) * (float)u);

                if (age >= 1160)
                {
                    // Loop T0 LIMIT 1: the crystal Target_ID -> Time_End = now + Start_Delay, Start_Angle = getAngle(o.x, o.y, t.x, t.y - t.z, 1) + rs(-0, 0)
                    var t = ErgonP3PlayerById((int)Math.Round(ErgonObjP(i, 0)));

                    if (t == null || !ErgonCanHit(t))
                    {
                        StateB(i, 5);
                        return true;
                    }

                    var c = CrystalB(t);
                    ErgonSetP(i, 10, AngleB(ErgonObjX(i), ErgonObjY(i), c.x, c.y - CrystalZB(t), 1));
                    ErgonSetP(i, 11, ErgonObjP(i, 2));
                    StateB(i, 1);
                    ErgonObj[b + ErgonObjRules.Aux] = TickIndex;
                }

                return true;
            }

            if (cur == 5)
            {
                return ph < 1200; // ChaseDrone_End f7 DESTROY
            }

            double loop = (TickIndex - ErgonObj[b + ErgonObjRules.Aux]) * 1000.0 / 60.0, lp = PrevB(loop);
            float end = ErgonObjP(i, 11);

            if (ErEvery(loop, lp, 1000, false) && !AnyCrystalB())
            {
                StateB(i, 5); // T8 1000: no 109119017 -> End
                return true;
            }

            switch (cur)
            {
                case 1:
                    if (ErEvery(loop, lp, 25, false) && loop >= end)
                    {
                        // T1 CHECK TIME 25: Pre_Init (Time_End + Pre_Time + 500) -> T2: chase laser 109119032 POS 0 1 0 FOLLOWING 1 1 1
                        //  ARG (Target_ID, Start_Angle, Angle_Speed, Pre_Time, Move_Time, Post_Time), SHAKING 1 100
                        ErgonSetP(i, 11, (float)loop + ErgonObjP(i, 3) + 500);
                        ErgonSpawn(ErgonP3Obj.ChaseLaser, ErgonObjX(i), ErgonObjY(i) + 1, 1, ErgonObjP(i, 0), ErgonObjP(i, 10), ErgonObjP(i, 1),
                            ErgonObjP(i, 3), ErgonObjP(i, 4), ErgonObjP(i, 5), 2000);
                        StateB(i, 2);
                    }

                    return true;
                case 2:
                case 3:
                case 4:
                    if (ErEvery(loop, lp, 50, false) && loop >= end)
                    {
                        // T3 Pre + 500 -> Move_Init (Move_Time), T4 Move -> Post_Init (Post_Time), T5 Post -> End (etc 1)
                        float next = cur == 2 ? ErgonObjP(i, 4) : ErgonObjP(i, 5);
                        ErgonSetP(i, 11, (float)loop + next);
                        StateB(i, cur == 4 ? 5 : cur + 1);
                    }

                    return true;
            }

            return true;
        }

        // ---- 109119032 chase laser: Pre -> Move -> Post (CHECK TIME EX 50 hits, crystals only) -> Laser_End (f6 360 DESTROY) ----
        //  A7 passes Angle_Speed 0 -> Angle_Unit_Max 0: no rotation. Length 2000, cut by looping time-bullet circles / lines.
        bool StepChaseLaserB(int i, double age, double prev)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);

            if (cur == 1)
            {
                return PhaseB(i) < 360;
            }

            if (age >= ErgonObjP(i, 3) + ErgonObjP(i, 4) + ErgonObjP(i, 5))
            {
                StateB(i, 1); // Laser_End: the hit trigger off, R_ERGON_3RD_LASER_S_EXP_ST
                return true;
            }

            float x = ErgonObjX(i), y = ErgonObjY(i), a = ErgonObjP(i, 1);

            // Move the visible tip every simulation tick. Damage retains its own cadence.
            float len = ErgonBeamLength(x, y, a, true);
            ErgonSetP(i, 6, len);
            if (ErEvery(age, prev, 50, false))
            {

                // T4: crystals CHECK RECT INTERSECTION RECT (Laser_Length, 5) ANGLE now -> stack +5 + APPEND HIT (laser.atk -30), HP loss 1, gauge -4 / -1
                foreach (var p in Players)
                {
                    if (ErgonEx1BeamTouches(p, x, y, a, len))
                    {
                        ErgonP3Hurt(i, p, -30, 5, 1, 4, 1, "ergon3_chase_laser", false);
                    }
                }
            }

            return true;
        }

        // T7 / T8 / T12: a looping circle cuts the laser at its edge (origin inside -> length 1), a looping line at the first crossed side
        //  (rect +-3000 along, +-Line_Width across); no cut -> 2000
        public float ErgonBeamLength(float x, float y, float angle, bool lines)
        {
            double r = angle * Math.PI / 180;
            double ux = Math.Cos(r), uy = -Math.Sin(r);
            double best = 2000;

            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                int k = ErgonObjKind(j);

                if ((k != ErgonP3Obj.TbCircle && (!lines || k != ErgonP3Obj.TbLine)) || ErgonObjField(j, ErgonObjRules.Cur) != 1)
                {
                    continue;
                }

                double cx = ErgonObjX(j), cy = ErgonObjY(j);

                if (k == ErgonP3Obj.TbCircle)
                {
                    double rad = ErgonObjP(j, 1), ox = x - cx, oy = y - cy;
                    double c2 = ox * ox + oy * oy - rad * rad;

                    if (c2 <= 0)
                    {
                        return 1; // T12: the origin is inside the circle
                    }

                    double bb = ux * ox + uy * oy, disc = bb * bb - c2;

                    if (disc >= 0)
                    {
                        double t = -bb - Math.Sqrt(disc);

                        if (t > 0 && t < best)
                        {
                            best = t;
                        }
                    }

                    continue;
                }

                double la = ErgonObjP(j, 2) * Math.PI / 180, hw = ErgonObjP(j, 1);
                double vx = Math.Cos(la), vy = -Math.Sin(la), wx = -vy, wy = vx;

                if (Math.Abs((x - cx) * vx + (y - cy) * vy) <= 3000 &&
                    Math.Abs((x - cx) * wx + (y - cy) * wy) <= hw) return 1;
                for (int s = 0; s < 4; s++)
                {
                    // the four sides of the rect (+-3000 along v, +-hw along w)
                    double sa = s < 2 ? (s == 0 ? 3000 : -3000) : -3000, sb = s < 2 ? -hw : (s == 2 ? hw : -hw);
                    double ea = s < 2 ? sa : 3000, eb = s < 2 ? hw : sb;
                    double px = cx + vx * sa + wx * sb, py = cy + vy * sa + wy * sb;
                    double qx = cx + vx * ea + wx * eb, qy = cy + vy * ea + wy * eb;
                    double t = RaySegmentB(x, y, ux, uy, px, py, qx, qy);

                    if (t > 0 && t < best)
                    {
                        best = t;
                    }
                }
            }

            return (float)best;
        }

        static double RaySegmentB(double ox, double oy, double ux, double uy, double px, double py, double qx, double qy)
        {
            double ex = qx - px, ey = qy - py;
            double den = ux * ey - uy * ex;

            if (Math.Abs(den) < 1e-9)
            {
                return -1;
            }

            double dx = px - ox, dy = py - oy;
            double t = (dx * ey - dy * ex) / den, s = (dx * uy - dy * ux) / den;
            return s >= 0 && s <= 1 ? t : -1;
        }

        // ---- 109119287 meteor manager: Start (f12 960 -> Loop); Loop CHECK TIME 600: warning left, DELAY 300 warning right; End (f12 960 DESTROY) ----
        bool StepMeteorMgrB(int i, double age)
        {
            if (age >= 60000)
            {
                return false; // [time limite] 60000
            }

            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = PhaseB(i), pph = PrevB(ph);

            switch (cur)
            {
                case 0:
                    if (ph >= 960)
                    {
                        StateB(i, 1);
                    }

                    return true;
                case 1:
                    if (ErEvery(ph, pph, 600, false))
                    {
                        // 109119288 MAP(rr(100, 775), rr(200, 600)) ARG rr(50, 70), rr(120, 70) -> Size, Angle; FIX RIGHT
                        ErgonSpawn(ErgonP3Obj.MeteorWarn, ErRr(100, 775), ErRr(200, 600), 1, ErRr(50, 70), ErRrB(120, 70));
                        ErgonObj[b + ErgonObjRules.Aux] = TickIndex + ErgonMsTicks(300);
                    }

                    if (ErgonObj[b + ErgonObjRules.Aux] != 0 && TickIndex >= ErgonObj[b + ErgonObjRules.Aux])
                    {
                        ErgonObj[b + ErgonObjRules.Aux] = 0; // DELAY 300: MAP(rr(775, 1655), rr(200, 600))
                        ErgonSpawn(ErgonP3Obj.MeteorWarn, ErRr(775, 1655), ErRr(200, 600), 1, ErRr(50, 70), ErRrB(120, 70));
                    }

                    return true;
                default:
                    ErgonObj[b + ErgonObjRules.Aux] = 0; // the action change drops the pending DELAY (PROJECT RULE)
                    return ph < 960;
            }
        }

        // ---- 109119288 + meteor 109119289: the meteor falls from (2000 cos A, 0, 2000 sin A) over Time = 1000 ms (InterTime - 50 per 50 ms),
        //       Meteor_Last f0 -> Boom; Boom f0 [DISTANCE] <= 145 x Scale on the crystals: stack +25 + APPEND HIT (meteor.atk 200), HP loss 3,
        //       gauge -10 / -3; MeteorEx_05 f16 (960) DESTROY ----
        bool StepMeteorB(int i, double age)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);

            if (cur == 0)
            {
                if (age < 1000)
                {
                    return true;
                }

                StateB(i, 1);
                float x = ErgonObjX(i), y = ErgonObjY(i), r = ErgonMeteorRadius(i);

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p))
                    {
                        continue;
                    }

                    var c = CrystalB(p);

                    if (ErgonEngineDistance(c.x - x, c.y - y) <= r)
                    {
                        ErgonP3Hurt(i, p, 200, 25, 3, 10, 3, "ergon3_meteor");
                    }
                }

                return true;
            }

            return PhaseB(i) < 960;
        }

        // ---- 109119292 A8 avatar: Start (f0..2 INTERP 0 -> 540 ACCEL to MAP(Move_X, Move_Y), f8 1120 -> wait), wait_shoot (aim at the boss's
        //       Attack_8_Target_ID from (x, y - 80), CHECK TIME 100 until 2000), att_shoot (f1 100 staff 109119290 POS 0 -80 0 FIX RIGHT, f7 2180 DESTROY) ----
        bool StepAvatar8B(int i, double age)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);
            double ph = PhaseB(i), pph = PrevB(ph);

            if (age <= 540 + 1000.0 / 60.0)
            {
                double u = AccelB(age / 540);
                float fx = ErgonObjP(i, 4), fy = ErgonObjP(i, 5);
                ErgonSetRowPos(i, fx + (ErgonObjP(i, 1) - fx) * (float)u, fy + (ErgonObjP(i, 2) - fy) * (float)u);
            }

            switch (cur)
            {
                case 0:
                    if (age >= 1120)
                    {
                        StateB(i, 1);
                    }

                    return true;
                case 2:
                    if (ph < 2000 && ErEvery(ph, pph, 100, false))
                    {
                        AimAvatar8B(i); // T2 CHECK TIME 100 (T3 2000 turns it off)
                    }

                    return true;
                case 3:
                    if (ph >= ErgonP3Rules.Staff8AvatarDelayMs && pph < ErgonP3Rules.Staff8AvatarDelayMs)
                    {
                        ErgonSpawn(ErgonP3Obj.Staff8, ErgonObjX(i), ErgonObjY(i) - 80, 1, ErgonObjP(i, 3));
                    }

                    return ph < 2180;
            }

            return true;
        }

        void AimAvatar8B(int i)
        {
            var t = ErgonP3PlayerById(ErgonP2Var[ErgonP3Rules.PB8Target] - 1);

            if (t != null)
            {
                var c = CrystalB(t);
                ErgonSetP(i, 3, AngleB(ErgonObjX(i), ErgonObjY(i) - 80, c.x, c.y, 1)); // getAngle(o:getX(), o:getY() - 80, t:getX(), t:getY(), 1)
            }
        }

        // ---- 109119290 A8 staff: 1500 px/s along the angle (FIX RIGHT); every update a crystal circle r 50 -> stack +40 + APPEND HIT
        //       (attack_8/staff.atk 100), HP loss 4 (re-hit each update: 미확인 1 = the crystal's custom 1 is a 520 ms look only);
        //       CHECK TIME 50: exploding bullet 109119279 POS rr(-10, 10) rr(-10, 10) ARG (rr(A - 170, A - 190), rr(50, 100), 2000);
        //       outside POS (-100, -250) RANGE (1700, 900) -> DESTROY ----
        bool StepStaff8B(int i, double age, double prev)
        {
            double a = ErgonObjP(i, 0) * Math.PI / 180;
            float x = ErgonObjX(i) + 1500f * (float)Math.Cos(a) * FixedStep, y = ErgonObjY(i) - 1500f * (float)Math.Sin(a) * FixedStep;
            ErgonSetRowPos(i, x, y);

            if (x < ErgonP3Rules.Staff8MinX || x > ErgonP3Rules.Staff8MaxX ||
                y < ErgonP3Rules.Staff8MinY || y > ErgonP3Rules.Staff8MaxY)
            {
                return false;
            }

            foreach (var p in Players)
            {
                if (ErgonCanHit(p) && CrystalInBand(p, x, y, 0, ErgonP3Rules.Staff8Radius))
                {
                    ErgonP3Hurt(i, p, 100, 40, 4, 0, 0, "ergon3_staff_8", false);
                }
            }

            if (ErEvery(age, prev, 50, false))
            {
                int sa = (int)Math.Round(ErgonObjP(i, 0));
                SpawnExpBulletB(x + ErRr(-10, 10), y + ErRr(-10, 10), 1, ErRrB(sa - 170, sa - 190), ErRr(50, 100), 2000);
            }

            return true;
        }

        int SpawnExpBulletB(float x, float y, int dir, float angle, float speed, float bulletTime)
        {
            return ErgonSpawn(ErgonP3Obj.ExpBullet, x, y, dir, angle, speed, bulletTime, 0);
        }

        // ---- 109119279 exploding bullet: Loop (no speed until the first CHECK TIME 100: Speed_Base x .75 -> SET SPEED; Bullet_Time stops it and the
        //       last speed stays (미확인 2 reading); CHECK TIME 100: a crystal at distance <= 50 -> End) -> End (f8 160: CIRCLE r 50 -> stack +20
        //       + APPEND HIT (bullet_boom 100), HP loss 3, gauge -6 / -2; f10 560 DESTROY) ----
        bool StepExpBulletB(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];
            double a = ErgonObjP(i, 0) * Math.PI / 180;

            if (cur == 0 && age < ErgonObjP(i, 2) && ErEvery(age, prev, 100, false))
            {
                float s = ErgonObjP(i, 1) * .75f;
                ErgonSetP(i, 1, s);
                ErgonSetP(i, 3, s);
            }

            float v = ErgonObjP(i, 3);
            float x = ErgonObjX(i) + dir * (float)Math.Cos(a) * v * FixedStep, y = ErgonObjY(i) - (float)Math.Sin(a) * v * FixedStep;
            ErgonSetRowPos(i, x, y);

            if (cur == 0)
            {
                if (ErEvery(age, prev, 100, false))
                {
                    foreach (var p in Players)
                    {
                        if (ErgonCanHit(p) && CrystalDistanceB(p, x, y) <= 50)
                        {
                            StateB(i, 1); // T4: distance(o:getX(), o:getY(), t:getX(), t:getY() - t:getZ()) <= 50 -> End
                            break;
                        }
                    }
                }

                return true;
            }

            double ph = PhaseB(i), pph = PrevB(ph);

            if (ph >= 160 && pph < 160)
            {
                foreach (var p in Players)
                {
                    if (ErgonCanHit(p) && CrystalInBand(p, x, y, 0, 50))
                    {
                        ErgonP3Hurt(i, p, 100, 20, 3, 6, 2, "ergon3_exp_bullet");
                    }
                }
            }

            return ph < 560;
        }

        // ---- 109119278 detonator: CHECK TIME 25: GET TARGET RANDOM 3 of the 109119279 in the basic action -> custom 0 (End);
        //       CHECK TIME 50: none at all -> DESTROY; [time limit] 30000 ----
        bool StepDetonatorB(double age, double prev)
        {
            if (age >= 30000)
            {
                return false;
            }

            if (ErEvery(age, prev, 25, false))
            {
                for (int n = 0; n < 3; n++)
                {
                    int live = 0;

                    for (int j = 0; j < ErgonObjRules.Cap; j++)
                    {
                        if (ErgonObjKind(j) == ErgonP3Obj.ExpBullet && ErgonObjField(j, ErgonObjRules.Cur) == 0)
                        {
                            live++;
                        }
                    }

                    if (live == 0)
                    {
                        break;
                    }

                    int pick = ErRr(0, live - 1), seen = 0;

                    for (int j = 0; j < ErgonObjRules.Cap; j++)
                    {
                        if (ErgonObjKind(j) == ErgonP3Obj.ExpBullet && ErgonObjField(j, ErgonObjRules.Cur) == 0 && seen++ == pick)
                        {
                            StateB(j, 1);
                            break;
                        }
                    }
                }
            }

            if (ErEvery(age, prev, 50, false) && ErgonP3Find(ErgonP3Obj.ExpBullet) < 0)
            {
                return false;
            }

            return true;
        }

        // ---- 109120190 A9 avatar: avatar_00 (f0..6 -> 440 to route 0, f9 600 ring ARG 5000 1.3, f13 900 -> etc 0), avatar_01 (f0..5 -> 360
        //       to route 1, f8 520 ring 7000 1, f12 820 -> etc 1), avatar_02 (f0..5 -> 360 to route 2, f8 520 ring 9000 0.7, f14 1120 DESTROY) ----
        static readonly int[] Avatar9MoveB = { 440, 360, 360 }, Avatar9RingB = { 600, 520, 520 }, Avatar9EndB = { 900, 820, 1120 };
        static readonly float[] Avatar9TimeB = { 5000, 7000, 9000 }, Avatar9SizeB = { 1.3f, 1f, .7f };

        void EnterAvatar9B(int i, int stage)
        {
            StateB(i, stage);
            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = 0;
            float x = ErgonObjX(i), y = ErgonObjY(i);
            ErgonSetP(i, 0, x);
            ErgonSetP(i, 1, y);
            ErgonSetP(i, 2, x);
            ErgonSetP(i, 3, y);

            // T0 f0: the move target 109120188 with Move_Route == stage -> SET DIRECTION TO CHECKUP + INTERPOLATION ACCEL (USE ZPOS ZERO)
            int t = ErgonP3Find(ErgonP3Obj.MoveTarget9, stage);

            if (t >= 0)
            {
                ErgonSetP(i, 2, ErgonObjX(t));
                ErgonSetP(i, 3, ErgonObjY(t));

                if (Math.Abs(ErgonObjX(t) - x) > .5f)
                {
                    ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Dir] = ErgonObjX(t) > x ? 1 : -1;
                }
            }
        }

        bool StepAvatar9B(int i)
        {
            int b = i * ErgonObjRules.Stride, stage = ErgonObj[b + ErgonObjRules.Cur];
            double ph = PhaseB(i);
            double u = AccelB(ph / Avatar9MoveB[stage]);
            float fx = ErgonObjP(i, 0), fy = ErgonObjP(i, 1);
            ErgonSetRowPos(i, fx + (ErgonObjP(i, 2) - fx) * (float)u, fy + (ErgonObjP(i, 3) - fy) * (float)u);

            if (ErgonObj[b + ErgonObjRules.Aux] == 0 && ph >= Avatar9RingB[stage])
            {
                // exp ring 109120189 POS 0 -120 0 ARG (Ring_Time, Size, 200, 250, 0)
                ErgonObj[b + ErgonObjRules.Aux] = 1;
                ErgonSpawn(ErgonP3Obj.ExpRing, ErgonObjX(i), ErgonObjY(i) - 120, 1, Avatar9TimeB[stage], Avatar9SizeB[stage], 200, 250, 0);
            }

            if (ph >= Avatar9EndB[stage])
            {
                if (stage == 2)
                {
                    return false;
                }

                EnterAvatar9B(i, stage + 1);
            }

            return true;
        }

        // ---- 109120189 exp ring: Start (f2 1200 -> Loop), Loop (Ring_Time), Last f0: crystals with distance > 150 x Size (outside the ring)
        //       -> stack +30 + APPEND HIT (ring_exp.atk 200), HP loss 3; f6 (960) DESTROY ----
        bool StepExpRingB(int i)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);
            double ph = PhaseB(i);

            switch (cur)
            {
                case 0:
                    if (ph >= 1200)
                    {
                        StateB(i, 1);
                    }

                    return true;
                case 1:
                    if (ph >= ErgonObjP(i, 0))
                    {
                        StateB(i, 2);
                        float x = ErgonObjX(i), y = ErgonObjY(i), check = 150f * ErgonObjP(i, 1);

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && CrystalDistanceB(p, x, y) > check)
                            {
                                ErgonP3Hurt(i, p, 200, 30, 3, 0, 0, "ergon3_exp_ring");
                            }
                        }
                    }

                    return true;
                default:
                    return ph < 960;
            }
        }

        // ---- 109120191 A9 bullet manager: T1 (nearest crystal: Shot_Num + 1, angle getAngle + rr(-30, 30), line_boom at the circle edge
        //       ARG (angle, 300, 2000)) -> T2 (each update: +-45 x Bullet_Num while < 2) -> T3 CHECK TIME 2000 -> T1; Shot_Num > 4 -> DESTROY;
        //       [time limite] 10000 ----
        bool StepRingBulletsB(int i, double age, double prev)
        {
            if (age >= 10000)
            {
                return false;
            }

            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];
            float x = ErgonObjX(i), y = ErgonObjY(i), td = ErgonObjP(i, 0);

            switch (cur)
            {
                case 0:
                    {
                        var t = CrystalByDistanceB(x, y, false);

                        if (t == null)
                        {
                            return true;
                        }

                        int shot = ++ErgonObj[b + ErgonObjRules.Aux];
                        ErgonObj[b + ErgonObjRules.Aux2] = 0;

                        if (shot > 4)
                        {
                            return false; // Bullet_Shot_Num > Bullet_Shot_Num_Max 4
                        }

                        var c = CrystalB(t);
                        float a = AngleB(x, y, c.x, c.y, dir); // getAngle(o:getX(), o:getY(), t:getX(), t:getY(), o:getDir())
                        a = ErRr((int)(a - 30), (int)(a + 30)); // rr on the truncated bounds (PROJECT RULE)
                        ErgonSetP(i, 1, a);
                        LineBoomAtB(x, y, dir, td, a, 300, 2000);
                        ErgonObj[b + ErgonObjRules.Cur] = 1;
                        return true;
                    }
                case 1:
                    {
                        int n = ++ErgonObj[b + ErgonObjRules.Aux2];

                        if (n < 2)
                        {
                            float a = ErgonObjP(i, 1);
                            LineBoomAtB(x, y, dir, td, a + n * 45, 300, 2000); // Current_Angle_0 = Start + n x Angle_Unit 45
                            LineBoomAtB(x, y, dir, td, a - n * 45, 300, 2000); // Current_Angle_1 = Start - n x 45
                        }
                        else
                        {
                            ErgonObj[b + ErgonObjRules.Cur] = 2; // B4: T3 on, T2 off
                        }

                        return true;
                    }
                default:
                    if (ErEvery(age, prev, 2000, false))
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = 0; // T3 CHECK TIME 2000 (the object's clock) -> T1 on
                    }

                    return true;
            }
        }

        void LineBoomAtB(float x, float y, int dir, float dist, float angle, float speed, float pre)
        {
            double r = angle * Math.PI / 180;
            SpawnErgonLineBoom(x + dir * dist * (float)Math.Cos(r), y - dist * (float)Math.Sin(r), 0, dir, angle, speed, pre);
        }

        // ---- 109120525 deer: SET SPEED (X_Speed, Y_Speed); CHECK TIME 100: Y_Speed += Unit, Angle -= Unit / X_Speed x 50; CHECK TIME EX 500
        //       REPEAT 4: Term += 700, Ring_Size -= .2 -> exp ring 109120189 POS 0 0 0 ARG (3000 + Term, Ring_Size, 200, 250, 0);
        //       CHECK TIME 3000 -> Last (f4 400 DESTROY; its INTERPOLATION SPEED 60 is not modelled) ----
        bool StepDeerB(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];

            if (ErgonObj[b + ErgonObjRules.Cur] == 1)
            {
                return PhaseB(i) < 400;
            }

            if (ErEvery(age, prev, 100, false))
            {
                float unit = ErgonObjP(i, 1), xs = ErgonObjP(i, 0);
                ErgonSetP(i, 2, ErgonObjP(i, 2) + unit);
                ErgonSetP(i, 3, ErgonObjP(i, 3) - unit / xs * 50);
            }

            float x = ErgonObjX(i) + dir * ErgonObjP(i, 0) * FixedStep, y = ErgonObjY(i) + ErgonObjP(i, 2) * FixedStep;
            ErgonSetRowPos(i, x, y);

            if (ErgonObj[b + ErgonObjRules.Aux] < 4 && ErEvery(age, prev, 500, false))
            {
                ErgonObj[b + ErgonObjRules.Aux]++;
                ErgonSetP(i, 5, ErgonObjP(i, 5) + 700);
                ErgonSetP(i, 4, ErgonObjP(i, 4) - .2f);
                ErgonSpawn(ErgonP3Obj.ExpRing, x, y, 1, 3000 + ErgonObjP(i, 5), ErgonObjP(i, 4), 200, 250, 0);
            }

            if (age >= 3000)
            {
                StateB(i, 1);
            }

            return true;
        }

        // ---- 109120526 bullet dummy: CHECK TIME 50: Point_Num + 1, angle + 12, radius + 15 -> line_boom ARG (angle, 500, 1000) until 13;
        //       Init_2 (start + 6, radius 100): angle + 12, radius - 10 -> line_boom ARG (angle, 250, 0) until 11 -> DESTROY ----
        bool StepSpiralB(int i, double age, double prev)
        {
            if (!ErEvery(age, prev, 50, false))
            {
                return true;
            }

            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir], phase = ErgonObj[b + ErgonObjRules.Cur];
            int n = ++ErgonObj[b + ErgonObjRules.Aux];
            float ca = ErgonObjP(i, 1) + 12;
            float r = ErgonObjP(i, 2) + (phase == 0 ? 15 : -10);
            ErgonSetP(i, 1, ca);
            ErgonSetP(i, 2, r);
            LineBoomAtB(ErgonObjX(i), ErgonObjY(i), dir, r, ca, phase == 0 ? 500 : 250, phase == 0 ? 1000 : 0);

            if (phase == 0 && n >= 13)
            {
                // T2 -> Init_2: Start_Angle + 6, Current_Angle = Start_Angle, radius 100, Point_Num 0
                float sa = ErgonObjP(i, 0) + 6;
                ErgonSetP(i, 0, sa);
                ErgonSetP(i, 1, sa);
                ErgonSetP(i, 2, 100);
                ErgonObj[b + ErgonObjRules.Aux] = 0;
                ErgonObj[b + ErgonObjRules.Cur] = 1;
                return true;
            }

            return !(phase == 1 && n >= 11);
        }

        // ---- 109119030 staff start: f0 the nearest character (GET TARGET 1 DISTANCE LOW) TRACE INTERPOLATION f0..1 (0 -> 500) ACCEL;
        //       f1 (400) Avatar_Angle = rr(0, 59), 6 staffs 109119277 ARG (Avatar_Angle + 60 k, rr(0, 180)); f2 (500) DESTROY ----
        bool StepStaffStartB(int i, double age)
        {
            int b = i * ErgonObjRules.Stride, dir = ErgonObj[b + ErgonObjRules.Dir];

            if (ErgonObj[b + ErgonObjRules.Aux] == 0)
            {
                var t = CrystalByDistanceB(ErgonObjX(i), ErgonObjY(i), false);
                ErgonObj[b + ErgonObjRules.Aux] = t != null ? t.Id + 1 : -1;
            }

            var tp = ErgonP3PlayerById(ErgonObj[b + ErgonObjRules.Aux] - 1);

            if (tp != null)
            {
                var c = ErgonPx(tp.Position);
                double u = AccelB(age / 500);
                float fx = ErgonObjP(i, 2), fy = ErgonObjP(i, 3);
                ErgonSetRowPos(i, fx + (c.x - fx) * (float)u, fy + (c.y - fy) * (float)u);
            }

            if (age >= 400 && PrevB(age) < 400)
            {
                int aa = ErRr(0, 59);

                for (int k = 0; k < 6; k++)
                {
                    int mas = ErRr(0, 180); // ON SET of the staff: Speed_Base 800, My_Angle = 84 + My_Angle_Start
                    ErgonSpawn(ErgonP3Obj.Staff11, ErgonObjX(i), ErgonObjY(i), dir, aa + 60 * k, mas, 800, 84 + mas);
                }
            }

            return age < 500;
        }

        // ---- 109119277 A11 staff: Rotate (SET SPEED 800 along Start_Angle, CHECK TIME 100 x .75; T3 from 500: CHECK TIME EX 200 REPEAT 13
        //       My_Angle -= 36 -> exploding bullet POS (100 cos, -100 sin) ARG (rr(-180, 180), 200, 2000); Time_Limit 5000 -> Return_Limit
        //       (f0 every 109119279 -> End)); Return (E28 f2) / Return_Limit: f2 (380) DESTROY. No hit of its own. ----
        bool StepStaff11B(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];

            if (cur == 0 && ErEvery(age, prev, 100, false))
            {
                ErgonSetP(i, 2, ErgonObjP(i, 2) * .75f); // T1 CHECK TIME 100: Speed_Base x .75 -> SET SPEED
            }

            double a = ErgonObjP(i, 0) * Math.PI / 180;
            float s = ErgonObjP(i, 2);
            float x = ErgonObjX(i) + dir * (float)Math.Cos(a) * s * FixedStep, y = ErgonObjY(i) - (float)Math.Sin(a) * s * FixedStep;
            ErgonSetRowPos(i, x, y);

            if (cur != 0)
            {
                return PhaseB(i) < 380;
            }

            if (age >= 500 && ErgonObj[b + ErgonObjRules.Aux] < 13 && ErEvery(age - 500, prev - 500, 200, false))
            {
                ErgonObj[b + ErgonObjRules.Aux]++;
                float ma = ErgonObjP(i, 3) - 36;
                ErgonSetP(i, 3, ma);
                double mr = ma * Math.PI / 180;
                SpawnExpBulletB(x + dir * 100 * (float)Math.Cos(mr), y - 100 * (float)Math.Sin(mr), dir, ErRr(-180, 180), 200, 2000);
            }

            if (age >= 5000)
            {
                StateB(i, 2); // T5 Time_Limit -> Return_Limit: f0 every 109119279 -> action 0 (End)

                ForRowsB(ErgonP3Obj.ExpBullet, j =>
                {
                    if (ErgonObjField(j, ErgonObjRules.Cur) == 0)
                    {
                        StateB(j, 1);
                    }
                });
            }

            return true;
        }

        // The target locks after 3 s. Keep the warning through E28 frames 7, 8 and 9.
        bool StepWarn11B(int i, double age)
        {
            if (age < ErgonObjP(i, 0))
            {
                var p = ErgonP3PlayerById(ErgonObjField(i, ErgonObjRules.Aux) - 1);

                if (p != null)
                {
                    var c = ErgonPx(p.Position);
                    ErgonSetRowPos(i, c.x, c.y);
                }
            }

            return age < ErgonObjP(i, 1) + 300;
        }

        // ---- 109120522 A12 staff: Rotate ON SET: the farthest crystal -> 2 staff warnings; Return (A12_00 f9): f0 farthest -> 2, f2 (1000)
        //       farthest -> 2, f3 (1400) DESTROY. The warning POS is relative to that crystal, x by the staff's direction. ----
        bool StepStaff12B(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];
            double ph = PhaseB(i), pph = PrevB(ph);

            if (cur == 0 && ErgonObj[b + ErgonObjRules.Aux] == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] = 1; // Rotate ON SET
                StaffWarnPairB(i, dir, ErRr(-200, -150), 300, ErRr(150, 200), -300);
            }

            if (cur == 0)
            {
                return true;
            }

            if (pph < 0)
            {
                StaffWarnPairB(i, dir, ErRr(150, 200), 400, ErRr(-200, -150), -400); // Return f0
            }

            if (ph >= 1000 && pph < 1000)
            {
                StaffWarnPairB(i, dir, ErRr(100, 150), 500, ErRr(100, 150), -500); // Return f2
            }

            return ph < 1400;
        }

        void StaffWarnPairB(int i, int dir, float x0, float y0, float x1, float y1)
        {
            var t = CrystalByDistanceB(ErgonObjX(i), ErgonObjY(i), true); // GET TARGET 1 DISTANCE HIGH

            if (t == null)
            {
                return;
            }

            var c = CrystalB(t);
            ErgonSpawn(ErgonP3Obj.StaffWarn12, c.x + dir * x0, c.y + y0, 1, t.Id, 0); // FIX RIGHT ARG (Target_ID, Attack_ID 0)
            ErgonSpawn(ErgonP3Obj.StaffWarn12, c.x + dir * x1, c.y + y1, 1, t.Id, 1);
        }

        // ---- 109123540 staff warning: T0 LIMIT 1 Target_Angle = getAngle(o, the crystal (x, y - z), 1), BOX 1700 x 100 TIME 1000 POST 1500;
        //       T1: split staff 109120523 POS 100 -100 0 from the boss, FIX RIGHT, ARG (Target_Angle, Attack_ID); DELAY 2000 -> Warning_End
        //       (an empty action: the row is dropped when the box ends, 2500 ms, PROJECT RULE) ----
        bool StepStaffWarn12B(int i, double age)
        {
            int rb = i * ErgonObjRules.Stride;

            if (ErgonObj[rb + ErgonObjRules.Aux] == 0)
            {
                ErgonObj[rb + ErgonObjRules.Aux] = 1; // T0 LIMIT 1 (its first update)
                var t = ErgonP3PlayerById((int)Math.Round(ErgonObjP(i, 0)));
                float x = ErgonObjX(i), y = ErgonObjY(i);

                if (t != null)
                {
                    var c = CrystalB(t);
                    ErgonSetP(i, 2, AngleB(x, y, c.x, c.y - CrystalZB(t), 1));
                }

                var bp = ErgonBossPx;
                float sx = bp.x + 100, sy = bp.y - 100;
                // Start: INTERPOLATION f0..1 (0 -> 1080) to the warning with Attack_ID == Attack_Num: its creator (미확인 7 reading)
                ErgonSpawn(ErgonP3Obj.SplitStaff, sx, sy, 1, ErgonObjP(i, 2), ErgonObjP(i, 1), x, y, sx, sy, 500);
            }

            return age < 2500;
        }

        // ---- 109120523 split staff: Start (INTERPOLATION 0 -> 1080 ACCEL to the warning, DELAY 1000 -> Rotate); Rotate: SET SPEED 500 along
        //       Start_Angle, CHECK TIME 50 speed x 1.1, CHECK TIME 80 exploding bullet ARG (rr(A - 190, A - 170), rr(100, 120), 2000), CHECK TIME
        //       1500 DESTROY; every update a crystal circle r 30 -> stack +20 + APPEND HIT (shoot_staff.atk 100), HP loss 3 ----
        bool StepSplitStaffB(int i, double age)
        {
            int cur = ErgonObjField(i, ErgonObjRules.Cur);

            if (cur == 0)
            {
                double u = AccelB(age / 1080);
                float fx = ErgonObjP(i, 4), fy = ErgonObjP(i, 5);
                ErgonSetRowPos(i, fx + (ErgonObjP(i, 2) - fx) * (float)u, fy + (ErgonObjP(i, 3) - fy) * (float)u);

                if (age >= 1000)
                {
                    StateB(i, 1);
                }

                return true;
            }

            double ph = PhaseB(i), pph = PrevB(ph);

            if (ph >= 1500)
            {
                return false;
            }

            if (ErEvery(ph, pph, 50, false))
            {
                ErgonSetP(i, 6, ErgonObjP(i, 6) * 1.1f);
            }

            double a = ErgonObjP(i, 0) * Math.PI / 180;
            float s = ErgonObjP(i, 6);
            float x = ErgonObjX(i) + (float)Math.Cos(a) * s * FixedStep, y = ErgonObjY(i) - (float)Math.Sin(a) * s * FixedStep;
            ErgonSetRowPos(i, x, y);

            foreach (var p in Players)
            {
                if (ErgonCanHit(p) && CrystalInBand(p, x, y, 0, ErgonP3Rules.SplitStaffRadius))
                {
                    ErgonP3Hurt(i, p, 100, 20, 3, 0, 0, "ergon3_split_staff", false);
                }
            }

            if (ErEvery(ph, pph, 80, false))
            {
                int sa = (int)Math.Round(ErgonObjP(i, 0));
                SpawnExpBulletB(x, y, 1, ErRr(sa - 190, sa - 170), ErRr(100, 120), 2000);
            }

            return true;
        }

        // Lock Y before the dash, then retain the lane until the body attack ends.
        bool StepHWarn12B(int i, double age)
        {
            int b = i * ErgonObjRules.Stride;

            if (age < ErgonP3Rules.Dash12TrackMs)
            {
                var p = ErgonP3PlayerById(ErgonObj[b + ErgonObjRules.Aux] - 1);

                if (p != null)
                {
                    ErgonSetRowPos(i, ErgonObjX(i), ErgonPx(p.Position).y);
                }
            }
            else if (ErgonObj[b + ErgonObjRules.Aux2] == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = 1;

                if (ErgonAiVar[ErgonRules.VAct] == ErgonP3Rules.Act12_01)
                {
                    BeginErgonAct(ErgonP3Rules.Act12_02, false);
                }
            }

            return age < ErgonP3Rules.Dash12EndMs + 100;
        }

        // ================= helpers =================
        // the previous tick's ms of a tick-aligned time (exact: x - 1000.0 / 60 can land a hair under a CHECK TIME multiple and fire it twice)
        static double PrevB(double ms) => (Math.Round(ms * 60.0 / 1000.0) - 1) * 1000.0 / 60.0;

        // ms since the row's action started (Cnt = that tick; 0 = never changed: since birth)
        double PhaseB(int i)
        {
            int b = i * ErgonObjRules.Stride, c = ErgonObj[b + ErgonObjRules.Cnt];
            return (TickIndex - (c != 0 ? c : ErgonObj[b + ErgonObjRules.Born])) * 1000.0 / 60.0;
        }

        void StateB(int i, int cur)
        {
            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cur] = cur;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
        }

        void ForRowsB(int kind, Action<int> f)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind)
                {
                    f(i);
                }
            }
        }

        static double AccelB(double u) => u >= 1 ? 1 : u <= 0 ? 0 : 2 * u - u * u;

        // getAngle(x1, y1, x2, y2, dir): degrees, 0 = +x mirrored by dir, positive = up the screen (PROJECT RULE: no 0.29 rate)
        static float AngleB(float x1, float y1, float x2, float y2, int dir) => (float)(Math.Atan2(-(y2 - y1), (x2 - x1) * dir) * 180.0 / Math.PI);

        // rr(a, b) as written with a > b: drawn from b..a (PROJECT RULE)
        int ErRrB(int a, int b) => a <= b ? ErRr(a, b) : ErRr(b, a);

        // the crystal 109119017 of a player: ground (x, y + 1) (POS 0 1 0)
        Vector2 CrystalB(PlayerState p)
        {
            var c = ErgonPx(p.Position);
            return new Vector2(c.x, c.y + 1);
        }

        // Keep the same screen-plane torso anchor for every P3 pattern.
        // CrystalB adds one map pixel to ground Y. Cancel it once here.
        float CrystalZB(PlayerState p) => ErgonPz(p) + ErgonP3Rules.CrystalTorsoHeight + 1f;

        // distance(o:getX(), o:getY() - o:getZ(), t:getX(), t:getY() - t:getZ()) with o at z 0 (plain Euclid, 미확인 9 reading)
        float CrystalDistanceB(PlayerState p, float x, float y)
        {
            return (float)Math.Sqrt(CrystalDistanceSquared(p, x, y));
        }

        bool AnyCrystalB()
        {
            foreach (var p in Players)
            {
                if (ErgonCanHit(p))
                {
                    return true;
                }
            }

            return false;
        }

        PlayerState RandomCrystalB()
        {
            var a = new PlayerState[1];
            return ErgonP3RandomTargets(a, 1) > 0 ? a[0] : null;
        }

        // GET TARGET 1 DISTANCE LOW / HIGH among the crystals, measured from (x, y) with [DISTANCE] (0.29)
        PlayerState CrystalByDistanceB(float x, float y, bool far)
        {
            PlayerState best = null;
            int bd = 0;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var c = CrystalB(p);
                int dd = ErgonEngineDistance(c.x - x, c.y - y);

                if (best == null || (far ? dd > bd : dd < bd))
                {
                    best = p;
                    bd = dd;
                }
            }

            return best;
        }

        // the boss [ATTACK BOX] (x, y, z, w, d, h): x mirrored by the boss direction, against the player's damage boxes (3-axis AABB)
        bool BodyBoxHitsB(PlayerState p, float ox, float oy, float oz, float w, float d, float h)
        {
            var b = ErgonBossPx;
            int dir = ErDir;
            float x0 = dir > 0 ? b.x + ox : b.x - ox - w, x1 = x0 + w, y0 = b.y + oy, y1 = y0 + d, z0 = oz, z1 = oz + h;
            var boxes = GiantBoxes;
            int n = PlayerDamageBoxes(p, boxes);
            var q = ErgonPx(p.Position);
            float pz = ErgonPz(p);

            for (int k = 0; k < n; k++)
            {
                var bx = boxes[k];
                float px0 = q.x + bx.X, px1 = px0 + bx.W, py0 = q.y + bx.Y, py1 = py0 + bx.D, pz0 = pz + bx.Z, pz1 = pz0 + bx.H;

                if (px0 <= x1 && px1 >= x0 && py0 <= y1 && py1 >= y0 && pz0 <= z1 && pz1 >= z0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
