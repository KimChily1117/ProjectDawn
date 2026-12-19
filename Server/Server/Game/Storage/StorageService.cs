using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.Data;
using Server.DB;

namespace Server.Game.Storage
{
    // inventory rows changed by a vault / mail transaction (applied to the in-memory inventory after the commit)
    public sealed class InventoryChange
    {
        public readonly HashSet<int> Removed = new HashSet<int>();
        public readonly Dictionary<int, ItemDb> Upserted = new Dictionary<int, ItemDb>();
        public bool Any => Removed.Count > 0 || Upserted.Count > 0;

        public void Apply(Server.Game.Object.Player player)
        {
            if (player == null)
            {
                return;
            }

            foreach (int id in Removed)
            {
                player.Inven.Items.Remove(id);
            }

            foreach (var row in Upserted.Values)
            {
                var item = Item.MakeItem(row);

                if (item == null)
                {
                    continue;
                }

                if (player.Inven.Items.TryGetValue(row.ItemDbId, out var old))
                {
                    item.Equipped = old.Equipped; // a pending equip save keeps its state
                }

                player.Inven.Items[row.ItemDbId] = item;
            }
        }
    }

    // the owner rows of one request, locked for the transaction (account row, then character row)
    public sealed class StorageOwner
    {
        public int Account, Character;
        public string Name;
        public long Gold, CargoGold, AccountGold;
        public int CargoGrade, Cargo2Grade, AccountGrade;
        public int Level = StorageRules.CharacterLevel;
        public List<ItemDb> Inventory;
        public readonly InventoryChange Change = new InventoryChange();

        // null = the character is not on that account
        public static StorageOwner Begin(StorageTx t, int account, int character)
        {
            if (account <= 0 || character <= 0)
            {
                return null;
            }

            if (!t.Lock("Account", "AccountDbId", account))
            {
                return null;
            }

            if (!t.Lock("Player", "PlayerDbId", character, "AccountDbId=@acc", "@acc", account))
            {
                return null;
            }

            var o = new StorageOwner { Account = account, Character = character };
            o.Name = Convert.ToString(t.Scalar(
                "SELECT PlayerName FROM " + StorageTx.T("Player") + " WHERE PlayerDbId=@p",
                "@p",
                character));
            var cs = t.Rows(
                "SELECT Gold,CargoGold,CargoGrade,Cargo2Grade FROM " + StorageTx.T("CharacterStorage") + " WHERE PlayerDbId=@p",
                "@p",
                character);

            if (cs.Count == 0)
            {
                long seed = Math.Min(QaStartGold, StorageRules.InventoryGoldLimit(o.Level));
                t.Exec(
                    "INSERT INTO " + StorageTx.T("CharacterStorage") + "(PlayerDbId,Gold,CargoGold,CargoGrade,Cargo2Grade) VALUES(@p,@g,0,0,-1)",
                    "@p",
                    character,
                    "@g",
                    seed);
                o.Gold = seed;
                o.CargoGrade = 0;
                o.Cargo2Grade = -1;

                if (seed > 0)
                {
                    Console.WriteLine("[VAULT][QA_START_GOLD] Player=" + character + " Gold=" + seed);
                }
            }
            else
            {
                o.Gold = Convert.ToInt64(cs[0][0]);
                o.CargoGold = Convert.ToInt64(cs[0][1]);
                o.CargoGrade = Convert.ToInt32(cs[0][2]);
                o.Cargo2Grade = Convert.ToInt32(cs[0][3]);
            }

            var acc = t.Rows("SELECT Gold,Grade FROM " + StorageTx.T("AccountStorage") + " WHERE AccountDbId=@a", "@a", account);

            // Open at full capacity on first access, including existing accounts.
            o.AccountGrade = StorageRules.AccountVaultMaxGrade;
            if (acc.Count == 0)
            {
                t.Exec("INSERT INTO " + StorageTx.T("AccountStorage") + "(AccountDbId,Gold,Grade) VALUES(@a,0,@grade)",
                    "@a", account, "@grade", o.AccountGrade);
            }
            else
            {
                o.AccountGold = Convert.ToInt64(acc[0][0]);
                if (Convert.ToInt32(acc[0][1]) < o.AccountGrade)
                    t.Exec("UPDATE " + StorageTx.T("AccountStorage") + " SET Grade=@grade WHERE AccountDbId=@a AND Grade<@grade",
                        "@a", account, "@grade", o.AccountGrade);
            }

            o.Inventory = t.Rows(
                "SELECT ItemDbId,TemplateId,Count,Slot,Equipped FROM " + StorageTx.T("Item") + " WHERE OwnerDbId=@p",
                "@p",
                character)
                .Select(r => new ItemDb
                {
                    ItemDbId = Convert.ToInt32(r[0]),
                    TemplateId = Convert.ToInt32(r[1]),
                    Count = Convert.ToInt32(r[2]),
                    Slot = Convert.ToInt32(r[3]),
                    Equipped = Convert.ToBoolean(r[4]),
                    OwnerDbId = character
                }).ToList();
            return o;
        }

