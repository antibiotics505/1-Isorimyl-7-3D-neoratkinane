using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Security.Cryptography;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// The visible face of a pleat may lie behind another sheet on the same polar ray.
// Fit the soft underlayer into that local recess without moving the sewn cape.
static partial class CapeCollarCoverage59 {

 sealed class Recess {
  const float Cell=.026f,Margin=.006f,Clearance=.0035f;
  readonly record struct Face(Vector3 A,Vector3 U,Vector3 V,Vector3 N,float UU,float UV,float VV,float Inv);
    readonly Dictionary<(int,int,int),List<int>> cells=new();
  Dictionary<(int,int,int),List<int>> normalCells;
  const float NormalReach=.014f;
  readonly List<Face> surfaces=new();
  readonly Vector3[] meshPoints;
  readonly List<(int A,int B,int C)> corners=new();
  const int Sectors=96;const float Band=.022f;
  readonly Dictionary<(int,int),List<int>> rays=new();
  static float Angle(Vector3 p)=>MathF.Atan2(p.x,p.z)*Sectors/(2*MathF.PI);
  static int Wrap(int a)=>(a%Sectors+Sectors)%Sectors;
  static float NearAngle(float a,float reference)=>a-Sectors*MathF.Floor((a-reference+Sectors*.5f)/Sectors);
  void IndexRay(int face,Vector3 a,Vector3 b,Vector3 c){
   float aa=Angle(a),ab=NearAngle(Angle(b),aa),ac=NearAngle(Angle(c),aa);
   int lo=(int)MathF.Floor(Math.Min(aa,Math.Min(ab,ac))),hi=(int)MathF.Floor(Math.Max(aa,Math.Max(ab,ac)));
   if(hi-lo>=Sectors/2){lo=0;hi=Sectors-1;}
   int first=(int)MathF.Floor(Math.Min(a.y,Math.Min(b.y,c.y))/Band),last=(int)MathF.Floor(Math.Max(a.y,Math.Max(b.y,c.y))/Band);
   for(int h=first;h<=last;h++)for(int sector=lo;sector<=hi;sector++){
    var key=(h,Wrap(sector));if(!rays.TryGetValue(key,out var list)){list=new();rays.Add(key,list);}list.Add(face);
   }
  }
  public float SheetOffset(Vector3 p)=>Touch(p,false,null);
  public float Touch(Vector3 p,bool outer,float[] receiving,bool section=false,bool skin=false){
   var key=((int)MathF.Floor(p.y/Band),Wrap((int)MathF.Floor(Angle(p))));
   if(!rays.TryGetValue(key,out var list))return 0;
   var axis=new Vector3(p.x,0,p.z);float r=axis.magnitude;if(r<=.025f)return 0;
   axis/=r;var origin=new Vector3(0,p.y,0);float shift=0;
   float reach=section?.055f:outer||receiving!=null?.014f:.055f,clearance=section?.003f:outer||receiving!=null?.0025f:.003f;
   foreach(int id in list){
    var f=surfaces[id];float den=Vector3.Dot(f.N,axis);if(Math.Abs(den)<1e-7f)continue;
    float hit=Vector3.Dot(f.A-origin,f.N)/den,excess=outer?hit-r:r-hit;
    if(hit<=.025f||(!skin&&(excess<=-.003f||excess>=reach||receiving==null&&excess+clearance<=shift)))continue;
    var d=origin+axis*hit-f.A;float du=Vector3.Dot(d,f.U),dv=Vector3.Dot(d,f.V);
    float u=(du*f.VV-dv*f.UV)*f.Inv,v=(dv*f.UU-du*f.UV)*f.Inv;
    if(u< -1e-7f||v< -1e-7f||u+v>1.0000001f)continue;
    if(skin){shift=Math.Max(shift,hit);continue;}
    float n=Math.Clamp(excess+clearance,0,.055f);
    shift=Math.Max(shift,n);
    if(receiving!=null){var tri=corners[id];receiving[tri.A]=Math.Max(receiving[tri.A],n);receiving[tri.B]=Math.Max(receiving[tri.B],n);receiving[tri.C]=Math.Max(receiving[tri.C],n);}
   }
   return shift;
  }
  static int Index(float value)=>(int)MathF.Floor(value/Cell);
  public bool ProjectsOver(Vector3 point,Vector3 direction,float reach){
   return float.IsFinite(FirstProjection(point,direction,-.002f,reach));
  }
  public float FirstProjection(Vector3 point,Vector3 direction,float from,float reach){
   float nearest=float.PositiveInfinity;
   var end=point+direction*reach;
   var lo=Vector3.Min(point,end);var hi=Vector3.Max(point,end);
   for(int x=Index(lo.x);x<=Index(hi.x);x++)
    for(int y=Index(lo.y);y<=Index(hi.y);y++)
     for(int z=Index(lo.z);z<=Index(hi.z);z++){
      if(!cells.TryGetValue((x,y,z),out var list))continue;
      foreach(int index in list){
       var face=surfaces[index];
       float denominator=Vector3.Dot(face.N,direction);
       if(Math.Abs(denominator)<=1e-7f)continue;
       float hit=Vector3.Dot(face.N,face.A-point)/denominator;
       if(hit<from||hit>reach||hit>=nearest)continue;
       var relative=point+direction*hit-face.A;
       float u=Vector3.Dot(relative,face.U),v=Vector3.Dot(relative,face.V);
       float a=(face.VV*u-face.UV*v)*face.Inv,b=(face.UU*v-face.UV*u)*face.Inv;
       if(a>=0&&b>=0&&a+b<=1)nearest=hit;
      }
     }
   return nearest;
  }


  public OrderFace[] ProjectedContactFaces(Func<Vector3,Vector3> project,Func<Vector3,bool> facing){
   var result=new List<OrderFace>();
   foreach(var (a,b,c) in corners){
    var x=meshPoints[a];var y=meshPoints[b];var z=meshPoints[c];
    if(facing((x+y+z)/3))result.Add(new OrderFace(project(x),project(y),project(z)));
   }
   return result.ToArray();
  }

  readonly record struct FootprintPoint(double X,double Y,double Depth){
   public static double Turn(FootprintPoint a,FootprintPoint b,FootprintPoint p)=>
    (b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X);
   public FootprintPoint Interpolate(FootprintPoint to,double t)=>
    new(X+(to.X-X)*t,Y+(to.Y-Y)*t,Depth+(to.Depth-Depth)*t);
  }
  readonly record struct FootprintFace(FootprintPoint A,FootprintPoint B,FootprintPoint C){
   public FootprintPoint At(int i)=>i==0?A:i==1?B:C;
   public double Scale=>FootprintPoint.Turn(A,B,C);
   public double MinX=>Math.Min(A.X,Math.Min(B.X,C.X));
   public double MaxX=>Math.Max(A.X,Math.Max(B.X,C.X));
   public double MinY=>Math.Min(A.Y,Math.Min(B.Y,C.Y));
   public double MaxY=>Math.Max(A.Y,Math.Max(B.Y,C.Y));
   public double Near=>Math.Min(A.Depth,Math.Min(B.Depth,C.Depth));
   public double Far=>Math.Max(A.Depth,Math.Max(B.Depth,C.Depth));
   public double DepthAt(FootprintPoint p,double scale)=>
    A.Depth+((B.Depth-A.Depth)*FootprintPoint.Turn(C,A,p)+(C.Depth-A.Depth)*FootprintPoint.Turn(A,B,p))/scale;
  }

  public bool CoversContactFootprint(Vector3 a,Vector3 b,Vector3 c,Vector3 outside,float backAllowance,HashSet<int> candidates)=>
   CoversProjectedFootprint(a,b,c,outside,backAllowance,candidates,cells);

  public bool CoversVisibleContactFootprint(Vector3 a,Vector3 b,Vector3 c,Vector3 outside,float backAllowance,HashSet<int> candidates)=>
   CoversProjectedFootprint(a,b,c,outside,backAllowance,candidates,AllSurfaceCells());

  bool CoversProjectedFootprint(Vector3 a,Vector3 b,Vector3 c,Vector3 outside,float backAllowance,HashSet<int> candidates,
     Dictionary<(int,int,int),List<int>> index){
   var right=Vector3.Cross(Vector3.up,outside).normalized;
   var up=Vector3.Cross(outside,right);
   // Clip in local double precision so subtracting adjacent triangles does not
   // leave a false opening at their shared edge.
   double ProjectOn(Vector3 p,Vector3 axis)=>
    ((double)p.x-a.x)*axis.x+((double)p.y-a.y)*axis.y+((double)p.z-a.z)*axis.z;
   FootprintPoint Project(Vector3 p)=>new(ProjectOn(p,right),ProjectOn(p,up),ProjectOn(p,outside));
   var inner=new FootprintFace(Project(a),Project(b),Project(c));
   if(Math.Abs(inner.Scale)<1e-10)return false;
   var low=Vector3.Min(a,Vector3.Min(b,c));var high=Vector3.Max(a,Vector3.Max(b,c));
   low=Vector3.Min(low-outside*backAllowance,low+outside*.055f);
   high=Vector3.Max(high-outside*backAllowance,high+outside*.055f);
   candidates.Clear();
   for(int x=Index(low.x);x<=Index(high.x);x++)
    for(int y=Index(low.y);y<=Index(high.y);y++)
     for(int z=Index(low.z);z<=Index(high.z);z++)
      if(index.TryGetValue((x,y,z),out var entries))foreach(int i in entries)candidates.Add(i);
   var unproven=new List<List<FootprintPoint>>{new(){inner.A,inner.B,inner.C}};
   var residual=new List<List<FootprintPoint>>();
   foreach(int id in candidates){
    var triangle=corners[id];
    var cover=new FootprintFace(Project(meshPoints[triangle.A]),Project(meshPoints[triangle.B]),Project(meshPoints[triangle.C]));
    double scale=cover.Scale;
    if(Math.Abs(scale)<1e-10||cover.Far<inner.Near-backAllowance||
       cover.MaxX<inner.MinX||cover.MinX>inner.MaxX||cover.MaxY<inner.MinY||cover.MinY>inner.MaxY)continue;
    residual.Clear();
    foreach(var polygon in unproven){
     var inside=polygon;
     for(int edge=0;edge<4&&inside.Count>=3;edge++){
      var addedInside=new List<FootprintPoint>(inside.Count+1);
      var addedOutside=new List<FootprintPoint>(inside.Count+1);
      var start=cover.At(edge%3);var end=cover.At((edge+1)%3);
      double Signed(FootprintPoint p)=>edge==3?cover.DepthAt(p,scale)-p.Depth+backAllowance:
       Math.CopySign(1,scale)*FootprintPoint.Turn(start,end,p);
      for(int i=0;i<inside.Count;i++){
       var p=inside[i];var q=inside[(i+1)%inside.Count];
       double d=Signed(p),e=Signed(q);
       if(d>=0)addedInside.Add(p);else addedOutside.Add(p);
       if((d<0)!=(e<0)){
        var split=p.Interpolate(q,d/(d-e));addedInside.Add(split);addedOutside.Add(split);
       }
      }
      if(HasProjectedArea(addedOutside))residual.Add(addedOutside);
      if(residual.Count>24)return false;
      inside=addedInside;
     }
    }
    if(residual.Count==0)return true;
    (unproven,residual)=(residual,unproven);
   }
   return false;
  }
  static bool HasProjectedArea(List<FootprintPoint> p){
   if(p.Count<3)return false;
   double area=0;
   for(int i=2;i<p.Count;i++)area+=FootprintPoint.Turn(p[0],p[i-1],p[i]);
   return Math.Abs(area)>1e-11;
  }

  public bool ProjectOtherSheet(Vector3 point,Vector3 direction,int a,int b,int c,out float depth,out (int A,int B,int C) hit,out Vector3 weights){
   const float reach=.055f;
   depth=reach;hit=default;weights=default;
   bool found=false;
   var end=point+direction*reach;
   var lo=Vector3.Min(point,end);var hi=Vector3.Max(point,end);
   for(int x=Index(lo.x);x<=Index(hi.x);x++)
    for(int y=Index(lo.y);y<=Index(hi.y);y++)
     for(int z=Index(lo.z);z<=Index(hi.z);z++){
      if(!cells.TryGetValue((x,y,z),out var list))continue;
      foreach(int index in list){
       var tri=corners[index];
       bool Shares(int id)=>id==a||id==b||id==c;
       if(Shares(tri.A)||Shares(tri.B)||Shares(tri.C))continue;
       var face=surfaces[index];
       float den=Vector3.Dot(face.N,direction);
       if(Math.Abs(den)<1e-7f)continue;
       float t=Vector3.Dot(face.N,face.A-point)/den;
       if(t<.00004f||t>=depth)continue;
       var relative=point+direction*t-face.A;
       float du=Vector3.Dot(relative,face.U),dv=Vector3.Dot(relative,face.V);
       float u=(face.VV*du-face.UV*dv)*face.Inv,v=(face.UU*dv-face.UV*du)*face.Inv;
       if(u<0||v<0||u+v>1)continue;
       found=true;depth=t;hit=tri;weights=new Vector3(1-u-v,u,v);
      }
     }
   return found;
  }
  public Recess(Part cape):this(GarmentTopology59.GeometryFor(cape),default){}
  public Recess(GarmentTopology59.Geometry geo,CancellationToken token){
   meshPoints=geo.Points;var p=meshPoints;var t=geo.Faces;
   for(int i=0;i<t.Length;i+=3){
    if((i&255)==0)token.ThrowIfCancellationRequested();
    if((i&1535)==0)SolvePacer59.PaceWorker(token);
    var a=p[t[i]];var b=p[t[i+1]];var c=p[t[i+2]];var u=b-a;var v=c-a;
    var normal=Vector3.Cross(u,v);float length=normal.magnitude;if(length<1e-8f)continue;
    normal/=length;var radial=(a+b+c)/3;radial.y=0;radial.Normalize();
    float facing=Vector3.Dot(normal,radial);
    if(facing<0)normal=-normal;
    float uu=Vector3.Dot(u,u),uv=Vector3.Dot(u,v),vv=Vector3.Dot(v,v),det=uu*vv-uv*uv;
    if(det<1e-16f)continue;
    int face=surfaces.Count;surfaces.Add(new Face(a,u,v,normal,uu,uv,vv,1/det));
        corners.Add((t[i],t[i+1],t[i+2]));IndexRay(face,a,b,c);

    if(Math.Abs(facing)<.10f)continue;
    var lo=Vector3.Min(a,Vector3.Min(b,c))-Vector3.one*Margin;var hi=Vector3.Max(a,Vector3.Max(b,c))+Vector3.one*Margin;
    for(int x=Index(lo.x);x<=Index(hi.x);x++)for(int y=Index(lo.y);y<=Index(hi.y);y++)for(int z=Index(lo.z);z<=Index(hi.z);z++){
     var k=(x,y,z);
     if(!cells.TryGetValue(k,out var list)){list=new List<int>();cells.Add(k,list);}
     list.Add(face);
    }
   }
  }
  static void IndexBox(Dictionary<(int,int,int),List<int>> index,Vector3 low,Vector3 high,int face){
   for(int x=Index(low.x);x<=Index(high.x);x++)for(int y=Index(low.y);y<=Index(high.y);y++)for(int z=Index(low.z);z<=Index(high.z);z++){
    var key=(x,y,z);
    if(!index.TryGetValue(key,out var entries))index.Add(key,entries=new());
    entries.Add(face);
   }
  }
  Dictionary<(int,int,int),List<int>> AllSurfaceCells(){
   if(normalCells!=null)return normalCells;
   normalCells=new();
   for(int i=0;i<surfaces.Count;i++){
    var triangle=surfaces[i];
    var a=triangle.A;var b=a+triangle.U;var c=a+triangle.V;
    IndexBox(normalCells,Vector3.Min(a,Vector3.Min(b,c))-Vector3.one*NormalReach,
     Vector3.Max(a,Vector3.Max(b,c))+Vector3.one*NormalReach,i);
   }
   return normalCells;
  }
  public Vector3 CoveredNormalOffset(Vector3 p){
   if(!AllSurfaceCells().TryGetValue((Index(p.x),Index(p.y),Index(p.z)),out var near))return Vector3.zero;
   var best=Vector3.zero;
   float nearest=float.PositiveInfinity;
   foreach(int id in near){
    var face=surfaces[id];var offset=p-face.A;
    float depth=Vector3.Dot(offset,face.N);
    if(depth<=-Clearance||depth>NormalReach)continue;
    // Multiple sheets can be close at a lined lapel. A surface already
    // clear must not mask the measured penetration of the receiving sheet.
    float priority=depth>=0?depth:NormalReach+Math.Abs(depth);
    if(priority>=nearest)continue;
    float du=Vector3.Dot(offset,face.U),dv=Vector3.Dot(offset,face.V);
    float u=(face.VV*du-face.UV*dv)*face.Inv,v=(face.UU*dv-face.UV*du)*face.Inv;
    if(u<=0||v<=0||u+v>=1)continue;
    var edge=Vector3.Min(face.A,Vector3.Min(face.A+face.U,face.A+face.V));
    var extent=Vector3.Max(face.A,Vector3.Max(face.A+face.U,face.A+face.V))-edge;
    // A near-horizontal fold may have weak radial orientation. Its receiving face still
    // needs broad support or the query may be probing a single free edge.
    if(Math.Abs(face.N.y)>.65f&&extent.x+extent.z<.0025f)continue;
    nearest=priority;
    best=-face.N*Math.Min(NormalReach,depth+Clearance);
   }
   return best;
  }
  // Clip an inner triangle to the footprint of an outer triangle. Vertex
  // coordinates are receiving barycentrics and signed normal depth.
  static int ClipContact(Span<Vector3> input,int count,Span<Vector3> output,Vector3 axis,float bias){
   if(count==0)return 0;
   int n=0;
   var start=input[count-1];float startSide=Vector3.Dot(start,axis)+bias;
   for(int i=0;i<count;i++){
    var end=input[i];float endSide=Vector3.Dot(end,axis)+bias;
    if((startSide>=0)!=(endSide>=0))output[n++]=Vector3.Lerp(start,end,startSide/(startSide-endSide));
    if(endSide>=0)output[n++]=end;
    start=end;startSide=endSide;
   }
   return n;
  }
  public Vector3 FootprintPressure(Vector3 a,Vector3 b,Vector3 c,float reach,HashSet<int> used,out float penalty,Action<int,int,int,float> receivingLift=null,Action<Vector3,Vector3,float> rigidContact=null){
   if(normalCells==null)CoveredNormalOffset(a);
   used.Clear();
   var padding=Vector3.one*Math.Max(0,reach-NormalReach);
   var lo=Vector3.Min(a,Vector3.Min(b,c))-padding;var hi=Vector3.Max(a,Vector3.Max(b,c))+padding;
   Span<Vector3> input=stackalloc Vector3[10];
   Span<Vector3> other=stackalloc Vector3[10];
   Vector3 best=Vector3.zero;
   penalty=0;
   for(int x=Index(lo.x);x<=Index(hi.x);x++)
   for(int y=Index(lo.y);y<=Index(hi.y);y++)
   for(int z=Index(lo.z);z<=Index(hi.z);z++){
    if(!normalCells.TryGetValue((x,y,z),out var bin))continue;
    foreach(int id in bin){
     if(!used.Add(id))continue;
     var face=surfaces[id];
     Vector3 Project(Vector3 p){
      var rel=p-face.A;float u=Vector3.Dot(rel,face.U),v=Vector3.Dot(rel,face.V);
      return new((face.VV*u-face.UV*v)*face.Inv,(face.UU*v-face.UV*u)*face.Inv,Vector3.Dot(rel,face.N));
     }
     var inputPointA=Project(a);var inputPointB=Project(b);var inputPointC=Project(c);input[0]=inputPointA;input[1]=inputPointB;input[2]=inputPointC;
     float front=Math.Max(input[0].z,Math.Max(input[1].z,input[2].z));
     float back=Math.Min(input[0].z,Math.Min(input[1].z,input[2].z));
     if(front<=0||back>=reach)continue;
     int count=ClipContact(input,3,other,Vector3.right,0);
     count=ClipContact(other,count,input,Vector3.up,0);
     count=ClipContact(input,count,other,new(-1,-1,0),1);
     count=ClipContact(other,count,input,Vector3.forward,0);
     count=ClipContact(input,count,other,-Vector3.forward,reach);
     if(count<3)continue;
     float twiceArea=0,depth=0,average=0;
     for(int i=0;i<count;i++){
      var p=other[i];var q=other[(i+1)%count];
      twiceArea+=p.x*q.y-q.x*p.y;depth=Math.Max(depth,p.z);average+=p.z;
     }
     float area=Math.Abs(twiceArea)*.5f*MathF.Sqrt(1/face.Inv);
     if(area<1e-10f)continue;
     float score=area*(average/count)*(average/count);
     if(receivingLift!=null){
      var tri=corners[id];
      var center=face.A+(face.U+face.V)/3;
      float outward=Vector3.Dot(face.N,new Vector3(center.x,0,center.z).normalized);
      if(outward>.25f){
       float amount=Math.Min(.009f,(depth+.0025f)/outward);
       receivingLift(tri.A,tri.B,tri.C,amount);
      }
     }

      if(rigidContact!=null){
       var middle=face.A+(face.U+face.V)/3;
       var outward=new Vector3(middle.x,0,middle.z).normalized;
       if(Vector3.Dot(face.N,outward)<.2f||back>=0||area<1e-8f)continue;

       var u=inputPointB-inputPointA;var v=inputPointC-inputPointA;
       float determinant=u.x*v.y-v.x*u.y;
       if(Math.Abs(determinant)<1e-9f)continue;
       for(int k=0;k<count;k++){
       var deepest=other[k];if(deepest.z<=1e-5f)continue;
       var delta=deepest-inputPointA;
       float wb=(delta.x*v.y-delta.y*v.x)/determinant,wc=(u.x*delta.y-u.y*delta.x)/determinant;
       var weights=new Vector3(Math.Max(0,1-wb-wc),Math.Max(0,wb),Math.Max(0,wc));
       var onShell=face.A+face.U*deepest.x+face.V*deepest.y;
       float outermost=FirstProjection(onShell+face.N*reach,-face.N,0,reach+.001f);
       if(outermost<reach-.002f)continue;
       rigidContact(weights/(weights.x+weights.y+weights.z),face.N,deepest.z+Clearance);
       }
      }
      if(score<=penalty)continue;
     penalty=score;
     best=-face.N*(depth+Clearance);
    }
   }
   return best;
  }
  public Vector3 CrossingPressure(Vector3 a,Vector3 b,Vector3 c){
   if(normalCells==null)CoveredNormalOffset(a);
   var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
   var best=Vector3.zero;
   float nearest=NormalReach;
   for(int x=Index(lo.x);x<=Index(hi.x);x++)
   for(int y=Index(lo.y);y<=Index(hi.y);y++)
   for(int z=Index(lo.z);z<=Index(hi.z);z++){
    if(!normalCells.TryGetValue((x,y,z),out var bin))continue;
    foreach(int id in bin){
     var face=surfaces[id];
     float da=Vector3.Dot(a-face.A,face.N),db=Vector3.Dot(b-face.A,face.N),dc=Vector3.Dot(c-face.A,face.N);
     float depth=Math.Max(da,Math.Max(db,dc));
     if(depth<=1e-5f||depth>=nearest||Math.Min(da,Math.Min(db,dc))>=-1e-5f)continue;
     bool ContactAt(Vector3 start,Vector3 end,float ds,float de){
      if((ds<=0)==(de<=0)||Math.Abs(ds-de)<1e-7f)return false;
      var relative=Vector3.Lerp(start,end,ds/(ds-de))-face.A;
      float du=Vector3.Dot(relative,face.U),dv=Vector3.Dot(relative,face.V);
      float u=(face.VV*du-face.UV*dv)*face.Inv,v=(face.UU*dv-face.UV*du)*face.Inv;
      return u>=0&&v>=0&&u+v<=1;
     }
     if(!ContactAt(a,b,da,db)&&!ContactAt(b,c,db,dc)&&!ContactAt(c,a,dc,da))continue;
     nearest=depth;best=-face.N*(depth+Clearance);
    }
   }
   return best;
  }
  Vector3 Inward(Vector3 q){
   if(!cells.TryGetValue((Index(q.x),Index(q.y),Index(q.z)),out var list))return Vector3.zero;
   float strongest=0;Vector3 push=Vector3.zero;
   foreach(int index in list){
    var face=surfaces[index];
    var delta=q-face.A;float depth=Vector3.Dot(delta,face.N);
    if(depth<=-Clearance||depth>Margin)continue;
    float need=depth+Clearance;if(need<=strongest)continue;
    float du=Vector3.Dot(delta,face.U),dv=Vector3.Dot(delta,face.V);
    float u=(face.VV*du-face.UV*dv)*face.Inv,v=(face.UU*dv-face.UV*du)*face.Inv;
    if(u<0||v<0||u+v>1)continue;
    strongest=need;push=-face.N*Math.Min(need,Margin);
   }
   return push;
  }
  public void Clear(GarmentTopology59.Geometry inner,Vector3[] fitted,float[] active){
   var t=inner.Faces;var total=new Vector3[fitted.Length];
   void Offer(int i,Vector3 delta){if((active==null||active[i]>1e-6f)&&delta.sqrMagnitude>total[i].sqrMagnitude)total[i]=delta;}
   for(int i=0;i<t.Length;i+=3){
    int a=t[i],b=t[i+1],c=t[i+2];if(active!=null&&active[a]+active[b]+active[c]<=1e-6f)continue;
    var pa=fitted[a];var pb=fitted[b];var pc=fitted[c];
    var centre=Inward((pa+pb+pc)/3);Offer(a,centre);Offer(b,centre);Offer(c,centre);
    var ab=Inward((pa+pb)*.5f);Offer(a,ab);Offer(b,ab);
    var bc=Inward((pb+pc)*.5f);Offer(b,bc);Offer(c,bc);
    var ca=Inward((pc+pa)*.5f);Offer(c,ca);Offer(a,ca);
    var sum=pa+pb+pc;
    for(int j=0;j<3;j++){var at=Inward((sum+fitted[t[i+j]])*.25f);Offer(a,at);Offer(b,at);Offer(c,at);}
   }
   for(int i=0;i<fitted.Length;i++)if(active==null||active[i]>1e-6f){Offer(i,Inward(fitted[i]));fitted[i]+=total[i];}
  }
 }
 // The share is a fraction of measured space between the wearing body and soft support.
 // A smooth field preserves the source silhouette outside real three-surface overlap.
 sealed class SharedSpace {
  const int H=32,A=48;
  readonly float[] weights=new float[H*A],body=new float[H*A];readonly float low,span;
  public SharedSpace(Bounds bounds,GarmentEnvelope59 shell,GarmentEnvelope59 support,GarmentEnvelope59 skin){
   low=bounds.min.y;span=bounds.size.y;
   var covered=new bool[H*A];
   for(int h=0;h<H;h++)for(int a=0;a<A;a++){
    float angle=2*MathF.PI*a/A;var probe=new Vector3(MathF.Sin(angle),low+span*h/(H-1),MathF.Cos(angle));
    int i=h*A+a;float top=shell.SurfaceRadius(probe),under=support.SurfaceRadius(probe);body[i]=skin.SurfaceRadius(probe);
    covered[i]=top>.025f&&under>.025f&&body[i]>.025f;
    if(covered[i]&&under>top-.002f&&under>body[i]+.008f)
     weights[i]=Math.Min(.75f,.8f*Math.Max(0,under-top+.002f)/(under-body[i]-.004f));
   }
   var temp=new float[weights.Length];
   for(int pass=0;pass<2;pass++){
    for(int h=0;h<H;h++)for(int a=0;a<A;a++){int i=h*A+a;temp[i]=(weights[h*A+(a+A-1)%A]+2*weights[i]+weights[h*A+(a+1)%A])*.25f;}
    for(int h=0;h<H;h++)for(int a=0;a<A;a++){int i=h*A+a;weights[i]=covered[i]?(temp[Math.Max(h-1,0)*A+a]+2*temp[i]+temp[Math.Min(h+1,H-1)*A+a])*.25f:0;}
   }
  }
  public float Displacement(Vector3 p){
   if(span<=0||p.y<=low||p.y>=low+span)return 0;
   float fy=(p.y-low)/span*(H-1),angle=MathF.Atan2(p.x,p.z)/(2*MathF.PI)*A;if(angle<0)angle+=A;
   int h=Math.Min(H-2,(int)fy),a=(int)angle%A,b=(a+1)%A;float y=fy-h,x=angle-(int)angle;
   float Sample(float[] v)=>Mathf.Lerp(Mathf.Lerp(v[h*A+a],v[h*A+b],x),Mathf.Lerp(v[(h+1)*A+a],v[(h+1)*A+b],x),y);
   float skin=Sample(body);if(skin<=.025f)return 0;
   return Math.Min(.055f,Math.Max(0,new Vector2(p.x,p.z).magnitude-skin-.004f)*Sample(weights));
  }
 }
 static readonly ConditionalWeakTable<Part,Recess> recesses=new();
 // The final narrow-phase uses both participants' actual triangle footprints. A small
 // lower face can cross the interior of a much larger outer face without hitting its samples.
  public static Part SettleOuter(Part upper,Part source,IReadOnlyList<Part> supports,bool[] flexibleSlots=null,
   bool exactResidual=false,bool rigidEnvelope=false,float localTravel=float.PositiveInfinity,bool projectedResidual=false){
  if(supports.Count==0||source==null||upper.basis.Length!=source.basis.Length)return upper;
  var geometry=GarmentTopology59.GeometryFor(upper);var points=geometry.Points;
  var distance=new float[points.Length];var receiving=recesses.GetValue(upper,p=>new Recess(p));
  var directRigidContact=rigidEnvelope?new bool[points.Length]:null;
  var visibleTravel=projectedResidual?new float[points.Length]:null;
  var visibleDirections=projectedResidual?new Vector3[points.Length]:null;
  static void Samples(GarmentTopology59.Geometry g,Action<Vector3,int,int,int> check){
   var p=g.Points;var t=g.Faces;
   for(int i=0;i<p.Length;i++){if((i&511)==0)SolvePacer59.PaceWorker();check(p[i],i,i,i);}
   int ei=0;foreach(var e in g.Edges){if((ei++&511)==0)SolvePacer59.PaceWorker();check((p[e.A]+p[e.B])*.5f,e.A,e.B,e.B);}
   for(int j=0;j<t.Length;j+=3){if((j&1535)==0)SolvePacer59.PaceWorker();int a=t[j],b=t[j+1],c=t[j+2];check((p[a]+p[b]+p[c])/3,a,b,c);}
  }
  var occupiedCells=exactResidual?new HashSet<int>():null;
  foreach(var part in supports){
   if(rigidEnvelope){
    var rigid=recesses.GetValue(part,p=>new Recess(p));
    if(projectedResidual){
     MeasureVisibleRigidOverlap(geometry,receiving,rigid,2*localTravel,distance,visibleTravel,visibleDirections);
     continue;
    }
    // Only cloth actually present at the same height and bearing can yield.
    // Measure the full rigid clearance instead of sampling its grazing band.
    Samples(geometry,(vertex,a,b,c)=>{
     float radius=new Vector2(vertex.x,vertex.z).magnitude;
     float surface=rigid.Touch(vertex,true,null,skin:true);
     // Apply a common displacement to the outer sheet and its lining.
     // Driving both to the same absolute radius collapses their depth gap.
     float shellRadius=Math.Max(radius,receiving.Touch(vertex,true,null,skin:true));
     // Include existing gaps that are smaller than the same clearance.
     float needed=surface+.0025f-shellRadius;
     if(surface<=0||needed<=1e-5f)return;
     if(a==b&&b==c)directRigidContact[a]=true;
     distance[a]=Math.Max(distance[a],needed);
     distance[b]=Math.Max(distance[b],needed);
     distance[c]=Math.Max(distance[c],needed);
    });
   }
   if(exactResidual){
    MeasureOuterContact(GarmentTopology59.GeometryFor(part),receiving,distance,occupiedCells,default);
    continue;
   }
   var support=recesses.GetValue(part,p=>new Recess(p));
   Samples(geometry,(v,a,b,c)=>{
    float d=support.Touch(v,true,null);
    distance[a]=Math.Max(distance[a],d);distance[b]=Math.Max(distance[b],d);distance[c]=Math.Max(distance[c],d);
   });
   Samples(GarmentTopology59.GeometryFor(part),(v,a,b,c)=>receiving.Touch(v,false,distance));
  }
  if(!distance.Any(v=>v>1e-5f))return upper;
  var positions=OuterPositions(geometry,upper.basis,source.basis,upper.Topology,upper.CachedBounds,
   flexibleSlots,distance,exactResidual,rigidEnvelope,localTravel,directRigidContact,visibleTravel,visibleDirections,default);
  if(positions==null)return upper;
  var normals=MovedNormals(upper.basis,upper.normals,positions,geometry.Triangles,default);
  return Part.CreateResult(upper,positions,normals,upper.Name+"_Contact");
 }

