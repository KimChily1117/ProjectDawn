using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        void DrawAllianceProgressHud()
        {
            var alliance = net.IsDawn ? net.Dawn.Alliance : null;

            if (alliance == null || alliance.TotalPlayers <= 4)
            {
                return;
            }

            bool shared = alliance.SharedHpPermille.Count == 4; // 2026-12-06 Bakal HP share (RaidAllianceSession.ShareReport): one pool per shared monster
            // 2026-12-06 4.9 cleanup: the IMGUI box (title, "n파티 (size)  P1 · HP x%" lines, "공유 HP" lines) is gone; the original raid party
            //  status window on the Hud layer shows the parties (RaidDemoApp.UiAlliance.cs), the boss bar the shared pool. Stamp only.
            if (UhRepaint)
            {
                uaStamp = Time.frameCount;
            }

            if (dawnAuto)
            {
                AllianceQaCaptures(shared, alliance);
            }
        }
        // 2026-12-06 QA only (flow-auto runs): one capture each for the shared HP line, a [PARTY MAX] 1 refusal and a shared kill
        // QA only (PROJECT_DAWN_QA_ALLIANCE_BUSY=1, default OFF): the QA leader presses one busy destination once, so a live run shows
        //  the server-side [PARTY MAX] 1 refusal (StartBakalTravel -> AllianceBusyNotice); the normal QA pick skips busy dungeons
        static readonly bool QaAllianceBusyPush = System.Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ALLIANCE_BUSY") == "1";
        bool allianceQaBusySent;

        int AllianceQaBusyDestination()
        {
            if (!QaAllianceBusyPush || allianceQaBusySent || sim == null || !sim.AllianceShareOn)
            {
                return -1;
            }

            for (int m = 0; m < 4; m++)
            {
                int dest = m == 3 ? BakalRouteRules.DestBakal : BakalRouteRules.DestDragon(m);

                if (sim.AllianceDestBusy(dest))
                {
                    allianceQaBusySent = true;
                    Debug.Log("[ALLIANCE_QA_BUSY_PUSH] dest=" + dest + " tick=" + sim.TickIndex);
                    return dest;
                }
            }

            return -1;
        }
        int allianceQaShots;

        void AllianceQaCaptures(bool shared, Google.Protobuf.Protocol.RaidAlliance alliance)
        {
            if (Event.current.type != EventType.Repaint || sim == null)
            {
                return;
            }

            void Shot(int bit, string name, string why)
            {
                if ((allianceQaShots & bit) != 0)
                {
                    return;
                }

                allianceQaShots |= bit;
                Capture(name);
                Debug.Log("[ALLIANCE_QA_CAPTURE] " + name + " " + why + " tick=" + sim.TickIndex + " party=" + net.Dawn.AllianceParty);
            }

            if (shared)
            {
                int low = 1000;

                for (int m = 0; m < alliance.SharedHpPermille.Count; m++)
                {
                    low = Mathf.Min(low, alliance.SharedHpPermille[m]);
                }

                if (low < 1000)
                {
                    Shot(1, "alliance-shared-hp.png", "low=" + low);
                }

                if (low <= 900)
                {
                    Shot(8, "alliance-shared-hp-90.png", "low=" + low);
                }

                if (low <= 600)
                {
                    Shot(16, "alliance-shared-hp-60.png", "low=" + low);
                }
            }

            var busy = sim.Events.Find(e => e.Kind == "AllianceDungeonBusy" && e.Age > .3f);

            if (busy != null)
            {
                Shot(2, "alliance-busy.png", "dest=" + busy.Value + " text=" + sim.Boss.PatternName);
            }

            var kill = sim.Events.Find(e => e.Kind == "AllianceSharedKill" && e.Age > .3f);

            if (kill != null)
            {
                Shot(4, "alliance-shared-kill.png", "monster=" + kill.Value);
            }
        }
    }
}