        // QA only (default off): PROJECT_DAWN_QA_START_GOLD gives a new vault row this much carried gold (there is no gold source in the game yet)
        public static long QaStartGold => long.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_START_GOLD"), out var g)
            && g > 0
            ? g
            : 0;

        public long GoldLimit => StorageRules.InventoryGoldLimit(Level);

        public void SaveGold(StorageTx t)
        {
            t.Exec("UPDATE " + StorageTx.T("CharacterStorage") + " SET Gold=@g,CargoGold=@c,CargoGrade=@cg,Cargo2Grade=@c2 WHERE PlayerDbId=@p",
                "@g", Gold, "@c", CargoGold, "@cg", CargoGrade, "@c2", Cargo2Grade, "@p", Character);
            t.Exec(
                "UPDATE " + StorageTx.T("AccountStorage") + " SET Gold=@g,Grade=@gr WHERE AccountDbId=@a",
                "@g",
                AccountGold,
                "@gr",
                AccountGrade,
                "@a",
                Account);
        }

        // the in-memory equipped flags win over the database (equip saves are queued, DbTransaction)
        public string Takeable(ItemDb row, ISet<int> equippedNow, bool accountVault = false)
        {
            if (row == null)
            {
                return "ItemMissing";
            }

            if (row.Equipped || (equippedNow != null && equippedNow.Contains(row.ItemDbId)))
            {
                return "Equipped";
            }

            return StorageRules.Storable(row.TemplateId, row.Slot, accountVault);
        }

        public void TakeFromInventory(StorageTx t, ItemDb row, int n)
        {
            row.Count -= n;

            if (row.Count <= 0)
            {
                t.Exec("DELETE FROM " + StorageTx.T("Item") + " WHERE ItemDbId=@i AND OwnerDbId=@p", "@i", row.ItemDbId, "@p", Character);
                Inventory.Remove(row);
                Change.Upserted.Remove(row.ItemDbId);
                Change.Removed.Add(row.ItemDbId);
            }
            else
            {
                t.Exec(
                    "UPDATE " + StorageTx.T("Item") + " SET Count=@c WHERE ItemDbId=@i AND OwnerDbId=@p",
                    "@c",
                    row.Count,
                    "@i",
                    row.ItemDbId,
                    "@p",
                    Character);
                Change.Upserted[row.ItemDbId] = row;
            }
        }

        // adds count units of template (a weapon's Count carries its reinforcement); false = no room (caller rolls back)
        public bool PutInInventory(StorageTx t, int template, int count)
        {
            if (count <= 0)
            {
                return false;
            }

            if (StorageRules.IsStackable(template, out int max))
            {
                foreach (var row in Inventory.Where(r => r.TemplateId == template
                    && !r.Equipped
                    && r.Slot >= 0
                    && r.Slot < Game.Inventory.Capacity
                    && r.Count < max)
                    .OrderBy(r => r.Slot))
                {
                    int put = Math.Min(count, max - row.Count);

                    if (put <= 0)
                    {
                        continue;
                    }

                    row.Count += put;
                    count -= put;
                    t.Exec(
                        "UPDATE " + StorageTx.T("Item") + " SET Count=@c WHERE ItemDbId=@i AND OwnerDbId=@p",
                        "@c",
                        row.Count,
                        "@i",
                        row.ItemDbId,
                        "@p",
                        Character);
                    Change.Upserted[row.ItemDbId] = row;

                    if (count == 0)
                    {
                        return true;
                    }
                }
            }

            while (count > 0)
            {
                int? slot = Game.Inventory.EmptySlot(Inventory.Select(r => r.Slot));

                if (slot == null)
                {
                    return false;
                }

                int put = StorageRules.IsStackable(template, out int m) ? Math.Min(count, m) : count;
                var row = new ItemDb { TemplateId = template, Count = put, Slot = slot.Value, Equipped = false, OwnerDbId = Character };
                row.ItemDbId = (int)t.Insert("INSERT INTO " + StorageTx.T("Item") + "(TemplateId,Count,Slot,Equipped,OwnerDbId) VALUES(@t,@c,@s,0,@p)",
                    "@t", template, "@c", put, "@s", slot.Value, "@p", Character);
                Inventory.Add(row);
                Change.Upserted[row.ItemDbId] = row;
                count -= put;
            }

            return true;
        }
    }

