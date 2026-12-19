using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Google.Protobuf.Protocol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Server.Data;
using Server.DB;
using DnfRaidDemo;

namespace Server.Game.Object
{
    public static class FarmShop
    {
        const int SpendingLedger = 909190000;
        // 2026-11-29: hidden row (slot = Inventory.Capacity, like the ledger) whose Count holds one bit per once-only product bought
        const int PurchaseRecord = 909190099;
        // 2026-11-30: a second hidden row for products 31..61 (ItemDb.Count is 32-bit)
        const int PurchaseRecord2 = 909190098;
        public const int EpicCoat = DnfRaidDemo.RaidPcLoadout.FarmEquipment.CoatId, EpicBoots = DnfRaidDemo.RaidPcLoadout.FarmEquipment.BootsId;
        // Display names of the PC equipment rows in Resources/PcEquipment/{berserker,muse}.json.
        static readonly Dictionary<int, string> PieceNames = new Dictionary<int, string>
        {
            [100051302] = "자연의 폭주 상의",
            [100051311] = "무리의 베테랑 상의",
            [100060132] = "택틱컬 커맨더 상의",
            [100061157] = "짙은 그림자를 입은 죽음 상의",
            [100070158] = "라이트니스 오토 상의",
            [100101185] = "자연의 폭주 하의",
            [100101194] = "무리의 베테랑 하의",
            [100110120] = "택틱컬 리더 하의",
            [100111127] = "짙은 그림자를 녹여내는 하의",
            [100120151] = "파이어니스 오토 하의",
            [100151126] = "자연의 폭주 어깨",
            [100151135] = "무리의 베테랑 투구",
            [100160087] = "택틱컬 오피서 어깨",
            [100161038] = "짙은 그림자가 드리운 얼굴",
            [100170142] = "블랙니스 오토 어깨",
            [100201098] = "자연의 폭주 벨트",
            [100201107] = "무리의 베테랑 벨트",
            [100210109] = "택틱컬 로드 벨트",
            [100211061] = "짙은 그림자를 자아내는 벨트",
            [100220137] = "아이니스 오토 벨트",
            [100251138] = "자연의 폭주 신발",
            [100251147] = "무리의 베테랑 신발",
            [100260111] = "택틱컬 치프 신발",
            [100261101] = "짙은 그림자의 걸음",
            [100270134] = "윈드니스 오토 신발",
            [100300213] = "이기의 조력자 - 쿠로",
            [100301815] = "짙은 그림자 속 목걸이 - 혈",
            [100301845] = "자연의 폭주 목걸이",
            [100301858] = "무리의 베테랑 목걸이",
            [100310528] = "냉정한 공주의 팔찌",
            [100310786] = "차가운 공주의 목걸이",
            [100312096] = "이기의 조력자 - 마테카",
            [100313518] = "짙은 그림자 속 팔찌 - 화",
            [100313548] = "자연의 폭주 팔찌",
            [100313561] = "무리의 베테랑 팔목 보호대",
            [100320591] = "싸늘한 공주의 반지",
            [100321955] = "이기의 조력자 - 네르베",
            [100323408] = "짙은 그림자 속 반지 - 독",
            [100323438] = "자연의 폭주 반지",
            [100323451] = "무리의 베테랑 반지",
            [100343176] = "이기의 조력자 - 로크",
            [100345953] = "짙은 그림자 속 보조장비 - 예",
            [100345983] = "자연의 폭주 보조장비",
            [100345996] = "무리의 베테랑 손도끼",
            [100352107] = "이기의 조력자 - 아그네스",
            [100354128] = "짙은 그림자 속 마법석 - 폭",
            [100354158] = "자연의 폭주 마법석",
            [100354171] = "무리의 베테랑 마법석",
            [100391006] = "짙은 그림자 속 귀걸이 - 전",
            [100391036] = "자연의 폭주 귀걸이",
            [100391049] = "무리의 베테랑 귀걸이",
        };

