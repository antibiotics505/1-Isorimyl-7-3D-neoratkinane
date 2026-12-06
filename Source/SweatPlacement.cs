using IsoRim;
using UnityEngine;
namespace RatkinFacePlaybackTest;

// Local animated anchors + view-aligned comic particles. Same camera/height
// convention as installed IsoRim DrawHook.Transform, but for XY mesh planes.
// Pull only to the front of the character envelope, never disable scene depth.
static class SweatPlacement {
 public static bool Enabled=true;
 static Part[] envelope;static Dictionary<int,Part[]> groups;
 public static void Init(Part[] parts){
  envelope=parts.Where(p=>p.anchor=="head"&&p.module.silhouette).ToArray();
  groups=parts.Where(p=>p.module.sweatGroup>=0).GroupBy(p=>p.module.sweatGroup).ToDictionary(g=>g.Key,g=>g.ToArray());
 }
 static Vector3 TruePoint(Matrix4x4 matrix,Vector3 p,float squash){var v=matrix.MultiplyPoint3x4(p);v.y*=squash;return v;}
 public static Matrix4x4 Place(Part part,Matrix4x4 head){
  if(!Enabled||part.module.sweatGroup<0)return head;
  float squash=Math.Max(.001f,Api.HeightSquash);
  var group=groups[part.module.sweatGroup];var min=group[0].mesh.bounds.min;var max=group[0].mesh.bounds.max;
  foreach(var p in group){min=Vector3.Min(min,p.mesh.bounds.min);max=Vector3.Max(max,p.mesh.bounds.max);}
  var center=(min+max)*.5f;var world=TruePoint(head,center,squash);
  var facing=Quaternion.Euler(Api.ViewPitch,Api.ViewYaw,0);
  var toCamera=-(facing*Vector3.forward);
  var axis=head.MultiplyVector(Vector3.right);axis.y*=squash;float scale=axis.magnitude;
  float front=Vector3.Dot(world,toCamera);
  foreach(var p in envelope){
   var b=p.mesh.bounds;var lo=b.min;var hi=b.max;
   for(int c=0;c<8;c++){
    var v=new Vector3((c&1)==0?lo.x:hi.x,(c&2)==0?lo.y:hi.y,(c&4)==0?lo.z:hi.z);
    front=Math.Max(front,Vector3.Dot(TruePoint(head,v,squash),toCamera));
   }
  }
  world+=toCamera*(front-Vector3.Dot(world,toCamera)+.018f*scale);
  world.y/=squash;
  // Source front is +Z after export, camera-facing front is -Z here. Preserve
  // screen X/Y but reverse depth so the fill/highlight stay ahead of the edge.
  return Matrix4x4.Translate(world)*Matrix4x4.Scale(new Vector3(1,1/squash,1))*Matrix4x4.Rotate(facing)*Matrix4x4.Scale(new Vector3(scale,scale,-scale))*Matrix4x4.Translate(-center);
 }
}
