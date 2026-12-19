using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 Seria's NPC shop (npc/seria.npc + its .shp: 기타 / 키보드 / 환불하기 tabs) in uGUI from ui/itemshop/itemshop2.xui.
    //  - Each of the 12 goods slots is the xui slot subtree 3000..3110 (frame windowcommon #354, icon box 3001, name 3002, price bar
    //    Shop_slot #6 + price text 3005, hover highlightSlot NinePatch #104) built by XuiBuilder at its own x (9 / 179) and its xui row pitch 59.
    //    slot block (first row at 86), the board under it, the window size (357 x 484) and the place of 일괄판매(A) / the gold bar are this
    //    project's arrangement (미확인). The buy-back grid (10050..11250), the 20..23 buttons (captions <99::21070..21073> NOT FOUND), the
    //    dungeon-guide / guild / storage-material controls and the purchase-limit tags are not built.
    //  - Gold bar = the xui `haveitem` bar (Shop_slot #12) with the coin windowcommon #370 and the carried gold.
    //  - Buy: right click (or double click) a slot; a stackable opens the quantity popup (the original ItemBuyConfirmWindow is not in a .xui:
    //    POPUPWINDOW chrome + NinePatch #83 field + 확인 / 취소 = table 20 common_01 / common_07). Sell: right click an inventory item while the
    //    shop is open (one row, the whole stack); 일괄판매(A) (convenience_improve_ui_str_19) opens multisellitemwindow.xui.
    //  - Prices: what the server sends (ShopGoods.gold / material, ShopSellPrice.unit from RaidGoldShop.SellUnit); the client never decides.
    public sealed partial class RaidDemoApp
    {
        bool shopOpen;
        S_NpcShop shopReply;
        int shopTab, shopRow, shopPending;
        float shopPendingAt;
        int shopShownSig = int.MinValue;
        readonly Dictionary<int, ShopSellPrice> shopSell = new Dictionary<int, ShopSellPrice>();
        int shopPrompt;
        ShopGoods shopPromptGoods; // 1 = buy quantity popup open
        long shopNonce;
        bool ShopBusy => shopPending != 0 && Time.unscaledTime - shopPendingAt < 5f;

        GameObject uiShopRoot;
        RectTransform uiShopWindow;
        Text uiShopTitle, uiShopMessage, uiShopGold, uiShopPage;
        readonly List<Text> uiShopTabs = new List<Text>();
        readonly RectTransform[] uiShopSlot = new RectTransform[12];
        readonly RawImage[] uiShopIcon = new RawImage[12], uiShopCost = new RawImage[12];
        readonly Text[] uiShopName = new Text[12], uiShopPrice = new Text[12];
        readonly Image[] uiShopCoin = new Image[12];
        readonly GameObject[] uiShopGlow = new GameObject[12];
        GameObject uiShopPromptRoot;
        Text uiShopPromptTitle;
        InputField uiShopPromptInput;
        const float UiShopX = 111, UiShopY = 49, UiShopW = 357, UiShopH = 484, ShopSlotTop = 86, ShopSlotPitch = 59;

        // ---- requests ----
        void OpenShop()
        {
            if (!ShopAllowed)
            {
                return;
            }

            shopOpen = true;
            shopRow = 0;
            inventoryWindow = true;
            shopShownSig = int.MinValue; // the original opens the inventory beside the shop
            ShopSend(new C_NpcShop { Action = 0 });
            FlowRecord("ShopOpen");
        }

        void ShopClose()
        {
            shopOpen = false;
            multiSellOpen = false;
            shopPrompt = 0;
        }

        void ShopSend(C_NpcShop q)
        {
            if (net?.Dawn == null)
            {
                return;
            }

            q.RequestId = ++gtRequestSeq;
            shopPending = q.RequestId;
            shopPendingAt = Time.unscaledTime;

            if (q.Action != 0)
            {
                shopNonce = System.BitConverter.ToInt64(System.Guid.NewGuid().ToByteArray(), 0) & long.MaxValue;
                q.Nonce = shopNonce == 0 ? 1 : shopNonce;
            } // one per click (unique across logins): a resend is "Duplicate"
            net.Dawn.SendFlow(q);
        }

        void ShopSelectTab(int tab)
        {
            if (shopReply == null || tab < 0 || tab >= Mathf.Max(1, shopReply.Tabs.Count))
            {
                return;
            }

            shopTab = tab;
            shopRow = 0;
            shopShownSig = int.MinValue;
        }

        List<ShopGoods> ShopTabGoods() => shopReply == null
            ? new List<ShopGoods>()
            : shopReply.Goods.Where(g => g.Tab == shopTab).OrderBy(g => g.Slot).ToList();

        void ShopAskBuy(int tab, int slot, int count)
        {
            if (ShopBusy || shopReply == null)
            {
                return;
            }

            var g = shopReply.Goods.FirstOrDefault(x => x.Tab == tab && x.Slot == slot);

            if (g == null)
            {
                return;
            }

            ShopSend(new C_NpcShop { Action = 1, Tab = tab, Slot = slot, Count = Mathf.Max(1, count) });
        }

        void ShopClickGoods(ShopGoods g)
        {
            if (g == null || ShopBusy)
            {
                return;
            }

            if (g.TemplateId == RaidGoldShop.StarterId && g.StackLimit == 0)
            {
                GtShowResult("StarterClaimed");
                return;
            }
            if (g.StackLimit > 1)
            {
                shopPrompt = 1;
                shopPromptGoods = g;

                if (uiShopPromptInput != null)
                {
                    uiShopPromptInput.text = "1";
                    uiShopPromptInput.ActivateInputField();
                }

                return;
            }

            ShopAskBuy(g.Tab, g.Slot, 1);
        }

        void ShopSellOne(ItemInfo item)
        {
            if (item == null || ShopBusy)
            {
                return;
            }

            ShopSellPrice p;
            shopSell.TryGetValue(item.ItemDbId, out p);

            if (p != null && p.Unit <= 0)
            {
                GtShowResult(string.IsNullOrEmpty(p.Reason) ? "NotSellable" : p.Reason);
                return;
            }

            var q = new C_NpcShop { Action = 2 };
            q.Lines.Add(new ShopSellLine { ItemDbId = item.ItemDbId, Count = 0 });
            ShopSend(q);
        }

        void OnShopReply(S_NpcShop s)
        {
            if (s.RequestId == shopPending)
            {
                shopPending = 0;
            }

            if (s.Goods.Count > 0)
            {
                shopReply = s;
            }
            else if (shopReply != null)
            {
                shopReply.InventoryGold = s.InventoryGold;
            }

            if (s.Sell.Count > 0 || s.Action != 0)
            {
                shopSell.Clear();

                foreach (var p in s.Sell)
                {
                    shopSell[p.ItemDbId] = p;
                }
            }

            vmGold = s.InventoryGold;
            vmGoldLimit = s.InventoryGoldLimit;
            shopShownSig = int.MinValue;
            multiSellSig = int.MinValue;

            if (s.Action == RaidGoldShop.OpenStarterAction && s.RequestId == boxRequest)
            {
                boxRequest = 0;
                boxReceived = s.Result == "Ok";
                boxError = GtResultText(s.Result);
            }
            if (s.Action == 1 && s.Result == "Ok" && s.Goods.Any(g => g.TemplateId == RaidGoldShop.StarterId && g.StackLimit == 0))
            {
                piPocket = 1;
                piRow = 0;
                uiInvBagSig = int.MinValue;
                ShowFlowNotice("스타터팩을 받았습니다. 소모품 탭에서 우클릭하여 열어 주세요.");
            }
            if (s.Action == 2 && s.Result == "Ok")
            {
                multiSellPicked.Clear();

                if (s.GoldDelta > 0)
                {
                    ShowFlowNotice(s.GoldDelta.ToString("N0") + " 골드를 획득했습니다.");
                }
            } // own text (미확인)
            if (s.Action != RaidGoldShop.OpenStarterAction || boxItem == null) GtShowResult(s.Result);
            FlowRecord("ShopReply action=" + s.Action + " result=" + s.Result + " gold=" + s.InventoryGold + " delta=" + s.GoldDelta);
        }

        // ---- window ----
        void HideUiShop()
        {
            if (uiShopRoot != null && uiShopRoot.activeSelf)
            {
                uiShopRoot.SetActive(false);
            }

            if (uiMultiRoot != null && uiMultiRoot.activeSelf)
            {
                uiMultiRoot.SetActive(false);
            }
        }

        void UpdateUiShop()
        {
            if (!shopOpen)
            {
                HideUiShop();
                return;
            }

            if (uiShopRoot == null && !BuildUiShop())
            {
                return;
            }

            if (!uiShopRoot.activeSelf)
            {
                uiShopRoot.SetActive(true);
                UiWindowAnim.Attach(uiShopWindow.gameObject).Open();
            }

            RefreshUiShop();
            UpdateShopPrompt();
            UpdateUiMultiSell();
        }

        bool BuildUiShop()
        {
            if (!GtEnsureAtlas())
            {
                return false;
            }

            var layout = gtAtlas.Layout("ui/itemshop/itemshop2.xui");

            if (layout == null)
            {
                return false;
            }

            var ui = UiLayers;
            var f = gtF;
            uiShopRoot = new GameObject("NPC shop (ItemShop2)", typeof(RectTransform));
            var rootRect = (RectTransform)uiShopRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            uiShopWindow = f.Node(rootRect, "ItemShop2", UiShopX, UiShopY, UiShopW, UiShopH);
            var block = uiShopWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(uiShopWindow, UiShopW, UiShopH, "frame");
            uiShopTitle = f.Text(uiShopWindow, "title", 0, 8, UiShopW, 14, 12, GtBeige, true, 1);
            var close = f.Button(
                uiShopWindow,
                "close_button",
                UiShopW - 22,
                8,
                12,
                11,
                GtW + 42,
                GtW + 43,
                GtW + 43,
                GtW + 42,
                Vector2.zero);
            close.Clicked = ShopClose;
            uiShopMessage = f.Text(uiShopWindow, "npc_message", 14, 28, UiShopW - 28, 30, 11, GtLabel, false, 0);
            uiShopMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            uiShopTabs.Clear();

            for (int k = 0; k < 3; k++)
            {
                var t = f.Text(uiShopWindow, "tab " + k, 12 + 70 * k, 60, 70, 21, 11, GtLabel, true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Index = k;
                s.Clicked = (i, btn, n) =>
                {
                    if (btn == 0)
                    {
                        ShopSelectTab(i);
                    }
                };
                uiShopTabs.Add(t);
            }

            // board (xui 11: NinePatch #83 scaled) under the slot block
            f.Stretch(uiShopWindow, "board (11)", GtNine + 83, 9, ShopSlotTop - 4, 338, ShopSlotPitch * 6 + 2, new Vector4(2, 2, 2, 2));
            var skip = new HashSet<string>
            {
                "3003",
                "3004",
                "3007",
                "3008",
                "PvpGradeText",
                "BtnPreview",
                "30000",
                "34100",
                "34000",
                "34200",
                "BtnLimitDate",
                "FreeItem",
                "40000",
                "BtnPurchaseLimit",
                "3006"
            };
            // every slot is slot 0's subtree (3000: the child ids of the other slots differ, e.g. 30010 / 34101, the structure is the same)
            int node = layout.Find("3000");
            int glowAt = layout.Find(
                "highlightSlot",
                node),
                boxAt = layout.Find("3001", node),
                nameAt = layout.Find("3002", node),
                priceAt = layout.Find("3005", node);

            for (int k = 0; k < 12 && node >= 0; k++)
            {
                var n = layout.Nodes[node];
                var host = f.Node(
                    uiShopWindow,
                    "slot " + k,
                    k % 2 == 0 ? 9 : 179,
                    ShopSlotTop + ShopSlotPitch * (k / 2),
                    n.w,
                    n.h); // xui x 9 / 179
                var v = XuiBuilder.Build(f, layout, host, node, skip);
                uiShopSlot[k] = host;
                uiShopGlow[k] = glowAt >= 0 && v.Rects[glowAt] != null ? v.Rects[glowAt].gameObject : null;

                if (uiShopGlow[k] != null)
                {
                    uiShopGlow[k].SetActive(false);
                }

                var iconHost = boxAt >= 0 && v.Rects[boxAt] != null ? v.Rects[boxAt] : host;
                uiShopIcon[k] = GtRaw(iconHost, "icon", 1, 1, 28, 28);
                uiShopIcon[k].raycastTarget = false;
                uiShopName[k] = nameAt >= 0 ? v.Texts[nameAt] : null;

                if (uiShopName[k] != null)
                {
                    uiShopName[k].horizontalOverflow = HorizontalWrapMode.Wrap;
                    uiShopName[k].rectTransform.sizeDelta = new Vector2(117, 26);
                }

                uiShopPrice[k] = priceAt >= 0 ? v.Texts[priceAt] : null;
                uiShopCoin[k] = f.Frame(
                    host,
                    "coin",
                    GtW + 370,
                    9,
                    40); // the price currency icon (xui 3007 / 3008 have no image: set by code, 미확인 place)
                uiShopCost[k] = GtRaw(host, "material", 8, 40, 14, 14);
                uiShopCost[k].raycastTarget = false;
                var hit = host.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.material = ui.GraphicMaterial;
                hit.raycastTarget = true;
                var slot = host.gameObject.AddComponent<UiSlot>();
                slot.Index = k;
                slot.Hovered = (i, on) =>
                {
                    if (uiShopGlow[i] != null)
                    {
                        uiShopGlow[i].SetActive(on && ShopGoodsAt(i) != null);
                    }
                };
                slot.Clicked = (i, btn, cnt) =>
                {
                    if (btn == 1 || cnt == 2)
                    {
                        ShopClickGoods(ShopGoodsAt(i));
                    }
                };
                slot.Scrolled = (i, d) => ShopScroll(d < 0 ? 1 : -1);
            }

            float by = ShopSlotTop + ShopSlotPitch * 6 + 4;
            int multi = layout.Find("BtnMultiSell");

            if (multi >= 0)
            {
                var mv = XuiBuilder.Build(f, layout, f.Node(uiShopWindow, "BtnMultiSell host", 9, by, 77, 24), multi);
                var mb = mv.Buttons[multi];

                if (mb != null)
                {
                    mb.Clicked = OpenMultiSell;
                }
            }

            uiShopPage = f.Text(uiShopWindow, "page", 96, by + 6, 80, 12, 11, GtLabel, false, 0);
            f.Frame(uiShopWindow, "gold_icon", GtW + 370, 205, by + 6);
            uiShopGold = f.Text(uiShopWindow, "gold", 220, by + 6, 120, 12, 11, Color.white, false, 2);
            BuildShopPrompt(ui);
            BuildUiMultiSell(ui);
            ui.Adopt(uiShopRoot, UiLayer.Window);
            FlowRecord("UiShopBuilt");
            return true;
        }

        ShopGoods ShopGoodsAt(int cell)
        {
            var list = ShopTabGoods();
            int at = shopRow * 2 + cell;
            return at < list.Count ? list[at] : null;
        }

        void ShopScroll(int d)
        {
            int rows = (ShopTabGoods().Count + 1) / 2;
            int row = Mathf.Clamp(shopRow + d, 0, Mathf.Max(0, rows - 6));

            if (row != shopRow)
            {
                shopRow = row;
                shopShownSig = int.MinValue;
            }
        }

        void RefreshUiShop()
        {
            int sig = (shopReply != null ? shopReply.GetHashCode() : 0) * 31 + shopTab * 7 + shopRow * 3 + (int)(vmGold % 1000003);

            if (sig == shopShownSig)
            {
                return;
            }

            shopShownSig = sig;
            uiShopTitle.text = shopReply != null && shopReply.NpcName.Length > 0 ? shopReply.NpcName : "상점";
            uiShopMessage.text = shopReply != null ? shopReply.Message : "";

            for (int k = 0; k < uiShopTabs.Count; k++)
            {
                bool on = shopReply != null && k < shopReply.Tabs.Count;
                uiShopTabs[k].gameObject.SetActive(on);

                if (!on)
                {
                    continue;
                }

                uiShopTabs[k].text = shopReply.Tabs[k];
                uiShopTabs[k].color = k == shopTab ? GtBeige : GtLabel;
            }

            var list = ShopTabGoods();

            for (int k = 0; k < 12; k++)
            {
                if (uiShopSlot[k] == null)
                {
                    continue;
                }

                var g = ShopGoodsAt(k);
                uiShopSlot[k].gameObject.SetActive(g != null);

                if (g == null)
                {
                    continue;
                }

                var tex = PiItemIcon(new ItemInfo { TemplateId = g.TemplateId, IconPath = g.IconPath ?? "" });
                uiShopIcon[k].texture = tex;
                uiShopIcon[k].color = tex != null ? Color.white : Color.clear;

                if (uiShopName[k] != null)
                {
                    uiShopName[k].text = g.DisplayName;
                }

                bool material = g.MaterialId > 0;
                uiShopCoin[k].gameObject.SetActive(!material);
                uiShopCost[k].gameObject.SetActive(material);

                if (material)
                {
                    var mt = PiItemIcon(new ItemInfo { TemplateId = g.MaterialId, IconPath = g.MaterialIcon ?? "" });
                    uiShopCost[k].texture = mt;
                    uiShopCost[k].color = mt != null ? Color.white : Color.clear;
                }

                if (uiShopPrice[k] != null)
                {
                    uiShopPrice[k].text = g.TemplateId == RaidGoldShop.StarterId
                        ? (g.StackLimit == 0 ? "구매 완료" : "캐릭터당 1회    0 골드")
                        : material ? g.MaterialName + " x" + g.MaterialCount : g.Gold.ToString("N0");
                }
            }

            int rows = (list.Count + 1) / 2;
            uiShopPage.text = rows > 6 ? (shopRow + 1) + "/" + (rows - 5) : "";
            uiShopGold.text = vmGold >= 0 ? vmGold.ToString("N0") : "";
        }

        // ---- buy quantity popup ----
        void BuildShopPrompt(UiManager ui)
        {
            var f = gtF;
            uiShopPromptRoot = new GameObject("Shop quantity", typeof(RectTransform));
            var rootRect = (RectTransform)uiShopPromptRoot.transform;
            rootRect.SetParent(uiShopRoot.transform, false);
            UhStretch(rootRect);
            var w = f.Node(rootRect, "window", UiShopX + 78, UiShopY + 180, 200, 96);
            var block = w.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(w, 200, 96, "frame");
            uiShopPromptTitle = f.Text(w, "title", 0, 10, 200, 14, 12, GtBeige, true, 1);
            uiShopPromptInput = GtInput(w, "count", 20, 32, 160, 20, 7, InputField.CharacterValidation.Integer);
            var ok = GtCommonButton(w, "ok", 42, 62, "확인");
            var cancel = GtCommonButton(w, "cancel", 102, 62, "취소"); // table 20 common_01 / common_07
            ok.Clicked = ShopPromptConfirm;
            cancel.Clicked = () => shopPrompt = 0;
            uiShopPromptRoot.SetActive(false);
        }

        void ShopPromptConfirm()
        {
            int n;

            if (shopPromptGoods != null && int.TryParse(uiShopPromptInput != null ? uiShopPromptInput.text : "1", out n) && n > 0)
            {
                ShopAskBuy(shopPromptGoods.Tab, shopPromptGoods.Slot, n);
            }

            shopPrompt = 0;
        }

        void UpdateShopPrompt()
        {
            if (uiShopPromptRoot == null)
            {
                return;
            }

            bool on = shopPrompt == 1 && shopPromptGoods != null;

            if (uiShopPromptRoot.activeSelf != on)
            {
                uiShopPromptRoot.SetActive(on);
            }

            if (!on)
            {
                return;
            }

            uiShopPromptRoot.transform.SetAsLastSibling();
            uiShopPromptTitle.text = shopPromptGoods.TemplateId == RaidGoldShop.RemyId
                ? RaidGoldShop.RemyName + " (교환 후 귀속)" : shopPromptGoods.DisplayName;

            if (uiShopPromptInput != null
                && uiShopPromptInput.isFocused
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                ShopPromptConfirm();
            }
        }

        // ---- 일괄판매 (ui/itemshop/multisellitemwindow.xui) ----
        //  The xui's left filter menu (selectMenu: 장비 / 탈리스만 / 룬 / 아티팩트 / rarity / 내 직업 포함) is not built: the inventory here has no such
        //  categories. The sellable inventory rows fill the itemList picture (Shop_slot #23: 8 x 5 cells of 30 px);
        //  a click marks / unmarks a row (NinePatch #104 highlight), selectAllBtn marks every sellable row, clearAllBtn clears, sellBtn sends them
        //  as one request (the server sells all or none).
        bool multiSellOpen;
        readonly HashSet<int> multiSellPicked = new HashSet<int>();
        int multiSellSig = int.MinValue, multiSellRow;
        GameObject uiMultiRoot;
        RectTransform uiMultiWindow;
        Text uiMultiTotal;
        readonly RawImage[] uiMultiIcon = new RawImage[40];
        readonly GameObject[] uiMultiMark = new GameObject[40];
        readonly Text[] uiMultiNum = new Text[40];
        readonly List<ItemInfo> multiSellRows = new List<ItemInfo>();
        const float UiMultiX = UiShopX + 44, UiMultiY = UiShopY + 110;

        void OpenMultiSell()
        {
            if (!shopOpen)
            {
                return;
            }

            multiSellOpen = true;
            multiSellPicked.Clear();
            multiSellRow = 0;
            multiSellSig = int.MinValue;
            FlowRecord("MultiSellOpen");
        }

        void MultiSellSelectAll()
        {
            MultiSellRefreshRows();

            foreach (var i in multiSellRows)
            {
                multiSellPicked.Add(i.ItemDbId);
            }

            multiSellSig = int.MinValue;
        }

        void MultiSellSend()
        {
            if (ShopBusy || multiSellPicked.Count == 0)
            {
                return;
            }

            var q = new C_NpcShop { Action = 2 };

            foreach (int id in multiSellPicked)
            {
                q.Lines.Add(new ShopSellLine { ItemDbId = id, Count = 0 });
            }

            ShopSend(q);
        }

        void MultiSellRefreshRows()
        {
            PiRefreshBag();
            multiSellRows.Clear();

            foreach (var i in piBag)
            {
                ShopSellPrice p;

                if (shopSell.TryGetValue(i.ItemDbId, out p) && p.Unit > 0)
                {
                    multiSellRows.Add(i);
                }
            }

            multiSellPicked.RemoveWhere(id => !multiSellRows.Any(i => i.ItemDbId == id));
        }

        void BuildUiMultiSell(UiManager ui)
        {
            var f = gtF;
            var layout = gtAtlas.Layout("ui/itemshop/multisellitemwindow.xui");

            if (layout == null)
            {
                return;
            }

            uiMultiRoot = new GameObject("Multi sell (MultiSellItemWindow)", typeof(RectTransform));
            var rootRect = (RectTransform)uiMultiRoot.transform;
            rootRect.SetParent(uiShopRoot.transform, false);
            UhStretch(rootRect);
            var n0 = layout.Nodes[0];
            uiMultiWindow = f.Node(rootRect, "MultiSellItemWindow", UiMultiX, UiMultiY, n0.w, n0.h + 22);
            var block = uiMultiWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            GtFrame(uiMultiWindow, n0.w, n0.h + 22, "frame");
            var title = f.Text(uiMultiWindow, "title", 0, 8, n0.w, 14, 12, GtBeige, true, 1);
            title.text = layout.Attr(0, "TitleString", "일괄판매");
            var close = f.Button(uiMultiWindow, "close_button", n0.w - 22, 8, 12, 11, GtW + 42, GtW + 43, GtW + 43, GtW + 42, Vector2.zero);
            close.Clicked = () => multiSellOpen = false;
            var body = f.Node(uiMultiWindow, "body", 0, 22, n0.w, n0.h);
            var v = XuiBuilder.Build(f, layout, body, -1, new HashSet<string> { "selectMenu" });
            var all = v.Button("selectAllBtn");

            if (all != null)
            {
                all.Clicked = MultiSellSelectAll;
            }

            var clear = v.Button("clearAllBtn");

            if (clear != null)
            {
                clear.Clicked = () =>
                {
                    multiSellPicked.Clear();
                    multiSellSig = int.MinValue;
                };
            }

            var sell = v.Button("sellBtn");

            if (sell != null)
            {
                sell.Clicked = MultiSellSend;
            }

            var grid = f.Node(
                body,
                "rows (itemList)",
                14,
                59,
                240,
                150); // itemList = Shop_slot #23, 8 x 5 cells of 30 px drawn in the picture
            for (int c = 0; c < 40; c++)
            {
                float x = c % 8 * 30, y = c / 8 * 30;
                var mark = f.Stretch(grid, "mark", GtNine + 104, x - 1, y - 1, 32, 32, new Vector4(3, 3, 3, 3));
                mark.color = new Color32(193, 162, 55, 255);
                uiMultiMark[c] = mark.gameObject;
                mark.gameObject.SetActive(false);
                var icon = GtRaw(grid, "item", x + 1, y + 1, 28, 28);
                uiMultiIcon[c] = icon;
                uiMultiNum[c] = f.Text(icon.rectTransform, "count", 0, 16, 27, 12, 10, Color.white, true, 2);
                var s = icon.gameObject.AddComponent<UiSlot>();
                s.Index = c;
                s.Clicked = (
                    k,
                    btn,
                    n) =>
                {
                    int at = multiSellRow * 8 + k;

                    if (at < multiSellRows.Count)
                    {
                        int id = multiSellRows[at].ItemDbId;

                        if (!multiSellPicked.Remove(id))
                        {
                            multiSellPicked.Add(id);
                        }

                        multiSellSig = int.MinValue;
                    }
                };
                s.Scrolled = (k, d) =>
                {
                    int rows = (multiSellRows.Count + 7) / 8;
                    multiSellRow = Mathf.Clamp(
                    multiSellRow + (d < 0 ? 1 : -1),
                    0,
                    Mathf.Max(0, rows - 5));
                    multiSellSig = int.MinValue;
                };
            }

            uiMultiTotal = f.Text(body, "total", 192, 222, 66, 12, 11, Color.white, false, 2);
            uiMultiRoot.SetActive(false);
        }

        void UpdateUiMultiSell()
        {
            if (uiMultiRoot == null)
            {
                return;
            }

            if (uiMultiRoot.activeSelf != multiSellOpen)
            {
                uiMultiRoot.SetActive(multiSellOpen);
            }

            if (!multiSellOpen)
            {
                return;
            }

            uiMultiRoot.transform.SetAsLastSibling();

            if (uiShopPromptRoot != null && uiShopPromptRoot.activeSelf)
            {
                uiShopPromptRoot.transform.SetAsLastSibling();
            }

            int sig = piBagSig * 31 + multiSellRow * 8 + multiSellPicked.Count * 1009 + shopSell.Count;

            foreach (int id in multiSellPicked)
            {
                sig = unchecked(sig * 17 + id);
            }

            if (sig == multiSellSig)
            {
                return;
            }

            MultiSellRefreshRows();
            multiSellSig = sig;
            long total = 0;

            foreach (var i in multiSellRows)
            {
                ShopSellPrice p;

                if (multiSellPicked.Contains(i.ItemDbId) && shopSell.TryGetValue(i.ItemDbId, out p))
                {
                    total += p.Unit * System.Math.Max(1, i.Reinforcement > 0 ? 1 : i.Count);
                }
            }

            for (int c = 0; c < 40; c++)
            {
                int at = multiSellRow * 8 + c;
                var it = at < multiSellRows.Count ? multiSellRows[at] : null;
                var tex = it != null ? PiItemIcon(it) : null;
                uiMultiIcon[c].texture = tex;
                uiMultiIcon[c].color = tex != null ? Color.white : Color.clear;
                uiMultiNum[c].text = it != null && it.Count > 1 && it.Reinforcement == 0
                    ? it.Count.ToString()
                    : it != null && it.Reinforcement > 0 ? "+" + it.Reinforcement : "";
                uiMultiMark[c].SetActive(it != null && multiSellPicked.Contains(it.ItemDbId));
            }

            uiMultiTotal.text = multiSellPicked.Count > 0 ? total.ToString("N0") + " 골드" : "";
        }

        // ---- shared builders (the vault's, on this atlas) ----
        void GtFrame(RectTransform window, float w, float h, string name)
        {
            var f = gtF;
            const float c = 10;
            var host = f.Node(window, name, 0, 0, w, h);
            host.SetAsFirstSibling();
            host.anchorMin = Vector2.zero;
            host.anchorMax = Vector2.one;
            host.offsetMin = host.offsetMax = Vector2.zero;

            void Piece(int i, float ax0, float ay0, float ax1, float ay1, float l, float b, float r, float t)
            {
                var img = f.Stretch(host, "frame_" + i, GtW + i, 0, 0, c, c);
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(ax0, ay0);
                rt.anchorMax = new Vector2(ax1, ay1);
                rt.offsetMin = new Vector2(l, b);
                rt.offsetMax = new Vector2(r, t);
            }

            Piece(4, 0, 0, 1, 1, c, c, -c, -c);
            Piece(0, 0, 1, 0, 1, 0, -c, c, 0);
            Piece(1, 0, 1, 1, 1, c, -c, -c, 0);
            Piece(2, 1, 1, 1, 1, -c, -c, 0, 0);
            Piece(3, 0, 0, 0, 1, 0, c, c, -c);
            Piece(5, 1, 0, 1, 1, -c, c, 0, -c);
            Piece(6, 0, 0, 0, 0, 0, 0, c, c);
            Piece(7, 0, 0, 1, 0, c, 0, -c, c);
            Piece(8, 1, 0, 1, 0, -c, 0, 0, c);
        }

        UiButton GtCommonButton(Transform parent, string name, float x, float y, string caption)
        {
            var b = gtF.Button(parent, name, x, y, 56, 24, GtW + 12, GtW + 13, GtW + 14, GtW + 15, new Vector2(0, 1));
            var t = gtF.Text(b.transform, "name", 0, 0, 56, 24, 11, Color.white, false, 1);
            t.alignment = TextAnchor.MiddleCenter;
            t.text = caption;
            b.Label = t;
            b.LabelUp = b.LabelOver = b.LabelDown = Color.white;
            b.LabelDisable = new Color(.5f, .5f, .5f);
            b.Refresh();
            return b;
        }

        RawImage GtRaw(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = gtF.Node(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.material = UiLayers.GraphicMaterial;
            img.color = Color.clear;
            img.raycastTarget = true;
            return img;
        }

        InputField GtInput(
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            int maxLength,
            InputField.CharacterValidation validation)
        {
            var f = gtF;
            var bg = f.Stretch(parent, name, GtNine + 83, x, y, w, h, new Vector4(2, 2, 2, 2));
            bg.raycastTarget = true;
            var text = f.Text(bg.rectTransform, "text", 4, 2, w - 8, h - 4, 11, Color.white, false, 0);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.supportRichText = false;
            var input = bg.gameObject.AddComponent<InputField>();
            input.textComponent = text;
            input.targetGraphic = bg;
            input.characterLimit = maxLength;
            input.characterValidation = validation;
            input.lineType = InputField.LineType.SingleLine;
            input.transition = Selectable.Transition.None;
            return input;
        }
    }
}
