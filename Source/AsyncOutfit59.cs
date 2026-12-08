using System.Diagnostics;
using System.Runtime.CompilerServices;
using RatkinFacePlaybackTest.ClothingCache;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// Non-blocking frame-paced outfit pipeline:
// - Shares immutable completed outfits across pawns wearing identical combinations
// - Keeps current combination's original 3D models visible while worker loads or solves
// - Reads .outfit (hot path) or .strap/solves (cold path) on BelowNormal worker threads
// - Budgets Unity mesh installs to 1 slice per frame and commits only to still-valid combinations
// - Throttles off-screen work whenever visible pawns are active
static partial class Clothing59 {
    internal static long FinalDiskHits,SpaceSavingDiskHits,SpaceSavingSolves,WorkerMultiLayerSolves,ProvisionalBuilds,AsyncCommitsAccepted,StaleCommitsRejected,SharedOutfitHits,LiveFinalWrites,OrphanedJobsCancelled,OffscreenPreemptedForVisible,ProvisionalEnqueueDeferred;

    sealed record CompletedRow(
        string Def,string Variant,string FitBasisId,bool AutoFitSource,bool? CoveredTailRoot,
        GarmentSurface59.Definition[] SurfaceDefinitions,Material[] MaterialSlots,Material Surface,
        Part Part,Part PreContactPart,Part CrownRegion,Part CoveredDrawPart,
        Part ClosedStandingDrawPart,Part ClosedOtherPoseDrawPart,Vector3[] MountPoints,
        FinalSoftHair59 SoftHair);

    sealed class CompletedOutfit {
        public readonly string Key;
        public readonly long Generation;
        public readonly string Shape;
        public readonly Asset WearingBodyAsset;
        public readonly CompletedRow[] Rows;
        public readonly GarmentEnvelope59[] Envelopes;
        public readonly HandPlacement.Result Hands;
        public readonly bool HasHeadgear;
        public readonly string OriginRoute;
        public CompletedOutfit(string key,long generation,string shape,Asset wearingBodyAsset,
            CompletedRow[] rows,GarmentEnvelope59[] envelopes,HandPlacement.Result hands,bool hasHeadgear,string originRoute){
            Key=key;Generation=generation;Shape=shape;WearingBodyAsset=wearingBodyAsset;
            Rows=rows;Envelopes=envelopes;Hands=hands;HasHeadgear=hasHeadgear;OriginRoute=originRoute;
        }
    }

    const int MaxCompletedOutfits=64;
    static readonly Dictionary<string,CompletedOutfit> completedOutfits=new(StringComparer.Ordinal);
    static readonly Queue<string> completedOrder=new();
    static long completedGeneration=-1;

    static void SyncCompletedGeneration(){
        long gen=ClothingFitCache59.Store.ContactGeneration;
        if(completedGeneration==gen)return;
        completedGeneration=gen;
        completedOutfits.Clear();
        completedOrder.Clear();
        foreach(var job in activeAsyncJobs.Values)job.Cancel();
        activeAsyncJobs.Clear();
        mayHaveOffscreenWorkers=false;
        readyAsyncJobs.Clear();
        preparedKeysByPawn.Clear();
        asyncKeyState.Reset();
    }

    static bool TryGetCompletedOutfit(string key,int expectedRows,out CompletedOutfit completed){
        SyncCompletedGeneration();
        if(key!=null&&completedOutfits.TryGetValue(key,out completed)&&completed.Rows.Length==expectedRows)return true;
        completed=null;
        return false;
    }

    static void RememberCompletedOutfit(CompletedOutfit completed){
        SyncCompletedGeneration();
        if(completed.Generation!=completedGeneration)return;
        asyncKeyState.ClearKey(completed.Key);
        if(!completedOutfits.ContainsKey(completed.Key)){
            if(completedOrder.Count>=MaxCompletedOutfits){
                var oldest=completedOrder.Dequeue();
                completedOutfits.Remove(oldest);
            }
            completedOrder.Enqueue(completed.Key);
        }
        completedOutfits[completed.Key]=completed;
    }

    static readonly Dictionary<Pawn,(string Key,long Generation)> preparedKeysByPawn=new();

    internal enum VisibilityKind {
        Offscreen,
        Viewport2DOnly,
        RecentDraw3D,
        ForcedDraw3D
    }

    internal static VisibilityKind ClassifyPawnVisibility(bool spawnedOnCurrentMap,bool forceVisible,int lastDrawFrame,int currentFrame,bool view3DActive,bool in2dViewport){
        if(!spawnedOnCurrentMap)return VisibilityKind.Offscreen;
        if(forceVisible)return VisibilityKind.ForcedDraw3D;
        if(lastDrawFrame>0&&currentFrame-lastDrawFrame<=4)return VisibilityKind.RecentDraw3D;
        if(in2dViewport)return VisibilityKind.Viewport2DOnly;
        return VisibilityKind.Offscreen;
    }

    internal static bool IsActiveVisiblePriority(VisibilityKind kind,bool view3DActive)=>
        kind is VisibilityKind.ForcedDraw3D or VisibilityKind.RecentDraw3D || (!view3DActive&&kind==VisibilityKind.Viewport2DOnly);

    internal static VisibilityKind ReadPawnVisibilityKind(Pawn p,bool forceVisible=false){
        bool onMap=p!=null&&p.Spawned&&p.Map!=null&&ReferenceEquals(p.Map,Find.CurrentMap);
        int lastDraw=onMap&&outfits.TryGetValue(p,out var st)?st.LastDrawFrame:0;
        bool view3D=IsoRim.Api.Dev.View3DActive;
        bool in2d=false;
        if(onMap){
            var driver=Find.CameraDriver;
            in2d=driver==null||driver.CurrentViewRect.ExpandedBy(4).Contains(p.Position);
        }
        return ClassifyPawnVisibility(onMap,forceVisible,lastDraw,Time.frameCount,view3D,in2d);
    }

    static bool IsPawnVisible(Pawn p)=>IsActiveVisiblePriority(ReadPawnVisibilityKind(p),IsoRim.Api.Dev.View3DActive);

    internal static bool HasBusyVisibleWork(){
        foreach(var job in activeAsyncJobs.Values)if(!job.Cancelled&&HasLiveVisibleInterest(job))return true;
        foreach(var job in readyAsyncJobs)if(!job.Cancelled&&HasLiveVisibleInterest(job))return true;
        return false;
    }

    sealed class PredictedOwner(Pawn pawn,StrapPreparation preparation){
        public readonly System.WeakReference<Pawn> PawnRef=new(pawn);
        public readonly System.WeakReference<StrapPreparation> PreparationRef=preparation==null?null:new(preparation);
        public readonly Verse.AI.Job TrackedJob=preparation==null?pawn?.CurJob:null;
    }

    sealed class AsyncWaiter(Pawn pawn,long combinationRevision,Apparel[] visibleApparel,string shape,Part baseBody,bool visible){
        public readonly System.WeakReference<Pawn> PawnRef=new(pawn);
        public readonly long CombinationRevision=combinationRevision;
        public readonly Apparel[] VisibleApparel=visibleApparel;
        public readonly string Shape=shape;
        public readonly Part BaseBody=baseBody;
        public bool Visible=visible;
    }

