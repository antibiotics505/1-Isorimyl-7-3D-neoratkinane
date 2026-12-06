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
public enum WorkState { Queued, Disk, Solved, MemoryOnly, Rejected, Cancelled, Deadline, NoCapacity, Unready }
public interface IFitInstallData {}
public interface IFitPrepareInstall {
    IFitInstallData PrepareInstall(FitInput input,FitOutput output,CancellationToken token);
}
public readonly record struct WorkResult(WorkState State, FitOutput? Output, IFitInstallData? Install=null);
public sealed class FitWork {
    readonly int owner = Environment.CurrentManagedThreadId;
    readonly FitStore store;
    readonly IFitKernel kernel;
    readonly Queue<(FitInput Input,string Key)> runtime = new();
    readonly Queue<(FitInput Input,string Key)> warm = new();
    readonly HashSet<string> queued = new();
    const int MaxQueued = 24;
    Task<(string Key,WorkResult Result)>? running;
    CancellationTokenSource? activeCancellation;
    long warmUntil;
    long warmGeneration, activeWarmGeneration;
    bool warming;
    bool inWarmJob;
    string? activeKey;
    readonly HashSet<string> liveInterest=new();
    internal bool DrainingPreviousWarm => running != null && inWarmJob && activeWarmGeneration != warmGeneration;
    public int Remaining { get { OnOwner(); return warm.Count + (inWarmJob && !DrainingPreviousWarm ? 1:0); } }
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
        if (queued.Contains(key)){if(!warmingJob)liveInterest.Add(key);return WorkState.Queued;}
        if (queued.Count>=MaxQueued) return WorkState.NoCapacity;
        queued.Add(key);
        (warmingJob ? warm : runtime).Enqueue((input,key));
        return WorkState.Queued;
    }
    public void CancelWarm() {
        OnOwner();
        warming=false;
        while (warm.TryDequeue(out var row)){
            if(liveInterest.Contains(row.Key))runtime.Enqueue(row);else queued.Remove(row.Key);
        }
        if (inWarmJob && activeKey!=null&&!liveInterest.Contains(activeKey)) activeCancellation?.Cancel();
    }
    public void SuspendAndCancel() {
        OnOwner();
        CancelWarm();
        while (runtime.TryDequeue(out var row)) queued.Remove(row.Key);
        liveInterest.Clear();
        activeCancellation?.Cancel();
    }
    public int Clear() {
        SuspendAndCancel();
        return store.Clear();
    }
    // Call once per UI/update frame. Never block waiting on worker; owner alone consumes results.
    public void Pump(Action<string, WorkResult> completed) {
        OnOwner();
        if (warming && Stopwatch.GetTimestamp()>=warmUntil) CancelWarm();
        if (running != null) {
            if (!running.IsCompleted) return;
            var row=running.GetAwaiter().GetResult();
            if (activeCancellation?.IsCancellationRequested==true) row=(row.Key,new(WorkState.Cancelled,null));
            queued.Remove(row.Key);liveInterest.Remove(row.Key);activeKey=null;
            if (inWarmJob && warming && !DrainingPreviousWarm) {
                Completed++;
                if (row.Result.State is WorkState.Disk or WorkState.Solved) Successful++;
            }
            running=null;
            activeCancellation?.Dispose();
            activeCancellation=null;
            inWarmJob=false;
            completed(row.Key,row.Result);
            return; // One collection or one dispatch per owner frame.
        }
        inWarmJob=false;
        if (!runtime.TryDequeue(out var next)) {
            if (!warm.TryDequeue(out next)) return; // Menu may still be scanning or preparing its next layer.
            inWarmJob=true;
        }
        activeWarmGeneration = inWarmJob ? warmGeneration : 0;
        activeCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token=activeCancellation.Token;
        activeKey=next.Key;
        var workStore=store;
        var solver=kernel;
        running=Task.Run(() => Execute(solver,workStore,next.Input,next.Key,token));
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


