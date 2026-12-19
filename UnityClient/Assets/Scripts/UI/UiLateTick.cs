using System;
using UnityEngine;

namespace ProjectDawn.UI
{
    // 2026-12-06 phase 4.9 follow-up 5: a LateUpdate callback for uGUI views whose owner has no LateUpdate hook of its own in this work
    //  stream (the Esc menu / channel / character info views of RaidDemoApp: their update runs here instead of in RaidDemoApp.LateUpdate,
    //  which another work stream owns). Runs before UiManager (execution order 1000) renders the layers, like RaidDemoApp.UpdateUiViews.
    [DefaultExecutionOrder(900)]
    public sealed class UiLateTick : MonoBehaviour
    {
        public Action Tick;

        void LateUpdate()
        {
            if (Tick != null)
            {
                Tick();
            }
        }
    }
}
