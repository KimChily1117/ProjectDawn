using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    // PDR1: complete snapshots. PDR2: groups of the frames the server sent (one full snapshot, then deltas), one Deflate block each.
    // Only the clock and place of each frame stay in memory, plus the one open group.
    internal sealed class ForestReplayIndex
    {
        const int MaxGroupBytes = 16 << 20, MaxGroupFrames = 4096;
        readonly BinaryReader reader;
        readonly int version;
        readonly bool grouped;
        readonly List<int> ticks = new List<int>();
        readonly List<long> offsets = new List<long>(); // PDR1: the length field. PDR2: the group header.
        readonly List<int> inGroup = new List<int>();
        public int First => ticks[0];
        public int Last => ticks[Count - 1];
        public int Count => ticks.Count;
        public int Tick(int i) => ticks[i];

        public ForestReplayIndex(BinaryReader reader, int version)
        {
            this.reader = reader;
            this.version = version;
            var file = reader.BaseStream;
            file.Position = 0;
            int magic = reader.ReadInt32();
            grouped = magic == 0x32524450;
            if ((!grouped && magic != 0x31524450) || reader.ReadInt32() != version)
                throw new InvalidDataException("PDR header");
            if (grouped) IndexGroups(file);
            else IndexFrames(file);
        }

        void IndexFrames(Stream file)
        {
            while (file.Position <= file.Length - 8)
            {
                int tick = reader.ReadInt32();
                long offset = file.Position;
                int length = reader.ReadInt32();
                if (tick == -1)
                {
                    CheckEnd(file, length);
                    return;
                }
                if (tick < 0 || (Count > 0 && tick <= Last) || length < 8 || length > 60000 ||
                    file.Length - file.Position < length + 8 || reader.ReadInt32() != version)
                    throw new InvalidDataException("PDR1 frame");
                ticks.Add(tick);
                offsets.Add(offset);
                file.Position = offset + 4 + length;
            }
            throw new InvalidDataException("Missing PDR1 footer");
        }

        void IndexGroups(Stream file)
        {
            while (file.Position <= file.Length - 8)
            {
                long offset = file.Position;
                int count = reader.ReadInt32(), packed = reader.ReadInt32();
                if (count == -1)
                {
                    CheckEnd(file, packed);
                    return;
                }
                if (count < 1 || count > MaxGroupFrames || packed < 1 || file.Length - file.Position < 12L + count * 4L + packed)
                    throw new InvalidDataException("PDR2 group");
                int raw = reader.ReadInt32();
                if (raw < count * 12 || raw > MaxGroupBytes) throw new InvalidDataException("PDR2 size");
                for (int i = 0; i < count; i++)
                {
                    int tick = reader.ReadInt32();
                    if (tick < 0 || (Count > 0 && tick < Last)) throw new InvalidDataException("PDR2 clock");
                    // The server may send one tick again with new events. Show only its final state.
                    if (Count > 0 && tick == Last)
                    {
                        offsets[Count - 1] = offset;
                        inGroup[Count - 1] = i;
                        continue;
                    }
                    ticks.Add(tick);
                    offsets.Add(offset);
                    inGroup.Add(i);
                }
                file.Position += packed;
            }
            throw new InvalidDataException("Missing PDR2 footer");
        }

        void CheckEnd(Stream file, int last)
        {
            if (Count < 2 || last != Last || file.Position != file.Length)
                throw new InvalidDataException("PDR footer");
        }

        public int AtOrBefore(int tick)
        {
            int i = ticks.BinarySearch(tick);
            return i >= 0 ? i : Math.Max(0, ~i - 1);
        }

        RaidDelta chain;
        BinaryReader body;
        long openGroup = -1;
        int nextInGroup;
        byte[] state;

        // A complete snapshot of frame i. Reading forward continues the open group; a jump starts at that group's full snapshot.
        public byte[] Read(int i)
        {
            var file = reader.BaseStream;
            if (!grouped)
            {
                file.Position = offsets[i];
                int length = reader.ReadInt32();
                var whole = reader.ReadBytes(length);
                if (whole.Length != length || BitConverter.ToInt32(whole, 0) != version) throw new InvalidDataException("PDR1 frame");
                return whole;
            }
            if (openGroup != offsets[i] || nextInGroup > inGroup[i] + 1) OpenGroup(offsets[i]);
            while (nextInGroup <= inGroup[i])
            {
                long tick = body.ReadInt64();
                int length = body.ReadInt32();
                if (length < 8 || length > 60000) throw new InvalidDataException("PDR2 frame");
                var wire = body.ReadBytes(length);
                if (wire.Length != length) throw new InvalidDataException("PDR2 frame");
                // Skipped frames only advance the chain. Rebuild the full packet for the one on screen.
                var full = chain.Restore(wire, tick, nextInGroup == inGroup[i]);
                state = nextInGroup == inGroup[i] ? full : null;
                nextInGroup++;
            }
            return state ?? throw new InvalidDataException("PDR2 state");
        }

        void OpenGroup(long offset)
        {
            var file = reader.BaseStream;
            file.Position = offset;
            int count = reader.ReadInt32(), packed = reader.ReadInt32(), raw = reader.ReadInt32();
            file.Position += count * 4L;
            var data = reader.ReadBytes(packed);
            if (data.Length != packed) throw new InvalidDataException("PDR2 group");
            var plain = new byte[raw];
            using (var zip = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress))
            {
                int at = 0;
                while (at < raw)
                {
                    int got = zip.Read(plain, at, raw - at);
                    if (got == 0) throw new InvalidDataException("PDR2 short group");
                    at += got;
                }
                if (zip.ReadByte() != -1) throw new InvalidDataException("PDR2 long group");
            }
            body = new BinaryReader(new MemoryStream(plain));
            chain = new RaidDelta();
            openGroup = offset;
            nextInGroup = 0;
            state = null;
        }
    }
}
