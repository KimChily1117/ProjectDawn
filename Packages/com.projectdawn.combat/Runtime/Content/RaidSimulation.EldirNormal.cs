#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v183 (user 2026-11-14: original pattern / AI audit, "전부 해제"): Eldir phase 1 chooses its NORMAL attacks by the source rule, and the
    // first of them (the Missile group) is built. Research/RAID-AI-ANALYSIS-20261114.md section 1-2.
    //
    // Selection -- engravedeldirh.mob: [ai pattern ex] [all difficulty] ... Ai/Action.lua Action, [think term] 500, [cooltime] /
    // [init cooltime]; ai/action.lua (copy: Research/raid-ai-20261114/eldirh/action.lua):
    //   every 500 ms, while a target is in the attack area (3000, 3000, 1000, 1000):  bundle = math.random(0, 4), then 50 % each of
    //     0: 4 Build_Up | 0 Missile     1: 8 D_L | 13 D_L     2: 14 D_M | 17 D_M     3: 19 D_A | 20 D_A     4: 24 Pop_Up | 4 Build_Up
    //   an attack that is on cooltime is NOT replaced: that think does nothing.
    //   cooltime (ms): 0 12000, 4 5000, 8 15000, 13 17000, 14 20000, 17 20000, 19 19000, 20 25000, 24 22000 (init cooltime the same).
    // Until v182 two patterns that do not exist in the source ("구체 분해", "교차 절단") filled the time between the mains; they no longer run
    // in Eldir phase 1. Attacks that are not built yet (everything but 0) are picked like in the source and then skipped (counted in
    // EldirNormalUnbuilt) -- so the boss is idle more often than the original until they are built.
    //
    // ATTACK 0..3 Missile -- action/attack_0_missile_0 .. _3.act, passiveobject/target_set, passiveobject/missile_attack
    // (dumps: Research/eldir-ai-20261111/eldir-actions-dump.txt / eldir-objects-dump.txt). Times from the start (ms):
    //   _0  Normal_Casting_0.ani; [SET DIRECTION] TO TARGET. CHECK TIME EX 120 x 6: a random player is looked at and a target_set marker
    //       is created on a ring around Eldir (radius 150, y rate 0.29, angle 90 + 30 n). f10 @1200 -> _1.
    //   _1  Attack_Scanner_0.ani: every marker (n = 1..6) at 80 n ms locks a random player's position and launches a regular missile,
    //       80 ms later the marker jumps onto that position. Missile: Start_0 720 ms, 1000 ms wait, then a red circle (SIZE 200) for
    //       1000 ms while it flies (target +- 50 px), floor explosion: [DISTANCE] < 100 during its frames 0-9 (400 ms).
    //       The missile carries a violet marker and reacts to a parry ([ON CHARACTER PARRYING SUCCESS] -> destroyed): GuardCue 2.
    //       f7 @1450 -> _2 (2650).
    //   _2  UpAttack_Scanner_0.ani: f4 / f5 / f6 @600 / 900 / 1500 one cluster missile each for party seats 4 / 3 / 2 ([PARTY TARGET]
    //       INDEX n [CHECK NEXT]); 270 ms later it locks that player's position, rises 300-400 px at 400 px/s and bursts into four
    //       missiles ([CREATE PASSIVEOBJECT CIRCLE] 4): each 130 ms later a red circle for 1000 ms at the position +- 200 px.
    //       f11 @2540 -> _3 (5190).
    //   _3  UpAttack_Scanner_0.ani: f3 @450 .. f7 @1650 a vertical missile every 100 ms; 270 ms later each picks a random point of the
    //       map (x 0..1570, y 200..480): red circle 1000 ms, explosion. f11 @2540 [RESTART COOLTIME] 0; the action ends at 2690 (7880).
    //   Damage: attackinfo [damage bonus new] 100 for every explosion.
    // Readings that are not certain (marked in the report): the party seat numbers 4 / 3 / 2 are taken as seats 4, 3, 2 counted from 1;
    //   getRotatePos's angle direction; the last vertical missile at exactly f7 is not fired (12 missiles: 450 .. 1550);
    //   Start_0's two frame-1 triggers -- the cluster's child missiles change their action in the first one, so the second
    //   (guard marker) is taken as not running for them (red, not parried); "target" of [SET DIRECTION] TO TARGET = the closest player.
    public partial class RaidSimulation
    {
        public const string EldirMsClock = "EldirMsClock",
            EldirMsTarget = "EldirMsTarget",
            EldirMsRegular = "EldirMsRegular",
            EldirMsCluster = "EldirMsCluster",
            EldirMsVertical = "EldirMsVertical";
        public const int EldirThinkTicks = 30;
        public const float EldirMsAct1 = 1.2f,
            EldirMsAct2 = 2.65f,
            EldirMsAct3 = 5.19f,
            EldirMsSeconds = 7.88f,
            EldirMsCooltimeAt = 7.73f,
            EldirMsExplosionRadius = 100f,
            EldirMsBonus = 100f;
        public static readonly int[] EldirNormalBundles = { 4, 0, 8, 13, 14, 17, 19, 20, 24, 4 };
        public static readonly int[] EldirNormalIds = { 0, 4, 8, 13, 14, 17, 19, 20, 24 };
        public static readonly int[] EldirNormalCooltimeMs = { 12000, 5000, 15000, 17000, 20000, 20000, 19000, 25000, 22000 };
        // state (checkpointed): ready tick of each attack of EldirNormalIds, the running attack's end tick, picks of attacks that are not built
        public int[] EldirNormalReady = new int[9];
        public int EldirNormalUntil, EldirNormalUnbuilt;
        public bool EldirNormalRunning => TickIndex < EldirNormalUntil;

        static int MsTicks(int ms) => (int)Math.Round(ms * 60 / 1000.0);
        // v184 measurement (checkpointed): thinks that ran, thinks whose pick was on cooltime, starts per attack of EldirNormalIds
        public int EldirNormalThinks, EldirNormalCooltimeWaits;
        public int[] EldirNormalStarts = new int[9];

        void ResetEldirNormal()
        {
            EldirNormalReady = new int[9];
            EldirNormalStarts = new int[9];
            EldirNormalUntil = 0;
            EldirNormalUnbuilt = 0;
            EldirNormalThinks = EldirNormalCooltimeWaits = 0;
            EldirNormalAttack = -1;
            EldirBuPhase = EldirBuPhaseTick = EldirBuildOrder = EldirBuildCount = 0;
            EldirBuFacing = 1;
            EldirBuDest = default(Vector2);
            EldirPuPhase = EldirPuPhaseTick = EldirPuType = EldirPatternOrder = 0;
            EldirPuFacing = 1;
            EldirPuDest = default(Vector2);
            EldirRemovePop();
            EldirDlPhase = EldirDlPhaseTick = EldirDlSignalUntil = 0;
            EldirDlFacing = 1;
            EldirDlDest = default(Vector2);
            EldirRemoveLaserDrones();
            EldirSpStartTick = EldirSpType = 0;
            EldirSpBranch = 1;
            EldirSpX = EldirSpY = 0;
            EldirDmPhase = EldirDmPhaseTick = 0;
            EldirDmFacing = 1;
            EldirDmDest = default(Vector2);
            EldirRemoveMissileObjects();
            EldirDaPhase = EldirDaPhaseTick = EldirDaLoopTick = EldirDaNext = EldirDaCount = 0;
            EldirDaFacing = 1;
            EldirDaDest = EldirDaCentre = default(Vector2);
            EldirRemoveArcObjects();
        }

        void ArmEldirNormal()
        {
            for (int i = 0; i < EldirNormalReady.Length; i++)
            {
                EldirNormalReady[i] = TickIndex + MsTicks(EldirNormalCooltimeMs[i]);
            }
        } // [init cooltime]
          // Action.lua, called from UpdateEldirAi while Eldir is idle
        void ThinkEldirNormal()
        {
            if (TickIndex % EldirThinkTicks != 0)
            {
                return;
            }

            if (!Players.Any(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom))
            {
                return; // Patrol:isTargetAttackArea(3000, 3000, 1000, 1000): the whole room
            }

            int bundle = (int)(NextRandom() % 5u);
            bool first = NextRandom() % 2u == 0; // math.random(0, 4), getrandomIsPercent(50)
            int attack = EldirNormalBundles[bundle * 2 + (first ? 0 : 1)];

            if (EldirAttackQa >= 0 && Array.IndexOf(EldirNormalIds, EldirAttackQa) >= 0)
            {
                attack = EldirAttackQa; // QA only (PROJECT_DAWN_QA_ELDIR_ATTACK), default off
            }

            int slot = Array.IndexOf(EldirNormalIds, attack);
            EldirNormalThinks++;

            if (TickIndex < EldirNormalReady[slot])
            {
                EldirNormalCooltimeWaits++;
                return;
            } // isSkillCooltime: no other attack is tried
            EldirNormalStarts[slot]++;

            if (attack == 0)
            {
                EldirNormalAttack = 0;
                EldirNormalUntil = TickIndex + (int)Math.Ceiling(BeginEldirMissile() * 60f);
            }
            else if (attack == 4)
            {
                BeginEldirBuildUp();
            }
            else if (attack == 24)
            {
                BeginEldirPopUp(); // v185 RaidSimulation.EldirPopUp.cs
            }
            else if (attack == 8)
            {
                BeginEldirDroneLaser(); // v186 RaidSimulation.EldirDroneLaser.cs
            }
            else if (attack == 13)
            {
                BeginEldirDroneSpray(); // v188 RaidSimulation.EldirDroneSpray.cs
            }
            else if (attack == 14)
            {
                BeginEldirDroneMissile(); // v190 RaidSimulation.EldirDroneMissile.cs
            }
            else if (attack == 17)
            {
                BeginEldirCrossMissile(); // v190
            }
            else if (attack == 19)
            {
                BeginEldirLargeArc(); // v192 RaidSimulation.EldirDroneArc.cs
            }
            else if (attack == 20)
            {
                BeginEldirArcRing(); // v192
            }
            else
            {
                EldirNormalUnbuilt++;
                Emit("EldirNormalUnbuilt", Boss.Position, attack, -1);
            }
        }

        AttackZone EldirExplosion(Vector2 px, float delay, string tag, int id, ref float end)
        {
            px = new Vector2(
                Mathf.Clamp(px.x, EldirRoomMinX, EldirRoomMaxX),
                Mathf.Clamp(px.y, EldirRoomMinY, EldirRoomMaxY)); // [FIND MOVABLE POS]
            var z = Ellipse(
                EldirMap(px.x, px.y),
                new Vector2(EldirMsExplosionRadius / EldirPxX, EldirMsExplosionRadius * EldirBuildRules.Depth / EldirPxY),
                1f,
                .4f,
                .6f,
                Bonus(EldirMsBonus),
                tag);
            z.SourceAction = id;
            AddEnemy(z, delay, ref end);
            z.RoomId = BossRoom;
            return z;
        }

        PlayerState EldirRandomPlayer()
        {
            var alive = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom).OrderBy(p => p.Id).ToArray();
            return alive.Length == 0 ? null : alive[(int)(NextRandom() % (uint)alive.Length)];
        }

        float BeginEldirMissile()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = EldirMsSeconds;
            Boss.PatternName = "연구소장 엘디르 · 미사일 (붉은 원 회피, 보라색 표식 미사일은 가드)";
            var target = ClosestAlivePlayer();
            int dir = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            var clock = Circle(new Vector2(100, 100), 0, EldirMsSeconds, .02f, .02f, 0, EldirMsClock);
            clock.Facing = dir;
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;
            Emit("EldirMissile", Boss.Position, 0, -1);
            return EldirMsSeconds;
        }

        void UpdateEldirMissile()
        {
            if (!IsNabel || NabelStage != 1 || NabelBossPhase != 1)
            {
                return;
            }

            AttackZone clock = null;

            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i].Tag == EldirMsClock && Zones[i].Age < Zones[i].Telegraph)
                {
                    clock = Zones[i];
                    break;
                }
            }

            if (clock == null)
            {
                if (EldirNormalAttack == 0 && EldirNormalRunning && !Zones.Any(z => z.Tag == EldirMsClock))
                {
                    EldirNormalUntil = TickIndex;
                }

                return;
            } // cut by a neutralize / a main: the action is over
            float age = clock.Age, prev = age - FixedStep, end = 0;
            var boss = EldirPx(Boss.Position);

            // _0: six markers, 120 ms apart
            for (int n = 1; n <= 6; n++)
            {
                float t = .12f * n;

                if (!(prev < t && age >= t))
                {
                    continue;
                }

                var look = EldirRandomPlayer();

                if (look != null)
                {
                    clock.Facing = look.Position.x < Boss.Position.x ? -1 : 1;
                }

                double a = (90 + 30 * n) * Math.PI / 180;
                float r = 150f * -clock.Facing;
                var at = new Vector2(
                    boss.x + (float)Math.Cos(a) * r,
                    boss.y - (float)Math.Sin(a) * r * .29f);
                var mark = Circle(EldirMap(at.x, at.y), 30f / EldirPxX, (EldirMsAct1 - t) + 2.5f, .02f, .02f, 0, EldirMsTarget);
                mark.SourceAction = n;
                AddEnemy(mark, 0, ref end);
                mark.RoomId = BossRoom;
            }

            // _1: each marker locks a random player and launches its missile; 80 ms later the marker jumps there
            for (int n = 1; n <= 6; n++)
            {
                float t = EldirMsAct1 + .08f * n;

                if (prev < t && age >= t)
                {
                    var who = EldirRandomPlayer();

                    if (who == null)
                    {
                        continue;
                    }

                    var p = EldirPx(who.Position);
                    var mark = Zones.FirstOrDefault(z => z.Tag == EldirMsTarget && z.SourceAction == n);
                    var jitter = new Vector2((int)(NextRandom() % 101u) - 50, (int)(NextRandom() % 101u) - 50);
                    var hit = EldirExplosion(p + jitter, .72f + 1f, EldirMsRegular, n, ref end);
                    hit.GuardCue = 2;
                    hit.TargetId = who.Id;
                    hit.Offset = mark != null ? mark.Center : Boss.Position; // launch point (the marker), for the flight on the client
                    if (mark != null)
                    {
                        mark.Offset = who.Position; // where it jumps to at the next frame
                    }
                }

                if (prev < t + .08f && age >= t + .08f)
                {
                    var mark = Zones.FirstOrDefault(z => z.Tag == EldirMsTarget && z.SourceAction == n);

                    if (mark != null && mark.TargetId != -2)
                    {
                        mark.Center = mark.Offset;
                        mark.TargetId = -2;
                    }
                }
            }

            // _2: three cluster missiles for seats 4 / 3 / 2
            for (int j = 0; j < 3; j++)
            {
                float t = EldirMsAct2 + new[] { .6f, .9f, 1.5f }[j] + .27f;

                if (!(prev < t && age >= t))
                {
                    continue;
                }

                int seat = 3 - j;
                PlayerState who = null;

                for (int k = 0; k < Players.Count && who == null; k++)
                {
                    var c = Players[(seat + k) % Players.Count];

                    if (c.Hp > 0 && !c.Departed && c.RoomId == BossRoom)
                    {
                        who = c;
                    }
                } // [CHECK NEXT]
                if (who == null)
                {
                    continue;
                }

                var p = EldirPx(who.Position);
                float rise = (300 + (int)(NextRandom() % 101u)) / 400f;

                for (int s = 0; s < 4; s++)
                {
                    var jitter = new Vector2((int)(NextRandom() % 401u) - 200, (int)(NextRandom() % 401u) - 200);
                    var hit = EldirExplosion(p + jitter, rise + .13f, EldirMsCluster, j * 4 + s, ref end);
                    hit.Offset = Boss.Position;
                }
            }

            // _3: vertical missiles on random points of the map
            for (int i = 0; i < 12; i++)
            {
                float t = EldirMsAct3 + .45f + .1f * i + .27f;

                if (!(prev < t && age >= t))
                {
                    continue;
                }

                var p = new Vector2(
                    EldirRoomMinX + NextRandom() % (uint)(EldirRoomMaxX - EldirRoomMinX + 1),
                    EldirRoomMinY + NextRandom() % (uint)(EldirRoomMaxY - EldirRoomMinY + 1));
                var hit = EldirExplosion(p, 0, EldirMsVertical, i, ref end);
                hit.Offset = Boss.Position;
            }

            // f11 of _3: [RESTART COOLTIME] 0
            if (prev < EldirMsCooltimeAt && age >= EldirMsCooltimeAt)
            {
                EldirNormalReady[0] = TickIndex + MsTicks(EldirNormalCooltimeMs[0]);
            }
        }
    }
}
