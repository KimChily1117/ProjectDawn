using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-06 Phase 4.9 follow-up 5 (bakal): the Bakal raid's screen UI as uGUI on the Hud layer, from the original PC layouts
    //  (Tools/xui_groups_bakal.py -> Tools/ImportXuiUi.py bakal -> Resources/UiBakal). Replaces the IMGUI DrawBakalBuffHud widget, the self-made
    //  3 x 3 room panel (DrawRoomOverlay), the self-made event lines of DrawBakalRouteNotices and the IMGUI Tab dodge ring (DrawBakalDodgeHud).
    //   - contents/2022/bakalraid/xui/main/bakalhud.xui: the commander-buff window at bakalmain.xui constCtrl (10,10) + (584,-10) = (594,0) of the
    //     right-aligned 800 board space (x 800 = the screen's right edge). angerGauge (#10 over #11) + gaugeRate = share of the time limit left
    //     (project mapping, as the IMGUI widget and the Nabel miniboard did; the original anger meter has no counterpart in this project),
    //     coinCount = the party's shared revive charges, openBtn / closeBtn (#2..#5 / #6..#9 + shortcutChange #19) = the battlefield board (N),
    //     the five BakalHudNpc.xui buttons: face Bakal_PartyBuff.img #BakalBuffIcon[i] (the engine sets it; frames 0..4 in [buff info] order,
    //     미확인 as before), countTxt = tickets, keyNumber TimeSmall 1..5 (255,130,187), dimImg #5 alpha 128 = no ticket (full) / recharge (cut
    //     to the share left, top anchored), durationGauge = Bakal_PartyBuff #5 alpha 128 shrinking from the top while the buff runs
    //     (PartyBuffCooltime.ani: #5 scaled down vertically), recharge seconds in TimeSmall (position: project, centred on the face).
    //     Tooltip on hover: container/npcbufftooltip.xui (NinePatch_Resource #32, popup.img #270, title = BakalRaid_Order_<Npc>Name, detail =
    //     BakalRaid_Order_<Npc>Desc). Its placement is engine data (npc_tooltip at 822,59 is off the window) -> estimated: under the window,
    //     right edge on the screen edge.
    //   - contents/2022/bakalraid/xui/minimap/minimapmain.xui: the raid minimap. BackGround MinimapSpecial.img #11 (nine-patch) resized to the
    //     used grid (estimated: the 5 x 5 frame is 185 for 5 cells; 3 x 3 + timer = 121 x 140), Slot.xui cells at (17 + 31 col, 16 + 31 row):
    //     the 3 x 3 sim rooms (row-major, 0 1 2 / 3 4 5 / 6 7 8) and in phase 2 the extra room (2,3) as a top row cell over column 2 (the source
    //     grid is x 0..2, y 4..6 + (2,3), Research/bakal-patterns-20261130/MAIN-PATTERNS-INVENTORY.md). Per cell: Slot #0, Path.xui doors
    //     (#1..#4) toward NeighborRoom, Monster.xui (Bakal_MonsterFaceSmall #1 = Bakal, #0 = phase-2 dragon form, 판독 by image; GaugeCtrl
    //     #11 over #10 = Bakal's HP share) in the boss's room, Attribute Mission (Bakal_Minimap #0, warning) in rooms with a burning / incoming
    //     room fire, partyPin.xui PartyCtrl<n> with Party_Mark_Small #(slot + 1) per member in the room. MyPosition00.ani (Machine_GameNavigation
    //     #41, additive, rate .3 a0 -> .8 a255 -> 1 a0 over 200 / 200 / 400 ms, then 900 ms off) on the local player's cell. BakalTimerBackground
    //     #29 + RemainTimeText "남은 시간" (<20::BakalRaid_BossRemainTime>; the imported string is mis-decoded, so it is set here) + RemainTime
    //     "mm : ss" = time limit left. Screen position: engine data, NOT FOUND -> estimated right-aligned 14 px from the edge (as the Nabel
    //     minimap measured off the video) under the buff window (y 118).
    //   - ui/noticetext/noticetextwindow.xui bakalMsgNoti (font_deco 22 bold italic 39,217,255, GlowVer2 0,38,86 -> outline in that colour) at
    //     the label's (0,0) = 100 px above the screen centre: "파티가 [%s] 지휘관 버프를 사용했습니다." (BakalRaid_Briefing_Msg_07) and
    //     "파티가 작전 주둔지로 복귀하였습니다." (Msg_11). Fade .25 / 2.15 / .6 s (estimated, the event window is 3 s).
    //   - Tab emergency dodge (SkillId.Dash, 1.6 s, project move without original UI): the Nabel guard ring's first slot (SpecialGaugeCommon #0
    //     ring + #1 radial refill 222,72,251) around the uGUI HP orb, remaining seconds in TimeSmall, as the IMGUI ring did.
    public sealed partial class RaidDemoApp
    {
        UiAtlas bkAtlas;
        UiFactory bkF;
        RectTransform bkRoot, bkHudNode, bkMapNode, bkTipNode, bkNotice, bkDodge, bkMe;
        XuiView bkHud, bkTip, bkMapBg, bkTimer;
        int bkHudStamp = -10, bkMiniStamp = -10;
        const string BkTimeSmall = "interface2/raid/raidcommon/numtimesmall/timesmall.img", BkNav = "contents/2022/bakalraid/ui/bakal_navigation/";
        const string BkMinimapXui = "contents/2022/bakalraid/xui/minimap/minimapmain.xui",
            BkMyPos = "contents/2022/machinerevolution/ui/machine_navigation/machine_gamenavigation.img#41";
        const float BkHudX = 594, BkHudY = 0, BkMapRight = 786, BkMapY = 118, BkMapW = 121; // window: bakalmain.xui; minimap: estimated (see above)
        // buff window
        readonly UiButton[] bkBuffBtn = new UiButton[BakalBuffRules.Count];
        readonly Image[] bkBuffDim = new Image[BakalBuffRules.Count], bkBuffDur = new Image[BakalBuffRules.Count];
        readonly Text[] bkBuffCount = new Text[BakalBuffRules.Count];
        readonly UiNumberSet[] bkBuffSecs = new UiNumberSet[BakalBuffRules.Count];
        readonly int[] bkBuffCountShown = new int[BakalBuffRules.Count], bkBuffSecShown = new int[BakalBuffRules.Count];
        readonly float[] bkBuffDimShown = new float[BakalBuffRules.Count], bkBuffDurShown = new float[BakalBuffRules.Count];
        UiButton bkOpenBtn, bkCloseBtn;
        Image bkGauge, bkTipBg;
        Text bkRate, bkCoin, bkTipTitle, bkTipDetail;
        int bkRateShown = -1, bkCoinShown = -1, bkHover = -1, bkTipShown = -2;
        float bkFillShown = -1;
        bool bkOpenShown;

        // minimap
        sealed class BkCell
        {
            public RectTransform At, Monster, Attribute;
            public Image Face, Hp;
            public readonly RectTransform[] Door = new RectTransform[4], Ctrl = new RectTransform[4];
            public readonly Image[][] Icons = new Image[4][];
            public int PartySig = -1, FaceShown = -1;
            public float HpShown = -1;
            public bool MonsterOn, WarnOn;
        }
        readonly BkCell[] bkCells = new BkCell[RaidSimulation.RoomCount + 1];
        Text bkTime;
        int bkTimeShown = -1, bkMapExtra = -1;
        Image bkMeImg;
        // notice
        Text bkNoticeText;
        CanvasGroup bkNoticeGroup;
        int bkNoticeKey = -1;
        static string[] bkBuffUseMsg;
        const string BkCampReturnMsg = "파티가 작전 주둔지로 복귀하였습니다."; // String table 20 BakalRaid_Briefing_Msg_11
        // dodge
        Image bkDodgeSweep;
        UiNumberSet bkDodgeSecs;
        float bkDodgeSweepShown = -1;
        int bkDodgeSecShown = -1;
        bool bkDodgeCooling;

        void BuildUhBakal()
        {
            if (bkAtlas == null)
            {
                bkAtlas = UiAtlas.Load("UiBakal/uibakal");
            }

            if (bkAtlas == null || uhF == null)
            {
                return;
            }

            var hudLayout = bkAtlas.Layout("contents/2022/bakalraid/xui/main/bakalhud.xui");
            var tipLayout = bkAtlas.Layout("contents/2022/bakalraid/xui/main/container/npcbufftooltip.xui");
            var mapLayout = bkAtlas.Layout(BkMinimapXui);
            var noticeLayout = bkAtlas.Layout("ui/noticetext/noticetextwindow.xui");

            if (hudLayout == null || tipLayout == null || mapLayout == null || noticeLayout == null)
            {
                return;
            }

            bkF = new UiFactory(uhF.Ui, bkAtlas);
            bkRoot = bkF.Node(uhRoot, "Bakal buff window + minimap (follow-up 5)", 0, 0, 800, 0);
            bkRoot.anchorMin = bkRoot.anchorMax = bkRoot.pivot = new Vector2(1, 1);
            bkRoot.anchoredPosition = Vector2.zero;
            BuildUhBakalHud(hudLayout, tipLayout);
            BuildUhBakalMap(mapLayout);
            BuildUhBakalNotice(noticeLayout);
            BuildUhBakalDodge();
            UhShow(bkRoot, false);
        }

        void BuildUhBakalHud(XuiLayout layout, XuiLayout tipLayout)
        {
            bkHudNode = bkF.Node(bkRoot, "bakalhud.xui", BkHudX, BkHudY, 209, 114);
            var skip = new System.Collections.Generic.HashSet<string> { "angerAni_00", "angerAni_01", "angerAni_02", "bakalAngerAni", "hardFrameEffectAni",
                "padSelect", "npc_tooltip", "monsterWarnning", "durationEndAni", "newBuffAni", "dimAni" };
            bkHud = XuiBuilder.Build(bkF, layout, bkHudNode, -1, skip);
            bkGauge = bkHud.Gauge("angerGauge");
            bkRate = bkHud.Text("gaugeRate");
            bkCoin = bkHud.Text("coinCount");
            var explain = bkHud.Text("explainBuff");

            if (explain != null)
            {
                explain.text = ""; // the engine's line: string NOT FOUND -> empty
            }

            bkOpenBtn = bkHud.Button("openBtn");
            bkCloseBtn = bkHud.Button("closeBtn");
            System.Action toggle = () =>
            {
                if (ChatBlocksInput || sim == null)
                {
                    return;
                }

                bakalBoardOpen = !bakalBoardOpen;
                bakalBoardConfirm = -1;
                Debug.Log("[BAKAL_BOARD_LOCAL] hud-click open=" + bakalBoardOpen + " tick=" + sim.TickIndex);
            };

            if (bkOpenBtn != null)
            {
                bkOpenBtn.Clicked = toggle;
            }

            if (bkCloseBtn != null)
            {
                bkCloseBtn.Clicked = toggle;
                UhShow(bkCloseBtn, false);
            }

            for (int i = 0; i < BakalBuffRules.Count; i++)
            {
                int index = i;
                string slot = "npc/npc_0" + i;
                var b = bkHud.Button(slot + "/faceBtn");

                if (b != null)
                {
                    var face = bkAtlas.Sprite(BkNav + "icon/bakal_partybuff.img#" + BakalBuffIcon[i]);
                    b.Up = b.Over = b.Down = b.Disable = face;
                    b.Refresh();
                    b.Clicked = () =>
                    {
                        if (!ChatBlocksInput)
                        {
                            bakalBuffPressed = index + 1;
                        }
                    };
                    b.Hovered = on =>
                    {
                        if (on)
                        {
                            bkHover = index;
                        }
                        else if (bkHover == index)
                        {
                            bkHover = -1;
                        }
                    };
                    bkBuffBtn[i] = b;
                    // durationGauge (CircleGauge, Alpha 128): PartyBuffCooltime.ani = #5 cut from the top while the buff runs
                    var dur = bkHud.Rect(slot + "/faceBtn/durationGauge");

                    if (dur != null)
                    {
                        var g = bkF.Gauge(dur, "cover", BkNav + "icon/bakal_partybuff.img#5", 0, 0, 26, 26, true);
                        g.fillOrigin = (int)Image.OriginVertical.Top;
                        g.fillAmount = 0;
                        g.color = new Color(1, 1, 1, 128 / 255f);
                        bkBuffDur[i] = g;
                    }

                    var key = bkHud.Rect(slot + "/faceBtn/keyNumber");

                    if (key != null)
                    {
                        var n = bkF.Numbers(key, "digits", BkTimeSmall, 0, 0, 6, 11, 2, 0);
                        n.Glyph = c => c >= '0' && c <= '9' ? c - '0' : -1;
                        n.Set((i + 1).ToString());
                        n.SetTint(new Color32(255, 130, 187, 255)); // numberColor
                    }

                    var secs = bkF.Numbers(b.transform, "recharge seconds", BkTimeSmall, 0, 8, 26, 11, 1, 0);
                    secs.Glyph = c => c >= '0' && c <= '9' ? c - '0' : -1;
                    bkBuffSecs[i] = secs;
                }

                bkBuffCount[i] = bkHud.Text(slot + "/faceBtn/countTxt");
                // dimImg (#5, Alpha 128): filled from the top so a recharge can show the share left
                var dim = bkHud.Image(slot + "/dimImg");

                if (dim != null)
                {
                    dim.type = Image.Type.Filled;
                    dim.fillMethod = Image.FillMethod.Vertical;
                    dim.fillOrigin = (int)Image.OriginVertical.Top;
                    dim.fillAmount = 1;
                    bkBuffDim[i] = dim;
                }

                bkBuffCountShown[i] = bkBuffSecShown[i] = -1;
                bkBuffDimShown[i] = bkBuffDurShown[i] = -1;
            }

            // tooltip (npcbufftooltip.xui), placed under the window with its right edge on the screen edge (estimated)
            bkTipNode = bkF.Node(bkRoot, "npcbufftooltip.xui", 800 - 199, BkHudY + 116, 199, 56);
            bkTip = XuiBuilder.Build(bkF, tipLayout, bkTipNode);
            bkTipTitle = bkTip.Text("background/title");
            bkTipDetail = bkTip.Text("background/detail");
            bkTip.Show("background/subText", false);
            bkTip.Show("background/detailAppend", false);
            bkTipBg = bkTip.Image("background");
            UhShow(bkTipNode, false);
        }

        void BuildUhBakalMap(XuiLayout layout)
        {
            bkMapNode = bkF.Node(bkRoot, "minimapmain.xui", BkMapRight - BkMapW, BkMapY, BkMapW, 140);
            int bgAt = layout.FindPath("MinimapMain/BackGround");

            if (bgAt >= 0)
            {
                bkMapBg = XuiBuilder.Build(bkF, layout, bkMapNode, bgAt);
            }

            int slotAt = layout.FindPath("MinimapMain/SlotCtrl/slot_00");
            var skip = new System.Collections.Generic.HashSet<string> { "HismaSlot", "SkasaSlot", "SparazziSlot", "PathArrow", "PartyPing", "FlickerAni",
                "NormalPartyIcon", "Percent", "RightArrow", "LeftArrow", "Screen" };

            for (int n = 1; n <= 4; n++)
            {
                for (int k = 1; k <= n; k++)
                {
                    skip.Add("PartyIconAni" + n + "_" + k);
                }
            }

            string[] doors = { "Up", "Right", "Down", "Left" };

            for (int r = 0; r < bkCells.Length && slotAt >= 0; r++)
            {
                var c = new BkCell();
                c.At = bkF.Node(bkMapNode, "room " + r, 0, 0, 27, 27);
                var v = XuiBuilder.Build(bkF, layout, c.At, slotAt, skip);

                for (int d = 0; d < 4; d++)
                {
                    int at = BkFind(layout, slotAt, "Path/" + doors[d]);

                    if (at < 0)
                    {
                        continue;
                    }

                    c.Door[d] = v.Rects[at];
                    int ryg = layout.Find(doors[d] + "RYG", at);

                    if (ryg >= 0 && v.Rects[ryg] != null)
                    {
                        v.Rects[ryg].gameObject.SetActive(false); // the boss-colour door rim: not used
                    }
                }

                int mon = layout.Find("Monster", slotAt);

                if (mon >= 0)
                {
                    c.Monster = v.Rects[mon];
                    int face = layout.Find("MonsterFace", mon), hp = layout.Find("GaugeCtrl", mon);
                    c.Face = face >= 0 ? v.Images[face] : null;
                    c.Hp = hp >= 0 ? v.Gauges[hp] : null;
                }

                int attr = layout.Find("Attribute", slotAt);

                if (attr >= 0)
                {
                    c.Attribute = v.Rects[attr];
                }

                for (int n = 1; n <= 4; n++)
                {
                    int ctrl = BkFind(layout, slotAt, "PartyPin/BossPartyCtrl/PartyCtrl" + n);

                    if (ctrl < 0)
                    {
                        continue;
                    }

                    c.Ctrl[n - 1] = v.Rects[ctrl];
                    c.Icons[n - 1] = new Image[n];

                    for (int k = 1; k <= n; k++)
                    {
                        int ic = layout.Find("PartyIcon" + n + "_" + k, ctrl);
                        c.Icons[n - 1][k - 1] = ic >= 0 ? v.Images[ic] : null;
                    }
                }

                bkCells[r] = c;
            }

            // MyPosition00.ani over the cells
            bkMe = bkF.Node(bkMapNode, "MyPosition00.ani", 0, 0, 0, 0);
            bkMeImg = bkF.Frame(bkMe, "img", BkMyPos, -18, -18, 1, 1, true);
            UhShow(bkMe, false);
            int timerAt = layout.FindPath("BakalTimerBackground");

            if (timerAt >= 0)
            {
                var host = bkF.Node(bkMapNode, "BakalTimerBackground", 3, 112, 116, 24);
                bkTimer = XuiBuilder.Build(bkF, layout, host, timerAt);
                int label = layout.Find("RemainTimeText", timerAt), time = layout.Find("RemainTime", timerAt);

                if (label >= 0 && bkTimer.Texts[label] != null)
                {
                    bkTimer.Texts[label].text = "남은 시간"; // <20::BakalRaid_BossRemainTime>
                }

                bkTime = time >= 0 ? bkTimer.Texts[time] : null;
            }

            bkMapExtra = -1;
            UhShow(bkMapNode, false);
        }

        static int BkFind(XuiLayout layout, int root, string path)
        {
            int at = root;

            foreach (var part in path.Split('/'))
            {
                at = layout.Find(part, at);

                if (at < 0)
                {
                    return -1;
                }
            }

            return at;
        }

        void BuildUhBakalNotice(XuiLayout layout)
        {
            if (bkBuffUseMsg == null)
            {
                bkBuffUseMsg = new string[BakalBuffRules.Count];

                for (int i = 0; i < bkBuffUseMsg.Length; i++)
                {
                    bkBuffUseMsg[i] = "파티가 [" + BakalBuffRules.Names[i] + "] 지휘관 버프를 사용했습니다.";
                }
            } // Briefing_Msg_07
            int at = layout.Find("bakalMsgNoti");
            bkNotice = bkF.Node(uhRoot, "noticetextwindow.xui bakalMsgNoti", 0, 0, 800, 60);
            bkNotice.anchorMin = bkNotice.anchorMax = new Vector2(.5f, .5f);
            bkNotice.pivot = new Vector2(.5f, 1);
            bkNotice.anchoredPosition = new Vector2(0, 100);
            bkNoticeGroup = bkNotice.gameObject.AddComponent<CanvasGroup>();
            bkNoticeGroup.blocksRaycasts = false;
            bkNoticeGroup.interactable = false;
            int size = at >= 0 ? Mathf.RoundToInt(layout.AttrFloat(at, "textSize", 22)) : 22;
            var color = at >= 0 ? layout.AttrColor(at, "TextColor", new Color32(39, 217, 255, 255)) : (Color)new Color32(39, 217, 255, 255);
            bkNoticeText = bkF.Text(bkNotice, "text", 0, 0, 800, 60, size, color, true, 1, true);
            bkNoticeText.fontStyle = FontStyle.BoldAndItalic; // textWeight 700, textitalic
            NmOutline(
                bkNoticeText,
                at >= 0 ? layout.AttrColor(at, "GlowColor", new Color32(0, 38, 86, 255)) : (Color)new Color32(0, 38, 86, 255));
            UhShow(bkNotice, false);
        }

        void BuildUhBakalDodge()
        {
            if (uhHpAt == null)
            {
                return;
            }

            const float R = 27, slotScale = .73f * R / 34f;
            bkDodge = uhF.Node(uhHpAt, "Bakal Tab dodge", 29 + UhGuardAt[0].x * R, 29 + UhGuardAt[0].y * R, 0, 0);
            uhF.Frame(bkDodge, "ring", UhGaugeCommon + "0", -30 * slotScale, -30 * slotScale, slotScale, slotScale);
            bkDodgeSweep = uhF.Frame(bkDodge, "sweep", UhGaugeCommon + "1", -30 * slotScale, -30 * slotScale, slotScale, slotScale);
            bkDodgeSweep.type = Image.Type.Filled;
            bkDodgeSweep.fillMethod = Image.FillMethod.Radial360;
            bkDodgeSweep.fillOrigin = (int)Image.Origin360.Top;
            bkDodgeSweep.fillClockwise = true;
            bkDodgeSweep.color = new Color32(222, 72, 251, 255);
            bkDodgeSweep.fillAmount = 1;
            bkDodgeSecs = bkF.Numbers(bkDodge, "seconds", BkTimeSmall, -13, -9, 26, 11, 1, 0);
            bkDodgeSecs.Glyph = c => c >= '0' && c <= '9' ? c - '0' : -1;
            UhShow(bkDodge, false);
        }

        // ================= per frame (UpdateUiHud) =================
        // Returns true while a Bakal view under uhRoot (not the dodge ring: that one lives in the bottom HUD) is shown.
        bool UpdateUhBakal()
        {
            if (bkRoot == null)
            {
                return false;
            }

            bool bakal = sim != null && sim.IsBakalContent && inGame; // 2026-12-11: not Nabel / 수련의 방 / 깨어난 숲 (극)
            bool hudOn = bakal && UhFresh(bkHudStamp);
            bool mapOn = bakal && UhFresh(bkMiniStamp) && sim.RoomsEnabled;
            UhShow(bkHudNode, hudOn);
            UhShow(bkMapNode, mapOn);
            UhShow(bkRoot, hudOn || mapOn);

            if (hudOn)
            {
                UpdateUhBakalHud();
            }
            else if (bkTipShown != -2)
            {
                bkTipShown = -2;
                UhShow(bkTipNode, false);
            }

            if (mapOn)
            {
                UpdateUhBakalMap();
            }

            bool notice = bakal && UpdateUhBakalNotice();
            UhShow(bkNotice, notice);
            bool dodge = bkDodge != null && bakal && UhFresh(uhHudStamp) && uhPlayer != null && uiHudWanted;
            UhShow(bkDodge, dodge);

            if (dodge)
            {
                UpdateUhBakalDodge(uhPlayer);
            }

            return hudOn || mapOn || notice;
        }

        void UpdateUhBakalHud()
        {
            float leftS = Mathf.Max(0, sim.TimeLimit - sim.Elapsed), f = sim.TimeLimit > 0 ? Mathf.Clamp01(leftS / sim.TimeLimit) : 0;
            float q = Mathf.Round(f * 109) / 109f;

            if (q != bkFillShown && bkGauge != null)
            {
                bkFillShown = q;
                bkGauge.fillAmount = q;
            }

            int pct = Mathf.FloorToInt(f * 100);

            if (pct != bkRateShown && bkRate != null)
            {
                bkRateShown = pct;
                bkRate.text = pct + "%";
            }

            int coin = Mathf.Clamp(sim.ReviveCharges, 0, 99);

            if (coin != bkCoinShown && bkCoin != null)
            {
                bkCoinShown = coin;
                bkCoin.text = coin.ToString("00");
            }

            bool open = bakalBoardOpen;

            if (open != bkOpenShown)
            {
                bkOpenShown = open;
                UhShow(bkOpenBtn, !open);
                UhShow(bkCloseBtn, open);
            }

            bool leader = sim.IsPartyLeader(net.LocalPlayerId); // 2026-12-07 user rule: party leaders only; the others see every face fully dimmed (the xui dimImg), no message
            for (int i = 0; i < BakalBuffRules.Count; i++)
            {
                int n = sim.BakalBuffTicket(i);

                if (n != bkBuffCountShown[i] && bkBuffCount[i] != null)
                {
                    bkBuffCountShown[i] = n;
                    bkBuffCount[i].text = n > 0 ? n.ToString() : "";
                }

                float cool = sim.BakalBuffCoolLeft(i),
                    total = Mathf.Max(
                    BakalBuffRules.CoolSeconds[i],
                    BakalBuffRules.SharedCoolMs / 1000f);
                float dim = n <= 0 || !leader ? 1 : cool > 0 ? Mathf.Clamp01(cool / total) : 0;
                dim = Mathf.Round(dim * 26) / 26f;

                if (dim != bkBuffDimShown[i] && bkBuffDim[i] != null)
                {
                    bkBuffDimShown[i] = dim;
                    bkBuffDim[i].fillAmount = dim;
                    bkBuffDim[i].enabled = dim > 0;
                }

                int secs = n > 0 && leader && cool > 0 ? Mathf.CeilToInt(cool) : -1;

                if (secs != bkBuffSecShown[i] && bkBuffSecs[i] != null)
                {
                    bkBuffSecShown[i] = secs;
                    bkBuffSecs[i].Set(secs < 0 ? "" : BkSecondsText(secs));
                }

                int until = i == BakalBuffRules.AddDamage
                    ? sim.BakalDamageUntil
                    : i == BakalBuffRules.AllImmune ? sim.BakalImmuneUntil : i == BakalBuffRules.Invincible ? sim.BakalInvincibleUntil : 0;
                float dur = BakalBuffRules.DurationSeconds[i] > 0 && until > sim.TickIndex
                    ? Mathf.Clamp01((until - sim.TickIndex) / (BakalBuffRules.DurationSeconds[i] * 60f))
                    : 0;
                dur = Mathf.Round(dur * 26) / 26f;

                if (dur != bkBuffDurShown[i] && bkBuffDur[i] != null)
                {
                    bkBuffDurShown[i] = dur;
                    bkBuffDur[i].fillAmount = dur;
                }
            }

            if (bkHover != bkTipShown)
            {
                bkTipShown = bkHover;
                bool tip = bkHover >= 0 && bkHover < BakalBuffRules.Count;
                UhShow(bkTipNode, tip);

                if (tip)
                {
                    var desc = BakalBuffRules.Desc[bkHover];
                    int lines = 1;

                    for (int k = 0; k < desc.Length; k++)
                    {
                        if (desc[k] == '\n')
                        {
                            lines++;
                        }
                    }

                    float h = 25 + lines * 13 + 8; // detail line height: estimated (font 11)
                    if (bkTipTitle != null)
                    {
                        bkTipTitle.text = BakalBuffRules.Names[bkHover];
                    }

                    if (bkTipDetail != null)
                    {
                        bkTipDetail.text = desc;
                    }

                    bkTipNode.sizeDelta = new Vector2(199, h);
                    var bgRect = bkTip.Rect("background");

                    if (bgRect != null)
                    {
                        bgRect.sizeDelta = new Vector2(199, h);
                    }

                    if (bkTipBg != null)
                    {
                        bkTipBg.rectTransform.sizeDelta = new Vector2(199, h);
                    }
                }
            }
        }
        static string[] bkSecondsText;

        static string BkSecondsText(int s)
        {
            if (bkSecondsText == null)
            {
                bkSecondsText = new string[601];

                for (int i = 0; i < bkSecondsText.Length; i++)
                {
                    bkSecondsText[i] = i.ToString();
                }
            }

            return s >= 0 && s < bkSecondsText.Length ? bkSecondsText[s] : s.ToString();
        }

        void UpdateUhBakalMap()
        {
            // phase 2: the extra room (2,3) sits above column 2 -> the 3 x 3 grid moves down one row
            int extra = sim.BakalBossHere && (sim.PhaseTwoBattlefieldActive || sim.BakalBossRoom == RaidSimulation.BakalExtraRoom) ? 1 : 0;

            if (extra != bkMapExtra)
            {
                BkLayoutMap(extra);
            }

            int boss = sim.BossRoomId, me = net != null ? net.LocalPlayerId : -1, myRoom = -1;
            float hp = Mathf.Clamp01(sim.BakalHpFraction);
            int face = sim.PhaseTwoBattlefieldActive ? 0 : 1;

            for (int r = 0; r < bkCells.Length; r++)
            {
                var c = bkCells[r];

                if (c == null || r == RaidSimulation.BakalExtraRoom && extra == 0)
                {
                    continue;
                }

                bool mon = r == boss && hp > 0;

                if (mon != c.MonsterOn)
                {
                    c.MonsterOn = mon;
                    UhShow(c.Monster, mon);
                }

                if (mon)
                {
                    if (face != c.FaceShown && c.Face != null)
                    {
                        c.FaceShown = face;
                        c.Face.sprite = bkAtlas.Sprite(BkFacePiece(face));
                    }

                    float q = Mathf.Round(hp * 22) / 22f;

                    if (q != c.HpShown && c.Hp != null)
                    {
                        c.HpShown = q;
                        c.Hp.fillAmount = q;
                    }
                }

                bool warn = false;

                for (int k = 0; k < sim.RoomFires.Count; k++)
                {
                    var fire = sim.RoomFires[k];

                    if (fire.RoomId == r && fire.EndTick > sim.TickIndex)
                    {
                        warn = true;
                        break;
                    }
                }

                if (warn != c.WarnOn)
                {
                    c.WarnOn = warn;
                    UhShow(c.Attribute, warn);
                }

                // party marks: one per member in the room (slot numbers 1..4), packed as a signature so the art changes only on a move
                int count = 0, sig = 0;

                for (int i = 0; i < sim.Players.Count; i++)
                {
                    var p = sim.Players[i];

                    if (p.Departed || p.RoomId != r)
                    {
                        continue;
                    }

                    if (p.Id == me)
                    {
                        myRoom = r;
                    }

                    if (count < 4)
                    {
                        sig |= (p.Id & 7) << (count * 3);
                        count++;
                    }
                }

                sig |= count << 12;

                if (sig != c.PartySig)
                {
                    c.PartySig = sig;

                    for (int n = 1; n <= 4; n++)
                    {
                        UhShow(c.Ctrl[n - 1], n == count);

                        if (n != count || c.Icons[n - 1] == null)
                        {
                            continue;
                        }

                        for (int k = 0; k < n; k++)
                        {
                            var img = c.Icons[n - 1][k];

                            if (img != null)
                            {
                                img.sprite = bkAtlas.Sprite(BkMarkPiece((sig >> (k * 3)) & 7));
                            }
                        }
                    }
                }
            }

            // MyPosition00.ani on the local player's cell
            float t = (Time.unscaledTime * 1000f) % 1700f;
            bool on = myRoom >= 0 && bkCells[myRoom] != null && t < 400;
            UhShow(bkMe, on);

            if (on)
            {
                var a = bkCells[myRoom].At.anchoredPosition;
                bkMe.anchoredPosition = new Vector2(
                    a.x + 12,
                    a.y - 13); // cell centre: myPosAni<rc> (29 + 31 col, 29 + 31 row) = slot + (12, 13)
                float rate = t < 200 ? Mathf.Lerp(.3f, .8f, t / 200f) : Mathf.Lerp(.8f, 1f, (t - 200) / 200f);
                float alpha = t < 200 ? t / 200f : 1 - (t - 200) / 200f;
                bkMe.localScale = new Vector3(rate, rate, 1);

                if (bkMeImg != null)
                {
                    bkMeImg.color = new Color(1, 1, 1, alpha);
                }
            }

            int secsLeft = Mathf.FloorToInt(Mathf.Max(0, sim.TimeLimit - sim.Elapsed));

            if (secsLeft != bkTimeShown && bkTime != null)
            {
                bkTimeShown = secsLeft;
                bkTime.text = (secsLeft / 60).ToString("00") + " : " + (secsLeft % 60).ToString("00");
            }
        }

        void BkLayoutMap(int extra)
        {
            bkMapExtra = extra;
            float off = extra * 31;

            for (int r = 0; r < bkCells.Length; r++)
            {
                var c = bkCells[r];

                if (c == null)
                {
                    continue;
                }

                bool ex = r == RaidSimulation.BakalExtraRoom;
                UhShow(c.At, !ex || extra == 1);

                if (ex)
                {
                    UiFactory.TopLeft(c.At, 17 + 31 * 2, 16, 27, 27);
                }
                else
                {
                    UiFactory.TopLeft(c.At, 17 + 31 * (r % 3), 16 + 31 * (r / 3) + off, 27, 27);
                }

                for (int d = 0; d < 4; d++)
                {
                    int to = ex ? -1 : RaidSimulation.NeighborRoom(r, d == 1 ? 1 : d == 3 ? -1 : 0, d == 0 ? -1 : d == 2 ? 1 : 0);
                    UhShow(c.Door[d], to >= 0);
                }
            }

            float h = Mathf.Max(31 * (3 + extra) + 27, 112 + off + 24 + 4);
            bkMapNode.sizeDelta = new Vector2(BkMapW, h);

            if (bkMapBg != null)
            {
                int bg = bkMapBg.Layout.FindPath("MinimapMain/BackGround");

                if (bg >= 0 && bkMapBg.Rects[bg] != null)
                {
                    bkMapBg.Rects[bg].sizeDelta = new Vector2(BkMapW, h);
                }

                if (bg >= 0 && bkMapBg.Images[bg] != null)
                {
                    bkMapBg.Images[bg].rectTransform.sizeDelta = new Vector2(BkMapW, h);
                }
            }

            if (bkTimer != null)
            {
                int tb = bkTimer.Layout.FindPath("BakalTimerBackground");

                if (tb >= 0 && bkTimer.Rects[tb] != null)
                {
                    ((RectTransform)bkTimer.Rects[tb].parent).anchoredPosition = new Vector2(3, -(112 + off));
                }
            }
        }
        static string[] bkFaceNames, bkMarkNames;

        static string BkFacePiece(int f)
        {
            if (bkFaceNames == null)
            {
                bkFaceNames = new string[2];

                for (int i = 0; i < 2; i++)
                {
                    bkFaceNames[i] = BkNav + "icon/bakal_monsterfacesmall.img#" + i;
                }
            }

            return bkFaceNames[Mathf.Clamp(f, 0, 1)];
        }

        static string BkMarkPiece(int slot)
        {
            if (bkMarkNames == null)
            {
                bkMarkNames = new string[4];

                for (int i = 0; i < 4; i++)
                {
                    bkMarkNames[i] = "interface2/raid/raidcommon/partymarksmall/party_mark_small.img#" + (i + 1);
                }
            }

            return bkMarkNames[Mathf.Clamp(slot, 0, 3)];
        }

        // 2026-12-06 12p alliance [PARTY MAX] 1: the refusal in the same bakalMsgNoti style. PROJECT TEXT (the original message is not
        //  recovered). The battlefield board (IMGUI, drawn over every canvas) covers the screen centre, so while it is open the notice
        //  moves to the top edge above the board's frame; it goes back to its place when the board closes.
        static string BkBusyMsg(int m) => (m == RaidSimulation.AllianceBakal
            ? "폭룡왕 바칼"
            : DragonRules.Names[Mathf.Clamp(m, 0, DragonRules.Count - 1)]) + "의 던전에 다른 파티가 입장해 있습니다";
        bool bkNoticeOnBoard;

        void BkNoticeOnBoard(bool on)
        {
            if (bkNotice == null || on == bkNoticeOnBoard)
            {
                return;
            }

            bkNoticeOnBoard = on;
            bkNotice.anchorMin = bkNotice.anchorMax = on ? new Vector2(.5f, 1f) : new Vector2(.5f, .5f);
            bkNotice.anchoredPosition = on ? new Vector2(0, -6) : new Vector2(0, 100);
        }

        bool UpdateUhBakalNotice()
        {
            if (bkNoticeText == null)
            {
                return false;
            }

            const float hold = 2.15f, life = UtIn + hold + UtOut;
            int key = -1;
            float age = 99;

            for (int k = 0; k < sim.Events.Count; k++)
            {
                var ev = sim.Events[k];

                if (ev.Age >= life || ev.Age >= age)
                {
                    continue;
                }

                if (ev.Kind == "BakalBuffUse")
                {
                    key = Mathf.Clamp((int)ev.Value, 0, BakalBuffRules.Count - 1);
                    age = ev.Age;
                }
                else if (ev.Kind == "BakalCampReturn")
                {
                    key = 100;
                    age = ev.Age;
                }
                else if (ev.Kind == "AllianceDungeonBusy")
                {
                    key = 200 + Mathf.Clamp(RaidSimulation.AllianceMonsterOfDest((int)ev.Value), 0, 3);
                    age = ev.Age;
                } // 2026-12-06 [PARTY MAX] 1 refusal
            }

            if (key < 0)
            {
                bkNoticeKey = -1;
                BkNoticeOnBoard(false);
                return false;
            }

            if (key != bkNoticeKey)
            {
                bkNoticeKey = key;
                bkNoticeText.text = key >= 200 ? BkBusyMsg(key - 200) : key == 100 ? BkCampReturnMsg : bkBuffUseMsg[key];
            }

            BkNoticeOnBoard(key >= 200 && bakalBoardOpen);
            bkNoticeGroup.alpha = UtEnvelope(age, hold);
            return true;
        }

        void UpdateUhBakalDodge(PlayerState p)
        {
            float left = Mathf.Max(0, p.Cooldowns[(int)SkillId.Dash]);
            const float total = 1.6f;
            float sweep = left <= 0 ? 1f : 1f - Mathf.Clamp01(left / total);
            sweep = Mathf.Round(sweep * 32) / 32f;

            if (sweep != bkDodgeSweepShown)
            {
                bkDodgeSweepShown = sweep;
                bkDodgeSweep.fillAmount = sweep;
            }

            bool cooling = left > 0;

            if (cooling != bkDodgeCooling)
            {
                bkDodgeCooling = cooling;
                bkDodgeSweep.color = cooling ? new Color32(222, 72, 251, 150) : new Color32(222, 72, 251, 255);
            }

            int secs = cooling ? Mathf.CeilToInt(left) : -1;

            if (secs != bkDodgeSecShown)
            {
                bkDodgeSecShown = secs;
                bkDodgeSecs.Set(secs < 0 ? "" : BkSecondsText(secs));
            }
        }
    }
}
