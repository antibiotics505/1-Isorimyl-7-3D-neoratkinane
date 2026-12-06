using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Fit the terminal eye opening to the authored lower edge of the upper lash.
// Normal-only until alternate lid profiles have individually passed geometry QA.
// Caches the two static 4-knot curves per authored side; all rendered phases use
// interpolation of those fixed endpoints, independent from Jelly and its spring.
static class TerminalEyeAperture47 {
 const float Start=.91f;
 static readonly float[] stations={.035f,.056f,.082f,.108f},inner={.0345f,.039f,.047f,.055f},outer={.096f,.102f,.107f,.111f};
 internal static bool ReviewOff=GenCommandLine.CommandLineArgPassed("ratkinapertureoff47"); internal static void ReviewFixtureEnabled(bool enabled){if(JellyEyes47.ExternalLidSurface)ReviewOff=!enabled;}
 internal record struct Fit(float Phase,Vector4 Lower,Vector4 Upper,bool NativeTip=false);
 sealed class Recipe {
  internal Vector4 Open,Closed,InnerOpen,InnerClosed,OuterOpen,OuterClosed;
  internal int probe;internal Vector3 first,delta;
 }
 static readonly Dictionary<(Part,Part),Recipe> recipes=new();
 static Recipe RecipeFor(Part a,Part b,Part sa,Part sb,bool left){
  if(recipes.TryGetValue((a,b),out var r))return r;
  r=new Recipe(); recipes[(a,b)]=null;
  if(!a.SameImmutableTopology(b)||a.anchor!=b.anchor||a.Topology.Length==0||sa==null||sb==null||sa.anchor!=a.anchor||sb.anchor!=a.anchor||sa.basis.Length!=104||!sa.SameImmutableTopology(sb))return null;
  var ids=a.Topology[0];
  for(int k=0;k<stations.Length;k++){
   float x=(left?-1:1)*stations[k],o=Lower(a.basis,ids,x),c=Lower(b.basis,ids,x);
   if(!float.IsFinite(o)||!float.IsFinite(c)||o-c<.003f)return null;
   r.Open[k]=o;r.Closed[k]=c;
   r.InnerOpen[k]=Rim(sa.basis,inner[k],12,19);r.InnerClosed[k]=Rim(sb.basis,inner[k],12,19);
   r.OuterOpen[k]=Rim(sa.basis,outer[k],6,12);r.OuterClosed[k]=Rim(sb.basis,outer[k],6,12);
   if(!float.IsFinite(r.InnerOpen[k]+r.InnerClosed[k]+r.OuterOpen[k]+r.OuterClosed[k]))return null;
  }
  float largest=0;
  for(int i=0;i<a.basis.Length;i++){
   Vector3 d=b.basis[i]-a.basis[i];
   if(d.sqrMagnitude<=largest)continue;
   largest=d.sqrMagnitude;r.probe=i;r.first=a.basis[i];r.delta=d;
  }
  if(largest<.00001f)return null;
  recipes[(a,b)]=r; return r;
 }
 // The compatible 104-vertex mesh has a mirrored outer front loop. Restrict
 // to its actual lower outer/inner arc, not the deeper rim of the sclera shell.
 static float Rim(Vector3[] p,float x,int begin,int end){
  for(int i=begin;i<end;i++){
   float a=MathF.Abs(p[i].x),b=MathF.Abs(p[i+1].x);
   if(x<MathF.Min(a,b)||x>MathF.Max(a,b)||MathF.Abs(a-b)<.00001f||p[i].z<.13f||p[i+1].z<.13f)continue;
   return Mathf.Lerp(p[i].y,p[i+1].y,(x-a)/(b-a));
  }
  return float.NaN;
 }
 static float Lower(Vector3[] mesh,int[] ids,float x){
  float best=float.PositiveInfinity;
  for(int k=0;k<ids.Length;k+=3)for(int j=0;j<3;j++){
   var a=mesh[ids[k+j]];var b=mesh[ids[k+(j+1)%3]];
   float dx=b.x-a.x;if(MathF.Abs(dx)<1e-8f)continue;float t=(x-a.x)/dx;
   if(t>=0&&t<=1)best=MathF.Min(best,a.y+(b.y-a.y)*t);
  }return best;
 }
 internal static Fit Resolve(Part rest,Part closed,Part actual,Part scleraRest,Part scleraClosed,bool left,float native){
  if(ReviewOff||rest==null||closed==null||actual==null||actual==rest)return default;
  var r=RecipeFor(rest,closed,scleraRest,scleraClosed,left);if(r==null)return default;
  float t=native;
  if(t<0f){
   if(actual.points==null||actual.points.Length!=rest.basis.Length)return default;
   t=Mathf.Clamp01(Vector3.Dot(actual.points[r.probe]-r.first,r.delta)/r.delta.sqrMagnitude);
  }
  if(t<Start||native>=0f){
   if(t<=.28f)return default;
   float cornerPad=Mathf.Lerp(.0015f,.00035f,Mathf.SmoothStep(0,1,(t-.28f)/(.58f-.28f)));
   var v=new Vector4(cornerPad,cornerPad,cornerPad,cornerPad);
   return new Fit(t,Vector4.Lerp(r.InnerOpen,r.InnerClosed,t)-v,Vector4.Lerp(r.OuterOpen,r.OuterClosed,t)-v,true);
  }
  if(t>=.99998f)return default;
  // First phase is unconstrained; as the authored slit narrows this padding
  // decreases, retaining original shape when a real eye opening is present.
  float roll=Mathf.SmoothStep(0,1,(t-Start)/(.968f-Start));
  float pad=Mathf.Lerp(.014f,.00055f,roll);
  var vpad=new Vector4(pad,pad,pad,pad);
  var low=r.Closed-vpad;
  // Keep the measured side rim in the transition into the terminal mode;
  // retain the old central slack until the upper/lower lid aperture closes.
  var near=Vector4.Lerp(r.InnerOpen,r.InnerClosed,t);
  var far=Vector4.Lerp(r.OuterOpen,r.OuterClosed,t);
  low.x=MathF.Max(low.x,Mathf.Lerp(near.x,near.y,(stations[0]-inner[0])/(inner[1]-inner[0]))-.00035f);
  low.w=MathF.Max(low.w,Mathf.Lerp(far.z,far.w,(stations[3]-outer[2])/(outer[3]-outer[2]))-.00035f);
  return new Fit(t,low,Vector4.Lerp(r.Open,r.Closed,t)+vpad);
 }
 internal static void Apply(MaterialPropertyBlock block,Fit fit,Matrix4x4 local,bool sclera=false){
  var upper=fit.Upper;if(fit.NativeTip)upper.w=-upper.w; block.SetVector("_EyeApertureLow47",fit.Lower);block.SetVector("_EyeApertureHigh47",upper);
  if(sclera)block.SetVector("_ArtPixels",new(0,0,fit.Phase,1));
  // negative x distinguishes this per-eye affine from actual lash AA.
  block.SetVector("_LashCoverage",fit.Phase<=0f?Vector4.zero:new(-local.m00,local.m11,local.m03,local.m13));
 }
}






