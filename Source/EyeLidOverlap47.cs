using UnityEngine;
namespace RatkinFacePlaybackTest;

// Compare the actual lower edge of the resolved upper lash against the open
// reference, both in their shared head-local surface. Cache immutable samples,
// not inferred blink time. The effect is zero for aliased/no-motion poses.
static class EyeLidOverlap47 {
 internal record struct Contact(float Overlap,float Edge);
 static readonly Dictionary<(Part,Part,Part),Contact> cache=new();
 static readonly Dictionary<Part,List<int>> tris=new();
 internal static Contact Measure(Part iris,Part rest,Part lid,bool liveMesh=false){
  if(iris==null||rest==null||lid==null||iris.anchor!=rest.anchor||rest.anchor!=lid.anchor)return default;
  var key=(iris,rest,lid);if(!liveMesh&&cache.TryGetValue(key,out var found))return found;
  if(rest==lid)return cache[key]=default;
  var r=rest.mesh.bounds;var l=lid.mesh.bounds;var w=iris.mesh.bounds;
  float left=MathF.Max(w.min.x,MathF.Max(r.min.x,l.min.x));
  float right=MathF.Min(w.max.x,MathF.Min(r.max.x,l.max.x));
  if(right-left<=.00001f)return cache[key]=default;
  float overlap=0,edges=0;int count=0;
  // Use the inner lash span, avoiding corners that run down the iris sides.
  for(int i=0;i<9;i++){
   float x=Mathf.Lerp(left,right,.19f+.62f*(i+.5f)/9f);
   float before=Lower(rest,x),after=Lower(lid,x,liveMesh),irisFloor=Lower(iris,x);
   if(!float.IsFinite(before)||!float.IsFinite(after)||!float.IsFinite(irisFloor)||after>=before)continue;
   float added=Mathf.Max(0,Mathf.Min(before,w.max.y)-Mathf.Max(after,irisFloor));
   if(added<=.00035f)continue;
   overlap+=added;edges+=after;count++;
  }
  if(count<4)return cache[key]=default;
  float avg=overlap/9;
  var output=new Contact(Mathf.Clamp01(avg/.033f),edges/count); if(!liveMesh)cache[key]=output;return output;
 }
 static float Lower(Part p,float x,bool liveMesh=false){
  if(!tris.TryGetValue(p,out var ids)){ids=new();p.mesh.GetTriangles(ids,0);tris[p]=ids;}
  float y=float.PositiveInfinity;var v=liveMesh?p.points:p.basis;
  for(int i=0;i<ids.Count;i+=3)for(int j=0;j<3;j++){
   var a=v[ids[i+j]];var b=v[ids[i+(j+1)%3]];
   if(MathF.Abs(b.x-a.x)<1e-8f)continue;
   float t=(x-a.x)/(b.x-a.x);if(t<0||t>1)continue;
   y=MathF.Min(y,Mathf.Lerp(a.y,b.y,t));
  }
  return y;
 }
}


