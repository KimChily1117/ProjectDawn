using Google.Protobuf.Protocol;
using Microsoft.EntityFrameworkCore;
using Server.DB;
using Server.Game;
using Server.Game.Object;
using Server.Game.Room;
using Server.Game.Match;
using System;
using System.Linq;

namespace Server
{
    // 2026-11-20 Esc menu (user: "게임 끄는버튼이나 로그인 화면 돌아가기. 캐릭터 선택창 이런거 만들면좋을거같음. esc로 진입"): the town player
    //  goes back to the character list on the same connection (a member / TLS gateway connection cannot log in twice, and the client
    //  does not keep the password). Town only: a raid is left first through the normal C_RaidLeave flow; matching / transfers refuse.
    //  Cleanup = what a town disconnect does (room leave + despawn to others, match party invalidated) plus the object registry entry;
    //  every persistent change (items, appearance, rewards) is already written to the DB when it happens, so nothing is pending.
    public partial class ClientSession
    {
        public void HandleCharacterSelect(C_CharacterSelect packet)
        {
            var player = MyPlayer;
            var room = player?.Room;

            if (packet == null || ConnectionClosed || AccountDbId <= 0 || RaidResumePending)
            {
                return;
            }

            if (ServerState == PlayerServerState.ServerStateCharecterselect && player == null)
            {
                SendLobbyList();
                return;
            }

            if (ServerState != PlayerServerState.ServerStateIngame || player == null || room == null || room.UsesRaidCore || room.RoomType != RoomType.Town
                || IsTransferring || RaidMatchRequested)
            {
                Console.WriteLine($"[CHARACTER_SELECT] Rejected SessionId={SessionId} State={ServerState} Room={room?.RoomType} Transferring={IsTransferring} Matching={RaidMatchRequested}");
                return;
            }

            room.Push(() =>
            {
                if (MyPlayer != player
                    || player.Session != this
                    || player.Room != room
                    || IsTransferring
                    || RaidMatchRequested
                    || ConnectionClosed)
                {
                    return;
                }

                MatchManager.Instance.OnDisconnected(this);
                room.LeaveRoom(player.Id, false);
                ObjectManager.Instance.Remove(player.Id);
                MyPlayer = null;
                ServerState = PlayerServerState.ServerStateCharecterselect;
                Console.WriteLine($"[CHARACTER_SELECT] Returned SessionId={SessionId} Account={AccountDbId} Player={player.PlayerDbId} Object={player.Id} Room={room.RoomId}");
                SendLobbyList();
            });
        }

        // The S_Login character list again (same rows HandleLoginCore sends; the account is already authenticated on this connection).
        void SendLobbyList()
        {
            try
            {
                LobbyPlayers.Clear();
                using (AppDbContext db = new AppDbContext())
                {
                    foreach (var p in db.Players.AsNoTracking()
                        .Where(p => p.AccountDbId == AccountDbId)
                        .OrderBy(p => p.PlayerDbId)
                        .ToList())
                    {
                        LobbyPlayers.Add(new LobbyPlayerInfo
                        {
                            Name = p.PlayerName,
                            PlayerDbId = p.PlayerDbId,
                            Job = p.Job,
                            Appearance = p.Appearance ?? ""
                        });
                    }
                }
                var s = new S_Login { LoginOK = 1, UdpToken = UdpToken ?? "" };
                s.Players.Add(LobbyPlayers);
                Send(s);
            }
            catch (Exception ex) when (ex is System.Data.Common.DbException || ex is DbUpdateException)
            {
                Console.WriteLine($"[CHARACTER_SELECT][DB_ERROR] SessionId={SessionId} {ex.GetBaseException().GetType().Name}");
                Send(new S_Login { LoginOK = 0 });
            }
        }
    }
}
