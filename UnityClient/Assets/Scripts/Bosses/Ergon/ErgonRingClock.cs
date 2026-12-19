using System;
using O = DnfRaidDemo.ErgonObjRules;
using K = DnfRaidDemo.ErgonP3Obj;

namespace DnfRaidDemo
{
    // Advance by elapsed simulation ticks, not a new percentage of an
    // already interpolated segment every time a snapshot arrives.
    internal struct ErgonLocalMotion
    {
        float remaining, span;
        int previousTick;
        bool initialized;

        public float Blend(int tick, float seconds)
        {
            int delta = tick - previousTick;
            previousTick = tick;
            if (!initialized || delta < 0 || delta > 2)
            {
                initialized = true;
                remaining = span = 0;
                return 1f;
            }
            if (delta > 0) span = remaining += delta;
            float step = Math.Max(0f, seconds) * 60f;
            remaining = Math.Max(0f, Math.Min(1f, remaining - step));
            if (remaining < .00001f) remaining = 0f;
            return span > 0f ? 1f - remaining / span : 1f;
        }
    }

    // Signed, presentation-only displacement. IMGUI can draw a player more
    // than once per frame. Never advance the offset twice in that frame.
    internal struct ErgonBodyPivot
    {
        int frame;
        float current;
        bool initialized;
        public float Step(int now, float seconds, float target)
        {
            if (initialized && frame == now) return current;
            if (!initialized || now != frame + 1) current = target;
            else
            {
                float maxStep = 270f * Math.Max(0f, seconds);
                current += Math.Min(maxStep, Math.Max(-maxStep, target - current));
            }
            initialized = true;
            frame = now;
            return current;
        }
    }

    // World-space lane remaining from the current damage check to the final one.
    // Use the replicated action tick even on frames interpolated between snapshots.
    internal struct ErgonLaneClock
    {
        public float X, Y, Length, Width, Angle;
        public int Dir, Age, Lead, Live;

        static float Sweep(float origin, float end, int tick, int startMs, int endMs)
        {
            double u = Math.Max(0, Math.Min(1, (tick * 1000.0 / 60 - startMs) / (endMs - startMs)));
            return (float)(origin + (end - origin) * (2 * u - u * u));
        }

        public static bool Dash(RaidSimulation s, int row, out ErgonLaneClock lane)
        {
            lane = default;
            bool ex = row < 0;
            int act = ex ? ErgonP3Rules.X23E57 : ErgonP3Rules.Act12_02;
            if (ex && s.ErgonAction != act) return false;
            var v = s.ErgonAiVar;
            var frames = ErgonP3Rules.Get(act).Start;
            int startMs = frames[ex ? 14 : 4];
            int first = ErgonP3Rules.X23DueTick(startMs);
            int end = ErgonP3Rules.X23DueTick(frames[ex ? 20 : 9]);
            int lead = ex ? first - ErgonP3Rules.X23DueTick(frames[6])
                : first + ErgonP3Rules.Dash12TrackMs * 60 / 1000;
            int tick = s.TickIndex - v[ErgonRules.VTick];
            bool tracking = !ex && s.ErgonAction != act;
            int age = tracking ? s.TickIndex - s.ErgonObjField(row, O.Born) : tick - first + lead;
            if (age < 0 || age >= lead + end - first || (tracking && s.ErgonObjField(row,O.Aux2) != 0)) return false;

            lane.Age = age;
            lane.Lead = lead;
            lane.Live = end - first;
            lane.Width = ex ? ErgonP3Rules.X23ThrustDepth : ErgonP3Rules.Dash12Depth;
            lane.Y = ex ? RaidSimulation.ErgonPx(s.Boss.Position).y : s.ErgonObjY(row);
            var g = s.ErgonRoomGeo;
            if (tracking)
            {
                // The side has not yet been picked. Both directions are still possible.
                lane.Dir = 1;
                lane.X = g.MinX - 16;
                lane.Length = g.MaxX - g.MinX + 32;
                return true;
            }

            int dir = lane.Dir = s.ErgonFacing;
            float origin = dir > 0 ? g.MinX : g.MaxX;
            float target = ex ? origin + dir * 1450 : Math.Max(g.MinX, Math.Min(g.MaxX, origin + dir * 1250));
            if (tick >= first)
            {
                origin = v[ex ? ErgonRules.VB : ErgonRules.VFromX] / 16f;
                target = v[ex ? ErgonRules.VD : ErgonRules.VToX] / 16f;
            }
            // E57 applies its free move before BodyBoxHitsB. A12 checks the previous
            // position, then StepErgonMove advances the boss at the end of the tick.
            int offset = ex ? 0 : -1;
            int finishMs = frames[ex ? 22 : 9];
            float tail = Sweep(origin, target, Math.Max(first,tick) + offset, startMs, finishMs);
            float last = Sweep(origin, target, end - 1 + offset, startMs, finishMs);
            lane.X = tail + dir * ErgonP3Rules.X23ThrustOffset;
            lane.Length = (last - tail) * dir + ErgonP3Rules.X23ThrustWidth;
            return true;
        }

