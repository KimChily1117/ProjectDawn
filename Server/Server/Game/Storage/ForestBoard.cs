using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ProjectDawn.Combat;
using DnfRaidDemo;

namespace Server.Game.Storage
{
    // One ranked run. While it is fought only its action log grows in memory. The clear time goes on the board at once. The
    // replay file is made afterwards, by running the log again, and only for a run that is in the top 10.
    internal sealed class ForestRecording
    {
        const int GroupTicks = 120;
        // One rebuild at a time: the running fights need the cores.
        static readonly SemaphoreSlim rebuild = new SemaphoreSlim(1);
        static int loading;

        readonly ForestBoard.Entry entry;
        readonly EncounterEngine engine;
        ActionLog log;
        byte[] ending;
        long endTick;
        int last = -1;
        bool sealedRun, victory;
        public bool HasReplay => log != null;
        public Task Completion { get; private set; } = Task.CompletedTask;

        ForestRecording(string[] names, bool squad, EncounterEngine fight)
        {
            entry = new ForestBoard.Entry { Names = names, Squad = squad, Version = RaidSnapshotCodec.Version, Replay = false };
            engine = fight;
            log = fight.StartLog();
            if (Interlocked.Exchange(ref loading, 1) == 0)
                Task.Run(() => // the cutoff is read on the room thread: never load the index there
                {
                    try { ForestBoard.Load(); }
                    catch (Exception e) { Console.WriteLine("[FOREST_RECORD] " + e.GetType().Name); }
                });
        }

        // Call before the first pump of the fight.
        public static ForestRecording Start(string[] names, bool squad, EncounterEngine fight)
        {
            if (names.Length < 1 || names.Length > 4) return null;
            return new ForestRecording(names, squad, fight);
        }

        // After every finalized step, with the state the players received.
        public void Observe(RaidSimulation s, long tick)
        {
            if (sealedRun || victory) return;
            if (!s.IsErgon || s.PracticeInvulnerable || s.TickIndex < last) { Abort(); return; }
            last = s.TickIndex;
            victory = s.Mode == EncounterMode.Victory;
            if (victory)
            {
                entry.Ticks = last;
                engine.DetachLog();
                if (log == null) return;
                endTick = tick;
                ending = RaidSnapshotCodec.Encode(s);
            }
            else if (log != null && last >= ForestBoard.Cutoff(entry)) DropLog(); // can no longer enter the board
        }

        void DropLog()
        {
            engine.DetachLog();
            log = null;
            ending = null;
        }

        public void Commit(DateTime utc)
        {
            if (sealedRun) return;
            if (!victory || last <= 0) { Abort(); return; }
            entry.Utc = utc;
            sealedRun = true;
            Completion = Task.Run(Finish);
        }

        public void Abort()
        {
            if (sealedRun) return;
            sealedRun = true;
            DropLog();
        }

