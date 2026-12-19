using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.Data;
using DnfRaidDemo;
using Server.DB;
using Microsoft.EntityFrameworkCore;

namespace Server.Game.Storage
{
    // 2026-12-06 gold + Seria's NPC shop (Docs/architecture/gold-trade-20261206.md). Gold lives in CharacterStorage.Gold (vault migration);
    //  the only gold source is selling to the NPC (user 2026-12-06: no raid clear gold, as the original [disable clear gold reward]).

    // shop / trade log tables present? (20261206_GoldTrade.sql / MySql 006_gold_trade.sql)
    public static class GoldTradeSchema
    {
        static volatile bool ready;
        static DateTime nextCheck = DateTime.MinValue;
        static readonly object gate = new object();

        public static bool Ready
        {
            get
            {
                if (ready)
                {
                    return true;
                }

                if (!StorageSchema.Ready)
                {
                    return false;
                }

                lock (gate)
                {
                    if (ready || DateTime.UtcNow < nextCheck)
                    {
                        return ready;
                    }

                    nextCheck = DateTime.UtcNow.AddSeconds(30);

                    try
                    {
                        using (var t = new StorageTx())
                        {
                            foreach (var table in new[] { "ShopLog", "TradeLog" })
                            {
                                t.Exec("SELECT COUNT(*) FROM " + StorageTx.T(table) + " WHERE 1=0");
                            }
                        }

                        ready = true;
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("[GOLD_TRADE_SCHEMA_MISSING] " + e.GetType().Name + " (apply 20261206_GoldTrade.sql / MySql 006_gold_trade.sql)");
                    }

                    return ready;
                }
            }
        }

        public static void Reset()
        {
            lock (gate)
            {
                ready = false;
                nextCheck = DateTime.MinValue;
            }
        }
    }

    public static class GoldRules
    {
        // Seria's shop stackables (and their materials) that the item data does not have yet: registered as stackables with the
        //  original name, icon and [stack limit] (DataManager.LoadData, after FarmShop.RegisterItems).
        public static void RegisterItems(Dictionary<int, ItemData> items)
        {
            var ids = RaidGoldShop.InventoryTemplates;

            foreach (int id in ids)
            {
                if (items.ContainsKey(id))
                {
                    continue;
                }

                var p = RaidGoldShop.Of(id);

                if (p == null)
                {
                    continue;
                }

                if (!p.Stackable)
                {
                    continue; // every Seria row is a stackable (importer); equipment would need its own data
                }

                items.Add(
                    id,
                    new ConsumableData
                    {
                        id = id,
                        name = p.Name,
                        itemType = ItemType.Consumable,
                        maxCount = Math.Max(1, p.StackLimit),
                        iconPath = p.Icon,
                        rarity = p.Rarity
                    });
            }
        }

        // raid-granted rows (RaidRewardGrant.EquipmentItemDbId): the collection weapon a raid clear put in the bag. Unlike a freely claimed
        //  collection weapon it is a real drop, so it may be sold / traded (user 2026-12-06: raid reward items sellable with their [value]).
        public static bool RaidGranted(StorageTx t, int itemDbId) =>
            Convert.ToInt64(t.Scalar(
                "SELECT COUNT(*) FROM " + StorageTx.T("RaidRewardGrant") + " WHERE EquipmentItemDbId=@i",
                "@i",
                itemDbId)) > 0;

        // a sold raid weapon row is deleted: its receipt keeps EquipmentTemplate, the row link is cleared first (MySQL FK_Reward_Item
        //  references item; SQL Server has no such key). Item ids are never reused, so the cleared link cannot match another row later.
        public static void ReleaseGrantLink(StorageTx t, int itemDbId) =>
            t.Exec("UPDATE " + StorageTx.T("RaidRewardGrant") + " SET EquipmentItemDbId=NULL WHERE EquipmentItemDbId=@i", "@i", itemDbId);

