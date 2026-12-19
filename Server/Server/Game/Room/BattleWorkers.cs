using System;
using System.Threading;

namespace Server.Game.Room
{
    // Threads that only run fights. The shared pool also carries logins, SQL and socket callbacks, so a crowd entering at
    // once could hold back the fights that already run. Run is called by the room loop only, and the caller works too.
    internal sealed class BattleWorkers
    {
        private sealed class Job
        {
            public Action<int> Body;
            public int Count, Next = -1, Left;
            public Exception Error;
            public readonly ManualResetEventSlim Done = new ManualResetEventSlim();

            public void Work()
            {
                int i;
                while ((i = Interlocked.Increment(ref Next)) < Count)
                {
                    try { Body(i); }
                    catch (Exception e) { Interlocked.CompareExchange(ref Error, e, null); }
                    finally { if (Interlocked.Decrement(ref Left) == 0) Done.Set(); }
                }
            }
        }

        private readonly SemaphoreSlim _wake = new SemaphoreSlim(0);
        private readonly int _helpers;
        private volatile Job _job;

        public BattleWorkers(int threads)
        {
            _helpers = threads - 1;
            for (int i = 0; i < _helpers; i++)
                new Thread(Loop) { IsBackground = true, Name = "Battle " + (i + 1), Priority = ThreadPriority.AboveNormal }.Start();
        }

        private void Loop()
        {
            while (true)
            {
                _wake.Wait();
                _job?.Work(); // a late wake-up finds nothing left and waits again
            }
        }

        // Returns when every item is finished. It does not wait for helpers that never got an item.
        public void Run(int count, Action<int> body)
        {
            if (count < 1) return;
            var job = new Job { Body = body, Count = count, Left = count };
            _job = job;
            int helpers = Math.Min(_helpers, count - 1);
            if (helpers > 0) _wake.Release(helpers);
            job.Work();
            job.Done.Wait();
            _job = null;
            if (job.Error != null) throw new AggregateException(job.Error);
        }
    }
}
