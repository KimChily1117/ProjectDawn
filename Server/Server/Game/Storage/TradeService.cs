using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using DnfRaidDemo;
using Server.DB;

namespace Server.Game.Storage
{
    //  request -> accept -> each side puts up to 9 items and gold -> 등록 완료 (state 5, the partner's column is revealed) -> 거래 (state 1)
    //  -> both at 1 -> one database transaction swaps everything (TradeLog.TradeId unique: a swap commits once).
    //  Fee (TradeResult window): gold above 1,000,000 pays 3 %, the receiver gets gold - fee.
    public sealed class TradeOffer
    {
        public int Account, Player;
        public long Gold;
        public readonly SortedDictionary<int, (int itemDbId, int count)> Cells = new SortedDictionary<int, (int, int)>();
        public int State; // 0 editing, 5 registered, 1 trade pressed
    }

    public sealed class TradeSwapResult
    {
        public string Result; // Ok, or the failing code; Side = which offer failed (0 = A, 1 = B, -1 = both / none)
        public int Side = -1;
        public InventoryChange ChangeA, ChangeB;
        public long GoldA, GoldB, FeeA, FeeB, ReceivedA, ReceivedB;
    }

    public static class TradeService
    {
        // one transaction: both owners locked (lower PlayerDbId first), every item / gold rule checked again, then the swap
        public static TradeSwapResult Swap(long tradeId, TradeOffer a, TradeOffer b, ISet<int> equippedA, ISet<int> equippedB)
        {
            var res = new TradeSwapResult();

            if (tradeId <= 0
                || a == null
                || b == null
                || a.Player == b.Player
                || a.Gold < 0
                || b.Gold < 0
                || a.Cells.Count > RaidGoldShop.TradeSlots
                || b.Cells.Count > RaidGoldShop.TradeSlots)
            {
                res.Result = "Invalid";
                return res;
            }

            if (!GoldTradeSchema.Ready)
            {
                res.Result = "Unavailable";
                return res;
            }

            res.Result = StorageTx.Run(t =>
            {
                res.Side = -1;
                StorageOwner oa, ob;

                if (a.Player < b.Player)
                {
                    oa = StorageOwner.Begin(t, a.Account, a.Player);
                    ob = StorageOwner.Begin(t, b.Account, b.Player);
                }
                else
                {
                    ob = StorageOwner.Begin(t, b.Account, b.Player);
                    oa = StorageOwner.Begin(t, a.Account, a.Player);
                }

                if (oa == null || ob == null)
                {
                    return (string)"Invalid";
                }

                if (t.Scalar("SELECT TradeId FROM " + StorageTx.T("TradeLog") + " WHERE TradeId=@i", "@i", tradeId) != null)
                {
                    return "Duplicate";
                }

                var planA = Plan(t, oa, a, equippedA, out string whyA);

                if (whyA != null)
                {
                    res.Side = 0;
                    return whyA;
                }

                var planB = Plan(t, ob, b, equippedB, out string whyB);

                if (whyB != null)
                {
                    res.Side = 1;
                    return whyB;
                }

                if (oa.Gold < a.Gold)
                {
                    res.Side = 0;
                    return "Funds";
                }

                if (ob.Gold < b.Gold)
                {
                    res.Side = 1;
                    return "Funds";
                }

                long feeA = RaidGoldShop.TradeFee(a.Gold), feeB = RaidGoldShop.TradeFee(b.Gold);
                long getA = b.Gold - feeB, getB = a.Gold - feeA;

                if (!StorageRules.TryAdd(oa.Gold - a.Gold, getA, oa.GoldLimit, out long goldA))
                {
                    res.Side = 0;
                    return "GoldLimit";
                }

                if (!StorageRules.TryAdd(ob.Gold - b.Gold, getB, ob.GoldLimit, out long goldB))
                {
                    res.Side = 1;
                    return "GoldLimit";
                }

                // take everything out first, then put it in: a full bag can still receive into the cells it gives away
                var toB = TakeAll(t, oa, planA);
                var toA = TakeAll(t, ob, planB);

                if (!PutAll(t, ob, oa, toB))
                {
                    res.Side = 1;
                    return "InventoryFull";
                }

                if (!PutAll(t, oa, ob, toA))
                {
                    res.Side = 0;
                    return "InventoryFull";
                }

                oa.Gold = goldA;
                ob.Gold = goldB;
                oa.SaveGold(t);
                ob.SaveGold(t);
                t.Exec("INSERT INTO " + StorageTx.T("TradeLog") + "(TradeId,PlayerA,PlayerB,GoldA,GoldB,FeeA,FeeB,ItemsA,ItemsB,CreatedUtc) VALUES(@i,@a,@b,@ga,@gb,@fa,@fb,@ia,@ib," + StorageTx.Now + ")",
                    "@i", tradeId, "@a", a.Player, "@b", b.Player, "@ga", a.Gold, "@gb", b.Gold, "@fa", feeA, "@fb", feeB, "@ia", Describe(planA), "@ib", Describe(planB));
                t.Commit();
                res.ChangeA = oa.Change;
                res.ChangeB = ob.Change;
                res.GoldA = goldA;
                res.GoldB = goldB;
                res.FeeA = feeA;
                res.FeeB = feeB;
                res.ReceivedA = getA;
                res.ReceivedB = getB;
                return "Ok";
            });
            return res;
        }

