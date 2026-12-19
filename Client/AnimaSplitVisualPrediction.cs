using System;
using System.Collections.Generic;
using System.Linq;
using DnfRaidDemo;

namespace ProjectDawn.Network
{
    // A disposable display projection, never a server checkpoint. Only currently
    // confirmed attack schedules and replayed local guard inputs may predict a split.
    internal sealed class AnimaSplitVisualPrediction
    {
        sealed class Split
        {
            public int Id, Tick;
            public NabelObjective Parent;
            public CombatEvent Event;
            public NabelObjective[] Children;
        }
        readonly RaidSimulation final;
        readonly int slot;
        readonly HashSet<int> confirmedZones;
        readonly Dictionary<int, NabelObjective> originals;
        readonly Dictionary<int, Split> splits = new Dictionary<int, Split>();

        public AnimaSplitVisualPrediction(RaidSimulation final, int slot)
        {
            this.final = final;
            this.slot = slot;
            confirmedZones = new HashSet<int>(final.Zones.Where(z => !z.FromPlayer
                && (z.Tag == AnimaSlashRules.Tag || z.Tag == "NabelAnimaSplitLanding"))
                .Select(z => z.Id));
            originals = final.NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSphere).ToDictionary(o => o.Id);
        }
        public bool Scope => final.IsNabel;
        public bool Track => Scope && final.NabelMechanicKind == 8 && originals.Count > 0 && confirmedZones.Count > 0;

        public AttackZone[] Before(RaidSimulation prediction) => prediction.Zones.Where(z => confirmedZones.Contains(z.Id)).ToArray();

        public void Observe(RaidSimulation prediction, AttackZone[] before, ISet<int> replayedGuards)
        {
            foreach (var source in originals.Values)
            {
                if (splits.ContainsKey(source.Id))
                {
                    continue;
                }

                var after = prediction.NabelObjectives.FirstOrDefault(o => o.Id == source.Id && o.Kind == source.Kind);

                if (after == null || after.Active)
                {
                    continue;
                }

                var e = prediction.Events.LastOrDefault(v => v.Kind == "AnimaSphereSplit" && v.Age < .001f && v.TargetId == source.OwnerId &&
                      (int)v.Value == source.Progress && v.RoomId == source.RoomId && (v.Position - after.Position).sqrMagnitude < .0001f);

                if (e == null)
                {
                    continue;
                }

                // A remote owner's movement is not predicted here, so a remote ball's tracked
                // position can cross a line that the server never sees it cross. Predicting
                // that split caused visible split-then-restore flicker; wait for confirmation.
                bool line = source.OwnerId == slot && before.Any(z => z.Tag == AnimaSlashRules.Tag && z.SourceAction != 601655 && z.RoomId == source.RoomId &&
                 z.Age >= z.Telegraph && z.Age < z.Telegraph + z.ActiveTime && RaidSimulation.AnimaSphereLineHit(
                     z,
                     after,
                     prediction.TickIndex));
                bool parry = prediction.Events.Where(v => v.Kind == "Parry"
                    && v.Age < .001f
                    && replayedGuards.Contains(v.TargetId)
                    && v.TargetId >= 0
                    && v.TargetId < prediction.Players.Count)
                    .Any(v =>
                  before.Any(z => z.Tag == "NabelAnimaSplitLanding" && z.GuardCue == 2 && z.SourceAction == source.Id && z.RoomId == source.RoomId &&
                   z.Age >= z.Telegraph && z.Age < z.Telegraph + z.ActiveTime && RaidSimulation.Intersects(
                       z,
                       prediction.Players[v.TargetId].Position,
                       RaidSimulation.PlayerHurtboxHalfSize)));

                if (!line && !parry)
                {
                    continue;
                }

                splits[source.Id] = new Split
                {
                    Id = source.Id,
                    Tick = prediction.TickIndex,
                    Parent = after.Clone(),
                    Event = e,
                    Children = source.Progress == 1 ? prediction.NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSphere && o.Progress == 2 &&
                      o.Direction == source.Direction && o.OwnerId == source.OwnerId && o.SpawnTick == prediction.TickIndex && !originals.ContainsKey(o.Id)).Select(o => o.Clone()).ToArray() : Array.Empty<NabelObjective>()
                };
            }
        }

        static string Key(NabelObjective o) => "anima-split/" + o.Id + "/" + o.SpawnTick;

        public void Apply(RaidSimulation prediction, RaidSimulation display, float lead)
        {
            // Advance already-confirmed split effects to the same presentation clock so
            // confirmation never restarts the animation. Stable IDs also dedupe sound.
            var matched = new HashSet<int>();

            foreach (var e in display.Events.Where(e => e.Kind == "AnimaSphereSplit"))
            {
                var match = final.NabelObjectives.Where(o => !o.Active && o.Kind == NabelObjectiveKind.AnimaSphere && o.OwnerId == e.TargetId &&
                 o.Progress == (int)e.Value && o.RoomId == e.RoomId && !matched.Contains(o.Id) && (o.Position - e.Position).sqrMagnitude < .0001f).OrderBy(o => o.Id).FirstOrDefault();

                if (match != null)
                {
                    matched.Add(match.Id);
                    e.FeedbackKey = Key(match);
                }

                e.Age += lead;
                e.PresentationClock = true;
            }

            foreach (var split in splits.Values)
            {
                int index = display.NabelObjectives.FindIndex(o => o.Id == split.Id
                    && o.Active
                    && o.Kind == NabelObjectiveKind.AnimaSphere);

                if (index < 0)
                {
                    continue;
                }

                var parent = split.Parent.Clone();
                parent.Hp = display.NabelObjectives[index].Hp;
                parent.MaxHp = display.NabelObjectives[index].MaxHp;
                display.NabelObjectives[index] = parent;
                display.Zones.RemoveAll(z => z.Tag == "NabelAnimaSplitLanding" && z.SourceAction == split.Id && z.RoomId == parent.RoomId);
                var e = split.Event.Clone();
                e.FeedbackKey = Key(parent);
                e.PresentationClock = true;
                display.Events.Add(e);

                foreach (var child in split.Children)
                {
                    if (display.NabelObjectives.Any(o => o.Id == child.Id))
                    {
                        continue;
                    }

                    var current = prediction.NabelObjectives.FirstOrDefault(o => o.Id == child.Id && o.Active && o.SpawnTick == split.Tick);
                    display.NabelObjectives.Add((current ?? child).Clone());
                }
            }
        }
    }
}
