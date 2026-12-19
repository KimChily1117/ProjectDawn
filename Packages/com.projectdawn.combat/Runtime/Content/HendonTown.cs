#nullable disable
using System;

namespace DnfRaidDemo
{
    // 2026-12-08 (user: "레이드 출발지 마을 말고도 그냥 일반 마을도 있으면 좋겠다" -> "핸돈마이어가 좋을거같아"): the original Hendon Myre town
    //  (town 39, six areas; data in HendonTown.Generated.cs from Tools/GenerateHendonTown.py) inside the shared public town room.
    // World layout (project choice): area i's map x 0 sits at world x WorldX0 + i * AreaSpacing, far from the Bakal (18..33) and Nabel (36..50)
    //  districts and from each other, so the server's distance AOI (enter 15 / exit 17) only ever shows players of the same area.
    //  1 map px = .012 world like the Seria room (TownTravelRules.SeriaPixel); map y 100 = world y 1.1.
    // Camera: the Seria room's measured original town scale (TownTravelRules.SeriaCameraZoom, 1.2825 screen px per map px at 600 px) and
    //  look-up, following the player and clamped to the area's panorama. Parallax layers are not separated (static panorama).
    public static partial class HendonTown
    {
        public const float WorldX0 = 100f, AreaSpacing = 70f, Pixel = .012f, OriginY = 100f, CameraY = 1.1f, AreaMargin = 10f;
        public const int WarpFirst = 10, WarpLast = 12, AreaContentBase = 100;

        // 2026-12-11: ends below 아름골 / 빛의 마을 (VillageOfLightTown.WorldX0 600; Hendon's last area ends at world x 464)
        public static bool IsHendon(float x) => TownTravelRules.Finite(x) && x >= WorldX0 - 1f && x < VillageOfLightTown.WorldX0 - 1f;

        public static int AreaOf(float x)
        {
            // 2026-12-12 fix: the area starts at its origin (X(area, mapX) = WorldX0 + area * AreaSpacing + mapX * Pixel), so the boundary sits
            //  AreaMargin before the next origin. The old half-spacing centre cut new_hendon_main.map (3556 px wide) at map x 2917: everything
            //  right of it (NPCs 445, 3 칸나) was unreachable (Step refuses an area change). Widest area: 3556 px = 42.7 < 70 - AreaMargin.
            int area = (int)Math.Floor((x - WorldX0 + AreaMargin) / AreaSpacing);
            return Math.Max(0, Math.Min(AreaCount - 1, area));
        }

        public static float X(int area, float mapX) => WorldX0 + area * AreaSpacing + mapX * Pixel;

        public static float Y(float mapY) => CameraY - (mapY - OriginY) * Pixel;

        public static float MapX(int area, float x) => (x - WorldX0 - area * AreaSpacing) / Pixel;

        public static float MapY(float y) => OriginY - (y - CameraY) / Pixel;

        public static bool IsWalkable(float x, float y)
        {
            if (!IsHendon(x) || !TownTravelRules.Finite(y))
            {
                return false;
            }

            int area = AreaOf(x);
            float mx = MapX(area, x), my = MapY(y);
            const float e = .1f;
            int[] w = Walk[area];

            for (int i = 0; i + 3 < w.Length; i += 4)
            {
                if (mx >= w[i] - e && mx <= w[i] + w[i + 2] + e && my >= w[i + 1] - e && my <= w[i + 1] + w[i + 3] + e)
                {
                    return true;
                }
            }

            return false;
        }

        // One client step: the whole step if walkable, else the walkable axis (slide along the edge), else stay (like PrivateStep).
        public static void Step(float oldX, float oldY, float x, float y, out float resultX, out float resultY)
        {
            if (AreaOf(x) == AreaOf(oldX) && IsWalkable(x, y))
            {
                resultX = x;
                resultY = y;
                return;
            }

            if (AreaOf(x) == AreaOf(oldX) && IsWalkable(x, oldY))
            {
                resultX = x;
                resultY = oldY;
                return;
            }

            if (IsWalkable(oldX, y))
            {
                resultX = oldX;
                resultY = y;
                return;
            }

            resultX = oldX;
            resultY = oldY;
        }

        // The door the point stands in: true + destination area (-1 = the Seria gate). Door rectangles are the original [town movable area]s.
        public static bool DoorAt(float x, float y, out int destination)
        {
            destination = 0;

            if (!IsHendon(x) || !TownTravelRules.Finite(y))
            {
                return false;
            }

            int area = AreaOf(x);
            float mx = MapX(area, x), my = MapY(y);
            int[] d = Doors[area];

            for (int i = 0; i + 4 < d.Length; i += 5)
            {
                if (mx >= d[i] && mx <= d[i] + d[i + 2] && my >= d[i + 1] && my <= d[i + 1] + d[i + 3])
                {
                    destination = d[i + 4];
                    return true;
                }
            }

            return false;
        }

        // 2026-12-08 수련의 방 (Research/training-room-20261208/REPORT.md section 4): new_hendon_main.map [popup window areas] [area] 1758 125 100 30
        //  [popup window] `enter training room`, in front of the door floor [virtual movable area] 1732 147 145 60 (area 0).
        //  TrainingPopupAt = standing in the popup area (the client opens the confirm window); TrainingDoorAt = on the door floor
        //  (the server's departure check, a little wider than the popup strip).
        public const int TrainingWarpContent = 12; // the warp list entry "수련의 방" (Warps: area 0, 1736 / 244, beside the door)

        public static bool TrainingPopupAt(float x, float y) => TrainingIn(x, y, 1758, 125, 100, 30);

        public static bool TrainingDoorAt(float x, float y) => TrainingIn(x, y, 1732, 125, 145, 82);

        static bool TrainingIn(float x, float y, int rx, int ry, int rw, int rh)
        {
            if (!IsHendon(x) || !TownTravelRules.Finite(y) || AreaOf(x) != 0)
            {
                return false;
            }

            float mx = MapX(0, x), my = MapY(y);
            return mx >= rx && mx <= rx + rw && my >= ry && my <= ry + rh;
        }

        public static bool IsWarpContent(int content) => content >= WarpFirst && content <= WarpLast;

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

        // Where a player who walked through a door of area `from` stands in area `to` (rule: Tools/GenerateHendonTown.py header, 미확인).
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

        // Camera centre (world) for a player at (x, y), orthographic half height in world units, screen aspect.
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
    }
}
