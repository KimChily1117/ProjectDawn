#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v135 (user 2026-11-11: "구조물 진행"): Eldir phase 1 structures, rebuilt from the source (Research/eldir-ai-20261111/eldir-objects-dump.txt,
    // RaidSimulation.EldirAi.cs for PROC 1). Map px / ms below are the source's; distances use the floor depth 0.29 like the other Eldir checks.
    //   PROC 1 (proc.act, 4000 ms ABSOLUTE): Drone_Call >= 3 -> an instant build drone (arg 2) and the count resets; else fewer than 4 build_ups /
    //     pulse bombs / towers -> a build drone (arg 0), count + 1; else a boost drone (arg 1), count + 1. The drone (drone_build.obj 109121963)
    //     appears at rr(L+100..R-100) x rr(U+50..D-50), z 300 (Drone1Appear_Drone.ani: its frame 3 at 1490 ms starts the build action).
    //   drone_build_0 / _2: while a structure (build_up / pulse bomb / tower / attack drone) is within 300 px it flies at 330 px/s to a random
    //     rr(L+100..R-100) x rr(U+40..D-40) (re-checked every 300 ms); with none near it stops, and 300 ms later builds -- with fewer than 4
    //     towers + build_ups gacha(build_up 70, pulse bomb 15, attack drone 15), else 50 / 50 pulse bomb / attack drone -- scans for 2600 ms
    //     and leaves (Drone_Out_B, 1680 ms). Build times: build_up 9500 ms (instant: 100), tower type rr(0,2).
    //   drone_build_1: flies to a build_up without a boost drone within 1000 px, attaches (z +300) and adds 100 ms to its progress every 100 ms
    //     for 2600 ms (TARGET CASTING TIME o:Drone_Build_Boost), then leaves; none found -> behaves as _0.
    //   build_up (109121974): Start_Build_Up 1050 ms, then Building: GREEN CIRCLE 230 ([NO GAUGE]) and a TARGET CASTING of Build_Up_Time. A live
    //     player within 115 px pauses it and every 100 ms takes 200 ms of progress back (-25 more per extra player: Casting_Minus -200);
    //     progress under 10 ms -> Cancel (660 ms): c:Pulse_Stack_Gauge + 10 (to 100 at most). Full -> Complete: tower (109121957) of the type.
    //   tower: Energy_Tower_Start 1230 ms (Sec_Level + 1), then every 150 ms Tower_Set picks its attack:
    //     Arc (type 0, 800 ms, ammo 15): Ark_Ready 360 ms, then every 800 ms (first at once) an arc_attack: every live player within 300 px gets an
    //       arc_strike (Clositer_Red CIRCLE 110 for 800 ms, following the player), none -> one on the 300 px ring at a random angle; at 800 ms
    //       the strike bursts (radius 55, Arc_Damage 105) under an ArcLightningLine chain from the tower. Ammo 0 -> Ark_End 360 ms -> End.
    //     Radial (type 1, ammo 5): Radial_Ready 360 ms, every 5000 ms (first at once) a radial_pulse (scale 2, radius 300, 2000 ms): at its end
    //       everyone within 300 px is hit (Slash 105) -> Radial_End 360 ms -> End.
    //     Hammer (type 2, ammo 5): Change_Tower 1000 ms, then Hammer_Tower.ani (2900 ms loop): frame 0 a CIRCLE 430 warning for 1500 ms, frame 5
    //       (1400 ms) a hit within 215 px (Normal_Damage 100) and a hammer_attack ring from 155 px growing 76 px every 300 ms six times whose band
    //       (r - 76 .. r) hits every 150 ms (Hammer 150) -> Revert_Tower 1230 ms -> End.
    //     End 670 ms (Sec_Level - 1).
    //   Main patterns: PROC 1 is off while a main runs (Scan_Survival_1 / T_Pulse_1) and on again when it ends; groggy / stack_groggy remove
    //     the structures (build_up -> Destroy, drones -> out, towers -> End).
    // Not built yet (marked): pulse bombs and attack drones (the drone's 30 % picks create nothing; they come with the hacking step), the
    //   towers' hacking (Tower_Set's Hack_Ready / DDR), the Pulse_Stack gauge UI, Sec_Level effects (hard only), Warp_Cannon.
    public static class EldirBuildRules
    {
        // 2026-11-20 user decision A (solo = original Single difficulty, raidDifficulty 2): proc.act Raid_Diff_Check_Single o:Build_Drone_Summon_Time 8000,
        //  Drone_Call_MAX_Single 5; build_up / pulse_bomb_end Pulse_Stack_Plus_Single + 40; complete.act raidDifficulty 2 -> behavior 0 (Arc).
        public const int SingleCallTicks = 480, SingleDroneCallMax = 5, SingleGaugeCancel = 40;
        public const int CallTicks = 240,
            DroneCallMax = 3,
            AppearTicks = 89,
            OutTicks = 101,
            CheckTicks = 18,
            BuildDelayTicks = 18,
            ScanTicks = 156,
            BoostTicks = 156;
        public const float DroneSpeed = 330f, NearPx = 300f, BoostSearchPx = 1000f, DroneZ = 300f, Depth = .29f;
        public const int BuildUpMs = 9500, InstantMs = 100, StartTicks = 63, CancelTicks = 40, DestroyTicks = 40;
        public const float BuildUpRadius = 115f, BuildUpWarnSize = 230f;
        public const int DrainMs = 200, DrainExtraMs = 25, BoostMs = 100, GaugeCancel = 10, GaugeMax = 100;
        public const int TowerStartTicks = 74, TowerSetTicks = 9, ReadyTicks = 22, EndAnimTicks = 22, TowerEndTicks = 40;
        public const int ArcEveryTicks = 48, ArcAmmo = 15, ArcWarnTicks = 48, ArcBurstTicks = 22;
        public const float ArcRadius = 300f, ArcStrikeRadius = 55f, ArcBonus = 105f;
        public const int RadialEveryTicks = 300, RadialAmmo = 5, RadialLoopTicks = 120;
        public const float RadialRadius = 300f, RadialBonus = 105f;
        public const int HammerChangeTicks = 60, HammerLoopTicks = 174, HammerHitTicks = 84, HammerWarnTicks = 90, HammerAmmo = 5, HammerRevertTicks = 74;
        public const float HammerWarnSize = 430f, HammerHitRadius = 215f, HammerHitBonus = 100f, RingStart = 155f, RingStep = 76f, RingBonus = 150f;
        public const int RingStepTicks = 18, RingSteps = 6, RingHitTicks = 9;

        // floor distance in map px with the 0.29 depth (as Eldir's other [DISTANCE] checks)
        public static float Dist(Vector2 a, Vector2 b)
        {
            var pa = RaidSimulation.EldirPx(a);
            var pb = RaidSimulation.EldirPx(b);
            float dx = pa.x - pb.x, dy = (pa.y - pb.y) / Depth;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }

    public partial class RaidSimulation
    {
        public int EldirBuildTick = -1, EldirDroneCall, EldirDataGauge, EldirSecLevel, EldirStructureSkips, EldirNextId = 10000;
        // v135: the structures live in their own list -- the Dawn stand-in patterns and Scan_Survival clear NabelObjectives when they start,
        //  but drones, build_ups and towers stay until groggy / stack_groggy remove them (source: they are Eldir's children, not the pattern's).
        public List<NabelObjective> EldirObjects = new List<NabelObjective>();

        NabelObjective EldirSpawn(NabelObjectiveKind kind, Vector2 at, int owner)
        {
            var o = new NabelObjective
            {
                Id = EldirNextId++,
                Kind = kind,
                Position = at,
                Anchor = at,
                Destination = at,
                OwnerId = owner,
                SpawnTick = TickIndex,
                StateStartTick = TickIndex,
                RoomId = BossRoom
            };
            EldirObjects.Add(o);
            return o;
        }
        bool EldirBuildOn => EldirAiActive && NabelMechanicKind < 0 && !NabelMechanicVulnerable;

        bool EldirStructure(NabelObjective o) => o.Active
            && (o.Kind == NabelObjectiveKind.EldirBuildUp && o.State < 2 || o.Kind == NabelObjectiveKind.EldirTower && o.State < 6);

        int EldirRrF(int a, int b) => a >= b ? a : a + (int)(NextRandom() % (uint)(b - a + 1));

        void UpdateEldirBuild()
        {
            if (!(IsNabel && NabelStage == 1 && NabelBossPhase == 1))
            {
                EldirBuildTick = -1;
                return;
            }

            // PROC 1: on while no main runs (groggy included: it is turned on again when the main ends)
            if (EldirBuildOn)
            {
                int callTicks = RaidSingle ? EldirBuildRules.SingleCallTicks : EldirBuildRules.CallTicks;

                if (EldirBuildTick < 0)
                {
                    EldirBuildTick = TickIndex + callTicks;
                }

                if (TickIndex >= EldirBuildTick)
                {
                    EldirBuildTick += callTicks;
                    int count = EldirObjects.Count(EldirBuildStructure); // v184: [IS INDEX] 109121974 109121962 109121957 -- pulse bombs count too
                    int arg = EldirDroneCall >= (RaidSingle ? EldirBuildRules.SingleDroneCallMax : EldirBuildRules.DroneCallMax)
                        ? 2
                        : count < 4 ? 0 : 1;

                    if (arg == 2)
                    {
                        EldirDroneCall = 0;
                    }
                    else
                    {
                        EldirDroneCall++;
                    }

                    var at = EldirMap(
                        EldirRrF((int)EldirRoomMinX + 100, (int)EldirRoomMaxX - 100),
                        EldirRrF((int)EldirRoomMinY + 50, (int)EldirRoomMaxY - 50));
                    var d = EldirSpawn(NabelObjectiveKind.EldirDrone, at, -1);
                    d.Variant = arg;
                    d.State = 0;
                }
            }
            else
            {
                EldirBuildTick = -1;
            }

            foreach (var o in EldirObjects.Where(o => o.Active
                && (o.Kind == NabelObjectiveKind.EldirDrone || o.Kind == NabelObjectiveKind.EldirBuildUp || o.Kind == NabelObjectiveKind.EldirTower || o.Kind == NabelObjectiveKind.EldirArcStrike || o.Kind == NabelObjectiveKind.EldirRadialPulse || o.Kind == NabelObjectiveKind.EldirHammerRing || EldirPulseKind(o.Kind)))
                .ToArray())
            {
                switch (o.Kind)
                {
                    case NabelObjectiveKind.EldirDrone:
                        UpdateEldirDrone(o);
                        break;
                    case NabelObjectiveKind.EldirBuildUp:
                        UpdateEldirBuildUp(o);
                        break;
                    case NabelObjectiveKind.EldirTower:
                        UpdateEldirTower(o);
                        break;
                    case NabelObjectiveKind.EldirArcStrike:
                        UpdateEldirArcStrike(o);
                        break;
                    case NabelObjectiveKind.EldirRadialPulse:
                        UpdateEldirRadialPulse(o);
                        break;
                    case NabelObjectiveKind.EldirHammerRing:
                        UpdateEldirHammerRing(o);
                        break;
                    case NabelObjectiveKind.EldirPulseBomb:
                        UpdateEldirPulseBomb(o);
                        break; // v184 RaidSimulation.EldirBuildAttack.cs
                    case NabelObjectiveKind.EldirHep:
                        UpdateEldirHep(o);
                        break;
                }
            }

            EldirObjects.RemoveAll(o => !o.Active
                && (o.Kind == NabelObjectiveKind.EldirDrone || o.Kind == NabelObjectiveKind.EldirBuildUp || o.Kind == NabelObjectiveKind.EldirTower || o.Kind == NabelObjectiveKind.EldirArcStrike || o.Kind == NabelObjectiveKind.EldirRadialPulse || o.Kind == NabelObjectiveKind.EldirHammerRing || EldirPulseKind(o.Kind)));
        }

        void EldirState(NabelObjective o, int state)
        {
            o.State = state;
            o.StateStartTick = TickIndex;
        }

        int EldirAge(NabelObjective o) => TickIndex - o.StateStartTick;

        bool EldirNear(Vector2 p, float px, bool boostOnly = false, NabelObjective self = null) => EldirObjects.Any(s => s != self
            && EldirBuildStructure(s)
            && (!boostOnly || s.Kind == NabelObjectiveKind.EldirBuildUp)
            && EldirBuildRules.Dist(s.Position, p) < px);

        // drone states: 0 appear, 1 checking, 2 flying (to Destination), 3 settled (builds 300 ms later), 4 scanning, 5 boost flight,
        //  6 boosting (OwnerId = the build_up's Id), 7 out
        void UpdateEldirDrone(NabelObjective d)
        {
            int age = EldirAge(d);

            switch (d.State)
            {
                case 0:
                    if (age < EldirBuildRules.AppearTicks)
                    {
                        return;
                    }

                    if (d.Variant == 1)
                    {
                        var target = EldirObjects.Where(s => s.Active && s.Kind == NabelObjectiveKind.EldirBuildUp && s.State == 1 && EldirBuildRules.Dist(
                            s.Position,
                            d.Position) < EldirBuildRules.BoostSearchPx
                         && !EldirObjects.Any(b => b.Active
                             && b.Kind == NabelObjectiveKind.EldirDrone
                             && b.State >= 5
                             && b.State <= 6
                             && b.OwnerId == s.Id)).OrderBy(s => EldirBuildRules.Dist(s.Position, d.Position)).FirstOrDefault();

                        if (target != null)
                        {
                            d.OwnerId = target.Id;
                            d.Destination = target.Position;
                            EldirState(d, 5);
                            return;
                        }
                    }
                    if (EldirNear(d.Position, EldirBuildRules.NearPx, false, null))
                    {
                        EldirDroneNewDestination(d);
                        EldirState(d, 2);
                    }
                    else
                    {
                        EldirState(d, 1);
                    }

                    return;
                case 1: // CHECK TIME 300: none within 300 -> stop and build
                    if (age < EldirBuildRules.CheckTicks)
                    {
                        return;
                    }

                    if (EldirNear(d.Position, EldirBuildRules.NearPx))
                    {
                        EldirDroneNewDestination(d);
                        EldirState(d, 2);
                    }
                    else
                    {
                        EldirState(d, 3);
                    }

                    return;
                case 2:
                    EldirDroneFly(d, d.Destination);
                    if (age % EldirBuildRules.CheckTicks == 0 && age > 0 && !EldirNear(d.Position, EldirBuildRules.NearPx))
                    {
                        EldirState(d, 3);
                        return;
                    }
                    if (EldirBuildRules.Dist(d.Position, d.Destination) < 1f)
                    {
                        EldirState(d, 1);
                    }

                    return;
                case 3:
                    if (age < EldirBuildRules.BuildDelayTicks)
                    {
                        return;
                    }

                    EldirDroneBuild(d);
                    EldirState(d, 4);
                    return;
                case 4:
                    if (age >= EldirBuildRules.ScanTicks)
                    {
                        EldirState(d, 7);
                    }

                    return;
                case 5:
                    {
                        var t = EldirObjects.FirstOrDefault(s => s.Active
                            && s.Id == d.OwnerId
                            && s.Kind == NabelObjectiveKind.EldirBuildUp
                            && s.State == 1);

                        if (t == null)
                        {
                            d.Variant = 0;
                            EldirState(d, 1);
                            return;
                        }

                        d.Destination = t.Position;
                        EldirDroneFly(d, t.Position);

                        if (EldirBuildRules.Dist(d.Position, t.Position) < 1f)
                        {
                            EldirState(d, 6);
                        }

                        return;
                    }
                case 6:
                    {
                        var t = EldirObjects.FirstOrDefault(s => s.Active
                            && s.Id == d.OwnerId
                            && s.Kind == NabelObjectiveKind.EldirBuildUp
                            && s.State == 1);

                        if (t == null)
                        {
                            d.Variant = 0;
                            EldirState(d, 1);
                            return;
                        }

                        d.Position = t.Position;

                        if (age % 6 == 0 && EldirBuildUpPlayers(t) == 0)
                        {
                            t.Progress += EldirBuildRules.BoostMs; // TARGET CASTING TIME +100 every 100 ms
                        }

                        if (age >= EldirBuildRules.BoostTicks)
                        {
                            EldirState(d, 7);
                        }

                        return;
                    }
                case 7:
                    if (age >= EldirBuildRules.OutTicks)
                    {
                        d.Active = false;
                    }

                    return;
            }
        }

        void EldirDroneNewDestination(NabelObjective d)
        {
            d.Destination = EldirMap(
                EldirRrF((int)EldirRoomMinX + 100, (int)EldirRoomMaxX - 100),
                EldirRrF((int)EldirRoomMinY + 40, (int)EldirRoomMaxY - 40));
        }

        void EldirDroneFly(NabelObjective d, Vector2 to)
        {
            var a = EldirPx(d.Position);
            var b = EldirPx(to);
            float dx = b.x - a.x, dy = b.y - a.y, len = (float)Math.Sqrt(dx * dx + dy * dy), step = EldirBuildRules.DroneSpeed * FixedStep;

            if (len <= step)
            {
                d.Position = to;
                return;
            }

            d.Position = EldirMap(a.x + dx / len * step, a.y + dy / len * step);
        }

        void EldirDroneBuild(NabelObjective d)
        {
            int towersBuilds = EldirObjects.Count(s => s.Active
                && (s.Kind == NabelObjectiveKind.EldirBuildUp && s.State < 2 || s.Kind == NabelObjectiveKind.EldirTower && s.State < 6));
            uint roll = NextRandom() % 100;
            int pick = towersBuilds < 4
                ? (roll < 70 ? 3 : roll < 85 ? 4 : 5)
                : (roll < 50 ? 4 : 5); // gacha(3,70,4,15,5,15) / gacha(4,50,5,50)
            if (pick == 3)
            {
                int type = EldirRrF(0, 2);
                var b = EldirSpawn(NabelObjectiveKind.EldirBuildUp, d.Position, -1);
                b.Required = d.Variant == 2 ? EldirBuildRules.InstantMs : EldirBuildRules.BuildUpMs;
                b.Variant = type;
                b.Progress = 0;
                b.State = 0;
                Emit("EldirBuildUp", b.Position, type, -1);
            }
            else if (pick == 4)
            {
                EldirSpawnBomb(
                    d.Position,
                    d.Variant == 2 ? EldirPulseRules.InstantMs : EldirPulseRules.BombSetMs,
                    d.Variant == 2
                        ? 100
                        : EldirPulseRules.BombAttackMs); // v184 drone_build_0: ARG id 3 5000 4000, drone_build_2: id 3 100 100
            }
            else
            {
                EldirStructureSkips++;
                Emit("EldirStructurePending", d.Position, pick, -1);
            } // attack drone (5): not built yet
        }

        int EldirBuildUpPlayers(NabelObjective b) => Players.Count(p => p.Hp > 0
            && !p.Departed
            && p.RoomId == BossRoom
            && EldirBuildRules.Dist(p.Position, b.Position) <= EldirBuildRules.BuildUpRadius);

        // build_up states: 0 start, 1 building (Progress = elapsed ms, Required = Build_Up_Time), 2 cancel, 3 destroy
        void UpdateEldirBuildUp(NabelObjective b)
        {
            int age = EldirAge(b);

            if (b.State == 0)
            {
                if (age >= EldirBuildRules.StartTicks)
                {
                    EldirState(b, 1);
                }

                return;
            }

            if (b.State == 1)
            {
                if (age % 6 != 0)
                {
                    return; // the source steps every 100 ms
                }

                int n = EldirBuildUpPlayers(b);

                if (n > 0)
                {
                    b.Progress -= EldirBuildRules.DrainMs + EldirBuildRules.DrainExtraMs * (Math.Min(n, 5) - 1);

                    if (b.Progress < 10)
                    { // Cancel: Pulse_Stack_Gauge + 10
                        EldirState(b, 2);

                        if (EldirDataGauge < EldirBuildRules.GaugeMax)
                        {
                            EldirDataGauge = Math.Min(
                                EldirBuildRules.GaugeMax,
                                EldirDataGauge + (RaidSingle ? EldirBuildRules.SingleGaugeCancel : EldirBuildRules.GaugeCancel));
                        }

                        Emit("EldirBuildUpCancel", b.Position, EldirDataGauge, -1);
                    }

                    return;
                }

                if (age > 0)
                {
                    b.Progress += 100;
                }

                if (b.Progress >= b.Required)
                { // Complete -> tower
                    b.Active = false;
                    var t = EldirSpawn(NabelObjectiveKind.EldirTower, b.Position, -1);
                    t.Variant = RaidSingle ? 0 : b.Variant; // complete.act: Single -> Arc
                    t.Counter = b.Variant == 0
                        ? EldirBuildRules.ArcAmmo
                        : b.Variant == 1 ? EldirBuildRules.RadialAmmo : EldirBuildRules.HammerAmmo;
                    t.State = 0;
                    t.StateStartTick = TickIndex;
                    EldirSecLevel++;
                    Emit("EldirTowerStart", t.Position, t.Variant, -1);
                }

                return;
            }

            if (b.State == 2 && age >= EldirBuildRules.CancelTicks)
            {
                b.Active = false;
            }

            if (b.State == 3 && age >= EldirBuildRules.DestroyTicks)
            {
                b.Active = false;
            }
        }

        // tower states: 0 start, 1 idle (Tower_Set), 2 ready / change, 3 attack loop, 4 end of attack (Ark_End / Radial_End / Revert), 6 End
        void UpdateEldirTower(NabelObjective t)
        {
            int age = EldirAge(t);

            switch (t.State)
            {
                case 0:
                    if (age >= EldirBuildRules.TowerStartTicks)
                    {
                        EldirState(t, 1);
                    }

                    return;
                case 1:
                    if (age >= EldirBuildRules.TowerSetTicks)
                    {
                        EldirState(t, 2);
                    }

                    return; // (the hacking branch of Tower_Set is not built yet)
                case 2:
                    {
                        int ready = t.Variant == 2 ? EldirBuildRules.HammerChangeTicks : EldirBuildRules.ReadyTicks;

                        if (age < ready)
                        {
                            return;
                        }

                        EldirState(t, 3);
                        t.NextActionTick = TickIndex;
                        age = 0;
                        goto case 3;
                    } // the attack action's frame 0 / IMMEDIATE runs the same tick
                case 3:
                    if (t.Variant == 0)
                    {
                        if (TickIndex >= t.NextActionTick && t.Counter > 0)
                        {
                            t.Counter--;
                            t.NextActionTick = TickIndex + EldirBuildRules.ArcEveryTicks;
                            EldirArcAttack(t);
                        }
                    }
                    else if (t.Variant == 1)
                    {
                        if (TickIndex >= t.NextActionTick && t.Counter > 0)
                        {
                            t.Counter--;
                            t.NextActionTick = TickIndex + EldirBuildRules.RadialEveryTicks;
                            var r = EldirSpawn(NabelObjectiveKind.EldirRadialPulse, t.Position, t.Id);
                            r.State = 0;
                            r.Variant = EldirRrF(0, 360);
                        }
                    }
                    else
                    {
                        int loop = age % EldirBuildRules.HammerLoopTicks;

                        // frame 0: the CIRCLE 430 Gravity_Hammer warning (1500 + 200 ms) -- drawn by the client from the tower's state (no zone: a 0-damage
                        //  zone would still count as a hit)
                        if (loop == EldirBuildRules.HammerHitTicks && t.Counter > 0)
                        {
                            t.Counter--;
                            float end = 0;
                            var hit = Ellipse(
                                t.Position,
                                new Vector2(
                                    EldirBuildRules.HammerHitRadius / EldirPxX,
                                    EldirBuildRules.HammerHitRadius * EldirBuildRules.Depth / EldirPxY),
                                0,
                                FixedStep * 12,
                                .1f,
                                Bonus(EldirBuildRules.HammerHitBonus),
                                "NabelEldirHammer");
                            AddEnemy(hit, 0, ref end);
                            var ring = EldirSpawn(NabelObjectiveKind.EldirHammerRing, t.Position, t.Id);
                            ring.State = 0;
                        }
                    }
                    // CHECK TIME 150: out of ammo -> the attack's end
                    if (t.Counter < 1
                        && age % 9 == 0
                        && (t.Variant != 2 || age % EldirBuildRules.HammerLoopTicks > EldirBuildRules.HammerHitTicks))
                    {
                        EldirState(t, 4);
                    }

                    return;
                case 4:
                    {
                        int endTicks = t.Variant == 2 ? EldirBuildRules.HammerRevertTicks : EldirBuildRules.EndAnimTicks;

                        if (age >= endTicks)
                        {
                            EldirState(t, 6);
                            EldirSecLevel = Math.Max(0, EldirSecLevel - 1);
                        }

                        return;
                    }
                case 6:
                    if (age >= EldirBuildRules.TowerEndTicks)
                    {
                        t.Active = false;
                    }

                    return;
            }
        }

        // arc_attack: every live player within 300 px of the tower gets a strike; none -> one strike on the 300 px ring at a random angle
        void EldirArcAttack(NabelObjective t)
        {
            var near = Players.Where(p => p.Hp > 0
                && !p.Departed
                && p.RoomId == BossRoom
                && EldirBuildRules.Dist(p.Position, t.Position) < EldirBuildRules.ArcRadius)
                .ToArray();

            if (near.Length > 0)
            {
                foreach (var p in near)
                {
                    EldirArcStrike(t, p.Position, p.Id);
                }
            }
            else
            {
                double a = EldirRrF(0, 360) * Math.PI / 180;
                var c = EldirPx(t.Position);
                EldirArcStrike(
                    t,
                    EldirMap(
                        c.x + (float)Math.Cos(a) * EldirBuildRules.ArcRadius,
                        c.y + (float)Math.Sin(a) * EldirBuildRules.ArcRadius * EldirBuildRules.Depth),
                    -1);
            }
        }

        void EldirArcStrike(NabelObjective t, Vector2 at, int follow)
        {
            var s = EldirSpawn(NabelObjectiveKind.EldirArcStrike, at, follow);
            s.Anchor = t.Position;
            s.Direction = t.Id;
            s.State = 0;
        }

        void UpdateEldirArcStrike(NabelObjective s)
        {
            int age = EldirAge(s);

            if (s.State == 0)
            {
                var p = Players.FirstOrDefault(v => v.Id == s.OwnerId && v.Hp > 0 && !v.Departed);

                if (p != null)
                {
                    s.Position = p.Position; // FOLLOWING TARGET 1 1 0
                }

                if (s.Variant == 1 && s.OwnerId < 0)
                {
                    var d = EldirObjects.FirstOrDefault(v => v.Active && v.Id == s.Direction && v.Kind == NabelObjectiveKind.EldirArcDrone);

                    if (d != null)
                    {
                        var c = EldirPx(d.Position);
                        s.Position = EldirMap(c.x + s.Destination.x, c.y + s.Destination.y);
                    }
                } // v192: an attack-20 drone's ring strike follows its arc_attack (= the drone)
                if (age >= EldirBuildRules.ArcWarnTicks)
                {
                    EldirState(s, 1);
                    float end = 0;
                    var hit = Ellipse(
                        s.Position,
                        new Vector2(
                            EldirBuildRules.ArcStrikeRadius / EldirPxX,
                            EldirBuildRules.ArcStrikeRadius * EldirBuildRules.Depth / EldirPxY),
                        0,
                        FixedStep * EldirBuildRules.ArcBurstTicks,
                        .1f,
                        Bonus(EldirBuildRules.ArcBonus),
                        "NabelEldirArc");
                    AddEnemy(hit, 0, ref end);
                }

                return;
            }

            if (age >= 54)
            {
                s.Active = false; // ArchArrowCrack_04: 900 ms
            }
        }

        void UpdateEldirRadialPulse(NabelObjective r)
        {
            int age = EldirAge(r);
            var tower = EldirObjects.FirstOrDefault(t => t.Active && t.Id == r.OwnerId && t.Kind == NabelObjectiveKind.EldirTower);

            if (tower != null)
            {
                r.Position = tower.Position;
            }

            if (r.State == 0 && age >= EldirBuildRules.RadialLoopTicks)
            {
                EldirState(r, 1);
                float end = 0;
                var hit = Ellipse(
                    r.Position,
                    new Vector2(EldirBuildRules.RadialRadius / EldirPxX, EldirBuildRules.RadialRadius * EldirBuildRules.Depth / EldirPxY),
                    0,
                    FixedStep * 3,
                    .1f,
                    Bonus(EldirBuildRules.RadialBonus),
                    "NabelEldirRadial");
                AddEnemy(hit, 0, ref end);
                return;
            }

            if (r.State == 1 && age >= 43)
            {
                r.Active = false; // radial_pulse_end: destroyed at 720 ms
            }
        }

        // hammer_attack: radius 155 + 76 every 300 ms (six times); the band (r - 76 .. r) hits every 150 ms
        void UpdateEldirHammerRing(NabelObjective g)
        {
            int age = EldirAge(g), steps = Math.Min(EldirBuildRules.RingSteps, age / EldirBuildRules.RingStepTicks);
            float r = EldirBuildRules.RingStart + EldirBuildRules.RingStep * steps;

            if (age % EldirBuildRules.RingHitTicks == 0)
            {
                foreach (var p in Players.Where(p => p.Hp > 0
                    && !p.Departed
                    && p.RoomId == BossRoom
                    && p.JumpHeight < 30f / EldirNumberRules.HeightPx))
                {
                    float d = EldirBuildRules.Dist(p.Position, g.Position);

                    if (d <= r - EldirBuildRules.RingStep || d >= r)
                    {
                        continue;
                    }

                    float end = 0;
                    var hit = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(EldirBuildRules.RingBonus), "NabelEldirHammerRing");
                    hit.TargetId = p.Id;
                    AddEnemy(hit, 0, ref end);
                }
            }

            if (age >= EldirBuildRules.RingStepTicks * (EldirBuildRules.RingSteps + 1))
            {
                g.Active = false;
            }
        }

        // groggy / stack_groggy: Build_Up_Remove (Destroy), Drone_Remove (out), Tower_Remove (End)
        void EldirRemoveStructures()
        {
            EldirRemovePulse(); // v184
            foreach (var o in EldirObjects.Where(o => o.Active))
            {
                if (o.Kind == NabelObjectiveKind.EldirBuildUp && o.State < 2)
                {
                    EldirState(o, 3);
                }
                else if (o.Kind == NabelObjectiveKind.EldirDrone && o.State != 7)
                {
                    EldirState(o, 7);
                }
                else if (o.Kind == NabelObjectiveKind.EldirTower && o.State < 6)
                {
                    EldirState(o, 6);
                    EldirSecLevel = Math.Max(0, EldirSecLevel - 1);
                }
            }
        }
    }
}
