namespace RatkinFacePlaybackTest;
// Exact underdamped harmonic transition, derived from Ryan Juckett's 2012
// "Damped Springs" equations; no copied source. Coefficients cached per LOD/size.
internal readonly struct BreastSpring54 {
 readonly float xx,xv,vx,vv;
 public BreastSpring54(float dt,float frequency,float damping){
  float w=2*MathF.PI*frequency,a=w*damping,b=w*MathF.Sqrt(1-damping*damping);
  float e=MathF.Exp(-a*dt),s=MathF.Sin(b*dt)/b,c=MathF.Cos(b*dt);
  xx=e*(c+a*s);xv=e*s;vx=-e*w*w*s;vv=e*(c-a*s);
 }
 public void Step(ref float x,ref float v,float target){float q=x-target,p=v;x=target+xx*q+xv*p;v=vx*q+vv*p;}
}
