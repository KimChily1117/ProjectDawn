using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DnfRaidDemo
{
    // 2026-12-12 clear reward windows in uGUI (user decisions 2026-12-12; Docs/architecture/reward-window-20261212/INDEX.md,
    //  - 나벨: ArtificialGodRaidRewardWindow (contents/2025/artificialgodraid/ui/reward/rewardwindow.xui)
    //  - 바칼 (and a History receipt without a content): BakalRaidRewardWindow (contents/2022/bakalraid/xui/reward/bakalraidrewardwindow.xui)
    //  - 에르곤 (레기온): LegionRewardWindow (contents/2022/stolenlandispins/xui/legionreward.xui)
    //  Original pixels (UiReward atlases), original ANI frame data (UiAtlasAni) and the original sound files (UiReward/Sounds, played
    //  through RaidAudioManager). Every member card / column shows: weapon (icon, name in its grade colour), gold, 폭룡왕의 인장 tokens.
    //  Timings:
    //    then each reward row fades in 150 ms one after another, then 2160 / 1260 / 240 / 500 ms before the return count.
    //    PROJECT RULE: which control each step fades (title group, clear time, rows) is our reading -- the member-offset -> xui ID map is
    //    미확인.
    //  - 나벨 / 바칼: the first step is a 2000 ms window fade (exact). The other 13 waits come from a table whose filler was not found
    //    (미확인), so PROJECT RULE: the title ANIs start when the fade ends; the countdown.ani starts so that it ends at the card reveal;
    //    the reveal keeps the old budget (RaidRewardPresentation LeadMs 5.2 s / NabelLeadMs 8 s, one card every CardMs 1.8 s, the server
    //    holds the room for that budget); a card's contents (item slots + lines) show when its card ANI ends.
    //  - Sounds: only the ANI frame sound tags (original timing) + the exe's window sound tags (나벨: ASRAHAN_UI_CLEAR_TIME with the title,
    //    grade sound LEGENDARY_EPIC_ITEM_FALL / PRIMEVAL_ITEM_DROP with the beam; 레기온: IP_UI_RAID_CLEAR at the open -- PROJECT RULE stage).
    //  - Grade (D9, mapping 미확인 -> PROJECT RULE): weapon rarity 8 = primeval card / beam, rarity 4 (and 5..7) = gold card + epic beam,
    //    below = normal card, no beam. 바칼 has only the gold card + card_gold_epicbeam.
    //  PROJECT RULE lines: the original card has one txtNotice line (8, 94); the weapon name goes there and the gold / token line under it
    //  (8, 106) in the same 11 px style. The return / confirm button is the original common button (windowcommon #12..15) under the window,
    //  the status / return count uses the window's own spare text (나벨 / 바칼 auction_noti_text, 레기온 limitTimeValue).
    //  The old IMGUI page (RaidDemoApp.Rewards.cs DrawRaidRewards / DrawNabelRewards) stays only as the fallback while the uGUI layers
    //  are not ready (editor checks without an AppRoot).
    public sealed partial class RaidDemoApp
    {
        enum RewardUiKind
        {
            None,
            Nabel,
            Bakal,
            Legion
        }

        sealed class RewardUiMember
        {
            public RaidReward Entry;
            public float RevealAt = -1;           // card ANI start (raid) / first row fade (legion)
            public UiAtlasAni Card, Beam;
            public bool Gold, Primeval;
            public GameObject Holder;              // card container / legion column
            public readonly List<CanvasGroup> Rows = new List<CanvasGroup>(); // raid: item slots + lines; legion: one per reward cell
            public bool Shown, Beamed;
        }

        const string RewardUiNabel = "contents/2025/artificialgodraid/ui/reward/", RewardUiBakal = "contents/2022/bakalraid/xui/reward/",
            RewardUiLegion = "contents/2022/stolenlandispins/xui/";
        const float RewardUiLegionRowSec = .15f, RewardUiLegionTailSec = (2160 + 1260 + 240 + 500) / 1000f;
        static readonly string[] RewardUiLegionIntro = { "titleGroup", "clearTime" };

        GameObject rewardUiRoot;
        RewardUiKind rewardUiKind;
        long rewardUiEncounter = -1;
        string rewardUiStatus;
        UiFactory rewardUiF;
        CanvasGroup rewardUiWindow;
        RectTransform rewardUiBackdrop;
        RectTransform rewardRaidBackground;
        readonly List<RewardUiMember> rewardUiMembers = new List<RewardUiMember>();
        readonly List<UiAtlasAni> rewardUiTitleAnis = new List<UiAtlasAni>();
        readonly CanvasGroup[] rewardUiLegionGroups = new CanvasGroup[2];
        UiAtlasAni rewardUiCountdown;
        GameObject rewardUiTitleTime;
        Text rewardUiStatusText;
        UiButton rewardUiButton;
        AudioSource rewardUiVoice;
        bool rewardUiTitleStarted, rewardUiOpenSound;

        // True while the uGUI window shows the receipt: the legacy IMGUI page is not drawn (RaidDemoApp.Rewards.cs).
        bool RewardUiActive
        {
            get
            {
                return rewardUiRoot != null && rewardUiRoot.activeSelf;
            }
        }

        RewardUiKind RewardUiKindOf(int content)
        {
            return content == RaidCatalog.Nabel ? RewardUiKind.Nabel : RaidRewardRules.IsLegion(content) ? RewardUiKind.Legion : RewardUiKind.Bakal;
        }

        // Every frame (UpdateUiViews): builds the window for a new receipt, drives the reveal and hides it when the receipt closes.
        void UpdateUiReward()
        {
            var packet = Rewards.Visible ? Rewards.Packet : null;

            if (packet == null || UiLayers == null || !GtEnsureAtlas())
            {
                if (rewardUiRoot != null && rewardUiRoot.activeSelf)
                {
                    rewardUiRoot.SetActive(false);

                    if (rewardUiVoice != null)
                    {
                        rewardUiVoice.Stop();
                    }
                }

                rewardUiEncounter = -1;
                return;
            }

            var kind = RewardUiKindOf(Rewards.ContentId);

            if (rewardUiRoot == null || kind != rewardUiKind || packet.Encounter != rewardUiEncounter || packet.Status != rewardUiStatus)
            {
                bool sameClear = rewardUiRoot != null && kind == rewardUiKind && packet.Encounter == rewardUiEncounter;
                BuildUiReward(kind, packet, sameClear);
            }

            if (rewardUiRoot == null)
            {
                return;
            }

            if (!rewardUiRoot.activeSelf)
            {
                rewardUiRoot.SetActive(true);
            }

            FitRewardWindow();
            if (kind == RewardUiKind.Legion)
            {
                TickUiRewardLegion(packet);
            }
            else
            {
                TickUiRewardRaid(packet);
            }

            TickUiRewardFooter(packet);
        }

        // This is a full-screen page. The HUD scale can change its parent canvas
        // (e.g. 2187 x 1230 on a 1440p monitor). Fit in canvas units, including
        // the footer, without changing the scale of siblings or their hit tests.
        void FitRewardWindow()
        {
            var bounds = ((RectTransform)rewardUiRoot.transform).rect;
            if (bounds.width <= 0 || bounds.height <= 0) return;
            var window = (RectTransform)rewardUiWindow.transform;
            float fit = Mathf.Min(bounds.width / window.rect.width, bounds.height / window.rect.height);
            var scale = new Vector3(fit, fit, 1);
            if (window.localScale != scale) window.localScale = scale;
            if (rewardRaidBackground != null)
            {
                // Scale only back.ani to cover. Its origin is x=-134 for Nabel
                // (1067 x 600) and x=0 for Bakal (800 x 600).
                bool nabel = rewardUiKind == RewardUiKind.Nabel;
                float width = nabel ? 1067 : 800;
                float cover = Mathf.Max(bounds.width / (fit * width), bounds.height / (fit * 600));
                var bgScale = new Vector3(cover, cover, 1);
                var origin = new Vector2(400 - (width * .5f - (nabel ? 134 : 0)) * cover, 300 * (cover - 1));
                if (rewardRaidBackground.localScale != bgScale) rewardRaidBackground.localScale = bgScale;
                if (rewardRaidBackground.anchoredPosition != origin) rewardRaidBackground.anchoredPosition = origin;
            }
            if (rewardUiBackdrop == null) return;

            // Only the gradient stretches. The framed panel and artwork stay proportional.
            var size = bounds.size / fit;
            var pos = (window.rect.size - size) * .5f;
            pos.y = -pos.y;
            if (rewardUiBackdrop.sizeDelta != size) rewardUiBackdrop.sizeDelta = size;
            if (rewardUiBackdrop.anchoredPosition != pos) rewardUiBackdrop.anchoredPosition = pos;
        }

        // ---------- building ----------

        void BuildUiReward(RewardUiKind kind, S_RaidRewards packet, bool sameClear)
        {
            var ui = UiLayers;
            var atlas = UiAtlas.Load(kind == RewardUiKind.Nabel ? "UiReward/uireward_nabel" : kind == RewardUiKind.Legion
                ? "UiReward/uireward_legion"
                : "UiReward/uireward_bakal");

            if (atlas == null)
            {
                return;
            }

            if (rewardUiRoot != null)
            {
                Destroy(rewardUiRoot);
            }

            rewardUiKind = kind;
            rewardUiEncounter = packet.Encounter;
            rewardUiStatus = packet.Status;
            rewardUiMembers.Clear();
            rewardUiTitleAnis.Clear();
            rewardUiCountdown = null;
            rewardUiTitleTime = null;
            rewardUiStatusText = null;
            rewardUiTitleStarted = false;
            rewardUiOpenSound = sameClear; // Pending -> Saved of the same clear: the window keeps going, no second open sound
            rewardUiF = new UiFactory(ui, atlas);
            rewardUiRoot = new GameObject("RaidReward", typeof(RectTransform));
            var host = (RectTransform)rewardUiRoot.transform;
            host.SetParent(ui.Root(UiLayer.Window), false);
            UhStretch(host);
            // the screen behind the reward window (the old page filled it too); the original window draws over the dungeon
            var veil = rewardUiRoot.AddComponent<Image>();
            veil.material = ui.GraphicMaterial;
            veil.color = Color.black;
            veil.raycastTarget = true;
            var window = rewardUiF.Node(host, "window", 0, 0, 800, 600);
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
            window.anchoredPosition = Vector2.zero;
            rewardUiBackdrop = rewardRaidBackground = null;
            rewardUiWindow = window.gameObject.AddComponent<CanvasGroup>();
            rewardUiWindow.alpha = sameClear ? 1 : 0;

            if (kind == RewardUiKind.Legion)
            {
                BuildUiRewardLegion(window, packet);
            }
            else
            {
                BuildUiRewardRaid(window, packet, kind);
            }

            // the original common button (UiGold atlas) under the window: 확인 (history / preview) or 마을로 돌아가기
            rewardUiButton = GtCommonButton(window, "confirm", 372, 570, "확인");
            rewardUiButton.Clicked = UiRewardConfirm;
            rewardUiButton.gameObject.SetActive(false);
            ui.Adopt(rewardUiRoot, UiLayer.Window);
            FlowRecord("RewardUiBuilt kind=" + kind + " status=" + packet.Status + " members=" + packet.Entries.Count);
        }

        void UiRewardConfirm()
        {
            var packet = Rewards.Packet;

            if (packet == null || packet.Status == "Pending")
            {
                return;
            }

            if (packet.Status == "History" || rewardUiPreview)
            {
                HideRaidRewards();
            }
            else if (net != null && net.IsDawn)
            {
                net.Dawn.SendFlow(new C_RaidLeave { Encounter = packet.Encounter }); // the result stays until the server confirms the departure
            }
        }

        // Builds one .xui under `parent`, binds every AnimationForRDAR node to its original ANI (not playing), returns the view + ANIs by ID.
        XuiView BuildUiRewardXui(string path, RectTransform parent, Dictionary<string, UiAtlasAni> anis, ICollection<string> skip = null)
        {
            var layout = rewardUiF.Atlas.Layout(path);

            if (layout == null)
            {
                Debug.LogWarning("[REWARD_UI] layout missing " + path);
                return null;
            }

            var view = XuiBuilder.Build(rewardUiF, layout, parent, -1, skip);

            for (int i = 0; i < layout.Nodes.Length; i++)
            {
                if (view.Rects[i] == null || !layout.Nodes[i].cls.EndsWith("AnimationForRDAR", StringComparison.Ordinal))
                {
                    continue;
                }

                var clip = UiAtlasAni.Find(layout.Attr(i, "AnimationPath"));

                if (clip == null)
                {
                    continue;
                }

                var ani = UiAtlasAni.Create(rewardUiF, view.Rects[i], clip, UiRewardSound);

                if (anis != null && !string.IsNullOrEmpty(layout.Nodes[i].id) && !anis.ContainsKey(layout.Nodes[i].id))
                {
                    anis[layout.Nodes[i].id] = ani;
                }
            }

            return view;
        }

        int UiRewardLocalSlot(S_RaidRewards packet)
        {
            var own = packet.Entries.FirstOrDefault(e => e.Name == flowCharacter);
            return own != null ? own.Slot : net != null ? net.LocalPlayerId : 0;
        }

        static void UiRewardGrade(RaidReward e, out bool gold, out bool primeval, out int rarity)
        {
            var price = e != null && e.EquipmentTemplate > 0 ? RaidGoldShop.Of(e.EquipmentTemplate) : null;
            rarity = price != null ? price.Rarity : 0;
            primeval = rarity >= 8;
            gold = rarity >= 4 && !primeval;
        }

        static string UiRewardClock(S_RaidRewards packet, out int minutes, out int seconds)
        {
            minutes = seconds = 0;

            if (packet.Summary == null || packet.Summary.ElapsedMs <= 0)
            {
                return "";
            }

            var t = TimeSpan.FromMilliseconds(packet.Summary.ElapsedMs);
            minutes = Mathf.Min(99, (int)t.TotalMinutes);
            seconds = t.Seconds;
            return minutes.ToString("00") + "분 " + seconds.ToString("00") + "초";
        }

        // The gold line of a receipt: the requested amount, and what the bag cap let through (gold_paid; -1 while Pending).
        string UiRewardGoldLine(RaidReward e)
        {
            if (e.Gold <= 0)
            {
                return e.Amount > 0 ? "폭룡왕의 인장 " + e.Amount.ToString("N0") : "";
            }

            string gold = "골드 " + e.Gold.ToString("N0");

            if (e.GoldPaid >= 0 && e.GoldPaid < e.Gold)
            {
                gold = "골드 " + e.GoldPaid.ToString("N0") + " (한도 초과 " + (e.Gold - e.GoldPaid).ToString("N0") + " 미지급)";
            }

            return e.Amount > 0 ? gold + " · 인장 " + e.Amount.ToString("N0") : gold;
        }

        string UiRewardWeaponLine(RaidReward e)
        {
            if (!e.Eligible)
            {
                return "보상 제외 · " + RewardExclusionText(e.Reason);
            }

            if (e.EquipmentTemplate > 0)
            {
                return e.EquipmentName;
            }

            return e.Reason == "ClearInventoryFull" ? "가방이 가득 차 무기 미지급" : "";
        }

        RawImage UiRewardIcon(Transform parent, float x, float y, string iconPath)
        {
            var rt = rewardUiF.Node(parent, "icon", x, y, 28, 28);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.material = UiLayers.GraphicMaterial;
            raw.raycastTarget = false;
            var tex = string.IsNullOrEmpty(iconPath) ? null : OriginalItemIcon(new ItemInfo { IconPath = iconPath });
            raw.texture = tex;
            raw.enabled = tex != null;
            return raw;
        }

        Text UiRewardText(Transform parent, string name, float x, float y, float w, string value, Color color, int sortType = 1)
        {
            var t = rewardUiF.Text(parent, name, x, y, w, 11, 11, color, true, sortType);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 8;
            t.resizeTextMaxSize = 11;
            t.text = value ?? "";
            return t;
        }

        // ---------- 나벨 / 바칼 ----------

        void BuildUiRewardRaid(RectTransform window, S_RaidRewards packet, RewardUiKind kind)
        {
            bool nabel = kind == RewardUiKind.Nabel;
            string dir = nabel ? RewardUiNabel : RewardUiBakal;
            var anis = new Dictionary<string, UiAtlasAni>();
            var view = BuildUiRewardXui(
                dir + (nabel ? "rewardwindow.xui" : "bakalraidrewardwindow.xui"),
                window,
                anis,
                new[] { "MyCard0", "xuiSpecialReward", "newbienoti", "pcRoomNoti", "event_label_0" });

            if (view == null)
            {
                return;
            }

            rewardRaidBackground = view.Rect("backAni");
            float opened = Rewards.OpenedAt;

            foreach (var id in new[] { "backAni", "backAni_Symbol", "backAni_dust" })
            {
                UiAtlasAni back;

                if (anis.TryGetValue(id, out back))
                {
                    back.Play(opened);
                }
            }

            anis.TryGetValue("countDown", out rewardUiCountdown);

            if (rewardUiCountdown != null)
            {
                rewardUiCountdown.HoldLast = false;
            }

            // title (RewardTitle.xui): phase title ANI + clear time digits
            var titleHost = view.Rect("xuiRewardTitle");

            if (titleHost != null)
            {
                var titleAnis = new Dictionary<string, UiAtlasAni>();
                var title = BuildUiRewardXui(dir + "rewardtitle.xui", titleHost, titleAnis);

                if (title != null)
                {
                    rewardUiTitleAnis.AddRange(titleAnis.Values);
                    int minutes, seconds;
                    bool hasTime = UiRewardClock(packet, out minutes, out seconds).Length > 0;
                    SetUiRewardDigit(title, "txtMin0", minutes / 10);
                    SetUiRewardDigit(title, "txtMin1", minutes % 10);
                    SetUiRewardDigit(title, "txtSec0", seconds / 10);
                    SetUiRewardDigit(title, "txtSec1", seconds % 10);
                    rewardUiTitleTime = title.Rect("Title") != null ? title.Rect("Title").gameObject : null;

                    if (rewardUiTitleTime != null)
                    {
                        rewardUiTitleTime.SetActive(false);
                    }

                    if (!hasTime && rewardUiTitleTime != null)
                    {
                        rewardUiTitleTime = null;
                    }

                    var noti = title.Text("auction_noti_text");

                    if (noti != null)
                    {
                        title.Show("auction_noti_text", true);
                        noti.gameObject.SetActive(true);
                        noti.text = "";
                        rewardUiStatusText = noti;
                    }
                }
            }

            // cards: mine in MyCard (RewardCardMine.xui), the others in PartyCard0.. (RewardCardParty.xui), reveal order = slot order
            var ordered = packet.Entries.OrderBy(e => e.Slot).ToArray();
            int local = UiRewardLocalSlot(packet), party = 0;
            var beams = view.Rect("ctrlEpicAni");
            // The source layout wraps after two party slots at a 95px pitch,
            // shorter than an opened card. Our 1-4 players fit on one row.
            bool compact = ordered.Length <= 4;
            bool hasMine = ordered.Any(e => e.Slot == local);
            float partyWidth = nabel ? 180f : 164f;
            const float mineWidth = 186f, gap = 12f;
            float rowWidth = ordered.Length * partyWidth + (hasMine ? mineWidth - partyWidth : 0) + (ordered.Length - 1) * gap;
            float left = (window.rect.width - rowWidth) * .5f;

            for (int i = 0; i < ordered.Length; i++)
            {
                var e = ordered[i];
                bool mine = e.Slot == local;
                string holderId = mine ? "MyCard" : "PartyCard" + party;
                var holder = view.Rect(holderId);

                if (holder == null)
                {
                    continue;
                }

                if (!mine)
                {
                    party++;
                }

                Vector2 offset = Vector2.zero;
                if (compact)
                {
                    float width = mine ? mineWidth : partyWidth;
                    float height = mine ? 130 : nabel ? 129 : 118;
                    // Nabel's party frame is scaled to 180x129 while the item
                    // panel still uses the 164x118 origin. Align their centres.
                    var inset = nabel ? (mine ? new Vector2(3, -1) : new Vector2(8, -5.5f)) : Vector2.zero;
                    var pos = new Vector2(left, height * .5f - 320) + inset;
                    offset = pos - holder.anchoredPosition;
                    holder.anchoredPosition = pos;
                    left += width + gap;
                }
                var m = new RewardUiMember { Entry = e, Holder = holder.gameObject };
                int rarity;
                UiRewardGrade(e, out m.Gold, out m.Primeval, out rarity);

                if (!nabel && m.Primeval)
                {
                    m.Primeval = false;
                    m.Gold = true;
                } // 바칼 has no primeval card

                var cardAnis = new Dictionary<string, UiAtlasAni>();
                var card = BuildUiRewardXui(dir + (mine ? "rewardcardmine.xui" : "rewardcardparty.xui"), holder, cardAnis);

                if (card == null)
                {
                    continue;
                }

                string cardId = m.Primeval ? "aniCardPrimeval" : m.Gold ? "aniCardGold" : "aniCardNormal";

                foreach (var kv in cardAnis)
                {
                    kv.Value.gameObject.SetActive(kv.Key == cardId);
                }

                cardAnis.TryGetValue(cardId, out m.Card);

                if (m.Card != null)
                {
                    m.Card.HoldLast = false; // PROJECT RULE: after the card ANI the static card picture (cardBg) stays (나벨's ANI ends without a card)
                }

                var name = card.Text("txtName");

                if (name != null)
                {
                    name.text = e.Name;
                    name.color = mine ? new Color32(255, 222, 120, 255) : Color.white;
                }

                card.Show("readerMark", false);
                card.Show("txtNotice", false);
                card.Show("moreMark", false);
                card.Show("cardFrameMine", false);
                card.Show("cardFrameGold", false);
                card.Show("cardFramePrimeval", false);
                if (compact && nabel && !mine)
                {
                    var frame = card.Rect(m.Primeval ? "cardFramePrimeval" : "cardFrameGold");
                    if (frame != null) frame.anchoredPosition = new Vector2(-8, 5.5f);
                }
                var main = card.Rect("mainControl");
                var ctrl = card.Rect("ctrlItem");
                // contents = the item slots (ctrlItem) + the two lines; both fade in when the card ANI ends
                var lines = rewardUiF.Node(main != null ? main : holder, "lines", 0, 0, 0, 0);
                m.Rows.Add(lines.gameObject.AddComponent<CanvasGroup>());

                if (ctrl != null)
                {
                    m.Rows.Add(ctrl.gameObject.AddComponent<CanvasGroup>());
                }

                foreach (var g in m.Rows)
                {
                    g.alpha = 0;
                }

                // item slots (RewardItemSlot.xui: 28 x 28 slot reward.img #16, icon at the same place): slot 0 weapon, slot 1 gold coin
                for (int s = 0; s < 1; s++)
                {
                    var slot = card.Rect("ctrlItem/itemSlot" + s);

                    if (slot == null)
                    {
                        continue;
                    }

                    if (s == 0 && (e.EquipmentTemplate <= 0 || !e.Eligible))
                    {
                        continue;
                    }

                    if (s == 1 && e.Gold <= 0)
                    {
                        continue;
                    }

                    var cell = slot;
                    var slotView = BuildUiRewardXui(dir + "rewarditemslot.xui", cell, null);

                    if (slotView != null)
                    {
                        foreach (var hide in new[] { "itemSpecialBg", "itemSpecialAni", "pc", "pcSpecial", "pcEvent", "event", "pass", "adventureCircle" })
                        {
                            slotView.Show(hide, false);
                        }
                    }

                    if (s == 0)
                    {
                        UiRewardIcon(cell, 2, 2, e.EquipmentIcon);
                    }
                    else
                    {
                        gtF.Frame(cell, "coin", GtW + 370, 8, 8);
                    }
                }

                // three lines beside the weapon slot (the slots beyond slot 0 stay empty): weapon name / gold / tokens or the cap note.
                //  The card has no room under the slots (95 px card pitch), so the lines sit where slots 1..3 would be.
                var slot0 = card.Rect("ctrlItem/itemSlot0");
                float lx = (ctrl != null ? ctrl.anchoredPosition.x : 64) + (slot0 != null ? slot0.anchoredPosition.x : -41) + 36,
                    ly = ctrl != null ? -ctrl.anchoredPosition.y : 52;
                bool capped = e.GoldPaid >= 0 && e.GoldPaid < e.Gold;
                float right = mine ? 166 : 144;
                if (e.EquipmentTemplate <= 0 || !e.Eligible) lx = 22;
                float lw = right - lx;
                UiRewardText(lines, "weapon", lx, ly - 1, lw, UiRewardWeaponLine(e), e.EquipmentTemplate > 0
                    ? PcRarityColor(rarity)
                    : new Color32(170, 170, 170, 255), 0);
                UiRewardText(lines, "gold", lx, ly + 11, lw, e.Gold <= 0 ? "" : "골드 " + (capped ? e.GoldPaid : e.Gold).ToString("N0"),
                    new Color32(255, 222, 120, 255), 0);
                UiRewardText(lines, "extra", lx, ly + 23, lw, capped
                    ? "미지급 " + (e.Gold - e.GoldPaid).ToString("N0")
                    : e.Amount > 0 && e.Eligible ? "폭룡왕의 인장 " + e.Amount.ToString("N0") : "", capped ? new Color32(255, 120, 90, 255) : Color.white, 0);
                // beam above the card (ctrlEpicAni / EpicBeam*, PrimevalBeam*: one per card position)
                string beamId = (m.Primeval ? "PrimevalBeam" : "EpicBeam") + (mine ? "Mine" : (party - 1).ToString());

                if ((m.Gold || m.Primeval) && beams != null)
                {
                    var beamNode = view.Rect("ctrlEpicAni/" + beamId);
                    if (beamNode != null) beamNode.anchoredPosition += offset;
                    m.Beam = beamNode != null ? beamNode.GetComponent<UiAtlasAni>() : null;
                }

                holder.gameObject.SetActive(false);
                rewardUiMembers.Add(m);
            }

            // reveal order = slot order, one card every CardMs (the old budget); Pending = not yet
            UiRewardScheduleCards();
        }

        void UiRewardScheduleCards()
        {
            for (int i = 0; i < rewardUiMembers.Count; i++)
            {
                rewardUiMembers[i].RevealAt = Rewards.RevealAt < 0 ? -1 : Rewards.RevealAt + i * RaidRewardPresentation.CardMs / 1000f;
            }
        }

        static void SetUiRewardDigit(XuiView view, string id, int digit)
        {
            var t = view.Text(id);

            if (t != null)
            {
                t.text = digit.ToString();
            }
        }

        void TickUiRewardRaid(S_RaidRewards packet)
        {
            float now = Time.realtimeSinceStartup, age = now - Rewards.OpenedAt;
            bool history = packet.Status == "History";
            rewardUiWindow.alpha = history ? 1 : Mathf.Clamp01(age / 2f);

            if (!rewardUiTitleStarted && (history || age >= 2f))
            {
                rewardUiTitleStarted = true;

                foreach (var a in rewardUiTitleAnis)
                {
                    a.Play(history ? now - 10 : now);
                }

                if (rewardUiTitleTime != null)
                {
                    rewardUiTitleTime.SetActive(true);
                }

                if (rewardUiKind == RewardUiKind.Nabel)
                {
                    UiRewardSound("ASRAHAN_UI_CLEAR_TIME");
                }
            }

            if (Rewards.RevealAt >= 0 && rewardUiMembers.Count > 0 && rewardUiMembers[0].RevealAt < 0)
            {
                UiRewardScheduleCards();
            }

            if (rewardUiCountdown != null && Rewards.RevealAt >= 0 && !rewardUiCountdown.Playing && !history)
            {
                rewardUiCountdown.Play(Rewards.RevealAt - rewardUiCountdown.Data.LengthMs / 1000f);
            }

            foreach (var m in rewardUiMembers)
            {
                if (!history && (m.RevealAt < 0 || now < m.RevealAt))
                {
                    continue;
                }

                if (!m.Holder.activeSelf)
                {
                    m.Holder.SetActive(true);

                    if (m.Card != null)
                    {
                        m.Card.Play(history ? now - 30 : m.RevealAt);
                    }
                }

                bool open = history || m.Card == null || m.Card.Finished;

                if (open && !m.Shown)
                {
                    m.Shown = true;

                    foreach (var g in m.Rows)
                    {
                        g.alpha = 1;
                    }

                    var bg = m.Holder.transform.Find("AniControl/cardBg") ?? m.Holder.transform.Find("mainControl/cardBg");

                    if (bg != null)
                    {
                        bg.gameObject.SetActive(true);
                    }

                    // frame over the opened card: gold / primeval grade, or the "mine" frame on my normal card (party cards have no normal frame)
                    var frame = m.Holder.transform.Find("mainControl/" + (m.Primeval ? "cardFramePrimeval" : m.Gold ? "cardFrameGold" : "cardFrameMine"));

                    if (frame != null)
                    {
                        frame.gameObject.SetActive(true);
                    }

                    if (m.Beam != null && !history)
                    {
                        m.Beam.Play(now);

                        if (rewardUiKind == RewardUiKind.Nabel)
                        {
                            UiRewardSound(m.Primeval ? "PRIMEVAL_ITEM_DROP" : "LEGENDARY_EPIC_ITEM_FALL");
                        }
                    }

                    if (Rewards.Revealed.Add(m.Entry.Slot))
                    {
                        FlowRecord("ResultCardRevealed slot=" + m.Entry.Slot + " age=" + (now - Rewards.OpenedAt).ToString(
                            "F3",
                            System.Globalization.CultureInfo.InvariantCulture) + " ui=ugui");
                    }
                }
            }
        }

        // ---------- 레기온 ----------

        void BuildUiRewardLegion(RectTransform window, S_RaidRewards packet)
        {
            var anis = new Dictionary<string, UiAtlasAni>();
            var view = BuildUiRewardXui(
                RewardUiLegion + "legionreward.xui",
                window,
                anis,
                new[] { "eventNoti", "pcRoomNoti", "additionalReward_03", "additionalReward_04", "newRecord", "apocalypseBossGroup", "ctrlAfterEffect" });

            if (view == null)
            {
                return;
            }

            rewardUiBackdrop = view.Rect("blackBackImg");
            for (int g = 0; g < RewardUiLegionIntro.Length; g++)
            {
                var r = view.Rect(RewardUiLegionIntro[g]);
                rewardUiLegionGroups[g] = r != null ? r.gameObject.AddComponent<CanvasGroup>() : null;

                if (rewardUiLegionGroups[g] != null)
                {
                    rewardUiLegionGroups[g].alpha = 0;
                }
            }

            UiAtlasAni a;

            if (anis.TryGetValue("mainBackAni", out a))
            {
                a.Play(Rewards.OpenedAt);
            }

            foreach (var id in new[] { "titleAni", "titleDodgeAni" })
            {
                if (anis.TryGetValue(id, out a))
                {
                    rewardUiTitleAnis.Add(a);
                }
            }

            var title = view.Text("titleTxt");

            if (title != null)
            {
                title.text = "깨어난 숲 (극) : 에르곤";
            }

            var sub = view.Text("subTitleTxt");

            if (sub != null)
            {
                sub.text = "";
            }

            int minutes, seconds;
            var clock = UiRewardClock(packet, out minutes, out seconds);
            var value = view.Text("clearTimeValueTxt");

            if (value != null)
            {
                value.text = clock;
            }

            view.Show("clearTime", clock.Length > 0);
            rewardUiStatusText = view.Text("limitTimeValue");

            if (rewardUiStatusText != null)
            {
                rewardUiStatusText.text = "";
            }

            var ordered = packet.Entries.OrderBy(e => e.Slot).ToArray();
            int local = UiRewardLocalSlot(packet);

            int count = Math.Min(4, ordered.Length);
            var first = view.Rect("userSlot_0");
            var last = view.Rect("userSlot_3");
            float stride = first != null && last != null ? (last.anchoredPosition.x - first.anchoredPosition.x) / 3f : 0f;

            for (int i = 0; i < count; i++)
            {
                var e = ordered[i];
                var holder = view.Rect("userSlot_" + i);

                if (holder == null)
                {
                    continue;
                }

                holder.anchoredPosition += Vector2.right * ((4 - count) * .5f * stride);
                holder.gameObject.SetActive(true);
                var m = new RewardUiMember { Entry = e, Holder = holder.gameObject };
                var column = BuildUiRewardXui(RewardUiLegion + "legionrewardslot.xui", holder, null, new[] { "goldDodgeAni", "effectGroup", "itemScroll" });

                if (column == null)
                {
                    continue;
                }

                column.Show("userInfoBackImg/userInfoMyBackImg", e.Slot == local);
                var name = column.Text("userNameTxt");

                if (name != null)
                {
                    name.text = e.Name;
                }

                int rarity;
                UiRewardGrade(e, out m.Gold, out m.Primeval, out rarity);
                // rows: weapon, gold, tokens (legionRewardSlotCell.xui: 178 x 46 back, icon 28 x 28 at 11, 9, name at 43, 18)
                var rows = new List<KeyValuePair<string, Color>>();
                string weapon = UiRewardWeaponLine(e);

                if (weapon.Length > 0)
                {
                    rows.Add(new KeyValuePair<string, Color>("w" + weapon, e.EquipmentTemplate > 0 ? PcRarityColor(rarity) : new Color32(170, 170, 170, 255)));
                }

                if (e.Gold > 0)
                {
                    string gold = e.GoldPaid >= 0 && e.GoldPaid < e.Gold
                        ? e.GoldPaid.ToString("N0") + " 골드 (한도 초과 " + (e.Gold - e.GoldPaid).ToString("N0") + " 미지급)"
                        : e.Gold.ToString("N0") + " 골드";
                    rows.Add(new KeyValuePair<string, Color>("g" + gold, new Color32(255, 222, 120, 255)));
                }

                if (e.Amount > 0 && e.Eligible)
                {
                    rows.Add(new KeyValuePair<string, Color>("t폭룡왕의 인장 " + e.Amount.ToString("N0") + "개", Color.white));
                }

                for (int r = 0; r < rows.Count && r < 9; r++)
                {
                    var cellHost = column.Rect("slotCellPanel/slotCell_" + r);

                    if (cellHost == null)
                    {
                        continue;
                    }

                    cellHost.gameObject.SetActive(true);
                    var cell = BuildUiRewardXui(
                        RewardUiLegion + "legionrewardslotcell.xui",
                        cellHost,
                        null,
                        new[] { "slotCellMarkAni", "slotCellSpecialText", "MARK_PCROOM", "MARK_EVENT", "MARK_ARADPASS", "MARK_ADVENTURELINK", "slotCellEmptyTxt" });

                    if (cell == null)
                    {
                        continue;
                    }

                    var group = cellHost.gameObject.AddComponent<CanvasGroup>();
                    group.alpha = 0;
                    m.Rows.Add(group);
                    string kindTag = rows[r].Key.Substring(0, 1), text = rows[r].Key.Substring(1);
                    var label = cell.Text("slotCellItemBackImg/slotCellItemName");

                    if (label != null)
                    {
                        label.text = text;
                        label.color = rows[r].Value;
                        label.horizontalOverflow = HorizontalWrapMode.Wrap; // original place (43, 18) 126 wide; a long line wraps downwards
                        label.verticalOverflow = VerticalWrapMode.Overflow;
                    }

                    var iconNode = cell.Rect("slotCellItemBackImg/slotCellItemIcon");

                    if (iconNode != null && kindTag == "w" && e.EquipmentTemplate > 0)
                    {
                        UiRewardIcon(iconNode, 0, 0, e.EquipmentIcon);
                    }
                    else if (iconNode != null && kindTag == "g")
                    {
                        gtF.Frame(iconNode, "coin", GtW + 370, 6, 6);
                    }
                }

                rewardUiMembers.Add(m);
            }
        }

        void TickUiRewardLegion(S_RaidRewards packet)
        {
            float now = Time.realtimeSinceStartup, age = now - Rewards.OpenedAt;
            bool history = packet.Status == "History";

            if (!rewardUiOpenSound && !history)
            {
                rewardUiOpenSound = true;
                UiRewardSound("IP_UI_RAID_CLEAR");
            }

            //  (RevealAt = open + RaidRewardPresentation.LegionLeadMs = 480 + 400 + 400 + 400)
            rewardUiWindow.alpha = history ? 1 : Mathf.Clamp01(age / .48f);

            for (int g = 0; g < rewardUiLegionGroups.Length; g++)
            {
                if (rewardUiLegionGroups[g] != null)
                {
                    rewardUiLegionGroups[g].alpha = history ? 1 : Mathf.Clamp01((age - .48f - g * .4f) / .4f);
                }
            }

            if (!rewardUiTitleStarted && (history || age >= .48f))
            {
                rewardUiTitleStarted = true;

                foreach (var a in rewardUiTitleAnis)
                {
                    a.Play(history ? now - 10 : now);
                }
            }

            if (!history && Rewards.RevealAt < 0)
            {
                return;
            }

            int row = 0;

            foreach (var m in rewardUiMembers)
            {
                foreach (var g in m.Rows)
                {
                    float start = Rewards.RevealAt + row * RewardUiLegionRowSec;
                    g.alpha = history ? 1 : Mathf.Clamp01((now - start) / RewardUiLegionRowSec);
                    row++;
                }

                if (!m.Shown && (history || now >= Rewards.RevealAt + row * RewardUiLegionRowSec))
                {
                    m.Shown = true;

                    if (Rewards.Revealed.Add(m.Entry.Slot))
                    {
                        FlowRecord("ResultCardRevealed slot=" + m.Entry.Slot + " age=" + age.ToString(
                            "F3",
                            System.Globalization.CultureInfo.InvariantCulture) + " ui=ugui-legion");
                    }
                }
            }
        }

        // The end of the reveal (auto return counts from here; CaptureSavedRaidReward waits for it).
        float UiRewardFinishedAt()
        {
            int count = Rewards.Packet != null ? Rewards.Packet.Entries.Count : 0;

            if (RewardUiKindOf(Rewards.ContentId) == RewardUiKind.Legion)
            {
                int rows = rewardUiMembers.Sum(m => m.Rows.Count);
                return Rewards.RevealAt + rows * RewardUiLegionRowSec + RewardUiLegionTailSec;
            }

            var last = rewardUiMembers.Count > 0 ? rewardUiMembers[rewardUiMembers.Count - 1].Card : null;
            return Rewards.RevealAt + RaidRewardPresentation.CardMs / 1000f * Mathf.Max(0, count - 1)
                + (last != null ? last.Data.LengthMs / 1000f : RaidRewardPresentation.CardMs / 1000f);
        }

        void TickUiRewardFooter(S_RaidRewards packet)
        {
            bool pending = packet.Status == "Pending", history = packet.Status == "History";
            float now = Time.realtimeSinceStartup;
            bool finished = !pending && Rewards.RevealAt >= 0 && now >= RewardFinishedAt;

            if (rewardUiStatusText != null)
            {
                string text = pending
                    ? "보상 저장 중… 잠시만 기다려 주세요."
                    : history
                        ? "저장된 최근 보상 기록"
                        : finished
                            ? "마을 복귀까지 " + Mathf.CeilToInt(Mathf.Max(0, RaidRewardPresentation.ReturnHoldMs / 1000f - (now - RewardFinishedAt))) + "초"
                            : "";

                if (rewardUiPreview)
                {
                    text = "UI 미리보기 · 가상 데이터 · 실제 보상 지급 없음";
                }

                if (rewardUiStatusText.text != text)
                {
                    rewardUiStatusText.text = text;
                }
            }

            bool button = !pending && (history || rewardUiPreview || finished);

            if (rewardUiButton != null && rewardUiButton.gameObject.activeSelf != button)
            {
                rewardUiButton.gameObject.SetActive(button);

                if (rewardUiButton.Label != null)
                {
                    rewardUiButton.Label.text = history || rewardUiPreview ? "확인" : "마을로";
                }
            }
        }

        // ---------- sound ----------

        // Original sound tag -> UiReward/Sounds/<tag lower case>.ogg (import_reward_sounds.py copied the files by their audio.xml name).
        void UiRewardSound(string tag)
        {
            if (string.IsNullOrEmpty(tag) || audioManager == null || Rewards.Packet == null || Rewards.Packet.Status == "History")
            {
                return;
            }

            var clip = audioManager.LoadResourceSound("UiReward/Sounds/" + tag.ToLowerInvariant());

            if (clip == null)
            {
                return;
            }

            if (rewardUiVoice == null)
            {
                rewardUiVoice = audioManager.CreateSource();
                rewardUiVoice.playOnAwake = false;
                rewardUiVoice.spatialBlend = 0;
            }

            rewardUiVoice.PlayOneShot(clip, .6f);
        }
    }
}
