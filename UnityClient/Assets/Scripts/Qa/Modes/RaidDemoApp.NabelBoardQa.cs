using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-06 QA only (PROJECT_DAWN_QA_BOARD=1, default OFF; Docs/architecture/nabel-board-ui-20261206.md): the auto client opens the uGUI
    //  battlefield board at fixed moments and captures it (alliance-start, board-camp / board-nightmare (own party on the 악몽 start slot), board-start / board-help at the raid start, board-parties when three parties stand on
    //  three different slots, board-same-slot when two parties share one slot), plus field-alliance (the Nabel field with the 12p party status
    //  window, before the other parties fight a boss). Each capture logs [BOARD_QA_CAPTURE] with the parties' board cells / HP reports.
    //  It never opens the board while the 꿈의 간섭 QA uses it, and only closes a board it opened itself.
    public sealed partial class RaidDemoApp
    {
        static readonly bool QaBoard = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_BOARD") == "1";
        int bqShots, bqFrame = -1, bqBit;
        float bqShotAt = -1, bqCloseAt = -1, bqSeenAt = -1, bqFieldSince = -1;
        string bqName, bqWhy;
        bool bqHelp, bqOpened;
        int bqHover = -1;
        System.Func<bool> bqStill;

        void UpdateNabelBoardQa()
        {
            if (!QaBoard
                || !dawnAuto
                || sim == null
                || !sim.IsNabel
                || !net.IsDawn
                || Event.current.type != EventType.Repaint
                || bqFrame == Time.frameCount)
            {
                return;
            }

            bqFrame = Time.frameCount;
            float now = Time.realtimeSinceStartup;

            if (bqShotAt > 0)
            {
                if (bqHelp && now >= bqShotAt - .6f)
                {
                    nbHelpOpen = true;
                }

                if (bqHover >= 0)
                {
                    nbQaHoverCell = bqHover;
                }

                if (now >= bqShotAt && bqStill != null && !bqStill())
                {
                    bqShotAt = -1;
                    bqShots &= ~bqBit;
                    bqCloseAt = now;
                    Debug.Log("[BOARD_QA_CAPTURE] " + bqName + " condition gone before the shot, retry");
                    return;
                } // the board shows a different state now
                if (now >= bqShotAt)
                {
                    bqShotAt = -1;
                    Capture(bqName);
                    Debug.Log("[BOARD_QA_CAPTURE] " + bqName + " " + bqWhy + " " + BoardQaState() + " tick=" + sim.TickIndex + " party=" + net.Dawn.AllianceParty + " slot=" + net.LocalPlayerId);
                    bqCloseAt = now + .5f;
                }

                return;
            }

            if (bqCloseAt > 0)
            {
                if (now >= bqCloseAt)
                {
                    bqCloseAt = -1;
                    bqHover = -1;
                    nbQaHoverCell = -1;

                    if (bqOpened && ifQaBlockAt <= 0 && !(ifQaBoardAt > 0 && !ifQaSent))
                    {
                        nabelBoardOpen = false;
                        nbHelpOpen = false;
                    }

                    bqOpened = false;
                }

                return;
            } // never closes the 꿈의 간섭 QA board
            bool ifBusy = ifQaBlockAt > 0
                || ifQaBoardCloseAt > 0
                || (ifQaBoardAt > 0 && !ifQaSent)
                || nabelBoardConfirm >= 0
                || nabelRetreatConfirm;

            if (ifBusy)
            {
                return;
            }

            if (bqSeenAt < 0)
            {
                bqSeenAt = now;
            }

            if (now - bqSeenAt > 1f && (bqShots & 32) == 0 && !nabelBoardOpen)
            {
                bqShots |= 32;
                Capture("alliance-start.png");
                Debug.Log("[BOARD_QA_CAPTURE] alliance-start.png " + BoardQaState() + " tick=" + sim.TickIndex);
                return;
            }

            // 2026-12-07 the start point: the board while the own party stands in the base camp / the nightmare room (both on the 악몽 slot);
            //  with PROJECT_DAWN_QA_NABEL_RETREAT the nightmare board waits for the room + mob shots
            if (now - bqSeenAt > 1.5f
                && sim.NabelInCamp
                && BqTry(512, "board-camp.png", "own party in the base camp", false, () => sim.NabelInCamp))
            {
                return;
            }

            if (sim.NabelInNightmare
                && (QaRetreatAfter <= 0 || (nqShots & 2) != 0)
                && BqTry(1024, "board-nightmare.png", "own party in the nightmare room", false, () => sim.NabelInNightmare))
            {
                return;
            }

            if (now - bqSeenAt > 1.5f && BqTry(1, "board-start.png", "raid start", false, null))
            {
                return;
            }

            if ((bqShots & 1) != 0 && BqTry(2, "board-help.png", "btn_guide", true, null))
            {
                return;
            }

            // the tooltip of each boss battlefield (Anima / Eldir / Nabel): the board's hover forced on that cell
            for (int st = 0; st < 3; st++)
            {
                int f = RaidSimulation.NabelBossField(st), cell = RaidSimulation.NabelCellOfField(f);

                if ((bqShots & 2) != 0
                    && (bqShots & (64 << st)) == 0
                    && BqTry(
                        64 << st,
                        "board-hover-" + RaidSimulation.NabelFieldCell[f].ToLower() + ".png",
                        "hover " + RaidSimulation.NabelFieldCell[f],
                        false,
                        null))
                {
                    bqHover = cell;
                    return;
                }
            }

            var al = BoardAlliance();

            if (al == null)
            {
                return;
            }

            if (BqTry(4, "board-parties.png", "three parties on three slots", false, () => BqSlots(out int same) >= 3))
            {
                return;
            }

            if (BqTry(8, "board-same-slot.png", "two parties on one slot", false, () =>
            {
                BqSlots(out int same);
                return same >= 0;
            }))
            {
                return;
            }

            // the field with the party status window: own party out of the camp
            bool off = !sim.NabelInCamp && !sim.NabelInNightmare;

            if (off)
            {
                if (bqFieldSince < 0)
                {
                    bqFieldSince = now;
                }
            }
            else
            {
                bqFieldSince = -1;
            }

            if (off && now - bqFieldSince > 4f && (bqShots & 16) == 0 && !nabelBoardOpen)
            {
                bqShots |= 16;
                Capture("field-alliance.png");
                Debug.Log("[BOARD_QA_CAPTURE] field-alliance.png loc=" + sim.NabelLocation + " cell=" + sim.NabelCell + " " + BoardQaState() + " tick=" + sim.TickIndex);
            }
        }

        // the board's own party cells (RaidDemoApp.UiNabelBoard.cs NbPartyCells): distinct slots taken, and a slot two parties share
        int BqSlots(out int same)
        {
            NbPartyCells(NbOwnParty(), BoardAlliance());
            same = -1;
            int n = 0;

            for (int k = 0; k < 3; k++)
            {
                if (!nbPartyOn[k] || nbPartyCell[k] < 0)
                {
                    continue;
                }

                bool dup = false;

                for (int j = 0; j < k; j++)
                {
                    if (nbPartyOn[j] && nbPartyCell[j] == nbPartyCell[k])
                    {
                        dup = true;
                        same = nbPartyCell[k];
                    }
                }

                if (!dup)
                {
                    n++;
                }
            }

            return n;
        }
        // ---- 2026-12-06 QA only: PROJECT_DAWN_QA_NABEL_RETREAT=<seconds> (default OFF) -- the auto leader retreats after standing that long in a
        //  battlefield, TWICE: the first stay is 10 s and one 10 % HP step of the nightmare mob already cuts 15 s, so only the second visit (35 s)
        //  can show the stay shrinking. On a visit that starts with >= 20 s: the bots stand still 4 s, nightmare-room (2 s in), nightmare-mob
        //  (1.5 s after the room shot), then fight: nightmare-kill (0.3 s after the stay drops by a kill / HP step), nightmare-return (0.5 s into the
        //  base camp; the bots wait 1.5 s there before taking the board again).
        static readonly float QaRetreatAfter = float.TryParse(
            System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_NABEL_RETREAT"),
            out float qra)
            && qra > 0
            ? qra
            : 0;
        const float NqShotStay = 20f;
        int nqRetreats;
        bool nqShotVisit;
        float nqFieldSince = -1, nqNightSince = -1, nqCampAt = -1, nqLastStay = -1, nqRoomAt = -1, nqCutAt = -1;
        int nqShots;

        // called from ApplyNabelBoardCommand (the bot's command): true = press 후퇴 now
        bool NabelQaForceRetreat()
        {
            if (QaRetreatAfter <= 0 || nqRetreats >= 2 || !dawnAuto || sim == null || net.LocalPlayerId != 0)
            {
                return false;
            }

            bool inField = !sim.NabelInCamp && !sim.NabelInNightmare && sim.NabelLocation >= 0;
            float now = Time.realtimeSinceStartup;

            if (!inField)
            {
                nqFieldSince = -1;
                return false;
            }

            if (nqFieldSince < 0)
            {
                nqFieldSince = now;
            }

            if (now - nqFieldSince < QaRetreatAfter)
            {
                return false;
            }

            nqRetreats++;
            nqFieldSince = -1;
            Debug.Log("[NIGHTMARE_QA] forced retreat " + nqRetreats + " loc=" + sim.NabelLocation + " tick=" + sim.TickIndex);
            return true;
        }

        // stand still for the first 4 s of a long nightmare visit (the bots kill the mob in about a second) and 1.5 s in the camp after it
        bool NabelQaHoldInNightmare()
        {
            if (QaRetreatAfter <= 0 || !dawnAuto || sim == null)
            {
                return false;
            }

            float now = Time.realtimeSinceStartup;

            if (sim.NabelInNightmare)
            {
                return sim.NabelRetreatLockSeconds >= NqShotStay && nqNightSince < 0 || nqShotVisit && now - nqNightSince < 4f;
            }

            return sim.NabelInCamp && nqShotVisit; // cleared 1.5 s into the camp (UpdateNightmareQa)
        }

        void UpdateNightmareQa()
        {
            if (QaRetreatAfter <= 0 || !dawnAuto || sim == null || !sim.IsNabel || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;

            void Shot(int bit, string name)
            {
                if ((nqShots & bit) != 0)
                {
                    return;
                }

                nqShots |= bit;
                Capture(name);
                Debug.Log("[NIGHTMARE_QA_CAPTURE] " + name + " stay=" + sim.NabelRetreatLockSeconds.ToString("0.0") + " loc=" + sim.NabelLocation + " tick=" + sim.TickIndex);
            }

            if (sim.NabelInNightmare)
            {
                if (nqNightSince < 0)
                {
                    nqNightSince = now;
                    nqLastStay = sim.NabelRetreatLockSeconds;
                    nqShotVisit = (nqShots & 1) == 0 && nqLastStay >= NqShotStay;
                    nqCampAt = -1;
                    Debug.Log("[NIGHTMARE_QA] visit stay=" + nqLastStay.ToString("0.0") + " shots=" + nqShotVisit);
                }

                if (!nqShotVisit)
                {
                    return;
                }

                if (now - nqNightSince > 2f && (nqShots & 1) == 0)
                {
                    Shot(1, "nightmare-room.png");
                    nqRoomAt = now;
                    return;
                }

                if (nqRoomAt > 0 && now - nqRoomAt > 1.5f && (nqShots & 2) == 0)
                {
                    Shot(2, "nightmare-mob.png");
                    return;
                }

                float stay = sim.NabelRetreatLockSeconds;

                if ((nqShots & 2) != 0 && nqLastStay - stay > 1.5f && nqCutAt < 0)
                {
                    nqCutAt = now;
                    Debug.Log("[NIGHTMARE_QA] stay cut " + nqLastStay.ToString("0.0") + " -> " + stay.ToString("0.0"));
                }

                nqLastStay = stay;

                if (nqCutAt > 0 && now - nqCutAt > .3f)
                {
                    Shot(4, "nightmare-kill.png"); // the uGUI notice shows the new stay one frame later
                }
            }
            else
            {
                nqNightSince = -1;

                if (nqShotVisit && (nqShots & 8) == 0 && sim.NabelInCamp)
                {
                    if (nqCampAt < 0)
                    {
                        nqCampAt = now;
                    }

                    if (now - nqCampAt > .5f)
                    {
                        Shot(8, "nightmare-return.png");
                    }

                    if (now - nqCampAt > 1.5f)
                    {
                        nqShotVisit = false;
                    }
                }
            }
        }

        bool BqTry(int bit, string name, string why, bool help, System.Func<bool> still)
        {
            if ((bqShots & bit) != 0 || still != null && !still())
            {
                return false;
            }

            bqShots |= bit;
            bqName = name;
            bqWhy = why;
            bqHelp = help;
            bqStill = still;
            bqBit = bit;
            bqShotAt = Time.realtimeSinceStartup + 1.5f;

            if (!nabelBoardOpen)
            {
                nabelBoardOpen = true;
                bqOpened = true;
            }

            return true;
        }

        string BoardQaState()
        {
            var al = net.Dawn.Alliance;

            if (al == null)
            {
                return "alliance=none";
            }

            var s = new System.Text.StringBuilder("parties=");

            foreach (var p in al.Parties)
            {
                s.Append(p.Index)
                    .Append(':')
                    .Append(p.Status)
                    .Append("/cell")
                    .Append(p.BoardCell - 1)
                    .Append(p.BoardBattle ? "/battle" : "")
                    .Append("/hp")
                    .Append(p.BossHpPermille)
                    .Append(' ');
            }

            return s.ToString().TrimEnd();
        }
    }
}