        // may this inventory row leave the character (sale or trade)? null = yes, else the result code
        public static string Movable(StorageTx t, ItemDb row, ISet<int> equippedNow)
        {
            if (row == null)
            {
                return "ItemMissing";
            }

            if (row.Equipped || (equippedNow != null && equippedNow.Contains(row.ItemDbId)))
            {
                return "Equipped";
            }

            if (row.Slot < 0 || row.Slot >= Inventory.Capacity)
            {
                return "NotSellable";
            }

            string why = StorageRules.Storable(row.TemplateId, row.Slot);

            if (why != null && Server.Game.Object.PcWeaponCollection.IsCollection(row.TemplateId) && RaidGranted(t, row.ItemDbId))
            {
                why = null;
            }

            return why == null ? null : "NotSellable";
        }

        // one unit's gold at the NPC (0 = not for sale: no original [value], or a project-made item)
        public static long SellUnit(int template) => RaidGoldShop.SellUnit(template, StorageRules.CharacterLevel);

        // original [attach type] trade / free only (account-bound, sealed, trade-delete stay with the character)
        public static string Tradeable(StorageTx t, ItemDb row, ISet<int> equippedNow)
        {
            string why = Movable(t, row, equippedNow);

            if (why != null)
            {
                return why == "NotSellable" ? "NotTradeable" : why;
            }

            return RaidGoldShop.TradeableAttach(row.TemplateId) ? null : "NotTradeable";
        }

        public static long UnitsOwned(StorageOwner o, int template) => o.Inventory.Where(r => r.TemplateId == template
            && r.Slot >= 0
            && r.Slot < Inventory.Capacity)
            .Sum(r => (long)r.Count);
    }

    public static class GoldShopService
    {
        public const string NpcName = "세리아 키르민"; // npc/seria.npc [name]

        static List<ShopGoods> goods;

        public static IReadOnlyList<ShopGoods> Goods
        {
            get
            {
                if (goods != null)
                {
                    return goods;
                }

                var list = new List<ShopGoods>();

                foreach (var s in RaidGoldShop.SeriaOffers)
                {
                    var p = RaidGoldShop.Of(s.Template);

                    if (p == null)
                    {
                        continue;
                    }

                    var g = new ShopGoods
                    {
                        Tab = s.Tab,
                        Slot = s.Slot,
                        TemplateId = s.Template,
                        Gold = s.Gold,
                        MaterialId = s.MaterialId,
                        MaterialCount = s.MaterialCount,
                        DisplayName = p.Name ?? "",
                        IconPath = p.Icon ?? "",
                        StackLimit = RaidGoldShop.StackLimit(s.Template)
                    };
                    var m = s.MaterialId > 0 ? RaidGoldShop.Of(s.MaterialId) : null;

                    if (m != null)
                    {
                        g.MaterialName = m.Name ?? "";
                        g.MaterialIcon = m.Icon ?? "";
                    }

                    list.Add(g);
                }

                return goods = list;
            }
        }

