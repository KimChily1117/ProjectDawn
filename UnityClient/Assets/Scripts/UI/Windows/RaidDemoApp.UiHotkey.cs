using System;
using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-06 phase 4.9 follow-up 4 (task 1): the original key setting window ui/hotkey/hotkeywindow.xui + keyboard.xui in uGUI (Window layer),
    //  opened from the option window's 단축키 설정 (was: the IMGUI skill window in "슬롯 키 변경" mode). Docs "4.9 후속 4".
    //  - Place: POPUPWINDOW 642 x 480, HAlign CENTER / VAlign MIDDLE, inside the engine chrome (UiChrome); title = the option button 단축키 설정.
    //  - Keyboard: key caps 300..403 (keyoption #0..#6 by size) with their glyphs 100..203 (keyoption #35..#119 / #143) from the data. Caps are
    //    tinted with the category sets of the same pack: 캐릭터 #126.. (purple) = the 14 skill slot keys of this game, 던전조작 #21.. (orange) =
    //    arrows / X / C / Tab, 시스템 #7.. (yellow) = Esc / I / K / M / F5, 단축키대화 #14.. (green) = Enter (which key is which category here is
    //    this game's own key use, 판독). The selected function's key gets the focus box #28.. (LINEARDODGE) by cap size.
    //  - Function list (CNTree, engine-drawn rows): the 14 rows <25::hotkey_20..25, 115> 스킬 슬롯 단축키 1..7 (slots 7..13, keys A..J) and
    //    <25::hotkey_26..31, 116> 확장 스킬 슬롯 단축키 1..7 (slots 0..6, keys Q..U), two columns of 7 (판독 row layout), names in the 캐릭터
    //    colour 179,107,255. Tabs 전체보기 / 캐릭터 show them, 시스템 / 던전조작 / 단축키대화 are empty (no remappable function).
    //  - Click a row, then press a key or click a key cap: a key another slot uses swaps (the old binding rule, ValidSlotKey keeps the same
    //    allowed keys). Esc while a row waits = cancel the row; Esc otherwise = 취소.
    //  - 기본값 = SkillBook.SlotKeyCodes, 적용 = save, 취소 = drop unapplied changes and close, 닫기 = 적용 후 닫기 (<20::hotkey_12>; the
    //    original asks with <20::hotkey_10> first, no confirm window here). 게임패드 tab and 미지정 checkbox: no system, disabled.
    //  - 2026-12-11: + the row <25::hotkey_102> 장비 옵션 조작키 (the set equipment skills' key, RaidDemoApp.SetEffects.cs). Original category:
    //    clientonly/hotkeysystem_ver3.co [key] `I99` `dungeon` `left` -> tab 던전조작 (name in that tab's colour from the data, cap tint #21..)
    //    and 전체보기 (left column, after 스킬 슬롯 단축키 7 as in the table order). It is the last entry of uhkKeys (index SkillBook.SlotKeyCodes
    //    .Length), so a key taken from a skill slot swaps like the slots do. 전체보기 then has 8 rows in the left column: the CNTree is 156 px
    //    high, the rows use an 18 px pitch there (PROJECT RULE; the original tree scrolls, row metrics 판독). Research/bkey-ui-20261211/NOTES.md.
    public sealed partial class RaidDemoApp
    {
        bool hotkeyWindow;
        GameObject uhkRoot;
        RectTransform uhkWindow;
        XuiView uhkView;
        XuiLayout uhkL;
        KeyCode[] uhkKeys;
        int uhkSlot = -1, uhkListTab, uhkListTabShown = -1, uhkEscFrame = -1, uhkSig = -1;

        sealed class UhkCap
        {
            public KeyCode Key;
            public Image Face;
            public int Size;
            public RectTransform Box;
        }
        readonly List<UhkCap> uhkCaps = new List<UhkCap>();

        sealed class UhkRow
        {
            public int Slot, Col, Index;
            public Text Name, Key;
            public GameObject Box;
            public Color Tint;
        }

        static int UhkEquipSlot => SkillBook.SlotKeyCodes.Length; // [장비 옵션 조작키] = the entry after the 14 skill slot keys

        KeyCode[] UhkKeysWithEquipment(KeyCode[] slots, KeyCode equipment)
        {
            var keys = new KeyCode[UhkEquipSlot + 1];
            Array.Copy(slots, keys, Math.Min(slots.Length, UhkEquipSlot));
            keys[UhkEquipSlot] = equipment;
            return keys;
        }
        readonly List<UhkRow> uhkRows = new List<UhkRow>();
        readonly List<Text> uhkListTabs = new List<Text>();
        readonly List<Color> uhkListTabColor = new List<Color>();
        Image uhkFocus;
        const float UhkW = 642 + 12, UhkH = 480 + 32;
        const string UhkKo = "interface2/keyoption/keyoption.img#";
        static readonly Color UhkCharacter = new Color32(179, 107, 255, 255);
        // glyph control id (keyboard.xui 100..203; the cap is id + 200) -> key
        static readonly Dictionary<int, KeyCode> UhkGlyphKeys = BuildUhkGlyphKeys();

        static Dictionary<int, KeyCode> BuildUhkGlyphKeys()
        {
            var m = new Dictionary<int, KeyCode> { { 100, KeyCode.Escape },
            {
                113,
                KeyCode.BackQuote
            }, { 123, KeyCode.Alpha0 }, { 124, KeyCode.Minus }, { 125, KeyCode.Equals },
    { 126, KeyCode.Backspace }, { 127, KeyCode.Tab }, { 138, KeyCode.LeftBracket },
    {
        139,
        KeyCode.RightBracket
    }, { 140, KeyCode.Backslash }, { 141, KeyCode.CapsLock },
    {
        151,
        KeyCode.Semicolon
    }, { 152, KeyCode.Quote }, { 153, KeyCode.Return }, { 154, KeyCode.LeftShift }, { 162, KeyCode.Comma }, { 163, KeyCode.Period },
    { 164, KeyCode.Slash }, { 165, KeyCode.RightShift },
    {
        166,
        KeyCode.LeftControl
    }, { 168, KeyCode.LeftAlt }, { 169, KeyCode.Space }, { 171, KeyCode.RightAlt },
    {
        173,
        KeyCode.RightControl
    }, { 174, KeyCode.Print }, { 175, KeyCode.ScrollLock }, { 176, KeyCode.Pause }, { 177, KeyCode.Insert }, { 178, KeyCode.Home },
    { 179, KeyCode.PageUp }, { 180, KeyCode.Delete }, { 181, KeyCode.End }, { 182, KeyCode.PageDown }, { 183, KeyCode.UpArrow },
    {
        184,
        KeyCode.LeftArrow
    },
    { 185, KeyCode.DownArrow }, { 186, KeyCode.RightArrow }, { 188, KeyCode.KeypadDivide },
    {
        189,
        KeyCode.KeypadMultiply
    }, { 190, KeyCode.KeypadMinus },
    { 191, KeyCode.Keypad7 }, { 192, KeyCode.Keypad8 }, { 193, KeyCode.Keypad9 },
    {
        194,
        KeyCode.KeypadPlus
    }, { 195, KeyCode.Keypad4 }, { 196, KeyCode.Keypad5 },
    { 197, KeyCode.Keypad6 }, { 198, KeyCode.Keypad1 }, { 199, KeyCode.Keypad2 }, { 200, KeyCode.Keypad3 }, { 202, KeyCode.Keypad0 },
    {
        203,
        KeyCode.KeypadPeriod
    } };

            for (int i = 0; i < 12; i++)
            {
                m[101 + i] = KeyCode.F1 + i;
            }

            for (int i = 0; i < 9; i++)
            {
                m[114 + i] = KeyCode.Alpha1 + i;
            }

            string row1 = "QWERTYUIOP", row2 = "ASDFGHJKL", row3 = "ZXCVBNM";

            for (int i = 0; i < row1.Length; i++)
            {
                m[128 + i] = (KeyCode)Enum.Parse(typeof(KeyCode), row1[i].ToString());
            }

            for (int i = 0; i < row2.Length; i++)
            {
                m[142 + i] = (KeyCode)Enum.Parse(typeof(KeyCode), row2[i].ToString());
            }

            for (int i = 0; i < row3.Length; i++)
            {
                m[155 + i] = (KeyCode)Enum.Parse(typeof(KeyCode), row3[i].ToString());
            }

            return m;
        }
        static readonly KeyCode[] UhkDungeonKeys =
        {
            KeyCode.UpArrow,
            KeyCode.DownArrow,
            KeyCode.LeftArrow,
            KeyCode.RightArrow,
            KeyCode.X,
            KeyCode.C,
            KeyCode.Tab
        };
        static readonly KeyCode[] UhkSystemKeys = { KeyCode.Escape, KeyCode.I, KeyCode.K, KeyCode.M, KeyCode.F5 };

        void UpdateUiHotkey()
        {
            bool want = hotkeyWindow && !ClearCinematicActive;

            if (!want)
            {
                if (uhkRoot != null && uhkRoot.activeSelf)
                {
                    uhkRoot.SetActive(false);
                    uhkSlot = -1;
                }

                return;
            }

            if (uhkRoot == null && !BuildUiHotkey())
            {
                return;
            }

            if (!uhkRoot.activeSelf)
            {
                uhkRoot.SetActive(true);
                LoadSlotBindings();
                uhkKeys = UhkKeysWithEquipment(customSlotKeys, customEquipmentKey);
                uhkSlot = -1;
                uhkSig = -1;
                uhkListTabShown = -1;
                UiWindowAnim.Attach(uhkWindow.gameObject).Open();
                FlowRecord("HotkeyWindowOpened");
            }

            // a waiting row takes the next allowed key
            if (uhkSlot >= 0)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    uhkSlot = -1;
                    uhkEscFrame = Time.frameCount;
                    uhkSig = -1;
                }
                else
                {
                    foreach (var key in UhkGlyphKeys.Values)
                    {
                        if (Input.GetKeyDown(key))
                        {
                            UhkAssign(key);
                            break;
                        }
                    }
                }
            }

            if (uhkListTabShown != uhkListTab)
            {
                uhkListTabShown = uhkListTab;

                for (int k = 0; k < uhkListTabs.Count; k++)
                {
                    var c = uhkListTabColor[k];
                    uhkListTabs[k].color = k == uhkListTab ? c : new Color(c.r, c.g, c.b, .55f);
                }

                // 전체보기: every row; 캐릭터: the skill slot rows (this window's earlier reading); 던전조작: 장비 옵션 조작키 (I99 `dungeon`)
                float pitch = uhkListTab == 0 ? 18 : 21;

                foreach (var r in uhkRows)
                {
                    bool equip = r.Slot == UhkEquipSlot;
                    bool show = uhkListTab == 0 || uhkListTab == 2 && !equip || uhkListTab == 3 && equip;
                    r.Box.SetActive(show);

                    if (show)
                    {
                        int index = equip && uhkListTab != 0 ? 0 : r.Index;
                        UiFactory.TopLeft((RectTransform)r.Box.transform, 14 + r.Col * 308, 293 + index * pitch, 296, Math.Min(19, pitch));
                    }
                }
            }

            int sig = uhkSlot * 7919;

            for (int i = 0; i < uhkKeys.Length; i++)
            {
                sig = sig * 31 + (int)uhkKeys[i];
            }

            if (sig != uhkSig)
            {
                uhkSig = sig;
                UhkRefresh();
            }
        }

        void UhkAssign(KeyCode key)
        {
            if (uhkSlot < 0 || !ValidSlotKey(key))
            {
                return;
            }

            int previous = Array.IndexOf(uhkKeys, key);

            if (previous >= 0)
            {
                uhkKeys[previous] = uhkKeys[uhkSlot];
            }

            uhkKeys[uhkSlot] = key;
            FlowRecord("HotkeyAssigned slot=" + uhkSlot + " key=" + key);
            uhkSlot = -1;
        }

        void UhkApply()
        {
            LoadSlotBindings();

            for (int i = 0; i < uhkKeys.Length && i < customSlotKeys.Length; i++)
            {
                customSlotKeys[i] = uhkKeys[i];
            }

            if (uhkKeys.Length > UhkEquipSlot)
            {
                customEquipmentKey = uhkKeys[UhkEquipSlot];
                AccountPrefs.SetString(EquipmentKeyPref, customEquipmentKey.ToString());
            }

            AccountPrefs.SetString(JobSlotPref + "/keys", string.Join(",", customSlotKeys));
            AccountPrefs.Save();
            FlowRecord("HotkeyApplied " + string.Join(",", customSlotKeys) + " equip=" + customEquipmentKey);
        }

        void UhkClose(bool apply)
        {
            if (apply && uhkKeys != null)
            {
                UhkApply();
            }

            hotkeyWindow = false;
            uhkSlot = -1;
        }

        // Esc (RaidDemoApp.Options.cs): a waiting row is cancelled by UpdateUiHotkey, otherwise the window closes as 취소
        bool HotkeyEscape()
        {
            if (!hotkeyWindow)
            {
                return false;
            }

            if (uhkSlot < 0 && uhkEscFrame != Time.frameCount)
            {
                UhkClose(false);
            }

            return true;
        }

        bool BuildUiHotkey()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (uskAtlas == null)
            {
                uskAtlas = UiAtlas.Load("UiSkill/uiskill");
            }

            if (uskAtlas == null)
            {
                return false;
            }

            uhkL = uskAtlas.Layout("ui/hotkey/hotkeywindow.xui");

            if (uhkL == null)
            {
                return false;
            }

            ui.EnsureEventSystem();
            var f = new UiFactory(ui, uskAtlas);
            uhkRoot = new GameObject("Hotkey (hotkeywindow.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)uhkRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            uhkWindow = f.Node(rootRect, "HotKeyWindow", Mathf.Round((PcUiW - UhkW) * .5f), Mathf.Round((PcUiH - UhkH) * .5f), UhkW, UhkH);
            UiKeepCentred(uhkWindow); // 2026-12-12 UI 크기: stays centred when the canvas is larger than 1067 x 600 (RaidDemoApp.UiRate.cs)
            var block = uhkWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            UiChrome(f, uhkWindow, UhkW, UhkH, "단축키 설정", () => UhkClose(false));
            var body = f.Node(uhkWindow, "body", 6, 26, 642, 480);
            var L = uhkL;
            var nodes = L.Nodes;
            var skip = new HashSet<string> { "404", "405", "406", "407", "408", "409", "410", "411", "500", "lock", "gamepad_root" };
            uhkView = XuiBuilder.Build(f, L, body, -1, skip);
            var v = uhkView;
            // tabs 키보드 / 게임패드 (Line tabs: captions only) and the function list tabs (colours from the data)
            uhkListTabs.Clear();
            uhkListTabColor.Clear();

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].cls != "CNTab" || v.Rects[nodes[i].parent] == null)
                {
                    continue;
                }

                var name = L.Attr(i, "ButtonName");

                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                var bp = XuiBuilder.Vec(L.Attr(i, "ButtonPos"));
                var bs = XuiBuilder.Vec(L.Attr(i, "ButtonSize"));
                bool top = nodes[nodes[i].parent].id == "tab";

                if (top && nodes[i].id == "gamepad" && bp == Vector2.zero)
                {
                    bp = new Vector2(60, 0); // the engine lays the line tabs in a row
                }

                var color = L.AttrColor(i, "UpColor", top ? (Color)UskTabOn : Color.white);
                var t = f.Text(v.Rects[nodes[i].parent], "tab " + name, bp.x, bp.y, bs.x, bs.y, 11, color, true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = name;

                if (top)
                {
                    if (nodes[i].id == "gamepad")
                    {
                        t.color = new Color(UskTabOff.r, UskTabOff.g, UskTabOff.b, .5f);
                    }

                    continue;
                }

                int k = uhkListTabs.Count;
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Clicked = (a, btn, n) =>
                {
                    if (btn == 0)
                    {
                        uhkListTab = k;
                    }
                };
                uhkListTabs.Add(t);
                uhkListTabColor.Add(color);
            }

            // key caps + glyphs
            uhkCaps.Clear();

            foreach (var pair in UhkGlyphKeys)
            {
                int cap = L.Find((pair.Key + 200).ToString());

                if (cap < 0 || v.Rects[cap] == null || v.Images[cap] == null)
                {
                    continue;
                }

                var piece = L.Img(cap, "imageIndex");
                int frame;

                if (piece == null || !int.TryParse(piece.Substring(piece.LastIndexOf('#') + 1), out frame) || frame < 0 || frame > 6)
                {
                    continue;
                }

                var c = new UhkCap { Key = pair.Value, Face = v.Images[cap], Size = frame, Box = v.Rects[cap] };
                var hit = c.Box.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.material = ui.GraphicMaterial;
                var s = c.Box.gameObject.AddComponent<UiSlot>();
                var key = pair.Value;
                s.Clicked = (a, btn, n) =>
                {
                    if (btn != 0)
                    {
                        return;
                    }

                    if (uhkSlot >= 0)
                    {
                        UhkAssign(key);
                    }
                    else
                    {
                        int at = Array.IndexOf(
                        uhkKeys,
                        key);

                        if (at >= 0)
                        {
                            uhkSlot = at;
                        }
                    }
                };
                uhkCaps.Add(c);
            }

            uhkFocus = f.Frame(body, "focus", UhkKo + 28, 0, 0, 1, 1, true);
            uhkFocus.gameObject.SetActive(false);
            // function list rows (CNTree 2 at 4,289, 620 x 156)
            uhkRows.Clear();
            string[] skillRows =
            {
                "스킬 슬롯 단축키 1",
                "스킬 슬롯 단축키 2",
                "스킬 슬롯 단축키 3",
                "스킬 슬롯 단축키 4",
                "스킬 슬롯 단축키 5",
                "스킬 슬롯 단축키 6",
                "스킬 슬롯 단축키 7"
            };
            string[] exRows =
            {
                "확장 스킬 슬롯 단축키 1",
                "확장 스킬 슬롯 단축키 2",
                "확장 스킬 슬롯 단축키 3",
                "확장 스킬 슬롯 단축키 4",
                "확장 스킬 슬롯 단축키 5",
                "확장 스킬 슬롯 단축키 6",
                "확장 스킬 슬롯 단축키 7"
            };

            for (int col = 0; col < 2; col++)
            {
                for (int r = 0; r < 7; r++)
                {
                    int slot = col == 0 ? 7 + r : r;
                    var box = f.Node(body, "row " + slot, 14 + col * 308, 293 + r * 21, 296, 19);
                    var hit = box.gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                    hit.material = ui.GraphicMaterial;
                    var row = new UhkRow { Slot = slot, Col = col, Index = r, Box = box.gameObject, Tint = UhkCharacter };
                    row.Name = f.Text(box, "name", 4, 0, 220, 19, 11, UhkCharacter, true, 0);
                    row.Name.alignment = TextAnchor.MiddleLeft;
                    row.Name.text = col == 0 ? skillRows[r] : exRows[r];
                    row.Key = f.Text(box, "key", 226, 0, 66, 19, 11, Color.white, true, 2);
                    row.Key.alignment = TextAnchor.MiddleRight;
                    var s = box.gameObject.AddComponent<UiSlot>();
                    s.Clicked = (a, btn, n) =>
                    {
                        if (btn == 0)
                        {
                            uhkSlot = uhkSlot == slot ? -1 : slot;
                        }
                    };
                    uhkRows.Add(row);
                }
            }

            { // 2026-12-11 <25::hotkey_102> 장비 옵션 조작키 (I99 `dungeon` `left`), name in the 던전조작 tab colour (COLOR_ORANGE_VERMILION)
                int slot = UhkEquipSlot;
                var tint = uhkListTabColor.Count > 3 ? uhkListTabColor[3] : Color.white;
                var box = f.Node(body, "row equip", 14, 293 + 7 * 18, 296, 18);
                var hit = box.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.material = ui.GraphicMaterial;
                var row = new UhkRow { Slot = slot, Col = 0, Index = 7, Box = box.gameObject, Tint = tint };
                row.Name = f.Text(box, "name", 4, 0, 220, 19, 11, tint, true, 0);
                row.Name.alignment = TextAnchor.MiddleLeft;
                row.Name.text = "장비 옵션 조작키";
                row.Key = f.Text(box, "key", 226, 0, 66, 19, 11, Color.white, true, 2);
                row.Key.alignment = TextAnchor.MiddleRight;
                var s = box.gameObject.AddComponent<UiSlot>();
                s.Clicked = (a, btn, n) =>
                {
                    if (btn == 0)
                    {
                        uhkSlot = uhkSlot == slot ? -1 : slot;
                    }
                };
                uhkRows.Add(row);
            }

            // buttons
            var reset = v.Button("6");

            if (reset != null)
            {
                reset.Clicked = () =>
                {
                    uhkKeys = UhkKeysWithEquipment(SkillBook.SlotKeyCodes, DefaultEquipmentKey);
                    uhkSlot = -1;
                };
            }

            var apply = v.Button("7");

            if (apply != null)
            {
                apply.Clicked = UhkApply;
            }

            var cancel = v.Button("8");

            if (cancel != null)
            {
                cancel.Clicked = () => UhkClose(false);
            }

            var close = v.Button("9");

            if (close != null)
            {
                close.Clicked = () => UhkClose(true);
            }

            int box10 = L.Find("10");

            if (box10 >= 0 && v.Rects[box10] != null)
            { // 미지정: the checkbox art of the window family (windowcommon #49..#52), no system
                var b = XuiBuilder.ButtonOn(
                    f,
                    v.Rects[box10],
                    UskWc + 49,
                    UskWc + 50,
                    UskWc + 51,
                    UskWc + 52,
                    Vector2.zero,
                    null,
                    null,
                    Vector2.zero,
                    false);
                b.Face.rectTransform.sizeDelta = new Vector2(16, 15);
                b.Interactable = false;
            }

            ui.Adopt(uhkRoot, UiLayer.Window);
            uhkRoot.SetActive(false); // UpdateUiHotkey opens it (loads the keys, plays the open tween)
            FlowRecord("UiHotkeyBuilt caps=" + uhkCaps.Count + " rows=" + uhkRows.Count);
            return true;
        }

        int UhkCategory(KeyCode key)
        {
            int bound = Array.IndexOf(uhkKeys, key);

            if (bound == UhkEquipSlot)
            {
                return 21;    // 장비 옵션 조작키: 던전조작 (I99 `dungeon`)
            }

            if (bound >= 0)
            {
                return 126;          // 캐릭터
            }

            if (Array.IndexOf(UhkDungeonKeys, key) >= 0)
            {
                return 21;    // 던전조작
            }

            if (Array.IndexOf(UhkSystemKeys, key) >= 0)
            {
                return 7;      // 시스템
            }

            if (key == KeyCode.Return)
            {
                return 14;                       // 단축키대화
            }

            return 0;
        }

        void UhkRefresh()
        {
            foreach (var c in uhkCaps)
            {
                var sprite = uskAtlas.Sprite(UhkKo + (UhkCategory(c.Key) + c.Size));

                if (sprite != null && c.Face.sprite != sprite)
                {
                    c.Face.sprite = sprite;
                }
            }

            foreach (var r in uhkRows)
            {
                bool sel = r.Slot == uhkSlot;
                r.Name.color = sel ? (Color)UskTabOn : r.Tint;
                r.Key.text = UhkKeyLabel(uhkKeys[r.Slot]);
            }

            UhkCap focus = null;

            if (uhkSlot >= 0)
            {
                foreach (var c in uhkCaps)
                {
                    if (c.Key == uhkKeys[uhkSlot])
                    {
                        focus = c;
                        break;
                    }
                }
            }

            uhkFocus.gameObject.SetActive(focus != null);

            if (focus != null)
            {
                var piece = UhkKo + (28 + focus.Size);
                var p = uskAtlas.Piece(piece);
                uhkFocus.sprite = uskAtlas.Sprite(piece);
                var at = uhkView.Layout.PosIn(uhkView.Layout.Find(focus.Box.name), -1);
                uhkFocus.rectTransform.anchoredPosition = new Vector2(
                    at.x + (p != null ? p.ox : 0) - 6,
                    -(at.y + (p != null ? p.oy : 0) - 6)); // the box is 12 px larger than the cap (판독 centring)
                uhkFocus.rectTransform.sizeDelta = p != null ? new Vector2(p.w, p.h) : Vector2.zero;
                uhkFocus.transform.SetAsLastSibling();
            }
        }

        string UhkKeyLabel(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9)
            {
                return ((int)key - (int)KeyCode.Alpha0).ToString();
            }

            switch (key)
            {
                case KeyCode.LeftShift:
                    return "LShift";
                case KeyCode.RightShift:
                    return "RShift";
                case KeyCode.LeftControl:
                    return "LCtrl";
                case KeyCode.RightControl:
                    return "RCtrl";
                case KeyCode.LeftAlt:
                    return "Alt";
                case KeyCode.CapsLock:
                    return "Caps";
                default:
                    return key.ToString();
            }
        }
    }
}
