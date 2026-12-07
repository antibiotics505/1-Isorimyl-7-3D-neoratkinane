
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
    bool SlotsAllow(ThingDef item,ThingDef? other)=>true;
    IClothingWarmPlan59? Plan(OutfitKey fullOutfit);
}
internal interface IClothingWarmPlan59 {
    // Resolve the next exact item with all resolved lower inputs. Null is done.
    FitInput? Next(WorkResult? previous);
    bool HasVerifiedSheet => false;
    bool AcceptsTransient(WorkResult result)=>false;
    bool YieldedToMenu => false;
    bool AllFinalRecords => true;
    bool RequiresLiveHead => false;
    bool CanContinueAfterRejection => false;
    bool HadRejectedAssembly => false;
    bool HasPendingContact => false;
    WorkState SubscribeContact(Action<WorkResult> finish,out FitSubscription subscription) {
        subscription=default;
        return WorkState.Unready;
    }
}
[StaticConstructorOnStartup]
internal static class ClothingWarmMenu59 {
    static IClothingWarmCatalog59? catalog;
    static FitWork? work;
    static FitStore? store;
    static Task<(long Epoch,WarmBookmark? Cursor)>? readBookmark;
    static Task saveBookmark=Task.CompletedTask;
    static WarmOutfitCursor? cursor,verify;
    static WarmOutfitCursor.Position? verifyLimit;
    static readonly Guid process=Guid.NewGuid();
    static bool verifyTurn,checkingPrefix,finishedPass;
    static WarmOutfitCursor.Position? replay;
    static FitInput? pendingInput;
    static long epoch;
    static bool planHasRecord;
    static float checkpointAt;
    static Task<int>? clearing;
    static CancellationTokenSource? clearCancellation;
    static IEnumerator<ThingDef>? scan;
    static readonly List<Garment> assets=new();
    static IClothingWarmPlan59? plan;
    static FitSubscription? waiting;
    static WorkResult? previous;
    static bool warmActive;
    static long processed,succeeded,rejected,liveHead;
    static string notice="";
    static Task<FitStore.ReceiptScan>? receiptRead;
    static CancellationTokenSource? receiptCancellation;
    static void StopReceiptScan(){
        if(receiptRead==null)return;
        receiptCancellation?.Cancel();
        checkedWrites=-1;
    }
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
            receiptCancellation=new CancellationTokenSource();
            var token=receiptCancellation.Token;
            receiptRead=Task.Run(()=>disk.ScanReceipts(retry,token),token);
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
            receiptCancellation?.Dispose();
            receiptCancellation=null;
        }
        if(check==null)return;
        if(check.TryDequeue(out var r)){
            var sig=catalog.Signature(r.Slot);
            stale.Observe(r,sig);
        }else check=null;
    }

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
        store?.StopContactScan();
        EndMenuWork();
    }
    static void LeaveLoadQueue(ref IDisposable? __state) {
        var transition = __state;
        __state = null;
        transition?.Dispose();
    }
    static void EndMenuWork() {
        clearCancellation?.Cancel();
        StopReceiptScan();
        StopWarm("");
        work?.SuspendAndCancel();
    }
    internal static void Bind(IClothingWarmCatalog59 liveCatalog,IFitKernel sharedKernel) {
        catalog=liveCatalog;
        store=ClothingFitCache59.Store;
        work=new FitWork(store,sharedKernel);
        Clothing59.BindFinalReadAhead(store);
        store.StartContactReadAhead();
    }
    // Return a cheap status to the render owner. Do not use old temporary geometry
    // as a completed fit. Commit accepted geometry on the existing renderer path.
    internal static WorkState EnqueueRuntime(FitInput input,Action<WorkResult> finish)=>
        EnqueueRuntime(input,finish,out _);
    internal static WorkState EnqueueRuntime(FitInput input,Action<WorkResult> finish,out FitSubscription subscription) {
        SyncGame();
        subscription=default;
        if(work==null||catalog?.Ready!=true||clearing!=null) return WorkState.Unready;
        return work.Subscribe(input,finish,out subscription);
    }
    internal static WorkState EnqueueContact(string key,Func<Func<CancellationToken,IFitInstallData>?> capture,
        Action<WorkResult> finish,out FitSubscription subscription) {
        SyncGame();
        subscription=default;
        if(work==null||catalog?.Ready!=true||clearing!=null)return WorkState.Unready;
        return work.SubscribeContact(key,capture,finish,out subscription);
    }
    internal static long ContactSession=>work?.Session??0;
    internal static (bool Ready,long Revision) ContactAdmission=>
        (work!=null&&clearing==null&&catalog?.Ready==true,work?.AdmissionRevision??0);
    internal static WorkState EnqueueWarmContact(string key,Func<Func<CancellationToken,IFitInstallData>?> capture,
        Action<WorkResult> finish,out FitSubscription subscription) {
        subscription=default;
        if(!warmActive||!AtMenu||work==null||catalog?.Ready!=true||clearing!=null)return WorkState.Unready;
        return work.SubscribeContact(key,capture,finish,out subscription,warmingJob:true);
    }
    internal static bool CancelRuntime(FitSubscription subscription)=>work?.Unsubscribe(subscription)==true;
    internal static void RecordWorn(OutfitKey key) {
        store?.Remember(key);
    }
    internal static bool IsWarming => warmActive;
    internal static string BookStatus() {
        if(!AtMenu) return "";
        lastSettingsFrame=Time.frameCount;
        string status=notice;
        if(warmActive) status=Progress();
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
            list.Label(Progress());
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
        StopReceiptScan();
        StopWarm("Ratkin3D_FitCacheClearing".Translate());
        work?.SuspendAndCancel();
        AutomaticClothingFit59.ClearFittedParts();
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
        if(playing)store?.StopContactScan();
        lastGame=game==null?null:new System.WeakReference<Game>(game);
        EndMenuWork();
        AutomaticClothingFit59.ClearFittedParts();
    }
    static string Progress()=>cursor==null?"Ratkin3D_FitCacheIndex".Translate():
        "Ratkin3D_FitCacheWalk".Translate(cursor.Size,processed,succeeded,rejected,liveHead);
    static void StartWarm() {
        StopReceiptScan();
        warmActive=true;
        processed=succeeded=rejected=liveHead=0;
        assets.Clear();
        scan=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsApparel).GetEnumerator();
        var disk=store!;
        // A rapid pause/reopen must see the last accepted checkpoint.
        var prior=saveBookmark;
        readBookmark=Task.Run(async ()=>{try{await prior.ConfigureAwait(false);}catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException){}
            return disk.ReadWarmBookmark();});
        work!.StartMenuWarm();
    }
    static void Checkpoint(bool finished=false) {
        if(cursor==null)return;
        var disk=store!;
        var generation=epoch;
        var main=checkingPrefix?cursor.Snapshot():replay??cursor.Snapshot();
        var prefix=checkingPrefix?replay??verify?.Snapshot():verify?.Snapshot();
        var mark=finished?null:new WarmBookmark(1,generation,cursor.Catalog,main,process,verifyLimit,prefix);
        var prior=saveBookmark;
        saveBookmark=Task.Run(async ()=>{
            try{await prior.ConfigureAwait(false);}catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException){}
            disk.WriteWarmBookmark(generation,mark);
        });
        checkpointAt=Time.realtimeSinceStartup+5f;
    }
    static void StopWarm(string message) {
        if(warmActive)Checkpoint(finished:finishedPass);
        scan?.Dispose();
        scan=null;
        warmActive=false;
        readBookmark=null;
        cursor=null;verify=null;verifyLimit=null;
        verifyTurn=checkingPrefix=finishedPass=false;
        replay=null;
        plan=null;
        pendingInput=null;
        waiting=null;
        previous=null;
        work?.CancelWarm();
        notice=message;
    }
    static bool Compatible(string shape,string left,string right) {
        var a=DefDatabase<ThingDef>.GetNamedSilentFail(left);var b=DefDatabase<ThingDef>.GetNamedSilentFail(right);
        var body=catalog!.BodyFor(shape);
        return a!=null&&b!=null&&body!=null&&catalog.SlotsAllow(a,b)&&ApparelUtility.CanWearTogether(a,b,body);
    }
    static void FinishOutfit(bool accepted) {
        processed++;
        if(!accepted||plan?.HadRejectedAssembly==true)rejected++;
        else if(plan?.RequiresLiveHead==true)liveHead++;
        else if(planHasRecord&&plan?.AllFinalRecords==true)succeeded++;
        plan=null;pendingInput=null;previous=null;replay=null;planHasRecord=false;
    }
    static void Tick() {
        SyncGame();
        if(clearing!=null) {
            if(!clearing.IsCompleted)return;
            var partial=clearing.Exception?.InnerException as PartialClearException;
            if(clearing.IsCompletedSuccessfully || partial!=null){
                stale.Clear();check=null;receiptRead=null;receiptCancellation?.Dispose();receiptCancellation=null;busyReceiptFiles=null;checkedWrites=-1;retryReceiptsAt=0;
                notice=partial==null?"Ratkin3D_FitCacheCleared".Translate(clearing.Result):
                    "Ratkin3D_FitCacheClearPartial".Translate(partial.Deleted,partial.Remaining);
            }else notice=(clearing.IsCanceled?"Ratkin3D_FitCacheCancelled":"Ratkin3D_FitCacheClearFailed").Translate();
            clearing=null;
            clearCancellation?.Dispose();
            clearCancellation=null;
        }
        if(work==null||catalog?.Ready!=true) return;
        SolvePacer59.ObserveFrame(Clothing59.HasBusyVisibleWork());
        AutomaticClothingFit59.PumpPanelInputs(AtMenu&&!warmActive&&!LongEventHandler.AnyEventNowOrWaiting);
        TickReceipts();
        if(warmActive && !AtMenu) EndMenuWork();
        work.Pump();
        Clothing59.PumpAsyncOutfits();
        Clothing59.StrapPreparation.PumpFrame();
        if(!warmActive)return;
        if(!AtMenu){StopWarm("Ratkin3D_FitCacheCancelled".Translate());return;}
        if(scan!=null) {
            var slice=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<8;i++) {
                if(!scan.MoveNext()){scan.Dispose();scan=null;break;}
                assets.AddRange(catalog.DescribeLoaded(scan.Current));
                if(slice.Elapsed.TotalMilliseconds>=2)break;
            }
            return;
        }
        if(readBookmark!=null) {
            if(!readBookmark.IsCompleted)return;
            if(!readBookmark.IsCompletedSuccessfully){
                _=readBookmark.Exception;StopWarm("Ratkin3D_FitCacheWalkRetry".Translate());return;
            }
            var read=readBookmark.Result;readBookmark=null;epoch=read.Epoch;
            WarmOutfitCursor NewCursor()=>new(assets,Compatible,CacheCompatibility59.WarmCursorVersions);
            cursor=NewCursor();
            if(read.Cursor is {} mark && mark.Catalog==cursor.Catalog &&
                cursor.Restore(mark.Position,changedProcess:mark.Process!=process)){
                // Meshes, XML, visibility or patched native wear rules can change
                // under identical Def names. Recheck the skipped prefix with today's
                // actual input keys while still making progress past the saved offset.
                verifyLimit=mark.Process==process?mark.VerifyLimit:mark.Position;
                if(verifyLimit!=null){
                    verify=NewCursor();
                    if(mark.Process==process&&mark.VerifyNext!=null)verify.Restore(mark.VerifyNext);
                }
            }
            checkpointAt=Time.realtimeSinceStartup+5f;
        }
        if(cursor==null)return;
        if(saveBookmark.IsFaulted){
            _=saveBookmark.Exception;saveBookmark=Task.CompletedTask;
            StopWarm("Ratkin3D_FitCacheWalkRetry".Translate());return;
        }
        if(saveBookmark.IsCompleted&&Time.realtimeSinceStartup>=checkpointAt)Checkpoint();
        if(waiting!=null||work.DrainingPreviousWarm)return;
        if(plan==null) {
            if(cursor.Done&&verify==null){
                finishedPass=true;StopWarm("Ratkin3D_FitCacheWalkDone".Translate(processed,succeeded,rejected,liveHead));return;
            }
            checkingPrefix=verify!=null&&(verifyTurn||cursor.Done);
            verifyTurn=!verifyTurn;
            var walker=checkingPrefix?verify!:cursor;
            var slice=System.Diagnostics.Stopwatch.StartNew();
            do {
                if(walker.Step(out var before) is {} key){
                    if(checkingPrefix&&WarmOutfitCursor.Compare(before!,verifyLimit!)>=0){
                        verify=null;verifyLimit=null;break;
                    }
                    replay=before;planHasRecord=false;
                    plan=catalog.Plan(key);
                    if(plan==null)FinishOutfit(true);
                    break;
                }
                if(walker.Done){
                    if(checkingPrefix){verify=null;verifyLimit=null;}
                    break;
                }
            }while(slice.Elapsed.TotalMilliseconds<1);
            if(plan==null)return;
        }
        if(previous is {State:WorkState.Rejected}){
            if(plan.HasPendingContact){StopWarm("Ratkin3D_FitCacheWalkRetry".Translate());return;}
            if(!plan.CanContinueAfterRejection){FinishOutfit(false);return;}
        }
        else if(previous is {State:not (WorkState.Disk or WorkState.Solved)}&&
                !plan.AcceptsTransient(previous.Value)){
            StopWarm("Ratkin3D_FitCacheWalkRetry".Translate());return;
        }
        if(pendingInput==null&&(previous!=null||!plan.HasPendingContact)){
            planHasRecord|=previous?.State is WorkState.Disk or WorkState.Solved;
            try {pendingInput=plan.Next(previous);}
            catch(InvalidDataException){FinishOutfit(false);return;}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException or FormatException){
                StopWarm("Ratkin3D_FitCacheWalkRetry".Translate());return;
            }
            planHasRecord|=plan.HasVerifiedSheet;
            previous=null;
        }
        if(pendingInput==null&&!plan.HasPendingContact){
            if(!plan.YieldedToMenu)FinishOutfit(true);
            return;
        }
        FitSubscription subscription=default;
        void Completed(WorkResult result) {
            if(waiting!=subscription)return;
            waiting=null;
            previous=result;
        }
        var status=pendingInput!=null?work.Subscribe(pendingInput,true,Completed,out subscription):
            plan.SubscribeContact(Completed,out subscription);
        if(status==WorkState.Queued){waiting=subscription;pendingInput=null;}
        else if(status!=WorkState.NoCapacity)StopWarm("Ratkin3D_FitCacheWalkRetry".Translate());
    }
}