    sealed record DetachedRowWork(
        int Index,FitRow Row,Part SourcePart,bool[] Flexible,
        bool NeedsBodyWork,
        bool? CoveredTailRoot,bool RearRootBarrier,bool[] EnvelopeOpaque);

    sealed record DetachedOutfitOutcome(
        long Generation,
        FinalGeometry SavedFinal,
        long FinalDiskEpoch,
        CapeCollarCoverage59.DetachedBodyOutcome[] BodyOutcomes,
        GarmentEnvelope59[] Envelopes,
        HandPlacement.Result Hands,
        bool AnyDiskHit,
        bool AnySolved,
        Outfit WorkerAssembled=null,
        Part[] PendingMeshes=null,
        bool WorkerFailed=false,
        bool WorkerWaiting=false,
        string WorkerError=null,
        bool NeedsHeadwearFinish=false,
        bool OffscreenDeferred=false):IFitInstallData;

    internal enum WorkerOutcomeKind { Ready, Waiting, Failed }

    internal static WorkerOutcomeKind ClassifyWorkerAssemble(bool waitingForFit,bool autoFailure,bool itemsComplete)=>
        waitingForFit?WorkerOutcomeKind.Waiting:(autoFailure||!itemsComplete?WorkerOutcomeKind.Failed:WorkerOutcomeKind.Ready);

    internal sealed class AsyncKeyStateTracker {
        readonly HashSet<string> offscreenDeferred=new(StringComparer.Ordinal);
        readonly HashSet<string> unresolvable=new(StringComparer.Ordinal);
        readonly Dictionary<string,int> transientRetryFrame=new(StringComparer.Ordinal);

        public void Reset(){
            offscreenDeferred.Clear();
            unresolvable.Clear();
            transientRetryFrame.Clear();
        }
        public void ClearKey(string key){
            if(key==null)return;
            offscreenDeferred.Remove(key);
            unresolvable.Remove(key);
            transientRetryFrame.Remove(key);
        }
        public bool IsUnresolvable(string key)=>key!=null&&unresolvable.Contains(key);
        public bool IsOffscreenDeferred(string key)=>key!=null&&offscreenDeferred.Contains(key);
        public void MarkOffscreenDeferred(string key){
            if(key!=null&&!unresolvable.Contains(key))offscreenDeferred.Add(key);
        }
        public void MarkTransientRetry(string key,int frame,int backoffFrames=120){
            if(key==null||unresolvable.Contains(key))return;
            offscreenDeferred.Remove(key);
            transientRetryFrame[key]=frame+backoffFrames;
        }
        public void MarkUnresolvable(string key){
            if(key==null)return;
            offscreenDeferred.Remove(key);
            transientRetryFrame.Remove(key);
            unresolvable.Add(key);
        }
        public bool CanEnqueue(string key,int frame,bool visible){
            if(key==null||unresolvable.Contains(key))return false;
            if(transientRetryFrame.TryGetValue(key,out int retryAt)){
                if(frame<retryAt)return false;
                transientRetryFrame.Remove(key);
            }
            if(offscreenDeferred.Contains(key)){
                if(!visible)return false;
                offscreenDeferred.Remove(key);
            }
            return true;
        }
    }

    sealed class AsyncOutfitJob {
        public readonly string Key;
        public readonly long Generation;
        public readonly string Shape;
        public readonly Part BaseBody;
        public readonly Part Body;
        public readonly Asset WearingBodyAsset;
        public readonly FitSelection Selection;
        public readonly bool Baby;
        public readonly bool Child;
        public readonly bool PureDetached;
        public readonly bool HasHeadwear;
        public readonly DetachedRowWork[] RowWork;
        public readonly List<AsyncWaiter> Waiters=new();
        public readonly List<PredictedOwner> PredictedOwners=new();
        public FitSubscription Subscription;
        public bool Queued,Completed,Cancelled;
        public DetachedOutfitOutcome Outcome;
        public FitSelection FinalBindSelection;
        public FinalGeometry.Installation FinalInstall;
        public int PendingMeshIndex;
        public int PendingBodyIndex;
        volatile bool workerVisible;

        public bool WorkerVisible => workerVisible;

        public void MarkWorkerVisible(){
            if(workerVisible)return;
            workerVisible=true;
            SolvePacer59.NotifyVisiblePromotion();
        }

        public bool HasVisibleWaiter=>HasLiveVisibleInterest(this);

        public AsyncOutfitJob(string key,long generation,string shape,Part baseBody,FitSelection selection,bool baby,bool child,bool pureDetached,bool hasHeadwear,DetachedRowWork[] rowWork){
            Key=key;Generation=generation;Shape=shape;BaseBody=baseBody;Body=selection.Body;
            WearingBodyAsset=selection.BodyAsset;Selection=selection;Baby=baby;Child=child;
            PureDetached=pureDetached;HasHeadwear=hasHeadwear;RowWork=rowWork;
        }

        public void Cancel(){
            if(Cancelled)return;
            Cancelled=true;
            if(Subscription!=default){
                ClothingWarmMenu59.CancelRuntime(Subscription);
                Subscription=default;
            }
            FinalInstall?.Dispose();
            FinalInstall=null;
        }
    }

    internal sealed class FrameBurstBudget {
        readonly int maxPerFrame;
        int currentFrame=int.MinValue;
        int usedThisFrame;
        public FrameBurstBudget(int maxPerFrame=2){this.maxPerFrame=Math.Max(1,maxPerFrame);}
        public bool TryTake(int frame){
            if(frame!=currentFrame){currentFrame=frame;usedThisFrame=0;}
            if(usedThisFrame>=maxPerFrame)return false;
            usedThisFrame++;
            return true;
        }
    }

    static readonly Dictionary<string,AsyncOutfitJob> activeAsyncJobs=new(StringComparer.Ordinal);
    static bool mayHaveOffscreenWorkers;
    static readonly List<AsyncOutfitJob> readyAsyncJobs=new();
    internal static readonly AsyncKeyStateTracker asyncKeyState=new();
    static readonly FrameBurstBudget provisionalEnqueueBudget=new(maxPerFrame:2);

    static bool IsPredictedOwnerActive(PredictedOwner owner,out Pawn pawn){
        pawn=null;
        if(!owner.PawnRef.TryGetTarget(out pawn)||pawn==null||pawn.Destroyed||!pawn.Spawned)return false;
        if(owner.PreparationRef!=null)return owner.PreparationRef.TryGetTarget(out var prep)&&prep!=null&&prep.NativeCurrent;
        return owner.TrackedJob!=null&&ReferenceEquals(pawn.CurJob,owner.TrackedJob);
    }

    static bool HasLiveVisibleInterest(AsyncOutfitJob job){
        foreach(var w in job.Waiters)
            if(w.Visible&&TryValidateWaiter(w,job.Key,out _,out _,out _))return true;
        foreach(var po in job.PredictedOwners)
            if(IsPredictedOwnerActive(po,out var p)&&IsPawnVisible(p))return true;
        return false;
    }

    static void RemoveActiveJob(AsyncOutfitJob job){
        if(job!=null&&activeAsyncJobs.TryGetValue(job.Key,out var current)&&ReferenceEquals(current,job))
            activeAsyncJobs.Remove(job.Key);
    }

