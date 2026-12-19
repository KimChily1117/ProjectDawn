using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace Server.Game.Storage
{
    // 깨어난 숲 (극): the phase a character reached and has not cleared yet, so a run that went back to town continues there.
    // Original: legionsystem.cos ForestOfAwakeningHard -- every phase is its own dungeon, [dungeon retry count] -1.
    // Squad (server bots, no rewards) and real parties are kept apart: bots must not open a later phase for a rewarded run.
    // Save only queues (room thread): the file has its own lock, and everything queued while a write runs goes out as one next write.
    internal static class ForestProgress
    {
        public readonly struct Member
        {
            public readonly string Key;
            public Member(int characterDbId, string name, bool squad) => Key = characterDbId + (squad ? ":s:" : ":p:") + name;
        }

        static readonly object QueueGate = new object(); // never held during file work
        static readonly object FileGate = new object();
        static readonly Dictionary<string, int> Queued = new Dictionary<string, int>(); // newest value of each key not in the file yet
        static bool _writing;
        static string FilePath => Path.Combine(ForestBoard.Root, "progress.json");

        static Dictionary<string, int> Read()
        {
            try
            {
                return File.Exists(FilePath)
                    ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllBytes(FilePath)) ?? new Dictionary<string, int>()
                    : new Dictionary<string, int>();
            }
            catch (JsonException)
            {
                Console.WriteLine("[FOREST_PROGRESS] unreadable file kept as progress.json.bad");
                File.Move(FilePath, FilePath + ".bad", true);
                return new Dictionary<string, int>();
            }
        }

        // 2 or 3 = a saved phase, 1 = nothing saved
        public static int Reached(Member member)
        {
            try
            {
                int phase;
                lock (QueueGate)
                {
                    if (Queued.TryGetValue(member.Key, out phase)) return phase == 2 || phase == 3 ? phase : 1;
                }

                // a key leaves the queue only after its write, so the file has it now
                lock (FileGate)
                {
                    return Read().TryGetValue(member.Key, out phase) && (phase == 2 || phase == 3) ? phase : 1;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("[FOREST_PROGRESS] read " + e.GetType().Name);
                return 1;
            }
        }

        // phase 1 = forget
        public static void Save(IReadOnlyCollection<Member> members, int phase)
        {
            if (members.Count == 0) return;
            lock (QueueGate)
            {
                foreach (var m in members) Queued[m.Key] = phase;
                if (_writing) return;
                _writing = true;
            }

            Task.Run(Drain);
        }

        static void Drain()
        {
            while (true)
            {
                Dictionary<string, int> batch;
                lock (QueueGate)
                {
                    if (Queued.Count == 0)
                    {
                        _writing = false;
                        return;
                    }

                    batch = new Dictionary<string, int>(Queued);
                }

                Write(batch);
                lock (QueueGate)
                {
                    // a newer value queued during the write stays for the next round
                    foreach (var row in batch)
                    {
                        if (Queued[row.Key] == row.Value) Queued.Remove(row.Key);
                    }
                }
            }
        }

        static void Write(Dictionary<string, int> batch)
        {
            try
            {
                lock (FileGate)
                {
                    var rows = Read();
                    bool changed = false;
                    foreach (var m in batch)
                    {
                        if (m.Value <= 1) changed |= rows.Remove(m.Key);
                        else if (!rows.TryGetValue(m.Key, out int old) || old != m.Value)
                        {
                            rows[m.Key] = m.Value;
                            changed = true;
                        }
                    }

                    if (!changed) return;
                    Directory.CreateDirectory(ForestBoard.Root);
                    string temp = FilePath + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".new"; // ForestBoard sweeps *.tmp
                    File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(rows));
                    File.Move(temp, FilePath, true);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("[FOREST_PROGRESS] write " + e.GetType().Name);
            }
        }
    }
}
