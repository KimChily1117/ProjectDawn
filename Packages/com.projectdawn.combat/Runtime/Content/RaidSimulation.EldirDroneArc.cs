#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v192 (user 2026-11-14: "공격 19·20 구현 진행"): Eldir phase 1's source normal attacks 19 and 20 (group D_A, "drone ark").
    //   attack 19 = attack_5_drone_ark_0 (Normal_Casting_0, [UNINTERRUPTIBLE]; frame 7 -> [SET FRAME] 0 = an 840 ms loop):
    //     ON SET ACTION Drone_Count = 0, TARGET CASTING 1500 -> large_drone_ark 490018036 at (R, rr(U + 50, D - 50), 250) FIX LEFT; then two
    //     triggers take turns, [CHECK TIME EX] 2500 each: (L, U + rr(100, 50), 250) FIX RIGHT / (R, D - rr(100, 50), 250) FIX LEFT;
    //     [CHECK TIME] 16000 -> the three triggers off; frame 10 -> casting end effects, [RESTART COOLTIME] 19; the ANI's end = the end.
    //   large_drone_ark: Drone2Appear_Drone (frame 3 = 1390 ms) -> Drone_Ark_A_Circle: [CHECK TIME EX] 150 [REPEAT] 4 -> angle += 90 and
    //     a target_set_da 490018026 by [CREATE PASSIVEOBJECT CIRCLE] (distance 50, ZPOS 25, rate 0.29, START ANGLE = the angle,
    //     FOLLOWING TARGET); [CHECK TIME EX] 720 [REPEAT] 1 -> Drone_Ark_A_Circle_Move: 300 px/s, 2000 px ahead (its own direction), then gone.
    //   target_set_da (type 1 = Target_Set_DA_Circle, Dummy.ani: [ATTACK SPHERE] -27 -15 -28 53 30 57 on every frame, Arc_Damage bonus 30):
    //     [SET REVOLUTION] round its large drone: RPM 6, POS 0 0 -225, [NOT USE ZPOS], [CHANGE RADIUS] 1 350 4000 500,
    //     [STARTUP CURRENT POSITION], ELLIPSE_RATE 29; a chain line to the drone; [CHECK TIME] 300 -> [ATTACKRECT] RESET, and gone when
    //     its large drone is gone.
    //   attack 20 = attack_5_drone_ark_1 (Normal_Casting_0, SET DIRECTION TO TARGET, c:Pattern_Order 9, frame 10 = 1200 ms -> Hook_Air 0)
    //     -> Hook_Air_Start (930 ms) -> Hook_Air_Move behaviour 9 (500 px/s to (mapCenterX, 300, 120)) -> Hook_Air_End (frame 6 = 730 ms:
    //     Pattern_Order 9 -> D_A 2) -> attack_5_drone_ark_2 (Extra_Casting, [UNINTERRUPTIBLE]):
    //       frame 5 (960 ms): Eldir's [SET REVOLUTION] (RPM 5, RADIUS 100, POS 0 0 50, START ANGLE 0, [CHANGE RADIUS] 1 450 1000 0,
    //         ELLIPSE_RATE 29, [USE FIRST POS]) handed to ten drone_ark 490018027 by [CREATE PASSIVEOBJECT CIRCLE] (distance 100, ZPOS 50,
    //         rate 0.29, [USE REVOLUTION]), args type 1 = Drone_Rush_A_Angle;
    //       frame 6 (1110 ms): every enemy at [DISTANCE] <= 300 is hit (Attack_Normal bonus 100), a hammer_attack 109121959 (0.2, 155), and
    //         the [CHARACTER PARRYING CHECKER] (CHECK FRAME 6, VIOLET CIRCLE 600 from the action's start) finishes. A parry: gauge + 15,
    //         parry count + 1, the drones and the hammer are destroyed, Eldir [SET CUSTOM ACTION] 5 = Lesser_Groggy;
    //       frame 8 (1610 ms) -> attack_5_drone_ark_3 (Scan_Survival_Loop, [CHECK TIME] 10000) -> attack_5_drone_ark_4 (Extra_Casting_End:
    //         Pattern_Order 0; frame 4 (460 ms) the drones -> Drone_Out_A; frame 6 (1040 ms) [RESTART COOLTIME] 20, stand).
    //   drone_ark: Drone1Appear_Drone (frame 3 = 1490 ms) -> Drone_Rush_A_Angle (Drone_Arc.ani: [ATTACK SPHERE] -27 -15 -28 53 30 57,
    //     Arc_Damage bonus 50): with Eldir alive [CHECK TIME EX] rr(1000, 1500) (no [REPEAT]) -> an arc_attack 109121958 following it, args
    //     (800, rr(100, 300), angle 0); [CHECK TIME] 300 -> [ATTACKRECT] RESET.
    //   arc_attack (Arc.act): every player at [DISTANCE] < radius gets an arc_strike following them; none -> one at the radius, angle 0,
    //     [MOVABLE POS ONLY], following the arc (= the drone). arc_strike: the tower's (RaidSimulation.EldirBuild.cs): 800 ms red CIRCLE,
    //     then frames 0-5 [DISTANCE] < 55 (bonus 105).
    //   lesser_groggy (custom 5): Groggy.ani (frame 7 -> 0 = an 1190 ms loop), damage taken + 75 % for 4000 ms, PROC 1 off, an
    //     object_remover (its list holds 490018026 / 27 / 36, 109121952 / 58 -- not the hammer 109121959) and the structures' removals;
    //     [CHECK TIME] 3900 -> [RESTART COOLTIME] 20, PROC 1 on, [SET FRAME] 8 -> the ANI's end.
    //     box (centre = min + size / 2, semi-axes = size / 2) must hold the box point closest to its centre (sum of squares <= 1).
    //     no [REPEAT] (or 0) = for ever; [REPEAT] N = N times in all, an [IMMEDIATE] one included.
    //     leaves it; [USE FIRST POS] fixes the centre; [STARTUP CURRENT POSITION] takes angle and radius from the current position.
    // Readings that are not certain (marked in code):
    //   * rr(100, 50) (reversed bounds) = 50 .. 100 (the engine's rr was not found);
    //   * a trigger turned on by another trigger's behaviour is first evaluated on the same tick (attack 19's drones every 150 ticks);
    //   * arc_attack's [IS TARGET STATES OR] -1 0 1 3 6 7 8 is not applied (the state numbers were not mapped): every live player counts;
    //   * the frame-6 parry is the guard system's own (a player inside the violet circle who parries the hit), as Anima's checker;
    //   * Eldir's facing before 19 = towards the closest player (19 has no SET DIRECTION; as the other Eldir attacks);
    //   * a player's height = JumpHeight x 65 px; a player with Invulnerable > 0 is not touched by the spheres.
    // Not built: hard difficulty, the drone_ark's other actions (Ring / Circle / Rotate: not used by 19 / 20), sounds.
    public static class EldirArcRules
    {
        // attack 19
        public const int CastMs = 1500, DroneEveryTicks = 150, LoopUnits = 2520, StopUnits = 48000, CoolUnits = 3600, EndUnits = 6420, TickUnits = 50;
        public const float LargeZ = 250f, LargeSpeed = 300f, LargeTravel = 2000f;
        public const int LargeAppearMs = 1390, SphereEveryUnits = 450, SphereCount = 4, LargeMoveMs = 720;
        public const float SphereDistance = 50f,
            SphereZ = 25f,
            SphereRpm = 6f,
            SphereRadiusTo = 350f,
            SphereGrowMs = 4000f,
            SphereGrowDelayMs = 500f,
            SphereBonus = 30f;
        public const int ResetUnits = 900;
        // the [ATTACK SPHERE] of Dummy.ani / Drone_Arc.ani
        public const float SX = -27, SY = -15, SZ = -28, SW = 53, SD = 30, SH = 57;
        // attack 20
        public const int CastMs20 = 1200,
            HookStartMs = 930,
            HookEndMs = 730,
            DroneMs = 960,
            SlamMs = 1110,
            ExtraEndMs = 1610,
            ScanUnits = 30000,
            OutMs = 460,
            EndMs = 1040;
        public const float FlySpeed = 500f, HoverY = 300f, HookHeight = 120f;
        public const int DroneCount = 10, DroneAppearTicks = 89, DroneOutTicks = 101;
        public const float DroneDistance = 100f, DroneZ = 50f, DroneRpm = 5f, DroneRadiusTo = 450f, DroneGrowMs = 1000f, DroneBonus = 50f;
        public const int ArcMinMs = 1000, ArcMaxMs = 1500, ArcRadiusMin = 100, ArcRadiusMax = 300;
        public const float SlamRadius = 300f, SlamBonus = 100f, SlamWarnSize = 600f;
        public const int GaugeParry = 15;
        // Lesser_Groggy
        public const int GroggyMs = 4000, GroggyCoolUnits = 11700, GroggyEndMs = 340, GroggyRatePct = 175;
        public const float HeightPx = 65f, Rate = .29f;

        public static bool SphereHitsBox(
            float sx,
            float sy,
            float sz,
            float sw,
            float sd,
            float sh,
            float bx,
            float by,
            float bz,
            float bw,
            float bd,
            float bh)
        {
            if (sw == 0 || sd == 0 || sh == 0 || bw == 0 || bd == 0 || bh == 0)
            {
                return false;
            }

            if (sx + sw < bx || bx + bw < sx || sy + sd < by || by + bd < sy || sz + sh < bz || bz + bh < sz)
            {
                return false;
            }

            float cx = sx + sw * .5f, cy = sy + sd * .5f, cz = sz + sh * .5f;
            float px = cx < bx
                ? bx
                : cx > bx + bw ? bx + bw : cx,
                py = cy < by ? by : cy > by + bd ? by + bd : cy,
                pz = cz < bz ? bz : cz > bz + bh ? bz + bh : cz;
            return 4f / (sd * sd) * (py - cy) * (py - cy) + 4f / (sw * sw) * (px - cx) * (px - cx) + 4f / (sh * sh) * (pz - cz) * (pz - cz) <= 1f;
        }

        // a revolution's position: (trunc(cos a R), trunc(sin a R rate)), y down
        public static Vector2 Revolve(Vector2 centrePx, double deg, float r)
        {
            double a = deg * Math.PI / 180;
            return new Vector2(centrePx.x + (int)(Math.Cos(a) * r), centrePx.y + (int)(Math.Sin(a) * r * Rate));
        }
    }

    public partial class RaidSimulation
    {
        public const string EldirDaClock = "EldirDaClock",
            EldirDaSlam = "EldirDaSlam",
            EldirArcSphereHit = "EldirArcSphereHit",
            EldirArcDroneHit = "EldirArcDroneHit";
        // the running attack 19 / 20 (19: phase 10 the casting loop, 11 after [CHECK TIME] 16000; 20: 1 D_A_1, 2 Hook_Air_Start, 3 Hook_Air_Move,
        //  4 Hook_Air_End, 5 D_A_2, 6 D_A_3, 7 D_A_4; 20 Lesser_Groggy), its first tick, Eldir's facing, the ANI's frame-0 tick (19 / groggy
        //  loops), attack 19's next drone tick and drone count, the hover point, attack 20's revolution centre. Checkpointed.
        public int EldirDaPhase, EldirDaPhaseTick, EldirDaFacing = 1, EldirDaLoopTick, EldirDaNext, EldirDaCount;
        public Vector2 EldirDaDest, EldirDaCentre;
        [ThreadStatic] static RaidDamageBoxes.Box[] daBoxes;

        void EldirDaSetPhase(int phase, float seconds, float local = 0)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == EldirDaClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            EldirDaPhase = phase;
            EldirDaPhaseTick = TickIndex;

            if (phase == 0)
            {
                return;
            }

            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, seconds, .02f, .02f, 0, EldirDaClock);
            clock.SourceAction = phase;
            clock.Facing = EldirDaFacing;
            clock.RotationDegrees = local; // phase 11 / 20: the ANI time (ms) at the phase's start, for the presentation
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;
        }

        void BeginEldirLargeArc()
        {
            EldirNormalAttack = 19;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[6] = TickIndex + MsTicks(EldirNormalCooltimeMs[6]); // reading: the cooltime also starts with the attack
            var target = ClosestAlivePlayer();
            EldirDaFacing = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = 20f;
            Boss.PatternName = "연구소장 엘디르 · 드론 아크 (대형 드론이 끄는 구체를 피하기)";
            EldirDaLoopTick = TickIndex;
            EldirDaNext = TickIndex + MsTicks(EldirArcRules.CastMs);
            EldirDaCount = 0; // Ark_Drone_Reset: Drone_Count = 0
            EldirDaSetPhase(10, 20f);
            Emit("EldirDroneArcAttack", Boss.Position, 19, -1);
        }

        void BeginEldirArcRing()
        {
            EldirNormalAttack = 20;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[7] = TickIndex + MsTicks(EldirNormalCooltimeMs[7]);
            var target = ClosestAlivePlayer();
            EldirDaFacing = target != null && target.Position.x < Boss.Position.x ? -1 : 1; // Ex_Casting_Start: SET DIRECTION TO TARGET
            EldirPatternOrder = 9; // Pattern_Set_DA_2
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirArcRules.CastMs20 / 1000f;
            Boss.PatternName = "연구소장 엘디르 · 드론 아크 (보라색 원: 패링하면 작은 그로기)";
            EldirDaSetPhase(1, EldirArcRules.CastMs20 / 1000f);
            Emit("EldirDroneArcAttack", Boss.Position, 20, -1);
        }

        void EldirDaEnd()
        {
            EldirDaSetPhase(0, 0);
            EldirNormalAttack = -1;
            EldirNormalUntil = TickIndex;
        }

        int EldirRrAny(int a, int b) => a <= b ? EldirRrF(a, b) : EldirRrF(b, a); // reading: rr() with reversed bounds
        bool EldirDaGroggy => (EldirNormalAttack == 20 || EldirNormalAttack == 19) && EldirDaPhase == 20;

        void UpdateEldirDroneArcAttack()
        {
            if (!IsNabel)
            {
                return;
            }

            bool here = NabelStage == 1 && NabelBossPhase == 1 && Boss.Hp > 0 && Mode == EncounterMode.Fighting;
            bool cut = Boss.StaggerTime > 0
                || NabelMechanicVulnerable && !EldirDaGroggy; // neutralize / groggy: object_remover lists 490018026 / 27 / 36
            if (!here || cut)
            {
                if (EldirNormalAttack == 19 || EldirNormalAttack == 20)
                {
                    EldirDaEnd();
                }

                EldirRemoveArcObjects();
                return;
            }

            UpdateEldirArcObjects();

            if (EldirNormalAttack != 19 && EldirNormalAttack != 20)
            {
                return;
            }

            if (NabelMechanicKind >= 0)
            {
                EldirDaEnd();
                return;
            } // a main pattern cut the action; its objects stay
            int age = TickIndex - EldirDaPhaseTick, units = age * EldirArcRules.TickUnits;

            switch (EldirDaPhase)
            {
                case 10:
                case 11:
                    {
                        int local = (TickIndex - EldirDaLoopTick) * EldirArcRules.TickUnits;

                        if (EldirDaPhase == 10)
                        {
                            if (local >= EldirArcRules.LoopUnits)
                            {
                                EldirDaLoopTick = TickIndex;
                                local = 0;
                            } // frame 7 -> [SET FRAME] 0
                            if (TickIndex >= EldirDaNext)
                            {
                                EldirLargeDrone(EldirDaCount++);
                                EldirDaNext += EldirArcRules.DroneEveryTicks;
                            }

                            if (units > EldirArcRules.StopUnits)
                            {
                                EldirDaSetPhase(11, (EldirArcRules.EndUnits - local) / 3000f, local / 3f);
                                EldirDaPhaseTick = EldirDaLoopTick;
                            } // [CHECK TIME] 16000: the loop ends
                            return;
                        }

                        // phase 11 counts from the ANI's frame 0 (EldirDaPhaseTick = the loop's frame-0 tick)
                        if (local >= EldirArcRules.CoolUnits && local - EldirArcRules.TickUnits < EldirArcRules.CoolUnits)
                        {
                            EldirNormalReady[6] = TickIndex + MsTicks(EldirNormalCooltimeMs[6]); // frame 10: [RESTART COOLTIME] 19
                        }

                        if (local >= EldirArcRules.EndUnits)
                        {
                            EldirDaEnd();
                        }

                        return;
                    }
                case 1:
                    if (age >= MsTicks(EldirArcRules.CastMs20))
                    {
                        EldirDaSetPhase(2, EldirArcRules.HookStartMs / 1000f);
                    }

                    return;
                case 2:
                    if (age >= MsTicks(EldirArcRules.HookStartMs))
                    {
                        EldirDaDest = EldirMap(EldirCentreX, EldirArcRules.HoverY);
                        EldirDaSetPhase(3, 60f);
                    }
                    return;
                case 3:
                    {
                        var a = EldirPx(Boss.Position);
                        var b = EldirPx(EldirDaDest);
                        float dx = b.x - a.x,
                            dy = b.y - a.y,
                            len = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = EldirArcRules.FlySpeed * FixedStep;

                        if (len > step)
                        {
                            Boss.Position = EldirMap(a.x + dx / len * step, a.y + dy / len * step);
                            return;
                        }

                        Boss.Position = EldirDaDest;
                        EldirDaSetPhase(4, EldirArcRules.HookEndMs / 1000f);
                        return;
                    }
                case 4:
                    if (age >= MsTicks(EldirArcRules.HookEndMs))
                    {
                        Boss.ActionSequence++;
                        Boss.ActionElapsed = 0;
                        Boss.ActionDuration = EldirArcRules.ExtraEndMs / 1000f;
                        EldirDaSetPhase(5, EldirArcRules.ExtraEndMs / 1000f);
                    }
                    return;
                case 5:
                    if (age == MsTicks(EldirArcRules.DroneMs))
                    {
                        EldirArcDrones();
                    }

                    if (age == MsTicks(EldirArcRules.SlamMs))
                    {
                        EldirArcSlam();
                    }

                    if (age >= MsTicks(EldirArcRules.ExtraEndMs))
                    {
                        EldirDaSetPhase(6, EldirArcRules.ScanUnits / 3000f + FixedStep);
                    }

                    return;
                case 6:
                    if (units > EldirArcRules.ScanUnits)
                    {
                        EldirPatternOrder = 0;
                        EldirDaSetPhase(7, 1.19f);
                    } // D_A_4: Order_Reset
                    return;
                case 7:
                    if (age == MsTicks(EldirArcRules.OutMs))
                    {
                        foreach (var d in EldirObjects)
                        {
                            if (d.Active && d.Kind == NabelObjectiveKind.EldirArcDrone && d.State < 9)
                            {
                                EldirState(d, 9); // Drone_Out_A
                            }
                        }
                    }

                    if (age >= MsTicks(EldirArcRules.EndMs))
                    {
                        EldirNormalReady[7] = TickIndex + MsTicks(EldirNormalCooltimeMs[7]);
                        EldirDaEnd();
                    } // [RESTART COOLTIME] 20, stand
                    return;
                case 20: // Lesser_Groggy: frame 7 -> 0 until [CHECK TIME] 3900 ([RESTART COOLTIME] 20, [SET FRAME] 8), then frames 8-9 (340 ms)
                    if (EldirDaNext == int.MaxValue)
                    {
                        if (units > EldirArcRules.GroggyCoolUnits)
                        {
                            EldirNormalReady[7] = TickIndex + MsTicks(EldirNormalCooltimeMs[7]);
                            EldirDaNext = TickIndex;
                        }
                    }
                    else if (TickIndex >= EldirDaNext + MsTicks(EldirArcRules.GroggyEndMs))
                    {
                        EldirDaEnd();
                    }

                    return;
            }
        }

        // ---- attack 19 ----
        // large drone (Kind EldirLargeDrone): Direction its facing; Variant its number in the attack; Progress L_Drone_Ark_Angle; Counter the
        //  spheres made; Anchor where its move began; State 0 appear, 1 circle, 2 move
        void EldirLargeDrone(int k)
        {
            float L = EldirRoomMinX, R = EldirRoomMaxX, U = EldirRoomMinY, D = EldirRoomMaxY, x, y;
            int face;

            if (k == 0)
            {
                x = R;
                y = EldirRrF((int)U + 50, (int)D - 50);
                face = -1;
            }
            else if (k % 2 == 1)
            {
                x = L;
                y = U + EldirRrAny(100, 50);
                face = 1;
            }
            else
            {
                x = R;
                y = D - EldirRrAny(100, 50);
                face = -1;
            }

            var d = EldirSpawn(NabelObjectiveKind.EldirLargeDrone, EldirMap(x, y), -1);
            d.Direction = face;
            d.Variant = k;
            d.Progress = 0;
            d.Counter = 0;
            d.State = 0;
            Emit("EldirLargeDrone", d.Position, k, -1);
        }

        void UpdateEldirLargeDrone(NabelObjective d)
        {
            int age = EldirAge(d);

            if (d.State == 0)
            {
                if (age >= MsTicks(EldirArcRules.LargeAppearMs))
                {
                    EldirState(d, 1);
                    age = 0;
                }
                else
                {
                    return;
                }
            }

            if (d.State == 1)
            {
                int units = age * EldirArcRules.TickUnits;

                while (d.Counter < EldirArcRules.SphereCount && units >= EldirArcRules.SphereEveryUnits * (d.Counter + 1))
                {
                    d.Counter++;
                    d.Progress += 90;
                    EldirArcSphere(d);
                } // [CHECK TIME EX] 150 [REPEAT] 4
                if (age >= MsTicks(EldirArcRules.LargeMoveMs))
                {
                    EldirState(d, 2);
                    d.Anchor = d.Position;
                } // Drone_Ark_A_Circle_Move
                return;
            }

            float run = Math.Min(EldirArcRules.LargeTravel, age * EldirArcRules.LargeSpeed * FixedStep);
            var a = EldirPx(d.Anchor);
            d.Position = EldirMap(a.x + d.Direction * run, a.y);

            if (run >= EldirArcRules.LargeTravel)
            {
                d.Active = false;
                Emit("EldirLargeDroneOut", d.Position, d.Id, -1);
            }
        }

        // sphere (Kind EldirArcSphere): OwnerId its large drone; Direction its facing (the drone's); StartHeight its z; ArcHeight the
        //  revolution's angle at its start (deg, y down); Hp the radius at its start; Counter the players hit since the last [ATTACKRECT] RESET
        //  (bit per id); NextActionTick the [CHECK TIME] 300 base (1/3 ms)
        void EldirArcSphere(NabelObjective drone)
        {
            var c = EldirPx(drone.Position);
            double a = drone.Progress * Math.PI / 180;
            float x = c.x + (int)(Math.Cos(a) * EldirArcRules.SphereDistance),
                y = c.y + (int)(Math.Sin(a) * EldirArcRules.SphereDistance * EldirArcRules.Rate);
            var s = EldirSpawn(NabelObjectiveKind.EldirArcSphere, EldirMap(x, y), drone.Id);
            s.Direction = drone.Direction;
            s.StartHeight = EldirArcRules.SphereZ;
            s.State = 0;
            s.Counter = 0;
            s.NextActionTick = 0;
            // [STARTUP CURRENT POSITION]: angle = atan2((y - cy) / rate, x - cx), radius = trunc(that distance)
            float dx = x - c.x, dy = (y - c.y) / EldirArcRules.Rate;
            s.ArcHeight = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
            s.Hp = (int)Math.Sqrt(dx * dx + dy * dy);
        }

        void UpdateEldirArcSphere(NabelObjective s)
        {
            int age = EldirAge(s);
            float ms = age * 1000f / 60f;
            NabelObjective drone = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Id == s.OwnerId && o.Kind == NabelObjectiveKind.EldirLargeDrone)
                {
                    drone = o;
                    break;
                }
            }

            if (drone != null)
            {
                float r = s.Hp;

                if (ms > EldirArcRules.SphereGrowDelayMs)
                {
                    r = s.Hp + (EldirArcRules.SphereRadiusTo - s.Hp) * Math.Min(
                        1f,
                        (ms - EldirArcRules.SphereGrowDelayMs) / EldirArcRules.SphereGrowMs);
                }

                {
                    var v = EldirArcRules.Revolve(EldirPx(drone.Position), s.ArcHeight + EldirArcRules.SphereRpm * 6.0 * ms / 1000.0, r);
                    s.Position = EldirMap(v.x, v.y);
                }
            }

            int units = age * EldirArcRules.TickUnits;

            if (units - s.NextActionTick > EldirArcRules.ResetUnits)
            {
                s.NextActionTick += EldirArcRules.ResetUnits;
                s.Counter = 0;

                if (drone == null)
                {
                    s.Active = false;
                    return;
                }
            } // [CHECK TIME] 300
            EldirSphereContact(s, EldirArcRules.SphereBonus, EldirArcSphereHit);
        }

        // the [ATTACK SPHERE] against every player's current [DAMAGE BOX]es; a player is hit once until the next [ATTACKRECT] RESET
        void EldirSphereContact(NabelObjective s, float bonus, string tag)
        {
            var c = EldirPx(s.Position);
            float x0 = s.Direction < 0 ? -(EldirArcRules.SX + EldirArcRules.SW) : EldirArcRules.SX;
            float sx = c.x + x0, sy = c.y + EldirArcRules.SY, sz = s.StartHeight + EldirArcRules.SZ;

            if (daBoxes == null)
            {
                daBoxes = new RaidDamageBoxes.Box[8];
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0
                    || p.Departed
                    || p.RoomId != BossRoom
                    || p.Invulnerable > 0f
                    || p.Id < 0
                    || p.Id > 30
                    || (s.Counter & (1 << p.Id)) != 0)
                {
                    continue;
                }

                var q = EldirPx(p.Position);
                float pz = p.JumpHeight * EldirArcRules.HeightPx;
                int n = PlayerDamageBoxes(p, daBoxes);

                for (int k = 0; k < n; k++)
                {
                    var b = daBoxes[k];

                    if (!EldirArcRules.SphereHitsBox(
                        sx,
                        sy,
                        sz,
                        EldirArcRules.SW,
                        EldirArcRules.SD,
                        EldirArcRules.SH,
                        q.x + b.X,
                        q.y + b.Y,
                        pz + b.Z,
                        b.W,
                        b.D,
                        b.H))
                    {
                        continue;
                    }

                    s.Counter |= 1 << p.Id;
                    float end = 0;
                    var hit = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(bonus), tag);
                    hit.TargetId = p.Id;
                    AddEnemy(hit, 0, ref end);
                    hit.RoomId = BossRoom;
                    Emit(tag, p.Position, s.Id, p.Id);
                    break;
                }
            }
        }

        // ---- attack 20 ----
        // drone (Kind EldirArcDrone): Progress its revolution's start angle (deg); SpawnTick the revolution's start; Required the arc interval
        //  (ms, rr(1000, 1500) once); Hp the arc [CHECK TIME EX] base and MaxHp the [CHECK TIME] 300 base (1/3 ms, from Drone_Rush_A_Angle's
        //  start); Counter the players hit since the last reset; StartHeight its z; State 0 appear, 1 Drone_Rush_A_Angle, 9 Drone_Out_A
        void EldirArcDrones()
        {
            EldirDaCentre = Boss.Position; // [USE FIRST POS]
            var c = EldirPx(Boss.Position);

            for (int i = 0; i < EldirArcRules.DroneCount; i++)
            {
                int ang = 360 * i / EldirArcRules.DroneCount;
                double a = ang * Math.PI / 180;
                float x = c.x + (int)(Math.Cos(a) * EldirArcRules.DroneDistance),
                    y = c.y + (int)(Math.Sin(a) * EldirArcRules.DroneDistance * EldirArcRules.Rate);
                var d = EldirSpawn(NabelObjectiveKind.EldirArcDrone, EldirMap(x, y), -1);
                d.Direction = EldirDaFacing;
                d.Progress = ang;
                d.StartHeight = EldirArcRules.DroneZ;
                d.State = 0;
                d.Counter = 0;
            }

            Emit("EldirArcDrones", Boss.Position, EldirArcRules.DroneCount, -1);
        }

        void EldirArcSlam()
        {
            float end = 0;
            var z = Ellipse(
                Boss.Position,
                new Vector2(EldirArcRules.SlamRadius / EldirPxX, EldirArcRules.SlamRadius * EldirBuildRules.Depth / EldirPxY),
                0,
                FixedStep * 2,
                .1f,
                Bonus(EldirArcRules.SlamBonus),
                EldirDaSlam);
            z.GuardCue = 2;
            AddEnemy(z, 0, ref end);
            z.RoomId = BossRoom; // VIOLET: the frame-6 [CHARACTER PARRYING CHECKER]
            var ring = EldirSpawn(NabelObjectiveKind.EldirHammerRing, Boss.Position, -1);
            ring.State = 0;
            ring.Variant = 1; // hammer_attack (0.2, 155) of attack 20
            Emit("EldirArcSlam", Boss.Position, 0, -1);

            if (EldirParryQa)
            {
                EldirArcParried(z); // QA only, default OFF: as if a player had parried the violet checker on its first tick
            }
        }
        // QA only (default OFF): PROJECT_DAWN_QA_ELDIR_PARRY=1 on the process that runs the simulation (the LOCAL SERVER ONLY,
        //  Run-Nabel4Trace.ps1 -EldirParry) counts attack 20's violet slam as parried, through the parry branch's own entry
        //  (EldirArcParried), so that Lesser_Groggy reaches live clients through confirmed state. No rule changes.
        public static bool EldirParryQa = ReadEldirParryQa();

        static bool ReadEldirParryQa()
        {
            try
            {
                return Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ELDIR_PARRY") == "1";
            }
            catch
            {
                return false;
            }
        }

        // ON FINISH CHARACTER PARRYING CHECKER with a success (called from DamagePlayer's parry branch)
        void EldirArcParried(AttackZone z)
        {
            if (EldirNormalAttack != 20 || EldirDaPhase != 5)
            {
                return;
            }

            EldirDataGauge += EldirArcRules.GaugeParry; // Guard_Benefit: Pulse_Stack_Gauge + 15
            foreach (var o in EldirObjects)
            {
                if (o.Active
                    && (o.Kind == NabelObjectiveKind.EldirArcDrone || o.Kind == NabelObjectiveKind.EldirHammerRing && o.Variant == 1))
                {
                    o.Active = false; // SET_ACTION_PARRYING_DESTROY
                }
            }

            EldirLesserGroggy();
            Emit("EldirArcParry", Boss.Position, EldirDataGauge, -1);
        }

        void EldirLesserGroggy()
        {
            NabelVulnerableUntilTick = TickIndex + MsTicks(EldirArcRules.GroggyMs);
            EldirGroggyUntil = NabelVulnerableUntilTick;
            EldirGroggyRatePct = EldirArcRules.GroggyRatePct;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = 4.24f;
            Boss.PatternName = "드론 아크 패링 · 작은 그로기 (받는 피해 75% 증가)";
            EldirDaNext = int.MaxValue;
            EldirDaSetPhase(20, 4.24f);
            EldirRemoveStructures();
            EldirRemoveArcObjects(); // the object_remover and the structures' removals
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Kind == NabelObjectiveKind.EldirArcStrike)
                {
                    o.Active = false;
                }
            } // 109121952 is on the remover's list
            EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.EldirArcStrike);
            Emit("EldirLesserGroggy", Boss.Position, 0, -1);
        }

        void UpdateEldirArcDrone(NabelObjective d)
        {
            int age = EldirAge(d), life = TickIndex - d.SpawnTick;
            float ms = life * 1000f / 60f;

            if (d.State < 9)
            { // the revolution round Eldir's fixed point: radius 100 -> 450 in 1000 ms, 5 rpm
                float r = EldirArcRules.DroneDistance + (EldirArcRules.DroneRadiusTo - EldirArcRules.DroneDistance) * Math.Min(
                    1f,
                    ms / EldirArcRules.DroneGrowMs);
                var v = EldirArcRules.Revolve(EldirPx(EldirDaCentre), d.Progress + EldirArcRules.DroneRpm * 6.0 * ms / 1000.0, r);
                d.Position = EldirMap(v.x, v.y);
            }

            if (d.State == 0)
            {
                if (age < EldirArcRules.DroneAppearTicks)
                {
                    return;
                }

                EldirState(d, 1);
                age = 0;
                d.Required = EldirRrF(EldirArcRules.ArcMinMs, EldirArcRules.ArcMaxMs);
                d.Hp = 0;
                d.MaxHp = 0;
            }

            if (d.State == 9)
            {
                if (age >= EldirArcRules.DroneOutTicks)
                {
                    d.Active = false;
                }

                return;
            }

            int units = age * EldirArcRules.TickUnits;

            if (units - d.MaxHp > EldirArcRules.ResetUnits)
            {
                d.MaxHp += EldirArcRules.ResetUnits;
                d.Counter = 0;
            } // [CHECK TIME] 300: [ATTACKRECT] RESET
            if (units - d.Hp >= d.Required * 3)
            {
                d.Hp += d.Required * 3;
                EldirDroneArcAttack(d);
            } // [CHECK TIME EX] rr(1000, 1500), for ever
            EldirSphereContact(d, EldirArcRules.DroneBonus, EldirArcDroneHit);
        }

        // arc_attack (800, rr(100, 300), 0) at the drone
        void EldirDroneArcAttack(NabelObjective d)
        {
            int radius = EldirRrF(EldirArcRules.ArcRadiusMin, EldirArcRules.ArcRadiusMax);
            bool any = false;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                if (EldirSprayRules.Distance(EldirPx(d.Position), EldirPx(p.Position)) < radius)
                {
                    any = true;
                    EldirDroneStrike(d, p.Position, p.Id, default(Vector2));
                }
            }

            if (!any)
            {
                var c = EldirPx(d.Position);
                float x = c.x + radius, y = c.y; // angle 0
                if (EldirSprayRules.Movable(x, y))
                {
                    EldirDroneStrike(d, EldirMap(x, y), -1, new Vector2(radius, 0));
                }
            } // [MOVABLE POS ONLY]
        }

        void EldirDroneStrike(NabelObjective d, Vector2 at, int follow, Vector2 offset)
        {
            var s = EldirSpawn(NabelObjectiveKind.EldirArcStrike, at, follow);
            s.Anchor = d.Position;
            s.Direction = d.Id;
            s.State = 0;
            s.Variant = 1;
            s.Destination = offset;
        }

        void UpdateEldirArcObjects()
        {
            int n = EldirObjects.Count;
            bool dead = false;

            for (int i = 0; i < n; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.EldirLargeDrone)
                {
                    UpdateEldirLargeDrone(o);
                }
                else if (o.Kind == NabelObjectiveKind.EldirArcSphere)
                {
                    UpdateEldirArcSphere(o);
                }
                else if (o.Kind == NabelObjectiveKind.EldirArcDrone)
                {
                    UpdateEldirArcDrone(o);
                }
                else
                {
                    continue;
                }

                if (!o.Active)
                {
                    dead = true;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && EldirArcKind(o.Kind));
            }
        }

        static bool EldirArcKind(NabelObjectiveKind k) => k == NabelObjectiveKind.EldirLargeDrone
            || k == NabelObjectiveKind.EldirArcSphere
            || k == NabelObjectiveKind.EldirArcDrone;

        void EldirRemoveArcObjects()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (EldirArcKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => EldirArcKind(o.Kind));
            }
        }
    }
}
