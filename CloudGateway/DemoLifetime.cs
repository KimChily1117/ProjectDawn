using System.Buffers.Binary;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Protocol;

namespace ProjectDawn.Cloud;

// One writer per TLS stream. Notices never interrupt a partially forwarded game frame.
public sealed class DemoLifetime
{
    long until;
    public long Until => Interlocked.Read(ref until);
    public DemoLifetime(long initial) => until=initial;
    public bool Update(long next,long now,long limit)
    {
        var old=Until;
        if(old!=0 && (old<=now || next<=old) || next<=now || next>=limit) return false;
        return Interlocked.CompareExchange(ref until,next,old)==old;
    }

    public static void Publish(string path,int players,long deadline)
    {
        string tmp=path+".tmp";
        File.WriteAllBytes(tmp,JsonSerializer.SerializeToUtf8Bytes(new {players,until=deadline,updated=DateTimeOffset.UtcNow.ToUnixTimeSeconds()}));
        File.Move(tmp,path,true);
    }

    public async Task MonitorLinux(Gateway gateway)
    {
        while(true){
            try {
                if(long.TryParse(File.ReadAllText("/run/dawn-demo-until"),out var end))
                    Update(end,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),long.MaxValue);
                Publish("/run/dawn-stats/status.json",gateway.Online,Until);
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
            await Task.Delay(2000);
        }
    }

    public async Task Forward(Stream source,Stream destination,CancellationToken ct,Action? loginReceipt=null)
    {
        var buf=new byte[ushort.MaxValue];
        S_ChatContext? context=null;
        long sequence=0,announced=0;
        async Task Write(S_Chat chat) {
            int size=chat.CalculateSize()+4;
            if(size>buf.Length) throw new InvalidDataException("Chat size");
            var frame=new byte[size];
            BinaryPrimitives.WriteUInt16LittleEndian(frame,(ushort)size);
            BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2),(ushort)MsgId.SChat);
            chat.ToByteArray().CopyTo(frame,4);
            await destination.WriteAsync(frame,ct);
        }
        async Task Warn(){
            long end=Until;
            if(context==null || end==announced || end<=0) return;
            long seconds=end-DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(seconds<=0 || seconds>600 && announced==0) return;
            var at=DateTimeOffset.FromUnixTimeSeconds(end).ToOffset(TimeSpan.FromHours(9));
            string text=seconds>600 ? $"시연 시간이 연장되었습니다. 종료 예정 {at:HH:mm} (한국 시간)" :
                $"약 {(seconds+59)/60}분 후 시연이 종료됩니다. 종료 예정 {at:HH:mm} (한국 시간)";
            await Write(new S_Chat{Scope=context.Scope,RoomId=context.RoomId,Sequence=++sequence,SenderName="시연 안내",Text=text});
            announced=seconds>600 ? 0 : end;
        }
        var tick=Task.Delay(2000,ct);
        while(true){
            var pending=source.ReadExactlyAsync(buf.AsMemory(0,4),ct);
            if(!pending.IsCompletedSuccessfully) {
                var read=pending.AsTask();
                while(!read.IsCompleted && await Task.WhenAny(read,tick)==tick){
                    ct.ThrowIfCancellationRequested();
                    await Warn();tick=Task.Delay(2000,ct);
                }
                await read;
            } else await pending;
            int size=BinaryPrimitives.ReadUInt16LittleEndian(buf);
            if(size<4)throw new InvalidDataException("Invalid downstream frame");
            await source.ReadExactlyAsync(buf.AsMemory(4,size-4),ct);
            var id=(MsgId)BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(2));
            if(loginReceipt!=null && id==MsgId.SLogin && S_Login.Parser.ParseFrom(buf,4,size-4).LoginOK==1){
                loginReceipt();loginReceipt=null;
            }
            if(id==MsgId.SChatContext){
                var next=S_ChatContext.Parser.ParseFrom(buf,4,size-4);
                if(context?.Scope!=next.Scope || context.RoomId!=next.RoomId){sequence=0;announced=0;}
                context=next;
            }
            if(id==MsgId.SChat){
                var chat=S_Chat.Parser.ParseFrom(buf,4,size-4);
                if(context!=null && chat.Scope==context.Scope && chat.RoomId==context.RoomId && chat.Error.Length==0){
                    long original=chat.Sequence;
                    sequence=Math.Max(sequence+1,original);
                    if(original!=sequence){chat.Sequence=sequence;await Write(chat);continue;}
                }
            }
            await destination.WriteAsync(buf.AsMemory(0,size),ct);
            if(id==MsgId.SChatContext || tick.IsCompleted){
                await Warn();
                if(tick.IsCompleted)tick=Task.Delay(2000,ct);
            }
        }
    }
}