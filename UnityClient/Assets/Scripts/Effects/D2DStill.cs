using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // Presentation only. A retry or late join has no armed frame and must not replay an old transition.
    internal sealed class D2DStill : MonoBehaviour
    {
        public delegate bool Source(out int phase, out int arrivalTick, out float ms, out float duration);
        public Source Feed;
        static D2DStill instance;
        public static bool CoversScreen => instance != null && instance.opaque && instance.image != null &&
            instance.image.isActiveAndEnabled && instance.image.texture != null;

        RawImage image;
        Material veil;
        RenderTexture snapshot;
        bool opaque, ready;
        int capturedPhase, generation, arrival;
        float armedAt, shownAt, progress;
        static readonly int Progress = Shader.PropertyToID("_Progress");
        static readonly int FinalPhase = Shader.PropertyToID("_FinalPhase");

        public static D2DStill Get()
        {
            if (instance == null)
            {
                var go = new GameObject("Dungeon transition");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<D2DStill>();
            }
            return instance;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var go = new GameObject("Outgoing frame", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            image = go.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            var rt = image.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            image.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
            Shader shader = null;
#if UNITY_EDITOR
            shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Effects/PhaseVeil.shader");
#else
            string path = Path.Combine(Application.streamingAssetsPath, "phase-veil.bundle");
            var bundle = File.Exists(path) ? AssetBundle.LoadFromFile(path) : null;
            if (bundle != null)
            {
                shader = bundle.LoadAsset<Shader>("Assets/Effects/PhaseVeil.shader");
                bundle.Unload(false);
            }
#endif
            if (shader != null && shader.isSupported)
            {
                veil = new Material(shader);
                image.material = veil;
            }
            else Debug.LogWarning("[D2D_STILL] Using simple fade");
        }

        IEnumerator Capture(int ticket)
        {
            yield return new WaitForEndOfFrame();
            if (ticket != generation || snapshot == null || image.enabled) yield break;
            ScreenCapture.CaptureScreenshotIntoRenderTexture(snapshot);
            ready = true;
        }

        void Free()
        {
            generation++;
            ready = opaque = false;
            capturedPhase = arrival = 0;
            progress = 0;
            if (image != null)
            {
                image.enabled = false;
                image.texture = null;
            }
            if (snapshot == null) return;
            snapshot.Release();
            Destroy(snapshot);
            snapshot = null;
        }

        void LateUpdate()
        {
            if (image == null) Build();
            if (Feed == null || !Feed(out int phase, out int key, out float ms, out float duration))
            {
                if (snapshot != null) Free();
                return;
            }
            if (capturedPhase != 0 && capturedPhase != phase) Free();
            if (key == 0)
            {
                if (snapshot != null) return;
                capturedPhase = phase;
                armedAt = Time.unscaledTime;
                snapshot = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32)
                    { name = "Outgoing dungeon", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                snapshot.Create();
                StartCoroutine(Capture(++generation));
                return;
            }
            if (!ready || snapshot == null) return;
            if (arrival == 0)
            {
                if (Time.captureFramerate == 0 && Time.unscaledTime - armedAt > 2f) { Free(); return; }
                arrival = key;
                shownAt = Time.unscaledTime;
                image.texture = snapshot;
                if (veil != null) veil.SetFloat(FinalPhase, phase == 3 ? 1f : 0f);
                Debug.Log($"[D2D_STILL] phase={phase} durationMs={duration} shader={veil != null}");
            }
            if (arrival != key) { Free(); return; }
            // Let rendering progress between snapshots and avoid a frozen overlay after a network stall.
            // Offline film capture may spend longer writing a frame than the simulated time it represents.
            float elapsed = Time.captureFramerate > 0 ? ms : Mathf.Max(ms, (Time.unscaledTime - shownAt) * 1000f);
            progress = Mathf.Max(progress, elapsed / duration);
            if (progress >= 1f) { Free(); return; }
            opaque = progress < .38f;
            if (veil != null) veil.SetFloat(Progress, progress);
            else image.color = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, 1f, progress)));
            image.enabled = true;
        }

        void OnDisable() { Free(); }
        void OnDestroy()
        {
            Free();
            if (veil != null) Destroy(veil);
            if (instance == this) instance = null;
        }
    }
}