        public static S_NpcShop Execute(int account, int character, C_NpcShop q, ISet<int> equippedNow, out InventoryChange change)
        {
            change = null;
            var reply = new S_NpcShop { RequestId = q?.RequestId ?? 0, Action = q?.Action ?? 0 };

            if (q == null || q.Action < 0 || q.Action > RaidGoldShop.OpenStarterAction)
            {
                reply.Result = "Invalid";
                return reply;
            }

            if (!GoldTradeSchema.Ready)
            {
                reply.Result = "Unavailable";
                return reply;
            }

            if (q.Action != 0 && q.Nonce == 0)
            {
                reply.Result = "Invalid";
                return reply;
            }

            InventoryChange changed = null;
            long delta = 0;
            var result = StorageTx.Run(t =>
            {
                delta = 0;
                var o = StorageOwner.Begin(t, account, character);

                if (o == null)
                {
                    return (string)"Invalid";
                }

                string r = "Ok";

                if (q.Action != 0)
                {
                    if (t.Scalar(
                        "SELECT Nonce FROM " + StorageTx.T("ShopLog") + " WHERE PlayerDbId=@p AND Nonce=@n",
                        "@p",
                        character,
                        "@n",
                        q.Nonce) != null)
                    {
                        r = "Duplicate";
                    }
                    else
                    {
                        r = q.Action == RaidGoldShop.OpenStarterAction ? OpenStarter(t, o, q, out delta)
                            : q.Action == 1 ? Buy(t, o, q, out delta) : Sell(t, o, q, equippedNow, out delta);
                    }
                }

                if (r == "Ok" && q.Action != 0)
                {
                    o.SaveGold(t);
                    int template = q.Action == RaidGoldShop.OpenStarterAction ? RaidGoldShop.StarterId : q.Action == 1 ? RaidGoldShop.SeriaSlot(q.Tab, q.Slot)?.Template ?? 0 : 0;
                    int count = q.Action == RaidGoldShop.OpenStarterAction ? 1 : q.Action == 1 ? Math.Max(1, q.Count) : q.Lines.Count;
                    t.Exec("INSERT INTO " + StorageTx.T("ShopLog") + "(PlayerDbId,Nonce,Action,TemplateId,Count,GoldDelta,CreatedUtc) VALUES(@p,@n,@a,@t,@c,@g," + StorageTx.Now + ")",
                        "@p", character, "@n", q.Nonce, "@a", q.Action, "@t", template, "@c", count, "@g", delta);
                }

                if (r == "Ok" || q.Action == 0)
                {
                    Fill(t, o, reply, equippedNow, q.Action == 0 || (q.Action == 1 && q.Tab == 0 && q.Slot == RaidGoldShop.StarterSlot));
                    t.Commit(); // the first open may create the owner rows
                    if (r == "Ok")
                    {
                        changed = o.Change;
                    }
                }

                return r;
            });

            if (result != "Ok")
            {
                // the rolled-back attempt's numbers are void: read the current state again (no write)
                reply.Goods.Clear();
                reply.Sell.Clear();
                StorageTx.Run(t =>
                {
                    var o = StorageOwner.Begin(t, account, character);

                    if (o != null)
                    {
                        Fill(
                        t,
                        o,
                        reply,
                        equippedNow,
                        false);
                    }

                    return 0;
                });
                delta = 0;
            }

            reply.Result = result;
            reply.GoldDelta = delta;
            change = changed;
            return reply;
        }

        // Begin holds the character lock until commit, including across distinct request nonces.
        static bool BoughtStarter(StorageTx t, StorageOwner o) =>
            o.Inventory.Any(r => r.TemplateId == Server.Game.Object.PcLoadoutItems.StarterCredit) ||
            t.Scalar("SELECT TemplateId FROM " + StorageTx.T("ShopLog") +
                " WHERE PlayerDbId=@p AND Action=1 AND TemplateId=@id", "@p", o.Character, "@id", RaidGoldShop.StarterId) != null;

        static string OpenStarter(StorageTx t, StorageOwner o, C_NpcShop q, out long delta)
        {
            delta = 0;
            if (q.Lines.Count != 1 || q.Lines[0].Count != 1) return "Invalid";
            var box = o.Inventory.FirstOrDefault(r => r.ItemDbId == q.Lines[0].ItemDbId &&
                r.TemplateId == RaidGoldShop.StarterId && !r.Equipped && r.Count == 1 && r.Slot >= 0 && r.Slot < Inventory.Capacity);
            if (box == null) return "ItemMissing";
            if (o.Inventory.Any(r => r.TemplateId == Server.Game.Object.PcLoadoutItems.StarterCredit)) return "StarterClaimed";
            if (!StorageRules.TryAdd(o.Gold, RaidGoldShop.StarterGold, Math.Min(o.GoldLimit, RaidGoldShop.ClientGoldCeiling), out long gold))
                return "GoldLimit";

            // The consumed slot is available to the cubes. Any failure rolls back the entire request.
            o.TakeFromInventory(t, box, 1);
            foreach (int id in RaidGoldShop.StarterCubeIds)
            {
                if (!DataManager.ItemDict.ContainsKey(id)) return "Unavailable";
                if (!o.PutInInventory(t, id, RaidGoldShop.StarterCubes)) return "InventoryFull";
            }
            t.Exec("INSERT INTO " + StorageTx.T("Item") +
                "(TemplateId,Count,Slot,Equipped,OwnerDbId) VALUES(@id,@n,@s,0,@p)",
                "@id", Server.Game.Object.PcLoadoutItems.StarterCredit, "@n", RaidGoldShop.StarterTokens,
                "@s", Inventory.Capacity, "@p", o.Character);
            o.Gold = gold;
            delta = RaidGoldShop.StarterGold;
            return "Ok";
        }

