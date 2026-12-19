using System;
using System.Collections.Generic;
using System.Linq;
using DnfRaidDemo;
using Google.Protobuf.Protocol;
using Server.DB;
using Server.Data;

namespace Server.Game.Storage
{
    public static class AuctionService
    {
        const int PageSize = 7;
        const int Open = 0, Sold = 1, Returned = 2, Paid = 3;
        static string Table => StorageTx.T("AuctionListing");
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // Only the game session supplies owner IDs. The HTTP projection always uses account 0.
        public static S_Auction Search(string query, int page) =>
            Execute(0, 0, new C_Auction { Query = query ?? "", Page = page }, null, out _);

        public static S_Auction Execute(int account, int character, C_Auction q, ISet<int> equipped,
            out InventoryChange change)
        {
            InventoryChange committed = null;
            var result = StorageTx.Run(t =>
            {
                var reply = new S_Auction { RequestId = q.RequestId, Action = q.Action, Result = "Invalid" };
                if (q.Action == 0 || q.Action == 1)
                {
                    if (q.Page < 0 || q.Page > 10000 || q.Query.Length > 60 ||
                        (q.Action == 1 && (character <= 0 || account <= 0))) return reply;
                    ListRows(t, account, character, q, reply);
                    reply.Result = "Ok";
                    return reply;
                }

                var owner = StorageOwner.Begin(t, account, character);
                if (owner == null) return reply;
                if (q.Action == 2) reply.Result = Register(t, owner, q, equipped, reply);
                if (q.Action == 3 || q.Action == 4) reply.Result = Resolve(t, owner, q);
                if (reply.Result == "Ok")
                {
                    t.Commit();
                    committed = owner.Change;
                }
                return reply;
            });
#if NET10_0_OR_GREATER
            if(committed!=null) DawnData.Invalidate();
#endif
            change = committed;
            if (committed != null && (q.Action == 3 || q.Action == 4)) Notify(character);
            return result;
        }

        static void ListRows(StorageTx t, int account, int character, C_Auction q, S_Auction reply)
        {
            long now = Now;
            string filter = q.Action == 1
                ? "SellerId=@seller AND SellerAccount=@account AND StateCode IN (0,1)"
                : "StateCode=0 AND ExpiresMs>@now";
            string match = string.IsNullOrWhiteSpace(q.Query) ? "1" : StorageTx.MySql ? "LOCATE(@word,ItemName)" : "CHARINDEX(@word,ItemName)";
            string paging = StorageTx.MySql ? " LIMIT @take OFFSET @skip" : " OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY";
            var rows = t.Rows("SELECT ListingId,TemplateId,ItemName,Quantity,UnitPrice,ExpiresMs,StateCode,SellerAccount,GearCount,Fee FROM "
                + Table + " WHERE " + filter + " AND " + match + ">0 ORDER BY ListingId DESC" + paging,
                "@now", now, "@seller", character, "@account", account, "@word", q.Query.Trim(),
                "@skip", q.Page * PageSize, "@take", PageSize + 1);
            reply.More = rows.Count > PageSize;
            foreach (var r in rows.Take(PageSize))
            {
                var expiry = Convert.ToInt64(r[5]);
                reply.Rows.Add(new AuctionRow
                {
                    ListingId = Convert.ToInt64(r[0]), TemplateId = (int)r[1], ItemName = (string)r[2],
                    Quantity = (int)r[3], UnitPrice = Convert.ToInt64(r[4]), ExpiresMs = expiry,
                    Status = (int)r[6] == Sold ? "Sold" : expiry <= now ? "Expired" : "Active",
                    Mine = (int)r[7] == account, Reinforcement = Math.Max(0, (int)r[8] - 1),
                    Fee = Convert.ToInt64(r[9])
                });
            }
        }