 static void MeasureOuterContact(GarmentTopology59.Geometry textile,Recess receiving,float[] distance,
    HashSet<int> occupiedCells,CancellationToken token){
    for(int j=0;j<textile.Faces.Length;j+=3){
     if((j&127)==0)token.ThrowIfCancellationRequested();
     if((j&767)==0)SolvePacer59.PaceWorker(token);
     var a=textile.Points[textile.Faces[j]];
     var b=textile.Points[textile.Faces[j+1]];
     var c=textile.Points[textile.Faces[j+2]];
     receiving.FootprintPressure(a,b,c,.018f,occupiedCells,out _,(i,k,l,amount)=>{
      distance[i]=Math.Max(distance[i],amount);
      distance[k]=Math.Max(distance[k],amount);
      distance[l]=Math.Max(distance[l],amount);
     });
    }
 }

 static Vector3[] OuterPositions(GarmentTopology59.Geometry geometry,Vector3[] basis,Vector3[] authoredBasis,
   int[][] topology,Bounds bounds,bool[] flexibleSlots,float[] distance,bool exactResidual,bool rigidEnvelope,
   float localTravel,bool[] directRigidContact,float[] visibleTravel,Vector3[] visibleDirections,CancellationToken token){
  var points=geometry.Points;
  var next=new float[points.Length];
  for(int sweep=0;sweep<20;sweep++){
   token.ThrowIfCancellationRequested();
   SolvePacer59.PaceWorker(token);
   Array.Copy(distance,next,points.Length);bool changed=false;
   foreach(var e in geometry.Edges){
    float slope=.4f*e.Length;
    if(distance[e.B]-slope>next[e.A]+1e-7f){next[e.A]=distance[e.B]-slope;changed=true;}
    if(distance[e.A]-slope>next[e.B]+1e-7f){next[e.B]=distance[e.A]-slope;changed=true;}
   }
   (next,distance)=(distance,next);if(!changed)break;
  }
  var fitted=new Vector3[points.Length];
  var fixedPoints=new bool[points.Length];
  if(flexibleSlots!=null)for(int s=0;s<flexibleSlots.Length;s++){
   if(!flexibleSlots[s])foreach(int v in topology[s])fixedPoints[geometry.Weld[v]]=true;
  }
  if(exactResidual){
   var use=new Dictionary<(int,int),int>(geometry.Faces.Length);
   void CountEdge(int a,int b){
    var key=a<b?(a,b):(b,a);
    use[key]=use.GetValueOrDefault(key)+1;
   }
   for(int f=0;f<geometry.Faces.Length;f+=3){
    int a=geometry.Faces[f],b=geometry.Faces[f+1],c=geometry.Faces[f+2];
    CountEdge(a,b);CountEdge(b,c);CountEdge(c,a);
   }
   foreach(var (key,count) in use)if(count==1){
    // Only a witnessed overlap may move a free edge. A projection seeded
    // by a panel enclosed in the view cone is direct contact as well.
    // Propagated smoothing alone does not release the edge.
    if(directRigidContact?[key.Item1]!=true&&!(visibleTravel?[key.Item1]>1e-5f))fixedPoints[key.Item1]=true;
    if(directRigidContact?[key.Item2]!=true&&!(visibleTravel?[key.Item2]>1e-5f))fixedPoints[key.Item2]=true;
   }
  }
  var reference=new Vector3[points.Length];var mapped=new bool[points.Length];
  for(int i=0;i<geometry.Weld.Length;i++){
   int weld=geometry.Weld[i];
   if(!mapped[weld]){reference[weld]=authoredBasis[i];mapped[weld]=true;}
  }
  for(int i=0;i<points.Length;i++){
   if(fixedPoints[i]){distance[i]=0;continue;}
   float ramp=Math.Clamp((.94f-(points[i].y-bounds.min.y)/Math.Max(bounds.size.y,1e-6f))/.185f,0,1);
   var radial=new Vector3(points[i].x,0,points[i].z).normalized;
   float already=Math.Max(0,Vector3.Dot(points[i]-reference[i],radial));
   float limit=exactResidual?.022f:.014f;
   if(exactResidual)ramp=1;
   if(rigidEnvelope)distance[i]=Math.Min(distance[i],Math.Max(localTravel,visibleTravel?[i]??0));
   else distance[i]=Math.Min(distance[i]*ramp*ramp*(3-2*ramp),Math.Max(0,limit-already));
  }
  bool anyMoved=false;
  for(int i=0;i<distance.Length;i++)if(distance[i]>1e-6f){anyMoved=true;break;}
  if(!anyMoved)return null;
  var faces=geometry.Faces;var tri=geometry.Triangles;var damp=new bool[points.Length];
  // Welded points share travel. Retain the depth between author sheets and
  // the authored position on each side of a texture or normal seam.
  Vector3 FittedVertex(int vertex){
   int weld=geometry.Weld[vertex];
   return basis[vertex]+(fitted[weld]-points[weld]);
  }
  if(rigidEnvelope){
   var moving=Enumerable.Range(0,points.Length).Where(i=>distance[i]>1e-6f)
    .OrderByDescending(i=>distance[i]).ToArray();
   var targets=points.Select((p,i)=>{
    var radial=new Vector3(p.x,0,p.z).normalized;
    // Oblique travel acts on the residual only. Radial fit is already
    // committed and supplies the physical support to this pass.
    var direction=visibleTravel!=null&&visibleTravel[i]>1e-5f?
     Vector3.Lerp(radial,visibleDirections[i],.75f).normalized:radial;
    return p+direction*distance[i];
   }).ToArray();
   AdvanceLinkedVertices(basis,authoredBasis,geometry,points,targets,fitted,moving);
  }else for(int sweep=0;sweep<32;sweep++){
   token.ThrowIfCancellationRequested();
   SolvePacer59.PaceWorker(token);
   for(int i=0;i<points.Length;i++){var dir=new Vector3(points[i].x,0,points[i].z);fitted[i]=points[i]+dir.normalized*distance[i];}
   Array.Clear(damp);bool bad=false;
   for(int j=0;j<faces.Length;j+=3){
    int a=faces[j],b=faces[j+1],c=faces[j+2];int ia=tri[j],ib=tri[j+1],ic=tri[j+2];
    var face=Vector3.Cross(FittedVertex(ib)-FittedVertex(ia),FittedVertex(ic)-FittedVertex(ia));
    var before=Vector3.Cross(basis[ib]-basis[ia],basis[ic]-basis[ia]);
    var authored=Vector3.Cross(authoredBasis[ib]-authoredBasis[ia],authoredBasis[ic]-authoredBasis[ia]);
    if(face.sqrMagnitude>1e-14f&&(before.sqrMagnitude>1e-14f&&Vector3.Dot(face,before)<0||authored.sqrMagnitude>1e-14f&&Vector3.Dot(face,authored)<0)){bad=true;damp[a]=damp[b]=damp[c]=true;}
   }
   if(!bad)break;
   if(sweep==31)return null;
   for(int i=0;i<distance.Length;i++)if(damp[i])distance[i]*=.5f;
  }
  var result=new Vector3[basis.Length];
  for(int i=0;i<basis.Length;i++)result[i]=FittedVertex(i);
  return result;
 }

 // The Wear owner freezes the same arrays and bounds as a strap snapshot.
 // Each worker owns its Recess (including lazy cell maps); it never touches Parts or Meshes.
 internal static (Vector3[] Positions,Vector3[] Normals,bool Lined) SolveBodySurface(StrapInput input,CancellationToken token){
  token.ThrowIfCancellationRequested();
  var cloth=input.KnownStrap??new GarmentTopology59.Geometry(input.Basis,input.Triangles);
  var skin=input.KnownSupport??new GarmentTopology59.Geometry(input.SupportBasis,input.SupportTriangles);
  var receiving=new Recess(cloth,token);
  var distance=new float[cloth.Points.Length];
  MeasureOuterContact(skin,receiving,distance,new HashSet<int>(),token);
  if(!distance.Any(v=>v>1e-5f))return default;
  var positions=OuterPositions(cloth,input.Basis,input.Basis,input.Topology,input.Bounds,input.Flexible,
   distance,true,false,float.PositiveInfinity,null,null,null,token);
  if(positions==null)return default;
  var normals=MovedNormals(input.Basis,input.Normals,positions,cloth.Triangles,token);
  var lining=LiningPositions(input.Basis,input.Normals,positions,cloth,receiving,token);
  token.ThrowIfCancellationRequested();
  return (lining??positions,normals,lining!=null);
 }

