using UnityEngine;
namespace RatkinFacePlaybackTest;

// Build once per immutable garment fit. Runtime queries are four table reads,
// independent of garment triangle count. Multiple worn pieces use the union.
sealed partial class GarmentEnvelope59 {
 const int H=64,A=64;
 static readonly Vector2[] AngleDirs=BuildAngleDirs();
 static Vector2[] BuildAngleDirs(){
  var dirs=new Vector2[A];
  for(int a=0;a<A;a++){float angle=2*MathF.PI*a/A;dirs[a]=new Vector2(MathF.Sin(angle),MathF.Cos(angle));}
  return dirs;
 }
 readonly float[] radius;readonly float[] innerRadius,surfaceRadius;readonly float low,high,step;
 readonly bool inferTailCover;
 public readonly float UnderHemExit;public readonly bool RearRootBarrier;
 public static int Builds;public static double BuildMilliseconds;
 public GarmentEnvelope59(Part part,bool coveredTailRoot=false,bool rearRootBarrier=false,bool fitSurface=false):this(part.basis,FlattenTopology(part.Topology),coveredTailRoot,rearRootBarrier,fitSurface,default) {}
 internal GarmentEnvelope59(Vector3[] v,int[] tri,bool coveredTailRoot,bool rearRootBarrier,bool fitSurface,CancellationToken cancel)
  :this(v,tri,coveredTailRoot,rearRootBarrier,fitSurface,cancel,null){}
 internal static int[] FlattenTopology(int[][] topology){
  int total=0;for(int i=0;i<topology.Length;i++)total+=topology[i].Length;
  var flat=new int[total];int offset=0;
  for(int i=0;i<topology.Length;i++){topology[i].CopyTo(flat,offset);offset+=topology[i].Length;}
  return flat;
 }
 internal static GarmentEnvelope59 BuildDetached(Vector3[] v,int[][] topology,bool? coveredTailRoot,bool rearRootBarrier,bool[] opaqueSlots,CancellationToken cancel){
  var flat=FlattenTopology(topology);
  if(coveredTailRoot.HasValue||rearRootBarrier||
     opaqueSlots!=null&&(opaqueSlots.Length!=topology.Length||!opaqueSlots.Any(opaque=>opaque)))
   return new GarmentEnvelope59(v,flat,coveredTailRoot??false,rearRootBarrier,false,cancel,null);
  bool[] solidFaces=null;
  if(opaqueSlots!=null&&!opaqueSlots.All(opaque=>opaque)){
   solidFaces=new bool[flat.Length/3];int face=0;
   for(int s=0;s<topology.Length;s++){
    bool opaque=opaqueSlots[s];int count=topology[s].Length/3;
    for(int k=0;k<count;k++)solidFaces[face++]=opaque;
   }
  }
  return new GarmentEnvelope59(v,flat,null,false,false,cancel,solidFaces);
 }

 // An omitted declaration can use the actual opaque cloth to decide whether
 // the tail root is covered. Explicit covers and legacy barriers keep their
 // existing behavior.
 internal static GarmentEnvelope59 FromClothing(Part part,bool? coveredTailRoot,bool rearRootBarrier,bool[] opaqueSlots)=>
  BuildDetached(part.basis,part.Topology,coveredTailRoot,rearRootBarrier,opaqueSlots,default);

