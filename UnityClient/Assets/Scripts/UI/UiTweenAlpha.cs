using UnityEngine;

namespace ProjectDawn.UI
{
    // Phase 4.9 tween parts in the DNF Mobile style (its own TweenAlpha / TweenScale / CloseTween components, no DOTween).
    // Fades a CanvasGroup between From and To. Time and curve are inspector values (new values, not original data: the PC original has no
    // window animation data; the default 0.2 s is the existing matching / warp portal window fade).
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UiTweenAlpha : MonoBehaviour
    {
        public float From = 0, To = 1, Duration = .2f;
        public AnimationCurve Curve = AnimationCurve.Linear(0, 0, 1, 1);
        public bool PlayOnEnable = true;
        CanvasGroup group;
        float started = -1;
        bool forward = true;
        System.Action done;

        public bool Playing
        {
            get
            {
                return started >= 0;
            }
        }

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
        }

        void OnEnable()
        {
            if (PlayOnEnable)
            {
                Play(true);
            }
        }

        public void Play(bool forwards, System.Action onDone = null)
        {
            if (group == null)
            {
                group = GetComponent<CanvasGroup>();
            }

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
            group.alpha = forward ? Mathf.LerpUnclamped(From, To, k) : Mathf.LerpUnclamped(To, From, k);
        }
    }
}
