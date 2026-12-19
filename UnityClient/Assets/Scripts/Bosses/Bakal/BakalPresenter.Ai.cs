using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-30 original Bakal normal-attack AI, stage 1 (sim: RaidSimulation.BakalAi.cs). The client draws only:
    //  * the action body: BakalActDef.Art -> Resources/BakalOriginal "bko_<art>" (+ _back / _front layer stacks), at the sim's clip ms
    //    (RaidDemoApp.BakalOriginal.cs DrawBakalOriginalBody), and
    //  * each action's [CREATE SIMPLE WARNING] with the original SimpleWarning BOX art (DrawSimpleWarningBox): origin = the boss's feet when the
    //    warning was created (sim V[W0*] / V[W1*]), PARENT x forward by the action's facing, y map px; BOX = from the origin forward w, h centred.
    //    A warning without [TYPE] (engine default 미확인 U7 / U2) is drawn as a BOX too (reading).
    //  Reads only BakalAiVar / Boss (copied by DawnRaidTransport). No allocation in the draw path.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        { // phase 5f: moved from RaidDemoApp
            void DrawBakalAiWarnings()
            {
                if (A.sim == null || A.sim.IsNabel || A.sim.InDragonBossRoom || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                var d = A.sim.BakalAiDef;

                if (d == null || d.Warns.Length == 0)
                {
                    return;
                }

                float t = (A.PresentationVisualTick - A.sim.BakalAiTick) / 60f;
                int f = A.sim.BakalAiFacing;

                for (int k = 0, wi = 0; k + 7 < d.Warns.Length && wi < 2; k += 8, wi++)
                {
                    float age = t - d.Warns[k] / 1000f, time = d.Warns[k + 5] / 1000f, post = d.Warns[k + 6] / 1000f;

                    if (age < 0 || age > time + post)
                    {
                        continue;
                    }

                    float w = d.Warns[k + 3], h = d.Warns[k + 4];
                    var origin = A.sim.BakalAiWarnOrigin(wi);
                    var centre = origin + new Vector2(
                        f * (d.Warns[k + 1] + w * .5f) / BakalAiRules.PxX,
                        -d.Warns[k + 2] / BakalAiRules.PxY);
                    var at = A.ScreenAt(centre, 0);
                    var saved = A.MapSpace(at);

                    // 2026-12-03 user: "바칼 1페이즈 워닝사인만 타원형" -> phase-1 Bakal warnings are the original ellipse over the same footprint
                    //  (RaidDemoApp.BakalWarnEllipse.cs; hit areas stay the data boxes); phase 2 and every other monster keep the box art
                    if (d.Phase == 1)
                    {
                        DrawBakalWarningShape(at, w, h, age, time, post, 0);
                    }
                    else
                    {
                        A.DrawSimpleWarningBox(at, w, h, age, time, post, 0);
                    }

                    GUI.matrix = saved;
                }
            }
        }
    }
}