        static string Buy(StorageTx t, StorageOwner o, C_NpcShop q, out long delta)
        {
            delta = 0;
            var slot = RaidGoldShop.SeriaSlot(q.Tab, q.Slot);

            if (slot == null)
            {
                return "Invalid";
            }

            var s = slot.Value;

            if (!DataManager.ItemDict.ContainsKey(s.Template))
            {
                return "Invalid";
            }

            if (s.Template == RaidGoldShop.StarterId)
            {
                if (q.Count != 1) return "Invalid";
                if (BoughtStarter(t, o)) return "StarterClaimed";
            }
            int n = q.Count <= 0 ? 1 : q.Count;
            bool stack = StorageRules.IsStackable(s.Template, out _);

            if (!stack && n != 1)
            {
                return "Invalid";
            }

            if (GoldRules.UnitsOwned(o, s.Template) + n > RaidGoldShop.StackLimit(s.Template))
            {
                return "StackLimit";
            }

            long cost;

            try
            {
                cost = checked(s.Gold * n);
            }
            catch (OverflowException)
            {
                return "Funds";
            }

            if (o.Gold < cost)
            {
                return "Funds";
            }

            if (s.MaterialId > 0)
            {
                long need;

                try
                {
                    need = checked((long)s.MaterialCount * n);
                }
                catch (OverflowException)
                {
                    return "Material";
                }

                var stacks = o.Inventory.Where(r => r.TemplateId == s.MaterialId
                    && !r.Equipped
                    && r.Slot >= 0
                    && r.Slot < Inventory.Capacity)
                    .OrderBy(r => r.Slot)
                    .ToList();

                if (stacks.Sum(r => (long)r.Count) < need)
                {
                    return "Material";
                }

                foreach (var row in stacks)
                {
                    int take = (int)Math.Min(need, row.Count);
                    o.TakeFromInventory(t, row, take);
                    need -= take;

                    if (need == 0)
                    {
                        break;
                    }
                }
            }

            if (!o.PutInInventory(t, s.Template, n))
            {
                return "InventoryFull";
            }

            o.Gold -= cost;
            delta = -cost;
            return "Ok";
        }

        static string Sell(StorageTx t, StorageOwner o, C_NpcShop q, ISet<int> equippedNow, out long delta)
        {
            delta = 0;

            if (q.Lines.Count == 0 || q.Lines.Count > Inventory.Capacity)
            {
                return "Invalid";
            }

            if (q.Lines.Select(l => l.ItemDbId).Distinct().Count() != q.Lines.Count)
            {
                return "Invalid";
            }

            long total = 0;
            var plan = new List<(ItemDb row, int n)>();

            foreach (var line in q.Lines)
            {
                var row = o.Inventory.FirstOrDefault(r => r.ItemDbId == line.ItemDbId);
                string why = GoldRules.Movable(t, row, equippedNow);

                if (why != null)
                {
                    return why;
                }

                long unit = GoldRules.SellUnit(row.TemplateId);

                if (unit <= 0)
                {
                    return "NotSellable";
                }

                bool stack = StorageRules.IsStackable(row.TemplateId, out _);
                int n = stack ? (line.Count <= 0 ? row.Count : line.Count) : row.Count;

                if (n <= 0 || n > row.Count)
                {
                    return "Invalid";
                }

                long units = stack ? n : 1; // a weapon row's Count carries its reinforcement: one item
                try
                {
                    total = checked(total + checked(unit * units));
                }
                catch (OverflowException)
                {
                    return "GoldLimit";
                }

                plan.Add((row, n));
            }

            if (!StorageRules.TryAdd(o.Gold, total, o.GoldLimit, out long sum) || sum > RaidGoldShop.ClientGoldCeiling)
            {
                return "GoldLimit";
            }

            foreach (var (row, n) in plan)
            {
                if (n >= row.Count && Server.Game.Object.PcWeaponCollection.IsCollection(row.TemplateId))
                {
                    GoldRules.ReleaseGrantLink(t, row.ItemDbId);
                }

                o.TakeFromInventory(t, row, n);
            }
            o.Gold = sum;
            delta = total;
            return "Ok";
        }

