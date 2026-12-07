#nullable enable
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FitDiskBridge = SharedFigureRuntime.Contracts.FitCacheStorageV1;

namespace RatkinFacePlaybackTest.ClothingCache;

public sealed record FitSlot(OutfitKey Outfit,string Target,string Context,int Index=-1) {
    [System.Text.Json.Serialization.JsonIgnore]
    public string Id=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)));
}
public sealed record FitReceipt(FitSlot Slot,string Signature){public OutfitKey[] Recent {get;init;}=[]; public bool SupportedFormat {get;init;}=true;
    internal string[] OtherSignatures {get;init;}=[];}
public sealed class FitNotice {
    readonly HashSet<string> stale=new();
    public int Count=>stale.Count;
    public void Observe(FitReceipt old,string? current){if(current!=null&&(!old.SupportedFormat||current!=old.Signature&&!old.OtherSignatures.Contains(current,StringComparer.Ordinal)))stale.Add(old.Slot.Id);else stale.Remove(old.Slot.Id);}
    public void Clear()=>stale.Clear();
}
internal sealed class PartialClearException(int deleted, int remaining, Exception cause)
    : IOException($"Cache invalidated. Deleted {deleted} files; {remaining} could not be removed.",cause) {
    public int Deleted {get;}=deleted;
    public int Remaining {get;}=remaining;
}
public sealed partial class FitStore {
    const int Version=5, SheetPayloadVersion=15, PerEntry=4*1024*1024, MaxEntries=512;
    readonly string root,epochPath,mutexName;
    readonly long cap;
    long pauseUntil;
    readonly object historyLock=new();
    readonly List<OutfitKey> encountered=new();
    string History(){lock(historyLock)return JsonSerializer.Serialize(encountered.Take(12));}
    public long OpenAttempts,PublishAttempts,WriteOpens,WrittenBytes,TempCreates,Commits,HistoryCommits,EpochCommits,DirectoryCreates,Failures,Suppressed;
    public FitStore(string saveDataRoot,long capacity=long.MaxValue) {
        root=Path.GetFullPath(Path.Combine(saveDataRoot,"ClothingFitCache59"));
        epochPath=Path.Combine(root,"epoch");
        cap=Math.Max(0,capacity);
        mutexName=FitDiskBridge.MutexName(root,"RatkinFit59_");
    }
    public long Epoch=>Locked(CurrentEpoch);
    long CurrentEpoch(){
        NoLink(epochPath);
        return File.Exists(epochPath)?long.Parse(File.ReadAllText(epochPath),CultureInfo.InvariantCulture):0;
    }
    static bool KeyValid(string key)=>key.Length==64&&key.All(c=>char.IsAsciiDigit(c)||c>='A'&&c<='F');
    string Entry(string key,FitSlot? slot=null,bool legacy=false){
        if(!KeyValid(key))throw new InvalidDataException("Invalid cache key");
        string name=slot==null?key:legacy?"ref-"+slot.Id:"ref-"+slot.Id+"-"+key;
        var path=Path.Combine(root,name+".fit");
        NoLink(path);return path;
    }
    static string? ReceiptId(string stem){
        if(!stem.StartsWith("ref-",StringComparison.Ordinal) || stem.Length is not (68 or 133))return null;
        var slot=stem.Substring(4,64);
        if(!KeyValid(slot))return null;
        return stem.Length==68 || stem[68]=='-' && KeyValid(stem[69..])?slot:null;
    }
    static bool OwnName(string name)=>KeyValid(name)||ReceiptId(name)!=null;
    IEnumerable<FileInfo> Entries(string pattern="*.fit")=>Directory.Exists(root)?new DirectoryInfo(root).EnumerateFiles(pattern).Where(f=>
        OwnName(Path.GetFileNameWithoutExtension(f.Name))&&(f.Attributes&FileAttributes.ReparsePoint)==0):Enumerable.Empty<FileInfo>();
    T? ReadEntry<T>(string key,FitSlot? slot,long limit,Func<byte[]?,T?> decode) where T:class {
        var value=decode(Verified(Entry(key,slot),limit));
        return value!=null || slot==null?value:decode(Verified(Entry(key,slot,true),limit));
    }
    // Keep the historical allowance for metadata. A larger allocation additionally requires a
    // matching live vertex budget from the caller; the disk envelope cannot choose that budget.
    static long MeshLimit(int expected)=>Math.Min(Array.MaxLength,PerEntry+Math.Max(0,(long)expected)*24);
    static byte[]? Verified(string path,long limit){
        if(limit<=PerEntry)return FitDiskBridge.Verified(path);
        NoLink(path);
        FileStream file;
        try{file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        using(file){
            if(file.Length<32 || file.Length>limit)return null;
            var bytes=new byte[(int)file.Length];
            file.ReadExactly(bytes);
            return SHA256.HashData(bytes.AsSpan(32)).AsSpan().SequenceEqual(bytes.AsSpan(0,32))?bytes:null;
        }
    }
    static bool ValidDigest(Stream file,CancellationToken token){
        if(file.Length<=PerEntry)return FitDiskBridge.ValidDigest(file);
        if(file.Length>Array.MaxLength)return false;
        Span<byte> digest=stackalloc byte[32];
        file.ReadExactly(digest);
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(64*1024);
        try{
            int n;
            while((n=file.Read(buffer,0,buffer.Length))!=0){
                token.ThrowIfCancellationRequested();
                sha.AppendData(buffer,0,n);
            }
            return sha.GetHashAndReset().AsSpan().SequenceEqual(digest);
        }finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
    }
    static string HeaderString(BinaryReader reader,int limit){
        int count=reader.Read7BitEncodedInt();
        if(count<0||count>limit)throw new InvalidDataException("Invalid fit receipt");
        var bytes=reader.ReadBytes(count);
        if(bytes.Length!=count)throw new EndOfStreamException();
        return Encoding.UTF8.GetString(bytes);
    }
    static BinaryReader Reader(byte[] file)=>new(new MemoryStream(file,32,file.Length-32,false));
    static bool StorageError(Exception e)=>e is IOException or UnauthorizedAccessException or FormatException or System.Security.SecurityException;
    public FitOutput? Read(string key,int expected,long epoch,FitSlot? slot=null)=>Locked(()=>
        CurrentEpoch()==epoch?ReadEntry(key,slot,MeshLimit(expected),file=>Decode(file,key,expected,epoch)):null);
    static FitOutput? Decode(byte[]? file,string key,int expected,long epoch){
        if(file==null)return null;
        try{
            using var r=Reader(file);
            if(r.ReadInt32()!=Version||r.ReadInt64()!=epoch||r.ReadString()!=key||r.ReadInt32()!=expected)return null;
            r.ReadString();r.ReadString();r.ReadString();
            if(expected<=0||24L*expected!=r.BaseStream.Length-r.BaseStream.Position)return null;
            var output=new FitOutput(true,Vectors(r,expected),Vectors(r,expected));
            return output.ValidFor(expected)?output:null;
        }catch(Exception e) when(StorageError(e)||e is ArgumentException){return null;}
    }
    internal readonly record struct ReceiptScan(IReadOnlyList<FitReceipt> Found, IReadOnlyList<string>? BusyFiles);
    public IReadOnlyList<FitReceipt> ReadReceipts()=>ScanReceipts(null).Found;

    internal ReceiptScan ScanReceipts(IReadOnlyList<string>? retryFiles,CancellationToken token=default){
        long epoch=Epoch;
        // Files are published by atomic replacement. Read them with delete sharing and keep the
        // writer mutex available even while a large library's receipts are being inspected.
        var groups=new Dictionary<string,(FitReceipt Latest,DateTime Modified,HashSet<string> Supported,List<OutfitKey> Recent)>();
        List<string>? busy=null;
        var entries=retryFiles==null?Entries("ref-*.fit"):
            retryFiles.Select(n=>ReceiptId(Path.GetFileNameWithoutExtension(n))).Where(id=>id!=null).Distinct()
                .SelectMany(id=>Entries("ref-"+id+"*.fit"));
        foreach(var entry in entries){
            token.ThrowIfCancellationRequested();
            try{
                if(entry.Length<100||entry.Length>Array.MaxLength)continue;
                string name=Path.GetFileNameWithoutExtension(entry.Name);
                using var file=new FileStream(entry.FullName,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                if(!ValidDigest(file,token))continue;
                file.Position=32;
                using var r=new BinaryReader(file);
                int format=r.ReadInt32();if(format<=0||r.ReadInt64()!=epoch)continue;
                var key=HeaderString(r,64);r.ReadInt32();
                if(name.Length==133 && key!=name[69..])continue;
                var slot=JsonSerializer.Deserialize<FitSlot>(HeaderString(r,64*1024));var sig=HeaderString(r,64);var history=HeaderString(r,PerEntry);
                if(slot==null||slot.Id!=ReceiptId(name)||!ValidOutfit(slot.Outfit)||!KeyValid(sig))continue;
                var receipt=new FitReceipt(slot,sig){SupportedFormat=format==Version||format==SheetPayloadVersion};
                var recent=(JsonSerializer.Deserialize<OutfitKey[]>(history)??[]).Where(ValidOutfit).Take(12);
                string id=slot.Id;
                if(!groups.TryGetValue(id,out var group))group=(receipt,entry.LastWriteTimeUtc,new(),new());
                if(receipt.SupportedFormat)group.Supported.Add(sig);
                if(entry.LastWriteTimeUtc>group.Modified ||
                    entry.LastWriteTimeUtc==group.Modified && string.CompareOrdinal(receipt.Signature,group.Latest.Signature)>0){
                    group.Latest=receipt;
                    group.Modified=entry.LastWriteTimeUtc;
                }
                foreach(var outfit in recent)
                    if(group.Recent.Count<64 && !group.Recent.Contains(outfit))group.Recent.Add(outfit);
                groups[id]=group;
            }catch(IOException e) when(e.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021)){
                (busy??=new()).Add(entry.Name);
            }catch(Exception e) when(StorageError(e)||e is JsonException or ArgumentException or InvalidDataException){}
        }
        if(Epoch!=epoch)return new ReceiptScan([],null);
        var found=groups.Values.Select(group=>{
            // Rollback can make an older exact variant current again. Any verified supported
            // signature in this slot counts, even when a more recent variant is stale.
            string newest=group.Latest.Signature;
            string preferred=group.Supported.Contains(newest)?newest:group.Supported.FirstOrDefault()??newest;
            return new FitReceipt(group.Latest.Slot,preferred){SupportedFormat=group.Supported.Count!=0,
                OtherSignatures=group.Supported.Where(sig=>sig!=preferred).ToArray(),Recent=group.Recent.ToArray()};
        }).ToArray();
        return new ReceiptScan(found,busy);
    }
    public bool Write(string key,FitOutput result,int expected,long epoch,CancellationToken token,FitReceipt? receipt=null){
        if(expected<=0||24L*expected+128>Array.MaxLength||!result.ValidFor(expected))return false;
        return Commit(key,receipt?.Slot,epoch,token,MeshLimit(expected),file=>Decode(file,key,expected,epoch)!=null,()=>{
            using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
            w.Write(Version);w.Write(epoch);w.Write(key);w.Write(expected);
            w.Write(receipt==null?"":JsonSerializer.Serialize(receipt.Slot));w.Write(receipt?.Signature??"");w.Write(History());
            foreach(var v in result.Positions.Concat(result.Normals)){w.Write(v.X);w.Write(v.Y);w.Write(v.Z);}
            w.Flush();return stream.ToArray();
        });
    }
    static byte[]? Unwrap(byte[]? file,string key,long epoch){
        if(file==null)return null;
        try{
            using var r=Reader(file);
            if(r.ReadInt32()!=SheetPayloadVersion||r.ReadInt64()!=epoch||r.ReadString()!=key)return null;
            r.ReadInt32();r.ReadString();r.ReadString();r.ReadString();
            var body=file.AsSpan(32+(int)r.BaseStream.Position);
            var data=new byte[32+body.Length];
            SHA256.HashData(body,data.AsSpan(0,32));
            body.CopyTo(data.AsSpan(32));return data;
        }catch(Exception e) when(StorageError(e)||e is ArgumentException){return null;}
    }
    public byte[]? ReadSheet(string key,long epoch,FitSlot? slot=null)=>ReadSheet(key,epoch,slot,0);
    public byte[]? ReadSheet(string key,long epoch,FitSlot? slot,int expected)=>
        Locked(()=>CurrentEpoch()==epoch?ReadEntry(key,slot,MeshLimit(expected),file=>Unwrap(file,key,epoch)):null);
    public bool WriteSheet(string key,long epoch,Func<byte[],bool> valid,Func<byte[]> encode,FitReceipt? receipt=null)=>
        WriteSheet(key,epoch,valid,encode,receipt,0);
    public bool WriteSheet(string key,long epoch,Func<byte[],bool> valid,Func<byte[]> encode,FitReceipt? receipt,int expected){
        return Commit(key,receipt?.Slot,epoch,CancellationToken.None,MeshLimit(expected),file=>{
            var raw=Unwrap(file,key,epoch);
            return raw!=null&&valid(raw);
        },()=>{
            var data=encode();
            using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
            w.Write(SheetPayloadVersion);w.Write(epoch);w.Write(key);w.Write(0);
            w.Write(receipt==null?"":JsonSerializer.Serialize(receipt.Slot));w.Write(receipt?.Signature??"");w.Write(History());w.Write(data);
            w.Flush();return stream.ToArray();
        });
    }
    bool Commit(string key,FitSlot? slot,long epoch,CancellationToken token,long limit,Func<byte[]?,bool> valid,Func<byte[]> encode){
        try{
            return Locked(()=>{
                token.ThrowIfCancellationRequested();
                if(CurrentEpoch()!=epoch)throw new OperationCanceledException("Fit cache was cleared");
                var path=Entry(key,slot);
                if(valid(Verified(path,limit)) || slot!=null && valid(Verified(Entry(key,slot,true),limit)))return true;
                if(Paused())return false;
                var data=encode();
                if(data.LongLength+32>limit){Backoff();return false;}
                if(cap!=long.MaxValue){
                    var entries=Entries().Take(MaxEntries+1).ToArray();
                    var target=new FileInfo(path);
                    long replaced=target.Exists?target.Length:0;
                    if(entries.Length>MaxEntries || entries.Length==MaxEntries&&!target.Exists ||
                        entries.Sum(f=>f.Length)-replaced+data.Length+32>cap){Backoff();return false;}
                }
                Atomic(path,file=>FitDiskBridge.Seal(file,data),token);
                Commits++;
                return true;
            });
        }catch(Exception e) when(StorageError(e)){Backoff();return false;}
    }
    bool Paused(){
        if(Stopwatch.GetTimestamp()>=Interlocked.Read(ref pauseUntil))return false;
        Interlocked.Increment(ref Suppressed);return true;
    }
    void Backoff(){
        Interlocked.Increment(ref Failures);
        Interlocked.Exchange(ref pauseUntil,Stopwatch.GetTimestamp()+30*Stopwatch.Frequency);
    }
    public int Clear()=>Clear(CancellationToken.None);
    internal int Clear(CancellationToken token)=>Locked(()=>{
        token.ThrowIfCancellationRequested();
        // Explicit clear must work after loss/corruption of the marker. Incrementing a missing
        // marker from 0 to 1 can revive an outstanding writer from a former generation 1.
        long previous;
        try{previous=ReadContactEpoch();}
        catch(Exception error) when(error is FormatException or OverflowException or InvalidDataException){previous=-1;}
        Span<byte> nonce=stackalloc byte[8];
        long next;
        do{
            RandomNumberGenerator.Fill(nonce);
            next=(BitConverter.ToInt64(nonce)&long.MaxValue) | (1L<<62);
        }while(next==previous);
        StopContactReadAhead();
        try {Atomic(epochPath,f=>f.Write(Encoding.UTF8.GetBytes(next.ToString(CultureInfo.InvariantCulture))),token);}
        finally {
            // A reader can start during marker replacement. Its completion cannot enter the next generation.
            StopContactReadAhead();
        }
        EpochCommits++;Interlocked.Exchange(ref pauseUntil,0);int count=0;
        int remaining=0;
        Exception? firstFailure=null;
        foreach(var file in Entries().Concat(ExtraClearEntries())){
            try { File.Delete(file.FullName); count++; }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){
                remaining++;
                firstFailure??=e;
            }
        }
        if(firstFailure!=null)throw new PartialClearException(count,remaining,firstFailure);
        return count;
    });
    public IReadOnlyList<OutfitKey> ReadRecent(){
        OutfitKey[] session;lock(historyLock)session=encountered.ToArray();
        return session.Concat(ReadReceipts().SelectMany(r=>r.Recent)).Concat(Locked(Recent)).Distinct().Take(64).ToArray();
    }
    IReadOnlyList<OutfitKey> Recent(){
        var path=Path.Combine(root,"seen.json");NoLink(path);
        if(!File.Exists(path)||new FileInfo(path).Length>64*1024)return Array.Empty<OutfitKey>();
        try{return (JsonSerializer.Deserialize<OutfitKey[]>(File.ReadAllBytes(path))??[]).Where(ValidOutfit).Distinct().Take(64).ToArray();}
        catch(JsonException){return Array.Empty<OutfitKey>();}
    }
    public void Remember(OutfitKey key){
        if(!ValidOutfit(key))return;
        lock(historyLock){
            if(encountered.Contains(key))return;
            encountered.Insert(0,key);
            if(encountered.Count>64)encountered.RemoveAt(64);
        }
    }
    static bool ValidOutfit(OutfitKey key){
        static bool Name(string n)=>n.Length is >0 and <=100&&n.All(c=>char.IsAsciiLetterOrDigit(c)||c is '_' or '-' or '.');
        if(key.Shape==null||key.OrderedDefs==null||!Name(key.Shape)||key.OrderedDefs.Length>1200)return false;
        var defs=key.OrderedDefs.Split('\n');
        return defs.Length is >=1 and <=12&&defs.All(Name);
    }
    static ImmutableArray<Vector3> Vectors(BinaryReader r,int n){
        var v=ImmutableArray.CreateBuilder<Vector3>(n);
        for(int i=0;i<n;i++)v.Add(new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
        return v.MoveToImmutable();
    }
    static void NoLink(string path)=>FitDiskBridge.NoLink(path);
    void Atomic(string path,Action<FileStream> write,CancellationToken token)=>
        FitDiskBridge.Atomic(root,path,write,token,()=>DirectoryCreates++,()=>OpenAttempts++,
            ()=>{WriteOpens++;TempCreates++;},count=>WrittenBytes+=count,()=>PublishAttempts++);
    T Locked<T>(Func<T> action)=>FitDiskBridge.Locked(root,mutexName,action);
}
