#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Server.Game.Storage
{
    // The durable acceptance boundary is the SQLite commit, not the wake-up signal.
    // SQLite never holds a transaction across a MongoDB call.
    internal static class CombatLog
    {
        static readonly string Uri=Environment.GetEnvironmentVariable("DAWN_MONGO");
        public static bool Enabled => !string.IsNullOrEmpty(Uri);
        static readonly Lazy<IMongoCollection<BattleRun>> Source=new(()=>{
            var client=new MongoClient(Uri);
            return client.GetDatabase(new MongoUrl(Uri).DatabaseName ?? "dawn_local").GetCollection<BattleRun>("forest_runs");
        });
        static readonly object Gate=new();
        static readonly SemaphoreSlim Wake=new(0,1);
        static SqliteConnection local;
        static Task worker;
        static long accepted,saved,dropped,errors,pending;
        public static long Saved=>Interlocked.Read(ref saved);
        public static long Dropped=>Interlocked.Read(ref dropped);
        public static long Errors=>Interlocked.Read(ref errors);
        public static long Pending=>Interlocked.Read(ref pending);

        internal static void Start()
        {
            if(!Enabled)return;
            lock(Gate)
            {
                if(worker!=null)return;
                var url=new MongoUrl(Uri);
                var target=string.Join(",",url.Servers.Select(s=>s.ToString()).OrderBy(x=>x))+"/"+(url.DatabaseName??"dawn_local");
                var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(target)));
                string root=Environment.GetEnvironmentVariable("DAWN_COMBAT_OUTBOX") ??
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProjectDawn","CombatOutbox");
                Directory.CreateDirectory(root);
                var db=new SqliteConnection(new SqliteConnectionStringBuilder{
                    DataSource=Path.Combine(root,key+".sqlite"),Pooling=false,DefaultTimeout=2
                }.ToString());
                try
                {
                    db.Open();
                    using var cmd=db.CreateCommand();
                    cmd.CommandText="PRAGMA journal_mode=WAL;";
                    if(!string.Equals((string)cmd.ExecuteScalar(),"wal",StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Combat outbox requires WAL");
                    cmd.CommandText=@"PRAGMA synchronous=FULL;
                        CREATE TABLE IF NOT EXISTS pending(id TEXT PRIMARY KEY, payload BLOB NOT NULL);
                        SELECT count(*) FROM pending;";
                    pending=(long)cmd.ExecuteScalar();
                    local=db;
                    worker=Task.Run(Write);
                }
                catch { db.Dispose(); throw; }
            }
        }

        internal static bool Submit(BattleRun run)
        {
            if(!Enabled)return false;
            try
            {
                Start();
                var bytes=run.ToBson();
                lock(Gate)
                {
                    using var cmd=local.CreateCommand();
                    cmd.CommandText="INSERT INTO pending(id,payload) VALUES($id,$bytes) ON CONFLICT(id) DO NOTHING";
                    cmd.Parameters.AddWithValue("$id",run.Id);
                    cmd.Parameters.AddWithValue("$bytes",bytes);
                    if(cmd.ExecuteNonQuery()==1)
                    {
                        Interlocked.Increment(ref accepted);
                        Interlocked.Increment(ref pending);
                    }
                    else
                    {
                        cmd.CommandText="SELECT payload FROM pending WHERE id=$id";
                        if(!bytes.AsSpan().SequenceEqual((byte[])cmd.ExecuteScalar()))
                            throw new InvalidDataException("Conflicting battle ID");
                    }
                    if(Wake.CurrentCount==0)Wake.Release();
                }
                return true;
            }
            catch(Exception e)
            {
                Interlocked.Increment(ref dropped);
                Console.Error.WriteLine("[COMBAT_OUTBOX_LOCAL_FAILURE] "+e.GetType().Name);
                return false;
            }
        }

        static List<BattleRun> ReadBatch()
        {
            var rows=new List<BattleRun>(64);
            lock(Gate)
            {
                using var cmd=local.CreateCommand();
                cmd.CommandText="SELECT payload FROM pending ORDER BY rowid LIMIT 64";
                using var reader=cmd.ExecuteReader();
                while(reader.Read())rows.Add(BsonSerializer.Deserialize<BattleRun>((byte[])reader[0]));
            }
            return rows;
        }

        static void Confirm(List<BattleRun> batch)
        {
            lock(Gate)
            {
                using var tx=local.BeginTransaction();
                using var cmd=local.CreateCommand();
                cmd.Transaction=tx;
                cmd.CommandText="DELETE FROM pending WHERE id=$id";
                var id=cmd.Parameters.Add("$id",SqliteType.Text);
                int count=0;
                foreach(var run in batch){id.Value=run.Id;count+=cmd.ExecuteNonQuery();}
                tx.Commit();
                Interlocked.Add(ref saved,count);
                Interlocked.Add(ref pending,-count);
            }
        }

        static async Task Write()
        {
            bool indexed=false;
            int delay=250;
            while(true)
            {
                try
                {
                    if(Pending==0){await Wake.WaitAsync();continue;}
                    var rows=ReadBatch();
                    if(rows.Count==0){await Task.Delay(250);continue;}
                    var db=Source.Value.WithWriteConcern(WriteConcern.WMajority.With(journal:true));
                    if(!indexed)
                    {
                        await db.Indexes.CreateOneAsync(new CreateIndexModel<BattleRun>(
                            Builders<BattleRun>.IndexKeys.Ascending(x=>x.EndUtc),new CreateIndexOptions{ExpireAfter=TimeSpan.FromDays(30)}));
                        indexed=true;
                    }
                    // Match the original immutable content too. A conflicting ID must never overwrite a record.
                    var writes=rows.Select(row=>new UpdateOneModel<BattleRun>(
                        new BsonDocumentFilterDefinition<BattleRun>(row.ToBsonDocument()),
                        new BsonDocumentUpdateDefinition<BattleRun>(new BsonDocument("$setOnInsert",row.ToBsonDocument())))
                        {IsUpsert=true}).ToList();
                    var receipt=await db.BulkWriteAsync(writes,new BulkWriteOptions{IsOrdered=false});
                    if(!receipt.IsAcknowledged || receipt.MatchedCount+receipt.Upserts.Count!=rows.Count)
                        throw new IOException("Incomplete battle acknowledgement");
#if DAWN_OUTBOX_QA
                    OutboxFixture.AfterWrite();
#endif
                    Confirm(rows);
                    delay=250;
                }
                catch(Exception ex)
                {
                    Interlocked.Increment(ref errors);
                    Console.Error.WriteLine($"[COMBAT_OUTBOX_RETRY] {ex.GetType().Name} pending={Pending} waitMs={delay}");
                    await Task.Delay(delay);
                    delay=Math.Min(delay*2,10000);
                }
            }
        }
        internal static async Task<byte[]> Report()
        {
            var rows=await Source.Value.Find(Builders<BattleRun>.Filter.Empty).SortByDescending(x=>x.EndUtc).Limit(100).ToListAsync();
            return JsonSerializer.SerializeToUtf8Bytes(new {
                online=await DawnData.Online(),runs=rows.Count, clears=rows.Count(x=>x.Outcome=="clear"),saved=Saved,dropped=Dropped,errors=Errors,
                pending=Pending,accepted=Interlocked.Read(ref accepted),cacheHits=DawnData.Hits,cacheMisses=DawnData.Misses,
                actions=rows.SelectMany(x=>x.Segments).GroupBy(x=>(x.Phase,x.Action)).Select(g=>new{
                    phase=g.Key.Phase,action=g.Key.Action,samples=g.Sum(x=>x.Samples),losses=g.Sum(x=>x.HpDrops),
                    deaths=g.Sum(x=>x.Deaths),hp=Math.Round(g.Sum(x=>x.HpLost),1)
                }).OrderByDescending(x=>x.losses).ThenByDescending(x=>x.samples).Take(25),
                recent=rows.Take(20).Select(r=>new{r.EndUtc,r.Outcome,r.Jobs,r.Squad,r.Ticks,r.SnapshotCount,r.SnapshotBytes})
            });
        }
    }
}
#endif

