#nullable enable
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
        if (packedVectors) {
            writer.Flush();
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(stream.GetBuffer().AsSpan(0,(int)stream.Length));
            digest.AppendData(MemoryMarshal.AsBytes(Positions.AsSpan()));
            digest.AppendData(MemoryMarshal.AsBytes(Normals.AsSpan()));
            Span<byte> count=stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(count,Indices.Length);
            digest.AppendData(count);
            digest.AppendData(MemoryMarshal.AsBytes(Indices.AsSpan()));
            Fingerprint=Convert.ToHexString(digest.GetHashAndReset());
        } else {
            foreach (var v in Positions.Concat(Normals)) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); }
            writer.Write(Indices.Length);
            foreach (int index in Indices) writer.Write(index);
            writer.Flush();
            Fingerprint=Convert.ToHexString(SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length)));
        }
    }
    static readonly bool packedVectors=PackedVectors();
    static bool PackedVectors() {
        if(!BitConverter.IsLittleEndian || RuntimeHelpers.IsReferenceOrContainsReferences<Vector3>() ||
           Unsafe.SizeOf<Vector3>()!=3*sizeof(float))return false;
        Span<Vector3> probe=stackalloc Vector3[]{new(1,2,3)};
        var fields=MemoryMarshal.Cast<Vector3,float>(probe);
        return fields[0]==1 && fields[1]==2 && fields[2]==3;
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
public enum WorkState { Queued, Disk, Solved, MemoryOnly, Rejected, Cancelled, Deadline, NoCapacity, Unready }
public interface IFitInstallData {}
public interface IFitPrepareInstall {
    IFitInstallData PrepareInstall(FitInput input,FitOutput output,CancellationToken token);
}
public readonly record struct WorkResult(WorkState State, FitOutput? Output, IFitInstallData? Install=null);
public readonly record struct FitSubscription(long ExecutionId,long SubscriptionId);
public sealed class FitWork {
    sealed record Listener(bool Warm,Action<WorkResult> Receive);
    sealed class Execution(FitInput? input,string key,Func<CancellationToken,IFitInstallData>? contact) {
        // Handles must remain unique across Bind, even if a previous fit worker is still draining.
        public readonly long Id=Interlocked.Increment(ref nextExecutionId);
        public readonly FitInput? Input=input;
        public readonly Func<CancellationToken,IFitInstallData>? Contact=contact;
        public readonly string Key=key;
        public readonly Dictionary<long,Listener> Listeners=new();
        public long LastListenerId;
        public bool LegacyWarm, LegacyRuntime, NotifyLegacy;
        public bool HasRuntime => LegacyRuntime || Listeners.Values.Any(listener=>!listener.Warm);
        public bool HasWarm => LegacyWarm || Listeners.Values.Any(listener=>listener.Warm);
        public bool HasInterest => LegacyRuntime || LegacyWarm || Listeners.Count!=0;
        public void DropWarm() {
            LegacyWarm=false;
            foreach(var id in Listeners.Where(row=>row.Value.Warm).Select(row=>row.Key).ToArray()) Listeners.Remove(id);
        }
    }
    static long nextExecutionId, nextSession;
    // The owner can abandon listeners on a load and can free capacity without delivering a given callback.
    internal long Session { get; private set; }=Interlocked.Increment(ref nextSession);
    internal long AdmissionRevision { get; private set; }
    readonly int owner=Environment.CurrentManagedThreadId;
    readonly FitStore store;
    readonly IFitKernel kernel;
    readonly List<Execution> pending=new();
    const int MaxQueued=24, MaxListeners=24;
    Task<(string Key,WorkResult Result)>? running;
    Execution? active, delivering;
    CancellationTokenSource? activeCancellation;
    long warmUntil, warmGeneration, activeWarmGeneration;
    bool warming;
    internal bool DrainingPreviousWarm => active!=null && activeWarmGeneration!=0 && activeWarmGeneration!=warmGeneration;
    public int Remaining { get { OnOwner(); return pending.Count(row=>row.HasWarm)+(active?.HasWarm==true?1:0); } }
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
    internal void StartMenuWarm() {
        StartWarm(TimeSpan.Zero);
        warmUntil=long.MaxValue;
    }
    public WorkState Submit(FitInput input,bool warmingJob) => Register(input,warmingJob,null,out _);
    public WorkState Subscribe(FitInput input,Action<WorkResult> completed,out FitSubscription subscription) =>
        Subscribe(input,false,completed,out subscription);
    public WorkState Subscribe(FitInput input,bool warmingJob,Action<WorkResult> completed,out FitSubscription subscription) {
        ArgumentNullException.ThrowIfNull(completed);
        return Register(input,warmingJob,completed,out subscription);
    }
    // Ephemeral contact shares the worker, capacity and subscription lifecycle with panel work.
    internal WorkState SubscribeContact(string identity,Func<Func<CancellationToken,IFitInstallData>?> capture,
        Action<WorkResult> completed,out FitSubscription subscription,bool warmingJob=false) {
        ArgumentNullException.ThrowIfNull(capture);
        ArgumentNullException.ThrowIfNull(completed);
        return Register(null,warmingJob,completed,out subscription,"contact/"+identity,capture);
    }
    WorkState Register(FitInput? input,bool warmingJob,Action<WorkResult>? completed,out FitSubscription subscription,
        string? contactKey=null,Func<Func<CancellationToken,IFitInstallData>?>? capture=null) {
        OnOwner();
        subscription=default;
        if(warmingJob && (!warming || Stopwatch.GetTimestamp()>=warmUntil)) return WorkState.Deadline;
        if(warmingJob && DrainingPreviousWarm) return WorkState.NoCapacity;
        var key=contactKey??input!.Key;
        var execution=active?.Key==key && activeCancellation?.IsCancellationRequested==false
            ? active : pending.Find(row=>row.Key==key);
        if(execution==null){
            // A cancelled but not yet collected task still uses the worker and one slot.
            int used=pending.Count+(active==null?0:1);
            if(used>=(warmingJob?MaxQueued-1:MaxQueued)) return WorkState.NoCapacity;
            // Capturing reads host geometry. Only the first admitted subscriber pays that cost.
            var contact=capture?.Invoke();
            if(capture!=null&&contact==null)return WorkState.Unready;
            pending.Add(execution=new Execution(input,key,contact));
        }
        // The existing per-key budget permits 24 runtime listeners independently of a menu wait.
        if(completed!=null && execution.Listeners.Values.Count(listener=>listener.Warm==warmingJob)>=MaxListeners)
            return WorkState.NoCapacity;
        bool wasRuntime=execution.HasRuntime;
        if(completed==null){
            execution.NotifyLegacy=true;
            if(warmingJob) execution.LegacyWarm=true; else execution.LegacyRuntime=true;
        }else{
            subscription=new(execution.Id,++execution.LastListenerId);
            execution.Listeners.Add(subscription.SubscriptionId,new Listener(warmingJob,completed));
        }
        // Join the tail of the runtime FIFO at promotion, ahead of waiting menu-only work.
        if(!warmingJob && !wasRuntime && pending.Remove(execution)) pending.Add(execution);
        return WorkState.Queued;
    }
    public bool Unsubscribe(FitSubscription subscription) {
        OnOwner();
        var execution=active?.Id==subscription.ExecutionId?active:
            delivering?.Id==subscription.ExecutionId?delivering:pending.Find(row=>row.Id==subscription.ExecutionId);
        if(execution==null || !execution.Listeners.Remove(subscription.SubscriptionId)) return false;
        AdmissionRevision++;
        if(!execution.HasInterest){
            if(execution==active) activeCancellation?.Cancel();
            else pending.Remove(execution);
        }
        return true;
    }
    public void CancelWarm() {
        OnOwner();
        warming=false;
        AdmissionRevision++;
        foreach(var row in pending) row.DropWarm();
        pending.RemoveAll(row=>!row.HasInterest);
        delivering?.DropWarm();
        if(active!=null){
            active.DropWarm();
            if(!active.HasInterest) activeCancellation?.Cancel();
        }
    }
    public void SuspendAndCancel() {
        OnOwner();
        warming=false;
        Session=Interlocked.Increment(ref nextSession);
        pending.Clear();
        delivering?.Listeners.Clear();
        if(active!=null){
            active.LegacyWarm=active.LegacyRuntime=false;
            active.Listeners.Clear();
            activeCancellation?.Cancel();
        }
    }
    public int Clear() {
        SuspendAndCancel();
        return store.Clear();
    }
    public void Pump() => Pump(static (_,_)=>{});
    // One collection or one dispatch per owner frame. Typed subscriptions are delivered by instance.
    public void Pump(Action<string, WorkResult> completed) {
        OnOwner();
        if(delivering!=null) return;
        if(warming && Stopwatch.GetTimestamp()>=warmUntil) CancelWarm();
        if(running!=null){
            if(!running.IsCompleted) return;
            var execution=active!;
            var result=running.GetAwaiter().GetResult().Result;
            if(activeCancellation!.IsCancellationRequested) result=new(WorkState.Cancelled,null);
            if(warming && execution.HasWarm){
                Completed++;
                if(result.State is WorkState.Disk or WorkState.Solved) Successful++;
            }
            running=null;
            active=null;
            AdmissionRevision++;
            activeCancellation.Dispose();
            activeCancellation=null;
            delivering=execution;
            Exception? firstError=null;
            try{
                // The legacy callback has no execution id. Never send an obsolete key-only reply to a replacement.
                if(execution.NotifyLegacy && !pending.Exists(next=>next.Key==execution.Key)){
                    try{completed(execution.Key,result);}catch(Exception error){firstError=error;}
                }
                foreach(var id in execution.Listeners.Keys.ToArray()){
                    if(!execution.Listeners.Remove(id,out var listener)) continue;
                    try{listener.Receive(result);}catch(Exception error){firstError??=error;}
                }
            }finally{delivering=null;}
            if(firstError!=null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(firstError).Throw();
            return;
        }
        if(pending.Count==0) return;
        int nextIndex=pending.FindIndex(row=>row.HasRuntime);
        if(nextIndex<0) nextIndex=0;
        var next=pending[nextIndex];
        pending.RemoveAt(nextIndex);
        active=next;
        activeWarmGeneration=next.HasWarm?warmGeneration:0;
        activeCancellation=next.HasRuntime?new CancellationTokenSource():new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token=activeCancellation.Token;
        var workStore=store;
        var solver=kernel;
        var input=next.Input;
        var key=next.Key;
        var contact=next.Contact;
        running=Task.Run(()=>{
            var priorPriority=Thread.CurrentThread.Priority;
            try{
                if(priorPriority>ThreadPriority.BelowNormal)Thread.CurrentThread.Priority=ThreadPriority.BelowNormal;
                return contact==null?Execute(solver,workStore,input!,key,token):ExecuteContact(contact,key,token);
            }finally{
                if(Thread.CurrentThread.Priority!=priorPriority)Thread.CurrentThread.Priority=priorPriority;
            }
        });
    }
    static (string,WorkResult) ExecuteContact(Func<CancellationToken,IFitInstallData> solve,string key,CancellationToken token) {
        try {
            token.ThrowIfCancellationRequested();
            var prepared=solve(token);
            token.ThrowIfCancellationRequested();
            return (key,new(WorkState.MemoryOnly,null,prepared));
        } catch(OperationCanceledException){return (key,new(WorkState.Cancelled,null));}
          catch(Exception error) when(error is not OutOfMemoryException){
            return (key,new(WorkState.Rejected,null));
        }
    }
    static (string,WorkResult) Execute(IFitKernel solver, FitStore store,FitInput input,string key,CancellationToken token) {
        try {
            token.ThrowIfCancellationRequested();
            if(input.Solver!=solver.CacheContract)return (key,new(WorkState.Rejected,null));
            long epoch=-1;FitOutput? hit=null;
            try{
                epoch=store.Epoch;
                hit=store.Read(key,input.Source.Positions.Length,epoch,input.Receipt?.Slot);
            }catch(Exception error) when(error is IOException or UnauthorizedAccessException or FormatException){epoch=-1;}
            token.ThrowIfCancellationRequested();
            IFitInstallData? Prepare(FitOutput output)=>(solver as IFitPrepareInstall)?.PrepareInstall(input,output,token);
            if (hit != null) return (key,new(WorkState.Disk,hit,Prepare(hit)));
            var fit=solver.Solve(input,token);
            token.ThrowIfCancellationRequested();
            if (!fit.ValidFor(input.Source.Positions.Length)) return (key,new(WorkState.Rejected,null));
            var prepared=Prepare(fit);
            var written=epoch>=0&&store.Write(key,fit,input.Source.Positions.Length,epoch,token,input.Receipt);
            token.ThrowIfCancellationRequested();
            return (key,new(written ? WorkState.Solved : WorkState.MemoryOnly,fit,prepared));
        } catch (OperationCanceledException) { return (key,new(WorkState.Cancelled,null)); }
          catch (InvalidDataException){return (key,new(WorkState.Rejected,null));}
          catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException) {
              return (key,new(WorkState.Unready,null));
          }
    }
    void OnOwner() {
        if (owner != Environment.CurrentManagedThreadId) throw new InvalidOperationException("FitWork owner thread required");
    }
}


