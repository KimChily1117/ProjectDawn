#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 15 (사용자: "탈것 옆에서만 Z"): 전류 폭우 (WATER_MAIN_1) success path -- ridablewater 109017234, water beads 109128509
    //  (type 3 = WaterPatternEatBead), burblecaller 109120783 / burbleshooter 109128492 / lightprojectile 109128493, smallobjectmaker 109120797
    //  MapWaterBead. Source: Research/nabel-p1-20261121/p1-water-dump.txt (MapWaterBead), p1-water-dump2.txt (ridablewater .mob + actions,
    //  burble*, lightprojectile), p1-water-dump3.txt (waterpatterneatbead), p1-water-dump5.txt (Tornado.atk: Tornado 100). ANI: ridable Custom_1
    //  6 x 60 (f1 60, f3 180, end 360), bead Start 12 x 120 (eat from f5 = 600), lightprojectile Burble Start 12 x 120 (1440) -> Shoot f0 count + 1.
    //  Data flow: smallobjectmaker (attack_20 f15) MapWaterBead 22 x 200 ms LOOP: f0..3 count beads per quadrant around (769, 400), f4..7 Bead_LT /
    //   RT / RB / LB: (max_water_bead 2 - n) beads in a circle (distance rr(100, 130), Y rate 0.29, start angle rr(0, 30), each +/- 20 / 10) around
    //   the postargets (769 -/+ 350, 400 - 80 / + 120); FRAME SET 0 10 20 30: no ridable uid 0 / 1 -> SUMMON at (784 + rr(-300, -100) /
    //   rr(100, 300), 420 + rr(60, 100), z 1000) and c:eat_count_n 0; CHECK TIME EX 300: a burblecaller -> burbleshooter (count 8) + caller gone.
    //   ridable: Stay -> Custom_0 (VIOLET CIRCLE 250, 1900 / 200; frame 1 = 2000 ms) -> Custom_1 (f1 circle 250 Tornado 100; f3 MountEnable +
    //   GREEN CIRCLE 150 + key) -> Stay. proc 100 ms: my_eat_count = c:eat_count_uid; >= max_eat_count 8 -> Custom_5 (is_success 1,
    //   burblecaller, frame 1 -> Custom_2). DamageCheck: hit by the monster team while mounted and hitable -> hp_stack - 1, invincible 1500,
    //   hitable again 500 ms later; hp_stack <= 0 -> Custom_2 (not success: rider HP -> 1 %, invincible 1000) + release.
    //   bead Start / Loop: a mounted ridable within DISTANCE X 80, Y 40 (Start: from f5, ZPOS <= 300) -> eat_count + 1 and Eat.
    //   burbleshooter: frames 0..25 (100 ms) create a lightprojectile while frame < count; each one counts at its Shoot f0 (Start 1440 ms later).
    //   etc_41 / etc_42 f0 WaterBallDie (Custom_2: not success -> riders drop to 1 % HP; data kept).
    //  프로젝트 해석 (marked): (l) the mount range = the ridable's GREEN CIRCLE 150 (radius 75, depth metric 0.29) -- the engine's own mount range
    //   is not in the data (미확인); (m) Z mounts only when no direction is pending in the skill-command buffer (client), the server checks the
    //   range again; (n) the rider keeps walking normally and the ball follows the rider (SET ACCEL RIDABLE INFO speeds 270 / 180 not applied),
    //   skills are not blocked; (o) "hit by the monster team" = the rider lost HP this tick (the ridable takes no separate damage here).
    public partial class RaidSimulation
    {
        public const int W1R = W2 + W2Len, W1RLen = 64; // NabelP1Wx 751..814
        public const int RdN = 2, RdW = 12, BdN = 8, BdW = 4;
        public const int W1Rd = W1R /* 2 x (state, tick, x, y, seat, hp_stack, eat, hitableAt, riderHp, success, -, -) */,
            W1Bd = W1R + 24 /* 8 x (state, tick, x, y) */,
         W1Maker = W1R + 56,
            W1Caller = W1R + 57 /* pending caller count */,
            W1CallerTick = W1R + 58,
            W1Shooter = W1R + 59 /* 2 x start */,
            W1Riding = W1R + 61 /* seat bits */;
        public const int RdWarn = 1, RdLand = 2, RdStay = 3, RdShoot = 4, BdStart = 1, BdLoop = 2, BdEat = 3;
        public const int MakerLoopMs = 4400,
            MakerFrameMs = 200,
            RdWarnMs = 2000,
            RdLandHitMs = 60,
            RdMountMs = 180,
            RdLandMs = 360,
            RdProcMs = 100,
            RdInvinMs = 1500,
            RdHitableMs = 500,
         RdHpStack = 3,
            RdMaxEat = 8,
            BdStartMs = 1440,
            BdEatFromMs = 600,
            BdEatMs = 900,
            LpStartMs = 1440,
            ShooterCount = 8,
            CallerCheckMs = 300,
            RdMountR = 75;
        public const float RdTornadoBonus = 100f;
        static readonly int[] BdCx = { 419, 1119, 1119, 419 }, BdCy = { 320, 320, 520, 520 }; // postargets 769 -/+ 350, 400 - 80 / + 120
        public static void InitW1RSlots(int[] a)
        {
            a[W1Maker] = -1;
            a[W1CallerTick] = -1;
            a[W1Shooter] = a[W1Shooter + 1] = -1;
        }

        void W1RideStart()
        {
            var w = NabelP1Wx;

            for (int i = 0; i < RdN * RdW + BdN * BdW; i++)
            {
                w[W1R + i] = 0;
            }

            w[W1Maker] = TickIndex;
            w[W1Caller] = 0;
            w[W1CallerTick] = -1;
            w[W1Shooter] = w[W1Shooter + 1] = -1;
            w[W1Riding] = 0;
        }

        void W1RideKill()
        { // WaterBallDie (Custom_2) + beads / maker / callers destroyed
            var w = NabelP1Wx;

            for (int r = 0; r < RdN; r++)
            {
                int o = W1Rd + r * RdW;

                if (w[o] != 0)
                {
                    W1RdEnd(r, false);
                }
            }

            for (int b = 0; b < BdN; b++)
            {
                w[W1Bd + b * BdW] = 0;
            }

            w[W1Maker] = -1;
            w[W1Caller] = 0;
            w[W1CallerTick] = -1;
            w[W1Shooter] = w[W1Shooter + 1] = -1;
        }

        public int NabelW1RiderOf(int seat)
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen || seat < 0 || seat > 3)
            {
                return -1;
            }

            for (int r = 0; r < RdN; r++)
            {
                int o = W1Rd + r * RdW;

                if (w[o] != 0 && w[o + 4] == seat)
                {
                    return r;
                }
            }

            return -1;
        }

        // mount range (프로젝트 해석 l): a mountable ridable without a rider within the GREEN CIRCLE 150
        public int NabelW1MountTarget(int seat)
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen || w[W1Act] < 0 || NabelW1RiderOf(seat) >= 0)
            {
                return -1;
            }

            var p = P1PlayerById(seat);

            if (p == null || !SmAlive(p))
            {
                return -1;
            }

            for (int r = 0; r < RdN; r++)
            {
                int o = W1Rd + r * RdW;

                if (w[o] != RdStay || w[o + 4] >= 0)
                {
                    continue;
                }

                if (SmCircleD(p, w[o + 2], w[o + 3]) <= RdMountR)
                {
                    return r;
                }
            }

            return -1;
        }

        public bool NabelW1MountInRange(int seat) => NabelW1MountTarget(seat) >= 0;

        void ApplyNabelMounts(IReadOnlyList<PlayerCommand> commands)
        {
            if (!IsNabel || commands == null)
            {
                return;
            }

            var w = NabelP1Wx;

            if (w.Length < WxLen || w[W1Act] < 0)
            {
                return;
            }

            for (int i = 0; i < commands.Count; i++)
            {
                var c = commands[i];

                if (c == null || !c.NabelMount)
                {
                    continue;
                }

                NabelW1TryMount(c.PlayerId);
            }
        }

        public bool NabelW1TryMount(int seat)
        { // the server checks the range again
            var w = NabelP1Wx;
            int r = NabelW1MountTarget(seat);

            if (r < 0)
            {
                return false;
            }

            int o = W1Rd + r * RdW;
            var p = P1PlayerById(seat);
            w[o + 4] = seat;
            w[o + 8] = (int)Math.Round(p.Hp);
            w[W1Riding] |= 1 << seat;
            Emit("NabelW1Mount", Map(w[o + 2], w[o + 3]), r, seat);
            return true;
        }

        void W1RdSummon(int r)
        {
            var w = NabelP1Wx;
            int o = W1Rd + r * RdW;
            w[o] = RdWarn;
            w[o + 1] = TickIndex;
            w[o + 2] = (int)NabelP1MapCenterX + (r == 0 ? -300 + (int)(NextRandom() % 201) : 100 + (int)(NextRandom() % 201));
            w[o + 3] = (int)NabelP1CenterY + 60 + (int)(NextRandom() % 41);
            w[o + 4] = -1;
            w[o + 5] = RdHpStack;
            w[o + 6] = 0;
            w[o + 7] = 0;
            w[o + 8] = 0;
            w[o + 9] = 0;
            Emit("NabelW1Ridable", Map(w[o + 2], w[o + 3]), r, -1);
        }

        void W1RdEnd(int r, bool success)
        { // Custom_2: not success -> IMPROVE RESTORE HP (-hp + 1 % max) + invincible 1000; release; destroy
            var w = NabelP1Wx;
            int o = W1Rd + r * RdW;
            int seat = w[o + 4];

            if (seat >= 0)
            {
                var p = P1PlayerById(seat);

                if (p != null && !success && p.Hp > 0)
                {
                    p.Hp = Math.Max(1f, p.MaxHp * .01f);
                    p.Invulnerable = Mathf.Max(p.Invulnerable, 1f);
                }

                w[W1Riding] &= ~(1 << seat);
            }

            Emit("NabelW1RidableEnd", Map(w[o + 2], w[o + 3]), success ? 1 : 0, seat >= 0 && seat < 4 ? seat : -1);
            w[o] = 0;
            w[o + 4] = -1;
        }

        void UpdateW1Ride()
        {
            var w = NabelP1Wx;

            if (w[W1Maker] < 0)
            {
                return;
            }

            int ms = WMs(w[W1Maker]);
            int f = -1;

            for (int k = 0; k < 22; k++)
            {
                if (TickIndex == w[W1Maker] + MsTicksI((ms / MakerLoopMs) * MakerLoopMs + k * MakerFrameMs))
                {
                    f = k;
                    break;
                }
            }

            if (f == 4)
            { // f0..3 counted at f4..7 (same tick data); Bead_LT..LB
                for (int q = 0; q < 4; q++)
                {
                    int n = 0;

                    for (int b = 0; b < BdN; b++)
                    {
                        int o = W1Bd + b * BdW;

                        if (w[o] == 0 || w[o] == BdEat)
                        {
                            continue;
                        }

                        bool left = w[o + 2] <= 769, top = w[o + 3] <= 400;

                        if ((q == 0 && left && top) || (q == 1 && !left && top) || (q == 2 && !left && !top) || (q == 3 && left && !top))
                        {
                            n++;
                        }
                    }

                    int make = 2 - n;

                    if (make <= 0)
                    {
                        continue;
                    }

                    float start = (float)(NextRandom() % 31), d = 100 + NextRandom() % 31;

                    for (int k = 0; k < make; k++)
                    {
                        float a = (start + k * 360f / make) * (float)Math.PI / 180f;
                        float x = BdCx[q] + (float)Math.Cos(a) * d + ((int)(NextRandom() % 41) - 20),
                            y = BdCy[q] + (float)Math.Sin(a) * d * .29f + ((int)(NextRandom() % 21) - 10);
                        W1BdCreate(x, y);
                    }
                }
            }

            if (f == 0 || f == 10)
            {
                for (int r = 0; r < RdN; r++)
                {
                    if (w[W1Rd + r * RdW] != 0)
                    {
                        continue;
                    }

                    if (r == 0)
                    {
                        w[W1Rd + 6] = 0;
                    }
                    else
                    {
                        w[W1Rd + RdW + 6] = 0;
                    }

                    W1RdSummon(r);
                } // CreateRidable_n + CLEAR_Cn
            }

            if (w[W1Caller] > 0 && (w[W1CallerTick] < 0 || TickIndex >= w[W1CallerTick]))
            { // CHECK TIME EX 300 -> CreateBurbleShooter + caller Destroy
                if (w[W1CallerTick] < 0)
                {
                    w[W1CallerTick] = TickIndex + MsTicksI(CallerCheckMs);
                }
                else
                {
                    w[W1Caller]--;
                    w[W1CallerTick] = w[W1Caller] > 0 ? TickIndex + MsTicksI(CallerCheckMs) : -1;
                    int s = w[W1Shooter] < 0 ? 0 : 1;
                    w[W1Shooter + s] = TickIndex;
                    Emit("NabelW1Shooter", Boss.Position, s, -1);
                }
            }

            for (int s = 0; s < 2; s++)
            {
                int t = w[W1Shooter + s];

                if (t < 0)
                {
                    continue;
                }

                for (int k = 0; k < ShooterCount; k++)
                {
                    if (TickIndex == t + MsTicksI(k * 100 + LpStartMs))
                    {
                        NabelW1AddCount(1);
                        Emit("NabelW1Burble", Boss.Position, w[W1Count], -1);
                    }
                }

                if (TickIndex > t + MsTicksI(ShooterCount * 100 + LpStartMs + 200))
                {
                    w[W1Shooter + s] = -1;
                }
            }

            for (int r = 0; r < RdN; r++)
            {
                UpdateW1Ridable(r);
            }

            for (int b = 0; b < BdN; b++)
            {
                int o = W1Bd + b * BdW;

                if (w[o] == 0)
                {
                    continue;
                }

                int bm = WMs(w[o + 1]);

                if (w[o] == BdEat)
                {
                    if (bm >= BdEatMs)
                    {
                        w[o] = 0;
                    }

                    continue;
                }

                if (w[o] == BdStart && bm >= BdStartMs)
                {
                    w[o] = BdLoop;
                    w[o + 1] = TickIndex;
                    bm = 0;
                }

                if (w[o] == BdStart && bm < BdEatFromMs)
                {
                    continue;
                }

                for (int r = 0; r < RdN; r++)
                {
                    int ro = W1Rd + r * RdW;

                    if (w[ro] == 0 || w[ro + 4] < 0)
                    {
                        continue; // LIMIT 1 CHECK TIME 50: a mounted ridable within X 80 / Y 40
                    }

                    if (Math.Abs(w[ro + 2] - w[o + 2]) > 80 || Math.Abs(w[ro + 3] - w[o + 3]) > 40)
                    {
                        continue;
                    }

                    w[ro + 6]++;
                    w[o] = BdEat;
                    w[o + 1] = TickIndex;
                    Emit("NabelW1Eat", Map(w[o + 2], w[o + 3]), w[ro + 6], w[ro + 4]);
                    break;
                }
            }
        }

        void W1BdCreate(float x, float y)
        {
            var w = NabelP1Wx;

            for (int b = 0; b < BdN; b++)
            {
                int o = W1Bd + b * BdW;

                if (w[o] != 0)
                {
                    continue;
                }

                w[o] = BdStart;
                w[o + 1] = TickIndex;
                w[o + 2] = (int)Math.Round(x);
                w[o + 3] = (int)Math.Round(y);
                return;
            }
        }

        void UpdateW1Ridable(int r)
        {
            var w = NabelP1Wx;
            int o = W1Rd + r * RdW, st = w[o];

            if (st == 0)
            {
                return;
            }

            int ms = WMs(w[o + 1]);

            if (st == RdWarn && ms >= RdWarnMs)
            {
                w[o] = RdLand;
                w[o + 1] = TickIndex;
                ms = 0;
                st = RdLand;
            }

            if (st == RdLand)
            {
                if (TickIndex == w[o + 1] + MsTicksI(RdLandHitMs))
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p) && SmCircleD(p, w[o + 2], w[o + 3]) <= 125)
                        {
                            SmHit(p, RdTornadoBonus, NabelW1Tag, false, 0);
                        }
                    } // f1 circle 250 Tornado 100
                }

                if (ms >= RdMountMs)
                {
                    w[o] = RdStay;
                    w[o + 1] = TickIndex;
                }

                return;
            }

            if (st == RdShoot)
            {
                if (ms >= 100)
                {
                    W1RdEnd(r, true);
                }

                return;
            } // Custom_5 frame 1 -> Custom_2 (success: no HP loss)
            int seat = w[o + 4];

            if (seat < 0)
            {
                return;
            }

            var rider = P1PlayerById(seat);

            if (rider == null || rider.Hp <= 0 || rider.Departed)
            {
                w[o + 4] = -1;
                w[W1Riding] &= ~(1 << seat);
                return;
            } // RIDABLE_ABNORMAL_EXIT
            w[o + 2] = (int)Math.Round(NabelArena.Px(rider.Position.x));
            w[o + 3] = (int)Math.Round(NabelArena.Py(rider.Position.y)); // 프로젝트 해석 n
            int hp = (int)Math.Round(rider.Hp);

            if (hp < w[o + 8] && TickIndex >= w[o + 7])
            {
                w[o + 5]--;
                w[o + 7] = TickIndex + MsTicksI(RdHitableMs);
                rider.Invulnerable = Mathf.Max(rider.Invulnerable, RdInvinMs / 1000f);
                Emit("NabelW1RidableHit", Map(w[o + 2], w[o + 3]), w[o + 5], seat);
            } // 프로젝트 해석 o
            w[o + 8] = hp;

            if (w[o + 5] <= 0)
            {
                W1RdEnd(r, false);
                return;
            }

            if (w[o + 6] >= RdMaxEat)
            {
                w[o] = RdShoot;
                w[o + 1] = TickIndex;
                w[o + 9] = 1;
                w[W1Caller]++;
                Emit("NabelW1RidableShoot", Map(w[o + 2], w[o + 3]), r, seat);
            } // Custom_5 + burblecaller
        }

        public bool NabelW1RidableAt(int r, out Vector2 px, out int state, out int stateTick, out int seat, out int eat)
        {
            var w = NabelP1Wx;
            px = default;
            state = stateTick = 0;
            seat = -1;
            eat = 0;

            if (w.Length < WxLen)
            {
                return false;
            }

            int o = W1Rd + r * RdW;

            if (w[o] == 0)
            {
                return false;
            }

            state = w[o];
            stateTick = w[o + 1];
            seat = w[o + 4];
            eat = w[o + 6];
            px = new Vector2(w[o + 2], w[o + 3]);
            return true;
        }

        public bool NabelW1BeadAt(int b, out Vector2 px, out int state, out int stateTick)
        {
            var w = NabelP1Wx;
            px = default;
            state = stateTick = 0;

            if (w.Length < WxLen)
            {
                return false;
            }

            int o = W1Bd + b * BdW;

            if (w[o] == 0)
            {
                return false;
            }

            state = w[o];
            stateTick = w[o + 1];
            px = new Vector2(w[o + 2], w[o + 3]);
            return true;
        }
        // ---- round 15: etc_56 maplineattack 109120799 (ARG uid 0, target -1, mode 0, type 0, immediate_attack 0, angle) -- p1-icewind-dump2.txt:
        //  Ready (Thunder 5 frames, 1140 ms) -> immediate_attack 0 -> Loop (CHECK TIME 10000 -> Attack); etc_56 f23 -> Attack (14 frames, frame 1 at
        //  1008 ms for 330 ms): CHECK RECT INTERSECTION TO DAMAGEBOX RECT 1500 x 45 along the angle, once per player, Line_rain 200 (atk.atk).
        //  etc_56 counter / etc_57 -> ForceEnd. 프로젝트 해석 (p): POS x is facing-relative, the angle is mirrored when the boss faces left, the rect
        //  test uses the player position (+/- 10 px).
        public const int W2L = W1R + W1RLen,
            W2LLen = 41,
            WLineN = 8,
            WLineW = 5,
            WLineReadyMs = 1140,
            WLineHitMs = 1008,
            WLineHitLenMs = 330,
            WLineLoopMs = 10000,
            WLineAttackLen = 2328;
        public const float WLineBonus = 200f;

        public static void InitW2LSlots(int[] a)
        {
            for (int k = 0; k < WLineN; k++)
            {
                a[W2L + k * WLineW + 3] = -1;
            }

            a[W2L + WLineN * WLineW] = -1;
        }

        void W2LineCreate(float dx, float dy, int angle)
        {
            var w = NabelP1Wx;

            for (int k = 0; k < WLineN; k++)
            {
                int o = W2L + k * WLineW;

                if (w[o + 3] >= 0)
                {
                    continue;
                }

                w[o] = (int)Math.Round(BossPx + dx * NabelBossFacing);
                w[o + 1] = (int)Math.Round(BossPy + dy);
                w[o + 2] = NabelBossFacing > 0 ? angle : 180 - angle;
                w[o + 3] = TickIndex;
                w[o + 4] = -1;
                Emit("NabelW2Line", Map(w[o], w[o + 1]), k, -1);
                return;
            }
        }

        int WRr(int a, int b) => a <= b ? a + (int)(NextRandom() % (uint)(b - a + 1)) : b + (int)(NextRandom() % (uint)(a - b + 1));

        void W2LinesAttack()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < WLineN; k++)
            {
                int o = W2L + k * WLineW;

                if (w[o + 3] >= 0 && w[o + 4] < 0)
                {
                    w[o + 4] = TickIndex;
                }
            }

            w[W2L + WLineN * WLineW] = 0;
        }

        void W2LinesEnd()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < WLineN; k++)
            {
                w[W2L + k * WLineW + 3] = -1;
            }
        }

        public bool NabelW2LineAt(int k, float tick, out Vector2 px, out int angle, out float readyAge, out float attackAge)
        {
            var w = NabelP1Wx;
            px = default;
            angle = 0;
            readyAge = attackAge = -1;

            if (w.Length < WxLen)
            {
                return false;
            }

            int o = W2L + k * WLineW;

            if (w[o + 3] < 0)
            {
                return false;
            }

            px = new Vector2(w[o], w[o + 1]);
            angle = w[o + 2];
            readyAge = (tick - w[o + 3]) / 60f;
            attackAge = w[o + 4] < 0 ? -1 : (tick - w[o + 4]) / 60f;
            return true;
        }

        void UpdateW2Lines()
        {
            var w = NabelP1Wx;
            int mask = W2L + WLineN * WLineW;

            for (int k = 0; k < WLineN; k++)
            {
                int o = W2L + k * WLineW;

                if (w[o + 3] < 0)
                {
                    continue;
                }

                if (w[o + 4] < 0 && TickIndex >= w[o + 3] + MsTicksI(WLineReadyMs + WLineLoopMs))
                {
                    w[o + 4] = TickIndex; // Loop CHECK TIME 10000 -> Attack
                }

                if (w[o + 4] < 0)
                {
                    continue;
                }

                int ms = WMs(w[o + 4]);

                if (ms >= WLineHitMs && ms < WLineHitMs + WLineHitLenMs)
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!SmAlive(p) || p.Id < 0 || p.Id > 3)
                        {
                            continue;
                        }

                        int bit = 1 << (k * 4 + p.Id);

                        if ((w[mask] & bit) != 0)
                        {
                            continue;
                        }

                        if (!ProtoSlashRules.ScreenRectHits(
                            w[o],
                            w[o + 1],
                            w[o + 2],
                            1,
                            1500,
                            45,
                            NabelArena.Px(p.Position.x),
                            NabelArena.Py(p.Position.y),
                            10,
                            10))
                        {
                            continue;
                        }

                        w[mask] |= bit;
                        SmHit(p, WLineBonus, NabelW2Tag, true, 0);
                    }
                }

                if (ms >= WLineAttackLen)
                {
                    w[o + 3] = -1;
                }
            }
        }
    }
}
