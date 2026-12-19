using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class ChannelPlayer
        {
            public int objectId;
            public string name;
        }

        [Serializable]
        class ChannelRoom
        {
            public int roomId, playerCount;
            public string roomType;
            public ChannelPlayer[] players;
        }

        [Serializable]
        class ChannelRooms
        {
            public ChannelRoom[] rooms;
        }
        ChannelRoom[] flowChannels = Array.Empty<ChannelRoom>();
        bool channelOpen, channelLoading, channelMoving, channelSucceeded;
        int channelCurrent;
        string channelStatus = "채널 목록을 확인합니다.";

        void OpenChannels()
        {
            channelOpen = true;
            StartCoroutine(RefreshChannels());
        }

        IEnumerator RefreshChannels()
        {
            if (channelLoading)
            {
                yield break;
            }

            channelLoading = true;
            channelStatus = "채널 목록을 불러오는 중…";
            net.Dawn.SendFlow(new C_ChannelList());
            float until = Time.realtimeSinceStartup + 5;

            while (channelLoading && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            if (channelLoading)
            {
                channelStatus = "채널 목록 응답이 지연되고 있습니다.";
                channelLoading = false;
            }
        }

        void ChannelListResult(S_ChannelList result)
        {
            channelCurrent = result.CurrentRoomId;
            flowChannels = result.Rooms.OrderBy(r => r.RoomId)
                .Select(r => new ChannelRoom { roomId = r.RoomId, playerCount = r.PlayerCount, roomType = "Town" })
                .ToArray();
            channelLoading = false;
            channelStatus = "채널을 선택하면 현재 위치를 유지하며 이동합니다.";
            FlowRecord("ChannelList " + string.Join(",", flowChannels.Select(r => r.roomId + ":" + r.playerCount)));
        }

        void MoveChannel(int room)
        {
            if (channelMoving || flowBusy || !AtTown || flowMe == null)
            {
                return;
            }

            StartCoroutine(ChannelTransfer(room));
        }

        IEnumerator ChannelTransfer(int room)
        {
            channelMoving = true;
            channelSucceeded = false;
            flowBusy = true;
            channelStatus = "채널 이동 중…";
            inventoryWindow = skillWindow = false;
            float t = 0;

            while (t < .2f)
            {
                t += Time.unscaledDeltaTime;
                flowFade = Mathf.Clamp01(t / .2f);
                yield return null;
            }

            net.Dawn.SendFlow(new C_ChannelMove { TargetRoomId = room });
            FlowRecord("ChannelMoveRequested " + room);
            float start = Time.realtimeSinceStartup;

            while (channelMoving && Time.realtimeSinceStartup - start < 5)
            {
                yield return null;
            }

            if (channelMoving)
            {
                channelMoving = false;
                channelStatus = "채널 이동 응답이 지연되고 있습니다. 목록을 다시 확인하세요.";
            }

            t = 0;

            while (t < .2f)
            {
                t += Time.unscaledDeltaTime;
                flowFade = 1 - Mathf.Clamp01(t / .2f);
                yield return null;
            }

            flowBusy = false;

            if (channelSucceeded)
            {
                StartCoroutine(RefreshChannels());
            }
        }

        void ChannelResult(S_ChannelMove result)
        {
            channelMoving = false;
            channelSucceeded = result.Success;
            channelCurrent = result.CurrentRoomId;

            if (result.Success)
            {
                flowPeople.Clear();
                flowMe = null;
                channelOpen = false;
                flowStatus = "채널 " + result.CurrentRoomId + "로 이동했습니다.";
            }
            else
            {
                channelStatus = result.Reason == "ChannelFull"
                    ? "채널이 가득 찼습니다."
                    : result.Reason == "AlreadyInChannel" ? "현재 접속 중인 채널입니다." : "채널을 이동할 수 없습니다: " + result.Reason;
            }

            FlowRecord("ChannelMoveResult " + result.Success + " " + result.CurrentRoomId + " " + result.Reason);
        }

        // ---- 2026-12-06 phase 4.9 follow-up 5 (windows): the window is a uGUI view at the original layout --------------------------------
        //  ui/channel/ingameselectchannelwindow.xui (the in-game "채널변경" popup, <20::hc_InGameSelectChannelWindow_4>; selectchannelver3.xui is
        //  the full-screen channel scene of the login flow, with 캐릭터변경 / 서버변경 / 게임종료). Data: Tools/ImportXuiUi.py group "chan"
        //  (Tools/xui_groups_windows.py -> Resources/UiChan). Docs/architecture/client-skeleton-20261204.md "4.9 후속 5".
        //  - 일반채널 row (bg03): region03 = the current area (<14::The_Primeval_Boundary> 태초의 경계 / <14::name_Bakal_Raid_GeonHwa_Mun>
        //    건화문; blank in the Seria room: its area string is not found), ch03 = the town rooms of C_ChannelList (number only; full rooms
        //    (50) faded and not selectable; up to ScrollLimit 10 rows, wheel scrolls; opening it asks for the list again), btn03 채널변경 ->
        //    MoveChannel (the existing C_ChannelMove path) when another room is chosen.
        //  - 통합채널 rows (bg02: region01 / ch01 / btn01, region02 / ch02 / btn02): no such channels here -> combos faded, buttons disabled.
        //  - CNComboBoxEx art is engine-drawn: the window's own NinePatch #83 board (bg01's areas) + windowcommon #59 arrow (#62 disabled),
        //    text 230,230,230 and selected / hovered list item 255,227,101, as the option window (판독). Window centred (engine-placed, 판독).
        //  - Removed: the self-made title / status lines / 새로고침 / 이동 buttons (channelStatus is kept for the flow log only).
        //    Esc closes the window (SystemMenuEscape).
        void DrawChannels()
        {
            if (!channelOpen)
            {
                return;
            }

            EnsureUwTick();

            if (Event.current.type == EventType.Repaint)
            {
                uiChanStamp = Time.frameCount;
            }
        }

        int uiChanStamp = -10;
        UiAtlas chAtlas;
        UiFactory chF;
        GameObject chRoot;
        RectTransform chWindow, chList;
        XuiView chView;
        XuiLayout chLayout;
        Text chRegionText, chChannelText;
        UiButton chMove;
        Image chListBoard;
        readonly List<Text> chItems = new List<Text>();
        ChannelRoom[] chListShown;
        int chSelected = -1, chScroll, chScrollShown = -1, chSelectedShown = int.MinValue, chCurrentShown = int.MinValue;
        bool chBuildFailed;
        const int ChRows = 10;
        const float ChRowH = 18;
        const string ChWc = "interface/windowcommon.img#";
        static readonly Color ChText = new Color32(230, 230, 230, 255),
            ChHover = new Color32(255, 227, 101, 255),
            ChFull = new Color(
            230 / 255f,
            230 / 255f,
            230 / 255f,
            .45f);

        void UpdateUiChannel()
        {
            bool want = channelOpen && UhFresh(uiChanStamp);

            if (!want)
            {
                if (chRoot != null && chRoot.activeSelf)
                {
                    chRoot.SetActive(false);
                    chList.gameObject.SetActive(false);
                }

                return;
            }

            if (chRoot == null && (chBuildFailed || !BuildUiChannel()))
            {
                return;
            }

            if (!chRoot.activeSelf)
            {
                chRoot.SetActive(true);
                chSelected = channelCurrent;
                chScroll = 0;
                chList.gameObject.SetActive(false);
                UiWindowAnim.Attach(chWindow.gameObject).Open();
            }

            if (chSelected <= 0 && channelCurrent > 0)
            {
                chSelected = channelCurrent;
            }

            string region = flowPublic
                ? (flowVillage ? "아름골" : flowHendon ? "헨돈마이어" : flowNabelDistrict ? "태초의 경계" : "건화문")
                : "";   // <14::The_Primeval_Boundary> / <14::name_Bakal_Raid_GeonHwa_Mun>
            if (chRegionText != null && chRegionText.text != region)
            {
                chRegionText.text = region;
            }

            if (!ReferenceEquals(chListShown, flowChannels)
                || chScrollShown != chScroll
                || chSelectedShown != chSelected
                || chCurrentShown != channelCurrent)
            {
                ChRefreshList();
            }

            var room = ChRoom(chSelected);

            if (chMove != null)
            {
                chMove.Interactable = room != null
                    && chSelected != channelCurrent
                    && room.playerCount < 50
                    && !channelMoving
                    && !channelLoading
                    && !flowBusy
                    && AtTown
                    && flowMe != null;
            }
        }

        ChannelRoom ChRoom(int id)
        {
            var list = flowChannels;

            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].roomId == id)
                {
                    return list[i];
                }
            }

            return null;
        }

        ChannelRoom ChRowRoom(int row)
        {
            int at = chScroll + row;
            var list = chListShown;
            return list != null && at >= 0 && at < list.Length ? list[at] : null;
        }

        void ChRefreshList()
        {
            var list = flowChannels;

            if (!ReferenceEquals(chListShown, list))
            {
                chScroll = Mathf.Clamp(chScroll, 0, Mathf.Max(0, list.Length - ChRows));
            }

            chListShown = list;
            chScrollShown = chScroll;
            chSelectedShown = chSelected;
            chCurrentShown = channelCurrent;

            if (chChannelText != null)
            {
                chChannelText.text = chSelected > 0 ? chSelected.ToString() : "";
            }

            int rows = Mathf.Min(ChRows, list.Length);

            for (int i = 0; i < chItems.Count; i++)
            {
                var t = chItems[i];
                int at = chScroll + i;
                bool on = i < rows && at < list.Length;
                UhShow(t, on);

                if (!on)
                {
                    continue;
                }

                var r = list[at];
                t.text = r.roomId.ToString();
                t.color = r.playerCount >= 50 ? ChFull : r.roomId == chSelected ? ChHover : ChText;
            }

            float h = Mathf.Max(1, rows) * ChRowH + 4;
            chList.sizeDelta = new Vector2(chList.sizeDelta.x, h);
            chListBoard.rectTransform.sizeDelta = new Vector2(chList.sizeDelta.x, h);
        }

        bool BuildUiChannel()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (chAtlas == null)
            {
                chAtlas = UiAtlas.Load("UiChan/uichan");
            }

            chLayout = chAtlas != null ? chAtlas.Layout("ui/channel/ingameselectchannelwindow.xui") : null;

            if (chLayout == null)
            {
                chBuildFailed = true;
                Debug.LogError("[UI_LAYER] channel window layout missing (Tools/ImportXuiUi.py chan)");
                return false;
            }

            ui.EnsureEventSystem();
            chF = new UiFactory(ui, chAtlas);
            var L = chLayout;
            var nodes = L.Nodes;
            chRoot = new GameObject("Channel (channel/ingameselectchannelwindow.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)chRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            float w = nodes[0].w + 12, h = nodes[0].h + 32;   // POPUPWINDOW 378 x 207 + the engine chrome (title 26, frame 6)
            chWindow = chF.Node(rootRect, "InGameSelectChannelWindow", 0, 0, w, h);
            chWindow.anchorMin = chWindow.anchorMax = chWindow.pivot = new Vector2(.5f, .5f);
            chWindow.anchoredPosition = Vector2.zero;
            var block = chWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            UiChrome(chF, chWindow, w, h, L.Attr(0, "TitleString", "채널변경"), () => channelOpen = false);
            var body = chF.Node(chWindow, "body", 6, 26, nodes[0].w, nodes[0].h);
            chView = XuiBuilder.Build(chF, L, body, -1, null);
            int board = L.Find("bg01");
            var bp = L.Img(board, "imageIndex");
            var border = XuiBuilder.NineBorder(chF, L, board, bp);

            // combo boxes: board + arrow; the two 일반채널 ones wired, the 통합채널 ones faded
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].cls != "CNComboBoxEx" || chView.Rects[i] == null)
                {
                    continue;
                }

                var rt = chView.Rects[i];
                bool wired = nodes[i].id == "ch03" || nodes[i].id == "region03";
                chF.Stretch(rt, "body", bp, 0, 0, nodes[i].w, nodes[i].h, border);
                chF.Frame(
                    rt,
                    wired ? "arrow (windowcommon #59)" : "arrow (windowcommon #62)",
                    ChWc + (wired ? 59 : 62),
                    nodes[i].w - 17,
                    1);
                var t = chF.Text(rt, "text", 6, 0, nodes[i].w - 26, nodes[i].h, 11, ChText, false, 0);
                t.alignment = TextAnchor.MiddleLeft;

                if (nodes[i].id == "region03")
                {
                    chRegionText = t;
                }
                else if (nodes[i].id == "ch03")
                {
                    chChannelText = t;
                    var hit = rt.gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                    hit.material = ui.GraphicMaterial;
                    var open = rt.gameObject.AddComponent<UiSlot>();
                    open.Clicked = (k, btn, n) =>
                    {
                        if (btn != 0)
                        {
                            return;
                        }

                        bool show = !chList.gameObject.activeSelf;
                        chList.gameObject.SetActive(show);

                        if (show)
                        {
                            chList.SetAsLastSibling();

                            if (!channelLoading && net?.Dawn != null)
                            {
                                StartCoroutine(RefreshChannels());
                            }
                        }
                    };
                }

                if (!wired)
                {
                    var g = rt.gameObject.AddComponent<CanvasGroup>();
                    g.alpha = .45f;
                    g.interactable = false;
                    g.blocksRaycasts = false;
                }
            }

            // buttons: btn03 moves, btn01 / btn02 (통합채널) disabled
            int move = L.Find("btn03");

            if (move >= 0 && chView.Buttons[move] != null)
            {
                chMove = chView.Buttons[move];
                chMove.Clicked = () =>
                {
                    if (chSelected > 0
                    && chSelected != channelCurrent)
                    {
                        chList.gameObject.SetActive(false);
                        MoveChannel(chSelected);
                    }
                };
            }

            foreach (var id in new[] { "btn01", "btn02" })
            {
                var b = chView.Button(id);

                if (b != null)
                {
                    b.Interactable = false;
                }
            }

            // the ch03 drop-down list: on the window (above every row), under the combo
            int ch = L.Find("ch03");
            var at = ch >= 0 ? L.PosIn(ch) : Vector2.zero;
            float lw = ch >= 0 ? nodes[ch].w : 100;
            chList = chF.Node(chWindow, "ch03 list", 6 + at.x, 26 + at.y + (ch >= 0 ? nodes[ch].h : 18), lw, ChRows * ChRowH + 4);
            chListBoard = chF.Stretch(chList, "board", bp, 0, 0, lw, ChRows * ChRowH + 4, border);
            chListBoard.raycastTarget = true;
            chItems.Clear();

            for (int k = 0; k < ChRows; k++)
            {
                var t = chF.Text(chList, "item", 6, 2 + k * ChRowH, lw - 12, ChRowH, 11, ChText, false, 0);
                t.alignment = TextAnchor.MiddleLeft;
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Index = k;
                s.Hovered = (kk, on) =>
                {
                    var r = ChRowRoom(kk);

                    if (r == null || r.playerCount >= 50)
                    {
                        return;
                    }

                    t.color = on || r.roomId == chSelected
                    ? ChHover
                    : ChText;
                };
                s.Clicked = (kk, btn, n) =>
                {
                    if (btn != 0)
                    {
                        return;
                    }

                    var r = ChRowRoom(kk);

                    if (r == null
                    || r.playerCount >= 50)
                    {
                        return;
                    }

                    chSelected = r.roomId;
                    chList.gameObject.SetActive(false);
                };
                s.Scrolled = (kk, d) => chScroll = Mathf.Clamp(chScroll + (d < 0 ? 1 : -1), 0, Mathf.Max(0, flowChannels.Length - ChRows));
                chItems.Add(t);
            }

            chList.gameObject.SetActive(false);
            ui.Adopt(chRoot, UiLayer.Window);
            chListShown = null;
            FlowRecord("UiChannelBuilt nodes=" + nodes.Length);
            return true;
        }
    }
}
