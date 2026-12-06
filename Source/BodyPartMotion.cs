using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Optional binding to the installed DG animation evaluator. No copied sine,
// random-event generator or required assembly reference. All source samples
// honor the upstream switches, actor filters and camera-distance policy.
static class BodyPartMotion {
 public readonly record struct Sample(Vector3 Offset,float Angle,Vector2 Scale) {
  public static Sample Identity=>new(Vector3.zero,0,Vector2.one);
  public static Sample Blend(Sample a,Sample b,float t)=>new(a.Offset+(b.Offset-a.Offset)*t,a.Angle+(b.Angle-a.Angle)*t,a.Scale+(b.Scale-a.Scale)*t);
 }
 sealed class Cache {public int Start=int.MinValue,Interval,SettingsKey;public readonly Sample[] A=new Sample[4],B=new Sample[4];}
 static ConditionalWeakTable<Pawn,Cache> cache=new();
 static Func<Pawn,PawnDrawParms,string,int,Sample> evaluate;
 static Func<PawnDrawParms,bool> eligible,enabled;
 static Func<int> interval;static Func<float> distance;static Func<bool> tailBreathing,tailFlick;
 public static bool Available{get;private set;}public static string Status="not initialized";
 public static bool SuppressedForReview=default;public static float ReviewTick=float.NaN;
 public static int SourceCalls;public static double SourceMilliseconds;
 static int lastTick=-1;static float tickTime;
 static T BindGetter<T>(Type t,string name)=>Expression.Lambda<Func<T>>(Expression.Field(null,t.GetField(name))).Compile()();
 static Func<T> Getter<T>(Type t,string name)=>Expression.Lambda<Func<T>>(Expression.Field(null,t.GetField(name))).Compile();
 public static void Init(){
  if(!LoadedModManager.RunningModsListForReading.Any(m=>m.PackageId.Equals("dtrndg.rkbodypartanimate",StringComparison.OrdinalIgnoreCase))){Status="optional DG mod absent; neutral pose";return;}
  try{
   var type=AccessTools.TypeByName("HARAnimate.Animation.AnimatorSystem");var method=type?.GetMethod("Evaluate",BindingFlags.Public|BindingFlags.Static);if(method==null)throw new Exception("AnimatorSystem.Evaluate unavailable");
   var p=Expression.Parameter(typeof(Pawn),"pawn");var q=Expression.Parameter(typeof(PawnDrawParms),"parms");var l=Expression.Parameter(typeof(string),"label");var t=Expression.Parameter(typeof(int),"tick");var value=Expression.Variable(method.ReturnType,"sample");
   var make=Expression.New(typeof(Sample).GetConstructor(new[]{typeof(Vector3),typeof(float),typeof(Vector2)}),Expression.Field(value,"Offset"),Expression.Field(value,"Angle"),Expression.Field(value,"Scale"));
   evaluate=Expression.Lambda<Func<Pawn,PawnDrawParms,string,int,Sample>>(Expression.Block(new[]{value},Expression.Assign(value,Expression.Call(method,p,q,l,t)),make),p,q,l,t).Compile();
   var policy=AccessTools.TypeByName("HARAnimate.HarmonyPatches");eligible=(Func<PawnDrawParms,bool>)Delegate.CreateDelegate(typeof(Func<PawnDrawParms,bool>),policy.GetMethod("ShouldAnimate"));enabled=(Func<PawnDrawParms,bool>)Delegate.CreateDelegate(typeof(Func<PawnDrawParms,bool>),policy.GetMethod("ShouldAnimateSettings"));
   var settings=AccessTools.TypeByName("HARAnimate.HARAnimateSettings");interval=Getter<int>(settings,"CacheRefreshTick");distance=Getter<float>(settings,"EnableScale");var rk=AccessTools.TypeByName("RKBodyPartAnimate.RKBodyPartAnimateSettings");tailBreathing=Getter<bool>(rk,"EnableTailBreathing");tailFlick=Getter<bool>(rk,"EnableTailFlick");Available=true;Status="DG AnimatorSystem.Evaluate; original settings; interpolated cache samples";
  }catch(Exception e){Available=false;Status="optional API unavailable; neutral pose: "+e.Message;Log.Warning("[RatkinBodyMotion] "+Status);}
  Log.Message("[RatkinBodyMotion] "+Status);
 }
 static float Now(){
  if(float.IsFinite(ReviewTick))return ReviewTick;
  int tick=Find.TickManager.TicksGame;if(lastTick!=tick){lastTick=tick;tickTime=Time.realtimeSinceStartup;}
  if(Find.TickManager.Paused)return tick;
  return tick+Mathf.Clamp01((Time.realtimeSinceStartup-tickTime)*60f);
 }
 public static float Clock=>Now();
 public static bool TailAllowed(Pawn p)=>Allows(p)&&(tailBreathing()||tailFlick());
 public static bool Allows(Pawn pawn){
  if(!Available||SuppressedForReview)return false;
  var q=PawnDrawParms.Default;q.pawn=pawn;q.dead=pawn.Dead;q.posture=pawn.GetPosture();q.bed=pawn.CurrentBed();q.facing=pawn.Rotation;q.flags=PawnRenderFlags.Clothes|PawnRenderFlags.Headgear;
  return eligible(q)&&enabled(q)&&Find.CameraDriver.RootSize<=Find.CameraDriver.config.sizeRange.min+distance();
 }
 public static Sample Read(Pawn pawn,int channel){
  if(!Available||SuppressedForReview)return Sample.Identity;
  var parms=PawnDrawParms.Default;parms.pawn=pawn;parms.dead=pawn.Dead;parms.posture=pawn.GetPosture();parms.bed=pawn.CurrentBed();parms.facing=pawn.Rotation;parms.flags=PawnRenderFlags.Clothes|PawnRenderFlags.Headgear;
  if(!eligible(parms)||!enabled(parms)||Find.CameraDriver.RootSize>Find.CameraDriver.config.sizeRange.min+distance())return Sample.Identity;
  float time=Now();int step=Math.Clamp(interval(),1,60),start=(int)Math.Floor(time/step)*step;var c=cache.GetOrCreateValue(pawn);
  int key=(int)parms.posture;
  if(c.Start!=start||c.Interval!=step||c.SettingsKey!=key){
   bool reuse=c.Start+step==start&&c.Interval==step&&c.SettingsKey==key;
   long begin=System.Diagnostics.Stopwatch.GetTimestamp();
   for(int ch=0;ch<4;ch++){
    // Canonical sprite projections become fixed character-space channels.
    // The 3D mesh never changes its anatomical side with camera direction.
    parms.facing=ch==2?Rot4.West:Rot4.South;string label=ch==0?"left ear":ch==1?"right ear":"tail";
    if(reuse)c.A[ch]=c.B[ch];else{c.A[ch]=evaluate(pawn,parms,label,start);SourceCalls++;}
    c.B[ch]=evaluate(pawn,parms,label,start+step);SourceCalls++;
   }
   SourceMilliseconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-begin)*1000.0/System.Diagnostics.Stopwatch.Frequency;c.Start=start;c.Interval=step;c.SettingsKey=key;
  }
  return Sample.Blend(c.A[channel],c.B[channel],Mathf.Clamp01((time-start)/step));
 }
 public static Matrix4x4 EarPose(Pawn p,int side,Vector3 pivot,float height){
  var a=Read(p,side);float y=Math.Clamp(a.Scale.y+a.Offset.z/Math.Max(.05f,height),.65f,1.35f);float angle=a.Angle+Mathf.Atan2(a.Offset.x,Math.Max(.05f,height))*Mathf.Rad2Deg;
  return Matrix4x4.Translate(pivot)*Matrix4x4.Rotate(Quaternion.AngleAxis(angle,Vector3.forward))*Matrix4x4.Scale(new Vector3(Math.Clamp(a.Scale.x,.65f,1.35f),y,1))*Matrix4x4.Translate(-pivot);
 }
}
