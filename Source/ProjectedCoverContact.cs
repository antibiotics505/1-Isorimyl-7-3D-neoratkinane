using UnityEngine;

namespace RatkinFacePlaybackTest;

static partial class CapeCollarCoverage59 {
 // Correct a committed flexible surface against the first solid surface
 // in the same assembled frame. A projected intersection is a constraint,
 // and any clear remainder of the triangle stays drawable.
 internal static Part ResolveProjectedCoverContacts(Part lower,Part solid,Part support,int sweeps){
  var positions=ResolveProjectedCoverContacts(lower.basis,GarmentTopology59.GeometryFor(lower),solid,support,sweeps);
  return ReferenceEquals(positions,lower.basis)?lower:WithMovedSurface(lower,positions,lower.Name+"_RigidCoverContact");
 }
 internal static Vector3[] ResolveProjectedCoverContacts(Vector3[] original,int[] triangles,Part solid,Part support)=>
  ResolveProjectedCoverContacts(original,new GarmentTopology59.Geometry(original,triangles),solid,support,1);
 static Vector3[] ResolveProjectedCoverContacts(Vector3[] original,GarmentTopology59.Geometry g,Part solid,Part support,int sweeps){
  var body=recesses.GetValue(support,p=>new Recess(p));
  var shell=recesses.GetValue(solid,p=>new Recess(p));
  var center=support.CachedBounds.center;
  var bounds=solid.CachedBounds;
  return ResolveProjectedCoverContacts(original,g,body,shell,center,bounds.size,sweeps);
 }
 internal static Vector3[] FinalHairProjection(Vector3[] original,int[] faces,Vector3[] solid,int[] solidFaces,
   Vector3[] head,int[] headFaces,Vector3 center,Vector3 size,CancellationToken token){
  var g=new GarmentTopology59.Geometry(original,faces);
  var body=new Recess(new GarmentTopology59.Geometry(head,headFaces),token);
  var shell=new Recess(new GarmentTopology59.Geometry(solid,solidFaces),token);
  return ResolveProjectedCoverContacts(original,g,body,shell,center,size,1);
 }
 static Vector3[] ResolveProjectedCoverContacts(Vector3[] original,GarmentTopology59.Geometry g,Recess body,Recess shell,
    Vector3 center,Vector3 size,int sweeps){
  float reach=Math.Min(.016f,.07f*Math.Min(size.x,size.z));
  if(reach<=.0001f)return original;
  const float gap=.00055f;
  const int views=24;
  // All views constrain the same inward motion from the committed shape.
  // Solve the shared amount in a batch, so later views cannot pull a weld
  // sideways through an edge already protected by an earlier view.
  var directions=g.Points.Select(p=>{
   var d=center-p;
   return new Vector3(d.x,.25f*d.y,d.z).normalized;
  }).ToArray();
  var amount=new float[g.Points.Length];
  var travelLimit=new float[g.Points.Length];
  for(int i=0;i<travelLimit.Length;i++){
   var direction=directions[i];
   if(direction.sqrMagnitude<.5f)continue;
   float floor=body.FirstProjection(g.Points[i],direction,0,reach);
   travelLimit[i]=float.IsFinite(floor)?Math.Clamp(floor-gap,0,reach):reach;
  }
  var faces=g.Triangles;
  var seen=new HashSet<int>();
  bool changed=false;

  for(int sweep=0;sweep<sweeps;sweep++){
   var pending=new float[g.Points.Length];
   for(int v=0;v<views;v++){
    SolvePacer59.PaceWorker();
    float angle=v*MathF.Tau/views;
    var side=new Vector3(MathF.Sin(angle),0,MathF.Cos(angle));
    var sight=(side+.30f*Vector3.up).normalized;
    var right=Vector3.Cross(Vector3.up,side);
    var up=Vector3.Cross(sight,right);
    Vector3 Project(Vector3 p)=>new(Vector3.Dot(p,right),Vector3.Dot(p,up),Vector3.Dot(p,sight));
    bool Facing(Vector3 p)=>Vector3.Dot(p-center,side)>0;
    var solidFaces=shell.ProjectedContactFaces(Project,Facing);
    float cellWidth=reach;
    int Cell(float p)=>(int)MathF.Floor(p/cellWidth);
    var grid=new Dictionary<(int,int),List<int>>();
    for(int i=0;i<solidFaces.Length;i++){
     var face=solidFaces[i];
     if(Math.Abs(face.Scale)<1e-9f)continue;
     for(int y=Cell(face.Min.y);y<=Cell(face.Max.y);y++)
      for(int x=Cell(face.Min.x);x<=Cell(face.Max.x);x++){
       if(!grid.TryGetValue((x,y),out var list))grid[(x,y)]=list=new();
       list.Add(i);
      }
    }
    for(int i=0;i<faces.Length;i+=3){
     int ai=faces[i],bi=faces[i+1],ci=faces[i+2];
     if(!Facing((original[ai]+original[bi]+original[ci])/3))continue;
     int a=g.Weld[ai],b=g.Weld[bi],c=g.Weld[ci];
     if(a==b||b==c||a==c)continue;
     var pa=original[ai]+directions[a]*amount[a];
     var pb=original[bi]+directions[b]*amount[b];
     var pc=original[ci]+directions[c]*amount[c];
     var fit=new OrderFace(Project(pa),Project(pb),Project(pc));
     if(Math.Abs(fit.Scale)<1e-9f)continue;
     seen.Clear();
     float required=0;
     Vector3 weights=default;
     for(int row=Cell(fit.Min.y);row<=Cell(fit.Max.y);row++)
      for(int col=Cell(fit.Min.x);col<=Cell(fit.Max.x);col++){
       if(!grid.TryGetValue((col,row),out var ids))continue;
       foreach(int id in ids){
        if(!seen.Add(id))continue;
        var outer=solidFaces[id];
        if(outer.Height<fit.Floor-reach||outer.Floor>fit.Height)continue;
        if(!outer.Overlap(fit,out float minimum,out _,out var at,out _))continue;
        float travel=gap-minimum;
        if(travel<=Math.Max(required,gap)||travel>reach)continue;
        float depth=outer.Depth(at);
        var hit=right*at.x+up*at.y+sight*depth;
        float front=shell.FirstProjection(hit+sight*reach,-sight,0,reach+.0003f);
        if(front<reach-.00065f||!float.IsFinite(front))continue;
        weights=Vector3.Max(Vector3.zero,fit.Weights(at));
        required=travel;
       }
      }
     if(required<=0)continue;
     float Coefficient(int vertex,float weight)=>
      travelLimit[vertex]>amount[vertex]?weight*Math.Max(0,-Vector3.Dot(sight,directions[vertex])):0;
     var gradient=new Vector3(Coefficient(a,weights.x),Coefficient(b,weights.y),Coefficient(c,weights.z));
     float square=gradient.sqrMagnitude;
     if(square<1e-8f)continue;
     var step=gradient*(required/square);
     pending[a]=Math.Max(pending[a],Math.Min(step.x,travelLimit[a]-amount[a]));
     pending[b]=Math.Max(pending[b],Math.Min(step.y,travelLimit[b]-amount[b]));
     pending[c]=Math.Max(pending[c],Math.Min(step.z,travelLimit[c]-amount[c]));
    }
   }
   bool moved=false;
   for(int i=0;i<amount.Length;i++){
    if(pending[i]<=.000025f)continue;
    var point=g.Points[i];
    var direction=directions[i];
    float step=pending[i];
    // An unobstructed ray with supporting surface behind it is an exposed
    // portion of the lower object. Limit the motion that removes its depth
    // margin, even if a nearby opaque surface needs more clearance.
    for(int v=0;v<views;v++){
     float angle=v*MathF.Tau/views;
     var sight=new Vector3(MathF.Sin(angle),.30f,MathF.Cos(angle)).normalized;
     float toward=-Vector3.Dot(direction,sight);
     if(toward<.72f)continue;
     float floor=body.FirstProjection(point,-sight,0,reach*2);
     if(!float.IsFinite(floor))continue;
     float solidHit=shell.FirstProjection(point+sight*reach,-sight,0,reach+floor);
     if(float.IsFinite(solidHit))continue;
     step=Math.Min(step,Math.Max(0,(floor-gap)/toward*.25f-amount[i]));
    }
    if(step<=.000025f)continue;
    amount[i]+=step;
    changed=moved=true;
   }
   if(!moved)break;
  }
  if(!changed)return original;
  ProtectVisibleDepthOrder(g,original,directions,amount,shell,body,center,reach,views,gap);
  var welded=g.Points.Select((p,i)=>p+directions[i]*amount[i]).ToArray();
  GarmentTopology59.GuardTurnovers(g.Points,welded,g.Faces,stablePose:g.Points);
  var positions=original.Select((p,i)=>p+welded[g.Weld[i]]-g.Points[g.Weld[i]]).ToArray();
  return positions;
 }
 static void ProtectVisibleDepthOrder(GarmentTopology59.Geometry g,Vector3[] original,Vector3[] directions,
  float[] amount,Recess shell,Recess body,Vector3 center,float reach,int views,float gap){
  var proposed=(float[])amount.Clone();
  // Test the same bound triangle before and after fitting. A ray qualifies
  // only when the input face was in front of a real support surface and no
  // opaque cover intercepted that opening. Keep the connected face there.
  for(int v=0;v<views;v++){
   SolvePacer59.PaceWorker();
   float angle=(v+.5f)*MathF.Tau/views;
   var side=new Vector3(MathF.Sin(angle),0,MathF.Cos(angle));
   var sight=(side+.30f*Vector3.up).normalized;
   var right=Vector3.Cross(Vector3.up,side);
   var up=Vector3.Cross(sight,right);
   Vector3 Project(Vector3 p)=>new(Vector3.Dot(p,right),Vector3.Dot(p,up),Vector3.Dot(p,sight));
   Vector3 FacePoint(Vector3 p,int i,float alpha)=>Project(p+directions[i]*(amount[i]*alpha));
   var skin=new ProjectedDepth(body.ProjectedContactFaces(Project,_=>true),reach);
   var cover=new ProjectedDepth(shell.ProjectedContactFaces(Project,_=>true),reach);

   for(int k=0;k<g.Triangles.Length;k+=3){
    int ia=g.Triangles[k],ib=g.Triangles[k+1],ic=g.Triangles[k+2];
    var pa=original[ia];var pb=original[ib];var pc=original[ic];
    var middle=(pa+pb+pc)/3;
    if(Vector3.Dot(middle-center,side)<=0)continue;
    int a=g.Weld[ia],b=g.Weld[ib],c=g.Weld[ic];
    if(Math.Max(amount[a],Math.Max(amount[b],amount[c]))<=.00005f)continue;
    var fitted=new OrderFace(FacePoint(pa,a,1),FacePoint(pb,b,1),FacePoint(pc,c,1));

    void KeepSample(float wa,float wb,float wc){
     var witness=pa*wa+pb*wb+pc*wc;
     var projected=Project(witness);
     var ray=new Vector2(projected.x,projected.y);
     float bodyDepth=skin.Front(ray);
     if(bodyDepth>projected.z-gap||bodyDepth<projected.z-reach*2)return;
     float minDepth=bodyDepth+gap;
     bool Covers(OrderFace surface){
      if(Math.Abs(surface.Scale)<1e-9f)return false;
      var weights=surface.Weights(ray);
      return Math.Min(weights.x,Math.Min(weights.y,weights.z))>=-.001f&&surface.Depth(ray)>=minDepth;
     }
     if(Covers(fitted))return;
     if(cover.Front(ray)>=bodyDepth)return;
     float lower=0,upper=1;
     for(int check=0;check<4;check++){
      float scale=(lower+upper)*.5f;
      var blend=new OrderFace(FacePoint(pa,a,scale),FacePoint(pb,b,scale),FacePoint(pc,c,scale));
      if(Covers(blend))lower=scale;else upper=scale;
     }
     proposed[a]=Math.Min(proposed[a],amount[a]*lower);
     proposed[b]=Math.Min(proposed[b],amount[b]*lower);
     proposed[c]=Math.Min(proposed[c],amount[c]*lower);
    }
    KeepSample(1/3f,1/3f,1/3f);
    KeepSample(.6f,.2f,.2f);
    KeepSample(.2f,.6f,.2f);
    KeepSample(.2f,.2f,.6f);
   }
  }
  Array.Copy(proposed,amount,amount.Length);
 }
 sealed class ProjectedDepth {
  readonly OrderFace[] faces;
  readonly float width;
  readonly Dictionary<(int,int),List<int>> cells=new();
  int Cell(float coordinate)=>(int)MathF.Floor(coordinate/width);
  public ProjectedDepth(OrderFace[] faces,float width){
   this.faces=faces;this.width=width;
   for(int i=0;i<faces.Length;i++){
    var face=faces[i];
    if(Math.Abs(face.Scale)<1e-9f)continue;
    for(int y=Cell(face.Min.y);y<=Cell(face.Max.y);y++)
     for(int x=Cell(face.Min.x);x<=Cell(face.Max.x);x++){
      if(!cells.TryGetValue((x,y),out var group))cells[(x,y)]=group=new();
      group.Add(i);
     }
   }
  }
  public float Front(Vector2 point){
   float front=float.NegativeInfinity;
   if(!cells.TryGetValue((Cell(point.x),Cell(point.y)),out var group))return front;
   foreach(int id in group){
    var face=faces[id];
    if(face.Height<=front||point.x<face.Min.x||point.y<face.Min.y||point.x>face.Max.x||point.y>face.Max.y)continue;
    var weights=face.Weights(point);
    if(Math.Min(weights.x,Math.Min(weights.y,weights.z))>=0)front=Math.Max(front,face.Depth(point));
   }
   return front;
  }
 }
}
