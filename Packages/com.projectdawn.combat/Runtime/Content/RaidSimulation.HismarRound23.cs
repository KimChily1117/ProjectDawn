#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 23 (user decision 2026-11-21 Q-N: "build Hismar's falling-rock floor area (109093365 -> 109093363) and Roar (attack 8)
    //  faithfully from the original data"). Report: Research/BAKAL-SKASA-IMPL-20261120.md "23라운드". Dumps: Research/bakal-skasa-impl-20261120/
    //  r21/hismar-ai-mob.txt (proc.act / hismar.mob), r21/hismar-roarcenter.txt, r23/hismar-stonearea.txt (stone area chain), r23/hismar-roar.txt
    //  (Roar acts / objects), r23/hismar-stonearea-users.txt (the boss acts that touch 109093363), r23/hismar-r23-anis.txt (ANI frame tables,
    //  Tools/Research/hismar_round23_dump.py), r23/strings.txt. Server-authoritative, deterministic (no random draw: every random of the chain
    //  is visual only), scalars + EldirObjects (Clone copies scalars; NabelObjective is cloned per element), checkpointed, display whitelist.
    //  Frame times = ANI DELAY sums; CHECK TIME n = every n ms from the action start (the round-22 reading).
    //
    // A. THE STONE AREA (낙석 바닥)
    //  * proc.act trigger 0 (RaidSimulation.HismarRoarCenter.cs: every 10 s, +3) -> GET TARGET 3 DISTANCE HIGH -> CHECKUP OBJECT 0 = behaviour 0:
    //    CREATE PASSIVEOBJECT 109093365 (HismarStoneAreaWarning.obj) at TARGET 0 0 = each target, [FOLLOWING TARGET] 1 1 0.
    //    (int positions, height ignored), HIGH = descending, MSVC insertion sort for <= 32 candidates (stable: equal distances keep the list
    //    order), then pops the tail down to 3 (fewer candidates -> all of them). 미확인: the [WHICH] [CHARACTER] list order (read as the player
    //    slot order) and its alive / map filter (alive players in the boss's map, as before); the sim's positions are not integer px.
    //  * RoarCenterStart.act frame 0: [WHICH] [CHARACTER] -> behaviour 1 = the same warning on every character (alive, in the boss's map).
    //  * HismarStoneAreaWarning.act (WarningDummy.ani 4000 / 1000 / 480 ms): ON SET ACTION SIMPLE WARNING 200 (TIME 4000, POST 80, GAUGE ALPHA
    //    70, follows) + Targetting_01 / _00 (follow); frame 1 (4000 ms) REMOVE MOVE PARENT (the place is fixed) + SIMPLE WARNING 200 (TIME 1000);
    //    frame 2 (5000 ms) createType = randomRange(0, 2): DELAY 75 ms one of FallA / FallB / FallC (ARG VAR 1 o:getX() o:getY() -> their
    //    o:createStoneArea = 1, o:xPos / o:yPos = the warning's place; [arg] binds to the var before it), DELAY 100 / 125 ms two decoration stones
    //    (FallD / FallE, no args = createStoneArea 0, PARENT legacyRandom(-50, 30) / (30, 50), legacyRandom(-40, 40)); DELAY 300 DESTROY.
    //    Every branch makes exactly one area stone at +75 ms, so createType changes the art only (the client picks it, PROJECT RULE: a hash of
    //    the object id, not the engine's random stream).
    //  * HismarStoneAreaFall_0..6 (the A / B / C stones, z 800, [under gravity] 0): DropStoneHorn_N.ani frame 0 = 500 ms (no [ATTACK BOX] in any
    //    frame -> the falling stones never hit; HismarStoneAreaFall.atk is unused), INTERPOLATION MOVE [FRAME] 0 0 z to 100 / 50 REVERSE ACCEL
    //    (client), FallStone_00 art once z <= 450; frame 1 (500 ms): createStoneArea == 1 -> 109093363 at MAP o:xPos o:yPos, DESTROY.
    //    => the area appears 5000 + 75 + 500 = 5575 ms after the warning, where the warning stood at 4000 ms.
    //  * HismarStoneArea.obj 109093363 (layer bottom): basic HismarPassiveDummy (frame 0 -> custom 0); etc 0 Start (FallStoneGroundStart_00 300 ms,
    //    StoneCrash_10 + StoneCrashBottom_00, R_HISMAR_ROCK_DROP_02; frame 1 -> Loop), etc 1 Loop (FallStoneGroundLoop_00 [LOOP], 3 boxes
    //    -82 -8 0 163 17 20 | -55 -18 0 110 37 20 | -33 -22 0 73 44 20, CHECK TIME 500 ATTACKRECT RESET; HismarStoneArea.atk bonus -81, reaction
    //    none, slow 100 20 1000 50 50 + bleeding 100 10 3000 5 -- the active statuses are not applied, as every dragon attack), etc 2 Explosion
    //    (FallStoneGroundExplosion_00 500 ms, boxes -90 -15 0 180 30 400 | -55 -28 0 110 56 400, HismarStoneAreaExplosion.atk bonus 30, down,
    //    lift 400; GroundExplosion_08 + GroundExplosionBottom_01; ON END ANIMATION -> Loop again), etc 3 DestroyExplosion (the same, then
    //    DESTROY), etc 4 Destroy (unused here). The areas stay until something sets 3 / 4 (they pile up during phase 1).
    //    Loop frame 0 isExistRaidSymbol(240) -> HismarStoneArea_Hard.atk: the hard-mode symbol, not applied (normal difficulty only).
    //  * who explodes the areas (r23/hismar-stonearea-users.txt; WHICH PASSIVE IS INDEX 109093363 in the boss's map, t:getCurrentActionIndex()
    //    == 20001 = an area in Loop, unless noted):
    //    - FlyCatchWait frame 7 (980 ms): WarningCircleThin200_00 at each Loop area (art only); FlyCatchDown frame 8 (520 ms): custom 2 (Explosion).
    //    - WideExplosionStart frame 14 (1580 ms) when o:wideExplosionCount >= 4 (the 4th slam; the count rises at Start frame 0): the circles;
    //      WideExplosionDown frame 1 (300 ms) when count >= 4: custom 2. NO phase gate in the data: the phase-1 actions do it (the phase-2
    //      WideExplosionDownSecond has the same trigger).
    //    - RoarCenterEnd ON SET ACTION: every area (no action-index filter) -> custom 3 (DestroyExplosion) + fallStoneCreateCount = 0.
    //    - NOT BUILT (their boss attacks are not in this project): ChompingThird (trigger 2 custom 2 + frame 0 circles), RushFinish frame 5
    //      (custom 2), PhaseShift / RoarFrontFinish / HismarRoarHole* (phase 2 / RoarFront). HismarStoneAreaGenerator 109093362 is created by
    //      nothing in the cache (unused). HismarStoneAreaEnd.act is not in the obj's etc list (unused).
    //    attacker's attack (with 0 the base is only the .atk's own [damage] number, absent here). A monster-owned passive object takes this
    //    the UDP packet handler (0 for monsters). PROJECT-RULE MAPPING (R23NegativeDamage): engine % (100 + bonus) x 21 / 150. HismarR23Touches
    //    counts these hits. Round 24 (user Q-U): every dragon bonus uses this engine rule (DragonEngineBonus; explosions +30 -> 130 %). A warning follows its target only while the target is in the warning's
    //    map (an object stays in its own map; 미확인).
    //  * GIMMICK SUCCESS: none in the data (no evade reward) -> no 공략 가속.
    //
    // B. ROAR (광룡의 포효, hismar.mob [attack action] 8 RoarReady.act; .ai never returns 8, [cooltime] 0)
    //  * reached from proc.act only: trigger 14 ([ENABLE] OFF; switched on by ME 4 at the incoming's end, by RoarCenterLand frame 14 and by
    //    RoarEnd frame 4) sets o:roarBeforeTime = dungeonTime() and switches itself off / trigger 15 on (ME 17); trigger 15 (CHECK TIME 100):
    //    roarBeforeTime + o:roarInterval 20000 <= dungeonTime() and Hismar IS TARGET STATE 0 (standing) -> 15 off, SET ATTACK ACTION 8 (ME 18).
    //    RoarCenter's ME 12 (trigger 10, index lower than 15) and RoarCenterReady switch 14 / 15 off. RoarCenterLand frame 16: SET DIRECTION
    //    RIGHT (map 457) / LEFT (map 456) + SET ATTACK ACTION 8 (replaces round 22's "stand"). READINGS (미확인): trigger 14 (no CHECK TIME) runs
    //    on the tick it is switched on; trigger 15's 100 ms grid is the proc clock of trigger 0 (HismarRcProcTick).
    //  * RoarReady.act (RoarReady_body.ani 5 frames, 1120 ms; SUB RoarReady_01): roarCount = 0; frame 0 SIMPLE WARNING 1200 at Hismar (YELLOW)
    //    and 780 at PARENT 450 0, TIME 1500, POST (o:roarMaxCount 1 + 2) x 700 = 2100, GAUGE ALPHA 70; frame 4 (1040 ms) -> etc 24 RoarStart.
    //  * RoarStart.act (RoarStart_body.ani 820 ms; SUB _01 / _02): frame 3 (540 ms, LIMIT 1) 주베닐 BAKAL DIALOG <8::Bakal_JuvenilHismaHint>
    //    5500 ms, JUVENIL_APC_DX_36, INIT START DUNGEON (client: once per boss-room entry, reading); frame 4 (680 ms) -> etc 0 RoarLoop.
    //  * RoarLoop.act (RoarLoop_Body.ani [LOOP] 240 ms; SUB _01 / _02): ON SET ACTION roarCount + 1 (= 1), ME 1 + ME 2 (PLAY SOUND
    //    HISMAR_HOWLING_FRONT); CHECK TIME 700: roarCount > roarMaxCount 1 -> etc 1 RoarEnd, else roarCount + 1 and ME 1. => roars at 0 and 700 ms,
    //    RoarEnd at 1400 ms. ME 1: SHAKING 3 700, HismarRoar 109087019 at TARGET 475 1 z 130 (SCALE 1.1) and HismarRoarGround 109107761 at
    //    TARGET 0 0 -- TARGET = the behaviour's target = Hismar itself here (ME), as proc's CHECKUP OBJECT puts TARGET on the character (reading).
    //  * RoarEnd.act (RoarEnd_body.ani 700 ms; SUB _01 / _02): frame 4 (560 ms) proc trigger 14 ON + SET STAND ACTION.
    //    All four acts are [UNINTERRUPTIBLE]: a neutralize break waits until the Roar ends (the round-22 RoarCenter rule, RaidSimulation.Dragons.cs).
    //  * HismarRoar.obj (HismarRoar.act, RoarEffect_26.ani 820 + 580 ms, DESTROY at the end): frame 0 [ATTACK BOX] -265 -50 -300 530 100 600 |
    //    -105 -95 -300 210 190 600 | -325 -30 -300 650 60 600 | -210 -75 -300 420 150 600 (z relative to the object at 130), CHECK TIME 200
    //    ATTACKRECT RESET (up to 5 hits per roar object); HismarRoar.atk bonus -30, reaction damage, stun 10 20 1000 (not applied); ON ATTACK
    //    SUCCESS berserk gauge + 1000 (2026-12-03: built, RaidSimulation.HismarBerserk.cs). The SCALE 1.1 is not applied to the boxes (미확인, as the round-21 OBJECT SCALE).
    //  * HismarRoarGround.obj (BlackSmokeWaveBottom_00 frames 0..5 boxes, CHECK TIME 50, DESTROY at frame 14 = 1150 ms; frame 0
    //    BlackSmokeWaveFront_00 layer 45): HismarRoarGround.atk bonus -100, weapon damage apply 0, reaction none -> no damage; its only effect is
    //    berserk gauge + 350 (NOT BUILT) -> art only here.
    //  * GIMMICK SUCCESS: none in the data -> no 공략 가속. (주베닐's hint: the roar "spreads madness" = the berserk gauge, not built.)
    public static class HismarR23Rules
    {
        // stone area warning / fall (109093365 -> FallA/B/C -> 109093363)
        public const int Targets = 3,
            WarnFollowMs = 4000,
            WarnFallMs = 5000,
            FallDelayMs = 75,
            FallMs = 500,
            AreaAtMs = WarnFallMs + FallDelayMs + FallMs,
            WarnSize = 200,
            WarnPostMs = 80;
        public const int AreaStartMs = 300, LoopResetMs = 500, ExpMs = 500;
        public const float LoopBonus = -81f, ExpBonus = 30f;
        public static readonly short[] LoopBoxes = { -82, -8, 0, 163, 17, 20, -55, -18, 0, 110, 37, 20, -33, -22, 0, 73, 44, 20 };
        public static readonly short[] ExpBoxes = { -90, -15, 0, 180, 30, 400, -55, -28, 0, 110, 56, 400 };
        public const int AreaStart = 0, AreaLoop = 1, AreaExplode = 2, AreaDestroy = 3;
        // boss frames that touch the areas
        public const int FcWaitWarnMs = 980, FcDownExpMs = 520, WeStartWarnMs = 1580, WeDownExpMs = 300;
        // Roar (attack 8)
        public const int IntervalMs = 20000, ReadyMs = 1040, StartHintMs = 540, StartToLoopMs = 680, LoopEveryMs = 700, RoarMax = 1, EndStandMs = 560;
        public const int WarnBig = 1200, WarnFront = 780, WarnFrontX = 450, WarnTimeMs = 1500, WarnPostRoarMs = (RoarMax + 2) * 700;
        public const float RoarX = 475f, RoarY = 1f, RoarZ = 130f, RoarBonus = -30f;
        public const int RoarHitMs = 820, RoarResetMs = 200, RoarLifeMs = 1400, GroundLifeMs = 1150;
        public static readonly short[] RoarBoxes =
        {
            -265,
            -50,
            -300 + 130,
            530,
            100,
            600,
            -105,
            -95,
            -300 + 130,
            210,
            190,
            600,
            -325,
            -30,
            -300 + 130,
            650,
            60,
            600,
            -210,
            -75,
            -300 + 130,
            420,
            150,
            600
        };
        public const int SubReady = 0, SubStart = 1, SubLoop = 2, SubEnd = 3;
        public const int P14 = 32, P15 = 64; // proc triggers 14 / 15 on (bits of HismarRcProc, after round 22's P0..PStarted)
    }

    public partial class RaidSimulation
    {
        public const int DragonActRoar = 18;
        public const string HismarHitStoneLoop = "HismarStoneAreaHit", HismarHitStoneExp = "HismarStoneExpHit", HismarHitRoar = "HismarRoarHit";
        // ---- state (scalars; checkpointed; display whitelist). Objects: warning (OwnerId = target, State 0 follow / 1 fixed); area (State
        //  0..3 above, Progress = Loop window, Counter = hit mask, NextActionTick = the last explosion's tick for the client's art); Roar (Variant
        //  0 roar / 1 ground, Progress = window, Counter = hit mask) ----
        public int HismarRoarTime = -1, HismarRoars, HismarStoneWarns, HismarStoneExps, HismarR23Touches;

        public static bool HismarR23Kind(NabelObjectiveKind k) => k == NabelObjectiveKind.HismarStoneWarn
            || k == NabelObjectiveKind.HismarStoneArea
            || k == NabelObjectiveKind.HismarRoar;

        void ResetHismarRound23()
        {
            HismarRoarTime = -1;
            HismarRoars = HismarStoneWarns = HismarStoneExps = HismarR23Touches = 0;
        }

        // ================= stone area =================
        // proc trigger 0 behaviour 0: warnings on the (up to) three characters farthest from Hismar
        //  and Hismar (SkasaRules.Distance), integer compare, HIGH = descending, stable (equal distances keep the candidate order), first 3 kept.
        void HismarStoneWarnsOnFarthest()
        {
            var g = CurrentDragonGeo;
            var s = DragonRules.Px(g, Boss.Position);
            int taken = 0;

            for (int n = 0; n < HismarR23Rules.Targets; n++)
            {
                PlayerState best = null;
                int bd = -1;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || (taken & (1 << p.Id)) != 0)
                    {
                        continue;
                    }

                    int d = SkasaRules.Distance(DragonRules.Px(g, p.Position), s);

                    if (d > bd)
                    {
                        bd = d;
                        best = p;
                    }
                }

                if (best == null)
                {
                    break;
                }

                taken |= 1 << best.Id;
                HismarStoneWarnOn(best);
            }
        }

        // RoarCenterStart frame 0 behaviour 1: a warning on every character in the boss's map
        void HismarStoneWarnsOnAll()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                {
                    HismarStoneWarnOn(p);
                }
            }
        }

        void HismarStoneWarnOn(PlayerState p)
        {
            var o = SpawnDragonObject(NabelObjectiveKind.HismarStoneWarn, p.Position, 0);
            o.OwnerId = p.Id;
            o.State = 0;
            o.RoomId = p.RoomId;
            HismarStoneWarns++;
            Emit("HismarStoneWarn", p.Position, o.Id, p.Id);
        }

        // FlyCatchDown frame 8 / WideExplosionDown frame 1 (4th slam): every Loop area of the boss's map -> Explosion (custom 2)
        void HismarStoneExplodeLoop()
        {
            int n = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.HismarStoneArea || o.RoomId != BossRoom || o.State != HismarR23Rules.AreaLoop)
                {
                    continue;
                }

                o.State = HismarR23Rules.AreaExplode;
                o.StateStartTick = TickIndex;
                o.Counter = 0;
                o.NextActionTick = TickIndex;
                n++;
            }

            if (n > 0)
            {
                HismarStoneExps++;
                Emit("HismarStoneAreaExplode", Boss.Position, n, -1);
            }
        }

        // RoarCenterEnd ON SET ACTION: every area of the boss's map (any action) -> DestroyExplosion (custom 3)
        void HismarStoneDestroyAll()
        {
            int n = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active
                    || o.Kind != NabelObjectiveKind.HismarStoneArea
                    || o.RoomId != BossRoom
                    || o.State == HismarR23Rules.AreaDestroy)
                {
                    continue;
                }

                o.State = HismarR23Rules.AreaDestroy;
                o.StateStartTick = TickIndex;
                o.Counter = 0;
                o.NextActionTick = TickIndex;
                n++;
            }

            if (n > 0)
            {
                Emit("HismarStoneAreaDestroy", Boss.Position, n, -1);
            }
        }

        bool R23Hittable(PlayerState p, int room) => p.Hp > 0
            && !p.Departed
            && p.RoomId == room
            && p.Invulnerable <= 0f
            && !DragonHeld(p.Id);

        //  MAPPING: that engine percentage goes through the ratio-preserving rule (engine % x 21 / 150, the rule's Nabel definition), i.e.
        //  Bonus(100 + bonus): -30 -> 9.8, -81 -> 2.66, <= -100 -> nothing. Round 24 (user Q-U): positive bonuses use the same engine rule now
        //  (DragonEngineBonus, RaidSimulation.Dragons.cs; +30 explosion 4.2 -> 18.2). HismarR23Touches counts the negative-bonus hits.
        public static float R23NegativeDamage(float bonus) => DragonEngineBonus(bonus);

        void R23Hit(PlayerState p, float bonus, string tag, int src)
        {
            if (tag == HismarHitRoar)
            {
                HismarBerserkAdd(
                    p,
                    HismarBerserkRules.RoarHit); // 2026-12-03 HismarRoar.atk ON ATTACK SUCCESS: berserk gauge + 1000 (RaidSimulation.HismarBerserk.cs)
            }

            if (bonus < 0f)
            {
                HismarR23Touches++;

                if (bonus <= -100f)
                {
                    return;
                }

                float end = 0;
                var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, R23NegativeDamage(bonus), tag);
                z.TargetId = p.Id;
                z.SourceAction = src;
                AddEnemy(z, 0, ref end);
                z.RoomId = p.RoomId;
                return;
            }

            HismarRcHitRoom(p, bonus, tag, src);
        }

        // ---- every tick in the Hismar boss room (UpdateHismarRoarCenter, before the boss steps) ----
        void UpdateHismarR23Objects()
        {
            HismarR23BossTriggers();
            bool dead = false;
            int follow = DragonRules.Ticks(HismarR23Rules.WarnFollowMs), land = DragonRules.Ticks(HismarR23Rules.AreaAtMs);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !HismarR23Kind(o.Kind))
                {
                    continue;
                }

                int age = TickIndex - o.SpawnTick;
                var g = HismarRcRules.MapGeo(HismarMapOfRoom(o.RoomId));

                if (o.Kind == NabelObjectiveKind.HismarStoneWarn)
                {
                    if (o.State == 0)
                    {
                        if (age < follow)
                        {
                            var t = PlayerOf(o.OwnerId);

                            if (t != null && !t.Departed && t.RoomId == o.RoomId)
                            {
                                o.Position = t.Position;
                            }
                        } // FOLLOWING TARGET 1 1 0
                        else
                        {
                            o.State = 1;
                            o.StateStartTick = TickIndex;
                        } // frame 1: REMOVE MOVE PARENT
                    }

                    if (age >= land)
                    { // FallA/B/C frame 1: the area at the warning's place
                        var a = SpawnDragonObject(NabelObjectiveKind.HismarStoneArea, o.Position, 0);
                        a.RoomId = o.RoomId;
                        a.State = HismarR23Rules.AreaStart;
                        a.Counter = 0;
                        a.Progress = -1;
                        Emit("HismarStoneAreaStart", a.Position, a.Id, -1);
                        o.Active = false;
                        dead = true;
                    }

                    continue;
                }

                if (o.Kind == NabelObjectiveKind.HismarRoar)
                {
                    int ms = DragonRules.Ms(age);

                    if (o.Variant == 0 && ms < HismarR23Rules.RoarHitMs)
                    { // RoarEffect_26 frame 0, CHECK TIME 200 ATTACKRECT RESET
                        int w = ms / HismarR23Rules.RoarResetMs;

                        if (w != o.Progress)
                        {
                            o.Progress = w;
                            o.Counter = 0;
                        }

                        var c = DragonRules.Px(g, o.Position);

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || !R23Hittable(p, o.RoomId))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, c, o.Direction, HismarR23Rules.RoarBoxes, -1))
                            {
                                o.Counter |= bit;
                                R23Hit(p, HismarR23Rules.RoarBonus, HismarHitRoar, o.Id);
                            }
                        }
                    }

                    if (o.Variant == 1 && ms < HismarBerserkRules.RoarGroundHitMs)
                    { // BlackSmokeWaveBottom_00 frames 0..5 [ATTACK BOX]es, CHECK TIME 50 ATTACKRECT RESET: ON ATTACK SUCCESS berserk gauge + 350 (no damage: bonus -100)
                        int w = ms / HismarBerserkRules.RoarGroundResetMs;

                        if (w != o.Progress)
                        {
                            o.Progress = w;
                            o.Counter = 0;
                        }

                        int fr = 0;

                        while (fr + 1 < HismarBerserkRules.RoarGroundFrameMs.Length && ms >= HismarBerserkRules.RoarGroundFrameMs[fr + 1])
                        {
                            fr++;
                        }

                        var c = DragonRules.Px(g, o.Position);

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || !R23Hittable(p, o.RoomId))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, c, o.Direction, HismarBerserkRules.RoarGroundBoxes[fr], -1))
                            {
                                o.Counter |= bit;
                                HismarBerserkAdd(p, HismarBerserkRules.RoarGroundAdd);
                            }
                        }
                    }

                    if (ms >= (o.Variant == 0 ? HismarR23Rules.RoarLifeMs : HismarR23Rules.GroundLifeMs))
                    {
                        o.Active = false;
                        dead = true;
                    }

                    continue;
                }

                // HismarStoneArea
                int sm = DragonRules.Ms(TickIndex - o.StateStartTick);
                var ap = DragonRules.Px(g, o.Position);

                switch (o.State)
                {
                    case HismarR23Rules.AreaStart:
                        if (sm >= HismarR23Rules.AreaStartMs)
                        {
                            o.State = HismarR23Rules.AreaLoop;
                            o.StateStartTick = TickIndex;
                            o.Progress = -1;
                            o.Counter = 0;
                            sm = 0;
                            goto case HismarR23Rules.AreaLoop;
                        }
                        break;
                    case HismarR23Rules.AreaLoop:
                        {
                            int w = sm / HismarR23Rules.LoopResetMs;

                            if (w != o.Progress)
                            {
                                o.Progress = w;
                                o.Counter = 0;
                            }

                            for (int k = 0; k < Players.Count; k++)
                            {
                                var p = Players[k];
                                int bit = 1 << p.Id;

                                if ((o.Counter & bit) != 0 || !R23Hittable(p, o.RoomId))
                                {
                                    continue;
                                }

                                if (DragonBoxTouches(p, ap, 1, HismarR23Rules.LoopBoxes, -1))
                                {
                                    o.Counter |= bit;
                                    R23Hit(p, HismarR23Rules.LoopBonus, HismarHitStoneLoop, o.Id);
                                }
                            }

                            break;
                        }
                    case HismarR23Rules.AreaExplode:
                    case HismarR23Rules.AreaDestroy:
                        if (sm < HismarR23Rules.ExpMs)
                        { // FallStoneGroundExplosion_00 frame 0, one hit per player
                            for (int k = 0; k < Players.Count; k++)
                            {
                                var p = Players[k];
                                int bit = 1 << p.Id;

                                if ((o.Counter & bit) != 0 || !R23Hittable(p, o.RoomId))
                                {
                                    continue;
                                }

                                if (DragonBoxTouches(p, ap, 1, HismarR23Rules.ExpBoxes, -1))
                                {
                                    o.Counter |= bit;
                                    R23Hit(p, HismarR23Rules.ExpBonus, HismarHitStoneExp, o.Id);
                                }
                            }
                        }
                        else if (o.State == HismarR23Rules.AreaExplode)
                        {
                            o.State = HismarR23Rules.AreaLoop;
                            o.StateStartTick = TickIndex;
                            o.Progress = -1;
                            o.Counter = 0;
                        } // ON END ANIMATION -> Loop
                        else
                        {
                            o.Active = false;
                            dead = true;
                        } // DestroyExplosion: DESTROY
                        break;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && HismarR23Kind(o.Kind));
            }
        }

        // the boss frames that touch the areas (read from the boss state before it steps; the sub-action ticks are the actions' frame 0)
        void HismarR23BossTriggers()
        {
            if (CurrentDragonDead)
            {
                return;
            }

            if (DragonAction == DragonActFlyCatch)
            {
                if (DragonSub == HismarFcRules.SubWait && TickIndex == DragonSubTick + DragonRules.Ticks(HismarR23Rules.FcWaitWarnMs))
                {
                    Emit("HismarStoneAreaWarnAll", Boss.Position, 0, -1); // frame 7 circles (art)
                }

                if (DragonSub == HismarFcRules.SubDown && TickIndex == DragonSubTick + DragonRules.Ticks(HismarR23Rules.FcDownExpMs))
                {
                    HismarStoneExplodeLoop();             // frame 8 custom 2
                }
            }
            else if (DragonAction == DragonActWideExp && HismarWeCount >= HismarWeRules.Slams)
            {
                if (DragonSub == HismarWeRules.SubStart && TickIndex == DragonSubTick + DragonRules.Ticks(HismarR23Rules.WeStartWarnMs))
                {
                    Emit("HismarStoneAreaWarnAll", Boss.Position, 1, -1); // frame 14 circles (art)
                }

                if (DragonSub == HismarWeRules.SubDown && TickIndex == DragonSubTick + DragonRules.Ticks(HismarR23Rules.WeDownExpMs))
                {
                    HismarStoneExplodeLoop();                 // frame 1 custom 2
                }
            }
        }

        // ================= Roar =================
        // proc triggers 14 / 15 (called from UpdateHismarRoarCenter after trigger 10; now = dungeonTime ms)
        void UpdateHismarRoarProc(int now)
        {
            if (DragonAction == DragonActRoarCenter)
            {
                return;
            }

            if ((HismarRcProc & HismarR23Rules.P14) != 0)
            {
                HismarRoarTime = now;
                HismarRcProc = (HismarRcProc & ~HismarR23Rules.P14) | HismarR23Rules.P15;
            } // trigger 14 -> ME 17
            if ((HismarRcProc & HismarR23Rules.P15) != 0 && TickIndex > HismarRcProcTick && (TickIndex - HismarRcProcTick) % DragonRules.Ticks(HismarRcRules.ProcEveryMs) == 0
               && HismarRoarTime >= 0 && HismarRoarTime + HismarR23Rules.IntervalMs <= now && DragonAction == DragonActStay)
            { // trigger 15 -> ME 18
                HismarRcProc &= ~HismarR23Rules.P15;
                BeginHismarRoar();
            }
        }

        void BeginHismarRoar()
        { // SET ATTACK ACTION 8 (RoarReady): roarCount = 0
            SetDragonAction(DragonActRoar);
            SetDragonSub(HismarR23Rules.SubReady);
            DragonSubCount = 0;
            HismarRoars++;
            Emit("HismarRoarReady", Boss.Position, DragonFacing, -1);
        }

        void StepHismarRoar()
        {
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case HismarR23Rules.SubReady:
                    if (t >= HismarR23Rules.ReadyMs)
                    {
                        SetDragonSub(HismarR23Rules.SubStart);
                        Emit("HismarRoarStart", Boss.Position, DragonFacing, -1);
                    }
                    return;
                case HismarR23Rules.SubStart:
                    if (DragonSubTick + DragonRules.Ticks(HismarR23Rules.StartHintMs) == TickIndex)
                    {
                        Emit("HismarRoarHint", Boss.Position, HismarRoars, -1); // frame 3 dialog (LIMIT 1)
                    }

                    if (t >= HismarR23Rules.StartToLoopMs)
                    {
                        SetDragonSub(HismarR23Rules.SubLoop);
                        DragonSubCount = 1;
                        SpawnHismarRoar();
                    } // ON SET ACTION roarCount + 1, ME 1 + ME 2
                    return;
                case HismarR23Rules.SubLoop:
                    {
                        int due = t / HismarR23Rules.LoopEveryMs; // CHECK TIME 700; DragonSubCount = roarCount = checks done + 1
                        while (DragonSubCount - 1 < due)
                        {
                            if (DragonSubCount > HismarR23Rules.RoarMax)
                            {
                                SetDragonSub(HismarR23Rules.SubEnd);
                                Emit("HismarRoarEnd", Boss.Position, DragonFacing, -1);
                                return;
                            }

                            DragonSubCount++;
                            SpawnHismarRoar();
                        }

                        return;
                    }
                case HismarR23Rules.SubEnd:
                    if (t >= HismarR23Rules.EndStandMs)
                    {
                        HismarRcProc |= HismarR23Rules.P14;
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    } // frame 4: proc 14 ON + SET STAND ACTION
                    return;
            }
        }

        // RoarLoop ME 1: HismarRoar at TARGET 475 1 (z 130) + HismarRoarGround at TARGET 0 0 (TARGET = Hismar; not clamped to the map)
        void SpawnHismarRoar()
        {
            var at = Boss.Position + new Vector2(
                DragonFacing * HismarR23Rules.RoarX / DragonRules.PxX,
                -HismarR23Rules.RoarY / DragonRules.PxY);
            var r = SpawnDragonObject(NabelObjectiveKind.HismarRoar, at, DragonFacing);
            r.Variant = 0;
            r.Progress = -1;
            r.Counter = 0;
            var gr = SpawnDragonObject(NabelObjectiveKind.HismarRoar, Boss.Position, DragonFacing);
            gr.Variant = 1;
            Emit("HismarRoar", at, DragonSubCount, -1);
        }
    }
}
