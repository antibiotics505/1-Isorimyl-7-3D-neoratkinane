using UnityEngine;
namespace RatkinFacePlaybackTest;

// The head and Neck_Interface share the tuck pivot. Give the matching body rim
// the same pose, fading to the fixed torso below it. Rest assets stay immutable.
static class NeckPose53 {
 sealed class Cache {
  public Part Rest,Posed,Crawl; public bool Child,Baby; public float Angle=float.NaN,CrawlAngle=float.NaN;
  public Cache(Part rest,Part posed){Rest=rest;Posed=posed;}
 }
 static Cache thin,hulk,fat,adultThin,child,baby,babyNeck;
 static readonly Dictionary<Part,Cache> clothing=new();
 public static void RegisterClothing(Part rest){
  var cache=new Cache(rest,new Part(rest,rest.mesh.name+"_NeckPose53"));
  clothing.Add(rest,cache);Rebuild(cache,PlaybackMod.DownedHeadTuck);
 }
 public static bool Bypass=default;
 public static int Rebuilds {get;private set;}
 public static int Draws {get;private set;}
 static readonly Vector3 Pivot=new(0,1.744f*.46f,.014f);
 public static void Register(Part rest,string file,int slot){
  var posed=new Part(file,new MeshInfo{name=rest.mesh.name+"_NeckPose53",anchor=rest.anchor}){module=rest.module};
  var cache=new Cache(rest,posed){Child=slot==4,Baby=slot>=5};
  if(slot==6)babyNeck=cache;else if(slot==5)baby=cache;else if(slot==4)child=cache;else if(slot==3)adultThin=cache;else if(slot==2)fat=cache;else if(slot==1)hulk=cache;else thin=cache;
  Rebuild(cache,cache.Baby?18:PlaybackMod.DownedHeadTuck);
 }
 static float Fade(float x,float lo,float hi){float t=Mathf.Clamp01((x-lo)/(hi-lo));return t*t*t*(10+t*(-15+6*t));}
 public static float Weight(Vector3 p){
  var q=p/.46f;float radius=Mathf.Sqrt(q.x*q.x/(.105f*.105f)+(q.z-.014f/.46f)*(q.z-.014f/.46f)/(.155f*.155f));
  return Fade(q.y,1.60f,1.720f)*(1-Fade(radius,1.05f,1.60f));
 }
 public static Vector3 Warp(Vector3 p,float angle)=>Pivot+Quaternion.AngleAxis(angle*Weight(p),Vector3.right)*(p-Pivot);
 static Vector3 Canonical(Cache c,Vector3 p)=>c.Baby?Pivot+(p-BabyBody58.Neck)/BabyBody58.HeadScale:c.Child?Pivot+(p-ChildBody57.Neck)/ChildBody57.HeadScale:p;
 static Vector3 Warp(Cache c,Vector3 p,float angle){if(!c.Child&&!c.Baby)return Warp(p,angle);var pivot=c.Baby?BabyBody58.Neck:ChildBody57.Neck;return pivot+Quaternion.AngleAxis(angle*Weight(Canonical(c,p)),Vector3.right)*(p-pivot);}
 static void Rebuild(Cache c,float angle,bool crawl=false){
  if((crawl?c.CrawlAngle:c.Angle)==angle)return;
  var posed=crawl?c.Crawl??=new Part(c.Rest,(Vector3[])c.Rest.basis.Clone(),(Vector3[])c.Rest.normals.Clone(),c.Rest.mesh.name+"_CrawlNeck"):c.Posed;
  const float eps=.00004f;
  for(int i=0;i<c.Rest.basis.Length;i++){
   var p=c.Rest.basis[i];float w=Weight(Canonical(c,p));var n=c.Rest.normals[i];
   if(w==0||angle==0){posed.points[i]=p;posed.currentNormals[i]=n;continue;}
   posed.points[i]=Warp(c,p,angle);
   // Cofactor inverse transpose of the complete weighted warp, not just rotation.
   var dx=(Warp(c,p+Vector3.right*eps,angle)-Warp(c,p-Vector3.right*eps,angle))/(2*eps);
   var dy=(Warp(c,p+Vector3.up*eps,angle)-Warp(c,p-Vector3.up*eps,angle))/(2*eps);
   var dz=(Warp(c,p+Vector3.forward*eps,angle)-Warp(c,p-Vector3.forward*eps,angle))/(2*eps);
   float determinant=Vector3.Dot(dx,Vector3.Cross(dy,dz));
   if(determinant<=.1f)throw new InvalidDataException("NeckPose53 inverted local deformation");
   posed.currentNormals[i]=(Vector3.Cross(dy,dz)*n.x+Vector3.Cross(dz,dx)*n.y+Vector3.Cross(dx,dy)*n.z).normalized;
  }
  if(posed.HasMesh)posed.Upload();
  else{
   posed.EnsureMesh();
   posed.CheckPartitions();
   // Upload updates the live bounds, leaving the authored rest bounds cached.
   posed.CachedBounds=c.Rest.CachedBounds;
  }
  if(crawl)c.CrawlAngle=angle;else c.Angle=angle;Rebuilds++;
 }
 public static Part Resolve(Part rest,bool tucked,bool crawl=false){
  if((!tucked&&!crawl)||Bypass)return rest;
  var c=ReferenceEquals(rest,baby?.Rest)?baby:ReferenceEquals(rest,babyNeck?.Rest)?babyNeck:ReferenceEquals(rest,child?.Rest)?child:ReferenceEquals(rest,thin?.Rest)?thin:ReferenceEquals(rest,hulk?.Rest)?hulk:ReferenceEquals(rest,fat?.Rest)?fat:ReferenceEquals(rest,adultThin?.Rest)?adultThin:null;
  if(c==null)clothing.TryGetValue(rest,out c);
  if(c==null)return rest;Rebuild(c,crawl?-PlaybackMod.CrawlHeadLift:c.Baby?18:PlaybackMod.DownedHeadTuck,crawl);Draws++;return crawl?c.Crawl:c.Posed;
 }
}
