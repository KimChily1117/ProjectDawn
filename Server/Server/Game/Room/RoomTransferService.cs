using Google.Protobuf.Protocol;
using Server.Game.Object;
using Server.Game.Match;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Server.Game.Room
{
    public class RoomTransferService
    {
        public static RoomTransferService Instance { get; } = new RoomTransferService();

        private readonly object _lock = new object();
        private int _transferId = 1;

        private RoomTransferService()
        {
        }

        public void StartSoloDungeonTransfer(ClientSession session, RoomType targetRoomType)
        {
            if (session == null || session.MyPlayer == null)
            {
                return;
            }

            if (session.IsTransferring)
            {
                Console.WriteLine($"[TRANSFER] Already transferring. SessionId={session.SessionId}, PendingRoomId={session.PendingRoomId}");
                return;
            }

            Player player = session.MyPlayer;
            GameRoom sourceRoom = player.Room;
            GameRoom targetRoom = RoomManager.Instance.Add(targetRoomType);
            targetRoom.Push(targetRoom.InitEnemy);
            int transferId = NextTransferId();

            session.IsTransferring = true;
            session.PendingRoomId = targetRoom.RoomId;
            session.PendingRoomType = targetRoomType;
            session.PendingTransferId = transferId;
            session.PendingSceneType = GetSceneType(targetRoomType);

            Console.WriteLine($"[TRANSFER] Start. SessionId={session.SessionId}, PlayerId={player.Id}, SourceRoomId={sourceRoom?.RoomId ?? 0}, TargetRoomId={targetRoom.RoomId}, TargetRoomType={targetRoomType}");

            if (sourceRoom == null)
            {
                SendSceneMove(session);
                return;
            }

            sourceRoom.Push(() =>
            {
                sourceRoom.LeaveRoom(player.Id, sendLeaveToSelf: false);
                SendSceneMove(session);
            });
        }

        public bool TryEnterPendingRoom(ClientSession session)
        {
            if (session == null || session.MyPlayer == null || session.IsTransferring == false)
            {
                return false;
            }

            int matchPartyId = session.PendingMatchPartyId;
            int pendingRoomId = session.PendingRoomId;
            int pendingTransferId = session.PendingTransferId;
            GameRoom targetRoom = RoomManager.Instance.Find(pendingRoomId);

            if (targetRoom == null)
            {
                Console.WriteLine($"[TRANSFER] Pending target room not found. SessionId={session.SessionId}, PendingRoomId={pendingRoomId}");
                MatchHistoryPersistence.RecordFailed(matchPartyId, "TargetRoomNotFound");
                session.ClearPendingTransfer();
                return false;
            }

            if (session.RaidResumePending)
            {
                targetRoom.Push(() => targetRoom.CompleteRaidResume(session));
                return true;
            }

            if (session.InterfereMove)
            {
                targetRoom.Push(() => targetRoom.CompleteInterfereEntry(session));
                return true;
            } // 2026-12-06 Nabel 꿈의 간섭 seat move
            Player player = session.MyPlayer;
            Console.WriteLine($"[TRANSFER] Enter pending room. SessionId={session.SessionId}, PlayerId={player.Id}, TargetRoomId={targetRoom.RoomId}");

            if (targetRoom.RoomType == RoomType.Town)
            {
                if (session.PendingTownReturnContent != 0)
                {
                    // 2026-12-08 수련의 방: back at the room's warp arrival in Hendon Myre (area 0, 1736 / 244), not the Seria room;
                    //  2026-12-11 깨어난 숲 (극): back next to 아샤 in the 극 waiting area (VillageOfLightTown.RaidReturnContent)
                    int returnContent = session.PendingTownReturnContent;
                    session.PendingTownReturnContent = 0;
                    TownSpawnService.ApplyGateArrival(player, true, returnContent);
                }
                else
                {
                    TownSpawnService.ApplyMyRoomSpawn(player, targetRoom, "ReturnToTown");
                }
            }
            else
            {
                player.Info.PosInfo.PosX = 0f;
                player.Info.PosInfo.PosY = 0f;
                player.Info.PosInfo.State = PlayerState.Idle;
                player.Info.PosInfo.MoveDir = MoveDir.Right;
                player.UpdateFacing(MoveDir.Right);

                Console.WriteLine($"[TRANSFER] Dungeon spawn reset. SessionId={session.SessionId}, PlayerId={player.Id}, TargetRoomId={targetRoom.RoomId}, TargetRoomType={targetRoom.RoomType}, Pos=(0.00,0.00), State=Idle, MoveDir=Right");
            }

            // A room transfer is a server-authoritative teleport. Movement validation from
            // the previous room must not be compared with the new room's spawn position.
            lock (session)
            {
                session.ResetUdpMoveSecurityState();
            }

            Console.WriteLine($"[TRANSFER] UDP movement state reset. SessionId={session.SessionId}, PlayerId={player.Id}, TargetRoomId={targetRoom.RoomId}, TargetRoomType={targetRoom.RoomType}, Spawn=({player.Info.PosInfo.PosX:0.00},{player.Info.PosInfo.PosY:0.00})");

            player.Info.Damage = 10.0f;

            targetRoom.Push(targetRoom.EnterRoom, player);
            MatchHistoryPersistence.RecordDungeonEntered(matchPartyId, pendingRoomId, pendingTransferId, DateTime.UtcNow);
            session.ClearPendingTransfer();
            return true;
        }
        // 2026-12-06 user: "로딩창에서 다른파티원들 로딩 퍼센테이지도 확인가능해야함". A raid-loading member's percent (C_SceneReady.loadingPercent,
        //  or 100 at ready) goes to the other members of the same pending raid room = the own party (each 4-player party of a 12-player
        //  alliance has its own room; the original loading screen shows only the own party's cards). Members already inside the room get it
        //  too. Only rising values of the current transfer are relayed; the town (shared room) is never relayed.
        readonly Dictionary<int, (int Transfer, int Percent)> loadingRelayed = new Dictionary<int, (int, int)>();

        public void RelayLoadingProgress(ClientSession session, C_SceneReady report, int percent)
        {
            if (session == null || report == null || session.MyPlayer == null || !session.IsTransferring)
            {
                return;
            }

            if (session.PendingRoomType == RoomType.Town || session.PendingRoomId == 0)
            {
                return;
            }

            if (report.TargetRoomId != session.PendingRoomId || report.TransferId != session.PendingTransferId)
            {
                return;
            }

            percent = Math.Max(0, Math.Min(100, percent));
            lock (loadingRelayed)
            {
                if (loadingRelayed.TryGetValue(session.SessionId, out var last)
                    && last.Transfer == session.PendingTransferId
                    && last.Percent >= percent)
                {
                    return;
                }

                loadingRelayed[session.SessionId] = (session.PendingTransferId, percent);
            }
            int room = session.PendingRoomId;
            // 12p 꿈의 간섭 seat move (InterfereMove, Raid -> RaidLoading into another party's running room, or back home): only the seats
            //  moving with it hear it -- the target room's own members are fighting, not loading, so the in-room branch is skipped
            bool seatMove = session.InterfereMove;
            var packet = new S_LoadingProgress
            {
                PlayerId = session.MyPlayer.Id,
                Name = session.MyPlayer.Info.Name ?? "",
                Percent = percent
            };

            foreach (var other in SessionManager.Instance.FindAll(s => s != session && s.MyPlayer != null &&
                         (s.IsTransferring
                             ? s.PendingRoomId == room
                             : !seatMove && s.MyPlayer.Room != null && s.MyPlayer.Room.RoomId == room)))
            {
                other.Send(packet);
            }
        }

        public bool TryEnterPendingRoom(ClientSession session, C_SceneReady sceneReady)
        {
            if (session == null)
            {
                return false;
            }

            if (sceneReady == null)
            {
                Console.WriteLine($"[TRANSFER] SceneReady rejected. Reason=InvalidPacket, SessionId={session.SessionId}");
                MatchHistoryPersistence.RecordFailed(session.PendingMatchPartyId, "InvalidPacket");
                return false;
            }

            if (session.IsTransferring == false)
            {
                Console.WriteLine($"[TRANSFER] SceneReady rejected. Reason=NotTransferring, SessionId={session.SessionId}");
                MatchHistoryPersistence.RecordFailed(session.PendingMatchPartyId, "NotTransferring");
                return false;
            }

            if (sceneReady.TargetRoomId != session.PendingRoomId)
            {
                Console.WriteLine($"[TRANSFER] SceneReady rejected. Reason=RoomIdMismatch, SessionId={session.SessionId}, Expected={session.PendingRoomId}, Actual={sceneReady.TargetRoomId}");
                MatchHistoryPersistence.RecordFailed(session.PendingMatchPartyId, "RoomIdMismatch");
                return false;
            }

            if (sceneReady.TransferId != session.PendingTransferId)
            {
                Console.WriteLine($"[TRANSFER] SceneReady rejected. Reason=TransferIdMismatch, SessionId={session.SessionId}, Expected={session.PendingTransferId}, Actual={sceneReady.TransferId}");
                MatchHistoryPersistence.RecordFailed(session.PendingMatchPartyId, "TransferIdMismatch");
                return false;
            }

            if (sceneReady.TargetRoomType != session.PendingRoomType)
            {
                Console.WriteLine($"[TRANSFER] SceneReady rejected. Reason=RoomTypeMismatch, SessionId={session.SessionId}, Expected={session.PendingRoomType}, Actual={sceneReady.TargetRoomType}");
                MatchHistoryPersistence.RecordFailed(session.PendingMatchPartyId, "RoomTypeMismatch");
                return false;
            }

            if (sceneReady.SceneType != session.PendingSceneType)
            {
                Console.WriteLine($"[TRANSFER] SceneReady rejected. Reason=SceneTypeMismatch, SessionId={session.SessionId}, Expected={session.PendingSceneType}, Actual={sceneReady.SceneType}");
                MatchHistoryPersistence.RecordFailed(session.PendingMatchPartyId, "SceneTypeMismatch");
                return false;
            }

            Console.WriteLine($"[TRANSFER] SceneReady received. SessionId={session.SessionId}, RoomId={sceneReady.TargetRoomId}, TransferId={sceneReady.TransferId}, SceneType={sceneReady.SceneType}");
            return TryEnterPendingRoom(session);
        }

        public void StartPartyDungeonTransfer(
            IReadOnlyList<ClientSession> sessions,
            RoomType targetRoomType,
            int matchPartyId = 0,
            int raidContentId = ProjectDawn.Combat.RaidCatalog.Bakal,
            IReadOnlyList<int> battlePartyIds = null)
        {
            if (sessions == null || sessions.Count == 0)
            {
                return;
            }

            raidContentId = ProjectDawn.Combat.RaidCatalog.RequirePlayable(raidContentId);
            List<ClientSession> validSessions = sessions.Where(IsValidTransferSession).ToList();

            if (validSessions.Count != sessions.Count)
            {
                Console.WriteLine($"[TRANSFER] Party transfer rejected. Reason=InvalidMember, Count={sessions.Count}, ValidCount={validSessions.Count}");
                MatchHistoryPersistence.RecordFailed(matchPartyId, "InvalidMember");
                return;
            }

            if (validSessions.Any(s => s.IsTransferring))
            {
                Console.WriteLine($"[TRANSFER] Party transfer rejected. Reason=AlreadyTransferring, Members={FormatMembers(validSessions)}");
                MatchHistoryPersistence.RecordFailed(matchPartyId, "AlreadyTransferring");
                return;
            }

            if (validSessions.Count > 12 || validSessions.Select(s => s.MyPlayer.Id).Distinct().Count() != validSessions.Count ||
               (validSessions.Count > 4 && validSessions.Any(s => s.RaidProtocolVersion != 3)))
            {
                foreach (var member in validSessions)
                {
                    member.RaidMatchRequested = false;
                    member.Send(new S_CreateRoom { ResponseCode = 0 });
                }

                return;
            }

            var prepared = new List<(GameRoom Room, ClientSession[] Members)>();
            var alliance = new RaidAllianceSession(
                matchPartyId > 0 ? matchPartyId : DateTime.UtcNow.Ticks,
                raidContentId,
                validSessions.Count);

            try
            {
                for (int offset = 0; offset < validSessions.Count; offset += 4)
                {
                    var members = validSessions.Skip(offset).Take(4).ToArray();
                    var room = RoomManager.Instance.Add(targetRoomType);
                    prepared.Add((room, members));

                    if (members.All(s => s.RaidProtocolVersion > 0) && !room.ConfigureMatchedRaid(members, raidContentId))
                    {
                        throw new InvalidOperationException("CharacterAlreadyInRaid");
                    }

                    room.AttachAlliance(alliance, offset / 4, members.Length);
                    alliance.RegisterMembers(
                        offset / 4,
                        members); // 2026-12-06 Nabel 꿈의 간섭: other rooms' guest seats (RaidAllianceMembers.cs)
                }

                if (validSessions.Any(s => s.ConnectionClosed || s.IsTransferring))
                {
                    throw new InvalidOperationException("MemberUnavailable");
                }
            }
            catch (Exception e)
            {
                foreach (var entry in prepared)
                {
                    entry.Room.CancelPreparedRaid();
                }

                foreach (var member in validSessions)
                {
                    member.RaidMatchRequested = false;
                    member.Send(new S_CreateRoom { ResponseCode = 0 });
                }

                foreach (int id in battlePartyIds ?? new[] { matchPartyId })
                {
                    MatchHistoryPersistence.RecordFailed(id, "AlliancePreparationFailed");
                }

                Console.WriteLine("[ALLIANCE_PREPARE_FAILED] " + e.GetType().Name);
                return;
            }

            for (int i = 0; i < prepared.Count; i++)
            {
                BeginPreparedPartyTransfer(
                    prepared[i].Room,
                    prepared[i].Members,
                    targetRoomType,
                    battlePartyIds == null ? matchPartyId : battlePartyIds[i]);
            }
        }

        private void BeginPreparedPartyTransfer(
            GameRoom targetRoom,
            IReadOnlyList<ClientSession> validSessions,
            RoomType targetRoomType,
            int matchPartyId)
        {
            targetRoom.Push(targetRoom.InitEnemy);
            int transferId = NextTransferId();
            SceneType sceneType = GetSceneType(targetRoomType);

            Console.WriteLine($"[TRANSFER] Party transfer start. Count={validSessions.Count}, TargetRoomId={targetRoom.RoomId}, TargetRoomType={targetRoomType}, TransferId={transferId}, SceneType={sceneType}, Members={FormatMembers(validSessions)}");
            MatchHistoryPersistence.RecordTransferStarted(matchPartyId, targetRoomType, targetRoom.RoomId, transferId, DateTime.UtcNow);

            foreach (ClientSession session in validSessions)
            {
                Player player = session.MyPlayer;
                GameRoom sourceRoom = player.Room;

                session.IsTransferring = true;
                session.PendingRoomId = targetRoom.RoomId;
                session.PendingRoomType = targetRoomType;
                session.PendingTransferId = transferId;
                session.PendingSceneType = sceneType;
                session.PendingMatchPartyId = matchPartyId;

                if (sourceRoom == null)
                {
                    SendSceneMove(session);
                    continue;
                }

                sourceRoom.Push(() =>
                {
                    sourceRoom.LeaveRoom(player.Id, sendLeaveToSelf: false);
                    SendSceneMove(session);
                });
            }
        }


        internal void StartRaidReturnToTownTransfer(GameRoom sourceRoom, IReadOnlyList<ClientSession> roster)
        {
            int transfer = NextTransferId();

            foreach (var session in roster)
            {
                var player = session.MyPlayer;

                if (player == null)
                {
                    continue;
                }

                // An old room's delayed callback cannot pull an actor out of a new encounter.
                if (player.Room != sourceRoom && !(session.IsTransferring && session.PendingRoomId == sourceRoom.RoomId))
                {
                    continue;
                }

                if (!ReferenceEquals(SessionManager.Instance.Find(session.SessionId), session))
                {
                    session.ClearPendingTransfer();

                    if (player.Room == sourceRoom)
                    {
                        sourceRoom.LeaveRoom(player.Id, false);
                    }

                    ObjectManager.Instance.Remove(player.Id);
                    continue;
                }

                var town = RoomManager.Instance.Find(RoomType.Town) ?? RoomManager.Instance.Add(RoomType.Town);
                var previous = player.Room;
                session.IsTransferring = true;
                session.PendingRoomId = town.RoomId;
                session.PendingRoomType = RoomType.Town;
                session.PendingTransferId = transfer;
                session.PendingSceneType = SceneType.SceneTown;
                session.PendingMatchPartyId = 0;
                session.RaidMatchRequested = false;
                // 2026-12-08 수련의 방 -> its Hendon warp arrival; 2026-12-11 깨어난 숲 (극) -> the 극 waiting area of 아름골 (PROJECT RULE,
                //  Tools/GenerateVillageOfLightTown.py); other raids -> the Seria room as before
                session.PendingTownReturnContent = sourceRoom.RaidDefinitionId == ProjectDawn.Combat.RaidCatalog.Training
                    ? DnfRaidDemo.HendonTown.TrainingWarpContent
                    : sourceRoom.RaidDefinitionId == ProjectDawn.Combat.RaidCatalog.Ergon ? DnfRaidDemo.VillageOfLightTown.RaidReturnContent : 0;
                Action leaveAndSend = () =>
                {
                    if (previous != null && player.Room == previous)
                    {
                        previous.LeaveRoom(player.Id, false);
                    }

                    SendSceneMove(session);
                };

                if (previous != null && previous != sourceRoom)
                {
                    previous.Push(leaveAndSend);
                }
                else
                {
                    leaveAndSend();
                }
            }

            RoomManager.Instance.TryRemoveEmptyDungeonRoom(sourceRoom, "RaidEnded", true);
        }

        public void StartReturnToTownTransfer(GameRoom sourceRoom)
        {
            if (sourceRoom == null || sourceRoom.IsDungeonRoom == false)
            {
                return;
            }

            GameRoom townRoom = RoomManager.Instance.Find(RoomType.Town);

            if (townRoom == null)
            {
                Console.WriteLine($"[TRANSFER] Return to town rejected. Reason=TownRoomNotFound, SourceRoomId={sourceRoom.RoomId}");
                return;
            }

            List<Player> players = sourceRoom.GetPlayersSnapshot();

            if (players.Count == 0)
            {
                Console.WriteLine($"[TRANSFER] Return to town skipped. Reason=NoPlayers, SourceRoomId={sourceRoom.RoomId}");
                RoomManager.Instance.TryRemoveEmptyDungeonRoom(sourceRoom, "ClearReturnNoPlayers", allowPendingTransfer: true);
                return;
            }

            int transferId = NextTransferId();
            Console.WriteLine($"[TRANSFER] Return to town start. SourceRoomId={sourceRoom.RoomId}, TownRoomId={townRoom.RoomId}, TransferId={transferId}, Players={string.Join(",", players.Select(p => p?.Info?.Name ?? "null"))}");

            foreach (Player player in players)
            {
                ClientSession session = player?.Session;

                if (IsValidTransferSession(session) == false)
                {
                    continue;
                }

                if (session.IsTransferring)
                {
                    Console.WriteLine($"[TRANSFER] Return member skipped. Reason=AlreadyTransferring, SessionId={session.SessionId}, PlayerId={player.Id}, PendingRoomId={session.PendingRoomId}");
                    continue;
                }

                session.IsTransferring = true;
                session.PendingRoomId = townRoom.RoomId;
                session.PendingRoomType = RoomType.Town;
                session.PendingTransferId = transferId;
                session.PendingSceneType = SceneType.SceneTown;

                sourceRoom.LeaveRoom(player.Id, sendLeaveToSelf: false);
                SendSceneMove(session);
            }
        }

        private void SendSceneMove(ClientSession session)
        {
            if (session == null || session.MyPlayer == null)
            {
                return;
            }

            S_SceneMove sceneMove = new S_SceneMove();
            sceneMove.Playerinfo = session.MyPlayer.Info;
            sceneMove.TargetRoomType = session.PendingRoomType;
            sceneMove.TargetRoomId = session.PendingRoomId;
            sceneMove.TransferId = session.PendingTransferId;
            sceneMove.SceneType = session.PendingSceneType;
            session.Send(sceneMove);

            Console.WriteLine($"[TRANSFER] S_SceneMove sent. SessionId={session.SessionId}, PendingRoomId={session.PendingRoomId}, TransferId={session.PendingTransferId}, SceneType={session.PendingSceneType}");
        }

        private bool IsValidTransferSession(ClientSession session)
        {
            return session != null &&
                   session.MyPlayer != null &&
                   session.MyPlayer.Info != null;
        }

        private string FormatMembers(IReadOnlyList<ClientSession> sessions)
        {
            return string.Join(",", sessions.Select(s => s?.MyPlayer?.Info?.Name ?? "null"));
        }

        private int NextTransferId()
        {
            lock (_lock)
            {
                return _transferId++;
            }
        }

        private SceneType GetSceneType(RoomType roomType)
        {
            switch (roomType)
            {
                case RoomType.Bakal:
                    return SceneType.SceneBakal;
                case RoomType.Town:
                    return SceneType.SceneTown;
                default:
                    return SceneType.SceneNone;
            }
        }
    }
}

