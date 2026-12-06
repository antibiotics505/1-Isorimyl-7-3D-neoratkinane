using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Two compact, bounded springs per ADULT FEMALE registered Ratkin. No mesh upload,
// skeleton traversal, random oscillator, or per-frame equipment scan.
static class BreastMotion54 {
 public static readonly bool Enabled=(!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinbreast54"));
 public static int Quality=-1; // -1 auto,0 off,1 pose,2 low,3 high. Review override.
 internal static float CartonRim;
 internal static bool CartonContact;
 internal static float CartonOffset;
 public static bool Fixture=default;public static Vector3 FixtureLeft=default,FixtureRight=default;
 public static double UpdateMs;public static long UpdateBytes,Solves,Resets,Draws;
 public static int AutoLevel=3;static int budgetFrame=-1;static float lastReal,slowTime,fastTime;
 sealed class State {
  public int frame=-1,map=-1,size=-1,lod=3,clockDomain;public double tick=-1;public float accum;
  public Vector3 point,velocity,accel,left,right,lv,rv,oldLeft,oldRight,shownLeft,shownRight;
  public Vector3 pointL,pointR,velocityL,velocityR,accelL,accelR;
  public Vector4 region;public float maximum;public long updates;
 }
 static readonly ConditionalWeakTable<Pawn,State> states=new();
 static readonly Dictionary<Material,Material> skins=new(),outlines=new();
 static readonly MaterialPropertyBlock blank=new();static State current;
 static readonly BreastSpring54[,] springs=MakeSprings();
 static BreastSpring54[,] MakeSprings(){var a=new BreastSpring54[3,3];for(int s=0;s<3;s++)for(int l=0;l<3;l++)a[s,l]=new BreastSpring54(1f/(l==2?60:l==1?30:15),s==2?2.4f:s==1?3.0f:4.4f,.48f);return a;}
 static Vector3 Limit(Vector3 v,Vector3 cap){float t=v.x*v.x/(cap.x*cap.x)+v.y*v.y/(cap.y*cap.y)+v.z*v.z/(cap.z*cap.z);return t>1?v/MathF.Sqrt(t):v;}
 static Vector3 Safe(Vector3 v,int size,float side){
  // Analytic worst negative directional derivative of the C2 field. Each half
  // has disjoint support; det(I+d*grad(w))=1+dot(d,grad(w)) >= .38.
  float front=size==2?1.875f/.140f:size==1?1.875f/.093f:1.875f/.062f;
  float risk=Math.Max(-side*v.x,0)*(1.875f/.078f)+Math.Max(-v.y,0)*(1.875f/.070f)+Math.Max(v.y,0)*15+Math.Max(-v.z,0)*front;
  return risk>.62f?v*(.62f/risk):v;
 }
 static void Integrate(BreastSpring54 k,ref Vector3 x,ref Vector3 v,Vector3 target){k.Step(ref x.x,ref v.x,target.x);k.Step(ref x.y,ref v.y,target.y);k.Step(ref x.z,ref v.z,target.z);}
 static void Budget(){
  if(budgetFrame==Time.frameCount)return;budgetFrame=Time.frameCount;
  float now=Time.realtimeSinceStartup,dt=now-lastReal;lastReal=now;if(dt<=0||dt>.15f)return;
  if(dt>.024f){slowTime+=dt;fastTime=0;}else if(dt<.019f){fastTime+=dt;slowTime=0;}else{slowTime=fastTime=0;}
  if(slowTime>1.2f){AutoLevel=Math.Max(1,AutoLevel-1);slowTime=0;}if(fastTime>3){AutoLevel=Math.Min(3,AutoLevel+1);fastTime=0;}
 }
 public static void Begin(FigureFrame f){
  current=null;if(!Enabled||Quality==0)return;var p=f.Pawn;var profile=BodyProfile53.Read(p);
  if(!profile.Ready||p.ageTracker.AgeBiologicalYears<18||!f.BodyShown)return;
  int size=profile.Shape=="FatChest"?2:profile.Shape=="HulkChest"?1:profile.Shape=="Thin"?0:-1;if(size<0)return;
  long stamp=System.Diagnostics.Stopwatch.GetTimestamp(),bytes=GC.GetAllocatedBytesForCurrentThread();
  Budget();var s=states.GetOrCreateValue(p);current=s;
  double tick=BodyPartMotion.PreciseClock;int domain=BodyPartMotion.ClockDomain,map=p.MapHeld?.uniqueID??-1;
  if(s.frame==Time.frameCount&&s.clockDomain==domain&&s.map==map&&s.size==size)return;
  s.frame=Time.frameCount;float dt=(float)((tick-s.tick)/60d);
  var physical=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*BodyProfile53.Root(f);
  var inverse=physical.inverse;
  // Probe the REAL posed chest centre, including the accepted automatic Q bounce.
  var e=ElasticMotion52.Current;var point=physical.MultiplyPoint3x4(new Vector3(0,.69f+e.y*.52f,.115f));
  var lateral=physical.MultiplyVector(new Vector3(.065f,0,0));var pointL=point-lateral;var pointR=point+lateral;
  var gravity=inverse.MultiplyVector(Vector3.down).normalized;
  float strength=size==2?1:size==1?.57f:.20f;
  s.region=size==2?new(1.29f,1.37f,.155f,.295f):size==1?new(1.355f,1.435f,.155f,.248f):new(1.375f,1.445f,.16f,.222f);
  float recline=Math.Clamp(-gravity.z,0,1),prone=Math.Clamp(gravity.z,0,1);
  // Standing is exactly the existing rest mesh. Side gravity tilts the volume;
  // supine spreads/recedes, prone compresses instead of penetrating the floor.
  var pose=new Vector3(gravity.x*.032f,-MathF.Abs(gravity.x)*.004f,-recline*.038f-prone*.035f)*strength;
  var spread=new Vector3((recline*.033f+prone*.018f)*strength,0,0);
  var targetL=pose-spread;var targetR=pose+spread;
  float range=Find.CameraDriver?.RootSize??5;int desired=Quality<0?(range>10?1:range>4?2:3):Quality;
  s.lod=Quality<0?Math.Min(desired,AutoLevel):desired;
  bool reset=s.tick<0||s.clockDomain!=domain||dt<0||dt>.25f||s.map!=map||s.size!=size||(point-s.point).sqrMagnitude>4;
  if(reset){s.left=s.oldLeft=s.shownLeft=targetL;s.right=s.oldRight=s.shownRight=targetR;s.lv=s.rv=s.velocity=s.accel=s.velocityL=s.velocityR=s.accelL=s.accelR=Vector3.zero;s.accum=0;Resets++;}
  else if(dt>0){
   var velocityL=(pointL-s.pointL)/dt;var velocityR=(pointR-s.pointR)/dt;
   var accelerationL=Limit(inverse.MultiplyVector((velocityL-s.velocityL)/dt)/.46f,new Vector3(10,14,10));
   var accelerationR=Limit(inverse.MultiplyVector((velocityR-s.velocityR)/dt)/.46f,new Vector3(10,14,10));
   float filter=1-MathF.Exp(-dt/.065f);s.accelL=Vector3.Lerp(s.accelL,accelerationL,filter);s.accelR=Vector3.Lerp(s.accelR,accelerationR,filter);s.velocityL=velocityL;s.velocityR=velocityR;
   var inertiaL=Limit(-s.accelL*(.015f*strength),new Vector3(.045f,.075f,.045f)*strength);
   var inertiaR=Limit(-s.accelR*(.015f*strength),new Vector3(.045f,.075f,.045f)*strength);
   if(f.Dead)inertiaL=inertiaR=Vector3.zero;
   if(s.lod==1){float t=1-MathF.Exp(-dt*10);s.left=Vector3.Lerp(s.left,targetL,t);s.right=Vector3.Lerp(s.right,targetR,t);s.shownLeft=s.left;s.shownRight=s.right;s.lv=s.rv=Vector3.zero;s.accum=0;}
   else {
    int level=s.lod==3?2:1;float step=level==2?1f/60:1f/30;s.accum+=Math.Min(dt,.1f);int n=0;
    while(s.accum>=step&&n++<6){s.oldLeft=s.left;s.oldRight=s.right;var k=springs[size,level];
     Integrate(k,ref s.left,ref s.lv,targetL+inertiaL);Integrate(k,ref s.right,ref s.rv,targetR+inertiaR);
     var cap=new Vector3(.060f,.050f,.058f)*strength;var cl=Limit(s.left,cap);var cr=Limit(s.right,cap);
     if(cl!=s.left){s.left=cl;s.lv*=.25f;}if(cr!=s.right){s.right=cr;s.rv*=.25f;}
     s.accum-=step;Solves++;s.updates++;
    }
    s.accum=Math.Min(s.accum,step);float blend=s.accum/step;s.shownLeft=Vector3.Lerp(s.oldLeft,s.left,blend);s.shownRight=Vector3.Lerp(s.oldRight,s.right,blend);
   }
  }
  s.tick=tick;s.clockDomain=domain;s.point=point;s.pointL=pointL;s.pointR=pointR;s.map=map;s.size=size;
  if(Fixture){s.shownLeft=FixtureLeft;s.shownRight=FixtureRight;}
  s.shownLeft=Safe(s.shownLeft,size,-1);s.shownRight=Safe(s.shownRight,size,1);
  s.maximum=Math.Max(s.maximum,Math.Max(s.shownLeft.magnitude,s.shownRight.magnitude));
  UpdateMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-stamp)*1000.0/System.Diagnostics.Stopwatch.Frequency;UpdateBytes+=GC.GetAllocatedBytesForCurrentThread()-bytes;
 }
 public static object Snapshot(Pawn p){if(!states.TryGetValue(p,out var s))return new{active=false};return new{active=true,s.size,s.lod,left=new[]{s.shownLeft.x,s.shownLeft.y,s.shownLeft.z},right=new[]{s.shownRight.x,s.shownRight.y,s.shownRight.z},s.maximum,s.updates};}
 public static Vector3 Left(Pawn p)=>states.TryGetValue(p,out var s)?s.shownLeft:Vector3.zero;
 static bool Body(Part p)=>p.mesh.name.StartsWith("Body53_")||p.mesh.name.StartsWith("Clothing59_RK_WorkerWear_")||Clothing59.FollowsBreast(p);
 internal static bool UsesBodyMotion(Part part)=>Body(part);
 public static Material MaterialFor(Part p,Material original,bool outline=false){
  if(!Enabled||current==null||!Body(p))return original;
  var cache=outline?outlines:skins;if(!cache.TryGetValue(original,out var m)){
   m=new Material(DefDatabase<ShaderDef>.GetNamed(outline?"RatkinBodyMotionOutline54":(Math.Abs(original.GetFloat("_RecolorKind")-4.4f)<.01f||Math.Abs(original.GetFloat("_RecolorKind")-4.48f)<.009f||Math.Abs(original.GetFloat("_RecolorKind")-4.16f)<.009f)?"RatkinBodyMotionAlpha54":"RatkinBodyMotion54").Shader);m.CopyPropertiesFromMaterial(original);cache[original]=m;
   Log.Message($"[Breast54 material] outline={outline} Skin={original.GetFloat("_Skin")}/{m.GetFloat("_Skin")} Color={original.color}/{m.color} Texture={original.mainTexture?.name}/{m.mainTexture?.name}");
  }
  // IsoRim supplies view/sun globally. GetVector on an unauthored material
  // returns zero; explicitly copying it would MASK those globals and break normals.
  if(outline){m.SetFloat("_Width",original.GetFloat("_Width"));m.SetFloat("_DepthPush",original.GetFloat("_DepthPush"));}
  else ApplyMotionLighting(m);
  if(outline)ApplyMotionView(m);
  return m;
 }
 internal static void ApplyMotionLighting(Material m){
  m.SetFloat("_SkinMode",PlaybackMod.SkinMode);
  m.SetFloat("_SkinLightMode",PlaybackMod.SkinLightMode);
  ApplyMotionView(m);
 }
 static void ApplyMotionView(Material m){
  foreach(var id in GlobalIds)if(Shader.TryGetGlobalVector(id,out var value))m.SetVector(id,value);
 }
 static readonly int[] GlobalIds={Shader.PropertyToID("_IsoView"),Shader.PropertyToID("_IsoEye"),Shader.PropertyToID("_IsoSun")};
 public static MaterialPropertyBlock Properties(Part p,MaterialPropertyBlock original){
  if(!Enabled||current==null||!Body(p))return original;var b=original??blank;
  bool carton=p.mesh.name.StartsWith("Body53_")&&CartonContact;
  b.SetVector("_BreastLeft54",new(current.shownLeft.x,current.shownLeft.y,current.shownLeft.z,carton?1:0));b.SetVector("_BreastRight54",new(current.shownRight.x,current.shownRight.y,current.shownRight.z,carton?CartonOffset:0));var region=current.region;
  if(CartonRim>0){
   // The lip anchors contact while the exposed upper tissue retains its two springs.
   region.x=Math.Max(region.x,(CartonRim-.004f)/.46f);region.y=region.x+.095f;

  }
  b.SetVector("_BreastRegion54",region);Draws++;return b;
 }
}
