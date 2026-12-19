using System;
using System.Reflection;
using UnityEngine;
using ProjectDawn.Network;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // PROJECT RULE: opt-in offline render fixtures. Hold the specified simulation
        // clocks for several paints so async art and the camera can settle.
        string stageReview;
        int reviewSample, reviewPaints;
        static readonly int[] HeatSampleMs = { 1800, 2000, 3800, 4080, 5800, 6080, 7800 };
        static readonly int[] IceSampleMs = { 1990, 2150, 3030, 3350, 3510 };
        static readonly int[] ShiftSampleMs = { 1450, 1640, 2300, 2910, 3210, 3650 };

        void StageReviewCall(string method, params object[] args)
        {
            typeof(RaidSimulation).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(sim, args);
        }

        bool BeginStageReview(string[] args)
        {
            int i = Array.IndexOf(args, "--qa-stage-review");
            if (i < 0) return false;
            stageReview = args[i + 1];
            if (stageReview != "ice" && stageReview != "heat" && stageReview != "shift")
                throw new ArgumentException("Expected ice, heat or shift");
            Begin(NetworkRole.Offline);
            bool heat = stageReview == "heat";
            sim = new RaidSimulation(1) { ContentId = heat ? 2 : 1 };
            sim.Start();
            sim.PracticeInvulnerable = true;
            sim.TickIndex = 1200;
            sim.Players[0].RoomId = RaidSimulation.BossRoom;
            if (heat)
            {
                sim.NabelStage = 2;
                sim.NabelCorridor = false;
                sim.NabelBossPhase = 1;
                sim.Boss.Phase = 3;
                StageReviewCall("PlaceNabelPhase1");
                var w = sim.NabelP1Wx;
                w[RaidSimulation.WxStart] = 1199;
                w[RaidSimulation.WxWeather] = RaidSimulation.NabelWeatherHeat;
                w[RaidSimulation.H2Dn] = 780;
                w[RaidSimulation.H2Dn + 1] = 390;
                w[RaidSimulation.H2Dn + 2] = 1200;
                sim.Players[0].Position = NabelArena.ToWorld(730, 390);
            }
            else
            {
                bool ice = stageReview == "ice";
                StageReviewCall("EnterDragonDungeon", ice ? DragonRules.Skasa : DragonRules.Hismar);
                StageReviewCall("BeginDragonRoom", sim.CurrentDragonBossRoom, new ProjectDawn.Combat.RaidVector(1, 0));
                sim.DragonAction = ice ? RaidSimulation.DragonActDive : RaidSimulation.DragonActPhaseShift;
                sim.DragonSub = ice ? 0 : HismarP2Rules.SubShift;
                sim.DragonActionTick = sim.DragonSubTick = 1200;
                sim.Boss.Position = new ProjectDawn.Combat.RaidVector(1, 0);
                sim.Players[0].Position = new ProjectDawn.Combat.RaidVector(-2, 0);
                sim.SkasaDiveFromX = 1 - sim.DragonFacing * SkasaDiveRules.JumpPx / DragonRules.PxX;
                sim.SkasaDiveFromY = 0;
                if (!ice) sim.Boss.Phase = 2;
            }
            return true;
        }

        void UpdateStageReview()
        {
            var samples = stageReview == "ice" ? IceSampleMs : stageReview == "heat" ? HeatSampleMs : ShiftSampleMs;
            if (reviewSample >= samples.Length)
            {
                if (++reviewPaints >= 6) Application.Quit(errors == 0 ? 0 : 1);
                return;
            }
            int ms = samples[reviewSample];
            sim.TickIndex = 1200 + Mathf.RoundToInt(ms * .06f);
            if (stageReview == "shift")
                sim.DragonVar[HismarP2Rules.VFlags] = (ms >= HismarP2Rules.ShiftMapMs ? HismarP2Rules.FMap458 : 0)
                    | (ms >= HismarP2Rules.ShiftBodyMs ? HismarP2Rules.FBody2 : 0);
            if (++reviewPaints < (reviewSample == 0 ? 90 : 24)) return;
            Debug.Log("[STAGE_REVIEW] kind=" + stageReview + " ms=" + ms + " tick=" + sim.TickIndex + " room=" + ViewedRoom);
            Capture(stageReview + "-" + ms + ".png");
            reviewPaints = 0;
            reviewSample++;
        }
    }
}
