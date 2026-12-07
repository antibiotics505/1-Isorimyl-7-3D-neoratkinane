using System.Diagnostics;
using System.Text.Json;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Per-garment author constraints; meshes are fitted when equipment changes,
// then shared by identical source/support combinations. No per-frame solver.
static partial class AutomaticClothingFit59 {
 public sealed class Profile {
  public string defName{get;set;} public string mode{get;set;}="drape";
  public Dictionary<string,string> sources{get;set;}
  public float fixedAbove{get;set;} public float freeBelow{get;set;}
  public float clearance{get;set;}=.006f;public float maxMove{get;set;}=.12f;
  public float maxStretch{get;set;}=1.6f;public bool breastMotion{get;set;}
  public float transportRadius{get;set;}
  public bool coveredTailRoot{get;set;}=true;
  public Dictionary<string,string> labels{get;set;}
  public Dictionary<string,string> downed{get;set;}
  public RigidClothingFit59.PanelRule[] panels{get;set;}
  public RigidClothingFit59.JointRule joint{get;set;}
  public int[] downedLabels{get;set;}=Array.Empty<int>();
 }
 public sealed class Result {
  public Part Part,Downed;public GarmentEnvelope59 Envelope;public bool Pending,Retry,Pass;public string Reason;public object[] Poses;
  public float MaxMove,MaxStretch;public double Milliseconds;public long Allocated;
  public Vector3 SourceSize,FittedSize;public int Changed;
  public string CacheKey,Origin="solve";
  public object Evidence()=>new{Pass,Reason,MaxMove,MaxStretch,Milliseconds,Allocated,Changed,
   CacheKey,Origin,sourceSize=new[]{SourceSize.x,SourceSize.y,SourceSize.z},fittedSize=new[]{FittedSize.x,FittedSize.y,FittedSize.z},mesh=Part?.mesh.name,Poses};
 }
 static readonly bool requested=GenCommandLine.CommandLineArgPassed("ratkinautofit59");
 public static readonly bool ForceForReview=GenCommandLine.CommandLineArgPassed("ratkinautofitreview59");
 public static int Builds,Hits,Failures;public static double Milliseconds;public static long Allocated;
 static readonly Dictionary<string,Profile> profiles=new();
 static readonly Dictionary<(string,string),Part> sources=new();
 static readonly Dictionary<(string,string),int[]> labels=new();
 static readonly Dictionary<(string,string),Part> downed=new();
 static readonly HashSet<(string,string)> incompatibleDownedLayout=new();
 static readonly Dictionary<(string,string),string> profileKeys=new();
 static readonly Dictionary<Part,GarmentEnvelope59> envelopes=new();
 static readonly Dictionary<string,Result> cache=new();
 public static void Remove(string def){
  ResetInputSeeds(def);
  profiles.Remove(def);
  foreach(var key in sources.Keys.Where(k=>k.Item1==def).ToArray()){sources.Remove(key);labels.Remove(key);downed.Remove(key);incompatibleDownedLayout.Remove(key);profileKeys.Remove(key);}
 }
 public static void Init(string root,string pack,HashSet<string> registered){
  ApparelAssetRows59.Read(pack,Path.Combine(root,"automatic-fit.json"),element=>{
   var profile=element.Deserialize<Profile>();
   if(string.IsNullOrWhiteSpace(profile?.defName)||!registered.Contains(profile.defName))
    throw new InvalidDataException("Automatic fit requires a valid apparel entry from this pack.");
   if(profile.mode is not ("drape" or "panels")||profile.sources is not {Count:>0}||
      profile.sources.Any(pair=>string.IsNullOrWhiteSpace(pair.Key)||string.IsNullOrWhiteSpace(pair.Value))||
      !float.IsFinite(profile.maxMove)||profile.maxMove<=0||!float.IsFinite(profile.clearance)||profile.clearance<0||
      !float.IsFinite(profile.maxStretch)||profile.maxStretch<1||!float.IsFinite(profile.transportRadius)||profile.transportRadius<0||
      profile.mode=="drape"&&(!float.IsFinite(profile.freeBelow)||!float.IsFinite(profile.fixedAbove)||profile.freeBelow>=profile.fixedAbove))
    throw new InvalidDataException("Invalid mode, source paths, or movement limits in automatic fit.");

   // Fixed-topology panel inputs are the validated production contract. Older drape experiments keep their existing opt-in.
   if(!requested&&profile.mode!="panels")return;

   if(profile.mode=="panels"){
    if(profile.labels==null||profile.downedLabels==null||
       profile.panels is not {Length:>0}||profile.panels.Any(rule=>rule==null||
        rule.axis is not (0 or 2)||Math.Abs(rule.sign)!=1||!float.IsFinite(rule.angleStep)||rule.angleStep<=0||
        !float.IsFinite(rule.angleMin)||!float.IsFinite(rule.angleMax)||rule.angleMin>rule.angleMax||
        rule.pivot is not ("top" or "center" or "bottom"))||
       profile.panels.Select(rule=>rule.id).Distinct().Count()!=profile.panels.Length)
     throw new InvalidDataException("Invalid rigid panel rules or missing label map.");
    if(profile.joint!=null&&(!profile.panels.Any(rule=>rule.id==profile.joint.outer&&rule.axis==2&&rule.sign==1)||
       !profile.panels.Any(rule=>rule.id==profile.joint.inner&&rule.axis==2&&rule.sign==1)))
     throw new InvalidDataException("Joint requires two forward panels.");
   }

   // Hold every dependent source locally until the full record is usable.
   // A missing second shape cannot publish a partial active profile.
   var staged=new List<(string Shape,Part Source,int[] Labels,Part Downed,bool Incompatible,string Key)>();
   var profileJson=JsonSerializer.Serialize(profile);
   foreach(var (shape,file) in profile.sources){
    var part=ReadProfileMesh(file,"Clothing59_"+profile.defName+"_"+shape+"_AutoSource");
    int[] ids=null;Part pose=null;bool incompatible=false;
    if(profile.mode=="panels"){
     if(!profile.labels.TryGetValue(shape,out var label))throw new InvalidDataException("Missing panel labels for "+shape);
     var info=JsonSerializer.Deserialize<RigidClothingFit59.Labels>(File.ReadAllText(LocalPath(label)));
     if(info?.panels==null||info.panels.Length!=part.basis.Length||
        !string.Equals(info.sourceSHA256,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(LocalPath(file)))),StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("Stale panel labels for "+shape);
     ids=info.panels;
     if(profile.panels.Any(rule=>!ids.Contains(rule.id)))throw new InvalidDataException("Unknown rigid panel in "+shape);
     if(profile.downed!=null){
      if(!profile.downed.TryGetValue(shape,out var down))throw new InvalidDataException("Missing downed source for "+shape);
      pose=ReadProfileMesh(down,part.mesh.name+"_DownedSource");
      if(pose.basis.Length!=part.basis.Length||profile.downedLabels.Any(id=>!ids.Contains(id)))
       throw new InvalidDataException("Invalid downed correspondence for "+shape);
      incompatible=!SamePanelLayout(pose,part);
     }
    }
    string key=profileJson+"\n"+JsonSerializer.Serialize(ids)+"\n"+(pose==null?"":ClothingFitCache59.Fingerprint(pose));
    staged.Add((shape,part,ids,pose,incompatible,key));
   }
   Remove(profile.defName);
   profiles.Add(profile.defName,profile);
   foreach(var shape in staged){
    var k=(profile.defName,shape.Shape);
    sources.Add(k,shape.Source);profileKeys.Add(k,shape.Key);
    if(shape.Labels!=null)labels.Add(k,shape.Labels);
    if(shape.Downed!=null)downed.Add(k,shape.Downed);
    if(shape.Incompatible)incompatibleDownedLayout.Add(k);
   }
  });

  Part ReadProfileMesh(string file,string name)=>new Part(LocalPath(file),new MeshInfo{name=name,anchor="body"});
  string LocalPath(string file){
   if(string.IsNullOrWhiteSpace(file)||Path.IsPathRooted(file)||file.Contains(':')||
      file.Replace('\\','/').Split('/').Any(segment=>segment is "" or "." or ".."))
    throw new InvalidDataException("Automatic fit must use an asset path inside ClothingAssets59: "+file);
   return Path.Combine(root,file);
  }
 }
 public static bool Has(string def,string shape)=>sources.ContainsKey((def,shape));
 public static Profile Constraints(string def)=>profiles[def];
 public static Part UnwornSource(string def,string shape)=>sources.GetValueOrDefault((def,shape));
 public static GarmentEnvelope59 Envelope(Part part){
  lock(envelopes){if(!envelopes.TryGetValue(part,out var e)){e=new GarmentEnvelope59(part,fitSurface:true);envelopes.Add(part,e);}return e;}
 }
 public static Result Fit(string def,string shape,Part body,IReadOnlyList<Part> lower,Part sourceOverride=null,bool? coveredTailRootOverride=null,ClothingCache.OutfitKey outfit=default,string selectedVariant=null,Action changed=null,Func<ClothingCache.FitReceipt> receipt=null){
  var source=sourceOverride??sources[(def,shape)];var p=profiles[def];
  bool covered=coveredTailRootOverride??p.coveredTailRoot;
  if(changed!=null&&TryCreatePanelInput(def,shape,body,lower,source,covered,outfit,selectedVariant,out var request))
   return QueuePanelFit(request with {Receipt=receipt?.Invoke()},def,source,changed);
  // Region/topology-changing solvers must declare a different payload contract before using disk.
  // Only the original fixed sheet routine below opts in here; its output layout is checked before commit.
  if(p.mode=="panels"&&!SamePanelLayout(source,sources[(def,shape)]))
   return new Result{Pass=false,Reason="Panel topology differs from its constraint mesh"};
  var key=ClothingFitCache59.Key(def,shape,profileKeys[(def,shape)],source,body,lower,covered);
  var sheetReceipt=p.mode=="drape"?receipt?.Invoke():null;
  if(p.mode=="drape")key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("rc9-native-sheet/fixed-1/"+key+"/"+sheetReceipt?.Slot.Id+"/"+sheetReceipt?.Signature)));
  lock(cache){if(cache.TryGetValue(key,out var old)){Hits++;if(Verse.UnityData.IsInMainThread){old.Part?.EnsureMesh();old.Downed?.EnsureMesh();}return old;}}
  long start=Stopwatch.GetTimestamp(),allocation=GC.GetAllocatedBytesForCurrentThread();
  if(p.mode=="panels"){
   var ids=labels[(def,shape)];var rigid=RigidClothingFit59.Fit(source,ids,body,lower,p.panels,p.joint);
   var r=new Result{Pass=rigid.pass,Reason=rigid.reason,SourceSize=source.CachedBounds.size,Poses=rigid.poses,MaxStretch=1,CacheKey=key};
   for(int i=0;i<source.basis.Length;i++){float distance=(rigid.positions[i]-source.basis[i]).magnitude;r.MaxMove=Math.Max(r.MaxMove,distance);if(distance>.000001f)r.Changed++;}
   if(r.MaxMove>p.maxMove){r.Pass=false;r.Reason="rigid movement budget exceeded";}
   if(r.Pass){
    r.Part=Part.CreateResult(source,rigid.positions,rigid.normals,"Clothing59_Cached_"+key);r.Envelope=new GarmentEnvelope59(r.Part,rearRootBarrier:true);r.FittedSize=r.Part.CachedBounds.size;
    if(downed.TryGetValue((def,shape),out var pose)){
     var points=(Vector3[])rigid.positions.Clone();var downNormals=(Vector3[])rigid.normals.Clone();
     for(int i=0;i<ids.Length;i++)if(p.downedLabels.Contains(ids[i])){points[i]=pose.basis[i];downNormals[i]=pose.normals[i];}
     r.Downed=Part.CreateResult(r.Part,points,downNormals,r.Part.Name+"_Downed");
    }
   }else Failures++;
   r.Milliseconds=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;r.Allocated=GC.GetAllocatedBytesForCurrentThread()-allocation;
   Builds++;Milliseconds+=r.Milliseconds;Allocated+=r.Allocated;lock(cache)cache[key]=r;return r;
  }
  long sheetEpoch=-1;
  if(p.mode=="drape"){
   try{sheetEpoch=ClothingFitCache59.Store.Epoch;}catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException){}
   if(sheetEpoch>=0){
    var saved=ClothingFitCache59.ReadSheet(key,source,covered,sheetEpoch,sheetReceipt?.Slot);
    if(saved!=null){lock(cache)cache[key]=saved;return saved;}
   }
  }
  var supports=new List<GarmentEnvelope59>{Envelope(body)};supports.AddRange(lower.Select(Envelope));
  var self=Envelope(source);var basis=source.basis;
  var triangles=source.ReadNativeIndices().SelectMany(x=>x).ToArray();
  float SupportRadius(Vector3 q){
   float radius=0;foreach(var e in supports)radius=Math.Max(radius,e.Radius(q));
   return radius;
  }
  var (positions,normals,pass,reason,maxMove,maxStretch,changedCount)=SharedFigureRuntime.Contracts.ApparelContactV1.FitSoft(basis,source.normals,triangles,
   self.SurfaceRadius,self.Radius,SupportRadius,p.fixedAbove,p.clearance,p.transportRadius,p.maxMove,p.maxStretch);
  var result=new Result{Pass=pass,Reason=reason,MaxMove=maxMove,MaxStretch=maxStretch,Changed=changedCount,
   SourceSize=source.CachedBounds.size,CacheKey=key};
  if(result.Pass){
   result.Part=Part.CreateResult(source,positions,normals,"Clothing59_Cached_"+key);
   result.Envelope=new GarmentEnvelope59(result.Part,coveredTailRootOverride??p.coveredTailRoot);result.FittedSize=result.Part.CachedBounds.size;
  }else Failures++;
  result.Milliseconds=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;result.Allocated=GC.GetAllocatedBytesForCurrentThread()-allocation;
  Builds++;Milliseconds+=result.Milliseconds;Allocated+=result.Allocated;lock(cache)cache[key]=result;
  if(sheetEpoch>=0)ClothingFitCache59.WriteSheet(result,source,sheetEpoch,sheetReceipt);
  return result;
 }
 public static object Snapshot()=>new{requested,Builds,Hits,Failures,Milliseconds,Allocated,cached=cache.Count,disk=ClothingFitCache59.Snapshot(),results=cache.ToDictionary(x=>x.Key,x=>x.Value.Evidence())};
}
