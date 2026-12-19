#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 (user: 나벨 1페이즈 날씨 패턴 · HP 70 % / 30 % 전환): Nabel phase-1 weather system, source nabel_1phase
    //  (dumps: Research/nabel-p1-20261121/p1-core-dump.txt, p1-etc-dump.txt, p1-attack-dump.txt, p1-weather-objs-dump.txt).
    //
    // Weather pick -- etc_91 (incoming) frame 56 (6510 ms) TempWeather -> [SET CUSTOM ACTION] 5 = etc_5.act:
    //   UPDATE c:current_weather randomSelectExcept(0, 1, 2 EXCEPT c:current_weather, o:old_weather)
    //          o:old_weather getIf(o:old_weather < 0, c:current_weather, o:old_weather)
    //   frame 0: ToChangeWeather [SET GROUP ACTION] WEATHER_SELECT 0 (= CUSTOM 44, the group is "CUSTOM 44 CUSTOM 5").
    //   0 = rain (뇌우), 1 = snow (혹한), 2 = heat (작열). c:test_weather forces one (QA: PROJECT_DAWN_QA_NABEL_WEATHER, default OFF).
    // Weather change -- etc_44.act (Etc_44.ani 42 frames, 5120 ms; frame starts f5 310, f7 710, f10 1010, f21 2360, f24 2620,
    //   f34 3420, f40 4020 ms):
    //   f0  INIT_BASE o:field_swap_time, main / middle flags 0, middle index; INIT_<weather> main index; Flash; ChangeAI_Normal;
    //       ToCenter INTERPOLATION MOVE TARGET FRAME 0 2 -> (mapCenterX() 784, c:nabel_map_center_y 420, height 50) ACCEL.
    //   f5  Up FRAME 5 11 OFFSET z +20 UNIFORM; ready / body effects of the weather (client).
    //   f7  background object (client art); heat: heat area controller.  f10 rain: water floor maker.
    //   f21 active effect (client).  f24 INOUT RADIAL BLUR 500 ms (client); rain: rain object.
    //   f34 SetWeather_<w> ([ADD PATTERN UI] Weather "%d" c:current_lv, icon MonsterFace 2530 rain / 2532 snow / 2531 heat);
    //       snow: CreateIceArea (snowareamaskarea 109128502) + wind + NABEL SNOWMAN APPENDAGE; heat: Heat_Start;
    //       ReturnCenter FRAME 34 36 -> height o:const_nabel_height REVERSE ACCEL.
    //   f40 Check_70_On: [SET TRIGGER ENABLE EX] PROC INDEX 2 ON (= LvUp_Hp70).
    // Level -- proc.act LvUp_Hp70 / LvUp_Hp30 (both start OFF):
    //   [HP] <= 70 % and not [IS NEUTRALIZE RECOVERY STATE] and o:is_main_pattern_playing == 0 and c:current_lv >= 1
    //     -> LVTo2 (c:current_lv 2); if the current weather's controller exists: ChangeRainLv / ChangeSnowLv / ChangeHeatLv and
    //        Hp70TriggerOff (70 OFF, 30 ON, remove HP indicator Lv2).
    //   [HP] <= 30 % ... c:current_lv >= 2 -> LVTo3, change level, Hp30TriggerOff (both OFF, remove indicator Lv3).
    //   Indicator: [HP PATTERN INDICATOR] Lv2 70 % / Lv3 30 % on the HP gauge from the start.
    // Snow level (the one weather whose level effect is built this round):
    //   snowareamaskarea base: teleport to (784, 420), create snowareacontroller, custom 0 = Start (IecBottomMask start 2000/1000/1000;
    //   frame 2 = 3000 ms -> custom 1 Lv1). Lv1 / Lv2 / Lv3 (one 2060 ms looping frame each): [CHECK TIME EX] 400 -> every ENEMY
    //   NOT [IS IN SIMPLE WARNING CIRCLE AREA] POS PARENT 0 PARENT 12 DIAMETER 1350 / 1080 / 860 with ZPOS <= 0 -> APPEND HIT AT
    //   DAMAGER POS = attack info "snow" (attackinfo/atk.atk: [damage bonus new] 50, bleeding 100 % 3000 ms, reaction none,
    //   [custom damage] [nabel snow] 25). Circle metric (NOTES): trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) <= D / 2 is inside.
    //   Transitions Lv1To2 (custom 2), Lv2To3 (4), Lv1To3 (6): 2000/1000/1000, frame 2 (3000 ms) -> Lv2 (3) / Lv3 (5) / Lv3 (5); no hits.
    //   snowareacontroller ChangeLevel: frame 0, mask in {Start, Lv1} and c:current_lv >= 3 -> Lv1To3 and stop; frame 1 (100 ms),
    //   mask not in {Lv1To3, Lv0To1..3}: lv 2 -> Lv1To2, lv 3 -> Lv2To3.
    //
    // Not built (asked the user, report Research/NABEL-P1-WEATHER-ICE-PORTAL-20261121.md): rain and heat level effects (water floors +
    //  thunder, heat areas), the bleeding status and the [nabel snow] snowman gauge (NABEL SNOWMAN APPENDAGE HP 100), wind, the weather
    //  main patterns (WATER_MAIN_1/2, SNOW_MAIN_1/2, HEAT_PATTERN_1/2), middle patterns 10 / 12 / 16, the attack_1 think action
    //  (normals keep the user's tempo), NextWeather after a main.
    // Reading (not engine-checked): [IS NEUTRALIZE RECOVERY STATE] = the boss's neutralize (Boss.StaggerTime > 0).
    public partial class RaidSimulation
    {
        public const int NabelWeatherRain = 0, NabelWeatherSnow = 1, NabelWeatherHeat = 2;
        // NabelP1Wx slots (one checkpointed array; deep-copied in Clone()):
        public const int WxWeather = 0,
            WxOld = 1,
            WxLv = 2,
            WxStart = 3,
            WxArmed = 4,
            WxFromX = 5,
            WxFromY = 6,
            WxSnow = 7,
            WxSnowTick = 8,
            WxCtrlTick = 9,
            WxSnowNext = 10,
            WxPending = 11,
         // attack_1 scheduler + heat walls (RaidSimulation.NabelWeatherAi.cs)
         WxBusy = 12,
            WxThink = 13,
            WxOldNormal = 14,
            WxOldMid = 15,
            WxMidDone = 16,
            WxMainDone = 17,
            WxMainCount = 18,
            WxThunder = 19,
            WxUnbuilt = 20,
            WxMainIdx = 21,
            WxMidIdx = 22,
            WxMainPlaying = 23,
         WxHeatTick = 24,
            WxHeatFrom = 25,
            WxHeatTo = 26,
            WxHeatMove = 27,
            WxHeatAct = 28,
            WxHeatActTick = 29,
            WxHeatNextL = 30,
            WxHeatNextR = 31,
            WxHeatCtrl = 32,
            WxThinks = 33,
            WxLen = W2L + W2LLen; // round 13: 581..636 전류 폭우 / 637..684 내려치는 빛 (RaidSimulation.NabelWaterMain.cs); 34..96: rain tiles / thunders / ice zombies (RaidSimulation.NabelWeatherRain.cs); 97..240: SNOW_MAIN_1 (RaidSimulation.NabelSnowMain1.cs); 241..320: SNOW_MAIN_2 (RaidSimulation.NabelSnowMain2.cs); 321..470: HEAT_PATTERN_2 작열 1 (RaidSimulation.NabelHeatMain1.cs)
        public const int WxArm70 = 1, WxArm30 = 2, WxDone34 = 4, WxDone40 = 8, WxDone10 = 16, WxDone21 = 32; // armed proc triggers; done-flags of the etc_44 frame events
        public const int SnowStart = 0, SnowLv1 = 1, SnowLv1To2 = 2, SnowLv2 = 3, SnowLv2To3 = 4, SnowLv3 = 5, SnowLv1To3 = 6;
        public int[] NabelP1Wx = NewP1Wx();

        // WxPending -2 = off: the system arms only when the fight really enters phase 1 (PlaceNabelPhase1), so fixtures that set
        //  NabelStage / NabelBossPhase by hand keep their old behaviour; -1 = armed, start tick not computed yet.
        public static int[] NewP1Wx()
        {
            var a = new int[WxLen];
            int[] head =
            {
                -1,
                -1,
                1,
                -1,
                0,
                0,
                0,
                -1,
                0,
                -1,
                0,
                -2,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                -1000000,
                0,
                0,
                0,
                0,
                -1,
                550,
                550,
                -1,
                0,
                0,
                0,
                0,
                0,
                0,
                -1,
                0,
                0,
                -1,
                -1
            };
            Array.Copy(head, a, head.Length);

            for (int t = 0; t < 2; t++)
            {
                a[WxThunder0 + t * 4] = -1;
            }

            for (int i = 0; i < 15; i++)
            {
                a[WxTileE0 + i] = -1;
            }

            for (int k = 0; k < 4; k++)
            {
                a[WxZomb0 + k * 5 + 2] = -1;
            }

            InitSm1Slots(a);
            InitSm2Slots(a);
            InitH1Slots(a);
            InitH2Slots(a);
            InitW1Slots(a);
            InitW2Slots(a);
            InitW1RSlots(a);
            InitW2LSlots(a);
            return a;
        }
        public static readonly int[] Etc44FrameMs =
        {
            0,
            60,
            120,
            150,
            190,
            310,
            610,
            710,
            810,
            910,
            1010,
            1110,
            1210,
            1310,
            1410,
            1510,
            1610,
            1710,
            1810,
            1910,
            2010,
            2360,
            2460,
            2540,
            2620,
            2700,
            2780,
            2860,
            2940,
            3020,
            3100,
            3180,
            3260,
            3340,
            3420,
            3520,
            3620,
            3720,
            3820,
            3920,
            4020
        };
        public const int Etc44TotalMs = 5120, Etc91WeatherMs = 6510, SnowMaskStepMs = 3000, SnowCheckMs = 400, SnowCtrlFrame1Ms = 100;
        public const float NabelP1MapCenterX = 784f, NabelP1SnowCenterDy = 12f, NabelP1SnowBonus = 50f;
        public static readonly int[] NabelP1SnowDiameter = { 0, 1350, 1080, 860 }; // by level
        public const string NabelP1SnowTag = "NabelP1Snow";
        public int NabelP1Weather => NabelP1Wx[WxWeather];
        public int NabelP1Lv => NabelP1Wx[WxLv];
        public bool NabelP1WeatherChanging => NabelP1Wx[WxStart] >= 0 && TickIndex < NabelP1Wx[WxStart] + MsTicksI(Etc44TotalMs);

        public static int MsTicksI(int ms) => (int)Math.Round(ms * 60 / 1000.0);
        public static int NabelP1QaWeather = ReadNabelQaWeather();

        static int ReadNabelQaWeather()
        {
            try
            {
                var v = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_NABEL_WEATHER");
                return int.TryParse(v?.Trim(), out int n) && n >= 0 && n <= 2 ? n : -1;
            }
            catch
            {
                return -1;
            }
        }
        public int NabelP1ForceWeather = -1; // tests (c:test_weather); not checkpointed: tests set it before the fight
                                             // Seconds since the weather change began (the etc_44 clock), -1 when none runs.
        public float NabelP1WeatherAge(float tick) => NabelP1Wx[WxStart] < 0 ? -1 : (tick - NabelP1Wx[WxStart]) * FixedStep;

        public void ResetNabelP1Weather()
        {
            NabelP1Wx = NewP1Wx();
            NabelP1Wx[WxPending] = -1;
        }

        // Every phase-1 combat tick (from UpdateNabelP1Spears).
        void UpdateNabelP1Weather()
        {
            var w = NabelP1Wx;

            if (w[WxPending] == -2)
            {
                return;
            }

            _patternRemaining = Mathf.Max(_patternRemaining, 1f);
            PendingPattern = -1; // 2026-11-21 user: phase 1 runs the source attack_1 scheduler, not the tempo pipeline
            if (w[WxWeather] < 0 && w[WxStart] < 0)
            {
                if (w[WxPending] < 0)
                {
                    // etc_91 frame 56: 2380 ms (etc_90) + 6510 ms after the incoming began; fixtures without the incoming change at once
                    int inStart = NabelTransitionUntil - NabelP1IncomingLockTicks;
                    w[WxPending] = NabelP1IncomingAge(TickIndex) >= 0 ? inStart + MsTicksI(2380 + Etc91WeatherMs) : TickIndex;
                }

                if (TickIndex >= w[WxPending])
                {
                    BeginNabelP1WeatherChange();
                }
            }

            if (w[WxStart] >= 0)
            {
                UpdateNabelP1WeatherChange();
            }

            UpdateNabelP1Level();
            UpdateNabelP1Snow();
            UpdateNabelP1Heat();
            UpdateNabelP1Rain();
            UpdateNabelP1Zombies();
            UpdateNabelSm1(); // round 4: 혹한의 회랑 (RaidSimulation.NabelSnowMain1.cs)
            UpdateNabelSm2(); // round 6: 서리 태풍 (RaidSimulation.NabelSnowMain2.cs)
            UpdateNabelH1();  // round 10: 작열 1 (RaidSimulation.NabelHeatMain1.cs)
            UpdateNabelH2();  // round 11: 작열 2 (RaidSimulation.NabelHeatMain2.cs)
            UpdateNabelW1();  // round 13: 전류 폭우 (RaidSimulation.NabelWaterMain.cs)
            UpdateNabelW2();  // round 13: 내려치는 빛
            UpdateNabelP1Ai();
        }

        // etc_5: the pick, then etc_44.
        void BeginNabelP1WeatherChange()
        {
            var w = NabelP1Wx;
            int force = NabelP1ForceWeather >= 0 ? NabelP1ForceWeather : NabelP1QaWeather;

            if (force >= 0)
            {
                w[WxWeather] = force;
            }
            else
            {
                int cur = w[WxWeather], old = w[WxOld], n = 0;

                for (int k = 0; k < 3; k++)
                {
                    if (k != cur && k != old)
                    {
                        n++;
                    }
                }

                int pick = (int)(NextRandom() % (uint)Math.Max(1, n));

                for (int k = 0; k < 3; k++)
                {
                    if (k != cur && k != old)
                    {
                        if (pick == 0)
                        {
                            w[WxWeather] = k;
                            break;
                        }

                        pick--;
                    }
                }

                if (w[WxOld] < 0)
                {
                    w[WxOld] = w[WxWeather]; // getIf(o:old_weather < 0, c:current_weather, ...): the UPDATE list runs in order
                }
            }

            NabelP1EraseWeatherObjects(); // etc_5 frame 0: EraseRain / EraseSnow / EraseHeat (patternchangeeraser) for the old weather
            NabelP1InitScheduler();        // etc_44 frame 0: INIT_BASE + INIT_<weather>
            w[WxArmed] &= ~(WxDone34 | WxDone40 | WxDone10 | WxDone21);
            w[WxStart] = TickIndex;
            w[WxPending] = -1;
            w[WxFromX] = (int)Math.Round(BossPx);
            w[WxFromY] = (int)Math.Round(BossPy);
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            _patternRemaining = Mathf.Max(
                _patternRemaining,
                Etc44TotalMs / 1000f + .2f); // the boss is busy with etc_44 ([UNINTERRUPTIBLE])
            PlayNabelP1Body(P1BodyEtc + 44); // round 6: etc_44 body
            Boss.PatternName = "만들어진 신 나벨 · 날씨 변화 (" + NabelWeatherName(w[WxWeather]) + ")";
            Emit("NabelP1Weather", Boss.Position, w[WxWeather], -1);
        }

        public static string NabelWeatherName(int weather) => weather == NabelWeatherRain
            ? "뇌우"
            : weather == NabelWeatherSnow ? "혹한" : weather == NabelWeatherHeat ? "작열" : "";

        void UpdateNabelP1WeatherChange()
        {
            var w = NabelP1Wx;
            int ms = (int)Math.Round((TickIndex - w[WxStart]) * FixedStep * 1000f);

            if (ms <= Etc44TotalMs + 20)
            {
                // ToCenter f0-2 ACCEL (engine: 2u - u^2), Up f5-11 z + 20 UNIFORM, ReturnCenter f34-36 to height 50 REVERSE ACCEL (u^2)
                float x = NabelP1MapCenterX, y = NabelP1CenterY, z = NabelP1BossHeight;
                int e0 = Etc44FrameMs[3];

                if (ms < e0)
                {
                    float u = ms / (float)e0, k = 2 * u - u * u;
                    x = w[WxFromX] + (NabelP1MapCenterX - w[WxFromX]) * k;
                    y = w[WxFromY] + (NabelP1CenterY - w[WxFromY]) * k;
                }

                int u0 = Etc44FrameMs[5], u1 = Etc44FrameMs[12], r0 = Etc44FrameMs[34], r1 = Etc44FrameMs[37];

                if (ms >= u0)
                {
                    z = NabelP1BossHeight + 20f * Math.Min(1f, (ms - u0) / (float)(u1 - u0));
                }

                if (ms >= r0)
                {
                    float u = Math.Min(1f, (ms - r0) / (float)(r1 - r0));
                    z = NabelP1BossHeight + 20f + (NabelP1BossHeight - (NabelP1BossHeight + 20f)) * u * u;
                }

                Boss.Position = Map(x, y);
                NabelBossZ = z;
            }

            // f34: the weather's level objects (snow: the ice area mask starts its Start action)
            int f34 = w[WxStart] + MsTicksI(Etc44FrameMs[34]);

            if (TickIndex >= f34 && (w[WxArmed] & WxDone34) == 0)
            {
                w[WxArmed] |= WxDone34;
                Boss.PatternName = "만들어진 신 나벨 · " + NabelWeatherName(w[WxWeather]) + " " + w[WxLv] + "단계";

                if (w[WxWeather] == NabelWeatherSnow)
                {
                    w[WxSnow] = SnowStart;
                    w[WxSnowTick] = TickIndex;
                    w[WxCtrlTick] = -1;
                }

                if (w[WxWeather] == NabelWeatherHeat)
                {
                    NabelP1HeatStart(); // Heat_Start: heatareanormalcontroller custom 0 (Start.act)
                }

                Emit("NabelP1WeatherSet", Boss.Position, w[WxWeather], -1);
            }

            if (TickIndex >= w[WxStart] + MsTicksI(Etc44FrameMs[10]) && (w[WxArmed] & WxDone10) == 0)
            {
                w[WxArmed] |= WxDone10;

                if (w[WxWeather] == NabelWeatherRain)
                {
                    w[WxRainOn] = 1;
                }
            } // Rain_CreatePanel
            if (TickIndex >= w[WxStart] + MsTicksI(Etc44FrameMs[21]) && (w[WxArmed] & WxDone21) == 0)
            {
                w[WxArmed] |= WxDone21;

                if (w[WxWeather] == NabelWeatherRain && w[WxRainOn] != 0)
                {
                    NabelP1RainPick();
                }
            } // PickPanel
            if (TickIndex >= w[WxStart] + MsTicksI(Etc44FrameMs[40]) && (w[WxArmed] & WxDone40) == 0)
            {
                w[WxArmed] |= WxDone40 | WxArm70; // Check_70_On
            }
        }

        // proc.act LvUp_Hp70 / LvUp_Hp30
        void UpdateNabelP1Level()
        {
            var w = NabelP1Wx;

            if (Boss.MaxHp <= 0 || Boss.Hp <= 0 || Boss.StaggerTime > 0)
            {
                return; // reading: neutralize = the "recovery state"
            }

            bool mainPlaying = w[WxMainPlaying] != 0; // o:is_main_pattern_playing (set by START_MAIN_PATTERN, cleared by the next attack_1)
            if ((w[WxArmed] & WxArm70) != 0 && Boss.Hp <= RaidHp.PercentOf(Boss.MaxHp, 70) && !mainPlaying && w[WxLv] >= 1)
            {
                w[WxLv] = 2;

                if (NabelP1WeatherController())
                {
                    w[WxArmed] = (w[WxArmed] & ~WxArm70) | WxArm30;
                    NabelP1ChangeLevel();
                }
            }

            if ((w[WxArmed] & WxArm30) != 0 && Boss.Hp <= RaidHp.PercentOf(Boss.MaxHp, 30) && !mainPlaying && w[WxLv] >= 2)
            {
                w[WxLv] = 3;

                if (NabelP1WeatherController())
                {
                    w[WxArmed] &= ~(WxArm70 | WxArm30);
                    NabelP1ChangeLevel();
                }
            }
        }

        // [WHICH PASSIVE] [IS INDEX] the current weather's controller: rain waterfloormaker (etc_44 f10), snow snowareacontroller
        //  (made by the ice area at f34), heat heatareanormalcontroller (f7).
        bool NabelP1WeatherController()
        {
            var w = NabelP1Wx;

            if (w[WxStart] < 0)
            {
                return false;
            }

            int at = TickIndex - w[WxStart];
            return w[WxWeather] == NabelWeatherRain
                ? at >= MsTicksI(Etc44FrameMs[10])
                : w[WxWeather] == NabelWeatherSnow ? w[WxSnow] >= 0 : w[WxWeather] == NabelWeatherHeat && at >= MsTicksI(Etc44FrameMs[7]);
        }

        void NabelP1ChangeLevel()
        {
            var w = NabelP1Wx;
            Boss.PatternName = "만들어진 신 나벨 · " + NabelWeatherName(w[WxWeather]) + " " + w[WxLv] + "단계";
            Emit("NabelP1Level", Boss.Position, w[WxLv], -1);

            if (w[WxWeather] == NabelWeatherHeat)
            {
                NabelP1HeatLevel();
                return;
            } // heatareanormalcontroller ChangeLevel -> Custom_02 / 03 -> walls Move_Normal_2Lv / 3Lv
            if (w[WxWeather] == NabelWeatherRain)
            {
                if (w[WxRainOn] != 0)
                {
                    NabelP1RainPick();
                }

                return;
            } // ChangeRainLv -> waterfloormaker Pick (new level's pattern)
            if (w[WxWeather] != NabelWeatherSnow)
            {
                return;
            }

            // snowareacontroller ChangeLevel frame 0
            if ((w[WxSnow] == SnowStart || w[WxSnow] == SnowLv1) && w[WxLv] >= 3)
            {
                SetSnowMask(SnowLv1To3);
                w[WxCtrlTick] = -1;
                return;
            }

            w[WxCtrlTick] = TickIndex + MsTicksI(SnowCtrlFrame1Ms);
        }

        void SetSnowMask(int state)
        {
            var w = NabelP1Wx;
            w[WxSnow] = state;
            w[WxSnowTick] = TickIndex;
            w[WxSnowNext] = TickIndex + MsTicksI(SnowCheckMs);
            Emit("NabelP1SnowArea", Map(NabelP1MapCenterX, NabelP1CenterY), state, -1);
        }

        void UpdateNabelP1Snow()
        {
            var w = NabelP1Wx;

            if (w[WxSnow] < 0)
            {
                return;
            }

            if (w[WxCtrlTick] >= 0 && TickIndex >= w[WxCtrlTick])
            {
                w[WxCtrlTick] = -1;

                if (w[WxSnow] != SnowLv1To3)
                {
                    if (w[WxLv] == 2)
                    {
                        SetSnowMask(SnowLv1To2);
                    }
                    else if (w[WxLv] == 3)
                    {
                        SetSnowMask(SnowLv2To3);
                    }
                }
            }

            int age = TickIndex - w[WxSnowTick];

            if (w[WxSnow] == SnowStart && age >= MsTicksI(SnowMaskStepMs))
            {
                SetSnowMask(SnowLv1);
                return;
            }

            if (w[WxSnow] == SnowLv1To2 && age >= MsTicksI(SnowMaskStepMs))
            {
                SetSnowMask(SnowLv2);
                return;
            }

            if ((w[WxSnow] == SnowLv2To3 || w[WxSnow] == SnowLv1To3) && age >= MsTicksI(SnowMaskStepMs))
            {
                SetSnowMask(SnowLv3);
                return;
            }

            int lv = w[WxSnow] == SnowLv1 ? 1 : w[WxSnow] == SnowLv2 ? 2 : w[WxSnow] == SnowLv3 ? 3 : 0;

            if (lv == 0 || TickIndex < w[WxSnowNext])
            {
                return;
            }

            w[WxSnowNext] += MsTicksI(SnowCheckMs); // CHECK TIME EX: base += interval
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.Disconnected || p.RoomId != BossRoom || p.JumpHeight > 0)
                {
                    continue;
                }

                if (NabelP1InSnowCircle(p.Position, lv))
                {
                    continue;
                }

                float end = 0;
                var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(NabelP1SnowBonus), NabelP1SnowTag);
                z.TargetId = p.Id;
                AddEnemy(z, 0, ref end);
                Emit(NabelP1SnowTag, p.Position, lv, p.Id);
                NabelP1SnowHitPlayer(p); // [custom damage] [nabel snow] 25 -> ice zombie gauge (RaidSimulation.NabelWeatherRain.cs); bleed would hook here
            }
        }

        // [IS IN SIMPLE WARNING CIRCLE AREA] POS PARENT 0 PARENT 12 around the mask (784, 420): trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) <= D / 2
        public static bool NabelP1InSnowCircle(Vector2 at, int lv)
        {
            float dx = NabelArena.Px(at.x) - NabelP1MapCenterX, dy = NabelArena.Py(at.y) - (NabelP1CenterY + NabelP1SnowCenterDy);
            double ty = Math.Truncate(dy / .29);
            int d = (int)Math.Truncate(Math.Sqrt(dx * dx + ty * ty));
            return d <= NabelP1SnowDiameter[Math.Max(1, Math.Min(3, lv))] / 2;
        }
    }
}
