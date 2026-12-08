using System.Numerics;
namespace RatkinFacePlaybackTest;

// Cached geometric anchors with falloff along the original hair topology.
// The fit reuses the same head-local positions that the renderer submits.
sealed class HeadwearMeshContact59 {
 readonly Vector3 centre;
 readonly float radius, clearance;
 readonly View[] views;
 readonly View[] finishViews;
 readonly HashSet<View> rearCoverage;
 readonly View[] horizontalViews;
 readonly View front;
 readonly Vector3 headCentre;
 readonly float lowerHeadBand;

 sealed class View {
  public readonly Vector3 Forward, Right, Up;
  public readonly HeadwearDepth59 Shell, Head;
  public View(Vector3 forward, Vector3[] shell, int[] shellIndices,
              Vector3[] head, int[] headIndices) {
   Forward=forward;
   Right=Vector3.Normalize(Vector3.Cross(Math.Abs(forward.Y)>.99f?Vector3.UnitZ:Vector3.UnitY,forward));
   Up=Vector3.Cross(forward,Right);
   Shell=new HeadwearDepth59(shell.Select(Project).ToArray(),shellIndices);
   Head=new HeadwearDepth59(head.Select(Project).ToArray(),headIndices);
  }
  public Vector3 Project(Vector3 p)=>new(Vector3.Dot(p,Right),Vector3.Dot(p,Up),Vector3.Dot(p,Forward));
 }

 public HeadwearMeshContact59(Vector3[] shell,int[] shellIndices,Vector3[] head,int[] headIndices) {
  var lo=new Vector3(shell.Min(p=>p.X),shell.Min(p=>p.Y),shell.Min(p=>p.Z));
  var hi=new Vector3(shell.Max(p=>p.X),shell.Max(p=>p.Y),shell.Max(p=>p.Z));
  centre=(lo+hi)*.5f;
  centre.Y=Math.Min(centre.Y,head.Max(p=>p.Y)-.035f);
  radius=Math.Max(hi.X-lo.X,hi.Z-lo.Z)*.5f;
  clearance=Math.Max(.0005f,radius*.006f);
  var directions=new List<Vector3>{Vector3.UnitY};
  for(int i=0;i<12;i++){
   float angle=i*MathF.PI/6,x=MathF.Sin(angle),z=MathF.Cos(angle);
   directions.Add(new(x,0,z));
   directions.Add(Vector3.Normalize(new(x,.7f,z)));
  }
  views=directions.Select(d=>new View(d,shell,shellIndices,head,headIndices)).ToArray();
  var headMin=new Vector3(head.Min(p=>p.X),head.Min(p=>p.Y),head.Min(p=>p.Z));
  var headMax=new Vector3(head.Max(p=>p.X),head.Max(p=>p.Y),head.Max(p=>p.Z));
  headCentre=(headMin+headMax)*.5f;
  lowerHeadBand=headMin.Y+(headMax.Y-headMin.Y)*.23f;
  horizontalViews=views.Where(v=>Math.Abs(v.Forward.Y)<.01f).ToArray();
  front=horizontalViews.MaxBy(v=>v.Forward.Z);
  var rear=horizontalViews.Where(v=>v.Forward.Z<=-.49f).ToArray();
  // A shell wrapping the lower posterior scalp is carrying the entire
  // rear lock. A shallower cap can have the same crown but an open nape.
  rearCoverage=rear.Length>0&&rear.All(v=>WrapsLowerScalp(v,head))?
   horizontalViews.Where(v=>v.Forward.Z<.25f&&WrapsLowerScalp(v,head)).ToHashSet():new();
  finishViews=Enumerable.Range(0,16).Select(i=>{
   float a=i*MathF.Tau/16f;
   var d=Vector3.Normalize(new Vector3(MathF.Sin(a),.30f,MathF.Cos(a)));
   return new View(d,shell,shellIndices,head,headIndices);
  }).ToArray();
 }

