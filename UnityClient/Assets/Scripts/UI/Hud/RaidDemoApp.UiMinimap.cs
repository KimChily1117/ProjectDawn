using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-06 Phase 4.9 follow-up 2 (task 3): the Nabel raid's top-right as uGUI on the Hud layer, from the original layouts
    //  (Tools/ImportXuiUi.py group 'nabel' -> Resources/UiNabel):
    //   - contents/2025/artificialgodraid/ui/artificialgodraidmainboardwindow.xui, its 'miniboard' part (the board window is 800 wide and
    //     right-aligned, so x 800 = the screen's right edge): top_frame Navigation.img #0 (613,-2) with the five raid buff buttons (PartyBuff.img,
    //     key digits Small_Stroke_White 1..5, stack digit TimeSmall, cool_time_gauge Over #60), btn_open #1..#4 + 'Ins' (shortcutChange #34) =
    //     the battlefield board (Insert / N), gauge_pannel DreamGauge.ani (DreamGauge.img #0..#4, 200 ms) + gauge_end #59 + percent, coin.
    //   - contents/2025/artificialgodraid/ui/minimapdungeon.xui at (643,83) of that window (measured off the reference video: x 1292 / y 83
    //     of a 1449 x 815 UI, i.e. 14 px from the right, right under top_frame; the window position is engine, NOT FOUND in data): bg
    //     Minimap.kor.img #5, the 3 x 3 grid of MiniMapGridSlot.xui cells (only the current room's centre cell is shown, as in the video:
    //     grid_bg #7 + Party_Mark_Small #1..#4 per member in the room, MyPosition_01.ani blink = Party_Mark_Small.kor #17 on the local
    //     player), remain_time_pannel "남은 시간" + remain_time_txt (font_deco_1_medium 14, 194,233,255), btn_back "후퇴" #1..#4 = the board's
    //     retreat confirm.
    //  Project mappings (no original data for them): the gauge ('자각의 경계', the raid's failure meter) shows the share of the time limit left
    //  (the user's 2026-11-20 time gauge, now in the original gauge art), percent = that share; coin = the party's shared revive charges.
    //  Not imported / NOT FOUND: the grid_face index (MonsterFaceSmall.img: which frame is which boss is engine data) -> no face in the cell;
    //  the "레이드 특수키 `(~) + 1~5" line under the buttons (no string found) -> buff_txt shows the hovered buff's name only.
    public sealed partial class RaidDemoApp
    {
        UiAtlas nmAtlas;
        UiFactory nmF;
        RectTransform nmRoot;
        XuiView nmBoard, nmMap;
        int uhMiniStamp = -10;
        readonly UiButton[] nmBuffBtn = new UiButton[RaidBuffRules.Count];
        readonly Image[] nmBuffCool = new Image[RaidBuffRules.Count], nmBuffCount = new Image[RaidBuffRules.Count];
        readonly UiNumberSet[] nmBuffSecs = new UiNumberSet[RaidBuffRules.Count];
        readonly int[] nmBuffShown = new int[RaidBuffRules.Count],
            nmBuffSecShown = new int[RaidBuffRules.Count],
            nmBuffStackShown = new int[RaidBuffRules.Count];
        readonly float[] nmBuffCoolShown = new float[RaidBuffRules.Count];
        Image nmGauge, nmGaugeEnd, nmMe;
        Text nmPercent, nmCoin, nmTime, nmBuffTxt;
        RectTransform nmCell;
        UiButton nmBack;
        readonly Image[] nmPartyIcon = new Image[4], nmGridParty = new Image[9 * 4];
        readonly RectTransform[] nmGrid = new RectTransform[9];
        bool nmFullShown;
        int nmPctShown = -1, nmCoinShown = -1, nmTimeShown = -1, nmGaugeFrame = -1, nmHoverShown = -2;
        float nmFillShown = -1;
        const string NmNav = "contents/2025/artificialgodraid/ui/navigation/";

        void BuildUhMinimap()
        {
            if (nmAtlas == null)
            {
                nmAtlas = UiAtlas.Load("UiNabel/uinabel");
            }

            if (nmAtlas == null)
            {
                return;
            }

            var boardLayout = nmAtlas.Layout("contents/2025/artificialgodraid/ui/artificialgodraidmainboardwindow.xui");
            var mapLayout = nmAtlas.Layout("contents/2025/artificialgodraid/ui/minimapdungeon.xui");

            if (boardLayout == null || mapLayout == null)
            {
                return;
            }

            nmF = new UiFactory(uhF.Ui, nmAtlas);
            nmRoot = nmF.Node(uhRoot, "Nabel miniboard + minimap (follow-up 2)", 0, 0, 800, 0);
            nmRoot.anchorMin = nmRoot.anchorMax = nmRoot.pivot = new Vector2(1, 1);
            nmRoot.anchoredPosition = Vector2.zero;
            nmBoard = XuiBuilder.Build(nmF, boardLayout, nmRoot, -1, new System.Collections.Generic.HashSet<string> {
                "top_frame_matching", "padSelect", "buff_in", "buff_out", "cool_time_gauge", "gauge", "gauge_reserve" });

            for (int i = 0; i < RaidBuffRules.Count; i++)
            {
                int index = i;
                var at = nmBoard.Rect("top_frame/buffBtn_" + i);

                if (at == null)
                {
                    continue;
                }

                var b = nmBoard.Button("top_frame/buffBtn_" + i + "/buffBtn");

                if (b != null)
                {
                    // the engine sets each button's art: PartyBuff #0 / #4 / #2 / #3 / #1, disabled +5 (RaidDemoApp.RaidBuff.cs RaidBuffIcon)
                    string up = NmNav + "partybuff.img#" + RaidBuffIcon[i], off = NmNav + "partybuff.img#" + (RaidBuffIcon[i] + 5);
                    b.Up = b.Over = b.Down = nmAtlas.Sprite(up);
                    b.Disable = nmAtlas.Sprite(off);
                    b.Refresh();
                    b.Clicked = () =>
                    {
                        if (!ChatBlocksInput)
                        {
                            raidBuffPressed = index + 1;
                        }
                    };
                    b.Hovered = on =>
                    {
                        if (on)
                        {
                            raidBuffHover = index;
                        }
                        else if (raidBuffHover == index)
                        {
                            raidBuffHover = -1;
                        }
                    };
                    nmBuffBtn[i] = b;
                }

                // cool_time_gauge (-2,-2) 23 x 23, Over #60 covering the part still to go (its FreeGauge mask: cut from the top instead)
                nmBuffCool[i] = nmF.Gauge(at, "cool", NmNav + "navigation.img#60", -2, -2, 23, 23, true);
                nmBuffCool[i].fillOrigin = (int)Image.OriginVertical.Top;
                nmBuffCool[i].fillAmount = 0;
                nmBuffCool[i].color = new Color(1, 1, 1, .85f);
                nmBuffCool[i].transform.SetSiblingIndex(1);
                nmBuffCount[i] = nmBoard.Image("top_frame/buffBtn_" + i + "/num_count");
                nmBuffSecs[i] = nmF.Numbers(at, "secs", "interface2/raid/raidcommon/numtimesmall/timesmall.img", 0, 2, 19, 9, 1, 1);
                nmBuffSecs[i].Glyph = c => c >= '0' && c <= '9' ? c - '0' : -1;
                nmBuffShown[i] = nmBuffSecShown[i] = nmBuffStackShown[i] = -1;
                nmBuffCoolShown[i] = -1;
            }

            nmBuffTxt = nmBoard.Text("top_frame/buff_txt");
            var open = nmBoard.Button("btn_open");

            if (open != null)
            {
                open.Clicked = () =>
                {
                    if (!ChatBlocksInput)
                    {
                        nabelBoardOpen = !nabelBoardOpen;
                        nabelBoardConfirm = -1;
                        nabelRetreatConfirm = false;
                    }
                };
            }

            var panel = nmBoard.Rect("gauge_pannel");

            if (panel != null)
            {
                nmGauge = nmF.Gauge(panel, "gauge", NmNav + "dreamgauge.img#0", 0, 0, 150, 13);
                nmGauge.transform.SetSiblingIndex(0);
                nmGaugeEnd = nmBoard.Image("gauge_pannel/gauge_end");
            }

            nmPercent = nmBoard.Text("percent");
            NmOutline(nmPercent, new Color32(58, 83, 88, 255));
            nmCoin = nmBoard.Text("coin");
            // minimap window (643,83) in the right-aligned 800 board space
            var map = nmF.Node(nmRoot, "minimapdungeon.xui", 643, 83, 143, 149);
            nmMap = XuiBuilder.Build(
                nmF,
                mapLayout,
                map,
                -1,
                new System.Collections.Generic.HashSet<string> { "grid_face", "party_icon_me" });

            for (int g = 0; g < 9; g++)
            {
                if (g != 4)
                {
                    nmMap.Show("grid_" + g, false);
                }
            }

            nmCell = nmMap.Rect("grid_4");

            for (int g = 0; g < 9; g++)
            {
                nmGrid[g] = nmMap.Rect("grid_" + g);

                for (int k = 0; k < 4; k++)
                {
                    int at = mapLayout.FindPath("grid_" + g + "/party_icon_pannel/party_icon_img_" + k);
                    nmGridParty[g * 4 + k] = at >= 0 ? nmMap.Images[at] : null;
                }

                var draw = nmMap.Rect("grid_" + g + "/draw_icon");

                if (draw != null)
                {
                    BuildNmIcons(g, draw);
                }
            }

            for (int k = 0; k < 4; k++)
            {
                nmPartyIcon[k] = nmGridParty[4 * 4 + k];
            }

            if (nmCell != null)
            {
                nmMe = nmF.Frame(nmCell, "me", "interface2/raid/raidcommon/partymarksmall/party_mark_small.kor.img#17", 0, 0);
                nmMe.enabled = false;
            }

            nmTime = nmMap.Text("remain_time_pannel/remain_time_txt");
            nmBack = nmMap.Button("btn_back");

            if (nmBack != null)
            {
                nmBack.Clicked = () =>
                {
                    if (!ChatBlocksInput
                    && sim != null
                    && !sim.NabelInCamp)
                    {
                        nabelBoardOpen = true;
                        nabelRetreatConfirm = true;
                        nabelBoardConfirm = -1;
                    }
                };
            }

            UhShow(nmRoot, false);
        }

        static void NmOutline(Text t, Color c)
        {
            if (t == null)
            {
                return;
            }

            var o = t.GetComponent<Outline>();

            if (o != null)
            {
                o.effectColor = c;
            }
        }

        bool UhMinimapWanted => nmRoot != null && UhFresh(uhMiniStamp) && sim != null && sim.IsNabel && inGame;

        void UpdateUhMinimap()
        {
            // buttons: stack digit, usable art, recharge / running-buff cover + seconds (as the IMGUI window did, RaidDemoApp.RaidBuff.cs)
            for (int i = 0; i < RaidBuffRules.Count; i++)
            {
                int stack = sim.RaidBuffStack(i);
                bool usable = sim.RaidBuffUsableBy(net.LocalPlayerId, i); // 2026-12-07: party leaders only; others get the xui disabled art
                if (nmBuffBtn[i] != null)
                {
                    nmBuffBtn[i].Interactable = usable;
                }

                if (stack != nmBuffStackShown[i] && nmBuffCount[i] != null)
                {
                    nmBuffStackShown[i] = stack;
                    var piece = "interface2/raid/raidcommon/numtimesmall/timesmall.img#" + Mathf.Clamp(stack, 0, 9);
                    nmBuffCount[i].sprite = nmAtlas.Sprite(piece);
                }

                float left = sim.RaidBuffRechargeLeft(i);
                int until = 0, total = 1;

                if (i == RaidBuffRules.Interfere && sim.RaidBuffInterfereActive)
                {
                    until = sim.RaidBuffInterfereUntilTick;
                    total = RaidBuffRules.DurationMs[i] * 60 / 1000;
                }
                else if (i == RaidBuffRules.Invincible && sim.RaidBuffInvincibleActive)
                {
                    until = sim.RaidBuffInvincibleUntilTick;
                    total = RaidBuffRules.DurationMs[i] * 60 / 1000;
                }
                else if (i == RaidBuffRules.AddDamage && (sim.RaidBuffDamageActive || sim.ReliefBuffActive))
                {
                    bool relief = sim.ReliefBuffActive && sim.ReliefBuffUntilTick >= sim.RaidBuffDamageUntilTick;
                    until = relief ? sim.ReliefBuffUntilTick : sim.RaidBuffDamageUntilTick;
                    total = relief ? ReliefDroneRules.BuffTicks : RaidBuffRules.DurationMs[i] * 60 / 1000;
                }

                float cover = 0;
                int secs = -1;
                Color tint = Color.white;

                if (until > 0)
                {
                    int lt = Mathf.Max(0, until - sim.TickIndex);
                    cover = lt / (float)Mathf.Max(1, total);
                    secs = Mathf.CeilToInt(lt / 60f);
                    tint = RbTitle;
                }
                else if (left > 0 && stack < RaidBuffRules.MaxStack[i])
                {
                    cover = left / RaidBuffRules.RechargeSeconds[i];
                    secs = Mathf.CeilToInt(left);
                }

                cover = Mathf.Round(Mathf.Clamp01(cover) * 23) / 23f;

                if (cover != nmBuffCoolShown[i])
                {
                    nmBuffCoolShown[i] = cover;
                    nmBuffCool[i].fillAmount = cover;
                }

                if (secs != nmBuffSecShown[i])
                {
                    nmBuffSecShown[i] = secs;
                    nmBuffSecs[i].Set(secs < 0 ? "" : secs.ToString());
                    nmBuffSecs[i].SetTint(tint);
                }
            }

            if (nmBuffTxt != null && raidBuffHover != nmHoverShown)
            {
                nmHoverShown = raidBuffHover;
                nmBuffTxt.text = raidBuffHover >= 0 && raidBuffHover < RaidBuffRules.Count ? RaidBuffRules.Names[raidBuffHover] : "";
            }

            // gauge = share of the time limit left (project mapping), DreamGauge.ani frames #0..#4 at 200 ms
            float leftS = Mathf.Max(0, sim.TimeLimit - sim.Elapsed), f = sim.TimeLimit > 0 ? Mathf.Clamp01(leftS / sim.TimeLimit) : 0;

            if (nmGauge != null)
            {
                int frame = Mathf.FloorToInt(Time.unscaledTime * 5) % 5;

                if (frame != nmGaugeFrame)
                {
                    nmGaugeFrame = frame;
                    nmGauge.sprite = nmAtlas.Sprite(NmGaugePiece(frame));
                }

                float q = Mathf.Round(f * 150) / 150f;

                if (q != nmFillShown)
                {
                    nmFillShown = q;
                    nmGauge.fillAmount = q;

                    if (nmGaugeEnd != null)
                    {
                        nmGaugeEnd.rectTransform.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(
                            Mathf.Round(150 * q) - 1,
                            1);
                    }
                }
            }

            int pct = Mathf.FloorToInt(f * 100);

            if (pct != nmPctShown && nmPercent != null)
            {
                nmPctShown = pct;
                nmPercent.text = pct + "%";
            }

            int coin = Mathf.Clamp(sim.ReviveCharges, 0, 99);

            if (coin != nmCoinShown && nmCoin != null)
            {
                nmCoinShown = coin;
                nmCoin.text = coin.ToString("00");
            }

            int secsLeft = Mathf.FloorToInt(leftS);

            if (secsLeft != nmTimeShown && nmTime != null)
            {
                nmTimeShown = secsLeft;
                nmTime.text = (secsLeft / 60).ToString("00") + ":" + (secsLeft % 60).ToString("00");
            }

            // 2026-12-07 (user: "이때 방 3*3으로 보여주면 좋겠어"): the prototype's dungeon is the 3 x 3 maze eldirh_2.dgn ([maze info] [size] 3 3,
            //  boss 1 1); the reference video (y5wM 20:50 .. 21:45) shows all nine cells for the whole prototype phase, visited or not, with each
            //  room's party marks and the towers' SET MINIMAP ICON EX icons. Grid g = project room g (y * 3 + x). Other dungeons: the one cell.
            bool full = sim.EldirRoomActive && sim.NabelBossPhase == 2;

            if (full != nmFullShown)
            {
                nmFullShown = full;

                for (int g = 0; g < 9; g++)
                {
                    if (g != 4 && nmGrid[g] != null)
                    {
                        UhShow(nmGrid[g], full);
                    }
                }
            }

            // per cell: one party mark per member in that room (slot numbers 1..4), the blink on the local player's mark
            int me = net != null ? net.LocalPlayerId : -1;
            RectTransform mine = null;
            int mineCell = 4;

            for (int g = 0; g < 9; g++)
            {
                if (g != 4 && !full)
                {
                    continue;
                }

                int room = full ? g : ViewedRoom, shown = 0;

                for (int card = 0; card < 4; card++)
                {
                    int k = PartyCardSlot(card, me); // 2026-12-06 the local party's seats (twelve-seat Nabel room); k = card otherwise
                    PlayerState p = null;

                    for (int i = 0; i < sim.Players.Count; i++)
                    {
                        if (sim.Players[i].Id == k)
                        {
                            p = sim.Players[i];
                            break;
                        }
                    }

                    bool here = p != null && !p.Departed && p.RoomId == room;
                    var img = shown < 4 ? nmGridParty[g * 4 + shown] : null;

                    if (!here || img == null)
                    {
                        continue;
                    }

                    UhShow(img.transform.parent, true);
                    var piece = NmMarkPiece(card);

                    if (img.sprite != nmAtlas.Sprite(piece))
                    {
                        img.sprite = nmAtlas.Sprite(piece);
                    }

                    if (k == me)
                    {
                        mine = (RectTransform)img.transform.parent;
                        mineCell = g;
                    }

                    shown++;
                }

                for (int k = shown; k < 4; k++)
                {
                    if (nmGridParty[g * 4 + k] != null)
                    {
                        UhShow(nmGridParty[g * 4 + k].transform.parent, false);
                    }
                }
            }

            if (nmMe != null && nmGrid[mineCell] != null && nmMe.transform.parent != nmGrid[mineCell])
            {
                nmMe.transform.SetParent(nmGrid[mineCell], false);
            }

            UpdateNmIcons(full);

            if (nmMe != null)
            {
                // MyPosition_01.ani: none 300 ms, #17 300 ms, #17 x1.5 225 ms, #17 alpha 0 15 ms (loop 840 ms)
                float t = (Time.unscaledTime * 1000f) % 840f;
                bool on = mine != null && t >= 300 && t < 825;

                if (nmMe.enabled != on)
                {
                    nmMe.enabled = on;
                }

                if (on)
                {
                    float sc = t < 600 ? 1f : 1.5f;
                    var p = nmAtlas.Piece("interface2/raid/raidcommon/partymarksmall/party_mark_small.kor.img#17");
                    var rt = nmMe.rectTransform;
                    var a = mine.anchoredPosition;
                    rt.anchoredPosition = new Vector2(
                        a.x + (p != null ? p.ox : 0) - (sc - 1) * 5.5f,
                        a.y - (p != null ? p.oy : 0) + (sc - 1) * 5f);
                    rt.localScale = new Vector3(sc, sc, 1);
                }
            }

            if (nmBack != null)
            {
                nmBack.Interactable = !sim.NabelInCamp;
            }
        }

        // ---- 2026-12-07 the prototype's minimap icons (original SET / REMOVE MINIMAP ICON EX; drawn in each cell's draw_icon node, under the marks)
        //  ID 0     Tower_Icon.ani (theprototype_tower/animation): towerattack_manager.act / towerattack_mapchanger.act set it at GRID -1 -1 when the
        //           room's tower comes; tower_attack_destroy.act / tower_end.act remove it -> shown while the tower is Active and not in
        //           State 9 (Tower_Attack_Destroy) / 10 (Tower_End). Minimap.kor.img #11; ALS child Tower_Icon_0.ani = MONOCHROME 255 0 0 flash.
        //  Tower_ID Tower_DestroyWarning_0.ani (des_boom/animation): des_warning.act 000070 sets it in the des_boom's room (the boss room's
        //           des_boom is destroyed first), des_boom.act 000365 removes it at its DESTROY (CHECK TIME 1200) -> shown while the des_boom
        //           object is Active. #12; ALS children _2 (MONOCHROME 0 0 0) and _1 (LINEARDODGE + HSLCOLOURIZE 0 100 100).
        //  ID 10    Tower_Attcked_0.ani (des_boom/animation): des_boom.act 000830 sets it with RESTORE HP -51 % when a tower is in the same map
        //           (the sim's TcRestore at Des_Boom f0) -> from the des_boom's State 1 start in a room with an Active tower; non-loop 680 ms,
        //           its last frame is alpha 0. #11 HSLCOLOURIZE 0 79.57 90.2 with the +-1 px shake; ALS child Tower_Attcked.ani = MONOCHROME red.
        //  towerattack_last_0.act 003150+ REMOVE MINIMAP ICON EX ... CLEAR on the eight outer cells: the sim ends every tower (State 10) and
        //  des_boom there, so nothing is left to draw. Drawing order of different IDs in one cell: NOT FOUND (engine) -> ID ascending.
        //  Frame tables below = the ANIs' [DELAY] / [RGBA] alpha / [IMAGE POS] x / [INTERPOLATION] (Research/anima-phase1-source-20261107/
        //  linked-ani-proto-minimap-20261207/3588321..3588679.json); [IMAGE RATE] 1.01 on the MONOCHROME children.
        sealed class NmIconLayer
        {
            public Image Img;
            public Vector2 Base;
            public int[] Ms, Alpha, Dx;
            public bool[] Lerp;
        }

        sealed class NmCellIcons
        {
            public NmIconLayer[] Tower, Warn, Hit;
        }
        readonly NmCellIcons[] nmIcons = new NmCellIcons[9];
        static Material nmMonoRed, nmMonoBlack, nmHslHit, nmHslGlow;
        static readonly int[] TwMs =
        {
            100,
            400,
            200,
            1000,
            1000
        },
            TwA = { 0, 255, 255, 255, 255 },
            Tw0A = { 0, 127, 102, 0, 0 },
            TwDx = { 0, 0, 0, 0, 0 };
        static readonly bool[] TwL = { true, true, true, false, false };
        static readonly int[] HitMs = { 40, 40, 40, 40, 40, 40, 40, 40, 300, 60 },
            HitA =
        {
            255,
            255,
            255,
            255,
            255,
            255,
            255,
            255,
            255,
            0
        },
            HitOA = { 127, 102, 102, 102, 127, 102, 102, 102, 102, 0 },
            HitDx = { -1, 1, -1, 1, -1, 1, -1, -1, 0, 0 };
        static readonly bool[] HitL = { false, false, false, false, false, false, false, false, true, false };
        static readonly int[] WnMs = { 60, 200, 150, 60, 200, 150, 0 },
            WnA =
        {
            255,
            255,
            255,
            255,
            255,
            255,
            255
        },
            Wn1A = { 0, 204, 255, 0, 204, 255, 0 },
            Wn2A = { 0, 0, 127, 0, 0, 127, 0 },
            WnDx = { 0, 0, 0, 0, 0, 0, 0 };
        static readonly bool[] WnL =
        {
            false,
            false,
            false,
            false,
            false,
            false,
            false
        },
            WnFx = { true, true, true, true, true, true, false };

        Material NmEffect(Vector4 mono, Vector4 hsl, bool additive)
        {
            var shader = Resources.Load<Shader>("Shaders/UiSpriteEffect");

            if (shader == null)
            {
                return null;
            }

            var m = new Material(shader) { name = "UiSpriteEffect" };
            m.SetVector("_Mono", mono);
            m.SetVector("_Hsl", hsl);

            if (additive)
            {
                m.SetFloat("_SrcA", 5);
                m.SetFloat("_DstC", 1);
                m.SetFloat("_SrcAl", 0);
                m.SetFloat("_DstAl", 1);
            }

            return m;
        }

        NmIconLayer NmLayer(
            RectTransform draw,
            string name,
            int frame,
            Material mat,
            float scale,
            int[] ms,
            int[] alpha,
            int[] dx,
            bool[] lerp)
        {
            var img = nmF.Frame(draw, name, NmNav + "minimap.kor.img#" + frame, 0, 0, scale, scale);

            if (mat != null)
            {
                img.material = mat;
            }

            UhShow(img, false);
            return new NmIconLayer { Img = img, Base = img.rectTransform.anchoredPosition, Ms = ms, Alpha = alpha, Dx = dx, Lerp = lerp };
        }

        void BuildNmIcons(int g, RectTransform draw)
        {
            if (nmMonoRed == null)
            {
                nmMonoRed = NmEffect(new Vector4(1, 0, 0, 1), Vector4.zero, false);
                nmMonoBlack = NmEffect(new Vector4(0, 0, 0, 1), Vector4.zero, false);
                nmHslHit = NmEffect(Vector4.zero, new Vector4(0, 79.57f, 90.2f, 1), false);
                nmHslGlow = NmEffect(Vector4.zero, new Vector4(0, 100, 100, 1), true);
            }

            nmIcons[g] = new NmCellIcons
            {
                Tower = new[]
                {
                    NmLayer(draw, "Tower_Icon", 11, null, 1, TwMs, TwA, TwDx, TwL),
                    NmLayer(draw, "Tower_Icon_0", 11, nmMonoRed, 1.01f, TwMs, Tw0A, TwDx, TwL)
                },
                Warn = new[] { NmLayer(draw, "Tower_DestroyWarning_0", 12, null, 1, WnMs, WnA, WnDx, WnL), NmLayer(
                    draw,
                    "Tower_DestroyWarning_2",
                    12,
                    nmMonoBlack,
                    1,
                    WnMs,
                    Wn2A,
                    WnDx,
                    WnFx),
                               NmLayer(draw, "Tower_DestroyWarning_1", 12, nmHslGlow, 1, WnMs, Wn1A, WnDx, WnFx) },
                Hit = new[]
                {
                    NmLayer(draw, "Tower_Attcked_0", 11, nmHslHit, 1, HitMs, HitA, HitDx, HitL),
                    NmLayer(draw, "Tower_Attcked", 11, nmMonoRed, 1.01f, HitMs, HitOA, HitDx, HitL)
                },
            };
        }

        // one ANI layer at ms since its start: non-loop, the last frame held; [INTERPOLATION] 1 = alpha eased to the next frame's over [DELAY]
        static void NmPlay(NmIconLayer[] layers, float ms)
        {
            if (layers == null)
            {
                return;
            }

            for (int l = 0; l < layers.Length; l++)
            {
                var L = layers[l];

                if (L.Img == null)
                {
                    continue;
                }

                if (ms < 0)
                {
                    UhShow(L.Img, false);
                    continue;
                }

                int f = 0;
                float at = 0;

                while (f < L.Ms.Length - 1 && ms >= at + L.Ms[f])
                {
                    at += L.Ms[f];
                    f++;
                }

                float a = L.Alpha[f];

                if (L.Lerp[f] && f < L.Ms.Length - 1 && L.Ms[f] > 0)
                {
                    a = Mathf.Lerp(L.Alpha[f], L.Alpha[f + 1], Mathf.Clamp01((ms - at) / L.Ms[f]));
                }

                bool on = a > 0;
                UhShow(L.Img, on);

                if (!on)
                {
                    continue;
                }

                var c = L.Img.color;
                float na = a / 255f;

                if (c.a != na)
                {
                    c.a = na;
                    L.Img.color = c;
                }

                var pos = L.Base + new Vector2(L.Dx[f], 0);

                if (L.Img.rectTransform.anchoredPosition != pos)
                {
                    L.Img.rectTransform.anchoredPosition = pos;
                }
            }
        }

        void UpdateNmIcons(bool full)
        {
            const float TickMs = 1000f / 60f;

            for (int g = 0; g < 9; g++)
            {
                var cell = nmIcons[g];

                if (cell == null)
                {
                    continue;
                }

                float tower = -1, warn = -1, hit = -1;

                if (full)
                {
                    var list = sim.EldirObjects;
                    bool towerHere = false;

                    for (int i = 0; i < list.Count; i++)
                    {
                        var o = list[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcTower && o.RoomId == g)
                        {
                            towerHere = true;

                            if (o.State >= 0 && o.State != 9 && o.State != 10)
                            {
                                tower = (sim.TickIndex - o.SpawnTick) * TickMs;
                            }
                        }
                    }

                    for (int i = 0; i < list.Count; i++)
                    {
                        var o = list[i];

                        if (!o.Active || o.Kind != NabelObjectiveKind.ProtoTcDesBoom || o.RoomId != g || g == RaidSimulation.BossRoom)
                        {
                            continue;
                        }

                        warn = Mathf.Max(warn, (sim.TickIndex - o.SpawnTick) * TickMs);

                        if (o.State == 1 && towerHere)
                        {
                            hit = Mathf.Max(hit, (sim.TickIndex - o.StateStartTick) * TickMs);
                        }
                    }
                }

                NmPlay(cell.Tower, tower);
                NmPlay(cell.Warn, warn);
                NmPlay(cell.Hit, hit);
            }
        }
        static string[] nmGaugeNames, nmMarkNames;

        static string NmGaugePiece(int f)
        {
            if (nmGaugeNames == null)
            {
                nmGaugeNames = new string[5];

                for (int i = 0; i < 5; i++)
                {
                    nmGaugeNames[i] = NmNav + "dreamgauge.img#" + i;
                }
            }

            return nmGaugeNames[f];
        }

        static string NmMarkPiece(int slot)
        {
            if (nmMarkNames == null)
            {
                nmMarkNames = new string[4];

                for (int i = 0; i < 4; i++)
                {
                    nmMarkNames[i] = "interface2/raid/raidcommon/partymarksmall/party_mark_small.img#" + (i + 1);
                }
            }

            return nmMarkNames[Mathf.Clamp(slot, 0, 3)];
        }
    }
}