    public sealed class StorageRow
    {
        public long Id;
        public int Slot, TemplateId, Count, GearId;
    }

    public static class StorageService
    {
        public static S_Storage Execute(int account, int character, C_Storage request, ISet<int> equippedNow, out InventoryChange change)
        {
            change = null;
            var reply = new S_Storage { RequestId = request?.RequestId ?? 0, Action = request?.Action ?? 0 };

            if (request == null || request.Action < 0 || request.Action > 8)
            {
                reply.Result = "Invalid";
                return reply;
            }

            if (!StorageSchema.Ready)
            {
                reply.Result = "Unavailable";
                return reply;
            }

            InventoryChange changed = null;
            var result = StorageTx.Run(t =>
            {
                var o = StorageOwner.Begin(t, account, character);

                if (o == null)
                {
                    return (string)"Invalid";
                }

                string r = request.Action == 0 ? "Ok" : Act(t, o, request, equippedNow);

                if (r == "Ok" && request.Action != 0)
                {
                    o.SaveGold(t);
                }

                Fill(t, o, reply);

                if (r == "Ok")
                {
                    t.Commit();
                    changed = o.Change;
                }
                else if (request.Action == 0)
                {
                    t.Commit(); // the first open creates the owner rows
                }

                return r;
            });

            if (result != "Ok" && reply.Tabs.Count > 0 && request.Action != 0)
            {
                // the failed attempt's tabs were read inside the rolled-back transaction: read them again
                reply.Tabs.Clear();
                StorageTx.Run(t =>
                {
                    var o = StorageOwner.Begin(t, account, character);

                    if (o != null)
                    {
                        Fill(t, o, reply);
                    }

                    return 0;
                });
            }

            reply.Result = result;
            change = changed;
            return reply;
        }