 GarmentEnvelope59(Vector3[] v,int[] tri,bool? coveredTailRoot,bool rearRootBarrier,bool fitSurface,CancellationToken cancel,bool[] solidFaces){
  radius=new float[H*A];
  long start=System.Diagnostics.Stopwatch.GetTimestamp();
  float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
  for(int i=0;i<v.Length;i++){float py=v[i].y;if(py<lo)lo=py;if(py>hi)hi=py;}
  low=lo;high=hi;step=(high-low)/(H-1);
  RearRootBarrier=rearRootBarrier;
  inferTailCover=!coveredTailRoot.HasValue;
  bool traceRoot=coveredTailRoot!=false;
  UnderHemExit=traceRoot?low-.018f:float.NaN;
  innerRadius=traceRoot?new float[H*A]:null;
  Span<Vector2> cut=stackalloc Vector2[3];
  if(step>0){
   float invStep=1f/step;
   var dirs=AngleDirs;
   for(int i=0;i<tri.Length;i+=3){
    if((i&1023)==0){cancel.ThrowIfCancellationRequested();SolvePacer59.PaceWorker(cancel);}
    var p0=v[tri[i]];var p1=v[tri[i+1]];var p2=v[tri[i+2]];
    float minY=p0.y,maxY=p0.y;
    if(p1.y<minY)minY=p1.y;if(p1.y>maxY)maxY=p1.y;
    if(p2.y<minY)minY=p2.y;if(p2.y>maxY)maxY=p2.y;
    if(minY==maxY)continue;
    int hStart=Math.Max(0,(int)MathF.Ceiling((minY-low)*invStep)-1);
    int hEnd=Math.Min(H-1,(int)MathF.Floor((maxY-low)*invStep)+1);
    bool recordInner=traceRoot&&(solidFaces==null||solidFaces[i/3]);
    for(int h=hStart;h<=hEnd;h++){
     float y=low+h*step; // Actual triangle-plane intersections, not a guessed dress cone.
     int count=0;
     if((p0.y<=y&&p1.y>y)||(p1.y<=y&&p0.y>y)){float t=(y-p0.y)/(p1.y-p0.y);cut[count++]=new Vector2(p0.x+(p1.x-p0.x)*t,p0.z+(p1.z-p0.z)*t);}
     if((p1.y<=y&&p2.y>y)||(p2.y<=y&&p1.y>y)){float t=(y-p1.y)/(p2.y-p1.y);cut[count++]=new Vector2(p1.x+(p2.x-p1.x)*t,p1.z+(p2.z-p1.z)*t);}
     if(count<2&&((p2.y<=y&&p0.y>y)||(p0.y<=y&&p2.y>y))){float t=(y-p2.y)/(p0.y-p2.y);cut[count++]=new Vector2(p2.x+(p0.x-p2.x)*t,p2.z+(p0.z-p2.z)*t);}
     if(count!=2)continue;
     float c0x=cut[0].x,c0y=cut[0].y;
     float sx=cut[1].x-c0x,sy=cut[1].y-c0y;
     float c0CrossS=c0x*sy-c0y*sx;
     int rowOffset=h*A;
     for(int a=0;a<A;a++){
      var d=dirs[a];float cross=d.x*sy-d.y*sx;
      if(MathF.Abs(cross)<1e-8f)continue;
      float invCross=1f/cross;
      float r=c0CrossS*invCross;
      if(r<=0)continue;
      float t=(c0x*d.y-c0y*d.x)*invCross;
      if(t>=0&&t<=1){int index=rowOffset+a;if(r>radius[index])radius[index]=r;if(recordInner&&(innerRadius[index]==0||r<innerRadius[index]))innerRadius[index]=r;}
     }
    }
   }
  }
  // Dilate once, then interpolate at runtime. A max-of-four lookup itself is
  // discontinuous at cell boundaries and can make a sliding tail chatter.
  var raw=(float[])radius.Clone();
  if(fitSurface)surfaceRadius=raw;
  for(int h=0;h<H;h++)for(int a=0;a<A;a++)for(int dy=-1;dy<=1;dy++)for(int da=-1;da<=1;da++)radius[h*A+a]=Math.Max(radius[h*A+a],raw[Math.Clamp(h+dy,0,H-1)*A+(a+da+A)%A]);
  lock(typeof(GarmentEnvelope59)){Builds++;BuildMilliseconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;}
 }
 public float Radius(Vector3 p)=>Sample(radius,p);
 // Collision envelopes deliberately dilate openings. Fitting must sample the
 // actual surface instead: interpolation between cloth and an empty ray is
 // not a tiny-radius cloth surface and must not become an inflation constraint.
public float SurfaceRadius(Vector3 p)=>CoveredRadius(surfaceRadius,p);
 public float InsideRadius(Vector3 p)=>inferTailCover?CoveredRadius(innerRadius,p):Sample(innerRadius,p);
 float CoveredRadius(float[] values,Vector3 p){
  if(values==null||p.y<low||p.y>high||step<=0)return 0;
  float band=Math.Clamp((p.y-low)/step,0,H-1.001f);
  int h=(int)band;
  int a=AngleBin(p),b=(a+1)%A;
  if(values[h*A+a]<=.025f||values[h*A+b]<=.025f||
     values[(h+1)*A+a]<=.025f||values[(h+1)*A+b]<=.025f)return 0;
  return Sample(values,p);
 }
 static int AngleBin(Vector3 p)=>(int)AngleCoordinate(p)%A;
 static float AngleCoordinate(Vector3 p){
  float angle=MathF.Atan2(p.x,p.z);
  if(angle<0)angle+=2*MathF.PI;
  return angle*A/(2*MathF.PI);
 }
 internal bool TryTailExit(Vector3 root,out float exitY){
  exitY=UnderHemExit;
  if(!float.IsFinite(exitY))return false;
  float rootRadius=new Vector2(root.x,root.z).magnitude;
  if(!inferTailCover)return Radius(root)>rootRadius+.014f;
  if(CoveredRadius(innerRadius,root)<=rootRadius+.003f)return false;
  // Use the rear hem in the root's direction. A long side panel or a
  // transparent decoration cannot lower a usable rear opening.
  int row=(int)Math.Clamp((root.y-low)/step,0,H-1.001f);
  int a=AngleBin(root),b=(a+1)%A;
  for(;row>0;row--){
   int below=(row-1)*A;
   if(innerRadius[below+a]>.025f||innerRadius[below+b]>.025f)continue;
   exitY=low+row*step-.018f;
   break;
  }
  return true;
 }

