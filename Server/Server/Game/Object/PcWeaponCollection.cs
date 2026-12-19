using System;
using System.Data;
using System.Linq;
using Google.Protobuf.Protocol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Server.Data;
using Server.DB;
namespace Server.Game.Object
{
    // PC equipment round 2 (2026-11-19): the collection holds PC weapons only (Tools/RegisterPcWeapons.py, TemplateId = PC .equ id).
    // Catalog supply is a normal owned SQL item. Client sends only template ID; stats and job
    // eligibility always come from the server's shipped data and authenticated character row.
    public static class PcWeaponCollection
    {
        public const int InventoryCapacity = Inventory.Capacity;

        public sealed class ClaimResult
        {
            public string Result;
            public ItemDb Item;
        }

        public static bool IsCollection(int template) => DataManager.ItemDict.TryGetValue(template, out var d)
            && d is WeaponData
            && d.collectionWeapon;

        public static bool Allows(ItemData data, int job) => DnfRaidDemo.RaidPcLoadout.Has((DnfRaidDemo.CharacterJob)job)
            && data.allowedJobMask != 0
            && (data.allowedJobMask & (1 << job)) != 0;

        public static ClaimResult ClaimStored(int account, int character, int template)
        {
            if (account <= 0 || character <= 0)
            {
                return new ClaimResult { Result = "SaveFailed" };
            }

            if (!IsCollection(template))
            {
                return new ClaimResult { Result = "InvalidWeapon" };
            }

            var definition = DataManager.ItemDict[template];
            using (var db = new AppDbContext())
            {
                db.Database.OpenConnection();
                using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
                using (var cmd = db.Database.GetDbConnection().CreateCommand())
                {
                    cmd.Transaction = tx.GetDbTransaction();
                    cmd.CommandTimeout = 10;
                    var who = cmd.CreateParameter();
                    who.ParameterName = "@character";
                    who.Value = character;
                    cmd.Parameters.Add(who);
                    var owner = cmd.CreateParameter();
                    owner.ParameterName = "@account";
                    owner.Value = account;
                    cmd.Parameters.Add(owner);
                    cmd.CommandText = DatabaseSettings.IsMySql
                        ? "SELECT Job FROM player WHERE PlayerDbId=@character AND AccountDbId=@account FOR UPDATE"
                        : "SELECT Job FROM dbo.Player WITH(UPDLOCK,HOLDLOCK) WHERE PlayerDbId=@character AND AccountDbId=@account";
                    var value = cmd.ExecuteScalar();

                    if (value == null || value == DBNull.Value)
                    {
                        return new ClaimResult { Result = "SaveFailed" };
                    }

                    if (!Allows(definition, Convert.ToInt32(value)))
                    {
                        return new ClaimResult { Result = "WrongJob" };
                    }

                    // Locking the owned character serializes claims even from separate processes/connections.
                    // Existing owned rows also survive reconnect and ambiguous client-side timeouts.
                    var rows = db.Items.Where(x => x.OwnerDbId == character).ToList();
                    var existing = rows.Where(x => x.TemplateId == template).OrderBy(x => x.ItemDbId).FirstOrDefault();

                    if (existing != null)
                    {
                        tx.Commit();
                        return new ClaimResult { Result = "AlreadyOwned", Item = existing };
                    }

                    int slot = Inventory.EmptySlot(rows.Select(x => x.Slot)) ?? -1;

                    if (slot < 0)
                    {
                        return new ClaimResult { Result = "InventoryFull" };
                    }

                    var item = new ItemDb { OwnerDbId = character, TemplateId = template, Count = 1, Slot = slot, Equipped = false };
                    db.Items.Add(item);
                    db.SaveChanges();
                    tx.Commit();
                    return new ClaimResult { Result = "Claimed", Item = item };
                }
            }
        }

        public static void Claim(ClientSession session, int template)
        {
            var p = session.MyPlayer;
            var room = p?.Room;
            Action<string, int> reply = (result, id) => session.Send(new S_ClaimWeapon
            {
                TemplateId = template,
                Result = result,
                ItemDbId = id
            });

            if (p == null
                || p.Session != session
                || session.AccountDbId <= 0
                || room == null
                || room.RoomType != RoomType.Town
                || session.IsTransferring
                || session.RaidMatchRequested)
            {
                reply("TownOnly", 0);
                return;
            }

            try
            {
                var result = ClaimStored(session.AccountDbId, p.PlayerDbId, template);

                if (result.Item != null)
                {
                    var item = Item.MakeItem(result.Item);

                    if (item == null)
                    {
                        reply("SaveFailed", 0);
                        return;
                    }

                    p.Inven.Items[item.ItemDbId] = item;
                    var added = new S_AddItem();
                    added.Items.Add(item.Info.Clone());
                    session.Send(added);
                }

                reply(result.Result, result.Item?.ItemDbId ?? 0);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[COLLECTION_CLAIM_FAILED] " + ex.GetType().Name);
                reply("SaveFailed", 0);
            }
        }
    }
}
