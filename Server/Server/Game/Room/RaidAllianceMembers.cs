using System;
using System.Collections.Generic;
using System.Linq;

namespace Server.Game.Room
{
    // 2026-12-06 12-player alliance part B (Nabel 꿈의 간섭): every Nabel alliance room simulates all twelve seats (owner party first, the
    //  other parties Away until they enter; RaidSimulation.Interfere.cs). A room needs the other parties' fighters at tick 0, so the alliance
    //  keeps each party's members and a profile captured once on the matching thread (the same numbers the home room reads at its start),
    //  instead of reading other rooms' live Player objects from another room thread. Server-only file (RaidRoutingTests links the pure ones).
    internal sealed class InterfereSeatProfile
    {
        public int PlayerId, CharacterId, AccountId, Job, Set, Weapon, ArmorDefence;
        public string Look = "", Name = "";
        public float PhysicalAttack, MoveSpeedScale = 1f, AttackSpeedScale = 1f;
        public (int Template, int Reinforcement)[] Equipped = Array.Empty<(int, int)>();
        public ClientSession Session;

        public static InterfereSeatProfile Capture(ClientSession session)
        {
            var owner = session.MyPlayer;
            owner.RefreshAdditionalStat();
            return new InterfereSeatProfile
            {
                PlayerId = owner.Id,
                CharacterId = owner.PlayerDbId,
                AccountId = session.AccountDbId,
                Job = owner.Info.Job,
                Look = owner.Info.Appearance ?? "",
                Name = owner.Info.Name ?? "",
                PhysicalAttack = owner.PhysicalAttack,
                MoveSpeedScale = owner.MoveSpeedScale,
                AttackSpeedScale = owner.AttackSpeedScale,
                ArmorDefence = owner.ArmorDefence,
                Set = Server.Game.Object.PcLoadoutItems.EquippedSet(owner),
                Weapon = Server.Game.Object.PcLoadoutItems.EquippedWeapon(owner),
                Equipped = owner.Inven.Items.Values.Where(i => i.Equipped).Select(i => (i.TemplateId, i.Info.Reinforcement)).ToArray(),
                Session = session
            };
        }
    }

    internal sealed partial class RaidAllianceSession
    {
        readonly InterfereSeatProfile[][] members = new InterfereSeatProfile[3][];
        // project rule (no 공대/matching split exists here): every alliance is formed by the match queue = original matching mode, so the
        //  area's-last-monster unlock applies. Flagged to the user (Docs/architecture/alliance-12p-20261206.md 3-6).
        public bool MatchingMode = true;
        readonly int[] remainingSeconds = new int[3];

        public void RegisterMembers(int party, IReadOnlyList<ClientSession> sessions)
        {
            var captured = sessions.Select(InterfereSeatProfile.Capture).ToArray();
            lock (gate)
            {
                if (party < 0 || party >= 3 || members[party] != null || captured.Length != state.Parties[party].Size)
                {
                    throw new InvalidOperationException("Invalid alliance members");
                }

                members[party] = captured;
            }
        }

        public InterfereSeatProfile[] Members(int party)
        {
            lock (gate)
            {
                return party >= 0 && party < 3 && members[party] != null
                    ? (InterfereSeatProfile[])members[party].Clone()
                    : Array.Empty<InterfereSeatProfile>();
            }
        }

        public int PartyOfPlayer(int playerId)
        {
            lock (gate)
            {
                for (int q = 0; q < 3; q++)
                {
                    if (members[q] != null && members[q].Any(m => m.PlayerId == playerId))
                    {
                        return q;
                    }
                }

                return -1;
            }
        }

        public int RoomOf(int party)
        {
            lock (gate)
            {
                return party >= 0 && party < 3 ? state.Parties[party].RoomId : 0;
            }
        }

        // the confirm window's remaining battle time of a party's dungeon (finalized simulation: time limit - elapsed)
        public void ReportRemaining(int party, int seconds)
        {
            lock (gate)
            {
                if (party >= 0 && party < 3)
                {
                    remainingSeconds[party] = Math.Max(0, seconds);
                }
            }
        }

        public int RemainingSeconds(int party)
        {
            lock (gate)
            {
                return party >= 0 && party < 3 ? remainingSeconds[party] : 0;
            }
        }

        public bool IsLeader(int party, int playerId)
        {
            lock (gate)
            {
                return party >= 0
                    && party < 3
                    && members[party] != null
                    && members[party].Length > 0
                    && members[party][0].PlayerId == playerId;
            }
        }
    }
}
