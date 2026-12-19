using System;
using ProjectDawn.Combat;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-11 QA only (PROJECT_DAWN_QA_ERGON_SOLVE=1, default OFF): in 은자 에르곤 극 the auto bot walks like a player into a Loop
    //  moon-stone pillar's mark radius (RaidSimulation.ErgonPillarCandidate: engine distance < 90), and once marked (a live finder row of
    //  its own) to its pillar's hidden gimmick monster (the T2 solve radius 70); elsewhere the ordinary auto bot plays. Inputs only (Move +
    //  Run): the server decides marks, sightings and the solve. Captures go through the presenter QA hooks (IBossQaHooks.Capture):
    //  ergon-solve-1-mark, -2-arrow (1.2 s later: the finder's arc), -3-hidden (the hidden monster recorded for this player = visible),
    //  -4-solve (Last), -5-after (1.5 s after the solve) and -6-act<id> (the boss's next action after the solve). Log lines [QA_ERGON_SOLVE].
    //  p1check: every chain gets its own round number (ergon-solve-r<n>-...: a second pillar pattern no longer overwrites the first), and
    //  each new boss action of the MP4 chain / its groggy / Escape is captured once 1.2 s and 4 s after it starts (ergon-act<id>-a / -b-t<tick>).
    public sealed partial class RaidDemoApp
    {
        static readonly bool QaErgonSolve = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ERGON_SOLVE") == "1";
        int qaEsStage, qaEsStageTick, qaEsSolveAct = -1, qaEsLastLog = -1000, qaEsRound = 1, qaEsAct = -1, qaEsActTick, qaEsActShots;

        PlayerCommand QaErgonSolveCommand()
        {
            if (!sim.IsErgon || net == null)
            {
                return null;
            }

            int id = net.LocalPlayerId;
            var p = sim.Players.Find(x => x.Id == id);

            if (p == null || p.Hp <= 0)
            {
                return null;
            }

            int f = sim.ErgonFinderOf(p.Id);
            int target = -1;

            for (int j = 0; j < ErgonObjRules.Cap && target < 0; j++)
            {
                int k = sim.ErgonObjKind(j);

                if (f < 0 && (k == ErgonObjRules.Pillar || k == ErgonObjRules.PillarDirect) && sim.ErgonObjField(j, ErgonObjRules.Cur) == ErgonObjRules.PLoop)
                {
                    target = j;
                }
                else if (f >= 0 && k == ErgonObjRules.Hidden && (int)sim.ErgonObjP(j, 1) == (int)sim.ErgonObjP(f, 1))
                {
                    target = j;
                }
            }

            QaErgonSolveCaptures(p, f);
            QaErgonActCaptures();

            if (sim.TickIndex - qaEsLastLog >= 60)
            {
                qaEsLastLog = sim.TickIndex;
                Debug.Log(FormattableString.Invariant($"[QA_ERGON_SOLVE] tick={sim.TickIndex} act={sim.ErgonAction} finder={f} target={target} stage={qaEsStage} x={p.Position.x:F2} y={p.Position.y:F2} hp={p.Hp}"));
            }

            if (target < 0)
            {
                return null;
            }

            var goal = RaidSimulation.ErgonAt(sim.ErgonObjX(target), sim.ErgonObjY(target));
            var d = goal - p.Position;
            var c = new PlayerCommand { PlayerId = id };

            if (d.sqrMagnitude > .0004f)
            {
                c.Move = d.normalized;
                c.Run = d.magnitude > 1f;
            }

            return c;
        }

        // MP4 chain (234..241), Escape (243): two captures per action, 1.2 s and 4 s after its start
        void QaErgonActCaptures()
        {
            int act = sim.ErgonAction;

            if (act != qaEsAct)
            {
                qaEsAct = act;
                qaEsActTick = sim.TickIndex;
                qaEsActShots = 0;
            }

            bool wanted = sim.ErgonGazeTicksLeft > 0 || act >= ErgonRules.ActMP4_1 && act <= ErgonRules.ActMP4Groggy || act == ErgonRules.ActEscape;

            if (!wanted || qaEsActShots >= 2 || sim.TickIndex - qaEsActTick < (qaEsActShots == 0 ? 72 : 240))
            {
                return;
            }

            string name = "ergon-act" + act + (qaEsActShots == 0 ? "-a" : "-b") + "-t" + sim.TickIndex;
            qaEsActShots++;
            Debug.Log("[QA_ERGON_SOLVE] capture " + name + " act=" + act);
            BossQa.Capture(name + ".png");
        }

        void QaErgonSolveCaptures(PlayerState p, int f)
        {
            int hidden = -1, hiddenState = -1;

            for (int j = 0; j < ErgonObjRules.Cap; j++)
            {
                if (sim.ErgonObjKind(j) == ErgonObjRules.Hidden && sim.ErgonObjField(j, ErgonObjRules.Aux2) == p.Id + 1)
                {
                    hidden = j;
                    hiddenState = sim.ErgonObjField(j, ErgonObjRules.Cur);
                }
            }

            void Shot(int stage, string name)
            {
                qaEsStage = stage;
                qaEsStageTick = sim.TickIndex;
                name = name.Replace("ergon-solve-", "ergon-solve-r" + qaEsRound + "-");
                Debug.Log("[QA_ERGON_SOLVE] capture " + name + " tick=" + sim.TickIndex + " act=" + sim.ErgonAction);
                BossQa.Capture(name + ".png");
            }

            if (qaEsStage == 0 && f >= 0)
            {
                Shot(1, "ergon-solve-1-mark");
            }
            else if (qaEsStage == 1 && sim.TickIndex - qaEsStageTick >= 72)
            {
                Shot(2, "ergon-solve-2-arrow");
            }
            else if (qaEsStage == 2 && hidden >= 0 && hiddenState == ErgonObjRules.HStay)
            {
                Shot(3, "ergon-solve-3-hidden");
            }
            else if (qaEsStage == 3 && hidden >= 0 && hiddenState == ErgonObjRules.HLast)
            {
                qaEsSolveAct = sim.ErgonAction;
                Shot(4, "ergon-solve-4-solve");
            }
            else if (qaEsStage == 4 && sim.TickIndex - qaEsStageTick >= 90)
            {
                Shot(5, "ergon-solve-5-after");
            }
            else if (qaEsStage == 5 && sim.ErgonAction != qaEsSolveAct)
            {
                Shot(6, "ergon-solve-6-act" + sim.ErgonAction);
            }
            else if (qaEsStage == 6 && f < 0 && sim.TickIndex - qaEsStageTick >= 600)
            {
                qaEsStage = 0; // the next pillar pattern
                qaEsRound++;
            }
        }
    }
}
