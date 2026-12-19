using System;
using System.Collections.Generic;
using System.Linq;
using ProjectDawn.UI;
using ProjectDawn.View;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // Phase 4.9 (Docs/architecture/client-skeleton-20261204.md "4.9단계"): the PC HUD as uGUI on the Hud UI layer, built from the original
    //  .xui layouts (Tools/ImportXuiUi.py -> Resources/UiHud/uihud.json + atlas page):
    //   - ui/hud/2026/main.xui (center / center_default / left / right): orbs, 14 quickslots, item slot (potion), buff row, pinned cool times,
    //     menu buttons, exp / fatigue plates. Root = the 800 x 76 group at the screen bottom (y 524 of 600), centred (16:9 centring: estimate).
    //   - contents/system/monsterhpbar_2024/boss.xui (+ neutralize_container.xui): boss HP, groggy gauge, damage-taken icon / %.
    //   - party cards: Interface2/Party/PartyBase/Party_base.img (engine-drawn, no xui), top-left row (follow-up 2, task 1).
    //   - ui/guide/castinggauge.xui: buff casting bar.  ui/usecoin/usecoinwindow_raidcoincount.xui: the revive coin window while dead.
    //  The legacy OnGUI still decides WHEN each part shows (it stamps the frame it would have drawn it); LateUpdate binds the data; the
    //  UiManager renders the layer and OnGUI composites it where the IMGUI HUD used to be drawn (DrawSkillHud). Values are written only when
    //  they change (cached strings / last values), so the per-frame path does not allocate.
    public sealed partial class RaidDemoApp
    {
        UiManager UiLayers
        {
            get
            {
                var c = Context;
                return c != null && c.Ui != null && c.Ui.Ready ? c.Ui : null;
            }
        }
        bool uiHudWanted;

        void UiComposite(UiLayer layer)
        {
            var ui = UiLayers;

            if (ui != null)
            {
                ui.Composite(layer);
            }
        }

        void UpdateUiViews()
        {
            UpdateUiHud();
            UpdateUiTraining(); // 2026-12-08 수련의 방 confirm window + damage text (RaidDemoApp.TrainingRoom.cs)
            UpdateUiNotice();
            UpdateUiChat();
            UpdateUiInventory();
            UpdateUiOption();
            UpdateUiSkill();
            UpdateUiHotkey();
            UpdateUiBalloon();
            UpdateForestBar();
            UpdateUiReward(); // 2026-12-12 clear reward windows (RaidDemoApp.UiReward.cs)
        }

        // ---- frame stamps written by the legacy OnGUI (Repaint) ----
        int uhHudStamp = -10, uhBossStamp = -10, uhPartyStamp = -10, uhCastStamp = -10, uhReviveStamp = -10;
        PlayerState uhPlayer, uhPartyLocal;
        float uhCastProgress;
        SkillId uhCastSkill;
        static bool UhRepaint => Event.current != null && Event.current.type == EventType.Repaint;

        static bool UhFresh(int stamp) => stamp >= Time.frameCount - 1;

        // ---- built views ----
        UiAtlas uhAtlas;
        UiFactory uhF;
        RectTransform uhRoot, uhBottom, uhBossRoot, uhPartyRoot, uhCastRoot, uhReviveRoot;
        XuiView uhMain, uhBoss, uhCast, uhRevive;
        bool UiHudReady => uhRoot != null;

        bool EnsureUiHud()
        {
            if (uhRoot != null)
            {
                return true;
            }

            var ui = UiLayers;

            if (ui == null || !originalHud.ContainsKey("hpOrb") || !originalHud.ContainsKey("mpOrb"))
            {
                return false;
            }

            if (uhAtlas == null)
            {
                uhAtlas = UiAtlas.Load("UiHud/uihud");
            }

            if (uhAtlas == null)
            {
                return false;
            }

            ui.EnsureEventSystem();
            uhF = new UiFactory(ui, uhAtlas);
            uhRoot = uhF.Node(ui.Root(UiLayer.Hud), "Dawn HUD (phase 4.9)", 0, 0, 0, 0);
            UhStretch(uhRoot);
            BuildUhBottom();
            BuildUhBoss();
            BuildUhMob(); // 2026-12-08 잡몹 체력바 normal.xui (RaidDemoApp.UiMobBar.cs)
            BuildUhParty();
            BuildUhCast();
            BuildUhRevive();
            BuildUhMinimap();
            BuildUhBakal(); // follow-up 5: Bakal buff window, minimap, notices, Tab dodge ring (RaidDemoApp.UiBakal.cs)
            BuildUrHud(); // follow-up 5: screen gauges, custom parrying QTE, Muse panel (RaidDemoApp.UiRaidHud.cs)
            ui.Adopt(uhRoot.gameObject, UiLayer.Hud);
            Debug.Log("[UI_HUD] built main.xui nodes=" + uhMain.Layout.Nodes.Length + " boss.xui=" + uhBoss.Layout.Nodes.Length + " party=cards");
            return true;
        }

        static void UhStretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(.5f, .5f);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static void UhShow(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on)
            {
                c.gameObject.SetActive(on);
            }
        }

        static void UhShow(GameObject g, bool on)
        {
            if (g != null && g.activeSelf != on)
            {
                g.SetActive(on);
            }
        }

        RawImage UhRaw(Transform parent, string name, Texture tex, float x, float y, float w, float h)
        {
            var rt = uhF.Node(parent, name, x, y, w, h);
            var r = rt.gameObject.AddComponent<RawImage>();
            r.texture = tex;
            r.raycastTarget = false;
            r.material = uhF.Ui.GraphicMaterial;
            return r;
        }

        Image UhBox(Transform parent, string name, float x, float y, float w, float h, Color c)
        {
            var rt = uhF.Node(parent, name, x, y, w, h);
            var i = rt.gameObject.AddComponent<Image>();
            i.color = c;
            i.raycastTarget = false;
            i.material = uhF.Ui.GraphicMaterial;
            return i;
        }

        UiClickArea UhClick(Transform at, Action<PointerEventData> clicked)
        {
            var hit = at.gameObject.GetComponent<Image>();

            if (hit == null)
            {
                hit = at.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.material = uhF.Ui.GraphicMaterial;
            }

            hit.raycastTarget = true;
            var c = at.gameObject.AddComponent<UiClickArea>();
            c.Clicked = clicked;
            return c;
        }

        // ================= bottom HUD (main.xui) =================
        static readonly HashSet<string> UhMainSkip = new HashSet<string> {
            "simple", "creatorsSlot", "demonicSlot",            // other HUD modes / job variants (their own xui, not this HUD)
            "skill1_button", "skill2_button",                   // quickslot page toggles (one page here)
            "shield", "ShiledGaugeEffect", "HPMPPercentage",    // shield numbers / gauge (no HP shield shown)
            "selectExpComBox",                                  // the exp-bar mode combo popup (closed)
            "new", "newly_shield", "newly_skill", "newly_adventure", "cerashop_noti", // "new" dots (nothing new to report)
            "boostHighlight", "quickSlotOptionButtonBg", "fatigue_notiAni", "fatigue_over",
            "accel", "accelEdge" };  // 2026-12-06: fatigue acceleration glow (HUD_bar.ani / HUD_bar_ani.img #3, IsEnable false): only while the
                                     //  accel checkbox is on (IsCheck false here); accelEdge was drawn opaque -> the black box with the gold arrow

        sealed class UhOrb
        {
            public RawImage Fill, Trail;
            public Image Surface;
            public UiNumberSet Pct;
            public float Top, Left;
            public float Shown = -1, TrailShown = -1;
            public int PctShown = -1, Frame = -1;
            public RawImage Inv;
            public bool InvOn;
            public float InvSince = -10;
            public int InvFrame = -1;
        }

        sealed class UhSlot
        {
            public RectTransform Box;
            public RawImage Icon;
            public Image Cover;
            public Text Time;
            public Image Key;
            public UiNumberSet Count;
            public Texture Tex;
            public Rect Uv = new Rect(0, 0, 1, 1);
            public int Skill = -1;
            public KeyCode KeyShown = (KeyCode)(-1);
            public int TimeShown = int.MinValue, CountShown = int.MinValue;
            public float CoverShown = -1;
            public bool Charging;
            public Color Tint = Color.white;
            public float Size = 28;
        }
        UhOrb uhHp, uhMp;
        readonly UhSlot[] uhSlots = new UhSlot[14];
        UhSlot uhPotion;
        Text uhPotionCount;
        int uhPotionShown = -1;
        readonly List<UhSlot> uhPinned = new List<UhSlot>();
        readonly List<UhSlot> uhBuffs = new List<UhSlot>();
        RectTransform uhPinnedAt, uhBuffAt, uhHpAt;
        const int UhPinnedPerRow = 13, UhBuffCells = 10;

        void BuildUhBottom()
        {
            var layout = uhAtlas.Layout("ui/hud/2026/main.xui");
            uhBottom = uhF.Node(uhRoot, "main.xui", 0, 0, 800, 76);
            uhBottom.anchorMin = uhBottom.anchorMax = new Vector2(.5f, 0);
            uhBottom.pivot = new Vector2(.5f, 0);
            uhBottom.anchoredPosition = Vector2.zero;
            uhMain = XuiBuilder.Build(uhF, layout, uhBottom, -1, UhMainSkip);
            uhHpAt = uhMain.Rect("center/normal/back/hpStartPos");
            uhHp = BuildUhOrb(uhHpAt, "hpOrb", new Color(1, .22f, .17f, .24f), true);
            uhMp = BuildUhOrb(uhMain.Rect("center/normal/back/mpStartPos"), "mpOrb", new Color(.18f, .58f, 1, .24f), false);

            for (int i = 0; i < 7; i++)
            {
                uhSlots[i] = BuildUhSlot(uhMain.Rect("normalCharacterSlot/exSkillSlotPanel/exSkillSlot" + i), 28, 2);
                uhSlots[i + 7] = BuildUhSlot(uhMain.Rect("normalCharacterSlot/skillSlotPanel/skillSlot" + i), 28, 2);
            }

            for (int i = 0; i < 14; i++)
            {
                int slot = i;
                var pin = uhSlots[i].Box.gameObject.AddComponent<CooldownPinGesture>();
                UhClick(uhSlots[i].Box, e => UhSlotClicked(slot, pin.AltAtPress));
            }

            uhPotion = BuildUhSlot(uhMain.Rect("left/itemSlotPanel/itemSlot0"), 28, 2);
            // Reserve the bottom right for the key glyph. Item quantities are not skill charges.
            uhPotionCount = uhF.Text(uhPotion.Box, "quantity", 2, 20, 26, 11, 10, Color.white, true, 0, true);
            uhPotionShown = -1;
            UhClick(
                uhPotion.Box,
                e =>
            {
                if (UhPotionUsable && !ChatBlocksInput && !pauseMenu && !showHelp && !AnyWindow)
                {
                    potionPressed = true;
                }
            });
            UhSetKey(uhPotion, KeyCode.Alpha1);

            // 2026-12-06: the other five item slots show their key glyphs 2..6 like the original HUD picture (TutorialHUDSettings.img #3);
            //  no item is bound to them here
            for (int i = 1; i < 6; i++)
            {
                var box = uhMain.Rect("left/itemSlotPanel/itemSlot" + i);

                if (box != null)
                {
                    UhSetKey(BuildUhSlot(box, 28, 2), KeyCode.Alpha1 + i);
                }
            }

            // 2026-12-06 Task 4 (right block against the original):
            //  - informationFolder: its icon is the normalAniPath UI/HUD/2019StyleHUD/Animation/InformationNoti_Normal00.ani = Hud.img #67 (bell),
            //    one frame, IMAGE POS -1 -13; the folder box's anchor for it is engine code (NOT FOUND): the main_menu icon's add offset (7, 7)
            //  - fatigueGauge (Hud.img #7) / expBar (#9) are white frames the engine tints; the tint is not in the xui (NOT FOUND in data):
            //    the colours are read off the original HUD picture TutorialHUDSettings.img #3 (fatigue 0,184,215; exp 4,134,182)
            var folder = uhMain.Rect("right/root/informationFolder");

            if (folder != null)
            {
                var bell = uhF.Frame(folder, "InformationNoti_Normal00", "interface2/hud/2026/hud.img#67", 7 - 1, 7 - 13);
                bell.raycastTarget = false;
            }

            var fat = uhMain.Image("right/fatigueGaugeBack/fatigueGauge");

            if (fat != null)
            {
                fat.color = new Color32(0, 184, 215, 255);
            }

            var exp = uhMain.Image("right/root/expBack/expBar");

            if (exp != null)
            {
                exp.color = new Color32(4, 134, 182, 255);
            }

            uhPinnedAt = uhMain.Rect("center/normal/back/skillCoolTimeDrawStartPos");
            uhBuffAt = uhMain.Rect("left/buffCoolTimeDrawStartPos");
            BuildUhBottomExtras(); // needs uhBuffAt (awakening cell)
            // menu buttons (right.xui): the four with a window here open it; the others have no system here and show their DisableImg
            UhMenu("right/root/auction_button", ToggleAuction);
            UhMenu("right/root/myinfo_button", ToggleOriginalInfo);
            UhMenu("right/root/inventory_button", () => ToggleOriginalInventory(false));
            UhMenu("right/root/skill_button", () =>
            {
                skillWindow = !skillWindow;
                inventoryWindow = false;
            });
            UhMenu("normalCharacterSlot/learnedSkill", () =>
            {
                skillWindow = !skillWindow;
                inventoryWindow = false;
            });
            UhMenu("right/root/main_menu", () =>
            {
                if (!pauseMenu)
                {
                    pauseMenu = true;
                }
            });

            foreach (var off in new[]
            {
                "right/root/quest_button",
                "right/root/adventure_button",
                "right/root/informationFolder",
                "right/root/cerashop_button",
                "hudOptionButton",
                "left/buffIconOptionButton"
            })
            {
                var b = uhMain.Button(off);

                if (b != null)
                {
                    b.Interactable = false;
                }
            }
        }

        void UhMenu(string path, Action action)
        {
            var b = uhMain.Button(path);

            if (b == null)
            {
                return;
            }

            b.Clicked = () =>
            {
                if (!ChatBlocksInput && !TownArrivalActive)
                {
                    action();
                }
            };
        }

        UhOrb BuildUhOrb(RectTransform at, string tex, Color surfaceTint, bool trail)
        {
            // hpStartPos / mpStartPos 58 x 58; the orb art sits in the HPMP_vessel 64 x 64 canvas centred on it (vessel frames 54 x 54 at offset 5,5)
            var o = new UhOrb();
            var t = originalHud[tex];
            float cx = 29, cy = 29;
            o.Left = cx - 28;
            o.Top = cy - 28;
            var empty = UhRaw(at, "empty", t, o.Left, o.Top, 56, 56);
            empty.color = new Color(.14f, .14f, .14f, 1);

            if (trail && originalHud.ContainsKey("orbDamageMask"))
            {
                o.Trail = UhRaw(at, "trail", originalHud["orbDamageMask"], o.Left, o.Top, 56, 56);
            }

            o.Fill = UhRaw(at, "fill", t, o.Left, o.Top, 56, 56);
            o.Surface = uhF.Gauge(at, "surface", "interface2/hud/2026/hpmp_vessel.img#1", cx - 27, cy - 27, 54, 54, true);
            o.Surface.color = surfaceTint;

            if (trail && originalHud.ContainsKey("hpInvincible"))
            {
                // 2026-12-08 invincible HP orb: interface2/hud/hp_invincibility/hp_invincibility.img (30 frames 62 x 62, LINEARDODGE), 6 x 5 sheet.
                //  Centred on the orb (the original anchor against hpStartPos is not recovered: 미확인)
                o.Inv = UhRaw(at, "invincible (hp_invincibility.img)", originalHud["hpInvincible"], cx - 31, cy - 31, 62, 62);
                o.Inv.material = uhF.Ui.AdditiveMaterial;
                o.Inv.enabled = false;
            }

            o.Pct = uhF.Numbers(at, "percent", "interface/digit/small_stroke_white.img", 0, cy - 4, 58, 9, 1, 0);
            o.Pct.Glyph = c => c >= '0' && c <= '9' ? c - '0' : c == '%' ? 11 : c == '.' ? 12 : -1;
            return o;
        }

        UhSlot BuildUhSlot(RectTransform box, float size, float inset)
        {
            var s = new UhSlot { Box = box, Size = size };
            s.Icon = UhRaw(box, "icon", null, inset, inset, size, size);
            s.Icon.enabled = false;
            s.Cover = UhBox(box, "cool", inset, inset, size, 0, new Color(0, 0, 0, .68f));
            s.Cover.enabled = false;
            s.Time = uhF.Text(box, "time", 0, (box.rect.height - 12) * .5f, box.sizeDelta.x, 12, size >= 24 ? 11 : 9, Color.white, true, 1);
            s.Time.alignment = TextAnchor.MiddleCenter;
            s.Time.text = "";
            s.Count = uhF.Numbers(
                box,
                "count",
                "interface2/common/digit/item_number.img",
                0,
                box.sizeDelta.y - 11,
                box.sizeDelta.x - 2,
                9,
                2,
                0);
            s.Count.Glyph = c => c >= '0' && c <= '9' ? c - '0' : -1;
            return s;
        }

        // keyshortcut.img: 0..3 arrows, 4 Ctrl, 7 Shift, 10 Alt, 13 Space, 14 '=', 15 Back, 17 Ins, 18 Del, 19 PgUp, 20 PgDn, 21 Home, 22 End,
        //  23 '+', 24 '-', 25 '*', 26 Esc, 27 ';', 28 '\'', 29 ',', 30 '/', 31 Tab, 32 Caps, 33 '-', 34 '/', 35..44 Num0..9, 45..54 '0'..'9',
        //  55..80 'A'..'Z', 81..90 F1..F10 (frames read off the sheet, Research/ui-layer-20261206)
        static int KeyGlyph(KeyCode k)
        {
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9)
            {
                return 45 + (k - KeyCode.Alpha0);
            }

            if (k >= KeyCode.A && k <= KeyCode.Z)
            {
                return 55 + (k - KeyCode.A);
            }

            if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9)
            {
                return 35 + (k - KeyCode.Keypad0);
            }

            if (k >= KeyCode.F1 && k <= KeyCode.F10)
            {
                return 81 + (k - KeyCode.F1);
            }

            switch (k)
            {
                case KeyCode.LeftArrow:
                    return 0;
                case KeyCode.RightArrow:
                    return 1;
                case KeyCode.UpArrow:
                    return 2;
                case KeyCode.DownArrow:
                    return 3;
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                    return 4;
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                    return 7;
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt:
                    return 10;
                case KeyCode.Space:
                    return 13;
                case KeyCode.Equals:
                    return 14;
                case KeyCode.Backspace:
                    return 15;
                case KeyCode.Insert:
                    return 17;
                case KeyCode.Delete:
                    return 18;
                case KeyCode.PageUp:
                    return 19;
                case KeyCode.PageDown:
                    return 20;
                case KeyCode.Home:
                    return 21;
                case KeyCode.End:
                    return 22;
                case KeyCode.KeypadPlus:
                    return 23;
                case KeyCode.Minus:
                    return 24;
                case KeyCode.KeypadMultiply:
                    return 25;
                case KeyCode.Escape:
                    return 26;
                case KeyCode.Semicolon:
                    return 27;
                case KeyCode.Quote:
                    return 28;
                case KeyCode.Comma:
                    return 29;
                case KeyCode.Slash:
                    return 30;
                case KeyCode.Tab:
                    return 31;
                case KeyCode.CapsLock:
                    return 32;
                case KeyCode.KeypadMinus:
                    return 33;
                case KeyCode.KeypadDivide:
                    return 34;
            }

            return -1;
        }

        void UhSetKey(UhSlot s, KeyCode key)
        {
            if (s.KeyShown == key)
            {
                return;
            }

            s.KeyShown = key;
            int g = KeyGlyph(key);
            string piece = g >= 0 ? "interface/keyshortcut.img#" + g : null;

            if (s.Key == null)
            {
                s.Key = uhF.Frame(s.Box, "key", piece ?? "interface/keyshortcut.img#45", 2, 2);
                s.Key.material = uhF.Ui.GraphicMaterial;
            }

            var p = piece != null ? uhAtlas.Piece(piece) : null;
            s.Key.enabled = p != null;

            if (p != null)
            {
                s.Key.sprite = uhAtlas.Sprite(piece);
                s.Key.rectTransform.sizeDelta = new Vector2(p.w, p.h);
            }
        }

        void UhSlotClicked(int slot, bool alt)
        {
            // alt+click pins the quickslot skill's cool time in the row above (the IMGUI HandleCooldownPin rule)
            if (!alt
                || slot < 0
                || slot >= slots.Length
                || slots[slot] == SkillId.Basic)
            {
                return;
            }

            var def = SkillBook.Get(slots[slot], LocalJob);

            if (def != null && SelectableRuntimeSkill((int)def.Id))
            {
                ToggleCooldownTrack(def.Id);
            }
        }

        bool UhPotionUsable
        {
            get
            {
                var p = uhPlayer;

                if (p == null || sim == null)
                {
                    return false;
                }

                float remaining = Mathf.Max(0, p.NextPotionTick - lastHudTick) / 60f;
                return p.Hp > 0
                    && RaidSimulation.NeedsRemy(p)
                    && p.PotionCharges > 0
                    && remaining <= 0
                    && sim.Mode == EncounterMode.Fighting;
            }
        }

        // one slot's picture + cool time state; cover = remaining / duration from the top (dark), time text only while counting
        void UhSlotState(UhSlot s, Texture tex, Rect uv, Color tint, float remaining, float duration, int count)
        {
            if (s.Tex != tex)
            {
                s.Tex = tex;
                s.Icon.texture = tex;
                s.Icon.enabled = tex != null;
            }

            if (s.Uv != uv)
            {
                s.Uv = uv;
                s.Icon.uvRect = uv;
            }

            if (s.Tint != tint)
            {
                s.Tint = tint;
                s.Icon.color = tint;
            }

            float ratio = remaining > 0 ? Mathf.Clamp01(remaining / Mathf.Max(.01f, duration)) : 0;
            float q = Mathf.Round(ratio * s.Size);
            // 2026-12-08 (user: "스택 쿨차는게 보여야해"): while a charge is left the recharge shows as a light gold veil that drains (the icon
            //  stays bright = usable); with no charge left it is the ordinary dark cool-time cover. Colour = project choice (original 미확인).
            bool charging = count > 0 && remaining > 0;

            if (charging != s.Charging)
            {
                s.Charging = charging;
                s.Cover.color = charging ? new Color(1f, .8f, .25f, .38f) : new Color(0, 0, 0, .68f);
            }

            if (q != s.CoverShown)
            {
                s.CoverShown = q;
                s.Cover.enabled = q > 0;
                s.Cover.rectTransform.sizeDelta = new Vector2(s.Size, q);
            }

            int t = remaining <= 0
                ? int.MinValue
                : remaining < 10 ? Mathf.Max(1, Mathf.CeilToInt(remaining * 10)) : -Mathf.CeilToInt(remaining);

            if (t != s.TimeShown)
            {
                s.TimeShown = t;
                s.Time.text = t == int.MinValue ? "" : t > 0 ? (t / 10) + "." + (t % 10) : (-t).ToString();
            }

            if (count != s.CountShown)
            {
                s.CountShown = count;
                s.Count.Set(count < 0 ? "" : count.ToString());
            }
        }

        static readonly Rect FullUv = new Rect(0, 0, 1, 1);

        void UpdateUhBottom(PlayerState p)
        {
            float hp = Mathf.Clamp01(p.Hp / Mathf.Max(1, p.MaxHp)), mp = Mathf.Clamp01(p.Mp / Mathf.Max(1, p.MaxMp));
            float trail = p.Id >= 0 && p.Id < playerTrails.Length ? Mathf.Max(hp, playerTrails[p.Id].Value) : hp;
            UhOrbState(uhHp, hp, trail, Mathf.RoundToInt(hp * 1000));
            UhOrbState(uhMp, mp, mp, Mathf.FloorToInt(mp * 1000));
            UhOrbInvincible(uhHp, p.Hp > 0 && p.Invulnerable > 0);

            for (int i = 0; i < uhSlots.Length && i < slots.Length; i++)
            {
                var s = uhSlots[i];
                UhSetKey(s, SlotKey(i));
                var skill = slots[i];

                if (skill == SkillId.Basic)
                {
                    UhSlotState(s, null, FullUv, Color.white, 0, 1, -1);
                    continue;
                }

                var def = SkillBook.Get(skill);
                bool armed = skill == SkillId.ExtremeOverkill && p.OverkillTime > 0;
                bool mpShort = !armed && p.Mp < def.Mp;
                float cd = SkillUseCooldown(p, skill);
                var vp = RaidVpEffects.Of(p, skill);
                UhSlotState(s, SkillIcon(def), FullUv, mpShort ? new Color(.45f, .55f, 1f) : Color.white, cd,
                    vp.Charges > 0 ? vp.ChargeSeconds : def.Cooldown * vp.Cool, vp.Charges > 0
                        ? vp.Charges - p.ChargesUsed[(int)skill]
                        : -1);
            }

            // item slot 0 = the HP / MP potion (key 1)
            int stock = p.PotionCharges;
            if (AtTown)
            {
                stock = 0;
                foreach (var item in flowItems)
                    if (RaidGoldShop.IsRemy(item.TemplateId)) stock += item.Count;
            }
            if (uhPotionShown != stock)
            {
                uhPotionShown = stock;
                uhPotionCount.text = stock.ToString();
            }
            float potionLeft = !AtTown && sim != null ? Mathf.Max(0, p.NextPotionTick - lastHudTick) / 60f : 0;
            UhSlotState(
                uhPotion,
                PcEquipIcon(RaidGoldShop.RemyIcon),
                FullUv,
                UhPotionUsable || potionLeft > 0 ? Color.white : new Color(.5f, .5f, .5f, 1),
                potionLeft,
                RaidSimulation.PotionCooldownTicks / 60f,
                -1);
            UpdateUhPinned(p);
            UpdateUhBuffs(p);
            UpdateUhBottomExtras(p);
        }

        // ui/hud/hp_invincibility: start.ani = img #20..29, 10 ms each, alpha 0 -> 255; loop.ani = #0..29, 60 ms each; end.ani = #20..29, alpha 255 -> 0.
        void UhOrbInvincible(UhOrb o, bool on)
        {
            if (o.Inv == null)
            {
                return;
            }

            float now = Time.unscaledTime;

            if (on != o.InvOn)
            {
                o.InvOn = on;
                o.InvSince = now;
            }

            float t = now - o.InvSince;
            int frame;
            float alpha;

            if (on)
            {
                frame = t < .1f ? 20 + Mathf.Min(9, (int)(t / .01f)) : (int)((t - .1f) / .06f) % 30;
                alpha = t < .1f ? t / .1f : 1;
            }
            else if (t < .1f)
            {
                frame = 20 + Mathf.Min(9, (int)(t / .01f));
                alpha = 1 - t / .1f;
            }
            else
            {
                if (o.Inv.enabled)
                {
                    o.Inv.enabled = false;
                }

                return;
            }

            o.Inv.enabled = true;
            o.Inv.color = new Color(1, 1, 1, alpha);

            if (frame != o.InvFrame)
            {
                o.InvFrame = frame;
                o.Inv.uvRect = new Rect((frame % 6) / 6f, 1 - (frame / 6 + 1) / 5f, 1 / 6f, 1 / 5f);
            }
        }

        void UhOrbState(UhOrb o, float f, float trail, int pct)
        {
            if (f != o.Shown)
            {
                o.Shown = f;
                o.Fill.rectTransform.anchoredPosition = new Vector2(o.Left, -(o.Top + 56 * (1 - f)));
                o.Fill.rectTransform.sizeDelta = new Vector2(56, 56 * f);
                o.Fill.uvRect = new Rect(0, 0, 1, f);
                o.Surface.fillAmount = f;
            }

            if (o.Trail != null && trail != o.TrailShown)
            {
                o.TrailShown = trail;
                o.Trail.rectTransform.anchoredPosition = new Vector2(o.Left, -(o.Top + 56 * (1 - trail)));
                o.Trail.rectTransform.sizeDelta = new Vector2(56, 56 * trail);
                o.Trail.uvRect = new Rect(0, 0, 1, trail);
            }

            // HPMP_vessel frames 1..32 loop (16 fps: the playback rate of the IMGUI HUD, not a recovered ANI timing)
            int frame = 1 + Mathf.FloorToInt(Time.unscaledTime * 16) % 32;

            if (frame != o.Frame)
            {
                o.Frame = frame;
                o.Surface.sprite = uhAtlas.Sprite(UhVesselPiece(frame));
            }

            if (pct != o.PctShown)
            {
                o.PctShown = pct;
                o.Pct.Set((pct / 10) + "." + (pct % 10) + "%");
            }
        }
        static string[] uhVesselNames;

        static string UhVesselPiece(int f)
        {
            if (uhVesselNames == null)
            {
                uhVesselNames = new string[33];

                for (int i = 0; i < 33; i++)
                {
                    uhVesselNames[i] = "interface2/hud/2026/hpmp_vessel.img#" + i;
                }
            }

            return uhVesselNames[f];
        }

        // center.xui skillCoolTimeDrawStartPos (88,-1) 19 x 21: pinned / running cool times, 19 px icons, step 21, rows upwards
        void UpdateUhPinned(PlayerState p)
        {
            UpdateVisibleCooldowns(p, CooldownPins(p.Job));

            if (visibleCooldowns.Count > 0)
            {
                PrepareTree();
            }

            for (int i = 0; i < visibleCooldowns.Count; i++)
            {
                if (i >= uhPinned.Count)
                {
                    var box = uhF.Node(uhPinnedAt, "cool" + i, (i % UhPinnedPerRow) * 21, -(i / UhPinnedPerRow) * 23, 19, 21);
                    var s = BuildUhSlot(box, 19, 0);
                    int index = i;
                    var pin = box.gameObject.AddComponent<CooldownPinGesture>();
                    UhClick(
                        box,
                        e =>
                    {
                        if (pin.AltAtPress && index < visibleCooldowns.Count)
                        {
                            ToggleCooldownTrack(visibleCooldowns[index]);
                        }
                    });
                    UiManager.SetLayerRecursive(box.gameObject, UiLayer.Hud);
                    uhPinned.Add(s);
                }

                var slot = uhPinned[i];
                UhShow(slot.Box, true);
                var id = visibleCooldowns[i];
                var def = SkillBook.Get(id, p.Job);
                Texture tex;
                Rect uv;
                UhPinnedIcon(def, id, out tex, out uv);
                float left = cooldownRemaining[(int)id], total = cooldownDuration[(int)id];
                var vp = RaidVpEffects.Of(p, id);
                bool cover = left > 0 && (def.BackstepArc != null || SkillUseCooldown(p, id) > 0);
                UhSlotState(slot, tex, uv, Color.white, cover ? left : 0, total, vp.Charges > 0 ? vp.Charges - p.ChargesUsed[(int)id] : -1);
            }

            for (int i = visibleCooldowns.Count; i < uhPinned.Count; i++)
            {
                UhShow(uhPinned[i].Box, false);
            }
        }

        void UhPinnedIcon(SkillDef def, SkillId id, out Texture tex, out Rect uv)
        {
            TreeNode node;

            if ((def.BackstepArc != null && visibleNodes.TryGetValue(170, out node)) || cooldownTreeNodes.TryGetValue(id, out node))
            {
                if (node.icon < 0)
                {
                    tex = node.skill != null ? SkillIcon(node.skill) : null;
                    uv = FullUv;
                    return;
                }

                var atlas = TreeTexture("icons");
                int x = node.icon % 16 * 32, y = atlas.height - (1 + node.icon / 16) * 32;
                tex = atlas;
                uv = new Rect((float)x / atlas.width, (float)y / atlas.height, 32f / atlas.width, 32f / atlas.height);
                return;
            }

            tex = SkillIcon(def);
            uv = FullUv;
        }

        // left.xui buffCoolTimeDrawStartPos (4,14): active buffs as their skill icons, 19 px, step 21 (the original row draws icons only)
        int uhBuffCount;
        Vector2 uhAwakeningCell;
        bool uhAwakeningCellSet;

        void UpdateUhBuffs(PlayerState p)
        {
            uhBuffCount = 0;

            if (p.FrenzyTime > 0)
            {
                UhBuff(SkillBook.Get(SkillId.Frenzy));
            }

            if (p.BerserkTime > 0)
            {
                UhBuff(SkillBook.Get(SkillId.Berserk));
            }

            if (p.OverkillTime > 0)
            {
                UhBuff(SkillBook.Get(SkillId.ExtremeOverkill));
            }

            if (sim != null && p.Hp > 0 && !p.Departed)
            {
                var b = MuseConfirmedBuffs(p);

                if (b.TempoUntil > MuseBuffClock)
                {
                    UhBuff(SkillBook.Get(SkillId.MuseLovelyTempo));
                }

                if (b.SpeedUntil > MuseBuffClock)
                {
                    UhBuff(SkillBook.Get(SkillId.MuseEffectorPower));
                }
                else if (b.ShieldUntil > MuseBuffClock)
                {
                    UhBuff(SkillBook.Get(SkillId.MuseEffectorGroove));
                }
            }

            // the next free cell: the awakening buff (original icon + status_icon_line glow, IMGUI) is drawn there
            uhAwakeningCell = new Vector2(uhBuffCount * 21, 0);
            uhAwakeningCellSet = true;

            for (int i = uhBuffCount; i < uhBuffs.Count; i++)
            {
                UhShow(uhBuffs[i].Box, false);
            }
        }

        void UhBuff(SkillDef def)
        {
            if (def == null || uhBuffCount >= UhBuffCells)
            {
                return;
            }

            if (uhBuffCount >= uhBuffs.Count)
            {
                var box = uhF.Node(uhBuffAt, "buff" + uhBuffCount, uhBuffCount * 21, 0, 19, 19);
                var s = BuildUhSlot(box, 19, 0);
                UiManager.SetLayerRecursive(box.gameObject, UiLayer.Hud);
                uhBuffs.Add(s);
            }

            var slot = uhBuffs[uhBuffCount++];
            UhShow(slot.Box, true);
            UhSlotState(slot, SkillIcon(def), FullUv, Color.white, 0, 1, -1);
        }

        // Frame-space (1280 x 800) position of the free buff cell, for the IMGUI awakening icon (DrawAwakeningBuffIcon x / y).
        bool UhAwakeningCellFrame(out Vector2 at)
        {
            at = default(Vector2);

            if (!UiHudReady || !uhAwakeningCellSet || !UhFresh(uhHudStamp))
            {
                return false;
            }

            var r = UiFrameRect(uhBuffAt);
            float k = UiFramePerUnit();
            at = new Vector2(r.x + uhAwakeningCell.x * k, r.y + uhAwakeningCell.y * k);
            return true;
        }

        // ---- frame-space helpers for the IMGUI parts still drawn next to the uGUI HUD ----
        float UiFramePerUnit()
        {
            float letter = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            return (Screen.height / UiManager.ReferenceHeight) / Mathf.Max(.0001f, letter);
        }

        Rect UiFrameRect(RectTransform rt)
        {
            var ui = UiLayers;

            if (ui == null || rt == null)
            {
                return default(Rect);
            }

            var s = ui.ScreenRect(rt);
            float letter = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            float ox = (Screen.width - 1280 * letter) * .5f, oy = (Screen.height - 800 * letter) * .5f;
            return new Rect((s.x - ox) / letter, (s.y - oy) / letter, s.width / letter, s.height / letter);
        }

        // HP orb centre / radius in the 1280 x 800 frame: the guard charges (Nabel) and the Tab dodge (Bakal) sit around it
        Vector2 HudOrbCentre
        {
            get
            {
                if (UiHudReady && UhFresh(uhHudStamp))
                {
                    var r = UiFrameRect(uhHpAt);
                    return r.center;
                }

                return new Vector2(342, 714);
            }
        }
        float HudOrbRadius => UiHudReady && UhFresh(uhHudStamp) ? 27f * UiFramePerUnit() : 54f;

        // ================= follow-up 2 (task 5): Lv number, fatigue numbers, guard charges, awakening buff =================
        // - Lv: right.xui expBack/lvNumberSetStartPos (17,9) 45 x 14 is an engine number set; the original HUD picture
        //   (TutorialHUDSettings.img #3, 1:1) shows "Lv. 115" there in plain text, colour 161,133,76 (read off the picture), ~11 px, no outline.
        //   115 = the characters' level (DnfStats.For(job).Level). The font is engine (NOT FOUND): the UI font at 11 px.
        // - fatigue: the same picture shows "156/156" centred on the fatigue bar in Small_Stroke_White digits (#13 = '/'). There is no
        //   fatigue system here, the bar is drawn full, so the text is max / max (156 = the picture's Lv115 value; engine placement NOT FOUND:
        //   centred on the bar's visible part x 36..156, y 8).
        // - guard charges (Nabel): the original art of the IMGUI ring (Tools/ImportGuardGaugeHud.py) moved onto the Hud layer: SpecialGaugeCommon
        //   #0 slot ring / #1 ring tinted 222,72,251 filled radially from 12 o'clock while a charge refills (gauge.ani's rotating mask), the
        //   guard icon ArtificialGodRaidGuardIcon.img #0 per charge, the same slot positions around the HP orb (video-measured, v85).
        // - awakening buff: the cell after the buff row (left.xui buffCoolTimeDrawStartPos): skill icon 19 x 19, status_icon_line.img #0..#29
        //   (70 ms, LINEARDODGE) around it, the raid buff cover Navigation.img #60 at (-2,-2) cut to the share left. Was IMGUI: its cover was
        //   drawn ~8 px up-left of the icon (a group rect not scaled with the matrix); one uGUI cell fixes that.
        Text uhLv;
        UiNumberSet uhFatigue;
        int uhLvShown = -1;

        sealed class UhGuardSlot
        {
            public RectTransform At;
            public Image Ring, Sweep, Icon;
            public float SweepShown = -1;
            public bool IconShown;
        }
        readonly UhGuardSlot[] uhGuard = new UhGuardSlot[3];
        RectTransform uhGuardRoot;
        int uhGuardCharges = -1;
        float uhGuardUseAt = -10;
        int uhGuardUseSlot = -1;
        Image uhGuardUse;
        RectTransform uhAwkCell;
        RawImage uhAwkIcon;
        Image uhAwkLine, uhAwkCover;
        Texture uhAwkTex;
        int uhAwkLineFrame = -1;
        float uhAwkCoverShown = -1;
        const string UhGaugeCommon = "interface2/hud/specialgauge/specialgaugecommon.img#",
            UhGuardIcon = "contents/2025/artificialgodraid/ui/etc/guardgauge/artificialgodraidguardicon.img#0";
        static readonly Vector2[] UhGuardAt = { new Vector2(-1.84f, -.34f), new Vector2(-1.61f, -1f), new Vector2(-1.14f, -1.55f) };

        void BuildUhBottomExtras()
        {
            var lvAt = uhMain.Rect("right/root/expBack/lvNumberSetStartPos");

            if (lvAt != null)
            {
                uhLv = uhF.Text(lvAt, "Lv", 0, 1, 45, 14, 11, new Color32(161, 133, 76, 255), false, 0);
            }

            var fatAt = uhMain.Rect("right/fatigueGaugeBack");

            if (fatAt != null)
            {
                uhFatigue = uhF.Numbers(fatAt, "fatigueNumber", "interface/digit/small_stroke_white.img", 36, 8, 120, 9, 1, 0);
                uhFatigue.Glyph = c => c >= '0' && c <= '9' ? c - '0' : c == '/' ? 13 : -1;
                uhFatigue.Set("156/156");
            }

            // guard ring around the HP orb (hpStartPos 58 x 58, centre 29,29; R = 27)
            uhGuardRoot = uhF.Node(uhHpAt, "guard charges", 29, 29, 0, 0);
            const float R = 27, slotScale = .73f * R / 34f, iconScale = .64f * R / 20f;

            for (int i = 0; i < 3; i++)
            {
                var g = new UhGuardSlot();
                g.At = uhF.Node(
                    uhGuardRoot,
                    "slot" + i,
                    UhGuardAt[i].x * R,
                    UhGuardAt[i].y * R,
                    0,
                    0); // IMGUI offsets are y-down like Node's
                // frames are placed by their canvas offset around a 60 x 60 canvas centred on the slot (anchor 30,30)
                g.Ring = uhF.Frame(g.At, "ring", UhGaugeCommon + "0", -30 * slotScale, -30 * slotScale, slotScale, slotScale);
                g.Sweep = uhF.Frame(g.At, "sweep", UhGaugeCommon + "1", -30 * slotScale, -30 * slotScale, slotScale, slotScale);
                g.Sweep.type = Image.Type.Filled;
                g.Sweep.fillMethod = Image.FillMethod.Radial360;
                g.Sweep.fillOrigin = (int)Image.Origin360.Top;
                g.Sweep.fillClockwise = true;
                g.Sweep.color = new Color32(222, 72, 251, 255);
                g.Sweep.fillAmount = 0;
                g.Icon = uhF.Frame(g.At, "icon", UhGuardIcon, -10 * iconScale, -10 * iconScale, iconScale, iconScale);
                uhGuard[i] = g;
            }

            uhGuardUse = uhF.Frame(uhGuardRoot, "use", UhGuardIcon, 0, 0, iconScale, iconScale);
            uhGuardUse.enabled = false;
            UhShow(uhGuardRoot, false);
            // awakening buff cell (positioned per frame after the buff icons)
            uhAwkCell = uhF.Node(uhBuffAt, "awakening", 0, 0, 19, 19);
            uhAwkIcon = UhRaw(uhAwkCell, "icon", null, 0, 0, 19, 19);
            var line = uhAtlas.Piece("interface/status_icon_line.img#0");
            uhAwkLine = uhF.Frame(
                uhAwkCell,
                "line",
                "interface/status_icon_line.img#0",
                -16 - (line != null ? line.ox : 0),
                -15 - (line != null ? line.oy : 0),
                1,
                1,
                true);
            uhAwkCover = uhF.Gauge(
                uhAwkCell,
                "cover",
                "contents/2025/artificialgodraid/ui/navigation/navigation.img#60",
                -2,
                -2,
                23,
                23,
                true);
            uhAwkCover.fillOrigin = (int)Image.OriginVertical.Top;
            uhAwkCover.color = new Color(1, 1, 1, .85f);
            UhShow(uhAwkCell, false);
        }

        void UpdateUhBottomExtras(PlayerState p)
        {
            if ((int)p.Job != uhLvShown && uhLv != null)
            {
                uhLvShown = (int)p.Job;
                uhLv.text = "Lv. " + DnfStats.For(p.Job).Level;
            } // once per job (For() builds a sheet)
            // guard (Nabel only)
            bool guard = sim != null && sim.IsNabel && p.Guard != null;
            UhShow(uhGuardRoot, guard);

            if (guard)
            {
                int charges = Mathf.Clamp(p.Guard.Charges, 0, 3);

                if (uhGuardCharges > charges)
                {
                    uhGuardUseSlot = charges;
                    uhGuardUseAt = Time.unscaledTime;
                }

                uhGuardCharges = charges;

                for (int i = 0; i < 3; i++)
                {
                    var g = uhGuard[i];
                    bool icon = i < charges;

                    if (icon != g.IconShown)
                    {
                        g.IconShown = icon;
                        g.Icon.enabled = icon;
                    }

                    float sweep = 0;

                    if (i == charges && p.Guard.NextChargeTick >= 0)
                    {
                        sweep = 1 - Mathf.Clamp01((p.Guard.NextChargeTick - sim.TickIndex) / (float)NabelGuard.RechargeTicks);
                    }

                    sweep = Mathf.Round(sweep * 32) / 32f;

                    if (sweep != g.SweepShown)
                    {
                        g.SweepShown = sweep;
                        g.Sweep.fillAmount = sweep;
                    }
                }

                float u = Time.unscaledTime - uhGuardUseAt;
                bool use = uhGuardUseSlot >= 0 && uhGuardUseSlot < 3 && u < .264f;

                if (uhGuardUse.enabled != use)
                {
                    uhGuardUse.enabled = use;
                }

                if (use)
                {
                    float sc = u < .066f
                        ? Mathf.Lerp(1, 1.4f, u / .066f)
                        : Mathf.Lerp(1.4f, 1.5f, (u - .066f) / .198f),
                        a = u < .066f ? 1 : 1 - (u - .066f) / .198f;
                    const float iconScale = .64f * 27 / 20f;
                    var at = uhGuard[uhGuardUseSlot].At.anchoredPosition;
                    uhGuardUse.rectTransform.anchoredPosition = at + new Vector2(-10 * iconScale * sc, 10 * iconScale * sc);
                    uhGuardUse.rectTransform.localScale = new Vector3(sc, sc, 1);
                    uhGuardUse.color = new Color(1, 1, 1, a);
                }
            }

            // awakening buff (Muse On the Stage / Finale) in the cell after the buff icons
            int until = sim != null && p.Hp > 0 && !p.Departed ? MuseConfirmedBuffs(p).AwakeningUntil : 0, left = until - MuseBuffClock;
            bool awk = left > 0 && uhBuffCount < UhBuffCells;
            UhShow(uhAwkCell, awk);

            if (!awk)
            {
                awBuffUntilSeen = 0;
                return;
            }

            if (until > awBuffUntilSeen + 60 || awBuffUntilSeen == 0)
            {
                awBuffTotalTicks = Mathf.Max(left, 1);
            }

            awBuffUntilSeen = until;
            uhAwkCell.anchoredPosition = new Vector2(uhBuffCount * 21, 0);
            var skill = awBuffTotalTicks >= (MuseRules.StageTicks + MuseRules.FinaleTicks) / 2
                ? SkillId.MuseFinale
                : SkillId.MuseOnTheStage;
            var tex = SkillIcon(SkillBook.Get(skill));

            if (tex != uhAwkTex)
            {
                uhAwkTex = tex;
                uhAwkIcon.texture = tex;
                uhAwkIcon.enabled = tex != null;
            }

            int lf = (int)(Time.unscaledTime / .07f) % 30;

            if (lf != uhAwkLineFrame)
            {
                uhAwkLineFrame = lf;
                uhAwkLine.sprite = uhAtlas.Sprite(UhLinePiece(lf));
            }

            float cover = Mathf.Round(Mathf.Clamp01(left / (float)awBuffTotalTicks) * 23) / 23f;

            if (cover != uhAwkCoverShown)
            {
                uhAwkCoverShown = cover;
                uhAwkCover.fillAmount = cover;
            }
        }
        static string[] uhLineNames;

        static string UhLinePiece(int f)
        {
            if (uhLineNames == null)
            {
                uhLineNames = new string[30];

                for (int i = 0; i < 30; i++)
                {
                    uhLineNames[i] = "interface/status_icon_line.img#" + i;
                }
            }

            return uhLineNames[f];
        }

        // ================= boss bar (boss.xui) =================
        static readonly HashSet<string> UhBossSkip = new HashSet<string> {
            "hp_bar_back", "hp_bar_front", "whiteHistoryImg", // rebuilt below as back / white history / line gauges
            "line_count", "infinity",                          // HP line counter: removed by the user (2026-12-03)
            "ignite_only", "damage_increase_olny", "ignite", "neutralize_tooltip", // other boss systems (ignite) / hover tooltip
            "party_damage", "overflow_gauge", "shield_gauge", "invincible", "neverDie", "noti_pattern", "noti_reward", "noti_lock", "overflow_ani_group", "icon_pos" };
        Image uhBossFront, uhBossHistory, uhBossGroggy, uhBossTakenIcon;
        Text uhBossName, uhBossPct, uhBossTakenText;
        Image uhBossFace;
        RectTransform uhBossFaceAt, uhBossFill;
        int uhBossFaceShown = -1;
        string uhBossNameShown;
        int uhBossPctShown = -1, uhBossTakenShown = -1;
        Color uhBossTakenColor;

        void BuildUhBoss()
        {
            var layout = uhAtlas.Layout("contents/system/monsterhpbar_2024/boss.xui");
            // 2026-12-06 follow-up 2 (task 2): contents/system/monsterhpbar_2024/window.xui places boss_container at (0,90); the window itself
            //  sits at the screen's top-left in the live raid (reference videos: boss name row at y ~98, bar from x ~4, under the party cards).
            //  Was top centre y 8 (an estimate).
            uhBossRoot = uhF.Node(uhRoot, "boss.xui", 0, 90, 534, 67);
            uhBoss = XuiBuilder.Build(uhF, layout, uhBossRoot, -1, UhBossSkip);
            var top = uhBoss.Rects[0];
            // hp_bar (41,22) 489 x 20: empty line (monster_hp_ver2 #12), white history (#18), line colour (#15 green: the colour cycle is not wired)
            uhBossFill = uhF.Node(top, "hp_bar", 41, 22, 489, 20);
            uhBossFill.SetSiblingIndex(1); // over the background, under name / face / percent
            uhF.Stretch(uhBossFill, "back", "interface/newstyle/windows/monster_hp/monster_hp_ver2.img#12", 0, 0, 489, 20);
            uhBossHistory = uhF.Gauge(uhBossFill, "history", "interface/newstyle/windows/monster_hp/monster_hp_ver2.img#18", 0, 0, 489, 20);
            uhBossFront = uhF.Gauge(uhBossFill, "line", "interface/newstyle/windows/monster_hp/monster_hp_ver2.img#15", 0, 0, 489, 20);
            uhBossName = uhBoss.Text("name");
            uhBossPct = uhBoss.Text("percent");
            uhBossFaceAt = uhBoss.Rect("face");
            var faceImg = uhBoss.Image("face");

            if (faceImg != null)
            {
                faceImg.enabled = false;
            }

            uhBossFace = uhF.Frame(uhBossFaceAt, "portrait", UhBossFacePiece(2539), 0, 0);
            uhBossFace.enabled = false;
            uhBossGroggy = uhBoss.Gauge("neutralize/neutralize_gauge");
            uhBossTakenIcon = uhBoss.Image("neutralize/damage_increase_icon_1");
            uhBossTakenText = uhBoss.Text("neutralize/damage_increase_txt_1");

            if (uhBossTakenText != null)
            {
                uhBossTakenText.alignment = TextAnchor.UpperLeft;
            }
        }

        //  contents/2025/artificialgodraid/monster/nightmare/subconsciousness/subconsciousness.mob (109017367): [name] <7::AG_Subconsciousness_green_name>
        //  "무의식의 사념", [face image] Monster/MonsterFace.img 2534, [level] 135, [use boss hp gague ui] (dump: Research/nabel-interfere-gate-20261207/
        //  subconsciousness-mob.txt). The "보스-" category prefix the raid bosses carry is engine text and NOT FOUND for this monster: level + name only.
        //  No nightmare monster alive (killed / not spawned) -> the bar is hidden in that room.
        NabelObjective UhNightmareMob()
        {
            if (sim == null || !sim.NabelInNightmare)
            {
                return null;
            }

            foreach (var o in sim.NabelObjectives)
            {
                if (o.Active && o.Kind == NabelObjectiveKind.CorridorMob && o.Variant == RaidSimulation.MobNightmare && o.Hp > 0)
                {
                    return o;
                }
            }

            return null;
        }
        const string UhNightmareName = "Lv135 무의식의 사념";
        const int UhNightmareFace = 2534;

        void UpdateUhNightmareBoss(NabelObjective o)
        {
            float raw = Mathf.Clamp01(o.Hp / Mathf.Max(1, o.MaxHp)), ratio = SmoothHp(-3, raw);
            uhBossFront.fillAmount = ratio;
            uhBossHistory.fillAmount = ratio;

            if (!ReferenceEquals(UhNightmareName, uhBossNameShown))
            {
                uhBossNameShown = UhNightmareName;

                if (uhBossName != null)
                {
                    uhBossName.text = UhNightmareName;
                }
            }

            int pct = Mathf.RoundToInt(raw * 10000);

            if (pct != uhBossPctShown && uhBossPct != null)
            {
                uhBossPctShown = pct;
                uhBossPct.text = (pct / 100) + "." + (pct % 100).ToString("00") + "%";
            }

            if (uhBossGroggy != null)
            {
                uhBossGroggy.fillAmount = 1;
            }

            if (uhBossTakenShown != 100 && uhBossTakenText != null)
            {
                uhBossTakenShown = 100;
                uhBossTakenText.text = BossTakenText(100, sim.TickIndex);
            }

            if (BossTakenOrange != uhBossTakenColor)
            {
                uhBossTakenColor = BossTakenOrange;

                if (uhBossTakenIcon != null)
                {
                    uhBossTakenIcon.color = BossTakenOrange;
                }

                if (uhBossTakenText != null)
                {
                    uhBossTakenText.color = BossTakenOrange;
                }
            }

            if (UhNightmareFace != uhBossFaceShown)
            {
                uhBossFaceShown = UhNightmareFace;
                uhBossFace.sprite = uhAtlas.Sprite(UhBossFacePiece(UhNightmareFace));
                uhBossFace.enabled = uhBossFace.sprite != null;
            }
        }

        void UpdateUhBoss()
        {
            if (sim.IsNabel && sim.NabelInNightmare)
            {
                var nm = UhNightmareMob();

                if (nm != null)
                {
                    UpdateUhNightmareBoss(nm);
                }

                return;
            }

            float ratio = SmoothHp(-1, Mathf.Clamp01((float)RaidHp.Fraction(sim.Boss.Hp, sim.Boss.MaxHp)));
            uhBossFront.fillAmount = ratio;
            uhBossHistory.fillAmount = Mathf.Max(ratio, dawnHud != null ? dawnHud.BossDamageFraction : bossTrail.Value);
            // name control (43,3): "Lv145 보스-인공신 아니마" as the live raid shows it (reference videos: Anima / Mori, normal difficulty; the
            //  "Lv145 보스-" prefix is engine text from the .mob level / category); dragons from their .mob, Bakal as before
            string name = sim.IsNabel
                ? UhNabelBossName(sim.NabelStage, sim.NabelBossPhase)
                : sim.IsTraining ? (sim.Training[RaidSimulation.TrKind] == 2 ? "Lv120 황금 샌드백" : "Lv120 샌드백") /* sandbag.mob / goldsandbag.mob [level] 120, [name] ([category] [fixture]: no 보스- prefix) */
                : sim.IsErgon ? ErgonHudName /* 2026-12-11 ergon_phase_1.mob [level] 135, [name] 은자 에르곤 */
                : sim.InDragonBossRoom ? DragonHudName[Mathf.Clamp(sim.BakalDragon, 0, 2)] : "Lv140 보스-폭룡왕 바칼";

            if (!ReferenceEquals(name, uhBossNameShown) && name != uhBossNameShown)
            {
                uhBossNameShown = name;

                if (uhBossName != null)
                {
                    uhBossName.text = name;
                }
            }

            int pct = Mathf.RoundToInt(Mathf.Clamp01((float)RaidHp.Fraction(sim.Boss.Hp, sim.Boss.MaxHp)) * 10000);

            if (pct != uhBossPctShown && uhBossPct != null)
            {
                uhBossPctShown = pct;
                uhBossPct.text = (pct / 100) + "." + (pct % 100).ToString("00") + "%";
            }

            // groggy gauge shows what is LEFT (user 2026-12-03), empty while groggy
            bool groggy = sim.Boss.StaggerTime > 0 || sim.InDragonBossRoom && sim.DragonAction == RaidSimulation.DragonActNeutralize
                || sim.IsErgon && sim.ErgonInRecovery; // 2026-12-11 Ergon stage 2: empty for the 15 s recovery lock (ErgonNeutralize.cs)

            if (uhBossGroggy != null)
            {
                uhBossGroggy.fillAmount = groggy ? 0 : Mathf.Clamp(100f - sim.Boss.Stagger, 0, 100) / 100f;
            }

            int taken = Mathf.Max(0, Mathf.RoundToInt(sim.BossTakenRateHud * 100f));
            Color tint = taken < 100 ? BossTakenGrey : taken <= 125 ? BossTakenOrange : BossTakenRed;

            if (taken != uhBossTakenShown && uhBossTakenText != null)
            {
                uhBossTakenShown = taken;
                uhBossTakenText.text = BossTakenText(taken, sim.TickIndex);
            }

            if (tint != uhBossTakenColor)
            {
                uhBossTakenColor = tint;

                if (uhBossTakenIcon != null)
                {
                    uhBossTakenIcon.color = tint;
                }

                if (uhBossTakenText != null)
                {
                    uhBossTakenText.color = tint;
                }
            }

            // portrait (face slot 13,20 24 x 24): each boss .mob [face image] Monster/MonsterFace.img frame (follow-up 2, task 2; the Nabel
            //  idle-frame IMGUI portrait and the Bakal Art/boss1 crop are gone)
            int faceId = sim.IsNabel ? (sim.NabelStage == 0
                ? (sim.NabelBossPhase == 2 ? 2540 : 2539)
                : sim.NabelStage == 1 ? 2543 : (sim.NabelBossPhase == 2 ? 2528 : 2527))
                : sim.IsTraining ? (sim.Training[RaidSimulation.TrKind] == 2 ? 2189 : 1452) /* sandbag.mob / goldsandbag.mob [face image] */
                : sim.IsErgon ? sim.ErgonFaceNow /* 2026-12-12 phase 2 = ergon_phase_2.mob 2416; 2026-12-11 ergon_phase_1.mob [face image] Monster/monsterFace.img 2415 (in the HUD atlas, Tools/ImportXuiUi.py hud) */
                : sim.InDragonBossRoom ? 2209 + Mathf.Clamp(sim.BakalDragon, 0, 2) : sim.Boss.Phase <= 1 ? 2197 : 2198;

            if (faceId != uhBossFaceShown)
            {
                uhBossFaceShown = faceId;
                uhBossFace.sprite = uhAtlas.Sprite(UhBossFacePiece(faceId));

                if (uhBossFace.sprite == null && sim.IsTraining && trAtlas != null)
                {
                    uhBossFace.sprite = trAtlas.Sprite(UhBossFacePiece(faceId)); // 황금 샌드백 2189 is in the training atlas
                }

                uhBossFace.enabled = uhBossFace.sprite != null;
            }
        }
        static readonly Dictionary<int, string> uhFacePieces = new Dictionary<int, string>();

        static string UhBossFacePiece(int id)
        {
            string s;

            if (!uhFacePieces.TryGetValue(id, out s))
            {
                uhFacePieces[id] = s = "monster/monsterface.img#" + id;
            }

            return s;
        }
        static readonly string[,] uhNabelNames = new string[3, 3];

        // 2026-12-11 깨어난 숲 (극): "Lv135 보스-은자 에르곤" -- the "Lv<level> 보스-" prefix as the other bosses (ergon_phase_1.mob [pseudo boss],
        //  like the Anima / Hismar .mob files that show it); the in-game text of the original 극 HUD is 미확인
        static readonly string ErgonHudName = "Lv" + RaidSimulation.ErgonLevel + " 보스-" + RaidSimulation.ErgonName;
        static string UhNabelBossName(int stage, int phase)
        {
            int st = Mathf.Clamp(stage, 0, 2), ph = Mathf.Clamp(phase, 0, 2);
            return uhNabelNames[st, ph] ?? (uhNabelNames[st, ph] = "Lv145 보스-" + NabelPatternRules.Name(st, ph));
        }
        // Bakal HP lock marker: placed on the uGUI hp_bar (was the 1.5x IMGUI bar)
        Rect HudBossFillFrame => UiHudReady && UhFresh(uhBossStamp) ? UiFrameRect(uhBossFill) : new Rect(80.5f, 110.5f, 733.5f, 30);

        // ================= party (Party_base cards, engine-drawn) =================
        // 2026-12-06 follow-up 2 (task 1): which party frame the original shows in a 4-player raid. The live Nabel raid (reference videos
        //  y5wM7MB6TSA / 1IS47DG3Rcg, 1080p, UI scale 1.325) shows the classic party cards in a row at the top-left, one per member in slot
        //  order (the local player included), and NOT the trimmed party frame (contents/system/trimmedpartyframe: the black "G1" panel at
        //  the left middle, which was drawn here before). The cards have no xui: Interface2/Party/PartyBase/Party_base.img #0 (131 x 29:
        //  portrait box 1..28, name row, two gauge rows split by the card's own lines at y 15 / 21), HP #1 red 99 x 3, MP #2 blue 99 x 3,
        //  damage trail #8 grey. Card x = 2 + slot x 145, y 10 and the name colours (local 142,206,221 / others 200,196,180) are measured
        //  off the video (engine values, NOT FOUND in data). Portraits are the character's own head (engine CNUIFace = the avatar), drawn by
        //  the existing IMGUI pose path into the card's box (DrawUhPartyFacesImgui), as the old IMGUI roster did.
        sealed class UhUnit
        {
            public RectTransform Root, Face;
            public Text Name;
            public Image Hp, HpLoss, Mp;
            public string NameShown;
            public Color NameColor;
            public int Shown = -1;
        }
        readonly UhUnit[] uhUnits = new UhUnit[4];
        int uhIdleFrame = -1;
        const string UhPartyBase = "interface2/party/partybase/party_base.img#";
        static readonly Color UhNameSelf = new Color32(142, 206, 221, 255), UhNameOther = new Color32(200, 196, 180, 255);

        void BuildUhParty()
        {
            uhPartyRoot = uhF.Node(uhRoot, "party cards (Party_base.img)", 0, 0, 0, 0);
            uhPartyRoot.anchorMin = uhPartyRoot.anchorMax = uhPartyRoot.pivot = new Vector2(0, 1);
            uhPartyRoot.anchoredPosition = Vector2.zero;

            for (int u = 0; u < 4; u++)
            {
                var card = uhF.Node(uhPartyRoot, "card" + u, 2 + u * 145, 10, 131, 29);
                var unit = new UhUnit { Root = card };
                uhF.Frame(card, "base", UhPartyBase + "0", 0, 0);
                unit.Face = uhF.Node(card, "face", 1, 1, 27, 26);
                unit.HpLoss = uhF.Gauge(card, "hpTrail", UhPartyBase + "8", 30, 17, 99, 3);
                unit.Hp = uhF.Gauge(card, "hp", UhPartyBase + "1", 30, 17, 99, 3);
                unit.Mp = uhF.Gauge(card, "mp", UhPartyBase + "2", 30, 23, 99, 3);
                unit.Name = uhF.Text(card, "name", 32, 2, 96, 12, 11, UhNameOther, false, 0);
                unit.NameColor = UhNameOther;
                uhUnits[u] = unit;
            }
        }
        static readonly Color UhGreyName = new Color(.55f, .55f, .55f, 1);

        void UpdateUhParty()
        {
            int localId = uhPartyLocal != null ? uhPartyLocal.Id : -1;

            for (int card = 0; card < 4; card++)
            {
                var unit = uhUnits[card];

                if (unit == null)
                {
                    continue;
                }

                int slot = PartyCardSlot(
                    card,
                    localId); // 2026-12-06 the local player's own party (Nabel 꿈의 간섭: twelve seats); slot = card otherwise
                PlayerState p = null;

                for (int i = 0; i < sim.Players.Count; i++)
                {
                    if (sim.Players[i].Id == slot)
                    {
                        p = sim.Players[i];
                        break;
                    }
                }

                UhShow(unit.Root, p != null);

                if (p == null)
                {
                    continue;
                }

                string nick = string.IsNullOrEmpty(p.Name) ? JobName(p.Job) : p.Name;

                if (nick != unit.NameShown)
                {
                    unit.NameShown = nick;
                    unit.Name.text = nick;
                }

                var nameColor = p.Hp > 0 && !p.Departed && !p.Disconnected ? (slot == localId ? UhNameSelf : UhNameOther) : UhGreyName;

                if (unit.Name.color != nameColor)
                {
                    unit.Name.color = nameColor;
                }

                float hp = Mathf.Clamp01(p.Hp / Mathf.Max(1, p.MaxHp));
                unit.Hp.fillAmount = hp;
                unit.HpLoss.fillAmount = Mathf.Max(hp, p.Id < playerTrails.Length ? playerTrails[p.Id].Value : hp);
                unit.Mp.fillAmount = Mathf.Clamp01(p.Mp / Mathf.Max(1, p.MaxMp));
            }
        }

        // The card portraits: the member's own avatar head clipped to the card's face box (same pose path as the pre-4.9 IMGUI roster).
        void DrawUhPartyFacesImgui()
        {
            if (!UiHudReady || !UhFresh(uhPartyStamp) || sim == null || uhPartyRoot == null || !uhPartyRoot.gameObject.activeInHierarchy)
            {
                return;
            }

            int localId = uhPartyLocal != null ? uhPartyLocal.Id : -1;

            for (int card = 0; card < 4; card++)
            {
                var unit = uhUnits[card];

                if (unit == null || !unit.Root.gameObject.activeSelf)
                {
                    continue;
                }

                int slot = PartyCardSlot(card, localId);
                PlayerState p = null;

                for (int i = 0; i < sim.Players.Count; i++)
                {
                    if (sim.Players[i].Id == slot)
                    {
                        p = sim.Players[i];
                        break;
                    }
                }

                if (p == null)
                {
                    continue;
                }

                var r = UiFrameRect(unit.Face);

                if (r.width <= 1)
                {
                    continue;
                }

                float k = r.width / 43f; // the old roster's 43 x 48 box at 1.6 scale
                WorldDraw.BeginGroup(r);
                var tint = p.Hp > 0 ? Color.white : Color.gray;

                if (IsImportedJob(p.Job))
                {
                    DrawImportedPose(
                        p.Job,
                        "idle",
                        0,
                        new Vector2(
                            22 * k,
                            (p.Job == CharacterJob.FemaleElementalist ? 130 : p.Job == CharacterJob.FemaleNenMaster ? 170 : 195) * k),
                        1.6f * k,
                        1,
                        tint,
                        look: p.Look);
                }

                if (uhIdleFrame < 0)
                {
                    uhIdleFrame = art["player"].clips.First(c => c.name == "idle").frames[0];
                }

                if (!IsImportedJob(p.Job))
                {
                    DrawAvatar(
                        p.Look,
                        uhIdleFrame,
                        new Vector2(25 * k, (p.Job == CharacterJob.Muse ? 142 : 185) * k),
                        1.6f * k,
                        1,
                        tint,
                        false,
                        true);
                }

                WorldDraw.EndGroup();
            }
        }

        // ================= casting gauge (castinggauge.xui) =================
        Image uhCastGauge;
        RawImage uhCastFace;
        Text uhCastText;
        string uhCastName;

        void BuildUhCast()
        {
            var layout = uhAtlas.Layout("ui/guide/castinggauge.xui");
            // POPUPWINDOW HAlign LEFT / VAlign TOP, AlignOffset 0,0: the engine places it (NOT FOUND) -> centred over the HUD (estimate)
            uhCastRoot = uhF.Node(uhRoot, "castinggauge.xui", 0, 0, 160, 35);
            uhCastRoot.anchorMin = uhCastRoot.anchorMax = new Vector2(.5f, 0);
            uhCastRoot.pivot = new Vector2(.5f, 0);
            uhCastRoot.anchoredPosition = new Vector2(
                0,
                200); // above the boss screen gauge (bottom 620 of the 800 frame) and the pinned cool-time rows
            uhCast = XuiBuilder.Build(uhF, layout, uhCastRoot);
            uhCastGauge = uhCast.Image("gauge");

            if (uhCastGauge != null)
            {
                uhCastGauge.type = Image.Type.Filled;
                uhCastGauge.fillMethod = Image.FillMethod.Horizontal;
                uhCastGauge.fillOrigin = 0;
            }

            var faceAt = uhCast.Rect("faceIcon");

            if (faceAt != null)
            {
                uhCastFace = UhRaw(faceAt, "skill", null, 1, 1, 19, 19);
                uhCastFace.enabled = false;
            }

            uhCastText = uhCast.Text("explain_text");
            UhShow(uhCastRoot, false);
        }

        void UpdateUhCast()
        {
            if (uhCastGauge != null)
            {
                uhCastGauge.fillAmount = Mathf.Clamp01(uhCastProgress);
            }

            var def = SkillBook.For(uhPlayer, uhCastSkill);

            if (def != null && def.Name != uhCastName)
            {
                uhCastName = def.Name;

                if (uhCastText != null)
                {
                    uhCastText.text = def.Name;
                }
            }

            var icon = def != null ? SkillIcon(def) : null;

            if (uhCastFace != null && uhCastFace.texture != icon)
            {
                uhCastFace.texture = icon;
                uhCastFace.enabled = icon != null;
            }
        }

        // ================= revive coin window (usecoinwindow_raidcoincount.xui) =================
        Text uhCoinOwn, uhCoinUsed;
        int uhCoinShown = -1;

        void BuildUhRevive()
        {
            var layout = uhAtlas.Layout("ui/usecoin/usecoinwindow_raidcoincount.xui");
            // POPUPWINDOW HAlign LEFT / VAlign TOP, AlignOffset (250,284) in the 800 x 600 UI -> 150 px left of the centre, 284 down
            uhReviveRoot = uhF.Node(uhRoot, "usecoinwindow_raidcoincount.xui", 0, 0, 310, 162);
            uhReviveRoot.anchorMin = uhReviveRoot.anchorMax = new Vector2(.5f, 1);
            uhReviveRoot.pivot = new Vector2(0, 1);
            uhReviveRoot.anchoredPosition = new Vector2(250 - 400, -284);
            uhRevive = XuiBuilder.Build(uhF, layout, uhReviveRoot);
            // the background is a nine-patch (NinePatchArea X 80..230, Y 20..142) drawn at its own 310 x 162 size: plain frame is exact
            uhCoinOwn = uhRevive.Text("txt_own_coin");
            uhCoinUsed = uhRevive.Text("txt_usable_coin");
            UhShow(uhReviveRoot, false);
        }

        void UpdateUhRevive()
        {
            int charges = sim.ReviveCharges;

            if (charges == uhCoinShown)
            {
                return;
            }

            uhCoinShown = charges;

            if (uhCoinOwn != null)
            {
                uhCoinOwn.text = charges.ToString();
            }

            if (uhCoinUsed != null)
            {
                uhCoinUsed.text = (3 - charges) + "/3"; // 코인사용횟수: used / the party's three shared revives
            }
        }
        bool UhReviveWanted => UiHudReady && UhFresh(uhReviveStamp);

        // ================= per frame =================
        void UpdateUiHud()
        {
            if (!EnsureUiHud())
            {
                return;
            }

            bool hud = UhFresh(uhHudStamp) && uhPlayer != null && uiHudWanted;
            UhShow(uhBottom, hud);

            if (hud)
            {
                UpdateUhBottom(uhPlayer);
            }

            bool boss = UhFresh(uhBossStamp)
                && sim != null
                && inGame
                && !(sim.IsNabel
                    && sim.NabelInNightmare
                    && UhNightmareMob() == null); // 2026-12-07 nightmare room: its own monster or nothing
            UhShow(uhBossRoot, boss);

            if (boss)
            {
                UpdateUhBoss();
            }

            bool mob = uhMobRoot != null && UhFresh(uhMobStamp) && sim != null && inGame;

            if (mob)
            {
                UhShow(uhMobRoot, true);
                UpdateUhMob();
            }
            else if (uhMobRoot != null)
            {
                UhShow(uhMobRoot, false);
            }

            bool party = UhFresh(uhPartyStamp) && sim != null && inGame;
            UhShow(uhPartyRoot, party);

            if (party)
            {
                UpdateUhParty();
            }

            bool cast = UhFresh(uhCastStamp) && uhPlayer != null;
            UhShow(uhCastRoot, cast);

            if (cast)
            {
                UpdateUhCast();
            }

            bool revive = UhFresh(uhReviveStamp) && sim != null;
            UhShow(uhReviveRoot, revive);

            if (revive)
            {
                UpdateUhRevive();
            }

            bool mini = UhMinimapWanted;

            if (nmRoot != null)
            {
                UhShow(nmRoot, mini);
            }

            if (mini)
            {
                UpdateUhMinimap();
            }

            UpdateForestRetreat(hud);
            bool bakal = UpdateUhBakal();
            bool raidParts = UpdateUrHud();
            UhShow(uhRoot, hud || boss || party || cast || revive || mini || bakal || raidParts);
        }

        // Called by DrawSkillHud: composites the HUD layer (the world and the IMGUI under the HUD are drawn by now) and stamps the frame.
        // Returns true when the uGUI HUD replaces the IMGUI bottom HUD.
        bool UiSkillHud(PlayerState local)
        {
            if (!UiHudReady)
            {
                return false;
            }

            if (UhRepaint)
            {
                uhHudStamp = Time.frameCount;
                uhPlayer = local;
            }

            if (frameBarsPending)
            {
                DrawFrameBars(); // the 16:9 pillar bars go under the screen-anchored HUD, not over it
            }

            UiComposite(UiLayer.Hud);
            // The Nabel guard charges and the awakening buff are uGUI since follow-up 2 (UpdateUhBottomExtras); the Bakal Tab dodge ring
            //  since follow-up 5 (RaidDemoApp.UiBakal.cs UpdateUhBakalDodge).
            float progress = RaidSimulation.BuffCastProgress(local);

            if (progress >= 0 && UhRepaint)
            {
                uhCastStamp = Time.frameCount;
                uhCastProgress = progress;
                uhCastSkill = local.ActiveSkill;
            }

            return true;
        }
    }

    // Sample the modifier at mouse down. Only a completed left click toggles the pin.
    public sealed class CooldownPinGesture : MonoBehaviour, IPointerDownHandler
    {
        public bool AltAtPress { get; private set; }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
                AltAtPress = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        }
    }

    // Phase 4.9: a plain pointer click target (quickslot alt+click pin, item slot use). Original buttons use UiButton.
    public sealed class UiClickArea : MonoBehaviour, IPointerClickHandler
    {
        public Action<PointerEventData> Clicked;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && Clicked != null)
            {
                Clicked(e);
            }
        }
    }
}