    static void PruneOrphanedActiveJobs(){
        if(activeAsyncJobs.Count==0)return;
        List<AsyncOutfitJob> orphans=null;
        foreach(var job in activeAsyncJobs.Values){
            if(job.Completed||job.Cancelled)continue;
            if(!HasAnyLiveInterest(job))(orphans??=new()).Add(job);
        }
        if(orphans==null)return;
        for(int i=0;i<orphans.Count;i++){
            var job=orphans[i];
            job.Cancel();
            RemoveActiveJob(job);
            Interlocked.Increment(ref OrphanedJobsCancelled);
        }
    }

    // Prevent single-worker priority-inversion deadlock: if an offscreen job is occupying FitWork
    // and would pause under hasVisibleWork, cancel and defer it cleanly so the visible job runs immediately.
    static void PreemptOffscreenJobsForVisible(string excludeKey){
        if(!mayHaveOffscreenWorkers)return;
        List<AsyncOutfitJob> toPreempt=null;
        bool foundOffscreenWorker=false;
        foreach(var job in activeAsyncJobs.Values){
            if(job.Completed||job.Cancelled||job.WorkerVisible)continue;
            foundOffscreenWorker=true;
            if(job.Key!=excludeKey)(toPreempt??=new()).Add(job);
        }
        // Only a newly admitted offscreen job can make an empty search worth repeating.
        // Keep the hint set during cancellation, including any synchronous reentry.
        mayHaveOffscreenWorkers=foundOffscreenWorker;
        if(toPreempt==null)return;
        for(int i=0;i<toPreempt.Count;i++){
            var job=toPreempt[i];
            job.Cancel();
            RemoveActiveJob(job);
            asyncKeyState.MarkOffscreenDeferred(job.Key);
            Interlocked.Increment(ref OffscreenPreemptedForVisible);
        }
    }

    static bool CanUsePureDetachedWorker(FitSelection selection,string shape,bool baby,bool child){
        if(selection.SelectFromSolvedLower)return false;
        int bodySupportCount=0;
        for(int i=0;i<selection.Ordered.Length;i++){
            var row=selection.Ordered[i];
            if(row.Generic||row.Automatic(shape,bodySupportCount))return false;
            var part=row.Part??row.Asset.BaseModel;
            if(part==null||part.anchor=="head")return false;
            if(SeparateCrown(DefDatabase<ThingDef>.GetNamedSilentFail(row.Name),part)?.Crown!=null)return false;
            if(row.Asset.Mount==null&&row.Supports(part)){
                bodySupportCount++;
                if(bodySupportCount>1)return false;
            }
        }
        return true;
    }

    static bool NeedsAsyncWork(FitSelection selection,string shape,bool baby,bool child,bool pureDetached){
        if(selection.Rows.Length==0)return false;
        if(!pureDetached)return true;
        var body=selection.Body;
        for(int i=0;i<selection.Rows.Length;i++){
            var row=selection.Rows[i];
            var part=row.Part;
            if(part==null||row.Asset.Mount!=null||!row.Supports(part))continue;
            var asset=row.Asset;
            if(asset.FitType=="rigid"||(asset.SurfaceDefinitions is {Length:>0}&&asset.SurfaceDefinitions.All(s=>s.material=="metal"&&s.opacity==1)))continue;
            var surfDefs=row.Choice?.SurfaceDefinitions??asset.SurfaceDefinitions;
            var flexible=surfDefs?.Select(s=>OpaqueCloth(s.material)&&s.opacity==1).ToArray();
            bool eligible=flexible?.Any(x=>x)??(asset.YieldingCloth||asset.FitType=="cloth");
            if(eligible&&CapeCollarCoverage59.BodySurfaceEligible(part,body,flexible)){
                if(!CapeCollarCoverage59.TryInstalledBody(part,body,flexible,out _))return true;
            }
        }
        return !baby;
    }

    static void BindOriginalProvisional(Pawn p,Outfit state,FitSelection selection,List<Apparel> worn,string shape,Part baseBody,bool baby,string finalKey){
        var items=new Item[selection.Rows.Length];
        var envelopes=new GarmentEnvelope59[items.Length];
        state.WearingBodyAsset=selection.BodyAsset;
        for(int idx=0;idx<selection.Rows.Length;idx++){
            var row=selection.Rows[idx];
            var a=row.Asset;
            var variant=row.Choice;
            var originalPart=row.Part??row.SolverSource(shape)??a.BaseModel;
            items[idx]=new Item{
                MaterialSlots=variant?.MaterialSlots??a.MaterialSlots,
                SurfaceDefinitions=variant?.SurfaceDefinitions??a.SurfaceDefinitions,
                Apparel=worn[idx],
                Definition=worn[idx].def,
                Asset=a,
                FitLayer=row.Layer,
                Part=originalPart,
                PreContactPart=originalPart,
                Variant="provisional-original",
                FitBasisId=row.VariantId,
                AutoFitSource=row.UsesFitBasisForProfile(shape),
                CoveredTailRoot=row.Covered,
                Surface=variant?.Surface??a.Surfaces.GetValueOrDefault(shape,a.Surface)
            };
            envelopes[idx]=variant==null?a.Envelopes.GetValueOrDefault(shape):variant.Envelopes.GetValueOrDefault(shape);
        }
        state.Hands=baby?null:HandPlacement.BaseBodyPlacement(
            selection.Body,baseBody,items.Any(i=>i.Asset.FoldedHands),
            HandPoses.RadiusFor(baseBody),baseBody.mesh.bounds.size);
        state.Native=null;
        state.WaitingForFit=false;
        state.ProvisionalKey=finalKey;
        state.ProvisionalRevision=state.CombinationRevision;
        state.LastFitRoute="provisional-original";
        BindFinalWearer(p,state,items,envelopes,shape);
        Interlocked.Increment(ref ProvisionalBuilds);
    }

    static void BindCompletedOutfit(Pawn p,Outfit state,FitSelection selection,List<Apparel> worn,CompletedOutfit completed,string shape,string routeOverride=null){
        var items=new Item[completed.Rows.Length];
        state.WearingBodyAsset=completed.WearingBodyAsset;
        for(int i=0;i<completed.Rows.Length;i++){
            var r=completed.Rows[i];
            var asset=selection.Rows[i].Asset;
            items[i]=new Item{
                Apparel=worn[i],
                Definition=worn[i].def,
                Asset=asset,
                FitLayer=selection.Rows[i].Layer,
                Variant=r.Variant,
                FitBasisId=r.FitBasisId,
                AutoFitSource=r.AutoFitSource,
                CoveredTailRoot=r.CoveredTailRoot,
                SurfaceDefinitions=r.SurfaceDefinitions,
                MaterialSlots=r.MaterialSlots,
                Surface=r.Surface,
                Part=r.Part,
                PreContactPart=r.PreContactPart,
                CrownRegion=r.CrownRegion,
                CoveredDrawPart=r.CoveredDrawPart,
                ClosedStandingDrawPart=r.ClosedStandingDrawPart,
                ClosedOtherPoseDrawPart=r.ClosedOtherPoseDrawPart,
                MountPoints=r.MountPoints,
                SoftHair=r.SoftHair
            };
        }
        state.Hands=completed.Hands;
        state.Native=null;
        state.WaitingForFit=false;
        state.ProvisionalKey=null;
        state.LastFitRoute=routeOverride??completed.OriginRoute;
        BindFinalWearer(p,state,items,completed.Envelopes,shape);
        state.DrawItems=state.RejectedOriginals.Count==0?state.Items:state.Items.Concat(state.RejectedOriginals).ToArray();
    }

