#nullable enable
using System.Buffers.Binary;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using SharedFigureRuntime.Contracts;
using ImportRow = (string? SlotId,string Key,int Format,byte[] Data,byte[]? Receipt,byte[]? History);

namespace RatkinFacePlaybackTest.ClothingCache;

public sealed partial class FitStore {
    readonly string legacyRoot,legacyMutex;
    readonly object migrationGate=new();
    volatile bool legacyRetired;
    Task? migration;
    CancellationTokenSource? activeMigration;
    bool migrationRequested;
    long lastLiveRead=-32;
    internal bool MigrationComplete=>legacyRetired;

    // Bounds a transient work unit, including staging and cancellation latency. An old
    // V1 file is itself limited by the V1 verifier. There is no limit on migrated rows.
    const int MigrationRows=8, MigrationBytes=512*1024;
    delegate int ImportGroup(FitCacheDatabaseV2 db,IReadOnlyList<ImportRow> rows,long epoch,
        Func<byte[]?,byte[]?>? history,CancellationToken token);
    static readonly ImportGroup? importGroup=BindImport("ImportBatch");
    delegate int GeometryImport(FitCacheDatabaseV2 db,IReadOnlyList<ImportRow> rows,long epoch,
        Func<byte[]?,byte[]?>? history,CancellationToken token,bool compactHistory);
    static class BackgroundGeometryImport {
        static BackgroundGeometryImport() { }
        internal static readonly ImportGroup? Writer=BindGeometryImport();
    }
    static ImportGroup? BindGeometryImport(){
        var raw=typeof(FitCacheDatabaseV2).GetMethod("ImportGeometryBatch",
            [typeof(IReadOnlyList<ImportRow>),typeof(long),typeof(Func<byte[],byte[]>),typeof(CancellationToken),typeof(bool)])
            ?.CreateDelegate<GeometryImport>();
        return raw==null?null:(db,rows,epoch,history,token)=>raw(db,rows,epoch,history,token,true);
    }
    static ImportGroup? BindImport(string name)=>typeof(FitCacheDatabaseV2).GetMethod(name,
        BindingFlags.Instance|BindingFlags.Public,null,
        [typeof(IReadOnlyList<ImportRow>),typeof(long),typeof(Func<byte[],byte[]>),typeof(CancellationToken)],null)
        ?.CreateDelegate<ImportGroup>();

    static bool Linked(string path){
        try{return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}
        catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
    }
    bool LegacyExists(){
        if(legacyRetired)return false;
        for(var path=new DirectoryInfo(legacyRoot);path!=null;path=path.Parent)
            if(Linked(path.FullName)){legacyRetired=true;return false;}
        try{
            if((File.GetAttributes(legacyRoot)&FileAttributes.Directory)!=0)return true;
            legacyRetired=true; // An unrelated file at the old directory path is not ours.
            return false;
        }
        catch(FileNotFoundException){legacyRetired=true;return false;}
        catch(DirectoryNotFoundException){legacyRetired=true;return false;}
    }

    internal Task StartMigration(){
        lock(migrationGate){
            if(legacyRetired)return Task.CompletedTask;
            migrationRequested=true;
            if(migration==null||migration.IsCompleted)migration=Task.Run(RunMigration);
            return migration;
        }
    }

    internal void PauseMigration(){
        lock(migrationGate){
            migrationRequested=false;
            activeMigration?.Cancel();
        }
    }

    async Task RunMigration(){
        int delay=1;
        while(true){
            CancellationTokenSource active;
            lock(migrationGate){
                if(!migrationRequested||legacyRetired){migration=null;return;}
                activeMigration=active=new CancellationTokenSource();
            }
            try{
                // Give the first visible request a turn before starting archive I/O.
                // This delay and all subsequent yields hold no lock or transaction.
                await Task.Delay(16,active.Token).ConfigureAwait(false);
                foreach(var _ in ImportGroups(active.Token,background:true)){
                    // A runtime publisher gets the next writer opportunity. No legacy
                    // mutex, read transaction or staging buffer survives the delay.
                    if(Environment.TickCount64-Volatile.Read(ref lastLiveRead)<16||Writer.Snapshot().PendingCount!=0)
                        await Task.Delay(8,active.Token).ConfigureAwait(false);
                    else await Task.Yield();
                    delay=1;
                }
            }catch(OperationCanceledException) when(active.IsCancellationRequested){}
            catch(Exception e) when(StorageError(e)){
                Interlocked.Increment(ref Failures);
                try{await Task.Delay(TimeSpan.FromSeconds(delay),active.Token).ConfigureAwait(false);}
                catch(OperationCanceledException) when(active.IsCancellationRequested){}
                delay=Math.Min(delay*2,300);
            }finally{
                lock(migrationGate){activeMigration=null;active.Dispose();}
            }
        }
    }

