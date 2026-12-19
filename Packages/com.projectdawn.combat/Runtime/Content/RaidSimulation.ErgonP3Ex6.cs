#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈 EX6 "특이점" (slot 19): A19 Attack_Ex_6_00 -> E9 ... E17 -> E18 (sec-B3-ex.md §3-6).
    //  Acts: BASE ANI delays (b3_en.py frame starts) with the inner [LOOP END] sections expanded (N + 1 plays). E10 / E12 / E14 / E16 keep
    //   their long inner loop and are left by their CHECK TIME timers; E17's f8-f13 loop plays 22 times (frames >= 14 sit at f + 126).
    //  Objects (kinds 440-455): blackhole 109120512, pull 109120517, blackhole_bm 109123371 + volley emitter rows, pulled bullets,
    //   avatars 109120514 / 515 + manager 109120516, avatar_2 109120520, staff 109120518, bead (orb) 109120519, timebomb_ring 109119283,
    //   safe zone 109120528, invincible 109120529, cut-in 109122908, cut-in camera 109122909, camera 109120513 (display rows).
    //  Hits: shared bullet 109119009 (bonus 120, stack +20, gauge -9n / -3n while Ex_On, HP LOSS 3 x grade not applied); blackhole crystal
    //   ticks (stack / RESTORE HP, no APPEND HIT on the crystal path); time bombs (shared rows + the ring here); E17 f20 SET HP 0 /
    //   Attack_Ex_6_Last (bonus 300) for players without a crystal (never: every living player carries one).
    //  PROJECT RULES (X6-n):
    //   X6-1 CHECK TIME (EX) terms are counted on the 60 Hz tick grid from the trigger's enable tick (100 ms = 6 ticks, 800 ms = 48 ...);
    //        a trigger enabled by an earlier trigger in the same update is evaluated in that update; a CHECK TIME 10 trigger enabled
    //        this update first fires on the next tick (blackhole_bm T3: one bullet per tick from the tick after Reset_Angle).
    //   X6-2 E17 T15 (no LIMIT, FRAME 8 inside the f8-f13 inner loop) makes the 4 safe zones once (sec-B3 §6-5 #1).
    //        each axis cvttss2si(speed x 33 ms / 30) px: x 6, y 4, toward the pull object; per-axis walkable fallback, Spirazzi code).
    //   X6-4 RESTORE HP -n % = n % of the max HP (shared rule); HP LOSS APPENDAGE (2 x / 3 x HP_Loss_Grade) is not applied (미확인).
    //   X6-5 bullets the pull catches in phase 0 (E10 / E12 / E14) leave the shared row kind for X6PullBullet (Bullet_Pulling: re-aim at
    //        the blackhole every 500 ms); in phase 1 (E16) the whole emitter row is caught at once (Bullet_Pulling_Phase_2, closed form).
    //        Pulled bullets ignore the time bombs (no time bomb is alive while a pull runs in EX6).
    //   X6-6 the blackhole_bm volleys and its rings (Pre_Delay 0) are emitter rows (one row per volley, formula below).
    //   X6-7 the avatars' ring aims at the boss: WHICH SUMMON MASTER IS INDEX 109016920 GET TARGET 1 (the Ergon .mob; 미확인 in the spec).
    //   X6-8 the invincible 109120529 lasts Invincible_Time (5000) as PlayerState.Invulnerable + a 5000 ms hold (StunTime); the end-time
    //        variable it compares is 미확인 (Time or Time + 3000); both cover E17 f20.
    //   X6-9 SPLINE (safe zone Pre) = a quadratic curve through the SPLINE GUIDE POS control point.
    //   X6-10 a pull row's player pull is stepped by the boss act step (EX6 acts are running for every pull); the 150 ms VALIDTIME after the
    //        last 50 ms refresh (Pulling_Time - 50) is kept.
    //   X6-11 bullets with no target for blackhole_bm route 2 / 3 (nobody alive) keep the previous Start_Angle.
    //   X6-12 the camera 109120513 custom_01 lives 3200 ms; the cut-in 109122908 is removed at f27 (2650 ms); the cut-in camera at E17 f20.
    //  미확인 (kept out): HP LIMIT ON / OFF (E17 f14 / f20), NAME HIDE (client), SET NEUTRALIZE LIMIT 0 (E18 f14), HP LOSS APPENDAGE OFF
    //   (E18 f11), USER ESCAPE JUMP POWER 300 of the invincible grab, the cut-in's DELAYED DIE (the f20 SET HP 0 does the kill),
    //   109119301 bullets (another file's kind) in the blackhole's eat radius, B20 of Bullet_Pulling_Phase_2 (velocity kept).
    //  State: ErgonP2Var 144-147 (pull appendage), obj rows 440-455; ErgonAiVar VA-VC per act (timers / once flags).
    public static partial class ErgonP3Rules
    {
        public const int X6A19 = 3119, X6E9 = 3209, X6E10 = 3210, X6E11 = 3211, X6E12 = 3212, X6E13 = 3213, X6E14 = 3214, X6E15 = 3215,
            X6E16 = 3216, X6E17 = 3217, X6E18 = 3218;
        // TARGET CASTING names (PROJECT RULE: 440 + n, away from the other slots' ids): <7::Ergon_phase_3_Casting_Ex6> "극의 종착점",
        //  <7::Ergon_phase_3_PullStart>, <7::Ergon_phase_3_Pull>
        public const int X6CastLast = 440, X6CastPullStart = 441, X6CastPull = 442;
        // EX scratch (ErgonP2Var 144..191): the pull appendage on the players
        public const int X6PullFrom = 144, X6PullUntil = 145, X6PullX8 = 146, X6PullY8 = 147;
        public const int X6E17Loop = 126; // E17 frames >= 14 are at index f + 126 (f8-f13 x 22)
        public const float X6PullSpeedX = 5.5f, X6PullSpeedY = 4f, X6PullMin = 10f; // PULL APPENDAGE [SPEED] 5.5 4, [MIN DISTANCE] 10
        public const float X6LastBonus = 300, X6BulletPullBase = 50, X6EatRadius = 100, X6HoleRadius = 75;

        public static readonly ErgonRules.Act[] ActsEx6 =
        {
            // A19 attack_ex_6_00 1920 [UNINTERRUPTIBLE]: f1@400 dash to move_target (775, 400), f4@1060 TeleportEnd, f8@1420 RIGHT, f12@1820 -> E9
            ErgonRules.NewAct(X6A19, "ergon3_attack_ex_6_00", "조화를 이룬 자", "400 80x2 500 80x2 100x7", hold: true),
            // E9 6540: f0 camera 109120513 + notice MainPattern_6_0, f5@1020 summon sound, f12@3220 blackhole 109120512 (POS 0 -500), f16@6440 -> E10
            ErgonRules.NewAct(X6E9, "ergon3_attack_ex_6_01", "조화를 이룬 자", "240 300x2 100 80 100x4 200 800x2 60 80x2 3000 100"),
            // E10: f11@1610 avatars + lines, f15@2160 manager attack, f17@2360 pull, f37@5460 up 120, f38@5860 T5 CHECK TIME 5000 -> E11;
            //  inner loop f39-44 x 1001
            ErgonRules.NewAct(X6E10, "ergon3_attack_ex_6_02", "조화를 이룬 자",
                "150x3 100 80x2 100x3 500 100x4 250 100x3 150 250 150 100x3 250x2 100x3 150 300x2 100x3 200 100 400 100 100x6006"),
            // E11 2180: move (350, 404), generator, avatar_2 x 3, f1@400 dash, f9@1780 REVERSE, f11@2080 -> E12
            ErgonRules.NewAct(X6E11, "ergon3_attack_ex_6_03", "조화를 이룬 자", "400 80x2 700 80x2 150x2 60 200 100x2"),
            // E12: f5@1660 staff, f10@2260 timebomb_circle, f11@2340 pull, f13@6140 x -60, f18@6540 staff Wait, f19@6660 T6 CHECK TIME 4000 -> E13;
            //  inner loop f22-29 x 1001
            ErgonRules.NewAct(X6E12, "ergon3_attack_ex_6_04", "조화를 이룬 자", "400 100x2 1000 60x2 80x2 300 80x2 3000 800 80x5 120 80x3 200x8008"),
            // E13 2180: move (1350, 204), generator, avatar_2 x 3 (from f1), f11@2080 -> E14
            ErgonRules.NewAct(X6E13, "ergon3_attack_ex_6_05", "조화를 이룬 자", "400 80x2 700 80x2 150x2 60 200 100x2"),
            // E14: f4@740 bead + timebomb_ring, f9@1460 pull, f15@1940 bead Loop_Shot + timer 9000 -> E15 (T4 6000 -> bead Loop); loop f16-23
            ErgonRules.NewAct(X6E14, "ergon3_attack_ex_6_06", "조화를 이룬 자", "500 80x7 400 80x6 200 100x8008"),
            // E15 2100: f0 blackhole Move (Route_2), bead Last, f3@600 move (775, 200), f4@1000 dash, f10@2020 -> E16
            ErgonRules.NewAct(X6E15, "ergon3_attack_ex_6_07", "조화를 이룬 자", "400 100x2 400 80x2 400 80x2 300 80"),
            // E16: f8@930 shot fx, f13@1710 down 150, f17@2350 pull (12000, 12000, 1) + blackhole Shot + timer 25000 -> E17; loop f18-21 x 2001
            ErgonRules.NewAct(X6E16, "ergon3_attack_ex_6_08", "조화를 이룬 자", "100 300 100 80x2 60x2 150 80x2 300 200 120 80x2 400 80x2 100x8004"),
            // E17 22630 (f8-f13 x 22): f0 Move_Last + bullets gone, f5@660 judge, f7@1120 Pull_Last, f8@1520 Last_Ex cast 15000 + safe zones,
            //  f14@17360 (140) cut-in camera, f18@18320 (144) cut-in, f19@20120 (145) End, f20@20970 (146) SET HP 0, f24@22570 (150) -> E18
            ErgonRules.NewAct(X6E17, "ergon3_attack_ex_6_09", "조화를 이룬 자", "100x2 60 300 100 60 400x2 120x132 240x4 1800 850 100x2 1000 400 60"),
            // E18 4290: f11@1990 Update_Action_Num + PROC 7 / 12 + void manager, f14@4190 neutralize limit 0, end -> waiting action
            ErgonRules.NewAct(X6E18, "ergon3_attack_ex_6_10", "조화를 이룬 자", "100 200 80x3 400 250 100x2 500 100x3 2000 100"),
        };
    }

    // EX6 row kinds (440-479). Cur = state, Cnt = state start tick unless noted; P = ARG / vars x100
    public static partial class ErgonP3Obj
    {
        public const int X6Hole = 440;        // 109120512: Cur 0 Start / 1 Loop / 2 Move / 3 Pull / 4 Shot / 5 Move_Last / 6 Pull_Last / 7 End;
                                              //  P0-P3 Route_0 / Route_1 x y, P4 / P5 Phase_1 / Phase_2 route; Aux = o:Route; Aux2 = state bits
        public const int X6Pull = 441;        // 109120517: Cur 0 Start / 1 Pull; P0 Pull_Start_Time, P1 Pulling_Time, P2 Phase
        public const int X6Bm = 442;          // 109123371 (no picture): P0 Route, P1 Start_Angle, P2 Route_4_Angle_Interval; Aux = next ring tick, Aux2 = next Reset tick
        public const int X6Volley = 443;      // one volley of 109119009 (emitter, formula below): P0 A, P1 U, P2 speed, P3 n, P4 type, P5 k0, P6 D,
                                              //  P7 / P8 pull point; Cnt = first bullet tick, Aux = spent bits, Aux2 = pull tick, Cur = stand tick - pull tick
        public const int X6PullBullet = 444;  // a 109119009 caught by a phase-0 pull: P0-P4 as Bullet, P5 / P6 saved speed, P7 Pull_Speed, P8 / P9 speed;
                                              //  Aux2 = pull tick, Cnt = out tick / Last start, Cur 0 move / 2 Last
        public const int X6Avatar = 445;      // 109120514 / 109120515: Cur 0 Start / 1 Loop / 2 Attack; P0 X_Pos, P1 Y_Pos, P2 / P3 from, P4 variant; Aux 1 = reversed
        public const int X6AvatarMgr = 446;   // 109120516 (no picture): Cur 0 Loop / 1 Attack; P0 Attack_Cool; Aux2 = Cool_End tick
        public const int X6Avatar2 = 447;     // 109120520: Cur 0-2 Loop_n / 3-5 Attack_n
        public const int X6Staff = 448;       // 109120518: Cur 0 Start / 1 Rotate / 2 Wait; P0 Start_Angle_Staff, P1 / P2 Wait from, P3 / P4 Wait to
        public const int X6Orb = 449;         // 109120519 bead: Cur 0 Start / 1 Loop / 2 Loop_Shot / 3 Last; P0 Speed_Base, P1 Start_Angle, P2 Last angle;
                                              //  Aux = Bullet_Num_Current, Aux2 bits 1 T0 on / 2 T1 on / 4 ended, Hit = T0 timer start tick
        public const int X6TbRing = 450;      // 109119283 timebomb_ring: Cur 0 Start / 1 Loop / 2 Boom; P0 Time, P1 Circle_In_Scale, P2 Start_Delay
        public const int X6Safe = 451;        // 109120528: Cur 0 Pre / 1 Crack_Start / 2 Loop / 3 Crack_End; P0 Size, P1 Crack_Time, P2 / P3 target, P4 / P5 from, P6 Spline_Y
        public const int X6Invincible = 452;  // 109120529: Aux = player id + 1, P0 Invincible_Time
        public const int X6CutIn = 453;       // 109122908 (2690 ms; the stack gauge is hidden while it exists: ErgonP3Ex6CutIn)
        public const int X6CutInCam = 454;    // 109122909 camera object: Cur 0 / 1 / (custom 2 = removed)
        public const int X6Camera = 455;      // 109120513 camera object: Cur 0 / 1 (custom_01, 3200 ms)
        public const int X6First = 440, X6LastKind = 455;
    }

    public partial class RaidSimulation
    {
        // blackhole states
        const int X6HStart = 0, X6HLoop = 1, X6HMove = 2, X6HPull = 3, X6HShot = 4, X6HMoveLast = 5, X6HPullLast = 6, X6HEnd = 7;

        // ---------------- reads (client / sphere / stack code) ----------------
        // the cut-in 109122908 exists: the original removes the stack gauge UI while it is alive (the core does not; the sphere / stack code
        //  and the client read this)
        public bool ErgonP3Ex6CutIn => ErgonPhase3 && ErgonP3Find(ErgonP3Obj.X6CutIn) >= 0;

        public bool ErgonP3Ex6Invincible(PlayerState p) => ErgonPhase3 && X6InvincibleRow(p) >= 0;

        // ErgonP3VoidManagerStart (E18 f11 voidbullet_manager 109122932) is declared + built in RaidSimulation.ErgonP3Sphere.cs

        static int X6Ticks(int ms) => (ms * 60 + 999) / 1000;

        static float X6Cycle(float a) => ((a % 360f) + 360f) % 360f;

        // getAngle(x1, y1, x2, y2, dir): degrees, up = +, x mirrored by the facing
        static float X6Angle(float x1, float y1, float x2, float y2, int dir) => (float)(Math.Atan2(-(y2 - y1), (x2 - x1) * dir) * 180.0 / Math.PI);

        int X6StateAge(int i) => TickIndex - ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cnt];

        void X6SetState(int i, int cur)
        {
            if (i < 0)
            {
                return;
            }

            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cur] = cur;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
        }

        PlayerState X6Nearest(float x, float y, bool crystal)
        {
            PlayerState best = null;
            float bd = float.MaxValue;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || (crystal && !ErgonP3HasCrystal(p)))
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                float d = (q.x - x) * (q.x - x) + (q.y - y) * (q.y - y);

                if (d < bd)
                {
                    bd = d;
                    best = p;
                }
            }

            return best;
        }

        void X6HpCut(PlayerState p, int percent) => p.Hp = Math.Max(0f, p.Hp - p.MaxHp * percent / 100f); // PROJECT RULE X6-4

        void X6Face(float x)
        {
            var b = ErgonBossPx;

            if (Math.Abs(x - b.x) > .001f)
            {
                ErgonAiVar[ErgonRules.VFacing] = x > b.x ? 1 : -1;
            }
        }

        // ---------------- the boss chain ----------------
        bool ErgonP3Ex6Step(int id, ErgonRules.Act d, double e, double pe)
        {
            if (id != ErgonP3Rules.X6A19 && (id < ErgonP3Rules.X6E9 || id > ErgonP3Rules.X6E18))
            {
                return false;
            }

            X6PullPlayers();
            var v = ErgonAiVar;
            var b = ErgonBossPx;
            int dir = ErDir;

            switch (id)
            {
                case ErgonP3Rules.X6A19:
                    if (ErFrame(d, 1, e, pe))
                    {
                        X6DashTo(d, ErgonP3Rules.X6A19, 1, 7); // T1: SET DIRECTION TO CHECKUP + INTERPOLATION f1-7 ACCEL; R_ERGON_3RD_DASH
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        v[ErgonRules.VFacing] = 1; // T5 SET DIRECTION RIGHT
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.X6E9, false);
                    }

                    return true;
                case ErgonP3Rules.X6E9:
                    if (ErFrame(d, 12, e, pe))
                    {
                        // T1 camera custom 1; T2 notice MainPattern_6_1 (RGB 255 0 51), VO_SKILL_19_2, SHAKING 6 400, blackhole POS 0 -500 0
                        int cam = ErgonP3Find(ErgonP3Obj.X6Camera);

                        if (cam >= 0)
                        {
                            X6SetState(cam, 1);
                        }

                        Emit("ErgonP3Ex6Notice", Boss.Position, 1, -1);
                        X6SpawnHole(b.x, b.y - 500);
                    }

                    if (ErFrame(d, 16, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.X6E10, false);
                    }

                    return true;
                case ErgonP3Rules.X6E10:
                    if (ErFrame(d, 11, e, pe))
                    {
                        // T0 / T7: STAFF_SMASH_01, AlterEgoCreate_02; avatars 0 (600, 200) (-600, -200), avatars 1 (600, -200) (-600, 200);
                        //  manager ARG 600; timebomb_line MAP (0, 350) ARG 3000 200 80 1000 / MAP (1750, 350) ARG 3000 200 110 1000
                        X6SpawnAvatar(b.x, b.y, 0, 600, 200);
                        X6SpawnAvatar(b.x, b.y, 0, -600, -200);
                        X6SpawnAvatar(b.x, b.y, 1, 600, -200);
                        X6SpawnAvatar(b.x, b.y, 1, -600, 200);
                        ErgonSpawn(ErgonP3Obj.X6AvatarMgr, b.x, b.y, 1, 600);
                        SpawnErgonTbLine(0, 350, -1, 3000, 200, 80, 1000);
                        SpawnErgonTbLine(1750, 350, -1, 3000, 200, 110, 1000);
                        Emit("ErgonP3Ex6Avatars", Boss.Position, 4, -1);
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        int m = ErgonP3Find(ErgonP3Obj.X6AvatarMgr);

                        if (m >= 0)
                        {
                            // custom 0 = Avatar_Manager_Attack: Init (Cool_End = now + Attack_Cool), T1 on
                            X6SetState(m, 1);
                            ErgonObj[m * ErgonObjRules.Stride + ErgonObjRules.Aux2] = TickIndex + X6Ticks((int)Math.Round(ErgonObjP(m, 0)));
                        }
                    }

                    if (ErFrame(d, 17, e, pe))
                    {
                        X6SpawnPull(4000, 4000, 0); // T3: the blackhole exists -> 109120517 ARG 4000 4000
                    }

                    if (ErFrame(d, 37, e, pe))
                    {
                        ErgonMoveTo(d, 37, 38, new Vector2(b.x, b.y - 120), 1); // T6 INTERPOLATION f37-38 OFFSET 0 -120 ACCEL
                    }

                    if (ErFrame(d, 38, e, pe))
                    {
                        v[ErgonRules.VA] = TickIndex; // T4: VO_SKILL_19_3, T5 on (CHECK TIME 5000)
                    }

                    if (v[ErgonRules.VA] != 0 && TickIndex - v[ErgonRules.VA] >= X6Ticks(5000))
                    {
                        BeginErgonAct(ErgonP3Rules.X6E11, false);
                    }

                    return true;
                case ErgonP3Rules.X6E11:
                case ErgonP3Rules.X6E13:
                    {
                        bool e11 = id == ErgonP3Rules.X6E11;

                        // avatar_2 109120520: E11 f0 / +500 / +1000 at MAP (0, 100) (850, 50) (400, 650); E13 f1 / +500 / +1000 at
                        //  (150, 150) (550, 350) (1350, 550)
                        double t0 = e11 ? 0 : d.Start[1];

                        for (int k = e11 ? 1 : 0; k < 3; k++)
                        {
                            int bit = 1 << k;

                            if ((v[ErgonRules.VB] & bit) == 0 && e >= t0 + 500 * k)
                            {
                                v[ErgonRules.VB] |= bit;
                                float ax = e11 ? (k == 0 ? 0 : k == 1 ? 850 : 400) : (k == 0 ? 150 : k == 1 ? 550 : 1350);
                                float ay = e11 ? (k == 0 ? 100 : k == 1 ? 50 : 650) : (k == 0 ? 150 : k == 1 ? 350 : 550);
                                X6SpawnAvatar2(ax, ay);
                            }
                        }

                        if (ErFrame(d, 1, e, pe))
                        {
                            X6DashTo(d, id, 1, 5); // f1: face the move target, INTERPOLATION f1-5 ACCEL; TeleportStart
                            int h = ErgonP3Find(ErgonP3Obj.X6Hole);

                            if (h >= 0)
                            {
                                X6HoleSet(h, X6HMove); // blackhole custom 1 (Move -> Route_0 / Route_1)
                            }
                        }

                        if (ErFrame(d, 9, e, pe))
                        {
                            v[ErgonRules.VFacing] = -v[ErgonRules.VFacing]; // SET DIRECTION REVERSE
                        }

                        if (ErFrame(d, 11, e, pe))
                        {
                            BeginErgonAct(e11 ? ErgonP3Rules.X6E12 : ErgonP3Rules.X6E14, false);
                        }

                        return true;
                    }
                case ErgonP3Rules.X6E12:
                    if (ErFrame(d, 5, e, pe))
                    {
                        // VO_SKILL_19_4, staff 109120518 POS 50 -100
                        X6SetState(ErgonSpawn(ErgonP3Obj.X6Staff, b.x + 50 * dir, b.y - 100, dir, 0), 0);
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        SpawnErgonTbCircle(b.x + 50 * dir, b.y - 100, -1, 3000, 150, 1000); // timebomb_circle POS 50 -100 ARG 3000 150 1000
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        X6SpawnPull(4000, 4000, 0);
                    }

                    if (ErFrame(d, 13, e, pe))
                    {
                        ErgonMoveTo(d, 13, 18, new Vector2(b.x - 60 * dir, b.y), 1); // INTERPOLATION f13-18 OFFSET -60 0 ACCEL
                    }

                    if (ErFrame(d, 18, e, pe))
                    {
                        int st = ErgonP3Find(ErgonP3Obj.X6Staff);

                        if (st >= 0)
                        {
                            X6StaffWait(st); // staff custom 1 (Wait)
                        }
                    }

                    if (ErFrame(d, 19, e, pe))
                    {
                        v[ErgonRules.VA] = TickIndex; // T6 CHECK TIME 4000
                    }

                    if (v[ErgonRules.VA] != 0 && TickIndex - v[ErgonRules.VA] >= X6Ticks(4000))
                    {
                        BeginErgonAct(ErgonP3Rules.X6E13, false);
                    }

                    return true;
                case ErgonP3Rules.X6E14:
                    if (ErFrame(d, 4, e, pe))
                    {
                        // VO_SKILL_19_5, bead 109120519 POS 50 -80, timebomb_ring 109119283 POS 50 -80 ARG 3000 200 1000
                        int o = ErgonSpawn(ErgonP3Obj.X6Orb, b.x + 50 * dir, b.y - 80, dir, 300, 0);
                        X6SetState(o, 0);
                        int r = ErgonSpawn(ErgonP3Obj.X6TbRing, b.x + 50 * dir, b.y - 80, 1, 3000, 200, 1000);
                        X6SetState(r, 0);
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        X6SpawnPull(4000, 4000, 0);
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        int o = ErgonP3Find(ErgonP3Obj.X6Orb);

                        if (o >= 0)
                        {
                            X6OrbSet(o, 2); // bead custom 1 (Loop_Shot)
                        }

                        v[ErgonRules.VA] = TickIndex; // timer 9000 -> E15
                        v[ErgonRules.VB] = TickIndex; // T4 CHECK TIME 6000 -> bead custom 0
                    }

                    if (v[ErgonRules.VB] != 0 && TickIndex - v[ErgonRules.VB] >= X6Ticks(6000))
                    {
                        v[ErgonRules.VB] = 0;
                        int o = ErgonP3Find(ErgonP3Obj.X6Orb);

                        if (o >= 0 && ErgonObj[o * ErgonObjRules.Stride + ErgonObjRules.Cur] == 2)
                        {
                            X6OrbSet(o, 1); // Loop: the shooting stops
                        }
                    }

                    if (v[ErgonRules.VA] != 0 && TickIndex - v[ErgonRules.VA] >= X6Ticks(9000))
                    {
                        BeginErgonAct(ErgonP3Rules.X6E15, false);
                    }

                    return true;
                case ErgonP3Rules.X6E15:
                    if (ErFrame(d, 3, e, pe))
                    {
                        SpawnErgonMoveTarget(775, 200, ErgonP3Rules.X6E15);
                    }

                    if (ErFrame(d, 4, e, pe))
                    {
                        X6DashTo(d, ErgonP3Rules.X6E15, 4, 8);
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.X6E16, false);
                    }

                    return true;
                case ErgonP3Rules.X6E16:
                    if (ErFrame(d, 8, e, pe))
                    {
                        int h = ErgonP3Find(ErgonP3Obj.X6Hole);
                        // BlackHole_Shot_00.ani at the blackhole, VO_SKILL_19_6, CAST_02, SHAKING 4 300
                        Emit("ErgonP3Ex6ShotFx", h >= 0 ? ErgonAt(ErgonObjX(h), ErgonObjY(h)) : Boss.Position, 0, -1);
                    }

                    if (ErFrame(d, 13, e, pe))
                    {
                        ErgonMoveTo(d, 13, 17, new Vector2(b.x, b.y + 150), 1); // TeleportStart, INTERPOLATION f13-17 OFFSET 0 150
                    }

                    if (ErFrame(d, 17, e, pe))
                    {
                        X6SpawnPull(12000, 12000, 1);
                        int h = ErgonP3Find(ErgonP3Obj.X6Hole);

                        if (h >= 0)
                        {
                            X6HoleSet(h, X6HShot); // blackhole custom 3
                        }

                        v[ErgonRules.VA] = TickIndex; // timer 25000 -> E17
                    }

                    if (v[ErgonRules.VA] != 0 && TickIndex - v[ErgonRules.VA] >= X6Ticks(25000))
                    {
                        BeginErgonAct(ErgonP3Rules.X6E17, false);
                    }

                    return true;
                case ErgonP3Rules.X6E17:
                    X6StepE17(d, e, pe, b, dir);
                    return true;
                case ErgonP3Rules.X6E18:
                    if (ErFrame(d, 11, e, pe))
                    {
                        // Update_Action_Num (no judge: E17 f5 made it), PROC 7 + PROC 12 (10 s bonus window), voidbullet_manager,
                        //  TIME_BULLET_EX_WHOOSH_ST, SHAKING 6 500; HP LOSS APPENDAGE OFF (미확인, nothing to remove)
                        ErgonP3ExEnd(false);
                        ErgonP3BonusWindow();
                        ErgonP3VoidManagerStart();
                    }

                    if (e >= d.TotalMs)
                    {
                        if (v[ErgonRules.VCastName] == ErgonP3Rules.X6CastLast)
                        {
                            ErgonCastCancel();
                        }

                        EndErgonAct(); // no next action -> the waiting action (sec-B3 §3-6-0)
                    }

                    return true;
            }

            return true;
        }

        // E17 Last_Ex (frames >= 14 at f + 126)
        void X6StepE17(ErgonRules.Act d, double e, double pe, Vector2 b, int dir)
        {
            var v = ErgonAiVar;
            const int L = ErgonP3Rules.X6E17Loop;

            if (ErFrame(d, 1, e, pe))
            {
                ErgonMoveTo(d, 1, 5, new Vector2(b.x, b.y - 50), 1); // INTERPOLATION f1-5 OFFSET 0 -50
            }

            if (ErFrame(d, 5, e, pe))
            {
                ErgonP3SpawnJudge(); // gauge object 109123368 (§2-2)
            }

            if (ErFrame(d, 7, e, pe))
            {
                int h = ErgonP3Find(ErgonP3Obj.X6Hole);

                if (h >= 0)
                {
                    X6HoleSet(h, X6HPullLast); // blackhole custom 5
                }
            }

            if (ErFrame(d, 8, e, pe) && v[ErgonRules.VB] == 0)
            {
                v[ErgonRules.VB] = 1; // T2 LIMIT 1 + T15 (PROJECT RULE X6-2: once)
                ErgonP2Var[ErgonP3Rules.PExOn] = 0; // Last_Ex: c:Attack_Ex_On = 0
                ErgonCastStart(ErgonP3Rules.X6CastLast, 15000); // TARGET CASTING 15000 <7::Ergon_phase_3_Casting_Ex6>
                Emit("ErgonP3Ex6Last", Boss.Position, 0, -1); // FIN_START_ST, FIN_CHARGE_ST, SHAKING 5 300, LastEffect_Front_05 / Back_08

                // T15: 4 safe zones POS (-100, -50) (100, -50) (-100, 50) (100, 50), FIX RIGHT, ARG 100 14000 X Y
                X6SpawnSafe(b.x - 100 * dir, b.y - 50, ErRr(100, 300), ErRr(100, 200));
                X6SpawnSafe(b.x + 100 * dir, b.y - 50, ErRr(1300, 1500), ErRr(100, 200));
                X6SpawnSafe(b.x - 100 * dir, b.y + 50, ErRr(200, 400), ErRr(400, 500));
                X6SpawnSafe(b.x + 100 * dir, b.y + 50, ErRr(1200, 1400), ErRr(400, 500));
            }

            if (ErFrame(d, 14 + L, e, pe))
            {
                // HP LIMIT ON (미확인, not built), cut-in camera 109122909 MAP (775, 0), FOCUS RADIAL BLUR
                int c = ErgonSpawn(ErgonP3Obj.X6CutInCam, 775, 0, 1, Array.Empty<float>());
                X6SetState(c, 0);
            }

            if (ErFrame(d, 15 + L, e, pe))
            {
                int c = ErgonP3Find(ErgonP3Obj.X6CutInCam);

                if (c >= 0)
                {
                    X6SetState(c, 1);
                }
            }

            if (ErFrame(d, 18 + L, e, pe))
            {
                // NAME HIDE ON (client), cut-in 109122908 MAP (775, 150), Attack_Ex_6_Effect_Body.ani, TELEPORT MAP (775, 350)
                ErgonSpawn(ErgonP3Obj.X6CutIn, 775, 150, 1, Array.Empty<float>());
                X6CutInGrab();
                ErgonAiVar[ErgonRules.VMoveOn] = 0;
                Boss.Position = ErgonAt(775, 350);
                Emit("ErgonP3Ex6CutIn", Boss.Position, 2690, -1);
            }

            if (ErFrame(d, 19 + L, e, pe))
            {
                int h = ErgonP3Find(ErgonP3Obj.X6Hole);

                if (h >= 0)
                {
                    X6HoleSet(h, X6HEnd); // blackhole custom 6
                }

                // FLASH SCREEN 100 600 200 black for every player without 109120529
                foreach (var p in Players)
                {
                    if (!p.Departed && X6InvincibleRow(p) < 0)
                    {
                        Emit("ErgonP3Ex6Flash", p.Position, 900, p.Id);
                    }
                }
            }

            if (ErFrame(d, 20 + L, e, pe))
            {
                // NAME HIDE OFF, FIN_EXP_ST, SHAKING 6 1000, HP LIMIT OFF, cut-in camera custom 2 (CAMERA_OFF + DESTROY)
                int c = ErgonP3Find(ErgonP3Obj.X6CutInCam);

                if (c >= 0)
                {
                    ErgonKill(c);
                }

                X6LastJudge();
            }

            if (ErFrame(d, 24 + L, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.X6E18, false);
            }
        }

        // FRAME SET 20: T24 every target box with IS DAMAGE ENABLE 1 -> its player SET HP 0; T18 (FRAME SET 20 21) a damage-enabled
        //  character without a target box -> APPEND HIT Attack_Ex_6_Last (bonus 300)
        void X6LastJudge()
        {
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || PlayerInvulnerable(p) || X6InvincibleRow(p) >= 0)
                {
                    continue; // IS DAMAGE ENABLE 0 (109120529's IMPROVED INVINCIBLE, or any other invincibility)
                }

                if (ErgonP3HasCrystal(p))
                {
                    p.Hp = 0f;
                    Emit("ErgonP3Ex6Die", p.Position, 0, p.Id);
                }
                else
                {
                    DragonHit(p, ErgonP3Rules.X6LastBonus, "ergon3_attack_ex_6_last", ErgonAiVar[ErgonRules.VAct]);
                }
            }
        }

        // the cut-in f0: players without 109120529 and DAMAGE ENABLE 1 -> BEGIN GRAB 3000 USE ORI POS (DELAYED DIE 미확인)
        void X6CutInGrab()
        {
            foreach (var p in Players)
            {
                if (ErgonCanHit(p) && !PlayerInvulnerable(p) && X6InvincibleRow(p) < 0)
                {
                    p.StunTime = Math.Max(p.StunTime, 3f);
                }
            }
        }

        // face the act's move_target and INTERPOLATION fa-fb ACCEL to it
        void X6DashTo(ErgonRules.Act d, int attackId, int fa, int fb)
        {
            int m = ErgonP3Find(ErgonP3Obj.MoveTarget, attackId);

            if (m >= 0)
            {
                X6Face(ErgonObjX(m));
                ErgonMoveTo(d, fa, fb, new Vector2(ErgonObjX(m), ErgonObjY(m)), 1);
            }
        }

        // ON SET ACTION / frame 0
        void ErgonP3Ex6Enter(int id)
        {
            int h;

            switch (id)
            {
                case ErgonP3Rules.X6A19:
                    SpawnErgonMoveTarget(775, 400, ErgonP3Rules.X6A19); // T0 move_target MAP (775, 400) ARG getCurrentActionIndex
                    break;
                case ErgonP3Rules.X6E9:
                    // T0 camera 109120513; T4 notice MainPattern_6_0, VO_SKILL_19_1, PreEffect, SWORD_WHOOSH_ST, SHAKING 5 300
                    X6SetState(ErgonSpawn(ErgonP3Obj.X6Camera, ErgonBossPx.x, ErgonBossPx.y, 1, Array.Empty<float>()), 0);
                    Emit("ErgonP3Ex6Notice", Boss.Position, 0, -1);
                    break;
                case ErgonP3Rules.X6E11:
                    // move_target MAP (350, 404); generator 109123370 MAP (350, 300) ARG rr(20, 60) 150 2000 2000; avatar_2 MAP (0, 100)
                    SpawnErgonMoveTarget(350, 404, ErgonP3Rules.X6E11);
                    X6TimeBombGen(350, 300, ErRr(20, 60), 150, 2000, 2000);
                    ErgonAiVar[ErgonRules.VB] |= 1;
                    X6SpawnAvatar2(0, 100);
                    break;
                case ErgonP3Rules.X6E13:
                    SpawnErgonMoveTarget(1350, 204, ErgonP3Rules.X6E13);
                    X6TimeBombGen(1250, 104, ErRr(120, 160), 200, 2500, 2000);
                    break;
                case ErgonP3Rules.X6E15:
                    // f0 blackhole custom 1 (Move -> Route_2), bead custom 2 (Last)
                    h = ErgonP3Find(ErgonP3Obj.X6Hole);

                    if (h >= 0)
                    {
                        X6HoleSet(h, X6HMove);
                    }

                    int o = ErgonP3Find(ErgonP3Obj.X6Orb);

                    if (o >= 0)
                    {
                        X6OrbSet(o, 3);
                    }

                    break;
                case ErgonP3Rules.X6E17:
                    // f0 blackhole custom 4 (Move_Last -> Route_3), every 109119009 -> 2DBullet_02.ani + DESTROY, IncomingSpatialWave_00
                    h = ErgonP3Find(ErgonP3Obj.X6Hole);

                    if (h >= 0)
                    {
                        X6HoleSet(h, X6HMoveLast);
                    }

                    X6KillAllBullets();
                    Emit("ErgonP3Ex6BulletsGone", Boss.Position, 0, -1);
                    break;
            }
        }

        void X6KillAllBullets()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int k = ErgonObjKind(i);

                if (k == ErgonP3Obj.Bullet || k == ErgonP3Obj.X6PullBullet || k == ErgonP3Obj.X6Volley)
                {
                    ErgonKill(i);
                }
            }
        }

        // timebomb_creater 109123370: TimeBomb_Width 600; lines at (Width + 600) along SA, SA + 120, SA + 240, ARG (Time, 600, angle - 90, PreTime, 0)
        void X6TimeBombGen(float x, float y, float startAngle, float width, float time, float preTime)
        {
            for (int k = 0; k < 3; k++)
            {
                float a = startAngle + 120 * k;
                double r = a * Math.PI / 180;
                float lx = x + (width + 600) * (float)Math.Cos(r), ly = y - (width + 600) * (float)Math.Sin(r);
                SpawnErgonTbLine(lx, ly, -1, time, 600, a - 90, preTime, 0);
            }
        }

        // ---------------- rows ----------------
        int ErgonP3Ex6ObjStep(int i, int k)
        {
            if (k < ErgonP3Obj.X6First || k > ErgonP3Obj.X6LastKind)
            {
                return -1;
            }

            switch (k)
            {
                case ErgonP3Obj.X6Hole: return X6HoleStep(i);
                case ErgonP3Obj.X6Pull: return X6PullStep(i);
                case ErgonP3Obj.X6Bm: return X6BmStep(i);
                case ErgonP3Obj.X6Volley: return X6VolleyStep(i);
                case ErgonP3Obj.X6PullBullet: return X6PullBulletStep(i);
                case ErgonP3Obj.X6Avatar: return X6AvatarStep(i);
                case ErgonP3Obj.X6AvatarMgr: return X6AvatarMgrStep(i);
                case ErgonP3Obj.X6Avatar2: return X6Avatar2Step(i);
                case ErgonP3Obj.X6Staff: return X6StaffStep(i);
                case ErgonP3Obj.X6Orb: return X6OrbStep(i);
                case ErgonP3Obj.X6TbRing: return X6TbRingStep(i);
                case ErgonP3Obj.X6Safe: return X6SafeStep(i);
                case ErgonP3Obj.X6Invincible: return X6InvincibleStep(i);
                case ErgonP3Obj.X6CutIn: return ErgonObjMs(i) < 2650 ? 1 : 0; // cutin_00 f27 (2650) DESTROY
                case ErgonP3Obj.X6CutInCam: return 1; // removed at E17 f20 (custom 2)
                case ErgonP3Obj.X6Camera:
                    return ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == 1 && X6StateAge(i) >= X6Ticks(3200) ? 0 : 1; // PROJECT RULE X6-12
            }

            return 0;
        }
    }
}
