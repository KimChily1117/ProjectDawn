using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf.Protocol;

namespace Server.Game.Storage
{
    // 2026-12-06 player mail (우편함): gold + up to 10 items, kept StorageRules.MailKeepDays days, then deleted with whatever was not claimed.
    public static class MailService
    {
        public sealed class Outcome
        {
            public S_Mail Reply;
            public InventoryChange Change;
            public int NotifyPlayerDbId;
        }

        public static Outcome Execute(int account, int character, C_Mail request, ISet<int> equippedNow, DateTime? nowOverride = null)
        {
            var reply = new S_Mail
            {
                RequestId = request?.RequestId ?? 0,
                Action = request?.Action ?? 0,
                KeepDays = StorageRules.MailKeepDays
            };
            var outcome = new Outcome { Reply = reply };

            if (request == null || request.Action < 0 || request.Action > 5)
            {
                reply.Result = "Invalid";
                return outcome;
            }

            if (!StorageSchema.Ready)
            {
                reply.Result = "Unavailable";
                return outcome;
            }

            DateTime now = nowOverride ?? DateTime.UtcNow;

            switch (request.Action)
            {
                case 0:
                case 1:
                    {
                        reply.Result = StorageTx.Run(t =>
                        {
                            var o = StorageOwner.Begin(t, account, character);

                            if (o == null)
                            {
                                return "Invalid";
                            }

                            PurgeFor(t, character, now);
                            string r = "Ok";

                            if (request.Action == 1)
                            {
                                if (request.MailIds.Count != 1)
                                {
                                    r = "Invalid";
                                }
                                else if (t.Exec(
                                    "UPDATE " + StorageTx.T("Mail") + " SET IsRead=1 WHERE MailId=@m AND RecipientPlayerDbId=@p",
                                    "@m",
                                    request.MailIds[0],
                                    "@p",
                                    character) == 0)
                                {
                                    r = "Missing";
                                }
                            }

                            List(t, o, now, reply);
                            t.Commit();
                            return r;
                        });
                        return outcome;
                    }
                case 2:
                    { // claim: every mail is all-or-nothing on its own
                        if (request.MailIds.Count == 0 || request.MailIds.Count > StorageRules.MailListLimit)
                        {
                            reply.Result = "Invalid";
                            return outcome;
                        }

                        var change = new InventoryChange();
                        string first = "Ok";

                        foreach (long id in request.MailIds.Distinct())
                        {
                            InventoryChange one = null;
                            string r = StorageTx.Run(t =>
                            {
                                var o = StorageOwner.Begin(t, account, character);

                                if (o == null)
                                {
                                    return "Invalid";
                                }

                                string why = Claim(t, o, id, now);

                                if (why == "Ok")
                                {
                                    o.SaveGold(t);
                                    t.Commit();
                                    one = o.Change;
                                }

                                return why;
                            });

                            if (one != null)
                            {
                                foreach (int x in one.Removed)
                                {
                                    change.Removed.Add(x);
                                    change.Upserted.Remove(x);
                                }

                                foreach (var kv in one.Upserted)
                                {
                                    change.Upserted[kv.Key] = kv.Value;
                                    change.Removed.Remove(kv.Key);
                                }
                            }

                            if (r != "Ok" && first == "Ok")
                            {
                                first = r;
                            }
                        }

                        outcome.Change = change;
                        Refresh(account, character, now, reply);
                        reply.Result = first;
                        return outcome;
                    }
                case 3:
                    { // delete (only mails without unclaimed gold / items)
                        if (request.MailIds.Count == 0 || request.MailIds.Count > StorageRules.MailListLimit)
                        {
                            reply.Result = "Invalid";
                            return outcome;
                        }

                        reply.Result = StorageTx.Run(t =>
                        {
                            var o = StorageOwner.Begin(t, account, character);

                            if (o == null)
                            {
                                return "Invalid";
                            }

                            string r = "Ok";

                            foreach (long id in request.MailIds.Distinct())
                            {
                                var m = t.Rows(
                                    "SELECT Gold,ClaimedUtc FROM " + StorageTx.T("Mail") + " WHERE MailId=@m AND RecipientPlayerDbId=@p",
                                    "@m",
                                    id,
                                    "@p",
                                    character);

                                if (m.Count == 0)
                                {
                                    r = "Missing";
                                    continue;
                                }

                                bool items = Convert.ToInt64(t.Scalar(
                                    "SELECT COUNT(*) FROM " + StorageTx.T("MailItem") + " WHERE MailId=@m",
                                    "@m",
                                    id)) > 0;

                                if (Convert.ToInt64(m[0][0]) > 0 || items)
                                {
                                    r = "HasAttachments";
                                    continue;
                                }

                                t.Exec(
                                    "DELETE FROM " + StorageTx.T("Mail") + " WHERE MailId=@m AND RecipientPlayerDbId=@p",
                                    "@m",
                                    id,
                                    "@p",
                                    character);
                            }

                            List(t, o, now, reply);
                            t.Commit();
                            return r;
                        });
                        return outcome;
                    }
                case 4:
                    {
                        InventoryChange sent = null;
                        int to = 0;
                        reply.Result = StorageTx.Run(t =>
                        {
                            var o = StorageOwner.Begin(t, account, character);

                            if (o == null)
                            {
                                return "Invalid";
                            }

                            string r = Send(t, o, request, equippedNow, now, out to);

                            if (r == "Ok")
                            {
                                o.SaveGold(t);
                                reply.InventoryGold = o.Gold;
                                t.Commit();
                                sent = o.Change;
                            }
                            else
                            {
                                reply.InventoryGold = o.Gold;
                            }

                            return r;
                        });
                        outcome.Change = sent;
                        outcome.NotifyPlayerDbId = reply.Result == "Ok" ? to : 0;
                        return outcome;
                    }
                case 5:
                    { // compose: the name check button (IDC_BTN_CHECKNAME) before the attachments open; send checks again
                        string name = (request.Recipient ?? "").Trim();

                        if (name.Length == 0 || name.Length > StorageRules.MailRecipientMaxLength)
                        {
                            reply.Result = "NoRecipient";
                            return outcome;
                        }

                        reply.Result = StorageTx.Run(t =>
                        {
                            var to = t.Scalar("SELECT PlayerDbId FROM " + StorageTx.T("Player") + " WHERE PlayerName=@n", "@n", name);
                            return to == null ? "NoRecipient" : Convert.ToInt32(to) == character ? "Self" : "Ok";
                        });
                        return outcome;
                    }
            }

            reply.Result = "Invalid";
            return outcome;
        }

