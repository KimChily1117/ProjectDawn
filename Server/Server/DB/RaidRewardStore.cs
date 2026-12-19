using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Google.Protobuf.Protocol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Newtonsoft.Json;
using Server.Data;

namespace Server.DB
{
    public sealed class RaidRewardRecord
    {
        public long Encounter;
        public DateTime CompletedUtc;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public string SummaryJson;
        // 2026-12-12 reward: the content (RaidCatalog) the gold amount is checked against. 0 = a receipt written before the gold reward
        //  (ignored when 0, so its original digest stays replayable); such a receipt must carry no gold.
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int Content;
        public List<RaidRewardRecipient> Recipients = new List<RaidRewardRecipient>();
    }

    public sealed class RaidRewardRecipient
    {
        public int Slot, AccountId, CharacterId, Amount;
        // Ignore zero when hashing older journal receipts; their original digest must remain replayable.
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int EquipmentTemplate;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public string EquipmentName;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public string EquipmentIcon;
        // 2026-12-12 reward: the requested gold (RaidRewardRules.GoldFor). What was actually paid (capped at the bag gold limit) is a
        //  delivery fact of the SQL commit (RaidRewardGold.GoldPaid), not part of the digest.
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public long Gold;
        public string Name, Reason;
        public bool Eligible;
    }

    public static class RaidRewardStore
    {
        public const int ClearTokens = 100;

        // PC equipment round 2 (user 2026-11-19): the reward pool = the job's PC collection weapons (only weapons the job can equip in the
        //  original; the Dawn 92001~92004 became their PC ids, 광검 92005 / 91005 and the mobile 1000000+ weapons are retired).
        public static bool ValidEquipment(int template) => template == 0 || Server.Game.Object.PcWeaponCollection.IsCollection(template);

        public static bool ValidEquipmentForJob(int template, int job) => template == 0 ||
            (Server.Game.Object.PcWeaponCollection.IsCollection(template) && Server.Game.Object.PcWeaponCollection.Allows(
                DataManager.ItemDict[template],
                job));

        // 2026-12-12 reward (user decision): any job's collection weapon whose original attach is 1 (trade) / 2 (free), so the auction house
        //  takes it as it is (GoldRules.Tradeable = RaidGranted row + RaidGoldShop.TradeableAttach). The 144 sealed (attach 4 / 5) weapons and
        //  the FarmShop pioneer weapons (no RaidGoldShop row) are out: 525 of 669 in our data.
        public static bool ValidRewardWeapon(int template) => Server.Game.Object.PcWeaponCollection.IsCollection(template)
            && DnfRaidDemo.RaidGoldShop.TradeableAttach(template);

        // jobs whose weapons the pool covers (DnfRaidDemo.CharacterJob 0..4)
        public static readonly int[] RewardJobs = { 0, 1, 2, 3, 4 };

        // the tradeable reward weapons one job can equip (a weapon two jobs share is in both lists)
        public static int[] RewardPool(int job) => DataManager.ItemDict.Values.OfType<WeaponData>()
            .Where(w => w.collectionWeapon && ValidRewardWeapon(w.id) && Server.Game.Object.PcWeaponCollection.Allows(w, job))
            .Select(w => w.id).Distinct().OrderBy(i => i).ToArray();

        static int[][] pools;

        // 2026-12-12 (user decision D3): the job first, uniformly (1/5), then uniformly among that job's tradeable weapons; the clearer's
        //  own job does not matter. roll(n) returns 0..n-1 (tests pass a seeded one).
        public static int RollEquipment(Func<int, int> roll = null)
        {
            roll = roll ?? (n => RandomNumberGenerator.GetInt32(n));
            var all = pools ?? (pools = RewardJobs.Select(RewardPool).ToArray());
            var jobs = all.Where(p => p.Length > 0).ToArray();

            if (jobs.Length == 0)
            {
                return 0;
            }

            var pool = jobs[roll(jobs.Length)];
            return pool[roll(pool.Length)];
        }