    static bool OwnLegacyName(string stem)=>KeyValid(stem)||
        stem.StartsWith("ref-",StringComparison.Ordinal)&&KeyValid(stem.Substring(4));
    T LegacyLock<T>(Func<T> f)=>FitCacheStorageV1.Locked(legacyRoot,legacyMutex,f);
    string LegacyFile(string name){
        string path=Path.Combine(legacyRoot,name);
        FitCacheStorageV1.NoLink(path);
        return path;
    }
    sealed class UnknownLegacyEpoch(Exception? cause=null):IOException("Cannot verify legacy fit generation",cause);
    long LegacyEpoch(){
        var path=Path.Combine(legacyRoot,"epoch");
        try{
            FileAttributes attributes;
            try{attributes=File.GetAttributes(path);}
            catch(FileNotFoundException){return 0;} // V1 genesis has no epoch file.
            if((attributes&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Device))==0&&
                new FileInfo(path).Length is >0 and <=32&&long.TryParse(File.ReadAllText(path),NumberStyles.Integer,
                    CultureInfo.InvariantCulture,out var value)&&value>=0)return value;
        }catch(Exception e) when(StorageError(e)){throw new UnknownLegacyEpoch(e);}
        // Only a durable V2 clear authorizes retiring all V1 generations.
        throw new UnknownLegacyEpoch();
    }

    // Synchronous public receipt/history APIs finish the import. Startup uses the
    // same restartable work units and yields between them.
    internal void MigrateLegacy(){
        try{MigrateLegacy(CancellationToken.None);}
        catch(UnknownLegacyEpoch){Interlocked.Increment(ref Failures);} // Committed V2 receipts remain available.
    }
    void MigrateLegacy(CancellationToken token){foreach(var _ in ImportGroups(token)){}}

    sealed class Errors {
        internal int Count;
        internal Exception? First;
        internal void Add(Exception e){Count++;First??=e;}
        internal void ThrowIfAny(){
            if(First!=null)throw new PartialClearException(0,Count,First);
        }
    }

    IEnumerable<int> ImportGroups(CancellationToken token,bool background=false){
        token.ThrowIfCancellationRequested();
        if(!LegacyExists())yield break;
        var errors=new Errors();
        // Hold a streaming cursor, not the V1 mutex, between groups. A final locked
        // pass detects files added behind the enumeration cursor by another process.
        using(var files=LegacyLock(()=>Directory.Exists(legacyRoot)?
                Directory.EnumerateFiles(legacyRoot,"*.fit").GetEnumerator():Enumerable.Empty<string>().GetEnumerator())){
            bool more=true;
            while(more){
                token.ThrowIfCancellationRequested();
                LegacyLock(()=>{
                    token.ThrowIfCancellationRequested();
                    if(!Directory.Exists(legacyRoot)){more=false;return false;}
                    ImportBatch(files,token,errors,background,out more);
                    return true;
                });
                yield return 0;
            }
        }
        errors.ThrowIfAny();
        LegacyLock(()=>{
            token.ThrowIfCancellationRequested();
            if(!Directory.Exists(legacyRoot)){legacyRetired=true;return true;}
            foreach(var file in Directory.EnumerateFiles(legacyRoot,"*.fit")){
                token.ThrowIfCancellationRequested();
                if(OwnLegacyName(Path.GetFileNameWithoutExtension(file))&&!Linked(file))
                    throw new IOException("Legacy fit migration requires another pass");
            }
            bool importHints=database.Epoch==0;
            if(importHints)LegacyEpoch(); // Also guard stores containing metadata only.
            string seen=Path.Combine(legacyRoot,"seen.json");
            if(!Linked(seen)&&File.Exists(seen)){
                if(importHints&&new FileInfo(seen).Length<=64*1024){
                    var history=HistoryMerge(DecodeRecent(File.ReadAllBytes(seen)));
                    if(history!=null){
                        try{database.MergeRecent(history,0,token);}
                        catch(OperationCanceledException) when(!token.IsCancellationRequested&&database.Epoch!=0){}
                    }
                }
                RetireLegacyFile(seen,token);
            }
            foreach(string name in new[]{"write.pending","epoch"}){
                string file=Path.Combine(legacyRoot,name);
                if(!Linked(file))RetireLegacyFile(file,token);
            }
            if(!Directory.EnumerateFileSystemEntries(legacyRoot).Any())Directory.Delete(legacyRoot);
            legacyRetired=true;
            return true;
        });
    }

    sealed class LegacyBatch(bool background=false) {
        // Only the asynchronous bulk importer has a CPU budget for alternative geometry encodings.
        internal readonly bool Raw=background&&BackgroundGeometryImport.Writer!=null;
        internal ImportGroup? Writer=>Raw?BackgroundGeometryImport.Writer:importGroup;
        internal readonly List<string> Retire=new(MigrationRows);
        internal readonly List<ImportRow> Rows=new(MigrationRows);
        internal readonly List<OutfitKey> Hints=new();
        internal int Bytes;
    }

    void ImportBatch(IEnumerator<string> files,CancellationToken token,Errors errors,bool background,out bool more){
        more=true;
        long epoch=database.Epoch;
        long generation=epoch==0?LegacyEpoch():-1;
        var batch=new LegacyBatch(background);
        for(int i=0;i<MigrationRows&&batch.Bytes<MigrationBytes;i++){
            token.ThrowIfCancellationRequested();
            if(!files.MoveNext()){more=false;break;}
            var stem=Path.GetFileNameWithoutExtension(files.Current);
            if(!OwnLegacyName(stem)||Linked(files.Current))continue;
            try{PrepareLegacyRow(stem,generation,batch,token);}
            catch(Exception e) when(StorageError(e)){errors.Add(e);}
        }
        PublishLegacy(batch,token,errors);
    }

    bool HasLegacyFile(string stem){
        try{
            var attributes=File.GetAttributes(Path.Combine(legacyRoot,stem+".fit"));
            if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked legacy fit file");
            return (attributes&FileAttributes.Directory)==0;
        }catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
    }

    // A negative probe needs no V1 mutex. A positive probe is only a hint. All
    // digest, epoch, publication and retirement decisions are repeated under it.
    void ImportOne(string stem){
        if(!OwnLegacyName(stem))throw new InvalidDataException("Invalid legacy fit address");
        if(!HasLegacyFile(stem))return;
        LegacyLock(()=>{
            var batch=new LegacyBatch();var errors=new Errors();
            PrepareLegacyRow(stem,database.Epoch==0?LegacyEpoch():-1,batch,CancellationToken.None);
            PublishLegacy(batch,CancellationToken.None,errors);
            errors.ThrowIfAny();
            return true;
        });
    }

    void PrepareLegacyRow(string stem,long generation,LegacyBatch batch,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var path=LegacyFile(stem+".fit");
        if(!File.Exists(path))return;
        if(generation>=0){
            var file=FitCacheStorageV1.Verified(path);
            if(file!=null){
                batch.Bytes+=file.Length;
                if(DecodeLegacy(file,stem,generation) is { } row){
                    var data=batch.Raw?row.Body:FitPayloadCodecV2.Pack(row.Body,null).Data;
                    batch.Rows.Add((row.Receipt?.Slot.Id,row.Key,row.Format,data,
                        row.Receipt==null?null:LegacyMetadata(row.Receipt),
                        row.Receipt==null?null:EncodeReceiptHistory(row.Recent)));
                    batch.Hints.AddRange(row.Recent);
                }
            }
        }
        batch.Retire.Add(path);
    }

    void PublishLegacy(LegacyBatch batch,CancellationToken token,Errors errors){
        if(batch.Rows.Count!=0){
            var merge=HistoryMerge(batch.Hints.Count==0?null:batch.Hints);
            try{
                int changed;
                if(batch.Writer is { } publish)changed=publish(database,batch.Rows,0,merge,token);
                else{
                    // Mixed installation with the previous V2 binary. Source files
                    // remain authoritative until every operation in the group succeeds.
                    foreach(var row in batch.Rows)
                        if(!database.WriteWithHistory(row.SlotId,row.Key,row.Format,0,row.Data,row.Receipt,
                                null,row.History,token,insertOnly:true))
                            throw new IOException("Could not publish legacy fit");
                    if(merge!=null)database.MergeRecent(merge,0,token);
                    changed=batch.Rows.Count; // Original V2 returns durability only.
                }
                Interlocked.Add(ref Commits,changed);
            }catch(OperationCanceledException) when(!token.IsCancellationRequested&&database.Epoch!=0){
                // A durable clear supersedes the entire old generation.
            }
        }
        foreach(var path in batch.Retire){
            try{RetireLegacyFile(path,token);}
            catch(Exception e) when(StorageError(e)){errors.Add(e);}
        }
    }

    static void RetireLegacyFile(string path,CancellationToken token){
        // Cancellation or process death here leaves a durable incumbent and the old
        // source file. A fresh insert-only pass verifies the incumbent before retiring.
        token.ThrowIfCancellationRequested();
        File.Delete(path);
    }

    OutfitKey[] LegacyMenuHints(){
        if(legacyRetired||!LegacyExists()||database.Epoch!=0)return [];
        var hints=LegacyLock(()=>{
            var path=LegacyFile("seen.json");
            LegacyEpoch();
            if(!File.Exists(path)||new FileInfo(path).Length>64*1024)return Array.Empty<OutfitKey>();
            return DecodeRecent(File.ReadAllBytes(path)).Take(64).ToArray();
        });
        return database.Epoch==0?hints:[];
    }

    sealed record LegacyRow(string Key,int Format,FitReceipt? Receipt,OutfitKey[] Recent,byte[] Body);
    static LegacyRow? DecodeLegacy(byte[] file,string stem,long generation){
        if(generation<0)return null;
        try{
            using var r=new BinaryReader(new MemoryStream(file,32,file.Length-32,false));
            int format=r.ReadInt32();
            if(format<=0||r.ReadInt64()!=generation)return null;
            string key=r.ReadString();
            int expected=r.ReadInt32();
            string slotJson=r.ReadString(),signature=r.ReadString(),history=r.ReadString();
            if(!KeyValid(key))return null;
            FitReceipt? receipt=null;
            if(stem.StartsWith("ref-",StringComparison.Ordinal)){
                var slot=JsonSerializer.Deserialize<FitSlot>(slotJson);
                if(slot==null||slot.Id!=stem.Substring(4)||!KeyValid(signature)||!ValidOutfit(slot.Outfit))return null;
                receipt=new(slot,signature){SupportedFormat=format is Panel or Sheet};
            }else if(key!=stem||slotJson.Length!=0)return null;
            var hints=(JsonSerializer.Deserialize<OutfitKey[]>(history)??[]).Where(ValidOutfit).Take(12).ToArray();
            var body=r.ReadBytes(checked((int)(r.BaseStream.Length-r.BaseStream.Position)));
            switch(format){
                case Panel:
                    if(expected<=0||body.LongLength!=24L*expected)return null;
                    for(int i=0;i<body.Length;i+=4)
                        if(!float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(body.AsSpan(i))))return null;
                    break;
                case Sheet: body=SheetBody(key,body);break;
                default:
                    // Retain the receipt for the "changed" notice. Unsupported geometry
                    // must remain unreachable from both live readers.
                    if(receipt==null)return null;
                    body=Array.Empty<byte>();break;
            }
            return new(key,format,receipt,hints,body);
        }catch(Exception e) when(Malformed(e)||e is IOException){return null;}
    }
}
