using System;
using System.Threading.Tasks;
using Google.Protobuf.Protocol;
using Server.Game.LiveLookup;
namespace Server
{
    public partial class ClientSession
    {
        // 2026-12-01 live-server character lookup: signed-in characters only; the Neople call runs off the packet thread and the
        //  answer is sent from the task (Session.Send is locked). Per-session cooldown + cache + backoff live in NeopleLiveLookup.
        int liveLookupPending;

        public void HandleLiveCharacterLookup(C_LiveCharacterLookup packet)
        {
            if (packet == null)
            {
                return;
            }

            if (AccountDbId <= 0 || MyPlayer == null)
            {
                Send(new S_LiveCharacterLookup { RequestId = packet.RequestId, Action = packet.Action, Result = "BadRequest" });
                return;
            }

            if (System.Threading.Interlocked.Exchange(ref liveLookupPending, 1) != 0)
            {
                Send(new S_LiveCharacterLookup { RequestId = packet.RequestId, Action = packet.Action, Result = "Busy" });
                return;
            }

            string caller = "session:" + SessionId;
            Task.Run(async () =>
            {
                S_LiveCharacterLookup answer;

                try
                {
                    answer = await NeopleLiveLookup.Shared.LookupAsync(
                        packet,
                        packet.Action == NeopleLiveLookup.ActionServers ? null : caller)
                        .ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    Console.WriteLine("[LIVE_LOOKUP] " + e.GetType().Name);
                    answer = new S_LiveCharacterLookup
                    {
                        RequestId = packet.RequestId,
                        Action = packet.Action,
                        Result = "Failed"
                    };
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref liveLookupPending, 0);
                }

                Send(answer);
            });
        }
    }
}
