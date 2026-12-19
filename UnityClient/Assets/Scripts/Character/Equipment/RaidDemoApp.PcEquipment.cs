using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using UnityEngine;
namespace DnfRaidDemo
{
    // v140 (user 2026-11-12: "스텟 시스템이랑 장비까지 다 가지고오자. 장비는 임의로 가지고와줘"): the inventory's equipment tab shows the job's
    //  original PC equipment (Resources/PcEquipment/<job>.json + icons, Tools/ImportPcEquipment.py) -- the set combat uses (RaidPcLoadout) --
    //  with the original names, icons, explain texts and numbers; the server's items are listed under "보유 장비".
    // PC equipment round 2 (user decisions 2026-11-19): the first row lists the job's selectable sets (original icons of a set piece); a
    //  set is chosen by equipping its server token (C_EquipItem, one set token equipped at a time) and, when owned, its weapon. The rows
    //  below show the chosen set's pieces and the equipped weapon (collection weapons included). Lv85 numbers are shown original with the
    //  user-approved correction factor next to them.
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class PcEqBase
        {
            public float hp, mp, str, @int, vit, spr, hitRecovery;
            public string source;
        }

        [Serializable]
        class PcEqItem
        {
            public int id, rarity, level, setIndex, element;
            public string slot, slotName, name, explain, flavor, rarityName, icon, source;
            public float str,
                @int,
                vit,
                spr,
                addStr,
                addInt,
                addVit,
                addSpr,
                physicalAttack,
                physicalAttackMin,
                magicalAttack,
                independentAttack,
                physicalDefense,
                magicalDefense;
            public float addPhysicalAttack, addMagicalAttack, addIndependentAttack, addPhysicalDefense, addMagicalDefense, addPhysicalCrit; // 2026-11-30 [add *] (same field in the engine)
            public float attackSpeed,
                castSpeed,
                moveSpeed,
                addAttackSpeed,
                addCastSpeed,
                addMoveSpeed,
                physicalCrit,
                hpMax,
                mpMax,
                hpRate,
                mpRate,
                damage,
                buffPower,
                skillBonus,
                cooltimeReduce,
                damageReduce;
        }

        [Serializable]
        class PcEqSet
        {
            public int id, level, weapon, element;
            public string name, finalDamageSource, elementKind;
            public bool isDefault, lv85;
            public float finalDamage;
            public int[] pieces;
            public string[] unapplied, triggered, tiers;
        }

        [Serializable]
        class PcEqGroupStats
        {
            public float str, @int, vit, spr, physicalAttack, magicalAttack, independentAttack, hpMax, mpMax;
        }

        [Serializable]
        class PcEqGroupSet
        {
            public int id, level, group;
            public string name, groupName;
            public int[] pieces;
            public float[] finalDamage;
            public float attackSpeed, moveSpeed, castSpeed;
            public PcEqGroupStats stats;
            public string[] unapplied;
        }

        [Serializable]
        class PcEqDoc
        {
            public string job;
            public int level, defaultSet, defaultWeapon;
            public PcEqBase @base;
            public PcEqSet[] sets;
            public PcEqGroupSet[] groupSets;
            public PcEqItem[] items;
            public string[] notes;
        }
        const int PcSetTokenBase = 900000000;
        readonly Dictionary<CharacterJob, PcEqDoc> pcEquipDocs = new Dictionary<CharacterJob, PcEqDoc>();
        bool pcEquipView = true;
        int pcEquipSelected, pcEquipSetSelected;
        Vector2 pcEquipDetailScroll;

