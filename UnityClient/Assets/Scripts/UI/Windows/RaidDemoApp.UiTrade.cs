using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    //  code's (Research/gold-trade-20261206/exe-trade/trade-window-layout.md, positions relative to the window root, root at screen (26, 84)).
    //  Side 0 = me (right column), side 1 = the partner (left column).
    //  - board trade.img #0 (4, 15); portrait frame #15 (9 / 243, 19); "Lv.%d" (42 / 276, 22); name (82 / 316, 22); profile_icon #53 (42 / 276, 34)
    //  - gold text, right aligned, width 105 at (98 / 335, 60); the gold button NewItemInventory #7..#10 at (346, 54) opens the amount popup
    //    #57 assumed), name (x+35, y+2) cut at 158, count (x+35, y+18)
    //  - curtain #32 at (5, 43) + "registering" notice #25 at (13, 145) over the partner column until the partner registers
    //  - registered overlays #1 (4, 15) / #2 (221, 15), 거래 overlays #27 (4, 15) / #28 (221, 15)
    //  - fee label (248, 458) / value (339, 458); buttons 등록 완료 (159, 473) and 거래 (242, 473) windowcommon #12..#15, cancel trade.img
    //    #17..#20 at (394, 473) with the glow windowcommon #58 at (387, 466); arrow #21 at (215, 478)
    //  Not drawn (NOT FOUND or not ported): the character head render, the job-name and guild lines, the gold "balloon" (NinePatch #39 with a
    //  억 / 만 unit string), the Waiting / RegisterNoti / Ok effect ANIs, the recent-acquaintance warning, the centre status line, (339, 85).
    //  Captions: msg ids 0x9cfd / 0x9c4c / 0x5399 / 0x9c4d are in the encrypted dstr.dat: "등록 완료" / "거래" / "취소" / "아이템 거래" here
    //  ("취소" = table 20 common_07, "아이템 거래" = traderesult.xui TitleString, the other two own text, 미확인). The fee preview uses the
    //  result window's rule (RaidGoldShop.TradeFee: 0 up to 1,000,000, then 3 %).
    //  Result: ui/trade/traderesult.xui (ItemTradeResultWindowVer2): what was received, 거래 금액 / 수수료 / 받은 금액.
    public sealed partial class RaidDemoApp
    {
        const int TradePhaseSent = 1, TradePhaseReceived = 2, TradePhaseOpen = 3, TradePhaseDone = 4, TradePhaseCancelled = 5;
        int tradePhase, tradePending;
        long tradeId;
        float tradePendingAt;
        TradeSide tradeMe, tradePartner;
        S_Trade tradeResult;
        bool tradeGoldPrompt, tradeResultOpen;
        int tradeShownSig = int.MinValue, tradeResultSig = int.MinValue;
        bool TradeBusy => tradePending != 0 && Time.unscaledTime - tradePendingAt < 5f;

        GameObject uiTradeRoot;
        RectTransform uiTradeWindow, uiTradeRootRect;
        readonly Text[] uiTradeLevel = new Text[2], uiTradeName = new Text[2], uiTradeGold = new Text[2];
        readonly RawImage[,] uiTradeIcon = new RawImage[2, 9];
        readonly Text[,] uiTradeItemName = new Text[2, 9], uiTradeItemCount = new Text[2, 9];
        GameObject uiTradeCurtain, uiTradeRegOverlayP, uiTradeRegOverlayM, uiTradeOkOverlayP, uiTradeOkOverlayM;
        UiButton uiTradeRegister, uiTradeConfirm, uiTradeCancel, uiTradeGoldButton;
        Text uiTradeFee;
        GameObject uiTradeAskRoot;
        Text uiTradeAskText;
        GameObject uiTradeGoldRoot;
        InputField uiTradeGoldInput;
        GameObject uiTradeResultRoot;
        XuiView uiTradeResultView;
        RectTransform uiTradeResultIcons;
        const float TradeRootX = 26, TradeRootY = 84, TradeRootW = 460, TradeRootH = 497;

        // ---- requests ----
        void TradeSend(C_Trade q)
        {
            if (net?.Dawn == null)
            {
                return;
            }

            q.RequestId = ++gtRequestSeq;
            tradePending = q.RequestId;
            tradePendingAt = Time.unscaledTime;

            if (q.TradeId == 0)
            {
                q.TradeId = tradeId;
            }

            net.Dawn.SendFlow(q);
        }

        void TradeRequest(int objectId, string name)
        {
            if (!TradeAllowed || TradeBusy)
            {
                return;
            }

            tradeResultOpen = false;
            TradeSend(new C_Trade { Action = 1, TargetObjectId = objectId, TradeId = 0 });
            FlowRecord("TradeRequest to=" + objectId);
        }

        void TradePut(ItemInfo item)
        {
            if (item == null || TradeBusy || tradeMe == null || tradeMe.State != 0)
            {
                return;
            }

            TradeSend(new C_Trade { Action = 5, ItemDbId = item.ItemDbId, Count = 0, Cell = -1 });
        }

        void TradeLocalReset()
        {
            tradePhase = 0;
            tradeId = 0;
            tradeMe = tradePartner = null;
            tradeGoldPrompt = false;
            tradeShownSig = int.MinValue;
        }

        void OnTradeReply(S_Trade s)
        {
            if (s.RequestId != 0 && s.RequestId == tradePending)
            {
                tradePending = 0;
            }

            bool push = s.Result == "Push";

            if (!push && s.Result != "Ok")
            {
                GtShowResult(s.Result);
            }

            if (s.Phase == 0)
            { // an answer without a view: a cancel / decline of mine went through, or a refusal before any trade
                if (s.Result == "Ok" && (s.Action == 3 || s.Action == 4))
                {
                    TradeLocalReset();
                }

                FlowRecord("TradeReply action=" + s.Action + " result=" + s.Result);
                return;
            }

            int before = tradePhase;
            tradeId = s.TradeId;
            tradePhase = s.Phase;
            tradeMe = s.Me;
            tradePartner = s.Partner;
            tradeShownSig = int.MinValue;
            string partner = s.Partner != null ? s.Partner.Name : "";

            switch (s.Phase)
            {
                case TradePhaseSent:
                    if (before != TradePhaseSent)
                    {
                        ShowFlowNotice(partner + "님에게 거래를 신청했습니다.");
                    }

                    break; // own text (미확인)
                case TradePhaseOpen:
                    if (before != TradePhaseOpen)
                    {
                        inventoryWindow = true;
                        FlowRecord("TradeOpen with=" + partner);
                    }
                    break; // the original opens the inventory beside it
                case TradePhaseDone:
                    tradeResult = s;
                    tradeResultOpen = true;
                    tradeResultSig = int.MinValue;
                    vmGold = s.InventoryGold;
                    tradeMe = tradePartner = null;
                    tradeGoldPrompt = false;
                    break;
                case TradePhaseCancelled:
                    {
                        string why = s.Reason ?? "";
                        string line = why == "Declined"
                            ? "거래 신청이 거절되었습니다."
                            : why.StartsWith("Failed:")
                                ? GtResultText(why.Substring(7)) ?? "거래에 실패했습니다."
                                : "거래가 취소되었습니다."; // own text (미확인)
                        ShowFlowNotice(line);
                        TradeLocalReset();
                        break;
                    }
            }

            FlowRecord("TradeReply action=" + s.Action + " result=" + s.Result + " phase=" + s.Phase + " me=" + (s.Me != null
                ? s.Me.State
                : -1) + " partner=" + (s.Partner != null
                ? s.Partner.State
                : -1) +
             (s.Phase == TradePhaseDone
                 ? " received=" + s.ReceivedGold + " fee=" + s.Fee + " gold=" + s.InventoryGold
                 : "") + (s.Reason.Length > 0 ? " reason=" + s.Reason : ""));
        }

        // ---- windows ----
        void HideUiTrade()
        {
            if (uiTradeRoot != null && uiTradeRoot.activeSelf)
            {
                uiTradeRoot.SetActive(false);
            }

            if (uiTradeAskRoot != null && uiTradeAskRoot.activeSelf)
            {
                uiTradeAskRoot.SetActive(false);
            }

            if (uiTradeResultRoot != null && uiTradeResultRoot.activeSelf)
            {
                uiTradeResultRoot.SetActive(false);
            }
        }

        void UpdateUiTrade()
        {
            if (!TradeAllowed)
            {
                HideUiTrade();
                return;
            }

            bool open = tradePhase == TradePhaseOpen,
                ask = tradePhase == TradePhaseReceived,
                result = tradeResultOpen
                && tradeResult != null;

            if (!open && !ask && !result)
            {
                HideUiTrade();
                return;
            }

            if (uiTradeRoot == null && !BuildUiTrade())
            {
                return;
            }

            if (uiTradeRoot.activeSelf != open)
            {
                uiTradeRoot.SetActive(open);

                if (open)
                {
                    UiWindowAnim.Attach(uiTradeWindow.gameObject).Open();
                }
            }

            if (uiTradeAskRoot.activeSelf != ask)
            {
                uiTradeAskRoot.SetActive(ask);
            }

            if (uiTradeResultRoot != null && uiTradeResultRoot.activeSelf != result)
            {
                uiTradeResultRoot.SetActive(result);
            }

            if (ask)
            {
                uiTradeAskRoot.transform.SetAsLastSibling();
                uiTradeAskText.text = (tradePartner != null ? tradePartner.Name : "") + "님이 거래를 신청했습니다.";
            } // own text (미확인)
            if (open)
            {
                RefreshUiTrade();
            }

            if (result)
            {
                RefreshTradeResult();
            }

            bool gp = open && tradeGoldPrompt;

            if (uiTradeGoldRoot.activeSelf != gp)
            {
                uiTradeGoldRoot.SetActive(gp);
            }

            if (gp)
            {
                uiTradeGoldRoot.transform.SetAsLastSibling();

                if (uiTradeGoldInput.isFocused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                {
                    TradeGoldConfirm();
                }
            }
        }

        bool BuildUiTrade()
        {
            if (!GtEnsureAtlas())
            {
                return false;
            }

            var ui = UiLayers;
            var f = gtF;
            uiTradeRoot = new GameObject("Trade (CNRDItemTradeWindow)", typeof(RectTransform));
            var hostRect = (RectTransform)uiTradeRoot.transform;
            hostRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(hostRect);
            // POPUPWINDOW chrome around the root (the frame style that sets the root pad is NOT FOUND: 460 x 497 inferred)
            uiTradeWindow = f.Node(hostRect, "TradeWindow", TradeRootX - 6, TradeRootY - 24, TradeRootW + 12, TradeRootH + 30);
            var block = uiTradeWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(uiTradeWindow, TradeRootW + 12, TradeRootH + 30, "frame");
            var title = f.Text(uiTradeWindow, "title", 0, 8, TradeRootW + 12, 14, 12, GtBeige, true, 1);
            title.text = "아이템 거래"; // traderesult.xui TitleString (0x9c4d unresolved)
            var r = uiTradeRootRect = f.Node(uiTradeWindow, "root", 6, 24, TradeRootW, TradeRootH);
            f.Frame(r, "board #0", GtTrade + 0, 4, 15);

            for (int s = 0; s < 2; s++)
            { // s 0 = me (right), 1 = partner (left)
                float dx = s == 0 ? 234 : 0;
                f.Frame(r, "portrait #15", GtTrade + 15, 9 + dx, 19);
                uiTradeLevel[s] = f.Text(r, "level", 42 + dx, 22, 40, 12, 11, Color.white, false, 0);
                uiTradeName[s] = f.Text(r, "name", 82 + dx, 22, 120, 12, 11, Color.white, false, 0);
                f.Frame(r, "profile_icon #53", "interface2/profile/profile_icon.img#53", 42 + dx, 34);
                uiTradeGold[s] = f.Text(r, "gold", (s == 0 ? 335 : 98), 60, 105, 12, 11, Color.white, false, 2);
                float cx = s == 0 ? 248 : 14;

                for (int k = 0; k < 9; k++)
                {
                    float y = 106 + 39 * k;
                    f.Frame(r, "cell #57", GtW + 57, cx - 1, y - 1);
                    var icon = GtRaw(r, "item", cx, y, 28, 28);
                    uiTradeIcon[s, k] = icon;
                    uiTradeItemName[s, k] = f.Text(r, "item name", cx + 35, y + 2, 158, 12, 11, Color.white, false, 0);
                    uiTradeItemName[s, k].horizontalOverflow = HorizontalWrapMode.Wrap;
                    uiTradeItemCount[s, k] = f.Text(r, "item count", cx + 35, y + 18, 120, 12, 11, GtLabel, false, 0);

                    if (s == 0)
                    {
                        var slot = icon.gameObject.AddComponent<UiSlot>();
                        slot.Index = k;
                        slot.Clicked = (cell, btn, n) =>
                        {
                            if ((btn == 1 || n == 2)
                            && tradeMe != null
                            && tradeMe.State == 0
                            && !TradeBusy
                            && tradeMe.Items.Any(i => i.Cell == cell))
                            {
                                TradeSend(new C_Trade { Action = 6, Cell = cell });
                            }
                        };
                    }
                }
            }

            uiTradeCurtain = f.Node(r, "curtain", 0, 0, 1, 1).gameObject;
            f.Frame(uiTradeCurtain.transform, "curtain #32", GtTrade + 32, 5, 43);
            f.Frame(uiTradeCurtain.transform, "registering #25", GtTrade + 25, 13, 145);
            uiTradeRegOverlayP = f.Frame(r, "registered #1", GtTrade + 1, 4, 15).gameObject;
            uiTradeRegOverlayM = f.Frame(r, "registered #2", GtTrade + 2, 221, 15).gameObject;
            uiTradeOkOverlayP = f.Frame(r, "trade #27", GtTrade + 27, 4, 15).gameObject;
            uiTradeOkOverlayM = f.Frame(r, "trade #28", GtTrade + 28, 221, 15).gameObject;
            uiTradeGoldButton = f.Button(
                r,
                "gold button",
                346,
                54,
                23,
                23,
                "interface/newiteminventory.img#7",
                "interface/newiteminventory.img#8",
                "interface/newiteminventory.img#9",
                "interface/newiteminventory.img#10",
                Vector2.zero);
            uiTradeGoldButton.Clicked = () =>
            {
                if (tradeMe != null && tradeMe.State == 0)
                {
                    tradeGoldPrompt = true;
                    uiTradeGoldInput.text = tradeMe.Gold > 0
                    ? tradeMe.Gold.ToString()
                    : "";
                    uiTradeGoldInput.ActivateInputField();
                }
            };
            var feeLabel = f.Text(r, "fee label", 248, 458, 80, 12, 11, GtLabel, false, 0);
            feeLabel.text = "수수료:"; // traderesult.xui tradeFeeLabel
            uiTradeFee = f.Text(r, "fee", 339, 458, 105, 12, 11, Color.white, false, 2);
            uiTradeRegister = GtCommonButton(r, "register (0x9cfd)", 159, 473, "등록 완료");
            uiTradeRegister.Clicked = () =>
            {
                if (!TradeBusy)
                {
                    TradeSend(new C_Trade { Action = 8 });
                }
            };
            uiTradeConfirm = GtCommonButton(r, "trade (0x9c4c)", 242, 473, "거래");
            uiTradeConfirm.Clicked = () =>
            {
                if (!TradeBusy)
                {
                    TradeSend(new C_Trade { Action = 9 });
                }
            };
            f.Frame(r, "arrow #21", GtTrade + 21, 215, 478);
            f.Frame(r, "cancel glow #58", GtW + 58, 387, 466);
            uiTradeCancel = f.Button(
                r,
                "cancel (0x5399)",
                394,
                473,
                56,
                23,
                GtTrade + 17,
                GtTrade + 18,
                GtTrade + 19,
                GtTrade + 20,
                Vector2.zero);
            var ct = f.Text(uiTradeCancel.transform, "name", 0, 0, 56, 23, 11, Color.white, false, 1);
            ct.alignment = TextAnchor.MiddleCenter;
            ct.text = "취소"; // common_07
            uiTradeCancel.Label = ct;
            uiTradeCancel.LabelUp = uiTradeCancel.LabelOver = uiTradeCancel.LabelDown = Color.white;
            uiTradeCancel.Refresh();
            uiTradeCancel.Clicked = () => TradeSend(new C_Trade { Action = 4 });
            BuildTradeGoldPrompt(hostRect, ui);
            BuildTradeAsk(ui);
            BuildTradeResult(ui);
            ui.Adopt(uiTradeRoot, UiLayer.Window);
            FlowRecord("UiTradeBuilt");
            return true;
        }

        void RefreshUiTrade()
        {
            int sig = (tradeMe != null ? tradeMe.GetHashCode() : 0) * 31 + (tradePartner != null
                ? tradePartner.GetHashCode()
                : 0) + (TradeBusy ? 7 : 0);

            if (sig == tradeShownSig)
            {
                return;
            }

            tradeShownSig = sig;
            var sides = new[] { tradeMe, tradePartner };

            for (int s = 0; s < 2; s++)
            {
                var side = sides[s];
                uiTradeLevel[s].text = side != null ? "Lv." + side.Level : "";
                uiTradeName[s].text = side != null ? side.Name : "";
                bool shown = side != null && (s == 0 || side.State == 5 || side.State == 1);
                uiTradeGold[s].text = shown ? side.Gold.ToString("N0") : "";
                uiTradeGold[s].color = shown && side.Gold >= 100000000
                    ? new Color32(255, 180, 60, 255)
                    : Color.white; // other colour from 100,000,000 (colour values unresolved)
                for (int k = 0; k < 9; k++)
                {
                    var it = shown ? side.Items.FirstOrDefault(i => i.Cell == k) : null;
                    var tex = it != null
                        ? PiItemIcon(new ItemInfo
                        {
                            TemplateId = it.TemplateId,
                            IconPath = it.IconPath ?? "",
                            Count = it.Count,
                            Reinforcement = it.Reinforcement
                        })
                        : null;
                    uiTradeIcon[s, k].texture = tex;
                    uiTradeIcon[s, k].color = tex != null ? Color.white : Color.clear;
                    uiTradeItemName[s, k].text = it != null
                        ? (it.Reinforcement > 0 ? "+" + it.Reinforcement + " " : "") + it.DisplayName
                        : "";
                    uiTradeItemCount[s, k].text = it != null && it.Reinforcement == 0
                        ? it.Count + "개"
                        : ""; // count line msg 0x9cf8 unresolved
                }
            }

            int me = tradeMe != null ? tradeMe.State : 0, other = tradePartner != null ? tradePartner.State : 0;
            uiTradeCurtain.SetActive(other != 5 && other != 1);
            uiTradeRegOverlayP.SetActive(other == 5);
            uiTradeOkOverlayP.SetActive(other == 1);
            uiTradeRegOverlayM.SetActive(me == 5);
            uiTradeOkOverlayM.SetActive(me == 1);
            uiTradeRegister.gameObject.SetActive(me == 0);
            uiTradeConfirm.gameObject.SetActive(me != 0);
            uiTradeConfirm.Interactable = me == 5 && (other == 5 || other == 1) && !TradeBusy;
            uiTradeGoldButton.Interactable = me == 0 && !TradeBusy;
            uiTradeFee.text = tradeMe != null ? RaidGoldShop.TradeFee(tradeMe.Gold).ToString("N0") : "0";
        }

        void BuildTradeGoldPrompt(RectTransform host, UiManager ui)
        {
            var f = gtF;
            uiTradeGoldRoot = f.Node(host, "Trade gold amount", TradeRootX + 250, TradeRootY + 70, 200, 96).gameObject;
            var w = (RectTransform)uiTradeGoldRoot.transform;
            var block = uiTradeGoldRoot.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(w, 200, 96, "frame");
            var t = f.Text(w, "title", 0, 10, 200, 14, 12, GtBeige, true, 1);
            t.text = "거래 금액"; // traderesult.xui tradeGoldLabel without the colon
            uiTradeGoldInput = GtInput(w, "amount", 20, 32, 160, 20, 10, InputField.CharacterValidation.Integer);
            var ok = GtCommonButton(w, "ok", 42, 62, "확인");
            var cancel = GtCommonButton(w, "cancel", 102, 62, "취소");
            ok.Clicked = TradeGoldConfirm;
            cancel.Clicked = () => tradeGoldPrompt = false;
            uiTradeGoldRoot.SetActive(false);
        }

        void TradeGoldConfirm()
        {
            long gold;

            if (long.TryParse(uiTradeGoldInput.text, out gold) && gold >= 0 && !TradeBusy)
            {
                TradeSend(new C_Trade { Action = 7, Gold = gold });
            }

            tradeGoldPrompt = false;
        }

        // incoming request: POPUPWINDOW chrome + line + 확인 / 취소 (the original RequestTradeWIndow layout is not traced: own arrangement, 미확인)
        void BuildTradeAsk(UiManager ui)
        {
            var f = gtF;
            uiTradeAskRoot = new GameObject("Trade request", typeof(RectTransform));
            var host = (RectTransform)uiTradeAskRoot.transform;
            host.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(host);
            var w = f.Node(host, "window", 530, 300, 220, 96);
            var block = w.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(w, 220, 96, "frame");
            var title = f.Text(w, "title", 0, 8, 220, 14, 12, GtBeige, true, 1);
            title.text = "거래 신청"; // <20::TradeSelectServerWindow_0>
            uiTradeAskText = f.Text(w, "line", 10, 32, 200, 24, 11, Color.white, false, 1);
            uiTradeAskText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var ok = GtCommonButton(w, "accept", 52, 62, "확인");
            var no = GtCommonButton(w, "decline", 112, 62, "취소");
            ok.Clicked = () =>
            {
                if (!TradeBusy)
                {
                    TradeSend(new C_Trade { Action = 2 });
                }
            };
            no.Clicked = () =>
            {
                if (!TradeBusy)
                {
                    TradeSend(new C_Trade { Action = 3 });
                }
            };
            uiTradeAskRoot.SetActive(false);
            ui.Adopt(uiTradeAskRoot, UiLayer.Window);
        }

        // ---- result (ui/trade/traderesult.xui) ----
        void BuildTradeResult(UiManager ui)
        {
            var f = gtF;
            var layout = gtAtlas.Layout("ui/trade/traderesult.xui");

            if (layout == null)
            {
                return;
            }

            uiTradeResultRoot = new GameObject("Trade result (TradeResult.xui)", typeof(RectTransform));
            var host = (RectTransform)uiTradeResultRoot.transform;
            host.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(host);
            var n0 = layout.Nodes[0];
            var w = f.Node(host, "TradeResult", 500, 180, n0.w, n0.h + 22);
            var block = w.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(w, n0.w, n0.h + 22, "frame");
            var title = f.Text(w, "title", 0, 8, n0.w, 14, 12, GtBeige, true, 1);
            title.text = layout.Attr(0, "TitleString", "아이템 거래");
            var body = f.Node(w, "body", 0, 22, n0.w, n0.h);
            uiTradeResultView = XuiBuilder.Build(f, layout, body);
            var okButton = uiTradeResultView.Button("1");

            if (okButton != null)
            {
                okButton.Clicked = () => tradeResultOpen = false;
            }

            uiTradeResultIcons = f.Node(
                body,
                "received (iconPosDummy 21, 72)",
                21,
                72,
                240,
                130); // 7 per row, 34 px pitch: own arrangement (미확인)
            uiTradeResultRoot.SetActive(false);
            ui.Adopt(uiTradeResultRoot, UiLayer.Window);
        }

        void RefreshTradeResult()
        {
            if (uiTradeResultView == null || tradeResult == null)
            {
                return;
            }

            int sig = tradeResult.GetHashCode();

            if (sig == tradeResultSig)
            {
                return;
            }

            tradeResultSig = sig;
            uiTradeResultRoot.transform.SetAsLastSibling();
            var p = tradeResult.Partner;
            var v = uiTradeResultView;
            var lv = v.Text("4");

            if (lv != null)
            {
                lv.text = p != null ? "Lv." + p.Level : "";
            }

            var who = v.Text("5");

            if (who != null)
            {
                who.text = (p != null ? p.Name : "") + "님에게 받은 것들"; // the xui sample line's own wording
            }

            long gross = p != null ? p.Gold : 0;
            var g = v.Text("tradeGold");

            if (g != null)
            {
                g.text = gross.ToString("N0");
            }

            var fee = v.Text("tradeFee");

            if (fee != null)
            {
                fee.text = tradeResult.Fee.ToString("N0");
            }

            var got = v.Text("resultGold");

            if (got != null)
            {
                got.text = tradeResult.ReceivedGold.ToString("N0");
            }

            for (int i = uiTradeResultIcons.childCount - 1; i >= 0; i--)
            {
                Destroy(uiTradeResultIcons.GetChild(i).gameObject);
            }

            int k = 0;

            if (p != null)
            {
                foreach (var it in p.Items.OrderBy(x => x.Cell))
                {
                    float x = k % 7 * 34, y = k / 7 * 34;
                    k++;
                    gtF.Frame(uiTradeResultIcons, "cell", GtW + 57, x - 1, y - 1);
                    var icon = GtRaw(uiTradeResultIcons, "item", x, y, 28, 28);
                    icon.raycastTarget = false;
                    var tex = PiItemIcon(new ItemInfo { TemplateId = it.TemplateId, IconPath = it.IconPath ?? "" });
                    icon.texture = tex;
                    icon.color = tex != null ? Color.white : Color.clear;
                    var n = gtF.Text(icon.rectTransform, "count", 0, 16, 27, 12, 10, Color.white, true, 2);
                    n.text = it.Reinforcement > 0 ? "+" + it.Reinforcement : it.Count > 1 ? it.Count.ToString() : "";
                }
            }
        }
    }
}
