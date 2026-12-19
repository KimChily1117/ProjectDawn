#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 11 (user order: 작열 2 -> 작열 1 leftovers -> 전류 폭우 / 내려치는 빛 -> 2페이즈 얼음 모드). Nabel phase-1 heat main "작열 2"
    //  = data group HEAT_PATTERN_1 (attack_19 -> etc_29 x2 -> etc_30 -> etc_34 [-> etc_37] -> etc_32 -> etc_33 -> etc_8 -> etc_62).
    //  Spec: Research/nabel-p1-20261121/SPEC-HEAT-2.md (final, round 11); dumps p1-attack-dump.txt (attack_19), p1-etc-dump.txt (etc_8 / 29 / 30 /
    //  32 / 33 / 34 / 35 / 37 / 62), p1-heat2-dump.txt (doughnutmaker, heatpatternrecover, stackcountdisplay, attackobjectmaker, punchwave,
    //  projectile), p1-heat2-dump2.txt (bottomexp, doughnutexp, patternchangeeraser), p1-heat2-dump3.txt (linemaker actions), p1-heat2-atk.txt
    //  (boss Default.atk + attackobject atk.atk), p1-heat1-dump.txt (heatareacustomcontroller, bluebarrier, postarget), p1-weather-objs-dump.txt
    //  (heatarea Move_Normal_1Lv / Move_2 / Rotate / Loop), p1-icewind-dump(2).txt (nabelpassive FireRushReady / FireRush / PunchWave, maplineattack).
    //  Frame starts: Tools/Research/ani_starts.py (arrays below).
    //  Entry: attack_1 picks main ATTACK 19 in heat (INIT_HEAT old main == 4 ? 11 : rs(11, 19)).
    //  attack_19 (6480): f0 Move FRAME 0 4 to (784, 420, 100) ACCEL, 8 postargets (x -80 / 1600, y 200 / 350 / 500 / 700, uid 200..207) + the centre
    //   postarget (784, 390), weather walls End; f6 (980) controller Custom_00: top / bottom heatarea at (784, 420 -/+ 500) angle 90 / 270
    //   (Start 1070 -> Loop), its f19 (+1900) Custom_01 -> Move_Normal_1Lv to (784, 390 -/+ 120) in 3000 ms UNIFORM (+100 -> Loop); boss DirRight
    //   + TeleportLeft; f7 (1480) bluebarrier stack 3 on every player; f15 / f16 (2880 / 3000) attackobjectmaker MakeLine at (784, boss y + 140 /
    //   - 90) scale 0.7 (purple bottomexps); f17..20 (3800..4120) Rush +2000 ACCEL. End -> etc_29.
    //  etc_29 (twice; o:etc_29_repeat_count is never reset in the data): f0 temp_y = target y, boss to (100 | 1400, temp_y) + projectile LineExp
    //   lines (bottomexp 0.65 every 200 px, 100 ms apart, index 6 skipped) at temp_y - 20 / + 60; f5 / f6 step back; f7 (1500) linemaker
    //   VerticalLine_2 at boss + 1500 (7 maplineattack lines 200 px apart, 250 ms apart); f9 (6200) punchwave (big, 1200 x 300); f12 (6860) next.
    //  etc_30 (leaves at f22 = 3320): f4 teleport to centre postarget (-40, z 130), f16 walls Move_2, f22 controller RotateScreen -> walls Rotate
    //   (radius 145 around the centre postarget, +1.1 deg every 50 ms while c:is_rotate_wall).
    //  etc_34 (10010): f4..f7 four nabelpassive PunchWave (dest (1100, 290) / (300, 510) / (1100, 360, violet) / (300, 480); order by random(2))
    //   -> punch 0.7 at frame 17 (2700); f9 (8100) teleport to the centre postarget -300 at z 1000 + VIOLET circle 800 (830 ms); f10 drop; f11 (8930)
    //   circle 800 hit (Etc_34_heat 200) = the parrying checker frame. >= 1 success -> heatpatternrecover on each parrier (stack + 1 or a new
    //   barrier with stack 1) + etc_37 (short groggy 4180, rotation stops f1..f11) -> etc_32. End -> etc_32.
    //  etc_32 (3280): f14 (1400) doughnutmaker at the boss (200 ms frames: f10 / f20 / f30 / f40 ring hits). etc_33: 7000 ms, then the maker is
    //   destroyed (its f40 never comes) -> etc_8.
    //  etc_8: f2 off screen; f4..f11 FireRushReady (1800, red box 3000 x 100) from postarget preset[2k] to preset[2k + 1] -> FireRush 7000 px/s
    //   (Rush_heat 150); f13 (11235) -> etc_62.
    //  etc_62 (9610): f0 walls End, SuccessNotice if any bluebarrier else FailNotice; f34 (4370) expeffectmaker MassDomeExp (frames 3..29 x 80 ms on
    //   players WITHOUT a barrier, Mass 300); f40 (8610) patternchangeeraser heat (walls / barriers / postargets gone) and NO_INCREASE_DAMAGE_GROGGY
    //   when a barrier still existed; otherwise the pattern ends at 9610.
    //  Barrier (109128498, stack 3 / max 3): Start 180 -> Loop; a monster hit (not parried) when damage_time + 1500 < now -> Damage (frame 4 = 240:
    //   stack - 1, damage_time = now -> End if <= 0 else Loop); End 840 then gone. Walls in Move_Normal_1Lv / Move_2 skip barrier holders
    //   ([NOT HAVE FOLLOWING OBJECT]); Loop / Rotate hit everyone (their hits then cost a stack).
    //  PROJECT INTERPRETATION (프로젝트 해석, marked): (a) TeleportLeft [MOVE ME] moves the boss (the behaviour owner) to map x -100, the centre
    //   postarget's y + 10 (the violet box and the +2000 rush run along it); (b) getRotatePosX / Y = (cx + r cos a, cy - r sin a) (angle 90 = up,
    //   as the rect angle); (c) "MOVABLE POS ONLY" = bottomexps outside the arena x range are not made; (d) rush lanes hit within 50 px of the lane
    //   at the moving head (as 혹한의 회랑 (d)); (e) [ATTACK CIRCLE] -210 -58 -50 408 107 397 = the floor ellipse of that box at the object scale;
    //   (f) etc_34 f10 Drop = INTERPOLATION MOVE TARGET to the centre postarget (round 12: engine-confirmed dest = target + OFFSET);
    //   (g, round 12 replaced) the teleport TARGET -300 = the centre postarget x - 300 (TELEPORT x sign = the postarget's facing, right), then the
    //   drop lands on the postarget: hit circle (PARENT) and violet warning coincide; (h) the boss's target
    //   for etc_29 temp_y = a random living player; (i) a parried etc_34 hit = one checker success.
    //  미확인 (asked): attack_19's body rush box has no attack info (mob: "Attack_19.act" with an empty tag) -> contact only, no damage; the barrier's
    //   AddDefense: round 12 applies it through the ORIGINAL defence rate (H2DefenseTakenMul below); FireRush HitAction 109128506 ARG 4 (not dumped);
    //   burn status; etc_62 Success / Fail notice lines are not in the video yet (not drawn).
    public partial class RaidSimulation
    {
        public const int H2 = 471;
        public const int H2Act = H2 + 0,
            H2ActTick = H2 + 1,
            H2Runs = H2 + 2,
            H2Result = H2 + 3,
            H2E29Count = H2 + 4,
            H2Preset = H2 + 5,
            H2RandE34 = H2 + 6,
            H2Rotate = H2 + 7,
            H2RotNext = H2 + 8,
         H2Hidden = H2 + 9,
            H2Success = H2 + 10,
            H2Parried = H2 + 11,
            H2Bmv = H2 + 12 /* fromX fromY fromZ toX toY toZ t0 t1 curve */,
         H2Wall = H2 + 21 /* 2 x (state, tick, angle100, x, y, fromX, fromY, nextHit) */,
            H2Bar = H2 + 37 /* 4 x (state, tick, stack, damageTick) */,
         H2Ln = H2 + 53 /* linemaker x, facing, tick */,
            H2LnHit = H2 + 56,
            H2Ml = H2 + 57 /* 2 x (x, y, tick) */,
            H2MlHit = H2 + 63 /* 3 */,
         H2Le = H2 + 66 /* 2 x (x, y, dir, tick) */,
            H2LeHit = H2 + 74 /* 3 */,
            H2Bp = H2 + 77 /* x, y, dir, tick, hit */,
            H2Sp = H2 + 82 /* 4 x (tick, which, hit) */,
         H2Dn = H2 + 94 /* x, y, tick */,
            H2RushHit = H2 + 97 /* 2 */,
            H2DropMask = H2 + 99,
            H2Mass = H2 + 100,
            H2TargetY = H2 + 101,
            H2Unbuilt = H2 + 102,
            H2RushT0 = H2 + 103,
         H2BodyHit = H2 + 104,
            H2DefAdd = H2 + 105 /* 4: last AddDefense tick per seat (round 12) */,
            H2Len = 110; // bit masks: 31 bits per int (H2Bit)
        public const int H2WallN = 2, H2WallW = 8, H2BarW = 4;
        public const int H2ActA19 = 1019, H2E29 = 29, H2E30 = 30, H2E34 = 34, H2E37 = 37, H2E32 = 32, H2E33 = 33, H2E8 = 8, H2E62 = 62;
        public const int H2WallStart = 1, H2WallLoop = 2, H2WallMove = 3, H2WallMove2 = 4, H2WallRotate = 5, H2WallEnd = 6;
        public const int H2BarStart = 1, H2BarLoop = 2, H2BarDamage = 3, H2BarEnd = 4;
        public const int H2A19Ms = 6480,
            H2E29Ms = 6860,
            H2E30Ms = 3320,
            H2E34Ms = 10010,
            H2E37Ms = 4180,
            H2E32Ms = 3280,
            H2E33Ms = 7000,
            H2E8Ms = 11235,
            H2E62Ms = 9610,
         H2CtrlMs = 980,
            H2CtrlMoveMs = 1900,
            H2WallMoveMs = 3000,
            H2BarStartMs = 180,
            H2BarHitMs = 240,
            H2BarLockMs = 1500,
            H2BarEndMs = 840,
            H2BarStack = 3,
            H2BarMax = 3,
         H2RotR = 145,
            H2RotStepMs = 50,
            H2RotStep100 = 110,
            H2CenterY = 390,
            H2BexpStartMs = 300,
            H2BexpLoopMs = 1200,
            H2LineHitMs = 2148,
            H2LineHitLenMs = 330,
         H2RushReadyMs = 1800,
            H2RushLifeMs = 2000,
            H2RushSpeed = 7000,
            H2PunchMs = 2700,
            H2DnHitMs = 2000,
            H2GroggyMs = 15000;
        public const float H2HeatBonus = 50f,
            H2BexpBonus = 140f,
            H2LineBonus = 200f,
            H2BigPunchBonus = 400f,
            H2SmallPunchBonus = 200f,
            H2DropBonus = 200f,
            H2DonutBonus = 220f,
         H2RushBonus = 150f,
            H2MassBonus = 300f;
        public const string NabelH2WallTag = "NabelH2Wall", NabelH2Tag = "NabelH2", NabelH2DropTag = "NabelH2Drop", NabelH2MassTag = "NabelH2Mass";
        static readonly int[] FE29 = { 0, 120, 240, 360, 480, 600, 1100, 1500, 1700, 6200, 6280, 6360, 6860 },
         FE30 =
         {
             0,
             80,
             160,
             240,
             320,
             520,
             640,
             760,
             880,
             1000,
             1120,
             1240,
             1360,
             1480,
             1600,
             2200,
             2320,
             2440,
             2560,
             2680,
             3080,
             3200,
             3320
         },
         FE8 = { 0, 420, 435, 935, 1435, 2635, 3835, 5035, 6235, 6335, 7535, 7635, 9735, 11235 },
         FE34 = { 0, 120, 240, 540, 600, 1800, 3000, 4200, 7700, 8100, 8850, 8930, 9010 },
         FE62 =
         {
             0,
             40,
             80,
             120,
             160,
             200,
             280,
             360,
             440,
             1440,
             1520,
             1600,
             1680,
             1760,
             1840,
             1920,
             2000,
             2080,
             2160,
             2240,
             2360,
             2480,
             2600,
             2720,
             2840,
             2960,
             3080,
             3200,
             3320,
             3440,
             3560,
             3680,
             3800,
             3920,
             4370,
             4490,
             4610,
             6610,
             7110,
             8110,
             8610
         },
         FE37 = { 0, 100, 1100, 3100, 3220, 3340, 3460, 3580, 3700, 3820, 3940, 4060 };
        static readonly int[] H2RushPreset1 = { 203, 204, 205, 201, 200, 207, 206, 201, 203, 204, 206, 200, 204, 201, 203, 206 },
         H2RushPreset2 = { 202, 206, 204, 201, 200, 207, 205, 202, 201, 205, 207, 203, 207, 200, 203, 204 };
        static readonly int[] H2SpDest =
        {
            1100,
            290,
            0,
            300,
            510,
            0,
            1100,
            360,
            1,
            300,
            480,
            0
        }; // etc_34 Create / Create_1 / Create_2 / Create_3: dest x, y, is_parrying
        static readonly int[] H2DnOuter =
        {
            350,
            650,
            950,
            1200,
            1600
        },
            H2DnInner = { 0, 350, 650, 950, 1200 }; // doughnutmaker o:outer_n_dia / o:inner_n_dia
        // PROJECT RULE: the presenter uses the same diameters and clock as the hit test.
        public static int H2WarningDiameter(int band) => H2DnOuter[band];
        public static int H2WarningPeriodMs => H2DnHitMs;
        public static readonly int[][] H2DnRings =
        {
            new[] { 0, 4, 2 },
            new[] { 1, 3 },
            new[] { 0, 1, 2 },
            new[] { 2, 3, 4 }
        }; // hits at f10 / f20 / f30 / f40
        public bool NabelH2Running => NabelP1Wx.Length > H2Act && NabelP1Wx[H2Act] >= 0;

        public static void InitH2Slots(int[] a)
        {
            a[H2Act] = -1;
            a[H2Bmv + 7] = -1;
            a[H2Mass] = -1;
            a[H2Ln + 2] = -1;
            a[H2Ml + 2] = a[H2Ml + 5] = -1;
            a[H2Le + 3] = a[H2Le + 7] = -1;
            a[H2Bp + 3] = -1;
            a[H2Dn + 2] = -1;
            a[H2RushT0] = -1;

            for (int k = 0; k < 4; k++)
            {
                a[H2Sp + k * 3] = -1;
            }

            for (int s = 0; s < 4; s++)
            {
                a[H2DefAdd + s] = -1000000;
            }
        }

        int H2T(int ms) => NabelP1Wx[H2ActTick] + MsTicksI(ms);

        bool H2At(int ms) => TickIndex == H2T(ms);

        public int H2ActMs(float tick) => (int)Math.Round((tick - NabelP1Wx[H2ActTick]) * 1000f / 60f);

        int H2Ms(int fromTick) => (int)Math.Round((TickIndex - fromTick) * 1000f / 60f);

        bool H2Bit(int slot, int bit) => (NabelP1Wx[slot + bit / 31] & (1 << (bit % 31))) != 0;

        void H2SetBit(int slot, int bit)
        {
            NabelP1Wx[slot + bit / 31] |= 1 << (bit % 31);
        }

        // ---- 12-player interfere (user decision 2026-12-06: every party has its own barriers) ----
        //  barrier / AddDefense / hit-mask records of a seat (slot): 0..3 in NabelP1Wx exactly as before, 4..11 (a roster only) in Interfere.
        bool H2Seat(int seat) => seat >= 0 && (seat < 4 || InterfereRoster && seat < InterfereRules.MaxSeats && seat < Players.Count);
        int H2SeatCount => InterfereRoster ? Math.Min(Players.Count, InterfereRules.MaxSeats) : 4;

        int[] H2BarArr(int seat, out int o)
        {
            if (seat < 4)
            {
                o = H2Bar + seat * H2BarW;
                return NabelP1Wx;
            }

            o = InterfereRules.H2Bar + (seat - 4) * H2BarW;
            return Interfere;
        }

        int[] H2DefArr(int seat, out int o)
        {
            if (seat < 4)
            {
                o = H2DefAdd + seat;
                return NabelP1Wx;
            }

            o = InterfereRules.H2Def + seat - 4;
            return Interfere;
        }

        int H2GuestMask(int maskSlot, out int n)
        {
            if (maskSlot == H2MlHit)
            {
                n = 6;
                return InterfereRules.H2Mask;
            }

            if (maskSlot == H2LeHit)
            {
                n = 5;
                return InterfereRules.H2Mask + 6;
            }

            if (maskSlot == H2LnHit)
            {
                n = 2;
                return InterfereRules.H2Mask + 11;
            }

            n = 3;
            return InterfereRules.H2Mask + 13;
        }

        // "already hit" of object obj for a player: seats 0..3 bit obj x 4 + seat in the original mask, slots 4..11 bit obj x 8 + slot - 4
        bool H2Was(int maskSlot, int obj, int id)
        {
            if (id < 4)
            {
                return H2Bit(maskSlot, obj * 4 + id);
            }

            int n, g = H2GuestMask(maskSlot, out n), bit = obj * 8 + id - 4;
            return (Interfere[g + bit / 31] & (1 << (bit % 31))) != 0;
        }

        void H2Mark(int maskSlot, int obj, int id)
        {
            if (id < 4)
            {
                H2SetBit(maskSlot, obj * 4 + id);
                return;
            }

            int n, g = H2GuestMask(maskSlot, out n), bit = obj * 8 + id - 4;
            Interfere[g + bit / 31] |= 1 << (bit % 31);
        }

        void H2ClearGuest(int maskSlot)
        {
            if (!InterfereRoster)
            {
                return;
            }

            int n, g = H2GuestMask(maskSlot, out n);

            for (int i = 0; i < n; i++)
            {
                Interfere[g + i] = 0;
            }
        }

        bool H2HitSeat(PlayerState p) => p.Id >= 0
            && (p.Id <= 3 || InterfereRoster && p.Id < InterfereRules.MaxSeats); // the old Id <= 3 limit, guests with a roster
        public static float H2MarkX(int uid) => uid >= 204 ? 1600f : -80f;

        public static float H2MarkY(int uid)
        {
            int i = (uid - 200) % 4;
            return i == 0 ? 200f : i == 1 ? 350f : i == 2 ? 500f : 700f;
        }

        // ---- entry / exit ----
        void BeginNabelH2()
        {
            var w = NabelP1Wx;
            w[H2Runs]++;
            w[H2Result] = 0;
            w[H2Success] = 0;
            w[H2Hidden] = 0;
            w[H2Rotate] = 1;
            w[H2Mass] = -1;
            w[H2Parried] = 0;

            for (int k = 0; k < H2WallN; k++)
            {
                w[H2Wall + k * H2WallW] = 0;
            }

            for (int s = 0; s < 4; s++)
            {
                w[H2Bar + s * H2BarW] = 0;
            }

            if (InterfereRoster)
            {
                for (int s = 4; s < InterfereRules.MaxSeats; s++)
                {
                    int bo;
                    H2BarArr(s, out bo);
                    Interfere[bo] = 0;
                    int dd;
                    H2DefArr(s, out dd);
                    Interfere[dd] = -1000000;
                }
            }

            w[H2Ln + 2] = -1;
            w[H2Ml + 2] = w[H2Ml + 5] = -1;
            w[H2Le + 3] = w[H2Le + 7] = -1;
            w[H2Bp + 3] = -1;
            w[H2Dn + 2] = -1;
            w[H2RushT0] = -1;

            for (int k = 0; k < 4; k++)
            {
                w[H2Sp + k * 3] = -1;
            }

            Boss.PatternName = "만들어진 신 나벨 · 작열";
            Emit("NabelH2Start", Boss.Position, w[H2Runs], -1);
            H2Set(H2ActA19);
            StepH2A19(); // the scheduler runs after UpdateNabelH2 in the tick: frame 0 now
        }

        void H2Set(int act)
        {
            var w = NabelP1Wx;
            w[H2Act] = act;
            w[H2ActTick] = TickIndex;
            w[H2Bmv + 7] = -1;
            PlayNabelP1Body(act == H2ActA19 ? P1BodyAttack + 19 : P1BodyEtc + act);
            Emit("NabelH2Act", Boss.Position, act, -1);
        }

        void EndNabelH2(int result)
        {
            var w = NabelP1Wx;
            w[H2Result] = result;
            w[H2Act] = -1;
            w[H2Hidden] = 0;
            w[H2Bmv + 7] = -1;
            w[WxBusy] = TickIndex;
            Emit("NabelH2End", Boss.Position, result, -1);
        }

        void H2Skip(int tail)
        {
            var w = NabelP1Wx;
            w[WxUnbuilt]++;
            w[H2Unbuilt]++;
            Emit("NabelH2Unbuilt", Boss.Position, tail, -1);
        }

        // ---- boss motion (as 작열 1) ----
        void H2Move(int t0, int t1, float x, float y, float z, int curve)
        {
            var w = NabelP1Wx;
            w[H2Bmv] = (int)Math.Round(BossPx);
            w[H2Bmv + 1] = (int)Math.Round(BossPy);
            w[H2Bmv + 2] = (int)Math.Round(NabelBossZ);
            w[H2Bmv + 3] = (int)Math.Round(x);
            w[H2Bmv + 4] = (int)Math.Round(y);
            w[H2Bmv + 5] = (int)Math.Round(z);
            w[H2Bmv + 6] = H2T(t0);
            w[H2Bmv + 7] = Math.Max(H2T(t0), H2T(t1));
            w[H2Bmv + 8] = curve;
        }

        void H2MoveBy(int t0, int t1, float dx, float dz, int curve) => H2Move(
            t0,
            t1,
            BossPx + dx * NabelBossFacing,
            BossPy,
            NabelBossZ + dz,
            curve);

        void H2Teleport(float x, float y, float z)
        {
            NabelP1Wx[H2Bmv + 7] = -1;
            Boss.Position = NabelP1Clamp(Map(x, y));
            NabelBossZ = z;
        }

        void UpdateH2Move()
        {
            var w = NabelP1Wx;

            if (w[H2Bmv + 7] < 0 || TickIndex < w[H2Bmv + 6])
            {
                return;
            }

            float u = w[H2Bmv + 7] <= w[H2Bmv + 6] ? 1f : Math.Min(1f, (TickIndex - w[H2Bmv + 6]) / (float)(w[H2Bmv + 7] - w[H2Bmv + 6]));
            float k = H1Ease(w[H2Bmv + 8], u);
            Boss.Position = NabelP1Clamp(Map(w[H2Bmv] + (w[H2Bmv + 3] - w[H2Bmv]) * k, w[H2Bmv + 1] + (w[H2Bmv + 4] - w[H2Bmv + 1]) * k));
            NabelBossZ = w[H2Bmv + 2] + (w[H2Bmv + 5] - w[H2Bmv + 2]) * k;

            if (u >= 1)
            {
                w[H2Bmv + 7] = -1;
            }
        }

        // ---- per tick (from UpdateNabelP1Weather) ----
        void UpdateNabelH2()
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen)
            {
                return;
            }

            if (w[H2Act] >= 0)
            {
                for (int guard = 0; guard < 4; guard++)
                {
                    int a = w[H2Act], t = w[H2ActTick];
                    H2Step();

                    if (w[H2Act] < 0 || w[H2Act] == a && w[H2ActTick] == t)
                    {
                        break;
                    }
                } // a new action's frame 0 runs in the same tick
                if (w[H2Act] >= 0)
                {
                    UpdateH2Move();
                }
            }

            UpdateH2Walls();
            UpdateH2Barriers();
            UpdateH2Bexps();
            UpdateH2Lines();
            UpdateH2Punches();
            UpdateH2Donut();
            UpdateH2Rushes();
            UpdateH2Mass();
        }

        void H2Step()
        {
            int act = NabelP1Wx[H2Act];

            if (act == H2ActA19)
            {
                StepH2A19();
            }
            else if (act == H2E29)
            {
                StepH2E29();
            }
            else if (act == H2E30)
            {
                StepH2E30();
            }
            else if (act == H2E34)
            {
                StepH2E34();
            }
            else if (act == H2E37)
            {
                StepH2E37();
            }
            else if (act == H2E32)
            {
                StepH2E32();
            }
            else if (act == H2E33)
            {
                StepH2E33();
            }
            else if (act == H2E8)
            {
                StepH2E8();
            }
            else if (act == H2E62)
            {
                StepH2E62();
            }
        }

        void StepH2A19()
        {
            var w = NabelP1Wx;

            if (H2At(0))
            {
                H2Move(0, 360, NabelP1MapCenterX, NabelP1CenterY, 100, 1); // Move FRAME 0 4 ACCEL
                if (w[WxHeatTick] >= 0)
                {
                    w[WxHeatTick] = -1;
                    w[WxHeatMove] = -1;
                    Emit("NabelH2HeatAreaEnd", Boss.Position, 0, -1);
                }
            } // HitAreaEnd
            if (H2At(860))
            {
                w[H2Hidden] = 1; // f5 Hide (name)
            }

            if (H2At(H2CtrlMs))
            {
                H2WallCreate(0);
                H2WallCreate(1); // controller Custom_00 f0 CreateTop / f1 CreateBottom (frame 1 = +100: below)
                NabelBossFacing = 1;
                H2Teleport(-100, H2CenterY + 10, 0);
            } // DirRight + TeleportLeft (프로젝트 해석 a)
            if (H2At(H2CtrlMs + H2CtrlMoveMs))
            {
                for (int k = 0; k < H2WallN; k++)
                {
                    int o = H2Wall + k * H2WallW;

                    if (w[o] > 0 && w[o] != H2WallEnd)
                    {
                        H2WallState(k, H2WallMove);
                    }
                } // Custom_01 -> Move_Normal_1Lv
            }

            if (H2At(1480))
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (SmAlive(p) && H2Seat(p.Id))
                    {
                        H2BarCreate(p.Id, H2BarStack);
                    }
                } // f7 CreateBarrier_0..3
            }

            if (H2At(2760))
            {
                Emit("NabelH2Violet", Boss.Position, 0, -1);               // f14 Violet BOX 2000 x 120 (1000 / 200)
            }

            if (H2At(2880))
            {
                H2MakeLine(0, NabelP1MapCenterX, BossPy + 140);             // f15 C1
            }

            if (H2At(3000))
            {
                H2MakeLine(1, NabelP1MapCenterX, BossPy - 90);              // f16 C2
            }

            if (H2At(3800))
            {
                H2MoveBy(3800, 4120, 2000, 0, 1);
                w[H2BodyHit] = 0;
                H2Skip(19);
            } // f17 Rush OFFSET 2000 ACCEL (body box: no attack info = 미확인)
            if (H2At(4240))
            {
                w[H2Hidden] = 0;
            }

            if (H2At(H2A19Ms))
            {
                H2Set(H2E29);                                          // NextAction HEAT_PATTERN_1 1
            }
        }

        void StepH2E29()
        {
            var w = NabelP1Wx;

            if (H2At(0))
            {
                w[H2E29Count]++; // ADD_REPEAT_COUNT (never reset: data)
                var t = H2RandomPlayer();
                w[H2TargetY] = (int)Math.Round(t != null ? NabelArena.Py(t.Position.y) : BossPy); // temp_y t:getY() (프로젝트 해석 h)
                bool goLeft = BossPx > NabelP1MapCenterX;
                NabelBossFacing = goLeft ? -1 : 1;
                H2Move(0, 480, goLeft ? 100 : 1400, w[H2TargetY], NabelBossZ, 1); // MOVE_L / MOVE_R FRAME 0 4
                int o = H2Le;
                w[o] = goLeft ? 1550 : 0;
                w[o + 1] = w[H2TargetY] - 20;
                w[o + 2] = goLeft ? -1 : 1;
                w[o + 3] = TickIndex;
                w[o + 4] = w[o];
                w[o + 5] = w[H2TargetY] + 60;
                w[o + 6] = w[o + 2];
                w[o + 7] = TickIndex;
                w[H2LeHit] = w[H2LeHit + 1] = w[H2LeHit + 2] = 0;
                H2ClearGuest(H2LeHit);
                Emit("NabelH2LineExp", Map(w[o], w[o + 1]), w[o + 2], -1);
            }

            if (H2At(FE29[5]))
            {
                NabelBossFacing = -NabelBossFacing;
                H2MoveBy(FE29[5], FE29[6], -80, 0, 0);
            } // Wait REVERSE + OFFSET -80 UNIFORM
            if (H2At(FE29[6]))
            {
                H2MoveBy(FE29[6], FE29[7], -10, 0, 0);                    // Wait2
            }

            if (H2At(FE29[7]))
            {
                w[H2Ln] = (int)Math.Round(BossPx + 1500 * NabelBossFacing);
                w[H2Ln + 1] = NabelBossFacing;
                w[H2Ln + 2] = TickIndex;
                w[H2LnHit] = 0;
                H2ClearGuest(H2LnHit); // Warning + Line1 linemaker
                Emit("NabelH2Warning", Boss.Position, NabelBossFacing, -1);
            }

            if (H2At(FE29[9]))
            {
                w[H2Bp] = (int)Math.Round(BossPx + 50 * NabelBossFacing);
                w[H2Bp + 1] = (int)Math.Round(BossPy);
                w[H2Bp + 2] = NabelBossFacing;
                w[H2Bp + 3] = TickIndex;
                w[H2Bp + 4] = 0;
                Emit("NabelH2Punch", Map(w[H2Bp], w[H2Bp + 1]), NabelBossFacing, -1);
            }     // f9 CreatePunchWave (scale 1.0 = Big)
            if (H2At(H2E29Ms))
            {
                H2Set(w[H2E29Count] < 2 ? H2E29 : H2E30);                   // f12 Retry / NextAction
            }
        }

        void StepH2E30()
        {
            var w = NabelP1Wx;

            if (H2At(0))
            {
                H2MoveBy(0, FE30[1], -55, 20, 1);                                // Move FRAME 0 1 OFFSET -55 0 20
            }

            if (H2At(FE30[4]))
            {
                w[H2Hidden] = 1;
                H2Teleport(NabelP1MapCenterX - 40, H2CenterY, 130);
            } // f4 Teleport (TARGET -40 0 130) + Hide
            if (H2At(FE30[5]))
            {
                w[H2Hidden] = 0;
                H2MoveBy(FE30[5], FE30[11], 40, 0, 0);
            }     // f5 Walk + UnHide
            if (H2At(FE30[6]))
            {
                H2Move(
                    FE30[6],
                    FE30[8],
                    BossPx + 40 * NabelBossFacing * (FE30[8] - FE30[6]) / (float)(FE30[11] - FE30[5]),
                    BossPy,
                    NabelBossZ - 100,
                    1); // UnHide FRAME 6 8 z -100
            }

            if (H2At(FE30[16]))
            {
                for (int k = 0; k < H2WallN; k++)
                {
                    int o = H2Wall + k * H2WallW;

                    if (w[o] > 0 && w[o] != H2WallEnd)
                    {
                        H2WallState(k, H2WallMove2);
                    }
                } // WallMove2 (custom 3)
            }

            if (H2At(H2E30Ms))
            {
                for (int k = 0; k < H2WallN; k++)
                {
                    int o = H2Wall + k * H2WallW;

                    if (w[o] > 0 && w[o] != H2WallEnd)
                    {
                        H2WallState(k, H2WallRotate);
                    }
                } // RotateScreen -> custom 5
                H2Set(H2E34);
            }                                                         // GoNextHeatStage HEAT_PATTERN_1 6
        }

        void StepH2E34()
        {
            var w = NabelP1Wx;

            if (H2At(0))
            {
                w[H2RandE34] = (int)(NextRandom() % 2);
                w[H2DropMask] = 0;
                w[H2Parried] = 0;
            }

            if (H2At(FE34[4]))
            {
                w[H2Hidden] = 1;
            }

            for (int f = 0; f < 4; f++)
            {
                if (H2At(FE34[4 + f]))
                {
                    int which = w[H2RandE34] == 0 ? f : 3 - f;
                    int o = H2Sp + f * 3;
                    w[o] = TickIndex;
                    w[o + 1] = which;
                    w[o + 2] = 0;
                    Emit("NabelH2PunchReady", Map(H2SpDest[which * 3], H2SpDest[which * 3 + 1]), which, -1);
                }
            }

            if (H2At(FE34[9]))
            {
                w[H2Hidden] = 0;
                H2Teleport(NabelP1MapCenterX - 300, H2CenterY, 1000);
                Emit("NabelH2DropWarn", Map(NabelP1MapCenterX, H2CenterY), 800, -1);
            } // f9 (프로젝트 해석 g)
              // f10 Drop = CHECKUP OBJECT (the centre postarget) [INTERPOLATION MOVE TARGET] [FRAME] 10 10 [OFFSET] 0 0 0 ACCEL: dest = that postarget
              //  (TARGET 0 0 = the postarget). Round 12 (사용자: (g) 반려) -- video y5wM7MB6TSA 32:33.5-32:34.5: warning and blast at the party's centre.
            if (H2At(FE34[10]))
            {
                H2Move(FE34[10], FE34[11], NabelP1MapCenterX, H2CenterY, 0, 1);
            }

            if (H2At(FE34[11]))
            {
                if (w[H2Bmv + 7] >= 0)
                {
                    Boss.Position = NabelP1Clamp(Map(w[H2Bmv + 3], w[H2Bmv + 4]));
                    NabelBossZ = w[H2Bmv + 5];
                    w[H2Bmv + 7] = -1;
                } // frame change: dest first
                Emit("NabelH2Drop", Boss.Position, 0, -1);               // f11 Shaking + Effect + circle 800 hit (parrying checker frame)
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || SmCircleD(p, BossPx, BossPy) > 400)
                    {
                        continue;
                    }

                    H2Hit(p, H2DropBonus, NabelH2DropTag, false, 2, true);
                }
            }

            if (TickIndex == H2T(FE34[11]) + 4 && w[H2DropMask] != 0)
            { // 4 ticks after the checker frame (the parry resolves in the hit path)
              // ON FINISH CHARACTER PARRYING CHECKER: >= 1 -> CreateRecover on each + ShortGroggyAction
                for (int s = 0; s < H2SeatCount; s++)
                {
                    if ((w[H2DropMask] & (1 << s)) != 0)
                    {
                        H2Recover(s);
                    }
                }

                w[H2Parried] = 1;
                Emit("NabelH2Parried", Boss.Position, w[H2DropMask], -1);
                H2Set(H2E37);
                return;
            }

            if (H2At(H2E34Ms))
            {
                H2Set(H2E32);
            }
        }

        public void NabelH2Parried(PlayerState p)
        {
            var w = NabelP1Wx;

            if (p == null || w.Length < WxLen || w[H2Act] != H2E34 || !H2Seat(p.Id))
            {
                return;
            }

            w[H2DropMask] |= 1 << p.Id;
        } // RaidSimulation.cs parry path
        void StepH2E37()
        {
            var w = NabelP1Wx;

            if (H2At(FE37[1]))
            {
                w[H2Rotate] = 0;
                H2MoveBy(FE37[1], FE37[2], -80, 0, 1);
                Emit("NabelH2ShortGroggy", Boss.Position, 0, -1);
            } // ROT_STOP + BackMove + Neutralize
            if (H2At(FE37[6]))
            {
                H2MoveBy(FE37[6], FE37[10], 80, 0, 2);                     // ReturnToCenter REVERSE ACCEL
            }

            if (H2At(FE37[11]))
            {
                w[H2Rotate] = 1;
                w[H2RotNext] = TickIndex + MsTicksI(H2RotStepMs);
                H2Set(H2E32);
            } // ROT_START + NextAction (short_groggy_return_action 32)
        }

        void StepH2E32()
        {
            var w = NabelP1Wx;

            if (H2At(600))
            {
                H2Move(600, 800, BossPx, BossPy, 50, 1);                          // Up FRAME 6 8 to z 50
            }

            if (H2At(1400))
            {
                w[H2Dn] = (int)Math.Round(BossPx);
                w[H2Dn + 1] = (int)Math.Round(BossPy);
                w[H2Dn + 2] = TickIndex;
                Emit("NabelH2Donut", Boss.Position, 0, -1);
            } // f14 doughnutmaker
            if (H2At(H2E32Ms))
            {
                H2Set(H2E33);
            }
        }

        void StepH2E33()
        {
            var w = NabelP1Wx;

            if (H2At(H2E33Ms))
            {
                w[H2Dn + 2] = -1;
                H2Set(H2E8);
            } // pattern_time + 7000 <= now -> NextAction + the maker Destroy
        }

        void StepH2E8()
        {
            var w = NabelP1Wx;

            if (H2At(0))
            {
                w[H2Preset] = (int)(NextRandom() % 2);
                H2Move(0, 240, BossPx - 100 * NabelBossFacing, BossPy, NabelBossZ + 70, 1);
                w[H2RushT0] = TickIndex;
                w[H2RushHit] = w[H2RushHit + 1] = 0;
                H2ClearGuest(H2RushHit);
            } // RANDOM + BackMove TIME 240
            if (H2At(FE8[2]))
            {
                w[H2Hidden] = 1;
                H2Teleport(BossPx + 1700 * NabelBossFacing, BossPy, 2000);
            } // UpMove (off screen)
            if (H2At(H2E8Ms))
            {
                w[H2Hidden] = 0;
                H2Set(H2E62);
            }
        }

        void StepH2E62()
        {
            var w = NabelP1Wx;

            if (H2At(0))
            {
                NabelBossFacing = 1;
                H2Move(0, FE62[6], BossPx - 60, BossPy, NabelBossZ, 1); // Move1 RIGHT FRAME 0 6 OFFSET -60
                for (int k = 0; k < H2WallN; k++)
                {
                    int o = H2Wall + k * H2WallW;

                    if (w[o] > 0 && w[o] != H2WallEnd)
                    {
                        H2WallState(k, H2WallEnd);
                    }
                } // WallEnd
                w[H2Success] = H2AnyBarrier() ? 1 : 0;
                Emit("NabelH2Verdict", Boss.Position, w[H2Success], -1);
            }

            if (H2At(FE62[8]))
            {
                H2Teleport(NabelP1MapCenterX - 60, NabelP1CenterY, NabelP1BossHeight + 50);
            }

            if (H2At(FE62[9]))
            {
                H2Move(FE62[9], FE62[15], BossPx + 60, BossPy, NabelBossZ, 1);
            }

            if (H2At(FE62[19]))
            {
                H2Move(FE62[19], FE62[24], BossPx, BossPy, NabelBossZ + 30, 0);
            }

            if (H2At(FE62[34]))
            {
                w[H2Mass] = TickIndex;
                Emit("NabelH2Mass", Boss.Position, 0, -1);
            } // f34 Exp: expeffectmaker ARG 1 (MassDomeExp)
            if (H2At(FE62[36]))
            {
                H2Move(FE62[36], FE62[37], BossPx, BossPy, NabelBossZ - 10, 0);
            }

            if (H2At(FE62[38]))
            {
                H2Move(FE62[38], FE62[39], BossPx, NabelP1CenterY, NabelP1BossHeight, 1);
            }

            if (H2At(FE62[40]))
            {
                bool groggy = H2AnyBarrier(); // f40: Groggy check (same frame as the Cleaner, which acts on its own next update)
                for (int k = 0; k < H2WallN; k++)
                {
                    w[H2Wall + k * H2WallW] = 0;
                }

                for (int s = 0; s < 4; s++)
                {
                    w[H2Bar + s * H2BarW] = 0; // patternchangeeraser heat (+ RemoveStack)
                }

                if (InterfereRoster)
                {
                    for (int s = 4; s < InterfereRules.MaxSeats; s++)
                    {
                        int bo;
                        H2BarArr(s, out bo);
                        Interfere[bo] = 0;
                    }
                }

                w[H2Ln + 2] = -1;
                w[H2Ml + 2] = w[H2Ml + 5] = -1;
                w[H2Le + 3] = w[H2Le + 7] = -1;

                if (groggy)
                {
                    Boss.PatternName = "패턴 파훼";
                    EndNabelH2(1);
                    w[WxBusy] = TickIndex + MsTicksI(H2GroggyMs);
                    PlayNabelP1Body(P1BodyGroggy);
                    return;
                } // NO_INCREASE_DAMAGE_GROGGY (no vulnerability)
            }

            if (H2At(H2E62Ms))
            {
                Boss.PatternName = "만들어진 신 나벨 · " + NabelWeatherName(w[WxWeather]) + " " + w[WxLv] + "단계";
                EndNabelH2(2);
            }
        }

        PlayerState H2RandomPlayer()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (SmAlive(Players[i]))
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return null;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                if (!SmAlive(Players[i]))
                {
                    continue;
                }

                if (k-- == 0)
                {
                    return Players[i];
                }
            }

            return null;
        }

        // ---- walls (heatarea of Custom_00) ----
        void H2WallCreate(int k)
        {
            var w = NabelP1Wx;
            int o = H2Wall + k * H2WallW;
            w[o + 2] = (k == 0 ? 90 : 270) * 100;
            w[o + 3] = (int)NabelP1MapCenterX;
            w[o + 4] = (int)NabelP1CenterY + (k == 0 ? -500 : 500);
            H2WallState(k, H2WallStart);
        }

        void H2WallState(int k, int st)
        {
            var w = NabelP1Wx;
            int o = H2Wall + k * H2WallW;
            w[o] = st;
            w[o + 1] = TickIndex;
            w[o + 5] = w[o + 3];
            w[o + 6] = w[o + 4];
            w[o + 7] = st == H2WallStart || st == H2WallEnd
                ? int.MaxValue
                : TickIndex + MsTicksI(200); // CHECK TIME EX o:attackrect from the action start
            if (st == H2WallRotate)
            {
                w[H2RotNext] = TickIndex + MsTicksI(H2RotStepMs);
                H2WallRotateTo(k);
            } // INIT + behaviour 0 at once
            Emit("NabelH2Wall", Map(w[o + 3], w[o + 4]), k * 10 + st, -1);
        }

        void H2WallRotateTo(int k)
        {
            var w = NabelP1Wx;
            int o = H2Wall + k * H2WallW;
            double a = w[o + 2] / 100.0 * Math.PI / 180; // 프로젝트 해석 b
            w[o + 3] = (int)Math.Round(NabelP1MapCenterX + H2RotR * Math.Cos(a));
            w[o + 4] = (int)Math.Round(H2CenterY - H2RotR * Math.Sin(a));
        }

        public bool H2HasBarrier(int seat)
        {
            if (!H2Seat(seat))
            {
                return false;
            }

            int o;
            return H2BarArr(seat, out o)[o] > 0;
        }

        bool H2AnyBarrier()
        {
            for (int s = 0; s < H2SeatCount; s++)
            {
                if (H2HasBarrier(s))
                {
                    return true;
                }
            }

            return false;
        } // any party's barrier (the original "any bluebarrier" over every party)
        void UpdateH2Walls()
        {
            var w = NabelP1Wx;
            bool rotStep = w[H2Rotate] != 0 && TickIndex >= w[H2RotNext];

            if (rotStep)
            {
                w[H2RotNext] += MsTicksI(H2RotStepMs);
            }

            for (int k = 0; k < H2WallN; k++)
            {
                int o = H2Wall + k * H2WallW, st = w[o];

                if (st <= 0)
                {
                    continue;
                }

                int age = H2Ms(w[o + 1]);

                if (st == H2WallStart && age >= HeatStartToLoopMs)
                {
                    H2WallState(k, H2WallLoop);
                    continue;
                }

                if (st == H2WallEnd)
                {
                    if (age >= 2000)
                    {
                        w[o] = 0;
                    }

                    continue;
                }

                if (st == H2WallMove)
                {
                    float u = Math.Min(1f, age / (float)H2WallMoveMs);
                    int dy = k == 0 ? -120 : 120;
                    w[o + 3] = (int)Math.Round(w[o + 5] + (NabelP1MapCenterX - w[o + 5]) * u);
                    w[o + 4] = (int)Math.Round(w[o + 6] + (H2CenterY + dy - w[o + 6]) * u);

                    if (age >= H2WallMoveMs + 100)
                    {
                        H2WallState(k, H2WallLoop);
                        continue;
                    }
                } // CHECK TIME EX movetime + 100 -> ToLoopAction
                if (st == H2WallRotate && rotStep)
                {
                    int a = w[o + 2] + H2RotStep100;

                    if (a > 36000)
                    {
                        a = 0;
                    }

                    w[o + 2] = a;
                    H2WallRotateTo(k);
                } // ANGLE: + 1.1, > 360 -> 0
                if (TickIndex < w[o + 7])
                {
                    continue;
                }

                w[o + 7] += MsTicksI(200);
                bool exempt = st == H2WallMove || st == H2WallMove2; // [NOT HAVE FOLLOWING OBJECT] PASSIVE 109128498
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p))
                    {
                        continue;
                    }

                    if (exempt && H2HasBarrier(p.Id))
                    {
                        continue;
                    }

                    if (H1RectTouches(p, w[o + 3], w[o + 4], w[o + 2] / 100.0, 1))
                    {
                        H2Hit(p, H2HeatBonus, NabelH2WallTag, true, 0, true);
                    }
                }
            }
        }

        // ---- barriers (bluebarrier 109128498 + stackcountdisplay) ----
        void H2BarCreate(int seat, int stack)
        {
            int o;
            var w = H2BarArr(seat, out o);
            w[o] = H2BarStart;
            w[o + 1] = TickIndex;
            w[o + 2] = stack;
            w[o + 3] = -1000000;
            Emit("NabelH2Barrier", Boss.Position, stack, seat);
        }

        void H2BarState(int seat, int st)
        {
            int o;
            var w = H2BarArr(seat, out o);
            w[o] = st;
            w[o + 1] = TickIndex;

            if (st == H2BarLoop && S2Player(seat) != null)
            {
                int d;
                H2DefArr(seat, out d)[d] = TickIndex;
            } // loop.act CHECK TIME EX 1000 [IMMEDIATE] (프로젝트 해석: restarts on each Loop entry)
            Emit("NabelH2BarrierState", Boss.Position, st * 10 + w[o + 2], seat);
        }

        public int H2BarStackOf(int seat)
        {
            if (!H2Seat(seat))
            {
                return 0;
            }

            int o;
            return H2BarArr(seat, out o)[o + 2];
        }

        public int[] H2BarRec(int seat, out int o)
        {
            o = 0;

            if (!H2Seat(seat) || NabelP1Wx.Length < WxLen)
            {
                return null;
            }

            return H2BarArr(seat, out o);
        } // (state, tick, stack, damageTick) for the client
          // heatpatternrecover: CHARACTER PARRYING ADD COUNT (the guard system refunds on the parry itself) + StackUp (HPUP) or CreateBarrier (stack 1)
        void H2Recover(int seat)
        {
            int o;
            var w = H2BarArr(seat, out o);

            if (w[o] > 0)
            {
                w[o + 2] = Math.Min(w[o + 2] + 1, H2BarMax);
                H2BarState(seat, H2BarLoop);
            }
            else
            {
                H2BarCreate(seat, 1);
            }
        }

        void UpdateH2Barriers()
        {
            for (int s = 0; s < H2SeatCount; s++)
            {
                int o;
                var w = H2BarArr(s, out o);
                int st = w[o];

                if (st <= 0)
                {
                    continue;
                }

                int age = H2Ms(w[o + 1]);
                var p = S2Player(s);
                bool gone = p == null || p.Hp <= 0 || p.Departed || p.Disconnected || p.RoomId != BossRoom;

                if (st == H2BarStart)
                {
                    if (age >= H2BarStartMs)
                    {
                        H2BarState(s, H2BarLoop);
                    }

                    continue;
                }

                if (st == H2BarEnd)
                {
                    if (age >= H2BarEndMs)
                    {
                        w[o] = 0;
                    }

                    continue;
                }

                if (st == H2BarDamage)
                {
                    if (age >= H2BarHitMs)
                    {
                        w[o + 2]--;
                        w[o + 3] = TickIndex;
                        H2BarState(s, w[o + 2] <= 0 ? H2BarEnd : H2BarLoop);
                    }

                    continue;
                }

                if (w[o + 2] <= 0 || gone)
                {
                    H2BarState(s, H2BarEnd);
                    continue;
                } // Loop CHECK TIME EX 50: stack <= 0 or no parent -> End
                {
                    int d;
                    var dw = H2DefArr(s, out d);

                    if (TickIndex >= dw[d] + MsTicksI(H2DefAddMs))
                    {
                        dw[d] = TickIndex;
                    }
                } // Loop CHECK TIME EX 1000: AddDefense [APPENDAGE] 1000 ms
            }
        }

        // a monster hit on a player (from NabelH1PlayerDamaged; parried hits never get there): ON DAMAGE CHARACTER MOVE PARENT -> Damage
        void NabelH2PlayerDamaged(PlayerState p, AttackZone zone)
        {
            if (p == null || zone == null || zone.FromPlayer || NabelP1Wx.Length < WxLen || !H2Seat(p.Id))
            {
                return;
            }

            int o;
            var w = H2BarArr(p.Id, out o);

            if (w[o] != H2BarLoop || w[o + 3] + MsTicksI(H2BarLockMs) >= TickIndex)
            {
                return;
            }

            H2BarState(p.Id, H2BarDamage);
        }
        // ---- round 12: the barrier's AddDefense through the ORIGINAL defence-rate formula ----
        //   rate = max(D, 0) / max(D + K, 1), K = etcparameter [damage fomula constant] #30 = 100000 (x #31 0.2 only in game modes 4 / 6 / 8),
        //   (1 - rate) (attacker defence-ignore 0, flat reduction 0 here). The #2 200 constant is decrypted there but its value is dropped
        //   (not "200 x level"). bluebarrier loop.act: [CHECK TIME EX] 1000 [IMMEDIATE] -> AddDefense = [APPENDAGE] 1000 EQUIPMENT PHYSICAL
        //   DEFENSE POINT 70000 + EQUIPMENT MAGICAL DEFENSE POINT 70000 on the carrier (Research/nabel-p1-20261121/p1-heat1-dump.txt).
        //  PROJECT (marked): the sim has no original player defence. D0 = the worn original items' defence of that kind (RaidPcLoadout set pieces +
        //   weapon); the growtype base defence and the other defence terms are not modelled (미확인 -> 0). The barrier changes the taken damage by the
        //   ORIGINAL ratio (1 - rate(D0 + 70000)) / (1 - rate(D0)) on top of the project's existing armor factor (RaidSimulation.DamagePlayer is not
        //   touched -- the element agent owns that path). Applied when the hit is made (H2Hit; the zone lands within 3 ticks).
        public const float H2DefAddPoint = 70000f, DnfDefenseRateK = 100000f;
        public const int H2DefAddMs = 1000;

        public bool H2DefenseActive(int seat)
        {
            if (!H2Seat(seat) || NabelP1Wx.Length < WxLen)
            {
                return false;
            }

            int d;
            var dw = H2DefArr(seat, out d);

            if (seat >= 4 && dw[d] == 0)
            {
                return false;
            }

            return TickIndex < dw[d] + MsTicksI(H2DefAddMs);
        }

        public static float DnfDefenseRate(float d) => Math.Max(d, 0f) / Math.Max(
            d + DnfDefenseRateK,
            1f);
        public static float H2EquipDefense(PlayerState p, bool magic)
        {
            if (p == null || !RaidPcLoadout.Has(p.Job))
            {
                return 0f;
            }

            float d = 0f;

            foreach (int id in RaidPcLoadout.WornPieces(RaidPcLoadout.ResolveSet(p.Job, p.PcSetId), p.FarmGear.Parts))
            {
                var i = RaidPcLoadout.ItemById(id);

                if (i != null)
                {
                    d += magic ? i.MagicalDefense : i.PhysicalDefense;
                }
            } // 2026-11-30 group sets
            var wp = RaidPcLoadout.ItemById(RaidPcLoadout.ResolveWeapon(p.Job, p.PcWeaponId));

            if (wp != null)
            {
                d += magic ? wp.MagicalDefense : wp.PhysicalDefense;
            }

            return d;
        }

        public float H2DefenseTakenMul(PlayerState p, bool magic)
        {
            if (p == null || !H2DefenseActive(p.Id))
            {
                return 1f;
            }

            float m = magic
                ? 1f
                : RaidBerserkerBuffs.DefenceMul(p);
            float d0 = H2EquipDefense(p, magic) * m, d1 = (H2EquipDefense(p, magic) + H2DefAddPoint) * m;
            return (1f - DnfDefenseRate(d1)) / Math.Max(1e-6f, 1f - DnfDefenseRate(d0));
        }

        // SmHit with the carrier's AddDefense ([attack type] per Default.atk / atk.atk: heat / Etc_34_heat / Line_heat / DoughnutMaker / Mass =
        //  magic, BottomExp_heat / PunchWave_*_heat / Rush_heat = physic)
        void H2Hit(PlayerState p, float bonus, string tag, bool noDown, int guardCue, bool magic)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(bonus) * H2DefenseTakenMul(p, magic), tag);
            z.TargetId = p.Id;
            z.NoDown = noDown;
            z.GuardCue = guardCue;
            z.RestoredDarkAttackSchool = magic ? 2 : 1;
            AddEnemy(z, 0, ref end);
            Emit(tag, p.Position, (int)bonus, p.Id);
        }

        // ---- bottomexp lines: attackobjectmaker MakeLine (purple, 0.7) and projectile LineExp (0.65) ----
        void H2MakeLine(int m, float x, float y)
        {
            var w = NabelP1Wx;
            int o = H2Ml + m * 3;
            w[o] = (int)Math.Round(x);
            w[o + 1] = (int)Math.Round(y);
            w[o + 2] = TickIndex;
            w[H2MlHit] = w[H2MlHit + 1] = w[H2MlHit + 2] = 0;
            H2ClearGuest(H2MlHit);
            Emit("NabelH2MakeLine", Map(x, y), m, -1);
        }

        // object j of maker m: k = j / 2, side = j % 2 (0 = +x, 1 = -x); created at 100 k ms, Start at 1000 + 50 k ms (EnableLine), Exp 1500 ms later
        public bool H2MakeLineObj(int m, int j, out float x, out float y, out int startTick, out int bornTick)
        {
            var w = NabelP1Wx;
            int o = H2Ml + m * 3;
            x = y = 0;
            startTick = bornTick = -1;

            if (w[o + 2] < 0)
            {
                return false;
            }

            int k = j / 2;
            x = w[o] + (j % 2 == 0 ? 1 : -1) * .7f * (150 + 300 * k);
            y = w[o + 1];

            if (x < NabelP1MinX || x > NabelP1MaxX)
            {
                return false; // MOVABLE POS ONLY (프로젝트 해석 c)
            }

            bornTick = w[o + 2] + MsTicksI(100 * k);
            startTick = w[o + 2] + MsTicksI(1000 + 50 * k);
            return true;
        }

        // object k of projectile n: created (= Start) at 100 k ms, index 6 skipped (var_0 6)
        public bool H2LineExpObj(int n, int k, out float x, out float y, out int startTick)
        {
            var w = NabelP1Wx;
            int o = H2Le + n * 4;
            x = y = 0;
            startTick = -1;

            if (w[o + 3] < 0 || k == 6)
            {
                return false;
            }

            x = w[o] + w[o + 2] * 200 * k;
            y = w[o + 1];

            if (x < NabelP1MinX || x > NabelP1MaxX)
            {
                return false;
            }

            startTick = w[o + 3] + MsTicksI(100 * k);
            return true;
        }

        void UpdateH2Bexps()
        {
            var w = NabelP1Wx;

            for (int m = 0; m < 2; m++)
            {
                for (int j = 0; j < 10; j++)
                {
                    float x, y;
                    int st, born;

                    if (!H2MakeLineObj(m, j, out x, out y, out st, out born))
                    {
                        continue;
                    }

                    H2BexpHit(x, y, .7f, st, H2MlHit, m * 10 + j, true);
                }
            }

            for (int n = 0; n < 2; n++)
            {
                for (int k = 0; k < 8; k++)
                {
                    float x, y;
                    int st;

                    if (!H2LineExpObj(n, k, out x, out y, out st))
                    {
                        continue;
                    }

                    H2BexpHit(x, y, .65f, st, H2LeHit, n * 8 + k, false);
                }
            }
        }

        // Exp ani PlillarExFire_13: [ATTACK CIRCLE] -210 -58 -50 408 107 397 on frames 2, 3, 4, 6 (120..300, 360..420 ms), BottomExp_heat 140 (프로젝트 해석 e)
        void H2BexpHit(float x, float y, float s, int startTick, int maskSlot, int obj, bool purple)
        {
            int exp = startTick + MsTicksI(H2BexpStartMs + H2BexpLoopMs), t = TickIndex - exp, ms = (int)Math.Round(t * 1000f / 60f);

            if (ms < 120 || ms >= 420 || ms >= 300 && ms < 360)
            {
                return;
            }

            float cx = x - 6 * s, cy = y - 4.5f * s, hx = 204 * s, hy = 53.5f * s;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p) || !H2HitSeat(p))
                {
                    continue;
                }

                if (H2Was(maskSlot, obj, p.Id))
                {
                    continue;
                }

                float dx = (NabelArena.Px(p.Position.x) - cx) / hx, dy = (NabelArena.Py(p.Position.y) - cy) / hy;

                if (dx * dx + dy * dy > 1f)
                {
                    continue;
                }

                if (p.JumpHeight * ProtoSlashRules.HeightPx > 347 * s)
                {
                    continue;
                }

                H2Mark(maskSlot, obj, p.Id);
                H2Hit(p, H2BexpBonus, NabelH2Tag, false, purple ? 2 : 0, false);
            }
        }

        // ---- maplineattack lines of linemaker VerticalLine_2 (ARG 6 0 0 -200 -500 1 6): line k at x = maker - 200 k x facing, 250 k ms ----
        public bool H2LineAt(int k, float tick, out float x, out float age)
        {
            var w = NabelP1Wx;
            x = 0;
            age = -1;

            if (w[H2Ln + 2] < 0)
            {
                return false;
            }

            float t0 = w[H2Ln + 2] + MsTicksI(250 * k);

            if (tick < t0)
            {
                return false;
            }

            age = (tick - t0) / 60f;

            if (age > (1140 + 2328) / 1000f)
            {
                return false;
            }

            x = w[H2Ln] - 200 * k * w[H2Ln + 1];
            return true;
        }

        void UpdateH2Lines()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 7; k++)
            {
                float x, age;

                if (!H2LineAt(k, TickIndex, out x, out age))
                {
                    continue;
                }

                float ms = age * 1000f;

                if (ms < H2LineHitMs || ms > H2LineHitMs + H2LineHitLenMs)
                {
                    continue;
                }

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || !H2HitSeat(p))
                    {
                        continue;
                    }

                    if (H2Was(H2LnHit, k, p.Id))
                    {
                        continue;
                    }

                    if (Math.Abs(NabelArena.Px(p.Position.x) - x) > 22.5f)
                    {
                        continue;
                    }

                    H2Mark(H2LnHit, k, p.Id);
                    H2Hit(p, H2LineBonus, NabelH2Tag, true, 0, true);
                }
            } // RECT 1500 x 45 at angle -90
        }

        // ---- punch waves: etc_29 big (1200 x 300, z 250) and etc_34 nabelpassive small (0.7: 840 x 210, z 175) ----
        public bool H2SmallPunch(int f, out float x, out float y, out int dir, out bool violet, out int born)
        {
            var w = NabelP1Wx;
            int o = H2Sp + f * 3;
            x = y = 0;
            dir = 1;
            violet = false;
            born = w[o];

            if (born < 0)
            {
                return false;
            }

            int which = w[o + 1];
            float dx = H2SpDest[which * 3], dy = H2SpDest[which * 3 + 1];
            dir = dx < NabelP1MapCenterX ? 1 : -1;
            violet = H2SpDest[which * 3 + 2] != 0;
            x = dx + (-30 + 50 + 80) * dir;
            y = dy;
            return true; // BackMove -30, FrontMove +50, CreatePunchWave POS 80
        }

        void UpdateH2Punches()
        {
            var w = NabelP1Wx;

            if (w[H2Bp + 3] >= 0)
            {
                int ms = H2Ms(w[H2Bp + 3]);

                if (ms < 180)
                {
                    H2PunchHit(w[H2Bp], w[H2Bp + 1], w[H2Bp + 2], 1f, H2Bp + 4, H2BigPunchBonus, false);
                }
                else if (ms > 1800)
                {
                    w[H2Bp + 3] = -1;
                }
            }

            for (int f = 0; f < 4; f++)
            {
                float x, y;
                int dir, born;
                bool violet;

                if (!H2SmallPunch(f, out x, out y, out dir, out violet, out born))
                {
                    continue;
                }

                int ms = H2Ms(born) - H2PunchMs;

                if (ms >= 0 && ms < 180)
                {
                    H2PunchHit(x, y, dir, .7f, H2Sp + f * 3 + 2, H2SmallPunchBonus, violet);
                }
                else if (ms > 1800)
                {
                    w[H2Sp + f * 3] = -1;
                }
            }
        }

        void H2PunchHit(float x, float y, int dir, float s, int maskSlot, float bonus, bool violet)
        {
            var w = NabelP1Wx;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p) || !H2HitSeat(p) || (w[maskSlot] & (1 << p.Id)) != 0)
                {
                    continue; // IS LAST ATTACKSUCCESS 0 (one int: bits 0..11)
                }

                float dx = (NabelArena.Px(p.Position.x) - x) * dir, dy = NabelArena.Py(p.Position.y) - y;

                if (dx < 0 || dx > 1200 * s || Math.Abs(dy) > 150 * s || p.JumpHeight * ProtoSlashRules.HeightPx > 250 * s)
                {
                    continue;
                }

                w[maskSlot] |= 1 << p.Id;
                H2Hit(p, bonus, NabelH2Tag, false, violet ? 2 : 0, false);
            }
        }

        // ---- doughnutmaker 109121928 (Custom_1, 200 ms frames) ----
        void UpdateH2Donut()
        {
            var w = NabelP1Wx;

            if (w[H2Dn + 2] < 0)
            {
                return;
            }

            for (int f = 0; f < 4; f++)
            {
                if (TickIndex == w[H2Dn + 2] + MsTicksI(H2DnHitMs * (f + 1)))
                {
                    var rings = H2DnRings[f];
                    Emit("NabelH2DonutHit", Map(w[H2Dn], w[H2Dn + 1]), f, -1);

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!SmAlive(p))
                        {
                            continue;
                        }

                        int d = SmCircleD(p, w[H2Dn], w[H2Dn + 1]);

                        for (int r = 0; r < rings.Length; r++)
                        {
                            int n = rings[r];
                            bool inside = d <= H2DnOuter[n] / 2 && (H2DnInner[n] == 0 || d * 2 > H2DnInner[n]);

                            if (inside)
                            {
                                H2Hit(p, H2DonutBonus, NabelH2Tag, false, 0, true);
                                break;
                            }
                        }
                    }
                }
            }

            if (TickIndex >= w[H2Dn + 2] + MsTicksI(10000))
            {
                w[H2Dn + 2] = -1; // FRAME MAX 50 x 200
            }
        }

        // ---- etc_8 fire rushes (nabelpassive FireRushReady 1800 -> FireRush 7000 px/s) ----
        public bool H2RushAt(int k, float tick, out Vector2 a, out Vector2 b, out float age)
        {
            var w = NabelP1Wx;
            a = b = default;
            age = -1;

            if (w[H2RushT0] < 0)
            {
                return false;
            }

            float t0 = w[H2RushT0] + MsTicksI(FE8[4 + k]);

            if (tick < t0)
            {
                return false;
            }

            age = (tick - t0) / 60f;
            var pr = w[H2Preset] == 0 ? H2RushPreset1 : H2RushPreset2;
            a = new Vector2(H2MarkX(pr[2 * k]), H2MarkY(pr[2 * k]));
            b = new Vector2(H2MarkX(pr[2 * k + 1]), H2MarkY(pr[2 * k + 1]));
            float len = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
            return age <= (H2RushReadyMs + Math.Min(
                H2RushLifeMs,
                len / H2RushSpeed * 1000f + 50)) / 1000f; // destroyed at the dest (NEXT BEHAVIOR Destroy) or after 2000 ms
        }

        void UpdateH2Rushes()
        {
            var w = NabelP1Wx;

            if (w[H2RushT0] < 0)
            {
                return;
            }

            bool any = false;

            for (int k = 0; k < 8; k++)
            {
                Vector2 a, b;
                float age;

                if (!H2RushAt(k, TickIndex, out a, out b, out age))
                {
                    if (age < 0)
                    {
                        any = true;
                    }

                    continue;
                }

                any = true;
                float mv = age * 1000f - H2RushReadyMs;

                if (mv < 0)
                {
                    continue;
                }

                float len = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));

                if (len < 1)
                {
                    continue;
                }

                float sp = H2RushSpeed / 1000f;
                float s0 = Math.Min(len, Math.Max(0, (mv - 1000f / 60f) * sp)), s1 = Math.Min(len, mv * sp);

                if (s0 >= len)
                {
                    continue;
                }

                float ux = (b.x - a.x) / len, uy = (b.y - a.y) / len;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || !H2HitSeat(p))
                    {
                        continue;
                    }

                    if (H2Was(H2RushHit, k, p.Id))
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

                    H2Mark(H2RushHit, k, p.Id);
                    H2Hit(p, H2RushBonus, NabelH2Tag, false, 0, false);
                    H2Skip(28506);
                }
            } // 프로젝트 해석 d; HitAction 109128506 not built
            if (!any)
            {
                w[H2RushT0] = -1;
            }
        }

        // ---- etc_62 MassDomeExp on players without a barrier ----
        void UpdateH2Mass()
        {
            var w = NabelP1Wx;

            if (w[H2Mass] < 0)
            {
                return;
            }

            int age = H2Ms(w[H2Mass]);

            if (age >= 30 * H1MassHitMs)
            {
                w[H2Mass] = -1;
                return;
            }

            for (int f = 3; f < 30; f++)
            {
                if (TickIndex == w[H2Mass] + MsTicksI(f * H1MassHitMs))
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p) && !H2HasBarrier(p.Id))
                        {
                            H2Hit(p, H2MassBonus, NabelH2MassTag, false, 0, true);
                        }
                    }

                    break;
                }
            }
        }
    }
}
