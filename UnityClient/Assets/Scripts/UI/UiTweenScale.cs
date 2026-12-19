using UnityEngine;

namespace ProjectDawn.UI
{
    // Phase 4.9 tween part (DNF Mobile style TweenScale): scales a RectTransform between From and To. Default From = To = 1 (no scale):
    // the PC original has no open-scale data; set From in the inspector to try a pop-in.
    public sealed class UiTweenScale : MonoBehaviour
    {
        public Vector3 From = Vector3.one, To = Vector3.one;
        public float Duration = .2f;
        public AnimationCurve Curve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public bool PlayOnEnable = true;
        float started = -1;
        bool forward = true;
        System.Action done;

        void OnEnable()
        {
            if (PlayOnEnable)
            {
                Play(true);
            }
        }

        public void Play(bool forwards, System.Action onDone = null)
        {
            forward = forwards;
            done = onDone;
            started = Time.unscaledTime;
            Apply(0);
        }

        void Update()
        {
            if (started < 0)
            {
                return;
            }

            float t = Duration <= 0 ? 1 : Mathf.Clamp01((Time.unscaledTime - started) / Duration);
            Apply(t);

            if (t >= 1)
            {
                started = -1;
                var cb = done;
                done = null;

                if (cb != null)
                {
                    cb();
                }
            }
        }

        void Apply(float t)
        {
            float k = Curve != null ? Curve.Evaluate(t) : t;
            transform.localScale = forward ? Vector3.LerpUnclamped(From, To, k) : Vector3.LerpUnclamped(To, From, k);
        }
    }
}
