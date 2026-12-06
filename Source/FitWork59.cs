#nullable enable
using System.Collections.Immutable;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace RatkinFacePlaybackTest.ClothingCache;

public readonly record struct OutfitKey(string Shape, string OrderedDefs) {
    public static OutfitKey Of(string shape, IEnumerable<string> orderedDefs) =>
        new(shape, string.Join("\n", orderedDefs));
    internal static OutfitKey Canonical(string shape,IEnumerable<string> defs) =>
        Of(shape,defs.Order(StringComparer.Ordinal));
}
public readonly record struct Box(Vector3 Min, Vector3 Max) {
    public bool Near(Box other, float margin) {
        var a = Max + new Vector3(margin);
        var b = other.Max + new Vector3(margin);
        return a.X >= other.Min.X && a.Y >= other.Min.Y && a.Z >= other.Min.Z &&
               b.X >= Min.X && b.Y >= Min.Y && b.Z >= Min.Z;
    }
}
public sealed record Garment(string Def, string Shape, double Layer, ulong Zones, Box Bounds, int Triangles);
// Filled by the owner thread from the currently active Defs and immutable loaded 3D assets.
public static class WarmIndex {
    public static IReadOnlyList<OutfitKey> Rank(IEnumerable<Garment> active,
        Func<string, string, string, bool> canWear, IEnumerable<OutfitKey> recent,
        int budget = 24, int neighboursPerRegion = 16) {
        if (budget <= 0 || neighboursPerRegion <= 0) return Array.Empty<OutfitKey>();
        var assets = active.Where(x => x.Zones != 0 && x.Triangles > 0).ToArray();
        var available = assets.Select(x => (x.Shape,x.Def)).ToHashSet();
        var seen = new HashSet<OutfitKey>();
        var result = new List<OutfitKey>();
        foreach (var prior in recent) {
            var defs = prior.OrderedDefs.Split('\n');
            var key = OutfitKey.Canonical(prior.Shape,defs);
            if (defs.Length < 2 || defs.Length > 12 || defs.Distinct().Count() != defs.Length ||
                defs.Any(def => !available.Contains((key.Shape,def)))) continue;
            if (defs.SelectMany((a,i) => defs.Skip(i+1).Select(b => (a,b)))
                .All(pair => canWear(key.Shape,pair.a,pair.b)) && seen.Add(key)) result.Add(key);
            if (result.Count == budget) return result;
        }
        var pairs = new Dictionary<OutfitKey,long>();
        var bins = new Dictionary<(string Shape,int Zone),List<Garment>>();
        foreach (var item in assets.OrderByDescending(x => x.Triangles)
            .ThenBy(x => x.Shape,StringComparer.Ordinal).ThenBy(x => x.Def,StringComparer.Ordinal)) {
            var close = new HashSet<Garment>();
            for (int zone = 0; zone < 64; zone++) {
                if ((item.Zones & (1UL << zone)) == 0) continue;
                if (!bins.TryGetValue((item.Shape,zone),out var bin)) {
                    bin = new List<Garment>();
                    bins.Add((item.Shape,zone),bin);
                }
                close.UnionWith(bin);
                if (bin.Count < neighboursPerRegion) bin.Add(item);
            }
            foreach (var other in close) {
                if (item.Def == other.Def ||
                    !item.Bounds.Near(other.Bounds,.015f) || !canWear(item.Shape,item.Def,other.Def)) continue;
                var key = OutfitKey.Canonical(item.Shape,new[]{item.Def,other.Def});
                if (!seen.Contains(key)) pairs.TryAdd(key,(long)item.Triangles + other.Triangles);
            }
        }
        result.AddRange(pairs.OrderByDescending(p=>p.Value).ThenBy(p=>p.Key.Shape,StringComparer.Ordinal)
            .ThenBy(p=>p.Key.OrderedDefs,StringComparer.Ordinal).Take(budget-result.Count).Select(p=>p.Key));
        return result;
    }
}
public sealed class Geometry {
    public ImmutableArray<Vector3> Positions { get; }
    public ImmutableArray<Vector3> Normals { get; }
    public ImmutableArray<int> Indices { get; }
    public string Fingerprint { get; }
    public Geometry(IEnumerable<Vector3> positions, IEnumerable<Vector3> normals, IEnumerable<int> indices,
        string importIdentity) {
        Positions = positions.ToImmutableArray();
        Normals = normals.ToImmutableArray();
        Indices = indices.ToImmutableArray();
        if (Positions.Length == 0 || Normals.Length != Positions.Length || Indices.Length % 3 != 0 ||
            !Positions.All(Finite) || !Normals.All(Finite) || Indices.Any(i=>i<0||i>=Positions.Length))
            throw new InvalidDataException("Invalid fit geometry");
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(importIdentity); // Source package/asset, anchor and submesh boundaries.
        writer.Write(Positions.Length);
        foreach (var v in Positions.Concat(Normals)) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); }
        writer.Write(Indices.Length);
        foreach (int index in Indices) writer.Write(index);
        writer.Flush();
        Fingerprint = Convert.ToHexString(SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length)));
    }
    internal static bool Finite(Vector3 value) =>
        float.IsFinite(value.X)&&float.IsFinite(value.Y)&&float.IsFinite(value.Z);
}
// The owner resolves the exact outfit and policies in the same order as the renderer.
// A solver must receive every lower layer and the body, including selected variants.
public sealed record FitInput(string Solver, string Engine, string Decisions, OutfitKey Outfit,
    Geometry Source, Geometry Body, ImmutableArray<Geometry> Lower) {
    public FitReceipt? Receipt { get; init; }
    // Identity caching keeps record equality and with-copies independent of prior key reads.
    static readonly ConditionalWeakTable<FitInput, Lazy<string>> keys = new();
    public string Key => keys.GetValue(this, static input => new Lazy<string>(input.ComputeKey)).Value;
    private string ComputeKey() {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (var component in new[]{Solver,Engine,Decisions,Outfit.Shape,Outfit.OrderedDefs,
                Source.Fingerprint,Body.Fingerprint}) writer.Write(component);
        writer.Write(Receipt?.Signature??"");
        writer.Write(Lower.Length);
        foreach (var part in Lower) writer.Write(part.Fingerprint);
        writer.Flush();
        return Convert.ToHexString(SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length)));
    }
}
public sealed record FitOutput(bool Passed, ImmutableArray<Vector3> Positions, ImmutableArray<Vector3> Normals) {
    public bool ValidFor(int count) => Passed && Positions.Length == count && Normals.Length == count &&
        Positions.All(Geometry.Finite) && Normals.All(Geometry.Finite);
}
// Solver implementations may only use these snapshots. A non-passing geometry is never published.
public interface IFitKernel {
    string CacheContract {get;}
    FitOutput Solve(FitInput input, CancellationToken cancellation);
}
public enum WorkState { Queued, Disk, Solved, MemoryOnly, Rejected, Cancelled, Deadline, NoCapacity, Unready, PersistenceQueued }
public interface IFitInstallData {}
public interface IFitPrepareInstall {
    IFitInstallData PrepareInstall(FitInput input,FitOutput output,CancellationToken token);
}
public readonly record struct WorkResult(WorkState State, FitOutput? Output, IFitInstallData? Install=null){
    internal Task<FitWriteOutcome>? WriteCompletion {get;init;}
    internal long WriteEpoch {get;init;}
    internal PanelWriteReplay? Publication {get;init;}
    // Persistence bookkeeping is separate from the public result's value semantics.
    public bool Equals(WorkResult other)=>State==other.State&&Equals(Output,other.Output)&&Equals(Install,other.Install);
    public override int GetHashCode()=>HashCode.Combine(State,Output,Install);
}
public sealed class FitWork {
    readonly int owner = Environment.CurrentManagedThreadId;
    readonly FitStore store;
    readonly IFitKernel kernel;
    readonly Queue<(FitInput Input,string Key)> runtime = new();
    readonly Queue<(FitInput Input,string Key)> warm = new();
    readonly HashSet<string> queued = new();
    const int MaxQueued = 24;
    sealed record Solved(string Key,WorkResult Result,string? Address=null,long Epoch=-1,
        PanelWriteReplay? Publication=null,Task<FitWriteOutcome>? Pending=null);
    sealed record Writing(string Key,WorkResult Result,Task<FitWriteOutcome> Completion,
        CancellationTokenSource Scope,bool Warm,long Generation);
    readonly List<Writing> writing=new();
    readonly Queue<PanelWriteReplay> replay=new();
    long replayBytes;
    internal int DeferredWrites=>replay.Count;
    internal long DeferredBytes=>replayBytes;
    Task<Solved>? running;
    CancellationTokenSource? activeCancellation;
    long warmUntil;
    long warmGeneration, activeWarmGeneration;
    bool warming;
    bool inWarmJob;
    string? activeKey;
    readonly HashSet<string> liveInterest=new();
    readonly HashSet<string> waitingForReady=new();
    internal bool DrainingPreviousWarm => running!=null&&inWarmJob&&activeWarmGeneration!=warmGeneration||
        writing.Any(job=>job.Warm&&job.Generation!=warmGeneration);
    public int Remaining { get { OnOwner(); return warm.Count+(inWarmJob&&activeWarmGeneration==warmGeneration?1:0)
        +writing.Count(job=>job.Warm&&job.Generation==warmGeneration); } }
    public int Completed { get; private set; }
    public int Successful { get; private set; }
    public bool Warming => warming;
    public FitWork(FitStore store, IFitKernel kernel) { this.store=store; this.kernel=kernel; }
    public void StartWarm(TimeSpan time) {
        OnOwner();
        CancelWarm();
        warmGeneration++;
        warming=true;
        Completed=Successful=0;
        warmUntil=Stopwatch.GetTimestamp()+(long)(Math.Clamp(time.TotalSeconds,0,30)*Stopwatch.Frequency);
    }
    public WorkState Submit(FitInput input,bool warmingJob) {
        OnOwner();
        if (warmingJob && (!warming || Stopwatch.GetTimestamp() >= warmUntil)) return WorkState.Deadline;
        if (warmingJob && DrainingPreviousWarm) return WorkState.NoCapacity;
        var key=input.Key;
        if(queued.Contains(key)){
            if(!warmingJob){liveInterest.Add(key);waitingForReady.Add(key);}
            return WorkState.Queued;
        }
        if (queued.Count>=MaxQueued) return WorkState.NoCapacity;
        queued.Add(key);
        (warmingJob ? warm : runtime).Enqueue((input,key));
        if(warmingJob)DispatchNext();else DispatchLive();
        return WorkState.Queued;
    }
    public void CancelWarm() {
        OnOwner();
        warming=false;
        while (warm.TryDequeue(out var row)){
            if(liveInterest.Contains(row.Key))runtime.Enqueue(row);else queued.Remove(row.Key);
        }
        if (inWarmJob && activeKey!=null&&!liveInterest.Contains(activeKey)) activeCancellation?.Cancel();
        foreach(var job in writing)if(job.Warm&&!liveInterest.Contains(job.Key))job.Scope.Cancel();
    }
    public void SuspendAndCancel() {
        OnOwner();
        CancelWarm();
        while (runtime.TryDequeue(out var row)) queued.Remove(row.Key);
        liveInterest.Clear();waitingForReady.Clear();
        activeCancellation?.Cancel();
        foreach(var job in writing)job.Scope.Cancel();
        while(replay.TryDequeue(out var item))item.End(FitWriteOutcome.Cancelled);
        replayBytes=0;
        store.Writer.CancelPending();
    }
    public int Clear() {
        SuspendAndCancel();
        return store.Clear();
    }
    // Existing consumers receive final persistence state. The renderer uses the second
    // callback to publish prepared geometry before disk admission or compression starts.
    public void Pump(Action<string,WorkResult> completed)=>Pump(completed,null);
    internal void Pump(Action<string,WorkResult> completed,Action<string,WorkResult>? ready){
        OnOwner();
        if(warming&&Stopwatch.GetTimestamp()>=warmUntil)CancelWarm();
        DrainReplay();
        if(CollectWrite(completed,ready)&&ready==null)return;
        if(running is {IsCompleted:true}){
            Solved row=running.GetAwaiter().GetResult();
            var scope=activeCancellation!;
            bool wasWarm=inWarmJob;
            long generation=activeWarmGeneration;
            // A long persistence backlog has its own cancellation policy. The original
            // solve deadline only applies until the solver has produced a renderable result.
            scope.CancelAfter(Timeout.InfiniteTimeSpan);
            if(scope.IsCancellationRequested)row=new(row.Key,new(WorkState.Cancelled,null));
            var publication=row.Publication;
            Task<FitWriteOutcome>? pending=publication?.Completion??row.Pending;
            if(pending!=null)row=row with {Result=row.Result with {WriteCompletion=pending,WriteEpoch=row.Epoch,Publication=publication}};
            waitingForReady.Remove(row.Key);
            if(row.Result.Output!=null)ready?.Invoke(row.Key,row.Result);
            if(scope.IsCancellationRequested){
                row=new(row.Key,new(WorkState.Cancelled,null));
                publication?.End(FitWriteOutcome.Cancelled);
            }
            running=null;inWarmJob=false;activeCancellation=null;activeKey=null;
            if(row.Address!=null)RetireSuperseded(row.Address,row.Key,row.Epoch);
            if(publication!=null&&!publication.Completion.IsCompleted&&!publication.Try(store)){
                // Descriptors are bounded separately; a normal owner tick retries without
                // needing the pawn to request the same outfit again.
                if(replay.Count<128&&publication.DescriptorBytes<=256*1024-replayBytes){
                    replay.Enqueue(publication);replayBytes+=publication.DescriptorBytes;
                }else publication.End(FitWriteOutcome.Busy);
            }
            if(pending!=null&&(wasWarm||ready==null)){
                writing.Add(new(row.Key,row.Result,pending,scope,wasWarm,generation));
            }else{
                scope.Dispose();
                var result=row.Result;
                if(pending!=null)result=result with {State=pending.IsCompleted?State(pending.Result):WorkState.PersistenceQueued};
                Finish(row.Key,result,wasWarm,generation,completed);
            }
            if(ready!=null)DispatchNext();
            return;
        }
        if(running==null&&(ready!=null||writing.Count==0))DispatchNext();
    }
    void RetireSuperseded(string address,string key,long epoch){
        for(int i=replay.Count;i>0;i--){
            var item=replay.Dequeue();
            if(item.Address!=address||item.Epoch!=epoch||item.Key==key){replay.Enqueue(item);continue;}
            item.End(FitWriteOutcome.Retired);replayBytes-=item.DescriptorBytes;
        }
    }
    void DrainReplay(){
        for(int i=0;i<4&&replay.TryPeek(out var item);i++){
            if(!store.Writer.CanAdmit(item.RetainedBytes)||!item.Try(store))return;
            replay.Dequeue();replayBytes-=item.DescriptorBytes;
        }
    }
    bool CollectWrite(Action<string,WorkResult> completed,Action<string,WorkResult>? ready){
        for(int i=0;i<writing.Count;i++){
            var job=writing[i];
            if(ready!=null&&waitingForReady.Remove(job.Key)&&!job.Scope.IsCancellationRequested)
                ready(job.Key,job.Result);
            if(!job.Scope.IsCancellationRequested&&!job.Completion.IsCompleted)continue;
            var result=job.Scope.IsCancellationRequested?new WorkResult(WorkState.Cancelled,null):
                job.Result with {State=State(job.Completion.Result)};
            job.Scope.Dispose();writing.RemoveAt(i);
            Finish(job.Key,result,job.Warm,job.Generation,completed);
            return true;
        }
        return false;
    }
    void DispatchNext(){
        if(DispatchLive()||running!=null||!warm.TryPeek(out var next)||writing.Count>=8)return;
        long bytes=24L*next.Input.Source.Positions.Length;
        foreach(var item in writing)bytes+=24L*(item.Result.Output?.Positions.Length??0);
        if(writing.Count>0&&bytes>8L*1024*1024)return;
        Dispatch(warm.Dequeue(),true);
    }
    bool DispatchLive(){
        if(running!=null||!runtime.TryDequeue(out var next))return false;
        Dispatch(next,false);return true;
    }
    void Dispatch((FitInput Input,string Key) next,bool fromWarm){
        inWarmJob=fromWarm;
        activeWarmGeneration=fromWarm?warmGeneration:0;
        activeCancellation=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token=activeCancellation.Token;
        activeKey=next.Key;
        running=Task.Run(()=>Execute(kernel,store,next.Input,next.Key,token));
    }
    static WorkState State(FitWriteOutcome outcome)=>outcome switch{
        FitWriteOutcome.Saved=>WorkState.Solved,
        FitWriteOutcome.Cancelled=>WorkState.Cancelled,
        _=>WorkState.MemoryOnly
    };
    void Finish(string key,WorkResult result,bool wasWarm,long generation,Action<string,WorkResult> completed){
        queued.Remove(key);liveInterest.Remove(key);waitingForReady.Remove(key);
        if(wasWarm&&warming&&generation==warmGeneration){
            Completed++;if(result.State is WorkState.Disk or WorkState.Solved)Successful++;
        }
        completed(key,result);
    }
    static Solved Execute(IFitKernel solver,FitStore store,FitInput input,string key,CancellationToken token){
        try{
            token.ThrowIfCancellationRequested();
            if(input.Solver!=solver.CacheContract)return new(key,new(WorkState.Rejected,null));
            long epoch=-1;FitOutput? hit=null;bool verified=false;
            try{
                hit=store.ReadCurrent(key,input.Source.Positions.Length,input.Receipt?.Slot,out epoch,token);
                verified=true;
            }catch(SharedFigureRuntime.Contracts.FitCacheBusyException e){
                // A remembered epoch can only authorize a future transactional attempt.
                // A peer may already have cleared it. Never serve a pending row on a hint.
                epoch=e.ObservedEpoch??-1;
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException){epoch=-1;}
            token.ThrowIfCancellationRequested();
            IFitInstallData? Prepare(FitOutput output)=>(solver as IFitPrepareInstall)?.PrepareInstall(input,output,token);
            string address=FitStore.WriteAddress(input.Receipt?.Slot,key);
            Solved Publish(WorkResult result){
                // Capture recent history at the original worker-side write point. The owner
                // receives prepared geometry and a lightweight, already-priced reservation.
                var publication=new PanelWriteReplay(store,address,key,epoch,input.Receipt,input.Source,result.Output!,token);
                return new(key,result,address,epoch,publication);
            }
            bool differentKey=false;
            if(verified&&store.Writer.TryPendingPanel(address,key,epoch,out var own,out var pending,out differentKey))
                return new(key,new(WorkState.PersistenceQueued,own,Prepare(own!)),address,epoch,Pending:pending);
            if(hit!=null){
                var cached=new WorkResult(WorkState.Disk,hit,Prepare(hit));
                // A -> B (pending) -> A: reuse the exact disk result, and publish A after B.
                return differentKey?Publish(cached):new(key,cached,address,epoch);
            }
            var fit=solver.Solve(input,token);
            token.ThrowIfCancellationRequested();
            if(!fit.ValidFor(input.Source.Positions.Length))return new(key,new(WorkState.Rejected,null));
            var result=new WorkResult(WorkState.MemoryOnly,fit,Prepare(fit));
            return epoch<0?new(key,result with {WriteCompletion=store.Writer.MissingEpoch()}):Publish(result);
        }catch(OperationCanceledException){return new(key,new(WorkState.Cancelled,null));}
        catch(InvalidDataException){return new(key,new(WorkState.Rejected,null));}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException){
            return new(key,new(WorkState.Unready,null));
        }
    }
    void OnOwner() {
        if (owner != Environment.CurrentManagedThreadId) throw new InvalidOperationException("FitWork owner thread required");
    }
}


