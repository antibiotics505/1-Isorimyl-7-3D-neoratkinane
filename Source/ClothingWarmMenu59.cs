
#nullable enable
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using RatkinFacePlaybackTest.ClothingCache;
using SharedFigureRuntime.Contracts;

namespace RatkinFacePlaybackTest;

// Registration and all catalog/plan callbacks run on the owner thread. The kernel
// is the same CPU-only implementation handed to live outfit misses.
internal interface IClothingWarmCatalog59 {
    bool Ready { get; }
    string? Signature(FitSlot slot);
    IEnumerable<Garment> DescribeLoaded(ThingDef def);
    BodyDef? BodyFor(string shape);
    IClothingWarmPlan59? Plan(OutfitKey fullOutfit);
}
internal interface IClothingWarmPlan59 {
    // Resolve the next exact item with all resolved lower inputs. Null is done.
    FitInput? Next(WorkResult? previous);
}
[StaticConstructorOnStartup]
internal static class ClothingWarmMenu59 {
    static IClothingWarmCatalog59? catalog;
    static FitWork? work;
    static FitStore? store;
    static Task<IReadOnlyList<OutfitKey>>? recent;
    static Task<IReadOnlyList<OutfitKey>>? rank;
    static Task<int>? clearing;
    static CancellationTokenSource? clearCancellation;
    static IEnumerator<ThingDef>? scan;
    static readonly List<Garment> assets=new();
    static readonly Queue<OutfitKey> shortlist=new();
    static IClothingWarmPlan59? plan;
    static string? waiting;
    static WorkResult? previous;
    static FitInput? toSubmit;
    sealed class WarmWrites {
        public readonly List<Task<FitWriteOutcome>> Pending=new();
        public bool Valid=true;
    }
    static WarmWrites? currentWrites;
    static readonly List<WarmWrites> finishing=new();
    static void ClosePlan(bool usable){
        currentWrites!.Valid&=usable;
        finishing.Add(currentWrites);currentWrites=null;
        plan=null;previous=null;toSubmit=null;
    }
    static void CountDurableOutfits(){
        for(int i=finishing.Count-1;i>=0;i--){
            var outfit=finishing[i];
            if(outfit.Pending.Any(t=>!t.IsCompleted))continue;
            processed++;
            if(outfit.Valid&&outfit.Pending.All(t=>t.IsCompletedSuccessfully&&t.Result==FitWriteOutcome.Saved))succeeded++;
            finishing.RemoveAt(i);
        }
    }

    static bool warmActive;
    static float stopAt;
    static int total, processed, succeeded;
    static string notice="";
    readonly record struct ReceiptVersion(long Writes,long Clears,bool Migrated);
    static Task<FitStore.ReceiptScan>? receiptRead;
    static string? receiptCursor;
    static bool discardReceiptRead, stale;
    static IReadOnlyList<FitReceipt>? check;
    static int nextReceipt;
    static int lastSettingsFrame=-100;
    static System.WeakReference<Game>? lastGame;
    static bool wasPlaying;
    static ReceiptVersion? scanningVersion,checkedVersion;
    static float retryReceiptsAt,resumeMigrationAt;
    static Task? migrationTask;

