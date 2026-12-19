using System;
using System.Collections.Generic;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.UI;
namespace DnfRaidDemo
{
    // 2026-12-06 12-player alliance part B: Nabel 꿈의 간섭 (server GameRoom_Interfere.cs, Docs/architecture/alliance-12p-20261206.md 3).
    //  - S_RaidInterfere "Confirm": the original question <9::ArtificialGod_Interfere_Confirm> with the target dungeon's remaining battle
    //    time (%02d:%02d, counting down here) in the raid confirm popup ui/raid/common/confirmwindow.xui (the same uGUI build as the Esc
    //    menu's confirm, RaidDemoApp.SystemMenu.cs; atlas UiMenu/uimenu). 확인 = C_RaidInterfere 2, 닫기 / Esc = 3. The server drops an
    //    unanswered window after 10 s (RaidAllianceSession.ConfirmTimeoutMs, project value); the popup closes with it.
    //  - "Moving" / "Returning": the seat move's S_SceneMove follows (flow row I: Raid -> RaidLoading), then S_RaidStart{Resumed}.
    //  - Refusals (NotActive, Busy, Full, ...) have no original strings found yet: recorded in the flow audit only, nothing self-made shown.
    //  - The original entry trigger (choosing another party's area on the battlefield board) is not built: the board here shows this
    //    party's nine fields only. QA: PROJECT_DAWN_QA_INTERFERE=<party 1..3> makes the leader request it once when the entry unlocks.
    public sealed partial class RaidDemoApp
    {
        S_RaidInterfere ifConfirm;
        float ifConfirmUntil, ifConfirmAt;
        UiFactory ifF;
        GameObject ifRoot;
        Text ifMessage;
        UiButton ifOk;
        bool ifBuildFailed;
        // <party 1..3>, or "any" (= 9): the first party whose 꿈의 간섭 runs asks for the lowest-index other party that is fighting on the board
        static readonly int QaInterfereParty = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_INTERFERE") == "any"
            ? 9
            : int.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_INTERFERE"), out int qi) && qi >= 1 && qi <= 3 ? qi - 1 : -1;
        bool ifQaSent;
        const float IfConfirmSeconds = 10f;

        void InterferePacket(S_RaidInterfere p)
        {
            FlowRecord("Interfere " + p.Status + " party=" + p.TargetParty + " remaining=" + p.RemainingSeconds);

            if (p.Status == "Confirm")
            {
                ifConfirm = p.Clone();
                ifConfirmAt = Time.realtimeSinceStartup;
                ifConfirmUntil = ifConfirmAt + IfConfirmSeconds;
                EnsureUwTick();

                if (dawnAuto)
                {
                    if (QaInterfereParty >= 0)
                    {
                        ifQaAcceptAt = Time.realtimeSinceStartup + 2f;
                    }
                    else
                    {
                        InterfereAnswer(true);
                    }
                } // QA: the leader accepts (after the capture when the interfere QA runs)
            }
            else
            {
                ifConfirm = null;
            }
        }

        // the alliance party standing on a battlefield's board cell and fighting there (original mode: the field's holder)
        int InterfereHolderOfField(int field)
        {
            var al = BoardAlliance();

            if (al == null || field < 0)
            {
                return -1;
            }

            int cell = RaidSimulation.NabelCellOfField(field), own = net.Dawn.AllianceParty;

            foreach (var p in al.Parties)
            {
                if (p.Index != own && p.BoardCell - 1 == cell && p.Status == "Fighting")
                {
                    return p.Index;
                }
            }

            return -1;
        }

        void InterfereRequest(int party)
        {
            if (!net.IsDawn || net.Dawn.Client.Start == null)
            {
                return;
            }

            FlowRecord("InterfereRequest party=" + party);
            net.Dawn.SendFlow(new C_RaidInterfere { Action = 1, TargetParty = party });
        }

