using System.Reflection;
using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

// Per-pawn simulation-clock motion; no meshes, random allocations or physics
// queries in Sample. The installed API38 body renderer already owns the gait.
static class HandMotion {
 static readonly bool elasticEnabled=ElasticMotion52.Enabled; // Immutable launch option; do not reparse arguments per draw.
 delegate bool GaitReader(Pawn pawn,out float yaw,out float phase,out float gait);
 static readonly GaitReader readGait=(GaitReader)typeof(Api).Assembly.GetType("IsoRim.Animals")
  .GetMethod("LastState",BindingFlags.Static|BindingFlags.NonPublic).CreateDelegate(typeof(GaitReader));
 sealed class State {
  public double LastTick=double.NaN,NextRub,RubStart=-1;public float Move,Fold,Crawl,Low,Sleep,Run,RubDuration;
  public float Relax,TargetRelax,Spread,TargetSpread;
  public uint Random;public float NativePhase,HandPhase;
 }
 static readonly ConditionalWeakTable<Pawn,State> states=new();
 public static bool FrozenForReview=default;
 // Stable identity choices; no global Rand or per-frame string/hash allocation.
 static uint Pattern(Pawn p)=>unchecked((uint)p.thingIDNumber*747796405u+2891336453u);
 public const int HiddenHandsPose=5; // 4 remains the retired pose ID.
 public static int AutomaticPose(Pawn p,bool front)=>
  (Pattern(p)>>24)%5==0 ? HiddenHandsPose : VisiblePose(p,front);

