#nullable enable
using System.Collections.Immutable;
using System.Diagnostics;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SharedFigureRuntime.Contracts;

namespace RatkinFacePlaybackTest.ClothingCache;

public sealed record FitSlot(OutfitKey Outfit,string Target,string Context,int Index=-1) {
    static readonly ConditionalWeakTable<FitSlot,string> ids=new();
    [System.Text.Json.Serialization.JsonIgnore]
    public string Id=>ids.GetValue(this,EncodeId);

    // This is also the on-disk slot address. Preserve the default System.Text.Json
    // property order, escaping, nulls and integer formatting used by existing saves.
    // The owner thread can hash the fixed contract without discovering JSON metadata.
    static string EncodeId(FitSlot slot){
        // Plain identifiers need no JSON escaping; newlines in OrderedDefs are
        // the existing separator. Keep the standard writer for every other input.
        if(Plain(slot.Outfit.Shape)&&Plain(slot.Outfit.OrderedDefs,true)&&Plain(slot.Target)&&Plain(slot.Context)){
            string defs=slot.Outfit.OrderedDefs.Replace("\n","\\n");
            string json=string.Concat("{\"Outfit\":{\"Shape\":\"",slot.Outfit.Shape,"\",\"OrderedDefs\":\"",defs,
                "\"},\"Target\":\"",slot.Target,"\",\"Context\":\"",slot.Context,"\",\"Index\":",
                slot.Index.ToString(System.Globalization.CultureInfo.InvariantCulture),"}");
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        }
        return EncodeJsonId(slot);
    }
    static bool Plain(string? value,bool allowLines=false){
        if(value==null)return false;
        foreach(char c in value)
            if(!char.IsAsciiLetterOrDigit(c)&&c is not ('_' or '-' or '.')&&!(allowLines&&c=='\n'))return false;
        return true;
    }
    static string EncodeJsonId(FitSlot slot){
        var bytes=new System.Buffers.ArrayBufferWriter<byte>();
        using(var writer=new Utf8JsonWriter(bytes))slot.WriteId(writer);
        return Convert.ToHexString(SHA256.HashData(bytes.WrittenSpan));
    }
    internal void WriteId(Utf8JsonWriter writer){
        writer.WriteStartObject();
        writer.WriteStartObject(nameof(Outfit));
        writer.WriteString(nameof(OutfitKey.Shape),Outfit.Shape);
        writer.WriteString(nameof(OutfitKey.OrderedDefs),Outfit.OrderedDefs);
        writer.WriteEndObject();
        writer.WriteString(nameof(Target),Target);
        writer.WriteString(nameof(Context),Context);
        writer.WriteNumber(nameof(Index),Index);
        writer.WriteEndObject();
    }
}
public sealed record FitReceipt(FitSlot Slot,string Signature){public OutfitKey[] Recent {get;init;}=[]; public bool SupportedFormat {get;init;}=true;}
public sealed class FitNotice {
    readonly HashSet<string> stale=new();
    public int Count=>stale.Count;
    public void Observe(FitReceipt old,string? current){if(current!=null&&(!old.SupportedFormat||current!=old.Signature))stale.Add(old.Slot.Id);else stale.Remove(old.Slot.Id);}
    public void Clear()=>stale.Clear();
}
internal sealed class PartialClearException(int deleted, int remaining, Exception cause)
    : IOException($"Cache invalidated. Deleted {deleted} files; {remaining} could not be removed.",cause) {
    public int Deleted {get;}=deleted;
    public int Remaining {get;}=remaining;
}
public sealed partial class FitStore {
    const int Panel=5, Sheet=15;
    readonly FitCacheDatabaseV2 database;
    delegate byte[]? WorkerProbe(FitCacheDatabaseV2 db,string? slot,string key,int format,
        out long epoch,out byte[]? basis,CancellationToken token);
    // An older V2 core still serves reads through its original public contract.
    static readonly WorkerProbe? workerProbe=typeof(FitCacheDatabaseV2).GetMethod("ReadCurrentOnWorker",
        [typeof(string),typeof(string),typeof(int),typeof(long).MakeByRefType(),typeof(byte[]).MakeByRefType(),
         typeof(CancellationToken)])?.CreateDelegate<WorkerProbe>();
    delegate bool GeometryWriter(FitCacheDatabaseV2 db,string? slot,string key,int format,long epoch,
        byte[] payload,byte[]? source,byte[]? receipt,byte[]? history,CancellationToken token,
        Func<byte[]?,byte[]?>? mergeRecent,out int storedDataBytes,bool compactHistory);
    // Resolve the optional writer on first use. The first visible read does not
    // need to initialize a publication delegate for independently updated cores.
    static class GeometryPublication {
        static GeometryPublication() { }
        internal static readonly GeometryWriter? Writer=typeof(FitCacheDatabaseV2).GetMethod("WriteGeometryWithHistory",
            [typeof(string),typeof(string),typeof(int),typeof(long),typeof(byte[]),typeof(byte[]),typeof(byte[]),
             typeof(byte[]),typeof(CancellationToken),typeof(Func<byte[],byte[]>),typeof(int).MakeByRefType(),typeof(bool)])
            ?.CreateDelegate<GeometryWriter>();
    }
    readonly object historyLock=new();
    readonly List<OutfitKey> encountered=new();
    OutfitKey[] receiptHistory=[];
    static readonly ConditionalWeakTable<OutfitKey[],byte[]> encodedHistories=new();
    long pauseUntil;
    public long OpenAttempts,PublishAttempts,WriteOpens,WrittenBytes,TempCreates,Commits,HistoryCommits,EpochCommits,DirectoryCreates,Failures,Suppressed;
    internal string DirectoryPath {get;}

