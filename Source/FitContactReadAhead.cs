#nullable enable
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace RatkinFacePlaybackTest.ClothingCache;

public sealed partial class FitStore {
    // A recipe only orders reads. Rendering always looks up its own exact numeric key.
    readonly record struct ContactAddress(string Key,int Count,bool Lining,bool Final=false);
    internal Action<string,long>? AdmitFinalHint;
    internal const string FinalHintPrefix="final-outfit-v1/";
    static string HintFile(string names)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(names)))+".fit-hints";
    static bool HintFileName(FileInfo file)=>file.Extension==".fit-hints" && KeyValid(Path.GetFileNameWithoutExtension(file.Name))
        && (file.Attributes&FileAttributes.ReparsePoint)==0;
    string HintPath(string names){
        string path=Path.Combine(root,HintFile(names));NoLink(path);return path;
    }
    // Fixed-size entries. A partial last entry after interruption is never used.
    const int HintBytes=37;
    IEnumerable<ContactAddress> Addresses(string names,long epoch,CancellationToken token=default,int latest=0){
        string path=HintPath(names);
        if(!File.Exists(path))yield break;
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        byte[] header=new byte[8];
        if(file.Length<8)yield break;
        file.ReadExactly(header);
        if(BinaryPrimitives.ReadInt64LittleEndian(header)!=epoch)yield break;
        if(latest>0){
            long records=(file.Length-8)/HintBytes;
            if(records>latest)file.Position=8+(records-latest)*HintBytes;
        }
        byte[] row=new byte[HintBytes];
        while(file.Length-file.Position>=HintBytes){
            token.ThrowIfCancellationRequested();
            file.ReadExactly(row);
            if(row[0]>2)continue;
            var address=new ContactAddress(Convert.ToHexString(row,5,32),BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(1,4)),row[0]==1,row[0]==2);
            if(address.Final?address.Count==0:ContactSize(address.Key,address.Count,address.Lining))yield return address;
        }
    }
    internal void RememberContactHint(OutfitKey outfit,string key,int count,bool lining,long epoch,CancellationToken token){
        if(epoch<0||!ContactSize(key,count,lining))return;
        RememberHint(outfit.OrderedDefs,new(key,count,lining),epoch,null,token);
    }

    internal void RememberFinalHint(string names,string key,long generation,CancellationToken token){
        if(!KeyValid(key)||generation!=ContactGeneration)return;
        try{
            long epoch=ReadContactEpoch();
            if(epoch>=0)RememberHint(names,new(key,0,false,true),epoch,generation,token);
        }catch(Exception e) when(StorageError(e)||e is InvalidDataException or OverflowException){}
    }

    void RememberHint(string names,ContactAddress wanted,long epoch,long? generation,CancellationToken token){
        try{
            Locked(()=>{
                token.ThrowIfCancellationRequested();
                if(generation.HasValue?(generation!=ContactGeneration||ReadContactEpoch()!=epoch):CurrentEpoch()!=epoch)return false;
                if(Addresses(names,epoch,token).Contains(wanted))return true;
                string path=HintPath(names);
                using var file=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read|FileShare.Delete);
                Span<byte> header=stackalloc byte[8];
                if(file.Length>=8)file.ReadExactly(header);
                if(file.Length<8 || BinaryPrimitives.ReadInt64LittleEndian(header)!=epoch){
                    file.SetLength(0);file.Position=0;
                    BinaryPrimitives.WriteInt64LittleEndian(header,epoch);
                    file.Write(header);
                }
                long boundary=8+(file.Length-8)/HintBytes*HintBytes;
                file.Position=boundary;
                Span<byte> row=stackalloc byte[HintBytes];
                row[0]=wanted.Final?(byte)2:wanted.Lining?(byte)1:(byte)0;
                BinaryPrimitives.WriteInt32LittleEndian(row[1..],wanted.Count);
                Convert.FromHexString(wanted.Key).CopyTo(row[5..]);
                token.ThrowIfCancellationRequested();
                file.Write(row);
                return true;
            });
        }catch(Exception e) when(StorageError(e)||e is InvalidDataException or OverflowException){}
    }
    IEnumerable<ContactAddress> StartupAddresses(){
        NoLink(root);
        if(!Directory.Exists(root))yield break;
        var dir=new DirectoryInfo(root);
        foreach(bool lining in new[]{false,true}){
            foreach(var file in dir.EnumerateFiles(lining?"*.lining":"*.strap")){
                if((file.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                string key=Path.GetFileNameWithoutExtension(file.Name);
                if(!KeyValid(key))continue;
                int count;
                try{
                    using var f=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                    if(f.Length<ContactDigest+ContactHeader)continue;
                    f.Position=ContactDigest+13;
                    using var r=new BinaryReader(f);
                    count=r.ReadInt32();
                }catch(Exception e) when(StorageError(e)){continue;}
                if(ContactSize(key,count,lining))yield return new(key,count,lining);
            }
        }
    }
    // Bounded process-local residency, independent of disk coverage and menu progress.
    sealed class ReadAhead(FitStore store,long budget,int maxRecords){
        internal sealed record Entry(byte[] Bytes,long Epoch);
        internal readonly ConcurrentDictionary<ContactAddress,Entry> Ready=new();
        readonly long generation=store.ContactGeneration;
        readonly Queue<ContactAddress> insertionOrder=new();
        readonly object queueLock=new();
        readonly Queue<string> requested=new();
        readonly HashSet<string> queued=new(StringComparer.Ordinal);
        const int MaxRequests=256;
        bool running,started;
        volatile bool stopped,skipScan;
        internal void StopScan()=>skipScan=true;
        long used;
        internal void Start(string? names){
            lock(queueLock){
                if(stopped)return;
                if(names!=null && !queued.Contains(names)){
                    if(requested.Count==MaxRequests)queued.Remove(requested.Dequeue());
                    queued.Add(names);requested.Enqueue(names);
                }
                if(running || started&&requested.Count==0)return;
                running=true;
                _=Task.Run(Run);
            }
        }
        internal void Stop(){lock(queueLock){stopped=true;requested.Clear();queued.Clear();}}
        void Admit(ContactAddress address,bool priority){
            if(stopped||Ready.ContainsKey(address))return;
            if(address.Final){
                if(priority&&generation==store.ContactGeneration)store.AdmitFinalHint?.Invoke(address.Key,generation);
                return;
            }
            long size=(long)Stride(address.Lining)*address.Count;
            // A large identity record is tiny on disk; the renderer can still use its normal reader.
            if(size>budget || !priority&&(Ready.Count>=maxRecords||used+size>budget))return;
            var bytes=store.ReadContact(address.Key,address.Count,out var epoch,address.Lining);
            if(bytes==null||stopped)return;
            var cost=bytes.LongLength+128;
            if(cost>budget)return;
            while(used+cost>budget||Ready.Count>=maxRecords){
                if(!priority || !insertionOrder.TryDequeue(out var oldest))return;
                if(Ready.TryRemove(oldest,out var old))used-=old.Bytes.LongLength+128;
            }
            if(Ready.TryAdd(address,new(bytes,epoch))){
                insertionOrder.Enqueue(address);
                used+=cost;
            }
        }
        void Run(){
            var priorPriority=Thread.CurrentThread.Priority;
            IEnumerator<ContactAddress>? scan=null;
            try{
                if(priorPriority>ThreadPriority.BelowNormal)Thread.CurrentThread.Priority=ThreadPriority.BelowNormal;
                if(!started){started=true;scan=store.StartupAddresses().GetEnumerator();}
                while(!stopped){
                    string? focus;
                    lock(queueLock){requested.TryDequeue(out focus);}
                    try{
                        if(focus!=null){
                            long e=store.ReadContactEpoch();
                            int latest=focus.StartsWith(FinalHintPrefix,StringComparison.Ordinal)?8:0;
                            foreach(var a in store.Addresses(focus,e,latest:latest)){if(stopped)break;Admit(a,true);}
                        }else{
                            if(skipScan||scan==null||used>=budget||Ready.Count>=maxRecords||!scan.MoveNext())break;
                            Admit(scan.Current,false);
                        }
                    }catch(Exception e) when(StorageError(e)||e is InvalidDataException or OverflowException){
                        if(focus==null)break;
                    }finally{if(focus!=null)lock(queueLock)queued.Remove(focus);}
                }
            }finally{
                if(Thread.CurrentThread.Priority!=priorPriority)Thread.CurrentThread.Priority=priorPriority;
                scan?.Dispose();
                lock(queueLock){
                    running=false;
                    if(!stopped&&requested.Count>0){running=true;_=Task.Run(Run);}
                }
            }
        }
    }
    ReadAhead? readAhead;
    long residentReads,contactGeneration;
    internal long ContactGeneration=>Interlocked.Read(ref contactGeneration);
    internal long ResidentContactReads=>Interlocked.Read(ref residentReads);
    internal void StartContactReadAhead(long budget=96L*1024*1024,int maxRecords=8192,bool scan=true){
        var next=new ReadAhead(this,budget,maxRecords);
        var active=Interlocked.CompareExchange(ref readAhead,next,null)??next;
        if(!scan)active.StopScan();
        active.Start(null);
    }
    internal void HintContacts(OutfitKey outfit){
        if(Volatile.Read(ref readAhead)==null)StartContactReadAhead(scan:false);
        Volatile.Read(ref readAhead)?.Start(outfit.OrderedDefs);
    }
    internal void StopContactScan()=>Volatile.Read(ref readAhead)?.StopScan();
    internal void StopContactReadAhead(){
        Interlocked.Increment(ref contactGeneration);
        Interlocked.Exchange(ref readAhead,null)?.Stop();
        Interlocked.Exchange(ref recentBody,null);
    }
    internal byte[]? ReadResidentContact(string key,int count,out long epoch,bool positionsOnly=false){
        var active=Volatile.Read(ref readAhead);
        if(active!=null&&active.Ready.TryGetValue(new(key,count,positionsOnly),out var entry) &&
            ReferenceEquals(active,Volatile.Read(ref readAhead))){
            epoch=entry.Epoch;
            Interlocked.Increment(ref residentReads);
            return entry.Bytes;
        }
        epoch=-1;
        return null;
    }
    // Only last-chance drawing fills these eight slots (at most 16 MiB). Equal inputs on
    // independent pawns can reuse the checked bytes without waiting on the background reader.
    sealed record DrawBody(string Key,int Count,long Generation,byte[] Bytes);
    DrawBody?[]? recentBody;
    int drawSlot;
    internal byte[]? RecentBodyAtDraw(string contact,string linedKey,int count,out bool lined){
        lined=false;
        var ring=Volatile.Read(ref recentBody);
        if(ring==null)return null;
        long generation=ContactGeneration;
        for(int i=0;i<ring.Length;i++){
            var hit=Volatile.Read(ref ring[i]);
            if(hit==null||hit.Count!=count||hit.Generation!=generation)continue;
            if(hit.Key!=contact&&hit.Key!=linedKey)continue;
            if(ContactGeneration!=generation)return null;
            lined=hit.Key==linedKey;
            return hit.Bytes;
        }
        return null;
    }
    internal byte[]? ReadBodyAtDraw(string contact,string linedKey,int count,out bool lined){
        lined=false;
        long generation=ContactGeneration;
        // A prior panel-only installation has no body file. Probe the owned paths first;
        // only an actual file warrants the two epoch opens, decompression and digest check.
        byte[]? ReadExisting(string key)=>File.Exists(ContactPath(key,false))?ReadContact(key,count,out _):null;
        try{
            var bytes=ReadExisting(contact);
            if(bytes==null){lined=true;bytes=ReadExisting(linedKey);}
            if(bytes==null||ContactGeneration!=generation)return null;
            if(bytes.Length<=2*1024*1024){
                var ring=Volatile.Read(ref recentBody);
                if(ring==null){
                    var initial=new DrawBody?[8];
                    ring=Interlocked.CompareExchange(ref recentBody,initial,null)??initial;
                }
                int slot=Interlocked.Increment(ref drawSlot)&7;
                Volatile.Write(ref ring[slot],new(lined?linedKey:contact,count,generation,bytes));
            }
            return bytes;
        }catch(Exception e) when(StorageError(e)||e is InvalidDataException or OverflowException){return null;}
    }
    internal byte[]? ReadRuntimeContact(string key,int count,out long epoch,bool positionsOnly=false)=>
        ReadResidentContact(key,count,out epoch,positionsOnly)??ReadContact(key,count,out epoch,positionsOnly);
}