        static string Act(StorageTx t, StorageOwner o, C_Storage q, ISet<int> equippedNow)
        {
            if (q.Count < 0) return "Invalid";
            switch (q.Action)
            {
                case 1: // Auto-place
                case 7: // Deposit into the specified slot
                    { // deposit an inventory item
                        string open = Opened(o, q.Kind);

                        if (open != null)
                        {
                            return open;
                        }

                        var row = o.Inventory.FirstOrDefault(r => r.ItemDbId == q.ItemDbId);
                        string why = o.Takeable(row, equippedNow, q.Kind == StorageRules.AccountVault);

                        if (why != null)
                        {
                            return why;
                        }

                        int n = Units(row.TemplateId, row.Count, q.Count);

                        if (n <= 0)
                        {
                            return "Invalid";
                        }

                        bool gear = DataManager.ItemDict[row.TemplateId] is WeaponData;
                        if (q.Action == 7 && q.Slot < 0) return "Invalid";
                        if (!PutInVault(t, o, q.Kind, row.TemplateId, n, gear ? row.ItemDbId : 0, q.Action == 7 ? q.Slot : -1))
                            return "StorageFull";

                        // Preserve the item identity referenced by the raid receipt, as in the auction escrow.
                        if (gear)
                        {
                            if (t.Exec("UPDATE " + StorageTx.T("Item") +
                                " SET OwnerDbId=NULL WHERE ItemDbId=@id AND OwnerDbId=@owner AND Equipped=0",
                                "@id", row.ItemDbId, "@owner", o.Character) != 1) return "ItemMissing";
                            o.Change.Removed.Add(row.ItemDbId);
                        }
                        else o.TakeFromInventory(t, row, n);
                        return "Ok";
                    }
                case 2:
                    { // withdraw to the inventory
                        string open = Opened(o, q.Kind);

                        if (open != null)
                        {
                            return open;
                        }

                        var row = VaultRows(t, o, q.Kind).FirstOrDefault(r => r.Slot == q.Slot);
                        if (row == null || (q.ItemDbId != 0 && q.ItemDbId != row.TemplateId))
                        {
                            return "ItemMissing";
                        }

                        int n = Units(row.TemplateId, row.Count, q.Count);

                        if (n <= 0)
                        {
                            return "Invalid";
                        }

                        TakeFromVault(t, row, n);

                        if (row.GearId != 0)
                        {
                            var slot = Inventory.EmptySlot(o.Inventory.Select(i => i.Slot));
                            if (!slot.HasValue) return "InventoryFull";
                            if (t.Exec("UPDATE " + StorageTx.T("Item") +
                                " SET OwnerDbId=@p,Slot=@s WHERE ItemDbId=@i AND OwnerDbId IS NULL AND Equipped=0 AND TemplateId=@t AND Count=@c",
                                "@p", o.Character, "@s", slot.Value, "@i", row.GearId, "@t", row.TemplateId, "@c", n) != 1)
                                return "ItemMissing";
                            o.Change.Upserted[row.GearId] = new ItemDb { ItemDbId = row.GearId, OwnerDbId = o.Character,
                                Slot = slot.Value, TemplateId = row.TemplateId, Count = n, Equipped = false };
                            return "Ok";
                        }
                        if (!o.PutInInventory(t, row.TemplateId, n))
                        {
                            return "InventoryFull";
                        }

                        return "Ok";
                    }
                case 3:
                    { // deposit gold
                        string open = Opened(o, q.Kind);

                        if (open != null)
                        {
                            return open;
                        }

                        if (q.Gold <= 0)
                        {
                            return "Invalid";
                        }

                        if (o.Gold < q.Gold)
                        {
                            return "Funds";
                        }

                        if (q.Kind == StorageRules.AccountVault)
                        {
                            if (!StorageRules.TryAdd(
                                o.AccountGold,
                                q.Gold,
                                StorageRules.AccountVaultGoldLimit(o.AccountGrade),
                                out long sum))
                            {
                                return "GoldLimit";
                            }

                            o.AccountGold = sum;
                        }
                        else
                        {
                            if (q.Kind != StorageRules.CharacterVault1)
                            {
                                return "Invalid"; // the gold box sits in 내금고 Ⅰ
                            }

                            if (!StorageRules.TryAdd(o.CargoGold, q.Gold, StorageRules.CharacterVaultGoldLimit(o.CargoGrade), out long sum))
                            {
                                return "GoldLimit";
                            }

                            o.CargoGold = sum;
                        }

                        o.Gold -= q.Gold;
                        return "Ok";
                    }
                case 4:
                    { // withdraw gold
                        string open = Opened(o, q.Kind);

                        if (open != null)
                        {
                            return open;
                        }

                        if (q.Gold <= 0)
                        {
                            return "Invalid";
                        }

                        if (q.Kind == StorageRules.AccountVault)
                        {
                            if (o.AccountGold < q.Gold)
                            {
                                return "Funds";
                            }
                        }
                        else if (q.Kind != StorageRules.CharacterVault1)
                        {
                            return "Invalid";
                        }
                        else if (o.CargoGold < q.Gold)
                        {
                            return "Funds";
                        }

                        if (!StorageRules.TryAdd(o.Gold, q.Gold, o.GoldLimit, out long sum))
                        {
                            return "GoldLimit";
                        }

                        if (q.Kind == StorageRules.AccountVault)
                        {
                            o.AccountGold -= q.Gold;
                        }
                        else
                        {
                            o.CargoGold -= q.Gold;
                        }

                        o.Gold = sum;
                        return "Ok";
                    }
                case 8: // Within a tab, Slot is the source and ToKind is the destination cell.
                    {
                        string open = Opened(o, q.Kind);
                        if (open != null) return open;
                        if (q.ToKind < 0 || q.ToKind >= Slots(o, q.Kind) || q.Slot == q.ToKind) return "Invalid";
                        var row = VaultRows(t, o, q.Kind).FirstOrDefault(r => r.Slot == q.Slot);
                        if (row == null || row.TemplateId != q.ItemDbId) return "ItemMissing";
                        int n = Units(row.TemplateId, row.Count, q.Count);
                        if (n <= 0) return "Invalid";
                        TakeFromVault(t, row, n);
                        return PutInVault(t, o, q.Kind, row.TemplateId, n, row.GearId, q.ToKind) ? "Ok" : "StorageFull";
                    }
                case 5:
                    { // move between vaults (UI/Cargo/MoveCargoRadioControl.xui "금고이동")
                        if (q.Kind == q.ToKind)
                        {
                            return "Invalid";
                        }

                        string open = Opened(o, q.Kind) ?? Opened(o, q.ToKind);

                        if (open != null)
                        {
                            return open;
                        }

                        var row = VaultRows(t, o, q.Kind).FirstOrDefault(r => r.Slot == q.Slot);

                        if (row == null)
                        {
                            return "ItemMissing";
                        }

                        int n = Units(row.TemplateId, row.Count, q.Count);

                        if (n <= 0)
                        {
                            return "Invalid";
                        }

                        if (q.ItemDbId != 0 && q.ItemDbId != row.TemplateId) return "ItemMissing";
                        if (q.ToKind != StorageRules.AccountVault && Server.Game.Object.PcWeaponCollection.IsCollection(row.TemplateId))
                            return "NotStorable";
                        TakeFromVault(t, row, n);
                        if (!PutInVault(t, o, q.ToKind, row.TemplateId, n, row.GearId))
                        {
                            return "StorageFull";
                        }

                        return "Ok";
                    }
                case 6: // Legacy clients may still request creation or paid expansion.
                    return "MaxGrade";
            }

            return "Invalid";
        }

