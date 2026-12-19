using System.Collections.Generic;
using System.Linq;
using Server.Data;
using Server.DB;
using Google.Protobuf.Protocol;
namespace Server.Game.Object
{
    // Set tokens are legacy ownership records. Only individual pieces are wearable.
    public static class PcLoadoutItems
    {
        public const int SetTokenBase = 900000000;
        static readonly int[] RetiredCreationWeapons = { 401000102, 406030091, 402000089 };

        public static int DefaultWeapon(int job) => DnfRaidDemo.RaidPcLoadout.DefaultWeapon((DnfRaidDemo.CharacterJob)job);
        public static int DefaultSetToken => SetTokenBase + DnfRaidDemo.RaidPcLoadout.DefaultSet;

        static bool Allows(ItemData d, int job) => d.allowedJobMask == 0 || (d.allowedJobMask & (1 << job)) != 0;

        public static bool IsSetToken(int template) => DataManager.ItemDict.TryGetValue(template, out var d)
            && d is ArmorData
            && d.pcSet > 0;

        // 2026-11-30: 0 = full set token, 1..3 = group-set token of that slot group, -1 = not a set token
        public static int TokenGroup(int template) => DataManager.ItemDict.TryGetValue(template, out var d)
            && d is ArmorData a
            && a.pcSet > 0
            ? a.pcSetGroup
            : -1;

        public static bool IsFullSetToken(int template) => TokenGroup(template) == 0;

        public static int[] SetTokens(int job) => DataManager.ItemDict.Values.Where(d => d is ArmorData && d.pcSet > 0 && Allows(d, job))
            .Select(d => d.id)
            .OrderBy(i => i)
            .ToArray();

        static bool UsableWeapon(int template, int job) => DataManager.ItemDict.TryGetValue(template, out var d)
            && d is WeaponData
            && Allows(d, job);

        // adds the missing rows / fixes the equipped flags on the character's tracked item rows; true when something changed (caller saves)
        // Old characters already received cubes, cards and a 500-token credit at login.
        public const int LegacyStarterMark = 909190097, StarterCardMark = 909190093;
        public const int StarterCredit = 909190095;

        // 2026-12-12 hp-regression: PROJECT_DAWN_QA_STARTER_BOX=1 (local QA server only, default OFF) -- see Ensure
        public static bool QaStarterBox = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_STARTER_BOX") == "1";