        static string Register(StorageTx t, StorageOwner o, C_Auction q, ISet<int> equipped, S_Auction reply)
        {
            if (!Guid.TryParseExact(q.Nonce, "N", out var nonce) || q.Quantity <= 0 ||
                q.UnitPrice < 1 || q.UnitPrice > o.GoldLimit / q.Quantity) return "Invalid";
            var prior = t.Scalar("SELECT ListingId FROM " + Table + " WHERE SellerId=@s AND Nonce=@n",
                "@s", o.Character, "@n", nonce.ToString("N"));
            if (prior != null)
            {
                reply.ListingId = Convert.ToInt64(prior);
                return "Duplicate";
            }
            var item = o.Inventory.FirstOrDefault(x => x.ItemDbId == q.ItemDbId);
            string error = GoldRules.Tradeable(t, item, equipped);
            if (error != null) return error;
            bool stack = StorageRules.IsStackable(item.TemplateId, out int max);
            if (q.Quantity > (stack ? Math.Min(max, item.Count) : 1)) return "Invalid";
            if (stack) o.TakeFromInventory(t, item, q.Quantity);
            else
            {
                // Keep the original gear row (including the raid grant FK and reinforcement).
                if (t.Exec("UPDATE " + StorageTx.T("Item") +
                    " SET OwnerDbId=NULL WHERE ItemDbId=@id AND OwnerDbId=@owner AND Equipped=0",
                    "@id", item.ItemDbId, "@owner", o.Character) != 1) return "ItemMissing";
                o.Change.Removed.Add(item.ItemDbId);
            }
            long now = Now;
            reply.ListingId = t.Insert("INSERT INTO " + Table +
                " (SellerId,SellerAccount,Nonce,TemplateId,ItemName,Quantity,GearId,GearCount,UnitPrice,Fee,CreatedMs,ExpiresMs,StateCode)" +
                " VALUES(@s,@a,@n,@t,@name,@q,@id,@count,@price,@fee,@now,@end,0)",
                "@s", o.Character, "@a", o.Account, "@n", nonce.ToString("N"), "@t", item.TemplateId,
                "@name", DataManager.ItemDict[item.TemplateId].name, "@q", q.Quantity,
                "@id", stack ? 0 : item.ItemDbId, "@count", stack ? 0 : item.Count,
                "@price", q.UnitPrice, "@fee", RaidGoldShop.TradeFee(q.UnitPrice * q.Quantity),
                "@now", now, "@end", now + 86400000L);
            return "Ok";
        }

        static string Resolve(StorageTx t, StorageOwner o, C_Auction q)
        {
            if (!t.Lock("AuctionListing", "ListingId", q.ListingId)) return "Unavailable";
            var r = t.Rows("SELECT SellerAccount,SellerId,TemplateId,Quantity,UnitPrice,ExpiresMs,StateCode,GearId,GearCount,Fee FROM "
                + Table + " WHERE ListingId=@id", "@id", q.ListingId).Single();
            int state = (int)r[6], quantity = (int)r[3];
            long now = Now, price = Convert.ToInt64(r[4]), total = checked(price * quantity);
            bool buy = q.Action == 3;
            if (buy)
            {
                if ((int)r[0] == o.Account) return "OwnListing";
                if (state != Open || now >= Convert.ToInt64(r[5])) return "Unavailable";
                if (q.UnitPrice != price || q.Quantity != quantity) return "Invalid";
                if (o.Gold < total) return "NotEnoughGold";
                o.Gold -= total;
                o.SaveGold(t);
            }
            else
            {
                if ((int)r[0] != o.Account || (int)r[1] != o.Character || state > Sold) return "Unavailable";
                if (state == Sold)
                {
                    if (!StorageRules.TryAdd(o.Gold, total - Convert.ToInt64(r[9]), o.GoldLimit, out long sum)) return "GoldLimit";
                    o.Gold = sum;
                    o.SaveGold(t);
                }
            }
            if (state == Open)
                SendItem(t, q.ListingId, o.Character, buy ? "구매" : now >= Convert.ToInt64(r[5]) ? "유찰" : "취소",
                    RaidGoldShop.AfterTransfer((int)r[2], buy), (int)r[7] == 0 ? quantity : (int)r[8]);
            string update = buy ? "BuyerId=@buyer,SoldMs=@now" : "ClosedMs=@now";
            return t.Exec("UPDATE " + Table + " SET StateCode=@newState," + update + " WHERE ListingId=@id AND StateCode=@old",
                "@newState", buy ? Sold : state == Sold ? Paid : Returned, "@buyer", o.Character,
                "@now", now, "@id", q.ListingId, "@old", state) == 1 ? "Ok" : "Unavailable";
        }

        // Reserved sender. One nonce per listing, even when the seller settles before the buyer claims.
        internal const int MailSender = -1;

