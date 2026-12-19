#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 stage 1 -- the passive objects of the seven AI attacks (sec-A-normal.md §P1-§P13), packed in int[] ErgonObj
    //  (ErgonObjRules.Cap x Stride; snapshot v118 packs the live rows as RaidCheckpoint.ErgonObjLive, Clone deep copy, DawnRaidTransport copy).
    //  Geometry is in map 100011750 px (the engine's own units): DISTANCE = trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) (ENGINE-Q7-HIT), the ARG
    //  sizes are diameters (the hit tests use / 2 where the .obj does), angles follow the Eldir v187 convention (positive = up on screen, map
    //  offset (R cos a, -R 0.29 sin a), target angle atan2(-dy / 0.29, dx)).
    //  Hits: every object hit goes through DragonHit (the one Bakal / dragon .atk rule: DragonEngineBonus(.atk [damage bonus])) with the
    //  object's own .atk bonus. The .atk reactions (down / bleed 100 -1 3000 n / stun / push / lift / slow) are NOT modelled: DamagePlayer
    //  has one generic reaction (sim limit, listed in STAGE1.md).
    //  PROJECT RULES / readings (flagged, STAGE1.md):
    //   - an object's direction = the boss direction at creation unless FIX / REVERSE; a left-facing object mirrors x offsets and angles
    //     (a -> 180 - a) -- evidence: N4's line pairs (2000 - target_x) are mirror images only under this reading;
    //   - CHECK ANGLE (c, w) = |c - target| <= w / 2 (centre / full width; 미확인 sec-A #2);
    //   - APPEND HIT without LAST ATTACKSUCCESSES RESET = once per player per object (the Bakal U8 reading); quakeshape (timer / 250 ms) and
    //     smallrockshower (100 ms) clear their hit mask at their RESET interval;
    //   - lineattacker's moving rect: deltapos long from PARENT OFFSET count x deltapos forward, distance_y wide centred (anchor 미확인);
    //   - quakeshape / arctargetattacker angles are world angles (no USE MY DIRECTION; arctarget aims at its player);
    //   - ergonclone GroundArcRing: the arc centre = 500 px from the boss toward clone_angle, rot = clone_angle + 180 (미확인 sec-A #7);
    //   - "IS DAMAGE ENABLE" = alive, in the room (DamagePlayer applies the project invulnerability rules after that).
    public static partial class ErgonObjRules
    {
        public const int Cap = 384, Stride = 24; // stage 2: 160 -> 384 (Normal_2's rock rain keeps ~200 rows; only live rows are packed)
        public const int Free = 0, Ring = 1, Arc = 2, Line = 3, ArcRing = 4, Clone = 5, AirRock = 6, Quake = 7, Shower = 8, ArcTarget = 9, Cannon = 10, Warn = 11,
            BigRock = 12, RockBoom = 13, MiddleRock = 14, Mole = 15, BigEnergy = 16, WarnRing = 17; // stage 2 (RaidSimulation.ErgonObjects2.cs)
        // row fields; P0.. = the .obj ARG values x100
        public const int K = 0, Born = 1, X8 = 2, Y8 = 3, Dir = 4, Hit = 5, Cnt = 6, Cur = 7, Aux = 8, Aux2 = 9, Flags = 10, Act = 11, P0 = 12, PN = 12;
        public const int FlagActionBound = 1, FlagFollowBoss = 2, FlagNoGauge = 4, FlagNoClip = 8; // destroyed when the boss action changes / drawn at the boss
        // .atk [damage bonus] (sec-A §P)
        public const float BonusRing = 350, BonusArc = 350, BonusLine = 350, BonusArcRing = 450, BonusQuake = 100, BonusShower = 150,
            BonusArcTarget = 350, BonusCannon = 300, BonusRockSmall = 150;
    }

    public partial class RaidSimulation
    {
        public int[] ErgonObj = new int[ErgonObjRules.Cap * ErgonObjRules.Stride];

        void ClearErgonObjects()
        {
            Array.Clear(ErgonObj, 0, ErgonObj.Length);
            ClearErgonOcc(); // p1done: the quakeoccupation table (RaidSimulation.ErgonField.cs); Neutralize T3 lists 109119084 too
        }

        public int ErgonObjLiveCount()
        {
            int n = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObj[i * ErgonObjRules.Stride] != 0)
                {
                    n++;
                }
            }

            return n;
        }

        // checkpoint packing: [row index, Stride values] per live row
        public int[] ErgonObjPacked()
        {
            int n = ErgonObjLiveCount(), w = ErgonObjRules.Stride + 1, k = 0;
            var r = new int[n * w];

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride;

                if (ErgonObj[b] == 0)
                {
                    continue;
                }

                r[k++] = i;
                Array.Copy(ErgonObj, b, r, k, ErgonObjRules.Stride);
                k += ErgonObjRules.Stride;
            }

            return r;
        }

        public static int[] ErgonObjUnpack(int[] packed)
        {
            var o = new int[ErgonObjRules.Cap * ErgonObjRules.Stride];
            int w = ErgonObjRules.Stride + 1;

            if (packed == null)
            {
                return o;
            }

            for (int k = 0; k + w <= packed.Length; k += w)
            {
                int i = packed[k];

                if (i >= 0 && i < ErgonObjRules.Cap)
                {
                    Array.Copy(packed, k + 1, o, i * ErgonObjRules.Stride, ErgonObjRules.Stride);
                }
            }

            return o;
        }

        // ---- row access (also read by the client presenter) ----
        public int ErgonObjKind(int i) => ErgonObj[i * ErgonObjRules.Stride];
        public float ErgonObjX(int i) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.X8] / 8f;
        public float ErgonObjY(int i) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Y8] / 8f;
        public int ErgonObjDir(int i) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Dir];
        public float ErgonObjP(int i, int p) => ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.P0 + p] / 100f;
        public int ErgonObjField(int i, int f) => ErgonObj[i * ErgonObjRules.Stride + f];
        public float ErgonObjMs(int i) => (TickIndex - ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Born]) * 1000f / 60f;

        int ErgonSpawn(int kind, float x, float y, int dir, params float[] args)
        {
            // A player must be able to stand on both ends of the stone pair.
            // The authored falling target (Y=163) and hidden rolls (Y>=150)
            // can be above the first walkable row. Project the warning as well
            // so the impact, marker and collision all use the same position.
            if (kind == ErgonObjRules.FallingCrash || kind == ErgonObjRules.Pillar || kind == ErgonObjRules.Hidden)
                DungeonRooms.ErgonPhase1.Nearest(x, y, out x, out y);

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride;

                if (ErgonObj[b] != 0)
                {
                    continue;
                }

                Array.Clear(ErgonObj, b, ErgonObjRules.Stride);
                ErgonObj[b + ErgonObjRules.K] = kind;
                ErgonObj[b + ErgonObjRules.Born] = TickIndex;
                ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(x * 8);
                ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(y * 8);
                ErgonObj[b + ErgonObjRules.Dir] = dir < 0 ? -1 : 1;
                ErgonObj[b + ErgonObjRules.Act] = ErgonAiVar[ErgonRules.VAct];

                for (int a = 0; a < args.Length && a < ErgonObjRules.PN; a++)
                {
                    ErgonObj[b + ErgonObjRules.P0 + a] = (int)Math.Round(args[a] * 100);
                }

                Emit("ErgonObj", ErgonAt(x, y), kind, -1);
                return i;
            }

            ErgonAiVar[ErgonRules.VObjDropped]++; // table full (never expected: the busiest attack keeps < 40 rows)
            return -1;
        }

        void ErgonKill(int i) => Array.Clear(ErgonObj, i * ErgonObjRules.Stride, ErgonObjRules.Stride);

        void ErgonKillKind(int kind)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind)
                {
                    ErgonKill(i);
                }
            }
        }

        // boss action changed: rows created with "destroyed on action change" go
        void ErgonActionChanged()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride;

                if (ErgonObj[b] != 0 && (ErgonObj[b + ErgonObjRules.Flags] & ErgonObjRules.FlagActionBound) != 0)
                {
                    ErgonKill(i);
                }
            }
        }

        // SIMPLE WARNING CIRCLE on / at the boss (display only): size, time, post
        int ErgonWarn(float x, float y, float size, float time, float post, bool actionBound, bool followBoss, bool noGauge = false, bool noClip = false)
        {
            int i = ErgonSpawn(ErgonObjRules.Warn, x, y, 1, size, time, post);

            if (i >= 0)
            {
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Flags] = (actionBound ? ErgonObjRules.FlagActionBound : 0) | (followBoss ? ErgonObjRules.FlagFollowBoss : 0)
                    | (noGauge ? ErgonObjRules.FlagNoGauge : 0)
                    | (noClip ? ErgonObjRules.FlagNoClip : 0);
            }

            return i;
        }

        // ---- engine geometry ----
        public static int ErgonEngineDistance(float dx, float dy) => (int)Math.Sqrt(dx * dx + Math.Truncate(dy / ErgonRules.Rate) * Math.Truncate(dy / ErgonRules.Rate));

        public static float ErgonEngineAngle(float dx, float dy) => (float)(Math.Atan2(-dy / ErgonRules.Rate, dx) * 180.0 / Math.PI);

        public static float ErgonWorldAngle(float a, int dir) => dir < 0 ? 180f - a : a;

        public static bool ErgonAngleIn(float target, float centre, float width)
        {
            float d = (target - centre) % 360f;

            if (d > 180f)
            {
                d -= 360f;
            }
            else if (d < -180f)
            {
                d += 360f;
            }

            return Math.Abs(d) <= Math.Abs(width) * .5f;
        }

        bool ErgonCanHit(PlayerState p) => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom;

        float ErgonPz(PlayerState p) => p.JumpHeight * ErgonRules.HeightPx;

        // hit p once for row i (hit mask bit = player id)
        void ErgonObjHit(int i, PlayerState p, float bonus, string tag)
        {
            int b = i * ErgonObjRules.Stride, bit = 1 << (p.Id & 31);

            if ((ErgonObj[b + ErgonObjRules.Hit] & bit) != 0)
            {
                return;
            }

            ErgonObj[b + ErgonObjRules.Hit] |= bit;
            ErgonAiVar[ErgonRules.VLastHits]++;
            DragonHit(p, bonus, tag, ErgonObj[b + ErgonObjRules.Act]);
        }

        // ---------------- per tick ----------------
        void UpdateErgonObjects()
        {
            double step = 1000.0 / 60.0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int b = i * ErgonObjRules.Stride, k = ErgonObj[b];

                if (k == 0)
                {
                    continue;
                }

                double ms = (TickIndex - ErgonObj[b + ErgonObjRules.Born]) * step, pms = ms - step;
                float x = ErgonObj[b + ErgonObjRules.X8] / 8f, y = ErgonObj[b + ErgonObjRules.Y8] / 8f;
                int dir = ErgonObj[b + ErgonObjRules.Dir];

                if (k >= ErgonGiantObj.First && k <= ErgonGiantObj.Last && GiantObjStep(i, k, ms, pms))
                {
                    continue; // 2026-12-12 p2 giant: the giant chain's rows (RaidSimulation.ErgonGiant.cs)
                }

                if (k >= ErgonField.Claw && k <= ErgonField.Last)
                {
                    FieldStep(i, k, b, ms);
                    continue;
                }

                if (k >= ErgonP3Obj.First && k <= ErgonP3Obj.Last)
                {
                    if (!ErgonP3ObjStep(i, k)) ErgonKill(i); // 2026-12-12 p3 rows (RaidSimulation.ErgonP3.cs)
                    continue;
                }

                switch (k)
                {
                    case ErgonObjRules.Warn:
                        if (ms >= ErgonObjP(i, 1) + ErgonObjP(i, 2))
                        {
                            ErgonKill(i);
                        }

                        break;
                    case ErgonObjRules.Ring: ErgonRingStep(i, ms, x, y); break;
                    case ErgonObjRules.Arc: ErgonArcStep(i, ms, x, y, dir, false); break;
                    case ErgonObjRules.ArcTarget: ErgonArcStep(i, ms, x, y, dir, true); break;
                    case ErgonObjRules.Line: ErgonLineStep(i, ms, x, y, dir); break;
                    case ErgonObjRules.ArcRing: ErgonArcRingStep(i, ms, x, y, dir); break;
                    case ErgonObjRules.Clone: ErgonCloneStep(i, ms, pms); break;
                    case ErgonObjRules.AirRock: ErgonAirRockStep(i, ms, x, y); break;
                    case ErgonObjRules.Quake:
                        if ((int)ErgonObjP(i, 0) == 0 || (int)ErgonObjP(i, 0) == 6)
                        {
                            ErgonQuakeStep2(i, (int)ErgonObjP(i, 0), ms, pms, x, y); // stage 2 MoveStraight / Decrease_Ring
                        }
                        else
                        {
                            ErgonQuakeStep(i, ms, x, y);
                        }

                        break;
                    case ErgonObjRules.Shower: ErgonShowerStep(i, ms, x, y); break;
                    case ErgonObjRules.Cannon: ErgonCannonStep(i, ms, pms); break;
                    case ErgonObjRules.BigRock: ErgonBigRockStep(i, ms, pms, x, y); break;
                    case ErgonObjRules.RockBoom: ErgonBoomStep(i, ms, x, y); break;
                    case ErgonObjRules.MiddleRock: ErgonMiddleRockStep(i, ms, pms, x, y, dir); break;
                    case ErgonObjRules.Mole: ErgonMoleStep(i, ms, x, y); break;
                    case ErgonObjRules.BigEnergy: ErgonEnergyStep(i, ms, x, y); break;
                    case ErgonObjRules.WarnRing:
                        if (ms >= ErgonObjP(i, 2) + ErgonObjP(i, 3))
                        {
                            ErgonKill(i);
                        }

                        break;
                    default:
                        if (!ErgonObjStep3(i, k, ms, pms, x, y)) // stage 3 kinds (RaidSimulation.ErgonPillars.cs)
                        {
                            ErgonKill(i);
                        }

                        break;
                }
            }
        }

        // P1 ringattacker (outer, inner, delay, is_warning): window delay+200 .. delay+400, inner/2 < D < outer/2, ZPOS < 50
        void ErgonRingStep(int i, double ms, float x, float y)
        {
            float outer = ErgonObjP(i, 0), inner = ErgonObjP(i, 1), delay = ErgonObjP(i, 2);

            if (ms >= delay + 200)
            {
                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonPz(p) >= 50)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);
                    int d = ErgonEngineDistance(q.x - x, q.y - y);

                    if (d > inner * .5f && d < outer * .5f)
                    {
                        ErgonObjHit(i, p, ErgonObjRules.BonusRing, "ErgonRing");
                    }
                }
            }

            if (ms >= delay + 400)
            {
                ErgonKill(i);
            }
        }

        // the arc radius at ms: from delay, IMMEDIATE then every 60 ms current = min(max(inner, current + 300), outer)
        public static float ErgonArcRadius(double ms, float delay, float inner, float outer)
        {
            if (ms < delay)
            {
                return 0;
            }

            int n = 1 + (int)((ms - delay) / 60);
            float c = 0;

            for (int s = 0; s < n && c < outer; s++)
            {
                c = Math.Min(Math.Max(inner, c + 300), outer);
            }

            return c;
        }

        // P2 arcattacker (outer, inner, rotate, angle, delay) / P11 arctargetattacker (outer, inner, angle, delay, seat): filled sector of
        //  radius current / 2, window delay .. delay + 300, ZPOS <= 250, destroyed at delay + 1050. arctarget: rotate follows its player for
        //  1200 ms then stays (Aux = world angle x100).
        void ErgonArcStep(int i, double ms, float x, float y, int dir, bool target)
        {
            int b = i * ErgonObjRules.Stride;
            float outer = ErgonObjP(i, 0), inner = ErgonObjP(i, 1), rot, width, delay;

            if (target)
            {
                width = ErgonObjP(i, 2);
                delay = ErgonObjP(i, 3);

                if (ms < 1200)
                {
                    int seat = (int)ErgonObjP(i, 4);

                    foreach (var p in Players)
                    {
                        if (p.Id == seat && ErgonCanHit(p))
                        {
                            var q = ErgonPx(p.Position);
                            ErgonObj[b + ErgonObjRules.Aux] = (int)Math.Round(ErgonEngineAngle(q.x - x, q.y - y) * 100);
                        }
                    }
                }

                rot = ErgonObj[b + ErgonObjRules.Aux] / 100f;
            }
            else
            {
                rot = ErgonWorldAngle(ErgonObjP(i, 2), dir);
                width = ErgonObjP(i, 3);
                delay = ErgonObjP(i, 4);
            }

            if (ms >= delay && ms < delay + 300)
            {
                float r = ErgonArcRadius(ms, delay, inner, outer);
                ErgonObj[b + ErgonObjRules.Cur] = (int)(r * 100);

                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonPz(p) > 250)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);

                    if (ErgonEngineDistance(q.x - x, q.y - y) <= r * .5f && ErgonAngleIn(ErgonEngineAngle(q.x - x, q.y - y), rot, width))
                    {
                        ErgonObjHit(i, p, target ? ErgonObjRules.BonusArcTarget : ErgonObjRules.BonusArc, target ? "ErgonArcTarget" : "ErgonArc");
                    }
                }
            }

            if (ms >= delay + 1050)
            {
                ErgonKill(i);
            }
        }

        // P3 lineattacker (distance, distance_y, angle, delay, time, deltapos): from delay - 200 count = 1 then +1 every `time` ms; a
        //  deltapos-long rect at count x deltapos along the line; ends when count x deltapos >= distance (+250 ms DESTROY)
        void ErgonLineStep(int i, double ms, float x, float y, int dir)
        {
            float dist = ErgonObjP(i, 0), wide = ErgonObjP(i, 1), delay = ErgonObjP(i, 3), time = Math.Max(1, ErgonObjP(i, 4)), dp = ErgonObjP(i, 5);
            wide *= ErgonObjP(i, 6) > 0 ? ErgonObjP(i, 6) : 1f; // p1done: stonelinemanager's [SCALE] 0.8 (P6) scales the width (stage 2 [SCALE] rule)
            double a = ErgonWorldAngle(ErgonObjP(i, 2), dir) * Math.PI / 180.0;
            double t0 = delay - 200;

            if (ms < t0)
            {
                return;
            }

            int b = i * ErgonObjRules.Stride;
            int count = 1 + (int)((ms - t0) / time);
            int last = (int)Math.Ceiling(dist / Math.Max(1, dp));

            if (count > last)
            {
                if (ms >= t0 + (last - 1) * time + 250)
                {
                    ErgonKill(i);
                }

                return;
            }

            ErgonObj[b + ErgonObjRules.Cnt] = count;
            float ux = (float)Math.Cos(a), uy = -ErgonRules.Rate * (float)Math.Sin(a), ul = (float)Math.Sqrt(ux * ux + uy * uy);
            float ox = x + count * dp * ux, oy = y + count * dp * uy, len = dp * ul;
            ux /= ul;
            uy /= ul;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= 50)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                float rx = q.x - ox, ry = q.y - oy, along = rx * ux + ry * uy, cross = -rx * uy + ry * ux;

                if (along >= 0 && along <= len && Math.Abs(cross) <= wide * .5f)
                {
                    ErgonObjHit(i, p, ErgonObjRules.BonusLine, "ErgonLine");
                }
            }
        }

        // the arcring spoke angle (object space) at ms, NaN = not active / finished
        public static float ErgonArcRingSpoke(double ms, float rot, float angle, float delay, float dt, float da)
        {
            if (ms < delay + 100)
            {
                return float.NaN;
            }

            float start = rot - angle * .5f + da * .5f, end = rot + angle * .5f;
            int n = 1 + (int)((ms - delay - 100) / Math.Max(1, dt));
            return Math.Min(start + n * da, end);
        }

        // Include the active spoke plus every remaining step up to the last
        // half-width. Mirror the resulting sector once, just like the hit test.
        public void ErgonArcRingWarning(int i, out float heading, out float span)
        {
            float rot = ErgonObjP(i, 2), angle = ErgonObjP(i, 3), delta = ErgonObjP(i, 6);
            if (angle > 360) angle %= 361;
            double ms = (TickIndex - ErgonObjField(i, ErgonObjRules.Born)) * (1000.0 / 60.0);
            float spoke = ErgonArcRingSpoke(ms, rot, angle, ErgonObjP(i, 4), ErgonObjP(i, 5), delta);
            float start = float.IsNaN(spoke) ? rot - angle * .5f : spoke - delta * .5f;
            float end = rot + (angle + delta) * .5f;
            span = Math.Min(360f, end - start);
            heading = ErgonWorldAngle((start + end) * .5f, ErgonObjDir(i));
        }

        // P4 arcringattacker (inner, outer, rotate, angle, delay, delta_time, delta_angle, attack_inner): from delay + 100 a delta_angle spoke
        //  steps every delta_time (IMMEDIATE); hit CHECK ANGLE current delta_angle, inner/2 <= D <= outer/2 (no inner test if attack_inner 1);
        //  DESTROY when the spoke reaches rotate + angle / 2
        void ErgonArcRingStep(int i, double ms, float x, float y, int dir)
        {
            float inner = ErgonObjP(i, 0), outer = ErgonObjP(i, 1), rot = ErgonObjP(i, 2), angle = ErgonObjP(i, 3), delay = ErgonObjP(i, 4);
            float dt = ErgonObjP(i, 5), da = ErgonObjP(i, 6);
            bool attackInner = ErgonObjP(i, 7) >= 1;
            angle = angle > 360 ? angle % 361 : angle;
            float cur = ErgonArcRingSpoke(ms, rot, angle, delay, dt, da);

            if (float.IsNaN(cur))
            {
                return;
            }

            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] = (int)Math.Round(cur * 100);
            float world = ErgonWorldAngle(cur, dir);

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= 50)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                int d = ErgonEngineDistance(q.x - x, q.y - y);

                if ((attackInner || d >= inner * .5f) && d <= outer * .5f && ErgonAngleIn(ErgonEngineAngle(q.x - x, q.y - y), world, da))
                {
                    ErgonObjHit(i, p, ErgonObjRules.BonusArcRing, "ErgonArcRing");
                }
            }

            if (cur >= rot + angle * .5f)
            {
                ErgonKill(i);
            }
        }

        // P5 ergonclone: P0 action (8 GroundArcRing / 4 Sting_0), P1 clone_angle. Aux / Aux2 = next T1 / T2 ms (Sting_0), Cnt = x_pos.
        //  GroundArcRing: body 2140 ms, no attack box (the arcring it made at birth hits). Sting_0: body 1500 ms; in frames 6..15 (360..1500)
        //  two independent CHECK TIME EX rr(40, 50) IMMEDIATE triggers each make an airsmallrock at MAP (x_pos + lr(-250, 200),
        //  lr(cy - 150, cy + 150)), ARG lr(15, 45); T1 first raises x_pos by 50 (x_pos starts 100).
        void ErgonCloneStep(int i, double ms, double pms)
        {
            int b = i * ErgonObjRules.Stride, action = (int)ErgonObjP(i, 0);

            if (action == 1 || action == 2 || action == 5)
            {
                ErgonCloneStep2(i, action, ms, pms); // stage 2 OnePiece / OnePiece_Under / StoneSignal (ErgonObjects2.cs)
                return;
            }

            if (action == 8)
            {
                if (ms >= 2060)
                {
                    ErgonKill(i); // f14 DESTROY
                }

                return;
            }

            if (ms >= 1420)
            {
                ErgonKill(i); // f15 DESTROY
                return;
            }

            if (ms < 360)
            {
                return;
            }

            for (int t = 0; t < 2; t++)
            {
                int f = t == 0 ? ErgonObjRules.Aux : ErgonObjRules.Aux2;

                if (ErgonObj[f + b] == 0)
                {
                    ErgonObj[f + b] = 360; // IMMEDIATE at frame 6
                }

                while (ms >= ErgonObj[f + b])
                {
                    if (t == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Cnt] += 50;
                    }

                    int xp = ErgonObj[b + ErgonObjRules.Cnt];
                    ErgonSpawnAirRock(xp + ErLr(-250, 200), ErLr(ErgonRules.MapYCenter - 150, ErgonRules.MapYCenter + 150), ErLr(15, 45));
                    ErgonObj[f + b] += ErRr(40, 50);
                }
            }
        }

        // P7 airsmallrock: the Wait checks at creation (inside a quakeshape radius, or more than one other airsmallrock within 50 -> DESTROY),
        //  then Basic (warning CIRCLE 120 TIME 1000 POST 200) -> Direct f1 = small rockexplosion at +1320 (2026-12-11 stage 2: its own RockBoom
        //  row, ATTACK CIRCLE (-50, -14, 0, 100, 28, 50) f0-f4 = 250 ms, bonus 150, drawn for its whole 970 ms); Direct f3 DESTROY at 1480
        void ErgonSpawnAirRock(float x, float y, float shoot)
        {
            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.Quake && ErgonEngineDistance(x - ErgonObjX(j), y - ErgonObjY(j)) <= ErgonObjP(j, 1))
                {
                    return;
                }
            }

            int near = 0;

            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (ErgonObjKind(j) == ErgonObjRules.AirRock && ErgonEngineDistance(x - ErgonObjX(j), y - ErgonObjY(j)) <= 50)
                {
                    near++;
                }
            }

            if (near > 1)
            {
                return;
            }

            ErgonSpawn(ErgonObjRules.AirRock, x, y, 1, shoot);
        }

        void ErgonAirRockStep(int i, double ms, float x, float y)
        {
            if (ms >= 1320 && ms - 1000.0 / 60.0 < 1320)
            {
                ErgonSpawnBoom(x, y, 0, 1f);
            }

            if (ms >= 1480)
            {
                ErgonKill(i);
            }
        }

        // P9 quakeshape (type 3 XRing / 8 TripleRing, radius, direction, timer, fast_angle): current_angle += direction x fast_angle every
        //  timer ms (IMMEDIATE); from +1000 the arms (2 / 3) hit radius - 50 < D <= radius + 50, CHECK ANGLE (arm - step, step), ZPOS < 5;
        //  the hit mask resets every timer (XRing) / 250 ms (TripleRing). The SLOW status (T6) is not modelled. Removed by N5 f111 / Rest f0.
        void ErgonQuakeStep(int i, double ms, float x, float y)
        {
            int b = i * ErgonObjRules.Stride;
            int type = (int)ErgonObjP(i, 0);
            float radius = ErgonObjP(i, 1), timer = Math.Max(1, ErgonObjP(i, 3)), step = ErgonObjP(i, 2) * ErgonObjP(i, 4);
            int n = 1 + (int)(ms / timer);
            float cur = n * step % 360f;
            ErgonObj[b + ErgonObjRules.Cur] = (int)Math.Round(cur * 100);

            if (ms < 1000)
            {
                return;
            }

            int window = (int)((ms - 1000) / (type == 8 || type == 13 ? 250 : timer)); // 8 / 13: T5 CHECK TIME 250 reset

            if (window != ErgonObj[b + ErgonObjRules.Cnt])
            {
                ErgonObj[b + ErgonObjRules.Cnt] = window;
                ErgonObj[b + ErgonObjRules.Hit] = 0; // LAST ATTACKSUCCESSES RESET
            }

            int arms = type == 13 ? 4 : type == 8 ? 3 : 2; // 13_quadruplering (p1done): 4 arms, CHECK ANGLE centred on the arm (no - step / 2)
            float back = type == 13 ? 0 : step * .5f;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= 5)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                int d = ErgonEngineDistance(q.x - x, q.y - y);

                if (d <= radius - 50 || d > radius + 50)
                {
                    continue;
                }

                float ang = ErgonEngineAngle(q.x - x, q.y - y);

                for (int a = 0; a < arms; a++)
                {
                    if (ErgonAngleIn(ang, cur + a * 360f / arms - back, step))
                    {
                        ErgonObjHit(i, p, ErgonObjRules.BonusQuake, "ErgonQuake");
                        break;
                    }
                }
            }

            if (ms >= 20000 && ErgonObj[b + ErgonObjRules.Act] < 200)
            {
                ErgonKill(i); // safety for the N5 attack quakes (N5 f111 / Rest f0); the MP1 quakes live until the main ends (ErgonClearMoonStones)
            }
        }

        // the shower band (0 = innermost .. 3) active at ms after delay, -1 none; isIn 0 = outside -> inside
        public static int ErgonShowerBand(double t, bool isIn, int window)
        {
            int j = window; // windows j = 0..3: [140 j, 140 j + 280)

            if (t < 140 * j || t >= 140 * j + 280)
            {
                return -1;
            }

            return isIn ? j : 3 - j;
        }

        // P10 smallrockshower (outer, inner, delay, is_warning, aspect, isIn): from delay, 4 bands (bounds inner + (outer - inner) k / 4, / 2),
        //  each active 280 ms with 140 ms stagger, no Z test, hit mask reset every 100 ms, DESTROY at delay + 840
        // Diameters in map pixels. Adjacent live bands share an inclusive edge.
        public static bool ErgonShowerRange(double elapsed, bool inward, float outer, float inner, out float low, out float high)
        {
            low = outer;
            high = inner;
            for (int w = 0; w < 4; w++)
            {
                int band = ErgonShowerBand(elapsed, inward, w);
                if (band < 0) continue;
                low = Math.Min(low, inner + (outer - inner) * band / 4f);
                high = Math.Max(high, inner + (outer - inner) * (band + 1) / 4f);
            }
            return high > low;
        }

        void ErgonShowerStep(int i, double ms, float x, float y)
        {
            int b = i * ErgonObjRules.Stride;
            float outer = ErgonObjP(i, 0), inner = ErgonObjP(i, 1), delay = ErgonObjP(i, 2);
            bool isIn = ErgonObjP(i, 5) >= 1;
            double t = ms - delay;

            if (t >= 840)
            {
                ErgonKill(i);
                return;
            }

            if (t < 0)
            {
                return;
            }

            int window = (int)(t / 100);

            if (window != ErgonObj[b + ErgonObjRules.Cnt])
            {
                ErgonObj[b + ErgonObjRules.Cnt] = window;
                ErgonObj[b + ErgonObjRules.Hit] = 0; // T8 CHECK TIME 100 -> LAST ATTACKSUCCESSES RESET
            }

            if (!ErgonShowerRange(t, isIn, outer, inner, out float low, out float high)) return;
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p)) continue;
                var q = ErgonPx(p.Position);
                int d = ErgonEngineDistance(q.x - x, q.y - y);
                if (d >= low * .5f && d <= high * .5f)
                    ErgonObjHit(i, p, ErgonObjRules.BonusShower, "ErgonShower");
            }
        }

        // P12 wildcannonbigrock (position, is_to_target): spawn picks side / row (data), warning BOX 2000 x 80 TIME 2000 POST 950, Loop at
        //  +2200: 2000 px/s toward the far side, ATTACK BOX (-95, -35, -2, 175, 70, 122) every frame, once per player; DESTROY off-map
        //  (x < -250 / > 1700) or 5000 ms into Loop. P2 / P3 = the aim point (map px).
        void ErgonSpawnCannon(int position)
        {
            int beh = ErLr(2 * position, 2 * position + 2);
            bool right = beh % 2 == 0;
            float x = right ? -100 : 1600, y;

            switch (position)
            {
                case 0: y = ErRr(150, 200); break;
                case 1: y = ErRr(280, 350); break;
                case 2: y = ErRr(470, 520); break;
                default:
                    var t = ErgonTarget();
                    float ty = t != null ? ErgonPx(t.Position).y : ErgonRules.MapYCenter;
                    y = ErRr((int)ty - 50, (int)ty + 50);
                    break;
            }

            float tx = right ? 1600 : 0, tyy = ErRr((int)y - 50, (int)y + 50);
            ErgonSpawn(ErgonObjRules.Cannon, x, y, right ? 1 : -1, position, 0, tx, tyy);
        }

        public static Vector2 ErgonCannonAt(float x0, float y0, float tx, float ty, double ms)
        {
            if (ms < 2200)
            {
                return new Vector2(x0, y0);
            }

            float dx = tx - x0, dy = ty - y0, l = (float)Math.Sqrt(dx * dx + dy * dy);
            float s = (float)(2000 * (ms - 2200) / 1000.0);
            return l < .001f ? new Vector2(x0, y0) : new Vector2(x0 + dx / l * s, y0 + dy / l * s);
        }

        void ErgonCannonStep(int i, double ms, double pms)
        {
            if (ms < 2200)
            {
                return;
            }

            var at = ErgonCannonAt(ErgonObjX(i), ErgonObjY(i), ErgonObjP(i, 2), ErgonObjP(i, 3), ms);
            int dir = ErgonObjDir(i);

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                float fx = (q.x - at.x) * dir, dy = q.y - at.y, pz = ErgonPz(p);

                if (fx >= -95 && fx <= 80 && Math.Abs(dy) <= 35 && pz >= -2 && pz <= 120)
                {
                    ErgonObjHit(i, p, ErgonObjRules.BonusCannon, "ErgonCannon");
                }
            }

            if (at.x < -250 || at.x > 1700 || ms >= 2200 + 5000)
            {
                ErgonKill(i);
            }
        }
    }
}