    static void ResetReceiptScan(){
        // An issued page may be in SQLite. Leave at most one read outstanding;
        // its outcome no longer describes the new menu/clear generation.
        discardReceiptRead=receiptRead!=null;
        checkedVersion=scanningVersion=null;receiptCursor=null;check=null;
        retryReceiptsAt=0;
    }
    static void PauseMaintenance(){
        store?.PauseMigration();
        resumeMigrationAt=Time.realtimeSinceStartup+2;
        ResetReceiptScan();
    }
    static void TickMigration(){
        if(store==null||store.MigrationComplete||warmActive||clearing!=null||
           Time.realtimeSinceStartup<resumeMigrationAt||migrationTask is {IsCompleted:false})return;
        if(Current.ProgramState==ProgramState.Playing?Current.Game==null:!AtMenu)return;
        // Startup/transition work has priority. Once settled, a running save makes
        // progress too, even for players who never visit the settings screen.
        resumeMigrationAt=Time.realtimeSinceStartup+2;
        migrationTask=store.StartMigration();
    }
    static Task<FitStore.ReceiptScan> ReadReceiptPage(FitStore disk,string? after)=>
        Task.Run(()=>disk.ScanReceipts(disk.Epoch,after));
    static void TickReceipts(){
        if(!AtMenu||Time.frameCount-lastSettingsFrame>2||store==null||catalog?.Ready!=true||warmActive||clearing!=null)return;
        var version=new ReceiptVersion(Interlocked.Read(ref store.Commits),Interlocked.Read(ref store.EpochCommits),store.MigrationComplete);
        if(receiptRead!=null){
            if(!receiptRead.IsCompleted)return;
            var done=receiptRead;receiptRead=null;
            if(done.IsFaulted)_=done.Exception;
            if(discardReceiptRead){discardReceiptRead=false;return;}
            if(!done.IsCompletedSuccessfully){
                ResetReceiptScan();retryReceiptsAt=Time.realtimeSinceStartup+5f;return;
            }
            var page=done.Result;
            check=page.Found;nextReceipt=0;receiptCursor=page.Next;
        }
        if(check!=null){
            if(nextReceipt<check.Count){
                var receipt=check[nextReceipt++];
                var sig=catalog.Signature(receipt.Slot);
                if(sig!=null&&(!receipt.SupportedFormat||sig!=receipt.Signature)){
                    stale=true;checkedVersion=scanningVersion;scanningVersion=null;
                    check=null;receiptCursor=null;
                }
                return;
            }
            check=null;
            if(receiptCursor==null){
                // A partial or changing store can prove one stale receipt, but an
                // empty/clean page cannot withdraw an earlier warning for it.
                if(scanningVersion==version&&version.Migrated)stale=false;
                checkedVersion=scanningVersion;scanningVersion=null;
            }
        }
        if(Time.realtimeSinceStartup<retryReceiptsAt)return;
        if(scanningVersion==null){
            if(checkedVersion==version)return;
            scanningVersion=version;receiptCursor=null;
        }
        // Finish this walk before revisiting inserts behind its cursor. Restarting
        // page one for every imported or newly solved row can starve later pages.
        receiptRead=ReadReceiptPage(store,receiptCursor);
    }
    static readonly Dictionary<string,List<Action<WorkResult>>> callbacks=new();

