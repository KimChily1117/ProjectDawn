using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectDawn.UI
{
    // 2026-12-06 Nabel board: a pointer target that reports presses of ANY button with the screen position (the board's slots are
    //  chosen with the left or the right button, as the IMGUI board did). The owner maps the position into its own space.
    public sealed class UiPointerArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action<PointerEventData> Down, Up;

        public void OnPointerDown(PointerEventData e)
        {
            if (Down != null)
            {
                Down(e);
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (Up != null)
            {
                Up(e);
            }
        }
    }
}