        // SplitStaff changes motion at 1000 ms, before its 1080 ms travel completes.
        // Rotate starts at tick 60. The first hit is after stepping once on tick 61.
        const int SplitTurn = 60, SplitLife = 90;
        static readonly float[] SplitTravel = BuildTravel();
        static float[] BuildTravel()
        {
            var d = new float[SplitLife];
            float speed = 500;
            for (int t = 1; t < SplitLife; t++)
            {
                if (t % 3 == 0) speed = (float)Math.Round(speed * 1.1f * 100) / 100;
                d[t] = d[t-1] + speed * RaidSimulation.FixedStep;
            }
            return d;
        }

        static float Release(float from, float to)
        {
            const double u = 1000.0 / 1080;
            return (float)Math.Round((from + (to - from) * (float)(2*u-u*u)) * 8) / 8;
        }

        public static bool Split(RaidSimulation s, int row, out ErgonLaneClock lane)
        {
            lane = default;
            int t = s.TickIndex - s.ErgonObjField(row, O.Born);
            if (t < 0 || t >= SplitTurn + SplitLife) return false;
            lane.Dir = 1;
            lane.Angle = s.ErgonObjP(row, 0);
            lane.Age = t;
            lane.Lead = SplitTurn + 1;
            lane.Live = SplitLife - 1;
            int step = Math.Max(1, t - SplitTurn);
            float x = s.ErgonObjX(row), y = s.ErgonObjY(row);
            double a = lane.Angle * Math.PI / 180;
            float dx = (float)Math.Cos(a), dy = -(float)Math.Sin(a);
            if (t <= SplitTurn)
            {
                x = Release(s.ErgonObjP(row, 4), s.ErgonObjP(row, 2)) + dx * SplitTravel[1];
                y = Release(s.ErgonObjP(row, 5), s.ErgonObjP(row, 3)) + dy * SplitTravel[1];
            }
            const float radius = ErgonP3Rules.SplitStaffRadius;
            lane.X = x - dx * radius;
            lane.Y = y - dy * radius;
            lane.Width = 2 * radius;
            lane.Length = SplitTravel[SplitLife-1] - SplitTravel[step] + lane.Width;
            return true;
        }

        public static float MirroredAngle(float angle, int dir) => angle * dir;
    }

    // The deadline is an absolute simulation tick, including start-up and the
    // extra hit tick of NaExpRing. No countdown is inferred from sprite age.
    internal struct ErgonRingClock
    {
        public int Row, Due, Duration, Rank;
        public float Radius;
        public float Depth;
        public bool Active;