 bool WrapsLowerScalp(View view,Vector3[] head){
  float left=float.PositiveInfinity,right=float.NegativeInfinity;
  foreach(var p in head){
   float x=Vector3.Dot(p,view.Right);
   left=Math.Min(left,x);right=Math.Max(right,x);
  }
  int valid=0,covered=0;
  for(int i=1;i<10;i++){
   var ray=new Vector3(left+(right-left)*i/10,lowerHeadBand,0);
   if(!view.Head.Depth(ray,out _,out float scalp))continue;
   valid++;
   if(view.Shell.Depth(ray,out _,out float cover)&&cover>scalp+clearance)covered++;
  }
  return valid>=5&&covered*3>=valid*2;
 }
 bool[] ConcealedRearVertices(List<Vector3> rest,HashSet<int>[] edges,int[] pointOf){
  if(rearCoverage.Count==0)return Array.Empty<bool>();
  var region=new bool[rest.Count];
  var hide=new bool[rest.Count];
  var pending=new Queue<int>();
  for(int i=0;i<rest.Count;i++){
   var p=rest[i];
   var radial=new Vector3(p.X-headCentre.X,0,p.Z-headCentre.Z);
   // The enclosed rear lanes may include a side wall, but only when that
   // wall actually reaches the lower scalp. Genuine frontal exit paths
   // remain available to the authored fringe.
   var view=horizontalViews.MaxBy(v=>Vector3.Dot(v.Forward,radial));
   if(!rearCoverage.Contains(view))continue;
   var aperture=front.Project(p);
   if(front.Head.Depth(aperture,out _,out float exposedScalp)&&aperture.Z>=exposedScalp-clearance&&
      (!front.Shell.Depth(aperture,out _,out float trim)||trim<=exposedScalp))continue;
   region[i]=true;
   if(p.Y<lowerHeadBand)continue;
   var ray=view.Project(p);
   if(!view.Head.Depth(ray,out _,out float scalp)||!view.Shell.Depth(ray,out _,out float cover)||
      cover<=scalp+clearance||ray.Z<scalp-radius*.14f||ray.Z>cover+radius*.22f)continue;
   hide[i]=true;pending.Enqueue(i);
  }
  // Vertex welding and authored edge links keep each concealed route
  // attached to its covered root, even when the strand extends below the rim.
  while(pending.TryDequeue(out int node)){
   if(edges[node]==null)continue;
   foreach(int next in edges[node]){
    if(hide[next]||!region[next])continue;
    hide[next]=true;pending.Enqueue(next);
   }
  }
  return pointOf.Select(i=>hide[i]).ToArray();
 }
 static float Smooth(float x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}

 Vector3 Constrain(Vector3 original,Vector3 p,bool touchScalp,bool seed=false) {
  var outward=original-centre;
  if(outward.LengthSquared()<=1e-12f||outward.Y<-radius*.48f)return p;
  var direction=Vector3.Normalize(outward);
  var view=views.MaxBy(v=>Vector3.Dot(v.Forward,direction));
  float weight=Smooth((outward.Y/radius+.48f)/.24f);
  var projected=view.Project(p);
  var from=view.Project(original);
  bool skinHit=view.Head.Depth(projected,out _,out float skin);
  float floor=skin+clearance;
  bool changed=false;
  if(seed&&skinHit&&projected.Z>floor&&outward.Y>-radius*.36f){
   // Compress the lock onto the scalp-side support inside the cap envelope.
   // An open slot does not have a pressure surface. Adjacent metal still
   // moves the connected upper lock while leaving hair available at the gap.
   int support=0;float sample=radius*.075f;
   foreach(var offset in new[]{new Vector3(sample,0,0),new(-sample,0,0),new(0,sample,0),new(0,-sample,0)}){
    var q=projected+offset;
    if(view.Shell.Depth(q,out _,out float z)&&
       z>view.Project(centre).Z+radius*.15f&&z>=skin-radius*.06f)support++;
   }
   if(support>=2){
    float settle=Smooth(support*.25f)*weight;
    float compact=Math.Max(0,projected.Z-(floor+clearance*2));
    p-=view.Forward*(compact*settle);
    projected=view.Project(p);
    changed=compact>clearance;
   }
  }
  if(view.Shell.Depth(projected,out _,out float outer)&&
     outer>view.Project(centre).Z+radius*.10f&&(!skinHit||outer>floor+clearance)){
   float allowed=outer-clearance;
   float target=skinHit?Math.Max(allowed,floor):allowed;
   float movement=Math.Max(0,projected.Z-target);
   p-=view.Forward*(movement*weight);
   changed=movement>clearance;
  }
  // Projecting backwards under a cap must not push a previously visible lock
  // through the head. At a real opening leave enough room for visible hair.
  var final=view.Project(p);
  if((touchScalp||changed)&&view.Head.Depth(final,out _,out float scalp)&&
     view.Head.Depth(from,out _,out float originalScalp)&&
     from.Z>=originalScalp-clearance&&final.Z<scalp+clearance){
   p+=view.Forward*((scalp+clearance-final.Z)*weight);
  }
  return p;
 }

