using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: the job's special states (decision 1 of the character view design: one common CharacterView, the job difference only here).
    // Sits on the "Job visual" group object of the job's prefab; the pictures of the state are its PartView children. The raid names the state
    // it draws (constant strings) so the inspector shows what is up this frame.
    public abstract class JobVisual : MonoBehaviour
    {
        [SerializeField] string state;       // the job state drawn this frame ("" = none)
        bool shown;

        public string State
        {
            get
            {
                return state;
            }
        }

        public abstract string JobKey
        {
            get;
        }

        public void Show(string name)
        {
            shown = true;

            if (!ReferenceEquals(state, name))
            {
                state = name;
            }
        }

        // called when the character starts a frame: a state not drawn in the previous frame is cleared
        public void BeginFrame()
        {
            if (!shown && !string.IsNullOrEmpty(state))
            {
                state = "";
            }

            shown = false;
        }
    }
}
