#nullable enable
using System;
using System.Buffers;
using System.IO;
using System.IO.Compression;
using DnfRaidDemo;

namespace ProjectDawn.Combat
{
    // One ordered TCP stream per encounter. Only full packets go to persistent replay storage.
    public sealed class RaidDelta
    {
        const int Marker = -127;
        byte[] prior = Array.Empty<byte>();
        int size;
        long last, key;
        public void Reset() { size = 0; last = key = -1; }

        const int Sparse = -128;
        // Runs of equal 8-byte words can be relative to either end of the preceding frame.
        // The latter keeps the unchanged tail cheap when an array grows in the middle.
        private byte[]? Blocks(byte[] raw,int n,long basis)
        {
            const int limit=8192;
            byte[] tmp=ArrayPool<byte>.Shared.Rent(limit);
            try
            {
                BitConverter.TryWriteBytes(tmp.AsSpan(),Sparse);
                BitConverter.TryWriteBytes(tmp.AsSpan(4),basis);
                BitConverter.TryWriteBytes(tmp.AsSpan(12),n);
                int pos=0,w=16;
                while(pos<n)
                {
                    int start=pos,kind=0;
                    do
                    {
                        int src=pos+size-n;
                        int next=0;
                        if (pos+8<=n)
                        {
                            ulong word=BitConverter.ToUInt64(raw,pos);
                            if(pos+8<=size && word==BitConverter.ToUInt64(prior,pos))next=1;
                            else if(src>=0 && word==BitConverter.ToUInt64(prior,src))next=2;
                        }
                        if(start!=pos && next!=kind)break;
                        kind=next;
                        pos=Math.Min(n,pos+8);
                    }while(pos<n && pos-start<16376);
                    int len=pos-start;
                    if(w+2+(kind==0?len:0)>limit)return null;
                    BitConverter.TryWriteBytes(tmp.AsSpan(w),(ushort)(len|(kind<<14)));
                    w+=2;
                    if(kind==0){Buffer.BlockCopy(raw,start,tmp,w,len);w+=len;}
                }
                return tmp.AsSpan(0,w).ToArray();
            }
            finally {ArrayPool<byte>.Shared.Return(tmp);}
        }

        private void ReadBlocks(byte[] wire,byte[] raw,int n)
        {
            int pos=0,r=16;
            while(r+2<=wire.Length)
            {
                int tag=BitConverter.ToUInt16(wire,r),len=tag&16383,kind=tag>>14;
                r+=2;
                int src=kind==0?r:kind==1?pos:pos+size-n;
                if(len==0 || kind==3 || pos+len>n || src<0 || src+len>(kind==0?wire.Length:size))
                    throw new InvalidDataException("Bad delta run");
                Buffer.BlockCopy(kind==0?wire:prior,src,raw,pos,len);
                if(kind==0)r+=len;
                pos+=len;
            }
            if(r!=wire.Length || pos!=n)throw new InvalidDataException("Bad delta size");
        }

        public byte[] Encode(RaidSimulation sim, long tick, bool needRecording, out byte[]? full, bool blocks=false)
        {
            var stream = RaidSnapshotCodec.Serialize(sim);
            var raw = stream.GetBuffer();
            int n = checked((int)stream.Length);
            bool anchor = size == 0 || tick <= last || tick-key >= 120;
            full = anchor || needRecording ? RaidSnapshotCodec.Pack(raw,n) : null;
            byte[]? wire = full;
            if (!anchor && blocks) wire=Blocks(raw,n,last);
            if (!anchor && (!blocks || wire == null))
            {
                var tmp = ArrayPool<byte>.Shared.Rent(n);
                try
                {
                    int common = Math.Min(size,n);
                    int i = 0;
                    var a = System.Runtime.InteropServices.MemoryMarshal.Cast<byte,ulong>(raw.AsSpan(0,common));
                    var b = System.Runtime.InteropServices.MemoryMarshal.Cast<byte,ulong>(prior.AsSpan(0,common));
                    var x = System.Runtime.InteropServices.MemoryMarshal.Cast<byte,ulong>(tmp.AsSpan(0,common));
                    for (; i < x.Length; i++) x[i] = a[i] ^ b[i];
                    i *= 8;
                    for (; i < common; i++) tmp[i] = (byte)(raw[i]^prior[i]);
                    Buffer.BlockCopy(raw,common,tmp,common,n-common);
                    var diff = RaidSnapshotCodec.Pack(tmp,n);
                    if (diff.Length + 8 < Math.Min(56000,full?.Length ?? int.MaxValue))
                    {
                        wire = new byte[diff.Length+8];
                        BitConverter.TryWriteBytes(wire.AsSpan(),Marker);
                        BitConverter.TryWriteBytes(wire.AsSpan(4),last);
                        Buffer.BlockCopy(diff,4,wire,12,diff.Length-4);
                    }
                    else { wire = full ??= RaidSnapshotCodec.Pack(raw,n); anchor = true; }
                }
                finally { ArrayPool<byte>.Shared.Return(tmp); }
            }
            if (prior.Length < n) prior = new byte[Math.Max(n,32768)];
            Buffer.BlockCopy(raw,0,prior,0,n);
            size=n; last=tick;
            if(anchor) key=tick;
            return wire!;
        }

        public static bool IsDelta(byte[] wire) => wire.Length>=4 && (BitConverter.ToInt32(wire,0)==Marker || BitConverter.ToInt32(wire,0)==Sparse);
        public byte[] Restore(byte[] wire,long tick, bool materialize=true)
        {
            bool delta = IsDelta(wire);
            int header = delta ? 16 : 8;
            if(wire.Length<=header || wire.Length>60000 ||
               (delta ? size==0 || last!=BitConverter.ToInt64(wire,4) || tick<=last : BitConverter.ToInt32(wire,0)!=RaidSnapshotCodec.Version))
                throw new InvalidDataException("Invalid checkpoint or missing delta base");
            int n = BitConverter.ToInt32(wire,header-4);
            if(n<=0 || n>RaidSnapshotCodec.MaxRawBytes) throw new InvalidDataException("Delta length");
            var tmp=ArrayPool<byte>.Shared.Rent(n);
            try
            {
                bool blocks=BitConverter.ToInt32(wire,0)==Sparse;
                if(blocks) ReadBlocks(wire,tmp,n);
                else using(var input=new MemoryStream(wire,header,wire.Length-header,false))
                using(var zip=new DeflateStream(input,CompressionMode.Decompress))
                {
                    int pos=0;
                    while(pos<n)
                    {
                        int got=zip.Read(tmp,pos,n-pos);
                        if(got==0)throw new InvalidDataException("Short frame");
                        pos+=got;
                    }
                    if(zip.ReadByte()!=-1)throw new InvalidDataException("Oversized frame");
                }
                if(delta && !blocks)
                {
                    int common=Math.Min(size,n),i=0;
                    var x=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,ulong>(tmp.AsSpan(0,common));
                    var b=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,ulong>(prior.AsSpan(0,common));
                    for(;i<x.Length;i++)x[i]^=b[i];
                    for(i*=8;i<common;i++)tmp[i]^=prior[i];
                }
                if(prior.Length<n)prior=new byte[Math.Max(n,32768)];
                Buffer.BlockCopy(tmp,0,prior,0,n);
                size=n;last=tick;
                return delta && materialize ? RaidSnapshotCodec.Pack(prior,n) : wire;
            }
            finally { ArrayPool<byte>.Shared.Return(tmp); }
        }
    }
}