 bool OutsideSampleHeight(float y)=>y<low-.008f||y>high+.008f;
 float Sample(float[] values,Vector3 p)=>
  OutsideSampleHeight(p.y)?0:SampleAtAngle(values,p.y,AngleCoordinate(p));
 internal static float MaxRadius(GarmentEnvelope59[] layers,Vector3 p){
  if(layers.Length==1)return Math.Max(0f,layers[0].Radius(p));
  // Each layer has its own height range and radius table, but the ray is shared.
  float angle=-1f,radius=0f;
  foreach(var layer in layers){
   if(layer.OutsideSampleHeight(p.y))continue;
   if(angle<0)angle=AngleCoordinate(p);
   radius=Math.Max(radius,layer.SampleAtAngle(layer.radius,p.y,angle));
  }
  return radius;
 }
 float SampleAtAngle(float[] values,float y,float fa){
  float fy=Math.Clamp((y-low)/step,0,H-1.001f);int h=(int)fy;
  int a=(int)fa%A,aa=(a+1)%A;
  float r0=Mathf.Lerp(values[h*A+a],values[h*A+aa],fa-a),r1=Mathf.Lerp(values[(h+1)*A+a],values[(h+1)*A+aa],fa-a);
  return Mathf.Lerp(r0,r1,fy-h);
 }
}

