using System;

namespace ProjectDawn.Combat
{
    // 2026-12-12 clear rewards (Research/reward-20261212/DESIGN.md, user decisions 2026-12-12 final):
    //  every clear, every HUMAN party member gets gold + one random weapon (any job, any level, tradeable only) + the 폭룡왕의 인장 tokens
    //  (kept: the supply shop sells armour for them, user correction 2026-12-12). No weekly lock. Squad bots get nothing (they are not in the
    //  server roster, so nothing is paid or redirected for them; user correction 2026-12-12).
    //  PROJECT RULE amounts (the original raid rooms have [disable clear gold reward]; legion [gold card use] 0): user decision 2026-12-12.
    public static class RaidRewardRules
    {
        // 레이드 (나벨, 바칼): 5,000,000 per member. 레기온 (에르곤, later 베누스) = 30 % of it: 1,500,000. 수련의 방: nothing.
        public const long RaidGold = 5000000L, LegionGold = RaidGold * 30 / 100;

        // the inventory gold cap the reward pays up to (StorageRules.InventoryGoldLimit at level 60+); the rest is not paid and the receipt
        //  shows it (gold_paid < gold)
        public const long InventoryGoldCap = 400000000L;

        public static bool IsRaid(int content) => content == RaidCatalog.Nabel || content == RaidCatalog.Bakal;

        public static bool IsLegion(int content) => content == RaidCatalog.Ergon;

        // Anima / Eldir / Proto and the Bakal dragons are stages of their raid: the one raid clear pays (no per-stage gold).
        public static long GoldFor(int content) => IsRaid(content) ? RaidGold : IsLegion(content) ? LegionGold : 0L;

        // Training (and anything without a gold row) has no reward at all: no gold, no weapon, no tokens.
        public static bool Rewarded(int content) => GoldFor(content) > 0;

        // gold actually added to a bag holding `current`, capped at `cap`
        public static long PayableGold(long current, long gold, long cap = InventoryGoldCap) =>
            Math.Max(0L, Math.Min(gold, cap - Math.Max(0L, current)));
    }
}
