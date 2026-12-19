using System;
using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-12 QA only (PROJECT_DAWN_QA_ERGON_CAMWALK=1, client env, default OFF): checks the original follow camera of the Ergon maps
    //  (Raid/Ergon/RaidDemoApp.ErgonRoom.cs). The local auto bot walks (inputs only: Move + Run) to four corners of the current map's walk room in
    //  turn -- top middle, bottom middle, bottom left, top right -- and on arrival (or after 6 s) captures ergon-cam-<n>-<goal>-t<tick>.png and logs
    //  [ERGON_CAM] with the player's map px, the camera's L / T and the feet's frame y ((map y + 240 - T) x 4/3). Between goals the ordinary bot plays.
    public sealed partial class RaidDemoApp
    {
        static readonly bool QaErgonCamWalk = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_CAMWALK") == "1";
        static readonly string[] QaEcGoalNames = { "top", "bottom", "bottomleft", "topright" };
        int qaEcGoal, qaEcShots, qaEcGoalTick = -1, qaEcRestUntil;

        PlayerCommand QaErgonCamWalkCommand()
        {
            if (!sim.IsErgon || net == null || sim.Mode != EncounterMode.Fighting)
            {
                return null;
            }

            int id = net.LocalPlayerId;
            var p = sim.Players.Find(x => x.Id == id);

            if (p == null || p.Hp <= 0 || sim.TickIndex < qaEcRestUntil)
            {
                return null;
            }

            var g = sim.ErgonRoomGeo;
            float cx = (g.MinX + g.MaxX) * .5f;
            Vector2 goalPx;

            switch (qaEcGoal & 3)
            {
                case 0: goalPx = new Vector2(cx, g.MinY + 4f); break;
                case 1: goalPx = new Vector2(cx, g.MaxY - 4f); break;
                case 2: goalPx = new Vector2(g.MinX + 30f, g.MaxY - 4f); break;
                default: goalPx = new Vector2(g.MaxX - 30f, g.MinY + 4f); break;
            }

            if (qaEcGoalTick < 0)
            {
                qaEcGoalTick = sim.TickIndex;
            }

            var goal = DragonRules.World(g, goalPx.x, goalPx.y);
            var d = goal - p.Position;
            bool there = d.sqrMagnitude < .04f, late = sim.TickIndex - qaEcGoalTick > 360; // 6 s at 60 ticks

            if (there || late)
            {
                var px = DragonRules.Px(g, p.Position);
                float feetY = (px.y + ErgonCamPictureTop - ergonCamOutT) * ErgonCamScale;
                string name = "ergon-cam-" + (qaEcShots++).ToString("00") + "-" + QaEcGoalNames[qaEcGoal & 3] + "-t" + sim.TickIndex + ".png";
                Capture(name);
                Debug.Log(FormattableString.Invariant(
                    $"[ERGON_CAM] shot={name} reached={there} map=({px.x:F0},{px.y:F0}) L={ergonCamOutL:F1} T={ergonCamOutT:F1} viewW={ErgonCamViewW:F0} feetFrameY={feetY:F0} phase2={sim.ErgonPhase2} act={sim.ErgonAction}"));
                qaEcGoal++;
                qaEcGoalTick = -1;
                qaEcRestUntil = sim.TickIndex + 240; // 4 s of the ordinary bot between goals
                return null;
            }

            return new PlayerCommand { PlayerId = id, Move = d.normalized, Run = d.magnitude > 1f };
        }
    }
}
