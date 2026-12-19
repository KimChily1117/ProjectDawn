#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-20 round 10: 광룡 히스마 (Hismar, 109014477) -- minimal original version, the scope of Skasa (user decisions 2026-11-20:
    //  body ANIs + SwingTail + Chomping 1st hit; Research/BAKAL-SKASA-IMPL-20261120.md "10라운드"). The shared frame is RaidSimulation.Dragons.cs.
    //  * hismar.mob: [think term] 600; [attack action] index 3 = SwingTailReady.act, 5 = ChompingFirst.act; [cooltime] 15000 / 20000 ms,
    //    [init cooltime] 0 / 10000 ms; [hitstun resistance] 100; [neutralize action] Neutralize.act (Groggy.ani, APPENDAGE 20000 ms -30 %).
    //  * hismar.ai pattern Action: target in area 400 50 70 70 -> random 70 (random 70 -> attack 0 SlashReady (not built -> -1) / else
    //    random 30 -> attack 3 SwingTail, else attack 5 Chomping) / else attacks 2 4 7 9 10..13 (not built -> -1); else target in area
    //    50 400 70 70 -> random 70 (random 50 -> attack 3, else attack 6 WhipTail (not built)) / else not built; else not built.
    //    A skill in cooltime returns -1 (nothing). DestinationSelect 4 / MoveMethod 0: meaning 미확인 -> stands between attacks (Skasa rule).
    //  * proc.act trigger 5: [WHICH] [TARGET] [IS FRONTPOS] -> SET CUSTOM ACTION 54 (Rotate.act), the trigger off for 8000 ms (trigger 6
    //    CHECK TIME 8000). Read here as "the target is not in front" (the engine meaning of IS FRONTPOS is 미확인; the other reading would
    //    turn away from the target). rotate.ani frame 3 (390 ms): SET DIRECTION REVERSE + SET STAND ACTION.
    //  * SwingTailReady.act: frame 0 SIMPLE WARNING size 1200 at the body, 1500 ms (+100) + WarningYellow/WarningCircleThin1000_00.ani
    //    (BOTTOM) + NOTICE notice.ani; frame 4 (700 ms) SET CUSTOM ACTION 22 = SwingTail.act.
    //  * SwingTail.act + SwingTail.ani (1720 ms): [ATTACK BOX]es frames 4..5 (1060..1240 ms), four boxes around the body
    //    (Default.atk SwingTail bonus 80, z 0..30); frame 12 (1640 ms): swingTailCount <= 1 and randomRange(0, 100) >= 50 -> SET CUSTOM ACTION
    //    23 = SwingTailReadySecond.act (frame 4 at 660 ms: SET DIRECTION REVERSE + SwingTail again), else SET DIRECTION REVERSE + stand.
    //    Not applied: frame 3's hismarswingtail_area.obj (a revolving gaugeplusarea spawner = the 광폭 "berserk dragon" gauge, not built) and
    //    frame 4's phase-2 objects.
    //  * ChompingFirst.act + ChompingFirst.ani (2040 ms): frame 2 (280 ms) hismargroundexplosionsmall.obj (109087026) at (400, 1);
    //    frame 8 (1400..1460 ms) body [ATTACK BOX] 340 -40 0 156 60 200 (Default.atk Chomping: bonus 0, down + push 500).
    //    hismargroundexplosionsmallwarning.act: SIMPLE WARNING 600 / 1000 ms + WarningCircleThinFirst_00.ani; CHECK TIME 1120: Hismar's
    //    current action is ChompingFirst (index 10005) -> HismarGroundExplosionSmall.act, else destroyed. The crash (SmallGroundCrash_00.ani
    //    2240 ms): trigger 5 on at frame 0, off at frame 2 (160 ms), CHECK TIME 50, players with distance(x, y * 3.3) <= 300 and z <= 30 not
    //    yet hit (HismarChompingSmall.atk bonus 40). Not applied: its 109109449 rpm-area objects (the berserk gauge again).
    //    PROJECT RULE (user 2026-11-20 "Chomping 1st hit"): the chain stops at frame 10 (1960 ms) where the original goes on to
    //    ChompingSecond.act.
    //  * incomming.act (Incomming.ani, frame 30 = 6040 ms stand), last.act (Last.ani 3520 ms).
    public static class HismarRules
    {
        public const int ThinkMs = 600, Cool0Ms = 15000, Cool1Ms = 20000, InitCool0Ms = 0, InitCool1Ms = 10000;
        public const float AFront = 400, ABack = 50, AUp = 70, ADown = 70, BFront = 50, BBack = 400, BUp = 70, BDown = 70;
        public const int TurnFlipMs = 390, TurnLockMs = 8000;
        public const int ReadyToSwingMs = 700, Ready2ToSwingMs = 660, SwingHit0 = 1060, SwingHit1 = 1240, SwingDecideMs = 1640;
        public static readonly short[] SwingBoxes =
        {
            -190,
            -160,
            0,
            380,
            320,
            30,
            -590,
            -60,
            0,
            1180,
            120,
            30,
            -460,
            -100,
            0,
            920,
            200,
            30,
            -325,
            -130,
            0,
            650,
            260,
            30
        };
        public const float SwingBonus = 80f, ChompBonus = 0f;
        public const int ChompObjMs = 280, ChompBox0 = 1400, ChompBox1 = 1460, ChompEndMs = 1960;
        public static readonly short[] ChompBox = { 340, -40, 0, 156, 60, 200 };
        public const float CrashX = 400f, CrashY = 1f, CrashRange = 300f, CrashYScale = 3.3f, CrashZ = 30f, CrashBonus = 40f;
        public const int CrashWarnMs = 1120,
            CrashLifeMs = 2240,
            CrashCheckMs = 50,
            CrashHitEndMs = 160,
            WarnSize = 600,
            WarnMs = 1000,
            SwingWarnSize = 1200,
            SwingWarnMs = 1500;
    }

    public partial class RaidSimulation
    {
        public const string HismarHitSwing = "HismarSwingHit", HismarHitChomp = "HismarChompHit", HismarHitCrash = "HismarCrashHit";

        public static bool HismarObjectKind(NabelObjectiveKind k) => k == NabelObjectiveKind.HismarCrash
            || HismarRcObjectKind(k); // round 22: + the kill-stone generator
        void ThinkHismar()
        {
            var t = DragonTarget();

            if (t != null && TickIndex >= DragonTurnReady && !DragonInFront(t))
            {
                DragonTurnReady = TickIndex + DragonRules.Ticks(HismarRules.TurnLockMs);
                BeginDragonTurn();
                return;
            }

            if (TickIndex < DragonNextThink)
            {
                return;
            }

            DragonNextThink = TickIndex + DragonRules.Ticks(HismarRules.ThinkMs);
            DragonThinks++;

            if (t == null)
            {
                return;
            }

            int pick = -1;

            // round 20: the "other" group of every branch is drawn as in hismar.ai (HismarOtherGroup); 2026-12-09 restore round 2: 0 / 2 / 6 / 7 / 9 / 12
            //  are built (RaidSimulation.HismarRestore.cs) -- every hismar.ai phase-1 pick now plays
            if (DragonInArea(t, HismarRules.AFront, HismarRules.ABack, HismarRules.AUp, HismarRules.ADown))
            {
                if (NextRandom() % 100 < 70)
                {
                    if (NextRandom() % 100 < 70)
                    {
                        pick = 0;                     // attack 0 SlashReady (2026-12-09 restore round 2)
                    }
                    else
                    {
                        pick = NextRandom() % 100 < 30 ? 3 : 5;
                    }
                }
                else
                {
                    pick = HismarOtherGroup();
                }
            }
            else if (DragonInArea(t, HismarRules.BFront, HismarRules.BBack, HismarRules.BUp, HismarRules.BDown))
            {
                if (NextRandom() % 100 < 70)
                {
                    pick = NextRandom() % 100 < 50 ? 3 : 6; // attack 6 WhipTail (2026-12-09 restore round 2)
                }
                else
                {
                    pick = HismarOtherGroup();
                }
            }
            else
            {
                pick = HismarOtherGroup();
            }

            if (pick == 3 && TickIndex >= DragonReady0)
            {
                StartDragonAttack(0, HismarRules.Cool0Ms);
                DragonSubCount = 0;
            }
            else if (pick == 5 && TickIndex >= DragonReady1)
            {
                StartDragonAttack(1, HismarRules.Cool1Ms);
            }
            else if (pick == 10)
            {
                TryStartHismarKnockOut(); // round 20 KnockOut (RaidSimulation.DragonGimmicks.cs)
            }
            else if (pick == 11)
            {
                TryStartHismarFlyCatch(); // round 21 FlyCatch / WideExplosion (RaidSimulation.DragonGimmicks21.cs)
            }
            else if (pick == 13)
            {
                TryStartHismarWideExp();
            }
            else if (pick == 4)
            {
                TryStartHismarRoarShoot(); // 2026-11-22 BAKAL-VARIETY round 1 RoarShoot (RaidSimulation.BakalVariety.cs)
            }
            else
            {
                TryStartHismarRestore(pick); // 2026-12-09 restore round 2: 0 Slash / 2 JumpAttack / 6 WhipTail / 7 WingAttack / 9 Rush / 12 FlyRush
            }
        }

        // DragonSub: 0 SwingTailReady, 1 SwingTail #1, 2 SwingTailReadySecond, 3 SwingTail #2 (DragonSubTick = its start)
        void StepHismarSwing(int ms)
        {
            int t = DragonRules.Ms(TickIndex - DragonSubTick);

            switch (DragonSub)
            {
                case 0:
                    if (t >= HismarRules.ReadyToSwingMs)
                    {
                        BeginHismarSwing(1);
                    }

                    return;
                case 2:
                    if (t >= HismarRules.Ready2ToSwingMs)
                    {
                        DragonFacing = -DragonFacing;
                        BeginHismarSwing(3);
                    }
                    return;
            }

            if (DragonSubTick + DragonRules.Ticks(HismarBerserkRules.SwingFrame3Ms) == TickIndex)
            {
                HismarGpSwingTail(); // frame 3: HismarSwingTail_Area (RaidSimulation.HismarBerserk.cs)
            }

            if (t >= HismarRules.SwingHit0 && t < HismarRules.SwingHit1)
            {
                DragonBodyBoxes(HismarRules.SwingBoxes, DragonSub == 1 ? 0 : 1, HismarRules.SwingBonus, HismarHitSwing);
            }

            if (t < HismarRules.SwingDecideMs)
            {
                return;
            }

            if (DragonSubCount <= 1 && NextRandom() % 100 >= 50)
            {
                DragonSub = 2;
                DragonSubTick = TickIndex;
                Emit("HismarSwingAgain", Boss.Position, DragonFacing, -1);
                return;
            }

            DragonFacing = -DragonFacing;
            SetDragonAction(DragonActStay);
            DragonNextThink = TickIndex;
        }

        void BeginHismarSwing(int sub)
        {
            DragonSub = sub;
            DragonSubTick = TickIndex;
            DragonSubCount++;
            Emit("HismarSwing", Boss.Position, DragonFacing * DragonSubCount, -1);
        }

        void StepHismarChomp(int ms)
        {
            if (DragonSub == 0 && ms >= HismarRules.ChompObjMs)
            {
                DragonSub = 1;
                SpawnDragonObject(NabelObjectiveKind.HismarCrash, DragonPoint(HismarRules.CrashX, HismarRules.CrashY), DragonFacing);
            }

            if (ms >= HismarRules.ChompBox0 && ms < HismarRules.ChompBox1)
            {
                DragonBodyBoxes(HismarRules.ChompBox, 0, HismarRules.ChompBonus, HismarHitChomp);
            }

            if (ms >= HismarRules.ChompEndMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            } // PROJECT RULE: 1st hit only (ChompingSecond not chained)
        }

        void UpdateHismarObjects()
        {
            if (BakalDragon != DragonRules.Hismar)
            {
                return;
            }

            bool dead = false;
            var g = CurrentDragonGeo;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.HismarCrash)
                {
                    continue;
                }

                if (o.State == 0)
                {
                    if (DragonRules.Ms(TickIndex - o.SpawnTick) < HismarRules.CrashWarnMs)
                    {
                        continue;
                    }

                    // CHECK TIME 1120: Hismar still in ChompingFirst (action index 10005) -> the crash, else destroyed
                    if (DragonAction == DragonActAttack1 && !CurrentDragonDead)
                    {
                        o.State = 1;
                        o.StateStartTick = TickIndex;
                        HismarGpSmallExplosion(DragonRules.Px(g, o.Position));
                        Emit("HismarCrash", o.Position, 0, -1);
                    }
                    else
                    {
                        o.Active = false;
                        dead = true;
                    }

                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.StateStartTick);
                var c = DragonRules.Px(g, o.Position);

                // CHECK TIME 50 while trigger 5 is on (frames 0..1, < 160 ms): one hit per player
                if (ms >= HismarRules.CrashCheckMs
                    && ms < HismarRules.CrashHitEndMs
                    && (TickIndex - o.StateStartTick) % DragonRules.Ticks(HismarRules.CrashCheckMs) == 0)
                {
                    for (int k = 0; k < Players.Count; k++)
                    {
                        var p = Players[k];
                        int bit = 1 << p.Id;

                        if ((o.Counter & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId)
                        {
                            continue;
                        }

                        var q = DragonRules.Px(g, p.Position);
                        double dx = q.x - c.x, dy = (q.y - c.y) * HismarRules.CrashYScale;

                        if (p.JumpHeight * DragonRules.HeightPx <= HismarRules.CrashZ
                            && dx * dx + dy * dy <= HismarRules.CrashRange * HismarRules.CrashRange)
                        {
                            o.Counter |= bit;
                            DragonHit(p, HismarRules.CrashBonus, HismarHitCrash, o.Id);
                        }
                    }
                }

                if (ms >= HismarRules.CrashLifeMs)
                {
                    o.Active = false;
                    dead = true;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.HismarCrash);
            }
        }
    }
}
