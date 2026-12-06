using System.Collections.Immutable;
using System.Runtime.CompilerServices;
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
        return captured.GetValue(part,p=>new(p.basis.Select(PanelFitKernel59.ToNumber),p.normals.Select(PanelFitKernel59.ToNumber),
            p.Topology.SelectMany(slot=>slot),ClothingFitCache59.Fingerprint(p)));
    }
    static bool SamePanelLayout(Part candidate,Part reference) =>
        ReferenceEquals(candidate,reference)||candidate.SameImmutableTopology(reference)&&candidate.mesh.uv2.SequenceEqual(reference.mesh.uv2);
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
            var policy=new PanelFitKernel59.Policy(def,variant,covered,p.maxMove,ids,p.panels,p.joint);
            decisions=JsonSerializer.Serialize(policy);serialized[key]=decisions;
        }
        input=new(PanelFitKernel59.Revision,FitEngineIdentity59.Text,
            decisions,outfit,Capture(source),Capture(body),lower.Select(Capture).ToImmutableArray());
        return true;
    }
    static Result QueuePanelFit(FitInput request,Part source,Action changed) {
        Owner();
        string key=request.Key;
        if(fittedPanels.TryGetValue(key,out var old))return old;
        var state=ClothingWarmMenu59.EnqueueRuntime(request,onResult=>{
            Owner();
            if(!Transient(onResult.State))InstallPanelFit(request,source,onResult);
            changed();
        });
        return new(){Pending=true,Retry=state!=WorkState.Queued,Pass=false,Reason=state.ToString(),CacheKey=key};
    }
    static Func<Func<FitOutput>> InstalledGeometry(Part part){
        var weak=new WeakReference<Part>(part);
        return ()=>{
            if(!weak.TryGetTarget(out var current))return null;
            var positions=current.basis;var normals=current.normals;
            return ()=>new(true,positions.Select(PanelFitKernel59.ToNumber).ToImmutableArray(),
                normals.Select(PanelFitKernel59.ToNumber).ToImmutableArray());
        };
    }
    static bool Transient(WorkState state)=>state is WorkState.Cancelled or WorkState.NoCapacity or WorkState.Unready or WorkState.Deadline;
    internal static Result InstallPanelFit(FitInput request,Part source,WorkResult onResult){
        Owner();
        string key=request.Key;
        if(fittedPanels.TryGetValue(key,out var old))return old;
        if(fittedPanels.Count>=48)fittedPanels.Remove(fittedPanels.Keys.First());
        Result r;
        if(onResult.Output is {Passed:true} output && onResult.Install is PanelFitEnvelope59 envelope){
            var points=output.Positions.Select(PanelFitKernel59.ToGame).ToArray();
            var normals=output.Normals.Select(PanelFitKernel59.ToGame).ToArray();
            var part=new Part(source,points,normals,"Clothing59_Cached_"+key);
            r=new(){Pass=true,Part=part,Envelope=envelope.Value,SourceSize=source.mesh.bounds.size,FittedSize=part.mesh.bounds.size,CacheKey=key,Origin=onResult.State.ToString(),WriteCompletion=onResult.WriteCompletion,WriteEpoch=onResult.WriteEpoch};
            if(onResult.Publication!=null)onResult.Publication.Installed=InstalledGeometry(part);
            var policy=JsonSerializer.Deserialize<PanelFitKernel59.Policy>(request.Decisions);
            var sourceKey=(policy.Target,request.Outfit.Shape);
            if(downed.TryGetValue(sourceKey,out var pose)){
                var mask=profiles[policy.Target].downedLabels.ToHashSet();
                var copy=(Vector3[])points.Clone();var n=(Vector3[])normals.Clone();
                for(int i=0;i<copy.Length;i++)if(mask.Contains(labels[sourceKey][i])){copy[i]=pose.basis[i];n[i]=pose.normals[i];}
                r.Downed=new Part(part,copy,n,part.mesh.name+"_Downed");
            }
        }else r=new(){Pass=false,Reason=onResult.State.ToString(),CacheKey=key};
        fittedPanels[key]=r;
        return r;
    }
}
internal sealed record PanelFitEnvelope59(GarmentEnvelope59 Value): IFitInstallData;

internal sealed partial class PanelFitKernel59 : IFitPrepareInstall {
    public IFitInstallData PrepareInstall(FitInput input,FitOutput output,CancellationToken token)=>
        new PanelFitEnvelope59(new GarmentEnvelope59(output.Positions.Select(ToGame).ToArray(),
            input.Source.Indices.ToArray(),false,true,false,token));
}
