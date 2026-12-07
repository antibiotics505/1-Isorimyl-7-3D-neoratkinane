using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;
using N=System.Numerics.Vector3;

namespace RatkinFacePlaybackTest;

// Numeric shell-to-skull placement. Source-mesh registration is owner-only. The menu worker
// runs the same rigid solver as HeadSurface; a hit seeds that renderer's original per-shell table.
sealed partial class FinalHeadPlacements59 {
 sealed record Input(Vector3[] Positions,int[] Faces,int[] Native=null,Vector3 Center=default);
 sealed record Head(string Digest,Input Geometry,Part[] Live);
 sealed record Shell(int Node,ulong Mask,bool Anchored,bool Hair,string Digest,Input Geometry);
 static Head[] catalog=[];
 static readonly FinalHeadPlacements59 none=new([],[],[],[]);
 readonly string[] heads;
 readonly Shell[] shells;
 readonly Input[] headInputs; // Detached numeric arrays; set only in a menu work item.
 RigidHeadwearPlacement59.Fit[][] fitted;
 FinalHeadPlacements59(string[] heads,Shell[] shells,Input[] inputs,RigidHeadwearPlacement59.Fit[][] fitted){
  this.heads=heads;this.shells=shells;headInputs=inputs;this.fitted=fitted;
 }
 internal bool HasHair=>shells.Any(s=>s.Hair);
 internal static bool HasHeads=>catalog.Length!=0;

 static string HeadDigest(Input input){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  Span<byte> length=stackalloc byte[4];
  System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(length,input.Positions.Length);
  hash.AppendData(length);hash.AppendData(MemoryMarshal.AsBytes(input.Positions.AsSpan()));
  System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(length,input.Faces.Length);hash.AppendData(length);
  hash.AppendData(MemoryMarshal.AsBytes(input.Faces.AsSpan()));if(input.Native!=null)hash.AppendData(MemoryMarshal.AsBytes(input.Native.AsSpan()));
  hash.AppendData(MemoryMarshal.AsBytes(new[]{input.Center}.AsSpan()));return Convert.ToHexString(hash.GetHashAndReset());
 }
 internal static void LoadHeads(IEnumerable<Part> variants){
  var grouped=new SortedDictionary<string,(Input Geometry,List<Part> Live)>(StringComparer.Ordinal);
  foreach(var head in variants.Distinct()){
   var input=new Input(head.basis,head.Topology.SelectMany(slot=>slot).ToArray(),
    Enumerable.Range(0,head.mesh.subMeshCount).SelectMany(head.mesh.GetIndices).ToArray(),head.mesh.bounds.center);
   string digest=HeadDigest(input);FinalShellHair59.RegisterHead(head,digest);
   if(!grouped.TryGetValue(digest,out var group))grouped.Add(digest,group=(input,new List<Part>()));
   group.Live.Add(head);
  }
  catalog=grouped.Select(k=>new Head(k.Key,k.Value.Geometry,k.Value.Live.ToArray())).ToArray();
 }
 internal static FinalHeadPlacements59 Capture(List<(Part Part,ulong Mask,bool Hair)> parts,Func<Part,int> index){
  if(parts.Count==0||!HasHeads)return none;
  var work=parts.Select(p=>{
   var input=new Input(p.Part.basis,p.Part.Topology.Where((_,slot)=>(p.Mask&(1UL<<slot))!=0).SelectMany(t=>t).ToArray());
   return new Shell(index(p.Part),p.Mask,p.Part.anchor=="head",p.Hair,HeadDigest(input),input);
  }).ToArray();
  return new(catalog.Select(c=>c.Digest).ToArray(),work,catalog.Select(c=>c.Geometry).ToArray(),null);
 }
 internal bool MatchesCatalog()=>shells.Length==0||fitted!=null&&heads.Length==catalog.Length&&
  heads.Select((digest,i)=>digest==catalog[i].Digest).All(valid=>valid);

