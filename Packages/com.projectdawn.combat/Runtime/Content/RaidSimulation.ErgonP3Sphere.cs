#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- 은자 에르곤 극 3페이즈: the stack-full chasing sphere (seat object 109120511 followobject.obj Off / On / Activate /
    //  Activate_Loop / Activate_Shot / Activate_End), the boss restore beads 109123369 and the void bullet manager 109122932 -> 109122931 animal
    //  -> 109122933 void bullet (Research/ergon-extreme-20261211/p3/sec-B3-ex.md §2-6, §2-7; frame delays from tools/b3_po.py).
    //  State: rows of kinds 302-306 (below) + ErgonP2Var 136-139 (per seat: how many Activate_End Speed_Base updates ran, Speed_Base =
    //   min(3, 1.2^n) -- exact, no x100 drift) and 140 (per-seat bit: the stack rose while the sphere chases). Nothing else.
    //
    //  Seat object (one row per seat, made when the battle runs = Proc T2 / T8-T10 INCLUDE DEAD; the target-box manager re-makes a missing one):
    //   Off   : CHECK TIME EX 100 -> seat player alive (and no gauge) -> TELEPORT (+25, -125) + SET STACK GAUGE APPENDAGE (100 solo / 167) -> On
    //   On    : follows the player at (+52, -98) (MOVE PARENT); CHECK TIME EX 100: player not found -> Off; stack >= max -> Activate.
    //           (decay -1 / s after 5000 ms is ErgonP3Common.cs)
    //   Activate (4 fr 380 180 300 60): f0 REMOVE STACK GAUGE + REMOVE MOVE PARENT (speed 0), ERGON_3RD_SHIELD_02; f3 @860 -> Activate_Loop
    //   Loop  : Init_Chase End = now + 10000. T1 CHECK TIME 100: the seat crystal (IS DAMAGE ENABLE) -> distance D (screen, plain Euclid):
    //           D > 50 -> SET SPEED clamp(D, 150, 600) x Speed_Base toward it; D <= 50 -> Shot; no damage-enabled crystal -> speed x 0.75.
    //           T2 now >= End -> End. T3 / T4 CHECK TIME 100: player not found / dead -> End. T5 CHECK TIME 500: stack rose -> End + 500.
    //   Shot (3 fr 720 700 20): f0 ERGON_3RD_CRYSTAL_EXP; frame 0 CHECK TIME 100: speed 200 x Speed_Base toward the crystal (0 when D <= 50);
    //           f1 @720: speed 0, SHAKING 4 500; crystal in r 80 -> owner SET HP 0 + INOUT RADIAL BLUR 1000; 3 restore beads; every enemy in
    //           r 80 -> APPEND HIT stack_boom.atk (bonus 200); f2 @1420 -> Loop again (new 10 s); CHECK TIME 100 player dead -> End.
    //   End (4 fr 480 120 60 80): f0 Speed_Base = clamp(x1.2, 1, 3) if < 3; ACCEL move to the player (+52, -98) over f0..f1 (600 ms, TRACE
    //           MOVING TARGET), 2Ergon_disappear_00; f3 @660 SET STAND ACTION -> Off.
    //  Restore bead: Restore_Point 66 (party < 4) / 22 (== 4); 1500 ms SPLINE to the boss (OFFSET 0 0 80, GUIDE rs(-150,150) 0 rs(-100,100))
    //   -> Restore_End f0: boss RESTORE HP Restore_Point PERMILL (R_ERGON_3RD_ABSORB); f4 @840 DESTROY.
    //  Void manager (created by EX6 E18 f11 through ErgonP3VoidManagerStart, follows the boss at POS 0 1 80): Init End = now + 3000 -> then
    //   T2 CHECK TIME EX 17000 IMMEDIATE: GET TARGET RANDOM 1 -> animal at (manager x, manager y - 100) ARG (3000, Tx, Ty - 80);
    //   T3 boss IS NEUTRALIZE RECOVERY STATE / T4 boss IS ETC ACTION OR 17 18 -> Off. Off: latches "not recovering" and "not etc 17 / 18 / 27"
    //   (each once), both -> SET STAND ACTION (Init again: +3000); Off T4 CHECK TIME 100 destroys every animal and void bullet.
    //  Animal: Warning 1000 ms SPLINE to the target (NEXT BEHAVIOR -> Start), R_ERGON_3RD_DEVIL_SUMMON; Start (6 x 80, faces the nearest
    //   character) f5 @400 -> Loop; Loop CHECK TIME Loop_Time 3000 -> Attack; Attack f3 @240 SHAKING 1 50 + void bullet ARG (5, 10000); f8 @640 DESTROY.
    //  Void bullet (Speed_Base 5, Bullet_Time 10000, Speed_Max 250): Start (180 300 60) f2 @480 -> Loop: Init speed += (5 cos rs(0,360),
    //   -5 sin rs(0,360)) = (5, 0) along its facing (rs picks 0 or 360: the same vector); T1 CHECK TIME 200: nearest damage-enabled crystal
    //   with distance >= 50 -> speed += 5 x unit(toward it), each axis clamped +-250 px/s; none -> speed += the last increment again (data:
    //   Update_Speed re-adds o:Speed_X / Y); T2 Bullet_Time -> speed 0 -> End (540 420 80, f2 @960 DESTROY); T4 CHECK TIME 100: crystal
    //   damage boxes in r 50 -> owner SET HP 0 (+ VoidBulletHit_00, R_ERGON_3RD_DARK_SPHERE_EXP); the bullet goes on (no DESTROY).
    //   One row per bullet (no emitter): the manager makes one animal per 17 s and each animal one bullet, so at most ~2 live bullets; the
    //   homing velocity depends on the players, so the sim integrates it and the row carries position + velocity for the client.
    //
    //  PROJECT RULES / readings (this file):
    //   S1 the crystal 109119017 = its owner (ErgonP3Common.cs header); "IS DAMAGE ENABLE 1" of the crystal = the owner can be hit and is not
    //      invulnerable. Apply the same eligibility at contact to both the chasing sphere and void bullet.
    //      A dodged contact must leave the projectile's per-player hit bit available for the next check.
    //   S2 Shot f1 B4 (3 restore beads) runs every time f1 is reached, also when no crystal was in r 80 (B4 is a ME behavior of a trigger
    //      without a CHECKED NO condition; 미확인 sec-B3 §6-1 #12).
    //   S3 the stack gauge appendage exists only while the seat object is On: an ADD STACK GAUGE while Off / Activate / Loop / Shot / End
    //      leaves the seat's stack at 0 (ErgonP3StackChanged below resets it); during Loop / Shot such an increase is remembered as "the stack
    //      rose" for Loop T5 (+500 ms). The engine's t:getStackGaugeValue() after REMOVE STACK GAUGE APPENDAGE is 미확인.
    //   S4 a dead player's gauge (On -> Off) keeps its stack value (whether death removes the appendage is 미확인).
    //   S5 SPLINE moves (animal warning, client: beads) = the quadratic through the guide at u = .5 (RaidSimulation.ErgonPillars.cs reading).
    //   S6 the animal's z and the bullet's z = 0 (POS 0 -100 0 / 0 0 0, MAP z); the void bullet's facing = the animal's facing at Start
    //      (nearest character by the engine DISTANCE, y / 0.29) -- only its first 5 px/s step depends on it.
    //   S7 GET TARGET 1 DISTANCE LOW of the void bullet = the nearest crystal by the same plain screen distance as its >= 50 filter
    //      (distanceEllipse(..., 1.0)).
    //   S8 the void bullet's T5 (enemies WITHOUT a crystal in r 50 -> void.atk bonus 200) never runs: every living player has a crystal.
    //   S9 ErgonAiHold (tests / QA single-pattern runs, the B3-4 hold) holds the sphere's Activate (On stays On), the stack hook and the
    //      void summon, so the other pattern tests keep their hit counts; a real raid never sets it.
    //  미확인 kept out: EX6 cut-in 109122908 removing / re-adding the gauge in On (T9-T11: needs the EX6 cut-in row, see the report);
    //   Void_Slow.act (missing file, never called); the first manager before the first EX6 (only E18 f11 makes it).
    public static partial class ErgonP3Obj
    {
        // 109120511 seat object: Aux = seat, Cur = SphOff..SphEnd, Cnt = state tick, P0 / P1 = speed px/s (x100), P2 = chase end tick (raw),
        //  P3 / P4 = End start x / y (x100), P5 = Speed_Base of this chase (x100, display), P6 / P7 = exact x / y (raw x1000); Hit = stack_boom mask
        public const int StackSphere = 302;
        // 109123369: P0 / P1 = SPLINE GUIDE x / z, P2 = Restore_Point (permille), P3 = restored HP (raw, after Restore_End f0); Cur 0 fly / 1 end
        public const int RestoreBead = 303;
        // 109122932: P0 = z 80; Cur 0 Init wait / 1 on / 2 Off; Cnt = state tick; Aux = Off latches (1 not recovering, 2 not etc 17 / 18 / 27)
        public const int VoidManager = 304;
        // 109122931: P0 Loop_Time, P1 / P2 start x / y, P3 / P4 target x / y, P5 / P6 SPLINE GUIDE x / y; Cur 0 Warning / 1 Start / 2 Loop / 3 Attack
        public const int VoidAnimal = 305;
        // 109122933: P0 / P1 speed px/s (x100), P2 / P3 last increment (x100), P6 / P7 exact x / y (raw x1000); Cur 0 Start / 1 Loop / 2 End;
        //  Hit = killed players
        public const int VoidBullet = 306;
    }

    public static class ErgonP3SphereRules
    {
        public const int SphOff = 0, SphOn = 1, SphActivate = 2, SphLoop = 3, SphShot = 4, SphEnd = 5;
        public const int PSpeedN0 = 136, PRose = 140; // ErgonP2Var: 136..139 Speed_Base step count per seat, 140 stack-rose bits
        public const float OnOffX = 52, OnOffY = -98, GaugeOffX = 25, GaugeOffY = -125; // On TELEPORT / Off TELEPORT (map px)
        public const int CheckMs = 100, ChaseMs = 10000, ChasePlusMs = 500, ChaseRoseCheckMs = 500;
        public const int ActivateLoopMs = 860, ShotHitMs = 720, ShotLoopMs = 1420, EndMoveMs = 600, EndOffMs = 660; // Activate f3, Shot f1 / f2, End f0..f1 / f3
        public const float ChaseMin = 150, ChaseMax = 600, ChaseShot = 50, ShotChase = 200, LostSpeedRate = .75f, ShotRadius = 80;
        public const float SpeedUp = 1.2f, SpeedMax = 3f, BoomBonus = 200; // Activate_End Update_Speed, stack_boom.atk [damage bonus]
        public const int RestoreSolo = 66, RestoreFour = 22, RestoreFlyMs = 1500, RestoreEndMs = 840; // Restore_End f4 @840 DESTROY
        public const int VoidStartMs = 3000, VoidIntervalMs = 17000, VoidOffCheckMs = 100;
        public const float VoidManagerZ = 80, AnimalSpawnY = -100, AnimalTargetY = -80;
        public const int AnimalWarnMs = 1000, AnimalStartMs = 400, AnimalLoopMs = 3000, AnimalShotMs = 240, AnimalEndMs = 640;
        public const int BulletStartMs = 480, BulletTimeMs = 10000, BulletEndMs = 960, BulletTurnMs = 200, BulletHitMs = 100;
        public const float BulletAccel = 5, BulletSpeedMax = 250, BulletRadius = 50, BulletMinDistance = 50;
        public const int ActE17 = 3217, ActE18 = 3218, ActE27 = 3227; // etc 17 / 18 / 27
    }

    public partial class RaidSimulation
    {
        // ---------------- public reads (client / tests) ----------------
        public int ErgonP3SphereRow(int seat)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP3Obj.StackSphere && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] == seat)
                {
                    return i;
                }
            }

            return -1;
        }

        public int ErgonP3SphereState(int seat)
        {
            int i = ErgonP3SphereRow(seat);
            return i < 0 ? -1 : ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur];
        }

        public int ErgonP3SphereChaseEndTick(int seat)
        {
            int i = ErgonP3SphereRow(seat);
            return i < 0 ? 0 : ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.P0 + 2];
        }

        public float ErgonP3SphereSpeedBase(int seat) => (float)SphSpeedBase(seat);

        public float ErgonP3CrystalDistance(PlayerState p, float x, float y) => CrystalDistanceB(p, x, y);

        public int ErgonP3SeatOf(PlayerState p) => ErgonP3Seat(p);

        // tests / QA
        public void TestErgonP3AddStack(PlayerState p, int n) => ErgonP3AddStack(p, n);
        public void TestErgonP3VoidStart() => ErgonP3VoidManagerStart();

        // ---------------- hooks for the other stages ----------------
        // B4 Neutralize T3 (LIMIT 1): every seat object in etc 2 / 3 (Activate_Loop / Activate_Shot) -> custom 4 (Activate_End)
        public void ErgonP3SphereEndAll()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) != ErgonP3Obj.StackSphere)
                {
                    continue;
                }

                int cur = ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur];

                if (cur == ErgonP3SphereRules.SphLoop || cur == ErgonP3SphereRules.SphShot)
                {
                    SphSet(i, ErgonP3SphereRules.SphEnd);
                }
            }
        }

        // EX6 E18 f11 @1990 (ErgonP3Ex6.cs): "109122932 가 없으면" voidbullet_manager POS 0 1 80, FOLLOWING TARGET 1 1 1, no ARG
        partial void ErgonP3VoidManagerStart();

        partial void ErgonP3VoidManagerStart()
        {
            if (ErgonP3Find(ErgonP3Obj.VoidManager) >= 0)
            {
                return;
            }

            var bp = ErgonPx(Boss.Position);
            int i = ErgonSpawn(ErgonP3Obj.VoidManager, bp.x, bp.y + 1, 1, ErgonP3SphereRules.VoidManagerZ);

            if (i >= 0)
            {
                VoidState(i, 0);
            }
        }

        // EX0 E27 f21 T20: "109122932 가 있으면 custom 0" (Off)
        public void ErgonP3VoidManagerOff()
        {
            int i = ErgonP3Find(ErgonP3Obj.VoidManager);

            if (i >= 0)
            {
                VoidState(i, 2);
            }
        }

        // ---------------- per tick ----------------
        // every update after the players' stack step (ErgonP3.cs UpdateErgonFinalAi)
        void StepErgonP3Sphere()
        {
            if (ErgonP2Var[ErgonP3Rules.PBattle] == 0)
            {
                return;
            }

            if (Boss.Hp <= 0)
            {
                // [parent dead]: every row of this file goes with the boss
                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = ErgonObjKind(i);

                    if (k >= ErgonP3Obj.StackSphere && k <= ErgonP3Obj.VoidBullet)
                    {
                        ErgonKill(i);
                    }
                }

                return;
            }

            // Proc T2 / T8-T10 (INCLUDE DEAD) + target_box_manager T2-T8 (re-make a missing one): one seat object per occupied seat
            for (int s = 0; s < 4; s++)
            {
                if (SphSeatPlayer(s) == null || ErgonP3SphereRow(s) >= 0)
                {
                    continue;
                }

                var bp = ErgonPx(Boss.Position);
                int i = ErgonSpawn(ErgonP3Obj.StackSphere, bp.x, bp.y, 1, 0f);

                if (i >= 0)
                {
                    ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = s;
                    SphSetExact(i, bp.x, bp.y);
                    SphSet(i, ErgonP3SphereRules.SphOff);
                }
            }
        }

        // object rows of this file: 1 keep, 0 kill, -1 not mine
        int ErgonP3SphereObjStep(int i, int k)
        {
            switch (k)
            {
                case ErgonP3Obj.StackSphere:
                    return SphStep(i);
                case ErgonP3Obj.RestoreBead:
                    return BeadStep(i);
                case ErgonP3Obj.VoidManager:
                    return VoidManagerStep(i);
                case ErgonP3Obj.VoidAnimal:
                    return AnimalStep(i);
                case ErgonP3Obj.VoidBullet:
                    return VoidBulletStep(i);
            }

            return -1;
        }

        // [ADD STACK GAUGE APPENDAGE] hook (ErgonP3Common.cs ErgonP3AddStack): no gauge outside On (PROJECT RULE S3)
        partial void ErgonP3StackChanged(PlayerState p, int value)
        {
            int s = ErgonP3Seat(p);

            if (s < 0 || ErgonAiHold) // S9
            {
                return;
            }

            int cur = ErgonP3SphereState(s);

            if (cur < 0 || cur == ErgonP3SphereRules.SphOn)
            {
                return;
            }

            if (value > 0 && (cur == ErgonP3SphereRules.SphLoop || cur == ErgonP3SphereRules.SphShot))
            {
                ErgonP2Var[ErgonP3SphereRules.PRose] |= 1 << s;
            }

            ErgonP2Var[ErgonP3Rules.PStack0 + s] = 0;
        }

        // ---------------- seat object 109120511 ----------------
        PlayerState SphSeatPlayer(int s)
        {
            foreach (var p in Players)
            {
                if (!p.Departed && ErgonP3Seat(p) == s)
                {
                    return p;
                }
            }

            return null;
        }

        double SphSpeedBase(int s) => s < 0 || s > 3 ? 1.0
            : Math.Min(ErgonP3SphereRules.SpeedMax, Math.Pow(ErgonP3SphereRules.SpeedUp, ErgonP2Var[ErgonP3SphereRules.PSpeedN0 + s]));

        static double SphPhaseMs(int tick, int since) => (tick - since) * 1000.0 / 60.0;

        static bool SphAt(double ph, double pph, double ms) => ph + 1e-6 >= ms && pph + 1e-6 < ms;

        void SphSetExact(int i, double x, double y)
        {
            int b = i * ErgonObjRules.Stride + ErgonObjRules.P0;
            ErgonObj[b + 6] = (int)Math.Round(x * 1000);
            ErgonObj[b + 7] = (int)Math.Round(y * 1000);
            ErgonSetRowPos(i, (float)x, (float)y);
        }

        double SphExactX(int i) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.P0 + 6] / 1000.0;
        double SphExactY(int i) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.P0 + 7] / 1000.0;

        // SET SPEED (px/s) integration for one tick
        void SphMove(int i)
        {
            double vx = ErgonObjP(i, 0), vy = ErgonObjP(i, 1);

            if (vx != 0 || vy != 0)
            {
                SphSetExact(i, SphExactX(i) + vx * FixedStep, SphExactY(i) + vy * FixedStep);
            }
        }

        void SphSpeed(int i, double vx, double vy)
        {
            ErgonSetP(i, 0, (float)vx);
            ErgonSetP(i, 1, (float)vy);
        }

        // the crystal's screen point (owner x, owner y + 1 - crystal z) seen from (x, y) at z 0
        void SphToward(PlayerState p, double x, double y, out double dx, out double dy, out double d)
        {
            var c = CrystalB(p);
            dx = c.x - x;
            dy = c.y - CrystalZB(p) - y;
            d = Math.Sqrt(dx * dx + dy * dy);
        }

        // IS DAMAGE ENABLE 1 of the seat's crystal (PROJECT RULE S1)
        bool SphCrystalOn(PlayerState p) => p != null && ErgonCanHit(p) && !PlayerInvulnerable(p);

        void SphFollow(int i, PlayerState p, float ox, float oy)
        {
            var at = ErgonPx(p.Position);
            SphSetExact(i, at.x + ox, at.y + oy);
        }

        void SphSet(int i, int cur)
        {
            int b = i * ErgonObjRules.Stride, s = ErgonObj[b + ErgonObjRules.Aux];
            var p = SphSeatPlayer(s);
            bool alive = p != null && ErgonCanHit(p);
            ErgonObj[b + ErgonObjRules.Cur] = cur;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;

            switch (cur)
            {
                case ErgonP3SphereRules.SphOff:
                    SphSpeed(i, 0, 0);
                    break;
                case ErgonP3SphereRules.SphOn:
                    // T0 ON SET ACTION: TELEPORT (Target_X + 52, Target_Y - 98), SET MOVE PARENT WITH AXIS 1 1 1
                    SphSpeed(i, 0, 0);

                    if (alive)
                    {
                        SphFollow(i, p, ErgonP3SphereRules.OnOffX, ErgonP3SphereRules.OnOffY);
                    }

                    break;
                case ErgonP3SphereRules.SphActivate:
                    // T0: REMOVE STACK GAUGE APPENDAGE, REMOVE MOVE PARENT; T3 f0 ERGON_3RD_SHIELD_02
                    ErgonP2Var[ErgonP3Rules.PStack0 + s] = 0;
                    ErgonP2Var[ErgonP3SphereRules.PRose] &= ~(1 << s);
                    SphSpeed(i, 0, 0);
                    Emit("ErgonP3SphereActivate", ErgonAt(ErgonObjX(i), ErgonObjY(i)), s, p != null ? p.Id : -1);
                    break;
                case ErgonP3SphereRules.SphLoop:
                    // T0 LIMIT 1: Init_Chase (End = Chase_Time 10000 + now)
                    ErgonObj[b + ErgonObjRules.P0 + 2] = TickIndex + ErgonMsTicks(ErgonP3SphereRules.ChaseMs);
                    ErgonSetP(i, 5, (float)SphSpeedBase(s));
                    ErgonP2Var[ErgonP3SphereRules.PRose] &= ~(1 << s);
                    break;
                case ErgonP3SphereRules.SphShot:
                    // T4 f0 ERGON_3RD_CRYSTAL_EXP
                    ErgonObj[b + ErgonObjRules.Hit] = 0;
                    Emit("ErgonP3SphereShot", ErgonAt(ErgonObjX(i), ErgonObjY(i)), s, p != null ? p.Id : -1);
                    break;
                case ErgonP3SphereRules.SphEnd:
                    // T2 f0: Speed_Base < 3 -> clamp(x1.2, 1, 3); T1 f0: (player found) ACCEL move to (+52, -98) over f0..f1
                    if (SphSpeedBase(s) < ErgonP3SphereRules.SpeedMax)
                    {
                        ErgonP2Var[ErgonP3SphereRules.PSpeedN0 + s]++;
                    }

                    SphSpeed(i, 0, 0);
                    ErgonSetP(i, 3, (float)SphExactX(i));
                    ErgonSetP(i, 4, (float)SphExactY(i));
                    ErgonObj[b + ErgonObjRules.Aux2] = alive ? 1 : 0; // the move runs only when T1 found the player
                    break;
            }
        }

        int SphStep(int i)
        {
            int b = i * ErgonObjRules.Stride, s = ErgonObj[b + ErgonObjRules.Aux], cur = ErgonObj[b + ErgonObjRules.Cur];
            var p = SphSeatPlayer(s);
            bool alive = p != null && ErgonCanHit(p);
            double ph = SphPhaseMs(TickIndex, ErgonObj[b + ErgonObjRules.Cnt]), pph = ph - 1000.0 / 60.0;

            switch (cur)
            {
                case ErgonP3SphereRules.SphOff:
                    // T1 CHECK TIME EX 100: alive seat player without the gauge -> TELEPORT (+25, -125) + SET STACK GAUGE APPENDAGE -> On
                    if (ErEvery(ph, pph, ErgonP3SphereRules.CheckMs, false) && alive)
                    {
                        SphFollow(i, p, ErgonP3SphereRules.GaugeOffX, ErgonP3SphereRules.GaugeOffY);
                        SphSet(i, ErgonP3SphereRules.SphOn);
                    }

                    return 1;
                case ErgonP3SphereRules.SphOn:
                    if (alive)
                    {
                        SphFollow(i, p, ErgonP3SphereRules.OnOffX, ErgonP3SphereRules.OnOffY); // MOVE PARENT
                    }

                    if (ErEvery(ph, pph, ErgonP3SphereRules.CheckMs, false))
                    {
                        if (!alive)
                        {
                            SphSet(i, ErgonP3SphereRules.SphOff); // T1: REMOVE MOVE PARENT, SET STAND ACTION
                        }
                        else if (!ErgonAiHold && ErgonP2Var[ErgonP3Rules.PStack0 + s] >= ErgonP3StackMax) // S9
                        {
                            SphSet(i, ErgonP3SphereRules.SphActivate); // T2: t:getStackGaugeValue() >= o:Gauge_Max -> custom 1
                        }
                    }

                    return 1;
                case ErgonP3SphereRules.SphActivate:
                    if (SphAt(ph, pph, ErgonP3SphereRules.ActivateLoopMs))
                    {
                        SphSet(i, ErgonP3SphereRules.SphLoop); // T1 f3 -> custom 2
                    }

                    return 1;
                case ErgonP3SphereRules.SphLoop:
                    SphMove(i);

                    if (ErEvery(ph, pph, ErgonP3SphereRules.CheckMs, false))
                    {
                        // T1 CHECK TIME 100
                        if (SphCrystalOn(p))
                        {
                            SphToward(p, SphExactX(i), SphExactY(i), out double dx, out double dy, out double d);

                            if (d > ErgonP3SphereRules.ChaseShot)
                            {
                                double sp = Math.Max(ErgonP3SphereRules.ChaseMin, Math.Min(ErgonP3SphereRules.ChaseMax, d)) * SphSpeedBase(s);
                                SphSpeed(i, sp * dx / d, sp * dy / d);
                            }
                            else
                            {
                                SphSet(i, ErgonP3SphereRules.SphShot);
                                return 1;
                            }
                        }
                        else
                        {
                            SphSpeed(i, ErgonObjP(i, 0) * ErgonP3SphereRules.LostSpeedRate, ErgonObjP(i, 1) * ErgonP3SphereRules.LostSpeedRate);
                        }
                    }

                    if (TickIndex >= ErgonObj[b + ErgonObjRules.P0 + 2])
                    {
                        SphSet(i, ErgonP3SphereRules.SphEnd); // T2: Chase_Current_Time >= Chase_End_Time
                        return 1;
                    }

                    if (ErEvery(ph, pph, ErgonP3SphereRules.CheckMs, false) && !alive)
                    {
                        SphSet(i, ErgonP3SphereRules.SphEnd); // T3 player not found / T4 getPlayerDieState 2 / 3
                        return 1;
                    }

                    if (ErEvery(ph, pph, ErgonP3SphereRules.ChaseRoseCheckMs, false))
                    {
                        // T5 CHECK TIME 500: the stack rose since the last check -> Chase_End_Time + 500 (PROJECT RULE S3)
                        if ((ErgonP2Var[ErgonP3SphereRules.PRose] & 1 << s) != 0)
                        {
                            ErgonObj[b + ErgonObjRules.P0 + 2] += ErgonMsTicks(ErgonP3SphereRules.ChasePlusMs);
                        }

                        ErgonP2Var[ErgonP3SphereRules.PRose] &= ~(1 << s);
                    }

                    return 1;
                case ErgonP3SphereRules.SphShot:
                    SphMove(i);

                    if (ph < ErgonP3SphereRules.ShotHitMs && ErEvery(ph, pph, ErgonP3SphereRules.CheckMs, false) && p != null && ErgonCanHit(p))
                    {
                        // T0 IS IN FRAME 0, CHECK TIME 100: speed 200 x Speed_Base toward the crystal, 0 inside 50
                        SphToward(p, SphExactX(i), SphExactY(i), out double dx, out double dy, out double d);

                        if (d > ErgonP3SphereRules.ChaseShot)
                        {
                            double sp = ErgonP3SphereRules.ShotChase * SphSpeedBase(s);
                            SphSpeed(i, sp * dx / d, sp * dy / d);
                        }
                        else
                        {
                            SphSpeed(i, 0, 0);
                        }
                    }

                    if (SphAt(ph, pph, ErgonP3SphereRules.ShotHitMs))
                    {
                        SphShotHit(i, s, p);
                    }

                    if (SphAt(ph, pph, ErgonP3SphereRules.ShotLoopMs))
                    {
                        SphSet(i, ErgonP3SphereRules.SphLoop); // T3 f2 -> custom 2
                        return 1;
                    }

                    if (ErEvery(ph, pph, ErgonP3SphereRules.CheckMs, false) && p != null && p.Hp <= 0)
                    {
                        SphSet(i, ErgonP3SphereRules.SphEnd); // T5 t:isDead() == 1 -> custom 4
                    }

                    return 1;
                case ErgonP3SphereRules.SphEnd:
                    if (ErgonObj[b + ErgonObjRules.Aux2] != 0 && p != null)
                    {
                        // INTERPOLATION MOVE TARGET FRAME 0 1, OFFSET 52 -98, ACCEL (2u - u^2), TRACE MOVING TARGET
                        double u = Math.Min(1.0, ph / ErgonP3SphereRules.EndMoveMs), k = 2 * u - u * u;
                        var at = ErgonPx(p.Position);
                        double sx = ErgonObjP(i, 3), sy = ErgonObjP(i, 4);
                        SphSetExact(i, sx + (at.x + ErgonP3SphereRules.OnOffX - sx) * k, sy + (at.y + ErgonP3SphereRules.OnOffY - sy) * k);
                    }

                    if (SphAt(ph, pph, ErgonP3SphereRules.EndOffMs))
                    {
                        SphSet(i, ErgonP3SphereRules.SphOff); // T0 f3 SET STAND ACTION
                    }

                    return 1;
            }

            return 1;
        }

        // Activate_Shot f1 @720: T1 speed 0 + SHAKING 4 500; T2 seat crystal in r 80 -> owner SET HP 0, B4 3 restore beads; T6 enemies in r 80 -> stack_boom
        void SphShotHit(int i, int s, PlayerState p)
        {
            float x = ErgonObjX(i), y = ErgonObjY(i);
            SphSpeed(i, 0, 0);
            Emit("ErgonP3SphereBoom", ErgonAt(x, y), s, p != null ? p.Id : -1);

            if (SphCrystalOn(p) && CrystalInBand(p, x, y, 0, ErgonP3SphereRules.ShotRadius))
            {
                ErgonP3SetHp0(p, x, y, "ErgonP3SphereKill");
            }

            // B4: 109123369 x 3, POS 0 0 0, SET TOP PARENT (PROJECT RULE S2: also without a crystal hit)
            int point = PartyCountForErgon() < 4 ? ErgonP3SphereRules.RestoreSolo : ErgonP3SphereRules.RestoreFour;

            for (int n = 0; n < 3; n++)
            {
                float gx = ErHalf() ? -150 : 150, gz = ErHalf() ? -100 : 100; // SPLINE GUIDE POS rs(-150, 150) 0 rs(-100, 100)
                ErgonSpawn(ErgonP3Obj.RestoreBead, x, y, 1, gx, gz, point);
            }

            foreach (var q in Players)
            {
                if (ErgonCanHit(q) && GiantRingHits(q, x, y, ErgonP3SphereRules.ShotRadius, 0))
                {
                    // stack_boom.atk: bonus 200, damage, [stuck] -1000 (stuck not modelled), no stack / gauge / HP loss in the trigger
                    ErgonP3Hurt(i, q, ErgonP3SphereRules.BoomBonus, 0, 0, 0, 0, "ergon3_stack_boom");
                }
            }
        }

        // [SET HP] 0 on a crystal's owner (+ INOUT RADIAL BLUR, client); the p1check QA HP floor keeps 1
        void ErgonP3SetHp0(PlayerState p, float x, float y, string tag)
        {
            p.Hp = ErgonQaHpFloor ? 1f : 0f;
            Emit(tag, ErgonAt(x, y), 0, p.Id);
        }

        // ---------------- restore bead 109123369 ----------------
        int BeadStep(int i)
        {
            int b = i * ErgonObjRules.Stride;
            double ms = ErgonObjMs(i);

            if (ErgonObj[b + ErgonObjRules.Cur] == 0)
            {
                if (ms + 1e-6 >= ErgonP3SphereRules.RestoreFlyMs)
                {
                    // NEXT BEHAVIOR 2 -> Restore_End f0: summon master (boss) RESTORE HP o:Restore_Point PERMILL, R_ERGON_3RD_ABSORB
                    ErgonObj[b + ErgonObjRules.Cur] = 1;
                    ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                    long add = 0;

                    if (Boss.Hp > 0)
                    {
                        add = RaidHp.Round((double)Boss.MaxHp * ErgonObjP(i, 2) / 1000.0);
                        long before = Boss.Hp;
                        Boss.Hp = Math.Min(Boss.MaxHp, Boss.Hp + add);
                        add = Boss.Hp - before;
                    }

                    ErgonObj[b + ErgonObjRules.P0 + 3] = (int)Math.Min(int.MaxValue, add);
                    Emit("ErgonP3Restore", Boss.Position, add, -1);
                }

                return 1;
            }

            return SphPhaseMs(TickIndex, ErgonObj[b + ErgonObjRules.Cnt]) + 1e-6 >= ErgonP3SphereRules.RestoreEndMs ? 0 : 1; // f4 DESTROY
        }

        // ---------------- void bullet manager 109122932 ----------------
        void VoidState(int i, int cur)
        {
            int b = i * ErgonObjRules.Stride;
            ErgonObj[b + ErgonObjRules.Cur] = cur;
            ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
            ErgonObj[b + ErgonObjRules.Aux] = 0; // Off Init: ETC_Off 0, Neutralize_Off 0
        }

        bool VoidBossRecovering => ErgonNeutralized || ErgonInRecovery; // IS NEUTRALIZE RECOVERY STATE TRUE (reading)

        int VoidManagerStep(int i)
        {
            int b = i * ErgonObjRules.Stride;
            var bp = ErgonPx(Boss.Position);
            ErgonSetRowPos(i, bp.x, bp.y + 1); // FOLLOWING TARGET 1 1 1 at POS 0 1 80
            int act = ErgonAiVar[ErgonRules.VAct];
            double ph = SphPhaseMs(TickIndex, ErgonObj[b + ErgonObjRules.Cnt]), pph = ph - 1000.0 / 60.0;

            switch (ErgonObj[b + ErgonObjRules.Cur])
            {
                case 0:
                    // T1: End_Time (Init + Start_Interval 3000) reached -> T2 / T3 / T4 on (evaluated in the same pass)
                    if (ph + 1e-6 < ErgonP3SphereRules.VoidStartMs)
                    {
                        return 1;
                    }

                    VoidState(i, 1);
                    ph = 0;
                    pph = -1000.0 / 60.0;
                    goto case 1;
                case 1:
                    if (ErEvery(ph, pph, ErgonP3SphereRules.VoidIntervalMs, true) && !ErgonAiHold) // S9
                    {
                        VoidSummon(i); // T2 CHECK TIME EX o:Interval IMMEDIATE
                    }

                    if (VoidBossRecovering || act == ErgonP3SphereRules.ActE17 || act == ErgonP3SphereRules.ActE18)
                    {
                        VoidState(i, 2); // T3 / T4 -> custom 0 (Off)
                    }

                    return 1;
                case 2:
                    // Off T1 / T2 latch once each, T3 both -> SET STAND ACTION (Init again)
                    if (!VoidBossRecovering)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] |= 1;
                    }

                    if (act != ErgonP3SphereRules.ActE17 && act != ErgonP3SphereRules.ActE18 && act != ErgonP3SphereRules.ActE27)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] |= 2;
                    }

                    if (ErgonObj[b + ErgonObjRules.Aux] == 3)
                    {
                        VoidState(i, 0);
                        return 1;
                    }

                    if (ErEvery(ph, pph, ErgonP3SphereRules.VoidOffCheckMs, false))
                    {
                        // T4 CHECK TIME 100: every 109122933 / 109122931 -> DESTROY
                        for (int j = 0; j < ErgonObjRules.Cap; j++)
                        {
                            int k = ErgonObjKind(j);

                            if (k == ErgonP3Obj.VoidAnimal || k == ErgonP3Obj.VoidBullet)
                            {
                                ErgonKill(j);
                            }
                        }
                    }

                    return 1;
            }

            return 1;
        }

        // T2 B2: GET TARGET RANDOM 1 (a character) -> 109122931 POS 0 -100 0 ARG (3000, Target_X, Target_Y - 80)
        void VoidSummon(int i)
        {
            var into = new PlayerState[1];

            if (ErgonP3RandomTargets(into, 1) == 0)
            {
                return;
            }

            var t = ErgonPx(into[0].Position);
            float sx = ErgonObjX(i), sy = ErgonObjY(i) + ErgonP3SphereRules.AnimalSpawnY;
            float tx = t.x, ty = t.y + ErgonP3SphereRules.AnimalTargetY;
            // Warning Init_PreObject: Move = target - pos, Spline_X = Move_X x 0.5, Spline_Y = rs(-100, 100)
            float gy = ErHalf() ? -100 : 100;
            int a = ErgonSpawn(ErgonP3Obj.VoidAnimal, sx, sy, 1, ErgonP3SphereRules.AnimalLoopMs, sx, sy, tx, ty, (tx - sx) * .5f, gy);

            if (a >= 0)
            {
                Emit("ErgonP3VoidSummon", ErgonAt(sx, sy), 0, into[0].Id); // R_ERGON_3RD_DEVIL_SUMMON
            }
        }

        // ---------------- animal 109122931 ----------------
        // the SPLINE path (PROJECT RULE S5): P(u) = S + 2(1-u)u C + u^2 M, C = 2 G - M / 2 (G = guide, M = move, both from S)
        public static Vector2 ErgonP3SplineAt(float sx, float sy, float mx, float my, float gx, float gy, double u)
        {
            u = Math.Max(0, Math.Min(1, u));
            double cx = 2 * gx - mx / 2.0, cy = 2 * gy - my / 2.0;
            return new Vector2((float)(sx + 2 * (1 - u) * u * cx + u * u * mx), (float)(sy + 2 * (1 - u) * u * cy + u * u * my));
        }

        int AnimalStep(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = SphPhaseMs(TickIndex, ErgonObj[b + ErgonObjRules.Cnt] != 0 ? ErgonObj[b + ErgonObjRules.Cnt] : ErgonObj[b + ErgonObjRules.Born]);
            double pph = ph - 1000.0 / 60.0;

            switch (cur)
            {
                case 0:
                {
                    float sx = ErgonObjP(i, 1), sy = ErgonObjP(i, 2), tx = ErgonObjP(i, 3), ty = ErgonObjP(i, 4);

                    if (ph + 1e-6 >= ErgonP3SphereRules.AnimalWarnMs)
                    {
                        // NEXT BEHAVIOR 1 -> custom 0 (Start); Start T2 ON SET ACTION: face the nearest character
                        ErgonSetRowPos(i, tx, ty);
                        ErgonObj[b + ErgonObjRules.Cur] = 1;
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                        AnimalFace(i);
                        return 1;
                    }

                    var at = ErgonP3SplineAt(sx, sy, tx - sx, ty - sy, ErgonObjP(i, 5), ErgonObjP(i, 6), ph / ErgonP3SphereRules.AnimalWarnMs);
                    ErgonSetRowPos(i, at.x, at.y);
                    return 1;
                }
                case 1:
                    if (SphAt(ph, pph, ErgonP3SphereRules.AnimalStartMs))
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = 2; // T1 f5 -> custom 1 (Loop)
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                    }

                    return 1;
                case 2:
                    if (ErEvery(ph, pph, ErgonObjP(i, 0), false))
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = 3; // T0 CHECK TIME o:Loop_Time -> custom 2 (Attack)
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                    }

                    return 1;
                case 3:
                    if (SphAt(ph, pph, ErgonP3SphereRules.AnimalShotMs))
                    {
                        // T0 f3: SHAKING 1 50 + 109122933 POS 0 0 0 ARG (5, 10000)
                        float x = ErgonObjX(i), y = ErgonObjY(i);
                        int j = ErgonSpawn(ErgonP3Obj.VoidBullet, x, y, ErgonObj[b + ErgonObjRules.Dir], 0f);

                        if (j >= 0)
                        {
                            SphSetExact(j, x, y);
                            Emit("ErgonP3VoidShot", ErgonAt(x, y), 0, -1); // R_ERGON_3RD_DARK_SPHERE_APPEAR (bullet Start f0)
                        }
                    }

                    return SphAt(ph, pph, ErgonP3SphereRules.AnimalEndMs) || ph >= ErgonP3SphereRules.AnimalEndMs ? 0 : 1; // T1 f8 DESTROY
            }

            return 1;
        }

        // SET DIRECTION TO CHECKUP of GET TARGET 1 DISTANCE LOW among the characters (engine DISTANCE y / 0.29; PROJECT RULE S6)
        void AnimalFace(int i)
        {
            float x = ErgonObjX(i), y = ErgonObjY(i), best = float.MaxValue;
            int dir = ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Dir];

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var c = ErgonPx(p.Position);
                float dx = c.x - x, dy = (c.y - y) / .29f, d = dx * dx + dy * dy;

                if (d < best)
                {
                    best = d;
                    dir = Math.Abs(dx) < .5f ? dir : dx > 0 ? 1 : -1;
                }
            }

            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Dir] = dir;
        }

        // ---------------- void bullet 109122933 ----------------
        int VoidBulletStep(int i)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur];
            double ph = SphPhaseMs(TickIndex, ErgonObj[b + ErgonObjRules.Cnt] != 0 ? ErgonObj[b + ErgonObjRules.Cnt] : ErgonObj[b + ErgonObjRules.Born]);
            double pph = ph - 1000.0 / 60.0;
            float max = ErgonP3SphereRules.BulletSpeedMax;

            switch (cur)
            {
                case 0:
                    if (SphAt(ph, pph, ErgonP3SphereRules.BulletStartMs))
                    {
                        // T0 f2 -> custom 2 (Void_Loop); ON SET ACTION Init_Bullet: Speed = (5 cos rs(0,360), -5 sin rs(0,360)) = (5, 0) along the facing
                        ErgonObj[b + ErgonObjRules.Cur] = 1;
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                        float ix = ErgonP3SphereRules.BulletAccel * ErgonObj[b + ErgonObjRules.Dir], iy = 0;
                        ErgonSetP(i, 2, ix);
                        ErgonSetP(i, 3, iy);
                        SphSpeed(i, SphClamp(ErgonObjP(i, 0) + ix, -max, max), SphClamp(ErgonObjP(i, 1) + iy, -max, max));
                    }

                    return 1;
                case 1:
                {
                    SphMove(i);
                    double x = SphExactX(i), y = SphExactY(i);

                    if (ErEvery(ph, pph, ErgonP3SphereRules.BulletTurnMs, false))
                    {
                        // T1 CHECK TIME 200: damage-enabled crystals at distance >= 50 -> the nearest (S7) -> Update_Angle; none -> Update_Speed
                        PlayerState best = null;
                        double bd = double.MaxValue, bx = 0, by = 0;

                        foreach (var p in Players)
                        {
                            if (!SphCrystalOn(p))
                            {
                                continue;
                            }

                            SphToward(p, x, y, out double dx, out double dy, out double d);

                            if (d >= ErgonP3SphereRules.BulletMinDistance && d < bd)
                            {
                                best = p;
                                bd = d;
                                bx = dx;
                                by = dy;
                            }
                        }

                        if (best != null)
                        {
                            ErgonSetP(i, 2, (float)(ErgonP3SphereRules.BulletAccel * bx / bd));
                            ErgonSetP(i, 3, (float)(ErgonP3SphereRules.BulletAccel * by / bd));
                        }

                        SphSpeed(i, SphClamp(ErgonObjP(i, 0) + ErgonObjP(i, 2), -max, max), SphClamp(ErgonObjP(i, 1) + ErgonObjP(i, 3), -max, max));
                    }

                    if (ph + 1e-6 >= ErgonP3SphereRules.BulletTimeMs)
                    {
                        // T2: Bullet_Time -> speed 0, custom 0 (Void_End)
                        SphSpeed(i, 0, 0);
                        ErgonObj[b + ErgonObjRules.Cur] = 2;
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                        return 1;
                    }

                    if (ErEvery(ph, pph, ErgonP3SphereRules.BulletHitMs, false))
                    {
                        // T4 CHECK TIME 100: vulnerable crystal in r 50 -> owner SET HP 0
                        foreach (var p in Players)
                        {
                            int bit = 1 << (p.Id & 31);

                            if (SphCrystalOn(p) && (ErgonObj[b + ErgonObjRules.Hit] & bit) == 0 && CrystalInBand(p, (float)x, (float)y, 0, ErgonP3SphereRules.BulletRadius))
                            {
                                ErgonObj[b + ErgonObjRules.Hit] |= bit;
                                ErgonP3SetHp0(p, (float)x, (float)y, "ErgonP3VoidKill"); // + VoidBulletHit_00, R_ERGON_3RD_DARK_SPHERE_EXP
                            }
                        }
                    }

                    return 1;
                }
                case 2:
                    return ph + 1e-6 >= ErgonP3SphereRules.BulletEndMs ? 0 : 1; // Void_End f2 DESTROY
            }

            return 1;
        }

        static double SphClamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