        public static bool Ensure(AppDbContext db, int playerDbId, int job, List<ItemDb> rows)
        {
            bool changed = false;

            ItemDb Add(int template, bool equipped)
            {
                int? slot = Inventory.EmptySlot(rows.Select(r => r.Slot));

                if (slot == null)
                {
                    return null;
                }

                var row = new ItemDb { OwnerDbId = playerDbId, TemplateId = template, Count = 1, Slot = slot.Value, Equipped = equipped };
                db.Items.Add(row);
                rows.Add(row);
                changed = true;
                return row;
            }

            if (!DataManager.ItemDict.ContainsKey(DefaultWeapon(job)))
            {
                return false; // data without the PC items (old test fixtures)
            }

            var weapon = rows.FirstOrDefault(r => r.TemplateId == DefaultWeapon(job)) ?? Add(DefaultWeapon(job), false);

            // 2026-11-30: the new jobs' Lv1 creation weapons are retired as the fighting weapon (default = the job's 서사시의 영웅담 epic,
            //  Tools/RegisterNewJobWeapons.py); a character still holding one equipped moves to the default weapon once.
            foreach (var old in rows.Where(r => r.Equipped && System.Array.IndexOf(RetiredCreationWeapons, r.TemplateId) >= 0))
            {
                old.Equipped = false;
                changed = true;
            }

            var equippedWeapons = rows.Where(r => r.Equipped
                && DataManager.ItemDict.TryGetValue(r.TemplateId, out var d)
                && d is WeaponData)
                .ToList();

            foreach (var w in equippedWeapons.Where(w => !UsableWeapon(w.TemplateId, job)))
            {
                w.Equipped = false;
                changed = true;
            }

            var valid = equippedWeapons.Where(w => UsableWeapon(w.TemplateId, job)).OrderBy(w => w.ItemDbId).ToList();

            foreach (var extra in valid.Skip(1))
            {
                extra.Equipped = false;
                changed = true;
            }

            // Keep an explicitly empty weapon slot empty on reconnect.
            if (valid.Count == 0 && weapon != null && (weapon.ItemDbId == 0 ||
                !rows.Any(r => r.TemplateId == DefaultSetToken)))
            {
                weapon.Equipped = true;
                changed = true;
            }

            // Element cards are independent of the new Seria box. Never seed cubes/tokens on login.
            if (!rows.Any(r => r.TemplateId == LegacyStarterMark || r.TemplateId == StarterCardMark)
                && DnfRaidDemo.RaidElementGrantData.Cards.Keys.All(DataManager.ItemDict.ContainsKey))
            {
                var ids = DnfRaidDemo.RaidElementGrantData.Cards.Keys;
                ItemDb Card(int id) => rows.FirstOrDefault(r => r.TemplateId == id && r.Slot >= 0 && r.Slot < Inventory.Capacity);
                int free = Inventory.Capacity - rows.Where(r => r.Slot >= 0 && r.Slot < Inventory.Capacity).Select(r => r.Slot).Distinct().Count();
                if (free >= ids.Count(id => Card(id) == null))
                {
                    foreach (int id in ids)
                    {
                        var card = Card(id);
                        if (card == null) Add(id, false).Count = WeaponElementEnchant.StarterCards;
                        else card.Count += WeaponElementEnchant.StarterCards;
                    }
                    var mark = new ItemDb { OwnerDbId = playerDbId, TemplateId = StarterCardMark, Count = 1, Slot = Inventory.Capacity };
                    db.Items.Add(mark);
                    rows.Add(mark);
                    changed = true;
                }
            }

            // 2026-12-12 hp-regression: since ea46fb7c a new character has 0 무색 큐브 조각 until it opens the Seria starter box, so every cube skill
            //  is refused by the server (RaidCubes.Ready) and the QA tool's fresh characters never damaged a boss. Server-only QA switch
            //  (default OFF, Run-Nabel4Trace sets it): grant the box contents once, exactly as GoldShopService.OpenStarter does (cubes + the credit row).
            if (QaStarterBox && !rows.Any(r => r.TemplateId == StarterCredit || r.TemplateId == LegacyStarterMark)
                && DnfRaidDemo.RaidGoldShop.StarterCubeIds.All(DataManager.ItemDict.ContainsKey))
            {
                foreach (int id in DnfRaidDemo.RaidGoldShop.StarterCubeIds)
                {
                    var cube = rows.FirstOrDefault(r => r.TemplateId == id && !r.Equipped && r.Slot >= 0 && r.Slot < Inventory.Capacity);
                    if (cube != null) cube.Count += DnfRaidDemo.RaidGoldShop.StarterCubes;
                    else if (Add(id, false) is ItemDb row) row.Count = DnfRaidDemo.RaidGoldShop.StarterCubes;
                }

                var credit = new ItemDb { OwnerDbId = playerDbId, TemplateId = StarterCredit, Count = DnfRaidDemo.RaidGoldShop.StarterTokens, Slot = Inventory.Capacity };
                db.Items.Add(credit);
                rows.Add(credit);
                changed = true;
            }

            if (!IsSetToken(DefaultSetToken)) return changed;
            var marker = rows.FirstOrDefault(r => r.TemplateId == DefaultSetToken);
            var legacy = rows.Where(r => r.Equipped && IsSetToken(r.TemplateId)).OrderBy(r => r.ItemDbId).ToList();
            if (marker == null)
            {
                marker = Add(DefaultSetToken, !legacy.Any(r => IsFullSetToken(r.TemplateId)));
                if (marker == null) return changed;
                if (marker.Equipped) legacy.Add(marker);
            }
            if (legacy.Count == 0) return changed;

            // Migrate once. Do not duplicate owned pieces or refill slots after a player takes them off.
            var wanted = new Dictionary<string, int>();
            foreach (var token in legacy.OrderBy(r => TokenGroup(r.TemplateId)))
            {
                if (!DataManager.ItemDict.TryGetValue(token.TemplateId, out var def) || !Allows(def, job)) continue;
                foreach (int id in DnfRaidDemo.RaidPcLoadout.PiecesOf(token.TemplateId - SetTokenBase) ?? System.Array.Empty<int>())
                {
                    string slot = DnfRaidDemo.RaidPcLoadout.EquipmentSlot(id);
                    if (slot != null && DataManager.ItemDict.ContainsKey(id)) wanted[slot] = id;
                }
            }
            if (wanted.Count == 0) return changed;
            int needed = wanted.Values.Count(id => !rows.Any(r => r.TemplateId == id));
            if (needed > Inventory.Capacity - rows.Count(r => r.Slot >= 0 && r.Slot < Inventory.Capacity))
                return changed;
            foreach (var token in legacy) token.Equipped = false;
            foreach (var r in rows.Where(r => r.Equipped))
            {
                string slot = DnfRaidDemo.RaidPcLoadout.EquipmentSlot(r.TemplateId);
                if (slot != null && wanted.ContainsKey(slot))
                {
                    if (r.TemplateId == FarmShop.EpicCoat || r.TemplateId == FarmShop.EpicBoots) wanted.Remove(slot);
                    else r.Equipped = false;
                }
            }
            foreach (int id in wanted.Values)
            {
                var piece = rows.FirstOrDefault(r => r.TemplateId == id) ?? Add(id, false);
                if (piece == null) throw new System.InvalidOperationException("Equipment migration needs inventory space");
                piece.Equipped = true;
            }
            return true;
        }

