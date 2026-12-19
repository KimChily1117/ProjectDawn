using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class OriginalHudItem
        {
            public string id, resource;
            public int width, height;
            public int[] offset;
        }

        [Serializable]
        class OriginalHudDocument
        {
            public OriginalHudItem[] textures;
        }

        [Serializable]
        class OriginalWorldDocument
        {
            public BkEffect[] effects;
        }
        readonly Dictionary<string, Texture2D> originalHud = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Vector2> originalHudOffset = new Dictionary<string, Vector2>(); // OriginalPcHud: source IMG frame offset (px, native)
        bool originalSkinReady;
        Texture2D originalCorridor;
        Sprite originalSeria;

        void ApplyOriginalTownArt()
        {
            // 2026-12-05: DawnTown holds the original Seria room as scene objects (SeriaRoom, Assets/Editor/SeriaRoomBuilder.cs); the old cropped
            //  single-picture backdrop on "Square" is then hidden (its children SpawnPosition / SeriaPortal stay as they were).
            if (GameObject.Find("SeriaRoom") != null)
            {
                foreach (var renderer in FindObjectsOfType<SpriteRenderer>())
                {
                    if (renderer.gameObject.name == "Square")
                    {
                        renderer.enabled = false;
                    }
                }

                return;
            }

            if (originalSeria == null)
            {
                var texture = DnfRaidDemo.RaidDemoApp.LoadContentTexture("OriginalWorldEffects/seria_room_exact");

                if (texture == null)
                {
                    return;
                }

                originalSeria = UnityEngine.Sprite.Create(
                    texture,
                    new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f),
                    100);
            }

            foreach (var renderer in FindObjectsOfType<SpriteRenderer>())
            {
                if (renderer.gameObject.name == "Square")
                {
                    renderer.sprite = originalSeria;
                }
            }
        }

        void LoadOriginalCombatArt()
        {
            BakalView.LoadBakalPatterns();
            var text = Resources.Load<TextAsset>("OriginalCombatHud/manifest");

            if (text != null)
            {
                foreach (var item in JsonUtility.FromJson<OriginalHudDocument>(text.text).textures)
                {
                    var bytes = Resources.Load<TextAsset>(item.resource);

                    if (bytes == null)
                    {
                        continue;
                    }

                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, bytes.bytes);
                    texture.name = item.id;
                    texture.filterMode = FilterMode.Bilinear;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    originalHud[item.id] = texture;
                }
            }

            text = Resources.Load<TextAsset>("OriginalPcHud/manifest"); // 2026-12-03 PC HUD rework (Tools/ImportPcHud2026.py)
            if (text != null)
            {
                foreach (var item in JsonUtility.FromJson<OriginalHudDocument>(text.text).textures)
                {
                    var bytes = Resources.Load<TextAsset>(item.resource);

                    if (bytes == null)
                    {
                        continue;
                    }

                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, bytes.bytes);
                    texture.name = item.id;
                    texture.filterMode = FilterMode.Bilinear;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    originalHud[item.id] = texture;

                    if (item.offset != null && item.offset.Length >= 2)
                    {
                        originalHudOffset[item.id] = new Vector2(item.offset[0], item.offset[1]);
                    }
                }
            }

            text = Resources.Load<TextAsset>("OriginalHealthHud/manifest");

            if (text != null)
            {
                foreach (var item in JsonUtility.FromJson<OriginalHudDocument>(text.text).textures)
                {
                    var bytes = Resources.Load<TextAsset>(item.resource);

                    if (bytes == null)
                    {
                        continue;
                    }

                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    DnfRaidDemo.RaidDemoApp.LoadContentPng(ref texture, bytes.bytes);
                    texture.name = item.id;
                    texture.filterMode = FilterMode.Bilinear;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    originalHud[item.id] = texture;
                }
            }

            text = Resources.Load<TextAsset>("OriginalWorldEffects/manifest");

            if (text != null)
            {
                foreach (var effect in JsonUtility.FromJson<OriginalWorldDocument>(text.text).effects)
                {
                    fx[effect.id] = effect;
                    GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                }
            }

            originalCorridor = DnfRaidDemo.RaidDemoApp.LoadContentTexture("OriginalWorldEffects/bakal_side_room");
            text = Resources.Load<TextAsset>("DawnRewards/Epic/manifest");

            if (text != null)
            {
                foreach (var effect in JsonUtility.FromJson<OriginalWorldDocument>(text.text).effects)
                {
                    fx[effect.id] = effect;
                    GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                }
            }
        }

        bool OriginalHud(string id, Rect box, Color? tint = null)
        {
            Texture2D texture;

            if (!originalHud.TryGetValue(id, out texture))
            {
                return false;
            }

            TintTexture(texture, box, tint ?? Color.white);
            return true;
        }

        void OriginalFill(string id, Rect box, float fraction, Color tint, bool vertical = false)
        {
            Texture2D texture;

            if (!originalHud.TryGetValue(id, out texture))
            {
                return;
            }

            fraction = Mathf.Clamp01(fraction);
            GUI.color = tint;

            if (vertical)
            {
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(box.x, box.y + box.height * (1 - fraction), box.width, box.height * fraction),
                    texture,
                    new Rect(0, 0, 1, fraction));
            }
            else
            {
                WorldDraw.DrawTextureWithTexCoords(
                    new Rect(box.x, box.y, box.width * fraction, box.height),
                    texture,
                    new Rect(0, 0, fraction, 1));
            }

            GUI.color = Color.white;
        }

        void OriginalVesselSurface(Rect box, float fraction, Color tint)
        {
            Texture2D texture;

            if (!originalHud.TryGetValue("orbSurface", out texture))
            {
                return;
            }

            // Original 2026 hpmp_vessel IMG frames 1..32; 8 columns, 56px atlas cells.
            // Playback rate/overlay opacity are presentation tuning, not recovered ANI timings.
            int frame = Mathf.FloorToInt(Time.unscaledTime * 16) % 32;
            float f = Mathf.Clamp01(fraction);
            float u = (frame % 8) * 56f / texture.width, v = 1 - ((frame / 8) * 56f + 54) / texture.height;
            GUI.color = tint;
            WorldDraw.DrawTextureWithTexCoords(
                new Rect(box.x, box.y + box.height * (1 - f), box.width, box.height * f),
                texture,
                new Rect(u, v, 54f / texture.width, 54f / texture.height * f));
            GUI.color = Color.white;
        }

        void ConfigureOriginalSkin()
        {
            GUI.skin.font = font;

            if (originalSkinReady)
            {
                return;
            }

            originalSkinReady = true;
            var button = GUI.skin.button;
            button.font = font;
            button.fontSize = 15;
            button.border = new RectOffset(6, 6, 5, 5);
            button.normal.background = OriginalWindowTexture("chrome", 66);
            button.hover.background = OriginalWindowTexture("chrome", 67);
            button.active.background = OriginalWindowTexture("chrome", 67);
            button.focused.background = button.hover.background;

            foreach (var state in new[] { button.normal, button.hover, button.active, button.focused })
            {
                state.textColor = Color.white;
            }

            foreach (var field in new[] { GUI.skin.textField, GUI.skin.textArea })
            {
                field.font = font;
                field.fontSize = 17;
                field.normal.background = OriginalWindowTexture("chrome", 57);
                field.focused.background = field.normal.background;
                field.hover.background = field.normal.background;
                field.border = new RectOffset(3, 3, 3, 3);
                field.padding = new RectOffset(8, 8, 4, 4);
                field.normal.textColor = Color.white;
                field.focused.textColor = Color.white;
            }

            foreach (var style in GUI.skin.customStyles)
            {
                style.font = font;
            }
        }

        bool DrawOriginalSkillHud(PlayerState p)
        {
            if (!originalHud.ContainsKey("bottomFrame"))
            {
                return false;
            }

            OriginalHud("bottomFade", new Rect(0, 696, 1280, 104));
            OriginalHud("bottomFrame", new Rect(262, 628, 756, 172));
            DrawMuseSupportHud(p);
            Rect hpBox = new Rect(288, 660, 108, 108), mpBox = new Rect(884, 660, 108, 108);
            // The 2026 emptyOrb is an opaque-black additive source, not a straight-alpha UI image.
            // Use the original colored orb alpha silhouettes as the dark empty glass instead.
            // This keeps the source rim clear without inventing a black square or changing source pixels.
            OriginalHud("hpOrb", hpBox, new Color(.14f, .14f, .14f, 1));
            OriginalHud("mpOrb", mpBox, new Color(.14f, .14f, .14f, 1));
            float hpFraction = p.Hp / Mathf.Max(1, p.MaxHp), mpFraction = p.Mp / Mathf.Max(1, p.MaxMp);
            OriginalFill("orbDamageMask", hpBox, Mathf.Max(hpFraction, playerTrails[p.Id].Value), Color.white, true);
            OriginalFill("hpOrb", hpBox, hpFraction, Color.white, true);
            OriginalFill("mpOrb", mpBox, mpFraction, Color.white, true);
            OriginalVesselSurface(hpBox, hpFraction, new Color(1, .22f, .17f, .24f));
            OriginalVesselSurface(mpBox, mpFraction, new Color(.18f, .58f, 1, .24f));

            // Fill only the inner circles, leaving the original decorative rims intact.
            for (int i = 0; i < slots.Length; i++)
            {
                DrawSlot(SlotRect(i), slots[i], p, SlotLabel(i));
            }

            if (sim != null && sim.IsNabel && p.Guard != null)
            {
                DrawNabelGuardHud(p);
            }
            else if (sim != null && !sim.IsNabel)
            {
                DrawBakalDodgeHud(p); // 2026-11-20 Tab emergency dodge cooldown (RaidDemoApp.BakalSkasa.cs) // v85: guard charges sit on the HP orb, above the HUD frame
            }

            bool pcHud = originalHud.ContainsKey("pcSlot");
            float x = pcHud ? 432 : 459, buffY = pcHud ? 578 : 682; // PC HUD: active-buff row sits above the pinned-cooldown row
            if (p.FrenzyTime > 0)
            {
                DrawBuff(ref x, SkillId.Frenzy, p.FrenzyTime, buffY);
            }

            if (p.BerserkTime > 0)
            {
                DrawBuff(ref x, SkillId.Berserk, p.BerserkTime, buffY);
            }

            if (p.OverkillTime > 0)
            {
                DrawBuff(ref x, SkillId.ExtremeOverkill, p.OverkillTime, buffY);
            }

            DrawBuffCasting(p);

            if (sim != null && sim.PlayerInvulnerable(p))
            {
                Label(new Rect(hpBox.x, hpBox.y + 12, hpBox.width, 22), "무적", 15, cyan, true, TextAnchor.MiddleCenter);
            }

            Label(
                hpBox,
                (hpFraction * 100).ToString("0.0") + "%",
                19,
                Color.white,
                true,
                TextAnchor.MiddleCenter); // PC client shows one decimal ("91.4%")
            Label(mpBox, (Mathf.Floor(mpFraction * 1000) / 10f).ToString("0.0") + "%", 19, Color.white, true, TextAnchor.MiddleCenter);
            Label(
                new Rect(286, 750, 112, 22),
                DnfStats.Scaled(p.Hp).ToString("N0") + " / " + DnfStats.Scaled(p.MaxHp).ToString("N0"),
                11,
                Color.white,
                true,
                TextAnchor.MiddleCenter);

            // right.xui inventory_button (25,27) / skill_button (44,27), size 19x25, inside the right container (origin x 572 of 800 -> 984 at 2x,
            // y = screen bottom - 76*2 = 648): original HUD.img frames 18 / 20 (disabled 19 / 21), 2x.
            if (originalHud.ContainsKey("pcBtnInventory") && originalHud.ContainsKey("pcBtnSkill"))
            {
                if (PcMenuButton("pcBtnInventory", new Rect(1034, 702, 38, 50), "I"))
                {
                    ToggleOriginalInventory(false);
                }

                if (PcMenuButton("pcBtnSkill", new Rect(1072, 702, 38, 50), "K"))
                {
                    skillWindow = !skillWindow;
                    inventoryWindow = false;
                }
            }
            else
            {
                if (GUI.Button(new Rect(1040, 748, 82, 28), "I 가방"))
                {
                    ToggleOriginalInventory(false);
                }

                if (GUI.Button(new Rect(1130, 748, 82, 28), "K 스킬"))
                {
                    skillWindow = !skillWindow;
                    inventoryWindow = false;
                }
            }

            return true;
        }

        bool PcMenuButton(string id, Rect hit, string key)
        {
            Texture2D t;

            if (!originalHud.TryGetValue(id, out t))
            {
                return false;
            }

            Vector2 off;

            if (!originalHudOffset.TryGetValue(id, out off))
            {
                off = Vector2.zero;
            }

            bool over = hit.Contains(Event.current.mousePosition);
            TintTexture(
                t,
                new Rect(hit.x + off.x * 2, hit.y + off.y * 2, t.width * 2, t.height * 2),
                over ? Color.white : new Color(.82f, .82f, .82f, 1));
            Label(new Rect(hit.x, hit.yMax - 4, hit.width, 14), key, 11, gold, true, TextAnchor.UpperCenter);
            return GUI.Button(hit, GUIContent.none, GUIStyle.none);
        }

        // boss.xui line_count NumberSet: original upgrade_number digits (pcNum0-9, x = pcNum11). '/' has no glyph there -> plain label.
        bool DrawPcNumber(string s, float right, float y, float scale)
        {
            float w = 0;

            foreach (char c in s)
            {
                if (c == '/')
                {
                    w += 12 * scale;
                    continue;
                }

                Texture2D t;
                Vector2 o;
                string id = c == 'x' ? "pcNum11" : "pcNum" + c;

                if (!originalHud.TryGetValue(id, out t) || !originalHudOffset.TryGetValue(id, out o))
                {
                    return false;
                }

                w += (t.width + o.x) * scale - 3;
            }

            float x = right - w;

            foreach (char c in s)
            {
                if (c == '/')
                {
                    Label(new Rect(x, y - 1, 12 * scale, 20 * scale), "/", (int)(17 * scale), Color.white, true, TextAnchor.MiddleCenter);
                    x += 12 * scale;
                    continue;
                }

                string id = c == 'x' ? "pcNum11" : "pcNum" + c;
                var t = originalHud[id];
                var o = originalHudOffset[id];
                TintTexture(t, new Rect(x + o.x * scale, y + o.y * scale, t.width * scale, t.height * scale), Color.white);
                x += (t.width + o.x) * scale - 3;
            }

            return true;
        }

        void DrawBuffCasting(PlayerState player)
        {
            float progress = RaidSimulation.BuffCastProgress(player);

            if (progress < 0f)
            {
                return;
            }

            var bar = originalHud.ContainsKey("pcSlot")
                ? new Rect(535, 516, 210, 20)
                : new Rect(535, 652, 210, 20); // PC HUD: above the buff / pinned-cooldown lanes
            Fill(bar, new Color(.04f, .035f, .025f, .9f));
            Fill(new Rect(bar.x + 1, bar.y + 1, (bar.width - 2) * progress, bar.height - 2), new Color(.48f, .31f, .10f));
            Label(bar, SkillBook.For(player, player.ActiveSkill).Name + " 시전 중", 12, Color.white, true, TextAnchor.MiddleCenter);
        }

        bool OriginalWorld(string id, Vector2 at, float scale, float age, Color tint, bool loop = true, float duration = 0)
        {
            if (!fx.ContainsKey(id))
            {
                return false;
            }

            DrawEffect(id, age, at, scale, 1, tint, loop, duration);
            return true;
        }
    }
}