        // A write-ahead receipt written before round 2 may name a retired template (mobile 1000000+, 광검 92005, the Dawn 92001~92004).
        //  Save validates equipment before it looks for an existing receipt, so such a file would retry forever ([RAID_REWARD_RETRY]):
        //  an already-committed encounter is dropped from the outbox, an uncommitted one keeps its tokens and loses only the retired item.
        public static bool HasRetiredEquipment(RaidRewardRecord record) => record.Recipients.Any(r => r.EquipmentTemplate != 0
            && !ValidEquipment(r.EquipmentTemplate));

        public static void StripRetiredEquipment(RaidRewardRecord record)
        {
            foreach (var r in record.Recipients)
            {
                if (r.EquipmentTemplate != 0 && !ValidEquipment(r.EquipmentTemplate))
                {
                    r.EquipmentTemplate = 0;
                    r.EquipmentName = null;
                    r.EquipmentIcon = null;
                    r.Reason = "RetiredEquipment";
                }
            }
        }

        public static bool EncounterCommitted(long encounter)
        {
            using (var db = new AppDbContext())
            {
                db.Database.OpenConnection();
                using (var cmd = db.Database.GetDbConnection().CreateCommand())
                {
                    cmd.CommandTimeout = 10;
                    Add(cmd, "@enc", encounter);
                    cmd.CommandText = DatabaseSettings.IsMySql
                        ? "SELECT COUNT(*) FROM raidrewardencounter WHERE Encounter=@enc"
                        : "SELECT COUNT(*) FROM dbo.RaidRewardEncounter WHERE Encounter=@enc";
                    return Convert.ToInt64(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public static S_RaidRewards Packet(RaidRewardRecord record, string status, long total = -1)
        {
            var packet = new S_RaidRewards { Encounter = record.Encounter, Status = status, TotalTokens = total };

            if (!string.IsNullOrEmpty(record.SummaryJson))
            {
                packet.Summary = Google.Protobuf.JsonParser.Default.Parse<RaidResultSummary>(record.SummaryJson);
            }

            packet.Entries.AddRange(record.Recipients.OrderBy(r => r.Slot).Select(r => new RaidReward
            {
                Slot = r.Slot,
                PlayerDbId = r.CharacterId,
                Name = r.Name,
                Eligible = r.Eligible,
                Amount = r.Amount,
                Reason = r.Reason,
                EquipmentTemplate = r.EquipmentTemplate,
                EquipmentName = r.EquipmentName ?? "",
                EquipmentIcon = r.EquipmentIcon ?? "",
                Gold = r.Gold,
                GoldPaid = -1 // 2026-12-12: not committed yet (the Saved receipt carries the paid amount)
            }));
            return packet;
        }

        // The receipt is the balance source: no separate wallet increment can be repeated after an ambiguous commit.
        public static void Save(RaidRewardRecord record)
        {
            if (record.Encounter <= 0 || record.Recipients.Count < 1 || record.Recipients.Count > 4 || record.Recipients.Select(r => r.Slot)
                .Distinct()
                .Count() != record.Recipients.Count ||
                record.Recipients.Select(r => r.CharacterId)
                    .Distinct()
                    .Count() != record.Recipients.Count || record.Recipients.Any(r => r.CharacterId <= 0
                    || r.AccountId <= 0
                    || r.Slot < 0
                    || r.Slot >= record.Recipients.Count
                    || r.Amount != (r.Eligible ? ClearTokens : 0)
                    || r.Gold != (r.Eligible && record.Content != 0 ? ProjectDawn.Combat.RaidRewardRules.GoldFor(record.Content) : 0)))
            {
                throw new InvalidDataException("Invalid server reward record");
            }

            // 2026-12-12: gold receipts roll from the tradeable pool (any job); older receipts (Content 0) keep the old rule (a collection weapon)
            if (record.Recipients.Any(r => r.EquipmentTemplate != 0 && (!r.Eligible || !ValidEquipment(r.EquipmentTemplate)
                || record.Content != 0 && !ValidRewardWeapon(r.EquipmentTemplate))))
            {
                throw new InvalidDataException("Invalid reward equipment");
            }

            if (record.Recipients.Any(r => r.Gold > 0) && !RaidRewardGoldSchema.Ready)
            {
                throw new InvalidOperationException("RaidRewardGold table missing: run Tools/scripts/Migrate-VaultMail.ps1");
            }

            string digest;
            using (var sha = SHA256.Create())
            {
                digest = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(record))))
                    .Replace("-", "");
            }

            if (DatabaseSettings.IsMySql)
            {
                MySqlRewards.Save(record, digest);
                return;
            }

            using (var db = new AppDbContext())
            {
                db.Database.OpenConnection();
                using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
                {
                    var connection = db.Database.GetDbConnection();
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.Transaction = tx.GetDbTransaction();
                        cmd.CommandTimeout = 10;
                        Add(cmd, "@enc", record.Encounter);
                        Add(cmd, "@digest", digest);
                        Add(cmd, "@at", record.CompletedUtc);
                        cmd.CommandText = "SELECT Digest FROM dbo.RaidRewardEncounter WITH (UPDLOCK,HOLDLOCK) WHERE Encounter=@enc";
                        var existing = cmd.ExecuteScalar();

                        if (existing != null)
                        {
                            if ((string)existing != digest)
                            {
                                throw new InvalidDataException("Reward receipt conflict");
                            }

                            tx.Commit();
                            return;
                        }

                        cmd.CommandText = "INSERT dbo.RaidRewardEncounter(Encounter,Digest,CompletedUtc) VALUES(@enc,@digest,@at)";
                        cmd.ExecuteNonQuery();

                        foreach (var r in record.Recipients)
                        {
                            cmd.Parameters.Clear();
                            Add(cmd, "@enc", record.Encounter);
                            Add(cmd, "@char", r.CharacterId);
                            Add(cmd, "@account", r.AccountId);
                            Add(cmd, "@slot", r.Slot);
                            Add(cmd, "@name", r.Name);
                            Add(cmd, "@eligible", r.Eligible);
                            Add(cmd, "@amount", r.Amount);
                            Add(cmd, "@reason", r.Reason);
                            Add(cmd, "@template", r.EquipmentTemplate);
                            Add(cmd, "@equipmentName", r.EquipmentName ?? "");
                            Add(cmd, "@icon", r.EquipmentIcon ?? "");
                            cmd.CommandText = "SELECT Job FROM dbo.Player WITH(UPDLOCK,HOLDLOCK) WHERE PlayerDbId=@char AND AccountDbId=@account";
                            var job = cmd.ExecuteScalar();

                            // 2026-12-12: the weapon is no longer tied to the owner's job (any job's tradeable weapon), only the owner is checked
                            if (job == null)
                            {
                                throw new InvalidDataException("Reward owner mismatch");
                            }

                            bool grantEquipment = PrepareEquipmentGrant(cmd, r, false);
                            cmd.CommandText = "INSERT dbo.RaidRewardGrant(Encounter,PlayerDbId,Slot,Name,Eligible,Amount,Reason,EquipmentTemplate,EquipmentName,EquipmentIcon) SELECT @enc,PlayerDbId,@slot,@name,@eligible,@amount,@reason,@template,@equipmentName,@icon FROM dbo.Player WITH(UPDLOCK,HOLDLOCK) WHERE PlayerDbId=@char AND AccountDbId=@account";

                            if (cmd.ExecuteNonQuery() != 1)
                            {
                                throw new InvalidDataException("Reward owner mismatch");
                            }

                            if (grantEquipment)
                            {
                                // Receipt and owned item commit together. Replaying a committed encounter returns above.
                                cmd.CommandText = "INSERT dbo.Item(TemplateId,Count,Slot,Equipped,OwnerDbId) OUTPUT INSERTED.ItemDbId VALUES(@template,1,@bagSlot,0,@char)";
                                int item = Convert.ToInt32(cmd.ExecuteScalar());
                                Add(cmd, "@item", item);
                                cmd.CommandText = "UPDATE dbo.RaidRewardGrant SET EquipmentItemDbId=@item WHERE Encounter=@enc AND PlayerDbId=@char";
                                cmd.ExecuteNonQuery();
                            }

                            GrantGold(cmd, record.Encounter, r, false);
                        }

                        SaveSummary(cmd, record, false);
                        tx.Commit();
                    }
                }
            }
        }

