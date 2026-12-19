using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectDawn.UI
{
    // 2026-12-06 phase 4.9 follow-up 3: an item / skill cell of a uGUI window (inventory slots and bag cells, skill tree cells): hover in /
    //  out (tooltips), clicks with the mouse button and click count (right click / double click = equip, as the IMGUI windows did),
    //  wheel (scrolling the grid it belongs to), drag start / end (skills onto HUD slots). Needs a raycast target graphic on the object.
    public sealed class UiSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IScrollHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        public int Index;
        public Action<int, bool> Hovered;            // index, in / out
        public Action<int, int, int> Clicked;        // index, button (0 left, 1 right), click count
        public Action<int, float> Scrolled;          // index, wheel delta (+ up)
        public Action<int> DragStarted, DragEnded;
        public Action<int, UiSlot> Dropped;
        bool dragging;

        public bool Over
        {
            get; private set;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            Over = true;

            if (Hovered != null)
            {
                Hovered(Index, true);
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            Over = false;

            if (Hovered != null)
            {
                Hovered(Index, false);
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (Clicked != null)
            {
                Clicked(
                    Index,
                    e.button == PointerEventData.InputButton.Right ? 1 : e.button == PointerEventData.InputButton.Middle ? 2 : 0,
                    e.clickCount);
            }
        }

        public void OnScroll(PointerEventData e)
        {
            if (Scrolled != null)
            {
                Scrolled(Index, e.scrollDelta.y);
            }
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && DragStarted != null)
            {
                dragging = true;
                e.eligibleForClick = false;
                DragStarted(Index);
            }
        }

        public void OnDrag(PointerEventData e)
        {
        }

        public void OnDrop(PointerEventData e)
        {
            if (Dropped == null || e.button != PointerEventData.InputButton.Left || !e.pointerDrag) return;
            var source = e.pointerDrag.GetComponent<UiSlot>();
            if (source != null && source.dragging) Dropped(Index, source);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false;
            if (e.button == PointerEventData.InputButton.Left && DragEnded != null)
            {
                DragEnded(Index);
            }
        }

        void OnDisable()
        {
            if (dragging && Dropped != null) DragEnded?.Invoke(Index);
            dragging = false;
            if (Over && Hovered != null)
            {
                Hovered(Index, false);
            }

            Over = false;
        }
    }
}