        PcEqDoc PcEquipment(CharacterJob job)
        {
            PcEqDoc doc;

            if (!pcEquipDocs.TryGetValue(job, out doc))
            {
                if (IsImportedJob(job))
                {
                    string path = ImportedJobPath(JobKey(job) + "-equipment.json");
                    doc = System.IO.File.Exists(path) ? JsonUtility.FromJson<PcEqDoc>(System.IO.File.ReadAllText(path)) : null;
                    pcEquipDocs[job] = doc;
                    return doc;
                }

                var t = Resources.Load<TextAsset>("PcEquipment/" + (job == CharacterJob.Muse ? "muse" : "berserker"));
                pcEquipDocs[job] = doc = t == null ? null : JsonUtility.FromJson<PcEqDoc>(t.text);
            }

            return doc != null && doc.items != null && doc.items.Length > 0 ? doc : null;
        }

        Texture2D PcEquipIcon(string icon)
        {
            if (string.IsNullOrEmpty(icon))
            {
                return null;
            }

            Texture2D texture;

            if (originalWindowTextures.TryGetValue(icon, out texture))
            {
                return texture;
            }

            if (icon == RaidGoldShop.RemyIcon)
            {
                // Reuse the 28 px PNG already packaged for the HUD, including before the first raid.
                if (!originalHud.TryGetValue("potionRemy", out texture))
                {
                    var png = Resources.Load<TextAsset>(icon);
                    if (png == null) return null;
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, png.bytes))
                    {
                        Destroy(texture);
                        return null;
                    }
                    texture.filterMode = FilterMode.Point;
                    texture.wrapMode = TextureWrapMode.Clamp;
                }
            }
            else texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture(icon);

            if (texture == null && icon.StartsWith("PcEquipment/weapons/", StringComparison.Ordinal))
            {
                int id;

                if (int.TryParse(icon.Substring("PcEquipment/weapons/".Length), out id))
                {
                    string path = ImportedJobPath(id + ".png");

                    if (System.IO.File.Exists(path))
                    {
                        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

                        if (DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, System.IO.File.ReadAllBytes(path)))
                        {
                            texture.filterMode = FilterMode.Point;
                        }
                        else
                        {
                            Destroy(texture);
                            texture = null;
                        }
                    }
                }
            }

            originalWindowTextures[icon] = texture;
            return texture;
        }

        Texture2D PcEquipIcon(PcEqItem item) => item == null ? null : PcEquipIcon(item.icon);

        static Color PcRarityColor(int rarity) => rarity == 4
            ? new Color(1f, .706f, 0f)
            : rarity == 6 ? new Color(1f, .47f, 0f) : rarity == 3 ? new Color(1f, .38f, .78f) : new Color(.92f, .86f, .7f);

        static string Pct(float tenths) => (tenths / 10f).ToString("+0.#;-0.#;0") + "%";

        // the server's equipped set token / weapon (0 = none: RaidPcLoadout resolves to the job default like the raid start does)
        RaidPcLoadout.FarmEquipment WornFarmGear()
        {
            var gear = new RaidPcLoadout.FarmEquipment();

            foreach (var i in flowItems)
            {
                if (i.Equipped)
                {
                    gear.Include(i.TemplateId, i.Reinforcement);
                }
            }

            return gear;
        }

        // 2026-11-30: the full set token packed with the worn Lv85/90 group-set tokens (same rule as the server, PcLoadoutItems.EquippedSet)
        int PcEquippedSet()
        {
            int full = 0, armor = 0, accessory = 0, special = 0;
            var parts = new RaidPcLoadout.EquippedParts();

            foreach (var i in flowItems)
            {
                if (!i.Equipped) continue;
                if (!PiIsSetToken(i.TemplateId))
                {
                    parts.Put(i.TemplateId);
                    continue;
                }

                int id = i.TemplateId - PcSetTokenBase;
                var g = RaidPcLoadout.GroupSetById(id);

                if (g != null)
                {
                    if (g.Group == 1) armor = id;
                    if (g.Group == 2) accessory = id;
                    if (g.Group == 3) special = id;
                }
                else
                {
                    full = id;
                }
            }

            if ((armor | accessory | special) == 0)
            {
                return full == 0 && flowMode ? parts.SetId() : full;
            }

            return RaidPcLoadout.Pack(full != 0 ? full : RaidPcLoadout.DefaultSet, armor, accessory, special);
        }

        static PcEqGroupSet PcGroupSet(PcEqDoc doc, int id)
        {
            if (doc?.groupSets != null)
            {
                foreach (var x in doc.groupSets)
                {
                    if (x.id == id)
                    {
                        return x;
                    }
                }
            }

            return null;
        }

        // 2026-12-10: one line of a piece's applied original options -- 최종 데미지 from its [import ability script] source
        //  (RaidPcLoadout.PieceOption, multiplied in FinalRate) and the all-skill cool time of RaidCooldownData (각성기 제외); "" when none
        static string PcPieceOptionSummary(int id)
        {
            var sb = new System.Text.StringBuilder();
            var po = RaidPcLoadout.PieceOption(id);

            if (po?.FinalDamage != null)
            {
                foreach (float f in po.FinalDamage)
                {
                    sb.Append(sb.Length > 0 ? ", " : "").Append("최종 데미지 +").Append(f.ToString("0.#")).Append('%');
                }
            }

            float[] cd;

            if (RaidCooldownData.ById.TryGetValue(id, out cd) && cd[0] != 0f)
            {
                sb.Append(sb.Length > 0 ? ", " : "")
                    .Append("스킬 쿨타임 ")
                    .Append(cd[0].ToString("0.#"))
                    .Append("% (각성기 제외")
                    .Append(RaidCooldownOptions.Enabled ? ")" : " · 꺼짐)");
            }

            return sb.ToString();
        }

        int PcEquippedWeapon()
        {
            foreach (var i in flowItems)
            {
                if (i.Equipped && RaidPcLoadout.WeaponAllowed(LocalJob, i.TemplateId))
                {
                    return i.TemplateId;
                }
            }

            return 0;
        }
        int PcCurrentSet => RaidPcLoadout.ResolveSet(LocalJob, PcEquippedSet());
        int PcCurrentWeapon => RaidPcLoadout.ResolveWeapon(LocalJob, PcEquippedWeapon());

        // loops, no LINQ: these run every frame while the window is open
        EquipmentDef CatalogWeapon(int id)
        {
            if (flowCatalog?.weapons != null)
            {
                foreach (var w in flowCatalog.weapons)
                {
                    if (w.id == id)
                    {
                        return w;
                    }
                }
            }

            return null;
        }

        static PcEqItem PcItem(PcEqDoc doc, int id)
        {
            if (doc?.items != null)
            {
                foreach (var x in doc.items)
                {
                    if (x.id == id)
                    {
                        return x;
                    }
                }
            }

            return null;
        }

        static PcEqSet PcSet(PcEqDoc doc, int id)
        {
            if (doc?.sets != null)
            {
                foreach (var x in doc.sets)
                {
                    if (x.id == id)
                    {
                        return x;
                    }
                }
            }

            return null;
        }
        readonly List<int> pcGridIds = new List<int>();
        readonly Dictionary<int, string> pcSetText = new Dictionary<int, string>();

        void OpenPieceInventory()
        {
            if (!AtTown || flowBusy) return;
            farmShopOpen = weaponCollectionOpen = false;
            inventoryWindow = true;
            piPocket = piRow = 0;
        }

        bool DrawPcEquipmentGrid(Rect grid)
        {
            var doc = PcEquipment(LocalJob);

            if (doc == null)
            {
                return false;
            }

            int current = PcCurrentSet, weaponId = PcCurrentWeapon;
            var sets = doc.sets ?? new PcEqSet[0];

            for (int i = 0; i < 8; i++)
            {
                Rect box = new Rect(grid.x + i % 8 * 29, grid.y, 28, 28);
                var s = i < sets.Length ? sets[i] : null;
                var piece = s != null && s.pieces != null && s.pieces.Length > 0 ? PcItem(doc, s.pieces[0]) : null;
                OriginalItemSlot(box, PcEquipIcon(piece), s != null && pcEquipSetSelected == s.id, s != null && s.id == current);

                if (s != null && GUI.Button(box, new GUIContent("", s.name), GUIStyle.none))
                {
                    pcEquipSetSelected = s.id;
                    pcEquipSelected = 0;
                    pcEquipDetailScroll = Vector2.zero;
                }
            }

            var ids = pcGridIds;
            ids.Clear();
            ids.Add(weaponId);

            ids.AddRange(RaidPcLoadout.WornPieces(current, WornFarmGear().Parts));

            for (int i = 0; i < 48; i++)
            {
                Rect box = new Rect(grid.x + i % 8 * 29, grid.y + 58 + i / 8 * 29, 28, 28);
                int id = i < ids.Count ? ids[i] : 0;
                var item = id != 0 ? PcItem(doc, id) : null;
                Texture2D icon = item != null ? PcEquipIcon(item) : id != 0 ? PcEquipIcon(CatalogWeapon(id)?.iconPath) : null;
                OriginalItemSlot(box, icon, id != 0 && id == pcEquipSelected, id != 0);

                if (id != 0 && GUI.Button(box, new GUIContent("", item?.name ?? CatalogWeapon(id)?.name ?? ""), GUIStyle.none))
                {
                    pcEquipSelected = id;
                    pcEquipSetSelected = 0;
                    pcEquipDetailScroll = Vector2.zero;
                }
            }

            return true;
        }

        float PcLv85Scale(int id, Func<RaidPcLoadout.Scale, float> pick)
        {
            foreach (var c in RaidPcLoadout.Lv85CorrectionScale)
            {
                if (c.Id == id)
                {
                    return pick(c);
                }
            }

            return 0f;
        }

        void DrawPcSetDetail(Rect detail, PcEqDoc doc, PcEqSet s)
        {
            var piece = s.pieces != null && s.pieces.Length > 0 ? PcItem(doc, s.pieces[0]) : null;
            OriginalItemSlot(new Rect(detail.x + 18, detail.y + 44, 48, 48), PcEquipIcon(piece), false, s.id == PcCurrentSet);
            GUI.Label(
                new Rect(detail.x + 80, detail.y + 40, 262, 40),
                s.name,
                new GUIStyle(Style(15, PcRarityColor(4), true)) { wordWrap = true });
            Label(
                new Rect(detail.x + 80, detail.y + 78, 262, 18),
                "레벨 " + s.level + " 세트  ·  " + s.pieces.Length + "부위" + (s.isDefault ? "  ·  기본" : ""),
                11,
                originalText);
            string text;

            if (!pcSetText.TryGetValue(s.id, out text))
            {
                pcSetText[s.id] = text = PcSetText(s);
            }

            var wrap = new GUIStyle(Style(11, originalText)) { wordWrap = true };
            float h = wrap.CalcHeight(new GUIContent(text), 314);
            Rect view = new Rect(detail.x + 18, detail.y + 104, 330, detail.height - 160);
            pcEquipDetailScroll = GUI.BeginScrollView(view, pcEquipDetailScroll, new Rect(0, 0, 314, Mathf.Max(view.height, h)));
            GUI.Label(new Rect(0, 0, 314, h), text, wrap);
            GUI.EndScrollView();
            bool old = GUI.enabled;
            GUI.enabled = old && flowMode && AtTown && !flowBusy && !originalWindowsPreview;

            if (OriginalActionButton(new Rect(detail.x + 18, detail.yMax - 48, 324, 31), "인벤토리에서 부위별 장착"))
                OpenPieceInventory();
        }

        string PcSetText(PcEqSet s)
        {
            var w = CatalogWeapon(s.weapon);
            float factor = RaidPcLoadout.DamageFactor(LocalJob, s.id, s.weapon);
            var sb = new System.Text.StringBuilder();
            sb.Append("세트 무기: ").Append(w != null ? w.name : s.weapon.ToString()).Append('\n');
            sb.Append("피해 배율(기본 세트 대비): ×").Append(factor.ToString("0.000")).Append('\n');

            if (s.lv85)
            {
                sb.Append("Lv85 보정(사용자 승인 비원작 보정, \"85 수치를 115 수준으로 보정\"): 힘·지능·정신력 ×")
                    .Append(PcLv85Scale(s.id, c => c.Str).ToString("0.###"))
                    .Append(", 세트 무기 공격력 ×")
                    .Append(PcLv85Scale(s.weapon, c => LocalJob == CharacterJob.Muse ? c.MagicalAttack : c.PhysicalAttack)
                        .ToString("0.###"))
                    .Append('\n');
            }

            sb.Append("\n[적용] ");

            if (s.finalDamage > 0)
            {
                sb.Append("최종 데미지 ").Append(s.finalDamage.ToString("0.#")).Append("% 증가 (").Append(s.finalDamageSource).Append(")\n");
            }
            else
            {
                sb.Append("부위 기본 수치(힘·지능·정신력·속도)만\n");
            }

            if (s.element != 0)
            {
                sb.Append("\n[미적용] 속성 강화 ").Append(s.elementKind).Append(" +").Append(s.element).Append(" (속성 시스템 없음)\n");
            }

            foreach (var u in s.unapplied ?? new string[0])
            {
                sb.Append("\n[미적용] ").Append(u).Append('\n');
            }

            foreach (var t in s.triggered ?? new string[0])
            {
                sb.Append("\n[미구현 · 다음 차수] ").Append(t).Append('\n');
            }

            return sb.ToString();
        }

        void DrawPcEquipmentDetail(Rect detail)
        {
            var doc = PcEquipment(LocalJob);
            OriginalChrome(detail, "장비 정보 (원작)", false);

            if (doc == null)
            {
                return;
            }

            var set = pcEquipSetSelected != 0 ? PcSet(doc, pcEquipSetSelected) : null;

            if (set != null)
            {
                DrawPcSetDetail(detail, doc, set);
                return;
            }

            int id = pcEquipSelected != 0 ? pcEquipSelected : PcCurrentWeapon;
            var it = PcItem(doc, id);

            if (it == null)
            {
                DrawPcWeaponDetail(detail, id);
                return;
            }

            OriginalItemSlot(new Rect(detail.x + 18, detail.y + 44, 48, 48), PcEquipIcon(it), false, true);
            GUI.Label(
                new Rect(detail.x + 80, detail.y + 40, 262, 40),
                it.name,
                new GUIStyle(Style(15, PcRarityColor(it.rarity), true)) { wordWrap = true });
            Label(
                new Rect(detail.x + 80, detail.y + 78, 262, 18),
                it.slotName + "  ·  " + it.rarityName + "  ·  레벨 " + it.level + " 이상",
                11,
                originalText);
            var lines = new List<KeyValuePair<string, Color>>();

            void L(string s, Color c)
            {
                lines.Add(new KeyValuePair<string, Color>(s, c));
            }

            Color on = Color.white, off = new Color(.55f, .55f, .55f);
            float k = it.level == 85 ? PcLv85Scale(it.slot == "weapon" ? it.id : PcCurrentSet, c => c.Str) : 0f;

            if (it.physicalAttack > 0)
            {
                L(
                    "물리 공격력 " + (it.physicalAttack + it.addPhysicalAttack).ToString("N0") + "   (품질 최상 · 범위 " + (it.physicalAttackMin + it.addPhysicalAttack).ToString("N0") + "~" + (it.physicalAttack + it.addPhysicalAttack).ToString("N0") + ")",
                    on);
            }
            else if (it.addPhysicalAttack != 0)
            {
                L("물리 공격력 " + it.addPhysicalAttack.ToString("+0;-0"), on);
            }

            if (it.magicalAttack + it.addMagicalAttack != 0)
            {
                L("마법 공격력 " + (it.magicalAttack + it.addMagicalAttack).ToString(it.magicalAttack > 0 ? "N0" : "+0;-0"), on);
            }

            if (it.independentAttack + it.addIndependentAttack != 0)
            {
                L("독립 공격력 " + (it.independentAttack + it.addIndependentAttack).ToString(it.independentAttack > 0 ? "N0" : "+0;-0"), on);
            }

            if (it.physicalDefense + it.addPhysicalDefense > 0)
            {
                L("물리 방어력 " + (it.physicalDefense + it.addPhysicalDefense).ToString("N0"), on);
            }

            if (it.magicalDefense + it.addMagicalDefense > 0)
            {
                L("마법 방어력 " + (it.magicalDefense + it.addMagicalDefense).ToString("N0"), on);
            }

            if (it.str + it.addStr != 0)
            {
                L("힘 +" + (it.str + it.addStr).ToString("0"), on);
            }

            if (it.@int + it.addInt != 0)
            {
                L("지능 +" + (it.@int + it.addInt).ToString("0"), on);
            }

            if (it.vit + it.addVit != 0)
            {
                L("체력 +" + (it.vit + it.addVit).ToString("0"), on);
            }

            if (it.spr + it.addSpr != 0)
            {
                L("정신력 +" + (it.spr + it.addSpr).ToString("0"), on);
            }

            if (k > 0)
            {
                L("Lv85 보정(사용자 승인 비원작): 힘·지능·정신력" + (it.slot == "weapon" ? "·공격력" : "") + " 배율 적용 (×" + k.ToString("0.###") + "~)", cyan);
            }

            if (it.attackSpeed + it.addAttackSpeed != 0)
            {
                L("공격 속도 " + Pct(it.attackSpeed + it.addAttackSpeed), on);
            }

            if (it.castSpeed + it.addCastSpeed != 0)
            {
                L("캐스트 속도 " + Pct(it.castSpeed + it.addCastSpeed), on);
            }

            if (it.moveSpeed + it.addMoveSpeed != 0)
            {
                L("이동 속도 " + Pct(it.moveSpeed + it.addMoveSpeed), on);
            }

            if (it.element != 0)
            {
                L("모든 속성 강화 +" + it.element + "   (미적용)", off);
            }

            if (it.physicalCrit != 0)
            {
                L("물리 크리티컬 +" + it.physicalCrit + "   (단위 미확인 · 미적용)", off);
            }

            if (it.damage != 0)
            {
                L("피해 증가 " + it.damage.ToString("N0") + "   (공식 미확인 · 미적용)", off);
            }

            // 2026-12-01: the 115 pieces' [skill bonus rate] multiplies by slot (RaidSetEffects.PieceFinalRate, all outfits)
            if (it.skillBonus != 0)
            {
                L("최종 데미지 " + it.skillBonus + "% 증가   (부위 옵션 · 적용)", on);
            }

            // 2026-12-10: the piece's own original options -- [import ability script] source 최종 데미지 (RaidPcLoadout.PieceOption) and
            //  every cool time option of RaidCooldownData (top-level tags + always-on appendages), multiplied with the project flat -30 %
            var po = RaidPcLoadout.PieceOption(it.id);

            if (po?.FinalDamage != null)
            {
                foreach (float f in po.FinalDamage)
                {
                    L("최종 데미지 " + f.ToString("0.#") + "% 증가   (원본 부위 옵션 · 적용)", on);
                }
            }

            if (po?.MpCost != null)
            {
                foreach (float f in po.MpCost)
                {
                    L("스킬 MP 소모량 " + f.ToString("0.#") + "% 증가   (MP 소모 규칙 없음 · 미적용)", off);
                }
            }

            float[] cd;

            if (RaidCooldownData.ById.TryGetValue(it.id, out cd))
            {
                Color cdColor = RaidCooldownOptions.Enabled ? on : off;
                string state = RaidCooldownOptions.Enabled ? "적용 · 일괄 -30%와 곱" : "꺼짐";

                if (cd[0] != 0)
                {
                    L("스킬 쿨타임 " + (-cd[0]).ToString("0.#") + "% 감소 (각성기 제외)   (" + state + ")", cdColor);
                }

                if (cd[1] != 0)
                {
                    L("스킬 쿨타임 회복 속도 +" + cd[1].ToString("0.#") + "%   (" + state + ")", cdColor);
                }

                for (int tier = 1; tier <= 3; tier++)
                {
                    if (cd[1 + tier] != 0)
                    {
                        L(tier + "차 각성기 쿨타임 " + cd[1 + tier].ToString("+0.#;-0.#") + "%   (" + (RaidCooldownOptions.Enabled ? "적용" : "꺼짐") + ")", cdColor);
                    }
                }
            }
            else if (it.cooltimeReduce != 0)
            {
                L("스킬 쿨타임 감소 " + (-it.cooltimeReduce) + "   (데이터 없음 · 미적용)", off);
            }

            if (po?.Unapplied != null && po.Unapplied.Length > 0)
            {
                L("원본 부위 옵션 " + po.Unapplied.Length + "개 미적용 (조건부·발동·피해 증가 등)", off);
            }

            if (it.setIndex != 0)
            {
                L("세트 " + it.setIndex + " 세트 효과는 세트 칸에서 확인", off);
            }

            float y = detail.y + 104;

            foreach (var l in lines)
            {
                Label(new Rect(detail.x + 18, y, 330, 19), l.Key, 12, l.Value);
                y += 19;
            }

            string text = ((string.IsNullOrEmpty(it.explain)
                ? ""
                : it.explain.Replace("\\n", "\n") + "\n\n") + (string.IsNullOrEmpty(it.flavor)
                    ? ""
                    : it.flavor.Replace("\\n", "\n"))).Replace("%%", "%"); // the strings keep printf-style %%
            var wrap = new GUIStyle(Style(11, originalText)) { wordWrap = true };
            float h = wrap.CalcHeight(new GUIContent(text), 314);
            Rect view = new Rect(detail.x + 18, y + 6, 330, detail.yMax - y - 14);
            pcEquipDetailScroll = GUI.BeginScrollView(view, pcEquipDetailScroll, new Rect(0, 0, 314, Mathf.Max(view.height, h)));
            GUI.Label(new Rect(0, 0, 314, h), text, wrap);
            GUI.EndScrollView();
        }

        // a collection weapon that is not one of the set weapons: its catalog name / icon and the original numbers combat uses
        void DrawPcWeaponDetail(Rect detail, int id)
        {
            var def = CatalogWeapon(id);
            var w = RaidPcLoadout.ItemById(id);
            OriginalItemSlot(new Rect(detail.x + 18, detail.y + 44, 48, 48), PcEquipIcon(def?.iconPath), false, true);
            GUI.Label(
                new Rect(detail.x + 80, detail.y + 40, 262, 40),
                def?.name ?? id.ToString(),
                new GUIStyle(Style(15, PcRarityColor(def?.rarity ?? 0), true)) { wordWrap = true });
            Label(
                new Rect(detail.x + 80, detail.y + 78, 262, 18),
                "무기  ·  " + (def?.familyName ?? "") + "  ·  레벨 " + (def?.level ?? 0) + " 이상",
                11,
                originalText);

            if (w == null)
            {
                return;
            }

            string[] lines = { "물리 공격력 " + w.PhysicalAttack.ToString("N0"), "마법 공격력 " + w.MagicalAttack.ToString("N0"), "독립 공격력 " + w.IndependentAttack.ToString("N0"),
    "힘 +" + w.Str.ToString("0") + "   지능 +" + w.Int.ToString("0") + "   정신력 +" + w.Spr.ToString("0"),
    "공격 속도 " + w.AttackSpeed.ToString("+0.#;-0.#;0") + "%   이동 속도 " + w.MoveSpeed.ToString("+0.#;-0.#;0") + "%",
    "피해 배율(기본 무기 대비): ×" + RaidPcLoadout.DamageFactor(LocalJob, PcCurrentSet, id, WornFarmGear()).ToString("0.000") };

            for (int i = 0; i < lines.Length; i++)
            {
                Label(new Rect(detail.x + 18, detail.y + 108 + i * 22, 330, 20), lines[i], 12, Color.white);
            }

            Label(
                new Rect(detail.x + 18, detail.y + 250, 330, 40),
                "원본 .equ 수치(품질 최상) · " + (def?.pcSource ?? ""),
                10,
                new Color(.6f, .6f, .6f));
        }

        // 캐릭터 능력치: level-115 base (.chr) + the chosen set + the equipped weapon; live buffs (카잔 힘/지능) when this fighter is in a raid
        bool DrawPcEquipmentStats(Rect box)
        {
            if (!RaidPcLoadout.Has(LocalJob))
            {
                return false;
            }

            OriginalChrome(box, "캐릭터 능력치 (Lv115)", false);
            var me = sim != null && net != null ? PlayerById(net.LocalPlayerId) : null;
            var farm = me != null ? me.FarmGear : WornFarmGear();
            var t = RaidPcLoadout.Compute(LocalJob, me?.PcSetId ?? PcEquippedSet(), me?.PcWeaponId ?? PcEquippedWeapon(), farm);
            var tot = t.Stat;
            float kazan = me != null && sim.Mode == EncounterMode.Fighting ? RaidPcLoadout.StrBonus(sim, me) : 0f;
            bool magic = LocalJob != CharacterJob.Berserker;
            string[] labels = { "힘", "지능", "체력", "정신력", magic ? "마법 공격력" : "물리 공격력", "물리 방어력", "공격 속도", "이동 속도", "HP", "MP" };
            string[] values = { (tot.Str + kazan).ToString("N1") + (kazan > 0
                ? "  (카잔 +" + kazan.ToString("0") + ")"
                : ""), (tot.Int + kazan).ToString("N1") + (kazan > 0 ? "  (+" + kazan.ToString("0") + ")" : ""),
    tot.Vit.ToString("N1"), tot.Spr.ToString("N1"), (magic
        ? t.WeaponMagical
        : t.WeaponPhysical).ToString("N0") + " (장비)", t.PhysicalDefense.ToString("N0") + " (장비)",
    t.AttackSpeed.ToString("+0.#;-0.#;0") + "%", t.MoveSpeed.ToString("+0.#;-0.#;0") + "%", tot.Hp.ToString("N0"), tot.Mp.ToString("N0") };

            for (int i = 0; i < labels.Length; i++)
            {
                float x = box.x + 12 + i % 2 * 172, y = box.y + 34 + i / 2 * 24;
                Label(new Rect(x, y, 70, 22), labels[i], 12, originalText);
                Label(new Rect(x + 62, y, 104, 22), values[i], 12, Color.white, false, TextAnchor.UpperRight);
            }

            GUI.Label(
                new Rect(box.x + 12, box.y + 156, box.width - 24, 40),
                "전투 적용: 공격·이동 속도, 피해 = 무기 " + (magic
                    ? "마법"
                    : "물리") + " 공격력 × (1+" + (magic ? "지능" : "힘") + "/250) 기본 세트 대비 ×" + RaidPcLoadout.DamageFactor(
                    LocalJob,
                    t.Set,
                    t.Weapon,
                    farm)
                    .ToString("0.000") + ". 방어력·HP는 미적용.",
                new GUIStyle(Style(10, new Color(.6f, .6f, .6f))) { wordWrap = true });
            return true;
        }
    }
}
