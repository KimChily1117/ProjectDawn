using ProjectDawn.App;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectDawn.UI
{
    // The three places in the frame where uGUI is drawn (phase 4.9, Docs/architecture/client-skeleton-20261204.md "4.9단계").
    public enum UiLayer
    {
        Hud = 0, Window = 1, Top = 2
    }

    // Phase 4.9 UI layer manager. Every uGUI canvas of the game hangs under one of three layer roots.
    // Why render textures: the world (phases 4.5-4.8 command-buffer passes) and the remaining IMGUI are drawn inside OnGUI, and Unity draws
    // OnGUI after every Screen Space Overlay canvas, so an overlay canvas would end up UNDER the world and the HUD. Instead each layer renders
    // with its own disabled camera into a screen-size render texture (LateUpdate, after the views updated), and the legacy OnGUI composites
    // the texture at the layer's place in the draw order (Composite): Hud right after the world, Window after the HUD and the IMGUI windows,
    // Top over everything except the original Esc menu. The layer textures hold premultiplied colour + coverage alpha (ProjectDawn/UiPremul),
    // so the composite is one Blend One OneMinusSrcAlpha full-screen quad per visible layer.
    // Scale: CanvasScaler ScaleWithScreenSize at the original UI space 1067 x 600 (800 x 600 + 16:9 sides), matched on height. Views anchor
    // to the screen edges as the original windows do, so 16:9 shows the full width (no 1280 x 800 pillarbox; that frame stays for IMGUI).
    [DefaultExecutionOrder(1000)]
    public sealed class UiManager : ManagerBase
    {
        // 2026-12-12: the original option "UI 크기" (UiOptionRules.CanvasHeight) changes the canvas height; ReferenceHeight is the CURRENT
        //  canvas height in UI units (600 = the original UI space fills the screen, as before). OriginalHeight stays the xui space.
        public const float OriginalWidth = 1067, OriginalHeight = 600;

        public static float ReferenceWidth
        {
            get; private set;
        } = OriginalWidth;

        public static float ReferenceHeight
        {
            get; private set;
        } = OriginalHeight;
        const int FirstUnityLayer = 24; // unnamed user layers 24..26, one per UiLayer (camera culling)
        const int LayerCount = 3;
        readonly Camera[] cameras = new Camera[LayerCount];
        readonly Canvas[] canvases = new Canvas[LayerCount];
        readonly RenderTexture[] targets = new RenderTexture[LayerCount];
        readonly bool[] rendered = new bool[LayerCount];
        readonly bool[] composited = new bool[LayerCount];
        Material composite;

        public Material GraphicMaterial
        {
            get; private set;
        }

        public Material AdditiveMaterial
        {
            get; private set;
        }

        public Font Font
        {
            get; private set;
        }

        public bool Ready
        {
            get; private set;
        }

        // IMGUI 제거 A단계 (2026-12-08): 레이어 카메라가 자기 텍스처를 그린 직후 불린다(LateUpdate). GameObject로 그리는 그림
        //  (캐릭터 선택 화면의 캐릭터 등)을 그 레이어 위, 다음 레이어 아래에 얹을 때 쓴다. 인자: 레이어, 그 레이어의 렌더 텍스처.
        public event System.Action<UiLayer, RenderTexture> LayerRendered;

        // 레이어 텍스처 (이번 프레임에 그려지지 않았으면 null일 수 있음)
        public RenderTexture LayerTarget(UiLayer layer)
        {
            return targets[(int)layer];
        }

        // Last frame's numbers for the [FPS] line: layers rendered, render ms.
        public int RenderedLayers
        {
            get; private set;
        }

        public override void Init(AppContext ctx)
        {
            var premul = Resources.Load<Shader>("Shaders/UiPremul");
            var additive = Resources.Load<Shader>("Shaders/UiAdditive");
            var comp = Resources.Load<Shader>("Shaders/UiComposite");

            if (premul == null || additive == null || comp == null)
            {
                Debug.LogError("[UI_LAYER] shaders missing (Resources/Shaders/Ui*.shader)");
                return;
            }

            GraphicMaterial = new Material(premul) { name = "UiPremul" };
            AdditiveMaterial = new Material(additive) { name = "UiAdditive" };
            composite = new Material(comp) { name = "UiComposite" };
            Font = Resources.Load<Font>("Fonts/DNFForgedBlade-Medium");

            for (int i = 0; i < LayerCount; i++)
            {
                BuildLayer(i);
            }

            Ready = true;
            Debug.Log("[UI_LAYER] start layers=3 reference=1067x600 composite=rendertexture");
        }

        void BuildLayer(int i)
        {
            var name = ((UiLayer)i).ToString();
            var camGo = new GameObject("UI camera " + name);
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0, 0, -10);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << (FirstUnityLayer + i);
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 20f;
            cam.useOcclusionCulling = false;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cameras[i] = cam;
            EnsureTarget(i);

            var canvasGo = new GameObject(
                "UI layer " + name,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.layer = FirstUnityLayer + i;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1;
            canvas.sortingOrder = i;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1;
            canvases[i] = canvas;
        }

        void EnsureTarget(int i)
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            var rt = targets[i];

            if (rt != null && rt.width == w && rt.height == h)
            {
                return;
            }

            if (rt != null)
            {
                cameras[i].targetTexture = null;
                rt.Release();
                Destroy(rt);
            }

            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                name = "UI layer " + (UiLayer)i,
                useMipMap = false,
                filterMode = FilterMode.Point
            };
            rt.Create();
            targets[i] = rt;
            cameras[i].targetTexture = rt; // the canvas sizes itself from this camera: always the screen size
        }

        // The root RectTransform of a layer: views parent their window / HUD roots here (stretched over the canvas).
        public RectTransform Root(UiLayer layer)
        {
            return (RectTransform)canvases[(int)layer].transform;
        }

        // 2026-12-12 "UI 크기": every layer's canvas becomes `height` UI units high (CanvasScaler still matches height, so the width follows the
        //  screen). Views anchored to the screen edges stay there; their pixels shrink as the canvas grows.
        public void SetCanvasHeight(float height)
        {
            height = Mathf.Max(1f, height);

            if (Mathf.Abs(height - ReferenceHeight) < .001f)
            {
                return;
            }

            ReferenceHeight = height;
            ReferenceWidth = OriginalWidth * height / OriginalHeight;

            for (int i = 0; i < LayerCount; i++)
            {
                if (canvases[i] != null)
                {
                    canvases[i].GetComponent<CanvasScaler>().referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
                }
            }

            Debug.Log("[UI_LAYER] canvas height=" + height.ToString("0.#") + " (UI 크기)");
        }

        // Puts a view's object tree on the layer's Unity layer (camera culling): call after building a view under Root(layer).
        public static void SetLayerRecursive(GameObject go, UiLayer layer)
        {
            int unityLayer = FirstUnityLayer + (int)layer;

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = unityLayer;
            }
        }

        // Puts a built view on a layer: Unity layer for the camera, and every graphic still on Unity's default UI material moves to the
        // layer material (the default UI blend writes alpha x alpha into the layer texture; UiPremul writes coverage).
        static readonly System.Collections.Generic.List<Graphic> graphicBuffer = new System.Collections.Generic.List<Graphic>();

        public void Adopt(GameObject go, UiLayer layer)
        {
            SetLayerRecursive(go, layer);
            go.GetComponentsInChildren(true, graphicBuffer);

            foreach (var g in graphicBuffer)
            {
                if (g.material == null || g.material == g.defaultMaterial || g.material == Canvas.GetDefaultCanvasMaterial())
                {
                    g.material = GraphicMaterial;
                }
            }

            graphicBuffer.Clear();
        }

        // The camera that renders a layer: screen point <-> layer conversions (RectTransformUtility) use it.
        public Camera LayerCamera(UiLayer layer)
        {
            return cameras[(int)layer];
        }

        // Event system for uGUI input (clicks on HUD menu buttons, windows). One per app.
        public void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindObjectOfType<EventSystem>() != null)
            {
                return;
            }

            var go = new GameObject("Dawn UI input", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(go);
        }

        bool HasContent(int i)
        {
            var t = canvases[i].transform;

            for (int c = 0; c < t.childCount; c++)
            {
                if (t.GetChild(c).gameObject.activeSelf)
                {
                    return true;
                }
            }

            return false;
        }

        void LateUpdate()
        {
            if (!Ready)
            {
                return;
            }

            bool any = false;

            for (int i = 0; i < LayerCount; i++)
            {
                rendered[i] = HasContent(i);
                any |= rendered[i];
                composited[i] = false;
            }

            RenderedLayers = 0;

            if (!any)
            {
                return;
            }

            Canvas.ForceUpdateCanvases(); // canvases normally rebuild after LateUpdate; the layer textures are rendered now
            for (int i = 0; i < LayerCount; i++)
            {
                if (!rendered[i])
                {
                    continue;
                }

                EnsureTarget(i);
                cameras[i].Render();
                RenderedLayers++;

                if (LayerRendered != null)
                {
                    LayerRendered((UiLayer)i, targets[i]);
                }
            }
        }

        // Called from OnGUI at the layer's place in the draw order. Repaint only; once per layer per frame.
        public void Composite(UiLayer layer)
        {
            int i = (int)layer;

            if (!Ready || !rendered[i] || composited[i] || Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            composited[i] = true;
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), targets[i], composite);
            GUI.matrix = saved;
        }

        // Screen pixel rect (y down, GUI convention) of a RectTransform under a UI layer: lets the IMGUI that is still drawn next to the
        // HUD (world-anchored parts, phase 5 items) line up with the uGUI layout.
        static readonly Vector3[] cornerBuffer = new Vector3[4];

        public Rect ScreenRect(RectTransform rect)
        {
            var corners = cornerBuffer;
            rect.GetWorldCorners(corners);
            var cam = cameras[0];

            for (int i = 0; i < LayerCount; i++)
            {
                if (rect.IsChildOf(canvases[i].transform))
                {
                    cam = cameras[i];
                }
            }

            Vector2 a = cam.WorldToScreenPoint(corners[0]), b = cam.WorldToScreenPoint(corners[2]);
            return new Rect(a.x, Screen.height - b.y, b.x - a.x, b.y - a.y);
        }

        public override void Shutdown()
        {
            for (int i = 0; i < LayerCount; i++)
            {
                if (targets[i] != null)
                {
                    targets[i].Release();
                    Destroy(targets[i]);
                    targets[i] = null;
                }
            }
        }
    }
}
