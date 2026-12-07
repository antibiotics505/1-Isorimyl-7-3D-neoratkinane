using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using IsoRim;
using UnityEngine;
using Verse;
using RimWorld;
namespace RatkinFacePlaybackTest;

[StaticConstructorOnStartup]
static class ElasticMotion52 {
 // Native interpolation can still move a stopped pawn by tiny amounts. IsoRim
 // otherwise treats those residual deltas as walking headings and spins it.
 // Respect native facing/aim only after movement stops, on our opt-in figures.
 static ElasticMotion52(){Api.AddFacingHold(p=>Enabled&&PlaybackMod.InScope(p)&&p.pather?.Moving!=true&&!p.Dead&&p.GetPosture()==PawnPosture.Standing);}
 public static bool Enabled=>(!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinelastic52"));
 public static bool Suppressed=default,Bypass=default; public static float ClipTime=float.NaN;
 sealed class State {public readonly ElasticSignal52 Signal=new();public readonly ElasticIdle52 Idle=new();public float PoseTime=-1;public Vector3 Pose;public bool Grounded;}
 static readonly ConditionalWeakTable<Pawn,State> states=new();
 static readonly MaterialPropertyBlock empty=new();
 static readonly int toRootId=Shader.PropertyToID("_ElasticToRoot52"),fromRootId=Shader.PropertyToID("_ElasticFromRoot52");
 static readonly Dictionary<(Mesh,bool),Vector4> partKinds=new();
 static bool child57;static Matrix4x4 bodyInverse;static Vector4 value;static Pawn current;
 // Consecutive material slots and outlines often submit the identical transform.
 static bool hasDrawTransform;
 static Matrix4x4 lastMatrix,lastToRoot,lastFromRoot;
 public static int Draws;public static double UpdateMs;public static long UpdateBytes;public static float RenderedYaw;
 public static float PoseHeight,PoseLeanX,PoseLeanZ;
 public static ElasticSignal52 Signal(Pawn p)=>states.GetOrCreateValue(p).Signal;
 public static ElasticIdle52 Idle(Pawn p)=>states.GetOrCreateValue(p).Idle;
 // Optional common adapter: a future animation system reports its root motion,
 // not squash timing. One integration per animation system, never per clip.
 public static void SubmitPose(Pawn p,Vector3 localOffset,bool grounded){var s=states.GetOrCreateValue(p);s.Pose=localOffset;s.Grounded=grounded;s.PoseTime=BodyPartMotion.Clock;}
 public static void Begin(FigureFrame f){
  current=f.Pawn;child57=ChildBody57.IsChild(f.Pawn);RenderedYaw=f.Yaw;value=Vector4.zero;
  if(!Enabled||Suppressed||BabyBody58.IsBaby(f.Pawn)){hasDrawTransform=false;return;}
  long stamp=System.Diagnostics.Stopwatch.GetTimestamp(),bytes=GC.GetAllocatedBytesForCurrentThread();
  var root=BodyProfile53.Root(f);bodyInverse=(child57?ChildBody57.ElasticSpace:Matrix4x4.identity)*root.inverse;
  hasDrawTransform=false;
  var s=states.GetOrCreateValue(f.Pawn);float clock=BodyPartMotion.Clock;
  var position=f.Pawn.DrawPos;bool submitted=MathF.Abs(s.PoseTime-clock)<.01f;
  // API33 FigureHooks.Raise: drawn Y = physical Y / HeightSquash.
  // Undo that projection BEFORE measuring the body's up vector and origin.
  // This includes People.Draw's native bob/sway and BodyAnims.Apply output.
  // Lift also includes PawnFlyer jumps; Carried is independently excluded.
  var physical=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*root;
  var up=Quaternion.Inverse(Quaternion.AngleAxis(f.Yaw,Vector3.up))*physical.MultiplyVector(Vector3.up).normalized;
  float lift=submitted?s.Pose.y:physical.m13;
  PoseHeight=lift;PoseLeanX=up.x*.6f;PoseLeanZ=up.z*.6f;
  var origin=physical.MultiplyPoint3x4(Vector3.zero);
  bool grounded=submitted?s.Grounded:lift<=.006f*f.Size*BodyProfile53.Relative(f.Pawn);
  bool eligible=!f.Lying&&!f.Seated&&!f.Carried&&!f.Dead&&f.BodyShown;
  int previousResets=s.Signal.Resets;
  s.Signal.Sample(clock/60,submitted?position.x+s.Pose.x:origin.x,submitted?position.z+s.Pose.z:origin.z,lift,
    grounded,eligible,PoseLeanX,PoseLeanZ);
  if(s.Signal.Resets!=previousResets)s.Idle.Reset();
  s.Idle.Sample(clock/60,eligible,grounded&&f.Pawn.pather?.Moving!=true&&s.Signal.IdleQuiet,f.Pawn.thingIDNumber);
  value=FigureElasticPose52.Signal(s.Signal.Amount+s.Idle.Amount,s.Signal.Secondary+s.Idle.Secondary,
    ClipTime,float.IsFinite(ClipTime)?1f:SimulationGain());
  UpdateMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-stamp)*1000.0/System.Diagnostics.Stopwatch.Frequency;UpdateBytes+=GC.GetAllocatedBytesForCurrentThread()-bytes;
 }
 // The engine can override the selected speed during combat. All figures in
 // one frame share the same visual gain, including the delayed attachments.
 static TickManager speedClock;
 static int speedFrame=-1;
 static float speedGain=1f;
 static float SimulationGain(){
  var clock=Find.TickManager;
  if(clock!=speedClock){speedClock=clock;speedFrame=-1;speedGain=1f;}
  if(speedFrame==Time.frameCount)return speedGain;
  speedFrame=Time.frameCount;
  if(!clock.Paused){
   float speed=clock.TickRateMultiplier;
   // Native sprint produces stronger impulses above 2x. Keep the first
   // speed increase gentle, then attenuate those larger impulses as well.
   float target=1f/(1f+.15f*MathF.Max(0f,speed-1f)+2.25f*MathF.Max(0f,speed-2f));
   speedGain=Mathf.MoveTowards(speedGain,target,2f*MathF.Min(Time.unscaledDeltaTime,.033f));
  }
  return speedGain;
 }
 public static Vector4 Current=>value;
 internal static void ForgetMesh(Mesh mesh){partKinds.Remove((mesh,false));partKinds.Remove((mesh,true));}
 internal static bool UsesBodyWarp(Mesh mesh)=>FigureElasticPose52.Mode(mesh.name)==0;
 static bool SameMatrix(ref Matrix4x4 a,ref Matrix4x4 b){
  var lhs=MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref a,1));
  var rhs=MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref b,1));
  return lhs.SequenceEqual(rhs);
 }
 public static void Draw(Mesh mesh,Matrix4x4 matrix,Material mat,int layer,Camera camera=null,int submesh=0,MaterialPropertyBlock properties=null){
  if(!Enabled||Bypass||current!=null&&BabyBody58.IsBaby(current)){var zeroBlock=properties??empty;zeroBlock.SetVector("_Elastic52",FaceSelfShadowOwners.Pack(Vector4.zero));Graphics.DrawMesh(mesh,matrix,mat,layer,camera,submesh,zeroBlock);return;}
  var block=properties??empty;
  // Compare every input bit, including subpixel motion and signed zero.
  if(!hasDrawTransform||!SameMatrix(ref matrix,ref lastMatrix)){
   var toRoot=bodyInverse*matrix;
   var inverse=toRoot.inverse;
   lastMatrix=matrix;lastToRoot=toRoot;lastFromRoot=inverse;
   hasDrawTransform=true;
  }
  var pre=lastToRoot;var fromRoot=lastFromRoot;
  if(!partKinds.TryGetValue((mesh,child57),out var kind)){
   var bounds=mesh.bounds;
   kind=FigureElasticPose52.PartKind(pre,FigureElasticPose52.Mode(mesh.name),bounds.min.y,bounds.size.y,child57);
   partKinds.Add((mesh,child57),kind);
   if(GenCommandLine.CommandLineArgPassed("ratkinelasticdiagnostic52"))Log.Message($"[Elastic52 matrix] {mesh.name}: {pre}; inverse {fromRoot}");
  }
  block.SetVector("_Elastic52",FaceSelfShadowOwners.Pack(value));
  block.SetMatrix(toRootId,pre);block.SetMatrix(fromRootId,fromRoot);
  block.SetVector("_ElasticPart52",kind);
  Graphics.DrawMesh(mesh,matrix,mat,layer,camera,submesh,block);Draws++;
 }
}


