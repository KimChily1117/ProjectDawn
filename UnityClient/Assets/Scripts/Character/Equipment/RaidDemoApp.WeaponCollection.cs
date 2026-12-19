using ProjectDawn.View;
using System;
using System.Linq;
using Google.Protobuf.Protocol;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool weaponCollectionOpen;
        int weaponCollectionPage, weaponCollectionSelected, weaponClaimPending;
        string weaponCollectionSearch = "", weaponCollectionFamily = "", weaponCollectionStatus = "마을에서 무기를 수령하거나 레이드 보상으로 획득할 수 있습니다.";
        float weaponClaimAt;
        // PC equipment round 2 (user 2026-11-19): the collection = PC weapons the job can equip in the original (Tools/RegisterPcWeapons.py:
        //  Berserker 소검/도/둔기/대검, Muse 선현궁/장궁, one per look); icons are the original 28x28 item icons, families are the .equ folders,
        //  the preview wears the weapon's PC avatar look and the numbers are the original .equ values combat uses (RaidPcLoadout).
        int weaponPreviewFor;
        string weaponPreviewLook;

        string CollectionPreviewLook(EquipmentDef def)
        {
            if (def == null)
            {
                return localLook;
            }

            if (weaponPreviewFor == def.id && weaponPreviewLook != null)
            {
                return weaponPreviewLook;
            }

            weaponPreviewFor = def.id;

            if (LocalJob == CharacterJob.Muse)
            {
                var mm = ParseLook(MuseExplicitLook(IsMuseLook(localLook) ? localLook : AppearanceMuseDefault));

                if (!string.IsNullOrEmpty(def.appearanceWeapon))
                {
                    mm["weapon"] = def.appearanceWeapon;
                }

                weaponPreviewLook = JoinLook(mm);
            } // avatar import: keeps her worn parts
              // 2026-12-01 the new jobs preview the weapon's own look of that job (RaidJobWeaponLooks); no provable look = the worn look as it is
            else if (IsImportedJob(LocalJob))
            {
                var jm = ParseLook(WardrobeJobLook());
                string jw = RaidJobWeaponLooks.Look(
                    LocalJob,
                    def.id == 909190010 + (int)LocalJob ? RaidPcLoadout.DefaultWeapon(LocalJob) : def.id);

                if (!string.IsNullOrEmpty(jw))
                {
                    jm["weapon"] = jw;
                }

                string jl = WardrobeJobBasic;

                foreach (var key in JobWardrobeParts)
                {
                    if (jm.TryGetValue(key, out var jc) && !(key == "skin" && jc == "default"))
                    {
                        jl += "|" + key + ":" + jc;
                    }
                }

                weaponPreviewLook = jl;
            }
            else
            {
                var map = ParseLook(string.IsNullOrEmpty(localLook) ? bk.defaultLook ?? "" : localLook);

                if (!string.IsNullOrEmpty(def.appearanceWeapon))
                {
                    map["weapon"] = def.appearanceWeapon;
                }

                weaponPreviewLook = JoinLook(map);
            }

            return weaponPreviewLook;
        }
        const int WeaponPageSize = 24;
        int collectionValidationStage;
        float collectionValidationAt;
        // PC equipment round 2 QA (--equipment-qa [--equipment-qa-set <id>]): in town, before the auto flow continues, capture the equipment
        //  tab (set row + worn pieces), one set's detail, equip a set (default: the job's second set; its weapon is claimed / equipped too), the
        //  weapon collection and the skill window's 원본 자료 tab; then close the windows. The raid start logs [PC_LOADOUT] with the chosen set.
        int equipmentQaStage;
        float equipmentQaAt;
        const int EquipmentQaDone = 14;

        void EqQaNext(int stage)
        {
            equipmentQaStage = stage;
            equipmentQaAt = Time.unscaledTime;
        }

        bool RunEquipmentQaTown()
        {
            var args = Environment.GetCommandLineArgs();

            if (Array.IndexOf(args, "--equipment-qa") < 0 || equipmentQaStage >= EquipmentQaDone)
            {
                return false;
            }

            if (flowAppearancePending || Time.realtimeSinceStartup - flowAt < 1.5f)
            {
                return true;
            }

            var doc = PcEquipment(LocalJob);

            if (doc == null || doc.sets == null || doc.sets.Length == 0)
            {
                equipmentQaStage = EquipmentQaDone;
                return false;
            }

            int want = doc.sets.Length > 1 ? doc.sets[1].id : doc.sets[0].id;
            int k = Array.IndexOf(args, "--equipment-qa-set");

            if (k >= 0 && k + 1 < args.Length)
            {
                int.TryParse(args[k + 1], out want);
            }

            var set = PcSet(doc, want) ?? doc.sets[0];
            float age = Time.unscaledTime - equipmentQaAt;

            switch (equipmentQaStage)
            {
                // a capture is read at the end of its frame: the window state is changed one stage (.3 s) after each capture, never in the same frame
                case 0:
                    inventoryWindow = true;
                    flowWardrobe = false;
                    weaponCollectionOpen = false;
                    pcEquipView = true;
                    pcEquipSetSelected = 0;
                    pcEquipSelected = 0;
                    EqQaNext(1);
                    break;
                case 1:
                    if (age > 1.5f)
                    {
                        Capture("eq-worn-before.png");
                        EqQaNext(2);
                    }
                    break;
                case 2:
                    if (age > .3f)
                    {
                        pcEquipSetSelected = set.id;
                        EqQaNext(3);
                    }
                    break;
                case 3:
                    if (age > 1.5f)
                    {
                        Capture("eq-set-detail-" + set.id + ".png");
                        EqQaNext(4);
                    }
                    break;
                case 4:
                    if (age > .3f)
                    {
                        foreach (var piece in flowItems)
                            if (!piece.Equipped && Array.IndexOf(set.pieces, piece.TemplateId) >= 0) PiEquip(piece);
                        EqQaNext(5);
                    }
                    break;
                case 5:
                    if (age > 4f)
                    {
                        pcEquipSetSelected = 0;
                        FlowRecord("PcSetWorn set=" + PcCurrentSet + " weapon=" + PcCurrentWeapon + " look=" + localLook);
                        EqQaNext(6);
                    }
                    break;
                case 6:
                    if (age > 1f)
                    {
                        Capture("eq-worn-after.png");
                        EqQaNext(7);
                    }
                    break;
                case 7:
                    if (age > .3f)
                    {
                        weaponCollectionOpen = true;
                        weaponCollectionSelected = PcCurrentWeapon;
                        weaponCollectionPage = 0;
                        EqQaNext(8);
                    }
                    break;
                case 8:
                    if (age > 1.5f)
                    {
                        Capture("eq-weapon-collection.png");
                        EqQaNext(9);
                    }
                    break;
                case 9:
                    if (age > .3f)
                    {
                        weaponCollectionOpen = false;
                        inventoryWindow = false;
                        skillWindow = true;
                        EqQaNext(10);
                    }
                    break;
                case 10:
                    if (age > 1.5f)
                    {
                        Capture("skill-reference-tab.png");
                        EqQaNext(11);
                    }
                    break;
                // 2026-11-20 (set options round, coordinator request): the original inventory (I) + character info (M) windows together
                case 11:
                    if (age > .3f)
                    {
                        skillWindow = false;
                        inventoryWindow = true;
                        pcEquipView = true;
                        infoWindow = true;
                        EqQaNext(12);
                    }
                    break;
                case 12:
                    if (age > 1.5f)
                    {
                        Capture("info-and-inventory.png");
                        EqQaNext(13);
                    }
                    break;
                case 13:
                    if (age > .3f)
                    {
                        inventoryWindow = false;
                        infoWindow = false;
                        equipmentQaStage = EquipmentQaDone;
                        flowEquipped = true;
                        flowAt = Time.realtimeSinceStartup;
                    }
                    break; // flowEquipped: keep the chosen set weapon (the auto flow would re-equip the default)
            }

            return true;
        }

        bool RunCollectionValidationTown()
        {
            if (RunAvatarQaTown())
            {
                return true; // PC avatar import QA (RaidDemoApp.Wardrobe.cs)
            }

            if (RunEquipmentQaTown())
            {
                return true;
            }

            if (RunWalkQaTown())
            {
                return true; // 2026-11-20 --walk-qa
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--collection-validation") < 0 || collectionValidationStage >= 4)
            {
                return false;
            }

            if (flowAppearancePending || Time.realtimeSinceStartup - flowAt < 1.5f)
            {
                return true;
            }

            var def = flowCatalog.weapons.First(w => w.collectionWeapon
                && (w.allowedJobMask & (1 << (int)LocalJob)) != 0
                && w.weaponFamily == (LocalJob == CharacterJob.Muse ? "sbow" : "hsword"));
            var owned = flowItems.FirstOrDefault(i => i.TemplateId == def.id);

            if (collectionValidationStage == 0)
            {
                ClaimCollectionWeapon(def.id);
                collectionValidationStage = 1;
                return true;
            }

            if (collectionValidationStage == 1 && owned != null)
            {
                inventoryWindow = true;
                flowWardrobe = false;
                weaponCollectionOpen = true;
                weaponCollectionSelected = def.id;
                collectionValidationAt = Time.unscaledTime;
                collectionValidationStage = 2;
            }
            else if (collectionValidationStage == 2 && Time.unscaledTime - collectionValidationAt > 2)
            {
                Capture("collection-obtained.png");
                net.Dawn.SendFlow(new C_EquipItem { ItemDbId = owned.ItemDbId, Equipped = true });
                collectionValidationAt = Time.unscaledTime;
                collectionValidationStage = 3;
            }
            else if (collectionValidationStage == 3 && owned != null && owned.Equipped && Time.unscaledTime - collectionValidationAt > 2)
            {
                Capture("collection-equipped.png");
                FlowRecord("CollectionEquipped " + def.id + " " + flowMe.Appearance);
                inventoryWindow = false;
                weaponCollectionOpen = false;
                flowEquipped = true;
                flowAt = Time.realtimeSinceStartup;
                collectionValidationStage = 4;
            }

            return true;
        }

        void WeaponClaimResult(S_ClaimWeapon result)
        {
            if (result.TemplateId == weaponClaimPending)
            {
                weaponClaimPending = 0;
            }

            switch (result.Result)
            {
                case "Claimed":
                    weaponCollectionStatus = "무기를 받았습니다. 장착하면 능력치와 외형이 함께 바뀝니다.";
                    break;
                case "AlreadyOwned":
                    weaponCollectionStatus = "이미 보유한 무기입니다. 가방에서 장착할 수 있습니다.";
                    break;
                case "WrongJob":
                    weaponCollectionStatus = "현재 직업이 착용할 수 없는 무기입니다.";
                    break;
                case "TownOnly":
                    weaponCollectionStatus = "마을에서 매칭을 시작하기 전에 수령해 주세요.";
                    break;
                case "InventoryFull":
                    weaponCollectionStatus = "가방이 가득 찼습니다. (최대 512칸)";
                    break;
                default:
                    weaponCollectionStatus = "수령하지 못했습니다. 잠시 후 다시 시도해 주세요.";
                    break;
            }

            if (result.ItemDbId > 0)
            {
                originalSelectedItem = result.ItemDbId;
            }

            FlowRecord("WeaponClaim " + result.TemplateId + " " + result.Result);
        }

        void ClaimCollectionWeapon(int template)
        {
            if (!AtTown || flowBusy || weaponClaimPending != 0)
            {
                return;
            }

            weaponClaimPending = template;
            weaponClaimAt = Time.unscaledTime;
            weaponCollectionStatus = "무기를 받고 있습니다…";
            net.Dawn.SendFlow(new C_ClaimWeapon { TemplateId = template });
        }

        Texture2D CollectionIcon(EquipmentDef def)
        {
            Texture2D icon;

            if (!originalWindowTextures.TryGetValue(def.iconPath, out icon))
            {
                originalWindowTextures[def.iconPath] = icon = DnfRaidDemo.RaidDemoApp.LoadContentTexture(def.iconPath);
            }

            return icon;
        }

        void DrawWeaponCollection()
        {
            if (flowCatalog == null)
            {
                return;
            }

            if (weaponClaimPending != 0 && Time.unscaledTime - weaponClaimAt > 12)
            {
                weaponClaimPending = 0;
                weaponCollectionStatus = "응답이 늦어지고 있습니다. 다시 수령해도 중복 지급되지 않습니다.";
            }

            var all = flowCatalog.weapons.Where(w => w.collectionWeapon && (w.allowedJobMask & (1 << (int)LocalJob)) != 0).ToArray();
            var filtered = all.Where(w => (weaponCollectionFamily == "" || w.weaponFamily == weaponCollectionFamily)
                && (weaponCollectionSearch == "" || (w.name ?? "").IndexOf(
                    weaponCollectionSearch,
                    StringComparison.OrdinalIgnoreCase) >= 0))
                .ToArray();
            var selected = all.FirstOrDefault(w => w.id == weaponCollectionSelected) ?? filtered.FirstOrDefault();

            if (selected != null)
            {
                weaponCollectionSelected = selected.id;
            }

            Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, .35f));

            if (OriginalChrome(new Rect(95, 45, 1090, 710), "무기 도감 · " + JobName(LocalJob)))
            {
                weaponCollectionOpen = false;
                inventoryWindow = false;
            }

            if (OriginalActionButton(new Rect(115, 84, 160, 30), "가방으로 돌아가기"))
            {
                weaponCollectionOpen = false;
            }

            Label(
                new Rect(300, 82, 840, 34),
                "보유 " + all.Count(w => flowItems.Any(i => i.TemplateId == w.id)) + " / " + all.Length + "  ·  수령은 무기마다 한 번, 장착은 마을에서",
                15,
                originalText);
            Label(new Rect(535, 130, 95, 28), "이름 검색", 15, originalText);
            string search = GUI.TextField(new Rect(630, 129, 510, 30), weaponCollectionSearch, 60);

            if (search != weaponCollectionSearch)
            {
                weaponCollectionSearch = search;
                weaponCollectionPage = 0;
            }

            var families = all.GroupBy(w => w.weaponFamily).Select(g => g.First()).ToArray();

            for (int i = 0; i <= families.Length; i++)
            {
                string key = i == 0 ? "" : families[i - 1].weaponFamily;
                string label = i == 0 ? "전체" : families[i - 1].familyName;

                if (OriginalTab(new Rect(535 + i % 6 * 102, 172 + i / 6 * 32, 96, 26), label, key == weaponCollectionFamily))
                {
                    weaponCollectionFamily = key;
                    weaponCollectionPage = 0;
                }
            }

            int pages = Math.Max(1, (filtered.Length + WeaponPageSize - 1) / WeaponPageSize);
            weaponCollectionPage = Mathf.Clamp(weaponCollectionPage, 0, pages - 1);
            var visible = filtered.Skip(weaponCollectionPage * WeaponPageSize).Take(WeaponPageSize).ToArray();

            for (int i = 0; i < visible.Length; i++)
            {
                var def = visible[i];
                Rect cell = new Rect(535 + i % 4 * 153, 246 + i / 4 * 64, 146, 58);
                var owned = flowItems.FirstOrDefault(x => x.TemplateId == def.id);
                OriginalItemSlot(new Rect(cell.x, cell.y, 50, 50), CollectionIcon(def), selected?.id == def.id, owned?.Equipped ?? false);
                Label(
                    new Rect(cell.x + 54, cell.y, 90, 33),
                    ShortOriginalName(def.name, 89, 11),
                    11,
                    selected?.id == def.id ? gold : originalText);
                Label(
                    new Rect(cell.x + 54, cell.y + 32, 90, 20),
                    owned == null ? "미보유" : owned.Equipped ? "장착 중" : "보유",
                    10,
                    owned == null ? Color.gray : cyan);

                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                {
                    weaponCollectionSelected = def.id;
                }
            }

            if (OriginalActionButton(new Rect(535, 649, 100, 29), "이전"))
            {
                weaponCollectionPage = Math.Max(0, weaponCollectionPage - 1);
            }

            Label(
                new Rect(647, 649, 380, 29),
                (weaponCollectionPage + 1) + " / " + pages + " 페이지 · " + filtered.Length + "종",
                14,
                originalText,
                false,
                TextAnchor.MiddleCenter);

            if (OriginalActionButton(new Rect(1040, 649, 100, 29), "다음"))
            {
                weaponCollectionPage = Math.Min(pages - 1, weaponCollectionPage + 1);
            }

            if (selected != null)
            {
                var owned = flowItems.FirstOrDefault(i => i.TemplateId == selected.id);
                Label(new Rect(122, 140, 380, 54), selected.name, 20, gold, true, TextAnchor.MiddleCenter);
                // round 2: the character in the current PC look wearing this weapon's PC avatar weapon (equipping sets the same weapon look)
                string preview = CollectionPreviewLook(selected);
                WorldDraw.BeginGroup(new Rect(122, 200, 380, 236));

                if (LocalJob == CharacterJob.Muse)
                {
                    DrawMuseIdle(new Vector2(193, 225), 1.85f, 1, Color.white, false, preview);
                }
                else
                {
                    DrawAvatar(
                        preview,
                        PlayerFrame(new RaidMotion.Pose("idle", Time.unscaledTime, false, 1)),
                        new Vector2(193, 225),
                        1.85f,
                        1,
                        Color.white);
                }

                WorldDraw.EndGroup();
                var pc = RaidPcLoadout.ItemById(selected.id);
                bool magic = LocalJob == CharacterJob.Muse;

                if (pc != null)
                {
                    Label(
                        new Rect(135, 446, 360, 84),
                        (magic
                            ? "마법 공격력 " + pc.MagicalAttack.ToString("N0")
                            : "물리 공격력 " + pc.PhysicalAttack.ToString("N0")) + "   " + (magic
                            ? "지능 +" + pc.Int.ToString("0") + "  정신력 +" + pc.Spr.ToString("0")
                            : "힘 +" + pc.Str.ToString("0")) + "\n공격 속도 " + pc.AttackSpeed.ToString("+0.#;-0.#;0") + "%    이동 속도 " + pc.MoveSpeed.ToString("+0.#;-0.#;0") + "%\n피해 배율(기본 무기 대비) ×" + RaidPcLoadout.DamageFactor(
                                LocalJob,
                                PcCurrentSet,
                                selected.id)
                                .ToString("0.000"),
                        15,
                        originalText);
                }

                Label(
                    new Rect(135, 529, 360, 50),
                    "원작 .equ 수치 · 레벨 " + selected.level + " · " + selected.familyName + "\n장착하면 외형과 전투 수치가 함께 바뀝니다",
                    12,
                    Color.gray);
                bool old = GUI.enabled;
                GUI.enabled = old && AtTown && !flowBusy && weaponClaimPending == 0;

                if (OriginalActionButton(new Rect(135, 592, 360, 36), owned == null ? "무료 보급 받기" : owned.Equipped ? "장착 중" : "장착하기"))
                {
                    if (owned == null)
                    {
                        ClaimCollectionWeapon(selected.id);
                    }
                    else if (!owned.Equipped)
                    {
                        net.Dawn.SendFlow(new C_EquipItem { ItemDbId = owned.ItemDbId, Equipped = true });
                    }
                }

                GUI.enabled = old;
            }

            Label(new Rect(128, 704, 1000, 30), weaponCollectionStatus, 14, cyan);
        }
    }
}
