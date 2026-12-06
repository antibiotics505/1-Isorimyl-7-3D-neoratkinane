using UnityEngine;
namespace RatkinFacePlaybackTest;

// One-time closed surface cross-sections, not per-frame mesh uploads.
static class FaceLashCoverage47 {
 static readonly HashSet<Part> prepared=new();
 public static void Prepare(Part part){
  if(!prepared.Add(part))return;
  var p=part.basis;var tris=new List<int>();part.mesh.GetTriangles(tris,0);var uv=new Vector2[p.Length];
  float xmin=p.Min(v=>v.x),xmax=p.Max(v=>v.x);
  for(int i=0;i<p.Length;i++){
   float x=Math.Clamp(p[i].x,xmin+.0000001f,xmax-.0000001f),lo=float.PositiveInfinity,hi=float.NegativeInfinity;
   for(int t=0;t<tris.Count;t+=3)for(int e=0;e<3;e++){
    var a=p[tris[t+e]];var b=p[tris[t+(e+1)%3]];float dx=b.x-a.x;if(Math.Abs(dx)<1e-9)continue;
    float u=(x-a.x)/dx;if(u<0||u>1)continue;float y=a.y+(b.y-a.y)*u;lo=Math.Min(lo,y);hi=Math.Max(hi,y);
   }
   uv[i]=float.IsFinite(lo)?new(Math.Max((hi-lo)*.5f,.00001f),(hi+lo)*.5f):new(.00001f,p[i].y);
  }
  part.mesh.uv2=uv;
   var topology=part.Topology;
   for(int sub=1;sub<topology.Length;sub++)part.mesh.SetTriangles(topology[sub],sub,false);
 }
 public static bool Closed(Part p,FaceLive47.State s)=>s!=null&&p.mesh.name.StartsWith("Lash_Upper_",StringComparison.Ordinal)&&(NormalBlinkLadder47.Active(s)?NormalBlinkLadder47.Closed(s):(s.lidShape=="close"||(s.lidShape=="wink"&&p.mesh.name.EndsWith("_L",StringComparison.Ordinal))));
}

