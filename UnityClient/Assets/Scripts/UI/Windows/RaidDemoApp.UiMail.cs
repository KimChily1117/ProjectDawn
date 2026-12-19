using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 the mailbox (PostBox.npc "우편함") in uGUI from the original layouts (Tools/xui_groups_vault.py, Resources/UiVault):
    //  - list  ui/mail/mailboxframe.xui: check-all (261,263), 선택 받기 / 닫기 buttons (90,282) / (147,282), labels. The mail rows are drawn by
    //          the engine (no xui): AddingMailControl.img #12 row (#13 selected), #3 / #4 read / unread envelope, #14 gold, #15 parcel, check
    //          boxes windowcommon #49..#52 at the check-all column. Row place / size (226 x 38 at x 28, pitch 40, 6 rows) = estimate from the
    //          frame's left label (x 28) and check-all column (x 261).
    //  - read  ui/mail/mailcontentwindow.xui: AddingMailControl #1 board, content label, 10 attachment areas, 받기 / 삭제 / 닫기
    //          (답장 / 보관 hidden: no reply label in the decoded tables, no saved-mail box here).
    //  - send  ui/mail/createmailframe2.xui: name box (12 characters) + check button (the cover #22 with mail_send_00 stays until the name is
    //          checked by the server, C_Mail action 5), 10 attachment areas (right click an inventory item to attach, right click an area to
    //          take it off; 첨부하기 opens the inventory), gold box, carried gold (windowcommon #370 + amount), 보내기 / 취소. The past-recipient /
    //          friend / guild lists and the small-gold send counter (LABEL7 / 8) have no system here: hidden.
    //  Captions: table 20 mail_00 우편함, mail_01..03 tabs, mail_04 선택 받기, mail_06 모두 선택, mail_07 보내기, mail_08 골드, mail_09 받는사람:,
    //  mail_10 보낼금액:, common_02 닫기 / 03 삭제 / 07 취소 / 19 받기 (the xui's own <99::n> names are in the encrypted dstr.dat; 판독).
    //  Window chrome = POPUPWINDOW (UiChrome), body = the xui at (0, 22) under the title bar (offset = estimate).
    public sealed partial class RaidDemoApp
    {
        bool mailOpen, mailReadOpen, composeOpen, composeChecked;
        int mailPending, mailRow, mailUnread;
        float mailPendingAt;
        long mailReadId;
        readonly List<MailInfo> mailList = new List<MailInfo>();
        readonly HashSet<long> mailChecked = new HashSet<long>();
        string composeName = "", composeGoldText = "";
        long composeNonce;
        readonly List<ItemInfo> composeAttach = new List<ItemInfo>();
        int mailShownSig = int.MinValue, mailReadSig = int.MinValue, composeSig = int.MinValue;

        GameObject uiMailRoot;
        RectTransform uiMailWindow, uiMailReadWindow, uiComposeWindow;
        XuiView uiMailView, uiMailReadView, uiComposeView;
        readonly RectTransform[] uiMailRow = new RectTransform[6];
        readonly Image[] uiMailRowBg = new Image[6], uiMailRowEnv = new Image[6], uiMailRowGold = new Image[6], uiMailRowParcel = new Image[6];
        readonly Text[] uiMailRowName = new Text[6], uiMailRowSub = new Text[6];
        readonly UiButton[] uiMailRowCheck = new UiButton[6];
        UiButton uiMailCheckAll;
        Text uiMailCount, uiMailReadFrom, uiMailReadBody, uiMailReadGold, uiComposeMyGold;
        readonly RawImage[] uiMailReadIcon = new RawImage[10], uiComposeIcon = new RawImage[10];
        InputField uiComposeName, uiComposeGold;
        GameObject uiComposeCover;
        readonly List<Text> uiMailTabs = new List<Text>();
        int mailHoverRow = -1;

        const float UiMailX = 96,
            UiMailY = 60,
            UiMailW = 291,
            UiMailH = 336,
            UiReadW = 246,
            UiReadH = 296,
            UiComposeW = 295,
            UiComposeH = 382,
            MailBodyY = 22;
        // the read / compose windows sit right of the inventory (ItemInventoryWindow 473 + 264, RaidDemoApp.UiInventory.cs) so the attach source stays visible: 741 + 295 fits 1067
        const float UiMailSideX = 741;
        const string MailImg = "interface/newstyle/windows/mail/addingmailcontrol.img#";
        static readonly string[] MailTabNames = { "받은 편지", "편지보내기", "편지보관함" }; // table 20 mail_01..03

        void OpenMailbox()
        {
            if (!VmAllowed)
            {
                return;
            }

            mailOpen = true;
            mailRow = 0;
            mailChecked.Clear();
            VmSendMail(new C_Mail { Action = 0 });
        }

        void MailRead(long id)
        {
            mailReadId = id;
            mailReadOpen = true;
            mailReadSig = int.MinValue;
            VmSendMail(new C_Mail { Action = 1, MailIds = { id } });
        }

        void OpenCompose(string to)
        {
            if (!VmAllowed)
            {
                return;
            }

            composeOpen = true;
            composeChecked = false;
            composeName = to ?? "";
            composeGoldText = "";
            composeAttach.Clear();
            composeSig = int.MinValue;
            composeNonce = ((long)UnityEngine.Random.Range(1, int.MaxValue) << 20) ^ DateTime.UtcNow.Ticks & 0xFFFFF;

            if (composeNonce <= 0)
            {
                composeNonce = 1;
            }

            if (uiComposeName != null)
            {
                uiComposeName.text = composeName;
            }

            if (uiComposeGold != null)
            {
                uiComposeGold.text = "";
            }
        }

        void ComposeCheckName()
        {
            if (uiComposeName != null)
            {
                composeName = uiComposeName.text;
            }

            composeName = (composeName ?? "").Trim();

            if (composeName.Length == 0 || MailBusy)
            {
                return;
            }

            VmSendMail(new C_Mail { Action = 5, Recipient = composeName });
        }

        void ComposeAttach(ItemInfo item)
        {
            if (item == null || !composeOpen || !composeChecked)
            {
                return;
            }

            if (composeAttach.Count >= 10 || composeAttach.Any(i => i.ItemDbId == item.ItemDbId))
            {
                return;
            }

            composeAttach.Add(item);
            composeSig = int.MinValue;
        }

        void ComposeSend()
        {
            if (!composeOpen || !composeChecked || MailBusy)
            {
                return;
            }

            if (uiComposeGold != null)
            {
                composeGoldText = uiComposeGold.text;
            }

            long gold = 0;

            if (!string.IsNullOrEmpty(composeGoldText) && (!long.TryParse(composeGoldText, out gold) || gold < 0))
            {
                VmShowResult("Invalid");
                return;
            }

            var q = new C_Mail { Action = 4, Recipient = composeName, Gold = gold, Nonce = composeNonce };

            foreach (var it in composeAttach)
            {
                q.Items.Add(new MailSendItem { ItemDbId = it.ItemDbId, Count = 0 });
            }

            VmSendMail(q);
        }

        void OnMailReply(S_Mail s)
        {
            if (s.RequestId == mailPending)
            {
                mailPending = 0;
            }

            if (s.Action <= 3)
            {
                mailList.Clear();
                mailList.AddRange(s.Mails);
                mailUnread = mailList.Count(m => !m.Read);
                mailChecked.IntersectWith(mailList.Select(m => m.MailId));
            }

            if (s.Action <= 4)
            {
                vmGold = s.InventoryGold;
            }

            if (s.Action == 5)
            {
                composeChecked = s.Result == "Ok";
                composeSig = int.MinValue;
            }

            if (s.Action == 4 && s.Result == "Ok")
            {
                composeOpen = false;
                composeAttach.Clear();
                composeNonce = 0;
            }

            if (s.Action == 3 && s.Result == "Ok" && mailList.All(m => m.MailId != mailReadId))
            {
                mailReadOpen = false;
            }

            mailShownSig = mailReadSig = int.MinValue;
            VmShowResult(s.Result);
            FlowRecord("MailReply action=" + s.Action + " result=" + s.Result + " mails=" + s.Mails.Count + " gold=" + s.InventoryGold);
        }

        void HideUiMail()
        {
            if (uiMailRoot == null)
            {
                return;
            }

            if (uiMailWindow.gameObject.activeSelf)
            {
                uiMailWindow.gameObject.SetActive(false);
            }

            if (uiMailReadWindow.gameObject.activeSelf)
            {
                uiMailReadWindow.gameObject.SetActive(false);
            }

            if (uiComposeWindow.gameObject.activeSelf)
            {
                uiComposeWindow.gameObject.SetActive(false);
            }
        }

        void ShowWindow(RectTransform w, bool on)
        {
            if (w.gameObject.activeSelf == on)
            {
                return;
            }

            w.gameObject.SetActive(on);

            if (on)
            {
                UiWindowAnim.Attach(w.gameObject).Open();
            }
        }

        void UpdateUiMail()
        {
            if (!mailOpen)
            {
                mailReadOpen = false;
            }

            if (!mailOpen && !composeOpen)
            {
                HideUiMail();
                return;
            }

            if (uiMailRoot == null && !BuildUiMail())
            {
                return;
            }

            ShowWindow(uiMailWindow, mailOpen);
            ShowWindow(uiMailReadWindow, mailOpen && mailReadOpen);
            ShowWindow(uiComposeWindow, composeOpen);

            if (mailOpen)
            {
                RefreshMailList();
            }

            if (mailOpen && mailReadOpen)
            {
                RefreshMailRead();
            }

            if (composeOpen)
            {
                RefreshCompose();
            }
        }

        bool BuildUiMail()
        {
            if (!VmEnsureAtlas())
            {
                return false;
            }

            var ui = UiLayers;
            var f = vmF;
            uiMailRoot = new GameObject("Mailbox (ui/mail)", typeof(RectTransform));
            var rootRect = (RectTransform)uiMailRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            uiMailWindow = MailWindow(rootRect, "MailBoxFrame", UiMailX, UiMailY, UiMailW, UiMailH, "우편함", () => mailOpen = false);
            uiMailReadWindow = MailWindow(
                rootRect,
                "MailContentWindow",
                UiMailSideX,
                UiMailY,
                UiReadW,
                UiReadH,
                MailTabNames[0],
                () => mailReadOpen = false);
            uiComposeWindow = MailWindow(
                rootRect,
                "CreateMailFrame2",
                UiMailSideX,
                UiMailY,
                UiComposeW,
                UiComposeH,
                MailTabNames[1],
                () => composeOpen = false);
            BuildMailList(f);
            BuildMailRead(f);
            BuildCompose(f);
            BuildVmTooltip();
            ui.Adopt(uiMailRoot, UiLayer.Window);
            uiMailWindow.gameObject.SetActive(false);
            uiMailReadWindow.gameObject.SetActive(false);
            uiComposeWindow.gameObject.SetActive(false);
            FlowRecord("UiMailBuilt");
            return true;
        }

        RectTransform MailWindow(RectTransform root, string name, float x, float y, float w, float h, string title, Action close)
        {
            var win = vmF.Node(root, name, x, y, w, h);
            var block = win.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = UiLayers.GraphicMaterial;
            UiChrome(vmF, win, w, h, title, close);
            return win;
        }

        static void MailLabel(XuiView v, string id, string text)
        {
            var t = v.Text(id);

            if (t != null)
            {
                t.text = text;
            }
        }

        static void MailButtonLabel(XuiView v, string id, string text)
        {
            var b = v.Button(id);

            if (b != null && b.Label != null)
            {
                b.Label.text = text;
            }
        }

        // ---- list ----
        void BuildMailList(UiFactory f)
        {
            var body = f.Node(uiMailWindow, "body", 0, MailBodyY, UiMailW, UiMailH - MailBodyY);
            var layout = vmAtlas.Layout("ui/mail/mailboxframe.xui");
            uiMailView = XuiBuilder.Build(f, layout, body, -1, new HashSet<string> { "btnReportMannerless", "controlReportMannerless" });
            var v = uiMailView;
            MailButtonLabel(v, "IDC_BTN_RECVALL", "선택 받기");
            MailButtonLabel(v, "IDC_BTN_CLOSE", "닫기");
            MailLabel(v, "IDC_LABEL1", "모두 선택");
            uiMailCount = v.Text("IDC_LABEL2");
            var recv = v.Button("IDC_BTN_RECVALL");

            if (recv != null)
            {
                recv.Clicked = MailClaimChecked;
            }

            var close = v.Button("IDC_BTN_CLOSE");

            if (close != null)
            {
                close.Clicked = () => mailOpen = false;
            }

            uiMailCheckAll = v.Button("IDC_CHECK_ALL");

            if (uiMailCheckAll != null)
            {
                uiMailCheckAll.Clicked = () =>
                {
                    bool all = mailList.Count > 0 && mailList.All(m => mailChecked.Contains(m.MailId));
                    mailChecked.Clear();

                    if (!all)
                    {
                        foreach (var m in mailList)
                        {
                            mailChecked.Add(m.MailId);
                        }
                    }

                    mailShownSig = int.MinValue;
                };
            }

            uiMailTabs.Clear();

            for (int k = 0; k < 3; k++)
            {
                var t = f.Text(body, "tab " + MailTabNames[k], 10 + 64 * k, 0, 64, 21, 11, VaultTabOff, true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = MailTabNames[k];
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Index = k;
                s.Clicked = (i, btn, n) =>
                {
                    if (btn != 0)
                    {
                        return;
                    }

                    if (i == 1)
                    {
                        OpenCompose("");
                    }
                };

                if (k == 2)
                {
                    t.color = new Color(VaultTabOff.r, VaultTabOff.g, VaultTabOff.b, .5f); // 편지보관함: no saved-mail box here
                }

                uiMailTabs.Add(t);
            }

            for (int r = 0; r < 6; r++)
            {
                float y = 24 + 40 * r;
                var row = f.Node(body, "mail row " + r, 28, y, 226, 38);
                uiMailRow[r] = row;
                uiMailRowBg[r] = f.Frame(row, "row", MailImg + 12, 0, 0);
                uiMailRowBg[r].raycastTarget = true;
                uiMailRowEnv[r] = f.Frame(row, "envelope", MailImg + 4, 8, 11);
                uiMailRowName[r] = f.Text(row, "sender", 38, 5, 140, 13, 11, new Color32(221, 197, 147, 255), false, 0);
                uiMailRowSub[r] = f.Text(row, "expires", 38, 21, 140, 12, 11, VaultTabOff, false, 0);
                uiMailRowGold[r] = f.Frame(row, "gold", MailImg + 14, 166, 13);
                uiMailRowParcel[r] = f.Frame(row, "parcel", MailImg + 15, 190, 5);
                var s = uiMailRowBg[r].gameObject.AddComponent<UiSlot>();
                s.Index = r;
                s.Clicked = (i, btn, n) =>
                {
                    int at = mailRow + i;

                    if (btn == 0
                    && at < mailList.Count)
                    {
                        MailRead(mailList[at].MailId);
                    }
                };
                s.Hovered = (i, on) =>
                {
                    mailHoverRow = on ? i : -1;
                    mailShownSig = int.MinValue;
                };
                s.Scrolled = (i, d) =>
                {
                    int row2 = Mathf.Clamp(
                    mailRow + (d < 0 ? 1 : -1),
                    0,
                    Mathf.Max(0, mailList.Count - 6));

                    if (row2 != mailRow)
                    {
                        mailRow = row2;
                        mailShownSig = int.MinValue;
                    }
                };
                var check = f.Button(body, "check " + r, 261, y + 11, 16, 15, VmW + 49, VmW + 50, VmW + 51, VmW + 52, Vector2.zero);
                check.Check = vmAtlas.Sprite(VmW + 51);
                int rr = r;
                check.Clicked = () =>
                {
                    int at = mailRow + rr;

                    if (at >= mailList.Count)
                    {
                        return;
                    }

                    long id = mailList[at].MailId;

                    if (!mailChecked.Remove(id))
                    {
                        mailChecked.Add(id);
                    }

                    mailShownSig = int.MinValue;
                };
                uiMailRowCheck[r] = check;
            }
        }

        void MailClaimChecked()
        {
            if (MailBusy)
            {
                return;
            }

            var q = new C_Mail { Action = 2 };

            foreach (var m in mailList)
            {
                if (mailChecked.Contains(m.MailId) && !m.Claimed && (m.Gold > 0 || m.Items.Count > 0))
                {
                    q.MailIds.Add(m.MailId);
                }
            }

            if (q.MailIds.Count > 0)
            {
                VmSendMail(q);
            }
        }

        static string MailLeft(long expiresMs)
        {
            var left = DateTimeOffset.FromUnixTimeMilliseconds(expiresMs) - DateTimeOffset.UtcNow;
            return left.TotalDays >= 1 ? (int)left.TotalDays + "일 남음" : Mathf.Max(0, (int)left.TotalHours) + "시간 남음"; // own wording (미확인)
        }

        void RefreshMailList()
        {
            int sig = mailList.Count * 7919 + mailRow * 31 + mailHoverRow * 7 + mailChecked.Count * 131 + (int)(mailList.Sum(m => m.MailId + (m.Read
                ? 1
                : 0) + (m.Claimed
                ? 2
                : 0)) % 100003);

            if (sig == mailShownSig)
            {
                return;
            }

            mailShownSig = sig;

            for (int k = 0; k < 3; k++)
            {
                if (k != 2)
                {
                    uiMailTabs[k].color = k == 0 ? VaultTabOn : VaultTabOff;
                }
            }

            for (int r = 0; r < 6; r++)
            {
                int at = mailRow + r;
                bool has = at < mailList.Count;
                uiMailRow[r].gameObject.SetActive(has);
                uiMailRowCheck[r].gameObject.SetActive(has);

                if (!has)
                {
                    continue;
                }

                var m = mailList[at];
                bool open = !m.Claimed && (m.Gold > 0 || m.Items.Count > 0);
                uiMailRowBg[r].sprite = vmAtlas.Sprite(MailImg + (r == mailHoverRow || m.MailId == mailReadId && mailReadOpen ? 13 : 12));
                uiMailRowEnv[r].sprite = vmAtlas.Sprite(MailImg + (m.Read ? 3 : 4));
                uiMailRowName[r].text = m.SenderName;
                uiMailRowSub[r].text = MailLeft(m.ExpiresUnixMs);
                uiMailRowGold[r].gameObject.SetActive(open && m.Gold > 0);
                uiMailRowParcel[r].gameObject.SetActive(open && m.Items.Count > 0);
                uiMailRowCheck[r].Checked = mailChecked.Contains(m.MailId);
                uiMailRowCheck[r].Refresh();
            }

            if (uiMailCheckAll != null)
            {
                uiMailCheckAll.Checked = mailList.Count > 0 && mailList.All(m => mailChecked.Contains(m.MailId));
                uiMailCheckAll.Refresh();
            }

            if (uiMailCount != null)
            {
                uiMailCount.text = mailList.Count + " / 100"; // the label's own text (<99::44252>) is not decoded
            }
        }

        // ---- one mail ----
        void BuildMailRead(UiFactory f)
        {
            var body = f.Node(uiMailReadWindow, "body", 0, MailBodyY, UiReadW, UiReadH - MailBodyY);
            var layout = vmAtlas.Layout("ui/mail/mailcontentwindow.xui");
            uiMailReadView = XuiBuilder.Build(
                f,
                layout,
                body,
                -1,
                new HashSet<string> { "btnReportMannerless", "controlReportMannerless", "IDC_BTN_REPLY", "IDC_BTN_SAVE" });
            var v = uiMailReadView;
            MailButtonLabel(v, "IDC_BTN_RECVALL", "받기");
            MailButtonLabel(v, "IDC_BTN_DELETE", "삭제");
            MailButtonLabel(v, "IDC_BTN_CLOSE", "닫기");
            var recv = v.Button("IDC_BTN_RECVALL");

            if (recv != null)
            {
                recv.Clicked = () =>
                {
                    if (!MailBusy)
                    {
                        VmSendMail(new C_Mail { Action = 2, MailIds = { mailReadId } });
                    }
                };
            }

            var del = v.Button("IDC_BTN_DELETE");

            if (del != null)
            {
                del.Clicked = () =>
                {
                    if (!MailBusy)
                    {
                        VmSendMail(new C_Mail { Action = 3, MailIds = { mailReadId } });
                    }
                };
            }

            var close = v.Button("IDC_BTN_CLOSE");

            if (close != null)
            {
                close.Clicked = () => mailReadOpen = false;
            }

            uiMailReadFrom = f.Text(body, "from", 16, 11, 200, 13, 11, new Color32(221, 197, 147, 255), false, 0);
            var content = v.Rect("IDC_LABEL_CONTENT");
            uiMailReadBody = f.Text(
                content != null ? (Transform)content : body,
                "content",
                0,
                0,
                214,
                92,
                11,
                new Color32(221, 197, 141, 255),
                false,
                0); // HyperLinkColor
            uiMailReadBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            uiMailReadGold = f.Text(body, "gold", 36, 210, 130, 13, 11, Color.white, false, 0);

            for (int i = 0; i < 10; i++)
            {
                var area = v.Rect("IDC_AREA" + i);

                if (area == null)
                {
                    continue;
                }

                var icon = VmRaw(area, "item", 0, 0, 28, 28);
                uiMailReadIcon[i] = icon;
                var s = icon.gameObject.AddComponent<UiSlot>();
                s.Index = i;
                s.Hovered = (k, on) => vmTipKey = on ? MailAttachmentKey(k) : 0;
            }
        }

        MailInfo MailById(long id)
        {
            foreach (var m in mailList)
            {
                if (m.MailId == id)
                {
                    return m;
                }
            }

            return null;
        }

        long MailAttachmentKey(int k)
        {
            var m = MailById(mailReadId);

            if (m == null || m.Claimed)
            {
                return 0;
            }

            foreach (var a in m.Items)
            {
                if (a.Position == k)
                {
                    return PiItemKey(VmInfo(a.TemplateId, a.Count, a.DisplayName, a.IconPath, a.Reinforcement));
                }
            }

            return 0;
        }

        void RefreshMailRead()
        {
            var m = MailById(mailReadId);
            int sig = m == null ? -1 : (int)(m.MailId * 31 + (m.Claimed ? 7 : 0) + m.Items.Count);

            if (sig == mailReadSig)
            {
                return;
            }

            mailReadSig = sig;

            if (m == null)
            {
                mailReadOpen = false;
                return;
            }

            uiMailReadFrom.text = m.SenderName;
            var sent = DateTimeOffset.FromUnixTimeMilliseconds(m.SentUnixMs).ToLocalTime();
            uiMailReadBody.text = m.SenderName + "\n" + sent.ToString("yyyy-MM-dd HH:mm") + "\n" + MailLeft(m.ExpiresUnixMs);
            bool open = !m.Claimed;
            uiMailReadGold.text = open && m.Gold > 0 ? m.Gold.ToString("N0") + " 골드" : "";

            for (int i = 0; i < 10; i++)
            {
                if (uiMailReadIcon[i] == null)
                {
                    continue;
                }

                MailAttachment a = null;

                if (open)
                {
                    foreach (var x in m.Items)
                    {
                        if (x.Position == i)
                        {
                            a = x;
                        }
                    }
                }

                var tex = a != null ? PiItemIcon(VmInfo(a.TemplateId, a.Count, a.DisplayName, a.IconPath, a.Reinforcement)) : null;
                uiMailReadIcon[i].texture = tex;
                uiMailReadIcon[i].color = tex != null ? Color.white : Color.clear;
            }

            var recv = uiMailReadView.Button("IDC_BTN_RECVALL");

            if (recv != null)
            {
                recv.Interactable = open && (m.Gold > 0 || m.Items.Count > 0);
            }

            var del = uiMailReadView.Button("IDC_BTN_DELETE");

            if (del != null)
            {
                del.Interactable = !(open && (m.Gold > 0 || m.Items.Count > 0));
            }
        }

        // ---- compose ----
        void BuildCompose(UiFactory f)
        {
            var body = f.Node(uiComposeWindow, "body", 3, MailBodyY, UiComposeW - 6, UiComposeH - MailBodyY);
            var layout = vmAtlas.Layout("ui/mail/createmailframe2.xui");
            var skip = new HashSet<string> { "IDC_BTN_PASTLIST", "IDC_BTN_SENDTOGUILD", "IDC_BTN_SENDTOMYCHARACTER", "IDC_BTN_SENDTOFRIEND", "IDC_LIST_MYCHARACTER",
    "IDC_LIST_FRIEND", "IDC_TREE_PAST", "IDC_TREE_FRIEND", "IDC_TREE_MYCHARACTER", "IDC_BTN_DELETE", "IDC_LABEL4", "IDC_LABEL5", "IDC_LABEL6", "IDC_LABEL7", "IDC_LABEL8" };

            for (int i = 0; i < 10; i++)
            {
                skip.Add("IDC_BTN_PASTLIST" + i);
            }

            uiComposeView = XuiBuilder.Build(f, layout, body, -1, skip);
            var v = uiComposeView;
            MailLabel(v, "IDC_LABEL1", "골드");
            MailLabel(v, "IDC_LABEL2", "받는사람:");
            MailLabel(v, "IDC_LABEL3", "보낼금액:");
            uiComposeMyGold = v.Text("IDC_LABEL9");
            MailButtonLabel(v, "IDC_BTN_SEND", "보내기");
            MailButtonLabel(v, "IDC_BTN_CANCEL", "취소");
            var nameRect = v.Rect("IDC_EDIT_NAME");
            var goldRect = v.Rect("IDC_EDIT_SENDMONEY");
            uiComposeName = VmInput(nameRect != null ? nameRect : body, "name", 0, 0, 157, 18, 12, InputField.CharacterValidation.None);
            uiComposeName.text = composeName;
            uiComposeName.onValueChanged.AddListener(t =>
            {
                if (composeChecked
                && t.Trim() != composeName)
                {
                    composeChecked = false;
                    composeSig = int.MinValue;
                }
            });
            uiComposeGold = VmInput(goldRect != null ? goldRect : body, "gold", 0, 0, 129, 18, 12, InputField.CharacterValidation.Integer);
            uiComposeGold.text = composeGoldText;
            var check = v.Button("IDC_BTN_CHECKNAME");

            if (check != null)
            {
                var t = f.Text(check.transform, "name", 0, 0, 46, 20, 11, Color.white, false, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = "확인"; // table 20 common_01 (no ButtonName in the xui)
                check.Label = t;
                check.LabelUp = check.LabelOver = check.LabelDown = new Color32(221, 197, 147, 255);
                check.Refresh();
                check.Clicked = ComposeCheckName;
            }

            var add = v.Button("IDC_BTN_ADD");

            if (add != null)
            {
                add.Clicked = () => inventoryWindow = true;
            }

            var send = v.Button("IDC_BTN_SEND");

            if (send != null)
            {
                send.Clicked = ComposeSend;
            }

            var cancel = v.Button("IDC_BTN_CANCEL");

            if (cancel != null)
            {
                cancel.Clicked = () => composeOpen = false;
            }

            var cover = v.Rect("IDC_IMG_COVER");
            uiComposeCover = cover != null ? cover.gameObject : null;

            if (cover != null)
            {
                var img = cover.GetComponent<Image>();

                if (img != null)
                {
                    img.raycastTarget = true;
                }

                cover.SetAsLastSibling();
            } // blocks the areas until the name check
            for (int i = 0; i < 10; i++)
            {
                var area = v.Rect("IDC_AREA" + i);

                if (area == null)
                {
                    continue;
                }

                var icon = VmRaw(area, "item", 0, 0, 28, 28);
                uiComposeIcon[i] = icon;
                var s = icon.gameObject.AddComponent<UiSlot>();
                s.Index = i;
                s.Hovered = (k, on) => vmTipKey = on && k < composeAttach.Count ? PiItemKey(composeAttach[k]) : 0;
                s.Clicked = (k, btn, n) =>
                {
                    if ((btn == 1 || n == 2)
                    && k < composeAttach.Count)
                    {
                        composeAttach.RemoveAt(k);
                        composeSig = int.MinValue;
                        vmTipKey = 0;
                    }
                };
            }
        }

        void RefreshCompose()
        {
            if (uiComposeName != null
                && uiComposeName.isFocused
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                ComposeCheckName();
            }

            int sig = composeAttach.Count * 977 + (composeChecked ? 1 : 0) + (int)(vmGold % 100003) * 3;

            if (sig == composeSig)
            {
                return;
            }

            composeSig = sig;

            if (uiComposeCover != null)
            {
                uiComposeCover.SetActive(!composeChecked);
            }

            if (uiComposeMyGold != null)
            {
                uiComposeMyGold.text = vmGold >= 0 ? vmGold.ToString("N0") : "";
            }

            for (int i = 0; i < 10; i++)
            {
                if (uiComposeIcon[i] == null)
                {
                    continue;
                }

                var tex = i < composeAttach.Count ? PiItemIcon(composeAttach[i]) : null;
                uiComposeIcon[i].texture = tex;
                uiComposeIcon[i].color = tex != null ? Color.white : Color.clear;
            }

            var send = uiComposeView.Button("IDC_BTN_SEND");

            if (send != null)
            {
                send.Interactable = composeChecked;
            }

            var add = uiComposeView.Button("IDC_BTN_ADD");

            if (add != null)
            {
                add.Interactable = composeChecked;
            }
        }
    }
}
