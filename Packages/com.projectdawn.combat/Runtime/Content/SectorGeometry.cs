using System;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    // Exact circle-sector versus axis-aligned rectangle overlap. No enclosing cone,
    // sampled polygon or centre-only approximation: arc/radial boundary crossings count.
    public static class SectorGeometry
    {
        public static bool Intersects(AttackZone zone, RaidVector target, RaidVector halfSize, float epsilon = 0)
        {
            if (!Finite(zone.Radius) || !Finite(zone.AngleDegrees) || !Finite(zone.RotationDegrees) ||
                !Finite(target.x) || !Finite(target.y) || !Finite(zone.Center.x) || !Finite(zone.Center.y) ||
                !Finite(halfSize.x) || !Finite(halfSize.y) || !Finite(epsilon) || zone.Radius < 0 || zone.AngleDegrees <= 0)
            {
                return false;
            }

            double dx = target.x - zone.Center.x, dy = target.y - zone.Center.y;
            double hx = Math.Abs(halfSize.x) + Math.Max(0, epsilon), hy = Math.Abs(halfSize.y) + Math.Max(0, epsilon);
            double x0 = dx - hx, x1 = dx + hx, y0 = dy - hy, y1 = dy + hy;
            double radius = zone.Radius, rr = radius * radius;
            double nearX = Math.Max(Math.Abs(dx) - hx, 0), nearY = Math.Max(Math.Abs(dy) - hy, 0);

            if (nearX * nearX + nearY * nearY > rr + 1e-10)
            {
                return false;
            }

            // ARC RING band: a box wholly inside the inner radius is not hit (InnerRadius 0 = plain sector).
            if (zone.InnerRadius > 0)
            {
                double farX = Math.Abs(dx) + hx, farY = Math.Abs(dy) + hy, ri = zone.InnerRadius;

                if (farX * farX + farY * farY < ri * ri - 1e-10)
                {
                    return false;
                }
            }

            if (zone.AngleDegrees >= 360 || x0 <= 0 && x1 >= 0 && y0 <= 0 && y1 >= 0)
            {
                return true;
            }

            double heading = zone.RotationDegrees * Math.PI / 180;
            double half = zone.AngleDegrees * Math.PI / 360;
            double cx = Math.Cos(heading), cy = Math.Sin(heading), cosHalf = Math.Cos(half);

            bool InAngle(double x, double y) => x * cx + y * cy >= cosHalf * Math.Sqrt(x * x + y * y) - 1e-10;

            bool InSector(double x, double y) => x * x + y * y <= rr + 1e-10 && InAngle(x, y);

            if (InSector(x0, y0) || InSector(x0, y1) || InSector(x1, y0) || InSector(x1, y1))
            {
                return true;
            }

            if (SegmentBox(radius * Math.Cos(heading - half), radius * Math.Sin(heading - half), x0, x1, y0, y1) ||
                            SegmentBox(radius * Math.Cos(heading + half), radius * Math.Sin(heading + half), x0, x1, y0, y1))
            {
                return true;
            }

            bool ArcVertical(double x)
            {
                if (Math.Abs(x) > radius)
                {
                    return false;
                }

                double y = Math.Sqrt(Math.Max(0, rr - x * x));
                return y >= y0 && y <= y1 && InAngle(x, y) || -y >= y0 && -y <= y1 && InAngle(x, -y);
            }

            bool ArcHorizontal(double y)
            {
                if (Math.Abs(y) > radius)
                {
                    return false;
                }

                double x = Math.Sqrt(Math.Max(0, rr - y * y));
                return x >= x0 && x <= x1 && InAngle(x, y) || -x >= x0 && -x <= x1 && InAngle(-x, y);
            }

            return ArcVertical(x0) || ArcVertical(x1) || ArcHorizontal(y0) || ArcHorizontal(y1);
        }

        private static bool SegmentBox(double dx, double dy, double x0, double x1, double y0, double y1)
        {
            double start = 0, end = 1;
            return Clip(dx, x0, x1, ref start, ref end) && Clip(dy, y0, y1, ref start, ref end);
        }

        private static bool Clip(double direction, double minimum, double maximum, ref double start, ref double end)
        {
            if (Math.Abs(direction) < 1e-12)
            {
                return minimum <= 0 && maximum >= 0;
            }

            double a = minimum / direction, b = maximum / direction;

            if (a > b)
            {
                double swap = a;
                a = b;
                b = swap;
            }

            start = Math.Max(start, a);
            end = Math.Min(end, b);
            return start <= end + 1e-12;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