// Small constrained chain. Existing DG/gait angles define the desired pose;
// contact only corrects that pose. No mesh/triangle allocation during updates.
sealed class TailClearance59 {
 public static bool SuppressedForReview=default;
 public GarmentEnvelope59 RootCover;
 readonly Vector3[] desired=new Vector3[12],solved=new Vector3[12];readonly float[] length=new float[11];
 internal object ReviewPoints()=>new{desired=desired.Select(p=>new[]{p.x,p.y,p.z}).ToArray(),solved=solved.Select(p=>new[]{p.x,p.y,p.z}).ToArray(),length=(float[])length.Clone(),MaxPenetration,MaxLengthError,Contacts,Iterations};
 public float MaxPenetration,MaxLengthError;public int Contacts,Iterations;public static double Milliseconds;public static int Solves;public static long Allocated;
 public void Solve(GarmentEnvelope59[] envelopes,Matrix4x4[] world,Vector3 tip,float[] thickness,bool preserveLength=false){
  long started=System.Diagnostics.Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
  for(int b=0;b<11;b++)desired[b]=world[b].MultiplyPoint3x4(Vector3.zero);
  desired[11]=tip;Array.Copy(desired,solved,12);for(int b=0;b<11;b++)length[b]=(desired[b+1]-desired[b]).magnitude;
  Contacts=Iterations=0;MaxPenetration=MaxLengthError=0;RootCover=null;
  // The cape covers the root exit through inner clothing. Keep that hidden
  // proximal chain natural, and let it leave below the cape hem instead of
  // forcing it through the cape's back. The body anchor never moves.
  float exitY=float.PositiveInfinity;int fixedThrough=1;GarmentEnvelope59 cover=null;
  foreach(var envelope in envelopes)
   if(envelope.TryTailExit(desired[0],out float hem)&&hem<exitY){exitY=hem;cover=envelope;}
  if(float.IsFinite(exitY))while(fixedThrough<10&&desired[fixedThrough+1].y>exitY)fixedThrough++;
  int firstFree=fixedThrough+1,coveredThrough=fixedThrough;bool tightRoot=false;
  if(cover!=null)for(int b=1;b<firstFree;b++){
   float r=cover.InsideRadius(desired[b]);if(r>0&&new Vector2(desired[b].x,desired[b].z).magnitude+thickness[b]+.003f>r)tightRoot=true;
   var mid=(desired[b-1]+desired[b])*.5f;r=cover.InsideRadius(mid);if(r>0&&new Vector2(mid.x,mid.z).magnitude+Math.Max(thickness[b-1],thickness[b])+.003f>r)tightRoot=true;
  }
  // Only a tight covered root may bend inward. Its body anchor stays exact;
  // the tail cross-section was measured once from the source skin at load.
  GarmentEnvelope59 rootBarrier=null;
  if(cover==null)foreach(var envelope in envelopes)if(envelope.RearRootBarrier){
   var mid=(desired[1]+desired[2])*.5f;float r=envelope.Radius(desired[2]),rm=envelope.Radius(mid);
   if(r>0&&new Vector2(desired[2].x,desired[2].z).magnitude-thickness[2]<r||rm>0&&new Vector2(mid.x,mid.z).magnitude-Math.Max(thickness[1],thickness[2])<rm)rootBarrier=envelope;
  }
  RootCover=tightRoot?cover:null;
  if(tightRoot||rootBarrier!=null)fixedThrough=0;
  bool hit=tightRoot||rootBarrier!=null;for(int b=firstFree;b<12;b++){float r=GarmentEnvelope59.MaxRadius(envelopes,desired[b]);if(r>0&&new Vector2(desired[b].x,desired[b].z).magnitude<r+.018f)hit=true;}if(!hit){Record(started,allocated);return;}
  for(int iteration=0;iteration<18;iteration++){
   Iterations=iteration+1;
   for(int b=Math.Max(1,fixedThrough);b<11;b++)solved[b]=Vector3.Lerp(solved[b],(solved[b-1]+solved[b+1])*.5f,.16f);
   for(int b=10;b>=fixedThrough;b--)Distance(b,false);
   Array.Copy(desired,solved,fixedThrough+1);
   // The plate's real upper gap is at the tail anchor. Leave horizontally
   // through it before turning down outside the lower back panel.
   if(rootBarrier!=null){var tangent=solved[1]-desired[0];tangent.y=0;solved[1]=desired[0]+tangent.normalized*length[0];}
   for(int b=rootBarrier!=null?1:fixedThrough;b<11;b++)Distance(b,true);
   if(float.IsFinite(exitY))solved[firstFree].y=Math.Min(solved[firstFree].y,exitY);
   if(tightRoot){
    for(int b=1;b<=coveredThrough;b++)ProjectInside(cover,ref solved[b],thickness[b]);
    for(int b=0;b<=coveredThrough;b++){var mid=(solved[b]+solved[b+1])*.5f;var correction=mid;ProjectInside(cover,ref correction,Math.Max(thickness[b],thickness[Math.Min(b+1,10)]));var delta=correction-mid;if(b==0)solved[1]+=delta*2;else{solved[b]+=delta;solved[b+1]+=delta;}}
   }
   for(int b=firstFree;b<12;b++)Project(envelopes,ref solved[b],rootBarrier!=null?Math.Max(.014f,thickness[Math.Min(b,10)]):.014f);
   if(rootBarrier!=null){var mid=(solved[1]+solved[2])*.5f;float r=rootBarrier.Radius(mid),d=new Vector2(mid.x,mid.z).magnitude;if(r>0&&d<r+Math.Max(.018f,Math.Max(thickness[1],thickness[2]))){var correction=mid;float factor=(r+Math.Max(.018f,Math.Max(thickness[1],thickness[2])))/d;correction.x*=factor;correction.z*=factor;var delta=correction-mid;solved[1]+=delta;solved[2]+=delta;Contacts++;}}
   for(int b=firstFree;b<11;b++){
    var midpoint=(solved[b]+solved[b+1])*.5f;var corrected=midpoint;Project(envelopes,ref corrected,.018f);var delta=corrected-midpoint;solved[b]+=delta;solved[b+1]+=delta;
   }
  }
  // An under-hem projection can also separate the first free bone from the
  // covered chain. Finish from the fixed root at the original segment lengths.
  if(rootBarrier!=null||cover!=null||preserveLength)for(int b=0;b<11;b++)Distance(b,true);
  // Bone rotations follow the solved tangent. Adjacent linear-skin weights keep
  // the surface continuous; the original root matrix is exact.
  MaxLengthError=Math.Abs((solved[1]-solved[0]).magnitude-length[0]);
  for(int b=1;b<11;b++){
   var a=desired[b+1]-desired[b];var c=solved[b+1]-solved[b];
   if(a.sqrMagnitude>1e-10&&c.sqrMagnitude>1e-10){var q=Quaternion.FromToRotation(a,c);world[b]=Matrix4x4.Translate(solved[b])*Matrix4x4.Rotate(q)*Matrix4x4.Translate(-desired[b])*world[b];}
   MaxLengthError=Math.Max(MaxLengthError,Math.Abs(c.magnitude-length[b]));
  }
  for(int b=firstFree;b<12;b++){float r=GarmentEnvelope59.MaxRadius(envelopes,solved[b]);if(r>0)MaxPenetration=Math.Max(MaxPenetration,r+.010f-new Vector2(solved[b].x,solved[b].z).magnitude);}
  Record(started,allocated);
 }
 static void Record(long started,long allocated){Solves++;Milliseconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/System.Diagnostics.Stopwatch.Frequency;Allocated+=GC.GetAllocatedBytesForCurrentThread()-allocated;}
 void Distance(int b,bool forward){var delta=solved[b+1]-solved[b];float d=delta.magnitude;if(d<1e-7)return;if(forward)solved[b+1]=solved[b]+delta*(length[b]/d);else solved[b]=solved[b+1]-delta*(length[b]/d);}
 void ProjectInside(GarmentEnvelope59 cover,ref Vector3 point,float thickness){float r=cover.InsideRadius(point);if(r<=0)return;float d=new Vector2(point.x,point.z).magnitude,limit=r-thickness-.003f;if(d<=limit)return;float factor=limit/d;point.x*=factor;point.z*=factor;Contacts++;}
 void Project(GarmentEnvelope59[] envelopes,ref Vector3 point,float margin){float r=GarmentEnvelope59.MaxRadius(envelopes,point);if(r<=0)return;float d=MathF.Sqrt(point.x*point.x+point.z*point.z);if(d>=r+margin)return;float factor=(r+margin)/Math.Max(d,.0001f);point.x*=factor;point.z*=factor;Contacts++;}
}
