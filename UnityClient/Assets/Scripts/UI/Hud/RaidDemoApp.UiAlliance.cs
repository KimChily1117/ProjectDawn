using System.Collections.Generic;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-06 4.9 cleanup (user: "지금 정리"): the 12p raid progress panel. The IMGUI box ("공격대 진행 · 12명" / "공격대 전체 토벌 완료"
    //  title, "▶ 1파티 (4)  P1 · HP x%" lines, the Bakal "공유 HP" lines) is replaced by the original raid party status window
    //  ui/raid/anton/game_navigation/raidpartystatus/raidpartystatus_party.xui (Resources/UiAlliance, Tools/xui_groups_alliance.py) on the
    //  Hud layer: one 144 x 35 slot per party (Party_01..05), its board = RaidPartyStatus.img #(party number) (#1..#20 are the numbered
    //  boards), Icon #22 (the boss mark, xui default), HP01 #25 + gauge #28 (94 x 12) = that party's boss HP, HP01_Per_01 = the percent
    //  in the xui's own "100%" form. Shown only what the original slot shows:
    //   - Coin (Current / Bar / Max = revive coins) hidden: this raid has no per-party coin count.
    //   - HP02 / HP03 (split gauges for 2 / 3 bosses at once) hidden: one boss per party room.
    //   - Base (#35, the bottom skill row), VoiceChat, SelectLoop / SelectSlot (ANIs not imported) skipped.
    //   - own party = Over #32 (LINEARDODGE) -- ESTIMATED (Over is the window's hover / select highlight; the engine's own-party mark NOT FOUND).
    //   - Empty parties: slot hidden; Cleared: gauge 0 %; Preparing: the reported HP (100 % before the fight).
    //   - The Bakal shared HP pools: no slot in this window; the boss HP bar already shows the shared pool (RaidAllianceSession.ShareReport).
    //  Place: POPUPWINDOW HAlign LEFT, AnchorType 0, AlignOffset 0,0 = engine-placed (NOT FOUND); here at the old panel's place on the
    //  right-aligned 800 x 600 main board (622,232): under the raid buff window and its 후퇴 button (at 66 it covered them, 12p
    //  capture ui49g-12p960-223803) -- ESTIMATED.
    public sealed partial class RaidDemoApp
    {
        const string UaXui = "ui/raid/anton/game_navigation/raidpartystatus/raidpartystatus_party.xui";
        const string UaImg = "interface2/raid/anton/game_navigation/raidpartystatus/raidpartystatus.img#";
        const int UaSlots = 5;
        static readonly HashSet<string> UaSkip = new HashSet<string>
        {
            "Coin",
            "HP02",
            "HP03",
            "Base",
            "VoiceChat",
            "SelectLoop",
            "SelectSlot"
        };
        UiAtlas uaAtlas;
        RectTransform uaRoot;
        int uaStamp = -100;
        readonly RectTransform[] uaSlot = new RectTransform[UaSlots];
        readonly Image[] uaBoard = new Image[UaSlots], uaGauge = new Image[UaSlots];
        readonly Text[] uaPer = new Text[UaSlots];
        readonly RectTransform[] uaOver = new RectTransform[UaSlots];
        readonly int[] uaBoardShown = { -1, -1, -1, -1, -1 }, uaPerShown = { -1, -1, -1, -1, -1 };

        void BuildUaPanel()
        {
            if (uaAtlas == null)
            {
                uaAtlas = UiAtlas.Load("UiAlliance/uialliance");
            }

            if (uaAtlas == null || urF == null || urRoot == null)
            {
                return;
            }

            var L = uaAtlas.Layout(UaXui);

            if (L == null)
            {
                return;
            }

            var f = new UiFactory(urF.Ui, uaAtlas);
            var board = f.Node(urRoot, "raid party status (raidpartystatus_party.xui)", 0, 0, 800, 600);
            board.anchorMin = board.anchorMax = board.pivot = new Vector2(1, 1);
            board.anchoredPosition = Vector2.zero;
            uaRoot = f.Node(board, "RaidPartyStatus_Party", 622, 232, 162, 246);
            var v = XuiBuilder.Build(f, L, uaRoot, -1, UaSkip);

            for (int i = 0; i < UaSlots; i++)
            {
                string slot = "Party_0" + (i + 1);
                uaSlot[i] = v.Rect(slot);
                uaBoard[i] = v.Image(slot);
                uaGauge[i] = v.Image(slot + "/HP01/HP01_Gauge_01");

                if (uaGauge[i] != null)
                {
                    uaGauge[i].type = Image.Type.Filled;
                    uaGauge[i].fillMethod = Image.FillMethod.Horizontal;
                    uaGauge[i].fillOrigin = 0;
                }

                uaPer[i] = v.Text(slot + "/HP01/HP01_Per_01");
                uaOver[i] = v.Rect(slot + "/Over");

                if (uaSlot[i] != null)
                {
                    uaSlot[i].gameObject.SetActive(false);
                }
            }

            UhShow(uaRoot.parent, false);
        }

        // per frame from UpdateUrHud: the slots follow the server's RaidAlliance (stamped by DrawAllianceProgressHud on Repaint)
        bool UpdateUaPanel()
        {
            if (uaRoot == null)
            {
                return false;
            }

            var alliance = net != null && net.IsDawn ? net.Dawn.Alliance : null;
            bool on = UhFresh(uaStamp) && alliance != null && alliance.TotalPlayers > 4;
            UhShow(uaRoot.parent, on);

            if (!on)
            {
                return false;
            }

            int row = 0;

            for (int i = 0; i < UaSlots; i++)
            {
                Google.Protobuf.Protocol.RaidAllianceParty party = null;

                for (int k = row; k < alliance.Parties.Count && party == null; k++)
                {
                    row = k + 1;

                    if (alliance.Parties[k].Status != "Empty")
                    {
                        party = alliance.Parties[k];
                    }
                }

                if (uaSlot[i] == null)
                {
                    continue;
                }

                UhShow(uaSlot[i], party != null);

                if (party == null)
                {
                    continue;
                }

                int number = Mathf.Clamp(party.Index + 1, 1, 20);

                if (uaBoardShown[i] != number && uaBoard[i] != null)
                {
                    uaBoardShown[i] = number;
                    uaBoard[i].sprite = uaAtlas.Sprite(UaImg + number);
                }

                int permille = party.Status == "Cleared" ? 0 : Mathf.Clamp(party.BossHpPermille, 0, 1000);

                // 2026-12-06 (coordinator item b): the server reports the LAST boss's HP from the party's simulation even when the party is
                //  not in a boss battlefield (server log: stage 0 phase 2, bossHp 0 / 38861640 at loc -2 = Anima down, the party walking on),
                //  so a party between bosses read 0 %. Nabel: a party that is not standing on a boss battlefield shows the full gauge (no boss
                //  engaged) -- READING: the original's value in that state is NOT FOUND; Cleared stays 0.
                if (sim != null && sim.IsNabel && party.Status != "Cleared")
                {
                    int f = party.BoardCell > 0 ? RaidSimulation.NabelFieldAtCell(party.BoardCell - 1) : -1;

                    if (f < 0 || !RaidSimulation.NabelFieldIsBoss(f))
                    {
                        permille = 1000;
                    }
                }

                if (uaGauge[i] != null && Mathf.Abs(uaGauge[i].fillAmount - permille / 1000f) > .0005f)
                {
                    uaGauge[i].fillAmount = permille / 1000f;
                }

                int pct = permille <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(permille / 10f));

                if (uaPerShown[i] != pct && uaPer[i] != null)
                {
                    uaPerShown[i] = pct;
                    uaPer[i].text = pct + "%";
                }

                UhShow(uaOver[i], net.Dawn.AllianceParty == party.Index);
            }

            return true;
        }
    }
}