// Both drawing backends supply actor-local geometry in the same column-matrix convention.
internal readonly struct FigureElasticPose52 {
 internal readonly Matrix4x4 ToRoot,FromRoot;
 internal readonly Vector4 Kind;
 internal static int Mode(string name)=>name?.StartsWith("Thin Tail",StringComparison.Ordinal)==true?3:
  name?.Contains("Ear_",StringComparison.Ordinal)==true?2:name!=null&&HairAssetCatalog.Has(name)?1:0;
 internal FigureElasticPose52(Matrix4x4 toRoot,Vector4 kind){
  ToRoot=toRoot;FromRoot=toRoot.inverse;Kind=kind;
 }
 internal static Vector4 PartKind(Matrix4x4 toRoot,int mode,float minY,float height,bool child){
  return mode==2?new Vector4(mode,toRoot.MultiplyPoint3x4(Vector3.up*minY).y,
      child?toRoot.MultiplyVector(Vector3.up*height).magnitude:height,0):
      new Vector4(mode,0,child?ChildBody57.ElasticSpace.MultiplyPoint3x4(ChildBody57.Tail).y:.55608116f,
      child?ChildBody57.Tail.z:-.06194464f);
 }
 internal static Vector4 Signal(float primary,float delayed,float clip,float gain){
  float q=float.IsFinite(clip)?ElasticSignal52.Clip(clip):ElasticSignal52.Presentation(Math.Clamp(primary,-.24f,.13f));
  float later=float.IsFinite(clip)?ElasticSignal52.Clip(clip-.045f):ElasticSignal52.Presentation(delayed);
  return new(q*gain,q*.45f*gain,Math.Clamp(later-q,-.16f,.16f)*gain,1);
 }
}
