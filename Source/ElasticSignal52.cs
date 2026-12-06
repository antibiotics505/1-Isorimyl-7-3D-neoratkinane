namespace RatkinFacePlaybackTest;

// Pure kinematics: no animation names, clip events, camera, mesh or Unity clock.
// Inputs are metres/cells and seconds in a continuous game-time domain.
public sealed class ElasticSignal52 {
 // User-approved motion retained; presentation reduces squash10%,stretch25%.
 // Apply equally to the main and delayed sample, outside the physical solver.
 public static float Presentation(float q)=>q*(q>0?.75f:.90f);
 public float Amount{get;private set;} public float Velocity{get;private set;}
 public float Secondary{get;private set;} public float Speed{get;private set;}
 public int Impacts{get;private set;} public int Resets{get;private set;}
 public bool IdleQuiet=>Speed<.04f&&MathF.Abs(vh)<.02f&&tiltVX*tiltVX+tiltVZ*tiltVZ<.0009f;
 double time;
 float x,z,height,vx,vz,vh,secondaryV,cooldown,energyMean,tiltX,tiltZ,tiltVX,tiltVZ; bool initialized,ground;
 public void Reset(){Amount=Velocity=Secondary=secondaryV=Speed=vx=vz=vh=energyMean=tiltVX=tiltVZ=cooldown=0;initialized=false;Resets++;}
 // Analytic underdamped spring update; independent of render frame rate.
 public static void Spring(ref float q,ref float v,float target,float omega,float damping,float dt){
  float a=damping*omega,b=omega*MathF.Sqrt(1-damping*damping),d=q-target;
  float c=MathF.Cos(b*dt),s=MathF.Sin(b*dt),e=MathF.Exp(-a*dt),k=(v+a*d)/b;
  q=target+e*(d*c+k*s);v=e*(v*c-(a*k+b*d)*s);
 }
 public void Sample(float now,float px,float pz,float lift,bool grounded,bool eligible=true,float leanX=0,float leanZ=0){
  SamplePrecise(now,px,pz,lift,grounded,eligible,leanX,leanZ);
 }
 internal void SamplePrecise(double now,float px,float pz,float lift,bool grounded,bool eligible=true,float leanX=0,float leanZ=0){
  if(!double.IsFinite(now)||!float.IsFinite(px+pz+lift+leanX+leanZ)){Reset();return;}
  float dt=(float)(now-time),dx=px-x,dz=pz-z,dh=lift-height;
  if(!eligible||!initialized||dt<0||dt>.25f||dx*dx+dz*dz>1f||MathF.Abs(dh)>.6f){
   Reset();initialized=true;time=now;x=px;z=pz;height=lift;ground=grounded;tiltX=leanX;tiltZ=leanZ;return;
  }
  if(dt<.00001f)return;
  float nx=dx/dt,nz=dz/dt,nh=dh/dt,ntx=(leanX-tiltX)/dt,ntz=(leanZ-tiltZ)/dt;
  // Filter derivative noise from cell/path interpolation; continuous acceleration
  // can drive a response in any future clip submitting the same motion sample.
  float alpha=1-MathF.Exp(-dt*18),ax=(nx-vx)*18,az=(nz-vz)*18;
  float tax=(ntx-tiltVX)*18,taz=(ntz-tiltVZ)*18;
  tiltVX+=(ntx-tiltVX)*alpha;tiltVZ+=(ntz-tiltVZ)*alpha;
  vx+=(nx-vx)*alpha;vz+=(nz-vz)*alpha;float oldVh=vh;vh+=(nh-vh)*alpha;
  Speed=MathF.Sqrt(vx*vx+vz*vz);cooldown=MathF.Max(0,cooldown-dt);
  float energy=MathF.Sqrt(ax*ax+az*az)+MathF.Sqrt(tax*tax+taz*taz);
  // A transient load compresses; releasing it stretches. Removing the sustained
  // component prevents frequent turns from holding the actor permanently short.
  energyMean+=(energy-energyMean)*(1-MathF.Exp(-dt*9));
  float load=MathF.Max(0,energy-.7f)-MathF.Max(0,energyMean-.7f);
  // Actual rise/fall of the rendered body supplies gait rhythm. No invented
  // walk clock and no clip-name/event table; static poses are exactly neutral.
  float target=Math.Clamp(vh*.75f,-.15f,.11f)-Math.Clamp(load*.006f,-.10f,.14f);
  target=Math.Clamp(target,-.20f,.12f);
  float q=Amount,v=Velocity;
  if(grounded&&!ground&&oldVh<-.06f&&cooldown==0){v-=Math.Clamp(-oldVh*4f,1.3f,6);Impacts++;cooldown=.14f;}
  Spring(ref q,ref v,target,34,.40f,dt);
  if(q<-.24f){q=-.24f;v=MathF.Max(v,0);}if(q>.13f){q=.13f;v=MathF.Min(v,0);}
  if(MathF.Abs(target)<.00001f&&MathF.Abs(q)<.00005f&&MathF.Abs(v)<.0005f)q=v=0;
  Amount=q;Velocity=v;float follow=Secondary;Spring(ref follow,ref secondaryV,q,19,.55f,dt);Secondary=follow;
  time=now;x=px;z=pz;height=lift;ground=grounded;tiltX=leanX;tiltZ=leanZ;
 }
 public static float Clip(float t)=>SharedIdleMotion.Clip(t);
}
