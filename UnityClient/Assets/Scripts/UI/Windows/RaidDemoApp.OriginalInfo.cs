using ProjectDawn.View;
using System;
using System.Linq;
using System.Collections.Generic;
using Google.Protobuf.Protocol;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-20 (user: "원작 인벤토리 랑 인포창(캐릭터 능력치 닉네임 , 아이템) 보이도록"): the original PC inventory (I) and character info (M)
    //  RaidDemoApp.UiInfo.cs follow-up 5); this file keeps their data (slots, tooltips, bag, stats, equip / unequip, the PC preview).
    //  Layouts: ui/inventory/iteminventorywindow_2021 + inventory_item_2021 + item_pocket + inventory_bottom_2021 (inventory),
    //  ui/characterinfowindow/characterinfowindow_2021 + characterinfo_2021 (info), ui/inventory/tooltips/avatarinventooltip (tooltip chrome).
    //  The xui space (1067 x 600, same as the select screen) is scaled uniformly into the 1280 x 800 layout (x 1.1996, 40 px from the top).
    //  The popup frame (TileType 5 / 14) is engine-drawn and not in the data (미확인): the project's original windowcommon chrome is used.
    //  Contents come from our data only: nickname / job / level of the character, the PC loadout (set pieces + weapon, RaidPcLoadout) in the
    //  slots, the server's items (flowItems) in the bag; equip / unequip use the existing C_EquipItem. Stats the game does not compute are
    //  left blank (Research/ORIGINAL-INFO-INVENTORY-20261120.md, 미확인 list). No LINQ and no per-frame string building in the draw code:
    //  texts are rebuilt only when their inputs change.
    public sealed partial class RaidDemoApp
    {
        bool infoWindow;

        void ToggleOriginalInfo()
        {
            infoWindow = !infoWindow;
        }

        // ---- equipment slots -------------------------------------------------------------------------------------------------------------
        // slot order; positions: inventory_item_2021 Group 1101 cells (+ Group Pos 1,2) / characterinfo_2021 IControl 140..153. Which cell
        //  holds which part is read from the slot silhouettes (Inventory.img #21, profile.img #14, the special art #19/#20/#122, #27/#28/#61) (판독)
        static readonly string[] piSlotKeys =
        {
            "shoulder",
            "coat",
            "pants",
            "belt",
            "shoes",
            "weapon",
            "title",
            "wrist",
            "amulet",
            "support",
            "ring",
            "earring",
            "magicstone"
        };
        const int PiWeaponSlot = 5;
        readonly Texture2D[] piSlotIcon = new Texture2D[13];
        readonly long[] piSlotTip = new long[13];
        int piSlotJob = -1, piSlotSet = -1, piSlotWeapon = -1;
        PcEqDoc piSlotDoc;

        // tooltip keys: kind << 32 | id  (1 = PC .equ item of the job file, 2 = collection weapon, 3 = set, 4 = server item by template)
        static long PiKey(int kind, int id) => ((long)kind << 32) | (uint)id;

        int piSlotRevision;
        readonly int[] piSlotDbIds = new int[13];

        void PiRefreshSlots()
        {
            PiRefreshBag();
            var doc = PcEquipment(LocalJob);
            if ((int)LocalJob == piSlotJob && doc == piSlotDoc && piSlotRevision == piBagSig) return;
            int set = PcCurrentSet, weapon = PcEquippedWeapon();
            piSlotJob = (int)LocalJob;
            piSlotSet = set;
            piSlotWeapon = weapon;
            piSlotDoc = doc;
            piSlotRevision = piBagSig;
            Array.Clear(piSlotDbIds, 0, 13);
            Array.Clear(piSlotIcon, 0, 13);
            Array.Clear(piSlotTip, 0, 13);
            var look = RlLookOf(LocalJob);
            if (look != null && look.titleItem > 0)
                piSlotIcon[Array.IndexOf(piSlotKeys, "title")] = PcEquipIcon("ReferenceLook/icon_title_" + look.titleItem);
            foreach (var item in flowItems)
            {
                if (!item.Equipped || PiIsSetToken(item.TemplateId)) continue;
                string slot = RaidPcLoadout.EquipmentSlot(item.TemplateId);
                if (slot == null && CatalogWeapon(item.TemplateId) != null) slot = "weapon";
                int index = Array.IndexOf(piSlotKeys, slot);
                if (index < 0) continue;
                piSlotDbIds[index] = item.ItemDbId;
                piSlotTip[index] = PiItemKey(item);
                piSlotIcon[index] = PcEquipIcon(PcItem(doc, item.TemplateId)) ?? PiItemIcon(item);
            }
        }

        // ---- tooltip (avatarinventooltip.xui: TooltipEquipment/ToolTip.img #7 nine-patch 4..26, width 239) ------------------------------
        sealed class PiTip
        {
            public string title, sub, body;
            public bool remy;
            public Color color;
            public float bodyH;
            public Texture2D icon;
        }
        readonly Dictionary<long, PiTip> piTips = new Dictionary<long, PiTip>();

        PiTip PiTipOf(long key)
        {
            PiTip t;

            if (piTips.TryGetValue(key, out t))
            {
                return t;
            }

            t = new PiTip { title = "", sub = "", body = "", color = Color.white };
            int kind = (int)(key >> 32), id = (int)(uint)key;
            var doc = PcEquipment(LocalJob);
            var sb = new System.Text.StringBuilder();

            if (kind == 1)
            {
                var it = PcItem(doc, id);

                if (it != null)
                {
                    t.title = it.name;
                    t.color = PcRarityColor(it.rarity);
                    t.icon = PcEquipIcon(it);
                    t.sub = it.slotName + "  " + it.rarityName + "  레벨 " + it.level + " 이상";

                    if (it.physicalAttack + it.addPhysicalAttack != 0)
                    {
                        sb.Append("물리 공격력 ")
                            .Append((it.physicalAttack + it.addPhysicalAttack).ToString(it.physicalAttack > 0 ? "N0" : "+0;-0"))
                            .Append('\n');
                    }

                    if (it.magicalAttack + it.addMagicalAttack != 0)
                    {
                        sb.Append("마법 공격력 ")
                            .Append((it.magicalAttack + it.addMagicalAttack).ToString(it.magicalAttack > 0 ? "N0" : "+0;-0"))
                            .Append('\n');
                    }

                    if (it.independentAttack + it.addIndependentAttack != 0)
                    {
                        sb.Append("독립 공격력 ")
                            .Append((it.independentAttack + it.addIndependentAttack).ToString(it.independentAttack > 0 ? "N0" : "+0;-0"))
                            .Append('\n');
                    }

                    if (it.physicalDefense + it.addPhysicalDefense > 0)
                    {
                        sb.Append("물리 방어력 ").Append((it.physicalDefense + it.addPhysicalDefense).ToString("N0")).Append('\n');
                    }

                    if (it.magicalDefense + it.addMagicalDefense > 0)
                    {
                        sb.Append("마법 방어력 ").Append((it.magicalDefense + it.addMagicalDefense).ToString("N0")).Append('\n');
                    }

                    if (it.str + it.addStr != 0)
                    {
                        sb.Append("힘 +").Append((it.str + it.addStr).ToString("0")).Append('\n');
                    }

                    if (it.@int + it.addInt != 0)
                    {
                        sb.Append("지능 +").Append((it.@int + it.addInt).ToString("0")).Append('\n');
                    }

                    if (it.vit + it.addVit != 0)
                    {
                        sb.Append("체력 +").Append((it.vit + it.addVit).ToString("0")).Append('\n');
                    }

                    if (it.spr + it.addSpr != 0)
                    {
                        sb.Append("정신력 +").Append((it.spr + it.addSpr).ToString("0")).Append('\n');
                    }

                    if (it.attackSpeed + it.addAttackSpeed != 0)
                    {
                        sb.Append("공격 속도 ").Append(Pct(it.attackSpeed + it.addAttackSpeed)).Append('\n');
                    }

                    if (it.castSpeed + it.addCastSpeed != 0)
                    {
                        sb.Append("캐스트 속도 ").Append(Pct(it.castSpeed + it.addCastSpeed)).Append('\n');
                    }

                    if (it.moveSpeed + it.addMoveSpeed != 0)
                    {
                        sb.Append("이동 속도 ").Append(Pct(it.moveSpeed + it.addMoveSpeed)).Append('\n');
                    }

                    if (it.element != 0)
                    {
                        sb.Append("모든 속성 강화 +").Append(it.element).Append("  (미적용)\n");
                    }

                    if (it.physicalCrit != 0)
                    {
                        sb.Append("물리 크리티컬 +").Append(it.physicalCrit).Append("  (미적용)\n");
                    }

                    if (it.damage != 0)
                    {
                        sb.Append("피해 증가 ").Append(it.damage.ToString("N0")).Append("  (미적용)\n");
                    }

                    if (it.level == 85)
                    {
                        sb.Append("Lv85 보정 적용 (사용자 승인 비원작 보정)\n");
                    }

                    string text = ((string.IsNullOrEmpty(it.explain)
                        ? ""
                        : it.explain.Replace("\\n", "\n")) + (string.IsNullOrEmpty(it.flavor)
                        ? ""
                        : "\n\n" + it.flavor.Replace("\\n", "\n"))).Replace("%%", "%");

                    if (text.Length > 0)
                    {
                        sb.Append('\n').Append(text);
                    }
                }
            }
            else if (kind == 2)
            {
                var def = CatalogWeapon(id);
                var w = RaidPcLoadout.ItemById(id);
                t.title = def != null ? def.name : id.ToString();
                t.color = PcRarityColor(def?.rarity ?? 0);
                t.icon = PcEquipIcon(def?.iconPath);
                t.sub = "무기  " + (def?.familyName ?? "") + "  레벨 " + (def?.level ?? 0) + " 이상";

                if (w != null)
                {
                    if (w.PhysicalAttack > 0)
                    {
                        sb.Append("물리 공격력 ").Append(w.PhysicalAttack.ToString("N0")).Append('\n');
                    }

                    if (w.MagicalAttack > 0)
                    {
                        sb.Append("마법 공격력 ").Append(w.MagicalAttack.ToString("N0")).Append('\n');
                    }

                    if (w.IndependentAttack > 0)
                    {
                        sb.Append("독립 공격력 ").Append(w.IndependentAttack.ToString("N0")).Append('\n');
                    }

                    if (w.Str != 0)
                    {
                        sb.Append("힘 +").Append(w.Str.ToString("0")).Append('\n');
                    }

                    if (w.Int != 0)
                    {
                        sb.Append("지능 +").Append(w.Int.ToString("0")).Append('\n');
                    }

                    if (w.Spr != 0)
                    {
                        sb.Append("정신력 +").Append(w.Spr.ToString("0")).Append('\n');
                    }

                    if (w.AttackSpeed != 0)
                    {
                        sb.Append("공격 속도 ").Append(w.AttackSpeed.ToString("+0.#;-0.#;0")).Append("%\n");
                    }

                    if (w.MoveSpeed != 0)
                    {
                        sb.Append("이동 속도 ").Append(w.MoveSpeed.ToString("+0.#;-0.#;0")).Append("%\n");
                    }
                }

                // 2026-11-30 the weapon's original option lines (Tools/RegisterNewJobWeapons.py); each says why it is not applied yet
                if (RaidPcLoadout.WeaponOptionText.TryGetValue(id, out var options))
                {
                    foreach (var line in options)
                    {
                        sb.Append(line).Append('\n');
                    }
                }

                if (def != null && !string.IsNullOrEmpty(def.pcSource))
                {
                    sb.Append('\n').Append(def.pcSource);
                }
            }
            else if (kind == 3)
            {
                var s = PcSet(doc, id);
                var gs = s == null ? PcGroupSet(doc, id) : null;

                if (gs != null)
                { // 2026-11-30 Lv85/90 group set
                    var piece = gs.pieces != null && gs.pieces.Length > 0 ? PcItem(doc, gs.pieces[0]) : null;
                    bool worn = RaidPcLoadout.GroupPart(PcCurrentSet, gs.group)?.Id == gs.id;
                    t.title = gs.name;
                    t.color = PcRarityColor(4);
                    t.icon = PcEquipIcon(piece);
                    t.sub = "레벨 " + gs.level + " " + gs.groupName + " 세트  " + gs.pieces.Length + "부위" + (worn ? "  착용 중" : "");

                    foreach (int pid in gs.pieces)
                    {
                        var it = PcItem(doc, pid);

                        if (it != null)
                        {
                            sb.Append(it.slotName).Append("  ").Append(it.name).Append('\n');
                            string opt = PcPieceOptionSummary(pid); // 2026-12-10 [import ability script] source options

                            if (opt.Length > 0)
                            {
                                sb.Append("   부위 옵션: ").Append(opt).Append('\n');
                            }
                        }
                    }

                    if (gs.finalDamage != null)
                    {
                        foreach (float f in gs.finalDamage)
                        {
                            sb.Append("세트 효과: 최종 데미지 ").Append(f.ToString("0.#")).Append("% 증가\n");
                        }
                    }

                    if (gs.attackSpeed != 0)
                    {
                        sb.Append("세트 효과: 공격 속도 +").Append(gs.attackSpeed.ToString("0.#")).Append("%\n");
                    }

                    if (gs.moveSpeed != 0)
                    {
                        sb.Append("세트 효과: 이동 속도 +").Append(gs.moveSpeed.ToString("0.#")).Append("%\n");
                    }

                    if (gs.castSpeed != 0)
                    {
                        sb.Append("세트 효과: 캐스팅 속도 +").Append(gs.castSpeed.ToString("0.#")).Append("%\n");
                    }

                    var st = gs.stats; // 2026-11-30 set-block stats (원본 수치, 보정 없음), applied in RaidPcLoadout.Compute
                    if (st != null)
                    {
                        if (st.str != 0 || st.@int != 0)
                        {
                            sb.Append("세트 효과: 힘 +")
                                .Append(st.str.ToString("0"))
                                .Append("  지능 +")
                                .Append(st.@int.ToString("0"))
                                .Append('\n');
                        }

                        if (st.vit != 0 || st.spr != 0)
                        {
                            sb.Append("세트 효과: 체력 +")
                                .Append(st.vit.ToString("0"))
                                .Append("  정신력 +")
                                .Append(st.spr.ToString("0"))
                                .Append('\n');
                        }

                        if (st.physicalAttack != 0 || st.magicalAttack != 0 || st.independentAttack != 0)
                        {
                            sb.Append("세트 효과: 물리 공격력 +")
                                .Append(st.physicalAttack.ToString("0"))
                                .Append("  마법 공격력 +")
                                .Append(st.magicalAttack.ToString("0"))
                                .Append("  독립 공격력 +")
                                .Append(st.independentAttack.ToString("0"))
                                .Append('\n');
                        }

                        if (st.hpMax != 0 || st.mpMax != 0)
                        {
                            sb.Append("세트 효과: HP MAX +")
                                .Append(st.hpMax.ToString("0"))
                                .Append("  MP MAX +")
                                .Append(st.mpMax.ToString("0"))
                                .Append('\n');
                        }
                    }

                    if (gs.unapplied != null && gs.unapplied.Length > 0)
                    {
                        sb.Append("미적용 세트 옵션: ").Append(string.Join(", ", gs.unapplied)).Append('\n');
                    }

                    sb.Append("Lv" + gs.level + " 수치 보정 적용 (사용자 승인 비원작 보정)\n");
                    sb.Append(gs.groupName).Append(" 장비를 모두 착용하면 세트 효과가 적용됩니다.");

                    if (!worn)
                    {
                        sb.Append("\n인벤토리에서 각 부위를 우클릭하여 장착하세요.");
                    }
                }

                if (s != null)
                {
                    var piece = s.pieces != null && s.pieces.Length > 0 ? PcItem(doc, s.pieces[0]) : null;
                    t.title = s.name;
                    t.color = PcRarityColor(piece != null ? piece.rarity : 4);
                    t.icon = PcEquipIcon(piece);
                    t.sub = "레벨 " + s.level + " 세트  " + (s.pieces != null
                        ? s.pieces.Length
                        : 0) + "부위" + (s.id == PcCurrentSet ? "  착용 중" : "");
                    sb.Append(PcSetText(s));

                    if (s.id != PcCurrentSet)
                    {
                        sb.Append("\n장비 탭에서 원하는 부위를 우클릭하여 장착합니다.");
                    }
                }
            }
            else if (kind == 4)
            {
                ItemInfo item = null;

                foreach (var i in flowItems)
                {
                    if (i.TemplateId == id)
                    {
                        item = i;
                        break;
                    }
                }

                if (item != null)
                {
                    t.title = PiItemName(item);
                    t.icon = PiItemIcon(item);
                    t.sub = item.Equipped ? "장착 중" : "";

                    int tab = RaidGoldShop.Pocket(id);
                    if (tab > 0)
                    {
                        t.sub = PiPocketNames[tab] + (RaidGoldShop.TradeableAttach(id) ? "  |  거래 가능" : "  |  거래 불가");
                        if (IsSupplyBox(id))
                        {
                            if (id == RaidGoldShop.StarterId)
                            {
                                sb.AppendLine("<color=#FFCE73>캐릭터당 1회 · 교환 불가</color>");
                                sb.AppendLine($"레이드 토큰 {RaidGoldShop.StarterTokens:N0}개");
                                sb.AppendLine($"큐브 조각 5종 각 {RaidGoldShop.StarterCubes:N0}개");
                                sb.AppendLine($"골드 {RaidGoldShop.StarterGold:N0}");
                            }
                            sb.AppendLine("<color=#A7D6F0>세리아방에서 우클릭하면 구성품을 확인합니다.</color>");
                        }
                        if (RaidGoldShop.IsRemy(id))
                        {
                            bool bound = id == RaidGoldShop.BoundRemyId;
                            t.remy = true;
                            t.title = RaidGoldShop.RemyName;
                            t.color = new Color32(195, 153, 255, 255);
                            t.sub = "레어";
                            sb.AppendLine("<color=#F3F1ED>소모품                         쿨타임 : 10초</color>");
                            sb.AppendLine(bound ? "<color=#FFA059>계정귀속</color>" : "<color=#FFA059>교환 가능 · 교환 후 계정귀속</color>");
                            sb.AppendLine();
                            sb.AppendLine("<color=#A7D6F0>＜ 사용 효과 ＞");
                            sb.AppendLine("  HP가 30% 회복됩니다.");
                            sb.AppendLine("  MP가 30% 회복됩니다.");
                            sb.AppendLine("  해로운 상태이상이 회복됩니다.");
                            sb.AppendLine("모든 레벨에 적용 됩니다.</color>");
                            sb.AppendLine();
                            sb.AppendLine("<color=#C9C3BB>나의 손길이 닿는 자, 모든 시련에서\n벗어날지어다. - 레미디오스</color>");
                            sb.AppendLine();
                            sb.AppendLine("던전 1번 키 · 지급분 10개 우선 사용");
                        }
                        sb.Append("보유 수량  ").Append(flowItems.Where(i => i.TemplateId == id).Sum(i => (long)i.Count).ToString("N0")).Append("개");
                    }
                    if (item.PhysicalAttack != 0)
                    {
                        sb.Append("물리 공격력 +").Append(item.PhysicalAttack).Append('\n');
                    }

                    if (item.PhysicalDefence != 0)
                    {
                        sb.Append("물리 방어력 +").Append(item.PhysicalDefence).Append('\n');
                    }

                    if (item.MoveSpeedPercent != 0)
                    {
                        sb.Append("이동 속도 ").Append(item.MoveSpeedPercent.ToString("+0.#;-0.#;0")).Append("%\n");
                    }

                    if (item.AttackSpeedPercent != 0)
                    {
                        sb.Append("공격 속도 ").Append(item.AttackSpeedPercent.ToString("+0.#;-0.#;0")).Append("%\n");
                    }
                }
            }

            if (kind == 1 || kind == 2)
            {
                sb.Append(PiSlotHas(key) ? "\n\n오른쪽 클릭(인벤토리): 장착 해제" : "\n\n오른쪽 클릭: 장착");
            }

            t.body = sb.ToString().TrimEnd('\n');
            t.bodyH = -1; // measured on first IMGUI draw (info window); the uGUI tooltip measures its own Text
            piTips[key] = t;
            return t;
        }

        bool PiSlotHas(long key)
        {
            for (int i = 0; i < 13; i++)
            {
                if (piSlotTip[i] == key)
                {
                    return true;
                }
            }

            return false;
        }
        // ---- bag (item_pocket.xui, 8 columns of 31 x 31) ---------------------------------------------------------------------------------
        readonly List<ItemInfo> piBag = new List<ItemInfo>();
        readonly List<ItemInfo>[] piPockets = Enumerable.Range(0, 6).Select(_ => new List<ItemInfo>()).ToArray();
        List<ItemInfo> PiVisibleItems => piPockets[piPocket];
        int piBagSig = int.MinValue, piPocket, piRow;
        static readonly Comparison<ItemInfo> PiBagOrder = (a, b) => a.Slot != b.Slot
            ? a.Slot.CompareTo(b.Slot)
            : a.ItemDbId.CompareTo(b.ItemDbId);
        readonly Dictionary<int, Texture2D> piIcons = new Dictionary<int, Texture2D>();

        static bool PiIsSetToken(int template) => template > PcSetTokenBase && template < PcSetTokenBase + 1000000;

        void PiRefreshBag()
        {
            int sig = 17 + (int)LocalJob * 7;

            foreach (var i in flowItems)
            {
                sig = unchecked(sig * 31 + i.TemplateId * 397 + i.ItemDbId * 7 + i.Count * 3 + i.Reinforcement * 2 + (i.Equipped ? 1 : 0));
            }

            if (sig == piBagSig)
            {
                return;
            }

            piBagSig = sig;
            piBag.Clear();
            piTips.Clear();
            foreach (var i in flowItems)
            {
                if (i.Equipped || PiIsSetToken(i.TemplateId)) continue;
                piBag.Add(i);
            }

            piBag.Sort(PiBagOrder);
            foreach (var tab in piPockets) tab.Clear();
            foreach (var item in piBag) piPockets[RaidGoldShop.Pocket(item.TemplateId)].Add(item);
            piRow = Mathf.Clamp(piRow, 0, Mathf.Max(0, (PiVisibleItems.Count + 7) / 8 - 4));
        }

        long PiItemKey(ItemInfo i)
        {
            if (PiIsSetToken(i.TemplateId))
            {
                return PiKey(3, i.TemplateId - PcSetTokenBase);
            }

            if (PcItem(PcEquipment(LocalJob), i.TemplateId) != null)
            {
                return PiKey(1, i.TemplateId);
            }

            if (RaidPcLoadout.ItemById(i.TemplateId) != null)
            {
                return PiKey(2, i.TemplateId);
            }

            return PiKey(4, i.TemplateId);
        }

        Texture2D PiItemIcon(ItemInfo i)
        {
            Texture2D tex;

            if (piIcons.TryGetValue(i.TemplateId, out tex))
            {
                return tex;
            }

            if (PiIsSetToken(i.TemplateId))
            {
                var doc = PcEquipment(LocalJob);
                var s = PcSet(doc, i.TemplateId - PcSetTokenBase);
                var g = PcGroupSet(doc, i.TemplateId - PcSetTokenBase);
                var pieces = s?.pieces ?? g?.pieces;
                tex = pieces != null && pieces.Length > 0 ? PcEquipIcon(PcItem(doc, pieces[0])) : null;
            }
            else
            {
                string path = i.IconPath;

                if (string.IsNullOrEmpty(path))
                {
                    path = CatalogWeapon(i.TemplateId)?.iconPath;
                }

                if (string.IsNullOrEmpty(path) && flowCatalog?.armors != null)
                {
                    foreach (var a in flowCatalog.armors)
                    {
                        if (a.id == i.TemplateId)
                        {
                            path = a.iconPath;
                            break;
                        }
                    }
                }

                tex = PcEquipIcon(path);
            }

            piIcons[i.TemplateId] = tex;
            return tex;
        }

        string PiItemName(ItemInfo i)
        {
            if (!string.IsNullOrEmpty(i.DisplayName))
            {
                return i.DisplayName;
            }

            var w = CatalogWeapon(i.TemplateId);

            if (w != null)
            {
                return w.name;
            }

            if (flowCatalog?.armors != null)
            {
                foreach (var a in flowCatalog.armors)
                {
                    if (a.id == i.TemplateId)
                    {
                        return a.name;
                    }
                }
            }

            return "장비 " + i.TemplateId;
        }
        bool PiCanEquip => flowMode && AtTown && !flowBusy && !originalWindowsPreview && net?.Dawn != null;

        void PiEquip(ItemInfo i)
        {
            if (!PiCanEquip || i == null)
            {
                return;
            }

            if (IsSupplyBox(i.TemplateId))
            {
                PreviewSupplyBox(i, false);
                return;
            }
            int box = Array.FindIndex(TownSupplyCatalog.Products, offer => offer.Template == i.TemplateId);

            if (box >= 0)
            {
                OpenFarmShop(box);
                return;
            }

            if (PiIsSetToken(i.TemplateId) || i.Equipped) return;
            if (flowItems.Exists(row => row.Equipped && PiIsSetToken(row.TemplateId)) &&
                RaidPcLoadout.EquipmentSlot(i.TemplateId) != "weapon")
            {
                flowStatus = "장비를 나눌 공간이 부족합니다. 가방을 11칸 비우고 캐릭터를 다시 선택하세요.";
                return;
            }
            net.Dawn.SendFlow(new C_EquipItem { ItemDbId = i.ItemDbId, Equipped = true });
            FlowRecord("PcInventoryEquip " + i.TemplateId);
        }

        void PiUnequip(int slot)
        {
            if (!PiCanEquip || (uint)slot >= piSlotDbIds.Length) return;
            int id = piSlotDbIds[slot];
            if (id <= 0 || !flowItems.Exists(i => i.ItemDbId == id && i.Equipped)) return;
            net.Dawn.SendFlow(new C_EquipItem { ItemDbId = id, Equipped = false });
            FlowRecord("PcInventoryUnequip db=" + id);
        }

        // ---- character preview (feet at xui IControl CharInfoPos / 1199, clipped to CharInfoClipArea / CharClipArea) ---------------------
        void PiCharacter(Rect clip, float footX, float footY)
        {
            WorldDraw.BeginGroup(clip);
            var foot = new Vector2(footX - clip.x, footY - clip.y);
            string look = flowMe != null && !string.IsNullOrEmpty(flowMe.Appearance) ? flowMe.Appearance : localLook;
            DrawReferenceAuraAt(LocalJob, foot, 1f, 1, false); // 2026-12-11 worn aura (user: town + inventory; RaidDemoApp.ReferenceLook.cs)

            if (IsImportedJob(LocalJob))
            {
                DrawImportedPose(LocalJob, "idle", Time.unscaledTime, foot, 1f, 1, Color.white, look: look);
            }
            else if (LocalJob == CharacterJob.Muse)
            {
                DrawMuseIdle(foot, 1f, 1, Color.white, false, look);
            }
            else if (!string.IsNullOrEmpty(look))
            {
                DrawAvatar(look, PlayerFrame(new RaidMotion.Pose("idle", Time.unscaledTime, false, 1)), foot, 1f, 1, Color.white);
            }

            DrawReferenceAuraAt(LocalJob, foot, 1f, 1, true);
            WorldDraw.EndGroup();
        }

        // ---- inventory window (I) -----------------------------------------------------------------------------------------------------------
        // 2026-12-06 phase 4.9 follow-up 3 (task 2): the window is the uGUI view RaidDemoApp.UiInventory.cs. This OnGUI call (same callers as
        //  the old IMGUI window) only refreshes the data, stamps the frame and renders the character preview for it.
        void DrawPcInventoryWindow()
        {
            PiRefreshSlots();
            PiRefreshBag();

            if (Event.current.type == EventType.Repaint)
            {
                uiInvStamp = Time.frameCount;
                UiInvRenderCharacter();
            }
        }
        static readonly string[] PiPocketNames = { "장비", "소모품", "재료", "전문재료", "퀘스트", "큐브" };   // <20::inventory_item_tab01..05>

        // ---- character info window (M) --------------------------------------------------------------------------------------------------
        // stat rows: labels are original strings (String/Etc.kor.str log_id_3..17, String/UI.kor.str ItemUpgradeAttackTypeWarning_08);
        //  the CNTree 104 row layout itself is engine-drawn (미확인: 2 columns x 8 rows of 18 px inside TreeWidth 254 x TreeHeight 144).
        //  the label of stat id 0..0x22 (145eb4810) is a numeric string from the encrypted dstr.dat (loader 147565110 -> 147565340), not
        static readonly string[] PiStatLabels = { "HP", "MP", "힘", "지능", "체력", "정신력", "물리공격", "마법공격",
                                            "독립 공격력", "물리방어", "마법방어", "물리크리티컬", "마법크리티컬", "공격속도", "캐스팅속도", "이동속도" };
        readonly string[] piStatValues = new string[16];
        RaidPcLoadout.FarmEquipment piFarm;
        int piStatJob = -1, piStatSet = -1, piStatWeapon = -1;
        float piStatKazan = -1;
        string piNameLine = "", piJobLine = "";
        int piNameJob = -1;
        string piNameFor;

        void PiRefreshStats()
        {
            bool has = RaidPcLoadout.Has(LocalJob);
            var me = !AtTown && sim != null && net != null ? PlayerById(net.LocalPlayerId) : null;
            float kazan = has && me != null && sim.Mode == EncounterMode.Fighting ? RaidPcLoadout.StrBonus(sim, me) : 0f;
            int set = has ? (me?.PcSetId ?? PcEquippedSet()) : 0, weapon = has ? (me?.PcWeaponId ?? PcEquippedWeapon()) : 0;
            var farm = me != null ? me.FarmGear : WornFarmGear();
            // 2026-12-11 (user: "인던전에서 오른걸로 비교 ... 게임 분석 적용해서 어떤 가산수치 들어가면 초록 컬러로"): the speed rows show what the
            //  simulation applies -- in a fight RaidSimulation.LiveAttack/Cast/MoveRate (passives, party / job buffs, set procs, VP, 해피한 기분),
            //  elsewhere the always-on passives (RaidJobPassiveSpeed + the Muse's own 유명세). Rows above the worn total turn green.
            //  2026-12-11 (user: "스탯들 전체에 저렇게 적용"): every row the simulation raises in a fight -- 힘·지능 + 카잔 and the Muse buffs
            //  (러블리 템포 / 온 더 스테이지 / 피날레 strength, MuseRules.StatBuffs), 물리·마법·독립 공격 + the 러블리 템포 attack, HP MAX + 메인
            //  스타 (+10 % of the pool). The other buffs of this game are damage / speed multipliers, not stat points (no row of their own).
            bool live = has && me != null && sim.Mode == EncounterMode.Fighting;
            float liveAtk = 0f, liveCast = 0f, liveMove = 0f, buffStat = 0f, buffAttack = 0f, hpRate = 1f;

            if (live)
            {
                liveAtk = (sim.LiveAttackRate(me) - 1f) * 100f;
                liveCast = (sim.LiveCastRate(me) - 1f) * 100f;
                liveMove = (sim.LiveMoveRate(me) - 1f) * 100f;

                if (me.Hp > 0 && !me.Departed)
                {
                    MuseRules.StatBuffs(me, sim.TickIndex, out _, out buffStat, out buffAttack);
                }

                float star = me.MuseBuffs.MainStarMaxHpBonus;
                hpRate = star > 0f && me.MaxHp > star ? me.MaxHp / (me.MaxHp - star) : 1f;
            }

            // one decimal is what the rows show: smaller changes do not rebuild the texts
            long liveKey = live
                ? ((((long)Mathf.Round(liveAtk * 10f) * 10000L + (long)Mathf.Round(liveCast * 10f)) * 10000L + (long)Mathf.Round(liveMove * 10f)) * 1000003L
                    + (long)Mathf.Round(buffStat) * 7919L + (long)Mathf.Round(buffAttack) * 104729L + (long)Mathf.Round(hpRate * 1000f))
                : -1L;

            if (piFarm.Equals(farm)
                && (int)LocalJob == piStatJob
                && set == piStatSet
                && weapon == piStatWeapon
                && kazan == piStatKazan
                && liveKey == piStatLive
                && piStatValues[0] != null)
            {
                return;
            }

            piFarm = farm;
            piStatJob = (int)LocalJob;
            piStatSet = set;
            piStatWeapon = weapon;
            piStatKazan = kazan;
            piStatLive = liveKey;

            // a stat this game does not compute shows the original empty value <20::characterInfo_init_value> "-"
            for (int i = 0; i < 16; i++)
            {
                piStatValues[i] = "-";
                piStatBuffed[i] = false;
            }

            if (!has)
            {
                return;
            }

            var t = RaidPcLoadout.Compute(LocalJob, set, weapon, farm);
            // HP / MP = the loadout HP MAX / MP MAX (.chr base + items + set blocks); the combat pools are separate (HP is a 100 scale, MP RaidPcLoadout.BaseMana)
            PiStatRow(0, t.Stat.Hp, t.Stat.Hp * hpRate);
            PiStatRow(1, t.Stat.Mp, t.Stat.Mp);
            PiStatRow(9, t.PhysicalDefense, t.PhysicalDefense);   // the items' 물리 방어력 sum (마법방어 / 크리티컬 are not computed -> "-")
            // 힘 / 지능 / 체력 / 정신력 = .chr level-115 base + set pieces + weapon + reference loadout (+ 카잔 / Muse buffs in a fight)
            PiStatRow(6, t.WeaponPhysical, t.WeaponPhysical + buffAttack);
            PiStatRow(7, t.WeaponMagical, t.WeaponMagical + buffAttack);
            PiStatRow(8, t.WeaponIndependent, t.WeaponIndependent + buffAttack);
            PiStatRow(2, t.Stat.Str, t.Stat.Str + kazan + buffStat);
            PiStatRow(3, t.Stat.Int, t.Stat.Int + kazan + buffStat);
            PiStatRow(4, t.Stat.Vit, t.Stat.Vit);
            PiStatRow(5, t.Stat.Spr, t.Stat.Spr);

            if (!live)
            {
                // town / windows preview: the always-on passives on top of the worn totals
                piPassiveProbe.Job = LocalJob;
                float muse = LocalJob == CharacterJob.Muse ? RaidJobPassiveSpeed.MusePopularityAura : 0f;
                liveAtk = t.AttackSpeed + (RaidJobPassiveSpeed.Attack(piPassiveProbe) + muse) * 100f;
                liveCast = t.CastSpeed + (RaidJobPassiveSpeed.Cast(piPassiveProbe) + muse) * 100f;
                liveMove = t.MoveSpeed + (RaidJobPassiveSpeed.Move(piPassiveProbe) + muse) * 100f;
            }

            PiSpeedRow(13, t.AttackSpeed, liveAtk);
            PiSpeedRow(14, t.CastSpeed, liveCast);
            PiSpeedRow(15, t.MoveSpeed, liveMove);
        }

        readonly bool[] piStatBuffed = new bool[16];
        readonly PlayerState piPassiveProbe = new PlayerState();
        long piStatLive = long.MinValue;

        // worn = equipment + reference loadout (RaidPcLoadout.Compute); value = what applies now; green when something adds on top
        void PiSpeedRow(int row, float worn, float value)
        {
            piStatValues[row] = value.ToString("0.0") + "%";
            piStatBuffed[row] = value > worn + .05f;
        }

        void PiStatRow(int row, float worn, float value)
        {
            piStatValues[row] = value.ToString("N0");
            piStatBuffed[row] = value >= worn + .5f;
        }

        // 2026-12-06 phase 4.9 follow-up 5: the window is the uGUI view RaidDemoApp.UiInfo.cs. This OnGUI call (same callers as the old IMGUI
        //  window: town, raid, the windows preview) only refreshes the data, stamps the frame and renders the character preview for it.
        void DrawOriginalInfoWindow()
        {
            if (flowMode && !AtTown && !AtRaid)
            {
                infoWindow = false;
                return;
            }

            EnsureUwTick();
            PiRefreshSlots();
            PiRefreshBag();
            PiRefreshStats();
            PiRefreshNameLine();

            if (Event.current.type == EventType.Repaint)
            {
                uiInfoStamp = Time.frameCount;
                UiInfoRenderCharacter();
            }
        }

        void PiRefreshNameLine()
        {
            if (piNameJob == (int)LocalJob && ReferenceEquals(piNameFor, flowCharacter))
            {
                return;
            }

            piNameJob = (int)LocalJob;
            piNameFor = flowCharacter;
            var doc = PcEquipment(LocalJob);
            int level = doc != null ? doc.level : 0;
            // 레벨 표기 위치·형식 미확인: CharacterNameText carries "Lv.N name"
            piNameLine = (level > 0 ? "Lv." + level + " " : "") + (flowCharacter ?? "");
            piJobLine = IsImportedJob(LocalJob)
                ? JobName(LocalJob)
                : LocalJob == CharacterJob.Muse ? pcMuseStages[2] : pcBerserkerStages[2];   // growtype names (String/Character.kor.str)
        }
    }
}
