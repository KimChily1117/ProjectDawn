using System;
using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    //  pages OptionGrapic / OptionEffect / OptionSound / OptionSystem / OptionCommunity .xui), in uGUI on the Window layer. Pixels from
    //  Tools/ImportXuiUi.py group "opt" -> Resources/UiOpt. Docs/architecture/client-skeleton-20261204.md "4.9 후속 3".
    //  Opened the original way: Esc menu -> 게임설정 closes the menu row and opens this window; Esc / the close button closes it.
    //  Wired (saved in PlayerPrefs "Dawn.Opt.*", applied at once):
    //   화면   화면 해상도 combo (items from guide_text_19: 전체 / 창(전체) 모드 / 창모드 - 사용자지정 / 800x600 / 1024x768 / 1280x960),
    //          수직 동기화, 초당 프레임 제한 (slide max 300 = no cap)
    //   이펙트 화면 흔들림 끄기 / 부드럽게 / 강하게 + 화면 흔들림 강도, 캐릭터 스킬 이펙트 투명도 (own effects), 파티원 스킬 이펙트 투명도
    //          (other players' effects), 전체 스킬 컷신 이펙트, 파티원 스킬 컷신 이펙트
    //   사운드 전체 사운드 volume + its speaker checkbox = the existing mute (RaidOptionsManager, the same state as before)
    //   단축키 설정 (gameoption_hotkey) opens the slot key setting.
    //  Every other control of the pages is drawn in its original place and disabled (no such system in this game; listed in the doc).
    //  Engine-drawn control art (checkbox, radio, combo, slide) uses the frames of those shapes in the window's own packs (판독, see importer).
    public sealed partial class RaidDemoApp
    {
        bool optionWindow;
        // ---- saved values ----
        bool goLoaded, goVsync, goCutAll = true, goCutParty = true;
        int goFps = 300, goShakeMode = 2, goShakePower = 100, goMyFx = 100, goPartyFx = 25;
        float FxAlphaMine => goMyFx / 100f;
        float FxAlphaParty => goPartyFx / 100f;

        float FxAlphaFor(int owner) => net == null || net.Role == NetworkRole.Offline || owner == net.LocalPlayerId
            ? FxAlphaMine
            : FxAlphaParty;
        // 끄기 / 부드럽게 / 강하게 x 강도. The original strength of 부드럽게 is not in the data: half (판독, listed in the doc).
        float ShakeScale => goShakeMode == 0 ? 0f : (goShakeMode == 1 ? .5f : 1f) * goShakePower / 100f;

        bool OptCutsceneAllowed(int caster) => goCutAll && (goCutParty || net == null || caster == net.LocalPlayerId);
        static readonly string[] GoScreenItems = { "전체", "창(전체) 모드", "창모드 - 사용자지정", "800x600", "1024x768", "1280x960" };
        static readonly bool GoFrameLocked = Array.IndexOf(Environment.GetCommandLineArgs(), "--fps") >= 0 || Array.IndexOf(
            Environment.GetCommandLineArgs(),
            "--flow-auto") >= 0
                                             || Array.IndexOf(Environment.GetCommandLineArgs(), "--dawn-auto") >= 0;

        void GoLoad()
        {
            if (goLoaded)
            {
                return;
            }

            goLoaded = true;
            goVsync = PlayerPrefs.GetInt("Dawn.Opt.Vsync", 0) == 1;
            goFps = PlayerPrefs.GetInt("Dawn.Opt.Fps", 300);
            goShakeMode = AccountPrefs.GetInt("Dawn.Opt.ShakeMode", 2);
            goShakePower = AccountPrefs.GetInt("Dawn.Opt.ShakePower", 100);
            goMyFx = AccountPrefs.GetInt("Dawn.Opt.MyFx", 100);
            goPartyFx = AccountPrefs.GetInt("Dawn.Opt.PartyFx", 25);
            goCutAll = AccountPrefs.GetInt("Dawn.Opt.CutAll", 1) == 1;
            goCutParty = AccountPrefs.GetInt("Dawn.Opt.CutParty", 1) == 1;
            // 2026-12-12 원본 UI 크기 (키 0x57, 기본 75) / 하단 UI 투명도 (키 0x47, 기본 100): RaidDemoApp.UiRate.cs / RaidDemoApp.BottomUiAlpha.cs
            goUiRate = Mathf.Clamp(AccountPrefs.GetInt("Dawn.Opt.UiRate", UiOptionRules.UiRateDefault), 0, 100);
            goBottomAlpha = Mathf.Clamp(AccountPrefs.GetInt("Dawn.Opt.BottomAlpha", UiOptionRules.BottomAlphaDefault), 0, 100);
            // QA: "--opt-fx MY,PARTY" overrides the two effect opacities for this run only (not saved)
            var args = Environment.GetCommandLineArgs();
            int fi = Array.IndexOf(args, "--opt-fx");

            if (fi >= 0 && fi + 1 < args.Length)
            {
                var parts = args[fi + 1].Split(',');
                int a, b;

                if (parts.Length == 2 && int.TryParse(parts[0], out a) && int.TryParse(parts[1], out b))
                {
                    goMyFx = Mathf.Clamp(a, 0, 100);
                    goPartyFx = Mathf.Clamp(b, 0, 100);
                    goNoSave = true;
                }

                Debug.Log("[OPTION] qa effect opacity my=" + goMyFx + " party=" + goPartyFx);
            }

            // QA: "--opt-ui-rate N" / "--opt-bottom-alpha N" override the two 2026-12-12 options for this run only (not saved)
            foreach (var qa in new[] { "--opt-ui-rate", "--opt-bottom-alpha" })
            {
                int qi = Array.IndexOf(args, qa), qv;

                if (qi >= 0 && qi + 1 < args.Length && int.TryParse(args[qi + 1], out qv))
                {
                    qv = Mathf.Clamp(qv, 0, 100);

                    if (qa == "--opt-ui-rate")
                    {
                        goUiRate = qv;
                    }
                    else
                    {
                        goBottomAlpha = qv;
                    }

                    goNoSave = true;
                    Debug.Log("[OPTION] qa " + qa + " " + qv);
                }
            }

            if (PlayerPrefs.HasKey("Dawn.Opt.Fps") || PlayerPrefs.HasKey("Dawn.Opt.Vsync"))
            {
                GoApplyFrame();
            }
        }
        bool goNoSave;

        void GoSave()
        {
            if (goNoSave)
            {
                return;
            }

            PlayerPrefs.SetInt("Dawn.Opt.Vsync", goVsync ? 1 : 0);
            PlayerPrefs.SetInt("Dawn.Opt.Fps", goFps);
            AccountPrefs.SetInt("Dawn.Opt.ShakeMode", goShakeMode);
            AccountPrefs.SetInt("Dawn.Opt.ShakePower", goShakePower);
            AccountPrefs.SetInt("Dawn.Opt.MyFx", goMyFx);
            AccountPrefs.SetInt("Dawn.Opt.PartyFx", goPartyFx);
            AccountPrefs.SetInt("Dawn.Opt.CutAll", goCutAll ? 1 : 0);
            AccountPrefs.SetInt("Dawn.Opt.CutParty", goCutParty ? 1 : 0);
            AccountPrefs.SetInt("Dawn.Opt.UiRate", goUiRate);
            AccountPrefs.SetInt("Dawn.Opt.BottomAlpha", goBottomAlpha);
            AccountPrefs.Save();
        }

        void GoApplyFrame()
        {
            if (GoFrameLocked)
            {
                return; // QA clients keep their command-line cap (RaidDemoApp.Awake)
            }

            QualitySettings.vSyncCount = goVsync ? 1 : 0;
            Application.targetFrameRate = goFps >= 300 ? -1 : Mathf.Max(30, goFps);
        }

        // 화면 해상도: the screen mode / window size itself is kept by Unity across runs (its own player settings store)
        int GoScreenNow()
        {
            switch (Screen.fullScreenMode)
            {
                case FullScreenMode.ExclusiveFullScreen:
                    return 0;
                case FullScreenMode.FullScreenWindow:
                case FullScreenMode.MaximizedWindow:
                    return 1;
            }

            for (int k = 3; k < GoScreenItems.Length; k++)
            {
                if (GoScreenItems[k] == Screen.width + "x" + Screen.height)
                {
                    return k;
                }
            }

            return 2;
        }

        void GoApplyScreen(int k)
        {
            var native = Screen.currentResolution;
            FlowRecord("OptionScreen " + GoScreenItems[k]);

            if (k == 0)
            {
                Screen.SetResolution(native.width, native.height, FullScreenMode.ExclusiveFullScreen);
            }
            else if (k == 1)
            {
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
            }
            else if (k == 2)
            {
                if (Screen.fullScreenMode != FullScreenMode.Windowed)
                {
                    Screen.SetResolution(
                        Mathf.Min(Screen.width, native.width * 3 / 4),
                        Mathf.Min(Screen.height, native.height * 3 / 4),
                        FullScreenMode.Windowed);
                }
            }
            else
            {
                var p = GoScreenItems[k].Split('x');
                Screen.SetResolution(int.Parse(p[0]), int.Parse(p[1]), FullScreenMode.Windowed);
            }
        }

        // ---- view ----
        UiAtlas goAtlas;
        UiFactory goF;
        GameObject goRoot;
        RectTransform goWindow;
        XuiView goView;
        XuiLayout goLayout;
        int goTab, goTabShown = -1;
        readonly List<UiButton> goTabs = new List<UiButton>();
        readonly List<RectTransform> goPages = new List<RectTransform>(), goContents = new List<RectTransform>();
        readonly List<float> goContentH = new List<float>(), goScroll = new List<float>();

        sealed class GoSlider
        {
            public int tab, max, min;
            public RectTransform area;
            public Image fill;
            public RectTransform thumb;
            public Text value;
            public float w;
            public Func<int> get;
            public Action<int> set;
            public string unit = "%";
        }

        sealed class GoCheck
        {
            public UiButton b;
            public Func<bool> get;
        }
        readonly List<GoSlider> goSliders = new List<GoSlider>();
        readonly List<GoCheck> goChecks = new List<GoCheck>();
        GoSlider goDrag;
        RectTransform goCombo, goComboList;
        Text goComboText;
        const float GoW = 467 + 12, GoH = 441 + 32;
        const string GoWc = "interface/windowcommon.img#", GoOpt = "interface2/option/option.img#";
        static readonly Color GoRow = new Color32(160, 132, 75, 255);

        void UpdateUiOption()
        {
            if (!goLoaded)
            {
                GoLoad();
            }

            UpdateUiRate(); // 2026-12-12 원본 UI 크기 (RaidDemoApp.UiRate.cs)
            UpdateBottomUiAlpha(); // 2026-12-12 원본 하단 UI 투명도 (UI/Hud/RaidDemoApp.BottomUiAlpha.cs)
            bool want = optionWindow && !ClearCinematicActive;

            if (!want)
            {
                if (goRoot != null && goRoot.activeSelf)
                {
                    goRoot.SetActive(false);
                    goDrag = null;

                    if (goComboList != null)
                    {
                        goComboList.gameObject.SetActive(false);
                    }
                }

                return;
            }

            if (goRoot == null && !BuildUiOption())
            {
                return;
            }

            if (!goRoot.activeSelf)
            {
                goRoot.SetActive(true);
                goTabShown = -1;
                UiWindowAnim.Attach(goWindow.gameObject).Open();
                FlowRecord("OptionWindowOpened");
            }

            if (goTabShown != goTab)
            {
                goTabShown = goTab;

                for (int k = 0; k < goTabs.Count; k++)
                {
                    goTabs[k].Checked = k == goTab;
                    goTabs[k].Refresh();
                }

                for (int k = 0; k < goPages.Count; k++)
                {
                    if (goPages[k] != null)
                    {
                        goPages[k].gameObject.SetActive(k == goTab);
                    }
                }

                if (goComboList != null)
                {
                    goComboList.gameObject.SetActive(false);
                }
            }

            var ui = UiLayers;
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

            // mouse wheel scrolls the page (CNVSBar: its bar picture is engine-drawn, not shown)
            if (goTab < goPages.Count
                && goPages[goTab] != null
                && Input.mouseScrollDelta.y != 0
                && ui.ScreenRect(goPages[goTab]).Contains(mouse))
            {
                float max = Mathf.Max(0, goContentH[goTab] - goPages[goTab].sizeDelta.y);
                goScroll[goTab] = Mathf.Clamp(goScroll[goTab] - Input.mouseScrollDelta.y * 26f, 0, max); // one row (26 px) per notch
                if (goContents[goTab] != null)
                {
                    goContents[goTab].anchoredPosition = new Vector2(0, goScroll[goTab]);
                }
            }

            // slides: press on the track / thumb, drag while held
            if (Input.GetMouseButtonDown(0))
            {
                goDrag = null;

                foreach (var s in goSliders)
                {
                    if (s.tab == goTab
                        && s.set != null
                        && s.area.gameObject.activeInHierarchy
                        && ui.ScreenRect(s.area).Contains(mouse)
                        && ui.ScreenRect(goPages[goTab]).Contains(mouse))
                    {
                        goDrag = s;
                        break;
                    }
                }
            }

            if (goDrag != null)
            {
                var r = ui.ScreenRect(goDrag.area);
                float t = Mathf.Clamp01((mouse.x - r.x - 5f * r.width / (goDrag.w + 10f)) / (r.width * goDrag.w / (goDrag.w + 10f)));
                int v = Mathf.RoundToInt(Mathf.Lerp(goDrag.min, goDrag.max, t));

                if (v != goDrag.get())
                {
                    goDrag.set(v);
                }

                if (!Input.GetMouseButton(0))
                {
                    goDrag = null;
                    GoSave();
                }
            }

            foreach (var s in goSliders)
            {
                int v = s.get != null ? s.get() : s.max;
                float t = s.max > s.min ? Mathf.Clamp01((v - s.min) / (float)(s.max - s.min)) : 1f;
                s.fill.rectTransform.sizeDelta = new Vector2(s.w * t, s.fill.rectTransform.sizeDelta.y);
                s.thumb.anchoredPosition = new Vector2(s.w * t - 5f, s.thumb.anchoredPosition.y);

                if (s.value != null)
                {
                    string txt = s.get == null ? s.value.text : v + s.unit;

                    if (s.value.text != txt)
                    {
                        s.value.text = txt;
                    }
                }
            }

            foreach (var c in goChecks)
            {
                bool on = c.get();

                if (c.b.Checked != on)
                {
                    c.b.Checked = on;
                    c.b.Refresh();
                }
            }

            if (goComboText != null)
            {
                string cur = GoScreenItems[GoScreenNow()];

                if (goComboText.text != cur)
                {
                    goComboText.text = cur;
                }
            }
        }

        bool BuildUiOption()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (goAtlas == null)
            {
                goAtlas = UiAtlas.Load("UiOpt/uiopt");
            }

            if (goAtlas == null)
            {
                return false;
            }

            goLayout = goAtlas.Layout("ui/optionwindowver3/optionmain.xui");

            if (goLayout == null)
            {
                return false;
            }

            ui.EnsureEventSystem();
            goF = new UiFactory(ui, goAtlas);
            goRoot = new GameObject("Option (optionwindowver3/optionmain.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)goRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            // POPUPWINDOW 467 x 441, placed by the engine: centred in the 1067 x 600 UI space
            goWindow = goF.Node(rootRect, "OptionMain", Mathf.Round((PcUiW - GoW) * .5f), Mathf.Round((PcUiH - GoH) * .5f), GoW, GoH);
            UiKeepCentred(goWindow); // 2026-12-12 UI 크기: stays centred when the canvas is larger than 1067 x 600 (RaidDemoApp.UiRate.cs)
            var block = goWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            UiChrome(goF, goWindow, GoW, GoH, "게임설정", () => optionWindow = false); // title = the Esc menu entry <25::MainMenu> 게임설정
            var body = goF.Node(goWindow, "body", 6, 26, 467, 441);
            var L = goLayout;
            var nodes = L.Nodes;
            var skip = new HashSet<string> { "tooltipbox", "alarmAni", "presetTooltipBg", "searchInput" };

            foreach (var n in nodes)
            {
                if (n.id != null && (n.id.EndsWith("hoverImg") || n.cls == "CNVSBar" || n.cls == "CNUIControlAnimationForRDAR"))
                {
                    skip.Add(n.id);
                }
            }

            goView = XuiBuilder.Build(goF, L, body, -1, skip);
            var v = goView;
            // ---- tabs (CNTabGroup 0, Line type: windowcommon #29..#32 per tab, captions centred) and their pages ----
            int group = L.Find("0");

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].parent != group || nodes[i].cls != "CNTab")
                {
                    continue;
                }

                int k = goTabs.Count;
                var bp = XuiBuilder.Vec(L.Attr(i, "ButtonPos"));
                var bs = XuiBuilder.Vec(L.Attr(i, "ButtonSize"));
                var b = goF.Button(
                    v.Rects[group],
                    "tab " + nodes[i].id,
                    bp.x,
                    bp.y,
                    bs.x,
                    bs.y,
                    L.Img(i, "UpImg"),
                    L.Img(i, "OverImg"),
                    L.Img(i, "DownImg"),
                    L.Img(i, "DisableImg"),
                    Vector2.zero);
                b.Check = goAtlas.Sprite(L.Img(i, "DownImg"));
                var t = goF.Text(b.transform, "caption", 0, 0, bs.x, bs.y, 11, new Color32(214, 197, 146, 255), true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = L.Attr(i, "ButtonName");
                b.Clicked = () => goTab = k;
                goTabs.Add(b);
                // page: IControl (4,31) 454 x 372 -> UIContainer -> <page>_base (scrolled) -> <page>_inner
                int page = -1, content = -1;

                for (int j = i + 1; j < nodes.Length && L.IsUnder(j, i); j++)
                {
                    if (page < 0 && nodes[j].parent == i)
                    {
                        page = j;
                    }

                    if (content < 0 && nodes[j].cls == "IControl" && nodes[nodes[j].parent].cls == "UIContainer")
                    {
                        content = j;
                    }
                }

                var pr = page >= 0 ? v.Rects[page] : null;

                if (pr != null)
                {
                    pr.gameObject.AddComponent<RectMask2D>();
                }

                var cr = content >= 0 ? v.Rects[content] : null;

                if (cr != null)
                {
                    cr.anchoredPosition = Vector2.zero; // effect_base sits at (0, -500) in the data: the engine places the base at the top
                }

                float h = 0;

                if (content >= 0)
                {
                    for (int j = content + 1; j < nodes.Length && L.IsUnder(j, content); j++)
                    {
                        if (GoShown(j))
                        {
                            h = Mathf.Max(h, L.PosIn(j, content).y + nodes[j].h);
                        }
                    }
                }

                goPages.Add(pr);
                goContents.Add(cr);
                goContentH.Add(h + 4);
                goScroll.Add(0);
            }

            // ---- engine-drawn controls ----
            for (int i = 0; i < nodes.Length; i++)
            {
                var rt = v.Rects[i];

                if (rt == null)
                {
                    continue;
                }

                var n = nodes[i];
                int tab = GoTabOf(i);

                if (n.cls == "CNCheckBox" && v.Buttons[i] == null)
                {
                    bool radio = n.parent >= 0 && nodes[n.parent].cls == "CNRadioButton";
                    int b0 = radio ? 138 : 49;
                    var b = XuiBuilder.ButtonOn(
                        goF,
                        rt,
                        GoWc + b0,
                        GoWc + (b0 + 1),
                        GoWc + (b0 + 2),
                        GoWc + (b0 + 3),
                        Vector2.zero,
                        null,
                        null,
                        Vector2.zero,
                        false);
                    b.Check = goAtlas.Sprite(GoWc + (b0 + 2));
                    var cap = L.Attr(i, "ButtonName");

                    if (!string.IsNullOrEmpty(cap))
                    {
                        var t = goF.Text(rt, "caption", 16, 0, Mathf.Max(20, n.w - 16), 15, 11, GoRow, false, 0);
                        t.alignment = TextAnchor.MiddleLeft;
                        t.text = cap;
                    }

                    v.Buttons[i] = b;
                    b.Interactable = false; // enabled by the wiring below
                }
                else if (n.cls == "CNSlide")
                {
                    var s = new GoSlider { tab = tab, w = n.w, max = Mathf.RoundToInt(L.AttrFloat(i, "MaxValue", 100)) };
                    s.area = goF.Node(rt, "area", -5, -8, n.w + 10, 16);
                    var hit = s.area.gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                    hit.material = ui.GraphicMaterial;
                    goF.Stretch(rt, "track (option #4)", GoOpt + 4, 0, -1, n.w, 3);
                    s.fill = goF.Stretch(rt, "fill (option #5)", GoOpt + 5, 0, -1, n.w, 3);
                    var th = goF.Frame(rt, "thumb (option #6)", GoOpt + 6, 0, -7);
                    s.thumb = th.rectTransform;
                    goSliders.Add(s);
                }
                else if (n.cls == "CNComboBoxEx")
                {
                    int board = L.Find("board");
                    var bp = L.Img(board, "imageIndex");
                    goF.Stretch(rt, "body", bp, 0, 0, n.w, n.h, XuiBuilder.NineBorder(goF, L, board, bp));
                    goF.Frame(rt, "arrow (windowcommon #59)", GoWc + 59, n.w - 17, 1);
                }
            }

            // ---- wiring (everything starts disabled) ----
            foreach (var b in v.Buttons)
            {
                if (b != null && !goTabs.Contains(b))
                {
                    b.Interactable = false;
                }
            }

            GoWireSlider("141", null, () => goFps, x =>
            {
                goFps = x;
                GoApplyFrame();
            }, 30, "");
            GoWireCheck("107", () => goVsync, () =>
            {
                goVsync = !goVsync;
                GoApplyFrame();
                GoSave();
            });
            var fpsText = GoTextAt("104");

            if (fpsText != null)
            {
                var s = goSliders.Find(z => z.get != null && z.unit == "");

                if (s != null)
                {
                    s.value = fpsText;
                }
            }

            GoWireCombo("112");
            GoWireRadio("125", new[] { "shakeoff", "shakesoft", "shakehard" }, () => goShakeMode, x =>
            {
                goShakeMode = x;
                GoSave();
            });
            GoWireSlider("117", "shakeratevalue", () => goShakePower, x => goShakePower = x);
            GoWireSlider("140", "103", () => goMyFx, x => goMyFx = x);
            GoWireSlider("113", "101", () => goPartyFx, x => goPartyFx = x);
            GoWireCheck("110", () => goCutAll, () =>
            {
                goCutAll = !goCutAll;
                GoSave();
            });
            GoWireCheck("200", () => goCutParty, () =>
            {
                goCutParty = !goCutParty;
                GoSave();
            });
            GoWireSlider("205", "255", () => Mathf.RoundToInt(masterVolume * 100), x => options.SetVolume(x / 100f));
            // 2026-12-12 화면 탭 원본 항목: UI 크기 (슬라이드 143 / 값 144) and 하단 UI 투명도 (슬라이드 515 / 값 514); 저장은 놓을 때 (GoSave)
            GoWireSlider("143", "144", () => goUiRate, x => goUiRate = x);
            int uiRateNode = GoFind("143");
            goUiRateSlide = uiRateNode >= 0 ? goSliders.Find(z => z.area.parent == goView.Rects[uiRateNode]) : null;
            GoWireSlider("515", "514", () => goBottomAlpha, x => goBottomAlpha = x);
            int uiRateIcon = GoFind("146");

            if (uiRateIcon >= 0)
            {
                goView.Rects[uiRateIcon].gameObject.SetActive(false);
            }
            GoWireCheck("206", () => audioMuted || testMuted, () => options.ToggleMute());
            // buttons: 단축키 설정 opens the slot key setting; 6 / 7 (<99::21116> / <99::21401>, table 99 not found) close the window
            var hot = v.Button("8");

            if (hot != null)
            {
                hot.Interactable = true;
                hot.Clicked = () =>
                {
                    optionWindow = false;
                    GoOpenHotkeys();
                };
            }

            foreach (var id in new[] { "6", "7" })
            {
                var b = v.Button(id);

                if (b == null)
                {
                    continue;
                }

                b.Interactable = true;
                b.Clicked = () => optionWindow = false;

                if (b.Label != null && b.Label.text.StartsWith("<"))
                {
                    b.Label.text = id == "6" ? "확인" : "닫기"; // <20::common_01> / <20::common_02> (판독)
                }
            }

            // disabled rows: controls without a function here are drawn faded (their texts keep the original colours)
            foreach (var s in goSliders)
            {
                if (s.set == null)
                {
                    GoFade(s.area.parent);
                }
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].cls == "CNComboBoxEx" && v.Rects[i] != null && v.Rects[i] != goCombo)
                {
                    GoFade(v.Rects[i]);
                }
            }

            ui.Adopt(goRoot, UiLayer.Window);
            goTabShown = -1;
            FlowRecord("UiOptionBuilt nodes=" + nodes.Length + " tabs=" + goTabs.Count + " slides=" + goSliders.Count);
            return true;
        }

        bool GoShown(int i)
        {
            for (int n = i; n >= 0; n = goLayout.Nodes[n].parent)
            {
                if (!goLayout.AttrBool(n, "IsVisible", true))
                {
                    return false;
                }
            }

            return goView.Rects[i] != null;
        }

        int GoTabOf(int i)
        {
            int group = goLayout.Find("0"), k = -1;

            for (int n = i; n >= 0; n = goLayout.Nodes[n].parent)
            {
                if (goLayout.Nodes[n].parent == group && goLayout.Nodes[n].cls == "CNTab")
                {
                    for (int j = 0; j <= n; j++)
                    {
                        if (goLayout.Nodes[j].parent == group && goLayout.Nodes[j].cls == "CNTab")
                        {
                            k++;
                        }
                    }

                    return k;
                }
            }

            return -1;
        }

        int GoFind(string id)
        {
            for (int i = 0; i < goLayout.Nodes.Length; i++)
            {
                if (goLayout.Nodes[i].id == id && goView.Rects[i] != null)
                {
                    return i;
                }
            }

            return -1;
        }

        Text GoTextAt(string id)
        {
            int i = GoFind(id);

            if (i < 0)
            {
                return null;
            }

            if (goView.Texts[i] != null)
            {
                return goView.Texts[i];
            }

            var t = goF.Text(goView.Rects[i], "value", 0, 0, goLayout.Nodes[i].w, goLayout.Nodes[i].h, 11, GoRow, false, 0);
            t.alignment = TextAnchor.MiddleRight; // edit box (no picture in the data)
            return t;
        }

        void GoFade(Transform t)
        {
            var g = t.GetComponent<CanvasGroup>() ?? t.gameObject.AddComponent<CanvasGroup>();
            g.alpha = .45f;
            g.interactable = false;
        }

        void GoWireSlider(string id, string textId, Func<int> get, Action<int> set, int min = 0, string unit = "%")
        {
            int i = GoFind(id);

            if (i < 0)
            {
                Debug.LogWarning("[OPTION] slide not found " + id);
                return;
            }

            var s = goSliders.Find(z => z.area.parent == goView.Rects[i]);

            if (s == null)
            {
                return;
            }

            s.get = get;
            s.set = set;
            s.min = min;
            s.unit = unit;

            if (textId != null)
            {
                s.value = GoTextAt(textId);
            }
        }

        void GoWireCheck(string id, Func<bool> get, Action toggle)
        {
            int i = GoFind(id);

            if (i < 0 || goView.Buttons[i] == null)
            {
                Debug.LogWarning("[OPTION] checkbox not found " + id);
                return;
            }

            var b = goView.Buttons[i];
            b.Interactable = true;
            b.Clicked = toggle;
            goChecks.Add(new GoCheck { b = b, get = get });
        }

        void GoWireRadio(string id, string[] items, Func<int> get, Action<int> set)
        {
            int g = GoFind(id);

            if (g < 0)
            {
                return;
            }

            for (int k = 0; k < items.Length; k++)
            {
                int i = goLayout.Find(items[k], g);

                if (i < 0 || goView.Buttons[i] == null)
                {
                    continue;
                }

                int kk = k;
                var b = goView.Buttons[i];
                b.Interactable = true;
                b.Clicked = () => set(kk);
                goChecks.Add(new GoCheck { b = b, get = () => get() == kk });
            }
        }

        void GoWireCombo(string id)
        {
            int i = GoFind(id);

            if (i < 0)
            {
                return;
            }

            goCombo = goView.Rects[i];
            float w = goLayout.Nodes[i].w, h = goLayout.Nodes[i].h;
            goComboText = goF.Text(goCombo, "text", 6, 0, w - 26, h, 11, new Color32(230, 230, 230, 255), false, 0);
            goComboText.alignment = TextAnchor.MiddleLeft;
            var hit = goCombo.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.material = UiLayers.GraphicMaterial;
            var open = goCombo.gameObject.AddComponent<UiSlot>();
            open.Clicked = (k, btn, n) =>
            {
                if (btn == 0)
                {
                    goComboList.gameObject.SetActive(!goComboList.gameObject.activeSelf);
                }
            };
            // drop-down list: the same board under the combo, one 18 px row per item
            goComboList = goF.Node(goCombo, "list", 0, h, w, GoScreenItems.Length * 18 + 4);
            int board = goLayout.Find("board");
            var bp = goLayout.Img(board, "imageIndex");
            goF.Stretch(goComboList, "board", bp, 0, 0, w, GoScreenItems.Length * 18 + 4, XuiBuilder.NineBorder(goF, goLayout, board, bp));

            for (int k = 0; k < GoScreenItems.Length; k++)
            {
                var t = goF.Text(goComboList, "item", 6, 2 + k * 18, w - 12, 18, 11, new Color32(230, 230, 230, 255), false, 0);
                t.alignment = TextAnchor.MiddleLeft;
                t.text = GoScreenItems[k];
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Index = k;
                s.Hovered = (kk, on) => t.color = on ? new Color32(255, 227, 101, 255) : new Color32(230, 230, 230, 255);
                s.Clicked = (kk, btn, n) =>
                {
                    if (btn != 0)
                    {
                        return;
                    }

                    goComboList.gameObject.SetActive(false);
                    GoApplyScreen(kk);
                };
            }

            goComboList.gameObject.SetActive(false);
        }

        // 단축키 설정: the original key setting window (ui/hotkey/hotkeywindow.xui, RaidDemoApp.UiHotkey.cs)
        void GoOpenHotkeys()
        {
            skillWindow = false;
            hotkeyWindow = true;
        } // 2026-12-06 follow-up 4: the original key setting window (RaidDemoApp.UiHotkey.cs)
    }
}