  // A skirt or shoulder may clear a horizontal ray while an oblique
  // sightline still puts its rigid backing in front of the cloth. Seed
  // the existing deformable fit with the actual projected depth order.
  static void MeasureVisibleRigidOverlap(GarmentTopology59.Geometry geometry,Recess shell,Recess backing,
   float reach,float[] distance,float[] visibleTravel,Vector3[] visibleDirections){
   const float cell=.04f,clearance=.0025f;
   static int Cell(float value)=>(int)MathF.Floor(value/cell);
   var points=geometry.Points;
   var faces=geometry.Faces;
   foreach(var facing in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right}){
    SolvePacer59.PaceWorker();
    var axis=(facing+Vector3.up*.28f).normalized;
    var right=Vector3.Cross(Vector3.up,facing);
    var up=Vector3.Cross(axis,right);
    Vector3 Project(Vector3 p)=>new(Vector3.Dot(p,right),Vector3.Dot(p,up),Vector3.Dot(p,axis));
    bool NearSide(Vector3 p)=>Vector3.Dot(p,facing)>.35f*new Vector2(p.x,p.z).magnitude;
    var panels=backing.ProjectedContactFaces(Project,NearSide);
    var projected=points.Select(Project).ToArray();
    var cells=new Dictionary<(int,int),List<int>>();
    for(int i=0;i<panels.Length;i++){
     var face=panels[i];
     if(Math.Abs(face.Scale)<1e-9f)continue;
     for(int x=Cell(face.Min.x);x<=Cell(face.Max.x);x++)
      for(int y=Cell(face.Min.y);y<=Cell(face.Max.y);y++){
       if(!cells.TryGetValue((x,y),out var list))cells.Add((x,y),list=new());
       list.Add(i);
      }
    }
    var queried=new HashSet<int>();
    var coverCandidates=new HashSet<int>();
    var enclosure=new Dictionary<int,bool>();
    Vector3 Lift(Vector3 p)=>right*p.x+up*p.y+axis*p.z;
    for(int j=0;j<faces.Length;j+=3){
     int a=faces[j],b=faces[j+1],c=faces[j+2];
     var center=(points[a]+points[b]+points[c])/3;
     if(!NearSide(center))continue;
     var textile=new OrderFace(projected[a],projected[b],projected[c]);
     var radial=new Vector3(center.x,0,center.z).normalized;
     float alignment=Vector3.Dot(axis,radial);
     if(alignment<=.30f||Math.Abs(textile.Scale)<1e-9f)continue;
     queried.Clear();
     float need=0;
     for(int x=Cell(textile.Min.x);x<=Cell(textile.Max.x);x++)
      for(int y=Cell(textile.Min.y);y<=Cell(textile.Max.y);y++){
       if(!cells.TryGetValue((x,y),out var list))continue;
       foreach(int id in list){
        if(!queried.Add(id))continue;
        var panel=panels[id];
        if(panel.Height<=textile.Floor||panel.Floor>textile.Height+reach)continue;
        if(!panel.Overlap(textile,out _,out float depth,out _,out var contact)||
           depth<=need||depth>reach)continue;
        // Only the near cloth sheet can receive visible pressure.
        var clothPoint=right*contact.x+up*contact.y+axis*textile.Depth(contact);
        float hit=shell.FirstProjection(clothPoint+axis*reach,-axis,0,reach+clearance);
        if(float.IsFinite(hit)&&hit<reach-clearance)continue;
        if(!enclosure.TryGetValue(id,out var covered)){
         var p=Lift(panel.A);var q=Lift(panel.B);var r=Lift(panel.C);
         var left=(axis-right*.20f).normalized;var rightward=(axis+right*.20f).normalized;
         enclosure[id]=covered=shell.CoversVisibleContactFootprint(p,q,r,axis,reach,coverCandidates)&&
          shell.CoversVisibleContactFootprint(p,q,r,left,reach,coverCandidates)&&
          shell.CoversVisibleContactFootprint(p,q,r,rightward,reach,coverCandidates);
        }
        if(covered)need=depth;
       }
      }
     if(need<=1e-5f)continue;
     // A narrow contact at a lining or aperture must not inflate the
     // silhouette: only the enveloped patch can drive sizing. Use the
     // same complete footprint test as the covered-panel reconciliation.

     float travel=Math.Min(reach,(need+clearance)/alignment);
     foreach(int i in new[]{a,b,c}){
      distance[i]=Math.Max(distance[i],travel);
      if(travel>visibleTravel[i]){
       visibleTravel[i]=travel;
       visibleDirections[i]=axis;
      }
     }
    }
   }
  }

 static void AdvanceLinkedVertices(Vector3[] upper,Vector3[] source,GarmentTopology59.Geometry geometry,
  Vector3[] points,Vector3[] targets,Vector3[] fitted,int[] moving){
  var faces=geometry.Faces;
  var tri=geometry.Triangles;
  Vector3 FittedVertex(int vertex){
   int weld=geometry.Weld[vertex];
   return upper[vertex]+(fitted[weld]-geometry.Points[weld]);
  }
   // Keep the last valid position of each welded point. Moving one point
   // makes each adjacent face's signed area linear in that move, so one
   // constrained crease cannot force a rollback of the whole garment.
   Array.Copy(points,fitted,points.Length);
   var incident=new List<int>[points.Length];
   for(int j=0;j<faces.Length;j+=3){
    for(int corner=0;corner<3;corner++){
     int vertex=faces[j+corner];
     (incident[vertex]??=new()).Add(j);
    }
   }
   for(int pass=0;pass<4;pass++){
    bool advanced=false;
    foreach(int i in moving){
     var current=fitted[i];
     var delta=targets[i]-current;
     if(delta.sqrMagnitude<=1e-12f)continue;
     float scale=1;
     if(incident[i] is not { } adjacent)continue;
     foreach(int face in adjacent){
      int a=tri[face],b=tri[face+1],c=tri[face+2];
      var begin=Vector3.Cross(FittedVertex(b)-FittedVertex(a),FittedVertex(c)-FittedVertex(a));
      fitted[i]=targets[i];
      var end=Vector3.Cross(FittedVertex(b)-FittedVertex(a),FittedVertex(c)-FittedVertex(a));
      fitted[i]=current;
      void Limit(Vector3 normal){
       if(normal.sqrMagnitude<=1e-14f)return;
       float before=Vector3.Dot(begin,normal),after=Vector3.Dot(end,normal);
       if(after>=before)return;
       float floor=Math.Min(before,.025f*normal.sqrMagnitude);
       if(after<floor)
        scale=Math.Min(scale,Math.Max(0,(before-floor)/(before-after)));
      }
      Limit(Vector3.Cross(upper[b]-upper[a],upper[c]-upper[a]));
      Limit(Vector3.Cross(source[b]-source[a],source[c]-source[a]));
     }
     if(scale<=1e-5f)continue;
     fitted[i]=current+delta*scale;
     advanced=true;
    }
    if(!advanced)break;
   }
 }

 // Transfer overlapping sheets together across a crease. The controls are fractions
 // of measured radius, sampled only where the actual two garments meet.

 static void PreserveSheetOrder(Part source,Vector3[] positions,Recess cover=null,Part stageInput=null){
  if(source.basis.Length!=positions.Length)return;
  var geo=GarmentTopology59.GeometryFor(source);
  var surface=recesses.GetValue(source,item=>new Recess(item));
  var displacement=new Vector3[geo.Points.Length];
  var mapped=new bool[geo.Points.Length];
  for(int i=0;i<positions.Length;i++){
   int id=geo.Weld[i];
   if(mapped[id])continue;
   displacement[id]=positions[i]-source.basis[i];
   mapped[id]=true;
  }
  var scales=Enumerable.Repeat(1f,displacement.Length).ToArray();
  var constraints=new List<(int[] vertices,float[] changes,float limit)>();
  for(int i=0;i<geo.Faces.Length;i+=3){
   int a=geo.Faces[i],b=geo.Faces[i+1],c=geo.Faces[i+2];
   if(a==b||a==c||b==c)continue;
   var x=geo.Points[a];var y=geo.Points[b];var z=geo.Points[c];
   var centre=(x+y+z)/3;
   var radial=new Vector3(centre.x,0,centre.z);
   if(radial.sqrMagnitude<=.025f*.025f)continue;
   var inward=-radial.normalized;
   var tangent=new Vector3(inward.z,0,-inward.x);
   var view=inward-Vector3.up*.28f;
   void Sample(float u,float v,float w){
    var sample=x*u+y*v+z*w;
    void Inspect(Vector3 ray){
     var axis=ray.normalized;
     if(!surface.ProjectOtherSheet(sample,axis,a,b,c,out var depth,out var hit,out var hitWeights))return;
     var vertices=new[]{a,b,c,hit.A,hit.B,hit.C};
     var coeff=new[]{u,v,w,-hitWeights.x,-hitWeights.y,-hitWeights.z};
     var changes=new float[6];float positive=0;
     for(int k=0;k<6;k++){changes[k]=coeff[k]*Vector3.Dot(displacement[vertices[k]],axis);positive+=Math.Max(0,changes[k]);}
     // Keep a positive fraction of the gap already present on the author mesh.
     float limit=depth-Math.Min(.002f,depth*.25f);
     if(positive>limit)constraints.Add((vertices,changes,limit));
    }
    Inspect(view);Inspect(view+tangent*.55f);Inspect(view-tangent*.55f);
   }
   Sample(1f/3,1f/3,1f/3);
   Sample(.8f,.1f,.1f);Sample(.1f,.8f,.1f);Sample(.1f,.1f,.8f);
  }
  if(constraints.Count==0)return;
  for(int sweep=0;sweep<12;sweep++){
   bool changed=false;
   foreach(var (ids,weights,limit) in constraints){
    float demand=0,positive=0;
    for(int k=0;k<6;k++){
     float d=scales[ids[k]]*weights[k];
     demand+=d;positive+=Math.Max(0,d);
    }
    if(demand<=limit+1e-7f||positive<=1e-7f)continue;
    float retain=Math.Max(0,1-(demand-limit)/positive);
    for(int k=0;k<6;k++)if(weights[k]>0)scales[ids[k]]*=retain;
    changed=true;
   }
   if(!changed)break;
  }

  if(cover!=null){
   for(int i=0;i<positions.Length;i++){
    int shared=geo.Weld[i];
    if(scales[shared]>=1)continue;
    var p=positions[i];
    var movement=(source.basis[i]-p)*(1-scales[shared]);
    var inward=new Vector3(-p.x,0,-p.z).normalized;
    if(inward.sqrMagnitude<=1e-8f)continue;
    var tangent=new Vector3(inward.z,0,-inward.x);
    var view=inward-Vector3.up*.28f;
    float Allowed(Vector3 ray){
     var outward=-ray.normalized;
     float toward=Vector3.Dot(movement,outward);
     if(toward<=0)return 1;
     // Preserve the clearance already obtained by the contact solve.
     // Where the fitted shell leaves an opening, there is no outer limit.
     float depth=cover.FirstProjection(p,outward,.00003f,toward+.001f);
     return float.IsFinite(depth)?Math.Clamp((depth-Math.Min(.001f,depth*.5f))/toward,0,1):1;
    }
    float advance=Math.Min(Allowed(view),Math.Min(Allowed(view+tangent*.55f),Allowed(view-tangent*.55f)));
    scales[shared]=1-(1-scales[shared])*advance;
   }
  }
  Vector3 Candidate(int i){
   return Vector3.Lerp(source.basis[i],positions[i],scales[geo.Weld[i]]);
  }
  var windingReference=(stageInput??source).basis;
  var damp=new bool[scales.Length];
  for(int sweep=0;sweep<=12;sweep++){
   Array.Clear(damp);bool invalid=false;
   for(int f=0;f<geo.Triangles.Length;f+=3){
    int a=geo.Triangles[f],b=geo.Triangles[f+1],c=geo.Triangles[f+2];
    if(scales[geo.Weld[a]]>=1&&scales[geo.Weld[b]]>=1&&scales[geo.Weld[c]]>=1)continue;
    var original=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
    if(original.sqrMagnitude<=1e-14f)continue;
    var p=Candidate(a);
    var changed=Vector3.Cross(Candidate(b)-p,Candidate(c)-p);
    // The stage writes normals from this input face. Preserve its winding
    // contract as well as the accepted contact geometry's orientation.
    var reference=Vector3.Cross(windingReference[b]-windingReference[a],windingReference[c]-windingReference[a]);
    if(Vector3.Dot(original,changed)>0&&(reference.sqrMagnitude<=1e-14f||Vector3.Dot(reference,changed)>=0))continue;
    if(sweep==12)return;
    invalid=true;
    damp[geo.Weld[a]]=damp[geo.Weld[b]]=damp[geo.Weld[c]]=true;
   }
   if(!invalid)break;
   for(int i=0;i<damp.Length;i++){
    if(damp[i])scales[i]=sweep>=9?1:(scales[i]+1)*.5f;
   }
  }
  for(int i=0;i<positions.Length;i++){
   float scale=scales[geo.Weld[i]];
   if(scale<1)positions[i]=Vector3.Lerp(source.basis[i],positions[i],scale);
  }
 }
 internal static Part ProtectCommittedSheetOrder(Part source,Part fitted,Part cover=null){
  if(ReferenceEquals(source,fitted)||source.basis.Length!=fitted.basis.Length)return fitted;
  var positions=(Vector3[])fitted.basis.Clone();
  var hull=cover==null?null:recesses.GetValue(cover,p=>new Recess(p));
  PreserveSheetOrder(source,positions,hull,fitted);
  if(!positions.Where((p,i)=>(p-fitted.basis[i]).sqrMagnitude>1e-14f).Any())return fitted;
  var triangles=GarmentTopology59.GeometryFor(fitted).Triangles;
  var normals=new Vector3[positions.Length];
  for(int face=0;face<triangles.Length;face+=3){
   int a=triangles[face],b=triangles[face+1],c=triangles[face+2];
   var previous=Vector3.Cross(fitted.basis[b]-fitted.basis[a],fitted.basis[c]-fitted.basis[a]);
   var proposed=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
   if(previous.sqrMagnitude<=1e-14f||proposed.sqrMagnitude<=1e-14f)continue;
   if(Vector3.Dot(previous,proposed)<0)return fitted;
   var rotate=Quaternion.FromToRotation(previous,proposed);
   normals[a]+=rotate*fitted.normals[a];normals[b]+=rotate*fitted.normals[b];normals[c]+=rotate*fitted.normals[c];
  }
  for(int i=0;i<normals.Length;i++)normals[i]=normals[i].sqrMagnitude>1e-10f?normals[i].normalized:fitted.normals[i];
  return Part.CreateResult(fitted,positions,normals,fitted.Name+"_SheetOrder");
 }
 // On a projected overlap, relative depth is affine. Test its extrema
 // along the overlap polygon so even a thin fold has an ordering constraint.
 readonly record struct OrderFace(Vector3 A,Vector3 B,Vector3 C){
  public Vector3 At(int i)=>i==0?A:i==1?B:C;
  public Vector2 Min=>Vector2.Min(A,Vector2.Min(B,C));
  public Vector2 Max=>Vector2.Max(A,Vector2.Max(B,C));
  public float Scale=>Cross(A,B,C);
  public float Height=>Math.Max(A.z,Math.Max(B.z,C.z));
  public float Floor=>Math.Min(A.z,Math.Min(B.z,C.z));
  static float Cross(Vector2 a,Vector2 b,Vector2 c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
  public Vector3 Weights(Vector2 p)=>new(Cross(B,C,p)/Scale,Cross(C,A,p)/Scale,Cross(A,B,p)/Scale);
  public float Depth(Vector2 p)=>Vector3.Dot(Weights(p),new Vector3(A.z,B.z,C.z));
  public bool Overlap(OrderFace other,out float low,out float high,out Vector2 lowPoint,out Vector2 highPoint){
   low=high=0;lowPoint=highPoint=default;
   float sign=MathF.Sign(other.Scale);
   if(sign==0||Math.Abs(Scale)<1e-9f||Math.Abs(other.Scale)<1e-9f)return false;
   Span<Vector2> current=stackalloc Vector2[8],next=stackalloc Vector2[8];
   current[0]=A;current[1]=B;current[2]=C;
   int count=3;
   for(int edge=0;edge<3;edge++){
    Vector2 a=other.At(edge),b=other.At((edge+1)%3);int n=0;
    for(int i=0;i<count;i++){
     var p=current[i];var q=current[(i+1)%count];
     float first=sign*Cross(a,b,p),second=sign*Cross(a,b,q);
     if(first>=0)next[n++]=p;
     if((first<0)!=(second<0))next[n++]=Vector2.LerpUnclamped(p,q,first/(first-second));
    }
    if(n<3)return false;
    var swap=current;current=next;next=swap;count=n;
   }
   float area=0;
   for(int i=2;i<count;i++)area+=Cross(current[0],current[i-1],current[i]);
   if(Math.Abs(area)<1e-9f)return false;
   low=float.PositiveInfinity;high=float.NegativeInfinity;
   for(int i=0;i<count;i++){
    var p=current[i];float gap=Depth(p)-other.Depth(p);
    if(gap<low){low=gap;lowPoint=p;}
    if(gap>high){high=gap;highPoint=p;}
   }
   return true;
  }
 }

 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<(Part,string,string),Part>>>> coveredOrder=new();
 internal static Part KeepProjectedClothOrder(Part author,Part inner,Part outer,Part body,bool[] soft,bool[] opaque){
  if(opaque!=null&&opaque.Length!=outer.Topology.Length)return inner;
  var fits=coveredOrder.GetOrCreateValue(author).GetOrCreateValue(inner).GetOrCreateValue(outer);
  string Slots(bool[] mask)=>mask==null?"all":string.Concat(mask.Select(value=>value?'1':'0'));
  var key=(body,Slots(soft),Slots(opaque));
  if(fits.TryGetValue(key,out var fit))return fit;
  var shell=opaque==null||opaque.All(value=>value)?outer:
   outer.SlicePose(outer,outer.Topology.Select((tri,i)=>opaque[i]?tri:Array.Empty<int>()).ToArray(),0);
  return fits[key]=ApplyProjectedClothOrder(author,inner,shell,body,soft);
 }
 static Part ApplyProjectedClothOrder(Part author,Part inner,Part outer,Part body,bool[] soft){
  var geometry=GarmentTopology59.GeometryFor(inner);var roofGeo=GarmentTopology59.GeometryFor(outer);
  if(author.basis.Length!=inner.basis.Length||soft!=null&&soft.Length!=inner.Topology.Length)return inner;
  var triangles=geometry.Triangles;var weld=geometry.Weld;var points=inner.basis;
  var pinned=new bool[geometry.Points.Length];
  if(soft!=null)for(int i=0;i<soft.Length;i++)if(!soft[i])
   foreach(int vertex in inner.Topology[i])pinned[weld[vertex]]=true;
  var ground=recesses.GetValue(body,p=>new Recess(p));
  var shell=recesses.GetValue(outer,p=>new Recess(p));
  var correction=new float[pinned.Length];var travel=new float[pinned.Length];
  var provenBodyTravel=new float[pinned.Length];
  var direction=new Vector3[pinned.Length];
  for(int i=0;i<direction.Length;i++){
   var p=geometry.Points[i];
   var radial=new Vector3(p.x,0,p.z);
   if(pinned[i]||radial.sqrMagnitude<.025f*.025f)continue;
   float skin=ground.Touch(p,false,null,skin:true);
   direction[i]=(radial.normalized+.28f*Vector3.up).normalized;
   const float skinClearance=.0025f;
   // The short fold correction stays within the established fit budget.
   // Larger cross-layer corrections require a real body surface and a
   // covering footprint at the source and destination.
   travel[i]=Math.Clamp(radial.magnitude-skin-skinClearance,0,.012f);
   if(skin>.025f)
    provenBodyTravel[i]=Math.Max(0,radial.magnitude-skin-skinClearance)/
     new Vector2(direction[i].x,direction[i].z).magnitude;
  }
  Vector3 Shift(int i)=>direction[weld[i]]*correction[weld[i]];
  var projected=new Vector3[points.Length];
  for(int sweep=0;sweep<3;sweep++){
   SolvePacer59.PaceWorker();
   for(int i=0;i<points.Length;i++)projected[i]=points[i]-Shift(i);
   bool changed=false;
   foreach(var radial in new[]{Vector3.forward,Vector3.back,Vector3.right,Vector3.left}){
    SolvePacer59.PaceWorker();
    var axis=(radial+.28f*Vector3.up).normalized;
    var right=Vector3.Cross(Vector3.up,radial);
    var up=Vector3.Cross(axis,right);
    Vector3 Project(Vector3 p)=>new(Vector3.Dot(p,right),Vector3.Dot(p,up),Vector3.Dot(p,axis));
    bool Facing(Vector3 p)=>Vector3.Dot(p,radial)>=.40f*new Vector2(p.x,p.z).magnitude;
    OrderFace Face(Vector3[] pose,int[] indices,int k){
     return new OrderFace(Project(pose[indices[k]]),Project(pose[indices[k+1]]),Project(pose[indices[k+2]]));
    }
    int Key(float p)=>(int)MathF.Floor(p/.035f);
    void Cells(OrderFace face,Action<(int,int)> visit){
     for(int x=Key(face.Min.x);x<=Key(face.Max.x);x++)
      for(int y=Key(face.Min.y);y<=Key(face.Max.y);y++)visit((x,y));
    }
    var fit=new OrderFace[triangles.Length/3];var rest=new OrderFace[fit.Length];
    var covers=new OrderFace[roofGeo.Triangles.Length/3];
    var index=new Dictionary<(int,int),List<int>>();
    void Index(OrderFace face,int id){
     if(Math.Abs(face.Scale)<1e-9f)return;
     Cells(face,cell=>{if(!index.TryGetValue(cell,out var list))index[cell]=list=new();list.Add(id);});
    }
    for(int i=0;i<fit.Length;i++){
     int k=3*i;
     if(!Facing((projected[triangles[k]]+projected[triangles[k+1]]+projected[triangles[k+2]])/3))continue;
     fit[i]=Face(projected,triangles,k);rest[i]=Face(author.basis,triangles,k);
     Index(fit[i],i);
    }
    for(int i=0;i<covers.Length;i++){
     int k=3*i;var t=roofGeo.Triangles;
     if(!Facing((outer.basis[t[k]]+outer.basis[t[k+1]]+outer.basis[t[k+2]])/3))continue;
     covers[i]=Face(outer.basis,t,k);Index(covers[i],fit.Length+i);
    }
    var neighbors=new HashSet<int>();
    void Relieve(int face,float depth){
     if(depth<=.0001f||depth>.012f)return;
     int k=3*face;
     for(int corner=0;corner<3;corner++){
      int vertex=weld[triangles[k+corner]];
      float cosine=Vector3.Dot(direction[vertex],axis);
      if(cosine<.35f)continue;
      float before=correction[vertex];
      // All corners of the back face travel together. UV-split vertices
      // use their shared displacement, preserving the sewn edge.
      float requested=Vector3.Dot(points[triangles[k+corner]]-projected[triangles[k+corner]],direction[vertex])+depth/cosine;
      correction[vertex]=Math.Max(before,Math.Min(travel[vertex],requested));
      changed|=correction[vertex]>before+1e-6f;
     }
    }
    bool RelieveCoveredFace(int face,float depth){
     int start=face*3;
     Span<Vector3> proposed=stackalloc Vector3[3];
     Span<float> amounts=stackalloc float[3];
     for(int corner=0;corner<3;corner++){
      int id=triangles[start+corner],vertex=weld[id];
      var move=direction[vertex];float cosine=Vector3.Dot(move,axis);
      if(cosine<.35f)return false;
      float amount=Vector3.Dot(points[id]-projected[id],move)+depth/cosine;
      if(amount>provenBodyTravel[vertex])return false;
      var position=points[id]-move*amount;
      float skin=ground.Touch(position,false,null,skin:true);
      if(skin<=.025f||new Vector2(position.x,position.z).magnitude<skin+.0025f)return false;
      proposed[corner]=position;amounts[corner]=amount;
     }
     Vector3 a=projected[triangles[start]],b=projected[triangles[start+1]],c=projected[triangles[start+2]];
     var possibleFaces=new HashSet<int>();
     foreach(var view in new[]{axis,(axis+right*.55f).normalized,(axis-right*.55f).normalized}){
      if(!shell.CoversContactFootprint(a,b,c,view,depth+.004f,possibleFaces)||
         !shell.CoversContactFootprint(proposed[0],proposed[1],proposed[2],view,.004f,possibleFaces))return false;
     }
     for(int corner=0;corner<3;corner++){
      int vertex=weld[triangles[start+corner]];
      float before=correction[vertex];
      correction[vertex]=Math.Max(before,amounts[corner]);
      changed|=correction[vertex]>before+1e-6f;
     }
     return true;
    }
    for(int i=0;i<fit.Length;i++){
     var f=fit[i];if(Math.Abs(f.Scale)<1e-9f)continue;
     neighbors.Clear();Cells(f,cell=>{foreach(int id in index[cell])if(id>i)neighbors.Add(id);});
     foreach(int id in neighbors){
      if(id>=fit.Length){
       var roof=covers[id-fit.Length];
       int start=3*i;
       float available=Math.Max(.012f,Math.Min(provenBodyTravel[weld[triangles[start]]],
        Math.Min(provenBodyTravel[weld[triangles[start+1]]],provenBodyTravel[weld[triangles[start+2]]])));
       if(roof.Height<f.Floor-available||roof.Floor>f.Height)continue;
       if(!roof.Overlap(f,out float gap,out _,out var at,out _)||gap>=-.0001f)continue;
       float roofDepth=roof.Depth(at);var hit=right*at.x+up*at.y+axis*roofDepth;
       // Only an interior of the opaque shell can order the faces.
       // Reject genuine openings and narrow or grazing silhouettes.
       const float margin=.003f;
       bool Covered(Vector3 p)=>shell.ProjectsOver(p+axis*.016f,-axis,.032f);
       if(!Covered(hit+right*margin)||!Covered(hit-right*margin)||
          !Covered(hit+up*margin)||!Covered(hit-up*margin))continue;
       float outermost=shell.FirstProjection(hit+axis*.016f,-axis,0,.017f);
       if(outermost<.015f)continue;
       float depth=.0004f-gap;
       if(depth<=.012f)Relieve(i,depth);
       else if(depth<=available)RelieveCoveredFace(i,depth);
       continue;
      }
      var b=fit[id];var a0=rest[i];var b0=rest[id];
      if(a0.Height<b0.Floor-.055f||b0.Height<a0.Floor-.055f)continue;
      int x=3*i,y=3*id;
      bool Shares(int v)=>v==weld[triangles[y]]||v==weld[triangles[y+1]]||v==weld[triangles[y+2]];
      if(Shares(weld[triangles[x]])||Shares(weld[triangles[x+1]])||Shares(weld[triangles[x+2]]))continue;
      if(!a0.Overlap(b0,out float oldLow,out float oldHigh,out _,out _)||
         !f.Overlap(b,out float nowLow,out float nowHigh,out _,out _))continue;
      if(oldLow>.0002f&&nowLow<-.0001f)Relieve(id,.0003f-nowLow);
      else if(oldHigh<-.0002f&&nowHigh>.0001f)Relieve(i,.0003f+nowHigh);
     }
    }
   }
   if(!changed)break;
  }

  // At the rear neckline a vertical slide follows a pitched receiving face
  // into cover. A fixed inward/downward ratio can run out of travel while
  // the inner collar still sits in front of that face.
  Vector3[] rimMotion=null;
  var rearView=(Vector3.back+.30f*Vector3.up).normalized;
  var midHeight=outer.CachedBounds.center.y;
  float maxDrop=Math.Min(.028f,.10f*outer.CachedBounds.size.y);
  const float rimStep=.004f,rimGap=.0025f;
  float RearDepth(Vector3 p){
   const float reach=.055f;
   return shell.FirstProjection(p+rearView*reach,-rearView,0,2*reach)-reach;
  }
  bool RearInterior(Vector3 p,float maxDepth){
   var side=rimStep*Vector3.right;
   var above=Vector3.Cross(rearView,Vector3.right)*rimStep;
   bool Within(Vector3 at){
    float depth=RearDepth(at);
    return float.IsFinite(depth)&&depth<=maxDepth;
   }
   return Within(p)&&Within(p+side)&&Within(p-side)&&Within(p+above)&&Within(p-above);
  }
  bool SafeRimTravel(Vector3 start,Vector3 end){
   bool ClearBody(Vector3 p){
    float skin=ground.Touch(p,false,null,skin:true);
    return skin>.025f&&new Vector2(p.x,p.z).magnitude>=skin+rimGap;
   }
   return ClearBody(end)&&ClearBody(Vector3.Lerp(start,end,.5f))&&RearInterior(end,-.001f);
  }
  for(int i=0;i<pinned.Length;i++){
   if(pinned[i])continue;
   var p=geometry.Points[i]-direction[i]*correction[i];
   var radial=new Vector3(p.x,0,p.z);
   if(p.y<midHeight||radial.sqrMagnitude<=.025f*.025f||-p.z<.22f*radial.magnitude)continue;
   float pressure=RearDepth(p);
   if(pressure<=.0004f||!float.IsFinite(pressure)||!RearInterior(p,float.PositiveInfinity))continue;
   var inward=-radial.normalized;
   bool settled=false;
   for(float drop=rimStep;drop<=maxDrop+1e-6f&&!settled;drop+=rimStep){
    var lower=p-Vector3.up*drop;
    for(float inset=0;inset<=.024f+1e-6f;inset+=rimStep){
     var q=lower+inward*inset;
     if(!SafeRimTravel(p,q))continue;
     rimMotion??=new Vector3[pinned.Length];
     rimMotion[i]=q-p;
     settled=true;
     break;
    }
   }
  }
  if(rimMotion!=null){
   // Taper the slide into the neighboring covered cloth. An open edge,
   // rigid material boundary, or the body remains an anchor.
   var tapered=(Vector3[])rimMotion.Clone();
   void Taper(int from,int to,float length){
    if(pinned[to]||rimMotion[to].y<0)return;
    var motion=rimMotion[from];
    if(-motion.y<=length)return;
    var p=geometry.Points[to]-direction[to]*correction[to];
    if(!RearInterior(p,0))return;
    var inherited=motion*(1-length/-motion.y);
    if(inherited.y<tapered[to].y&&SafeRimTravel(p,p+inherited))tapered[to]=inherited;
   }
   foreach(var edge in geometry.Edges){
    Taper(edge.A,edge.B,edge.Length);Taper(edge.B,edge.A,edge.Length);
   }
   rimMotion=tapered;
  }
  if(rimMotion==null&&!correction.Any(v=>v>1e-7f))return inner;
  var attenuate=new bool[correction.Length];
  for(int sweep=0;sweep<=12;sweep++){
   Array.Clear(attenuate);bool invalid=false;
   for(int i=0;i<points.Length;i++)projected[i]=points[i]-Shift(i)+(rimMotion?[weld[i]]??Vector3.zero);
   for(int k=0;k<triangles.Length;k+=3){
    int a=triangles[k],b=triangles[k+1],c=triangles[k+2];
    var prior=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
    var next=Vector3.Cross(projected[b]-projected[a],projected[c]-projected[a]);
    if(prior.sqrMagnitude<=1e-14f||Vector3.Dot(prior,next)>0)continue;
    invalid=true;attenuate[weld[a]]=attenuate[weld[b]]=attenuate[weld[c]]=true;
   }
   if(!invalid)break;
   if(sweep==12)return inner;
   for(int i=0;i<correction.Length;i++)if(attenuate[i]){
    correction[i]=sweep==11?0:correction[i]*.5f;
    if(rimMotion!=null)rimMotion[i]=sweep==11?Vector3.zero:rimMotion[i]*.5f;
   }
  }
  var normals=new Vector3[points.Length];
  for(int k=0;k<triangles.Length;k+=3){
   int a=triangles[k],b=triangles[k+1],c=triangles[k+2];
   var prior=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
   var next=Vector3.Cross(projected[b]-projected[a],projected[c]-projected[a]);
   if(prior.sqrMagnitude<=1e-14f||next.sqrMagnitude<=1e-14f)continue;
   var rotate=Quaternion.FromToRotation(prior,next);
   normals[a]+=rotate*inner.normals[a];normals[b]+=rotate*inner.normals[b];normals[c]+=rotate*inner.normals[c];
  }
  for(int i=0;i<normals.Length;i++)normals[i]=normals[i].sqrMagnitude>1e-10f?normals[i].normalized:inner.normals[i];
  return Part.CreateResult(inner,projected,normals,inner.Name+"_ProjectedOrder");
 }

 static bool HasObliquePressureSupport(Recess surface,Vector3 point){
  var radial=new Vector3(point.x,0,point.z);
  if(radial.sqrMagnitude<=.025f*.025f)return false;
  var inward=-radial.normalized;
  var tangent=new Vector3(inward.z,0,-inward.x);
  var view=inward-Vector3.up*.28f;
  bool Hit(Vector3 ray){
   var direction=ray.normalized;
   const float outside=.035f,inside=.055f;
   return float.IsFinite(surface.FirstProjection(point-direction*outside,direction,0,outside+inside));
  }
  return Hit(view)||Hit(view+tangent*.55f)||Hit(view-tangent*.55f);
 }
 static float LimitUncoveredFoldTravel(Recess authored,Vector3 point,float travel){
  var inward=new Vector3(-point.x,0,-point.z).normalized;
  var tangent=new Vector3(inward.z,0,-inward.x);
  var view=inward-Vector3.up*.28f;
  // Only the visible fold can lose the ordering to a distinct layer behind
  // it. Bound its displacement by the original depth of that next layer.
  float Bound(Vector3 ray){
   var direction=ray.normalized;
   const float surfaceGap=.002f;
   float fraction=Vector3.Dot(inward,direction);
   float depth=authored.FirstProjection(point,direction,surfaceGap,travel*fraction+surfaceGap);
   return float.IsFinite(depth)?Math.Max(0,(depth-surfaceGap)/fraction):travel;
  }
  return Math.Min(Bound(view),Math.Min(Bound(view+tangent*.55f),Bound(view-tangent*.55f)));
 }
 static Vector3 PreserveUncoveredFoldOrder(Recess surface,Vector3 source,Vector3 current,Vector3 proposed){
  var displacement=proposed-current;
  if(displacement.sqrMagnitude<=1e-14f)return current;
  var inward=new Vector3(-source.x,0,-source.z).normalized;
  var tangent=new Vector3(inward.z,0,-inward.x);
  var view=inward-Vector3.up*.28f;
  float Fraction(Vector3 ray){
   var direction=ray.normalized;
   float advance=Vector3.Dot(displacement,direction);
   if(advance<=0)return 1;
   float offset=Vector3.Dot(current-source,direction);
   const float surfaceGap=.002f;
   float depth=surface.FirstProjection(source,direction,surfaceGap,offset+advance+surfaceGap);
   return float.IsFinite(depth)?Math.Clamp((depth-surfaceGap-offset)/advance,0,1):1;
  }
  var allowed=Math.Min(Fraction(view),Math.Min(Fraction(view+tangent*.55f),Fraction(view-tangent*.55f)));
  return current+displacement*allowed;
 }
 public static Part ShareSections(Part part,IReadOnlyList<Part> others,Part body,bool outer,out string status,Part completeBody=null,bool[] flexibleSlots=null,bool normalContact=false){
  status="no-contact";
  if(others.Count==0)return part;
  const int sectors=64;
  const float spacing=.014f;
  var geo=GarmentTopology59.GeometryFor(part);
  var points=geo.Points;
  float low=MathF.Floor(points.Min(q=>q.y)/spacing)*spacing;
  int rows=(int)MathF.Ceiling((points.Max(q=>q.y)-low)/spacing)+2;
  var bins=new float[rows*sectors];
  void Coordinates(Vector3 q,out float h,out float a){
   h=Math.Clamp((q.y-low)/spacing,0,rows-1.001f);
   a=MathF.Atan2(q.x,q.z)*sectors/(2*MathF.PI);
   if(a<0)a+=sectors;
   if(a>=sectors)a=0;
  }
  foreach(var other in others){
   var contact=recesses.GetValue(other,p=>new Recess(p));
   void Sample(Vector3 q){
    float depth=contact.Touch(q,outer,null,section:true);
    if(depth<=0)return;
    float r=new Vector2(q.x,q.z).magnitude;
    float amount=outer?Math.Min(.014f,.43f*depth):Math.Min(.04f,depth)/Math.Max(.08f,r);
    Coordinates(q,out float h,out float a);
    int index=Mathf.RoundToInt(h)*sectors+Mathf.RoundToInt(a)%sectors;
    bins[index]=Math.Max(bins[index],amount);
   }
   foreach(var q in points)Sample(q);
   foreach(var e in geo.Edges)Sample((points[e.A]+points[e.B])*.5f);
   var faces=geo.Faces;
   for(int i=0;i<faces.Length;i+=3)Sample((points[faces[i]]+points[faces[i+1]]+points[faces[i+2]])/3);
  }
  if(!normalContact&&!bins.Any(value=>value>0))return part;
  // The Gaussian is separable under max-times interpolation. Two short sweeps
  // replace a square search and preserve narrow contact maxima.
  var horizontal=new float[bins.Length];var field=new float[bins.Length];
  for(int d=-6;d<=6;d++){
   float weight=MathF.Exp(-.5f*d*d/(2.3f*2.3f));
   for(int h=0;h<rows;h++)for(int a=0;a<sectors;a++){
    int i=h*sectors+a;horizontal[i]=Math.Max(horizontal[i],weight*bins[h*sectors+(a+d+sectors)%sectors]);
   }
  }
  for(int d=-6;d<=6;d++){
   float weight=MathF.Exp(-.5f*d*d/(2.5f*2.5f));
   for(int h=0;h<rows;h++)for(int a=0;a<sectors;a++){
    int i=h*sectors+a;field[i]=Math.Max(field[i],weight*horizontal[Math.Clamp(h+d,0,rows-1)*sectors+a]);
   }
  }
  var floor=outer?null:recesses.GetValue(body,p=>new Recess(p));
  // Authors can cut hidden triangles from a worn-body proxy. A hole supplies no
  // radial body constraint; recover it from this pawn's intact matching body.
  var fullFloor=outer||completeBody==null||ReferenceEquals(completeBody,body)?null:recesses.GetValue(completeBody,p=>new Recess(p));
  var fitted=new Vector3[points.Length];var active=new bool[points.Length];var bounds=part.CachedBounds;
  var pinned=new bool[points.Length];
  if(flexibleSlots!=null)for(int slot=0;slot<flexibleSlots.Length;slot++){
   if(!flexibleSlots[slot])foreach(int vertex in part.Topology[slot])pinned[geo.Weld[vertex]]=true;
  }
  var normalFaces=normalContact?others.Select(surface=>recesses.GetValue(surface,p=>new Recess(p))).ToArray():Array.Empty<Recess>();
  // A smoothed radial field is an estimate of contact pressure, not evidence
  // of coverage at the receiving point. Keep open fabric out of this solve.
  bool HasSourceCover(Vector3 point)=>normalFaces.Any(surface=>surface.Touch(point,false,null,skin:true)>.025f);
  float SkinAt(Vector3 point){
   float radius=floor.Touch(point,false,null,skin:true);
   if(radius<=.025f&&fullFloor!=null)radius=fullFloor.Touch(point,false,null,skin:true);
   return radius;
  }
  for(int i=0;i<points.Length;i++){
   var p=points[i];
   if(pinned[i]||normalContact&&!HasSourceCover(p)){fitted[i]=p;continue;}
   Coordinates(p,out float h,out float angle);int y=(int)h,a=(int)angle,b=(a+1)%sectors;
   float at(int row)=>Mathf.Lerp(field[row*sectors+a],field[row*sectors+b],angle-a);
   float value=Mathf.Lerp(at(y),at(y+1),h-y),r=new Vector2(p.x,p.z).magnitude;
   if(outer){
    float ramp=Math.Clamp((.94f-(p.y-bounds.min.y)/Math.Max(bounds.size.y,1e-6f))/.185f,0,1);
    value*=ramp*ramp*(3-2*ramp);
   }else{
    float skin=SkinAt(p);
    value=skin>.025f?-Math.Min(Math.Min(.04f,r*value),Math.Max(0,r-skin-.002f)):0;
    if(normalContact&&value<0&&!normalFaces.Any(surface=>HasObliquePressureSupport(surface,p))){
     var authored=recesses.GetValue(part,item=>new Recess(item));
     value=-LimitUncoveredFoldTravel(authored,p,-value);
    }
   }
   float scale=1+value/Math.Max(.01f,r);
   fitted[i]=new(p.x*scale,p.y,p.z*scale);
   if(normalContact){
    var delta=Vector3.zero;
    foreach(var surface in normalFaces){
     var offset=surface.CoveredNormalOffset(fitted[i]);
     if(offset.sqrMagnitude>delta.sqrMagnitude)delta=offset;
    }
    var next=fitted[i]+delta;
    float skin=SkinAt(next);
    if(skin<=.025f||new Vector2(next.x,next.z).magnitude>=skin+.002f)fitted[i]=next;
   }
   active[i]=(fitted[i]-p).sqrMagnitude>1e-14f;
  }
  if(normalContact){
   // Vertices alone can miss a small collision in the middle of a long
   // triangle. Sample its interior and edges against the same covered faces.
   var penetration=new Vector3[points.Length];
   void Constrain(Vector3 point,int a,int b,int c){
    var best=Vector3.zero;
    foreach(var surface in normalFaces){
     var offset=surface.CoveredNormalOffset(point);
     if(offset.sqrMagnitude>best.sqrMagnitude)best=offset;
    }
    void Offer(int index){
     if(pinned[index]||!HasSourceCover(points[index])||best.sqrMagnitude<=penetration[index].sqrMagnitude)return;
     // Preserve an open collar or hem: the recipient vertex must itself
     // have facing cloth. A triangle crossing the edge cannot drag it in.
     if(!normalFaces.Any(surface=>surface.Touch(fitted[index],false,null,section:true)>0||
      surface.CoveredNormalOffset(fitted[index]).sqrMagnitude>0))return;
     penetration[index]=best;
    }
    Offer(a);Offer(b);Offer(c);
   }
   var collisionFaces=geo.Faces;
   for(int face=0;face<collisionFaces.Length;face+=3){
    int a=collisionFaces[face],b=collisionFaces[face+1],c=collisionFaces[face+2];
    var p=fitted[a];var q=fitted[b];var r=fitted[c];
    Constrain((p+q+r)/3,a,b,c);
    Constrain((p+q)*.5f,a,b,b);Constrain((q+r)*.5f,b,c,c);Constrain((r+p)*.5f,c,a,a);
   }
   for(int i=0;i<points.Length;i++){
    var fromSource=Vector3.ClampMagnitude(fitted[i]+penetration[i]-points[i],.04f);
    fromSource.y=Math.Clamp(fromSource.y,-.014f,.014f);
    var next=points[i]+fromSource;
    float skin=SkinAt(next);
    if(skin<=.025f||new Vector2(next.x,next.z).magnitude>=skin+.002f)fitted[i]=next;
    active[i]=(fitted[i]-points[i]).sqrMagnitude>1e-14f;
   }
  }
  if(!active.Any(moved=>moved))return part;
  var t=geo.Faces;var tri=geo.Triangles;
  Vector3 Original(int j)=>part.basis[tri[j]];
  Vector3 Current(int j)=>Original(j)+(fitted[t[j]]-points[t[j]]);
  var direction=new Vector3[t.Length/3];var minArea=new float[direction.Length];
  for(int j=0;j<t.Length;j+=3){
   var n=Vector3.Cross(Original(j+1)-Original(j),Original(j+2)-Original(j));
   float area=n.magnitude;if(area<=1e-7f)continue;
   direction[j/3]=n/area;minArea[j/3]=.02f*area;
  }
  for(int sweep=0;sweep<200;sweep++){
   bool adjusted=false;
   for(int j=0;j<t.Length;j+=3){
    float target=minArea[j/3];if(target==0)continue;
    int a=t[j],b=t[j+1],c=t[j+2];var p=Current(j);var q=Current(j+1);var r=Current(j+2);var n=direction[j/3];
    float deficit=target-Vector3.Dot(Vector3.Cross(q-p,r-p),n);
    if(deficit<=target*1e-5f)continue;
    Vector3 Gradient(Vector3 edge,int vertex){var gradient=active[vertex]?Vector3.Cross(edge,n):Vector3.zero;return gradient;}
    var ga=Gradient(q-r,a);var gb=Gradient(r-p,b);var gc=Gradient(p-q,c);
    float norm=ga.sqrMagnitude+gb.sqrMagnitude+gc.sqrMagnitude;
    if(norm<=1e-18f)continue;
    float step=Math.Min(deficit/norm,.001f/Math.Max(1e-12f,Math.Max(ga.magnitude,Math.Max(gb.magnitude,gc.magnitude))));
    void Project(int i,Vector3 grad){
     var next=fitted[i]+grad*step;
          float travel=normalContact?.014f:.003f;
     next.y=Math.Clamp(next.y,points[i].y-travel,points[i].y+travel);
     fitted[i]=next;
    }
    Project(a,ga);Project(b,gb);Project(c,gc);adjusted=true;
   }
   if(!adjusted)break;
  }
  // Seams share displacement, not quantized positions. If a few tiny faces
  // resist projection, pin only that connected neighborhood and retest.
  int restored=0;
  for(int it=0;it<48;it++){
   bool bad=false;
   for(int j=0;j<t.Length;j+=3){
    if(minArea[j/3]<=0)continue;
    var face=Vector3.Cross(Current(j+1)-Current(j),Current(j+2)-Current(j));
    if(face.sqrMagnitude<=1e-14f||Vector3.Dot(face,direction[j/3])>=0)continue;
    bad=true;restored++;
    for(int k=j;k<j+3;k++)fitted[t[k]]=points[t[k]];
   }
   if(!bad)break;
  }
  var positions=part.basis.Select((p,i)=>p+(fitted[geo.Weld[i]]-points[geo.Weld[i]])).ToArray();
  var normals=new Vector3[positions.Length];
  for(int j=0;j<tri.Length;j+=3){
   int a=tri[j],b=tri[j+1],c=tri[j+2];
   var before=Vector3.Cross(part.basis[b]-part.basis[a],part.basis[c]-part.basis[a]);
   var after=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
   if(before.sqrMagnitude<=1e-14f||after.sqrMagnitude<=1e-14f)continue;
   if(Vector3.Dot(before,after)<0){status="winding-rejected-face-"+j/3;return part;}
   var rotation=Quaternion.FromToRotation(before,after);
   normals[a]+=rotation*part.normals[a];normals[b]+=rotation*part.normals[b];normals[c]+=rotation*part.normals[c];
  }
  for(int i=0;i<normals.Length;i++)normals[i]=normals[i].sqrMagnitude>1e-10f?normals[i].normalized:part.normals[i];
  status="section-restored-faces-"+restored;
  return Part.CreateResult(part,positions,normals,part.Name+"_Section");
 }

 // Result identity depends on both selected layers and both body surfaces.
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Part>>>> coveredFits=new();

 // A mesh can be reused with different material sets. The material policy is part of the result identity.
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<string,Part>>> coveringFits=new();
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<string,Part>>> croppedDrawFits=new();
 public static Part CropCoveredDraw(Part lower,Part outer,bool[] flexible,bool[] opaque){
  if(flexible!=null&&flexible.Length!=lower.Topology.Length||
     opaque!=null&&opaque.Length!=outer.Topology.Length)return lower;
  static string Mask(bool[] slots)=>slots==null?"all":string.Concat(slots.Select(x=>x?'1':'0'));
  var fits=croppedDrawFits.GetOrCreateValue(lower).GetOrCreateValue(outer);
  string key=Mask(flexible)+"/"+Mask(opaque);
  if(fits.TryGetValue(key,out var cached))return cached;
  var cover=opaque==null||opaque.All(x=>x)?outer:
   outer.SlicePose(outer,outer.Topology.Select((tri,i)=>opaque[i]?tri:Array.Empty<int>()).ToArray(),0);
  var surface=recesses.GetValue(cover,p=>new Recess(p));
  float guard=.004f;
  float CoverAt(Vector3 p)=>surface.Touch(p,false,null,skin:true);
  bool ProtectedByCover(Vector3 p,float roof){
   float radius=new Vector2(p.x,p.z).magnitude;
   if(roof<=.025f||radius<=.025f)return false;
   var tangent=new Vector3(p.z,0,-p.x)*(guard/radius);
   var rise=Vector3.up*guard;
   return CoverAt(p+tangent)>.025f&&CoverAt(p-tangent)>.025f&&
    CoverAt(p+rise)>.025f&&CoverAt(p-rise)>.025f;
  }
  bool CoveredFromNeighborViews(Vector3 p){
   float radius=new Vector2(p.x,p.z).magnitude;
   if(radius<=.025f)return false;
   var inward=new Vector3(-p.x,0,-p.z)/radius;
   var tangent=new Vector3(inward.z,0,-inward.x);
   var middle=inward-Vector3.up*.28f;
   float reach=Math.Max(.025f,radius-CoverAt(p)+.028f);
   // An oblique ray through the edge of a cape can miss the shell even
   // when the body's radial section appears covered. Check both flanks
   // of the same local opening before removing the visible inner sheet.
   const float grazing=2.25f;
   return surface.ProjectsOver(p,middle,reach)&&
    surface.ProjectsOver(p,middle+tangent*.55f,reach)&&
    surface.ProjectsOver(p,middle-tangent*.55f,reach)&&
    surface.ProjectsOver(p,inward+tangent*grazing,reach)&&
    surface.ProjectsOver(p,inward-tangent*grazing,reach);
  }
  var footprintFaces=new HashSet<int>();
  bool HasContactFootprint(Vector3 a,Vector3 b,Vector3 c,Vector3 center){
   // A radial contact can come from a different panel than the one in view
   // through a design opening. Require opaque projected triangles across
   // the whole fragment as well as the surrounding radial contact checks.
   float radialDepth=new Vector2(center.x,center.z).magnitude-CoverAt(center);
   float allowance=Math.Clamp(radialDepth+.004f,.006f,.025f);
   float x=Math.Abs(center.x),z=Math.Abs(center.z);
   bool Proved(Vector3 direction)=>surface.CoversContactFootprint(a,b,c,(direction+Vector3.up*.28f).normalized,allowance,footprintFaces);
   return (x<.65f*z||Proved(MathF.CopySign(1,center.x)*Vector3.right))&&
    (z<.65f*x||Proved(MathF.CopySign(1,center.z)*Vector3.forward));
  }
  Recess underlayer=null;
  bool WouldRevealAnotherFold(Vector3 point){
   float radius=new Vector2(point.x,point.z).magnitude;
   if(radius<=.025f)return false;
   var inward=new Vector3(-point.x,0,-point.z)/radius;
   var tangent=new Vector3(inward.z,0,-inward.x);
   float reach=Math.Max(.025f,radius-CoverAt(point)+.028f);
   underlayer??=recesses.GetValue(lower,p=>new Recess(p));
   bool FoldBeforeCover(Vector3 direction){
    float coverDepth=surface.FirstProjection(point,direction,-.002f,reach);
    if(!float.IsFinite(coverDepth))return false;
    // Skip the source surface and coincident vertices of its own seam.
    float clothDepth=underlayer.FirstProjection(point,direction,.0012f,coverDepth);
    return clothDepth<coverDepth;
   }
   var cameraSlope=inward-Vector3.up*.28f;
   return FoldBeforeCover(inward)||FoldBeforeCover(inward+tangent*.55f)||FoldBeforeCover(inward-tangent*.55f)||
    FoldBeforeCover(cameraSlope)||FoldBeforeCover(cameraSlope+tangent*.55f)||FoldBeforeCover(cameraSlope-tangent*.55f);
  }
  var topology=new int[lower.Topology.Length][];
  var points=new List<Vector3>(lower.basis);
  var normals=new List<Vector3>(lower.normals);
  var uvs=new List<Vector2>(lower.CachedUv??lower.mesh.uv);
  var ink=new List<Vector2>(lower.CachedDetailUv??lower.mesh.uv2);
  if(uvs.Count!=points.Count||ink.Count!=points.Count)return lower;
  bool changed=false,split=false;
  int count=0,cropPaceCount=0;
  bool CanRemove(Vector3 a,Vector3 b,Vector3 c){
   if((++cropPaceCount&127)==0)SolvePacer59.PaceWorker();
   var center=(a+b+c)/3;
   float roof=CoverAt(center);
   bool pops=roof>.025f&&new Vector2(center.x,center.z).magnitude>roof+.001f;
   bool Covered(Vector3 p){
    float radius=CoverAt(p);
    if(!ProtectedByCover(p,radius))return false;
    pops|=new Vector2(p.x,p.z).magnitude>radius+.001f;
    return true;
   }
   return ProtectedByCover(center,roof)&&Covered(a)&&Covered(b)&&Covered(c)&&
    Covered((a+b)*.5f)&&Covered((b+c)*.5f)&&Covered((c+a)*.5f)&&pops&&
    CoveredFromNeighborViews(center)&&CoveredFromNeighborViews(a)&&
    CoveredFromNeighborViews(b)&&CoveredFromNeighborViews(c)&&
    !WouldRevealAnotherFold(center)&&!WouldRevealAnotherFold((a+b)*.5f)&&
    !WouldRevealAnotherFold((b+c)*.5f)&&!WouldRevealAnotherFold((c+a)*.5f)&&
    HasContactFootprint(a,b,c,center);
  }
  bool InteriorContact(Vector3 point){
   float roof=CoverAt(point);
   return roof>.025f&&new Vector2(point.x,point.z).magnitude>roof+.001f&&
    ProtectedByCover(point,roof)&&CoveredFromNeighborViews(point);
  }
  var current=lower.Topology;
  var geometric=new List<int>(points.Count);
  var pointIds=new Dictionary<(int,int,int),int>();
  int PositionId(Vector3 p){
   var key=(Mathf.RoundToInt(p.x*1e5f),Mathf.RoundToInt(p.y*1e5f),Mathf.RoundToInt(p.z*1e5f));
   if(!pointIds.TryGetValue(key,out int id))pointIds[key]=id=pointIds.Count;
   return id;
  }
  foreach(var p in points)geometric.Add(PositionId(p));
  static (int,int) Edge(int a,int b)=>a<b?(a,b):(b,a);
  (int,int) SharedEdge(int a,int b)=>Edge(geometric[a],geometric[b]);
  int Append(Vector3 p,Vector3 normal,Vector2 uv,Vector2 detail){
   int id=points.Count;
   points.Add(p);normals.Add(normal);uvs.Add(uv);ink.Add(detail);geometric.Add(PositionId(p));
   return id;
  }
  var mids=new Dictionary<(int,int),int>();
  int Mid(int a,int b){
   var key=Edge(a,b);
   if(mids.TryGetValue(key,out int id))return id;
   var normal=normals[a]+normals[b];
   return mids[key]=Append((points[a]+points[b])*.5f,
    normal.sqrMagnitude>1e-12f?normal.normalized:normals[a],(uvs[a]+uvs[b])*.5f,(ink[a]+ink[b])*.5f);
  }
  var unsplitCrop=new int[topology.Length][];
  bool removedRefined=false;
  // Continue at a mixed coverage edge only while it is still large enough
  // to resolve relative to the existing four-millimetre opening guard.
  const int firstPasses=3, maxPass=5;
  const float minEdge=.004f/8f;
  int extraEdgeBudget=Math.Max(128,lower.basis.Length/4);
  for(int pass=0;pass<=maxPass;pass++){
   var edges=new HashSet<(int,int)>();
   var survivors=new int[topology.Length][];
   for(int slot=0;slot<topology.Length;slot++){
    var triangles=current[slot];
    if(flexible!=null&&!flexible[slot]){survivors[slot]=triangles;continue;}
    var kept=new List<int>(triangles.Length);
    for(int t=0;t<triangles.Length;t+=3){
     int ia=triangles[t],ib=triangles[t+1],ic=triangles[t+2];
     var a=points[ia];var b=points[ib];var c=points[ic];
     if(CanRemove(a,b,c)){changed=true;removedRefined|=pass>0;continue;}
     kept.Add(ia);kept.Add(ib);kept.Add(ic);
     if(pass==maxPass)continue;
     if(pass>=firstPasses&&Mathf.Max((a-b).sqrMagnitude,(b-c).sqrMagnitude,(c-a).sqrMagnitude)<=minEdge*minEdge)continue;
     var center=(a+b+c)/3;
     if(!InteriorContact(center)&&!InteriorContact(a)&&!InteriorContact(b)&&!InteriorContact(c)&&
        !InteriorContact((a+b)*.5f)&&!InteriorContact((b+c)*.5f)&&!InteriorContact((c+a)*.5f))continue;
     edges.Add(SharedEdge(ia,ib));edges.Add(SharedEdge(ib,ic));edges.Add(SharedEdge(ic,ia));
    }
    survivors[slot]=kept.ToArray();
   }
   if(pass==0)unsplitCrop=survivors;
   topology=survivors;
   if(edges.Count==0)break;
   if(pass>=firstPasses){
    if(edges.Count>extraEdgeBudget)break;
    extraEdgeBudget-=edges.Count;
   }
   var next=new int[topology.Length][];
   for(int slot=0;slot<topology.Length;slot++){
    var triangles=topology[slot];var retained=new List<int>(triangles.Length);
    void Keep(int a,int b,int c){retained.Add(a);retained.Add(b);retained.Add(c);}
    for(int t=0;t<triangles.Length;t+=3){
     int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
     bool ab=edges.Contains(SharedEdge(a,b)),bc=edges.Contains(SharedEdge(b,c)),ca=edges.Contains(SharedEdge(c,a));
     if(!ab&&!bc&&!ca){Keep(a,b,c);continue;}
     if(ab&&bc&&ca){
      int d=Mid(a,b),e=Mid(b,c),f=Mid(c,a);
      Keep(a,d,f);Keep(d,b,e);Keep(f,e,c);Keep(d,e,f);
      continue;
     }
     var normal=normals[a]+normals[b]+normals[c];
     int mid=Append((points[a]+points[b]+points[c])/3,normal.sqrMagnitude>1e-12f?normal.normalized:normals[a],
      (uvs[a]+uvs[b]+uvs[c])/3,(ink[a]+ink[b]+ink[c])/3);
     void Fan(int v,int w,bool divide){
      if(!divide){Keep(v,w,mid);return;}
      int m=Mid(v,w);Keep(v,m,mid);Keep(m,w,mid);
     }
     Fan(a,b,ab);Fan(b,c,bc);Fan(c,a,ca);
    }
    next[slot]=retained.ToArray();
   }
   current=next;
  }
  split=removedRefined;
  if(!split)topology=unsplitCrop;
  count=topology.Sum(t=>t.Length);
  Part result=lower;
  if(changed&&count>0){
   if(!split)result=lower.SlicePose(lower,topology,0);
   else result=Part.CreateResult(lower,points.ToArray(),normals.ToArray(),lower.Name,uvs.ToArray(),ink.ToArray(),topology);
   result.Rename(lower.Name+"_CoveredDraw");
  }
  return fits[key]=result;
 }
 // Complete occlusion needs a closed set of actual opaque triangles. A radial
 // hit or points behind the cover can still look through an opening.
 sealed class ClosedDrawCover {
  readonly (Vector3 Normal,float Depth)[] planes;
  readonly bool singleElasticBand;
  readonly float coverTravel;
  ClosedDrawCover((Vector3,float)[] planes,bool singleElasticBand,float coverTravel){
   this.planes=planes;this.singleElasticBand=singleElasticBand;this.coverTravel=coverTravel;
  }
  static int ElasticBand(float y)=>y<=.10f?1:y>=.30f&&y<=.72f?2:y>=.84f?3:0;
  static float ElasticTravel(Vector3 p,float yScale){
   // Bound standing mode-0 motion over the installed shader's signal range.
   // Vertical strain stays within 24%; radial scale stays below 1/sqrt(.76).
   float y=p.y*yScale;
   if(y<=.10f)return 0;
   return new Vector2(.15f*new Vector2(p.x,p.z).magnitude,.24f*(y-.10f)/yScale).magnitude;
  }
  internal static ClosedDrawCover Create(Part part,float yScale){
   var vertices=part.basis;
   if(vertices.Length<4||vertices.Length>4096)return null;
   var ids=new Dictionary<Vector3,int>();
   var vertexIds=new int[vertices.Length];
   var unique=new List<Vector3>();
   for(int i=0;i<vertices.Length;i++){
    var p=vertices[i];
    if(!float.IsFinite(p.x)||!float.IsFinite(p.y)||!float.IsFinite(p.z))return null;
    if(!ids.TryGetValue(p,out int id)){ids.Add(p,id=unique.Count);unique.Add(p);}
    vertexIds[i]=id;
   }
   if(unique.Count<4)return null;
   var edges=new Dictionary<(int,int),(int Count,int Direction)>();
   var planes=new List<(Vector3 Normal,float Depth)>();
   var middle=Vector3.zero;
   foreach(var p in unique)middle+=p;
   middle/=unique.Count;
   void AddEdge(int a,int b){
    bool forward=a<b;
    var key=forward?(a,b):(b,a);
    var old=edges.GetValueOrDefault(key);
    edges[key]=(old.Count+1,old.Direction+(forward?1:-1));
   }
   int direction=0;
   foreach(var triangles in part.Topology){
    for(int i=0;i<triangles.Length;i+=3){
     int a=vertexIds[triangles[i]],b=vertexIds[triangles[i+1]],c=vertexIds[triangles[i+2]];
     if(a==b||b==c||c==a)return null;
     var normal=Vector3.Cross(unique[b]-unique[a],unique[c]-unique[a]);
     if(normal.sqrMagnitude<=1e-14f)return null;
     normal=normal.normalized;
     var signed=Vector3.Dot(normal,middle-unique[a]);
     if(MathF.Abs(signed)<.0001f)return null;
     int facing=signed<0?1:-1;
     if(direction!=0&&direction!=facing)return null;
     direction=facing;
     normal*=facing;
     planes.Add((normal,Vector3.Dot(normal,unique[a])));
     AddEdge(a,b);AddEdge(b,c);AddEdge(c,a);
    }
   }
   if(planes.Count<4||edges.Values.Any(edge=>edge.Count!=2||edge.Direction!=0))return null;
   foreach(var (normal,depth) in planes)
    foreach(var p in unique)
     if(Vector3.Dot(normal,p)-depth>.00002f)return null;
   int band=ElasticBand(unique[0].y*yScale);
   bool affine=band!=0&&unique.All(p=>ElasticBand(p.y*yScale)==band);
   return new ClosedDrawCover(planes.ToArray(),affine,unique.Max(p=>ElasticTravel(p,yScale)));
  }
  internal bool[] InteriorVertices(Vector3[] points,float yScale){
   var contained=new bool[points.Length];
   for(int i=0;i<points.Length;i++){
    var p=points[i];
    // The common affine band preserves enclosure exactly. Otherwise the
    // min clearance dominates either mesh's maximum vertex excursion.
    float margin=.020f+(singleElasticBand?0:coverTravel+ElasticTravel(p,yScale));
    contained[i]=planes.All(face=>Vector3.Dot(face.Normal,p)<face.Depth-margin);
   }
   return contained;
  }
 }
 sealed class ClosedDrawCoverCache {
  public readonly Dictionary<float,ClosedDrawCover> ByElasticSpace=new();
 }
 static readonly ConditionalWeakTable<Part,ClosedDrawCoverCache> closedDrawCovers=new();
 internal static Part HideFullyCoveredDraw(Part lower,Part outer,float yScale,Func<bool> opaqueInProduction){
  if(lower.basis.Length==0||!lower.CachedBounds.Intersects(outer.CachedBounds))return lower;
  var fits=croppedDrawFits.GetOrCreateValue(lower).GetOrCreateValue(outer);
  var key="closed/"+BitConverter.SingleToInt32Bits(yScale);
  // Opacity belongs to the material, not the mesh. A transparent use
  // of this same mesh must neither read nor populate an opaque entry.
  var byScale=closedDrawCovers.GetOrCreateValue(outer).ByElasticSpace;
  if(!byScale.TryGetValue(yScale,out var shell))byScale[yScale]=shell=ClosedDrawCover.Create(outer,yScale);
  if(shell==null||!opaqueInProduction())return lower;
  if(fits.TryGetValue(key,out var cached))return cached;
  var hidden=shell.InteriorVertices(lower.basis,yScale);
  if(!hidden.Any(value=>value))return fits[key]=lower;
  bool changed=false;
  var topology=new int[lower.Topology.Length][];
  for(int slot=0;slot<topology.Length;slot++){
   var original=lower.Topology[slot];
   var kept=new List<int>(original.Length);
   for(int i=0;i<original.Length;i+=3){
    int a=original[i],b=original[i+1],c=original[i+2];
    if(hidden[a]&&hidden[b]&&hidden[c]){changed=true;continue;}
    kept.Add(a);kept.Add(b);kept.Add(c);
   }
   topology[slot]=kept.ToArray();
  }
  if(!changed)return fits[key]=lower;
  var sliced=lower.SlicePose(lower,topology,0);
  sliced.Rename(lower.Name+"_ClosedCoverDraw");
  return fits[key]=sliced;
 }
 // Keep the visible upper surface fixed. A rigid inner panel may translate
 // under it as a unit, using the same geometric coverage test as cloth.
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Part>>> fittedInnerPanels=new();
 internal static Part FitPanelsUnderCloth(Part inner,Part cover,Part body,int[] panels){
  if(panels!=null&&panels.Length!=inner.basis.Length)return inner;
  return fittedInnerPanels.GetOrCreateValue(inner).GetOrCreateValue(cover).GetValue(body,_=>SettleInnerPanels(inner,cover,body,panels));
 }
 static Part SettleInnerPanels(Part inner,Part cover,Part body,int[] panels){
  var outer=recesses.GetValue(cover,p=>new Recess(p));
  var skin=recesses.GetValue(body,p=>new Recess(p));
  panels??=new int[inner.basis.Length];
  var positions=(Vector3[])inner.basis.Clone();bool changed=false;
  const float room=.0025f;
  float ContactAlong(Vector3 point,Vector3 inward){
   // Probe the actual receiving surface from multiple adjacent directions.
   // A seam or design opening can't be established by one ray on its edge.
   var side=new Vector3(inward.z,0,-inward.x);
   const float reach=.052f;
   float middle=outer.FirstProjection(point,inward,room,reach);
   if(!float.IsFinite(middle))return 0;
   if(!outer.ProjectsOver(point,inward+side*.38f,reach)||
      !outer.ProjectsOver(point,inward-side*.38f,reach))return 0;
   if(!outer.ProjectsOver(point,inward+Vector3.up*.22f,reach)||
      !outer.ProjectsOver(point,inward-Vector3.up*.22f,reach))return 0;
   return middle+room;
  }

  float Contact(Vector3 point,Vector3 inward){
   var side=new Vector3(inward.z,0,-inward.x);

   var xAxis=new Vector3(Math.Sign(inward.x),0,0);
   var zAxis=new Vector3(0,0,Math.Sign(inward.z));
   float extra=0;
   if(Math.Abs(inward.x)>.50f)extra=ContactAlong(point,xAxis);
   if(Math.Abs(inward.z)>.50f)extra=Math.Max(extra,ContactAlong(point,zAxis));
   if(Math.Abs(inward.x)>.50f)extra=Math.Max(extra,ContactAlong(point,(xAxis-Vector3.up*.25f).normalized));
   if(Math.Abs(inward.z)>.50f)extra=Math.Max(extra,ContactAlong(point,(zAxis-Vector3.up*.25f).normalized));
   return Math.Max(extra,Math.Max(ContactAlong(point,inward),Math.Max(ContactAlong(point,(inward+side*.55f).normalized),
    ContactAlong(point,(inward-side*.55f).normalized))));

  }
  var triangles=inner.Topology.SelectMany(t=>t).ToArray();
  var welded=GarmentTopology59.GeometryFor(inner).Weld;
  var parent=Enumerable.Range(0,panels.Length).ToArray();
  int Root(int i){
   while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}
   return i;
  }
  void Connect(int a,int b){if(panels[a]==panels[b])parent[Root(a)]=Root(b);}
  var firstAtWeld=new Dictionary<(int,int),int>();
  var pinnedWelds=new HashSet<int>();var owner=new Dictionary<int,int>();
  for(int i=0;i<welded.Length;i++){
   if(owner.TryGetValue(welded[i],out int id)&&id!=panels[i])pinnedWelds.Add(welded[i]);
   else owner[welded[i]]=panels[i];
   var key=(welded[i],panels[i]);
   if(firstAtWeld.TryGetValue(key,out int first))Connect(first,i);
   else firstAtWeld.Add(key,i);
  }
  for(int i=0;i<triangles.Length;i+=3){
   int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
   Connect(a,b);Connect(b,c);Connect(c,a);
  }

  foreach(var group in Enumerable.Range(0,panels.Length).GroupBy(Root)){
   var members=group.ToArray();
   if(members.Length<3||members.Any(i=>pinnedWelds.Contains(welded[i])))continue;
   var samples=members.Select(i=>positions[i]).Distinct().ToList();
   for(int f=0;f<triangles.Length;f+=3){
    int a=triangles[f],b=triangles[f+1],c=triangles[f+2];
    if(Root(a)!=group.Key||Root(b)!=group.Key||Root(c)!=group.Key)continue;
    samples.Add((positions[a]+positions[b]+positions[c])/3);
   }
   // Solve against the outermost witness per small spatial neighborhood.
   // The later draw-stage coverage check still visits the actual triangles.
   const float spacing=.010f;
   var witnesses=new Dictionary<(int,int,int),Vector3>();
   foreach(var point in samples){
    var cell=((int)MathF.Floor(point.x/spacing),(int)MathF.Floor(point.y/spacing),(int)MathF.Floor(point.z/spacing));
    float Radius(Vector3 v)=>v.x*v.x+v.z*v.z;
    if(!witnesses.TryGetValue(cell,out var resident)||Radius(point)>Radius(resident))witnesses[cell]=point;
   }
   samples=witnesses.Values.ToList();
   for(int refine=0;refine<4;refine++){
   var measured=samples.Select(p=>{
    var direction=new Vector3(-p.x,0,-p.z).normalized;
    return (Point:p,Direction:direction,Need:Contact(p,direction));
   }).Where(sample=>sample.Need>0).ToArray();
   if(measured.Length==0)break;
   var inward=measured.Aggregate(Vector3.zero,(sum,sample)=>sum+sample.Direction*sample.Need).normalized;
   if(inward.sqrMagnitude<=1e-6f)break;
   float requested=measured.Max(sample=>sample.Need);
   float score=measured.Sum(sample=>sample.Need*sample.Need);
   var shift=Vector3.zero;
   var tangent=new Vector3(inward.z,0,-inward.x);
   var directions=new[]{inward,(inward+tangent*.38f).normalized,(inward-tangent*.38f).normalized,
    (inward-Vector3.up*.46f).normalized,(inward-Vector3.up*.82f).normalized,-Vector3.up,
    new Vector3(Math.Sign(inward.x),0,0),new Vector3(0,0,Math.Sign(inward.z))};
   var gaps=samples.Select(p=>new Vector2(p.x,p.z).magnitude-skin.Touch(p,true,null,skin:true)).ToArray();
   foreach(var direction in directions){
    if(direction.sqrMagnitude==0)continue;
    for(int step=1;step<=9;step++){
     var offset=direction*(requested*step/9);
     bool FitsBody(Vector3 p,float old){
      float Gap(Vector3 v)=>new Vector2(v.x,v.z).magnitude-skin.Touch(v,true,null,skin:true);
      var q=p+offset;
      float clearance=Gap(q);
      if(clearance>=Math.Min(old,0)-.0015f)return true;
      var away=new Vector3(q.x,0,q.z).normalized;
      return clearance>=Math.Min(old,0)-.009f&&outer.ProjectsOver(q,away,.075f)&&
       outer.ProjectsOver(q,away+Vector3.up*.32f,.075f)&&outer.ProjectsOver(q,away-Vector3.up*.32f,.075f);
     }
     if(samples.Where((point,index)=>!FitsBody(point,gaps[index])).Any())break;
     float cost=0;
     foreach(var p in samples){
      var q=p+offset;
      float remaining=Contact(q,new Vector3(-q.x,0,-q.z).normalized);
      cost+=remaining*remaining;
     }
     if(cost>score||cost==score&&shift.sqrMagnitude<=offset.sqrMagnitude)continue;
     score=cost;shift=offset;
     if(cost<=1e-10f)break;
    }
   }
   if(shift.sqrMagnitude<=1e-10f)break;
   foreach(int index in members)positions[index]+=shift;
   for(int i=0;i<samples.Count;i++)samples[i]+=shift;
   changed=true;
   }
  }

  // A rigid support can have a continuous shoulder plate whose two ends need
  // different clearance. Move only the welded region behind actual cover.
  var geom=GarmentTopology59.GeometryFor(inner);
  var settled=new Vector3[geom.Points.Length];
  var mapped=new bool[settled.Length];
  for(int i=0;i<positions.Length;i++){
   int weld=geom.Weld[i];
   if(mapped[weld])continue;
   settled[weld]=geom.Points[weld]+positions[i]-inner.basis[i];
   mapped[weld]=true;
  }
  Vector3 CoveredMovement(Vector3 point){
   var radial=new Vector3(-point.x,0,-point.z).normalized;
   if(radial.sqrMagnitude==0)return Vector3.zero;
   var tangential=new Vector3(radial.z,0,-radial.x);
   var best=Vector3.zero;
   void Check(Vector3 direction){
    direction.Normalize();
    var coverDepth=outer.FirstProjection(point,-direction,room,.052f);
    if(float.IsFinite(coverDepth))return;
    float distance=ContactAlong(point,direction);
    if(distance<=0||best.sqrMagnitude>0&&distance*distance>=best.sqrMagnitude)return;
    var result=point+direction*distance;
    var reverse=-direction;
    if(!outer.ProjectsOver(result,reverse,.075f)||
       !outer.ProjectsOver(result,reverse+tangential*.20f,.075f)||
       !outer.ProjectsOver(result,reverse-tangential*.20f,.075f))return;
    best=direction*distance;
   }
   Check(radial);
   Check(radial-Vector3.up*.60f);
   Check(radial+tangential*.64f);
   Check(radial-tangential*.64f);
   return best;
  }

  var move=(Vector3[])settled.Clone();
  var request=new Vector3[move.Length];
  for(int pass=0;pass<3;pass++){
   for(int i=0;i<move.Length;i++)request[i]=CoveredMovement(move[i]);
   var faces=geom.Faces;
   for(int f=0;f<faces.Length;f+=3){
    int a=faces[f],b=faces[f+1],c=faces[f+2];
    if((request[a]+request[b]+request[c]).sqrMagnitude>1e-8f)continue;
    var center=(move[a]+move[b]+move[c])/3;
    var shift=CoveredMovement(center);
    if(shift.sqrMagnitude<1e-8f)continue;
    // A face can cross a broad cover even when all vertices are behind it.
    // Only move corners whose displaced point still has receiving geometry.
    var outward=-shift.normalized;
    foreach(int vertex in new[]{a,b,c})
     if(outer.ProjectsOver(move[vertex]+shift,outward,.065f))
      request[vertex]=shift;
   }
   if(!request.Any(d=>d.sqrMagnitude>1e-8f))break;
   var next=(Vector3[])move.Clone();
   for(int i=0;i<next.Length;i++)next[i]+=request[i];
   GarmentTopology59.GuardTurnovers(settled,next,faces,stablePose:move);
   if(next.SequenceEqual(move))break;
   move=next;
   changed=true;
  }

  if(RelievePanelFootprints(geom,move,outer,skin,.035f*body.CachedBounds.size.y,room))changed=true;
  var adjusted=positions.Select((p,i)=>p+(move[geom.Weld[i]]-settled[geom.Weld[i]])).ToArray();
  return changed?WithMovedSurface(inner,adjusted,inner.Name+"_InsideCover"):inner;
 }


 // An enclosed crossing can lie between all the vertices and a triangle's
 // center. Compare the actual overlapping faces before deforming their
 // shared vertices. The outer pose and all material partitions are fixed.
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Part>>> coveredPanelResiduals=new();
 internal static Part FitCoveredPanelResidual(Part installed,Part cover,Part body)=>
  coveredPanelResiduals.GetOrCreateValue(installed).GetOrCreateValue(cover).GetValue(body,_=>{
   var geometry=GarmentTopology59.GeometryFor(installed);
   var pose=(Vector3[])geometry.Points.Clone();
   var shell=recesses.GetValue(cover,p=>new Recess(p));
   var skin=recesses.GetValue(body,p=>new Recess(p));
   if(!RelievePanelFootprints(geometry,pose,shell,skin,.035f*body.CachedBounds.size.y,.0025f,preserveExposed:true))
    return installed;
   var positions=installed.basis.Select((p,i)=>p+pose[geometry.Weld[i]]-geometry.Points[geometry.Weld[i]]).ToArray();
   return WithMovedSurface(installed,positions,installed.Name+"_CoveredResidual");
  });

 static bool RelievePanelFootprints(GarmentTopology59.Geometry geom,Vector3[] pose,Recess shell,Recess skin,float maxMotion,float clearance,bool preserveExposed=false){
  var faces=geom.Faces;
  var changed=false;
  var original=(Vector3[])pose.Clone();
  foreach(var facing in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right}){
   var axis=(facing+Vector3.up*.28f).normalized;
   var right=Vector3.Cross(Vector3.up,facing);
   var up=Vector3.Cross(axis,right);
   Vector3 Project(Vector3 p)=>new(Vector3.Dot(p,right),Vector3.Dot(p,up),Vector3.Dot(p,axis));

   bool Facing(Vector3 p)=>Vector3.Dot(p,facing)>.35f*new Vector2(p.x,p.z).magnitude;
   var roof=shell.ProjectedContactFaces(Project,Facing);
   var ground=skin.ProjectedContactFaces(Project,_=>true);
   static int Cell(float value)=>(int)MathF.Floor(value/.035f);
   Dictionary<(int,int),List<int>> Index(OrderFace[] sheets){
    var lookup=new Dictionary<(int,int),List<int>>();
    for(int i=0;i<sheets.Length;i++){
     var f=sheets[i];
     if(Math.Abs(f.Scale)<1e-9f)continue;
     for(int x=Cell(f.Min.x);x<=Cell(f.Max.x);x++)for(int y=Cell(f.Min.y);y<=Cell(f.Max.y);y++){
      if(!lookup.TryGetValue((x,y),out var list))lookup.Add((x,y),list=new());
      list.Add(i);
     }
    }
    return lookup;
   }
   var index=Index(roof);
   var bodyIndex=Index(ground);
   var amounts=new float[pose.Length];
   var floor=new float[pose.Length];
   Array.Fill(floor,float.NaN);
   var nearby=new HashSet<int>();
   var footprints=new HashSet<int>();
   var onSurface=new Vector3[pose.Length];
   for(int sweep=0;sweep<2;sweep++){
    Array.Clear(amounts);
    Array.Fill(floor,float.NaN);
    for(int i=0;i<pose.Length;i++)onSurface[i]=Project(pose[i]);
    for(int f=0;f<faces.Length;f+=3){
     int a=faces[f],b=faces[f+1],c=faces[f+2];
     if(!Facing((pose[a]+pose[b]+pose[c])/3))continue;
     var triangle=new OrderFace(onSurface[a],onSurface[b],onSurface[c]);
     if(Math.Abs(triangle.Scale)<1e-9f)continue;
     nearby.Clear();
     for(int x=Cell(triangle.Min.x);x<=Cell(triangle.Max.x);x++)for(int y=Cell(triangle.Min.y);y<=Cell(triangle.Max.y);y++)
      if(index.TryGetValue((x,y),out var list))foreach(int id in list)nearby.Add(id);
     float need=0;
     foreach(var id in nearby){
      var upper=roof[id];
      if(upper.Floor>=triangle.Height||
         !upper.Overlap(triangle,out float depth,out _,out var point,out _)||depth>=-.0004f)continue;
      float front=upper.Depth(point);
      foreach(var candidate in nearby){
       var face=roof[candidate];
       if(face.Height<=front)continue;
       var w=face.Weights(point);
       if(w.x>=-1e-5f&&w.y>=-1e-5f&&w.z>=-1e-5f)front=Math.Max(front,face.Depth(point));
      }
      float exposed=triangle.Depth(point)-front;
      if(exposed>need)need=exposed;
     }
     if(need<=.0004f)continue;
     float distance=need+clearance;
     if(distance>maxMotion)continue;
     bool ClearsBody(int i){
      if(float.IsNaN(floor[i])){
       var p=onSurface[i];
       float surface=float.NegativeInfinity;
       if(bodyIndex.TryGetValue((Cell(p.x),Cell(p.y)),out var support))
        foreach(int face in support){
         var skinFace=ground[face];
         var w=skinFace.Weights(p);
         if(w.x>=0&&w.y>=0&&w.z>=0)surface=Math.Max(surface,skinFace.Depth(p));
        }
       floor[i]=p.z-surface;
      }
      // A raised armhole or free shoulder edge can miss the body. There,
      // the continuous receiving footprint sets the limit instead.
      return distance<=floor[i]-clearance&&
       Vector3.Distance(original[i],pose[i]-axis*distance)<=maxMotion;
     }
     var pa=pose[a];var pb=pose[b];var pc=pose[c];var shift=axis*distance;
     if(!ClearsBody(a)||!ClearsBody(b)||!ClearsBody(c))continue;
     // A fold grazing the body radius can still face this view.
     // A true opening has no continuous receiving footprint. Confirm both
     // sides of the view cone, before and after moving the complete face.
     if(!shell.CoversVisibleContactFootprint(pa,pb,pc,axis,distance,footprints)||
        !shell.CoversVisibleContactFootprint(pa-shift,pb-shift,pc-shift,axis,0,footprints))continue;
     var left=(axis-right*.30f).normalized;
     var rightward=(axis+right*.30f).normalized;
     if(!shell.CoversVisibleContactFootprint(pa-shift,pb-shift,pc-shift,left,0,footprints)||
        !shell.CoversVisibleContactFootprint(pa-shift,pb-shift,pc-shift,rightward,0,footprints))continue;
     amounts[a]=Math.Max(amounts[a],distance);
     amounts[b]=Math.Max(amounts[b],distance);
     amounts[c]=Math.Max(amounts[c],distance);
    }
    if(preserveExposed){
     var pin=new bool[pose.Length];
     for(int f=0;f<faces.Length;f+=3){
      int a=faces[f],b=faces[f+1],c=faces[f+2];
      if(amounts[a]<=0&&amounts[b]<=0&&amounts[c]<=0)continue;
      var pa=pose[a];var pb=pose[b];var pc=pose[c];
      // A welded vertex can participate in both a covered contact and a
      // visible rim. Leave that rim at its installed position.
      if(Facing((pa+pb+pc)/3)&&shell.CoversVisibleContactFootprint(pa,pb,pc,axis,maxMotion,footprints)&&
         shell.CoversVisibleContactFootprint(pa,pb,pc,(axis-right*.30f).normalized,maxMotion,footprints)&&
         shell.CoversVisibleContactFootprint(pa,pb,pc,(axis+right*.30f).normalized,maxMotion,footprints))continue;
      pin[a]=pin[b]=pin[c]=true;
     }
     for(int i=0;i<pin.Length;i++)if(pin[i])amounts[i]=0;

    }
    if(!amounts.Any(x=>x>0))break;
    var next=pose.Select((p,i)=>p-axis*amounts[i]).ToArray();
    GarmentTopology59.GuardTurnovers(pose,next,faces,stablePose:pose);
    if(next.SequenceEqual(pose))break;
    Array.Copy(next,pose,pose.Length);
    changed=true;
   }
  }
  return changed;
 }

 // Transport the lining only where it has overtaken its own visible cloth.
 // Pair the faces in the authored garment so a fold that is meant to show
 // never becomes a lining constraint.
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Part>> fittedLinings=new();
 internal static Part KeepLiningInside(Part source,Part fitted)=>fittedLinings.GetOrCreateValue(source).GetValue(fitted,part=>SettleLining(source,part));
 static Part SettleLining(Part source,Part fitted){
  if(ReferenceEquals(source,fitted)||source.basis.Length!=fitted.basis.Length)return fitted;
  var geometry=GarmentTopology59.GeometryFor(source);
  var surface=recesses.GetValue(source,p=>new Recess(p));
  var points=LiningPositions(source.basis,source.normals,fitted.basis,geometry,surface,CancellationToken.None);
  return points==null?fitted:Part.CreateResult(fitted,points,fitted.normals,fitted.Name+"_LiningInside");
 }
 static Vector3[] LiningPositions(Vector3[] basis,Vector3[] normals,Vector3[] fitted,
    GarmentTopology59.Geometry geometry,Recess surface,CancellationToken token){
  var original=geometry.Points;
  var poses=(Vector3[])original.Clone();var outward=new bool[original.Length];
  for(int i=0;i<geometry.Weld.Length;i++){
   int j=geometry.Weld[i];var p=basis[i];
   poses[j]=fitted[i];
   if(Vector3.Dot(new Vector3(p.x,0,p.z),normals[i])>0)outward[j]=true;
  }
  var faces=geometry.Faces;
  var constraints=new List<(int A,int B,int C,int X,int Y,int Z,Vector3 Weight,Vector3 Direction,float Gap)>();
  for(int i=0;i<faces.Length;i+=3){
   if((i&127)==0)token.ThrowIfCancellationRequested();
   int a=faces[i],b=faces[i+1],c=faces[i+2];
   if(!outward[a]||!outward[b]||!outward[c])continue;
   var center=(original[a]+original[b]+original[c])/3;
   var inward=new Vector3(-center.x,0,-center.z).normalized;
   var tangent=new Vector3(inward.z,0,-inward.x);
   foreach(var axis in new[]{inward,(inward+tangent*.48f).normalized,(inward-tangent*.48f).normalized,
       (inward-Vector3.up*.45f).normalized,(inward+Vector3.up*.30f).normalized}){
    if(!surface.ProjectOtherSheet(center,axis,a,b,c,out float gap,out var hit,out var w))continue;
    if(outward[hit.A]||outward[hit.B]||outward[hit.C])continue;
    constraints.Add((a,b,c,hit.A,hit.B,hit.C,w,axis,Math.Min(.006f,gap*.55f)));
   }
  }
  if(constraints.Count==0)return null;
  var move=(Vector3[])poses.Clone();
  for(int sweep=0;sweep<8;sweep++){
   token.ThrowIfCancellationRequested();
   bool advanced=false;
   foreach(var (a,b,c,x,y,z,w,direction,gap) in constraints){
    var exterior=(poses[a]+poses[b]+poses[c])/3;
    var lining=move[x]*w.x+move[y]*w.y+move[z]*w.z;
    float missing=gap-Vector3.Dot(lining-exterior,direction);
    if(missing<=.0001f)continue;
    var correction=direction*missing;
    move[x]+=correction;move[y]+=correction;move[z]+=correction;
    advanced=true;
   }
   if(!advanced)break;
   GarmentTopology59.GuardTurnovers(poses,move,faces,stablePose:poses);
  }
  var positions=fitted.Select((p,i)=>p+(move[geometry.Weld[i]]-poses[geometry.Weld[i]])).ToArray();
  return positions.SequenceEqual(fitted)?null:positions;
 }


  static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Part>>> placedShoulders=new(),sizedOverRigidSupport=new();

  // Fit the shoulder envelope while assembling the outer garment. A smooth
  // section field transports the original seams, lining and trim together.
  // Each section is measured through the actual two surfaces, not their boxes.
  internal static Part PlaceShoulders(Part outer,Part support,Part body,bool sizeOverRigidSupport=false)=>
   (sizeOverRigidSupport?sizedOverRigidSupport:placedShoulders).GetOrCreateValue(outer).GetOrCreateValue(support)
    .GetValue(body,_=>FitShoulderEnvelope(outer,support,body,sizeOverRigidSupport));

  static Part FitShoulderEnvelope(Part outer,Part support,Part body,bool sizeOverRigidSupport){
   const int Bands=10,Angles=24;
   var bodyBounds=body.CachedBounds;
   float length=bodyBounds.size.y;
   if(length<.05f)return outer;
   float start=bodyBounds.min.y+.46f*length;
   float end=bodyBounds.max.y+.12f*length;
   float step=(end-start)/(Bands-1);
   float width=Math.Max(bodyBounds.size.x,bodyBounds.size.z);
   float maxEase=.20f*width;
   var cover=recesses.GetValue(outer,p=>new Recess(p));
   var inner=recesses.GetValue(support,p=>new Recess(p));
   var required=new float[Bands,Angles];
   var transverse=new List<float>[Bands];var depthwise=new List<float>[Bands];
   for(int band=1;band<Bands-1;band++)for(int angle=0;angle<Angles;angle++){
    float bearing=angle*2*MathF.PI/Angles,y=start+step*band;
    var ray=new Vector3(MathF.Sin(bearing),y,MathF.Cos(bearing));
    float target=inner.Touch(ray,true,null,skin:true);
    float existing=cover.Touch(ray,true,null,skin:true);
    if(existing<=0||target<=0)continue;
    if(sizeOverRigidSupport){
     float increase=Math.Max(0,(target+.0025f-existing)/Math.Max(existing,.05f));
     if(Math.Abs(ray.x)>.80f)(transverse[band]??=new()).Add(increase);
     if(Math.Abs(ray.z)>.80f)(depthwise[band]??=new()).Add(increase);
    }
    if(target<=existing+.002f)continue;
    required[band,angle]=Math.Min(maxEase,(target-existing)*.90f);
   }

   if(sizeOverRigidSupport){
    // Choose coherent garment dimensions from the completed support. Multiple
    // intersections in a section must agree before scaling the author shape.
    // Local panel contact is resolved afterwards on the placed garment.
    float Section(List<float> observations){
     if(observations==null||observations.Count<3)return 0;
     observations.Sort();
     return Math.Min(.70f,observations[Math.Max(0,observations.Count-2)]);
    }
    float[] BroadSize(List<float>[] observations){
     var raw=observations.Select(Section).ToArray();
     var sizing=new float[Bands];
     for(int h=1;h<Bands-1;h++)
      sizing[h]=(raw[Math.Max(1,h-2)]+2*raw[Math.Max(1,h-1)]+3*raw[h]+
       2*raw[Math.Min(Bands-2,h+1)]+raw[Math.Min(Bands-2,h+2)])/9;
     return sizing;
    }
    var across=BroadSize(transverse);var depth=BroadSize(depthwise);
    if(!across.Any(x=>x>1e-5f)&&!depth.Any(x=>x>1e-5f))return outer;
    var bounds=outer.CachedBounds;
    float ChooseSize(float[] sections){
     var supported=sections.Where(s=>s>1e-5f).OrderBy(s=>s).ToArray();
     return supported.Length<2?0:supported[supported.Length*3/4];
    }
    // The fitted bulk follows one measured size. Only the binding neckline
    // and the distant free drape fade back to their authored dimensions.
    // The shoulder and its neighboring folds keep their relative curves.
    float sizeX=ChooseSize(across),sizeZ=ChooseSize(depth);
    float scaleStart=start-.19f*bounds.size.y;
    Vector3 Resize(Vector3 p){
     float band=Math.Clamp((p.y-start)/step,1,Bands-1);
     int h=Math.Min((int)band,Bands-2);
     float blend=band-h;
     float neck=Mathf.SmoothStep(0,1,Math.Clamp((bounds.max.y-p.y)/(.115f*bounds.size.y),0,1));
     float bulk=Mathf.SmoothStep(0,1,Math.Clamp((p.y-scaleStart)/(.14f*bounds.size.y),0,1));
     float x=Mathf.Lerp(Mathf.Lerp(across[h],across[h+1],blend),sizeX,bulk)*neck;
     float z=Mathf.Lerp(Mathf.Lerp(depth[h],depth[h+1],blend),sizeZ,bulk)*neck;
     return new Vector3(p.x*(1+x),p.y,p.z*(1+z));
    }
    var placed=outer.basis.Select(Resize).ToArray();
    var topology=GarmentTopology59.GeometryFor(outer);
    GarmentTopology59.GuardTurnovers(outer.basis,placed,topology.Triangles,stablePose:outer.basis);
    var sized=placed.SequenceEqual(outer.basis)?outer:WithMovedSurface(outer,placed,outer.Name+"_SupportSize");
    var envelope=recesses.GetValue(sized,p=>new Recess(p));
    var skin=recesses.GetValue(body,p=>new Recess(p));
    float shoulderDepth=.17f*bounds.size.y;
    float firstShoulder=bounds.max.y-1.3f*shoulderDepth;
    float clearance=.0025f;
    var observed=new float[Angles];
    for(int angle=0;angle<Angles;angle++){
     float bearing=angle*2*MathF.PI/Angles;
     var direction=new Vector3(MathF.Sin(bearing),0,MathF.Cos(bearing));
     // An outer cloth section must already be present at this bearing.
     // Find an earlier section with the right width to rest on the panel.
     for(int h=1;h<=5;h++){
      float y=firstShoulder+shoulderDepth*h/5;
      var ray=direction+Vector3.up*y;
      float armor=inner.Touch(ray,true,null,skin:true);
      float fabric=envelope.Touch(ray,true,null,skin:true);
      if(fabric<=.025f||armor<=fabric+clearance)continue;
      for(int advance=1;advance<=5;advance++){
       float lift=shoulderDepth*advance/5;
       float available=envelope.Touch(ray-Vector3.up*lift,true,null,skin:true);
       if(available<armor+clearance)continue;
       observed[angle]=Math.Max(observed[angle],lift);
       break;
      }
     }
    }
    var liftByBearing=new float[Angles];
    for(int a=0;a<Angles;a++){
     float left=observed[(a+Angles-1)%Angles],right=observed[(a+1)%Angles];
     liftByBearing[a]=(left+2*observed[a]+right)*.25f;
    }
    if(!liftByBearing.Any(lift=>lift>1e-5f))return sized;
    var lifted=new Vector3[placed.Length];
    for(int i=0;i<placed.Length;i++){
     var p=placed[i];
     var horizontal=new Vector3(p.x,0,p.z);
     float radius=horizontal.magnitude,delta=0;
     if(radius>.025f&&p.y>firstShoulder-shoulderDepth){
      float ang=MathF.Atan2(p.x,p.z)*Angles/(2*MathF.PI);
      if(ang<0)ang+=Angles;
      int a=(int)ang%Angles;
      float t=Mathf.SmoothStep(0,1,ang-(int)ang);
      float requested=Mathf.Lerp(liftByBearing[a],liftByBearing[(a+1)%Angles],t);
      // The ring next to the body stays on its authored attachment.
      // Move the outer shoulder before the later contact correction.
      float bodyRadius=skin.Touch(p,true,null,skin:true);
      float shoulder=Mathf.SmoothStep(0,1,Math.Clamp((radius-bodyRadius-.16f*shoulderDepth)/shoulderDepth,0,1));
      float blendIn=Mathf.SmoothStep(0,1,Math.Clamp((p.y-firstShoulder+shoulderDepth)/(1.4f*shoulderDepth),0,1));
      float blendOut=Mathf.SmoothStep(0,1,Math.Clamp((bounds.max.y-p.y)/(.33f*shoulderDepth),0,1));
      delta=requested*shoulder*blendIn*blendOut;
     }
     lifted[i]=p+Vector3.up*delta;
    }
    GarmentTopology59.GuardTurnovers(placed,lifted,topology.Triangles,stablePose:placed);
    var draped=lifted.SequenceEqual(placed)?sized:WithMovedSurface(sized,lifted,sized.Name+"_PlacedShoulder");
    return PlacePanelSections(draped,support,body);
   }
   var ease=new float[Bands,Angles];
   for(int band=1;band<Bands-1;band++)for(int angle=0;angle<Angles;angle++){
    // Blend neighboring sections to avoid sculpting every individual panel
    // into the surface. An isolated sample has only a limited influence.
    float broad=0;
    for(int h=-1;h<=1;h++)for(int a=-2;a<=2;a++){
     float weight=(2-Math.Abs(h))*(3-Math.Abs(a))/36f;
     broad+=required[band+h,(angle+a+Angles)%Angles]*weight;
    }
    ease[band,angle]=Math.Max(broad,Math.Min(required[band,angle],broad*1.6f));
   }
   if(!ease.Cast<float>().Any(x=>x>1e-5f))return outer;
   float Smooth(float t)=>t*t*(3-2*t);
   Vector3 Position(Vector3 p){
    if(p.y<=start||p.y>=end)return p;
    var radial=new Vector3(p.x,0,p.z);
    float radius=radial.magnitude;if(radius<=.001f)return p;
    float y=(p.y-start)/step,angle=MathF.Atan2(p.x,p.z)*Angles/(2*MathF.PI);
    if(angle<0)angle+=Angles;
    int h=Math.Min((int)y,Bands-2),a=(int)angle%Angles,next=(a+1)%Angles;
    float u=Smooth(angle-(int)angle),v=Smooth(y-h);
    float delta=Mathf.Lerp(Mathf.Lerp(ease[h,a],ease[h,next],u),
                          Mathf.Lerp(ease[h+1,a],ease[h+1,next],u),v);
    // Scale interior points smoothly too, preserving neckline and lining depth.
    return p+radial*(delta/Math.Max(radius,.32f*width));
   }
   var positions=outer.basis.Select(Position).ToArray();
   if(positions.SequenceEqual(outer.basis))return outer;
   var geom=GarmentTopology59.GeometryFor(outer);
   GarmentTopology59.GuardTurnovers(outer.basis,positions,geom.Triangles,stablePose:outer.basis);
   if(positions.SequenceEqual(outer.basis))return outer;
   return WithMovedSurface(outer,positions,outer.Name+"_ShoulderPlacement");
  }

  static Part PlacePanelSections(Part outer,Part panel,Part body){
   // Finish sizing against the assembled panels before the local fit
   // checks individual contacts. Each section moves as a continuous band.
   const int Sectors=48;
   var bounds=outer.CachedBounds;
   float garmentHeight=bounds.size.y;
   float low=bounds.min.y+.32f*garmentHeight;
   float high=bounds.max.y-.12f*garmentHeight;
   const int Bands=13;
   float step=(high-low)/(Bands-1);
   if(step<=1e-5f)return outer;
   var cover=recesses.GetValue(outer,p=>new Recess(p));
   var support=recesses.GetValue(panel,p=>new Recess(p));
   var skin=recesses.GetValue(body,p=>new Recess(p));
   var hit=new float[Bands,Sectors];
   for(int band=1;band<Bands-1;band++){
    float y=low+step*band;
    for(int angle=0;angle<Sectors;angle++){
     float theta=angle*MathF.Tau/Sectors;
     var ray=new Vector3(MathF.Sin(theta),y,MathF.Cos(theta));
     float cloth=cover.Touch(ray,true,null,skin:true);
     if(cloth<=.025f)continue;
     float backing=support.Touch(ray,true,null,skin:true);
     if(backing<=cloth+.004f)continue;
     hit[band,angle]=Math.Min(backing+.004f-cloth,.12f*garmentHeight);
    }
   }
   if(!hit.Cast<float>().Any(n=>n>0))return outer;
   var ease=new float[Bands,Sectors];
   for(int band=1;band<Bands-1;band++)for(int angle=0;angle<Sectors;angle++){
    if(hit[band,angle]<=0)continue;
    float average=0;
    int supportCount=0;
    for(int row=-1;row<=1;row++)for(int adjacent=-1;adjacent<=1;adjacent++){
     float value=hit[band+row,(angle+adjacent+Sectors)%Sectors];
     if(value<=0)continue;
     supportCount++;
     average+=value;
    }
    if(supportCount>=4)ease[band,angle]=Math.Min(hit[band,angle],average/supportCount);
   }
   var fitted=new Vector3[outer.basis.Length];
   for(int i=0;i<outer.basis.Length;i++){
    var p=outer.basis[i];
    fitted[i]=p;
    if(p.y<=low||p.y>=high)continue;
    var radial=new Vector3(p.x,0,p.z);
    float radius=radial.magnitude;
    if(radius<=.025f)continue;
    float angle=MathF.Atan2(p.x,p.z)*Sectors/MathF.Tau;
    if(angle<0)angle+=Sectors;
    int sector=(int)angle%Sectors,next=(sector+1)%Sectors;
    float u=Mathf.SmoothStep(0,1,angle-(int)angle);
    float y=(p.y-low)/step;
    int band=Math.Min((int)y,Bands-2);
    float v=Mathf.SmoothStep(0,1,y-band);
    float travel=Mathf.Lerp(Mathf.Lerp(ease[band,sector],ease[band,next],u),Mathf.Lerp(ease[band+1,sector],ease[band+1,next],u),v);
    if(travel<=1e-6f)continue;
    float bodyRadius=skin.Touch(p,true,null,skin:true);
    float drape=Mathf.SmoothStep(0,1,Math.Clamp((radius-bodyRadius)/(.06f*garmentHeight),0,1));
    fitted[i]+=radial*(travel*drape/radius);
   }
   if(fitted.SequenceEqual(outer.basis))return outer;
   var topology=GarmentTopology59.GeometryFor(outer);
   GarmentTopology59.GuardTurnovers(outer.basis,fitted,topology.Triangles,stablePose:outer.basis);
   return fitted.SequenceEqual(outer.basis)?outer:WithMovedSurface(outer,fitted,outer.Name+"_PanelSection");
  }

  static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<string,Part>>>> rigidFootprintFits=new();

  internal static Part ResolveRigidFootprints(Part cloth,Part rigid,Part skin,bool[] flexible){
   var bySlots=rigidFootprintFits.GetOrCreateValue(cloth).GetOrCreateValue(rigid).GetOrCreateValue(skin);
   string key=flexible==null?"cloth":string.Concat(flexible.Select(v=>v?'1':'0'));
   if(!bySlots.TryGetValue(key,out var fit))
    bySlots[key]=fit=ConstrainRigidFootprints(cloth,rigid,skin,flexible);
   return fit;
  }

  static Part ConstrainRigidFootprints(Part cloth,Part rigid,Part skin,bool[] flexible){
   const float reach=.026f,skinGap=.0025f,limit=.032f;
   if(flexible!=null&&flexible.Length!=cloth.Topology.Length)return cloth;
   var shell=recesses.GetValue(rigid,p=>new Recess(p));
   var floor=recesses.GetValue(skin,p=>new Recess(p));
   var geo=GarmentTopology59.GeometryFor(cloth);
   var points=geo.Points;
   var fitted=(Vector3[])points.Clone();
   var pinned=new bool[points.Length];
   if(flexible!=null)for(int s=0;s<flexible.Length;s++)if(!flexible[s])
    foreach(int v in cloth.Topology[s])pinned[geo.Weld[v]]=true;

   // Prove which corners can support the constraint independently. A cloth
   // face across a true opening can have both constrained and free corners.
   float Available(int i,Vector3 normal){
    if(pinned[i])return 0;
    var p=fitted[i];
    float hit=shell.FirstProjection(p+normal*reach,-normal,0,2*reach);
    if(!float.IsFinite(hit))return 0;
    float budget=limit-(p-points[i]).magnitude;
    bool OutsideBody(Vector3 v){
     float floorRadius=floor.Touch(v,true,null,skin:true);
     return floorRadius<=.025f||new Vector2(v.x,v.z).magnitude>=floorRadius+skinGap;
    }
    if(!OutsideBody(p)||budget<=0)return 0;
    if(OutsideBody(p-normal*budget)&&OutsideBody(p-normal*(budget*.5f)))return budget;
    float lo=0,hi=budget;
    for(int j=0;j<8;j++){
     float mid=(lo+hi)*.5f;
     if(OutsideBody(p-normal*mid)&&OutsideBody(p-normal*(mid*.5f)))lo=mid;else hi=mid;
    }
    return lo;
   }

   var triangles=geo.Triangles;
   var scratch=new HashSet<int>();
   var constraints=new (Vector3 Weights,Vector3 Normal,float Depth)[3];
   Vector3 Pose(int i){int w=geo.Weld[i];return cloth.basis[i]+(fitted[w]-points[w]);}
   for(int sweep=0;sweep<4;sweep++){
    bool changed=false;
    for(int at=0;at<triangles.Length;at+=3){
     int ai=triangles[at],bi=triangles[at+1],ci=triangles[at+2];
     int a=geo.Weld[ai],b=geo.Weld[bi],c=geo.Weld[ci];
     if(a==b||b==c||c==a||pinned[a]&&pinned[b]&&pinned[c])continue;
     var beforeA=Pose(ai);var beforeB=Pose(bi);var beforeC=Pose(ci);
     Array.Clear(constraints);
     shell.FootprintPressure(beforeA,beforeB,beforeC,reach,scratch,out _,rigidContact:(weights,normal,depth)=>{
      int corner=weights.x>=Math.Max(weights.y,weights.z)?0:weights.y>=weights.z?1:2;
      var old=constraints[corner];
      if(depth>old.Depth)constraints[corner]=(weights,normal,depth);
     });
     // The contacts near different edges impose independent constraints.
     // Satisfying only the deepest point can leave another edge on top.
     foreach(var (originalWeights,normal,depth) in constraints){
      if(depth<=0)continue;
      var applied=originalWeights.x*(Pose(ai)-beforeA)+originalWeights.y*(Pose(bi)-beforeB)+originalWeights.z*(Pose(ci)-beforeC);
      float remaining=depth+Vector3.Dot(applied,normal);
      if(remaining<=1e-5f)continue;
      var allowed=new Vector3(Available(a,normal),Available(b,normal),Available(c,normal));
      var weights=originalWeights;
      if(allowed.x<1e-5f)weights.x=0;if(allowed.y<1e-5f)weights.y=0;if(allowed.z<1e-5f)weights.z=0;
      float norm=weights.sqrMagnitude;
      if(norm<1e-7f)continue;
      var step=Vector3.Min(weights*(remaining/norm),allowed);
      if(step.sqrMagnitude<1e-10f)continue;
      fitted[a]-=normal*step.x;fitted[b]-=normal*step.y;fitted[c]-=normal*step.z;
      changed=true;
     }
    }
    if(!changed)break;
    GarmentTopology59.GuardTurnovers(points,fitted,geo.Faces,stablePose:points,iterations:16);
   }
   if(fitted.SequenceEqual(points))return cloth;
   for(int at=0;at<triangles.Length;at+=3){
    int a=triangles[at],b=triangles[at+1],c=triangles[at+2];
    var authored=Vector3.Cross(cloth.basis[b]-cloth.basis[a],cloth.basis[c]-cloth.basis[a]);
    var after=Vector3.Cross(Pose(b)-Pose(a),Pose(c)-Pose(a));
    if(Vector3.Dot(authored,after)<0)return cloth;
   }
   return WithMovedSurface(cloth,cloth.basis.Select((_,i)=>Pose(i)).ToArray(),cloth.Name+"_RigidOverlap");
  }

  static Part WithMovedSurface(Part source,Vector3[] positions,string name){
   var normals=MovedNormals(source.basis,source.normals,positions,GarmentTopology59.GeometryFor(source).Triangles,default);
   return Part.CreateResult(source,positions,normals,name);
  }
  static Vector3[] MovedNormals(Vector3[] basis,Vector3[] sourceNormals,Vector3[] positions,int[] triangles,CancellationToken token){
   var normals=new Vector3[positions.Length];
   for(int i=0;i<triangles.Length;i+=3){
    if((i&255)==0)token.ThrowIfCancellationRequested();
    if((i&1535)==0)SolvePacer59.PaceWorker(token);
    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
    var old=Vector3.Cross(basis[b]-basis[a],basis[c]-basis[a]);
    var current=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
    if(old.sqrMagnitude<=1e-14f||current.sqrMagnitude<=1e-14f)continue;
    var rotate=Quaternion.FromToRotation(old,current);
    normals[a]+=rotate*sourceNormals[a];normals[b]+=rotate*sourceNormals[b];normals[c]+=rotate*sourceNormals[c];
   }
   for(int i=0;i<positions.Length;i++)
    normals[i]=normals[i].sqrMagnitude>1e-10f?normals[i].normalized:sourceNormals[i];
   return normals;
  }

 public static Part FitCoveringLayer(Part outer,Part inner,bool[] flexible,bool rigidSupport=false){
  if(flexible!=null&&flexible.Length!=outer.Topology.Length)return outer;
  var entries=coveringFits.GetOrCreateValue(outer).GetOrCreateValue(inner);
  var key=(rigidSupport?"rigid:":"cloth:")+(flexible==null?"all":string.Concat(flexible.Select(canMove=>canMove?'1':'0')));
  if(!entries.TryGetValue(key,out var result)){
   var supports=new[]{inner};
   var trial=rigidSupport?outer:ShareSections(outer,supports,null,true,out _,flexibleSlots:flexible);
   // The outer fabric yields to finished rigid geometry over its real
   // footprint. Preserve the fabric's open edges and the solved armor.
   float travel=rigidSupport?Math.Max(.006f,.060f*outer.CachedBounds.size.y):float.PositiveInfinity;
   var radial=SettleOuter(trial,outer,supports,flexible,
    exactResidual:rigidSupport,rigidEnvelope:rigidSupport,localTravel:travel);
   // Commit the physical fit first. Projected residuals are measured on
   // that surface and cannot compete with its original vertex advances.
   entries[key]=result=rigidSupport?
    SettleOuter(radial,outer,supports,flexible,exactResidual:true,rigidEnvelope:true,localTravel:travel,projectedResidual:true):
    radial;
  }
  return result;
 }
  static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<string,Part>>> bodySurfaceFits=new();
  static readonly ConditionalWeakTable<Part,object> linedBodySurfaces=new();
  static readonly object bodyLiningMarker=new();
  static void MarkBodyLining(Part part)=>linedBodySurfaces.GetValue(part,_=>bodyLiningMarker);
  public static Part FitBodySurface(Part garment,Part skin,bool[] flexible){
   if(skin==null||!garment.CachedBounds.Intersects(skin.CachedBounds)||
      flexible!=null&&flexible.Length!=garment.Topology.Length)return garment;
   string key=flexible==null?"cloth":string.Concat(flexible.Select(canMove=>canMove?'1':'0'));
   lock(bodySurfaceSync){
    if(bodySurfaceFits.TryGetValue(garment,out var skins)&&skins.TryGetValue(skin,out var existingFits)&&
       existingFits.TryGetValue(key,out var cached))return cached;
   }
   // Evaluate actual triangle overlap, holding free edges and rigid panels.
   var placed=SettleOuter(garment,garment,new[]{skin},flexible,exactResidual:true);
   var result=ReferenceEquals(garment,placed)?garment:KeepLiningInside(garment,placed);
   if(!ReferenceEquals(placed,result))MarkBodyLining(result);
   lock(bodySurfaceSync){
    var fits=bodySurfaceFits.GetOrCreateValue(garment).GetOrCreateValue(skin);
    if(fits.TryGetValue(key,out var winner))return winner;
    fits[key]=result;
   }
   return result;
  }
 // Fit a flexible attachment only after the rigid garment beneath it is settled.
 // Measure clearance through the actual overlapping angular sections.
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<string,Part>>> attachmentFits=new();
 // A Wear preparation owns the exact two parts. Only copied numbers or
 // the read-only welded geometry enter the worker, never Part or Mesh.
 internal sealed class StrapInput {
  internal readonly Vector3[] Basis,Normals,SupportBasis;
  internal readonly int[] Triangles,SupportTriangles;
  internal readonly int[][] Topology;
  internal readonly GarmentTopology59.Geometry KnownStrap,KnownSupport;
  internal readonly Bounds Bounds;
  internal readonly bool[] Flexible;
  internal readonly CapturedStrap Outer;
  internal readonly CapturedSupport Inner;
  internal StrapInput(Part strap,Part support,bool[] flexible){
   GarmentTopology59.TryGetGeometry(strap,out KnownStrap);
   GarmentTopology59.TryGetGeometry(support,out KnownSupport);
   Outer=capturedStraps.GetValue(strap,p=>new CapturedStrap(p,KnownStrap));
   Inner=capturedSupports.GetValue(support,p=>new CapturedSupport(p,KnownSupport));
   Basis=Outer.Basis;Normals=Outer.Normals;Topology=Outer.Topology;Triangles=Outer.Triangles;
   SupportBasis=Inner.Basis;SupportTriangles=Inner.Triangles;
   Bounds=strap.CachedBounds;Flexible=(bool[])flexible?.Clone();
  }
 }
 internal sealed partial class StrapSolution : ClothingCache.IFitInstallData {
  readonly GarmentTopology59.Geometry clothGeometry,supportGeometry;
  readonly Recess clothIndex,supportIndex;
  readonly Vector3[] positions,normals;
  internal StrapSolution(StrapInput input,CancellationToken token){
   token.ThrowIfCancellationRequested();
   clothGeometry=input.KnownStrap??new GarmentTopology59.Geometry(input.Basis,input.Triangles);
   clothIndex=new Recess(clothGeometry,token);
   supportGeometry=input.KnownSupport??new GarmentTopology59.Geometry(input.SupportBasis,input.SupportTriangles);
   supportIndex=new Recess(supportGeometry,token);
   positions=SolveStrapPositions(input.Basis,input.Topology,input.Bounds,clothGeometry,clothIndex,
    new[]{supportIndex},input.Flexible,false,token);
   if(positions!=null)normals=MovedNormals(input.Basis,input.Normals,positions,clothGeometry.Triangles,token);
   token.ThrowIfCancellationRequested();
  }
  internal Part Install(Part strap,Part support,bool[] flexible){
   var entries=attachmentFits.GetOrCreateValue(strap).GetOrCreateValue(support);
   var key=StrapMaterialKey(flexible);
   if(entries.TryGetValue(key,out var existing))return existing;
   var result=positions==null?strap:Part.CreateResult(strap,positions,normals,strap.Name+"_OverRigidSupport");
   // The worker is done. Transfer its complete indices to the owner for later
   // lining/projection queries. Existing owner indices win.
   if(clothGeometry!=null){
    GarmentTopology59.InstallGeometry(strap,clothGeometry);
    GarmentTopology59.InstallGeometry(support,supportGeometry);
    recesses.GetValue(strap,_=>clothIndex);
    recesses.GetValue(support,_=>supportIndex);
   }
   entries[key]=result;
   return result;
  }
 }
 internal static StrapInput CaptureStrapInput(Part strap,Part support,bool[] flexible)=>new(strap,support,flexible);
 internal static StrapSolution SolveStrap(StrapInput input,CancellationToken token)=>new(input,token);
 internal static Part InstallStrap(Part strap,Part support,bool[] flexible,StrapSolution solved)=>solved.Install(strap,support,flexible);
 static string StrapMaterialKey(bool[] flexible)=>flexible==null?"cloth":string.Concat(flexible.Select(v=>v?'1':'0'));
 internal static bool TryGetStrap(Part strap,Part support,bool[] flexible,out Part result){
  result=strap;
  if(flexible!=null&&flexible.Length!=strap.Topology.Length)return true;
  return attachmentFits.TryGetValue(strap,out var bySupport)&&bySupport.TryGetValue(support,out var entries)&&
   entries.TryGetValue(StrapMaterialKey(flexible),out result);
 }
 public static Part FitExternalStrap(Part strap,Part support,bool[] flexible,bool retainFreeEdges=false){
  if(flexible!=null&&flexible.Length!=strap.Topology.Length)return strap;
  var variants=attachmentFits.GetOrCreateValue(strap).GetOrCreateValue(support);
  var materials=StrapMaterialKey(flexible);
  string key=retainFreeEdges?"edge:"+materials:materials;
  if(!variants.TryGetValue(key,out var result)){
   if(!retainFreeEdges&&StrapDiskLayout){
    // Even a first draw without a Wear subscriber must be able to use a menu record.
    string exact=OwnerStrapKey(strap,support,flexible);
    var hit=ReadStrapRecord(exact,strap.basis.Length,ClothingFitCache59.Store,out _,useResident:true);
    if(hit!=null)return hit.Install(strap,support,flexible);
   }
   variants[key]=result=FitStrapSurfaces(strap,new[]{support},flexible,retainFreeEdges);
  }
  return result;
 }
 public static Part FitAttachmentSupport(Part attachment,IReadOnlyList<Part> supports,bool[] flexible){
  if(supports.Count==0||flexible!=null&&flexible.Length!=attachment.Topology.Length)return attachment;
  return supports.Count==1?FitExternalStrap(attachment,supports[0],flexible,true):FitStrapSurfaces(attachment,supports,flexible,true);
 }
 static Part FitStrapSurfaces(Part strap,IReadOnlyList<Part> supports,bool[] flexible,bool retainFreeEdges){
  var geometry=GarmentTopology59.GeometryFor(strap);
  var attached=recesses.GetValue(strap,p=>new Recess(p));
  var supportEnvelope=supports.Select(part=>recesses.GetValue(part,p=>new Recess(p))).ToArray();
  var positions=SolveStrapPositions(strap.basis,strap.Topology,strap.CachedBounds,geometry,attached,supportEnvelope,flexible,retainFreeEdges,default);
  return positions==null?strap:WithMovedSurface(strap,positions,strap.Name+"_OverRigidSupport");
 }
 static Vector3[] SolveStrapPositions(Vector3[] basis,int[][] topology,Bounds bounds,GarmentTopology59.Geometry geometry,
   Recess attached,Recess[] supportEnvelope,bool[] flexible,bool retainFreeEdges,CancellationToken token){
  const int Sections=48;
  const float bandSize=.024f,clearance=.0025f;
  float first=bounds.min.y-bandSize;
  int bands=(int)MathF.Ceiling(bounds.size.y/bandSize)+3;
  var required=new float[bands,Sections];
  var contact=new float[geometry.Points.Length];
  var fixedMaterial=new bool[contact.Length];
  if(flexible!=null)for(int slot=0;slot<flexible.Length;slot++)
   if(!flexible[slot])foreach(int vertex in topology[slot])fixedMaterial[geometry.Weld[vertex]]=true;

  int Wrap(int section)=>(section+Sections)%Sections;
  (float Row,float Angle) Coordinates(Vector3 p){
   float angle=MathF.Atan2(p.x,p.z)*Sections/(2*MathF.PI);
   if(angle<0)angle+=Sections;
   return (Math.Clamp((p.y-first)/bandSize,0,bands-2),angle>=Sections?0:angle);
  }
  for(int i=0;i<geometry.Points.Length;i++){
   if((i&255)==0)token.ThrowIfCancellationRequested();
   if(fixedMaterial[i])continue;
   var p=geometry.Points[i];
   float cloth=attached.Touch(p,true,null,skin:true);
   if(cloth<=0)continue;
   float surface=0;
   foreach(var support in supportEnvelope)
    surface=Math.Max(surface,support.Touch(p,true,null,skin:true));
   if(surface<=0||surface+clearance<=cloth)continue;
   float depth=surface+clearance-cloth;
   contact[i]=depth;
   var (row,angle)=Coordinates(p);
   int h=(int)row,a=(int)angle;
   required[h,a]=Math.Max(required[h,a],depth);
   required[h,Wrap(a+1)]=Math.Max(required[h,Wrap(a+1)],depth);
   required[h+1,a]=Math.Max(required[h+1,a],depth);
   required[h+1,Wrap(a+1)]=Math.Max(required[h+1,Wrap(a+1)],depth);
  }
  if(!contact.Any(depth=>depth>1e-6f))return null;

  // Spread the actual contact only over adjacent sections. Use the same
  // outward displacement for both sheets on a ray to keep stitched edges
  // and lining coherent without moving the entire front or back of the bag.
  var ease=(float[,])required.Clone();
  for(int h=1;h<bands-1;h++)for(int a=0;a<Sections;a++){
   ease[h,a]=Math.Max(required[h,a],.42f*Math.Max(
    Math.Max(required[h-1,a],required[h+1,a]),
    Math.Max(required[h,Wrap(a-1)],required[h,Wrap(a+1)])));
  }
  float Smooth(float x)=>x*x*(3-2*x);
  float[] edgeTravel=null;
  if(retainFreeEdges){
   // Coarse pressure can pull an unsupported rim sideways when viewed
   // obliquely. Keep that rim in its committed shape and ease across the
   // adjacent fabric. Direct contact retains its own measured clearance.
   const float transition=2*bandSize;
   edgeTravel=geometry.Boundary.Select(onEdge=>onEdge?0:transition).ToArray();
   for(int pass=0;pass<12;pass++){
    bool changed=false;
    foreach(var e in geometry.Edges){
     float a=edgeTravel[e.A],b=edgeTravel[e.B];
     if(a+e.Length<b){edgeTravel[e.B]=a+e.Length;changed=true;}
     if(b+e.Length<a){edgeTravel[e.A]=b+e.Length;changed=true;}
    }
    if(!changed)break;
   }
   for(int i=0;i<edgeTravel.Length;i++)edgeTravel[i]=Smooth(edgeTravel[i]/transition);
  }
  var fitted=(Vector3[])geometry.Points.Clone();
  for(int i=0;i<fitted.Length;i++){
   if((i&255)==0)token.ThrowIfCancellationRequested();
   if(fixedMaterial[i])continue;
   var p=fitted[i];
   var (row,angle)=Coordinates(p);
   int h=(int)row,a=(int)angle,next=Wrap(a+1);
   float u=Smooth(angle-a),v=Smooth(row-h);
   float depth=Mathf.Lerp(Mathf.Lerp(ease[h,a],ease[h,next],u),
                          Mathf.Lerp(ease[h+1,a],ease[h+1,next],u),v);
   if(edgeTravel!=null)depth=Mathf.Lerp(contact[i],Math.Max(depth,contact[i]),edgeTravel[i]);
   var radial=new Vector3(p.x,0,p.z);
   fitted[i]=p+radial.normalized*depth;
  }
  if(edgeTravel!=null)GarmentTopology59.GuardTurnovers(geometry.Points,fitted,geometry.Faces,stablePose:geometry.Points);

  // This field keeps both chart coordinates (height and angle), and adds
  // the same nonnegative radius offset to every movable layer on the ray.
  // A rest-normal test would mistake steep but ordered contact for a
  // flipped chart and pull points through the support after fitting.
  var positions=Enumerable.Range(0,basis.Length).Select(i=>{
   int shared=geometry.Weld[i];
   return basis[i]+fitted[shared]-geometry.Points[shared];
  }).ToArray();
  return positions.SequenceEqual(basis)?null:positions;
 }


 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<string,Part>>> residualCovers=new();
 public static Part FitResidualCover(Part fittedOuter,Part authoredOuter,Part settledInner,bool[] flexible,bool rigidEnvelope=false){
  var entries=residualCovers.GetOrCreateValue(fittedOuter).GetOrCreateValue(settledInner);
  string key=flexible==null?"cloth":string.Concat(flexible.Select(canMove=>canMove?'1':'0'));
  if(rigidEnvelope)key="rigid/"+key;
  if(!entries.TryGetValue(key,out var result))
   entries[key]=result=SettleOuter(fittedOuter,authoredOuter,new[]{settledInner},flexible,exactResidual:true,rigidEnvelope:rigidEnvelope);
  return result;
 }
 static Part SettleCoveredInner(Part inner,Part outer,Part body,Part completeBody,bool[] flexibleSlots,Part source){
  if(flexibleSlots!=null&&flexibleSlots.Length!=inner.Topology.Length)return inner;
  var geometry=GarmentTopology59.GeometryFor(inner);
  var points=geometry.Points;
  var receiving=recesses.GetValue(outer,p=>new Recess(p));
  var floor=recesses.GetValue(body,p=>new Recess(p));
  var complete=recesses.GetValue(completeBody,p=>new Recess(p));
  const float nominalTravel=.041f,longitudinalStep=.004f,gap=.0025f;
  float shapeTravel=Math.Max(nominalTravel,.13f*inner.CachedBounds.size.y);
  var pinned=new bool[points.Length];
  if(flexibleSlots!=null)for(int slot=0;slot<flexibleSlots.Length;slot++)if(!flexibleSlots[slot])
   foreach(int vertex in inner.Topology[slot])pinned[geometry.Weld[vertex]]=true;
  var correction=new Vector3[points.Length];
  var allowed=new bool[points.Length];
  float Radius(Vector3 p)=>new Vector2(p.x,p.z).magnitude;
  float OuterRadius(Vector3 p)=>receiving.Touch(p,false,null,skin:true);
  var restPoints=new Vector3[points.Length];
  for(int i=0;i<geometry.Weld.Length;i++)restPoints[geometry.Weld[i]]=source.basis[i];
  var authoredFold=recesses.GetValue(source,asset=>new Recess(asset));
  var mayLoseFoldOrder=new bool[points.Length];
  Vector3 ConstrainUncovered(int i,Vector3 current,Vector3 next){
   return mayLoseFoldOrder[i]?PreserveUncoveredFoldOrder(authoredFold,restPoints[i],current,next):next;
  }
  float Skin(Vector3 p){
   float value=floor.Touch(p,false,null,skin:true);
   return value>.025f?value:complete.Touch(p,false,null,skin:true);
  }
  bool HasCover(Vector3 p,float r){
   float shell=OuterRadius(p);
   if(shell<=.025f)return false;
   if(r<shell)return shell-r<shapeTravel;
   if(r-shell<1.5f*nominalTravel)return true;
   // A projecting pleat can miss a fixed-distance narrow phase even though
   // the two pieces share a continuous cover. Use real space above the body
   // to admit it, while the topology guard and cloth budget bound travel.
   float skin=Skin(p);
   return skin+gap<shell&&r-shell+gap<=shapeTravel;
  }
  Vector3 Target(Vector3 p){
   float r=Radius(p);
   if(!HasCover(p,r))return Vector3.zero;
   float shell=OuterRadius(p);
   float initial=r-shell+gap;
   if(initial<=1e-5f)return Vector3.zero;
   float travel=initial>nominalTravel?Math.Min(shapeTravel,initial):nominalTravel;
   var radial=new Vector3(p.x,0,p.z).normalized;
   var best=Vector3.zero;
   float cost=initial*3;
   for(int level=-7;level<=7;level++){
    float dy=level*longitudinalStep;
    var q=p+Vector3.up*dy;
    float hull=OuterRadius(q);
    if(hull<=.025f)continue;
    float skin=Skin(q);
    // An empty ray in the complete body leaves free space below a skirt.
    // A cut in the worn proxy still uses the intact matching body's surface.
    float available=MathF.Sqrt(Math.Max(0,travel*travel-dy*dy));
    float inward=Math.Clamp(r-hull+gap,0,Math.Min(available,Math.Max(0,r-skin-gap)));
    var delta=Vector3.up*dy-radial*inward;
    float penalty=delta.magnitude+3*Math.Max(0,r-inward-hull+gap);
    if(penalty>=cost)continue;
    best=delta;cost=penalty;
   }
   return best;
  }
  for(int i=0;i<points.Length;i++){
   allowed[i]=!pinned[i]&&OuterRadius(restPoints[i])>.025f&&HasCover(points[i],Radius(points[i]));
   if(allowed[i]){
    correction[i]=Target(points[i]);
    mayLoseFoldOrder[i]=!HasObliquePressureSupport(receiving,restPoints[i]);
   }
  }
  void Offer(int i,Vector3 d){
   if(allowed[i]&&d.sqrMagnitude>correction[i].sqrMagnitude)correction[i]=d;
  }
  foreach(var e in geometry.Edges){
   var d=Target((points[e.A]+points[e.B])*.5f);Offer(e.A,d);Offer(e.B,d);
  }
  var faces=geometry.Faces;
  for(int f=0;f<faces.Length;f+=3){
   int a=faces[f],b=faces[f+1],c=faces[f+2];
   var d=Target((points[a]+points[b]+points[c])/3);Offer(a,d);Offer(b,d);Offer(c,d);
  }
  if(!correction.Any(v=>v.sqrMagnitude>1e-10f))return inner;
  var next=new Vector3[correction.Length];
  for(int sweep=0;sweep<24;sweep++){
   Array.Copy(correction,next,correction.Length);
   foreach(var e in geometry.Edges){
    void Blend(int a,int b){
     if(!allowed[a])return;
     var v=correction[b];
     float length=v.magnitude;
     float weight=Math.Max(0,length-.27f*e.Length)/Math.Max(1e-7f,length);
     if(next[a].sqrMagnitude<(v*weight).sqrMagnitude)next[a]=v*weight;
    }
    Blend(e.A,e.B);Blend(e.B,e.A);
   }
   (correction,next)=(next,correction);
  }
  var target=new Vector3[points.Length];
  for(int i=0;i<points.Length;i++){
   var p=points[i];var q=ConstrainUncovered(i,p,p+correction[i]);
   float skin=Skin(q);
   var midway=Vector3.Lerp(p,q,.5f);
   target[i]=Radius(q)>=skin+gap&&Radius(midway)>=Skin(midway)+gap&&OuterRadius(q)>.025f?q:p;
  }
  GarmentTopology59.GuardTurnovers(points,target,faces,stablePose:points,iterations:24);
  // Keep the radial direction local at each vertex when sharing residual
  // pressure across the covered fold. This avoids copying tangential drift.
  var radial=new float[points.Length];var capacity=new float[points.Length];
  var projected=(Vector3[])target.Clone();
  for(int i=0;i<target.Length;i++){
   var p=target[i];
   if(!allowed[i]||OuterRadius(p)<=.025f)continue;
   capacity[i]=Math.Max(0,Math.Min(nominalTravel-(p-points[i]).magnitude,Radius(p)-Skin(p)-gap));
  }
  float Inset(Vector3 p){
   float hull=OuterRadius(p);
   return hull>.025f?Math.Clamp(Radius(p)-hull+gap,0,nominalTravel):0;
  }
  void RequestInset(int i,float amount)=>radial[i]=Math.Max(radial[i],Math.Min(capacity[i],amount));
  for(int i=0;i<target.Length;i++)RequestInset(i,Inset(target[i]));
  foreach(var e in geometry.Edges){
   float amount=Inset((target[e.A]+target[e.B])*.5f);
   RequestInset(e.A,amount);RequestInset(e.B,amount);
  }
  for(int f=0;f<faces.Length;f+=3){
   int a=faces[f],b=faces[f+1],c=faces[f+2];
   float amount=Inset((target[a]+target[b]+target[c])/3);
   RequestInset(a,amount);RequestInset(b,amount);RequestInset(c,amount);
  }
  var radialNext=new float[radial.Length];
  for(int sweep=0;sweep<16;sweep++){
   Array.Copy(radial,radialNext,radial.Length);
   bool changed=false;
   foreach(var e in geometry.Edges){
    float drop=.27f*e.Length;
    float a=Math.Min(capacity[e.A],radial[e.B]-drop),b=Math.Min(capacity[e.B],radial[e.A]-drop);
    if(a>radialNext[e.A]+1e-6f){radialNext[e.A]=a;changed=true;}
    if(b>radialNext[e.B]+1e-6f){radialNext[e.B]=b;changed=true;}
   }
   (radial,radialNext)=(radialNext,radial);
   if(!changed)break;
  }
  for(int i=0;i<target.Length;i++){
   var p=target[i];
   projected[i]=ConstrainUncovered(i,p,p-new Vector3(p.x,0,p.z).normalized*radial[i]);
  }
  GarmentTopology59.GuardTurnovers(points,projected,faces,stablePose:target,iterations:24);
  // The weld is for constraint continuity. Check winding on the vertices
  // actually sent to the renderer, including material and UV seams whose
  // near-coincident positions remain distinct.
  var renderedTriangles=geometry.Triangles;
  bool Inverted(int triangle,Vector3[] pose)=>RenderedTurnover(inner,geometry,triangle,pose);
  bool GuardRenderedWinding(Vector3[] pose,Vector3[] stable)=>KeepRenderedWinding(inner,geometry,pose,stable);
  if(!GuardRenderedWinding(target,points))return inner;
  if(GuardRenderedWinding(projected,target))target=projected;
  // A curved shoulder can overlap a sheet along its normal while staying
  // inside the enclosing radial envelope. Resolve that local residual
  // against the actual covered face, using the already-safe pose as fallback.
  var normalPressure=new Vector3[target.Length];
  Vector3 PressureAt(Vector3 p){
   float hull=OuterRadius(p);
   if(hull<=.025f||Math.Abs(Radius(p)-hull)>.02f)return Vector3.zero;
   var offset=receiving.CoveredNormalOffset(p);
   var axis=new Vector3(p.x,0,p.z).normalized;
   return Vector3.Dot(offset,axis)<0?offset:Vector3.zero;
  }
  void OfferPressure(int i,Vector3 d){
   if(allowed[i]&&d.sqrMagnitude>normalPressure[i].sqrMagnitude)normalPressure[i]=d;
  }
  for(int i=0;i<target.Length;i++)OfferPressure(i,PressureAt(target[i]));
  for(int f=0;f<faces.Length;f+=3){
   int a=faces[f],b=faces[f+1],c=faces[f+2];
   var pa=target[a];var pb=target[b];var pc=target[c];
   void Sample(Vector3 p){var d=PressureAt(p);OfferPressure(a,d);OfferPressure(b,d);OfferPressure(c,d);}
   Sample((pa+pb+pc)/3);
   Sample((pa+pb)*.5f);Sample((pb+pc)*.5f);Sample((pc+pa)*.5f);
  }
  var nextPressure=new Vector3[target.Length];
  for(int sweep=0;sweep<10;sweep++){
   Array.Copy(normalPressure,nextPressure,target.Length);
   bool changed=false;
   foreach(var e in geometry.Edges){
    void BlendPressure(int a,int b){
     if(!allowed[a])return;
     var d=normalPressure[b];float size=d.magnitude;
     float remaining=size-.30f*e.Length;
     if(remaining>nextPressure[a].magnitude+1e-5f){nextPressure[a]=d*(remaining/size);changed=true;}
    }
    BlendPressure(e.A,e.B);BlendPressure(e.B,e.A);
   }
   (normalPressure,nextPressure)=(nextPressure,normalPressure);
   if(!changed)break;
  }
  var normalSettled=(Vector3[])target.Clone();
  for(int i=0;i<target.Length;i++){
   var p=target[i];var d=Vector3.ClampMagnitude(normalPressure[i],Math.Max(0,shapeTravel-(p-points[i]).magnitude));
   if(d.sqrMagnitude<=1e-12f)continue;
   for(float fraction=1;fraction>=.125f;fraction*=.5f){
    var mid=p+d*(fraction*.5f);var q=p+d*fraction;
    if(OuterRadius(q)<=.025f||Radius(q)<Skin(q)+gap||Radius(mid)<Skin(mid)+gap)continue;
    normalSettled[i]=q;break;
   }
  }
  GarmentTopology59.GuardTurnovers(points,normalSettled,faces,stablePose:target,iterations:24);
  if(GuardRenderedWinding(normalSettled,target))target=normalSettled;
  // Resolve residual triangle contacts in the winding-safe pose. Re-query
  // receiving geometry after a step because the guard can reopen penetration.
  // Cohesive relief uses edge strain on the connected fabric. The scalar
  // travel budget has already bounded the coarse solve, where fabric is
  // repositioned before local support and topology are known.
  const float strainLimit=.27f;
  var contactPressure=new float[target.Length];
  var spread=new float[target.Length];
  var mobility=new float[target.Length];
  var directions=new Vector3[target.Length];
  var proposal=new Vector3[target.Length];
  for(int i=0;i<target.Length;i++){
   var p=target[i];
   directions[i]=new Vector3(p.x,0,p.z).normalized;
  }
  bool WithinEdge(GarmentTopology59.Edge edge,float length){
   float prior=Vector3.Distance(target[edge.A],target[edge.B]);
   float min=Math.Min(prior,(1-strainLimit)*edge.Length);
   float max=Math.Max(prior,(1+strainLimit)*edge.Length);
   return length>=min-1e-5f&&length<=max+1e-5f;
  }
  var probes=new List<(int A,int B,int C)>();
  for(int f=0;f<faces.Length;f+=3){
   int a=faces[f],b=faces[f+1],c=faces[f+2];
   if(allowed[a]&&allowed[b]&&allowed[c])probes.Add((a,b,c));
  }
  float Overlap(Vector3 p){
   float cover=OuterRadius(p);
   return cover>.025f?Math.Max(0,Radius(p)-cover+gap):0;
  }
  float Residual(Vector3[] pose){
   float score=0;
   foreach(var (a,b,c) in probes){
    var centre=(pose[a]+pose[b]+pose[c])/3;
    if(OuterRadius(centre)<=.025f)continue;
    float overlap=Overlap(centre);
    score+=overlap*overlap;
   }
   return score;
  }
  float error=Residual(target);
  for(int round=0;round<6&&error>1e-8f;round++){
   Array.Clear(contactPressure);
   for(int i=0;i<target.Length;i++){
    var q=target[i];
    mobility[i]=allowed[i]&&OuterRadius(q)>.025f
     ?Math.Max(0,Radius(q)-Skin(q)-gap):0;
   }
   foreach(var (a,b,c) in probes){
    var q=(target[a]+target[b]+target[c])/3;
    float overlap=Overlap(q);
    if(overlap<=1e-5f)continue;
    // Distribute correction using the actual available travel on each corner.
    // The triangle can clear when one corner is pinned by the body.
    float mobile=mobility[a]+mobility[b]+mobility[c];
    if(mobile<=1e-5f)continue;
    float share=Math.Min(1,3*overlap/mobile);
    void OfferContact(int i)=>contactPressure[i]=Math.Max(contactPressure[i],mobility[i]*share);
    OfferContact(a);OfferContact(b);OfferContact(c);
   }
   // Taper the pressure through connected covered cloth before checking
   // local strain. An uncovered edge receives no motion.
   for(int sweep=0;sweep<12;sweep++){
    Array.Copy(contactPressure,spread,contactPressure.Length);
    bool propagated=false;
    foreach(var edge in geometry.Edges){
     float step=strainLimit*edge.Length;
     void Share(int i,int j){
      float pressure=Math.Min(mobility[i],contactPressure[j]-step);
      if(pressure<=spread[i]+1e-6f)return;
      spread[i]=pressure;propagated=true;
     }
     Share(edge.A,edge.B);Share(edge.B,edge.A);
    }
    (contactPressure,spread)=(spread,contactPressure);
    if(!propagated)break;
   }
   bool accepted=false;
   for(float fraction=1;fraction>=.125f;fraction*=.5f){
    for(int i=0;i<target.Length;i++)proposal[i]=target[i]-directions[i]*(contactPressure[i]*fraction);
    // Relieve the larger local move when a seam would stretch or collapse.
    // Restrict the accepted movement to the original shape or the already
    // settled edge limit, whichever was less restrictive for that seam.
    for(int sweep=0;sweep<8;sweep++){
     bool changed=false;
     foreach(var edge in geometry.Edges){
      int a=edge.A,b=edge.B;
      if(WithinEdge(edge,Vector3.Distance(proposal[a],proposal[b])))continue;
      int free=(proposal[a]-target[a]).sqrMagnitude>=(proposal[b]-target[b]).sqrMagnitude?a:b;
      proposal[free]=Vector3.Lerp(target[free],proposal[free],.5f);
      changed=true;
     }
     if(!changed)break;
    }
    GarmentTopology59.GuardTurnovers(points,proposal,faces,stablePose:target,iterations:24);
    if(!GuardRenderedWinding(proposal,target))continue;
    float nextError=Residual(proposal);
    if(nextError>=error-1e-8f)continue;
    (target,proposal)=(proposal,target);
    error=nextError;accepted=true;break;
   }
   if(!accepted)break;
  }

  // Closely spaced folds can cross between the vertex and centre samples.
  // Resolve only observed intersections of the actual receiving triangles.
  var crossings=new List<(int A,int B,int C)>();
  var crossingPush=new Vector3[target.Length];
  for(int f=0;f<faces.Length;f+=3){
   int a=faces[f],b=faces[f+1],c=faces[f+2];
   if(!allowed[a]||!allowed[b]||!allowed[c])continue;
   var push=receiving.CrossingPressure(target[a],target[b],target[c]);
   if(push.sqrMagnitude<=1e-10f)continue;
   crossings.Add((a,b,c));
   void OfferCrossing(int i){if(push.sqrMagnitude>crossingPush[i].sqrMagnitude)crossingPush[i]=push;}
   OfferCrossing(a);OfferCrossing(b);OfferCrossing(c);
  }
  if(crossings.Count>0){
   for(int sweep=0;sweep<8;sweep++){
    var filtered=(Vector3[])crossingPush.Clone();
    foreach(var edge in geometry.Edges){
     void Fade(int i,int j){
      var delta=crossingPush[j];float length=delta.magnitude;
      float amount=Math.Max(0,length-strainLimit*edge.Length);
      if(allowed[i]&&amount>filtered[i].magnitude+1e-6f)filtered[i]=delta*(amount/length);
     }
     Fade(edge.A,edge.B);Fade(edge.B,edge.A);
    }
    crossingPush=filtered;
   }
   float CrossingCost(Vector3[] pose){
    float total=0;
    foreach(var (a,b,c) in crossings)
     total+=receiving.CrossingPressure(pose[a],pose[b],pose[c]).sqrMagnitude;
    return total;
   }
   float starting=CrossingCost(target);
   for(float fraction=1;fraction>=.125f;fraction*=.5f){
    for(int i=0;i<target.Length;i++){
     var p=target[i];var q=p+crossingPush[i]*fraction;var mid=Vector3.Lerp(p,q,.5f);
     proposal[i]=OuterRadius(q)>.025f&&Radius(q)>=Skin(q)+gap&&Radius(mid)>=Skin(mid)+gap?q:p;
    }
    for(int sweep=0;sweep<12;sweep++){
     bool stable=true;
     foreach(var edge in geometry.Edges){
      int a=edge.A,b=edge.B;
      if(WithinEdge(edge,Vector3.Distance(proposal[a],proposal[b])))continue;
      int free=(proposal[a]-target[a]).sqrMagnitude>=(proposal[b]-target[b]).sqrMagnitude?a:b;
      proposal[free]=Vector3.Lerp(target[free],proposal[free],.5f);stable=false;
     }
     if(stable)break;
    }
    if(!GuardRenderedWinding(proposal,target)||Residual(proposal)>error+1e-6f||CrossingCost(proposal)>=starting-1e-8f)continue;
    target=proposal;break;
   }
  }
  // Resolve full footprint overlap, including parts of folds that do not
  // cross any receiving edge. A projected map opening cannot add pressure.
  var overlapPush=new Vector3[target.Length];
  var overlapProposal=new Vector3[target.Length];
  var checkedFaces=new List<(int A,int B,int C)>();
  var scratchFaces=new HashSet<int>();
  float overlapReach=Math.Min(shapeTravel,nominalTravel);
  float LookupOverlap(Vector3[] pose,bool initialize){
   float total=0;
   if(initialize){
    checkedFaces.Clear();
    for(int f=0;f<faces.Length;f+=3){
     int a=faces[f],b=faces[f+1],c=faces[f+2];
     if(!allowed[a]||!allowed[b]||!allowed[c])continue;
     if(OuterRadius((pose[a]+pose[b]+pose[c])/3)<=.025f)continue;
     var move=receiving.FootprintPressure(pose[a],pose[b],pose[c],overlapReach,scratchFaces,out float score);
     if(score<=0)continue;
     checkedFaces.Add((a,b,c));total+=score;
     void Request(int i){if(move.sqrMagnitude>overlapPush[i].sqrMagnitude)overlapPush[i]=move;}
     Request(a);Request(b);Request(c);
    }
   }else{
    foreach(var (a,b,c) in checkedFaces){
     receiving.FootprintPressure(pose[a],pose[b],pose[c],overlapReach,scratchFaces,out float score);
     total+=score;
    }
   }
   return total;
  }
  for(int phase=0;phase<3;phase++){
   Array.Clear(overlapPush);
   float score=LookupOverlap(target,true);
   if(score<=1e-11f)break;
   for(int sweep=0;sweep<10;sweep++){
    var nextPush=(Vector3[])overlapPush.Clone();
    foreach(var edge in geometry.Edges){
     void Fade(int i,int j){
      var move=overlapPush[j];float size=move.magnitude;
      float remain=Math.Max(0,size-strainLimit*edge.Length);
      if(allowed[i]&&remain>nextPush[i].magnitude+1e-6f)nextPush[i]=move*(remain/size);
     }
     Fade(edge.A,edge.B);Fade(edge.B,edge.A);
    }
    overlapPush=nextPush;
   }
   float radialBefore=Residual(target);
   bool accepted=false;
   for(float fraction=1;fraction>=.125f;fraction*=.5f){
    for(int i=0;i<target.Length;i++){
     var current=target[i];var step=overlapPush[i]*fraction;var q=current+step;
     var middle=current+step*.5f;
     overlapProposal[i]=allowed[i]&&OuterRadius(q)>.025f&&Radius(q)>=Skin(q)+gap&&Radius(middle)>=Skin(middle)+gap?q:current;
    }
    for(int sweep=0;sweep<12;sweep++){
     bool stable=true;
     foreach(var edge in geometry.Edges){
      int a=edge.A,b=edge.B;
      if(WithinEdge(edge,Vector3.Distance(overlapProposal[a],overlapProposal[b])))continue;
      int free=(overlapProposal[a]-target[a]).sqrMagnitude>=(overlapProposal[b]-target[b]).sqrMagnitude?a:b;
      overlapProposal[free]=Vector3.Lerp(target[free],overlapProposal[free],.5f);stable=false;
     }
     if(stable)break;
    }
    if(!GuardRenderedWinding(overlapProposal,target))continue;
    if(Residual(overlapProposal)>radialBefore+1e-6f||LookupOverlap(overlapProposal,false)>=score-1e-11f)continue;
    (target,overlapProposal)=(overlapProposal,target);accepted=true;break;
   }
   if(!accepted)break;
  }
  // A completely covered, yielding sheet can settle deeper in the
  // available space without pulling on an exposed hem or opening.
  var coveredCore=new bool[target.Length];
  var insetGoal=new float[target.Length];
  var insetNext=new float[target.Length];
  var insetPressure=new float[target.Length];
  var clothPose=new Vector3[target.Length];
  float border=gap*2;
  // Reclassify against the fitted shell. The original travel mask is for the
  // author pose and can omit triangles brought under cover by earlier passes.
  var coreFaces=new List<(int A,int B,int C)>();
  float CoreContact(Vector3[] pose,out bool penetrating){
   float total=0;
   foreach(var (a,b,c) in coreFaces){
    var p=pose[a];var q=pose[b];var r=pose[c];
    receiving.FootprintPressure(p,q,r,overlapReach,scratchFaces,out float overlap);
    float local=Overlap((p+q+r)/3)+Overlap((p+q)*.5f)+Overlap((q+r)*.5f)+Overlap((r+p)*.5f);
    total+=overlap+local*local;
   }
   penetrating=total>1e-10f;
   return total;
  }
  bool CoverAround(Vector3 p){
   if(OuterRadius(p)<=.025f||OuterRadius(p+Vector3.up*border)<=.025f||OuterRadius(p-Vector3.up*border)<=.025f)return false;
   var sideways=new Vector3(p.z,0,-p.x).normalized*border;
   return OuterRadius(p+sideways)>.025f&&OuterRadius(p-sideways)>.025f;
  }
  // Advected cloth can appear to be covered after the surrounding fabric
  // moves. Do not recruit a previously exposed edge into the deep-cloth
  // relaxation just because its proposed point has crossed a silhouette.
  var startedInCore=new bool[target.Length];
  for(int i=0;i<target.Length;i++){
   var p=restPoints[i];
   if(pinned[i]||!CoverAround(p))continue;
   var outwardFromBody=new Vector3(p.x,0,p.z).normalized;
   bool CoveredAlong(Vector3 side){
    var outward=(side+.28f*Vector3.up).normalized;
    return float.IsFinite(receiving.FirstProjection(p+outward*shapeTravel,-outward,0,2*shapeTravel));
   }
   startedInCore[i]=(Math.Abs(outwardFromBody.x)<.5f||CoveredAlong(Math.Sign(outwardFromBody.x)*Vector3.right))&&
     (Math.Abs(outwardFromBody.z)<.5f||CoveredAlong(Math.Sign(outwardFromBody.z)*Vector3.forward));
  }
  var incidentRender=new List<int>[target.Length];
  for(int f=0;f<renderedTriangles.Length;f+=3)
   for(int c=0;c<3;c++)
    (incidentRender[geometry.Weld[renderedTriangles[f+c]]]??=new()).Add(f);
  var openBridges=new List<GarmentTopology59.Edge>[target.Length];
  for(int phase=0;phase<3;phase++){
   Array.Clear(insetGoal);Array.Clear(insetPressure);
   for(int i=0;i<target.Length;i++){
    var p=target[i];float shell=OuterRadius(p),skin=Skin(p);
    coveredCore[i]=startedInCore[i]&&skin>.025f&&shell>skin+2*gap&&CoverAround(p);
    if(!coveredCore[i])continue;
    // An opaque cover owns the final silhouette here. Reserve the body gap
    // and allow the hidden cloth to use the rest of the actual cavity.
    insetGoal[i]=Math.Max(0,Radius(p)-skin-gap);
   }
   Array.Clear(openBridges);
   foreach(var edge in geometry.Edges){
    if(coveredCore[edge.A]==coveredCore[edge.B])continue;
    int side=coveredCore[edge.A]?edge.A:edge.B;
    (openBridges[side]??=new()).Add(edge);
   }
   coreFaces.Clear();
   for(int f=0;f<faces.Length;f+=3){
    int a=faces[f],b=faces[f+1],c=faces[f+2];
    if(!coveredCore[a]&&!coveredCore[b]&&!coveredCore[c])continue;
    var p=target[a];var q=target[b];var r=target[c];
    var point=(p+q+r)/3;
    if(OuterRadius(point)<=.025f)continue;
    float contact=Overlap(point)+Overlap((p+q)*.5f)+Overlap((q+r)*.5f)+Overlap((r+p)*.5f);
    if(contact<=1e-6f&&receiving.FootprintPressure(p,q,r,overlapReach,scratchFaces,out _).sqrMagnitude<1e-10f)continue;
    coreFaces.Add((a,b,c));
    void OfferCore(int i){
     if(coveredCore[i])insetPressure[i]=Math.Max(insetPressure[i],insetGoal[i]);
    }
    OfferCore(a);OfferCore(b);OfferCore(c);
   }
   if(!insetPressure.Any(value=>value>1e-6f))break;
   for(int sweep=0;sweep<20;sweep++){
    bool changed=false;
    Array.Copy(insetPressure,insetNext,insetPressure.Length);
    foreach(var edge in geometry.Edges){
     void Taper(int i,int j){
      if(!coveredCore[i])return;
      float want=Math.Min(insetGoal[i],insetPressure[j]-strainLimit*edge.Length);
      if(want<=insetNext[i]+1e-6f)return;
      insetNext[i]=want;changed=true;
     }
     Taper(edge.A,edge.B);Taper(edge.B,edge.A);
    }
    (insetNext,insetPressure)=(insetPressure,insetNext);
    if(!changed)break;
   }
   float before=CoreContact(target,out var hasCoreContact);
   if(!hasCoreContact)break;
   Array.Copy(target,clothPose,target.Length);
   var ranked=Enumerable.Range(0,target.Length)
    .Where(i=>insetPressure[i]>1e-6f).OrderByDescending(i=>Overlap(clothPose[i])).ToArray();
   foreach(int i in ranked){
    var p=clothPose[i];
    var direction=new Vector3(p.x,0,p.z).normalized;
    float availableInset=insetPressure[i];
    // Advance each hidden corner independently. A corner against the body
    // cannot restrict the permitted travel of another corner in this fold.
    for(float fraction=1;fraction>=.03125f;fraction*=.5f){
     var q=p-direction*(availableInset*fraction);
     clothPose[i]=q;
     if((incidentRender[i]?.Any(face=>Inverted(face,clothPose))??false)||
        (openBridges[i]?.Any(edge=>Vector3.Distance(q,clothPose[edge.A==i?edge.B:edge.A])
         >Math.Max(Vector3.Distance(p,clothPose[edge.A==i?edge.B:edge.A]),edge.Length*(1+strainLimit))+1e-5f)??false)){
      clothPose[i]=p;continue;
     }
     break;
    }
   }
   if(CoreContact(clothPose,out _)>=before-1e-10f)break;
   (target,clothPose)=(clothPose,target);
  }
  // Distribute the needed inward travel into neighboring soft fabric.
  // An uncovered hem carries the displacement with a gradual falloff;
  // it remains present and uses its original material and connectivity.
  float CutPressure(Vector3 p){
   float cover=OuterRadius(p);
   return cover>.025f?Math.Max(0,Radius(p)-cover+gap):0;
  }
  var blendLimit=new float[target.Length];
  var contactTravel=new float[target.Length];
  var blendNext=new float[target.Length];
  var transitions=new bool[target.Length];
  var transitionFaces=new List<(int A,int B,int C,float Weight)>();
  float TransitionPressure(Vector3 a,Vector3 b,Vector3 c)=>
   CutPressure((a+b+c)/3)+CutPressure((a+b)*.5f)+CutPressure((b+c)*.5f)+CutPressure((c+a)*.5f);
  float TransitionCost(Vector3[] pose){
   float total=0;
   foreach(var (a,b,c,weight) in transitionFaces)
    total+=weight*TransitionPressure(pose[a],pose[b],pose[c]);
   return total;
  }
  for(int pass=0;pass<3;pass++){
   transitionFaces.Clear();Array.Clear(contactTravel);
   for(int i=0;i<target.Length;i++){
    var p=target[i];float radius=Radius(p);
    blendLimit[i]=0;
    if(pinned[i]||radius<=.025f)continue;
    float skin=Skin(p);
    if(skin<=.025f){
     var tangent=new Vector3(p.z,0,-p.x)*(border/radius);
     skin=Math.Max(Skin(p+tangent),Skin(p-tangent));
     skin=Math.Max(skin,Math.Max(Skin(p+Vector3.up*border),Skin(p-Vector3.up*border)));
    }
    // No nearby skin ray may describe free space between limbs. In that
    // case keep radial travel inside the actual measured cover corridor.
    float roof=OuterRadius(p);
    float minimum=skin>.025f?skin+gap:roof>.025f?Math.Max(.025f,roof-2*gap):radius;
    blendLimit[i]=Math.Max(0,radius-minimum);
    contactTravel[i]=Math.Min(blendLimit[i],CutPressure(p));
   }
   for(int f=0;f<faces.Length;f+=3){
    int a=faces[f],b=faces[f+1],c=faces[f+2];
    var p=target[a];var q=target[b];var r=target[c];
    float pressure=TransitionPressure(p,q,r);
    if(pressure<=gap)continue;
    float weight=Vector3.Cross(q-p,r-p).magnitude;
    if(weight<=1e-10f)continue;
    transitionFaces.Add((a,b,c,weight));
    void Share(int i){
     if(OuterRadius(target[i])<=.025f)return;
     contactTravel[i]=Math.Max(contactTravel[i],Math.Min(blendLimit[i],pressure*.25f));
    }
    Share(a);Share(b);Share(c);
   }
   if(transitionFaces.Count==0||!contactTravel.Any(x=>x>1e-7f))break;
   for(int sweep=0;sweep<20;sweep++){
    Array.Copy(contactTravel,blendNext,contactTravel.Length);
    bool stable=true;
    foreach(var edge in geometry.Edges){
     void Taper(int near,int far){
      float wanted=Math.Min(blendLimit[near],contactTravel[far]-.55f*edge.Length);
      if(wanted<=blendNext[near]+1e-7f)return;
      blendNext[near]=wanted;stable=false;
     }
     Taper(edge.A,edge.B);Taper(edge.B,edge.A);
    }
    (contactTravel,blendNext)=(blendNext,contactTravel);
    if(stable)break;
   }
   float before=TransitionCost(target);
   bool used=false;
   for(float gain=1;gain>=.0625f;gain*=.5f){
    for(int i=0;i<target.Length;i++){
     var p=target[i];
     proposal[i]=p-new Vector3(p.x,0,p.z).normalized*(gain*contactTravel[i]);
    }
    if(!GuardRenderedWinding(proposal,target))continue;
    if(TransitionCost(proposal)>=before-1e-10f)continue;
    for(int i=0;i<target.Length;i++)
     transitions[i]|=(proposal[i]-target[i]).sqrMagnitude>1e-10f;
    (target,proposal)=(proposal,target);used=true;break;
   }
   if(!used)break;
  }
  if(ReferenceEquals(source,inner)&&!target.Where((p,i)=>(p-points[i]).sqrMagnitude>1e-12f).Any())return inner;
  // At an opening a horizontal body ray can miss a pitched soft panel.
  // Only a real segment crossing of two finite triangles is a contact here.
  // Allow the inner fold to slide along that contact normal; never descend
  // an entire unoccluded collar or hem.
  var oblique=new List<(int A,int B,int C)>();
  var obliqueStart=(Vector3[])target.Clone();
  var nearFaces=new HashSet<int>();
  Vector3 ObliqueContact(Vector3 a,Vector3 b,Vector3 c,out float penalty){
   var crossing=receiving.CrossingPressure(a,b,c);
   var footprint=receiving.FootprintPressure(a,b,c,.018f,nearFaces,out float areaDepth);
   float area=Vector3.Cross(b-a,c-a).magnitude*.5f;
   penalty=areaDepth+area*crossing.sqrMagnitude;
   return footprint.sqrMagnitude>crossing.sqrMagnitude?footprint:crossing;
  }
  var obliqueMove=new Vector3[target.Length];
  for(int round=0;round<3;round++){
   Array.Clear(obliqueMove);
   oblique.Clear();
   for(int f=0;f<faces.Length;f+=3){
    int a=faces[f],b=faces[f+1],c=faces[f+2];
    var push=ObliqueContact(target[a],target[b],target[c],out _);
    if(push.sqrMagnitude<1e-9f)continue;
    oblique.Add((a,b,c));
    void OfferSlope(int i){
     var p=target[i];
     if(pinned[i]||Skin(p)<=.025f||Radius(p)<=Skin(p)+gap) return;
     float remaining=.022f-(p-obliqueStart[i]).magnitude;
     if(remaining<=1e-5f)return;
     var axis=new Vector3(p.x,0,p.z).normalized;
     if(Vector3.Dot(axis,push)>.2f*push.magnitude)return;
     var move=Vector3.ClampMagnitude(push,Math.Min(.006f,remaining));
     if(move.sqrMagnitude>obliqueMove[i].sqrMagnitude)obliqueMove[i]=move;
    }
    OfferSlope(a);OfferSlope(b);OfferSlope(c);
   }
   if(oblique.Count==0||!obliqueMove.Any(move=>move.sqrMagnitude>1e-10f))break;
   float Collision(Vector3[] pose){
    float total=0;
        foreach(var (a,b,c) in oblique)
     {
      ObliqueContact(pose[a],pose[b],pose[c],out float remaining);
      total+=remaining;
     }
    return total;
   }
   float prior=Collision(target);bool advanced=false;
   for(float fraction=1;fraction>=.0625f;fraction*=.5f){
    Array.Copy(target,proposal,target.Length);
    foreach(int i in Enumerable.Range(0,target.Length).Where(i=>obliqueMove[i].sqrMagnitude>1e-10f)){
     var current=target[i];var q=current+obliqueMove[i]*fraction;var mid=Vector3.Lerp(current,q,.5f);
     if(Skin(q)<=.025f||Radius(q)<Skin(q)+gap||Radius(mid)<Skin(mid)+gap)continue;
     proposal[i]=q;
     if(incidentRender[i]?.Any(face=>Inverted(face,proposal))??false)proposal[i]=current;
    }
    if(Collision(proposal)>=prior-1e-12f)continue;
    (target,proposal)=(proposal,target);advanced=true;break;
   }
   if(!advanced)break;
  }
  // A rear upper rim can cover the soft edge just below a neck opening
  // even when the starting horizontal ray misses the cloak entirely.
  var shellBounds=outer.CachedBounds;
  float upperBand=Math.Min(.050f,.16f*shellBounds.size.y);
  float slipLimit=Math.Min(.020f,.08f*shellBounds.size.y);
  var rimDisplacements=new Vector3[target.Length];
  for(int i=0;i<target.Length;i++){
   var p=target[i];float r=Radius(p);
   if(pinned[i]||r<.025f||p.y<shellBounds.max.y-upperBand||
      p.y>shellBounds.max.y+slipLimit||-p.z<.22f*r||OuterRadius(p)>.025f)continue;
   var axis=new Vector3(p.x,0,p.z)/r;
   var tangent=new Vector3(axis.z,0,-axis.x)*.004f;
   for(float slip=.004f;slip<=slipLimit+1e-6f;slip+=.004f){
    var q=p-Vector3.up*slip;
    float roof=OuterRadius(q);
    if(roof<=.025f||OuterRadius(q+tangent)<=.025f||OuterRadius(q-tangent)<=.025f||
       OuterRadius(q-Vector3.up*.004f)<=.025f)continue;
    float skin=Skin(q);
    if(skin<=.025f||roof<skin+2*gap||r<skin+gap)continue;
    q-=axis*Math.Max(0,r-roof+gap);
    var middle=Vector3.Lerp(p,q,.5f);
    if(Radius(q)<Skin(q)+gap||Radius(middle)<Skin(middle)+gap)continue;
    rimDisplacements[i]=q-p;
    break;
   }
  }
  if(rimDisplacements.Any(d=>d.sqrMagnitude>1e-9f)){
   // Carry the rim fold into adjacent, already covered soft support rows.
   // At exposed edges, rigid seams, or the skin, the rows stay anchored.
   var rimNext=(Vector3[])rimDisplacements.Clone();
   bool ExtendFold(int from,int to,float restLength){
    var source=rimDisplacements[from];
    if(source.y>=-gap||pinned[to]||rimDisplacements[to].y<0||
       target[to].y>target[from].y||target[to].y<shellBounds.max.y-upperBand)
     return false;
    var current=target[to];
    float radius=Radius(current);
    if(radius<.025f||-current.z<.22f*radius||OuterRadius(current)<=.025f)return false;
    float continuation=1f-restLength/Math.Max(-source.y,gap);
    if(continuation<=0)return false;
    var next=current+source*continuation;
    var middle=Vector3.Lerp(current,next,.5f);
    if(OuterRadius(next)<=.025f||Radius(next)<Skin(next)+gap||
       Radius(middle)<Skin(middle)+gap||next.y-current.y>=rimNext[to].y)
     return false;
    rimNext[to]=next-current;
    return true;
   }
   for(int sweep=0;sweep<4;sweep++){
    Array.Copy(rimDisplacements,rimNext,rimDisplacements.Length);
    bool changed=false;
    foreach(var edge in geometry.Edges){
     changed|=ExtendFold(edge.A,edge.B,edge.Length);
     changed|=ExtendFold(edge.B,edge.A,edge.Length);
    }
    (rimDisplacements,rimNext)=(rimNext,rimDisplacements);
    if(!changed)break;
   }
   for(int i=0;i<target.Length;i++)proposal[i]=target[i]+rimDisplacements[i];
   // Keep the rim of the inner cloth connected to the still-visible cloth.
   // Limit this movement exactly where the existing fold would turn over.
   if(GuardRenderedWinding(proposal,target))
    (target,proposal)=(proposal,target);
  }
  // Relax the displacement field, keeping the original cloth detail
  // and permitting a soft free edge to follow the covered neighbor.
  if(transitions.Any(x=>x)){
   var neighborhood=(bool[])transitions.Clone();
   foreach(var edge in geometry.Edges){
    if(transitions[edge.A]&&!pinned[edge.B])neighborhood[edge.B]=true;
    if(transitions[edge.B]&&!pinned[edge.A])neighborhood[edge.A]=true;
   }
   var average=new Vector3[target.Length];var weights=new float[target.Length];
   float Roughness(Vector3[] pose){
    float total=0;
    foreach(var edge in geometry.Edges){
     if(!neighborhood[edge.A]&&!neighborhood[edge.B])continue;
     var slope=(pose[edge.A]-points[edge.A])-(pose[edge.B]-points[edge.B]);
     total+=slope.sqrMagnitude/Math.Max(edge.Length,gap);
    }
    return total;
   }
   for(int sweep=0;sweep<8;sweep++){
    Array.Clear(average);Array.Clear(weights);
    foreach(var edge in geometry.Edges){
     float weight=1f/Math.Max(edge.Length,gap);
     average[edge.A]+=(target[edge.B]-points[edge.B])*weight;
     average[edge.B]+=(target[edge.A]-points[edge.A])*weight;
     weights[edge.A]+=weight;weights[edge.B]+=weight;
    }
    for(int i=0;i<target.Length;i++){
     var p=target[i];proposal[i]=p;
     if(pinned[i]||!neighborhood[i]||weights[i]<=0)continue;
     var q=Vector3.Lerp(p,points[i]+average[i]/weights[i],.55f);
     var mid=Vector3.Lerp(p,q,.5f);
     float skin=Skin(q),midSkin=Skin(mid);
     if((skin>.025f&&Radius(q)<skin+gap)||(midSkin>.025f&&Radius(mid)<midSkin+gap))continue;
     if(CutPressure(q)>Math.Max(CutPressure(p),2*gap))continue;
     proposal[i]=q;
    }
    if(!GuardRenderedWinding(proposal,target)||Roughness(proposal)>=Roughness(target)-1e-9f)break;
    (target,proposal)=(proposal,target);
   }
  }
  if(transitions.Any(x=>x)){
   // Use the finite receiving face to clear an oblique contact ridge that
   // remains after radial travel. Blend into neighboring exposed soft cloth.
   var affected=new List<(int A,int B,int C,float Area)>();
   var region=(bool[])transitions.Clone();
   foreach(var edge in geometry.Edges){
    if(transitions[edge.A]&&!pinned[edge.B])region[edge.B]=true;
    if(transitions[edge.B]&&!pinned[edge.A])region[edge.A]=true;
   }
   Vector3 ClearanceNormal(Vector3 p){
    if(OuterRadius(p)<=.025f)return Vector3.zero;
    var normal=receiving.CoveredNormalOffset(p);
    return Vector3.Dot(normal,new Vector3(p.x,0,p.z))<0?normal:Vector3.zero;
   }
   Vector3 FaceGap(Vector3 p,Vector3 q,Vector3 r){
    var best=ClearanceNormal((p+q+r)/3);
    void Offer(Vector3 point){
     var value=ClearanceNormal(point);
     if(value.sqrMagnitude>best.sqrMagnitude)best=value;
    }
    Offer((p+q)*.5f);Offer((q+r)*.5f);Offer((r+p)*.5f);
    return best;
   }
   float NearEdgeCost(Vector3[] pose){
    float total=0;
    foreach(var(a,b,c,area) in affected)total+=area*FaceGap(pose[a],pose[b],pose[c]).sqrMagnitude;
    return total;
   }
   var correctionByNormal=new Vector3[target.Length];
   var nextNormal=new Vector3[target.Length];
   for(int pass=0;pass<3;pass++){
    affected.Clear();Array.Clear(correctionByNormal);
    for(int j=0;j<faces.Length;j+=3){
     int a=faces[j],b=faces[j+1],c=faces[j+2];
     if(!region[a]&&!region[b]&&!region[c])continue;
     var p=target[a];var q=target[b];var r=target[c];
     var move=FaceGap(p,q,r);
     if(move.sqrMagnitude<=1e-9f)continue;
     float area=Vector3.Cross(q-p,r-p).magnitude;
     if(area<=1e-10f)continue;
     affected.Add((a,b,c,area));
     void Set(int i){
      if(!pinned[i]&&region[i]&&move.sqrMagnitude>correctionByNormal[i].sqrMagnitude)
       correctionByNormal[i]=move;
     }
     Set(a);Set(b);Set(c);
    }
    if(affected.Count==0)break;
    // Blend the constraints over material connectivity. The contact samples
    // remain a soft target; adjacent contacts cannot copy the strongest one
    // into every neighboring vertex.
    var contactSeed=(Vector3[])correctionByNormal.Clone();
    var blendWeight=new float[target.Length];
    for(int sweep=0;sweep<8;sweep++){
     Array.Clear(nextNormal);Array.Clear(blendWeight);
     foreach(var edge in geometry.Edges){
      float weight=1f/Math.Max(edge.Length,gap);
      if(region[edge.A]&&!pinned[edge.A]){
       nextNormal[edge.A]+=correctionByNormal[edge.B]*weight;
       blendWeight[edge.A]+=weight;
      }
      if(region[edge.B]&&!pinned[edge.B]){
       nextNormal[edge.B]+=correctionByNormal[edge.A]*weight;
       blendWeight[edge.B]+=weight;
      }
     }
     for(int i=0;i<target.Length;i++){
      if(blendWeight[i]<=0){nextNormal[i]=contactSeed[i];continue;}
      nextNormal[i]=Vector3.Lerp(nextNormal[i]/blendWeight[i],contactSeed[i],.35f);
     }
     (correctionByNormal,nextNormal)=(nextNormal,correctionByNormal);
    }
    float startCost=NearEdgeCost(target);
    bool taken=false;
    for(float gain=1;gain>=.0625f;gain*=.5f){
     for(int i=0;i<target.Length;i++){
      var p=target[i];var q=p+correctionByNormal[i]*gain;var mid=Vector3.Lerp(p,q,.5f);
      float skin=Skin(q),half=Skin(mid);
      proposal[i]=(skin>.025f&&Radius(q)<skin+gap)||(half>.025f&&Radius(mid)<half+gap)?p:q;
     }
     if(!GuardRenderedWinding(proposal,target)||NearEdgeCost(proposal)>=startCost-1e-10f)continue;
     (target,proposal)=(proposal,target);taken=true;break;
    }
    if(!taken)break;
   }
  }
  if(transitions.Any(x=>x)){
   // Recover compressed edge lengths in the deformed neighborhood. The
   // stretch correction is shared between soft endpoints and tapered into
   // the fabric instead of pinning the exposed perimeter to its source pose.
   var band=(bool[])transitions.Clone();
   foreach(var edge in geometry.Edges){
    if(transitions[edge.A]&&!pinned[edge.B])band[edge.B]=true;
    if(transitions[edge.B]&&!pinned[edge.A])band[edge.A]=true;
   }
   var edgeRepair=new Vector3[target.Length];var edgeWeights=new float[target.Length];
   for(int sweep=0;sweep<8;sweep++){
    Array.Clear(edgeRepair);Array.Clear(edgeWeights);
    foreach(var edge in geometry.Edges){
     int a=edge.A,b=edge.B;
     bool moveA=band[a]&&!pinned[a],moveB=band[b]&&!pinned[b];
     if(!moveA&&!moveB||edge.Length<=1e-6f)continue;
     var delta=target[b]-target[a];float length=delta.magnitude;
     float missing=edge.Length*.70f-length;
     if(missing<=0)continue;
     var unit=length>1e-6f?delta/length:(points[b]-points[a]).normalized;
     var lengthRepair=unit*Math.Min(missing,gap);
     if(moveA){edgeRepair[a]-=lengthRepair;edgeWeights[a]++;}
     if(moveB){edgeRepair[b]+=lengthRepair;edgeWeights[b]++;}
    }
    bool changed=false;
    for(int i=0;i<target.Length;i++){
     var p=target[i];proposal[i]=p;
     if(edgeWeights[i]<=0)continue;
     var q=p+edgeRepair[i]/Math.Max(2,edgeWeights[i]*2);
     var middle=Vector3.Lerp(p,q,.5f);
     float skin=Skin(q),mid=Skin(middle);
     if((skin>.025f&&Radius(q)<skin+gap)||(mid>.025f&&Radius(middle)<mid+gap))continue;
     if(CutPressure(q)>Math.Max(CutPressure(p),2*gap))continue;
     proposal[i]=q;changed=true;
    }
    if(!changed||!GuardRenderedWinding(proposal,target))break;
    (target,proposal)=(proposal,target);
   }
  }
  if(source.basis.Length==inner.basis.Length){
   // Restore the authored drape where the original cloth is outside the
   // receiving layer. Distance along the material makes the transition
   // from actual cover continuous across folds and material seams.
   var reference=new Vector3[points.Length];
   for(int v=0;v<geometry.Weld.Length;v++)reference[geometry.Weld[v]]=source.basis[v];
   var weight=new float[points.Length];
   float fadeLength=Math.Max(4*gap,.075f*source.CachedBounds.size.y);
   bool ObliquelyCovered(Vector3 rest,Vector3 fitted){
    float radius=Radius(rest);
    if(radius<=.025f)return false;
    var inward=new Vector3(-rest.x,0,-rest.z)/radius;
    var side=new Vector3(inward.z,0,-inward.x);
    var down=inward-Vector3.up*.30f;
    float reach=fadeLength+Math.Max(0,radius-Radius(fitted));
    // The horizontal ray can miss a pitched panel. A contiguous cover
    // seen in neighboring rays owns the silhouette in this region.
    return receiving.ProjectsOver(rest,down,reach)&&
     (receiving.ProjectsOver(rest,down+side*.55f,reach)||
      receiving.ProjectsOver(rest,down-side*.55f,reach));
   }
   for(int i=0;i<points.Length;i++)
    weight[i]=!pinned[i]&&OuterRadius(reference[i])<=.025f&&!ObliquelyCovered(reference[i],target[i])?1f:0f;
   // Repeated local relaxation reaches the narrow boundary band without
   // changing disconnected exposed pieces.
   for(int sweep=0;sweep<24;sweep++){
    bool changed=false;
    foreach(var edge in geometry.Edges){
     void Fade(int i,int j){
      float value=weight[j]+edge.Length/fadeLength;
      if(value>=weight[i]-1e-6f)return;
      weight[i]=value;changed=true;
     }
     Fade(edge.A,edge.B);Fade(edge.B,edge.A);
    }
    if(!changed)break;
   }
   for(int i=0;i<target.Length;i++){
    var p=target[i];proposal[i]=p;
    if(weight[i]<=1e-6f)continue;
    float progress=weight[i]*weight[i]*(3-2*weight[i]);
    for(float gain=progress;gain>=progress*.125f;gain*=.5f){
     var q=Vector3.Lerp(p,reference[i],gain);
     var middle=Vector3.Lerp(p,q,.5f);
     if(Radius(q)<Skin(q)+gap||Radius(middle)<Skin(middle)+gap)continue;
     float threshold=Math.Max(CutPressure(p),gap)+1e-6f;
     if(CutPressure(q)>threshold||CutPressure(middle)>threshold)continue;
     proposal[i]=q;
     break;
    }
   }
   if(GuardRenderedWinding(proposal,target))(target,proposal)=(proposal,target);
   // Maintain the author's fold continuity where the receiving shell ends.
   // A welded edge may still lengthen after the earlier contact passes;
   // at an aperture that can expose a different face of the inner garment.
   var open=new bool[points.Length];
   for(int i=0;i<points.Length;i++){
    open[i]=OuterRadius(reference[i])<=.025f||OuterRadius(target[i])<=.025f;
   }
   var backoff=new float[points.Length];
   float ExposedStrain(Vector3[] pose){
    float total=0;
    foreach(var edge in geometry.Edges){
     int a=edge.A,b=edge.B;
     if(!open[a]&&!open[b])continue;
     float rest=Vector3.Distance(reference[a],reference[b]);
     if(rest<=1e-6f)continue;
     float excess=Math.Max(0,Vector3.Distance(pose[a],pose[b])-rest*(1+strainLimit));
     total+=excess*excess;
    }
    return total;
   }
   for(int sweep=0;sweep<8;sweep++){
    Array.Clear(backoff);
    foreach(var edge in geometry.Edges){
     int a=edge.A,b=edge.B;
     if(!open[a]&&!open[b])continue;
     float rest=Vector3.Distance(reference[a],reference[b]);
     float excess=Vector3.Distance(target[a],target[b])-rest*(1+strainLimit);
     if(rest<=1e-6f||excess<=1e-6f)continue;
     void Relieve(int i,int j){
      if(pinned[i])return;
      var pulled=reference[i]-target[i];
      var axis=target[j]-target[i];
      if(Vector3.Dot(pulled,axis)<=0||pulled.sqrMagnitude<=1e-12f)return;
      backoff[i]=Math.Max(backoff[i],Math.Min(.65f,excess/pulled.magnitude));
     }
     Relieve(a,b);Relieve(b,a);
    }
    if(!backoff.Any(weight=>weight>0))break;
    float start=ExposedStrain(target);
    bool accepted=false;
    for(float step=1;step>=.125f;step*=.5f){
     Array.Copy(target,proposal,target.Length);
     for(int i=0;i<target.Length;i++){
      if(backoff[i]<=0)continue;
      var p=target[i];var q=Vector3.Lerp(p,reference[i],backoff[i]*step);
      var mid=Vector3.Lerp(p,q,.5f);
      if(Radius(q)<Skin(q)+gap||Radius(mid)<Skin(mid)+gap)continue;
      float limit=Math.Max(CutPressure(p),gap)+1e-6f;
      if(CutPressure(q)>limit||CutPressure(mid)>limit)continue;
      proposal[i]=q;
     }
     if(!GuardRenderedWinding(proposal,target)||ExposedStrain(proposal)>=start-1e-10f)continue;
     (target,proposal)=(proposal,target);accepted=true;break;
    }
    if(!accepted)break;
   }
  }
  var positions=inner.basis.Select((p,i)=>p+(target[geometry.Weld[i]]-points[geometry.Weld[i]])).ToArray();
  var normals=new Vector3[positions.Length];var tri=geometry.Triangles;
  for(int j=0;j<tri.Length;j+=3){
   int a=tri[j],b=tri[j+1],c=tri[j+2];
   var old=Vector3.Cross(inner.basis[b]-inner.basis[a],inner.basis[c]-inner.basis[a]);
   var face=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
   if(old.sqrMagnitude<=1e-14f||face.sqrMagnitude<=1e-14f)continue;
   if(Vector3.Dot(old,face)<0)return inner;
   var rotate=Quaternion.FromToRotation(old,face);
   normals[a]+=rotate*inner.normals[a];normals[b]+=rotate*inner.normals[b];normals[c]+=rotate*inner.normals[c];
  }
  for(int i=0;i<normals.Length;i++)normals[i]=normals[i].sqrMagnitude>1e-10f?normals[i].normalized:inner.normals[i];
  return Part.CreateResult(inner,positions,normals,inner.Name+"_Covered");
 }
 static bool RenderedTurnover(Part source,GarmentTopology59.Geometry geometry,int face,Vector3[] pose){
  var triangles=geometry.Triangles;
  int a=triangles[face],b=triangles[face+1],c=triangles[face+2];
  Vector3 Point(int vertex){
   int shared=geometry.Weld[vertex];
   return source.basis[vertex]+(pose[shared]-geometry.Points[shared]);
  }
  var before=Vector3.Cross(source.basis[b]-source.basis[a],source.basis[c]-source.basis[a]);
  var origin=Point(a);
  var after=Vector3.Cross(Point(b)-origin,Point(c)-origin);
  return before.sqrMagnitude>1e-14f&&after.sqrMagnitude>1e-14f&&Vector3.Dot(before,after)<0;
 }
 static bool KeepRenderedWinding(Part source,GarmentTopology59.Geometry geometry,Vector3[] pose,Vector3[] stable){
  bool[] attenuate=null;
  var triangles=geometry.Triangles;
  for(int pass=0;pass<=16;pass++){
   if(attenuate!=null)Array.Clear(attenuate);
   bool inverted=false;
   for(int f=0;f<triangles.Length;f+=3){
    if(!RenderedTurnover(source,geometry,f,pose))continue;
    if(pass==16)return false;
    inverted=true;
    attenuate??=new bool[pose.Length];
    for(int corner=0;corner<3;corner++)attenuate[geometry.Weld[triangles[f+corner]]]=true;
   }
   if(!inverted)return true;
   for(int i=0;i<pose.Length;i++)
    if(attenuate[i])pose[i]=pass==15?stable[i]:Vector3.Lerp(stable[i],pose[i],.5f);
  }
  return false;
 }
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<(string,Part),Part>>>>> settledInner=new();
 public static Part FitLowerLip(Part inner,Part outer,Part body,Part source,bool[] flexible,bool placementOnly=false,bool sizeAlreadyPlaced=false){
  if((!placementOnly&&ReferenceEquals(inner,source))||source.basis.Length!=inner.basis.Length||
    (flexible!=null&&flexible.Length!=inner.Topology.Length))return inner;
  var geometry=GarmentTopology59.GeometryFor(inner);
  var original=geometry.Points;
  var pose=(Vector3[])original.Clone();
  var rest=new Vector3[pose.Length];
  for(int v=0;v<geometry.Weld.Length;v++)rest[geometry.Weld[v]]=source.basis[v];
  var pinned=new bool[pose.Length];
  if(flexible!=null)for(int slot=0;slot<flexible.Length;slot++)if(!flexible[slot])
   foreach(int vertex in inner.Topology[slot])pinned[geometry.Weld[vertex]]=true;
  var indices=new List<int>[pose.Length];
  var faces=geometry.Faces;
  for(int i=0;i<faces.Length;i+=3)for(int j=0;j<3;j++)
   (indices[faces[i+j]]??=new()).Add(i);
  var receiving=recesses.GetValue(outer,p=>new Recess(p));
  var floor=recesses.GetValue(body,p=>new Recess(p));
  const float gap=.0025f,reach=.025f;
  float Radius(Vector3 p)=>new Vector2(p.x,p.z).magnitude;
  Vector3 FaceNormal(Vector3[] vertices,int at)=>
   Vector3.Cross(vertices[faces[at+1]]-vertices[faces[at]],vertices[faces[at+2]]-vertices[faces[at]]);
  float Pressure(Vector3 p){
   float radius=Radius(p);
   if(radius<=.025f||receiving.Touch(p,false,null,skin:true)>.025f)return 0;
   var inward=new Vector3(-p.x,0,-p.z)/radius;
   var side=new Vector3(inward.z,0,-inward.x);
   var rise=inward+Vector3.up*.28f;
   // Use the final covering geometry and require contiguous oblique support.
   // The rule does not assign coverage to the open area beyond the lip.
   float center=receiving.FirstProjection(p,rise,.001f,reach);
   if(!float.IsFinite(center))return 0;
   float left=receiving.FirstProjection(p,rise-side*.55f,.001f,reach);
   float right=receiving.FirstProjection(p,rise+side*.55f,.001f,reach);
   return float.IsFinite(left)&&float.IsFinite(right)?Math.Max(center,Math.Max(left,right)):0;
  }
  var travel=new float[pose.Length];
  foreach(var e in geometry.Edges){
   travel[e.A]=Math.Max(travel[e.A],Radius(rest[e.B])-Radius(original[e.B]));
   travel[e.B]=Math.Max(travel[e.B],Radius(rest[e.A])-Radius(original[e.A]));
  }
  bool changed=false;
  var outerBounds=outer.CachedBounds;
  float lip=outerBounds.min.y;
  float shortDrapeLimit=.125f*Math.Min(outerBounds.size.y,source.CachedBounds.size.y);
  float extension=lip-source.CachedBounds.min.y;
  if(!sizeAlreadyPlaced&&extension>=.008f&&extension<=shortDrapeLimit){
   // Use the lowest continuous ring of the already placed outer cloth.
   // Following the ring from underneath avoids folding a soft hem up into
   // a narrow line. An unsupported opening provides no shaping constraint.
   const int sectors=64;
   var rim=new (float Height,float Radius)[sectors];
   for(int s=0;s<sectors;s++){
    float bearing=s*(MathF.Tau/sectors);
    var direction=new Vector3(MathF.Sin(bearing),0,MathF.Cos(bearing));
    var offset=new Vector3(direction.z,0,-direction.x)*.004f;
    for(float height=lip+.004f;height<=lip+shortDrapeLimit;height+=.004f){
     var p=direction*.10f+Vector3.up*height;
     float middle=receiving.Touch(p,false,null,skin:true);
     float a=receiving.Touch(p+offset,false,null,skin:true),b=receiving.Touch(p-offset,false,null,skin:true);
     if(Math.Min(middle,Math.Min(a,b))<=.025f||receiving.Touch(p+Vector3.up*.004f,false,null,skin:true)<=.025f)continue;
     rim[s]=(height,Math.Max(middle,Math.Max(a,b)));break;
    }
   }
   var sectionRatios=new float[sectors];
   Array.Fill(sectionRatios,1f);
   int Sector(Vector3 p){
    float angle=MathF.Atan2(p.x,p.z)*(sectors/MathF.Tau);
    if(angle<0)angle+=sectors;
    return (int)angle%sectors;
   }
   for(int i=0;i<rest.Length;i++){
    if(pinned[i]||rest[i].y>lip+shortDrapeLimit*.35f)continue;
    int sector=Sector(rest[i]);
    float radius=Radius(rest[i]),available=rim[sector].Radius-gap;
    if(radius>.025f&&available>.025f)
     sectionRatios[sector]=Math.Min(sectionRatios[sector],available/radius);
   }
   var represented=sectionRatios.Where(r=>r<.99f).OrderBy(r=>r).ToArray();
   var fitted=(Vector3[])pose.Clone();
   if(rim.Count(section=>section.Radius>.025f)>=sectors*7/8&&represented.Length>=sectors/8){
    float scale=Math.Clamp(represented[represented.Length/3],.38f,1);
    float transition=.30f*inner.CachedBounds.size.y;
    // Transport the authored edge and neighboring folds together. Using
    // the already-compressed vertices as the new reference compounds
    // flattening at the lip, even if every local move is individually valid.
    var target=(Vector3[])pose.Clone();
    for(int i=0;i<pose.Length;i++){
     var p=pose[i];var authored=rest[i];
     float radius=Radius(authored);
     if(pinned[i]||radius<=.025f||p.y>lip+transition)continue;
     int sector=Sector(authored);
     var a=rim[sector];var b=rim[(sector+1)%sectors];
     float coverage=a.Radius>.025f&&b.Radius>.025f?1:0;
     if(coverage==0){
      int left=1,right=1;
      while(left<7&&rim[(sector+sectors-left)%sectors].Radius<=.025f)left++;
      while(right<7&&rim[(sector+right)%sectors].Radius<=.025f)right++;
      if(left+right<=7)coverage=Mathf.SmoothStep(.42f,.86f,1-(Math.Min(left,right)-1)/3f);
     }
     if(coverage<=0)continue;
     float weight=1f-Mathf.SmoothStep(0,1,Math.Clamp((authored.y-lip)/transition,0,1));
     var resized=new Vector3(authored.x*Mathf.Lerp(1,scale,coverage),authored.y,authored.z*Mathf.Lerp(1,scale,coverage));
     var placed=Vector3.Lerp(p,resized,weight);
     float bodyRadius=floor.Touch(placed,false,null,skin:true);
     if(bodyRadius>.025f&&Radius(placed)<bodyRadius+gap)continue;
     target[i]=placed;
    }
    // Prefer the coherent authored fold motion. A single-vertex move can be
    // blocked by its adjacent faces even when their shared motion is valid.
    var coherent=(Vector3[])target.Clone();
    if(KeepRenderedWinding(inner,geometry,coherent,pose))fitted=coherent;
    else{
     var moving=Enumerable.Range(0,pose.Length).Where(i=>(target[i]-pose[i]).sqrMagnitude>1e-12f)
      .OrderByDescending(i=>(target[i]-pose[i]).sqrMagnitude).ToArray();
     if(moving.Length!=0)AdvanceLinkedVertices(inner.basis,source.basis,geometry,pose,target,fitted,moving);
    }
   }
   if(!fitted.SequenceEqual(pose)){pose=fitted;changed=true;}
  }
  if(!placementOnly)for(int i=0;i<pose.Length;i++){
   if(pinned[i]||travel[i]<2*gap||receiving.Touch(rest[i],false,null,skin:true)<=.025f)continue;
   var p=pose[i];
   float pressure=Pressure(p);
   if(pressure<=0)continue;
   var inward=new Vector3(-p.x,0,-p.z).normalized;
   float amount=Math.Min(reach,Math.Min(pressure+gap,travel[i]+gap));
   for(float gain=1;gain>=.125f;gain*=.5f){
    var q=p+inward*(gain*amount);
    float skin=floor.Touch(q,false,null,skin:true);
    if(skin>.025f&&Radius(q)<skin+gap)continue;
    pose[i]=q;
    if(!(indices[i]?.Any(at=>Vector3.Dot(FaceNormal(original,at),FaceNormal(pose,at))<0)??false)){
     changed=true;break;
    }
    pose[i]=p;
   }
  }
  if(!changed||!KeepRenderedWinding(inner,geometry,pose,original)||pose.SequenceEqual(original))return inner;
  var positions=inner.basis.Select((p,i)=>p+pose[geometry.Weld[i]]-original[geometry.Weld[i]]).ToArray();
  var normals=new Vector3[positions.Length];var triangles=geometry.Triangles;
  for(int j=0;j<triangles.Length;j+=3){
   int a=triangles[j],b=triangles[j+1],c=triangles[j+2];
   var before=Vector3.Cross(inner.basis[b]-inner.basis[a],inner.basis[c]-inner.basis[a]);
   var after=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
   if(before.sqrMagnitude<=1e-14f||after.sqrMagnitude<=1e-14f)continue;
   if(Vector3.Dot(before,after)<0)return inner;
   var rotate=Quaternion.FromToRotation(before,after);
   normals[a]+=rotate*inner.normals[a];normals[b]+=rotate*inner.normals[b];normals[c]+=rotate*inner.normals[c];
  }
  for(int i=0;i<normals.Length;i++)normals[i]=normals[i].sqrMagnitude>1e-10f?normals[i].normalized:inner.normals[i];
  return Part.CreateResult(inner,positions,normals,inner.Name+"_LowerLipFit");
 }
 public static Part SettleCoveredPair(Part inner,Part outer,Part body,Part completeBody,bool[] flexible=null,Part source=null){
  var entries=settledInner.GetOrCreateValue(inner).GetOrCreateValue(outer).GetOrCreateValue(body).GetOrCreateValue(completeBody);
  string key=flexible==null?"cloth":string.Concat(flexible.Select(canMove=>canMove?'1':'0'));
  var identity=(key,source??inner);
  if(!entries.TryGetValue(identity,out var result))
   entries[identity]=result=SettleCoveredInner(inner,outer,body,completeBody,flexible,identity.Item2);
  return result;
 }

 // Later contact may move an already hidden fold, but cannot expose it
 // through a region that was completely covered by a committed outer face.
 internal static Part PreserveCommittedCoverage(Part current,Part proposed,IReadOnlyList<Part> covers){
  if(current.basis.Length!=proposed.basis.Length||covers.Count==0)return proposed;
  var topology=GarmentTopology59.GeometryFor(current);
  var corners=topology.Triangles;
  var start=current.basis;var end=proposed.basis;
  var constrained=new bool[topology.Points.Length];
  var surfaces=covers.Where(cover=>cover.CachedBounds.Intersects(current.CachedBounds))
   .Select(cover=>recesses.GetValue(cover,part=>new Recess(part))).ToArray();
  if(surfaces.Length==0)return proposed;
  var candidates=new HashSet<int>();
  for(int i=0;i<corners.Length;i+=3){
   int a=corners[i],b=corners[i+1],c=corners[i+2];
   if((start[a]-end[a]).sqrMagnitude+(start[b]-end[b]).sqrMagnitude+(start[c]-end[c]).sqrMagnitude<1e-10f)continue;
   var middle=(start[a]+start[b]+start[c])/3f;
   var radial=new Vector3(middle.x,0,middle.z).normalized;
   if(radial.sqrMagnitude<.5f)continue;
   var side=new Vector3(radial.z,0,-radial.x);
   for(int sweep=-1;sweep<=1;sweep++){
    var view=(radial+Vector3.up*.28f+side*(.55f*sweep)).normalized;
    if(!surfaces.Any(cover=>cover.CoversVisibleContactFootprint(start[a],start[b],start[c],view,0,candidates)))continue;
    if(surfaces.Any(cover=>cover.CoversVisibleContactFootprint(end[a],end[b],end[c],view,0,candidates)))continue;
    constrained[topology.Weld[a]]=constrained[topology.Weld[b]]=constrained[topology.Weld[c]]=true;
    break;
   }
  }
  if(!constrained.Any(t=>t))return proposed;
  var target=(Vector3[])topology.Points.Clone();
  for(int i=0;i<start.Length;i++){
   int weld=topology.Weld[i];
   if(!constrained[weld])target[weld]=topology.Points[weld]+(end[i]-start[i]);
  }
  GarmentTopology59.GuardTurnovers(topology.Points,target,topology.Faces,stablePose:topology.Points,iterations:24);
  var positions=new Vector3[start.Length];var normals=new Vector3[start.Length];
  for(int i=0;i<start.Length;i++){
   int weld=topology.Weld[i];
   var delta=target[weld]-topology.Points[weld];
   positions[i]=start[i]+delta;
   normals[i]=(positions[i]-end[i]).sqrMagnitude<1e-10f?proposed.normals[i]:current.normals[i];
  }
  return Part.CreateResult(proposed,positions,normals,proposed.Name+"_CommittedCoverage");
 }

 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<string,Part>>>>> coveredMixedFits=new();
 public static Part FitCoveredUnderlayer(Part inner,Part outer,Part wornBody,Part completeBody,bool[] flexibleSlots=null){
  if(inner==null||outer==null||wornBody==null||completeBody==null)return inner;
  if(flexibleSlots!=null){
   var fits=coveredMixedFits.GetOrCreateValue(inner).GetOrCreateValue(outer).GetOrCreateValue(wornBody).GetOrCreateValue(completeBody);
   string mask=string.Concat(flexibleSlots.Select(canMove=>canMove?'1':'0'));
   if(!fits.TryGetValue(mask,out var covered))
    fits[mask]=covered=ShareSections(inner,new[]{outer},wornBody,false,out _,completeBody,flexibleSlots,normalContact:true);
   return covered;
  }
  var byOuter=coveredFits.GetOrCreateValue(inner);
  var byWorn=byOuter.GetOrCreateValue(outer);
  var byComplete=byWorn.GetOrCreateValue(wornBody);
  return byComplete.GetValue(completeBody,full=>ShareSections(inner,new[]{outer},wornBody,false,out _,full,normalContact:true));
 }
}



