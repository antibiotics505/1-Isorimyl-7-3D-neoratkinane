using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Sample the displayed target once per work site / fitted body, in map-space
// cells. A beveled ore face and the bark of a sapling can both lie well inside
// the square where the original job stops.
static class WorkToolContact {
 delegate void RockCorner(Map map,int x,int z,float height,bool hasUp,IntVec3 upOffset,out Vector3 bottom,out Vector3 middle,out Vector3 top,out bool covered,out bool moved);
 static readonly RockCorner corner=AccessTools.Method(typeof(WallBoxes),"SmoothCorner").CreateDelegate<RockCorner>();

 static bool TreeMesh(Plant plant,out Model model,out Matrix4x4 transform){
  transform=Matrix4x4.identity;model=null;
  if(Forms.For(plant.def).model is not { } entry||entry.Pick(plant) is not { } found)return false;
  model=found;
  ModelBaker.StartPlace(plant,entry,out float scale,out float yaw);
  scale*=ModelBaker.GrowthScale(plant,entry.def);
  float baseHeight=0;
  ModelBaker.Place(plant,entry,model,scale,ref yaw,ref baseHeight,out var center,out var fit,out _);
  var turn=Quaternion.AngleAxis(yaw,Vector3.up);
  transform=Matrix4x4.TRS(new Vector3(center.x,baseHeight,center.z)+turn*entry.def.offset,turn,fit);
  return true;
 }

 // Aim toward the actual placed woody mesh, not along the unaimed weapon's
 // shaft or toward the game's cell center. Resolve once before the first swing.
 internal static bool TreeSurface(Plant plant,Vector3 origin,out Vector3 point){
  point=Vector3.zero;
  if(!TreeMesh(plant,out var model,out var transform))return false;
  var center=transform.MultiplyPoint3x4(Vector3.zero);
  var inverse=transform.inverse;
  var right=Vector3.Cross(Vector3.up,(center-origin).normalized);
  float score=float.PositiveInfinity;
  ReadOnlySpan<float> levels=stackalloc float[]{.145f,.10f,.18f,.22f,.27f,.34f};
  for(int height=0;height<levels.Length;height++){
   float y=center.y+levels[height];
   for(int side=-1;side<=1;side++){
    var aim=center+right*(side*.09f);aim.y=y;
    var delta=aim-origin;
    var a=inverse.MultiplyPoint3x4(origin);var d=inverse.MultiplyVector(delta);
    for(int i=0;i+2<model.positions.Length;i+=3){
     if(model.materials[model.material[i]].leaf)continue;
     var x=model.positions[i];var ab=model.positions[i+1]-x;var ac=model.positions[i+2]-x;
     var cross=Vector3.Cross(d,ac);float det=Vector3.Dot(ab,cross);
     if(Math.Abs(det)<1e-8f)continue;
     var v=a-x;float u=Vector3.Dot(v,cross)/det;if(u<0||u>1)continue;
     var q=Vector3.Cross(v,ab);float k=Vector3.Dot(d,q)/det;if(k<0||u+k>1)continue;
     float t=Vector3.Dot(ac,q)/det;if(t<=0||t>1.22f)continue;
     var hit=origin+delta*t;
     if(hit.y<center.y+.07f||hit.y>center.y+.50f)continue;
     float weight=(hit-origin).magnitude+height*.18f+Math.Abs(side)*.04f;
     if(weight<score){point=hit;score=weight;}
    }
   }
  }
  return float.IsFinite(score);
 }

 internal static float ShaftExtension(Thing target,Vector3 edge,Vector3 axis,float fallback,out bool sampled){
  const float back=.55f;
  Vector3 origin=edge-back*axis;
  float best=float.PositiveInfinity;
  if(target is Plant plant&&TreeMesh(plant,out var model,out var transform)){
   var inverse=transform.inverse;origin=inverse.MultiplyPoint3x4(origin);axis=inverse.MultiplyVector(axis);
   for(int i=0;i+2<model.positions.Length;i+=3){
    if(model.materials[model.material[i]].leaf)continue;
    Hit(model.positions[i],model.positions[i+1],model.positions[i+2]);
   }
  }else if(target.def.building?.isNaturalRock==true&&WallBoxes.CliffMode>0&&IsoRimMod.Settings.ruggedRock){
   var map=target.Map;var cell=target.Position;float height=WallBoxes.BlockHeightAt(map,cell);
   var above=Floors.ColumnFloor(map,cell,out _,out _)>=0?Floors.Stacked(map,cell,1):IntVec3.Invalid;
   bool hasUp=above.IsValid&&above.InBounds(map);
   Span<Vector3> bottom=stackalloc Vector3[4],middle=stackalloc Vector3[4],top=stackalloc Vector3[4];
   for(int i=0;i<4;i++)corner(map,cell.x+(i>=2?1:0),cell.z+(i==1||i==2?1:0),height,hasUp,hasUp?above-cell:IntVec3.Zero,
    out bottom[i],out middle[i],out top[i],out _,out _);
   for(int i=0;i<4;i++){
    int j=(i+1)%4;
    Hit(bottom[i],middle[i],middle[j]);Hit(bottom[i],middle[j],bottom[j]);
    Hit(middle[i],top[i],top[j]);Hit(middle[i],top[j],middle[j]);
   }
  }
  sampled=float.IsFinite(best);
  return sampled?best-back+.012f:fallback;

  void Hit(Vector3 a,Vector3 b,Vector3 c){
   var ab=b-a;var ac=c-a;var p=Vector3.Cross(axis,ac);float det=Vector3.Dot(ab,p);
   if(Math.Abs(det)<1e-8f)return;
   var relative=origin-a;float u=Vector3.Dot(relative,p)/det;
   if(u<0||u>1)return;
   var q=Vector3.Cross(relative,ab);float v=Vector3.Dot(axis,q)/det;
   if(v<0||u+v>1)return;
   float t=Vector3.Dot(ac,q)/det;if(t>=0&&t<best)best=t;
  }
 }
}

