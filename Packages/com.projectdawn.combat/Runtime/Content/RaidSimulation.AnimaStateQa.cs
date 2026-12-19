#nullable disable
using System;
using System.Linq;
namespace DnfRaidDemo
{
    // v174 QA only (default OFF): makes the Anima phase-1 body states happen in a real matched raid so that live clients can be checked.
    // Switch: the environment variable PROJECT_DAWN_QA_ANIMA_STATES=1 of the process that runs the simulation. It is meant for the
    // LOCAL SERVER ONLY (Tools/Research/Run-Nabel4Trace.ps1 -AnimaStateQa): clients do not set it, so each forced change reaches
    // them through confirmed state exactly like another player's hit / parry / solve would (never from their own replay).
    // No rule is changed: every step calls the entry function the rule itself calls --
    //   1. neutralize     BeginStagger()            once, 10 s after the incoming ended (as if the gauge had been broken then)
    //   2. parry groggy   AnimaAtt2Parried()        the first low attack after that is the diagonal spear; its violet slash counts as parried
    //   3. gimmick groggy the gimmick's own success branch: tracker targets broken 5 s into the cast, the split's success 6 s into
    //                     its preparation, the path counted as connected when it ends
    // Without the variable none of this runs (NabelContentTests: AnimaStateQaChecks).
    public partial class RaidSimulation
    {
        public static bool AnimaStateQa = ReadAnimaStateQa();

        static bool ReadAnimaStateQa()
        {
            try
            {
                return Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_ANIMA_STATES") == "1";
            }
            catch
            {
                return false;
            }
        }
        public const int AnimaStateQaNeutralizeTick = 600, AnimaStateQaTrackerTick = 300, AnimaStateQaSplitTick = 360;

        void UpdateAnimaStateQa()
        {
            if (!AnimaStateQa || !AnimaAiActive || NabelTransition || NabelPhaseTransitionActive || Boss.Hp <= 0)
            {
                return;
            }

            if ((AnimaMidOrder >> 8) == 0)
            {
                AnimaMidOrder = 1 << 8; // v175: every mid slot = Attack_6, so the tracker gimmick comes first (25 s)
            }

            // 1. the incoming's end = AnimaHighReadyTick - AnimaHighTimerTicks until the first high attack re-arms the timer
            if (NabelNeutralizeCount == 0 && AnimaHighCount == 0 && AnimaHighReadyTick > 0 && AnimaHighReadyTick != int.MaxValue
               && TickIndex >= AnimaHighReadyTick - AnimaHighTimerTicks + AnimaStateQaNeutralizeTick && Boss.StaggerTime <= 0 && !ProtectedVolleyActive)
            {
                BeginStagger();
                return;
            }

            // 2. the violet slash on its first active tick
            if (TickIndex >= AnimaAtt2GroggyUntil && !NabelMechanicVulnerable)
            {
                for (int i = 0; i < Zones.Count; i++)
                {
                    var z = Zones[i];

                    if (z.Tag == AnimaDsSlash && z.Age >= z.Telegraph && z.Age < z.Telegraph + z.ActiveTime)
                    {
                        AnimaAtt2Parried();
                        return;
                    }
                }
            }

            // 3a. tracker (Attack_6): every target that has landed breaks as if its tracker had hit it
            if (NabelMechanicKind == 7 && TickIndex >= NabelMechanicStartTick + AnimaTrackerIntroTicks + AnimaStateQaTrackerTick)
            {
                foreach (var target in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaTarget
                    && o.State == 2
                    && o.Progress == 0)
                    .ToArray())
                {
                    var pickup = NabelObjectives.First(o => o.Kind == NabelObjectiveKind.AnimaPickup && o.Direction == target.Id);
                    var tracker = NabelObjectives.First(o => o.Kind == NabelObjectiveKind.AnimaTracker && o.Direction == target.Id);

                    foreach (var zone in Zones.Where(q => q.Tag == "NabelAnimaTrackerLanding" && q.SourceAction == tracker.Id).ToArray())
                    {
                        RemoveZone(zone);
                    }

                    tracker.Active = false;
                    pickup.Active = false;
                    target.Progress = 1;
                    target.Hp = 0;
                    target.Counter = 0;
                    NabelMechanicProgress++;
                    TrackerState(target, 3, TickIndex, TickIndex + AnimaTrackerBreakWaveTicks + AnimaTrackerWaveTicks);
                    Emit("NabelMechanicProgress", target.Position, NabelMechanicProgress, -1);
                    Emit("NabelObjectiveBroken", target.Position, target.Id, -1);
                }
            }

            // 3b. split (Attack_8): the success branch straight from the preparation
            if (NabelMechanicKind == 8 && NabelMechanicPulse == -1 && TickIndex >= NabelMechanicStartTick + AnimaStateQaSplitTick)
            {
                BeginAnimaSplitSuccess();
            }
            // 3c. path (Attack_12): FinishAnimaPath reads the switch
        }
    }
}
