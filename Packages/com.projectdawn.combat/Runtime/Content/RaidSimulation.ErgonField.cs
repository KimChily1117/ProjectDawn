#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 p1done -- MP4 (불변의 본질) field / line hazards and the Escape kinesis rocks (sec-D D5-D8, sec-E 2-4;
    //  notes Research/ergon-extreme-20261211/p1done/P1DONE.md). The original data is dump/objects-annotated.txt:
    //   quakeoccupation 109119084 (+ quakeexplosion 109123394) -> the compact table ErgonOcc (only in-bounds tiles survive creation), rows [St, Tick, X8, Y8, Order, Hit, Wait, Act, ExpTick, ExpHit];
    //   moonstonebludger 109119045 (Bludger), quakedelete 109123393 (QuakeDelete), quakesaferotation 109119148 + quaketrigger 109119147
    //     (SafeRotation), quakelinemanager 109119088 (QuakeLineMgr -> quakeshape type 0), stonelinemanager 109119146 (StoneLineMgr ->
    //     lineattacker 109119054, SCALE 0.8), targetlineattacker 109123390 (a Line row aimed at a random player), aircrashrock 109119085
    //     (AirCrash), kinesissmallrock 109119063 (Kinesis -> rockexplosion 109119049 type 0) in ErgonObj.
    //  PROJECT RULES / readings (P1DONE.md):
    //   - a 4-value ATTACK CIRCLE [x y z w] (no depth / height): the foot ellipse w x 0.29 w, height 0..w;
    //   - quakedelete's TELEPORT TARGET 0 0 600 = its own creation point (the delete bands line up with the bludger rows it clears only so);
    //   - quakesaferotation: the trigger angle is the revolution angle (START 60, RPM -5 = +30 deg/s screen counter-clockwise, ZERO TO RPM
    //     1000 = a linear ramp, stops at time - 2000); the ELLIPSE_RATE 82 / getAngle(.., 1) conversion is 미확인 (the band angle = theta);
    //   - stonelinemanager's [SCALE] 0.8 scales the lineattacker hit width (as the stage 2 [SCALE] rule);
    //   - targetlineattacker = the lineattacker sweep (delay - 200 start, PROJECT RULE of stage 1) with the world angle to its player;
    //   - CREATE PASSIVEOBJECT CIRCLE = the Bakal reading (BkCircle: A_i = trunc(i 360 / n) + start, trunc(cos A D), trunc(sin A D 0.29),
    //     MOVABLE POS ONLY skips points outside the c:map rect).
    public static partial class ErgonObjRules
    {
        public const int Bludger = 30, QuakeDelete = 31, SafeRotation = 32, QuakeLineMgr = 33, StoneLineMgr = 34, AirCrash = 35, Kinesis = 36;
        // aircrashrock states (Cur): Basic (1990 ms) -> custom 0 Loop; custom 2 Explosion (f0-5 hits, f20 = 1000 DESTROY); custom 3 End (f20 DESTROY)
        public const int AcBasic = 0, AcLoop = 1, AcExplosion = 2, AcEnd = 3;
        public const float BonusOccupation = 100, BonusOccExplosion = 300, BonusAirCrash = 550;
    }

    public static class ErgonOccRules
    {
        public const int Cap = 512, Stride = 10;
        public const int St = 0, Tick = 1, X8 = 2, Y8 = 3, Order = 4, Hit = 5, Wait = 6, Act = 7, ExpTick = 8, ExpHit = 9;
        // quakeoccupation actions: basic, etc 0 Start, 1 Loop, 2 End, 3 Disable, 4 Enable (St = action + 2; 1 = basic, 0 = free)
        public const int Basic = 1, Start = 2, Loop = 3, End = 4, Disable = 5, Enable = 6;
        public static int OfEtc(int etc) => etc + 2;
        // Start.ani f2 = 300 (quakeexplosion + Loop), Loop CHECK TIME 500 reset, End / quakeexplosion ATTACK CIRCLE f0-2 (0..150), End f14 = 700
        //  DESTROY, Enable f1 = 300 -> Loop, basic ON SET: another non-basic occupation within 70 -> DESTROY
        public const int StartLoopMs = 300, LoopResetMs = 500, ExpHitMs = 150, EndMs = 700, EnableLoopMs = 300, ExpShowMs = 750, SameSpot = 70;
    }

    public partial class RaidSimulation
    {
        public int[] ErgonOcc = new int[ErgonOccRules.Cap * ErgonOccRules.Stride];

        public int ErgonOccLiveCount()
        {
            int n = 0;

            for (int i = 0; i < ErgonOccRules.Cap; i++)
            {
                if (ErgonOcc[i * ErgonOccRules.Stride] != 0)
                {
                    n++;
                }
            }

            return n;
        }

        // checkpoint packing: [row index, Stride values] per live row (snapshot v121)
        public int[] ErgonOccPacked()
        {
            int w = ErgonOccRules.Stride + 1, k = 0;
            var r = new int[ErgonOccLiveCount() * w];

            for (int i = 0; i < ErgonOccRules.Cap; i++)
            {
                int b = i * ErgonOccRules.Stride;

                if (ErgonOcc[b] == 0)
                {
                    continue;
                }

                r[k++] = i;
                Array.Copy(ErgonOcc, b, r, k, ErgonOccRules.Stride);
                k += ErgonOccRules.Stride;
            }

            return r;
        }

        public static int[] ErgonOccUnpack(int[] packed)
        {
            var o = new int[ErgonOccRules.Cap * ErgonOccRules.Stride];
            int w = ErgonOccRules.Stride + 1;

            if (packed == null)
            {
                return o;
            }

            for (int k = 0; k + w <= packed.Length; k += w)
            {
                int i = packed[k];

                if (i >= 0 && i < ErgonOccRules.Cap)
                {
                    Array.Copy(packed, k + 1, o, i * ErgonOccRules.Stride, ErgonOccRules.Stride);
                }
            }

            return o;
        }

        // ---- occupation row access (also read by the client presenter) ----
        public int ErgonOccState(int i) => ErgonOcc[i * ErgonOccRules.Stride];
        public float ErgonOccX(int i) => ErgonOcc[i * ErgonOccRules.Stride + ErgonOccRules.X8] / 8f;
        public float ErgonOccY(int i) => ErgonOcc[i * ErgonOccRules.Stride + ErgonOccRules.Y8] / 8f;
        public float ErgonOccStateMs(int i) => (TickIndex - ErgonOcc[i * ErgonOccRules.Stride + ErgonOccRules.Tick]) * 1000f / 60f;

        // ms since the quakeexplosion / End burst started, -1 none
        public float ErgonOccExpMs(int i)
        {
            int t = ErgonOcc[i * ErgonOccRules.Stride + ErgonOccRules.ExpTick];
            return t <= 0 ? -1f : (TickIndex - t) * 1000f / 60f;
        }

        void ClearErgonOcc() => Array.Clear(ErgonOcc, 0, ErgonOcc.Length);

        void ErgonOccSet(int i, int state)
        {
            int b = i * ErgonOccRules.Stride;
            ErgonOcc[b + ErgonOccRules.St] = state;
            ErgonOcc[b + ErgonOccRules.Tick] = TickIndex;
            ErgonOcc[b + ErgonOccRules.Hit] = 0;

            if (state == ErgonOccRules.End || state == ErgonOccRules.Loop && ErgonOcc[b + ErgonOccRules.ExpTick] == 0)
            {
                ErgonOcc[b + ErgonOccRules.ExpTick] = TickIndex; // End's own CIRCLE / Start f2's quakeexplosion 109123394
                ErgonOcc[b + ErgonOccRules.ExpHit] = 0;
            }
        }

        // quakeoccupation ON SET (basic): DESTROY when another non-basic occupation is within 70
        int ErgonOccSpawn(float x, float y, int order)
        {
            // PROJECT RULE: use the same map bounds for MOVABLE POS ONLY as the
            // radial wave below. A generator begins outside the room and travels in.
            if (x < ErgonRules.MapXStart || x > ErgonRules.MapXEnd || y < ErgonRules.MapYStart || y > ErgonRules.MapYEnd)
                return -1;

            for (int j = 0; j < ErgonOccRules.Cap; j++)
            {
                int st = ErgonOccState(j);

                if (st > ErgonOccRules.Basic && ErgonEngineDistance(ErgonOccX(j) - x, ErgonOccY(j) - y) < ErgonOccRules.SameSpot)
                {
                    return -1;
                }
            }

            for (int i = 0; i < ErgonOccRules.Cap; i++)
            {
                int b = i * ErgonOccRules.Stride;

                if (ErgonOcc[b] != 0)
                {
                    continue;
                }

                Array.Clear(ErgonOcc, b, ErgonOccRules.Stride);
                ErgonOcc[b + ErgonOccRules.St] = ErgonOccRules.Basic;
                ErgonOcc[b + ErgonOccRules.Tick] = TickIndex;
                ErgonOcc[b + ErgonOccRules.X8] = (int)Math.Round(x * 8);
                ErgonOcc[b + ErgonOccRules.Y8] = (int)Math.Round(y * 8);
                ErgonOcc[b + ErgonOccRules.Order] = order;
                ErgonOcc[b + ErgonOccRules.Wait] = ErRr(0, 100); // basic CHECK TIME EX rr(0, 100) -> Start
                ErgonOcc[b + ErgonOccRules.Act] = ErgonAiVar[ErgonRules.VAct];
                return i;
            }

            ErgonAiVar[ErgonRules.VObjDropped]++;
            return -1;
        }

        void ErgonOccHit(int i, int maskField, PlayerState p, float bonus, string tag)
        {
            int b = i * ErgonOccRules.Stride, bit = 1 << (p.Id & 31);

            if ((ErgonOcc[b + maskField] & bit) != 0)
            {
                return;
            }

            ErgonOcc[b + maskField] |= bit;
            ErgonAiVar[ErgonRules.VLastHits]++;
            DragonHit(p, bonus, tag, ErgonOcc[b + ErgonOccRules.Act]);
        }

        // a 4-value ATTACK CIRCLE [x y z w] at (cx, cy): PROJECT RULE (header)
        bool ErgonCircle4Hits(PlayerState p, float cx, float cy, float bx, float bw) => ErgonBoxHits(p, cx, cy, bx, bx * ErgonRules.Rate, 0, bw, bw * ErgonRules.Rate, bw, 1f, 1);

        void UpdateErgonOcc()
        {
            double step = 1000.0 / 60.0;

            for (int i = 0; i < ErgonOccRules.Cap; i++)
            {
                int b = i * ErgonOccRules.Stride, st = ErgonOcc[b];

                if (st == 0)
                {
                    continue;
                }

                double ms = (TickIndex - ErgonOcc[b + ErgonOccRules.Tick]) * step, pms = ms - step;
                float x = ErgonOcc[b + ErgonOccRules.X8] / 8f, y = ErgonOcc[b + ErgonOccRules.Y8] / 8f;

                // the burst (quakeexplosion / End): CIRCLE [-50 -15 0 100] f0-2, bonus 300 (QuakeExplosion.atk)
                if (ErgonOcc[b + ErgonOccRules.ExpTick] > 0)
                {
                    double ems = (TickIndex - ErgonOcc[b + ErgonOccRules.ExpTick]) * step;

                    if (ems < ErgonOccRules.ExpHitMs)
                    {
                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && ErgonCircle4Hits(p, x, y, -50, 100))
                            {
                                ErgonOccHit(i, ErgonOccRules.ExpHit, p, ErgonObjRules.BonusOccExplosion, "ErgonOccExplosion");
                            }
                        }
                    }
                    else if (ems >= ErgonOccRules.ExpShowMs && st != ErgonOccRules.End)
                    {
                        ErgonOcc[b + ErgonOccRules.ExpTick] = -1; // drawn out; -1 keeps "already burst once"
                    }
                }

                switch (st)
                {
                    case ErgonOccRules.Basic:
                        if (ms >= ErgonOcc[b + ErgonOccRules.Wait])
                        {
                            ErgonOccSet(i, ErgonOccRules.Start);
                        }

                        break;
                    case ErgonOccRules.Start:
                        if (ms >= ErgonOccRules.StartLoopMs)
                        {
                            ErgonOcc[b + ErgonOccRules.ExpTick] = 0; // every Start makes a new quakeexplosion (MP4_5 T7 / T8 restarts too)
                            ErgonOccSet(i, ErgonOccRules.Loop);
                        }

                        break;
                    case ErgonOccRules.Enable:
                        if (ms >= ErgonOccRules.EnableLoopMs)
                        {
                            ErgonOcc[b + ErgonOccRules.St] = ErgonOccRules.Loop; // Enable f1 -> Loop (no new quakeexplosion)
                            ErgonOcc[b + ErgonOccRules.Tick] = TickIndex;
                            ErgonOcc[b + ErgonOccRules.Hit] = 0;
                        }

                        break;
                    case ErgonOccRules.Loop:
                        if ((int)(ms / ErgonOccRules.LoopResetMs) != (int)(Math.Max(0, pms) / ErgonOccRules.LoopResetMs))
                        {
                            ErgonOcc[b + ErgonOccRules.Hit] = 0; // CHECK TIME 500 LAST ATTACKSUCCESSES RESET
                        }

                        foreach (var p in Players)
                        {
                            if (!ErgonCanHit(p) || ErgonPz(p) >= 5)
                            {
                                continue;
                            }

                            var q = ErgonPx(p.Position);

                            if (ErgonEngineDistance(q.x - x, q.y - y) <= 100) // DISTANCE <= 100, QuakeOccupation.atk bonus 100
                            {
                                ErgonOccHit(i, ErgonOccRules.Hit, p, ErgonObjRules.BonusOccupation, "ErgonOccupation");
                            }
                        }

                        break;
                    case ErgonOccRules.End:
                        if (ms >= ErgonOccRules.EndMs)
                        {
                            Array.Clear(ErgonOcc, b, ErgonOccRules.Stride);
                        }

                        break;
                }
            }
        }

        // SET CUSTOM ACTION n on occupation i
        void ErgonOccEtc(int i, int etc)
        {
            int st = ErgonOccRules.OfEtc(etc);

            if (st == ErgonOccRules.Start)
            {
                ErgonOcc[i * ErgonOccRules.Stride + ErgonOccRules.ExpTick] = 0;
            }

            ErgonOccSet(i, st);
        }

        // ---------------- ErgonObj kinds 30-36 ----------------
        bool ErgonObjStep4(int i, int k, double ms, double pms, float x, float y)
        {
            switch (k)
            {
                case ErgonObjRules.Bludger: ErgonBludgerStep(i, ms, pms, x, y); return true;
                case ErgonObjRules.QuakeDelete: ErgonQuakeDeleteStep(i, ms, pms, x, y); return true;
                case ErgonObjRules.SafeRotation: ErgonSafeRotationStep(i, ms, pms, x, y); return true;
                case ErgonObjRules.QuakeLineMgr:
                case ErgonObjRules.StoneLineMgr: ErgonLineMgrStep(i, k, ms, pms, x, y); return true;
                case ErgonObjRules.AirCrash: ErgonAirCrashStep(i); return true;
                case ErgonObjRules.Kinesis: ErgonKinesisStep(i, ms, pms, x, y); return true;
                default: return ErgonObjStepP2(i, k, ms, pms, x, y); // 2026-12-12 phase-2 kinds 40-47 (RaidSimulation.ErgonP2Objects.cs)
            }
        }

        // ---- moonstonebludger (P0 action_index 0 CreateColumn / 1 CreateRow, P1 angle, P2 order_id; Cnt = create_count from -5, Aux = the
        //  80 ms creations done): ON SET creates, CHECK TIME 80 count++ + create 3, from 1000 every 100 the bounds test DESTROY ----
        int ErgonSpawnBludger(float x, float y, int dir, int actionIndex, int order)
        {
            int i = ErgonSpawn(ErgonObjRules.Bludger, x, y, dir, actionIndex, 0, order);

            if (i >= 0)
            {
                EfSet(i, ErgonObjRules.Cnt, -5);
                ErgonBludgerCreate(i, x, y, dir);
            }

            return i;
        }

        void ErgonBludgerCreate(int i, float x, float y, int dir)
        {
            int count = Ef(i, ErgonObjRules.Cnt), order = (int)ErgonObjP(i, 2);

            if ((int)ErgonObjP(i, 0) == 0)
            {
                for (int r = -1; r <= 1; r++)
                {
                    ErgonOccSpawn(x + dir * (count * 150 + ErRr(-10, 10)), y + r * 50, order); // POS (count x_size + rr(-10, 10), -y_size / 0 / y_size)
                }
            }
            else
            {
                for (int c = -1; c <= 1; c++)
                {
                    ErgonOccSpawn(x + dir * c * 150, y + count * 50 * dir + ErRr(-10, 10), order); // POS (-x_size / 0 / x_size, count y_size dir + rr)
                }
            }
        }

        void ErgonBludgerStep(int i, double ms, double pms, float x, float y)
        {
            int dir = ErgonObjDir(i);

            while (Ef(i, ErgonObjRules.Aux) < (int)(ms / 80))
            {
                EfSet(i, ErgonObjRules.Aux, Ef(i, ErgonObjRules.Aux) + 1);
                EfSet(i, ErgonObjRules.Cnt, Ef(i, ErgonObjRules.Cnt) + 1);
                ErgonBludgerCreate(i, x, y, dir);
            }

            if (ms >= 1100 && (int)((ms - 1000) / 100) != (int)((Math.Max(1000, pms) - 1000) / 100))
            {
                int count = Ef(i, ErgonObjRules.Cnt);
                bool column = (int)ErgonObjP(i, 0) == 0;
                float at = column ? count * 150 * dir + x : count * 50 * dir + y;
                float lo = column ? ErgonRules.MapXStart : ErgonRules.MapYStart, hi = column ? ErgonRules.MapXEnd : ErgonRules.MapYEnd;

                if (at < lo || at >= hi)
                {
                    ErgonKill(i);
                }
            }
        }

        // ---- quakedelete (P0 columnrow_type, P1 order_id; Cnt = create_count): falls z 600 over f0-2 (1080), from f2 every 150 the same-order
        //  Loop occupations inside the band -> End and count++, f12 = 2830 DESTROY; warning BOX TIME 1000 POST 200 ----
        public const int ErgonQuakeDeleteLandMs = 1080, ErgonQuakeDeleteEndMs = 2830;

        // PROJECT RULE: only mark the inner passage after the end explosions have stopped.
        // A different order can still occupy this spot. Check all rows, not the deletion timer.
        public const float ErgonPassageHalfX = 125, ErgonPassageHalfY = 55;
        public bool ErgonPassageOpen(float x, float y)
        {
            for (int j = 0; j < ErgonOccRules.Cap; ++j)
            {
                int st = ErgonOccState(j);
                if (st == 0) continue;
                float dx = Math.Abs(ErgonOccX(j) - x) - ErgonPassageHalfX;
                float dy = Math.Abs(ErgonOccY(j) - y) - ErgonPassageHalfY;
                if (dx > 101 || dy > 31) continue;
                float burst = ErgonOccExpMs(j);
                if (burst >= 0 && burst < ErgonOccRules.ExpHitMs) return false;
                if (st != ErgonOccRules.End && st != ErgonOccRules.Disable &&
                    ErgonEngineDistance(Math.Max(0, dx), Math.Max(0, dy)) <= 100) return false;
            }
            return true;
        }

        void ErgonQuakeDeleteStep(int i, double ms, double pms, float x, float y)
        {
            if (ms >= ErgonQuakeDeleteEndMs)
            {
                ErgonKill(i);
                return;
            }

            if (ms < ErgonQuakeDeleteLandMs + 150 || (int)((ms - ErgonQuakeDeleteLandMs) / 150) == (int)((pms - ErgonQuakeDeleteLandMs) / 150))
            {
                return;
            }

            int type = (int)ErgonObjP(i, 0), order = (int)ErgonObjP(i, 1), count = Ef(i, ErgonObjRules.Cnt);
            // PROJECT RULE: advance once per pulse even on an empty filter. Test
            // the current width before incrementing. The last 1000ms hold belongs
            // to frame 11, so the outer edges are still processed during the hold.
            int sweep = count;
            for (int j = 0; j < ErgonOccRules.Cap; j++)
            {
                int b = j * ErgonOccRules.Stride;

                if (ErgonOcc[b] != ErgonOccRules.Loop || ErgonOcc[b + ErgonOccRules.Order] != order)
                {
                    continue;
                }

                float dx = Math.Abs(ErgonOccX(j) - x), dy = Math.Abs(ErgonOccY(j) - y);

                if (type == 0 ? dx <= sweep * 250 && dy <= 100 : dx <= 250 && dy <= sweep * 100)
                {
                    ErgonOccEtc(j, 2);
                }
            }
            EfSet(i, ErgonObjRules.Cnt, count + 1);
        }

        // ---- quakesaferotation (P0 time): quaketrigger revolution angle, the green BOX 3000 x 350, every 100 IMMEDIATE Loop occupations in the
        //  RECT 3000 x 400 -> Disable, Disable outside -> Enable; DESTROY at time ----
        public static float ErgonSafeRotationAngle(double ms, float time)
        {
            double t = Math.Min(ms, Math.Max(0, time - 2000)) / 1000.0; // SET USE REVOLUTION 0 at time - 2000
            double turned = t < 1 ? 30.0 * t * t * .5 : 15.0 + 30.0 * (t - 1);
            return (float)((60.0 + turned) % 360.0);
        }

        public static bool ErgonInBand(float dx, float dy, float angle, float length, float width)
        {
            double a = angle * Math.PI / 180.0, ex = dx, ey = -dy / ErgonRules.Rate;
            double along = ex * Math.Cos(a) + ey * Math.Sin(a), cross = -ex * Math.Sin(a) + ey * Math.Cos(a);
            return Math.Abs(along) <= length * .5 && Math.Abs(cross) <= width * .5;
        }

        void ErgonSafeRotationStep(int i, double ms, double pms, float x, float y)
        {
            float time = ErgonObjP(i, 0);

            if (ms >= time)
            {
                ErgonKill(i);
                return;
            }

            if ((int)(ms / 100) == (int)(pms / 100) && pms >= 0)
            {
                return;
            }

            float angle = ErgonSafeRotationAngle(ms, time);
            EfSet(i, ErgonObjRules.Cur, (int)Math.Round(angle * 100));

            for (int j = 0; j < ErgonOccRules.Cap; j++)
            {
                int st = ErgonOccState(j);

                if (st != ErgonOccRules.Loop && st != ErgonOccRules.Disable)
                {
                    continue;
                }

                bool inside = ErgonInBand(ErgonOccX(j) - x, ErgonOccY(j) - y, angle, 3000, 400);

                if (st == ErgonOccRules.Loop && inside)
                {
                    ErgonOccEtc(j, 3);
                }
                else if (st == ErgonOccRules.Disable && !inside)
                {
                    ErgonOccEtc(j, 4);
                }
            }
        }

        // ---- quakelinemanager / stonelinemanager (P0 angle, P1 warning_delay, P2 check_time, P3 attack_angle, P4 term, P5 distance, P6 size;
        //  Cur = current_distance): ON SET create, every check_time cd += term then (stone: only while distance > |cd|) create; distance <= |cd|
        //  DESTROY. Positions are literal (cd cos a, cd sin a) map px ----
        int ErgonSpawnLineMgr(int kind, float x, float y, float angle, float wd, float check, float attackAngle, float term, float distance, float size)
        {
            int i = ErgonSpawn(kind, x, y, 1, angle, wd, check, attackAngle, term, distance, size);

            if (i >= 0)
            {
                ErgonLineMgrCreate(i, kind, x, y, 0);
            }

            return i;
        }

        void ErgonLineMgrCreate(int i, int kind, float x, float y, float cd)
        {
            double a = ErgonObjP(i, 0) * Math.PI / 180.0;
            float px = x + cd * (float)Math.Cos(a), py = y + cd * (float)Math.Sin(a);

            if (kind == ErgonObjRules.QuakeLineMgr)
            {
                ErgonSpawnQuake(px, py, 0, 100, 1, ErgonObjP(i, 3), 50, 15, ErgonObjP(i, 1), 800); // ARG 0 100 1 attack_angle 50 15 wd 800
            }
            else
            {
                ErgonSpawn(ErgonObjRules.Line, px, py, 1, 1800, ErgonObjP(i, 6), ErgonObjP(i, 3), ErgonObjP(i, 1), 30, 100, .8f); // ARG 1800 size aa wd 30 100, SCALE .8
            }
        }

        void ErgonLineMgrStep(int i, int kind, double ms, double pms, float x, float y)
        {
            float check = Math.Max(1, ErgonObjP(i, 2)), term = ErgonObjP(i, 4), distance = ErgonObjP(i, 5);

            if ((int)(ms / check) != (int)(Math.Max(0, pms) / check))
            {
                float cd = Ef(i, ErgonObjRules.Cur) / 100f + term;
                EfSet(i, ErgonObjRules.Cur, (int)Math.Round(cd * 100));

                if (kind == ErgonObjRules.QuakeLineMgr || distance > Math.Abs(cd))
                {
                    ErgonLineMgrCreate(i, kind, x, y, cd);
                }
            }

            if (distance <= Math.Abs(Ef(i, ErgonObjRules.Cur) / 100f))
            {
                ErgonKill(i);
            }
        }

        // ---- targetlineattacker: a random player, angle getAngle(me, target, dir); distance 3000, distance_y 100, delay 1400, time 30, deltapos 100 ----
        void ErgonSpawnTargetLine(float x, float y)
        {
            int n = 0;

            foreach (var p in Players)
            {
                if (ErgonCanHit(p))
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return;
            }

            int pick = (int)(NextRandom() % (uint)n);

            foreach (var p in Players)
            {
                if (ErgonCanHit(p) && pick-- == 0)
                {
                    var q = ErgonPx(p.Position);
                    ErgonSpawn(ErgonObjRules.Line, x, y, 1, 3000, 100, ErgonEngineAngle(q.x - x, q.y - y), 1400, 30, 100);
                    return;
                }
            }
        }

        // ---- aircrashrock (Cur state, Aux state tick): Basic 1990 -> Loop; custom 2 Explosion f0-5 (0..300) every player (no area test,
        //  LAST ATTACKSUCCESSES RESET every frame = 50 ms), bonus 550 (AirCrashRock.atk); custom 2 / 3 f20 = 1000 DESTROY ----
        int ErgonSpawnAirCrash(float x, float y)
        {
            int i = ErgonSpawn(ErgonObjRules.AirCrash, x, y, ErgonFacing);

            if (i >= 0)
            {
                ErgonRowState(i, ErgonObjRules.Cur, ErgonObjRules.AcBasic);
            }

            return i;
        }

        void ErgonAirCrashSet(int i, int state)
        {
            ErgonRowState(i, ErgonObjRules.Cur, state);
            EfSet(i, ErgonObjRules.Hit, 0);
            EfSet(i, ErgonObjRules.Cnt, -1);
        }

        void ErgonAirCrashStep(int i)
        {
            int st = Ef(i, ErgonObjRules.Cur);
            double s = ErgonRowStateMs(i);

            if (st == ErgonObjRules.AcBasic && s >= 1990)
            {
                ErgonAirCrashSet(i, ErgonObjRules.AcLoop);
            }
            else if (st == ErgonObjRules.AcExplosion)
            {
                if (s < 300)
                {
                    int frame = (int)(s / 50);

                    if (frame != Ef(i, ErgonObjRules.Cnt))
                    {
                        EfSet(i, ErgonObjRules.Cnt, frame);
                        EfSet(i, ErgonObjRules.Hit, 0); // FRAME SET 0-5: LAST ATTACKSUCCESSES RESET
                    }

                    foreach (var p in Players)
                    {
                        if (ErgonCanHit(p))
                        {
                            ErgonObjHit(i, p, ErgonObjRules.BonusAirCrash, "ErgonAirCrash");
                        }
                    }
                }
                else if (s >= 1000)
                {
                    ErgonKill(i);
                }
            }
            else if (st == ErgonObjRules.AcEnd && s >= 1000)
            {
                ErgonKill(i);
            }
        }

        // ---- kinesissmallrock (P0 distance, P1 waiting_delay, P2 shooting_angle; Cur state 0 Basic / 1 Rise / 2 Loop / 3 Back, Aux tick):
        //  Basic CHECK TIME EX waiting_delay -> Rise (riseexplosion type 0 at the spot, the rock to (d cos a, z d sin a) over f0-1 = 200) f2 = 400
        //  -> Loop (warning CIRCLE 100 at the spot TIME 1200 POST 200) CHECK TIME 1000 -> Back (back over f0-1 = 300) f2 = 500 rockexplosion
        //  109119049 type 0 at the spot, f3 = 580 DESTROY ----
        public const int KinesisRiseMs = 400, KinesisLoopMs = 1000, KinesisBackBoomMs = 500, KinesisBackEndMs = 580;

        void ErgonSpawnKinesis(float x, float y, int dir, float distance, float wait)
        {
            int i = ErgonSpawn(ErgonObjRules.Kinesis, x, y, dir, distance, wait, ErLr(55, 145)); // RANDOM_ANGLE legacyRandom(55, 145)

            if (i >= 0)
            {
                ErgonRowState(i, ErgonObjRules.Cur, 0);
            }
        }

        void ErgonKinesisStep(int i, double ms, double pms, float x, float y)
        {
            int st = Ef(i, ErgonObjRules.Cur);
            double s = ErgonRowStateMs(i);

            if (st == 0 && s >= ErgonObjP(i, 1))
            {
                ErgonRowState(i, ErgonObjRules.Cur, 1);
            }
            else if (st == 1 && s >= KinesisRiseMs)
            {
                ErgonRowState(i, ErgonObjRules.Cur, 2);
            }
            else if (st == 2 && s >= KinesisLoopMs)
            {
                ErgonRowState(i, ErgonObjRules.Cur, 3);
            }
            else if (st == 3)
            {
                if (ErgonRowAt(i, KinesisBackBoomMs))
                {
                    ErgonSpawnBoom(x, y, 0, 1f);
                }

                if (s >= KinesisBackEndMs)
                {
                    ErgonKill(i);
                }
            }
        }

        // ---- CREATE PASSIVEOBJECT CIRCLE helper (PROJECT RULE in the header) ----
        delegate void ErgonAtPoint(float x, float y);

        void ErgonCircle(float cx, float cy, int n, float dist, float start, ErgonAtPoint make)
        {
            for (int k = 0; k < n; k++)
            {
                double a = ((int)(k * 360.0 / n) + start) * Math.PI / 180.0;
                float x = cx + (int)Math.Truncate(Math.Cos(a) * dist), y = cy + (int)Math.Truncate(Math.Sin(a) * dist * ErgonRules.Rate);

                if (x < ErgonRules.MapXStart || x > ErgonRules.MapXEnd || y < ErgonRules.MapYStart || y > ErgonRules.MapYEnd)
                {
                    continue; // MOVABLE POS ONLY
                }

                make(x, y);
            }
        }

        // ---------------- MP4 act hooks (called from ErgonActEnter3 / ErgonActStep3, RaidSimulation.ErgonMains.cs) ----------------
        void ErgonMp4Enter(int id)
        {
            var v = ErgonAiVar;

            switch (id)
            {
                case ErgonRules.ActMP4_2: // f0 B0 / B2: two quakedeletes ARG (0, 0) at z 500
                    ErgonSpawn(ErgonObjRules.QuakeDelete, ErgonRules.MapXCenter + ErRr(-300, 300), ErgonRules.MapYStart + 50, 1, 0, 0);
                    ErgonSpawn(ErgonObjRules.QuakeDelete, ErgonRules.MapXCenter + ErRr(-300, 300), ErgonRules.MapYEnd - 50, 1, 0, 0);
                    break;
                case ErgonRules.ActMP4_3: // f0 B1: CreateRow bludgers ARG (1, 0, 2)
                    ErgonSpawnBludger(ErgonRules.MapXStart + 250, ErgonRules.MapYStart, 1, 1, 2);
                    ErgonSpawnBludger(ErgonRules.MapXEnd - 250, ErgonRules.MapYEnd, -1, 1, 2);
                    break;
                case ErgonRules.ActMP4_4:
                    v[ErgonRules.VMp4Dist] = 1500; // T0 f0 INIT o:main_pattern_4_distance
                    break;
                case ErgonRules.ActMP4_5: // T0 ON SET: quakesaferotation ARG 12000 at the boss
                {
                    var s = ErgonBossPx;
                    ErgonSpawn(ErgonObjRules.SafeRotation, s.x, s.y, 1, 12000);
                    v[ErgonRules.VTlCount] = 0;
                    break;
                }
                case ErgonRules.ActMP4Groggy: // T4 ON SET: every aircrashrock -> custom 3 End
                    for (int j = 0; j < ErgonObjRules.Cap; j++)
                    {
                        if (ErgonObjKind(j) == ErgonObjRules.AirCrash)
                        {
                            ErgonAirCrashSet(j, ErgonObjRules.AcEnd);
                        }
                    }

                    break;
            }
        }

        void ErgonMp4Step(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            float cx = ErgonRules.MapXCenter, cy = ErgonRules.MapYCenter;

            switch (id)
            {
                case ErgonRules.ActMP4:
                    if (ErFrame(d, 9, e, pe)) // f9 B?: CreateColumn bludgers ARG (0, 0, 0)
                    {
                        ErgonSpawnBludger(ErgonRules.MapXStart, ErgonRules.MapYStart + 50, 1, 0, 0);
                        ErgonSpawnBludger(ErgonRules.MapXEnd, ErgonRules.MapYEnd - 50, -1, 0, 0);
                    }

                    break;
                case ErgonRules.ActMP4_2:
                    if (ErFrame(d, 10, e, pe)) // ARG (0, 0, 1)
                    {
                        ErgonSpawnBludger(cx + 50, cy, 1, 0, 1);
                        ErgonSpawnBludger(cx - 50, cy, -1, 0, 1);
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        ErgonSpawnLineMgr(ErgonObjRules.StoneLineMgr, cx, ErgonRules.MapYStart, 0, 2500, 240, -90, 150, 400, 150);
                    }

                    if (ErFrame(d, 16, e, pe))
                    {
                        ErgonSpawnLineMgr(ErgonObjRules.StoneLineMgr, cx - 150, ErgonRules.MapYStart, 0, 2500, 240, -90, -150, 400, 150);
                    }

                    if (ErFrame(d, 42, e, pe))
                    {
                        ErgonSpawn(ErgonObjRules.QuakeDelete, cx + ErRr(-300, 300), cy, 1, 0, 1); // ARG (0, 1)
                    }

                    break;
                case ErgonRules.ActMP4_3:
                    if (ErFrame(d, 5, e, pe))
                    {
                        int pick = ErRr(1, 4); // 60 x randomRangeExcept(1, 5, 2, 3, angle_60_1): 1 / 2 / 4 / 5
                        float a = 60 * (pick >= 3 ? pick + 1 : pick), b = (a + 180) % 360;
                        ErgonQuakeLineMgrAt(cx, cy, 800, a, 150, -200, 500);
                        ErgonQuakeLineMgrAt(cx, cy, 800, b, 150, -200, 500);
                    }

                    if (ErFrame(d, 27, e, pe))
                    {
                        float a = 90 * ErRr(1, 3), b = (a + 180) % 360; // 90 x randomRange(1, 3)
                        ErgonQuakeLineMgrAt(cx, cy, 600, a, 150, -100, 500);
                        ErgonQuakeLineMgrAt(cx, cy, 600, b, 150, -100, 500);
                    }

                    if (ErFrame(d, 60, e, pe))
                    {
                        ErgonQuakeLineMgrAt(cx - 50, cy, 800, 0, 300, -100, 600);
                        ErgonQuakeLineMgrAt(cx - 50, cy, 800, 90, 300, -100, 600);
                        ErgonQuakeLineMgrAt(cx - 50, cy, 800, 180, 300, -100, 700);
                        ErgonQuakeLineMgrAt(cx - 50, cy, 800, 270, 300, -100, 700);
                    }

                    if (ErFrame(d, 74, e, pe)) // ARG (1, 2)
                    {
                        ErgonSpawn(ErgonObjRules.QuakeDelete, ErgonRules.MapXStart + 250, cy, 1, 1, 2);
                        ErgonSpawn(ErgonObjRules.QuakeDelete, ErgonRules.MapXEnd - 250, cy, 1, 1, 2);
                    }

                    break;
                case ErgonRules.ActMP4_4:
                    if (ErPeriodic(d, e, pe, d.Start[7], 60, true, 18) && v[ErgonRules.VMp4Dist] > 400) // T1 f7-18 CHECK TIME EX 60 IMMEDIATE
                    {
                        int dist = Math.Max(300, v[ErgonRules.VMp4Dist] - 100);
                        v[ErgonRules.VMp4Dist] = dist;
                        var s = ErgonBossPx;
                        ErgonCircle(s.x, s.y, dist * 2 / 100, dist, 0, (x, y) => ErgonOccSpawn(x, y, 0));
                    }

                    break;
                case ErgonRules.ActMP4_5:
                    if (ErPeriodic(d, e, pe, d.Start[9], 5000, true, 111)) // T4: a burst of 3 targetlineattackers
                    {
                        v[ErgonRules.VTlCount] = 3;
                        v[ErgonRules.VTlNext] = (int)e;
                    }

                    if (v[ErgonRules.VTlCount] > 0 && e >= v[ErgonRules.VTlNext]) // T5 CHECK TIME EX rr(300, 420) IMMEDIATE at the saferotation
                    {
                        for (int j = 0; j < ErgonObjRules.Cap; j++)
                        {
                            if (ErgonObjKind(j) == ErgonObjRules.SafeRotation)
                            {
                                ErgonSpawnTargetLine(ErgonObjX(j) + ErRr(-300, 300), ErgonObjY(j));
                                break;
                            }
                        }

                        v[ErgonRules.VTlCount]--;
                        v[ErgonRules.VTlNext] = (int)e + ErRr(300, 420);
                    }

                    if (d.FrameAt(e) >= 104 && d.FrameAt(e) <= 116) // T7: the 3 farthest Disable occupations -> Start
                    {
                        var s = ErgonBossPx;

                        for (int n = 0; n < 3; n++)
                        {
                            int best = -1;
                            float bd = -1;

                            for (int j = 0; j < ErgonOccRules.Cap; j++)
                            {
                                if (ErgonOccState(j) == ErgonOccRules.Disable)
                                {
                                    float dd = ErgonEngineDistance(ErgonOccX(j) - s.x, ErgonOccY(j) - s.y);

                                    if (dd > bd)
                                    {
                                        bd = dd;
                                        best = j;
                                    }
                                }
                            }

                            if (best < 0)
                            {
                                break;
                            }

                            ErgonOccEtc(best, 0);
                        }
                    }

                    if (ErFrame(d, 117, e, pe)) // T8: every Disable occupation -> Start
                    {
                        for (int j = 0; j < ErgonOccRules.Cap; j++)
                        {
                            if (ErgonOccState(j) == ErgonOccRules.Disable)
                            {
                                ErgonOccEtc(j, 0);
                            }
                        }
                    }

                    break;
                case ErgonRules.ActMP4_6:
                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonKillKind(ErgonObjRules.SafeRotation); // T13 f6: 109119147 / 109119148 DESTROY
                        v[ErgonRules.VTlNext] = (int)e;
                    }

                    if (d.FrameAt(e) >= 6 && d.FrameAt(e) <= 7 && e >= v[ErgonRules.VTlNext]) // T1 CHECK TIME rr(50, 100): 15 random -> End
                    {
                        v[ErgonRules.VTlNext] = (int)e + ErRr(50, 100);
                        int dist = Math.Max(300, v[ErgonRules.VMp4Dist] + 100);
                        v[ErgonRules.VMp4Dist] = dist;
                        ErgonOccEndRandom(dist, 15);
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonSpawnAirCrash(ErLr((int)cx - 500, (int)cx - 300), ErgonLrDown((int)cy - 10, (int)cy - 30));
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        ErgonSpawnAirCrash(ErLr((int)cx + 300, (int)cx + 500), ErgonLrDown((int)cy - 10, (int)cy - 30));
                    }

                    if (ErFrame(d, 24, e, pe))
                    {
                        ErgonSpawnAirCrash(ErLr((int)cx - 300, (int)cx - 100), ErLr((int)cy - 10, (int)cy + 10));
                    }

                    if (ErFrame(d, 34, e, pe))
                    {
                        ErgonSpawnAirCrash(ErLr((int)cx + 100, (int)cx + 300), ErLr((int)cy - 10, (int)cy + 10));
                    }

                    break;
                case ErgonRules.ActMP4_7:
                    if (ErPeriodic(d, e, pe, d.Start[19], 100, false, 20)) // T2 f19-20 CHECK TIME 100: one random non-Explosion aircrashrock -> custom 2
                    {
                        int n = 0;

                        for (int j = 0; j < ErgonObjRules.Cap; j++)
                        {
                            if (ErgonObjKind(j) == ErgonObjRules.AirCrash && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.AcExplosion)
                            {
                                n++;
                            }
                        }

                        if (n > 0)
                        {
                            int pick = (int)(NextRandom() % (uint)n);

                            for (int j = 0; j < ErgonObjRules.Cap; j++)
                            {
                                if (ErgonObjKind(j) == ErgonObjRules.AirCrash && Ef(j, ErgonObjRules.Cur) != ErgonObjRules.AcExplosion && pick-- == 0)
                                {
                                    ErgonAirCrashSet(j, ErgonObjRules.AcExplosion);
                                    break;
                                }
                            }
                        }
                    }

                    break;
                case ErgonRules.ActEscape:
                    if (ErPeriodic(d, e, pe, d.Start[5], 120, false, 17)) // B5: kinesissmallrock x 6 CIRCLE rr(150, 850), START rr(0, 180)
                    {
                        var s = ErgonBossPx;
                        int dir = ErgonFacing;
                        ErgonCircle(s.x, s.y, 6, ErRr(150, 850), ErRr(0, 180), (x, y) => ErgonSpawnKinesis(x, y, dir, ErRr(45, 55), ErRr(150, 200)));
                    }

                    break;
            }
        }

        void ErgonQuakeLineMgrAt(float cx, float cy, float r, float angle, float check, float term, float distance)
        {
            double a = angle * Math.PI / 180.0;
            ErgonSpawnLineMgr(ErgonObjRules.QuakeLineMgr, cx + r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a), angle, 1400, check, angle - 90, term, distance, 0);
        }

        // MP4_6 T1: GET TARGET RANDOM n among the occupations not in End within DISTANCE <= d of the boss -> custom 2
        void ErgonOccEndRandom(int d, int n)
        {
            var s = ErgonBossPx;
            int count = 0;

            for (int j = 0; j < ErgonOccRules.Cap; j++)
            {
                int st = ErgonOccState(j);

                if (st != 0 && st != ErgonOccRules.End && ErgonEngineDistance(ErgonOccX(j) - s.x, ErgonOccY(j) - s.y) <= d)
                {
                    count++;
                }
            }

            for (int k = 0; k < n && count > 0; k++, count--)
            {
                int pick = (int)(NextRandom() % (uint)count);

                for (int j = 0; j < ErgonOccRules.Cap; j++)
                {
                    int st = ErgonOccState(j);

                    if (st != 0 && st != ErgonOccRules.End && ErgonEngineDistance(ErgonOccX(j) - s.x, ErgonOccY(j) - s.y) <= d && pick-- == 0)
                    {
                        ErgonOccEtc(j, 2);
                        break;
                    }
                }
            }
        }

        // the PROJECT down / lift reactions of the Ergon .atk files (sec-D D8; DamagePlayer applies them like NabelP1GridZone). Bleed / stun /
        //  slow / push have no player state in the sim (not supported, P1DONE.md).
        public static bool ErgonDownLift(string tag, out float lift)
        {
            switch (tag)
            {
                case "ErgonCrashRock": lift = 50; return true; // CrashRock.atk down, lift 50
                case "ErgonWildCrash": // WildCannonCrashRock.atk down, lift 150
                case "ErgonStraightCrash": lift = 150; return true; // straightcrashrock Explosion = [etc attack info] 2 WildCannonCrashRock.atk
                case "ErgonAirCrash": lift = 50; return true; // AirCrashRock.atk down, lift 50
                case "ErgonPillarExplosion": lift = 500; return true; // Pillar Explosion.atk down, lift 500
                case "ErgonEnergy": // bigenergyexplosion .atk down
                case "ErgonEnergyExp": lift = 0; return true; // energyexplosion .atk down
                case "ErgonGiantClaw": // 2026-12-12 p2 giant: GiantAttackerGenerator.atk down, lift 0
                case "ErgonGiantScreen": // 2026-12-12 p2 giant: Screen_Attack.atk down, lift 0
                case "ErgonGiantMist": lift = 0; return true; // 2026-12-12 p2 giant: MoonSlashAttackObject.atk (109119142) down, lift 0
                default: lift = 0; return false;
            }
        }

        // the .atk [hit wav] of each Ergon hit tag (Research/ergon-extreme-20261211/p1done/ergon-sounds.json hitWav): 1 = R_MON_FIRE_HIT
        //  (quakeoccupation / quakeexplosion / quakeline / quakeshape / energyexplosion / arcattacker / arctargetattacker), 0 = R_MON_STONE_HIT
        //  (every other Ergon .atk). The client plays it on the "ErgonHitWav" event (ErgonPresenter.Sound.cs).
        public static bool ErgonHitWav(string tag, out int wav)
        {
            wav = 0;

            if (tag != null && tag.StartsWith("ergon3_", StringComparison.Ordinal))
            {
                return ErgonP3HitWav(tag, out wav); // 2026-12-12 p3 B5 (phase-3 tags only)
            }

            if (tag == null || !tag.StartsWith("Ergon", StringComparison.Ordinal))
            {
                return false;
            }

            switch (tag)
            {
                case "ErgonOccupation":
                case "ErgonOccExplosion":
                case "ErgonQuake":
                case "ErgonQuakeRing":
                case "ErgonQuakeLine":
                case "ErgonEnergyExp":
                case "ErgonArc":
                case "ErgonArcTarget":
                    wav = 1;
                    break;
                // 2026-12-12 phase 2 (Research/ergon-extreme-20261211/p2s2/ergon-p2-sounds.json hitWav): the boss body atk (ergon_phase_2
                //  attackinfo/ergon_phase_1.atk) and moonbottomexp atk5_bottomexp.atk carry an empty [hit wav] -> no sound;
                //  2 = R_MON_DARK_HIT (sunexp.atk), 3 = R_MON_BLUNT_HIT (moonslash.atk, moonslashattackobject.atk), 4 = R_MON_ARROW_HIT
                //  (atk9_tailattack.atk, atk7_attackobject moonslashattackobject.atk, moonexp atk5_bottomexp.atk)
                case "ErgonP2Body":
                case "ErgonP2Bottom":
                // 2026-12-12 stage 3 (ergon-p2-sounds.json hitWav): sunphasemoonfox attack.atk, moonfloor atk1_moonfox.atk and the boss
                //  PATTERN_FAIL (ergon_phase_1.atk) have an empty [hit wav]; etc61_attackobject.atk = R_MON_DARK_HIT (below)
                case "ErgonP2MoonFox":
                case "ErgonP2Floor":
                case "ErgonP2Fail":
                case "ErgonGiantClaw": // 2026-12-12 p2 giant: GiantAttackerGenerator.atk [hit wav] empty
                    return false;
                case "ErgonGiantScreen": // 2026-12-12 p2 giant: Screen_Attack.atk / MoonLineAddAttack.atk R_MON_ARROW_HIT
                case "ErgonGiantLine":
                    wav = 4;
                    break;
                case "ErgonGiantRing": // 2026-12-12 p2 giant: SunCircleAttack.atk / MoonSlashAttackObject.atk R_MON_DARK_HIT
                case "ErgonGiantMist":
                    wav = 2;
                    break;
                case "ErgonP2Stamp":
                    wav = 2;
                    break;
                case "ErgonP2SunExp":
                    wav = 2;
                    break;
                case "ErgonP2Slash":
                case "ErgonP2SunSlash":
                    wav = 3;
                    break;
                case "ErgonP2Tail":
                case "ErgonP2Band":
                case "ErgonP2Exp":
                    wav = 4;
                    break;
            }

            return true;
        }
    }
}