        static void Fill(StorageTx t, StorageOwner o, S_NpcShop reply, ISet<int> equippedNow, bool withGoods)
        {
            reply.InventoryGold = o.Gold;
            reply.InventoryGoldLimit = o.GoldLimit;

            if (withGoods)
            {
                bool claimed = BoughtStarter(t, o);
                foreach (var g in Goods)
                {
                    if (claimed && g.TemplateId == RaidGoldShop.StarterId)
                    {
                        var sold = g.Clone();
                        sold.StackLimit = 0;
                        reply.Goods.Add(sold);
                    }
                    else reply.Goods.Add(g);
                }
                reply.NpcName = NpcName;
                reply.Message = RaidGoldShop.SeriaShopMessage;
                reply.Tabs.AddRange(RaidGoldShop.SeriaTabs);
            }

            foreach (var row in o.Inventory.Where(r => r.Slot >= 0 && r.Slot < Inventory.Capacity).OrderBy(r => r.Slot))
            {
                long unit = GoldRules.SellUnit(row.TemplateId);
                string why = unit <= 0 ? "NotSellable" : GoldRules.Movable(t, row, equippedNow);
                reply.Sell.Add(new ShopSellPrice { ItemDbId = row.ItemDbId, Unit = why == null ? unit : 0, Reason = why ?? "" });
            }
        }

        // A display read must not materialize the whole inventory or acquire write locks.
        // Preserve the original transactional bootstrap for missing or legacy vault rows.
        static S_Gold ExistingBalance(int account, int character)
        {
            using var db = new AppDbContext();
            db.Database.OpenConnection();
            using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = @"SELECT cs.Gold FROM player p
                JOIN characterstorage cs ON cs.PlayerDbId=p.PlayerDbId
                JOIN accountstorage a ON a.AccountDbId=p.AccountDbId
                WHERE p.PlayerDbId=@player AND p.AccountDbId=@owner AND a.Grade>=@grade";
            void Bind(string key, int value)
            {
                var p = cmd.CreateParameter();
                p.ParameterName = key;
                p.Value = value;
                cmd.Parameters.Add(p);
            }
            Bind("@player", character);
            Bind("@owner", account);
            Bind("@grade", StorageRules.AccountVaultMaxGrade);
            var amount = cmd.ExecuteScalar();
            if (amount == null || amount == DBNull.Value) return null;
            return new S_Gold { Gold = Convert.ToInt64(amount), Limit = StorageRules.InventoryGoldLimit(StorageRules.CharacterLevel) };
        }

        public static S_Gold Gold(int account, int character)
        {
            if (!StorageSchema.Ready || account <= 0 || character <= 0)
            {
                return null;
            }

            if (StorageTx.MySql)
            {
                var balance = ExistingBalance(account, character);
                if (balance != null) return balance;
            }

            return StorageTx.Run(t =>
            {
                var o = StorageOwner.Begin(t, account, character);

                if (o == null)
                {
                    return null;
                }

                t.Commit();
                return new S_Gold
                {
                    Gold = o.Gold,
                    Limit = o.GoldLimit
                };
            });
        }
    }
}