        static string Send(StorageTx t, StorageOwner o, C_Mail q, ISet<int> equippedNow, DateTime now, out int recipient)
        {
            recipient = 0;
            string name = (q.Recipient ?? "").Trim();

            if (name.Length == 0 || name.Length > StorageRules.MailRecipientMaxLength)
            {
                return "NoRecipient";
            }

            if (q.Gold < 0 || q.Items.Count > StorageRules.MailMaxItems)
            {
                return q.Gold < 0 ? "Invalid" : "TooManyItems";
            }

            if (q.Gold == 0 && q.Items.Count == 0)
            {
                return "Invalid";
            }

            if (q.Nonce == 0)
            {
                return "Invalid";
            }

            if (q.Items.Select(i => i.ItemDbId).Distinct().Count() != q.Items.Count)
            {
                return "Invalid";
            }

            var to = t.Scalar("SELECT PlayerDbId FROM " + StorageTx.T("Player") + " WHERE PlayerName=@n", "@n", name);

            if (to == null)
            {
                return "NoRecipient";
            }

            recipient = Convert.ToInt32(to);

            if (recipient == o.Character)
            {
                return "Self";
            }

            if (t.Scalar(
                "SELECT MailId FROM " + StorageTx.T("Mail") + " WHERE SenderPlayerDbId=@p AND SendNonce=@n",
                "@p",
                o.Character,
                "@n",
                q.Nonce) != null)
            {
                return "AlreadySent";
            }

            if (!StorageRules.TryAdd(q.Gold, StorageRules.MailPostage, -1, out long cost) || o.Gold < cost)
            {
                return "Funds";
            }

            var attachments = new List<(int template, int count)>();

            foreach (var it in q.Items)
            {
                var row = o.Inventory.FirstOrDefault(r => r.ItemDbId == it.ItemDbId);
                string why = o.Takeable(row, equippedNow);

                if (why != null)
                {
                    return why;
                }

                int delivered = row.TemplateId;
                if (DnfRaidDemo.RaidGoldShop.IsRemy(delivered))
                {
                    bool external = t.Scalar("SELECT PlayerDbId FROM " + StorageTx.T("Player") +
                        " WHERE PlayerDbId=@r AND AccountDbId=@a", "@r", recipient, "@a", o.Account) == null;
                    if (external && delivered == DnfRaidDemo.RaidGoldShop.BoundRemyId) return "AccountBound";
                    delivered = DnfRaidDemo.RaidGoldShop.AfterTransfer(delivered, external);
                }

                int n;

                if (StorageRules.IsStackable(row.TemplateId, out _))
                {
                    n = it.Count <= 0 ? row.Count : it.Count;

                    if (n > row.Count)
                    {
                        return "Invalid";
                    }
                }
                else
                {
                    if (it.Count > 0 && it.Count != row.Count && it.Count != 1)
                    {
                        return "Invalid";
                    }

                    n = row.Count;
                } // a weapon's Count = reinforcement + 1
                attachments.Add((delivered, n));
                o.TakeFromInventory(t, row, n);
            }

            o.Gold -= cost;
            long mail = t.Insert("INSERT INTO " + StorageTx.T("Mail") + "(RecipientPlayerDbId,SenderPlayerDbId,SenderName,Gold,SentUtc,ExpiresUtc,IsRead,SendNonce) VALUES(@r,@s,@n,@g,@at,@ex,0,@nonce)",
                "@r", recipient, "@s", o.Character, "@n", o.Name
                    ?? "", "@g", q.Gold, "@at", now, "@ex", now + StorageRules.MailKeep, "@nonce", q.Nonce);

            for (int i = 0; i < attachments.Count; i++)
            {
                t.Exec(
                    "INSERT INTO " + StorageTx.T("MailItem") + "(MailId,Position,TemplateId,Count) VALUES(@m,@i,@t,@c)",
                    "@m",
                    mail,
                    "@i",
                    i,
                    "@t",
                    attachments[i].template,
                    "@c",
                    attachments[i].count);
            }

            Console.WriteLine("[MAIL][SENT] From=" + o.Character + " To=" + recipient + " Gold=" + q.Gold + " Items=" + attachments.Count);
            return "Ok";
        }

