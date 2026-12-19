#nullable disable
using System;
using System.Collections.Generic;
namespace DnfRaidDemo
{
    // 2026-11-30 (user: "원본 방식으로 모든 스킬 판정 바꿔줘"): a player hit lands when one [ATTACK BOX] of the attack's current source frame
    //  target), then + the object's map x / y / z; overlap = every axis a.min + a.size >= b.min and b.min + b.size >= a.min (inclusive), a box
    //  Data: RaidPlayerAttackBoxes.Generated.cs (Tools/GeneratePlayerAttackBoxes.py; coverage list Research/player-attack-boxes-20261130/).
    //  Space: map px = world x * 56, -world y * 32 (y grows toward the camera, as the rooms' Px() helpers), z = height px.
    //  Project rules kept (not original, flagged in the report): the player's boxes are drawn at 1.15 (v137 "판정 박스를 캐릭터 표시 배율
    //  1.15배에 맞출지 -- OK") -> PlayerBoxScale; a range bonus scales the attack's x / depth about the hit centre like the 2D rule did.
    public static partial class RaidPlayerAttackBoxes
    {
        public const float PlayerBoxScale = RaidPcSkills.HitScale, PxX = 56f, PxY = 32f, JumpPx = 65f;

        public sealed class Entry
        {
            public readonly string Key;
            public readonly int Ordinal, Timing;
            public readonly float Active, Ox, Oy, Hx, Hy, OriginX, OriginY, Scale;
            public readonly int[] Frames;
            public readonly int FrameCount;
            // the boxes in use (RaidBoxEdits applied) and the generated originals
            public short[] Boxes { get; private set; }
            public int[] BoxStart { get; private set; }
            public readonly short[] OriginalBoxes;
            public int[] OriginalBoxStart { get; private set; }
            public string EditKey { get; internal set; }

            public Entry(
                string key,
                int ordinal,
                float active,
                float ox,
                float oy,
                float hx,
                float hy,
                int timing,
                float originX,
                float originY,
                float scale,
                int[] frames,
                short[] boxes)
            {
                Key = key;
                Ordinal = ordinal;
                Active = active;
                Ox = ox;
                Oy = oy;
                Hx = hx;
                Hy = hy;
                Timing = timing;
                OriginX = originX;
                OriginY = originY;
                Scale = scale;
                Frames = frames;
                Boxes = OriginalBoxes = boxes;
                FrameCount = frames.Length / 3;
                BoxStart = new int[FrameCount + 1];

                for (int f = 0; f < FrameCount; f++)
                {
                    BoxStart[f + 1] = BoxStart[f] + frames[f * 3 + 2];
                }

                OriginalBoxStart = BoxStart;
            }

            internal void ApplyEdits()
            {
                var edits = RaidBoxEdits.For(RaidBoxEdits.Attack, EditKey);

                if (edits == null)
                {
                    BoxStart = OriginalBoxStart;
                    Boxes = OriginalBoxes;
                    return;
                }

                RaidBoxEdits.Build(OriginalBoxes, OriginalBoxStart, edits, out var b, out var s);

                // never leave a reader with a long start table over a short box array: the longer box array goes in first
                if (b.Length >= Boxes.Length)
                {
                    Boxes = b;
                    BoxStart = s;
                }
                else
                {
                    BoxStart = s;
                    Boxes = b;
                }
            }

            public int StartMs(int f) => Frames[f * 3];

            public int LengthMs(int f) => Frames[f * 3 + 1];
        }
        static Dictionary<string, int[]> byKey;

        // RaidBoxEdits key of an entry: "<skill key>#<ordinal>#<n>", n = its place among the entries sharing key and ordinal (variants)
        static RaidPlayerAttackBoxes()
        {
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (var e in Generated)
            {
                string k = e.Key + "#" + e.Ordinal;
                seen.TryGetValue(k, out int n);
                seen[k] = n + 1;
                e.EditKey = k + "#" + n;
            }

            if (RaidBoxEdits.Any)
            {
                ApplyEdits();
            }
        }

        internal static void ApplyEdits()
        {
            foreach (var e in Generated)
            {
                e.ApplyEdits();
            }
        }
        static readonly object gate = new object();
        public static int Count => Generated.Length;

        public static Entry Get(int i) => i >= 0 && i < Generated.Length ? Generated[i] : null;
        // the generated entry for this cast's hit, or -1: same key, same ordinal and still the geometry the entry was matched to
        //  (a variant / scaled copy with changed geometry keeps the 2D test)
        // measurement / QA switch (BalanceTests before-after): PROJECT_DAWN_HIT3D=0 binds nothing -> every hit keeps the old 2D test.
        //  Read once per process; default ON. Server and clients must agree (same as the other PROJECT_DAWN_QA_* switches).
        public static readonly bool Enabled = Environment.GetEnvironmentVariable("PROJECT_DAWN_HIT3D") != "0";

        public static int Bind(string key, int ordinal, HitSpec h)
        {
            if (!Enabled || key == null || h == null || ordinal < 0)
            {
                return -1;
            }

            if (byKey == null)
            {
                lock (gate)
                {
                    if (byKey == null)
                    {
                        var d = new Dictionary<string, List<int>>(StringComparer.Ordinal);

                        for (int i = 0; i < Generated.Length; i++)
                        {
                            if (!d.TryGetValue(Generated[i].Key, out var l))
                            {
                                d[Generated[i].Key] = l = new List<int>();
                            }

                            l.Add(i);
                        }

                        var m = new Dictionary<string, int[]>(StringComparer.Ordinal);

                        foreach (var kv in d)
                        {
                            m[kv.Key] = kv.Value.ToArray();
                        }

                        byKey = m;
                    }
                }
            }

            if (!byKey.TryGetValue(key, out var list))
            {
                return -1;
            }

            for (int k = 0; k < list.Length; k++)
            {
                var e = Generated[list[k]];

                if (e.Ordinal == ordinal
                    && Near(e.Active, h.Active)
                    && Near(e.Ox, h.Offset.x)
                    && Near(e.Oy, h.Offset.y)
                    && Near(e.Hx, h.Half.x)
                    && Near(e.Hy, h.Half.y))
                {
                    return list[k];
                }
            }

            return -1;
        }

        static bool Near(float a, float b) => Math.Abs(a - b) <= 1e-4f * Math.Max(1f, Math.Abs(a));

        public static bool Overlap(
            float ax,
            float ay,
            float az,
            float aw,
            float ad,
            float ah,
            float bx,
            float by,
            float bz,
            float bw,
            float bd,
            float bh)
        {
            if (aw == 0f || ad == 0f || ah == 0f || bw == 0f || bd == 0f || bh == 0f)
            {
                return false;
            }

            return ax + aw >= bx && bx + bw >= ax && ay + ad >= by && by + bd >= ay && az + ah >= bz && bz + bh >= az;
        }
    }
}
