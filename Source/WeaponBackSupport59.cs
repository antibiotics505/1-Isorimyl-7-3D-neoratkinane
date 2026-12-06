using UnityEngine;

namespace RatkinFacePlaybackTest;

// Orthographic samples of the actual body-facing surface. Empty pixels never
// contribute support. Keep the largest contiguous near-flat piece.
internal static class WeaponBackSupport59 {
 internal readonly record struct Triangle(Vector3 A,Vector3 B,Vector3 C);

 internal static float Area(IReadOnlyList<Triangle> surface){
  if(surface.Count==0)return 0;
  float left=float.PositiveInfinity,right=float.NegativeInfinity;
  float bottom=float.PositiveInfinity,top=float.NegativeInfinity;
  foreach(var t in surface){
   left=Math.Min(left,Math.Min(t.A.x,Math.Min(t.B.x,t.C.x)));
   right=Math.Max(right,Math.Max(t.A.x,Math.Max(t.B.x,t.C.x)));
   bottom=Math.Min(bottom,Math.Min(t.A.y,Math.Min(t.B.y,t.C.y)));
   top=Math.Max(top,Math.Max(t.A.y,Math.Max(t.B.y,t.C.y)));
  }
  var step=Math.Max(.012f,Math.Max(right-left,top-bottom)/64);
  int cols=Math.Max(1,(int)Math.Ceiling((right-left)/step));
  int rows=Math.Max(1,(int)Math.Ceiling((top-bottom)/step));
  var depth=new float[cols*rows];
  Array.Fill(depth,float.NegativeInfinity);
  foreach(var t in surface){
   var a=t.B-t.A;var b=t.C-t.A;
   float denominator=a.x*b.y-a.y*b.x;
   if(Math.Abs(denominator)<1e-8f)continue;
   int x0=Index(Math.Min(t.A.x,Math.Min(t.B.x,t.C.x)),left,cols);
   int x1=Index(Math.Max(t.A.x,Math.Max(t.B.x,t.C.x)),left,cols);
   int y0=Index(Math.Min(t.A.y,Math.Min(t.B.y,t.C.y)),bottom,rows);
   int y1=Index(Math.Max(t.A.y,Math.Max(t.B.y,t.C.y)),bottom,rows);
   for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
    float px=left+(x+.5f)*step-t.A.x,py=bottom+(y+.5f)*step-t.A.y;
    float v=(px*b.y-py*b.x)/denominator,w=(a.x*py-a.y*px)/denominator;
    if(v<0||w<0||v+w>1)continue;
    int at=y*cols+x;
    depth[at]=Math.Max(depth[at],t.A.z+v*a.z+w*b.z);
   }
  }

  var seen=new bool[depth.Length];
  var open=new Queue<int>();
  float maximum=0;
  for(int seed=0;seed<depth.Length;seed++){
   if(seen[seed]||!float.IsFinite(depth[seed]))continue;
   seen[seed]=true;open.Enqueue(seed);
   int count=0;
   float low=depth[seed],high=low;
   while(open.TryDequeue(out int at)){
    count++;low=Math.Min(low,depth[at]);high=Math.Max(high,depth[at]);
    int x=at%cols,y=at/cols;
    if(x>0)Visit(at-1,at);
    if(x+1<cols)Visit(at+1,at);
    if(y>0)Visit(at-cols,at);
    if(y+1<rows)Visit(at+cols,at);
   }
   maximum=Math.Max(maximum,count*step*step/(1+(high-low)/.045f));
  }
  return maximum;

  int Index(float value,float origin,int count)=>Math.Clamp((int)((value-origin)/step),0,count-1);
  void Visit(int next,int from){
   if(seen[next]||!float.IsFinite(depth[next])||Math.Abs(depth[next]-depth[from])>.018f)return;
   seen[next]=true;open.Enqueue(next);
  }
 }
}
