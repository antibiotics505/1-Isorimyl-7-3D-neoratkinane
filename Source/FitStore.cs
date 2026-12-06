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
public sealed class FitStore {
    const int Version=5, SheetPayloadVersion=15, PerEntry=4*1024*1024, MaxEntries=512;
    readonly string root,epochPath,mutexName;
    readonly long cap;
    long pauseUntil;
    readonly object historyLock=new();
    readonly List<OutfitKey> encountered=new();
    string History(){lock(historyLock)return JsonSerializer.Serialize(encountered.Take(12));}
    public long OpenAttempts,PublishAttempts,WriteOpens,WrittenBytes,TempCreates,Commits,HistoryCommits,EpochCommits,DirectoryCreates,Failures,Suppressed;
    public FitStore(string saveDataRoot,long capacity=48*1024*1024) {
        root=Path.GetFullPath(Path.Combine(saveDataRoot,"ClothingFitCache59"));
        epochPath=Path.Combine(root,"epoch");
        cap=Math.Clamp(capacity,0,48*1024*1024);
        mutexName=FitDiskBridge.MutexName(root,"RatkinFit59_");
    }
    public long Epoch=>Locked(CurrentEpoch);
    long CurrentEpoch(){
        NoLink(epochPath);
        return File.Exists(epochPath)?long.Parse(File.ReadAllText(epochPath),CultureInfo.InvariantCulture):0;
    }
    static bool KeyValid(string key)=>key.Length==64&&key.All(c=>char.IsAsciiDigit(c)||c>='A'&&c<='F');
    string Entry(string key,FitSlot? slot=null){
        if(!KeyValid(key))throw new InvalidDataException("Invalid cache key");
        var path=Path.Combine(root,(slot==null?key:"ref-"+slot.Id)+".fit");
        NoLink(path);return path;
    }
    static bool OwnName(string name)=>KeyValid(name)||name.StartsWith("ref-",StringComparison.Ordinal)&&KeyValid(name.Substring(4));
    IEnumerable<FileInfo> Entries()=>Directory.Exists(root)?new DirectoryInfo(root).EnumerateFiles("*.fit").Where(f=>
        OwnName(Path.GetFileNameWithoutExtension(f.Name))&&(f.Attributes&FileAttributes.ReparsePoint)==0):Enumerable.Empty<FileInfo>();
    static byte[]? Verified(string path)=>FitDiskBridge.Verified(path);
    static bool ValidDigest(Stream file)=>FitDiskBridge.ValidDigest(file);
    static BinaryReader Reader(byte[] file)=>new(new MemoryStream(file,32,file.Length-32,false));
    static bool StorageError(Exception e)=>e is IOException or UnauthorizedAccessException or FormatException or System.Security.SecurityException;
    public FitOutput? Read(string key,int expected,long epoch,FitSlot? slot=null)=>Locked(()=>
        CurrentEpoch()==epoch?Decode(Verified(Entry(key,slot)),key,expected,epoch):null);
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

    internal ReceiptScan ScanReceipts(IReadOnlyList<string>? retryFiles)=>Locked(()=>{
        var found=new List<FitReceipt>();
        List<string>? busy=null;
        long epoch=CurrentEpoch();
        var entries=retryFiles==null
            ? Entries().Where(f=>f.Name.StartsWith("ref-",StringComparison.Ordinal)).Take(MaxEntries)
            : retryFiles.Select(name=>new FileInfo(Path.Combine(root,name)));
        foreach(var entry in entries){
            try{
                if(retryFiles!=null && (!entry.Exists || (entry.Attributes&FileAttributes.ReparsePoint)!=0))continue;
                if(entry.Length<100||entry.Length>PerEntry)continue;
                using var file=File.OpenRead(entry.FullName);
                if(!ValidDigest(file))continue;
                file.Position=32;
                using var r=new BinaryReader(file);
                // The stamped slot header stays readable across payload revisions. Decode still requires the current payload version.
                int format=r.ReadInt32();if(format<=0||r.ReadInt64()!=epoch)continue;
                r.ReadString();r.ReadInt32();
                var slot=JsonSerializer.Deserialize<FitSlot>(r.ReadString());var sig=r.ReadString();var history=r.ReadString();
                if(slot!=null&&slot.Id==entry.Name.Substring(4,64)&&ValidOutfit(slot.Outfit)&&KeyValid(sig))found.Add(new(slot,sig){SupportedFormat=format==Version||format==SheetPayloadVersion,Recent=(JsonSerializer.Deserialize<OutfitKey[]>(history)??[]).Where(ValidOutfit).Take(12).ToArray()});
            }catch(IOException e) when(e.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021)){
                // Windows sharing/lock violations can clear without a new cache commit.
                (busy??=new()).Add(entry.Name);
            }catch(Exception e) when(StorageError(e)||e is JsonException or ArgumentException){}
        }
        return new ReceiptScan(found,busy);
    });
    public bool Write(string key,FitOutput result,int expected,long epoch,CancellationToken token,FitReceipt? receipt=null){
        if(expected<=0||24L*expected+128>PerEntry||!result.ValidFor(expected))return false;
        return Commit(key,receipt?.Slot,epoch,token,file=>Decode(file,key,expected,epoch)!=null,()=>{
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
            var data=r.ReadBytes((int)(r.BaseStream.Length-r.BaseStream.Position));
            return SHA256.HashData(data).Concat(data).ToArray();
        }catch(Exception e) when(StorageError(e)||e is ArgumentException){return null;}
    }
    public byte[]? ReadSheet(string key,long epoch,FitSlot? slot=null)=>Locked(()=>CurrentEpoch()==epoch?Unwrap(Verified(Entry(key,slot)),key,epoch):null);
    public bool WriteSheet(string key,long epoch,Func<byte[],bool> valid,Func<byte[]> encode,FitReceipt? receipt=null){
        return Commit(key,receipt?.Slot,epoch,CancellationToken.None,file=>{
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
    bool Commit(string key,FitSlot? slot,long epoch,CancellationToken token,Func<byte[]?,bool> valid,Func<byte[]> encode){
        try{
            return Locked(()=>{
                token.ThrowIfCancellationRequested();
                if(CurrentEpoch()!=epoch)throw new OperationCanceledException("Fit cache was cleared");
                var path=Entry(key,slot);
                if(valid(Verified(path)))return true;
                if(Paused())return false;
                var entries=Entries().Take(MaxEntries+1).ToArray();
                var target=new FileInfo(path);
                long replacedBytes=target.Exists?target.Length:0;
                var data=encode();
                if(data.Length+32>PerEntry||entries.Length>MaxEntries||entries.Length==MaxEntries&&!target.Exists||
                    entries.Sum(f=>f.Length) - replacedBytes + data.Length+32>cap){Backoff();return false;}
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
        long next=checked(CurrentEpoch()+1);
        Atomic(epochPath,f=>f.Write(Encoding.UTF8.GetBytes(next.ToString(CultureInfo.InvariantCulture))),token);
        EpochCommits++;Interlocked.Exchange(ref pauseUntil,0);int count=0;
        int remaining=0;
        Exception? firstFailure=null;
        foreach(var file in Entries()){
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
