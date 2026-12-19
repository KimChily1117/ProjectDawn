#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 2 (user: "원본 스케줄러로 전환", "비·작열 단계 효과 먼저"). Source: Research/nabel-p1-20261121/p1-attack-dump.txt,
    //  p1-etc-dump.txt, p1-weather-objs-dump.txt. Replaces the user tempo (calm 10 s / 30 s gap) in Nabel phase 1 only.
    //
    // Scheduler -- etc_44 frame 0 [CHANGE AI EX] ALL 2 AI/Action_Normal.lua: every [think term] 300 ms while the boss stands,
    //  getrandomIsPercent(50) -> ATTACK 1 (attack_1.act MainPatternCheck, frame 0, CLEAR_MAIN_PATTERN_PLAYING first):
    //   main executed && middle executed                                   -> NextWeather (CUSTOM 5 = etc_5 -> etc_44)
    //   middle not executed && field_swap_time + 8000 <= now               -> START_MIDDLE_PATTERN, ATTACK middle index
    //   main not executed && middle executed && swap + 15000 <= now && main count < 2 -> START_MAIN_PATTERN (count+1, playing), ATTACK main index
    //   rain && const_rain_thunder_make_term 12000 + rain_thunder_timer <= now -> GiveThunder ATTACK 0 (attack_0 sets the timer at frame 0)
    //   else SELECT_NORMAL_PATTERN randomSelectExcept(14, 14, 18, 27, 28, 28, 36, 36 EXCEPT old) -> that ATTACK.
    //  etc_44 INIT_BASE: field_swap_time = now, both flags 0, middle = randomSelectExcept(10, 12, 16 EXCEPT old middle);
    //  INIT_RAIN main rs(20, 26); INIT_SNOW old main == 19 ? 4 : rs(4, 7); INIT_HEAT old main == 4 ? 11 : rs(11, 19).
    //  Action lengths (ANI): attack_28 = 1800 + 1800 + 2880 ms (frame 15 rewinds twice), attack_36 = 4840 ms.
    //  Built attacks: 28 (spears), 36 (grid). Any other pick is NOT built: it is counted (WxUnbuilt, event NabelP1Unbuilt) and its
    //   flags are set as the source's attack_1 would (so the order middle -> main -> next weather still advances); the boss stays idle
    //   and thinks again 300 ms later. A skipped ATTACK 0 still sets rain_thunder_timer (attack_0 frame 0 UPDATE).
    //  Reading: thinking pauses during the neutralize (Boss.StaggerTime > 0) and while an action runs.
    //
    // Heat level -- heatareanormalcontroller (etc_44 f7 at map centre) Heat_Start at f34 = Start.act (30 x 100 ms):
    //   f0 CreateLeft heatarea at (784 - 550, map y 0) angle 180, f1 CreateRight at (784 + 550, 0) angle 0; ARG movetime 4000,
    //   dest_x_1..3 = 784 -+ 550 / 450 / 350 (o:lv_n_left / right); f30 (3000 ms) Custom_01 -> both walls Move_Normal_1Lv.
    //   heatarea Start.act (FireAreaStart_30.ani; frame 20 at 1070 ms -> Loop), Loop / Move_Normal_nLv: [CHECK TIME EX] o:attackrect
    //   200 -> every enemy whose damage box meets [CHECK RECT INTERSECTION TO DAMAGEBOX] RECT 1000 x 2000 at o:angle (from the wall
    //   outward, engine rule ProtoSlashRules.ScreenRectHits) -> APPEND HIT "heat" (atk.atk: [damage bonus new] 50, burn 100 % 5000 ms,
    //   reaction none). Move_Normal_nLv: INTERPOLATION MOVE TARGET TIME 4000 to dest_x_n UNIFORM, then Loop at 4100 ms.
    //   ChangeHeatLv (proc) -> ChangeLevel: lv 2 -> Custom_02 (walls Move_Normal_2Lv), lv 3 -> Custom_03 (Move_Normal_3Lv).
    //   Data quirk kept: Start.act frame 30 always sends Move_Normal_1Lv, so a level change before it is undone (walls back to 550).
    //   Not built: burn / burst status, the [NOT HAVE FOLLOWING OBJECT] 109128498 exception (an object of the heat main pattern).
    public partial class RaidSimulation
    {
        public const int P1ThinkMs = 300, P1MidAfterMs = 8000, P1MainAfterMs = 15000, P1ThunderTermMs = 12000, P1Attack28Ms = 6480, P1Attack36Ms = 4840;
        public static readonly int[] P1NormalPool = { 14, 14, 18, 27, 28, 28, 36, 36 }, P1MidPool = { 10, 12, 16 };
        public const string NabelP1HeatTag = "NabelP1Heat";
        public const int HeatStartToLoopMs = 1070,
            HeatRightDelayMs = 100,
            HeatFirstMoveMs = 3000,
            HeatMoveMs = 4000,
            HeatCheckMs = 200,
            HeatRectLen = 1000,
            HeatRectWid = 2000;
        public static readonly int[] HeatOffsetByLv = { 550, 550, 450, 350 };
        public const float NabelP1HeatBonus = 50f;

        // ---- scheduler ----
        void NabelP1InitScheduler()
        {
            var w = NabelP1Wx;
            w[WxMidDone] = w[WxMainDone] = 0;
            w[WxMidIdx] = PickExcept(P1MidPool, w[WxOldMid]);
            w[WxOldMid] = w[WxMidIdx];
            int old = w[WxMainIdx];
            w[WxMainIdx] = w[WxWeather] == NabelWeatherRain
                ? (NextRandom() % 2 == 0 ? 20 : 26)
                : w[WxWeather] == NabelWeatherSnow
                    ? (old == 19 ? 4 : (NextRandom() % 2 == 0 ? 4 : 7))
                    : (old == 4 ? 11 : (NextRandom() % 2 == 0 ? 11 : 19));
            int force = NabelP1ForceMain >= 0
                ? NabelP1ForceMain
                : NabelP1QaMain; // tests / QA (PROJECT_DAWN_QA_NABEL_P1_MAIN): the main index of the matching weather
            if (force >= 0
                && (w[WxWeather] == NabelWeatherSnow
                    ? force == 4 || force == 7
                    : w[WxWeather] == NabelWeatherHeat ? force == 11 || force == 19 : force == 20 || force == 26))
            {
                w[WxMainIdx] = force;
            }

            w[WxBusy] = 0;
            w[WxThink] = 0;
        }

        int PickExcept(int[] pool, int except)
        {
            int n = 0;

            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != except)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return pool[0];
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != except)
                {
                    if (k == 0)
                    {
                        return pool[i];
                    }

                    k--;
                }
            }

            return pool[0];
        }

        void UpdateNabelP1Ai()
        {
            var w = NabelP1Wx;

            if (w[WxStart] < 0
                || NabelP1WeatherChanging
                || Boss.Hp <= 0
                || Boss.StaggerTime > 0
                || TickIndex < w[WxBusy]
                || TickIndex < w[WxThink])
            {
                return;
            }

            w[WxThink] = TickIndex + MsTicksI(P1ThinkMs);
            w[WxThinks]++;

            if (NextRandom() % 100 >= 50)
            {
                return; // Action_Normal.lua getrandomIsPercent(50)
            }

            NabelP1Decide();
        }

        // attack_1.act MainPatternCheck
        void NabelP1Decide()
        {
            var w = NabelP1Wx;
            w[WxMainPlaying] = 0;
            int now = TickIndex, swap = w[WxStart];

            if (w[WxMainDone] == 1 && w[WxMidDone] == 1)
            {
                Emit("NabelP1NextWeather", Boss.Position, w[WxWeather], -1);
                BeginNabelP1WeatherChange();
                return;
            }

            if (w[WxMidDone] == 0 && now >= swap + MsTicksI(P1MidAfterMs))
            {
                w[WxMidDone] = 1;
                StartNabelP1Attack(w[WxMidIdx]);
                return;
            }

            if (w[WxMainDone] == 0 && w[WxMidDone] == 1 && now >= swap + MsTicksI(P1MainAfterMs) && w[WxMainCount] < 2)
            {
                w[WxMainDone] = 1;
                w[WxMainCount]++;
                w[WxMainPlaying] = 1;
                StartNabelP1Attack(w[WxMainIdx]);
                return;
            }

            if (w[WxWeather] == NabelWeatherRain && now >= w[WxThunder] + MsTicksI(P1ThunderTermMs))
            {
                w[WxThunder] = now;
                StartNabelP1Attack(0);
                return;
            }

            int pick = PickExcept(P1NormalPool, w[WxOldNormal]);
            w[WxOldNormal] = pick;
            StartNabelP1Attack(pick);
        }

        void StartNabelP1Attack(int attack)
        {
            var w = NabelP1Wx;

            if (attack == 28)
            {
                BeginNabelP1Spears();
                w[WxBusy] = TickIndex + MsTicksI(P1Attack28Ms);
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            }

            if (attack == 36)
            {
                BeginNabelP1Grid();
                w[WxBusy] = TickIndex + MsTicksI(P1Attack36Ms);
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            }

            if (attack == 4 && w[WxWeather] == NabelWeatherSnow && !NabelSm1Running)
            {
                BeginNabelSm1();
                w[WxBusy] = int.MaxValue;
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            } // round 4: SNOW_MAIN_1 (ends in EndNabelSm1)
            if (attack == 7 && w[WxWeather] == NabelWeatherSnow && !NabelSm2Running)
            {
                BeginNabelSm2();
                w[WxBusy] = int.MaxValue;
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            } // round 6: SNOW_MAIN_2 (ends in EndNabelSm2)
            if (attack == 11 && w[WxWeather] == NabelWeatherHeat && !NabelH1Running)
            {
                BeginNabelH1();
                w[WxBusy] = int.MaxValue;
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            } // round 10: 작열 1 = HEAT_PATTERN_2 (ends in EndNabelH1)
            if (attack == 19 && w[WxWeather] == NabelWeatherHeat && !NabelH2Running)
            {
                BeginNabelH2();
                w[WxBusy] = int.MaxValue;
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            } // round 11: 작열 2 = HEAT_PATTERN_1 (ends in EndNabelH2)
            if (attack == 20 && w[WxWeather] == NabelWeatherRain && !NabelW1Running)
            {
                BeginNabelW1();
                w[WxBusy] = int.MaxValue;
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            } // round 13: 전류 폭우 = WATER_MAIN_1 (ends in EndNabelW1)
            if (attack == 26 && w[WxWeather] == NabelWeatherRain && !NabelW2Running)
            {
                BeginNabelW2();
                w[WxBusy] = int.MaxValue;
                Emit("NabelP1Attack", Boss.Position, attack, -1);
                return;
            } // round 13: 내려치는 빛 = WATER_MAIN_2 (ends in EndNabelW2)
            if (attack == 0 && w[WxRainOn] != 0)
            {
                BeginNabelP1Thunder();
                w[WxBusy] = TickIndex + MsTicksI(Attack0Ms);
                return;
            } // round 3: GiveThunder
            w[WxUnbuilt]++;
            Emit("NabelP1Unbuilt", Boss.Position, attack, -1);
        }

        // etc_5 frame 0: patternchangeeraser for the old weather's objects
        void NabelP1EraseWeatherObjects()
        {
            var w = NabelP1Wx;
            w[WxSnow] = -1;
            w[WxCtrlTick] = -1;
            w[WxHeatTick] = -1;
            w[WxHeatMove] = -1;
            w[WxHeatCtrl] = 0;
            NabelP1RainErase();

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var t = Zones[i].Tag;

                if (t == NabelP1SnowTag || t == NabelP1HeatTag || t == NabelP1RainTag || t == NabelP1ThunderTag)
                {
                    Zones.RemoveAt(i);
                }
            }
        }

        // ---- heat walls ----
        void NabelP1HeatStart()
        {
            var w = NabelP1Wx;
            w[WxHeatTick] = TickIndex;
            w[WxHeatFrom] = w[WxHeatTo] = HeatOffsetByLv[1];
            w[WxHeatMove] = -1;
            w[WxHeatAct] = 0;
            w[WxHeatActTick] = TickIndex;
            w[WxHeatCtrl] = 0;
            w[WxHeatNextL] = w[WxHeatNextR] = int.MaxValue;
            Emit("NabelP1HeatArea", Map(NabelP1MapCenterX, NabelP1CenterY), 0, -1);
        }

        // current wall offset from the centre (px)
        public float NabelP1HeatOffset(float tick)
        {
            var w = NabelP1Wx;

            if (w[WxHeatTick] < 0)
            {
                return 0;
            }

            if (w[WxHeatMove] < 0 || tick >= w[WxHeatMove] + MsTicksI(HeatMoveMs))
            {
                return w[WxHeatTo];
            }

            float u = Math.Max(0f, (tick - w[WxHeatMove]) / MsTicksI(HeatMoveMs));
            return w[WxHeatFrom] + (w[WxHeatTo] - w[WxHeatFrom]) * u;
        }

        void NabelP1HeatMoveTo(int offset)
        {
            var w = NabelP1Wx;
            w[WxHeatFrom] = (int)Math.Round(NabelP1HeatOffset(TickIndex));
            w[WxHeatTo] = offset;
            w[WxHeatMove] = TickIndex;
            w[WxHeatAct] = 2;
            w[WxHeatActTick] = TickIndex;
            w[WxHeatNextL] = w[WxHeatNextR] = TickIndex + MsTicksI(HeatCheckMs); // a new action: CHECK TIME EX from now
            Emit("NabelP1HeatMove", Map(NabelP1MapCenterX, NabelP1CenterY), offset, -1);
        }

        void NabelP1HeatLevel()
        {
            var w = NabelP1Wx;

            if (w[WxHeatTick] < 0)
            {
                return;
            }

            NabelP1HeatMoveTo(HeatOffsetByLv[Math.Max(1, Math.Min(3, w[WxLv]))]);
        }

        void UpdateNabelP1Heat()
        {
            var w = NabelP1Wx;

            if (w[WxHeatTick] < 0)
            {
                return;
            }

            int age = TickIndex - w[WxHeatTick];

            // Start -> Loop (left at 1070 ms, right 100 ms later); the loop's CHECK TIME EX starts with the action
            if (w[WxHeatAct] == 0)
            {
                if (age == MsTicksI(HeatStartToLoopMs))
                {
                    w[WxHeatNextL] = TickIndex + MsTicksI(HeatCheckMs);
                }

                if (age == MsTicksI(HeatRightDelayMs + HeatStartToLoopMs))
                {
                    w[WxHeatNextR] = TickIndex + MsTicksI(HeatCheckMs);
                }
            }

            if (w[WxHeatCtrl] == 0 && age >= MsTicksI(HeatFirstMoveMs))
            {
                w[WxHeatCtrl] = 1;
                NabelP1HeatMoveTo(HeatOffsetByLv[1]);
            } // Start.act f30 -> Custom_01 -> Move_Normal_1Lv
            if (w[WxHeatAct] == 2 && TickIndex >= w[WxHeatMove] + MsTicksI(HeatMoveMs + 100))
            {
                w[WxHeatAct] = 1;
                w[WxHeatActTick] = TickIndex;
                w[WxHeatNextL] = w[WxHeatNextR] = TickIndex + MsTicksI(HeatCheckMs);
            } // ToLoopAction
            bool l = TickIndex >= w[WxHeatNextL], r = TickIndex >= w[WxHeatNextR];

            if (!l && !r)
            {
                return;
            }

            if (l)
            {
                w[WxHeatNextL] += MsTicksI(HeatCheckMs);
            }

            if (r)
            {
                w[WxHeatNextR] += MsTicksI(HeatCheckMs);
            }

            float off = NabelP1HeatOffset(TickIndex);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.Disconnected || p.RoomId != BossRoom)
                {
                    continue;
                }

                if (l && NabelP1HeatTouches(p, NabelP1MapCenterX - off, 180) || r && NabelP1HeatTouches(p, NabelP1MapCenterX + off, 0))
                {
                    float end = 0;
                    var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(NabelP1HeatBonus), NabelP1HeatTag);
                    z.TargetId = p.Id;
                    AddEnemy(z, 0, ref end);
                    Emit(NabelP1HeatTag, p.Position, 0, p.Id);
                }
            }
        }
        RaidDamageBoxes.Box[] p1HeatBoxes;

        bool NabelP1HeatTouches(PlayerState p, float wallX, double angle)
        {
            float qx = NabelArena.Px(p.Position.x), qy = NabelArena.Py(p.Position.y), pz = p.JumpHeight * ProtoSlashRules.HeightPx;

            if (p1HeatBoxes == null)
            {
                p1HeatBoxes = new RaidDamageBoxes.Box[8];
            }

            int n = PlayerDamageBoxes(p, p1HeatBoxes);

            for (int k = 0; k < n; k++)
            {
                var b = p1HeatBoxes[k];

                if (ProtoSlashRules.ScreenRectHits(
                    wallX,
                    0,
                    angle,
                    1,
                    HeatRectLen,
                    HeatRectWid,
                    qx + b.X + b.W * .5f,
                    qy - pz - b.Z - b.H * .5f,
                    b.W * .5f,
                    b.H * .5f))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
