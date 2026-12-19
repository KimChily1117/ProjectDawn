#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 6 (user order: 보스 몸체 → 서리 태풍). Nabel phase-1 snow main SNOW_MAIN_2 "서리 태풍".
    //  Spec (every number below): Research/nabel-p1-20261121/SPEC-SNOW-MAIN-2.md; dumps p1-frost-dump.txt, p1-frost-dump2.txt,
    //  p1-attack-dump.txt (attack_2 / 3 / 7), p1-etc-dump.txt (etc_7, etc_59). Frame starts: Research/nabel-p1-20261121/p1-body-provenance.json.
    //  Entry: attack_1 picks main ATTACK 7 in snow (INIT_SNOW rs(4, 7)); group SNOW_MAIN_2 = attack_7 -> attack_2 -> etc_7.
    //  attack_7 (7040 ms): f0 move to (303, 365, z 100) ACCEL 0..660 ms, f15 (2160) fire cube 109120780 at boss + (80, -10), z 80, shoot point
    //   (rr(700, 750) + 50, rr(260, 280) + 150); f20 (2760) ice tornado 109120778 at map (150, 408); f34 walk +50; f38 (5280) cube Shoot;
    //   f39 (5340) timer start (remain 9800 ms, 51 000 ms limit), PROC 4 on, AI Action_Cube, neutralize limit 1.
    //  Cube: Wait (SPEED 200 to own -105, z +80) -> Shoot (SPEED 5000 to the shoot point, z 0) -> Set (floor: remain -= elapsed every
    //   > 100 ms; pick-up: the nearest standing player within 150 who is not lastSeat casts 400 ms, cancelled beyond 200) -> Follow (carried
    //   150 px above the carrier; slow 0 -> 100 % over 10 s, re-applied every 500 ms; a monster hit drops it: lastSeat = carrier) -> Drop
    //   (300 ms flight to (784 + rr(-200, 200), 420 + rr(-50, 50) + 130), Set after 400 ms) ... etc_7 f1: success -> WaitPermanent, f28 ToNabel
    //   (840 ms) -> Fail; failure -> Fail (exp 1080 ms, then gone).
    //  Tornado: Loop_Disable (no damage) -> CheckCube (from 300 ms) sees a carried cube -> Start (300 ms) -> Loop: homing toward the cube
    //   (CHECK GAP 150, speed 150, +6 every 100 ms up to 300), damage every 50 ms to players within 160 (nabel_tornado_only: bonus 20,
    //   reaction none, [nabel snow] 10); cube not carried -> stop, Loop_Disable; cube gone -> End.
    //  PROC 4 (every 100 ms from f39): remain <= 800 or now >= start + 51 000 -> attack_2 (success = now >= start + 51 000) -> etc_7:
    //   success: f32 (4250) GROGGY 0 (etc_59, 15 s); failure: f33 (4300) icethornringmaker hits everyone every 300 ms (IceThornRing 500)
    //   while its frame index < 180 (5400 ms), etc_7 ends at 13 260 ms.
    //  During the pattern the AI is Action_Cube: every 300 ms 50 % -> attack_3 -> normal 29 / 30 / 31 (3:3:2, not the previous) -- those
    //   normals are not built: counted (WxUnbuilt, event NabelP1Unbuilt) and the boss stays idle.
    //  Resolved from data / engine notes: mapCenterX / Y = 784 / 420 (already used by phase 1); [SPEED] = px / s (the project reading the
    //   user approved for 혹한의 회랑, round 5); remain bookkeeping and PROC order as written; homing heading = atan2(dy / 0.29, dx),
    //   vx = cos h * speed, vy = 0.29 sin h * speed (ENGINE-Q-MOVE-HIT 4-3, confirmed); INTERPOLATION ACCEL = 2u - u^2, UNIFORM linear.
    //  PROJECT INTERPRETATION (프로젝트 해석, not in the data / engine notes): (a) homing MAX ROTATION 200 (turn constant unknown) -> the
    //   heading snaps at every 150 ms sample, speed in px / s, the VELOCITY accel term (10 x dt x 0.001) left out (CHANGE USE HOMING INFO
    //   resets it every 100 ms); (b) getUniformVelocity = linear and clamped, MOVE SPEED RATE -n = n % slower (-100 = standing still);
    //   (c) pick-up state "IS TARGET STATES OR -1 0 6" = a living, non-zombie player on the floor (not jumping); (d) isRideOn() == 2 = the
    //   carrier became an ice zombie; (e) the tornado chases again on every later pick-up (CheckCube stays on once switched on);
    //   (f) Drop PARABOLA with USE ZPOS ZERO = straight line to the floor (no arc), ToNabel SPLINE = a quadratic curve through the guide
    //   point (both drawn only); (g) NUMBERSET shows remain / 1000 cut to whole seconds; (h) the 50 ms tornado hits go through the sim's
    //   shared hit immunity; (i) icethornringmaker frame index = DUMMY frame number (17 hits: 300 .. 5100 ms).
    //  Round 7 (user 2026-11-21): (a)..(i) approved; carrier push + parry protection built. Earlier not built: the carrier's push, the parry protection of a carried cube
    //   (MOVE SPEED RATE 1 for 1 s), notices and moment messages (text ids None), the 51 s boss casting gauge and the pick-up casting gauge
    //   art (engine UI), Create Aim ARC RING, bleeding (no status system), normals 29 / 30 / 31.
    public partial class RaidSimulation
    {
        public const int S2 = 241; // NabelP1Wx slots of this pattern (the same checkpointed array; deep-copied in Clone())
        public const int S2Act = S2 + 0,
            S2ActTick = S2 + 1,
            S2Start = S2 + 2,
            S2Remain = S2 + 3,
            S2Success = S2 + 4,
            S2ProcNext = S2 + 5,
            S2Think = S2 + 6,
            S2OldNormal = S2 + 7,
         S2Cube = S2 + 8,
            S2CubeTick = S2 + 9,
            S2Cx = S2 + 10,
            S2Cy = S2 + 11,
            S2Cz = S2 + 12,
            S2Fx = S2 + 13,
            S2Fy = S2 + 14,
            S2Fz = S2 + 15,
            S2Tx = S2 + 16,
            S2Ty = S2 + 17,
            S2Tz = S2 + 18,
            S2MvT0 = S2 + 19,
            S2MvT1 = S2 + 20,
         S2ShootX = S2 + 21,
            S2ShootY = S2 + 22,
            S2LastSeat = S2 + 23,
            S2Carrier = S2 + 24,
            S2Pick = S2 + 25,
            S2PickEnd = S2 + 26,
            S2PickNext = S2 + 27,
            S2RemainLast = S2 + 28,
            S2GetTick = S2 + 29,
            S2SlowNext = S2 + 30,
         S2Slow = S2 + 31 /* 4 x (pct, until) */,
            S2Tor = S2 + 39,
            S2TorTick = S2 + 40,
            S2TorX = S2 + 41,
            S2TorY = S2 + 42 /* px x 100 */,
            S2TorVx = S2 + 43,
            S2TorVy = S2 + 44 /* px/s x 100 */,
            S2TorSpd = S2 + 45,
         S2TorGap = S2 + 46,
            S2TorHit = S2 + 47,
            S2TorChk = S2 + 48,
            S2TorSpdNext = S2 + 49,
            S2TorOn = S2 + 50,
            S2TorBorn = S2 + 51,
            S2Thorn = S2 + 53,
            S2ThornNext = S2 + 54,
            S2Bmv = S2 + 55 /* fromX fromY fromZ toX toY toZ t0 t1 curve */,
         S2Runs = S2 + 64,
            S2Result = S2 + 65,
            S2CubeEnd = S2 + 66,
            S2Drops = S2 + 67,
            S2Picks = S2 + 68,
            S2MvCurve = S2 + 69,
         S2Push = S2 + 70 /* 4 x (dir, until) */,
            S2Protect = S2 + 78 /* parry protection until */,
            S2Parries = S2 + 79,
            S2Len = 80;
        public const int S2ActA7 = 1, S2ActCube = 3, S2ActE7 = 2; // boss: attack_7, the Action_Cube wait between, etc_7
        public const int CubeFollow = 0, CubeSet = 1, CubeDrop = 2, CubeWait = 3, CubeShoot = 4, CubeFail = 6, CubeToNabel = 7, CubeWaitPermanent = 8;
        public const int TorStart = 0, TorLoop = 1, TorEnd = 2, TorLoopDisable = 3, TorEndDisable = 4;
        public const int S2A7Ms = 7040,
            S2E7Ms = 13260,
            S2RemainMax = 9800,
            S2RemainFail = 800,
            S2CastMax = 51000,
            S2PickMs = 400,
            S2PickR = 150,
            S2PickCancelR = 200,
            S2DriveMs = 10000,
         S2TorHitR = 160,
            S2TorWarn = 340,
            S2ThornHitMs = 300,
            S2ThornLastMs = 5400,
            S2GroggyMs = 15000,
            S2DropMs = 300,
            S2DropSetMs = 400,
            S2ToNabelMs = 840,
            S2FailMs = 1080;
        public const float S2TorBonus = 20f, S2ThornBonus = 500f;
        public const string NabelSm2Tag = "NabelSm2", NabelSm2ThornTag = "NabelSm2Thorn";
        static readonly int[] S2NormalPool = { 29, 29, 29, 30, 30, 30, 31, 31 };
        public bool NabelSm2Running => NabelP1Wx.Length > S2Act && NabelP1Wx[S2Act] >= 0;

        // [SET NEUTRALIZE LIMIT] 1 from attack_7 f39 until etc_7 f0 (the gauge cannot reach the neutralize)
        public bool NabelSm2NeutralizeLimited => NabelPhase1Active
            && NabelSm2Running
            && NabelP1Wx[S2Start] >= 0
            && NabelP1Wx[S2Act] != S2ActE7;

        public static void InitSm2Slots(int[] a)
        {
            a[S2Act] = -1;
            a[S2Start] = -1;
            a[S2Cube] = -1;
            a[S2MvT1] = -1;
            a[S2LastSeat] = -1;
            a[S2Carrier] = -1;
            a[S2Pick] = -1;
            a[S2Tor] = -1;
            a[S2Thorn] = -1;
            a[S2Bmv + 7] = -1;
            a[S2OldNormal] = -1;
            a[S2CubeEnd] = -1;

            for (int k = 0; k < 4; k++)
            {
                a[S2Slow + k * 2 + 1] = -1;
                a[S2Push + k * 2 + 1] = -1;
            }

            a[S2Protect] = -1;
        }

        int S2T(int ms) => NabelP1Wx[S2ActTick] + MsTicksI(ms);

        bool S2At(int ms) => TickIndex == S2T(ms);

        public int S2ActMs(float tick) => (int)Math.Round((tick - NabelP1Wx[S2ActTick]) * 1000f / 60f);

        int S2Ms(int fromTick) => (int)Math.Round((TickIndex - fromTick) * 1000f / 60f);

        // ---- entry / exit ----
        void BeginNabelSm2()
        {
            S2ForGuests(S2OpInit, RosterGuestMask, false);
            var w = NabelP1Wx;
            w[S2Runs]++;
            w[S2Result] = 0;
            w[S2Success] = 0;
            w[S2Start] = -1;
            w[S2Remain] = S2RemainMax;
            w[S2LastSeat] = -1;
            w[S2Carrier] = -1;
            w[S2Pick] = -1;
            Boss.PatternName = "만들어진 신 나벨 · 서리 태풍";
            Emit("NabelSm2Start", Boss.Position, w[S2Runs], -1);
            S2Set(S2ActA7);
            S2Step(); // round 10 fix: the scheduler runs after UpdateNabelSm2 in the tick, so attack_7 frame 0 (MoveLeft) never fired; run it now
        }

        void S2Set(int act)
        {
            var w = NabelP1Wx;
            w[S2Act] = act;
            w[S2ActTick] = TickIndex;
            w[S2Bmv + 7] = -1;

            if (act == S2ActA7)
            {
                PlayNabelP1Body(P1BodyAttack + 7);
            }
            else if (act == S2ActE7)
            {
                PlayNabelP1Body(P1BodyEtc + 7);
            }

            Emit("NabelSm2Act", Boss.Position, act, -1);
        }

        void EndNabelSm2(int result)
        {
            var w = NabelP1Wx;
            w[S2Result] = result;
            w[S2Act] = -1;
            w[S2Start] = -1;
            w[S2Bmv + 7] = -1;
            w[WxBusy] = TickIndex;
            Emit("NabelSm2End", Boss.Position, result, -1);
        }

        // ---- boss motion ----
        void S2Move(int t0, int t1, float x, float y, float z, int curve)
        {
            var w = NabelP1Wx;
            w[S2Bmv] = (int)Math.Round(BossPx);
            w[S2Bmv + 1] = (int)Math.Round(BossPy);
            w[S2Bmv + 2] = (int)Math.Round(NabelBossZ);
            w[S2Bmv + 3] = (int)Math.Round(x);
            w[S2Bmv + 4] = (int)Math.Round(y);
            w[S2Bmv + 5] = (int)Math.Round(z);
            w[S2Bmv + 6] = S2T(t0);
            w[S2Bmv + 7] = Math.Max(S2T(t0), S2T(t1));
            w[S2Bmv + 8] = curve;
        }

        static float Curve(int c, float u) => c == 1
            ? 2 * u - u * u
            : c == 2 ? u * u : u; // 1 ACCEL, 2 REVERSE ACCEL, 0 UNIFORM (NOTES 189-205)
        void UpdateS2Move()
        {
            var w = NabelP1Wx;

            if (w[S2Bmv + 7] < 0 || TickIndex < w[S2Bmv + 6])
            {
                return;
            }

            float u = w[S2Bmv + 7] <= w[S2Bmv + 6] ? 1f : Math.Min(1f, (TickIndex - w[S2Bmv + 6]) / (float)(w[S2Bmv + 7] - w[S2Bmv + 6]));
            float k = Curve(w[S2Bmv + 8], u);
            Boss.Position = Map(w[S2Bmv] + (w[S2Bmv + 3] - w[S2Bmv]) * k, w[S2Bmv + 1] + (w[S2Bmv + 4] - w[S2Bmv + 1]) * k);
            NabelBossZ = w[S2Bmv + 2] + (w[S2Bmv + 5] - w[S2Bmv + 2]) * k;

            if (u >= 1)
            {
                w[S2Bmv + 7] = -1;
            }
        }

        // ---- per tick (from UpdateNabelP1Weather) ----
        void UpdateNabelSm2()
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen)
            {
                return;
            }

            if (w[S2Act] >= 0)
            {
                S2Step();

                if (w[S2Act] >= 0)
                {
                    UpdateS2Move();
                }
            }

            UpdateS2Cube();
            UpdateS2Tornado();
            UpdateS2Thorns();
            UpdateS2Slow();
            UpdateS2Push();
            S2ForGuests(S2OpTick, GuestPartyMask, false);
        }

        void S2Step()
        {
            var w = NabelP1Wx;

            if (w[S2Act] == S2ActA7)
            {
                if (S2At(0))
                {
                    w[S2Success] = 0;
                    S2Move(0, 660, 303, 365, 100, 1);
                } // MoveLeft f0..f3 ACCEL
                if (S2At(360))
                {
                    NabelBossFacing = 1; // f3 SET DIRECTION RIGHT
                }

                if (S2At(2160))
                { // f15 CreateCube + CastingEff + MagicCircle (drawn by the client from the cube's state)
                    w[S2ShootX] = 700 + (int)(NextRandom() % 51) + 50;
                    w[S2ShootY] = 260 + (int)(NextRandom() % 21) + 150;
                    S2MakeCube();
                    S2ForGuests(S2OpCube, GuestPartyMask, false);
                }

                if (S2At(2760))
                {
                    S2TornadoCreate();
                    S2ForGuests(S2OpTornado, GuestPartyMask, false);
                }

                if (S2At(5080))
                {
                    NabelBossFacing = 1;
                    S2Move(5080, 5120, BossPx + 50, BossPy, NabelBossZ, 1);
                } // Walk f34 OFFSET +50 ACCEL
                if (S2At(5280))
                {
                    if (w[S2Cube] >= 0)
                    {
                        S2CubeShoot();
                    }

                    S2ForGuests(S2OpShoot, GuestPartyMask, false);
                } // f38 cube custom 4
                if (S2At(5340))
                {
                    w[S2Start] = TickIndex;
                    w[S2Remain] = S2RemainMax;
                    w[S2ProcNext] = TickIndex + MsTicksI(100);
                    w[S2Think] = TickIndex + MsTicksI(S2A7Ms - 5340);
                    S2ForGuests(S2OpStart, GuestPartyMask, false);
                }

                if (S2At(S2A7Ms))
                {
                    S2Set(S2ActCube);
                }
            }
            else if (w[S2Act] == S2ActCube)
            {
                // Action_Cube.lua: think 300 ms, 50 % -> attack_3 (normals 29 / 30 / 31, not built)
                if (TickIndex >= w[S2Think])
                {
                    w[S2Think] = TickIndex + MsTicksI(P1ThinkMs);
                    w[WxThinks]++;

                    if (NextRandom() % 100 < 50)
                    {
                        int pick = PickExcept(S2NormalPool, w[S2OldNormal]);
                        w[S2OldNormal] = pick;
                        w[WxUnbuilt]++;
                        Emit("NabelP1Unbuilt", Boss.Position, pick, -1);
                    }
                }
            }
            else if (w[S2Act] == S2ActE7)
            {
                StepS2E7();
            }

            // PROC 4 Snow Main Select Action (CHECK TIME 100 from f39)
            if (w[S2Start] >= 0 && w[S2Act] != S2ActE7 && TickIndex >= w[S2ProcNext])
            {
                w[S2ProcNext] += MsTicksI(100);

                if (w[S2Remain] <= S2RemainFail || TickIndex >= w[S2Start] + MsTicksI(S2CastMax) || S2GuestFailing())
                {
                    S2Attack2(); // any party's floor timer (12-player: the original end condition over every party's cube)
                }
            }
        }

        // attack_2 f0 (SetSnowPatternEnd, snowman appendages off, leftovers destroyed, success by time) -> SNOW_MAIN_2 2 = etc_7
        void S2Attack2()
        {
            var w = NabelP1Wx;
            bool success = TickIndex >= w[S2Start] + MsTicksI(S2CastMax);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id > 3)
                {
                    continue;
                }

                int o = WxZomb0 + p.Id * 5;
                w[o] = 0;

                if (w[o + 2] >= 0)
                {
                    NabelP1ZombieRelease(p, o, false);
                }
            } // REMOVE APPENDAGE NABEL SNOWMAN APPENDAGE + RemoveSnowman
            PlayNabelP1Body(P1BodyAttack + 2);
            w[S2Success] = success ? 1 : 0;
            Emit("NabelSm2Verdict", Boss.Position, w[S2Success], -1);
            S2Set(S2ActE7);
        }

        void StepS2E7()
        {
            var w = NabelP1Wx;
            bool ok = w[S2Success] != 0;

            if (S2At(0))
            {
                S2Move(0, 1080, NabelP1MapCenterX, NabelP1CenterY - 50, 150, 1); // Move f0..f3 ACCEL
            }

            if (S2At(120))
            {
                if (w[S2Cube] >= 0)
                {
                    if (ok)
                    {
                        S2CubeState(CubeWaitPermanent);
                    }
                    else
                    {
                        S2CubeState(CubeFail);
                    }
                }

                S2ForGuests(S2OpVerdict, RosterGuestMask, ok);
            } // f1
            if (S2At(1440))
            {
                S2Move(1440, 1920, BossPx, BossPy, NabelBossZ + 10, 1); // Up f7..f10
            }

            if (S2At(3280))
            {
                if (w[S2Cube] >= 0 && w[S2Cube] != CubeFail)
                {
                    S2CubeToNabel();
                }

                S2ForGuests(S2OpToNabel, RosterGuestMask, false);
            } // f28
            if (S2At(4250) && ok)
            { // f32 GROGGY 0 (etc_59, o:groggy_max_time 15000) -- the project's groggy window
                NabelVulnerableUntilTick = TickIndex + MsTicksI(S2GroggyMs);
                Boss.PatternName = "패턴 파훼 · 받는 피해 증가";
                EndNabelSm2(1);
                w[WxBusy] = TickIndex + MsTicksI(S2GroggyMs);
                PlayNabelP1Body(P1BodyGroggy);
                return;
            }

            if (S2At(4300) && !ok)
            {
                w[S2Thorn] = TickIndex;
                w[S2ThornNext] = TickIndex + MsTicksI(S2ThornHitMs);
                Emit("NabelSm2Thorns", Map(NabelP1MapCenterX, NabelP1CenterY + 10), 0, -1);
            } // f33 Maker ARG 3
            if (S2At(7060))
            {
                S2Move(7060, 7900, BossPx, BossPy, 70, 1); // Down f94..f98
            }

            if (S2At(7900))
            {
                S2Move(7900, 8100, BossPx, BossPy, NabelBossZ + 20, 0); // Re-Up f99..f100
            }

            if (S2At(9260))
            {
                S2Move(9260, 11260, BossPx, BossPy, NabelP1BossHeight, 0); // Land f104 UNIFORM
            }

            if (S2At(S2E7Ms))
            {
                Boss.PatternName = "만들어진 신 나벨 · " + NabelWeatherName(w[WxWeather]) + " " + w[WxLv] + "단계";
                EndNabelSm2(2);
            }
        }

        // ---- cube ----
        public Vector2 S2CubePos()
        {
            var w = NabelP1Wx;
            return new Vector2(w[S2Cx], w[S2Cy]);
        }

        void S2CubeTo(int state, float x, float y, float z, int dummy)
        {
            var w = NabelP1Wx;
            w[S2Cx] = (int)Math.Round(x);
            w[S2Cy] = (int)Math.Round(y);
            w[S2Cz] = (int)Math.Round(z);
            S2CubeState(state);
        }

        void S2CubeState(int state)
        {
            var w = NabelP1Wx;
            int old = w[S2Cube];
            w[S2Cube] = state;
            w[S2CubeTick] = TickIndex;
            w[S2MvT1] = -1;

            if (state == CubeSet)
            {
                w[S2RemainLast] = TickIndex;
                w[S2Pick] = -1;
                w[S2PickNext] = TickIndex + MsTicksI(50);
            }

            if (state == CubeFollow)
            {
                w[S2GetTick] = TickIndex;
                w[S2SlowNext] = TickIndex + MsTicksI(500);
                w[S2Picks]++;
            }

            if (state == CubeWaitPermanent)
            {
                S2CubeMove(w[S2Cx], w[S2Cy], w[S2Cz] + 20, 660, 0);
            }

            if (state == CubeFail)
            {
                w[S2CubeEnd] = TickIndex + MsTicksI(S2FailMs);
            }

            if (old == CubeFollow && state != CubeFollow)
            {
                w[S2Carrier] = -1;
            }

            Emit("NabelSm2CubeState", Map(w[S2Cx], w[S2Cy]), state, -1);
        }

        void S2CubeMove(float x, float y, float z, int ms, int curve)
        {
            var w = NabelP1Wx;
            w[S2Fx] = w[S2Cx];
            w[S2Fy] = w[S2Cy];
            w[S2Fz] = w[S2Cz];
            w[S2Tx] = (int)Math.Round(x);
            w[S2Ty] = (int)Math.Round(y);
            w[S2Tz] = (int)Math.Round(z);
            w[S2MvT0] = TickIndex;
            w[S2MvT1] = TickIndex + Math.Max(1, MsTicksI(ms));
            w[S2MvCurve] = curve;
        }

        void S2CubeShoot()
        {
            var w = NabelP1Wx;
            S2CubeState(CubeShoot);
            double dx = w[S2ShootX] - w[S2Cx], dy = w[S2ShootY] - w[S2Cy], dz = -w[S2Cz];
            S2CubeMove(w[S2ShootX], w[S2ShootY], 0, (int)Math.Round(Math.Sqrt(dx * dx + dy * dy + dz * dz) / 5000.0 * 1000), 0);
        } // [SPEED] 5000 UNIFORM
        void S2CubeToNabel()
        { // tonabel: toward Nabel (x - 50 dir, y + 1, z), SPLINE through MAP (x - 700 dir, y - 600) -- drawn as a quadratic curve
            var w = NabelP1Wx;
            S2CubeState(CubeToNabel);
            int dir = w[S2Cx] < BossPx ? 1 : -1; // the cube turns to face Nabel; dir = the cube's facing
            w[S2ShootX] = (int)Math.Round(BossPx - 700 * dir);
            w[S2ShootY] = (int)Math.Round(BossPy - 600);
            S2CubeMove(BossPx - 50 * dir, BossPy + 1, NabelBossZ, S2ToNabelMs, 9);
        }

        void S2CubeDrop(int lastSeat)
        {
            var w = NabelP1Wx;
            w[S2LastSeat] = lastSeat;
            w[S2Drops]++;
            S2CubeState(CubeDrop);
            float x = NabelP1MapCenterX + (int)(NextRandom() % 401) - 200, y = NabelP1CenterY + (int)(NextRandom() % 101) - 50 + 130;
            S2CubeMove(x, y, 0, S2DropMs, 0);
            Emit("NabelSm2Drop", Map(w[S2Cx], w[S2Cy]), lastSeat, -1);
        }

        PlayerState S2Player(int id)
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

        bool S2CanPick(PlayerState p) => p != null
            && S2PartyOk(p)
            && p.Hp > 0
            && !p.Departed
            && !p.Disconnected
            && p.RoomId == BossRoom
            && p.JumpHeight <= 0
            && NabelP1ZombieOf(p.Id) < 0; // 프로젝트 해석 (c)
        int S2Dist(PlayerState p, float x, float y)
        {
            float dx = NabelArena.Px(p.Position.x) - x;
            double dy = Math.Truncate((NabelArena.Py(p.Position.y) - y) / .29);
            return (int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy));
        }

        void UpdateS2Cube()
        {
            var w = NabelP1Wx;
            int st = w[S2Cube];

            if (st < 0)
            {
                return;
            }

            if (w[S2MvT1] >= 0)
            { // interpolation
                float u = Math.Min(1f, (TickIndex - w[S2MvT0]) / (float)Math.Max(1, w[S2MvT1] - w[S2MvT0]));
                float k = w[S2MvCurve] == 9 ? u : Curve(w[S2MvCurve], u);

                if (w[S2MvCurve] == 9)
                {
                    float a = (1 - u) * (1 - u), b = 2 * (1 - u) * u, c = u * u;
                    w[S2Cx] = (int)Math.Round(a * w[S2Fx] + b * w[S2ShootX] + c * w[S2Tx]);
                    w[S2Cy] = (int)Math.Round(a * w[S2Fy] + b * w[S2ShootY] + c * w[S2Ty]);
                    w[S2Cz] = (int)Math.Round(w[S2Fz] + (w[S2Tz] - w[S2Fz]) * u);
                }
                else
                {
                    w[S2Cx] = (int)Math.Round(w[S2Fx] + (w[S2Tx] - w[S2Fx]) * k);
                    w[S2Cy] = (int)Math.Round(w[S2Fy] + (w[S2Ty] - w[S2Fy]) * k);
                    w[S2Cz] = (int)Math.Round(w[S2Fz] + (w[S2Tz] - w[S2Fz]) * k);
                }

                if (u >= 1)
                {
                    w[S2MvT1] = -1;

                    if (st == CubeShoot)
                    {
                        S2CubeState(CubeSet);
                        Emit("NabelSm2CubeLand", Map(w[S2Cx], w[S2Cy]), 0, -1);
                        return;
                    } // behaviour 1: landing effects, SHAKING 8 600 -> Set
                    if (st == CubeToNabel)
                    {
                        S2CubeState(CubeFail);
                        Emit("NabelSm2CubeHitNabel", Boss.Position, 0, -1);
                        return;
                    } // f14: flash, shake, parry-success hit effect -> Fail
                }
            }

            int age = S2Ms(w[S2CubeTick]);

            if (st == CubeWait && age > 5000 && w[S2MvT1] < 0)
            {
                S2CubeShoot();
                return;
            } // CHECK TIME 5000 (the boss's f38 comes first)
            if (st == CubeShoot && age >= 3000)
            {
                S2CubeState(CubeSet);
                return;
            } // CHECK TIME EX 3000 safety
            if (st == CubeDrop && age >= S2DropSetMs)
            {
                S2CubeState(CubeSet);
                return;
            }

            if (st == CubeFail && TickIndex >= w[S2CubeEnd])
            {
                w[S2Cube] = -1;
                Emit("NabelSm2CubeGone", Map(w[S2Cx], w[S2Cy]), 0, -1);
                return;
            }

            if (st == CubeSet)
            {
                // floor timer (only here): remain -= elapsed whenever more than 100 ms passed since the last update
                int since = S2Ms(w[S2RemainLast]);

                if (since > 100 && w[S2Start] >= 0)
                {
                    w[S2Remain] = Math.Max(0, w[S2Remain] - since);
                    w[S2RemainLast] = TickIndex;
                }
                else if (w[S2Start] < 0)
                {
                    w[S2RemainLast] = TickIndex;
                }

                if (TickIndex >= w[S2PickNext])
                {
                    w[S2PickNext] += MsTicksI(50);

                    if (w[S2Pick] < 0)
                    { // WaitPickUpCasting: the nearest pickable player within 150 who is not lastSeat
                        PlayerState best = null;
                        int bd = int.MaxValue;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (!S2CanPick(p) || p.Id == w[S2LastSeat])
                            {
                                continue;
                            }

                            int d = S2Dist(p, w[S2Cx], w[S2Cy]);

                            if (d <= S2PickR && d < bd)
                            {
                                bd = d;
                                best = p;
                            }
                        }

                        if (best != null)
                        {
                            w[S2Pick] = best.Id;
                            w[S2PickEnd] = TickIndex + MsTicksI(S2PickMs);
                            Emit("NabelSm2PickCast", best.Position, S2PickMs, best.Id);
                        }
                    }
                    else
                    { // CheckDistanceOverWhilePickupCasting
                        var p = S2Player(w[S2Pick]);

                        if (p == null || !S2CanPick(p) || S2Dist(p, w[S2Cx], w[S2Cy]) > S2PickCancelR)
                        {
                            w[S2Pick] = -1;
                            Emit("NabelSm2PickCancel", Boss.Position, 0, -1);
                        }
                    }
                }

                if (w[S2Pick] >= 0 && TickIndex >= w[S2PickEnd])
                { // casting done -> FollowOn -> TeleportToTarget -> Follow
                    var p = S2Player(w[S2Pick]);
                    w[S2Pick] = -1;

                    if (p != null && S2CanPick(p))
                    {
                        w[S2Carrier] = p.Id;
                        S2CubeState(CubeFollow);
                        S2CubeOnCarrier(p);
                    }
                }

                return;
            }

            if (st == CubeFollow)
            {
                var p = S2Player(w[S2Carrier]);

                if (p == null || p.Departed || p.Disconnected || p.RoomId != BossRoom)
                {
                    S2CubeDrop(-1);
                    return;
                } // no move parent -> lastSeat -1
                if (p.Hp <= 0)
                {
                    S2CubeDrop(p.Id);
                    return;
                }                                                 // die state 2 / 3 -> lastSeat = seat
                if (NabelP1ZombieOf(p.Id) >= 0)
                {
                    int keep = w[S2LastSeat];
                    S2CubeDrop(keep);
                    return;
                }           // isRideOn() == 2 (프로젝트 해석 d)
                S2CubeOnCarrier(p);

                if (TickIndex >= w[S2SlowNext])
                {
                    w[S2SlowNext] += MsTicksI(500); // T_Slow CHECK TIME EX 500
                    int rate = Math.Max(
                        0,
                        Math.Min(
                            100,
                            (int)Math.Round(100.0 * S2Ms(w[S2GetTick]) / S2DriveMs))); // getUniformVelocity(0, 100, t, 10000) (프로젝트 해석 b)
                    int k = S2Seat(p);

                    if (k >= 0 && k < 4)
                    {
                        w[S2Slow + k * 2] = rate;
                        w[S2Slow + k * 2 + 1] = TickIndex + MsTicksI(1000);
                    }
                }
            }
        }

        void S2CubeOnCarrier(PlayerState p)
        {
            var w = NabelP1Wx;
            w[S2Cx] = (int)Math.Round(NabelArena.Px(p.Position.x));
            w[S2Cy] = (int)Math.Round(NabelArena.Py(p.Position.y)) + 1;
            w[S2Cz] = (int)Math.Round(p.JumpHeight * ProtoSlashRules.HeightPx) + 150;
        }

        // a monster hit on the carrier (RaidSimulation.cs damage path; a parried hit never gets there): lastSeat = carrier -> Drop
        void NabelSm2PlayerDamaged(PlayerState p, AttackZone zone)
        {
            NabelH1PlayerDamaged(p, zone); // round 10: 작열 1 carried beads (RaidSimulation.NabelHeatMain1.cs)
            if (S2GuestOf(p) && s2Party < 0)
            {
                S2SwapIn(PartyOf(p));

                try
                {
                    S2Damaged(p, zone);
                }
                finally
                {
                    S2SwapOut();
                }

                return;
            }

            if (s2Party >= 0 && (p == null || PartyOf(p) != s2Party))
            {
                return; // never nested (hits are zones, applied outside the swap)
            }

            S2Damaged(p, zone);
        }

        void S2Damaged(PlayerState p, AttackZone zone)
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen || w[S2Cube] != CubeFollow || w[S2Carrier] != p.Id || zone == null || zone.FromPlayer)
            {
                return;
            }

            S2CubeDrop(p.Id);
            // round 7 (user: 영상 기준으로 구현): SUPER DAMAGE [PUSH VELOCITY] 500 [Y] 0 [PUSH TIME] 200 [MOTION SIT] 150 [MOTION DELAY] 100 on the carrier.
            //  프로젝트 해석: pushed along x away from the hit's centre at 500 px/s for 200 ms (100 px), unable to act for 150 + 100 ms.
            int k = S2Seat(p);

            if (k >= 0 && k < 4)
            {
                int o = S2Push + k * 2;
                float dx = NabelArena.Px(p.Position.x) - NabelArena.Px(zone.Center.x);

                if (Math.Abs(dx) < 1f)
                {
                    dx = NabelArena.Px(p.Position.x) - BossPx;
                }

                w[o] = dx >= 0 ? 1 : -1;
                w[o + 1] = TickIndex + MsTicksI(200);
                p.StunTime = Mathf.Max(p.StunTime, .25f);
                Emit("NabelSm2Push", p.Position, w[o], p.Id);
            }
        }

        void UpdateS2Push()
        {
            var w = NabelP1Wx;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!S2PartyOk(p))
                {
                    continue;
                }

                int k = S2Seat(p);

                if (k < 0 || k > 3)
                {
                    continue;
                }

                int o = S2Push + k * 2;

                if (w[o + 1] < 0)
                {
                    continue;
                }

                if (TickIndex > w[o + 1] || p.Hp <= 0)
                {
                    w[o + 1] = -1;
                    continue;
                }

                p.Position = NabelP1Clamp(Map(NabelArena.Px(p.Position.x) + w[o] * 500f * FixedStep, NabelArena.Py(p.Position.y)));
            }
        }

        // a parried monster hit on the carrier (ON DAMAGE ... IS CHARACTER PARRYING ACTIVE STATE, RaidSimulation.cs parry path): the cube stays;
        //  behaviour 5 = APPENDAGE 1000 ms MOVE SPEED RATE 1 (SAME TYPE DELETE: the slow is replaced) on the carrier, trigger 4 on (CHECK TIME EX 300 ->
        //  T_Slow on again), T_Slow off. 프로젝트 해석: MOVE SPEED RATE 1 = +1 %; T_Slow restarts its 500 ms clock when switched back on.
        void NabelSm2PlayerParried(PlayerState p)
        {
            if (p != null && S2GuestOf(p) && s2Party < 0 && NabelP1Wx.Length >= WxLen)
            {
                S2SwapIn(PartyOf(p));

                try
                {
                    S2Parried(p);
                }
                finally
                {
                    S2SwapOut();
                }

                return;
            }

            if (s2Party >= 0 && (p == null || PartyOf(p) != s2Party))
            {
                return;
            }

            S2Parried(p);
        }

        void S2Parried(PlayerState p)
        {
            int k = p == null ? -1 : S2Seat(p);
            var w = NabelP1Wx;

            if (p == null || w.Length < WxLen || w[S2Cube] != CubeFollow || w[S2Carrier] != p.Id || k < 0 || k > 3)
            {
                return;
            }

            w[S2Slow + k * 2] = -1;
            w[S2Slow + k * 2 + 1] = TickIndex + MsTicksI(1000);
            w[S2SlowNext] = TickIndex + MsTicksI(300 + 500);
            w[S2Protect] = TickIndex + MsTicksI(1000);
            w[S2Parries]++;
            Emit("NabelSm2Protect", p.Position, 0, p.Id);
        }

        // MOVE SPEED RATE -cur_slow_rate (APPENDAGE 1000 ms, SAME TYPE DELETE): the movement factor of a carrier
        public float NabelSm2SpeedRate(PlayerState p)
        {
            var w = NabelP1Wx;
            int k = p == null ? -1 : S2Seat(p);

            if (p == null || k < 0 || k > 3 || w.Length < WxLen)
            {
                return 1f;
            }

            int o = S2Slow + k * 2;

            if (S2GuestOf(p) && s2Party < 0)
            {
                w = Interfere;
                o = S2Base(PartyOf(p)) + (S2Slow - S2) + k * 2;
            } // a guest party's own block
            if (w[o + 1] < 0 || TickIndex >= w[o + 1])
            {
                return 1f;
            }

            return Math.Max(0f, 1f - w[o] / 100f);
        }

        void UpdateS2Slow()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 4; k++)
            {
                int o = S2Slow + k * 2;

                if (w[o + 1] >= 0 && TickIndex >= w[o + 1])
                {
                    w[o + 1] = -1;
                    w[o] = 0;
                }
            }
        }

        // ---- tornado 109120778 ----
        void S2TornadoCreate()
        {
            var w = NabelP1Wx;
            w[S2TorX] = 150 * 100;
            w[S2TorY] = 408 * 100;
            w[S2TorVx] = w[S2TorVy] = 0;
            w[S2TorSpd] = 150;
            w[S2TorOn] = 0;
            w[S2TorBorn] = TickIndex;
            S2TorState(TorLoopDisable);
            Emit("NabelSm2Tornado", Map(150, 408), 0, -1);
        }

        void S2TorState(int st)
        {
            var w = NabelP1Wx;
            w[S2Tor] = st;
            w[S2TorTick] = TickIndex;
            w[S2TorChk] = TickIndex + MsTicksI(50);

            if (st == TorLoop)
            {
                w[S2TorHit] = TickIndex + MsTicksI(50);
                w[S2TorSpdNext] = TickIndex + MsTicksI(100);
            }

            if (st == TorLoopDisable || st == TorEnd || st == TorEndDisable)
            {
                w[S2TorVx] = w[S2TorVy] = 0;
            }

            Emit("NabelSm2TornadoState", Map(w[S2TorX] / 100f, w[S2TorY] / 100f), st, -1);
        }
        public Vector2 S2TornadoPx => new Vector2(NabelP1Wx[S2TorX] / 100f, NabelP1Wx[S2TorY] / 100f);

        void S2Homing()
        { // CHECK GAP 150: sample the cube, heading toward it (depth / 0.29), vx = cos h v, vy = 0.29 sin h v (프로젝트 해석 a: snap)
            var w = NabelP1Wx;
            double dx = w[S2Cx] - w[S2TorX] / 100.0, dy = (w[S2Cy] - w[S2TorY] / 100.0) / .29, h = Math.Atan2(dy, dx);
            w[S2TorVx] = (int)Math.Round(Math.Cos(h) * w[S2TorSpd] * 100);
            w[S2TorVy] = (int)Math.Round(.29 * Math.Sin(h) * w[S2TorSpd] * 100);
            w[S2TorGap] = TickIndex + MsTicksI(150);
        }

        void UpdateS2Tornado()
        {
            var w = NabelP1Wx;
            int st = w[S2Tor];

            if (st < 0)
            {
                return;
            }

            int age = S2Ms(w[S2TorTick]);

            if (st == TorEnd && age >= 960 || st == TorEndDisable && age >= 1000)
            {
                w[S2Tor] = -1;
                return;
            }

            if (st == TorEnd || st == TorEndDisable)
            {
                return;
            }

            bool cube = w[S2Cube] >= 0;

            if (st == TorLoopDisable)
            {
                if (age >= 300)
                {
                    w[S2TorOn] = 1; // f3 (LIMIT 1): CheckCube on (stays on: 프로젝트 해석 e)
                }

                if (TickIndex >= w[S2TorChk])
                {
                    w[S2TorChk] += MsTicksI(50);

                    if (!cube)
                    {
                        S2TorState(TorEndDisable);
                        return;
                    }

                    if (w[S2TorOn] != 0 && w[S2Cube] == CubeFollow)
                    {
                        w[S2TorSpd] = 150;
                        S2Homing();
                        S2TorState(TorStart);
                        return;
                    }
                }
            }
            else if (st == TorStart)
            {
                if (age >= 300)
                {
                    S2TorState(TorLoop);
                    return;
                }
            }
            else if (st == TorLoop)
            {
                if (TickIndex >= w[S2TorChk])
                {
                    w[S2TorChk] += MsTicksI(50);

                    if (!cube)
                    {
                        S2TorState(TorEnd);
                        return;
                    }

                    if (w[S2Cube] != CubeFollow)
                    {
                        S2TorState(TorLoopDisable);
                        return;
                    } // SET USE HOMING 0 -> Loop_Disable
                }

                if (TickIndex >= w[S2TorSpdNext])
                {
                    w[S2TorSpdNext] += MsTicksI(100);
                    w[S2TorSpd] = Math.Min(w[S2TorSpd] + 6, 300);
                } // CHANGE USE HOMING INFO
                if (TickIndex >= w[S2TorGap])
                {
                    S2Homing();
                }

                if (TickIndex >= w[S2TorHit])
                {
                    w[S2TorHit] += MsTicksI(50); // damage: distance <= 160, ZPOS <= 500
                    float tx = w[S2TorX] / 100f, ty = w[S2TorY] / 100f;

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!SmAlive(p) || !S2PartyOk(p) || p.JumpHeight * ProtoSlashRules.HeightPx > 500 || S2Dist(p, tx, ty) > S2TorHitR)
                        {
                            continue;
                        }

                        SmHit(p, S2TorBonus, NabelSm2Tag, true, 0);
                        NabelP1SnowHitPlayer(p, 10);
                    } // reaction none; [custom damage] [nabel snow] 10
                }
            }

            if (w[S2TorVx] != 0 || w[S2TorVy] != 0)
            {
                w[S2TorX] += (int)Math.Round(w[S2TorVx] * FixedStep);
                w[S2TorY] += (int)Math.Round(w[S2TorVy] * FixedStep);
            }
        }

        // ---- failure: icethornringmaker ARG 3 (Center, DUMMY 190 x 30 ms) ----
        void UpdateS2Thorns()
        {
            var w = NabelP1Wx;

            if (w[S2Thorn] < 0)
            {
                return;
            }

            int age = S2Ms(w[S2Thorn]);

            if (age >= 5700)
            {
                w[S2Thorn] = -1;
                return;
            }

            if (TickIndex < w[S2ThornNext])
            {
                return;
            }

            w[S2ThornNext] += MsTicksI(S2ThornHitMs);

            if (age >= S2ThornLastMs)
            {
                return; // frame index < 180
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (SmAlive(p))
                {
                    SmHit(p, S2ThornBonus, NabelSm2ThornTag, false, 0);
                }
            } // WHICH ENEMY, no range
        }
        // display helpers
        public int NabelSm2RemainSeconds => NabelP1Wx[S2Remain] / 1000;

        void S2MakeCube()
        { // f15 CreateCube + CastingEff + MagicCircle (drawn by the client from the cube's state)
            var w = NabelP1Wx;
            S2CubeTo(CubeWait, BossPx + 80 * NabelBossFacing, BossPy - 10, 80, 0);
            var c = S2CubePos();
            float dx = -105, dz = 80; // the cube faces RIGHT (basic ON SET): own -105 = left
            int ms = (int)Math.Round(Math.Sqrt(dx * dx + dz * dz) / 200.0 * 1000); // [SPEED] 200 (px / s)
            S2CubeMove(c.x + dx, c.y, w[S2Cz] + dz, ms, 1);
            Emit("NabelSm2Cube", Map(c.x, c.y), CubeWait, -1);
        }

        // ---- 12-player interfere: one cube per party (user decision 2026-12-06) ----
        //  Every present party other than the owner has its own copy of this pattern's 80 slots in Interfere (S2Base). To run the original code
        //  on it, the block is swapped into NabelP1Wx[S2..] for the call (the boss-level slots stay the owner's: S2BossSlots), then swapped back.
        //  Inside a swap, players of other parties are invisible to the cube / tornado (S2PartyOk) and slow / push are indexed by the seat inside
        //  the party (S2Seat). Thorns, the boss's actions and the verdict stay single. The verdict: the original PROC 4 condition over every
        //  party's cube -- any present party's floor timer <= 800 ends the pattern as a failure; 51 s with none -> success (reading, asked).
        public const int S2OpInit = 0, S2OpTick = 1, S2OpCube = 2, S2OpTornado = 3, S2OpShoot = 4, S2OpStart = 5, S2OpVerdict = 6, S2OpToNabel = 7;
        static readonly int[] S2BossSlots = BuildS2BossSlots();

        static int[] BuildS2BossSlots()
        {
            var l = new System.Collections.Generic.List<int>
            {
                S2Act,
                S2ActTick,
                S2Start,
                S2Success,
                S2ProcNext,
                S2Think,
                S2OldNormal,
                S2Runs,
                S2Result,
                S2Thorn,
                S2ThornNext
            };

            for (int i = 0; i < 9; i++)
            {
                l.Add(S2Bmv + i);
            }

            return l.ToArray();
        }
        [ThreadStatic] static int[] s2Saved;
        int s2Party = -1; // transient (always -1 between calls): the party whose block is in NabelP1Wx[S2..]
        public static int S2Base(int party) => InterfereRules.S2Block + Math.Max(0, Math.Min(InterfereRules.MaxParties - 1, party)) * S2Len;

        bool S2GuestOf(PlayerState p) => InterfereRoster && p != null && PartyOf(p) != InterfereOwnerParty;

        bool S2PartyOk(PlayerState p) => !InterfereRoster || PartyOf(p) == (s2Party >= 0 ? s2Party : InterfereOwnerParty);

        int S2Seat(PlayerState p) => InterfereRoster ? SeatInParty(p) : p.Id;

        void S2SwapIn(int party)
        {
            if (s2Saved == null)
            {
                s2Saved = new int[S2Len];
            }

            var w = NabelP1Wx;
            Array.Copy(w, S2, s2Saved, 0, S2Len);
            Array.Copy(Interfere, S2Base(party), w, S2, S2Len);

            foreach (int i in S2BossSlots)
            {
                w[i] = s2Saved[i - S2];
            }

            s2Party = party;
        }

        void S2SwapOut()
        {
            var w = NabelP1Wx;
            Array.Copy(w, S2, Interfere, S2Base(s2Party), S2Len);
            Array.Copy(s2Saved, 0, w, S2, S2Len);
            s2Party = -1;
        }

        void S2ForGuests(int op, int mask, bool ok)
        {
            if (mask == 0 || NabelP1Wx.Length < WxLen)
            {
                return;
            }

            int sx = NabelP1Wx[S2ShootX], sy = NabelP1Wx[S2ShootY];

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                if ((mask >> q & 1) == 0)
                {
                    continue;
                }

                if (op == S2OpInit)
                {
                    int b = S2Base(q);

                    for (int i = 0; i < S2Len; i++)
                    {
                        Interfere[b + i] = 0;
                    }
                }

                S2SwapIn(q);

                try
                {
                    var w = NabelP1Wx;

                    switch (op)
                    {
                        case S2OpInit:
                            {
                                var a = new int[WxLen];
                                InitSm2Slots(a);
                                Array.Copy(a, S2, w, S2, S2Len);

                                foreach (int i in S2BossSlots)
                                {
                                    w[i] = s2Saved[i - S2];
                                }

                                w[S2Remain] = S2RemainMax;
                                w[S2LastSeat] = -1;
                                w[S2Carrier] = -1;
                                w[S2Pick] = -1;
                                break;
                            }
                        case S2OpTick:
                            UpdateS2Cube();
                            UpdateS2Tornado();
                            UpdateS2Slow();
                            UpdateS2Push();
                            break;
                        case S2OpCube:
                            w[S2ShootX] = sx;
                            w[S2ShootY] = sy;
                            S2MakeCube();
                            break; // the owner's shoot point (no extra draw)
                        case S2OpTornado:
                            S2TornadoCreate();
                            break;
                        case S2OpShoot:
                            if (w[S2Cube] >= 0)
                            {
                                S2CubeShoot();
                            }

                            break;
                        case S2OpStart:
                            w[S2Remain] = S2RemainMax;
                            w[S2RemainLast] = TickIndex;
                            break;
                        case S2OpVerdict:
                            if (w[S2Cube] >= 0)
                            {
                                if (ok)
                                {
                                    S2CubeState(CubeWaitPermanent);
                                }
                                else
                                {
                                    S2CubeState(CubeFail);
                                }
                            }
                            break;
                        case S2OpToNabel:
                            if (w[S2Cube] >= 0 && w[S2Cube] != CubeFail)
                            {
                                S2CubeToNabel();
                            }

                            break;
                    }
                }
                finally
                {
                    S2SwapOut();
                }
            }
        }

        bool S2GuestFailing()
        {
            int gm = GuestPartyMask;

            if (gm == 0)
            {
                return false;
            }

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                if ((gm >> q & 1) == 0)
                {
                    continue;
                }

                int b = S2Base(q);

                if (Interfere[b + (S2Cube - S2)] >= 0 && Interfere[b + (S2Remain - S2)] <= S2RemainFail)
                {
                    return true;
                }
            }

            return false;
        }

        // the client's view: this array with the local player's party block in the S2 slots (the owner's array itself for the owner party)
        public int[] S2PartyView(int localSlot, ref int[] scratch)
        {
            var w = NabelP1Wx;

            if (!InterfereRoster || localSlot < 0 || localSlot >= Players.Count || w.Length < WxLen)
            {
                return w;
            }

            int party = PartyOfSlot(localSlot);

            if (party == InterfereOwnerParty)
            {
                return w;
            }

            if (scratch == null || scratch.Length != w.Length)
            {
                scratch = new int[w.Length];
            }

            Array.Copy(w, scratch, w.Length);
            Array.Copy(Interfere, S2Base(party), scratch, S2, S2Len);

            foreach (int i in S2BossSlots)
            {
                scratch[i] = w[i];
            }

            return scratch;
        }
    }
}