    static ClothingWarmMenu59() {
        var harmony=new Harmony("rimmod.ratkinface.clothingcache59");
        var loadQueue = AccessTools.DeclaredMethod(typeof(LongEventHandler), "QueueLongEvent", new[]{
            typeof(Action), typeof(string), typeof(string), typeof(bool), typeof(Action<Exception>), typeof(bool), typeof(bool)});
        harmony.Patch(loadQueue, prefix:new HarmonyMethod(typeof(ClothingWarmMenu59),nameof(EnterLoadQueue)),
            postfix:new HarmonyMethod(typeof(ClothingWarmMenu59),nameof(DidQueueLoad)),
            finalizer:new HarmonyMethod(typeof(ClothingWarmMenu59),nameof(LeaveLoadQueue)));
        harmony.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(ClothingWarmMenu59),nameof(Tick)));
        harmony.Patch(AccessTools.Method(typeof(Game),"UpdatePlay"),postfix:new HarmonyMethod(typeof(ClothingWarmMenu59),nameof(Tick)));
    }
    static bool loadQueued;
    internal static bool AtMenu {
        get {
            if(Current.ProgramState != ProgramState.Entry) return false;
            if(loadQueued && !LongEventHandler.AnyEventNowOrWaiting) loadQueued = false;
            return !loadQueued;
        }
    }
    // Only the native save loader's queued transition closes the menu session.
    static void EnterLoadQueue(Action __0, string __1, string __2, ref IDisposable? __state) {
        if(Current.ProgramState != ProgramState.Entry || __1 != "Play" || __2 != "LoadingLongEvent") return;
        for(var owner = __0?.Method.DeclaringType; owner != null; owner = owner.DeclaringType) {
            if(owner != typeof(GameDataSaveLoader)) continue;
            __state = FitCacheDatabaseV2.EnterLoadTransition();
            return;
        }
    }
    static void DidQueueLoad(IDisposable? __state, bool __runOriginal) {
        if(__state == null || !__runOriginal) return;
        loadQueued = true;
        EndMenuWork();
    }
    static void LeaveLoadQueue(ref IDisposable? __state) {
        var transition = __state;
        __state = null;
        transition?.Dispose();
    }
    static void EndMenuWork() {
        PauseMaintenance();
        clearCancellation?.Cancel();
        StopWarm("");
        work?.SuspendAndCancel();
        AutomaticClothingFit59.CancelSheets();
        callbacks.Clear();
    }
    internal static void Bind(IClothingWarmCatalog59 liveCatalog,IFitKernel sharedKernel) {
        catalog=liveCatalog;
        store=ClothingFitCache59.Store;
        work=new FitWork(store,sharedKernel);
        if(AtMenu)TickMigration();
        else resumeMigrationAt=Time.realtimeSinceStartup+2;
    }
    // Return a cheap status to the render owner. Do not use old temporary geometry
    // as a completed fit. Commit accepted geometry on the existing renderer path.
    internal static WorkState EnqueueRuntime(FitInput input,Action<WorkResult> finish) {
        SyncGame();
        if(work==null||catalog?.Ready!=true||clearing!=null&&Current.ProgramState!=ProgramState.Playing) return WorkState.Unready;
        string key=input.Key;
        if(callbacks.TryGetValue(key,out var listeners)) {
            if(listeners.Count>=24)return WorkState.NoCapacity;
            listeners.Add(finish);
            return WorkState.Queued;
        }
        var status=work.Submit(input,false);
        if(status==WorkState.Queued) callbacks.Add(key,new List<Action<WorkResult>>{finish});
        return status;
    }
    internal static void RecordWorn(OutfitKey key) {
        store?.Remember(key);
    }
    internal static bool IsWarming => warmActive;
    static string PersistenceNotice(){
        if(store==null)return "";
        var writes=store.Writer.Snapshot();
        long failed=writes.Failed+writes.MissingEpochWrites;
        return writes.Rejected==0&&failed==0?"":"R3D_FitCacheMemoryOnly".Translate(writes.Rejected,failed);
    }
    internal static string BookStatus() {
        if(!AtMenu) return "";
        lastSettingsFrame=Time.frameCount;
        string status=notice;
        if(warmActive) status=total==0?"Ratkin3D_FitCacheIndex".Translate():"Ratkin3D_FitCacheProgress".Translate(processed,total,succeeded);
        string persistence=PersistenceNotice();
        if(persistence.Length!=0)status=status.Length==0?persistence:status+"\n"+persistence;
        if(!stale)return status;
        string warning="Ratkin3D_FitCacheChanged".Translate();
        return status.Length==0?warning:status+"\n"+warning;
    }
    internal static void DrawSettings(Listing_Standard list) {
        list.Gap();
        list.Label("Ratkin3D_FitCacheTitle".Translate());
        list.Label("Ratkin3D_FitCacheScope".Translate());
        lastSettingsFrame=Time.frameCount;
        string persistence=PersistenceNotice();
        if(persistence.Length!=0)list.Label(persistence);
        if(stale)list.Label("Ratkin3D_FitCacheChanged".Translate());
        if(!AtMenu) {
            list.Label("Ratkin3D_FitCacheAtTitle".Translate());
            return;
        }
        if(list.ButtonText((warmActive?"Ratkin3D_FitCacheCancel":"Ratkin3D_FitCacheWarm").Translate())) ToggleWarm();
        if(list.ButtonText("Ratkin3D_FitCacheClear".Translate())) RequestClear();
        if(warmActive)
            list.Label(total==0?"Ratkin3D_FitCacheIndex".Translate():"Ratkin3D_FitCacheProgress".Translate(processed,total,succeeded));
        else if(notice.Length>0) list.Label(notice);
    }
    // Called by both native settings buttons and the isolated scripted replay.
    internal static void ToggleWarm() {
        SyncGame();
        if(!AtMenu)return;
        if(warmActive)StopWarm("Ratkin3D_FitCacheCancelled".Translate());
        else if(work!=null&&catalog?.Ready==true&&clearing==null)StartWarm();
        else notice="Ratkin3D_FitCachePending".Translate();
    }
    internal static void RequestClear() {
        SyncGame();
        if(!AtMenu||clearing!=null)return;
        PauseMaintenance();
        StopWarm("Ratkin3D_FitCacheClearing".Translate());
        work?.SuspendAndCancel();
        AutomaticClothingFit59.CancelSheets();
        AutomaticClothingFit59.ClearFittedParts();
        callbacks.Clear();
        var local=store??=ClothingFitCache59.Store;
        clearCancellation=new CancellationTokenSource();
        var token=clearCancellation.Token;
        clearing=Task.Run(()=>local.Clear(token));
    }
    static void SyncGame() {
        bool playing=Current.ProgramState==ProgramState.Playing;
        Game? game=playing?Current.Game:null;
        Game? prior=null;
        lastGame?.TryGetTarget(out prior);
        if(wasPlaying==playing&&ReferenceEquals(prior,game))return;
        wasPlaying=playing;
        lastGame=game==null?null:new System.WeakReference<Game>(game);
        EndMenuWork();
        AutomaticClothingFit59.ClearFittedParts();
    }
    static void StartWarm() {
        PauseMaintenance();
        warmActive=true;
        stopAt=Time.realtimeSinceStartup+30;
        total=processed=succeeded=0;
        assets.Clear();
        scan=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsApparel).GetEnumerator();
        var disk=store!;
        recent=Task.Run(disk.ReadRecentForMenu);
        work!.StartWarm(TimeSpan.FromSeconds(30));
    }
    static void StopWarm(string message) {
        scan?.Dispose();
        scan=null;
        warmActive=false;
        shortlist.Clear();
        recent=null;
        rank=null;
        plan=null;toSubmit=null;currentWrites=null;finishing.Clear();
        waiting=null;
        previous=null;
        work?.CancelWarm();
        notice=message;
    }
    static bool Legal(OutfitKey key) {
        var defs=key.OrderedDefs.Split('\n').Select(n=>DefDatabase<ThingDef>.GetNamedSilentFail(n)).ToArray();
        var body=catalog!.BodyFor(key.Shape);
        if(body==null||defs.Any(d=>d==null)) return false;
        for(int i=0;i<defs.Length;i++)for(int j=i+1;j<defs.Length;j++)
            if(!ApparelUtility.CanWearTogether(defs[i]!,defs[j]!,body)) return false;
        return true;
    }
    static void Tick() {
        SyncGame();
        // An old title-screen clear may still be unwinding I/O after a load.
        // The new game's fit reads/ready callbacks have their own generation.
        if(clearing is {IsCompleted:true}) {
            var partial=clearing.Exception?.InnerException as PartialClearException;
            if(clearing.IsCompletedSuccessfully || partial!=null){
                stale=false;ResetReceiptScan();
                notice=partial==null?"Ratkin3D_FitCacheCleared".Translate(clearing.Result):
                    "Ratkin3D_FitCacheClearPartial".Translate(partial.Deleted,partial.Remaining);
            }else notice=(clearing.IsCanceled?"Ratkin3D_FitCacheCancelled":"Ratkin3D_FitCacheClearFailed").Translate();
            clearing=null;
            clearCancellation?.Dispose();
            clearCancellation=null;
        }
        TickMigration();
        if(work==null||catalog?.Ready!=true) return;
        AutomaticClothingFit59.PumpSheets();
        if(warmActive && !AtMenu) EndMenuWork();
        void Available(string key,WorkResult result){
            if(callbacks.Remove(key,out var listeners))
                foreach(var callback in listeners)callback(result);
            if(key!=waiting)return;
            waiting=null;previous=result;
            if(result.WriteCompletion!=null)currentWrites!.Pending.Add(result.WriteCompletion);
            else if(result.State is not (WorkState.Disk or WorkState.Solved))currentWrites!.Valid=false;
        }
        work.Pump(Available,Available);
        TickReceipts();
        if(!warmActive)return;
        if(!AtMenu||Time.realtimeSinceStartup>=stopAt){StopWarm("Ratkin3D_FitCacheCancelled".Translate());return;}
        if(scan!=null) {
            var slice=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<8;i++) {
                if(!scan.MoveNext()){scan.Dispose();scan=null;break;}
                assets.AddRange(catalog.DescribeLoaded(scan.Current));
                if(slice.Elapsed.TotalMilliseconds>=2)break;
            }
            return;
        }
        if(recent!=null) {
            if(!recent.IsCompleted)return;
            var history=recent.IsCompletedSuccessfully?recent.Result:Array.Empty<OutfitKey>();
            var snapshot=assets.ToArray();
            rank=Task.Run(()=>WarmIndex.Rank(snapshot,(_,_,_)=>true,history,budget:96));
            recent=null;
            return;
        }
        if(rank!=null) {
            if(!rank.IsCompleted)return;
            if(!rank.IsCompletedSuccessfully){StopWarm("Ratkin3D_FitCacheIndexFailed".Translate());return;}
            foreach(var key in rank.Result) shortlist.Enqueue(key);
            total=Math.Min(shortlist.Count,24);
            rank=null;
            return;
        }
        CountDurableOutfits();
        if(waiting!=null||work.DrainingPreviousWarm)return;
        if(plan==null) {
            if(processed+finishing.Count>=total||!shortlist.TryDequeue(out var key)){
                if(finishing.Count==0)StopWarm("Ratkin3D_FitCacheFinished".Translate(succeeded,processed));
                return;
            }
            if(!Legal(key)) return; // Native compatibility checked only on owner.
            plan=catalog.Plan(key);
            if(plan==null) return; // Unsupported capability consumes scanning time only.
            currentWrites=new();

        }
        if(previous.HasValue&&previous.Value.Output==null){ClosePlan(false);return;}
        try{toSubmit??=plan.Next(previous);}catch(InvalidDataException){ClosePlan(false);return;}
        if(toSubmit==null){ClosePlan(previous.HasValue);return;}
        // A completed lower mesh can feed the next layer while its cache write
        // is awaiting durability. Success in the menu still requires every write.
        var admission=work.Submit(toSubmit,true);
        if(admission==WorkState.Queued){waiting=toSubmit.Key;toSubmit=null;previous=null;}
        else if(admission!=WorkState.NoCapacity)ClosePlan(false);
    }
}