 internal static int VisiblePose(Pawn p,bool front){
  int pose=front?1+(int)((Pattern(p)>>8)%4):(int)((Pattern(p)>>8)%5);
  // Retire the high/low rest pose without reshuffling other pawns' choices.
  return pose==4?2:pose;
 }
 public static int StyleFor(Pawn p)=>(int)((Pattern(p)>>16)%3);
 public static int ReviewStyle=-1; // Fixture only, normal default -1.
 public static int LastStyle;
 public static float LastGesture,LastCrawlStroke;
 public static string LastState="idle";
 public static float LastGait,LastPhase,LastRub,LastHandPhase,LastMove;
 static float Smooth(float t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
 static float Random(State s){s.Random^=s.Random<<13;s.Random^=s.Random>>17;s.Random^=s.Random<<5;return (s.Random>>8)*(1f/16777216f);}
 public static void Sample(FigureFrame f,HandPlacement.Result fit,int pose,out Vector3 left,out Vector3 right)
  =>SampleCore(f,fit,pose,null,0,0,out left,out right);
 internal static void SampleBook(Pawn pawn,HandPlacement.Result fit,float time,float idleAmount,out Vector3 left,out Vector3 right){
  // Keep the authored arms-at-sides pose for an unoccupied worker. Garments requiring folded hands retain their native pose.
  int pose=fit.PreferFolded?VisiblePose(pawn,true):0;
  SampleCore(default,fit,pose,pawn,time,idleAmount,out left,out right);
 }
 static void SampleCore(FigureFrame f,HandPlacement.Result fit,int pose,Pawn preview,float localTime,float localIdle,out Vector3 left,out Vector3 right){
  left=pose==0?fit.SidesLeft:fit.FoldedLeft;right=pose==0?fit.SidesRight:fit.FoldedRight;
  if(pose==2){left=fit.NarrowLeft;right=fit.NarrowRight;}
  if(pose==3){left=fit.RaisedLeft;right=fit.RaisedRight;}
  if(FrozenForReview)return;
  bool book=preview!=null;
  var pawn=book?preview:f.Pawn;
  var s=states.GetOrCreateValue(pawn);
  double tick=book?localTime*60d:BodyPartMotion.PreciseClock;
  double now=tick/60d,elapsed=(tick-s.LastTick)/60d;
  float phase=0,gait=0;
  if(!book)readGait(pawn,out _,out phase,out gait);
  bool moving=!book&&pawn.pather?.Moving==true&&!f.Lying&&!f.Seated&&!f.Carried;
  var job=book?null:pawn.CurJobDef;
  bool idleJob=job==null||job==JobDefOf.Wait||job==JobDefOf.Wait_MaintainPosture||job==JobDefOf.Wait_Wander;
  bool resting=book||idleJob&&!moving&&!f.Lying&&!f.Seated&&!f.Carried&&!f.Dead;
  bool sleeping=!book&&!f.Dead&&!f.Carried&&f.Lying&&pawn.jobs?.curDriver?.asleep==true;
  bool folded=fit.PreferFolded||(!book&&f.Seated)||pose>=1;
  float targetMove=moving?gait:0,targetFold=folded?1:0;
  int style=!book&&ReviewStyle>=0?ReviewStyle:StyleFor(pawn);
  if(!double.IsFinite(elapsed)||elapsed<0||elapsed>.5d){
   s.Move=targetMove;s.Fold=targetFold;s.Crawl=!book&&f.Crawling?1:0;s.Low=!book&&f.Lying&&!f.Crawling?1:0;s.Sleep=sleeping?1:0;
   s.Random=unchecked((uint)pawn.thingIDNumber*747796405u+2891336453u)|1u;
   s.Relax=s.TargetRelax=Random(s)*2-1;s.Spread=s.TargetSpread=Random(s);
   s.NextRub=now+3.5f+3*Random(s);s.RubStart=-1;elapsed=0;s.NativePhase=phase;s.HandPhase=Mathf.Repeat(phase,MathF.Tau);
  }
  float dt=(float)elapsed,blend=1-MathF.Exp(-dt*12);
  // A relaxed start and roughly one-second settle after stopping. Keep the
  // last swing phase while easing home instead of snapping to the rest pose.
  float moveBlend=1-MathF.Exp(-dt*(targetMove<s.Move?2.8f:5f));
  s.Move+=(targetMove-s.Move)*moveBlend;s.Fold+=(targetFold-s.Fold)*(1-MathF.Exp(-dt*3.5f));
  s.Crawl+=((!book&&f.Crawling?1:0)-s.Crawl)*blend;s.Low+=((!book&&f.Lying&&!f.Crawling?1:0)-s.Low)*blend;
  s.Sleep+=((sleeping?1:0)-s.Sleep)*(1-MathF.Exp(-dt*5));
  float run=moving&&pawn.CurJob?.locomotionUrgency is LocomotionUrgency.Jog or LocomotionUrgency.Sprint?1:0;
  s.Run+=(run-s.Run)*moveBlend;
  // Accumulate native phase differences to avoid a jump when the source wraps.
  // Spheres use a quieter rhythm than the full body's gait; crawl stays native.
  if(moving&&dt>0)s.HandPhase=Mathf.Repeat(s.HandPhase+MathF.IEEERemainder(phase-s.NativePhase,MathF.Tau)*(style==1?.70f:.85f),MathF.Tau);
  s.NativePhase=phase;
  // One short pair of rubbing strokes, then a long quiet gap. Opposing small
  // vertical slides retain depth ordering; the spheres never orbit each other.
  if(!resting){s.RubStart=-1;s.NextRub=now+3.5f+((pawn.thingIDNumber%7)*.4f);}
  else if(s.RubStart<0&&now>=s.NextRub){s.RubStart=now;s.RubDuration=1.35f+.3f*Random(s);}
  if(s.RubStart>=0&&now>=s.RubStart+s.RubDuration){s.RubStart=-1;s.NextRub=now+5+4*Random(s);s.TargetRelax=Random(s)*2-1;s.TargetSpread=Random(s);}
  float settle=1-MathF.Exp(-dt*2);s.Relax+=(s.TargetRelax-s.Relax)*settle;s.Spread+=(s.TargetSpread-s.Spread)*settle;
  float rubT=s.RubStart<0?0:(float)((now-s.RubStart)/s.RubDuration);
  float envelope=s.RubStart<0?0:MathF.Pow(MathF.Sin(rubT*MathF.PI),2);
  // A readable lift, a brief hold, then a slower release. The second sphere
  // answers after the first; no invisible wrist posing or mutual orbit.
  float gesture=s.RubStart<0?0:rubT<.16f?-.15f*Smooth(rubT/.16f):rubT<.42f?-.15f+1.15f*Smooth((rubT-.16f)/.26f):rubT<.60f?1:1-Smooth((rubT-.60f)/.40f);
  float reply=s.RubStart<0?0:Smooth((rubT-.25f)/.22f)*(1-Smooth((rubT-.70f)/.30f));
  float rub=pose==1?MathF.Sin(rubT*MathF.PI*4)*envelope:0;
  float breath=resting?(book?localIdle:ElasticMotion52.Idle(pawn).Amount)*.065f:0;
  if(resting&&!elasticEnabled)breath=.003f*(float)Math.Sin(now*1.5+(pawn.thingIDNumber%23));
  float swing=MathF.Sin(s.HandPhase);
  Stroke(s.HandPhase,style,out float forwardL,out float liftL);
  Stroke(s.HandPhase+MathF.PI+(style==2?.12f:0),style,out float forwardR,out float liftR);
  // Preserve the already restrained styles. Trim the deliberately lively
  // variant mainly in depth/lateral reach, keeping its distinct lifted arc.
  float amp=(style==0?.070f:style==1?.060f:.055f)+s.Run*.020f;
  float rise=.018f+s.Run*(style==1?.052f:.045f);
  // Move out to the cached clear side first, then let the stride travel
  // behind the resting depth. Stopping follows the same path in reverse.
  float widthBlend=Smooth(s.Move*6),strideBlend=Smooth(s.Move*6-1);
  // Rest on the local skirt edge. Breathing lifts gently and returns to this
  // baseline; anticipation must not dip into the wider skirt below it.
  float sideBreath=Math.Max(0,breath);
  var sideL=Vector3.Lerp(fit.SidesLeft,fit.MotionLeft,widthBlend)+Vector3.Scale(new Vector3(-(style==1?.008f:.012f)*liftL*s.Move,sideBreath+s.Move*(.012f+rise*liftL),0),fit.MotionScale);
  sideL.z=Mathf.Lerp(fit.SidesLeft.z,fit.MotionLeft.z+forwardL*amp*s.Move*fit.MotionScale.z,strideBlend);
  var sideR=Vector3.Lerp(fit.SidesRight,fit.MotionRight,widthBlend)+Vector3.Scale(new Vector3((style==1?.008f:.010f)*liftR*s.Move,sideBreath+s.Move*(.012f+rise*liftR),0),fit.MotionScale);
  sideR.z=Mathf.Lerp(fit.SidesRight.z,fit.MotionRight.z+forwardR*amp*s.Move*fit.MotionScale.z,strideBlend);
  // A short lift and reply, then stillness; no extra outward idle gap.
  if(pose==0&&resting){
   bool lead=(Pattern(pawn)&1)==0;
   sideL+=Vector3.Scale(new Vector3(0,.038f*Math.Max(0,lead?gesture:reply*.45f),.018f*envelope),fit.MotionScale);
   sideR+=Vector3.Scale(new Vector3(0,.038f*Math.Max(0,lead?reply*.45f:gesture),.018f*envelope),fit.MotionScale);
  }
  // Relaxed height/depth ordering differs by pawn and settles to a new small
  // offset after a rubbing event. No circular coordinate or orbit is used.
  float frontLift=.018f+s.Run*(style==1?.008f:.012f),frontSwing=.010f+s.Run*(style==1?.006f:style==0?.006f:.003f);
  float spread=.007f*s.Spread,relax=.010f*s.Relax;
  var frontL=fit.MotionFoldedLeft+Vector3.Scale(new Vector3(-spread-.010f*s.Move,breath*.5f+relax+.012f*rub+s.Move*(frontLift+frontSwing*swing)-s.Low*.035f,.015f*(1+s.Relax)),fit.MotionScale);
  var frontR=fit.MotionFoldedRight+Vector3.Scale(new Vector3(spread+.010f*s.Move,breath*.5f-relax-.009f*rub+s.Move*(frontLift-frontSwing*swing)-s.Low*.035f,-.015f*(1+s.Relax)),fit.MotionScale);
  if(pose==2){
   frontL=fit.NarrowLeft+Vector3.Scale(new Vector3(0,breath+s.Move*(frontLift+frontSwing*swing)-s.Low*.035f,.015f*s.Move*(1+swing)),fit.MotionScale);
   frontR=fit.NarrowRight+Vector3.Scale(new Vector3(0,breath+s.Move*(frontLift-frontSwing*swing)-s.Low*.035f,.015f*s.Move*(1-swing)),fit.MotionScale);
  }
  if(pose==3){
   frontL=fit.RaisedLeft+Vector3.Scale(new Vector3(-.006f*s.Spread,breath+.008f*s.Relax+.035f*gesture,.012f*envelope),fit.MotionScale);
   frontR=fit.RaisedRight+Vector3.Scale(new Vector3(.006f*s.Spread,breath-.008f*s.Relax+.024f*reply,.008f*envelope),fit.MotionScale);
  }
  if(pose==2&&resting){frontL+=Vector3.Scale(new Vector3(0,.035f*gesture,.012f*envelope),fit.MotionScale);frontR+=Vector3.Scale(new Vector3(0,.020f*reply,.008f*envelope),fit.MotionScale);}
  // Front hands must visibly travel too. Start from the narrow cleared pose:
  // a lifted alternating pair, a closer quick pair, or a restrained asymmetric pair.
  // The two sphere silhouettes keep a gap; rotations cannot communicate a fist.
  float pairL=style==2?(.7f*liftL+.3f*liftR):liftL,pairR=style==2?(.7f*liftR+.3f*liftL):liftR;
  float runLift=style==1?.022f+s.Run*.034f:.028f+s.Run*.050f;
  var runL=fit.RunLeft+Vector3.Scale(new Vector3(-(style==1?.006f:.010f)*liftL,.010f+runLift*pairL,(style==1?.008f:.012f)+(style==1?.014f:.020f)*liftL),fit.MotionScale);
  var runR=fit.RunRight+Vector3.Scale(new Vector3((style==1?.006f:.010f)*liftR,.006f+runLift*pairR,(style==1?.008f:.012f)+(style==1?.014f:.020f)*liftR),fit.MotionScale);
  if(s.Sleep>.001f){
   // The body matrix already puts the pawn on the bed or ground. Use cleared
   // outfit-relative anchors to settle the two spheres at the belly or chest.
   int restStyle=(int)((Pattern(pawn)>>12)%3);
   var sleepL=restStyle==1?fit.SleepHighLeft:fit.SleepLowLeft;
   var sleepR=restStyle==2?fit.SleepHighRight:fit.SleepLowRight;
   frontL=Transition(frontL,sleepL,s.Sleep,Math.Max(frontL.z,sleepL.z));
   frontR=Transition(frontR,sleepR,s.Sleep,Math.Max(frontR.z,sleepR.z));
  }
  float frontZ=Math.Max(Math.Max(frontL.z,frontR.z),Math.Max(runL.z,runR.z));
  frontL=Transition(frontL,runL,s.Move,frontZ);frontR=Transition(frontR,runR,s.Move,frontZ);
  left=TransitionFromSide(sideL,frontL,s.Fold,fit.TransitFront,fit.TransitLeftX);right=TransitionFromSide(sideR,frontR,s.Fold,fit.TransitFront,fit.TransitRightX);
  if(s.Crawl>.0001f){
   // Use the native crawl phase. Small alternating reaches never retract
   // behind the cleared head-front position; idle crawl holds both hands still.
   float reach=pawn.pather?.Moving==true?gait:0;
   float crawlSwing=MathF.Sin(phase);float l=(1+crawlSwing)*.5f*reach,r=(1-crawlSwing)*.5f*reach;
   var crawlL=fit.CrawlLeft+Vector3.Scale(new Vector3(0,.045f*l,.018f*l),fit.MotionScale);
   var crawlR=fit.CrawlRight+Vector3.Scale(new Vector3(0,.045f*r,.018f*r),fit.MotionScale);
   left=CrawlTransition(left,crawlL,s.Crawl,fit.TransitFront);
   right=CrawlTransition(right,crawlR,s.Crawl,fit.TransitFront);
  }
  s.LastTick=tick;
  if(book)return;
  LastState=f.Crawling?"crawl-forward":f.Dead?"dead-rest":f.Carried?"carried-rest":sleeping?"sleep-rest":f.Lying?"downed-rest":f.Seated?"seated":moving?(run>0?"run":"walk"):s.RubStart>=0?(pose==1?"idle-rub":"idle-fidget"):"idle-breathe";
  LastStyle=style;LastGesture=gesture;LastCrawlStroke=f.Crawling?MathF.Sin(phase)*gait:0;LastGait=gait;LastPhase=phase;LastHandPhase=s.HandPhase;LastMove=s.Move;LastRub=rub;
 }
 // A close side hand first clears the widest torso section before moving
 // forward. This safety detour is used only during a pose/action transition.
 public static Vector3 TransitionFromSide(Vector3 side,Vector3 front,float t,float z,float outerX){
  var outer=new Vector3(side.x<0?Math.Min(side.x,outerX):Math.Max(side.x,outerX),side.y,side.z);
  if(t<.2f)return Vector3.Lerp(side,outer,Smooth(t/.2f));
  return Transition(outer,front,(t-.2f)/.8f,z);
 }
 // Travel out to the cleared front plane before moving across the torso.
 // Side x is outside the entire swept height band; no diagonal torso shortcut.
 public static Vector3 Transition(Vector3 side,Vector3 front,float t,float z){
  t=Smooth(t);
  if(t<.3f)return Vector3.Lerp(side,new Vector3(side.x,side.y,z),t/.3f);
  if(t<.7f)return Vector3.Lerp(new Vector3(side.x,side.y,z),new Vector3(front.x,front.y,z),(t-.3f)/.4f);
  return Vector3.Lerp(new Vector3(front.x,front.y,z),front,(t-.7f)/.3f);
 }
 // Forward travel rises on a short arc, holds near the top and returns low.
 // Unequal forward/return durations avoid the old straight sinusoidal rails.
 static void Stroke(float phase,int style,out float forward,out float lift){
  float t=Mathf.Repeat(phase/MathF.Tau,1),advance=style==1?.32f:style==2?.43f:.38f,hold=advance+.10f;
  if(t<advance){float q=Smooth(t/advance);forward=-1+2*q;lift=q+.18f*MathF.Sin(MathF.PI*q);}
  else if(t<hold){forward=1;lift=1;}
  else {float q=Smooth((t-hold)/(1-hold));forward=1-2*q;lift=1-q-.22f*MathF.Sin(MathF.PI*q);}
 }
 static Vector3 CrawlTransition(Vector3 start,Vector3 end,float t,float z){
  t=Smooth(t);
  if(t<.25f)return Vector3.Lerp(start,new Vector3(start.x,start.y,z),t*4);
  if(t<.75f)return Vector3.Lerp(new Vector3(start.x,start.y,z),new Vector3(end.x,end.y,z),(t-.25f)*2);
  return Vector3.Lerp(new Vector3(end.x,end.y,z),end,(t-.75f)*4);
 }
}
