using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.DB;
using Server.Data;
using Server.Game.Storage;

namespace Server.Game.Object
{
    // 2026-12-11 (user: "속성부여가 없는거라면 만들자"): the original 속성부여 is a weapon enchant with a card whose [enchant table] has
    //  [elemental property] (화 10149207 / 수 10149204 / 암 10149203 / 명속성 부여 10149208, RaidElementGrant.Generated.cs). Using a card
    //  from the bag (the bag's equip click, C_EquipItem) spends one and writes the element to a hidden per-character row (one enchant,
    //  a new card replaces it, as an original re-enchant). The raid start copies it to PlayerState.ElEnchant (RaidSimulation.Elements.cs).
    //  PROJECT RULES: the enchant follows the character (whatever weapon it fights with; the project has one fighting weapon per job), and
    //  the starter pack hands out StarterCards of each. 미확인: the card icons (MonsterCard_icon.img frames do not decode in our reader).
    public static class WeaponElementEnchant
    {
        public const int Mark = 909190096, StarterCards = 10;

        // 2026-12-11 (user: "큐브를 사용해서 무기속성부여하는 방법도 있어"): a coloured cube piece used from the bag grants its element.
        //  Colour -> element from the original 105 ring options (appendage/equipment/105lv_equipment/newrandomoption/ring:
        //  299_change_red_cube 3035 + 300_cubeskilluse_fireattack_up, 301 blue 3036 water, 303 white 3034 light, 305 black 3033 dark).
        //  The count spent per use (CubeCost) is a PROJECT RULE (no original cube-enchant recipe found in the live data).
        public const int CubeCost = 1;
        public static readonly Dictionary<int, int> CubeElements = new Dictionary<int, int> { [3035] = 0, [3036] = 1, [3033] = 2, [3034] = 3 };

        public static void Register(Dictionary<int, ItemData> items)
        {
            foreach (var c in DnfRaidDemo.RaidElementGrantData.Cards.Values)
            {
                if (!items.ContainsKey(c.Id))
                {
                    items.Add(c.Id, new ConsumableData
                    {
                        id = c.Id,
                        name = c.Name,
                        itemType = ItemType.Consumable,
                        maxCount = 9999999,
                        iconPath = c.Icon,
                        rarity = c.Rarity
                    });
                }
            }
        }

        public static bool IsCard(int template) => DnfRaidDemo.RaidElementGrantData.Cards.ContainsKey(template) || CubeElements.ContainsKey(template);

        internal static int[] PartyElements(int[] ids)
        {
            try
            {
                using (var db = new AppDbContext())
                {
                    var rows = db.Items.Where(x => x.OwnerDbId.HasValue && ids.Contains(x.OwnerDbId.Value) && x.TemplateId == Mark)
                        .Select(x => new { x.OwnerDbId, x.Count }).ToList();
                    return ids.Select(id => {
                        int v = rows.FirstOrDefault(x => x.OwnerDbId == id)?.Count ?? 0;
                        return v > 0 && v <= 4 ? v - 1 : -1;
                    }).ToArray();
                }
            }
            catch (Exception)
            {
                return ids.Select(ElementOf).ToArray();
            }
        }

        // -1 = none
        public static int ElementOf(int playerDbId)
        {
            try
            {
                using (var db = new AppDbContext())
                {
                    int v = db.Items.Where(x => x.OwnerDbId == playerDbId && x.TemplateId == Mark).Select(x => x.Count).FirstOrDefault();
                    return v > 0 && v <= 4 ? v - 1 : -1;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("[ELEMENT_ENCHANT][READ_FAILED] " + e.GetType().Name);
                return -1;
            }
        }

        public static void Use(Player player, Item item)
        {
            int element, cost;

            if (DnfRaidDemo.RaidElementGrantData.Cards.TryGetValue(item.TemplateId, out var card))
            {
                element = card.Element;
                cost = 1;
            }
            else if (CubeElements.TryGetValue(item.TemplateId, out element))
            {
                cost = CubeCost;
            }
            else
            {
                return;
            }

            try
            {
                var change = new InventoryChange();

                using (var db = new AppDbContext())
                using (var tx = db.Database.BeginTransaction())
                {
                    var row = db.Items.SingleOrDefault(x => x.OwnerDbId == player.PlayerDbId && x.ItemDbId == item.ItemDbId);

                    if (row == null || row.Count < cost)
                    {
                        return;
                    }

                    var mark = db.Items.FirstOrDefault(x => x.OwnerDbId == player.PlayerDbId && x.TemplateId == Mark);

                    if (mark == null)
                    {
                        db.Items.Add(new ItemDb { OwnerDbId = player.PlayerDbId, TemplateId = Mark, Count = element + 1, Slot = Inventory.Capacity });
                    }
                    else
                    {
                        mark.Count = element + 1;
                    }

                    row.Count -= cost;

                    if (row.Count <= 0)
                    {
                        db.Items.Remove(row);
                        change.Removed.Add(row.ItemDbId);
                    }
                    else
                    {
                        change.Upserted[row.ItemDbId] = row;
                    }

                    db.SaveChanges();
                    tx.Commit();
                }

                player.Session.SendInventoryAfter(player, change);
                Console.WriteLine("[ELEMENT_ENCHANT] Player=" + player.PlayerDbId + " Item=" + item.TemplateId + " Element=" + element);
            }
            catch (Exception e)
            {
                Console.WriteLine("[ELEMENT_ENCHANT][SAVE_FAILED] " + e.GetType().Name);
                player.Inven.SendTo(player.Session);
            }
        }
    }
}
