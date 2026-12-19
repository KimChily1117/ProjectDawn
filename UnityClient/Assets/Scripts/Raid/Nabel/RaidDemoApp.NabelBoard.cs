using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v71 battlefield situation board (source raid: Insert/N opens it, right-click a battlefield to teleport).
    // 7x7 isometric grid A..G x 1..7; battlefields from RaidSimulation.NabelField*. The server validates every travel.
    public sealed partial class RaidDemoApp
    {
        bool nabelBoardOpen = System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),
            "--nabel-board") >= 0; // switch: start with the board open (offline check)
        static readonly bool qaRetreatRoute = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--qa-retreat-route") >= 0;

        // next boss battlefield (Anima, Eldir, then Nabel once both are down) and the first portal of a shortest cell path to it
        // 2026-12-06 12p (option 1): a battlefield another party holds is skipped; with every open boss field held the bot takes a free mob field
        int NabelQaNextBossField()
        {
            // 2026-12-07 interfere QA, original mode: with 꿈의 간섭 running the bot heads for a boss battlefield another party holds (its gate room)
            if (QaInterfereParty >= 0 && sim.NabelShareOn && sim.RaidBuffInterfereActive)
            {
                for (int st = 0; st < 3; st++)
                {
                    int f = RaidSimulation.NabelBossField(st);

                    if (sim.NabelFieldOpen(f) && (sim.NabelFieldsHeldByOthers >> f & 1) != 0 && f != sim.NabelLocation)
                    {
                        return f;
                    }
                }
            }

            for (int st = 0; st < 3; st++)
            {
                int f = RaidSimulation.NabelBossField(st);

                if (sim.NabelFieldOpen(f) && !sim.NabelFieldHeldByOther(f))
                {
                    return f;
                }
            }

            if (sim.NabelFieldsHeldByOthers != 0)
            {
                for (int f = 0; f < RaidSimulation.NabelFieldCount; f++)
                {
                    if (f != sim.NabelLocation
                        && sim.NabelFieldOpen(f)
                        && !sim.NabelFieldHeldByOther(f)
                        && !RaidSimulation.NabelFieldIsBoss(f))
                    {
                        return f;
                    }
                }
            }

            return -1;
        }

        static int NabelQaFirstPortal(int from, int to)
        {
            if (from == to || from < 0 || to < 0)
            {
                return -1;
            }

            var prev = new System.Collections.Generic.Dictionary<int, int> { { from, -1 } };
            var dir = new System.Collections.Generic.Dictionary<int, int>();
            var q = new System.Collections.Generic.Queue<int>();
            q.Enqueue(from);

            while (q.Count > 0)
            {
                int c = q.Dequeue();

                if (c == to)
                {
                    break;
                }

                for (int d = 0; d < 4; d++)
                {
                    int n = RaidSimulation.NabelNeighbourCell(c, d);

                    if (n < 0 || prev.ContainsKey(n))
                    {
                        continue;
                    }

                    prev[n] = c;
                    dir[n] = d;
                    q.Enqueue(n);
                }
            }

            if (!prev.ContainsKey(to))
            {
                return -1;
            }

            int x = to;

            while (prev[x] != from)
            {
                x = prev[x];
            }

            return dir[x];
        }
        int nabelBoardConfirm = -1, nabelTravelPressed = -1;
        bool nabelRetreatPressed, nabelRetreatConfirm;
        float nabelQaTravelAt;
        string nabelBoardLogKey = "";

        void HandleNabelBoardKeys()
        {
            if (sim == null || !sim.IsNabel || Event.current.type != EventType.KeyDown || ChatBlocksInput)
            {
                return;
            }

            if (Event.current.keyCode == KeyCode.Insert || Event.current.keyCode == KeyCode.N)
            {
                nabelBoardOpen = !nabelBoardOpen;
                nabelBoardConfirm = -1;
                nabelRetreatConfirm = false;
                Event.current.Use();
            }
            else if (nabelBoardOpen && Event.current.keyCode == KeyCode.Escape)
            {
                if (nabelBoardConfirm >= 0 || nabelRetreatConfirm)
                {
                    nabelBoardConfirm = -1;
                    nabelRetreatConfirm = false;
                }
                else
                {
                    nabelBoardOpen = false;
                }

                Event.current.Use();
            } // Esc cancels the confirm first
        }
        // 2026-12-07 no-loading polish, QA only: PROJECT_DAWN_QA_CAMP_HOLD=<seconds> keeps the auto leader in the Nabel base camp that long
        //  after the raid start (default 0 = it takes the board at once, 0.4 s in), so the camp frames ([CAMP_FRAMES]) can be measured.
        static readonly int QaCampHoldTicks = float.TryParse(
            System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_CAMP_HOLD"),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out float qch)
            && qch > 0
            ? (int)(qch * 60)
            : 0;

        // Applied to the outgoing local command (edge bits; cleared once sent).
        PlayerCommand ApplyNabelBoardCommand(PlayerCommand cmd)
        {
            if (sim == null || !sim.IsNabel)
            {
                return cmd;
            }

            if (NabelQaHoldInNightmare())
            {
                return new PlayerCommand { PlayerId = cmd.PlayerId }; // QA only (PROJECT_DAWN_QA_NABEL_RETREAT): stand still so the room can be seen
            }

            string boardKey = sim.NabelLocation + "/" + sim.NabelCorridor + "/" + sim.NabelCanTravel + "/" + dawnAuto + "/" + net.LocalPlayerId;

            if (boardKey != nabelBoardLogKey)
            {
                nabelBoardLogKey = boardKey;
                Debug.Log("[NABEL_BOARD] loc/corridor/canTravel/auto/slot=" + boardKey + " tick=" + sim.TickIndex);
            }

            if (net.IsDawn && dawnAuto && net.LocalPlayerId == 0 && sim.NabelGateOpen)
            {
                NabelGateAutoCommand(ref cmd, .5f, ref nabelQaGateSince); // v97: walk into the gate circle and confirm
            }
            else if (net.IsDawn
                && dawnAuto
                && net.LocalPlayerId == 0
                && sim.NabelCanTravel
                && Time.unscaledTime >= nabelQaTravelAt
                && !(sim.NabelInCamp && sim.TickIndex < QaCampHoldTicks))
            {
                // 2026-11-20 (user: "후퇴를 안하면되는거고" -- retreat is optional): from the camp the bot takes the board to the next boss battlefield;
                //  inside the field it walks cell to cell through the portals (NabelQaCoopGoal / NabelQaNextBossCell) and never retreats.
                //  The old route (back to the camp after every battlefield) cost a retreat penalty each time; --qa-retreat-route keeps it for comparison.
                if (qaRetreatRoute)
                {
                    if (!sim.NabelInCamp)
                    {
                        nabelRetreatPressed = true;
                        nabelQaTravelAt = Time.unscaledTime + 2f;
                    }
                    else
                    {
                        foreach (int f in new[] { 1, 0, 4, 5, 6, 3 })
                        {
                            if (sim.NabelFieldOpen(f))
                            {
                                nabelTravelPressed = f;
                                nabelQaTravelAt = Time.unscaledTime + 4f;
                                break;
                            }
                        }
                    }
                }
                else if ((sim.NabelInCamp || sim.RaidBuffInterfereActive)
                    && sim.NabelBoardTravelOpen
                    && !(QaInterfereParty >= 0 && sim.RaidBuffInterfereActive && !ifQaSent && !sim.NabelShareOn)
                    && !sim.NabelInInterfereApproach)
                { /* 2026-12-06 interfere QA: no board jump while its request is pending */
                    int bt = QaBlockedTravelTarget();

                    if (bt >= 0)
                    {
                        nabelTravelPressed = bt;
                        nabelQaTravelAt = Time.unscaledTime + 4f;
                    }
                    else if (bt == -1)
                    {
                        int f = NabelQaNextBossField();

                        if (f >= 0)
                        {
                            nabelTravelPressed = f;
                            nabelQaTravelAt = Time.unscaledTime + 4f;
                        }
                    }
                }
            }

            if (NabelQaForceRetreat())
            {
                nabelRetreatPressed = true; // QA only (PROJECT_DAWN_QA_NABEL_RETREAT, default OFF)
            }

            if (nabelTravelPressed >= 0)
            {
                cmd.NabelTravel = nabelTravelPressed; // (the gate confirm sends the current battlefield)
            }

            if (nabelRetreatPressed)
            {
                cmd.NabelRetreat = true;
            }

            nabelTravelPressed = -1;
            nabelRetreatPressed = false;
            return cmd;
        }
        // v117 -> 2026-12-06: the board window is the original PC window built in uGUI (RaidDemoApp.UiNabelBoard.cs,
        //  Docs/architecture/nabel-board-ui-20261206.md); the v117 IMGUI drawing (self-made texts, reward rows, the 닫기 button, the IMGUI confirm
        //  box) is gone. What stays here: the keys, the travel / retreat commands, the slot geometry (also the click test of the uGUI board and the
        //  interfere QA) and the board ANI sheets (Tools/ImportNabelBoard.py -> Resources/NabelBoard, also used by Countdown / NabelRewards).
        //  From the layout: slot_i at (174 + 54 col - 23 row, 172 + 38 row) inside slot_pannel (0, 30).
        bool nabelBoardArtLoaded;

        void LoadNabelBoardArt()
        {
            if (nabelBoardArtLoaded)
            {
                return;
            }

            nabelBoardArtLoaded = true;
            var doc = Resources.Load<TextAsset>("NabelBoard/manifest");

            if (doc != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    fx[e.id] = e;
                }
            }
        }

        static Vector2 BoardSlot(int col, int row) => new Vector2(174 + 54 * col - 23 * row, 202 + 38 * row);

        // the slot tile is a 68 x 35 parallelogram whose top edge sits 14 px to the right of its bottom edge
        static bool BoardInSlot(Vector2 p, Vector2 slot)
        {
            float y = p.y - slot.y;

            if (y < 0 || y > 35)
            {
                return false;
            }

            float x = p.x - slot.x - (35 - y) * .4f;
            return x >= 0 && x <= 54;
        }

        // ---- 2026-12-06 12p Nabel 꿈의 간섭 entry (user decision 6): the original board shows every party on its slot and entering another
        //  party's area is choosing its slot (marks: RaidDemoApp.UiNabelBoard.cs). The click itself is the engine's (no data): another party's mark
        //  on the slot + the entry unlocked -> C_RaidInterfere 1 (the server answers with the original confirm window); locked / refused = log only
        //  (no original refusal string found).
        Google.Protobuf.Protocol.RaidAlliance BoardAlliance()
        {
            if (!net.IsDawn || sim == null || !sim.InterfereRoster)
            {
                return null;
            }

            var a = net.Dawn.Alliance;
            return a != null && a.TotalPlayers > 4 ? a : null;
        }

        bool BoardInterfereClick(Google.Protobuf.Protocol.RaidAlliance alliance, int cell)
        {
            if (sim.NabelShareOn)
            {
                return false; // 2026-12-07 original mode (default): the board travels to the held boss field's gate room; the gate asks (RaidDemoApp.NabelField.cs)
            }

            int own = net.Dawn.AllianceParty, target = -1;

            foreach (var party in alliance.Parties)
            {
                if (party.Index != own && party.BoardCell - 1 == cell && party.Status == "Fighting")
                {
                    target = party.Index;
                    break;
                }
            }

            if (target < 0)
            {
                return false;
            }

            if (!sim.InterfereUnlocked(true))
            {
                FlowRecord("InterfereBoardClick locked party=" + target + " cell=" + cell);
                Debug.Log("[INTERFERE_BOARD] locked (꿈의 간섭 not running) party=" + target + " cell=" + cell);
                return true;
            }

            FlowRecord("InterfereBoardClick party=" + target + " cell=" + cell);
            InterfereRequest(target);
            return true;
        }

        void DrawNabelBoardHud()
        {
            if (sim == null || !sim.IsNabel)
            {
                return;
            }

            HandleNabelBoardKeys();
            StampNabelBoardUi(); // the uGUI board + its confirm (RaidDemoApp.UiNabelBoard.cs)
            UpdateNabelBoardQa(); // QA only (PROJECT_DAWN_QA_BOARD=1)
            UpdateNightmareQa(); // QA only (PROJECT_DAWN_QA_NABEL_RETREAT)
                                 // 2026-12-06 (coordinator: self-made IMGUI text -> original or removed): status lines with no original string keep their words but use
                                 //  the raid's original centre notice (noticetextwindow.xui, StampUrNotice); the "Insert / N 키로..." key hint is dropped and the camp line
                                 //  takes the original <artificial_god_raid_main_board_00> as its sub line.
            if (sim.NabelRetreatLocked)
            {
                StampUrNotice(
                    "악몽 체류 · " + Mathf.CeilToInt(sim.NabelRetreatLockSeconds) + "초 뒤 베이스 캠프로 이동 (후퇴 " + sim.NabelRetreatCount + "회)",
                    null);
            }
            else if (sim.NabelInCamp && !nabelBoardOpen)
            {
                StampUrNotice("베이스 캠프", "원하는 전장에 우클릭하여 순간이동할 수 있습니다."); // sub: <artificial_god_raid_main_board_00>
            }
        }
    }
}
