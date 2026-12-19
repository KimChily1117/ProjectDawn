using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    //  init / draw code uses (Research/vault-mailbox-20261206/exe/storage-window-layout.md, "root" = the window root control):
    //  - title bar Safe_Title.img at root (-9,-16), frame by grade (idx 0/1 -> 0, k >= 1 -> 2(k-1); the even frame = active window)
    //    0x56..0x59) is not resolved: captions only (as the inventory's Line tabs). Tab x pitch 62 = estimate.
    //  - cells 28 x 28 at root (11+30c, 36+30r), 8 columns; rows shown = unlocked rows + 1 (the panel sits below), at most 12 (slot 95 cap);
    //    mouse wheel scrolls. The cell picture (Inventory.img #49, as the inventory bag) is the item-slot renderer's: not proven for this window.
    //  - bottom panel origin X = 9, Y = 69 + 30r (r = last shown row): coin windowcommon #370 (X+10, Y+7), gold (X+39, Y+8), buttons A / B
    //    NinePatch_Resource #0..#3 at (X+143, Y+1) / next to it, info box Safe #29 (X-1, Y+31), gauge Safe #2 + fill #1 (or #3 = no limit)
    //    at (X+39, Y+43). Button / label texts (msg 0x5580 / 0x5581 / 0x5265) are in the encrypted dstr.dat: 입금 / 출금 here are borrowed
    //    from table 20 (dnf_on_wallet_00 / 01), 미확인.
    //  - "move between vaults" control ui/cargo/movecargoradiocontrol.xui (금고이동 + 내금고Ⅰ / 내금고Ⅱ / 계정금고 radios). The exe puts it in a
    //    UIContainer at (0,10); where that container sits in the window is not traced: shown under the info box here (estimate).
    //  - account vault create / upgrade: ui/cargo/accountcargocontrol.xui buttons (Safe #12..#15 create, #20..#23 gold upgrade) at the first
    //    locked row (the exe's extend button place). Captions are own text (미확인).
    //  Window frame = the POPUPWINDOW chrome (windowcommon #0..#8, close #42 / #43) around the root; window size = estimate (271 wide).
    //  Interaction: right click / double click a vault item = withdraw (or move, while 금고이동 is on); right click an inventory item = deposit.
    public sealed partial class RaidDemoApp
    {
        bool vaultOpen;
        int vaultKind = 1, vaultRow, vaultPending;
        float vaultPendingAt;
        S_Storage vaultReply;
        int vaultShownSig = int.MinValue;
        int vmGoldPrompt;
        string vmGoldText = ""; // 3 = deposit, 4 = withdraw (C_Storage actions)
        bool vaultMoveMode;
        int vaultMoveTo = 2;

        GameObject uiVaultRoot;
        RectTransform uiVaultWindow, uiVaultPanel, uiVaultGrid;
        Image uiVaultTitle;
        Text uiVaultTitleText, uiVaultGoldText, uiVaultCount, uiVaultClosed;
        readonly Image[] uiVaultCell = new Image[96];
        readonly RawImage[] uiVaultIcon = new RawImage[96];
        readonly Text[] uiVaultNum = new Text[96];
        readonly List<Text> uiVaultTabs = new List<Text>();
        Image uiVaultGauge, uiVaultGaugeInf, uiVaultCoin;
        UiButton uiVaultIn, uiVaultOut, uiVaultExtend;
        Text uiVaultExtendText;
        RectTransform uiVaultMove;
        XuiView uiVaultMoveView;
        GameObject uiVaultMoveGlow;
        readonly UiButton[] uiVaultMoveRadio = new UiButton[3];
        UiButton uiVaultMoveButton;
        GameObject uiGoldRoot;
        InputField uiGoldInput;
        Text uiGoldTitle;
        long vmTipKey, vmTipShown = -1;
        RectTransform vmTip;
        Image vmTipBoard;
        RawImage vmTipIcon;
        Text vmTipTitle, vmTipSub, vmTipBody;

        const float UiVaultX = 196, UiVaultY = 49, UiVaultW = 272, RootX = 10, RootY = 22;
        static readonly string[] VaultTabNames = { "내금고 Ⅰ", "내금고 Ⅱ", "계정금고" }; // table 20 cargo_stroage_2nd_02 / 03 / 04
        static readonly Color VaultTabOn = new Color32(214, 197, 146, 255), VaultTabOff = new Color32(143, 124, 83, 255);
        static readonly Color VaultTitleActive = new Color32(0x95, 0xd3, 0xeb, 255); // exe: 0xff95d3eb while the window is active
        const string Safe = "interface/newstyle/windows/safe/safe.img#", SafeTitle = "interface/newstyle/windows/safe/safe_title/safe_title.img#";
        const string NineRes = "interface/ninepatch_resource/ninepatch_resource.img#";

        StorageTab VaultTab(int kind)
        {
            if (vaultReply == null)
            {
                return null;
            }

            foreach (var t in vaultReply.Tabs)
            {
                if (t.Kind == kind)
                {
                    return t;
                }
            }

            return null;
        }

        void OpenVault()
        {
            if (!VmAllowed)
            {
                return;
            }

            vaultOpen = true;
            vaultRow = 0;
            inventoryWindow = true; // the original opens the inventory next to the vault
            VmSendStorage(new C_Storage { Action = 0, Kind = vaultKind });
        }

        void VaultSelectTab(int kind)
        {
            if (kind < 1 || kind > 3)
            {
                return;
            }

            if (vmGoldPrompt != 0) return;
            vaultKind = kind;
            vaultRow = 0;
            vaultShownSig = int.MinValue;
        }

        UiSlot vaultDragSource;
        RawImage vaultGhost;
        ItemInfo vaultDragBag;
        StorageSlot vaultDragStored;
        int vaultDragKind;
        C_Storage vmQuantityRequest;
        int vmQuantityLimit, vmQuantityTemplate;
        bool vmPromptFocus;

        void VaultBeginDrag(UiSlot source, ItemInfo bag, StorageSlot stored, Texture texture)
        {
            if (!vaultOpen || !VmAllowed || VaultBusy || vmGoldPrompt != 0 || vaultGhost == null ||
                (bag == null && stored == null) || mailOpen || composeOpen) return;
            vaultDragSource = source;
            vaultDragBag = bag;
            vaultDragStored = stored;
            vaultDragKind = vaultKind;
            vmTipKey = uiInvTipKey = 0;
            vaultGhost.texture = texture;
            vaultGhost.color = texture != null ? new Color(1, 1, 1, .85f) : new Color(.95f, .78f, .45f, .55f);
            vaultGhost.gameObject.SetActive(true);
            VaultDragTick();
        }

        void VaultDragTick()
        {
            if (vaultDragSource == null) return;
            if (vaultDragKind != vaultKind || VaultBusy || !vaultDragSource.isActiveAndEnabled)
            {
                VaultEndDrag();
                return;
            }
            vmTipKey = uiInvTipKey = 0;
            var rt = vaultGhost.rectTransform;
            rt.SetAsLastSibling();
            var root = (RectTransform)uiVaultRoot.transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Input.mousePosition,
                UiLayers.LayerCamera(UiLayer.Window), out var pos))
                rt.anchoredPosition = new Vector2(pos.x - root.rect.xMin - 14, pos.y - root.rect.yMax + 14);
        }

        void VaultEndDrag()
        {
            vaultDragSource = null;
            vaultDragBag = null;
            vaultDragStored = null;
            if (vaultGhost != null) vaultGhost.gameObject.SetActive(false);
        }

        // A drop on a tab auto-places. A drop on a vault cell addresses the actual scrolled slot.
        void VaultDrop(UiSlot source, int kind, int target = -1)
        {
            if (source != vaultDragSource || vaultDragKind != vaultKind) return;
            var bag = vaultDragBag;
            var stored = vaultDragStored;
            VaultEndDrag();
            if (!vaultOpen || VaultBusy || vmGoldPrompt != 0) return;
            if (kind != 0 && VaultTab(kind)?.Opened != true) { VmShowResult("NotOpened"); return; }
            if (bag != null)
            {
                if (kind != 0) VaultDeposit(bag, kind, target);
                return;
            }
            if (stored == null || (kind == vaultKind && (target < 0 || stored.Slot == target))) return;
            VaultTake(stored, kind, target);
        }

        void VaultDeposit(ItemInfo item, int kind = 0, int target = -1)
        {
            if (item == null) return;
            var q = new C_Storage { Action = target < 0 ? 1 : 7, Kind = kind == 0 ? vaultKind : kind,
                ItemDbId = item.ItemDbId, Slot = Mathf.Max(0, target) };
            VaultTransfer(q, item.TemplateId, item.Count);
        }

        void VaultWithdraw(int slot)
        {
            var it = VaultItemAt(slot - vaultRow * 8);
            if (it != null) VaultTake(it, vaultMoveMode ? vaultMoveTo : 0);
        }

        void VaultTake(StorageSlot item, int destination, int target = -1)
        {
            if (destination == vaultKind && target < 0) return;
            var q = new C_Storage { Action = destination == 0 ? 2 : destination == vaultKind ? 8 : 5,
                Kind = vaultKind, Slot = item.Slot, ItemDbId = item.TemplateId,
                ToKind = destination == vaultKind ? target : destination };
            VaultTransfer(q, item.TemplateId, item.Count);
        }

        static bool VaultMaterial(int template)
        {
            int pocket = RaidGoldShop.Pocket(template);
            return pocket == MaterialsPocket || pocket == 3 || pocket == CubePocket;
        }

        bool VaultSourceValid(C_Storage q, int template, int amount)
        {
            if (q.Action == 1 || q.Action == 7)
            {
                foreach (var item in flowItems)
                    if (item.ItemDbId == q.ItemDbId && item.TemplateId == template && !item.Equipped)
                        return item.Count >= amount;
                return false;
            }
            var stored = VaultItemAt(q.Slot - vaultRow * 8);
            return q.Kind == vaultKind && stored != null && stored.TemplateId == template && stored.Count >= amount;
        }

        void VaultTransfer(C_Storage q, int template, int count)
        {
            if (!vaultOpen || !VmAllowed || VaultBusy || vmGoldPrompt != 0) return;
            if (!VaultSourceValid(q, template, 1)) { VmShowResult("ItemMissing"); return; }
            if (count <= 1 || !VaultMaterial(template))
            {
                // Zero moves the entire equipment row, whose raw count includes reinforcement.
                q.Count = VaultMaterial(template) ? 1 : 0;
                VmSendStorage(q);
                return;
            }
            vmQuantityRequest = q;
            vmQuantityTemplate = template;
            vmQuantityLimit = count;
            vmGoldPrompt = q.Action;
            vmGoldText = count.ToString();
            vmPromptFocus = true;
            vmTipKey = uiInvTipKey = 0;
        }

        void OnStorageReply(S_Storage s)
        {
            if (s.RequestId == vaultPending)
            {
                vaultPending = 0;
            }

            if (s.Tabs.Count > 0)
            {
                vaultReply = s;
            }

            vmGold = s.InventoryGold;
            vmGoldLimit = s.InventoryGoldLimit;
            vaultShownSig = int.MinValue;
            VmShowResult(s.Result);
            FlowRecord("VaultReply action=" + s.Action + " result=" + s.Result + " gold=" + s.InventoryGold);
        }

        void HideUiVault()
        {
            if (vaultDragSource != null) VaultEndDrag();
            if (vmGoldPrompt != 0) VmCancelPrompt();
            if (uiVaultRoot != null && uiVaultRoot.activeSelf)
            {
                uiVaultRoot.SetActive(false);
            }

            if (uiGoldRoot != null && uiGoldRoot.activeSelf)
            {
                uiGoldRoot.SetActive(false);
            }
        }

        void UpdateUiVault()
        {
            if (!vaultOpen)
            {
                HideUiVault();
                return;
            }

            if (uiVaultRoot == null && !BuildUiVault())
            {
                return;
            }

            if (!uiVaultRoot.activeSelf)
            {
                uiVaultRoot.SetActive(true);
                UiWindowAnim.Attach(uiVaultWindow.gameObject).Open();
            }

            RefreshUiVault();
            VaultDragTick();
            UpdateGoldPrompt();
        }

        bool BuildUiVault()
        {
            if (!VmEnsureAtlas())
            {
                return false;
            }

            var ui = UiLayers;
            var f = vmF;
            uiVaultRoot = new GameObject("Vault (StorageWindow)", typeof(RectTransform));
            var rootRect = (RectTransform)uiVaultRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(rootRect);
            uiVaultWindow = f.Node(rootRect, "StorageWindow", UiVaultX, UiVaultY, UiVaultW, 200);
            var block = uiVaultWindow.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            VmFrame(uiVaultWindow, UiVaultW, 200, "frame");
            var root = f.Node(uiVaultWindow, "root", RootX, RootY, UiVaultW - RootX, 180);
            uiVaultTitle = f.Frame(root, "Safe_Title", SafeTitle + 0, -9, -16);
            uiVaultTitleText = f.Text(root, "title", -RootX, -16 + 8, UiVaultW, 14, 12, VaultTitleActive, true, 1);
            var close = f.Button(
                uiVaultWindow,
                "close_button",
                UiVaultW - 22,
                8,
                12,
                11,
                VmW + 42,
                VmW + 43,
                VmW + 43,
                VmW + 42,
                Vector2.zero);
            close.Clicked = () =>
            {
                vaultOpen = false;
                VmCancelPrompt();
            };
            uiVaultTabs.Clear();

            for (int k = 0; k < 3; k++)
            {
                var t = f.Text(root, "tab " + VaultTabNames[k], 8 + 62 * k, 6, 62, 21, 11, VaultTabOff, true, 1);
                t.alignment = TextAnchor.MiddleCenter;
                t.text = VaultTabNames[k];
                t.raycastTarget = true;
                var s = t.gameObject.AddComponent<UiSlot>();
                s.Index = k + 1;
                s.Dropped = (kind, source) => VaultDrop(source, kind);
                s.Clicked = (i, btn, n) =>
                {
                    if (btn == 0)
                    {
                        VaultSelectTab(i);
                    }
                };
                uiVaultTabs.Add(t);
            }

            uiVaultGrid = f.Node(root, "cells", 0, 0, 260, 400);

            for (int c = 0; c < 96; c++)
            {
                float x = 11 + c % 8 * 30, y = 36 + c / 8 * 30;
                uiVaultCell[c] = f.Frame(uiVaultGrid, "cell", "interface/newstyle/windows/inventory/inventory.img#49", x - 1, y - 1);
                var icon = VmRaw(uiVaultGrid, "item", x, y, 28, 28);
                uiVaultIcon[c] = icon;
                var n = f.Text(icon.rectTransform, "count", 0, 16, 27, 12, 10, Color.white, true, 2);
                uiVaultNum[c] = n;
                var s = icon.gameObject.AddComponent<UiSlot>();
                s.Index = c;
                s.Hovered = (k, on) => vmTipKey = on && vaultDragSource == null && vmGoldPrompt == 0 ? VaultTipKey(k) : 0;
                s.DragStarted = k => VaultBeginDrag(s, null, VaultItemAt(k), icon.texture);
                s.DragEnded = k => VaultEndDrag();
                s.Dropped = (k, source) => VaultDrop(source, vaultKind, vaultRow * 8 + k);
                s.Clicked = (k, btn, cnt) =>
                {
                    var it = VaultItemAt(k);

                    if (it != null
                    && (btn == 1 || cnt == 2))
                    {
                        VaultWithdraw(it.Slot);
                    }
                };
                s.Scrolled = (k, d) => VaultScroll(d < 0 ? 1 : -1);
            }

            uiVaultClosed = f.Text(root, "closed", 0, 60, 260, 40, 11, VaultTabOn, true, 1);
            uiVaultClosed.horizontalOverflow = HorizontalWrapMode.Wrap;
            // account vault create / upgrade (accountcargocontrol.xui buttons 3 / 6, 116 x 45)
            uiVaultExtend = f.Button(root, "extend", 11, 36, 116, 45, Safe + 20, Safe + 21, Safe + 22, Safe + 23, Vector2.zero);
            uiVaultExtendText = f.Text(uiVaultExtend.transform, "caption", 36, 0, 160, 45, 11, Color.white, true, 0);
            uiVaultExtendText.alignment = TextAnchor.MiddleLeft;
            uiVaultExtend.Clicked = () =>
            {
                if (!VaultBusy)
                {
                    VmSendStorage(new C_Storage { Action = 6, Kind = 3 });
                }
            };
            // bottom panel (origin moves with the shown rows)
            uiVaultPanel = f.Node(root, "bottom", 9, 99, 255, 140);
            uiVaultCoin = f.Frame(uiVaultPanel, "gold_icon", VmW + 370, 10, 7);
            uiVaultGoldText = f.Text(uiVaultPanel, "gold", 39, 8, 100, 12, 11, Color.white, false, 0);
            uiVaultIn = VmNineButton(uiVaultPanel, "button_A", 143, 1, 54, 24, "입금"); // width = natural 56 x 0.97
            uiVaultOut = VmNineButton(uiVaultPanel, "button_B", 197, 1, 54, 24, "출금");
            uiVaultIn.Clicked = () => VmOpenGoldPrompt(3);
            uiVaultOut.Clicked = () => VmOpenGoldPrompt(4);
            f.Frame(uiVaultPanel, "info_box", Safe + 29, -1, 31);
            f.Frame(uiVaultPanel, "gauge_base", Safe + 2, 39, 43);
            uiVaultGauge = f.Frame(uiVaultPanel, "gauge", Safe + 1, 39, 43);
            uiVaultGauge.type = Image.Type.Filled;
            uiVaultGauge.fillMethod = Image.FillMethod.Horizontal;
            uiVaultGaugeInf = f.Frame(uiVaultPanel, "gauge_unlimited", Safe + 3, 39, 43);
            uiVaultCount = f.Text(uiVaultPanel, "slots", 170, 41, 80, 12, 11, VaultTabOn, false, 2);
            // move between vaults
            uiVaultMove = f.Node(uiVaultPanel, "move (movecargoradiocontrol.xui)", 0, 92, 250, 27);
            var layout = vmAtlas.Layout("ui/cargo/movecargoradiocontrol.xui");

            if (layout != null)
            {
                uiVaultMoveView = XuiBuilder.Build(f, layout, uiVaultMove, -1, new HashSet<string> { "btn_over_move_between_cargo" });
                uiVaultMoveButton = uiVaultMoveView.Button("btn_move_between_cargo");

                if (uiVaultMoveButton != null)
                {
                    uiVaultMoveButton.Clicked = () =>
                    {
                        vaultMoveMode = !vaultMoveMode;
                        vaultShownSig = int.MinValue;
                    };
                }

                int back = layout.Find("img_back");

                for (int i = 0; i < layout.Nodes.Length && back >= 0; i++)
                {
                    if (layout.Nodes[i].parent == back && layout.Nodes[i].cls == "CNUIControlImage" && uiVaultMoveView.Rects[i] != null)
                    {
                        uiVaultMoveGlow = uiVaultMoveView.Rects[i].gameObject;
                    }
                }

                int radio = layout.Find("radio_move_cargo");

                for (int i = 0, k = 0; i < layout.Nodes.Length && radio >= 0; i++)
                {
                    if (layout.Nodes[i].parent != radio || layout.Nodes[i].cls != "CNCheckBox")
                    {
                        continue;
                    }

                    int kind = k + 1;
                    var r = uiVaultMoveView.Rects[i];
                    var b = uiVaultMoveView.Buttons[i];

                    if (b != null && k < 3)
                    {
                        uiVaultMoveRadio[k] = b;
                        b.Clicked = () =>
                        {
                            vaultMoveTo = kind;
                            vaultShownSig = int.MinValue;
                        };
                    }

                    // CaptionType Right: XuiBuilder does not draw check box captions
                    var cap = f.Text(r, "caption", 18, 1, 50, 13, 11, VaultTabOn, false, 0);
                    cap.text = layout.Attr(i, "ButtonName", "");
                    k++;
                }
            }

            BuildVmTooltip();
            vaultGhost = VmRaw(uiVaultRoot.transform, "dragged item", 0, 0, 28, 28);
            vaultGhost.raycastTarget = false;
            vaultGhost.gameObject.SetActive(false);
            BuildGoldPrompt(ui);
            ui.Adopt(uiVaultRoot, UiLayer.Window);
            vaultShownSig = int.MinValue;
            FlowRecord("UiVaultBuilt");
            return true;
        }

        // the engine-drawn POPUPWINDOW frame (windowcommon #0..#8), as UiChrome without the title bar; anchored, so the window can change height
        void VmFrame(RectTransform window, float w, float h, string name)
        {
            var f = vmF;
            const float c = 10;
            var host = f.Node(window, name, 0, 0, w, h);
            host.SetAsFirstSibling();
            host.anchorMin = Vector2.zero;
            host.anchorMax = Vector2.one;
            host.offsetMin = host.offsetMax = Vector2.zero;

            void Piece(int i, float ax0, float ay0, float ax1, float ay1, float l, float b, float r, float t)
            {
                var img = f.Stretch(host, "frame_" + i, VmW + i, 0, 0, c, c);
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

        UiButton VmNineButton(Transform parent, string name, float x, float y, float w, float h, string caption)
        {
            var b = vmF.Button(parent, name, x, y, w, h, NineRes + 0, NineRes + 1, NineRes + 2, NineRes + 3, new Vector2(0, 1));
            b.SlicedTo(
                vmAtlas,
                w,
                h,
                NineRes + 0,
                NineRes + 1,
                NineRes + 2,
                NineRes + 3,
                new Vector4(6, 4, 6, 4)); // NinePatchArea X (6,50) / Y (4,20) of the 56 x 24 frame
            var t = vmF.Text(b.transform, "name", 0, 0, w, h, 11, Color.white, false, 1);
            t.alignment = TextAnchor.MiddleCenter;
            t.text = caption;
            b.Label = t;
            b.LabelUp = b.LabelOver = b.LabelDown = new Color32(221, 197, 147, 255);
            b.LabelDisable = new Color(.5f, .5f, .5f);
            b.Refresh();
            return b;
        }

        UiButton VmCommonButton(Transform parent, string name, float x, float y, string caption)
        {
            var b = vmF.Button(parent, name, x, y, 56, 24, VmW + 12, VmW + 13, VmW + 14, VmW + 15, new Vector2(0, 1));
            var t = vmF.Text(b.transform, "name", 0, 0, 56, 24, 11, Color.white, false, 1);
            t.alignment = TextAnchor.MiddleCenter;
            t.text = caption;
            b.Label = t;
            b.LabelUp = b.LabelOver = b.LabelDown = Color.white;
            b.LabelDisable = new Color(.5f, .5f, .5f);
            b.Refresh();
            return b;
        }

        RawImage VmRaw(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = vmF.Node(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.material = UiLayers.GraphicMaterial;
            img.enabled = true;
            img.color = Color.clear;
            img.raycastTarget = true;
            return img;
        }

        StorageSlot VaultItemAt(int cell)
        {
            var tab = VaultTab(vaultKind);

            if (tab == null)
            {
                return null;
            }

            int slot = vaultRow * 8 + cell;

            foreach (var it in tab.Items)
            {
                if (it.Slot == slot)
                {
                    return it;
                }
            }

            return null;
        }

        static ItemInfo VmInfo(int template, int count, string name, string icon, int reinforcement) =>
         new ItemInfo
         {
             TemplateId = template,
             Count = count,
             DisplayName = name ?? "",
             IconPath = icon ?? "",
             Reinforcement = reinforcement
         };

        long VaultTipKey(int cell)
        {
            var it = VaultItemAt(cell);
            return it == null ? 0 : PiItemKey(VmInfo(it.TemplateId, it.Count, it.DisplayName, it.IconPath, it.Reinforcement));
        }

        int VaultShownRows(StorageTab tab)
        {
            int slots = tab != null && tab.Opened ? tab.Slots : 0;
            return Mathf.Clamp((slots + 7) / 8 + 1, 1, 12);
        }

        void VaultScroll(int d)
        {
            var tab = VaultTab(vaultKind);

            if (tab == null)
            {
                return;
            }

            int rows = (tab.Slots + 7) / 8 + (vaultKind == 3 && tab.NextGold <= 0 ? 0 : 1), shown = VaultShownRows(tab);
            int row = Mathf.Clamp(vaultRow + d, 0, Mathf.Max(0, rows - shown));

            if (row != vaultRow)
            {
                vaultRow = row;
                vaultShownSig = int.MinValue;
            }
        }

        void RefreshUiVault()
        {
            var tab = VaultTab(vaultKind);
            int sig = (vaultReply != null
                ? vaultReply.GetHashCode()
                : 0) * 31 + vaultKind * 7 + vaultRow * 3 + (vaultMoveMode ? 1 : 0) + vaultMoveTo * 1000;

            if (sig == vaultShownSig)
            {
                return;
            }

            vaultShownSig = sig;
            var f = vmF;

            for (int k = 0; k < 3; k++)
            {
                uiVaultTabs[k].color = k + 1 == vaultKind ? VaultTabOn : VaultTabOff;
            }

            bool open = tab != null && tab.Opened;
            int grade = tab != null ? Mathf.Max(0, tab.Grade) : 0;
            // title frame: grade index 0 / 1 -> 0, k >= 1 -> 2(k-1) (the even frame while active); the account vault grade is 1-based here
            int g = vaultKind == 3 ? Mathf.Max(0, grade - 1) : grade;
            int frame = g <= 1 ? 0 : 2 * (g - 1);
            var sprite = vmAtlas.Sprite(SafeTitle + Mathf.Min(frame, 30));

            if (sprite != null)
            {
                uiVaultTitle.sprite = sprite;
            }

            uiVaultTitleText.text = VaultTabNames[vaultKind - 1]; // the grade name is a dstr.dat message (not decoded)
            int rows = VaultShownRows(tab), slots = open ? tab.Slots : 0;

            for (int c = 0; c < 96; c++)
            {
                bool shown = c / 8 < rows;
                int slot = vaultRow * 8 + c;
                bool unlocked = open && slot < slots;
                uiVaultCell[c].gameObject.SetActive(shown && unlocked);
                uiVaultIcon[c].gameObject.SetActive(shown && unlocked);

                if (!(shown && unlocked))
                {
                    continue;
                }

                var it = VaultItemAt(c);
                var tex = it != null ? PiItemIcon(VmInfo(it.TemplateId, it.Count, it.DisplayName, it.IconPath, it.Reinforcement)) : null;
                uiVaultIcon[c].texture = tex;
                uiVaultIcon[c].color = tex != null ? Color.white : Color.clear;
                uiVaultNum[c].text = it != null && it.Count > 1 && it.Reinforcement == 0
                    ? it.Count.ToString()
                    : it != null && it.Reinforcement > 0 ? "+" + it.Reinforcement : "";
            }

            // closed / locked tab text, account vault create / upgrade at the first locked row
            uiVaultClosed.gameObject.SetActive(!open);

            if (!open)
            {
                uiVaultClosed.text = vaultKind == 3 && tab != null && tab.RequiredLevel > 0 ? "[캐릭터] " + tab.RequiredLevel + "레벨이 되면 계정금고를 개설할 수 있습니다." : "열리지 않은 금고입니다.";
            }

            bool canExtend = vaultKind == 3 && tab != null && (!open || tab.NextGold > 0);
            uiVaultExtend.gameObject.SetActive(canExtend);

            if (canExtend)
            {
                int firstLocked = open ? slots - vaultRow * 8 : 0;
                int row = Mathf.Clamp(firstLocked / 8, 0, rows - 1);
                ((RectTransform)uiVaultExtend.transform).anchoredPosition = new Vector2(11, -(open ? 36 + 30 * row : 100));
                var pieces = open ? new[] { 20, 21, 22, 23 } : new[] { 12, 13, 14, 15 };
                uiVaultExtend.Up = vmAtlas.Sprite(Safe + pieces[0]);
                uiVaultExtend.Over = vmAtlas.Sprite(Safe + pieces[1]);
                uiVaultExtend.Down = vmAtlas.Sprite(Safe + pieces[2]);
                uiVaultExtend.Disable = vmAtlas.Sprite(Safe + pieces[3]);
                uiVaultExtend.Refresh();
                uiVaultExtendText.text = open
                    ? tab.NextSlots + "칸 확장  " + tab.NextGold.ToString("N0") + " 골드"
                    : "계정금고 개설"; // own captions (미확인)
            }

            // bottom panel
            float y = 69 + 30 * (rows - 1);
            uiVaultPanel.anchoredPosition = new Vector2(9, -y);
            bool goldBox = vaultKind != 2 && open;
            uiVaultCoin.gameObject.SetActive(goldBox);
            uiVaultGoldText.gameObject.SetActive(goldBox);
            uiVaultIn.gameObject.SetActive(goldBox);
            uiVaultOut.gameObject.SetActive(goldBox);

            if (goldBox)
            {
                uiVaultGoldText.text = tab.Gold.ToString("N0");
            }

            bool unlimited = tab != null && tab.GoldLimit < 0;
            uiVaultGaugeInf.gameObject.SetActive(goldBox && unlimited);
            uiVaultGauge.gameObject.SetActive(goldBox && !unlimited);

            if (goldBox && !unlimited)
            {
                uiVaultGauge.fillAmount = tab.GoldLimit > 0 ? Mathf.Clamp01((float)((double)tab.Gold / tab.GoldLimit)) : 0;
            }

            uiVaultCount.text = open ? tab.Items.Count + "/" + slots : "";
            uiVaultMove.gameObject.SetActive(open);

            if (uiVaultMoveButton != null)
            {
                uiVaultMoveButton.Checked = vaultMoveMode;
                uiVaultMoveButton.Refresh();
            }

            for (int k = 0; k < 3; k++)
            {
                if (uiVaultMoveRadio[k] != null)
                {
                    uiVaultMoveRadio[k].Checked = k + 1 == vaultMoveTo;
                    uiVaultMoveRadio[k].Interactable = k + 1 != vaultKind;
                    uiVaultMoveRadio[k].Refresh();
                }
            }

            if (uiVaultMoveGlow != null)
            {
                uiVaultMoveGlow.SetActive(vaultMoveMode);
            }

            uiVaultWindow.sizeDelta = new Vector2(UiVaultW, RootY + y + 92 + 27 + 10);
        }

        // ---- gold amount popup (deposit / withdraw): POPUPWINDOW chrome, NinePatch #83 field, 확인 / 취소 (table 20 common_01 / common_07) ----
        void BuildGoldPrompt(UiManager ui)
        {
            var f = vmF;
            uiGoldRoot = new GameObject("Vault gold amount", typeof(RectTransform));
            var rootRect = (RectTransform)uiGoldRoot.transform;
            rootRect.SetParent(uiVaultRoot.transform, false);
            UhStretch(rootRect);
            var shade = uiGoldRoot.AddComponent<Image>();
            shade.material = ui.GraphicMaterial;
            shade.color = new Color(0, 0, 0, .22f);
            shade.raycastTarget = true;
            var w = f.Node(rootRect, "window", UiVaultX + 36, UiVaultY + 120, 200, 96);
            var block = w.gameObject.AddComponent<Image>();
            block.color = Color.clear;
            block.material = ui.GraphicMaterial;
            VmFrame(w, 200, 96, "frame");
            uiGoldTitle = f.Text(w, "title", 0, 10, 200, 14, 12, VaultTabOn, true, 1);
            uiGoldInput = VmInput(w, "amount", 20, 32, 160, 20, 12, InputField.CharacterValidation.Integer);
            var ok = VmCommonButton(w, "ok", 42, 62, "확인");
            var cancel = VmCommonButton(w, "cancel", 102, 62, "취소");
            ok.Clicked = VmGoldConfirm;
            cancel.Clicked = VmCancelPrompt;
            uiGoldRoot.SetActive(false);
        }

        InputField VmInput(
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            int maxLength,
            InputField.CharacterValidation validation)
        {
            var f = vmF;
            var bg = f.Stretch(parent, name, NineRes + 83, x, y, w, h);
            bg.raycastTarget = true;
            var p = vmAtlas.Piece(NineRes + 83);

            if (p != null && p.w > 8 && p.h > 8)
            {
                bg.sprite = vmAtlas.Sprite(NineRes + 83, new Vector4(2, 2, 2, 2));
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 100;
            } // NinePatchArea (2,30) / (2,31) as cargowindow.xui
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

        void VmCancelPrompt()
        {
            vmGoldPrompt = 0;
            vmQuantityRequest = null;
            vmPromptFocus = false;
            if (uiGoldRoot != null) uiGoldRoot.SetActive(false);
        }

        void VmOpenGoldPrompt(int action)
        {
            if (VaultBusy || vmGoldPrompt != 0) return;
            vmGoldPrompt = action;
            vmGoldText = "";
            vmPromptFocus = true;
        }

        void VmGoldConfirm()
        {
            if (!vaultOpen || vmGoldPrompt == 0 || VaultBusy) return;
            string text = uiGoldInput != null ? uiGoldInput.text : vmGoldText;
            var q = vmQuantityRequest;
            if (q != null)
            {
                if (!int.TryParse(text, out int amount) || amount < 1 || amount > vmQuantityLimit)
                {
                    ShowFlowNotice("1부터 " + vmQuantityLimit.ToString("N0") + " 사이의 수량을 입력하세요.");
                    vmPromptFocus = true;
                    return;
                }
                if (!VaultSourceValid(q, vmQuantityTemplate, amount))
                {
                    VmCancelPrompt();
                    VmShowResult("ItemMissing");
                    return;
                }
                q.Count = amount;
            }
            else
            {
                if ((vmGoldPrompt != 3 && vmGoldPrompt != 4) || !long.TryParse(text, out long gold) || gold <= 0)
                {
                    VmCancelPrompt();
                    return;
                }
                q = new C_Storage { Action = vmGoldPrompt, Kind = vaultKind, Gold = gold };
            }
            VmCancelPrompt();
            VmSendStorage(q);
        }

        void UpdateGoldPrompt()
        {
            if (uiGoldRoot == null)
            {
                return;
            }

            bool on = vmGoldPrompt != 0;

            if (uiGoldRoot.activeSelf != on)
            {
                uiGoldRoot.SetActive(on);
            }

            if (!on)
            {
                return;
            }

            uiVaultRoot.transform.SetAsLastSibling();
            uiGoldRoot.transform.SetAsLastSibling();
            var tab = VaultTab(vaultKind);
            uiGoldTitle.text = vmQuantityRequest != null
                ? "이동 수량  (최대 " + vmQuantityLimit.ToString("N0") + ")"
                : (vmGoldPrompt == 3 ? "입금" : "출금") + "  (" + (vmGoldPrompt == 3
                    ? (vmGold >= 0 ? vmGold : 0)
                    : tab != null ? tab.Gold : 0).ToString("N0") + ")";
            if (vmPromptFocus)
            {
                vmPromptFocus = false;
                uiGoldInput.text = vmGoldText;
                uiGoldInput.ActivateInputField();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                VmGoldConfirm();
            }
        }

        // ---- item tooltip shared by the vault / mail windows (as the inventory's: ToolTip.img #7, tooltipequipment.img #0) ----
        GameObject vmTipRoot;

        void BuildVmTooltip()
        {
            if (vmTip != null)
            {
                return;
            }

            var f = vmF;
            var ui = UiLayers;
            vmTipRoot = new GameObject("Vault / mail tooltip", typeof(RectTransform));
            var host = (RectTransform)vmTipRoot.transform;
            host.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(host);
            vmTip = f.Node(host, "tooltip", 0, 0, 239, 100);
            var p = vmAtlas.Piece("interface2/tooltipequipment/tooltip.img#7");
            vmTipBoard = f.Stretch(
                vmTip,
                "board",
                "interface2/tooltipequipment/tooltip.img#7",
                0,
                0,
                239,
                100,
                p != null ? new Vector4(4, p.h - 26, p.w - 26, 4) : Vector4.zero);
            vmTipIcon = VmRaw(vmTip, "icon", 10, 10, 28, 28);
            vmTipIcon.raycastTarget = false;
            vmTipTitle = f.Text(vmTip, "title", 44, 9, 187, 16, 12, Color.white, true, 0);
            vmTipSub = f.Text(vmTip, "sub", 44, 26, 187, 13, 11, VaultTabOn, false, 0);
            f.Frame(vmTip, "line", "interface2/tooltipequipment/tooltipequipment.img#0", 24, 46);
            vmTipBody = f.Text(vmTip, "body", 12, 52, 215, 20, 11, new Color32(160, 132, 75, 255), false, 0);
            vmTipBody.horizontalOverflow = HorizontalWrapMode.Wrap;

            foreach (var gr in vmTip.GetComponentsInChildren<Graphic>(true))
            {
                gr.raycastTarget = false;
            }

            vmTip.gameObject.SetActive(false);
            ui.Adopt(vmTipRoot, UiLayer.Window);
        }

        void VmRefreshTip()
        {
            if (vmTip == null)
            {
                return;
            }

            if (vmTipKey == 0)
            {
                if (vmTip.gameObject.activeSelf)
                {
                    vmTip.gameObject.SetActive(false);
                }

                vmTipShown = -1;
                return;
            }

            vmTipRoot.transform.SetAsLastSibling();
            var t = PiTipOf(vmTipKey);

            if (t.title.Length == 0)
            {
                vmTip.gameObject.SetActive(false);
                return;
            }

            if (vmTipShown != vmTipKey)
            {
                vmTipShown = vmTipKey;
                vmTipTitle.text = t.title;
                vmTipTitle.color = t.color;
                vmTipSub.text = t.sub;
                vmTipBody.text = t.body;
                vmTipIcon.texture = t.icon;
                vmTipIcon.color = t.icon != null ? Color.white : Color.clear;
                float bodyH = Mathf.Ceil(vmTipBody.preferredHeight);
                vmTipBody.rectTransform.sizeDelta = new Vector2(215, bodyH);
                float h = 14 + 34 + 6 + bodyH + 12;
                vmTip.sizeDelta = new Vector2(239, h);
                vmTipBoard.rectTransform.sizeDelta = new Vector2(239, h);
            }

            if (!vmTip.gameObject.activeSelf)
            {
                vmTip.gameObject.SetActive(true);
            }

            vmTip.SetAsLastSibling();
            var root = (RectTransform)vmTip.parent;
            Vector2 local;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                root,
                Input.mousePosition,
                UiLayers.LayerCamera(UiLayer.Window),
                out local))
            {
                var size = root.rect.size;
                float x = local.x + size.x * .5f + 14, y = size.y * .5f - local.y + 14;
                var s = vmTip.sizeDelta;

                if (x + s.x > size.x)
                {
                    x = x - 28 - s.x - 6;
                }

                if (y + s.y > size.y)
                {
                    y = Mathf.Max(0, size.y - s.y);
                }

                vmTip.anchoredPosition = new Vector2(x, -y);
            }
        }
    }
}
