using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.Game.Room;
using Server.Game.Storage;
namespace Server
{
    // 2026-12-06 Seria room vault (NPC 22 Storage.npc) + mailbox (NPC 32 PostBox.npc). Same readiness gate as the NPC shop: own town room,
    //  not in the public area, protocol 3, logged-in account, not moving to a raid. The work runs on the room thread (room.Push) like FarmShop,
    //  and every rule is checked again inside one locked database transaction (Game/Storage).
    public partial class ClientSession
    {
        bool StorageReady(
            Server.Game.Object.Player player,
            GameRoom room) => player != null && MyPlayer == player && player.Session == this && player.Room == room &&
            room?.RoomType == RoomType.Town && !player.IsInPublicTownArea && RaidProtocolVersion == 3 && AccountDbId > 0 && !IsTransferring && !RaidMatchRequested;

        static HashSet<int> EquippedNow(Server.Game.Object.Player p) => new HashSet<int>(p.Inven.Items.Values.Where(i => i.Equipped)
            .Select(i => i.ItemDbId));

        internal void SendInventoryAfter(Server.Game.Object.Player player, InventoryChange change)
        {
            if (change == null || !change.Any)
            {
                return;
            }

            change.Apply(player);
            player.Inven.SendTo(this);
            player.RefreshAdditionalStat();
            Send(player.EquipmentStats());
        }

        public void HandleStorage(C_Storage packet)
        {
            if (packet == null)
            {
                return;
            }

            var player = MyPlayer;
            var room = player?.Room;

            if (!StorageReady(player, room))
            {
                Send(new S_Storage { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                return;
            }

            room.Push(() =>
            {
                if (!StorageReady(player, room))
                {
                    Send(new S_Storage { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                    return;
                }

                try
                {
                    var reply = StorageService.Execute(AccountDbId, player.PlayerDbId, packet, EquippedNow(player), out var change);
                    SendInventoryAfter(player, change);
                    Send(reply);

                    if (packet.Action != 0)
                    {
                        Console.WriteLine("[VAULT] Player=" + player.PlayerDbId + " Action=" + packet.Action + " Kind=" + packet.Kind + " Result=" + reply.Result);
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("[VAULT][FAILED] " + e.GetType().Name);
                    Send(new S_Storage { RequestId = packet.RequestId, Action = packet.Action, Result = "SaveFailed" });
                }
            });
        }

        public void HandleMail(C_Mail packet)
        {
            if (packet == null)
            {
                return;
            }

            var player = MyPlayer;
            var room = player?.Room;

            if (!StorageReady(player, room))
            {
                Send(new S_Mail { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                return;
            }

            MailService.StartExpiryJob();
            room.Push(() =>
            {
                if (!StorageReady(player, room))
                {
                    Send(new S_Mail { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                    return;
                }

                try
                {
                    var outcome = MailService.Execute(AccountDbId, player.PlayerDbId, packet, EquippedNow(player));
                    SendInventoryAfter(player, outcome.Change);
                    Send(outcome.Reply);

                    if (outcome.NotifyPlayerDbId > 0)
                    {
                        // the recipient online somewhere (any room): unread count for the mailbox badge
                        var other = SessionManager.Instance.FindByPlayerDbId(outcome.NotifyPlayerDbId);

                        if (other != null)
                        {
                            other.Send(new S_MailNotice { Unread = MailService.Unread(outcome.NotifyPlayerDbId) });
                        }
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("[MAIL][FAILED] " + e.GetType().Name);
                    Send(new S_Mail { RequestId = packet.RequestId, Action = packet.Action, Result = "SaveFailed" });
                }
            });
        }
    }
}
