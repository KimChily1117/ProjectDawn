#nullable disable
using System;

namespace DnfRaidDemo
{
    //  in-game name "아름골" (<14::ForestOfAwakening_town>) -- inside the shared public town room, built the same way as Hendon Myre
    //  (HendonTown.cs). Two areas (data in VillageOfLightTown.Generated.cs from Tools/GenerateVillageOfLightTown.py):
    //   local 0 = original area 1 ForestOfAwakening_Wait1.map (the VillageOfLight tiles and objects = 빛의 마을; 아샤, 로즐리)
    //   local 1 = original area 3 ForestOfAwakening_Ex_Wait.map (the 극 waiting area; 아샤 100002577 [start semi raid] "정화 시작")
    //  The raid 깨어난 숲 (극) (RaidCatalog.Ergon) departs from local area 1, like the original's semi raid that starts in the 극 waiting area.
    // World layout (PROJECT RULE, same as Hendon): area i's map x 0 sits at world x WorldX0 + i * AreaSpacing, far from the Bakal / Nabel
    //  districts and Hendon Myre (world x 100..464), so the server's distance AOI only shows players of the same area. 1 map px = .012 world.
    public static partial class VillageOfLightTown
    {
        public const float WorldX0 = 600f, AreaSpacing = 70f, Pixel = .012f, OriginY = 100f, CameraY = 1.1f;
        public const int WarpContent = 13;       // the warp portal banner "깨어난 숲" (Seria room -> Wait1)
        public const int RaidReturnContent = 14; // server only: back in the 극 waiting area after a 깨어난 숲 (극) raid
        public const int AreaContentBase = 200;  // a door into local area i = content 200 + i (server-checked like Hendon's 100 + i)
        public const int WaitingArea = 1;        // local area of the 극 waiting area (original area 3)

        public static bool IsVillage(float x) => TownTravelRules.Finite(x) && x >= WorldX0 - 1f && x < WorldX0 + AreaCount * AreaSpacing;

        public static int AreaOf(float x)
        {
            int area = (int)Math.Floor((x - WorldX0 + AreaSpacing * .5f) / AreaSpacing);
            return Math.Max(0, Math.Min(AreaCount - 1, area));
        }

        public static float X(int area, float mapX) => WorldX0 + area * AreaSpacing + mapX * Pixel;

        public static float Y(float mapY) => CameraY - (mapY - OriginY) * Pixel;

        public static float MapX(int area, float x) => (x - WorldX0 - area * AreaSpacing) / Pixel;

        public static float MapY(float y) => OriginY - (y - CameraY) / Pixel;

        public static bool IsWalkable(float x, float y)
        {
            if (!IsVillage(x) || !TownTravelRules.Finite(y))
            {
                return false;
            }

            int area = AreaOf(x);
            return InRects(Walk[area], 4, MapX(area, x), MapY(y), .1f, out _);
        }

        // One client step: the whole step if walkable, else the walkable axis (slide along the edge), else stay (like HendonTown.Step).
        public static void Step(float oldX, float oldY, float x, float y, out float resultX, out float resultY)
        {
            resultX = oldX;
            resultY = oldY;

            if (AreaOf(x) == AreaOf(oldX) && IsWalkable(x, y))
            {
                resultX = x;
                resultY = y;
            }
            else if (AreaOf(x) == AreaOf(oldX) && IsWalkable(x, oldY))
            {
                resultX = x;
            }
            else if (IsWalkable(oldX, y))
            {
                resultY = y;
            }
        }

        // The door the point stands in: true + destination local area (-1 = a Seria door). Rectangles = the original [town movable area]s.
        public static bool DoorAt(float x, float y, out int destination)
        {
            destination = 0;

            if (!IsVillage(x) || !TownTravelRules.Finite(y))
            {
                return false;
            }

            int area = AreaOf(x);
            int[] d = Doors[area];

            if (!InRects(d, 5, MapX(area, x), MapY(y), 0, out int at))
            {
                return false;
            }

            destination = d[at + 4];
            return true;
        }

        // The raid 깨어난 숲 (극) departs from the 극 waiting area (server MatchManager; the client opens the raid window there).
        public static bool ErgonDepartureAt(float x, float y) => IsWalkable(x, y) && AreaOf(x) == WaitingArea;

        public static bool IsAreaContent(int content) => content >= AreaContentBase && content < AreaContentBase + AreaCount;

        public static bool WarpArrival(int content, out float x, out float y)
        {
            for (int i = 0; i + 3 < Warps.Length; i += 4)
            {
                if (Warps[i] == content)
                {
                    x = X(Warps[i + 1], Warps[i + 2]);
                    y = Y(Warps[i + 3]);
                    return true;
                }
            }

            x = y = 0;
            return false;
        }

        // Where a player who walked through a door of area `from` stands in area `to` (rule: Tools/GenerateVillageOfLightTown.py header).
        public static bool DoorArrival(int to, int from, out float x, out float y)
        {
            if (to >= 0 && to < AreaCount)
            {
                int[] a = Arrivals[to];

                for (int i = 0; i + 2 < a.Length; i += 3)
                {
                    if (a[i] == from)
                    {
                        x = X(to, a[i + 1]);
                        y = Y(a[i + 2]);
                        return true;
                    }
                }
            }

            x = y = 0;
            return false;
        }

        // Camera centre (world) for a player at (x, y): HendonTown.CameraCenter's rule (the Seria room's measured original town scale and
        //  look-up), clamped to the area's panorama.
        public static void CameraCenter(float x, float y, float halfHeightWorld, float aspect, out float centerX, out float centerY)
        {
            int area = AreaOf(x);
            float halfH = halfHeightWorld / Pixel, halfW = halfH * aspect;
            float mx = MapX(area, x), my = MapY(y) - TownTravelRules.SeriaCameraLookUp;
            float left = 0, right = MapWidth[area], top = PanoramaTop[area], bottom = PanoramaTop[area] + PanoramaHeight[area];
            mx = halfW * 2 >= right - left ? (left + right) * .5f : Math.Max(left + halfW, Math.Min(right - halfW, mx));
            my = halfH * 2 >= bottom - top ? (top + bottom) * .5f : Math.Max(top + halfH, Math.Min(bottom - halfH, my));
            centerX = X(area, mx);
            centerY = Y(my);
        }

        // rows of `stride` ints starting x y w h: true + the row's start index when (mx, my) is inside one (with margin e)
        static bool InRects(int[] rows, int stride, float mx, float my, float e, out int at)
        {
            for (int i = 0; i + stride - 1 < rows.Length; i += stride)
            {
                if (mx >= rows[i] - e && mx <= rows[i] + rows[i + 2] + e && my >= rows[i + 1] - e && my <= rows[i + 1] + rows[i + 3] + e)
                {
                    at = i;
                    return true;
                }
            }

            at = -1;
            return false;
        }
    }
}
