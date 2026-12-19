#nullable disable
using System;
using System.Collections.Generic;
namespace DnfRaidDemo
{
    // 2026-12-08 (user: "히트박스 범위 조절, 피격박스 범위 조절 에디터 -- 도트 찍는 아트팀이 조절하거나 레벨디자인할 때"): an override layer over
    //  the three generated ORIGINAL box tables. The original tables stay read-only data; an edit replaces the box list of single frames:
    //    Kind 0  [DAMAGE BOX] of a body clip   -- player bodies (RaidDamageBoxes.Find ids, "swordman/skill/gorecross") and monster bodies
    //                                            (RaidDamageBoxes.MonsterClips ids, "monster/nabel1/...") ; Key = clip id
    //    Kind 1  [ATTACK BOX] of a player hit  -- RaidPlayerAttackBoxes entries ; Key = AttackKey(entry) = "<skill key>#<ordinal>#<n>"
    //  Boxes are x y z w d h in source px (x forward, y depth, z up), the generated tables' own unit.
    //  Data: Data/BoxOverrides/boxes.json -> Tools/GenerateBoxEdits.py -> RaidBoxEdits.Generated.cs (empty = the game is unchanged).
    //  Editor: ProjectDawn > 박스 편집 (판정·피격). Server and clients must be built from the same generated file.
    //  NOT covered: boss / mob attack areas (hand-written per pattern), 2D-only HitSpec hits without an original entry.
    public static partial class RaidBoxEdits
    {
        public sealed class Edit
        {
            public int Kind;
            public string Key;
            public int Frame;
            public short[] Boxes;

            public Edit(int kind, string key, int frame, short[] boxes)
            {
                Kind = kind;
                Key = key;
                Frame = frame;
                Boxes = boxes;
            }
        }

        public const int Damage = 0, Attack = 1;
        // (no field initializer from Generated: the order of static initializers across the partial files is not defined)
        static Edit[] active;

        public static Edit[] Active => active ?? Generated;

        public static bool Any => Active.Length > 0;

        // tests / the editor preview: swap the table and re-apply it to every box table
        public static void SetForTests(Edit[] edits)
        {
            active = edits;
            RaidDamageBoxes.ApplyEdits();
            RaidPlayerAttackBoxes.ApplyEdits();
        }

        // frame -> replacement boxes of one key, or null
        internal static Dictionary<int, short[]> For(int kind, string key)
        {
            Dictionary<int, short[]> d = null;

            var table = Active;

            for (int i = 0; i < table.Length; i++)
            {
                var e = table[i];

                if (e.Kind == kind && e.Key == key && e.Boxes != null && e.Boxes.Length % 6 == 0)
                {
                    (d ?? (d = new Dictionary<int, short[]>()))[e.Frame] = e.Boxes;
                }
            }

            return d;
        }

        // the edited flat box array + its per-frame start table from the originals
        internal static void Build(short[] boxes, int[] start, Dictionary<int, short[]> edits, out short[] outBoxes, out int[] outStart)
        {
            int frames = start.Length - 1;
            var list = new List<short>(boxes.Length + 12);
            outStart = new int[frames + 1];

            for (int f = 0; f < frames; f++)
            {
                outStart[f] = list.Count / 6;

                if (edits.TryGetValue(f, out var r))
                {
                    list.AddRange(r);
                }
                else
                {
                    for (int i = start[f] * 6; i < start[f + 1] * 6; i++)
                    {
                        list.Add(boxes[i]);
                    }
                }
            }

            outStart[frames] = list.Count / 6;
            outBoxes = list.ToArray();
        }
    }
}
