using System;
namespace DnfRaidDemo
{
    // USER DECISION 2026-12-11: enemy HP (boss / dragons / room mobs / objects / the Nabel shield) is a signed 64-bit integer like the
    //  original's integer damage. Before this a float boss HP of ~690,000,000 had a spacing of 32-64, so small hits vanished and every hit
    //  was rounded to a multiple of 32 / 64. Damage is still computed in float / double as before; it is rounded to an integer exactly
    //  ONCE per hit, at the point where it is subtracted (Hit), with Math.Round(MidpointRounding.AwayFromZero) on a double -- IEEE
    //  arithmetic, identical on the server (.NET) and the Unity client (Mono / IL2CPP). HP may go negative; "Hp <= 0" stays the death
    //  test. Percent / fraction reads go through double (Fraction / Percent) so a long / long never truncates. Player HP stays float.
    //  Snapshot v115 (RaidSnapshotCodec): an older checkpoint's float HP is read and rounded the same way.
    public static class RaidHp
    {
        // one hit's damage as the integer that is subtracted (negative / NaN inputs give 0 -- no hit heals)
        public static long Hit(double damage)
        {
            if (!(damage > 0))
            {
                return 0;
            }

            return Round(damage);
        }

        // any HP value computed in float / double (max HP from a table x scale, a lock line, a heal) -> integer, same rounding as Hit
        public static long Round(double value)
        {
            if (double.IsNaN(value))
            {
                return 0;
            }

            if (value >= long.MaxValue)
            {
                return long.MaxValue;
            }

            if (value <= long.MinValue)
            {
                return long.MinValue;
            }

            return (long)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        // exact integer share of a max HP: max * num / den (e.g. the 50 % lock = Share(max, 50, 100) = max / 2 for an even max),
        //  rounded half away from zero; 128-bit free because max < 2^40 and num <= 1,000,000 in every caller
        public static long Share(long max, long num, long den)
        {
            if (den == 0)
            {
                return 0;
            }

            long p = max * num, q = p / den, r = p % den;

            if (r != 0 && Math.Abs(r) * 2 >= Math.Abs(den))
            {
                q += (p < 0) != (den < 0) ? -1 : 1;
            }

            return q;
        }

        // an HP line at pct % of max (locks, phase gates, QA presets): computed in double, rounded like Hit -- exact for integer pct
        //  (50 % of an even max is exactly max / 2; of an odd max, (max + 1) / 2)
        public static long PercentOf(long max, double pct) => Round((double)max * pct / 100d);

        // max HP from a float / double table value (RaidBalance x scales): same rounding
        public static long FromTable(double value) => Round(value);

        // shared-HP parts per million (alliance / 12p Nabel share), all in exact integers so a round trip HP -> ppm -> HP is stable:
        //  CeilPpm = ceil(hp * total / max) clamped to [0, total]; HP set from a ppm uses ShareFloor (then CeilPpm gives the ppm back), HP
        //  removed for a ppm uses ShareCeil (then CeilPpm drops by the full ppm). Requires hp * total < 2^63 (hp < 9e12 at 1,000,000).
        public static int CeilPpm(long hp, long max, int total)
        {
            if (max <= 0 || hp <= 0)
            {
                return 0;
            }

            long p = hp * total, q = p / max + (p % max != 0 ? 1 : 0);
            return (int)Math.Min(total, q);
        }

        public static long ShareFloor(long max, long num, long den) => den <= 0 || num <= 0 ? 0 : max * num / den;

        public static long ShareCeil(long max, long num, long den) => den <= 0 || num <= 0 ? 0 : (max * num + den - 1) / den;

        public static double Fraction(long hp, long max) => max > 0 ? (double)hp / max : 0d;

        public static double Percent(long hp, long max) => max > 0 ? (double)hp * 100d / max : 0d;
    }
}