        void InterfereAnswer(bool accept)
        {
            if (ifConfirm == null)
            {
                return;
            }

            FlowRecord("InterfereAnswer " + (accept ? "accept" : "decline"));
            ifConfirm = null;

            if (net.IsDawn)
            {
                net.Dawn.SendFlow(new C_RaidInterfere { Action = accept ? 2 : 3, TargetParty = -1 });
            }
        }
        // QA only (default OFF): one request when this room's finalized state unlocks the entry (꿈의 간섭 running, user decision 5).
        //  2026-12-06 Phase B: the request goes through the board (opened, captured, the target party's slot "clicked" through the same
        //  BoardInterfereClick path); PROJECT_DAWN_QA_INTERFERE_FROM=<party 1..3> limits the requesting party; the guest returns home
        //  (action 3) after PROJECT_DAWN_QA_INTERFERE_STAY seconds (default 45). Captures (host slot of each room): interfere-buff-on,
        //  interfere-board, interfere-confirm, interfere-guest, interfere-split, interfere-home.
        static readonly int QaInterfereFrom = int.TryParse(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_INTERFERE_FROM"), out int qf)
            && qf >= 1
            && qf <= 3
            ? qf - 1
            : -1;
        static readonly float QaInterfereStay = float.TryParse(
            Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_INTERFERE_STAY"),
            out float qs)
            && qs > 0
            ? qs
            : 45f;
        float ifQaAcceptAt, ifQaBoardAt, ifQaGuestSince = -1, ifQaHomeAt = -1;
        int ifQaShots;
        bool ifQaWasGuest, ifQaReturnSent;

        void IfQaShot(int bit, string name, string why)
        {
            if ((ifQaShots & bit) != 0)
            {
                return;
            }

            ifQaShots |= bit;
            Capture(name);
            Debug.Log("[INTERFERE_QA_CAPTURE] " + name + " " + why + " tick=" + (sim != null
                ? sim.TickIndex
                : -1) + " party=" + net.Dawn.AllianceParty + " slot=" + net.LocalPlayerId);
        }

        void UpdateInterfereQa()
        {
            if (QaInterfereParty < 0 || sim == null || !sim.InterfereRoster || !net.IsDawn)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;

            if (ifQaBlockAt > 0 && now >= ifQaBlockAt)
            {
                IfQaShot(
                    64,
                    "interfere-blocked.png",
                    "field=" + ifQaBlockField + " stillCamp=" + sim.NabelInCamp + " heldByOthers=" + sim.NabelFieldsHeldByOthers);
                ifQaBlockAt = 0;
                ifQaBoardCloseAt = now + .5f;
            }

            if (ifQaBoardCloseAt > 0 && now >= ifQaBoardCloseAt)
            {
                ifQaBoardCloseAt = 0;
                nabelBoardOpen = false;
            } // the capture is taken at the end of the frame: close the board later
            if (ifConfirm != null && ifQaAcceptAt > 0)
            {
                if (now >= ifQaAcceptAt - .8f)
                {
                    IfQaShot(4, "interfere-confirm.png", "remaining=" + ifConfirm.RemainingSeconds);
                }

                if (now >= ifQaAcceptAt)
                {
                    ifQaAcceptAt = 0;
                    InterfereAnswer(true);
                }
            }

            UpdateInterfereQaOriginal(now);
            int own = net.Dawn.AllianceParty;
            bool guest = sim.PartyOfSlot(net.LocalPlayerId) != sim.InterfereOwnerParty;

            if (guest)
            {
                if (ifQaGuestSince < 0)
                {
                    ifQaGuestSince = now;
                }

                ifQaWasGuest = true;

                if (now - ifQaGuestSince > 6f && sim.Mode == EncounterMode.Fighting)
                {
                    IfQaShot(
                        8,
                        "interfere-guest.png",
                        "host party=" + sim.InterfereOwnerParty + " present=" + string.Join(",", sim.PresentParties));
                }

                if (!ifQaReturnSent && now - ifQaGuestSince > QaInterfereStay)
                {
                    ifQaReturnSent = true;
                    FlowRecord("InterfereQaReturn");
                    net.Dawn.SendFlow(new C_RaidInterfere { Action = 3, TargetParty = -1 });
                }
            }
            else if (ifQaWasGuest)
            {
                if (ifQaHomeAt < 0)
                {
                    ifQaHomeAt = now + 4f;
                }

                if (now >= ifQaHomeAt)
                {
                    IfQaShot(16, "interfere-home.png", "back in party " + sim.InterfereOwnerParty);
                }
            }

            if (sim.GuestPartyMask != 0 && net.LocalPlayerId == 0 && InterfereSplitVisible())
            {
                IfQaShot(32, "interfere-split.png", InterfereSplitWhat());
            }

            if (ifQaSent || QaInterfereParty == own || (QaInterfereFrom >= 0 && QaInterfereFrom != own) || guest)
            {
                return;
            }

            if (!sim.InterfereUnlocked(true))
            {
                return;
            }

            int target = QaInterfereParty;

            if (target == 9)
            {
                target = -1;
                var al = BoardAlliance();

                if (al != null)
                {
                    foreach (var p in al.Parties)
                    {
                        if (p.Index != own && p.Status == "Fighting" && p.BoardCell > 0 && (target < 0 || p.Index < target))
                        {
                            target = p.Index;
                        }
                    }
                }

                if (target < 0)
                {
                    return;
                }
            }

            IfQaShot(1, "interfere-buff-on.png", "until=" + sim.RaidBuffInterfereUntilTick + " target=" + target);

            if (ifQaBoardAt <= 0)
            {
                ifQaBoardAt = now + 1.5f;
                nabelBoardOpen = true;
                return;
            }

            if (now < ifQaBoardAt)
            {
                return;
            }

            IfQaShot(2, "interfere-board.png", "target party=" + target);
            ifQaSent = true;
            ifQaBoardCloseAt = now + .5f;
            var alliance = BoardAlliance();
            int cell = -1;

            if (alliance != null)
            {
                foreach (var p in alliance.Parties)
                {
                    if (p.Index == target)
                    {
                        cell = p.BoardCell - 1;
                    }
                }
            }

            if (sim.NabelShareOn)
            {
                FlowRecord("InterfereQaOriginal target=" + target + " cell=" + cell);
                return;
            } // original mode: the bot's board travel takes the held field's gate room (NabelQaNextBossField), the gate asks
            if (alliance != null && cell >= 0 && BoardInterfereClick(alliance, cell))
            {
                return; // the board's own path
            }

            FlowRecord("InterfereQaDirect cell=" + cell);
            InterfereRequest(target);
        }
        // 2026-12-07 original mode (default) QA frames: interfere-gate (the held field's gate room, no mobs), interfere-confirm (above, the window
        //  the gate asks), interfere-glitch (Glitch_Bg_00 0.4 s into the own boss room), interfere-boss (8 s into the own boss room: own pattern
        //  timeline, shared HP), interfere-kill (the shared kill / victory: 0.8 s after it, every room's host slot).
        float ifQaNoBoardSince = -1, ifQaApproachSince = -1, ifQaBossSince = -1, ifQaEndSince = -1, ifQaVsAt = -1;
        bool IfQaHoldGate => QaInterfereParty >= 0 && dawnAuto && (ifQaShots & 2048) == 0; // QA: the gate asks only after interfere-vs.png
        void UpdateInterfereQaOriginal(float now)
        {
            if (!sim.NabelShareOn)
            {
                return;
            }

            if (nabelBoardOpen)
            {
                ifQaNoBoardSince = -1;
            }
            else if (ifQaNoBoardSince < 0)
            {
                ifQaNoBoardSince = now; // the uGUI board / board bot lag a frame: the gate frame waits for 0.5 s without it
            }

            if (sim.NabelInInterfereApproach)
            {
                if (ifQaApproachSince < 0)
                {
                    ifQaApproachSince = now;

                    if ((ifQaShots & 128) == 0)
                    {
                        nabelBoardOpen = false;
                    }
                }

                if (now - ifQaApproachSince > .6f
                    && (ifQaNoBoardSince >= 0 && now - ifQaNoBoardSince > .5f || now - ifQaApproachSince > 3f))
                {
                    IfQaShot(
                        128,
                        "interfere-gate.png",
                        "field=" + sim.NabelLocation + " holder=" + InterfereHolderOfField(sim.NabelLocation) + " mobs=" + sim.NabelObjectives.FindAll(o => o.Active
                            && o.Kind == NabelObjectiveKind.CorridorMob).Count);
                }
            }
            else
            {
                ifQaApproachSince = -1;
            }

            // the board with both parties on the held cell (slot marks + the boss row's battle_party marks), before the gate is asked
            if (sim.NabelInInterfereApproach && (ifQaShots & 128) != 0 && (ifQaShots & 2048) == 0)
            {
                if (ifQaVsAt < 0)
                {
                    ifQaVsAt = now + .9f;
                    nabelBoardOpen = true;
                }
                else if (now >= ifQaVsAt)
                {
                    IfQaShot(
                        2048,
                        "interfere-vs.png",
                        "cell=" + RaidSimulation.NabelCellOfField(sim.NabelLocation) + " holder=" + InterfereHolderOfField(sim.NabelLocation));
                    ifQaBoardCloseAt = now + .4f;
                }
            }

            float g = Time.realtimeSinceStartup - ifGlitchAt;

            if (g >= .4f && g < InterfereGlitchSeconds)
            {
                IfQaShot(256, "interfere-glitch.png", "t=" + g.ToString("0.00"));
            }

            if (sim.NabelEnteredWithInterfere && sim.Mode == EncounterMode.Fighting)
            {
                if (ifQaBossSince < 0)
                {
                    ifQaBossSince = now;
                }

                if (now - ifQaBossSince > 8f)
                {
                    IfQaShot(
                        512,
                        "interfere-boss.png",
                        "stage=" + sim.NabelStage + " phase=" + sim.NabelBossPhase + " hp=" + sim.Boss.Hp.ToString("0") + "/" + sim.Boss.MaxHp.ToString("0") + " sharedLeftPpm=" + (sim.NabelShareMonsterHere >= 0
                            ? sim.NabelSharedLeftPpm(sim.NabelShareMonsterHere)
                            : -1) + " pattern=" + sim.Boss.PatternName);
                }
            }

            bool end = sim.Mode == EncounterMode.Victory
                || ifQaBossSince >= 0 && (sim.NabelBossRoomCleared || sim.Events.Exists(e => e.Kind == "NabelSharedKill")); // after the own boss room only
            if (end && net.LocalPlayerId == 0)
            {
                if (ifQaEndSince < 0)
                {
                    ifQaEndSince = now;
                }

                if (now - ifQaEndSince > .8f)
                {
                    IfQaShot(
                        1024,
                        "interfere-kill.png",
                        "mode=" + sim.Mode + " party=" + net.Dawn.AllianceParty + " loc=" + sim.NabelLocation + " cleared=" + sim.NabelFieldCleared(Mathf.Max(
                            0,
                            sim.NabelLocation)));
                }
            }
        }

        // QA only: with PROJECT_DAWN_QA_INTERFERE set, the auto bot keeps the raid-wide 꿈의 간섭 charge until a target party is fighting on the board
        //  (the rooms run at their own pace; spent earlier, the buff ran out before anyone could be entered). Without the switch: always true.
        bool InterfereQaTargetReady()
        {
            if (QaInterfereParty < 0)
            {
                return true;
            }

            if (!net.IsDawn)
            {
                return false;
            }

            EnsureUwTick(); // UpdateInterfereQa runs on the uGUI late tick, which otherwise starts only with a window / a confirm
            int own = net.Dawn.AllianceParty;
            var al = BoardAlliance();

            if (al == null)
            {
                return false;
            }

            foreach (var p in al.Parties)
            {
                if (p.Index != own && p.Status == "Fighting" && p.BoardCell > 0 && (QaInterfereParty == 9 || p.Index == QaInterfereParty))
                {
                    return true;
                }
            }

            return false;
        }
        // QA only (interfere QA on): before 꿈의 간섭 the real party tries ONE board move into a battlefield another party holds (option 1: refused,
        //  log-only) and the board is captured (interfere-blocked.png). -2 = keep waiting in the camp (up to 40 s) until some field is held,
        //  -1 = nothing to try (the normal pick), >= 0 = the held field to try.
        bool ifQaBlockTried;
        float ifQaBoardCloseAt, ifQaBlockAt, ifQaCampSince = -1;
        int ifQaBlockField = -1;

        int QaBlockedTravelTarget()
        {
            if (QaInterfereParty < 0
                || ifQaBlockTried
                || !net.IsDawn
                || !sim.InterfereRoster
                || !sim.NabelInCamp
                || sim.RaidBuffInterfereActive)
            {
                return -1;
            }

            float now = Time.realtimeSinceStartup;

            if (ifQaCampSince < 0)
            {
                ifQaCampSince = now;
            }

            for (int f = 0; f < RaidSimulation.NabelFieldCount; f++)
            {
                if (sim.NabelFieldHeldByOther(f) && sim.NabelFieldOpen(f))
                {
                    ifQaBlockTried = true;
                    ifQaBlockField = f;
                    ifQaBlockAt = now + 1.2f;
                    nabelBoardOpen = true;
                    EnsureUwTick();
                    FlowRecord("InterfereQaBlockedTry field=" + f + " held=" + sim.NabelFieldsHeldByOthers);
                    return f;
                }
            }

            if (now - ifQaCampSince < 40f)
            {
                return -2;
            }

            ifQaBlockTried = true;
            FlowRecord("InterfereQaBlockedTry none held");
            return -1;
        }

        // a per-party split object of user decisions (2) is on the field (guest copy present)
        bool InterfereSplitVisible()
        {
            for (int b = 0; b + RaidSimulation.NabelM2Rec <= sim.NabelM2Obj.Count; b += RaidSimulation.NabelM2Rec)
            {
                if (sim.NabelM2Obj[b] == 2 && (int)sim.NabelM2Obj[b + 24] != sim.InterfereOwnerParty)
                {
                    return true;
                }
            }

            foreach (var o in sim.NabelObjectives)
            {
                if (o.Active && o.Kind == NabelObjectiveKind.AnimaSplitPickup && o.Variant > 0)
                {
                    return true;
                }
            }

            for (int q = 0; q < 3; q++)
            {
                if (q != sim.InterfereOwnerParty && (sim.GuestPartyMask >> q & 1) != 0 && (sim.TcSeatOf(q) > 0 || sim.SdSeatOf(q) >= 0))
                {
                    return true;
                }
            }

            for (int s = 4; s < sim.Players.Count; s++)
            {
                var r = sim.H2BarRec(s, out int o);

                if (r != null && r[o] > 0)
                {
                    return true;
                }
            }

            return false;
        }

        string InterfereSplitWhat() => "m2=" + sim.NabelM2Active + " tc=" + sim.TcSeatOf(0) + "/" + sim.TcSeatOf(1) + "/" + sim.TcSeatOf(2) + " sd=" + sim.SdSeatOf(0) + "/" + sim.SdSeatOf(1) + "/" + sim.SdSeatOf(2) + " mech=" + sim.NabelMechanicKind;

        // party card / minimap mark -> seat: the local player's own party in slot order (twelve-seat Nabel room); the card index otherwise
        int PartyCardSlot(int card, int localId)
        {
            if (sim == null || !sim.InterfereRoster)
            {
                return card;
            }

            int party = sim.PartyOfSlot(localId >= 0 ? localId : 0), k = 0;

            for (int i = 0; i < sim.Players.Count; i++)
            {
                if (sim.PartyOfSlot(i) == party)
                {
                    if (k == card)
                    {
                        return i;
                    }

                    k++;
                }
            }

            return -1;
        }

        bool InterfereEscape()
        {
            if (ifConfirm == null)
            {
                return false;
            }

            InterfereAnswer(false);
            return true;
        }

        // ---- uGUI confirm (UpdateUiMenuWindows) ----
        void UpdateUiInterfere()
        {
            UpdateInterfereQa();
            bool want = ifConfirm != null && Time.realtimeSinceStartup < ifConfirmUntil;

            if (ifConfirm != null && !want)
            {
                FlowRecord("InterfereConfirmLapsed");
                ifConfirm = null;
            }

            if (!want)
            {
                if (ifRoot != null && ifRoot.activeSelf)
                {
                    ifRoot.SetActive(false);
                }

                return;
            }

            if (ifRoot == null && (ifBuildFailed || !BuildUiInterfere()))
            {
                return;
            }

            if (!ifRoot.activeSelf)
            {
                ifRoot.SetActive(true);
                ifRoot.transform.SetAsLastSibling();
            }

            int left = Mathf.Max(0, ifConfirm.RemainingSeconds - Mathf.FloorToInt(Time.realtimeSinceStartup - ifConfirmAt));
            // <9::ArtificialGod_Interfere_Confirm> (Research/raid-buff-20261120/README.md)
            ifMessage.text = string.Format("다른 파티가 입장한 꿈에 간섭하게 됩니다.\n<남은 전투 시간 {0:00}:{1:00}>\n입장하시겠습니까?", left / 60, left % 60);

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                InterfereAnswer(true);
            }
        }

