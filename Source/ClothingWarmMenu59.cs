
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
    static bool warmActive;
    static float stopAt;
    static int total, processed, succeeded;
    static string notice="";
    static Task<FitStore.ReceiptScan>? receiptRead;
    static IReadOnlyList<string>? busyReceiptFiles;
    static Queue<FitReceipt>? check;
    static readonly FitNotice stale=new();
    static int lastSettingsFrame=-100;
    static System.WeakReference<Game>? lastGame;
    static bool wasPlaying;
    static long checkedWrites=-1;
    static float retryReceiptsAt;
    static void TickReceipts(){
        if(!AtMenu||Time.frameCount-lastSettingsFrame>2||store==null||catalog?.Ready!=true||warmActive)return;
        long writes=Interlocked.Read(ref store.Commits);
        if(receiptRead==null&&check==null&&(checkedWrites!=writes||busyReceiptFiles!=null)&&
            Time.realtimeSinceStartup>=retryReceiptsAt){
            var retry=checkedWrites==writes ? busyReceiptFiles : null;
            var disk=store;
            busyReceiptFiles=null;
            checkedWrites=writes;
            receiptRead=Task.Run(()=>disk.ScanReceipts(retry));
        }
        if(receiptRead!=null){
            if(!receiptRead.IsCompleted)return;
            if(receiptRead.IsCompletedSuccessfully){
                var result=receiptRead.Result;
                check=new Queue<FitReceipt>(result.Found);
                busyReceiptFiles=result.BusyFiles;
            }else if(receiptRead.Exception?.GetBaseException() is IOException or UnauthorizedAccessException){
                checkedWrites=-1;
                busyReceiptFiles=null;
            }
            if(busyReceiptFiles!=null||checkedWrites==-1)retryReceiptsAt=Time.realtimeSinceStartup+5f;
            receiptRead=null;
        }
        if(check==null)return;
        if(check.TryDequeue(out var r)){
            var sig=catalog.Signature(r.Slot);
            stale.Observe(r,sig);
        }else check=null;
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
            __state = FitCacheStorageV1.EnterLoadTransition();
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
        clearCancellation?.Cancel();
        StopWarm("");
        work?.SuspendAndCancel();
        callbacks.Clear();
    }
    internal static void Bind(IClothingWarmCatalog59 liveCatalog,IFitKernel sharedKernel) {
        catalog=liveCatalog;
        store=ClothingFitCache59.Store;
        work=new FitWork(store,sharedKernel);
    }
    // Return a cheap status to the render owner. Do not use old temporary geometry
    // as a completed fit. Commit accepted geometry on the existing renderer path.
    internal static WorkState EnqueueRuntime(FitInput input,Action<WorkResult> finish) {
        SyncGame();
        if(work==null||catalog?.Ready!=true||clearing!=null) return WorkState.Unready;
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
    internal static string BookStatus() {
        if(!AtMenu) return "";
        lastSettingsFrame=Time.frameCount;
        string status=notice;
        if(warmActive) status=total==0?"Ratkin3D_FitCacheIndex".Translate():"Ratkin3D_FitCacheProgress".Translate(processed,total,succeeded);
        if(stale.Count==0)return status;
        string warning="Ratkin3D_FitCacheChanged".Translate();
        return status.Length==0?warning:status+"\n"+warning;
    }
    internal static void DrawSettings(Listing_Standard list) {
        list.Gap();
        list.Label("Ratkin3D_FitCacheTitle".Translate());
        list.Label("Ratkin3D_FitCacheScope".Translate());
        lastSettingsFrame=Time.frameCount;
        if(stale.Count>0)list.Label("Ratkin3D_FitCacheChanged".Translate());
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
        StopWarm("Ratkin3D_FitCacheClearing".Translate());
        work?.SuspendAndCancel();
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
        warmActive=true;
        stopAt=Time.realtimeSinceStartup+30;
        total=processed=succeeded=0;
        assets.Clear();
        scan=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsApparel).GetEnumerator();
        var disk=store!;
        recent=Task.Run(disk.ReadRecent);
        work!.StartWarm(TimeSpan.FromSeconds(30));
    }
    static void StopWarm(string message) {
        scan?.Dispose();
        scan=null;
        warmActive=false;
        shortlist.Clear();
        recent=null;
        rank=null;
        plan=null;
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
        if(clearing!=null) {
            if(!clearing.IsCompleted)return;
            var partial=clearing.Exception?.InnerException as PartialClearException;
            if(clearing.IsCompletedSuccessfully || partial!=null){
                stale.Clear();check=null;receiptRead=null;busyReceiptFiles=null;checkedWrites=-1;retryReceiptsAt=0;
                notice=partial==null?"Ratkin3D_FitCacheCleared".Translate(clearing.Result):
                    "Ratkin3D_FitCacheClearPartial".Translate(partial.Deleted,partial.Remaining);
            }else notice=(clearing.IsCanceled?"Ratkin3D_FitCacheCancelled":"Ratkin3D_FitCacheClearFailed").Translate();
            clearing=null;
            clearCancellation?.Dispose();
            clearCancellation=null;
        }
        if(work==null||catalog?.Ready!=true) return;
        TickReceipts();
        if(warmActive && !AtMenu) EndMenuWork();
        work.Pump((key,result)=>{
            if(callbacks.Remove(key,out var listeners))
                foreach(var callback in listeners)callback(result);
            if(key==waiting){waiting=null;previous=result;}
        });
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
        if(waiting!=null||work.DrainingPreviousWarm)return;
        if(plan==null) {
            if(processed>=total||!shortlist.TryDequeue(out var key)){StopWarm("Ratkin3D_FitCacheFinished".Translate(succeeded,processed));return;}
            if(!Legal(key)) return; // Native compatibility checked only on owner.
            plan=catalog.Plan(key);
            if(plan==null) return; // Unsupported capability consumes scanning time only, not a successful solve slot.
        }
        if(previous is {State:not (WorkState.Disk or WorkState.Solved)}) {
            processed++;
            plan=null;
            previous=null;
            return;
        }
        FitInput? input;
        try{input=plan.Next(previous);}catch(InvalidDataException){processed++;plan=null;previous=null;return;}
        if(input==null){processed++;if(previous!=null)succeeded++;plan=null;previous=null;return;}
        if(work.Submit(input,true)==WorkState.Queued){waiting=input.Key;previous=null;}
        else {processed++;plan=null;previous=null;}
    }
}

