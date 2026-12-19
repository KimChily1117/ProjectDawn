using System;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.DB;
namespace Server.Game.Object
{
    public static class IntegrationEquipment
    {
        public static void Equip(Player player, C_EquipItem request)
        {
            if (player == null
                || request == null
                || player.Session.IsTransferring
                || player.Session.RaidMatchRequested
                || player.Room?.RoomType != RoomType.Town)
            {
                return;
            }

            var item = player.Inven.Get(request.ItemDbId);

            if (item != null && request.Equipped && WeaponElementEnchant.IsCard(item.TemplateId))
            {
                WeaponElementEnchant.Use(player, item); // 2026-12-11 속성부여 card (bag click)
                return;
            }

            if (item == null || item.ItemType == ItemType.Consumable)
            {
                return;
            }

            // Tokens are collection records, never a wearable item.
            if (PcLoadoutItems.IsSetToken(item.TemplateId) || item.Equipped == request.Equipped)
                return;
            if (item.ItemType == ItemType.Armor && player.Inven.Items.Values.Any(i =>
                i.Equipped && PcLoadoutItems.IsSetToken(i.TemplateId)))
            {
                // Legacy migration needs inventory space before it can commit.
                player.Inven.SendTo(player.Session);
                return;
            }

            if (request.Equipped
                && Server.Data.DataManager.ItemDict.TryGetValue(item.TemplateId, out var definition)
                && definition.allowedJobMask != 0
                && (definition.allowedJobMask & (1 << player.Info.Job)) == 0)
            {
                return;
            }

            try
            {
                using (var db = new AppDbContext())
                using (var tx = db.Database.BeginTransaction())
                {
                    var owned = db.Items.Where(x => x.OwnerDbId == player.PlayerDbId).ToList();
                    var row = owned.SingleOrDefault(x => x.ItemDbId == item.ItemDbId);

                    if (row == null)
                    {
                        return;
                    }

                    var changed = new System.Collections.Generic.List<Server.Game.Item>();

                    // 2026-12-01: set tokens only replace the token of their own group (PcLoadoutItems.ReplacedBy). Before, every token (armorType
                    //  None) took every other token off, so an armour group set + accessory group set + special group set could not be worn together.
                    if (request.Equipped)
                    {
                        foreach (var other in PcLoadoutItems.ReplacedBy(item, player.Inven.Items.Values))
                        {
                            var otherRow = owned.SingleOrDefault(x => x.ItemDbId == other.ItemDbId);

                            if (otherRow == null)
                            {
                                return;
                            }

                            otherRow.Equipped = false;
                            changed.Add(other);
                        }
                    }

                    row.Equipped = request.Equipped;
                    var character = db.Players.Single(x => x.PlayerDbId == player.PlayerDbId
                        && x.AccountDbId == player.Session.AccountDbId);
                    var weapon = owned.Where(x => x.Equipped)
                        .Select(x => Server.Data.DataManager.ItemDict.TryGetValue(x.TemplateId, out var d) ? d : null)
                        .OfType<Server.Data.WeaponData>()
                        .FirstOrDefault();
                    character.Appearance = EquipmentAppearance.Resolve(player.Info.Job, character.Appearance, weapon);
                    db.SaveChanges();
                    tx.Commit();
                    player.Info.Appearance = character.Appearance ?? "";

                    foreach (var other in changed)
                    {
                        other.Equipped = false;
                        player.Session.Send(new S_EquipItem { ItemDbId = other.ItemDbId, Equipped = false });
                    }

                    item.Equipped = request.Equipped;
                    player.RefreshAdditionalStat();
                    player.Session.Send(new S_EquipItem { ItemDbId = item.ItemDbId, Equipped = item.Equipped });
                    player.Session.Send(player.EquipmentStats());
                    player.Room.Broadcast(new S_Appearance { PlayerId = player.Id, Look = player.Info.Appearance });
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("[EQUIPMENT][SAVE_FAILED] " + e.GetType().Name);
                player.Inven.SendTo(player.Session);
            }
        }
    }
}
