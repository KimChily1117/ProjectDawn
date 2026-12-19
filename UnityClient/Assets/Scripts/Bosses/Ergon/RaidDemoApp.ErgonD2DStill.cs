using System;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        static readonly bool ErgonD2DArrivalOff = Environment.GetEnvironmentVariable("PROJECT_DAWN_D2D_ARRIVAL_OFF") == "1";
        D2DStill.Source ergonD2DFeed;

        void ErgonD2DStill()
        {
            if (sim == null || !sim.IsErgon) return;
            if (ergonD2DFeed == null) ergonD2DFeed = ErgonD2DFeed;
            D2DStill.Get().Feed = ergonD2DFeed;
        }

        bool ErgonD2DFeed(out int phase, out int arrive, out float ms, out float duration)
        {
            phase = arrive = 0;
            ms = duration = 0;
            if (sim == null || !sim.IsErgon || sim.Mode != EncounterMode.Fighting || !inGame) return false;
            var q = sim.ErgonP2Var;
            if (sim.ErgonShifting)
            {
                // Capture once in the last 150ms before the room swap, including a giant-form finish.
                int left;
                if (sim.ErgonToFinal)
                {
                    phase = 3;
                    left = (sim.ErgonGiantLast ? 155 : 126) - (sim.TickIndex - q[ErgonP2Rules.PShiftTick]);
                }
                else
                {
                    if (sim.ErgonAction != ErgonP2Rules.ActShift) return false;
                    phase = 2;
                    int cut = (int)Math.Ceiling(ErgonRules.Get(ErgonP2Rules.ActShift).Start[41] * .06);
                    left = cut - (sim.TickIndex - sim.ErgonAiVar[ErgonRules.VTick]);
                }
                return left > 0 && left <= 9;
            }
            phase = sim.ErgonPhase3 ? 3 : sim.ErgonPhase2 ? 2 : 0;
            arrive = q[ErgonP2Rules.PArrive];
            if (phase == 0 || arrive <= 0) return false;
            duration = phase == 3 ? RaidSimulation.ErgonFinalWalkMs : ErgonD2DArrivalOff ? 500f : 900f;
            ms = (sim.TickIndex - arrive) * 1000f / 60f;
            return ms >= 0 && ms < duration;
        }
    }
}
