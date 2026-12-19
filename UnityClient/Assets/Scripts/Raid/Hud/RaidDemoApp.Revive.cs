using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly RaidOneShotLatch reviveKey = new RaidOneShotLatch();

        void DrawRaidRevive()
        {
            if (flowBusy || sim == null || net == null || sim.Mode != EncounterMode.Fighting
                || (!sim.ErgonRetryPending && (!flowMode || !AtRaid || net.Dawn == null)))
            {
                return;
            }

            // phase 4.9: the always-on "파티 공용 부활 n / 3" line is removed (no original counter outside the coin window)
            var p = sim.Players[net.LocalPlayerId];

            if (p.Hp > 0 || p.Departed)
            {
                return;
            }

            if (sim.ErgonRetryPending)
            {
                int left = sim.WipeDeadlineTick - sim.TickIndex;
                int seconds = Mathf.Max(0, (left + 59) / 60);
                Panel(new Rect(405, 255, 470, 168));
                Label(new Rect(415, 266, 450, 38), "에르곤  " + sim.ErgonPhaseNow + "페이즈 재도전",
                    24, gold, true, TextAnchor.MiddleCenter);
                Label(new Rect(415, 307, 450, 26), "파티와 보스의 체력, 공용 코인 3개가 회복됩니다.",
                    15, Color.white, false, TextAnchor.MiddleCenter);
                Label(new Rect(415, 334, 450, 23), seconds + "초 후 마을로 돌아갑니다",
                    14, Color.gray, false, TextAnchor.MiddleCenter);
                if (left <= RaidSimulation.ErgonRetryTicks - 30 && !ChatBlocksInput &&
                    Button(new Rect(520, 366, 240, 40), "다시 도전  ·  F5", true)) reviveKey.Press(true);
                return;
            }

            // phase 4.9: while dead the original revive coin window (ui/usecoin/usecoinwindow_raidcoincount.xui, uGUI HUD layer) shows instead of the
            //  self-made panel: "'X' 키를 눌러 코인을 사용하세요", coins X n, 코인사용횟수 used / 3. X (and F5 as before) revives. The wipe countdown
            //  line ("전멸까지 n초") has no original and is removed.
            if (UiHudReady)
            {
                if (UhRepaint)
                {
                    uhReviveStamp = Time.frameCount;
                }

                return;
            }

            Fill(new Rect(430, 280, 420, 108), new Color(.04f, .03f, .05f, .92f));
            string text = sim.ReviveCharges > 0 ? "F5 · HP 50%로 부활 (공용 1회 사용)" : "공용 부활을 모두 사용했습니다.";
            Label(new Rect(445, 292, 390, 27), text, 18, Color.white);

            if (sim.WipeDeadlineTick > 0)
            {
                Label(
                    new Rect(445, 322, 390, 24),
                    "전멸까지 " + Mathf.Max(0, (sim.WipeDeadlineTick - sim.TickIndex) / 60f).ToString("F1") + "초",
                    16,
                    gold);
            }

            if (sim.ReviveCharges > 0 && !ChatBlocksInput && GUI.Button(new Rect(550, 351, 180, 28), "부활 · F5"))
            {
                reviveKey.Press(true);
            }
        }
    }
}