    public FitStore(string installRoot,string saveDataRoot) {
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(saveDataRoot);
        DirectoryPath=Path.GetFullPath(Path.Combine(installRoot,"ClothingFitCache59"));
        legacyRoot=Path.GetFullPath(Path.Combine(saveDataRoot,"ClothingFitCache59"));
        if(string.Equals(DirectoryPath,legacyRoot,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))
            throw new ArgumentException("Install and legacy cache directories must be distinct");
        database=new FitCacheDatabaseV2(DirectoryPath);
        legacyMutex=FitCacheStorageV1.MutexName(legacyRoot,"RatkinFit59_");
    }

    public long Epoch=>database.Epoch;
    static bool KeyValid(string? key)=>key?.Length==64&&key.All(c=>char.IsAsciiDigit(c)||c>='A'&&c<='F');
    static bool StorageError(Exception e)=>e is IOException or UnauthorizedAccessException or FormatException or System.Security.SecurityException;
    static bool Malformed(Exception e)=>e is InvalidDataException or EndOfStreamException or FormatException or ArgumentException or JsonException or OverflowException;

    byte[]? Packed(string? slot,string key,int format,long? requested,out long epoch,out byte[]? basis,CancellationToken? worker=null){
        if(!KeyValid(key))throw new InvalidDataException("Invalid fit key");
        epoch=requested.GetValueOrDefault();
        bool mayMigrate=requested==0&&!legacyRetired;
        if(worker.HasValue&&Volatile.Read(ref activeMigration)!=null)Volatile.Write(ref lastLiveRead,Environment.TickCount64);
        var data=requested.HasValue?database.Read(slot,key,format,epoch,out basis):
            worker.HasValue&&workerProbe!=null?workerProbe(database,slot,key,format,out epoch,out basis,worker.Value):
            database.ReadCurrent(slot,key,format,out epoch,out basis);
        if(data==null&&mayMigrate){
            try{
                if(LegacyExists())ImportOne(slot==null?key:"ref-"+slot);
            }catch(Exception e) when(StorageError(e)){
                // A locked or read-only legacy path must not block the current install's store.
                Interlocked.Increment(ref Failures);
            }
            // A bulk commit can retire the file, or the entire old directory, just
            // after our first V2 miss. Preserve exact-key and epoch checks on re-read.
            data=database.Read(slot,key,format,epoch,out basis);
        }
        return data;
    }

    public FitOutput? Read(string key,int expected,long epoch,FitSlot? slot=null)=>
        ReadPanel(key,expected,slot,epoch,out _);
    internal FitOutput? ReadCurrent(string key,int expected,FitSlot? slot,out long epoch,CancellationToken? worker=null)=>
        ReadPanel(key,expected,slot,null,out epoch,worker);
    FitOutput? ReadPanel(string key,int expected,FitSlot? slot,long? requested,out long epoch,CancellationToken? worker=null){
        var data=Packed(slot?.Id,key,Panel,requested,out epoch,out var basis,worker);
        if(data==null)return null;
        try{return DecodePanel(FitPayloadCodecV2.Unpack(data,basis),expected);}
        catch(Exception e) when(Malformed(e)){return null;}
    }

