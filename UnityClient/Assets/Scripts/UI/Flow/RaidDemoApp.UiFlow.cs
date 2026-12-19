using System;
using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using ProjectDawn.View;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // Phase 4.9 follow-up 5 (flow, 2026-12-06): the flow screens' status lines and the raid matching window from the original PC UI
    //  (Tools/xui_groups_flow.py group "flow" -> Resources/UiFlow/uiflow.json + atlas page; provenance Research/ui-layer-20261206/provenance-uiflow.json).
    //  - Login / sign-up / friend login / reconnect / creating (FlowDrawLogin): flowStatus as the original centre notice style
    //    (ui/noticetext/noticetextwindow.xui: white outlined body + yellow sub line 255,221,105), Window layer. Self-made hint sentences are
    //    removed (UfLoginHint); "로그아웃했습니다. ..." keeps its first sentence; the lost-connection sentence becomes the original
    //    <20::server_connection_close_01> first line "서버와의 연결이 끊어졌습니다." with the rest kept as the sub line; failed connections /
    //    logins open the original 알림 box ui/connectfailalert.xui (<20::hc_connectFailAlert_4> / <20::hc_connectFailAlert_10>, 확인 button;
    //    the FAQ hyperlink and its icon are hidden: no homepage). Every other sentence has no original string: text kept, notice style.
    //    Position: the old status line (100 frame px above the frame centre; the original notice spot would overlap the login window
    //    title) -- ESTIMATED. Notice fade 0.25 / 2.5 / 0.6 s (UiTown, engine: NOT FOUND); held while busy / disconnected / file errors.
    //  - Loading (FlowDrawLoading): ui/dungeonloading/dungeonloading.xui (WorldMap/selectdungeon02.img #79, top / bottom bars) stretched
    //    over the width, the notice style body (Town: <20::MOF_ReturnToTown> "잠시 후 마을로 이동합니다."; raid: "매칭 완료 · 전장으로
    //    이동합니다" kept, NOT FOUND; others none) + the progress sentence as the sub line (kept), and the party loading card
    //    Interface2/DungeonLoading/DungeonLoading.img #0 (148 x 36) with its gauge #1 (100 x 9 at 40,21 read off the card picture) above the
    //    bottom bar, one card per own-party member (2026-12-06 user: portrait + nickname like the party): the face box (28 x 28 frame at
    //    6,4) shows the member's avatar head, the name sits above the gauge track; squad = me + the three server bots, town = my card.
    //    Card row place, gap and name style ESTIMATED (engine-placed; dungeonloading.xui has only the banner).
    //  - Matching (MatchingState): contents/2025/artificialgodraid/ui/artificialgodraidmatchingwindow.xui (+ MatchingSlotUser.xui rows) on the
    //    Hud layer: board Matching.img #0, match_txt <20::dpl_2023_string_14> "매칭 중 ···", one row per member (face = the member's own
    //    avatar head drawn by the IMGUI pose path into CNUIFace 16 x 16 after the Hud composite, leader party.img #44 on the first row --
    //    ESTIMATED: the first roster member is shown as leader, name COLOR_COMMON_BASIC_HIGH2), explain_txt = raid name (<20::raid_channel_30>
    //    / <20::raid_channel_27>) + "n / N" (kept status) + the waiting time in the <20::dpl_2023_string_15> "00:00:00" form, during the
    //    countdown <20::dpl_2023_string_17> "잠시 후 게임이 시작됩니다". 매칭 시작 hidden (matching starts from the 공격대 생성 window);
    //    매칭 취소 is available until the party is committed. help_btn hover shows tooltip_detail (the four
    //    <20::artificial_god_raid_matching_*> lines). Place: POPUPWINDOW AnchorType 2, AlignOffset 0,0 -> the engine places it (NOT FOUND);
    //    here under Navigation.img #61 top_frame_matching of the right-aligned 800-wide main board (window at 619,47) -- ESTIMATED. The Bakal
    //    raid uses the same window (its own matching window was not found).
    public sealed partial class RaidDemoApp
    {
        const string UfMatchXui = "contents/2025/artificialgodraid/ui/artificialgodraidmatchingwindow.xui";
        const string UfLoadCard = "interface2/dungeonloading/dungeonloading.img#";
        static readonly Color UfNoticeYellow = new Color32(255, 221, 105, 255);
        static readonly HashSet<string> UfAlertSkip = new HashSet<string> { "hyper image", "Hyper", "Message" };

        UiAtlas ufAtlas;
        UiFactory ufF;
        bool ufFailed;
        RectTransform ufRoot, ufNotice, ufAlertRoot, ufLoadRoot;
        CanvasGroup ufRootGroup, ufNoticeGroup;
        Text ufNoticeBody, ufNoticeSub, ufLoadBody, ufLoadSub;
        Image ufLoadGauge;
        // party loading cards (DungeonLoading.img #0, one per member of the own party; 2026-12-06 user: portrait + nickname like the party)
        const int UfLoadCards = 4;
        readonly RectTransform[] ufLoadCard = new RectTransform[UfLoadCards], ufLoadFace = new RectTransform[UfLoadCards];
        readonly Text[] ufLoadName = new Text[UfLoadCards];
        readonly Image[] ufLoadCardGauge = new Image[UfLoadCards];
        LobbyPlayerInfo[] ufLoadRoster = new LobbyPlayerInfo[0];
        LobbyPlayerInfo[] ufLoadRosterFrom;
        bool ufLoadRosterSquad, ufLoadRosterRaid;
        float ufLoadShownAt;
        bool ufLoadCaptured;
        int ufLoadShots;
        int ufLoginStamp = -10, ufLoadStamp = -10;
        string ufLoginSeen, ufLoadTarget;
        float ufNoticeAt = -100;
        bool ufAlertOpen;
        int ufLoadDone = -2, ufLoadTotal = -2, ufLoadPhase = -1;
        bool UiFlowReady => ufRoot != null;

        // matching window
        RectTransform ufMatchRoot, ufMatchWindow;
        XuiView ufMatch;
        UiWindowAnim ufMatchAnim;
        Text ufMatchExplain;
        readonly RectTransform[] ufMatchSlot = new RectTransform[4], ufMatchFace = new RectTransform[4];
        readonly Text[] ufMatchName = new Text[4];
        readonly string[] ufMatchNameShown = new string[4];
        readonly bool[] ufMatchLeaderShown = new bool[4];
        int ufMatchSecond = -1, ufMatchCount = -1, ufMatchMode = -1, ufIdleFrame = -1;
        int ufMatchContent;
        bool ufWasMatching;
        bool matchingOpen; // the matching window is open (set by the first roster, cleared when the Matching state is left)

        bool EnsureUiFlow()
        {
            if (ufRoot != null)
            {
                return true;
            }

            if (ufFailed)
            {
                return false;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (ufAtlas == null)
            {
                ufAtlas = UiAtlas.Load("UiFlow/uiflow");
            }

            if (ufAtlas == null)
            {
                ufFailed = true;
                Debug.LogWarning("[UI_FLOW] Resources/UiFlow/uiflow missing: run Tools/ImportXuiUi.py flow");
                return false;
            }

            ui.EnsureEventSystem();
            ufF = new UiFactory(ui, ufAtlas);
            ufRoot = ufF.Node(ui.Root(UiLayer.Window), "Flow status (phase 4.9 follow-up 5)", 0, 0, 0, 0);
            UhStretch(ufRoot);
            ufRootGroup = ufRoot.gameObject.AddComponent<CanvasGroup>();
            BuildUfLoading();
            ui.LayerRendered += UfFacesLayerRendered; // 로딩 카드 얼굴 (IMGUI 제거 A단계)
            ufNotice = UfNoticeNode(ufRoot, "login notice (noticetextwindow.xui)", out ufNoticeBody, out ufNoticeSub);
            ufNoticeGroup = ufNotice.gameObject.AddComponent<CanvasGroup>();
            ufNoticeGroup.blocksRaycasts = false;
            UhShow(ufNotice, false);
            BuildUfAlert();
            ui.Adopt(ufRoot.gameObject, UiLayer.Window);
            UhShow(ufRoot, false);
            BuildUfMatching(ui);
            FlowRecord("UiFlowBuilt");
            return true;
        }

        // noticetextwindow.xui: body label 800 wide (lineHeight 24) at -400,-100 of the centre, sub line at 100,30 of it
        RectTransform UfNoticeNode(RectTransform parent, string name, out Text body, out Text sub)
        {
            var layout = ufAtlas.Layout("ui/noticetext/noticetextwindow.xui");
            var n = ufF.Node(parent, name, 0, 0, 800, 200);
            n.anchorMin = n.anchorMax = new Vector2(.5f, .5f);
            n.pivot = new Vector2(.5f, 1);
            n.anchoredPosition = new Vector2(0, 100);
            int label = layout != null ? layout.Find("2") : -1, subAt = layout != null ? layout.Find("sub") : -1;
            int lineHeight = label >= 0 ? Mathf.RoundToInt(layout.AttrFloat(label, "lineHeight", 24)) : 24;
            body = ufF.Text(
                n,
                "body",
                0,
                0,
                800,
                lineHeight,
                16,
                Color.white,
                true,
                1); // body size: engine (NOT FOUND), 16 as the town notice
            sub = ufF.Text(n, "sub", subAt >= 0 ? layout.Nodes[subAt].x : 100, subAt >= 0 ? layout.Nodes[subAt].y : 30, 600, 20, 14,
                subAt >= 0 ? layout.AttrColor(subAt, "TextColor", UfNoticeYellow) : UfNoticeYellow, true, 1);
            body.text = sub.text = "";
            return n;
        }

        void BuildUfAlert()
        {
            var L = ufAtlas.Layout("ui/connectfailalert.xui");

            if (L == null)
            {
                return;
            }

            // modal: a clear full-screen blocker with the box centred (CENTER / MIDDLE, AlignOffset), inside the engine chrome (UiChrome)
            ufAlertRoot = ufF.Node(ufRoot, "connect fail (ui/connectfailalert.xui)", 0, 0, 0, 0);
            UhStretch(ufAlertRoot);
            var block = ufAlertRoot.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ufF.Ui.GraphicMaterial;
            float w = L.Nodes[0].w, h = L.Nodes[0].h, cw = w + 12, ch = h + 32;
            var win = ufF.Node(ufAlertRoot, "ConnectFailAlert", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, .5f);
            var off = XuiBuilder.Vec(L.Attr(0, "AlignOffset"));
            win.anchoredPosition = new Vector2(off.x, -off.y);
            UiChrome(ufF, win, cw, ch, L.Attr(0, "TitleString", "알림"), UfAlertClose);
            var body = ufF.Node(win, "body", 6, 26, w, h);
            var v = XuiBuilder.Build(ufF, L, body, -1, UfAlertSkip);

            for (int i = 0; i < L.Nodes.Length; i++)
            {
                if (v.Texts[i] != null)
                {
                    v.Texts[i].horizontalOverflow = HorizontalWrapMode.Wrap; // lineNum 4: the message wraps in 191 x 50
                }
            }

            var ok = v.Button("close");

            if (ok != null)
            {
                ok.Clicked = UfAlertClose;
            }

            UhShow(ufAlertRoot, false);
        }

        void UfAlertClose()
        {
            ufAlertOpen = false;
            FlowRecord("ConnectFailAlertClosed");
        }

        void BuildUfLoading()
        {
            ufLoadRoot = ufF.Node(ufRoot, "dungeon loading (ui/dungeonloading/dungeonloading.xui)", 0, 0, 0, 0);
            UhStretch(ufLoadRoot);
            // 2026-12-08 로딩 배경을 원본대로 (사용자: "로딩 씬에 배경 이미지도 원본에 맞게 바꾸자"):
            //  [cutscene image] (1600x900, 16:9 면 화면을 꽉 채움), 그 위에 selectdungeon02 #79 띠와 파티 카드.
            //  나벨 입장 = 태초의 경계 field_0 → ArtificialGodRaid_Dungeon.img #0, 바칼 전체 = MachineRevolution.img #0.
            //  근거: Research/loading-background-20261208/REPORT.md. 마을 귀환은 던전 로딩이 아니어서 원본 화면 미확인 → 예전 dungeonselbg #0 유지.
            var black = ufF.Node(ufLoadRoot, "Interface/blackBG.img #0", 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
            black.texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture("UiFlow/LoadingCutscene/blackBG_0");
            black.color = black.texture != null ? Color.white : Color.black;
            black.raycastTarget = false;
            black.material = ufF.Ui.GraphicMaterial;
            UhStretch(black.rectTransform);
            ufLoadMap = ufF.Node(ufLoadRoot, "loading cutscene image", 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
            ufLoadMap.raycastTarget = false;
            ufLoadMap.material = ufF.Ui.GraphicMaterial;
            var mr = ufLoadMap.rectTransform;
            mr.anchorMin = mr.anchorMax = mr.pivot = new Vector2(.5f, .5f);
            mr.anchoredPosition = Vector2.zero;
            ufLoadMapFit = ufLoadMap.gameObject.AddComponent<AspectRatioFitter>();
            ufLoadMapFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            UfLoadCutscene("");

            var L = ufAtlas.Layout("ui/dungeonloading/dungeonloading.xui");
            string banner = L != null ? L.Img(0, "imageIndex") : null;

            if (banner != null)
            {
                var b = ufF.Stretch(ufLoadRoot, "IDC_DUNGEONLOADING_TOPBOTTOM_BANNER", banner, 0, 0, 800, 600);
                UhStretch(b.rectTransform);
            }

            UfNoticeNode(ufLoadRoot, "loading notice (noticetextwindow.xui)", out ufLoadBody, out ufLoadSub);

            // One card per member, side by side above the 28 px bottom bar, centred (row place and 4 px gap ESTIMATED: the engine places the
            //  cards, dungeonloading.xui has only the banner). Card #0 (148 x 36): face box frame 6,4 28 x 28 (inner 24 x 24 at 8,6, read off
            //  the picture) = the member's avatar head (DrawUfLoadingFaces); name above the gauge track at 40,6 in the matching row's name
            //  style (214,197,146, 11 px; ESTIMATED); gauge #1 at 40,21 = that member's loading progress (own: local; others: S_LoadingProgress).
            for (int i = 0; i < UfLoadCards; i++)
            {
                var card = ufF.Node(ufLoadRoot, "DungeonLoading.img #0 [" + i + "]", 0, 0, 148, 36);
                card.anchorMin = card.anchorMax = new Vector2(.5f, 0);
                card.pivot = new Vector2(.5f, 0);
                card.anchoredPosition = new Vector2(0, 36);
                ufF.Frame(card, "base", UfLoadCard + "0", 0, 0);
                ufLoadFace[i] = ufF.Node(card, "face", 8, 6, 24, 24);
                ufLoadName[i] = ufF.Text(card, "name", 40, 6, 104, 11, 11, new Color32(214, 197, 146, 255), false, 0);
                ufLoadCardGauge[i] = ufF.Gauge(card, "gauge", UfLoadCard + "1", 40, 21, 100, 9);
                ufLoadCardGauge[i].fillAmount = 0;
                ufLoadCard[i] = card;
                UhShow(card, false);
            }

            ufLoadGauge = ufLoadCardGauge[0];
            UhShow(ufLoadRoot, false);
        }

        void BuildUfMatching(UiManager ui)
        {
            var L = ufAtlas.Layout(UfMatchXui);

            if (L == null)
            {
                return;
            }

            // the right-aligned 800 x 600 main board (UiMinimap convention); the window under top_frame_matching (ESTIMATED)
            ufMatchRoot = ufF.Node(ui.Root(UiLayer.Hud), "raid matching (artificialgodraidmatchingwindow.xui)", 0, 0, 800, 600);
            ufMatchRoot.anchorMin = ufMatchRoot.anchorMax = ufMatchRoot.pivot = new Vector2(1, 1);
            ufMatchRoot.anchoredPosition = Vector2.zero;
            ufMatchWindow = ufF.Node(ufMatchRoot, "ArtificialGodRaidMatchingWindow", 619, 47, 154, 183);
            ufMatch = XuiBuilder.Build(ufF, L, ufMatchWindow);
            var title = ufMatch.Text("match_txt");

            if (title != null)
            {
                title.text = "매칭 중 ···"; // <20::dpl_2023_string_14>
            }

            ufMatchExplain = ufMatch.Text("explain_txt");

            if (ufMatchExplain != null)
            {
                ufMatchExplain.alignment = TextAnchor.MiddleCenter;
                ufMatchExplain.horizontalOverflow = HorizontalWrapMode.Wrap;
                ufMatchExplain.text = "";
            }

            for (int i = 0; i < 4; i++)
            {
                string row = "user_" + i;
                ufMatchSlot[i] = ufMatch.Rect(row);
                ufMatchFace[i] = ufMatch.Rect(row + "/face_char");
                ufMatchName[i] = ufMatch.Text(row + "/txt_name");

                if (ufMatchName[i] != null)
                {
                    ufMatchName[i].text = "";
                }

                ufMatch.Show(row + "/img_leader", false);

                if (ufMatchSlot[i] != null)
                {
                    ufMatchSlot[i].gameObject.SetActive(false);
                }
            }

            ufMatch.Show("match_start_btn", false);
            var cancel = ufMatch.Button("match_cancel_btn");

            if (cancel != null)
            {
                cancel.Interactable = false;
                cancel.Clicked = CancelWaitingMatch;
            }

            int tip = L.Find("tooltip_detail");

            for (int i = 0; i < L.Nodes.Length && tip >= 0; i++)
            {
                if (ufMatch.Texts[i] != null && L.IsUnder(i, tip))
                {
                    ufMatch.Texts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                }
            }

            ufMatch.Show("tooltip_detail", false);
            var help = ufMatch.Button("help_btn");

            if (help != null)
            {
                help.Hovered = on => ufMatch.Show("tooltip_detail", on);
            }

            ufMatchAnim = UiWindowAnim.Attach(ufMatchWindow.gameObject);
            ufMatchWindow.gameObject.SetActive(false);
            ui.Adopt(ufMatchRoot.gameObject, UiLayer.Hud);
            UhShow(ufMatchRoot, false);
        }

        // Self-made hint sentences (no original string, no information): not shown.
        static bool UfLoginHint(string s) =>
            s.Length == 0 || s == "계정을 입력해 접속하세요." || s == "게임 계정으로 로그인하세요. 처음이라면 회원가입을 선택하세요." || s == "게임 계정으로 로그인하세요." ||
            s == "아이디 3~32자 · 비밀번호 8~128자" || s == "닉네임을 입력하고 모험을 시작하세요." || s == "캐릭터를 선택하거나 새로 만드세요.";
        const string UfLostPrefix = "연결이 끊겼습니다.";

        void UfLoginStatus(string s)
        {
            if (s.StartsWith("접속 실패: ", StringComparison.Ordinal) || s == "로그인에 실패했습니다. 서버 연결과 계정을 확인하세요.")
            {
                ufAlertOpen = true;
                ufNoticeAt = -100;
                FlowRecord("ConnectFailAlert"); // <20::hc_connectFailAlert_10> (the exception text is in the flow record)
                return;
            }

            string body = s, sub = "";

            if (UfLoginHint(s))
            {
                body = "";
            }
            else if (s.StartsWith("로그아웃했습니다.", StringComparison.Ordinal))
            {
                body = "로그아웃했습니다.";
            }
            else if (s.StartsWith(UfLostPrefix, StringComparison.Ordinal))
            {
                body = "서버와의 연결이 끊어졌습니다.";
                sub = s.Substring(UfLostPrefix.Length).Trim();
            } // <20::server_connection_close_01> line 1
            if (body.Length == 0)
            {
                ufNoticeAt = -100;
                return;
            }

            ufNoticeBody.text = body;
            ufNoticeSub.text = sub;
            ufNoticeAt = Time.unscaledTime;
        }

        // Per frame (Update, through UpdateMatchingPresentation): the OnGUI stamps say which screen drew this frame.
        void SyncUiFlow()
        {
            bool matching = AtMatching;

            if (ufWasMatching && !matching)
            {
                matchingOpen = false;
            }

            ufWasMatching = matching;

            if (!flowMode)
            {
                if (ufRoot != null)
                {
                    UhShow(ufRoot, false);
                }

                if (ufMatchRoot != null)
                {
                    UhShow(ufMatchRoot, false);
                }

                return;
            }

            if (!EnsureUiFlow())
            {
                return;
            }

            bool login = UhFresh(ufLoginStamp),
                loading = UhFresh(ufLoadStamp)
                && (AtLoading || FlowSeamlessCards && FlowIs(ProjectDawn.App.FlowStateId.RaidLoading)); // 2026-12-06 no-loading entry: the cards after a black hold that ran out
            float now = Time.unscaledTime;

            // ---- login notice / connect-fail box ----
            if (login)
            {
                string s = flowStatus ?? "";

                if (s != ufLoginSeen)
                {
                    ufLoginSeen = s;
                    UfLoginStatus(s);
                }

                bool hold = flowBusy || AtDisconnected || flowMemberError != null || flowFriendError != null;

                if (hold && ufNoticeAt > -50 && now - ufNoticeAt > UtIn)
                {
                    ufNoticeAt = now - UtIn;
                }

                float y = 100f / Mathf.Max(
                    .0001f,
                    UiFramePerUnit()); // the old status line: 100 frame px above the frame centre (ESTIMATED)
                if (Mathf.Abs(ufNotice.anchoredPosition.y - y) > .01f)
                {
                    ufNotice.anchoredPosition = new Vector2(0, y);
                }
            }

            float na = login && !ufAlertOpen ? UtEnvelope(now - ufNoticeAt, UtHold) : 0;

            if (ufNoticeGroup.alpha != na)
            {
                ufNoticeGroup.alpha = na;
            }

            UhShow(ufNotice, na > 0);

            if (ufAlertRoot != null)
            {
                UhShow(ufAlertRoot, login && ufAlertOpen);
            }

            // ---- loading ----
            UhShow(ufLoadRoot, loading);

            if (loading)
            {
                UpdateUfLoading();
            }

            float alpha = 1 - Mathf.Clamp01(flowFade);

            if (ufRootGroup.alpha != alpha)
            {
                ufRootGroup.alpha = alpha;
            }

            UhShow(ufRoot, loading || na > 0 || login && ufAlertOpen);
            // ---- matching window ----
            SyncUfMatching(matching && matchingOpen);
        }

        RawImage ufLoadMap;
        AspectRatioFitter ufLoadMapFit;

        // 목적지별 로딩 그림 (원본 .dgn [cutscene image]). 레이드 = 마을에서 고른 콘텐츠(FlowTownContentId).
        void UfLoadCutscene(string target)
        {
            if (ufLoadMap == null)
            {
                return;
            }

            string path = target == "RaidLoading"
                ? FlowTownContentId == ProjectDawn.Combat.RaidCatalog.Training
                    ? "UiFlow/LoadingCutscene/PVP_town_0" // 수련의 방 .dgn [cutscene image] Map/CutScene/PVP_town.img 0
                    : FlowTownContentId == ProjectDawn.Combat.RaidCatalog.Ergon
                    ? "UiFlow/LoadingCutscene/ForestOfAwakening_5" // 2026-12-11 Hermitage_Extreme_1.dgn [cutscene image] Map/CutScene/ForestOfAwakening.img 5
                    : FlowTownContentId == ProjectDawn.Combat.RaidCatalog.Nabel
                    ? "UiFlow/LoadingCutscene/ArtificialGodRaid_Dungeon_0"
                    : "UiFlow/LoadingCutscene/MachineRevolution_0"
                : "DawnOriginal/FlowDependencies/0069ee2f4599bd7458e9ce8d29a8111b";
            var tex = DnfRaidDemo.RaidDemoApp.LoadContentTexture(path);
            ufLoadMap.texture = tex;
            ufLoadMap.enabled = tex != null;

            if (tex != null)
            {
                ufLoadMapFit.aspectRatio = tex.width / (float)tex.height;
            }
        }

        void UpdateUfLoading()
        {
            string target = flowTarget ?? "";

            if (target != ufLoadTarget)
            {
                ufLoadTarget = target;
                UfLoadCutscene(target);
                ufLoadShownAt = Time.realtimeSinceStartup;
                ufLoadCaptured = false;
                ufLoadShots = 0;
                ufLoadBody.text = target == "RaidLoading"
                    ? "매칭 완료 · 전장으로 이동합니다" /* kept, NOT FOUND */ : target == "Town" ? "잠시 후 마을로 이동합니다." /* <20::MOF_ReturnToTown> */ : "";
            }

            bool atlas = atlasPreloadShown && AtlasPreloadTotal > 0;
            int done = atlas ? AtlasPreloadDone : -1, total = atlas ? AtlasPreloadTotal : -1, phase = atlas ? 0 : flowProgress < 1 ? 1 : 2;

            if (phase != ufLoadPhase || done != ufLoadDone || total != ufLoadTotal)
            {
                ufLoadPhase = phase;
                ufLoadDone = done;
                ufLoadTotal = total;
                ufLoadSub.text = phase == 0
                    ? "" /* 2026-12-06: the self-made "전투 리소스를 준비하고 있습니다  n / m" line is removed (the card gauges show the progress) */ : phase == 1
                        ? "목적지를 불러오는 중입니다…"
                        : "입장을 준비하고 있습니다…";
            }

            float fill = atlas ? done / (float)Mathf.Max(1, total) : Mathf.Clamp01(flowProgress);
            UfLoadRosterSync();

            // --flow-auto evidence: one capture of the party loading cards per raid entry (Captures/raid-loading.png)
            if (flowAuto && !ufLoadCaptured && ufLoadRosterRaid && Time.realtimeSinceStartup - ufLoadShownAt > .4f)
            {
                ufLoadCaptured = true;
                Capture("raid-loading.png");
            }

            // 2026-12-06 loading progress evidence: three more frames while the party loads (each member's card gauge at that moment)
            if (flowAuto
                && ufLoadRosterRaid
                && ufLoadShots < UfLoadShotAt.Length
                && Time.realtimeSinceStartup - ufLoadShownAt > UfLoadShotAt[ufLoadShots])
            {
                Capture("raid-loading-" + (++ufLoadShots) + ".png");
            }

            if (Mathf.Abs(ufLoadGauge.fillAmount - fill) > .001f)
            {
                ufLoadGauge.fillAmount = fill;
            }

            UfLoadReport(fill);

            // the other members' cards: their reported percent (squad bots are ready at once); the own card is the line above
            for (int i = 0; i < UfLoadCards && i < ufLoadRoster.Length; i++)
            {
                var g = ufLoadCardGauge[i];

                if (g == ufLoadGauge)
                {
                    continue;
                }

                int pct;
                float other = ufLoadRosterSquad ? 1f : ufLoadPeerPct.TryGetValue(ufLoadRoster[i].Name ?? "", out pct) ? pct / 100f : 0f;

                if (Mathf.Abs(g.fillAmount - other) > .001f)
                {
                    g.fillAmount = other;
                }
            }
        }

        // 2026-12-06 user: "로딩창에서 다른파티원들 로딩 퍼센테이지도 확인가능해야함". Each client reports its own raid loading in 5 % steps
        //  through C_SceneReady.loadingPercent (1..99 = report only; the ready itself counts as 100 on the server) and the server relays
        //  S_LoadingProgress to the same party's members (RoomTransferService.RelayLoadingProgress). The cards show it on their original
        //  gauge (DungeonLoading.img #1) only: the card has no text slot, so no percent number is drawn.
        static readonly float[] UfLoadShotAt = { 1f, 2.5f, 4.5f };
        S_SceneMove ufLoadMove;
        int ufLoadSentPct = -1;
        readonly Dictionary<string, int> ufLoadPeerPct = new Dictionary<string, int>();

        void UfLoadMoveArrived(S_SceneMove move)
        {
            if (ufLoadMove != null && ufLoadMove.TransferId == move.TransferId && ufLoadMove.TargetRoomId == move.TargetRoomId)
            {
                return;
            }

            ufLoadMove = move;
            ufLoadSentPct = -1;
            ufLoadPeerPct.Clear();
        } // a held move (matching countdown) arrives again
        void UfLoadProgressPacket(S_LoadingProgress p)
        {
            int had;
            string key = p.Name ?? "";

            if (!ufLoadPeerPct.TryGetValue(key, out had) || p.Percent > had)
            {
                ufLoadPeerPct[key] = Mathf.Clamp(p.Percent, 0, 100);
            }
        }

        void UfLoadReport(float fill)
        {
            if (!ufLoadRosterRaid || ufLoadRosterSquad || ufLoadMove == null || net == null || net.Dawn == null)
            {
                return;
            }

            int step = Mathf.Clamp(Mathf.FloorToInt(fill * 100f + .001f), 0, 100) / 5 * 5;

            if (step <= ufLoadSentPct || step <= 0 || step >= 100)
            {
                return;
            }

            ufLoadSentPct = step;
            net.Dawn.SendFlow(new C_SceneReady
            {
                TargetRoomId = ufLoadMove.TargetRoomId,
                TransferId = ufLoadMove.TransferId,
                TargetRoomType = ufLoadMove.TargetRoomType,
                SceneType = ufLoadMove.SceneType,
                LoadingPercent = step
            });
        }

        // The cards' roster: into a raid = the own party from the matching roster (S_EnterParty: up to 4, the 12-player raid shows only
        //  the own party), squad = me + the three server bots (SquadBots.Composition / BotName, the names the server gives them);
        //  any other loading (town) = my own card. Rebuilt only when its source changes.
        void UfLoadRosterSync()
        {
            bool raid = ufLoadTarget == "RaidLoading", squad = raid && squadRaid;
            var from = raid ? matchingMembers : null;
            bool stale = !raid && flowMe != null && (ufLoadRoster.Length == 0 || ufLoadRoster[0].Name != flowMe.Name); // other character
            if (from == ufLoadRosterFrom && squad == ufLoadRosterSquad && raid == ufLoadRosterRaid && !stale)
            {
                return;
            }

            ufLoadRosterFrom = from;
            ufLoadRosterSquad = squad;
            ufLoadRosterRaid = raid;
            var mine = flowMe != null ? new LobbyPlayerInfo { Name = flowMe.Name, Appearance = flowMe.Appearance, Job = flowMe.Job } : null;

            if (squad && mine != null)
            {
                var bots = SquadBots.Composition((CharacterJob)mine.Job);
                ufLoadRoster = new LobbyPlayerInfo[1 + bots.Length];
                ufLoadRoster[0] = mine;

                for (int b = 0; b < bots.Length; b++)
                {
                    ufLoadRoster[1 + b] = new LobbyPlayerInfo { Name = SquadBots.BotName(bots[b]), Appearance = "", Job = (int)bots[b] };
                }
            }
            else if (raid && from != null && from.Length > 0)
            {
                ufLoadRoster = from;
            }
            else
            {
                ufLoadRoster = mine != null ? new[] { mine } : new LobbyPlayerInfo[0];
            }

            int n = Mathf.Min(UfLoadCards, ufLoadRoster.Length), own = 0;
            float x0 = -(n * 148 + (n - 1) * 4) / 2f + 74;

            for (int i = 0; i < UfLoadCards; i++)
            {
                bool on = i < n;
                UhShow(ufLoadCard[i], on);
                ufLoadCardGauge[i].fillAmount = 0;

                if (!on)
                {
                    continue;
                }

                ufLoadCard[i].anchoredPosition = new Vector2(x0 + i * 152, 36);
                ufLoadName[i].text = ufLoadRoster[i].Name ?? "";

                if (flowMe != null && ufLoadRoster[i].Name == flowMe.Name)
                {
                    own = i;
                }
            }

            ufLoadGauge = ufLoadCardGauge[own];
        }

        // 로딩 카드의 얼굴 (IMGUI 제거 A단계, 2026-12-08): 예전에는 OnGUI(FlowDrawLoading)에서 Window 레이어를 먼저 합성하고 그 위에
        //  IMGUI로 머리를 그렸다. 이제는 Window 레이어 텍스처가 그려진 직후(UiManager.LayerRendered, LateUpdate) 같은 텍스처 위에
        //  ActorPass(GameObject)로 그린다. 머리 상자 밖으로 나가는 몸은 ActorPass.ScissorRect로 자른다(예전 GUI.BeginGroup 대신).
        //  머리 공식은 매칭 창 줄(DrawUfMatchingFaces)과 같다(DrawUfHeadPose).
        GameObject ufFacePassRoot;
        ActorPass ufFacePass;

        void UfFacesLayerRendered(UiLayer layer, RenderTexture target)
        {
            if (layer != UiLayer.Window || target == null || ufLoadRoot == null || !ufLoadRoot.gameObject.activeInHierarchy)
            {
                return;
            }

            if (ufFacePass == null)
            {
                if (ufFacePassRoot != null)
                {
                    return; // 셰이더가 없어서 만들지 못했음
                }

                ufFacePassRoot = new GameObject("Loading card faces (IMGUI 제거 A)");
                ufFacePassRoot.transform.SetParent(transform, false);
                ufFacePass = ActorPass.Create(
                    ufFacePassRoot.transform,
                    ProjectDawn.App.AssetManager.LoadWorldShader("WorldAlpha"),
                    ProjectDawn.App.AssetManager.LoadCharacterPrefab,
                    "Loading face pass",
                    "FACE_BATCH");

                if (ufFacePass == null)
                {
                    return;
                }
            }

            var savedMatrix = GUI.matrix;
            var savedColor = GUI.color;

            try
            {
                for (int i = 0; i < UfLoadCards && i < ufLoadRoster.Length; i++)
                {
                    if (ufLoadFace[i] == null || !ufLoadCard[i].gameObject.activeSelf)
                    {
                        continue;
                    }

                    var r = UiLayers.ScreenRect(ufLoadFace[i]);

                    if (r.width <= 1)
                    {
                        continue;
                    }

                    var m = ufLoadRoster[i];
                    var job = (CharacterJob)m.Job;
                    ufFacePass.UseScissor = true;
                    ufFacePass.ScissorRect = new Rect(r.x, target.height - r.yMax, r.width, r.height);
                    GUI.matrix = Matrix4x4.Translate(new Vector3(r.x, r.y, 0));
                    GUI.color = Color.white;
                    WorldDraw.BeginOffGui(ufFacePass);

                    try
                    {
                        using (ActorPass.Character(9100 + i, JobKey(job), false))
                        {
                            DrawUfHeadPose(job, UfHeadLook(m), r.width, Color.white);
                        }
                    }
                    finally
                    {
                        WorldDraw.End(target);
                    }
                }
            }
            finally
            {
                ufFacePass.UseScissor = false;
                GUI.matrix = savedMatrix;
                GUI.color = savedColor;
            }
        }

        void SyncUfMatching(bool open)
        {
            if (ufMatchRoot == null)
            {
                return;
            }

            if (flowTrainingPending)
            {
                open = false; // 2026-12-08 수련의 방: entered straight from the confirm window, no matching window
            }

            if (!open)
            {
                if (ufMatchRoot.gameObject.activeSelf)
                {
                    UhShow(ufMatchRoot, false);
                    ufMatchWindow.gameObject.SetActive(false);
                }

                return;
            }

            if (!ufMatchRoot.gameObject.activeSelf)
            {
                UhShow(ufMatchRoot, true);
                ufMatchAnim.Open();
                ufMatchSecond = ufMatchCount = ufMatchMode = -1;

                if (flowMatchAt > 0)
                {
                    Debug.Log("[MATCHING] windowShownMs=" + ((Time.realtimeSinceStartup - flowMatchAt) * 1000f).ToString(
                        "F0",
                        System.Globalization.CultureInfo.InvariantCulture) + " firstFrameMs=" + (Time.unscaledDeltaTime * 1000f).ToString(
                            "F0",
                            System.Globalization.CultureInfo.InvariantCulture) + " content=" + FlowTownContentId);
                    flowMatchAt = -1;
                }
            }

            int members = matchingMembers.Length;

            for (int i = 0; i < 4; i++)
            {
                bool on = i < members;

                if (ufMatchSlot[i] != null && ufMatchSlot[i].gameObject.activeSelf != on)
                {
                    ufMatchSlot[i].gameObject.SetActive(on);
                }

                if (!on)
                {
                    continue;
                }

                string name = matchingMembers[i].Name ?? "";

                if (ufMatchName[i] != null && name != ufMatchNameShown[i])
                {
                    ufMatchNameShown[i] = name;
                    ufMatchName[i].text = name;
                }

                bool leader = i == 0;

                if (ufMatchLeaderShown[i] != leader)
                {
                    ufMatchLeaderShown[i] = leader;
                    ufMatch.Show("user_" + i + "/img_leader", leader);
                }
            }

            int second = Mathf.Max(0, (int)(Time.realtimeSinceStartup - matchingOpenedAt));
            int mode = matchingCountdownAt >= 0 ? 2 : matchingServerAccepted ? 1 : 0;
            int content = FlowTownContentId;
            var cancel = ufMatch.Button("match_cancel_btn");
            if (cancel != null) cancel.Interactable = CanCancelMatch;

            if (second != ufMatchSecond || members != ufMatchCount || mode != ufMatchMode || content != ufMatchContent)
            {
                ufMatchSecond = second;
                ufMatchCount = members;
                ufMatchMode = mode;
                ufMatchContent = content;
                string raid = content == ProjectDawn.Combat.RaidCatalog.Nabel ? "만들어진 신 나벨"
                    : content == ProjectDawn.Combat.RaidCatalog.Bakal ? "기계 혁명 : 바칼 레이드"
                    : ProjectDawn.Combat.RaidCatalog.Name(content);
                string count = mode >= 1 ? members + " / " + flowPartySize : "";
                string last = mode == 2 ? "잠시 후 게임이 시작됩니다" /* <20::dpl_2023_string_17> */
                    : (second / 3600).ToString("00") + ":" + (second / 60 % 60).ToString("00") + ":" + (second % 60).ToString("00"); // <20::dpl_2023_string_15> form
                if (ufMatchExplain != null)
                {
                    ufMatchExplain.text = raid + "\n" + count + "\n" + last;
                }
            }
        }

        // MatchingState.OnGUI, after the town (whose DrawSkillHud composited the Hud layer): the row faces over the window, then the
        //  original countdown ANIs.
        internal void FlowDrawMatching()
        {
            if (ufMatchRoot != null && ufMatchRoot.gameObject.activeSelf && ufMatchWindow.gameObject.activeSelf && UhRepaint)
            {
                DrawUfMatchingFaces();
            }

            DrawMatchingCountdown();
        }

        // CNUIFace: the member's own avatar head clipped to the 16 x 16 face box (the party card portrait formula, DrawUhPartyFacesImgui)
        void DrawUfMatchingFaces()
        {
            var saved = GUI.matrix;
            GUI.matrix = LetterboxMatrix();

            for (int i = 0; i < matchingMembers.Length && i < 4; i++)
            {
                if (ufMatchFace[i] == null)
                {
                    continue;
                }

                var m = matchingMembers[i];
                var r = UiFrameRect(ufMatchFace[i]);

                if (r.width <= 1)
                {
                    continue;
                }

                float join = Mathf.Clamp01((Time.realtimeSinceStartup - matchingJoinAt[i]) / .3f);
                DrawUfHead(m, r, new Color(1, 1, 1, join));
            }

            GUI.matrix = saved;
        }

        // One member's avatar head clipped to a face box (frame rect r, GUI matrix already the letterbox one). An empty look = the
        //  town person's look, else the default (server bots have no look: their job's own default when it is an imported job).
        void DrawUfHead(LobbyPlayerInfo m, Rect r, Color tint)
        {
            WorldDraw.BeginGroup(r);
            DrawUfHeadPose((CharacterJob)m.Job, UfHeadLook(m), r.width, tint);
            WorldDraw.EndGroup();
        }

        string UfHeadLook(LobbyPlayerInfo m)
        {
            string look = m.Appearance;
            var job = (CharacterJob)m.Job;

            if (string.IsNullOrEmpty(look))
            {
                look = IsImportedJob(job) ? null : bk.defaultLook;

                foreach (var p in flowPeople.Values)
                {
                    if (p.Name == m.Name && !string.IsNullOrEmpty(p.Appearance))
                    {
                        look = p.Appearance;
                        break;
                    }
                }
            }

            return look;
        }

        // 머리 상자(왼쪽 위 = 지금 GUI.matrix의 원점, 폭 width)에 맞춰 캐릭터를 그린다. 상자 밖으로 나가는 몸은 부르는 쪽이 잘라야 한다
        //  (IMGUI: GUI.BeginGroup, OnGUI 밖: ActorPass.ScissorRect). IMGUI 제거 A단계에서 DrawUfHead에서 떼어 냄.
        void DrawUfHeadPose(CharacterJob job, string look, float width, Color tint)
        {
            float k = width / 43f; // the old roster's 43 x 48 box at 1.6 scale

            if (IsImportedJob(job))
            {
                DrawImportedPose(
                    job,
                    "idle",
                    0,
                    new Vector2(
                        22 * k,
                        (job == CharacterJob.FemaleElementalist ? 130 : job == CharacterJob.FemaleNenMaster ? 170 : 195) * k),
                    1.6f * k,
                    1,
                    tint,
                    look: look);
            }
            else
            {
                if (ufIdleFrame < 0)
                {
                    var clips = art["player"].clips;

                    for (int c = 0; c < clips.Length; c++)
                    {
                        if (clips[c].name == "idle")
                        {
                            ufIdleFrame = clips[c].frames[0];
                            break;
                        }
                    }
                }

                DrawAvatar(
                    look,
                    Mathf.Max(0, ufIdleFrame),
                    new Vector2(25 * k, (job == CharacterJob.Muse ? 142 : 185) * k),
                    1.6f * k,
                    1,
                    tint,
                    false,
                    true);
            }
        }
    }
}