        static string Claim(StorageTx t, StorageOwner o, long id, DateTime now)
        {
            string lockSql = StorageTx.MySql ? "SELECT Gold,ClaimedUtc,ExpiresUtc,SenderPlayerDbId,SendNonce FROM mail WHERE MailId=@m AND RecipientPlayerDbId=@p FOR UPDATE" :
                "SELECT Gold,ClaimedUtc,ExpiresUtc,SenderPlayerDbId,SendNonce FROM dbo.Mail WITH(UPDLOCK,HOLDLOCK) WHERE MailId=@m AND RecipientPlayerDbId=@p";
            var m = t.Rows(lockSql, "@m", id, "@p", o.Character);

            if (m.Count == 0 || Convert.ToDateTime(m[0][2]) <= now)
            {
                return "Missing";
            }

            long gold = Convert.ToInt64(m[0][0]);
            var items = t.Rows("SELECT TemplateId,Count FROM " + StorageTx.T("MailItem") + " WHERE MailId=@m ORDER BY Position", "@m", id);

            if (m[0][1] != null && m[0][1] != DBNull.Value)
            {
                return "AlreadyClaimed";
            }

            if (gold > 0)
            {
                if (!StorageRules.TryAdd(o.Gold, gold, o.GoldLimit, out long sum))
                {
                    return "GoldLimit";
                }

                o.Gold = sum;
            }

            foreach (var it in items)
            {
                int template = Convert.ToInt32(it[0]), count = Convert.ToInt32(it[1]);
                bool received = Convert.ToInt32(m[0][3]) == AuctionService.MailSender
                    ? AuctionService.ClaimItem(t, o, Convert.ToInt64(m[0][4]), template, count)
                    : o.PutInInventory(t, template, count);
                if (!received)
                {
                    return "InventoryFull";
                }
            }

            t.Exec("DELETE FROM " + StorageTx.T("MailItem") + " WHERE MailId=@m", "@m", id);
            t.Exec("UPDATE " + StorageTx.T("Mail") + " SET Gold=0,IsRead=1,ClaimedUtc=@now WHERE MailId=@m", "@now", now, "@m", id);
            Console.WriteLine("[MAIL][CLAIMED] Player=" + o.Character + " Mail=" + id + " Gold=" + gold + " Items=" + items.Count);
            return "Ok";
        }

        static void Refresh(int account, int character, DateTime now, S_Mail reply)
        {
            StorageTx.Run(t =>
            {
                var o = StorageOwner.Begin(
                t,
                account,
                character);

                if (o != null)
                {
                    List(t, o, now, reply);
                    t.Commit();
                }

                return 0;
            });
        }

