using System;

namespace DnfRaidDemo
{
    // Shared presentation/validation geometry. The public districts are demo town coordinates (not recovered original maps).
    // (imported by map/cataclysm/town/elvengard/new_seria_room.map) [virtual movable area] rectangles, converted with SeriaX / SeriaY
    // (original px -> world: 1 px = .012, the DawnTown backdrop scale; map x 448 = world x 0, map y 100 = world y 1.1 = camera y).
    // Values and sources: Research/seria-room-20261205, Tools/ImportOriginalSeriaRoom.py.
    public static class TownTravelRules
    {
        public const float SeriaPixel = .012f, SeriaOriginX = 448f, SeriaOriginY = 100f, SeriaCameraY = 1.1f;

        public static float SeriaX(float mapX) => (mapX - SeriaOriginX) * SeriaPixel;

        public static float SeriaY(float mapY) => SeriaCameraY - (mapY - SeriaOriginY) * SeriaPixel;
        // [virtual movable area] x y w h (original px) of gate_seria_2.map
        static readonly int[] SeriaWalkable =
        {
            362,
            152,
            155,
            220,
            292,
            170,
            73,
            190,
            514,
            153,
            95,
            210,
            103,
            224,
            240,
            86,
            605,
            216,
            120,
            119,
            689,
            233,
            180,
            50
        };
        // The way out is the portal in the right door (user 2026-12-05): Animation/obj/SeriaLight00_left / 01_left.ani at map (868, 209/210),
        //  drawn over map x 826..887; the walkable band leading to it is the last movable rectangle (689..869 x 233..283).
        //  The trigger is that band's last 24 px (845..869) walked into rightwards. In the original data the door has no movable area
        //  of its own (the room's [town movable area with animation] / [is seria room warp] is the bottom area 472..622 x 323..363).
        public static readonly float PrivateExitX = SeriaX(857f), PrivateExitY = SeriaY(258f);
        static readonly float PrivateExitMinX = SeriaX(845f),
            PrivateExitMaxX = SeriaX(869f),
            PrivateExitTopY = SeriaY(233f),
            PrivateExitBottomY = SeriaY(283f);
        // Start / arrival: the spot of the user's screenshot (carpet centre above the star), map (483, 252). The original town file
        //  town/new_elvengard.twn [area] 1 [gate] is 561 234 (78 px further right) -- see the 2026-12-05 report.
        public static readonly float PrivateArrivalX = SeriaX(483f), PrivateArrivalY = SeriaY(252f);
        // Private-room camera (2026-12-05, user: "원본처럼 1.3배 확대"). Measured, not guessed: the user's original screenshot
        //  Research/seria-room-20261205/user-reference/12.webp (1067 x 600) matched against the room drawn in map px (gradient NCC
        //  over scale 1.0..1.6, best 1.2825, NCC .60; Tools/Research/fit_screenshot_scale.py) gives
        //  screen = 1.2825 * map + (-81.8, 144.7): 1.2825 original screen px per map px at 600 px screen height.
        //  Our camera at orthographicSize 3.6 shows 600 map px per screen height (same fit on our capture: 1.000), so the
        //  private-room size is 3.6 / 1.2825.
        public const float SeriaCameraZoom = 1.2825f;
        public const float SeriaCameraOrthoSize = 3.6f / SeriaCameraZoom;
        // Camera bounds (map px). x: the map is 4 [tile] columns of 224 px = 0..896 (gate_seria_2.map [tile] has 4 entries); the
        //  screenshot's right edge is map 895.8, i.e. the original camera stops at the map's right edge. y: tile 560 + [extended tile]
        //  40 = 600 px, -200..400, the span the room art covers (and our 1:1 view centred on map y 100).
        public const float SeriaMapLeft = 0f, SeriaMapRight = 896f, SeriaMapTop = -200f, SeriaMapBottom = 400f;
        // Vertical target: in the screenshot the view centre is map y 121.1 with the feet at map y 252, i.e. 130.9 px above the feet.
        //  Only one screenshot: whether the original follows vertically with this offset is not confirmed (see the 2026-12-05 report).
        public const float SeriaCameraLookUp = 130.9f;