 static N[] Numeric(Input input)=>input.Positions.Select(v=>new N(v.x,v.y,v.z)).ToArray();
 internal bool Ready=>fitted!=null;
 internal void Solve(CancellationToken token){
  if(fitted==null){
   var fits=new RigidHeadwearPlacement59.Fit[shells.Length][];
   var vertices=headInputs.Select(Numeric).ToArray();
   for(int s=0;s<shells.Length;s++){
    var shell=shells[s].Geometry;var shellVertices=Numeric(shell);
    fits[s]=new RigidHeadwearPlacement59.Fit[heads.Length];
    for(int h=0;h<heads.Length;h++){
     token.ThrowIfCancellationRequested();
     fits[s][h]=shells[s].Anchored?RigidHeadwearPlacement59.Resolve(shellVertices,shell.Faces,vertices[h],headInputs[h].Faces):new(1,N.Zero);
    }
   }
   token.ThrowIfCancellationRequested();fitted=fits;
  }
 }
 internal void Write(BinaryWriter w,CancellationToken token){
  w.Write(shells.Length);if(shells.Length==0)return;Solve(token);
  w.Write(heads.Length);foreach(string digest in heads)w.Write(digest);
  for(int s=0;s<shells.Length;s++){
   w.Write(shells[s].Node);w.Write(shells[s].Mask);w.Write(shells[s].Anchored);w.Write(shells[s].Hair);w.Write(shells[s].Digest);
   foreach(var fit in fitted[s]){w.Write(fit.Scale);w.Write(fit.Offset.X);w.Write(fit.Offset.Y);w.Write(fit.Offset.Z);}
  }
 }
 internal static FinalHeadPlacements59 Read(BinaryReader r,int nodeCount){
  int count=FinalFitWire.Count(r,28);if(count==0)return none;
  int total=FinalFitWire.Count(r,65);
  if(total==0)throw new InvalidDataException("Final shell without heads");
  var ids=new string[total];
  for(int i=0;i<total;i++){
   ids[i]=r.ReadString();
   if(ids[i].Length!=64||i>0&&StringComparer.Ordinal.Compare(ids[i-1],ids[i])>=0)throw new InvalidDataException("Final head key");
  }
  if((long)count*(12L+total*16L)>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("Final placements length");
  var shells=new Shell[count];var fits=new RigidHeadwearPlacement59.Fit[count][];
  var visited=new HashSet<(int,ulong)>();
  for(int i=0;i<count;i++){
   int node=r.ReadInt32();ulong mask=r.ReadUInt64();
   if((uint)node>=(uint)nodeCount||mask==0||!visited.Add((node,mask)))throw new InvalidDataException("Final head shell");
   bool anchored=r.ReadBoolean(),hair=r.ReadBoolean();string digest=r.ReadString();
   if(digest.Length!=64||!anchored&&!hair)throw new InvalidDataException("Final shell binding");
   shells[i]=new(node,mask,anchored,hair,digest,null);fits[i]=new RigidHeadwearPlacement59.Fit[total];
   for(int k=0;k<total;k++){
    float scale=r.ReadSingle(),x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle();
    if(!float.IsFinite(scale)||scale<=0||!float.IsFinite(x)||!float.IsFinite(y)||!float.IsFinite(z))
     throw new InvalidDataException("Final head placement");
    fits[i][k]=new(scale,new N(x,y,z));
   }
  }
  return new(ids,shells,null,fits);
 }
 internal void Install(Part[] parts){
  for(int i=0;i<shells.Length;i++){
   var shell=shells[i];
   if(shell.Hair)FinalShellHair59.RegisterShell(parts[shell.Node],shell.Mask,shell.Digest);
   if(!shell.Anchored)continue;
   for(int k=0;k<heads.Length;k++)foreach(var live in catalog[k].Live)
    HeadwearRuntime59.InstallFinalPlacement(parts[shell.Node],shell.Mask,live,fitted[i][k]);
  }
 }
}
