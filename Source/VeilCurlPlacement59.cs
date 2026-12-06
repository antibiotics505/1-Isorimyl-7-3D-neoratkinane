using N = System.Numerics.Vector3;
namespace RatkinFacePlaybackTest;

static class VeilCurlPlacement59 {
 // The two rows of Twin2 curls and their knots move forward as a unit.
 // The worn copy blends into the unchanged cap, fringe, and rear hair.
 public static void Apply(N[] points) {
  static float Smooth(float value) {
   float t=Math.Clamp(value,0,1);
   return t*t*(3-2*t);
  }
  for(int i=0;i<points.Length;i++) {
   var p=points[i];
   float weight=Smooth((MathF.Abs(p.X)-.077f)/.032f)*Smooth((.176f-p.Z)/.027f)
       *Smooth((p.Z+.048f)/.04f)*Smooth((1.022f-p.Y)/.07f);
   points[i]+=new N(-MathF.Sign(p.X)*.015f,-.018f,.070f)*weight;
  }
 }
}