        static void SendItem(StorageTx t, long listing, int recipient, string reason, int template, int count)
        {
            var now = DateTime.UtcNow;
            long mail = t.Insert("INSERT INTO " + StorageTx.T("Mail") +
                " (RecipientPlayerDbId,SenderPlayerDbId,SenderName,Gold,SentUtc,ExpiresUtc,IsRead,SendNonce)" +
                " VALUES(@p,@sender,@name,0,@at,@end,0,@listing)", "@p", recipient, "@sender", MailSender,
                "@name", "[시스템] 경매장 " + reason, "@at", now, "@end", now + StorageRules.MailKeep, "@listing", listing);
            t.Exec("INSERT INTO " + StorageTx.T("MailItem") +
                " (MailId,Position,TemplateId,Count) VALUES(@m,0,@t,@c)", "@m", mail, "@t", template, "@c", count);
        }

        static void Notify(int player)
        {
            try
            {
                var session = SessionManager.Instance.FindByPlayerDbId(player);
                if (session != null) session.Send(new S_MailNotice { Unread = MailService.Unread(player) });
            }
            catch (Exception e) { Console.WriteLine("[AUCTION][NOTICE] " + e.GetType().Name); }
        }

        public static int ReturnExpired()
        {
            var ids = StorageTx.Run(t => t.Rows("SELECT " + (StorageTx.MySql ? "" : "TOP (100) ") +
                "ListingId FROM " + Table + " WHERE StateCode=0 AND ExpiresMs<=@now ORDER BY ListingId" +
                (StorageTx.MySql ? " LIMIT 100" : ""), "@now", Now));
            int sent = 0;
            foreach (var row in ids)
            {
                long id = Convert.ToInt64(row[0]);
                int recipient = StorageTx.Run(t =>
                {
                    if (!t.Lock("AuctionListing", "ListingId", id, "StateCode=0 AND ExpiresMs<=@now", "@now", Now)) return 0;
                    var r = t.Rows("SELECT SellerId,TemplateId,Quantity,GearId,GearCount FROM " + Table +
                        " WHERE ListingId=@id", "@id", id).Single();
                    SendItem(t, id, (int)r[0], "유찰", (int)r[1], (int)r[3] == 0 ? (int)r[2] : (int)r[4]);
                    t.Exec("UPDATE " + Table + " SET StateCode=2,ClosedMs=@now WHERE ListingId=@id", "@now", Now, "@id", id);
                    t.Commit();
                    return (int)r[0];
                });
                if (recipient > 0) { sent++; Notify(recipient); }
            }
#if NET10_0_OR_GREATER
            if(sent>0) DawnData.Invalidate();
#endif
            return sent;
        }

        internal static bool ClaimItem(StorageTx t, StorageOwner o, long listing, int template, int count)
        {
            var r = t.Rows("SELECT GearId,GearCount,TemplateId,Quantity,StateCode,SellerId,BuyerId FROM " + Table +
                " WHERE ListingId=@id", "@id", listing).Single();
            int gear = (int)r[0];
            bool purchased = (int)r[4] == Sold || (int)r[4] == Paid;
            if ((!purchased && (int)r[4] != Returned) || (int)r[purchased ? 6 : 5] != o.Character ||
                RaidGoldShop.AfterTransfer((int)r[2], purchased) != template || (int)r[gear == 0 ? 3 : 1] != count)
                throw new InvalidOperationException("Auction attachment mismatch");
            return Deliver(t, o, template, count, gear, count);
        }

        static bool Deliver(StorageTx t, StorageOwner o, int template, int qty, int gear, int count)
        {
            if (gear == 0) return o.PutInInventory(t, template, qty);
            int? slot = Inventory.EmptySlot(o.Inventory.Select(i => i.Slot));
            if (slot == null || t.Exec("UPDATE " + StorageTx.T("Item") +
                " SET OwnerDbId=@o,Slot=@s WHERE ItemDbId=@id AND OwnerDbId IS NULL AND TemplateId=@t AND Count=@c",
                "@o", o.Character, "@s", slot.Value, "@id", gear, "@t", template, "@c", count) != 1) return false;
            o.Change.Upserted[gear] = new ItemDb { ItemDbId = gear, OwnerDbId = o.Character,
                Slot = slot.Value, TemplateId = template, Count = count };
            return true;
        }
    }
}