        public static List<Server.Game.Item> ReplacedBy(Server.Game.Item item, IEnumerable<Server.Game.Item> inventory)
        {
            var off = new List<Server.Game.Item>();

            if (item == null)
            {
                return off;
            }

            if (IsSetToken(item.TemplateId)) return off;
            string slot = DnfRaidDemo.RaidPcLoadout.EquipmentSlot(item.TemplateId);
            foreach (var other in inventory)
            {
                if (other == null || !other.Equipped || other.ItemDbId == item.ItemDbId ||
                    other.ItemType != item.ItemType || IsSetToken(other.TemplateId)) continue;
                if (item.ItemType == ItemType.Weapon) { off.Add(other); continue; }
                if (item.ItemType != ItemType.Armor) continue;
                string otherSlot = DnfRaidDemo.RaidPcLoadout.EquipmentSlot(other.TemplateId);
                if (slot != null ? slot == otherSlot : otherSlot == null &&
                    ((Armor)other).ArmorType == ((Armor)item).ArmorType) off.Add(other);
            }

            return off;
        }

        public static int EquippedSet(Player p) => EquippedSet(p.Inven.Items.Values);

        public static int EquippedSet(IEnumerable<Server.Game.Item> items)
        {
            int full = 0, armor = 0, accessory = 0, special = 0;
            var parts = new DnfRaidDemo.RaidPcLoadout.EquippedParts();
            bool individual = false;

            foreach (var item in items)
            {
                if (item.TemplateId == DefaultSetToken) individual = true;
                if (item.Equipped && item.ItemType == ItemType.Armor && !IsSetToken(item.TemplateId))
                {
                    parts.Put(item.TemplateId);
                    individual = true;
                }
                if (!item.Equipped || !DataManager.ItemDict.TryGetValue(item.TemplateId, out var d) || !(d is ArmorData a) || a.pcSet <= 0)
                {
                    continue;
                }

                switch (a.pcSetGroup)
                {
                    case 0:
                        full = a.pcSet;
                        break;
                    case 1:
                        armor = a.pcSet;
                        break;
                    case 2:
                        accessory = a.pcSet;
                        break;
                    case 3:
                        special = a.pcSet;
                        break;
                }
            }

            if (armor == 0 && accessory == 0 && special == 0)
            {
                return full == 0 && individual ? parts.SetId() : full;
            }

            return DnfRaidDemo.RaidPcLoadout.Pack(full != 0 ? full : DnfRaidDemo.RaidPcLoadout.DefaultSet, armor, accessory, special);
        }

        public static int EquippedWeapon(Player p)
        {
            foreach (var item in p.Inven.Items.Values)
            {
                if (item.Equipped && item.ItemType == Google.Protobuf.Protocol.ItemType.Weapon)
                {
                    return item.TemplateId;
                }
            }

            return 0;
        }
    }
}
