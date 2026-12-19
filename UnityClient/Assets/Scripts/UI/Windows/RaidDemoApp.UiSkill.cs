using System;
using System.Collections.Generic;
using System.Linq;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 phase 4.9 follow-up 4 (task 1): the skill window (K) in uGUI from the original PC window ui/skill/newskillshopwindowver2.xui
    //  (tab pages skillshopsppagever2 / skillshopvppage, right panels newskillshopexplaindefault / newskillshopexplainver2 /
    //  newskillshopvpexplaindefault). Pixels: Tools/xui_groups_skill.py group "skill" -> Resources/UiSkill. Docs "4.9 후속 4".
    //  Replaces the IMGUI skill window (DrawSkillCatalogWindow / DrawSourceTree / DrawSkillVpPage, deleted). The slot key setting moved to the
    //  original key setting window opened from the option window's 단축키 설정 (RaidDemoApp.UiHotkey.cs).
    //  - Place: 795 x 510 POPUPWINDOW centred in the 1067 x 600 UI space inside the engine chrome (UiChrome, as the inventory / option windows);
    //    title = <20::skill_shop_00> 스킬창.
    //  - Tabs (CNTabGroup 30, LineEx: tab art engine-drawn, captions only): 스킬 습득 = the skill tree, 스킬 개화 = the VP page, 스킬 강화 shown
    //    dimmed (no system). Caption x 13 / 74 / 135 (판독: the data gives ButtonPos 0 / 80 / 80, the engine lays them out in a row).
    //  - Tree (IControl 100, 580 x 403, mouse wheel scrolls): StreamingAssets/SkillTree/layout.json cells (x 0..10, y = row, row 0 = common
    //    skills) as skillshop2 #18 cells 36 x 48, pitch 47 x 67 (판독), icon 28 x 28 at (4, 3), level text at (4, 34) 28 x 10; selected = #20
    //    gold frame. Row level (lowest learn level of the row) left of the row, 143,124,83. No link lines (engine, no picture).
    //    Left click = select (right panel), Alt + left click = cool time pin (unchanged rule, node 170 pins 169), right click on a skill with the
    //    upper-magic option = toggle it, drag = put the skill on a uGUI HUD quick slot (the HUD slot under the pointer on release).
    //    While the window is open a HUD quick slot: right click = empty it, drag onto another slot = swap.
    //    습득 레벨 보기 (9100 help + 9101 / 9102 switch) toggles the cell text between the skill level and the learn level.
    //  - Right panel: nothing selected = defaultSkillGuide (original 조작 / 표기 / 진각성 링크 texts, link icons = the job's 1st / 2nd / 3rd
    //    awakening); selected = UIContainer 20: name, the replay video (when the job has one: muted, looping) over skillreplaybg #82, the sliding
    //    tabs SP 설명 보기 / VP 설명 보기 (bg nine #127, selected #126 + #667), sections 기본 정보 (MP / 쿨타임 / 커맨드 / 선행 스킬 lines),
    //    스킬 설명 (description in the #61 box), 특수 기능 (upper magic on / off), each folded by its #374 button; 스킬 옵션 has no content (hidden).
    //  - VP page: rows vpInfo1..3 (wheel = one row), each skill's two VP cards (#85 / #86 over / #87 select / #108 chosen glow, type #99 / #100,
    //    apply checkbox, name, tags). Left click = choose, right click = clear (the guide's own rule). Nen Master 분신 row as before.
    //  - 메뉴: menuControl; 커맨드 변경 (4003) opens the command window for the selected skill. Every other button has no system here: disabled.
    //  - Removed (no original): the "원본 자료" browser tab, the in-window slot row, 슬롯 키 변경 (now the key setting window), 기본 배치, the hint
    //    lines, the 원본 모션 보기 preview button.
    public sealed partial class RaidDemoApp
    {
        UiAtlas uskAtlas;
        UiFactory uskF;
        GameObject uskRoot;
        RectTransform uskWindow;
        XuiView uskView;
        XuiLayout uskL;
        int uskStamp = -10,
            uskTab,
            uskTabShown = -1,
            uskInfoTab,
            uskInfoTabShown = -1,
            uskVpRow,
            uskDragFrom = -1,
            uskSelShown = int.MinValue;
        bool uskMenu, uskLearnLevel, uskLearnShown, uskInfoDirty = true, uskVpDirty = true, uskVpDetail;
        float uskTreeScroll, uskTreeHeight, uskInfoScroll, uskInfoHeight;
        TreeNode uskSel;
        CharacterJob uskTreeJob = (CharacterJob)(-1);
        RectTransform uskTree, uskTreeContent, uskInfo, uskInfoContent, uskVpInfoBg, uskGhost;
        RawImage uskReplay, uskGhostIcon;
        Text uskName, uskVpText, uskSecBasic, uskSecExplain, uskSecSpecial;
        Image uskExplainBg, uskVpBg;
        readonly List<Text> uskTabs = new List<Text>(), uskInfoTabTexts = new List<Text>();
        readonly List<GameObject> uskInfoTabOn = new List<GameObject>();
        readonly bool[] uskFold = new bool[4];
        readonly RectTransform[] uskSections = new RectTransform[4];

        sealed class UskCell
        {
            public TreeNode Node;
            public RawImage Icon, Lock;
            public GameObject Select;
            public Text Level;
        }
        readonly List<UskCell> uskCells = new List<UskCell>();

        sealed class UskCard
        {
            public RectTransform Box;
            public RawImage Icon;
            public GameObject Over, Select, Glow;
            public UiButton Apply;
            public Text Name, Tags;
        }

        sealed class UskRow
        {
            public RectTransform Box;
            public Text Level, Name;
            public RawImage Icon;
            public UskCard[] Cards = new UskCard[2];
        }
        readonly UskRow[] uskRows = new UskRow[3];
        readonly List<SkillDef> uskVpSkills = new List<SkillDef>();
        int uskVpHoverRow = -1, uskVpHoverCard = -1;
        const float UskW = 795 + 12, UskH = 510 + 32, UskCellX = 27, UskCellY = 4, UskPitchX = 47, UskPitchY = 67;
        const string UskSk2 = "interface2/ui/skillshop2/skillshop2.img#",
            UskWc = "interface/windowcommon.img#",
            UskNine = "interface/ninepatch_resource/ninepatch_resource.img#";
        static readonly Color UskTabOn = new Color32(
            214,
            197,
            146,
            255),
            UskTabOff = new Color32(143, 124, 83, 255),
            UskGold = new Color32(193, 162, 55, 255);
        static readonly HashSet<string> UskSkip = new HashSet<string> { "7999", "3005", "3006", "thirdAwakeningGuidePanel", "8002", "21", "9008", "spWarningNoti",
   "vpWarningNoti", "menuOpenNoti", "9012", "9011", "9010", "300", "301", "302", "303", "304", "skilltab3", "nextSearch", "realization", "18",
   "awakeningLinkArrowR", "searchEditbox" };

        bool UiSkillWant => UhFresh(uskStamp) && skillWindow && !commandWindow;

        // OnGUI (Repaint) stamp from DrawOriginalSkillWindow: the window shows on the frames the town / raid pass asked for it
        void StampUiSkill()
        {
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                uskStamp = Time.frameCount;
            }
        }

        void UpdateUiSkill()
        {
            if (!UiSkillWant)
            {
                if (uskRoot != null && uskRoot.activeSelf)
                {
                    uskRoot.SetActive(false);
                    uskMenu = false;

                    if (draggingSkill >= 0)
                    {
                        draggingSkill = -1;
                    }

                    uskDragFrom = -1;
                }

                return;
            }

            if (uskRoot == null && !BuildUiSkill())
            {
                return;
            }

            if (!uskRoot.activeSelf)
            {
                uskRoot.SetActive(true);
                uskTabShown = uskInfoTabShown = -1;
                uskSel = null;
                uskSelShown = int.MinValue;
                uskInfoDirty = uskVpDirty = true;
                uskVpDetail = false;
                UiWindowAnim.Attach(uskWindow.gameObject).Open();
                FlowRecord("SkillWindowOpened job=" + JobKey(LocalJob));
            }

            if (uskTreeJob != LocalJob)
            {
                UskBuildTree();
            }

            UskHookHudSlots();
            var v = uskView;
            var ui = UiLayers;

            if (uskTabShown != uskTab)
            {
                uskTabShown = uskTab;
                uskMenu = false;
                v.Show("skilltab1", uskTab == 0);
                v.Show("skilltab2", uskTab == 1);

                for (int k = 0; k < uskTabs.Count; k++)
                {
                    if (k < 2)
                    {
                        uskTabs[k].color = k == uskTab ? UskTabOn : UskTabOff;
                    }
                }

                if (uskTab == 1)
                {
                    uskVpDirty = true;
                    uskVpDetail = false;
                }

                uskInfoDirty = true;
            }

            v.Show("menuControl", uskMenu);
            // right panel: guide / explain
            bool explain = uskTab == 0 ? uskSel != null : uskVpDetail;
            v.Show("20", explain);
            v.Show("defaultSkillGuide", uskTab == 0 && uskSel == null);
            v.Show("defaultVpSkillGuide", uskTab == 1 && !uskVpDetail);
            int infoTab = uskTab == 1 ? 1 : uskInfoTab;

            if (uskInfoTabShown != infoTab)
            {
                uskInfoTabShown = infoTab;

                for (int k = 0; k < uskInfoTabOn.Count; k++)
                {
                    uskInfoTabOn[k].SetActive(k == infoTab);
                    uskInfoTabTexts[k].color = k == infoTab ? UskTabOn : UskTabOff;
                }

                v.Show("skillinfoControl", infoTab == 0);
                v.Show("vpInfoControl", infoTab == 1);
                uskInfoDirty = true;
            }

            int sel = uskSel == null ? int.MinValue : uskSel.skill != null ? (int)uskSel.skill.Id : -1000 - uskSel.id;

            if (sel != uskSelShown)
            {
                uskSelShown = sel;
                uskInfoDirty = true;
                uskInfoScroll = 0;

                foreach (var c in uskCells)
                {
                    c.Select.SetActive(c.Node == uskSel);
                }
            }

            foreach (var c in uskCells)
            {
                if (c.Lock != null)
                {
                    bool locked = CommandSealed((int)c.Node.skill.Id);

                    if (c.Lock.enabled != locked)
                    {
                        c.Lock.enabled = locked;
                    }
                }
            }

            if (uskLearnShown != uskLearnLevel)
            {
                uskLearnShown = uskLearnLevel;

                foreach (var c in uskCells)
                {
                    UskCellLevel(c);
                }

                v.Show("9101", !uskLearnLevel);
                v.Show("9102", uskLearnLevel);
            }

            if (uskTab == 1 && uskVpDirty)
            {
                UskFillVp();
            }

            if (explain && uskInfoDirty)
            {
                UskFillInfo();
            }

            UskReplayTick(explain);
            // mouse wheel: tree (one row), VP rows (one row), explain sections (20 px)
            float wheel = Input.mouseScrollDelta.y;

            if (wheel != 0 && ui != null)
            {
                var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

                if (uskTab == 0 && ui.ScreenRect(uskTree).Contains(mouse))
                {
                    UskScrollTree(wheel);
                }
                else if (uskTab == 1 && v.Rect("vpTab") != null && ui.ScreenRect(v.Rect("vpTab")).Contains(mouse))
                {
                    int max = Mathf.Max(0, uskVpSkills.Count - 3);
                    int r = Mathf.Clamp(uskVpRow + (wheel < 0 ? 1 : -1), 0, max);

                    if (r != uskVpRow)
                    {
                        uskVpRow = r;
                        uskVpDirty = true;
                    }
                }
                else if (explain && uskInfo != null && ui.ScreenRect(uskInfo).Contains(mouse))
                {
                    uskInfoScroll = Mathf.Clamp(uskInfoScroll - wheel * 20f, 0, Mathf.Max(0, uskInfoHeight - 341));
                    uskInfoContent.anchoredPosition = new Vector2(0, uskInfoScroll);
                }
            }

            // drag ghost
            bool dragging = draggingSkill >= 0 && SelectableRuntimeSkill(draggingSkill);

            if (uskGhost.gameObject.activeSelf != dragging)
            {
                uskGhost.gameObject.SetActive(dragging);
            }

            if (dragging)
            {
                var tex = SkillIcon(SkillBook.Get((SkillId)draggingSkill, LocalJob));

                if (uskGhostIcon.texture != tex)
                {
                    uskGhostIcon.texture = tex;
                }

                uskGhost.SetAsLastSibling();
                var root = (RectTransform)uskRoot.transform;
                Vector2 local;

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    root,
                    Input.mousePosition,
                    ui.LayerCamera(UiLayer.Window),
                    out local))
                {
                    var size = root.rect.size;
                    uskGhost.anchoredPosition = new Vector2(local.x + size.x * .5f - 14, -(size.y * .5f - local.y) + 14);
                }
            }
        }

        bool BuildUiSkill()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (uskAtlas == null)
            {
                uskAtlas = UiAtlas.Load("UiSkill/uiskill");
            }

            if (uskAtlas == null)
            {
                return false;
            }

            uskL = uskAtlas.Layout("ui/skill/newskillshopwindowver2.xui");

            if (uskL == null)
            {
                return false;
            }

            ui.EnsureEventSystem();
            uskF = new UiFactory(ui, uskAtlas);
            uskRoot = new GameObject("Skill (newskillshopwindowver2.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)uskRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            uskWindow = uskF.Node(
                rootRect,
                "NewSkillShopWindowVer2",
                Mathf.Round((PcUiW - UskW) * .5f),
                Mathf.Round((PcUiH - UskH) * .5f),
                UskW,
                UskH);
            UiKeepCentred(uskWindow); // 2026-12-12 UI 크기: stays centred when the canvas is larger than 1067 x 600 (RaidDemoApp.UiRate.cs)
            var block = uskWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            UiChrome(uskF, uskWindow, UskW, UskH, "스킬창", () => skillWindow = false); // <20::skill_shop_00>
            var body = uskF.Node(uskWindow, "body", 6, 26, 795, 510);
            var L = uskL;
            var nodes = L.Nodes;
            uskView = XuiBuilder.Build(uskF, L, body, -1, UskSkip);
            var v = uskView;

            // CNUIControlText wraps at its stringLenth inside its height (guide paragraphs of 2 lines); the builder keeps one line: wrap the
            //  texts whose box holds two lines or more
            for (int i = 0; i < v.Texts.Length; i++)
            {
                var t = v.Texts[i];

                if (t != null && L.Nodes[i].h >= t.fontSize * 2)
                {
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                }
            }

            // placeholder skill icons of the data (character/swordman/effect/skillicon.img) are the engine's slots for the real icons: hidden,
            //  a RawImage at the same place takes the job's icon
            for (int i = 0; i < nodes.Length; i++)
            {
                var img = L.Img(i, "imageIndex");

                if (img == null || !img.StartsWith("character/") || v.Rects[i] == null)
                {
                    continue;
                }

                v.Rects[i].gameObject.SetActive(false);
            }

            // tabs
            string[] tabNames = { "스킬 습득", "스킬 개화", "스킬 강화" };
            float[] tabX = { 13, 74, 135 };
            uskTabs.Clear();

            for (int k = 0; k < 3; k++)
            {
                var t = uskF.Text(body, "tab " + tabNames[k], tabX[k], 6, 60, 21, 11, k == 0 ? UskTabOn : UskTabOff, true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = tabNames[k];

                if (k == 2)
                {
                    t.color = new Color(UskTabOff.r, UskTabOff.g, UskTabOff.b, .5f);
                    continue;
                }

                int tab = k;
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Clicked = (i, btn, n) =>
                {
                    if (btn == 0)
                    {
                        uskTab = tab;
                    }
                };
                uskTabs.Add(t);
            }

            // buttons without a system in this game
            foreach (var id in new[]
            {
                "1000",
                "1004",
                "1001",
                "1002",
                "attackInfo",
                "6000",
                "6001",
                "2100",
                "2101",
                "2105",
                "2102",
                "2103",
                "1010",
                "1008",
                "1007",
                "1009",
                "9200",
                "24",
                "38"
            })
            {
                var b = v.Button(id);

                if (b != null)
                {
                    b.Interactable = false;
                }
            }

            foreach (var id in new[] { "2000", "2001", "guideShortcutTextControl", "searchResult" })
            {
                var t = v.Text(id);

                if (t != null)
                {
                    t.text = "";
                }
            } // no SP / shortcut
            var stText = v.Text("showLevelTooltip/shortcutKey");

            if (stText != null)
            {
                stText.text = "";
            }

            // 메뉴 -> menuControl, 커맨드 변경
            var menu = v.Button("menu");

            if (menu != null)
            {
                menu.Clicked = () => uskMenu = !uskMenu;
            }

            var menuClose = v.Button("menuClose");

            if (menuClose != null)
            {
                menuClose.Clicked = () => uskMenu = false;
            }

            var cmd = v.Button("4003");

            if (cmd != null)
            {
                cmd.Clicked = () =>
                {
                    uskMenu = false;

                    if (uskSel != null && uskSel.skill != null && SelectableRuntimeSkill((int)uskSel.skill.Id))
                    {
                        selectedSkill = (int)uskSel.skill.Id;
                    }

                    OpenSkillCommands(); // commandSelected = selectedSkill while the skill window is open, then the skill window closes
                };
            }

            // 습득 레벨 보기: 9100 = help (hover shows showLevelTooltip), 9101 off / 9102 on switch
            var help = v.Button("9100");

            if (help != null)
            {
                help.Hovered = on => v.Show("showLevelTooltip", on);
            }

            v.Show("showLevelTooltip", false);

            foreach (var id in new[] { "9101", "9102" })
            {
                var b = v.Button(id);

                if (b != null)
                {
                    b.Clicked = () => uskLearnLevel = !uskLearnLevel;
                }
            }

            v.Show("9102", false);
            // tree
            uskTree = v.Rect("100");

            if (uskTree != null)
            {
                uskTree.gameObject.AddComponent<RectMask2D>();
                var hit = uskTree.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.material = ui.GraphicMaterial; // wheel / drop target
                uskTreeContent = uskF.Node(uskTree, "tree content", 0, 0, 580, 403);
            }

            BuildUskGuideIcons();
            BuildUskInfo();
            BuildUskVp();
            uskGhost = uskF.Node(rootRect, "drag", 0, 0, 28, 28);
            uskGhostIcon = uskGhost.gameObject.AddComponent<RawImage>();
            uskGhostIcon.material = ui.GraphicMaterial;
            uskGhostIcon.raycastTarget = false;
            uskGhost.gameObject.SetActive(false);
            uskTreeJob = (CharacterJob)(-1);
            ui.Adopt(uskRoot, UiLayer.Window);
            FlowRecord("UiSkillBuilt nodes=" + nodes.Length);
            return true;
        }

        RawImage UskRaw(Transform parent, string name, float x, float y, float w, float h, bool hit)
        {
            var rt = uskF.Node(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.material = UiLayers.GraphicMaterial;
            img.raycastTarget = hit;
            img.enabled = false;
            return img;
        }

        static void UskSetIcon(RawImage img, Texture tex, Rect uv)
        {
            if (img == null)
            {
                return;
            }

            if (img.texture != tex)
            {
                img.texture = tex;
            }

            if (img.uvRect != uv)
            {
                img.uvRect = uv;
            }

            bool on = tex != null;

            if (img.enabled != on)
            {
                img.enabled = on;
            }
        }

        // the icon picture of a tree node: the tree's own icon sheet (StreamingAssets/SkillTree/icons.png) or the skill's icon
        Texture UskNodeIcon(TreeNode n, out Rect uv)
        {
            uv = FullUv;

            if (n.icon >= 0)
            {
                var atlas = TreeTexture("icons");
                int x = n.icon % 16 * 32, y = atlas.height - (1 + n.icon / 16) * 32;
                uv = new Rect((float)x / atlas.width, (float)y / atlas.height, 32f / atlas.width, 32f / atlas.height);
                return atlas;
            }

            return n.skill != null ? SkillIcon(n.skill) : null;
        }

        RawImage UskIconOver(string path, float size)
        {
            int i = uskL.FindPath(path);

            if (i < 0)
            {
                return null;
            }

            var parent = uskView.Rects[uskL.Nodes[i].parent];

            if (parent == null)
            {
                return null;
            }

            return UskRaw(parent, uskL.Nodes[i].id + " (icon)", uskL.Nodes[i].x, uskL.Nodes[i].y, size, size, false);
        }

        // ---- tree ----
        void UskBuildTree()
        {
            PrepareTree();
            uskTreeJob = LocalJob;
            uskSel = null;
            uskSelShown = int.MinValue;
            uskTreeScroll = 0;
            uskVpRow = 0;
            uskVpDirty = uskInfoDirty = true;

            if (uskTreeContent == null)
            {
                return;
            }

            for (int i = uskTreeContent.childCount - 1; i >= 0; i--)
            {
                Destroy(uskTreeContent.GetChild(i).gameObject);
            }

            uskCells.Clear();
            int rows = treeLastRow + 1;

            for (int r = 0; r < rows; r++)
            {
                int lv = int.MaxValue;

                foreach (var n in treeNodes)
                {
                    if (n.y == r && n.id >= 0 && n.level > 0)
                    {
                        lv = Mathf.Min(lv, n.level);
                    }
                }

                if (lv == int.MaxValue)
                {
                    continue;
                }

                var t = uskF.Text(uskTreeContent, "row " + r, 0, UskCellY + r * UskPitchY + 17, 22, 14, 11, UskTabOff, true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = lv.ToString();
            }

            foreach (var n in treeNodes)
            {
                var node = n;
                var box = uskF.Node(uskTreeContent, "cell " + n.Title, UskCellX + n.x * UskPitchX, UskCellY + n.y * UskPitchY, 36, 48);
                var bg = uskF.Frame(box, "cell (skillshop2 #18)", UskSk2 + 18, 0, 0);
                bg.raycastTarget = true;
                var c = new UskCell { Node = n };
                c.Icon = UskRaw(box, "icon", 4, 3, 28, 28, false);
                Rect uv;
                var tex = UskNodeIcon(n, out uv);
                UskSetIcon(c.Icon, tex, uv);
                c.Select = uskF.Frame(box, "select (skillshop2 #20)", UskSk2 + 20, -1, -1).gameObject;
                c.Select.SetActive(false);
                c.Select.transform.SetSiblingIndex(1); // #20 is the selected cell card (opaque, gold rim): over #18, under the icon
                c.Level = uskF.Text(box, "level", 4, 34, 28, 10, 11, Color.white, false, 1);
                c.Level.alignment = TextAnchor.MiddleCenter;
                UskCellLevel(c);

                if (n.skill != null && originalHud.ContainsKey("commandLockGold"))
                {
                    // 커맨드 잠금 mark: Common/AddImg/AddImg.img #8 (the original 잠금 padlock, 9 x 11). The original shows its lock on the
                    //  skill information row (newskillinformationslot.xui commandLockIcon); on the tree cell the corner position is this project's
                    c.Lock = UskRaw(box, "commandLock (addimg #8)", 23, 2, 9, 11, false);
                    c.Lock.texture = originalHud["commandLockGold"];
                }

                var s = bg.gameObject.AddComponent<UiSlot>();
                var pin = bg.gameObject.AddComponent<CooldownPinGesture>();
                s.Clicked = (i, btn, cnt) => UskCellClick(node, btn, pin.AltAtPress);
                s.DragStarted = i => UskDragStart(node.skill, -1);
                s.DragEnded = i => UskDragEnd();
                s.Scrolled = (i, d) => UskScrollTree(d);
                uskCells.Add(c);
            }

            uskTreeHeight = rows * UskPitchY + UskCellY;
            uskTreeContent.sizeDelta = new Vector2(580, uskTreeHeight);
            uskTreeContent.anchoredPosition = Vector2.zero;
            BuildUskGuideIconsFill();
        }

        void UskCellLevel(UskCell c)
        {
            var n = c.Node;
            var skill = n.skill;

            if (uskLearnLevel)
            {
                c.Level.text = n.level > 0 ? n.level.ToString() : "";
                c.Level.color = UskGold;
                return;
            }

            int level = skill != null && skill.SourceCombatLevel > 0 ? skill.SourceCombatLevel : n.rank;
            c.Level.text = level > 0 ? "Lv " + level : "";
            c.Level.color = Color.white;
        }

        void UskScrollTree(float wheel)
        {
            float max = Mathf.Max(0, uskTreeHeight - 403);
            uskTreeScroll = Mathf.Clamp(uskTreeScroll - Mathf.Sign(wheel) * UskPitchY, 0, max);
            uskTreeContent.anchoredPosition = new Vector2(0, uskTreeScroll);
        }

        void UskCellClick(TreeNode n, int btn, bool alt)
        {
            if (btn == 1)
            {
                if (n.skill != null && SkillBook.HasUpperElementOption(n.skill))
                {
                    ToggleUpperMagic();
                    uskInfoDirty = true;
                    FlowRecord("SkillUpperMagic " + n.skill.Key + " on=" + UpperMagicPreferred);
                }
                else if (n.skill != null && ToggleCommandSeal((int)n.skill.Id))
                {
                    // 2026-12-08 (user: "스킬 봉인은 오른마우스로도 가능하게"): right click = seal / unseal the skill's command
                    uskSel = n;
                    uskInfoDirty = true;
                    FlowRecord("SkillCommandSeal " + n.skill.Key + " on=" + CommandSealed((int)n.skill.Id));
                }

                return;
            }

            if (btn != 0)
            {
                return;
            }

            if (alt)
            {
                var tracked = n.skill;

                if (n.id == 170 && visibleNodes.TryGetValue(169, out var step))
                {
                    tracked = step.skill;
                }

                if (tracked != null && SelectableRuntimeSkill((int)tracked.Id))
                {
                    ToggleCooldownTrack(tracked.Id);
                }

                return;
            }

            uskSel = n;

            if (n.skill != null && SelectableRuntimeSkill((int)n.skill.Id))
            {
                selectedSkill = (int)n.skill.Id;
            }
        }

        void UskSelectSkill(SkillDef d)
        {
            foreach (var c in uskCells)
            {
                if (c.Node.skill == d)
                {
                    uskSel = c.Node;
                    selectedSkill = (int)d.Id;
                    return;
                }
            }
        }

        // ---- drag onto the uGUI HUD quick slots ----
        void UskDragStart(SkillDef d, int fromSlot)
        {
            if (d == null || !SelectableRuntimeSkill((int)d.Id) || !skillWindow)
            {
                return;
            }

            draggingSkill = (int)d.Id;
            uskDragFrom = fromSlot;
        }

        void UskDragEnd()
        {
            int skill = draggingSkill;
            draggingSkill = -1;
            int from = uskDragFrom;
            uskDragFrom = -1;

            if (skill < 0 || !SelectableRuntimeSkill(skill))
            {
                return;
            }

            int k = UskHudSlotAt(Input.mousePosition);

            if (k >= 0 && k != from)
            {
                Assign(k, (SkillId)skill);
                FlowRecord("SkillSlotAssigned slot=" + k + " skill=" + SkillBook.Get((SkillId)skill, LocalJob).Key);
            }
        }

        int UskHudSlotAt(Vector2 screen)
        {
            var ui = UiLayers;

            if (ui == null || !UiHudReady)
            {
                return -1;
            }

            var cam = ui.LayerCamera(UiLayer.Hud);

            for (int k = 0; k < uhSlots.Length && k < slots.Length; k++)
            {
                var s = uhSlots[k];

                if (s == null || s.Box == null || !s.Box.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (RectTransformUtility.RectangleContainsScreenPoint(s.Box, screen, cam))
                {
                    return k;
                }
            }

            return -1;
        }

        void UskHookHudSlots()
        {
            if (!UiHudReady)
            {
                return;
            }

            for (int k = 0; k < uhSlots.Length && k < slots.Length; k++)
            {
                var s = uhSlots[k];

                if (s == null || s.Box == null || s.Box.GetComponent<UiSlot>() != null)
                {
                    continue;
                }

                var hook = s.Box.gameObject.AddComponent<UiSlot>();
                hook.Index = k;
                hook.Clicked = (i, btn, n) =>
                {
                    if (skillWindow
                    && btn == 1
                    && slots[i] != SkillId.Basic)
                    {
                        slots[i] = SkillId.Basic;
                        SaveSlots();
                    }
                };
                hook.DragStarted = i =>
                {
                    if (skillWindow
                    && slots[i] != SkillId.Basic)
                    {
                        UskDragStart(SkillBook.Get(slots[i], LocalJob), i);
                    }
                };
                hook.DragEnded = i =>
                {
                    if (draggingSkill >= 0)
                    {
                        UskDragEnd();
                    }
                };
            }
        }

        // ---- guide: 진각성 링크 icons = the job's 1st / 2nd / 3rd awakening (RaidAwakeningLink: the 3rd shares the 1st's wait) ----
        readonly RawImage[] uskAwaken = new RawImage[3];

        void BuildUskGuideIcons()
        {
            for (int k = 0; k < 3; k++)
            {
                uskAwaken[k] = UskIconOver("awakening" + (k + 1), 28);
            }
        }

        void BuildUskGuideIconsFill()
        {
            var tiers = new SkillDef[3];

            foreach (var d in SkillBook.SkillsForJob(LocalJob))
            {
                int t = RaidAwakeningLink.TierOf(d);

                if (t >= 1 && t <= 3 && tiers[t - 1] == null && SkillBook.CanUse(LocalJob, d.Id))
                {
                    tiers[t - 1] = d;
                }
            }

            if (tiers[0] == null)
            {
                tiers[0] = RaidAwakeningLink.First(LocalJob);
            }

            for (int k = 0; k < 3; k++)
            {
                UskSetIcon(uskAwaken[k], tiers[k] != null ? SkillIcon(tiers[k]) : null, FullUv);
            }
        }

        // ---- right panel (UIContainer 20) ----
        void BuildUskInfo()
        {
            var v = uskView;
            var ui = UiLayers;
            var nameRect = v.Rect("20/skillName");

            if (nameRect != null)
            {
                uskName = uskF.Text(nameRect, "text", 0, 0, 197, 11, 11, Color.white, true, 1);
                uskName.alignment = TextAnchor.MiddleCenter;
            }

            var replayRect = v.Rect("20/23");

            if (replayRect != null)
            {
                replayRect.gameObject.AddComponent<RectMask2D>();
                uskReplay = UskRaw(
                    replayRect,
                    "replay video",
                    Mathf.Round((220 - 173) * .5f),
                    0,
                    173,
                    130,
                    false); // 640 x 480 fitted into 220 x 130
            }

            // sliding tabs (CNTabGroup 4100): bg #127, selected tab #126 + #667, captions SP / VP 설명 보기
            var tabs = v.Rect("4100");

            if (tabs != null)
            {
                var bg = uskF.Stretch(tabs, "bg (#127)", UskNine + 127, -1, 0, 226, 26, new Vector4(6, 6, 6, 6));
                bg.transform.SetAsFirstSibling();
                uskInfoTabOn.Clear();
                uskInfoTabTexts.Clear();
                string[] names = { "SP 설명 보기", "VP 설명 보기" };

                for (int k = 0; k < 2; k++)
                {
                    float x = 1 + k * 111;
                    var on = uskF.Node(tabs, "tab on " + k, x, 0, 108, 26);
                    uskF.Stretch(on, "main (#126)", UskNine + 126, 0, 0, 108, 26, new Vector4(0, 10, 0, 6));
                    var glow = uskF.Stretch(on, "sub (#667)", UskWc + 667, 0, 0, 108, 26, new Vector4(10, 0, 10, 0));
                    glow.material = ui.AdditiveMaterial;
                    uskInfoTabOn.Add(on.gameObject);
                    var t = uskF.Text(tabs, "tab " + names[k], x, -3, 108, 26, 11, UskTabOff, true, 1);
                    t.alignment = TextAnchor.MiddleCenter;
                    t.text = names[k];
                    int tab = k;
                    t.raycastTarget = true;
                    var s = t.gameObject.AddComponent<UiSlot>();
                    s.Clicked = (i, btn, n) =>
                    {
                        if (btn == 0 && uskTab == 0)
                        {
                            uskInfoTab = tab;
                        }
                    };
                    uskInfoTabTexts.Add(t);
                }
            }

            // SP sections: re-parented into a scrolled content of skillinfoControl, stacked by their content
            uskInfo = v.Rect("skillinfoControl");

            if (uskInfo != null)
            {
                uskInfo.gameObject.AddComponent<RectMask2D>();
                var hit = uskInfo.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.material = ui.GraphicMaterial;
                uskInfoContent = uskF.Node(uskInfo, "content", 0, 0, 225, 341);

                for (int k = 0; k < 4; k++)
                {
                    var sec = v.Rect("skillinfoControl/skillInfo_0" + (k + 1));
                    uskSections[k] = sec;

                    if (sec != null)
                    {
                        sec.SetParent(uskInfoContent, false);
                    }

                    var fold = v.Button("skillinfoControl/" + (26 + k));
                    int at = k;

                    if (fold != null)
                    {
                        fold.Clicked = () =>
                        {
                            uskFold[at] = !uskFold[at];
                            uskInfoDirty = true;
                        };
                    }
                }

                if (uskSections[0] != null)
                {
                    uskSecBasic = UskParagraph(uskSections[0], "basic", 6, 25);
                }

                var exRect = v.Rect("skillexplainText");

                if (exRect != null)
                {
                    uskSecExplain = UskParagraph(exRect, "text", 0, 0);
                }

                uskExplainBg = v.Image("skillexplainTextBg");

                if (uskSections[3] != null)
                {
                    uskSecSpecial = UskParagraph(uskSections[3], "special", 6, 25);
                }
            }

            var vpRect = v.Rect("vpexplainText");

            if (vpRect != null)
            {
                uskVpText = UskParagraph(vpRect, "text", 0, 0);
            }

            uskVpBg = v.Image("vpexplainTextBg");
        }

        // CNTextStyleEffectControl paragraph: 143,124,83, outline, wraps at 206, lineGap 4 (판독 line spacing)
        Text UskParagraph(Transform parent, string name, float x, float y)
        {
            var t = uskF.Text(parent, name, x, y, 206, 12, 11, UskTabOff, true, 0);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.lineSpacing = 1.25f;
            return t;
        }

        static float UskTextHeight(Text t)
        {
            return t == null || t.text.Length == 0 ? 0 : Mathf.Ceil(t.preferredHeight);
        }

        void UskFillInfo()
        {
            uskInfoDirty = false;
            SkillDef d = null;
            string title = "", basic = "", description = "", special = "";

            if (uskTab == 1)
            {
                d = vpDetailSkill != SkillId.Basic ? SkillBook.Get(vpDetailSkill, LocalJob) : null;
                title = d != null ? d.Name : "";
            }
            else if (uskSel != null)
            {
                d = uskSel.skill;
                title = d != null ? DisplaySkillName(d) : uskSel.Title;

                if (d != null)
                {
                    var lines = new List<string>();
                    lines.Add("MP 소모 : " + d.Mp.ToString("0.##"));                       // "MP 소모" = <dictionary_tagText_006>; "<name> : <value>" as the original info lines
                    lines.Add("쿨타임 : " + d.Cooldown.ToString("0.##") + "초");             // "쿨타임 : N초" (original string form, AsrahanRaid_*_skill_03_01)
                    float damage = (d.Hits ?? new HitSpec[0]).Sum(hit => hit.Damage * Mathf.Max(1, hit.Repeat));

                    if (damage > 0)
                    {
                        lines.Add("기본 타격값 합계 : " + damage.ToString("0.##"));
                    }

                    if (d.Invulnerable > 0)
                    {
                        lines.Add("무적 시간 : " + d.Invulnerable.ToString("0.##") + "초");
                    }

                    if (RaidSkillTree.TryGet(d.Key, out var tree) && tree.requirements.Length >= 2)
                    {
                        var needed = new List<string>();
                        var family = SkillBook.All.Where(x => x != null && x.OwnerJob == d.OwnerJob);

                        for (int i = 0; i + 1 < tree.requirements.Length; i += 2)
                        {
                            int index = tree.requirements[i];
                            var pre = family.FirstOrDefault(x => x.SourceListIndex == index);

                            if (pre != null)
                            {
                                needed.Add(pre.Name + " Lv " + tree.requirements[i + 1]);
                            }
                        }

                        if (needed.Count > 0)
                        {
                            lines.Add("선행 스킬 : " + string.Join(", ", needed));
                        }
                    }

                    if (SelectableRuntimeSkill((int)d.Id))
                    {
                        string add = SkillCommandAddExplain((int)d.Id);
                        lines.Add(CommandColonLabel + " " + (add != null
                            ? add + " "
                            : "") + SavedCommandText((int)d.Id)); // <20::skill_shop_06>
                    }

                    basic = string.Join("\n", lines);
                    description = d.Description ?? "";

                    if (SkillBook.HasUpperElementOption(d))
                    {
                        special = "원소 특수 기능 : " + (UpperMagicPreferred ? "켜짐" : "꺼짐") + " (우클릭)";
                    }
                }
                else
                {
                    LoadSkillSourceCatalog();
                    var source = skillSources.skills.FirstOrDefault(s => string.Equals(
                        s.sourcePath,
                        uskSel.path,
                        StringComparison.OrdinalIgnoreCase));
                    description = source != null ? source.description ?? "" : "";
                    basic = "전투 슬롯에 등록할 수 없는 스킬";
                }
            }

            if (uskName != null)
            {
                uskName.text = title;
            }

            // SP sections
            if (uskSecBasic != null)
            {
                uskSecBasic.text = basic;
                uskSecExplain.text = description;

                if (uskSecSpecial != null)
                {
                    uskSecSpecial.text = special;
                }

                float y = 0;
                float[] bodyH = { UskTextHeight(uskSecBasic) + 6, UskTextHeight(uskSecExplain) + 14, 0, UskTextHeight(uskSecSpecial) + 6 };
                bool[] shown = { true, description.Length > 0, false, special.Length > 0 };

                for (int k = 0; k < 4; k++)
                {
                    var sec = uskSections[k];

                    if (sec == null)
                    {
                        continue;
                    }

                    sec.gameObject.SetActive(shown[k]);

                    if (!shown[k])
                    {
                        continue;
                    }

                    sec.anchoredPosition = new Vector2(-1, -y);
                    y += 21;

                    if (k == 0)
                    {
                        uskSecBasic.gameObject.SetActive(!uskFold[0]);
                    }

                    if (k == 1 && uskExplainBg != null)
                    {
                        uskExplainBg.transform.parent.gameObject.SetActive(!uskFold[1]);
                        uskExplainBg.rectTransform.sizeDelta = new Vector2(210, bodyH[1]);
                        ((RectTransform)uskExplainBg.transform.parent).sizeDelta = new Vector2(210, bodyH[1]);
                        uskSecExplain.rectTransform.sizeDelta = new Vector2(206, bodyH[1] - 6);
                    }

                    if (k == 3)
                    {
                        uskSecSpecial.gameObject.SetActive(!uskFold[3]);
                    }

                    if (!uskFold[k])
                    {
                        y += bodyH[k] + 4;
                    }

                    y += 2;
                }

                uskInfoHeight = y;
                uskInfoScroll = Mathf.Clamp(uskInfoScroll, 0, Mathf.Max(0, y - 341));
                uskInfoContent.anchoredPosition = new Vector2(0, uskInfoScroll);
            }

            // VP explain: the hovered / last clicked VP of the VP page, or the selected skill's two VPs
            if (uskVpText != null)
            {
                LoadVpTexts();
                string vp = "";

                if (d != null && vpTexts.TryGetValue(d.Id, out var dt))
                {
                    var parts = new List<string>();

                    for (int n = 1; n <= dt.vps.Length && n <= 2; n++)
                    {
                        if (uskTab == 1 && n != vpDetailChoice)
                        {
                            continue;
                        }

                        var x = dt.vps[n - 1];
                        var e = RaidVpEffects.Get(d.Id, n);
                        string spec = e.Charges > 0 ? "1회 피해 ×" + (e.Damage * e.ChargeDamage).ToString("0.###") + "  ·  " + e.Charges + "회 / " + e.ChargeSeconds + "초 충전"
                                                    : "1회 피해 ×" + (e.Damage * e.ChargeDamage).ToString("0.###") + "  ·  쿨타임 ×" + e.Cool.ToString("0.##");
                        parts.Add((string.IsNullOrEmpty(x.name) ? "특성 " + n : x.name) + "\n" + spec + (string.IsNullOrEmpty(x.explain)
                            ? ""
                            : "\n" + x.explain));
                    }

                    vp = string.Join("\n\n", parts);
                }

                uskVpText.text = vp;
                float h = UskTextHeight(uskVpText) + 8;
                uskVpText.rectTransform.sizeDelta = new Vector2(206, h);

                if (uskVpBg != null)
                {
                    uskVpBg.rectTransform.sizeDelta = new Vector2(210, h + 6);
                    ((RectTransform)uskVpBg.transform.parent).sizeDelta = new Vector2(210, h + 6);
                    uskVpBg.transform.parent.gameObject.SetActive(vp.Length > 0);
                }
            }
        }

        // the job's replay video (ImportedJobPath SkillReplays/<key>.mp4) of the shown skill plays in the explain box, muted
        void UskReplayTick(bool explain)
        {
            if (uskReplay == null)
            {
                return;
            }

            SkillDef d = !explain
                ? null
                : uskTab == 1 ? (vpDetailSkill != SkillId.Basic ? SkillBook.Get(vpDetailSkill, LocalJob) : null) : uskSel?.skill;
            string key = d != null ? SameNamedSkillSource(d)?.key : null;

            if (key == null || !HasTestReplay(key))
            {
                if (uskReplay.enabled)
                {
                    uskReplay.enabled = false;
                }

                return;
            }

            if (sourceReplayKey != key)
            {
                StartTestReplay(key, true);
            }

            sourceReplayLastDrawFrame = Time.frameCount;
            bool ready = sourceReplayPlayer != null
                && sourceReplayPlayer.isPrepared
                && sourceReplayTexture != null
                && sourceReplayProblem == null;

            if (ready && uskReplay.texture != sourceReplayTexture)
            {
                uskReplay.texture = sourceReplayTexture;
            }

            if (uskReplay.enabled != ready)
            {
                uskReplay.enabled = ready;
            }
        }

        // ---- VP page (skillshopvppage.xui rows vpInfo1..3) ----
        void BuildUskVp()
        {
            var v = uskView;
            var L = uskL;
            var ui = UiLayers;

            for (int r = 0; r < 3; r++)
            {
                int row = L.Find("vpInfo" + (r + 1));

                if (row < 0)
                {
                    continue;
                }

                var w = new UskRow { Box = v.Rects[row] };
                int lv = L.Find("needLevel", row);

                if (lv >= 0)
                {
                    w.Level = v.Texts[lv];
                }

                int nm = L.Find("skillName", row);

                if (nm >= 0)
                {
                    w.Name = v.Texts[nm];
                }

                w.Icon = UskIconOver("vpInfo" + (r + 1) + "/skillIcon", 28);
                int vari = L.Find("variSkillPanel", row);

                if (vari >= 0 && v.Rects[vari] != null)
                {
                    v.Rects[vari].gameObject.SetActive(false); // 연관 스킬: no data
                }

                for (int k = 0; k < 2; k++)
                {
                    int card = L.Find("slot" + (k + 1), row);

                    if (card < 0 || v.Rects[card] == null)
                    {
                        continue;
                    }

                    var c = new UskCard { Box = v.Rects[card] };
                    var hit = c.Box.gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                    hit.material = ui.GraphicMaterial;
                    int glow = L.Find("releaseEffect", card);

                    if (glow >= 0 && v.Rects[glow] != null)
                    {
                        c.Glow = v.Rects[glow].gameObject;
                    }

                    int over = L.Find("over", card);

                    if (over >= 0 && v.Rects[over] != null)
                    {
                        c.Over = v.Rects[over].gameObject;
                    }

                    int sel = L.Find("select", card);

                    if (sel >= 0 && v.Rects[sel] != null)
                    {
                        c.Select = v.Rects[sel].gameObject;
                    }

                    // over (#86) / select (#87) are opaque card backgrounds like the card's own #85: under the icon / texts (xui order puts them last)
                    if (c.Over != null)
                    {
                        c.Over.transform.SetSiblingIndex(0);
                    }

                    if (c.Select != null)
                    {
                        c.Select.transform.SetSiblingIndex(0);
                    }

                    if (c.Glow != null)
                    {
                        c.Glow.SetActive(false); // releaseEffect #108: an opaque picture of the 개화 연출 (with applyEffect), not a resting state (판독)
                    }

                    int ap = L.Find("apply", card);

                    if (ap >= 0)
                    {
                        c.Apply = v.Buttons[ap];

                        if (c.Apply != null)
                        {
                            var g = c.Apply.GetComponent<Image>();

                            if (g != null)
                            {
                                g.raycastTarget = false;
                            }
                        }
                    }

                    int tg = L.Find("vpskilltag", card);

                    if (tg >= 0)
                    {
                        c.Tags = v.Texts[tg];
                    }

                    if (c.Tags != null)
                    {
                        c.Tags.horizontalOverflow = HorizontalWrapMode.Wrap;
                    }

                    int vn = L.Find("vpskillname", card);

                    if (vn >= 0 && v.Rects[vn] != null)
                    {
                        c.Name = uskF.Text(v.Rects[vn], "text", 0, 0, 139, 17, 11, new Color32(160, 132, 75, 255), false, 1);
                        c.Name.alignment = TextAnchor.MiddleCenter;
                    }

                    int ic = L.Find("vpskillicon", card);

                    if (ic >= 0 && v.Rects[L.Nodes[ic].parent] != null)
                    {
                        c.Icon = UskRaw(v.Rects[L.Nodes[ic].parent], "vpskillicon (icon)", 2, 2, 28, 28, false);
                    }

                    var slot = c.Box.gameObject.AddComponent<UiSlot>();
                    int rr = r, kk = k;
                    slot.Hovered = (i, on) =>
                    {
                        if (on)
                        {
                            uskVpHoverRow = rr;
                            uskVpHoverCard = kk;
                            UskVpHover(rr, kk);
                        }
                        else if (uskVpHoverRow == rr
                            && uskVpHoverCard == kk)
                        {
                            uskVpHoverRow = uskVpHoverCard = -1;
                        }

                        uskVpDirty = true;
                    };
                    slot.Clicked = (i, btn, n) => UskVpClick(rr, kk, btn);
                    w.Cards[k] = c;
                }

                uskRows[r] = w;
            }
        }
        SkillDef UskNenDef => Array.Find(SkillBook.All, d => d != null && d.Key == "nenmaster_8");

        void UskVpList()
        {
            LoadVpTexts();
            uskVpSkills.Clear();

            foreach (var s in SkillBook.SkillsForJob(LocalJob))
            {
                if (vpTexts.ContainsKey(s.Id))
                {
                    uskVpSkills.Add(s);
                }
            }

            if (LocalJob == CharacterJob.FemaleNenMaster)
            {
                var nen = UskNenDef;

                if (nen != null)
                {
                    uskVpSkills.Add(nen);
                }
            }
        }

        bool UskIsNenRow(SkillDef d) => d != null
            && d.Key == "nenmaster_8"
            && LocalJob == CharacterJob.FemaleNenMaster
            && !vpTexts.ContainsKey(d.Id);

        void UskVpHover(int r, int k)
        {
            int at = uskVpRow + r;

            if (at >= uskVpSkills.Count)
            {
                return;
            }

            var d = uskVpSkills[at];

            if (UskIsNenRow(d))
            {
                return;
            }

            vpDetailSkill = d.Id;
            vpDetailChoice = k + 1;
            uskVpDetail = true;
            uskInfoDirty = true;
        }

        void UskVpClick(int r, int k, int btn)
        {
            int at = uskVpRow + r;

            if (at >= uskVpSkills.Count)
            {
                return;
            }

            var d = uskVpSkills[at];

            if (UskIsNenRow(d))
            {
                if (btn == 0)
                {
                    SaveNenStanding(k == 1);
                    FlowRecord("NenStanding " + (k == 1));
                }

                uskVpDirty = true;
                return;
            }

            if (btn == 0)
            {
                SaveVpChoice(d.Id, k + 1);
            }
            else if (btn == 1)
            {
                SaveVpChoice(d.Id, 0);
            }
            else
            {
                return;
            }

            FlowRecord("VpChoice " + d.Key + "=" + (btn == 0 ? k + 1 : 0));
            UskVpHover(r, k);
            uskVpDirty = true;
        }

        void UskFillVp()
        {
            uskVpDirty = false;
            UskVpList();
            uskVpRow = Mathf.Clamp(uskVpRow, 0, Mathf.Max(0, uskVpSkills.Count - 3));
            var choices = LoadVpChoices();

            for (int r = 0; r < 3; r++)
            {
                var w = uskRows[r];

                if (w == null)
                {
                    continue;
                }

                int at = uskVpRow + r;
                bool has = at < uskVpSkills.Count;

                if (w.Box.gameObject.activeSelf != has)
                {
                    w.Box.gameObject.SetActive(has);
                }

                if (!has)
                {
                    continue;
                }

                var d = uskVpSkills[at];
                bool nen = UskIsNenRow(d);
                var icon = SkillIcon(d);
                TreeNode tn;
                int learn = cooldownTreeNodes.TryGetValue(d.Id, out tn) ? tn.level : 0;

                if (w.Level != null)
                {
                    w.Level.text = learn > 0 ? learn.ToString() : "";
                }

                if (w.Name != null)
                {
                    w.Name.text = d.Name;
                }

                UskSetIcon(w.Icon, icon, FullUv);
                VpSkillText text = null;

                if (!nen)
                {
                    vpTexts.TryGetValue(d.Id, out text);
                }

                for (int k = 0; k < 2; k++)
                {
                    var c = w.Cards[k];

                    if (c == null)
                    {
                        continue;
                    }

                    bool chosen = nen ? (k == 1) == RaidNetwork.LocalNenStanding : choices[(int)d.Id] == k + 1;
                    string name, tags;

                    if (nen)
                    {
                        name = k == 0 ? "의지를 담은 넨" : "환영폭쇄";
                        tags = k == 0 ? "분신이 적에게 돌진해 폭발" : "분신이 7초간 서 있다가 접촉 또는 재입력 시 폭발";
                    }
                    else if (text != null && k < text.vps.Length)
                    {
                        var x = text.vps[k];
                        name = string.IsNullOrEmpty(x.name) ? "특성 " + (k + 1) : x.name;
                        tags = string.IsNullOrEmpty(x.tags) ? VpNumbers(x) : x.tags;
                    }
                    else
                    {
                        name = "";
                        tags = "";
                    }

                    if (c.Name != null)
                    {
                        c.Name.text = name;
                    }

                    if (c.Tags != null)
                    {
                        c.Tags.text = tags;
                    }

                    UskSetIcon(c.Icon, icon, FullUv);
                    bool hover = uskVpHoverRow == r && uskVpHoverCard == k;

                    if (c.Select != null)
                    {
                        c.Select.SetActive(chosen);
                    }

                    if (c.Over != null)
                    {
                        c.Over.SetActive(hover);
                    }

                    if (c.Apply != null && c.Apply.Checked != chosen)
                    {
                        c.Apply.Checked = chosen;
                        c.Apply.Refresh();
                    }
                }
            }
        }

        // the pointer is over an open uGUI skill / key setting window: the IMGUI behind it ignores the mouse (was SkillCatalogBounds)
        bool UskPointerOver()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            var m = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

            if (uskRoot != null && uskRoot.activeSelf && ui.ScreenRect(uskWindow).Contains(m))
            {
                return true;
            }

            return uhkRoot != null && uhkRoot.activeSelf && ui.ScreenRect(uhkWindow).Contains(m);
        }

        // QA (--qa-ui-windows): select the first usable tree skill / show tab 2
        void UskQaSelect()
        {
            foreach (var c in uskCells)
            {
                if (c.Node.skill != null && SelectableRuntimeSkill((int)c.Node.skill.Id))
                {
                    uskSel = c.Node;
                    selectedSkill = (int)c.Node.skill.Id;
                    return;
                }
            }
        }
    }
}
