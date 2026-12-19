using System;
using Google.Protobuf.Protocol;
using Server.Game.Storage;

namespace Server
{
    public partial class ClientSession
    {
        public void HandleAuction(C_Auction packet)
        {
            var player = MyPlayer;
            var room = player?.Room;
            bool Ready() => room != null && (StorageReady(player, room) || TradeReady(player, room));
            void Reject(string why) => Send(new S_Auction { RequestId = packet.RequestId, Action = packet.Action, Result = why });
            if (!Ready()) { Reject("TownOnly"); return; }
            room.Push(() =>
            {
                if (!Ready()) { Reject("TownOnly"); return; }
                if (packet.Action >= 2 && TradeManager.IsTrading(player.PlayerDbId)) { Reject("Busy"); return; }
                try
                {
                    var reply = AuctionService.Execute(AccountDbId, player.PlayerDbId, packet, EquippedNow(player), out var change);
                    SendInventoryAfter(player, change);
                    Send(reply);
                    if (change != null) SendGold();
                }
                catch (Exception e)
                {
                    Console.WriteLine("[AUCTION] " + e.GetType().Name);
                    Reject("SaveFailed");
                }
            });
        }
    }
}
