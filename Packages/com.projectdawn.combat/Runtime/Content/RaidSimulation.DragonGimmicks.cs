#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 20 (user Q-A "Hismar's and Spirazzi's ORIGINAL gimmicks, success = a 공략 가속 trigger"; Research/BAKAL-SKASA-IMPL-20261120.md
    //  "20라운드"). Dumps: Research/bakal-skasa-impl-20261120/r20/ (hismar-knockout.txt, objs.txt, dummy.txt, sparazzi-lua.txt, sparazzi-breath.txt,
    //  damagepos*.txt). Server-authoritative, deterministic, scalars only (Clone copies them; checkpointed; display whitelist).
    //
    // 광룡 히스마 -- KnockOut (hismar.mob [attack action] 10 KnockOutReady.act, [cooltime] 25000, [init cooltime] 20000; hismar.ai picks it in
    //  the "other" branch: random 50 -> random 50 -> random 50 -> 10 (11 FlyCatch otherwise, not built) -- reached with 12.5 % per think when no
    //  target is in either attack area, 3.75 % from area A and 7.5 % from area B):
    //  * KnockOutReady.act / .ani (1200 ms): frame 0 GET TARGET 1 DISTANCE X HIGH (the player farthest in x) -> hismartargetdummy 109087018
    //    at the target, [FOLLOWING TARGET] 1 1 0; frame 1 CHAIN LINE APPENDAGEs Hismar -> dummy (WarningFloor_LineBottom + WarningBoxYellow_Line
    //    up / down, TIME 3000 1700, BOTTOM); frame 7 (980 ms) the dummy's DummyStop.act ([SET MOVE PARENT WITH AXIS] 0 0 0: stops following);
    //    frame 8 (1120 ms) saveTargetX/YPos = the dummy; target behind -> KnockOutRotate (rotate.ani frame 2 = 310 ms: SET DIRECTION REVERSE)
    //    -> KnockOutStart, else KnockOutStart.
    //  * KnockOutStart.act (780 ms): groggyTime 3000; frame 5 (700 ms) -> KnockOutMove.
    //  * KnockOutMove.act (KnockOutMove.ani loop 560 ms): speed o:knockOutSpeed 1600 px/s toward the saved point (angle = atan2 of the
    //    vector to it; READING: the X / Y AXIS speeds are forward-relative x and up-screen y, so the move is straight at the point -- 미확인
    //    sign conventions, checked only by this geometric meaning); after 100 ms: IS END MAP RANGE 400 0 or ON MOVE COLLISION -> stop;
    //    y <= 160 or y >= 430 -> speed (1200 forward, 0). Every 50 ms players in the parallelogram 350 px ahead along the move, +-95 px in
    //    original y (IS IN POINT AREA, USE ORIGINAL Y) get APPEND HIT (Default.atk KnockOutMove: bonus -100 = no damage, reaction none) ->
    //    ON ATTACK SUCCESS: knockOutSuccess = 1 and hismarknockoutwallhit_0 grabs the player (GRAB ON, carried, thrown at the wall:
    //    hismarknockoutwallhit_1 APPEND HIT, HismarKnockOutWallHit.atk bonus 100).
    //  * at the stop: knockOutSuccess 1 -> KnockOutEnd.act (920 ms, X speed 200 from frame 1, stand at frame 8 = 840 ms);
    //    0 -> KnockOutFail.act (840 ms: INTERPOLATION MOVE -200 over frames 0..1, Crash_13, SHAKING) -> frame 2 (700 ms) KnockOutGroggy.act
    //    (Groggy.ani, stand when groggyStartTime + groggyTime 3000 <= dungeonTime).
    //  PROJECT RULES: the grab / carry is not simulated -- a caught player takes the wall-hit damage (bonus 100) when caught; KnockOutRotateEnd
    //  (the success variant facing the map centre) is folded into KnockOutEnd. GIMMICK SUCCESS (공략 가속 KindHismarKnockOut) = the original
    //  fail branch: nobody was caught, Hismar crashes into the wall and is groggy for 3 s.
    //
    // 사룡 스피라찌 -- NearAttBreath (sparazzi.mob [attack action] 27 Raid/NearAttBreath.act, [cooltime] 40000, [init cooltime] 4000; Sparazzi_1Phase.lua
    //  line "25 % -> 27" in the near area (600 500 200 200) and in the far area (1000 1000 100 100)):
    //  * NearAttBreath.ani (27 frames, 4560 ms). frame 0: CREATE SIMPLE WARNING (100, 0) SIZE 1000 0, TIME 1500, POST 500, GAUGE ALPHA 178,
    //    following Spirazzi. frame 1 SpawnZombie_11 smoke; frame 9 (1540 ms): SpawnZombie_03 (BOTTOM) / _20 / _26, pressurecrack 109085177 at
    //    PARENT 100 with ARG 1000 (PressureShockWave_00..08 + _15) -> damage_pos 109107644 ARG (1000 / 2, 6) = Pressure_Hit.act: frame 0
    //    players [DISTANCE] < 500 and z < 150 not yet hit -> APPEND HIT (damage_pos etc attack info 6 = Sparazzi.atk Normal_Att_0, bonus 70);
    //    ON ATTACK SUCCESS gacha(4 50, 5 30, 6 20) -> 2 / 3 / 4 more hits on those players, CHECK TIME 120 apart, while [DISTANCE] < 500
    //    (LAST ATTACKSUCCESSES RESET every 60 ms); frame 11 damage_pos size 0 (no hit); sounds SPIRAZZI_IMPACT_01 (frame 8),
    //    SPIRAZZI_BREATH_ST_LOOP (frames 13..25). Frame 26's Spin is for the main pattern only (not applied).
    //  GIMMICK SUCCESS (PROJECT RULE, 공략 가속 KindSpirazziBreath): at least one living player stood inside the 500 px warning when it appeared
    //  (frame 0) and the shockwave (frame 9) hit nobody.
    public partial class RaidSimulation
    {
        public static class HismarKoRules
        {
            public const int CoolMs = 25000,
                InitCoolMs = 20000,
                ReadyMs = 1200,
                DummyStopMs = 980,
                SaveMs = 1120,
                RotateFlipMs = 310,
                StartMs = 780,
                StartToMoveMs = 700;
            public const int MoveCheckMs = 100,
                CatchEveryMs = 50,
                EndMs = 920,
                EndStandMs = 840,
                EndSpeedFromMs = 60,
                FailMs = 840,
                FailToGroggyMs = 700,
                GroggyMs = 3000;
            public const float Speed = 1600f,
                StraightSpeed = 1200f,
                EndSpeed = 200f,
                EdgeRange = 400f,
                MinY = 160f,
                MaxY = 430f,
                CatchLen = 350f,
                CatchHalfY = 95f,
                FailPushPx = 200f,
                WallHitBonus = 100f;
            public const int SubReady = 0, SubRotate = 1, SubStart = 2, SubMove = 3, SubEnd = 4, SubFail = 5, SubGroggy = 6, SubRotateEnd = 7; // round 21: + KnockOutRotateEnd (etc 50)
            public const int WarnLineMs = 3000; // CHAIN LINE APPENDAGE [TIME] 3000 1700 (the second value's meaning 미확인)
        }

        public static class SpirazziBreathRules
        {
            public const int CoolMs = 40000,
                InitCoolMs = 4000,
                Ms = 4560,
                HitMs = 1540,
                ExtraEveryMs = 120,
                WarnMs = 1500,
                WarnPostMs = 500,
                WarnSize = 1000;
            public const float PointX = 100f, Range = 500f, Z = 150f, Bonus = 70f;
        }
        public const string HismarHitKnockOut = "HismarKnockOutHit", SpirazziHitBreath = "SpirazziBreathHit";
        // ---- state ----
        public int HismarKoReady, HismarKoTarget = -1, HismarKoCaught, HismarKoSucceeded, HismarKoFails, HismarKoNextCatch;
        public float HismarKoTx, HismarKoTy, HismarKoUx, HismarKoUy, HismarKoFromX, HismarKoFromY;
        public int SpirazziBreathReady,
            SpirazziBreathArmed,
            SpirazziBreathHitMask,
            SpirazziBreathExtra,
            SpirazziBreathEvades,
            SpirazziBreaths,
            SpirazziBreathNextExtra,
            SpirazziBreathExtraLeft;
        public float SpirazziBreathX, SpirazziBreathY;

        void ResetDragonGimmicks()
        {
            HismarKoReady = HismarKoCaught = HismarKoSucceeded = HismarKoFails = HismarKoNextCatch = 0;
            HismarKoTarget = -1;
            HismarKoTx = HismarKoTy = HismarKoUx = HismarKoUy = HismarKoFromX = HismarKoFromY = 0;
            SpirazziBreathReady = SpirazziBreathArmed = SpirazziBreathHitMask = SpirazziBreathExtra = SpirazziBreathEvades = SpirazziBreaths = SpirazziBreathNextExtra = SpirazziBreathExtraLeft = 0;
            SpirazziBreathX = SpirazziBreathY = 0;
            ResetDragonGimmicks21(); // round 21
        }

        void DragonGimmickInitCooltimes(int d)
        {
            if (d == DragonRules.Hismar)
            {
                HismarKoReady = TickIndex + DragonRules.Ticks(HismarKoRules.InitCoolMs);
            }
            else if (d == DragonRules.Spirazzi)
            {
                SpirazziBreathReady = TickIndex + DragonRules.Ticks(SpirazziBreathRules.InitCoolMs);
            }

            DragonGimmick21InitCooltimes(d); // round 21 (WideExplosion / FlyCatch / LRBreath / BottomBreath)
            BakalVarietyInitCooltimes(d); // 2026-11-22 BAKAL-VARIETY round 1 (Skasa 2 / 3 / 7, Spirazzi 3 / 9 / 12, Hismar 4)
            if (d == DragonRules.Skasa)
            {
                SkasaDiveReady = TickIndex; // round 20: Skasa's first dive at the first think (project rule, RaidSimulation.SkasaDive.cs)
            }
        }

        void SetDragonSub(int sub)
        {
            DragonSub = sub;
            DragonSubTick = TickIndex;
        }
        int DragonSubMs => DragonRules.Ms(TickIndex - DragonSubTick);

        // ---------------- Hismar KnockOut ----------------
        // hismar.ai "other" group (random 50 -> random 50 -> 65 / 35 ... ): returns the picked attack index (2 4 7 9 10 11 12 13)
        int HismarOtherGroup()
        {
            if (NextRandom() % 100 < 50)
            {
                if (NextRandom() % 100 < 50)
                {
                    return NextRandom() % 100 < 65 ? 2 : 4;
                }

                return NextRandom() % 100 < 35 ? 7 : 9;
            }

            if (NextRandom() % 100 < 50)
            {
                return NextRandom() % 100 < 50 ? 10 : 11;
            }

            return NextRandom() % 100 < 50 ? 12 : 13;
        }

        bool TryStartHismarKnockOut()
        {
            if (TickIndex < HismarKoReady)
            {
                return false;
            }

            PlayerState far = null;
            float best = -1;
            var g = CurrentDragonGeo;
            float hx = DragonRules.Px(g, Boss.Position).x;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                float dx = Math.Abs(DragonRules.Px(g, p.Position).x - hx);

                if (dx > best)
                {
                    best = dx;
                    far = p;
                }
            } // DISTANCE X HIGH
            if (far == null)
            {
                return false;
            }

            SetDragonAction(DragonActGimmick);
            SetDragonSub(HismarKoRules.SubReady);
            HismarKoReady = TickIndex + DragonRules.Ticks(HismarKoRules.CoolMs);
            HismarKoTarget = far.Id;
            HismarKoTx = far.Position.x;
            HismarKoTy = far.Position.y;
            HismarKoCaught = 0;
            HismarKoSucceeded = 0;
            Emit("HismarKnockOutReady", Boss.Position, DragonFacing, far.Id);
            return true;
        }

        PlayerState PlayerOf(int id)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == id)
                {
                    return Players[i];
                }
            }

            return null;
        }

        void StepHismarKnockOut()
        {
            var g = CurrentDragonGeo;
            int t = DragonSubMs;

            switch (DragonSub)
            {
                case HismarKoRules.SubReady:
                    {
                        // the dummy follows the target until frame 7 (980 ms, DummyStop)
                        if (t < HismarKoRules.DummyStopMs)
                        {
                            var p = PlayerOf(HismarKoTarget);

                            if (p != null && p.Hp > 0 && !p.Departed)
                            {
                                HismarKoTx = p.Position.x;
                                HismarKoTy = p.Position.y;
                            }
                        }

                        if (t < HismarKoRules.SaveMs)
                        {
                            return;
                        }

                        float tx = DragonRules.Px(g, new Vector2(HismarKoTx, HismarKoTy)).x, hx = DragonRules.Px(g, Boss.Position).x;
                        bool behind = tx >= hx && DragonFacing == -1 || tx < hx && DragonFacing == 1;
                        SetDragonSub(behind ? HismarKoRules.SubRotate : HismarKoRules.SubStart);
                        return;
                    }
                case HismarKoRules.SubRotate:
                    if (t >= HismarKoRules.RotateFlipMs)
                    {
                        DragonFacing = -DragonFacing;
                        SetDragonSub(HismarKoRules.SubStart);
                    }
                    return;
                case HismarKoRules.SubStart:
                    if (t >= HismarKoRules.StartToMoveMs)
                    {
                        var a = DragonRules.Px(g, Boss.Position);
                        var b = DragonRules.Px(g, new Vector2(HismarKoTx, HismarKoTy));
                        float dx = b.x - a.x, dy = b.y - a.y, len = (float)Math.Sqrt(dx * dx + dy * dy);

                        if (len < 1f)
                        {
                            dx = DragonFacing;
                            dy = 0;
                            len = 1f;
                        }

                        HismarKoUx = dx / len;
                        HismarKoUy = dy / len;

                        if (HismarKoUx * DragonFacing < 0)
                        {
                            HismarKoUx = -HismarKoUx; // the rush goes forward (the rotate faced it)
                        }

                        SetDragonSub(HismarKoRules.SubMove);
                        HismarKoNextCatch = TickIndex;
                        Emit("HismarKnockOutMove", Boss.Position, DragonFacing, -1);
                    }
                    return;
                case HismarKoRules.SubMove:
                    {
                        var a = DragonRules.Px(g, Boss.Position);
                        {
                            int m1 = DragonRules.Ms(TickIndex - DragonSubTick), m0 = DragonRules.Ms(TickIndex - 1 - DragonSubTick);

                            if (m1 / HismarBerserkRules.KnockEveryMs > m0 / HismarBerserkRules.KnockEveryMs)
                            { // CHECK TIME 75: two GaugePlusAreas at y -+135 (RaidSimulation.HismarBerserk.cs)
                                HismarGpAt(TickIndex + 1, a.x, a.y - HismarBerserkRules.KnockDy);
                                HismarGpAt(TickIndex + 1, a.x, a.y + HismarBerserkRules.KnockDy);
                            }
                        }

                        if (a.y <= HismarKoRules.MinY || a.y >= HismarKoRules.MaxY)
                        {
                            HismarKoUx = DragonFacing * HismarKoRules.StraightSpeed / HismarKoRules.Speed;
                            HismarKoUy = 0;
                        }

                        float step = HismarKoRules.Speed * FixedStep;
                        var next = new Vector2(a.x + HismarKoUx * step, a.y + HismarKoUy * step);

                        // catch: every 50 ms, the parallelogram 350 px ahead along the move, +-95 px in original y
                        if (TickIndex >= HismarKoNextCatch)
                        {
                            HismarKoNextCatch = TickIndex + DragonRules.Ticks(HismarKoRules.CatchEveryMs);
                            float ux = HismarKoUx, uy = HismarKoUy, ul = (float)Math.Sqrt(ux * ux + uy * uy);

                            if (ul > 0)
                            {
                                ux /= ul;
                                uy /= ul;
                            }

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];
                                int bit = 1 << p.Id;

                                if ((HismarKoCaught & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || p.Invulnerable > 0f)
                                {
                                    continue;
                                }

                                var q = DragonRules.Px(g, p.Position);

                                if (Math.Abs(ux) < .01f)
                                {
                                    continue;
                                }

                                float s = (q.x - a.x) / (ux * HismarKoRules.CatchLen);
                                float v = (q.y - a.y) - s * HismarKoRules.CatchLen * uy;

                                if (s < 0f || s > 1f || Math.Abs(v) > HismarKoRules.CatchHalfY)
                                {
                                    continue;
                                }

                                HismarKoCaught |= bit;
                                HismarKoSucceeded = 1;
                                HismarKnockOutCatch(p);
                                Emit("HismarKnockOutCatch", p.Position, 0, p.Id);
                            }
                        } // round 21: grab (no damage: bonus -100); the wall hit comes with the throw
                        bool stop = false;

                        if (t >= HismarKoRules.MoveCheckMs)
                        {
                            if (DragonFacing > 0 && next.x >= g.MapW - HismarKoRules.EdgeRange
                                || DragonFacing < 0 && next.x <= HismarKoRules.EdgeRange)
                            {
                                stop = true; // IS END MAP RANGE 400 0
                            }
                            else if (!DragonRules.Walkable(g, DragonRules.World(g, next.x, next.y)))
                            {
                                stop = true;                                      // ON MOVE COLLISION
                            }
                        }

                        if (!stop)
                        {
                            Boss.Position = DragonRules.World(g, next.x, next.y);
                            return;
                        }

                        HismarKoFromX = Boss.Position.x;
                        HismarKoFromY = Boss.Position.y;

                        if (HismarKoSucceeded != 0)
                        { // round 21: (x > mapCenterX and dir 1) or (x < mapCenterX and dir -1) -> KnockOutRotateEnd, else KnockOutEnd
                            float mx = DragonRules.Px(g, Boss.Position).x, c = g.MapW * .5f;
                            HismarKoRotate = mx > c && DragonFacing == 1 || mx < c && DragonFacing == -1 ? 1 : 0;

                            if (HismarKoRotate != 0)
                            {
                                SetDragonSub(HismarKoRules.SubRotateEnd);
                                HismarKoReverseStep(0, -1);
                                Emit("HismarKnockOutRotateEnd", Boss.Position, HismarKoCaught, -1);
                            }
                            else
                            {
                                SetDragonSub(HismarKoRules.SubEnd);
                                Emit("HismarKnockOutEnd", Boss.Position, HismarKoCaught, -1);
                            }
                        }
                        else
                        {
                            SetDragonSub(HismarKoRules.SubFail);
                            HismarKoFails++;
                            Emit("HismarKnockOutFail", Boss.Position, DragonFacing, -1);
                        }

                        return;
                    }
                case HismarKoRules.SubRotateEnd:
                    { // round 21: Rotate.ani frame 2 (310 ms) SET DIRECTION REVERSE + KnockOutEnd; the grab object's Reverse.act meanwhile
                        int prev = DragonRules.Ms(TickIndex - 1 - DragonSubTick);
                        HismarKoReverseStep(t, prev);

                        if (t >= DragonGrabRules.RotateEndFlipMs)
                        {
                            DragonFacing = -DragonFacing;
                            HismarKoFromX = Boss.Position.x;
                            HismarKoFromY = Boss.Position.y;
                            SetDragonSub(HismarKoRules.SubEnd);
                            Emit("HismarKnockOutEnd", Boss.Position, HismarKoCaught, -1);
                        }

                        return;
                    }
                case HismarKoRules.SubEnd:
                    if (t >= DragonGrabRules.EndThrowMs && DragonGrabStage == DragonGrabRules.StageCarry)
                    {
                        HismarKoThrow(); // round 21: KnockOutEnd frame 1 -> Throw.act
                    }

                    if (t >= HismarKoRules.EndSpeedFromMs && t < HismarKoRules.EndStandMs)
                    {
                        Boss.Position = DragonRules.Move(
                            g,
                            Boss.Position,
                            Boss.Position + new Vector2(DragonFacing * HismarKoRules.EndSpeed * FixedStep / DragonRules.PxX, 0));
                    }

                    if (t >= HismarKoRules.EndStandMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return;
                case HismarKoRules.SubFail:
                    {
                        float f = Math.Min(1f, t / (float)HismarKoRules.FailToGroggyMs);
                        Boss.Position = DragonRules.Move(
                            g,
                            Boss.Position,
                            new Vector2(HismarKoFromX - DragonFacing * f * HismarKoRules.FailPushPx / DragonRules.PxX, HismarKoFromY));

                        if (t >= HismarKoRules.FailToGroggyMs)
                        {
                            SetDragonSub(HismarKoRules.SubGroggy);
                            Emit("HismarKnockOutGroggy", Boss.Position, 0, -1);
                            GrantBakalAccel(BakalAccelRules.KindHismarKnockOut);
                        }

                        return;
                    }
                case HismarKoRules.SubGroggy:
                    if (t >= HismarKoRules.GroggyMs)
                    {
                        SetDragonAction(DragonActStay);
                        DragonNextThink = TickIndex;
                    }
                    return;
            }
        }

        // ---------------- Spirazzi NearAttBreath ----------------
        bool TryStartSpirazziBreath()
        {
            if (TickIndex < SpirazziBreathReady)
            {
                return false;
            }

            SetDragonAction(DragonActGimmick);
            SetDragonSub(0);
            SpirazziBreathReady = TickIndex + DragonRules.Ticks(SpirazziBreathRules.CoolMs);
            SpirazziBreaths++;
            var c = DragonPoint(SpirazziBreathRules.PointX, 0f);
            SpirazziBreathX = c.x;
            SpirazziBreathY = c.y;
            SpirazziBreathHitMask = 0;
            SpirazziBreathExtra = 0;
            SpirazziBreathExtraLeft = 0;
            var g = CurrentDragonGeo;
            var cp = DragonRules.Px(g, c);
            int armed = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                if (SkasaRules.Distance(DragonRules.Px(g, p.Position), cp) < SpirazziBreathRules.Range)
                {
                    armed |= 1 << p.Id;
                }
            }

            SpirazziBreathArmed = armed;
            Emit("SpirazziBreath", c, DragonFacing, -1);
            return true;
        }

        void StepSpirazziBreath(int ms)
        {
            var g = CurrentDragonGeo;

            // the warning follows Spirazzi (SIMPLE WARNING [FOLLOWING TARGET] TRUE TRUE); the shockwave is made at frame 9 where Spirazzi stands then
            if (DragonSub == 0)
            {
                var c = DragonPoint(SpirazziBreathRules.PointX, 0f);
                SpirazziBreathX = c.x;
                SpirazziBreathY = c.y;
            }

            if (DragonSub == 0 && ms >= SpirazziBreathRules.HitMs)
            {
                SetDragonSub(1);
                var cp = DragonRules.Px(g, new Vector2(SpirazziBreathX, SpirazziBreathY));

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || p.Invulnerable > 0f)
                    {
                        continue; // IS DAMAGE ENABLE
                    }

                    if (p.JumpHeight * DragonRules.HeightPx >= SpirazziBreathRules.Z)
                    {
                        continue;
                    }

                    if (SkasaRules.Distance(DragonRules.Px(g, p.Position), cp) >= SpirazziBreathRules.Range)
                    {
                        continue;
                    }

                    SpirazziBreathHitMask |= 1 << p.Id;
                    DragonHit(p, SpirazziBreathRules.Bonus, SpirazziHitBreath, 0);
                }

                Emit("SpirazziBreathHit", new Vector2(SpirazziBreathX, SpirazziBreathY), SpirazziBreathHitMask, -1);

                if (SpirazziBreathHitMask != 0)
                {
                    uint r = NextRandom() % 100;
                    SpirazziBreathExtraLeft = r < 50 ? 2 : r < 80 ? 3 : 4;
                    SpirazziBreathNextExtra = TickIndex + DragonRules.Ticks(SpirazziBreathRules.ExtraEveryMs);
                } // gacha(4 50, 5 30, 6 20)
                else if (SpirazziBreathArmed != 0)
                {
                    SpirazziBreathEvades++;
                    Emit("SpirazziBreathEvade", new Vector2(SpirazziBreathX, SpirazziBreathY), SpirazziBreathArmed, -1);
                    GrantBakalAccel(BakalAccelRules.KindSpirazziBreath);
                }
            }

            if (DragonSub == 1 && SpirazziBreathExtraLeft > 0 && TickIndex >= SpirazziBreathNextExtra)
            {
                SpirazziBreathExtraLeft--;
                SpirazziBreathExtra++;
                SpirazziBreathNextExtra = TickIndex + DragonRules.Ticks(SpirazziBreathRules.ExtraEveryMs);
                var cp = DragonRules.Px(g, new Vector2(SpirazziBreathX, SpirazziBreathY));

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if ((SpirazziBreathHitMask & (1 << p.Id)) == 0 || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                    {
                        continue;
                    }

                    if (SkasaRules.Distance(DragonRules.Px(g, p.Position), cp) < SpirazziBreathRules.Range)
                    {
                        DragonHit(p, SpirazziBreathRules.Bonus, SpirazziHitBreath, SpirazziBreathExtra);
                    }
                }
            }

            if (ms >= SpirazziBreathRules.Ms)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }
    }
}
