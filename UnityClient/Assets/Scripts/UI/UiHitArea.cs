using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectDawn.UI
{
    // IMGUI 제거 A단계 (2026-12-08): 보이지 않는 클릭 영역. IMGUI의 "GUI.Button(r, GUIContent.none, GUIStyle.none) + 마우스 위치로 hover 판정"을
    // uGUI로 옮긴 것. 같은 RectTransform에 투명 Image(raycastTarget)가 있어야 포인터 이벤트를 받는다.
    //  - Over: 지금 포인터가 위에 있는지 (hover 그림 판단용)
    //  - TakeClick: 지난 프레임 이후 들어온 왼쪽 클릭을 한 번 꺼내 간다 (clickCount: 더블클릭이면 2)
    public sealed class UiHitArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public bool Over;
        int pendingClicks;

        public void OnPointerEnter(PointerEventData e)
        {
            Over = true;
        }

        public void OnPointerExit(PointerEventData e)
        {
            Over = false;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                pendingClicks = Mathf.Max(pendingClicks, e.clickCount);
            }
        }

        // 0 = 클릭 없음, 1 = 클릭, 2 이상 = 더블클릭
        public int TakeClick()
        {
            int c = pendingClicks;
            pendingClicks = 0;
            return c;
        }

        void OnDisable()
        {
            Over = false;
            pendingClicks = 0;
        }
    }
}