    static FitOutput? DecodePanel(byte[] data,int expected){
        if(expected<=0||data.LongLength!=24L*expected)return null;
        using var reader=new BinaryReader(new MemoryStream(data,false));
        ImmutableArray<Vector3> Vectors(){
            var result=ImmutableArray.CreateBuilder<Vector3>(expected);
            for(int i=0;i<expected;i++)result.Add(new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));
            return result.MoveToImmutable();
        }
        var output=new FitOutput(true,Vectors(),Vectors());
        return output.ValidFor(expected)?output:null;
    }

    static byte[] Coordinates(ImmutableArray<Vector3> positions,ImmutableArray<Vector3> normals){
        var result=new byte[checked(positions.Length*24)];
        using var writer=new BinaryWriter(new MemoryStream(result,true));
        void Add(ImmutableArray<Vector3> vectors){
            foreach(var point in vectors){writer.Write(point.X);writer.Write(point.Y);writer.Write(point.Z);}
        }
        Add(positions);Add(normals);
        return result;
    }

    public bool Write(string key,FitOutput result,int expected,long epoch,CancellationToken token,FitReceipt? receipt=null)=>
        Write(key,result,expected,epoch,token,receipt,null);
    internal bool Write(string key,FitOutput result,int expected,long epoch,CancellationToken token,FitReceipt? receipt,Geometry? source,bool deferred=false,OutfitKey[]? history=null){
        if(expected<=0||!result.ValidFor(expected))return false;
        return Commit(key,receipt,Panel,epoch,token,
            ()=>Read(key,expected,epoch,receipt?.Slot)!=null,()=>Coordinates(result.Positions,result.Normals),
            ()=>source==null?null:Coordinates(source.Positions,source.Normals),deferred,history);
    }

    // The canonical v1 sheet wire format embeds its SHA-256 key. Reinsert it on read so
    // identical sheet bytes from distinct slots can share a blob. Preserve other wire formats verbatim.
    static byte[] SheetBody(string key,byte[] wire){
        bool canonical=wire.Length>=69&&BinaryPrimitives.ReadInt32LittleEndian(wire)==1&&wire[4]==64
            &&wire.AsSpan(5,64).SequenceEqual(Encoding.ASCII.GetBytes(key));
        var body=canonical?wire.AsSpan(69):wire.AsSpan();
        var data=new byte[checked(body.Length+1)];
        data[0]=(byte)(canonical?1:0);
        body.CopyTo(data.AsSpan(1));
        return data;
    }

    static byte[] SheetWire(string key,byte[] data){
        if(data.Length==0||data[0]>1)throw new InvalidDataException("Unknown sheet encoding");
        int header=data[0]==1?69:0;
        byte[] file=new byte[checked(32+header+data.Length-1)];
        if(header!=0){
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(32),1);file[36]=64;
            Encoding.ASCII.GetBytes(key,file.AsSpan(37,64));
        }
        data.AsSpan(1).CopyTo(file.AsSpan(32+header));
        SHA256.HashData(file.AsSpan(32),file.AsSpan(0,32));
        return file;
    }

    public byte[]? ReadSheet(string key,long epoch,FitSlot? slot=null)=>ReadSheet(key,slot,epoch,out _);
    internal byte[]? ReadSheet(string key,FitSlot? slot,long? requested,out long epoch,CancellationToken? worker=null){
        var data=Packed(slot?.Id,key,Sheet,requested,out epoch,out var basis,worker);
        if(data==null)return null;
        try{return SheetWire(key,FitPayloadCodecV2.Unpack(data,basis));}
        catch(Exception e) when(Malformed(e)){return null;}
    }

    public bool WriteSheet(string key,long epoch,Func<byte[],bool> valid,Func<byte[]> encode,FitReceipt? receipt=null)=>
        WriteSheet(key,epoch,valid,encode,receipt,()=>null,deferred:false);
    internal bool WriteSheet(string key,long epoch,Func<byte[],bool> valid,Func<byte[]> encode,FitReceipt? receipt,Func<byte[]?> source,CancellationToken token=default,OutfitKey[]? history=null,bool deferred=false)=>
        Commit(key,receipt,Sheet,epoch,token,
            ()=>ReadSheet(key,epoch,receipt?.Slot) is { } old&&valid(old),()=>SheetBody(key,encode()),source,deferred,history);

    bool Commit(string key,FitReceipt? receipt,int format,long epoch,CancellationToken token,
            Func<bool> valid,Func<byte[]> encode,Func<byte[]?> source,bool deferred=false,OutfitKey[]? history=null){
        if(receipt!=null)history??=ReceiptHistory();
        token.ThrowIfCancellationRequested();
        byte[]? attempted=null;
        try{
            try{
                if(valid())return true;
            }catch(FitCacheBusyException) when(!deferred){
                // A second zero-timeout read can recognize an incumbent after WAL recovery.
                // The deferred path propagates busy to its existing asynchronous retry queue.
                token.ThrowIfCancellationRequested();
                bool existing;
                try{existing=valid();}
                catch(FitCacheBusyException){
                    token.ThrowIfCancellationRequested();
                    Interlocked.Increment(ref Failures);
                    return false;
                }
                token.ThrowIfCancellationRequested();
                if(existing)return true;
            }
            if(!deferred&&Stopwatch.GetTimestamp()<Interlocked.Read(ref pauseUntil)){Interlocked.Increment(ref Suppressed);return false;}
            var payload=encode();
            attempted=payload;
            var basis=source();
            token.ThrowIfCancellationRequested();
            var metadata=receipt==null?null:Metadata(receipt);
            var recent=HistoryMerge(null);
            Interlocked.Increment(ref OpenAttempts);
            Interlocked.Increment(ref PublishAttempts);
            string? slot=receipt?.Slot.Id;
            var receiptHistory=metadata==null?null:EncodeReceiptHistory(history!);
            int storedBytes;
            bool saved;
            // Unextended synchronous writers may run on the owner. With no source and
            // no deferred job, retain the canonical single-pass codec and write contract.
            if((deferred||basis is {Length:>0})&&GeometryPublication.Writer is { } geometryWriter){
                saved=geometryWriter(database,slot,key,format,epoch,payload,basis,metadata,receiptHistory,token,recent,out storedBytes,compactHistory:true);
            }else{
                var packed=FitPayloadCodecV2.Pack(payload,basis);
                storedBytes=packed.Data.Length;
                saved=database.WriteWithHistory(slot,key,format,epoch,packed.Data,metadata,null,receiptHistory,
                    token,basis:packed.Basis,mergeRecent:recent);
            }
            if(saved){
                Interlocked.Increment(ref WriteOpens);
                Interlocked.Increment(ref Commits);
                Interlocked.Add(ref WrittenBytes,storedBytes);
            }
            return saved;
        }catch(FitCacheBusyException) when(deferred){throw;}
        catch(Exception e) when(StorageError(e)){
            if(e is FitCacheBusyException&&attempted!=null){
                // A competing writer can finish the very same fit while our transaction
                // is busy. A zero-timeout V2 read can acknowledge only that durable result.
                // Never start legacy migration, retry a transaction, or guess the epoch here.
                token.ThrowIfCancellationRequested();
                try{
                    var data=database.Read(receipt?.Slot.Id,key,format,epoch,out var savedBasis);
                    if(data!=null&&FitPayloadCodecV2.Unpack(data,savedBasis).AsSpan().SequenceEqual(attempted)){
                        token.ThrowIfCancellationRequested();
                        return true;
                    }
                }catch(Exception probe) when(StorageError(probe)||Malformed(probe)){ }
            }
            Interlocked.Increment(ref Failures);
            Interlocked.Exchange(ref pauseUntil,Stopwatch.GetTimestamp()+30*Stopwatch.Frequency);
            return false;
        }
    }

    static byte[]? Metadata(FitReceipt receipt)=>EncodeMetadata(receipt,true);
    // Schema-1 history restoration matches the original metadata byte-for-byte.
    static byte[]? LegacyMetadata(FitReceipt receipt)=>EncodeMetadata(receipt,false);

    static byte[]? EncodeMetadata(FitReceipt receipt,bool compact){
        var slot=receipt.Slot;
        if(!KeyValid(receipt.Signature)||!ValidOutfit(slot.Outfit,out var defs)||
            slot.Target==null||slot.Context==null)return null;
        int member=-1,kind=0;
        uint encodedIndex=unchecked((uint)((slot.Index<<1)^(slot.Index>>31)));
        if(compact){
            member=(uint)slot.Index<(uint)defs.Length&&defs[slot.Index]==slot.Target?slot.Index:Array.IndexOf(defs,slot.Target);
            if(member==slot.Index&&member>=0){kind=2;encodedIndex=(uint)slot.Index;}
            else if(member>=0){
                int nameBytes=Encoding.UTF8.GetByteCount(slot.Target);
                if(VarintBytes(encodedIndex)+VarintBytes((uint)member)<4L+VarintBytes((uint)nameBytes)+nameBytes)kind=4;
            }
        }
        using var bytes=new MemoryStream();using var w=new BinaryWriter(bytes);
        w.Write((byte)(kind|(receipt.SupportedFormat?1:0)));w.Write(Convert.FromHexString(receipt.Signature));
        w.Write(slot.Outfit.Shape);w.Write(slot.Outfit.OrderedDefs);
        if(kind==0)w.Write(slot.Target);
        w.Write(slot.Context);
        if(kind==0)w.Write(slot.Index);
        else{
            w.Write7BitEncodedInt(unchecked((int)encodedIndex));
            if(kind==4)w.Write7BitEncodedInt(member);
        }
        return bytes.ToArray();
    }

    static int VarintBytes(uint value){
        int length=1;
        while(value>=128){value>>=7;length++;}
        return length;
    }
    static uint ReadVarint(BinaryReader reader){
        long start=reader.BaseStream.Position;
        uint value=unchecked((uint)reader.Read7BitEncodedInt());
        if(reader.BaseStream.Position-start!=VarintBytes(value))throw new InvalidDataException("Invalid receipt index.");
        return value;
    }

    static FitReceipt? Receipt(string id,byte[] data){
        if(data.Length<34||data[0]>5)return null;
        try{
            using var r=new BinaryReader(new MemoryStream(data,33,data.Length-33,false));
            var outfit=new OutfitKey(r.ReadString(),r.ReadString());
            if(!ValidOutfit(outfit,out var defs))return null;
            int kind=data[0]&~1;
            FitSlot slot;
            if(kind==0)slot=new(outfit,r.ReadString(),r.ReadString(),r.ReadInt32());
            else{
                string context=r.ReadString();
                uint value=ReadVarint(r),member=kind==2?value:ReadVarint(r);
                if(member>=(uint)defs.Length)return null;
                int index=kind==2?(int)member:unchecked((int)((value>>1)^(0u-(value&1))));
                slot=new(outfit,defs[(int)member],context,index);
            }
            return r.BaseStream.Position==r.BaseStream.Length&&slot.Id==id?
                new(slot,Convert.ToHexString(data.AsSpan(1,32))){SupportedFormat=(data[0]&1)!=0}:null;
        }catch(Exception e) when(Malformed(e)){return null;}
    }

    internal readonly record struct ReceiptScan(IReadOnlyList<FitReceipt> Found,string? Next);
    internal ReceiptScan ScanReceipts(long epoch,string? afterId){
        // Startup owns migration. Scanning committed rows must not wait for the old cache mutex.
        const int page=128;
        var rows=database.Receipts(epoch,afterId,page);
        var found=new List<FitReceipt>(rows.Count);
        foreach(var row in rows)if(Receipt(row.Id,row.Receipt) is { } receipt)found.Add(receipt);
        return new(found,rows.Count==page?rows[^1].Id:null);
    }
    public IReadOnlyList<FitReceipt> ReadReceipts(){
        MigrateLegacy();
        long epoch=Epoch;string? after=null;
        var found=new List<FitReceipt>();
        // Rows written by schema 1 have only the shared menu hint. Their original
        // write-time lists cannot be reconstructed. New and imported rows have snapshots.
        var fallback=DecodeRecent(database.ReadRecent()).Take(12).ToArray();
        do{
            var page=database.ReceiptsWithHistory(epoch,after,128);
            foreach(var row in page){
                var r=Receipt(row.Id,row.Receipt);
                if(r!=null)found.Add(r with {Recent=row.History==null?(OutfitKey[])fallback.Clone():DecodeReceiptHistory(row.History)});
            }
            after=page.Count==128?page[page.Count-1].Id:null;
        }while(after!=null);
        return found;
    }

    internal OutfitKey[] ReceiptHistory()=>Volatile.Read(ref receiptHistory);
    static byte[] EncodeReceiptHistory(OutfitKey[] recent)=>encodedHistories.GetValue(recent,static items=>{
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
        w.Write((byte)items.Length);
        foreach(var key in items){w.Write(key.Shape);w.Write(key.OrderedDefs);}
        return FitPayloadCodecV2.Pack(stream.ToArray(),null).Data;
    });
    static OutfitKey[] DecodeReceiptHistory(byte[] data){
        try{
            using var r=new BinaryReader(new MemoryStream(FitPayloadCodecV2.Unpack(data,null),false));
            int count=r.ReadByte();if(count>12)return [];
            var items=new OutfitKey[count];
            for(int i=0;i<count;i++){
                items[i]=new(r.ReadString(),r.ReadString());if(!ValidOutfit(items[i]))return [];
            }
            return r.BaseStream.Position==r.BaseStream.Length?items:[];
        }catch(Exception e) when(Malformed(e)||e is IOException){return [];}
    }

    static IEnumerable<OutfitKey> DecodeRecent(byte[]? data){
        if(data==null)return Array.Empty<OutfitKey>();
        try{return (JsonSerializer.Deserialize<OutfitKey[]>(data)??[]).Where(ValidOutfit);}
        catch(JsonException){return Array.Empty<OutfitKey>();}
    }
    Func<byte[]?,byte[]?>? HistoryMerge(IEnumerable<OutfitKey>? extra){
        OutfitKey[] session;lock(historyLock)session=encountered.ToArray();
        if(session.Length==0&&extra==null)return null;
        return old=>{
            var recent=session.Concat(DecodeRecent(old)).Concat(extra??Array.Empty<OutfitKey>()).Distinct().Take(64).ToArray();
            if(recent.Length==0)return null;
            var data=JsonSerializer.SerializeToUtf8Bytes(recent);
            return old!=null&&old.AsSpan().SequenceEqual(data)?null:data;
        };
    }
    public IReadOnlyList<OutfitKey> ReadRecent(){
        MigrateLegacy();
        return ReadRecentForMenu();
    }
    internal IReadOnlyList<OutfitKey> ReadRecentForMenu(){
        OutfitKey[] session;lock(historyLock)session=encountered.ToArray();
        OutfitKey[] legacy=[];
        try{legacy=LegacyMenuHints();}
        catch(Exception e) when(StorageError(e)){Interlocked.Increment(ref Failures);}
        return session.Concat(DecodeRecent(database.ReadRecent())).Concat(legacy).Distinct().Take(64).ToArray();
    }
    public void Remember(OutfitKey key){
        if(!ValidOutfit(key))return;
        lock(historyLock){
            if(encountered.Contains(key))return;
            encountered.Insert(0,key);
            if(encountered.Count>64)encountered.RemoveAt(64);
            Volatile.Write(ref receiptHistory,encountered.Take(12).ToArray());
        }
    }
    static bool ValidOutfit(OutfitKey key)=>ValidOutfit(key,out _);
    static bool ValidOutfit(OutfitKey key,out string[] defs){
        defs=[];
        static bool Name(string n)=>n.Length is >0 and <=100&&n.All(c=>char.IsAsciiLetterOrDigit(c)||c is '_' or '-' or '.');
        if(key.Shape==null||key.OrderedDefs==null||!Name(key.Shape)||key.OrderedDefs.Length>1200)return false;
        defs=key.OrderedDefs.Split('\n');
        return defs.Length is >=1 and <=12&&defs.All(Name);
    }
    public int Clear()=>Clear(CancellationToken.None);
    internal int Clear(CancellationToken token){
        long count=database.Clear(token);
        Interlocked.Increment(ref EpochCommits);
        Interlocked.Exchange(ref pauseUntil,0);
        // A durable database epoch above zero permanently fences off all legacy generations.
        // Do not re-import an old file even if deletion is interrupted.
        int cleared=(int)Math.Min(count,int.MaxValue);
        try{MigrateLegacy(token);}
        catch(PartialClearException e){throw new PartialClearException(cleared,e.Remaining,e);}
        catch(Exception e) when(StorageError(e)){throw new IOException("Fits cleared, but legacy cleanup failed",e);}
        return cleared;
    }
}
