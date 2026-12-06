using IsoRim;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Project-authored 3D adaptation of DG's idle/flick channels. Locomotion uses
// real travelled distance and character yaw. No new random animation clock.
// Analytic damped follow-through, independently implemented from
// the standard solution documented at ryanjuckett.com/damped-springs/.
sealed class TailMotionDriver {
 public readonly float[] Bend=new float[11],Curl=new float[11];
 readonly float[] bendVelocity=new float[11],curlVelocity=new float[11];
 double lastTime;
 float lastYaw,phase,turnGoal,moveVelocity,acceleration;Vector3 lastPosition;bool active;
 int lastMapId,lastDomain;
 public float MovingBlend{get;private set;}public float Speed{get;private set;}
 public bool Active=>active;
 public string State{get;private set;}="natural-rest";
 static void Follow(ref float value,ref float velocity,float target,float omega,float dt){
  float displacement=value-target,term=(velocity+omega*displacement)*dt,decay=MathF.Exp(-omega*dt);
  value=target+(displacement+term)*decay;velocity=(velocity-omega*term)*decay;
 }
 static void Spring(ref float value,ref float velocity,float target,float omega,float dt){
  const float damping=.72f;float decay=MathF.Exp(-damping*omega*dt),wd=omega*MathF.Sqrt(1-damping*damping),c=MathF.Cos(wd*dt),s=MathF.Sin(wd*dt),x=value-target,v=velocity;
  value=target+decay*(x*c+(v+damping*omega*x)*s/wd);velocity=decay*(v*c-(damping*omega*v+omega*omega*x)*s/wd);
 }
 void ResetMotion(){
  Array.Clear(Bend);
  Array.Clear(Curl);
  Array.Clear(bendVelocity);
  Array.Clear(curlVelocity);
  MovingBlend=Speed=phase=turnGoal=moveVelocity=moveBlend=acceleration=0;
  State="natural-rest";
 }
 public bool Update(FigureFrame f,BodyPartMotion.Sample side,BodyPartMotion.Sample front,out bool discontinuity){
  discontinuity=false;
  double now=BodyPartMotion.PreciseClock;Vector3 position=f.Pawn.DrawPos;position.y=0;
  if(!BodyPartMotion.TailAllowed(f.Pawn)){
   if(!active)return false;
   ResetMotion();
   active=false;
   return true;
  }
  int mapId=f.Pawn.MapHeld?.uniqueID??-1;
  discontinuity=active&&(lastMapId!=mapId||lastDomain!=BodyPartMotion.ClockDomain||now<lastTime||now-lastTime>60);
  if(!active||discontinuity){
   if(discontinuity)ResetMotion();
   lastTime=now;lastPosition=position;lastYaw=f.Yaw;lastMapId=mapId;lastDomain=BodyPartMotion.ClockDomain;active=true;
   return discontinuity;
  }
  float dt=(float)((now-lastTime)/60);if(dt<=0)return false;dt=Math.Min(dt,.1f);lastTime=now;
  float travelled=(position-lastPosition).magnitude;lastPosition=position;
  if(travelled>1){travelled=0;lastYaw=f.Yaw;turnGoal=acceleration=Speed=0;} // teleport is not gait
  bool walking=f.Pawn.pather?.Moving==true&&!f.Lying;
  float targetSpeed=walking?Math.Min(travelled/dt,8):0;float oldSpeed=Speed;Speed+=(targetSpeed-Speed)*(1-MathF.Exp(-dt*10));acceleration+=(Math.Clamp((Speed-oldSpeed)/dt,-18,18)-acceleration)*(1-MathF.Exp(-dt*7));
  Follow(ref moveBlend,ref moveVelocity,walking?Math.Clamp(Speed/3f,0,1):0,9,dt);MovingBlend=moveBlend;
  phase=(phase+travelled*(2*MathF.PI/2.8f))%(2*MathF.PI);
  turnGoal=Math.Clamp(turnGoal-Mathf.DeltaAngle(lastYaw,f.Yaw)*.75f,-48,48)*MathF.Exp(-dt*2.8f);lastYaw=f.Yaw;
  float source=side.Angle*2.2f-Mathf.Atan2(side.Offset.z,.48f)*Mathf.Rad2Deg;
  float curl=(front.Scale.y-1)*25;bool lying=f.Lying&&!f.Crawling;
  State=lying?"lying-idle":walking?(Math.Abs(turnGoal)>2?"turn-follow":"walking"):MovingBlend>.03?"stop-settle":Math.Abs(side.Angle)>3?"idle-flick":"idle-breathe";
  for(int b=1;b<11;b++){
   float t=(b-1)/9f,weight=.045f+.17f*t;
   float gait=MathF.Sin(phase-t*2.1f)*30*MovingBlend;
   float bendTarget=(source*(1-.60f*MovingBlend)+gait+turnGoal*t)*weight;
   float curlTarget=(curl+MovingBlend*(11+MathF.Sin(phase*2-t*1.5f)*4.5f)-acceleration*.7f*t)*weight;
   if(lying){bendTarget=side.Angle*.07f;curlTarget=0;}
   Spring(ref Bend[b],ref bendVelocity[b],Math.Clamp(bendTarget,-9,9),16-7*t,dt);
   Spring(ref Curl[b],ref curlVelocity[b],Math.Clamp(curlTarget,-4.5f,4.5f),15-6*t,dt);
  }
  return true;
 }
 float moveBlend;
}
