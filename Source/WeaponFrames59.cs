using IsoRim;
using UnityEngine;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 static void LoadFrames(Definition d,PartData part,LoadedPart loaded,string name){
  if(part.frames==null)return;
  if(part.frames.Length==0||part.frames[0]!=part.mesh||part.frames.Any(path=>!d.files.ContainsKey(path)))
   throw new InvalidDataException("Unbound weapon frame or missing neutral frame");
  loaded.Frames=new Mesh[part.frames.Length];loaded.Frames[0]=loaded.Mesh.mesh;
  for(int i=1;i<part.frames.Length;i++){
   var frame=new Part(Path.Combine(PlaybackMod.Pack.RootDir,part.frames[i]),new MeshInfo{name=name+"/"+part.partId+"/"+i,anchor="body"});
   loaded.Frames[i]=frame.mesh;
   if(frame.mesh.vertexCount!=loaded.Mesh.mesh.vertexCount||frame.mesh.subMeshCount!=loaded.Mesh.mesh.subMeshCount)
    throw new InvalidDataException("Weapon frame topology layout mismatch");
  }
 }
 static Mesh FrameMesh(LoadedPart part,int index)=>part.Frames==null?part.Mesh.mesh:part.Frames[index];
}