 public Vector3[] Fit(Vector3[] original,int[] triangles)=>Fit(original,triangles,out _);
 internal Vector3[] Fit(Vector3[] original,int[] triangles,out bool[] concealedRear){
  // Weld positional seams before propagating displacement so material and UV
  // splits cannot detach a lock. Copy its offset back, preserving all slots.
  var pointIds=new Dictionary<(int,int,int),int>();
  var rest=new List<Vector3>();var pointOf=new int[original.Length];
  for(int i=0;i<original.Length;i++){
   var p=original[i];
   var key=((int)MathF.Round(p.X*100000),(int)MathF.Round(p.Y*100000),(int)MathF.Round(p.Z*100000));
   if(!pointIds.TryGetValue(key,out int point)){point=rest.Count;pointIds.Add(key,point);rest.Add(p);}
   pointOf[i]=point;
  }
  var edges=new HashSet<int>[rest.Count];
  void Link(int a,int b){
   if(a==b)return;
   (edges[a]??=new()).Add(b);(edges[b]??=new()).Add(a);
  }
  for(int i=0;i<triangles.Length;i+=3){
   int a=pointOf[triangles[i]],b=pointOf[triangles[i+1]],c=pointOf[triangles[i+2]];
   Link(a,b);Link(b,c);Link(c,a);
  }
  concealedRear=ConcealedRearVertices(rest,edges,pointOf);
  var neighbors=edges.Select((neighbors,i)=>neighbors?.Select(j=>(Index:j,
     Weight:Math.Min(4f,clearance*4/Math.Max(clearance,Vector3.Distance(rest[i],rest[j]))))).ToArray()).ToArray();
  var anchors=rest.Select(p=>Constrain(p,p,false,true)-p).ToArray();
  var delta=(Vector3[])anchors.Clone();var next=new Vector3[delta.Length];
  for(int step=0;step<9;step++){
   for(int i=0;i<delta.Length;i++){
    var p=rest[i];var anchor=anchors[i];
    var sum=anchor*4;float total=4;
    if(neighbors[i]!=null)foreach(var link in neighbors[i]){
     sum+=delta[link.Index]*link.Weight;total+=link.Weight;
    }
    var propagated=sum/total;
    next[i]=Constrain(p,p+propagated,propagated.LengthSquared()>clearance*clearance)-p;
   }
   (delta,next)=(next,delta);
  }
  // Solve residuals in a shared local displacement field. All vertices in a
  // lock sample the same continuous transform, including UV/material seams.
  float lattice=radius*.075f;
  var field=new Dictionary<(int,int,int),(Vector3 Sum,float Weight)>();
  void Lattice(Vector3 p, Action<(int,int,int),float> visit){
   var q=p/lattice;
   int x=(int)MathF.Floor(q.X),y=(int)MathF.Floor(q.Y),z=(int)MathF.Floor(q.Z);
   float a=Smooth(q.X-x),b=Smooth(q.Y-y),c=Smooth(q.Z-z);
   for(int dx=0;dx<=1;dx++)for(int dy=0;dy<=1;dy++)for(int dz=0;dz<=1;dz++){
    float w=(dx==0?1-a:a)*(dy==0?1-b:b)*(dz==0?1-c:c);
    if(w>0)visit((x+dx,y+dy,z+dz),w);
   }
  }
  for(int i=0;i<rest.Count;i++){
   var offset=delta[i];float max=radius*.65f;
   if(offset.LengthSquared()>max*max)offset=Vector3.Normalize(offset)*max;
   Lattice(rest[i],(cell,w)=>{
    var entry=field.GetValueOrDefault(cell);
    field[cell]=(entry.Sum+offset*w,entry.Weight+w);
   });
  }
  // Cell coordinates are fixed for the whole relaxation. Resolve them once,
  // then update the same shared endpoints in the original edge order.
  var ids=new Dictionary<(int,int,int),int>(field.Count);
  var masters=new Vector3[field.Count];
  foreach(var entry in field){
   int id=ids.Count;
   ids.Add(entry.Key,id);
   masters[id]=entry.Value.Sum/entry.Value.Weight;
  }
  var axes=new (int X,int Y,int Z)[]{(1,0,0),(0,1,0),(0,0,1)};
  var pairs=new List<(int A,int B)>();
  foreach(var entry in ids)foreach(var axis in axes){
   var at=entry.Key;
   var peer=(at.Item1+axis.X,at.Item2+axis.Y,at.Item3+axis.Z);
   if(ids.TryGetValue(peer,out int neighbor))pairs.Add((entry.Value,neighbor));
  }
  // Bound local gradients of the displacement, preserving hair cross-section
  // order and avoiding folds even when neighboring contact probes disagree.
  float maxDifference=lattice*.32f;
  for(int pass=0;pass<28;pass++)foreach(var (a,b) in pairs){
   var diff=masters[b]-masters[a];float length=diff.Length();
   if(length<=maxDifference)continue;
   var correction=diff*((length-maxDifference)*.5f/length);
   masters[a]+=correction;masters[b]-=correction;
  }
  var smooth=new Vector3[rest.Count];
  for(int i=0;i<rest.Count;i++){
   var move=Vector3.Zero;
   Lattice(rest[i],(cell,w)=>move+=masters[ids[cell]]*w);
   smooth[i]=move;
  }
  // Refine only shallow protrusions through actual continuous shell faces.
  // This stays within the remaining free depth between shell and scalp.
  var pressure=new Vector3[rest.Count];
  for(int i=0;i<rest.Count;i++){
   var p=rest[i]+smooth[i];
   var direction=p-centre;
   if(direction.LengthSquared()<1e-10f||direction.Y<-radius*.34f)continue;
   direction=Vector3.Normalize(direction);
   foreach(var view in finishViews){
    if(Vector3.Dot(direction,view.Forward)<.58f)continue;
    var q=view.Project(p);
    if(!view.Shell.Depth(q,out _,out float shell))continue;
    float residual=q.Z-shell;
    if(residual<=0||residual>radius*.038f)continue;
    if(view.Head.Depth(q,out _,out float scalp)&&shell-scalp<clearance*2.2f)continue;
    float scale=clearance*1.5f;
    int cover=0;
    foreach(var d in new[]{new Vector3(scale,0,0),new(-scale,0,0),new(0,scale,0),new(0,-scale,0)})
     if(view.Shell.Depth(q+d,out _,out float adjacent)&&Math.Abs(adjacent-shell)<clearance*5)cover++;
    if(cover<2)continue;
    var move=-view.Forward*(residual+clearance*.8f);
    if(move.LengthSquared()>pressure[i].LengthSquared())pressure[i]=move;
   }
  }
  var restPressure=(Vector3[])pressure.Clone();
  for(int i=0;i<rest.Count;i++){
   if(neighbors[i]==null)continue;
   var sum=restPressure[i]*3;float total=3;
   foreach(var neighbor in neighbors[i]){
    sum+=restPressure[neighbor.Index]*neighbor.Weight;total+=neighbor.Weight;
   }
   pressure[i]=sum/total;
  }

  // A true slit can expose the interior of a triangle even if every corner
  // projects beside the slit. Preserve that path from the author surface.
  // Constraints apply to the connected original corners and only supply
  // tangential shape correction; the compressed depth remains the start.
  var cornerPull=new Vector3[rest.Count];
  var influences=new float[rest.Count];
  var seated=rest.Select((p,i)=>p+smooth[i]+pressure[i]).ToArray();
  var samples=new (float A,float B,float C)[]{(.333333f,.333333f,.333334f),(.15f,.7f,.15f),(.7f,.15f,.15f),(.15f,.15f,.7f)};
  foreach(var view in finishViews){
   var actualHair=new HeadwearDepth59(pointOf.Select(id=>view.Project(seated[id])).ToArray(),triangles);
   for(int k=0;k<triangles.Length;k+=3){
    int a=pointOf[triangles[k]],b=pointOf[triangles[k+1]],c=pointOf[triangles[k+2]];
    var pa=rest[a];var pb=rest[b];var pc=rest[c];
    var mid=(pa+pb+pc)/3;
    if(mid.Y<centre.Y-radius*.4f||Vector3.Dot(mid-centre,view.Forward)<radius*.24f)continue;
    var plane=Vector3.Cross(pb-pa,pc-pa);
    if(Math.Abs(Vector3.Dot(plane,view.Forward))<1e-7f)continue;
    foreach(var (u,v,w) in samples){
     var origin=view.Project(pa*u+pb*v+pc*w);
     if(!view.Head.Depth(origin,out _,out float skin)||origin.Z<=skin+clearance)continue;
     if(view.Shell.Depth(origin,out _,out float metal)&&metal>skin-clearance)continue;
     if(actualHair.Depth(origin,out _,out float hair)&&hair>=skin+clearance)continue;
     var current=view.Project(seated[a]*u+seated[b]*v+seated[c]*w);
     float shiftX=origin.X-current.X,shiftY=origin.Y-current.Y;
     float shiftZ=Math.Max(0,skin+clearance-current.Z);
     var correction=view.Right*shiftX+view.Up*shiftY+view.Forward*shiftZ;
     float length=correction.Length(),limit=.12f*radius;
     if(length>limit)correction*=limit/length;
     cornerPull[a]+=correction*u;influences[a]+=u;
     cornerPull[b]+=correction*v;influences[b]+=v;
     cornerPull[c]+=correction*w;influences[c]+=w;
    }
   }
  }
  var regular=new Vector3[rest.Count];
  for(int i=0;i<rest.Count;i++){
   var sum=cornerPull[i]*3;float total=influences[i]*3+2;
   if(neighbors[i]!=null)foreach(var nextPoint in neighbors[i]){
    sum+=cornerPull[nextPoint.Index]*nextPoint.Weight;
    total+=influences[nextPoint.Index]*nextPoint.Weight;
   }
   regular[i]=sum/total;
  }
  for(int i=0;i<rest.Count;i++){
   var want=regular[i];
   if(want.LengthSquared()<1e-12f)continue;
   var start=seated[i];var radial=Vector3.Normalize(rest[i]-centre);
   for(int pass=4;pass>0;pass--){
    var proposed=start+want*(pass*.25f);
    bool safe=true;
    foreach(var view in finishViews){
     if(Vector3.Dot(radial,view.Forward)<.48f)continue;
     var a=view.Project(start);var b=view.Project(proposed);
     if(!view.Shell.Depth(b,out _,out float metal)||b.Z<=metal-clearance)continue;
     if(view.Shell.Depth(a,out _,out float prior)&&a.Z>prior-clearance&&b.Z-metal<=a.Z-prior)continue;
     safe=false;break;
    }
    if(safe){smooth[i]+=want*(pass*.25f);break;}
   }
  }

  return original.Select((p,i)=>p+smooth[pointOf[i]]+pressure[pointOf[i]]).ToArray();
 }
}
