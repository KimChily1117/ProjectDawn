using System;
using System.Collections.Generic;
using ProjectDawn.App;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-05 warp portal (user: "오른쪽 문 포털로 들어가되 버튼을 세로로 선택하거나하되 레이드 스프라이트가있을거야", then: it is the
    // original "워프포탈" window). The Seria room's right-door portal (FlowGate lobby) opens this uGUI window instead of the old IMGUI chooser.
    // txt_explain <20::hc_WarpGate_9>, vertical list of ui/warpgate/warpgatebutton.xui buttons 244x45 at (16, 52 + 48 n) in clip_area
    // (16,52) 244x371). Pixels: Resources/WarpPortal atlas page from Tools/ImportWarpPortal.py. Clicking a button runs the existing
    // server-confirmed SelectTownDestination. Not built: btn_edit (gear = list edit mode with btn_save / btn_cancel / drag areas), the
    // engine-default CNVScroll bar (its pieces are not in the xui; two entries fit the clip area).
    public sealed partial class RaidDemoApp
    {
        // One button per destination. etc/warpgatebuttonlist.cos has no Bakal / Nabel list; names / tooltips are the string table's own
        // warp portal entries (String/Etc.kor.str bakal_warp_portal_name_0 / tooltip_0, artificial_warp_portal_name_0 / tooltip_0), the
        // banners are composed from original pixels (WarpPortal.img #49 frame + Raidchannel.img #18 Bakal / #30 Nabel face, Tools/ImportWarpPortal.py).
        struct WarpPortalEntry
        {
            public int Content;
            public string Banner, Name, Tooltip;
        }
        static readonly WarpPortalEntry[] WarpPortalEntries = {
   new WarpPortalEntry { Content = 1, Banner = "bakal", Name = "바칼 공격대", Tooltip = "바칼 공격대 채널로 이동합니다." },
   new WarpPortalEntry { Content = 2, Banner = "nabel", Name = "나벨 : 무지의 악", Tooltip = "나벨 : 무지의 악 채널로 이동합니다." },
   // 2026-12-08 Hendon Myre: the original etc/warpgatebuttonlist.cos buttons of town 39 with their own banners and strings
   //  (warp_portal_name_6 / 4 / 3, warp_portal_tooltip_6 / 4 / 3; WarpPortal.img #25 / #3 / #9), arrivals in HendonTown.Generated.cs
   new WarpPortalEntry { Content = 10, Banner = "hendon_upgrade", Name = "장비 업그레이드", Tooltip = "장비 가공 시스템 앞으로 이동 합니다.\n장비 강화및 업그레이드 등 장비 가공 시스템을 이용할 수 있습니다." },
   new WarpPortalEntry { Content = 11, Banner = "hendon_bar", Name = "달빛 주점 뒷골목", Tooltip = "달빛 주점 앞으로 이동 합니다.\n달빛 주점내의 캐릭터 배치,스크린샷 모드 등을 이용할 수 있습니다." },
   new WarpPortalEntry { Content = 12, Banner = "hendon_training", Name = "수련의 방", Tooltip = "수련의 방 앞으로 이동 합니다.(비활성화 불가능)\n풍진의 수련의 방에서 캐릭터의 스킬을 확인할 수 있습니다." },
   // 2026-12-11 (user: "입장은 배너 하나 만들지뭐."): 아름골 / 빛의 마을 (VillageOfLightTown.WarpContent). No original warp entry exists for it:
   //  name = <6::name_ForestOfAwakening> "깨어난 숲" (the town's door label), banner composed like Bakal / Nabel from the town's arrival cutscene
   //  Map/CutScene/VillageOfLight.img #0 (Tools/ImportWarpPortal.py); tooltip = PROJECT RULE in the Hendon tooltips' wording with the original
   //  town name <14::ForestOfAwakening_town> "아름골".
   new WarpPortalEntry { Content = VillageOfLightTown.WarpContent, Banner = "villageoflight", Name = "깨어난 숲", Tooltip = "아름골로 이동 합니다.\n깨어난 숲 (극) 대기실에서 공격대를 생성할 수 있습니다." },
  };
        // warpgatebutton.xui: Up / Over / Down colour 246,226,200, isOutLine, ButtonFontOffset (12,-3), DownImgOffset (0,1)
        static readonly Color WarpPortalButtonText = new Color32(246, 226, 200, 255);
        static readonly Color WarpPortalExplain = new Color32(219, 165, 0, 255); // txt_explain TextColor
        static readonly Color WarpPortalTitle = new Color(.95f, .84f, .54f);     // the project's OriginalChrome title colour
        static readonly Color WarpPortalTipText = new Color(
            .82f,
            .8f,
            .74f);    // the project's original tooltip body colour (PiDrawTooltip)
        const float WarpPortalTitleBar = 25; // engine-drawn title bar above the xui body (windowcommon #12, 24 px, as OriginalChrome)
        const float WarpPortalW = 290, WarpPortalH = 415;

        GameObject warpPortalRoot;
        CanvasGroup warpPortalGroup;
        RectTransform warpPortalCanvasRect, warpPortalTip;
        Text warpPortalTipText;
        Vector2? warpPortalTipPin; // QA capture: a screen point standing in for the mouse (the auto run's mouse is elsewhere)
        readonly List<RectTransform> warpPortalButtons = new List<RectTransform>();
        float warpPortalOpenedAt;
        bool warpPortalAutoOpened, warpPortalAutoCaptured;
        float warpPortalAutoAt;

        static Texture2D warpPortalPage;
        static Dictionary<string, WarpPortalPiece> warpPortalPieces;

        [Serializable]
        class WarpPortalPiece
        {
            public string name;
            public int x, y, w, h, ox, oy;
            [NonSerialized] public UnityEngine.Sprite sprite;
        }

        [Serializable]
        class WarpPortalAtlasIndex
        {
            public int width, height;
            public WarpPortalPiece[] pieces;
        }

        bool WarpPortalWanted => townDestinationOpen && flowMode && AtTown && !flowPublic && !pauseMenu;

        // Called every frame (Update): builds the window when the portal opened it, removes it when it closes or the town is left.
        void SyncWarpPortal()
        {
            bool want = WarpPortalWanted;

            if (!want)
            {
                if (warpPortalRoot != null)
                {
                    CloseWarpPortalView();
                }

                return;
            }

            if (warpPortalRoot == null && !BuildWarpPortal())
            {
                townDestinationOpen = false;
                return;
            }

            if (warpPortalCamera == null)
            {
                warpPortalGroup.alpha = Mathf.Clamp01((Time.realtimeSinceStartup - warpPortalOpenedAt) / .2f); // no UI layers (editor checks): manual 0.2 s fade
            }

            warpPortalGroup.interactable = !flowBusy;

            if (warpPortalTip != null && warpPortalTip.gameObject.activeSelf)
            {
                PlaceWarpPortalTip();
            }
        }

        static bool LoadWarpPortalAtlas()
        {
            if (warpPortalPieces != null)
            {
                return warpPortalPage != null;
            }

            warpPortalPieces = new Dictionary<string, WarpPortalPiece>();
            warpPortalPage = AssetManager.LoadUiTexture("WarpPortal/warpportal_atlas");
            var index = AssetManager.LoadUiText("WarpPortal/warpportal_atlas");

            if (warpPortalPage == null || index == null)
            {
                Debug.LogError("[WARP_PORTAL] atlas missing (Tools/ImportWarpPortal.py)");
                return false;
            }

            var data = JsonUtility.FromJson<WarpPortalAtlasIndex>(index.text);

            foreach (var p in data.pieces)
            {
                // nine-patch borders: NinePatch_Resource #83 area 2..30 x 2..31 (xui), ToolTip #7 4 px (avatarinventooltip.xui)
                var border = p.name == "back" ? new Vector4(2, 2, 2, 2) : p.name == "tooltip" ? new Vector4(4, 4, 4, 4) : Vector4.zero;
                p.sprite = UnityEngine.Sprite.Create(
                    warpPortalPage,
                    new Rect(p.x, p.y, p.w, p.h),
                    new Vector2(0, 1),
                    100,
                    0,
                    SpriteMeshType.FullRect,
                    border);
                p.sprite.name = "WarpPortal_" + p.name;
                warpPortalPieces[p.name] = p;
            }

            return true;
        }

        Camera warpPortalCamera; // the Window layer camera (null = stand-alone overlay canvas, editor checks without AppRoot)
        bool BuildWarpPortal()
        {
            if (!LoadWarpPortalAtlas())
            {
                return false;
            }

            var layers = UiLayers;

            if (layers != null)
            {
                // Phase 4.9: the window hangs under the Window UI layer (UiManager: canvas 1067 x 600 height match, composited over the HUD and the
                //  IMGUI windows) and opens with the shared window tween (UiWindowAnim: alpha 0.2 s, the same fade as before).
                layers.EnsureEventSystem();
                warpPortalRoot = new GameObject("Dawn warp portal", typeof(RectTransform), typeof(CanvasGroup));
                var rootRect = (RectTransform)warpPortalRoot.transform;
                rootRect.SetParent(layers.Root(ProjectDawn.UI.UiLayer.Window), false);
                rootRect.anchorMin = Vector2.zero;
                rootRect.anchorMax = Vector2.one;
                rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
                warpPortalCamera = layers.LayerCamera(ProjectDawn.UI.UiLayer.Window);
            }
            else
            {
                if (FindObjectOfType<EventSystem>() == null)
                {
                    new GameObject("Dawn UI input", typeof(EventSystem), typeof(StandaloneInputModule));
                }

                warpPortalRoot = new GameObject(
                    "Dawn warp portal",
                    typeof(Canvas),
                    typeof(CanvasScaler),
                    typeof(GraphicRaycaster),
                    typeof(CanvasGroup));
                var canvas = warpPortalRoot.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 6;
                var scaler = warpPortalRoot.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                // original UI space: 600 px high (800x600 UI, 1067x600 at 16:9 like the other original windows), height match on any aspect
                scaler.referenceResolution = new Vector2(1067, 600);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 1;
                warpPortalCamera = null;
            }

            warpPortalGroup = warpPortalRoot.GetComponent<CanvasGroup>();
            warpPortalGroup.alpha = 0;
            warpPortalCanvasRect = (RectTransform)warpPortalRoot.transform;

            // POPUPWINDOW HAlign CENTER / VAlign MIDDLE, AlignOffset (-2,-1)
            var window = new GameObject("WarpGateVer2", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            window.SetParent(warpPortalRoot.transform, false);
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
            window.sizeDelta = new Vector2(WarpPortalW, WarpPortalH + WarpPortalTitleBar);
            window.anchoredPosition = new Vector2(-2, 1);
            window.GetComponent<Image>().color = Color.clear; // raycast block for the whole window
            BuildWarpPortalChrome(window);

            // xui body, below the title bar
            var body = new GameObject("body", typeof(RectTransform)).GetComponent<RectTransform>();
            body.SetParent(window, false);
            WarpPortalPlace(body, 0, WarpPortalTitleBar, WarpPortalW, WarpPortalH);
            WarpPortalSliced(body, "back", 10, 5, 276, 60);  // img_back
            WarpPortalImage(body, "header", 21, 4);          // WarpPortal.img #0
            var explain = WarpPortalText(
                body,
                "txt_explain",
                29,
                14,
                195,
                28,
                12,
                WarpPortalExplain,
                TextAnchor.MiddleCenter,
                false); // sortType 1, vertical 1
            explain.text = "이동할 장소를 선택하세요"; // <20::hc_WarpGate_9>

            // clip_area (16,52) 244x371 with the buttons; mouse wheel scrolls when the list is longer than the area
            var clip = new GameObject(
                "clip_area",
                typeof(RectTransform),
                typeof(RectMask2D),
                typeof(Image),
                typeof(ScrollRect)).GetComponent<RectTransform>();
            clip.SetParent(body, false);
            WarpPortalPlace(clip, 16, 52, 244, WarpPortalH - 52 - 6);
            clip.GetComponent<Image>().color = Color.clear;
            var content = new GameObject("btn_gruop", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(clip, false);
            WarpPortalPlace(content, 0, 0, 244, 48 * WarpPortalEntries.Length);
            var scroll = clip.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48;

            for (int i = 0; i < WarpPortalEntries.Length; i++)
            {
                var entry = WarpPortalEntries[i];
                var button = new GameObject("btn_warpgate_" + i, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                button.SetParent(content, false);
                WarpPortalPlace(button, 0, 48 * i, 244, 45);
                button.GetComponent<Image>().color = Color.clear; // raycast target over the whole 244x45 button
                warpPortalButtons.Add(button);
                var face = new GameObject("face", typeof(RectTransform)).GetComponent<RectTransform>();
                face.SetParent(button, false);
                WarpPortalPlace(face, 0, 0, 244, 45);
                var banner = WarpPortalImage(face, entry.Banner, 0, 0);
                // ButtonName: font_deco_1_medium (DNFForgedBlade-Medium), left at x 12, vertically centred then 3 px up
                WarpPortalText(face, "name", 12, -3, 244 - 12, 45, 13, WarpPortalButtonText, TextAnchor.MiddleLeft, true).text = entry.Name;
                var view = button.gameObject.AddComponent<WarpPortalButton>();
                int index = i;
                view.Face = face;
                view.Banner = banner;
                view.Up = warpPortalPieces[entry.Banner].sprite;
                view.Over = warpPortalPieces[entry.Banner + "_over"].sprite; // <banner>_over: original hover glow
                view.Hovered = over => ShowWarpPortalTip(over ? WarpPortalEntries[index].Tooltip : null);
                view.Clicked = () => PickWarpPortal(WarpPortalEntries[index].Content);
            }

            BuildWarpPortalTip();

            if (layers != null)
            {
                layers.Adopt(warpPortalRoot, ProjectDawn.UI.UiLayer.Window);
                ProjectDawn.UI.UiWindowAnim.Attach(warpPortalRoot).Open();
            }

            warpPortalOpenedAt = Time.realtimeSinceStartup;
            FlowRecord("WarpPortalOpened destinations=" + WarpPortalEntries.Length);
            return true;
        }

        // The POPUPWINDOW frame + title bar + close button are engine-drawn: the same windowcommon pieces as the project's OriginalChrome
        // (#0..#8 nine-slice with 10 px corners, #12 title bar 24 px at (1,1), title label, #42 / #43 cross at (w-20, 7)).
        void BuildWarpPortalChrome(RectTransform window)
        {
            float w = WarpPortalW, h = WarpPortalH + WarpPortalTitleBar;
            const float c = 10;
            WarpPortalStretch(window, "frame_4", c, c, w - 2 * c, h - 2 * c);
            WarpPortalStretch(window, "frame_0", 0, 0, c, c);
            WarpPortalStretch(window, "frame_1", c, 0, w - 2 * c, c);
            WarpPortalStretch(window, "frame_2", w - c, 0, c, c);
            WarpPortalStretch(window, "frame_3", 0, c, c, h - 2 * c);
            WarpPortalStretch(window, "frame_5", w - c, c, c, h - 2 * c);
            WarpPortalStretch(window, "frame_6", 0, h - c, c, c);
            WarpPortalStretch(window, "frame_7", c, h - c, w - 2 * c, c);
            WarpPortalStretch(window, "frame_8", w - c, h - c, c, c);
            WarpPortalStretch(window, "title", 1, 1, w - 2, 24);
            var title = WarpPortalText(window, "title_text", 12, 2, w - 40, 22, 13, WarpPortalTitle, TextAnchor.MiddleCenter, false);
            title.text = "워프포탈"; // <20::hc_WarpGate_4>
            Destroy(title.GetComponent<Outline>());
            var hitArea = new GameObject(
                "close_button",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button)).GetComponent<RectTransform>();
            hitArea.SetParent(window, false);
            WarpPortalPlace(hitArea, w - 24, 1, 23, 24);
            hitArea.GetComponent<Image>().color = Color.clear;
            var cross = WarpPortalStretch(hitArea, "close", 4, 6, 12, 11);
            var closeButton = hitArea.GetComponent<Button>();
            closeButton.transition = Selectable.Transition.SpriteSwap;
            closeButton.targetGraphic = cross;
            closeButton.spriteState = new SpriteState
            {
                highlightedSprite = warpPortalPieces["close_over"].sprite,
                pressedSprite = warpPortalPieces["close_over"].sprite
            };
            closeButton.onClick.AddListener(() =>
            {
                townDestinationOpen = false;
            });
        }

        // Hover tooltip: ToolTip.img #7 nine-patch, 239 wide like the project's original tooltip, next to the mouse.
        void BuildWarpPortalTip()
        {
            warpPortalTip = new GameObject("tooltip", typeof(RectTransform)).GetComponent<RectTransform>();
            warpPortalTip.SetParent(warpPortalRoot.transform, false);
            warpPortalTip.anchorMin = warpPortalTip.anchorMax = warpPortalTip.pivot = new Vector2(0, 1);
            var back = WarpPortalSliced(warpPortalTip, "tooltip", 0, 0, 239, 40).rectTransform; // stretches with the tip
            back.anchorMin = Vector2.zero;
            back.anchorMax = Vector2.one;
            back.offsetMin = back.offsetMax = Vector2.zero;
            warpPortalTipText = WarpPortalText(warpPortalTip, "text", 12, 10, 215, 20, 12, WarpPortalTipText, TextAnchor.UpperLeft, false);
            warpPortalTipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Destroy(warpPortalTipText.GetComponent<Outline>());
            warpPortalTip.gameObject.SetActive(false);
        }

        void ShowWarpPortalTip(string text)
        {
            if (warpPortalTip == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(text))
            {
                warpPortalTip.gameObject.SetActive(false);
                return;
            }

            warpPortalTipText.text = text.Replace("\\n", "\n");
            float textH = Mathf.Ceil(warpPortalTipText.preferredHeight);
            warpPortalTipText.rectTransform.sizeDelta = new Vector2(215, textH);
            warpPortalTip.sizeDelta = new Vector2(239, textH + 20);
            warpPortalTip.gameObject.SetActive(true);
            warpPortalTip.SetAsLastSibling();
            PlaceWarpPortalTip();
        }

        void PlaceWarpPortalTip()
        {
            Vector2 local;
            Vector2 mouse = warpPortalTipPin ?? (Vector2)Input.mousePosition;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(warpPortalCanvasRect, mouse, warpPortalCamera, out local))
            {
                return;
            }

            var size = warpPortalCanvasRect.rect.size;
            var tip = warpPortalTip.sizeDelta;
            float x = local.x + size.x * .5f + 14, y = local.y - size.y * .5f - 14; // canvas top-left origin, y negative downwards
            if (x + tip.x > size.x)
            {
                x = local.x + size.x * .5f - tip.x - 6;
            }

            if (-y + tip.y > size.y)
            {
                y = -(size.y - tip.y);
            }

            warpPortalTip.anchoredPosition = new Vector2(x, y);
        }

        void PickWarpPortal(int content)
        {
            if (flowBusy || !WarpPortalWanted)
            {
                return;
            }

            FlowRecord("WarpPortalSelected " + content);
            SelectTownDestination(content); // closes the window (townDestinationOpen=false) when the server-confirmed gate starts
        }

        void CloseWarpPortalView()
        {
            warpPortalButtons.Clear();
            warpPortalTipPin = null;
            Destroy(warpPortalRoot);
            warpPortalRoot = null;
            warpPortalGroup = null;
            warpPortalCanvasRect = warpPortalTip = null;
            warpPortalTipText = null;
        }

        // Auto flow (QA / trace): walk into the right-door portal like a player (FlowTownUpdate steers while warpPortalAutoWalk), which opens
        // the window through FlowGate; capture it, then pick the configured raid through it. Fallback after 12 s: open it directly.
        bool warpPortalAutoWalk;

        bool WarpPortalAutoStep(float now)
        {
            if (!warpPortalAutoOpened)
            {
                if (warpPortalAutoAt <= 0)
                {
                    warpPortalAutoAt = now;
                }

                if (!townDestinationOpen && now - warpPortalAutoAt < 12f)
                {
                    warpPortalAutoWalk = true;
                    return true;
                }

                if (!townDestinationOpen)
                {
                    FlowRecord("WarpPortalAutoFallback");
                    townDestinationOpen = true;
                }

                warpPortalAutoWalk = false;
                warpPortalAutoOpened = true;
                warpPortalAutoCaptured = false;
                warpPortalAutoAt = now;
                return true;
            }

            if (!warpPortalAutoCaptured && now - warpPortalAutoAt > .8f)
            {
                warpPortalAutoCaptured = true;
                int shown = Math.Max(0, Array.FindIndex(WarpPortalEntries, e => e.Content == QaWarpContent)); // 2026-12-11 --qa-ergon-route (RaidDemoApp.ErgonRouteQa.cs)

                if (shown < warpPortalButtons.Count)
                { // the capture shows the tooltip as on hover, the pointer standing in the button's middle
                    var corners = new Vector3[4];
                    warpPortalButtons[shown].GetWorldCorners(corners); // overlay canvas: world = screen; UI layer: through its camera
                    warpPortalTipPin = RectTransformUtility.WorldToScreenPoint(warpPortalCamera, (corners[0] + corners[2]) * .5f);
                    ShowWarpPortalTip(WarpPortalEntries[shown].Tooltip);
                    var hovered = warpPortalButtons[shown].GetComponent<WarpPortalButton>();

                    if (hovered != null)
                    {
                        hovered.SetHover(true); // as under the pointer
                    }
                }

                Capture("town-raid-picker.png");
                return true;
            }

            if (now - warpPortalAutoAt < 1.5f)
            {
                return true;
            }

            warpPortalAutoOpened = false;
            warpPortalAutoAt = 0;
            int content = TrainingStreamQa ? HendonTown.TrainingWarpContent : TownSoundQaWarp(QaWarpContent); // 2026-12-12 --qa-town-sound: Hendon Myre (RaidDemoApp.TownSoundQa.cs)

            if (warpPortalRoot != null)
            {
                PickWarpPortal(content);
            }
            else
            {
                SelectTownDestination(content);
            }

            return false;
        }

        // Position helpers: xui coordinates are top-left based (y down); a piece drawn at its own size gets its frame offset like the engine.
        static void WarpPortalPlace(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        Image WarpPortalImage(RectTransform parent, string piece, float x, float y)
        {
            var p = warpPortalPieces[piece];
            return WarpPortalStretch(parent, piece, x + p.ox, y + p.oy, p.w, p.h);
        }

        Image WarpPortalStretch(RectTransform parent, string piece, float x, float y, float w, float h)
        {
            var image = new GameObject(piece, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            WarpPortalPlace(image.rectTransform, x, y, w, h);
            image.sprite = warpPortalPieces[piece].sprite;
            image.raycastTarget = false;
            return image;
        }

        Image WarpPortalSliced(RectTransform parent, string piece, float x, float y, float w, float h)
        {
            var image = WarpPortalStretch(parent, piece, x, y, w, h);
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            return image;
        }

        Text WarpPortalText(
            RectTransform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            int size,
            Color color,
            TextAnchor align,
            bool wrap)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(parent, false);
            WarpPortalPlace(text.rectTransform, x, y, w, h);
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            text.lineSpacing = 1;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1, -1); // isOutLine
            return text;
        }
    }

    // One warpgatebutton.xui button: the <banner>_over image while hovered (WarpPotalUI_slot #1 glow, Tools/ImportWarpPortal.py),
    // DownImgOffset (0,1) while pressed (over image kept); hover also shows the destination tooltip.
    public sealed class WarpPortalButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public RectTransform Face;
        public Image Banner;
        public UnityEngine.Sprite Up, Over;

        public void SetHover(bool over)
        {
            if (Banner != null && Up != null && Over != null)
            {
                Banner.sprite = over ? Over : Up;
            }
        }
        public Action<bool> Hovered;
        public Action Clicked;

        void Press(bool down)
        {
            if (Face != null)
            {
                Face.anchoredPosition = new Vector2(0, down ? -1 : 0);
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            SetHover(true);

            if (Hovered != null)
            {
                Hovered(true);
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            Press(false);
            SetHover(false);

            if (Hovered != null)
            {
                Hovered(false);
            }
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                Press(true);
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            Press(false);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && Clicked != null)
            {
                Clicked();
            }
        }
    }
}