        // Camera centre (world) for a player at world (x, y) and a screen aspect (width / height): follows the player and clamps
        //  to the map bounds so no area outside the room shows.
        public static void SeriaCameraCenter(float x, float y, float aspect, out float centerX, out float centerY)
        {
            float halfH = 300f / SeriaCameraZoom, halfW = halfH * aspect;
            float mapX = x / SeriaPixel + SeriaOriginX, mapY = SeriaOriginY - (y - SeriaCameraY) / SeriaPixel - SeriaCameraLookUp;
            mapX = halfW * 2 >= SeriaMapRight - SeriaMapLeft
                ? (SeriaMapLeft + SeriaMapRight) * .5f
                : Math.Max(SeriaMapLeft + halfW, Math.Min(SeriaMapRight - halfW, mapX));
            mapY = halfH * 2 >= SeriaMapBottom - SeriaMapTop
                ? (SeriaMapTop + SeriaMapBottom) * .5f
                : Math.Max(SeriaMapTop + halfH, Math.Min(SeriaMapBottom - halfH, mapY));
            centerX = SeriaX(mapX);
            centerY = SeriaY(mapY);
        }
        public const float PublicExitX = 20.2f, ExitY = -.4f;
        public const float PublicArrivalX = 21.6f;
        public const float NabelBoundaryX = 36f, NabelCenterX = 42f, PublicMaxX = 50f;

        public static bool IsPrivateWalkable(float x, float y)
        {
            if (!Finite(x) || !Finite(y))
            {
                return false;
            }

            const float e = .001f;

            for (int i = 0; i < SeriaWalkable.Length; i += 4)
            {
                if (x >= SeriaX(SeriaWalkable[i]) - e && x <= SeriaX(SeriaWalkable[i] + SeriaWalkable[i + 2]) + e &&
                               y <= SeriaY(SeriaWalkable[i + 1]) + e && y >= SeriaY(SeriaWalkable[i + 1] + SeriaWalkable[i + 3]) - e)
                {
                    return true;
                }
            }

            return false;
        }

        // One client step in the private room: the whole step if walkable, else the walkable axis (slide along the edge), else stay.
        public static void PrivateStep(float oldX, float oldY, float x, float y, out float resultX, out float resultY)
        {
            if (IsPrivateWalkable(x, y))
            {
                resultX = x;
                resultY = y;
                return;
            }

            if (IsPrivateWalkable(x, oldY))
            {
                resultX = x;
                resultY = oldY;
                return;
            }

            if (IsPrivateWalkable(oldX, y))
            {
                resultX = oldX;
                resultY = y;
                return;
            }

            resultX = oldX;
            resultY = oldY;
        }

        public static bool CanSelectDestination(bool publicArea, bool destinationPublic, int content, float x, float y)
        {
            if (!Finite(x) || !Finite(y))
            {
                return false;
            }

            // 2026-12-08 Hendon Myre: an original warp portal destination (from the Seria room) or a door into another Hendon area
            if (HendonTown.IsWarpContent(content))
            {
                return !publicArea && destinationPublic && IsPrivateWalkable(x, y);
            }

            if (HendonTown.IsAreaContent(content))
            {
                return publicArea && destinationPublic && HendonTown.DoorAt(x, y, out int door)
                    && door == content - HendonTown.AreaContentBase && door != HendonTown.AreaOf(x);
            }

            // 2026-12-11 아름골 / 빛의 마을 (VillageOfLightTown.cs): the warp portal banner from the Seria room, or a door into the other area.
            //  The raid-return arrival (RaidReturnContent) is server-internal and never selectable. The same content with destinationPublic
            //  false is the town's "세리아방 순간이동" button (<20::info_tooltip_enable_62>, RaidDemoApp.RaidModeSelect.cs) from anywhere walkable.
            if (content == VillageOfLightTown.WarpContent)
            {
                return publicArea
                    ? !destinationPublic && VillageOfLightTown.IsVillage(x) && VillageOfLightTown.IsWalkable(x, y)
                    : destinationPublic && IsPrivateWalkable(x, y);
            }

            if (VillageOfLightTown.IsAreaContent(content))
            {
                return publicArea && destinationPublic && VillageOfLightTown.DoorAt(x, y, out int villageDoor)
                    && villageDoor == content - VillageOfLightTown.AreaContentBase && villageDoor != VillageOfLightTown.AreaOf(x);
            }

            return (content == 1 || content == 2)
                && publicArea != destinationPublic
                && (publicArea
                    ? !HendonTown.IsHendon(x) && (content == 2 ? IsNabelDeparture(x, y) : x >= 18 && x <= 33 && y >= -1.5f && y <= 0)
                    : IsPrivateWalkable(x, y));
        }