    static CompletedOutfit CaptureCompletedOutfit(string key,long generation,string shape,Asset wearingBodyAsset,Item[] items,GarmentEnvelope59[] envelopes,HandPlacement.Result hands,string route){
        var rows=new CompletedRow[items.Length];
        for(int i=0;i<items.Length;i++){
            var it=items[i];
            rows[i]=new CompletedRow(
                it.Definition.defName,it.Variant,it.FitBasisId,it.AutoFitSource,it.CoveredTailRoot,
                it.SurfaceDefinitions,it.MaterialSlots,it.Surface,
                it.Part,it.PreContactPart,it.CrownRegion,it.CoveredDrawPart,
                it.ClosedStandingDrawPart,it.ClosedOtherPoseDrawPart,
                it.MountPoints??it.Asset.Mount?.StowedVertices(it.Part),it.SoftHair);
        }
        return new CompletedOutfit(key,generation,shape,wearingBodyAsset,rows,
            envelopes.Where(e=>e!=null).ToArray(),hands,items.Any(i=>i.Part?.anchor=="head"),route);
    }

    static void EnqueueAsyncOutfit(Pawn p,Outfit state,FitSelection selection,List<Apparel> worn,IReadOnlyList<Apparel> inventory,
        string shape,Part baseBody,bool baby,bool child,string finalKey,bool predictedOnly,bool forceVisible=false,StrapPreparation predictedPreparation=null){
        SyncCompletedGeneration();
        PruneOrphanedActiveJobs();
        bool visible=forceVisible||IsPawnVisible(p);
        if(finalKey==null||!asyncKeyState.CanEnqueue(finalKey,Time.frameCount,visible))return;
        if(!visible&&HasBusyVisibleWork())return;
        if(visible)PreemptOffscreenJobsForVisible(finalKey);

        if(activeAsyncJobs.TryGetValue(finalKey,out var existing)){
            if(predictedOnly){
                bool tracked=false;
                foreach(var po in existing.PredictedOwners){
                    if(IsPredictedOwnerActive(po,out var op)&&ReferenceEquals(op,p)){tracked=true;break;}
                }
                if(!tracked)existing.PredictedOwners.Add(new PredictedOwner(p,predictedPreparation));
            }else{
                existing.Waiters.Add(new AsyncWaiter(p,state.CombinationRevision,worn.ToArray(),shape,baseBody,visible));
            }
            if(visible)existing.MarkWorkerVisible();
            return;
        }

        long gen=ClothingFitCache59.Store.ContactGeneration;
        bool pureDetached=CanUsePureDetachedWorker(selection,shape,baby,child);
        bool hasHeadwear=selection.Rows.Any(r=>(r.Part??r.Asset.BaseModel)?.anchor=="head");
        bool inBed=BedRest.InBed(p);
        var invDefs=inventory.Select(a=>a.def.defName).ToArray();
        var visibleDefs=worn.Select(a=>a.def).ToArray();
        var hintOutfit=OutfitKey.Canonical(shape,invDefs);
        DetachedRowWork[] rowWork=null;
        Part[] preInstalledParts=null;
        GarmentEnvelope59[] preInstalledEnvelopes=null;

        if(pureDetached){
            rowWork=new DetachedRowWork[selection.Rows.Length];
            preInstalledParts=new Part[rowWork.Length];
            preInstalledEnvelopes=new GarmentEnvelope59[rowWork.Length];
            var body=selection.Body;
            for(int i=0;i<selection.Rows.Length;i++){
                var row=selection.Rows[i];
                var asset=row.Asset;
                var part=row.Part;
                var surfDefs=row.Choice?.SurfaceDefinitions??asset.SurfaceDefinitions;
                var flexible=surfDefs?.Select(s=>OpaqueCloth(s.material)&&s.opacity==1).ToArray();
                bool rigid=asset.FitType=="rigid"||(surfDefs is {Length:>0}&&surfDefs.All(s=>s.material=="metal"&&s.opacity==1));
                bool needsBodyWork=false;
                if(part!=null&&row.Asset.Mount==null&&row.Supports(part)&&!rigid&&
                   (flexible?.Any(x=>x)??(asset.YieldingCloth||asset.FitType=="cloth"))&&
                   CapeCollarCoverage59.BodySurfaceEligible(part,body,flexible)){
                    if(!CapeCollarCoverage59.TryInstalledBody(part,body,flexible,out var existingPlaced)){
                        // Defer CaptureBodyWork (SHA-256 + buffer clone) to worker ONLY on a .outfit cold miss!
                        needsBodyWork=true;
                    }else{
                        preInstalledParts[i]=existingPlaced;
                        preInstalledEnvelopes[i]=!ReferenceEquals(existingPlaced,part)
                            ?TailEnvelope(existingPlaced,row.Covered,surfDefs,row.Name=="RK_Plate")
                            :(row.Choice==null?asset.Envelopes.GetValueOrDefault(shape):row.Choice.Envelopes.GetValueOrDefault(shape));
                    }
                }
                bool rearBarrier=row.Name=="RK_Plate";
                bool? covered=row.Covered;
                bool[] envOpaque=covered.HasValue||rearBarrier?null:
                    surfDefs?.Select(s=>s.opacity==1&&(OpaqueCloth(s.material)||s.material=="metal")).ToArray();
                rowWork[i]=new DetachedRowWork(i,row,part,flexible,needsBodyWork,covered,rearBarrier,envOpaque);
            }
        }

        var job=new AsyncOutfitJob(finalKey,gen,shape,baseBody,selection,baby,child,pureDetached,hasHeadwear,rowWork);
        if(predictedOnly)job.PredictedOwners.Add(new PredictedOwner(p,predictedPreparation));
        else job.Waiters.Add(new AsyncWaiter(p,state.CombinationRevision,worn.ToArray(),shape,baseBody,visible));
        if(visible)job.MarkWorkerVisible();
        activeAsyncJobs[finalKey]=job;
        if(!visible)mayHaveOffscreenWorkers=true;

        var selectionBody=selection.Body;
        var bodyBounds=selectionBody.CachedBounds;
        var baseBodySize=HandPoses.BaseBody.CachedBounds.size;
        var handBodySize=baseBody.CachedBounds.size;
        float handRadius=HandPoses.RadiusFor(baseBody);
        bool foldedHands=selection.Rows.Any(r=>r.Asset.FoldedHands);
        var store=ClothingFitCache59.Store;

        var status=ClothingWarmMenu59.EnqueueContact("async-outfit/"+finalKey,()=>{
            return token=>{
                token.ThrowIfCancellationRequested();
                using var pacerScope=SolvePacer59.EnterWorkerScope(()=>job.WorkerVisible,token);
                // 1. Hot path: check resident or disk .outfit record first (works for ALL outfits including multi-layer/headwear).
                long finalEpoch=-1;
                var saved=ResidentFinal(finalKey,gen);
                if(saved==null){
                    Interlocked.Increment(ref FinalWorkerReads);
                    saved=FetchFinal(finalKey,gen,token,out finalEpoch);
                }
                token.ThrowIfCancellationRequested();
                if(saved!=null&&store.ContactGeneration==gen){
                    return new DetachedOutfitOutcome(gen,saved,finalEpoch,null,null,null,true,false);
                }

                // Offscreen cold miss under gameplay load: defer without burning CPU/GC allocations.
                // Promotes immediately (frame 0) if the pawn enters 3D draw or later when play is calm.
                if(!job.WorkerVisible&&!SolvePacer59.ShouldStartOffscreenColdSolve()){
                    SolvePacer59.RecordOffscreenColdDeferral();
                    return new DetachedOutfitOutcome(gen,null,finalEpoch,null,null,null,false,false,OffscreenDeferred:true);
                }

                // 2. Cold path for multi-layer/drape/panel/headwear outfits: pre-solve lower body/clothing layers off main thread!
                if(!pureDetached){
                    var workerTemp=new Outfit{Predicting=false};
                    try{
                        foreach(var _ in Assemble(null,null,null,shape,baseBody,workerTemp,null,
                            forceSync:true,workerAssemble:true,prebuiltSelection:selection,
                            workerBaby:baby,workerChild:child,workerInBed:inBed,
                            workerInventoryDefs:invDefs,workerDefinitions:visibleDefs,workerToken:token)){}
                    }catch(Exception ex) when(ex is not OperationCanceledException){
                        return new DetachedOutfitOutcome(gen,null,finalEpoch,null,null,null,false,false,WorkerFailed:true,WorkerError:ex.GetType().Name+": "+ex.Message);
                    }
                    token.ThrowIfCancellationRequested();
                    var kind=ClassifyWorkerAssemble(workerTemp.WaitingForFit,workerTemp.AutoFailure,workerTemp.Items.Length==visibleDefs.Length);
                    if(kind==WorkerOutcomeKind.Waiting)
                        return new DetachedOutfitOutcome(gen,null,finalEpoch,null,null,null,false,false,WorkerWaiting:true);
                    if(kind==WorkerOutcomeKind.Failed)
                        return new DetachedOutfitOutcome(gen,null,finalEpoch,null,null,null,false,false,WorkerFailed:true);
                    var unmaterialized=new List<Part>();
                    var seenParts=new HashSet<Part>();
                    void CollectPart(Part part){
                        if(part==null||!seenParts.Add(part))return;
                        if(!part.HasMesh)unmaterialized.Add(part);
                        if(downedParts.TryGetValue(part,out var d)&&d!=null&&seenParts.Add(d)&&!d.HasMesh)unmaterialized.Add(d);
                    }
                    foreach(var it in workerTemp.Items){
                        CollectPart(it.Part);CollectPart(it.PreContactPart);CollectPart(it.CrownRegion);
                        CollectPart(it.CoveredDrawPart);CollectPart(it.ClosedStandingDrawPart);CollectPart(it.ClosedOtherPoseDrawPart);
                    }
                    if(hasHeadwear){
                        return new DetachedOutfitOutcome(gen,null,finalEpoch,null,null,null,false,true,null,unmaterialized.ToArray(),NeedsHeadwearFinish:true);
                    }
                    Interlocked.Increment(ref WorkerMultiLayerSolves);
                    return new DetachedOutfitOutcome(gen,null,finalEpoch,null,workerTemp.Envelopes,workerTemp.Hands,false,true,workerTemp,unmaterialized.ToArray());
                }
                var bodyOutcomes=new CapeCollarCoverage59.DetachedBodyOutcome[rowWork.Length];
                var envelopes=new GarmentEnvelope59[rowWork.Length];
                var handClothes=new List<HandPlacement.DetachedPart>(rowWork.Length);
                bool anyDisk=false,anySolved=false;
                for(int i=0;i<rowWork.Length;i++){
                    token.ThrowIfCancellationRequested();
                    SolvePacer59.PaceWorker(token);
                    var rw=rowWork[i];
                    var sourceHand=rw.SourcePart!=null&&rw.Row.Supports(rw.SourcePart)?HandPlacement.CaptureDetached(rw.SourcePart):null;
                    if(rw.NeedsBodyWork){
                        var bodyWork=CapeCollarCoverage59.CaptureBodyWork(rw.SourcePart,selectionBody,rw.Flexible,hintOutfit);
                        var outcome=CapeCollarCoverage59.ResolveBodyWork(bodyWork,store,gen,token);
                        bodyOutcomes[i]=outcome;
                        if(outcome.DiskHit)anyDisk=true; else anySolved=true;
                        if(outcome.Positions!=null){
                            envelopes[i]=GarmentEnvelope59.BuildDetached(outcome.Positions,rw.Row.Part.Topology,
                                rw.CoveredTailRoot,rw.RearRootBarrier,rw.EnvelopeOpaque,token);
                            if(sourceHand!=null)handClothes.Add(new HandPlacement.DetachedPart(outcome.Positions,sourceHand.SubMeshIndices));
                        }else{
                            envelopes[i]=rw.Row.Choice==null?rw.Row.Asset.Envelopes.GetValueOrDefault(shape):rw.Row.Choice.Envelopes.GetValueOrDefault(shape);
                            if(sourceHand!=null)handClothes.Add(sourceHand);
                        }
                    }else{
                        envelopes[i]=preInstalledEnvelopes[i]??(rw.Row.Choice==null?rw.Row.Asset.Envelopes.GetValueOrDefault(shape):rw.Row.Choice.Envelopes.GetValueOrDefault(shape));
                        var hp=preInstalledParts[i]!=null?HandPlacement.CaptureDetached(preInstalledParts[i]):sourceHand;
                        if(hp!=null)handClothes.Add(hp);
                    }
                }
                HandPlacement.Result hands=null;
                if(!baby){
                    SolvePacer59.PaceWorker(token);
                    var detachedBody=HandPlacement.CaptureDetached(selectionBody);
                    hands=HandPlacement.BuildDetached(bodyBounds,baseBodySize,detachedBody,handClothes,foldedHands,handRadius,handBodySize,null);
                }
                token.ThrowIfCancellationRequested();
                return new DetachedOutfitOutcome(gen,null,finalEpoch,bodyOutcomes,envelopes,hands,anyDisk,anySolved);
            };
        },result=>{
            job.Subscription=default;
            if(job.Cancelled||result.Install is not DetachedOutfitOutcome outcome||outcome.Generation!=ClothingFitCache59.Store.ContactGeneration){
                RemoveActiveJob(job);
                if(!job.Cancelled){
                    if(result.State is WorkState.Cancelled or WorkState.Deadline or WorkState.NoCapacity or WorkState.Unready){
                        asyncKeyState.MarkTransientRetry(finalKey,Time.frameCount);
                    }else{
                        asyncKeyState.MarkUnresolvable(finalKey);
                        foreach(var w in job.Waiters)
                            if(TryValidateWaiter(w,finalKey,out _,out var st,out _))st.ProvisionalKey=null;
                        Log.Warning("[Clothing59] Async outfit worker faulted ("+result.State+") for "+finalKey);
                    }
                }
                return;
            }
            job.Outcome=outcome;
            job.Completed=true;
            readyAsyncJobs.Add(job);
        },out var sub);

        if(status==WorkState.Queued){
            job.Subscription=sub;
            job.Queued=true;
        }else{
            RemoveActiveJob(job);
        }
    }

