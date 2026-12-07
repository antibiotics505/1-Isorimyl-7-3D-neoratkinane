using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class AutomaticClothingFit59 {
    static readonly ConditionalWeakTable<Part,Geometry> captured=new();
    static readonly Dictionary<string,Result> fittedPanels=new();
    static readonly Dictionary<(string Def,string Shape,string Variant,bool Covered),string> serialized=new();
    internal static void ClearFittedParts(){fittedPanels.Clear();cache.Clear();}
    internal static string RuleIdentity(string name,string shape)=>profileKeys.GetValueOrDefault((name,shape),"");
    static void Owner(){
        if(!UnityData.IsInMainThread)throw new InvalidOperationException("Owner thread required for engine geometry");
    }
    static Geometry Capture(Part part) {
        Owner();
        return captured.GetValue(part,p=>MakeGeometry(p.basis,p.normals,p.Topology,ClothingFitCache59.Fingerprint(p)));
    }
    // Each array below is newly allocated and exclusively owned by the immutable result.
    static Geometry MakeGeometry(Vector3[] basis,Vector3[] normals,int[][] slots,string fingerprint){
        static ImmutableArray<System.Numerics.Vector3> Vectors(Vector3[] input){
            var values=new System.Numerics.Vector3[input.Length];
            for(int i=0;i<input.Length;i++)values[i]=PanelFitKernel59.ToNumber(input[i]);
            return ImmutableCollectionsMarshal.AsImmutableArray(values);
        }
        var indices=new int[slots.Sum(s=>s.Length)];int offset=0;
        foreach(var slot in slots){slot.CopyTo(indices,offset);offset+=slot.Length;}
        return new Geometry(Vectors(basis),Vectors(normals),ImmutableCollectionsMarshal.AsImmutableArray(indices),fingerprint);
    }
    static bool SamePanelLayout(Part candidate,Part reference) =>
        ReferenceEquals(candidate,reference)||candidate.SameImmutableTopology(reference)&&(candidate.CachedDetailUv??candidate.mesh.uv2).SequenceEqual(reference.CachedDetailUv??reference.mesh.uv2);
    internal static bool CanFitPanels(string def,string shape)=>
        Has(def,shape)&&profiles[def].mode=="panels"&&labels.ContainsKey((def,shape))&&!incompatibleDownedLayout.Contains((def,shape));
    internal static bool TryCreatePanelInput(string def,string shape,Part body,IReadOnlyList<Part> lower,Part source,bool covered,
        OutfitKey outfit,string variant,out FitInput input) {
        Owner();input=null;
        if(body==null||source==null||outfit.Shape!=shape||!CanFitPanels(def,shape))return false;
        var ids=labels[(def,shape)];if(ids.Length!=source.basis.Length||!SamePanelLayout(source,sources[(def,shape)]))return false;
        var key=(def,shape,variant,covered);
        if(!serialized.TryGetValue(key,out var decisions)) {
            var p=profiles[def];
            decisions=JsonSerializer.Serialize(PanelPolicy(def,variant,covered,p,ids));serialized[key]=decisions;
        }
        input=new(PanelFitKernel59.Revision,CacheCompatibility59.PanelEngineVersion,
            decisions,outfit,Capture(source),Capture(body),lower.Select(Capture).ToImmutableArray());
        return true;
    }
    static PanelFitKernel59.Policy PanelPolicy(string def,string variant,bool covered,Profile p,int[] ids)=>
        new(def,variant,covered,p.maxMove,ids,p.panels,p.joint);
    internal static bool TryInstalledPanel(string key,out Result fit)=>fittedPanels.TryGetValue(key,out fit);
    static Result QueuePanelFit(FitInput request,string def,Part source,Action changed) {
        Owner();
        string key=request.Key;
        if(fittedPanels.TryGetValue(key,out var old))return old;
        var state=ClothingWarmMenu59.EnqueueRuntime(request,onResult=>{
            Owner();
            if(!Transient(onResult.State))InstallPanelFit(request,def,source,onResult);
            changed();
        });
        return new(){Pending=true,Retry=state!=WorkState.Queued,Pass=false,Reason=state.ToString(),CacheKey=key};
    }
    static bool Transient(WorkState state)=>state is WorkState.Cancelled or WorkState.NoCapacity or WorkState.Unready or WorkState.Deadline;
    internal static Result InstallPanelFit(FitInput request,string def,Part source,WorkResult onResult){
        Owner();
        string key=request.Key;
        if(fittedPanels.TryGetValue(key,out var old))return old;
        if(fittedPanels.Count>=48)fittedPanels.Remove(fittedPanels.Keys.First());
        Result r;
        if(onResult.Output is {Passed:true} && onResult.Install is PanelFitEnvelope59 prepared){
            var points=prepared.Positions;
            var normals=prepared.Normals;
            var part=new Part(source,points,normals,"Clothing59_Cached_"+key);
            r=new(){Pass=true,Part=part,Envelope=prepared.Envelope,SourceSize=source.mesh.bounds.size,FittedSize=part.mesh.bounds.size,CacheKey=key,Origin=onResult.State.ToString()};
            var sourceKey=(def,request.Outfit.Shape);
            if(downed.TryGetValue(sourceKey,out var pose)){
                var mask=profiles[def].downedLabels.ToHashSet();
                var copy=(Vector3[])points.Clone();var n=(Vector3[])normals.Clone();
                for(int i=0;i<copy.Length;i++)if(mask.Contains(labels[sourceKey][i])){copy[i]=pose.basis[i];n[i]=pose.normals[i];}
                r.Downed=new Part(part,copy,n,part.mesh.name+"_Downed");
            }
        }else r=new(){Pass=false,Reason=onResult.State.ToString(),CacheKey=key};
        fittedPanels[key]=r;
        return r;
    }
}
// Numeric arrays become the fitted Part's immutable basis. Its draw buffers are separate.
internal sealed record PanelFitEnvelope59(GarmentEnvelope59 Envelope,Vector3[] Positions,Vector3[] Normals): IFitInstallData;

internal sealed partial class PanelFitKernel59 : IFitPrepareInstall {
    public IFitInstallData PrepareInstall(FitInput input,FitOutput output,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var positions=output.Positions.Select(ToGame).ToArray();
        var envelope=new GarmentEnvelope59(positions,input.Source.Indices.ToArray(),false,true,false,token);
        token.ThrowIfCancellationRequested();
        return new PanelFitEnvelope59(envelope,positions,output.Normals.Select(ToGame).ToArray());
    }
}