// Wardrobe-change solver for owned opaque outer cloth. Constraints follow
// connected fabric across material boundaries and leave the support intact.
static class GarmentTopology59 {
 internal readonly record struct Edge(int A,int B,float Length);
 internal sealed class Geometry {
  public readonly Vector3[] Points;
  public readonly int[] Weld,Triangles,Faces;
  public readonly bool[] Boundary;
  public readonly Edge[] Edges;
  public Geometry(Part source):this(source.basis,ReadTriangles(source)){}
  internal Geometry(Vector3[] vertices,int[] triangles){
   var points=new List<Vector3>();
   var inputs=new Dictionary<(int,int,int),int>();
   Weld=new int[vertices.Length];
   for(int i=0;i<Weld.Length;i++){
    var p=vertices[i];var key=(Mathf.RoundToInt(p.x*100000),Mathf.RoundToInt(p.y*100000),Mathf.RoundToInt(p.z*100000));
    if(!inputs.TryGetValue(key,out int id)){id=points.Count;inputs.Add(key,id);points.Add(p);}
    Weld[i]=id;
   }
   Points=points.ToArray();
   Triangles=triangles;
   Faces=Triangles.Select(i=>Weld[i]).ToArray();
   var links=new Dictionary<(int,int),int>();
   for(int i=0;i<Faces.Length;i+=3)for(int j=0;j<3;j++){
    int a=Faces[i+j],b=Faces[i+(j+1)%3];
    if(a==b)continue;
    var edge=(Math.Min(a,b),Math.Max(a,b));
    links[edge]=links.GetValueOrDefault(edge)+1;
   }
   Edges=links.Keys.Select(e=>new Edge(e.Item1,e.Item2,Vector3.Distance(Points[e.Item1],Points[e.Item2]))).ToArray();
   Boundary=new bool[Points.Length];
   foreach(var (edge,count) in links)if(count==1){Boundary[edge.Item1]=true;Boundary[edge.Item2]=true;}
  }
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Part,Geometry> geometries=new();
 internal static int[] ReadTriangles(Part source)=>source.ReadNativeIndices().SelectMany(x=>x).ToArray();
 internal static bool TryGetGeometry(Part source,out Geometry geometry)=>geometries.TryGetValue(source,out geometry);
 internal static void InstallGeometry(Part source,Geometry geometry)=>geometries.GetValue(source,_=>geometry);
 internal static Geometry GeometryFor(Part source)=>geometries.GetValue(source,part=>new Geometry(part));
 internal static int GuardTurnovers(Vector3[] original,Vector3[] fitted,int[] triangles,float[] release=null,Vector3[] stablePose=null,int iterations=8){
  var attenuate=new bool[fitted.Length];
  Vector3[] translation=null;int[] contributors=null;
  int repaired=0;
  for(int iteration=0;iteration<iterations;iteration++){
   Array.Clear(attenuate);int bad=0;
   if(translation!=null){Array.Clear(translation);Array.Clear(contributors);}
   for(int i=0;i<triangles.Length;i+=3){
    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
    var old=Vector3.Cross(original[b]-original[a],original[c]-original[a]);
    var next=Vector3.Cross(fitted[b]-fitted[a],fitted[c]-fitted[a]);
    if(old.sqrMagnitude<1e-14f||next.sqrMagnitude<1e-14f||Vector3.Dot(old,next)>=0)continue;
    bad++;
    if(release==null||release[a]<.999f||release[b]<.999f||release[c]<.999f){attenuate[a]=attenuate[b]=attenuate[c]=true;continue;}
    // A free fold can translate together without pulling one corner back through its support.
    translation??=new Vector3[fitted.Length];contributors??=new int[fitted.Length];
    var delta=((fitted[a]-original[a])+(fitted[b]-original[b])+(fitted[c]-original[c]))/3;
    translation[a]+=delta;translation[b]+=delta;translation[c]+=delta;
    contributors[a]++;contributors[b]++;contributors[c]++;
   }
   if(bad==0)break;
   if(iteration==0)repaired=bad;
   for(int i=0;i<fitted.Length;i++){
    if(attenuate[i])fitted[i]=iteration==iterations-1&&stablePose!=null?stablePose[i]:Vector3.Lerp(stablePose?[i]??original[i],fitted[i],iterations>8?.50f:.60f);
    else if(contributors!=null&&contributors[i]>0)fitted[i]=original[i]+translation[i]/contributors[i];
   }
  }
  return repaired;
 }
}
