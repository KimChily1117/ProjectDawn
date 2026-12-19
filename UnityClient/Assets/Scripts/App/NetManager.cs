using DnfRaidDemo;
using UnityEngine;

namespace ProjectDawn.App
{
    // Client skeleton phase 2: owns creation and disposal of the current RaidNetwork (Dawn transport or legacy UDP host / client).
    // RaidDemoApp still decides when to connect and keeps calling Poll / packet handling on Current in the same frame order
    // (threading, packet handling, prediction and Poll timing are unchanged). Phase 3 moves the connect decisions into the flow states.
    [DefaultExecutionOrder(-100)]
    public sealed class NetManager : ManagerBase
    {
        public RaidNetwork Current
        {
            get; private set;
        }

        public override void Init(AppContext ctx)
        {
        }

        // A fresh, unconnected network; the caller releases the previous one first (exactly as before the extraction).
        public RaidNetwork Create()
        {
            Current = new RaidNetwork();
            return Current;
        }

        // Dispose and forget the current network (idempotent).
        public void Release()
        {
            // Dispose first, forget afterwards: Dispose callbacks may still read the current network, as they could before.
            if (Current != null)
            {
                Current.Dispose();
            }

            Current = null;
        }

        public override void Shutdown()
        {
            Release();
        }
    }
}
