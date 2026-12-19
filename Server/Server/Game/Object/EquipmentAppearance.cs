using System;
using System.Linq;
using System.Collections.Generic;
using Server.Data;
namespace Server.Game.Object
{
    public static class EquipmentAppearance
    {
        public static WeaponData EquippedWeapon(Player player) => player.Inven.Items.Values.Where(x => x.Equipped)
         .Select(x => DataManager.ItemDict.TryGetValue(x.TemplateId, out var d) ? d : null).OfType<WeaponData>().FirstOrDefault();

        public static string Resolve(int job, string look, WeaponData weapon)
        {
            // PC equipment round 2 (user 2026-11-19 "장착하면 외형뿐 아니라 전투 수치도"): equipping a PC collection weapon sets the look's weapon
            //  part to that weapon's PC avatar code (appearanceWeapon); the avatar window can still choose another weapon look afterwards. A
            //  weapon without an imported avatar code (the Dawn 훈련용 items) leaves the look as it is.
            return weapon == null ? look : Server.Data.AppearanceCatalog.WithWeapon(job, look, WeaponCode(job, weapon)) ?? look;
        }

        // the weapon look code of a weapon for a job: Berserker / Muse = the item's PC avatar code (appearanceWeapon, unchanged); the three
        //  new jobs (2026-12-01) = the job's own [animation job] look of the .equ (DnfRaidDemo.RaidJobWeaponLooks, Tools/ImportJobWeaponLooks.py).
        //  The Dawn "개척자 무기" (909190010 + job, FarmShop) copies the job's default weapon, so it wears that weapon's look as before.
        public static string WeaponCode(int job, WeaponData weapon)
        {
            if (weapon == null)
            {
                return null;
            }

            if (job <= 1)
            {
                return weapon.appearanceWeapon;
            }

            int id = weapon.id == 909190010 + job ? PcLoadoutItems.DefaultWeapon(job) : weapon.id;
            return DnfRaidDemo.RaidJobWeaponLooks.Look((DnfRaidDemo.CharacterJob)job, id);
        }

    }
}
