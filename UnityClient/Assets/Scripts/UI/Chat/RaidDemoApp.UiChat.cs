using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    //  pixels from Tools/ImportXuiUi.py group "chat" -> Resources/UiChat). Docs/architecture/client-skeleton-20261204.md "4.9 후속 3".
    //  - message area: CNLabelHyperLink 320 wide, lineHeight 16, transparent (no board: isHideFrame); lines "name : text" in the tab colour
    //    of the channel (일반 = default white, 파티 = COLOR_BLUE_LIGHT 104,213,237 from the tab's UpColor), system lines (chatNotice) in the
    //    시스템 tab colour COLOR_BEIGE_SAND 230,200,155. Height 120 = one of the window sizes in the xui VARIABLE VAR_1100 (6, 120, 72, 180).
    //  - icon row over the messages: 4743 board Chatting_New #0 (nine-patch 3..18, 44 x 21), 4737 move cross #13..#16, 9999 settings gear
    //    #9..#12 (no function here: shown in their Up frame, not clickable). Tab captions <20::chatwindow_01> "일반" / <20::chatwindow_02>
    //    "파티" in their ButtonName colours; the Rectangle tab frames are engine-drawn (no picture in the data: captions only).
    //  - input line (while typing): Image 9 Chatting_New #41 495 x 24 (nine-patch 2..38 / 2..22) at inputBase + (40, 0) = (169, 486) of the
    //    800 x 600 space, kept centred like the HUD; mode tag chatting_ver4 #55 "일반" / #57 "파티". The text itself is the existing IMGUI
    //    TextField (Korean IME) drawn transparent over the bar (DrawChat), in the input text colour of Text 16 (COLOR_BEIGE_SAND).
    //  Position on screen: the engine places the window (POPUPWINDOW AlignOffset 0,0); measured in the reference video (1IS47DG3Rcg 09:00,
    //   UI scale 1.325): message area bottom 155 UI px above the screen bottom, left edge x 22 (xui 8 + 14).
    //  Visible when DrawChat ran in the previous repaint (frame stamp, as the HUD); the resting fade of 2026-11-20 is kept (CanvasGroup).
    public sealed partial class RaidDemoApp
    {
        UiAtlas ucAtlas;
        UiFactory ucF;
        RectTransform ucRoot, ucMessages, ucIcons, ucInput, ucEdit;
        CanvasGroup ucGroup, ucIconGroup;
        Text ucTabTown, ucTabParty;
        Image ucModeTag;
        readonly List<Text> ucLines = new List<Text>();
        Text ucMeasure;
        TextGenerator ucGen;
        int ucStamp = -10, ucBuiltCount = -1, ucBuiltScroll = -1, ucBuiltScope = -1;
        string ucBuiltNotice;
        long ucBuiltSeq = -1;
        int chatScrollLines; // lines scrolled up from the newest (mouse wheel over the message area)
        const float UcMsgW = 320, UcMsgH = 120, UcLine = 16, UcBottom = 155, UcLeft = 22;
        static readonly Color UcTown = Color.white, UcParty = new Color32(104, 213, 237, 255), UcSystem = new Color32(230, 200, 155, 255);
        const string UcNew = "interface/newstyle/windows/chatting/chatting_new.img#",
            UcVer4 = "interface/newstyle/windows/chatting/chatting_ver4.img#";

        bool EnsureUiChat()
        {
            if (ucRoot != null)
            {
                return true;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (ucAtlas == null)
            {
                ucAtlas = UiAtlas.Load("UiChat/uichat");
            }

            if (ucAtlas == null)
            {
                return false;
            }

            ucF = new UiFactory(ui, ucAtlas);
            ucRoot = ucF.Node(ui.Root(UiLayer.Hud), "Chat (chatwindowreformver2.xui)", 0, 0, 0, 0);
            UhStretch(ucRoot);
            ucRoot.SetAsFirstSibling(); // HUD layer (composited before DrawChat, so the IMGUI input text lies over the bar), under the HUD parts
            ucGroup = ucRoot.gameObject.AddComponent<CanvasGroup>();
            ucGroup.blocksRaycasts = false;
            // message area, anchored to the bottom-left corner
            ucMessages = ucF.Node(ucRoot, "messages (CNLabelHyperLink)", 0, 0, UcMsgW, UcMsgH);
            ucMessages.anchorMin = ucMessages.anchorMax = Vector2.zero;
            ucMessages.pivot = Vector2.zero;
            ucMessages.anchoredPosition = new Vector2(UcLeft, UcBottom);
            ucMessages.gameObject.AddComponent<RectMask2D>();
            // icon row (4743 board, 4737 move, 9999 settings) and tab captions: xui (8,197) / (10,197) / (31,198), messages at (22,220)
            ucIcons = ucF.Node(ucRoot, "icons", 0, 0, 360, 21);
            ucIcons.anchorMin = ucIcons.anchorMax = Vector2.zero;
            ucIcons.pivot = new Vector2(0, 1);
            ucIcons.anchoredPosition = new Vector2(UcLeft - 14, UcBottom + UcMsgH + 23);
            ucIconGroup = ucIcons.gameObject.AddComponent<CanvasGroup>();
            var board = ucAtlas.Piece(UcNew + 0);

            if (board != null)
            {
                ucF.Stretch(ucIcons, "4743", UcNew + 0, 0, 0, 44, 21, new Vector4(3, board.h - 18, board.w - 18, 3));
            }

            ucF.Frame(ucIcons, "4737", UcNew + 13, 2, 0);
            ucF.Frame(ucIcons, "9999", UcNew + 9, 23, 1);
            ucTabTown = ucF.Text(ucIcons, "tab chatwindow_01", 48, 4, 51, 13, 11, UcTown, true, 1);
            ucTabTown.text = "일반";
            ucTabParty = ucF.Text(ucIcons, "tab chatwindow_02", 48 + 51, 4, 51, 13, 11, UcParty, true, 1);
            ucTabParty.text = "파티";
            // input line, anchored to the bottom centre (800 x 600 x (169, 486); 16:9 keeps it centred as the HUD)
            ucInput = ucF.Node(ucRoot, "input (inputBase / Image 9)", 0, 0, 495, 24);
            ucInput.anchorMin = ucInput.anchorMax = new Vector2(.5f, 0);
            ucInput.pivot = new Vector2(0, 1);
            ucInput.anchoredPosition = new Vector2(169 - 400, 600 - 486);
            var bar = ucAtlas.Piece(UcNew + 41);

            if (bar != null)
            {
                ucF.Stretch(ucInput, "9", UcNew + 41, 0, 0, 495, 24, new Vector4(2, bar.h - 22, bar.w - 38, 2));
            }

            ucModeTag = ucF.Frame(ucInput, "12 mode", UcVer4 + 55, 3, 4);
            ucEdit = ucF.Node(
                ucInput,
                "8 CNEditTag",
                42,
                3,
                495 - 46,
                18); // text from x 42 (Text 16 Pos 42,6); the TextField is drawn here
            UhShow(ucInput, false);
            ucMeasure = ucF.Text(ucRoot, "measure", 0, 0, UcMsgW, 16, 12, Color.white, false, 0);
            ucMeasure.horizontalOverflow = HorizontalWrapMode.Wrap;
            UhShow(ucMeasure, false);
            ucGen = new TextGenerator(256);
            ui.Adopt(ucRoot.gameObject, UiLayer.Hud);
            UhShow(ucRoot, false);
            return true;
        }

        Text UcLineText(int i)
        {
            while (ucLines.Count <= i)
            {
                var t = ucF.Text(ucMessages, "line", 0, 0, UcMsgW, UcLine, 12, Color.white, true, 0);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                UiManager.SetLayerRecursive(t.gameObject, UiLayer.Hud);
                ucLines.Add(t);
            }

            return ucLines[i];
        }

        int UcLineCount(string text)
        {
            var s = ucMeasure.GetGenerationSettings(new Vector2(UcMsgW, 0));
            ucGen.Populate(text, s);
            return Mathf.Max(1, ucGen.lineCount);
        }

        // LateUpdate (UpdateUiViews): show / hide by the DrawChat stamp, rebuild the visible lines only when they change.
        void UpdateUiChat()
        {
            bool want = UhFresh(ucStamp) && chatContext != null;

            if (!want)
            {
                if (ucRoot != null)
                {
                    UhShow(ucRoot, false);
                }

                return;
            }

            if (!EnsureUiChat())
            {
                return;
            }

            UhShow(ucRoot, true);
            float vis = ChatVisibility();
            ucGroup.alpha = Mathf.Lerp(ChatRestAlpha, 1f, vis);
            ucIconGroup.alpha = vis;
            bool town = chatContext.Scope == ChatScope.ChatTown;
            ucTabTown.color = new Color(UcTown.r, UcTown.g, UcTown.b, town ? 1f : .45f);
            ucTabParty.color = new Color(UcParty.r, UcParty.g, UcParty.b, town ? .45f : 1f);
            UhShow(ucInput, chatOpen);
            var tag = ucAtlas.Sprite(UcVer4 + (town ? 55 : 57));

            if (ucModeTag.sprite != tag)
            {
                ucModeTag.sprite = tag;
            }

            int scope = town ? 1 : 2;

            if (ucBuiltCount == chatLines.Count
                && ucBuiltSeq == chatLastSequence
                && ucBuiltScroll == chatScrollLines
                && ucBuiltScope == scope
                && ucBuiltNotice == chatNotice)
            {
                return;
            }

            ucBuiltCount = chatLines.Count;
            ucBuiltSeq = chatLastSequence;
            ucBuiltScroll = chatScrollLines;
            ucBuiltScope = scope;
            ucBuiltNotice = chatNotice;
            Color color = town ? UcTown : UcParty;
            int used = 0;
            float y = 0;
            int skip = chatScrollLines;

            // newest at the bottom: the system notice (if any), then the chat lines from the newest back
            if (!string.IsNullOrEmpty(chatNotice) && skip == 0)
            {
                y = UcPlace(used++, chatNotice, UcSystem, y);
            }

            for (int i = chatLines.Count - 1; i >= 0 && y < UcMsgH; i--)
            {
                if (skip > 0)
                {
                    skip--;
                    continue;
                }

                y = UcPlace(used++, chatLines[i], color, y);
            }

            for (int i = used; i < ucLines.Count; i++)
            {
                UhShow(ucLines[i], false);
            }
        }

        float UcPlace(int slot, string text, Color color, float y)
        {
            int n = UcLineCount(text); // wrapped line count at the 320 px width (lineHeight 16 per line)
            var t = UcLineText(slot);
            UhShow(t, true);

            if (t.text != text)
            {
                t.text = text;
            }

            t.color = color;
            float h = n * UcLine;
            var r = t.rectTransform;
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.sizeDelta = new Vector2(UcMsgW, h);
            r.anchoredPosition = new Vector2(0, y);
            t.alignment = TextAnchor.LowerLeft;
            return y + h;
        }

        // Mouse wheel over the message area scrolls (CNLabelHyperLink; its scroll bar picture is engine-drawn: not shown).
        void ScrollUiChat()
        {
            if (ucMessages == null || !ucRoot.gameObject.activeSelf)
            {
                return;
            }

            float wheel = Input.mouseScrollDelta.y;

            if (wheel == 0)
            {
                return;
            }

            var r = UiLayers != null ? UiLayers.ScreenRect(ucMessages) : default(Rect);
            var m = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

            if (!r.Contains(m))
            {
                return;
            }

            chatScrollLines = Mathf.Clamp(chatScrollLines + (wheel > 0 ? 1 : -1), 0, Mathf.Max(0, chatLines.Count - 1));
        }

        // Screen-pixel rect of the original input area for the IMGUI TextField (null before the view exists).
        bool UiChatEditRect(out Rect r)
        {
            r = default(Rect);

            if (ucEdit == null || UiLayers == null || !ucInput.gameObject.activeInHierarchy)
            {
                return false;
            }

            r = UiLayers.ScreenRect(ucEdit);
            return r.width > 1;
        }
    }
}
