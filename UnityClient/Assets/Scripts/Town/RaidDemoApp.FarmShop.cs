using ProjectDawn.View;
using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool farmShopOpen, farmRequestPending;
        int farmProduct;
        Renderer farmMerchant;
        S_FarmShop farmShopResult;
        Vector2 farmScroll;
        string farmSetStats;

        sealed class SupplyRow
        {
            public int Id;
            public string Name, Detail, Icon;
        }
        readonly List<SupplyRow> farmRows = new List<SupplyRow>();

        void BindFarmMerchant()
        {
            var actor = GameObject.Find("NPC(Chily)");
            farmMerchant = actor ? actor.GetComponent<SpriteRenderer>() : null;

            if (farmMerchant)
            {
                var oldCaption = actor.transform.Find("Quad");

                if (oldCaption)
                {
                    oldCaption.gameObject.SetActive(false);
                }

                // 2026-12-05 (user: "NPC도 세리아 위치로"): stands where Seria stands in the original room -- gate_seria_2.map [NPC] 2 (Npc/Seria.npc)
                //  at map (443, 125). The sprite's opaque rows end 93 px below its centre pivot (200 x 230 picture, 100 px/unit), so the feet
                //  land on Seria's spot.
                var pos = actor.transform.position;
                actor.transform.position = new Vector3(
                    TownTravelRules.SeriaX(443f),
                    TownTravelRules.SeriaY(125f) + .93f * actor.transform.lossyScale.y,
                    pos.z);
            }
        }

        Vector2 FarmScreenPoint(Vector3 world)
        {
            var p = flowCamera.WorldToScreenPoint(world);
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            return new Vector2((p.x - Screen.width * .5f) / scale + 640, (Screen.height * .5f - p.y) / scale + 400);
        }

        void DrawFarmMerchant()
        {
            if (!farmMerchant
                || flowMe == null
                || !flowCamera
                || farmShopOpen
                || AnyWindow
                || channelOpen
                || townDestinationOpen
                || pauseMenu)
            {
                return;
            }

            var bounds = farmMerchant.bounds;
            Vector2 top = FarmScreenPoint(bounds.max), bottom = FarmScreenPoint(bounds.min);
            var body = Rect.MinMaxRect(bottom.x, top.y, top.x, bottom.y);
            var tag = new Rect(body.center.x - 83, body.yMin + body.height * .22f - 26, 166, 24);
            // 2026-11-30 (user): like an original town NPC -- the name over the head, a click opens the NPC popup menu
            //  (Interface2/popup_menu: popup_back 13 name header / 0 row / 14 row hover, popup_icon_npc 4 대화 신청 / 3 상점; Tools/ImportNpcShopUi.py)
            var nameTag = new Rect(body.center.x - 60, body.yMin + body.height * .22f - 24, 120, 20);
            // phase 4.9: the self-made dark box under the name is removed (the original NPC name style is engine-drawn, NOT FOUND); outlined name only
            Label(nameTag, FarmNpcName, 13, Color.white, true, TextAnchor.MiddleCenter);

            if (GUI.Button(body, GUIContent.none, GUIStyle.none) || GUI.Button(nameTag, GUIContent.none, GUIStyle.none))
            {
                farmMenuOpen = true;
                farmMenuAt = new Vector2(Mathf.Min(body.xMax + 4, 1280 - 112), Mathf.Max(8, body.center.y - 40));
            }

            if (farmTalk != null)
            {
                var talk = new Rect(body.center.x - 150, nameTag.y - 64, 300, 58);
                Fill(talk, new Color(.03f, .04f, .06f, .92f));
                WrapLabel(new Rect(talk.x + 10, talk.y + 4, 280, 50), farmTalk, 12, Color.white);

                if (GUI.Button(talk, GUIContent.none, GUIStyle.none)
                    || Event.current.type == EventType.MouseDown && !talk.Contains(Event.current.mousePosition))
                {
                    farmTalk = null;
                }
            }

            if (farmMenuOpen)
            {
                DrawFarmNpcMenu();
            }
        }

        const string FarmNpcName = "칠리맛초콜릿";
        bool farmMenuOpen;
        Vector2 farmMenuAt;
        string farmTalk;

        Texture2D NpcUi(string name) => PcEquipIcon("NpcShop/" + name);

        void DrawFarmNpcMenu()
        {
            var e = Event.current;
            var head = new Rect(farmMenuAt.x, farmMenuAt.y, 100, 21);
            // 2026-12-06: + Seria's gold shop (RaidDemoApp.UiShop.cs, uGUI). Row text "세리아 상점" is own (미확인); icon = the original 상점 icon
            string[] rows = { "대화 신청", "상점", "세리아 상점" };
            string[] icons = { "popup_icon_npc_4", "popup_icon_npc_3", "popup_icon_npc_3" };
            var menu = new Rect(head.x, head.y, 100, 21 * (rows.Length + 1));

            if (e.type == EventType.MouseDown && !menu.Contains(e.mousePosition))
            {
                farmMenuOpen = false;
                return;
            }

            DrawTex(head, NpcUi("popup_back_13"));
            Label(new Rect(head.x + 4, head.y, 92, 21), FarmNpcName, 12, Color.white, true, TextAnchor.MiddleCenter);

            for (int i = 0; i < rows.Length; i++)
            {
                var r = new Rect(head.x, head.y + 21 * (i + 1), 100, 21);
                bool hover = r.Contains(e.mousePosition);
                DrawTex(r, NpcUi(hover ? "popup_back_14" : "popup_back_0"));
                var icon = NpcUi(icons[i]);

                if (icon)
                {
                    WorldDraw.DrawTexture(new Rect(r.x + 3, r.y + 1, icon.width, icon.height), icon);
                }

                Label(new Rect(r.x + 24, r.y, 74, 21), rows[i], 12, hover ? Color.white : originalText, false, TextAnchor.MiddleLeft);

                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    farmMenuOpen = false;

                    if (i == 0)
                    {
                        farmTalk = "레이드를 클리어해서 모은 토큰으로 보급품을 살 수 있어요. 필요한 게 있으면 [상점]을 눌러요.";
                    }
                    else if (i == 2)
                    {
                        OpenShop();
                    }
                    else
                    {
                        OpenFarmShop(0);
                    }
                }
            }
        }

        static void DrawTex(Rect r, Texture2D t)
        {
            if (t)
            {
                WorldDraw.DrawTexture(r, t);
            }
        }

        // 2026-11-30 probability reinforcement (RaidUpgradeTable from etc/upgrade.etc `normal`; column meaning read from the table pattern)
        string FarmReinforceRule()
        {
            var w = flowItems.FirstOrDefault(i => i.Equipped && CatalogWeapon(i.TemplateId) != null);

            if (w == null)
            {
                return "강화권 1장으로 장착한 무기를 강화합니다. 먼저 무기를 장착하세요.";
            }

            int step = w.Reinforcement;

            if (step >= RaidUpgradeTable.MaxStep)
            {
                return "+" + step + " — 최대 강화 단계입니다.";
            }

            int kind = RaidUpgradeTable.FailKind[step], lose = RaidUpgradeTable.StepsLost[step];
            string fail = RaidUpgradeTable.FailPer100000[step] == 0 ? "실패 없음" : kind == 3 ? "실패 시 무기 파괴" : "실패 시 " + lose + "단계 하락";
            return "+" + step + " → +" + (step + 1) + "   성공 확률 " + (RaidUpgradeTable.SuccessRate(step) * 100f).ToString("0.#") + "%   ·   " + fail +
                "\n(원작 강화표 etc/upgrade.etc · 강화 1단계당 공격력 +2%는 프로젝트 수치)";
        }
        readonly Dictionary<int, GUIStyle> farmWrap = new Dictionary<int, GUIStyle>();

        void WrapLabel(Rect r, string text, int size, Color color)
        {
            if (!farmWrap.TryGetValue(size, out var st))
            {
                farmWrap[size] = st = new GUIStyle(Style(size, color)) { wordWrap = true };
            }

            st.normal.textColor = color;
            GUI.Label(r, text, st);
        }
        // the product's own icon: a set box shows its first piece, the weapon box the job's default weapon, the others their first content
        readonly Dictionary<int, Texture2D> farmProductIcon = new Dictionary<int, Texture2D>();

        Texture2D FarmProductIcon(int product)
        {
            int key = product * 8 + (int)LocalJob;

            if (farmProductIcon.TryGetValue(key, out var tex))
            {
                return tex;
            }

            var offer = TownSupplyCatalog.Products[product];
            var doc = PcEquipment(LocalJob);
            string path = RaidSupplyIcons.Of(offer.Template);

            if (path != null)
            {
            } // the box itself (original stackable icon), as an original shop lists the item it sells
            else if (offer.Set != 0)
            {
                var pieces = RaidPcLoadout.PiecesOf(offer.Set);

                if (pieces != null && pieces.Length > 0)
                {
                    path = PcItem(doc, pieces[0])?.icon;
                }
            }
            else if (product == 1)
            {
                path = CatalogWeapon(RaidPcLoadout.DefaultWeapon(LocalJob))?.iconPath;
            }
            else if (product == 0)
            {
                path = flowCatalog?.armors?.FirstOrDefault(a => a.id == 100)?.iconPath;
            }
            else
            {
                path = flowItems.FirstOrDefault(i => i.Equipped && CatalogWeapon(i.TemplateId) != null)?.IconPath
                    ?? CatalogWeapon(RaidPcLoadout.DefaultWeapon(LocalJob))?.iconPath;
            }

            return farmProductIcon[key] = PcEquipIcon(path);
        }

        // All town supply boxes use the same inventory frame, shop rows and window pieces.
        ItemInfo boxItem;
        bool boxFromShop, boxReceived;
        int boxRequest;
        string boxError;
        readonly List<SupplyRow> boxRows = new List<SupplyRow>();
        readonly HashSet<int> boxBefore = new HashSet<int>();
        Vector2 boxScroll;

        static bool IsSupplyBox(int template) => template == RaidGoldShop.StarterId ||
            Array.Exists(TownSupplyCatalog.Products, p => p.Template == template && p.Template != TownSupplyCatalog.Products[2].Template);

        void PreviewSupplyBox(ItemInfo item, bool fromShop)
        {
            if (item == null || !IsSupplyBox(item.TemplateId) || ShopBusy || farmRequestPending) return;
            if (!ShopAllowed || flowBusy) { ShowFlowNotice("세리아방에서 상자를 열 수 있습니다."); return; }
            bool starter = item.TemplateId == RaidGoldShop.StarterId;
            if (!starter)
            {
                farmProduct = Array.FindIndex(TownSupplyCatalog.Products, p => p.Template == item.TemplateId);
                RefreshFarmRows();
            }
            ShopClose();
            inventoryWindow = skillWindow = infoWindow = false;
            farmShopOpen = true;
            utNoticeAt = -100;
            boxItem = item;
            boxReceived = false;
            boxRequest = 0;
            boxFromShop = fromShop;
            boxError = null;
            boxScroll = Vector2.zero;
            boxRows.Clear();
            if (starter)
            {
                foreach (int id in RaidGoldShop.StarterCubeIds)
                {
                    var cube = RaidGoldShop.Of(id);
                    boxRows.Add(new SupplyRow { Id = id, Icon = cube.Icon, Name = cube.Name, Detail = $"{RaidGoldShop.StarterCubes:N0}개" });
                }
                boxRows.Add(new SupplyRow { Name = "골드", Icon = "NpcShop/items/3340", Detail = $"{RaidGoldShop.StarterGold:N0} 골드" });
            }
            else
            {
                foreach (var row in farmRows)
                {
                    if (farmProduct != 0 && FarmOwned(row.Id) != null) continue;
                    boxRows.Add(row);
                    if (farmProduct == 1) break;
                }
            }
            FlowRecord($"BoxPreview template={item.TemplateId} slots={boxRows.Count}");
        }

        void ConfirmSupplyBox()
        {
            if (boxItem == null || boxReceived || ShopBusy || farmRequestPending || boxRows.Count == 0 || !ShopAllowed) return;
            boxError = null;
            if (boxItem.TemplateId == RaidGoldShop.StarterId)
            {
                var q = new C_NpcShop { Action = RaidGoldShop.OpenStarterAction };
                q.Lines.Add(new ShopSellLine { ItemDbId = boxItem.ItemDbId, Count = 1 });
                ShopSend(q);
                boxRequest = q.RequestId;
                return;
            }
            boxBefore.Clear();
            foreach (var item in flowItems) boxBefore.Add(item.ItemDbId);
            SendFarmRequest(2);
        }

        void SupplyBoxReply(string result)
        {
            if (result == "Opened")
            {
                boxReceived = true;
                boxRows.Clear();
                foreach (var item in flowItems)
                {
                    if (boxBefore.Contains(item.ItemDbId) || PiIsSetToken(item.TemplateId) || !farmRows.Any(r => r.Id == item.TemplateId)) continue;
                    var row = farmRows.FirstOrDefault(r => r.Id == item.TemplateId);
                    boxRows.Add(new SupplyRow { Id = item.TemplateId, Icon = item.IconPath != "" ? item.IconPath : row?.Icon,
                        Name = row?.Name ?? PiItemName(item), Detail = row?.Detail ?? "장비" });
                }
                boxScroll = Vector2.zero;
            }
            else
            {
                boxError = result switch
                {
                    "InventoryFull" => "가방 공간이 부족합니다.",
                    "CollectionFull" => "구성품을 모두 보유하고 있습니다.",
                    "Missing" => "가방에 상자가 없습니다.",
                    "WrongJob" => "이 직업은 사용할 수 없습니다.",
                    _ => "개봉하지 못했습니다. 잠시 후 다시 시도하세요."
                };
            }
        }

        void CloseSupplyBox()
        {
            if (farmRequestPending || ShopBusy) return;
            boxItem = null;
            boxRequest = 0;
            farmShopOpen = boxFromShop;
            inventoryWindow = !boxFromShop;
            uiInvBagSig = int.MinValue;
        }

        void DrawSupplyBox()
        {
            bool starter = boxItem.TemplateId == RaidGoldShop.StarterId;
            bool pending = ShopBusy || farmRequestPending;
            int rows = (boxRows.Count + 1) / 2;
            float height = Mathf.Clamp(rows, 1, 5) * 56;
            var panel = new Rect(410, (800 - height - 206) / 2, 460, height + 206);
            Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, .57f));
            if (OriginalChrome(panel, boxReceived ? "아이템 획득" : "상자 사용", !pending))
            {
                CloseSupplyBox();
                return;
            }
            float x = panel.x + 16, y = panel.y + 36;
            OriginalItemSlot(new Rect(x, y, 42, 42), PiItemIcon(boxItem), true, false);
            Label(new Rect(x + 54, y, 370, 22), ShortOriginalName(PiItemName(boxItem), 368, 15), 15, gold, true);
            string rule = starter ? "캐릭터당 1회   |   교환 불가" :
                farmProduct == 1 ? "미보유 직업 무기 1개" : farmProduct == 0 ? "개척자 장비 2종" : "미보유 세트 구성품 지급";
            Label(new Rect(x + 54, y + 22, 368, 20), rule, 12, originalText);
            y += 55;
            var heading = new Rect(x, y, 100, 24);
            OriginalPiece("chrome", 13, heading);
            Label(heading, boxReceived ? "획득 아이템" : "상자 구성품", 13, Color.white, false, TextAnchor.MiddleCenter);
            if (starter)
                Label(new Rect(x + 106, y, 319, 24), $"레이드 토큰   +{RaidGoldShop.StarterTokens:N0}개", 14, gold, true, TextAnchor.MiddleRight);
            var view = new Rect(x, y + 27, 428, height);
            Fill(view, new Color(.018f, .018f, .022f, .86f));
            boxScroll = GUI.BeginScrollView(view, boxScroll, new Rect(0, 0, 408, Mathf.Max(height, rows * 56)));
            SupplyRow hovered = null;
            for (int i = 0; i < boxRows.Count; i++)
            {
                var row = boxRows[i];
                var r = new Rect(2 + (i % 2) * 204, 1 + (i / 2) * 56, 202, 54);
                bool hover = r.Contains(Event.current.mousePosition);
                if (hover) hovered = row;
                DrawTex(r, NpcUi(hover ? "shop_slot_1" : "shop_slot_0"));
                OriginalItemSlot(new Rect(r.x + 6, r.y + 8, 37, 37), PcEquipIcon(row.Icon), false, false);
                Label(new Rect(r.x + 49, r.y + 6, 150, 20), ShortOriginalName(row.Name, 148, 12), 12, Color.white);
                Label(new Rect(r.x + 49, r.y + 27, 150, 19), ShortOriginalName(row.Detail, 148, 12), 12, boxReceived ? cyan : gold);
            }
            GUI.EndScrollView();
            string line = pending ? "개봉 중…" : boxError ?? (boxReceived ? "아이템을 획득했습니다." :
                boxRows.Count == 0 ? "구성품을 모두 보유하고 있습니다." : "상자 1개를 사용하시겠습니까?");
            if (hovered != null && !pending && boxError == null)
                line = ShortOriginalName(hovered.Name + "   " + hovered.Detail, 420, 13);
            Label(new Rect(x, view.yMax + 5, 428, 25), line, 13, boxError != null ? Color.red : boxReceived ? cyan : originalText, false, TextAnchor.MiddleCenter);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !pending;
            if (boxReceived || boxRows.Count == 0)
            {
                if (OriginalActionButton(new Rect(panel.center.x - 50, panel.yMax - 44, 100, 29), "확인")) CloseSupplyBox();
            }
            else
            {
                if (OriginalActionButton(new Rect(panel.center.x - 108, panel.yMax - 44, 102, 29), "상자 열기")) ConfirmSupplyBox();
                if (OriginalActionButton(new Rect(panel.center.x + 6, panel.yMax - 44, 102, 29), "취소")) CloseSupplyBox();
            }
            GUI.enabled = enabled;
        }

        void OpenFarmShop(int product)
        {
            if (!AtTown || flowPublic || flowBusy || flowMe == null || net?.Dawn == null)
            {
                return;
            }

            inventoryWindow = skillWindow = infoWindow = false;
            boxItem = null;
            farmProduct = product;
            farmScroll = Vector2.zero;
            farmShopOpen = true;
            farmShopResult = null;
            RefreshFarmRows();
            SendFarmRequest(0);
        }

        void SendFarmRequest(int action)
        {
            farmRequestPending = true;
            net.Dawn.SendFlow(new C_FarmShop { Action = action, Product = farmProduct });
        }

        ItemInfo FarmOwned(int id) => flowItems.FirstOrDefault(i => i.TemplateId == id);

        void RefreshFarmRows()
        {
            farmRows.Clear();
            farmSetStats = null;
            var offer = TownSupplyCatalog.Products[farmProduct];
            var doc = PcEquipment(LocalJob);

            if (offer.Set != 0)
            {
                bool group = RaidPcLoadout.GroupSetById(offer.Set) != null; // 2026-11-30 Lv85/90 group set: previewed on the default set
                int previewSet = group ? RaidPcLoadout.PackSingle(offer.Set) : offer.Set;
                int weaponId = group
                    ? RaidPcLoadout.DefaultWeapon(LocalJob)
                    : RaidPcLoadout.SetWeapon(LocalJob, RaidPcLoadout.SetById(offer.Set));
                var kit = RaidPcLoadout.Compute(LocalJob, previewSet, weaponId);
                float factor = RaidPcLoadout.DamageFactor(LocalJob, previewSet, weaponId);
                farmSetStats = $"세트·무기 착용 시  힘 {kit.Stat.Str:N0}   지능 {kit.Stat.Int:N0}   정신력 {kit.Stat.Spr:N0}   기본 장비 대비 피해 ×{factor:0.00}";

                foreach (int id in offer.SetContents(LocalJob))
                {
                    var piece = PcItem(doc, id);
                    var weapon = CatalogWeapon(id);
                    farmRows.Add(new SupplyRow
                    {
                        Id = id,
                        Name = piece?.name ?? weapon?.name ?? id.ToString(),
                        Icon = piece?.icon ?? weapon?.iconPath,
                        Detail = piece?.slotName ?? "무기"
                    });
                }
            }
            else if (farmProduct == 0)
            {
                farmRows.Add(new SupplyRow
                {
                    Id = RaidPcLoadout.FarmEquipment.CoatId,
                    Name = "개척자의 상의",
                    Detail = "힘·지능 +50   정신력 +80",
                    Icon = flowCatalog.armors.FirstOrDefault(a => a.id == 100)?.iconPath
                });
                farmRows.Add(new SupplyRow
                {
                    Id = RaidPcLoadout.FarmEquipment.BootsId,
                    Name = "개척자의 장화",
                    Detail = "힘·지능+20 정신+40 이동+4%",
                    Icon = flowCatalog.armors.FirstOrDefault(a => a.id == 101)?.iconPath
                });
            }
            else if (farmProduct == 1)
            {
                var starter = CatalogWeapon(RaidPcLoadout.DefaultWeapon(LocalJob));
                farmRows.Add(new SupplyRow
                {
                    Id = RaidPcLoadout.FarmEquipment.FirstWeaponId + (int)LocalJob,
                    Name = "개척자 무기",
                    Detail = "물리·마법·독립 공격력 +12%",
                    Icon = starter?.iconPath
                });

                foreach (var w in flowCatalog.weapons.Where(w => w.collectionWeapon && (w.allowedJobMask & (1 << (int)LocalJob)) != 0)
                    .OrderByDescending(w => w.damage)
                    .ThenBy(w => w.id))
                {
                    farmRows.Add(new SupplyRow { Id = w.id, Name = w.name, Detail = w.familyName ?? "무기", Icon = w.iconPath });
                }
            }
            else
            {
                var equipped = flowItems.FirstOrDefault(i => i.Equipped
                    && (CatalogWeapon(i.TemplateId) != null || i.TemplateId == RaidPcLoadout.FarmEquipment.FirstWeaponId + (int)LocalJob));
                farmRows.Add(new SupplyRow
                {
                    Id = equipped?.TemplateId ?? 0,
                    Name = equipped?.DisplayName ?? "장착한 무기 없음",
                    Detail = "강화 1단계당 공격력 +2%p · 최대 +" + RaidUpgradeTable.MaxStep,
                    Icon = equipped?.IconPath
                });
            }
        }

        Vector2 farmListScroll;

        // once-only products already bought by this character (server bit mask, S_FarmShop.PurchasedMask)
        bool FarmPurchased(int product) => TownSupplyCatalog.OncePerCharacter(product)
            && farmShopResult != null
            && (farmShopResult.PurchasedMask & (1L << product)) != 0;

        // 2026-11-30 (user: "이런 상점 리소스 사용"): the original NPC shop layout -- the NPC's window with the 상점 tab and a two-column list
        //  of Interface2/UI/Shop/Shop_slot.img rows (0 normal / 1 selected, 165 x 57, icon box at the left, price under the name);
        //  the chosen box's contents and the buy / open / equip actions sit in a second window beside it.
        void DrawFarmShop()
        {
            if (boxItem != null)
            {
                DrawSupplyBox();
                return;
            }
            var offers = TownSupplyCatalog.Products;
            var offer = offers[farmProduct];
            Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, .45f));
            var shop = new Rect(96, 96, 370, 600);

            if (OriginalChrome(shop, FarmNpcName))
            {
                farmShopOpen = false;
                return;
            }

            OriginalTab(new Rect(shop.x + 12, shop.y + 36, 64, 24), "상점", true);
            Label(
                new Rect(shop.x + 150, shop.y + 36, 206, 24),
                "레이드 토큰  " + (farmShopResult?.Tokens.ToString("N0") ?? "…"),
                13,
                gold,
                true,
                TextAnchor.MiddleRight);
            int shown = 0;

            for (int i = 0; i < offers.Length; i++)
            {
                if (offers[i].Supports(LocalJob))
                {
                    shown++;
                }
            }

            const float slotW = 165, slotH = 57, pitchX = 169, pitchY = 61;
            var listView = new Rect(shop.x + 10, shop.y + 68, 352, 482);
            int rowsTotal = (shown + 1) / 2;
            farmListScroll = GUI.BeginScrollView(
                listView,
                farmListScroll,
                new Rect(0, 0, 336, Mathf.Max(listView.height, rowsTotal * pitchY)));
            int n = 0;

            for (int i = 0; i < offers.Length; i++)
            {
                if (!offers[i].Supports(LocalJob))
                {
                    continue;
                }

                var rect = new Rect(n % 2 * pitchX, n / 2 * pitchY, slotW, slotH);
                n++;

                if (rect.yMax < farmListScroll.y || rect.y > farmListScroll.y + listView.height)
                {
                    continue;
                }

                bool selected = farmProduct == i, bought = FarmPurchased(i);
                DrawTex(rect, NpcUi(selected ? "shop_slot_1" : "shop_slot_0"));
                var icon = FarmProductIcon(i);

                if (icon)
                {
                    WorldDraw.DrawTexture(new Rect(rect.x + 6, rect.y + 6, 28, 28), icon, ScaleMode.ScaleToFit);
                }

                if (TownSupplyCatalog.OncePerCharacter(i))
                {
                    DrawTex(new Rect(rect.x + 4, rect.y + 37, 18, 10), NpcUi("shop_slot_3")); // 한정 tag
                }

                WrapLabel(new Rect(rect.x + 40, rect.y + 3, 122, 32), offers[i].Name, 11, bought ? originalText : Color.white);
                Label(
                    new Rect(rect.x + 40, rect.y + 37, 120, 16),
                    bought ? "구매 완료" : offers[i].Price.ToString("N0") + " 토큰",
                    11,
                    bought ? originalText : gold,
                    false,
                    TextAnchor.MiddleRight);

                if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && !selected && !farmRequestPending)
                {
                    farmProduct = i;
                    farmScroll = Vector2.zero;
                    RefreshFarmRows();
                    offer = offers[i];
                }
            }

            GUI.EndScrollView();
            int count = FarmOwned(offer.Template)?.Count ?? 0;
            bool enabled = GUI.enabled;
            bool allOwned = (offer.Set != 0 || farmProduct == 1) && farmRows.All(row => FarmOwned(row.Id) != null);
            bool boughtOnce = FarmPurchased(farmProduct);
            GUI.enabled = enabled
                && !farmRequestPending
                && farmShopResult != null
                && farmShopResult.Tokens >= offer.Price
                && !allOwned
                && (offer.Set == 0 || count == 0)
                && !boughtOnce;

            if (OriginalActionButton(new Rect(shop.x + 190, shop.yMax - 44, 80, 30), boughtOnce ? "구매 완료" : "구입"))
            {
                SendFarmRequest(1);
            }

            GUI.enabled = enabled;

            if (OriginalActionButton(new Rect(shop.x + 278, shop.yMax - 44, 80, 30), "가방"))
            {
                farmShopOpen = false;
                ToggleOriginalInventory(false);
            }

            // the selected box: contents, rule, open / equip
            var info = new Rect(476, 96, 560, 600);
            OriginalChrome(info, offer.Name, false);
            var group = offer.Set != 0 ? RaidPcLoadout.GroupSetById(offer.Set) : null;
            string rule = group != null ? "미보유 부위를 모두 지급합니다. 착용하면 " + (group.Group == 1
                ? "방어구"
                : group.Group == 2 ? "악세서리" : "특수장비") + " 칸을 이 세트로 바꿉니다." :
                offer.Set != 0 ? "미보유 부위와 세트 무기를 모두 지급합니다. 부위는 세트 단위로 장착합니다." :
                farmProduct == 0 ? "두 부위 모두 지급 · 함께 장착하면 최종 피해 +6%, 공격·캐스트 속도 +4%" :
                farmProduct == 1 ? "목록에서 아직 보유하지 않은 첫 번째 무기 1개를 지급합니다." : FarmReinforceRule();
            WrapLabel(new Rect(info.x + 16, info.y + 38, 528, 34), rule, 12, originalText);
            Label(
                new Rect(info.x + 16, info.y + 70, 528, 22),
                "가격  " + offer.Price + " 토큰    ·    보유  " + count + (TownSupplyCatalog.OncePerCharacter(farmProduct)
                    ? "    ·    캐릭터당 1회"
                    : ""),
                13,
                Color.white);

            if (farmSetStats != null)
            {
                Label(new Rect(info.x + 16, info.y + 94, 528, 22), farmSetStats, 12, gold);
            }

            var view = new Rect(info.x + 12, info.y + 120, 536, 400);
            farmScroll = GUI.BeginScrollView(view, farmScroll, new Rect(0, 0, 514, Mathf.Max(view.height, farmRows.Count * 44)));
            int first = Mathf.FloorToInt(farmScroll.y / 44);

            for (int i = first; i < Mathf.Min(farmRows.Count, first + 11); i++)
            {
                var row = farmRows[i];
                int rowY = i * 44;
                var owned = FarmOwned(row.Id);
                OriginalItemSlot(new Rect(4, rowY, 39, 39), PcEquipIcon(row.Icon), false, owned?.Equipped ?? false);
                Label(new Rect(52, rowY, 360, 21), row.Name, 14, Color.white);
                Label(new Rect(52, rowY + 20, 400, 19), row.Detail, 12, originalText);
                Label(
                    new Rect(420, rowY + 7, 80, 20),
                    owned != null ? "보유" : "미보유",
                    12,
                    owned != null ? cyan : originalText,
                    false,
                    TextAnchor.MiddleRight);
            }

            GUI.EndScrollView();
            bool canEquip = offer.Set != 0 && allOwned;
            GUI.enabled = enabled && !farmRequestPending && (canEquip || count > 0 && !allOwned);
            string action = canEquip ? "부위별 장착" : farmProduct == 2 ? "장착 무기 강화" : "상자 열기";

            if (OriginalActionButton(new Rect(info.x + 16, info.yMax - 44, 184, 30), action))
            {
                if (canEquip) OpenPieceInventory();
                else if (farmProduct != 2)
                {
                    PreviewSupplyBox(FarmOwned(offer.Template), true);
                }
                else
                {
                    SendFarmRequest(2);
                }
            }

            GUI.enabled = enabled;
            string message = farmShopResult?.Result switch
            {
                "Bought" => "구매한 물품이 가방에 들어갔습니다.",
                "Opened" => "상자를 열었습니다. 받은 장비를 가방에서 확인하세요.",
                "Reinforced" => "강화 성공! +" + farmShopResult.ReinforceStep + " 무기가 되었습니다.",
                "ReinforceFailed" => "강화 실패… +" + farmShopResult.ReinforceStep + " 무기가 되었습니다.",
                "ReinforceBroken" => "강화 실패로 무기가 파괴되었습니다. 기본 무기를 장착했습니다.",
                "Funds" => "레이드 토큰이 부족합니다.",
                "WrongJob" => "이 직업은 사용할 수 없습니다.",
                "Missing" => "먼저 상자나 강화권을 구매하세요.",
                "InventoryFull" => "가방 공간이 부족합니다.",
                "CollectionFull" => "구성품을 모두 보유했습니다.",
                "BoxOwned" => "보유한 보급 상자를 먼저 열어 주세요.",
                "PurchasedOnce" => "이 상자는 캐릭터당 한 번만 구매할 수 있습니다.",
                "ReinforceUnavailable" => "강화할 수 있는 무기를 장착하세요. 최대 강화는 +" + RaidUpgradeTable.MaxStep + "입니다.",
                "SaveFailed" => "거래를 저장하지 못했습니다.",
                "TownOnly" => "세리아방에서 이용할 수 있습니다.",
                _ => allOwned ? "구성품을 모두 보유했습니다." : boughtOnce ? "이미 구매한 상자입니다. (캐릭터당 1회)" :
                    TownSupplyCatalog.OncePerCharacter(farmProduct) ? "세트 상자는 캐릭터당 한 번만 구매할 수 있습니다." : "레이드를 클리어하면 보급품 구매에 쓸 토큰을 얻습니다."
            };
            Label(
                new Rect(info.x + 210, info.yMax - 44, 336, 30),
                farmRequestPending ? "거래 내역 확인 중…" : message,
                12,
                cyan,
                false,
                TextAnchor.MiddleLeft);
        }
    }
}
