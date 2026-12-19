using System;
using System.Linq;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;

namespace Server.Game.Room
{
    public partial class GameRoom
    {
        readonly RaidResultSummary _raidSummary = new RaidResultSummary();
        long _contributionSequence;

        void RecordRaidContribution(CombatEvent e)
        {
            // Only irreversible events drained from the authority, never preview/replay events.
            if (e.Sequence <= _contributionSequence)
            {
                return;
            }

            _contributionSequence = e.Sequence;

            while (_raidSummary.Members.Count < _raidRoster.Length)
            {
                var m = new RaidContribution { Slot = _raidSummary.Members.Count };
                m.BossDamage.Add(new long[] { 0, 0, 0 });
                _raidSummary.Members.Add(m);
            }

            int target = Array.FindIndex(_raidPlayers, p => p.Id == e.Target);
            int source = e.SourceSlot;

            if (e.Kind == "ContentDamage" && target < 0 && source >= 0 && source < _raidSummary.Members.Count)
            {
                _raidSummary.Members[source].BossDamage[Math.Max(0, Math.Min(2, e.BossStage))] += Math.Max(0, e.Damage);
            }

            if (e.Kind == "ContentMuseHeal" && source >= 0 && source < _raidSummary.Members.Count)
            {
                _raidSummary.Members[source].Healing += Math.Max(0, e.Damage);
            }

            if (target >= 0 && (e.Kind == "ContentParry" || e.Kind == "ContentGuardBlock"))
            {
                _raidSummary.Members[target].Guards++;
            }

            if (target >= 0 && e.Kind == "ContentDamage")
            {
                _raidSummary.Members[target].DamageTaken += Math.Max(0, e.Damage);
            }
        }

        string FinalRaidSummaryJson()
        {
            _raidSummary.ContentId = RaidDefinitionId;
            _raidSummary.ElapsedMs = _raid.Engine.FinalSnapshot.Tick * RaidContentRules.Timing().TickUs / 1000;
            return Google.Protobuf.JsonFormatter.Default.Format(_raidSummary);
        }
    }
}
