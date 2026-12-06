using System.Numerics;

namespace RatkinFacePlaybackTest;

// Fit a rigid shell to the assembled skull before resolving hair contact.
// Solve one similarity transform in the existing head space. The aperture
// stays in the submitted shell: it cannot be supplied by a scalp cap or hair.
static class RigidHeadwearPlacement59 {
 internal readonly record struct Fit(float Scale,Vector3 Offset);
 readonly record struct Sample(Vector3 Ray,float Skull,float Shell);
 readonly record struct Error(float Maximum,float Sum,int CoverageChanges);

 internal static Fit Resolve(Vector3[] shell,int[] shellFaces,Vector3[] head,int[] headFaces){
  var unchanged=new Fit(1,Vector3.Zero);
  if(shellFaces.Length==0||headFaces.Length==0)return unchanged;
  var lo=head.Aggregate(Vector3.Min);
  var hi=head.Aggregate(Vector3.Max);
  var pivot=(lo+hi)*.5f;
  float height=hi.Y-lo.Y;
  if(!float.IsFinite(height)||height<=0)return unchanged;
  var skull=new Surface(head,headFaces,pivot);
  var armor=new Surface(shell,shellFaces,pivot);
  var samples=new List<Sample>();
  var pressure=Vector3.Zero;
  float peak=0;
  for(int pitch=-24;pitch<=78;pitch+=6)for(int bearing=0;bearing<360;bearing+=6){
   float p=pitch*MathF.PI/180, a=bearing*MathF.PI/180;
   var ray=new Vector3(MathF.Sin(a)*MathF.Cos(p),MathF.Sin(p),MathF.Cos(a)*MathF.Cos(p));
   float skin=skull.Last(Vector3.Zero,ray),metal=armor.Last(Vector3.Zero,ray);
   if(skin<=0)continue;
   samples.Add(new(ray,skin,metal));
   if(metal<=0||pitch<6||skin<=metal)continue;
   float deficit=skin-metal;
   peak=Math.Max(peak,deficit);
   pressure+=new Vector3(ray.X,0,ray.Z)*deficit;
  }
  // Small contact along a loose neck edge or isolated samples is normal.
  if(peak<height*.018f)return unchanged;
  float room=height*.0015f;
  float maxTravel=height*.04f;
  var forward=pressure.LengthSquared()>1e-10f?Vector3.Normalize(pressure):Vector3.Zero;
  var best=unchanged;
  var baseline=Measure(1,Vector3.Zero);
  var error=baseline;
  float cost=0;
  foreach(float fraction in new[]{0f,.5f,1f}){
   var move=forward*(maxTravel*fraction);
   for(int step=0;step<=12;step++){
    float scale=1+step*.0075f;
    var after=Measure(scale,move);
    if(after.CoverageChanges>samples.Count/36||after.Maximum>=baseline.Maximum)continue;
    // Choose the smallest placement that resolves the sampled solid contact.
    // Until feasible, prefer the option with the smallest remaining overlap.
    float change=(scale-1)*height+move.Length()+after.CoverageChanges*room;
    bool clean=after.Maximum<=room,wasClean=error.Maximum<=room;
    if(wasClean&&(!clean||change>=cost)||!wasClean&&!clean&&after.Sum>=error.Sum)continue;
    best=new Fit(scale,pivot*(1-scale)+move);
    error=after;cost=change;
   }
  }
  return best;

  Error Measure(float scale,Vector3 move){
   float max=0,sum=0;int changed=0;
   foreach(var sample in samples){
    float edge=armor.Last(-move/scale,sample.Ray);
    if((edge>0)!=(sample.Shell>0))changed++;
    if(edge<=0||sample.Ray.Y<.09f&&sample.Shell<=0)continue;
    float overlap=Math.Max(0,sample.Skull-edge*scale);
    max=Math.Max(max,overlap);
    sum+=overlap*overlap;
   }
   return new(max,sum,changed);
  }
 }

 sealed class Surface {
  readonly record struct Face(Vector3 A,Vector3 B,Vector3 C,Vector3 Low,Vector3 High);
  readonly record struct Node(Vector3 Low,Vector3 High,int First,int Count,int Left,int Right);
  readonly Face[] faces;
  readonly List<Node> nodes=new();

  internal Surface(Vector3[] vertices,int[] indices,Vector3 pivot){
   faces=new Face[indices.Length/3];
   for(int i=0;i<faces.Length;i++){
    var a=vertices[indices[3*i]]-pivot;var b=vertices[indices[3*i+1]]-pivot;var c=vertices[indices[3*i+2]]-pivot;
    faces[i]=new(a,b-a,c-a,Vector3.Min(a,Vector3.Min(b,c)),Vector3.Max(a,Vector3.Max(b,c)));
   }
   Build(0,faces.Length);
  }

  int Build(int first,int count){
   var lo=new Vector3(float.PositiveInfinity);var hi=new Vector3(float.NegativeInfinity);
   for(int i=first;i<first+count;i++){lo=Vector3.Min(lo,faces[i].Low);hi=Vector3.Max(hi,faces[i].High);}
   int id=nodes.Count;nodes.Add(default);
   if(count<=12){nodes[id]=new(lo,hi,first,count,-1,-1);return id;}
   var span=hi-lo;
   int axis=span.X>=span.Y&&span.X>=span.Z?0:span.Y>=span.Z?1:2;
   Array.Sort(faces,first,count,Comparer<Face>.Create((a,b)=>(a.Low[axis]+a.High[axis]).CompareTo(b.Low[axis]+b.High[axis])));
   int split=count/2,left=Build(first,split),right=Build(first+split,count-split);
   nodes[id]=new(lo,hi,first,0,left,right);
   return id;
  }

  internal float Last(Vector3 start,Vector3 ray){
   float far=-1;
   Search(0);
   return far;
   void Search(int id){
    var node=nodes[id];
    float near=Math.Max(0,far),last=float.PositiveInfinity;
    for(int axis=0;axis<3;axis++){
     if(Math.Abs(ray[axis])<1e-7f){
      if(start[axis]<node.Low[axis]||start[axis]>node.High[axis])return;
      continue;
     }
     float a=(node.Low[axis]-start[axis])/ray[axis],b=(node.High[axis]-start[axis])/ray[axis];
     near=Math.Max(near,Math.Min(a,b));last=Math.Min(last,Math.Max(a,b));
     if(near>last)return;
    }
    if(node.Count==0){Search(node.Left);Search(node.Right);return;}
    for(int i=node.First;i<node.First+node.Count;i++){
     var face=faces[i];
     var p=Vector3.Cross(ray,face.C);
     float det=Vector3.Dot(face.B,p);
     if(Math.Abs(det)<1e-9f)continue;
     var t=start-face.A;float u=Vector3.Dot(t,p)/det;
     if(u<0||u>1)continue;
     var q=Vector3.Cross(t,face.B);
     float v=Vector3.Dot(ray,q)/det;
     if(v<0||u+v>1)continue;
     float depth=Vector3.Dot(face.C,q)/det;
     far=Math.Max(far,depth);
    }
   }
  }
 }
}
