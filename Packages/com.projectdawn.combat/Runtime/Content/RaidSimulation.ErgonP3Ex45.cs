#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈 EX4 (slot 17) + EX5 (slot 18) (Research/ergon-extreme-20261211/p3/sec-B3-ex.md §3-4, §3-5).
    //  EX4: A17 Attack_Ex_4_00 -> E52 (bead #0, cast Ex40 7000) -> E53 (bead #1, cast Ex41 7000) -> E54 (final bead, cast Ex42 4000, union ring
    //   bullets, LastUnionDown -> boom <= 400 + outer wave >= 300) ; avatar manager 109122916 runs First_Route (A17 f1) and Second_Route (E53 f1)
    //   of routes 0..3 (laser avatars 109122910 / 109122913, rotating lasers 109122914 + ring 109122915, 109123560 + 3 rings 109123561).
    //   Update_Action_Num (ErgonP3ExEnd) at E54 f28 @10420; the act ends at 11580.
    //  EX5: A18 -> E59 -> E60 (loop) -> E61 -> E60 -> E61 -> E62 -> E63 -> E64; meteor field 109122936 (Loop / Calling / End), meteors
    //   109119288 + 109119289 (slowed x20 inside a time line), time bullet 109122935 -> time line 109119282 (shared TbLine row moved by the
    //   bullet row), avatar 109122934 fans, staff 109123367 bullet rain, red floor 109123374 -> 109123373 (+ effect / mask 109123548 /
    //   109123556 drawn by one row). Update_Action_Num at E64 f6 @1080.
    //  Act times use the ms of the original frames with the inner loops expanded (sec §3-4-1 / §3-5-1), never the expanded frame index.
    //  Cast ids (ErgonCastName, 300 + the string key number): 340 <7::Ergon_phase_3_Casting_Ex40> "첫 번째 흐름", 341 <..._Ex41> "두 번째 흐름",
    //   342 <..._Ex42> "마지막 흐름". TARGET CASTING n -> NEXT BEHAVIOR at cast start + n (미확인 §6-4 #1: the derived reading).
    //  PROJECT RULES / readings (flagged):
    //   P45-1 SET TOP PARENT = the boss is the parent: avatars outlive the manager, lasers outlive their avatar / ring (they follow it while it
    //         lives, then stay) -- this replaces the spec §3-4-3 sentence "레이저도 함께 사라진다" (§6-4 #2) and gives Route_1 avatar_3 its full
    //         Shot 10000 after the manager's 3000 ms DESTROY (§6-4 #3).
    //   P45-2 avatar_1 Shot_Y: the unconditional [DO BEHAVIOR] ME 1 after END IF is read literally -> End_1 at the shot start (no X move; §6-4 #2).
    //   P45-3 the laser rect (2000 x 100, POS OFFSET -50) turns with SET CUSTOM ROTATE (as B2's time line; §6-4 #9); laser hits every 200 ms
    //         re-hit (no LAST ATTACKSUCCESSES filter); Start window 600 .. 1740 (IMMEDIATE from the f10 enable), Loop from 1740 until Laser_Time.
    //   P45-4 avatar_3 ring revolution: + RPM = the angle grows (positive = up on screen); RPM x 6 deg/s from the rotate act f5 (530 ms); sign 미확인.
    //   P45-5 bead / union-fan / avatar fans: one bullet per sim tick (the shared generator rule); Shot_1_1 timer counts from its CHECK TIME 300
    //         enable -> volleys at 900, 1500, ...; Union = linear 1200 ms to the final bead (SPLINE GUIDE not modelled).
    //   P45-6 LastUnionLoop CHECK TIME EX 250 REPEAT 6 IMMEDIATE = 6 volleys (0, 250 .. 1250) (6 vs 7 미확인 §6-4 #5).
    //   P45-7 boom FRAME SET 0-3 = 4 hits (re-hit each frame, §6-4 #6); DISTANCE = the floor ellipse (ErgonEngineDistance) from the crystal (x, y + 1).
    //   P45-8 rr(a, b) with a > b draws from b..a (B2's rule; rr(120, 70) §6-4 #7).
    //   P45-9 E60 with no time-bullet holder at an Attack_Num check (bullet gone / holder down) leaves to E61 as if Attack_Num >= Max
    //         (the literal reading loops forever; §6-4 #8); one holder -> + 1 per fan frame.
    //   P45-10 floor rect anchor: the floor point is one end, the rect runs Width along Attack_Angle and Height across centred (spec reading
    //         §3-5-7, §6-4 #9); T2 every 400 ms re-hits, the 7000 ms tick hits before T7 destroys (trigger order).
    //   P45-11 boss DELAY DO BEHAVIOR 4000 (floor manager) survives the action change (the spec timeline places it at E59 f1 + 4000).
    //   P45-12 meteor fall: the remaining InterTime runs continuously (x 1/20 while slowed); the time line's T4 100 ms check slows the meteor
    //         body's screen point (x, y - z); Meteor_Slow T7 50 ms returns it when no time circle / line holds it.
    //   P45-13 time bullet axis 1 follows the target's ground y (the TARGET -z / z follow of a grounded player = y).
    //   P45-14 the move targets 109119013 / 109122912, the bead avatar's hit-less loop and the floor manager 109123374 (dummy) have no
    //         row except the bead avatar (display); the manager's spawns happen at once.
    //  미확인 (not built): [lightning] of boom.atk (no project mechanism -- status effects are a core item), HP LOSS APPENDAGE k (core keeps
    //   HP_Loss_Grade only), CHANGE FLOATING HEIGHT (client z), SET NEUTRALIZE LIMIT 0 at E54 f30 / E64 f8 (core), Bullet_Time of the shared
    //   bullet (staff ARG 8000: ErgonP3Common does not read P2), Chase_On 1 avatars (no route uses it), Route_4 (unreachable).
    //  State: ErgonP2Var 144-159 EX4, 160-175 EX5 (scratch, cleared at the EX start); ErgonAiVar VA (dash y) / VB (cast pending).
    public static partial class ErgonP3Rules
    {
        public const int Ex4A = 3117, Ex4E52 = 3252, Ex4E53 = 3253, Ex4E54 = 3254;
        public const int Ex5A = 3118, Ex5E59 = 3259, Ex5E60 = 3260, Ex5E61 = 3261, Ex5E62 = 3262, Ex5E63 = 3263, Ex5E64 = 3264;
        public const int Ex4FallMs = 1100, Ex4Drop = 450, Ex4InnerRadius = 400;
        public const int Ex5FloorIntroMs = 3000, Ex5FloorPulseMs = 400, Ex5FloorLifeMs = 7000;
        public const int CastEx40 = 340, CastEx41 = 341, CastEx42 = 342;
        // EX scratch (ErgonP2Var): rows are stored as row + 1 with the born tick
        public const int P45First = 144, P45Second = 145, P45Bead0 = 146, P45Bead0Born = 147, P45Bead1 = 148, P45Bead1Born = 149,
            P45Final = 150, P45FinalBorn = 151;
        public const int P45Route = 160, P45AttackNum = 161, P45Target = 162, P45Field = 163, P45FieldBorn = 164, P45Tb = 165, P45TbBorn = 166,
            P45Avatar = 167, P45AvatarBorn = 168, P45Staff = 169, P45StaffBorn = 170, P45FloorAt = 171;
        public const int Ex5AttackMax = 4, Ex5RouteMax = 2; // o:Attack_Ex_5_Attack_Max, o:Attack_Ex_5_Route_Max (p3-raw-nonani 337)
        public const int Ex4CastMs = 7000, Ex4LastCastMs = 4000;

        public static readonly ErgonRules.Act[] ActsEx45 =
        {
            // A17 attack_ex_4_00 2540: f1 @500 manager First_Route, f12 @2460 -> E52
            ErgonRules.NewAct(Ex4A, "ergon3_attack_ex_4_00", "조화를 이룬 자", "500 100x6 300 100 80x2 800 80", hold: true),
            // E52 attack_ex_4_01 (inner (21,24,999)): f1 @200 dash, f7 @1120 RIGHT, f9 @1620 bead #0, f13 @2480 Shot_0, f20 @3100 cast 7000 -> E53 @10100
            ErgonRules.NewAct(Ex4E52, "ergon3_attack_ex_4_01", "조화를 이룬 자", "200 80x2 400 80x2 200 100 400 60 600 100x2 80x4 100x4 100x4000", hold: true),
            // E53 attack_ex_4_02 (inner (31,34,999)): f1 @120, f7 @600, f8 @900 dash, f16 @1540 LEFT, f19 @2240 bead #1, f23 @3100 shots, f29 @3620 cast -> E54 @10620
            ErgonRules.NewAct(Ex4E53, "ergon3_attack_ex_4_02", "조화를 이룬 자", "120 80x6 300 80x8 200 100 400 60 600 100x2 80x4 100x4 100x4000", hold: true),
            // E54 attack_ex_4_03 11580 (inner (9,14,3)): f1 @1000 dash, f6 @1920 final bead + cast 4000, f17 @7080 down, f28 @10420 Update_Action_Num
            ErgonRules.NewAct(Ex4E54, "ergon3_attack_ex_4_03", "조화를 이룬 자",
                "1000 80x2 600 80x2 100 200 1000 150x24 200 60 80 40 80 100 2000 100x2 80x3 600 80x2 1000", hold: true),
            // A18 attack_ex_5_00 3140: f1 @400 dash, f14 @2540 meteor field, f19 @3040 -> E59
            ErgonRules.NewAct(Ex5A, "ergon3_attack_ex_5_00", "조화를 이룬 자", "400 80x2 800 80x2 100x3 80x4 400 100x6", hold: true),
            // E59 attack_ex_5_01 3800: f1 @600 time bullet (+ DELAY 4000 floor), f14 @2140 x -80, f16 @2740 x -600 + avatar, f28 @3740 -> E60
            ErgonRules.NewAct(Ex5E59, "ergon3_attack_ex_5_01", "조화를 이룬 자", "600 120x12 100x2 500 80x10 100x2 60", hold: true),
            // E60 attack_ex_5_02 2940 LOOP: f0 / f6 Attack_Num check, f1 / f8 avatar attack, f3 @1100 / f10 @2520 fans
            ErgonRules.NewAct(Ex5E60, "ergon3_attack_ex_5_02", "조화를 이룬 자", "500x2 100 80x4 500x2 100 80x4 100", true, true),
            // E61 attack_ex_5_03 7220 (inner (15,16,5)): f3 @600 Calling, f11 @1400 Chase_Off, f21 @5320 Loop + bullet destroy, f22 @5820, f31 @6720
            ErgonRules.NewAct(Ex5E61, "ergon3_attack_ex_5_03", "조화를 이룬 자", "100x2 400 80x4 120x5 200x3 200x12 200x4 500 100x9 500", hold: true),
            // E62 attack_ex_5_04 (inner (8,13,100)): f2 @200 dash, f7 @920 staff, +1000 floor (vertical), +8000 -> E63 @8920
            ErgonRules.NewAct(Ex5E62, "ergon3_attack_ex_5_04", "조화를 이룬 자", "100x2 80x2 400 80x2 500 120x606", hold: true),
            // E63 attack_ex_5_05 6620 (inner (14,15,10)): f0 staff End, f3 @1000 Calling, f11 @1800 Chase_Off, f16 @6560 -> E64
            ErgonRules.NewAct(Ex5E63, "ergon3_attack_ex_5_05", "조화를 이룬 자", "500 100 400 80x4 120x7 200x22 60", hold: true),
            // E64 attack_ex_5_06 2240: f0 field End + avatar destroy, f6 @1080 Update_Action_Num + mask destroy, end -> idle
            ErgonRules.NewAct(Ex5E64, "ergon3_attack_ex_5_06", "조화를 이룬 자", "120x2 80x3 600 80x2 1000", hold: true),
        };
    }

    public static partial class ErgonP3Obj
    {
        // EX4 (400-419). Cur / Cnt = state / its start tick unless noted; P = ARG x 100.
        public const int Ex4Mgr = 400;      // 109122916 avatar manager: P0 route, P1 rs pick (Route_1 / Route_2); follows the boss (0, -80)
        public const int Ex4Av0 = 401;      // 109122910 laser avatar_0: P0 Move_X, P1 Move_Y, P2 Wait, P3 Shot, P4 Speed_Max, P5 / P6 from; Cur 0 Start / 1 Loop / 2 Shot_X / 3 End
        public const int Ex4Av1 = 402;      // 109122913 laser avatar_1 (same fields; Cur 2 never stays: Shot_Y -> End_1 at once, P45-2)
        public const int Ex4Av2 = 403;      // 109122914 rotating avatar + ring 109122915: P7 Start_Angle, P8 ring angle now; Cur as Av0 (2 = shot_rotate)
        public const int Ex4Av3 = 404;      // 109123560 avatar + 3 rings 109123561: P4 RPM, P7 Start_Angle_Base, P8 revolution deg; rings at 50 px, base + 0/120/240 + P8
        public const int Ex4Laser = 405;    // 109122911: P0 Laser_Time, P1 angle, P2 Warning_Time, P3 ring index (-1 none), P4 x offset, P5 = the Start tick (raw);
                                            //  Aux parent + 1, Aux2 parent born;
                                            //  Cur 0 Warning / 1 Start / 2 Loop / 3 Last (1200 DESTROY)
        public const int Ex4Bead = 406;     // 109122917: P0 Bead_Num, P1 Start_Angle, P2 / P3 union from, P4 volley angle; Aux bullets pending;
                                            //  Cur 0 Start / 1 Loop / 2 Shot_0 / 3 Shot_1_0 / 4 Shot_1_1 / 5 Union
        public const int Ex4BeadAvatar = 407; // 109123557 (no hit): Cur 0 BeadAvatarLoop / 1 BeadAvatarEnd (f8 @800 DESTROY)
        public const int Ex4Final = 408;    // 109122918: P0 ring angle, P1 volleys, P2 down from y; Cur 0 Start / 1 Last_Loop / 2 LastUnionStart / 3 LastUnionLoop / 4 LastUnionDown
        public const int Ex4Boom = 409;     // 109122919 (1440): Cnt FRAME SET hits done, Aux outer wave made
        public const int Ex4BoomOut = 410;  // 109120185 attack_1_boom_out copy (1550, cut at the boom's 1440): Cnt hits done, Aux boom + 1, Aux2 boom born
        // EX5 (420-439)
        public const int Ex5Field = 420;    // 109122936 meteor field: Cur 0 Start / 1 Loop / 2 Calling / 3 End; P0 Calling_Num; Aux the DELAY 300 tick; Aux2 target id + 1
        public const int Ex5Meteor = 421;   // 109119288 + 109119289: P0 Size, P1 Angle, P2 Distance, P3 InterTime at the state start, P4 / P5 body x / z at the state start,
                                            //  P6 Time; Cur 0 fall / 1 slow / 2 Boom (960 DESTROY)
        public const int Ex5TimeBullet = 422; // 109122935: P0 angle, P1 time, P2 width, P3 axis; Aux followed id + 1 (0 = Chase_Off), Aux2 line row + 1, Cnt line born
        public const int Ex5Avatar = 423;   // 109122934: P0 / P1 from, P2 to x; Cur 0 Start / 1 Loop_0 / 2 Attack_0 / 3 Loop_1 / 4 Attack_1; Aux = fan made in this attack
        public const int Ex5Staff = 424;    // 109123367: Cur 0 Start / 1 Loop / 2 End; Aux next shot 0 top / 1 bottom; follows the boss (0, 1, z 80)
        public const int Ex5Floor = 425;    // 109123373: P0 Att_Type, P1 Angle, P2 Distance, P3 Width, P4 Height, P5 AnimAngle; Cur 0 Warning / 1 Loop
        public const int Ex5FloorFx = 426;  // 109123548 effect + 109123556 mask: P0 type, P1 angle, P2 distance; Cur 0 Start / 1 Loop / 2 End
    }

    public partial class RaidSimulation
    {
        const double Tick45 = 1000.0 / 60.0;

        // ================= boss acts =================
        bool ErgonP3Ex45Step(int id, ErgonRules.Act d, double e, double pe)
        {
            switch (id)
            {
                case ErgonP3Rules.Ex4A: StepEx4A(e, pe); return true;
                case ErgonP3Rules.Ex4E52: StepEx4E52(d, e, pe); return true;
                case ErgonP3Rules.Ex4E53: StepEx4E53(d, e, pe); return true;
                case ErgonP3Rules.Ex4E54: StepEx4E54(d, e, pe); return true;
                case ErgonP3Rules.Ex5A: StepEx5Pending(); StepEx5A(d, e, pe); return true;
                case ErgonP3Rules.Ex5E59: StepEx5Pending(); StepEx5E59(d, e, pe); return true;
                case ErgonP3Rules.Ex5E60: StepEx5Pending(); StepEx5E60(e, pe); return true;
                case ErgonP3Rules.Ex5E61: StepEx5Pending(); StepEx5E61(e, pe); return true;
                case ErgonP3Rules.Ex5E62: StepEx5Pending(); StepEx5E62(d, e, pe); return true;
                case ErgonP3Rules.Ex5E63: StepEx5Pending(); StepEx5E63(e, pe); return true;
                case ErgonP3Rules.Ex5E64: StepEx5Pending(); StepEx5E64(e, pe); return true;
            }

            return false;
        }

        void ErgonP3Ex45Enter(int id)
        {
            var q = ErgonP2Var;
            var v = ErgonAiVar;

            switch (id)
            {
                case ErgonP3Rules.Ex4A:
                    // T2 Init_Ex_4: First_Route = rr(0, Route_Max 3), Second_Route = randomRangeExcept(0, 3, 1, First)
                    q[ErgonP3Rules.P45First] = ErRr(0, 3);
                    q[ErgonP3Rules.P45Second] = (q[ErgonP3Rules.P45First] + 1 + ErRr(0, 2)) % 4;
                    Emit("ErgonP3ExNotice", Boss.Position, 4, -1); // NOTICE <7::Ergon_Phase_3_MainPattern_4> + ERGON_3RD_VO_SKILL_18_1
                    break;
                case ErgonP3Rules.Ex4E52:
                    v[ErgonRules.VA] = ErRr(250, 350); // move target 109119013 MAP 150 / rr(250, 350)
                    break;
                case ErgonP3Rules.Ex4E54:
                    ErgonSpawn(ErgonP3Obj.Ex4BeadAvatar, ErgonBossPx.x, ErgonBossPx.y, ErDir); // f0 T7 bead avatar 109123557 (move target MAP 775 / 200)
                    break;
                case ErgonP3Rules.Ex5A:
                    q[ErgonP3Rules.P45Route] = 0; // Init_Ex_5
                    Emit("ErgonP3ExNotice", Boss.Position, 5, -1); // NOTICE <7::Ergon_Phase_3_MainPattern_5> + ERGON_3RD_VO_SKILL_17_1
                    break;
                case ErgonP3Rules.Ex5E60:
                    q[ErgonP3Rules.P45AttackNum] = 0; // T0 Init_Attack
                    break;
                case ErgonP3Rules.Ex5E62:
                    Ex45KillRef(ErgonP3Rules.P45Avatar, ErgonP3Rules.P45AvatarBorn, ErgonP3Obj.Ex5Avatar); // f0 T4 avatar DESTROY
                    break;
                case ErgonP3Rules.Ex5E63:
                    Ex45SetState(ErgonP3Rules.P45Staff, ErgonP3Rules.P45StaffBorn, ErgonP3Obj.Ex5Staff, 2); // f0 T5 staff -> Staff_End
                    break;
                case ErgonP3Rules.Ex5E64:
                    Ex45SetState(ErgonP3Rules.P45Field, ErgonP3Rules.P45FieldBorn, ErgonP3Obj.Ex5Field, 3); // f0 T2 field -> End
                    Ex45KillRef(ErgonP3Rules.P45Avatar, ErgonP3Rules.P45AvatarBorn, ErgonP3Obj.Ex5Avatar); // f0 T3 avatar DESTROY
                    break;
            }
        }

        static bool At45(double e, double pe, double t) => pe + 1e-6 < t && e + 1e-6 >= t; // pe = e - 1000/60 rounds: 1e-6 keeps one tick per time

        // SET DIRECTION TO CHECKUP toward a map point
        void Ex45Face(float tx)
        {
            var b = ErgonBossPx;

            if (Math.Abs(tx - b.x) > .001f)
            {
                ErgonAiVar[ErgonRules.VFacing] = tx > b.x ? 1 : -1;
            }
        }

        void Ex45CastEnd(int name)
        {
            if (ErgonAiVar[ErgonRules.VCastName] == name)
            {
                ErgonCastCancel();
            }
        }

        // ---------------- EX4 ----------------
        void StepEx4A(double e, double pe)
        {
            if (At45(e, pe, 500))
            {
                Ex4SpawnManager(ErgonP2Var[ErgonP3Rules.P45First]); // f1 T0: 109122916 POS 0 -80, TOP PARENT, FOLLOWING, ARG First_Route
            }

            if (At45(e, pe, 2460))
            {
                BeginErgonAct(ErgonP3Rules.Ex4E52, false); // f12 T1 CUSTOM 52
            }
        }

        void StepEx4E52(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;

            if (At45(e, pe, 200))
            {
                Ex45Face(150); // f1 T1 SET DIRECTION TO CHECKUP + INTERPOLATION f1-5 ACCEL to MAP 150 / rr(250, 350)
                ErgonMoveTo(d, 1, 5, new Vector2(150, v[ErgonRules.VA]), 1);
                Emit("ErgonP3Dash", Boss.Position, 0, -1); // R_ERGON_3RD_DASH, TeleportStart_00 (f5 TeleportEnd_00)
            }

            if (At45(e, pe, 1120))
            {
                v[ErgonRules.VFacing] = 1; // f7 T8 SET DIRECTION RIGHT
            }

            if (At45(e, pe, 1620))
            {
                Ex4SpawnBead(0, ErgonP3Rules.P45Bead0, ErgonP3Rules.P45Bead0Born); // f9 T4 bead #0 POS 80 -100 0 (ERGON_3RD_VO_SKILL_18_2)
            }

            if (At45(e, pe, 2480))
            {
                Ex45SetState(ErgonP3Rules.P45Bead0, ErgonP3Rules.P45Bead0Born, ErgonP3Obj.Ex4Bead, 2); // f13 T7 Bead_Num 0 -> Shot_0
            }

            if (At45(e, pe, 3100))
            {
                ErgonCastStart(ErgonP3Rules.CastEx40, ErgonP3Rules.Ex4CastMs); // f20 T5 TARGET CASTING 7000 <7::Ergon_phase_3_Casting_Ex40>
            }

            if (At45(e, pe, 3100 + ErgonP3Rules.Ex4CastMs))
            {
                Ex45CastEnd(ErgonP3Rules.CastEx40);
                BeginErgonAct(ErgonP3Rules.Ex4E53, false); // NEXT BEHAVIOR 7 -> CUSTOM 53
            }
        }

        void StepEx4E53(ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;

            if (At45(e, pe, 120))
            {
                Ex45SetState(ErgonP3Rules.P45Bead0, ErgonP3Rules.P45Bead0Born, ErgonP3Obj.Ex4Bead, 1); // f1 T9 bead #0 -> Loop
                Ex4SpawnManager(ErgonP2Var[ErgonP3Rules.P45Second]); // f1 T0 manager ARG Second_Route
            }

            if (At45(e, pe, 600))
            {
                v[ErgonRules.VA] = ErRr(250, 350); // f7 T1 move target MAP 1450 / rr(250, 350)
            }

            if (At45(e, pe, 900))
            {
                Ex45Face(1450); // f8 T2 dash INTERP f8-15
                ErgonMoveTo(d, 8, 15, new Vector2(1450, v[ErgonRules.VA]), 1);
                ErgonSpawn(ErgonP3Obj.Ex4BeadAvatar, ErgonBossPx.x, ErgonBossPx.y, ErDir); // f8 T11 bead avatar 109123557
                Emit("ErgonP3Dash", Boss.Position, 0, -1);
            }

            if (At45(e, pe, 1540))
            {
                v[ErgonRules.VFacing] = -1; // f16 T4 SET DIRECTION LEFT
            }

            if (At45(e, pe, 2240))
            {
                Ex4SpawnBead(1, ErgonP3Rules.P45Bead1, ErgonP3Rules.P45Bead1Born); // f19 T5 bead #1 (ERGON_3RD_VO_SKILL_18_3)
            }

            if (At45(e, pe, 3100))
            {
                Ex45SetState(ErgonP3Rules.P45Bead1, ErgonP3Rules.P45Bead1Born, ErgonP3Obj.Ex4Bead, 4); // f23 T8 bead #1 -> Shot_1_1
                Ex45SetState(ErgonP3Rules.P45Bead0, ErgonP3Rules.P45Bead0Born, ErgonP3Obj.Ex4Bead, 3); // f23 T12 bead #0 -> Shot_1_0
            }

            if (At45(e, pe, 3620))
            {
                ErgonCastStart(ErgonP3Rules.CastEx41, ErgonP3Rules.Ex4CastMs); // f29 T6 TARGET CASTING 7000 <7::Ergon_phase_3_Casting_Ex41>
            }

            if (At45(e, pe, 3620 + ErgonP3Rules.Ex4CastMs))
            {
                Ex45CastEnd(ErgonP3Rules.CastEx41);
                BeginErgonAct(ErgonP3Rules.Ex4E54, false); // NEXT BEHAVIOR 8 -> CUSTOM 54
            }
        }

        void StepEx4E54(ErgonRules.Act d, double e, double pe)
        {
            if (At45(e, pe, 1000))
            {
                Ex45Face(775); // f1 T1 dash INTERP f1-5 to MAP 775 / 200
                ErgonMoveTo(d, 1, 5, new Vector2(775, 200), 1);
                Emit("ErgonP3Dash", Boss.Position, 0, -1);
            }

            if (At45(e, pe, 1920))
            {
                // f6 T3: final bead 109122918 POS 0 -310 0 TOP PARENT + TARGET CASTING 4000 (NEXT -1) <7::Ergon_phase_3_Casting_Ex42>
                var b = ErgonBossPx;
                int f = ErgonSpawn(ErgonP3Obj.Ex4Final, b.x, b.y - 310, 1);
                Ex45Store(ErgonP3Rules.P45Final, ErgonP3Rules.P45FinalBorn, f);
                ErgonCastStart(ErgonP3Rules.CastEx42, ErgonP3Rules.Ex4LastCastMs);
            }

            if (At45(e, pe, 1920 + ErgonP3Rules.Ex4LastCastMs))
            {
                Ex45CastEnd(ErgonP3Rules.CastEx42);
            }

            if (At45(e, pe, 7080))
            {
                Ex45SetState(ErgonP3Rules.P45Final, ErgonP3Rules.P45FinalBorn, ErgonP3Obj.Ex4Final, 4); // f17 T4 -> LastUnionDown (VO_ATK_02_5)
            }

            if (At45(e, pe, 10420))
            {
                ErgonP3ExEnd(); // f28 T5 Update_Action_Num + judge 109123368 + PROC T7 + HP LOSS APPENDAGE OFF
            }

            if (e >= d.TotalMs)
            {
                EndErgonAct(); // 11580: no SET ACTION -> the waiting action
            }
        }

        void Ex4SpawnManager(int route)
        {
            var b = ErgonBossPx;
            int pick = route == 1 ? ErRr(0, 1) : route == 2 ? ErRr(0, 3) : 0; // Route_1 rs(0, 1), Route_2 rs(0..3) at 0 (Route_3 draws B1 / B4 at +5000)
            int m = ErgonSpawn(ErgonP3Obj.Ex4Mgr, b.x, b.y - 80, ErDir, route, pick);

            if (m >= 0)
            {
                Ex4ManagerWave(m, false); // the time-0 spawns
            }
        }

        void Ex4SpawnBead(int num, int slot, int bornSlot)
        {
            var b = ErgonBossPx;
            int r = ErgonSpawn(ErgonP3Obj.Ex4Bead, b.x + 80 * ErDir, b.y - 100, 1, num, 0);
            Ex45Store(slot, bornSlot, r);
        }

        // avatar manager routes (sec §3-4-2); second = the +5000 / +7000 wave
        void Ex4ManagerWave(int m, bool second)
        {
            int route = (int)Math.Round(ErgonObjP(m, 0)), pick = (int)Math.Round(ErgonObjP(m, 1));
            float x = ErgonObjX(m), y = ErgonObjY(m);

            switch (route)
            {
                case 0:
                    if (!second)
                    {
                        Ex4Avatar(ErgonP3Obj.Ex4Av0, x, y, 0, 50, 1, 1500, 4500, 80);
                        Ex4Avatar(ErgonP3Obj.Ex4Av1, x, y, 0, -20, 1, 1500, 4500, 150);
                    }
                    else
                    {
                        Ex4Avatar(ErgonP3Obj.Ex4Av0, x, y, 1500, 500, 0, 1000, 4500, -80);
                        Ex4Avatar(ErgonP3Obj.Ex4Av1, x, y, 1500, -20, 1, 1000, 4500, -150);
                    }

                    break;
                case 1:
                    // 109123560 775 300 1 1500 10000 (+-3) 0 rr(0, 119)
                    Ex4Avatar(ErgonP3Obj.Ex4Av3, x, y, 775, 300, 1, 1500, 10000, pick == 0 ? 3 : -3, ErRr(0, 119));
                    break;
                case 2:
                    switch (pick)
                    {
                        case 0:
                            if (!second) Ex4Avatar(ErgonP3Obj.Ex4Av1, x, y, 50, -40, 1, 1000, 5500, 225);
                            else Ex4Avatar(ErgonP3Obj.Ex4Av1, x, y, 1500, -40, 1, 1000, 5000, -270);
                            break;
                        case 1:
                            if (!second) Ex4Avatar(ErgonP3Obj.Ex4Av1, x, y, 1500, -40, 1, 1000, 5500, -225);
                            else Ex4Avatar(ErgonP3Obj.Ex4Av1, x, y, 50, -40, 1, 1000, 5000, 270);
                            break;
                        case 2:
                            if (!second) Ex4Avatar(ErgonP3Obj.Ex4Av0, x, y, 50, 100, 1, 1000, 5000, 50);
                            else Ex4Avatar(ErgonP3Obj.Ex4Av0, x, y, 1500, 550, 0, 1000, 4000, -80);
                            break;
                        default:
                            if (!second) Ex4Avatar(ErgonP3Obj.Ex4Av0, x, y, 1500, 550, 0, 1000, 5000, -50);
                            else Ex4Avatar(ErgonP3Obj.Ex4Av0, x, y, 50, 100, 1, 1000, 4000, 80);
                            break;
                    }

                    break;
                case 3:
                    if (!second)
                    {
                        Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, 650, 0, 1, 1500, 4000, -2, 45);
                        Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, 1100, 200, 1, 1500, 4000, -2, -45);
                        Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, 850, 600, 1, 1500, 4000, -2, -135);
                        Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, 450, 400, 1, 1500, 4000, -2, 135);
                    }
                    else
                    {
                        // GET TARGET RANDOM 1 (the crystals) -> rs(B1, B4)
                        var one = new PlayerState[1];

                        if (ErgonP3RandomTargets(one, 1) == 1)
                        {
                            float tx = ErgonPx(one[0].Position).x;

                            if (ErHalf()) // rs(1, 4)
                            {
                                Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, tx - 60, 0, 1, 1500, 3500, 2, -90);
                                Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, tx + 60, 600, 1, 1500, 3500, 2, 90);
                            }
                            else
                            {
                                Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, tx + 60, 0, 1, 1500, 4000, -2, -90);
                                Ex4Avatar(ErgonP3Obj.Ex4Av2, x, y, tx - 60, 600, 1, 1500, 4000, -2, 90);
                            }
                        }
                    }

                    break;
            }
        }

        // ARG Move_X Move_Y Direction(1 RIGHT / 0 LEFT) Wait Shot Speed_Max (+ Start_Angle for avatar_2 / avatar_3); the remaining ARG values
        //  (Accel, Chase_On 0, Chase_Range, Break) only feed Chase_On 1, which no route uses
        void Ex4Avatar(int kind, float x, float y, float moveX, float moveY, int direction, float wait, float shot, float speed, float startAngle = 0)
        {
            int a = ErgonSpawn(kind, x, y, direction == 1 ? 1 : -1, moveX, moveY, wait, shot, speed, x, y, startAngle, 0);

            if (a >= 0)
            {
                Emit("ErgonP3Ex4Avatar", ErgonAt(x, y), kind, -1); // AlterEgoCreate_02 + R_ERGON_3RD_EGO_APPEAR
            }
        }

        // ---------------- EX5 ----------------
        // the boss's pending DELAY DO BEHAVIOR 4000 -> floor manager 109123374 MAP rr(400, 1100) / 300 ARG 0 250 (P45-11)
        void StepEx5Pending()
        {
            var q = ErgonP2Var;

            if (q[ErgonP3Rules.P45FloorAt] != 0 && TickIndex >= q[ErgonP3Rules.P45FloorAt])
            {
                q[ErgonP3Rules.P45FloorAt] = 0;
                Ex5Floors(0, ErRr(400, 1100), 300, 250);
            }
        }

        void StepEx5A(ErgonRules.Act d, double e, double pe)
        {
            if (At45(e, pe, 400))
            {
                Ex45Face(775); // f1 T1 dash INTERP f1-5 ACCEL to the move target MAP 775 / 300 (R_ERGON_3RD_EGO_DASH)
                ErgonMoveTo(d, 1, 5, new Vector2(775, 300), 1);
                Emit("ErgonP3Dash", Boss.Position, 0, -1);
            }

            if (At45(e, pe, 2540))
            {
                int f = ErgonSpawn(ErgonP3Obj.Ex5Field, 775, -250, 1); // f14 T4 meteor field 109122936 MAP 775 / -250 TOP PARENT
                Ex45Store(ErgonP3Rules.P45Field, ErgonP3Rules.P45FieldBorn, f);
            }

            if (At45(e, pe, 2740))
            {
                Emit("ErgonP3ExNotice", Boss.Position, 50, -1); // f16 T7 <7::Ergon_Phase_3_MainPattern_5_0> + VO_SKILL_17_2
            }

            if (At45(e, pe, 3040))
            {
                BeginErgonAct(ErgonP3Rules.Ex5E59, false); // f19 T5 CUSTOM 59
            }
        }

        void StepEx5E59(ErgonRules.Act d, double e, double pe)
        {
            var q = ErgonP2Var;

            if (At45(e, pe, 600))
            {
                // f1 T2 GET TARGET RANDOM 1 -> Target_ID; time bullet POS TARGET 0 / MAP 300 ARG rr(80, 100) 12000 200 0 FOLLOWING 1 0 0; T7 DELAY 4000
                var one = new PlayerState[1];

                if (ErgonP3RandomTargets(one, 1) == 1)
                {
                    q[ErgonP3Rules.P45Target] = one[0].Id + 1;
                    Ex5TimeBullet(one[0], ErgonPx(one[0].Position).x, 300, ErRr(80, 100), 12000, 200, 0);
                }

                q[ErgonP3Rules.P45FloorAt] = TickIndex + ErgonP3Ticks(4000);
            }

            if (At45(e, pe, 2140))
            {
                var b = ErgonBossPx; // f14 T3 INTERP f14-15 OFFSET -80 ACCEL (USE MY DIRECTION BASE)
                ErgonMoveTo(d, 14, 15, new Vector2(b.x - 80 * ErDir, b.y), 1);
            }

            if (At45(e, pe, 2740))
            {
                // f16 T0 INTERP f16-25 OFFSET -600 0 60 PARABOLA (x linear, z client); f16 T4 avatar 109122934 POS 0 0 0 TOP PARENT
                var b = ErgonBossPx;
                ErgonMoveTo(d, 16, 25, new Vector2(b.x - 600 * ErDir, b.y), 0);
                int dir = -ErDir; // Start T0: the opposite of the boss's direction
                int a = ErgonSpawn(ErgonP3Obj.Ex5Avatar, b.x, b.y, dir, b.x, b.y, b.x - 700 * dir);
                Ex45Store(ErgonP3Rules.P45Avatar, ErgonP3Rules.P45AvatarBorn, a);
            }

            if (At45(e, pe, 3740))
            {
                BeginErgonAct(ErgonP3Rules.Ex5E60, false); // f28 T1 CUSTOM 60
            }
        }

        void StepEx5E60(double e, double pe)
        {
            const double loop = 2940;

            // f0 @0 / f6 @1340 (T1): Attack_Num >= Attack_Max -> CUSTOM 61
            if (Ex45Loop(e, pe, 0, loop) || Ex45Loop(e, pe, 1340, loop))
            {
                if (ErgonP2Var[ErgonP3Rules.P45AttackNum] >= ErgonP3Rules.Ex5AttackMax || Ex5Holder() == null) // P45-9
                {
                    BeginErgonAct(ErgonP3Rules.Ex5E61, false);
                    return;
                }
            }

            // f1 @500 / f8 @1920 (T4 / T5): avatar Loop_0 -> Attack_0, Loop_1 -> Attack_1
            if (Ex45Loop(e, pe, 500, loop) || Ex45Loop(e, pe, 1920, loop))
            {
                int a = Ex45Ref(ErgonP3Rules.P45Avatar, ErgonP3Rules.P45AvatarBorn, ErgonP3Obj.Ex5Avatar);

                if (a >= 0)
                {
                    int cur = ErgonObjField(a, ErgonObjRules.Cur);

                    if (cur == 1 || cur == 3)
                    {
                        Ex45State(a, cur + 1);
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Aux] = 0;
                    }
                }
            }

            // f3 @1100 T2: ARG A-45 A+45 3 600 100 (NormalAtt1St_00); f10 @2520 T3: ARG A+45 A-45 3 600 150 (NormalAtt2St_00)
            bool first = Ex45Loop(e, pe, 1100, loop);

            if (first || Ex45Loop(e, pe, 2520, loop))
            {
                var t = Ex5Holder();

                if (t != null)
                {
                    var b = ErgonBossPx;
                    var c = ErgonPx(t.Position);
                    int dir = ErDir;
                    float a = Ex45Angle(b.x + 50, b.y - 80, c.x, c.y - 80, dir); // getAngle(o:getX() + 50, o:getY() - 80, t:getX(), t:getY() - 80, o:getDir())
                    ErgonP2Var[ErgonP3Rules.P45AttackNum]++;

                    if (first)
                    {
                        SpawnErgonFan(b.x + 50 * dir, b.y - 80, 0, dir, a - 45, a + 45, 3, 600, 100);
                    }
                    else
                    {
                        SpawnErgonFan(b.x + 50 * dir, b.y - 80, 0, dir, a + 45, a - 45, 3, 600, 150);
                    }
                }
            }
        }

        void StepEx5E61(double e, double pe)
        {
            var q = ErgonP2Var;

            if (At45(e, pe, 600))
            {
                Ex5FieldCalling(); // f3 T0 field -> Calling
                q[ErgonP3Rules.P45Route]++; // f3 T2 Update_Ex_5 (VO_SKILL_17_3, SHAKING 3 200)
            }

            if (At45(e, pe, 1400))
            {
                Ex5ChaseOff(); // f11 T3 time bullet -> Chase_Off
            }

            if (At45(e, pe, 5320))
            {
                // f21 T8 field -> Loop; T9 time bullet DESTROY (its line with it)
                int f = Ex45Ref(ErgonP3Rules.P45Field, ErgonP3Rules.P45FieldBorn, ErgonP3Obj.Ex5Field);

                if (f >= 0)
                {
                    Ex45State(f, 1);
                    ErgonObj[f * ErgonObjRules.Stride + ErgonObjRules.Aux] = 0;
                }

                Ex5KillTimeBullet();
            }

            if (At45(e, pe, 5820))
            {
                // f22 T4 GET TARGET RANDOM 1 -> Target_ID; Route_Num < 2: B4 vertical bullet + DELAY 4000 floor; else B5 horizontal bullet
                var one = new PlayerState[1];
                bool late = q[ErgonP3Rules.P45Route] >= ErgonP3Rules.Ex5RouteMax;

                if (ErgonP3RandomTargets(one, 1) == 1)
                {
                    q[ErgonP3Rules.P45Target] = one[0].Id + 1;
                    var c = ErgonPx(one[0].Position);

                    if (!late)
                    {
                        Ex5TimeBullet(one[0], c.x, 300, ErRr(80, 100), 10000, 200, 0);
                    }
                    else
                    {
                        Ex5TimeBullet(one[0], 775, c.y, ErRr(-5, 5), 13000, 170, 1); // POS MAP 775 / TARGET -z, FOLLOWING 0 1 1 (P45-13)
                    }
                }

                if (!late)
                {
                    q[ErgonP3Rules.P45FloorAt] = TickIndex + ErgonP3Ticks(4000);
                }
            }

            if (At45(e, pe, 6720))
            {
                BeginErgonAct(q[ErgonP3Rules.P45Route] < ErgonP3Rules.Ex5RouteMax ? ErgonP3Rules.Ex5E60 : ErgonP3Rules.Ex5E62, false); // f31 T5
            }
        }

        void StepEx5E62(ErgonRules.Act d, double e, double pe)
        {
            if (At45(e, pe, 200))
            {
                Ex45Face(775); // f2 T1 dash INTERP f2-6 ACCEL to MAP 775 / 200 (R_ERGON_3RD_DASH)
                ErgonMoveTo(d, 2, 6, new Vector2(775, 200), 1);
                Emit("ErgonP3Dash", Boss.Position, 0, -1);
            }

            if (At45(e, pe, 920))
            {
                var b = ErgonBossPx; // f7 T5 rotating staff 109123367 POS 0 1 80 TOP PARENT (VO_SKILL_17_6); T6 / T8 on
                int s = ErgonSpawn(ErgonP3Obj.Ex5Staff, b.x, b.y + 1, 1);
                Ex45Store(ErgonP3Rules.P45Staff, ErgonP3Rules.P45StaffBorn, s);
            }

            if (At45(e, pe, 920 + 1000))
            {
                Ex5Floors(1, 775, ErRr(320, 350), 150); // T8 CHECK TIME 1000: 109123374 MAP 775 / rr(320, 350) ARG 1 150
            }

            if (At45(e, pe, 920 + 8000))
            {
                BeginErgonAct(ErgonP3Rules.Ex5E63, false); // T6 CHECK TIME 8000 -> CUSTOM 63
            }
        }

        void StepEx5E63(double e, double pe)
        {
            if (At45(e, pe, 1000))
            {
                Ex5FieldCalling(); // f3 T0 field -> Calling (VO_SKILL_17_5, SHAKING 3 200)
            }

            if (At45(e, pe, 1800))
            {
                Ex5ChaseOff(); // f11 T3
            }

            if (At45(e, pe, 6560))
            {
                BeginErgonAct(ErgonP3Rules.Ex5E64, false); // f16 T4 CUSTOM 64
            }
        }

        void StepEx5E64(double e, double pe)
        {
            if (At45(e, pe, 1080))
            {
                ErgonP3ExEnd(); // f6 T0 Update_Action_Num + judge 109123368 + PROC T7 + HP LOSS APPENDAGE OFF
                ErgonKillKind(ErgonP3Obj.Ex5FloorFx); // f6 T5 mask 109123556 DESTROY
            }

            if (e >= 2240)
            {
                EndErgonAct(); // no SET ACTION -> the waiting action
            }
        }

        // a frame time t of a LOOP act with the given length
        static bool Ex45Loop(double e, double pe, double t, double loop)
        {
            e += 1e-6;
            pe += 1e-6;

            if (e < t)
            {
                return false;
            }

            return pe < t || Math.Floor((e - t) / loop) != Math.Floor((pe - t) / loop);
        }

        // getAngle(x1, y1, x2, y2, dir): positive = up, mirrored by dir (B2's reading)
        static float Ex45Angle(float x1, float y1, float x2, float y2, int dir) => (float)(Math.Atan2(-(y2 - y1), (x2 - x1) * dir) * 180.0 / Math.PI);

        // HAVE FOLLOWING OBJECT PASSIVE 109122935: the player the time bullet follows (null after Chase_Off / gone)
        PlayerState Ex5Holder()
        {
            int t = Ex45Ref(ErgonP3Rules.P45Tb, ErgonP3Rules.P45TbBorn, ErgonP3Obj.Ex5TimeBullet);

            if (t < 0)
            {
                return null;
            }

            var p = ErgonP3PlayerById(ErgonObjField(t, ErgonObjRules.Aux) - 1);
            return p != null && ErgonCanHit(p) ? p : null;
        }

        void Ex5FieldCalling()
        {
            int f = Ex45Ref(ErgonP3Rules.P45Field, ErgonP3Rules.P45FieldBorn, ErgonP3Obj.Ex5Field);

            if (f >= 0)
            {
                int b = f * ErgonObjRules.Stride;
                Ex45State(f, 2);
                ErgonObj[b + ErgonObjRules.Aux] = 0; // the action change drops the Loop's pending DELAY 300 (B2's rule)
                ErgonObj[b + ErgonObjRules.Aux2] = ErgonP2Var[ErgonP3Rules.P45Target]; // Init: Target_ID = t:Attack_Ex_5_Target_ID, Calling_Num 0
                ErgonSetP(f, 0, 0);
            }
        }

        void Ex5ChaseOff()
        {
            int t = Ex45Ref(ErgonP3Rules.P45Tb, ErgonP3Rules.P45TbBorn, ErgonP3Obj.Ex5TimeBullet);

            if (t >= 0)
            {
                ErgonObj[t * ErgonObjRules.Stride + ErgonObjRules.Aux] = 0; // REMOVE MOVE PARENT
            }
        }

        void Ex5KillTimeBullet()
        {
            int t = Ex45Ref(ErgonP3Rules.P45Tb, ErgonP3Rules.P45TbBorn, ErgonP3Obj.Ex5TimeBullet);

            if (t >= 0)
            {
                Ex5KillLine(t);
                ErgonKill(t);
            }

            ErgonP2Var[ErgonP3Rules.P45Tb] = 0;
        }

        // 109122935 ARG Angle Time Width Following_Axis -> 109119282 POS 0 0 0 (axis 1: 0 -80 0) ARG Time Width Angle 1000 Time
        void Ex5TimeBullet(PlayerState target, float x, float y, float angle, float time, float width, int axis)
        {
            Ex5KillTimeBullet();
            int t = ErgonSpawn(ErgonP3Obj.Ex5TimeBullet, x, y, 1, angle, time, width, axis);

            if (t < 0)
            {
                return;
            }

            int b = t * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Aux] = target.Id + 1;
            int l = SpawnErgonTbLine(x, y + (axis == 1 ? -80 : 0), -1, time, width, angle, 1000, time);

            if (l >= 0)
            {
                ErgonObj[b + ErgonObjRules.Aux2] = l + 1;
                ErgonObj[b + ErgonObjRules.Cnt] = ErgonObj[l * ErgonObjRules.Stride + ErgonObjRules.Born];
            }

            Ex45Store(ErgonP3Rules.P45Tb, ErgonP3Rules.P45TbBorn, t);
        }

        // the time line row of a time bullet (-1 gone)
        int Ex5Line(int t)
        {
            int b = t * ErgonObjRules.Stride, l = ErgonObj[b + ErgonObjRules.Aux2] - 1;

            if (l < 0 || ErgonObjKind(l) != ErgonP3Obj.TbLine || ErgonObj[l * ErgonObjRules.Stride + ErgonObjRules.Born] != ErgonObj[b + ErgonObjRules.Cnt])
            {
                return -1;
            }

            return l;
        }

        void Ex5KillLine(int t)
        {
            int l = Ex5Line(t);

            if (l >= 0)
            {
                ErgonKill(l); // DESTROY WHEN PARENT DIE
            }
        }

        // floor manager 109123374 (Att_Type, Attack_Distnace) at (mx, my): two floors 109123373 + effect 109123548 / mask 109123556 (one row)
        void Ex5Floors(int type, float mx, float my, float dist)
        {
            if (type == 0)
            {
                // Box_Horizon_Init: Angle rr(85, 95); widths X - D + 50 / 1600 - (X + D); centres X - D - w0 / 2, X + D + w1 / 2
                float angle = ErRr(85, 95), w0 = mx - dist + 50, w1 = 1600 - (mx + dist);
                ErgonSpawn(ErgonP3Obj.Ex5Floor, mx - dist - w0 * .5f, 600, 1, 0, angle, 0, 550, w0, angle + 180); // TELEPORT TARGET 0 / MAP 600
                ErgonSpawn(ErgonP3Obj.Ex5Floor, mx + dist + w1 * .5f, 600, 1, 0, angle, 0, 550, w1, angle);
                ErgonSpawn(ErgonP3Obj.Ex5FloorFx, 785, 330, 1, 0, angle, dist);
            }
            else
            {
                // Box_Vertical_Init: Angle 0; heights (Y - D) + 100 / 600 - (Y + D); centres Y - D - h0 / 2, Y + D + h1 / 2
                float h0 = my - dist + 100, h1 = 600 - (my + dist);
                ErgonSpawn(ErgonP3Obj.Ex5Floor, 0, my - dist - h0 * .5f, 1, 1, 0, 0, 1600, h0, 180); // TELEPORT MAP 0 / TARGET 0
                ErgonSpawn(ErgonP3Obj.Ex5Floor, 0, my + dist + h1 * .5f, 1, 1, 0, 0, 1600, h1, 0);
                ErgonSpawn(ErgonP3Obj.Ex5FloorFx, 785, 330, 1, 1, 0, dist);
            }

            Emit("ErgonP3Ex5Floor", ErgonAt(mx, my), type, -1); // ERGON_3RD_TIME_LINE_03
        }

        // ================= rows =================
        void Ex45Store(int slot, int bornSlot, int row)
        {
            ErgonP2Var[slot] = row + 1;
            ErgonP2Var[bornSlot] = row >= 0 ? ErgonObj[row * ErgonObjRules.Stride + ErgonObjRules.Born] : 0;
        }

        // the stored row if it is still that object, else -1
        int Ex45Ref(int slot, int bornSlot, int kind)
        {
            int r = ErgonP2Var[slot] - 1;

            if (r < 0 || ErgonObjKind(r) != kind || ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Born] != ErgonP2Var[bornSlot])
            {
                return -1;
            }

            return r;
        }

        void Ex45KillRef(int slot, int bornSlot, int kind)
        {
            int r = Ex45Ref(slot, bornSlot, kind);

            if (r >= 0)
            {
                ErgonKill(r);
            }
        }

        void Ex45SetState(int slot, int bornSlot, int kind, int cur)
        {
            int r = Ex45Ref(slot, bornSlot, kind);

            if (r >= 0)
            {
                Ex45State(r, cur);
            }
        }

        void Ex45State(int i, int cur)
        {
            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cur] = cur;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
        }

        // the time in the current state (Cnt = the state's start tick; 0 = never changed -> the spawn tick); exact at whole ms
        double Ex45Ph(int i)
        {
            int b = i * ErgonObjRules.Stride, from = ErgonObj[b + ErgonObjRules.Cnt];
            return (TickIndex - (from == 0 ? ErgonObj[b + ErgonObjRules.Born] : from)) * 1000.0 / 60.0;
        }

        // a parent reference (Aux = row + 1, Aux2 = born) that is still alive with one of the kinds
        int Ex45Parent(int i, int kindA, int kindB = -1)
        {
            int b = i * ErgonObjRules.Stride, r = ErgonObj[b + ErgonObjRules.Aux] - 1;

            if (r < 0)
            {
                return -1;
            }

            int k = ErgonObjKind(r);

            if ((k != kindA && k != kindB) || ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Born] != ErgonObj[b + ErgonObjRules.Aux2])
            {
                return -1;
            }

            return r;
        }

        // the crystal 109119017 of a player: ground (x, y + 1)
        Vector2 Ex45Crystal(PlayerState p)
        {
            var c = ErgonPx(p.Position);
            return new Vector2(c.x, c.y + 1);
        }

        int ErgonP3Ex45ObjStep(int i, int k)
        {
            if (k < ErgonP3Obj.Ex4Mgr || k > 439)
            {
                return -1;
            }

            double age = ErgonObjMs(i), prev = age - Tick45;

            switch (k)
            {
                case ErgonP3Obj.Ex4Mgr: return StepEx4Mgr(i, age, prev) ? 1 : 0;
                case ErgonP3Obj.Ex4Av0:
                case ErgonP3Obj.Ex4Av1:
                case ErgonP3Obj.Ex4Av2:
                case ErgonP3Obj.Ex4Av3: return StepEx4Avatar(i, k, age) ? 1 : 0;
                case ErgonP3Obj.Ex4Laser: return StepEx4Laser(i, age, prev) ? 1 : 0;
                case ErgonP3Obj.Ex4Bead: return StepEx4Bead(i) ? 1 : 0;
                case ErgonP3Obj.Ex4BeadAvatar: return ErgonObjField(i, ErgonObjRules.Cur) == 0 || Ex45Ph(i) < 800 ? 1 : 0;
                case ErgonP3Obj.Ex4Final: return StepEx4Final(i) ? 1 : 0;
                case ErgonP3Obj.Ex4Boom: return StepEx4Boom(i, age) ? 1 : 0;
                case ErgonP3Obj.Ex4BoomOut: return StepEx4BoomOut(i, age) ? 1 : 0;
                case ErgonP3Obj.Ex5Field: return StepEx5Field(i) ? 1 : 0;
                case ErgonP3Obj.Ex5Meteor: return StepEx5Meteor(i) ? 1 : 0;
                case ErgonP3Obj.Ex5TimeBullet: return StepEx5TimeBullet(i, age) ? 1 : 0;
                case ErgonP3Obj.Ex5Avatar: return StepEx5Avatar(i, age) ? 1 : 0;
                case ErgonP3Obj.Ex5Staff: return StepEx5Staff(i) ? 1 : 0;
                case ErgonP3Obj.Ex5Floor: return StepEx5Floor(i) ? 1 : 0;
                case ErgonP3Obj.Ex5FloorFx: return StepEx5FloorFx(i, age) ? 1 : 0;
            }

            return 0;
        }

        // ---------------- EX4 rows ----------------
        // 109122916: follows the boss (0, -80); Route_0 +7000 wave then DESTROY, Route_1 DESTROY 3000, Route_2 / Route_3 +5000 wave then DESTROY
        bool StepEx4Mgr(int i, double age, double prev)
        {
            var bp = ErgonBossPx;
            ErgonSetRowPos(i, bp.x, bp.y - 80);
            int route = (int)Math.Round(ErgonObjP(i, 0));
            int at = route == 0 ? 7000 : route == 1 ? 3000 : 5000;

            if (age < at)
            {
                return true;
            }

            if (route != 1)
            {
                Ex4ManagerWave(i, true);
            }

            return false;
        }

        bool StepEx4Avatar(int i, int k, double age)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];

            // Start f0-2 (0 .. 620) INTERPOLATION ACCEL to MAP Move_X / Move_Y; f7 / f8 @1260 -> Loop
            if (age <= 620 + Tick45)
            {
                double u = Math.Min(1, age / 620), w = 2 * u - u * u;
                float fx = ErgonObjP(i, 5), fy = ErgonObjP(i, 6);
                ErgonSetRowPos(i, fx + (ErgonObjP(i, 0) - fx) * (float)w, fy + (ErgonObjP(i, 1) - fy) * (float)w);
            }

            double ph = Ex45Ph(i);
            float wait = ErgonObjP(i, 2), shot = ErgonObjP(i, 3);

            switch (cur)
            {
                case 0:
                    if (age >= 1260)
                    {
                        Ex45State(i, 1);
                        Ex4AvatarLasers(i, k);
                    }

                    return true;
                case 1:
                    if (ph >= wait)
                    {
                        Ex45State(i, k == ErgonP3Obj.Ex4Av1 ? 3 : 2); // Shot (R_ERGON_3RD_EGO_LASER_SHOT); avatar_1: End_1 at once (P45-2)
                        Emit("ErgonP3Ex4Shot", ErgonAt(ErgonObjX(i), ErgonObjY(i)), k, -1);
                    }

                    return true;
                case 2:
                    if (k == ErgonP3Obj.Ex4Av0 && ph >= 550)
                    {
                        // Shot_X f5 (550): SET SPEED Y Speed_Max px/s (Chase_On 0) until Shot_Time
                        ErgonSetRowPos(i, ErgonObjX(i), ErgonObjY(i) + ErgonObjP(i, 4) * FixedStep);
                    }
                    else if (k == ErgonP3Obj.Ex4Av2 && ph >= 530 && ErEvery(ph - 530, ph - 530 - Tick45, 100, false))
                    {
                        ErgonSetP(i, 8, ErgonObjP(i, 8) + ErgonObjP(i, 4)); // ring T5 (f5 530) CHECK TIME 100: angle += Speed_Max
                    }
                    else if (k == ErgonP3Obj.Ex4Av3 && ph >= 530)
                    {
                        ErgonSetP(i, 8, ErgonObjP(i, 8) + ErgonObjP(i, 4) * 6f * FixedStep); // SET REVOLUTION RPM (P45-4)
                    }

                    if (ph >= shot)
                    {
                        Ex45State(i, 3); // Shot_Time -> speed 0, End (the rings are destroyed)
                    }

                    return true;
                default:
                    // End 630 (avatar_0, f6 DESTROY) / End_1 790 / End_2 790 / End_3 790 (f5 DESTROY)
                    return ph < (k == ErgonP3Obj.Ex4Av0 ? 630 : 790);
            }
        }

        // the Loop's laser(s): avatar_0 POS 50 0 0 angle 0, avatar_1 POS 0 0 0 angle -90, avatar_2 ring at the avatar angle Start_Angle,
        //  avatar_3 three rings at 50 px (base + 0 / 120 / 240) pointing out; ARG (Shot_Time, Start_Angle, Wait_Time)
        void Ex4AvatarLasers(int a, int k)
        {
            float wait = ErgonObjP(a, 2), shot = ErgonObjP(a, 3);
            int dir = ErgonObjDir(a), born = ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Born];

            if (k == ErgonP3Obj.Ex4Av3)
            {
                for (int r = 0; r < 3; r++)
                {
                    Ex4Laser(a, born, dir, shot, ErgonObjP(a, 7) + 120 * r, wait, r, 0);
                }

                return;
            }

            ErgonSetP(a, 8, ErgonObjP(a, 7));
            Ex4Laser(a, born, dir, shot, k == ErgonP3Obj.Ex4Av0 ? 0 : k == ErgonP3Obj.Ex4Av1 ? -90 : ErgonObjP(a, 7), wait, k == ErgonP3Obj.Ex4Av2 ? 0 : -1,
                k == ErgonP3Obj.Ex4Av0 ? 50 : 0);
        }

        void Ex4Laser(int parent, int born, int dir, float time, float angle, float wait, int ring, float offX)
        {
            var at = Ex4LaserAt(parent, ring, offX, angle);
            int l = ErgonSpawn(ErgonP3Obj.Ex4Laser, at.x, at.y, dir, time, angle, wait, ring, offX);

            if (l >= 0)
            {
                ErgonObj[l * ErgonObjRules.Stride + ErgonObjRules.Aux] = parent + 1;
                ErgonObj[l * ErgonObjRules.Stride + ErgonObjRules.Aux2] = born;
            }
        }

        // the laser origin under its parent: avatar + (offX, 0) (mirrored), or ring r of avatar_3 at 50 px
        Vector2 Ex4LaserAt(int parent, int ring, float offX, float angle)
        {
            float x = ErgonObjX(parent), y = ErgonObjY(parent);

            if (ErgonObjKind(parent) == ErgonP3Obj.Ex4Av3)
            {
                double r = angle * Math.PI / 180;
                return new Vector2(x + 50 * (float)Math.Cos(r), y - 50 * (float)Math.Sin(r));
            }

            return new Vector2(x + offX * ErgonObjDir(parent), y);
        }

        // 109122911: Warning (Wait) -> Start 1800 (hits 600 .. 1740, gauge 6 / 2) -> Loop (gauge 9 / 3) until Laser_Time -> Last 1200
        bool StepEx4Laser(int i, double age, double prev)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            int ring = (int)Math.Round(ErgonObjP(i, 3));
            int pa = Ex45Parent(i, ErgonP3Obj.Ex4Av0, ErgonP3Obj.Ex4Av1);

            if (pa < 0)
            {
                pa = Ex45Parent(i, ErgonP3Obj.Ex4Av2, ErgonP3Obj.Ex4Av3);
            }

            if (pa >= 0)
            {
                int pk = ErgonObjKind(pa), pc = ErgonObjField(pa, ErgonObjRules.Cur);
                bool ringAlive = pc == 1 || pc == 2; // rings live in Loop / shot_rotate (destroyed at the shot end)

                if (pk == ErgonP3Obj.Ex4Av0 || pk == ErgonP3Obj.Ex4Av1)
                {
                    var at = Ex4LaserAt(pa, -1, ErgonObjP(i, 4), 0);
                    ErgonSetRowPos(i, at.x, at.y); // FOLLOWING TARGET while the avatar lives (P45-1)
                }
                else if (ringAlive && ErEvery(age, prev, 50, true))
                {
                    // the ring's Current_Angle_Ring (CHECK TIME 50 IMMEDIATE)
                    float ang = pk == ErgonP3Obj.Ex4Av2 ? ErgonObjP(pa, 8) : ErgonObjP(pa, 7) + 120 * ring + ErgonObjP(pa, 8);
                    var at = Ex4LaserAt(pa, ring, 0, ang);
                    ErgonSetRowPos(i, at.x, at.y);
                    ErgonSetP(i, 1, ang);
                }
            }

            double ph = Ex45Ph(i), pph = ph - Tick45;
            float time = ErgonObjP(i, 0);

            switch (cur)
            {
                case 0:
                    if (age >= ErgonObjP(i, 2))
                    {
                        Ex45State(i, 1); // Start (R_ERGON_3RD_EGO_LASER_LOOP)
                        ErgonObj[b + ErgonObjRules.P0 + 5] = TickIndex;
                    }

                    return true;
                case 1:
                case 2:
                {
                    // End_Time = the Start entry + Laser_Time (the Start tick is kept raw in P5)
                    double fromStart = (TickIndex - ErgonObj[b + ErgonObjRules.P0 + 5]) * Tick45;

                    if (fromStart >= time)
                    {
                        Ex45State(i, 3); // End_Time -> Last (R_ERGON_3RD_LASER_SHOT_EXP)
                        return true;
                    }

                    if (cur == 1 && ph >= 1740)
                    {
                        Ex45State(i, 2); // f29 -> Loop
                        return true;
                    }

                    bool hit = cur == 1 ? ph >= 600 && ErEvery(ph - 600, pph - 600, 200, true) : ErEvery(ph, pph, 200, false);

                    if (hit)
                    {
                        float x = ErgonObjX(i), y = ErgonObjY(i), ang = ErgonObjP(i, 1);
                        int dir = ErgonObj[b + ErgonObjRules.Dir];

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && CrystalInRect(p, x, y, ang, dir, 2000, 100, -50))
                            {
                                // biglaser.atk 50: ADD STACK GAUGE 20 + APPEND HIT, HP LOSS 2, gauge Start 6 / 2, Loop 9 / 3 (P45-3 re-hit)
                                ErgonP3Hurt(i, p, 50, 20, 2, cur == 1 ? 6 : 9, cur == 1 ? 2 : 3, "ergon3_ex4_laser", false);
                            }
                        }
                    }

                    return true;
                }
                default:
                    return ph < 1200; // Last f11 DESTROY
            }
        }

        // 109122917: Start (f15 @900 -> Loop); Loop 1200 IMMEDIATE +25; Shot_0 / Shot_1_0 600 +20; Shot_1_1 600 after 300; Union 1200 -> DESTROY
        bool StepEx4Bead(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = Ex45Ph(i), pph = ph - Tick45;
            float x = ErgonObjX(i), y = ErgonObjY(i);

            // the pending volley: Bullet_Num_Max 3 at 120 deg steps, one per tick, 109119009 POS 0 -1 0 ARG angle 200 0 (P45-5)
            int pending = ErgonObj[b + ErgonObjRules.Aux];

            if (pending > 0 && cur != 5)
            {
                float a = ErgonObjP(i, 4) + 120 * (3 - pending);
                SpawnErgonBullet(x, y - 1, 0, 1, a, 200);
                ErgonObj[b + ErgonObjRules.Aux] = pending - 1;
            }

            int add = 0;

            switch (cur)
            {
                case 0:
                    if (ph >= 900)
                    {
                        Ex45State(i, 1);
                        ph = 0;
                        pph = -Tick45;
                        goto case 1;
                    }

                    return true;
                case 1:
                    if (ErEvery(ph, pph, 1200, true)) add = 25;
                    break;
                case 2:
                case 3:
                    if (ErEvery(ph, pph, 600, false)) add = 20;
                    break;
                case 4:
                    if (ph >= 300 && ErEvery(ph - 300, pph - 300, 600, false)) add = 20;
                    break;
                default:
                {
                    // Union: to the final bead over f0-20 (1200), f20 DESTROY
                    int f = Ex45Ref(ErgonP3Rules.P45Final, ErgonP3Rules.P45FinalBorn, ErgonP3Obj.Ex4Final);

                    if (f >= 0)
                    {
                        double u = Math.Min(1, ph / 1200);
                        float fx = ErgonObjP(i, 2), fy = ErgonObjP(i, 3);
                        ErgonSetRowPos(i, fx + (ErgonObjX(f) - fx) * (float)u, fy + (ErgonObjY(f) - fy) * (float)u);
                    }

                    return ph < 1200;
                }
            }

            if (add != 0)
            {
                float a = ErgonObjP(i, 1) + add;
                ErgonSetP(i, 1, a);
                ErgonSetP(i, 4, a);
                ErgonObj[b + ErgonObjRules.Aux] = 3;
                Emit("ErgonP3Ex4BeadShot", ErgonAt(x, y), 0, -1); // R_ERGON_3RD_ENERGY_BALL_SHOT, Bead_Shot_Effect_01
            }

            return true;
        }

        // 109122918: Start 960 -> Last_Loop (beads -> Union, bead avatars -> End; CHECK TIME 50 no bead -> LastUnionStart) -> f1 @60 LastUnionLoop
        //  (CHECK TIME EX 250 REPEAT 6 IMMEDIATE: angle += 8, 109119281 ARG a a+359 12 400 60 0) ; LastUnionDown: y + 450 over 1100 -> boom
        // P2 stores the launch Y after the first falling tick. Never aim at the moving body.
        public float Ex4LandingY(int i)
        {
            float origin = ErgonObjP(i, 2);
            return (origin == 0 ? ErgonObjY(i) : origin - 10000) + ErgonP3Rules.Ex4Drop;
        }

        bool StepEx4Final(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = Ex45Ph(i), pph = ph - Tick45;

            switch (cur)
            {
                case 0:
                    if (ph >= 960)
                    {
                        Ex45State(i, 1);
                        Ex4UnionAll();
                    }

                    return true;
                case 1:
                    if (ErEvery(ph, pph, 50, false) && !Ex4AnyBead())
                    {
                        Ex45State(i, 2);
                        ErgonSetP(i, 0, ErRr(75, 105)); // Ring_Start_Angle (MAGIC_CIRCLE_L_SUMMON, scale 1.5, SHAKING 4 600)
                    }

                    return true;
                case 2:
                    if (ph >= 60)
                    {
                        Ex45State(i, 3);
                        ph = 0;
                        pph = -Tick45;
                        goto case 3;
                    }

                    return true;
                case 3:
                    if (ErgonObjP(i, 1) < 6 && ErEvery(ph, pph, 250, true))
                    {
                        float a = ErgonObjP(i, 0) + 8;
                        ErgonSetP(i, 0, a);
                        ErgonSetP(i, 1, ErgonObjP(i, 1) + 1);
                        SpawnErgonFan(ErgonObjX(i), ErgonObjY(i), 0, 1, a, a + 359, 12, 400, 60, 0); // R_ERGON_3RD_ENERGY_BALL_MULTI
                    }

                    return true;
                default:
                {
                    // First hit follows the bead. Only the outer burst below has a fixed centre.
                    if (ErgonObjP(i, 2) == 0)
                    {
                        ErgonSetP(i, 2, ErgonObjY(i) + 10000); // the start y (+ 10000 marks it set)
                    }

                    float y0 = ErgonObjP(i, 2) - 10000;
                    double u = Math.Min(1, ph / ErgonP3Rules.Ex4FallMs);
                    ErgonSetRowPos(i, ErgonObjX(i), y0 + ErgonP3Rules.Ex4Drop * (float)u);

                    if (ph >= ErgonP3Rules.Ex4FallMs)
                    {
                        ErgonSpawn(ErgonP3Obj.Ex4Boom, ErgonObjX(i), ErgonObjY(i), 1);
                        return false;
                    }

                    return true;
                }
            }
        }

        void Ex4UnionAll()
        {
            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                int k = ErgonObjKind(r);

                if (k == ErgonP3Obj.Ex4Bead && ErgonObjField(r, ErgonObjRules.Cur) != 5)
                {
                    Ex45State(r, 5);
                    ErgonSetP(r, 2, ErgonObjX(r));
                    ErgonSetP(r, 3, ErgonObjY(r));
                    ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Aux] = 0;
                }
                else if (k == ErgonP3Obj.Ex4BeadAvatar && ErgonObjField(r, ErgonObjRules.Cur) == 0)
                {
                    Ex45State(r, 1); // BeadAvatarEnd
                }
            }
        }

        bool Ex4AnyBead()
        {
            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                if (ErgonObjKind(r) == ErgonP3Obj.Ex4Bead)
                {
                    return true;
                }
            }

            return false;
        }

        // 109122919 (1440): f0 outer wave 109120185 MAP 775 / 380; FRAME SET 0-3 (0 / 60 / 120 / 180) DISTANCE <= 400 -> stack 15, boom.atk 69
        bool StepEx4Boom(int i, double age)
        {
            int b = i * ErgonObjRules.Stride;

            if (ErgonObj[b + ErgonObjRules.Aux] == 0)
            {
                ErgonObj[b + ErgonObjRules.Aux] = 1;
                int o = ErgonSpawn(ErgonP3Obj.Ex4BoomOut, 775, 380, 1);

                if (o >= 0)
                {
                    ErgonObj[o * ErgonObjRules.Stride + ErgonObjRules.Aux] = i + 1;
                    ErgonObj[o * ErgonObjRules.Stride + ErgonObjRules.Aux2] = ErgonObj[b + ErgonObjRules.Born];
                    ErgonObj[o * ErgonObjRules.Stride + ErgonObjRules.Born] = ErgonObj[b + ErgonObjRules.Born]; // created on the boom's f0: the same clock
                }

                Emit("ErgonP3Ex4Boom", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 0, -1); // R_ERGON_3RD_EXP_L, SHAKING 5 800
            }

            while (ErgonObj[b + ErgonObjRules.Cnt] < 4 && age + 1e-6 >= ErgonObj[b + ErgonObjRules.Cnt] * 60)
            {
                ErgonObj[b + ErgonObjRules.Cnt]++;
                Ex4RingHit(i, ErgonObjX(i), ErgonObjY(i), ErgonP3Rules.Ex4InnerRadius, true, "ergon3_ex4_boom");
            }

            return age < 1440;
        }

        // 109120185 (copy of attack_1_boom_out): f1-f4 (1250 / 1310 / 1370 / 1430) DISTANCE >= 300 -> stack 15, boom.atk 69; cut with its parent
        bool StepEx4BoomOut(int i, double age)
        {
            int b = i * ErgonObjRules.Stride;

            if (Ex45Parent(i, ErgonP3Obj.Ex4Boom) < 0 && age > Tick45)
            {
                return false; // DESTROY WHEN PARENT DIE (the boom ends at 1440)
            }

            while (ErgonObj[b + ErgonObjRules.Cnt] < 4 && age + 1e-6 >= 1250 + ErgonObj[b + ErgonObjRules.Cnt] * 60)
            {
                ErgonObj[b + ErgonObjRules.Cnt]++;
                Ex4RingHit(i, ErgonObjX(i), ErgonObjY(i), 300, false, "ergon3_ex4_boom_out");
            }

            return age < 1550;
        }

        void Ex4RingHit(int i, float x, float y, float r, bool inside, string tag)
        {
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var c = Ex45Crystal(p);
                int dist = ErgonEngineDistance(c.x - x, c.y - y);

                if (inside ? dist <= r : dist >= r)
                {
                    ErgonP3Hurt(i, p, 69, 15, 2, 10, 3, tag, false); // HP LOSS 2, gauge -10 / -3 ([lightning] of boom.atk not built)
                }
            }
        }
    }
}
