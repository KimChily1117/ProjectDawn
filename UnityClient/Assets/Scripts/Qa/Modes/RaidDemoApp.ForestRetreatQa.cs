using System;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // QA only (--qa-forest-retreat with --flow-auto --reentry-auto, server PROJECT_DAWN_QA_START=4:2): presses the real 후퇴 button in
        //  phase 2 and the real popup buttons, and captures each view.
        static readonly bool ForestRetreatQa = Array.IndexOf(Environment.GetCommandLineArgs(), "--qa-forest-retreat") >= 0;
        int frStep;
        float frAt;

        void UpdateForestRetreatQa()
        {
            if (!ForestRetreatQa || Time.realtimeSinceStartup < frAt) return;
            bool fight = ForestRetreatWanted && sim.ErgonPhase2 && sim.ErgonFlowMs > 3000;

            switch (frStep)
            {
                case 0 when fight && forestBackRoot != null && forestBackRoot.gameObject.activeInHierarchy:
                    Capture("retreat-button.png");
                    break;
                case 1:
                    forestBackRoot.GetComponentInChildren<ProjectDawn.UI.UiButton>().Clicked();
                    break;
                case 2 when forestAsk != null && forestAsk.activeSelf:
                    Capture("retreat-confirm.png");
                    break;
                case 3:
                    forestAskOk.Clicked();
                    break;
                case 4 when AtTown && forestAsk.activeSelf:
                    Capture("continue-ask.png");
                    break;
                case 5:
                    forestAskOk.Clicked();
                    break;
                case 6 when fight:
                    Capture("continued.png");
                    FlowRecord("ForestRetreatQa continued phase=" + sim.ErgonPhaseNow + " tick=" + sim.TickIndex);
                    break;
                case 7:
                    QuitWithEvidence(errors == 0 ? 0 : 1);
                    break;
                default:
                    return;
            }

            frStep++;
            frAt = Time.realtimeSinceStartup + 1f;
        }
    }
}
