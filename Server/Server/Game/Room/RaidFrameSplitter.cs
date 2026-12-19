using System.Collections.Generic;
using System.Linq;
using Google.Protobuf;
using Google.Protobuf.Protocol;

namespace Server.Game.Room
{
    // 2026-11-20 (user: "바칼 들어가자마자 잡몹방에서 1인입장하면 팅김" -> [RAID_ENDED] reason=FrameCapacityExceeded; report
    //  Research/FRAME-CAPACITY-FIX-20261120.md). One finalized S_RaidFrame = fighters + content snapshot + the committed events drained
    //  since the previous frame. When the whole does not fit the transport's frame limit, the events are sent ahead in events-only
    //  frames of the same FinalizedTick (Encounter / FinalizedTick / ServerTimeUs / Events only), in Sequence order, and the last frame
    //  carries the remaining events + fighters + content. RaidNetworkClient applies an events-only frame's events and keeps its Latest
    //  frame, so the snapshot is applied once, after every event of its tick -- the same order as one frame. Lossless; the event
    //  sequence, early finalization and authority are unchanged.
    public static class RaidFrameSplitter
    {
        const int Margin = 64;

        static int FieldSize(RaidEvent e)
        {
            int n = e.CalculateSize();
            return 1 + CodedOutputStream.ComputeLengthSize(n) + n;
        }

        // null = the frame's state alone (fighters + content) exceeds the limit; composition describes the frame either way
        public static List<S_RaidFrame> Split(S_RaidFrame state, IReadOnlyList<RaidEvent> events, int limit, out string composition)
        {
            var bare = state.Clone();
            bare.Events.Clear();
            int baseSize = bare.CalculateSize(), eventBytes = 0;
            var sizes = new int[events.Count];

            for (int i = 0; i < events.Count; i++)
            {
                sizes[i] = FieldSize(events[i]);
                eventBytes += sizes[i];
            }

            composition = $"tick={state.FinalizedTick} total={baseSize + eventBytes} limit={limit} content={state.Content.Length} preview={state.Preview.Length} fighters={state.Fighters.Count} events={events.Count} eventBytes={eventBytes} kinds[" +
                string.Join(
                    " ",
                    events.GroupBy(e => e.Kind)
                        .Select(g => (g.Key, n: g.Count(), b: g.Sum(e => FieldSize(e))))
                        .OrderByDescending(g => g.b)
                        .Take(6)
                        .Select(g => $"{g.Key}={g.n}/{g.b}B")) + "]";

            if (baseSize > limit - Margin)
            {
                return null;
            }

            var result = new List<S_RaidFrame>();

            if (baseSize + eventBytes <= limit - Margin)
            {
                var whole = bare.Clone();
                whole.Events.AddRange(events);
                result.Add(whole);
                return result;
            }

            // the last frame keeps as many trailing events as fit beside the state
            int tail = events.Count, room = limit - Margin - baseSize;

            while (tail > 0 && sizes[tail - 1] <= room)
            {
                room -= sizes[tail - 1];
                tail--;
            }

            S_RaidFrame chunk = null;
            int chunkSize = 0;

            for (int i = 0; i < tail; i++)
            {
                if (chunk == null || chunkSize + sizes[i] > limit - Margin)
                {
                    chunk = new S_RaidFrame
                    {
                        Encounter = state.Encounter,
                        FinalizedTick = state.FinalizedTick,
                        ServerTimeUs = state.ServerTimeUs
                    };
                    chunkSize = chunk.CalculateSize();
                    result.Add(chunk);
                }

                chunk.Events.Add(events[i]);
                chunkSize += sizes[i];
            }

            var last = bare.Clone();

            for (int i = tail; i < events.Count; i++)
            {
                last.Events.Add(events[i]);
            }

            result.Add(last);
            return result;
        }

        // client rule (RaidNetworkClient): a frame with events but no fighters, content, preview or alliance is an events-only part
        public static bool EventsOnly(S_RaidFrame f) => f.Events.Count > 0
            && f.Fighters.Count == 0
            && f.Content.Length == 0
            && f.Preview.Length == 0
            && f.Alliance == null;
    }
}