        static void List(StorageTx t, StorageOwner o, DateTime now, S_Mail reply)
        {
            reply.Mails.Clear();
            reply.InventoryGold = o.Gold;
            var mails = t.Rows("SELECT MailId,SenderName,Gold,SentUtc,ExpiresUtc,IsRead,ClaimedUtc FROM " + StorageTx.T("Mail") +
                " WHERE RecipientPlayerDbId=@p AND ExpiresUtc>@now ORDER BY SentUtc DESC, MailId DESC", "@p", o.Character, "@now", now);
            var byId = new Dictionary<long, MailInfo>();

            foreach (var r in mails.Take(StorageRules.MailListLimit))
            {
                var info = new MailInfo
                {
                    MailId = Convert.ToInt64(r[0]),
                    SenderName = Convert.ToString(r[1]) ?? "",
                    Gold = Convert.ToInt64(r[2]),
                    SentUnixMs = UnixMs(Convert.ToDateTime(r[3])),
                    ExpiresUnixMs = UnixMs(Convert.ToDateTime(r[4])),
                    Read = Convert.ToBoolean(r[5]),
                    Claimed = r[6] != null && r[6] != DBNull.Value
                };
                reply.Mails.Add(info);
                byId[info.MailId] = info;
            }

            if (byId.Count > 0)
            {
                var items = t.Rows("SELECT i.MailId,i.Position,i.TemplateId,i.Count FROM " + StorageTx.T("MailItem") + " i JOIN " + StorageTx.T("Mail") +
                    " m ON m.MailId=i.MailId WHERE m.RecipientPlayerDbId=@p AND m.ExpiresUtc>@now ORDER BY i.MailId,i.Position", "@p", o.Character, "@now", now);

                foreach (var r in items)
                {
                    if (byId.TryGetValue(Convert.ToInt64(r[0]), out var info))
                    {
                        var d = StorageService.Describe(Convert.ToInt32(r[1]), Convert.ToInt32(r[2]), Convert.ToInt32(r[3]));
                        info.Items.Add(new MailAttachment
                        {
                            Position = d.Slot,
                            TemplateId = d.TemplateId,
                            Count = d.Count,
                            DisplayName = d.DisplayName,
                            IconPath = d.IconPath,
                            Reinforcement = d.Reinforcement
                        });
                    }
                }
            }

            reply.Unread = reply.Mails.Count(m => !m.Read);
        }

        static long UnixMs(DateTime utc) => (long)(DateTime.SpecifyKind(utc, DateTimeKind.Utc) - DateTime.UnixEpoch).TotalMilliseconds;

        public static int Unread(int character, DateTime? nowOverride = null)
        {
            if (!StorageSchema.Ready || character <= 0)
            {
                return 0;
            }

            DateTime now = nowOverride ?? DateTime.UtcNow;
            return StorageTx.Run(t => Convert.ToInt32(t.Scalar(
                "SELECT COUNT(*) FROM " + StorageTx.T("Mail") + " WHERE RecipientPlayerDbId=@p AND IsRead=0 AND ExpiresUtc>@now",
                "@p",
                character,
                "@now",
                now)));
        }

        // expired mail goes with its unclaimed gold and items (MailItem rows cascade)
        static void PurgeFor(StorageTx t, int character, DateTime now)
        {
            t.Exec(
                "DELETE FROM " + StorageTx.T("Mail") + " WHERE RecipientPlayerDbId=@p AND ExpiresUtc<=@now",
                "@p",
                character,
                "@now",
                now);
        }

        public static int PurgeExpired(DateTime? nowOverride = null)
        {
            if (!StorageSchema.Ready)
            {
                return 0;
            }

            DateTime now = nowOverride ?? DateTime.UtcNow;
            return StorageTx.Run(t =>
            {
                int n = t.Exec(
                "DELETE FROM " + StorageTx.T("Mail") + " WHERE ExpiresUtc<=@now",
                "@now",
                now);
                t.Commit();
                return n;
            });
        }
        static System.Threading.Timer expiry, auctions;
        static int sweeping;
        static readonly object expiryGate = new object();

        // the expiry job: every 10 minutes on a pool thread (also purged lazily whenever a mailbox is listed)
        public static void StartExpiryJob()
        {
            lock (expiryGate)
            {
                if (expiry != null)
                {
                    return;
                }

                auctions = new System.Threading.Timer(_ =>
                {
                    if (System.Threading.Interlocked.Exchange(ref sweeping, 1) != 0) return;
                    try { AuctionService.ReturnExpired(); }
                    catch (Exception e) { Console.WriteLine("[AUCTION][EXPIRY_FAILED] " + e.GetType().Name); }
                    finally { System.Threading.Volatile.Write(ref sweeping, 0); }
                }, null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(15));

                expiry = new System.Threading.Timer(_ =>
                {
                    try
                    {
                        int n = PurgeExpired();

                        if (n > 0)
                        {
                            Console.WriteLine("[MAIL][EXPIRED] Deleted=" + n);
                        }
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("[MAIL][EXPIRY_FAILED] " + e.GetType().Name);
                    }
                }, null, TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(10));
            }
        }
    }
}
