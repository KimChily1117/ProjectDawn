using System;
using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.App;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-11-20 Esc system menu (user: "게임 끄는버튼이나 로그인 화면 돌아가기. 캐릭터 선택창 이런거 만들면좋을거같음. esc로 진입").
    // 2026-12-06 phase 4.9 follow-up 5 (windows): rebuilt in uGUI on the Top layer (above the HUD, the windows and the notices, as the IMGUI
    //  menu was drawn last). Docs/architecture/client-skeleton-20261204.md "4.9 후속 5". Data: Tools/ImportXuiUi.py group "menu"
    //  (Tools/xui_groups_windows.py -> Resources/UiMenu): ui/hud/mainmenuwindowver3.xui + its static icon unit mainmenustaticiconver3.xui
    //  and the raid confirm popup ui/raid/common/confirmwindow.xui, built with XuiBuilder.
    //  - Window: the 800 x 600 POPUPWINDOW centred in the UI space (HAlign LEFT / AnchorType 0 in the data; centring is 판독, as before), its
    //    'dim' (windowcommon #129 nine-patch over 5000 x 5002, Alpha 220) blocks clicks to everything under it.
    //  - Hidden: the category area (category_panel, panel_clip: the 35 game windows of the original menu; none of them exist here), its top
    //    line (menu_iconVer3 #3), btn_edit (편집), main_text (메뉴 설정), the scroll bar and the keyboard guide (keyGuide: no keyboard
    //    navigation here). Kept: TopFocus #23 / bottomTopLine #5 / panel_bottom #6 / Line #4 art and the close button (닫기, #276..279).
    //  - Bottom row (7 static icons, clientonly/mainhudmenu_ver2.co [info_static] up / down / disable frames, <25::MainMenu_n> labels):
    //    게임설정 -> the option window (RaidDemoApp.UiOption.cs) · 보안 / 레이드채널 disabled (no such system) · 캐릭터선택 · 채널선택 (the
    //    channel window, RaidDemoApp.Channels.cs) · 마을로가기 (raid leave) · 게임종료. Each icon is drawn at its frame offset + the button's
    //    state offset (UpImgOffset / DownImgOffset / DisableImgOffset 14,0); the label keeps the xui colour 186,171,120 in every state.
    //  - btn_save slot (panel_bottom 119,62, 75 x 24 NinePatch #0..3; invisible in the data): the logout, labelled <20::selectchannel_new_02>
    //    "서버변경" (the original menu has no logout; the string is the channel scene's way back to the server list).
    //  - In a raid every leaving action asks first in confirmwindow.xui (229 x 140, title <20::common_05> 알림, NinePatch #83 body,
    //    확인 / 닫기 placed by Pivot / ScaleAnchor / Padding: 판독 54,112 / 115,112), then leaves through the existing C_RaidLeave flow and
    //    runs the action in town. Messages are original strings (see SmConfirmText). Enter = 확인, Esc = 닫기.
    public sealed partial class RaidDemoApp
    {
        enum SmAction
        {
            None, CharacterSelect, Logout, Quit, Town
        }
        SmAction smConfirm = SmAction.None;

        // The action reserved while leaving the raid lives in the FlowManager (Reserve / Reserved / ClearReservation).
        SmAction smAfterTown
        {
            get
            {
                if (flow == null)
                {
                    return SmAction.None;
                }

                switch (flow.Reserved)
                {
                    case FlowManager.AfterTown.CharacterSelect:
                        return SmAction.CharacterSelect;
                    case FlowManager.AfterTown.Logout:
                        return SmAction.Logout;
                    case FlowManager.AfterTown.Quit:
                        return SmAction.Quit;
                    default:
                        return SmAction.None;
                }
            }
        }

        void SmReserve(SmAction action)
        {
            var a = action == SmAction.CharacterSelect ? FlowManager.AfterTown.CharacterSelect : action == SmAction.Logout ? FlowManager.AfterTown.Logout
                  : action == SmAction.Quit ? FlowManager.AfterTown.Quit : FlowManager.AfterTown.None;

            if (a == FlowManager.AfterTown.None)
            {
                flow.ClearReservation();
            }
            else
            {
                flow.Reserve(a);
            }
        }
        bool smCharacterSelectPending; // keeps the friend-mode auto entry from re-entering the town at once
                                       // [info_static] up / disable / down frames of Menu_iconVer3_icon.img and their <25::MainMenu_n> labels (ClientOnly.kor.str)
        static readonly int[] smIconUp = { 0, 171, 3, 6, 9, 12, 15 },
            smIconOff =
        {
            2,
            173,
            5,
            8,
            11,
            14,
            17
        },
            smIconDown = { 1, 172, 4, 7, 10, 13, 16 };
        static readonly string[] smLabels = { "게임설정", "보안", "레이드채널", "캐릭터선택", "채널선택", "마을로가기", "게임종료" };
        // the row's UIContainer ids in mainmenustaticiconver3 order (setting / security / raid / character / channel / town / exit)
        static readonly string[] smRowIds = { "10017", "10074", "10028", "10020", "10021", "10022", "10023" };

        // ---- what each entry does where ---------------------------------------------------------------------------------------------------
        bool SmInRaid => flowMode && AtRaid && !flowBusy && net?.Dawn?.Client.Start != null;

        bool SmInTown => flowMode
            && AtTown
            && !flowBusy
            && flowMe != null
            && net?.Dawn != null
            && !TownArrivalActive
            && smAfterTown == SmAction.None;

        bool SmEnabled(int k)
        {
            switch (k)
            {
                case 0:
                    return true;                                                       // 게임설정
                case 3:
                    return SmInTown || SmInRaid;                                       // 캐릭터선택
                case 4:
                    return SmInTown;                                                   // 채널선택 (the channel window)
                case 5:
                    return SmInRaid;                                                   // 마을로가기 = the existing raid leave
                case 6:
                    return smAfterTown == SmAction.None;                               // 게임종료
                default:
                    return false;                                                     // 보안, 레이드채널: no such system here
            }
        }
        bool SmLogoutEnabled => (SmInTown || SmInRaid || flowMode && AtCharacters && !flowBusy) && smAfterTown == SmAction.None;

        void SmRun(int k)
        {
            switch (k)
            {
                case 0:
                    pauseMenu = false;
                    optionWindow = true;
                    break;                  // 2026-12-06: the original option window (RaidDemoApp.UiOption.cs)
                case 3:
                    if (SmInRaid)
                    {
                        smConfirm = SmAction.CharacterSelect;
                    }
                    else
                    {
                        EscCharacterSelect();
                    }

                    break;
                case 4:
                    pauseMenu = false;
                    OpenChannels();
                    break;
                case 5:
                    smConfirm = SmAction.Town;
                    break;
                case 6:
                    if (SmInRaid)
                    {
                        smConfirm = SmAction.Quit;
                    }
                    else
                    {
                        EscQuit();
                    }

                    break;
            }
        }

        void SmLogout()
        {
            if (SmInRaid)
            {
                smConfirm = SmAction.Logout;
            }
            else
            {
                EscLogout();
            }
        }

        void EscCharacterSelect()
        {
            if (!SmInTown)
            {
                return;
            }

            FlowRecord("EscCharacterSelect");
            pauseMenu = false;
            smConfirm = SmAction.None;
            inventoryWindow = skillWindow = infoWindow = channelOpen = townDestinationOpen = false;
            flowWardrobe = false;
            ResetChat();
            flowCharacters.Clear();
            flowPeople.Clear();
            flowMe = null;
            flowEquipped = flowReturned = flowReturnSent = false;
            smCharacterSelectPending = true;
            flowStatus = "캐릭터 목록을 불러오고 있습니다…";
            flow.Fire(
                FlowEvent.MenuCharacterSelect,
                new FlowArgs
                {
                    Ready = () =>
            {
                if (net?.Dawn != null)
                {
                    net.Dawn.SendFlow(new C_CharacterSelect());
                }
            }
                });
        }

        void EscLogout()
        {
            if (flowBusy || AtLoginScreen || AtLoading)
            {
                return;   // already there / on the way
            }

            bool characters = AtCharacters;
            FlowRecord("EscLogout");
            pauseMenu = false;
            smConfirm = SmAction.None;
            smCharacterSelectPending = false;
            inventoryWindow = skillWindow = infoWindow = channelOpen = townDestinationOpen = false;
            flowWardrobe = false;
            ResetChat();
            netManager.Release();
            inGame = false;   // the server's disconnect path: room leave, despawn, match party invalidated
            flowCharacters.Clear();
            flowPeople.Clear();
            flowMe = null;
            flowEquipped = flowReturned = flowReturnSent = false;
            pcScreen = 0;
            pcNamePopup = false;

            pendingLaunchTicket = null;
            flowPassword = flowPasswordConfirm = "";
            flowAppearancePending = false;
            flowCharacter = "";
            pcSelectedSlot = 0;

            flowStatus = flowMemberMode ? "로그아웃했습니다. 다시 로그인하세요." : "로그아웃했습니다. 계정을 입력해 접속하세요.";
            flow.Fire(FlowEvent.Logout);   // from the character list: no loading screen, the music restarts; from the town: via loading
            if (characters)
            {
                FlowMusic("Login");
            }
        }

        void EscQuit()
        {
            FlowRecord("EscQuit stage=" + FlowStageName);
            pauseMenu = false;
            netManager.Release();   // close the connection first: the server runs its disconnect cleanup at once
            QuitWithEvidence(0);
        }

        // raid: leave through the existing flow, then run the chosen action when the town is reached (UpdateSystemMenuAfterTown)
        void SmConfirmAccept()
        {
            var action = smConfirm;
            smConfirm = SmAction.None;

            if (!SmInRaid)
            {
                return;
            }

            FlowRecord("EscRaidLeave then=" + action + " host=" + net.Dawn.Client.IsHost);
            net.Dawn.SendFlow(new C_RaidLeave { Encounter = net.Dawn.Client.Start.Encounter });
            SmReserve(action == SmAction.Town ? SmAction.None : action);
            pauseMenu = false;
        }

        void UpdateSystemMenuAfterTown()
        {
            UpdateEscQa();
            UpdateForestRetreatQa();
            UpdateAccountSettingsQa();

            if (smAfterTown == SmAction.None)
            {
                return;
            }

            if (flowMode && AtTown && !flowBusy && flowMe != null && !TownArrivalActive && !Rewards.IsOpen)
            {   // the rewards window closing is the signal (RewardsWindow)
                var action = smAfterTown;
                flow.ClearReservation();
                FlowRecord("EscAfterTown " + action);

                if (action == SmAction.CharacterSelect)
                {
                    EscCharacterSelect();
                }
                else if (action == SmAction.Logout)
                {
                    EscLogout();
                }
                else if (action == SmAction.Quit)
                {
                    EscQuit();
                }
            }
            else
            {
                flow.PollAfterTownTimeout();   // row 16c: the 20 s limit and its handling live in FlowManager (AfterTownTimeout)
            }
        }

        // Esc: confirm -> channel window -> (caller) windows / menu
        bool SystemMenuEscape()
        {
            if (smConfirm != SmAction.None)
            {
                smConfirm = SmAction.None;
                return true;
            }

            if (channelOpen)
            {
                channelOpen = false;
                return true;
            }   // 2026-12-06 follow-up 5: the uGUI channel window closes on Esc
            return false;
        }

        // confirmwindow.xui message: original strings only (the old self-made host / reward lines are gone)
        static string SmConfirmText(SmAction a)
        {
            switch (a)
            {
                case SmAction.CharacterSelect:
                    return "캐릭터선택창으로 이동하면 공격대에서 탈퇴됩니다.";                      // <20::bidding_system53>
                case SmAction.Quit:
                    return "게임을 종료하면 공격대에서 탈퇴됩니다.\n지금 게임을 종료하시겠습니까?";        // <20::exit_raid1> + <20::exit_text>
                case SmAction.Logout:
                    return "레이드를 포기하겠습니까?";                                                    // <20::raid_vote_10>
                default:
                    return "마을로 돌아가시겠습니까?";                                                                // <4::labyrinth_paradox_give_up>
            }
        }

        // ---- OnGUI entry (RaidDemoApp.cs calls it after the Top layer composite): stamps the frame for the uGUI view ----------------------
        int uiSmStamp = -10;

        void DrawSystemMenu()
        {
            if (!pauseMenu)
            {
                return;
            }

            EnsureUwTick();

            if (Event.current.type == EventType.Repaint)
            {
                uiSmStamp = Time.frameCount;
            }
        }

        // ---- uGUI view -----------------------------------------------------------------------------------------------------------------
        UiAtlas smAtlas;
        UiFactory smF;
        GameObject smRoot;
        RectTransform smWindow, smConfirmRoot;
        XuiView smView;
        readonly UiButton[] smRow = new UiButton[7];
        readonly Vector2[] smRowUpOffset = new Vector2[7], smRowOffOffset = new Vector2[7];
        UiButton smLogoutButton, smOk;
        Text smMessage;
        bool smBuildFailed;
        SmAction smConfirmShown = SmAction.None;
        bool smConfirmVisible;
        const string SmIcon = "interface2/hud/menu_iconver3_icon.img#";

        void UpdateUiSystemMenu()
        {
            bool want = pauseMenu && UhFresh(uiSmStamp);

            if (!want)
            {
                if (smRoot != null && smRoot.activeSelf)
                {
                    smRoot.SetActive(false);
                }

                return;
            }

            if (smRoot == null && (smBuildFailed || !BuildUiSystemMenu()))
            {
                return;
            }

            if (!smRoot.activeSelf)
            {
                smRoot.SetActive(true);
                smRoot.transform.SetAsLastSibling();
                UiWindowAnim.Attach(smWindow.gameObject).Open();
                smConfirmVisible = false;
                smConfirmShown = SmAction.None;
                UhShow(smConfirmRoot, false);
            }

            bool modal = smConfirm != SmAction.None;

            for (int k = 0; k < 7; k++)
            {
                var b = smRow[k];

                if (b == null)
                {
                    continue;
                }

                bool on = !modal && SmEnabled(k);

                if (b.Interactable != on)
                {
                    b.FaceOffset = on ? smRowUpOffset[k] : smRowOffOffset[k];
                    b.Interactable = on;
                }
            }

            if (smLogoutButton != null)
            {
                smLogoutButton.Interactable = !modal && SmLogoutEnabled;
            }

            // confirm popup
            if (modal != smConfirmVisible || modal && smConfirmShown != smConfirm)
            {
                smConfirmVisible = modal;
                smConfirmShown = smConfirm;
                UhShow(smConfirmRoot, modal);

                if (modal)
                {
                    smMessage.text = SmConfirmText(smConfirm);
                    smConfirmRoot.SetAsLastSibling();
                }
            }

            if (modal)
            {
                bool can = SmInRaid;

                if (smOk != null)
                {
                    smOk.Interactable = can;
                }

                if (can && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                {
                    SmConfirmAccept();
                }
            }
        }

        bool BuildUiSystemMenu()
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

            var L = smAtlas != null ? smAtlas.Layout("ui/hud/mainmenuwindowver3.xui") : null;
            var C = smAtlas != null ? smAtlas.Layout("ui/raid/common/confirmwindow.xui") : null;

            if (L == null || C == null)
            {
                smBuildFailed = true;
                Debug.LogError("[UI_LAYER] Esc menu layouts missing (Tools/ImportXuiUi.py menu)");
                return false;
            }

            ui.EnsureEventSystem();
            smF = new UiFactory(ui, smAtlas);
            smRoot = new GameObject("Esc menu (hud/mainmenuwindowver3.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)smRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Top), false);
            UhStretch(rootRect);
            // the 800 x 600 window centred (centre anchors: the canvas is 960 .. 1067+ wide with the aspect)
            smWindow = smF.Node(rootRect, "MainMenuWindowVer3", 0, 0, 800, 600);
            smWindow.anchorMin = smWindow.anchorMax = smWindow.pivot = new Vector2(.5f, .5f);
            smWindow.anchoredPosition = Vector2.zero;
            var skip = new HashSet<string> { "category_panel", "btn_edit", "main_text", "scroll", "keyGuide", "keyFocusEffectLayer", "panel_new",
    "panel_clip", "panel_non_clip", "icon_new" };
            smView = XuiBuilder.Build(smF, L, smWindow, -1, skip);
            var v = smView;
            var nodes = L.Nodes;
            // dim: Alpha 220 (the builder's nine-patch path keeps alpha 1) and the click blocker for everything under the menu
            int dim = L.Find("dim");

            if (dim >= 0 && v.Images[dim] != null)
            {
                var c = v.Images[dim].color;
                c.a = 220f / 255f;
                v.Images[dim].color = c;
                v.Images[dim].raycastTarget = true;
            }

            // panel_bg's top line (#3) belongs to the hidden category area
            int bg = L.Find("panel_bg");

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].parent == bg && nodes[i].cls == "CNUIControlImage" && v.Rects[i] != null)
                {
                    v.Rects[i].gameObject.SetActive(false);
                }
            }

            // close (닫기)
            var close = v.Button("panel_bg/close");

            if (close != null)
            {
                close.Clicked = () => pauseMenu = false;
            }

            // the 7 row buttons
            for (int k = 0; k < 7; k++)
            {
                int c = L.Find(smRowIds[k]);
                int bi = L.Find("icon_btn", c), ti = L.Find("icon_text", c);

                if (bi < 0 || v.Buttons[bi] == null)
                {
                    continue;
                }

                var b = v.Buttons[bi];
                string up = SmIcon + smIconUp[k], down = SmIcon + smIconDown[k], off = SmIcon + smIconOff[k];
                b.Up = b.Over = smAtlas.Sprite(up);
                b.Down = smAtlas.Sprite(down);
                b.Disable = smAtlas.Sprite(off);
                var state = XuiBuilder.Vec(L.Attr(bi, "UpImgOffset")); // 14,0 in every state
                var pu = smAtlas.Piece(up);
                var pd = smAtlas.Piece(down);
                var po = smAtlas.Piece(off);
                smRowUpOffset[k] = state + (pu != null ? new Vector2(pu.ox, pu.oy) : Vector2.zero);
                smRowOffOffset[k] = state + (po != null ? new Vector2(po.ox, po.oy) : Vector2.zero);
                b.DownOffset = pu != null && pd != null
                    ? new Vector2(pd.ox - pu.ox, pd.oy - pu.oy)
                    : Vector2.zero; // the down frame's own offset (its state offset = the up one)
                b.FaceOffset = smRowUpOffset[k];
                b.Refresh();
                int kk = k;
                b.Clicked = () => SmRun(kk);
                smRow[k] = b;

                if (ti >= 0 && v.Texts[ti] != null)
                {
                    v.Texts[ti].text = smLabels[k];
                }
            }

            // btn_save slot = logout ("서버변경")
            int save = L.Find("btn_save");

            if (save >= 0 && v.Buttons[save] != null)
            {
                v.Rects[save].gameObject.SetActive(true);
                smLogoutButton = v.Buttons[save];
                smLogoutButton.Clicked = SmLogout;

                if (smLogoutButton.Label != null)
                {
                    smLogoutButton.Label.text = "서버변경";   // <20::selectchannel_new_02>
                }
            }

            BuildUiSmConfirm(rootRect, C);
            ui.Adopt(smRoot, UiLayer.Top);
            FlowRecord("UiSystemMenuBuilt nodes=" + nodes.Length);
            return true;
        }

        void BuildUiSmConfirm(RectTransform rootRect, XuiLayout C)
        {
            // a full-screen clear blocker (the popup is modal) with the popup centred (HAlign CENTER / VAlign MIDDLE)
            smConfirmRoot = smF.Node(rootRect, "confirm (raid/common/confirmwindow.xui)", 0, 0, 0, 0);
            UhStretch(smConfirmRoot);
            var block = smConfirmRoot.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = UiLayers.GraphicMaterial;
            float w = C.Nodes[0].w, h = C.Nodes[0].h, cw = w + 12, ch = h + 32;
            var win = smF.Node(smConfirmRoot, "ConfirmWindow", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, .5f);
            win.anchoredPosition = Vector2.zero;
            UiChrome(smF, win, cw, ch, C.Attr(0, "TitleString", "알림"), null);
            var x = win.Find("close_button");

            if (x != null)
            {
                x.gameObject.SetActive(false); // the popup has no close cross
            }

            var body = smF.Node(win, "body", 6, 26, w, h);
            var cv = XuiBuilder.Build(smF, C, body, -1, new HashSet<string> { "CONFIRM_EDIT" });
            // message (CNTextStyleEffectControl: not built by XuiBuilder): 219 x 83 in the background, centred both ways, wrapped
            int bgi = C.Find("background"), mi = C.Find("message");

            if (bgi >= 0 && cv.Rects[bgi] != null)
            {
                var color = C.AttrColor(mi, "TextColor", new Color32(214, 197, 146, 255));
                smMessage = smF.Text(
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
                smMessage.alignment = TextAnchor.MiddleCenter;
                smMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            // 확인 / 닫기: x = POPUPWINDOW w x ScaleAnchorX - w x Pivot.x + Padding.x, y = h x ScaleAnchorY - h x Pivot.y + Padding.y (판독)
            int oki = C.Find("OK_BUTTON"), noi = C.Find("okCancel_cancel");

            if (oki >= 0 && cv.Buttons[oki] != null)
            {
                cv.Rects[oki].anchoredPosition = new Vector2(54, -112);
                smOk = cv.Buttons[oki];
                smOk.Clicked = SmConfirmAccept;
            }

            if (noi >= 0 && cv.Buttons[noi] != null)
            {
                cv.Rects[noi].anchoredPosition = new Vector2(115, -112);
                cv.Buttons[noi].Clicked = () => smConfirm = SmAction.None;
            }

            smConfirmRoot.gameObject.SetActive(false);
        }
    }
}
