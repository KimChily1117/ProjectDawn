using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: the avatar of a character (DNF Mobile: SetCharacterAvatarPartsInfo + AddAvatarDNFAnimationView). Sits on the "Avatar" group
    // object; every avatar layer the body draws becomes one PartView child named after its original resource, in z order. The inspector shows
    // the AvatarLook being drawn: the look string, the layers, the parts hidden by the worn items, the weapon.
    [DisallowMultipleComponent]
    public sealed class AvatarRenderer : MonoBehaviour
    {
        [SerializeField] string look;
        [SerializeField] string weapon;
        [SerializeField] bool weaponReplaced;
        [SerializeField] bool bakedBody;
        [SerializeField] string[] hiddenParts = new string[0];
        [SerializeField] string[] layers = new string[0];

        AvatarLook shown;

        public AvatarLook Look
        {
            get
            {
                return shown;
            }
        }

        // only copies when the resolved look changes (the arrays are the AvatarLook's own: no per-frame allocation)
        public void Show(AvatarLook resolved)
        {
            if (ReferenceEquals(resolved, shown))
            {
                return;
            }

            shown = resolved;

            if (resolved == null)
            {
                look = null;
                layers = new string[0];
                hiddenParts = new string[0];
                return;
            }

            look = resolved.Look;
            weapon = resolved.WeaponCode;
            weaponReplaced = resolved.WeaponReplaced;
            bakedBody = resolved.Baked;
            hiddenParts = resolved.HiddenParts;
            layers = resolved.Layers;
        }
    }
}
