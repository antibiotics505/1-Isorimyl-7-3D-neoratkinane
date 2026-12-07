using System.Diagnostics;
using System.Runtime.CompilerServices;
using UnityEngine;
namespace RatkinFacePlaybackTest;

// Computed by the existing outfit Build, after authored/automatic variants and
// the actual wearing body have been selected. No mesh access in the draw path.
static class HandPlacement {
 public sealed record Result(Vector3 SidesLeft,Vector3 SidesRight,Vector3 FoldedLeft,Vector3 FoldedRight,bool PreferFolded,int Triangles,double BuildMs,long BuildBytes,Part[] Sources){
  public Vector3 MotionLeft,MotionRight,MotionFoldedLeft,MotionFoldedRight,NarrowLeft,NarrowRight,CrawlLeft,CrawlRight,RaisedLeft,RaisedRight,RunLeft,RunRight;
  public Vector3 SleepLowLeft,SleepLowRight,SleepHighLeft,SleepHighRight;
  public float TransitFront,TransitLeftX,TransitRightX,WorkFront,Scale,Radius;public Vector3 BodySize,MotionScale;
 }
 internal sealed record DetachedPart(Vector3[] Vertices,int[][] SubMeshIndices);
 static readonly ConditionalWeakTable<Part,int[][]> cachedSubMeshIndices=new();
 static readonly ConditionalWeakTable<Part,Dictionary<bool,Result>> baseBodyPlacements=new();
 internal static int[][] ReadSubMeshIndices(Part part)=>part.ReadNativeIndices();
 internal static DetachedPart CaptureDetached(Part part)=>new(part.basis,ReadSubMeshIndices(part));
 internal static Result BaseBodyPlacement(Part body,Part baseBody,bool folded,float handRadius,Vector3 bodySize){
  var byFolded=baseBodyPlacements.GetOrCreateValue(body);
  if(byFolded.TryGetValue(folded,out var existing)&&existing.Radius==handRadius&&existing.BodySize==bodySize)return existing;
  var built=Build(body,Array.Empty<Part>(),folded,handRadius,bodySize);
  byFolded[folded]=built;
  return built;
 }
 public static int Builds,TriangleVisits;
 public static double BuildMilliseconds;
 const float Gap=.004f,ClothingOutline=.016f;
 public static Result Build(Part body,IReadOnlyList<Part> clothes,bool folded,float handRadius,Vector3 bodySize){
  var detachedClothes=new DetachedPart[clothes.Count];
  for(int i=0;i<clothes.Count;i++)detachedClothes[i]=CaptureDetached(clothes[i]);
  var sources=new Part[clothes.Count+1];
  sources[0]=body;
  for(int i=0;i<clothes.Count;i++)sources[i+1]=clothes[i];
  return BuildDetached(body.CachedBounds,HandPoses.BaseBody.CachedBounds.size,CaptureDetached(body),detachedClothes,folded,handRadius,bodySize,sources);
 }
 internal static Result BuildDetached(Bounds bounds,Vector3 baseSize,DetachedPart body,IReadOnlyList<DetachedPart> clothes,bool folded,float handRadius,Vector3 bodySize,Part[] sources=null){
  long start=Stopwatch.GetTimestamp(),bytes=GC.GetAllocatedBytesForCurrentThread();
  float scale=handRadius/HandPoses.CollisionRadius;
  var axis=new Vector3(scale,bodySize.y/baseSize.y,bodySize.z/baseSize.z);float h=bounds.size.y,y=bounds.min.y+h*.64f;
  // Rest just forward of the flank so both spheres read against the skirt in front view.
  var left=new Vector3(0,y,.75f*bodySize.z);var right=left;
  var frontLeft=new Vector3(-.038f*scale,y-.010f*scale,0);var frontRight=new Vector3(.038f*scale,y-.027f*scale,.030f*scale);
  float clearance=handRadius+ClothingOutline+Gap;
  // User permits partial embedding for folded hands. Keep the whole forward
  // hemisphere outside the garment (plus outline/gap), with a quarter-radius
  // reserve. Side poses still clear the full sphere.
  float foldedOffset=ClothingOutline+Gap+handRadius*.25f;
  float lowY=Math.Min(y,frontRight.y)-clearance,highY=Math.Max(y,frontLeft.y)+clearance;
  // Whole swept ranges, computed once with the selected outfit. Side hands
  // clear every depth in this height band, including the front transition.
  var motionLeft=new Vector3(0,y,.045f*scale);var motionRight=motionLeft;
  var motionFoldLeft=frontLeft;var motionFoldRight=frontRight;
  var narrowLeft=new Vector3(-.105f*scale,y-.020f*scale,0);var narrowRight=new Vector3(.105f*scale,y-.020f*scale,0);
  // Ahead of the visible head, not underneath it. Keep the shared head's full
  // overhang for Child too: its head is only 10% smaller, unlike its torso.
  var crawlLeft=new Vector3(-.14f*scale,bounds.max.y+HandPoses.HeadOverhang+handRadius+Gap,.20f);var crawlRight=new Vector3(.14f*scale,crawlLeft.y,.20f);
  var raisedLeft=new Vector3(-.080f*scale,y+.110f*scale,0);
  var raisedRight=new Vector3(.080f*scale,y+.090f*scale,0);
  // Resting hands are stationary. Query each sphere at its own height; a walk
  // sweep would leave an air gap when the figure lies on its back.
  var sleepLowLeft=new Vector3(-.078f*scale,y-.035f*axis.y,0);
  var sleepLowRight=new Vector3(.078f*scale,y-.035f*axis.y,0);
  var sleepHighLeft=new Vector3(-.064f*scale,y+.055f*axis.y,0);
  var sleepHighRight=new Vector3(.064f*scale,y+.055f*axis.y,0);
  var runLeft=narrowLeft;var runRight=narrowRight;
  float transit=0,transitLeft=0,transitRight=0,workFront=0;
  int visited=0;
  Visit(body);for(int c=0;c<clothes.Count;c++)Visit(clothes[c]);
  // Preserve the intentional hand-to-hand overlap and depth ordering.
  float front=Math.Max(frontLeft.z,frontRight.z-.030f*scale);frontLeft.z=front;frontRight.z=front+.030f*scale;
  double ms=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
  lock(typeof(HandPlacement)){Builds++;TriangleVisits+=visited;BuildMilliseconds+=ms;}
  float motionFront=Math.Max(motionFoldLeft.z,motionFoldRight.z);
  motionFoldLeft.z=motionFront;motionFoldRight.z=motionFront+.030f*scale;
  return new(left,right,frontLeft,frontRight,folded,visited,ms,GC.GetAllocatedBytesForCurrentThread()-bytes,sources){
   SleepLowLeft=sleepLowLeft,SleepLowRight=sleepLowRight,SleepHighLeft=sleepHighLeft,SleepHighRight=sleepHighRight,
   Scale=scale,Radius=handRadius,BodySize=bodySize,MotionScale=axis,WorkFront=workFront,TransitLeftX=transitLeft,TransitRightX=transitRight,RunLeft=runLeft,RunRight=runRight,MotionLeft=motionLeft,MotionRight=motionRight,MotionFoldedLeft=motionFoldLeft,MotionFoldedRight=motionFoldRight,
   RaisedLeft=raisedLeft,RaisedRight=raisedRight,NarrowLeft=narrowLeft,NarrowRight=narrowRight,CrawlLeft=crawlLeft,CrawlRight=crawlRight,TransitFront=Math.Max(transit,Math.Max(crawlLeft.z,crawlRight.z))};

  // The skirt slopes through coarse triangle boxes. Refine only boxes that
  // can still move a side hand outwards, preserving the full sphere clearance.
  // This is outfit-build work, not a mesh change or a draw-time collision query.
  void RefineSide(Vector3 a,Vector3 b,Vector3 c,Vector3 low,Vector3 high,int depth){
   var restLow=low-Vector3.Scale(new Vector3(0,.055f,.035f),axis);var restHigh=high+new Vector3(0,0,.003f*axis.z);
   SideLimits(left,restLow,restHigh,clearance,out var l,out var r);
   if(l<=-left.x&&r<=right.x)return;
   var size=high-low;
   if(depth>=8||Math.Max(size.x,Math.Max(size.y,size.z))<=.004f*scale){left.x=Math.Min(left.x,-l);right.x=Math.Max(right.x,r);return;}
   var ab=(a+b)*.5f;var bc=(b+c)*.5f;var ca=(c+a)*.5f;
   Sub(a,ab,ca);Sub(ab,b,bc);Sub(ca,bc,c);Sub(ab,bc,ca);
   void Sub(Vector3 x,Vector3 y,Vector3 z)=>RefineSide(x,y,z,Vector3.Min(x,Vector3.Min(y,z)),Vector3.Max(x,Vector3.Max(y,z)),depth+1);
  }
  void Visit(DetachedPart part){
   var vertices=part.Vertices;
   var subs=part.SubMeshIndices;
   for(int sub=0;sub<subs.Length;sub++){
   var triangles=subs[sub];
   for(int i=0;i<triangles.Length;i+=3){
    if((i&3071)==0)SolvePacer59.PaceWorker();
    var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
    var low=Vector3.Min(a,Vector3.Min(b,c));var high=Vector3.Max(a,Vector3.Max(b,c));visited++;
    if(high.y>=bounds.min.y+h*.35f-clearance&&low.y<=bounds.min.y+h*.95f+clearance)workFront=Math.Max(workFront,high.z+clearance);
    if(high.y>=y-.10f*axis.y-clearance&&low.y<=y+.13f*axis.y+clearance){
     transitLeft=Math.Min(transitLeft,low.x-clearance);transitRight=Math.Max(transitRight,high.x+clearance);
    }
    // Query the local skirt edge at the hand's own height/depth. The old
    // all-depth maximum belongs only to a transition around the torso.
    RefineSide(a,b,c,low,high,0);
    var sideLow=low-new Vector3(0,.095f*axis.y,Math.Max(.090f*axis.z,left.z-motionLeft.z+.035f*axis.z));var sideHigh=high+Vector3.Scale(new Vector3(0,.012f,.090f),axis);
    SideLimits(motionLeft,sideLow,sideHigh,clearance,out var l,out var r);
    motionLeft.x=Math.Min(motionLeft.x,-l);motionRight.x=Math.Max(motionRight.x,r);
    // Idle front poses need their own small sweep; running must not force
    // a resting sphere out to the most distant point of a high gait stroke.
    var sweptLow=low-Vector3.Scale(new Vector3(.018f,.035f,0),axis);var sweptHigh=high+Vector3.Scale(new Vector3(.018f,.035f,0),axis);
    motionFoldLeft.z=Math.Max(motionFoldLeft.z,Outside(motionFoldLeft,sweptLow,sweptHigh,false,1,clearance,foldedOffset));
    motionFoldRight.z=Math.Max(motionFoldRight.z,Outside(motionFoldRight,sweptLow,sweptHigh,false,1,clearance,foldedOffset));
    var narrowLow=low-Vector3.Scale(new Vector3(.015f,.045f,0),axis);var narrowHigh=high+Vector3.Scale(new Vector3(.015f,.045f,0),axis);
    narrowLeft.z=Math.Max(narrowLeft.z,Outside(narrowLeft,narrowLow,narrowHigh,false,1,clearance));
    narrowRight.z=Math.Max(narrowRight.z,Outside(narrowRight,narrowLow,narrowHigh,false,1,clearance));
    var runLow=low-Vector3.Scale(new Vector3(.015f,.095f,0),axis);var runHigh=high+Vector3.Scale(new Vector3(.015f,.010f,0),axis);
    runLeft.z=Math.Max(runLeft.z,Outside(runLeft,runLow,runHigh,false,1,clearance));
    runRight.z=Math.Max(runRight.z,Outside(runRight,runLow,runHigh,false,1,clearance));
    var raisedLow=low-Vector3.Scale(new Vector3(.020f,.055f,0),axis);var raisedHigh=high+Vector3.Scale(new Vector3(.020f,.055f,0),axis);
    raisedLeft.z=Math.Max(raisedLeft.z,Outside(raisedLeft,raisedLow,raisedHigh,false,1,clearance));
    raisedRight.z=Math.Max(raisedRight.z,Outside(raisedRight,raisedLow,raisedHigh,false,1,clearance));
    if(high.y>=sleepLowLeft.y-clearance&&low.y<=sleepHighLeft.y+clearance){
     sleepLowLeft.z=Math.Max(sleepLowLeft.z,Outside(sleepLowLeft,low,high,false,1,clearance));
     sleepLowRight.z=Math.Max(sleepLowRight.z,Outside(sleepLowRight,low,high,false,1,clearance));
     sleepHighLeft.z=Math.Max(sleepHighLeft.z,Outside(sleepHighLeft,low,high,false,1,clearance));
     sleepHighRight.z=Math.Max(sleepHighRight.z,Outside(sleepHighRight,low,high,false,1,clearance));
    }
    // Crawl movement stays ahead of the head; only moves farther forward and
    // away from the body. Query its full perpendicular sweep once per outfit.
    var crawlLow=low-Vector3.Scale(new Vector3(.010f,.050f,0),axis);var crawlHigh=high+Vector3.Scale(new Vector3(.010f,.050f,0),axis);
    crawlLeft.z=Math.Max(crawlLeft.z,Outside(crawlLeft,crawlLow,crawlHigh,false,1,clearance));
    crawlRight.z=Math.Max(crawlRight.z,Outside(crawlRight,crawlLow,crawlHigh,false,1,clearance));
    if(high.y>=y-.10f*axis.y-clearance&&low.y<=crawlLeft.y+clearance)transit=Math.Max(transit,high.z+clearance);
    if(high.y<lowY||low.y>highY)continue;
    frontLeft.z=Math.Max(frontLeft.z,Outside(frontLeft,low,high,false,1,clearance,foldedOffset));
    frontRight.z=Math.Max(frontRight.z,Outside(frontRight,low,high,false,1,clearance,foldedOffset));
   }
   }
  }
 }
 // Every triangle lies inside its box. The swept sphere is outside that box
 // once its centre exceeds the box support plus the circular cross-section.
 // Using the whole perpendicular disk (including top/bottom) avoids the old
 // single-height envelope mistake. Folded poses protect the forward half-ball;
 // the user explicitly allows its rear half to enter clothing.
 // The two side centres have equal height and depth. Only x is solved independently.
 static void SideLimits(Vector3 p,Vector3 low,Vector3 high,float r,out float left,out float right){
  float d2=PerpendicularSquared(p,low,high,true);
  if(d2>=r*r){left=right=0;return;}
  float extent=MathF.Sqrt(r*r-d2);
  left=-low.x+extent;right=high.x+extent;
 }
 static float PerpendicularSquared(Vector3 p,Vector3 low,Vector3 high,bool sideways){
  float dy=Math.Max(low.y-p.y,Math.Max(0,p.y-high.y));
  float q=sideways?p.z:p.x,lo=sideways?low.z:low.x,hi=sideways?high.z:high.x;
  float dq=Math.Max(lo-q,Math.Max(0,q-hi));
  return dy*dy+dq*dq;
 }
 static float Outside(Vector3 p,Vector3 low,Vector3 high,bool sideways,int sign,float r,float frontOffset=-1){
  float d2=PerpendicularSquared(p,low,high,sideways);
  if(d2>=r*r)return 0;
  float along=sideways?(sign>0?high.x:-low.x):high.z;
  return along+(frontOffset>=0?frontOffset:MathF.Sqrt(r*r-d2));
 }
}
