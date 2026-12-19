using UnityEngine;

namespace ProjectDawn.App
{
    // Client skeleton phase 2: common parent of the Boot.unity managers.
    // Managers must not look each other up in Awake; AppRoot calls Init in a fixed order
    // (Audio, Asset, Net, Scene) and Shutdown in reverse order.
    public abstract class ManagerBase : MonoBehaviour
    {
        public abstract void Init(AppContext ctx);

        public virtual void Shutdown()
        {
        }
    }
}
