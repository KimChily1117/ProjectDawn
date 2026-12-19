using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.Game.Room;
using Server.Game.Storage;
namespace Server
{
    // 2026-12-06 gold + Seria's NPC shop + 1:1 trade (Docs/architecture/gold-trade-20261206.md).
    //  Shop: same gate as the vault (own Seria room). Trade: both players in the same town channel and in its public area (the Seria room is
    //  private per player, GameRoom.IsWithinTownAoi: players only see each other outside it), neither moving to a raid.
    public partial class ClientSession
    {
        public void HandleNpcShop(C_NpcShop packet)
        {
            if (packet == null)
            {
                return;
            }

            var player = MyPlayer;
            var room = player?.Room;

            if (!StorageReady(player, room))
            {
                Send(new S_NpcShop { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                return;
            }

            room.Push(() =>
            {
                if (!StorageReady(player, room))
                {
                    Send(new S_NpcShop { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                    return;
                }

                if (packet.Action != 0 && TradeManager.IsTrading(player.PlayerDbId))
                {
                    Send(new S_NpcShop { RequestId = packet.RequestId, Action = packet.Action, Result = "Busy" });
                    return;
                }

                try
                {
                    var reply = GoldShopService.Execute(AccountDbId, player.PlayerDbId, packet, EquippedNow(player), out var change);
                    SendInventoryAfter(player, change);
                    Send(reply);

                    if (reply.Result == "Ok" && packet.Action != 0)
                    {
                        Send(new S_Gold { Gold = reply.InventoryGold, Limit = reply.InventoryGoldLimit });
                    }

                    if (packet.Action != 0)
                    {
                        Console.WriteLine("[NPC_SHOP] Player=" + player.PlayerDbId + " Action=" + packet.Action + " Result=" + reply.Result + " Gold=" + reply.GoldDelta);
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("[NPC_SHOP][FAILED] " + e.GetType().Name);
                    Send(new S_NpcShop { RequestId = packet.RequestId, Action = packet.Action, Result = "SaveFailed" });
                }
            });
        }

        // carried gold for the inventory window (after the town entry and after every gold change)
        public void SendGold()
        {
            var player = MyPlayer;

            if (player == null || AccountDbId <= 0)
            {
                return;
            }

            try
            {
                var g = GoldShopService.Gold(AccountDbId, player.PlayerDbId);

                if (g != null)
                {
                    Send(g);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("[GOLD][UNAVAILABLE] " + e.GetType().Name);
            }
        }

        internal bool TradeReady(
            Server.Game.Object.Player player,
            GameRoom room) => player != null && MyPlayer == player && player.Session == this && player.Room == room &&
            room?.RoomType == RoomType.Town && player.IsInPublicTownArea && RaidProtocolVersion == 3 && AccountDbId > 0 && !IsTransferring && !RaidMatchRequested && !ConnectionClosed;

        public void HandleTrade(C_Trade packet)
        {
            if (packet == null)
            {
                return;
            }

            var player = MyPlayer;
            var room = player?.Room;

            // a cancel / decline from a player who already left the public area (or the town) still ends the trade for the partner
            if ((packet.Action == 3 || packet.Action == 4) && player != null && !TradeReady(player, room))
            {
                TradeManager.Cancel(player.PlayerDbId, "Left");
                Send(new S_Trade { RequestId = packet.RequestId, Action = packet.Action, Result = "Ok" });
                return;
            }

            if (!TradeReady(player, room))
            {
                Send(new S_Trade { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                return;
            }

            room.Push(() =>
            {
                if (!TradeReady(player, room))
                {
                    Send(new S_Trade { RequestId = packet.RequestId, Action = packet.Action, Result = "TownOnly" });
                    return;
                }

                try
                {
                    TradeManager.Handle(this, player, room, packet);
                }
                catch (Exception e)
                {
                    Console.WriteLine("[TRADE][FAILED] " + e.GetType().Name);
                    Send(new S_Trade { RequestId = packet.RequestId, Action = packet.Action, Result = "SaveFailed" });
                }
            });
        }
    }

    // trade sessions in memory (a server restart drops open trades; nothing moves before the swap transaction)
    public static class TradeManager
    {
        public const int PhaseClosed = 0, PhaseSent = 1, PhaseReceived = 2, PhaseOpen = 3, PhaseDone = 4, PhaseCancelled = 5;
        // a request nobody answers is dropped after this long (the original request window's timeout is not in the client data: 미확인)
        public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

        sealed class Trade
        {
            public long Id;
            public bool Open;
            public DateTime Created = DateTime.UtcNow;
            public bool Executing;
            public Side A, B; // A = the player who asked
            public Side Of(int player) => A.Player == player ? A : B.Player == player ? B : null;

            public Side Other(Side s) => s == A ? B : A;
        }

        sealed class Side
        {
            public ClientSession Session;
            public Server.Game.Object.Player PlayerObject;
            public readonly TradeOffer Offer = new TradeOffer();
            public int Player => Offer.Player;
        }
        static readonly object gate = new object();
        static readonly Dictionary<int, Trade> byPlayer = new Dictionary<int, Trade>();

        public static bool IsTrading(int playerDbId)
        {
            lock (gate)
            {
                var t = Find(playerDbId);
                return t != null;
            }
        }

        static Trade Find(int playerDbId)
        {
            if (!byPlayer.TryGetValue(playerDbId, out var t))
            {
                return null;
            }

            if (!t.Open && !t.Executing && DateTime.UtcNow - t.Created > RequestTimeout)
            {
                Drop(t);
                return null;
            }

            return t;
        }

        static void Drop(Trade t)
        {
            if (byPlayer.TryGetValue(t.A.Player, out var x) && x == t)
            {
                byPlayer.Remove(t.A.Player);
            }

            if (byPlayer.TryGetValue(t.B.Player, out var y) && y == t)
            {
                byPlayer.Remove(t.B.Player);
            }
        }

        // disconnect / leaving the town: the open trade (or request) ends for both
        public static void Cancel(int playerDbId, string reason)
        {
            Trade t;
            lock (gate)
            {
                t = Find(playerDbId);

                if (t == null || t.Executing)
                {
                    return;
                }

                Drop(t);
            }
            Notify(t, PhaseCancelled, reason);
        }

        // registered = 등록 완료 pressed (state 5) or already 거래 (state 1)
        static bool Registered(TradeOffer o) => o.State == 5 || o.State == 1;

        static S_Trade View(Trade t, Side me, int phase)
        {
            var other = t.Other(me);
            var s = new S_Trade
            {
                TradeId = t.Id,
                Phase = phase,
                Me = SideInfo(me, true),
                Partner = SideInfo(other, Registered(other.Offer))
            };
            return s;
        }

        static TradeSide SideInfo(Side s, bool reveal)
        {
            var p = s.PlayerObject;
            var info = new TradeSide
            {
                PlayerDbId = s.Player,
                Name = p?.Info?.Name ?? "",
                Job = p?.Info?.Job ?? 0,
                Level = StorageRules.CharacterLevel,
                State = s.Offer.State
            };

            if (!reveal)
            {
                return info;
            }

            info.Gold = s.Offer.Gold;

            foreach (var kv in s.Offer.Cells)
            {
                var item = p != null && p.Inven.Items.TryGetValue(kv.Value.itemDbId, out var it) ? it : null;
                // StorageService.Describe takes the database Count: a weapon's Count is its reinforcement + 1, a stack's is the units put up
                int dbCount = item == null
                    ? 0
                    : item is Server.Game.Weapon ? item.Info.Reinforcement + 1 : kv.Value.count > 0 ? kv.Value.count : item.Count;
                var d = StorageService.Describe(kv.Key, item?.TemplateId ?? 0, dbCount);
                info.Items.Add(new TradeItem
                {
                    Cell = kv.Key,
                    ItemDbId = kv.Value.itemDbId,
                    TemplateId = d.TemplateId,
                    Count = d.Count,
                    DisplayName = d.DisplayName,
                    IconPath = d.IconPath,
                    Reinforcement = d.Reinforcement
                });
            }

            return info;
        }

        static void Notify(Trade t, int phase, string reason)
        {
            foreach (var side in new[] { t.A, t.B })
            {
                int p = phase;

                if (phase == PhaseOpen && !t.Open)
                {
                    p = side == t.A ? PhaseSent : PhaseReceived;
                }

                var s = View(t, side, p);
                s.Result = "Push";
                s.Reason = reason ?? "";
                side.Session?.Send(s);
            }
        }

        static S_Trade Reply(C_Trade q, string result, Trade t = null, Side me = null)
        {
            S_Trade s = t != null && me != null ? View(t, me, t.Open ? PhaseOpen : me == t.A ? PhaseSent : PhaseReceived) : new S_Trade();
            s.RequestId = q.RequestId;
            s.Action = q.Action;
            s.Result = result;
            return s;
        }

        // runs on the room thread of the asking player
        public static void Handle(ClientSession session, Server.Game.Object.Player player, GameRoom room, C_Trade q)
        {
            int me = player.PlayerDbId;

            if (q.Action == 1)
            {
                if (!GoldTradeSchema.Ready)
                {
                    session.Send(Reply(q, "Unavailable"));
                    return;
                }

                if (q.TargetPlayerDbId == 0)
                { // the client names the partner by the town object id it sees (S_Spawn); 0 is a real id (the room's first player)
                    var target = room.GetPlayersSnapshot().FirstOrDefault(p => p.Id == q.TargetObjectId);
                    q.TargetPlayerDbId = target?.PlayerDbId ?? 0;
                }

                var otherSession = q.TargetPlayerDbId > 0 ? SessionManager.Instance.FindByPlayerDbId(q.TargetPlayerDbId) : null;
                var otherPlayer = otherSession?.MyPlayer;

                if (q.TargetPlayerDbId == me || otherSession == null || otherPlayer == null)
                {
                    session.Send(Reply(q, "Invalid"));
                    return;
                }

                if (otherPlayer.Room != room || !otherSession.TradeReady(otherPlayer, room))
                {
                    session.Send(Reply(q, "Far"));
                    return;
                }

                Trade t;
                lock (gate)
                {
                    if (Find(me) != null || Find(q.TargetPlayerDbId) != null)
                    {
                        session.Send(Reply(q, "Busy"));
                        return;
                    }

                    t = new Trade
                    {
                        Id = TradeService.NewId(),
                        A = new Side { Session = session, PlayerObject = player },
                        B = new Side { Session = otherSession, PlayerObject = otherPlayer }
                    };
                    t.A.Offer.Player = me;
                    t.A.Offer.Account = session.AccountDbId;
                    t.B.Offer.Player = otherPlayer.PlayerDbId;
                    t.B.Offer.Account = otherSession.AccountDbId;
                    byPlayer[me] = t;
                    byPlayer[otherPlayer.PlayerDbId] = t;
                }
                session.Send(Reply(q, "Ok", t, t.A));
                var push = View(t, t.B, PhaseReceived);
                push.Result = "Push";
                otherSession.Send(push);
                Console.WriteLine("[TRADE] Request " + t.Id + " " + me + " -> " + otherPlayer.PlayerDbId);
                return;
            }

            Trade tr;
            Side mine;
            lock (gate)
            {
                tr = Find(me);
                mine = tr?.Of(me);
            }

            if (tr == null || (q.TradeId != 0 && q.TradeId != tr.Id))
            {
                session.Send(Reply(q, "NoTrade"));
                return;
            }

            var partner = tr.Other(mine);

            // the partner must still be here (same channel, public area, connected)
            if (partner.PlayerObject?.Room != room || !partner.Session.TradeReady(partner.PlayerObject, room))
            {
                lock (gate)
                {
                    Drop(tr);
                }

                session.Send(Reply(q, "Far"));
                Notify(tr, PhaseCancelled, "Left");
                return;
            }

            switch (q.Action)
            {
                case 2: // accept
                    if (tr.Open || mine != tr.B)
                    {
                        session.Send(Reply(q, "Invalid", tr, mine));
                        return;
                    }
                    tr.Open = true;
                    session.Send(Reply(q, "Ok", tr, mine));
                    Notify(tr, PhaseOpen, "");
                    return;
                case 3: // decline
                case 4: // cancel
                    lock (gate)
                    {
                        if (tr.Executing)
                        {
                            session.Send(Reply(q, "Busy", tr, mine));
                            return;
                        }

                        Drop(tr);
                    }
                    session.Send(Reply(q, "Ok"));
                    Notify(tr, PhaseCancelled, q.Action == 3 ? "Declined" : "Cancelled");
                    Console.WriteLine("[TRADE] " + (q.Action == 3 ? "Declined " : "Cancelled ") + tr.Id + " by " + me);
                    return;
            }

            if (!tr.Open)
            {
                session.Send(Reply(q, "Invalid", tr, mine));
                return;
            }

            var offer = mine.Offer;

            switch (q.Action)
            {
                case 5:
                    { // put an item
                        if (offer.State != 0)
                        {
                            session.Send(Reply(q, "Locked", tr, mine));
                            return;
                        }

                        if (!player.Inven.Items.TryGetValue(q.ItemDbId, out var item))
                        {
                            session.Send(Reply(q, "ItemMissing", tr, mine));
                            return;
                        }

                        if (item.Equipped)
                        {
                            session.Send(Reply(q, "Equipped", tr, mine));
                            return;
                        }

                        if (offer.Cells.Values.Any(c => c.itemDbId == q.ItemDbId))
                        {
                            session.Send(Reply(q, "Invalid", tr, mine));
                            return;
                        }

                        int cell = q.Cell;

                        if (cell < 0)
                        {
                            cell = -1;

                            for (int c = 0; c < DnfRaidDemo.RaidGoldShop.TradeSlots; c++)
                            {
                                if (!offer.Cells.ContainsKey(c))
                                {
                                    cell = c;
                                    break;
                                }
                            }
                        }

                        if (cell < 0 || cell >= DnfRaidDemo.RaidGoldShop.TradeSlots)
                        {
                            session.Send(Reply(q, "Full", tr, mine));
                            return;
                        }

                        if (offer.Cells.ContainsKey(cell))
                        {
                            session.Send(Reply(q, "Invalid", tr, mine));
                            return;
                        }

                        bool stack = StorageRules.IsStackable(item.TemplateId, out _);
                        int count = stack ? (q.Count <= 0 ? item.Count : q.Count) : 0;

                        if (stack && (count <= 0 || count > item.Count))
                        {
                            session.Send(Reply(q, "Invalid", tr, mine));
                            return;
                        }

                        // the item rules (bound / sealed / project items, raid-granted weapons) need the database: read-only check now, again in the swap
                        string why = StorageTx.Run(t =>
                        {
                            var row = t.Rows(
                                "SELECT ItemDbId,TemplateId,Count,Slot,Equipped FROM " + StorageTx.T("Item") + " WHERE ItemDbId=@i AND OwnerDbId=@p",
                                "@i",
                                q.ItemDbId,
                                "@p",
                                me)
                                .Select(r => new Server.DB.ItemDb
                                {
                                    ItemDbId = Convert.ToInt32(r[0]),
                                    TemplateId = Convert.ToInt32(r[1]),
                                    Count = Convert.ToInt32(r[2]),
                                    Slot = Convert.ToInt32(r[3]),
                                    Equipped = Convert.ToBoolean(r[4]),
                                    OwnerDbId = me
                                }).FirstOrDefault();
                            return GoldRules.Tradeable(
                                t,
                                row,
                                new HashSet<int>(player.Inven.Items.Values.Where(i => i.Equipped).Select(i => i.ItemDbId)));
                        });

                        if (why != null)
                        {
                            session.Send(Reply(q, why, tr, mine));
                            return;
                        }

                        offer.Cells[cell] = (q.ItemDbId, count);
                        session.Send(Reply(q, "Ok", tr, mine));
                        Notify(tr, PhaseOpen, "");
                        return;
                    }
                case 6: // take an item back
                    if (offer.State != 0)
                    {
                        session.Send(Reply(q, "Locked", tr, mine));
                        return;
                    }
                    if (!offer.Cells.Remove(q.Cell))
                    {
                        session.Send(Reply(q, "Invalid", tr, mine));
                        return;
                    }
                    session.Send(Reply(q, "Ok", tr, mine));
                    Notify(tr, PhaseOpen, "");
                    return;
                case 7:
                    { // gold
                        if (offer.State != 0)
                        {
                            session.Send(Reply(q, "Locked", tr, mine));
                            return;
                        }

                        if (q.Gold < 0)
                        {
                            session.Send(Reply(q, "Invalid", tr, mine));
                            return;
                        }

                        var g = GoldShopService.Gold(session.AccountDbId, me);

                        if (g == null)
                        {
                            session.Send(Reply(q, "Unavailable", tr, mine));
                            return;
                        }

                        if (q.Gold > g.Gold)
                        {
                            session.Send(Reply(q, "Funds", tr, mine));
                            return;
                        }

                        offer.Gold = q.Gold;
                        session.Send(Reply(q, "Ok", tr, mine));
                        Notify(tr, PhaseOpen, "");
                        return;
                    }
                case 8: // 등록 완료
                    if (offer.State != 0)
                    {
                        session.Send(Reply(q, "Locked", tr, mine));
                        return;
                    }
                    offer.State = 5;
                    session.Send(Reply(q, "Ok", tr, mine));
                    Notify(tr, PhaseOpen, "");
                    return;
                case 9:
                    { // 거래: usable once both registered; both pressed -> the swap
                        if (offer.State != 5 || !Registered(partner.Offer))
                        {
                            session.Send(Reply(q, "Invalid", tr, mine));
                            return;
                        }

                        offer.State = 1;

                        if (partner.Offer.State != 1)
                        {
                            session.Send(Reply(q, "Ok", tr, mine));
                            Notify(tr, PhaseOpen, "");
                            return;
                        }

                        lock (gate)
                        {
                            if (tr.Executing)
                            {
                                session.Send(Reply(q, "Busy", tr, mine));
                                return;
                            }

                            tr.Executing = true;
                        }
                        // the result window lists what was received: both columns as they stood, before the swap moves the rows
                        var shownA = SideInfo(tr.A, true);
                        var shownB = SideInfo(tr.B, true);
                        TradeSwapResult res;

                        try
                        {
                            res = TradeService.Swap(tr.Id, tr.A.Offer, tr.B.Offer,
                                new HashSet<int>(tr.A.PlayerObject.Inven.Items.Values.Where(i => i.Equipped).Select(i => i.ItemDbId)),
                                new HashSet<int>(tr.B.PlayerObject.Inven.Items.Values.Where(i => i.Equipped).Select(i => i.ItemDbId)));
                        }
                        finally
                        {
                            lock (gate)
                            {
                                tr.Executing = false;
                                Drop(tr);
                            }
                        }

                        Console.WriteLine("[TRADE] Swap " + tr.Id + " " + tr.A.Player + " <-> " + tr.B.Player + " Result=" + res.Result + " Gold=" + tr.A.Offer.Gold + "/" + tr.B.Offer.Gold + " Fee=" + res.FeeA + "/" + res.FeeB);

                        if (res.Result != "Ok")
                        {
                            session.Send(Reply(q, res.Result));
                            Notify(tr, PhaseCancelled, "Failed:" + res.Result);
                            return;
                        }

                        tr.A.Session.SendInventoryAfter(tr.A.PlayerObject, res.ChangeA);
                        tr.B.Session.SendInventoryAfter(tr.B.PlayerObject, res.ChangeB);

                        foreach (var side in new[] { tr.A, tr.B })
                        {
                            bool a = side == tr.A;
                            var done = new S_Trade
                            {
                                TradeId = tr.Id,
                                Phase = PhaseDone,
                                Me = a ? shownA : shownB,
                                Partner = a ? shownB : shownA
                            };
                            done.Result = side == mine ? "Ok" : "Push";

                            if (side == mine)
                            {
                                done.RequestId = q.RequestId;
                                done.Action = q.Action;
                            }

                            done.SentGold = side.Offer.Gold;
                            done.Fee = a ? res.FeeB : res.FeeA;
                            done.ReceivedGold = a ? res.ReceivedA : res.ReceivedB;
                            done.InventoryGold = a ? res.GoldA : res.GoldB;
                            side.Session.Send(done);
                            side.Session.Send(new S_Gold
                            {
                                Gold = done.InventoryGold,
                                Limit = StorageRules.InventoryGoldLimit(StorageRules.CharacterLevel)
                            });
                        }

                        return;
                    }
            }

            session.Send(Reply(q, "Invalid", tr, mine));
        }
    }
}