    static void EnqueueFinalWriteBack(string finalKey,FinalGeometry graph,long expectedEpoch,string shape,Part baseBody,FitSelection selection){
        if(graph==null||expectedEpoch<0)return;
        var store=ClothingFitCache59.Store;
        long gen=store.ContactGeneration;
        var ordered=selection.Rows.Select(r=>r.Name).ToArray();
        string broad=OutfitHint(null,null,ordered);
        string exact=OutfitHint(shape,baseBody?.mesh.name,ordered);
        ClothingWarmMenu59.EnqueueContact("outfit-writeback/"+finalKey,()=>token=>{
            var res=PrepareMenuFinal(finalKey,graph,broad,exact,expectedEpoch)(token);
            if(res is FinalWriteResult {Durable:true,DiskHit:false})Interlocked.Increment(ref LiveFinalWrites);
            return res;
        },res=>{
            if(res.Install is FinalWriteResult {Durable:true})asyncKeyState.ClearKey(finalKey);
        },out _);
    }

    static bool HasAnyLiveInterest(AsyncOutfitJob job){
        foreach(var po in job.PredictedOwners)if(IsPredictedOwnerActive(po,out _))return true;
        foreach(var w in job.Waiters)if(TryValidateWaiter(w,job.Key,out _,out _,out _))return true;
        return false;
    }

