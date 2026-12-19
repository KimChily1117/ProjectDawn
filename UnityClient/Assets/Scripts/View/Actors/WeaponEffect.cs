using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: the weapon pictures of a character that are not avatar layers (DNF Mobile: AddWeaponEffect / SetWeaponEffectChangeWeapon) --
    // the Berserker's Blood Sword (replaces the avatar weapon for the action), the Frenzy sword, the Overkill sword. Sits on the "Weapon" group
    // object; the equipment's own effects (set options: 구원의 이기 gauge, 자연의 수호자 spell objects) are the sibling "Equipment effects" group.
    [DisallowMultipleComponent]
    public sealed class WeaponEffect : MonoBehaviour
    {
        [SerializeField] string effect;   // what the weapon group drew last ("blood sword", "frenzy", "overkill")
        public string Effect
        {
            get
            {
                return effect;
            }
        }

        public void Show(string what)
        {
            if (!ReferenceEquals(what, effect))
            {
                effect = what;
            }
        }
    }
}
