using UnityEngine;

namespace ProjectDawn.UI
{
    // Phase 4.9 window open / close animation (DNF Mobile HasOpenAnimation / CloseTween / OnEndOpenAnimation style): Open() activates the
    // window and plays its UiTweenAlpha / UiTweenScale forwards, Close() plays them backwards and deactivates the window at the end.
    // Shared by every uGUI window (warp portal now; vault / mailbox after 4.9).
    public sealed class UiWindowAnim : MonoBehaviour
    {
        public bool Closing
        {
            get; private set;
        }

        public void Open()
        {
            Closing = false;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true); // OnEnable plays the tweens
            }
            else
            {
                var a = GetComponent<UiTweenAlpha>();

                if (a != null)
                {
                    a.Play(true);
                }

                var s = GetComponent<UiTweenScale>();

                if (s != null)
                {
                    s.Play(true);
                }
            }
        }

        public void Close(System.Action closed = null)
        {
            if (!gameObject.activeSelf || Closing)
            {
                return;
            }

            Closing = true;
            var alpha = GetComponent<UiTweenAlpha>();
            var scale = GetComponent<UiTweenScale>();
            System.Action finish = () =>
            {
                Closing = false;
                gameObject.SetActive(false);

                if (closed != null)
                {
                    closed();
                }
            };

            if (scale != null)
            {
                scale.Play(false);
            }

            if (alpha != null)
            {
                alpha.Play(false, finish);
            }
            else
            {
                finish();
            }
        }

        // Adds the default tween set (alpha 0.2 s, scale off) to a window root.
        public static UiWindowAnim Attach(GameObject window)
        {
            if (window.GetComponent<CanvasGroup>() == null)
            {
                window.AddComponent<CanvasGroup>();
            }

            if (window.GetComponent<UiTweenAlpha>() == null)
            {
                window.AddComponent<UiTweenAlpha>();
            }

            if (window.GetComponent<UiTweenScale>() == null)
            {
                window.AddComponent<UiTweenScale>();
            }

            var anim = window.GetComponent<UiWindowAnim>();
            return anim != null ? anim : window.AddComponent<UiWindowAnim>();
        }
    }
}