        // Digest identifies the immutable requested reward; the grant row records actual delivery.
        // A full bag yields tokens without an equipment row. Retries keep the same intent digest.
        internal static bool PrepareEquipmentGrant(System.Data.Common.DbCommand cmd, RaidRewardRecipient recipient, bool mysql)
        {
            if (recipient.EquipmentTemplate == 0)
            {
                return false;
            }

            cmd.CommandText = mysql
                ? "SELECT Slot FROM item WHERE OwnerDbId=@char"
                : "SELECT Slot FROM dbo.Item WITH(UPDLOCK,HOLDLOCK) WHERE OwnerDbId=@char";
            var slots = new List<int>();
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    slots.Add(reader.GetInt32(0));
                }
            }

            var slot = Server.Game.Inventory.EmptySlot(slots);

            if (!slot.HasValue)
            {
                cmd.Parameters["@template"].Value = 0;
                cmd.Parameters["@equipmentName"].Value = "";
                cmd.Parameters["@icon"].Value = "";
                cmd.Parameters["@reason"].Value = "ClearInventoryFull";
                return false;
            }

            Add(cmd, "@bagSlot", slot.Value);
            return true;
        }

        // 2026-12-12 reward gold: in the receipt's transaction, up to the bag gold limit (D7: the rest is not paid; GoldPaid < Gold on the
        //  receipt). The CharacterStorage row is created the way StorageService creates it (QA start gold seed) when the character has none.
        //  A full bag does not matter (gold is not an item). Replaying a committed encounter returns before this (the receipt row exists).
        internal static long GrantGold(System.Data.Common.DbCommand cmd, long encounter, RaidRewardRecipient r, bool mysql)
        {
            if (r.Gold <= 0)
            {
                return 0;
            }

            string storage = mysql ? "characterstorage" : "dbo.CharacterStorage";
            Set(cmd, "@goldChar", r.CharacterId);
            Set(cmd, "@goldEnc", encounter);
            cmd.CommandText = mysql
                ? "SELECT Gold FROM characterstorage WHERE PlayerDbId=@goldChar FOR UPDATE"
                : "SELECT Gold FROM dbo.CharacterStorage WITH(UPDLOCK,HOLDLOCK) WHERE PlayerDbId=@goldChar";
            var found = cmd.ExecuteScalar();
            long limit = Server.Game.Storage.StorageRules.InventoryGoldLimit(Server.Game.Storage.StorageRules.CharacterLevel);
            long current;

            if (found == null || found is DBNull)
            {
                current = Math.Min(Server.Game.Storage.StorageOwner.QaStartGold, limit);
                Set(cmd, "@goldSeed", current);
                cmd.CommandText = "INSERT INTO " + storage + "(PlayerDbId,Gold,CargoGold,CargoGrade,Cargo2Grade) VALUES(@goldChar,@goldSeed,0,0,-1)";
                cmd.ExecuteNonQuery();
            }
            else
            {
                current = Convert.ToInt64(found);
            }

            long paid = ProjectDawn.Combat.RaidRewardRules.PayableGold(current, r.Gold, limit);
            Set(cmd, "@goldPaid", paid);
            Set(cmd, "@goldAsked", r.Gold);

            if (paid > 0)
            {
                cmd.CommandText = "UPDATE " + storage + " SET Gold=Gold+@goldPaid WHERE PlayerDbId=@goldChar";
                cmd.ExecuteNonQuery();
            }

            cmd.CommandText = "INSERT INTO " + (mysql ? "raidrewardgold" : "dbo.RaidRewardGold")
                + "(Encounter,PlayerDbId,Gold,GoldPaid) VALUES(@goldEnc,@goldChar,@goldAsked,@goldPaid)";
            cmd.ExecuteNonQuery();
            Console.WriteLine("[RAID_REWARD_GOLD] Encounter=" + encounter + " Player=" + r.CharacterId + " Gold=" + r.Gold + " Paid=" + paid
                + (paid < r.Gold ? " GoldLimit" : ""));
            return paid;
        }

        static void Set(System.Data.Common.DbCommand cmd, string name, object value)
        {
            if (cmd.Parameters.Contains(name))
            {
                cmd.Parameters[name].Value = value;
            }
            else
            {
                Add(cmd, name, value);
            }
        }

        // 2026-12-12: the paid gold of a committed receipt (History); legacy receipts have no row (0 / 0)
        internal static void ReadGold(System.Data.Common.DbCommand cmd, S_RaidRewards packet, bool mysql)
        {
            if (!RaidRewardGoldSchema.Ready)
            {
                return;
            }

            cmd.Parameters.Clear();
            Add(cmd, "@enc", packet.Encounter);
            cmd.CommandText = mysql
                ? "SELECT PlayerDbId,Gold,GoldPaid FROM raidrewardgold WHERE Encounter=@enc"
                : "SELECT PlayerDbId,Gold,GoldPaid FROM dbo.RaidRewardGold WHERE Encounter=@enc";
            var rows = new Dictionary<int, (long gold, long paid)>();
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    rows[reader.GetInt32(0)] = (reader.GetInt64(1), reader.GetInt64(2));
                }
            }

            foreach (var e in packet.Entries)
            {
                if (rows.TryGetValue(e.PlayerDbId, out var g))
                {
                    e.Gold = g.gold;
                    e.GoldPaid = g.paid;
                }
            }
        }

        private static void Add(System.Data.Common.DbCommand cmd, string name, object value)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            cmd.Parameters.Add(p);
        }

        public static S_RaidRewards History(int account, int character, long encounter = 0)
        {
            if (DatabaseSettings.IsMySql)
            {
                return MySqlRewards.History(account, character, encounter);
            }

            using (var db = new AppDbContext())
            {
                db.Database.OpenConnection();
                using (var cmd = db.Database.GetDbConnection().CreateCommand())
                {
                    cmd.CommandTimeout = 10;
                    Add(cmd, "@account", account);
                    Add(cmd, "@char", character);
                    Add(cmd, "@enc", encounter);
                    cmd.CommandText = "SELECT COALESCE(SUM(CONVERT(bigint,g.Amount)),0) FROM dbo.RaidRewardGrant g JOIN dbo.Player p ON g.PlayerDbId=p.PlayerDbId WHERE p.AccountDbId=@account AND p.PlayerDbId=@char";
                    long total = Convert.ToInt64(cmd.ExecuteScalar());
                    cmd.CommandText = "SELECT TOP(1) g.Encounter FROM dbo.RaidRewardGrant g JOIN dbo.Player p ON g.PlayerDbId=p.PlayerDbId WHERE p.AccountDbId=@account AND p.PlayerDbId=@char AND (@enc=0 OR g.Encounter=@enc) ORDER BY g.Encounter DESC";
                    object found = cmd.ExecuteScalar();

                    if (found == null)
                    {
                        return null;
                    }

                    var result = new S_RaidRewards { Encounter = (long)found, Status = "History", TotalTokens = total };
                    cmd.Parameters.Clear();
                    Add(cmd, "@enc", result.Encounter);
                    cmd.CommandText = "SELECT Slot,PlayerDbId,Name,Eligible,Amount,Reason,EquipmentTemplate,EquipmentName,EquipmentIcon FROM dbo.RaidRewardGrant WHERE Encounter=@enc ORDER BY Slot";
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            result.Entries.Add(new RaidReward
                            {
                                Slot = reader.GetInt32(0),
                                PlayerDbId = reader.GetInt32(1),
                                Name = reader.GetString(2),
                                Eligible = reader.GetBoolean(3),
                                Amount = reader.GetInt32(4),
                                Reason = reader.GetString(5),
                                EquipmentTemplate = reader.GetInt32(6),
                                EquipmentName = reader.GetString(7),
                                EquipmentIcon = reader.GetString(8)
                            });
                        }
                    }

                    ReadSummary(cmd, result, false);
                    ReadGold(cmd, result, false);
                    return result;
                }
            }
        }

        internal static void SaveSummary(System.Data.Common.DbCommand cmd, RaidRewardRecord record, bool mysql)
        {
            if (string.IsNullOrEmpty(record.SummaryJson))
            {
                return;
            }

            cmd.Parameters.Clear();
            Add(cmd, "@enc", record.Encounter);
            Add(cmd, "@summary", record.SummaryJson);
            cmd.CommandText = mysql
                ? "INSERT INTO raidrewardsummary(Encounter,SummaryJson) VALUES(@enc,@summary)"
                : "INSERT dbo.RaidRewardSummary(Encounter,SummaryJson) VALUES(@enc,@summary)";
            cmd.ExecuteNonQuery();
        }

        internal static void ReadSummary(System.Data.Common.DbCommand cmd, S_RaidRewards packet, bool mysql)
        {
            // Called only after the ownership-scoped SQL receipt query succeeded.
            cmd.Parameters.Clear();
            Add(cmd, "@enc", packet.Encounter);
            cmd.CommandText = mysql
                ? "SELECT SummaryJson FROM raidrewardsummary WHERE Encounter=@enc"
                : "SELECT SummaryJson FROM dbo.RaidRewardSummary WHERE Encounter=@enc";
            var json = cmd.ExecuteScalar() as string;

            if (!string.IsNullOrEmpty(json))
            {
                packet.Summary = Google.Protobuf.JsonParser.Default.Parse<RaidResultSummary>(json);
            }
        }
    }

    // 2026-12-12 reward gold table (Migrations/20261212_RaidRewardGold.sql, MySql/007_raid_reward_gold.sql): created by DatabaseStartup's
    //  initialisation and Tools/scripts/Migrate-VaultMail.ps1 (existing databases). Checked once it exists; until then every 30 s.
    public static class RaidRewardGoldSchema
    {
        static volatile bool ready;
        static DateTime nextCheck = DateTime.MinValue;
        static readonly object gate = new object();

        public static bool Ready
        {
            get
            {
                if (ready)
                {
                    return true;
                }

                lock (gate)
                {
                    if (ready || DateTime.UtcNow < nextCheck)
                    {
                        return ready;
                    }

                    nextCheck = DateTime.UtcNow.AddSeconds(30);

                    try
                    {
                        using (var db = new AppDbContext())
                        {
                            db.Database.OpenConnection();
                            using (var cmd = db.Database.GetDbConnection().CreateCommand())
                            {
                                cmd.CommandText = DatabaseSettings.IsMySql
                                    ? "SELECT Encounter FROM raidrewardgold LIMIT 0"
                                    : "SELECT TOP(0) Encounter FROM dbo.RaidRewardGold";
                                cmd.ExecuteNonQuery();
                            }
                        }

                        ready = true;
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("[DB] RaidRewardGold table missing (" + e.GetType().Name + "): run Tools/scripts/Migrate-VaultMail.ps1");
                    }

                    return ready;
                }
            }
        }
    }

    // Write-ahead receipts survive process restart. SQL commit, including all four recipients, is atomic/idempotent.
    // Clear rewards, off the fight threads. Each receipt is first forced to disk, then committed to SQL, then handed to its
    //  room. Hundreds of parties can clear in the same second, and a fight must never wait for a disk or for SQL.
    public static class RaidRewardOutbox
    {
        private sealed class Pending
        {
            public RaidRewardRecord Record;
            public Action Done;
            public long RetryAt;
            public bool Stored, Saved, Busy;
        }
        private static readonly object Gate = new object();
        private static readonly Dictionary<long, Pending> Queue = new Dictionary<long, Pending>();
        private static bool started;

        public static string DirectoryPath => Environment.GetEnvironmentVariable("PROJECT_DAWN_REWARD_OUTBOX")
            ?? Path.Combine(AppContext.BaseDirectory, "raid-reward-outbox");

        static string FileOf(Pending job) => Path.Combine(DirectoryPath, job.Record.Encounter + ".pending.json");

        public static void Start()
        {
            Directory.CreateDirectory(DirectoryPath);
            lock (Gate)
            {
                foreach (var path in Directory.GetFiles(DirectoryPath, "*.pending.json"))
                {
                    var record = JsonConvert.DeserializeObject<RaidRewardRecord>(File.ReadAllText(path));

                    if (!Queue.ContainsKey(record.Encounter))
                    {
                        Queue[record.Encounter] = new Pending { Record = record, Stored = true };
                    }
                }

                if (started)
                {
                    return;
                }

                started = true;
                // SQL Server commits under serializable locks, where parallel receipts would only block each other.
                int threads = DatabaseSettings.IsMySql ? 4 : 1;

                for (int i = 0; i < threads; i++)
                {
                    new Thread(Loop) { IsBackground = true, Name = "Raid reward " + (i + 1) }.Start();
                }
            }
        }

        // Returns at once. done runs on a reward thread after the SQL commit, and again after 5 seconds if it throws.
        public static void Enqueue(RaidRewardRecord record, Action done)
        {
            lock (Gate)
            {
                Queue[record.Encounter] = new Pending { Record = record, Done = done };
                Monitor.PulseAll(Gate);
            }
        }

        // Finishes everything that is due now (server start, recovery).
        public static void Flush()
        {
            while (true)
            {
                Pending job;
                lock (Gate)
                {
                    job = Take();

                    if (job == null)
                    {
                        if (!Queue.Values.Any(x => x.Busy))
                        {
                            return;
                        }

                        Monitor.Wait(Gate, 100);
                        continue;
                    }
                }

                Step(job);
            }
        }

        private static void Loop()
        {
            while (true)
            {
                Pending job;
                lock (Gate)
                {
                    while ((job = Take()) == null)
                    {
                        Monitor.Wait(Gate, 1000);
                    }
                }

                Step(job);
            }
        }

        // A receipt that is not on disk yet goes first: until then a crash would lose it. Then the rooms waiting for their result.
        private static Pending Take()
        {
            long now = Environment.TickCount64;
            Pending best = null;
            int rank = 3;

            foreach (var job in Queue.Values)
            {
                int r = !job.Stored ? 0 : job.Saved ? 1 : 2;

                if (!job.Busy && now >= job.RetryAt && r < rank)
                {
                    best = job;
                    rank = r;

                    if (r == 0)
                    {
                        break;
                    }
                }
            }

            if (best != null)
            {
                best.Busy = true;
            }

            return best;
        }

        private static void Step(Pending job)
        {
            bool finished = false;

            try
            {
                if (!job.Stored)
                {
                    Store(job);
                    job.Stored = true;
                }
                else if (!job.Saved)
                {
                    Save(job.Record);
                    File.Delete(FileOf(job));
                    job.Saved = true;
                    finished = job.Done == null;
                }
                else
                {
                    job.Done();
                    finished = true;
                }
            }
            catch (Exception e)
            {
                job.RetryAt = Environment.TickCount64 + 5000;
                Console.WriteLine((!job.Stored ? "[RAID_REWARD_JOURNAL_RETRY] " : job.Saved ? "[RAID_REWARD_INVENTORY_RETRY] " : "[RAID_REWARD_RETRY] ")
                    + job.Record.Encounter + " " + e.GetType().Name);
            }

            lock (Gate)
            {
                job.Busy = false;

                if (finished)
                {
                    Queue.Remove(job.Record.Encounter);
                }

                Monitor.PulseAll(Gate);
            }
        }

        private static void Store(Pending job)
        {
            Directory.CreateDirectory(DirectoryPath);
            string path = FileOf(job);
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(job.Record));
            string temp = path + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
            File.Move(temp, path, true);
        }

        private static void Save(RaidRewardRecord record)
        {
            if (RaidRewardStore.HasRetiredEquipment(record))
            {
                if (RaidRewardStore.EncounterCommitted(record.Encounter))
                {
                    Console.WriteLine("[RAID_REWARD_RETIRED] " + record.Encounter + " committed before round 2; outbox entry dropped");
                    return;
                }

                RaidRewardStore.StripRetiredEquipment(record);
                Console.WriteLine("[RAID_REWARD_RETIRED] " + record.Encounter + " retired equipment template stripped");
            }

            RaidRewardStore.Save(record);
        }
    }
}
