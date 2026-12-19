using ProjectDawn.View;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Google.Protobuf.Protocol;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly Dictionary<string, Texture2D> originalWindowTextures = new Dictionary<string, Texture2D>();
        int originalSelectedItem;
        bool originalWindowsPreview;
        int originalPreviewPage;
        readonly Color originalText = new Color(.82f, .8f, .74f);

        void ToggleOriginalInventory(bool avatar)
        {
            inventoryWindow = !(inventoryWindow && flowWardrobe == avatar);
            flowWardrobe = avatar;
            skillWindow = false;
        }

        Texture2D OriginalWindowTexture(string group, int frame)
        {
            string path = "DawnWindows/" + group + "/" + frame.ToString("000");
            Texture2D texture;

            if (!originalWindowTextures.TryGetValue(path, out texture))
            {
                originalWindowTextures[path] = texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture(path);
            }

            return texture;
        }

        void OriginalPiece(string group, int frame, Rect rect)
        {
            var texture = OriginalWindowTexture(group, frame);

            if (texture != null)
            {
                WorldDraw.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
            }
        }

        bool OriginalTab(Rect rect, string text, bool selected)
        {
            OriginalPiece("chrome", selected ? 13 : 15, rect);
            return GUI.Button(rect, text, Style(13, selected ? gold : originalText, selected, TextAnchor.MiddleCenter));
        }

        bool OriginalChrome(Rect r, string title, bool close = true)
        {
            Fill(r, new Color(.025f, .025f, .028f, .98f));
            const float c = 10;
            OriginalPiece("chrome", 4, new Rect(r.x + c, r.y + c, r.width - 2 * c, r.height - 2 * c));
            OriginalPiece("chrome", 0, new Rect(r.x, r.y, c, c));
            OriginalPiece("chrome", 1, new Rect(r.x + c, r.y, r.width - 2 * c, c));
            OriginalPiece("chrome", 2, new Rect(r.xMax - c, r.y, c, c));
            OriginalPiece("chrome", 3, new Rect(r.x, r.y + c, c, r.height - 2 * c));
            OriginalPiece("chrome", 5, new Rect(r.xMax - c, r.y + c, c, r.height - 2 * c));
            OriginalPiece("chrome", 6, new Rect(r.x, r.yMax - c, c, c));
            OriginalPiece("chrome", 7, new Rect(r.x + c, r.yMax - c, r.width - 2 * c, c));
            OriginalPiece("chrome", 8, new Rect(r.xMax - c, r.yMax - c, c, c));
            OriginalPiece("chrome", 12, new Rect(r.x + 1, r.y + 1, r.width - 2, 24));
            Label(new Rect(r.x + 12, r.y + 2, r.width - 40, 22), title, 13, new Color(.95f, .84f, .54f), false, TextAnchor.MiddleCenter);

            if (!close)
            {
                return false;
            }

            Rect cross = new Rect(r.xMax - 20, r.y + 7, 12, 11);
            OriginalPiece("chrome", cross.Contains(Event.current.mousePosition) ? 43 : 42, cross);
            return GUI.Button(new Rect(r.xMax - 24, r.y + 1, 23, 24), GUIContent.none, GUIStyle.none);
        }

        bool OriginalActionButton(Rect r, string label)
        {
            OriginalPiece("chrome", !GUI.enabled ? 69 : r.Contains(Event.current.mousePosition) ? 67 : 66, r);
            return GUI.Button(r, label, Style(13, GUI.enabled ? Color.white : Color.gray, false, TextAnchor.MiddleCenter));
        }

        string ShortOriginalName(string text, float width, int size)
        {
            text = text ?? "";
            var style = Style(size, Color.white);
            string result = text;

            while (result.Length > 4 && style.CalcSize(new GUIContent(result)).x > width)
            {
                result = result.Substring(0, result.Length - 2) + "…";
            }

            return result;
        }

        void OriginalItemSlot(Rect box, Texture2D icon, bool selected, bool equipped)
        {
            OriginalPiece("inventory", 49, box);

            if (icon != null)
            {
                WorldDraw.DrawTexture(new Rect(box.x + 3, box.y + 3, box.width - 6, box.height - 6), icon, ScaleMode.ScaleToFit);
            }

            if (selected || box.Contains(Event.current.mousePosition))
            {
                Outline(box, selected ? gold : cyan, 1.5f);
            }

            if (equipped)
            {
                Label(new Rect(box.x + 2, box.y + 1, 15, 16), "E", 11, new Color(.25f, 1, .5f), true);
            }
        }

        void OriginalCharacterPreview(Rect stage, bool avatar)
        {
            // Official avatar inventory shows the character on the left and a
            // compact equipment grid on the right. Clip oversized weapon art.
            WorldDraw.BeginGroup(stage);
            float scale = stage.width / 248f;
            OriginalPiece("background", 1, new Rect(0, 0, stage.width, stage.height));
            var idle = art["player"].clips.FirstOrDefault(c => c.name == "idle");
            int frame = idle == null ? 39 : RaidMotion.Frame(idle.frames, idle.fps, idle.durations, Time.unscaledTime, false);
            OriginalPiece("inventory", 18, new Rect(3 * scale, 141 * scale, 100 * scale, 46 * scale));

            // 2026-12-11 worn aura behind / in front of the preview body (user: inventory is enough; RaidDemoApp.ReferenceLook.cs)
            DrawReferenceAuraAt(LocalJob, new Vector2(58 * scale, 151 * scale), .95f * scale, 1, false);

            // 2026-11-29: the three new jobs use the same window as the Berserker (user); their body is the imported pose
            if (avatar && IsImportedJob(LocalJob))
            {
                DrawImportedPose(
                    LocalJob,
                    "idle",
                    Time.unscaledTime,
                    new Vector2(58 * scale, 151 * scale),
                    .95f * scale,
                    1,
                    Color.white,
                    look: WardrobeJobLook());
            }
            else
            {
                DrawAvatar(localLook, frame, new Vector2(58 * scale, 151 * scale), .95f * scale, 1, Color.white, false);
            }

            DrawReferenceAuraAt(LocalJob, new Vector2(58 * scale, 151 * scale), .95f * scale, 1, true);

            Label(
                new Rect(106 * scale, 9 * scale, 137 * scale, 18 * scale),
                JobName(LocalJob),
                11,
                Color.white,
                true,
                TextAnchor.MiddleCenter);
            var parts = avatar ? WardrobeParts : PartOrder;

            for (int i = 0; i < (avatar ? parts.Length : 10); i++)
            {
                Rect box = new Rect((110 + i % 4 * 32) * scale, (34 + i / 4 * 32) * scale, 29 * scale, 29 * scale);

                if (avatar)
                {
                    string part = parts[i];
                    OriginalItemSlot(box, null, inventoryTab == part, false);
                    var worn = WardrobeWorn(part); // PC avatar import: the worn option's original icon (RaidDemoApp.Wardrobe.cs)
                    if (worn != null)
                    {
                        DrawWardrobeCell(worn, new Rect(box.x + 2, box.y + 2, box.width - 4, box.height - 4));

                        if (worn.Rare)
                        {
                            Outline(box, RareViolet, 1);
                        }
                    }

                    if (GUI.Button(box, GUIContent.none, GUIStyle.none))
                    {
                        inventoryTab = part;
                        inventoryScroll = Vector2.zero;
                    }
                }
                else
                {
                    var worn = flowItems.Where(v => v.Equipped).OrderBy(v => v.Slot).ToArray();
                    var item = i < worn.Length ? worn[i] : null;
                    OriginalItemSlot(
                        box,
                        item == null ? null : OriginalItemIcon(item),
                        item != null && item.ItemDbId == originalSelectedItem,
                        item != null);

                    if (item != null && GUI.Button(box, GUIContent.none, GUIStyle.none))
                    {
                        originalSelectedItem = item.ItemDbId;
                    }
                }
            }

            WorldDraw.EndGroup();
        }

        Texture2D OriginalItemIcon(ItemInfo item)
        {
            string path = item.IconPath;

            if (string.IsNullOrEmpty(path) && flowCatalog != null)
            {
                path = flowCatalog.weapons.Concat(flowCatalog.armors).FirstOrDefault(d => d.id == item.TemplateId)?.iconPath;
            }

            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            return PcEquipIcon(path);
        }

        string OriginalItemName(ItemInfo item)
        {
            if (!string.IsNullOrEmpty(item.DisplayName))
            {
                return item.DisplayName;
            }

            return flowCatalog?.weapons.Concat(flowCatalog.armors).FirstOrDefault(d => d.id == item.TemplateId)?.name
                ?? "장비 " + item.TemplateId;
        }

        void OriginalWindowHeading(Rect win, string title)
        {
            Window(win, title);

            if (CloseButton(win))
            {
                inventoryWindow = false;
            }

            if (OriginalTab(new Rect(win.x + 18, win.y + 41, 114, 25), "장비", !flowWardrobe) && flowMode)
            {
                flowWardrobe = false;
            }

            if (OriginalTab(new Rect(win.x + 136, win.y + 41, 114, 25), "아바타", flowWardrobe || !flowMode))
            {
                flowWardrobe = true;
            }
        }

        void OriginalEquipmentStats(Rect box)
        {
            OriginalChrome(box, "캐릭터 능력치", false);
            var stats = flowEquipmentStats;
            string[] labels = { "물리 공격력", "물리 방어력", "이동 속도", "공격 속도" };
            string[] values =
            {
                stats.PhysicalAttack.ToString("N0"),
                stats.PhysicalDefence.ToString("N0"),
                ((stats.MoveSpeedScale - 1) * 100).ToString("+0.#;-0.#;0") + "%",
                ((stats.AttackSpeedScale - 1) * 100).ToString("+0.#;-0.#;0") + "%"
            };

            for (int i = 0; i < labels.Length; i++)
            {
                float y = box.y + 38 + 27 * i;
                Label(new Rect(box.x + 12, y, 130, 23), labels[i], 13, originalText);
                Label(new Rect(box.x + 135, y, box.width - 147, 23), values[i], 13, Color.white, false, TextAnchor.UpperRight);
            }
        }

        // 2026-11-20: the original PC inventory window (ui/inventory/iteminventorywindow_2021.xui, RaidDemoApp.OriginalInfo.cs) replaces
        //  the v140 / round-2 equipment window; the set choice is the bag's set items (right click), the weapon collection the side
        //  button "무기고". The avatar tab still opens the wardrobe window below.
        void DrawOriginalEquipmentWindow()
        {
            if (weaponCollectionOpen)
            {
                DrawWeaponCollection();
                return;
            }

            DrawPcInventoryWindow();
        }

        // PC avatar import (2026-11-19): shared PC wardrobe of both jobs -- original icons, rare violet tag, filter tabs, search, 깊이 미확인
        //  marks; only the visible cells of the grid are drawn (RaidDemoApp.Wardrobe.cs has the lists and the release on close).
        void DrawOriginalAvatarWindow()
        {
            // 2026-11-29 (user: "아바타도 다 버서커랑 똑같이 레이아웃을 맞춰야지"): the three new jobs share this window
            //  (their 8 parts, catalog from RaidDemoApp.ImportedAvatars.cs); the separate DrawJobAvatarWindow is no longer used.
            Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, .22f));

            if (WardrobeMuse && inventoryTab == "weapon" && WardrobeAll("weapon").Count == 0)
            {
                inventoryTab = "coat";
            }

            if (Array.IndexOf(WardrobeParts, inventoryTab) < 0)
            {
                inventoryTab = "coat";
            }

            var all = WardrobeAll(inventoryTab);
            var entries = WardrobeShown(inventoryTab);
            string current = WardrobeEquipped(inventoryTab);
            bool can = !originalWindowsPreview && (!flowMode || AtTown && !flowAppearancePending && !flowBusy);
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(new Vector3(686, 65, 0), Quaternion.identity, Vector3.one * 1.25f);

            if (OriginalChrome(new Rect(0, 0, 254, 526), AtTown ? "아바타 인벤토리 (U)" : "아바타 인벤토리"))
            {
                inventoryWindow = false;
            }

            if (OriginalTab(new Rect(3, 30, 74, 21), "장비", false) && flowMode)
            {
                flowWardrobe = false;
            }

            OriginalTab(new Rect(80, 30, 74, 21), "아바타", true);
            OriginalCharacterPreview(new Rect(3, 55, 248, 179), true);
            OriginalPiece("chrome", 15, new Rect(3, 235, 248, 21));
            Label(new Rect(9, 235, 220, 21), WardrobePartName(inventoryTab) + " 아바타", 11, gold, true);
            int rows = Math.Max(8, (entries.Count + 7) / 8);
            WardrobeEntry hover = null;
            inventoryScroll = GUI.BeginScrollView(new Rect(3, 260, 248, 232), inventoryScroll, new Rect(0, 0, 232, rows * 29));
            Vector2 local = Event.current.mousePosition;

            for (int i = 0; i < rows * 8; i++)
            {
                Rect box = new Rect(i % 8 * 29, i / 8 * 29, 28, 28);

                if (box.yMax < inventoryScroll.y || box.y > inventoryScroll.y + 232)
                {
                    continue;
                }

                bool exists = i < entries.Count, worn = exists && entries[i].Code == current;
                OriginalItemSlot(box, null, worn, false);

                if (!exists)
                {
                    continue;
                }

                var e = entries[i];
                DrawWardrobeCell(e, new Rect(box.x + 2, box.y + 2, 24, 24));

                if (e.Rare)
                {
                    Outline(box, RareViolet, 1);
                }

                if (e.Guess)
                {
                    Label(new Rect(box.xMax - 9, box.yMax - 12, 9, 12), "?", 9, GuessOrange, true);
                }

                if (worn)
                {
                    Label(new Rect(box.x + 1, box.y, 12, 13), "E", 9, Color.green, true);
                }

                if (box.Contains(local))
                {
                    hover = e;
                }

                if (GUI.Button(box, GUIContent.none, GUIStyle.none) && can)
                {
                    WardrobeEquip(e);
                }
            }

            GUI.EndScrollView();

            if (Event.current.type == EventType.Repaint)
            {
                wardrobeHover = hover;
            }

            WardrobeTexts(all.Count, entries.Count);
            Label(new Rect(9, 498, 233, 22), wardrobeCountShort, 11, originalText);
            GUI.matrix = saved;
            Rect side = new Rect(303, 65, 360, 657);

            if (DrawLiveLookupPanel(side))
            {
                return; // 2026-12-01 live character lookup takes the side panel (RaidDemoApp.LiveLookup.cs)
            }

            OriginalChrome(side, "아바타 정보", false);
            Label(new Rect(side.x + 18, side.y + 40, 324, 24), "아바타 부위  ·  " + JobName(LocalJob), 16, gold, true);
            var wardrobeParts = WardrobeParts;

            for (int i = 0; i < wardrobeParts.Length; i++)
            {
                if (OriginalTab(
                    new Rect(side.x + 18 + i % 2 * 164, side.y + 72 + i / 2 * 36, 156, 27),
                    WardrobePartName(wardrobeParts[i]),
                    inventoryTab == wardrobeParts[i])
                    && inventoryTab != wardrobeParts[i])
                {
                    inventoryTab = wardrobeParts[i];
                    inventoryScroll = Vector2.zero;
                }
            }

            for (int i = 0; i < WardrobeFilterNames.Length; i++)
            {
                if (OriginalTab(new Rect(side.x + 18 + i * 65.6f, side.y + 258, 62, 24), WardrobeFilterNames[i], wardrobeFilter == i)
                    && wardrobeFilter != i)
                {
                    wardrobeFilter = i;
                    inventoryScroll = Vector2.zero;
                }
            }

            Label(new Rect(side.x + 18, side.y + 290, 50, 24), "검색", 13, originalText, false, TextAnchor.MiddleLeft);
            string search = GUI.TextField(new Rect(side.x + 66, side.y + 290, 276, 24), wardrobeSearch ?? "", 30);

            if (search != wardrobeSearch)
            {
                wardrobeSearch = search;
                inventoryScroll = Vector2.zero;
            }

            var shown = wardrobeHover ?? WardrobeWorn(inventoryTab);
            Label(new Rect(side.x + 18, side.y + 324, 324, 20), wardrobeHover != null ? "가리킨 외형" : "착용 중", 12, originalText);
            WardrobeInfo(shown);

            if (wardrobeWrap14 == null)
            {
                wardrobeWrap14 = new GUIStyle(Style(14, Color.white, true)) { wordWrap = true };
                wardrobeWrap11 = new GUIStyle(Style(11, originalText)) { wordWrap = true };
            }

            wardrobeWrap14.normal.textColor = shown != null && shown.Rare ? RareViolet : shown != null ? Color.white : originalText;
            GUI.Label(new Rect(side.x + 18, side.y + 344, 324, 44), wardrobeInfoName, wardrobeWrap14);

            if (wardrobeInfoLine.Length > 0)
            {
                Label(new Rect(side.x + 18, side.y + 390, 324, 20), wardrobeInfoLine, 11, originalText);
            }

            if (wardrobeInfoGuess.Length > 0)
            {
                wardrobeWrap11.normal.textColor = GuessOrange;
                GUI.Label(new Rect(side.x + 18, side.y + 412, 324, 34), wardrobeInfoGuess, wardrobeWrap11);
            }

            Label(new Rect(side.x + 18, side.y + 452, 324, 22), wardrobeCountLong, 13, originalText);
            wardrobeWrap11.normal.textColor = originalText;
            GUI.Label(
                new Rect(side.x + 18, side.y + 480, 324, 60),
                "레어 = 보라색 테두리, ? = 깊이 미확인. 등급 표기는 원본 .equ grade 값입니다(이름 대응 미확인).\n마을과 던전에서 같은 외형을 사용합니다.",
                wardrobeWrap11);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && can;

            if (OriginalActionButton(new Rect(side.x + 18, side.y + 550, 160, 31), "기본 외형으로"))
            {
                WardrobeDefaultLook();
            }

            GUI.enabled = enabled;
            DrawLiveLookupEntry(new Rect(side.x + 182, side.y + 550, 160, 31));
            GUI.enabled = enabled;
            GUI.Label(
                new Rect(side.x + 18, side.y + 607, 324, 35),
                flowAppearancePending ? "외형을 저장하고 있습니다…" : AtRaid ? "아바타는 마을에서 변경할 수 있습니다." : "부위와 외형을 선택해 착용하세요.",
                new GUIStyle(Style(12, originalText)) { wordWrap = true });
        }

        // 2026-12-06 follow-up 4: the skill window is uGUI (RaidDemoApp.UiSkill.cs); the town / raid OnGUI pass only marks the frames it is wanted
        void DrawOriginalSkillWindow()
        {
            if (skillWindow)
            {
                PrepareTree();
            }

            StampUiSkill();
        }

        bool BeginOriginalWindowsPreview()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--original-windows-preview") < 0)
            {
                return false;
            }

            originalWindowsPreview = true;
            sim = new RaidSimulation(4);
            flowCharacter = "새벽의 버서커";
            flowCatalog = LoadEquipmentCatalog();
            int slot = 0;

            foreach (var def in flowCatalog.weapons.Concat(flowCatalog.armors).Take(16))
            {
                flowItems.Add(new ItemInfo
                {
                    ItemDbId = ++slot,
                    TemplateId = def.id,
                    Slot = slot,
                    Equipped = slot == 1,
                    DisplayName = def.name,
                    IconPath = def.iconPath,
                    PhysicalAttack = def.damage,
                    PhysicalDefence = def.defence,
                    MoveSpeedPercent = def.moveSpeedPercent,
                    AttackSpeedPercent = def.attackSpeedPercent
                });
            }

            flowEquipmentStats = new S_EquipmentStats
            {
                PhysicalAttack = 100 + flowItems.Where(i => i.Equipped).Sum(i => i.PhysicalAttack),
                PhysicalDefence = flowItems.Where(i => i.Equipped).Sum(i => i.PhysicalDefence),
                MoveSpeedScale = 1 + flowItems.Where(i => i.Equipped).Sum(i => i.MoveSpeedPercent) / 100,
                AttackSpeedScale = 1 + flowItems.Where(i => i.Equipped).Sum(i => i.AttackSpeedPercent) / 100
            };
            StartCoroutine(CaptureOriginalWindowsPreview());
            return true;
        }

        bool DrawOriginalWindowsPreview()
        {
            if (!originalWindowsPreview)
            {
                return false;
            }

            Fill(new Rect(0, 0, 1280, 800), new Color(.05f, .045f, .05f));

            if (originalPreviewPage == 0)
            {
                DrawOriginalInfoWindow();
                DrawOriginalEquipmentWindow();
            }
            else if (originalPreviewPage == 1)
            {
                DrawOriginalAvatarWindow();
            }
            else if (originalPreviewPage == 3)
            {
                // 캐릭터 선택 화면: uGUI로 그린다 (UpdateCharacterSelection -> SyncUiCharacters, IMGUI 제거 A단계)
            }
            else
            {
                DrawOriginalSkillWindow();
            }

            Label(new Rect(0, 18, 1280, 25), "UI 미리보기 · 가상 가방 데이터 · 실제 장착/저장 없음", 15, Color.yellow, true, TextAnchor.MiddleCenter);
            return true;
        }
        RenderTexture jobPreviewTarget;
        int jobCaptureCalls;

        Texture2D ReadJobPreviewFrame()
        {
            var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;

            try
            {
                if (jobPreviewTarget != null)
                {
                    RenderTexture.active = jobPreviewTarget;
                }

                image.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = previous;
            }

            image.Apply(false);

            if (jobCaptureCalls++ == 0)
            {
                var b = image.GetRawTextureData();
                int max = 0;

                foreach (var channel in b)
                {
                    max = Math.Max(max, channel);
                }

                Debug.Log("[ORIGINAL_RENDER_QA] repaint=" + guiRepaints + " target=" + (jobPreviewTarget != null) + " max=" + max + " frame=" + Time.frameCount);
            }

            return image;
        }

        IEnumerator CaptureOriginalWindowsPreview()
        {
            string output = Arg("--window-preview-dir", Path.Combine(Application.persistentDataPath, "OriginalWindowsPreview"));
            Directory.CreateDirectory(output);

            // 2026-12-11 QA: --job picks the previewed character's job here too (the flow that normally reads it does not run)
            if (Arg("--job") != "")
            {
                creationJob = JobFromArgument(Arg("--job"));
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--job-creation-preview") >= 0)
            {
                originalPreviewPage = 3;
                yield return new WaitForSecondsRealtime(2);

                foreach (var job in SelectableJobs.Where(IsImportedJob))
                {
                    creationJob = job;
                    pcCreateJob = CreationIndex(job);

                    for (pcScreen = 1; pcScreen <= 2; pcScreen++)
                    {
                        yield return new WaitForSecondsRealtime(.5f);
                        yield return new WaitForEndOfFrame();
                        var image = ReadJobPreviewFrame();

                        try
                        {
                            File.WriteAllBytes(Path.Combine(output, JobKey(job) + "-create-" + pcScreen + ".png"), image.EncodeToPNG());
                        }
                        finally
                        {
                            Destroy(image);
                        }
                    }
                }

                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--window-preview-exit") >= 0)
                {
                    Application.Quit(errors == 0 ? 0 : 1);
                }

                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--skill-source-preview") >= 0)
            {
                originalPreviewPage = 2;
                string requestedJob = Arg("--skill-preview-job", "all").ToLowerInvariant();
                string requestedTab = Arg("--skill-preview-tab", "all").ToLowerInvariant();
                var originalSlots = (SkillId[])slots.Clone();

                foreach (var job in SelectableJobs)
                {
                    if (requestedJob != "all" && requestedJob != JobKey(job))
                    {
                        continue;
                    }

                    creationJob = job;
                    skillWindow = true;

                    for (int i = 0; i < slots.Length; i++)
                    {
                        slots[i] = SkillId.Basic;
                    }

                    foreach (var def in SkillBook.SkillsForJob(job))
                    {
                        int slotIndex = Array.IndexOf(SkillBook.SlotKeys, def.Slot);

                        if (slotIndex >= 0)
                        {
                            slots[slotIndex] = def.Id;
                        }
                    }

                    selectedSkill = (int)(job == CharacterJob.Muse ? SkillId.MuseLovelyTempo : FirstJobSkill(job));

                    foreach (string tab in new[]
                    {
                        "usable",
                        "vp"
                    }) // 2026-12-06 follow-up 4: uGUI skill window tabs (skilltab1 / skilltab2); the source browser tab is gone
                    {
                        if (requestedTab != "all" && requestedTab != tab)
                        {
                            continue;
                        }

                        uskTab = tab == "vp" ? 1 : 0;
                        yield return null;
                        yield return null; // the window opens / rebuilds its tree for this job first
                        string requestedReplay = Arg("--skill-preview-replay", "");

                        if (tab == "usable"
                            && requestedReplay.StartsWith(JobKey(job) + "_", StringComparison.Ordinal)
                            && HasTestReplay(requestedReplay))
                        {
                            foreach (var def in SkillBook.SkillsForJob(job))
                            {
                                if (SameNamedSkillSource(def)?.key == requestedReplay)
                                {
                                    UskSelectSkill(def);
                                    break;
                                }
                            }

                            float deadline = Time.realtimeSinceStartup + 12f;

                            while (Time.realtimeSinceStartup < deadline && (sourceReplayPlayer == null || sourceReplayKey != requestedReplay ||
                                sourceReplayProblem == null && (!sourceReplayPlayer.isPrepared || sourceReplayPlayer.time < 1.2)))
                            {
                                yield return null;
                            }

                            bool played = sourceReplayPlayer != null && sourceReplayPlayer.isPrepared &&
                                                            sourceReplayPlayer.time >= 1.2 && sourceReplayPlayer.frame > 0;

                            if (played)
                            {
                                sourceReplayPlayer.Pause();
                            }

                            File.WriteAllText(Path.Combine(output, requestedReplay + "-playback.txt"),
                                                            "played=" + played + " frame=" + (sourceReplayPlayer == null
                                                                ? -1
                                                                : sourceReplayPlayer.frame) +
                                                            " seconds=" + (sourceReplayPlayer == null ? 0 : sourceReplayPlayer.time) +
                                                            " audioTracks=" + (sourceReplayPlayer == null
                                                                ? 0
                                                                : sourceReplayPlayer.audioTrackCount) +
                                                            " error=" + sourceReplayProblem);
                        }
                        else if (tab == "usable")
                        {
                            UskQaSelect();
                        }

                        if (tab == "vp")
                        {
                            LoadVpTexts();
                            vpDetailSkill = job == CharacterJob.Muse ? SkillId.MuseDaCapo : SkillId.BloodyRave;
                            vpDetailChoice = 2;
                            uskVpDetail = true;
                            uskVpDirty = uskInfoDirty = true;
                        }

                        yield return new WaitForSecondsRealtime(1.5f);
                        yield return new WaitForEndOfFrame();
                        var frame = ReadJobPreviewFrame();

                        try
                        {
                            File.WriteAllBytes(Path.Combine(output, JobKey(job) + "-" + tab + ".png"), frame.EncodeToPNG());
                        }
                        finally
                        {
                            Destroy(frame);
                        }
                    }

                    uskTab = 0;
                }

                Array.Copy(originalSlots, slots, slots.Length);
                File.WriteAllText(
                    Path.Combine(output, "FIXTURE.txt"),
                    "Unity skill window preview. Skill text from the SkillSources catalog; current playable skill definitions. No server/DB/save mutation. Source entries are read-only.");
                yield return new WaitForSecondsRealtime(1);

                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--window-preview-exit") >= 0)
                {
                    Application.Quit();
                }

                yield break;
            }

            string[] names = { "inventory", "avatar", "skills" };

            for (int i = 0; i < names.Length; i++)
            {
                originalPreviewPage = i;
                flowWardrobe = i == 1;
                yield return new WaitForSecondsRealtime(1.5f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output, names[i] + ".png"));
            }

            File.WriteAllText(
                Path.Combine(output, "FIXTURE.txt"),
                "Unity UI preview using local catalog fixture. No server, SQL or real equipment mutation.");
            yield return new WaitForSecondsRealtime(1);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--window-preview-exit") >= 0)
            {
                Application.Quit();
            }
        }
    }
}