        bool BuildUiInterfere()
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

            var C = smAtlas != null ? smAtlas.Layout("ui/raid/common/confirmwindow.xui") : null;

            if (C == null)
            {
                ifBuildFailed = true;
                Debug.LogError("[UI_LAYER] interfere confirm layout missing (Tools/ImportXuiUi.py menu)");
                return false;
            }

            ui.EnsureEventSystem();
            ifF = new UiFactory(ui, smAtlas);
            ifRoot = new GameObject("Interfere confirm (raid/common/confirmwindow.xui)", typeof(RectTransform));
            var rootRect = (RectTransform)ifRoot.transform;
            rootRect.SetParent(ui.Root(UiLayer.Top), false);
            UhStretch(rootRect);
            var block = ifRoot.AddComponent<Image>();
            block.color = Color.clear;
            block.material = UiLayers.GraphicMaterial;
            float w = C.Nodes[0].w, h = C.Nodes[0].h, cw = w + 12, ch = h + 32;
            var win = ifF.Node(rootRect, "ConfirmWindow", 0, 0, cw, ch);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(.5f, .5f);
            win.anchoredPosition = Vector2.zero;
            UiChrome(ifF, win, cw, ch, C.Attr(0, "TitleString", "알림"), null);
            var x = win.Find("close_button");