        async Task Finish()
        {
            string file = null;
            try
            {
                ForestBoard.Publish(entry, null);
                if (log == null || !ForestBoard.Holds(entry)) return;
                await rebuild.WaitAsync();
                try
                {
                    if (!ForestBoard.Holds(entry)) return; // pushed out while it waited
                    file = await Task.Factory.StartNew(Rebuild, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                }
                finally { rebuild.Release(); }
                if (file != null) ForestBoard.Attach(entry, file);
            }
            catch (Exception e) { Console.WriteLine("[FOREST_RECORD] " + e.GetType().Name); }
            finally
            {
                log = null;
                ending = null;
                if (file != null) ForestBoard.Remove(file);
            }
        }

        // Fights the run again and writes what the players would have received. Null when the result is not the same fight.
        string Rebuild()
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string path = null;
            bool same = false;
            try
            {
                if (log.Broken != null) { Console.WriteLine("[FOREST_RECORD] no replay: " + log.Broken); return null; }
                Directory.CreateDirectory(ForestBoard.Root);
                path = Path.Combine(ForestBoard.Root, Guid.NewGuid().ToString("N") + ".tmp");
                using (var w = new BinaryWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536)))
                {
                    w.Write(0x32524450); // PDR2
                    w.Write(RaidSnapshotCodec.Version);
                    var delta = new RaidDelta();
                    var group = new List<Frame>(GroupTicks / 2 + 2);
                    log.Run(endTick, state =>
                    {
                        var sim = state.Content.Simulation;
                        bool end = state.Tick == endTick;
                        if (!end && state.Tick % 2 != 0) return true; // 30 frames a second, as on the wire
                        var bytes = delta.Encode(sim, state.Tick, false, out _, true);
                        if (bytes.Length > 60000) throw new InvalidDataException("frame");
                        if (group.Count > 0 && !RaidDelta.IsDelta(bytes))
                        {
                            WriteGroup(w, group);
                            group.Clear();
                            if (w.BaseStream.Position > ForestBoard.Limit - (8 << 20)) throw new InvalidDataException("file limit");
                        }
                        group.Add(new Frame { Tick = state.Tick, Clock = sim.TickIndex, Bytes = bytes });
                        if (end) same = RaidSnapshotCodec.Encode(sim).AsSpan().SequenceEqual(ending);
                        return true;
                    });
                    if (group.Count > 0) WriteGroup(w, group);
                    w.Write(-1);
                    w.Write(entry.Ticks);
                }
                Console.WriteLine($"[FOREST_REBUILD] same={same} ticks={entry.Ticks} log={log.Size} file={new FileInfo(path).Length} ms={watch.ElapsedMilliseconds}");
                return same ? path : null;
            }
            catch (Exception e)
            {
                // The time is ranked already.
                same = false;
                Console.WriteLine("[FOREST_RECORD] no replay: " + e.GetType().Name);
                return null;
            }
            finally { if (!same && path != null) ForestBoard.Remove(path); }
        }

        struct Frame
        {
            public long Tick; // engine tick: the base of the next delta
            public int Clock; // simulation tick shown by the player
            public byte[] Bytes;
        }

        // Frame count, packed and raw size, the clock of every frame (seek index), then one Deflate block.
        // Each group starts with a full snapshot, so the player can open any group without the earlier ones.
        static void WriteGroup(BinaryWriter w, List<Frame> frames)
        {
            using var packed = new MemoryStream(65536);
            int raw = 0;
            using (var zip = new DeflateStream(packed, CompressionLevel.Fastest, true))
            using (var body = new BinaryWriter(zip))
                foreach (var f in frames)
                {
                    body.Write(f.Tick);
                    body.Write(f.Bytes.Length);
                    body.Write(f.Bytes);
                    raw += 12 + f.Bytes.Length;
                }
            w.Write(frames.Count);
            w.Write((int)packed.Length);
            w.Write(raw);
            foreach (var f in frames) w.Write(f.Clock);
            w.Write(packed.GetBuffer(), 0, (int)packed.Length);
        }
    }

    internal static class ForestBoard
    {
        public const int Limit = 96 << 20;
        public static readonly string Root = Environment.GetEnvironmentVariable("DAWN_ERGON_RECORDS") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectDawn","ForestRecords");
        internal sealed class Entry
        {
            public Entry() {}
            public string Id { get; set; }
            public int Version { get; set; }
            public int Ticks { get; set; }
            public string[] Names { get; set; }
            public bool Squad { get; set; }
            public DateTime Utc { get; set; }
            public bool Replay { get; set; } = true; // rows written before PDR2 always had one
            internal int Category => Squad ? 0 : Names.Length;
        }
        static readonly object Gate = new object();
        static readonly SemaphoreSlim downloads = new SemaphoreSlim(3);
        static volatile Entry[] board;
        static volatile byte[] publicList;
        static string Replay(string id) => Path.Combine(Root, id + ".pdr");
        static string Index => Path.Combine(Root,"board.json");
        static bool Valid(string id) => id != null && id.Length == 64 && id.All(c => c >= '0' && c <= '9' || c >= 'A' && c <= 'F');
        internal static void Remove(string path)
        {
            try { File.Delete(path); }
            catch (Exception e) { Console.WriteLine("[FOREST_CLEANUP] " + e.GetType().Name); }
        }
        static Entry[] Entries()
        {
            if (board != null) return board;
            lock (Gate)
            {
                if (board != null) return board;
                Directory.CreateDirectory(Root);
                var rows = File.Exists(Index) ? JsonSerializer.Deserialize<Entry[]>(File.ReadAllBytes(Index)) : Array.Empty<Entry>();
                foreach (var path in Directory.EnumerateFiles(Root,"*.tmp"))
                    if (File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddDays(-1)) Remove(path);
                rows = rows.Where(e => Valid(e.Id)).ToArray();
                foreach (var e in rows) e.Replay &= File.Exists(Replay(e.Id)); // a lost file does not erase the time
                Show(rows);
                return rows;
            }
        }

        public static void Load() => Entries();

        // Ticks of the tenth clear per category. A run that reached it can no longer enter the board.
        static volatile int[] cutoffs;
        internal static int Cutoff(Entry e) => cutoffs?[e.Category] ?? int.MaxValue;

        static void Show(Entry[] rows)
        {
            var limits = new int[5];
            for (int i = 0; i < limits.Length; i++)
            {
                var times = rows.Where(x => x.Version == RaidSnapshotCodec.Version && x.Category == i).Select(x => x.Ticks).OrderBy(x => x).ToArray();
                limits[i] = times.Length < 10 ? int.MaxValue : times[9];
            }
            cutoffs = limits;
            publicList = null;
            board = rows;
        }

        public static bool Holds(Entry e) => board != null && Array.IndexOf(board, e) >= 0;

        // The finished replay of a run that is still on the board. The id becomes the hash of the file.
        public static void Attach(Entry e, string path)
        {
            string id;
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path)) id = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            lock (Gate)
            {
                int at = Array.IndexOf(Entries(), e);
                if (at < 0) return;
                var next = (Entry[])board.Clone();
                next[at] = new Entry { Id = id, Version = e.Version, Ticks = e.Ticks, Names = e.Names, Squad = e.Squad, Utc = e.Utc, Replay = true };
                File.Move(path, Replay(id), true);
                try { Save(next); }
                catch { Remove(Replay(id)); throw; }
            }
        }

        static void Save(Entry[] next)
        {
            File.WriteAllBytes(Index+".tmp",JsonSerializer.SerializeToUtf8Bytes(next));
            File.Move(Index+".tmp",Index,true);
            Show(next);
        }

        // path is null when there is only the time.
        public static void Publish(Entry e, string path)
        {
            if (e.Ticks >= Cutoff(e)) return;
            e.Replay = path != null;
            using (var sha = SHA256.Create())
            using (var stream = path != null ? File.OpenRead(path) : (Stream)new MemoryStream(Guid.NewGuid().ToByteArray()))
                e.Id = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            lock (Gate)
            {
                var old = Entries();
                if (old.Any(x => x.Id == e.Id)) return;
                var next = old.Where(x => x.Version == RaidSnapshotCodec.Version).Append(e)
                    .OrderBy(x => x.Ticks).ThenBy(x => x.Utc)
                    .GroupBy(x => x.Category).SelectMany(g => g.Take(10))
                    .OrderBy(x => x.Ticks).ThenBy(x => x.Utc).ToArray();
                if (!next.Contains(e)) return;
                if (path != null) File.Move(path, Replay(e.Id), true);
                try { Save(next); }
                catch { if (path != null) Remove(Replay(e.Id)); throw; }
                foreach (var item in old.Except(next)) if (item.Replay) Remove(Replay(item.Id));
                Console.WriteLine($"[FOREST_CLEAR] ticks={e.Ticks} party={e.Names.Length} replay={e.Replay}");
            }
        }

        public static async Task Serve(HttpListenerContext ctx)
        {
            using var response = ctx.Response;
            response.Headers["Cache-Control"]="no-store";
            bool permit=false;
            try
            {
                var req = ctx.Request;
                if (req.HttpMethod != "GET") { response.StatusCode=405; return; }
                var path = req.Url.AbsolutePath;
                var rows = Entries().Where(e => e.Version == RaidSnapshotCodec.Version);
                if (path == "/api/ergon/")
                {
                    var json=publicList;
                    if (json==null)
                    {
                        lock (Gate)
                        {
                            json=publicList ?? (publicList=JsonSerializer.SerializeToUtf8Bytes(new {
                                records=Entries().Where(e=>e.Version==RaidSnapshotCodec.Version).Select(e=>new {
                                    id=e.Id, ticks=e.Ticks, players=e.Names, squad=e.Squad, clearedAt=e.Utc, replay=e.Replay
                                })
                            }));
                        }
                    }
#if NET10_0_OR_GREATER
                    if(DawnData.NeedsProjection(json))
                    {
                        Entry[] snapshot;
                        lock(Gate) snapshot=ReferenceEquals(publicList,json)?board:null;
                        if(snapshot!=null) json=await DawnData.Ranking(json,snapshot.Where(x=>x.Version==RaidSnapshotCodec.Version).ToArray());
                    }
#endif
                    response.ContentType="application/json; charset=utf-8";
                    response.ContentLength64=json.Length;
                    await response.OutputStream.WriteAsync(json,0,json.Length);
                    return;
                }
                var id=path.Substring("/api/ergon/".Length);
                if (!Valid(id) || !rows.Any(e => e.Id==id && e.Replay)) { response.StatusCode=404; return; }
                if (!(permit=downloads.Wait(0))) { response.StatusCode=429; return; }
                using var file=new FileStream(Replay(id),FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,65536,true);
                if (file.Length>Limit) {response.StatusCode=413;return;}
                response.ContentType="application/octet-stream";
                response.ContentLength64=file.Length;
                using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(2));
                await file.CopyToAsync(response.OutputStream,65536,deadline.Token);
            }
            catch (Exception e)
            {
                Console.WriteLine("[FOREST_API] "+e.GetType().Name);
                try { response.StatusCode=503; } catch { response.Abort(); }
            }
            finally { if(permit) downloads.Release(); }
        }
    }
}
