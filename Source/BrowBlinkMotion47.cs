using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

static class BrowBlinkMotion47 {
 internal record Endpoints(Part Open,Part Half,Part Closed);
 static readonly Dictionary<(string name,string style,string expression,string lid),Endpoints> recipes=new();
 static readonly Dictionary<(Part,Part,int),Part> prepared=new();
 internal static int GeometryBuilds,ResolvedAnimated,ValidatedNormal,ValidatedAlternate;
 internal static bool Enabled=!GenCommandLine.CommandLineArgPassed("ratkinbrowmotionoff47");
 internal static int RejectedRecipes {get;private set;}
 internal static bool StartupComplete {get;private set;}
 internal static void Init(Dictionary<(string,string,string),Part> input){
  // Stage the whole packaged contract before exposing it; never make a first-drawn pawn the validator.
  var staged=new Dictionary<(string,string,string,string),Endpoints>();
  RejectedRecipes=0;var checkedPairs=new HashSet<(Part,Part)>();
  foreach(var lid in new[]{"Normal","Cute","Pointy","Sleepy"})
   foreach(var style in new[]{"Normal","Cool","Futomayu"})
    foreach(var expression in new[]{"normal","angled","flat","s-shaped"})
     foreach(var name in new[]{"Brow_Module_L","Brow_Module_R"}){
      var id=name+"/"+style+"/"+expression+"/"+lid;
      Part Get(string pose)=>input.TryGetValue((name,style,expression+"__"+lid+"__"+pose),out var p)&&p!=null?p:throw new InvalidDataException("Missing packaged brow "+id+"/"+pose);
      try{
      var open=Get("normal");var half=Get("half");var closed=Get("close");var wink=Get("wink");
      if(!ReferenceEquals(wink,name.EndsWith("_L",StringComparison.Ordinal)?closed:open))throw new InvalidDataException("Unexpected authored wink alias "+id);
      foreach(var target in new[]{half,closed})if(!checkedPairs.Contains((open,target))){if(!Compatible(open,target))throw new InvalidDataException("Unverified packaged brow endpoints "+id);checkedPairs.Add((open,target));}
      staged.Add((name,style,expression,lid),new(open,half,closed));
      }catch(InvalidDataException e){RejectedRecipes++;AssetCompatibility.Fault("brow asset",id,e);}
     }
  recipes.Clear();foreach(var row in staged)recipes.Add(row.Key,row.Value);
  ValidatedNormal=staged.Keys.Count(k=>k.Item4=="Normal");ValidatedAlternate=staged.Count-ValidatedNormal;StartupComplete=true;
  Log.Message($"[Ratkin brow import] validated Normal={ValidatedNormal}/24 alternate endpoints={ValidatedAlternate}/72 rejected={RejectedRecipes}");
 }
 internal static bool HasPair(string style,string shape,string lid)=>recipes.ContainsKey(("Brow_Module_L",style,shape,lid))&&recipes.ContainsKey(("Brow_Module_R",style,shape,lid));
 static bool Compatible(Part a,Part b){
  if(a.anchor!="head"||a.anchor!=b.anchor||a.basis.Length!=b.basis.Length||a.normals.Length!=a.basis.Length||b.normals.Length!=b.basis.Length||
     !a.materialIds.SequenceEqual(b.materialIds)||!a.mesh.uv.SequenceEqual(b.mesh.uv))return false;
  for(int i=0;i<a.basis.Length;i++){
   var p=a.basis[i];var q=b.basis[i];var n=a.normals[i];var m=b.normals[i];
   if(!Finite(p)||!Finite(q)||!Finite(n)||!Finite(m))return false;
   if(p.z<=.106f)continue;
   var t=q-p;if(MathF.Abs(t.x)>.002f||MathF.Abs(t.y)>.002f||MathF.Abs(t.z)>.028f)return false;
  }
  return true;
 }
 static bool Finite(Vector3 p)=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z);
 static float S(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0f,1f);return t*t*(3-2*t);}
 internal static Part External(Part original,FaceLive47.State s,float phase)
  => JellyEyes47.ExternalLidSurface&&original!=null?Resolve(original.mesh.name,s,phase):null;
 internal static Part Resolve(string name,FaceLive47.State s,float phase){
  if(!Enabled||!StartupComplete||s==null||s.lidShape is not ("normal" or "half" or "close" or "wink")||!name.StartsWith("Brow_Module_",StringComparison.Ordinal))return null;

  if(!recipes.TryGetValue((name,s.browStyle,s.browShape,s.lidStyle),out var pair))return null;
  var neutral=pair.Open;
  if(phase<=0||s.lidShape=="wink"&&!name.EndsWith("_L",StringComparison.Ordinal))return neutral;
  int slot=Math.Clamp((int)MathF.Round(phase*64f),0,64);
  if(slot==0)return neutral;
  // A distinctive half endpoint must remain part of its own family's trajectory.

  var authored=pair.Closed;

  // Cache by the complete source triple, including the named trajectory, even for future aliases.
  if(s.lidStyle!="Normal")return AlternateSurface(pair,slot,slot);
  if(prepared.TryGetValue((neutral,authored,slot),out var ready)){ResolvedAnimated++;return ready;}
  float t=slot/64f;
  float d=S(0,.42f,t)*(.86f+.09f*MathF.Sin(t*MathF.PI));
  float rise=.0015f*S(0,.48f,t)*(1-.24f*t);
  var p=new Vector3[neutral.basis.Length];var n=new Vector3[p.Length];
  for(int i=0;i<p.Length;i++){
   var a=neutral.basis[i]; if(a.z<=.106f){p[i]=a;n[i]=neutral.normals[i];continue;} var diff=authored.basis[i]-a;
   var z=Math.Clamp(diff.z,-.0015f,.0095f)*d;
   var lift=rise*S(.106f,.137f,a.z);
   var front=S(.106f,.123f,a.z);p[i]=new(a.x+diff.x*d*front,a.y+diff.y*d*front+lift,a.z+z*front);
   var norm=Vector3.Lerp(neutral.normals[i],authored.normals[i],d*front);
   n[i]=norm.sqrMagnitude>1e-12f?norm.normalized:neutral.normals[i];
  }
  ready=new Part(neutral,p,n,neutral.mesh.name);prepared[(neutral,authored,slot)]=ready;GeometryBuilds++;ResolvedAnimated++;return ready;
 }
 sealed class NativeClock {
  internal string Lid;
  internal float Time,Left,Right,LeftDepth,RightDepth;
  internal int Frame=-1;
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FaceLive47.State,NativeClock> clocks=new();
 internal static Part NativeAlternate(string name,FaceLive47.State s){
  if(!Enabled||JellyEyes47.ExternalLidSurface||s==null||s.lidStyle is not ("Cute" or "Pointy" or "Sleepy")||!name.StartsWith("Brow_Module_",StringComparison.Ordinal))return null;
  if(s.lidShape is not ("normal" or "half" or "close" or "wink")){clocks.Remove(s);return null;}
  if(!recipes.TryGetValue((name,s.browStyle,s.browShape,s.lidStyle),out var pair))return null;
  var clock=clocks.GetValue(s,static _=>new NativeClock());
  int frame=Time.frameCount;float now=Time.unscaledTime;
  if(clock.Frame!=frame||clock.Lid!=s.lidStyle){
   float right=s.lidShape switch {"half"=>.5f,"close"=>1f,_=>0f};
   float left=s.lidShape=="wink"?1f:right;
   float dt=now-clock.Time;
   if(clock.Lid!=s.lidStyle||dt<0f||dt>.24f){clock.Left=clock.LeftDepth=left;clock.Right=clock.RightDepth=right;}
   else{
    clock.Left=Advance(clock.Left,left,dt);clock.Right=Advance(clock.Right,right,dt);
    clock.LeftDepth=ContactDepth(clock.LeftDepth,left,dt);clock.RightDepth=ContactDepth(clock.RightDepth,right,dt);
   }
   clock.Lid=s.lidStyle;clock.Time=now;clock.Frame=frame;
  }
  // Same native 8 intervals and rates as Normal; the external clock may supply all 64 slots.
  bool leftSide=name.EndsWith("_L",StringComparison.Ordinal);
  int slot=NativeSlot(leftSide?clock.Left:clock.Right);
  int depth=NativeSlot(leftSide?clock.LeftDepth:clock.RightDepth);
  return depth==0&&slot==0?pair.Open:AlternateSurface(pair,slot,depth);
 }
 static int NativeSlot(float value)=>8*Math.Clamp((int)MathF.Round(value*8f),0,8);
 static float ContactDepth(float current,float target,float dt){
  // The three native closed scalps step immediately. Seven eighths is the first
  // native depth station which clears all 72 recipes at front and both obliques.
  // Start release from the depth actually drawn, including interrupted blinks.
  float floor=target==1f?7f/8f:target;
  return Math.Max(floor,Advance(current,target,dt));
 }
 static float Advance(float current,float target,float dt){
  float d=target-current,step=dt*(d>0f?8f:11f);
  return current+Math.Clamp(d,-step,step);
 }

 static readonly Dictionary<(Part,Part,Part,int,int),Part> alternatePoses=new();
 static Part AlternateSurface(Endpoints pair,int slot,int depthSlot){
  var key=(pair.Open,pair.Half,pair.Closed,slot,depthSlot);
  if(alternatePoses.TryGetValue(key,out var ready)){ResolvedAnimated++;return ready;}
  float phase=slot/64f;var a=phase<=.5f?pair.Open:pair.Half;var b=phase<=.5f?pair.Half:pair.Closed;
  float u=phase<=.5f?S(0,.5f,phase):S(.5f,1,phase);
  float depthPhase=depthSlot/64f;
  var depthA=depthPhase<=.5f?pair.Open:pair.Half;
  var depthB=depthPhase<=.5f?pair.Half:pair.Closed;
  float depthU=depthPhase<=.5f?S(0,.5f,depthPhase):S(.5f,1,depthPhase);
  var rest=pair.Open;var p=(Vector3[])rest.basis.Clone();var n=(Vector3[])rest.normals.Clone();
  for(int i=0;i<p.Length;i++){
   var v=p[i];if(v.z<=.106f)continue;
   var delta=Vector3.Lerp(a.basis[i],b.basis[i],u)-v;
   float w=S(.106f,.123f,v.z);
   // Use source travel only. The caps are the measured outward and inward bounds of V10f.
   float support=Vector3.Lerp(depthA.basis[i],depthB.basis[i],depthU).z-v.z;
   // The native head switches discretely. Match its authored depth immediately while
   // pressure and release follow the continuous clock over the visible brow only.
   float press=.00065f*S(0,1,phase)*S(.106f,.137f,v.z);
   p[i]=new(v.x+delta.x*w,v.y+delta.y*w-press,v.z+Math.Clamp(support,-.001425f,.009025f)*w);
   var normal=Vector3.Lerp(rest.normals[i],Vector3.Lerp(a.normals[i],b.normals[i],u),w);
   if(normal.sqrMagnitude>1e-12f)n[i]=normal.normalized;
  }
  ready=new Part(rest,p,n,rest.mesh.name);alternatePoses.Add(key,ready);GeometryBuilds++;ResolvedAnimated++;return ready;
 }
}