    internal static void PumpAsyncOutfits(){
        if(!Enabled||!PlaybackMod.Enabled)return;
        SyncCompletedGeneration();
        PruneOrphanedActiveJobs();
        if(readyAsyncJobs.Count==0)return;

        // Prioritize visible jobs ahead of off-screen jobs; budget at most 1 main-thread install slice per frame.
        int pick=0;
        for(int i=0;i<readyAsyncJobs.Count;i++){
            if(readyAsyncJobs[i].HasVisibleWaiter){pick=i;break;}
        }
        var job=readyAsyncJobs[pick];
        if(job.Cancelled||job.Generation!=completedGeneration){
            readyAsyncJobs.RemoveAt(pick);
            RemoveActiveJob(job);
            job.FinalInstall?.Dispose();
            return;
        }

        // Discard work cleanly if all waiters unequipped/changed before install finished.
        if(!HasAnyLiveInterest(job)){
            readyAsyncJobs.RemoveAt(pick);
            RemoveActiveJob(job);
            job.FinalInstall?.Dispose();
            if(job.Waiters.Count>0)Interlocked.Add(ref StaleCommitsRejected,job.Waiters.Count);
            return;
        }

        var outcome=job.Outcome;
        // Handle cheap zero-cost offscreen deferral immediately without consuming a main-thread install slot.
        if(outcome is {OffscreenDeferred:true}){
            readyAsyncJobs.RemoveAt(pick);
            RemoveActiveJob(job);
            if(job.HasVisibleWaiter){
                // Pawn became visible while worker was returning: immediately re-enqueue as visible!
                foreach(var waiter in job.Waiters){
                    if(TryValidateWaiter(waiter,job.Key,out var wp,out var wst,out _)){
                        EnsureProvisionalQueued(wp,wst);
                        break;
                    }
                }
            }else{
                asyncKeyState.MarkOffscreenDeferred(job.Key);
            }
            return;
        }

        if(!SolvePacer59.TryReserveMainThreadSlice(job.HasVisibleWaiter))return;
        CompletedOutfit completed=null;

        // Path A: Hot .outfit record hit — separate BeginInstall, each Advance() mesh upload, and Commit across frames.
        if(outcome?.SavedFinal!=null){
            if(job.FinalBindSelection==null){
                job.FinalBindSelection=new FitSelection(job.Shape,job.Selection.Rows.Select(r=>r.Name).ToArray(),
                    job.Selection.Rows.Select(r=>DefDatabase<ThingDef>.GetNamedSilentFail(r.Name)).ToArray(),
                    null,job.BaseBody,true,bindFinal:true);
                job.FinalInstall=outcome.SavedFinal.BeginInstall(job.FinalBindSelection,job.Shape,job.BaseBody);
                if(job.FinalInstall==null){
                    readyAsyncJobs.RemoveAt(pick);
                    RemoveActiveJob(job);
                    asyncKeyState.MarkTransientRetry(job.Key,Time.frameCount);
                    return;
                }
                if(!job.FinalInstall.Complete)return; // Run first Advance() Unity mesh upload on the next frame!
            }
            if(!job.FinalInstall.Complete&&!job.FinalInstall.Failed){
                job.FinalInstall.Advance();
                return; // Keep Commit + BindCompletedOutfit on the following frame rather than stacking on Unity Mesh upload!
            }
            readyAsyncJobs.RemoveAt(pick);
            RemoveActiveJob(job);
            if(job.FinalInstall.Failed){
                job.FinalInstall.Dispose();
                job.FinalInstall=null;
                asyncKeyState.MarkTransientRetry(job.Key,Time.frameCount);
                return;
            }
            var bindSel=job.FinalBindSelection;
            var tempItems=new Item[bindSel.Rows.Length];
            var tempEnvelopes=new GarmentEnvelope59[bindSel.Rows.Length];
            for(int i=0;i<bindSel.Rows.Length;i++){
                var row=bindSel.Rows[i];
                tempItems[i]=new Item{Definition=DefDatabase<ThingDef>.GetNamedSilentFail(row.Name),Asset=row.Asset,FitLayer=row.Layer};
            }
            bool committed=job.FinalInstall.Commit(tempItems,tempEnvelopes,out var restoredHands);
            job.FinalInstall.Dispose();
            job.FinalInstall=null;
            if(committed){
                asyncKeyState.ClearKey(job.Key);
                Interlocked.Increment(ref FinalDiskHits);
                completed=CaptureCompletedOutfit(job.Key,job.Generation,job.Shape,bindSel.BodyAsset,
                    tempItems,tempEnvelopes,restoredHands,"final-disk");
                RememberCompletedOutfit(completed);
            }else{
                asyncKeyState.MarkTransientRetry(job.Key,Time.frameCount);
            }
        }
        // Path B: Pure detached cold/space-saving solve — materialize at most 1 new body mesh per frame, then commit on next frame.
        else if(job.PureDetached&&outcome!=null){
            var selection=job.Selection;
            while(job.PendingBodyIndex<selection.Rows.Length){
                int idx=job.PendingBodyIndex++;
                var rw=job.RowWork[idx];
                if(rw.NeedsBodyWork&&outcome.BodyOutcomes[idx]!=null&&
                   !CapeCollarCoverage59.TryInstalledBody(rw.Row.Part,selection.Body,rw.Flexible,out _)){
                    var placed=CapeCollarCoverage59.PublishBodyWork(rw.Row.Part,selection.Body,rw.Flexible,outcome.BodyOutcomes[idx]);
                    if(!ReferenceEquals(rw.Row.Part,placed)){
                        if(downedParts.TryGetValue(rw.Row.Part,out var downed))downedParts.AddOrUpdate(placed,downed);
                        if(FollowsBreast(rw.Row.Part))breastParts.TryAdd(placed,breastMotionMarker);
                        return; // Keep FinalGeometry.Capture + BindCompletedOutfit on the next frame!
                    }
                }
            }
            readyAsyncJobs.RemoveAt(pick);
            RemoveActiveJob(job);
            var rows=new CompletedRow[selection.Rows.Length];
            var fullEnvelopes=new GarmentEnvelope59[selection.Rows.Length];
            var captureItems=new Item[selection.Rows.Length];
            var handSources=new List<Part>(selection.Rows.Length+1){selection.Body};
            for(int i=0;i<selection.Rows.Length;i++){
                var rw=job.RowWork[i];
                var row=rw.Row;
                var asset=row.Asset;
                var variant=row.Choice;
                var part=row.Part;
                if(part!=null&&row.Asset.Mount==null&&row.Supports(part)&&
                   CapeCollarCoverage59.TryInstalledBody(part,selection.Body,rw.Flexible,out var existing)){
                    part=existing;
                }
                if(part!=null&&row.Supports(part))handSources.Add(part);
                fullEnvelopes[i]=outcome.Envelopes[i];
                var mountPts=asset.Mount?.StowedVertices(part);
                rows[i]=new CompletedRow(
                    row.Name,"base",row.VariantId,row.UsesFitBasisForProfile(job.Shape),row.Covered,
                    variant?.SurfaceDefinitions??asset.SurfaceDefinitions,
                    variant?.MaterialSlots??asset.MaterialSlots,
                    variant?.Surface??asset.Surfaces.GetValueOrDefault(job.Shape,asset.Surface),
                    part,part,null,null,null,null,mountPts,null);
                captureItems[i]=new Item{
                    Definition=DefDatabase<ThingDef>.GetNamedSilentFail(row.Name),Asset=asset,FitLayer=row.Layer,
                    Variant="base",FitBasisId=row.VariantId,AutoFitSource=row.UsesFitBasisForProfile(job.Shape),
                    CoveredTailRoot=row.Covered,SurfaceDefinitions=rows[i].SurfaceDefinitions,
                    MaterialSlots=rows[i].MaterialSlots,Surface=rows[i].Surface,
                    Part=part,PreContactPart=part,MountPoints=mountPts
                };
            }
            var hands=outcome.Hands==null?null:outcome.Hands with {Sources=handSources.ToArray()};
            string route=outcome.AnyDiskHit&&!outcome.AnySolved?"space-saving-disk":outcome.AnySolved?"space-saving-solved":"resident";
            if(outcome.AnyDiskHit)Interlocked.Increment(ref SpaceSavingDiskHits);
            if(outcome.AnySolved)Interlocked.Increment(ref SpaceSavingSolves);
            completed=new CompletedOutfit(job.Key,job.Generation,job.Shape,job.WearingBodyAsset,rows,
                fullEnvelopes.Where(e=>e!=null).ToArray(),hands,false,route);
            RememberCompletedOutfit(completed);
            // Persist .outfit asynchronously on worker so subsequent sessions hit hot .outfit directly.
            if(outcome.FinalDiskEpoch>=0){
                var graph=FinalGeometry.Capture(selection,job.Shape,job.BaseBody,captureItems,fullEnvelopes,hands);
                EnqueueFinalWriteBack(job.Key,graph,outcome.FinalDiskEpoch,job.Shape,job.BaseBody,selection);
            }
        }
        // Path C1: Multi-layer / drape / panel solved off main thread — materialize at most 1 Unity mesh per frame, then commit on next frame!
        else if(outcome?.WorkerAssembled!=null){
            var pending=outcome.PendingMeshes;
            if(pending!=null&&job.PendingMeshIndex<pending.Length){
                pending[job.PendingMeshIndex++].EnsureMesh();
                return; // Next mesh upload or Commit/Capture on the following frame!
            }
            readyAsyncJobs.RemoveAt(pick);
            RemoveActiveJob(job);
            var temp=outcome.WorkerAssembled;
            completed=CaptureCompletedOutfit(job.Key,job.Generation,job.Shape,temp.WearingBodyAsset,
                temp.Items,temp.Envelopes,temp.Hands,"worker-multilayer");
            RememberCompletedOutfit(completed);
            if(outcome.FinalDiskEpoch>=0){
                var graph=FinalGeometry.Capture(job.Selection,job.Shape,job.BaseBody,temp.Items,temp.Envelopes,temp.Hands);
                EnqueueFinalWriteBack(job.Key,graph,outcome.FinalDiskEpoch,job.Shape,job.BaseBody,job.Selection);
            }
        }
        // Path C2: Worker waiting/failure or headwear finish (lower body/clothing layers already pre-solved off main thread).
        else{
            if(outcome is {NeedsHeadwearFinish:true,PendingMeshes.Length:>0}&&job.PendingMeshIndex<outcome.PendingMeshes.Length){
                outcome.PendingMeshes[job.PendingMeshIndex++].EnsureMesh();
                return; // Budget 1 mesh/frame before headwear finish!
            }
            readyAsyncJobs.RemoveAt(pick);
            RemoveActiveJob(job);
            // Always check transient waiting BEFORE permanent failure so temporary waiting never poisons unresolvable keys.
            if(outcome is {WorkerWaiting:true}){
                asyncKeyState.MarkTransientRetry(job.Key,Time.frameCount);
                return;
            }
            if(outcome is {WorkerFailed:true}){
                if(!string.IsNullOrEmpty(outcome.WorkerError))
                    Log.Warning("[Clothing59] Async workerAssemble failed for "+job.Key+": "+outcome.WorkerError);
                asyncKeyState.MarkUnresolvable(job.Key);
                foreach(var waiter in job.Waiters)
                    if(TryValidateWaiter(waiter,job.Key,out _,out var st,out _))st.ProvisionalKey=null;
                return;
            }
            if(!job.HasVisibleWaiter){
                asyncKeyState.MarkOffscreenDeferred(job.Key);
                return;
            }
            bool attempted=false;
            foreach(var waiter in job.Waiters){
                if(!TryValidateWaiter(waiter,job.Key,out var pawn,out var state,out var currentVisible))continue;
                attempted=true;
                var temp=new Outfit{Predicting=false,Box=state.Box,ShowOriginalOnFitRejection=state.ShowOriginalOnFitRejection,UseCartonForMissing=state.UseCartonForMissing};
                foreach(var req in Assemble(pawn,currentVisible,pawn.apparel.WornApparel,job.Shape,job.BaseBody,temp,null,forceSync:true)){}
                var finishKind=ClassifyWorkerAssemble(temp.WaitingForFit,temp.AutoFailure,temp.Items.Length==currentVisible.Count);
                if(finishKind==WorkerOutcomeKind.Ready){
                    asyncKeyState.ClearKey(job.Key);
                    completed=CaptureCompletedOutfit(job.Key,job.Generation,job.Shape,temp.WearingBodyAsset,temp.Items,temp.Envelopes,temp.Hands,"cold-headwear");
                    RememberCompletedOutfit(completed);
                    if(outcome!=null&&outcome.FinalDiskEpoch>=0){
                        var graph=FinalGeometry.Capture(job.Selection,job.Shape,job.BaseBody,temp.Items,temp.Envelopes,temp.Hands);
                        EnqueueFinalWriteBack(job.Key,graph,outcome.FinalDiskEpoch,job.Shape,job.BaseBody,job.Selection);
                    }
                }else if(finishKind==WorkerOutcomeKind.Waiting){
                    asyncKeyState.MarkTransientRetry(job.Key,Time.frameCount);
                }else{
                    asyncKeyState.MarkUnresolvable(job.Key);
                    state.ProvisionalKey=null;
                }
                break;
            }
            if(completed==null&&!attempted){
                asyncKeyState.MarkTransientRetry(job.Key,Time.frameCount);
            }
        }

        if(completed==null)return;
        foreach(var po in job.PredictedOwners)
            if(po.PawnRef.TryGetTarget(out var owner)&&owner!=null&&!owner.Destroyed)preparedKeysByPawn[owner]=(job.Key,job.Generation);

        foreach(var waiter in job.Waiters){
            if(!TryValidateWaiter(waiter,job.Key,out var pawn,out var state,out var currentVisible)){
                Interlocked.Increment(ref StaleCommitsRejected);
                continue;
            }
            BindCompletedOutfit(pawn,state,job.Selection,currentVisible,completed,job.Shape);
            state.LastBuildFrame=Time.frameCount;
            Interlocked.Increment(ref AsyncCommitsAccepted);
        }
    }

