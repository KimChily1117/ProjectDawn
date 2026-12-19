using System;
using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.App;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-17 깨어난 숲 (극): 후퇴 and the continued run (user: "마을로 돌아가면 2페를 이어할수있도록 후퇴버튼").
    //  Original rule (contents/system/legionsystem/legionsystem.cos, ForestOfAwakeningHard): each phase is its own dungeon
    //  (100004079 / 100004080 / 100003877), [dungeon retry count] -1 = no limit, [no giveup panalty]. The server remembers the reached phase
    //  (Server ForestProgress) and asks at the next departure (S_CreateRoom ResponseCode 4).
    //  - 후퇴 button: minimapdungeon.xui btn_back (the Nabel raid's original button art, 38 x 18) at the top right. Where the original puts it
    //    in this dungeon is 미확인 (PROJECT PLACEMENT).
    //  - Popups: ui/raid/common/confirmwindow.xui, as the Esc menu's. Retreat text = <FOA_Hard_Leave_Confirm_Msg>; the continue question has no
    //    original string (project text).
    public sealed partial class RaidDemoApp
    {
        const string ForestBackArt = "contents/2025/artificialgodraid/ui/navigation/minimap.kor.img#";
        RectTransform forestBackRoot;
        GameObject forestAsk;
        Text forestAskText;
        UiButton forestAskOk, forestAskNo;
        Func<bool> forestAskValid;
        int forestStart; // the answer for the next C_CreateRoom: 0 = let the server ask

        bool ForestRetreatWanted => SmInRaid && inGame && sim != null && sim.IsErgon && sim.Mode == EncounterMode.Fighting;

        void BuildForestRetreat()
        {
            if (nmAtlas == null)
            {
                nmAtlas = UiAtlas.Load("UiNabel/uinabel");
            }

            if (nmAtlas == null)
            {
                return;
            }

            var f = new UiFactory(uhF.Ui, nmAtlas);
            forestBackRoot = f.Node(uhRoot, "Ergon retreat (minimapdungeon.xui btn_back)", 0, 0, 38, 18);
            forestBackRoot.anchorMin = forestBackRoot.anchorMax = forestBackRoot.pivot = new Vector2(1, 1);
            forestBackRoot.anchoredPosition = new Vector2(-14, -8);
            var b = f.Button(forestBackRoot, "btn_back", 0, 0, 38, 18, ForestBackArt + 1, ForestBackArt + 2, ForestBackArt + 3, ForestBackArt + 4, Vector2.zero);
            var label = f.Text(forestBackRoot, "후퇴", 0, 0, 38, 18, 11, new Color32(255, 228, 206, 255), false, 1);
            label.text = "후퇴";
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            b.Clicked = () =>
            {
                if (!ChatBlocksInput && ForestRetreatWanted)
                {
                    ForestAsk("던전에서 후퇴하시겠습니까?", "확인", "닫기", () => ForestRetreatWanted, ForestRetreat, null);
                }
            };
        }

        // Per frame with the HUD (RaidDemoApp.UiHud.cs)
        void UpdateForestRetreat(bool hud)
        {
            bool on = hud && ForestRetreatWanted;

            if (on && forestBackRoot == null)
            {
                BuildForestRetreat();
            }

            UhShow(forestBackRoot, on);
        }

        void ForestRetreat()
        {
            FlowRecord("ForestRetreat phase=" + sim.ErgonPhaseNow);
            net.Dawn.SendFlow(new C_RaidLeave { Encounter = net.Dawn.Client.Start.Encounter });
            pauseMenu = false;
        }

        // S_CreateRoom ResponseCode 4: nothing is queued, the player is back in town and chooses.
        void ForestContinueAsked(S_CreateRoom room, bool squad)
        {
            FlowRecord("ForestContinueAsked phase=" + room.ForestPhase + " size=" + room.PartySize);

            if (flowAuto && !ForestRetreatQa)
            {
                ForestDepart(Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-forest-continue") >= 0 ? 2 : 3, squad);
                return;
            }

            ForestAsk(room.ForestPhase + "페이즈까지 진행한 기록이 있습니다.\n" + room.ForestPhase + "페이즈부터 이어서 하시겠습니까?", "이어하기", "처음부터",
                () => AtTown && !channelOpen, () => ForestDepart(2, squad), () => ForestDepart(3, squad));
        }

        void ForestDepart(int start, bool squad)
        {
            forestStart = start;

            if (squad)
            {
                FlowMatchSquad();
            }
            else
            {
                FlowMatch();
            }

            forestStart = 0;
        }

        bool ForestAskEscape()
        {
            if (forestAsk == null || !forestAsk.activeSelf)
            {
                return false;
            }

            forestAsk.SetActive(false);
            return true;
        }

        void UpdateForestAsk()
        {
            if (forestAsk != null && forestAsk.activeSelf && !forestAskValid())
            {
                forestAsk.SetActive(false);
            }
        }

        // no = null: the second button only closes. The cross and Esc always only close.
        void ForestAsk(string text, string okLabel, string noLabel, Func<bool> valid, Action ok, Action no)
        {
            if (forestAsk == null && !BuildForestAsk())
            {
                return;
            }

            EnsureUwTick();
            forestAskValid = valid;
            forestAskText.text = text;
            ForestAskButton(forestAskOk, okLabel, ok);
            ForestAskButton(forestAskNo, noLabel, no);
            forestAsk.SetActive(true);
            forestAsk.transform.SetAsLastSibling();
        }

        void ForestAskButton(UiButton b, string label, Action run)
        {
            if (b.Label != null)
            {
                b.Label.text = label;
            }

            b.Clicked = () =>
            {
                forestAsk.SetActive(false);

                if (forestAskValid())
                {
                    run?.Invoke();
                }
            };
        }

        bool BuildForestAsk()
        {
            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (smAtlas == null)
            {
                smAtlas = UiAtlas.Load("UiMenu/uimenu");
            }

            var layout = smAtlas != null ? smAtlas.Layout("ui/raid/common/confirmwindow.xui") : null;

            if (layout == null)
            {
                Debug.LogError("[UI_LAYER] forest confirm layout missing (Tools/ImportXuiUi.py menu)");
                return false;
            }

            ui.EnsureEventSystem();
            var f = new UiFactory(ui, smAtlas);
            var go = new GameObject("forest confirm (raid/common/confirmwindow.xui)", typeof(RectTransform));
            var root = (RectTransform)go.transform;
            root.SetParent(ui.Root(UiLayer.Top), false);
            UhStretch(root);
            float w = layout.Nodes[0].w, h = layout.Nodes[0].h, cw = w + 12, ch = h + 32;
            var win = f.Node(root, "ConfirmWindow", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, .5f);
            win.anchoredPosition = Vector2.zero;
            UiChrome(f, win, cw, ch, layout.Attr(0, "TitleString", "알림"), () => go.SetActive(false));
            var body = f.Node(win, "body", 6, 26, w, h);
            var view = XuiBuilder.Build(f, layout, body, -1, new HashSet<string> { "CONFIRM_EDIT" });
            int back = layout.Find("background"), message = layout.Find("message"), ok = layout.Find("OK_BUTTON"), no = layout.Find("okCancel_cancel");
            forestAskText = f.Text(view.Rects[back], "message", 0, 0, layout.Nodes[message].w, layout.Nodes[message].h, 11,
                layout.AttrColor(message, "TextColor", new Color32(214, 197, 146, 255)), false, 1);
            forestAskText.alignment = TextAnchor.MiddleCenter;
            forestAskText.horizontalOverflow = HorizontalWrapMode.Wrap;
            view.Rects[ok].anchoredPosition = new Vector2(54, -112); // as the Esc menu's popup (BuildUiSmConfirm)
            view.Rects[no].anchoredPosition = new Vector2(115, -112);
            forestAskOk = view.Buttons[ok];
            forestAskNo = view.Buttons[no];
            go.SetActive(false);
            ui.Adopt(go, UiLayer.Top);
            forestAsk = go;
            return true;
        }
    }
}
