using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;
using System.Text.Json;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
 // Enumerate immutable registered source Parts on the owner, after all registrations.
 // The current outfit's placed lower surfaces continue through the ordinary capture.
 internal static IEnumerable<Part> LoadedFitInputs(){
  foreach(string shape in BodyVariants53.ClothingShapes)
   foreach(var form in BodyVariants53.StandingBodies(shape,WarmCatalog.Race))yield return form.Body;
  foreach(var asset in assets.Values){
   foreach(var version in Versions(asset)){
    foreach(var body in version.WornBodies.Values)yield return body;
    foreach(var fit in version.Fits.Values)yield return fit;
    if(version.BaseModel!=null)yield return version.BaseModel;
    foreach(var basis in version.FitBases)foreach(var fit in basis.Fits.Values)yield return fit;
   }
  }
  static IEnumerable<Asset> Versions(Asset original){
   yield return original;
   if(original.PriorFits!=null)foreach(var older in original.PriorFits.Values)yield return older;
  }
 }
}

static partial class AutomaticClothingFit59 {
 sealed record PolicySeed(string Def,string Shape,Profile Profile,int[] Labels);
 sealed record InputSeed(Part Part,PolicySeed Policy=null);
 sealed record PreparedInput(Geometry Geometry,string Fingerprint,string BasePolicy,string FinalTopology=null);
 // No Part, Mesh, component or native handle crosses this boundary.
 sealed class NumericSeed {
  public string Anchor;
  public Vector3[] Basis,Normals;
  public Vector2[] Uv,Detail;
  public int[] Materials;
  public int[][] Topology,Native;
  public PanelFitKernel59.Policy Policy;

  public PreparedInput Prepare(){
   string policy=Policy==null?null:JsonSerializer.Serialize(Policy);
   if(Basis==null)return new(null,null,policy);
   using var writer=new ClothingFitCache59.PartFingerprint(Anchor,Basis,Normals,Uv,Detail,Native.Length);
   for(int i=0;i<Native.Length;i++)writer.AddSlot(Materials[i],Native[i]);
   string hash=writer.Finish();
   return new(MakeGeometry(Basis,Normals,Topology,hash),hash,policy,Clothing59.FinalTopologyDigest(Topology));
  }
 }
 sealed class OwnerSeed(InputSeed seed){
  internal readonly InputSeed Input=seed;
  readonly NumericSeed numbers=new();
  int phase,slot;
  // A tick may copy either one UV stream or one native index range. Heavy numeric
  // conversion, validation, JSON and hashing never run in this menu callback.
  internal Task<PreparedInput> Advance(){
   var part=Input.Part;
   if(phase==0){
    if(Input.Policy is { } seedPolicy){
     var p=seedPolicy.Profile;
     // The worker sees detached numeric rules, without the registry or source dictionaries.
     numbers.Policy=new(seedPolicy.Def,"base",p.coveredTailRoot,p.maxMove,(int[])seedPolicy.Labels.Clone(),
       p.panels.Select(rule=>rule.Copy()).ToArray(),p.joint?.Copy());
    }
    if(captured.TryGetValue(part,out _))return Task.Run(numbers.Prepare);
    numbers.Anchor=part.anchor;
    // Part owns immutable basis/normals/topology; renderer edits points/currentNormals.
    // Copy the arrays at the handoff so the numeric worker owns its snapshot.

    numbers.Materials=(int[])part.materialIds.Clone();
    numbers.Topology=new int[part.Topology.Length][];
    numbers.Native=new int[part.mesh.subMeshCount][];
    phase++;return null;
   }
   if(phase==1){numbers.Basis=(Vector3[])part.basis.Clone();phase++;return null;}
   if(phase==2){numbers.Normals=(Vector3[])part.normals.Clone();phase++;return null;}
   if(phase==3){numbers.Uv=part.mesh.uv;phase++;return null;}
   if(phase==4){numbers.Detail=part.mesh.uv2;phase++;return null;}
   if(phase==5){
    if(slot<numbers.Topology.Length){numbers.Topology[slot]=(int[])part.Topology[slot].Clone();slot++;return null;}
    phase++;slot=0;
   }
   if(slot<numbers.Native.Length){
    var indices=new List<int>();part.mesh.GetTriangles(indices,slot);
    numbers.Native[slot++]=indices.ToArray();return null;
   }
   return Task.Run(numbers.Prepare);
  }
  internal void Publish(PreparedInput result){
   if(result.FinalTopology!=null)Clothing59.PrimeFinalTopology(Input.Part,result.FinalTopology);
   var p=Input.Policy;
   if(p!=null&&ReferenceEquals(profiles.GetValueOrDefault(p.Def),p.Profile)&&
      ReferenceEquals(labels.GetValueOrDefault((p.Def,p.Shape)),p.Labels))
    serialized.TryAdd((p.Def,p.Shape,"base",p.Profile.coveredTailRoot),result.BasePolicy);
   if(result.Geometry!=null&&ClothingFitCache59.PublishFingerprint(Input.Part,result.Fingerprint)==result.Fingerprint)
    captured.GetValue(Input.Part,_=>result.Geometry);
  }
 }
 static IEnumerator<InputSeed> seeds;
 static OwnerSeed preparingInput;
 static Task<PreparedInput> seedTask;
 static bool seedComplete;
 static IEnumerable<InputSeed> EnumerateSeeds(){
  foreach(var (key,part) in sources){
   var (def,shape)=key;
   if(CanFitPanels(def,shape))yield return new(part,new(def,shape,profiles[def],labels[key]));
  }
  foreach(var part in Clothing59.LoadedFitInputs())if(part!=null)yield return new(part);
 }
 static void ResetInputSeeds(string def){
  // A late reload can invalidate policy objects. Drain the old single worker before starting another.
  seeds?.Dispose();seeds=null;preparingInput=null;seedComplete=false;
  foreach(var k in serialized.Keys.Where(k=>k.Def==def).ToArray())serialized.Remove(k);
 }
 internal static void PumpPanelInputs(bool mayStart){
  if(seedTask!=null){
   if(!seedTask.IsCompleted)return;
   if(seedTask.IsCompletedSuccessfully)preparingInput?.Publish(seedTask.Result);
   else _=seedTask.Exception; // Ordinary live capture still owns unsupported inputs.
   seedTask=null;preparingInput=null;
  }
  if(!mayStart||seedComplete)return;
  if(preparingInput==null){
   seeds??=EnumerateSeeds().GetEnumerator();
   if(!seeds.MoveNext()){seeds.Dispose();seeds=null;seedComplete=true;return;}
   var seed=seeds.Current;
   if(seed.Policy==null&&captured.TryGetValue(seed.Part,out _))return;
   preparingInput=new OwnerSeed(seed);
  }
  try {seedTask=preparingInput.Advance();}
  catch(Exception error) when(error is UnityException or InvalidOperationException or ArgumentException or IOException){
   // An optional asset may stop being readable. Leave its real wear path authoritative.
   preparingInput=null;
  }
 }
}