        static int Ticks(float ms) => (int)Math.Ceiling(ms * 60.0 / 1000.0 - 1e-7);
        static bool Read(RaidSimulation s, int i, out ErgonRingClock ring)
        {
            ring = default;
            int k = s.ErgonObjKind(i);
            if (k != K.X23Ring0 && k != K.X23Ring1 && k != K.ExpRing && k != K.NaExpRing &&
                k != K.NaBoomOut1 && k != K.Ex4BoomOut) return false;
            int born = s.ErgonObjField(i, O.Born), cur = s.ErgonObjField(i, O.Cur);
            int cnt = s.ErgonObjField(i, O.Cnt);
            ring.Row = i;
            ring.Depth = 1f;
            if (k == K.NaBoomOut1 || k == K.Ex4BoomOut)
            {
                // These are four hits over 180 ms. Keep the boundary through
                // the whole burst, without numbering the individual hits.
                if (cnt >= 4 || s.TickIndex - born < 12) return false;
                ring.Radius = 300;
                ring.Depth = ErgonRules.Rate; // these two bursts use ground distance (dy / Rate)
                ring.Due = born + 75;
                ring.Duration = 63;
                ring.Active = cnt > 0;
                return true;
            }
            bool picked = k == K.X23Ring0;
            int last = picked ? 3 : 2;
            if (cur > last) return false;
            int delay = k == K.NaExpRing ? 1 : 0;
            ring.Radius = (picked || k == K.X23Ring1 ? 1.25f : 150f) * s.ErgonObjP(i, picked ? 0 : 1);
            if (ring.Radius <= 0) return false;
            int length = Ticks(s.ErgonObjP(i, picked ? 2 : 0));
            ring.Duration = length + (picked ? 0 : 72) + delay;
            if (cur == last)
            {
                ring.Due = cnt + delay;
                if (s.TickIndex - ring.Due > 6) return false;
                ring.Active = s.TickIndex >= ring.Due;
                return true;
            }
            int start = cnt != 0 ? cnt : born;
            if (picked && cur < 2)
            {
                // The boss selects this kind of ring randomly. Only the
                // selected generation has an announced activation tick.
                var v = s.ErgonAiVar;
                if ((s.ErgonAction != ErgonP3Rules.X23E46 && s.ErgonAction != ErgonP3Rules.X23E47) ||
                    v[ErgonRules.VA] != i + 1 || v[ErgonRules.VB] != born || v[ErgonRules.VC] <= s.TickIndex)
                    return false;
                start = v[ErgonRules.VC];
            }
            else if (cur == 0) start = born + 72;
            ring.Due = start + length + delay;
            return true;
        }

        // One non-musical warning for each distinct upcoming deadline. A
        // multi-hit burst, overlapping circles and repaint passes share it.
        public const int WarningTicks = 18;
        public static bool TakeWarning(ErgonRingClock[] sorted, int count, int now, ref int lastDue)
        {
            for (int i = 0; i < count; ++i)
            {
                var r = sorted[i];
                if (r.Active || r.Due <= now || r.Due <= lastDue) continue;
                if (r.Due - now > WarningTicks) break;
                lastDue = r.Due;
                return true;
            }
            return false;
        }

        public static int Collect(RaidSimulation s, ErgonRingClock[] sorted)
        {
            int count = 0;
            if (!s.ErgonPhase3 || s.ErgonObj == null) return 0;
            for (int i = 0; i < O.Cap; i++)
            {
                if (!Read(s, i, out var r)) continue;
                int at = count++;
                while (at > 0 && sorted[at - 1].Due > r.Due)
                {
                    sorted[at] = sorted[at - 1];
                    at--;
                }
                sorted[at] = r;
            }
            int rank = 0, previous = int.MinValue;
            for (int j = 0; j < count; j++)
            {
                if (sorted[j].Active) continue;
                if (sorted[j].Due != previous) rank++;
                previous = sorted[j].Due;
                sorted[j].Rank = rank;
            }
            return count;
        }
    }
}
