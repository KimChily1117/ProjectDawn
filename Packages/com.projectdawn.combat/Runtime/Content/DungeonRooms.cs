#nullable disable
using System;

namespace DnfRaidDemo
{
    // 2026-12-08 (user: "던전도 마저 해보자 지금 우리가 쓰는형식처럼" -> "게임까지 연결"): the raid rooms' movable areas and placement points in map px,
    //  generated from the original values + the project's edits (Tools/GenerateDungeonRooms.py, Data/DungeonOverrides/rooms.json; editor window
    //  ProjectDawn > 던전 맵 편집). The sim's room clamps read these; a room with one rectangle keeps its old clamp formula exactly, a room
    //  edited to several rectangles clamps to the nearest point of the union.
    public static partial class DungeonRooms
    {
        public sealed class Room
        {
            public string Key, Name, Image, Source;
            public int MapId;
            public float ImageLeft, ImageTop;
            public float[] Walk, OriginalWalk; // x0, y0, x1, y1 per rectangle
            public string[] PointNames;
            public float[] Points, OriginalPoints;

            public int RectCount => Walk.Length / 4;
            public bool Multi => Walk.Length > 4;
            // bounding box of the movable area (= the rectangle when there is one)
            public float MinX => Bound(0, false);
            public float MinY => Bound(1, false);
            public float MaxX => Bound(2, true);
            public float MaxY => Bound(3, true);

            float Bound(int k, bool max)
            {
                float v = Walk[k];

                for (int i = 4 + k; i < Walk.Length; i += 4)
                {
                    v = max ? Math.Max(v, Walk[i]) : Math.Min(v, Walk[i]);
                }

                return v;
            }

            public float PointX(string name) => Points[Index(name) * 2];

            public float PointY(string name) => Points[Index(name) * 2 + 1];

            int Index(string name)
            {
                int i = Array.IndexOf(PointNames, name);

                if (i < 0)
                {
                    throw new ArgumentException(Key + ": no point " + name);
                }

                return i;
            }

            public bool Inside(float x, float y)
            {
                for (int i = 0; i + 3 < Walk.Length; i += 4)
                {
                    if (x >= Walk[i] && x <= Walk[i + 2] && y >= Walk[i + 1] && y <= Walk[i + 3])
                    {
                        return true;
                    }
                }

                return false;
            }

            // The nearest point of the movable area (map px); with one rectangle the plain per-axis clamp.
            public void Nearest(float x, float y, out float nx, out float ny)
            {
                nx = x;
                ny = y;
                double best = double.MaxValue;

                for (int i = 0; i + 3 < Walk.Length; i += 4)
                {
                    float cx = Math.Max(Walk[i], Math.Min(Walk[i + 2], x)), cy = Math.Max(Walk[i + 1], Math.Min(Walk[i + 3], y));
                    double d = (double)(cx - x) * (cx - x) + (double)(cy - y) * (cy - y);

                    if (d < best)
                    {
                        best = d;
                        nx = cx;
                        ny = cy;
                    }
                }
            }
        }
    }
}