        // The public-area arrival for a gate move (server ApplyGateArrival): Hendon warp / door contents, else the Bakal / Nabel district.
        public static void PublicArrival(int content, float fromX, out float x, out float y)
        {
            if (HendonTown.IsWarpContent(content) && HendonTown.WarpArrival(content, out x, out y))
            {
                return;
            }

            if (HendonTown.IsAreaContent(content)
                && HendonTown.DoorArrival(content - HendonTown.AreaContentBase, HendonTown.AreaOf(fromX), out x, out y))
            {
                return;
            }

            // 2026-12-11 아름골 / 빛의 마을: warp arrival, raid return (RaidReturnContent) and door contents land in their area
            if (VillageOfLightTown.WarpArrival(content, out x, out y))
            {
                return;
            }

            if (VillageOfLightTown.IsAreaContent(content)
                && VillageOfLightTown.DoorArrival(content - VillageOfLightTown.AreaContentBase, VillageOfLightTown.AreaOf(fromX), out x, out y))
            {
                return;
            }

            x = content == 2 ? NabelCenterX : PublicArrivalX;
            y = ExitY;
        }

        // Dawn-authored connected district, not original map coordinates.
        public static bool IsNabelDeparture(float x, float y) => Finite(x)
            && Finite(y)
            && x >= NabelBoundaryX
            && x <= PublicMaxX
            && y >= -1.5f
            && y <= 0f;

        public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public static bool CanTravel(bool publicArea, bool destinationPublic, float x, float y, bool moving, int direction)
        {
            if (publicArea == destinationPublic || !moving || !Finite(x) || !Finite(y))
            {
                return false;
            }

            if (publicArea && HendonTown.IsHendon(x))
            {
                return HendonTown.DoorAt(x, y, out int door) && door < 0; // the Hendon Seria gate -> the Seria room
            }

            if (publicArea && VillageOfLightTown.IsVillage(x))
            {
                return VillageOfLightTown.DoorAt(x, y, out int door) && door < 0; // 2026-12-11 the town's Seria doors -> the shared Seria room
            }

            if (publicArea)
            {
                return Math.Abs(y - ExitY) <= .6f && direction < 0 && x >= PublicExitX - .6f && x <= PublicExitX + .25f;
            }

            return direction > 0
                && x >= PrivateExitMinX
                && x <= PrivateExitMaxX + .01f
                && y <= PrivateExitTopY + .01f
                && y >= PrivateExitBottomY - .01f;
        }

        public static bool AcceptMove(bool publicArea, float oldX, float oldY, float x, float y, float speedScale)
        {
            if (!Finite(x) || !Finite(y) || !Finite(oldX) || !Finite(oldY))
            {
                return false;
            }

            // Stops cross-area coordinate jumps. This is not a full movement-rate anti-cheat.
            float allowance = .75f * Math.Max(1, Math.Min(3, speedScale));

            if (Math.Abs(x - oldX) > allowance || Math.Abs(y - oldY) > allowance)
            {
                return false;
            }

            if (!publicArea)
            {
                return IsPrivateWalkable(x, y);
            }

            if (VillageOfLightTown.IsVillage(oldX))
            {
                return VillageOfLightTown.AreaOf(x) == VillageOfLightTown.AreaOf(oldX) && VillageOfLightTown.IsWalkable(x, y);
            }

            if (HendonTown.IsHendon(oldX))
            {
                return HendonTown.AreaOf(x) == HendonTown.AreaOf(oldX) && HendonTown.IsWalkable(x, y);
            }

            return x >= (oldX >= NabelBoundaryX ? NabelBoundaryX : 18)
                && x <= (oldX >= NabelBoundaryX ? PublicMaxX : 33)
                && y >= -1.5f
                && y <= 0;
        }
    }
}
