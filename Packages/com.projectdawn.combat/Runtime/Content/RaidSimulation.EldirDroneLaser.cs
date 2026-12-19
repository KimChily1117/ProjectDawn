#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v186: Eldir phase 1's source normal attack 8 (group D_L, .mob cooltime 15000 ms, Action.lua bundle 1 first half).
    // Source: action/attack_3_drone_laser_0..4.act, passiveobject/drone/drone_laser_round.obj (109121950) / drone_laser_corner.obj
    //   D_L_0  Normal_Casting_0.ani; c:Pattern_Order = 3; frame 10 (1200 ms) -> Hook_Air 0
    //   Hook_Air_Start 930 ms -> Hook_Air_Move behaviour 3: 500 px/s to (mapCenterX, 300) at height 120 -> D_L 1
    //   D_L_1  Air_Scanner_0.ani, frame 4 (480 ms): LD_Frame 1, LD_Angle -90 -> D_L 2
    //   D_L_2  Air_Scanner_1.ani (loop): a round drone at once and one more every 100 ms nine times (LD_Angle + 36, LD_Frame + 1), each at
    //          (getRotatePosX / Y(0, x, y, 0.29, LD_Angle, 150), z 50) facing right; [CHECK TIME] 300 with LD_Frame > 9 (first true just
    //          after 900 ms): Laser_Drone = 2, TARGET CASTING 3000 ms -> Laser_Drone = 3, D_L 3
    //   D_L_3  Air_Scanner_2.ani; Laser_Drone = 0; frame 6 (600 ms) -> Hook_Air 2 (Hook_Air_End, frame 6 = 730 ms -> D_L 4)
    //   D_L_4  Normal_Casting_0.ani (frame 7 -> frame 0 until 3000 ms): corner drones the same way (LD_Angle 90 + 36 k) at
    //          (getRotatePosX(.., 700), getRotatePosY(.., 500), z 50) facing left; 3000 ms: Laser_Drone = 3; then the animation runs on:
    //          frame 10 (3720 ms): c:Pattern_Order = 0, Laser_Drone = 0, [RESTART COOLTIME] 8; the action ends at 4660 ms.
    //   round drone   Drone1Appear_Drone.ani frame 3 (1490 ms) -> Drone_Laser_L_Round:
    //          0 ms       warning box 1500 x 50, [ROTATE ANGLE] angle + 36, follows the drone, 1500 ms
    //          500 ms     [SET REVOLUTION] round Eldir: RPM 3, radius 150, [START ANGLE] -angle, [CHANGE RADIUS] 1 800 4000 1000
    //                     ([ATTACKRECT] RESET after each, drone Normal_Damage.atk bonus 50)
    //          4000 ms    laser off, revolution off -> Drone_Move_L_Round: 800 px/s along -angle, destroyed after 4000 ms
    //   corner drone  Drone_Appear_L_Corner: at 100 ms a teleport by its number -- 2 3 9 10 to y = Map_End_U_Y, 1 4 to x = Map_End_L_X,
    //          8 to x = Map_End_R_X (its angle becomes 0), 5 6 7 to y = Map_End_D_Y; 1 4 8 trace y, the others x. Frame 3 (1490 ms) ->
    //          Drone_Laser_L_Corner: at 100 ms one random player becomes its move parent on that axis; [CHECK TIME] 150 with
    //          Laser_Drone == 3: [REMOVE MOVE PARENT], warning box 1500 x 50 [ROTATE ANGLE] -angle (direction LEFT) 1500 ms, then the
    //          laser and the same five checks ([ANGLE] -angle); 3000 ms after the stop -> Drone_Move_L_Corner (800 px/s, 2000 ms).
    //   neutralize.act / groggy.act / lesser_groggy.act / stack_groggy.act create object_remover (490018032): every drone is destroyed.
    // Engine rules (confirmed by static analysis):
    //   getRotatePosX / Y(0, x, y, rate, a, r) = (x + r cos a, y - r rate sin a);
    //   revolution: angle += rpm x ms x 2 pi / 60000, position = centre + (cos R, sin R rate) with map y down -- clockwise on screen; the
    //   centre is the summon master's current place; [CHANGE RADIUS] (type, target, duration, delay);
    //   [IS IN RECT AREA]: from the object's place the rect runs [RECT INFO] length forward and is centred across; facing right its axis
    //   is (cos A, sin A) with y up, facing left (-cos A, sin A); no depth factor; evaluated at the drone's place of that moment.
    // Readings that are not certain:
    //   * [SET MOVE PARENT WITH AXIS]: the drone moves by its parent's movement on that axis (it keeps its offset);
    //   * the leaving drones' direction (no hit box: looks only); the cooltime also starts when the attack is chosen (as Build_Up);
    //   * Eldir's facing = towards the closest player; a player is taken as its floor point.
    // Not built: hard difficulty (Drone_Laser_L_*_Ex), sounds, the laser's spark object (109130577, looks only).
    public static class EldirLaserRules
    {
        public const int CastMs = 1200, HookStartMs = 930, AirStartMs = 480, AirEndMs = 600, HookEndMs = 730;
        public const int DroneStepTicks = 6,
            DroneCount = 10,
            RoundCastAtTicks = 55,
            RoundCastTicks = 180,
            CornerSignalTicks = 180,
            CornerResetTicks = 223,
            CornerEndTicks = 280;
        public const float FlySpeed = 500f,
            HookHeight = 120f,
            HoverY = 300f,
            RoundRadius = 150f,
            Rate = .29f,
            CornerRadiusX = 700f,
            CornerRadiusY = 500f,
            DroneZ = 50f;
        public const int AppearTicks = 89,
            WarnTicks = 90,
            RevolveFromTicks = 30,
            GrowFromTicks = 90,
            GrowTicks = 240,
            HitEveryTicks = 18,
            HitCount = 5,
            RoundOffTicks = 240,
            CornerOffTicks = 180,
            RoundExitTicks = 240,
            CornerExitTicks = 120;
        public const int CornerTeleportTicks = 6, CornerTraceTicks = 6, CornerCheckTicks = 9;
        public const float DegreesPerTick = 3f * 360f / 3600f,
            GrowRadius = 800f,
            Length = 1500f,
            Width = 50f,
            ExitSpeed = 800f,
            Bonus = 50f,
            AngleOffset = 36f;

        // round drone, ticks since its laser action began: its place in map px (y down) round the centre
        public static Vector2 RoundPx(Vector2 centre, float angle, int ticks)
        {
            double a = (-angle + Math.Max(0, ticks - RevolveFromTicks) * DegreesPerTick) * Math.PI / 180;
            float r = ticks <= GrowFromTicks
                ? RoundRadius
                : RoundRadius + (GrowRadius - RoundRadius) * Math.Min(1f, (ticks - GrowFromTicks) / (float)GrowTicks);
            return new Vector2(centre.x + (float)Math.Truncate(Math.Cos(a) * r), centre.y + (float)Math.Truncate(Math.Sin(a) * r * Rate));
        }

        // the laser's axis in map px (y down): round = facing right, [ANGLE] angle + 36; corner = facing left, [ANGLE] -angle
        public static Vector2 Axis(bool corner, float angle)
        {
            if (corner)
            {
                double d = angle * Math.PI / 180;
                return new Vector2(-(float)Math.Cos(d), (float)Math.Sin(d));
            }

            double b = (angle + AngleOffset) * Math.PI / 180;
            return new Vector2((float)Math.Cos(b), -(float)Math.Sin(b));
        }

        public static bool InRect(Vector2 origin, Vector2 axis, Vector2 point)
        {
            float dx = point.x - origin.x, dy = point.y - origin.y, along = dx * axis.x + dy * axis.y, across = -dx * axis.y + dy * axis.x;
            return along >= 0 && along <= Length && Math.Abs(across) <= Width * .5f;
        }
    }

    public partial class RaidSimulation
    {
        public const string EldirDlClock = "EldirDlClock", EldirDroneLaserHit = "EldirDroneLaserHit";
        // boss action of the running D_L: 1 D_L_0, 2 Hook_Air_Start, 3 Hook_Air_Move, 4 D_L_1, 5 D_L_2, 6 D_L_3, 7 Hook_Air_End, 8 D_L_4.
        //  EldirDlSignalUntil: Laser_Drone == 3 while TickIndex is below it (the corner drones' go). Checkpointed.
        public int EldirDlPhase, EldirDlPhaseTick, EldirDlFacing = 1, EldirDlSignalUntil;
        public Vector2 EldirDlDest;

        void EldirDlSetPhase(int phase, float seconds)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == EldirDlClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            EldirDlPhase = phase;
            EldirDlPhaseTick = TickIndex;

            if (phase == 0)
            {
                return;
            }

            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, seconds, .02f, .02f, 0, EldirDlClock);
            clock.SourceAction = phase;
            clock.Facing = EldirDlFacing;
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;
        }

        void BeginEldirDroneLaser()
        {
            EldirNormalAttack = 8;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[2] = TickIndex + MsTicks(EldirNormalCooltimeMs[2]); // the cooltime starts with the attack (reading, as Build_Up)
            var target = ClosestAlivePlayer();
            EldirDlFacing = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            EldirPatternOrder = 3;
            EldirDlSignalUntil = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirLaserRules.CastMs / 1000f;
            Boss.PatternName = "연구소장 엘디르 · 드론 레이저 (붉은 띠를 피하기: 도는 드론, 이어서 가장자리 드론)";
            EldirDlSetPhase(1, EldirLaserRules.CastMs / 1000f);
            Emit("EldirDroneLaserAttack", Boss.Position, 0, -1);
        }

        void EldirDlEnd()
        {
            EldirDlSetPhase(0, 0);
            EldirNormalAttack = -1;
            EldirNormalUntil = TickIndex;
        }

        void UpdateEldirDroneLaserAttack()
        {
            if (!IsNabel)
            {
                return;
            }

            bool here = NabelStage == 1 && NabelBossPhase == 1 && Boss.Hp > 0 && Mode == EncounterMode.Fighting;
            bool cut = Boss.StaggerTime > 0 || NabelMechanicVulnerable; // neutralize / groggy: object_remover destroys the drones
            if (!here || cut)
            {
                if (EldirNormalAttack == 8)
                {
                    EldirDlEnd();
                }

                EldirRemoveLaserDrones();
                EldirDlSignalUntil = 0;
                return;
            }

            UpdateEldirLaserDrones();

            if (EldirNormalAttack != 8)
            {
                return;
            }

            if (NabelMechanicKind >= 0)
            {
                EldirDlEnd();
                return;
            }

            int age = TickIndex - EldirDlPhaseTick;

            switch (EldirDlPhase)
            {
                case 1:
                    if (age >= MsTicks(EldirLaserRules.CastMs))
                    {
                        EldirDlSetPhase(2, EldirLaserRules.HookStartMs / 1000f);
                    }

                    return;
                case 2:
                    if (age >= MsTicks(EldirLaserRules.HookStartMs))
                    {
                        EldirDlDest = EldirMap(EldirCentreX, EldirLaserRules.HoverY);
                        EldirDlSetPhase(3, 60f);
                    }
                    return;
                case 3:
                    {
                        var a = EldirPx(Boss.Position);
                        var b = EldirPx(EldirDlDest);
                        float dx = b.x - a.x,
                            dy = b.y - a.y,
                            len = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = EldirLaserRules.FlySpeed * FixedStep;

                        if (len > step)
                        {
                            Boss.Position = EldirMap(a.x + dx / len * step, a.y + dy / len * step);
                            return;
                        }

                        Boss.Position = EldirDlDest;
                        EldirDlSetPhase(4, EldirLaserRules.AirStartMs / 1000f);
                        return;
                    }
                case 4:
                    if (age >= MsTicks(EldirLaserRules.AirStartMs))
                    {
                        EldirDlSetPhase(5, (EldirLaserRules.RoundCastAtTicks + EldirLaserRules.RoundCastTicks) * FixedStep);
                        EldirDlDrone(false, 1);
                    }
                    return;
                case 5:
                    if (age > 0
                        && age % EldirLaserRules.DroneStepTicks == 0
                        && age / EldirLaserRules.DroneStepTicks < EldirLaserRules.DroneCount)
                    {
                        EldirDlDrone(false, age / EldirLaserRules.DroneStepTicks + 1);
                    }

                    if (age >= EldirLaserRules.RoundCastAtTicks + EldirLaserRules.RoundCastTicks)
                    {
                        EldirDlSetPhase(6, EldirLaserRules.AirEndMs / 1000f);
                    }

                    return;
                case 6:
                    if (age >= MsTicks(EldirLaserRules.AirEndMs))
                    {
                        EldirDlSetPhase(7, EldirLaserRules.HookEndMs / 1000f);
                    }

                    return;
                case 7:
                    if (age >= MsTicks(EldirLaserRules.HookEndMs))
                    {
                        EldirDlSetPhase(8, EldirLaserRules.CornerEndTicks * FixedStep);
                        EldirDlDrone(true, 1);
                    }
                    return;
                case 8:
                    if (age > 0
                        && age % EldirLaserRules.DroneStepTicks == 0
                        && age / EldirLaserRules.DroneStepTicks < EldirLaserRules.DroneCount)
                    {
                        EldirDlDrone(true, age / EldirLaserRules.DroneStepTicks + 1);
                    }

                    if (age == EldirLaserRules.CornerSignalTicks)
                    {
                        EldirDlSignalUntil = TickIndex + (EldirLaserRules.CornerResetTicks - EldirLaserRules.CornerSignalTicks);
                    }

                    if (age == EldirLaserRules.CornerResetTicks)
                    {
                        EldirPatternOrder = 0;
                        EldirNormalReady[2] = TickIndex + MsTicks(EldirNormalCooltimeMs[2]);
                    } // frame 10
                    if (age >= EldirLaserRules.CornerEndTicks)
                    {
                        EldirDlEnd();
                    }

                    return;
            }
        }

        // drone: Variant 0 round / 1 corner (2 = attack 13's spray drone, RaidSimulation.EldirDroneSpray.cs), Direction = its number 1..10, Progress = its angle, Anchor = the centre (Eldir when it was made),
        //  State 0 appear, 1 laser action, 2 leaving. Corner: Counter 0 traces x / 1 traces y, OwnerId the traced player (-1 none yet),
        //  TrackingOffset that player's last place, Required = the tick it stopped (0 = still tracing).
        void EldirDlDrone(bool corner, int number)
        {
            var c = EldirPx(Boss.Position);
            float angle = (corner ? 90 : -90) + 36 * (number - 1);
            double a = angle * Math.PI / 180;
            float rx = corner
                ? EldirLaserRules.CornerRadiusX
                : EldirLaserRules.RoundRadius,
                ry = corner ? EldirLaserRules.CornerRadiusY : EldirLaserRules.RoundRadius;
            var at = new Vector2(
                c.x + (float)(rx * Math.Cos(a)),
                c.y - (float)(ry * EldirLaserRules.Rate * Math.Sin(a))); // getRotatePosX / Y
            var d = EldirSpawn(NabelObjectiveKind.EldirLaserDrone, EldirMap(at.x, at.y), -1);
            d.Variant = corner ? 1 : 0;
            d.Direction = number;
            d.Progress = (int)angle;
            d.Anchor = Boss.Position;
            d.State = 0;
            d.Counter = 0;
            d.Required = 0;
        }

        void EldirLaserCheck(NabelObjective d)
        {
            var origin = EldirPx(d.Position);
            var axis = EldirLaserRules.Axis(d.Variant == 1, d.Progress);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || !EldirLaserRules.InRect(origin, axis, EldirPx(p.Position)))
                {
                    continue;
                }

                EldirLaserHit(p);
            }
        }

        // [APPEND HIT AT DAMAGER POS] with the drone's Normal_Damage.atk (attack 8 and attack 13)
        void EldirLaserHit(PlayerState p)
        {
            float end = 0;
            var hit = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(EldirLaserRules.Bonus), EldirDroneLaserHit);
            hit.TargetId = p.Id;
            AddEnemy(hit, 0, ref end);
            hit.RoomId = BossRoom;
        }

        void UpdateEldirLaserDrone(NabelObjective d)
        {
            if (d.Variant == 2)
            {
                UpdateEldirSprayDrone(d);
                return;
            } // v188 attack 13 (RaidSimulation.EldirDroneSpray.cs)
            int age = EldirAge(d);
            bool corner = d.Variant == 1;

            if (d.State == 0)
            {
                if (corner && age == EldirLaserRules.CornerTeleportTicks)
                { // Drone_Appear_L_Corner: to its edge
                    var p = EldirPx(d.Position);
                    int k = d.Direction;

                    if (k == 2 || k == 3 || k == 9 || k == 10)
                    {
                        p.y = EldirRoomMinY;
                    }
                    else if (k == 1 || k == 4)
                    {
                        p.x = EldirRoomMinX;
                    }
                    else if (k == 8)
                    {
                        p.x = EldirRoomMaxX;
                        d.Progress = 0;
                    }
                    else
                    {
                        p.y = EldirRoomMaxY;
                    }

                    d.Counter = k == 1 || k == 4 || k == 8 ? 1 : 0;
                    d.Position = EldirMap(p.x, p.y);
                }

                if (age >= EldirLaserRules.AppearTicks)
                {
                    EldirState(d, 1);
                    d.OwnerId = -1;
                    d.Required = 0;
                }

                return;
            }

            if (d.State == 2)
            {
                var p = EldirPx(d.Position);
                var dir = corner
                    ? EldirLaserRules.Axis(true, d.Progress)
                    : new Vector2((float)Math.Cos(d.Progress * Math.PI / 180), -(float)Math.Sin(d.Progress * Math.PI / 180));
                float s = EldirLaserRules.ExitSpeed * FixedStep * (corner ? -1 : 1);
                d.Position = EldirMap(p.x + dir.x * s, p.y + dir.y * s);

                if (age >= (corner ? EldirLaserRules.CornerExitTicks : EldirLaserRules.RoundExitTicks))
                {
                    d.Active = false;
                }

                return;
            }

            int t = age;

            if (!corner)
            {
                var c = EldirPx(d.Anchor);
                var at = EldirLaserRules.RoundPx(c, d.Progress, t);
                d.Position = EldirMap(at.x, at.y);
            }
            else if (d.Required == 0)
            {
                if (t == EldirLaserRules.CornerTraceTicks)
                {
                    var who = EldirRandomPlayer();

                    if (who != null)
                    {
                        d.OwnerId = who.Id;
                        d.TrackingOffset = who.Position;
                    }
                } // [GET TARGET RANDOM] 1
                else if (d.OwnerId >= 0)
                {
                    PlayerState who = null;

                    for (int i = 0; i < Players.Count; i++)
                    {
                        if (Players[i].Id == d.OwnerId)
                        {
                            who = Players[i];
                            break;
                        }
                    }

                    if (who != null && who.Hp > 0 && !who.Departed)
                    {
                        if (d.Counter == 0)
                        {
                            d.Position = new Vector2(d.Position.x + who.Position.x - d.TrackingOffset.x, d.Position.y);
                        }
                        else
                        {
                            d.Position = new Vector2(d.Position.x, d.Position.y + who.Position.y - d.TrackingOffset.y);
                        }

                        d.TrackingOffset = who.Position;
                    }
                }

                if (t > 0 && t % EldirLaserRules.CornerCheckTicks == 0 && TickIndex < EldirDlSignalUntil)
                {
                    d.Required = TickIndex; // Laser_Drone == 3
                }

                return;
            }
            else
            {
                t = TickIndex - d.Required;
            }

            int fire = t - EldirLaserRules.WarnTicks;

            if (fire >= 0 && fire % EldirLaserRules.HitEveryTicks == 0 && fire / EldirLaserRules.HitEveryTicks < EldirLaserRules.HitCount)
            {
                EldirLaserCheck(d);
            }

            if (t >= (corner ? EldirLaserRules.CornerOffTicks : EldirLaserRules.RoundOffTicks))
            {
                EldirState(d, 2);
            }
        }

        void UpdateEldirLaserDrones()
        {
            int n = EldirObjects.Count;
            bool dead = false;

            for (int i = 0; i < n; i++)
            {
                var o = EldirObjects[i];

                if (o.Kind != NabelObjectiveKind.EldirLaserDrone)
                {
                    continue;
                }

                if (o.Active)
                {
                    UpdateEldirLaserDrone(o);
                }

                if (!o.Active)
                {
                    dead = true;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.EldirLaserDrone);
            }
        }

        void EldirRemoveLaserDrones()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (EldirObjects[i].Kind == NabelObjectiveKind.EldirLaserDrone)
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.EldirLaserDrone);
            }
        }
    }
}