        sealed class Move
        {
            public ItemDb Row;
            public int Count;
            public bool WholeRow;
            public int Template;
        }

        static List<Move> Plan(StorageTx t, StorageOwner o, TradeOffer offer, ISet<int> equipped, out string why)
        {
            why = null;
            var plan = new List<Move>();

            if (offer.Cells.Values.Select(c => c.itemDbId).Distinct().Count() != offer.Cells.Count)
            {
                why = "Invalid";
                return plan;
            }

            foreach (var (itemDbId, count) in offer.Cells.Values)
            {
                var row = o.Inventory.FirstOrDefault(r => r.ItemDbId == itemDbId);
                why = GoldRules.Tradeable(t, row, equipped);

                if (why != null)
                {
                    return plan;
                }

                bool stack = StorageRules.IsStackable(row.TemplateId, out _);
                int n = stack ? (count <= 0 ? row.Count : count) : row.Count;

                if (n <= 0 || n > row.Count)
                {
                    why = "ItemMissing";
                    return plan;
                }

                plan.Add(new Move { Row = row, Count = n, WholeRow = !stack, Template = row.TemplateId });
            }
            return plan;
        }

        static List<Move> TakeAll(StorageTx t, StorageOwner from, List<Move> plan)
        {
            foreach (var m in plan)
            {
                if (m.WholeRow)
                {
                    from.Inventory.Remove(m.Row);
                    from.Change.Upserted.Remove(m.Row.ItemDbId);
                    from.Change.Removed.Add(m.Row.ItemDbId);
                }
                else
                {
                    from.TakeFromInventory(t, m.Row, m.Count);
                }
            }

            return plan;
        }

        // a weapon / armour row keeps its ItemDbId (reinforcement in Count, the raid grant link); stackables merge into the receiver's stacks
        static bool PutAll(StorageTx t, StorageOwner to, StorageOwner from, List<Move> plan)
        {
            foreach (var m in plan)
            {
                if (!m.WholeRow)
                {
                    if (!to.PutInInventory(t, RaidGoldShop.AfterTransfer(m.Template, to.Account != from.Account), m.Count))
                    {
                        return false;
                    }

                    continue;
                }

                int? slot = Inventory.EmptySlot(to.Inventory.Select(r => r.Slot));

                if (slot == null)
                {
                    return false;
                }

                if (t.Exec(
                    "UPDATE " + StorageTx.T("Item") + " SET OwnerDbId=@to,Slot=@s,Equipped=0 WHERE ItemDbId=@i AND OwnerDbId=@from",
                    "@to",
                    to.Character,
                    "@s",
                    slot.Value,
                    "@i",
                    m.Row.ItemDbId,
                    "@from",
                    from.Character) != 1)
                {
                    return false;
                }

                var row = new ItemDb
                {
                    ItemDbId = m.Row.ItemDbId,
                    TemplateId = m.Row.TemplateId,
                    Count = m.Row.Count,
                    Slot = slot.Value,
                    Equipped = false,
                    OwnerDbId = to.Character
                };
                to.Inventory.Add(row);
                to.Change.Removed.Remove(row.ItemDbId);
                to.Change.Upserted[row.ItemDbId] = row;
            }

            return true;
        }

        static string Describe(List<Move> plan) => string.Join(
            ",",
            plan.Select(m => m.Template + "x" + m.Count + (m.WholeRow ? "#" + m.Row.ItemDbId : "")));

        public static long NewId()
        {
            var b = new byte[8];
            System.Security.Cryptography.RandomNumberGenerator.Fill(b);
            long id = BitConverter.ToInt64(b, 0) & long.MaxValue;
            return id == 0 ? 1 : id;
        }
    }
}
