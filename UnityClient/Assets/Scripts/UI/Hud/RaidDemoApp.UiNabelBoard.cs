using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-06 Nabel battlefield board (상황판, Insert / N) as the ORIGINAL PC window in uGUI (user: "이거 무슨파티인지 식별이어려워",
    //  "그냥 모든 부분 원작 원본으로"). Replaces the IMGUI board of RaidDemoApp.NabelBoard.cs (its logic -- travel, retreat, the 꿈의 간섭
    //  click, the bot QA path -- stays there). Docs/architecture/nabel-board-ui-20261206.md.
    //  Layout: contents/2025/artificialgodraid/ui/artificialgodraidmainboardwindow.xui (Tools/xui_groups_nboard.py -> Resources/UiNBoard):
    //   - 'mainboard': bg BgLoop.ani, teleport_pannel (TeleportWindow.xui: NinePatch #83 board + <artificial_god_raid_main_board_00>),
    //     boss_0..2 (BossInfo_Renew.xui), timeline_0..19 (TimelineInfo_Renew.xui), party_info_bg Navigation #23 + party_info_0..2
    //     (PartyInfo.xui + PartyInfoUser.xui), slot_pannel (match_board_img #87 LINEARDODGE, portal_img #70, slot_0..48 + slot_nightmare =
    //     Slot.xui with PartyMark.xui x3 and SlotPos.xui), bottom_frame_pannel (btn_back <artificial_god_back_button_0> "후퇴", btn_guide,
    //     the board alpha slide alpha_gauge_bg #17 / alpha_gauge #18 / thumb #19).
    //   - 'help' > 'matching' (Navigation #86 + <nabel_help_match_0..11>), opened by btn_guide.
    //   - 'slot_tooltip' (MonsterTooltip.xui) on a hovered boss battlefield.
    //  ANIs (BgLoop, the slot holograms 01AnimaPhase1Loop / 01EldirhPhase1Loop / 00NabelPhase1Loop, PartyPosition, Battle, PartyBattle_00) are
    //  the Tools/ImportNabelBoard.py sheets (Resources/NabelBoard) played by ProjectDawn.UI.UiSheetAni.
    //  Party identification (the user's complaint): each party's mark sits in ITS OWN party_mark_<p> spot of Slot.xui (x 7 / 24 / 41), the own
    //  party carries PartyMark.xui my_party (Navigation #22 LINEARDODGE), and party_info_<p> lists its members (Party_Mark_LargeRYG number,
    //  img_me on the local player, img_leader, name). 1-4 player raids: only the own party.
    //  READING (inferred, not in data) -- also listed in the doc:
    //   - window placement: right-aligned 800 x 600 (the same reading as the miniboard, RaidDemoApp.UiMinimap.cs), Window layer.
    //   - party index 0 / 1 / 2 -> Party_Mark_Medium #11 / #12 / #13 (R / Y / G), party_mark_<index>, party_info_<index>, member number
    //     Party_Mark_LargeRYG #(1 + 4 x party + member); img_me replaces img_num on the local player's row; img_leader on the party's first seat.
    //   - boss rows: boss_0 / 1 / 2 = Anima / Eldir / Nabel; bg #77 + face bg #76 (purple) for Anima / Eldir, #75 / #74 (red) for Nabel
    //     (frame colours of their MonsterFace frames); face_img MonsterFace #4 Anima, #2 Eldir, #0 Nabel matched by picture to the HUD's
    //     monster/monsterface.img 2539 / 2543 / 2527; state_txt = the boss name (NabelPatternRules.Name, the HUD's name source).
    //   - timeline rows = the mob battlefields in field order, cleared ones removed; no face (MonsterFace frame per mob NOT FOUND).
    //   - teleport_pannel shown while the board can be used to travel (sim.NabelBoardTravelOpen).
    //   - slot_bg / slot_pos only on battlefield cells, dimmed on cleared / locked ones (as the v117 IMGUI board); party_position + party_line
    //     on a slot that holds any party; Battle.ani on the own party's slot while it fights; PartyBattle_00 on a fighting party's mark.
    //   - the alpha slide fades every mainboard part but the bottom frame (CurrentValue 255 / MaxValue 255 -> alpha value / 255).
    //   - slot_tooltip placed next to the hovered slot (its xui Pos 800,36 is outside the window: engine-placed).
    public sealed partial class RaidDemoApp
    {
        const string NbXui = "contents/2025/artificialgodraid/ui/artificialgodraidmainboardwindow.xui";
        const string NbNav = "contents/2025/artificialgodraid/ui/navigation/navigation.img#";
        const string NbFace = "contents/2025/artificialgodraid/ui/navigation/monsterface.img#";
        const string NbMark = "interface2/raid/raidcommon/party_mark_medium/party_mark_medium.img#";
        const string NbRyg = "interface2/raid/raidcommon/party_mark_large/party_mark_largeryg.img#";
        const string NbSlotNum = "contents/2025/artificialgodraid/ui/navigation/slotnum.img#";
        const int NbCells = 49, NbNight = NbCells; // slot index 49 = slot_nightmare
        static readonly HashSet<string> NbSkip = new HashSet<string>{
   "minimap","2phase_open","3phase_open","incoming_pannel","heat_start","draw_warning","monster_shield","monster_shield_break",
   "warning_target_src_img","warning_target_dest_img","warning_target_aim_ani","teleport_party_mark","party_pin","select_pin_pos",
   "mouse_click_area","boss_buff_0","boss_buff_1","boss_buff_2","hp_lock_0","hp_lock_1","hp_lock_2","remain_time_pannel","debuff_state_ani",
   "boss_party_hp_0","boss_party_hp_1","boss_party_hp_2","recovery_img","encroach_img","face_char","party_buff_0","party_buff_1","party_buff_2",
   "timeline_scroll","timeline_clip_area","alphaslide","match_board_img"};
        // 2026-12-06 help variant: the window holds one help panel per raid mode (normal #83 / hard #84 / single #85 / matching #86,
        //  Research/nabel-raid-mode-20261206). This build follows neither mode exactly; which one is shown is the coordinator's call
        //  (comparison in the doc). match_board_img (Navigation #87, the R / Y / G party areas) exists only in matching mode and is not built.
        const string NbHelpVariant = "normal"; // user 2026-12-06: normal #83 with the lines that do not fit this build hidden (NbHelpTrim)
        static readonly string[] NbHelpVariants = { "normal", "hard", "single", "matching" };

        sealed class NbSlot
        {
            public RectTransform Root, Bg, Dimmed, Hover, Lock, Pos, Party, Line, Monster, Battle, PartyPos;
            public Image Row, Col, LineImg;
            public int Tint = -1;
            public readonly RectTransform[] Mark = new RectTransform[3], Mine = new RectTransform[3], MarkBattle = new RectTransform[3];
            public readonly Image[] Icon = new Image[3];
            public UiSheetAni Holo, PartyAni, BattleAni;
            public readonly UiSheetAni[] MarkAni = new UiSheetAni[3];
        }

        sealed class NbRow
        {
            public RectTransform Root, Lock, Battle, Hover, Role, Face;
            public Image BgImg, FaceBg, FaceImg, Hp;
            public Text Pos, State;
            public int FaceLv;
            public readonly RectTransform[] BattleParty = new RectTransform[3];
        }

        sealed class NbCard
        {
            public RectTransform Root;
            public Text Pos, Coin, Clear;
            public readonly RectTransform[] Row = new RectTransform[4], Me = new RectTransform[4], Leader = new RectTransform[4];
            public readonly Image[] Num = new Image[4];
            public readonly Text[] Name = new Text[4];
        }
        UiAtlas nbAtlas;
        UiFactory nbF;
        GameObject nbRoot;
        RectTransform nbWin, nbTip, nbHelp, nbThumb;
        XuiView nbView;
        XuiLayout nbL;
        Material nbPremul;
        bool nbBuildFailed;
        readonly NbSlot[] nbSlots = new NbSlot[NbCells + 1];
        readonly NbRow[] nbBoss = new NbRow[3];
        readonly NbRow[] nbTime = new NbRow[20];
        readonly NbCard[] nbCards = new NbCard[3];
        RectTransform nbTeleport;
        UiButton nbBack;
        Image nbAlphaGauge;
        Text nbTipTitle, nbTipPos;
        Image nbTipMon;
        public int nbQaHoverCell = -1;
        readonly List<CanvasGroup> nbFade = new List<CanvasGroup>();
        int nbStamp = -10;
        float nbAlpha = 1;
        bool nbDragAlpha, nbHelpOpen;
        UiLateTick nbTick;
        // confirm (ui/raid/common/confirmwindow.xui, the same build as the 꿈의 간섭 confirm)
        GameObject nbConfirmRoot;
        Text nbConfirmMsg;
        bool nbConfirmFailed;
        // per-frame scratch (no allocations in the update)
        readonly int[] nbPartyCell = { -9, -9, -9 };
        readonly bool[] nbPartyBattle = new bool[3], nbPartyOn = new bool[3];

        void StampNabelBoardUi()
        {
            if (!UhRepaint)
            {
                return;
            }

            nbStamp = Time.frameCount;

            if (nbTick == null)
            {
                var go = new GameObject("Nabel board tick (UiNabelBoard)");
                go.transform.SetParent(transform, false);
                nbTick = go.AddComponent<UiLateTick>();
                nbTick.Tick = UpdateUiNabelBoard;
            }
        }
        bool NbWanted => UhFresh(nbStamp) && sim != null && sim.IsNabel && nabelBoardOpen;

        void UpdateUiNabelBoard()
        {
            bool want = NbWanted;

            if (!want)
            {
                if (nbRoot != null && nbRoot.activeSelf)
                {
                    nbRoot.SetActive(false);
                    nbDragAlpha = false;
                }

                UpdateNbConfirm(false);
                return;
            }

            if (nbRoot == null && (nbBuildFailed || !BuildUiNabelBoard()))
            {
                return;
            }

            if (!nbRoot.activeSelf)
            {
                nbRoot.SetActive(true);
                nbHelpOpen = false;
                FlowRecord("NabelBoardUiOpened");
            }

            UpdateNbBoard();
            UpdateNbConfirm(nabelBoardConfirm >= 0 || nabelRetreatConfirm);
        }

        // ---------------- build ----------------
        bool BuildUiNabelBoard()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (nbAtlas == null)
            {
                nbAtlas = UiAtlas.Load("UiNBoard/uinboard");
            }

            nbL = nbAtlas != null ? nbAtlas.Layout(NbXui) : null;

            if (nbL == null)
            {
                nbBuildFailed = true;
                Debug.LogError("[UI_LAYER] Nabel board layout missing (Tools/ImportXuiUi.py nboard)");
                return false;
            }

            LoadNabelBoardArt();
            ui.EnsureEventSystem();

            if (nbPremul == null)
            {
                var sh = Resources.Load<Shader>("Shaders/Premultiplied");
                nbPremul = sh != null ? new Material(sh) { name = "NabelBoardPremul" } : ui.GraphicMaterial;
            }

            nbF = new UiFactory(ui, nbAtlas);
            nbRoot = new GameObject("Nabel board (artificialgodraidmainboardwindow.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)nbRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            // the 800 x 600 window, right-aligned (READING, see the header)
            nbWin = nbF.Node(rootRect, "ArtificialGodRaidMainBoardWindow", 0, 0, 800, 600);
            nbWin.anchorMin = nbWin.anchorMax = nbWin.pivot = new Vector2(1, 1);
            nbWin.anchoredPosition = Vector2.zero;
            var block = nbWin.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            block.raycastTarget = true;
            var area = nbWin.gameObject.AddComponent<UiPointerArea>();
            area.Down = NbPointerDown;
            area.Up = _ => nbDragAlpha = false;
            int main = nbL.Find("mainboard");
            nbView = XuiBuilder.Build(nbF, nbL, nbWin, main, NbSkip);
            var v = nbView;
            // ANIs
            NbAni(v.Rect("mainboard/bg"), "nb_bg");
            nbTeleport = v.Rect("teleport_pannel");

            // slots
            for (int s = 0; s <= NbCells; s++)
            {
                string id = s < NbCells ? "slot_" + s : "slot_nightmare";
                var root = v.Rect(id);

                if (root == null)
                {
                    continue;
                }

                var sl = new NbSlot { Root = root };
                string p = id + "/normal_pannel/";
                sl.Bg = v.Rect(p + "slot_bg");
                sl.Dimmed = v.Rect(p + "dimmed");
                sl.Hover = v.Rect(p + "mouse_hover");
                sl.Lock = v.Rect(p + "monster_lock");
                sl.Monster = v.Rect(p + "monster");
                sl.Battle = v.Rect(p + "warning_battle");
                sl.Pos = v.Rect(p + "slot_pos");
                sl.Party = v.Rect(p + "party");
                sl.PartyPos = v.Rect(p + "party/party_normal/party_position");
                sl.Line = v.Rect(p + "party/party_normal/party_line");
                sl.LineImg = v.Image(p + "party/party_normal/party_line");
                sl.Row = v.Image(p + "slot_pos/slot_row");
                sl.Col = v.Image(p + "slot_pos/slot_col");

                if (s < NbCells)
                {
                    NbSet(sl.Row, NbSlotNum + (s / 7));
                    NbSet(sl.Col, NbSlotNum + (7 + s % 7));
                } // SlotNum A..G = #0..#6, 1..7 = #7..#13
                for (int k = 0; k < 3; k++)
                {
                    string m = p + "party/party_normal/party_mark/party_mark_" + k;
                    sl.Mark[k] = v.Rect(m);
                    sl.Mine[k] = v.Rect(m + "/my_party");
                    sl.MarkBattle[k] = v.Rect(m + "/party_battle");
                    sl.Icon[k] = v.Image(m + "/party_icon");

                    if (sl.Icon[k] != null)
                    {
                        var pc = NbMark + (11 + k);
                        sl.Icon[k].sprite = nbAtlas.Sprite(pc);
                        var pi = nbAtlas.Piece(pc);

                        if (pi != null)
                        {
                            sl.Icon[k].rectTransform.sizeDelta = new Vector2(pi.w, pi.h);
                        }
                    }
                }

                UhShow(v.Rect(p + "monster_role_img"), false); // NOT FOUND: which monster role the engine marks with #65
                nbSlots[s] = sl;
            }

            // boss rows (BossInfo_Renew.xui)
            for (int k = 0; k < 3; k++)
            {
                var r = NbBuildRow("boss_" + k, true);
                nbBoss[k] = r;

                if (r == null)
                {
                    continue;
                }

                int stage = k;
                bool nabel = stage == 2;
                NbSet(r.BgImg, NbNav + (nabel ? 75 : 77));
                NbSet(r.FaceBg, NbNav + (nabel ? 74 : 76));
                NbSet(r.FaceImg, NbFace + NbObj[stage].Face[0]);

                if (r.State != null)
                {
                    r.State.text = NabelPatternRules.Name(stage, 1);
                }
            }

            // timeline rows (TimelineInfo_Renew.xui)
            for (int k = 0; k < 20; k++)
            {
                var r = NbBuildRow("timeline_" + k, false);
                nbTime[k] = r;

                if (r != null)
                {
                    UhShow(r.Root, false);
                    UhShow(r.Face, false);

                    if (r.State != null)
                    {
                        r.State.text = "";
                    }
                }
            }

            // party cards (PartyInfo.xui + PartyInfoUser.xui)
            for (int c = 0; c < 3; c++)
            {
                string p = "party_info_" + c;
                var root = v.Rect(p);

                if (root == null)
                {
                    continue;
                }

                var card = new NbCard
                {
                    Root = root,
                    Pos = v.Text(p + "/party_pos"),
                    Coin = v.Text(p + "/party_coin_cnt"),
                    Clear = v.Text(p + "/party_clear_cnt")
                };

                for (int m = 0; m < 4; m++)
                {
                    string u = p + "/party_member_" + m;
                    card.Row[m] = v.Rect(u);
                    card.Me[m] = v.Rect(u + "/img_me");
                    card.Leader[m] = v.Rect(u + "/img_leader");
                    card.Num[m] = v.Image(u + "/img_num");
                    card.Name[m] = v.Text(u + "/txt_name");

                    if (card.Num[m] != null)
                    {
                        var pc = NbRyg + (1 + 4 * c + m);
                        card.Num[m].sprite = nbAtlas.Sprite(pc);
                    }
                }

                nbCards[c] = card;
            }

            // bottom frame: 후퇴 (btn_back), help (btn_guide), alpha slide
            nbBack = v.Button("btn_back");

            if (nbBack != null)
            {
                nbBack.Clicked = () =>
                {
                    if (!ChatBlocksInput
                    && sim != null
                    && !sim.NabelInCamp)
                    {
                        nabelRetreatConfirm = true;
                        nabelBoardConfirm = -1;
                    }
                };
            }

            var guide = v.Button("btn_guide");

            if (guide != null)
            {
                guide.Clicked = () =>
                {
                    nbHelpOpen = !nbHelpOpen;
                    FlowRecord("NabelBoardHelp " + (nbHelpOpen ? "open" : "close"));
                };
            }

            nbAlphaGauge = v.Image("alpha_gauge_bg/alpha_gauge");

            if (nbAlphaGauge != null)
            {
                nbAlphaGauge.type = Image.Type.Filled;
                nbAlphaGauge.fillMethod = Image.FillMethod.Horizontal;
                nbAlphaGauge.fillOrigin = 0;
                nbAlphaGauge.fillAmount = 1;
            }

            var gaugeBg = v.Rect("alpha_gauge_bg");

            if (gaugeBg != null)
            {
                int si = nbL.Find("alphaslide");
                nbThumb = (RectTransform)nbF.Frame(
                    gaugeBg,
                    "alphaslide thumb #19",
                    NbNav + "19",
                    0,
                    si >= 0 ? nbL.Nodes[si].y : -1).transform;
            }

            // the alpha slide fades every mainboard part but the bottom frame
            var mb = v.Rects[main];

            for (int i = 0; i < mb.childCount; i++)
            {
                var ch = mb.GetChild(i);

                if (ch.name == "bottom_frame_pannel")
                {
                    continue;
                }

                var g = ch.gameObject.AddComponent<CanvasGroup>();
                g.blocksRaycasts = false;
                g.interactable = false;
                nbFade.Add(g);
            }

            // help panel ('help' > 'matching'), texts wrapped where the xui gives lineNum > 1
            int help = nbL.Find("help");

            if (help >= 0)
            {
                nbHelp = nbF.Node(nbWin, "help", 0, 0, 0, 0);
                var hskip = new HashSet<string>(NbSkip);

                foreach (var hvn in NbHelpVariants)
                {
                    if (hvn != NbHelpVariant)
                    {
                        hskip.Add(hvn);
                    }
                }

                var hv = XuiBuilder.Build(nbF, nbL, nbHelp, help, hskip);
                NbHelpTrim(hv);

                for (int i = 0; i < nbL.Nodes.Length; i++)
                {
                    if (hv.Texts[i] != null && nbL.AttrFloat(i, "lineNum", 1) > 1)
                    {
                        hv.Texts[i].horizontalOverflow = HorizontalWrapMode.Wrap;

                        if (nbL.AttrFloat(i, "TextSortVerticalType", 0) == 1)
                        {
                            hv.Texts[i].alignment = TextAnchor.MiddleLeft;
                        }
                    }
                }

                UhShow(nbHelp, false);
            }

            // slot tooltip (MonsterTooltip.xui)
            int tip = nbL.Find("slot_tooltip");

            if (tip >= 0)
            {
                nbTip = nbF.Node(nbWin, "slot_tooltip", 0, 0, 246, 116);
                var tv = XuiBuilder.Build(nbF, nbL, nbTip, tip, NbSkip);
                nbTipTitle = tv.Text("slot_tooltip/bg/title");
                nbTipPos = tv.Text("slot_tooltip/bg/pos_icon/pos");
                nbTipMon = tv.Image("slot_tooltip/bg/bg_mon");
                UhShow(
                    tv.Rect("slot_tooltip/bg/detail_pannel"),
                    false); // user 2026-12-06: portrait + name only (no penalty / benefit lines)
                            // title: the xui text box (43,8 187 x 21) runs under pos_icon (184,9): left-aligned (the xui default) and cut before the icon
                if (nbTipTitle != null)
                {
                    nbTipTitle.alignment = TextAnchor.UpperLeft;
                    nbTipTitle.rectTransform.sizeDelta = new Vector2(184 - 43 - 2, nbTipTitle.rectTransform.sizeDelta.y);
                    nbTipTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
                    nbTipTitle.resizeTextForBestFit = true;
                    nbTipTitle.resizeTextMinSize = 8;
                    nbTipTitle.resizeTextMaxSize = Mathf.Max(8, nbTipTitle.fontSize);
                }

                UhShow(nbTip, false);
            }

            ui.Adopt(nbRoot, UiLayer.Window);
            nbRoot.SetActive(false);
            FlowRecord("UiNabelBoardBuilt nodes=" + nbL.Nodes.Length);
            return true;
        }

        NbRow NbBuildRow(string id, bool boss)
        {
            var v = nbView;
            var root = v.Rect(id);

            if (root == null)
            {
                return null;
            }

            string p = id + "/normal_pannel/info_pannel/";
            var r = new NbRow
            {
                Root = root,
                Lock = v.Rect(p + "enter_lock_img"),
                Battle = v.Rect(p + "battle_pannel"),
                Role = v.Rect(p + "monster_role_img"),
                Face = v.Rect(p + "face_img"),
                BgImg = v.Image(p + "bg_img"),
                FaceBg = v.Image(p + "face_bg_img"),
                FaceImg = v.Image(p + "face_img"),
                Pos = v.Text(p + "pos_txt"),
                State = v.Text(p + "state_txt"),
                Hover = v.Rect(id + "/normal_pannel/mouse_hover_img")
            };

            for (int k = 0; k < 3; k++)
            {
                r.BattleParty[k] = v.Rect(p + "battle_pannel/battle_party_" + k);
            }

            if (boss)
            {
                r.Hp = v.Gauge(id + "/normal_pannel/boss_hp");
            }

            var cast = v.Gauge(p + "casting_gauge");

            if (cast != null)
            {
                cast.fillAmount = 0; // the casting gauge has no source here: empty track
            }

            UhShow(r.Role, false);
            UhShow(r.Lock, false);
            UhShow(r.Battle, false);
            UhShow(r.Hover, false);
            var lvl = v.Rect(id + "/normal_pannel/level_img");

            if (boss)
            {
                UhShow(lvl, false);
            }

            if (boss)
            {
                var t = v.Text(id + "/normal_pannel/boss_hp_txt");

                if (t != null)
                {
                    t.text = "";
                }
            } // NOT FOUND: the engine's boss_hp_txt format
            return r;
        }

        void NbSet(Image img, string piece)
        {
            if (img == null)
            {
                return;
            }

            var s = nbAtlas.Sprite(piece);

            if (s == null)
            {
                return;
            }

            img.sprite = s;
            var pc = nbAtlas.Piece(piece);

            if (pc != null)
            {
                img.rectTransform.sizeDelta = new Vector2(pc.w, pc.h);
            }

            img.enabled = true;
        }

        UiSheetAni NbAni(RectTransform at, string id)
        {
            BkEffect e;

            if (at == null || !fx.TryGetValue(id, out e))
            {
                return null;
            }

            var sh = GetSheet(e.resource, e.width, e.height, e.frames);

            if (sh.Texture == null || sh.Order.Length == 0)
            {
                return null;
            }

            var a = UiSheetAni.Create(at, id, e.blendHint == "premul" ? nbPremul : UiLayers.GraphicMaterial);
            int count = e.frameCount > 0 ? e.frameCount : sh.Order[sh.Order.Length - 1] + 1;
            var origin = e.anchor != null && e.anchor.Length >= 2 ? new Vector2(e.anchor[0], e.anchor[1]) : Vector2.zero;
            a.Bind(sh.Texture, sh.Width, sh.Height, sh.Rows, sh.ByFrame, origin, t => EffectFrameAt(e, count, t, true, 0f));
            return a;
        }

        static readonly Color32[] NbPartyTint =
        {
            new Color32(0xe9, 0x36, 0x37, 0xff),
            new Color32(0xff, 0xf0, 0x00, 0xff),
            new Color32(0x66, 0xff, 0x37, 0xff)
        };

        // ---------------- per frame ----------------
        int NbOwnParty()
        {
            if (net == null || !net.IsDawn)
            {
                return 0;
            }

            if (sim.InterfereRoster)
            {
                return Mathf.Clamp(sim.PartyOfSlot(net.LocalPlayerId), 0, 2);
            }

            return Mathf.Clamp(net.Dawn.AllianceParty, 0, 2);
        }

        // board coordinates (800 x 600 window, y down) of the mouse
        bool NbMouse(Vector2 screen, out Vector2 p)
        {
            p = Vector2.zero;
            var cam = UiLayers != null ? UiLayers.LayerCamera(UiLayer.Window) : null;
            Vector2 local;

            if (nbWin == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(nbWin, screen, cam, out local))
            {
                return false;
            }

            p = new Vector2(local.x + 800, -local.y);
            return true;
        }

        bool NbOver(Image img)
        {
            if (img == null || !img.isActiveAndEnabled)
            {
                return false;
            }

            return RectTransformUtility.RectangleContainsScreenPoint(
                img.rectTransform,
                Input.mousePosition,
                UiLayers != null ? UiLayers.LayerCamera(UiLayer.Window) : null);
        }

        int NbHoverCell(Vector2 p)
        {
            for (int row = 0; row < 7; row++)
            {
                for (int col = 0; col < 7; col++)
                {
                    if (BoardInSlot(p, BoardSlot(col, row)))
                    {
                        return col + 7 * row;
                    }
                }
            }

            return -1;
        }

        void NbPointerDown(PointerEventData e)
        {
            if (sim == null || !sim.IsNabel)
            {
                return;
            }

            Vector2 p;

            if (!NbMouse(e.position, out p))
            {
                return;
            }

            if (e.button == PointerEventData.InputButton.Left && p.x >= 44 && p.x <= 136 && p.y >= 563 && p.y <= 577)
            {
                nbDragAlpha = true;
                return;
            } // alpha_gauge_bg (44,566) 92 x 8
            if (e.button != PointerEventData.InputButton.Left && e.button != PointerEventData.InputButton.Right)
            {
                return;
            }

            if (ChatBlocksInput || nabelBoardConfirm >= 0 || nabelRetreatConfirm)
            {
                return;
            }

            int cell = NbHoverCell(p);

            if (cell < 0)
            {
                return;
            }

            var alliance = BoardAlliance();

            if (alliance != null && BoardInterfereClick(alliance, cell))
            {
                return; // 2026-12-06 12p: another party's mark during 꿈의 간섭 (joint mode only)
            }

            int f = RaidSimulation.NabelFieldAtCell(cell);

            if (f < 0)
            {
                return;
            }

            bool approach = sim.NabelShareOn
                && sim.RaidBuffInterfereActive
                && RaidSimulation.NabelFieldIsBoss(f); // 2026-12-07 original mode: 꿈의 간섭 -> the held boss field's gate room
            if (sim.NabelFieldHeldByOther(f) && !approach)
            {
                FlowRecord("NabelTravelRefused heldByOther field=" + f);
                Debug.Log("[NABEL_BOARD] refused: another party's dungeon holds field " + f + " (꿈의 간섭 + the party mark to interfere)");
                return;
            } // option 1, log-only
            if (sim.NabelBoardTravelOpen && sim.NabelFieldOpen(f))
            {
                nabelBoardConfirm = f;
                nabelRetreatConfirm = false;
            }
        }

        void UpdateNbBoard()
        {
            var v = nbView;
            float now = Time.unscaledTime;
            Vector2 mouse;
            bool inside = NbMouse(Input.mousePosition, out mouse);

            // alpha slide
            if (nbDragAlpha)
            {
                if (!Input.GetMouseButton(0))
                {
                    nbDragAlpha = false;
                }
                else if (inside)
                {
                    nbAlpha = Mathf.Clamp01((mouse.x - 44) / 92f);
                }
            }

            if (nbAlphaGauge != null && Mathf.Abs(nbAlphaGauge.fillAmount - nbAlpha) > .001f)
            {
                nbAlphaGauge.fillAmount = nbAlpha;

                if (nbThumb != null)
                {
                    nbThumb.anchoredPosition = new Vector2(Mathf.Round(92 * nbAlpha) - 1, nbThumb.anchoredPosition.y);
                }

                for (int i = 0; i < nbFade.Count; i++)
                {
                    nbFade[i].alpha = nbAlpha;
                }
            }

            UhShow(nbTeleport, sim.NabelBoardTravelOpen);

            if (nbBack != null)
            {
                nbBack.Interactable = !sim.NabelInCamp;
            }

            UhShow(nbHelp, nbHelpOpen);
            // where every party is: own from the local simulation, the others from the server's RaidAlliance (fields 8 / 9)
            int own = NbOwnParty();
            var alliance = BoardAlliance();
            NbPartyCells(own, alliance);
            int hoverCell = nbQaHoverCell >= 0 ? nbQaHoverCell : inside && !nbHelpOpen ? NbHoverCell(mouse) : -1;

            // slots
            for (int s = 0; s <= NbCells; s++)
            {
                var sl = nbSlots[s];

                if (sl == null)
                {
                    continue;
                }

                bool night = s == NbCells;
                int f = night ? -1 : RaidSimulation.NabelFieldAtCell(s);
                bool boss = f >= 0
                    && RaidSimulation.NabelFieldIsBoss(f),
                    done = f >= 0 && sim.NabelFieldCleared(f),
                    open = f >= 0 && sim.NabelFieldOpen(f);
                UhShow(sl.Bg, night || f >= 0);
                UhShow(sl.Dimmed, !night && (f < 0 ? sim.NabelCellCleared(s) : done || !open));
                UhShow(sl.Hover, hoverCell == s && f >= 0 && open && sim.NabelBoardTravelOpen);
                UhShow(sl.Lock, boss && !open && !done);
                UhShow(sl.Pos, f >= 0);
                // the boss hologram (slot 'monster'), hidden once cleared
                bool holo = boss && !done;

                if (holo && sl.Holo == null)
                {
                    int st = RaidSimulation.NabelFieldBossStage(f);
                    sl.Holo = NbAni(sl.Monster, st <= 0 ? "nb_holo_anima" : st == 1 ? "nb_holo_eldir" : "nb_holo_nabel");
                }

                UhShow(sl.Monster, holo);
                // parties on this slot
                bool any = false;
                int tint = -1;

                for (int k = 0; k < 3; k++)
                {
                    bool here = nbPartyOn[k] && nbPartyCell[k] == s;
                    any |= here;

                    if (here && tint != own)
                    {
                        tint = k;
                    }

                    UhShow(sl.Mark[k], here);

                    if (!here)
                    {
                        continue;
                    }

                    UhShow(sl.Mine[k], k == own);

                    if (nbPartyBattle[k] && sl.MarkAni[k] == null)
                    {
                        sl.MarkAni[k] = NbAni(sl.MarkBattle[k], "nb_partybattle");
                    }

                    UhShow(sl.MarkBattle[k], nbPartyBattle[k]);
                }

                UhShow(sl.Party, any);

                if (any && sl.PartyAni == null)
                {
                    sl.PartyAni = NbAni(sl.PartyPos, "nb_partypos");
                }

                if (any && tint >= 0 && sl.Tint != tint)
                {
                    sl.Tint = tint;
                    var c = NbPartyTint[tint];

                    if (sl.PartyAni != null)
                    {
                        sl.PartyAni.Image.color = c;
                    }

                    if (sl.LineImg != null)
                    {
                        sl.LineImg.color = c;
                    }
                }

                bool battle = nbPartyCell[own] == s && nbPartyBattle[own];

                if (battle && sl.BattleAni == null)
                {
                    sl.BattleAni = NbAni(sl.Battle, "nb_battle");
                }

                UhShow(sl.Battle, battle);
            }

            // boss rows
            for (int k = 0; k < 3; k++)
            {
                var r = nbBoss[k];

                if (r == null)
                {
                    continue;
                }

                int f = RaidSimulation.NabelBossField(k);

                if (f < 0)
                {
                    UhShow(r.Root, false);
                    continue;
                }

                bool done = sim.NabelFieldCleared(f), open = sim.NabelFieldOpen(f);
                int cell = RaidSimulation.NabelCellOfField(f);

                if (r.Pos != null && r.Pos.text != RaidSimulation.NabelFieldCell[f])
                {
                    r.Pos.text = RaidSimulation.NabelFieldCell[f];
                }

                UhShow(r.Lock, !open && !done);
                NbRowBattle(r, cell);
                {
                    int lv = NbBossLevel(f, cell, alliance, own);

                    if (r.FaceLv != lv)
                    {
                        r.FaceLv = lv;
                        NbSet(r.FaceImg, NbFace + NbObj[k].Face[lv]);

                        if (r.State != null)
                        {
                            r.State.text = NabelPatternRules.Name(k, lv + 1);
                        }
                    }
                }

                if (r.Hp != null)
                {
                    float hp = NbBossHp(f, cell, alliance, own);

                    if (Mathf.Abs(r.Hp.fillAmount - hp) > .001f)
                    {
                        r.Hp.fillAmount = hp;
                    }
                }

                UhShow(r.Hover, inside && !nbHelpOpen && NbOver(r.BgImg));
            }

            // timeline rows: the mob battlefields still standing
            int row = 0;

            for (int f = 0; f < RaidSimulation.NabelFieldCount && row < 20; f++)
            {
                if (RaidSimulation.NabelFieldIsBoss(f) || sim.NabelFieldCleared(f))
                {
                    continue;
                }

                var r = nbTime[row++];

                if (r == null)
                {
                    continue;
                }

                UhShow(r.Root, true);

                if (r.Pos != null && r.Pos.text != RaidSimulation.NabelFieldCell[f])
                {
                    r.Pos.text = RaidSimulation.NabelFieldCell[f];
                }

                UhShow(r.Lock, !sim.NabelFieldOpen(f));
                NbRowBattle(r, RaidSimulation.NabelCellOfField(f));
                UhShow(r.Hover, inside && !nbHelpOpen && NbOver(r.BgImg));
            }

            for (; row < 20; row++)
            {
                UhShow(nbTime[row] != null ? nbTime[row].Root : null, false);
            }

            // party cards
            for (int c = 0; c < 3; c++)
            {
                NbUpdateCard(c, own, alliance);
            }

            // tooltip: a hovered boss battlefield
            int tf = hoverCell >= 0 ? RaidSimulation.NabelFieldAtCell(hoverCell) : -1;
            bool tipOn = nbTip != null && tf >= 0 && RaidSimulation.NabelFieldIsBoss(tf);
            UhShow(nbTip, tipOn);

            if (tipOn)
            {
                int stage = RaidSimulation.NabelFieldBossStage(tf), lv = NbBossLevel(tf, hoverCell, alliance, own);
                var ob = NbObj[stage];
                string name = NabelPatternRules.Name(stage, lv + 1); // = <AG_raid_*_Name> of that level (nabelobject.cos [monster name])
                if (nbTipTitle != null && nbTipTitle.text != name)
                {
                    nbTipTitle.text = name;
                }

                if (nbTipShown != stage * 10 + lv)
                {
                    nbTipShown = stage * 10 + lv;
                    NbSet(nbTipMon, NbTipImg + ob.Tip[lv]);
                }

                if (nbTipPos != null && nbTipPos.text != RaidSimulation.NabelFieldCell[tf])
                {
                    nbTipPos.text = RaidSimulation.NabelFieldCell[tf];
                }

                var at = BoardSlot(hoverCell % 7, hoverCell / 7);
                float x = at.x + 70, y = at.y - 70;

                if (x + 246 > 800)
                {
                    x = at.x - 250;
                }

                nbTip.anchoredPosition = new Vector2(x, -Mathf.Clamp(y, 0, 600 - 116));
                nbTip.SetAsLastSibling();
            }
        }

        // where every party is: own from the local simulation (a guest party stands in its host's battlefield), the others from RaidAlliance
        void NbPartyCells(int own, RaidAlliance alliance)
        {
            for (int k = 0; k < 3; k++)
            {
                nbPartyCell[k] = -9;
                nbPartyBattle[k] = false;
                nbPartyOn[k] = false;
            }

            nbPartyOn[own] = true;
            // 2026-12-07 (user: "베이스캠프 방은 따로 디자인이 달라. 요 근방 어디에 있었어"): the original board has no separate camp slot -- every raid
            //  member starts on the 악몽 slot (slot_nightmare, reference video y5wM7MB6TSA 01:16: R / Y / G marks + the red PartyPosition ring there).
            //  Our base camp and the nightmare room both stand on that slot.
            nbPartyCell[own] = sim.NabelInCamp || sim.NabelInNightmare
                ? NbNight
                : sim.NabelCell >= 0 && sim.NabelCell < NbCells ? sim.NabelCell : -9;
            nbPartyBattle[own] = !sim.NabelInCamp && !sim.NabelInNightmare && !sim.NabelCanTravel;

            if (alliance != null)
            {
                foreach (var party in alliance.Parties)
                {
                    if (party.Index < 0 || party.Index > 2 || party.Index == own || party.Status == "Empty")
                    {
                        continue;
                    }

                    nbPartyOn[party.Index] = true;
                    nbPartyCell[party.Index] = -9;

                    if (party.Status != "Fighting")
                    {
                        continue; // 2026-12-06: a Failed / Cleared party has left the raid -- its last board cell is not drawn (its card stays)
                    }

                    nbPartyCell[party.Index] = party.BoardCell > 0 && party.BoardCell <= NbCells ? party.BoardCell - 1 : NbNight;
                    nbPartyBattle[party.Index] = party.BoardCell > 0 && party.BoardBattle; // 0 = base camp / nightmare (server)
                }
            }
        }
        // 2026-12-06 per-object board data from the original raid-normal object script (contents/2025/artificialgodraid nabelobject.cos,
        //  Research/nabel-raid-mode-20261206/object-tooltips.txt): [monster face index] (MonsterFace.img), [monster tooltip index]
        //  (Tooltip.img portrait) and [benefit tooltip] per level. Our stages: 0 = `AN` (인공신 / 오만의 악 아니마), 1 = `EL` (연구소장 / 선각자
        //  엘디르), 2 = `NA` levels 1-2 (만들어진 신 / 무지의 악 나벨; level 0 = 무의지의 장벽 is not in this build). Level = the boss phase - 1.
        //  The tooltip shows portrait + name only (user 2026-12-06).
        const string NbTipImg = "contents/2025/artificialgodraid/ui/navigation/tooltip.img#";

        sealed class NbObjInfo
        {
            public int[] Face, Tip;
        }
        static readonly NbObjInfo[] NbObj ={
   new NbObjInfo{Face=new[]{4,5},Tip=new[]{5,6}}, // `AN`
   new NbObjInfo{Face=new[]{2,3},Tip=new[]{7,8}}, // `EL`
   new NbObjInfo{Face=new[]{0,1},Tip=new[]{3,4}}, // `NA` levels 1 / 2
  };

        // help 'normal' (#83) trimmed to what this build has (user 2026-12-06): original strings only, a hidden line leaves empty space.
        //  _1 keeps its first line (목표) without "실패 : '자각의 경계' 소진."; _2 / _3 (<자각의 경계 감소 조건>) hidden; _5 drops its last
        //  line "악몽 던전에서 대기실로 이동할 수 있습니다."; _10 / _11 (the 무의지의 장벽 / HP 잠금 icon captions) hidden.
        //  The layout json keeps the resolved original strings (not the string keys), so the lines are found by their own original text.
        void NbHelpTrim(XuiView hv)
        {
            for (int i = 0; i < nbL.Nodes.Length; i++)
            {
                var t = hv.Texts[i];

                if (t == null)
                {
                    continue;
                }

                string s = nbL.Attr(i, "string", "");

                if (s.StartsWith("목표 :") && s.Contains("실패 :"))
                {
                    t.text = NbFirstLines(t.text, 1);
                }
                else if (s.StartsWith("<자각의 경계 감소") || s.StartsWith("1. 레이드 시작 후") || s.StartsWith("‘무의지의 장벽’ 강화") || s.Contains("(HP잠금)"))
                {
                    t.gameObject.SetActive(false);
                }
                else if (s.Contains("악몽 던전에서 대기실로 이동"))
                {
                    t.text = NbFirstLines(t.text, 3);
                }
            }
        }

        static string NbFirstLines(string text, int n)
        {
            var lines = text.Replace("\\n", "\n").Split('\n');
            return string.Join("\n", lines, 0, Mathf.Min(n, lines.Length));
        }
        int nbTipShown = -1;

        // the boss level shown for a boss battlefield: the phase of the boss the party standing there fights (own: the local simulation)
        int NbBossLevel(int f, int cell, RaidAlliance alliance, int own)
        {
            if (nbPartyCell[own] == cell && sim.NabelLocation == f && sim.Boss != null)
            {
                return Mathf.Clamp(sim.Boss.Phase - 1, 0, 1);
            }

            if (alliance != null)
            {
                foreach (var party in alliance.Parties)
                {
                    if (party.Index != own && party.Status == "Fighting" && party.BoardCell - 1 == cell)
                    {
                        return Mathf.Clamp(party.Phase - 1, 0, 1);
                    }
                }
            }

            return 0;
        }

        // battle_pannel of a boss / timeline row: the marks of the parties fighting on that cell
        void NbRowBattle(NbRow r, int cell)
        {
            // 2026-12-07 (coordinator): every party standing on the cell gets its battle_party_<k> mark while the panel is up (B1 with R + Y showed
            //  only R: the party in the approach room / between rooms is on the cell but not "in battle")
            bool any = false;

            for (int k = 0; k < 3; k++)
            {
                any |= nbPartyOn[k] && nbPartyCell[k] == cell && nbPartyBattle[k];
            }

            for (int k = 0; k < 3; k++)
            {
                UhShow(r.BattleParty[k], any && nbPartyOn[k] && nbPartyCell[k] == cell);
            }

            UhShow(r.Battle, any);
        }

        // boss HP of a boss battlefield: 0 once cleared; the fighting party's report (own: the local simulation) while a party is in it; full otherwise
        float NbBossHp(int f, int cell, RaidAlliance alliance, int own)
        {
            if (sim.NabelFieldCleared(f))
            {
                return 0;
            }

            if (nbPartyCell[own] == cell && sim.Boss != null && sim.Boss.MaxHp > 0)
            {
                return Mathf.Clamp01((float)((double)sim.Boss.Hp / sim.Boss.MaxHp));
            }

            if (alliance != null)
            {
                foreach (var party in alliance.Parties)
                {
                    if (party.Index != own && party.BoardCell - 1 == cell && party.Status == "Fighting" && party.BossHpPermille > 0)
                    {
                        return party.BossHpPermille / 1000f;
                    }
                }
            }

            return 1;
        }

        void NbUpdateCard(int c, int own, RaidAlliance alliance)
        {
            var card = nbCards[c];

            if (card == null)
            {
                return;
            }

            bool on = nbPartyOn[c];
            UhShow(card.Root, on);

            if (!on)
            {
                return;
            }

            int cell = nbPartyCell[c];
            string pos = cell == NbNight
                ? "악몽"
                : cell >= 0 ? RaidSimulation.NabelCellName(cell) : ""; // <artificial_god_raid_main_board_04> for the nightmare
            if (card.Pos != null && card.Pos.text != pos)
            {
                card.Pos.text = pos;
            }

            // coin / clear counts: only the own party's are known here (project mappings: shared revive charges, cleared battlefields)
            string coin = c == own ? Mathf.Clamp(sim.ReviveCharges, 0, 99).ToString() : "", clear = "";

            if (c == own)
            {
                int n = 0;

                for (int f = 0; f < RaidSimulation.NabelFieldCount; f++)
                {
                    if (sim.NabelFieldCleared(f))
                    {
                        n++;
                    }
                }

                clear = n.ToString();
            }

            if (card.Coin != null && card.Coin.text != coin)
            {
                card.Coin.text = coin;
            }

            if (card.Clear != null && card.Clear.text != clear)
            {
                card.Clear.text = clear;
            }

            // members: the twelve-seat room's seats of this party (slot order); the own party = every player in a 1-4 player raid
            int me = net != null ? net.LocalPlayerId : -1, m = 0;

            for (int i = 0; i < sim.Players.Count && m < 4; i++)
            {
                var p = sim.Players[i];
                bool mine = sim.InterfereRoster ? sim.PartyOfSlot(p.Id) == c : c == own;

                if (!mine)
                {
                    continue;
                }

                UhShow(card.Row[m], true);
                bool self = p.Id == me;
                UhShow(card.Me[m], self);
                UhShow(card.Num[m], !self);
                UhShow(card.Leader[m], m == 0);
                string nick = string.IsNullOrEmpty(p.Name) ? JobName(p.Job) : p.Name;

                if (card.Name[m] != null && card.Name[m].text != nick)
                {
                    card.Name[m].text = nick;
                }

                m++;
            }

            // a party whose seats this room does not list: its size from the alliance, number marks only (names NOT FOUND in the protocol)
            if (m == 0 && alliance != null)
            {
                foreach (var party in alliance.Parties)
                {
                    if (party.Index == c)
                    {
                        for (; m < Mathf.Min(4, party.Size); m++)
                        {
                            UhShow(card.Row[m], true);
                            UhShow(card.Me[m], false);
                            UhShow(card.Num[m], true);
                            UhShow(card.Leader[m], m == 0);

                            if (card.Name[m] != null && card.Name[m].text.Length > 0)
                            {
                                card.Name[m].text = "";
                            }
                        }
                    }
                }
            }

            for (; m < 4; m++)
            {
                UhShow(card.Row[m], false);
            }
        }

        // ---------------- travel / retreat confirm (ui/raid/common/confirmwindow.xui) ----------------
        // The questions have no original string (NOT FOUND): the v117 sentences are kept in the original confirm window.
        void UpdateNbConfirm(bool want)
        {
            if (!want)
            {
                if (nbConfirmRoot != null && nbConfirmRoot.activeSelf)
                {
                    nbConfirmRoot.SetActive(false);
                }

                return;
            }

            if (nbConfirmRoot == null && (nbConfirmFailed || !BuildNbConfirm()))
            {
                return;
            }

            if (!nbConfirmRoot.activeSelf)
            {
                nbConfirmRoot.SetActive(true);
                nbConfirmRoot.transform.SetAsLastSibling();
            }

            string q = nabelRetreatConfirm ? "베이스 캠프로 후퇴하시겠습니까?\n(진행 중인 전장 초기화 · " + RaidSimulation.NabelRetreatPenaltyFor(sim.NabelRetreatCount + 1) + "초 행동 불가)"
             : RaidSimulation.NabelFieldCell[nabelBoardConfirm] + (RaidSimulation.NabelFieldIsBoss(nabelBoardConfirm)
                 ? " " + NabelPatternRules.Name(RaidSimulation.NabelFieldBossStage(nabelBoardConfirm), 1)
                 : "") + " 전장으로 이동하시겠습니까?";

            if (nbConfirmMsg.text != q)
            {
                nbConfirmMsg.text = q;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                NbConfirmAnswer(true);
            }
        }

        void NbConfirmAnswer(bool ok)
        {
            if (ok)
            {
                if (nabelRetreatConfirm)
                {
                    nabelRetreatPressed = true;
                }
                else if (nabelBoardConfirm >= 0)
                {
                    nabelTravelPressed = nabelBoardConfirm;
                }

                nabelBoardOpen = false;
            }

            FlowRecord("NabelBoardConfirm " + (ok ? "ok" : "cancel") + (nabelRetreatConfirm ? " retreat" : " field=" + nabelBoardConfirm));
            nabelBoardConfirm = -1;
            nabelRetreatConfirm = false;
        }

        bool BuildNbConfirm()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (smAtlas == null)
            {
                smAtlas = UiAtlas.Load("UiMenu/uimenu");
            }

            var C = smAtlas != null ? smAtlas.Layout("ui/raid/common/confirmwindow.xui") : null;

            if (C == null)
            {
                nbConfirmFailed = true;
                Debug.LogError("[UI_LAYER] board confirm layout missing (Tools/ImportXuiUi.py menu)");
                return false;
            }

            var f = new UiFactory(ui, smAtlas);
            nbConfirmRoot = new GameObject("Nabel board confirm (raid/common/confirmwindow.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)nbConfirmRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Top), false);
            UhStretch(rootRect);
            var block = nbConfirmRoot.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            float w = C.Nodes[0].w, h = C.Nodes[0].h, cw = w + 12, ch = h + 32;
            var win = f.Node(rootRect, "ConfirmWindow", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, .5f);
            win.anchoredPosition = Vector2.zero;
            UiChrome(f, win, cw, ch, C.Attr(0, "TitleString", "알림"), null);
            var x = win.Find("close_button");

            if (x != null)
            {
                x.gameObject.SetActive(false);
            }

            var body = f.Node(win, "body", 6, 26, w, h);
            var cv = XuiBuilder.Build(f, C, body, -1, new HashSet<string> { "CONFIRM_EDIT" });
            int bgi = C.Find("background"), mi = C.Find("message");

            if (bgi < 0 || cv.Rects[bgi] == null)
            {
                nbConfirmFailed = true;
                Object.Destroy(nbConfirmRoot);
                nbConfirmRoot = null;
                return false;
            }

            var color = C.AttrColor(mi, "TextColor", new Color32(214, 197, 146, 255));
            nbConfirmMsg = f.Text(
                cv.Rects[bgi],
                "message",
                0,
                0,
                mi >= 0 ? C.Nodes[mi].w : 219,
                mi >= 0 ? C.Nodes[mi].h : 83,
                11,
                color,
                false,
                1);
            nbConfirmMsg.alignment = TextAnchor.MiddleCenter;
            nbConfirmMsg.horizontalOverflow = HorizontalWrapMode.Wrap;
            int oki = C.Find("OK_BUTTON"), noi = C.Find("okCancel_cancel");

            if (oki >= 0 && cv.Buttons[oki] != null)
            {
                cv.Rects[oki].anchoredPosition = new Vector2(54, -112);
                cv.Buttons[oki].Clicked = () => NbConfirmAnswer(true);
            }

            if (noi >= 0 && cv.Buttons[noi] != null)
            {
                cv.Rects[noi].anchoredPosition = new Vector2(115, -112);
                cv.Buttons[noi].Clicked = () => NbConfirmAnswer(false);
            }

            ui.Adopt(nbConfirmRoot, UiLayer.Top);
            nbConfirmRoot.SetActive(false);
            FlowRecord("UiNabelBoardConfirmBuilt");
            return true;
        }
    }
}
