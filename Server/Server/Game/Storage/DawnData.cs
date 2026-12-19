#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using StackExchange.Redis;
using DnfRaidDemo;

namespace Server.Game.Storage
{
    // Never hold a simulation, inventory transaction or board lock across a remote call.
    internal static class DawnData
    {
        internal static readonly string Prefix = Environment.GetEnvironmentVariable("DAWN_DATA_SCOPE") ?? "dawn:local:v1";
        static readonly string Redis = Environment.GetEnvironmentVariable("DAWN_REDIS");
        static readonly Lazy<ConnectionMultiplexer> Connection = new(() => ConnectionMultiplexer.Connect(Redis));
        static long revision, hits, misses;
        public static long Hits => Interlocked.Read(ref hits);
        public static long Misses => Interlocked.Read(ref misses);
        public static void Invalidate() => Interlocked.Increment(ref revision);
        static readonly string Instance = Guid.NewGuid().ToString("N");

        public static async Task<int?> Online()
        {
            if(string.IsNullOrEmpty(Redis))return null;
            try{return (int?)await Connection.Value.GetDatabase().StringGetAsync(Prefix+":online");}
            catch(Exception e) when(e is RedisException || e is TimeoutException){return null;}
        }

        public static byte[] Auction(string query,int page,Func<byte[]> fetch)
        {
            if (string.IsNullOrEmpty(Redis) || page>4) return fetch();
            string key = Prefix+":auction:"+Instance+":"+Interlocked.Read(ref revision)+":"+page+":"+
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(query)));
            IDatabase db = null;
            try
            {
                db = Connection.Value.GetDatabase();
                if (Connection.Value.IsConnected)
                {
                    byte[] cached = db.StringGet(key);
                    if (cached != null) { Interlocked.Increment(ref hits); return cached; }
                }
            }
            catch (Exception e) when(e is RedisException || e is TimeoutException) { db=null; }
            Interlocked.Increment(ref misses);
            var bytes = fetch();
            try
            {
                if(db!=null && Connection.Value.IsConnected)
                    db.StringSet(key,bytes,TimeSpan.FromSeconds(2),flags:CommandFlags.FireAndForget);
            }
            catch (Exception e) when(e is RedisException || e is TimeoutException) { }
            return bytes;
        }

        static byte[] hot;
        static long refreshAt;
        public static bool NeedsProjection(byte[] json) => !string.IsNullOrEmpty(Redis) &&
            (!ReferenceEquals(Volatile.Read(ref hot),json) || Environment.TickCount64>=Interlocked.Read(ref refreshAt));

        // Immutable key per board revision. A stale projection can never refer to a removed replay.
        static void MarkHot(byte[] json)
        {
            Interlocked.Exchange(ref refreshAt,Environment.TickCount64+60000);
            Volatile.Write(ref hot,json);
        }
        public static async Task<byte[]> Ranking(byte[] local,ForestBoard.Entry[] entries)
        {
            if(string.IsNullOrEmpty(Redis) || entries.Length==0) return local;
            try
            {
                var db=Connection.Value.GetDatabase();
                if(!Connection.Value.IsConnected) return local;
                string key=Prefix+":board:"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(local));
                byte[] json=await db.StringGetAsync(key);
                if(json!=null)
                {
                    if(local.AsSpan().SequenceEqual(json)) MarkHot(local);
                    return local;
                }
                var batch=db.CreateTransaction();
                foreach(var group in entries.GroupBy(e=>e.Squad?0:e.Names.Length))
                {
                    var rank=key+":"+group.Key;
                    _=batch.SortedSetAddAsync(rank,group.Select(e=>new SortedSetEntry(e.Utc.Ticks.ToString("D19")+":"+e.Id,e.Ticks)).ToArray());
                    _=batch.KeyExpireAsync(rank,TimeSpan.FromMinutes(5));
                }
                _=batch.StringSetAsync(key,local,TimeSpan.FromMinutes(5));
                if(await batch.ExecuteAsync()) MarkHot(local);
            }
            catch(Exception e) when(e is RedisException || e is TimeoutException) { }
            return local;
        }
    }

    internal sealed class BattleSegment
    {
        public int Phase {get;set;}
        public int Action {get;set;}
        public int Samples {get;set;}
        public int HpDrops {get;set;}
        public int Deaths {get;set;}
        public double HpLost {get;set;}
    }

    internal sealed class BattleRun
    {
        public string Id {get;set;}=Guid.NewGuid().ToString("N");
        public DateTime EndUtc {get;set;}
        public string Outcome {get;set;}
        public string Reason {get;set;}
        public string[] Jobs {get;set;}
        public bool Squad {get;set;}
        public int Ticks {get;set;}
        public BattleSegment[] Segments {get;set;}
        public int SnapshotBytes {get;set;}
        public int SnapshotCount {get;set;}
    }

    internal sealed class BattleProbe
    {
        readonly BattleRun run = new BattleRun();
        readonly Dictionary<(int,int),BattleSegment> segments = new();
        readonly Dictionary<int,float> previous=new();
        bool done;
        int last=-1;
        internal BattleProbe(bool squad) { run.Squad=squad; }
        internal void Observe(RaidSimulation s,int bytes)
        {
            if(done || s.TickIndex<=last) return;
            last=s.TickIndex;
            run.Jobs ??= s.Players.Select(p=>p.Job.ToString()).ToArray();
            run.Ticks=last;
            run.SnapshotCount++;
            run.SnapshotBytes+=bytes;
            var key=(s.ErgonPhaseNow,s.ErgonAction);
            if(!segments.TryGetValue(key,out var seg))
                segments[key]=seg=new BattleSegment{Phase=key.Item1,Action=key.Item2};
            seg.Samples++;
            foreach(var p in s.Players)
            {
                float hp=Math.Max(0,p.Hp);
                if(previous.TryGetValue(p.Id,out float before) && before>hp)
                {
                    seg.HpDrops++;
                    seg.HpLost+=before-hp;
                    if(hp==0) seg.Deaths++;
                }
                previous[p.Id]=hp;
            }
        }
        internal void End(string reason)
        {
            if(done || last<0)return;
            done=true;
            run.EndUtc=DateTime.UtcNow;
            run.Outcome=reason=="Clear"?"clear":reason=="Defeat"?"defeat":"interrupted";
            run.Reason=reason;
            run.Segments=segments.Values.ToArray();
            CombatLog.Submit(run);
        }
    }

}
#endif
