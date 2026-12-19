using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7: the local player's character (DNF Mobile: DNFMyCharacterView with its pre-moving twin). Here it is where the prediction / rollback
    // display shows up: the body is drawn from the personal visual pose (hit-stop hold of the own action, v118 predicted hits) instead of the plain
    // simulation state; the fields say by how much the shown action clock differs from the simulation this frame.
    public sealed class MyCharacterView : CharacterView
    {
        [SerializeField] float simActionTime;     // ActionElapsed of the simulation
        [SerializeField] float shownActionTime;   // ActionElapsed the body is drawn with (personal hit-stop hold)
        [SerializeField] bool holding;            // the personal hit-stop holds the action this frame

        public float SimActionTime
        {
            get
            {
                return simActionTime;
            }
        }

        public float ShownActionTime
        {
            get
            {
                return shownActionTime;
            }
        }

        public bool Holding
        {
            get
            {
                return holding;
            }
        }

        public void ShowPrediction(float simulation, float shown)
        {
            simActionTime = simulation;
            shownActionTime = shown;
            holding = Mathf.Abs(simulation - shown) > .0001f;
        }
    }
}