        // count <= 0 = the whole row; a weapon / armour row moves whole (its Count carries the reinforcement)
        static int Units(int template, int have, int asked)
        {
            if (!StorageRules.IsStackable(template, out _))
            {
                return asked <= 0 || asked == have ? have : -1;
            }

            if (asked <= 0)
            {
                return have;
            }

            return asked <= have ? asked : -1;
        }

        static string Opened(StorageOwner o, int kind)
        {
            switch (kind)
            {
                case StorageRules.CharacterVault1:
                    return null;
                case StorageRules.CharacterVault2:
                    return o.Cargo2Grade >= 0 ? null : "NotOpened";
                case StorageRules.AccountVault:
                    return null;
            }

            return "Invalid";
        }

        static int OwnerKey(StorageOwner o, int kind) => kind == StorageRules.AccountVault ? o.Account : o.Character;

        static int Slots(
            StorageOwner o,
            int kind) => kind == StorageRules.CharacterVault1 ? StorageRules.CharacterVaultSlots(o.CargoGrade) :
            kind == StorageRules.CharacterVault2
                ? StorageRules.CharacterVault2Slots(o.Cargo2Grade)
                : StorageRules.AccountVaultSlots(o.AccountGrade);

        public static List<StorageRow> VaultRows(StorageTx t, StorageOwner o, int kind) =>
            t.Rows(
                "SELECT s.StorageItemId,s.Slot,s.TemplateId,s.Count,COALESCE(g.ItemDbId,0) FROM " + StorageTx.T("StorageItem") +
                " s LEFT JOIN " + StorageTx.T("StorageGear") + " g ON g.StorageItemId=s.StorageItemId WHERE s.Kind=@k AND s.OwnerKey=@o ORDER BY s.Slot",
                "@k",
                kind,
                "@o",
                OwnerKey(o, kind))
             .Select(r => new StorageRow
             {
                 Id = Convert.ToInt64(r[0]),
                 Slot = Convert.ToInt32(r[1]),
                 TemplateId = Convert.ToInt32(r[2]),
                 Count = Convert.ToInt32(r[3]),
                 GearId = Convert.ToInt32(r[4])
             }).ToList();

        static void TakeFromVault(StorageTx t, StorageRow row, int n)
        {
            if (row.Count - n <= 0)
            {
                t.Exec("DELETE FROM " + StorageTx.T("StorageItem") + " WHERE StorageItemId=@i", "@i", row.Id);
            }
            else
            {
                t.Exec("UPDATE " + StorageTx.T("StorageItem") + " SET Count=@c WHERE StorageItemId=@i", "@c", row.Count - n, "@i", row.Id);
            }
        }

