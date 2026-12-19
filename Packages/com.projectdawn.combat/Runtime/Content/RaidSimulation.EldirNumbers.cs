#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v133 (user 2026-11-11: "원본 AI와 함께 전환"): Eldir's Scan_Survival ("[3] 안전 기준치 200" in the reference, y5wM7MB6TSA 19:05-19:50)
    // rebuilt from the source. Research/eldir-ai-20261111/README.md §5; dumps eldir-actions-dump.txt / eldir-objects-dump.txt.
    //   action/attack_8_scan_survival_0.act  Normal_Casting_0.ani (12 frames, 2140 ms); f10 (1200 ms) Eldir teleports to (mapCenterX, Map_End_U_Y)
    //   attack_8_scan_survival_1.act          Scan_Survival_Start.ani (9 x 150 ms); every c:pN_Overload_Data = 0; f5 (750 ms) shockfield (109121972)
    //                                         at (mapCenterX, mapCenterY + 100): RING 3000 / 1000 for 1500 ms, then every 100 ms a hit on anyone
    //                                         at [DISTANCE] >= 500 from it.
    //   attack_8_scan_survival_2.act          30000 ms (TARGET CASTING), Eldir takes 50 % less damage (APPENDAGE); wall_maker (109121960) preset 0;
    //                                         every 7000 ms from the start a pop_up_aim crosshair at Eldir +-250 px and a pop_up_target mark on a
    //                                         random player: it homes on that player at 300 px/s for 4000 ms, then shoots (Shot ani frames
    //                                         9-13 = 470-750 ms: RECT 100 x 100, Normal_Damage.atk).
    //   attack_8_scan_survival_3.act          Scan_Survival_End.ani (1890 ms); f3 (1110 ms): Overload >= 200 and alive -> special_barrier, else hold_barrier.
    //   wall_maker preset 0 (wall_preset_0.act): waves of three walls -- L at 500 ms, then every Scan_Wall_Gap_Time + 500 = 3500 ms
    //   alternately R / L, eight waves. Wall k (0..2) of a wave starts at x Start_L - k Gap_x (moving right) or Start_R + k Gap_x
    //   (moving left), Gap_x 180 / Gap_y 115, and moves at Wall_Speed 300 px/s; colours and numbers per wave below (gacha / rr from the
    //   source). scan_wall_blue: type 0 = + (Set_1 x 10 + Set_2), type 1 = x Set_2; scan_wall_red: type 0 = - (Set_1 x 10 + Set_2),
    //   type 1 = / Set_2 (integer). wall_check: IS IN RECT AREA 150 x 50, ANGLE 30, PARENT OFFSET -55 10, then Check_Delay 2000 ms in
    //   which no other wall counts for that player (the checker follows the player).
    //   v133 user ("이 부분도 원본으로 다 바꾸지"), replaced with source data:
    //   * the walls move along [STRAGHT SEPCIFIED ANGLE] 15 degrees (Scan_Wall_*_Start: Wall_Speed x 2 = 600 px/s until its frame 6 =
    //     1250 ms, then Scan_Wall_*_Loop 300 px/s for 10000 ms), so from Start_Y -170 / -55 / 60 they slope down across the floor;
    //     the check rect is Wall_Width x Wall_Height (blue 150 x 50, red 160 x 50);
    //   * damages are the .atk [damage bonus new]: crosshair Normal_Damage 250, field Overload_Electricfield 60, SuperGun Attack_Kill 1000;
    //   * the end: Scan_Survival_3 f3 gives special_barrier (Ark sphere, IMPROVED INVINCIBLE 18000 ms) to every live player at 200 or
    //     more and hold_barrier (BEGIN GRAB, max 10000 ms) to the others; Scan_Survival_4 SuperGun.ani (8000 ms): f17 (4600 ms) hits
    //     every player (Attack_Kill) and releases the held ones, f18 (4750 ms) Stack_Groggy when more than one player is protected
    //     (one in a party of one, the source's single difficulty): Pattern_Groggy_Time 15000 ms, damage taken +25 % per protected
    //     player after the first (Pattern_Reward_Normal = (count - 1) x -25 damage reduction).
    //   * timings: a wall waits Create_Scan_Wall (frame 1) + Create_Scan_Wall_B/R_0 + _1 (frame 1 each) = 3 x 50 ms before its Start;
    //     Scan_Survival_End.ani is 80/180/850/120/580/80 ms: f3 (1110 ms) the barriers, f5 (1810 ms) Execute_All -> Scan_Survival_4;
    //     hold_barrier: ArcChain_Start (600 ms), then Hold_Barrier_1 SET Z SPEED 50 lifts the held player until the SuperGun's END GRAB;
    //     the barriers stay until SuperGun f22 (special_barrier) / the release (hold_barrier) and play their End animations.
    // Still assumed (marked): mapCenterY() = the script centre 340 (field centre y 440), the [DISTANCE] floor depth 0.29, the crosshair's
    //   straight homing at 300 px/s, "rs(-250,250)" read as -250 or +250, the lightning status of the shot and the SuperGun's
    //   pop_up barrage art (not drawn yet).
    public static class EldirNumberRules
    {
        public const int Threshold = 200,
            ContactCooldownTicks = 120,
            InitialValue = 0,
            WallSetupTicks = 9,
            EndToGunTicks = 109,
            ChainStartTicks = 36,
            BarrierEndTicks = 38;
        public const float HoldLiftSpeed = 50f, HeightPx = 65f; // HeightPx: JumpHeight 1 = 65 px (the client draws a player JumpHeight x 65 px up)
        public const float GapX = 180f,
            GapY = 115f,
            StartL = -500f,
            StartR = 2070f,
            StartY = -170f,
            WallSpeed = 300f,
            WallStartSpeed = 600f,
            WallAngle = 15f;
        public const int WallStartTicks = 75;
        public const float BlueWidth = 150f, RedWidth = 160f, RectDepth = 50f, RectAngle = 30f, RectOffsetX = -55f, RectOffsetY = 10f;

        public static float RectLength(NabelObjective wall) => wall.Direction >= 2 ? RedWidth : BlueWidth;
        // ticks of 1/60 s from the pattern start
        public const int TeleportTicks = 72,
            CastTicks = 128,
            FieldTicks = 128 + 45,
            LoopStartTicks = 128 + 81,
            LoopTicks = 1800,
            JudgeTicks = 67,
            EndTicks = 113;
        public const int StackInvincibleTicks = 33, StackBarrierEndTicks = 60, GunProcTicks = 471; // stack_groggy 550 / 1000 ms, SuperGun f23 7850 ms
        public const int GunScreenTicks = 147,
            GunKillTicks = 276,
            GunGroggyTicks = 285,
            GunBarrierEndTicks = 462,
            GunTicks = 480,
            StackGroggyTicks = 900,
            StackGroggyStepPct = 25,
            SingleRewardPct = 75;
        public const int LoopEndTicks = LoopStartTicks + LoopTicks,
            GunStartTicks = LoopEndTicks + EndToGunTicks,
            DurationTicks = GunStartTicks + GunTicks;
        public const int FirstWaveTicks = 30, WaveGapTicks = 210, WaveCount = 8, WallLifeTicks = WallSetupTicks + WallStartTicks + 600;
        public const int SnipeEveryTicks = 420, SnipeHomeTicks = 240, ShotHitFromTicks = 28, ShotHitToTicks = 45;
        public const float SnipeSpeed = 300f, SnipeHalf = 50f, SnipeOffset = 250f, ShotBonus = 250f, FieldBonus = 60f, KillBonus = 1000f;
        public const float FieldRadius = 500f, FieldCentreX = 785f, FieldCentreY = 440f;
        public const int FieldWarnTicks = 90, FieldPulseTicks = 6;
        // Kept for the client's art: the walls are drawn at the source size on the 1:1 room.
        public const float ArtFit = 1f, NumberZ = 90f; // Create_Scan_Wall_B/R_*: [POS] TARGET 0 TARGET 0 MAP 90
                                                       // preset 0, wave by wave (L, R, L, R ...), wall k = 0..2: colour (0 blue, 1 red, 2 gacha red 80 / blue 20, 3 gacha blue 80 / red 20,
                                                       //  4 gacha 50 / 50), type, Set_1 range, Set_2 range.
        public static readonly int[] Preset0 ={
   0,0,2,2,0,9, 2,0,0,2,1,9, 3,0,0,2,1,9,   // L1  500 ms
   1,0,0,2,1,9, 0,0,0,2,1,9, 0,1,0,0,2,2,   // R1  4000
   1,1,0,0,2,2, 0,0,2,2,0,9, 1,0,0,2,1,9,   // L2  7500
   0,1,0,0,2,2, 0,1,0,0,0,0, 0,1,0,0,1,1,   // R2  11000
   2,0,0,2,1,9, 0,0,2,2,0,9, 2,0,0,2,1,9,   // L3  14500
   2,1,0,0,1,2, 0,1,0,0,2,2, 4,1,0,0,2,2,   // R3  18000
   1,0,2,2,0,9, 1,1,0,0,1,2, 1,0,0,2,1,9,   // L4  21500
   1,0,0,2,2,9, 1,1,0,0,1,2, 1,0,2,2,0,9};  // R4  25000
                                            // op: 0 +, 1 x, 2 -, 3 / (integer, as the source's c: variables)
        public static int Apply(int value, int operation, int operand)
        {
            long result = operation == 0
                ? (long)value + operand
                : operation == 1 ? (long)value * operand : operation == 2 ? (long)value - operand : operand == 0 ? value : value / operand;
            return (int)Math.Max(int.MinValue / 2, Math.Min(int.MaxValue / 2, result));
        }

        // distance travelled along the 15-degree line: 600 px/s for the start's 1250 ms, then 300 px/s
        public static Vector2 PanelPosition(NabelObjective panel, float tick)
        {
            float dir = panel.Destination.x >= panel.Anchor.x ? 1 : -1, ticks = Math.Max(0, tick - panel.SpawnTick - WallSetupTicks);
            float s = Math.Min(ticks, WallStartTicks) / 60f * WallStartSpeed + Math.Max(0, ticks - WallStartTicks) / 60f * WallSpeed;
            double a = WallAngle * Math.PI / 180;
            float dx = (float)(s * Math.Cos(a)) * dir, dy = (float)(s * Math.Sin(a)); // map px, +y down the floor
            return panel.Anchor + new Vector2(dx / RaidSimulation.EldirPxX, -dy / RaidSimulation.EldirPxY);
        }

        //  [0, length] from the PARENT OFFSET (-55, 10) point and is centred across (v133 centred it on that point: 75 px too far back);
        //  mirrored for a wall moving left.
        public static bool Contains(Vector2 point, Vector2 wall, float facing = 1, float length = BlueWidth)
        {
            float dx = (point.x - wall.x) * RaidSimulation.EldirPxX - RectOffsetX * facing,
                dy = -(point.y - wall.y) * RaidSimulation.EldirPxY - RectOffsetY; // map px, y down
            double r = RectAngle * Math.PI / 180;
            float ax = (float)Math.Cos(r) * facing, ay = -(float)Math.Sin(r), bx = (float)Math.Sin(r) * facing, by = (float)Math.Cos(r);
            float u = dx * ax + dy * ay, v = dx * bx + dy * by;
            return u >= 0 && u <= length && Math.Abs(v) <= RectDepth * .5f;
        }
    }

    public partial class RaidSimulation
    {
        public int EldirGroggyUntil, EldirGroggyRatePct = 100; // v133 Stack_Groggy reward (checkpointed)
        void ExpireEldirBarriers()
        {
            if (NabelMechanicKind == 10)
            {
                return;
            }

            for (int i = NabelObjectives.Count - 1; i >= 0; i--)
            {
                var o = NabelObjectives[i];

                if (o.Kind == NabelObjectiveKind.EldirNumber && o.State > 0 && TickIndex >= o.NextActionTick)
                {
                    NabelObjectives.RemoveAt(i);
                }
            }
        }

        public bool EldirNumbersLoop => NabelMechanicKind == 10
            && TickIndex >= NabelMechanicStartTick + EldirNumberRules.LoopStartTicks
            && TickIndex < NabelMechanicStartTick + EldirNumberRules.LoopEndTicks;

        int EldirRr(int a, int b) => a >= b ? a : a + (int)(NextRandom() % (uint)(b - a + 1));

        void BeginEldirNumbers()
        {
            ClearNabelMechanic();
            NabelMechanicKind = 10;
            NabelMechanicStartTick = TickIndex;
            NabelMechanicEndTick = TickIndex + EldirNumberRules.DurationTicks;
            NabelMechanicNextPulse = 0;
            Boss.PatternName = "안전 기준치 200 · 파란 벽으로 개인 수치 200 이상, 원 밖은 감전";
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirNumberRules.CastTicks * FixedStep;

            foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed))
            {
                Objective(NabelObjectiveKind.EldirNumber, p.Position, p.Id, EldirNumberRules.Threshold, 0);
                var o = NabelObjectives.Last();
                o.Progress = EldirNumberRules.InitialValue;
                o.RoomId = p.RoomId;
            }

            NabelMechanicRequired = NabelObjectives.Count;
            _patternRemaining = EldirNumberRules.DurationTicks * FixedStep + 2;
            EldirScanStarted(); // v134 Scan_Survival_1: Eldirh_Main_Count + 1, Eldirh_Main = 0
            Emit("NabelMechanicStart", Boss.Position, 10, -1);
        }

        void UpdateEldirNumbers()
        {
            int age = TickIndex - NabelMechanicStartTick;
            var counters = NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.EldirNumber).ToArray();
            var participants = counters.Where(o => Players.Any(p => p.Id == o.OwnerId && !p.Departed && p.Hp > 0)).ToArray();
            NabelMechanicProgress = participants.Count(o => o.Progress >= EldirNumberRules.Threshold);

            if (age == EldirNumberRules.TeleportTicks)
            {
                Boss.Position = EldirMap(EldirCentreX, EldirRoomMinY);
            }

            if (age == EldirNumberRules.CastTicks)
            {
                Boss.ActionSequence++;
                Boss.ActionElapsed = 0;
                Boss.ActionDuration = (EldirNumberRules.LoopStartTicks - EldirNumberRules.CastTicks) * FixedStep;
            }

            var field = EldirMap(EldirNumberRules.FieldCentreX, EldirNumberRules.FieldCentreY);

            if (age == EldirNumberRules.FieldTicks)
            { // shockfield: RING 3000 / 1000, 1500 ms
                float end = 0;
                var warn = new AttackZone
                {
                    Shape = ZoneShape.Donut,
                    Center = field,
                    Radius = 1500f / EldirPxX,
                    InnerRadius = EldirNumberRules.FieldRadius / EldirPxX,
                    Telegraph = EldirNumberRules.FieldWarnTicks * FixedStep,
                    ActiveTime = 0,
                    Recovery = 0,
                    Damage = 0,
                    Tag = "NabelEldirFieldWarn"
                };
                AddEnemy(warn, 0, ref end);
            }

            int fieldOn = EldirNumberRules.FieldTicks + EldirNumberRules.FieldWarnTicks;

            if (age >= fieldOn && age < EldirNumberRules.LoopEndTicks && (age - fieldOn) % EldirNumberRules.FieldPulseTicks == 0)
            {
                foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed && p.JumpHeight <= 30f / EldirNumberRules.HeightPx))
                {
                    float dx = (p.Position.x - field.x) * EldirPxX, dy = (p.Position.y - field.y) * EldirPxY / .29f;

                    if (dx * dx + dy * dy < EldirNumberRules.FieldRadius * EldirNumberRules.FieldRadius)
                    {
                        continue;
                    }

                    float end = 0;
                    var hit = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(EldirNumberRules.FieldBonus), "NabelEldirShock");
                    hit.TargetId = p.Id;
                    AddEnemy(hit, 0, ref end); // APPEND HIT AT DAMAGER POS (3 ticks: a 1-tick zone ends before its first check)
                }
            }

            if (age == EldirNumberRules.LoopStartTicks)
            {
                Boss.PatternName = "안전 기준치 200 · 30초";
            }

            // the walls (wall_maker preset 0)
            int loop = age - EldirNumberRules.LoopStartTicks;

            for (int wave = 0; wave < EldirNumberRules.WaveCount; wave++)
            {
                if (loop != EldirNumberRules.FirstWaveTicks + wave * EldirNumberRules.WaveGapTicks)
                {
                    continue;
                }

                bool left = wave % 2 == 0;

                for (int k = 0; k < 3; k++)
                {
                    int b = (wave * 3 + k) * 6, colour = EldirNumberRules.Preset0[b], type = EldirNumberRules.Preset0[b + 1];
                    bool red = colour == 1
                        || colour == 2 && NextRandom() % 100 < 80
                        || colour == 3 && NextRandom() % 100 >= 80
                        || colour == 4 && NextRandom() % 100 < 50;
                    int s1 = EldirRr(
                        EldirNumberRules.Preset0[b + 2],
                        EldirNumberRules.Preset0[b + 3]),
                        s2 = EldirRr(EldirNumberRules.Preset0[b + 4], EldirNumberRules.Preset0[b + 5]);
                    float x = left
                        ? EldirNumberRules.StartL - k * EldirNumberRules.GapX
                        : EldirNumberRules.StartR + k * EldirNumberRules.GapX,
                        y = EldirNumberRules.StartY + k * EldirNumberRules.GapY;
                    Objective(NabelObjectiveKind.EldirNumberPanel, EldirMap(x, y), -1, 1, 0);
                    var panel = NabelObjectives.Last();
                    panel.Direction = type == 0 ? (red ? 2 : 0) : (red ? 3 : 1);
                    panel.Variant = type == 0 ? s1 * 10 + s2 : s2;
                    panel.Destination = EldirMap(left ? x + 4000f : x - 4000f, y);
                    panel.NextActionTick = TickIndex + EldirNumberRules.WallLifeTicks;
                }
            }

            foreach (var panel in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.EldirNumberPanel).ToArray())
            {
                panel.Position = EldirNumberRules.PanelPosition(panel, TickIndex);

                if (TickIndex >= panel.NextActionTick || age >= EldirNumberRules.LoopEndTicks)
                {
                    panel.Active = false;
                    continue;
                }

                float facing = panel.Destination.x >= panel.Anchor.x ? 1 : -1;

                foreach (var counter in participants)
                {
                    var p = Players.First(v => v.Id == counter.OwnerId);
                    counter.Position = p.Position;

                    if (p.Disconnected
                        || p.RoomId != panel.RoomId
                        || TickIndex < counter.NextActionTick
                        || (panel.Counter & (1 << p.Id)) != 0
                        || !EldirNumberRules.Contains(p.Position, panel.Position, facing, EldirNumberRules.RectLength(panel)))
                    {
                        continue;
                    }

                    counter.Progress = EldirNumberRules.Apply(counter.Progress, panel.Direction, panel.Variant);
                    counter.NextActionTick = TickIndex + EldirNumberRules.ContactCooldownTicks;
                    panel.Counter |= 1 << p.Id;
                    Emit("EldirNumberChanged", p.Position, counter.Progress, p.Id);
                }
            }

            // the crosshairs (pop_up_aim + pop_up_target)
            if (loop >= 0 && loop < EldirNumberRules.LoopTicks && loop % EldirNumberRules.SnipeEveryTicks == 0 && participants.Length > 0)
            {
                var alive = Players.Where(p => p.Hp > 0 && !p.Departed).ToArray();

                if (alive.Length > 0)
                {
                    var target = alive[(int)(NextRandom() % (uint)alive.Length)];
                    float side = NextRandom() % 2 == 0 ? -1 : 1;
                    Objective(
                        NabelObjectiveKind.EldirSnipe,
                        Boss.Position + new Vector2(side * EldirNumberRules.SnipeOffset / EldirPxX, 0),
                        target.Id,
                        1,
                        0);
                    var aim = NabelObjectives.Last();
                    aim.State = 0;
                    aim.StateStartTick = TickIndex;
                    aim.NextActionTick = TickIndex + EldirNumberRules.SnipeHomeTicks;
                }
            }

            foreach (var aim in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.EldirSnipe).ToArray())
            {
                if (aim.State == 0)
                {
                    var p = Players.FirstOrDefault(v => v.Id == aim.OwnerId && !v.Departed && v.Hp > 0);

                    if (p != null)
                    { // straight homing, 300 px/s on the map
                        float dx = (p.Position.x - aim.Position.x) * EldirPxX,
                            dy = (p.Position.y - aim.Position.y) * EldirPxY,
                            d = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = EldirNumberRules.SnipeSpeed * FixedStep;

                        if (d > .001f)
                        {
                            float k = Math.Min(1f, step / d);
                            aim.Position += new Vector2(dx * k / EldirPxX, dy * k / EldirPxY);
                        }
                    }

                    if (TickIndex >= aim.NextActionTick)
                    {
                        aim.State = 1;
                        aim.StateStartTick = TickIndex;
                        float end = 0;
                        // v187: the hit area is EldirPopRules.AimRect (toward the map point (0, 0)); see Intersects
                        var shot = Box(aim.Position, new Vector2(
                            EldirNumberRules.SnipeHalf / EldirPxX,
                            EldirNumberRules.SnipeHalf / EldirPxY), EldirNumberRules.ShotHitFromTicks * FixedStep,
                         (EldirNumberRules.ShotHitToTicks - EldirNumberRules.ShotHitFromTicks) * FixedStep, .1f, Bonus(EldirNumberRules.ShotBonus), "NabelEldirNumberSnipe");
                        shot.TargetId = aim.OwnerId;
                        shot.Offset = aim.Position;
                        AddEnemy(shot, 0, ref end);
                    }
                }
                else if (TickIndex >= aim.StateStartTick + EldirNumberRules.ShotHitToTicks + 15)
                {
                    aim.Active = false;
                }
            }

            if (age == EldirNumberRules.LoopEndTicks)
            {
                Boss.ActionSequence++;
                Boss.ActionElapsed = 0;
                Boss.ActionDuration = EldirNumberRules.EndTicks * FixedStep;
            }

            int judge = EldirNumberRules.LoopEndTicks + EldirNumberRules.JudgeTicks, gun = EldirNumberRules.GunStartTicks;

            if (age == judge)
            { // Scan_Survival_3 f3: special_barrier for 200 or more, hold_barrier for the rest (State 1 / 2 on the counter)
                float protect = (gun + EldirNumberRules.GunBarrierEndTicks - judge) * FixedStep;

                foreach (var counter in counters)
                {
                    var p = Players.FirstOrDefault(v => v.Id == counter.OwnerId && !v.Departed && v.Hp > 0);

                    if (p == null)
                    {
                        continue;
                    }

                    counter.StateStartTick = TickIndex;
                    counter.Anchor = p.Position;

                    if (counter.Progress >= EldirNumberRules.Threshold)
                    {
                        counter.State = 1;
                        p.Invulnerable = Math.Max(p.Invulnerable, protect);
                        Emit("EldirBarrier", p.Position, 1, p.Id);
                    }
                    else
                    {
                        counter.State = 2;
                        Emit("EldirBarrier", p.Position, 2, p.Id);
                    }
                }
            }

            foreach (var counter in counters.Where(o => o.State == 2 && age < gun + EldirNumberRules.GunKillTicks))
            { // BEGIN GRAB: held in place
                var p = Players.FirstOrDefault(v => v.Id == counter.OwnerId && v.Hp > 0);

                if (p == null)
                {
                    continue;
                }

                float held = Math.Max(
                    0,
                    TickIndex - counter.StateStartTick - EldirNumberRules.ChainStartTicks) * FixedStep; // Hold_Barrier_1: SET Z SPEED 50
                p.Position = counter.Anchor;
                p.StunTime = Math.Max(p.StunTime, .1f);
                p.DashTime = p.LungeTime = 0;
                p.JumpHeight = held * EldirNumberRules.HoldLiftSpeed / EldirNumberRules.HeightPx;
                p.JumpVelocity = 0;
            }

            if (age == gun)
            {
                Boss.ActionSequence++;
                Boss.ActionElapsed = 0;
                Boss.ActionDuration = EldirNumberRules.GunTicks * FixedStep;
                Boss.PatternName = "안전 기준치 200 · SuperGun";
            }

            if (age == gun + EldirNumberRules.GunKillTicks)
            { // SuperGun f17: Attack_Kill on every player; the held are released
                foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed))
                {
                    float end = 0;
                    var kill = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(EldirNumberRules.KillBonus), "NabelEldirSuperGun");
                    kill.TargetId = p.Id;
                    AddEnemy(kill, 0, ref end);
                }

                foreach (var counter in counters.Where(o => o.State == 2))
                {
                    counter.State = 3;
                }
            }

            if (age >= gun + EldirNumberRules.GunGroggyTicks)
            { // SuperGun f18
              // 2026-12-06 user decision (12-player interfere): every present party must meet the f18 condition on its own seats (raid total no
              //  longer counts); without a roster the owner party is everyone, as before. The groggy rate below uses the owner party's count.
                int protectedCount = 0;
                bool success = true;

                for (int q = 0; q < InterfereRules.MaxParties; q++)
                {
                    if (q != InterfereOwnerParty && (GuestPartyMask >> q & 1) == 0)
                    {
                        continue;
                    }

                    int pc = counters.Count(o => o.State == 1
                        && Players.Any(p => p.Id == o.OwnerId && p.Hp > 0 && !p.Departed && InParty(p, q)));
                    bool single = (q == InterfereOwnerParty && RaidSingle) || Players.Count(p => !p.Departed && InParty(p, q)) <= 1;
                    success &= pc > (single ? 0 : 1); // f18: Single >= 1, else >= 2
                    if (q == InterfereOwnerParty)
                    {
                        protectedCount = pc;
                    }

                    if (!InterfereRoster)
                    {
                        break;
                    }
                }

                if (success)
                {
                    CompleteNabelMechanic();
                    NabelVulnerableUntilTick = TickIndex + EldirNumberRules.StackGroggyTicks;
                    EldirGroggyUntil = NabelVulnerableUntilTick;
                    EldirGroggyRatePct = RaidSingle
                        ? 100 + EldirNumberRules.SingleRewardPct
                        : 100 + Math.Max(
                            0,
                            protectedCount - 1) * EldirNumberRules.StackGroggyStepPct; // stack_groggy.act: Single_Reward -75
                    Boss.PatternName = "안전 기준치 200 파훼 · 받는 피해 " + (EldirGroggyRatePct - 100) + "% 증가";

                    // stack_groggy: 550 ms IMPROVED INVINCIBLE REMOVE ALL, 1000 ms special_barrier SET CUSTOM ACTION 1 (Ark_Barrier_2, the end)
                    foreach (var c in counters.Where(o => o.State == 1))
                    {
                        var p = Players.FirstOrDefault(v => v.Id == c.OwnerId);

                        if (p != null)
                        {
                            p.Invulnerable = Math.Min(p.Invulnerable, EldirNumberRules.StackInvincibleTicks * FixedStep);
                        }
                    }

                    EldirMainEnded(TickIndex + EldirNumberRules.StackGroggyTicks - 6); // v134 Pattern_Groggy_Time - 100 ms: PROC 2 again
                    EldirRemoveStructures(); // v135 stack_groggy: build_ups destroyed, drones out, towers end
                }
                else
                {
                    NabelMechanicKind = -1;
                    ClearEnemyZones();
                    _patternRemaining = NabelPatternGap;
                    Emit("NabelMechanicFailed", Boss.Position, 10, -1);
                    EldirMainEnded(NabelMechanicStartTick + gun + EldirNumberRules.GunProcTicks);
                } // v134 SuperGun f23 (7850 ms): PROC 2 again
                  // the counters carry the barriers until their End animations are over (ExpireEldirBarriers)
                int barrierEnd = success
                    ? TickIndex + EldirNumberRules.StackBarrierEndTicks + EldirNumberRules.BarrierEndTicks
                    : NabelMechanicStartTick + gun + EldirNumberRules.GunBarrierEndTicks + EldirNumberRules.BarrierEndTicks;
                NabelObjectives.RemoveAll(o => o.Kind != NabelObjectiveKind.EldirNumber || o.State == 0);

                foreach (var c in NabelObjectives)
                {
                    c.NextActionTick = c.State == 1
                        ? barrierEnd
                        : NabelMechanicStartTick + gun + EldirNumberRules.GunKillTicks + EldirNumberRules.BarrierEndTicks;
                }

                return;
            }
        }
    }
}
