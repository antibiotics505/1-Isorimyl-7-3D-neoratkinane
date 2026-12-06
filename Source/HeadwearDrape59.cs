using System.Numerics;
namespace RatkinFacePlaybackTest;

// Exact projected triangle intersections. Bins only select candidates; unlike
// a sampled depth grid, they do not fill gaps or move a front cloth face behind
// a neighboring hair clump. Coordinates are runtime head-local coordinates.
sealed class HeadwearDepth59 {
 const int N=64;readonly Vector3[] points;readonly int[] triangles;
 readonly List<int>[] bins=new List<int>[N*N];readonly Vector2 low,span;
 public HeadwearDepth59(Vector3[] positions,int[] indices){
  points=positions;triangles=indices;
  low=new(positions.Min(p=>p.X)-.001f,positions.Min(p=>p.Y)-.001f);
  span=new(positions.Max(p=>p.X)-low.X+.001f,positions.Max(p=>p.Y)-low.Y+.001f);
  for(int i=0;i<indices.Length;i+=3){
   var a=positions[indices[i]];var b=positions[indices[i+1]];var c=positions[indices[i+2]];
   int x0=Cell(Math.Min(a.X,Math.Min(b.X,c.X)),0),x1=Cell(Math.Max(a.X,Math.Max(b.X,c.X)),0);
   int y0=Cell(Math.Min(a.Y,Math.Min(b.Y,c.Y)),1),y1=Cell(Math.Max(a.Y,Math.Max(b.Y,c.Y)),1);
   for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)(bins[y*N+x]??=new()).Add(i);
  }
 }
 int Cell(float value,int axis)=>Math.Clamp((int)((value-low[axis])/span[axis]*N),0,N-1);
 public bool Depth(Vector3 p,out float back,out float front){
  back=float.PositiveInfinity;front=float.NegativeInfinity;
  if(p.X<low.X||p.X>low.X+span.X||p.Y<low.Y||p.Y>low.Y+span.Y)return false;
  var list=bins[Cell(p.Y,1)*N+Cell(p.X,0)];if(list==null)return false;
  foreach(int i in list){
   var a=points[triangles[i]];var b=points[triangles[i+1]];var c=points[triangles[i+2]];
   float determinant=(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);if(Math.Abs(determinant)<1e-12f)continue;
   float u=((p.X-a.X)*(c.Y-a.Y)-(p.Y-a.Y)*(c.X-a.X))/determinant;
   float v=((b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X))/determinant;
   if(u< -1e-6f||v< -1e-6f||u+v>1.000001f)continue;
   float z=a.Z+(b.Z-a.Z)*u+(c.Z-a.Z)*v;back=Math.Min(back,z);front=Math.Max(front,z);
  }
  return back<=front;
 }
}

static class HeadwearDrape59 {
 public static Vector3[] FitHiddenRearHair(Vector3[] hair,HeadwearDepth59 cloth,float capHeight){
  var result=(Vector3[])hair.Clone();
  for(int i=0;i<result.Length;i++){
   var p=hair[i];if(p.Y>=capHeight||!cloth.Depth(p,out float back,out _))continue;
   // Repair only the small protrusion immediately beside the covered rear
   // surface. Exposed curls farther out and points beside an open edge stay.
   if(p.Z<back-.05f||p.Z>=back+.014f)continue;
   if(!cloth.Depth(p+new Vector3(.002f,0,0),out _,out _)||!cloth.Depth(p-new Vector3(.002f,0,0),out _,out _)||!cloth.Depth(p+new Vector3(0,.002f,0),out _,out _)||!cloth.Depth(p-new Vector3(0,.002f,0),out _,out _))continue;
   result[i].Z=back+.014f;
  }
  return result;
 }

 public static Vector3[] Fit(Vector3[] rest,int[] sourceEdges,HeadwearDepth59 support,float capHeight){
  int n=rest.Length;var neighbors=new List<(int,float)>[n];var totals=new float[n];
  for(int i=0;i<sourceEdges.Length;i+=2){
   int a=sourceEdges[i],b=sourceEdges[i+1];
   float weight=.46f/Math.Max(.0046f,Vector3.Distance(rest[a],rest[b]));
   (neighbors[a]??=new()).Add((b,weight));(neighbors[b]??=new()).Add((a,weight));totals[a]+=weight;totals[b]+=weight;
  }
  var required=new float[n];var delta=new float[n];var next=new float[n];var back=new float[n];var front=new float[n];var valid=new bool[n];
  for(int i=0;i<n;i++)if(rest[i].Y<capHeight){
   valid[i]=support.Depth(rest[i],out back[i],out front[i]);
   if(valid[i]&&rest[i].Z<front[i]-.004f*.46f&&rest[i].Z>back[i]-.012f*.46f)required[i]=rest[i].Z-back[i]+.02f*.46f;
  }
  for(int outer=0;outer<8;outer++){
   for(int iteration=0;iteration<120;iteration++){
    for(int i=0;i<n;i++){
     if(rest[i].Y>=capHeight){next[i]=0;continue;}
     float sum=0;if(neighbors[i]!=null)foreach(var (j,w) in neighbors[i])sum+=delta[j]*w;
     next[i]=Math.Max(required[i],sum/(totals[i]+2));
    }
    (delta,next)=(next,delta);
   }
   bool changed=false;
   for(int i=0;i<n;i++)if(valid[i]){float z=rest[i].Z-delta[i];if(z<front[i]-.004f*.46f&&z>back[i]-.012f*.46f){required[i]=Math.Max(required[i],rest[i].Z-back[i]+.02f*.46f);changed=true;}}

   if(!changed)break;
  }
  var result=(Vector3[])rest.Clone();for(int i=0;i<n;i++)result[i].Z-=delta[i];return result;
 }
}