        public static void RegisterItems(Dictionary<int, ItemData> items)
        {
            foreach (var product in TownSupplyCatalog.Products)
            {
                items.Add(product.Template, new ConsumableData
                {
                    id = product.Template,
                    name = product.Name,
                    itemType = ItemType.Consumable,
                    maxCount = 999,
                    iconPath = RaidSupplyIcons.Of(product.Template)
                }); // 2026-11-30 original stackable icons (Tools/ImportSupplyIcons.py)
                if (product.Set == 0 || !items.TryGetValue(PcLoadoutItems.SetTokenBase + product.Set, out var token))
                {
                    continue;
                }

                foreach (int piece in RaidPcLoadout.PiecesOf(product.Set))
                {
                    if (items.ContainsKey(piece))
                    {
                        continue; // a piece shared by two products
                    }

                    string pieceName = PieceNames.TryGetValue(piece, out var known)
                        ? known
                        : RaidPcLoadout.ItemNames.TryGetValue(piece, out var original) ? original : piece.ToString();
                    items.Add(piece, new ArmorData
                    {
                        id = piece,
                        name = pieceName,
                        itemType = ItemType.Armor,
                        allowedJobMask = token.allowedJobMask,
                        iconPath = "PcEquipment/icons/" + piece,
                        level = RaidPcLoadout.ItemById(piece).Level,
                        rarity = 4
                    });
                }
            }

            for (int job = 0; job <= 4; job++)
            {
                if (!items.TryGetValue(PcLoadoutItems.DefaultWeapon(job), out var original) || !(original is WeaponData starter))
                {
                    continue;
                }

                int id = 909190010 + job;
                items.Add(id, new WeaponData
                {
                    id = id,
                    name = "개척자 무기",
                    itemType = ItemType.Weapon,
                    weaponType = starter.weaponType,
                    allowedJobMask = 1 << job,
                    appearanceWeapon = starter.appearanceWeapon,
                    weaponFamily = starter.weaponFamily,
                    iconPath = starter.iconPath,
                    damage = starter.damage + 8,
                    rarity = starter.rarity,
                    level = starter.level,
                    collectionWeapon = true
                });
            }

            // 2026-11-30: the Dawn coat / boots icons (catalog armours 100 / 101) -- they had none
            items.Add(
                EpicCoat,
                new ArmorData
                {
                    id = EpicCoat,
                    name = "개척자의 상의",
                    itemType = ItemType.Armor,
                    armorType = ArmorType.Armor,
                    defence = 12,
                    iconPath = items.TryGetValue(100, out var coat) ? coat.iconPath : null
                });
            items.Add(
                EpicBoots,
                new ArmorData
                {
                    id = EpicBoots,
                    name = "개척자의 장화",
                    itemType = ItemType.Armor,
                    armorType = ArmorType.Boots,
                    defence = 4,
                    moveSpeedPercent = 4,
                    iconPath = items.TryGetValue(101, out var boots) ? boots.iconPath : null
                });
        }

        // tests only (GoldTradeTests): a fixed reinforcement roll instead of the random one
        internal static Func<int, int> RollForTests;

