#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 22 (user answers Q-I / Q-J; Research/BAKAL-SKASA-IMPL-20261120.md "22라운드"). Dumps: Research/bakal-skasa-impl-20261120/r21/
    //  sparazzi-fbreath.txt, sparazzi-swamp.txt, spz-sock.txt, spz-drop.txt. Only the certain parts:
    // 사룡 스피라찌 FBreath (sparazzi.mob attack 20, [cooltime] 70000, [init cooltime] 6000; Sparazzi_1Phase.lua far block line 25 % -> 20):
    //  * FBreath_Start.act (FBreath_Start.ani 2900 ms): frames 1..6 (160..800 ms) parabola to y = o:map_top_y + 150 (x kept); frame 18
    //    (2740 ms) -> FBreath_Loop.
    //  * FBreath_Loop.act (FBreath_Loop.ani, 160 ms frames, frames 0..9 [LOOP END] 2 = 3 x 1600 ms): the body's [ATTACK BOX] per frame
    //    (x 60 69 100 57 120 47 -102 -187 -200 -200, y 0, z -386, w 369 / 380, d 420, h 420), ATTACKRECT RESET at frames 0 2 4 6 8 -> one hit
    //    per 320 ms window, at most 15 (fbreath atk bonus 25); frame 10 (4800 ms) -> FBreath_End (1120 ms; frame 6's Spin is main-pattern only).
    //    attack pass, which skips an attacker whose ATTACKRECT flag is off -> the drop's frame-2 box never hits; ChaseDrop is harmless, left out.
    //    2026-12-09 restore round 3: attack 21 ChaseDrop and 22 PoisonRain (with these harmless drops and ChaseDrop_End's chasedropbomb) are built
    //    on their own in RaidSimulation.SpirazziRestore.cs.
    // 사룡 스피라찌 SwampSock (attack 23, [cooltime] 80000, [init cooltime] 5000; far block line 30 % -> 23):
    //  * SwampSock_Start.act (960 ms): frames 3..5 (480..840 ms) back jump to x right-300 (facing left) / left+300, y top+150 or bot-150
    //    (rs(0, 1) / rs(2, 3)); frame 6 (840 ms): fewer than 8 swamps -> PoisonSpout (1960 ms: frame 4 = 760 ms ten drops 109085181 + random(2)
    //    from PARENT 50 / z 600 to random map points, create_swamp 100; frame 12 = 1840 ms -> Ready), else -> Ready.
    //  * SwampSock_Ready (1000 ms, frame 5 = 640 ms -> Loop). SwampSock_Loop: SwampSockManager 109085189 at PARENT 330 (sock_time 5000):
    //    LIMIT 1 the 6 farthest swamps (sock_target_count 6, DISTANCE HIGH) get a SwampSockSavePoint at their place (chain line link.ani) and
    //    BigPoisonSwamp_Loop_Sock: INTERPOLATION MOVE to the manager, REVERSE ACCEL, TIME sock_time - 500 = 4500 ms (scale 2 or 3 at 3800 ms:
    //    drawn only -- whether OBJECT SCALE scales the attack box is 미확인); sock_time - 1000 = 4000 ms the manager spreads: every SavePoint
    //    makes a SwampSockThornSummon at its swamp that travels back to the SavePoint in 800 ms and drops 109085171 + random(6) every 100 ms
    //    (tail thorns, at PARENT random(10) - 20). sock_time = 5000 ms -> SwampSock_End (3680 ms, frame 6 = 3560 ms -> ETC/6_MidJump).
    //  * Round 23: the loop's PULL APPENDAGE (ON SET ACTION, WHICH PLAYER; SPEED 2.0 2.0, VALIDTIME sock_time - 500 = 4500, OFFSET POS 330 0,
    //    the boss's position + (330 x facing, 0) at the loop start (= the manager point SpzSsMgrX/Y); the appendage steps only when its step timer
    //    has run >= 30 ms (every 2 ticks at 60 Hz, dt 33 ms), each axis moves trunc((int)speed x dt / 30) = 2 px toward the target without passing
    //    it; |dx| < 10 -> y only, |dy| < 10 -> x only, both -> stop; blocked -> x only, else y only (walkable checks); the position is set directly
    //    (player movement adds to it, no lock); ends when the appendage timer reaches 4500 ms (no step at that tick). PROJECT RULES: pulled = the
    //    living players in the boss room at the loop start (SpzSsPullMask); the pull also stops if the loop is left early (boss death / room
    //    change -- the engine's appendage lifetime in that case is 미확인); sub-pixel positions are kept (the engine works in whole px); the
    //  READINGS: 171..173 = SmallTailThorn A..C (small box), 174..176 = BigTailThorn A..C (2026-11-19 passive index snapshot); a thorn at the
    //  800 ms end of the line is counted (8 per line); PoisonSpout's z_dest is not used (the drop lands on the floor).
    public partial class RaidSimulation
    {
        public static class SpzFbRules
        {
            public const int CoolMs = 70000,
                InitCoolMs = 6000,
                StartMs = 2740,
                MoveFrom = 160,
                MoveTo = 800,
                LoopMs = 4800,
                PassMs = 1600,
                FrameMs = 160,
                WindowMs = 320,
                EndMs = 1120;
            public const float TopY = 150f, Bonus = 25f;
            public static readonly short[] FrameX = { 60, 69, 100, 57, 120, 47, -102, -187, -200, -200 };
            public const int SubStart = 0, SubLoop = 1, SubEnd = 2;
        }

        public static class SpzSsRules
        {
            public const int CoolMs = 80000,
                InitCoolMs = 5000,
                StartMs = 840,
                JumpFrom = 480,
                JumpTo = 840,
                SpoutMs = 1840,
                SpoutDropMs = 760,
                ReadyMs = 640,
                SockMs = 5000,
                SuckMs = 4500,
                SpreadMs = 4000,
                EndMs = 3560;
            public const int LineMs = 800, LineEveryMs = 100, Targets = 6, SpoutDrops = 10, FewSwamps = 8;
            public const float EdgeX = 300f, EdgeY = 150f, MapLeft = 0f, MapRight = 1770f, MapTop = 0f, MapBottom = 460f, MgrX = 330f, SpoutX = 50f;
            public static readonly short[] SmallThornBox = { -14, -15, -9, 31, 30, 132 };
            public const int SubStart = 0, SubSpout = 1, SubReady = 2, SubLoop = 3, SubEnd = 4, SubMid = 5;
            public const int PullValidMs = 4500, PullStepMs = 30;
            public const float PullSpeed = 2f, PullMinDistance = 10f; // [SPEED] 2.0 2.0 (px per 30 ms per axis), [MIN DISTANCE] 10
        }
        public const int DragonActFBreath = 13, DragonActSwampSock = 16;
        public const string SpirazziHitFBreath = "SpirazziFBreathHit";
        // ---- state (scalars; checkpointed; display whitelist) ----
        public int SpzFbReady, SpzSsReady, SpzFbWin, SpzFbWinMask, SpzFbs, SpzSss, SpzSsSpout;
        public float SpzFbFromY, SpzSsFromX, SpzSsFromY, SpzSsToX, SpzSsToY, SpzSsMgrX, SpzSsMgrY;
        public int SpzSsPullMask; // round 23: players carrying the SwampSock pull appendage (bit = player id)
        void ResetDragonGimmicks22()
        {
            SpzFbReady = SpzSsReady = SpzFbWin = SpzFbWinMask = SpzFbs = SpzSss = SpzSsSpout = SpzSsPullMask = 0;
            SpzFbFromY = SpzSsFromX = SpzSsFromY = SpzSsToX = SpzSsToY = SpzSsMgrX = SpzSsMgrY = 0;
        }

        void DragonGimmick22InitCooltimes(int d)
        {
            if (d == DragonRules.Spirazzi)
            {
                SpzFbReady = TickIndex + DragonRules.Ticks(SpzFbRules.InitCoolMs);
                SpzSsReady = TickIndex + DragonRules.Ticks(SpzSsRules.InitCoolMs);
            }
        }

        // ================= FBreath (body sweep only) =================
        bool TryStartSpirazziFB()
        {
            if (TickIndex < SpzFbReady)
            {
                return false;
            }

            SetDragonAction(DragonActFBreath);
            SetDragonSub(SpzFbRules.SubStart);
            SpzFbReady = TickIndex + DragonRules.Ticks(SpzFbRules.CoolMs);
            SpzFbs++;
            SpzFbFromY = DragonRules.Px(CurrentDragonGeo, Boss.Position).y;
            SpzFbWin = -1;
            SpzFbWinMask = 0;
            Emit("SpirazziFBreath", Boss.Position, DragonFacing, -1);
            return true;
        }
        static readonly short[] fbBox = new short[6];

        void StepSpirazziFB()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case SpzFbRules.SubStart:
                    {
                        var a = DragonRules.Px(g, Boss.Position);
                        float f = Lerp01(t, SpzFbRules.MoveFrom, SpzFbRules.MoveTo);
                        Boss.Position = DragonRules.World(g, a.x, SpzFbFromY + (SpzFbRules.TopY - SpzFbFromY) * f);

                        if (t >= SpzFbRules.StartMs)
                        {
                            SetDragonSub(SpzFbRules.SubLoop);
                            Emit("SpirazziFBreathLoop", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                case SpzFbRules.SubLoop:
                    {
                        if (t >= SpzFbRules.LoopMs)
                        {
                            SetDragonSub(SpzFbRules.SubEnd);
                            Emit("SpirazziFBreathEnd", Boss.Position, DragonFacing, -1);
                            return;
                        }

                        int inP = t % SpzFbRules.PassMs, frame = Math.Min(9, inP / SpzFbRules.FrameMs), w = t / SpzFbRules.WindowMs;

                        if (w != SpzFbWin)
                        {
                            SpzFbWin = w;
                            SpzFbWinMask = 0;
                        }

                        fbBox[0] = SpzFbRules.FrameX[frame];
                        fbBox[1] = 0;
                        fbBox[2] = -386;
                        fbBox[3] = (short)(frame == 0 ? 369 : 380);
                        fbBox[4] = 420;
                        fbBox[5] = 420;
                        var s = DragonRules.Px(g, Boss.Position);

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];
                            int bit = 1 << p.Id;

                            if ((SpzFbWinMask & bit) != 0 || !CanBeHit(p))
                            {
                                continue;
                            }

                            if (DragonBoxTouches(p, s, DragonFacing, fbBox, -1))
                            {
                                SpzFbWinMask |= bit;
                                DragonHit(p, SpzFbRules.Bonus, SpirazziHitFBreath, 14);
                            }
                        }

                        return;
                    }
                case SpzFbRules.SubEnd:
                    if (t >= SpzFbRules.EndMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return;
            }
        }

        // ================= SwampSock (suction + thorn lines, no pull) =================
        bool TryStartSpirazziSS()
        {
            if (TickIndex < SpzSsReady)
            {
                return false;
            }

            var g = CurrentDragonGeo;
            SetDragonAction(DragonActSwampSock);
            SetDragonSub(SpzSsRules.SubStart);
            SpzSsReady = TickIndex + DragonRules.Ticks(SpzSsRules.CoolMs);
            SpzSss++;
            SpzSsSpout = 0;
            SpzSsPullMask = 0;
            var a = DragonRules.Px(g, Boss.Position);
            SpzSsFromX = a.x;
            SpzSsFromY = a.y;
            SpzSsToX = DragonFacing < 0 ? SpzSsRules.MapRight - SpzSsRules.EdgeX : SpzSsRules.MapLeft + SpzSsRules.EdgeX;
            SpzSsToY = NextRandom() % 2 == 0
                ? SpzSsRules.MapTop + SpzSsRules.EdgeY
                : SpzSsRules.MapBottom - SpzSsRules.EdgeY; // rs(0, 1) / rs(2, 3)
            Emit("SpirazziSwampSock", Boss.Position, DragonFacing, -1);
            return true;
        }

        int LiveSwamps()
        {
            int n = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.SpirazziSwamp && (o.State == 0 || o.State == 1 || o.State == 4))
                {
                    n++;
                }
            }

            return n;
        }

        void StepSpirazziSS()
        {
            int t = DragonSubMs;
            var g = CurrentDragonGeo;

            switch (DragonSub)
            {
                case SpzSsRules.SubStart:
                    {
                        float f = Lerp01(t, SpzSsRules.JumpFrom, SpzSsRules.JumpTo);
                        var w = DragonRules.World(g, SpzSsFromX + (SpzSsToX - SpzSsFromX) * f, SpzSsFromY + (SpzSsToY - SpzSsFromY) * f);
                        Boss.Position = f >= 1f ? SnapWalkable(g, w) : w; // FIND MOVABLE POS
                        if (t >= SpzSsRules.StartMs)
                        {
                            if (LiveSwamps() < SpzSsRules.FewSwamps)
                            {
                                SpzSsSpout = 1;
                                SetDragonSub(SpzSsRules.SubSpout);
                                Emit("SpirazziPoisonSpout", Boss.Position, DragonFacing, -1);
                            }
                            else
                            {
                                SetDragonSub(SpzSsRules.SubReady);
                            }
                        }

                        return;
                    }
                case SpzSsRules.SubSpout:
                    if (DragonSubTick + DragonRules.Ticks(SpzSsRules.SpoutDropMs) == TickIndex)
                    {
                        var from = DragonPoint(SpzSsRules.SpoutX, 0f);

                        for (int k = 0; k < SpzSsRules.SpoutDrops; k++)
                        {
                            uint big = NextRandom() % 2;
                            float x = SpzSsRules.MapLeft + NextRandom() % (uint)(SpzSsRules.MapRight - SpzSsRules.MapLeft),
                                y = SpzSsRules.MapTop + NextRandom() % (uint)(SpzSsRules.MapBottom - SpzSsRules.MapTop);
                            var o = SpawnDragonObject(NabelObjectiveKind.SpirazziDrop, DragonRules.World(g, x, y), DragonFacing);
                            o.Variant = (int)big;
                            o.Anchor = from;
                            o.Counter = 0;
                        }
                    }
                    if (t >= SpzSsRules.SpoutMs)
                    {
                        SetDragonSub(SpzSsRules.SubReady);
                    }

                    return;
                case SpzSsRules.SubReady:
                    if (t >= SpzSsRules.ReadyMs)
                    {
                        SetDragonSub(SpzSsRules.SubLoop);
                        var m = DragonRules.Px(g, DragonPoint(SpzSsRules.MgrX, 0f));
                        SpzSsMgrX = m.x;
                        SpzSsMgrY = m.y;
                        SockSwamps();
                        StartSpirazziPull();
                        Emit("SpirazziSwampSockLoop", DragonRules.World(g, m.x, m.y), DragonFacing, -1);
                    }
                    return;
                case SpzSsRules.SubLoop:
                    SpirazziPullStep(TickIndex - DragonSubTick);
                    if (DragonSubTick + DragonRules.Ticks(SpzSsRules.SpreadMs) == TickIndex)
                    {
                        SockSpread();
                    }

                    if (t >= SpzSsRules.SockMs)
                    {
                        SpzSsPullMask = 0;
                        SetDragonSub(SpzSsRules.SubEnd);
                        Emit("SpirazziSwampSockEnd", Boss.Position, DragonFacing, -1);
                    }
                    return;
                case SpzSsRules.SubEnd:
                    if (t >= SpzSsRules.EndMs)
                    {
                        SetDragonSub(SpzSsRules.SubMid);
                        Emit("SpirazziMidJump", Boss.Position, DragonFacing, -1);
                    }
                    return;
                case SpzSsRules.SubMid:
                    if (DragonSubTick + DragonRules.Ticks(SpzLrRules.MidHitMs) == TickIndex)
                    {
                        SpirazziMidJumpHit();
                    }

                    if (t >= SpzLrRules.MidMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return;
            }
        }

        void SpirazziMidJumpHit()
        {
            var g = CurrentDragonGeo;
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

        // manager LIMIT 1: the 6 farthest swamps -> SavePoint (Anchor) + Loop_Sock toward the manager (Destination)
        void SockSwamps()
        {
            var g = CurrentDragonGeo;
            var m = new Vector2(SpzSsMgrX, SpzSsMgrY);

            for (int n = 0; n < SpzSsRules.Targets; n++)
            {
                NabelObjective best = null;
                float bd = -1;

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.SpirazziSwamp || (o.State != 0 && o.State != 1))
                    {
                        continue;
                    }

                    float d = SkasaRules.Distance(DragonRules.Px(g, o.Position), m);

                    if (d > bd)
                    {
                        bd = d;
                        best = o;
                    }
                }

                if (best == null)
                {
                    break;
                }

                best.State = 4;
                best.StateStartTick = TickIndex;
                best.Anchor = best.Position;
                best.Destination = DragonRules.World(g, m.x, m.y);
            }
        }

        // manager Spread -> each SavePoint: a ThornSummon from its swamp back to the SavePoint in 800 ms (SpirazziThorn Variant 2 = the summon)
        void SockSpread()
        {
            for (int i = 0, n = EldirObjects.Count; i < n; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.SpirazziSwamp || o.State != 4)
                {
                    continue;
                }

                var s = SpawnDragonObject(NabelObjectiveKind.SpirazziThorn, o.Position, 0);
                s.Variant = 2;
                s.Anchor = o.Position;
                s.Destination = o.Anchor;
                s.Progress = 0;
            }

            Emit("SpirazziSwampSockSpread", Boss.Position, 0, -1);
        }

        // round 23: SwampSock_Loop ON SET ACTION -> WHICH PLAYER -> PULL APPENDAGE (target = the manager point, boss + (330 x facing, 0))
        void StartSpirazziPull()
        {
            SpzSsPullMask = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom && p.Id >= 0 && p.Id < 31)
                {
                    SpzSsPullMask |= 1 << p.Id;
                }
            }
        }

        // k = ticks since the appendage was made. Its step timer restarts at every step, so with a fixed 60 Hz tick the steps fall on every
        void SpirazziPullStep(int k)
        {
            if (SpzSsPullMask == 0 || k <= 0)
            {
                return;
            }

            if (DragonRules.Ms(k) >= SpzSsRules.PullValidMs)
            {
                SpzSsPullMask = 0;
                return;
            }

            int stepTicks = 1;

            while (DragonRules.Ms(stepTicks) < SpzSsRules.PullStepMs)
            {
                stepTicks++;
            }

            if (k % stepTicks != 0)
            {
                return;
            }

            int dt = DragonRules.Ms(stepTicks);
            int s = (int)SpzSsRules.PullSpeed;
            float d = (int)(s * (float)dt * (1f / SpzSsRules.PullStepMs)); // cvttss2si(sx x dt x 0.0333333)
            var g = CurrentDragonGeo;
            float tx = SpzSsMgrX, ty = SpzSsMgrY, md = SpzSsRules.PullMinDistance;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id >= 31 || (SpzSsPullMask & (1 << p.Id)) == 0)
                {
                    continue;
                }

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || DragonHeld(p.Id))
                {
                    continue;
                }

                var q = DragonRules.Px(g, p.Position);
                float x = q.x, y = q.y;
                float nx = tx > x
                    ? Math.Min(x + d, tx)
                    : Math.Max(x - d, tx),
                    ny = ty > y ? Math.Min(y + d, ty) : Math.Max(y - d, ty); // toward the target, clamped at it
                bool ax = Math.Abs(x - tx) < md, ay = Math.Abs(y - ty) < md;

                if (PullFree(g, nx, ny))
                {
                    if (ax && ay)
                    {
                        continue;
                    }

                    if (ax)
                    {
                        if (PullFree(g, x, ny))
                        {
                            p.Position = DragonRules.World(g, x, ny);
                        }
                    }
                    else if (ay)
                    {
                        if (PullFree(g, nx, y))
                        {
                            p.Position = DragonRules.World(g, nx, y);
                        }
                    }
                    else
                    {
                        p.Position = DragonRules.World(g, nx, ny);
                    }
                }
                else if (PullFree(g, nx, y))
                {
                    if (!(ax && ay))
                    {
                        p.Position = DragonRules.World(g, nx, y);
                    }
                }
                else if (PullFree(g, x, ny))
                {
                    if (!(ax && ay))
                    {
                        p.Position = DragonRules.World(g, x, ny);
                    }
                }
            }
        }

        static bool PullFree(DragonGeo g, float x, float y) => DragonRules.Walkable(g, DragonRules.World(g, x, y));

        // per-tick parts of the round-22 objects (called from UpdateSpirazziSwamps before its own pass)
        void UpdateSpirazziSock()
        {
            var g = CurrentDragonGeo;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.SpirazziSwamp && o.State == 4)
                { // Loop_Sock: REVERSE ACCEL (decelerating) move over 4500 ms
                    float u = Math.Min(
                        1f,
                        DragonRules.Ms(TickIndex - o.StateStartTick) / (float)SpzSsRules.SuckMs),
                        e = 1f - (1f - u) * (1f - u);
                    o.Position = new Vector2(
                        o.Anchor.x + (o.Destination.x - o.Anchor.x) * e,
                        o.Anchor.y + (o.Destination.y - o.Anchor.y) * e);
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.SpirazziThorn && o.Variant == 2)
                {
                    int ms = DragonRules.Ms(TickIndex - o.SpawnTick);
                    float u = Math.Min(1f, ms / (float)SpzSsRules.LineMs);
                    o.Position = new Vector2(
                        o.Anchor.x + (o.Destination.x - o.Anchor.x) * u,
                        o.Anchor.y + (o.Destination.y - o.Anchor.y) * u);
                    int due = Math.Min(SpzSsRules.LineMs / SpzSsRules.LineEveryMs, ms / SpzSsRules.LineEveryMs);

                    while (o.Progress < due)
                    {
                        o.Progress++;
                        var q = DragonRules.Px(g, o.Position);
                        float x = q.x + (NextRandom() % 10) - 20f, y = q.y + (NextRandom() % 10) - 20f;
                        uint kind = NextRandom() % 6;
                        var w = DragonRules.World(g, x, y);

                        if (!DragonRules.Walkable(g, w))
                        {
                            continue; // MOVABLE POS ONLY
                        }

                        var th = SpawnDragonObject(NabelObjectiveKind.SpirazziThorn, w, 0);
                        th.Variant = kind < 3 ? 3 : 4;
                        th.Counter = 0;
                    }

                    if (ms >= SpzSsRules.LineMs)
                    {
                        o.Active = false;
                    }
                }
            }
        }
    }
}
