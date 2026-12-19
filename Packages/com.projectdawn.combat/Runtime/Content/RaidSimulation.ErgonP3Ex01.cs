#nullable disable
using System;
using Mathf = ProjectDawn.Combat.RaidMath;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈 EX 0 (slot 13: Attack_Ex_0_00 + E23-E27) and EX 1 (slot 14: Attack_Ex_1_00 + E39-E45),
    //  from Research/ergon-extreme-20261211/p3/sec-B3-ex.md §3-0 / §3-1 (+ the object dumps of p3/tools/b3_po.py). This file: the act table,
    //  the dispatch, the EX 0 chain and objects, the bullet emitter rows; RaidSimulation.ErgonP3Ex01b.cs: the EX 1 chain and objects.
    //  Obj kinds 320-359. State: ErgonAiVar VA..VH (per act) and the object rows only (no ErgonP2Var scratch is needed).
    //  Timing words: "Tn" / "Bn" = trigger / behavior of the act / object, "f@ms" = frame start; one engine update = one sim tick (1/60 s);
    //  CHECK TIME n compares with >= (ErEvery). Positions: map px; label-less POS x / y relative to the creator, x mirrored by its direction.
    //  PROJECT RULES (this file and Ex01b):
    //   X1 the boss z (floating height, z interpolations) is not modelled (as PR-A2).
    //   X2 target boxes (109119017) = the players; APPEND HIT in a trigger evaluated every update hits every tick (B2 reading, NormalsB PR):
    //      the EX0 avatar's IS IN FRAME 2 circle re-hits each tick of frame 2.
    //   X3 E26 route cycle: next = prev + Cycle wrapped inside 1..4 inclusive (spec §3-0-5 "순환(+Cycle, 1..4)").
    //   X4 avatar 109119027: faces LEFT when |Dash_Angle| > 90 (spec), the dash and the line creator's point (Line_Start_Distance 200 behind it)
    //      use Dash_Angle as a world angle (FIX RIGHT creation); dash = INTERP f2..f3 = Start[2] 280 .. Start[4] 940 UNIFORM.
    //   X5 time-bomb gauge: fixed -20 / -100 for a party < 4 (not multiplied by the hit count), -5 / -25 x Target_Num for 4 (the .act text).
    //   X6 IS DAMAGE ENABLE 1 (timebomb_ex_0 boom) = the owner can be hit and is not invulnerable (Sphere S1 reading): the safe-zone grab
    //      (IMPROVED INVINCIBLE 8000) keeps its owner out of the boom.
    //   X7 SPLINE moves (invincible_object Pre) = the quadratic of Sphere S5: P(u) = S + 2(1-u)u C + u^2 M, C = 2 G - M / 2, u linear.
    //   X8 REVERSE ACCEL = u^2 (Anima v213 reading); ACCEL = 2u - u^2 (ErgonMoveTo type 1).
    //   X9 [CREATE PASSIVEOBJECT CIRCLE] point i: A = trunc(i * 360 / n) + START ANGLE, (cx + cos A D, cy + sin A D) in engine (y-down)
    //      degrees, x not mirrored (Bakal BkCircle reading); [SET REVOLUTION] angle += RPM x 0.006 deg/ms (Bakal reading), no ZERO TO RPM.
    //   X10 rain_line hit RECT 2000 x 1000, POS OFFSET (-1000, 480), ANGLE 0 is read in the line's rotated frame (SET CUSTOM ROTATE Angle,
    //      as the core time-bomb line rotates its rect by Line_Angle): long side along Angle, centre 480 towards Angle - 90 (spec §5 #6 미확인).
    //   X11 SET SPEED px/s, integer-truncated, x by the object's direction (Bakal reading); the speed holds between the 100 ms updates.
    //   X12 bulletmanager 109119304 and its line booms take the boss direction (no FIX DIRECTION in the .act): angles mirror with a left-facing
    //      boss (literal; 미확인 whether the engine mirrors MAP-placed line booms).
    //   X13 rs(a, b) = one of the two listed values (rs(1,6) -> B1 / B6, rs(5,7) -> B5 / B7; spec 미확인 about B2-B4 is moot).
    //   X14 EX bullets (bullet_1, the line creator volleys) live in deterministic emitter rows (Ex0Storm, comment block below); their Slow act
    //      returns to Stand on a CHECK TIME 50 self check and hits on CHECK TIME EX 500 IMMEDIATE (109119009 Slow act), Stand hits every 100 ms.
    //  미확인 / not built (listed in the report): [SET NEUTRALIZE LIMIT] 1 / 0 (no project mechanism); Attack_Ex_0_2 [lightning] status;
    //   HP LOSS APPENDAGE k x grade (core ErgonP3HurtExtra does not apply lossK); the shared bullet rows' own Slow self check does not know
    //   the timebomb_ring / timebomb_ex_0 areas (core ErgonP3InAnyTimeBullet), so a shared bullet slowed by them stands again after 500 ms;
    //   the shared timebomb boom multiplies the <4 gauge (-20 per held player, core ErgonP3TbStep) against X5; 109119014 (an area of the
    //   bullet Slow check) is not looked at; the laser revolution sign (clockwise on screen, X9) is 미확인.
    public static partial class ErgonP3Rules
    {
        public const int Ex0SlamWaitMs = 3000, Ex0SlamReach = 900, Ex0SlamWidth = 200;
        public const int SafeCrystalRadius = 100;
        public const int Ex0A13 = 3113, Ex0E23 = 3223, Ex0E24 = 3224, Ex0E25 = 3225, Ex0E26 = 3226, Ex0E27 = 3227;
        // First pulse follows the warning by one 50 ms period. Leave 750 ms after activation.
        public const int Ex1CircleStartMs = 600, Ex1FirstCircleMs = 700, Ex1CoverRadius = 110;
        public const int Ex1LaserIntroMs = 1200, Ex1LaserPeriodTicks = 3;
        public const int Ex1OpeningWarmupMs = Ex1FirstCircleMs + Ex1CircleStartMs + 700;
        public const int Ex1CloneWarmupMs = 1600;
        public const int Ex1CrystalRadius = 8;
        public const int Ex1A14 = 3114, Ex1E39 = 3239, Ex1E40 = 3240, Ex1E41 = 3241, Ex1E42 = 3242, Ex1E43 = 3243, Ex1E44 = 3244, Ex1E45 = 3245;

        public static readonly ErgonRules.Act[] ActsEx01 =
        {
            // A13 attack_ex_0_00 1900, f1@400 f4@1060 f12@1800 -> E23 (§3-0-1); [UNINTERRUPTIBLE] on every EX0 act
            ErgonRules.NewAct(Ex0A13, "ergon3_attack_ex_0_00", "조화를 이룬 자", "400 80x2 500 80x2 100 80 100x5", false, true),
            // E23 attack_ex_0_01 2300, inner (12,13,1000) -> left by T3 CHECK TIME 3000 after f9@1800 (§3-0-2)
            ErgonRules.NewAct(Ex0E23, "ergon3_attack_ex_0_01", "조화를 이룬 자", "200x2 400 100x5 500 100x5 100x2000", false, true),
            // E24 attack_ex_0_02 2800, f4@1240 f6@1420 f8@1700 f11@2700 -> E25 (§3-0-3)
            ErgonRules.NewAct(Ex0E24, "ergon3_attack_ex_0_02", "조화를 이룬 자", "80x2 1000 80x2 100 200 80 100x2 800 100", false, true),
            // E25 attack_ex_0_03 2460, f1@100 f5@1080 f13@2380 -> E26 (§3-0-4)
            ErgonRules.NewAct(Ex0E25, "ergon3_attack_ex_0_03", "조화를 이룬 자", "100 200x2 500 80x2 200 80x3 500 80 200 80", false, true),
            // E26 attack_ex_0_04 1620, inner (8,11,1000) -> left by T2 (3500 x 4 + 2000) (§3-0-5)
            ErgonRules.NewAct(Ex0E26, "ergon3_attack_ex_0_04", "조화를 이룬 자", "200 80x2 300x2 80x2 100x5 100x4000", false, true),
            // E27 attack_ex_0_05 20000, f39@16800 Update_Action_Num (§3-0-6)
            ErgonRules.NewAct(Ex0E27, "ergon3_attack_ex_0_05", "조화를 이룬 자",
                "300 120 400 80x2 800 80x2 100 300 200 100x2 2000 100x3 800 100 400x2 200 80x5 120 7000 100 80x3 100 1500 100x6 3000", false, true),
            // A14 attack_ex_1_00 3840, f1@100 f11@1440 f30@3740 -> E39 (§3-1-1); only A14 is [UNINTERRUPTIBLE]
            ErgonRules.NewAct(Ex1A14, "ergon3_attack_ex_1_00", "조화를 이룬 자", "100 80x2 500 80x2 120x3 80x2 500 100x19", false, true),
            // E39 attack_ex_1_01 5760, f3@380 f7@2640 f9@2820 f14@5700 -> E40 (§3-1-2)
            ErgonRules.NewAct(Ex1E39, "ergon3_attack_ex_1_01", "조화를 이룬 자", "80 200 100 80x2 2000 100x2 80 100 500 80 200 2000 60"),
            // E40 attack_ex_1_02 640 LOOP -> left by T2 (the rune leaves Shot) (§3-1-3)
            ErgonRules.NewAct(Ex1E40, "ergon3_attack_ex_1_02", "조화를 이룬 자", "160x4", true),
            // E41 attack_ex_1_03 4900, f4@320 f7@1500 f21@4820 -> E42 (§3-1-4)
            ErgonRules.NewAct(Ex1E41, "ergon3_attack_ex_1_03", "조화를 이룬 자", "80x4 100 1000 80x3 200 100x7 2000 100 80x3"),
            // E42 attack_ex_1_04 640 LOOP -> left by T2 CHECK TIME 9000 (§3-1-5)
            ErgonRules.NewAct(Ex1E42, "ergon3_attack_ex_1_04", "조화를 이룬 자", "160x4", true),
            // E43 attack_ex_1_05 2640, f6@1480 f13@2560 -> E44 (§3-1-6)
            ErgonRules.NewAct(Ex1E43, "ergon3_attack_ex_1_05", "조화를 이룬 자", "100x3 1000 100 80x2 400 60 80x2 300 80x2"),
            // E44 attack_ex_1_06 480 LOOP -> left by T2 CHECK TIME 10000 (§3-1-7)
            ErgonRules.NewAct(Ex1E44, "ergon3_attack_ex_1_06", "조화를 이룬 자", "120x4", true),
            // E45 attack_ex_1_07 5040, f11@1880 Update_Action_Num, f13@2040 (§3-1-8)
            ErgonRules.NewAct(Ex1E45, "ergon3_attack_ex_1_07", "조화를 이룬 자", "120 80x4 200 80x3 400 600 80x2 3000"),
        };
    }

    // obj kinds of EX 0 / EX 1 (320-359). Fields: Cur = state, Cnt = state start tick (unless noted), P = ARG / vars (x 100)
    public static partial class ErgonP3Obj
    {
        public const int Ex0Storm = 320;      // bullet emitter rows (bullet_1 109120197 pairs / line creator 109120530 volleys): see the comment block
        public const int Ex0Staff = 321;      // 109123541 attack_ex_0_staff (display): Cur 0 Start (980) / 1 Spin (at the boss) / 2 Last (f3@400 DESTROY)
        public const int Ex0Warn = 322;       // 109119024 first_attack_warning: P0 target id, P1 Following_Time 4000, P2 time to E24 frame 8; use the slam footprint
        public const int Ex0Dummy1 = 323;     // 109119028 bulletdummy_1: P0 Point_Num_Max, P1 Start_Angle, P2 End_Angle; Cnt = shots
        public const int Ex0Avatar = 324;     // 109119027 attack_ex_0_avatar_0: P0 Dash_Angle, P1 Loop_Time, P2 Distance, P3 / P4 dash start; Cur 0 Start / 1 Loop / 2 Attack
        public const int Ex0LineCreator = 325; // 109120530 attack_ex_0_line_creater: P0 Line_Angle, P1 Warning_Time, P2 First, P3 Second, P4 Line_Distance, P5 Unit, P6 Max, P7 Dash; Aux bits 1 lines + volley, 2 middle line
        public const int Ex0Ring = 326;       // 109119283 timebomb_ring: P0 TimeBomb_Time, P1 Circle_In_Scale, P2 Start_Delay, P3 Following; out = in x 1.5; Cur 0 Start / 1 Loop / 2 Boom
        public const int Ex0SafeZone = 327;   // 109120528 invincible_object: P0 Size, P1 Crack_Time, P2 / P3 target, P4 / P5 start, P6 guide y; Cur 0 Pre / 1 Start / 2 Loop / 3 End
        public const int Ex0Grab = 328;       // 109120529 invincible_grab: P0 Invincible_Time; Aux = owner id + 1; Cur 0 Start / 1 Loop / 2 Off
        public const int Ex0Bomb = 329;       // 109122907 timebomb_ex_0: P0 TimeBomb_Time 20000, P1 Circle_Scale 1000; Cur 0 Start / 1 Loop / 2 Boom
        public const int Ex1Rune = 340;       // 109119297 rune_followobject: Cur 0 Basic / 1 Move_0 / 2 Shot / 3 Move_1; P0 / P1 move from, P2 / P3 move to; Aux bits 1 water rune shown, 2 rain lines made
        public const int Ex1Clone75 = 341;    // 109119302 clone_followobject_75: P0 Rune_Scale, P1 Start_Angle, P2 Move_Distance, P3 / P4 from, P5 / P6 to; Cur 0 Basic / 1 Shot / 2 Move; Aux 1 = shot done
        public const int Ex1Clone50 = 342;    // 109119305 clone_followobject_50: as Clone75; Cur 2 = End (2000 ms)
        public const int Ex1Laser = 343;      // 109120192 rune_laser: P0 RPM (x 0.01 applied), P1 Move_Time, P2 / P3 centre, P4 radius, P5 start angle (engine deg), P6 length, P7 warmup ms; Aux = rune + 1; Cur 0 on / 1 End
        public const int Ex1RainLine = 344;   // 109119298 attack_ex_1_rain_line: P0 Angle, P1 / P2 from; Cur 0 Start / 1 Loop / 2 End
        public const int Ex1Animal = 345;     // 109120527 attack_ex_1_animal: P0 Move_Time, P1 Speed, P2 Start_Angle, P3 Last_Angle, P4 angle now, P5 / P6 speed x / y; Aux = circle + 1; Cur 0 Start / 1 Move / 2 End
        public const int Ex1BulletMgr = 346;  // 109119304 attack_ex_1_bulletmanager: Cnt = Map_Num
        public const int Ex01First = 320, Ex01Last = 359;
    }

    public partial class RaidSimulation
    {
        // ---------------- dispatch (ErgonP3Ex.cs) ----------------
        bool ErgonP3Ex01Step(int id, ErgonRules.Act d, double e, double pe)
        {
            switch (id)
            {
                case ErgonP3Rules.Ex0A13: Ex0StepA13(d, e, pe); return true;
                case ErgonP3Rules.Ex0E23: Ex0StepE23(d, e, pe); return true;
                case ErgonP3Rules.Ex0E24: Ex0StepE24(d, e, pe); return true;
                case ErgonP3Rules.Ex0E25: Ex0StepE25(d, e, pe); return true;
                case ErgonP3Rules.Ex0E26: Ex0StepE26(d, e, pe); return true;
                case ErgonP3Rules.Ex0E27: Ex0StepE27(d, e, pe); return true;
            }

            return Ex1Step(id, d, e, pe);
        }

        void ErgonP3Ex01Enter(int id)
        {
            switch (id)
            {
                case ErgonP3Rules.Ex0A13: Ex0EnterA13(); return;
                case ErgonP3Rules.Ex0E23: Ex0EnterE23(); return;
                case ErgonP3Rules.Ex0E24: Ex0EnterE24(); return;
                case ErgonP3Rules.Ex0E26: Ex0EnterE26(); return;
                case ErgonP3Rules.Ex0E27: Ex0EnterE27(); return;
            }

            Ex1Enter(id);
        }

        int ErgonP3Ex01ObjStep(int i, int k) // 1 keep, 0 kill, -1 not mine
        {
            if (k < ErgonP3Obj.Ex01First || k > ErgonP3Obj.Ex01Last)
            {
                return -1;
            }

            int b = i * ErgonObjRules.Stride;
            bool keep;

            switch (k)
            {
                case ErgonP3Obj.Ex0Storm: keep = Ex0StormStep(i, b); break;
                case ErgonP3Obj.Ex0Staff: keep = Ex0StaffStep(i, b); break;
                case ErgonP3Obj.Ex0Warn: keep = Ex0WarnStep(i, b); break;
                case ErgonP3Obj.Ex0Dummy1: keep = Ex0Dummy1Step(i, b); break;
                case ErgonP3Obj.Ex0Avatar: keep = Ex0AvatarStep(i, b); break;
                case ErgonP3Obj.Ex0LineCreator: keep = Ex0LineCreatorStep(i, b); break;
                case ErgonP3Obj.Ex0Ring: keep = Ex0RingStep(i, b); break;
                case ErgonP3Obj.Ex0SafeZone: keep = Ex0SafeZoneStep(i, b); break;
                case ErgonP3Obj.Ex0Grab: keep = Ex0GrabStep(i, b); break;
                case ErgonP3Obj.Ex0Bomb: keep = Ex0BombStep(i, b); break;
                default: keep = Ex1ObjStep(i, b, k); break;
            }

            return keep ? 1 : 0;
        }

        // ---------------- small helpers ----------------
        static double ExRad(double deg) => deg * Math.PI / 180.0;

        // getAngle(x1, y1, x2, y2, dir) = atan2(-(y2 - y1), (x2 - x1) dir) in degrees (no y rate)
        static float ExGetAngle(float x1, float y1, float x2, float y2, int dir) => (float)(Math.Atan2(-(y2 - y1), (x2 - x1) * dir) * 180.0 / Math.PI);

        // a point relative to the boss: x by its facing
        Vector2 ExBossRel(float ox, float oy)
        {
            var s = ErgonBossPx;
            return new Vector2(s.x + ErDir * ox, s.y + oy);
        }

        void ExFaceTo(float x)
        {
            float bx = ErgonBossPx.x;

            if (Math.Abs(x - bx) > .01f)
            {
                ErgonAiVar[ErgonRules.VFacing] = x > bx ? 1 : -1; // SET DIRECTION TO CHECKUP
            }
        }

        void ExState(int i, int s)
        {
            if (i < 0)
            {
                return;
            }

            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cur] = s;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
        }

        double ExStMs(int i) => (TickIndex - ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cnt]) * 1000.0 / 60.0;

        bool ExRowIs(int i, int kind) => i >= 0 && i < ErgonObjRules.Cap && ErgonObjKind(i) == kind;

        // a time point crossed this tick (pe = e - one tick carries float noise: compare with an epsilon as ErFrame / ErEvery do)
        static bool ExAt(double at, double e, double pe) => e >= at - 1e-6 && pe < at - 1e-6;

        static int ExTicks(double ms) => (int)Math.Ceiling(ms * 60.0 / 1000.0 - 1e-6);

        Vector2 ExClampRoom(float x, float y)
        {
            var g = ErgonRoomGeo;
            return new Vector2(Mathf.Clamp(x, g.MinX, g.MaxX), Mathf.Clamp(y, g.MinY, g.MaxY));
        }

        // the move target 109119013 of this act (P0 = attack id), or any live one (attackId < 0)
        int ExMoveTarget(int attackId) => attackId < 0 ? ErgonP3Find(ErgonP3Obj.MoveTarget) : ErgonP3Find(ErgonP3Obj.MoveTarget, attackId);

        // ================================================================ EX 0 ================================================================

        // A13 ON SET ACTION: NEUTRALIZE LIMIT 1 (not built), move_target MAP (rr(450,1050), rr(200,400)); f0 NOTICE MainPattern_0 + VO_SKILL_13_1
        void Ex0EnterA13()
        {
            SpawnErgonMoveTarget(ErRr(450, 1050), ErRr(200, 400), ErgonP3Rules.Ex0A13);
            Emit("ErgonP3ExNotice", Boss.Position, 0, -1); // <7::Ergon_Phase_3_MainPattern_0>
        }

        void Ex0StepA13(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 1, e, pe))
            {
                int mt = ExMoveTarget(ErgonP3Rules.Ex0A13);

                if (mt >= 0)
                {
                    ExFaceTo(ErgonObjX(mt));
                    ErgonMoveTo(d, 1, 7, new Vector2(ErgonObjX(mt), ErgonObjY(mt)), 1); // f1-7 ACCEL, R_ERGON_3RD_DASH
                }
            }

            if (ErFrame(d, 12, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.Ex0E23, false); // T4
            }
        }

        // E23 f0 T0: timebomb_line x 2 MAP (775, y - 550) / (775, y + 350) ARG (5000, 300, 0, 500); First_Angle = rr(0, 120) -> VA
        void Ex0EnterE23()
        {
            var s = ErgonBossPx;
            SpawnErgonTbLine(775, s.y - 550, -1, 5000, 300, 0, 500);
            SpawnErgonTbLine(775, s.y + 350, -1, 5000, 300, 0, 500);
            ErgonAiVar[ErgonRules.VA] = ErRr(0, 120);
        }

        void Ex0StepE23(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var s = ErgonBossPx;
            int dir = ErDir;

            if (ErFrame(d, 1, e, pe))
            {
                var at = ExBossRel(100, -110); // T4 staff 109123541 (100, -110)
                ExState(ErgonSpawn(ErgonP3Obj.Ex0Staff, at.x, at.y, dir, Array.Empty<float>()), 0);
            }

            // f3@800 T1: 109119025 (0, -100) ARG (10, 60, A); +200 (10, 80, A + 30); +400 (10, 120, A + 60); TIME_BULLET_EX_CAST_01
            float a = v[ErgonRules.VA];

            for (int k = 0; k < 3; k++)
            {
                double at = d.Start[3] + 200 * k;

                if (ExAt(at, e, pe))
                {
                    SpawnErgonRingFixed(s.x, s.y - 100, 0, dir, 10, k == 0 ? 60 : k == 1 ? 80 : 120, a + 30 * k);
                }
            }

            if (ErFrame(d, 9, e, pe))
            {
                // T2: GET TARGET RANDOM 1 character -> first_attack_warning (target x, MAP 524) FOLLOWING TARGET 1 0 0; T3 (CHECK TIME 3000) on
                var one = new PlayerState[1];

                if (ErgonP3RandomTargets(one, 1) > 0)
                {
                    var px = ErgonPx(one[0].Position);
                    var slam = ErgonRules.Get(ErgonP3Rules.Ex0E24);
                    ErgonSpawn(ErgonP3Obj.Ex0Warn, px.x, 524, 1, one[0].Id, 4000,
                        ErgonP3Rules.Ex0SlamWaitMs + slam.Start[8]);
                }

                v[ErgonRules.VB] = TickIndex;
            }

            if (v[ErgonRules.VB] != 0 && TickIndex - v[ErgonRules.VB] >= ExTicks(ErgonP3Rules.Ex0SlamWaitMs))
            {
                BeginErgonAct(ErgonP3Rules.Ex0E24, false); // T3
            }
        }

        // E24 f0: VO_SKILL_13_2, z +120 (X1); T8 staff -> custom 1 (Last)
        void Ex0EnterE24()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP3Obj.Ex0Staff && ErgonObjField(i, ErgonObjRules.Cur) != 2)
                {
                    ExState(i, 2);
                }
            }
        }

        void Ex0StepE24(ErgonRules.Act d, double e, double pe)
        {
            int dir = ErDir;

            if (ErFrame(d, 4, e, pe))
            {
                // T1 TELEPORT to 109119024 (z MAP 900, X1); T3 timebomb_line x 2 MAP (x -+ 900, y) ARG (3000, 800, 90, 500)
                int w = ErgonP3Find(ErgonP3Obj.Ex0Warn);

                if (w >= 0)
                {
                    Boss.Position = ErgonAt(ExClampRoom(ErgonObjX(w), ErgonObjY(w)).x, ExClampRoom(ErgonObjX(w), ErgonObjY(w)).y);
                    ErgonAiVar[ErgonRules.VMoveOn] = 0;
                }

                var s = ErgonBossPx;
                SpawnErgonTbLine(s.x - 900, s.y, -1, 3000, 800, 90, 500);
                SpawnErgonTbLine(s.x + 900, s.y, -1, 3000, 800, 90, 500);
            }

            if (ErFrame(d, 6, e, pe))
            {
                // T2 R_ERGON_3RD_DASH_L_ST; bulletdummy_1 109119028 POS (0, 0, 0) ARG (16, 0, -30, 30) ([arg] 0..3 = Max, Radius_Max, Start, End)
                var s = ErgonBossPx;
                ErgonSpawn(ErgonP3Obj.Ex0Dummy1, s.x, s.y, dir, 16, -30, 30);
            }

            if (ErFrame(d, 8, e, pe))
            {
                // T4 SHAKING 4 250; T5 crystals RECT 900 x 200 ANGLE 90 -> B5 ADD STACK 30 + APPEND HIT (Attack_Ex_0_2: 125, down, lightning 미확인),
                //  B8 HP LOSS 3 x grade; T9 ON ATTACK SUCCESS: gauge -20 x n (< 4) / -5 x n (4)
                var s = ErgonBossPx;
                Emit("ErgonP3ExSlam", Boss.Position, 0, -1);

                foreach (var p in Players)
                {
                    if (ErgonCanHit(p) && CrystalInRect(p, s.x, s.y, 90, dir, ErgonP3Rules.Ex0SlamReach, ErgonP3Rules.Ex0SlamWidth, 0))
                    {
                        ErgonP3Hurt(-1, p, 125, 30, 3, 20, 5, "ergon3_attack_ex_0_2");
                    }
                }
            }

            if (ErFrame(d, 11, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.Ex0E25, false); // T7
            }
        }

        void Ex0StepE25(ErgonRules.Act d, double e, double pe)
        {
            int dir = ErDir;

            if (ErFrame(d, 1, e, pe))
            {
                var s = ErgonBossPx;
                ErgonMoveTo(d, 1, 3, new Vector2(s.x, s.y - 400), 1); // INTERP f1-3 OFFSET (0, -400) ACCEL
            }

            if (ErFrame(d, 5, e, pe))
            {
                // TREE_GROW / STAFF_WHOOSH; moon_0_dummy 109119281 (0, -100) ARG (-190, 10, 12, 300, 150, 1000);
                //  timebomb_line MAP (x, 350) ARG (3000, 100, 90, 500); avatar 109119027 MAP (50, 350) ARG (0, 2000, 1800, 1) (4th arg unbound)
                var s = ErgonBossPx;
                SpawnErgonFan(s.x, s.y - 100, 0, dir, -190, 10, 12, 300, 150, 1000, 5000);
                SpawnErgonTbLine(s.x, 350, -1, 3000, 100, 90, 500);
                Ex0SpawnAvatar(50, 350, 0, 2000, 1800);
            }

            if (ErFrame(d, 13, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.Ex0E26, false);
            }
        }

        // E26 Init_Route: Cycle rs(-1, 1) (VB), Route_0 rr(1, 4), Route_k = cycle(prev + Cycle, 1, 4) (X3) -> VC..VE; VA = Avatar_Num;
        //  f0 T3: VO_SKILL_13_3 + move_target MAP (775, 120) (time limit 10000)
        void Ex0EnterE26()
        {
            var v = ErgonAiVar;
            int cycle = ErHalf() ? -1 : 1, r = ErRr(1, 4);
            v[ErgonRules.VB] = cycle;

            for (int k = 0; k < 3; k++)
            {
                v[ErgonRules.VC + k] = r;
                r += cycle;
                r = r < 1 ? 4 : r > 4 ? 1 : r;
            }

            SpawnErgonMoveTarget(775, 120, ErgonP3Rules.Ex0E26);
        }

        static readonly float[] Ex0CornerX = { 150, 1650, 150, 1650 }, Ex0CornerY = { -50, -50, 500, 500 };
        static readonly int[] Ex0RandLo = { -40, -150, 25, 145 }, Ex0RandHi = { -35, -145, 30, 150 };

        void Ex0StepE26(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;

            if (ErFrame(d, 1, e, pe))
            {
                int mt = ExMoveTarget(ErgonP3Rules.Ex0E26);

                if (mt >= 0)
                {
                    ErgonMoveTo(d, 1, 5, new Vector2(ErgonObjX(mt), ErgonObjY(mt)), 1); // f1-5 ACCEL, STOP MOVE UNABLE POS
                }
            }

            // f8@1220 T7 (LIMIT 1): ERGON_3RD_CAST_01 + CastingAuraGlow_00 id Attack_0_Cast (client from the act frame)
            if (v[ErgonRules.VG] == 0 && ErEvery(e, pe, 3500, false))
            {
                // T1 CHECK TIME 3500: Avatar_Num <= 2 -> +1, avatar at the corner of Route_(n-1); else T1 off, T2 (CHECK TIME 2000) on
                if (v[ErgonRules.VA] <= 2)
                {
                    int n = ++v[ErgonRules.VA];
                    int c = v[ErgonRules.VC + n - 1] - 1;
                    float cx = Ex0CornerX[c], cy = Ex0CornerY[c];
                    int mt = ExMoveTarget(-1);
                    float ang = mt >= 0 ? ExGetAngle(cx, cy, ErgonObjX(mt), ErgonObjY(mt), 1) : ErRr(Ex0RandLo[c], Ex0RandHi[c]);
                    Ex0SpawnAvatar(cx, cy, ang, 2000, 1800);
                }
                else
                {
                    v[ErgonRules.VG] = TickIndex;
                }
            }

            if (v[ErgonRules.VG] != 0 && TickIndex - v[ErgonRules.VG] >= ExTicks(2000))
            {
                BeginErgonAct(ErgonP3Rules.Ex0E27, false); // T2
            }
        }

        // E27 f0: delete Attack_0_Cast, CastingAuraGlow_End_00 (client)
        void Ex0EnterE27()
        {
        }

        static readonly float[] Ex0ZoneOx = { -100, 100, -100, 100 }, Ex0ZoneOy = { -50, -50, 50, 50 };
        static readonly int[] Ex0ZoneXLo = { 100, 1300, 200, 1200 }, Ex0ZoneXHi = { 300, 1500, 400, 1400 }, Ex0ZoneYLo = { 100, 100, 400, 400 },
            Ex0ZoneYHi = { 200, 200, 500, 500 };

        void Ex0StepE27(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            int dir = ErDir;

            if (ErFrame(d, 2, e, pe))
            {
                SpawnErgonMoveTarget(775, 380, ErgonP3Rules.Ex0E27);
            }

            if (ErFrame(d, 3, e, pe))
            {
                // SET DIRECTION TO CHECKUP + INTERP TIME 1080 ACCEL to the move target (z 300, X1), VO_SKILL_13_4
                int mt = ExMoveTarget(ErgonP3Rules.Ex0E27);

                if (mt >= 0)
                {
                    ExFaceTo(ErgonObjX(mt));
                    ErgonMoveTo(d, 3, 3, new Vector2(ErgonObjX(mt), ErgonObjY(mt)), 1);
                    v[ErgonRules.VMoveB] = d.Start[3] + 1080;
                }
            }

            if (ErFrame(d, 11, e, pe))
            {
                // TIME_BULLET_APPEAR_01, SHAKING 5 500; timebomb_ring 109119283 x 3 (0, -100) ARG (4000, 260 / 400 / 600, 500, 0)
                var s = ErgonBossPx;

                foreach (int r in new[] { 260, 400, 600 })
                {
                    ExState(ErgonSpawn(ErgonP3Obj.Ex0Ring, s.x, s.y - 100, dir, 4000, r, 500, 0), 0);
                }
            }

            if (ErFrame(d, 18, e, pe))
            {
                // bullet_1 109120197 (0, -100): Angle rr(0, 360), Angle_Interval rs(-15, 15), Distance 100 + 15 per pair, 41 pairs every 30 ms,
                //  line_boom ARG (Angle, 50, 800) / (Angle + 180, 50, 800) -> the emitter rows; VO_SKILL_13_5
                var s = ErgonBossPx;
                int a0 = ErRr(0, 360), step = ErHalf() ? -15 : 15;
                Ex0SpawnStorm(0, s.x, s.y - 100, dir, a0, step, 82, 50, 800, 30);
            }

            // f19@5940 SHAKING 4 300; invincible_object 109120528 x 4 at +0 / 100 / 200 / 300 ms, FIX RIGHT, ARG (100, 5000, X, Y)
            for (int k = 0; k < 4; k++)
            {
                double at = d.Start[19] + 100 * k;

                if (ExAt(at, e, pe))
                {
                    var p0 = ExBossRel(Ex0ZoneOx[k], Ex0ZoneOy[k]);
                    float tx = ErRr(Ex0ZoneXLo[k], Ex0ZoneXHi[k]), ty = ErRr(Ex0ZoneYLo[k], Ex0ZoneYHi[k]);
                    float gy = ErHalf() ? -100 : 100; // Init_PreObject Spline_Y rs(-100, 100)
                    int z = ErgonSpawn(ErgonP3Obj.Ex0SafeZone, p0.x, p0.y, 1, 100, 5000, tx, ty, p0.x, p0.y, gy);
                    ExState(z, 0);
                }
            }

            if (ErFrame(d, 20, e, pe))
            {
                var s = ErgonBossPx;
                ExState(ErgonSpawn(ErgonP3Obj.Ex0Bomb, s.x, s.y - 100, 1, 20000, 1000), 0); // timebomb_ex_0 (0, -100), no ARG
            }

            if (ErFrame(d, 21, e, pe))
            {
                ErgonP3VoidManagerOff(); // T20: voidbullet_manager 109122932 (if any) -> custom 0 (ErgonP3Sphere.cs)
            }

            if (ErFrame(d, 31, e, pe))
            {
                int bomb = ErgonP3Find(ErgonP3Obj.Ex0Bomb);

                if (bomb >= 0 && ErgonObjField(bomb, ErgonObjRules.Cur) != 2)
                {
                    Ex0BombBoom(bomb); // 109122907 -> custom 1 (forced boom)
                }
            }

            if (ErFrame(d, 39, e, pe))
            {
                // Update_Action_Num + SHAKING 5 600 + judge 109123368 + Proc T7 / T18 off / T19 off; CastingForceEnd_03;
                //  invincible_grab 109120529 -> custom 1 (release); players HP LOSS APPENDAGE OFF (not built)
                ErgonP3ExEnd();

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (ErgonObjKind(i) == ErgonP3Obj.Ex0Grab && ErgonObjField(i, ErgonObjRules.Cur) != 2)
                    {
                        Ex0GrabOff(i);
                    }
                }
            }

            // f41@17000 VO_SKILL_13_6, TIME_BULLET_EX_WHOOSH_ST, NEUTRALIZE LIMIT 0 (not built)
            if (e >= d.TotalMs)
            {
                EndErgonAct(); // no next action -> the waiting action
            }
        }

        // ---------------- EX 0 objects ----------------

        // 109123541: Start 980 (f0-1 OFFSET -100 0 ACCEL; f2@900 -> Spin), Spin at the boss (POS TARGET 0 1 0), Last 480 (f3@400 DESTROY)
        bool Ex0StaffStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i);

            switch (cur)
            {
                case 0:
                    if (st >= 900)
                    {
                        ExState(i, 1);
                    }

                    return true;
                case 1:
                {
                    var s = ErgonBossPx;
                    ErgonSetRowPos(i, s.x, s.y + 1);
                    return ErgonObjMs(i) < 60000; // [parent dead] only
                }
                default:
                    return st < 400;
            }
        }

        // 109119024: follows the target's x for Following_Time 4000 (FOLLOWING TARGET 1 0 0) then REMOVE MOVE PARENT; [time limit] 10000
        bool Ex0WarnStep(int i, int b)
        {
            double age = ErgonObjMs(i);

            if (age < ErgonObjP(i, 1))
            {
                var p = ErgonP3PlayerById((int)Math.Round(ErgonObjP(i, 0)));

                if (p != null && !p.Departed)
                {
                    ErgonSetRowPos(i, ErgonPx(p.Position).x, ErgonObjY(i));
                }
            }

            return age < 10000;
        }

        // 109119028: CHECK TIME 10 (one per tick): Update_Angle rr(Start, End) / Reverse 180 + rr(Start, End) in turn, Shot_Y += 50 (-200 start),
        //  line_boom POS (0, MAP Shot_Y) ARG (angle, 300, 500); DESTROY when Point_Num >= Max
        bool Ex0Dummy1Step(int i, int b)
        {
            if (ErgonObjMs(i) < 10 - 1e-6)
            {
                return true;
            }

            int n = ++ErgonObj[b + ErgonObjRules.Cnt], max = (int)Math.Round(ErgonObjP(i, 0));
            int lo = (int)Math.Round(ErgonObjP(i, 1)), hi = (int)Math.Round(ErgonObjP(i, 2));
            float ang = ErRr(lo, hi) + (n % 2 == 0 ? 180 : 0);
            SpawnErgonLineBoom(ErgonObjX(i), -200 + 50 * n, 0, ErgonObj[b + ErgonObjRules.Dir], ang, 300, 500, 5000);
            return n < max;
        }

        // 109119027 (FIX RIGHT, ARG Dash_Angle, Loop_Time, Distance)
        void Ex0SpawnAvatar(float x, float y, float angle, float loopMs, float distance)
        {
            int i = ErgonSpawn(ErgonP3Obj.Ex0Avatar, x, y, Math.Abs(angle) > 90 ? -1 : 1, angle, loopMs, distance, x, y);
            ExState(i, 0);
        }

        // Start 880 (f10@800 -> Loop); Loop: on set the line creator 200 behind (X4) ARG (A, Loop_Time, 3000, 3000, 100, 60, 30, Distance);
        //  Loop_Time later -> Attack (80 200 600 60x3 500 60 = 1620): INTERP 280 .. 940 UNIFORM Distance along A; IS IN FRAME 2 (280 .. 880) circle
        //  r 95 vs crystals -> B3 stack +40 + APPEND HIT (Avatar.atk 50, down), B9 HP LOSS 4 x grade (X2: every tick); no gauge trigger; f7@1560 DESTROY
        bool Ex0AvatarStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i);
            float ang = ErgonObjP(i, 0);
            double r = ExRad(ang);

            switch (cur)
            {
                case 0:
                    if (st >= 800)
                    {
                        ExState(i, 1);
                        float lx = ErgonObjX(i) + 200 * (float)Math.Cos(r + Math.PI), ly = ErgonObjY(i) - 200 * (float)Math.Sin(r + Math.PI);
                        int c = ErgonSpawn(ErgonP3Obj.Ex0LineCreator, lx, ly, 1, ang, ErgonObjP(i, 1), 3000, 3000, 100, 60, 30, ErgonObjP(i, 2));
                        Emit("ErgonP3ExLine", ErgonAt(lx, ly), c, -1); // R_ERGON_3RD_LINE_ST
                    }

                    return true;
                case 1:
                    if (st >= ErgonObjP(i, 1))
                    {
                        ExState(i, 2);
                        ErgonSetP(i, 3, ErgonObjX(i));
                        ErgonSetP(i, 4, ErgonObjY(i));
                    }

                    return true;
                default:
                {
                    double u = Math.Max(0, Math.Min(1, (st - 280) / (940 - 280)));
                    float dist = ErgonObjP(i, 2) * (float)u;
                    float x = ErgonObjP(i, 3) + dist * (float)Math.Cos(r), y = ErgonObjP(i, 4) - dist * (float)Math.Sin(r);
                    ErgonSetRowPos(i, x, y);

                    if (st >= 280 && st < 880)
                    {
                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && CrystalInBand(p, x, y, 0, 95))
                            {
                                ErgonP3Hurt(i, p, 50, 40, 4, 0, 0, "ergon3_ex0_avatar", false);
                            }
                        }
                    }

                    return st < 1560;
                }
            }
        }

        // 109120530 (FIX RIGHT): 0 LINE_ST + warning BOX (Dash + 400) x 200 ROTATE Line_Angle, TIME Warning, POST 1500 (client);
        //  Warning (2000): ENERGY_BALL_MULTI, timebomb_line x 2 at +-(Line_Distance + 800) across ARG (First - 1000, 800, L, 1000), T2 CHECK TIME 50:
        //  31 line booms 60 px apart on the line, angle rs(L - 90, L + 90), ARG (angle, 500, 2000) -> the emitter rows;
        //  Warning + First (5000): middle timebomb_line at Dash x 0.5 along L ARG (2000, 100, L, 1000); 8000 DESTROY
        bool Ex0LineCreatorStep(int i, int b)
        {
            double age = ErgonObjMs(i);
            float l = ErgonObjP(i, 0), x = ErgonObjX(i), y = ErgonObjY(i);
            double r = ExRad(l);
            float warn = ErgonObjP(i, 1), first = ErgonObjP(i, 2);

            if ((ErgonObj[b + ErgonObjRules.Aux] & 1) == 0 && age >= warn)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 1;
                float across = ErgonObjP(i, 4) + 800; // Line_Distance + Line_Length

                for (int s = -1; s <= 1; s += 2)
                {
                    double q = ExRad(l + 90 * s);
                    SpawnErgonTbLine(x + across * (float)Math.Cos(q), y - across * (float)Math.Sin(q), -1, first - 1000, 800, l, 1000);
                }

                Ex0SpawnStorm(1, x, y, 1, l, ErgonObjP(i, 5), (int)Math.Round(ErgonObjP(i, 6)) + 1, 500, 2000, 50);
            }

            if ((ErgonObj[b + ErgonObjRules.Aux] & 2) == 0 && age >= warn + first)
            {
                ErgonObj[b + ErgonObjRules.Aux] |= 2;
                float mid = ErgonObjP(i, 7) * .5f;
                SpawnErgonTbLine(x + mid * (float)Math.Cos(r), y - mid * (float)Math.Sin(r), -1, 2000, 100, l, 1000);
            }

            return age < 8000;
        }

        // 109119283: Start (Start_Delay) -> Loop: 200 ms IMMEDIATE crystals touching the Out circle and >= In from the centre -> SLOW;
        //  50 ms normal bullets with In <= d <= Out -> Slow; TimeBomb_Time -> Boom f0: the same crystals -> timebomb_hold 2000 (no stack),
        //  gauge -20 (< 4) / -5 x Target_Num (4) (X5); slowed bullets in the band -> Stand; Boom 1160 -> DESTROY
        bool Ex0RingIn(int i, float px, float py)
        {
            float inn = ErgonObjP(i, 1), outer = inn * 1.5f, dx = px - ErgonObjX(i), dy = py - ErgonObjY(i), d2 = dx * dx + dy * dy;
            return d2 >= inn * inn && d2 <= outer * outer;
        }

        bool Ex0RingTouches(int i, PlayerState p)
        {
            float inn = ErgonObjP(i, 1);
            return CrystalInBand(p, ErgonObjX(i), ErgonObjY(i), inn, inn * 1.5f);
        }

        bool Ex0RingStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i), prev = st - 1000.0 / 60.0;

            switch (cur)
            {
                case 0:
                    if (st >= ErgonObjP(i, 2))
                    {
                        ExState(i, 1);
                    }

                    return true;
                case 1:
                    if (ErEvery(st, prev, 200, true))
                    {
                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && Ex0RingTouches(i, p))
                            {
                                ErgonP3Slow(p);
                            }
                        }
                    }

                    if (ErEvery(st, prev, 50, false))
                    {
                        Ex0SharedBullets(i, 1);
                    }

                    if (st >= ErgonObjP(i, 0))
                    {
                        ExState(i, 2);
                        int n = 0;

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && Ex0RingTouches(i, p))
                            {
                                if (ErgonP3TimeHold(p, 0)) n++;
                            }
                        }

                        if (n > 0)
                        {
                            ErgonP3ExGaugeMinus(20, 5 * n);
                        }

                        Ex0SharedBullets(i, 2);
                        Emit("ErgonP3TimeBoom", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 2, -1);
                    }

                    return true;
                default:
                    return st < ErgonP3Rules.TbBoomMs;
            }
        }

        // the shared 109119009 rows (ErgonP3Common.cs) under an EX 0 source: op 1 ring slow, 2 ring stand, 3 slow all, 4 slow in r 1000,
        //  5 delete all, 6 delete in r 100 (invincible_object)
        void Ex0SharedBullets(int src, int op)
        {
            float sx = ErgonObjX(src), sy = ErgonObjY(src);

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride;

                if (ErgonObj[b] != ErgonP3Obj.Bullet)
                {
                    continue;
                }

                int cur = ErgonObj[b + ErgonObjRules.Cur];
                float x = ErgonObjX(i), y = ErgonObjY(i), dx = x - sx, dy = y - sy;

                switch (op)
                {
                    case 1:
                        if (cur == 0 && Ex0RingIn(src, x, y)) ErgonObj[b + ErgonObjRules.Cur] = 1;
                        break;
                    case 2:
                        if (cur == 1 && Ex0RingIn(src, x, y) && !ErgonP3InAnyTimeBullet(x, y, ErgonObjP(i, 4)))
                            ErgonObj[b + ErgonObjRules.Cur] = 0;
                        break;
                    case 3:
                        if (cur == 0) ErgonObj[b + ErgonObjRules.Cur] = 1;
                        break;
                    case 4:
                        if (cur == 0 && dx * dx + dy * dy <= 1000f * 1000f) ErgonObj[b + ErgonObjRules.Cur] = 1;
                        break;
                    case 5:
                        ErgonKill(i);
                        break;
                    case 6:
                        if (dx * dx + dy * dy <= 100f * 100f) ErgonKill(i);
                        break;
                }
            }
        }

        // 109120528: Pre 1000 SPLINE to the target (X7) -> Start 660 (f10@600) -> Loop Crack_Time (100 ms: bullets in Distance 100 DESTROY)
        //  -> End 920: f0 the nearest crystal within 100 -> invincible_grab ARG 5000 on its owner; 100 ms bullets in 100 DESTROY; f9@840 DESTROY
        bool Ex0SafeZoneStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i), prev = st - 1000.0 / 60.0;

            switch (cur)
            {
                case 0:
                {
                    float sx = ErgonObjP(i, 4), sy = ErgonObjP(i, 5), mx = ErgonObjP(i, 2) - sx, my = ErgonObjP(i, 3) - sy;
                    var at = ExSpline(sx, sy, mx, my, mx * .5f, ErgonObjP(i, 6), st / 1000.0);
                    ErgonSetRowPos(i, at.x, at.y);

                    if (st >= 1000)
                    {
                        ErgonSetRowPos(i, ErgonObjP(i, 2), ErgonObjP(i, 3));
                        ExState(i, 1);
                        Emit("ErgonP3SafeZone", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 0, -1); // R_ERGON_3RD_MAGIC_CIRCLE
                    }

                    return true;
                }
                case 1:
                    if (st >= 600)
                    {
                        ExState(i, 2);
                    }

                    return true;
                case 2:
                    if (ErEvery(st, prev, 100, false))
                    {
                        Ex0SharedBullets(i, 6);
                    }

                    if (st >= ErgonObjP(i, 1))
                    {
                        ExState(i, 3);
                        Ex0ZoneGrab(i);
                    }

                    return true;
                default:
                    if (ErEvery(st, prev, 100, false))
                    {
                        Ex0SharedBullets(i, 6);
                    }

                    return st < 840;
            }
        }

        // End f0 T0: crystals within distance(o.x, o.y - o.z, t.x, t.y - t.z) <= 100 -> GET TARGET 1 DISTANCE LOW -> 109120529 on the owner
        void Ex0ZoneGrab(int i)
        {
            float x = ErgonObjX(i), y = ErgonObjY(i), best = float.MaxValue;
            PlayerState pick = null;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                float d2 = CrystalDistanceSquared(p, x, y);

                if (d2 <= ErgonP3Rules.SafeCrystalRadius * ErgonP3Rules.SafeCrystalRadius && d2 < best)
                {
                    best = d2;
                    pick = p;
                }
            }

            Emit("ErgonP3SafeZoneEnd", ErgonAt(x, y), pick != null ? 1 : 0, pick != null ? pick.Id : -1); // R_ERGON_3RD_CIRCLE_EXP

            if (pick == null)
            {
                return;
            }

            var at = ErgonPx(pick.Position);
            int g = ErgonSpawn(ErgonP3Obj.Ex0Grab, at.x, at.y + 1, 1, 5000);

            if (g >= 0)
            {
                ErgonObj[g * ErgonObjRules.Stride + ErgonObjRules.Aux] = pick.Id + 1;
                ExState(g, 0);
                // B0: BEGIN GRAB MAXTIME 5000, IMPROVED INVINCIBLE TIME 5000 + 3000, HIT EFFECT OFF (SET ALPHA 0, TELEPORT 0.6 x height: client)
                pick.Invulnerable = Math.Max(pick.Invulnerable, (5000 + 3000) / 1000f);
                pick.StunTime = Math.Max(pick.StunTime, 5000 / 1000f);
            }
        }

        // 109120529: Start 900 (f14@840 -> Loop), Loop: CHECK TIME 50 dungeonTime >= End_Time (creation + Invincible_Time) -> Off;
        //  Off 740: f0 IMPROVED INVINCIBLE REMOVE ALL + END GRAB on the owner, f9@660 DESTROY
        bool Ex0GrabStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i), prev = st - 1000.0 / 60.0;
            var p = ErgonP3PlayerById(ErgonObj[b + ErgonObjRules.Aux] - 1);

            if (p != null && cur != 2)
            {
                var at = ErgonPx(p.Position);
                ErgonSetRowPos(i, at.x, at.y + 1); // SET MOVE PARENT WITH AXIS
            }

            switch (cur)
            {
                case 0:
                    if (st >= 840)
                    {
                        ExState(i, 1);
                    }

                    return true;
                case 1:
                    if (ErEvery(st, prev, 50, false) && ErgonObjMs(i) >= ErgonObjP(i, 0))
                    {
                        Ex0GrabOff(i);
                    }

                    return true;
                default:
                    return st < 660;
            }
        }

        void Ex0GrabOff(int i)
        {
            ExState(i, 2);
            var p = ErgonP3PlayerById(ErgonObjField(i, ErgonObjRules.Aux) - 1);

            if (p != null)
            {
                p.Invulnerable = 0; // IMPROVED INVINCIBLE ... REMOVE ALL
                p.StunTime = 0;     // END GRAB STATE 0
            }
        }

        // 109122907: Start 1920 (960 480 60x8; f1@960 IS IN FRAME 1 (960 .. 1440): normal bullets -> Slow, BANISH_ST + radial blur; f9@1860 -> Loop),
        //  Loop: 50 ms normal bullets within Circle_Scale 1000 -> Slow; TimeBomb_Time (or E27 f31) -> Boom
        bool Ex0BombStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i), prev = st - 1000.0 / 60.0;

            switch (cur)
            {
                case 0:
                    if (st >= 960 && st < 1440)
                    {
                        if (ExAt(960, st, prev))
                        {
                            Emit("ErgonP3ExBanish", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 3000, -1); // INOUT RADIAL BLUR 3000
                        }

                        Ex0SharedBullets(i, 3);
                    }

                    if (st >= 1860)
                    {
                        ExState(i, 1);
                    }

                    return true;
                case 1:
                    if (ErEvery(st, prev, 50, false))
                    {
                        Ex0SharedBullets(i, 4);
                    }

                    if (st >= ErgonObjP(i, 0))
                    {
                        Ex0BombBoom(i);
                    }

                    return true;
                default:
                    return st < 1080; // f9@1080 DESTROY
            }
        }

        // Boom f0: every damage-enabled crystal (X6) -> stack +100 + timebomb_hold 2000; Ex_On: gauge -100 (< 4) / -25 x Target_Num (4) (X5);
        //  bullets 109119009 / 109119301 / 109119010 DESTROY (the shared rows of kind Bullet and every spawned emitter bullet)
        void Ex0BombBoom(int i)
        {
            ExState(i, 2);
            int n = 0;

            foreach (var p in Players)
            {
                if (ErgonCanHit(p) && !PlayerInvulnerable(p))
                {
                    ErgonP3TimeHold(p, 100);
                    n++;
                }
            }

            if (n > 0)
            {
                ErgonP3ExGaugeMinus(100, 25 * n);
            }

            Ex0SharedBullets(i, 5);

            for (int s = 0; s < ErgonObjRules.Cap; s++)
            {
                if (ErgonObjKind(s) == ErgonP3Obj.Ex0Storm)
                {
                    Ex0StormDeleteSpawned(s);
                }
            }

            Emit("ErgonP3TimeBoom", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 3, -1); // TIME_BULLET_EX_EXP_ST
        }

        // X7: P(u) = S + 2(1-u)u C + u^2 M, C = 2 G - M / 2 (G = guide, M = move, both from S)
        static Vector2 ExSpline(float sx, float sy, float mx, float my, float gx, float gy, double u)
        {
            u = Math.Max(0, Math.Min(1, u));
            double cx = 2 * gx - mx / 2.0, cy = 2 * gy - my / 2.0;
            return new Vector2((float)(sx + 2 * (1 - u) * u * cx + u * u * mx), (float)(sy + 2 * (1 - u) * u * cy + u * u * my));
        }
    }
}
