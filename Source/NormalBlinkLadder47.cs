using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Opt-in proof: authored Normal open/closed mesh data. No live vertex uploads,
// shared sparse head split and finite poses; no replacement of non-Normal art.
static class NormalBlinkLadder47{
 internal const int Last=8;
 internal static bool Requested=>!JellyEyes47.ExternalLidSurface&&(PlaybackMod.Preferences!=null||GenCommandLine.CommandLineArgPassed("ratkinlidladder47"));
 static readonly string[] parts={"Head_Skin","Eye_Sclera_L","Eye_Sclera_R","Lash_Upper_L","Lash_Upper_R","Eye_Corner_L","Eye_Corner_R"};
 static readonly Dictionary<string,Part[]> poses=new();
 static Part headBase;static bool ready,browSync=true;
 static Dictionary<(string,string,string),Part> authoredPoses;
 static readonly Dictionary<(string,string,string),Part[]> synchronizedBrows=new();
 internal static void ReviewBrowSync(bool enabled){browSync=enabled;}
 internal static bool BrowSyncEnabled=>browSync&&ready;
 internal static int BrowVariants=>synchronizedBrows.Values.Where(p=>p!=null).Sum(p=>p.Count(a=>a!=null));
 internal static bool Active(FaceLive47.State s)=>ready&&s!=null&&s.lidStyle=="Normal"&&s.lidShape is ("normal" or "half" or "close");
 internal static bool Closed(FaceLive47.State s)=>Active(s)&&s.lidStep==Last;
 internal static bool Transition(FaceLive47.State s)=>Active(s)&&s.lidStep>0&&s.lidStep<Last;
 internal static void Init(Dictionary<(string,string,string),Part> authored){
  if(!Requested)return;
  try{
   var built=new Dictionary<string,Part[]>();
   foreach(string name in parts){
    var a=authored[(name,"Normal","normal")];var b=authored[(name,"Normal","close")];
    if(!a.SameImmutableTopology(b))throw new InvalidOperationException("Incompatible authored endpoints "+name);
    var set=new Part[Last+1];set[0]=a;set[Last]=b;
    int[][] moving=a.Topology;
    if(name=="Head_Skin"){
     bool[] changed=new bool[a.basis.Length];int count=0;
     // Exact equality alone is not sufficient for epsilon triangle boundary
     // normals. Preserve any coordinate or normal delta > exported noise.
     for(int i=0;i<changed.Length;i++){changed[i]=(a.basis[i]-b.basis[i]).sqrMagnitude>1e-12f||(a.normals[i]-b.normals[i]).sqrMagnitude>1e-12f;if(changed[i])count++;}
     if(count>42000)throw new InvalidOperationException("Sparse morph budget exceeded");
     var stay=new int[a.Topology.Length][]; moving=new int[a.Topology.Length][];
     for(int k=0;k<a.Topology.Length;k++){var ids=a.Topology[k];var still=new List<int>();var active=new List<int>();
      for(int i=0;i<ids.Length;i+=3){var x=ids[i];var y=ids[i+1];var z=ids[i+2];var outIds=changed[x]||changed[y]||changed[z]?active:still;outIds.Add(x);outIds.Add(y);outIds.Add(z);}
      stay[k]=still.ToArray();moving[k]=active.ToArray();
     }
     headBase=a.SlicePose(a,stay,0);
     Log.Message("[Ratkin Normal lid proof] sparse changed="+count+" moving tris="+moving.Sum(t=>t.Length/3));
    }
    for(int i=1;i<Last;i++)set[i]=a.SlicePose(b,moving,i/(float)Last);
    built[name]=set;
   }
   foreach(var kv in built) poses.Add(kv.Key,kv.Value);
   authoredPoses=authored;ready=true;
  }catch(Exception e){poses.Clear();headBase=null;authoredPoses=null;Log.Warning("[Ratkin Normal lid proof] off: "+e.Message);}
 }
 internal static void Update(FaceLive47.State s,float now){
  if(!Active(s)){s.lidStarted=false;s.lidStep=0;return;}
  float want=s.lidShape=="close"?1f:s.lidShape=="half"?.5f:0f;
  if(!s.lidStarted||now-s.lidTime>.24f){s.lidProgress=want;s.lidStarted=true;}
  else{s.lidProgress=Mathf.MoveTowards(s.lidProgress,want,Mathf.Max(0,now-s.lidTime)*(want>s.lidProgress?8f:11f));}
  s.lidTime=now;
  s.lidStep=Math.Clamp((int)MathF.Round(s.lidProgress*Last),0,Last);
 }
 internal static Part Surface(string name,FaceLive47.State s,Part fallback){
  if(!Active(s))return fallback;
  if(poses.TryGetValue(name,out var a))return a[s.lidStep];
  return BrowSurface(name,s,fallback);
 }
 static Part BrowSurface(string name,FaceLive47.State s,Part fallback){
  if(!browSync||!name.StartsWith("Brow_Module_",StringComparison.Ordinal))return fallback;
  var repaired=BrowSurfaceContact47.Resolve(name,s,s.lidStep/(float)Last);if(repaired!=null)return repaired;
  if(BrowBlinkMotion47.Enabled&&BrowBlinkMotion47.StartupComplete)return fallback; // A diagnosed incompatible recipe keeps its individual authored pose.
  var key=(name,s.browStyle,s.browShape);
  if(!synchronizedBrows.TryGetValue(key,out var ladder)){
   if(!authoredPoses.TryGetValue((name,s.browStyle,s.browShape+"__Normal__normal"),out var open)||
      !authoredPoses.TryGetValue((name,s.browStyle,s.browShape+"__Normal__close"),out var closed)||
      !open.SameImmutableTopology(closed)){
    synchronizedBrows[key]=null;return fallback;
   }
   ladder=new Part[Last+1];ladder[0]=open;ladder[Last]=closed;
   synchronizedBrows[key]=ladder;
  }
  if(ladder==null)return fallback;
  int phase=s.lidStep;
  // Keep the actual expression and original depth ordering. No camera bias,
  // global brow offset, expression freeze, or changes to hair visibility.
  return ladder[phase]??=ladder[0].SlicePose(ladder[Last],ladder[0].Topology,phase/(float)Last);
 }
 static readonly Dictionary<Part,Part> portraitSclera=new();
 internal static Part PortraitSclera(Part sclera,FaceLive47.State state){
  if(!Transition(state)||state.lidStep<Last/2)return sclera;
  if(portraitSclera.TryGetValue(sclera,out var fitted))return fitted;
  var side=sclera.mesh.name.EndsWith("_L",StringComparison.Ordinal)?"_L":"_R";
  var lash=poses["Lash_Upper"+side][state.lidStep];
  var (edgePad,depthPad)=state.lidStep switch {
   4=>(.00175f,.0008f),5=>(.002625f,.0014f),6=>(.004125f,.0036f),_=>(.005625f,.006f)
  };
  float rim=sclera.basis.Min(p=>MathF.Abs(p.x));
  float tip=lash.basis.Min(p=>MathF.Abs(p.x));
  // Limit the correction to the nasal band of the actual Normal sclera.
  const float innerStation=.048f;
  // Place the white rim behind the lash tip in both settled eye orientations.
  float slope=MathF.Abs(MathF.Tan(BookFraming.Eyes.Yaw*(MathF.PI/180f)));
  tip=MathF.Max(tip,PortraitTipAlong(sclera,lash,rim,innerStation,slope));
  tip=MathF.Max(tip,PortraitTipAlong(sclera,lash,rim,innerStation,-slope))+edgePad;
  if(tip<=rim||tip>=innerStation){portraitSclera.Add(sclera,sclera);return sclera;}
  float band=innerStation-rim,scale=(innerStation-tip)/band;
  var positions=(Vector3[])sclera.basis.Clone();
  var normals=(Vector3[])sclera.normals.Clone();
  for(int i=0;i<positions.Length;i++){
   float x=positions[i].x,a=MathF.Abs(x);
   if(a>=innerStation)continue;
   float weight=(innerStation-a)/band;
   positions[i].x=MathF.CopySign(tip+(a-rim)*scale,x);
   // Let the native skin cover the remaining bright tip as the lid crosses it.
   positions[i].z-=depthPad*weight*weight*(3f-2f*weight);
   float dz=MathF.CopySign(6f*depthPad*weight*(1f-weight)/band,x);
   var normal=normals[i];
   normal.x=(normal.x-dz*normal.z)/scale;
   normals[i]=normal.normalized;
  }
  fitted=new Part(sclera,positions,normals,sclera.mesh.name);
  portraitSclera.Add(sclera,fitted);
  return fitted;
 }
 static float PortraitTipAlong(Part sclera,Part lash,float rim,float station,float slope){
  float edge=lash.basis.Min(p=>MathF.Abs(p.x)-slope*p.z);
  float tip=rim;
  foreach(var p in sclera.basis){
   float x=MathF.Abs(p.x);
   if(x>=station)continue;
   float t=(x-rim)/(station-rim);
   tip=MathF.Max(tip,(edge+slope*p.z-t*station)/(1-t));
  }
  return tip;
 }
 internal static Part StaticHead(Part p,FaceLive47.State s)=>Transition(s)&&p.mesh.name=="Head_Skin"?headBase:null;
}






