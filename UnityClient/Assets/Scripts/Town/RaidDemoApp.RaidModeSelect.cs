using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 (user: replace the public town's self-made party-size panel and "세리아방으로 돌아가기" button with the original window look).
    //  <20::RaidModeSelectWindow_1> "공격대 생성"), pixels from Tools/ImportXuiUi.py group "raid" (Resources/UiRaid). Built with XuiBuilder:
    //  - backboard_img (NinePatch_Resource #83 nine-patch), top (raid_areaimg_new #0) + top_title (#25), title_text (font deco 20,
    //    246,222,79; the gradient to 136,98,6 and the GlowVer2 shader are not reproduced: plain colour + 1 px outline) = the raid's name from the
    //    string table (bakal_warp_portal_name_0 / artificial_warp_portal_name_0, as the warp portal).
    //  - mode tabs tab_bt5 (2026-12-06 follow-up 5, user: three clear modes): basic "일반" (#49..52) = 4인 매칭 (party matching, size radios
    //    2..12), singleApc = 스쿼드 (me + three bots) drawn with the baked tab "스쿼드(싱글)" raid_areaimg_new #73..76 + its teal glow #77
    //    (Resources/UiRaidInfo; the xui gives this tab ID the 챌린지(싱글) art #61..64), single "가이드(싱글)" (#57..60) = 싱글 (alone; the
    //    72 x 27 family has no plain "싱글" tab). The selected tab shows its select_dodge glow (#18 / #20 / #77) and arrow (#65).
    //    contents/2022/110levelextensionsystem/contentsguide/cos/dungeonlistguideinfo.cos, ui/channel/channelchange12.xui):
    //    back_img = the raid picture raid_areaimg_new #149 (Nabel: growthguide.cos [portrait image] of 나벨 : 무지의 악 / 무의지의 장벽) or
    //    #96 (Bakal: dungeonlistguideinfo.cos [boss image info] of 기계 혁명 : 바칼 레이드), singleBG (#39) over it in 싱글;
    //    title_text = the guide name (<20::New_contents_guide_title_038 / _039 / _025>); rows of the xui (selectdungeon02 icons, Contents style):
    //    Lv = <20::raid_channel_31> "Lv.115" / <20::raid_channel_16> "Lv.110" + difficulty <20::raid_difficulty_normal / _single>;
    //    Party = <20::raid_list_window_08> "대원수" + <20::raid_channel_13> "%d/%d" (players / the guide's raid party 12), 싱글 =
    //    <20::semiRaidSingleMode_00> "1인 플레이"; Item = <20::hc_RaidMatchingWindow_24> "권장 명성" + the guide's recommend fame (Nabel
    //    dungeon.cos 61757 / 47684, Bakal 18774). Removed 2026-12-06 (user): the Reward row (icon + <20::ContentsGuide_2026_22 / _23>,
    //    <20::dungeon_reward_008>: epics / items this game lacks) and the description (Bakal <20::New_contents_guide_explain_050>); the board
    //    background stays as it is, no piece moved.
    //  - Create (windowcommon #12..15, <20::common_10> "등록") runs the matching -> Matching state -> the original wait window
    //    (artificialgodraidmatchingwindow.xui, RaidDemoApp.UiFlow.cs); Close (NinePatch_Resource #0..3, <20::hc_RaidCreateWindow_9> "취소")
    //    and the title bar cross close the window.
    //  NOT FOUND / not built: label strings for the guide's `limit fame` (entry fame 47684 Nabel / 18774 Bakal; engine text), the fatigue /
    //  weekly-count rows, a Nabel description, the attribution list. ESTIMATED: the description block position (the unused AntiDevil..Daily
    //  row slots), the difficulty word after the level.
    //  Self-made (no original control): the party size radio group under the 일반 tab (windowcommon #138 / #139 / #140 radio, labels "N인"
    //  in the Contents text style), its position below the board (the unused rewardInfoCtrl area).
    // Town buttons (top left, position self-made): NinePatch_Resource #0..3 nine-patch buttons "세리아방 순간이동"
    //  (<20::info_tooltip_enable_62>) = back to the Seria room, "공격대 생성" (<20::RaidModeSelectWindow_1>) = reopen this window.
    public sealed partial class RaidDemoApp
    {
        UiAtlas rmAtlas;
        UiFactory rmF;
        GameObject rmRoot;
        RectTransform rmButtons;
        XuiView rmView;
        Text rmTitle;
        readonly List<UiButton> rmRadios = new List<UiButton>();
        readonly Dictionary<string, UiButton> rmTabs = new Dictionary<string, UiButton>();
        string rmMode = "basic";
        bool rmOpen, rmWasPublic, rmBuiltNabel, rmBuiltErgon, rmAutoCaptured;
        float rmShownAt;
        const float RmTitleBar = 25, RmW = 318, RmH = 389;
        static readonly string[] RmTabIds = { "basic", "single", "singleApc" };
        static readonly HashSet<string> RmSkip = new HashSet<string> {
   "tab_bt0", "tab_bt1", "tab_bt2", "tab_bt3", "tab_bt6", "tab_bt7", "tab_bt8", "tab_bt9", "hardBG", "challengeBG", "title_text_with_sub_text",
   "DrawPos", "AntiDevil", "Fatigue", "Daily", "Weekly", "rewardInfoCtrl", "rewardInfoCtrlVer2", "attribution",
   "Reward" }; // 2026-12-06 user: the reward row (icon + epic / item names) is gone -- most of those items do not exist in this game

        // Per-raid content of the window, all from the original contents-guide data and string tables (sources in the header).
        sealed class RmRaidInfo
        {
            public string Level, Name, NameSingle, Picture;
            public int Fame, FameSingle, MaxMembers;
        }
        const string RmAreaImg = "interface/newstyle/windows/party/raid_areaimg/raid_areaimg_new.img#";
        static readonly RmRaidInfo RmNabel = new RmRaidInfo
        {
            Level = "Lv.115",                    // <20::raid_channel_31> (channelchange12.xui slot06 = <20::raid_channel_30> "만들어진 신 나벨")
            Name = "나벨 : 무지의 악",           // <20::New_contents_guide_title_038> (growthguide.cos, dungeon 100004555)
            NameSingle = "나벨 : 무의지의 장벽", // <20::New_contents_guide_title_039> (dungeon 100004552; adv_guide_09 "만들어진 신 나벨(싱글)")
            Fame = 61757,
            FameSingle = 47684,    // dungeon.cos [recommend fame] of <20::AdventureGuide_010> / _009 (= growthguide `proper fame` / `limit fame`)
            MaxMembers = 12,                     // growthguide `raid party` 66 12 (= artificialgod.etc [RAID MEMBER MAX] 12)
            Picture = RmAreaImg + 149
        };         // growthguide [portrait image] raid_areaimg_new.img 149
        static readonly RmRaidInfo RmBakal = new RmRaidInfo
        {
            Level = "Lv.110",                    // <20::raid_channel_16> (channelchange12.xui slot04 = <20::raid_channel_19> "기계 혁명")
            Name = "기계 혁명 : 바칼 레이드",
            NameSingle = "기계 혁명 : 바칼 레이드", // <20::New_contents_guide_title_025> (dungeon 100003165)
            Fame = 18774,
            FameSingle = 18774,    // dungeonlistguideinfo.cos `limit fame` 18774 = [recommend fame range] 0 18774
            MaxMembers = 12,                     // `raid party` 66 12
            Picture = RmAreaImg + 96
        };          // dungeonlistguideinfo.cos [boss image info] raid_areaimg_new.img 96
        // 2026-12-11 깨어난 숲 (극) from the 극 waiting area of 아름골 (RaidDemoApp.VillageOfLight.cs). No contents-guide entry exists for it
        //  (Research/ergon-extreme-20261211/skeleton/guide_scan.txt), so level / fame / picture rows stay empty (미확인, not invented);
        //  name = RaidCatalog.Name(Ergon) (PROJECT name), party = Hermitage_Extreme_1.dgn [limit party count] 4.
        static readonly RmRaidInfo RmErgon = new RmRaidInfo
        {
            Level = null,
            Name = ProjectDawn.Combat.RaidCatalog.Name(ProjectDawn.Combat.RaidCatalog.Ergon),
            NameSingle = ProjectDawn.Combat.RaidCatalog.Name(ProjectDawn.Combat.RaidCatalog.Ergon),
            MaxMembers = 4,
            Picture = null
        };
        UiAtlas rmInfoAtlas;
        Text rmLv, rmParty, rmFame;
        string rmShownMode;
        int rmShownSize = -1;

        // 2026-12-11: in 아름골 only inside the 극 waiting area (FlowVillageDeparture), never in Hendon Myre
        bool RmTownReady => flowMode && AtTown && flowPublic && !flowHendon && (!flowVillage || FlowVillageDeparture) && !flowBusy && !pauseMenu
            && UiLayers != null && flowMe != null;

        // Update: town buttons while in the public area; the window opens on arrival and when the 공격대 생성 button is pressed.
        void SyncRaidModeSelect()
        {
            bool town = RmTownReady;

            if (town && !rmWasPublic)
            {
                rmOpen = true; // arriving in the public area opens the window (the old panel was always shown)
            }

            rmWasPublic = town;

            if (!town)
            {
                if (rmButtons != null)
                {
                    UhShow(rmButtons, false);
                }

                if (rmRoot != null)
                {
                    CloseRaidModeSelectView();
                }

                return;
            }

            if (!EnsureRaidModeButtons())
            {
                return;
            }

            UhShow(rmButtons, !TownArrivalActive);
            bool want = rmOpen && !TownArrivalActive;

            if (want && rmRoot != null && (rmBuiltNabel != flowNabelDistrict || rmBuiltErgon != flowVillage))
            {
                CloseRaidModeSelectView(); // district changed: rebuild the title
            }

            if (want && rmRoot == null)
            {
                BuildRaidModeSelect();
            }
            else if (!want && rmRoot != null)
            {
                CloseRaidModeSelectView();
            }

            if (rmRoot != null)
            {
                RefreshRaidModeSelect();
            }
        }

        bool EnsureRmAtlas()
        {
            if (rmF != null)
            {
                return true;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            rmAtlas = UiAtlas.Load("UiRaid/uiraid");

            if (rmAtlas == null)
            {
                return false;
            }

            rmF = new UiFactory(ui, rmAtlas);
            return true;
        }

        const string RmNine = "interface/ninepatch_resource/ninepatch_resource.img#";

        UiButton RmNineButton(Transform parent, string name, float x, float y, float w, float h, string label)
        {
            // NinePatch_Resource #0..3 with the area the xui Close button uses (X 6..50, Y 4..20); label in the default button text style
            var b = rmF.Button(parent, name, x, y, w, h, RmNine + 0, RmNine + 1, RmNine + 2, RmNine + 3, Vector2.zero);
            var p = rmAtlas.Piece(RmNine + 0);

            if (p != null)
            {
                b.SlicedTo(rmAtlas, w, h, RmNine + 0, RmNine + 1, RmNine + 2, RmNine + 3, new Vector4(6, p.h - 20, p.w - 50, 4));
            }

            var t = rmF.Text(b.transform, "name", 0, 0, w, h, 11, Color.white, false, 1);
            t.alignment = TextAnchor.MiddleCenter;
            t.text = label;
            b.Label = t;
            b.LabelUp = b.LabelOver = b.LabelDown = Color.white;
            b.Refresh();
            return b;
        }

        bool EnsureRaidModeButtons()
        {
            if (rmButtons != null)
            {
                return true;
            }

            if (!EnsureRmAtlas())
            {
                return false;
            }

            var ui = UiLayers;
            rmButtons = rmF.Node(ui.Root(UiLayer.Window), "Public town buttons (raidmodeselect)", 0, 0, 0, 0);
            UhStretch(rmButtons);
            var back = RmNineButton(rmButtons, "seria_return", 12, 64, 112, 22, "세리아방 순간이동"); // <20::info_tooltip_enable_62>
            back.Clicked = () =>
            {
                if (RmTownReady
                && !TownArrivalActive)
                {
                    rmOpen = false;
                    SelectTownDestination(flowVillage ? VillageOfLightTown.WarpContent : FlowTownContentId, false); // 2026-12-11 아름골 -> Seria room
                }
            };
            var open = RmNineButton(rmButtons, "raid_create", 12, 90, 112, 22, "공격대 생성");    // <20::RaidModeSelectWindow_1>
            open.Clicked = () =>
            {
                if (RmTownReady && !TownArrivalActive)
                {
                    rmOpen = true;
                }
            };
            ui.Adopt(rmButtons.gameObject, UiLayer.Window);
            return true;
        }

        void BuildRaidModeSelect()
        {
            if (!EnsureRmAtlas())
            {
                return;
            }

            var ui = UiLayers;
            ui.EnsureEventSystem();
            rmBuiltNabel = flowNabelDistrict;
            rmBuiltErgon = flowVillage;
            rmRoot = new GameObject("Raid mode select (raidmodeselectwindow.xui)", typeof(RectTransform), typeof(CanvasGroup));
            var rootRect = (RectTransform)rmRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            var window = rmF.Node(rootRect, "RaidModeSelectWindow", 0, 0, RmW, RmH + RmTitleBar);
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
            window.anchoredPosition = Vector2.zero; // HAlign CENTER / VAlign MIDDLE
            var block = window.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial; // raycast block
                                                 // engine-drawn POPUPWINDOW chrome: the same windowcommon pieces as OriginalChrome / the warp portal
            const string W = "interface/windowcommon.img#";
            float w = RmW, h = RmH + RmTitleBar, c = 10;
            rmF.Stretch(window, "frame_4", W + 4, c, c, w - 2 * c, h - 2 * c);
            rmF.Stretch(window, "frame_0", W + 0, 0, 0, c, c);
            rmF.Stretch(window, "frame_1", W + 1, c, 0, w - 2 * c, c);
            rmF.Stretch(window, "frame_2", W + 2, w - c, 0, c, c);
            rmF.Stretch(window, "frame_3", W + 3, 0, c, c, h - 2 * c);
            rmF.Stretch(window, "frame_5", W + 5, w - c, c, c, h - 2 * c);
            rmF.Stretch(window, "frame_6", W + 6, 0, h - c, c, c);
            rmF.Stretch(window, "frame_7", W + 7, c, h - c, w - 2 * c, c);
            rmF.Stretch(window, "frame_8", W + 8, w - c, h - c, c, c);
            rmF.Stretch(window, "title", W + 12, 1, 1, w - 2, 24);
            var title = rmF.Text(window, "title_text", 12, 2, w - 40, 22, 13, WarpPortalTitle, false, 1);
            title.alignment = TextAnchor.MiddleCenter;
            title.text = "공격대 생성"; // <20::RaidModeSelectWindow_1>
            var close = rmF.Button(window, "close_button", w - 20, 7, 12, 11, W + 42, W + 43, W + 43, W + 42, Vector2.zero);
            close.Clicked = () => rmOpen = false;
            // xui body under the title bar
            var body = rmF.Node(window, "body", 0, RmTitleBar, RmW, RmH);
            rmView = XuiBuilder.Build(rmF, rmAtlas.Layout("ui/raidwindow/raidmodeselectwindow.xui"), body, -1, RmSkip);
            var info = RmInfo;
            // the raid picture (back_img) from the guide data; without the UiRaidInfo atlas the area stays the board colour as before
            rmInfoAtlas = UiAtlas.Load("UiRaidInfo/uiraidinfo");
            var pic = rmView.Image("back_img");
            var picSprite = rmInfoAtlas != null && info.Picture != null ? rmInfoAtlas.Sprite(info.Picture) : null;

            if (pic != null && picSprite != null)
            {
                pic.sprite = picSprite;
                pic.enabled = true;
                rmView.Show("back_img", true);
            }
            else
            {
                rmView.Show("back_img", false);
            }

            // xui rows (selectdungeon02 icons + Contents texts); their design-time strings are replaced in RefreshRaidModeSelect
            rmLv = rmView.Text("Lv/Contents");
            rmParty = rmView.Text("Party/Contents");
            rmFame = rmView.Text("Item/Contents");
            var sub = rmView.Text("Item/SubContents");

            if (sub != null)
            {
                sub.text = "";
            }

            // 2026-12-06 user: no description block (the Bakal guide [explain] lines are removed with the reward row)
            rmShownMode = null;
            rmShownSize = -1;
            rmTitle = rmView.Text("title_text");

            if (rmTitle != null)
            {
                rmView.Show("title_text", true);
                rmTitle.text = info.Name;
                rmTitle.alignment = TextAnchor.MiddleCenter;

                if (rmTitle.GetComponent<Outline>() == null)
                {
                    var o = rmTitle.gameObject.AddComponent<Outline>();
                    o.effectColor = Color.black;
                    o.effectDistance = new Vector2(1, -1);
                }
            }

            // tab_bt5 is a 20 x 20 CNBoardImage (NinePatch #83) holding the tabs; drawn as is it is a lone dark square at the board's corner
            //  (the engine sizes or hides the tab boards: NOT FOUND) -> its own picture is hidden, the tabs stay
            var tabBoard = rmView.Image("tab_bt5");

            if (tabBoard != null)
            {
                tabBoard.enabled = false;
            }

            rmMode = flowPartySize <= 1 ? "single" : "basic";
            rmTabs.Clear();

            foreach (var id in RmTabIds)
            {
                var b = rmView.Button("tab_bt5/" + id);

                if (b == null)
                {
                    continue;
                }

                rmTabs[id] = b;
                string mode = id;
                b.Clicked = () => rmMode = mode;
            }

            // 스쿼드: the baked "스쿼드(싱글)" tab #73..76 and its glow #77 replace the singleApc tab's 챌린지(싱글) art
            UiButton squad;

            if (rmInfoAtlas != null && rmTabs.TryGetValue("singleApc", out squad))
            {
                var up = rmInfoAtlas.Sprite(RmAreaImg + 73);

                if (up != null)
                {
                    squad.Up = up;
                    squad.Over = rmInfoAtlas.Sprite(RmAreaImg + 74);
                    squad.Down = rmInfoAtlas.Sprite(RmAreaImg + 75);
                    squad.Disable = rmInfoAtlas.Sprite(RmAreaImg + 76);
                    squad.Refresh();
                    var glow = rmView.Image("tab_bt5/singleApc/select_dodge");
                    var glowSprite = rmInfoAtlas.Sprite(RmAreaImg + 77);

                    if (glow != null && glowSprite != null)
                    {
                        glow.sprite = glowSprite;
                    }
                }
            }

            var create = rmView.Button("Create");

            if (create != null)
            {
                create.Clicked = RaidModeCreate;
            }

            var cancel = rmView.Button("Close");

            if (cancel != null)
            {
                cancel.Clicked = () => rmOpen = false;
            }

            // party size radios (self-made group, original radio frames): 2..12 in 4 columns below the board (the rewardInfoCtrl area, unused);
            //  the rows over the raid picture took their old place inside the board
            rmRadios.Clear();
            var tabColor = new Color32(255, 182, 41, 255); // the 일반 tab's Over / Down text colour (tab_bt1 basic)
            for (int size = 2; size <= Mathf.Min(12, info.MaxMembers); size++) // 2026-12-11 깨어난 숲 (극): 2..4
            {
                int k = size - 2;
                float x = 35 + k % 4 * 66, y = 274 + k / 4 * 22;
                var r = rmF.Button(body, "size_" + size, x, y, 60, 18, W + 138, W + 139, W + 140, W + 141, Vector2.zero);
                var label = rmF.Text(r.transform, "name", 18, 1, 40, 15, 12, Color.white, true, 0);
                label.text = size + "인";
                r.Label = label;
                r.LabelUp = new Color(.86f, .86f, .86f);
                r.LabelOver = r.LabelDown = tabColor;
                r.Refresh();
                int pick = size;
                r.Clicked = () =>
                {
                    flowPartySize = pick;
                    flowBattleSize = Mathf.Min(4, pick);
                };
                rmRadios.Add(r);
            }

            ui.Adopt(rmRoot, UiLayer.Window);
            UiWindowAnim.Attach(rmRoot).Open();
            rmShownAt = Time.realtimeSinceStartup;
            FlowRecord("RaidModeSelectOpened content=" + FlowTownContentId);
        }

        void RefreshRaidModeSelect()
        {
            if (rmView == null)
            {
                return;
            }

            foreach (var kv in rmTabs)
            {
                bool on = kv.Key == rmMode;
                var face = kv.Value.transform.Find("select_dodge");

                if (face != null && face.gameObject.activeSelf != on)
                {
                    face.gameObject.SetActive(on);
                }
            }

            bool basic = rmMode == "basic";

            for (int i = 0; i < rmRadios.Count; i++)
            {
                var r = rmRadios[i];
                UhShow(r, basic);
                bool chosen = flowPartySize == i + 2;
                // checked = #140 (gold); unchecked = #138 (#139 on hover)
                var up = rmAtlas.Sprite("interface/windowcommon.img#" + (chosen ? 140 : 138));

                if (r.Up != up)
                {
                    r.Up = up;
                    r.Over = rmAtlas.Sprite("interface/windowcommon.img#" + (chosen ? 140 : 139));
                    r.Down = rmAtlas.Sprite("interface/windowcommon.img#140");
                    r.Refresh();
                }
            }

            RefreshRaidModeContent(basic);
            var g = rmRoot.GetComponent<CanvasGroup>();

            if (g != null)
            {
                g.interactable = !flowBusy;
            }
        }

        RmRaidInfo RmInfo => rmBuiltErgon ? RmErgon : rmBuiltNabel ? RmNabel : RmBakal;

        // Content area for the selected mode; texts are rebuilt only when the mode or the chosen party size changes.
        void RefreshRaidModeContent(bool basic)
        {
            int size = basic ? flowPartySize : -1;

            if (rmShownMode == rmMode && rmShownSize == size)
            {
                return;
            }

            rmShownMode = rmMode;
            rmShownSize = size;
            var info = RmInfo;
            bool single = rmMode == "single", squad = rmMode == "singleApc";
            rmView.Show("singleBG", single); // the xui's green 싱글 overlay (#39) on the picture
            if (rmTitle != null)
            {
                rmTitle.text = single ? info.NameSingle : info.Name;
            }

            // <20::raid_difficulty_single> "싱글" / <20::raid_difficulty_normal> "일반" after the level (ESTIMATED placement)
            if (rmLv != null)
            {
                rmLv.text = info.Level == null ? "" : info.Level + "  " + (single ? "싱글" : "일반");
            }

            if (rmParty != null)
            {
                if (single)
                {
                    rmParty.text = "1인 플레이"; // <20::semiRaidSingleMode_00>
                }
                else
                {
                    rmParty.text = "대원수 " + (squad
                        ? 4
                        : flowPartySize < 2
                            ? (rmBuiltNabel ? 12 : 4)
                            : Mathf.Min(
                                flowPartySize,
                                info.MaxMembers)) /* RaidModeCreate's default */ + "/" + info.MaxMembers; // <20::raid_list_window_08> + <20::raid_channel_13>
                }
            }

            if (rmFame != null)
            {
                rmFame.text = info.Fame <= 0 ? "" : "권장 명성 " + (single ? info.FameSingle : info.Fame); // <20::hc_RaidMatchingWindow_24>
            }
        }

        void RaidModeCreate()
        {
            if (!RmTownReady || TownArrivalActive)
            {
                return;
            }

            rmOpen = false;

            if (rmMode == "singleApc")
            {
                FlowMatchSquad();
                return;
            }

            if (rmMode == "single")
            {
                flowPartySize = 1;
                flowBattleSize = 1;
                flowSquad = false;
            }
            else if (flowPartySize < 2)
            {
                flowPartySize = flowNabelDistrict ? 12 : 4;
                flowBattleSize = 4;
            }

            if (rmBuiltErgon)
            {
                flowPartySize = Mathf.Min(flowPartySize, RmErgon.MaxMembers); // 2026-12-11 [limit party count] 4 (a size picked earlier elsewhere)
            }

            flowSquad = false;
            FlowMatch();
        }

        // Auto flow capture of the window (FlowBridge FlowAutoTown): town-public.png; with --qa-raid-modes (2026-12-06 follow-up 5 QA) each
        //  mode in turn -> raid-mode-<nabel|bakal>-<match4|squad|single>.png, then back to 4인 매칭 for the run's own matching. True = done.
        static readonly bool RmQaOn = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-raid-modes") >= 0;
        static readonly string[] RmQaModes = { "basic", "singleApc", "single" }, RmQaNames = { "match4", "squad", "single" };
        int rmQaStep;
        float rmQaAt;

        bool RmAutoCapture()
        {
            float now = Time.realtimeSinceStartup;

            if (TownArrivalActive || rmRoot == null || now - rmShownAt <= .6f)
            {
                return false;
            }

            if (!RmQaOn)
            {
                Capture("town-public.png");
                return true;
            }

            if (now < rmQaAt)
            {
                return false;
            }

            int i = rmQaStep / 2;

            if (i >= RmQaModes.Length)
            {
                rmMode = "basic";
                FlowRecord("RaidModeQaDone");
                return true;
            }

            if (rmQaStep % 2 == 0)
            {
                rmMode = RmQaModes[i];
                rmQaAt = now + .8f;
            }
            else
            {
                Capture("raid-mode-" + (rmBuiltNabel ? "nabel" : "bakal") + "-" + RmQaNames[i] + ".png");
                rmQaAt = now + .4f;
            }

            rmQaStep++;
            return false;
        }

        void CloseRaidModeSelectView()
        {
            if (rmRoot != null)
            {
                Destroy(rmRoot);
            }

            rmRoot = null;
            rmView = null;
            rmTitle = null;
            rmRadios.Clear();
            rmTabs.Clear();
            rmLv = rmParty = rmFame = null;
            rmShownMode = null;
            rmShownSize = -1;
        }
    }
}
