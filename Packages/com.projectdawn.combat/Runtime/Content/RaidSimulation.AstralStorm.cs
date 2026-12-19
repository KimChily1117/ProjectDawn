using System;
using ProjectDawn.Combat;
using E = DnfRaidDemo.ElementalistEngineSource;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    //  Research/HANDOFF-newjob-feedback-20261201.md 4라운드, Tools/BuildRestoredElementalist.py astral_storm). Snapshot v87.
    public partial class PlayerState
    {
        public uint RestoredAstralRng;          // the cast's own xorshift state (rand() of the engine; boss RNG untouched)
        public int RestoredAstralFired;         // drop ticks done (0..AstralCount)
        public bool RestoredAstralStopped;      // early stop (attack / skill key): drops end, the finish comes at once
        public float RestoredAstralFinishAt;    // post-release action time (s) of the finish; < 0 = not yet known
        public bool RestoredAstralFinished;     // the five finish crystals were placed
        public int RestoredAstralRadius, RestoredAstralRadiusFrom; // R (px) and the lerp start value
        public float RestoredAstralRadiusStart; // post-release action time (s) the lerp started (engine [0x1a578])
        public bool RestoredAstralGrow;         // engine [0x1a580]: 1 = heading to static[7] (no direction key)
        public int RestoredAstralRadiusTicks;   // 50 ms radius timer ticks done
        public float RestoredAstralAimX, RestoredAstralAimY; // cursor offset from the caster in source px (x world axis, y = DNF y, down +)
        public int RestoredAstralStartTick;     // state timer start (static[0] 500 ms stop guard)
    }

    public partial class RaidSimulation
    {
        static bool IsAstralStorm(SkillDef d) => d != null && d.OwnerJob == CharacterJob.FemaleElementalist && d.SourceListIndex == 74;

        // MSVC rand(): 15 bits. The engine draws distance, angle, element, mirror for each crystal in that order (1435405b0, 143548890).
        static int AstralRand(PlayerState p)
        {
            uint x = p.RestoredAstralRng;

            if (x == 0)
            {
                x = 0x9E3779B9u;
            }

            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            p.RestoredAstralRng = x;
            return (int)((x >> 16) & 0x7fff);
        }

        void BeginAstralStorm(PlayerState p)
        {
            uint seed = _initialSeed ^ (uint)TickIndex * 0x9E3779B1u ^ (uint)(p.Id + 1) * 0x85EBCA77u ^ (uint)p.ActionSequence * 0xC2B2AE3Du;
            seed ^= seed >> 15;
            seed *= 0x2C1B3C6Du;
            seed ^= seed >> 12;

            if (seed == 0)
            {
                seed = 1;
            }

            p.RestoredAstralRng = seed;
            p.RestoredAstralFired = 0;
            p.RestoredAstralStopped = false;
            p.RestoredAstralFinished = false;
            p.RestoredAstralFinishAt = -1f;
            p.RestoredAstralRadius = p.RestoredAstralRadiusFrom = E.AstralRadiusStartPx;
            p.RestoredAstralRadiusStart = -1f;
            p.RestoredAstralGrow = true;
            p.RestoredAstralRadiusTicks = 0;
            p.RestoredAstralAimX = E.AstralCursorAheadPx * (p.Facing < 0 ? -1 : 1);
            p.RestoredAstralAimY = 0f;
            p.RestoredAstralStartTick = TickIndex;
        }

        // Engine distance 1469a0760: sqrt(dx^2 + (int)(dy / 0.29)^2), truncated.
        static int AstralDistance(float dx, float dy)
        {
            int ix = (int)dx, iy = (int)(((int)dy) / (E.AstralYRatioPct * .01f));
            return (int)Math.Sqrt((double)ix * ix + (double)iy * iy);
        }

        // Cursor (141c5d633 / 141c561e0 / 141c5be80): velocity level[7] / level[8] px/s per held axis, x 0.8 when both axes are held;
        //  the object moves pixel by pixel and a step that leaves level[6] px (ellipse distance) from the caster is refused.
        static void MoveAstralCursor(PlayerState p, V move, float dt)
        {
            int dx = move.x > .3f ? 1 : move.x < -.3f ? -1 : 0, dy = move.y > .3f ? -1 : move.y < -.3f ? 1 : 0; // sim y up = DNF y down
            if (dx == 0 && dy == 0)
            {
                return;
            }

            float diag = dx != 0 && dy != 0 ? .8f : 1f;
            float tx = p.RestoredAstralAimX + dx * E.AstralCursorSpeedX * diag * dt,
                ty = p.RestoredAstralAimY + dy * E.AstralCursorSpeedY * diag * dt;
            p.RestoredAstralAimX = AstralClampAxis(tx, p.RestoredAstralAimX, p.RestoredAstralAimY, true);
            p.RestoredAstralAimY = AstralClampAxis(ty, p.RestoredAstralAimX, p.RestoredAstralAimY, false);
        }

        static float AstralClampAxis(float target, float x, float y, bool xAxis)
        {
            float from = xAxis ? x : y;

            if (AstralDistance(xAxis ? target : x, xAxis ? y : target) <= E.AstralCursorRangePx)
            {
                return target;
            }

            float step = target > from ? 1f : -1f, at = from;

            while ((target - at) * step >= 1f && AstralDistance(xAxis ? at + step : x, xAxis ? y : at + step) <= E.AstralCursorRangePx)
            {
                at += step;
            }

            return at;
        }

        // 50 ms radius timer (1435405b0 at 143540955): toward static[7] with no direction key, static[6] with one.
        static void UpdateAstralRadius(PlayerState p, V move, float now)
        {
            int nowMs = (int)Math.Round(now * 1000f);

            if (p.RestoredAstralRadiusStart < 0f)
            {
                p.RestoredAstralRadiusStart = now + E.AstralRadiusSwingMs * .001f;
            }

            if (p.RestoredAstralRadiusFrom < E.AstralRadiusMinPx)
            {
                p.RestoredAstralRadiusFrom = E.AstralRadiusStartPx;
            }

            bool idle = Math.Abs(move.x) <= .3f && Math.Abs(move.y) <= .3f;
            int target, span;

            if (idle)
            {
                target = E.AstralRadiusMaxPx;

                if (!p.RestoredAstralGrow)
                {
                    p.RestoredAstralGrow = true;
                    p.RestoredAstralRadiusStart = now;
                    p.RestoredAstralRadiusFrom = p.RestoredAstralRadius;
                }

                span = target - p.RestoredAstralRadiusFrom;
            }
            else
            {
                target = E.AstralRadiusMinPx;

                if (p.RestoredAstralGrow)
                {
                    p.RestoredAstralGrow = false;
                    p.RestoredAstralRadiusStart = now;
                    p.RestoredAstralRadiusFrom = p.RestoredAstralRadius;
                }

                span = p.RestoredAstralRadiusFrom - target;
            }

            int duration = span * E.AstralRadiusSwingMs / (E.AstralRadiusMaxPx - E.AstralRadiusMinPx);
            int elapsed = nowMs - (int)Math.Round(p.RestoredAstralRadiusStart * 1000f);
            p.RestoredAstralRadius = Lerp14731cd90(p.RestoredAstralRadiusFrom, target, elapsed, duration);
        }

        static int Lerp14731cd90(int a, int b, int n, int total)
        {
            if (n >= total)
            {
                return b;
            }

            if (n <= 0)
            {
                return a;
            }

            return (int)((float)a + (float)(b - a) * n / total);
        }

        int AstralElement(PlayerState p)
        {
            bool pre = p.RestoredPreAssimilateProfile;
            int f = pre ? E.AstralPreWeightFire : E.AstralWeightFire,
                w = pre ? E.AstralPreWeightWater : E.AstralWeightWater,
                d = pre ? E.AstralPreWeightDark : E.AstralWeightDark,
                l = pre ? E.AstralPreWeightLight : E.AstralWeightLight;
            int sum = f + w + d + l;

            if (sum == 0)
            {
                return RaidElementRules.Fire;
            }

            int r = AstralRand(p) % sum;

            if (r < f)
            {
                return RaidElementRules.Fire;
            }

            r -= f;

            if (r < w)
            {
                return RaidElementRules.Water;
            }

            r -= w;

            if (r < d)
            {
                return RaidElementRules.Dark;
            }

            return RaidElementRules.Light;
        }

        // Places one crystal: its crash zone and its explosion zone (hit pair 2k / 2k+1) at caster + cursor + (dx, dy) px.
        void PlaceAstralCrystal(PlayerState p, SkillDef def, int pairIndex, float dxPx, float dyPx, float fall)
        {
            int element = AstralElement(p);
            bool mirror = AstralRand(p) % 2 == 0;
            int facing = mirror ? -p.Facing : p.Facing;

            if (facing == 0)
            {
                facing = 1;
            }

            var origin = p.Position + new V((p.RestoredAstralAimX + dxPx) * ElementPixelX, -(p.RestoredAstralAimY + dyPx) * ElementPixelY);
            int id = (int)def.Id;

            foreach (var z in Zones)
            {
                if (!SameSpell(z, p, id) || (z.HitIndex >> 1) != pairIndex)
                {
                    continue;
                }

                var hit = def.Hits[z.HitIndex];
                // HitSpec offsets = origin + box centre; the box centre part (scaled) mirrors with the crystal.
                float centreX = hit.Offset.x - AstralOriginX(def, z.HitIndex);
                z.Center = origin + new V(centreX * facing, hit.Offset.y - AstralOriginY(def, z.HitIndex));
                z.Facing = facing;
                z.RestoredGateElementMask = 1 << element;

                if (fall >= 0f)
                {
                    z.Age = (z.HitIndex & 1) == 0 ? -fall : -(fall + E.AstralExpAfterCrashMs * .001f);
                }
            }
        }

        // The def's origin of hit h (cursor start + finish ring offset); HitSpec.Offset minus it = the scaled box centre.
        static float AstralOriginX(SkillDef def, int h)
        {
            int pair = h >> 1;
            float ox = E.AstralCursorAheadPx;

            if (pair >= E.AstralCount)
            {
                ox += AstralRing(pair - E.AstralCount, out _);
            }

            return ox * ElementPixelX;
        }

        static float AstralOriginY(SkillDef def, int h)
        {
            int pair = h >> 1;

            if (pair < E.AstralCount)
            {
                return 0f;
            }

            AstralRing(pair - E.AstralCount, out int dy);
            return -dy * ElementPixelY;
        }

        // Finish ring (143540c80): angle 90 + k x 360 / static[10]; x = trunc(cos a x static[11]), y = -trunc(sin a x static[11] x 29 x -0.01).
        static int AstralRing(int k, out int dy)
        {
            int angle = (90 + k * (360 / E.AstralFinishCount)) % 360;
            float c = E.AstralCos[angle] * E.AstralFinishRadiusPx, s = E.AstralSin[angle] * E.AstralFinishRadiusPx;
            dy = -(int)((float)E.AstralYRatioPct * s * -.01f);
            return (int)c;
        }

        void AstralChannel(PlayerState p, PlayerCommand cmd, V move, float[] pending, SkillDef def, bool begin)
        {
            var scaled = SkillBook.CastScaled(p, def.Id, def);
            float dt = FixedStep * p.ActionRate;
            float rel = p.ActionElapsed - scaled.ReleaseAt; // post-release action time (sub-state 1)
            if (rel < -.00001f)
            {
                return;
            }

            int id = (int)def.Id;
            MoveAstralCursor(p, move, FixedStep); // the cursor object moves on world time
            // 50 ms timer, first tick at once
            while (p.RestoredAstralRadiusTicks * E.AstralRadiusTickMs * .001f <= rel + .00001f)
            {
                UpdateAstralRadius(p, move, p.RestoredAstralRadiusTicks * E.AstralRadiusTickMs * .001f);
                p.RestoredAstralRadiusTicks++;
            }

            // Early stop: the attack key or the skill key once the state timer reached static[0] (1435406b9).
            bool key = begin || cmd != null && cmd.Pressed(def.Id);

            if (key && !p.RestoredAstralStopped && p.RestoredAstralFired < E.AstralCount &&
                (TickIndex - p.RestoredAstralStartTick) * FixedStep * 1000f >= E.AstralStopMinMs - .001f)
            {
                p.RestoredAstralStopped = true;
                p.RestoredAstralFinishAt = rel;

                foreach (var z in Zones.ToArray())
                {
                    if (SameSpell(z, p, id) && (z.HitIndex >> 1) >= p.RestoredAstralFired && (z.HitIndex >> 1) < E.AstralCount)
                    {
                        RemoveZone(z);
                    }
                }

                pending[id] = 0;
            }

            // Drop timer: tick k at k x level[5] ms (last += interval, one per frame).
            if (!p.RestoredAstralStopped && p.RestoredAstralFired < E.AstralCount &&
                p.RestoredAstralFired * E.AstralIntervalMs * .001f <= rel + .00001f)
            {
                int k = p.RestoredAstralFired++;
                int r = p.RestoredAstralRadius / 2 - 30;

                if (r < 1)
                {
                    r = 1;
                }

                int d = AstralRand(p) % r + 1;
                int a = AstralRand(p) % 360;
                float dx = (int)(E.AstralCos[a] * d), dy = (int)((float)E.AstralYRatioPct * (E.AstralSin[a] * d) * .01f);
                // the crash comes fall ms after this tick; the def's own schedule already matches (k x interval + fall)
                PlaceAstralCrystal(p, scaled, k, dx, dy, -1f);

                if (p.RestoredAstralFired == E.AstralCount)
                {
                    p.RestoredAstralFinishAt = (E.AstralCount - 1) * E.AstralIntervalMs * .001f + E.AstralFinishDelayMs * .001f;
                }
            }

            // Finish (143540b1b): five crystals around the cursor, then the skill ends static[1] later (143525141).
            if (!p.RestoredAstralFinished && p.RestoredAstralFinishAt >= 0f && rel + .00001f >= p.RestoredAstralFinishAt)
            {
                p.RestoredAstralFinished = true;

                for (int k = 0; k < E.AstralFinishCount; k++)
                {
                    int rx = AstralRing(k, out int ry);
                    PlaceAstralCrystal(p, scaled, E.AstralCount + k, rx, ry, E.AstralFallMs * .001f);
                }

                float end = p.ActionElapsed + E.AstralEndDelayMs * .001f;
                p.ActionDuration = end;
                p.AttackTime = (end - p.ActionElapsed) / Math.Max(.0001f, p.ActionRate);
            }
        }
    }
}
