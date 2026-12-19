#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 21 (user decisions 2026-11-21; Research/BAKAL-SKASA-IMPL-20261120.md "21라운드"). Dumps: Research/bakal-skasa-impl-20261120/r21/
    //  (ko-grab.txt, ko-anis.txt, hismar-*.txt, sparazzi-*.txt, spz-drop.txt). Server-authoritative, deterministic, scalars + EldirObjects only
    //  (Clone copies scalars; NabelObjective is cloned per element), checkpointed, display whitelist (DawnRaidTransport).
    //
    // 1. 광룡 히스마 KnockOut grab -> carry -> throw into the wall (hismarknockoutwallhit_0.obj = 109087029, basic HismarKnockOutGrab.act,
    //    etc 0 HismarKnockOutReverse.act, etc 1 HismarKnockOutThrow.act; hismarknockoutwallhit_1.obj = 109087030):
    //    * KnockOutMove ON ATTACK SUCCESS (Default.atk KnockOutMove: bonus -100 = no damage, reaction none) creates 109087029 with [FOLLOWING
    //      TARGET] = the caught player. Grab.act frame 0: GRAB ON (ROTATE 20, ONLY ALIVE STATE), then TELEPORT to Hismar + (340 x dir, +1, z 10)
    //      and [SET MOVE PARENT WITH AXIS] 1 1 1 = carried at that offset for the rest of the rush.
    //    * Stop with a catch: (x > mapCenterX and dir 1) or (x < mapCenterX and dir -1) -> KnockOutRotateEnd (etc 50: Rotate.ani, frame 2 =
    //      310 ms SET DIRECTION REVERSE + KnockOutEnd; ON SET ACTION the grab object gets etc 0 Reverse.act: direction reversed, REMOVE MOVE
    //      PARENT, relative TELEPORT 90 / 330 / 320 at ReverseDummy.ani frames 0 / 1 / 2 = 0 / 150 / 300 ms -> 400 px in front of the turned
    //      Hismar); otherwise KnockOutEnd (etc 9) directly.
    //    * KnockOutEnd frame 1 (60 ms): every 109087029 gets etc 1 Throw.act: speed X 5000, Z 2000 (the grab object's direction); per frame the
    //      grabbed player within IS END MAP RANGE 120 0 -> GRAB OFF (STATE 4, THROWING SPEED -300 100) + HISMAR_RUSH_GRAB_BODYFALL, and
    //      109087030 at the player: HismarKnockOutWallHit_1.act ON SET ACTION APPEND HIT AT DAMAGER POS (HismarKnockOutWallHit.atk bonus 100,
    //      stuck -1000), NormalAttack02E_00/01/02 art, SHAKING 8 200.
    //    READINGS (미확인, labelled): mapCenterX() = map width / 2 (784; hismar.mob o:map_center_x 670 is a different variable); the thrown
    //    object keeps its Z speed (no gravity on a passive SET SPEED); THROWING SPEED -300 100 = x px/s away from the wall and z px/s up, after
    //    which the player falls with the simulation's own jump gravity; GRAB OFF STATE 4 = no control until the player lands; a grabbed
    //    player is not hit by other attacks (as the Nabel banish grab, RaidSimulation.NabelBanish.cs). The landing point is pulled back to the
    //    nearest walkable cell (the throw ends 120 px from the map end, outside the walkable grid).
    //    NETCODE: the carry / throw is ordinary simulation state (DragonGrab* scalars, checkpoint + snapshot + display whitelist); the client's
    //    replay steps it from the confirmed state with the same code, and ConsumeDragonGrab blocks the held player's input on the server and in
    //    the replay alike -- no new switch, no change to authority / early finalization.
    // 2. 광룡 히스마 WideExplosion (attack 13, [cooltime] 30000, [init cooltime] 20000; hismar.ai "other" group 12 / 13 leaf) and FlyCatch
    //    (attack 11, 30000 / 20000; the 10 / 11 leaf) -- see the rules classes below. RoarCenter (attack 14, proc.act fall-stone counter) was not
    //    built in round 21; round 22 adds it with the second arena map and the path gate (RaidSimulation.HismarRoarCenter.cs).
    // 3. 사룡 스피라찌 (Sparazzi_1Phase.lua lines 18 LRBreath / 16 BottomBreath; sparazzi.mob 18 = 80000 / 7500, 16 = 80000 / 7500) and the
    //    poison swamps (bigpoisonswamp.obj 109085185) of Normal_Att_2's drops and BottomBreath. FBreath (20) and SwampSock (23) are NOT built
    //    this round: FBreath's ChaseDrop hit frame turns [ATTACKRECT] OFF in the same frame (미확인) and SwampSock's PULL APPENDAGE speed 2.0 2.0
    //    has no known unit (미확인) -- questions to the user.
    public partial class RaidSimulation
    {
        public static class DragonGrabRules
        {
            public const int StageNone = 0, StageCarry = 1, StageThrown = 2, StageFall = 3, StageHold = 4;
            public const float CarryX = 340f,
                CarryY = 1f,
                CarryZ = 10f,
                ThrowSpeedX = 5000f,
                ThrowSpeedZ = 2000f,
                WallRange = 120f,
                BounceX = 300f,
                BounceZ = 100f;
            public const int ReverseMs1 = 150, ReverseMs2 = 300;
            public const float Reverse0 = 90f, Reverse1 = 330f, Reverse2 = 320f;
            public const int RotateEndFlipMs = 310, EndThrowMs = 60;
        }

        public static class HismarWeRules
        {
            public const int CoolMs = 30000,
                InitCoolMs = 20000,
                ReadyMs = 2040,
                ReadyToFindMs = 1960,
                RotateMs = 450,
                RotateFlipMs = 310,
                StartMs = 2160,
                AirFromMs = 1080,
                StartToDownMs = 2080;
            public const int DownLandMs = 300, DownNextMs = 620, Slams = 4, GenEveryMs = 200, GenMax = 5, ExpHitMs = 240, ExpLifeMs = 1650;
            public const float MapW = 1567f, MapTop = 125f, MapBottom = 450f, GenX = 250f, GenY = 100f, Bonus = 60f;
            public static readonly short[] ExpBox = { -150, -60, -20, 300, 120, 230 };
            public const int SubReady = 0, SubRotate = 1, SubStart = 2, SubDown = 3;
        }

        public static class HismarFcRules
        {
            public const int CoolMs = 30000,
                InitCoolMs = 20000,
                StartMs = 1280,
                StartMoveMs = 560,
                WaitMs = 1700,
                WaitStopMs = 980,
                WaitToDownMs = 1540,
                RockFollowMs = 600,
                RockLifeMs = 2100;
            public const int DownMoveFrom = 340,
                DownMoveTo = 520,
                DownHitFrom = 520,
                DownHitTo = 660,
                DownObjHitMs = 660,
                DownDecideMs = 800,
                DownMs = 2280,
                SuccessMs = 440 + 2000 + 1200,
                HoldMs = 3500;
            public const float DummyLeftX = 150f,
                DummyRightX = 1250f,
                DummyY = 300f,
                StartSpeed = 350f,
                WaitSpeed = 450f,
                EdgeRange = 400f,
                MapRight = 1567f,
                Front = 400f,
                HitRange = 200f,
                HitYScale = 3.3f,
                HitZ = 300f,
                HoldX = 420f,
                HoldY = -25f,
                Bonus = 130f,
                DownBonus = 30f;
            public static readonly short[] DownBoxes =
            {
                -350,
                -40,
                0,
                700,
                80,
                50,
                -260,
                -80,
                0,
                520,
                160,
                50,
                -140,
                -110,
                0,
                280,
                220,
                50
            }; // z extent read as height 50 (미확인)
            public const int SubStart = 0, SubWait = 1, SubDown = 2, SubSuccess = 3;
        }

        public static class SpzLrRules
        {
            public const int CoolMs = 80000,
                InitCoolMs = 7500,
                StartMs = 1420,
                JumpFrom = 940,
                JumpTo = 1300,
                ReadyMs = 2620,
                LoopHitMs = 4320,
                LoopMs = 5760,
                PassMs = 1440,
                MidMs = 3740,
                MidWarnMs = 1060,
                MidHitMs = 2300;
            public const float EdgeOff = 250f, MapRight = 1770f, CentreX = 885f, CentreY = 230f, Bonus = 25f, MidRange = 800f, MidBonus = 70f;
            public static readonly short[] Box = { 541, -1000, -600, 1983, 2000, 1500 };
            public static readonly int[] ResetMs = { 0, 480, 960, 1280 }; // ATTACKRECT RESET at loop frames 0 / 3 / 6 / 8 (160 ms frames)
            public const int SubStart = 0, SubReady = 1, SubLoop = 2, SubMid = 3;
        }

        public static class SpzBbRules
        {
            public const int CoolMs = 80000,
                InitCoolMs = 7500,
                StartMs = 1980,
                SafeMs = 1540,
                LoopMs = 3000,
                RingEveryMs = 400,
                EndMs = 2760,
                ThornSweepMs = 580,
                SweepEveryMs = 80;
            public const float CrackX = 200f,
                CrackRange = 400f,
                CrackBonus = 70f,
                RingX = 120f,
                RingStep = 150f,
                RingMax = 2000f,
                RingYRate = .29f,
                Jitter = 30f,
                SweepStep = 100f;
            public const float MapLeft = 0f, MapRight = 1770f, MapCentre = 885f, MapTop = 0f, MapBottom = 460f, SafeRange = 150f;
            public const int SubStart = 0, SubLoop = 1, SubEnd = 2;
        }

        public static class SpzSwampRules
        {
            public const int StartMs = 780,
                LifeMs = 10000,
                EndMs = 1280,
                RearmMs = 500,
                DropMs = 500,
                DropHitMs = 40,
                ThornWarnMs = 1200,
                ThornHitMs = 620,
                ThornLifeMs = 1200 + 620 + 300;
            public const float Bonus = 70f, DropBonus = 75f, ThornBonus = 100f, MinGap = 120f, DropX = 550f, DropSpread = 200f, DropY = 150f;
            public static readonly short[] Box =
            {
                -72,
                -15,
                -23,
                147,
                30,
                47
            },
                DropBoxSmall = { -40, -15, 0, 80, 30, 39 },
                DropBoxBig = { -50, -15, 0, 100, 30, 45 },
                ThornBox = { -28, -15, -8, 69, 30, 272 };
        }
        public const int DragonActFlyCatch = 11, DragonActWideExp = 12, DragonActLRBreath = 14, DragonActBottomBreath = 15;
        public const string HismarHitWallThrow = "HismarWallHit",
            HismarHitWideExp = "HismarWideExpHit",
            HismarHitFlyCatch = "HismarFlyCatchHit",
            HismarHitFlyDown = "HismarFlyDownHit";
        public const string SpirazziHitLR = "SpirazziLRHit",
            SpirazziHitMid = "SpirazziMidHit",
            SpirazziHitCrack = "SpirazziBBCrackHit",
            SpirazziHitSwamp = "SpirazziSwampHit",
            SpirazziHitDrop = "SpirazziDropHit",
            SpirazziHitThorn = "SpirazziThornHit";
        // ---- state (scalars; checkpointed; display whitelist) ----
        public int DragonGrabMask, DragonGrabStage, DragonGrabTick, DragonGrabDir, DragonGrabs, HismarKoRotate;
        public float DragonGrabX, DragonGrabY, DragonGrabZ;
        public int HismarWeReady, HismarWeCount, HismarFcReady, HismarFcTarget = -1, HismarFcHit, HismarWes, HismarFcs;
        public float HismarGmX, HismarGmY, HismarFcDummyX, HismarFcFromX, HismarFcFromY;
        public int SpzLrReady,
            SpzBbReady,
            SpzGmArmed,
            SpzGmHitMask,
            SpzBbArmed,
            SpzBbHitMask,
            SpzGmWin,
            SpzGmWinMask,
            SpzGmRings,
            SpzBbPending,
            SpzLrs,
            SpzBbs,
            SpzGmEvades;
        public float SpzSafeX0, SpzSafeY0, SpzSafeX1, SpzSafeY1, SpzGmR, SpzGmX, SpzGmY;

        public static bool DragonGimmick21Kind(NabelObjectiveKind k) => k == NabelObjectiveKind.HismarWideExp
            || k == NabelObjectiveKind.SpirazziSwamp
            || k == NabelObjectiveKind.SpirazziDrop
            || k == NabelObjectiveKind.SpirazziThorn;

        public bool DragonGmUntargetable => InDragonBossRoom && BakalDragon == DragonRules.Hismar && DragonAction == DragonActWideExp &&
         (DragonSub == HismarWeRules.SubStart && DragonSubMs >= HismarWeRules.AirFromMs || DragonSub == HismarWeRules.SubDown && DragonSubMs < HismarWeRules.DownLandMs);

        void ResetDragonGimmicks21()
        {
            DragonGrabMask = DragonGrabStage = DragonGrabTick = DragonGrabDir = DragonGrabs = HismarKoRotate = 0;
            DragonGrabX = DragonGrabY = DragonGrabZ = 0;
            HismarWeReady = HismarWeCount = HismarFcReady = HismarFcHit = HismarWes = HismarFcs = 0;
            HismarFcTarget = -1;
            HismarGmX = HismarGmY = HismarFcDummyX = HismarFcFromX = HismarFcFromY = 0;
            SpzLrReady = SpzBbReady = SpzGmArmed = SpzGmHitMask = SpzBbArmed = SpzBbHitMask = SpzGmWin = SpzGmWinMask = SpzGmRings = SpzBbPending = SpzLrs = SpzBbs = SpzGmEvades = 0;
            SpzSafeX0 = SpzSafeY0 = SpzSafeX1 = SpzSafeY1 = SpzGmR = SpzGmX = SpzGmY = 0;
            ResetDragonGimmicks22(); // round 22
        }

        void DragonGimmick21InitCooltimes(int d)
        {
            if (d == DragonRules.Hismar)
            {
                HismarWeReady = TickIndex + DragonRules.Ticks(HismarWeRules.InitCoolMs);
                HismarFcReady = TickIndex + DragonRules.Ticks(HismarFcRules.InitCoolMs);
            }
            else if (d == DragonRules.Spirazzi)
            {
                SpzLrReady = TickIndex + DragonRules.Ticks(SpzLrRules.InitCoolMs);
                SpzBbReady = TickIndex + DragonRules.Ticks(SpzBbRules.InitCoolMs);
            }

            DragonGimmick22InitCooltimes(d); // round 22
        }

        static float Lerp01(int t, int a, int b) => t <= a ? 0f : t >= b ? 1f : (t - a) / (float)(b - a);

        bool CanBeHit(PlayerState p) => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom && p.Invulnerable <= 0f && !DragonHeld(p.Id);

        // ================= grab (KnockOut carry / throw, FlyCatch hold) =================
        public bool DragonHeld(int id) => DragonGrabStage != DragonGrabRules.StageNone
            && id >= 0
            && id < 31
            && (DragonGrabMask & (1 << id)) != 0;

        // the grabbed player's input: the grab blocks every action (GRAB ON), on the server and in the client's replay alike
        bool ConsumeDragonGrab(PlayerState p, PlayerCommand input)
        {
            if (!DragonHeld(p.Id) && !HismarPitHidden(p)) // 2026-12-09 restore round 6: a player hidden in a RoarFront pit is grabbed too (RaidSimulation.HismarPhase2.cs)
            {
                return false;
            }

            if (p.Job == CharacterJob.Muse && p.Muse.Mode != MusePerformanceMode.None)
            {
                CancelMuseMusic(p); // a grab cancels the grabbed character's action (as the Nabel grabs)
            }

            p.AttackTime = p.DashTime = p.LungeTime = 0;
            p.Running = false;
            CancelPlayerAction(p);
            return true;
        }

        void StartDragonGrab(PlayerState p, int stage)
        {
            if (DragonGrabStage != stage)
            {
                DragonGrabMask = 0;
                DragonGrabStage = stage;
                DragonGrabTick = TickIndex;
            }

            DragonGrabMask |= 1 << p.Id;
            DragonGrabs++;
            p.AttackTime = p.DashTime = p.LungeTime = 0;
            p.JumpHeight = p.JumpVelocity = 0;
            CancelPlayerAction(p);
        }

        void ReleaseDragonGrab()
        {
            if (DragonGrabStage == DragonGrabRules.StageNone)
            {
                return;
            }

            var g = CurrentDragonGeo;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if ((DragonGrabMask & (1 << p.Id)) == 0)
                {
                    continue;
                }

                if (InDragonBossRoom)
                {
                    p.Position = SnapWalkable(g, p.Position);
                }
            }

            DragonGrabMask = 0;
            DragonGrabStage = DragonGrabRules.StageNone;
            DragonGrabZ = 0;
        }

        // the nearest walkable point toward the map centre (the throw ends 120 px from the map end, outside the walkable grid)
        static Vector2 SnapWalkable(DragonGeo g, Vector2 w)
        {
            if (DragonRules.Walkable(g, w))
            {
                return w;
            }

            var p = DragonRules.Px(g, w);

            for (int k = 1; k <= 200; k++)
            {
                float x = p.x + (p.x < g.CentreX ? 16f : -16f) * k;
                float y = Math.Max(g.MinY, Math.Min(g.MaxY, p.y));
                var q = DragonRules.World(g, x, y);

                if (DragonRules.Walkable(g, q))
                {
                    return q;
                }

                var r = DragonRules.World(g, x, g.CentreY);

                if (DragonRules.Walkable(g, r))
                {
                    return r;
                }
            }

            return DragonRules.World(g, g.StartX, g.StartY);
        }

        void UpdateDragonGrab()
        {
            if (DragonGrabStage == DragonGrabRules.StageNone)
            {
                return;
            }

            if (!InDragonBossRoom || CurrentDragonDead || DragonAction == DragonActLast)
            {
                ReleaseDragonGrab();
                return;
            }

            var g = CurrentDragonGeo;
            var b = DragonRules.Px(g, Boss.Position);
            int ms = DragonRules.Ms(TickIndex - DragonGrabTick);

            switch (DragonGrabStage)
            {
                case DragonGrabRules.StageCarry:
                    { // DragonGrabX = offset along x (px, signed), carried with Hismar (MOVE PARENT WITH AXIS 1 1 1)
                        PlaceHeld(g, b.x + DragonGrabX, b.y + DragonGrabRules.CarryY, DragonGrabRules.CarryZ);
                        return;
                    }
                case DragonGrabRules.StageThrown:
                    {
                        DragonGrabX += DragonGrabDir * DragonGrabRules.ThrowSpeedX * FixedStep;
                        DragonGrabZ += DragonGrabRules.ThrowSpeedZ * FixedStep;
                        PlaceHeld(g, DragonGrabX, DragonGrabY, DragonGrabZ);

                        if (DragonGrabX >= g.MapW - DragonGrabRules.WallRange || DragonGrabX <= DragonGrabRules.WallRange)
                        { // IS END MAP RANGE 120 0 -> GRAB OFF + 109087030
                            DragonGrabStage = DragonGrabRules.StageFall;
                            DragonGrabTick = TickIndex;

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if ((DragonGrabMask & (1 << p.Id)) == 0)
                                {
                                    continue;
                                }

                                p.JumpHeight = DragonGrabZ / DragonRules.HeightPx;
                                p.JumpVelocity = DragonGrabRules.BounceZ / DragonRules.HeightPx;
                                p.JumpSpeedGravity = false;
                                p.Invulnerable = 0f;

                                if (p.Hp > 0)
                                {
                                    DragonHit(p, HismarKoRules.WallHitBonus, HismarHitWallThrow, 8);
                                }
                            }

                            Emit("HismarKnockOutWallHit", DragonRules.World(g, DragonGrabX, DragonGrabY), DragonGrabMask, -1);
                        }

                        return;
                    }
                case DragonGrabRules.StageFall:
                    { // THROWING SPEED -300 (away from the wall) until the player lands
                        bool any = false;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if ((DragonGrabMask & (1 << p.Id)) == 0)
                            {
                                continue;
                            }

                            if (p.JumpHeight > 0f || p.JumpVelocity > 0f)
                            {
                                any = true;
                                var q = DragonRules.Px(g, p.Position);
                                float x = Math.Max(0f, Math.Min(g.MapW, q.x - DragonGrabDir * DragonGrabRules.BounceX * FixedStep));
                                p.Position = DragonRules.World(g, x, q.y);
                            }
                        }

                        if (!any)
                        {
                            ReleaseDragonGrab();
                        }

                        return;
                    }
                case DragonGrabRules.StageHold:
                    { // FlyCatch: GRAB ON ROTATE 90 USE ORI YPOS, GRAB OFF at CHECK TIME 3500
                        PlaceHeld(g, DragonGrabX, DragonGrabY, 0f);

                        if (ms >= HismarFcRules.HoldMs)
                        {
                            Emit("HismarFlyCatchRelease", DragonRules.World(g, DragonGrabX, DragonGrabY), DragonGrabMask, -1);
                            ReleaseDragonGrab();
                        }

                        return;
                    }
            }
        }

        void PlaceHeld(DragonGeo g, float x, float y, float z)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if ((DragonGrabMask & (1 << p.Id)) == 0)
                {
                    continue;
                }

                if (p.Hp <= 0 || p.Departed)
                {
                    DragonGrabMask &= ~(1 << p.Id);
                    continue;
                }

                p.Position = DragonRules.World(g, x, y);
                p.JumpHeight = z / DragonRules.HeightPx;
                p.JumpVelocity = 0f;
                p.Invulnerable = Math.Max(p.Invulnerable, FixedStep * 2);
                p.StunTime = 0;
            }

            if (DragonGrabMask == 0)
            {
                DragonGrabStage = DragonGrabRules.StageNone;
            }
        }

        // KnockOutMove ON ATTACK SUCCESS (called from StepHismarKnockOut)
        void HismarKnockOutCatch(PlayerState p)
        {
            StartDragonGrab(p, DragonGrabRules.StageCarry);
            DragonGrabX = DragonFacing * DragonGrabRules.CarryX;
            DragonGrabDir = DragonFacing;
            PlaceHeld(
                CurrentDragonGeo,
                DragonRules.Px(CurrentDragonGeo, Boss.Position).x + DragonGrabX,
                DragonRules.Px(CurrentDragonGeo, Boss.Position).y + DragonGrabRules.CarryY,
                DragonGrabRules.CarryZ);
        }

        // KnockOutRotateEnd: Reverse.act on the grab object (offsets relative to the object, in its reversed direction)
        void HismarKoReverseStep(int t, int prevT)
        {
            if (DragonGrabStage != DragonGrabRules.StageCarry)
            {
                return;
            }

            float add = 0f;
            int nd = -DragonGrabDir;

            if (prevT < 0)
            {
                add += DragonGrabRules.Reverse0;
            }

            if (prevT < DragonGrabRules.ReverseMs1 && t >= DragonGrabRules.ReverseMs1)
            {
                add += DragonGrabRules.Reverse1;
            }

            if (prevT < DragonGrabRules.ReverseMs2 && t >= DragonGrabRules.ReverseMs2)
            {
                add += DragonGrabRules.Reverse2;
            }

            DragonGrabX += nd * add;
        }

        // KnockOutEnd frame 1: Throw.act
        void HismarKoThrow()
        {
            if (DragonGrabStage != DragonGrabRules.StageCarry)
            {
                return;
            }

            var g = CurrentDragonGeo;
            var b = DragonRules.Px(g, Boss.Position);
            DragonGrabX = b.x + DragonGrabX;
            DragonGrabY = b.y + DragonGrabRules.CarryY;
            DragonGrabZ = DragonGrabRules.CarryZ;
            DragonGrabDir = HismarKoRotate != 0 ? DragonFacing : DragonGrabDir; // the reversed object flies the new way
            DragonGrabStage = DragonGrabRules.StageThrown;
            DragonGrabTick = TickIndex;
            Emit("HismarKnockOutThrow", DragonRules.World(g, DragonGrabX, DragonGrabY), DragonGrabDir, -1);
        }

        // ================= Hismar WideExplosion =================
        bool TryStartHismarWideExp()
        {
            if (TickIndex < HismarWeReady)
            {
                return false;
            }

            SetDragonAction(DragonActWideExp);
            SetDragonSub(HismarWeRules.SubReady);
            HismarWeReady = TickIndex + DragonRules.Ticks(HismarWeRules.CoolMs);
            HismarWeCount = 0;
            HismarWes++;
            Emit("HismarWideExplosionReady", Boss.Position, DragonFacing, -1);
            return true;
        }

        void HismarWeFind()
        { // WideExplosionFind: X = 1567/6*(2r+1), Y = 125 + 325/6*(2r+1), r = randomRange(0, 2) (inclusive read)
            int rx = (int)(NextRandom() % 3), ry = (int)(NextRandom() % 3);
            HismarGmX = HismarWeRules.MapW / 6f * (2 * rx + 1);
            HismarGmY = HismarWeRules.MapTop + (HismarWeRules.MapBottom - HismarWeRules.MapTop) / 6f * (2 * ry + 1);
            float c = CurrentDragonGeo.MapW * .5f; // mapCenterX() (미확인 = width / 2)
            bool rot = HismarGmX > c && DragonFacing == 1 || HismarGmX < c && DragonFacing == -1;
            SetDragonSub(rot ? HismarWeRules.SubRotate : HismarWeRules.SubStart);

            if (!rot)
            {
                HismarWeBeginStart();
            }
        }

        void HismarWeBeginStart()
        {
            HismarWeCount++;
            Emit("HismarWideExplosionStart", DragonRules.World(CurrentDragonGeo, HismarGmX, HismarGmY), DragonFacing * HismarWeCount, -1);
        }

        void StepHismarWideExp()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case HismarWeRules.SubReady:
                    {
                        int e = TickIndex - DragonSubTick - DragonRules.Ticks(HismarBerserkRules.WeReadyFromMs);

                        if (e > 0 && e % DragonRules.Ticks(HismarBerserkRules.CheckMs) == 0 && t < HismarBerserkRules.WeReadyToMs)
                        {
                            HismarFeedAll(HismarBerserkRules.WeReadyAdd);
                        }
                    } // wideexplosionready.act trigger 2 (frames 3..11), CHECK TIME 100 -> +100
                    if (t >= HismarWeRules.ReadyToFindMs)
                    {
                        HismarWeFind();
                    }

                    return;
                case HismarWeRules.SubRotate:
                    if (t >= HismarWeRules.RotateFlipMs)
                    {
                        DragonFacing = -DragonFacing;
                        SetDragonSub(HismarWeRules.SubStart);
                        HismarWeBeginStart();
                    }
                    return;
                case HismarWeRules.SubStart:
                    if (t >= HismarWeRules.StartToDownMs)
                    {
                        SetDragonSub(HismarWeRules.SubDown);
                        Boss.Position = DragonRules.World(g, HismarGmX, HismarGmY);
                    }
                    return;
                case HismarWeRules.SubDown:
                    if (DragonSubTick + DragonRules.Ticks(HismarWeRules.DownLandMs) == TickIndex)
                    { // frame 1: the generator (centre now, then every 200 ms)
                        var o = SpawnDragonObject(NabelObjectiveKind.HismarWideExp, Boss.Position, 0);
                        o.Variant = 1;
                        o.Counter = 0;
                        o.State = 0;
                        o.Progress = 0; // Variant 1 = generator
                        HismarGpWideExplosion(new Vector2(
                            HismarGmX,
                            HismarGmY)); // frame 1: 8 x HismarWideExplosion_Area (RaidSimulation.HismarBerserk.cs)
                        SpawnWideExp(HismarGmX, HismarGmY);
                        Emit("HismarWideExplosionDown", Boss.Position, HismarWeCount, -1);
                    }
                    if (t >= HismarWeRules.DownNextMs)
                    {
                        if (HismarWeCount >= HismarWeRules.Slams)
                        {
                            SetDragonAction(DragonActStay);
                            DragonNextThink = TickIndex;
                        }
                        else
                        {
                            HismarWeFind();
                        }
                    }
                    return;
            }
        }

        void SpawnWideExp(float x, float y)
        {
            var o = SpawnDragonObject(NabelObjectiveKind.HismarWideExp, DragonRules.World(CurrentDragonGeo, x, y), 0);
            o.Variant = 0;
            o.Counter = 0;
        }

        void UpdateHismarWideExp()
        {
            var g = CurrentDragonGeo;
            bool dead = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.HismarWideExp)
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.SpawnTick);

                if (o.Variant == 1)
                { // HismarWideExplosionGenerator: CHECK TIME 200 -> count + 1 -> X +- 250c (inside), Y +- 100c (one step past top / bottom allowed); count >= 5 -> destroy
                    int due = ms / HismarWeRules.GenEveryMs;
                    var c0 = DragonRules.Px(g, o.Position);

                    while (o.Progress < due && o.Progress < HismarWeRules.GenMax)
                    {
                        o.Progress++;
                        int c = o.Progress;

                        if (c0.x + HismarWeRules.GenX * c <= HismarWeRules.MapW)
                        {
                            SpawnWideExp(c0.x + HismarWeRules.GenX * c, c0.y);
                        }

                        if (c0.x - HismarWeRules.GenX * c > 0f)
                        {
                            SpawnWideExp(c0.x - HismarWeRules.GenX * c, c0.y);
                        }

                        if (c0.y - HismarWeRules.GenY * c >= HismarWeRules.MapTop - HismarWeRules.GenY)
                        {
                            SpawnWideExp(c0.x, c0.y - HismarWeRules.GenY * c);
                        }

                        if (c0.y + HismarWeRules.GenY * c < HismarWeRules.MapBottom + HismarWeRules.GenY)
                        {
                            SpawnWideExp(c0.x, c0.y + HismarWeRules.GenY * c);
                        }
                    }

                    if (o.Progress >= HismarWeRules.GenMax)
                    {
                        o.Active = false;
                        dead = true;
                    }

                    continue;
                }

                if (ms < HismarWeRules.ExpHitMs)
                {
                    var c = DragonRules.Px(g, o.Position); // WideExplosionBottom_00 frame 0 ATTACK BOX, one hit per player
                    for (int k = 0; k < Players.Count; k++)
                    {
                        var p = Players[k];
                        int bit = 1 << p.Id;

                        if ((o.Counter & bit) != 0 || !CanBeHit(p))
                        {
                            continue;
                        }

                        if (DragonBoxTouches(p, c, 1, HismarWeRules.ExpBox, -1))
                        {
                            o.Counter |= bit;
                            DragonHit(p, HismarWeRules.Bonus, HismarHitWideExp, o.Id);
                        }
                    }
                }

                if (ms >= HismarWeRules.ExpLifeMs)
                {
                    o.Active = false;
                    dead = true;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && o.Kind == NabelObjectiveKind.HismarWideExp);
            }
        }

        // ================= Hismar FlyCatch =================
        bool TryStartHismarFlyCatch()
        {
            if (TickIndex < HismarFcReady)
            {
                return false;
            }

            SetDragonAction(DragonActFlyCatch);
            SetDragonSub(HismarFcRules.SubStart);
            HismarFcReady = TickIndex + DragonRules.Ticks(HismarFcRules.CoolMs);
            HismarFcHit = 0;
            HismarFcTarget = -1;
            HismarFcs++;
            HismarFcDummyX = DragonFacing < 0
                ? HismarFcRules.DummyRightX
                : HismarFcRules.DummyLeftX; // FlyCatch_Dummy (1250, 300) facing -1, (150, 300) facing +1
            Emit("HismarFlyCatchStart", Boss.Position, DragonFacing, -1);
            return true;
        }

        void MoveBossToward(float x, float y, float speed)
        {
            var g = CurrentDragonGeo;
            var a = DragonRules.Px(g, Boss.Position);
            float dx = x - a.x, dy = y - a.y, l = (float)Math.Sqrt(dx * dx + dy * dy), s = speed * FixedStep;

            if (l <= s)
            {
                Boss.Position = DragonRules.World(g, x, y);
                return;
            }

            Boss.Position = DragonRules.World(g, a.x + dx / l * s, a.y + dy / l * s);
        }

        void StepHismarFlyCatch()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case HismarFcRules.SubStart:
                    if (t >= HismarFcRules.StartMoveMs)
                    {
                        MoveBossToward(HismarFcDummyX, HismarFcRules.DummyY, HismarFcRules.StartSpeed);
                    }

                    if (t >= HismarFcRules.StartMs)
                    {
                        SetDragonSub(HismarFcRules.SubWait); // FlyCatchWait frame 0: RockOn on a random character
                        int n = 0;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                            {
                                n++;
                            }
                        }

                        if (n == 0)
                        {
                            SetDragonAction(DragonActStay);
                            DragonNextThink = TickIndex;
                            return;
                        }

                        int pick = (int)(NextRandom() % (uint)n);

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                            {
                                if (pick == 0)
                                {
                                    HismarFcTarget = p.Id;
                                    var q = DragonRules.Px(g, p.Position);
                                    HismarGmX = q.x;
                                    HismarGmY = q.y;
                                    break;
                                }

                                pick--;
                            }
                        }

                        Emit("HismarFlyCatchRockOn", DragonRules.World(g, HismarGmX, HismarGmY), 0, HismarFcTarget);
                    }
                    return;
                case HismarFcRules.SubWait:
                    {
                        if (t < HismarFcRules.RockFollowMs)
                        {
                            var p = PlayerOf(HismarFcTarget);

                            if (p != null && p.Hp > 0 && !p.Departed)
                            {
                                var q = DragonRules.Px(g, p.Position);
                                HismarGmX = q.x;
                                HismarGmY = q.y;
                            }
                        } // REMOVE MOVE PARENT at 600 ms
                        if (t < HismarFcRules.WaitStopMs)
                        {
                            MoveBossToward(HismarFcDummyX, HismarFcRules.DummyY, HismarFcRules.WaitSpeed);
                        }

                        if (t >= HismarFcRules.WaitToDownMs)
                        {
                            SetDragonSub(HismarFcRules.SubDown);

                            // FlyCatchDown frame 0: facing +1 and RockOn x < map_left_x + 400, or facing -1 and x > map_right_x - 400 -> the boss turns around
                            if (DragonFacing > 0 && HismarGmX < HismarFcRules.EdgeRange
                                || DragonFacing < 0 && HismarGmX > HismarFcRules.MapRight - HismarFcRules.EdgeRange)
                            {
                                DragonFacing = -DragonFacing;
                            }

                            var a = DragonRules.Px(g, Boss.Position);
                            HismarFcFromX = a.x;
                            HismarFcFromY = a.y;
                            Emit("HismarFlyCatchDown", Boss.Position, DragonFacing, HismarFcTarget);
                        }

                        return;
                    }
                case HismarFcRules.SubDown:
                    {
                        if (t >= HismarFcRules.DownMoveFrom)
                        {
                            float f = Lerp01(
                                t,
                                HismarFcRules.DownMoveFrom,
                                HismarFcRules.DownMoveTo); // onto RockOn with offset -400 (dir-relative), f2..7 (frame 7 end read as 520 ms)
                            float tx = HismarGmX - DragonFacing * HismarFcRules.Front, ty = HismarGmY;
                            Boss.Position = DragonRules.World(
                                g,
                                HismarFcFromX + (tx - HismarFcFromX) * f,
                                HismarFcFromY + (ty - HismarFcFromY) * f);
                        }

                        if (DragonSubTick + DragonRules.Ticks(HismarFcRules.DownHitFrom) == TickIndex)
                        {
                            HismarGpRing(DragonRules.Px(
                                g,
                                Boss.Position)); // frame 9 (520 ms): 22 x GaugePlusArea (RaidSimulation.HismarBerserk.cs)
                        }

                        if (t >= HismarFcRules.DownHitFrom && t < HismarFcRules.DownHitTo && HismarFcHit == 0)
                        { // trigger 11: distance(bossX + 400 dir, y * 3.3) <= 200, z <= 300
                            var a = DragonRules.Px(g, Boss.Position);
                            float cx = a.x + DragonFacing * HismarFcRules.Front;

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (!CanBeHit(p))
                                {
                                    continue;
                                }

                                var q = DragonRules.Px(g, p.Position);
                                float dx = q.x - cx, dy = (q.y - a.y) * HismarFcRules.HitYScale;

                                if (dx * dx + dy * dy > HismarFcRules.HitRange * HismarFcRules.HitRange
                                    || p.JumpHeight * DragonRules.HeightPx > HismarFcRules.HitZ)
                                {
                                    continue;
                                }

                                HismarFcHit |= 1 << p.Id;
                                DragonHit(p, HismarFcRules.Bonus, HismarHitFlyCatch, 9);
                                StartDragonGrab(p, DragonGrabRules.StageHold);
                                DragonGrabX = a.x + DragonFacing * HismarFcRules.HoldX;
                                DragonGrabY = a.y + HismarFcRules.HoldY; // teleported to (bossX + 420 dir, bossY - 25)
                                Emit("HismarFlyCatchGrab", p.Position, 0, p.Id);
                            }
                        }

                        if (DragonSubTick + DragonRules.Ticks(HismarFcRules.DownObjHitMs) == TickIndex)
                        { // HismarFlyCatchDown 109107775 at the RockOn: frame 0 boxes (bonus 30, down)
                            var c = new Vector2(HismarGmX, HismarGmY);

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (!CanBeHit(p))
                                {
                                    continue;
                                }

                                if (DragonBoxTouches(p, c, 1, HismarFcRules.DownBoxes, -1))
                                {
                                    DragonHit(p, HismarFcRules.DownBonus, HismarHitFlyDown, 10);
                                }
                            }

                            Emit("HismarFlyCatchImpact", DragonRules.World(g, HismarGmX, HismarGmY), 0, -1);
                        }

                        if (t >= HismarFcRules.DownDecideMs && HismarFcHit != 0)
                        {
                            SetDragonSub(HismarFcRules.SubSuccess);
                            HismarGpFlyCatchSuccess();
                            Emit("HismarFlyCatchSuccess", Boss.Position, HismarFcHit, -1);
                            return;
                        }

                        if (t >= HismarFcRules.DownMs)
                        {
                            SetDragonAction(DragonActStay);
                            DragonNextThink = TickIndex;
                        } // no end behavior in the data: stand when the ANI ends (미확인)
                        return;
                    }
                case HismarFcRules.SubSuccess:
                    if (t >= HismarFcRules.SuccessMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return; // SuccessStart 440 + Loop 2000 + End 1200
            }
        }

        // ================= Spirazzi LRBreath =================
        bool TryStartSpirazziLR()
        {
            if (TickIndex < SpzLrReady)
            {
                return false;
            }

            SetDragonAction(DragonActLRBreath);
            SetDragonSub(SpzLrRules.SubStart);
            SpzLrReady = TickIndex + DragonRules.Ticks(SpzLrRules.CoolMs);
            SpzLrs++;
            var a = DragonRules.Px(CurrentDragonGeo, Boss.Position);
            SpzGmX = a.x;
            SpzGmY = a.y;
            SpzGmHitMask = 0;
            SpzGmArmed = 0;
            SpzGmWin = -1;
            SpzGmWinMask = 0;
            Emit("SpirazziLRBreath", Boss.Position, DragonFacing, -1);
            return true;
        }

        void StepSpirazziLR()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case SpzLrRules.SubStart:
                    { // Back_Jump: parabola f3..5 to x right-250 (facing left) / left+250, y map_center_y
                        float tx = DragonFacing < 0 ? SpzLrRules.MapRight - SpzLrRules.EdgeOff : SpzLrRules.EdgeOff;
                        float f = Lerp01(t, SpzLrRules.JumpFrom, SpzLrRules.JumpTo);
                        Boss.Position = DragonRules.World(g, SpzGmX + (tx - SpzGmX) * f, SpzGmY + (SpzLrRules.CentreY - SpzGmY) * f);

                        if (t >= SpzLrRules.StartMs)
                        {
                            SetDragonSub(SpzLrRules.SubReady);
                            int armed = 0;

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                                {
                                    armed |= 1 << p.Id;
                                }
                            }

                            SpzGmArmed = armed;
                            Emit("SpirazziLRBreathReady", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                case SpzLrRules.SubReady:
                    if (t >= SpzLrRules.ReadyMs)
                    {
                        SetDragonSub(SpzLrRules.SubLoop);
                        Emit("SpirazziLRBreathLoop", Boss.Position, DragonFacing, -1);
                    }
                    return;
                case SpzLrRules.SubLoop:
                    {
                        if (t < SpzLrRules.LoopHitMs)
                        {
                            int pass = t / SpzLrRules.PassMs, inP = t % SpzLrRules.PassMs, w = 0;

                            for (int k = 0; k < SpzLrRules.ResetMs.Length; k++)
                            {
                                if (inP >= SpzLrRules.ResetMs[k])
                                {
                                    w = k;
                                }
                            }

                            w += pass * 4;

                            if (w != SpzGmWin)
                            {
                                SpzGmWin = w;
                                SpzGmWinMask = 0;
                            }

                            var s = DragonRules.Px(g, Boss.Position);

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];
                                int bit = 1 << p.Id;

                                if ((SpzGmWinMask & bit) != 0 || !CanBeHit(p))
                                {
                                    continue;
                                }

                                if (DragonBoxTouches(p, s, DragonFacing, SpzLrRules.Box, -1))
                                {
                                    SpzGmWinMask |= bit;
                                    SpzGmHitMask |= bit;
                                    DragonHit(p, SpzLrRules.Bonus, SpirazziHitLR, 11);
                                }
                            }
                        }

                        if (t >= SpzLrRules.LoopMs)
                        {
                            // GIMMICK SUCCESS (PROJECT RULE, 공략 가속 KindSpirazziLR): somebody was in the room when the warning appeared and the breath hit nobody
                            if (SpzGmHitMask == 0 && SpzGmArmed != 0)
                            {
                                SpzGmEvades++;
                                Emit("SpirazziLRBreathEvade", Boss.Position, SpzGmArmed, -1);
                                GrantBakalAccel(BakalAccelRules.KindSpirazziLR);
                            }

                            SetDragonSub(SpzLrRules.SubMid);
                            Emit("SpirazziMidJump", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                case SpzLrRules.SubMid:
                    { // ETC/6_MidJump (Glider.ani 3740 ms): f7 warning 1600 at Mid_Pos (map centre), f15 Damage_Pos radius 800 (Pressure_Hit)
                        if (DragonSubTick + DragonRules.Ticks(SpzLrRules.MidHitMs) == TickIndex)
                        {
                            var c = new Vector2(SpzLrRules.CentreX, SpzLrRules.CentreY);

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (!CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= SpirazziBreathRules.Z)
                                {
                                    continue;
                                }

                                if (SkasaRules.Distance(DragonRules.Px(g, p.Position), c) < SpzLrRules.MidRange)
                                {
                                    DragonHit(p, SpzLrRules.MidBonus, SpirazziHitMid, 12);
                                }
                            }

                            Emit("SpirazziMidJumpHit", DragonRules.World(g, SpzLrRules.CentreX, SpzLrRules.CentreY), 0, -1);
                        }

                        if (t >= SpzLrRules.MidMs)
                        {
                            SetDragonAction(DragonActStay);
                            DragonNextThink = TickIndex;
                        } // frame 23's Spin is main-pattern only; stand at the ANI end (미확인)
                        return;
                    }
            }
        }

        // ================= Spirazzi BottomBreath + poison swamps =================
        bool TryStartSpirazziBB()
        {
            if (TickIndex < SpzBbReady)
            {
                return false;
            }

            SetDragonAction(DragonActBottomBreath);
            SetDragonSub(SpzBbRules.SubStart);
            SpzBbReady = TickIndex + DragonRules.Ticks(SpzBbRules.CoolMs);
            SpzBbs++;
            SpzBbHitMask = 0;
            SpzBbArmed = 0;
            SpzGmRings = 0;
            SpzGmR = 0;
            SpzBbPending = 0;
            var c = DragonPoint(SpzBbRules.CrackX, 0f);
            SpzGmX = c.x;
            SpzGmY = c.y; // warning circle 800 at PARENT 200
            Emit("SpirazziBottomBreath", c, DragonFacing, -1);
            return true;
        }

        void StepSpirazziBB()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case SpzBbRules.SubStart:
                    if (DragonSubTick + DragonRules.Ticks(SpzBbRules.SafeMs) == TickIndex)
                    {
                        // two SafeZones: randomRange(map_left, center - left) / randomRange(center, right - center), y randomRange(top, bot - top) -- read as (min, max)
                        SpzSafeX0 = RandRange(SpzBbRules.MapLeft, SpzBbRules.MapCentre - SpzBbRules.MapLeft);
                        SpzSafeY0 = RandRange(SpzBbRules.MapTop, SpzBbRules.MapBottom - SpzBbRules.MapTop);
                        SpzSafeX1 = RandRange(SpzBbRules.MapCentre, SpzBbRules.MapRight - SpzBbRules.MapCentre);
                        SpzSafeY1 = RandRange(SpzBbRules.MapTop, SpzBbRules.MapBottom - SpzBbRules.MapTop);
                        int armed = 0;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                            {
                                armed |= 1 << p.Id;
                            }
                        }

                        SpzBbArmed = armed;

                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.SpirazziSwamp && o.State < 2)
                            {
                                o.State = 2;
                                o.StateStartTick = TickIndex;
                            }
                        } // every swamp -> End
                        var c = DragonPoint(SpzBbRules.CrackX, 0f);
                        var cp = DragonRules.Px(g, c);
                        SpzGmX = c.x;
                        SpzGmY = c.y; // PressureCrack ARG 800 -> Damage_Pos radius 400
                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (!CanBeHit(p) || p.JumpHeight * DragonRules.HeightPx >= SpirazziBreathRules.Z)
                            {
                                continue;
                            }

                            if (SkasaRules.Distance(DragonRules.Px(g, p.Position), cp) < SpzBbRules.CrackRange)
                            {
                                SpzBbHitMask |= 1 << p.Id;
                                DragonHit(p, SpzBbRules.CrackBonus, SpirazziHitCrack, 13);
                            }
                        }

                        Emit("SpirazziBottomBreathCrack", c, 0, -1);
                    }
                    if (t >= SpzBbRules.StartMs)
                    {
                        SetDragonSub(SpzBbRules.SubLoop);
                        var c = DragonPoint(SpzBbRules.RingX, 0f);
                        SpzGmX = c.x;
                        SpzGmY = c.y;
                        SpzGmR = 0;
                        SpzGmRings = 0;
                    } // BreathSwamp at PARENT 120
                    return;
                case SpzBbRules.SubLoop:
                    BbRings(t);
                    if (t >= SpzBbRules.LoopMs)
                    {
                        SetDragonSub(SpzBbRules.SubEnd);
                        SpzSafeX0 = SpzSafeY0 = SpzSafeX1 = SpzSafeY1 = -9999f;
                        Emit("SpirazziBottomBreathEnd", Boss.Position, 0, -1);
                    } // End ON SET destroys the SafeZones
                    return;
                case SpzBbRules.SubEnd:
                    if (t < SpzBbRules.ThornSweepMs)
                    {
                        BbRings(SpzBbRules.LoopMs + t);
                    }
                    else
                    { // f2: BreathSwamp -> Thorn: CHECK TIME 80, cur_dist + 100 (<= 2000); swamps closer -> End_Thorn (a tail thorn each)
                        int steps = (t - SpzBbRules.ThornSweepMs) / SpzBbRules.SweepEveryMs;
                        float r = Math.Min(SpzBbRules.RingMax + SpzBbRules.SweepStep, steps * SpzBbRules.SweepStep);

                        if (r > SpzGmR)
                        {
                            SpzGmR = r;
                            var c = DragonRules.Px(g, new Vector2(SpzGmX, SpzGmY));

                            for (int i = 0; i < EldirObjects.Count; i++)
                            {
                                var o = EldirObjects[i];

                                if (!o.Active || o.Kind != NabelObjectiveKind.SpirazziSwamp || o.State >= 2 || o.Variant != 1)
                                {
                                    continue;
                                }

                                if (SkasaRules.Distance(DragonRules.Px(g, o.Position), c) < r)
                                {
                                    o.State = 3;
                                    o.StateStartTick = TickIndex;
                                    var th = SpawnDragonObject(NabelObjectiveKind.SpirazziThorn, o.Position, 0);
                                    th.Variant = 1;
                                    th.Counter = 0;
                                }
                            }
                        }

                        SpzBbPending = 1;
                    }
                    if (t >= SpzBbRules.EndMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return;
            }
        }

        float RandRange(float a, float b)
        {
            if (b <= a)
            {
                return a;
            }

            return a + (NextRandom() % (uint)((int)(b - a) + 1));
        }

        void BbRings(int t)
        { // BreathSwamp_Basic: CHECK TIME 400 -> cur_dist + 150 -> CREATE PASSIVEOBJECT CIRCLE 10 + random(3) swamps, Y AXIS RATE .29, EACH CREATE POS RANDOM 30 30
            int due = t / SpzBbRules.RingEveryMs;
            var g = CurrentDragonGeo;
            var c = DragonRules.Px(g, new Vector2(SpzGmX, SpzGmY));

            while (SpzGmRings < due)
            {
                SpzGmRings++;
                float r = SpzGmRings * SpzBbRules.RingStep;

                if (r > SpzBbRules.RingMax)
                {
                    break;
                }

                int n = 10 + (int)(NextRandom() % 3);

                for (int k = 0; k < n; k++)
                {
                    double ang = 2 * Math.PI * k / n; // first angle 0 (미확인)
                    float jx = (NextRandom() % 61) - 30f, jy = (NextRandom() % 61) - 30f;
                    float x = c.x + (float)Math.Cos(ang) * r + jx, y = c.y + (float)Math.Sin(ang) * r * SpzBbRules.RingYRate + jy;
                    var w = DragonRules.World(g, x, y);

                    if (!DragonRules.Walkable(g, w))
                    {
                        continue; // MOVABLE POS ONLY
                    }

                    TrySpawnSwamp(w, 1);
                }
            }
        }

        // bigpoisonswamp_basic LIMIT 1: another swamp within (1, 120) or a SafeZone within 150 -> the new swamp destroys itself
        void TrySpawnSwamp(Vector2 w, int variant)
        {
            var g = CurrentDragonGeo;
            var q = DragonRules.Px(g, w);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.SpirazziSwamp || o.State >= 2)
                {
                    continue;
                }

                float d = SkasaRules.Distance(DragonRules.Px(g, o.Position), q);

                if (d > 1f && d < SpzSwampRules.MinGap)
                {
                    return;
                }
            }

            if (DragonAction == DragonActBottomBreath
                && (SkasaRules.Distance(
                    new Vector2(SpzSafeX0, SpzSafeY0),
                    q) < SpzBbRules.SafeRange || SkasaRules.Distance(new Vector2(SpzSafeX1, SpzSafeY1), q) < SpzBbRules.SafeRange))
            {
                return;
            }

            var s = SpawnDragonObject(NabelObjectiveKind.SpirazziSwamp, w, 0);
            s.Variant = variant;
            s.State = 0;
            s.Counter = 0;
            s.NextActionTick = 0;
        }

        // Normal_Att_2 frame 5: 4 drops (109085181 + random(2)) to (x -+ 550 - random(400) + 200, y - (random(300) - 150)) in front, each a swamp (create_swamp 100)
        void SpirazziAtt2Drops()
        {
            var g = CurrentDragonGeo;
            var a = DragonRules.Px(g, Boss.Position);

            for (int k = 0; k < 4; k++)
            {
                uint big = NextRandom() % 2;
                float x = a.x + DragonFacing * SpzSwampRules.DropX - (NextRandom() % 400) + SpzSwampRules.DropSpread,
                    y = a.y - ((NextRandom() % 300) - SpzSwampRules.DropY);
                var o = SpawnDragonObject(NabelObjectiveKind.SpirazziDrop, DragonRules.World(g, x, y), DragonFacing);
                o.Variant = (int)big;
                o.Anchor = Boss.Position;
                o.Counter = 0;
            }

            Emit("SpirazziPoisonDrops", Boss.Position, DragonFacing, -1);
        }

        void UpdateSpirazziSwamps()
        {
            UpdateSpirazziSock(); // round 22
            var g = CurrentDragonGeo;
            bool dead = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.SpirazziDrop)
                {
                    int ms = DragonRules.Ms(TickIndex - o.SpawnTick);

                    if (ms < SpzSwampRules.DropMs)
                    {
                        continue;
                    }

                    if (o.State == 0)
                    {
                        o.State = 1;
                        o.StateStartTick = TickIndex;
                        Emit("SpirazziDropLand", o.Position, o.Variant, -1);
                        var w = DragonRules.Walkable(g, o.Position) ? o.Position : SnapWalkable(g, o.Position);
                        o.Position = w;
                        TrySpawnSwamp(w, 0);
                    } // FIND MOVABLE POS; create_swamp 100 %
                    if (DragonRules.Ms(TickIndex - o.StateStartTick) < SpzSwampRules.DropHitMs)
                    {
                        var c = DragonRules.Px(g, o.Position);

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || !CanBeHit(p))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, c, 1, o.Variant == 1 ? SpzSwampRules.DropBoxBig : SpzSwampRules.DropBoxSmall, -1))
                            {
                                o.Counter |= bit;
                                DragonHit(p, SpzSwampRules.DropBonus, SpirazziHitDrop, o.Id);
                            }
                        }
                    }
                    else
                    {
                        o.Active = false;
                        dead = true;
                    }

                    continue;
                }

                if (o.Kind == NabelObjectiveKind.SpirazziThorn)
                {
                    if (o.Variant == 2)
                    {
                        continue; // round 22: the SwampSock thorn summon (RaidSimulation.DragonGimmicks22.cs)
                    }

                    int ms = DragonRules.Ms(TickIndex - o.SpawnTick); // tail thorn: warning 150 for 1200 ms, then the box for 620 ms (one hit)
                    if (ms >= SpzSwampRules.ThornWarnMs && ms < SpzSwampRules.ThornWarnMs + SpzSwampRules.ThornHitMs)
                    {
                        var c = DragonRules.Px(g, o.Position);

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];
                            int bit = 1 << p.Id;

                            if ((o.Counter & bit) != 0 || !CanBeHit(p))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, c, 1, o.Variant == 3 ? SpzSsRules.SmallThornBox : SpzSwampRules.ThornBox, -1))
                            {
                                o.Counter |= bit;

                                if (o.Variant == 1)
                                {
                                    SpzBbHitMask |= bit;
                                }

                                DragonHit(p, SpzSwampRules.ThornBonus, SpirazziHitThorn, o.Id);
                            }
                        }
                    }

                    if (ms >= SpzSwampRules.ThornLifeMs)
                    {
                        o.Active = false;
                        dead = true;
                    }

                    continue;
                }

                if (o.Kind != NabelObjectiveKind.SpirazziSwamp)
                {
                    continue;
                }

                int age = DragonRules.Ms(TickIndex - o.StateStartTick);

                if (o.State == 0 && age >= SpzSwampRules.StartMs)
                {
                    o.State = 1;
                    o.StateStartTick = TickIndex;
                    continue;
                }

                if (o.State == 1 || o.State == 4)
                { // round 22: 4 = Loop_Sock (moving to the SwampSock manager, still hitting; its own CHECK TIME 10000)
                    if (age >= SpzSwampRules.LifeMs)
                    {
                        o.State = 2;
                        o.StateStartTick = TickIndex;
                        continue;
                    } // CHECK TIME 10000 -> End
                    if (TickIndex >= o.NextActionTick)
                    {
                        var c = DragonRules.Px(g, o.Position);
                        bool hit = false;

                        for (int k = 0; k < Players.Count; k++)
                        {
                            var p = Players[k];

                            if (!CanBeHit(p))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, c, 1, SpzSwampRules.Box, -1))
                            {
                                hit = true;

                                if (o.Variant == 1)
                                {
                                    SpzBbHitMask |= 1 << p.Id;
                                }

                                DragonHit(p, SpzSwampRules.Bonus, SpirazziHitSwamp, o.Id);
                            }
                        }

                        if (hit)
                        {
                            o.NextActionTick = TickIndex + DragonRules.Ticks(SpzSwampRules.RearmMs);
                        }
                    } // ON ATTACK SUCCESS -> ATTACKRECT RESET 500 ms later (the OBJECT SCALE shrink is not applied, 미확인)
                    continue;
                }

                if (age >= SpzSwampRules.EndMs)
                {
                    o.Active = false;
                    dead = true;
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active
                    && (o.Kind == NabelObjectiveKind.SpirazziSwamp || o.Kind == NabelObjectiveKind.SpirazziDrop || o.Kind == NabelObjectiveKind.SpirazziThorn));
            }

            // BottomBreath success (PROJECT RULE, 공략 가속 KindSpirazziBB): somebody stood in the room at the SafeZone moment and nobody took the crack,
            //  this breath's swamps or its thorns -- judged when the breath and its last thorn are over
            if (SpzBbPending != 0 && DragonAction != DragonActBottomBreath)
            {
                bool thorn = false;

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.SpirazziThorn && o.Variant == 1)
                    {
                        thorn = true;
                        break;
                    }
                }

                if (!thorn)
                {
                    SpzBbPending = 0;

                    if (SpzBbHitMask == 0 && SpzBbArmed != 0)
                    {
                        SpzGmEvades++;
                        Emit("SpirazziBottomBreathEvade", Boss.Position, SpzBbArmed, -1);
                        GrantBakalAccel(BakalAccelRules.KindSpirazziBB);
                    }
                }
            }
        }

        void UpdateDragonGimmicks21()
        {
            if (BakalDragon == DragonRules.Hismar)
            {
                UpdateHismarWideExp();
            }
            else if (BakalDragon == DragonRules.Spirazzi)
            {
                UpdateSpirazziSwamps();
            }
        }
    }
}
