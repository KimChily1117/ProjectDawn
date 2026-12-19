using System;
using System.Collections.Generic;
using System.Linq;
namespace ProjectDawn.Combat
{
    // Server-owned domain model. Not a client command handler or a networked alliance lobby yet.
    // Room threads must enqueue their committed results onto one owning alliance thread.
    public sealed class AllianceState
    {
        private readonly int[][] _parties;
        private readonly Dictionary<long, int> _encounters = new Dictionary<long, int>();
        private readonly HashSet<long> _finished = new HashSet<long>();
        private readonly bool[] _cleared = new bool[3];

        public long Id
        {
            get;
        }

        public int ContentId
        {
            get;
        }

        public int Revision
        {
            get; private set;
        }
        public int PartyCount => _parties.Count(p => p.Length > 0);
        public bool Complete => Enumerable.Range(0, 3).All(i => _parties[i].Length == 0 || _cleared[i]);

        public AllianceState(long id, int contentId, IReadOnlyList<int> players)
        {
            if (id <= 0 || !RaidCatalog.Known(contentId))
            {
                throw new ArgumentException("Alliance identity");
            }

            if (players == null
                || players.Count < 1
                || players.Count > 12
                || players.Any(p => p <= 0)
                || players.Distinct().Count() != players.Count)
            {
                throw new ArgumentException("Alliance requires 1..12 distinct players");
            }

            Id = id;
            ContentId = RaidCatalog.Normalize(contentId);
            _parties = Enumerable.Range(0, 3).Select(i => players.Skip(i * 4).Take(4).ToArray()).ToArray();
        }

        public int[] Party(int index)
        {
            if (index < 0 || index >= 3)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return (int[])_parties[index].Clone();
        }

        public void BindEncounter(int party, long encounter)
        {
            if (party < 0
                || party >= 3
                || _parties[party].Length == 0
                || encounter <= 0
                || _cleared[party]
                || _encounters.ContainsKey(encounter)
                || _encounters.ContainsValue(party))
            {
                throw new InvalidOperationException("Invalid or duplicate alliance encounter");
            }

            _encounters.Add(encounter, party);
        }

        // Call only after the server commits the corresponding encounter victory.
        public bool ApplyCommittedVictory(long alliance, long encounter)
        {
            if (alliance != Id || !_encounters.TryGetValue(encounter, out var party) || !_finished.Add(encounter))
            {
                return false;
            }

            _cleared[party] = true;
            Revision++;
            return true;
        }

        // Prototype cooperation rule, not claimed to be the original game's formula.
        public int SupportStacks(int party)
        {
            if (party < 0 || party >= 3 || _parties[party].Length == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(party));
            }

            return Enumerable.Range(0, 3).Count(i => i != party && _cleared[i]);
        }
    }
}
