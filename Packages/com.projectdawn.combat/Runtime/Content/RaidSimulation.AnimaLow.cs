#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v122 (user: "ai도 원본과 동일" -- the boss attacks between its patterns): Anima phase 1 "low" group.
    // Source group (engravedanima_1phase.mob [action group] low): ATTACK 0 Cube_Spear, 3 Big_Cube, 6 Diagonal_Spear,
    // 9 Cube_laser, 11 Width_laser, 12 out_corn, 17 Front_Throw, 20 Attack_10 -- shuffled once, then used in that order
    // (proc.act init_lower_sequence / Action_Array). Implemented so far: slot 4 = ATTACK 11 Width_laser, slot 6 = ATTACK 17 Front_Throw (v123), slot 1 = ATTACK 3 Big_Cube (v124), slot 7 = ATTACK 20 Attack_10 and slot 0 = ATTACK 0 Cube_Spear (v125), slot 5 = ATTACK 12 out_corn, slot 3 = ATTACK 9 Cube_laser and slot 2 = ATTACK 6 Diagonal_Spear (v126) -- further down.
    // All eight attacks of the group exist now.
    //
    // ATTACK 11 = action/1phase/attack_4/width_laser.act (Width_laser_00.ani, 31 frames, 9080 ms). Dumps:
    // Research/nabel-ai-20261111/anima-low-attacks-dump.txt, anima-attack4-objects-dump.txt, anima-attack4-nested-dump.txt.
    // Times from the action start, positions in map px (leftmapX 10, rightmapX 1520, centermapY 390):
    //   f0   SET DIRECTION TO TARGET.
    //   f1     80 ms  antimatter cube (109122201) at +75 px in front of Anima, rises 50 px.
    //   f7    770 ms  cube custom 0: CIRCLE warning SIZE 600 (radius 300) for o:delay = frames 7-8 = 2560 ms (+300 post).
    //                 Three row cubes (bigcubeland manager 109128897): y = centre + rr(-140,-70) / rr(-50,50) / rr(70,140);
    //                 o:position = a random permutation of 0 1 2 -- the row with 1 is VIOLET (can be parried), the others red.
    //                 Each: BOX warning 2000 x 80 for 2000 ms (+950), at 1800 ms the cube runs along the row at 1700 px/s
    //                 from the map edge behind Anima (leftmapX - 50 when she faces right, rightmapX + 50 otherwise) and
    //                 drops a floor charge (cubeboom) every 85 ms, 15 of them 118 px apart; each explodes 1180 ms later
    //                 ([DISTANCE] <= 160, boom.atk bonus 150). bigcube.atk: bonus 150, push 400, lift 200.
    //   f9   3330 ms  cube custom 1: explosion -- [DISTANCE] <= 300 (antimatter.atk bonus 200, push 300, lift 200) -- and
    //                 five small cubes (109128878) at -60 / -30 / 0 / 30 / 60 degrees. Each hops three times: 800 ms per
    //                 hop, 300 px along its angle (y x 0.3), CIRCLE warning SIZE 300 at the landing; every landing explodes
    //                 (boom 109122191: [DISTANCE] <= 150, bonus 150) and leaves a floor cube (antimatter_bottom 109122196).
    //   f13  6630 ms  every floor cube: custom 1 -- aims at the player FARTHEST from it, BOX warning 2000 x 40
    //                 (50 x scale 0.8) for o:warning_time - 200 = 1150 ms (+200); at 1350 ms it flies 2000 px along that
    //                 line in 300 ms (attack_2 antimatter.atk bonus 150, push 300, lift 200).
    // The 1.1 s kept after each explosion is only there so the client can play the boom animation (17 frames).
    // Not from data / simplified here:
    //   * the row cube's and the flying cube's own hit boxes (their ANI attack boxes were not read): the row cube uses a
    //     118 x 80 px box, the flying cube hits its whole 2000 x 40 line while it flies;
    //   * the centre explosion is one hit of bonus 200 (the source adds a boom of scale 2 = a second hit of bonus 150);
    //   * BOX warnings are taken as starting at the object and running forward;
    //   * a parry only does what every parry does here (no source [CHARACTER PARRYING ADD COUNT] bookkeeping).
    public partial class RaidSimulation
    {
        public const string AnimaWlCore = "AnimaWlCore",
            AnimaWlHop = "AnimaWlHop",
            AnimaWlLine = "AnimaWlLine",
            AnimaWlRow = "AnimaWlRow",
            AnimaWlRowParry = "AnimaWlRowParry",
            AnimaWlFloor = "AnimaWlFloor",
            AnimaWlClock = "AnimaWlClock";
        // v128 (user 2026-11-11: "카메라 앵글이나 비주얼이 원작과 다르다, 맞춰줘"): the Anima phase-1 room is the source map
        // anima/100012613.map at 1:1, like Nabel's rooms -- one world unit is 56 map px across and 32 map px deep, the world origin is
        // the script's map centre (c:centermapX 760, c:centermapY 390). Until v127 the whole map was squeezed into the +-9 x +-3 box
        // (85 x 70 px a unit), which made characters, speeds and ranges 1.52 times too large against the map.
        // Movable area from the map's [map tile] grid (98 x 70 cells of 16 x 12 px): rows 20..47 = map y 240..576, every column.
        public const float AnimaLowPxX = 56f, AnimaLowPxY = 32f, AnimaWidthLaserSeconds = 9.08f;
        // 2026-12-08: movable area / points from DungeonRooms (Tools/GenerateDungeonRooms.py; original values unchanged, edits in Data/DungeonOverrides).
        public static readonly float AnimaRoomMinX = DungeonRooms.Anima.MinX,
            AnimaRoomMaxX = DungeonRooms.Anima.MaxX,
            AnimaRoomMinY = DungeonRooms.Anima.MinY,
            AnimaRoomMaxY = DungeonRooms.Anima.MaxY,
            AnimaRoomBossX = DungeonRooms.Anima.PointX("boss"),
            AnimaRoomBossY = DungeonRooms.Anima.PointY("boss"),
            AnimaRoomStartX = DungeonRooms.Anima.PointX("start"),
            AnimaRoomStartY = DungeonRooms.Anima.PointY("start");
        // The whole movable area as one box (failure hits that strike everybody).
        public static Vector2 AnimaRoomCentre => AnimaLowMap((AnimaRoomMinX + AnimaRoomMaxX) * .5f, (AnimaRoomMinY + AnimaRoomMaxY) * .5f);

        public static Vector2 AnimaRoomHalf => new Vector2(
            (AnimaRoomMaxX - AnimaRoomMinX) * .5f / AnimaLowPxX + 1,
            (AnimaRoomMaxY - AnimaRoomMinY) * .5f / AnimaLowPxY + 1);
        public bool AnimaRoomActive => IsNabel && NabelStage == 0 && NabelBossPhase == 1 && !NabelCorridor && !NabelInCamp;

        public static Vector2 AnimaRoomClamp(Vector2 w)
        {
            var p = AnimaLowPx(w);

            if (DungeonRooms.Anima.Multi)
            {
                if (DungeonRooms.Anima.Inside(p.x, p.y))
                {
                    return w;
                }

                DungeonRooms.Anima.Nearest(p.x, p.y, out float mx, out float my);
                return AnimaLowMap(mx, my);
            }

            if (p.x >= AnimaRoomMinX && p.x <= AnimaRoomMaxX && p.y >= AnimaRoomMinY && p.y <= AnimaRoomMaxY)
            {
                return w; // inside: untouched (no px round trip)
            }

            return AnimaLowMap(
                Math.Max(AnimaRoomMinX, Math.Min(AnimaRoomMaxX, p.x)),
                Math.Max(AnimaRoomMinY, Math.Min(AnimaRoomMaxY, p.y)));
        }
        // v132 (user 2026-11-11: "2페이즈·엘디르 방 1:1 전환"): Anima phase 2 is its source map anima/100012614.map at 1:1 too -- one world
        //  unit is 56 x 32 map px (until v131 the phase-2 code mapped 119.4 x 66.7 px to a unit: the map squeezed 2.1 times against the
        //  characters). The world origin stays the phase-2 scripts' map centre (778, 412). Movable area from the map's [map tile] grid
        //  (98 x 70 cells of 16 x 12 px, RLE 0 x 1560, 2, 0 x 7, 2 x 294, 0 x 2842, 2 x 2156): rows 19..47 = map y 228..576; x 16..1552
        //  as in phase 1. [monster] 109017260 at (796, 371), [dungeon start area] 645 370. The find-cube / cube-defense side rooms use
        //  the same box (their dark maps share the layout).
        public const float Anima2PxX = 56f, Anima2PxY = 32f, Anima2CentreX = 778f, Anima2CentreY = 412f;
        // 2026-12-08: movable area / points from DungeonRooms (Tools/GenerateDungeonRooms.py; original values unchanged, edits in Data/DungeonOverrides).
        public static readonly float Anima2RoomMinX = DungeonRooms.Anima2.MinX,
            Anima2RoomMaxX = DungeonRooms.Anima2.MaxX,
            Anima2RoomMinY = DungeonRooms.Anima2.MinY,
            Anima2RoomMaxY = DungeonRooms.Anima2.MaxY,
            Anima2RoomBossX = DungeonRooms.Anima2.PointX("boss"),
            Anima2RoomBossY = DungeonRooms.Anima2.PointY("boss"),
            Anima2RoomStartX = DungeonRooms.Anima2.PointX("start"),
            Anima2RoomStartY = DungeonRooms.Anima2.PointY("start");
        public bool Anima2RoomActive => IsNabel && NabelStage == 0 && NabelBossPhase == 2 && !NabelCorridor && !NabelInCamp;

        public static Vector2 Anima2Px(Vector2 w) => new Vector2(w.x * Anima2PxX + Anima2CentreX, Anima2CentreY - w.y * Anima2PxY);

        public static Vector2 Anima2RoomCentre => AnimaFindPixelToWorld(
            (Anima2RoomMinX + Anima2RoomMaxX) * .5f,
            (Anima2RoomMinY + Anima2RoomMaxY) * .5f);

        public static Vector2 Anima2RoomHalf => new Vector2(
            (Anima2RoomMaxX - Anima2RoomMinX) * .5f / Anima2PxX + 1,
            (Anima2RoomMaxY - Anima2RoomMinY) * .5f / Anima2PxY + 1);

        public static Vector2 Anima2RoomClamp(Vector2 w)
        {
            var p = Anima2Px(w);

            if (DungeonRooms.Anima2.Multi)
            {
                if (DungeonRooms.Anima2.Inside(p.x, p.y))
                {
                    return w;
                }

                DungeonRooms.Anima2.Nearest(p.x, p.y, out float mx, out float my);
                return AnimaFindPixelToWorld(mx, my);
            }

            if (p.x >= Anima2RoomMinX && p.x <= Anima2RoomMaxX && p.y >= Anima2RoomMinY && p.y <= Anima2RoomMaxY)
            {
                return w;
            }

            return AnimaFindPixelToWorld(
                Math.Max(Anima2RoomMinX, Math.Min(Anima2RoomMaxX, p.x)),
                Math.Max(Anima2RoomMinY, Math.Min(Anima2RoomMaxY, p.y)));
        }

        void PlaceAnima2Room()
        {
            Boss.Position = AnimaFindPixelToWorld(Anima2RoomBossX, Anima2RoomBossY);

            foreach (var p in Players)
            {
                p.Position = AnimaFindPixelToWorld(Anima2RoomStartX - 28f * p.Id, Anima2RoomStartY);
            }
        }
        // v132 (user 2026-11-11: "원본 AI와 함께 전환"): Eldir's rooms at 1:1 -- phase 1 eldirh/100012615.map (boss 109017235 at 774, 295),
        //  phase 2 eldirh/100012620.map (the prototype 109017236 at 774, 305), [dungeon start area] 340 250 in both. Neither map has a
        //  [map tile] grid, so the movable box and the world origin are the scripts' own constants (engravedeldirh.mob / theprototype.mob
        //  [create var]): c:Map_End_L_X 0, R_X 1570, U_Y 200, D_Y 480, c:Map_Center_X 785, Y 340. One world unit = 56 x 32 map px.
        //  Research/eldir-ai-20261111/README.md.
        public const float EldirPxX = 56f, EldirPxY = 32f, EldirCentreX = 785f, EldirCentreY = 340f;
        // 2026-12-08: movable area / points from DungeonRooms (Tools/GenerateDungeonRooms.py; original values unchanged, edits in Data/DungeonOverrides).
        public static readonly float EldirRoomMinX = DungeonRooms.Eldir.MinX,
            EldirRoomMaxX = DungeonRooms.Eldir.MaxX,
            EldirRoomMinY = DungeonRooms.Eldir.MinY,
            EldirRoomMaxY = DungeonRooms.Eldir.MaxY,
            EldirStartX = DungeonRooms.Eldir.PointX("start"),
            EldirStartY = DungeonRooms.Eldir.PointY("start"),
            EldirBossX = DungeonRooms.Eldir.PointX("boss1"),
            Eldir1BossY = DungeonRooms.Eldir.PointY("boss1"),
            Eldir2BossY = DungeonRooms.Eldir.PointY("boss2");
        public bool EldirRoomActive => IsNabel && NabelStage == 1 && !NabelCorridor && !NabelInCamp;

        public static Vector2 EldirMap(float x, float y) => new Vector2((x - EldirCentreX) / EldirPxX, (EldirCentreY - y) / EldirPxY);

        public static Vector2 EldirPx(Vector2 w) => new Vector2(w.x * EldirPxX + EldirCentreX, EldirCentreY - w.y * EldirPxY);
        public static Vector2 EldirRoomCentre => EldirMap((EldirRoomMinX + EldirRoomMaxX) * .5f, (EldirRoomMinY + EldirRoomMaxY) * .5f);

        public static Vector2 EldirRoomHalf => new Vector2(
            (EldirRoomMaxX - EldirRoomMinX) * .5f / EldirPxX + 1,
            (EldirRoomMaxY - EldirRoomMinY) * .5f / EldirPxY + 1);

        public static Vector2 EldirRoomClamp(Vector2 w)
        {
            var p = EldirPx(w);

            if (DungeonRooms.Eldir.Multi)
            {
                if (DungeonRooms.Eldir.Inside(p.x, p.y))
                {
                    return w;
                }

                DungeonRooms.Eldir.Nearest(p.x, p.y, out float mx, out float my);
                return EldirMap(mx, my);
            }

            if (p.x >= EldirRoomMinX && p.x <= EldirRoomMaxX && p.y >= EldirRoomMinY && p.y <= EldirRoomMaxY)
            {
                return w;
            }

            return EldirMap(Math.Max(EldirRoomMinX, Math.Min(EldirRoomMaxX, p.x)), Math.Max(EldirRoomMinY, Math.Min(EldirRoomMaxY, p.y)));
        }

        void PlaceEldirRoom()
        {
            Boss.Position = EldirMap(EldirBossX, NabelBossPhase == 2 ? Eldir2BossY : Eldir1BossY);

            foreach (var p in Players)
            {
                p.Position = EldirMap(EldirStartX - 28f * p.Id, EldirStartY);
            }
        }

        // A failure / room-wide hit: the whole movable box of the room the boss stands in.
        Vector2 NabelRoomBoxCentre => Anima2RoomActive
            ? Anima2RoomCentre
            : AnimaRoomActive ? AnimaRoomCentre : EldirRoomActive ? EldirRoomCentre : Vector2.zero;

        Vector2 NabelRoomBoxHalf => Anima2RoomActive
            ? Anima2RoomHalf
            : AnimaRoomActive ? AnimaRoomHalf : EldirRoomActive ? EldirRoomHalf : new Vector2(9, 3);

        // [monster] 109017259 at (792, 367), [dungeon start area] 624 370 (the party stands 28 px apart, as in Nabel's room).
        void PlaceAnimaRoom()
        {
            Boss.Position = AnimaLowMap(AnimaRoomBossX, AnimaRoomBossY);

            foreach (var p in Players)
            {
                p.Position = AnimaLowMap(AnimaRoomStartX - 28f * p.Id, AnimaRoomStartY);
            }
        }
        public const int AnimaLowCount = 8,
            AnimaLowWidthLaser = 4,
            AnimaLowFrontThrow = 6,
            AnimaLowBigCube = 1,
            AnimaLowAttack10 = 7,
            AnimaLowCubeSpear = 0,
            AnimaLowOutCorn = 5,
            AnimaLowCubeLaser = 3,
            AnimaLowDiagonalSpear = 2;
        public const string AnimaDsClock = "AnimaWlDsClock", AnimaDsBand = "AnimaWlDsBand", AnimaDsSlash = "AnimaWlDsSlash";
        public const float AnimaDiagonalAct2 = 5.12f, AnimaDiagonalAct3 = 9.04f, AnimaDiagonalSpearSeconds = 12.2f;
        public const int AnimaAtt2GroggyTicks = 240;
        public const float AnimaAtt2GroggyRate = 1.75f;
        public int AnimaAtt2GroggyUntil;
        public const string AnimaA9Clock = "AnimaWlA9Clock",
            AnimaA9Line = "AnimaWlA9Line",
            AnimaA9Kick = "AnimaWlA9Kick",
            AnimaA9Return = "AnimaWlA9Return",
            AnimaA9ReturnParry = "AnimaWlA9ReturnParry";
        public const float AnimaAttack9Act1 = 3.72f, AnimaAttack9Act2 = 14.72f, AnimaAttack9Seconds = 27.25f, AnimaAttack9Rearm = 23.6f;
        public const string AnimaClClock = "AnimaWlClClock", AnimaClLine = "AnimaWlClLine", AnimaClLineParry = "AnimaWlClLineParry";
        public const float AnimaCubeLaserAct = 7.51f, AnimaCubeLaserSeconds = 15.17f;
        public const string AnimaOcClock = "AnimaWlOcClock", AnimaOcBurst = "AnimaWlOcBurst", AnimaOcHop = "AnimaWlOcHop";
        public const float AnimaOutCornAct = 5.93f, AnimaOutCornSeconds = 16.89f;
        public const string AnimaCsClock = "AnimaWlCsClock";
        public const float AnimaCubeSpearSeconds = 14.45f;
        public const string AnimaA10Line = "AnimaWlA10Line", AnimaA10Clock = "AnimaWlA10Clock";
        //  remaining count is > 0 the animation returns to the LOOP START frame and the count drops by one -> the section plays 16
        //  times. Frames 0-6 900 ms + 150, 16 x 300 = 4800, frames 10-13 1950: the action lasts 7800 ms, not 3300 (the plain sum of the
        //  DELAYs). The script agrees: its [FRAME] 7 trigger is [LIMIT] 1, and the second volley sits behind [CHECK TIME] 4000.
        //  Research/BOSS-MOTION-AUDIT-20261113.md section 3.
        public const float AnimaAttack10Seconds = 7.8f, AnimaAttack10Second = 4f;
        public const string AnimaBcClock = "AnimaWlBcClock",
            AnimaBcDrop = "AnimaWlBcDrop",
            AnimaBcRing = "AnimaWlBcRing",
            AnimaBcRingHit = "AnimaWlBcRingHit", // 2026-12-10 one APPEND HIT of a ring check (AnimaRingCheck; the client draws nothing for it)
            AnimaBcReturn = "AnimaWlBcReturn",
            AnimaBcReturnParry = "AnimaWlBcReturnParry";
        public const float AnimaBigCubeSeconds = 12.7f;
        // v128 (user 2026-11-11: "원작 화면대로 숨김"): a ring zone with this SourceAction keeps its hit and its waves but draws no RING warning.
        //  Big_Cube's two spread_circles are created with warning type 0 in the data, yet the source footage (1IS47DG3Rcg 15:49.5-15:51,
        //  15:54-15:55.5) shows no ring warning there.
        public const int AnimaRingNoWarning = 7;
        public const string AnimaA11Clock = "AnimaWlA11Clock",
            AnimaA11Clone = "AnimaWlA11Clone",
            AnimaA11Safe = "AnimaWlA11Safe",
            AnimaA11Bomb = "AnimaWlA11Bomb",
            AnimaA11Big = "AnimaWlA11Big",
            AnimaA11Line = "AnimaWlA11Line";
        public const float AnimaA11Hold = 1.32f,
            AnimaA11HoldMove = .5f,
            AnimaA11Act1 = 3.09f,
            AnimaA11Warn = 4.5f,
            AnimaA11Rise = .54f,
            AnimaA11Fly = .54f,
            AnimaA11Release = 10.19f,
            AnimaA11Seconds = 12.84f,
            AnimaA11Rearm = 12.69f;
        public const string AnimaFtWarn = "AnimaWlFtWarn",
            AnimaFtClock = "AnimaWlFtClock",
            AnimaFtBall = "AnimaWlFtBall",
            AnimaFtBack = "AnimaWlFtBack",
            AnimaFtDrop = "AnimaWlFtDrop",
            AnimaFtPoison = "AnimaWlFtPoison";
        public const float AnimaFrontThrowSeconds = 7.32f;
        public int AnimaLowOrder, AnimaLowIndex, AnimaLowUntil;
        public static readonly int[] AnimaWlAngles = { -60, -30, 0, 30, 60 };

        public static Vector2 AnimaLowMap(float x, float y) => new Vector2((x - 760f) / AnimaLowPxX, (390f - y) / AnimaLowPxY);

        public static Vector2 AnimaLowPx(Vector2 w) => new Vector2(w.x * AnimaLowPxX + 760f, 390f - w.y * AnimaLowPxY);
        public bool AnimaLowRunning => TickIndex < AnimaLowUntil;

        public int AnimaLowSlot(int index) => (AnimaLowOrder >> (3 * (index % AnimaLowCount))) & 7;

        void ResetAnimaLow()
        {
            AnimaLowOrder = AnimaLowIndex = AnimaLowUntil = AnimaAtt2GroggyUntil = 0;
        }

        void ShuffleAnimaLow()
        { // randomRangeExcept: a permutation of 0..7
            var order = Enumerable.Range(0, AnimaLowCount).ToArray();

            for (int i = AnimaLowCount - 1; i > 0; i--)
            {
                int j = (int)(NextRandom() % (uint)(i + 1));
                int t = order[i];
                order[i] = order[j];
                order[j] = t;
            }

            AnimaLowOrder = 0;

            for (int i = 0; i < AnimaLowCount; i++)
            {
                AnimaLowOrder |= order[i] << (3 * i);
            }

            AnimaLowOrder |= 1 << 24; // bit 24: drawn
        }

        // The scheduler's "low" branch: the next attack of the shuffled order.
        void BeginAnimaLow()
        {
            if ((AnimaLowOrder >> 24) == 0)
            {
                ShuffleAnimaLow();
            }

            int slot = AnimaLowSlot(AnimaLowIndex);
            AnimaLowIndex = (AnimaLowIndex + 1) % AnimaLowCount;

            if (AnimaStateQa && NabelNeutralizeCount > 0 && AnimaAtt2GroggyUntil == 0)
            {
                slot = AnimaLowDiagonalSpear; // v174 QA only, default OFF
            }

            if (slot == AnimaLowWidthLaser)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaWidthLaser() * 60f);
            }
            else if (slot == AnimaLowFrontThrow)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaFrontThrow() * 60f);
            }
            else if (slot == AnimaLowBigCube)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaBigCube() * 60f);
            }
            else if (slot == AnimaLowAttack10)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaAttack10() * 60f);
            }
            else if (slot == AnimaLowCubeSpear)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaCubeSpear() * 60f);
            }
            else if (slot == AnimaLowOutCorn)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaOutCorn() * 60f);
            }
            else if (slot == AnimaLowCubeLaser)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaCubeLaser() * 60f);
            }
            else if (slot == AnimaLowDiagonalSpear)
            {
                AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaDiagonalSpear() * 60f);
            }
        }

        float BeginAnimaWidthLaser()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaWidthLaserSeconds;
            Boss.PatternName = "인공신 아니마 · 큐브 폭발 (붉은 영역 회피, 보라색 큐브는 가드)";
            var target = ClosestAlivePlayer();
            int dir = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            var boss = AnimaLowPx(Boss.Position);
            var cube = new Vector2(boss.x + 75 * dir, boss.y);
            // centre cube: warning from 770 ms, explosion at 3330 ms
            var core = Circle(AnimaLowMap(cube.x, cube.y), 300f / AnimaLowPxX, 2.56f, .1f, 1.1f, Bonus(200), AnimaWlCore);
            core.Facing = dir;
            AddEnemy(core, .77f, ref end);

            // five cubes, three hops each; a landing explodes when the hop ends
            for (int line = 0; line < AnimaWlAngles.Length; line++)
            {
                double a = AnimaWlAngles[line] * Math.PI / 180;

                for (int hop = 1; hop <= 3; hop++)
                {
                    var at = new Vector2(cube.x + dir * 300f * hop * (float)Math.Cos(a), cube.y + 300f * hop * (float)Math.Sin(a) * .3f);
                    var from = new Vector2(
                        cube.x + dir * 300f * (hop - 1) * (float)Math.Cos(a),
                        cube.y + 300f * (hop - 1) * (float)Math.Sin(a) * .3f);
                    var z = Circle(AnimaLowMap(at.x, at.y), 150f / AnimaLowPxX, .8f, .1f, 1.1f, Bonus(150), AnimaWlHop);
                    z.TargetMaxZPx = AnimaBoomZposPx; // attack_0 boom_basic.act [ZPOS] <= 100
                    z.Offset = AnimaLowMap(from.x, from.y) - z.Center;
                    z.SourceAction = line * 3 + hop - 1;
                    z.Facing = dir;
                    AddEnemy(z, 3.33f + .8f * (hop - 1), ref end);
                }
            }

            // the floor cubes fire at 6630 ms: the aim is taken then, so a clock zone carries the moment (it never hits)
            var clock = Circle(new Vector2(100, 100), 0, 6.63f, .02f, .02f, 0, AnimaWlClock);
            clock.Offset = cube;
            clock.Facing = dir;
            AddEnemy(clock, 0, ref end);
            AddAnimaRowCubes(dir, .77f, ref end);
            Emit("AnimaWidthLaser", Boss.Position, dir, -1);
            return Mathf.Max(end, AnimaWidthLaserSeconds);
        }

        // The three row cubes of bigcubeland (manager 109128897), used by Width_laser (f7) and Big_Cube_1 (f6): see the notes above.
        void AddAnimaRowCubes(int dir, float delay, ref float end, int fixedParryRow = -1)
        {
            int[] perm = { 0, 1, 2 };

            for (int i = 2; i > 0; i--)
            {
                int j = (int)(NextRandom() % (uint)(i + 1));
                int t = perm[i];
                perm[i] = perm[j];
                perm[j] = t;
            }

            int[] lo = { -140, -50, 70 }, hi = { -70, 50, 140 };

            for (int row = 0; row < 3; row++)
            {
                float y = 390f + lo[row] + (float)(NextRandom() % (uint)(hi[row] - lo[row] + 1)), x = dir == 1 ? 10f - 50f : 1520f + 50f;
                bool parry = fixedParryRow >= 0 ? row == fixedParryRow : perm[row] == 1;
                // the cube: a 118 x 80 px box that starts 1800 ms after the row's warning and runs at 1700 px/s for 2210 px
                var cubeZone = Box(
                    AnimaLowMap(x, y),
                    new Vector2(59f / AnimaLowPxX, 40f / AnimaLowPxY),
                    1.8f,
                    1.3f,
                    .1f,
                    Bonus(150),
                    parry ? AnimaWlRowParry : AnimaWlRow);
                cubeZone.Velocity = new Vector2(dir * 1700f / AnimaLowPxX, 0);
                cubeZone.Facing = dir;
                cubeZone.SourceAction = row;

                if (parry)
                {
                    cubeZone.GuardCue = 2;
                }

                AddEnemy(cubeZone, delay, ref end);

                for (int k = 0; k < 15; k++)
                { // floor charges: dropped every 85 ms, 118 px apart, each explodes 1180 ms later
                    var f = Circle(
                        AnimaLowMap(x + dir * 118f * (k + 1), y),
                        160f / AnimaLowPxX,
                        1.18f,
                        .1f,
                        1.1f,
                        Bonus(150),
                        AnimaWlFloor);
                    f.TargetMaxZPx = AnimaBoomZposPx; // bigcubeland cubeboom_custom_02.act [ZPOS] <= 100
                    f.SourceAction = row * 15 + k;
                    f.Facing = dir;
                    AddEnemy(f, delay + 1.8f + .085f * (k + 1), ref end);
                }
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v125: ATTACK 0 = action/1phase/attack_0/cube_spear_1.act -> _2 -> _3 (Attack_0_0 / _1 / _2.ani:
        // 5380 + 4410 + 4660 = 14450 ms) + attack_0 antimatter.obj (109122190). Dumps: anima-low-attacks-dump.txt,
        // anima-attack0-objects-dump.txt. Times from the start:
        //   act 1  f0      0 ms  Anima faces the FARTHEST player ([GET TARGET] 1 DISTANCE HIGH).
        //          f4    400 ms  five cubes 100 px in front of her, o:summon_angle 0 / 20 / 40 / -20 / -40: each rises 250 px and
        //                        shows CIRCLE 300 at o:safe_distance = 350 px along its angle for 1800 ms.
        //          f11  1080 ms  three row cubes (bigcubeland managers).
        //          f23  2280 ms  the cubes fly there in 250 ms -> explosion ([DISTANCE] <= 150, bonus 150) and a floor cube; then a
        //                        second hop of 1.3 x 350 px in 1000 ms (CIRCLE 300) -> explosion and floor cube.
        //          f27-34 4660..5300 ms  she leaps to a random point x 400..1000, y 320..450.
        //   act 2  f0   5380 ms  the same five cubes again from her new place (rows at f8 = 6160 ms, fire at f19 = 7260 ms).
        //   act 3  f9  10510 ms  every floor cube returns to her (as in Big_Cube: 40 px line, one violet cube per volley).
        //          f19 11490 ms  spread_circle ARG 1500 0 100 250 3000 400: RING 3000 / 400 for 1500 ms, waves from 12990 ms.
        // Simplified: as for Big_Cube (ring = one moving band, the returning cube hits its line while it flies).
        float BeginAnimaCubeSpear()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaCubeSpearSeconds;
            Boss.PatternName = "인공신 아니마 · 큐브 창 (붉은 원 회피, 돌아오는 큐브와 파동 주의)";
            var dest = new Vector2(400f + NextRandom() % 601, 320f + NextRandom() % 131);
            var clock = Circle(new Vector2(100, 100), 0, AnimaCubeSpearSeconds, .02f, .02f, 0, AnimaCsClock);
            clock.Offset = dest;
            AddEnemy(clock, 0, ref end);
            AddAnimaSpearVolley(AnimaLowPx(Boss.Position), dest, .4f, 2.28f, 1.08f, 10.51f, ref end);
            var ring = new AttackZone
            {
                Center = AnimaLowMap(dest.x, dest.y),
                Radius = 1500f / AnimaLowPxX,
                InnerRadius = 200f / AnimaLowPxX,
                Shape = ZoneShape.Donut,
                Telegraph = 1.5f,
                ActiveTime = 1f, // [CHECK TIME] 100 ms checks 1..9; trigger 3 [CHECK TIME] 1000 destroys it
                Recovery = .1f,
                Damage = Bonus(150),
                TargetMaxZPx = AnimaRingZposPx, // spread_circle circle_warning.act [ZPOS] [<=] 150 (RaidSimulation.JumpZ.cs)
                Tag = AnimaBcRing
            };
            ring.HalfSize = new Vector2(200f / AnimaLowPxX, 0);
            AddEnemy(ring, 11.49f, ref end);
            Emit("AnimaCubeSpear", Boss.Position, 0, -1);
            return Mathf.Max(end, AnimaCubeSpearSeconds);
        }

        // One volley of five cubes from "boss" (map px): cubes appear after "appear" s, fire after "fire" s, the rows come after
        // "rows" s and the floor cubes return to "home" after "back" s (all counted from now).
        void AddAnimaSpearVolley(Vector2 boss, Vector2 home, float appear, float fire, float rows, float back, ref float end)
        {
            PlayerState far = null;
            float best = -1;

            foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom))
            {
                var q = AnimaLowPx(p.Position);
                float d = (q.x - boss.x) * (q.x - boss.x) + (q.y - boss.y) * (q.y - boss.y);

                if (d > best)
                {
                    best = d;
                    far = p;
                }
            }

            int dir = far != null && AnimaLowPx(far.Position).x < boss.x ? -1 : 1;
            AddAnimaRowCubes(dir, rows, ref end);
            int parryCube = (int)(NextRandom() % 5), parryHop = (int)(NextRandom() % 2);
            int[] angles = { 0, 20, 40, -20, -40 };

            for (int c = 0; c < 5; c++)
            {
                double a = angles[c] * Math.PI / 180, h = angles[c] * .5 * Math.PI / 180;
                var start = new Vector2(boss.x + dir * 100f * (float)Math.Cos(h), boss.y + 100f * (float)Math.Sin(h));
                var one = new Vector2(start.x + dir * 350f * (float)Math.Cos(a), start.y + 350f * (float)Math.Sin(a));
                var two = new Vector2(one.x + dir * 455f * (float)Math.Cos(a), one.y + 455f * (float)Math.Sin(a));

                for (int hop = 0; hop < 2; hop++)
                {
                    var at = hop == 0 ? one : two;
                    var from = hop == 0 ? start : one;
                    var z = Circle(
                        AnimaLowMap(at.x, at.y),
                        150f / AnimaLowPxX,
                        hop == 0 ? fire + .25f - appear : 1f,
                        .1f,
                        1.1f,
                        Bonus(150),
                        AnimaWlHop);
                    z.TargetMaxZPx = AnimaBoomZposPx; // Cube_Spear creates attack_0 boom 109122191: [ZPOS] <= 100
                    z.Offset = AnimaLowMap(from.x, from.y) - z.Center;
                    z.SourceAction = 200 + c * 2 + hop;
                    z.Facing = dir;
                    AddEnemy(z, hop == 0 ? appear : fire + .25f, ref end);
                    float dx = home.x - at.x, dy = home.y - at.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                    bool parry = c == parryCube && hop == parryHop;
                    var r = Box(
                        AnimaLowMap(at.x, at.y),
                        new Vector2(len / AnimaLowPxX, 20f / AnimaLowPxY),
                        1f,
                        .35f,
                        .2f,
                        Bonus(150),
                        parry ? AnimaBcReturnParry : AnimaBcReturn);
                    r.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                    r.SourceAction = c * 2 + hop;

                    if (parry)
                    {
                        r.GuardCue = 2;
                    }

                    AddEnemy(r, back, ref end);
                }
            }
        }

        void UpdateAnimaCubeSpear()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaCsClock && z.Age < z.Telegraph).ToArray())
            {
                float age = clock.Age, prev = age - FixedStep;
                var dest = clock.Offset;

                if (age >= 4.66f && prev < 5.3f)
                { // cube_spear_1 f27-34: the leap to the random point
                    var from = AnimaLowPx(Boss.Position);
                    float left = Mathf.Max(FixedStep, 5.3f - prev), k = Mathf.Clamp(FixedStep / left, 0, 1);
                    Boss.Position = AnimaLowMap(from.x + (dest.x - from.x) * k, from.y + (dest.y - from.y) * k);
                }

                if (prev < 5.38f && age >= 5.38f)
                {
                    float end = 0;
                    AddAnimaSpearVolley(dest, dest, 0f, 1.88f, .78f, 10.51f - 5.38f, ref end);
                    Emit("AnimaCubeSpear", Boss.Position, 1, -1);
                } // cube_spear_2
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v126: ATTACK 12 = action/1phase/attack_5/out_corn_1.act -> out_corn_2.act -> out_corn_3.act (out_corn_1 / 2 / 3.ani,
        // 35 frames each; the chain trigger sits on f34 = 5930 ms, the third lasts 5030 ms: 5930 + 5930 + 5030 = 16890 ms)
        // + attack_5 attack_sequence.obj (109122203) and anti.obj (109128901). Dumps: anima-low-rest-dump.txt,
        // anima-attack5-objects-dump.txt, anima-attack4-nested-dump.txt (antimatter_bottom). Times inside one action:
        //   every action, on set: [WHICH PLAYER] [GET TARGET RANDOM] 1 -- that player's position is the landing point;
        //          f0-7   0..640 ms  Anima leaps there (PARABOLA).
        //   act 1  f8     640 ms     attack_sequence ARG 0 800 0 delay(f8..f31) 200 200: CIRCLE warning SIZE 800 for 2190 ms
        //                            (+200), then [DISTANCE] <= 400 (athron.atk bonus 200, push 300, lift 200).
        //   act 1/2 f31  2770 ms     every 100 ms, twenty times (count k = 1..20): angle = k x 360/11, distance = 400 + 30 (k-1);
        //                            two cubes (anti) at (cos a x d, +-sin a x d x 0.25) from her. A cube starts at Anima and
        //                            flies there in o:Time = 1500 ms (act 1) / 1700 ms (act 2) under a following CIRCLE 200
        //                            warning; the landing explodes (boom scale 0.8: [DISTANCE] <= 120, bonus 150) and leaves a
        //                            floor cube (antimatter_bottom, scale 0.8, o:Anima_warning 1000). The pair with k = 5 gets
        //                            ARG .. 1: its two floor cubes are the VIOLET ones.
        //   act 2/3 f9    790 ms     every floor cube returns to Anima (custom_00, as in Big_Cube: 40 px line, black 600 ms or
        //                            violet 1000 ms, flight 350 ms from 1000 ms, bonus 150).
        //   act 3  f31   2770 ms     spread_circle ARG 1500 0 100 250 3000 400: RING 3000 / 400 for 1500 ms, then the waves.
        // Not from data / simplified here:
        //   * an object [POS] without MAP is taken as relative to Anima and mirrored by her facing (facing = toward the closest
        //     player when the attack starts);
        //   * the ring and the returning cubes as for Big_Cube.
        float BeginAnimaOutCorn()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaOutCornSeconds;
            Boss.PatternName = "인공신 아니마 · 바깥 원뿔 (붉은 원 회피, 돌아오는 보라색 큐브는 가드)";
            var target = ClosestAlivePlayer();
            int dir = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            var clock = Circle(new Vector2(100, 100), 0, AnimaOutCornSeconds, .02f, .02f, 0, AnimaOcClock);
            clock.Facing = dir;
            clock.Offset = AnimaRandomPlayerPx();
            AddEnemy(clock, 0, ref end);
            Emit("AnimaOutCorn", Boss.Position, dir, -1);
            return AnimaOutCornSeconds;
        }

        // [WHICH PLAYER] [GET TARGET RANDOM] 1: a random living player's position in map px (Anima's own when nobody lives).
        Vector2 AnimaRandomPlayerPx()
        {
            var alive = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom).OrderBy(p => p.Id).ToArray();
            return alive.Length == 0 ? AnimaLowPx(Boss.Position) : AnimaLowPx(alive[(int)(NextRandom() % (uint)alive.Length)].Position);
        }

        // The k-th cube pair of the spiral (k = 1..20) around "centre" (map px); side 0 = +y, 1 = -y.
        public static Vector2 AnimaOutCornCube(Vector2 centre, int dir, int k, int side)
        {
            double a = k * (360.0 / 11.0) * Math.PI / 180;
            float d = 400f + 30f * (k - 1), y = (float)Math.Sin(a) * d * .25f;
            return new Vector2(centre.x + dir * (float)Math.Cos(a) * d, centre.y + (side == 0 ? y : -y));
        }

        void UpdateAnimaOutCorn()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaOcClock && z.Age < z.Telegraph).ToArray())
            {
                float age = clock.Age, prev = age - FixedStep;
                int dir = clock.Facing;
                float end = 0;

                for (int act = 0; act < 3; act++)
                {
                    float a = age - AnimaOutCornAct * act, p = prev - AnimaOutCornAct * act;

                    if (a < 0)
                    {
                        break;
                    }

                    if (act > 0 && p < 0)
                    { // the next action is set: a new random target, and at f9 the floor cubes of the last one return to her
                        Vector2 old = clock.Offset, dest = AnimaRandomPlayerPx();

                        for (int k = 1; k <= 20; k++)
                        {
                            for (int side = 0; side < 2; side++)
                            {
                                var at = AnimaOutCornCube(old, dir, k, side);
                                float dx = dest.x - at.x, dy = dest.y - at.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                                bool parry = k == 5;
                                var r = Box(
                                    AnimaLowMap(at.x, at.y),
                                    new Vector2(len / AnimaLowPxX, 20f / AnimaLowPxY),
                                    1f,
                                    .35f,
                                    .2f,
                                    Bonus(150),
                                    parry ? AnimaBcReturnParry : AnimaBcReturn);
                                r.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                                r.SourceAction = 300 + k * 2 + side;

                                if (parry)
                                {
                                    r.GuardCue = 2;
                                }

                                AddEnemy(r, .79f, ref end);
                                r.RoomId = clock.RoomId;
                            }
                        }

                        clock.Offset = dest;
                        Boss.ActionSequence++;
                        Boss.ActionElapsed = 0;
                        Emit("AnimaOutCorn", Boss.Position, act, -1);
                    }

                    if (p < .64f)
                    { // f0-7: the leap (the last step lands on the point)
                        var from = AnimaLowPx(Boss.Position);
                        var dest = clock.Offset;
                        float left = Mathf.Max(FixedStep, .64f - p), step = Mathf.Clamp(FixedStep / left, 0, 1);
                        Boss.Position = AnimaLowMap(from.x + (dest.x - from.x) * step, from.y + (dest.y - from.y) * step);
                    }

                    if (act == 0 && p < .64f && a >= .64f)
                    {
                        var burst = Circle(Boss.Position, 400f / AnimaLowPxX, 2.19f, .1f, 1.1f, Bonus(200), AnimaOcBurst);
                        AddEnemy(burst, 0, ref end);
                        burst.RoomId = clock.RoomId;
                    }

                    if (act < 2)
                    {
                        for (int k = 1; k <= 20; k++)
                        {
                            float t = 2.77f + .1f * k;

                            if (!(p < t && a >= t))
                            {
                                continue;
                            }

                            for (int side = 0; side < 2; side++)
                            {
                                var at = AnimaOutCornCube(clock.Offset, dir, k, side);
                                var z = Circle(
                                    AnimaLowMap(at.x, at.y),
                                    120f / AnimaLowPxX,
                                    act == 0 ? 1.5f : 1.7f,
                                    .1f,
                                    1.1f,
                                    Bonus(150),
                                    AnimaOcHop);
                                z.TargetMaxZPx = AnimaBoomZposPx; // out_corn creates attack_0 boom 109122191 (scale 0.8): [ZPOS] <= 100
                                z.Offset = Boss.Position - z.Center;
                                z.SourceAction = k * 2 + side;
                                z.Facing = dir;
                                AddEnemy(z, 0, ref end);
                                z.RoomId = clock.RoomId;
                            }
                        }
                    }

                    if (act == 2 && p < 2.77f && a >= 2.77f)
                    {
                        var ring = new AttackZone
                        {
                            Center = Boss.Position,
                            Radius = 1500f / AnimaLowPxX,
                            InnerRadius = 200f / AnimaLowPxX,
                            Shape = ZoneShape.Donut,
                            Telegraph = 1.5f,
                            ActiveTime = 1f, // [CHECK TIME] 100 ms checks 1..9; trigger 3 [CHECK TIME] 1000 destroys it
                            Recovery = .1f,
                            Damage = Bonus(150),
                            TargetMaxZPx = AnimaRingZposPx, // spread_circle circle_warning.act [ZPOS] [<=] 150 (RaidSimulation.JumpZ.cs)
                            Tag = AnimaBcRing
                        };
                        ring.HalfSize = new Vector2(200f / AnimaLowPxX, 0);
                        AddEnemy(ring, 0, ref end);
                        ring.RoomId = clock.RoomId;
                    }
                }
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v126: ATTACK 9 = action/1phase/attack_3/cube_laser_1.act -> ATTACK 10 = cube_laser_2.act (both play Cube_laser_1.ani,
        // 62 frames, 7660 ms; the chain trigger of the first sits on f61 = 7510 ms: 7510 + 7660 = 15170 ms) + attack_3
        // antimatter.obj (109122199) and des.obj (109122200, a bare aim point). Dumps: anima-low-rest-dump.txt,
        // anima-attack2-3-objects-dump.txt. Each action, times inside it:
        //   f0       0 ms  [WHICH PLAYER] [GET TARGET RANDOM] 1 is saved; Anima moves to that player's position with
        //                  [OFFSET] -200 0 0 during f0-5 (480 ms) and at f5 turns to the player.
        //   f6     480 ms  seven cubes 75 px from her at -45 / -30 / ... / 45 degrees (y x 0.3), ARG distance 2000, warning =
        //                  delay(f16..f33) = 1900 ms, o:parring_on = a random permutation of 0..6 (the cube with 1 is VIOLET).
        //                  A cube rises 55 px and puts its aim point 2000 px out along its angle (y x 0.3).
        //   f10    880 ms  three row cubes (bigcubeland managers).
        //   f15   1430 ms  BOX warning from each cube to its aim point, 50 px wide, 1900 ms (+200), red or VIOLET.
        //   f34   3430 ms  the cubes fly to their aim points in 500 ms (attack_3 antimatter.atk bonus 200, push 300, lift 200).
        //   f39   5300 ms  every cube aims again from where it stopped: 2500 px toward the saved player (a random one when
        //                  that player is gone), BOX warning 2500 x 50 for 1400 ms (+200), red.
        //   f58   6710 ms  they fly those 2500 px in 500 ms ([ATTACKRECT] RESET: they can hit again); f61 7510 ms: destroyed.
        // Not from data / simplified here:
        //   * [OFFSET] -200 0 0 carries no [USE MY DIRECTION BASE], so it is taken as map x - 200: she always stops on the
        //     player's left and the fan opens to the right (clamped to leftmapX);
        //   * the flying cube hits its whole line while it flies.
        float BeginAnimaCubeLaser()
        {
            float end = 0;
            Boss.PatternName = "인공신 아니마 · 큐브 레이저 (붉은 선 회피, 보라색 선은 가드)";
            var clock = Circle(new Vector2(100, 100), 0, AnimaCubeLaserSeconds, .02f, .02f, 0, AnimaClClock);
            AddEnemy(clock, 0, ref end);
            AddAnimaCubeLaserVolley(clock, ref end);
            Emit("AnimaCubeLaser", Boss.Position, 1, -1);
            return AnimaCubeLaserSeconds;
        }

        // The i-th cube (0..6) of the fan around "at" (map px) and its aim point 2000 px out.
        public static Vector2 AnimaCubeLaserCube(Vector2 at, int dir, int i, float distance)
        {
            double a = (-45 + 15 * i) * Math.PI / 180;
            return new Vector2(at.x + dir * distance * (float)Math.Cos(a), at.y + distance * (float)Math.Sin(a) * .3f);
        }

        void AddAnimaCubeLaserVolley(AttackZone clock, ref float end)
        {
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaCubeLaserAct;
            var alive = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom).OrderBy(p => p.Id).ToArray();
            var target = alive.Length == 0 ? null : alive[(int)(NextRandom() % (uint)alive.Length)];
            var tp = target != null ? AnimaLowPx(target.Position) : AnimaLowPx(Boss.Position);
            var dest = new Vector2(Math.Max(10f, tp.x - 200f), tp.y);
            int dir = tp.x < dest.x ? -1 : 1;
            clock.Offset = dest;
            clock.Facing = dir;
            clock.TargetId = target != null ? target.Id : -1;
            int[] perm = Enumerable.Range(0, 7).ToArray();

            for (int i = 6; i > 0; i--)
            {
                int j = (int)(NextRandom() % (uint)(i + 1));
                int t = perm[i];
                perm[i] = perm[j];
                perm[j] = t;
            }

            AddAnimaRowCubes(dir, .88f, ref end);

            for (int i = 0; i < 7; i++)
            {
                Vector2 cube = AnimaCubeLaserCube(dest, dir, i, 75f), aim = AnimaCubeLaserCube(cube, dir, i, 2000f);
                float dx = aim.x - cube.x, dy = aim.y - cube.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                bool parry = perm[i] == 1;
                var z = Box(
                    AnimaLowMap(cube.x, cube.y),
                    new Vector2(len / AnimaLowPxX, 25f / AnimaLowPxY),
                    1.9f,
                    .5f,
                    .2f,
                    Bonus(200),
                    parry ? AnimaClLineParry : AnimaClLine);
                z.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                z.SourceAction = i;
                z.Facing = dir;

                if (parry)
                {
                    z.GuardCue = 2;
                }

                AddEnemy(z, 1.43f, ref end);
                z.RoomId = clock.RoomId;
            }
        }

        void UpdateAnimaCubeLaser()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaClClock && z.Age < z.Telegraph).ToArray())
            {
                float age = clock.Age, prev = age - FixedStep, end = 0;

                if (prev < AnimaCubeLaserAct && age >= AnimaCubeLaserAct)
                {
                    AddAnimaCubeLaserVolley(clock, ref end);
                    Emit("AnimaCubeLaser", Boss.Position, 2, -1);
                } // cube_laser_2
                float a = age >= AnimaCubeLaserAct ? age - AnimaCubeLaserAct : age, p = a - FixedStep;
                int dir = clock.Facing;
                var dest = clock.Offset;

                if (p < .48f)
                { // f0-5: to the player's side
                    var from = AnimaLowPx(Boss.Position);
                    float left = Mathf.Max(FixedStep, .48f - p), step = Mathf.Clamp(FixedStep / left, 0, 1);
                    Boss.Position = AnimaLowMap(from.x + (dest.x - from.x) * step, from.y + (dest.y - from.y) * step);
                }

                if (p < 5.3f && a >= 5.3f)
                { // f39: the second aim, at the saved player
                    var target = Players.Find(q => q.Id == clock.TargetId && q.Hp > 0 && !q.Departed && q.RoomId == clock.RoomId);
                    var tp = target != null ? AnimaLowPx(target.Position) : AnimaRandomPlayerPx();

                    for (int i = 0; i < 7; i++)
                    {
                        var cube = AnimaCubeLaserCube(AnimaCubeLaserCube(dest, dir, i, 75f), dir, i, 2000f);
                        float dx = tp.x - cube.x, dy = tp.y - cube.y;
                        var z = Box(
                            AnimaLowMap(cube.x, cube.y),
                            new Vector2(2500f / AnimaLowPxX, 25f / AnimaLowPxY),
                            1.41f,
                            .5f,
                            .2f,
                            Bonus(200),
                            AnimaClLine);
                        z.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                        z.SourceAction = 10 + i;
                        z.Facing = dir;
                        AddEnemy(z, 0, ref end);
                        z.RoomId = clock.RoomId;
                    }
                }
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v126: ATTACK 6 = action/1phase/attack_2/diagonal_spear_1.act -> _2 -> _3 (Diagonal_Spear_1 / 2 / 3.ani; the chain
        // triggers sit on f43 = 5120 ms and f36 = 3920 ms, the third lasts 3160 ms: 12200 ms) + attack_2 attack_2_warning.obj
        // (109122194), bigcube.obj (109122189), spread_circle.obj (109122197). Dumps: anima-low-rest-dump.txt,
        // anima-attack2-3-objects-dump.txt, anima-att2-groggy-dump.txt.
        //   on set  o:att_2_sequence_0 = 0 | 1 at random, o:att_2_sequence_1 = the other (0 = "vertical", 1 = "horizontal").
        //   act 1  f4    400 ms  o:att_2_xpos = rr(300, 1100), o:att_2_ypos = rr(340, 440); a BOX 2100 x 500 over the whole field
        //                        for 1900 ms, [NO GAUGE] (a tint only, no damage).
        //          f22  2200 ms  two warning objects, o:warning_time 2000. Sequence 0: BOX 5000 x 300 at y = ypos +- 150, moving
        //                        50 px outward in 1000 ms. Sequence 1: BOX 2000 x 2000 at x = xpos +- 1000, moving 100 px outward.
        //                        No gauge for the first 1000 ms, then a gauge of 900 ms.
        //          f41  4020 ms  every enemy NOT inside the safe rectangle is hit once (Default.atk ATTACK02: bonus 300, push 300,
        //                        lift 200). Safe: RECT 3000 x 100 at ypos (sequence 0) / 200 wide at xpos (sequence 1).
        //   act 2  f1 100 ms tint 1500 ms; f15 1500 ms warnings with sequence 1's value; f34 3320 ms hit.
        //   act 3  f0      0 ms  the big cube appears 500 px over the map centre and sinks to 150 px in 500 ms; Anima moves to
        //                        (centermapX - 400, centermapY) during f0-7 (560 ms).
        //          f8    640 ms  she faces the centre: CIRCLE 1000 at the centre, VIOLET, for delay(f8..f15) = 740 ms (+200), with a
        //                        [CHARACTER PARRYING CHECKER] on f16.
        //          f13-18 1120..1560 ms  she dashes 450 px.
        //          f16  1380 ms  every enemy within 500 px of the centre is hit (ATTACK02, bonus 300). When somebody parried:
        //                        [SET CUSTOM ACTION] 19 = Custom/Att_2_Groogy.act -> Att_2_Groogy_Loop.act: o:groogy_time 4000 ms,
        //                        damage reduce -o:groggy_bonus_rate = 75 % more damage (normal); the big cube is destroyed.
        //          f17  1460 ms  otherwise the big cube explodes: spread_circle ARG 0 0 100 350 3500 100 1 (type 1: no warning)
        //                        -- eight waves 100 ms apart, outer radius 225, 400 ... 1450 px, 350 px deep, never inside 50 px
        //                        (attack_2 antimatter.atk bonus 150).
        // Not from data / simplified here:
        //   * the parry check is the guard system's own (the player has to stand inside the violet circle and guard the hit);
        //     what the source checker counts for players outside the circle was not read;
        //   * the two warned areas are boxes reaching far beyond the map.
        float BeginAnimaDiagonalSpear()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaDiagonalAct2;
            Boss.PatternName = "인공신 아니마 · 대각선 창 (안전 띠로 이동, 보라색 베기는 가드)";
            var clock = Circle(new Vector2(100, 100), 0, AnimaDiagonalSpearSeconds, .02f, .02f, 0, AnimaDsClock);
            clock.Facing = (int)(NextRandom() % 2);
            AddEnemy(clock, 0, ref end);
            Emit("AnimaDiagonalSpear", Boss.Position, 0, -1);
            return AnimaDiagonalSpearSeconds;
        }

        void AddAnimaDiagonalBands(AttackZone clock, int type)
        {
            float x = 300f + NextRandom() % 801, y = 340f + NextRandom() % 101, end = 0;

            for (int side = 0; side < 2; side++)
            {
                float sg = side == 0 ? -1f : 1f;
                var z = type == 0 ? Box(
                    AnimaLowMap(760f, y + sg * 650f),
                    new Vector2(3000f / AnimaLowPxX, 600f / AnimaLowPxY),
                    1.82f,
                    .1f,
                    1.2f,
                    Bonus(300),
                    AnimaDsBand)
                             : Box(
                                 AnimaLowMap(x + sg * 1600f, 390f),
                                 new Vector2(1500f / AnimaLowPxX, 1500f / AnimaLowPxY),
                                 1.82f,
                                 .1f,
                                 1.2f,
                                 Bonus(300),
                                 AnimaDsBand);
                z.Offset = new Vector2(x, y);
                z.SourceAction = type * 2 + side;
                AddEnemy(z, 0, ref end);
                z.RoomId = clock.RoomId;
            }
        }

        // Parry success on the violet slash (f16): Att_2_Groogy -- 4000 ms, 75 % more damage; the rest of the action is dropped.
        public void AnimaAtt2Parried()
        {
            foreach (var clock in Zones.Where(z => z.Tag == AnimaDsClock))
            {
                clock.SourceAction = 9;
            }

            NabelVulnerableUntilTick = AnimaAtt2GroggyUntil = TickIndex + AnimaAtt2GroggyTicks;
            AnimaLowUntil = TickIndex;
            Boss.PatternName = "패링 성공 · 그로기 (받는 피해 증가)";
            Emit("AnimaAtt2Groggy", Boss.Position, 0, -1);
        }

        void UpdateAnimaDiagonalSpear()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaDsClock && z.Age < z.Telegraph && z.SourceAction != 9).ToArray())
            {
                float age = clock.Age, prev = age - FixedStep, end = 0;
                int first = clock.Facing;

                if (prev < 2.2f && age >= 2.2f)
                {
                    AddAnimaDiagonalBands(clock, first);
                }

                if (prev < AnimaDiagonalAct2 && age >= AnimaDiagonalAct2)
                {
                    Boss.ActionSequence++;
                    Boss.ActionElapsed = 0;
                    Boss.ActionDuration = AnimaDiagonalAct3 - AnimaDiagonalAct2;
                }

                if (prev < AnimaDiagonalAct2 + 1.5f && age >= AnimaDiagonalAct2 + 1.5f)
                {
                    AddAnimaDiagonalBands(clock, 1 - first);
                }

                float a = age - AnimaDiagonalAct3, p = prev - AnimaDiagonalAct3;

                if (a < 0)
                {
                    continue;
                }

                if (p < 0)
                {
                    Boss.ActionSequence++;
                    Boss.ActionElapsed = 0;
                    Boss.ActionDuration = AnimaDiagonalSpearSeconds - AnimaDiagonalAct3;
                    Emit("AnimaDiagonalSpear", Boss.Position, 3, -1);
                }

                if (p < .56f)
                { // f0-7: to the left of the centre
                    var from = AnimaLowPx(Boss.Position);
                    float left = Mathf.Max(FixedStep, .56f - p), step = Mathf.Clamp(FixedStep / left, 0, 1);
                    Boss.Position = AnimaLowMap(from.x + (360f - from.x) * step, from.y + (390f - from.y) * step);
                }

                if (p < .64f && a >= .64f)
                {
                    var slash = Circle(AnimaLowMap(760f, 390f), 500f / AnimaLowPxX, .74f, .1f, .3f, Bonus(300), AnimaDsSlash);
                    slash.GuardCue = 2;
                    AddEnemy(slash, 0, ref end);
                    slash.RoomId = clock.RoomId;
                }

                if (a >= 1.12f && p < 1.56f)
                { // f13-18: the dash, 450 px
                    var from = AnimaLowPx(Boss.Position);
                    float span = Math.Min(a, 1.56f) - Math.Max(p, 1.12f);
                    Boss.Position = AnimaLowMap(from.x + 450f * span / .44f, from.y);
                }

                if (p < 1.46f && a >= 1.46f)
                {
                    var ring = new AttackZone
                    {
                        Center = AnimaLowMap(760f, 390f),
                        Radius = 225f / AnimaLowPxX,
                        InnerRadius = 50f / AnimaLowPxX,
                        Shape = ZoneShape.Donut,
                        Telegraph = 0,
                        ActiveTime = 1f, // [CHECK TIME] 100 ms checks 1..9; trigger 3 [CHECK TIME] 1000 destroys it
                        Recovery = .1f,
                        Damage = Bonus(150),
                        TargetMaxZPx = AnimaRingZposPx, // spread_circle circle_warning.act [ZPOS] [<=] 150 (RaidSimulation.JumpZ.cs)
                        Tag = AnimaBcRing
                    };
                    ring.HalfSize = new Vector2(50f / AnimaLowPxX, 175f / AnimaLowPxX);
                    AddEnemy(ring, 0, ref end);
                    ring.RoomId = clock.RoomId;
                }
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v127: mid group, ATTACK 19 = action/1phase/attack_9/attack_9_0.act -> etc 9 attack_9_1.act -> etc 10 attack_9_2.act
        // (Attack_9_0.ani: the change sits on f18 = 3720 ms; Attack_9_1.ani loops for o:att_9_time = 11000 ms; Attack_9_2.ani
        // 12530 ms: 27250 ms) + attack_9 revolution.obj (109122202), rev_anti.obj (109122213), anti.obj (109122214).
        // Dumps: anima-midhigh-acts-dump.txt, anima-attack9-11-objects-dump.txt. Times from the start:
        //   act 0  f9    1350 ms  Anima teleports to the map centre.
        //          f14   3120 ms  three "revolution" points at 0 / 120 / 240 degrees, o:lifetime = att_9_time - 1500 = 9500 ms:
        //                         they circle her at RADIUS 1000, ELLIPSE_RATE 30 (y x 0.3), RPM -10 (60 degrees a second); at
        //                         lifetime x 0.5 = 4750 ms the revolution is set again with RPM 10 and the same START ANGLE.
        //                         Every 150 ms each point leaves a cube (rev_anti type 0): it rises 75 px for 540 ms, shows a BOX
        //                         from itself to Anima, 30 px wide, for 1200 ms (+200), and flies to her in 540 ms
        //                         (attack_9 antimatter.atk bonus 150, push 300, lift 200).
        //   act 1  3720 ms        a cube (anti) hangs 70 px over her place; she loops for 11000 ms.
        //   act 2  f0-5  14720 ms she steps to the cube with [OFFSET] -90 (750 ms) and turns to it.
        //          f6    15620 ms CIRCLE 300 on the cube for 1400 ms; f13 17020 ms the kick: explosion ([DISTANCE] <= 150,
        //                         bonus 150) and twelve cubes (rev_anti type 1) at 0 / 30 / ... / 330 degrees: a hop of 300 px
        //                         (y x 0.3) in 1000 ms with CIRCLE 300, explosion, a hop of 450 px more, explosion, floor cube.
        //          f14   17060 ms CIRCLE 300 again for 1360 ms; f19 18420 ms the second kick: twelve cubes at 15 / 45 / ... / 345
        //                         degrees, hops of 450 then 300 px. The cube at 0 degrees and the one at 165 degrees are VIOLET.
        //          f24   21670 ms every floor cube rises (1000 ms) and returns to her: BOX to her, 10 px wide, 1800 ms (+200),
        //                         black or VIOLET, then 350 ms of flight (bonus 150).
        //          f44   23600 ms spread_circle ARG 2000 0 100 250 3000 500: RING 3000 / 500 for 2000 ms, then the waves; the
        //                         mid timer is re-armed here (PROC trigger 6).
        // Not from data / simplified here:
        //   * [CHECK TIME] N without [REPEAT] is read as "every N ms" (spread_circle's hit check needs that reading);
        //   * the step of -90 px is taken against the direction to the closest player at the start;
        //   * a flying cube hits its whole line while it flies; the speech line (string 94540729) is not readable.
        // the angle advances by RPM x 2 pi / 60000 per ms, the position is centre + (cos, sin x ELLIPSE_RATE) x RADIUS (a fixed radius --
        // no radius-change group in this script), and a second [SET REVOLUTION] ADDS its START ANGLE to the current angle. So at
        // 4750 ms a point is at start - 285, gets + start, and turns back from there: the three points stay where the set of
        // three was and only the direction flips.
        public static float AnimaAttack9Angle(int point, float seconds) => seconds < 4.75f
            ? point * 120f - 60f * seconds
            : point * 240f - 285f + 60f * (seconds - 4.75f);

        public static Vector2 AnimaAttack9Cube(int point, int k)
        {
            double a = AnimaAttack9Angle(point, .15f * k) * Math.PI / 180;
            return new Vector2(760f + 1000f * (float)Math.Cos(a), 390f + 300f * (float)Math.Sin(a));
        }

        // The floor cube of direction b (0..23, b x 15 degrees) after its first (hop 1) or second (hop 2) landing.
        public static Vector2 AnimaAttack9Floor(int b, int hop)
        {
            float d = hop == 1 ? (b % 2 == 0 ? 300f : 450f) : 750f;
            double a = b * 15 * Math.PI / 180;
            return new Vector2(760f + d * (float)Math.Cos(a), 390f + d * (float)Math.Sin(a) * .3f);
        }

        float BeginAnimaAttack9()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaAttack9Act1;
            Boss.PatternName = "인공신 아니마 · 공전 큐브 (중앙으로 모이는 선 회피, 보라색 큐브는 가드)";
            var target = ClosestAlivePlayer();
            int dir = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            var clock = Circle(new Vector2(100, 100), 0, AnimaAttack9Seconds, .02f, .02f, 0, AnimaA9Clock);
            clock.Facing = dir;
            AddEnemy(clock, 0, ref end);
            Emit("AnimaAttack9", Boss.Position, 0, -1);
            return AnimaAttack9Seconds;
        }

        void UpdateAnimaAttack9()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaA9Clock && z.Age < z.Telegraph).ToArray())
            {
                float age = clock.Age, prev = age - FixedStep, end = 0;
                int dir = clock.Facing;

                if (prev < 1.35f && age >= 1.35f)
                {
                    Boss.Position = AnimaLowMap(760f, 390f);
                    Emit("AnimaTeleport", Boss.Position, 0, -1);
                }

                if (age >= 3.7f && prev < 13.3f)
                {
                    for (int k = 1; k <= 63; k++)
                    {
                        float t = 3.12f + .15f * k + .54f;

                        if (!(prev < t && age >= t))
                        {
                            continue;
                        }

                        for (int point = 0; point < 3; point++)
                        {
                            var cube = AnimaAttack9Cube(point, k);
                            float dx = 760f - cube.x, dy = 390f - cube.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                            var z = Box(
                                AnimaLowMap(cube.x, cube.y),
                                new Vector2(len / AnimaLowPxX, 15f / AnimaLowPxY),
                                1.2f,
                                .54f,
                                .2f,
                                Bonus(150),
                                AnimaA9Line);
                            z.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                            z.SourceAction = point * 100 + k;
                            AddEnemy(z, 0, ref end);
                            z.RoomId = clock.RoomId;
                        }
                    }
                }

                if (prev < AnimaAttack9Act1 && age >= AnimaAttack9Act1)
                {
                    Boss.ActionSequence++;
                    Boss.ActionElapsed = 0;
                    Boss.ActionDuration = AnimaAttack9Act2 - AnimaAttack9Act1;
                }

                float a = age - AnimaAttack9Act2, p = prev - AnimaAttack9Act2;

                if (a < 0)
                {
                    continue;
                }

                if (p < 0)
                {
                    Boss.ActionSequence++;
                    Boss.ActionElapsed = 0;
                    Boss.ActionDuration = AnimaAttack9Seconds - AnimaAttack9Act2;
                    Emit("AnimaAttack9", Boss.Position, 2, -1);
                }

                if (p < .75f)
                {
                    var from = AnimaLowPx(Boss.Position);
                    float left = Mathf.Max(FixedStep, .75f - p), step = Mathf.Clamp(FixedStep / left, 0, 1);
                    Boss.Position = AnimaLowMap(from.x + (760f - 90f * dir - from.x) * step, from.y + (390f - from.y) * step);
                }

                for (int kick = 0; kick < 2; kick++)
                {
                    float warn = kick == 0 ? .9f : 2.34f, hit = kick == 0 ? 2.3f : 3.7f;

                    if (p < warn && a >= warn)
                    {
                        var z = Circle(AnimaLowMap(760f, 390f), 150f / AnimaLowPxX, hit - warn, .1f, 1.1f, Bonus(150), AnimaA9Kick);
                        z.SourceAction = kick;
                        AddEnemy(z, 0, ref end);
                        z.RoomId = clock.RoomId;
                    }

                    if (p < hit && a >= hit)
                    {
                        for (int b = kick; b < 24; b += 2)
                        {
                            for (int hop = 1; hop <= 2; hop++)
                            {
                                Vector2 at = AnimaAttack9Floor(b, hop), from = hop == 1 ? new Vector2(760f, 390f) : AnimaAttack9Floor(b, 1);
                                var z = Circle(AnimaLowMap(at.x, at.y), 150f / AnimaLowPxX, 1f, .1f, 1.1f, Bonus(150), AnimaWlHop);
                                z.TargetMaxZPx = AnimaBoomZposPx; // attack_9 anti_custom_02 creates attack_0 boom 109122191: [ZPOS] <= 100
                                z.Offset = AnimaLowMap(from.x, from.y) - z.Center;
                                z.SourceAction = 400 + b * 2 + hop - 1;
                                z.Facing = 1;
                                AddEnemy(z, hop - 1, ref end);
                                z.RoomId = clock.RoomId;
                            }
                        }
                    }
                }

                if (p < 6.95f && a >= 6.95f)
                {
                    var home = AnimaLowPx(Boss.Position);

                    for (int b = 0; b < 24; b++)
                    {
                        var at = AnimaAttack9Floor(b, 2);
                        float dx = home.x - at.x, dy = home.y - at.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                        bool parry = b == 0 || b == 11;
                        var r = Box(
                            AnimaLowMap(at.x, at.y),
                            new Vector2(len / AnimaLowPxX, 5f / AnimaLowPxY),
                            1.8f,
                            .35f,
                            .2f,
                            Bonus(150),
                            parry ? AnimaA9ReturnParry : AnimaA9Return);
                        r.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                        r.SourceAction = b;

                        if (parry)
                        {
                            r.GuardCue = 2;
                        }

                        AddEnemy(r, 0, ref end);
                        r.RoomId = clock.RoomId;
                    }
                }

                if (p < 8.88f && a >= 8.88f)
                {
                    var ring = new AttackZone
                    {
                        Center = Boss.Position,
                        Radius = 1500f / AnimaLowPxX,
                        InnerRadius = 250f / AnimaLowPxX,
                        Shape = ZoneShape.Donut,
                        Telegraph = 2f,
                        ActiveTime = 1f, // [CHECK TIME] 100 ms checks 1..9; trigger 3 [CHECK TIME] 1000 destroys it
                        Recovery = .1f,
                        Damage = Bonus(150),
                        TargetMaxZPx = AnimaRingZposPx, // spread_circle circle_warning.act [ZPOS] [<=] 150 (RaidSimulation.JumpZ.cs)
                        Tag = AnimaBcRing
                    };
                    ring.HalfSize = new Vector2(250f / AnimaLowPxX, 0);
                    AddEnemy(ring, 0, ref end);
                    ring.RoomId = clock.RoomId;
                }
            }
        }
        // ---------------------------------------------------------------------------------------------------------------
        // v129: mid group, ATTACK 21 = action/1phase/attack_11/attack_11_0.act -> etc 18 attack_11_1.act (Attack_11_0.ani: the change
        // sits on f22 = 3090 ms; Attack_11_1.ani 5250 ms) + attack_11 player_hold (109122218), player_clone (109122216), safe_cube
        // (109128875), shield (109128876), anti (109122217), antiboom (109128873), bigcubeland bigcube (109122193), attack_8 cube_slash
        // (109122211). Dumps: anima-midhigh-acts-dump.txt, anima-attack9-11-objects-dump.txt, anima-attack4-nested-dump.txt.
        // Checked against the user's reference footage (1IS47DG3Rcg 16:21-16:31, y5wM7MB6TSA 22:58-23:09). Times from the start:
        //   0       a random living member (getRandomAliveMemberSeatIndex) is chosen; the speech notice.
        //   f11 1320 ms  everybody else is pushed away from Anima ([SUPER DAMAGE] PUSH VELOCITY 1000, PUSH TIME 500); the chosen one is
        //                grabbed ([BEGIN GRAB] 20 s) and carried in 500 ms to (1400, centermapY) when he stood left of centermapX, else to
        //                (100, centermapY). There: a red CIRCLE 100 under him (no gauge), a safe cube (ARG 200, 0) that jumps 200 px
        //                toward the centre, two clones (ARG +-60 degrees, 200 px: they glide 500 ms to +-(100, 173) toward the centre),
        //                and eight antiboom cubes that jump 200..500 px toward the centre (16 frames = 960 ms), lie 1500 ms and explode
        //                ([DISTANCE] <= 120). Each clone, once in place, makes its own safe cube (200 px at 50 +- 20 degrees toward the
        //                field centre, y x sin(0.3 a)), red circle and eight antiboom cubes.
        //   f14 2070 ms  Anima: frames 15-20 (2220..2820 ms) to mapCenterX() +- 600 on the side away from the held one; f21 she turns.
        //   f22 3090 ms  attack_11_1: bigcube 200 px in front (CIRCLE 800 for 4500 ms, then [DISTANCE] <= 400, bigcube.atk bonus 150);
        //                every 100 ms eight cube_slash walls (150, 250 ... 850 px in front, angles rr(110,130) / rr(50,70) by turns,
        //                loop 1500 ms); every 300 ms three anti cubes 50 px in front: they rise 70 px (540 ms), show a VIOLET BOX
        //                50 wide to the held one (count 0) or to clone 1 / 2 for 4500 ms (+500) and fly there (9 frames). A flying
        //                cube that comes within 100 px of a shield is stopped (custom 4); a parried one is stopped too (custom 3,
        //                neutralize gauge -3 %); one that arrives makes spread_circle ARG 0 0 100 350 3500 50 1: no warning, waves of
        //                175 px every 100 ms out to 1750 px, every [CHECK TIME] check hits the players at z <= 150 in the band 3 times (AnimaRingCheck, bonus 150).
        //   safe cube: a player without one who comes within 50 px takes it: a shield (attack_12 shield ANI, scale 0.7) follows him.
        //   v171 Attack_11_1.ani has an in-ANI repeat: [LOOP START] frame 0, [LOOP END] 15 frame 2 (3 x 100 ms). The engine plays the
        //   section 16 times (see AnimaAttack10Seconds), so the frames of attack_11_1 start at f3 4800, f5 5100, f6 7100, f7 9600 ms and
        //   the action lasts 9750 ms -- which resolves the old puzzle of "frame 6 = 2600 ms destroys everything before the cubes fly":
        //   f3  7890 ms  the casting loop ends (the cubes fly at 3090 + 540 + 4500).
        //   f6 10190 ms  the grab is released; clones, cubes, safe cubes and shields are destroyed (was 9400 ms, read off footage).
        //   f7 12690 ms  the mid timer is re-armed (was 8190 ms); the action ends at 12840 ms (was 10600).
        // Not from data:
        //   * the push is 1000 px/s falling to 0 over 500 ms (250 px); the flying cube hits within 75 px of its moving position;
        //   * the antiboom explosion uses attack_11 antimatter.atk (bonus 150): antiboom.obj names no attack info of its own.
        public const float AnimaA11CentreX = 784f; // mapCenterX(): map 100012613 is 1568 px wide (c:centermapX 760 is the script's own constant)
        float BeginAnimaAttack11()
        {
            var alive = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom).OrderBy(p => p.Id).ToArray();

            if (alive.Length == 0)
            {
                return 0;
            }

            var held = alive[(int)(NextRandom() % (uint)alive.Length)];
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaA11Act1;
            Boss.PatternName = "인공신 아니마 · 봉인 (보라색 선에 방어막·가드로, 바닥 큐브 피하기)";
            var clock = Circle(new Vector2(100, 100), 0, AnimaA11Seconds, .02f, .02f, 0, AnimaA11Clock);
            clock.TargetId = held.Id;
            AddEnemy(clock, 0, ref end);
            Emit("AnimaAttack11", Boss.Position, 0, held.Id);
            return AnimaA11Seconds;
        }

        // Safe cube of the held one (which 0) or a clone (1 / 2), from 'from' (map px), 'toCentre' = +1 when the centre lies to the right.
        void AddAnimaA11Safe(Vector2 from, int which, int toCentre, float angle, AttackZone clock)
        {
            float x = from.x + toCentre * 200f * (float)Math.Cos(angle * Math.PI / 180),
                y = from.y + 200f * (float)Math.Sin(angle * Math.PI / 180 * .3);
            var z = Circle(AnimaLowMap(x, y), 0, .54f, AnimaA11Release, .02f, 0, AnimaA11Safe);
            z.Offset = AnimaLowMap(from.x, from.y) - z.Center;
            z.SourceAction = which;
            z.TargetId = -1;
            float end = 0;
            AddEnemy(z, 0, ref end);
            z.RoomId = clock.RoomId;
        }

        // Eight antiboom cubes of summon_pos 'pos' (0 = clone 1, 1 = held, 2 = clone 2) jumping toward the centre.
        void AddAnimaA11Bombs(Vector2 from, int pos, int toCentre, AttackZone clock)
        {
            int[] lo =
            {
                -150,
                -100,
                50
            }, hi = { -50, 100, 150 }; // y ranges by summon_pos (map y grows downward; the right-hand side mirrors them)
            for (int i = 0; i < 8; i++)
            {
                float dx = 200f + NextRandom() % 301, y0 = lo[pos], y1 = hi[pos];

                if (toCentre < 0)
                {
                    float t = y0;
                    y0 = -y1;
                    y1 = -t;
                }

                float dy = y0 + NextRandom() % (uint)(y1 - y0 + 1);
                var at = new Vector2(from.x + toCentre * dx, from.y + dy);
                var z = Circle(AnimaLowMap(at.x, at.y), 120f / AnimaLowPxX, .96f + 1.5f, .1f, 1.1f, Bonus(150), AnimaA11Bomb);
                z.Offset = AnimaLowMap(from.x, from.y) - z.Center;
                z.SourceAction = pos * 8 + i;
                float end = 0;
                AddEnemy(z, 0, ref end);
                z.RoomId = clock.RoomId;
            }
        }

        public Vector2 AnimaA11HeldPx(AttackZone clock) => new Vector2(clock.HalfSize.x, clock.HalfSize.y);

        void UpdateAnimaAttack11()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaA11Clock && z.Age < z.Telegraph).ToArray())
            {
                float age = clock.Age, prev = age - FixedStep, end = 0;
                var held = Players.Find(p => p.Id == clock.TargetId);
                var boss = AnimaLowPx(Boss.Position);

                // f11: grab and push
                if (prev < AnimaA11Hold && age >= AnimaA11Hold && held != null)
                {
                    var hp = AnimaLowPx(held.Position);
                    float dest = hp.x <= 760f ? 1400f : 100f;
                    clock.HalfSize = new Vector2(dest, 390f);
                    clock.Offset = new Vector2(hp.x, hp.y);
                    clock.Facing = dest < 760f ? 1 : -1; // Facing: toward the centre
                    Emit("AnimaA11Grab", held.Position, 0, held.Id);
                }

                bool holding = age >= AnimaA11Hold && age < AnimaA11Release && held != null && held.Hp > 0;

                if (holding)
                {
                    var from = clock.Offset;
                    var to = AnimaA11HeldPx(clock);
                    float k = Mathf.Clamp((age - AnimaA11Hold) / AnimaA11HoldMove, 0, 1);
                    k = 1 - (1 - k) * (1 - k);
                    held.Position = AnimaLowMap(from.x + (to.x - from.x) * k, from.y + (to.y - from.y) * k);
                    held.StunTime = Mathf.Max(held.StunTime, .1f);
                    held.DashTime = held.LungeTime = 0;
                    held.JumpHeight = held.JumpVelocity = 0;
                }

                if (age >= AnimaA11Hold && age < AnimaA11Hold + .5f)
                {
                    foreach (var p in Players.Where(p => p != held && p.Hp > 0 && !p.Departed && p.RoomId == clock.RoomId))
                    {
                        var q = AnimaLowPx(p.Position);
                        float dir = q.x >= boss.x ? 1 : -1, v = 1000f * (1 - (age - AnimaA11Hold) / .5f);
                        p.Position = AnimaRoomClamp(AnimaLowMap(q.x + dir * v * FixedStep, q.y));
                        p.StunTime = Mathf.Max(p.StunTime, .1f);
                    }
                }

                var hpx = AnimaA11HeldPx(clock);
                int toCentre = clock.Facing;
                // the held one has arrived: his safe cube, red circle (drawn from the clock), clones and antiboom cubes
                float arrive = AnimaA11Hold + AnimaA11HoldMove;

                if (prev < arrive && age >= arrive && held != null)
                {
                    AddAnimaA11Safe(hpx, 0, toCentre, 0, clock);
                    AddAnimaA11Bombs(hpx, 1, toCentre, clock);

                    for (int c = 1; c <= 2; c++)
                    {
                        float ang = c == 1 ? 60f : -60f;
                        var dest = new Vector2(
                            hpx.x + toCentre * 100f,
                            hpx.y + 200f * (float)Math.Sin(ang * Math.PI / 180) * (toCentre > 0 ? 1 : -1));
                        var z = Circle(AnimaLowMap(dest.x, dest.y), 0, .5f, AnimaA11Release - arrive, .02f, 0, AnimaA11Clone);
                        z.Offset = AnimaLowMap(hpx.x, hpx.y) - z.Center;
                        z.SourceAction = c;
                        z.TargetId = held.Id;
                        AddEnemy(z, 0, ref end);
                        z.RoomId = clock.RoomId;
                    }
                }

                float cloneIn = arrive + .5f;

                if (prev < cloneIn && age >= cloneIn)
                {
                    foreach (var c in Zones.Where(z => z.Tag == AnimaA11Clone && z.RoomId == clock.RoomId && z.TargetId == clock.TargetId)
                        .ToArray())
                    {
                        var cp = AnimaLowPx(c.Center);
                        float bas = cp.y > 390f ? -50f : 50f, ang = bas + ((int)(NextRandom() % 41) - 20);
                        AddAnimaA11Safe(cp, c.SourceAction, toCentre, ang, clock);
                        AddAnimaA11Bombs(cp, c.SourceAction == 1 ? 0 : 2, toCentre, clock);
                    }
                }

                // f14-f20: Anima to the far side
                if (age >= 2.22f && prev < 2.82f)
                {
                    float tx = toCentre > 0
                        ? AnimaA11CentreX + 600f
                        : AnimaA11CentreX - 600f; // held on the left (toCentre +1) -> Anima on the right
                    float left = Mathf.Max(FixedStep, 2.82f - Mathf.Max(prev, 2.22f)), step = Mathf.Clamp(FixedStep / left, 0, 1);
                    Boss.Position = AnimaLowMap(boss.x + (tx - boss.x) * step, boss.y + (390f - boss.y) * step);
                }

                // attack_11_1
                if (prev < AnimaA11Act1 && age >= AnimaA11Act1)
                {
                    Boss.ActionSequence++;
                    Boss.ActionElapsed = 0;
                    Boss.ActionDuration = 5.25f;
                    Emit("AnimaAttack11", Boss.Position, 1, clock.TargetId);
                    boss = AnimaLowPx(Boss.Position);
                    float face = -toCentre; // Anima faces the held one
                    var big = Circle(
                        AnimaLowMap(boss.x + face * 200f, boss.y),
                        400f / AnimaLowPxX,
                        AnimaA11Warn,
                        .1f,
                        1.1f,
                        Bonus(150),
                        AnimaA11Big);
                    AddEnemy(big, 0, ref end);
                    big.RoomId = clock.RoomId;

                    for (int n = 1; n <= 8; n++)
                    {
                        float dist = 50f + 100f * n, ang = n % 2 == 1 ? 110f + NextRandom() % 21 : 50f + NextRandom() % 21;
                        var wall = AnimaSlashRules.Create(AnimaLowMap(boss.x + face * dist, boss.y), 16, face > 0 ? ang : 180f - ang, 1.5f);
                        AddEnemy(wall, .1f * (n - 1), ref end);
                        wall.RoomId = clock.RoomId;
                    }

                    for (int count = 0; count < 3; count++)
                    {
                        var start = new Vector2(boss.x + face * 50f, boss.y);
                        Vector2 target;

                        if (count == 0)
                        {
                            target = hpx;
                        }
                        else
                        {
                            var cz = Zones.FirstOrDefault(z => z.Tag == AnimaA11Clone
                                && z.SourceAction == count
                                && z.TargetId == clock.TargetId);
                            target = cz != null ? AnimaLowPx(cz.Center) : hpx;
                        }

                        float dx = target.x - start.x, dy = target.y - start.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                        var line = Box(
                            AnimaLowMap(start.x, start.y),
                            new Vector2(Math.Max(1f, len) / AnimaLowPxX, 25f / AnimaLowPxY),
                            AnimaA11Warn,
                            AnimaA11Fly,
                            .2f,
                            Bonus(150),
                            AnimaA11Line);
                        line.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                        line.SourceAction = count;
                        line.GuardCue = 2;
                        AddEnemy(line, .3f * count + AnimaA11Rise, ref end);
                        line.RoomId = clock.RoomId;
                    }
                }

                // release: the grab ends, clones / safe cubes / shields go
                if (prev < AnimaA11Release && age >= AnimaA11Release)
                {
                    foreach (var z in Zones.Where(z => (z.Tag == AnimaA11Clone || z.Tag == AnimaA11Safe) && z.RoomId == clock.RoomId)
                        .ToArray())
                    {
                        RemoveZone(z);
                    }

                    if (held != null)
                    {
                        Emit("AnimaA11Release", held.Position, 0, held.Id);
                    }
                }
            }

            // safe cubes: pick-up within 50 px (floor ellipse), then the shield follows its owner
            foreach (var safe in Zones.Where(z => z.Tag == AnimaA11Safe).ToArray())
            {
                if (safe.TargetId >= 0)
                {
                    var o = Players.Find(p => p.Id == safe.TargetId);

                    if (o != null && o.Hp > 0)
                    {
                        safe.Center = o.Position;
                    }

                    continue;
                }

                if (safe.Age < .54f)
                {
                    continue;
                }

                var heldIds = Zones.Where(z => z.Tag == AnimaA11Clock).Select(z => z.TargetId).ToArray();
                var taker = Players.Where(p => p.Hp > 0
                    && !p.Departed
                    && p.RoomId == safe.RoomId
                    && !heldIds.Contains(p.Id)
                    && !Zones.Any(z => z.Tag == AnimaA11Safe && z.TargetId == p.Id)
                    && AnimaFloorDistance(p.Position, safe.Center) <= 50f)
                 .OrderBy(p => AnimaFloorDistance(p.Position, safe.Center)).ThenBy(p => p.Id).FirstOrDefault();

                if (taker != null)
                {
                    safe.TargetId = taker.Id;
                    safe.Center = taker.Position;
                    Emit("AnimaA11Shield", taker.Position, safe.SourceAction, taker.Id);
                }
            }

            // flying anti cubes: a shield within 100 px stops one; one that arrives makes the waves
            foreach (var line in Zones.Where(z => z.Tag == AnimaA11Line && (z.SourceAction & 8) == 0 && z.Age >= z.Telegraph).ToArray())
            {
                var cube = AnimaA11CubeAt(line);
                var shield = Zones.FirstOrDefault(z => z.Tag == AnimaA11Safe
                    && z.TargetId >= 0
                    && z.RoomId == line.RoomId
                    && AnimaFloorDistance(z.Center, cube) <= 100f);

                if (shield != null)
                {
                    AnimaA11Stop(line, "AnimaA11Block");
                    continue;
                }

                if (line.Age + FixedStep >= line.Telegraph + line.ActiveTime)
                {
                    line.SourceAction |= 8;
                    float end = 0;
                    var at = AnimaLowPx(cube);
                    var ring = new AttackZone
                    {
                        Center = AnimaLowMap(at.x, at.y),
                        Radius = 225f / AnimaLowPxX,
                        InnerRadius = 50f / AnimaLowPxX,
                        Shape = ZoneShape.Donut,
                        Telegraph = 0,
                        ActiveTime = 1f, // [CHECK TIME] 100 ms checks 1..9; trigger 3 [CHECK TIME] 1000 destroys it
                        Recovery = .1f,
                        Damage = Bonus(150),
                        TargetMaxZPx = AnimaRingZposPx, // spread_circle circle_warning.act [ZPOS] [<=] 150 (RaidSimulation.JumpZ.cs)
                        Tag = AnimaBcRing
                    };
                    ring.HalfSize = new Vector2(50f / AnimaLowPxX, 175f / AnimaLowPxX);
                    ring.SourceAction = AnimaRingNoWarning;
                    AddEnemy(ring, 0, ref end);
                    ring.RoomId = line.RoomId;
                    Emit("AnimaA11Burst", cube, line.SourceAction & 7, -1);
                }
            }
        }

        // The flying cube's place on its line (start + progress x length).
        public static Vector2 AnimaA11CubeAt(AttackZone line)
        {
            float k = Mathf.Clamp((line.Age - line.Telegraph) / Math.Max(.001f, line.ActiveTime), 0, 1);
            double r = line.RotationDegrees * Math.PI / 180;
            float len = line.HalfSize.x * AnimaLowPxX * k;
            var s = AnimaLowPx(line.Center);
            return AnimaLowMap(s.x + len * (float)Math.Cos(r), s.y + len * (float)Math.Sin(r));
        }

        // A stopped cube (shield or parry): its flight ends where it is, no waves.
        void AnimaA11Stop(AttackZone line, string kind)
        {
            if ((line.SourceAction & 8) != 0)
            {
                return;
            }

            line.SourceAction |= 8 | 16;
            line.ActiveTime = Math.Max(0, line.Age - line.Telegraph);
            Emit(kind, AnimaA11CubeAt(line), line.SourceAction & 7, -1);
        }

        public void AnimaA11Parried(AttackZone line)
        {
            AnimaA11Stop(line, "AnimaA11Parry");
        }

        // [DISTANCE] on the floor: map px with the 0.29 floor depth (as for the circles and rings).
        static float AnimaFloorDistance(Vector2 a, Vector2 b)
        {
            float dx = (a.x - b.x) * AnimaLowPxX, dy = (a.y - b.y) * AnimaLowPxY / .29f;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v125: ATTACK 20 = action/1phase/attack_10/attack_10_0.act (Attack_10_0.ani, 14 frames, 3300 ms) + attack_10 anti.obj
        // (109122215). Dumps: anima-low-attacks-dump.txt, anima-attack1-objects-dump.txt (attack_10 part). From the start:
        //   f6    900 ms  three row cubes (bigcubeland managers, ARG position 0 / 1 / 0: the MIDDLE row is the violet one), and
        //                 every o:att_10_interval = 100 ms, eight times (count 1..8): one cube at (Anima x + 100 count, map y 700)
        //                 with o:angle 150 and one at (Anima x - 100 count, map y 700) with o:angle 30.
        //   a cube: rises 55 px for 9 frames x 60 ms = 540 ms, then BOX warning 1800 x 50 along its angle for
        //           o:warning_time = 2000 ms (+200), then flies 1800 px along it in 500 ms (antimatter.atk bonus 150).
        //           The offset is 1800 cos(angle), -1800 sin(angle): angle 150 runs up-left, angle 30 up-right.
        //   The first cubes fire at 3540 + 100 count ms.
        //   v171 [CHECK TIME] 4000: the second volley -- [CHECK TIME EX] o:att_10_interval [REPEAT] 10, o:att_10_count runs on (9..18):
        //           per step two pairs, at x = TARGET -200 + 100 count (map y 200, angle -150 / map y 700, angle 150) and at
        //           x = TARGET 200 - 100 count (map y 200, angle -30 / map y 700, angle 30). The same cube object (109122215).
        //   The action ends at 7800 ms (see AnimaAttack10Seconds); the last cubes fire at 4000 + 1000 + 540 + 2000 = 7540 ms.
        // Simplified: the flying cube hits its whole line while it flies.
        float BeginAnimaAttack10()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaAttack10Seconds;
            Boss.PatternName = "인공신 아니마 · 교차 큐브 사격 (붉은 선 회피, 보라색 큐브는 가드)";
            var target = ClosestAlivePlayer();
            int dir = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            var boss = AnimaLowPx(Boss.Position);
            AddAnimaRowCubes(dir, .9f, ref end, 1);

            for (int count = 1; count <= 8; count++)
            {
                for (int side = 0; side < 2; side++)
                {
                    float x = boss.x + (side == 0 ? 100f : -100f) * count, angle = side == 0 ? 150f : 30f;
                    var z = Box(
                        AnimaLowMap(x, 700f),
                        new Vector2(1800f / AnimaLowPxX, 25f / AnimaLowPxY),
                        2f,
                        .5f,
                        .2f,
                        Bonus(150),
                        AnimaA10Line);
                    z.RotationDegrees = -angle;
                    z.SourceAction = count * 2 + side;
                    AddEnemy(z, .9f + .1f * count + .54f, ref end); // map y grows downward: -angle
                }
            }

            for (int step = 1; step <= 10; step++)
            {
                int count = 8 + step;
                float at = AnimaAttack10Second + .1f * step + .54f; // v171 second volley
                for (int k = 0; k < 4; k++)
                {
                    float x = k < 2
                        ? boss.x - 200f + 100f * count
                        : boss.x + 200f - 100f * count,
                        y = (k & 1) == 0 ? 200f : 700f,
                        angle = k == 0 ? -150f : k == 1 ? 150f : k == 2 ? -30f : 30f;
                    var z = Box(
                        AnimaLowMap(x, y),
                        new Vector2(1800f / AnimaLowPxX, 25f / AnimaLowPxY),
                        2f,
                        .5f,
                        .2f,
                        Bonus(150),
                        AnimaA10Line);
                    z.RotationDegrees = -angle;
                    z.SourceAction = count * 4 + k + 64;
                    AddEnemy(z, at, ref end);
                }
            }

            var clock = Circle(new Vector2(100, 100), 0, AnimaAttack10Seconds, .02f, .02f, 0, AnimaA10Clock);
            clock.Facing = dir;
            AddEnemy(clock, 0, ref end); // the body animation's clock (client)
            Emit("AnimaAttack10", Boss.Position, dir, -1);
            return AnimaAttack10Seconds;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v124: ATTACK 3 = action/1phase/attack_1/big_cube_1.act -> big_cube_2.act -> big_cube_3.act
        // (Big_Cube_1 / 2 / 3.ani: 2600 + 4430 + 5670 = 12700 ms). Dumps: anima-attack1-dump.txt, anima-attack1-objects-dump.txt,
        // anima-attack4-nested-dump.txt (bigcubeland, antimatter_bottom). Times from the start, map px:
        //   act 1  f6    900 ms  three row cubes (the same bigcubeland managers as Width_laser).
        //          f9   1350 ms  Anima teleports to the map centre (760, 390).
        //   act 2  f0   2600 ms  the big cube (small_cube 109122195) hangs 400 px above her: CIRCLE warning SIZE 1000 for
        //                        2500 ms; it drops in the last 300 ms.
        //               5100 ms  impact: [DISTANCE] <= 500 (cube.atk bonus 200). Eight cubes (attack_1 boom 109122192) leave
        //                        at 0 / 45 / ... / 315 degrees: two hops of 450 px (y x 0.3), 1000 ms each, CIRCLE 300 at the
        //                        landing; a landing explodes ([DISTANCE] <= 150, bonus 150) and leaves a floor cube.
        //                        spread_circle (109122197, ARG 1500 0 100 250 3000 1000): RING warning 3000 / 1000 for 1500 ms,
        //               6600 ms  then eight waves 100 ms apart: outer radius 625, 750 ... 1500 px, 250 px deep, never inside
        //                        500 px; each 100 ms check hits a player in the band 3 times, again on later checks (AnimaRingCheck), bonus 150.
        //   act 3  f14  8270 ms  every floor cube rises and returns to Anima: BOX warning from the cube to her, 40 px wide
        //                        (50 x 0.8), Asrahan_Black for 600 ms (+200) -- or VIOLET for 1000 ms on the one cube that can
        //                        be parried (o:parring_type == 1 on one of the eight directions, o:parring_on == 1 on one of
        //                        its two hops) -- and at 1000 ms it flies to her in 350 ms (bonus 150).
        //          f27  9550 ms  spread_circle again (ARG ... 3000 450): RING 3000 / 450 for 1500 ms,
        //              11050 ms  then the waves from 350 px outward, never inside 225 px.
        // Not from data / simplified here:
        //   * the ring is one zone whose band moves outward; its checks make targeted hit zones (AnimaRingCheck);
        //   * the returning cube hits its whole line while it flies;
        //   * Asrahan_Black is not among the imported warning colours: the client draws those boxes without the fill gauge.
        float BeginAnimaBigCube()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaBigCubeSeconds;
            Boss.PatternName = "인공신 아니마 · 대형 큐브 낙하 (원 밖으로, 이어지는 파동은 안쪽으로)";
            var target = ClosestAlivePlayer();
            int dir = target != null && target.Position.x < Boss.Position.x ? -1 : 1;
            var clock = Circle(new Vector2(100, 100), 0, AnimaBigCubeSeconds, .02f, .02f, 0, AnimaBcClock);
            clock.Facing = dir;
            AddEnemy(clock, 0, ref end);
            AddAnimaRowCubes(dir, .9f, ref end);
            var centre = AnimaLowMap(760f, 390f);
            var drop = Circle(centre, 500f / AnimaLowPxX, 2.5f, .1f, 1.1f, Bonus(200), AnimaBcDrop);
            AddEnemy(drop, 2.6f, ref end);

            // rings: Radius / InnerRadius are the warning's shape until the waves start; HalfSize.x keeps the inner limit
            foreach (var ring in new[] { new[] { 5.1f, 500f }, new[] { 9.55f, 225f } })
            {
                var z = new AttackZone
                {
                    Center = centre,
                    Radius = 1500f / AnimaLowPxX,
                    InnerRadius = ring[1] / AnimaLowPxX,
                    Shape = ZoneShape.Donut,
                    Telegraph = 1.5f,
                    ActiveTime = 1f, // [CHECK TIME] 100 ms checks 1..9; trigger 3 [CHECK TIME] 1000 destroys it
                    Recovery = .1f,
                    Damage = Bonus(150),
                    TargetMaxZPx = AnimaRingZposPx, // spread_circle circle_warning.act [ZPOS] [<=] 150 (RaidSimulation.JumpZ.cs)
                    Tag = AnimaBcRing
                };
                z.HalfSize = new Vector2(ring[1] / AnimaLowPxX, 0);
                z.SourceAction = AnimaRingNoWarning;
                AddEnemy(z, ring[0], ref end);
            }

            // eight directions, two hops; exactly one of the sixteen floor cubes returns as a violet (parry) cube
            int parryDir = (int)(NextRandom() % 8), parryHop = (int)(NextRandom() % 2);

            for (int d = 0; d < 8; d++)
            {
                double a = d * 45 * Math.PI / 180;

                for (int hop = 1; hop <= 2; hop++)
                {
                    var at = new Vector2(760f + 450f * hop * (float)Math.Cos(a), 390f + 450f * hop * (float)Math.Sin(a) * .3f);
                    var from = new Vector2(
                        760f + 450f * (hop - 1) * (float)Math.Cos(a),
                        390f + 450f * (hop - 1) * (float)Math.Sin(a) * .3f);
                    var z = Circle(AnimaLowMap(at.x, at.y), 150f / AnimaLowPxX, 1f, .1f, 1.1f, Bonus(150), AnimaWlHop);
                    z.Offset = AnimaLowMap(from.x, from.y) - z.Center;
                    z.SourceAction = 100 + d * 2 + hop - 1;
                    AddEnemy(z, 5.1f + 1f * (hop - 1), ref end);
                    // the return at 8270 ms: a line from the floor cube to Anima (map centre)
                    float dx = 760f - at.x, dy = 390f - at.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                    bool parry = d == parryDir && hop - 1 == parryHop;
                    var r = Box(
                        AnimaLowMap(at.x, at.y),
                        new Vector2(len / AnimaLowPxX, 20f / AnimaLowPxY),
                        1f,
                        .35f,
                        .2f,
                        Bonus(150),
                        parry ? AnimaBcReturnParry : AnimaBcReturn);
                    r.RotationDegrees = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
                    r.SourceAction = d * 2 + hop - 1;

                    if (parry)
                    {
                        r.GuardCue = 2;
                    }

                    AddEnemy(r, 8.27f, ref end);
                }
            }

            Emit("AnimaBigCube", Boss.Position, dir, -1);
            return Mathf.Max(end, AnimaBigCubeSeconds);
        }

        void UpdateAnimaBigCube()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaBcClock && z.Age < z.Telegraph))
            {
                float prev = clock.Age - FixedStep;

                if (prev < 1.35f && clock.Age >= 1.35f)
                {
                    Boss.Position = AnimaLowMap(760f, 390f);
                    Emit("AnimaTeleport", Boss.Position, 0, -1);
                } // Big_Cube_1 f9 TELEPORT
            }

            // 2026-12-10: also on the tick before the warning ends -- the band must be wave 0 when the ring turns active; it used to keep
            //  its warning radius (outer 1500) for that first active tick, so every point from 500 to 1500 px was hit at once
            // 2026-12-10 (original hit rule, AnimaRingChecksNow): the band is the one of the age this tick's hit test sees (UpdateZones
            //  advances Age after this), so a [CHECK TIME] check k sees Current_Size after k + 1 size updates, as in the source pass order
            //  (trigger 2 [CHECK TIME EX] >= interval runs before trigger 4 [CHECK TIME] > interval).
            foreach (var ring in _lowSpecial.Where(z => z.Tag == AnimaBcRing && z.Age + FixedStep >= z.Telegraph - 1e-4f))
            {
                float e = ring.Age + FixedStep * ring.PlaybackRate - ring.Telegraph;
                int wave = Math.Max(0, Math.Min(7, Math.Max(AnimaRingChecks(e), (int)((e + 1e-3f) / AnimaRingCheckSeconds))));
                float min = ring.HalfSize.x * AnimaLowPxX,
                    step = ring.HalfSize.y > 0
                    ? ring.HalfSize.y * AnimaLowPxX
                    : 125f,
                    outer = min + step * (wave + 1);
                ring.Radius = Math.Min(step > 125f ? 1750f : 1500f, outer) / AnimaLowPxX;
                ring.InnerRadius = Math.Max(min, outer - 2 * step) / AnimaLowPxX;

                if (e < ring.ActiveTime && AnimaRingChecks(e) > AnimaRingChecks(e - FixedStep * ring.PlaybackRate))
                {
                    AnimaRingCheck(ring);
                }
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // v123: ATTACK 17 = action/1phase/attack_7/front_throw_1.act (Front_Throw_0.ani, 62 frames, 7320 ms).
        // Dumps: Research/nabel-ai-20261111/anima-low-attacks-dump.txt, anima-attack7-objects-dump.txt. Times from the start:
        //   f0-5  0..720 ms   Anima moves to the far side of the map centre (x = 760 + 400 when she stood left of it, else
        //                     760 - 400; y = centermapY) and at f6 turns round (SET DIRECTION REVERSE).
        //   f6     720 ms     BOX warning 1300 x 400 in front of her for frames 6-44 = 4050 ms (+500), Clositer_Red.
        //   f9     960 ms     every 150 ms, for party seats 0..3: a following double circle (attack_13 antimatter 109128871,
        //                     ARG 4000 3000 2000): CIRCLE 600 + 400 on the player for delay 3000 ms, following for 2000 ms; then
        //                     a cube falls for 500 ms and explodes ([DISTANCE] <= 300, attack_13 antimatter.atk bonus 100) and
        //                     leaves a floor for 4000 ms that hits every 600 ms inside 300 px.
        //   f14   1660 ms     thirty cubes (attack_7 antimatter 109122207) appear 150-250 px behind her and rise 250 px.
        //   f44   4620 ms     every 300 ms six cubes start throwing: a ball (antiball 109122208) every 400 ms, landing 600 ms
        //                     later at 400 + (0..100 | 200..600 | 601..900) px in front of the cube, y +-150 / +-50 / +-20
        //                     (by the cube's number: 0-9 / 10-19 / 20-29); the landing explodes: [DISTANCE] <= 150, bonus 150.
        //   f46   4920 ms     every 200 ms: explosions are drawn over the warned box and every enemy BEHIND her is hit
        //                     ([CHECKUP] [IS BACKPOS]).
        //   f60   7020 ms     the cubes are destroyed; the action ends at 7320 ms.
        // Not from data / simplified here:
        //   * which six cubes throw each time is random in the source; here each ball draws its range group at random;
        //   * the hit behind her uses the cube attack info (bonus 150) -- the action's own ATTACK07 entry was not found --
        //     and reaches from her position to the map edge over the whole depth;
        //   * the BOX warning is taken as starting at her position and running forward.
        float BeginAnimaFrontThrow()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = AnimaFrontThrowSeconds;
            Boss.PatternName = "인공신 아니마 · 큐브 투척 (붉은 영역과 등 뒤 회피)";
            var boss = AnimaLowPx(Boss.Position);
            bool left = boss.x <= 760f;
            float destX = left ? 760f + 400f : 760f - 400f;
            int dir = left ? -1 : 1; // facing after the turn
            var clock = Circle(new Vector2(100, 100), 0, AnimaFrontThrowSeconds, .02f, .02f, 0, AnimaFtClock);
            clock.Offset = new Vector2(destX, 390f);
            clock.Facing = dir;
            AddEnemy(clock, 0, ref end);
            // the warning box (no damage of its own: the balls and the back hit do the damage)
            var warn = Box(
                AnimaLowMap(destX + dir * 650f, 390f),
                new Vector2(650f / AnimaLowPxX, 200f / AnimaLowPxY),
                4.05f,
                .02f,
                .5f,
                0,
                AnimaFtWarn);
            warn.Facing = dir;
            AddEnemy(warn, .72f, ref end);
            // the following circles: one per living player, 150 ms apart
            var ftRank = new int[InterfereRules.MaxParties];

            foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom).OrderBy(p => p.Id))
            {
                int n = ftRank[Math.Max(
                    0,
                    PartyOf(p))]++; // 2026-12-06 the drop order runs per party (user decision 1); one party = the old running count
                var d = Circle(p.Position, 300f / AnimaLowPxX, 3.5f, .1f, 1.1f, Bonus(100), AnimaFtDrop);
                d.TargetId = p.Id;
                AddEnemy(d, .96f + .15f * n, ref end);
            }

            Emit("AnimaFrontThrow", Boss.Position, dir, -1);
            return Mathf.Max(end, AnimaFrontThrowSeconds);
        }

        void UpdateAnimaFrontThrow()
        {
            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaFtClock && z.Age < z.Telegraph).ToArray())
            {
                float age = clock.Age, prev = age - FixedStep;
                int dir = clock.Facing;
                var dest = clock.Offset;

                if (prev < .72f)
                { // frames 0-5: move to the destination (the last step lands on it)
                    var from = AnimaLowPx(Boss.Position);
                    float left = Mathf.Max(FixedStep, .72f - prev);
                    float k = Mathf.Clamp(FixedStep / left, 0, 1);
                    Boss.Position = AnimaLowMap(from.x + (dest.x - from.x) * k, from.y + (dest.y - from.y) * k);
                }

                var me = AnimaLowPx(Boss.Position);
                float end = 0;

                // balls: six per throw, throws at 4620 + 300 k (k = 0..4, then every cube is throwing), each cube again every 400 ms until 7020
                for (int k = 0; k < 5; k++)
                {
                    for (int m = 0; m < 10; m++)
                    {
                        float t = 4.62f + .3f * k + .4f * m;

                        if (t >= 7.02f || !(prev < t && t <= age))
                        {
                            continue;
                        }

                        for (int b = 0; b < 6; b++)
                        {
                            int group = (int)(NextRandom() % 3);
                            float cubeX = me.x - dir * (150f + NextRandom() % 101),
                                cubeY = me.y + ((int)(NextRandom() % 21) - 10) * (1 + group * 10);
                            float fx = group == 0 ? NextRandom() % 101 : group == 1 ? 200f + NextRandom() % 401 : 601f + NextRandom() % 300;
                            int spread = group == 0 ? 150 : group == 1 ? 50 : 20;
                            float lx = cubeX + dir * (400f + fx), ly = cubeY + (int)(NextRandom() % (uint)(2 * spread + 1)) - spread;
                            var z = Circle(AnimaLowMap(lx, ly), 150f / AnimaLowPxX, .6f, .1f, 1.1f, Bonus(150), AnimaFtBall);
                            z.Offset = AnimaLowMap(cubeX, cubeY) - z.Center;
                            z.Facing = dir;
                            AddEnemy(z, 0, ref end);
                            z.RoomId = clock.RoomId;
                        }
                    }
                }

                // the hit behind her: every 200 ms from 4920 ms to the end
                for (int h = 0; h < 13; h++)
                {
                    float t = 4.92f + .2f * h;

                    if (t >= AnimaFrontThrowSeconds || !(prev < t && t <= age))
                    {
                        continue;
                    }

                    float edge = dir == 1 ? 10f : 1520f, mid = (me.x + edge) * .5f, half = Math.Abs(me.x - edge) * .5f;
                    var z = Box(
                        AnimaLowMap(mid, 390f),
                        new Vector2(half / AnimaLowPxX, 300f / AnimaLowPxY),
                        0,
                        .05f,
                        .02f,
                        Bonus(150),
                        AnimaFtBack);
                    z.Facing = dir;
                    AddEnemy(z, 0, ref end);
                    z.RoomId = clock.RoomId;
                }
            }

            // following circles: on the player for 2000 ms; when the cube has landed (3500 ms) the floor is laid for 4000 ms
            foreach (var d in _lowSpecial.Where(z => z.Tag == AnimaFtDrop).ToArray())
            {
                if (d.Age >= 0 && d.Age < 2f)
                {
                    var p = Players.Find(q => q.Id == d.TargetId);

                    if (p != null && p.Hp > 0 && p.RoomId == d.RoomId)
                    {
                        d.Center = p.Position;
                    }
                }

                if (d.SourceAction == 0 && d.Age >= d.Telegraph)
                {
                    d.SourceAction = 1;
                    float end = 0;

                    for (int k = 1; k < 7; k++)
                    {
                        var f = Circle(d.Center, 300f / AnimaLowPxX, .6f * k, .05f, k == 6 ? .4f : .02f, Bonus(100), AnimaFtPoison);
                        f.SourceAction = k;
                        AddEnemy(f, 0, ref end);
                        f.RoomId = d.RoomId;
                    }
                }
            }
        }
        // 2026-12-10 original ring hit rule (user: "원본 고리 판정 규칙을 찾아 맞춰라", Research/ANIMA-RING-JUMP-20261210.md section 8).
        //  spread_circle circle_warning.act (1phase/attack_2 and 2phase/cubeboom): trigger 4 is `[ENABLE] OFF [CHECK TIME] o:Speed_Interval
        //  confirmed): the base is the first evaluation after [SET TRIGGER ENABLE] ON (the tick the ring turns active), it fires when the
        //  elapsed time is MORE than the interval and then base += interval -> the targets are tested once every Speed_Interval (100 ms in
        //  every Anima creator), not every tick. A point of the band (two size steps deep) is tested at two instants 100 ms apart, so a jump
        //  that is above 150 px at both instants clears it. The ring has no ATTACK BOX (DUMMY ANI / empty BASE ANI), so nothing else hits.
        public const float AnimaRingCheckSeconds = .1f;

        // number of [CHECK TIME] firings once e s have passed since the ring turned active (strictly more than k x interval; 1 ms tolerance
        //  keeps an exact tick boundary on the "not yet" side as the engine's integer-ms compare does)
        public static int AnimaRingChecks(float e) =>
            e <= 1e-3f ? 0 : (int)Math.Ceiling((e - 1e-3f) / AnimaRingCheckSeconds) - 1;

        // One [CHECK TIME] firing of trigger 4 (user 2026-12-10 "원작처럼"): every player that passes the CHECKUP now -- in the band
        //  (NenPlayerIntersects with the band of this tick), [ZPOS] [<=] 150, [IS DAMAGE ENABLE] 1 -- gets the three `[DO BEHAVIOR] CHECKUP
        //  OBJECT 4` = three `[APPEND HIT AT DAMAGER POS]` with the ring's attack info (1phase/attack_2/attackinfo/antimatter.atk [damage bonus
        //  new] 150 = ring.Damage). [IS LAST ATTACKSUCCESS] 0 filters nobody (ENGINE-Q7-HIT 5a), so later checks hit the same player again.
        //  The hits are the Anima phase-2 ring's way (A2ReliveRing / A2Hit): one short targeted zone per APPEND HIT through the ordinary hit
        //  path, so guard / parry / hit immunity / defence work as for every other boss hit. [IS DAMAGE ENABLE] is read as A2DamageEnable
        //  (not hit-immune, or able to guard) -- the engine's own rule for it is (미확인), as is the atk's [lift up] 200 (the sim's ordinary hit
        //  reaction is used).
        // 2026-12-10 user: all three APPEND HITs land. The ring skips only the project's .55 s after-hit immunity (PlayerState.HitImmunity);
        //  skill / dodge / parry invincibility that is longer still protects. Whether the original player has any after-hit immunity is (미확인).
        public static bool OnlyHitImmune(PlayerState p) => p.Invulnerable <= p.HitImmunity + 1e-4f;

        void AnimaRingCheck(AttackZone ring)
        {
            foreach (var p in Players)
            {
                if (p.RoomId != ring.RoomId
                    || p.Hp <= 0f
                    || ring.OnlyParty >= 0 && PartyOf(p) != ring.OnlyParty
                    || !(p.Invulnerable <= 0f || OnlyHitImmune(p) || NabelGuard.CanBlock(p.Guard, TickIndex, false))
                    || AboveZposLimit(ring, p)
                    || !NenPlayerIntersects(ring, p))
                {
                    continue;
                }

                for (int h = 0; h < 3; h++)
                {
                    float end = 0;
                    var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, ring.Damage, AnimaBcRingHit);
                    z.TargetId = p.Id;
                    z.SourceAction = ring.Id;
                    z.OnlyParty = ring.OnlyParty;
                    AddEnemy(z, 0, ref end);
                    z.RoomId = ring.RoomId;
                    Emit(AnimaBcRingHit, p.Position, ring.Id, p.Id);
                }
            }
        }

        // Every combat tick: when the clock passes 6630 ms the fifteen floor cubes take their aim and fire.
        AttackZone[] _lowSpecial = Array.Empty<AttackZone>();

        static bool AnimaLowIsSpecial(string t)
        {
            if (t == null || t.Length < 11 || t[5] != 'W' || t[6] != 'l')
            {
                return false;
            }

            char last = t[t.Length - 1];
            return last == 'k'
                ? t[t.Length - 5] == 'C'
                : last == 'g'
                    ? t == AnimaBcRing
                    : last == 'p' && t == AnimaFtDrop
                        || last == 'e' && (t == AnimaA11Safe || t == AnimaA11Line); // ...Clock | rings | drops | A11 safe / line
        }

        void UpdateAnimaLow()
        {
            if (!IsNabel || NabelStage != 0 || NabelBossPhase != 1)
            {
                return;
            }

            // 300 fps (the client re-simulates several ticks a frame): one pass picks the few zones that drive the attacks -- the
            // clocks, the wave rings and the following circles -- instead of one scan of every zone per attack.
            AttackZone[] found = null;
            int special = 0;

            for (int i = 0; i < Zones.Count; i++)
            {
                if (!AnimaLowIsSpecial(Zones[i].Tag))
                {
                    continue;
                }

                if (found == null)
                {
                    found = new AttackZone[8];
                }
                else if (special == found.Length)
                {
                    Array.Resize(ref found, special * 2);
                }

                found[special++] = Zones[i];
            }

            if (special == 0)
            {
                return;
            }

            if (special != found.Length)
            {
                Array.Resize(ref found, special);
            }

            _lowSpecial = found;
            UpdateAnimaFrontThrow();
            UpdateAnimaBigCube();
            UpdateAnimaCubeSpear();
            UpdateAnimaOutCorn();
            UpdateAnimaCubeLaser();
            UpdateAnimaDiagonalSpear();
            UpdateAnimaAttack9();
            UpdateAnimaAttack11();

            foreach (var clock in _lowSpecial.Where(z => z.Tag == AnimaWlClock && z.SourceAction == 0 && z.Age >= z.Telegraph).ToArray())
            {
                clock.SourceAction = 1;
                var cube = clock.Offset;
                int dir = clock.Facing;
                float end = 0;
                var alive = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == clock.RoomId).ToArray();

                if (alive.Length == 0)
                {
                    continue;
                }

                for (int line = 0; line < AnimaWlAngles.Length; line++)
                {
                    double a = AnimaWlAngles[line] * Math.PI / 180;

                    for (int hop = 1; hop <= 3; hop++)
                    {
                        var at = new Vector2(
                            cube.x + dir * 300f * hop * (float)Math.Cos(a),
                            cube.y + 300f * hop * (float)Math.Sin(a) * .3f);
                        PlayerState far = null;
                        float best = -1;

                        foreach (var p in alive)
                        {
                            var q = AnimaLowPx(p.Position);
                            float d = (q.x - at.x) * (q.x - at.x) + (q.y - at.y) * (q.y - at.y);

                            if (d > best || d == best && far != null && p.Id < far.Id)
                            {
                                best = d;
                                far = p;
                            }
                        }

                        var aim = AnimaLowPx(far.Position);
                        float deg = (float)(Math.Atan2(aim.y - at.y, aim.x - at.x) * 180 / Math.PI);
                        // origin = the floor cube; HalfSize.x = the full length (2000 px), HalfSize.y = half the width (20 px)
                        var z = Box(
                            AnimaLowMap(at.x, at.y),
                            new Vector2(2000f / AnimaLowPxX, 20f / AnimaLowPxY),
                            1.35f,
                            .3f,
                            .2f,
                            Bonus(150),
                            AnimaWlLine);
                        z.RotationDegrees = deg;
                        z.SourceAction = line * 3 + hop - 1;
                        z.TargetId = far.Id;
                        z.RoomId = clock.RoomId;
                        AddEnemy(z, 0, ref end);
                        z.RoomId = clock.RoomId;
                    }
                }

                Emit("AnimaWidthLaserAim", Boss.Position, 0, -1);
            }
        }
        public const float AnimaCubeBoxHalf = 28f; // [ATTACK BOX] x -28, width 56 (AnimaEnergeCube01_00.ani / AttackCube01_00.ani, every frame)
        public static bool AnimaLowMovingBox(string tag) => tag == AnimaWlLine
            || tag == AnimaA10Line
            || tag == AnimaClLine
            || tag == AnimaClLineParry
            || tag == AnimaA9Line;

        // [DISTANCE] / rect checks on the character position, in map px.
        static bool AnimaLowIntersects(AttackZone zone, Vector2 target)
        {
            if (zone.Tag == AnimaWlClock
                || zone.Tag == AnimaFtClock
                || zone.Tag == AnimaFtWarn
                || zone.Tag == AnimaBcClock
                || zone.Tag == AnimaCsClock
                || zone.Tag == AnimaOcClock
                || zone.Tag == AnimaClClock
                || zone.Tag == AnimaDsClock
                || zone.Tag == AnimaA9Clock
                || zone.Tag == AnimaA10Clock
                || zone.Tag == AnimaA11Clock
                || zone.Tag == AnimaA11Clone
                || zone.Tag == AnimaA11Safe)
            {
                return false;
            }

            if (zone.Tag == AnimaA11Line)
            {
                if ((zone.SourceAction & 16) != 0)
                {
                    return false;
                }

                var cube = AnimaA11CubeAt(zone);
                return AnimaFloorDistance(target, cube) <= 75f;
            }

            float dx = (target.x - zone.Center.x) * AnimaLowPxX, dy = -(target.y - zone.Center.y) * AnimaLowPxY; // map y grows downward
                                                                                                                 // v128: a floor circle / ring is the 0.29-deep source ellipse (the same floor depth as Nabel's dome and ring [DISTANCE] checks,
                                                                                                                 //  measured 3.42 : 1 on the source footage, RaidSimulation.cs Intersects); boxes and lines stay in map px.
            float dyF = dy / .29f;

            if (zone.Shape == ZoneShape.Circle)
            {
                return dx * dx + dyF * dyF <= zone.Radius * AnimaLowPxX * zone.Radius * AnimaLowPxX;
            }

            if (zone.Shape == ZoneShape.Donut)
            {
                float d2 = dx * dx + dyF * dyF, ro = zone.Radius * AnimaLowPxX, ri = zone.InnerRadius * AnimaLowPxX;
                return d2 <= ro * ro && d2 >= ri * ri;
            }

            if (zone.Tag == AnimaWlLine
                || zone.Tag == AnimaBcReturn
                || zone.Tag == AnimaBcReturnParry
                || zone.Tag == AnimaA10Line
                || zone.Tag == AnimaClLine
                || zone.Tag == AnimaClLineParry
                || zone.Tag == AnimaA9Line
                || zone.Tag == AnimaA9Return
                || zone.Tag == AnimaA9ReturnParry)
            {
                double r = zone.RotationDegrees * Math.PI / 180;
                float along = (float)(dx * Math.Cos(r) + dy * Math.Sin(r)), across = (float)(-dx * Math.Sin(r) + dy * Math.Cos(r));
                float len = zone.HalfSize.x * AnimaLowPxX;

                if (!(along >= 0 && along <= len && Math.Abs(across) <= zone.HalfSize.y * AnimaLowPxY))
                {
                    return false;
                }

                // v172 (user 2026-11-13: "비행 큐브 선의 공격 판정 시점"): the source cube is a moving attack box, not a line that strikes at once.
                //  Source: the flight actions' BASE ANI carries [ATTACK BOX] -28 y -26 56 d 52 on every frame and the action has no range check
                //  of its own (attack_2 custom_02, attack_10 anti_custom_00, attack_3 anti_custom_01 / _03, attack_9 anti_custom_01); the cube moves
                //  [INTERPOLATION MOVE TARGET] ... [MOVE TYPE] UNIFORM over [TIME] 300 / 500 / 500 ms or frames 20-28 (540 ms) = this zone's
                //  ActiveTime; [pass all], piercing 1000, [ON ATTACK SUCCESS] per target, [ATTACKRECT] RESET before a second pass.
                //  So a target is struck when the 56 px box reaches it: this tick's travel p0..p1 widened by the box's half length. The sweep over
                //  the tick is this server's own (60 Hz, no skipping); the returning cubes (REVERSE ACCEL + EASING SIN IN) keep the old rule --
                //  their position against time is not confirmed. Research/ANIMA-CUBE-HITBOX-20261113.md.
                if (zone.Age >= zone.Telegraph && zone.ActiveTime > 0 && AnimaLowMovingBox(zone.Tag))
                {
                    float t = zone.Age - zone.Telegraph, step = RaidSimulation.FixedStep * zone.PlaybackRate, t0 = Math.Max(0f, t - step);
                    float p0 = len * Math.Min(1f, t0 / zone.ActiveTime), p1 = t + step >= zone.ActiveTime ? len : len * t / zone.ActiveTime;
                    return along >= p0 - AnimaCubeBoxHalf && along <= p1 + AnimaCubeBoxHalf;
                }

                return true;
            }

            return Math.Abs(dx) <= zone.HalfSize.x * AnimaLowPxX && Math.Abs(dy) <= zone.HalfSize.y * AnimaLowPxY;
        }
    }
}
