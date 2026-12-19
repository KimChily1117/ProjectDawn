using System.Collections.Generic;

namespace ProjectDawn.View
{
    // Phase 4.7: one resolved avatar (DNF Mobile: SetCharacterAvatarPartsInfo). The look string of a player -- worn parts, the wardrobe choice and the
    // equipment's weapon look (the 구원의 이기 open swaps the weapon part) -- resolved ONCE with the original [hide equipment] / [hide layer] /
    // [expand ani] rules into the ordered layer list the body is drawn with. The raid builds it (RaidDemoApp.AvatarLook.cs, per job catalog) and
    // caches it per look string; the drawing code and the AvatarRenderer both read this one object.
    public sealed class AvatarLook
    {
        public readonly string Job;
        public readonly string Look;
        public readonly string[] Layers;         // original resource of each drawn layer, back to front (z order)
        public readonly int[] LayerZ;
        public readonly string[] HiddenParts;    // parts a worn item hides ([hide equipment])
        public readonly string WeaponCode;       // the weapon part of the look ("" = none / the job default)
        public readonly bool WeaponReplaced;     // an [ani equiped type] block of the skin replaces the weapon
        public readonly int ExpandLayers;        // layers added by the skin's [expand ani]
        public readonly bool Baked;              // no catalog layers: the job's baked default body is drawn

        public AvatarLook(
            string job,
            string look,
            IList<string> layers,
            IList<int> z,
            ICollection<string> hidden,
            string weapon,
            bool weaponReplaced,
            int expand,
            bool baked)
        {
            Job = job;
            Look = look;
            Layers = new string[layers != null ? layers.Count : 0];
            LayerZ = new int[Layers.Length];

            for (int i = 0; i < Layers.Length; i++)
            {
                Layers[i] = layers[i];
                LayerZ[i] = z[i];
            }

            HiddenParts = new string[hidden != null ? hidden.Count : 0];

            if (hidden != null)
            {
                hidden.CopyTo(HiddenParts, 0);
            }

            System.Array.Sort(HiddenParts, System.StringComparer.Ordinal);
            WeaponCode = weapon ?? "";
            WeaponReplaced = weaponReplaced;
            ExpandLayers = expand;
            Baked = baked;
        }
    }
}
