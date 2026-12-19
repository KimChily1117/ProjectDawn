using Google.Protobuf.Protocol;
using Server.Game.Room;
using Server.Monitoring;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Server.Game.Match
{
    public class MatchManager
    {
        public static MatchManager Instance { get; } = new MatchManager();

        private const int RequiredPartySize = 4;
        private const int MaxPartySize = 12;
        private static readonly TimeSpan MatchTicketLifetime = TimeSpan.FromMinutes(5);

        private readonly object _lock = new object();
        private readonly IMatchQueueStore _queueStore = new InMemoryMatchQueueStore();
        private readonly Dictionary<int, MatchParty> _partiesByPlayerId = new Dictionary<int, MatchParty>();
        private int _partyId = 1;

        private MatchManager()
        {
        }

        public void RequestMatch(ClientSession session, int requestedSize = 0, int requestedContent = 0, bool squad = false, int forestStart = 0)
        {
            if (squad)
            {
                requestedSize = 1; // Squad mode is a solo entry; the room adds the three bots
            }

            if (session != null && !session.RaidMatchRequested)
            {
                session.SquadMode = squad;
            }

            int contentId = ProjectDawn.Combat.RaidCatalog.Normalize(requestedContent);

            if (!ProjectDawn.Combat.RaidCatalog.Playable(contentId))
            {
                if (session != null)
                {
                    SendCreateRoomReject(session, "RaidContentUnavailable");
                }

                return;
            }

            int partySize = requestedSize == 0 ? RequiredPartySize : requestedSize;

            if (partySize < 1 || partySize > MaxPartySize || (partySize != 4 && session?.RaidProtocolVersion != 3))
            {
                if (session != null)
                {
                    SendCreateRoomReject(session, "InvalidPartySize");
                }

                return;
            }

            if (IsValidSession(session) == false)
            {
                Console.WriteLine($"[MATCH] Request rejected. Reason=InvalidSession, SessionId={session?.SessionId ?? 0}");
                RecordMatchRejected("InvalidSession", null, null, null);
                return;
            }

            if (session.IsTransferring)
            {
                Console.WriteLine($"[MATCH] Request rejected. Reason=Transferring, SessionId={session.SessionId}, PendingRoomId={session.PendingRoomId}");
                RecordMatchRejected("Transferring", session.MyPlayer?.Id, session.MyPlayer?.Info?.Name, null);
                return;
            }

            if (session.RaidProtocolVersion > 0 && (session.AccountDbId <= 0 || session.MyPlayer.Room?.RoomType != RoomType.Town))
            {
                SendCreateRoomReject(session, "RaidRequiresAuthenticatedTownPlayer");
                return;
            }

            if (contentId == ProjectDawn.Combat.RaidCatalog.Nabel &&
                (session.MyPlayer?.IsInPublicTownArea != true || session.MyPlayer.Info.PosInfo == null ||
                 !DnfRaidDemo.TownTravelRules.IsNabelDeparture(session.MyPlayer.Info.PosInfo.PosX, session.MyPlayer.Info.PosInfo.PosY)))
            {
                SendCreateRoomReject(session, "NabelRequiresBoundaryDeparture");
                return;
            }

            if (contentId == ProjectDawn.Combat.RaidCatalog.Bakal
                && session.MyPlayer?.Info.PosInfo != null
                && (DnfRaidDemo.TownTravelRules.IsNabelDeparture(session.MyPlayer.Info.PosInfo.PosX, session.MyPlayer.Info.PosInfo.PosY)
                    || DnfRaidDemo.HendonTown.IsHendon(session.MyPlayer.Info.PosInfo.PosX) // 2026-12-08 Hendon Myre is a plain town
                    || DnfRaidDemo.VillageOfLightTown.IsVillage(session.MyPlayer.Info.PosInfo.PosX))) // 2026-12-11 아름골 departs content 4 only
            {
                SendCreateRoomReject(session, "BakalRequiresOutpostDeparture");
                return;
            }

            // 2026-12-11 깨어난 숲 (극) (RaidCatalog.Ergon): departs from the 극 waiting area of 아름골 (town 198 area 3
            //  ForestOfAwakening_Ex_Wait.map, VillageOfLightTown.ErgonDepartureAt), where the original's semi raid starts (NPC 아샤 100002577
            //  [start semi raid]). Party 1..4 with normal matching, solo allowed (PROJECT RULE: the original semi raid party flow is not built);
            //  4 = Hermitage_Extreme_1.dgn [limit party count] 4.
            if (contentId == ProjectDawn.Combat.RaidCatalog.Ergon
                && (partySize > 4 || session.MyPlayer?.IsInPublicTownArea != true || session.MyPlayer.Info.PosInfo == null
                    || !DnfRaidDemo.VillageOfLightTown.ErgonDepartureAt(session.MyPlayer.Info.PosInfo.PosX, session.MyPlayer.Info.PosInfo.PosY)))
            {
                SendCreateRoomReject(session, "ErgonRequiresWaitingAreaDeparture");
                return;
            }

            // 2026-12-08 수련의 방: a solo entry from the door in Hendon Myre (HendonTown.TrainingDoorAt); no bots
            if (contentId == ProjectDawn.Combat.RaidCatalog.Training
                && (partySize != 1 || squad || session.MyPlayer?.Info.PosInfo == null
                    || !DnfRaidDemo.HendonTown.TrainingDoorAt(session.MyPlayer.Info.PosInfo.PosX, session.MyPlayer.Info.PosInfo.PosY)))
            {
                SendCreateRoomReject(session, "TrainingRequiresHendonDoor");
                return;
            }

            MatchProfile profile = null;
            string rejectReason = null;

            if (MatchProfileProvider.TryBuild(
                session,
                session.RaidProtocolVersion == 3
                    ? MatchMode.BakalCombatV3
                    : session.RaidProtocolVersion == 1 ? MatchMode.BakalCombatV1 : MatchMode.Bakal,
                RoomType.Bakal,
                out profile,
                out rejectReason) == false)
            {
                if (profile != null && rejectReason == "MissingRequiredEquipment")
                {
                    Console.WriteLine($"[MATCH] Request rejected. Reason={rejectReason}, PlayerId={profile.PlayerId}, PlayerName={profile.PlayerName}, HasWeapon={profile.HasEquippedWeapon}, HasArmor={profile.HasEquippedArmor}");
                }
                else
                {
                    Console.WriteLine($"[MATCH] Request rejected. Reason={rejectReason ?? "InvalidMatchProfile"}, SessionId={session.SessionId}");
                }

                RecordMatchRejected(
                    rejectReason ?? "InvalidMatchProfile",
                    profile?.PlayerId,
                    profile?.PlayerName,
                    profile?.QueueKey?.ToString());
                SendCreateRoomReject(session, rejectReason ?? "InvalidMatchProfile", profile?.PlayerName);
                return;
            }

            profile.QueueKey.PartySize = partySize;
            profile.QueueKey.RaidContentId = contentId;

            if (contentId == ProjectDawn.Combat.RaidCatalog.Ergon && (forestStart == 1 || forestStart == 2))
            {
                int reached = Server.Game.Storage.ForestProgress.Reached(
                    new Server.Game.Storage.ForestProgress.Member(session.MyPlayer.PlayerDbId, session.MyPlayer.Info.Name, squad));
                if (reached > 1 && forestStart == 1)
                {
                    session.Send(new S_CreateRoom { ResponseCode = 4, PartySize = partySize, RaidContentId = contentId, ForestPhase = reached });
                    return;
                }

                profile.QueueKey.StartPhase = reached;
            }

            MatchTicket ticket = CreateTicket(session, profile);
            MatchParty matchedParty = null;

            lock (_lock)
            {
                if (_partiesByPlayerId.ContainsKey(ticket.PlayerId))
                {
                    Console.WriteLine($"[MATCH] Request ignored. Reason=AlreadyInParty, SessionId={session.SessionId}, PlayerId={ticket.PlayerId}");
                    RecordMatchRejected("AlreadyInParty", ticket.PlayerId, ticket.PlayerName, ticket.QueueKey?.ToString());
                    return;
                }
                _queueStore.CleanupExpired(DateTime.UtcNow);

                if (_queueStore.ContainsSession(ticket.SessionId) || _queueStore.ContainsPlayer(ticket.PlayerId))
                {
                    Console.WriteLine($"[MATCH] Request ignored. Reason=AlreadyWaiting, SessionId={session.SessionId}, PlayerId={ticket.PlayerId}");
                    RecordMatchRejected("AlreadyWaiting", ticket.PlayerId, ticket.PlayerName, ticket.QueueKey?.ToString());
                    return;
                }

                if (_queueStore.Enqueue(ticket) == false)
                {
                    Console.WriteLine($"[MATCH] Request ignored. Reason=AlreadyWaiting, SessionId={session.SessionId}, PlayerId={ticket.PlayerId}");
                    RecordMatchRejected("AlreadyWaiting", ticket.PlayerId, ticket.PlayerName, ticket.QueueKey?.ToString());
                    return;
                }

                session.RaidMatchRequested = true;
                session.ForestStartPhase = ticket.QueueKey.StartPhase;
                Console.WriteLine($"[MATCH] Ticket created. Player={ticket.PlayerName}, PlayerId={ticket.PlayerId}, Level={ticket.Level}, LevelBucket={ticket.LevelBucket}, Mmr={ticket.Mmr}, MmrBucket={ticket.MmrBucket}, HasWeapon={ticket.HasEquippedWeapon}, HasArmor={ticket.HasEquippedArmor}, QueueKey={ticket.QueueKey}");
                RecentEventBuffer.Add(new RecentEventSnapshot
                {
                    Type = "MatchAccepted",
                    PlayerId = ticket.PlayerId,
                    PlayerName = ticket.PlayerName,
                    QueueKey = ticket.QueueKey?.ToString(),
                    RoomType = ticket.TargetRoomType.ToString(),
                    OccurredAtUtc = ticket.CreatedAt,
                    Detail = $"Player={ticket.PlayerName}, QueueKey={ticket.QueueKey}"
                });

                SendCreateRoom(session, partySize, contentId);

                matchedParty = TryCreateMatchedParty(ticket.QueueKey);
            }

            if (matchedParty == null)
            {
                Console.WriteLine($"[MATCH] Waiting for party member. SessionId={session.SessionId}, PlayerId={ticket.PlayerId}, PlayerName={ticket.PlayerName}, QueueKey={ticket.QueueKey}, QueueCount={_queueStore.Count(ticket.QueueKey)}/{partySize}");
                return;
            }

            AutoStartPartyTransfer(matchedParty);
        }

        // PROJECT RULE: a match becomes final at party creation. Serialize removal with
        // enqueue, dequeue and party creation so a successful cancel cannot race a transfer.
        public void CancelWaiting(ClientSession session)
        {
            lock (_lock)
            {
                var player = session?.MyPlayer;
                if (player == null) return;
                if (session.IsTransferring || player.Room?.RoomType != RoomType.Town
                    || _partiesByPlayerId.ContainsKey(player.Id))
                {
                    session.Send(new S_CreateRoom { ResponseCode = 3 });
                    return;
                }

                // Expired tickets are already absent. In town that is a successful, idempotent cancel.
                _queueStore.CancelWaiting(session.SessionId, player.Id);
                session.RaidMatchRequested = false;
                session.SquadMode = false;
                session.Send(new S_CreateRoom { ResponseCode = 2 });
            }
        }

        public void StartPartyDungeonTransfer(ClientSession session)
        {
            if (IsValidSession(session) == false)
            {
                Console.WriteLine($"[MATCH] Start rejected. Reason=InvalidSession, SessionId={session?.SessionId ?? 0}");
                return;
            }

            MatchParty party = null;
            lock (_lock)
            {
                _partiesByPlayerId.TryGetValue(session.MyPlayer.Id, out party);
            }

            if (party == null)
            {
                if (_queueStore.ContainsPlayer(session.MyPlayer.Id))
                {
                    Console.WriteLine($"[MATCH] Start rejected. Reason=WaitingForPartyMember, SessionId={session.SessionId}, PlayerId={session.MyPlayer.Id}");
                    return;
                }

                Console.WriteLine($"[MATCH] Start rejected. Reason=PartyNotFound, SessionId={session.SessionId}, PlayerId={session.MyPlayer.Id}");
                return;
            }

            lock (_lock)
            {
                if (party.IsInvalid)
                {
                    Console.WriteLine($"[MATCH] Start rejected. Reason=PartyInvalid, PartyId={party.PartyId}");
                    MatchHistoryPersistence.RecordFailed(party.PartyId, "PartyInvalid");
                    return;
                }

                if (party.Leader != session)
                {
                    Console.WriteLine($"[MATCH] Start rejected. Reason=NotLeader, SessionId={session.SessionId}, LeaderSessionId={party.Leader?.SessionId ?? 0}, PartyId={party.PartyId}");
                    return;
                }

                if (party.IsTransferStarted)
                {
                    Console.WriteLine($"[MATCH] Start rejected. Reason=TransferAlreadyStarted, PartyId={party.PartyId}");
                    return;
                }

                if (party.Members.Count != party.QueueKey.PartySize)
                {
                    Console.WriteLine($"[MATCH] Start rejected. Reason=PartyNotFull, PartyId={party.PartyId}, Count={party.Members.Count}");
                    return;
                }

                if (party.Members.Any(IsValidSession) == false || party.Members.Count(IsValidSession) != party.Members.Count)
                {
                    Console.WriteLine($"[MATCH] Start rejected. Reason=InvalidMember, PartyId={party.PartyId}");
                    MatchHistoryPersistence.RecordFailed(party.PartyId, "InvalidMember");
                    return;
                }

                ClientSession transferringMember = party.Members.FirstOrDefault(member => member.IsTransferring);

                if (transferringMember != null)
                {
                    Console.WriteLine($"[MATCH] Start rejected. Reason=MemberTransferring, PartyId={party.PartyId}, SessionId={transferringMember.SessionId}");
                    MatchHistoryPersistence.RecordFailed(party.PartyId, "MemberTransferring");
                    return;
                }

                party.IsTransferStarted = true;
            }

            Console.WriteLine($"[MATCH] Start party transfer. PartyId={party.PartyId}, Target={RoomType.Bakal}, Members={FormatMembers(party.Members)}");
            RoomTransferService.Instance.StartPartyDungeonTransfer(
                party.Members,
                party.QueueKey.TargetRoomType,
                party.PartyId,
                party.QueueKey.RaidContentId,
                party.BattlePartyIds);
            lock (_lock)
            {
                RemovePartyMap(party);
            }
        }


        public MatchingQueuesSnapshot CreateQueueSnapshot()
        {
            return _queueStore.CreateSnapshot(DateTime.UtcNow, RequiredPartySize);
        }

        public void OnDisconnected(ClientSession session)
        {
            if (session == null || session.MyPlayer == null)
            {
                return;
            }

            MatchParty party = null;
            lock (_lock)
            {
                _queueStore.CancelWaiting(session.SessionId, session.MyPlayer.Id);
                if (_partiesByPlayerId.TryGetValue(session.MyPlayer.Id, out party) == false)
                {
                    return;
                }

                party.IsInvalid = true;
                RemovePartyMap(party);
            }

            Console.WriteLine($"[MATCH] Party invalidated. Reason=MemberDisconnected, PartyId={party.PartyId}, SessionId={session.SessionId}");
            MatchHistoryPersistence.RecordFailed(party.PartyId, "MemberDisconnected");
        }

        private MatchParty TryCreateMatchedParty(MatchQueueKey queueKey)
        {
            int requiredSize = queueKey.PartySize;

            while (_queueStore.Count(queueKey) >= requiredSize)
            {
                IReadOnlyList<MatchTicket> tickets = _queueStore.TryDequeueBatch(queueKey, requiredSize);

                if (tickets == null || tickets.Count == 0)
                {
                    return null;
                }

                List<ResolvedMatchTicket> resolvedTickets = new List<ResolvedMatchTicket>(requiredSize);
                HashSet<int> selectedSessionIds = new HashSet<int>();
                HashSet<int> selectedPlayerIds = new HashSet<int>();

                foreach (MatchTicket ticket in tickets)
                {
                    if (TryResolveTicket(ticket, out ClientSession resolvedSession) == false)
                    {
                        Console.WriteLine($"[MATCH] Waiting ticket skipped. Reason=StaleTicket, TicketId={ticket?.TicketId ?? "null"}, SessionId={ticket?.SessionId ?? 0}, PlayerId={ticket?.PlayerId ?? 0}");
                        continue;
                    }

                    if (selectedSessionIds.Add(ticket.SessionId) == false || selectedPlayerIds.Add(ticket.PlayerId) == false)
                    {
                        Console.WriteLine($"[MATCH] Waiting ticket skipped. Reason=DuplicateInBatch, TicketId={ticket.TicketId}, SessionId={ticket.SessionId}, PlayerId={ticket.PlayerId}");
                        continue;
                    }

                    resolvedTickets.Add(new ResolvedMatchTicket(ticket, resolvedSession));
                }

                if (resolvedTickets.Count >= requiredSize)
                {
                    List<ClientSession> matchedMembers = resolvedTickets
                        .Take(requiredSize)
                        .Select(resolvedTicket => resolvedTicket.Session)
                        .ToList();

                    lock (_lock)
                    {
                        if (matchedMembers.Any(member => _partiesByPlayerId.ContainsKey(member.MyPlayer.Id)))
                        {
                            foreach (ResolvedMatchTicket resolvedTicket in resolvedTickets)
                            {
                                _queueStore.Enqueue(resolvedTicket.Ticket);
                            }

                            return null;
                        }

                        foreach (ResolvedMatchTicket resolvedTicket in resolvedTickets)
                        {
                            resolvedTicket.Ticket.State = MatchTicketState.Matched;
                        }

                        return CreateParty(matchedMembers, queueKey);
                    }
                }

                foreach (ResolvedMatchTicket resolvedTicket in resolvedTickets)
                {
                    _queueStore.Enqueue(resolvedTicket.Ticket);
                }
            }

            return null;
        }

        private MatchParty CreateParty(IReadOnlyList<ClientSession> members, MatchQueueKey queueKey)
        {
            if (members == null || members.Count == 0)
            {
                return null;
            }

            MatchParty party = new MatchParty();
            party.PartyId = _partyId++;
            party.Leader = members[0];
            party.CreatedAt = DateTime.UtcNow;
            party.QueueKey = queueKey;

            int memberCount = Math.Min(members.Count, MaxPartySize);

            for (int i = 0; i < memberCount; i++)
            {
                ClientSession member = members[i];
                member.MyPlayer.Info.IsMaster = i % 4 == 0;
                party.Members.Add(member);
                _partiesByPlayerId[member.MyPlayer.Id] = party;
            }

            party.BattlePartyIds = Enumerable.Range(0, (party.Members.Count + 3) / 4)
                .Select(i => i == 0 ? party.PartyId : _partyId++)
                .ToArray();
            SendEnterParty(party);
            Console.WriteLine($"[MATCH] Party matched. PartyId={party.PartyId}, Leader={party.Leader.MyPlayer.Info.Name}, Count={party.Members.Count}, Members={FormatMembers(party.Members)}");

            for (int i = 0; i < party.BattlePartyIds.Length; i++)
            {
                MatchHistoryPersistence.RecordMatched(party.BattlePartyIds[i], party.QueueKey + ":Alliance" + party.PartyId + ":Party" + i, party.QueueKey.TargetRoomType,
                                BuildMemberSnapshots(party.Members.Skip(i * 4).Take(4).ToArray()), party.CreatedAt);
            }

            return party;
        }

        private void AutoStartPartyTransfer(MatchParty party)
        {
            if (party == null)
            {
                return;
            }

            lock (_lock)
            {
                if (party.IsInvalid)
                {
                    Console.WriteLine($"[MATCH] Auto start rejected. Reason=PartyInvalid, PartyId={party.PartyId}");
                    MatchHistoryPersistence.RecordFailed(party.PartyId, "PartyInvalid");
                    return;
                }

                if (party.IsTransferStarted)
                {
                    Console.WriteLine($"[MATCH] Auto start rejected. Reason=TransferAlreadyStarted, PartyId={party.PartyId}");
                    return;
                }

                if (party.Members.Count != party.QueueKey.PartySize)
                {
                    Console.WriteLine($"[MATCH] Auto start rejected. Reason=PartyNotFull, PartyId={party.PartyId}, Count={party.Members.Count}");
                    return;
                }

                if (party.Members.Any(IsValidSession) == false || party.Members.Count(IsValidSession) != party.Members.Count)
                {
                    Console.WriteLine($"[MATCH] Auto start rejected. Reason=InvalidMember, PartyId={party.PartyId}");
                    MatchHistoryPersistence.RecordFailed(party.PartyId, "InvalidMember");
                    return;
                }

                ClientSession transferringMember = party.Members.FirstOrDefault(member => member.IsTransferring);

                if (transferringMember != null)
                {
                    Console.WriteLine($"[MATCH] Auto start rejected. Reason=MemberTransferring, PartyId={party.PartyId}, SessionId={transferringMember.SessionId}");
                    MatchHistoryPersistence.RecordFailed(party.PartyId, "MemberTransferring");
                    return;
                }

                party.IsTransferStarted = true;
            }

            Console.WriteLine($"[MATCH] Auto start party transfer. PartyId={party.PartyId}, Members={FormatMembers(party.Members)}");
            RoomTransferService.Instance.StartPartyDungeonTransfer(
                party.Members,
                party.QueueKey.TargetRoomType,
                party.PartyId,
                party.QueueKey.RaidContentId,
                party.BattlePartyIds);

            lock (_lock)
            {
                RemovePartyMap(party);
            }
        }

        private void SendCreateRoom(ClientSession session, int partySize, int contentId)
        {
            session.MyPlayer.Info.IsMaster = true;

            S_CreateRoom createRoom = new S_CreateRoom();
            createRoom.Playerinfo = session.MyPlayer.Info;
            createRoom.ResponseCode = 1;
            createRoom.PartySize = partySize;
            createRoom.RaidContentId = contentId;
            session.Send(createRoom);
        }

        private void SendCreateRoomReject(ClientSession session, string reason, string playerName = null)
        {
            S_CreateRoom createRoom = new S_CreateRoom();

            if (session?.MyPlayer?.Info != null)
            {
                createRoom.Playerinfo = session.MyPlayer.Info;
            }

            createRoom.ResponseCode = 0;
            session.Send(createRoom);

            Console.WriteLine($"[MATCH] S_CreateRoom reject sent. Reason={reason}, SessionId={session?.SessionId ?? 0}, PlayerName={playerName ?? session?.MyPlayer?.Info?.Name ?? "Unknown"}");
        }

        private void SendEnterParty(MatchParty party)
        {
            for (int offset = 0; offset < party.Members.Count; offset += 4)
            {
                var battleMembers = party.Members.Skip(offset).Take(4).ToArray();
                S_EnterParty enterParty = new S_EnterParty();
                enterParty.AllianceId = party.PartyId;
                enterParty.AllianceSize = party.Members.Count;
                enterParty.PartyIndex = offset / 4;
                enterParty.Playerinfo = battleMembers[0].MyPlayer.Info;
                enterParty.ResponseCode = 1;
                enterParty.RaidContentId = party.QueueKey.RaidContentId;

                foreach (ClientSession member in battleMembers)
                {
                    LobbyPlayerInfo lobbyInfo = new LobbyPlayerInfo();
                    lobbyInfo.Name = member.MyPlayer.Info.Name;
                    lobbyInfo.Appearance = member.MyPlayer.Info.Appearance;
                    lobbyInfo.Job = member.MyPlayer.Info.Job;
                    enterParty.PartyMembers.Add(lobbyInfo);
                }

                foreach (ClientSession member in battleMembers)
                {
                    member.Send(enterParty);
                }
            }
        }

        private MatchTicket CreateTicket(ClientSession session, MatchProfile profile)
        {
            DateTime now = DateTime.UtcNow;
            return new MatchTicket()
            {
                TicketId = Guid.NewGuid().ToString("N"),
                SessionId = session.SessionId,
                PlayerId = profile.PlayerId,
                PlayerName = profile.PlayerName,
                Mode = profile.Mode,
                TargetRoomType = profile.TargetRoomType,
                Level = profile.Level,
                LevelBucket = profile.LevelBucket,
                Mmr = profile.Mmr,
                MmrBucket = profile.MmrBucket,
                HasEquippedWeapon = profile.HasEquippedWeapon,
                HasEquippedArmor = profile.HasEquippedArmor,
                QueueKey = profile.QueueKey,
                CreatedAt = now,
                ExpiresAt = now.Add(MatchTicketLifetime),
                State = MatchTicketState.Waiting
            };
        }

        private bool TryResolveTicket(MatchTicket ticket, out ClientSession session)
        {
            session = null;

            if (ticket == null)
            {
                return false;
            }

            if (ticket.ExpiresAt <= DateTime.UtcNow)
            {
                return false;
            }

            session = SessionManager.Instance.Find(ticket.SessionId);

            if (IsValidSession(session) == false)
            {
                return false;
            }

            if (session.IsTransferring)
            {
                return false;
            }

            if (session.MyPlayer.Id != ticket.PlayerId)
            {
                return false;
            }

            lock (_lock)
            {
                return _partiesByPlayerId.ContainsKey(ticket.PlayerId) == false;
            }
        }

        private void RemovePartyMap(MatchParty party)
        {
            if (party == null)
            {
                return;
            }

            foreach (ClientSession member in party.Members)
            {
                if (member?.MyPlayer == null)
                {
                    continue;
                }

                _partiesByPlayerId.Remove(member.MyPlayer.Id);
            }
        }

        private bool IsValidSession(ClientSession session)
        {
            return session != null &&
                   session.MyPlayer != null &&
                   session.MyPlayer.Info != null;
        }

        private IReadOnlyList<MatchHistoryMemberSnapshot> BuildMemberSnapshots(IReadOnlyList<ClientSession> members)
        {
            return members
                .Where(member => member?.MyPlayer?.Info != null)
                .Select(member => new MatchHistoryMemberSnapshot
                {
                    PlayerId = member.MyPlayer.Id,
                    PlayerName = member.MyPlayer.Info.Name
                })
                .ToList();
        }

        private static void RecordMatchRejected(string reason, int? playerId, string playerName, string queueKey)
        {
            RecentEventBuffer.Add(new RecentEventSnapshot
            {
                Type = "MatchRejected",
                Reason = reason ?? "Unknown",
                PlayerId = playerId,
                PlayerName = playerName,
                QueueKey = queueKey,
                OccurredAtUtc = DateTime.UtcNow,
                Detail = $"Reason={reason ?? "Unknown"}, Player={playerName ?? "Unknown"}"
            });
        }

        private string FormatMembers(IReadOnlyList<ClientSession> members)
        {
            return string.Join(",", members.Select(s => s?.MyPlayer?.Info?.Name ?? "null"));
        }

        private class ResolvedMatchTicket
        {
            public ResolvedMatchTicket(MatchTicket ticket, ClientSession session)
            {
                Ticket = ticket;
                Session = session;
            }

            public MatchTicket Ticket
            {
                get;
            }

            public ClientSession Session
            {
                get;
            }
        }

        private class MatchParty
        {
            public int PartyId;
            public int[] BattlePartyIds;
            public ClientSession Leader;
            public bool IsTransferStarted;
            public bool IsInvalid;
            public DateTime CreatedAt;
            public MatchQueueKey QueueKey;
            public List<ClientSession> Members { get; } = new List<ClientSession>();
        }
    }
}





