using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 phase 4.9 follow-up 5 (windows): the character info window (M) in uGUI at the original layout. Docs "4.9 후속 5".
    //  Data: Tools/ImportXuiUi.py group "info" (Tools/xui_groups_windows.py -> Resources/UiInfo): ui/characterinfowindow/
    //  characterinfowindow_2021.xui + its tab-0 page characterinfo_2021.xui, built with XuiBuilder.
    //  - Window place: POPUPWINDOW AlignOffset 116,56 (HAlign LEFT / VAlign TOP); the chrome (windowcommon #0..#8, #12, #42 / #43, engine-drawn,
    //    as the inventory) is 278 x 524 at (121,56) with the body at (1,26), the place the IMGUI window had. Title <20::chn_NDC_ui_33>
    //    "캐릭터 정보 (M)".
    //  - Tabs (CNTabGroup 999, Line type: engine-drawn art -> captions only): 캐릭터 (selected, 214,197,146) / 서약 / 아바타/크리쳐 (no such
    //    pages here: 143,124,83 at half alpha, as the inventory). 호감도 is invisible in the data.
    //  - Page: profile #60, CharBG profilebackground #1, DefaultEffect inventory #178, the PC preview (PiCharacter into a render texture at the
    //    CharInfoClipArea place, feet at CharInfoPos), profile #14 / #27 / #28 / #61 slot art, #38 x ControlScale 90 %.
    //    Equipment cells = IControls 140..153 (cell -> part read from the silhouettes, as before); hover = the equipment tooltip.
    //  - CharacterTextPanel: AdventureNameText blank (no 모험단), CharacterNameText "Lv.N name" (level place / format 미확인, as before),
    //    CharacterJobText = the growtype name, CharacterRoleImage profile #74 (#76 for the Muse).
    //  - Stats: CNTree 104 rows are engine-drawn (미확인: 2 columns x 8 rows of 18 px in TreeWidth 254 x TreeHeight 144); labels log_id_3..17 +
    //    ItemUpgradeAttackTypeWarning_08 in 160,132,75 (판독), values in treeColor 255,255,255; values the game does not compute stay blank.
    //  - DetailInfoPanel: 전문직업 / 전투 / 결투장 / 상세 / 명예 have no function here: disabled frames at DisableImgOffset (x ImageXScale for
    //    결투장 0.68 / 명예 0.4), splitters #70.
    //  - Hidden: SeasonLevel, rename_history, CharBG_Ani, EventResourcePanel, growth_point_type panels, PvpOnlyImage, 1460 (iconmark #333 does
    //    not decode in this client's NPK).
    public sealed partial class RaidDemoApp
    {
        // ---- the late tick for the uGUI windows of this round (Esc menu, channel, info): runs after RaidDemoApp.LateUpdate, before UiManager ----
        UiLateTick uwTick;

        void EnsureUwTick()
        {
            if (uwTick != null)
            {
                return;
            }

            uwTick = GetComponent<UiLateTick>();

            if (uwTick == null)
            {
                uwTick = gameObject.AddComponent<UiLateTick>();
            }

            uwTick.Tick = UpdateUiMenuWindows;
        }

        void UpdateUiMenuWindows()
        {
            UpdateUiInfo();
            UpdateUiChannel();
            UpdateUiSystemMenu();
            UpdateUiInterfere();
            UpdateForestAsk();
        }

        // ---- info view ----
        int uiInfoStamp = -10;
        UiAtlas uiInfoAtlas;
        UiFactory uiInfoF;
        GameObject uiInfoRoot;
        RectTransform uiInfoWindow, uiInfoClip, uiInfoTip;
        XuiView uiInfoView;
        XuiLayout uiInfoLayout;
        RawImage uiInfoChar;
        RenderTexture uiInfoCharRT;
        bool uiInfoBuildFailed;
        readonly RawImage[] uiInfoSlotIcon = new RawImage[13];
        readonly Text[] uiInfoStatValue = new Text[16];
        Text uiInfoName, uiInfoJob;
        Image uiInfoRole;
        int uiInfoRoleShown = -1, uiInfoSlotSig = -1;
        Image uiInfoTipBoard;
        RawImage uiInfoTipIcon;
        Text uiInfoTipTitle, uiInfoTipSub, uiInfoTipBody;
        long uiInfoTipKey, uiInfoTipShown = -1;
        const float UiInfoX = 121, UiInfoY = 56, UiInfoW = 278, UiInfoH = 524;
        static readonly Color UiInfoStatLabel = new Color32(160, 132, 75, 255);
        // 2026-12-11 a stat raised by passives / buffs / 카잔 (user: "초록 컬러로"): COLOR_COMMON_SCORE_BUFF 151,227,52 of the original colour
        static readonly Color UiInfoStatBuffed = new Color32(151, 227, 52, 255);
        // piSlotKeys order -> characterinfo_2021 cell IControl id
        static readonly string[] UiInfoCells =
        {
            "140",
            "143",
            "141",
            "144",
            "142",
            "146",
            "148",
            "147",
            "149",
            "145",
            "150",
            "153",
            "151"
        };
        static readonly HashSet<string> UiInfoSkip = new HashSet<string> { "CharBG_Ani", "SeasonLevel", "rename_history", "1460", "CharInfoClipArea",
   "EventResourcePanel", "growth_point_type_0", "growth_point_type_1", "PvpOnlyImage", "1006", "1001", "1002" };
        const string UiInfoProfile = "interface2/profile/profile.img#";

        void UpdateUiInfo()
        {
            if (!UhFresh(uiInfoStamp))
            {
                if (uiInfoRoot != null && uiInfoRoot.activeSelf)
                {
                    uiInfoRoot.SetActive(false);
                    uiInfoTipKey = 0;
                }

                return;
            }

            if (uiInfoRoot == null && (uiInfoBuildFailed || !BuildUiInfo()))
            {
                return;
            }

            if (!uiInfoRoot.activeSelf)
            {
                uiInfoRoot.SetActive(true);
                UiWindowAnim.Attach(uiInfoWindow.gameObject).Open();
            }

            // equipment cells
            int sig = piSlotJob * 1000003 + piSlotSet * 31 + piSlotWeapon;

            if (sig != uiInfoSlotSig)
            {
                uiInfoSlotSig = sig;

                for (int i = 0; i < 13; i++)
                {
                    if (uiInfoSlotIcon[i] != null)
                    {
                        UiInvIcon(uiInfoSlotIcon[i], piSlotIcon[i]);
                    }
                }
            }

            // name / job / role
            if (uiInfoName != null && uiInfoName.text != piNameLine)
            {
                uiInfoName.text = piNameLine;
            }

            if (uiInfoJob != null && uiInfoJob.text != piJobLine)
            {
                uiInfoJob.text = piJobLine;
            }

            int role = LocalJob == CharacterJob.Muse ? 76 : 74;

            if (role != uiInfoRoleShown && uiInfoRole != null)
            {
                uiInfoRoleShown = role;
                var p = uiInfoAtlas.Piece(UiInfoProfile + role);
                uiInfoRole.sprite = uiInfoAtlas.Sprite(UiInfoProfile + role);
                uiInfoRole.enabled = uiInfoRole.sprite != null;

                if (p != null)
                {
                    uiInfoRole.rectTransform.sizeDelta = new Vector2(p.w, p.h);
                    uiInfoRole.rectTransform.anchoredPosition = new Vector2(p.ox, -p.oy);
                }
            }

            // stats (texts change only when PiRefreshStats rebuilt them)
            for (int i = 0; i < 16; i++)
            {
                var t = uiInfoStatValue[i];
                string val = piStatValues[i] ?? "";

                if (t != null && t.text != val)
                {
                    t.text = val;
                }

                var color = piStatBuffed[i] ? UiInfoStatBuffed : Color.white;

                if (t != null && t.color != color)
                {
                    t.color = color;
                }
            }

            UpdateUiInfoTip();
        }

        bool BuildUiInfo()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (uiInfoAtlas == null)
            {
                uiInfoAtlas = UiAtlas.Load("UiInfo/uiinfo");
            }

            uiInfoLayout = uiInfoAtlas != null ? uiInfoAtlas.Layout("ui/characterinfowindow/characterinfowindow_2021.xui") : null;

            if (uiInfoLayout == null)
            {
                uiInfoBuildFailed = true;
                Debug.LogError("[UI_LAYER] info window layout missing (Tools/ImportXuiUi.py info)");
                return false;
            }

            ui.EnsureEventSystem();
            uiInfoF = new UiFactory(ui, uiInfoAtlas);
            var L = uiInfoLayout;
            var nodes = L.Nodes;
            uiInfoRoot = new GameObject("Character info (characterinfowindow_2021.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)uiInfoRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            uiInfoWindow = uiInfoF.Node(rootRect, "CharacterInfoWindow", UiInfoX, UiInfoY, UiInfoW, UiInfoH);
            var block = uiInfoWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial; // raycast block
            UiChrome(uiInfoF, uiInfoWindow, UiInfoW, UiInfoH, "캐릭터 정보 (M)", () => infoWindow = false);   // <20::chn_NDC_ui_33>
            var body = uiInfoF.Node(uiInfoWindow, "body", 1, 26, UiInfoW - 1, UiInfoH - 26);
            uiInfoView = XuiBuilder.Build(uiInfoF, L, body, -1, UiInfoSkip);
            var v = uiInfoView;
            // tabs: captions at the tab group (6,4) + ButtonPos, ButtonSize
            int group = L.Find("999");
            bool first = true;

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].parent != group || nodes[i].cls != "CNTab" || !L.AttrBool(i, "IsVisible", true))
                {
                    continue;
                }

                var bp = XuiBuilder.Vec(L.Attr(i, "ButtonPos"));
                var bs = XuiBuilder.Vec(L.Attr(i, "ButtonSize"));
                var t = uiInfoF.Text(body, "tab " + L.Attr(i, "ButtonName"), nodes[group].x + bp.x, nodes[group].y, bs.x, bs.y, 11,
                 first ? UiInvTabOn : new Color(UiInvTabOff.r, UiInvTabOff.g, UiInvTabOff.b, .5f), true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = L.Attr(i, "ButtonName") ?? "";
                first = false;
            }

            int page = L.Find("1000");
            int container = -1;

            for (int i = page + 1; i < nodes.Length && page >= 0; i++)
            {
                if (nodes[i].parent == page && nodes[i].cls == "UIContainer")
                {
                    container = i;
                    break;
                }
            }

            var c = container >= 0 ? v.Rects[container] : null;
            // #38 at ControlScale 90 %
            int smallAt = c != null ? L.Find("194", container) : -1;

            if (smallAt >= 0 && v.Rects[smallAt] != null)
            {
                v.Rects[smallAt].localScale = new Vector3(.9f, .9f, 1);
            }

            // the PC preview between DefaultEffect #178 and the slot art #14 (CharInfoClipArea 1,43 262 x 175)
            if (c != null)
            {
                uiInfoClip = uiInfoF.Node(c, "character (CharInfoClipArea)", 1, 43, 262, 175);
                var fx = v.Rect("DefaultEffect");

                if (fx != null && fx.parent == c)
                {
                    uiInfoClip.SetSiblingIndex(fx.GetSiblingIndex() + 1);
                }

                uiInfoChar = uiInfoClip.gameObject.AddComponent<RawImage>();
                uiInfoChar.raycastTarget = false;
                uiInfoChar.material = ui.GraphicMaterial;
                uiInfoChar.enabled = false;

                // equipment cells
                for (int k = 0; k < 13; k++)
                {
                    int cell = L.Find(UiInfoCells[k], container);

                    if (cell < 0 || v.Rects[cell] == null)
                    {
                        continue;
                    }

                    var icon = UiInfoRaw(v.Rects[cell], "icon", 0, 0, 28, 28);
                    uiInfoSlotIcon[k] = icon;
                    var s = icon.gameObject.AddComponent<UiSlot>();
                    s.Index = k;
                    s.Hovered = (kk, on) => uiInfoTipKey = on ? piSlotTip[kk] : 0;
                }
            }

            // CharacterTextPanel: sortType 1 centres on Pos.x + stringLenth / 2 (name 160, job 110), not on the 88 px Size box
            uiInfoName = v.Text("CharacterTextPanel/CharacterNameText");

            if (uiInfoName != null)
            {
                uiInfoName.rectTransform.sizeDelta = new Vector2(160, 11);
            }

            uiInfoJob = v.Text("CharacterTextPanel/CharacterJobText");

            if (uiInfoJob != null)
            {
                uiInfoJob.rectTransform.sizeDelta = new Vector2(110, 11);
            }

            var adventure = v.Text("CharacterTextPanel/AdventureNameText");

            if (adventure != null)
            {
                adventure.text = "";
            }

            uiInfoRole = v.Image("CharacterTextPanel/CharacterRoleImage");
            uiInfoRoleShown = -1;
            // stat rows in the CNTree 104 rect
            var tree = v.Rect("Status_Control/104");

            if (tree != null)
            {
                for (int i = 0; i < 16; i++)
                {
                    float x = 6 + i / 8 * 127, y = 2 + i % 8 * 18;
                    var label = uiInfoF.Text(tree, "label", x, y, 70, 16, 11, UiInfoStatLabel, false, 0);
                    label.alignment = TextAnchor.MiddleLeft;
                    label.text = PiStatLabels[i];
                    var value = uiInfoF.Text(tree, "value", x + 60, y, 60, 16, 11, Color.white, false, 2);
                    value.alignment = TextAnchor.MiddleRight;
                    value.text = "";
                    uiInfoStatValue[i] = value;
                }
            }

            // DetailInfoPanel: disabled frames at DisableImgOffset, x ImageXScale
            foreach (var id in new[] { "ExpertJobButton", "AnalysisDamageButton", "PvpInfoButton", "AdditionalInfoButton", "honorButton" })
            {
                int bi = L.Find(id);

                if (bi < 0 || v.Buttons[bi] == null)
                {
                    continue;
                }

                var b = v.Buttons[bi];
                float sx = L.AttrFloat(bi, "ImageXScale", 1), sy = L.AttrFloat(bi, "ImageYScale", 1);

                if (id == "AnalysisDamageButton")
                {
                    // 2026-12-09 (user: "내 정보창에 전투 정보 누르면 보일걸?"): 전투 opens the 전투 리포트 (ui/skill/skillanalysisreporter.xui,
                    //  RaidDemoApp.TrainingWindows.cs) in a raid or the 수련의 방; it counts from the raid's start
                    if (b.Face != null)
                    {
                        b.Face.rectTransform.localScale = new Vector3(sx, sy, 1);
                    }

                    b.Clicked = ToggleBattleReport;
                    b.Refresh();
                    continue;
                }

                var p = uiInfoAtlas.Piece(L.Img(bi, "DisableImg"));
                b.FaceOffset = XuiBuilder.Vec(L.Attr(bi, "DisableImgOffset")) + (p != null
                    ? new Vector2(p.ox * sx, p.oy * sy)
                    : Vector2.zero);

                if (b.Face != null)
                {
                    b.Face.rectTransform.localScale = new Vector3(sx, sy, 1);
                }

                b.Interactable = false;
                b.Refresh();
            }

            BuildUiInfoTooltip(rootRect);
            ui.Adopt(uiInfoRoot, UiLayer.Window);
            uiInfoSlotSig = -1;
            uiInfoTipShown = -1;
            FlowRecord("UiInfoBuilt nodes=" + nodes.Length);
            return true;
        }

        RawImage UiInfoRaw(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = uiInfoF.Node(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.material = UiLayers.GraphicMaterial;
            img.enabled = false;
            img.raycastTarget = true;
            img.color = Color.white;
            return img;
        }

        void BuildUiInfoTooltip(RectTransform root)
        {
            const string board = "interface2/tooltipequipment/tooltip.img#7";
            uiInfoTip = uiInfoF.Node(root, "tooltip (avatarinventooltip.xui Popup)", 0, 0, 239, 100);
            var p = uiInfoAtlas.Piece(board);
            uiInfoTipBoard = uiInfoF.Stretch(
                uiInfoTip,
                "board",
                board,
                0,
                0,
                239,
                100,
                p != null ? new Vector4(4, p.h - 26, p.w - 26, 4) : Vector4.zero);
            uiInfoTipIcon = UiInfoRaw(uiInfoTip, "icon", 10, 10, 28, 28);
            uiInfoTipIcon.raycastTarget = false;
            uiInfoTipTitle = uiInfoF.Text(uiInfoTip, "title", 44, 9, 187, 16, 12, Color.white, true, 0);
            uiInfoTipSub = uiInfoF.Text(uiInfoTip, "sub", 44, 26, 187, 13, 11, UiInvTabOn, false, 0);
            uiInfoF.Frame(uiInfoTip, "line", "interface2/tooltipequipment/tooltipequipment.img#0", 24, 46);
            uiInfoTipBody = uiInfoF.Text(uiInfoTip, "body", 12, 52, 215, 20, 11, UiInvBody, false, 0);
            uiInfoTipBody.horizontalOverflow = HorizontalWrapMode.Wrap;

            foreach (var g in uiInfoTip.GetComponentsInChildren<Graphic>(true))
            {
                g.raycastTarget = false;
            }

            uiInfoTip.gameObject.SetActive(false);
        }

        void UpdateUiInfoTip()
        {
            if (uiInfoTipKey == 0)
            {
                if (uiInfoTip.gameObject.activeSelf)
                {
                    uiInfoTip.gameObject.SetActive(false);
                }

                uiInfoTipShown = -1;
                return;
            }

            var t = PiTipOf(uiInfoTipKey);

            if (t.title.Length == 0)
            {
                UhShow(uiInfoTip, false);
                return;
            }

            if (uiInfoTipShown != uiInfoTipKey)
            {
                uiInfoTipShown = uiInfoTipKey;
                uiInfoTipTitle.text = t.title;
                uiInfoTipTitle.color = t.color;
                uiInfoTipSub.text = t.sub;
                uiInfoTipBody.text = t.body;
                UiInvIcon(uiInfoTipIcon, t.icon);
                float bodyH = Mathf.Ceil(uiInfoTipBody.preferredHeight);
                uiInfoTipBody.rectTransform.sizeDelta = new Vector2(215, bodyH);
                float h = 14 + 34 + 6 + bodyH + 12;
                uiInfoTip.sizeDelta = new Vector2(239, h);
                uiInfoTipBoard.rectTransform.sizeDelta = new Vector2(239, h);
            }

            UhShow(uiInfoTip, true);
            uiInfoTip.SetAsLastSibling();
            var root = (RectTransform)uiInfoRoot.transform;
            Vector2 local;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                root,
                Input.mousePosition,
                UiLayers.LayerCamera(UiLayer.Window),
                out local))
            {
                var size = root.rect.size;
                float x = local.x + size.x * .5f + 14, y = size.y * .5f - local.y + 14;
                var s = uiInfoTip.sizeDelta;

                if (x + s.x > size.x)
                {
                    x = x - 28 - s.x - 6;
                }

                if (y + s.y > size.y)
                {
                    y = Mathf.Max(0, size.y - s.y);
                }

                uiInfoTip.anchoredPosition = new Vector2(x, -y);
            }
        }

        // OnGUI (Repaint, DrawOriginalInfoWindow): the PC preview into a screen-size texture at the clip control's place (as the inventory).
        void UiInfoRenderCharacter()
        {
            if (uiInfoClip == null || uiInfoRoot == null || !uiInfoRoot.activeInHierarchy || UiLayers == null)
            {
                return;
            }

            var r = UiLayers.ScreenRect(uiInfoClip);

            if (r.width < 2)
            {
                return;
            }

            if (uiInfoCharRT == null || uiInfoCharRT.width != Screen.width || uiInfoCharRT.height != Screen.height)
            {
                if (uiInfoCharRT != null)
                {
                    uiInfoCharRT.Release();
                    Destroy(uiInfoCharRT);
                }

                uiInfoCharRT = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32) { name = "Info character" };
            }

            var previous = RenderTexture.active;
            var saved = GUI.matrix;
            var color = GUI.color;

            try
            {
                RenderTexture.active = uiInfoCharRT;
                GL.Clear(false, true, new Color(0, 0, 0, 0));
                float k = r.height / 175f;
                GUI.matrix = Matrix4x4.TRS(new Vector3(r.x, r.y, 0), Quaternion.identity, new Vector3(k, k, 1));
                GUI.color = Color.white;
                PiCharacter(new Rect(0, 0, 262, 175), 135, 159); // feet at CharInfoPos (136,202) relative to the clip (1,43)
            }
            finally
            {
                RenderTexture.active = previous;
                GUI.matrix = saved;
                GUI.color = color;
            }

            uiInfoChar.texture = uiInfoCharRT;
            uiInfoChar.uvRect = new Rect(r.x / Screen.width, 1f - r.yMax / Screen.height, r.width / Screen.width, r.height / Screen.height);
            uiInfoChar.enabled = true;
        }

        // ---- QA: --qa-ui-menus (auto flow client, private town after equipping; runs after --qa-ui-windows when both are given) ----------
        //  ui-info.png, ui-info-tip.png (worn weapon), ui-esc-menu.png, ui-channel.png, ui-channel-list.png (ch03 list open). A capture is read at
        //  the end of its frame, so every state change happens one step after the capture before it.
        int umqStep = -1;
        float umqAt;
        static readonly bool UmqOn = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-ui-menus") >= 0;

        bool UiMenusQa()
        {
            if (!UmqOn || umqStep >= 100)
            {
                return false;
            }

            float now = Time.realtimeSinceStartup;

            if (umqStep < 0)
            {
                if (TownArrivalActive)
                {
                    return true;
                }

                umqStep = 0;
                umqAt = now + 1f;
            }

            if (now < umqAt)
            {
                return true;
            }

            FlowRecord("UiMenusQa step=" + umqStep);

            switch (umqStep)
            {
                case 0:
                    infoWindow = true;
                    UmqNext(1.2f);
                    break;
                case 1:
                    Capture("ui-info.png");
                    uiInfoTipKey = piSlotTip[PiWeaponSlot];
                    UmqNext(.5f);
                    break;
                case 2:
                    uiInfoTipKey = piSlotTip[PiWeaponSlot];
                    Capture("ui-info-tip.png");
                    UmqNext(.4f);
                    break;
                case 3:
                    uiInfoTipKey = 0;
                    infoWindow = false;
                    pauseMenu = true;
                    UmqNext(1f);
                    break;
                case 4:
                    Capture("ui-esc-menu.png");
                    UmqNext(.4f);
                    break;
                case 5:
                    SmRun(4);
                    UmqNext(1.5f);
                    break;   // 채널선택: closes the menu, opens the channel window
                case 6:
                    Capture("ui-channel.png");
                    UmqNext(.4f);
                    break;
                case 7:
                    if (chList != null)
                    {
                        chList.gameObject.SetActive(true);
                    }

                    UmqNext(.6f);
                    break;
                case 8:
                    Capture("ui-channel-list.png");
                    UmqNext(.4f);
                    break;
                case 9:
                    if (chList != null)
                    {
                        chList.gameObject.SetActive(false);
                    }

                    channelOpen = pauseMenu = false;
                    UmqNext(.5f);
                    break;
                default:
                    umqStep = 100;
                    flowAt = Time.realtimeSinceStartup - 4.5f;
                    FlowRecord("UiMenusQaDone");
                    return false;
            }

            return true;
        }
        bool UmqActive => UmqOn && umqStep >= 0 && umqStep < 100;

        void UmqNext(float wait)
        {
            umqStep++;
            umqAt = Time.realtimeSinceStartup + wait;
        }
    }
}
