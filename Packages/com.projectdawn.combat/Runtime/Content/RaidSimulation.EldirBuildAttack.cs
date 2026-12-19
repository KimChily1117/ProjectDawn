#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v184 (user 2026-11-14 "엘디르 1페이즈 원작 AI 및 일반 공격 완성"): Eldir phase 1 normal attack 4 = group Build_Up
    // (engravedeldirh.mob [action group] Build_Up: ATTACK 4 1_Build_Up_Start, 5 1_Build_Up_Shot, 6 1_Hook_Air_Build_Up_Start,
    //  7 1_Hook_Air_Build_Up_Shot; group Hook_Air: CUSTOM 0 Hook_Air_Start, 1 Hook_Air_Move, 2 Hook_Air_End).
    // Dumps: Research/eldir-ai-20261111/eldir-actions-dump.txt (lines 258-345, 1146-1195), eldir-objects-dump.txt (high_energy_pallet,
    // pulse_exp). Times in ms from each action's start; frame times from the ANIs.
    //   Start (Normal_Casting_0.ani, 2140 ms, UNINTERRUPTIBLE): frame 0 Build_Order =
    //       1 if 3 or more of build_up / pulse bomb / tower / attack-drone summon exist, else 2 if none of them is within 300 px of Eldir,
    //       else 3; a red TARGET CASTING of 1500 ms, then  2 -> Shot,  3 -> Hook_Air_Start,  1 -> only its frame-9 / frame-10 triggers are
    //       enabled (a boost drone on one structure) -- at 1500 ms the animation is already in frame 10 (1200..2020), so whether they
    //       still run depends on the engine's [FRAME] rule, which is NOT confirmed: nothing is created here (marked).
    //   Shot (Attack_Scanner_0.ani, 1600 ms): frame 1 @150 -- Build_Count >= 3: Build_Count = 0 and rs(attack-drone summon 7000 ms,
    //       build_up 100 ms, pulse bomb 100 ms); else Build_Count + 1 and a pulse bomb (set time 5000 ms). All at 125 px in front.
    //       [ON END ANIMATION] [RESTART COOLTIME] 4.
    //   Hook_Air_Start (930 ms, rises 120 px from frame 4) -> Hook_Air_Move: Pattern_Order 0 = Build_Up_Air_Move: 500 px/s to a random
    //       point rr(L..R) x rr(U..D); there, while a structure is within 300 px another point; else -> Hook_Air_Build_Up_Start
    //       (Air_Scanner_0.ani, frame 4 @480; within 300 px of a map end it turns to the map centre) -> Hook_Air_Build_Up_Shot
    //       (Air_Scanner_2.ani: frame 1 @100 -- Build_Count >= 3: reset and rs(build_up 100 ms, pulse bomb 100 ms with attack time 0,
    //       attack-drone summon 100 ms); else + 1 and rs(pulse bomb 5000 / 4000, build_up 9500, attack-drone summon 7000);
    //       frame 6 @600 [RESTART COOLTIME] 4 -> Hook_Air_End (880 ms).
    //   pulse bomb (pulse_bomb_set.obj 109121962, ARG id, 3 spheres, set time, attack time 4000):
    //       Start 660 ms -> Basic: GREEN CIRCLE 180 [NO GAUGE], TARGET CASTING of the set time that starts at 30-40 % of it; a live
    //       player within 90 px pauses it and takes 200 ms back every 100 ms (25 more per extra player); under 10 ms -> End: Pulse_Stack_Gauge
    //       + 10 while it is under 100 and a pulse_bottom_exp (scale 1.5, radius 300, warning 2000 ms; 1500 ms with a full gauge).
    //       Full -> Ready: scale 1.2, TARGET CASTING of the attack time -> Set (EndSphere_00.ani): a red CIRCLE 300 for 600 ms, frame 11
    //       @550 its spheres are thrown, frame 12 @600 destroyed.
    //   sphere (high_energy_pallet.obj 109121961, HEP_Max_Bounce 8, Warn_Time 1000): Throw -- Bounce_count + 1, 1000 ms up to a random
    //       map point at z 650; every throw has a 25 % chance to make it guardable for good (violet). At the top: Bounce_count > 8 -> the
    //       last fall (CIRCLE 400) ends in a pulse_bottom_exp (scale 1.2, radius 200, no warning) and the sphere ends; else Bounce_count + 1,
    //       1000 ms down to another random point under a CIRCLE 300 (violet / red) -> Impact: [DISTANCE] < 150 (Attack_Temp, bonus 100),
    //       then the next throw. So: four impacts and the final explosion, 10 s after the throw.
    //       A parry of a guardable impact: Pulse_Stack_Gauge + 5, parry count + 1, the sphere ends.
    //   pulse_bottom_exp (109127650, Normal_Damage bonus 105): gacha(red 70, violet 30) for its own warning; violet or a guardable
    //       sphere makes it parryable (gauge + 5, the explosion ends); [DISTANCE] < radius during frames 0-5 (240 ms).
    //   neutralize.act / groggy.act / stack_groggy.act: pulse bombs destroyed, spheres end (HEP_Remove), like the other structures.
    // Not built yet (marked, counted in EldirStructureSkips): the attack-drone summon (109121955 -> monster 109017237), the pulse
    //   bomb's hacking (KEY INPUT GAME while the gauge is 25 or more), the Start's boost-drone branch (see above).
    // Readings that are not certain: the cooltime also starts when the attack is chosen (the engine's ordinary rule; the source only
    //   shows [RESTART COOLTIME] at the Shot's end); Eldir's facing = towards the closest player when the attack starts (the source keeps
    //   the facing its move AI gave it); rr(0.3, 0.4) taken as whole percent 30..40; the Impact's hit happens on the landing tick
    //   (its frame-0 behaviour changes the action at once); a red-ring explosion made parryable by a guardable sphere is shown violet.
    public static class EldirPulseRules
    {
        public const int CastMs = 1500,
            StartMs = 2140,
            ShotMs = 1600,
            ShotCreateMs = 150,
            HookStartMs = 930,
            AirStartMs = 480,
            AirShotCreateMs = 100,
            AirShotEndMs = 600,
            HookEndMs = 880;
        public const float FlySpeed = 500f, NearPx = 300f, FrontPx = 125f, MapEndPx = 300f, HookHeight = 120f, AirHeight = 150f;
        public const int BombStartTicks = 40,
            BombSetMs = 5000,
            BombAttackMs = 4000,
            InstantMs = 100,
            SetThrowTicks = 33,
            SetEndTicks = 36,
            BombEndTicks = 38,
            ReadyLoopTicks = 40;
        public const float BombRadius = 90f, BombWarnSize = 180f, SetWarnSize = 300f;
        public const int DrainMs = 200, DrainExtraMs = 25, GaugeCancel = 10, GaugeParry = 5, GaugeFull = 100;
        public const int HepFlightTicks = 60, HepMaxBounce = 8, HepEndTicks = 43, HepGuardPercent = 25, ExpVioletPercent = 30;
        public const float HepRadius = 150f,
            HepFinalRadius = 200f,
            HepBonus = 100f,
            ExpBonus = 105f,
            CancelExpRadius = 300f,
            CancelExpWarn = 2f,
            CancelExpWarnFull = 1.5f,
            HepImpactActive = .12f,
            ExpActive = .24f,
            HepApexZ = 650f,
            HepOrbitZ = 80f;
    }

    public partial class RaidSimulation
    {
        public const string EldirBuClock = "EldirBuClock", EldirHepFall = "EldirHepFall", EldirPulseExp = "EldirPulseExp";
        // boss action of the running Build_Up: 1 Start, 2 Shot, 3 Hook_Air_Start, 4 Hook_Air_Move, 5 Hook_Air_Build_Up_Start,
        //  6 Hook_Air_Build_Up_Shot, 7 Hook_Air_End (0 = none). Checkpointed.
        public int EldirNormalAttack = -1, EldirBuPhase, EldirBuPhaseTick, EldirBuildOrder, EldirBuildCount, EldirBuFacing = 1;
        public Vector2 EldirBuDest;
        // QA only (default off): PROJECT_DAWN_QA_ELDIR_ATTACK=<attack id> on the process that runs the simulation (the local server) makes
        //  every think pick that attack instead of the rolled one. The two random numbers are still drawn, the cooltime rule is unchanged,
        //  and without the variable the selection is exactly Action.lua's.
        public static int EldirAttackQa = ReadEldirAttackQa();

        static int ReadEldirAttackQa()
        {
            try
            {
                int v;
                return int.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ELDIR_ATTACK"), out v) ? v : -1;
            }
            catch
            {
                return -1;
            }
        }

        bool EldirPulseKind(NabelObjectiveKind k) => k == NabelObjectiveKind.EldirPulseBomb || k == NabelObjectiveKind.EldirHep;

        // [IS INDEX] 109121974 109121962 109121957 109121955: build_up, pulse bomb, tower (attack-drone summons are not built)
        bool EldirBuildStructure(NabelObjective o) => EldirStructure(o) || o.Active && o.Kind == NabelObjectiveKind.EldirPulseBomb;

        bool EldirBuildStructureNear(Vector2 p, float px)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var s = EldirObjects[i];

                if (EldirBuildStructure(s) && EldirBuildRules.Dist(s.Position, p) < px)
                {
                    return true;
                }
            }

            return false;
        }

        void EldirBuSetPhase(int phase, float seconds)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == EldirBuClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            EldirBuPhase = phase;
            EldirBuPhaseTick = TickIndex;

            if (phase == 0)
            {
                return;
            }

            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, seconds, .02f, .02f, 0, EldirBuClock);
            clock.SourceAction = phase;
            clock.Facing = EldirBuFacing;
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;
        }

        void BeginEldirBuildUp()
        {
            EldirNormalAttack = 4;
            EldirNormalUntil = int.MaxValue;
            EldirNormalReady[1] = TickIndex + MsTicks(EldirNormalCooltimeMs[1]); // the cooltime starts with the attack (reading, see the header)
            var target = ClosestAlivePlayer();
            EldirBuFacing = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            int all = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (EldirBuildStructure(EldirObjects[i]))
                {
                    all++;
                }
            }

            EldirBuildOrder = all >= 3 ? 1 : !EldirBuildStructureNear(Boss.Position, EldirPulseRules.NearPx) ? 2 : 3;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirPulseRules.StartMs / 1000f;
            Boss.PatternName = "연구소장 엘디르 · 빌드 업 (녹색 원에 들어가 설치를 취소)";
            EldirBuSetPhase(1, (EldirBuildOrder == 1 ? EldirPulseRules.StartMs : EldirPulseRules.CastMs) / 1000f);
            Emit("EldirBuildUpAttack", Boss.Position, EldirBuildOrder, -1);
        }

        void EldirBuEnd(bool restartCooltime)
        {
            if (restartCooltime)
            {
                EldirNormalReady[1] = TickIndex + MsTicks(EldirNormalCooltimeMs[1]);
            }

            EldirBuSetPhase(0, 0);
            EldirNormalAttack = -1;
            EldirNormalUntil = TickIndex;
        }

        void UpdateEldirBuildUpAttack()
        {
            if (EldirNormalAttack != 4)
            {
                return;
            }

            if (!IsNabel
                || NabelStage != 1
                || NabelBossPhase != 1
                || Boss.Hp <= 0
                || Boss.StaggerTime > 0
                || NabelMechanicVulnerable
                || NabelMechanicKind >= 0
                || Mode != EncounterMode.Fighting)
            {
                EldirBuEnd(false);
                return;
            } // neutralize / a main / the phase's end cut it
            int age = TickIndex - EldirBuPhaseTick;

            switch (EldirBuPhase)
            {
                case 1:
                    if (age >= MsTicks(EldirPulseRules.CastMs) && EldirBuildOrder == 2)
                    {
                        EldirBuSetPhase(2, EldirPulseRules.ShotMs / 1000f);
                        return;
                    }
                    if (age >= MsTicks(EldirPulseRules.CastMs) && EldirBuildOrder == 3)
                    {
                        EldirBuSetPhase(3, EldirPulseRules.HookStartMs / 1000f);
                        return;
                    }
                    if (age >= MsTicks(EldirPulseRules.StartMs))
                    {
                        EldirBuEnd(false);
                    }

                    return;
                case 2:
                    if (age == MsTicks(EldirPulseRules.ShotCreateMs))
                    {
                        EldirBuShot(false);
                    }

                    if (age >= MsTicks(EldirPulseRules.ShotMs))
                    {
                        EldirBuEnd(true);
                    }

                    return;
                case 3:
                    if (age >= MsTicks(EldirPulseRules.HookStartMs))
                    {
                        EldirBuNewDest();
                        EldirBuSetPhase(4, 60f);
                    }
                    return;
                case 4:
                    {
                        var a = EldirPx(Boss.Position);
                        var b = EldirPx(EldirBuDest);
                        float dx = b.x - a.x,
                            dy = b.y - a.y,
                            len = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = EldirPulseRules.FlySpeed * FixedStep;

                        if (len > step)
                        {
                            Boss.Position = EldirMap(a.x + dx / len * step, a.y + dy / len * step);
                            return;
                        }

                        Boss.Position = EldirBuDest;

                        // Build_Check ([CHECK TIME EX] 300 [IMMEDIATE]): a structure within 300 px -> another point
                        if (EldirBuildStructureNear(Boss.Position, EldirPulseRules.NearPx))
                        {
                            EldirBuNewDest();
                            return;
                        }

                        var px = EldirPx(Boss.Position); // 1_Hook_Air_Build_Up_Start frame 0: [IS END MAP RANGE] 300 -> [SET DIRECTION] TO MAP XPOS mapCenterX()
                        if (px.x - EldirRoomMinX < EldirPulseRules.MapEndPx)
                        {
                            EldirBuFacing = 1;
                        }
                        else if (EldirRoomMaxX - px.x < EldirPulseRules.MapEndPx)
                        {
                            EldirBuFacing = -1;
                        }

                        EldirBuSetPhase(5, EldirPulseRules.AirStartMs / 1000f);
                        return;
                    }
                case 5:
                    if (age >= MsTicks(EldirPulseRules.AirStartMs))
                    {
                        EldirBuSetPhase(6, EldirPulseRules.AirShotEndMs / 1000f);
                    }

                    return;
                case 6:
                    if (age == MsTicks(EldirPulseRules.AirShotCreateMs))
                    {
                        EldirBuShot(true);
                    }

                    if (age >= MsTicks(EldirPulseRules.AirShotEndMs))
                    {
                        EldirNormalReady[1] = TickIndex + MsTicks(EldirNormalCooltimeMs[1]);
                        EldirBuSetPhase(7, EldirPulseRules.HookEndMs / 1000f);
                    }
                    return;
                case 7:
                    if (age >= MsTicks(EldirPulseRules.HookEndMs))
                    {
                        EldirBuEnd(false);
                    }

                    return;
            }
        }

        void EldirBuNewDest()
        {
            EldirBuDest = EldirMap(EldirRrF((int)EldirRoomMinX, (int)EldirRoomMaxX), EldirRrF((int)EldirRoomMinY, (int)EldirRoomMaxY));
        }

        // frame 1 of the two Shot actions; kinds: 0 pulse bomb, 1 build_up, 2 attack-drone summon
        void EldirBuShot(bool air)
        {
            var b = EldirPx(Boss.Position);
            var at = EldirMap(
                Mathf.Clamp(b.x + EldirPulseRules.FrontPx * EldirBuFacing, EldirRoomMinX, EldirRoomMaxX),
                Mathf.Clamp(b.y, EldirRoomMinY, EldirRoomMaxY)); // [POS] 125 0, [MOVABLE POS ONLY]
            bool third = EldirBuildCount >= 3;
            int kind, ms, attackMs = EldirPulseRules.BombAttackMs;

            if (third)
            {
                EldirBuildCount = 0;
                int pick = (int)(NextRandom() % 3u);
                ms = EldirPulseRules.InstantMs;

                if (air)
                {
                    kind = pick == 0 ? 1 : pick == 1 ? 0 : 2;

                    if (kind == 0)
                    {
                        attackMs = 0;
                    }
                } // rs(3,4,5): build_up 100, pulse bomb 100 / 0, attack drone 100
                else
                {
                    kind = pick == 0 ? 2 : pick == 1 ? 1 : 0;

                    if (kind == 2)
                    {
                        ms = 7000;
                    }
                }       // rs(2,3,4): attack drone 7000, build_up 100, pulse bomb 100
            }
            else
            {
                EldirBuildCount++;

                if (air)
                {
                    kind = (int)(NextRandom() % 3u);
                    ms = kind == 0 ? EldirPulseRules.BombSetMs : kind == 1 ? EldirBuildRules.BuildUpMs : 7000;
                } // rs(0,1,2)
                else
                {
                    kind = 0;
                    ms = EldirPulseRules.BombSetMs;
                }
            }

            if (kind == 0)
            {
                EldirSpawnBomb(at, ms, attackMs);
            }
            else if (kind == 1)
            {
                int type = EldirRrF(0, 2);
                var bu = EldirSpawn(NabelObjectiveKind.EldirBuildUp, at, -1);
                bu.Required = ms;
                bu.Variant = type;
                bu.Progress = 0;
                bu.State = 0;
                Emit("EldirBuildUp", bu.Position, type, -1);
            }
            else
            {
                EldirStructureSkips++;
                Emit("EldirStructurePending", at, 5, -1);
            } // attack-drone summon: not built yet
            Emit("EldirBuildUpShot", at, kind * 10 + (third ? 1 : 0), -1);
        }

        NabelObjective EldirSpawnBomb(Vector2 at, int setMs, int attackMs)
        {
            var b = EldirSpawn(NabelObjectiveKind.EldirPulseBomb, at, -1);
            b.Required = Math.Max(0, Math.Min(setMs, 10000));
            b.Variant = attackMs;
            b.Progress = 0;
            b.State = 0;

            for (int i = 0; i < 3; i++)
            {
                var h = EldirSpawn(NabelObjectiveKind.EldirHep, at, b.Id);
                h.Direction = i;
                h.State = 0;
                h.Progress = 0;
                h.Counter = 0;
                h.Variant = 0;
            }

            Emit("EldirPulseBomb", at, setMs, -1);
            return b;
        }

        int EldirBombPlayers(NabelObjective b)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0
                    && !p.Departed
                    && p.RoomId == BossRoom
                    && EldirBuildRules.Dist(p.Position, b.Position) <= EldirPulseRules.BombRadius)
                {
                    n++;
                }
            }

            return n;
        }

        // pulse bomb states: 0 Start, 1 Basic (Progress / Required ms), 2 Ready (Variant = attack time ms), 3 Set, 4 End (cancelled)
        void UpdateEldirPulseBomb(NabelObjective b)
        {
            int age = EldirAge(b);

            switch (b.State)
            {
                case 0:
                    if (age >= EldirPulseRules.BombStartTicks)
                    {
                        EldirState(b, 1);
                        b.Progress = b.Required * EldirRrF(30, 40) / 100;
                    }
                    return;
                case 1:
                    {
                        if (age % 6 != 0)
                        {
                            return; // the source steps every 100 ms
                        }

                        int n = EldirBombPlayers(b);

                        if (n > 0)
                        {
                            b.Progress -= EldirPulseRules.DrainMs + EldirPulseRules.DrainExtraMs * (Math.Min(n, 5) - 1);

                            if (b.Progress < 10)
                            { // Pulse_Bomb_End
                                EldirState(b, 4);
                                bool full = EldirDataGauge >= EldirPulseRules.GaugeFull;

                                if (!full)
                                {
                                    EldirDataGauge += RaidSingle
                                        ? EldirBuildRules.SingleGaugeCancel
                                        : EldirPulseRules.GaugeCancel; // pulse_bomb_end: Single + 40
                                }

                                EldirPulseExpZone(
                                    b.Position,
                                    EldirPulseRules.CancelExpRadius,
                                    full ? EldirPulseRules.CancelExpWarnFull : EldirPulseRules.CancelExpWarn,
                                    false,
                                    b.Id);
                                EldirEndHeps(b.Id);
                                Emit("EldirPulseBombCancel", b.Position, EldirDataGauge, -1);
                            }

                            return;
                        }

                        if (age > 0)
                        {
                            b.Progress += 100;
                        }

                        if (b.Progress >= b.Required)
                        {
                            EldirState(b, 2);

                            for (int i = 0; i < EldirObjects.Count; i++)
                            {
                                var h = EldirObjects[i];

                                if (h.Active && h.Kind == NabelObjectiveKind.EldirHep && h.OwnerId == b.Id && h.State == 0)
                                {
                                    h.Progress = 1;
                                    h.StateStartTick = TickIndex;
                                }
                            } // Hep_Loop -> Hep_Ready
                            Emit("EldirPulseBombReady", b.Position, b.Variant, -1);
                        }

                        return;
                    }
                case 2:
                    if (age >= MsTicks(b.Variant))
                    {
                        EldirState(b, 3); // (hacking while Ready is not built yet)
                    }

                    return;
                case 3:
                    if (age == EldirPulseRules.SetThrowTicks)
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var h = EldirObjects[i];

                            if (h.Active && h.Kind == NabelObjectiveKind.EldirHep && h.OwnerId == b.Id && h.State == 0)
                            {
                                EldirHepThrow(h);
                            }
                        }
                    }

                    if (age >= EldirPulseRules.SetEndTicks)
                    {
                        b.Active = false;
                    }

                    return;
                case 4:
                    if (age >= EldirPulseRules.BombEndTicks)
                    {
                        b.Active = false;
                    }

                    return;
            }
        }

        void EldirEndHeps(int bombId)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var h = EldirObjects[i];

                if (h.Active && h.Kind == NabelObjectiveKind.EldirHep && h.OwnerId == bombId)
                {
                    EldirHepEnd(h);
                }
            }
        }

        void EldirHepEnd(NabelObjective h)
        {
            if (h.State == 3)
            {
                return;
            }

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == EldirHepFall && Zones[i].SourceAction == h.Id)
                {
                    RemoveZone(Zones[i]);
                }
            }

            EldirState(h, 3);
        }

        static Vector2 EldirLerp(Vector2 a, Vector2 b, float t) => new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);

        Vector2 EldirRandomMapPoint() => EldirMap(
            EldirRrF((int)EldirRoomMinX, (int)EldirRoomMaxX),
            EldirRrF((int)EldirRoomMinY, (int)EldirRoomMaxY));

        // Hep_Throw: Bounce_Up (a random point, Bounce_count + 1), gacha(guard 25 %)
        void EldirHepThrow(NabelObjective h)
        {
            h.Anchor = h.Position;
            h.Destination = EldirRandomMapPoint();
            h.Counter++;

            if (NextRandom() % 100u < EldirPulseRules.HepGuardPercent)
            {
                h.Variant = 1;
            }

            h.OwnerId = -1;
            h.Progress = 0;
            EldirState(h, 1);
        }

        // sphere states: 0 with its bomb (Progress 1 = the bomb is Ready), 1 rising, 2 falling (Progress 2 = the last fall), 3 End
        void UpdateEldirHep(NabelObjective h)
        {
            int age = EldirAge(h);

            switch (h.State)
            {
                case 0:
                    {
                        NabelObjective bomb = null;

                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var b = EldirObjects[i];

                            if (b.Active && b.Id == h.OwnerId && b.Kind == NabelObjectiveKind.EldirPulseBomb)
                            {
                                bomb = b;
                                break;
                            }
                        }

                        if (bomb == null || bomb.State == 4)
                        {
                            EldirHepEnd(h);
                            return;
                        } // Hep_Create / Hep_Ready: no move parent -> End
                        h.Position = bomb.Position;
                        return;
                    }
                case 1:
                    if (age < EldirPulseRules.HepFlightTicks)
                    {
                        h.Position = EldirLerp(h.Anchor, h.Destination, age / (float)EldirPulseRules.HepFlightTicks);
                        return;
                    }
                    {
                        h.Position = h.Destination;
                        h.Anchor = h.Destination;
                        bool last = h.Counter > EldirPulseRules.HepMaxBounce; // trigger 1 at the top
                        h.Destination = EldirRandomMapPoint();
                        h.Counter++; // Bounce_Down
                        EldirState(h, 2);

                        if (last)
                        {
                            h.Progress = 2;
                            EldirPulseExpZone(
                                h.Destination,
                                EldirPulseRules.HepFinalRadius,
                                EldirPulseRules.HepFlightTicks * FixedStep,
                                h.Variant > 0,
                                h.Id);
                        }
                        else
                        {
                            h.Progress = 0;
                            float end = 0;
                            var z = Ellipse(
                                h.Destination,
                                new Vector2(
                                    EldirPulseRules.HepRadius / EldirPxX,
                                    EldirPulseRules.HepRadius * EldirBuildRules.Depth / EldirPxY),
                                EldirPulseRules.HepFlightTicks * FixedStep,
                                EldirPulseRules.HepImpactActive,
                                .6f,
                                Bonus(EldirPulseRules.HepBonus),
                                EldirHepFall); // recovery = the bounce effect's length
                            z.SourceAction = h.Id;
                            z.GuardCue = h.Variant > 0 ? 2 : 0;
                            z.Offset = h.Anchor;
                            AddEnemy(z, 0, ref end);
                            z.RoomId = BossRoom;
                        }
                    }
                    return;
                case 2:
                    if (age < EldirPulseRules.HepFlightTicks)
                    {
                        h.Position = EldirLerp(h.Anchor, h.Destination, age / (float)EldirPulseRules.HepFlightTicks);
                        return;
                    }
                    h.Position = h.Destination;
                    if (h.Progress == 2)
                    {
                        EldirState(h, 3);
                        return;
                    } // behaviour 7: the pulse_bottom_exp (already placed with the fall) and Hep_End
                    Emit("EldirHepImpact", h.Position, h.Counter, -1);
                    EldirHepThrow(h);
                    return;
                case 3:
                    if (age >= EldirPulseRules.HepEndTicks)
                    {
                        h.Active = false;
                    }

                    return;
            }
        }

        // pulse_bottom_exp: its own gacha(red 70, violet 30); parryable when violet or made by a guardable sphere
        AttackZone EldirPulseExpZone(Vector2 at, float radiusPx, float warn, bool guard, int id)
        {
            bool violet = NextRandom() % 100u >= 100 - EldirPulseRules.ExpVioletPercent;
            float end = 0;
            var z = Ellipse(
                at,
                new Vector2(radiusPx / EldirPxX, radiusPx * EldirBuildRules.Depth / EldirPxY),
                warn,
                EldirPulseRules.ExpActive,
                .76f,
                Bonus(EldirPulseRules.ExpBonus),
                EldirPulseExp);
            z.SourceAction = id;
            z.GuardCue = guard || violet ? 2 : 0;
            AddEnemy(z, 0, ref end);
            z.RoomId = BossRoom;
            return z;
        }

        // [ON CHARACTER PARRYING SUCCESS] of Hep_Impact / Exp_Bottom (called from DamagePlayer's parry branch)
        void EldirPulseParried(AttackZone z)
        {
            if (z.GuardCue <= 0)
            {
                return;
            }

            EldirDataGauge += EldirPulseRules.GaugeParry;
            z.ActiveTime = Math.Max(0, z.Age - z.Telegraph); // the sphere / the explosion ends: nobody else is hit
            if (z.Tag == EldirHepFall)
            {
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var h = EldirObjects[i];

                    if (h.Active && h.Kind == NabelObjectiveKind.EldirHep && h.Id == z.SourceAction && h.State != 3)
                    {
                        h.Position = z.Center;
                        EldirState(h, 3);
                    }
                }
            }

            Emit("EldirPulseParry", z.Center, EldirDataGauge, -1);
        }

        // neutralize.act / groggy.act / stack_groggy.act: PulseBomb_Remove ([DESTROY]), HEP_Remove (Hep_End)
        void EldirRemovePulse()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.EldirPulseBomb)
                {
                    o.Active = false;
                }
                else if (o.Kind == NabelObjectiveKind.EldirHep)
                {
                    EldirHepEnd(o);
                }
            }
        }
    }
}
