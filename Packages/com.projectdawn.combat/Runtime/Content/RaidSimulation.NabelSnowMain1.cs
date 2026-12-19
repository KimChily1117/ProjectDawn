#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 4 (user: 날씨 메인을 영상 순서대로 — 혹한의 회랑 first). Nabel phase-1 snow main SNOW_MAIN_1 "혹한의 회랑".
    //  Spec (every value below comes from it): Research/nabel-p1-20261121/SPEC-SNOW-MAIN-1.md; dumps p1-etc-dump.txt, p1-attack-dump.txt,
    //  p1-icewind-dump.txt, p1-icewind-dump2.txt; frame starts from Tools/Research/ani_starts.py (the arrays F* below).
    //  Entry: the attack_1 scheduler picks main ATTACK 4 in snow (RaidSimulation.NabelWeatherAi.cs StartNabelP1Attack).
    //  Graph: attack_4 -> etc_1 -> etc_70 -> etc_76 -> etc_78 -> 71 / 72 / 73 / 74 -> etc_78 ... (4th etc_78 of a cycle) -> etc_77 -> etc_70
    //   -> ... (3rd etc_70) -> etc_79 -> success: GROGGY (15 s, the project's "패턴 파훼 · 받는 피해 증가") / fail: Etc_79 hit-all, cleanup.
    //   etc_70 frame 0: ADD_MAIN_COUNT, then the [LIMIT] 1 INIT (wind_main_count 0, dir, eat 0, rush turn randomRange(3, 5)) -- the LIMIT counter
    //   is never reset, so INIT runs once per boss life: 2 cycles x 3 sub-patterns, 2 power winds; a second SNOW_MAIN_1 in the same fight
    //   goes straight to etc_79 (data taken literally, asked the user).
    //  Wind (windcontroller at map (-500, 285), PULL APPENDAGE px / 30 ms, engine ENGINE-Q2-MOVE-GEOM 8): 5 px / 30 ms from the first etc_70,
    //   54 during etc_77 frames 27..55, dir 1 pushes right, -1 pulls left.
    //   PROJECT INTERPRETATION (프로젝트 해석): (a) one pull at a time (the newest strength; the engine's stacking is not confirmed), moved on every
    //   second 60 Hz tick by trunc(power x 33 / 30) px (the engine moves once its timer passes 30 ms); (b) the ice pillar's [SET WIDTH] 90 55 blocks
    //   players as a 90 x 55 px box (the reference video: party members shelter behind the pillar); (c) the pillar's Start SUPER DAMAGE
    //   pushes players out of its 380 circle; (d) rush 109120769 hits along its warning lane (100 px) while it moves at 7000 px/s -- Rush.ani
    //   has no attack box; (e) the etc_74 landing (circle 600, violet) uses Rush_snow 150 -- its attack info is missing; (f) the bottom
    //   thorns' BOTTOM RECT 500 x WIDTH 800 = x from the object 500 px forward, |dy| <= 400 px; (g) the long spear lane = its 80 px warning box;
    //   (h) [INTERPOLATION MOVE TARGET] [SPEED] = px / s; EXPO OUT = 1 - 2^(-10u).
    //  미확인 (not built): ice pillar End explosion (circle 480) and the lasers have no attack info -> drawn only, no damage; statuses
    //   (bleed / burn) wait for a status system; the eat target is 7 (original 14, user round 5: 4-player half). Ice pillar End and lasers stay visual only (user round 5).
    public partial class RaidSimulation
    {
        public const int Sm = 97; // NabelP1Wx slots of this pattern (one checkpointed array, deep-copied in Clone())
        public const int SmAct = Sm + 0,
            SmActTick = Sm + 1,
            SmMainCount = Sm + 2,
            SmSubCount = Sm + 3,
            SmCountAll = Sm + 4,
            SmRushIdx = Sm + 5,
            SmOld = Sm + 6,
            SmOld2 = Sm + 7,
            SmIce = Sm + 8,
         SmEat = Sm + 9,
            SmSuccess = Sm + 10,
            SmWindDir = Sm + 11,
            SmWindPow = Sm + 12,
            SmWindOn = Sm + 13,
            SmInit = Sm + 14,
            SmRand = Sm + 15,
            SmPreset = Sm + 16,
            SmParry = Sm + 17,
            SmHidden = Sm + 18,
         SmMv = Sm + 19 /* fromX fromY fromZ toX toY toZ t0 t1 curve */,
            SmSub = Sm + 28,
            SmRing = Sm + 29,
            SmPil = Sm + 31 /* 2 x (x, y, born, end, alive) */,
         SmFl = Sm + 41 /* 2 x (target, born, fixX, fixY, spare) */,
            SmBd = Sm + 51 /* 8 x (x, y, born, eaten) */,
            SmBa = Sm + 83 /* 5 x (x, y, trigger) */,
            SmBaDir = Sm + 98,
         SmSp = Sm + 99 /* 9 x (y, born, parry) */,
            SmSpX = Sm + 126,
            SmSpDir = Sm + 127,
            SmLn = Sm + 128 /* maker1X, t1, maker2X, t2 */,
            SmLnY = Sm + 132,
            SmRushHit = Sm + 134 /* 2 */,
         SmLnHit = Sm + 136 /* 2 */,
            SmSpHit = Sm + 138 /* 2 */,
            SmRuns = Sm + 140,
            SmResult = Sm + 141,
            SmEndTick = Sm + 142,
            SmWindFx = Sm + 143,
            SmLen = 144;
        public const int SmA4 = 4,
            SmE1 = 1,
            SmE70 = 70,
            SmE71 = 71,
            SmE72 = 72,
            SmE73 = 73,
            SmE74 = 74,
            SmE76 = 76,
            SmE77 = 77,
            SmE78 = 78,
            SmE79 = 79,
            SmE37 = 37;
        // frame starts (ms) of the body ANIs (ani_starts.py)
        static readonly int[] FA4 =
        {
            0,
            150,
            300,
            450,
            570,
            690,
            840,
            990,
            1110,
            1230,
            1350,
            1470,
            2020,
            2140,
            2260,
            2410,
            2590,
            2740,
            2890,
            3040,
            3160,
            3280,
            3400,
            4200
        },
         FE1 = { 0, 500, 615, 691, 767, 1067, 1187, 1307, 1427, 1547, 1667, 1747, 2247, 2327, 2447 },
         FE71 =
         {
             0,
             240,
             360,
             480,
             630,
             710,
             790,
             1030,
             1150,
             1270,
             1390,
             1510,
             1630,
             1750,
             1870,
             1990,
             2110,
             2230,
             2350,
             2470,
             2670,
             3970,
             4030,
             4090,
             4150,
             4210,
             4270,
             4770
         },
         FE72 =
         {
             0,
             120,
             200,
             280,
             360,
             860,
             940,
             1020,
             1100,
             1250,
             1370,
             1490,
             1610,
             1730,
             1850,
             1970,
             2770,
             2850,
             2970,
             3090,
             3210,
             3330,
             3530,
             3730,
             3850,
             3970,
             4970
         },
         FE73 =
         {
             0,
             240,
             390,
             540,
             690,
             840,
             990,
             1110,
             1230,
             1350,
             1470,
             1590,
             1890,
             2010,
             2610,
             2730,
             2850,
             3150,
             3750,
             3870,
             4170,
             4290,
             4890,
             5010,
             5210,
             5330,
             6510,
             6570,
             6630,
             6690,
             6750,
             6810,
             6870,
             7670,
             8070
         },
         FE74 =
         {
             0,
             420,
             920,
             1720,
             1840,
             2830,
             2950,
             3940,
             4840,
             5650,
             6370,
             8370,
             8520,
             8670,
             9870,
             11270,
             11330,
             11390,
             11590,
             11890,
             12010,
             12510,
             13010
         };
        public const int SmA4Ms = 4200,
            SmE1Ms = 2447,
            SmE70OutMs = 240,
            SmE76OutMs = 2400,
            SmE71Ms = 4770,
            SmE72Ms = 4970,
            SmE73Ms = 8070,
            SmE74Ms = 13010,
            SmE77OutMs = 9720,
            SmE79Ms = 14100,
            SmE37Ms = 4060;
        // c:wind_pattern_eat_count_max: original 14 (12 players); user 2026-11-21 round 5: 4-player rule (half) -> 7 (4인 환산, 사용자 결정)
        public const int SmEatOriginal = 14,
            SmEatMax = 7,
            SmPillarDelayMs = 3100,
            SmPillarStartMs = 280,
            SmPillarEndMs = 3000,
            SmFlameDelayMs = 4000,
            SmFlameReleaseMs = 3200,
            SmBeadStartMs = 480,
            SmBeadLoopMs = 5000,
         SmRingStartMs = 2720,
            SmRingCheckMs = 300,
            SmRingEndMs = 7600,
            SmSpearWaitMs = 1020,
            SmLineHitMs = 2148,
            SmLineHitLenMs = 330,
            SmRushReadyMs = 1800,
            SmRushLifeMs = 1500;
        public const float SmWindX = -500f, SmPillarHalfX = 45f, SmPillarHalfY = 27.5f;
        public const string NabelSm1Tag = "NabelSm1", NabelSm1LandTag = "NabelSm1Land", NabelSm1SpearTag = "NabelSm1Spear";
        // attack infos (spec 5): [damage bonus new]
        public const float SmBottomBonus = 120f,
            SmFallBonus = 40f,
            SmRushBonus = 150f,
            SmRingBonus = 500f,
            SmSpearBonus = 130f,
            SmLineBonus = 200f,
            SmEtc79Bonus = 150f;
        static readonly int[] SmPillarX = { 550, 950, 750 }, SmPillarY = { 390, 390, 504 };
        static readonly int[] SmRushPreset1 =
        {
            201,
            205,
            206,
            202,
            205,
            203,
            201,
            207,
            200,
            205,
            205,
            203,
            201,
            205,
            207,
            200,
            205,
            200,
            202,
            207,
            203,
            204
        },
         SmRushPreset2 = { 200, 207, 204, 203, 201, 204, 205, 202, 200, 207, 207, 202, 201, 205, 207, 200, 204, 203, 200, 207, 200, 204 };
        static readonly int[] SmRushMs = { 1720, 1840, 2830, 2950, 3940, 4840, 5650, 6370, 8370, 8520, 8670 };
        // etc_73 long spears: wave -> 3 (dy, parry) pairs per random_value (P1 / P2; P2 wave 2 has two)
        static readonly int[][] SmSpearP1 =
        {
            new[] { -160, 1, -80, 0, 0, 0 },
            new[] { -80, 1, 0, 0, 80, 1 },
            new[] { 80, 0, -80, 0, -160, 1 }
        },
         SmSpearP2 = { new[] { 80, 0, 0, 0, -160, 1 }, new[] { 0, 0, -80, 0 }, new[] { 80, 0, 0, 1, -80, 0 } };
        static readonly int[] SmSpearWaveMs = { 1590, 2730, 3870 };
        static readonly int[] SmRingInner = { 0, 1330, 1080, 850 };
        public int NabelP1ForceMain = -1; // tests: force the main index picked by etc_44 (not checkpointed; set before the fight)
        public static int NabelP1QaMain = ReadNabelQaMain();

        // PROJECT_DAWN_QA_NABEL_P1_MAIN: snow 4|7, heat 11|19, rain 20|26 (round 13: 20 = 전류 폭우, 26 = 내려치는 빛), with PROJECT_DAWN_QA_NABEL_WEATHER
        static int ReadNabelQaMain()
        {
            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_NABEL_P1_MAIN");
                return int.TryParse(v?.Trim(), out int n) ? n : -1;
            }
            catch
            {
                return -1;
            }
        }
        public bool NabelSm1Running => NabelP1Wx[SmAct] >= 0;

        public static void InitSm1Slots(int[] a)
        {
            a[SmAct] = -1;
            a[SmWindOn] = -1;
            a[SmOld] = a[SmOld2] = a[SmIce] = -1;
            a[SmMv + 6] = a[SmMv + 7] = -1;
            a[SmRing] = -1;
            a[SmEndTick] = -1;
            a[SmWindFx] = -1;
            a[SmWindDir] = 1;

            for (int k = 0; k < 2; k++)
            {
                a[SmPil + k * 5 + 4] = 0;
                a[SmFl + k * 5] = -1;
            }

            for (int k = 0; k < 8; k++)
            {
                a[SmBd + k * 4 + 2] = -1;
            }

            for (int k = 0; k < 5; k++)
            {
                a[SmBa + k * 3 + 2] = -1;
            }

            for (int k = 0; k < 9; k++)
            {
                a[SmSp + k * 3 + 1] = -1;
            }

            a[SmLn + 1] = a[SmLn + 3] = -1;
        }

        int SmT(int ms) => NabelP1Wx[SmActTick] + MsTicksI(ms);

        bool SmAt(int ms) => TickIndex == SmT(ms);

        public int SmActMs(float tick) => (int)Math.Round((tick - NabelP1Wx[SmActTick]) * 1000f / 60f);

        // ---- entry / exit ----
        void BeginNabelSm1()
        {
            var w = NabelP1Wx;
            w[SmRuns]++;
            w[SmResult] = 0;
            Boss.PatternName = "만들어진 신 나벨 · 혹한의 회랑";
            Emit("NabelSm1Start", Boss.Position, w[SmRuns], -1);
            SmSet(SmA4);
            SmStep(); // round 10 fix: the scheduler runs after UpdateNabelSm1 in the tick, so attack_4 frame 0 never fired; run it now
        }

        void EndNabelSm1(int result)
        {
            var w = NabelP1Wx;
            w[SmResult] = result;
            w[SmAct] = -1;
            w[SmWindOn] = -1;
            w[SmWindPow] = 0;
            w[SmHidden] = 0;
            w[SmMv + 7] = -1;
            w[WxBusy] = TickIndex;
            Emit("NabelSm1End", Boss.Position, result, -1);
        }

        void SmClearObjects(bool pillars)
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 8; k++)
            {
                w[SmBd + k * 4 + 2] = -1;
            }

            for (int k = 0; k < 2; k++)
            {
                w[SmFl + k * 5] = -1;
            }

            for (int k = 0; k < 9; k++)
            {
                w[SmSp + k * 3 + 1] = -1;
            }

            for (int k = 0; k < 5; k++)
            {
                w[SmBa + k * 3 + 2] = -1;
            }

            w[SmLn + 1] = w[SmLn + 3] = -1;
            w[SmRing] = -1;

            if (pillars)
            {
                for (int k = 0; k < 2; k++)
                {
                    w[SmPil + k * 5 + 4] = 0;
                }
            }

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var t = Zones[i].Tag;

                if (t == NabelSm1Tag || t == NabelSm1LandTag || t == NabelSm1SpearTag)
                {
                    Zones.RemoveAt(i);
                }
            }
        }

        void SmSet(int act)
        {
            var w = NabelP1Wx;
            w[SmAct] = act;
            w[SmActTick] = TickIndex;
            PlayNabelP1Body(act == SmA4 ? P1BodyAttack + 4 : P1BodyEtc + act); /* round 6 body */
            w[SmMv + 7] = -1;
            w[SmSub] = act >= 71 && act <= 74 ? act : w[SmSub];
            Emit("NabelSm1Act", Boss.Position, act, -1);
        }

        // ---- boss motion ([INTERPOLATION MOVE TARGET]) ----
        void SmMove(int t0, int t1, float x, float y, float z, int curve)
        {
            var w = NabelP1Wx;
            w[SmMv] = (int)Math.Round(BossPx);
            w[SmMv + 1] = (int)Math.Round(BossPy);
            w[SmMv + 2] = (int)Math.Round(NabelBossZ);
            w[SmMv + 3] = (int)Math.Round(x);
            w[SmMv + 4] = (int)Math.Round(y);
            w[SmMv + 5] = (int)Math.Round(z);
            w[SmMv + 6] = SmT(t0);
            w[SmMv + 7] = Math.Max(SmT(t0), SmT(t1));
            w[SmMv + 8] = curve;
        }

        void SmMoveBy(int t0, int t1, float dx, float dz, int curve) => SmMove(
            t0,
            t1,
            BossPx + dx * NabelBossFacing,
            BossPy,
            NabelBossZ + dz,
            curve);

        void SmTeleport(float x, float y, float z)
        {
            NabelP1Wx[SmMv + 7] = -1;
            Boss.Position = Map(x, y);
            NabelBossZ = z;
        }

        void UpdateSmMove()
        {
            var w = NabelP1Wx;

            if (w[SmMv + 7] < 0 || TickIndex < w[SmMv + 6])
            {
                return;
            }

            float u = w[SmMv + 7] <= w[SmMv + 6] ? 1f : Math.Min(1f, (TickIndex - w[SmMv + 6]) / (float)(w[SmMv + 7] - w[SmMv + 6]));
            int c = w[SmMv + 8];
            float k = c == 1 ? 2 * u - u * u : c == 2 ? u * u : c == 3 ? (u >= 1 ? 1f : 1f - (float)Math.Pow(2, -10 * u)) : u;
            Boss.Position = Map(w[SmMv] + (w[SmMv + 3] - w[SmMv]) * k, w[SmMv + 1] + (w[SmMv + 4] - w[SmMv + 1]) * k);
            NabelBossZ = w[SmMv + 2] + (w[SmMv + 5] - w[SmMv + 2]) * k;

            if (u >= 1)
            {
                w[SmMv + 7] = -1;
            }
        }

        // ---- per tick ----
        void UpdateNabelSm1()
        {
            var w = NabelP1Wx;

            if (w[SmAct] >= 0)
            {
                for (int guard = 0; guard < 4; guard++)
                {
                    int act = w[SmAct], t = w[SmActTick];
                    SmStep();

                    if (w[SmAct] == act && w[SmActTick] == t || w[SmAct] < 0)
                    {
                        break;
                    }
                }
            }

            if (w[SmAct] >= 0)
            {
                UpdateSmMove();
            }

            UpdateSmWind();
            UpdateSmPillars();
            UpdateSmFlames();
            UpdateSmBeads();
            UpdateSmBottoms();
            UpdateSmSpears();
            UpdateSmLines();
            UpdateSmRushes();
            UpdateSmRing();
        }

        void SmStep()
        {
            var w = NabelP1Wx;
            int a = w[SmAct];

            switch (a)
            {
                case SmA4: // attack_4
                    if (SmAt(0))
                    {
                        NabelBossFacing = 1;
                        SmMoveBy(FA4[1], FA4[4], 18, 0, 0);
                    }
                    if (SmAt(FA4[4]))
                    {
                        SmMoveBy(FA4[4], FA4[6], 6, 0, 0);
                    }

                    if (SmAt(FA4[6]))
                    {
                        SmMoveBy(FA4[6], FA4[9], 18, 0, 0);
                    }

                    if (SmAt(SmA4Ms))
                    {
                        SmSet(SmE1);
                    }

                    break;
                case SmE1: // etc_1
                    if (SmAt(0))
                    {
                        SmTeleport(NabelP1MapCenterX - 300, NabelP1CenterY, 150);
                    }

                    if (SmAt(FE1[1]))
                    {
                        SmMoveBy(FE1[1], FE1[4], 50, -20, 1);
                    }

                    if (SmAt(FE1[4]))
                    {
                        SmMoveBy(FE1[4], FE1[5], 12, -5, 1);
                    }

                    if (SmAt(FE1[6]))
                    {
                        SmMoveBy(FE1[6], FE1[10], 130, 0, 1);
                    }

                    if (SmAt(FE1[12]))
                    {
                        SmMoveBy(FE1[12], FE1[14], 0, 12, 2);
                    }

                    if (SmAt(SmE1Ms))
                    {
                        SmSet(SmE70);
                    }

                    break;
                case SmE70:
                    if (SmAt(0))
                    {
                        w[SmSubCount] = 0;
                        w[SmMainCount] = Math.Min(w[SmMainCount] + 1, 2); // CLEAR_SUBPATTERN, ADD_MAIN_COUNT
                        if (w[SmInit] == 0)
                        {
                            w[SmInit] = 1;
                            w[SmWindDir] = NextRandom() % 2 == 0 ? -1 : 1;
                            w[SmEat] = 0;
                            w[SmMainCount] = 0;
                            w[SmSuccess] = 0;
                            w[SmRushIdx] = 3 + (int)(NextRandom() % 3);
                            w[SmWindPow] = 5;
                        } // [LIMIT] 1 INIT + POWER_MIDDLE
                        SmWindChange(w[SmWindPow] == 0 ? 5 : w[SmWindPow]);
                    }
                    if (SmAt(SmE70OutMs))
                    {
                        SmSet(w[SmMainCount] >= 2 ? SmE79 : SmE76);
                    }

                    break;
                case SmE76:
                    if (SmAt(0))
                    {
                        w[SmOld] = w[SmOld2] = -1;
                        w[SmRand] = (int)(NextRandom() % 3);

                        for (int k = 0; k < 2; k++)
                        {
                            SmPillarEnd(k);
                        }
                    }
                    if (SmAt(120))
                    {
                        SmPillarCreate(SmPillarX[w[SmRand]], SmPillarY[w[SmRand]]);
                    }

                    if (SmAt(SmE76OutMs))
                    {
                        SmSet(SmE78);
                    }

                    break;
                case SmE78:
                    SmSelectSub();
                    break;
                case SmE71:
                    StepSm71();
                    break;
                case SmE72:
                    StepSm72();
                    break;
                case SmE73:
                    StepSm73();
                    break;
                case SmE74:
                    StepSm74();
                    break;
                case SmE77:
                    StepSm77();
                    break;
                case SmE79:
                    StepSm79();
                    break;
                case SmE37: // SHIELD_SHORT_GROGGY etc_37 -> CUSTOM 78
                    if (SmAt(100))
                    {
                        SmMoveBy(100, 1100, -80, 0, 1);
                    }

                    if (SmAt(3220))
                    {
                        SmMoveBy(3220, 3700, 80, 0, 2);
                    }

                    if (SmAt(SmE37Ms))
                    {
                        SmSet(SmE78);
                    }

                    break;
            }
        }

        // etc_78
        void SmSelectSub()
        {
            var w = NabelP1Wx;

            if (!SmAt(0))
            {
                return;
            }

            w[SmSubCount]++;

            if (w[SmSubCount] > 3)
            {
                SmSet(SmE77);
                return;
            }

            w[SmCountAll]++;
            int pick;

            if (w[SmCountAll] == w[SmRushIdx])
            {
                pick = 74;
                w[SmOld2] = w[SmOld];
                w[SmOld] = 74;
            }
            else
            {
                int n = 0;

                for (int c = 71; c <= 73; c++)
                {
                    if (c != w[SmOld] && c != w[SmOld2] && c != w[SmIce])
                    {
                        n++;
                    }
                }

                if (n == 0)
                {
                    pick = 71; // randomSelectExcept with no candidate fails in the engine (unreached: two excludes at most among three + rush)
                }
                else
                {
                    int k = (int)(NextRandom() % (uint)n);
                    pick = 71;

                    for (int c = 71; c <= 73; c++)
                    {
                        if (c != w[SmOld] && c != w[SmOld2] && c != w[SmIce])
                        {
                            if (k == 0)
                            {
                                pick = c;
                                break;
                            }

                            k--;
                        }
                    }
                }

                w[SmOld2] = w[SmOld];
                w[SmOld] = pick;
                w[SmIce] = pick == 73 ? 73 : -1;
            }

            SmSet(pick);
        }

        void StepSm71()
        {
            var w = NabelP1Wx;

            if (SmAt(0))
            {
                bool left = BossPx > NabelP1MapCenterX;
                NabelBossFacing = left ? -1 : 1;
                SmMove(FE71[1], FE71[5], left ? 120 : 1380, NabelP1CenterY, NabelP1BossHeight, 1);
                SmFlameCreate(SmFlameTarget(true));
            }

            if (SmAt(FE71[5]))
            {
                NabelBossFacing = -NabelBossFacing;
            }

            for (int k = 0; k < 4; k++)
            {
                if (SmAt(FE71[7 + 2 * k]))
                {
                    SmBottomCreate(k, BossPx + 330 * k * NabelBossFacing, BossPy, NabelBossFacing);
                }
            }

            if (SmAt(FE71[19]))
            {
                SmMoveBy(FE71[19], FE71[20], -30, 0, 1);
            }

            if (SmAt(FE71[20]))
            {
                Emit("NabelSm1JumpWarn", Boss.Position, 1400, -1); // BOX 1500 x 500 1400 + 200, BOX JUMP MARK
            }

            if (SmAt(FE71[21]))
            {
                SmMoveBy(FE71[21], FE71[22], 90, 0, 3);
            }

            for (int k = 0; k < 4; k++)
            {
                if (SmAt(FE71[21 + k]))
                {
                    SmBottomTrigger(k);
                }
            }

            if (SmAt(SmE71Ms))
            {
                SmSet(SmE78);
            }
        }

        void StepSm72()
        {
            var w = NabelP1Wx;

            if (SmAt(0))
            {
                NabelBossFacing = 1;
            }

            if (SmAt(FE72[1]))
            {
                SmMoveBy(FE72[1], FE72[4], -10, 20, 1);
            }

            if (SmAt(FE72[4]))
            {
                w[SmHidden] = 1;
                SmTeleport(NabelP1MapCenterX - 40, NabelP1CenterY, 100);
            }

            if (SmAt(FE72[5]))
            {
                w[SmHidden] = 0;
            }

            if (SmAt(FE72[9]))
            {
                SmMoveBy(FE72[9], FE72[15], 40, 0, 0);
            }

            if (SmAt(FE72[16]))
            {
                w[SmLn] = (int)Math.Round(BossPx + 80 * NabelBossFacing);
                w[SmLn + 1] = TickIndex;
                w[SmLnY] = (int)Math.Round(BossPy);
                w[SmLnHit] = 0;
                SmFlameCreate(SmFlameTarget(false));
            }

            if (SmAt(FE72[18]))
            {
                w[SmLn + 2] = (int)Math.Round(BossPx + 120 * NabelBossFacing);
                w[SmLn + 3] = TickIndex;
                w[SmLnHit + 1] = 0;
            }

            if (SmAt(SmE72Ms))
            {
                SmSet(SmE78);
            }
        }

        void StepSm73()
        {
            var w = NabelP1Wx;

            if (SmAt(0))
            {
                w[SmRand] = (int)(NextRandom() % 2);
                bool right = BossPx < NabelP1MapCenterX;
                NabelBossFacing = right ? 1 : -1;
                SmMove(FE73[1], FE73[5], right ? 1280 : 160, NabelP1CenterY - 40, NabelP1BossHeight, 1);
            }

            if (SmAt(FE73[5]))
            {
                NabelBossFacing = -NabelBossFacing;
            }

            for (int k = 0; k < 5; k++)
            {
                if (SmAt(FE73[6 + k]))
                {
                    SmBottomCreate(k, BossPx + 300 * k * NabelBossFacing, BossPy, NabelBossFacing);
                }
            }

            for (int v = 0; v < 3; v++)
            {
                if (SmAt(SmSpearWaveMs[v]))
                {
                    SmSpearWave(v);
                }
            }

            if (SmAt(FE73[25]))
            {
                Emit("NabelSm1JumpWarn", Boss.Position, 1180, -1);
                SmFlameCreate(SmFlameTarget(false));
            }

            if (SmAt(FE73[27]))
            {
                SmMoveBy(FE73[31], FE73[34], -20, 0, 1); // f26's BackMove is cancelled by f27's STOP INTERPOLATION MOVE TARGET
            }

            for (int k = 0; k < 5; k++)
            {
                if (SmAt(FE73[27 + k]))
                {
                    SmBottomTrigger(k);
                }
            }

            if (SmAt(SmE73Ms))
            {
                SmSet(SmE78);
            }
        }

        void StepSm74()
        {
            var w = NabelP1Wx;

            if (SmAt(0))
            {
                w[SmPreset] = (int)(NextRandom() % 2);
                w[SmParry] = 0;
                w[SmRushHit] = w[SmRushHit + 1] = 0;
                SmMoveBy(0, 240, -100, 70, 1);
            }

            if (SmAt(FE74[1]))
            {
                SmMoveBy(FE74[1], FE74[1] + 500, 1700, 2000, 1); // off screen
            }

            if (SmAt(FE74[14]))
            {
                SmTeleport(NabelP1MapCenterX - 300, NabelP1CenterY, 500);
                Emit("NabelSm1Violet", Map(NabelP1MapCenterX, NabelP1CenterY), 600, -1);
            }

            if (SmAt(FE74[15]))
            {
                NabelBossFacing = 1;
                SmTeleport(NabelP1MapCenterX, NabelP1CenterY, 100);
            }

            if (SmAt(FE74[16]))
            {
                SmTeleport(NabelP1MapCenterX, NabelP1CenterY, 0);

                // WHICH ENEMY in SIMPLE WARNING CIRCLE 600 around the boss -> Damage (attack info missing: 프로젝트 해석 Rush_snow 150), violet
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p))
                    {
                        continue;
                    }

                    if (SmCircleD(p, NabelP1MapCenterX, NabelP1CenterY) > 300)
                    {
                        continue;
                    }

                    SmHit(p, SmRushBonus, NabelSm1LandTag, false, 2);
                }
            }

            if (SmAt(FE74[16] + 4) && w[SmParry] != 0)
            { // ON FINISH CHARACTER PARRYING CHECKER: >= 1 success -> SHIELD_SHORT_GROGGY + 2 beads
                float bx = BossPx, by = BossPy;
                SmBeadCreate(bx - 10 + (NextRandom() % 2 == 0 ? -80 : -100), by - 10 + (NextRandom() % 2 == 0 ? -30 : -50));
                SmBeadCreate(bx + 10 + (NextRandom() % 2 == 0 ? 80 : 100), by - 10 + (NextRandom() % 2 == 0 ? -30 : -50));
                Emit("NabelSm1Parried", Boss.Position, 0, -1);
                SmSet(SmE37);
                return;
            }

            if (SmAt(SmE74Ms))
            {
                SmSet(SmE78);
            }
        }

        public void NabelSm1Parried(AttackZone zone)
        {
            if (NabelSm1Running && NabelP1Wx[SmAct] == SmE74)
            {
                NabelP1Wx[SmParry] = 1;
            }
        }

        void StepSm77()
        {
            var w = NabelP1Wx;

            if (SmAt(0))
            {
                SmMoveBy(0, 600, 30, 0, 1);
                Boss.PatternName = "만들어진 신 나벨 · 혹한의 회랑 (강풍)";
            }

            if (SmAt(600))
            {
                w[SmHidden] = 1;
                SmTeleport(NabelP1MapCenterX, NabelP1CenterY, 120);
            } // mapCenterY(): 미확인, 420 used
            if (SmAt(2600))
            {
                w[SmHidden] = 0;
                SmMoveBy(2600, 3080, -30, 0, 1);
            }

            if (SmAt(SmRingStartMs))
            {
                w[SmRing] = TickIndex;
                Emit("NabelSm1Ring", Map(NabelP1MapCenterX, 430), Math.Max(1, Math.Min(3, w[WxLv])), -1);
            }

            if (SmAt(5340))
            {
                SmWindChange(54);
            }

            if (SmAt(7620))
            {
                SmWindChange(5);
            }

            if (SmAt(8760))
            {
                SmMove(8760, 9240, BossPx, BossPy, 0, 1);
            }

            if (SmAt(SmE77OutMs))
            {
                Boss.PatternName = "만들어진 신 나벨 · 혹한의 회랑";
                SmSet(SmE70);
            }
        }

        void StepSm79()
        {
            var w = NabelP1Wx;

            if (SmAt(0))
            {
                SmMoveBy(0, 600, 70, 0, 1);
            }

            if (SmAt(600))
            {
                w[SmHidden] = 1;
                SmTeleport(NabelP1MapCenterX - 30, NabelP1CenterY, 200);
            }

            if (SmAt(1600))
            {
                w[SmHidden] = 0;
                SmMove(1600, 2080, NabelP1MapCenterX, BossPy, NabelBossZ, 1);
            }

            if (SmAt(2080))
            {
                for (int k = 0; k < 8; k++)
                {
                    w[SmBd + k * 4 + 2] = -1;
                }

                for (int k = 0; k < 2; k++)
                {
                    SmPillarEnd(k);
                }

                Emit("NabelSm1Verdict", Boss.Position, w[SmEat] >= SmEatMax ? 1 : 0, -1);
            }

            // f46 fireshooter (eat >= 14) -> f58 Shoot -> +588 ms success = 1 -> [CHECK TIME EX] 100 Finish (frame > 40) -> GROGGY 0
            if (TickIndex >= SmT(8180 + 588) && w[SmSuccess] == 0 && w[SmEat] >= SmEatMax && TickIndex < SmT(8180 + 700))
            {
                w[SmSuccess] = 1;
            }

            if (w[SmSuccess] == 1 && TickIndex >= SmT(8180 + 588) && (TickIndex - SmT(0)) % MsTicksI(100) == 0)
            {
                SmClearObjects(true);
                NabelVulnerableUntilTick = TickIndex + MsTicksI(15000);
                Boss.PatternName = "패턴 파훼 · 받는 피해 증가";
                EndNabelSm1(1);
                w[WxBusy] = TickIndex + MsTicksI(15000);
                PlayNabelP1Body(P1BodyGroggy);
                return; // GROGGY etc_59: the boss is down for its 15 s
            }

            if (w[SmSuccess] == 0)
            {
                for (int f = 0; f < 9; f++)
                {
                    for (int r = 0; r < 3; r++)
                    {
                        if (SmAt(9080 + 120 * f + 30 * r))
                        {
                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (SmAlive(p))
                                {
                                    SmHit(p, SmEtc79Bonus, NabelSm1Tag, false, 0);
                                }
                            } // f64..72 x3, IS DAMAGE ENABLE 3, no range
                        }
                    }
                }
            }

            if (SmAt(10280))
            {
                SmMove(10280, 11780, BossPx, BossPy, NabelBossZ - 10, 3);
            }

            if (SmAt(11900))
            {
                SmMoveBy(11900, 12500, 90, 0, 1);
            }

            if (SmAt(12380))
            {
                SmClearObjects(true);
                w[SmWindOn] = -1;
                w[SmWindPow] = 0;
                // patternchangeeraser ARG 1 (Snow): also the snow area objects 109128500..503 and the snowman appendages (data taken literally)
                w[WxSnow] = -1;
                w[WxCtrlTick] = -1;

                for (int k = 0; k < 4; k++)
                {
                    w[WxZomb0 + k * 5] = 0;
                }
            }

            if (SmAt(12500))
            {
                w[SmHidden] = 1;
                SmTeleport(NabelP1MapCenterX + 70, NabelP1CenterY, NabelP1BossHeight);
            }

            if (SmAt(13500))
            {
                w[SmHidden] = 0;
                SmMoveBy(13500, 13980, -70, 0, 1);
            }

            if (SmAt(SmE79Ms))
            {
                Boss.PatternName = "만들어진 신 나벨 · " + NabelWeatherName(w[WxWeather]) + " " + w[WxLv] + "단계";
                EndNabelSm1(2);
            }
        }

        // ---- helpers ----
        bool SmAlive(PlayerState p) => p.Hp > 0 && !p.Departed && !p.Disconnected && p.RoomId == BossRoom;

        int SmCircleD(PlayerState p, float x, float y)
        {
            float dx = NabelArena.Px(p.Position.x) - x;
            double dy = Math.Truncate((NabelArena.Py(p.Position.y) - y) / .29);
            return (int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy));
        }

        void SmHit(PlayerState p, float bonus, string tag, bool noDown, int guardCue)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(bonus), tag);
            z.TargetId = p.Id;
            z.NoDown = noDown;
            z.GuardCue = guardCue;
            AddEnemy(z, 0, ref end);
            Emit(tag, p.Position, (int)bonus, p.Id);
        }

        void SmSnow(PlayerState p, int amount)
        {
            for (int k = 0; k < amount; k += SnowGaugeHit)
            {
                NabelP1SnowHitPlayer(p);
            }
        } // [custom damage] [nabel snow] n (gauge steps of 25; the 1 s lockout applies)
          // ---- wind ----
        void SmWindChange(int pow)
        {
            var w = NabelP1Wx;
            w[SmWindPow] = pow;

            if (w[SmWindOn] < 0)
            {
                w[SmWindOn] = TickIndex;
            }

            w[SmWindFx] = TickIndex;
            Emit("NabelSm1Wind", Boss.Position, pow * w[SmWindDir], -1);
        }

        void UpdateSmWind()
        {
            var w = NabelP1Wx;

            if (w[SmWindOn] < 0 || w[SmWindPow] <= 0 || w[WxWeather] != NabelWeatherSnow)
            {
                return;
            }

            if (((TickIndex - w[SmWindOn]) & 1) != 0)
            {
                return;
            }

            int step = (int)Math.Truncate(w[SmWindPow] * 33 / 30.0) * w[SmWindDir]; // the pivot (-500, 285) is always left of the players
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p))
                {
                    continue;
                }

                float x = NabelArena.Px(p.Position.x) + step;
                x = Math.Max(NabelP1MinX, Math.Min(NabelP1MaxX, x));
                p.Position = new Vector2(NabelArena.ToWorld(x, 0).x, p.Position.y);
                SmBlockPillars(p, step);
            }
        }

        // ---- ice pillar 109121948 ----
        void SmPillarCreate(int x, int y)
        {
            var w = NabelP1Wx;
            int k = w[SmPil + 4] == 0 ? 0 : w[SmPil + 9] == 0 ? 1 : 0;
            int o = SmPil + k * 5;
            w[o] = x;
            w[o + 1] = y;
            w[o + 2] = TickIndex;
            w[o + 3] = -1;
            w[o + 4] = 1;
            Emit("NabelSm1Pillar", Map(x, y), k, -1);
        }

        void SmPillarEnd(int k)
        {
            var w = NabelP1Wx;
            int o = SmPil + k * 5;

            if (w[o + 4] == 0 || w[o + 3] >= 0)
            {
                return;
            }

            w[o + 3] = TickIndex;
        }

        public bool SmPillarSolid(int k, float tick)
        {
            var w = NabelP1Wx;
            int o = SmPil + k * 5;

            if (w[o + 4] == 0)
            {
                return false;
            }

            if (tick < w[o + 2] + MsTicksI(SmPillarDelayMs + SmPillarStartMs))
            {
                return false;
            }

            return w[o + 3] < 0 || tick < w[o + 3] + MsTicksI(900);
        }

        void SmBlockPillars(PlayerState p, int push)
        {
            for (int k = 0; k < 2; k++)
            {
                if (!SmPillarSolid(k, TickIndex))
                {
                    continue;
                }

                var w = NabelP1Wx;
                int o = SmPil + k * 5;
                float x = NabelArena.Px(p.Position.x), y = NabelArena.Py(p.Position.y);

                if (Math.Abs(y - w[o + 1]) >= SmPillarHalfY || Math.Abs(x - w[o]) >= SmPillarHalfX)
                {
                    continue;
                }

                float side = push != 0 ? -Math.Sign(push) : (x < w[o] ? -1 : 1);
                float nx = w[o] + side * SmPillarHalfX;
                p.Position = new Vector2(NabelArena.ToWorld(nx, 0).x, p.Position.y);
            }
        }

        void UpdateSmPillars()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 2; k++)
            {
                int o = SmPil + k * 5;

                if (w[o + 4] == 0)
                {
                    continue;
                }

                int born = w[o + 2];

                if (TickIndex == born + MsTicksI(SmPillarDelayMs + 200))
                { // Start f1: SUPER DAMAGE in circle 380 (프로젝트 해석: pushed out of the circle, no damage)
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!SmAlive(p) || SmCircleD(p, w[o], w[o + 1]) > 190)
                        {
                            continue;
                        }

                        float x = NabelArena.Px(p.Position.x), side = x < w[o] ? -1 : 1;
                        float nx = Math.Max(NabelP1MinX, Math.Min(NabelP1MaxX, w[o] + side * 191));
                        p.Position = new Vector2(NabelArena.ToWorld(nx, 0).x, p.Position.y);
                        Emit("NabelSm1PillarPush", p.Position, 0, p.Id);
                    }
                }

                if (w[o + 3] < 0
                    && TickIndex >= born + MsTicksI(SmPillarDelayMs + SmPillarStartMs)
                    && (TickIndex - born - MsTicksI(SmPillarDelayMs + SmPillarStartMs)) % MsTicksI(300) == 0)
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!SmAlive(p) || SmCircleD(p, w[o], w[o + 1]) > 50)
                        {
                            continue; // EscapeCharacter
                        }

                        float nx = Math.Max(
                            NabelP1MinX,
                            Math.Min(NabelP1MaxX, NabelArena.Px(p.Position.x) + (NextRandom() % 2 == 0 ? -30 : 30)));
                        p.Position = new Vector2(NabelArena.ToWorld(nx, 0).x, p.Position.y);
                    }
                }

                if (w[o + 3] < 0)
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p))
                        {
                            SmBlockPillars(p, 0);
                        }
                    }
                }

                if (w[o + 3] >= 0 && TickIndex >= w[o + 3] + MsTicksI(SmPillarEndMs))
                {
                    w[o + 4] = 0; // End f3 explosion (circle 480): attack info missing -> 미확인, no damage
                }
            }
        }

        // ---- red circle (fallattack 109120767) ----
        int SmFlameTarget(bool anyFallback)
        {
            var w = NabelP1Wx;
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && !SmHasFlame(p.Id))
                {
                    n++;
                }
            }

            if (n == 0)
            {
                if (!anyFallback)
                {
                    return -1;
                }

                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Hp > 0 && !Players[i].Departed)
                    {
                        n++;
                    }
                }

                if (n == 0)
                {
                    return -1;
                }

                int r = (int)(NextRandom() % (uint)n);

                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Hp > 0 && !Players[i].Departed)
                    {
                        if (r == 0)
                        {
                            return Players[i].Id;
                        }

                        r--;
                    }
                }

                return -1;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && !SmHasFlame(p.Id))
                {
                    if (k == 0)
                    {
                        return p.Id;
                    }

                    k--;
                }
            }

            return -1;
        }

        bool SmHasFlame(int id)
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 2; k++)
            {
                int o = SmFl + k * 5;

                if (w[o] == id && TickIndex < w[o + 1] + MsTicksI(SmFlameDelayMs + 1350))
                {
                    return true;
                }
            }

            return false;
        }

        void SmFlameCreate(int target)
        {
            if (target < 0)
            {
                return;
            }

            var w = NabelP1Wx;
            int k = w[SmFl] < 0 || TickIndex >= w[SmFl + 1] + MsTicksI(SmFlameDelayMs + 1350) ? 0 : 1;
            int o = SmFl + k * 5;
            w[o] = target;
            w[o + 1] = TickIndex;
            w[o + 2] = w[o + 3] = int.MinValue;
            Emit("NabelSm1Flame", Boss.Position, k, target);
        }

        public bool NabelSm1FlameAt(int k, float tick, out Vector2 px, out float age)
        {
            var w = NabelP1Wx;
            int o = SmFl + k * 5;
            px = default;
            age = -1;

            if (w[o] < 0 || tick < w[o + 1])
            {
                return false;
            }

            age = (tick - w[o + 1]) / 60f;

            if (age > (SmFlameDelayMs + 1350) / 1000f)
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

        void UpdateSmFlames()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 2; k++)
            {
                int o = SmFl + k * 5;

                if (w[o] < 0)
                {
                    continue;
                }

                int age = TickIndex - w[o + 1];

                if (age == MsTicksI(SmFlameReleaseMs) || (age > MsTicksI(SmFlameReleaseMs) && w[o + 2] == int.MinValue))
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

                if (age < MsTicksI(SmFlameDelayMs))
                {
                    continue;
                }

                int fx = w[o + 2], fy = w[o + 3];

                if (age == MsTicksI(SmFlameDelayMs))
                {
                    for (int q = 0; q < 2; q++)
                    {
                        int po = SmPil + q * 5;

                        if (w[po + 4] != 0 && SmPxD(w[po], w[po + 1], fx, fy) <= 250)
                        {
                            SmPillarEnd(q);
                        }
                    } // f0: ice pillars within 250 -> End
                }

                for (int f = 1; f <= 5; f++)
                {
                    if (age == MsTicksI(SmFlameDelayMs + 150 * f))
                    {
                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (!SmAlive(p) || SmCircleD(p, fx, fy) > 250)
                            {
                                continue;
                            }

                            SmHit(p, SmFallBonus, NabelSm1Tag, false, 0);
                        } // burn status: hook
                    }
                }

                if (age == MsTicksI(SmFlameDelayMs + 150))
                {
                    SmBeadCreate(fx - 10 + 0, fy - 10 - 100);
                }

                if (age == MsTicksI(SmFlameDelayMs + 300))
                {
                    SmBeadCreate(fx - 10 - 180, fy + 10 + 70);
                }

                if (age == MsTicksI(SmFlameDelayMs + 450))
                {
                    SmBeadCreate(fx + 10 + 180, fy + 10 + 70);
                }

                if (age >= MsTicksI(SmFlameDelayMs + 1350))
                {
                    w[o] = -1;
                }
            }
        }

        static int SmPxD(float ax, float ay, float bx, float by)
        {
            float dx = ax - bx;
            double dy = Math.Truncate((ay - by) / .29);
            return (int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy));
        }

        // ---- eat bead 109128509 (type 1) ----
        void SmBeadCreate(float x, float y)
        {
            var w = NabelP1Wx;
            y = Math.Max(310, Math.Min(511, y));
            x = Math.Max(NabelP1MinX, Math.Min(NabelP1MaxX, x));
            int slot = -1;

            for (int k = 0; k < 8; k++)
            {
                if (w[SmBd + k * 4 + 2] < 0)
                {
                    slot = k;
                    break;
                }
            }

            if (slot < 0)
            {
                int old = 0;

                for (int k = 1; k < 8; k++)
                {
                    if (w[SmBd + k * 4 + 2] < w[SmBd + old * 4 + 2])
                    {
                        old = k;
                    }
                }

                slot = old;
            }

            int o = SmBd + slot * 4;
            w[o] = (int)Math.Round(x);
            w[o + 1] = (int)Math.Round(y);
            w[o + 2] = TickIndex;
            w[o + 3] = -1;
        }

        void UpdateSmBeads()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 8; k++)
            {
                int o = SmBd + k * 4;

                if (w[o + 2] < 0)
                {
                    continue;
                }

                int age = TickIndex - w[o + 2];

                if (w[o + 3] >= 0)
                {
                    if (TickIndex >= w[o + 3] + MsTicksI(750))
                    {
                        w[o + 2] = -1;
                    }

                    continue;
                }

                if (age >= MsTicksI(SmBeadStartMs + SmBeadLoopMs))
                {
                    w[o + 3] = TickIndex;
                    continue;
                } // CHECK TIME EX 5000 -> End
                if (age < MsTicksI(SmBeadStartMs) || (age - MsTicksI(SmBeadStartMs)) % 3 != 0)
                {
                    continue; // CHECK TIME 50 (60 Hz: every 3rd tick)
                }

                PlayerState best = null;
                int bd = int.MaxValue;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p))
                    {
                        continue;
                    }

                    int d = SmCircleD(p, w[o], w[o + 1]);

                    if (d <= 80 && d < bd)
                    {
                        bd = d;
                        best = p;
                    }
                }

                if (best == null)
                {
                    continue;
                }

                w[SmEat] = Math.Min(w[SmEat] + 1, SmEatMax);
                w[o + 3] = TickIndex;
                Emit("NabelSm1Eat", best.Position, w[SmEat], best.Id);
            }
        }

        public bool NabelSm1BeadAt(int k, float tick, out Vector2 px, out float age, out float eatenAge)
        {
            var w = NabelP1Wx;
            int o = SmBd + k * 4;
            px = default;
            age = eatenAge = -1;

            if (w[o + 2] < 0 || tick < w[o + 2])
            {
                return false;
            }

            px = new Vector2(w[o], w[o + 1]);
            age = (tick - w[o + 2]) / 60f;

            if (w[o + 3] >= 0)
            {
                eatenAge = (tick - w[o + 3]) / 60f;
            }

            return true;
        }

        // ---- bottom thorns 109120768 ----
        void SmBottomCreate(int k, float x, float y, int dir)
        {
            var w = NabelP1Wx;
            int o = SmBa + k * 3;
            w[o] = (int)Math.Round(x);
            w[o + 1] = (int)Math.Round(y);
            w[o + 2] = int.MaxValue;
            w[SmBaDir] = dir;
        }

        void SmBottomTrigger(int k)
        {
            var w = NabelP1Wx;
            int o = SmBa + k * 3;

            if (w[o + 2] == -1)
            {
                return;
            }

            w[o + 2] = TickIndex;
            Emit("NabelSm1Thorns", Map(w[o], w[o + 1]), k, -1);
        }

        void UpdateSmBottoms()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 5; k++)
            {
                int o = SmBa + k * 3;

                if (w[o + 2] < 0 || w[o + 2] == int.MaxValue)
                {
                    continue;
                }

                int age = TickIndex - w[o + 2];

                if (age == MsTicksI(150))
                {
                    float x0 = w[o], x1 = w[o] + 500 * w[SmBaDir];

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!SmAlive(p) || p.JumpHeight > 0)
                        {
                            continue;
                        }

                        float px = NabelArena.Px(p.Position.x), py = NabelArena.Py(p.Position.y);

                        if (px < Math.Min(x0, x1) || px > Math.Max(x0, x1) || Math.Abs(py - w[o + 1]) > 400)
                        {
                            continue;
                        }

                        SmHit(p, SmBottomBonus, NabelSm1Tag, false, 0);
                        SmSnow(p, 40);
                    }
                }

                if (age >= MsTicksI(2250))
                {
                    w[o + 2] = -1;
                }
            }
        }

        public bool NabelSm1ThornsAt(int k, float tick, out Vector2 px, out int dir, out float age)
        {
            var w = NabelP1Wx;
            int o = SmBa + k * 3;
            px = default;
            dir = w[SmBaDir];
            age = -1;

            if (w[o + 2] < 0 || w[o + 2] == int.MaxValue || tick < w[o + 2])
            {
                return false;
            }

            px = new Vector2(w[o], w[o + 1]);
            age = (tick - w[o + 2]) / 60f;
            return true;
        }

        // ---- long spears 109129273 (etc_73) ----
        void SmSpearWave(int v)
        {
            var w = NabelP1Wx;
            var row = (w[SmRand] == 0 ? SmSpearP1 : SmSpearP2)[v];

            if (v == 0)
            {
                w[SmSpHit] = w[SmSpHit + 1] = 0;
                w[SmSpX] = (int)Math.Round(BossPx - 210 * NabelBossFacing);
                w[SmSpDir] = NabelBossFacing;
            }

            for (int j = 0; j * 2 < row.Length; j++)
            {
                int o = SmSp + (v * 3 + j) * 3;
                w[o] = (int)Math.Round(BossPy + row[j * 2]);
                w[o + 1] = TickIndex;
                w[o + 2] = row[j * 2 + 1];
            }
        }

        // spear x at a tick (Ready: back 50 over 720 ms ACCEL; Shoot at 1020: +2000 at 6000 px/s ACCEL)
        public float NabelSm1SpearX(int s, float tick)
        {
            var w = NabelP1Wx;
            int o = SmSp + s * 3;
            float t = (tick - w[o + 1]) / 60f * 1000f, dir = w[SmSpDir], x = w[SmSpX];
            float u = Math.Min(1f, t / 720f);
            x -= 50 * (2 * u - u * u) * dir;

            if (t > SmSpearWaitMs)
            {
                float d = 2000f / 6000f * 1000f, v = Math.Min(1f, (t - SmSpearWaitMs) / d);
                x += 2000 * (2 * v - v * v) * dir;
            }

            return x;
        }

        public bool NabelSm1SpearAt(int s, float tick, out Vector2 px, out bool parry, out float age)
        {
            var w = NabelP1Wx;
            int o = SmSp + s * 3;
            px = default;
            parry = false;
            age = -1;

            if (w[o + 1] < 0 || tick < w[o + 1])
            {
                return false;
            }

            age = (tick - w[o + 1]) / 60f;

            if (age > (SmSpearWaitMs + 900) / 1000f)
            {
                return false;
            }

            px = new Vector2(NabelSm1SpearX(s, tick), w[o]);
            parry = w[o + 2] != 0;
            return true;
        }

        void UpdateSmSpears()
        {
            var w = NabelP1Wx;

            for (int s = 0; s < 9; s++)
            {
                int o = SmSp + s * 3;

                if (w[o + 1] < 0)
                {
                    continue;
                }

                int age = TickIndex - w[o + 1];

                if (age > MsTicksI(SmSpearWaitMs))
                {
                    float x0 = NabelSm1SpearX(s, TickIndex - 1) - 131 * w[SmSpDir], x1 = NabelSm1SpearX(s, TickIndex) + 130 * w[SmSpDir];

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];
                        int bit = s * 4 + p.Id;

                        if (!SmAlive(p) || p.Id < 0 || p.Id > 3)
                        {
                            continue;
                        }

                        int wi = SmSpHit + bit / 32;

                        if ((w[wi] & (1 << (bit % 32))) != 0)
                        {
                            continue;
                        }

                        float px = NabelArena.Px(p.Position.x), py = NabelArena.Py(p.Position.y);

                        if (px < Math.Min(x0, x1) || px > Math.Max(x0, x1) || Math.Abs(py - w[o]) > 40)
                        {
                            continue;
                        }

                        w[wi] |= 1 << (bit % 32);
                        SmHit(p, SmSpearBonus, NabelSm1SpearTag, true, w[o + 2] != 0 ? 2 : 0);
                        SmSnow(p, 10);
                    }
                }

                if (age >= MsTicksI(SmSpearWaitMs + 900))
                {
                    w[o + 1] = -1;
                }
            }
        }

        // ---- gravity lines (linemaker 109128484 -> maplineattack 109120799, etc_72) ----
        public bool NabelSm1LineAt(int line, float tick, out float x, out float age)
        {
            var w = NabelP1Wx;
            int m = line / 5, k = line % 5;
            x = 0;
            age = -1;
            int t = w[SmLn + m * 2 + 1];

            if (t < 0)
            {
                return false;
            }

            float born = t + MsTicksI(250 * k);

            if (tick < born)
            {
                return false;
            }

            age = (tick - born) / 60f;

            if (age > (1140 + 2328) / 1000f)
            {
                return false;
            }

            x = w[SmLn + m * 2] + (m == 0 ? 200 * k : -200 * k);
            return true;
        }

        void UpdateSmLines()
        {
            var w = NabelP1Wx;

            for (int line = 0; line < 10; line++)
            {
                float x, age;

                if (!NabelSm1LineAt(line, TickIndex, out x, out age))
                {
                    continue;
                }

                float ms = age * 1000f;

                if (ms < SmLineHitMs || ms > SmLineHitMs + SmLineHitLenMs)
                {
                    continue;
                }

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || p.Id < 0 || p.Id > 3)
                    {
                        continue;
                    }

                    int bit = line * 4 + p.Id, wi = SmLnHit + bit / 32;

                    if ((w[wi] & (1 << (bit % 32))) != 0)
                    {
                        continue;
                    }

                    if (Math.Abs(NabelArena.Px(p.Position.x) - x) > 22.5f)
                    {
                        continue;
                    }

                    w[wi] |= 1 << (bit % 32);
                    SmHit(p, SmLineBonus, NabelSm1Tag, true, 0);
                    SmSnow(p, 40);
                }
            }
        }

        // ---- rushes (etc_74, nabelpassive RushReady 1800 -> Rush 7000 px/s) ----
        static float SmMarkX(int uid) => uid >= 204 ? 1600f : -80f;

        static float SmMarkY(int uid)
        {
            int i = (uid - 200) % 4;
            return i == 0 ? 280f : i == 1 ? 350f : i == 2 ? 450f : 600f;
        }

        public bool NabelSm1RushAt(int k, float tick, out Vector2 a, out Vector2 b, out float age)
        {
            var w = NabelP1Wx;
            a = b = default;
            age = -1;

            if (w[SmAct] != SmE74)
            {
                return false;
            }

            float t0 = w[SmActTick] + MsTicksI(SmRushMs[k]);

            if (tick < t0)
            {
                return false;
            }

            age = (tick - t0) / 60f;

            if (age > (SmRushReadyMs + SmRushLifeMs) / 1000f)
            {
                return false;
            }

            var pr = w[SmPreset] == 0 ? SmRushPreset1 : SmRushPreset2;
            a = new Vector2(SmMarkX(pr[2 * k]), SmMarkY(pr[2 * k]));
            b = new Vector2(SmMarkX(pr[2 * k + 1]), SmMarkY(pr[2 * k + 1]));
            return true;
        }

        void UpdateSmRushes()
        {
            var w = NabelP1Wx;

            if (w[SmAct] != SmE74)
            {
                return;
            }

            for (int k = 0; k < 11; k++)
            {
                Vector2 a, b;
                float age;

                if (!NabelSm1RushAt(k, TickIndex, out a, out b, out age))
                {
                    continue;
                }

                float mv = age * 1000f - SmRushReadyMs;

                if (mv < 0)
                {
                    continue;
                }

                float len = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));

                if (len < 1)
                {
                    continue;
                }

                float s0 = Math.Min(len, Math.Max(0, (mv - 1000f / 60f) * 7f)), s1 = Math.Min(len, mv * 7f);

                if (s0 >= len)
                {
                    continue;
                }

                float ux = (b.x - a.x) / len, uy = (b.y - a.y) / len;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || p.Id < 0 || p.Id > 3)
                    {
                        continue;
                    }

                    int bit = k * 4 + p.Id, wi = SmRushHit + bit / 32;

                    if ((w[wi] & (1 << (bit % 32))) != 0)
                    {
                        continue;
                    }

                    float px = NabelArena.Px(p.Position.x) - a.x,
                        py = NabelArena.Py(p.Position.y) - a.y,
                        along = px * ux + py * uy,
                        across = Math.Abs(-px * uy + py * ux);

                    if (along < s0 - 40 || along > s1 + 40 || across > 50)
                    {
                        continue;
                    }

                    w[wi] |= 1 << (bit % 32);
                    SmHit(p, SmRushBonus, NabelSm1Tag, false, 0);
                }
            }
        }

        // ---- ice thorn ring maker 109120789 (etc_77) ----
        void UpdateSmRing()
        {
            var w = NabelP1Wx;

            if (w[SmRing] < 0)
            {
                return;
            }

            int age = TickIndex - w[SmRing];

            if (age >= MsTicksI(SmRingEndMs))
            {
                if (age >= MsTicksI(9600))
                {
                    w[SmRing] = -1;
                }

                return;
            }

            if (age == 0 || age % MsTicksI(SmRingCheckMs) != 0)
            {
                return;
            }

            int inner = SmRingInner[Math.Max(1, Math.Min(3, w[WxLv]))];

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p) || p.JumpHeight * ProtoSlashRules.HeightPx > 180)
                {
                    continue;
                }

                int d = SmCircleD(p, NabelP1MapCenterX, 430);

                if (d < inner / 2 || d > 1000)
                {
                    continue;
                }

                SmHit(p, SmRingBonus, NabelSm1Tag, true, 0);
            }
        }
        public int NabelSm1RingInner => SmRingInner[Math.Max(1, Math.Min(3, NabelP1Wx[WxLv]))];
    }
}
