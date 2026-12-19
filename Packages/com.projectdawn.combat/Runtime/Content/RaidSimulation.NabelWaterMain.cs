#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 13: Nabel phase-1 rain mains (사양서 Research/nabel-p1-20261121/SPEC-WATER-1.md / SPEC-WATER-2.md).
    //  전류 폭우 = WATER_MAIN_1 (ATTACK 20 21 22 23 24, CUSTOM 40 41 42, ATTACK 33 34 35 37), 내려치는 빛 = WATER_MAIN_2 (ATTACK 26, CUSTOM 49..58).
    //  Source: Research/nabel-p1-20261121/p1-attack-dump.txt, p1-etc-dump.txt, p1-core-dump.txt (proc / create var), p1-water-dump.txt (spear,
    //  warningmark, smallobjectmaker, countermark), p1-water-dump2.txt (ridablewater, burble*, lightprojectile), p1-water-dump3.txt
    //  (waterpatterneatbead), p1-weather-objs-dump.txt (gravityball, electricshoot, areathundermanager, patternbigthunder), p1-icewind-dump2.txt
    //  (smallscreencircle), p1-heat1-dump3.txt (expeffectmaker RingLightning), p1-heat2-atk.txt / p1-atk-all.txt (attack infos);
    //  frame lengths: Research/boss-motion-20261113/nabel1-actions.txt (ANI DELAY lists, copied below).
    //  Built: both boss action chains with ANI timing, the 50 s / 60 s casting timers and their fail branches, success branches (count >= 32
    //  -> etc_42 GROGGY; electric shoots >= 2 at etc_57 f36 -> etc_58 GROGGY), etc_40 / etc_53 selection rules, attack_21 thunder spears,
    //  attack_23 violet warningmark + landing + parrying checker -> SHIELD_SHORT_GROGGY, attack_23 f10 smallscreencircles, etc_41 RingLightning,
    //  etc_50 warningmark + landing earthquake, etc_51 six smallscreencircles, etc_54 rush, etc_55 punchwave, etc_57 damage loop.
    //  NOT built (counted in WxUnbuilt + W1Unbuilt / W2Unbuilt, events NabelW1Unbuilt / NabelW2Unbuilt, codes = object index % 100000):
    //   W1: ridablewater mount (OPTION KEY 6 -- no project input), water beads / burble shooter / light projectiles (the count only rises
    //   through them), waterfloormaker main_1, waterpillarmaker (attack_22 / 33 / 34 / 35 / 23 f6), castingeffect, magic circle.
    //   W2: waterfloormaker main_2, areathundermanager / patternbigthunder, gravity balls, electric shoots (OPTION KEY 106 hotkey grab -- no
    //   project input), water pillars, etc_51 / etc_56 counter (ON DAMAGE BY CHARACTER BASIC ATTACK: no basic-attack class in the project),
    //   etc_52, etc_56 maplineattack lines (ARG 5 = 0 wait mode not read), etc_54 / etc_55 gravity ball calls.
    //  Rule kept (사용자 결정 12차, 작열 2): an empty attack-action tag = engine default = no damage. Attack_23's tag is empty -> its landing
    //   circle hits with bonus 0 (violet, parryable).
    //  프로젝트 해석 (marked in place): (a) "FRAME a b" = from start(a) to start(b + 1) (engine rule NOTES 189); (b) spear Exp circle centred on
    //   the spear = the postarget (Shoot SPEED 5000 reaches it before End f14); (c) warningmark W1 Release keeps the mark where it is;
    //   (d) etc_56 SPLINE treated as straight; (e) CHECK TIME EX 150 REPEAT 15 = 15 hits (first after 150 ms); (f) the smallscreencircle start
    //   ANI ends before exp_time (as 작열 1); (g) [SET DIRECTION] TO MAP XPOS 0 = face left; (h) GROGGY = the 작열 1 groggy (15 s, takes more
    //   damage); o:groggy_bonus_damage 25 (etc_57) is not applied (its base is unknown).
    public partial class RaidSimulation
    {
        public const int W1 = 581, W1Len = 56, W2 = W1 + W1Len, W2Len = 114; // NabelP1Wx slots 581..636 (W1) / 637..750 (W2; round 14 +66 gimmick slots); WxLen = W2 + W2Len
        public const int W1Act = W1,
            W1Tick = W1 + 1,
            W1CastEnd = W1 + 2,
            W1Count = W1 + 3,
            W1Rep = W1 + 4,
            W1Order = W1 + 5,
            W1Last = W1 + 6,
            W1Result = W1 + 7,
            W1Runs = W1 + 8,
            W1Unbuilt = W1 + 9,
         W1Bmv = W1 + 10 /* 9 */,
            W1Sp = W1 + 19 /* 2 x (seat, start, x, y, hit) */,
            W1Mark = W1 + 29 /* seat, x, y, start */,
            W1Parry = W1 + 33,
            W1Ring = W1 + 34,
            W1Check = W1 + 35,
         W1Sc = W1 + 36 /* start, then 4 x (seat, x, y, hit) */,
            W1Rain = W1 + 53,
            W1Hidden = W1 + 54;
        public const int W2Act = W2,
            W2Tick = W2 + 1,
            W2CastEnd = W2 + 2,
            W2Shots = W2 + 3,
            W2Last = W2 + 4,
            W2GbCount = W2 + 5,
            W2GbExec = W2 + 6,
            W2Result = W2 + 7,
            W2Runs = W2 + 8,
            W2Unbuilt = W2 + 9,
         W2Bmv = W2 + 10 /* 9 */,
            W2Mark = W2 + 19 /* seat, x, y, start */,
            W2Success = W2 + 23,
            W2Rush = W2 + 24 /* dir, hit mask */,
            W2Pw = W2 + 26 /* x, y, dir, tick, mask */,
         W2Sc = W2 + 31 /* start, base x, base y, hit mask (6 bits x 4 seats packed by circle) */,
            W2Dmg = W2 + 35,
            W2Rand = W2 + 36,
            W2Hidden = W2 + 37,
            W2Notice = W2 + 38,
            W2ScHit = W2 + 39 /* 6 */;
        // action codes = the body clip codes (attack N = 1000 + N, etc N = 2000 + N)
        public const int WA20 = 1020,
            WA21 = 1021,
            WA22 = 1022,
            WA23 = 1023,
            WA24 = 1024,
            WA33 = 1033,
            WA34 = 1034,
            WA35 = 1035,
            WE37 = 2037,
            WE40 = 2040,
            WE41 = 2041,
            WE42 = 2042,
         WA26 = 1026,
            WE49 = 2049,
            WE50 = 2050,
            WE51 = 2051,
            WE53 = 2053,
            WE54 = 2054,
            WE55 = 2055,
            WE56 = 2056,
            WE57 = 2057,
            WE58 = 2058,
            WE52 = 2052;

        // ANI frame starts (ms) -- nabel1-actions.txt DELAY lists; the last entry is the action length
        static int[] WSt(params int[] ms)
        {
            var r = new int[ms.Length + 1];

            for (int i = 0; i < ms.Length; i++)
            {
                r[i + 1] = r[i] + ms[i];
            }

            return r;
        }

        static int[] WRep(int n, int ms)
        {
            var r = new int[n];

            for (int i = 0; i < n; i++)
            {
                r[i] = ms;
            }

            return r;
        }

        static int[] WCat(params int[][] parts)
        {
            int n = 0;

            foreach (var p in parts)
            {
                n += p.Length;
            }

            var r = new int[n];
            int k = 0;

            foreach (var p in parts)
            {
                Array.Copy(p, 0, r, k, p.Length);
                k += p.Length;
            }

            return r;
        }
        public static readonly int[] F20 = WSt(120, 120, 500, 80, 120, 1000, 120, 2000, 200, 500, 2000, 120, 120, 120, 120, 120),
         F21 = WSt(WCat(WRep(29, 120), new[] { 240, 120, 120, 120, 700, 500, 100 })),
         F22 = WSt(120, 120, 120, 120, 156, 156, 156, 156, 156, 156, 156, 120, 600, 120, 120, 120, 120, 120, 300),
         F23 = WSt(420, 15, 500, 1800, 60, 60, 200, 300, 120, 500, 200),
         F24 = WSt(80, 80, 80, 80, 80, 80, 120, 120),
         F33 = WSt(WCat(WRep(34, 80), new[] { 800 })),
         F34 = WSt(
             120,
             120,
             120,
             120,
             120,
             120,
             120,
             120,
             120,
             120,
             120,
             120,
             150,
             800,
             120,
             120,
             80,
             80,
             80,
             80,
             80,
             80,
             80,
             80,
             80,
             80,
             1000),
         F35 = WSt(WCat(WRep(32, 80), new[] { 120, 80, 200, 800 })),
         F40 = WSt(WRep(32, 120)),
         F41 = WSt(WCat(WRep(6, 120), WRep(14, 140), new[] { 800, 140, 140, 140, 2000, 1500, 500, 500, 1000 })),
         F42 = WSt(120, 240, 240, 120, 1500, 100, 150, 240, 240),
         F26 = WSt(WCat(WRep(25, 120), new[] { 1000, 120 })),
         F49 = WSt(WRep(16, 80)),
         F50 = WSt(420, 15, 500, 2400, 60, 60, 200, 300, 120, 500, 200, 200),
         F51 = WSt(120, 120, 120, 120, 120, 120, 120, 120, 120, 120, 120, 150, 120, 120, 120, 120, 120, 120, 556, 120, 60, 60, 500),
         F52 = WSt(120, 120, 120, 120, 120, 120, 120, 300),
         F53 = WSt(WCat(WRep(16, 120), new[] { 80 })),
         F54 = WSt(WCat(new[] { 1500, 500, 80, 80, 1200 }, WRep(13, 60))),
         F55 = WSt(WCat(new[] { 240, 240, 550, 120, 120, 240, 120, 120, 120, 240, 120, 120, 240, 500 }, WRep(15, 80))),
         F56 = WSt(WCat(
             new[] { 1000, 550, 350, 120, 120 },
             WRep(7, 110),
             new[] { 120, 120, 800 },
             WRep(7, 120),
             new[] { 500, 300 },
             WRep(10, 120))),
         F57 = WSt(WCat(
             WRep(11, 120),
             WRep(30, 80),
             new[] { 120, 120, 600, 120 },
             WRep(6, 80),
             WRep(54, 40),
             new[] { 120, 120, 120, 120, 360, 120, 80, 80, 80, 2500, 1000 }));
        public const int W1NeedCount = 16 /* 프로젝트 해석 (사용자 2026-11-21, 4인 절반 규칙): source c:rain_ridable_pattern_need_count 32 */,
            W1FailMs = 50000 /* o:rain_ridable_pattern_fail_time */,
            W1ProcMs = 300,
         W2FailMs = 60000 /* o:rain_go_pattern_fail_time_max */,
            W2SuccessMax = 2 /* o:rain_go_pattern_success_max */,
            WGroggyMs = 15000,
         WSpearStartMs = 720 /* ShortSpear/Thunder/Ready 11 frames */,
            WSpearWait = 2500 /* attack_21 ARG 4 */,
            WSpearShootMs = 840 /* End f14 */,
         WScEndHitMs = 900 /* smallscreencircle End f1 (as 작열 1) */,
            WScR = 130,
            WRingFrameMs = 150,
            WE37ReturnMs = 4060;
        public const float WSpearBonus = 200f /* ThunderSpear */,
            WScBonus = 200f /* ScreenCircle_rain */,
            WRingBonus = 300f /* Lightning */,
         WEarthBonus = 200f /* etc50_earthquake */,
            WRushBonus = 150f /* Etc_54 */,
            WPunchBonus = 200f /* PunchWave_Small_rain */,
            WE57Bonus = 300f /* Etc_57 */;
        public const string NabelW1Tag = "NabelW1", NabelW1LandTag = "NabelW1Land", NabelW2Tag = "NabelW2";
        static readonly int[] W1Pool = { 21, 22, 33, 34, 35 }, W2Pool = { 51, 54, 56 };
        public bool NabelW1Running => NabelP1Wx.Length > W1Act && NabelP1Wx[W1Act] >= 0;
        public bool NabelW2Running => NabelP1Wx.Length > W2Act && NabelP1Wx[W2Act] >= 0;

        public static void InitW1Slots(int[] a)
        {
            a[W1Act] = -1;
            a[W1Bmv + 7] = -1;
            a[W1CastEnd] = -1;
            a[W1Ring] = -1;
            a[W1Mark] = -1;
            a[W1Sc] = -1;

            for (int k = 0; k < 2; k++)
            {
                a[W1Sp + k * 5] = -1;
            }
        }

        public static void InitW2Slots(int[] a)
        {
            a[W2Act] = -1;
            a[W2Bmv + 7] = -1;
            a[W2CastEnd] = -1;
            a[W2Mark] = -1;
            a[W2Pw + 3] = -1;
            a[W2Sc] = -1;
            a[W2Dmg] = -1;
            a[W2Mgr] = -1;
            a[W2Tgt] = a[W2Tgt + 1] = -1;

            for (int k = 0; k < 3; k++)
            {
                a[W2Big + k * 2] = -1;
                a[W2Bead + k * 3] = -1;
            }
        } // round 14 gimmick slots
          // ---- common helpers (one set, parameterised by the action / move slot bases) ----
        int WT(int actSlot, int ms) => NabelP1Wx[actSlot + 1] + MsTicksI(ms);

        bool WAt(int actSlot, int ms) => TickIndex == WT(actSlot, ms);

        public int WActMs(int actSlot, float tick) => (int)Math.Round((tick - NabelP1Wx[actSlot + 1]) * 1000f / 60f);

        int WMs(int fromTick) => (int)Math.Round((TickIndex - fromTick) * 1000f / 60f);

        void WMove(int bmv, int t0Tick, int t1Tick, float x, float y, float z, int curve)
        {
            var w = NabelP1Wx;
            w[bmv] = (int)Math.Round(BossPx);
            w[bmv + 1] = (int)Math.Round(BossPy);
            w[bmv + 2] = (int)Math.Round(NabelBossZ);
            w[bmv + 3] = (int)Math.Round(x);
            w[bmv + 4] = (int)Math.Round(y);
            w[bmv + 5] = (int)Math.Round(z);
            w[bmv + 6] = t0Tick;
            w[bmv + 7] = Math.Max(t0Tick, t1Tick);
            w[bmv + 8] = curve;
        }

        void WTeleport(int bmv, float x, float y, float z)
        {
            NabelP1Wx[bmv + 7] = -1;
            Boss.Position = NabelP1Clamp(Map(x, y));
            NabelBossZ = z;
        }

        void WMoveSnap(int bmv)
        {
            var w = NabelP1Wx;

            if (w[bmv + 7] < 0)
            {
                return;
            }

            Boss.Position = NabelP1Clamp(Map(w[bmv + 3], w[bmv + 4]));
            NabelBossZ = w[bmv + 5];
            w[bmv + 7] = -1;
        }

        void UpdateWMove(int bmv)
        {
            var w = NabelP1Wx;

            if (w[bmv + 7] < 0 || TickIndex < w[bmv + 6])
            {
                return;
            }

            float u = w[bmv + 7] <= w[bmv + 6] ? 1f : Math.Min(1f, (TickIndex - w[bmv + 6]) / (float)(w[bmv + 7] - w[bmv + 6]));
            float k = H1Ease(w[bmv + 8], u);
            Boss.Position = NabelP1Clamp(Map(w[bmv] + (w[bmv + 3] - w[bmv]) * k, w[bmv + 1] + (w[bmv + 4] - w[bmv + 1]) * k));
            NabelBossZ = w[bmv + 2] + (w[bmv + 5] - w[bmv + 2]) * k;

            if (u >= 1)
            {
                w[bmv + 7] = -1;
            }
        }

        // FRAME a b (프로젝트 해석 a): start(a) .. start(b + 1)
        void WMoveF(int actSlot, int bmv, int[] f, int a, int b, float x, float y, float z, int curve) => WMove(
            bmv,
            WT(actSlot, f[a]),
            WT(actSlot, f[Math.Min(f.Length - 1, b + 1)]),
            x,
            y,
            z,
            curve);

        void WMoveByF(int actSlot, int bmv, int[] f, int a, int b, float dx, float dz, int curve) => WMoveF(
            actSlot,
            bmv,
            f,
            a,
            b,
            BossPx + dx * NabelBossFacing,
            BossPy,
            NabelBossZ + dz,
            curve);

        int WPick(int[] pool, int except)
        {
            int n = 0;

            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != except)
                {
                    n++;
                }
            }

            int k = (int)(NextRandom() % (uint)Math.Max(1, n));

            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != except)
                {
                    if (k-- == 0)
                    {
                        return pool[i];
                    }
                }
            }

            return pool[0];
        }

        PlayerState WRandomPlayer(int exceptSeat)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (SmAlive(p) && p.Id >= 0 && p.Id < 4 && p.Id != exceptSeat)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return exceptSeat >= 0 ? WRandomPlayer(-1) : null;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p) || p.Id < 0 || p.Id > 3 || p.Id == exceptSeat)
                {
                    continue;
                }

                if (k-- == 0)
                {
                    return p;
                }
            }

            return null;
        }

        void WSkip(int countSlot, string kind, int code)
        {
            var w = NabelP1Wx;
            w[WxUnbuilt]++;
            w[countSlot]++;
            Emit(kind, Boss.Position, code, -1);
        }

        void WGroggy()
        {
            NabelVulnerableUntilTick = TickIndex + MsTicksI(WGroggyMs);
            Boss.PatternName = "패턴 파훼 · 받는 피해 증가";
            PlayNabelP1Body(P1BodyGroggy);
        } // 프로젝트 해석 (h)
        void WRestoreName()
        {
            var w = NabelP1Wx;
            Boss.PatternName = "만들어진 신 나벨 · " + NabelWeatherName(w[WxWeather]) + " " + w[WxLv] + "단계";
        }

        // ================================================================ 전류 폭우 (WATER_MAIN_1) ================================================================
        void W1Fill()
        {
            var w = NabelP1Wx;
            w[WxRainWet] = (1 << 15) - 1;
            w[WxRainMake] = TickIndex;

            for (int i = 0; i < 15; i++)
            {
                w[WxTileE0 + i] = -1;
                w[WxTileHit0 + i] = 0;
            }

            Emit("NabelP1RainPanel", Map(NabelP1MapCenterX, NabelP1CenterY), w[WxRainWet], -1);
        } // Main_1: Fill + Show
        void BeginNabelW1()
        {
            var w = NabelP1Wx;
            w[W1Runs]++;
            w[W1Result] = 0;
            w[W1Count] = 0;
            w[W1Rep] = 0;
            w[W1Parry] = 0;
            w[W1CastEnd] = -1;
            w[W1Ring] = -1;
            w[W1Mark] = -1;
            w[W1Sc] = -1;
            w[W1Hidden] = 0;

            for (int k = 0; k < 2; k++)
            {
                w[W1Sp + k * 5] = -1;
            }

            int[] order = { 2, 3, 4 };
            w[W1Order] = order[NextRandom() % 3]; // attack_20 INIT o:etc_40_shield_parrying_order randomSelect(2, 3, 4)
            w[W1Check] = TickIndex + MsTicksI(W1ProcMs);
            w[W1Rain] = 1; // o:is_rain_ridable_pattern 1
            Boss.PatternName = "만들어진 신 나벨 · 전류 폭우";
            Emit("NabelW1Start", Boss.Position, w[W1Runs], -1);
            W1Set(WA20);
        }

        void W1Set(int act)
        {
            var w = NabelP1Wx;
            w[W1Act] = act;
            w[W1Tick] = TickIndex;
            w[W1Bmv + 7] = -1;
            PlayNabelP1Body(act);
            Emit("NabelW1Act", Boss.Position, act, -1);
        }

        void EndNabelW1(int result)
        {
            var w = NabelP1Wx;
            w[W1Result] = result;
            w[W1Act] = -1;
            w[W1Bmv + 7] = -1;
            w[W1CastEnd] = -1;
            w[W1Rain] = 0;
            w[W1Hidden] = 0;
            w[WxBusy] = TickIndex;
            Emit("NabelW1End", Boss.Position, result, -1);
        }

        // test / future hook: one light projectile reached Nabel (lightprojectile Burble/Shoot NUMBERSET_DAMAGE: min(count + 1, need))
        public void NabelW1AddCount(int n)
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen || w[W1Act] < 0)
            {
                return;
            }

            w[W1Count] = Math.Min(w[W1Count] + n, W1NeedCount);
        }

        public void NabelW1Parried(PlayerState p)
        {
            var w = NabelP1Wx;

            if (p == null || w.Length < WxLen || w[W1Act] != WA23)
            {
                return;
            }

            w[W1Parry] = 1;
        } // RaidSimulation.cs parry path
        void UpdateNabelW1()
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen)
            {
                return;
            }

            if (w[W1Act] >= 0)
            {
                // proc.act CHECK TIME EX 300: is_rain_ridable_pattern && count >= need -> RAIN_RIDABLE_END + WATER_MAIN_1 7 (etc_42)
                if (TickIndex >= w[W1Check])
                {
                    w[W1Check] += MsTicksI(W1ProcMs);

                    if (w[W1Rain] != 0 && w[W1Count] >= W1NeedCount)
                    {
                        w[W1Rain] = 0;
                        w[W1Count] = 0;
                        W1Set(WE42);
                    }
                }

                // attack_20 SetCasting [TARGET CASTING] TIME 50000 -> FailAction WATER_MAIN_1 6 (etc_41); etc_41 / etc_42 cancel the casting
                if (w[W1CastEnd] >= 0 && TickIndex >= w[W1CastEnd] && w[W1Act] != WE41 && w[W1Act] != WE42)
                {
                    w[W1CastEnd] = -1;
                    W1Set(WE41);
                }

                for (int guard = 0; guard < 4; guard++)
                {
                    int a = w[W1Act], t = w[W1Tick];
                    W1Step();

                    if (w[W1Act] < 0 || w[W1Act] == a && w[W1Tick] == t)
                    {
                        break;
                    }
                }

                if (w[W1Act] >= 0)
                {
                    UpdateWMove(W1Bmv);
                }
            }

            UpdateW1Spears();
            UpdateW1Mark();
            UpdateW1Circles();
            UpdateW1Ring();
            UpdateW1Ride();
        }

        void W1Step()
        {
            var w = NabelP1Wx;
            int act = w[W1Act];

            switch (act)
            {
                case WA20:
                    if (WAt(W1Act, 0))
                    {
                        WMoveF(W1Act, W1Bmv, F20, 0, 4, NabelP1MapCenterX, NabelP1CenterY, 100, 1);
                        W1Fill();
                    } // Move (0-4) to (784, 420, 100) ACCEL; waterfloormaker Fill = Main_1 (round 15: every floor WetStart, Show)
                    if (WAt(W1Act, F20[6]))
                    {
                        for (int t = 0; t < 2; t++)
                        {
                            w[WxThunder0 + t * 4] = -1;
                        }

                        Emit("NabelW1Thunders", Boss.Position, 0, -1);
                    } // f6 destroy thunder 109121919
                    if (WAt(W1Act, F20[9]))
                    {
                        Emit("NabelW1RainFx", Boss.Position, 80000, -1);            // f9 SCREEN EFFECT DROP RAIN 80000 (client)
                    }

                    if (WAt(W1Act, F20[11]))
                    {
                        WMoveF(
                            W1Act,
                            W1Bmv,
                            F20,
                            11,
                            15,
                            NabelP1MapCenterX,
                            NabelP1CenterY,
                            NabelP1BossHeight,
                            0); // DownMove (11-15) UNIFORM to height 50
                    }

                    if (WAt(W1Act, F20[15]))
                    {
                        w[W1CastEnd] = TickIndex + MsTicksI(W1FailMs);
                        W1RideStart();
                        W1Set(WA24);
                    } // SetCasting + CreateBeadMaker (round 15: RaidSimulation.NabelWaterRide.cs) + WATER_MAIN_1 4
                    break;
                case WA24:
                    if (WAt(W1Act, F24[6]))
                    {
                        NabelBossFacing = 1;                                         // TurnRight
                    }

                    if (WAt(W1Act, F24[7]))
                    {
                        W1Set(WE40);                                               // f7 WATER_MAIN_1 5
                    }

                    break;
                case WE40:
                    if (WAt(W1Act, F40[15]))
                    { // ADD_COUNT, then ATTACK_ACTION: randomSelectExcept(21, 22, 33, 34, 35 EXCEPT last); repeat == order -> 23
                        w[W1Rep]++;
                        int pick = WPick(W1Pool, w[W1Last]);

                        if (w[W1Rep] == w[W1Order])
                        {
                            pick = 23;
                        }

                        w[W1Last] = pick;
                        W1Set(1000 + pick);
                    }
                    break;
                case WA21:
                    if (WAt(W1Act, 0))
                    {
                        float x = NextRandom() % 2 == 0 ? NabelP1MapCenterX - 300 : NabelP1MapCenterX + 300;
                        WMoveF(W1Act, W1Bmv, F21, 0, 4, x, NabelP1CenterY - 50, 0, 1);
                    } // rs(784 -/+ 300), y 370, z 0
                    if (WAt(W1Act, F21[5]))
                    {
                        NabelBossFacing = BossPx <= NabelP1MapCenterX ? 1 : -1;           // Dir TO MAP XPOS mapCenterX()
                    }

                    if (WAt(W1Act, F21[6]))
                    {
                        var p = WRandomPlayer(-1);
                        W1Spear(0, p);
                    }                   // CreateFollow1 (not riding: nobody rides here)
                    if (WAt(W1Act, F21[7]))
                    {
                        var p = WRandomPlayer(w[W1Sp]);
                        W1Spear(1, p);
                    }              // CreateFollow2 on a player without a following postarget
                    if (WAt(W1Act, F21[31]))
                    {
                        WMoveByF(W1Act, W1Bmv, F21, 31, 31, -30, 20, 1);                // BackMove
                    }

                    if (WAt(W1Act, F21[F21.Length - 1]))
                    {
                        W1Set(WE40);
                    }

                    break;
                case WA22:
                    if (WAt(W1Act, F22[4]))
                    {
                        WMoveByF(W1Act, W1Bmv, F22, 4, 10, 80, 0, 0);                    // Walk +80 UNIFORM
                    }

                    if (WAt(W1Act, F22[12]))
                    {
                        WSkip(W1Unbuilt, "NabelW1Unbuilt", 28487);                 // waterpillarmaker ARG 2: not built
                    }

                    if (WAt(W1Act, F22[18]))
                    {
                        W1Set(WE40);
                    }

                    break;
                case WA33:
                    if (WAt(W1Act, 0) && NextRandom() % 2 == 0)
                    {
                        NabelBossFacing = -1;                          // ToLeft (the ToRight branch also tests == 0: never taken, data kept)
                    }

                    if (WAt(W1Act, F33[1]))
                    {
                        WMoveByF(W1Act, W1Bmv, F33, 1, 3, 10, 0, 1);
                    }

                    if (WAt(W1Act, F33[29]))
                    {
                        WSkip(W1Unbuilt, "NabelW1Unbuilt", 28487);
                    }

                    if (WAt(W1Act, F33[32]))
                    {
                        WMoveByF(W1Act, W1Bmv, F33, 32, 33, -30, 0, 1);                 // Back then Back2 (STOP + -30 ACCEL wins)
                    }

                    if (WAt(W1Act, F33[33]))
                    {
                        WMoveByF(W1Act, W1Bmv, F33, 33, 33, -5, 0, 0);
                    }

                    if (WAt(W1Act, F33[F33.Length - 1]))
                    {
                        W1Set(WE40);
                    }

                    break;
                case WA34:
                    if (WAt(W1Act, F34[5]))
                    {
                        NabelBossFacing = 1;
                    }

                    if (WAt(W1Act, F34[13]))
                    {
                        WSkip(W1Unbuilt, "NabelW1Unbuilt", 28487);
                    }

                    if (WAt(W1Act, F34[14]))
                    {
                        WMoveByF(W1Act, W1Bmv, F34, 14, 17, -80, 0, 4);                 // Back -80 EXPO OUT
                    }

                    if (WAt(W1Act, F34[F34.Length - 1]))
                    {
                        W1Set(WE40);
                    }

                    break;
                case WA35:
                    if (WAt(W1Act, 0))
                    {
                        NabelBossFacing = -1;                                             // Dir TO MAP XPOS 0 (프로젝트 해석 g)
                    }

                    if (WAt(W1Act, F35[1]))
                    {
                        WMoveByF(W1Act, W1Bmv, F35, 1, 3, 10, 0, 1);
                    }

                    if (WAt(W1Act, F35[29]))
                    {
                        WSkip(W1Unbuilt, "NabelW1Unbuilt", 28487);
                    }

                    if (WAt(W1Act, F35[32]))
                    {
                        WMoveByF(W1Act, W1Bmv, F35, 32, 33, -100, 0, 4);
                    }

                    if (WAt(W1Act, F35[34]))
                    {
                        WMoveByF(W1Act, W1Bmv, F35, 34, 34, -30, 0, 1);
                    }

                    if (WAt(W1Act, F35[35]))
                    {
                        WMoveByF(W1Act, W1Bmv, F35, 35, 35, -5, 0, 0);
                    }

                    if (WAt(W1Act, F35[F35.Length - 1]))
                    {
                        W1Set(WE40);
                    }

                    break;
                case WA23:
                    StepW1A23();
                    break;
                case WE37:
                    if (WAt(W1Act, FE37[1]))
                    {
                        WMoveByF(W1Act, W1Bmv, FE37, 1, 1, -80, 0, 1);
                    }

                    if (WAt(W1Act, FE37[6]))
                    {
                        WMoveByF(W1Act, W1Bmv, FE37, 6, 9, 80, 0, 2);
                    }

                    if (WAt(W1Act, WE37ReturnMs))
                    {
                        W1Set(WE40);                                        // o:short_groggy_return_action 40
                    }

                    break;
                case WE41:
                    if (WAt(W1Act, 0))
                    {
                        w[W1Rain] = 0;
                        w[W1CastEnd] = -1;
                        W1RideKill();
                        WMoveF(W1Act, W1Bmv, F41, 0, 4, NabelP1MapCenterX, NabelP1CenterY, 100, 1);
                    }
                    if (WAt(W1Act, F41[22]))
                    {
                        w[W1Ring] = TickIndex;
                        Emit("NabelW1Ring", Boss.Position, 0, -1);
                    } // f22 expeffectmaker ARG 0 = RingLightning
                    if (WAt(W1Act, F41[23]))
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            w[W1Sp + k * 5] = -1;
                        }

                        w[W1Sc] = -1;
                    }          // f23 destroy floors / pillars / spears
                    if (WAt(W1Act, F41[27]))
                    {
                        WMoveF(W1Act, W1Bmv, F41, 27, 27, BossPx, BossPy, NabelP1BossHeight + 50, 1);
                    }

                    if (WAt(W1Act, F41[28]))
                    {
                        WMoveF(W1Act, W1Bmv, F41, 28, 28, BossPx, BossPy, NabelP1BossHeight, 1);
                    }

                    if (WAt(W1Act, F41[F41.Length - 1]))
                    {
                        WRestoreName();
                        EndNabelW1(2);
                    }
                    break;
                case WE42:
                    if (WAt(W1Act, 0))
                    {
                        w[W1CastEnd] = -1;
                        W1RideKill();

                        for (int k = 0; k < 2; k++)
                        {
                            w[W1Sp + k * 5] = -1;
                        }

                        Emit("NabelW1Success", Boss.Position, 0, -1);
                    }
                    if (WAt(W1Act, F42[1]))
                    {
                        WMoveByF(W1Act, W1Bmv, F42, 1, 3, -40, 0, 1);
                    }

                    if (WAt(W1Act, F42[4]))
                    {
                        WTeleport(W1Bmv, NabelP1MapCenterX, NabelP1CenterY, 60);
                    }

                    if (WAt(W1Act, F42[6]))
                    {
                        WMoveByF(W1Act, W1Bmv, F42, 6, 7, -30, 0, 1);
                    }

                    if (WAt(W1Act, F42[F42.Length - 1]))
                    {
                        EndNabelW1(1);
                        WGroggy();
                        w[WxBusy] = TickIndex + MsTicksI(WGroggyMs);
                    }
                    break;
                default:
                    EndNabelW1(2);
                    break;
            }
        }

        void StepW1A23()
        {
            var w = NabelP1Wx;

            if (WAt(W1Act, 0))
            {
                w[W1Parry] = 0;
                WMove(W1Bmv, TickIndex, TickIndex + MsTicksI(240), BossPx - 100 * NabelBossFacing, BossPy, NabelBossZ + 70, 1);
            } // BackMove TIME 240
            if (WAt(W1Act, F23[2]))
            {
                w[W1Hidden] = 1;
                WTeleport(W1Bmv, BossPx + 1700 * NabelBossFacing, BossPy, 2000);
            } // UpMove (off screen)
            if (WAt(W1Act, F23[3]))
            {
                var p = WRandomPlayer(-1);

                if (p != null)
                {
                    w[W1Mark] = p.Id;
                    w[W1Mark + 1] = (int)Math.Round(NabelArena.Px(p.Position.x));
                    w[W1Mark + 2] = (int)Math.Round(NabelArena.Py(p.Position.y));
                    w[W1Mark + 3] = TickIndex;
                    Emit("NabelW1Violet", Boss.Position, p.Id, p.Id);
                }
            } // warningmark W1
            if (WAt(W1Act, F23[4]) && w[W1Mark] >= 0)
            { // Teleport TARGET 500 0 MAP 500 (USE MY DIRECTION), Dir REVERSE, Down FRAME 4 4 OFFSET 0 -> on the mark at f5
                w[W1Hidden] = 0;
                WTeleport(W1Bmv, w[W1Mark + 1] + 500 * NabelBossFacing, w[W1Mark + 2], 500);
                NabelBossFacing = -NabelBossFacing;
                WMoveF(W1Act, W1Bmv, F23, 4, 4, w[W1Mark + 1], w[W1Mark + 2], 0, 1);
                WSkip(W1Unbuilt, "NabelW1Unbuilt", 29259);
            } // landingeff art: not built
            if (WAt(W1Act, F23[5]))
            {
                WMoveSnap(W1Bmv);
                Emit("NabelW1Landing", Boss.Position, 0, -1); // f5 circle 500 (z <= 250); Attack_23 tag empty -> bonus 0 (violet)
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || p.JumpHeight * ProtoSlashRules.HeightPx > 250 || SmCircleD(p, BossPx, BossPy) > 250)
                    {
                        continue;
                    }

                    SmHit(p, 0f, NabelW1LandTag, true, 2);
                }
            }

            if (WAt(W1Act, F23[6]))
            {
                WSkip(W1Unbuilt, "NabelW1Unbuilt", 28489);                    // f6 waterpillar on floors: not built
            }

            if (TickIndex == WT(W1Act, F23[5]) + 4 && w[W1Parry] != 0)
            {
                Emit("NabelW1Parried", Boss.Position, 0, -1);
                w[W1Mark] = -1;
                W1Set(WE37);
                return;
            } // ON FINISH CHARACTER PARRYING CHECKER -> SHIELD_SHORT_GROGGY
            if (WAt(W1Act, F23[9]))
            {
                WMoveF(W1Act, W1Bmv, F23, 9, 9, BossPx - 50, BossPy, NabelP1BossHeight, 1);
            }

            if (WAt(W1Act, F23[10]))
            {
                w[W1Sc] = TickIndex;
                int n = 0, max = W1CircleMax;

                for (int i = 0; i < Players.Count && n < max; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || p.Id < 0 || p.Id >= max)
                    {
                        continue;
                    }

                    var c = W1CircleArr(n, out int o);
                    c[o] = p.Id;
                    c[o + 1] = (int)Math.Round(NabelArena.Px(p.Position.x));
                    c[o + 2] = (int)Math.Round(NabelArena.Py(p.Position.y));
                    c[o + 3] = 0;
                    n++;
                }

                for (; n < max; n++)
                {
                    var c = W1CircleArr(n, out int o);
                    c[o] = -1;
                }

                Emit("NabelW1Circles", Boss.Position, 0, -1);
            }   // CreateCircle: smallscreencircle ARG weather 0 0 0 1800 1400, FOLLOWING the player
            if (WAt(W1Act, F23[F23.Length - 1]))
            {
                w[W1Mark] = -1;
                W1Set(WE40);
            }
        }

        // spear 109128488 (ThunderSpear): Start 720 -> Loop (warning 300 following the target; unfollow at wait x 0.8) -> wait -> End; f14 -> Exp hit
        void W1Spear(int k, PlayerState p)
        {
            var w = NabelP1Wx;
            int o = W1Sp + k * 5;

            if (p == null)
            {
                w[o] = -1;
                return;
            }

            w[o] = p.Id;
            w[o + 1] = TickIndex;
            w[o + 2] = w[o + 3] = int.MinValue;
            w[o + 4] = 0;
            Emit("NabelW1Spear", Boss.Position, k, p.Id);
        }

        public bool NabelW1SpearAt(int k, float tick, out Vector2 px, out float age)
        {
            var w = NabelP1Wx;
            int o = W1Sp + k * 5;
            px = default;
            age = -1;

            if (w.Length < WxLen || w[o] < 0 || tick < w[o + 1])
            {
                return false;
            }

            age = (tick - w[o + 1]) / 60f;

            if (age * 1000f > WSpearStartMs + WSpearWait + WSpearShootMs + 960)
            {
                return false;
            }

            if (w[o + 2] != int.MinValue)
            {
                px = new Vector2(w[o + 2], w[o + 3]);
                return true;
            }

            var p = P1PlayerById(w[o]);

            if (p == null)
            {
                return false;
            }

            px = new Vector2(NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y));
            return true;
        }

        void UpdateW1Spears()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 2; k++)
            {
                int o = W1Sp + k * 5;

                if (w[o] < 0)
                {
                    continue;
                }

                int ms = WMs(w[o + 1]);

                if (w[o + 2] == int.MinValue && ms >= WSpearStartMs + WSpearWait * 8 / 10)
                {
                    var p = P1PlayerById(w[o]);

                    if (p == null)
                    {
                        w[o] = -1;
                        continue;
                    }

                    w[o + 2] = (int)Math.Round(NabelArena.Px(p.Position.x));
                    w[o + 3] = (int)Math.Round(NabelArena.Py(p.Position.y));
                }

                if (w[o + 4] == 0 && ms >= WSpearStartMs + WSpearWait + WSpearShootMs)
                {
                    w[o + 4] = 1;
                    float x = w[o + 2], y = w[o + 3] + 10; // Exp f0: SIMPLE WARNING CIRCLE 300 at the spear (프로젝트 해석 b), PARENT 0 PARENT 10
                    Emit("NabelW1SpearExp", Map(x, y), k, -1);

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p) && SmCircleD(p, x, y) <= 150)
                        {
                            SmHit(p, WSpearBonus, NabelW1Tag, false, 0);
                        }
                    }
                }

                if (ms > WSpearStartMs + WSpearWait + WSpearShootMs + 960)
                {
                    w[o] = -1;
                }
            }
        }

        // warningmark W1 (VIOLET 360 no gauge 1300 + 500 1800, following the target; Release at f13 = 1300 ms keeps the mark: 프로젝트 해석 c)
        void UpdateW1Mark()
        {
            var w = NabelP1Wx;

            if (w[W1Mark] < 0 || WMs(w[W1Mark + 3]) >= 1300)
            {
                return;
            }

            var p = P1PlayerById(w[W1Mark]);

            if (p == null)
            {
                return;
            }

            w[W1Mark + 1] = (int)Math.Round(NabelArena.Px(p.Position.x));
            w[W1Mark + 2] = (int)Math.Round(NabelArena.Py(p.Position.y));
        }

        // attack_23 f10 smallscreencircles: follow until release 1400, exp at 1800 -> End, End f1 (900 ms) CIRCLE 130 ScreenCircle_rain (reaction damage)
        void UpdateW1Circles()
        {
            var w = NabelP1Wx;

            if (w[W1Sc] < 0)
            {
                return;
            }

            int ms = WMs(w[W1Sc]);

            for (int n = 0, max = W1CircleMax; n < max; n++)
            {
                var c = W1CircleArr(n, out int o);

                if (c[o] < 0)
                {
                    continue;
                }

                if (ms < 1400)
                {
                    var p = P1PlayerById(c[o]);

                    if (p != null)
                    {
                        c[o + 1] = (int)Math.Round(NabelArena.Px(p.Position.x));
                        c[o + 2] = (int)Math.Round(NabelArena.Py(p.Position.y));
                    }
                }

                if (c[o + 3] == 0 && ms >= 1800 + WScEndHitMs)
                {
                    c[o + 3] = 1;

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p) && H1Ellipse(c[o + 1], c[o + 2], NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y)) <= WScR)
                        {
                            SmHit(p, WScBonus, NabelW1Tag, true, 0);
                        }
                    }
                }
            }

            if (ms > 1800 + WScEndHitMs + 600)
            {
                w[W1Sc] = -1;
            }
        }

        public bool NabelW1CircleAt(int n, out Vector2 px, out int startTick)
        {
            var w = NabelP1Wx;
            px = default;
            startTick = -1;

            if (w.Length < WxLen || w[W1Sc] < 0 || n < 0 || n >= W1CircleMax)
            {
                return false;
            }

            var c = W1CircleArr(n, out int o);

            if (c[o] < 0)
            {
                return false;
            }

            px = new Vector2(c[o + 1], c[o + 2]);
            startTick = w[W1Sc];
            return true;
        }
        // 2026-12-06 interfere (user decision 1, per party): the original circle follows EVERY present player (4 seats); a twelve-seat room gives
        //  each present party's seats theirs. Circles 0..3 stay in NabelP1Wx (4-player layout unchanged), 4..11 live in Interfere[W1Extra..].
        public int W1CircleMax => InterfereRoster ? InterfereRules.MaxSeats : 4;

        int[] W1CircleArr(int n, out int o)
        {
            if (n < 4)
            {
                o = W1Sc + 1 + n * 4;
                return NabelP1Wx;
            }

            o = InterfereRules.W1Extra + (n - 4) * 4;
            return Interfere;
        }

        // etc_41 f22 RingLightning (150 ms frames): FRAME SET 3 6 .. 27 -> every player (LAST ATTACKSUCCESSES RESET), Lightning 300
        void UpdateW1Ring()
        {
            var w = NabelP1Wx;

            if (w[W1Ring] < 0)
            {
                return;
            }

            for (int f = 3; f <= 27; f += 3)
            {
                if (TickIndex == w[W1Ring] + MsTicksI(f * WRingFrameMs))
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p))
                        {
                            SmHit(p, WRingBonus, NabelW1Tag, false, 0);
                        }
                    }

                    break;
                }
            }

            if (WMs(w[W1Ring]) >= 30 * WRingFrameMs)
            {
                w[W1Ring] = -1;
            }
        }

        // ================================================================ 내려치는 빛 (WATER_MAIN_2) ================================================================
        void BeginNabelW2()
        {
            var w = NabelP1Wx;
            w[W2Runs]++;
            w[W2Result] = 0;
            w[W2Shots] = 0;
            w[W2Success] = 0;
            w[W2CastEnd] = -1;
            w[W2Mark] = -1;
            w[W2Pw + 3] = -1;
            w[W2Sc] = -1;
            w[W2Dmg] = -1;
            w[W2Hidden] = 0;
            w[W2Notice] = 0;
            // o:gravity_ball_count / o:last_action are NOT reset by attack_26 (data kept: a second run in one fight starts with the old count)
            Boss.PatternName = "만들어진 신 나벨 · 내려치는 빛";
            Emit("NabelW2Start", Boss.Position, w[W2Runs], -1);
            W2Set(WA26);
        }

        void W2Set(int act)
        {
            var w = NabelP1Wx;
            w[W2Act] = act;
            w[W2Tick] = TickIndex;
            w[W2Bmv + 7] = -1;
            PlayNabelP1Body(act == WE58 ? P1BodyGroggy : act);
            Emit("NabelW2Act", Boss.Position, act, -1);
        }

        void EndNabelW2(int result)
        {
            var w = NabelP1Wx;
            w[W2Result] = result;
            w[W2Act] = -1;
            w[W2Bmv + 7] = -1;
            w[W2CastEnd] = -1;
            w[W2Hidden] = 0;
            w[WxBusy] = TickIndex;
            Emit("NabelW2End", Boss.Position, result, -1);
        }

        // test / future hook: an electric shoot 109129279 was made (patternbigthunder CreateAttackBead) / used
        public void NabelW2AddShot(int n)
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen || w[W2Act] < 0)
            {
                return;
            }

            w[W2Shots] = Math.Max(0, w[W2Shots] + n);
        }

        void UpdateNabelW2()
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen)
            {
                return;
            }

            if (w[W2Act] >= 0)
            {
                if (w[W2CastEnd] >= 0 && TickIndex >= w[W2CastEnd] && w[W2Act] != WE57 && w[W2Act] != WE58)
                {
                    w[W2CastEnd] = -1;
                    W2Set(WE57);
                } // TimeCasting 60000 -> Fail WATER_MAIN_2 9
                for (int guard = 0; guard < 4; guard++)
                {
                    int a = w[W2Act], t = w[W2Tick];
                    W2Step();

                    if (w[W2Act] < 0 || w[W2Act] == a && w[W2Tick] == t)
                    {
                        break;
                    }
                }

                if (w[W2Act] >= 0)
                {
                    UpdateWMove(W2Bmv);
                }
            }

            UpdateW2Mark();
            UpdateW2Circles();
            UpdateW2Punch();
            UpdateW2Damage();
            UpdateW2Gimmick();
            UpdateW2Lines();
        }

        void W2Step()
        {
            var w = NabelP1Wx;
            int act = w[W2Act];

            switch (act)
            {
                case WA26:
                    if (WAt(W2Act, F26[20]))
                    {
                        for (int t = 0; t < 2; t++)
                        {
                            w[WxThunder0 + t * 4] = -1;
                        }
                    }              // f20 Cover + destroy thunder 109121919
                    if (WAt(W2Act, F26[26]))
                    {
                        w[W2CastEnd] = TickIndex + MsTicksI(W2FailMs);
                        W2Set(WE49);
                    } // f26 TimeCasting + WATER_MAIN_2 1
                    break;
                case WE49:
                    if (WAt(W2Act, 0))
                    {
                        WTeleport(W2Bmv, NabelP1MapCenterX, NabelP1CenterY + 100, NabelP1BossHeight);
                        W2Fill();
                    } // mapCenterY() + 100; waterfloormaker Fill = main_2 (round 14)
                    if (WAt(W2Act, F49[15]))
                    {
                        W2Manager((int)(NextRandom() % 3));                       // areathundermanager ARG random(3) (round 14)
                    }

                    if (WAt(W2Act, F49[F49.Length - 1]))
                    {
                        W2Set(WE53);
                    }

                    break;
                case WE53:
                    if (WAt(W2Act, 0))
                    {
                        WMoveF(W2Act, W2Bmv, F53, 0, 7, BossPx + (NextRandom() % 2 == 0 ? -30 : 30), BossPy, NabelP1BossHeight, 0);
                    }

                    if (WAt(W2Act, F53[8]))
                    {
                        WMoveF(W2Act, W2Bmv, F53, 8, 10, BossPx + (NextRandom() % 2 == 0 ? -30 : 30), BossPy, NabelP1BossHeight, 0);
                    }

                    if (WAt(W2Act, F53[11]))
                    {
                        float x = NabelP1MapCenterX - 100 + NextRandom() % 201, y = NabelP1CenterY - 60 + NextRandom() % 121;
                        WMoveF(W2Act, W2Bmv, F53, 11, 15, x, y, NabelP1BossHeight, 1);
                    }
                    if (WAt(W2Act, F53[16]))
                    { // gravity_ball_count < 4 && gravity_ball_execute == 0 -> etc_50, else PICK randomSelectExcept(51, 54, 56 EXCEPT last) (execute 0)
                        if (w[W2GbCount] < 4 && w[W2GbExec] == 0)
                        {
                            W2Set(WE50);
                        }
                        else
                        {
                            int pick = WPick(W2Pool, w[W2Last]);
                            w[W2Rand] = pick;
                            w[W2GbExec] = 0;
                            W2Set(2000 + pick);
                        }
                    }
                    break;
                case WE50:
                    if (WAt(W2Act, 0))
                    {
                        w[W2Last] = 50;
                        w[W2GbExec] = 1;
                        w[W2GbCount]++;
                        WMove(W2Bmv, TickIndex, TickIndex + MsTicksI(240), BossPx - 100 * NabelBossFacing, BossPy, NabelBossZ + 70, 1);
                    }
                    if (WAt(W2Act, F50[2]))
                    {
                        w[W2Hidden] = 1;
                        WTeleport(W2Bmv, BossPx + 1700 * NabelBossFacing, BossPy, 2000);
                    }
                    if (WAt(W2Act, F50[3]))
                    {
                        var p = WRandomPlayer(-1);

                        if (p != null)
                        {
                            w[W2Mark] = p.Id;
                            w[W2Mark + 1] = (int)Math.Round(NabelArena.Px(p.Position.x));
                            w[W2Mark + 2] = (int)Math.Round(NabelArena.Py(p.Position.y));
                            w[W2Mark + 3] = TickIndex;
                            Emit("NabelW2Red", Boss.Position, p.Id, p.Id);
                        }
                    } // warningmark W0
                    if (WAt(W2Act, F50[4]) && w[W2Mark] >= 0)
                    {
                        w[W2Hidden] = 0;
                        WTeleport(W2Bmv, w[W2Mark + 1], w[W2Mark + 2], 500);
                        NabelBossFacing = -NabelBossFacing;
                        WMoveF(W2Act, W2Bmv, F50, 4, 4, w[W2Mark + 1], w[W2Mark + 2], 0, 1);
                    }
                    if (WAt(W2Act, F50[5]))
                    {
                        WMoveSnap(W2Bmv);
                        W2SaveBallTargets();
                        Emit(
                            "NabelW2Landing",
                            Boss.Position,
                            0,
                            -1); // f5: inside circle 400 (any height) + outside 400 on the ground -> etc50_earthquake 200
                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (!SmAlive(p))
                            {
                                continue;
                            }

                            bool inside = SmCircleD(p, BossPx, BossPy) <= 200;

                            if (!inside && p.JumpHeight > 0)
                            {
                                continue;
                            }

                            SmHit(p, WEarthBonus, NabelW2Tag, false, 0);
                        }

                        WSkip(W2Unbuilt, "NabelW2Unbuilt", 28489);
                    }                                    // water pillars on wet floors: not built (floor targets saved above)
                    if (WAt(W2Act, F50[9]))
                    {
                        WMoveF(W2Act, W2Bmv, F50, 9, 9, BossPx - 50, BossPy, NabelP1BossHeight, 1);
                        W2BallAtTarget(1);
                    } // f9 LOAD TARGET 1 CreateGravityBall
                    if (WAt(W2Act, F50[10]))
                    {
                        W2BallAtTarget(0);                                        // f10 LOAD TARGET 0
                    }

                    if (WAt(W2Act, F50[F50.Length - 1]))
                    {
                        w[W2Mark] = -1;
                        W2Set(WE53);
                    }
                    break;
                case WE51:
                    if (WAt(W2Act, 0))
                    {
                        WMoveF(W2Act, W2Bmv, F51, 0, 1, BossPx, NabelP1CenterY, NabelP1BossHeight, 1);
                    }

                    if (WAt(W2Act, F51[1]))
                    {
                        w[W2Last] = 51;
                        WMoveSnap(W2Bmv);
                        w[W2Sc] = TickIndex;
                        w[W2Sc + 1] = (int)Math.Round(BossPx);
                        w[W2Sc + 2] = (int)Math.Round(BossPy);

                        for (int c = 0; c < 6; c++)
                        {
                            w[W2ScHit + c] = 0;
                        }

                        Emit("NabelW2Circles", Boss.Position, 0, -1);
                    }
                    if (WAt(W2Act, F51[16]))
                    {
                        WSkip(W2Unbuilt, "NabelW2Unbuilt", 29258);                 // CounterMark + basic-attack counter: not built
                    }

                    if (WAt(W2Act, F51[20]))
                    {
                        WMoveByF(W2Act, W2Bmv, F51, 20, 21, -10, 20, 1);
                    }

                    if (WAt(W2Act, F51[F51.Length - 1]))
                    {
                        W2Set(WE53);
                    }

                    break;
                case WE54:
                    if (WAt(W2Act, 0))
                    {
                        NabelBossZ += 2;
                    }

                    if (WAt(W2Act, F54[1]))
                    {
                        int dir = BossPx <= NabelP1MapCenterX ? 1 : -1;
                        NabelBossFacing = dir;
                        float y = NabelP1CenterY + 100 - 50 + NextRandom() % 101;
                        WMoveF(W2Act, W2Bmv, F54, 1, 1, BossPx - 400 * dir, y, NabelBossZ + 10, 1);
                    }
                    if (WAt(W2Act, F54[2]))
                    {
                        WMoveSnap(W2Bmv);
                        WMoveByF(W2Act, W2Bmv, F54, 2, 3, -30, 5, 1);
                        Emit("NabelW2RushWarn", Boss.Position, NabelBossFacing, -1);
                    } // Warning BOX 1000 x 160 (1300 / 200)
                    if (WAt(W2Act, F54[4]))
                    {
                        W2BallCreate(BossPx + 550 * NabelBossFacing, BossPy, 100); // CreateGravity POS 550 0 ARG 0 100
                    }

                    if (WAt(W2Act, F54[5]))
                    {
                        WMoveSnap(W2Bmv);
                        w[W2Rush] = NabelBossFacing;
                        w[W2Rush + 1] = 0;
                        WMove(W2Bmv, TickIndex, WT(W2Act, F54[F54.Length - 1]), BossPx + 1050 * NabelBossFacing, BossPy, NabelBossZ, 4);
                    } // Move +1050 EXPO OUT
                    if (TickIndex >= WT(W2Act, F54[5]) && TickIndex < WT(W2Act, F54[11]))
                    { // IS IN FRAME 5 17 (cut at f11): bottom rect x -/+ 150, width 160, z <= 150, once each
                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (!SmAlive(p) || p.Id < 0 || p.Id > 3 || (w[W2Rush + 1] & (1 << p.Id)) != 0)
                            {
                                continue;
                            }

                            float dx = Math.Abs(NabelArena.Px(p.Position.x) - BossPx), dy = Math.Abs(NabelArena.Py(p.Position.y) - BossPy);

                            if (dx > 150 || dy > 80 || p.JumpHeight * ProtoSlashRules.HeightPx > 150)
                            {
                                continue;
                            }

                            w[W2Rush + 1] |= 1 << p.Id;
                            SmHit(p, WRushBonus, NabelW2Tag, false, 0);
                        }
                    }
                    if (WAt(W2Act, F54[11]))
                    {
                        UpdateWMove(W2Bmv);
                        w[W2Bmv + 7] = -1;
                        W2Set(WE55);
                    }         // f11 WATER_MAIN_2 7
                    break;
                case WE55:
                    if (WAt(W2Act, 0))
                    {
                        w[W2Last] = 54;
                        NabelBossFacing = -NabelBossFacing;
                        WMoveByF(W2Act, W2Bmv, F55, 0, 0, -180, 0, 4);
                    } // ReverseDir + Slide -180 EXPO OUT
                    if (WAt(W2Act, F55[3]))
                    {
                        Emit("NabelW2BoxWarn", Boss.Position, NabelBossFacing, -1); // Warning BOX 800 x 190 at +20 (2000 / 200)
                    }

                    if (WAt(W2Act, F55[14]))
                    {
                        w[W2Pw] = (int)Math.Round(BossPx + 50 * NabelBossFacing);
                        w[W2Pw + 1] = (int)Math.Round(BossPy);
                        w[W2Pw + 2] = NabelBossFacing;
                        w[W2Pw + 3] = TickIndex;
                        w[W2Pw + 4] = 0;
                        WMoveByF(W2Act, W2Bmv, F55, 14, 15, -50, 0, 1);
                        Emit("NabelW2Punch", Map(w[W2Pw], w[W2Pw + 1]), NabelBossFacing, -1);
                    } // punchwave ARG 0 0.6 (scale < 1 -> PunchWave_Small_rain)
                    if (WAt(W2Act, F55[15]))
                    {
                        W2BallUid100End();                                       // uid 100 in Set -> End
                    }

                    if (WAt(W2Act, F55[F55.Length - 1]))
                    {
                        W2Set(WE53);
                    }

                    break;
                case WE56:
                    if (WAt(W2Act, F56[1]))
                    {
                        w[W2Last] = 56;
                        bool left = BossPx < NabelP1MapCenterX;
                        NabelBossFacing = left ? 1 : -1;
                        WTeleport(W2Bmv, BossPx, BossPy, NabelBossZ);
                        WMoveF(
                            W2Act,
                            W2Bmv,
                            F56,
                            1,
                            1,
                            left ? NabelP1MapCenterX - 450 : NabelP1MapCenterX + 450,
                            NabelP1CenterY + 50,
                            160,
                            4);
                    }
                    if (WAt(W2Act, F56[3]))
                    {
                        WMoveSnap(W2Bmv);
                        WMoveByF(W2Act, W2Bmv, F56, 3, 11, 1000, 0, 0);
                    } // ToFront SPLINE (프로젝트 해석 d)
                    if (WAt(W2Act, F56[3]) || WAt(W2Act, F56[7]) || WAt(W2Act, F56[11]))
                    {
                        W2LineCreate(WRr(50, 100), 450, WRr(40, 50));
                        W2LineCreate(WRr(0, 50), 300, WRr(120, 130));
                    } // CreateLine1
                    if (WAt(W2Act, F56[5]) || WAt(W2Act, F56[9]))
                    {
                        W2LineCreate(-200, -650, WRr(-100, -110)); // CreateLine2
                    }

                    if (WAt(W2Act, F56[23]))
                    {
                        W2LinesAttack(); // f23 lines Attack
                    }

                    if (WAt(W2Act, F56[15]))
                    {
                        WMoveSnap(W2Bmv);
                        NabelBossFacing = -NabelBossFacing;
                        WMoveF(W2Act, W2Bmv, F56, 15, 20, BossPx + 40 * NabelBossFacing, BossPy, NabelP1BossHeight, 0);
                    }

                    if (WAt(W2Act, F56[F56.Length - 1]))
                    {
                        W2Set(WE53);
                    }

                    break;
                case WE57:
                    StepW2E57();
                    break;
                case WE52:
                    if (WAt(W2Act, 0))
                    {
                        WMoveByF(W2Act, W2Bmv, F52, 0, 2, -150, 0, 1);
                        w[W2Sc] = -1;
                        Emit("NabelW2Counter", Boss.Position, 0, -1);
                    } // BackMove -150, circles Destroy, CounterMark End
                    if (WAt(W2Act, F52[5]))
                    {
                        W2BallCreate(
                            BossPx + (NextRandom() % 2 == 0 ? 100 : 150) * NabelBossFacing,
                            BossPy + 10 + NextRandom() % 21,
                            0); // GravityBall POS rs(100, 150) rr(10, 30)
                    }

                    if (WAt(W2Act, F52[F52.Length - 1]))
                    {
                        W2Set(WE53);
                    }

                    break;
                case WE58:
                    if (WAt(W2Act, 0))
                    {
                        W2Clear();
                        EndNabelW2(1);
                        WGroggy();
                        w[WxBusy] = TickIndex + MsTicksI(WGroggyMs);
                    }
                    break;
                default:
                    EndNabelW2(2);
                    break;
            }
        }

        void StepW2E57()
        {
            var w = NabelP1Wx;

            if (WAt(W2Act, 0))
            {
                w[W2Sc] = -1;
                w[W2Mark] = -1;
                w[W2Hidden] = 0;
                W2LinesEnd();
                WMoveF(W2Act, W2Bmv, F57, 0, 3, NabelP1MapCenterX, NabelP1CenterY, NabelP1BossHeight + 100, 1);
            }

            if (WAt(W2Act, F57[7]))
            {
                WMoveByF(W2Act, W2Bmv, F57, 7, 10, 0, 10, 1);
            }

            if (WAt(W2Act, F57[20]))
            {
                w[W2Notice] = w[W2Shots] >= W2SuccessMax ? 1 : 2;
                Emit("NabelW2Verdict", Boss.Position, w[W2Shots], -1);
            } // NoticeSuccess / Notice
            if (WAt(W2Act, F57[36]))
            {
                w[W2Success] = w[W2Shots];                                     // SUCCESS_CURRENT o:getCheckedNum() + ElecForceShoot
            }

            if (WAt(W2Act, F57[44]) && w[W2Success] >= W2SuccessMax)
            {
                W2Set(WE58);
                return;
            }          // >= max + 1: Normal; >= max: ADD_PENALTY groggy_bonus_damage 25 (not applied, 프로젝트 해석 h)
            if (WAt(W2Act, F57[50]))
            {
                w[W2Dmg] = TickIndex;
                Emit("NabelW2Mass", Boss.Position, 0, -1);
            } // Damage trigger ON (off at f103)
            if (WAt(W2Act, F57[36] + 1400))
            {
                W2BeadsShot();                                      // ElecForceShoot: Shoot f18 (10 x 100 + 8 x 50 ms) Destroy
            }

            if (WAt(W2Act, F57[115]))
            {
                W2Clear();                                              // f115 destroy floors / beads / balls / managers
            }

            if (WAt(W2Act, F57[105]))
            {
                WMoveF(W2Act, W2Bmv, F57, 105, 109, BossPx, BossPy, NabelP1BossHeight - 20, 1);
            }

            if (WAt(W2Act, F57[110]))
            {
                WMoveByF(W2Act, W2Bmv, F57, 110, 110, 0, 20, 1);
            }

            if (WAt(W2Act, F57[114]))
            {
                WMoveByF(W2Act, W2Bmv, F57, 114, 114, 0, 10, 1);
            }

            if (WAt(W2Act, F57[F57.Length - 1]))
            {
                WRestoreName();
                EndNabelW2(2);
            }
        }

        void UpdateW2Mark()
        {
            var w = NabelP1Wx;

            if (w[W2Mark] < 0 || WMs(w[W2Mark + 3]) >= 1400)
            {
                return;
            }

            var p = P1PlayerById(w[W2Mark]);

            if (p == null)
            {
                return;
            }

            w[W2Mark + 1] = (int)Math.Round(NabelArena.Px(p.Position.x));
            w[W2Mark + 2] = (int)Math.Round(NabelArena.Py(p.Position.y));
        } // W0 Release f14
          // etc_51 CreateCircle: six smallscreencircles from (boss x, y - 120) to x -/+ 200 / 400 / 600 (SPEED 600), exp_time 1800 / 1950 / 2100
        public static readonly int[] W2ScDx = { -200, 200, -400, 400, -600, 600 }, W2ScExp = { 1800, 1800, 1950, 1950, 2100, 2100 };

        public bool NabelW2CircleAt(int c, float tick, out Vector2 px, out float age)
        {
            var w = NabelP1Wx;
            px = default;
            age = -1;

            if (w.Length < WxLen || w[W2Sc] < 0 || tick < w[W2Sc])
            {
                return false;
            }

            age = (tick - w[W2Sc]) / 60f;

            if (age * 1000f > W2ScExp[c] + WScEndHitMs + 600)
            {
                return false;
            }

            float run = Math.Min(Math.Abs(W2ScDx[c]), 600f * age);
            px = new Vector2(w[W2Sc + 1] + Math.Sign(W2ScDx[c]) * run, w[W2Sc + 2] - 120);
            return true;
        }

        void UpdateW2Circles()
        {
            var w = NabelP1Wx;

            if (w[W2Sc] < 0)
            {
                return;
            }

            int ms = WMs(w[W2Sc]);
            bool any = false;

            for (int c = 0; c < 6; c++)
            {
                if (ms <= W2ScExp[c] + WScEndHitMs + 600)
                {
                    any = true;
                }

                if (w[W2ScHit + c] != 0 || ms < W2ScExp[c] + WScEndHitMs)
                {
                    continue;
                }

                w[W2ScHit + c] = 1;
                float x = w[W2Sc + 1] + W2ScDx[c], y = w[W2Sc + 2] - 120;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (SmAlive(p) && H1Ellipse(x, y, NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y)) <= WScR)
                    {
                        SmHit(p, WScBonus, NabelW2Tag, true, 0);
                    }
                }
            }

            if (!any)
            {
                w[W2Sc] = -1;
            }
        }

        void UpdateW2Punch()
        { // punchwave Small (0.6): 1200 x 0.6 forward, half width 150 x 0.6, z <= 250 x 0.6, first 180 ms
            var w = NabelP1Wx;

            if (w[W2Pw + 3] < 0)
            {
                return;
            }

            int ms = WMs(w[W2Pw + 3]);

            if (ms > 1800)
            {
                w[W2Pw + 3] = -1;
                return;
            }

            if (ms >= 180)
            {
                return;
            }

            const float s = .6f;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p) || p.Id < 0 || p.Id > 3 || (w[W2Pw + 4] & (1 << p.Id)) != 0)
                {
                    continue;
                }

                float dx = (NabelArena.Px(p.Position.x) - w[W2Pw]) * w[W2Pw + 2], dy = NabelArena.Py(p.Position.y) - w[W2Pw + 1];

                if (dx < 0 || dx > 1200 * s || Math.Abs(dy) > 150 * s || p.JumpHeight * ProtoSlashRules.HeightPx > 250 * s)
                {
                    continue;
                }

                w[W2Pw + 4] |= 1 << p.Id;
                SmHit(p, WPunchBonus, NabelW2Tag, false, 0);
            }
        }

        void UpdateW2Damage()
        { // etc_57 Damage: CHECK TIME EX 150 REPEAT 15 (프로젝트 해석 e), every player (IS DAMAGE ENABLE 3), until f103
            var w = NabelP1Wx;

            if (w[W2Dmg] < 0)
            {
                return;
            }

            int stop = w[W2Dmg] + MsTicksI(F57[103] - F57[50]);

            for (int k = 1; k <= 15; k++)
            {
                if (TickIndex == w[W2Dmg] + MsTicksI(150 * k) && TickIndex <= stop)
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p))
                        {
                            SmHit(p, WE57Bonus, NabelW2Tag, false, 0);
                        }
                    }

                    break;
                }
            }

            if (TickIndex > w[W2Dmg] + MsTicksI(150 * 15) || TickIndex > stop)
            {
                w[W2Dmg] = -1;
            }
        }
    }
}
