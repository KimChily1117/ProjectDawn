using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: a player character (DNF Mobile: DNFCharacterView). One prefab per job (Resources/Characters/Character_<job>.prefab, built by
    // Editor/CharacterPrefabBuilder.cs) carries this component and the group children: Avatar (AvatarRenderer), Weapon (WeaponEffect),
    // Job visual (the job's JobVisual), Shadow, Back / Front effects, Equipment effects, Status. The body frame comes from the original ANI
    // (DnfAnimator); the avatar parts from one AvatarLook (hide rules, wardrobe, weapon look resolved together).
    public class CharacterView : ActorView
    {
        [SerializeField] string job;
        [SerializeField] int playerId = -1;
        [SerializeField] string look;
        [SerializeField] DnfAnimator animator = new DnfAnimator();

        public AvatarRenderer Avatar
        {
            get; private set;
        }

        public WeaponEffect Weapon
        {
            get; private set;
        }

        public JobVisual JobVisual
        {
            get; private set;
        }

        public DnfAnimator Animator
        {
            get
            {
                return animator;
            }
        }

        public string Job
        {
            get
            {
                return job;
            }
        }

        public int PlayerId
        {
            get
            {
                return playerId;
            }
        }

        protected override void OnBound()
        {
            Avatar = GetComponentInChildren<AvatarRenderer>(true);
            Weapon = GetComponentInChildren<WeaponEffect>(true);
            JobVisual = GetComponentInChildren<JobVisual>(true);
        }

        protected override void OnBeginFrame()
        {
            if (JobVisual != null)
            {
                JobVisual.BeginFrame();
            }
        }

        internal void SetPlayer(int id, string jobKey)
        {
            playerId = id;
            job = jobKey;
        }

        // the look string drawn this frame (cached strings from the raid: no allocation)
        public void ShowLook(string drawnLook, AvatarLook resolved)
        {
            look = drawnLook;

            if (Avatar != null)
            {
                Avatar.Show(resolved);
            }
        }
    }
}
