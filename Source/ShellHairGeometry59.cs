using UnityEngine;
using N=System.Numerics.Vector3;

namespace RatkinFacePlaybackTest;

// All operations after the source/pose binding match the ordinary Hair path. Only the
// callback retrieving the two rigid projected-contact surfaces differs between hosts.
sealed record ShellHairGeometry59(Vector3[] Positions,int[][] Slots){
 internal static ShellHairGeometry59 Solve(Vector3[] mounted,int[] solid,Vector3[] head,int[] skull,Vector3[] hair,int[][] slots,
    Matrix4x4 binding,Func<Vector3[],int[],Vector3[]> project){
  static N[] Numeric(Vector3[] p)=>p.Select(v=>new N(v.x,v.y,v.z)).ToArray();
  var geometry=new HeadwearMeshContact59(Numeric(mounted),solid,Numeric(head),skull);
  var original=Numeric(hair.Select(binding.MultiplyPoint3x4).ToArray());
  var triangles=slots.SelectMany(t=>t).ToArray();
  var fitted=geometry.Fit(original,triangles,out var concealedRear);
  var committed=fitted.Select(p=>new Vector3(p.X,p.Y,p.Z)).ToArray();
  var resolved=project(committed,triangles);
  bool omitRear=concealedRear.Any(value=>value);
  if(ReferenceEquals(resolved,committed)&&fitted.SequenceEqual(original)&&!omitRear)return new(null,null);
  var inverse=binding.inverse;
  var positions=resolved.Select(inverse.MultiplyPoint3x4).ToArray();
  if(!omitRear)return new(positions,slots);
  var result=new int[slots.Length][];
  for(int i=0;i<slots.Length;i++){
   var indices=slots[i];var visible=new List<int>(indices.Length);
   for(int j=0;j<indices.Length;j+=3){
    int x=indices[j],y=indices[j+1],z=indices[j+2];
    if(concealedRear[x]&&concealedRear[y]&&concealedRear[z])continue;
    visible.Add(x);visible.Add(y);visible.Add(z);
   }
   result[i]=visible.ToArray();
  }
  return new(positions,result);
 }
 internal Mesh Install(Mesh source,FinalShellHair59.Hair original=null){
  if(Positions==null)return source;
  var mesh=new Mesh{name=source.name+" headwear contact",indexFormat=source.indexFormat};
  try{
   // The loaded catalog owns these immutable streams. Generated or live-fit sources
   // retain their regular native reads. Nothing new is written to the disk record.
   mesh.vertices=Positions;mesh.normals=original?.Normals??source.normals;
   mesh.uv=original?.Uv??source.uv;mesh.tangents=original?.Tangents??source.tangents;
   mesh.subMeshCount=Slots.Length;for(int i=0;i<Slots.Length;i++)mesh.SetTriangles(Slots[i],i);
   mesh.RecalculateBounds();return mesh;
  }catch{UnityEngine.Object.Destroy(mesh);throw;}
 }
 internal byte[] Bytes(){
  using var s=new MemoryStream();using var w=new BinaryWriter(s);
  w.Write(1);w.Write(Positions!=null);
  if(Positions!=null){FinalFitWire.Array(w,Positions);w.Write(Slots.Length);foreach(var slot in Slots)FinalFitWire.Array(w,slot);}
  w.Flush();return s.ToArray();
 }
 internal static ShellHairGeometry59 Read(byte[] bytes,int vertices,int slots){
  if(bytes==null)return null;
  try{
   using var s=new MemoryStream(bytes,false);using var r=new BinaryReader(s);
   if(r.ReadInt32()!=1)return null;
   Vector3[] p=null;int[][] faces=null;
   if(r.ReadBoolean()){
    p=FinalFitWire.Vectors(r,vertices);if(r.ReadInt32()!=slots)return null;
    faces=new int[slots][];
    for(int i=0;i<slots;i++){
     var f=faces[i]=FinalFitWire.Array<int>(r);
     if(f.Length%3!=0||f.Any(v=>(uint)v>=(uint)vertices))return null;
    }
   }
   return s.Position==s.Length?new(p,faces):null;
  }catch(Exception e) when(e is IOException or InvalidDataException or ArgumentException or OverflowException){return null;}
 }
}
