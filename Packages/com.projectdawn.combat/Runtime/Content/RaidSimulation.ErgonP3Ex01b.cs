#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 B3 -- EX 0 bullet emitter rows + EX 1 (slot 14) chain and objects. Rules / PROJECT RULES: RaidSimulation.ErgonP3Ex01.cs header.
    //
    // ---------------- the bullet emitter rows (kind ErgonP3Obj.Ex0Storm = 320) -- the client copies this block ----------------
    //  One row = up to 12 bullets of one volley (bullet_1 109120197: 41 pairs = 82 bullets -> 7 rows; a line creator 109120530: 31 -> 3 rows).
    //  Every bullet goes line_boom 109120195 (warning) -> bullet 109119009; the sim steps each bullet (Slow / Stand / hits / out of the area)
    //  and keeps one word per bullet, so the client draws the same positions from the row alone.
    //  Row fields:
    //   Born        = the volley clock zero (tick); X8 / Y8 = origin O (map px x 8); Dir = direction (bullet_1: the boss's; line creator: 1)
    //   Cur         = mode (bits 0-3: 0 = bullet_1 pairs, 1 = line creator line) | first bullet index << 4 (8 bits) | count << 12 (4 bits)
    //                 | warning look bits << 16 (12 bits: line_boom warning_0 / warning_1 = rs(0, 1) per bullet)
    //   Cnt         = base angle x 100 (bullet_1 Angle / Line_Angle L), degrees, positive = up screen
    //   Aux         = mode 0: Angle_Interval x 100; mode 1: side bits (bit k: 1 = L + 90, 0 = L - 90 = rs(L - 90, L + 90))
    //   Aux2        = speed px/s (bits 0-11) | Pre_Delay ticks << 12 (10 bits) | volley term ms << 22 (9 bits)
    //   P0..P11     = bullet k word (uint): bits 0-14 M (motion units), 15-19 phase (ticks since the state began, mod 30), 20 slow, 21 gone,
    //                 22 last, 23-31 counter (ticks + 1 since it left the area; in last: ticks + 1 since last)
    //  Bullet k (g = first + k): j = mode 0 ? g / 2 + 1 : g + 1;
    //   line boom made at tick Made = Born + ceil(term x j x 60 / 1000 - 1e-6); bullet made (line boom fires) at S = Made + Pre ticks;
    //   start / unit direction (dir = row Dir):
    //    mode 0: a = Angle + Interval x j + (g odd ? 180 : 0); d0 = 100 + 15 j; u = (dir cos a, -sin a); start = O + d0 u
    //    mode 1: start = O + 60 j (dir cos L, -sin L); b = L + (side ? 90 : -90); u = (dir cos b, -sin b)
    //   position = start + u x speed x M / 600 (M += 10 per tick in Stand, + 1 in Slow (speed x 0.1), from the tick after S; frozen in last)
    //   draw: Made <= tick < S: warning at start; tick >= S: gone -> nothing, last -> bullet_last (1340 ms) at position,
    //   slow -> the slow bullet look, else the bullet. A word of 0 at tick >= S is a bullet made this tick (position = start).
    public partial class RaidSimulation
    {
        const uint StormM = 0x7FFF, StormSlow = 1u << 20, StormGone = 1u << 21, StormLast = 1u << 22;
        const int StormPer = 12, StormLineUnit = 60; // 109120530 Bullet_Unit 60 (the only caller's ARG)
        const int StormLimitTicks = 30000 * 60 / 1000, StormOutTicks = 5000 * 60 / 1000, StormLastTicks = ErgonP3Rules.BulletLastMs * 60 / 1000;

        [ThreadStatic] static int[] exStormSrc;

        void Ex0SpawnStorm(int mode, float x, float y, int dir, float angle, float step, int total, int speed, int preMs, int termMs)
        {
            for (int first = 0; first < total; first += StormPer)
            {
                int n = Math.Min(StormPer, total - first);
                int i = ErgonSpawn(ErgonP3Obj.Ex0Storm, x, y, dir, Array.Empty<float>());

                if (i < 0)
                {
                    continue;
                }

                int b = i * ErgonObjRules.Stride, looks = 0, sides = 0;

                for (int k = 0; k < n; k++)
                {
                    looks |= ErRr(0, 1) << k;

                    if (mode == 1 && ErHalf())
                    {
                        sides |= 1 << k;
                    }
                }

                ErgonObj[b + ErgonObjRules.Cur] = mode | first << 4 | n << 12 | looks << 16;
                ErgonObj[b + ErgonObjRules.Cnt] = (int)Math.Round(angle * 100);
                ErgonObj[b + ErgonObjRules.Aux] = mode == 0 ? (int)Math.Round(step * 100) : sides;
                ErgonObj[b + ErgonObjRules.Aux2] = speed | ExTicks(preMs) << 12 | termMs << 22;
            }
        }

        int Ex0StormMade(int i, int k)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], mode = cur & 15, g = (cur >> 4 & 255) + k;
            int term = ErgonObj[b + ErgonObjRules.Aux2] >> 22 & 511;
            return ErgonObj[b + ErgonObjRules.Born] + ExTicks(term * (mode == 0 ? g / 2 + 1 : g + 1));
        }

        int Ex0StormS(int i, int k) => Ex0StormMade(i, k) + (ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2] >> 12 & 1023);

        // start point and unit direction of bullet k (comment block above)
        void Ex0StormStart(int i, int k, out float sx, out float sy, out float ux, out float uy)
        {
            int b = i * ErgonObjRules.Stride, cur = ErgonObj[b + ErgonObjRules.Cur], mode = cur & 15, g = (cur >> 4 & 255) + k;
            int dir = ErgonObj[b + ErgonObjRules.Dir];
            float ox = ErgonObjX(i), oy = ErgonObjY(i), a = ErgonObj[b + ErgonObjRules.Cnt] / 100f;

            if (mode == 0)
            {
                int j = g / 2 + 1;
                double r = ExRad(a + ErgonObj[b + ErgonObjRules.Aux] / 100f * j + (g % 2 == 1 ? 180 : 0));
                float d0 = 100 + 15 * j;
                ux = dir * (float)Math.Cos(r);
                uy = -(float)Math.Sin(r);
                sx = ox + d0 * ux;
                sy = oy + d0 * uy;
                return;
            }

            int jj = g + 1;
            double rl = ExRad(a), rb = ExRad(a + (((ErgonObj[b + ErgonObjRules.Aux] >> k) & 1) != 0 ? 90 : -90));
            sx = ox + StormLineUnit * jj * dir * (float)Math.Cos(rl);
            sy = oy - StormLineUnit * jj * (float)Math.Sin(rl);
            ux = dir * (float)Math.Cos(rb);
            uy = -(float)Math.Sin(rb);
        }

        float Ex0StormDistance(int i, uint w) =>
            (ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2] & 4095) * (w & StormM) / 600f;

        void Ex0StormPos(int i, int k, uint w, out float x, out float y)
        {
            Ex0StormStart(i, k, out float sx, out float sy, out float ux, out float uy);
            float d = Ex0StormDistance(i, w);
            x = sx + ux * d;
            y = sy + uy * d;
        }

        // Derived entirely from the replicated row. Dir is already in the unit
        // vector, so consumers must not mirror this angle a second time.
        public struct StormCue
        {
            public float X, Y, OriginX, OriginY, UnitX, UnitY;
            public int Variant, WarningTicks, FireTicks, LastTicks;
            public float Heading => (float)(Math.Atan2(-UnitY, UnitX) * 180.0 / Math.PI);
        }

        // 0 none, 1 warning, 2 moving, 3 slowed, 4 ending. FireTicks is
        // negative until launch. WarningTicks starts at this bullet's creation.
        public int ErgonP3StormBullet(int i, int k, out StormCue cue)
        {
            cue = default;
            if ((uint)k >= (uint)ErgonP3StormCount(i)) return 0;

            int b = i * ErgonObjRules.Stride;
            int age = TickIndex - Ex0StormMade(i, k);
            if (age < 0) return 0;
            int fired = age - ((ErgonObj[b + ErgonObjRules.Aux2] >> 12) & 1023);
            uint w = unchecked((uint)ErgonObj[b + ErgonObjRules.P0 + k]);
            if (fired >= 0 && (w & StormGone) != 0) return 0;

            cue.WarningTicks = age;
            cue.FireTicks = fired;
            cue.Variant = (ErgonObj[b + ErgonObjRules.Cur] >> (16 + k)) & 1;
            Ex0StormStart(i, k, out cue.OriginX, out cue.OriginY, out cue.UnitX, out cue.UnitY);
            float distance = fired < 0 ? 0f : Ex0StormDistance(i, w);
            cue.X = cue.OriginX + cue.UnitX * distance;
            cue.Y = cue.OriginY + cue.UnitY * distance;
            if (fired < 0) return 1;
            if ((w & StormLast) == 0) return (w & StormSlow) != 0 ? 3 : 2;
            cue.LastTicks = (int)(w >> 23) - 1;
            return 4;
        }

        public int ErgonP3StormBullet(int i, int k, out float x, out float y)
        {
            int state = ErgonP3StormBullet(i, k, out StormCue cue);
            x = cue.X;
            y = cue.Y;
            return state;
        }

        public int ErgonP3StormCount(int i) => ExRowIs(i, ErgonP3Obj.Ex0Storm) ? ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] >> 12 & 15 : 0;

        // the EX 0 timebomb_ex_0 boom: every made bullet goes (unmade line booms stay)
        void Ex0StormDeleteSpawned(int i)
        {
            int b = i * ErgonObjRules.Stride, n = ErgonObj[b + ErgonObjRules.Cur] >> 12 & 15;

            for (int k = 0; k < n; k++)
            {
                if (TickIndex >= Ex0StormS(i, k))
                {
                    ErgonObj[b + ErgonObjRules.P0 + k] |= unchecked((int)StormGone);
                }
            }
        }

        bool Ex0StormStep(int i, int b)
        {
            // the areas a 109119009 looks at: time-bullet circle / line (shared), timebomb_ring, timebomb_ex_0, invincible_object
            var src = exStormSrc ?? (exStormSrc = new int[ErgonObjRules.Cap]);
            int ns = 0;

            for (int r = 0; r < ErgonObjRules.Cap; r++)
            {
                int kr = ErgonObjKind(r);

                if (kr == ErgonP3Obj.TbCircle || kr == ErgonP3Obj.TbLine || kr == ErgonP3Obj.Ex0Ring || kr == ErgonP3Obj.Ex0Bomb || kr == ErgonP3Obj.Ex0SafeZone)
                {
                    src[ns++] = r;
                }
            }

            int n = ErgonObj[b + ErgonObjRules.Cur] >> 12 & 15;
            bool alive = false;

            for (int k = 0; k < n; k++)
            {
                int at = b + ErgonObjRules.P0 + k;
                uint w = unchecked((uint)ErgonObj[at]);

                if ((w & StormGone) != 0)
                {
                    continue;
                }

                alive = true;
                int s = Ex0StormS(i, k);

                if (TickIndex < s)
                {
                    continue; // not made / warning
                }

                int cnt = (int)(w >> 23);

                if (TickIndex == s)
                {
                    w = 0; // bullet made: Stand, phase 0 (the hit check is IMMEDIATE)
                }
                else
                {
                    if ((w & StormLast) != 0)
                    {
                        cnt++;
                        w = (cnt - 1 >= StormLastTicks) ? w | StormGone : (w & 0x7FFFFF) | (uint)cnt << 23; // bullet_last f15 DESTROY
                        ErgonObj[at] = unchecked((int)w);
                        continue;
                    }

                    if (TickIndex - s >= StormLimitTicks)
                    {
                        ErgonObj[at] = unchecked((int)(w | StormGone)); // [time limit] 30000
                        continue;
                    }

                    uint m = Math.Min(StormM, (w & StormM) + ((w & StormSlow) != 0 ? 1u : 10u));
                    uint ph = ((w >> 15 & 31) + 1) % 30;
                    w = (w & ~0xFFFFFu) | m | ph << 15 | (w & StormSlow);

                    if (cnt > 0)
                    {
                        cnt++;

                        if (cnt - 1 >= StormOutTicks)
                        {
                            w = (w & 0x7FFFFF & ~StormSlow) | StormLast | 1u << 23; // Out_Time 5000 after leaving the area -> Last
                            ErgonObj[at] = unchecked((int)w);
                            continue;
                        }

                        w = (w & 0x7FFFFF) | (uint)cnt << 23;
                    }
                }

                Ex0StormPos(i, k, w, out float x, out float y);
                bool slow = (w & StormSlow) != 0, changed = false, gone = false;
                uint phase = w >> 15 & 31;

                // Stand -> Slow (the time-bullet areas' CHECK TIMEs)
                for (int q = 0; q < ns && !slow; q++)
                {
                    if (Ex0SrcSlows(src[q], x, y))
                    {
                        slow = changed = true;
                    }
                }

                // a boom stands the slowed bullets inside it; the invincible_object's 100 ms check destroys them
                for (int q = 0; q < ns; q++)
                {
                    int r = src[q];

                    if (slow && Ex0SrcBooms(r, x, y))
                    {
                        slow = false;
                        changed = true;
                    }

                    if (ErgonObjKind(r) == ErgonP3Obj.Ex0SafeZone && Ex0ZoneEats(r, x, y))
                    {
                        gone = true;
                    }
                }

                if (gone)
                {
                    ErgonObj[at] = unchecked((int)(w | StormGone));
                    continue;
                }

                // Slow act: CHECK TIME 50 -> Stand when no time-bullet area holds it
                if (slow && !changed && phase % 3 == 0)
                {
                    bool inside = false;

                    for (int q = 0; q < ns && !inside; q++)
                    {
                        inside = Ex0SrcArea(src[q], x, y);
                    }

                    if (!inside)
                    {
                        slow = false;
                        changed = true;
                    }
                }

                if (changed)
                {
                    phase = 0;
                    w = (w & ~(StormSlow | 31u << 15)) | (slow ? StormSlow : 0);
                }

                // hits: Stand CHECK TIME EX 100 IMMEDIATE, Slow CHECK TIME EX 500 IMMEDIATE; r 13 vs the crystals -> stack 20 + APPEND HIT
                //  (bullet.atk 120), HP LOSS 3 x grade, gauge -9 x n / -3 x n; the bullet is spent
                if (phase % (slow ? 30u : 6u) == 0)
                {
                    foreach (var p in Players)
                    {
                        if (ErgonExProjectileTouches(p, x, y, ErgonP3Rules.BulletRadius))
                        {
                            if (!ErgonP3Hurt(i, p, ErgonP3Rules.BulletBonus, ErgonP3Rules.BulletStack, 3, 9, 3, "ergon3_bullet", false)) continue;
                            Emit("ErgonP3BulletHit", ErgonAt(x, y), 0, p.Id);
                            gone = true;
                            break;
                        }
                    }
                }

                if (gone)
                {
                    ErgonObj[at] = unchecked((int)(w | StormGone));
                    continue;
                }

                // CHECK TIME 1000: out of (-100, -250) .. (1600, 650) -> Out_Time later Last
                if (cnt == 0 && TickIndex > s && (TickIndex - s) % 60 == 0 && (x < -100 || x > 1600 || y < -250 || y > 650))
                {
                    w = (w & 0x7FFFFF) | 1u << 23;
                }

                ErgonObj[at] = unchecked((int)w);
            }

            return alive;
        }

        // Stand -> Slow this tick: circle (50 ms IMMEDIATE) / line (100 ms IMMEDIATE) Loop, ring Loop 50 ms band, ex_0 frame 1 (all) / Loop 50 ms r 1000
        bool Ex0SrcSlows(int r, float x, float y)
        {
            int k = ErgonObjKind(r), cur = ErgonObjField(r, ErgonObjRules.Cur);
            double st = ExStMs(r), prev = st - 1000.0 / 60.0;

            switch (k)
            {
                case ErgonP3Obj.TbCircle:
                    return cur == 1 && ErEvery(st, prev, 50, true) && ErgonP3PointInTb(r, x, y);
                case ErgonP3Obj.TbLine:
                    return cur == 1 && ErEvery(st, prev, 100, true) && ErgonP3PointInTb(r, x, y);
                case ErgonP3Obj.Ex0Ring:
                    return cur == 1 && ErEvery(st, prev, 50, false) && Ex0RingIn(r, x, y);
                case ErgonP3Obj.Ex0Bomb:
                    if (cur == 0)
                    {
                        return st >= 960 && st < 1440;
                    }

                    return cur == 1 && ErEvery(st, prev, 50, false) && Ex0Near(r, x, y, ErgonObjP(r, 1));
            }

            return false;
        }

        // a boom on this tick (the source's step before or after this row) stands the slowed bullets inside
        bool Ex0SrcBooms(int r, float x, float y)
        {
            int k = ErgonObjKind(r), cur = ErgonObjField(r, ErgonObjRules.Cur);
            bool now = (cur == 1 && ExStMs(r) >= ErgonObjP(r, 0)) || (cur == 2 && ErgonObjField(r, ErgonObjRules.Cnt) == TickIndex);

            switch (k)
            {
                case ErgonP3Obj.TbCircle:
                case ErgonP3Obj.TbLine:
                    return now && ErgonP3PointInTb(r, x, y);
                case ErgonP3Obj.Ex0Ring:
                    return now && Ex0RingIn(r, x, y);
            }

            return false;
        }

        // the Slow act's self check: circles (109119280, d <= Circle_Scale), rects (109119282), rings (109119283 band), 109122907 (d <= 1000)
        bool Ex0SrcArea(int r, float x, float y)
        {
            int k = ErgonObjKind(r), cur = ErgonObjField(r, ErgonObjRules.Cur);

            switch (k)
            {
                case ErgonP3Obj.TbCircle:
                case ErgonP3Obj.TbLine:
                    return cur == 1 && ErgonP3PointInTb(r, x, y);
                case ErgonP3Obj.Ex0Ring:
                    return cur == 1 && Ex0RingIn(r, x, y);
                case ErgonP3Obj.Ex0Bomb:
                    return cur != 2 && Ex0Near(r, x, y, ErgonObjP(r, 1));
            }

            return false;
        }

        // invincible_object Loop / End: CHECK TIME 100 -> bullets within Distance 100 DESTROY
        bool Ex0ZoneEats(int r, float x, float y)
        {
            int cur = ErgonObjField(r, ErgonObjRules.Cur);
            double st = ExStMs(r);
            return cur >= 2 && ErEvery(st, st - 1000.0 / 60.0, 100, false) && Ex0Near(r, x, y, ErgonObjP(r, 0));
        }

        bool Ex0Near(int r, float x, float y, float d)
        {
            float dx = x - ErgonObjX(r), dy = y - ErgonObjY(r);
            return dx * dx + dy * dy <= d * d;
        }

        // ================================================================ EX 1 ================================================================

        bool Ex1Step(int id, ErgonRules.Act d, double e, double pe)
        {
            switch (id)
            {
                case ErgonP3Rules.Ex1A14: Ex1StepA14(d, e, pe); return true;
                case ErgonP3Rules.Ex1E39: Ex1StepE39(d, e, pe); return true;
                case ErgonP3Rules.Ex1E40: Ex1StepE40(d, e, pe); return true;
                case ErgonP3Rules.Ex1E41: Ex1StepE41(d, e, pe); return true;
                case ErgonP3Rules.Ex1E42: Ex1StepE42(d, e, pe); return true;
                case ErgonP3Rules.Ex1E43: Ex1StepE43(d, e, pe); return true;
                case ErgonP3Rules.Ex1E44: Ex1StepE44(d, e, pe); return true;
                case ErgonP3Rules.Ex1E45: Ex1StepE45(d, e, pe); return true;
            }

            return false;
        }

        void Ex1Enter(int id)
        {
            switch (id)
            {
                case ErgonP3Rules.Ex1A14:
                    // on set: move_target MAP (775, 450); f0 NOTICE MainPattern_1 + VO_SKILL_14_1
                    SpawnErgonMoveTarget(775, 450, ErgonP3Rules.Ex1A14);
                    Emit("ErgonP3ExNotice", Boss.Position, 1, -1); // <7::Ergon_Phase_3_MainPattern_1>
                    return;
                case ErgonP3Rules.Ex1E40:
                {
                    // 109119297 -> custom 1 (Shot); ERGON_3RD_CAST_01; bulletmanager 109119304 (0, 0, 0); CastingAuraGlow_00 (45, 1, 260)
                    int rune = ErgonP3Find(ErgonP3Obj.Ex1Rune);

                    if (rune >= 0)
                    {
                        Ex1RuneShot(rune);
                    }

                    var s = ErgonBossPx;
                    ErgonSpawn(ErgonP3Obj.Ex1BulletMgr, s.x, s.y, ErDir, Array.Empty<float>());
                    return;
                }
                case ErgonP3Rules.Ex1E41:
                {
                    // Init_Angle: L = rr(-10, 10) -> VA; on set CastingAuraGlowEnd_00 + move_target POS (0, MAP 250); f0 INTERP f0-3 ACCEL;
                    //  f0 rain_line 109119298 -> custom 1 (End)
                    ErgonAiVar[ErgonRules.VA] = ErRr(-10, 10);
                    var s = ErgonBossPx;
                    SpawnErgonMoveTarget(s.x, 250, ErgonP3Rules.Ex1E41);
                    ErgonMoveTo(ErgonP3Rules.Get(ErgonP3Rules.Ex1E41), 0, 3, new Vector2(s.x, 250), 1);
                    Ex1RainEndAll();
                    return;
                }
                case ErgonP3Rules.Ex1E42:
                    ErgonAiVar[ErgonRules.VB] = 1; // T3 on (ERGON_3RD_CAST_01 + aura: client)
                    return;
                case ErgonP3Rules.Ex1E43:
                {
                    // Init_Angle: L = rr(-90, 90) -> VA; f0 109119302 -> custom 1 (Move), 109119298 -> custom 1 (End)
                    ErgonAiVar[ErgonRules.VA] = ErRr(-90, 90);
                    var s = ErgonBossPx;

                    for (int i = 0; i < ErgonObjRules.Cap; i++)
                    {
                        if (ErgonObjKind(i) == ErgonP3Obj.Ex1Clone75 && ErgonObjField(i, ErgonObjRules.Cur) != 2)
                        {
                            ExState(i, 2);
                            ErgonSetP(i, 3, ErgonObjX(i));
                            ErgonSetP(i, 4, ErgonObjY(i));
                            ErgonSetP(i, 5, s.x);
                            ErgonSetP(i, 6, s.y);
                        }
                    }

                    Ex1RainEndAll();
                    return;
                }
                case ErgonP3Rules.Ex1E44:
                    // Start the two lanes together. The receiving pair appears at +4200 ms.
                    ErgonAiVar[ErgonRules.VB] = 1;
                    Ex1AnimalPair(false);
                    return;
                case ErgonP3Rules.Ex1E45:
                    ErgonKillKind(ErgonP3Obj.Ex1BulletMgr); // f0 109119304 DESTROY + CastingAuraGlowEnd_00
                    return;
            }
        }

        void Ex1StepA14(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 1, e, pe))
            {
                int mt = ExMoveTarget(ErgonP3Rules.Ex1A14);

                if (mt >= 0)
                {
                    ExFaceTo(ErgonObjX(mt));
                    ErgonMoveTo(d, 1, 5, new Vector2(ErgonObjX(mt), ErgonObjY(mt)), 1); // SET DIRECTION + f1-5 ACCEL, R_ERGON_3RD_DASH
                }
            }

            if (ErFrame(d, 11, e, pe))
            {
                // rune_followobject 109119297 (0, -450); its Basic makes the water rune 109119296 (display, Aux bit 1)
                var at = ExBossRel(0, -450);
                int r = ErgonSpawn(ErgonP3Obj.Ex1Rune, at.x, at.y, ErDir, Array.Empty<float>());

                if (r >= 0)
                {
                    ExState(r, 0);
                    ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Aux] = 1;
                }
            }

            if (ErFrame(d, 30, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.Ex1E39, false);
            }
        }

        void Ex1StepE39(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 3, e, pe))
            {
                // VO_SKILL_14_2, WAVE_ST_04; 109119297 -> custom 0 (Move_0)
                int rune = ErgonP3Find(ErgonP3Obj.Ex1Rune);

                if (rune >= 0)
                {
                    ExState(rune, 1);
                    ErgonSetP(rune, 0, ErgonObjX(rune));
                    ErgonSetP(rune, 1, ErgonObjY(rune));
                    Emit("ErgonP3RuneDrop", ErgonAt(ErgonObjX(rune), ErgonObjY(rune)), 0, -1); // ERGON_3RD_MAGIC_CIRCLE_L_DROP
                }
            }

            if (ErFrame(d, 7, e, pe))
            {
                SpawnErgonMoveTarget(775, 150, ErgonP3Rules.Ex1E39); // VO_SKILL_14_3
            }

            if (ErFrame(d, 9, e, pe))
            {
                int mt = ExMoveTarget(ErgonP3Rules.Ex1E39);

                if (mt >= 0)
                {
                    ErgonMoveTo(d, 9, 12, new Vector2(ErgonObjX(mt), ErgonObjY(mt)), 1); // INTERP f9-12 ACCEL, R_ERGON_3RD_DASH
                }
            }

            if (ErFrame(d, 14, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.Ex1E40, false);
            }
        }

        static readonly int[] Ex1E40At = { ErgonP3Rules.Ex1FirstCircleMs, 2900, 5100 };

        void Ex1StepE40(ErgonRules.Act d, double e, double pe)
        {
            for (int k = 0; k < 3; k++)
            {
                if (ExAt(Ex1E40At[k], e, pe))
                {
                    switch (k)
                    {
                        case 0: Ex1SpawnAnimal(-275, 180, 1, 3900, 85, 0, 0); break;
                        case 1: Ex1SpawnAnimal(-20, 100, 1, 3900, 86, 0, 0); break;
                        default: Ex1SpawnAnimal(235, 180, 1, 3500, 65, -30, -85); break;
                    }
                }
            }

            // T2 CHECK TIME 100: no 109119297 in etc action 1 (Shot) -> E41
            if (ErEvery(e, pe, 100, false))
            {
                bool shot = false;

                for (int i = 0; i < ErgonObjRules.Cap && !shot; i++)
                {
                    shot = ErgonObjKind(i) == ErgonP3Obj.Ex1Rune && ErgonObjField(i, ErgonObjRules.Cur) == 2;
                }

                if (!shot)
                {
                    BeginErgonAct(ErgonP3Rules.Ex1E41, false);
                }
            }
        }

        void Ex1StepE41(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 4, e, pe))
            {
                // 109119297 -> custom 2 (Move_1): 1200 ms REVERSE ACCEL to the boss + (0, -80), then DESTROY
                int rune = ErgonP3Find(ErgonP3Obj.Ex1Rune);

                if (rune >= 0)
                {
                    var s = ErgonBossPx;
                    ExState(rune, 3);
                    ErgonSetP(rune, 0, ErgonObjX(rune));
                    ErgonSetP(rune, 1, ErgonObjY(rune));
                    ErgonSetP(rune, 2, s.x);
                    ErgonSetP(rune, 3, s.y - 80);
                }
            }

            if (ErFrame(d, 7, e, pe))
            {
                // VO_SKILL_14_4, MAGIC_CIRCLE_L_SUMMON, RunCircleBig_11 (0, -80); clone_75 109119302 (0, -80) ARG (0.75, 90, 450) / (0.75, -90, 450);
                //  water rune 109119296 DESTROY; DOUBLE_LINE_ST + rain_line (X0, Y0 - 80) ARG L + 180, (X1, Y1 - 80) ARG L (radius 350)
                var at = ExBossRel(0, -80);
                Ex1SpawnClone(ErgonP3Obj.Ex1Clone75, at.x, at.y, .75f, 90, 450);
                Ex1SpawnClone(ErgonP3Obj.Ex1Clone75, at.x, at.y, .75f, -90, 450);

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (ErgonObjKind(i) == ErgonP3Obj.Ex1Rune)
                    {
                        ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] &= ~1;
                    }
                }

                Ex1RainPair(350);
            }

            if (ErFrame(d, 21, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.Ex1E42, false);
            }
        }

        static readonly int[] Ex1E42At = { 500, 900, 3900, 4300 };

        void Ex1StepE42(ErgonRules.Act d, double e, double pe)
        {
            for (int k = 0; k < 4; k++)
            {
                if (ExAt(Ex1E42At[k], e, pe))
                {
                    switch (k)
                    {
                        case 0: Ex1SpawnAnimal(260, -60, -1, 5300, 75, 20, 0); break;
                        case 1: Ex1SpawnAnimal(260, -60, -1, 5300, 75, -20, 0); break;
                        case 2: Ex1SpawnAnimal(-75, -135, -1, 5600, 85, -5, -55); break;
                        default: Ex1SpawnAnimal(-75, 45, -1, 5600, 85, 5, 55); break;
                    }
                }
            }

            Ex1CloneShots(ErgonP3Obj.Ex1Clone75, e, pe, 200); // T3 CHECK TIME 200

            if (ErEvery(e, pe, 9000, false))
            {
                BeginErgonAct(ErgonP3Rules.Ex1E43, false); // T2
            }
        }

        void Ex1StepE43(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 6, e, pe))
            {
                // VO_SKILL_14_5, MAGIC_CIRCLE_L_SUMMON, RunCircleBig_11; clone_50 109119305 x 4 (0, -80) ARG (0.5, 0 / 90 / 180 / 270, 500);
                //  rain_line x 2 (radius 300)
                var at = ExBossRel(0, -80);

                for (int k = 0; k < 4; k++)
                {
                    Ex1SpawnClone(ErgonP3Obj.Ex1Clone50, at.x, at.y, .5f, 90 * k, 500);
                }

                Ex1RainPair(300);
            }

            if (ErFrame(d, 13, e, pe))
            {
                BeginErgonAct(ErgonP3Rules.Ex1E44, false);
            }
        }

        void Ex1StepE44(ErgonRules.Act d, double e, double pe)
        {
            if (ExAt(4200, e, pe))
            {
                Ex1AnimalPair(true);
            }

            Ex1CloneShots(ErgonP3Obj.Ex1Clone50, e, pe, 150); // T3 CHECK TIME 150

            if (ErEvery(e, pe, 10000, false))
            {
                BeginErgonAct(ErgonP3Rules.Ex1E45, false); // T2
            }
        }

        void Ex1StepE45(ErgonRules.Act d, double e, double pe)
        {
            if (ErFrame(d, 11, e, pe))
            {
                // Update_Action_Num (Saved + 1, Ex_On 0) + judge 109123368 + Proc T7 / T18 off / T19 off; SHAKING 4 200;
                //  109119305 -> custom 1 (End), 109119298 -> custom 1 (End); VO_SKILL_14_6, TIME_BULLET_EX_WHOOSH_ST, CastingForceEnd_03,
                //  INOUT RADIAL BLUR 1000; HP LOSS APPENDAGE OFF (not built)
                ErgonP3ExEnd();

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (ErgonObjKind(i) == ErgonP3Obj.Ex1Clone50 && ErgonObjField(i, ErgonObjRules.Cur) != 2)
                    {
                        ExState(i, 2);
                    }
                }

                Ex1RainEndAll();
            }

            // f13@2040 NEUTRALIZE LIMIT 0 (not built)
            if (e >= d.TotalMs)
            {
                EndErgonAct();
            }
        }

        // T3: a random clone in its basic action -> custom 0 (Shot); none -> T3 off (VB)
        void Ex1CloneShots(int kind, double e, double pe, double term)
        {
            var v = ErgonAiVar;

            if (v[ErgonRules.VB] == 0 || !ErEvery(e, pe, term, false))
            {
                return;
            }

            int live = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind && ErgonObjField(i, ErgonObjRules.Cur) == 0)
                {
                    live++;
                }
            }

            if (live == 0)
            {
                v[ErgonRules.VB] = 0;
                return;
            }

            int pick = ErRr(0, live - 1);

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind && ErgonObjField(i, ErgonObjRules.Cur) == 0 && pick-- == 0)
                {
                    Ex1CloneShot(i);
                    break;
                }
            }
        }

        // E41 / E43: rain_line (X0, Y0 - 80) ARG L + 180 and (X1, Y1 - 80) ARG L; X0 / Y0 = R (cos (L + 90), -sin (L + 90)), X1 / Y1 at L - 90
        void Ex1RainPair(float radius)
        {
            float l = ErgonAiVar[ErgonRules.VA];
            double r0 = ExRad(l + 90), r1 = ExRad(l - 90);
            var p0 = ExBossRel(radius * (float)Math.Cos(r0), -radius * (float)Math.Sin(r0) - 80);
            var p1 = ExBossRel(radius * (float)Math.Cos(r1), -radius * (float)Math.Sin(r1) - 80);
            Ex1SpawnRain(p0.x, p0.y, ErDir, l + 180);
            Ex1SpawnRain(p1.x, p1.y, ErDir, l);
            Emit("ErgonP3RainLine", Boss.Position, 0, -1); // ERGON_3RD_DOUBLE_LINE_ST
        }

        void Ex1SpawnRain(float x, float y, int dir, float angle)
        {
            ExState(ErgonSpawn(ErgonP3Obj.Ex1RainLine, x, y, dir, angle, x, y), 0);
        }

        void Ex1RainEndAll()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP3Obj.Ex1RainLine && ErgonObjField(i, ErgonObjRules.Cur) != 2)
                {
                    ExState(i, 2);
                    ErgonSetP(i, 1, ErgonObjX(i));
                    ErgonSetP(i, 2, ErgonObjY(i));
                }
            }
        }

        // Two branches sweep in from the same side. Mirror the entire relay
        // together, never roll the destination independently of the first pair.
        void Ex1AnimalPair(bool second)
        {
            if (!second)
            {
                Ex1SpawnAnimal(148, -80, -1, 6200, 36, 37, 0);
                Ex1SpawnAnimal(148, -80, -1, 6200, 36, -37, 0);
            }
            else
            {
                Ex1SpawnAnimal(-102, -156, -1, 6500, 43, -35, -165);
                Ex1SpawnAnimal(-102, -4, -1, 6500, 43, 35, 165);
            }
        }

        // ---------------- EX 1 objects ----------------

        bool Ex1ObjStep(int i, int b, int k)
        {
            switch (k)
            {
                case ErgonP3Obj.Ex1Rune: return Ex1RuneStep(i, b);
                case ErgonP3Obj.Ex1Clone75:
                case ErgonP3Obj.Ex1Clone50: return Ex1CloneStep(i, b, k == ErgonP3Obj.Ex1Clone50);
                case ErgonP3Obj.Ex1Laser: return Ex1LaserStep(i, b);
                case ErgonP3Obj.Ex1RainLine: return Ex1RainStep(i, b);
                case ErgonP3Obj.Ex1Animal: return Ex1AnimalStep(i, b);
                case ErgonP3Obj.Ex1BulletMgr: return Ex1BulletMgrStep(i, b);
            }

            return false;
        }

        // 109119297: Basic (water rune) / Move_0 (2000 REVERSE ACCEL y + 650; +2001: SOUND EX DOUBLE_LINE_ST, 1000 UNIFORM y + 30, rain_line
        //  (500, MAP 200) ARG 90 / (-500, MAP 200) ARG -90) / Shot (10 lasers r 240, 8000 -> stand) / Move_1 (1200 REVERSE ACCEL -> DESTROY)
        bool Ex1RuneStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i);

            switch (cur)
            {
                case 1:
                {
                    float fx = ErgonObjP(i, 0), fy = ErgonObjP(i, 1);
                    double u = Math.Min(1, st / 2000);
                    float y = fy + 650 * (float)(u * u);

                    if ((ErgonObj[b + ErgonObjRules.Aux] & 2) == 0 && st >= 2001)
                    {
                        ErgonObj[b + ErgonObjRules.Aux] |= 2;
                        ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
                        int dir = ErgonObj[b + ErgonObjRules.Dir];
                        Ex1SpawnRain(fx + dir * 500, 200, dir, 90);
                        Ex1SpawnRain(fx - dir * 500, 200, dir, -90);
                        Emit("ErgonP3RainLine", ErgonAt(fx, fy), 0, -1); // ERGON_3RD_DOUBLE_LINE_ST
                    }

                    if ((ErgonObj[b + ErgonObjRules.Aux] & 2) != 0)
                    {
                        y += 30 * (float)Math.Min(1, (TickIndex - ErgonObj[b + ErgonObjRules.Aux2]) / 60.0);
                    }

                    ErgonSetRowPos(i, fx, y);
                    return true;
                }
                case 2:
                    if (st >= 8000)
                    {
                        ExState(i, 0); // DELAY 8000 SET STAND ACTION
                    }

                    return true;
                case 3:
                {
                    double u = Math.Min(1, st / 1200);
                    float fx = ErgonObjP(i, 0), fy = ErgonObjP(i, 1);
                    ErgonSetRowPos(i, fx + (ErgonObjP(i, 2) - fx) * (float)(u * u), fy + (ErgonObjP(i, 3) - fy) * (float)(u * u));
                    return st < 1200;
                }
                default:
                    return ErgonObjMs(i) < 120000; // the boss's [parent dead] only
            }
        }

        void Ex1RuneShot(int rune)
        {
            ExState(rune, 2);
            Ex1Lasers(rune, 10, 240, 0, 300, 8000); // CREATE PASSIVEOBJECT CIRCLE 109120192 x 10, DISTANCE 240, ARG (id, 300, 8000)
        }

        // X9: point i at A = trunc(i 360 / n) + start, (cx + cos A D, cy + sin A D) engine degrees
        void Ex1Lasers(int owner, int count, float dist, float start, float rpmArg, float moveMs)
        {
            float cx = ErgonObjX(owner), cy = ErgonObjY(owner);
            int dir = ErgonObjDir(owner);
            int warmup = ErgonObjKind(owner) == ErgonP3Obj.Ex1Rune
                ? ErgonP3Rules.Ex1OpeningWarmupMs : ErgonP3Rules.Ex1CloneWarmupMs;

            for (int k = 0; k < count; k++)
            {
                float a = (int)(k * 360.0 / count) + start;
                double r = ExRad(a);
                float x = cx + dist * (float)Math.Cos(r), y = cy + dist * (float)Math.Sin(r);
                int l = ErgonSpawn(ErgonP3Obj.Ex1Laser, x, y, dir, rpmArg * .01f, moveMs, cx, cy, dist, a, 2000, warmup);

                if (l >= 0)
                {
                    ExState(l, 0);
                    ErgonObj[l * ErgonObjRules.Stride + ErgonObjRules.Aux] = owner + 1;
                }
            }

            Emit("ErgonP3RuneLaser", ErgonAt(cx, cy), count, -1); // ERGON_3RD_LASER_S_ST_01
        }

        // 109120192: revolves round its rune (X9) pointing outwards (getAngle(rune) + 180, CHECK TIME EX 25); f1@1200 for clones, stretched intro for the opening volley;
        //  CHECK TIME EX 50: crystals in RECT (Laser_Length, 5) ANGLE Current_Angle -> stack +5 + APPEND HIT (Laser.atk -30), HP LOSS 1 x grade,
        //  gauge -8 x n / -3 x n; length cut at the first Loop time-bullet circle (as PR-A7); Move_Time -> End 1200 (f6@360 DESTROY)
        // Use whole ticks. Subtracting 16.666... from a float age can count a 50 ms boundary twice.
        public bool ErgonEx1LaserPulse(int i)
        {
            if (ErgonObjKind(i) != ErgonP3Obj.Ex1Laser || ErgonObjField(i, ErgonObjRules.Cur) != 0) return false;
            int warmup = (int)ErgonObjP(i, 7);
            if (warmup <= 0) warmup = ErgonP3Rules.Ex1LaserIntroMs;
            int elapsed = TickIndex - ErgonObjField(i, ErgonObjRules.Born) - warmup * 60 / 1000;
            return elapsed > 0 && elapsed % ErgonP3Rules.Ex1LaserPeriodTicks == 0;
        }

        // Match the small crystal marker drawn at half character height. A clipped beam ends at cover.
        public bool ErgonEx1BeamTouches(PlayerState p, float x, float y, float angle, float length)
        {
            if (length <= 1f || !ErgonCanHit(p)) return false;
            var pos = ErgonPx(p.Position);
            double dx = pos.x - x, dy = pos.y - ErgonP3CrystalHeight(p) - y;
            double rad = angle * Math.PI / 180, ux = Math.Cos(rad), uy = -Math.Sin(rad);
            double along = dx * ux + dy * uy;
            return along >= 0 && along < length && Math.Abs(dx * uy - dy * ux) <= ErgonP3Rules.Ex1CrystalRadius + 2.5;
        }

        bool Ex1LaserStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double age = ErgonObjMs(i);

            if (cur == 1)
            {
                return ExStMs(i) < 360;
            }

            double a = ErgonObjP(i, 5) + .006 * ErgonObjP(i, 0) * age;
            double r = ExRad(a);
            float x = ErgonObjP(i, 2) + ErgonObjP(i, 4) * (float)Math.Cos(r), y = ErgonObjP(i, 3) + ErgonObjP(i, 4) * (float)Math.Sin(r);
            ErgonSetRowPos(i, x, y);
            float ang = (float)-a; // outwards in the up-positive convention
            float len = ErNaLaserLength(x, y, ang);
            ErgonSetP(i, 6, len);

            if (age >= ErgonObjP(i, 1))
            {
                ExState(i, 1);
                return true;
            }

            if (ErgonEx1LaserPulse(i))
            {
                foreach (var p in Players)
                {
                    if (ErgonEx1BeamTouches(p, x, y, ang, len))
                    {
                        ErgonP3Hurt(i, p, -30, 5, 1, 8, 3, "ergon3_rune_laser", false);
                    }
                }
            }

            return true;
        }

        // 109119302 / 109119305: Basic: 1000 ms ACCEL by Move_Distance along Start_Angle (x by direction); Shot (custom 0): lasers
        //  (75: 8 r 200 START ANGLE 11 ARG (id, 200, 8000); 50: 4 r 120 START ANGLE rr(30, 60) ARG (id, 350, 10000)), then SET STAND ACTION;
        //  75 Move (custom 1): 1500 REVERSE ACCEL to the boss -> DESTROY; 50 End (custom 1): 2000 ms -> DESTROY
        void Ex1SpawnClone(int kind, float x, float y, float scale, float startAngle, float dist)
        {
            int dir = ErDir;
            double r = ExRad(startAngle);
            float tx = x + dir * dist * (float)Math.Cos(r), ty = y - dist * (float)Math.Sin(r);
            ExState(ErgonSpawn(kind, x, y, dir, scale, startAngle, dist, x, y, tx, ty), 0);
        }

        void Ex1CloneShot(int i)
        {
            ExState(i, 1);
            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = 1;

            if (ErgonObjKind(i) == ErgonP3Obj.Ex1Clone75)
            {
                Ex1Lasers(i, 8, 200, 11, 200, 8000);
            }
            else
            {
                Ex1Lasers(i, 4, 120, ErRr(30, 60), 350, 10000);
            }
        }

        bool Ex1CloneStep(int i, int b, bool fifty)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur];
            double st = ExStMs(i);

            switch (cur)
            {
                case 1:
                    if (st >= (fifty ? 10000 : 8000))
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = 0;
                        ErgonObj[b + ErgonObjRules.Cnt] = TickIndex;
                    }

                    return true;
                case 2:
                    if (fifty)
                    {
                        return st < 2000;
                    }
                    else
                    {
                        double u = Math.Min(1, st / 1500);
                        float fx = ErgonObjP(i, 3), fy = ErgonObjP(i, 4);
                        ErgonSetRowPos(i, fx + (ErgonObjP(i, 5) - fx) * (float)(u * u), fy + (ErgonObjP(i, 6) - fy) * (float)(u * u));
                        return st < 1500;
                    }
                default:
                {
                    double u = Math.Min(1, ErgonObjMs(i) / 1000), k = 2 * u - u * u;
                    float fx = ErgonObjP(i, 3), fy = ErgonObjP(i, 4);
                    ErgonSetRowPos(i, fx + (ErgonObjP(i, 5) - fx) * (float)k, fy + (ErgonObjP(i, 6) - fy) * (float)k);
                    return ErgonObjMs(i) < 120000;
                }
            }
        }

        // 109119298: Start 2240 (2000 160 80): INTERP f0-1 (0 .. 2160) ACCEL 100 along Angle + 90; f2@2160 -> Loop: CHECK TIME 250 crystals in
        //  RECT 2000 x 1000 (X10) -> stack +20 + APPEND HIT (RainLine.atk -50), HP LOSS 2 x grade, gauge -6 x n / -2 x n;
        //  End (custom 1, 1000 80): INTERP f0-1 (0 .. 1080) ACCEL 300 along Angle - 90, f1@1000 DESTROY
        public const float ErgonRainWidth = 2000f, ErgonRainDepth = 1000f, ErgonRainOffset = 480f;
        public const int ErgonRainMoveMs = 2160, ErgonRainPulseMs = 250;
        public const float ErgonRainTravel = 100f;

        bool Ex1RainStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];
            double st = ExStMs(i), prev = st - 1000.0 / 60.0;
            float a = ErgonObjP(i, 0), fx = ErgonObjP(i, 1), fy = ErgonObjP(i, 2);

            switch (cur)
            {
                case 0:
                {
                    double u = Math.Min(1, st / ErgonRainMoveMs), k = 2 * u - u * u, r = ExRad(a + 90);
                    ErgonSetRowPos(i, fx + dir * ErgonRainTravel * (float)(k * Math.Cos(r)), fy - ErgonRainTravel * (float)(k * Math.Sin(r)));

                    if (st >= ErgonRainMoveMs)
                    {
                        ExState(i, 1);
                    }

                    return true;
                }
                case 1:
                    if (ErEvery(st, prev, ErgonRainPulseMs, false))
                    {
                        double r = ExRad(a - 90);
                        float ox = ErgonObjX(i) + dir * ErgonRainOffset * (float)Math.Cos(r), oy = ErgonObjY(i) - ErgonRainOffset * (float)Math.Sin(r);

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p) && CrystalInRect(p, ox, oy, a, dir, ErgonRainWidth, ErgonRainDepth, -ErgonRainWidth * .5f))
                            {
                                ErgonP3Hurt(i, p, -50, 20, 2, 6, 2, "ergon3_rain_line", false);
                            }
                        }
                    }

                    return true;
                default:
                {
                    double u = Math.Min(1, st / 1080), k = 2 * u - u * u, r = ExRad(a - 90);
                    ErgonSetRowPos(i, fx + dir * 300 * (float)(k * Math.Cos(r)), fy - 300 * (float)(k * Math.Sin(r)));
                    return st < 1000;
                }
            }
        }

        // Cover activates before the carrier starts moving at 640 ms.
        //  Move: CHECK TIME 100: angle += (Last - Start) / (Move_Time x 0.01); before Move_Time SET SPEED (Speed cos, -Speed sin) (X11), then
        //  speed 0 -> End 440 (f6@360 DESTROY)
        void Ex1SpawnAnimal(float ox, float oy, int dir, float moveMs, float speed, float start, float last)
        {
            var at = ExBossRel(ox, oy);
            dir *= ErDir;
            int i = ErgonSpawn(ErgonP3Obj.Ex1Animal, at.x, at.y, dir, moveMs, speed, start, last, start, 0, 0, at.x, at.y);

            if (i < 0)
            {
                return;
            }

            ExState(i, 0);
            int c = SpawnErgonTbCircle(at.x, at.y, -1, moveMs, ErgonP3Rules.Ex1CoverRadius, ErgonP3Rules.Ex1CircleStartMs, moveMs + 800, 0);
            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] = c + 1;
            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2] = TickIndex;
            Emit("ErgonP3ExAnimal", ErgonAt(at.x, at.y), 0, -1); // R_ERGON_3RD_SELFIE_APPEAR
        }

        bool Ex1AnimalStep(int i, int b)
        {
            int cur = ErgonObj[b + ErgonObjRules.Cur], dir = ErgonObj[b + ErgonObjRules.Dir];
            double st = ExStMs(i), prev = st - 1000.0 / 60.0;
            float x = ErgonObjP(i, 7), y = ErgonObjP(i, 8);

            if (cur == 1)
            {
                x += ErgonObjP(i, 5) * FixedStep;
                y += ErgonObjP(i, 6) * FixedStep;
                ErgonSetP(i, 7, x);
                ErgonSetP(i, 8, y);
                ErgonSetRowPos(i, x, y);

                if (ErEvery(st, prev, 100, false))
                {
                    float move = ErgonObjP(i, 0), unit = (ErgonObjP(i, 3) - ErgonObjP(i, 2)) / (move * .01f), ang = ErgonObjP(i, 4) + unit;
                    ErgonSetP(i, 4, ang);

                    if (st < move)
                    {
                        double r = ExRad(ang);
                        ErgonSetP(i, 5, dir * (int)(ErgonObjP(i, 1) * Math.Cos(r)));
                        ErgonSetP(i, 6, (int)(-ErgonObjP(i, 1) * Math.Sin(r)));
                    }
                    else
                    {
                        ErgonSetP(i, 5, 0);
                        ErgonSetP(i, 6, 0);
                        ExState(i, 2);
                        Emit("ErgonP3ExAnimalEnd", ErgonAt(x, y), 0, -1); // R_ERGON_3RD_SELFIE_DISAPPEAR
                    }
                }
            }

            // the circle follows for Following_Time (Move_Time + 800)
            int c = ErgonObj[b + ErgonObjRules.Aux] - 1;

            if (ExRowIs(c, ErgonP3Obj.TbCircle) && ErgonObjField(c, ErgonObjRules.Born) == ErgonObj[b + ErgonObjRules.Aux2] && ErgonObjMs(c) < ErgonObjP(c, 3))
            {
                ErgonSetRowPos(c, ErgonObjX(i), ErgonObjY(i));
            }

            switch (cur)
            {
                case 0:
                    if (st >= 640)
                    {
                        ExState(i, 1);
                    }

                    return true;
                case 1:
                    return true;
                default:
                    return st < 360;
            }
        }

        // 109119304: CHECK TIME 2000: a random character; Map_Num 0 -> 1 -> 2 -> 3 -> 0: line_boom 109120195 ARG (angle, 200) (Pre 1000, Out 5000):
        //  0 (MAP 0, t.y + rr(-150, 150)) rs(-5, 5); 1 (t.x + rr(-300, 300), MAP -200) rs(265, 275); 2 (MAP 1800, t.y + rr(-150, 150)) rs(175, 185);
        //  3 (t.x + rr(-300, 300), MAP 700) rs(85, 95); direction = the manager's (X12)
        bool Ex1BulletMgrStep(int i, int b)
        {
            double age = ErgonObjMs(i);

            if (ErEvery(age, age - 1000.0 / 60.0, 2000, false))
            {
                var one = new PlayerState[1];

                if (ErgonP3RandomTargets(one, 1) > 0)
                {
                    var t = ErgonPx(one[0].Position);
                    int dir = ErgonObj[b + ErgonObjRules.Dir], map = ErgonObj[b + ErgonObjRules.Cnt];
                    ErgonObj[b + ErgonObjRules.Cnt] = (map + 1) % 4;

                    switch (map)
                    {
                        case 0:
                            SpawnErgonLineBoom(0, t.y + ErRr(-150, 150), 0, dir, ErHalf() ? -5 : 5, 200, 1000, 5000);
                            break;
                        case 1:
                            SpawnErgonLineBoom(t.x + dir * ErRr(-300, 300), -200, 0, dir, ErHalf() ? 265 : 275, 200, 1000, 5000);
                            break;
                        case 2:
                            SpawnErgonLineBoom(1800, t.y + ErRr(-150, 150), 0, dir, ErHalf() ? 175 : 185, 200, 1000, 5000);
                            break;
                        default:
                            SpawnErgonLineBoom(t.x + dir * ErRr(-300, 300), 700, 0, dir, ErHalf() ? 85 : 95, 200, 1000, 5000);
                            break;
                    }
                }
            }

            return age < 120000; // [parents dead] / E45 f0 DESTROY
        }
    }
}
