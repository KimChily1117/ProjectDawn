using System;
using System.Linq;
using DnfRaidDemo;

namespace ProjectDawn.Network
{
    // Visual state only. Reuses the bounded deterministic projection already calculated
    // for the local player; it never publishes a second combat state to the server.
    internal static class NabelObjectivePresentation
    {
        public static void Apply(RaidSimulation final, RaidSimulation prediction, RaidSimulation display)
        {
            if (!final.IsNabel || final.NabelMechanicKind != prediction.NabelMechanicKind ||
               final.NabelMechanicStartTick != prediction.NabelMechanicStartTick)
            {
                return;
            }

            for (int i = 0; i < display.NabelObjectives.Count; i++)
            {
                var source = final.NabelObjectives[i];

                if (!source.Active)
                {
                    continue;
                }

                var next = prediction.NabelObjectives.FirstOrDefault(o => o.Id == source.Id && o.Active && o.Kind == source.Kind &&
                                    o.OwnerId == source.OwnerId && o.Progress == source.Progress && o.RoomId == source.RoomId);

                if (next == null || !TimerMotion(source, next))
                {
                    continue;
                }

                var visual = next.Clone();
                visual.Active = source.Active;
                visual.Hp = source.Hp;
                visual.MaxHp = source.MaxHp;
                visual.Required = source.Required;
                visual.Progress = source.Progress;
                display.NabelObjectives[i] = visual;
            }
        }

        // v118: predicted monster reactions. The projection is re-run from every confirmed snapshot with the local inputs
        //  the server has not answered yet, so this is predict -> server check -> roll back: a hit the server refuses or
        //  resolves differently simply is not in the next projection and the monster returns to the confirmed state.
        //  Shown from the prediction: a monster the local player's own contact hit inside the predicted window, and any
        //  monster whose reaction (hit stun 2, air, lying, dead body) is running -- that motion is a timer of the
        //  simulation and is drawn on the display tick, so the body no longer snaps back when the confirmation arrives.
        //  Still confirmed only: idle / walking / attacking monsters (they depend on the other players' inputs), room
        //  clears, rewards and every other combat decision.
        // 2026-12-01 nabel-stutter, switch `solo` (RaidPresentationTimeline.PredictSoloMobs, default off): a monster's walking and attacking
        //  depend on the players' inputs only -- with one player in the raid those are the local inputs the projection already replays, so
        //  every monster can be drawn from the projection, on the display tick (one step a tick), instead of from the confirmed state
        //  (which arrives in 2-4 tick batches: StutterLab). HP of a monster the local player did not hit stays the confirmed HP.
        public static void ApplyMobs(
            RaidSimulation final,
            RaidSimulation prediction,
            RaidSimulation display,
            System.Collections.Generic.HashSet<int> ownHits,
            bool solo = false)
        {
            if (!final.IsNabel || !final.NabelCorridor || !prediction.NabelCorridor)
            {
                return;
            }

            for (int i = 0; i < display.NabelObjectives.Count && i < final.NabelObjectives.Count; i++)
            {
                var source = final.NabelObjectives[i];

                if (source.Kind != NabelObjectiveKind.CorridorMob)
                {
                    continue;
                }

                var next = prediction.NabelObjectives.FirstOrDefault(o => o.Id == source.Id
                    && o.Kind == source.Kind
                    && o.RoomId == source.RoomId);

                if (next == null)
                {
                    continue;
                }

                bool reacting = next.State == 2
                    || next.State == RaidSimulation.MobAir
                    || next.State == RaidSimulation.MobLying
                    || next.State == RaidSimulation.MobDead;

                if (ownHits.Contains(source.Id) || reacting)
                {
                    display.NabelObjectives[i] = next.Clone();
                }
                else if (solo && source.Active && next.Active)
                {
                    var moving = next.Clone();
                    moving.Hp = source.Hp;
                    moving.MaxHp = source.MaxHp;
                    display.NabelObjectives[i] = moving;
                }
            }

            foreach (var e in prediction.Events)
            {
                if (e.Kind == "NabelMobDown"
                    && ownHits.Contains((int)e.Value)
                    && !display.Events.Any(d => d.Kind == "NabelMobDown" && d.Value == e.Value))
                {
                    display.Events.Add(e.Clone());
                }
            }
        }

        static bool TimerMotion(NabelObjective source, NabelObjective next)
        {
            switch (source.Kind)
            {
                case NabelObjectiveKind.AnimaSphere:
                    // A new reflection requires a successful guard: wait for confirmation.
                    return next.State != RaidSimulation.AnimaSplitReflected || source.State == RaidSimulation.AnimaSplitReflected;
                case NabelObjectiveKind.AnimaAntiMatter:
                case NabelObjectiveKind.AnimaTracker:
                    return true;
                case NabelObjectiveKind.AnimaTarget:
                    return source.State <= 2 && next.State <= 2;
                case NabelObjectiveKind.AnimaPickup:
                    return next.State <= 1;
                case NabelObjectiveKind.AnimaPathMarker:
                    return source.State >= 1 && next.State >= 1;
                default:
                    return false;
            }
        }
    }
}
