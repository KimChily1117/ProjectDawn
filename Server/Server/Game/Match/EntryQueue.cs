using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Server.Game.Match
{
    // Dungeon entry requests, one after another on their own thread. They all take the match lock, so a crowd asking at
    // once filled the shared thread pool, and the inputs of the fights that already run waited behind it for half a second.
    internal static class EntryQueue
    {
        private static readonly BlockingCollection<(ClientSession Session, Action Work)> Waiting =
            new BlockingCollection<(ClientSession, Action)>();

        static EntryQueue()
        {
            new Thread(Loop) { IsBackground = true, Name = "Dungeon entry" }.Start();
        }

        // Requests of one session keep their order: request, cancel, scene ready.
        public static void Push(ClientSession session, Action work)
        {
            if (session != null) Waiting.Add((session, work));
        }

        private static void Loop()
        {
            foreach (var (session, work) in Waiting.GetConsumingEnumerable())
            {
                if (session.ConnectionClosed) continue;
                try
                {
                    work();
                    // The connection may have closed in between: its own cleanup did not see this request.
                    if (session.ConnectionClosed) MatchManager.Instance.OnDisconnected(session);
                }
                catch (Exception e)
                {
                    Console.WriteLine("[ENTRY] " + e.GetType().Name);
                    session.Disconnect();
                }
            }
        }
    }
}
