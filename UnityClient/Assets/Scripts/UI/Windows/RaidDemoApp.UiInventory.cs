using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 phase 4.9 follow-up 3 (task 2): the inventory window (I) in uGUI at the original layout. Docs "4.9 후속 3".
    //  Data: Tools/ImportXuiUi.py group "inv" (Resources/UiInv): ui/inventory/iteminventorywindow_2021.xui + inventory_item_2021 / item_pocket /
    //  inventory_bottom_2021 (tab 0 contents), tooltip chrome ui/inventory/tooltips/avatarinventooltip.xui, built with XuiBuilder.
    //  - Window place: POPUPWINDOW AlignOffset 473,49 (HAlign LEFT / VAlign TOP) = the chrome's top-left, as the IMGUI window did.
    //    Chrome = the engine-drawn POPUPWINDOW frame (not in the data): windowcommon #0..#8 frame, #12 title bar, #42 / #43 close, as the warp
    //    portal and the raid mode window. Title = the main tab string <20::inventory_main_tab01> "인벤토리" (the xui has no title string).
    //  - Main tabs / pocket tabs: CNTab ButtonName strings at the tab group Pos + ButtonPos (51 x 21 / 48 x 21). Line-type tab art is
    //    engine-drawn: captions only. The focus highlights (main / sub / side / equip / grid TabHighlight, NinePatch #163) are the
    //    engine's guide focus boxes: hidden.
    //    Caption colours: selected 214,197,146 / other 143,124,83 (the window family's caption colours, xui CNCheckBox UpColor / tooltip
    //    title colour; their use on Line tabs is an estimate). 아바타 opens the wardrobe (flowWardrobe); 서약 / 크리쳐 have no content here.
    //  - Equipment cells: CNUIControlGroup 1101 IControls (28 x 28); cell -> part read from the silhouette #21 (as before, piSlotKeys).
    //    Right click / double click a filled cell = take it off (PiUnequip). Hover = tooltip.
    //  - Character: the PC preview (PiCharacter, the world sprite path) is drawn by OnGUI into a screen-size render texture at the place of
    //    the CharClipArea control (DrawPcInventoryWindow -> UiInvRenderCharacter); a RawImage shows that part of it between CharacterEffect
    //    #178 and the part silhouette #21, as the IMGUI order.
    //  - Bag: pocket_back NinePatch #83, pocket_grid 31 x 31 cells (8 columns; the grid has no cell picture: inventory.img #49), 4 rows (GridRow 5
    //    overlaps the bottom bar), mouse wheel scrolls; right click / double click = PiEquip. All tabs share the authoritative server bag.
    //  - Bottom bar: imgBG #27, 무게 + weight gauge (empty: no weight in this game), the "%s 점 / 세라 / 골드" texts blank (no currency),
    //    buttons with no function shown disabled (as the HUD menu buttons).
    //  - Side: 무기고 (EquipmentJournal) opens the weapon collection; 장비시뮬 / 모험도감 disabled; 백과사전 / 스토리북 (1307..1311: one is
    //    chosen by the engine at the same place) and the NEW tags / notice dots are hidden.
    //  - Checkboxes 1200 / 1201 / 1205 (avatar view switches, no function) and EquipmentSpecificityButton: disabled. SetInfoButton: hover =
    //    the worn set's tooltip. Radio 1113: first cell checked (checkedButtonIndex 0), no function.
    //  - Tooltip: ToolTip.img #7 nine-patch (4..26), width 239, separator tooltipequipment.img #0; title in the item's rarity colour, sub line
    //    214,197,146, body 160,132,75 (avatarinventooltip.xui title / body colours). Contents = PiTipOf (unchanged).
    public sealed partial class RaidDemoApp
    {
        UiAtlas uiInvAtlas;
        UiFactory uiInvF;
        GameObject uiInvRoot;
        RectTransform uiInvWindow, uiInvClip, uiInvTip;
        XuiView uiInvView;
        RawImage uiInvChar;
        RenderTexture uiInvCharRT;
        readonly RawImage[] uiInvSlotIcon = new RawImage[13];
        readonly RawImage[] uiInvBagIcon = new RawImage[32];
        readonly Text[] uiInvQuantity = new Text[32], uiInvAbbreviation = new Text[32];
        const int MaterialsPocket = 2, CubePocket = 5;
        RectTransform uiInvCubes;
        int uiInvCubeRow, uiInvCubeRowShown = -1;
        bool uiInvCubesClosed;
        readonly RawImage[] uiInvCubeIcons = new RawImage[16];
        readonly Text[] uiInvCubeLabels = new Text[16], uiInvCubeCounts = new Text[16];
        readonly List<Text> uiInvPocketTabs = new List<Text>();
        Image uiInvTipBoard, uiInvTipLine;
        RawImage uiInvTipIcon;
        Text uiInvTipTitle, uiInvTipSub, uiInvTipBody;
        long uiInvTipKey, uiInvTipShown = -1;
        int uiInvStamp = -10, uiInvBagSig = int.MinValue, uiInvRowShown = -1, uiInvPocketShown = -1, uiInvSlotSig = -1;
        const float UiInvW = 264, UiInvH = 467, UiInvTitle = 26;
        static readonly Color UiInvTabOn = new Color32(
            214,
            197,
            146,
            255),
            UiInvTabOff = new Color32(143, 124, 83, 255),
            UiInvBody = new Color32(160, 132, 75, 255);
        // xui Group 1101 cell order -> piSlotKeys index (cell 12 = the small 20 x 20 sub-weapon / shield cell: no part in this game)
        static readonly int[] UiInvCellSlot = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 9, 12, -1, 11 };
        static readonly HashSet<string> UiInvSkip = new HashSet<string> { "AvatarGuideTooltip", "EventResourcePanel", "control_sort_option", "guideBoard",
   "1307", "1308", "1309", "1310", "1311", "BTN_SEARCH_ON", "slotExpansionAdButton", "9203", "weight_ani", "1700", "1402", "1405", "1701",
   "SetEquipmentInfo", "mainTabHighlight", "subTabHighlight", "gridHighlight", "equipHighlight", "sideTabHighlight", "monsterCollecitonNotiIcon", "invalidSwitchingNotiIcon", "noticeImage", "icon_new", "CharClipArea" };
        const string UiInvW1 = "interface/windowcommon.img#";

        bool UiInvWant => UhFresh(uiInvStamp) && inventoryWindow && !weaponCollectionOpen;

        void UpdateUiInventory()
        {
            if (!UiInvWant)
            {
                if (uiInvRoot != null && uiInvRoot.activeSelf)
                {
                    uiInvRoot.SetActive(false);
                    uiInvTipKey = 0;
                }

                return;
            }

            if (uiInvRoot == null && !BuildUiInventory())
            {
                return;
            }

            if (!uiInvRoot.activeSelf)
            {
                uiInvCubesClosed = false;
                uiInvRoot.SetActive(true);
                UiWindowAnim.Attach(uiInvWindow.gameObject).Open();
            }

            RefreshUiInventory();
        }

        bool BuildUiInventory()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (uiInvAtlas == null)
            {
                uiInvAtlas = UiAtlas.Load("UiInv/uiinv");
            }

            if (uiInvAtlas == null)
            {
                return false;
            }

            ui.EnsureEventSystem();
            uiInvF = new UiFactory(ui, uiInvAtlas);
            uiInvRoot = new GameObject("Inventory (iteminventorywindow_2021.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)uiInvRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            uiInvWindow = uiInvF.Node(rootRect, "ItemInventoryWindow", 473, 49, UiInvW, UiInvH); // AlignOffset 473,49 from the top-left
            var block = uiInvWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial; // raycast block
            UiChrome(uiInvF, uiInvWindow, UiInvW, UiInvH, "인벤토리", () => inventoryWindow = false);
            var body = uiInvF.Node(uiInvWindow, "body", 6, UiInvTitle, 258, 427);
            var layout = uiInvAtlas.Layout("ui/inventory/iteminventorywindow_2021.xui");
            uiInvView = XuiBuilder.Build(uiInvF, layout, body, -1, UiInvSkip);
            var v = uiInvView;
            // main tabs (CNTabGroup 0 at 10,4)
            string[] mains = { "인벤토리", "서약", "아바타", "크리쳐" };
            float[] mainX = { -13, 40, 94, 142 };

            for (int k = 0; k < 4; k++)
            {
                var t = uiInvF.Text(
                    body,
                    "tab " + mains[k],
                    10 + mainX[k] + (k == 0 ? 1 : 0),
                    4,
                    51,
                    21,
                    11,
                    k == 0 ? UiInvTabOn : UiInvTabOff,
                    true,
                    1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = mains[k];

                if (k == 2)
                {
                    t.raycastTarget = true;
                    var b = t.gameObject.AddComponent<UiSlot>();
                    b.Clicked = (i, btn, n) =>
                    {
                        if (btn == 0 && flowMode)
                        {
                            flowWardrobe = true;
                        }
                    };
                }
                else if (k != 0)
                {
                    t.color = new Color(UiInvTabOff.r, UiInvTabOff.g, UiInvTabOff.b, .5f);
                }
            }

            // equipment cells
            int group = layout.Find("1101");
            int cell = 0;

            for (int i = 0; i < layout.Nodes.Length && group >= 0; i++)
            {
                if (layout.Nodes[i].parent != group)
                {
                    continue;
                }

                int slot = cell < UiInvCellSlot.Length ? UiInvCellSlot[cell] : -1;
                cell++;

                if (slot < 0)
                {
                    continue;
                }

                var r = v.Rects[i];

                if (r == null)
                {
                    continue;
                }

                var icon = UiInvRaw(r, "icon", 0, 0, 28, 28);
                uiInvSlotIcon[slot] = icon;
                var s = icon.gameObject.AddComponent<UiSlot>();
                s.Index = slot;
                s.Hovered = (k, on) => UiInvHover(on ? piSlotTip[k] : 0);
                s.Clicked = (k, btn, n) =>
                {
                    if (piSlotTip[k] != 0 && (btn == 1 || n == 2))
                    {
                        PiUnequip(k);
                    }
                };
            }

            // character preview between CharacterEffect #178 and the silhouette #21
            uiInvClip = uiInvF.Node(v.Rects[layout.Find("1403")].parent, "character (CharClipArea)", -2, 44, 245, 175);
            var fx = v.Rect("CharacterEffect");

            if (fx != null)
            {
                uiInvClip.SetSiblingIndex(fx.GetSiblingIndex() + 1);
            }

            uiInvChar = uiInvClip.gameObject.AddComponent<RawImage>();
            uiInvChar.raycastTarget = false;
            uiInvChar.material = ui.GraphicMaterial;
            uiInvChar.enabled = false;

            // checkboxes / buttons without a function in this game
            foreach (var id in new[]
            {
                "1200",
                "1201",
                "1205",
                "EquipmentSpecificityButton",
                "9201",
                "9205",
                "BTN_SEARCH_OFF",
                "9200",
                "9206",
                "BTN_AVT_FILTER",
                "equipSimulator",
                "monsterCollection"
            })
            {
                var b = v.Button(id);

                if (b != null)
                {
                    b.Interactable = false;
                }
            }

            int radio = layout.Find("1113");

            for (int i = 0, n = 0; i < layout.Nodes.Length && radio >= 0; i++)
            {
                if (layout.Nodes[i].parent == radio && v.Buttons[i] != null)
                {
                    v.Buttons[i].Checked = n++ == 0;
                    v.Buttons[i].Refresh();
                    var g = v.Buttons[i].GetComponent<Image>();

                    if (g != null)
                    {
                        g.raycastTarget = false;
                    }
                }
            }

            var setInfo = v.Button("SetInfoButton");

            if (setInfo != null)
            {
                setInfo.Hovered = on => UiInvHover(on && RaidPcLoadout.SetById(piSlotSet) != null ? PiKey(3, piSlotSet) : 0);
            }

            var journal = v.Button("EquipmentJournal");

            if (journal != null)
            {
                journal.Clicked = () =>
                {
                    weaponCollectionOpen = true;
                    weaponCollectionPage = 0;
                };
            }

            foreach (var id in new[] { "9301", "9302", "9303", "9304" })
            {
                var t = v.Text(id);

                if (t != null)
                {
                    t.text = "";
                }
            } // 점 / 세라 do not exist here; 9304 "%s 골드" = the carried gold (RefreshUiInventory)
            uiInvGold = v.Text("9304");
            uiInvGoldShown = long.MinValue;

            // sortType 2 right-aligns inside stringLenth (100), not the 150 px Size box: x 141 + 150 runs 42 px past the 258 px window (as 9302 / 9303 use 85)
            if (uiInvGold != null)
            {
                int len;
                int.TryParse(layout.Attr(layout.Find("9304"), "stringLenth", "100"), out len);
                uiInvGold.rectTransform.sizeDelta = new Vector2(len > 0 ? len : 100, uiInvGold.rectTransform.sizeDelta.y);
                uiInvGold.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            var weight = v.Gauge("9100");

            if (weight != null)
            {
                weight.fillAmount = 0;
            }

            // pocket tabs (pocket_group, 48 x 21) + highlight, grid cells
            int pocketGroup = layout.Find("pocket_group");
            var pg = v.Rects[pocketGroup];
            string[] pockets = PiPocketNames;
            uiInvPocketTabs.Clear();

            for (int k = 0; k < CubePocket; k++)
            {
                var t = uiInvF.Text(pg, "tab " + pockets[k], 48 * k, 0, 48, 21, 11, UiInvTabOff, true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = pockets[k];
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Index = k;
                s.Clicked = (i, btn, n) =>
                {
                    if (btn == 0)
                    {
                        piPocket = i;
                        uiInvCubesClosed = false;
                        uiInvCubeRow = 0;
                        piRow = 0;
                    }
                };
                uiInvPocketTabs.Add(t);
            }

            BuildInventoryCells(v.Rect("pocket_grid"), false, uiInvBagIcon, uiInvAbbreviation, uiInvQuantity);
            uiInvCubes = uiInvF.Node(uiInvWindow, "CubeInventory", -148, 274, 146, 166);
            var cubeBlock = uiInvCubes.gameObject.AddComponent<Image>();
            cubeBlock.color = Color.clear;
            cubeBlock.material = ui.GraphicMaterial;
            UiChrome(uiInvF, uiInvCubes, 146, 166, "큐브 인벤토리", () => { uiInvCubesClosed = true; UiInvHover(0); });
            var cubeGrid = uiInvF.Node(uiInvCubes, "cube_grid", 10, 30, 126, 126);
            BuildInventoryCells(cubeGrid, true, uiInvCubeIcons, uiInvCubeLabels, uiInvCubeCounts);
            uiInvCubes.gameObject.SetActive(false);

            BuildUiInvTooltip(rootRect);
            ui.Adopt(uiInvRoot, UiLayer.Window);
            uiInvBagSig = int.MinValue;
            uiInvRowShown = uiInvPocketShown = uiInvSlotSig = -1;
            uiInvTipShown = -1;
            FlowRecord("UiInventoryBuilt nodes=" + layout.Nodes.Length);
            return true;
        }

        void BuildInventoryCells(RectTransform gridNode, bool cube, RawImage[] icons, Text[] labels, Text[] quantities)
        {
            int columns = cube ? 4 : 8;
            for (int c = 0; c < icons.Length; c++)
            {
                float x = 1 + c % columns * 31, y = 1 + c / columns * 31;
                uiInvF.Frame(gridNode, "cell", "interface/newstyle/windows/inventory/inventory.img#49", x, y);
                var icon = UiInvRaw(gridNode, "item", x + 1, y + 1, 28, 28);
                icons[c] = icon;
                var label = uiInvF.Text(gridNode, "name", x, y, 30, 16, 11, UiInvTabOn, true, 1);
                label.alignment = TextAnchor.MiddleCenter;
                labels[c] = label;
                var quantity = uiInvF.Text(gridNode, "count", x - 1, y + 15, 31, 14, 10, Color.white, true, 2);
                quantity.alignment = TextAnchor.MiddleRight;
                quantity.resizeTextForBestFit = true;
                quantity.resizeTextMinSize = 7;
                quantity.resizeTextMaxSize = 10;
                quantities[c] = quantity;
                var s = icon.gameObject.AddComponent<UiSlot>();
                s.Index = c;
                s.DragStarted = k =>
                {
                    var items = cube ? piPockets[CubePocket] : PiVisibleItems;
                    int at = (cube ? uiInvCubeRow : piRow) * columns + k;
                    if (at < items.Count) VaultBeginDrag(s, items[at], null, icon.texture);
                };
                s.DragEnded = k => VaultEndDrag();
                s.Dropped = (k, source) => VaultDrop(source, 0);
                s.Hovered = (k, on) =>
                {
                    int at = (cube ? uiInvCubeRow : piRow) * columns + k;
                    var items = cube ? piPockets[CubePocket] : PiVisibleItems;
                    UiInvHover(on && at < items.Count
                    ? PiItemKey(items[at])
                    : 0);
                };
                s.Clicked = (k, btn, n) =>
                {
                    int at = (cube ? uiInvCubeRow : piRow) * columns + k;
                    var items = cube ? piPockets[CubePocket] : PiVisibleItems;

                    if (at < items.Count
                    && (btn == 1 || n == 2)
                    && !AuctionTakesItem(items[at])
                    && !GoldTradeTakesItem(items[at])
                    && !VaultMailTakesItem(items[at]))
                    {
                        var item = items[at];
                        if (piPocket == 0 || item.TemplateId == RaidGoldShop.StarterId || RaidElementGrantData.Cards.ContainsKey(item.TemplateId)
                            || (item.TemplateId >= 3033 && item.TemplateId <= 3036)
                            || System.Array.Exists(TownSupplyCatalog.Products, p => p.Template == item.TemplateId))
                            PiEquip(item);
                    }

                }; // shop / trade open: sell / offer; vault / mail open: deposit / attach
                s.Scrolled = (k, d) =>
                {
                    int count = (cube ? piPockets[CubePocket] : PiVisibleItems).Count;
                    int row = Mathf.Clamp((cube ? uiInvCubeRow : piRow) + (d < 0 ? 1 : -1),
                        0, Mathf.Max(0, (count + columns - 1) / columns - 4));
                    if (cube) uiInvCubeRow = row;
                    else piRow = row;
                };
            }
        }

        void RefreshInventoryCells(bool cube, RawImage[] icons, Text[] labels, Text[] quantities)
        {
            var items = cube ? piPockets[CubePocket] : PiVisibleItems;
            int offset = cube ? uiInvCubeRow * 4 : piRow * 8;
            for (int c = 0; c < icons.Length; c++)
            {
                int at = offset + c;
                var item = at < items.Count ? items[at] : null;
                var icon = item == null ? null : PiItemIcon(item);
                UiInvIcon(icons[c], icon);
                string label = item?.TemplateId == RaidGoldShop.BoundRemyId ? "귀속" :
                    item != null && icon == null ? PiItemName(item).Replace(" ", "") : "";
                labels[c].text = label.Substring(0, Mathf.Min(2, label.Length));
                quantities[c].text = item == null || piPocket == 0 ? "" :
                    item.Count >= 100000 ? (item.Count / 10000) + "만" : item.Count.ToString();
            }
        }

        RawImage UiInvRaw(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = uiInvF.Node(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.material = UiLayers.GraphicMaterial;
            img.enabled = false;
            img.raycastTarget = true;
            img.color = Color.white;
            return img;
        }

        static void UiInvIcon(RawImage img, Texture2D tex)
        {
            // a RawImage stays enabled (transparent) as the cell's raycast target when the cell is empty
            if (img.texture != tex)
            {
                img.texture = tex;
            }

            img.color = tex != null ? Color.white : Color.clear;

            if (!img.enabled)
            {
                img.enabled = true;
            }
        }

        // the engine-drawn POPUPWINDOW chrome (windowcommon #0..#8, #12 title bar, #42 / #43 close), shared by the uGUI windows of this round
        void UiChrome(UiFactory f, RectTransform window, float w, float h, string title, System.Action close)
        {
            const string W = UiInvW1;
            float c = 10;
            f.Stretch(window, "frame_4", W + 4, c, c, w - 2 * c, h - 2 * c);
            f.Stretch(window, "frame_0", W + 0, 0, 0, c, c);
            f.Stretch(window, "frame_1", W + 1, c, 0, w - 2 * c, c);
            f.Stretch(window, "frame_2", W + 2, w - c, 0, c, c);
            f.Stretch(window, "frame_3", W + 3, 0, c, c, h - 2 * c);
            f.Stretch(window, "frame_5", W + 5, w - c, c, c, h - 2 * c);
            f.Stretch(window, "frame_6", W + 6, 0, h - c, c, c);
            f.Stretch(window, "frame_7", W + 7, c, h - c, w - 2 * c, c);
            f.Stretch(window, "frame_8", W + 8, w - c, h - c, c, c);
            f.Stretch(window, "title", W + 12, 1, 1, w - 2, 24);
            var t = f.Text(window, "title_text", 12, 2, w - 40, 22, 13, WarpPortalTitle, false, 1);
            t.alignment = TextAnchor.MiddleCenter;
            t.text = title;
            var x = f.Button(window, "close_button", w - 20, 7, 12, 11, W + 42, W + 43, W + 43, W + 42, Vector2.zero);
            x.Clicked = close;
        }

        void BuildUiInvTooltip(RectTransform root)
        {
            uiInvTip = uiInvF.Node(root, "tooltip (avatarinventooltip.xui Popup)", 0, 0, 239, 100);
            var p = uiInvAtlas.Piece("interface2/tooltipequipment/tooltip.img#7");
            uiInvTipBoard = uiInvF.Stretch(
                uiInvTip,
                "board",
                "interface2/tooltipequipment/tooltip.img#7",
                0,
                0,
                239,
                100,
                p != null ? new Vector4(4, p.h - 26, p.w - 26, 4) : Vector4.zero);
            uiInvTipIcon = UiInvRaw(uiInvTip, "icon", 10, 10, 28, 28);
            uiInvTipIcon.raycastTarget = false;
            uiInvTipTitle = uiInvF.Text(uiInvTip, "title", 44, 9, 187, 16, 12, Color.white, true, 0);
            uiInvTipSub = uiInvF.Text(uiInvTip, "sub", 44, 26, 187, 13, 11, UiInvTabOn, false, 0);
            uiInvTipLine = uiInvF.Frame(uiInvTip, "line", "interface2/tooltipequipment/tooltipequipment.img#0", 24, 46);
            uiInvTipBody = uiInvF.Text(uiInvTip, "body", 12, 52, 215, 20, 11, UiInvBody, false, 0);
            uiInvTipBody.horizontalOverflow = HorizontalWrapMode.Wrap;

            foreach (var g in uiInvTip.GetComponentsInChildren<Graphic>(true))
            {
                g.raycastTarget = false;
            }

            uiInvTip.gameObject.SetActive(false);
        }

        void UiInvHover(long key)
        {
            uiInvTipKey = vaultDragSource != null || vmGoldPrompt != 0 ? 0 : key;
        }

        // 2026-12-06 the carried gold in the original gold line (iteminventorywindow_2021.xui 9304 "%s 골드", coin windowcommon #370 beside it);
        //  gold = S_Gold / S_NpcShop / S_Storage / S_Mail / S_Trade (RaidDemoApp.GoldTrade.cs), -1 = not known yet (no DB): blank
        Text uiInvGold;
        long uiInvGoldShown = long.MinValue;

        void RefreshUiInventory()
        {
            var v = uiInvView;

            if (uiInvGold != null && uiInvGoldShown != vmGold)
            {
                uiInvGoldShown = vmGold;
                uiInvGold.text = vmGold >= 0 ? vmGold.ToString("N0") + " 골드" : "";
            }

            // equipment cells
            int sig = piSlotJob * 1000003 + piSlotSet * 31 + piSlotWeapon + piSlotRevision;

            if (sig != uiInvSlotSig)
            {
                uiInvSlotSig = sig;

                for (int i = 0; i < 13; i++)
                {
                    if (uiInvSlotIcon[i] != null)
                    {
                        UiInvIcon(uiInvSlotIcon[i], piSlotIcon[i]);
                    }
                }
            }

            // bag
            bool cubes = piPocket == MaterialsPocket && !uiInvCubesClosed;
            if (uiInvCubes.gameObject.activeSelf != cubes) uiInvCubes.gameObject.SetActive(cubes);
            if (cubes)
            {
                float left = uiInvWindow.anchoredPosition.x;
                float x = ((RectTransform)uiInvRoot.transform).rect.width >= left + UiInvW + 148 ? UiInvW + 2 : -148;
                if (uiInvCubes.anchoredPosition.x != x) uiInvCubes.anchoredPosition = new Vector2(x, -274);
                uiInvCubeRow = Mathf.Min(uiInvCubeRow, Mathf.Max(0, (piPockets[CubePocket].Count + 3) / 4 - 4));
            }
            if (uiInvBagSig != piBagSig || uiInvRowShown != piRow || uiInvPocketShown != piPocket || uiInvCubeRowShown != uiInvCubeRow)
            {
                UiInvHover(0);
                uiInvTipShown = -1;
                uiInvBagSig = piBagSig;
                uiInvRowShown = piRow;
                uiInvPocketShown = piPocket;
                uiInvCubeRowShown = uiInvCubeRow;
                RefreshInventoryCells(false, uiInvBagIcon, uiInvAbbreviation, uiInvQuantity);
                if (piPocket == MaterialsPocket) RefreshInventoryCells(true, uiInvCubeIcons, uiInvCubeLabels, uiInvCubeCounts);

                for (int k = 0; k < uiInvPocketTabs.Count; k++)
                {
                    uiInvPocketTabs[k].color = k == piPocket ? UiInvTabOn : UiInvTabOff;
                }
            }

            // tooltip
            if (uiInvTipKey == 0)
            {
                if (uiInvTip.gameObject.activeSelf)
                {
                    uiInvTip.gameObject.SetActive(false);
                }

                uiInvTipShown = -1;
                return;
            }

            var t = PiTipOf(uiInvTipKey);

            if (t.title.Length == 0)
            {
                uiInvTip.gameObject.SetActive(false);
                return;
            }

            if (uiInvTipShown != uiInvTipKey)
            {
                uiInvTipShown = uiInvTipKey;
                uiInvTipTitle.text = t.title;
                uiInvTipTitle.color = t.color;
                uiInvTipSub.text = t.sub;
                uiInvTipSub.color = t.remy ? t.color : UiInvTabOn;
                uiInvTipBody.supportRichText = t.remy;
                uiInvTipBody.color = t.remy ? new Color32(240, 211, 146, 255) : UiInvBody;
                uiInvTipBody.text = t.body;
                UiInvIcon(uiInvTipIcon, t.icon);
                float bodyH = Mathf.Ceil(uiInvTipBody.preferredHeight);
                uiInvTipBody.rectTransform.sizeDelta = new Vector2(215, bodyH);
                float h = 14 + 34 + 6 + bodyH + 12;
                uiInvTip.sizeDelta = new Vector2(239, h);
                uiInvTipBoard.rectTransform.sizeDelta = new Vector2(239, h);
            }

            if (!uiInvTip.gameObject.activeSelf)
            {
                uiInvTip.gameObject.SetActive(true);
            }

            uiInvTip.SetAsLastSibling();
            // follow the mouse (canvas space, y down from the top-left), kept on screen
            var root = (RectTransform)uiInvRoot.transform;
            Vector2 local;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                root,
                qaRemyPointer ?? (Vector2)Input.mousePosition,
                UiLayers.LayerCamera(UiLayer.Window),
                out local))
            {
                var size = root.rect.size;
                float x = local.x + size.x * .5f + 14, y = size.y * .5f - local.y + 14;
                var s = uiInvTip.sizeDelta;

                if (x + s.x > size.x)
                {
                    x = x - 28 - s.x - 6;
                }

                if (y + s.y > size.y)
                {
                    y = Mathf.Max(0, size.y - s.y);
                }

                uiInvTip.anchoredPosition = new Vector2(x, -y);
            }
        }

        // OnGUI (Repaint, DrawPcInventoryWindow): the PC preview into a screen-size texture at the clip control's place.
        void UiInvRenderCharacter()
        {
            if (uiInvClip == null || uiInvRoot == null || !uiInvRoot.activeInHierarchy || UiLayers == null)
            {
                return;
            }

            var r = UiLayers.ScreenRect(uiInvClip);

            if (r.width < 2)
            {
                return;
            }

            if (uiInvCharRT == null || uiInvCharRT.width != Screen.width || uiInvCharRT.height != Screen.height)
            {
                if (uiInvCharRT != null)
                {
                    uiInvCharRT.Release();
                    Destroy(uiInvCharRT);
                }

                uiInvCharRT = new RenderTexture(
                    Screen.width,
                    Screen.height,
                    0,
                    RenderTextureFormat.ARGB32)
                {
                    name = "Inventory character"
                };
            }

            var previous = RenderTexture.active;
            var saved = GUI.matrix;
            var color = GUI.color;

            try
            {
                RenderTexture.active = uiInvCharRT;
                GL.Clear(false, true, new Color(0, 0, 0, 0));
                float k = r.height / 175f;
                GUI.matrix = Matrix4x4.TRS(new Vector3(r.x, r.y, 0), Quaternion.identity, new Vector3(k, k, 1));
                GUI.color = Color.white;
                PiCharacter(new Rect(0, 0, 245, 175), 124, 159); // feet at control 1199 (122,203) relative to the clip (-2,44)
            }
            finally
            {
                RenderTexture.active = previous;
                GUI.matrix = saved;
                GUI.color = color;
            }

            uiInvChar.texture = uiInvCharRT;
            uiInvChar.uvRect = new Rect(r.x / Screen.width, 1f - r.yMax / Screen.height, r.width / Screen.width, r.height / Screen.height);
            uiInvChar.enabled = true;
        }
    }
}