        public static S_FarmShop Execute(Player player, int action, int product)
        {
            if (action < 0 || action > 2 || product < 0 || product >= TownSupplyCatalog.Products.Length)
            {
                return new S_FarmShop { Result = "Invalid" };
            }

            var session = player.Session;
            using (var db = new AppDbContext())
            {
                db.Database.OpenConnection();
                using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
                using (var cmd = db.Database.GetDbConnection().CreateCommand())
                {
                    cmd.Transaction = tx.GetDbTransaction();
                    var who = cmd.CreateParameter();
                    who.ParameterName = "@who";
                    who.Value = player.PlayerDbId;
                    cmd.Parameters.Add(who);
                    var account = cmd.CreateParameter();
                    account.ParameterName = "@account";
                    account.Value = session.AccountDbId;
                    cmd.Parameters.Add(account);
                    bool mysql = DatabaseSettings.IsMySql;
                    cmd.CommandText = mysql ? "SELECT Job FROM player WHERE PlayerDbId=@who AND AccountDbId=@account FOR UPDATE" :
                        "SELECT Job FROM dbo.Player WITH(UPDLOCK,HOLDLOCK) WHERE PlayerDbId=@who AND AccountDbId=@account";
                    var job = cmd.ExecuteScalar();

                    if (job == null || Convert.ToInt32(job) != player.Info.Job)
                    {
                        return new S_FarmShop { Result = "TownOnly" };
                    }

                    cmd.CommandText = mysql ? "SELECT COALESCE(SUM(Amount),0) FROM raidrewardgrant WHERE PlayerDbId=@who" :
                                            "SELECT COALESCE(SUM(CONVERT(bigint,Amount)),0) FROM dbo.RaidRewardGrant WHERE PlayerDbId=@who";
                    long earned = Convert.ToInt64(cmd.ExecuteScalar());
                    var rows = db.Items.Where(r => r.OwnerDbId == player.PlayerDbId).ToList();
                    var ledger = rows.SingleOrDefault(r => r.TemplateId == SpendingLedger);
                    var record = rows.SingleOrDefault(r => r.TemplateId == PurchaseRecord);
                    var record2 = rows.SingleOrDefault(r => r.TemplateId == PurchaseRecord2);

                    long Bought() => (long)(uint)(record?.Count ?? 0) | ((long)(uint)(record2?.Count ?? 0) << 31);

                    // Preserve pre-box balances. New credits are recorded only by the opening transaction.
                    long credit = rows.Any(r => r.TemplateId == PcLoadoutItems.LegacyStarterMark) ? 500L : 0L;
                    credit += rows.Where(r => r.TemplateId == PcLoadoutItems.StarterCredit).Sum(r => (long)r.Count);
                    long balance = Math.Max(0, credit + earned - (ledger?.Count ?? 0));
                    var response = new S_FarmShop { Tokens = balance, Result = "Ready", PurchasedMask = Bought() };

                    if (action == 0)
                    {
                        return response;
                    }

                    var offer = TownSupplyCatalog.Products[product];
                    var buyerJob = (CharacterJob)player.Info.Job;

                    if (!offer.Supports(buyerJob))
                    {
                        response.Result = "WrongJob";
                        return response;
                    }

                    int template = offer.Template;
                    var selected = rows.FirstOrDefault(r => r.TemplateId == template);
                    int[] setRewards = Array.Empty<int>();

                    if (offer.Set != 0)
                    {
                        var owned = new HashSet<int>(rows.Select(r => r.TemplateId));
                        setRewards = offer.SetContents(buyerJob).Concat(new[] { PcLoadoutItems.SetTokenBase + offer.Set })
                            .Where(id => !owned.Contains(id)).ToArray();

                        if (setRewards.Length == 0)
                        {
                            response.Result = "CollectionFull";
                            return response;
                        }

                        if (action == 1 && selected != null)
                        {
                            response.Result = "BoxOwned";
                            return response;
                        }
                    }

                    int nextWeapon = 0;
                    string reinforceResult = "Reinforced";

                    if (product == 1)
                    {
                        var owned = new HashSet<int>(rows.Select(r => r.TemplateId));
                        nextWeapon = DataManager.ItemDict.Values.OfType<WeaponData>()
                            .Where(w => w.collectionWeapon && (w.allowedJobMask & (1 << player.Info.Job)) != 0 && !owned.Contains(w.id))
                            .OrderByDescending(w => w.id == RaidPcLoadout.FarmEquipment.FirstWeaponId + player.Info.Job)
                            .ThenByDescending(w => w.damage).ThenBy(w => w.id).Select(w => w.id).FirstOrDefault();

                        if (nextWeapon == 0)
                        {
                            response.Result = "CollectionFull";
                            return response;
                        }
                    }

                    ItemDb Add(int id)
                    {
                        var slot = Inventory.EmptySlot(rows.Where(r => r.TemplateId != SpendingLedger).Select(r => r.Slot));

                        if (!slot.HasValue)
                        {
                            return null;
                        }

                        var item = new ItemDb { OwnerDbId = player.PlayerDbId, TemplateId = id, Count = 1, Slot = slot.Value };
                        db.Items.Add(item);
                        rows.Add(item);
                        return item;
                    }

                    if (action == 1)
                    {
                        int price = offer.Price;
                        bool once = TownSupplyCatalog.OncePerCharacter(product);

                        if (once && (Bought() & (1L << product)) != 0)
                        {
                            response.Result = "PurchasedOnce";
                            return response;
                        }

                        if (balance < price)
                        {
                            response.Result = "Funds";
                            return response;
                        }

                        if (selected != null && selected.Count >= 999)
                        {
                            response.Result = "InventoryFull";
                            return response;
                        }

                        if (selected == null)
                        {
                            if (Add(template) == null)
                            {
                                response.Result = "InventoryFull";
                                return response;
                            }
                        }
                        else
                        {
                            selected.Count++;
                        }

                        if (ledger == null)
                        {
                            db.Items.Add(new ItemDb
                            {
                                OwnerDbId = player.PlayerDbId,
                                TemplateId = SpendingLedger,
                                Count = price,
                                Slot = Inventory.Capacity
                            });
                        }
                        else
                        {
                            ledger.Count = checked(ledger.Count + price);
                        }

                        if (once)
                        {
                            if (product < 31)
                            {
                                if (record == null)
                                {
                                    record = new ItemDb
                                    {
                                        OwnerDbId = player.PlayerDbId,
                                        TemplateId = PurchaseRecord,
                                        Count = 0,
                                        Slot = Inventory.Capacity
                                    };
                                    db.Items.Add(record);
                                    rows.Add(record);
                                }

                                record.Count |= 1 << product;
                            }
                            else
                            {
                                if (record2 == null)
                                {
                                    record2 = new ItemDb
                                    {
                                        OwnerDbId = player.PlayerDbId,
                                        TemplateId = PurchaseRecord2,
                                        Count = 0,
                                        Slot = Inventory.Capacity
                                    };
                                    db.Items.Add(record2);
                                    rows.Add(record2);
                                }

                                record2.Count |= 1 << (product - 31);
                            }

                            response.PurchasedMask = Bought();
                        }

                        response.Tokens -= price;
                        response.Result = "Bought";
                    }
                    else
                    {
                        if (selected == null || selected.Count < 1)
                        {
                            response.Result = "Missing";
                            return response;
                        }

                        int[] rewards = setRewards;

                        if (product == 0)
                        {
                            rewards = new[] { EpicCoat, EpicBoots };
                        }

                        if (product == 1)
                        {
                            rewards = new[] { nextWeapon };
                        }

                        if (product == 2)
                        {
                            // 2026-11-30 (user: "확률 강화"): the original etc/upgrade.etc `normal` table (RaidUpgradeTable, Tools/ImportUpgradeTable.py):
                            //  success 1 - FailPer100000 / 100000; on failure kind 1/2 the weapon loses StepsLost steps (not below +0),
                            //  kind 3 breaks it (the row is removed; the job default weapon is equipped in its place). Column meaning 미확인.
                            var weapon = rows.FirstOrDefault(r => r.Equipped
                                && DataManager.ItemDict.TryGetValue(r.TemplateId, out var def)
                                && def is WeaponData);
                            int step = weapon == null ? 0 : Math.Max(1, weapon.Count) - 1;

                            if (weapon == null || step >= RaidUpgradeTable.MaxStep)
                            {
                                response.Result = "ReinforceUnavailable";
                                return response;
                            }

                            int roll = RollForTests != null
                                ? RollForTests(100000)
                                : System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000);

                            if (roll >= RaidUpgradeTable.FailPer100000[step])
                            {
                                weapon.Count = step + 2;
                                reinforceResult = "Reinforced";
                            }
                            else if (RaidUpgradeTable.FailKind[step] == 3)
                            {
                                // 2026-12-06: a raid-granted weapon row is referenced by RaidRewardGrant.EquipmentItemDbId (MySQL FK_Reward_Item):
                                //  clear that link first, as a sale does (GoldRules.ReleaseGrantLink); the receipt keeps EquipmentTemplate
                                cmd.CommandText = (mysql
                                    ? "UPDATE raidrewardgrant"
                                    : "UPDATE dbo.RaidRewardGrant") + " SET EquipmentItemDbId=NULL WHERE EquipmentItemDbId=@broken";
                                var broken = cmd.CreateParameter();
                                broken.ParameterName = "@broken";
                                broken.Value = weapon.ItemDbId;
                                cmd.Parameters.Add(broken);
                                cmd.ExecuteNonQuery();
                                db.Items.Remove(weapon);
                                rows.Remove(weapon);
                                reinforceResult = "ReinforceBroken";
                                int fallback = PcLoadoutItems.DefaultWeapon(player.Info.Job);
                                var spare = rows.FirstOrDefault(r => r.TemplateId == fallback);

                                if (spare == null && fallback != weapon.TemplateId)
                                {
                                    spare = Add(fallback);
                                }

                                if (spare != null)
                                {
                                    spare.Equipped = true;
                                }
                            }
                            else
                            {
                                weapon.Count = Math.Max(0, step - RaidUpgradeTable.StepsLost[step]) + 1;
                                reinforceResult = "ReinforceFailed";
                            }

                            response.ReinforceStep = weapon.Count - 1;
                        }

                        if (--selected.Count == 0)
                        {
                            db.Items.Remove(selected);
                            rows.Remove(selected);
                        }

                        foreach (int id in rewards)
                        {
                            if (Add(id) == null)
                            {
                                response.Result = "InventoryFull";
                                return response;
                            }
                        }

                        response.Result = product == 2 ? reinforceResult : "Opened";
                    }

                    db.SaveChanges();
                    tx.Commit();
                    var inventory = rows.Select(Item.MakeItem).Where(i => i != null).ToArray();
                    player.Inven.Items.Clear();

                    foreach (var item in inventory)
                    {
                        player.Inven.Add(item);
                    }

                    player.Inven.SendTo(session);
                    player.RefreshAdditionalStat();
                    session.Send(player.EquipmentStats());
                    return response;
                }
            }
        }
    }
}