    static bool TryValidateWaiter(AsyncWaiter waiter,string expectedKey,out Pawn pawn,out Outfit state,out List<Apparel> currentVisible){
        pawn=null;state=null;currentVisible=null;
        if(!waiter.PawnRef.TryGetTarget(out pawn)||pawn==null||pawn.Destroyed||!pawn.Spawned||pawn.apparel==null)return false;
        if(!outfits.TryGetValue(pawn,out state))return false;
        if(state.CombinationRevision!=waiter.CombinationRevision||state.ProvisionalKey!=expectedKey)return false;
        if(BodyProfile53.Read(pawn).Shape!=waiter.Shape||!ReferenceEquals(CurrentOutfitBody(pawn),waiter.BaseBody))return false;
        var vis=ApparelVisibility59.Get(pawn).Visible;
        if(vis.Count!=waiter.VisibleApparel.Length)return false;
        for(int i=0;i<vis.Count;i++)if(!ReferenceEquals(vis[i],waiter.VisibleApparel[i]))return false;
        currentVisible=vis;
        return true;
    }

    static void EnsureProvisionalQueued(Pawn p,Outfit state){
        if(state.ProvisionalKey==null)return;
        // 1. Always bind a now-ready resident outfit immediately (never delayed by prior offscreen/transient deferral).
        if(TryGetCompletedOutfit(state.ProvisionalKey,state.Shown.Count,out var ready)){
            var sel=new FitSelection(state.Shape,state.Shown.Select(a=>a.def.defName).ToArray(),
                state.Shown.Select(a=>a.def).ToArray(),null,state.BaseBody,state.Box==null);
            BindCompletedOutfit(p,state,sel,state.Shown,ready,state.Shape);
            state.LastBuildFrame=Time.frameCount;
            Interlocked.Increment(ref AsyncCommitsAccepted);
            return;
        }
        // 2. Always promote an active in-flight job to Visible immediately on Draw (and preempt any offscreen blocker).
        if(activeAsyncJobs.TryGetValue(state.ProvisionalKey,out var job)){
            bool found=false;
            foreach(var w in job.Waiters){
                if(w.PawnRef.TryGetTarget(out var wp)&&ReferenceEquals(wp,p)&&w.CombinationRevision==state.CombinationRevision){
                    w.Visible=true;found=true;break;
                }
            }
            if(!found)job.Waiters.Add(new AsyncWaiter(p,state.CombinationRevision,state.Shown.ToArray(),state.Shape,state.BaseBody,true));
            job.MarkWorkerVisible();
            PreemptOffscreenJobsForVisible(job.Key);
            return;
        }
        // 3. Stop retrying deterministically unresolvable keys until cache write or generation change.
        if(asyncKeyState.IsUnresolvable(state.ProvisionalKey)){
            state.ProvisionalKey=null;
            return;
        }
        // 4. Visible Draw promotes offscreen-deferred keys with bounded per-frame burst cap (max 2 new enqueues/frame)
        //    so a multi-pawn camera pan spreads FitSelection/enqueue work cleanly across consecutive frames.
        if(!asyncKeyState.CanEnqueue(state.ProvisionalKey,Time.frameCount,visible:true))return;
        if(!provisionalEnqueueBudget.TryTake(Time.frameCount)){
            Interlocked.Increment(ref ProvisionalEnqueueDeferred);
            return;
        }
        var definitions=state.Shown.Select(a=>a.def).ToArray();
        var selection=new FitSelection(state.Shape,definitions.Select(d=>d.defName).ToArray(),definitions,null,state.BaseBody,state.Box==null);
        EnqueueAsyncOutfit(p,state,selection,state.Shown,p.apparel.WornApparel,state.Shape,state.BaseBody,
            BabyBody58.IsBaby(p),ChildBody57.IsChild(p),state.ProvisionalKey,predictedOnly:false,forceVisible:true);
    }

