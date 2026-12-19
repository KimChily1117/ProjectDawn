using System;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        GameObject auctionRoot;
        bool auctionOpen, auctionMine;
        int auctionPage, auctionPending;
        float auctionDeadline;
        InputField auctionSearch, auctionPrice, auctionQuantity;
        Text auctionNotice, auctionSelected, auctionPageText, auctionConfirmText;
        UiButton auctionNext, auctionPrev;
        readonly Text[] auctionNames = new Text[7], auctionValues = new Text[7];
        readonly UiButton[] auctionActions = new UiButton[7];
        ItemInfo auctionSelection;
        GameObject auctionConfirm;
        C_Auction auctionDraft;

        void ToggleAuction()
        {
            if (auctionOpen) { CloseAuction(); return; }
            if (!GtTownReady || tradePhase != 0 || shopOpen || !GtEnsureAtlas())
            {
                ShowFlowNotice("마을에서 상점과 거래창을 닫고 이용하세요.");
                return;
            }
            EnsureGoldTradeTick();
            if (auctionRoot == null) BuildAuction();
            auctionOpen = true;
            auctionRoot.SetActive(true);
            auctionRoot.transform.SetAsLastSibling();
            auctionSearch.text = "";
            auctionNotice.text = "등록 기간은 24시간입니다. 구매는 묶음 단위입니다.\n구매·유찰·취소 물품은 우편함에서 15일 안에 받으세요.";
            ClearAuctionSlot();
            AuctionList(false, 0);
        }

        void CloseAuction()
        {
            auctionOpen = false;
            auctionPending = 0;
            auctionSelection = null;
            auctionDraft = null;
            if (auctionRoot != null) auctionRoot.SetActive(false);
            if (auctionConfirm != null) auctionConfirm.SetActive(false);
        }

        void ClearAuctionSlot()
        {
            auctionSelection = null;
            auctionSelected.text = "판매 등록  ·  인벤토리에서 아이템을 우클릭하세요.";
            auctionQuantity.text = "1";
            auctionPrice.text = "";
        }

        bool AuctionTakesItem(ItemInfo item)
        {
            if (!auctionOpen) return false;
            if (auctionPending != 0 || auctionDraft != null) return true;
            if (!RaidGoldShop.TradeableAttach(item.TemplateId))
            {
                ClearAuctionSlot();
                auctionNotice.text = "거래할 수 없는 아이템입니다.";
                return true;
            }
            auctionSelection = item;
            auctionSelected.text = "판매 등록   " + PiItemName(item) + "   (보유 " + item.Count.ToString("N0") + "개)";
            auctionQuantity.text = "1";
            auctionPrice.text = "";
            auctionPrice.ActivateInputField();
            return true;
        }

        void AuctionSend(C_Auction q)
        {
            if (!auctionOpen || !GtTownReady || auctionPending != 0) return;
            auctionPending = q.RequestId = ++gtRequestSeq;
            auctionDeadline = Time.unscaledTime + 8;
            net.Dawn.SendFlow(q);
        }

        void AuctionList(bool mine, int page)
        {
            if (auctionPending != 0 || auctionDraft != null) return;
            auctionMine = mine;
            auctionPage = page;
            auctionNext.Interactable = auctionPrev.Interactable = false;
            for (int i = 0; i < auctionNames.Length; i++)
            {
                auctionNames[i].text = auctionValues[i].text = "";
                auctionActions[i].gameObject.SetActive(false);
            }
            auctionPageText.text = "조회 중";
            AuctionSend(new C_Auction { Action = mine ? 1 : 0, Query = mine ? "" : auctionSearch.text.Trim(), Page = page });
        }

        void ConfirmAuction(C_Auction q, string detail)
        {
            if (auctionPending != 0 || auctionDraft != null) return;
            auctionDraft = q;
            auctionConfirmText.text = detail;
            auctionConfirm.SetActive(true);
        }

        void RegisterAuction()
        {
            var item = auctionSelection;
            if (item == null) { auctionNotice.text = "등록할 아이템을 우클릭하세요."; return; }
            if (!int.TryParse(auctionQuantity.text, out int n) || n <= 0 || n > item.Count ||
                !long.TryParse(auctionPrice.text, out long price) || price <= 0 || price > vmGoldLimit / n)
            {
                auctionNotice.text = "보유 수량과 골드 한도 내에서 수량과 개당 가격을 입력하세요.";
                return;
            }
            long total = n * price;
            ConfirmAuction(new C_Auction { Action = 2, ItemDbId = item.ItemDbId, Quantity = n, UnitPrice = price,
                Nonce = Guid.NewGuid().ToString("N") },
                $"{PiItemName(item)} × {n:N0}   |   24시간 등록\n총 {total:N0} 골드   ·   판매 수수료 {RaidGoldShop.TradeFee(total):N0} 골드");
        }

        void AuctionReply(S_Auction s)
        {
            if (!auctionOpen || s.RequestId != auctionPending) return;
            auctionPending = 0;
            if (s.Result != "Ok")
            {
                auctionNotice.text = AuctionError(s.Result);
                if (s.Action < 2) auctionPageText.text = "조회 실패";
                else AuctionList(auctionMine, auctionPage);
                return;
            }
            if (s.Action >= 2)
            {
                auctionNotice.text = s.Action == 2 ? "24시간 동안 판매합니다. 유찰되면 우편으로 돌려드립니다." : s.Action == 3 ? "구매 물품을 우편으로 보냈습니다." : "처리 완료 · 반환 물품은 우편함에서 받으세요.";
                ClearAuctionSlot();
                AuctionList(s.Action != 3, 0);
                return;
            }
            if (s.Rows.Count == 0 && auctionPage > 0) { AuctionList(auctionMine, auctionPage - 1); return; }
            auctionPageText.text = (auctionMine ? "내 등록" : "전체") + "  " + (auctionPage + 1);
            auctionPrev.Interactable = auctionPage > 0;
            auctionNext.Interactable = s.More;
            if (s.Rows.Count == 0) auctionNames[0].text = auctionMine ? "이 캐릭터로 등록한 물품이 없습니다." : "매물 없음 · 유찰 물품은 우편함에서 수령";
            for (int i = 0; i < s.Rows.Count && i < auctionNames.Length; i++)
            {
                var row = s.Rows[i];
                string name = (row.Reinforcement > 0 ? "+" + row.Reinforcement + " " : "") + row.ItemName;
                long total = row.UnitPrice * row.Quantity;
                bool sold = row.Status == "Sold", expired = row.Status == "Expired";
                string caption = auctionMine ? sold ? "정산" : expired ? "발송 중" : "취소" : row.Mine ? "내 매물" : "구매";
                string status = sold ? "판매 완료" : expired ? "유찰 · 우편 발송 중" :
                    DateTimeOffset.FromUnixTimeMilliseconds(row.ExpiresMs).LocalDateTime.ToString("MM/dd HH:mm") + " 만료";
                auctionNames[i].text = $"{name} × {row.Quantity:N0}";
                auctionValues[i].text = $"{status}     개당 {row.UnitPrice:N0} G     합계 {total:N0} G";
                auctionValues[i].color = expired ? new Color(1f, .72f, .34f) : GtBeige;
                var button = auctionActions[i];
                button.Label.text = caption;
                button.Interactable = !expired && (auctionMine || !row.Mine);
                button.gameObject.SetActive(true);
                bool mine = auctionMine;
                button.Clicked = () => ConfirmAuction(new C_Auction { Action = mine ? 4 : 3, ListingId = row.ListingId,
                    UnitPrice = row.UnitPrice, Quantity = row.Quantity },
                    $"{name} × {row.Quantity:N0}\n" + (sold ? $"수수료 제외 {total-row.Fee:N0} 골드 정산" :
                    expired ? "유찰 물품은 우편으로 발송됩니다." :
                    mine ? "판매를 취소하고 우편으로 돌려받을까요?" : $"총 {total:N0} 골드로 구매 · 우편 수령" +
                    (row.TemplateId == RaidGoldShop.RemyId ? "  ·  구매 후 계정귀속" : "")));
            }
        }

        static string AuctionError(string reason)
        {
            switch (reason)
            {
                case "NotTradeable": case "Equipped": return "거래할 수 없는 물품입니다.";
                case "InventoryFull": return "인벤토리에 빈칸이 필요합니다.";
                case "NotEnoughGold": return "보유 골드가 부족합니다.";
                case "GoldLimit": return "골드 한도를 초과합니다. 나중에 다시 정산하세요.";
                case "Unavailable": return "이미 거래가 끝났거나 만료된 매물입니다.";
                case "OwnListing": return "같은 계정의 물품은 구매할 수 없습니다.";
                case "Busy": return "거래 중에는 이용할 수 없습니다.";
                case "SaveFailed": return "경매장 서버에 연결할 수 없습니다.";
                case "Duplicate": return "이미 등록된 요청입니다.";
                default: return "물품과 수량, 가격을 확인하세요.";
            }
        }

        void BuildAuction()
        {
            var ui = UiLayers;
            auctionRoot = new GameObject("Auction", typeof(RectTransform));
            var host = (RectTransform)auctionRoot.transform;
            host.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(host);
            var w = gtF.Node(host, "AuctionWindow", 10, 49, 454, 456);
            var block = w.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(w, 454, 456, "frame");
            Text Label(Transform parent, string value, int x, int y, int width, int height, Color color)
            {
                var t = gtF.Text(parent, "label", x, y, width, height, 11, color, true, 0);
                t.alignment = TextAnchor.MiddleLeft;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.supportRichText = false;
                t.text = value;
                return t;
            }
            Label(w, "경매장    |    즉시 구매", 16, 7, 220, 23, GtBeige);
            GtCommonButton(w, "inventory", 322, 7, "가방").Clicked = () => ToggleOriginalInventory(false);
            GtCommonButton(w, "close", 383, 7, "닫기").Clicked = CloseAuction;
            Label(w, "아이템명", 16, 38, 53, 22, GtBeige);
            auctionSearch = GtInput(w, "query", 69, 38, 180, 22, 60, InputField.CharacterValidation.None);
            GtCommonButton(w, "find", 260, 37, "검색").Clicked = () => AuctionList(false, 0);
            GtCommonButton(w, "all", 322, 37, "전체").Clicked = () => { auctionSearch.text = ""; AuctionList(false, 0); };
            GtCommonButton(w, "own", 383, 37, "내 등록").Clicked = () => AuctionList(true, 0);
            for (int i = 0; i < auctionNames.Length; i++)
            {
                int y = 68 + 35 * i;
                gtF.Stretch(w, "row", GtNine + 83, 14, y, 426, 34, new Vector4(2,2,2,2));
                auctionNames[i] = Label(w, "", 22, y + 1, 350, 16, Color.white);
                auctionValues[i] = Label(w, "", 22, y + 16, 350, 16, GtBeige);
                auctionActions[i] = GtCommonButton(w, "action", 378, y + 5, "");
            }
            auctionPrev = GtCommonButton(w, "prev", 129, 316, "이전");
            auctionNext = GtCommonButton(w, "next", 267, 316, "다음");
            auctionPrev.Clicked = () => AuctionList(auctionMine, auctionPage - 1);
            auctionNext.Clicked = () => AuctionList(auctionMine, auctionPage + 1);
            auctionPageText = Label(w, "", 185, 316, 82, 24, GtBeige);
            auctionPageText.alignment = TextAnchor.MiddleCenter;
            auctionSelected = Label(w, "", 17, 345, 420, 23, GtBeige);
            Label(w, "수량", 17, 371, 34, 24, Color.white);
            auctionQuantity = GtInput(w, "quantity", 52, 371, 86, 22, 8, InputField.CharacterValidation.Integer);
            Label(w, "개당 가격", 153, 371, 60, 24, Color.white);
            auctionPrice = GtInput(w, "unit", 214, 371, 119, 22, 10, InputField.CharacterValidation.Integer);
            Label(w, "골드", 339, 371, 36, 24, GtBeige);
            GtCommonButton(w, "register", 383, 370, "등록").Clicked = RegisterAuction;
            auctionNotice = Label(w, "", 17, 400, 420, 42, GtBeige);
            var overlay = gtF.Node(w, "confirm", 0, 0, 454, 456);
            auctionConfirm = overlay.gameObject;
            var veil = overlay.gameObject.AddComponent<Image>();
            veil.material = ui.GraphicMaterial;
            veil.color = new Color(0,0,0,.65f);
            var box = gtF.Node(overlay, "dialog", 37, 164, 380, 116);
            GtFrame(box, 380, 116, "frame");
            auctionConfirmText = Label(box, "", 12, 12, 356, 55, Color.white);
            auctionConfirmText.alignment = TextAnchor.MiddleCenter;
            GtCommonButton(box, "accept", 128, 75, "확인").Clicked = () =>
            {
                var draft = auctionDraft;
                auctionDraft = null;
                auctionConfirm.SetActive(false);
                if (draft != null) AuctionSend(draft);
            };
            GtCommonButton(box, "cancel", 196, 75, "취소").Clicked = () =>
            {
                auctionDraft = null;
                auctionConfirm.SetActive(false);
            };
            auctionConfirm.SetActive(false);
            ui.Adopt(auctionRoot, UiLayer.Window);
        }
    }
}