            if (x != null)
            {
                x.gameObject.SetActive(false);
            }

            var body = ifF.Node(win, "body", 6, 26, w, h);
            var cv = XuiBuilder.Build(ifF, C, body, -1, new HashSet<string> { "CONFIRM_EDIT" });
            int bgi = C.Find("background"), mi = C.Find("message");

            if (bgi < 0 || cv.Rects[bgi] == null)
            {
                ifBuildFailed = true;
                UnityEngine.Object.Destroy(ifRoot);
                ifRoot = null;
                return false;
            }

            var color = C.AttrColor(mi, "TextColor", new Color32(214, 197, 146, 255));
            ifMessage = ifF.Text(
                cv.Rects[bgi],
                "message",
                0,
                0,
                mi >= 0 ? C.Nodes[mi].w : 219,
                mi >= 0 ? C.Nodes[mi].h : 83,
                11,
                color,
                false,
                1);
            ifMessage.alignment = TextAnchor.MiddleCenter;
            ifMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            int oki = C.Find("OK_BUTTON"), noi = C.Find("okCancel_cancel");

            if (oki >= 0 && cv.Buttons[oki] != null)
            {
                cv.Rects[oki].anchoredPosition = new Vector2(54, -112);
                ifOk = cv.Buttons[oki];
                ifOk.Clicked = () => InterfereAnswer(true);
            }

            if (noi >= 0 && cv.Buttons[noi] != null)
            {
                cv.Rects[noi].anchoredPosition = new Vector2(115, -112);
                cv.Buttons[noi].Clicked = () => InterfereAnswer(false);
            }

            ui.Adopt(ifRoot, UiLayer.Top);
            FlowRecord("UiInterfereConfirmBuilt");
            return true;
        }
    }
}
