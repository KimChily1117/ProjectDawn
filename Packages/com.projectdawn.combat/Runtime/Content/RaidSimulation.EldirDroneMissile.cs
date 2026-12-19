#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v190 (user 2026-11-14: "미사일 먼저 구현"): Eldir phase 1's source normal attacks 14 and 17 (group D_M).
    // Source (Research/eldir-ai-20261111/eldir-actions-dump.txt, eldir-objects-dump.txt; doc RAID-AI-ANALYSIS-20261114.md section 12):
    //   attack 14 = attack_4_drone_missile_0 (Normal_Casting_0, c:Pattern_Order 4, frame 10 = 1200 ms -> Hook_Air 0) -> Hook_Air_Start (930 ms)
    //     -> Hook_Air_Move behaviour 4 (500 px/s to (mapCenterX, 300, 120), then Hook_Air 2) -> Hook_Air_End (frame 6 = 730 ms: Pattern_Order 4
    //     -> D_M 1) -> attack_4_drone_missile_1 (TARGET CASTING 2000 -> target_set_dm 490013040 at (center - 350, 300, 50), FIX LEFT,
    //     type 1; ANI end 2140 ms -> D_M 2) -> attack_4_drone_missile_2 (the same at (center + 350, 300, 50), FIX RIGHT, type 0; ANI end
    //     = the attack's end). No [RESTART COOLTIME] and no Pattern_Order reset in this chain (c:Pattern_Order stays 4).
    //   target_set_dm: two drone_missile 109121949 at POS (+25, 0) / (-25, 0) (USE OBJECT ZPOS = 50), args (frame 4, angle 180, speed S,
    //     action 1) and (frame 8, angle 0, speed S, action 0); S = 400 for type 1 (FIX LEFT), 220 for type 0 (FIX RIGHT); CIRCLE 200 warning
    //     1000 + 2200 ms. Drone_Appear_M (Drone1Appear_Drone frame 3 = 1490 ms) -> Drone_Rotate_M_Horizon_0 / _1:
    //     [SET REVOLUTION] round its target_set, RPM -60, radius 25, ELLIPSE_RATE 29, START ANGLE = its angle; a missile at once, then
    //     [CHECK TIME] 120: angle += 12 and a missile; [CHECK TIME] 2000 -> Drone_Out_M (gone).
    //   attack 17 = attack_4_drone_missile_3 (Normal_Casting_0 frames 0-6 repeated until [CHECK TIME EX] 8000, ExCasting; TARGET CASTING
    //     2500 -> four drones by [CREATE PASSIVEOBJECT CIRCLE] round Eldir, height 50, Y AXIS RATE 0.29:
    //       angle 0 / distance 100 RIGHT, start 2000, action 2 (Side) | 90 / 100 (Eldir's direction), 4000, 3 (Up) |
    //       180 / 100 LEFT, 6000, 2 (Side) | 270 / 200 LEFT, 8000, 4 (Down); missiles at speed 220.
    //     ON END ANIMATION -> [RESTART COOLTIME] 17.
    //   Drone_M_Attack_Side: getDir() == -1 -> SET DIRECTION REVERSE, 300 px/s to (L + 50, 300, 50), then 150 px/s between (L + 50, U)
    //     and (L + 50, D); getDir() == 1 -> the mirror at R - 50 (first leg down). Up: 150 px/s to (center, D), then 300 px/s between
    //     (R, D) and (L, D). Down: to (center, U), then between (L, U) and (R, U). [CHECK TIME EX] start -> a missile at once and every
    //     Drone_Out_M. Missile spawn: Side POS (50, 0, 0), Up (0, -50, 0), Down (0, 50, 0); angle 0 / -90 / 90.
    //   drone_attack_missile 490018028 (args angle, speed, type 0): Start_DM (PulseBullet_02, frame 4 = 270 ms) -> Dm_Horizon:
    //     [STRAGHT SEPCIFIED ANGLE]; every frame its [ATTACK BOX] -23 -15 -22 47 30 44; [ON ATTACK SUCCESS] -> Etc_0_AirExp;
    //     [CHECK TIME] 5000 -> Etc_0_AirExp; [CHECK TIME] 150 [IS END MAP RANGE] 0 30 -> speed 0 and Etc_0_AirExp.
    //     Etc_0_AirExp (normal difficulty): CIRCLE 200 warning that follows it, 700 ms ([CHECK TIME EX] 700) -> explosion: [LIMIT] 1 every
    //     enemy at [DISTANCE] < 100 is hit (Etc_0_AirExp.atk: [damage bonus new] 100, down); [CHECK TIME] 1000 -> gone.
    //     (map y down), z speed 0 -- the missiles never come down, so Etc_1_FloorExp is not reached in these attacks.
    //   [SET REVOLUTION]: angle (y down) = START ANGLE + rpm x 6 degrees a second; x = cx + trunc(cos R), y = cy + trunc(sin R rate).
    //     target's frame, both moved to the map (x mirrored for a left-facing object: x = -x - w); a 3-D axis-aligned overlap, edges
    //     included, no depth factor. The player's boxes come from RaidDamageBoxes (v189).
    //     speed counts, so a horizontal missile within 30 px of the top or bottom edge stops at its first 150 ms check.
    // Readings that are not certain (marked in code):
    //   * the missile object defines no [attack info] (only [etc attack info] for its explosions): its contact is taken as a trigger
    //     without damage -- the hit comes from the explosion 700 ms later (whose warning, CIRCLE 200, is the explosion's own size);
    //   * after the contact (and after 5000 ms) the missile keeps its speed: only the map-end path writes speed 0 (and the explosion
    //     warning / sphere follow the missile);
    //   * [LIMIT] 1 on the explosion: the first frame with an enemy in range hits every enemy in range, then never again;
    //   * [STOP MOVE UNABLE POS] on the drones' moves is not modelled (destinations are used as written);
    //   * a player's height on the map = JumpHeight x 65 px (the project's drawing scale); a player with Invulnerable > 0 is not touched;
    //   * Eldir's facing before 17 ([SET DIRECTION] TO TARGET) = towards the closest player; the cooltimes also start when the attack is
    //     chosen (as the other Eldir attacks);
    //   * parrying a missile ([ON CHARACTER PARRYING SUCCESS] destroys it) is not built: its warning is red (not a parry cue here).
    // Not built: hard difficulty (Extra_Speed, Etc_0_AirExp's immediate path), the missiles' tails, sounds.
    public static class EldirMissileRules
    {
        public const int CastMs = 1200, HookStartMs = 930, HookEndMs = 730, CastHoldMs = 2000, CastEndMs = 2140, CrossSpawnMs = 2500, CrossEndMs = 9700;
        public const float FlySpeed = 500f, HoverY = 300f, HookHeight = 120f, SetOffsetX = 350f, SetY = 300f, DroneZ = 50f;
        public const int AppearTicks = 89, RevolveRpm = -60, RevolveRadius = 25, ShotEveryUnits = 360, DroneLifeUnits = 6000, TickUnits = 50;
        public const float RevolveRate = .29f, LeftSpeed = 400f, RightSpeed = 220f, CrossSpeed = 220f, AngleStep = 12f;
        public const int CrossShotEveryTicks = 18, CrossShots = 10, CrossStopTicks = 241;
        public static readonly int[] CrossAngle = { 0, 90, 180, 270 },
            CrossDistance = { 100, 100, 100, 200 },
            CrossStartMs =
        {
            2000,
            4000,
            6000,
            8000
        },
            CrossType = { 2, 3, 2, 4 };
        // missile
        public const int StartTicks = 16, MapCheckUnits = 450, FlyLimitTicks = 301, WarnTicks = 42, ExplodeLifeTicks = 61;
        public const float BoxX = -23, BoxY = -15, BoxZ = -22, BoxW = 47, BoxD = 30, BoxH = 44, HorizonZ = 42, CrossZ = 50, MuzzleCross = 50f;
        public const float EndX = 0f, EndY = 30f, ExplodeRadius = 100f, ExplodeBonus = 100f, WarnSize = 200f, FollowSize = 60f, HeightPx = 65f;

        public static double Cos(double deg)
        {
            double m = ((deg % 360) + 360) % 360;
            return m == 90 || m == 270 ? 0 : m == 0 ? 1 : m == 180 ? -1 : Math.Cos(deg * Math.PI / 180);
        }

        public static double Sin(double deg)
        {
            double m = ((deg % 360) + 360) % 360;
            return m == 0 || m == 180 ? 0 : m == 90 ? 1 : m == 270 ? -1 : Math.Sin(deg * Math.PI / 180);
        }

        // [IS END MAP RANGE] a b on Eldir's map (0..1570, 200..480): near a side AND not moving away from it (zero speed counts)
        public static bool AtEnd(float x, float y, float vx, float vy, float a, float b) =>
         x <= RaidSimulation.EldirRoomMinX + a && vx <= 0
             || x > RaidSimulation.EldirRoomMaxX - a && vx >= 0
             || y <= RaidSimulation.EldirRoomMinY + b && vy <= 0
             || y >= RaidSimulation.EldirRoomMaxY - b && vy >= 0;
    }

    public partial class RaidSimulation
    {
        public const string EldirDmClock = "EldirDmClock", EldirDroneMissileHit = "EldirDroneMissileHit";
        // the running attack 14 / 17: phase (14: 1 D_M_0, 2 Hook_Air_Start, 3 Hook_Air_Move, 4 Hook_Air_End, 5 D_M_1, 6 D_M_2; 17: 10), its
        //  first tick, Eldir's facing, the hover point. Checkpointed.
        public int EldirDmPhase, EldirDmPhaseTick, EldirDmFacing = 1;
        public Vector2 EldirDmDest;
        [ThreadStatic] static RaidDamageBoxes.Box[] dmBoxes;

        void EldirDmSetPhase(int phase, float seconds)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == EldirDmClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            EldirDmPhase = phase;
            EldirDmPhaseTick = TickIndex;

            if (phase == 0)
            {
                return;
            }

            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, seconds, .02f, .02f, 0, EldirDmClock);
            clock.SourceAction = phase;
            clock.Facing = EldirDmFacing;
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;
        }

        void BeginEldirDroneMissile()
        {
            EldirNormalAttack = 14;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[4] = TickIndex + MsTicks(EldirNormalCooltimeMs[4]); // reading: the cooltime starts with the attack (no RESTART in this chain)
            var target = ClosestAlivePlayer();
            EldirDmFacing = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            EldirPatternOrder = 4; // Pattern_Set_Missile_Drone
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirMissileRules.CastMs / 1000f;
            Boss.PatternName = "연구소장 엘디르 · 드론 미사일 (도는 드론이 뿌리는 탄: 닿은 탄은 0.7초 뒤 폭발)";
            EldirDmSetPhase(1, EldirMissileRules.CastMs / 1000f);
            Emit("EldirDroneMissileAttack", Boss.Position, 14, -1);
        }

        void BeginEldirCrossMissile()
        {
            EldirNormalAttack = 17;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[5] = TickIndex + MsTicks(EldirNormalCooltimeMs[5]);
            var target = ClosestAlivePlayer();
            EldirDmFacing = target != null && target.Position.x < Boss.Position.x ? -1 : 1; // Ex_Casting_Start: SET DIRECTION TO TARGET
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirMissileRules.CrossEndMs / 1000f;
            Boss.PatternName = "연구소장 엘디르 · 드론 미사일 (가장자리를 도는 드론 넷이 차례로 사격)";
            EldirDmSetPhase(10, EldirMissileRules.CrossEndMs / 1000f);
            Emit("EldirDroneMissileAttack", Boss.Position, 17, -1);
        }

        void EldirDmEnd()
        {
            EldirDmSetPhase(0, 0);
            EldirNormalAttack = -1;
            EldirNormalUntil = TickIndex;
        }

        void UpdateEldirDroneMissileAttack()
        {
            if (!IsNabel)
            {
                return;
            }

            bool here = NabelStage == 1 && NabelBossPhase == 1 && Boss.Hp > 0 && Mode == EncounterMode.Fighting;
            bool cut = Boss.StaggerTime > 0
                || NabelMechanicVulnerable; // neutralize / groggy: object_remover lists 109121949, 490013040, 490018028
            if (!here || cut)
            {
                if (EldirNormalAttack == 14 || EldirNormalAttack == 17)
                {
                    EldirDmEnd();
                }

                EldirRemoveMissileObjects();
                return;
            }

            UpdateEldirMissileObjects();

            if (EldirNormalAttack != 14 && EldirNormalAttack != 17)
            {
                return;
            }

            if (NabelMechanicKind >= 0)
            {
                EldirDmEnd();
                return;
            } // a main pattern cut the action; its drones and missiles stay
            int age = TickIndex - EldirDmPhaseTick;

            switch (EldirDmPhase)
            {
                case 1:
                    if (age >= MsTicks(EldirMissileRules.CastMs))
                    {
                        EldirDmSetPhase(2, EldirMissileRules.HookStartMs / 1000f);
                    }

                    return;
                case 2:
                    if (age >= MsTicks(EldirMissileRules.HookStartMs))
                    {
                        EldirDmDest = EldirMap(EldirCentreX, EldirMissileRules.HoverY);
                        EldirDmSetPhase(3, 60f);
                    }
                    return;
                case 3:
                    {
                        var a = EldirPx(Boss.Position);
                        var b = EldirPx(EldirDmDest);
                        float dx = b.x - a.x,
                            dy = b.y - a.y,
                            len = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = EldirMissileRules.FlySpeed * FixedStep;

                        if (len > step)
                        {
                            Boss.Position = EldirMap(a.x + dx / len * step, a.y + dy / len * step);
                            return;
                        }

                        Boss.Position = EldirDmDest;
                        EldirDmSetPhase(4, EldirMissileRules.HookEndMs / 1000f);
                        return;
                    } // NEXT BEHAVIOR 0 = Hook_Air 2
                case 4:
                    if (age >= MsTicks(EldirMissileRules.HookEndMs))
                    {
                        EldirDmSetPhase(5, EldirMissileRules.CastEndMs / 1000f);
                    }

                    return;
                case 5:
                case 6:
                    {
                        bool left = EldirDmPhase == 5;

                        if (age == MsTicks(EldirMissileRules.CastHoldMs))
                        {
                            EldirDmTargetSet(left);
                        }

                        if (age >= MsTicks(EldirMissileRules.CastEndMs))
                        {
                            if (left)
                            {
                                EldirDmSetPhase(6, EldirMissileRules.CastEndMs / 1000f);
                            }
                            else
                            {
                                EldirDmEnd();
                            }
                        }

                        return;
                    }
                case 10:
                    if (age == MsTicks(EldirMissileRules.CrossSpawnMs))
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            EldirDmCrossDrone(k);
                        }
                    }

                    if (age >= MsTicks(EldirMissileRules.CrossEndMs))
                    {
                        EldirNormalReady[5] = TickIndex + MsTicks(EldirNormalCooltimeMs[5]);
                        EldirDmEnd();
                    } // [RESTART COOLTIME] 17
                    return;
            }
        }

        // drone (Kind EldirMissileDrone): Variant 0 / 1 = Drone_Rotate_M_Horizon_0 / _1 (attack 14), 2 Side, 3 Up, 4 Down (attack 17);
        //  Direction its facing (+1 right); Progress its missile angle (as written: 180 - angle is applied when the missile is made by a left-
        //  facing drone); Required the missiles' speed; Anchor the revolution centre (14); Counter the leg it is on (17); NextActionTick the
        //  ticks from its action's start to its first shot (17); Hp the [CHECK TIME] 120 base in 1/3 ms (14); State 0 appear, 1 its action.
        void EldirDmTargetSet(bool left)
        {
            float cx = EldirCentreX + (left ? -1 : 1) * EldirMissileRules.SetOffsetX, cy = EldirMissileRules.SetY;
            int face = left ? -1 : 1;
            float speed = left ? EldirMissileRules.LeftSpeed : EldirMissileRules.RightSpeed;

            // POS (+25, 0) / (-25, 0), mirrored by the drone's own (FIX) direction
            for (int k = 0; k < 2; k++)
            {
                float x = cx + (k == 0 ? 25 : -25) * face;
                var d = EldirSpawn(NabelObjectiveKind.EldirMissileDrone, EldirMap(x, cy), -1);
                d.Variant = k == 0 ? 1 : 0;
                d.Direction = face;
                d.Progress = k == 0 ? 180 : 0;
                d.Required = (int)speed;
                d.Anchor = EldirMap(cx, cy);
                d.State = 0;
                d.Hp = 0;
                d.Counter = 0;
            }

            Emit("EldirDroneMissileSet", EldirMap(cx, cy), left ? 1 : 0, -1);
        }

        void EldirDmCrossDrone(int k)
        {
            var c = EldirPx(Boss.Position);
            double a = EldirMissileRules.CrossAngle[k];
            float r = EldirMissileRules.CrossDistance[k];
            float x = c.x + (int)(EldirMissileRules.Cos(a) * r), y = c.y + (int)(EldirMissileRules.Sin(a) * r * .29f);
            var d = EldirSpawn(NabelObjectiveKind.EldirMissileDrone, EldirMap(x, y), -1);
            d.Variant = EldirMissileRules.CrossType[k];
            d.Direction = k == 0 ? 1 : k == 1 ? EldirDmFacing : -1;
            d.Progress = d.Variant == 2 ? 0 : d.Variant == 3 ? -90 : 90;
            d.Required = (int)EldirMissileRules.CrossSpeed;
            d.NextActionTick = MsTicks(EldirMissileRules.CrossStartMs[k]);
            d.State = 0;
            d.Counter = 0;
            d.Anchor = d.Position;
        }

        // the next leg of a drone of attack 17: map px destination and speed
        static void EldirDmLeg(NabelObjective d, out float x, out float y, out float speed)
        {
            int leg = d.Counter;
            float L = EldirRoomMinX, R = EldirRoomMaxX, U = EldirRoomMinY, D = EldirRoomMaxY;

            if (d.Variant == 2)
            {
                bool left = d.Direction > 0; // after the reverse: a drone now facing right came from getDir() == -1 (the left side)
                x = left ? L + 50 : R - 50;
                speed = leg == 0 ? 300f : 150f;
                y = leg == 0 ? 300f : left ? (leg % 2 == 1 ? U : D) : (leg % 2 == 1 ? D : U);
            }
            else if (d.Variant == 3)
            {
                y = D;
                speed = leg == 0 ? 150f : 300f;
                x = leg == 0 ? EldirCentreX : leg % 2 == 1 ? R : L;
            }
            else
            {
                y = U;
                speed = leg == 0 ? 150f : 300f;
                x = leg == 0 ? EldirCentreX : leg % 2 == 1 ? L : R;
            }
        }

        void UpdateEldirMissileDrone(NabelObjective d)
        {
            int age = EldirAge(d);

            if (d.State == 0)
            {
                if (age < EldirMissileRules.AppearTicks)
                {
                    return;
                }

                EldirState(d, 1);
                age = 0;

                if (d.Variant == 2)
                {
                    d.Direction = -d.Direction; // SET DIRECTION REVERSE
                }

                if (d.Variant <= 1)
                {
                    d.Hp = 0;
                    EldirDmShoot(d);
                } // the first missile at once
            }

            if (d.Variant <= 1)
            { // [SET REVOLUTION] round the target set
                var c = EldirPx(d.Anchor);
                double a = d.Progress0() + EldirMissileRules.RevolveRpm * 6.0 * age / 60.0;
                d.Position = EldirMap(
                    c.x + (int)(EldirMissileRules.Cos(a) * EldirMissileRules.RevolveRadius),
                    c.y + (int)(EldirMissileRules.Sin(a) * EldirMissileRules.RevolveRadius * EldirMissileRules.RevolveRate));
                int now = age * EldirMissileRules.TickUnits;

                if (now > EldirMissileRules.DroneLifeUnits)
                {
                    d.Active = false;
                    Emit("EldirMissileDroneOut", d.Position, d.Id, -1);
                    return;
                } // [CHECK TIME] 2000
                if (now - (int)d.Hp > EldirMissileRules.ShotEveryUnits)
                {
                    d.Hp += EldirMissileRules.ShotEveryUnits;
                    d.Progress += (int)EldirMissileRules.AngleStep;
                    EldirDmShoot(d);
                }

                return;
            }

            // attack 17: legs, then the shots
            EldirDmLeg(d, out float lx, out float ly, out float ls);
            var p = EldirPx(d.Position);
            float dx = lx - p.x, dy = ly - p.y, len = (float)Math.Sqrt(dx * dx + dy * dy), step = ls * FixedStep;
            int fire = age - d.NextActionTick;

            if (fire >= EldirMissileRules.CrossStopTicks)
            {
                d.Active = false;
                Emit("EldirMissileDroneOut", d.Position, d.Id, -1);
                return;
            } // stop, Drone_Out_M
            if (len > step)
            {
                d.Position = EldirMap(p.x + dx / len * step, p.y + dy / len * step);
            }
            else
            {
                d.Position = EldirMap(lx, ly);
                d.Counter++;
            }

            if (fire >= 0
                && fire % EldirMissileRules.CrossShotEveryTicks == 0
                && fire / EldirMissileRules.CrossShotEveryTicks < EldirMissileRules.CrossShots)
            {
                EldirDmShoot(d);
            }
        }

        // missile (Kind EldirDroneMissile): Direction its facing; Progress the angle it will fly at (180 - angle already applied for a left-
        //  facing one); Required its speed; StartHeight its height (px); TrackingOffset its speed (map px a tick, set when it starts flying);
        //  NextActionTick its 150 ms check base (1/3 ms); Counter 1 once the explosion hit; State 0 Start_DM, 1 Dm_Horizon, 2 AirExp warning,
        //  3 exploding; Variant 14 / 17 (its attack); OwnerId the drone that fired it.
        void EldirDmShoot(NabelObjective d)
        {
            var p = EldirPx(d.Position);
            float x = p.x, y = p.y, z;

            if (d.Variant <= 1)
            {
                z = EldirMissileRules.DroneZ - 8; // POS 0 0 -8 [USE OBJECT ZPOS]
            }
            else
            {
                z = EldirMissileRules.CrossZ;

                if (d.Variant == 2)
                {
                    x += EldirMissileRules.MuzzleCross * d.Direction;
                }
                else if (d.Variant == 3)
                {
                    y -= EldirMissileRules.MuzzleCross;
                }
                else
                {
                    y += EldirMissileRules.MuzzleCross;
                }
            }

            var m = EldirSpawn(NabelObjectiveKind.EldirDroneMissile, EldirMap(x, y), d.Id); // OwnerId = the drone that fired it
            m.Direction = d.Direction;
            m.Progress = d.Direction < 0 ? 180 - d.Progress : d.Progress;
            m.Required = d.Required;
            m.StartHeight = z;
            m.State = 0;
            m.Counter = 0;
            m.Variant = d.Variant <= 1 ? 14 : 17;
        }

        void UpdateEldirDroneMissile(NabelObjective m)
        {
            int age = EldirAge(m);

            if (m.State == 0)
            {
                if (age < EldirMissileRules.StartTicks)
                {
                    return;
                }

                EldirState(m, 1);
                age = 0;
                m.NextActionTick = 0;
                m.TrackingOffset = new Vector2(
                    (float)(EldirMissileRules.Cos(m.Progress) * m.Required) * FixedStep,
                    (float)(EldirMissileRules.Sin(m.Progress) * m.Required) * FixedStep);
            }

            var v = m.TrackingOffset;

            if (v.x != 0 || v.y != 0)
            {
                var p = EldirPx(m.Position);
                m.Position = EldirMap(p.x + v.x, p.y + v.y);
            }

            if (m.State == 1)
            {
                if (EldirDmContact(m))
                {
                    EldirState(m, 2);
                    Emit("EldirDroneMissileContact", m.Position, m.Id, -1);
                    return;
                } // [ON ATTACK SUCCESS] (no damage: no [attack info])
                int now = age * EldirMissileRules.TickUnits;

                if (now - m.NextActionTick > EldirMissileRules.MapCheckUnits)
                {
                    m.NextActionTick += EldirMissileRules.MapCheckUnits;
                    var q = EldirPx(m.Position);

                    if (EldirMissileRules.AtEnd(q.x, q.y, v.x, v.y, EldirMissileRules.EndX, EldirMissileRules.EndY))
                    {
                        m.TrackingOffset = default(Vector2);
                        EldirState(m, 2);
                        return;
                    }
                }

                if (age >= EldirMissileRules.FlyLimitTicks)
                {
                    EldirState(m, 2); // [CHECK TIME] 5000
                }

                return;
            }

            if (m.State == 2)
            {
                if (age >= EldirMissileRules.WarnTicks)
                {
                    EldirState(m, 3);
                    Emit("EldirDroneMissileExplode", m.Position, m.Id, -1);
                }

                return;
            }

            if (m.Counter == 0)
            { // [LIMIT] 1: the first frame with an enemy at [DISTANCE] < 100 hits every one of them
                var c = EldirPx(m.Position);
                bool any = false;

                for (int i = 0; i < Players.Count; i++)
                {
                    var pl = Players[i];

                    if (pl.Hp > 0
                        && !pl.Departed
                        && pl.RoomId == BossRoom
                        && EldirSprayRules.Distance(c, EldirPx(pl.Position)) < EldirMissileRules.ExplodeRadius)
                    {
                        any = true;
                        EldirMissileHit(pl);
                    }
                }

                if (any)
                {
                    m.Counter = 1;
                }
            }

            if (age >= EldirMissileRules.ExplodeLifeTicks)
            {
                m.Active = false;
            }
        }

        void EldirMissileHit(PlayerState p)
        {
            float end = 0;
            var hit = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(EldirMissileRules.ExplodeBonus), EldirDroneMissileHit);
            hit.TargetId = p.Id;
            AddEnemy(hit, 0, ref end);
            hit.RoomId = BossRoom;
        }

        // the missile's [ATTACK BOX] against every player's current [DAMAGE BOX]es (3-D overlap, edges included)
        bool EldirDmContact(NabelObjective m)
        {
            var c = EldirPx(m.Position);
            float x0 = m.Direction < 0 ? -(EldirMissileRules.BoxX + EldirMissileRules.BoxW) : EldirMissileRules.BoxX;
            float ax = c.x + x0,
                ay = c.y + EldirMissileRules.BoxY,
                az = m.StartHeight + EldirMissileRules.BoxZ,
                aw = EldirMissileRules.BoxW,
                ad = EldirMissileRules.BoxD,
                ah = EldirMissileRules.BoxH;

            if (dmBoxes == null)
            {
                dmBoxes = new RaidDamageBoxes.Box[8];
            }

            bool touched = false;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || p.Invulnerable > 0f)
                {
                    continue;
                }

                var q = EldirPx(p.Position);
                float pz = p.JumpHeight * EldirMissileRules.HeightPx;
                int n = PlayerDamageBoxes(p, dmBoxes);

                for (int k = 0; k < n; k++)
                {
                    var b = dmBoxes[k];
                    float bx = q.x + b.X, by = q.y + b.Y, bz = pz + b.Z;

                    if (ax + aw >= bx && bx + b.W >= ax && ay + ad >= by && by + b.D >= ay && az + ah >= bz && bz + b.H >= az)
                    {
                        touched = true;
                        break;
                    }
                }
            }

            return touched;
        }

        void UpdateEldirMissileObjects()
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

                if (o.Kind == NabelObjectiveKind.EldirMissileDrone)
                {
                    UpdateEldirMissileDrone(o);
                }
                else if (o.Kind == NabelObjectiveKind.EldirDroneMissile)
                {
                    UpdateEldirDroneMissile(o);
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
                EldirObjects.RemoveAll(o => !o.Active
                    && (o.Kind == NabelObjectiveKind.EldirMissileDrone || o.Kind == NabelObjectiveKind.EldirDroneMissile));
            }
        }

        void EldirRemoveMissileObjects()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var k = EldirObjects[i].Kind;

                if (k == NabelObjectiveKind.EldirMissileDrone || k == NabelObjectiveKind.EldirDroneMissile)
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.EldirMissileDrone
                    || o.Kind == NabelObjectiveKind.EldirDroneMissile);
            }
        }
    }

    static class EldirMissileDroneExt
    {
        // the revolution's START ANGLE: the drone's angle when its action began (Progress then grows by 12 a shot)
        public static double Progress0(this NabelObjective d) => d.Progress - EldirMissileRules.AngleStep * (int)(d.Hp / EldirMissileRules.ShotEveryUnits);
    }
}
