#nullable disable
using System;
using System.Collections.Generic;

namespace DnfRaidDemo
{
    // 2026-12-06 gold + Seria's NPC shop + 1:1 trade (Docs/architecture/gold-trade-20261206.md). The tables come from the original data
    //  Research/gold-trade-20261206/exe-price/shop-price.md and exe-trade/trade-window-layout.md. Shared by the server (authority) and the client
    //  (display only).
    public readonly struct PriceAdjustment
    {
        public readonly int FromLevel, ToLevel, Rarity, Category;
        public readonly float Multiplier;

        public PriceAdjustment(int from, int to, int rarity, int category, float multiplier)
        {
            FromLevel = from;
            ToLevel = to;
            Rarity = rarity;
            Category = category;
            Multiplier = multiplier;
        }
    }

    public readonly struct ShopSlot
    {
        public readonly int Tab, Slot, Template, MaterialId, MaterialCount;
        public readonly long Gold;

        public ShopSlot(int tab, int slot, int template, long gold, int materialId, int materialCount)
        {
            Tab = tab;
            Slot = slot;
            Template = template;
            Gold = gold;
            MaterialId = materialId;
            MaterialCount = materialCount;
        }
    }

    public sealed class ItemPrice
    {
        public readonly int Value, Price, Rarity, Attach, StackLimit;
        public readonly bool Stackable;
        public readonly string Name, Icon;

        public ItemPrice(int value, int price, int rarity, int attach, int stackLimit, bool stackable, string name, string icon)
        {
            Value = value;
            Price = price;
            Rarity = rarity;
            Attach = attach;
            StackLimit = stackLimit;
            Stackable = stackable;
            Name = name;
            Icon = icon;
        }
    }

    public static partial class RaidGoldShop
    {
        // [attach type] codes written by the importer
        public const int AttachUnknown = 0, AttachTrade = 1, AttachFree = 2, AttachAccount = 3, AttachSealing = 4, AttachTradeDelete = 5;
        public const long ClientGoldCeiling = 999999999;
        //  identified (NOT FOUND) and is not applied. The rounding of the fee is not proven: the fee is truncated here (판독).
        public const long TradeFeeFreeGold = 1000000;
        public const int TradeFeePerMille = 30;
        public const int TradeSlots = 9; // CNRDItemTradeWindow: 9 item cells per side (y = 106 + 39 k)

        // Two separate item templates prevent bound and transferable stock merging in storage.
        public const int RemyId = 10304297, BoundRemyId = 2660671;
        public const int RemyPrice = 1000;
        public const string RemyName = "레미의 반짝이는 손길";
        public const string RemyIcon = "OriginalCombatHud/potionRemy";
        public static readonly ItemPrice Remy = new ItemPrice(0, RemyPrice, 2, AttachTrade, 9999999, true, RemyName, RemyIcon);
        public static readonly ItemPrice BoundRemy = new ItemPrice(0, 0, 2, AttachAccount, 9999999, true, RemyName + " (계정귀속)", RemyIcon);
        public static bool IsRemy(int id) => id == RemyId || id == BoundRemyId;
        public static int AfterTransfer(int id, bool otherAccount) =>
            id == RemyId && otherAccount ? BoundRemyId : id;

        public const int StarterId = 909190094, StarterSlot = 3, OpenStarterAction = 3;
        public const int StarterTokens = 500, StarterCubes = 100000, StarterGold = 1000000;
        public static readonly IReadOnlyList<int> StarterCubeIds = Array.AsReadOnly(new[] { 3037, 3033, 3034, 3035, 3036 });
        public static readonly ItemPrice Starter = new ItemPrice(0, 0, 3, AttachUnknown, 1, true,
            "스타터팩", "PcEquipment/shop/10310610");

        public static IEnumerable<ShopSlot> SeriaOffers
        {
            get
            {
                foreach (var slot in SeriaSlots) yield return slot;
                yield return new ShopSlot(0, 2, RemyId, RemyPrice, 0, 0);
                yield return new ShopSlot(0, StarterSlot, StarterId, 0, 0, 0);
            }
        }

        public static ItemPrice Of(int template) => template == StarterId ? Starter : template == RemyId ? Remy : template == BoundRemyId ? BoundRemy :
            Items.TryGetValue(template, out var p) || Materials.TryGetValue(template, out p) ? p : null;

        public static IEnumerable<int> InventoryTemplates
        {
            get
            {
                yield return StarterId;
                yield return RemyId;
                yield return BoundRemyId;
                foreach (var item in Items)
                    if (item.Value.Stackable) yield return item.Key;
                foreach (var id in Materials.Keys) yield return id;
            }
        }

        // Equipment, consumables, materials, profession materials, quests, cubes.
        public static int Pocket(int template)
        {
            if (RaidElementGrantData.Cards.ContainsKey(template)) return 3;
            if (Pockets.TryGetValue(template, out int tab)) return tab;
            return template == 200 || Of(template)?.Stackable == true ||
                Array.Exists(TownSupplyCatalog.Products, p => p.Template == template) ? 1 : 0;
        }

        //  stackable  trunc(float(rate) * 0.001f * float(value))                          (146034120, no durability, no adjustment)
        //  equipment  trunc(min(cur,max)/max * 0.001f * (float(rate) * float(value)))     then trunc(x * [price adjustment] of its rarity)
        //  Durability does not exist here: cur = max (full). 0 = the item cannot be sold for gold.
        public static long SellUnit(int template, int level = 1)
        {
            var p = Of(template);

            if (p == null || p.Value <= 0)
            {
                return 0;
            }

            float rate = SellRate[0];

            if (p.Stackable)
            {
                float x = (float)(rate * 0.001f) * (float)p.Value;
                return (long)x;
            }

            float ratio = 1f; // min(cur,max)/max at full durability
            float y = (float)(ratio * 0.001f) * (float)(rate * (float)p.Value);
            long unit = (long)y;
            float mult = Adjustment(p.Rarity, level);

            if (mult != 1f)
            {
                unit = (long)((float)unit * mult);
            }

            return unit;
        }

        //  every category 0..4 has the same multiplier per rarity in the data, so the category is not needed (판독). No record (rarity 4, 8) = x1.
        public static float Adjustment(int rarity, int level)
        {
            foreach (var a in Adjustments)
            {
                if (a.Rarity == rarity && level >= a.FromLevel && level <= a.ToLevel)
                {
                    return a.Multiplier;
                }
            }

            return 1f;
        }

        public static bool TradeableAttach(int template)
        {
            var p = Of(template);
            // Project rule: the four starter enchant cards have no explicit attach tag.
            return RaidElementGrantData.Cards.ContainsKey(template) ||
                (p != null && (p.Attach == AttachTrade || p.Attach == AttachFree));
        }

        public static long TradeFee(long gold) => gold <= TradeFeeFreeGold ? 0 : gold * TradeFeePerMille / 1000;

        public static ShopSlot? SeriaSlot(int tab, int slot)
        {
            foreach (var s in SeriaOffers)
            {
                if (s.Tab == tab && s.Slot == slot)
                {
                    return s;
                }
            }

            return null;
        }

        public static int StackLimit(int template)
        {
            var p = Of(template);
            return p == null ? 1 : p.Stackable ? Math.Max(1, p.StackLimit) : 1;
        }
    }
}