        static bool PutInVault(StorageTx t, StorageOwner o, int kind, int template, int count, int gearId = 0, int target = -1)
        {
            var rows = VaultRows(t, o, kind);
            int slots = Slots(o, kind);
            if (target >= slots || target < -1) return false;
            if (target >= 0 && rows.Any(r => r.Slot == target && r.TemplateId != template)) return false;

            if (StorageRules.IsStackable(template, out int max))
            {
                foreach (var row in rows.Where(r => (target < 0 || r.Slot == target) && r.TemplateId == template && r.Count < max))
                {
                    int put = Math.Min(count, max - row.Count);

                    if (put <= 0)
                    {
                        continue;
                    }

                    t.Exec(
                        "UPDATE " + StorageTx.T("StorageItem") + " SET Count=@c WHERE StorageItemId=@i",
                        "@c",
                        row.Count + put,
                        "@i",
                        row.Id);
                    row.Count += put;
                    count -= put;

                    if (count == 0)
                    {
                        return true;
                    }
                }
            }

            var used = new HashSet<int>(rows.Select(r => r.Slot));

            while (count > 0)
            {
                int slot = target;
                if (slot >= 0 && used.Contains(slot)) return false;
                for (int s = 0; slot < 0 && s < slots; s++)
                {
                    if (!used.Contains(s))
                    {
                        slot = s;
                        break;
                    }
                }

                if (slot < 0)
                {
                    return false;
                }

                int put = StorageRules.IsStackable(template, out int m) ? Math.Min(count, m) : count;
                long id = t.Insert("INSERT INTO " + StorageTx.T("StorageItem") + "(Kind,OwnerKey,Slot,TemplateId,Count) VALUES(@k,@o,@s,@t,@c)",
                    "@k", kind, "@o", OwnerKey(o, kind), "@s", slot, "@t", template, "@c", put);
                if (gearId > 0)
                    t.Exec("INSERT INTO " + StorageTx.T("StorageGear") + "(StorageItemId,ItemDbId) VALUES(@s,@i)", "@s", id, "@i", gearId);
                used.Add(slot);
                count -= put;
            }

            return true;
        }

        public static StorageSlot Describe(int slot, int template, int count)
        {
            var s = new StorageSlot { Slot = slot, TemplateId = template, Count = count };

            if (DataManager.ItemDict.TryGetValue(template, out var d))
            {
                s.DisplayName = d.name ?? "";
                s.IconPath = d.iconPath ?? "";

                if (d is WeaponData)
                {
                    s.Reinforcement = Math.Clamp(count - 1, 0, DnfRaidDemo.RaidUpgradeTable.MaxStep);
                    s.Count = 1;

                    if (s.Reinforcement > 0)
                    {
                        s.DisplayName = "+" + s.Reinforcement + " " + s.DisplayName;
                    }
                }
            }

            return s;
        }

        static void Fill(StorageTx t, StorageOwner o, S_Storage reply)
        {
            reply.InventoryGold = o.Gold;
            reply.InventoryGoldLimit = o.GoldLimit;

            foreach (int kind in new[] { StorageRules.CharacterVault1, StorageRules.CharacterVault2, StorageRules.AccountVault })
            {
                var tab = new StorageTab { Kind = kind, Opened = Opened(o, kind) == null, Slots = Slots(o, kind) };

                switch (kind)
                {
                    case StorageRules.CharacterVault1:
                        tab.Grade = o.CargoGrade;
                        tab.Gold = o.CargoGold;
                        tab.GoldLimit = StorageRules.CharacterVaultGoldLimit(o.CargoGrade) >= int.MaxValue
                            ? -1
                            : StorageRules.CharacterVaultGoldLimit(o.CargoGrade);
                        tab.NextSlots = o.CargoGrade < StorageRules.CharacterVaultMaxGrade
                            ? StorageRules.CharacterVaultSlots(o.CargoGrade + 1)
                            : 0;
                        tab.NextGold = -1;
                        break;
                    case StorageRules.CharacterVault2:
                        tab.Grade = o.Cargo2Grade;
                        tab.GoldLimit = 0;
                        tab.NextSlots = o.Cargo2Grade < StorageRules.CharacterVault2MaxGrade
                            ? StorageRules.CharacterVault2Slots(Math.Max(0, o.Cargo2Grade + 1))
                            : 0;
                        tab.NextGold = -1;
                        break;
                    default:
                        tab.Grade = o.AccountGrade;
                        tab.Gold = o.AccountGold;
                        tab.GoldLimit = StorageRules.AccountVaultGoldLimit(o.AccountGrade);
                        tab.RequiredLevel = StorageRules.AccountVaultRequiredLevel;
                        tab.NextSlots = o.AccountGrade < StorageRules.AccountVaultMaxGrade
                            ? StorageRules.AccountVaultSlotTable[o.AccountGrade]
                            : 0;
                        tab.NextGold = StorageRules.AccountVaultNextGold(o.AccountGrade);
                        break;
                }

                if (tab.Opened)
                {
                    foreach (var r in VaultRows(t, o, kind))
                    {
                        tab.Items.Add(Describe(r.Slot, r.TemplateId, r.Count));
                    }
                }

                reply.Tabs.Add(tab);
            }
        }
    }
}
