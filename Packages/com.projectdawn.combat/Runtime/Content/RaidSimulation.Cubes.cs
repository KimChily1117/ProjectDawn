#nullable disable
using System;
using System.Collections.Generic;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "무색큐브 개념도 넣고"): 무색 큐브 조각 (item 3037) per skill use, the original .skl [consume item] 3037 count
    //  (RaidSkillCubeCosts.Generated.cs, Tools/ImportSkillCubeCosts.py). PlayerState.Cubes = the count carried into the raid; -1 = not
    //  tracked (tests, squad bots, offline demo: no limit). A skill whose cost is above the carried count does not start, like MP.
    //  The server deducts start - end from the inventory when the raid ends (GameRoom_RaidCubes.cs).
    //  The level use of the second [consume item] value is 미확인 (first value used, as [casting time]).
    public static class RaidCubes
    {
        public const int ItemId = 3037;
        static readonly Dictionary<SkillId, int> cache = new Dictionary<SkillId, int>();

        public static int Cost(SkillDef d)
        {
            if (d == null)
            {
                return 0;
            }

            lock (cache)
            {
                if (cache.TryGetValue(d.Id, out int c))
                {
                    return c;
                }

                c = d.SourcePath != null && SkillBook.SourceCubeCost.TryGetValue(d.SourcePath, out int a) ? a
                    : d.Key != null && SkillBook.KeyCubeCost.TryGetValue(d.Key, out int b) ? b : 0;
                cache[d.Id] = c;
                return c;
            }
        }

        public static bool Ready(PlayerState p, SkillDef d) => p.Cubes < 0 || p.Cubes >= RaidDragonKing.CubeUse(p, Cost(d)); // 16204 불꽃 -3 / 여의주 30 (Set16204.cs; Spend stays raw, the Cast hook corrects)

        public static void Spend(PlayerState p, SkillDef d)
        {
            if (p.Cubes > 0)
            {
                p.Cubes = Math.Max(0, p.Cubes - Cost(d));
            }
        }
    }
}
