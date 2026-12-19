#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v188: Eldir phase 1's source normal attack 13 (the second entry of group D_L: action/attack_3_drone_laser_5.act).
    //   attack_3_drone_laser_5.act  Normal_Casting_0.ani, [FRAME] 7 -> [SET FRAME] 0 (frames 0-6 repeat), ExCastingBlue start / loop / end,
    //     [UNINTERRUPTIBLE] [IGNORE HIT STUN]; [CHECK TIME] 7500 -> every trigger off, [RESTART COOLTIME] 13, [SET STAND ACTION].
    //     ON SET ACTION: o:getDir() == 1 -> trigger 1, == -1 -> trigger 2 (the branch is taken BEFORE Ex_Casting_Start turns Eldir to its target).
    //     Each bundle = behaviour 6: three laser drones (109121953) at (Start_X, Start_X + 100, Start_X + 200; Start_Y; height 450) with
    //     [ARG VAR] Drone_Order_Type and start delays 100 / 400 / 800 ms, [MOVABLE POS ONLY].
    //       facing right: [CHECK TIME] 150      Start_X = L + 100, bundle (Start_Y and the type are NOT written here: the object's values
    //                                           of that moment -- 0 / 0 on the first use, later what the last run left)
    //                     [CHECK TIME] 500      Drone_Count < 7: Start_X += 500, Start_Y = U + 5, type 0, bundle (six times);
    //                                           then Drone_Count > 6: Drone_Count = 1, Start_X = R + 330, 800 ms later the next trigger
    //                                           (this trigger stays on for those 800 ms: one more wave at R + 830, off the map)
    //                     [CHECK TIME] 150      Start_X -= 500, Start_Y = D - 5, type 1, bundle, until the action's end (no count)
    //       facing left:  the mirror: L/R, +/- and U/D swapped (Start_X = R; waves -500 at D - 5 type 1; reset L - 230; then +500 at U + 5 type 0).
    //   drone_laser.obj: Drone_Appear_L (Appear_Air/Drone1Appear_Drone.ani, frame 3 = 1490 ms): the box warning 1000 x 100 from
    //     (0, -20), [ROTATE ANGLE] -90 for type 0 (down the floor) / 90 for type 1, [TIME] 1420 + its delay, [POST TIME] 900;
    //     frame 3 -> Drone_Rotate_L_Spray_0 (type 0, Drone_Direction_Down.ani) / _1 (type 1, Drone_Direction_Up.ani)
    //     (raidDifficulty() == 1 takes the _Ex actions: not built -- normal difficulty only).
    //   Drone_Rotate_L_Spray_0 / _1: after its start delay [SET SPEED] [Y AXIS] 300 / -300, a CIRCLE 100 warning that follows it
    //     ([TIME] 100, [POST TIME] 3000, NO GAUGE), the laser art; every 150 ms from that moment ([CHECK TIME EX] 150 [IMMEDIATE]) every
    //     enemy at [DISTANCE] < 50 is hit (Normal_Damage.atk, [APPEND HIT AT DAMAGER POS]; [ATTACKRECT] RESET after each: the next check
    //     hits again); [CHECK TIME] 150: [IS END MAP RANGE] 30 30 -> [DESTROY]; [CHECK TIME] 10000 -> [DESTROY]. No target is chosen and
    //     nothing is tracked; the drone does not turn (the "rotate" of the name is the animation).
    //     tile is outside the grid or not passable. Eldir's map (100012615.map: 7 tiles x 14 columns, [pass type] rows 0-15 = 2,
    //     rows 16-29 and the 10 extended rows = 0): created only for 0 <= x < 1568 and 192 <= y < 480.
    // Shared with attack 8 (RaidSimulation.EldirDroneLaser.cs): the drone object kind and its removal (object_remover lists 109121953
    //   too), the appear time, Normal_Damage.atk and the hit it gives. Different: no laser rect, no revolution, no target.
    // Readings that are not certain (kept as the other Eldir attacks): Eldir's facing before the action = towards the closest player;
    //   a trigger switched on by another one is looked at in the same frame (one tick either way); [CHECK TIME EX] as fixed steps;
    //   the cooltime also starts when the attack is chosen; a player is its floor point with the map px truncated to integers.
    // Not built: hard difficulty (_2_Ex / _3_Ex), sounds, the Hit_Check voice switch, the crack object 109130572 (looks only).
    public static class EldirSprayRules
    {
        public const int FirstTick = 10,
            WaveFirstTick = 41,
            WaveEveryTicks = 30,
            ResetTick = 221,
            StrayTick = 251,
            SwitchTick = 269,
            BackFirstTick = 279,
            BackEveryTicks = 9,
            EndTick = 451;
        public const float StartRightX = 100f,
            StartLeftX = 1570f,
            ResetRightX = 1900f,
            ResetLeftX = -230f,
            StepX = 500f,
            GapX = 100f,
            TopY = 205f,
            BottomY = 475f,
            DroneZ = 450f;
        public static readonly int[] DelayTicks = { 6, 24, 48 }; // 100 / 400 / 800 ms
        public const int AppearTicks = 89, HitEveryTicks = 9, EndFirstTicks = 10, EndEveryTicks = 9, MaxTicks = 600, WarnMs = 1420, WarnPostMs = 900;
        public const float SpeedPerTick = 5f,
            Radius = 50f,
            Rate = .29f,
            EndRange = 30f,
            WarnLength = 1000f,
            WarnWidth = 100f,
            WarnOffsetY = -20f,
            CircleSize = 100f;
        public const int TileW = 16, TileH = 12, MapColumns = 98, FirstPassRow = 16, MapRows = 40;

        // [MOVABLE POS ONLY]: the tile of (x, y) on Eldir's phase-1 map
        public static bool Movable(float x, float y)
        {
            int tx = (int)x / TileW, ty = (int)y / TileH; // the engine divides towards zero
            return x > -TileW && tx >= 0 && tx < MapColumns && ty >= FirstPassRow && ty < MapRows;
        }

        // [DISTANCE] between two objects, map px
        public static int Distance(Vector2 a, Vector2 b)
        {
            int dx = (int)a.x - (int)b.x, dy = (int)(((int)a.y - (int)b.y) / Rate);
            return (int)Math.Sqrt((double)dx * dx + (double)dy * dy);
        }
    }

    public partial class RaidSimulation
    {
        public const string EldirSpClock = "EldirSpClock";
        // the running attack 13: its start tick and branch (+1 = the getDir() == 1 triggers); o:Start_X / o:Start_Y / o:Drone_Order_Type
        //  (the last two stay on Eldir between uses). Checkpointed.
        public int EldirSpStartTick, EldirSpBranch = 1, EldirSpType;
        public float EldirSpX, EldirSpY;

        void BeginEldirDroneSpray()
        {
            EldirNormalAttack = 13;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[3] = TickIndex + MsTicks(EldirNormalCooltimeMs[3]); // the cooltime starts with the attack (reading, as Build_Up)
            var target = ClosestAlivePlayer();
            EldirSpBranch = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            EldirSpStartTick = TickIndex;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirSprayRules.EndTick * FixedStep;
            Boss.PatternName = "연구소장 엘디르 · 드론 레이저 (위아래로 지나가는 드론의 붉은 원을 피하기)";
            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, EldirSprayRules.EndTick * FixedStep, .02f, .02f, 0, EldirSpClock);
            clock.SourceAction = 1;
            clock.Facing = EldirSpBranch;
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;
            Emit("EldirDroneSprayAttack", Boss.Position, EldirSpBranch, -1);
        }

        void EldirSpEnd()
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == EldirSpClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            EldirNormalAttack = -1;
            EldirNormalUntil = TickIndex;
        }

        // behaviour 6: three drones; the ones on a tile that cannot be walked on are not created
        void EldirSpBundle()
        {
            for (int k = 0; k < 3; k++)
            {
                float x = EldirSpX + EldirSprayRules.GapX * k;

                if (!EldirSprayRules.Movable(x, EldirSpY))
                {
                    continue;
                }

                var d = EldirSpawn(NabelObjectiveKind.EldirLaserDrone, EldirMap(x, EldirSpY), -1);
                d.Variant = 2;
                d.Counter = EldirSpType;
                d.Required = EldirSprayRules.DelayTicks[k];
                d.Direction = k;
                d.State = 0;
                d.Anchor = d.Position;
            }
        }

        // called after UpdateEldirDroneLaserAttack (which moves every laser drone and removes them on a neutralize / groggy)
        void UpdateEldirDroneSprayAttack()
        {
            if (!IsNabel || EldirNormalAttack != 13)
            {
                return;
            }

            bool here = NabelStage == 1 && NabelBossPhase == 1 && Boss.Hp > 0 && Mode == EncounterMode.Fighting;

            if (!here || Boss.StaggerTime > 0 || NabelMechanicVulnerable || NabelMechanicKind >= 0)
            {
                EldirSpEnd();
                return;
            }

            int age = TickIndex - EldirSpStartTick;
            bool right = EldirSpBranch > 0;

            if (age == EldirSprayRules.FirstTick)
            {
                EldirSpX = right ? EldirSprayRules.StartRightX : EldirSprayRules.StartLeftX;
                EldirSpBundle();
            }
            else if (age >= EldirSprayRules.WaveFirstTick
                && age <= EldirSprayRules.StrayTick
                && (age - EldirSprayRules.WaveFirstTick) % EldirSprayRules.WaveEveryTicks == 0)
            {
                if (age == EldirSprayRules.ResetTick)
                {
                    EldirSpX = right ? EldirSprayRules.ResetRightX : EldirSprayRules.ResetLeftX; // Drone_Count > 6
                }
                else
                {
                    EldirSpX += right ? EldirSprayRules.StepX : -EldirSprayRules.StepX;
                    EldirSpY = right ? EldirSprayRules.TopY : EldirSprayRules.BottomY;
                    EldirSpType = right ? 0 : 1;
                    EldirSpBundle();
                }
            }
            else if (age >= EldirSprayRules.BackFirstTick && (age - EldirSprayRules.BackFirstTick) % EldirSprayRules.BackEveryTicks == 0)
            {
                EldirSpX += right ? -EldirSprayRules.StepX : EldirSprayRules.StepX;
                EldirSpY = right ? EldirSprayRules.BottomY : EldirSprayRules.TopY;
                EldirSpType = right ? 1 : 0;
                EldirSpBundle();
            }

            if (age >= EldirSprayRules.EndTick)
            {
                EldirNormalReady[3] = TickIndex + MsTicks(EldirNormalCooltimeMs[3]);
                EldirSpEnd();
            } // [RESTART COOLTIME] 13
        }

        // spray drone (Variant 2): Counter = type (0 moves down the floor, 1 up), Required = its start delay in ticks, Direction = its place
        //  in the bundle, Anchor = where it was made. State 0 appear, 1 the spray action before its delay, 2 moving with the laser on.
        void UpdateEldirSprayDrone(NabelObjective d)
        {
            int age = EldirAge(d);

            if (d.State == 0)
            {
                if (age >= EldirSprayRules.AppearTicks)
                {
                    EldirState(d, 1);
                }

                return;
            }

            if (d.State == 1)
            {
                if (age < d.Required)
                {
                    return;
                }

                EldirState(d, 2);
                age = 0;
            }

            var from = EldirPx(d.Anchor);
            float y = from.y + (d.Counter == 0 ? 1 : -1) * EldirSprayRules.SpeedPerTick * age;
            d.Position = EldirMap(from.x, y);

            if (age % EldirSprayRules.HitEveryTicks == 0)
            {
                var at = new Vector2(from.x, y);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Hp <= 0
                        || p.Departed
                        || p.RoomId != BossRoom
                        || EldirSprayRules.Distance(at, EldirPx(p.Position)) >= EldirSprayRules.Radius)
                    {
                        continue;
                    }

                    EldirLaserHit(p);
                }
            }

            //  the left edge (or past R - 30) goes at its first check (v190 correction: v188 tested the y side only)
            bool atEnd = EldirMissileRules.AtEnd(
                from.x,
                y,
                0f,
                d.Counter == 0 ? 1f : -1f,
                EldirSprayRules.EndRange,
                EldirSprayRules.EndRange);

            if (age >= EldirSprayRules.EndFirstTicks && (age - EldirSprayRules.EndFirstTicks) % EldirSprayRules.EndEveryTicks == 0 && atEnd
                || age >= EldirSprayRules.MaxTicks)
            {
                d.Active = false;
            }
        }
    }
}