    internal static object ReviewSpaceSavingCounters()=>new{
        finalDiskHits=Interlocked.Read(ref FinalDiskHits),
        finalWorkerReads=Interlocked.Read(ref FinalWorkerReads),
        finalDirectReads=Interlocked.Read(ref FinalDirectReads),
        liveFinalWrites=Interlocked.Read(ref LiveFinalWrites),
        spaceSavingDiskHits=Interlocked.Read(ref SpaceSavingDiskHits),
        spaceSavingSolves=Interlocked.Read(ref SpaceSavingSolves),
        workerMultiLayerSolves=Interlocked.Read(ref WorkerMultiLayerSolves),
        provisionalBuilds=Interlocked.Read(ref ProvisionalBuilds),
        asyncCommitsAccepted=Interlocked.Read(ref AsyncCommitsAccepted),
        staleCommitsRejected=Interlocked.Read(ref StaleCommitsRejected),
        sharedOutfitHits=Interlocked.Read(ref SharedOutfitHits),
        orphanedJobsCancelled=Interlocked.Read(ref OrphanedJobsCancelled),
        offscreenPreemptedForVisible=Interlocked.Read(ref OffscreenPreemptedForVisible),
        provisionalEnqueueDeferred=Interlocked.Read(ref ProvisionalEnqueueDeferred),
        bodyResidentInstalls=CapeCollarCoverage59.BodyResidentInstalls,
        bodyDirectDiskInstalls=CapeCollarCoverage59.BodyDirectDiskInstalls,
        bodyWorkerInstalls=CapeCollarCoverage59.BodyWorkerInstalls,
        bodyWorkerEvaluations=CapeCollarCoverage59.BodyWorkerEvaluations,
        bodyOwnerFallbacks=CapeCollarCoverage59.BodyOwnerFallbacks,
        activeAsyncJobs=activeAsyncJobs.Count,
        completedOutfits=completedOutfits.Count,
        pacerWorkerYields=SolvePacer59.Core.WorkerYields,
        pacerWorkerYieldMs=SolvePacer59.Core.WorkerYieldMs,
        pacerWorkerOvershootYields=SolvePacer59.Core.WorkerOvershootYields,
        pacerOffscreenPauseSlices=SolvePacer59.Core.OffscreenPauseSlices,
        pacerMainDeferredVisible=SolvePacer59.Core.MainDeferredVisible,
        pacerMainDeferredOffscreen=SolvePacer59.Core.MainDeferredOffscreen,
        pacerMainBudgetSkippedSameFrame=SolvePacer59.Core.MainBudgetSkippedSameFrame,
        pacerOffscreenColdDeferrals=SolvePacer59.Core.OffscreenColdDeferrals,
        pacerBaselineFrameMs=Math.Round(SolvePacer59.Core.BaselineFrameMs,2)
    };
    internal static object ReviewPacerSnapshot()=>SolvePacer59.Snapshot();
}
