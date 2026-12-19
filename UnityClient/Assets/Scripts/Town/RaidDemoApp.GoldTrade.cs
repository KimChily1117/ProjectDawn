using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DnfRaidDemo
{
    // 2026-12-06 gold + Seria's NPC shop + 1:1 trade (Docs/architecture/gold-trade-20261206.md). This file: the shared state, the server replies
    //  (S_Gold / S_NpcShop / S_Trade), the late tick, Esc, the inventory right-click hook, the trade request on another player (right click in
    //  the public town area -> the original user popup menu row "거래 신청") and the QA step driver (PROJECT_DAWN_QA_GOLD).
    //  Windows: RaidDemoApp.UiShop.cs (ItemShop2.xui + MultiSellItemWindow.xui) and RaidDemoApp.UiTrade.cs (CNRDItemTradeWindow from the
    //  TradeService.cs, Session/ClientSession_GoldTrade.cs); the client only asks and shows the answers. vmGold (RaidDemoApp.VaultMail.cs) is the
    //  one carried-gold value every window reads (inventory 9304, vault, compose, shop, trade).
    public sealed partial class RaidDemoApp
    {
        UiAtlas gtAtlas;
        UiFactory gtF;
        GameObject gtTickHost;
        UiLateTick gtTick;
        int gtRequestSeq;
        const string GtAtlasKey = "UiGold/uigold";
        const string GtW = "interface/windowcommon.img#",
            GtNine = "interface/ninepatch_resource/ninepatch_resource.img#",
            GtTrade = "interface2/trade/trade.img#";
        static readonly Color GtBeige = new Color32(
            214,
            197,
            146,
            255),
            GtLabel = new Color32(160, 132, 75, 255),
            GtButtonText = new Color32(221, 197, 147, 255);
        bool GtTownReady => flowMode && AtTown && flowMe != null && net?.Dawn != null && !originalWindowsPreview;
        bool ShopAllowed => GtTownReady && !flowPublic; // Seria's room (private): the server's StorageReady rule
        bool TradeAllowed => GtTownReady && flowPublic;  // the public town area of the channel: the server's TradeReady rule

        bool GtEnsureAtlas()
        {
            if (gtF != null)
            {
                return true;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (gtAtlas == null)
            {
                gtAtlas = UiAtlas.Load(GtAtlasKey);
            }

            if (gtAtlas == null)
            {
                return false;
            }

            ui.EnsureEventSystem();
            gtF = new UiFactory(ui, gtAtlas);
            return true;
        }

        void EnsureGoldTradeTick()
        {
            if (gtTick != null)
            {
                return;
            }

            gtTickHost = new GameObject("GoldTradeTick");
            gtTickHost.transform.SetParent(transform, false);
            gtTick = gtTickHost.AddComponent<UiLateTick>();
            gtTick.Tick = UpdateGoldTrade;
        }

        void UpdateGoldTrade()
        {
            if (!ShopAllowed)
            {
                if (shopOpen)
                {
                    ShopClose();
                }

                HideUiShop();
            }

            if (!TradeAllowed && tradePhase != 0 && tradePhase != TradePhaseDone)
            {
                if (net?.Dawn != null)
                {
                    net.Dawn.SendFlow(new C_Trade { RequestId = ++gtRequestSeq, Action = 4, TradeId = tradeId });
                }

                TradeLocalReset();
                ShowFlowNotice("거래가 취소되었습니다.");
            } // left the public area: the server ends it for the partner too (own text, 미확인)
            if (!TradeAllowed)
            {
                HideUiTrade();
                gtMenuOpen = false;
            }

            if (TradeAllowed)
            {
                GtPlayerClick();
            }

            if (auctionOpen && (!GtTownReady || shopOpen || tradePhase != 0)) CloseAuction();
            if (auctionOpen && auctionPending != 0 && Time.unscaledTime > auctionDeadline)
            {
                auctionPending = 0;
                auctionNotice.text = "응답 지연 · 내 등록에서 처리 결과를 확인하세요.";
                auctionSelection = null;
            }
            GtQaStep();
            UpdateUiShop();
            UpdateUiTrade();
            UpdateGtMenu();
        }

        // Esc (RaidDemoApp.Options.cs, before the vault / mail windows): one window per press, the top one first
        bool GoldTradeEscape()
        {
            if (auctionOpen)
            {
                CloseAuction();
                return true;
            }
            if (gtMenuOpen)
            {
                gtMenuOpen = false;
                return true;
            }

            if (shopPrompt != 0)
            {
                shopPrompt = 0;
                return true;
            }

            if (multiSellOpen)
            {
                multiSellOpen = false;
                return true;
            }

            if (shopOpen)
            {
                ShopClose();
                return true;
            }

            if (tradeGoldPrompt)
            {
                tradeGoldPrompt = false;
                return true;
            }

            if (tradeResultOpen)
            {
                tradeResultOpen = false;
                return true;
            }

            if (tradePhase == TradePhaseReceived)
            {
                TradeSend(new C_Trade { Action = 3, TradeId = tradeId });
                return true;
            }

            if (tradePhase == TradePhaseSent || tradePhase == TradePhaseOpen)
            {
                TradeSend(new C_Trade { Action = 4, TradeId = tradeId });
                return true;
            }

            return false;
        }

        // inventory right click (RaidDemoApp.UiInventory.cs bag cells): sell while the shop is open, offer while the trade window is open
        bool GoldTradeTakesItem(ItemInfo item)
        {
            if (item == null)
            {
                return false;
            }

            if (shopOpen && ShopAllowed)
            {
                if (IsSupplyBox(item.TemplateId)) PiEquip(item);
                else ShopSellOne(item);
                return true;
            }

            if (tradePhase == TradePhaseOpen && TradeAllowed)
            {
                TradePut(item);
                return true;
            }

            return false;
        }

        // ---- packets ----
        bool GoldTradePacket(IMessage message)
        {
            EnsureGoldTradeTick();

            if (message is S_Auction auction)
            {
                AuctionReply(auction);
                return true;
            }
            if (message is S_Gold gold)
            {
                vmGold = gold.Gold;
                vmGoldLimit = gold.Limit;
                FlowRecord("Gold " + gold.Gold);
                return true;
            }

            if (message is S_NpcShop shop)
            {
                OnShopReply(shop);
                return true;
            }

            if (message is S_Trade trade)
            {
                OnTradeReply(trade);
                return true;
            }

            return false;
        }

        // Result codes -> the line shown (ShowFlowNotice). The original refusal texts are in the encrypted dstr.dat (not decoded): own text (미확인).
        static string GtResultText(string r)
        {
            switch (r)
            {
                case "Ok":
                case "Push":
                case "":
                case null:
                    return null;
                case "TownOnly":
                    return "이곳에서는 이용할 수 없습니다.";
                case "Funds":
                    return "골드가 부족합니다.";
                case "Material":
                    return "교환에 필요한 재료가 부족합니다.";
                case "GoldLimit":
                    return "소지할 수 있는 골드 한도를 넘습니다.";
                case "StarterClaimed":
                    return "스타터팩은 캐릭터당 한 번만 받을 수 있습니다.";
                case "StackLimit":
                    return "더 이상 가질 수 없는 아이템입니다.";
                case "InventoryFull":
                    return "인벤토리에 빈 칸이 없습니다.";
                case "ItemMissing":
                    return "아이템을 찾을 수 없습니다.";
                case "Equipped":
                    return "장착 중인 아이템입니다.";
                case "NotSellable":
                    return "판매할 수 없는 아이템입니다.";
                case "NotTradeable":
                    return "거래할 수 없는 아이템입니다.";
                case "Duplicate":
                    return null; // the same click twice: already done
                case "Busy":
                    return "상대가 이미 거래 중입니다.";
                case "Far":
                    return "상대가 근처에 없습니다.";
                case "NoTrade":
                    return "진행 중인 거래가 없습니다.";
                case "Locked":
                    return "등록을 마친 뒤에는 바꿀 수 없습니다.";
                case "Full":
                    return "더 이상 올릴 수 없습니다.";
                case "Unavailable":
                    return "상점 / 거래 기능을 사용할 수 없습니다. (DB 준비 안 됨)";
                case "SaveFailed":
                    return "잠시 후 다시 시도해 주세요.";
                case "Invalid":
                    return "요청을 처리할 수 없습니다.";
                default:
                    return "요청을 처리할 수 없습니다. (" + r + ")";
            }
        }

        void GtShowResult(string r)
        {
            var line = GtResultText(r);

            if (line != null)
            {
                ShowFlowNotice(line);
            }
        }

        // ---- trade request: right click another player in the public area -> the original user popup menu (popup_back #13 name, #0 / #14 rows,
        //  popup_icon_character #7 + "거래 신청" = <20::TradeSelectServerWindow_0>). The menu's other rows (whisper, party, ...) are not built.
        bool gtMenuOpen;
        int gtMenuTarget;
        string gtMenuName = "";
        Vector2 gtMenuAt;
        GameObject gtMenuRoot;
        RectTransform gtMenu;
        UnityEngine.UI.Text gtMenuNameText;
        UiButton gtMenuRow;

        void GtPlayerClick()
        {
            if (!Input.GetMouseButtonDown(1) || flowCamera == null || flowMe == null)
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            if (tradePhase != 0 && tradePhase != TradePhaseDone && tradePhase != TradePhaseCancelled)
            {
                return;
            }

            var target = GtPlayerAt(Input.mousePosition);

            if (target == null)
            {
                return;
            }

            GtOpenMenu(target.ObjectId, target.Name, Input.mousePosition);
        }

        // the name tag / body box of DrawFlowPeople (RaidDemoApp.Flow.cs): feet at the position, body up to 155 x zoom (virtual 1280 x 800)
        ObjectInfo GtPlayerAt(Vector2 mouse)
        {
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            float ox = (Screen.width - 1280 * scale) * .5f, oy = (Screen.height - 800 * scale) * .5f;
            float zoom = FlowTownZoom;
            var m = new Vector2((mouse.x - ox) / scale, (Screen.height - mouse.y - oy) / scale);

            foreach (var p in flowPeople.Values)
            {
                if (p.PosInfo == null || p.ObjectId == flowMe.ObjectId)
                {
                    continue;
                }

                var w = flowCamera.WorldToScreenPoint(new Vector3(p.PosInfo.PosX, p.PosInfo.PosY, 0));
                var at = new Vector2((w.x - ox) / scale, (Screen.height - w.y - oy) / scale);

                if (m.x >= at.x - 32 * zoom && m.x <= at.x + 32 * zoom && m.y >= at.y - 160 * zoom && m.y <= at.y + 6)
                {
                    return p;
                }
            }

            return null;
        }

        void GtOpenMenu(int objectId, string name, Vector2 screen)
        {
            if (!GtEnsureAtlas())
            {
                return;
            }

            gtMenuTarget = objectId;
            gtMenuName = name ?? "";
            gtMenuOpen = true;
            gtMenuAt = screen;

            if (gtMenuRoot == null)
            {
                BuildGtMenu();
            }

            var root = (RectTransform)gtMenuRoot.transform;
            Vector2 local;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, UiLayers.LayerCamera(UiLayer.Window), out local))
            {
                var size = root.rect.size;
                float x = local.x + size.x * .5f + 4, y = size.y * .5f - local.y;
                gtMenu.anchoredPosition = new Vector2(Mathf.Min(x, size.x - 104), -Mathf.Min(y, size.y - 46));
            }

            gtMenuNameText.text = gtMenuName;
            FlowRecord("TradeMenu target=" + objectId);
        }

        void BuildGtMenu()
        {
            var f = gtF;
            var ui = UiLayers;
            gtMenuRoot = new GameObject("User popup menu (trade)", typeof(RectTransform));
            var host = (RectTransform)gtMenuRoot.transform;
            host.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(host);
            gtMenu = f.Node(host, "menu", 0, 0, 100, 42);
            f.Stretch(gtMenu, "head", "interface2/popup_menu/popup_back.img#13", 0, 0, 100, 21);
            gtMenuNameText = f.Text(gtMenu, "name", 4, 0, 92, 21, 12, Color.white, true, 1);
            gtMenuNameText.alignment = TextAnchor.MiddleCenter;
            gtMenuRow = f.Button(
                gtMenu,
                "거래 신청",
                0,
                21,
                100,
                21,
                "interface2/popup_menu/popup_back.img#0",
                "interface2/popup_menu/popup_back.img#14",
                "interface2/popup_menu/popup_back.img#14",
                "interface2/popup_menu/popup_back.img#0",
                Vector2.zero);
            f.Frame(gtMenuRow.transform, "icon", "interface2/popup_menu/popup_icon_character.img#7", 3, 1);
            var t = f.Text(gtMenuRow.transform, "caption", 24, 0, 74, 21, 12, GtBeige, false, 0);
            t.alignment = TextAnchor.MiddleLeft;
            t.text = "거래 신청"; // <20::TradeSelectServerWindow_0>
            gtMenuRow.Label = t;
            gtMenuRow.LabelUp = GtBeige;
            gtMenuRow.LabelOver = gtMenuRow.LabelDown = Color.white;
            gtMenuRow.Refresh();
            gtMenuRow.Clicked = () =>
            {
                gtMenuOpen = false;
                TradeRequest(gtMenuTarget, gtMenuName);
            };
            gtMenuRoot.SetActive(false);
            ui.Adopt(gtMenuRoot, UiLayer.Window);
        }

        void UpdateGtMenu()
        {
            if (gtMenuRoot == null)
            {
                return;
            }

            if (gtMenuOpen
                && Input.GetMouseButtonDown(0)
                && !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                gtMenuOpen = false;
            }

            if (gtMenuRoot.activeSelf != gtMenuOpen)
            {
                gtMenuRoot.SetActive(gtMenuOpen);
            }

            if (gtMenuOpen)
            {
                gtMenuRoot.transform.SetAsLastSibling();
            }
        }

        // ---- QA step driver (off unless PROJECT_DAWN_QA_GOLD is set) ----
        //  steps separated by ';', each runs after the previous reply (or the step's wait):
        //   shop | shop_tab:<k> | buy:<tab>:<slot>:<n> | sell:<n-th bag item> | sell_template:<id> | multisell | multisell_all | multisell_sell |
        //   inventory | close | trade_request:<name> | await_trade | accept | decline | put:<n-th bag item> | put_template:<id> | gold:<n> |
        //   put_untradeable | register | trade | await_open | await_registered | await_done | cancel | esc | wait:<s> | shot:<name> | hold:<s>
        //  PROJECT_DAWN_QA_GOLD_PUBLIC=1 makes the auto flow walk to the public area first (trade QA); otherwise it stays in Seria's room (shop QA).
        static readonly string QaGoldSteps = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_GOLD");
        internal static readonly bool QaGoldPublic = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_GOLD_PUBLIC") == "1";
        int qaGoldStep;
        float qaGoldAt = -1, qaGoldDeadline;
        bool qaGoldDone;

        internal bool GoldQaHold()
        {
            return !qaRemyRaid && !string.IsNullOrEmpty(QaGoldSteps) && !QaGoldPublic;
        }

        void GtQaStep()
        {
            if (qaRemyRaid || string.IsNullOrEmpty(QaGoldSteps))
            {
                return;
            }

            var steps = QaGoldSteps.Split(';');

            if (qaGoldStep >= steps.Length)
            {
                if (flowAuto && Time.unscaledTime > qaGoldAt + 2f && !qaGoldDone)
                {
                    qaGoldDone = true;
                    FlowRecord("QaGoldDone");
                    QuitWithEvidence(errors == 0 ? 0 : 1);
                }

                return;
            }

            if (qaGoldAt < 0)
            {
                if (!flowEquipped || (QaGoldPublic ? !flowPublic : flowPublic))
                {
                    return;
                }

                qaGoldAt = Time.unscaledTime + 4f;
                inventoryWindow = skillWindow = false;
                return;
            }

            if (Time.unscaledTime < qaGoldAt || ShopBusy || TradeBusy)
            {
                return;
            }

            string step = steps[qaGoldStep++].Trim();
            var a = step.Split(':');
            float next = 1.5f;

            int Arg(int i, int fallback = 0)
            {
                int v;
                return a.Length > i && int.TryParse(a[i], out v) ? v : fallback;
            }

            ItemInfo Bag(int n)
            {
                PiRefreshBag();
                return n < piBag.Count ? piBag[n] : null;
            }

            ItemInfo Template(int id)
            {
                PiRefreshBag();
                return piBag.FirstOrDefault(i => i.TemplateId == id);
            }

            bool Await(bool ok, float timeout = 30)
            {
                if (ok)
                {
                    qaGoldDeadline = 0;
                    return true;
                }

                if (qaGoldDeadline == 0)
                {
                    qaGoldDeadline = Time.unscaledTime + timeout;
                }

                if (Time.unscaledTime > qaGoldDeadline)
                {
                    qaGoldDeadline = 0;
                    FlowRecord("QaGold timeout " + step);
                    errors++;
                    return true;
                }

                qaGoldStep--;
                next = .25f;
                return false;
            }

            switch (a[0])
            {
                case "starter_buy":
                {
                    int k = ShopTabGoods().FindIndex(g => g.TemplateId == RaidGoldShop.StarterId);
                    if (!Await(k >= 0 && k < 12 && uiShopSlot[k] != null)) break;
                    if (k < 0 || k >= 12) break;
                    uiShopSlot[k].GetComponent<UiSlot>().OnPointerClick(new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Right, clickCount = 1 });
                    break;
                }
                case "starter_preview":
                {
                    int at = PiVisibleItems.FindIndex(i => i.TemplateId == RaidGoldShop.StarterId);
                    if (!Await(at >= 0 && at < 32 && inventoryWindow)) break;
                    if (at < 0 || at >= 32) break;
                    uiInvBagIcon[at].GetComponent<UiSlot>().OnPointerClick(new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Right, clickCount = 1 });
                    break;
                }
                case "box_ok":
                    ConfirmSupplyBox();
                    break;
                case "box_close":
                    CloseSupplyBox();
                    break;
                case "cube_tab":
                    uiInvPocketTabs[5].GetComponent<UiSlot>().OnPointerClick(new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left, clickCount = 1 });
                    break;
                case "supply":
                    OpenFarmShop(Arg(1));
                    break;
                case "supply_buy":
                    FlowRecord("SupplyBalance " + farmShopResult?.Tokens);
                    SendFarmRequest(1);
                    break;
                case "supply_preview":
                    if (!Await(!farmRequestPending && FarmOwned(TownSupplyCatalog.Products[farmProduct].Template) != null)) break;
                    PreviewSupplyBox(FarmOwned(TownSupplyCatalog.Products[farmProduct].Template), true);
                    break;
                case "remy_prompt":
                {
                    int index = ShopTabGoods().FindIndex(g => g.TemplateId == RaidGoldShop.RemyId);
                    if (!Await(index >= 0 && index < uiShopSlot.Length && uiShopSlot[index] != null)) break;
                    if (index < 0 || index >= uiShopSlot.Length) break;
                    var slot = uiShopSlot[index].GetComponent<UiSlot>();
                    slot.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right, clickCount = 1 });
                    uiShopPromptInput.text = Arg(1, 3).ToString();
                    FlowRecord("RemyPrompt item=" + shopPromptGoods?.TemplateId + " quantity=" + uiShopPromptInput.text);
                    break;
                }
                case "remy_buy":
                    if (shopPrompt == 1 && shopPromptGoods?.TemplateId == RaidGoldShop.RemyId) ShopPromptConfirm();
                    else { FlowRecord("RemyPromptMissing"); errors++; }
                    break;
                case "remy_tab":
                    if (!Await(uiInvPocketTabs.Count > 1 && inventoryWindow && Template(RaidGoldShop.RemyId) != null)) break;
                    uiInvPocketTabs[1].GetComponent<UiSlot>().OnPointerClick(new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left, clickCount = 1 });
                    break;
                case "remy_hover":
                {
                    int at = PiVisibleItems.FindIndex(i => i.TemplateId == RaidGoldShop.RemyId);
                    if (at < 0 || at >= 32) { FlowRecord("RemySlotMissing"); errors++; break; }
                    var icon = uiInvBagIcon[at];
                    var screen = RectTransformUtility.WorldToScreenPoint(UiLayers.LayerCamera(UiLayer.Window),
                        icon.rectTransform.TransformPoint(icon.rectTransform.rect.center));
                    qaRemyPointer = screen;
                    icon.GetComponent<UiSlot>().OnPointerEnter(new PointerEventData(EventSystem.current) { position = screen });
                    FlowRecord("RemyBag count=" + PiVisibleItems[at].Count + " texture=" + icon.texture?.width + "x" + icon.texture?.height);
                    break;
                }
                case "remy_raid":
                    qaRemyPointer = null;
                    inventoryWindow = false;
                    ShopClose();
                    qaRemyRaid = true;
                    break;
                case "shop":
                    OpenShop();
                    break;
                case "shop_tab":
                    ShopSelectTab(Arg(1));
                    break;
                case "buy":
                    ShopAskBuy(Arg(1), Arg(2), Arg(3, 1));
                    break;
                case "sell":
                    ShopSellOne(Bag(Arg(1)));
                    break;
                case "sell_template":
                    ShopSellOne(Template(Arg(1)));
                    break;
                case "multisell":
                    OpenMultiSell();
                    break;
                case "multisell_all":
                    MultiSellSelectAll();
                    break;
                case "multisell_sell":
                    MultiSellSend();
                    break;
                case "inventory":
                    inventoryWindow = true;
                    break;
                case "close":
                    ShopClose();
                    tradeResultOpen = false;
                    inventoryWindow = false;
                    break;
                case "close_picker":
                    rmOpen = false;
                    break; // the 공격대 생성 window the public area opens on arrival (behind the trade captures otherwise)
                case "trade_request":
                    {
                        var p = flowPeople.Values.FirstOrDefault(x => x.ObjectId != flowMe.ObjectId && (a.Length < 2 || x.Name == a[1]));

                        if (!Await(p != null))
                        {
                            break;
                        }

                        if (p != null)
                        {
                            GtOpenMenu(p.ObjectId, p.Name, new Vector2(Screen.width * .5f, Screen.height * .5f));
                            next = 1f;
                            qaGoldPendingRequest = p;
                        }

                        break;
                    }
                case "request_click":
                    if (qaGoldPendingRequest != null)
                    {
                        gtMenuOpen = false;
                        TradeRequest(qaGoldPendingRequest.ObjectId, qaGoldPendingRequest.Name);
                    }
                    break;
                case "await_trade":
                    Await(tradePhase == TradePhaseReceived, 90);
                    break;
                case "accept":
                    TradeSend(new C_Trade { Action = 2, TradeId = tradeId });
                    break;
                case "decline":
                    TradeSend(new C_Trade { Action = 3, TradeId = tradeId });
                    break;
                case "await_open":
                    Await(tradePhase == TradePhaseOpen, 90);
                    break;
                case "put":
                    TradePut(Bag(Arg(1)));
                    break;
                case "put_template":
                    TradePut(Template(Arg(1)));
                    break;
                case "put_untradeable":
                    PiRefreshBag();
                    TradePut(piBag.FirstOrDefault(i => !RaidGoldShop.TradeableAttach(i.TemplateId)));
                    break; // a project / bound item: the server answers NotTradeable
                case "gold":
                    TradeSend(new C_Trade { Action = 7, TradeId = tradeId, Gold = Arg(1) });
                    break;
                case "register":
                    TradeSend(new C_Trade { Action = 8, TradeId = tradeId });
                    break;
                case "await_registered":
                    Await(tradePartner != null && (tradePartner.State == 5 || tradePartner.State == 1), 90);
                    break;
                case "trade":
                    TradeSend(new C_Trade { Action = 9, TradeId = tradeId });
                    break;
                case "await_partner_trade":
                    Await(tradePartner != null && tradePartner.State == 1 || tradePhase == TradePhaseDone, 90);
                    break;
                case "await_done":
                    Await(tradePhase == TradePhaseDone, 90);
                    break;
                case "cancel":
                    TradeSend(new C_Trade { Action = 4, TradeId = tradeId });
                    break;
                case "esc":
                    GoldTradeEscape();
                    break;
                case "channel":
                    MoveChannel(Arg(1, 1));
                    next = 4;
                    break; // both QA clients in one town room (the server puts each new player in the emptiest channel)
                case "wait":
                    next = Arg(1, 2);
                    break;
                case "hold":
                    next = Arg(1, 30);
                    break;
                case "shot":
                    GtQaShot(a.Length > 1 ? a[1] : "step" + qaGoldStep);
                    next = .5f;
                    break;
            }

            if (qaGoldStep > 0 && steps[qaGoldStep - 1].Trim() == step)
            {
                FlowRecord("QaGold step=" + step + " gold=" + vmGold);
            }

            qaGoldAt = Time.unscaledTime + next;
        }
        ObjectInfo qaGoldPendingRequest;
        Vector2? qaRemyPointer;
        bool qaRemyRaid, qaRemyEntered;
        float qaRemyClickAt, qaRemyRetryAt, qaRemyCaptureAt;
        int qaRemyBefore, qaRemyIndex;

        // Uses the existing HUD click callback. Only the server can change HP, MP or item counts.
        void QaRemyCommand(ref PlayerCommand command)
        {
            if (!qaRemyRaid || !AtRaid || !net.IsDawn || command.PlayerId < 0 || command.PlayerId >= sim.Players.Count) return;
            var p = sim.Players[command.PlayerId];
            string Stats() => $"tick={sim.TickIndex} hp={p.Hp:F1}/{p.MaxHp:F1} mp={p.Mp:F1}/{p.MaxMp:F1} remaining={p.PotionCharges} next={p.NextPotionTick}";
            command.Potion = false;
            if (!qaRemyEntered)
            {
                FlowRecord("RemyEntry " + Stats());
                qaRemyEntered = true;
            }
            if (qaRemyCaptureAt > 0 && Time.unscaledTime >= qaRemyCaptureAt)
            {
                GtQaShot("cool-" + qaRemyIndex);
                qaRemyCaptureAt = 0;
            }
            if (qaRemyClickAt > 0 && p.PotionCharges < qaRemyBefore)
            {
                FlowRecord("RemyUsed " + Stats());
                GtQaShot("after-" + qaRemyIndex);
                qaRemyCaptureAt = Time.unscaledTime + .28f;
                qaRemyClickAt = 0;
                qaRemyRetryAt = Time.unscaledTime + 1;
                return;
            }
            if (qaRemyIndex >= 11 && qaRemyClickAt == 0 || Time.unscaledTime < qaRemyRetryAt) return;
            if (qaRemyClickAt == 0)
            {
                if (!UhPotionUsable || sim.CinematicActive || AnyWindow || p.Hp <= 0 ||
                    (p.Hp >= p.MaxHp * .95f && p.Mp >= p.MaxMp * .95f)) return;
                qaRemyIndex++;
                qaRemyBefore = p.PotionCharges;
                FlowRecord("RemyBefore " + Stats());
                GtQaShot("before-" + qaRemyIndex);
                qaRemyClickAt = Time.unscaledTime + .18f;
            }
            else if (Time.unscaledTime >= qaRemyClickAt && UhPotionUsable && !sim.CinematicActive)
            {
                uhPotion.Box.GetComponent<UiClickArea>().Clicked(new PointerEventData(EventSystem.current));
                command.Potion = potionPressed;
                FlowRecord("RemyClick accepted=" + command.Potion + " " + Stats());
                qaRemyClickAt = Time.unscaledTime + 1.5f;
            }
        }

        void GtQaShot(string name)
        {
            string dir = string.IsNullOrEmpty(smokeDirectory)
                ? System.IO.Path.Combine(Application.persistentDataPath, "qa-gold")
                : System.IO.Path.Combine(smokeDirectory, "gold");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, qaGoldStep.ToString("D2") + "-" + name + ".png"));
            FlowRecord("QaGoldShot " + name);
        }
    }
}
