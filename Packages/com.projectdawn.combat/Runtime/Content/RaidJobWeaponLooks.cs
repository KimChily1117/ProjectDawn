#nullable disable
namespace DnfRaidDemo
{
    // 2026-12-01 (user: equipping a weapon must change the look for every job): the three new jobs' weapon looks. The table
    //  (RaidJobWeaponLooks.Generated.cs, Tools/ImportJobWeaponLooks.py) maps an equipment weapon to the look code of the job's own
    //  [animation job] block in the weapon's .equ; the code is an option of the job's "weapon" wardrobe part
    //  (StreamingAssets/PlayableJobs/Avatars/<job>/catalog.json, server allow list Data/PlayableAvatarOptions.json).
    //  The Berserker and the Muse keep their own codes (WeaponData.appearanceWeapon); null = no provable look (the look stays as it is).
    public static partial class RaidJobWeaponLooks
    {
        public static string Look(CharacterJob job, int weaponId)
        {
            var map = job == CharacterJob.FemaleDarkTemplar
                ? DarkTemplar
                : job == CharacterJob.FemaleElementalist ? Elementalist : job == CharacterJob.FemaleNenMaster ? NenMaster : null;
            return map != null && map.TryGetValue(weaponId, out var code) ? code : null;
        }

        public static int Count(CharacterJob job) =>
         job == CharacterJob.FemaleDarkTemplar
             ? DarkTemplar.Count
             : job == CharacterJob.FemaleElementalist ? Elementalist.Count : job == CharacterJob.FemaleNenMaster ? NenMaster.Count : 0;
    }
}
