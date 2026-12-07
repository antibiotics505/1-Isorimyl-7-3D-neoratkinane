using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;

namespace RatkinFacePlaybackTest;

static partial class CapeCollarCoverage59 {
 // GarmentTopology59 already treats Part.basis and native connectivity as immutable.
 // Capture at that same boundary. Each lazy digest closes over detached numbers only.
 static readonly ConditionalWeakTable<Part,CapturedStrap> capturedStraps=new();
 static readonly ConditionalWeakTable<Part,CapturedSupport> capturedSupports=new();
 internal sealed class CapturedStrap {
  internal readonly Vector3[] Basis,Normals;
  internal readonly int[] Triangles;
  internal readonly int[][] Topology;
  internal readonly Lazy<byte[]> Digest;
  internal CapturedStrap(Part part,GarmentTopology59.Geometry known){
   Basis=(Vector3[])part.basis.Clone();
   Normals=(Vector3[])part.normals.Clone();
   Triangles=known?.Triangles??GarmentTopology59.ReadTriangles(part);
   Topology=part.Topology.Select(slot=>(int[])slot.Clone()).ToArray();
   Digest=new(()=>{
    using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    Field(hash,MemoryMarshal.AsBytes(Basis.AsSpan()));
    Field(hash,MemoryMarshal.AsBytes(Normals.AsSpan()));
    Field(hash,MemoryMarshal.AsBytes(Triangles.AsSpan()));
    foreach(var slot in Topology)Field(hash,MemoryMarshal.AsBytes(slot.AsSpan()));
    return hash.GetHashAndReset();
   });
  }
 }
 internal sealed class CapturedSupport {
  internal readonly Vector3[] Basis;
  internal readonly int[] Triangles;
  internal readonly Lazy<byte[]> Digest;
  internal CapturedSupport(Part part,GarmentTopology59.Geometry known){
   Basis=(Vector3[])part.basis.Clone();
   Triangles=known?.Triangles??GarmentTopology59.ReadTriangles(part);
   Digest=new(()=>{
    using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    Field(hash,MemoryMarshal.AsBytes(Basis.AsSpan()));
    Field(hash,MemoryMarshal.AsBytes(Triangles.AsSpan()));
    return hash.GetHashAndReset();
   });
  }
 }
 static void Field(IncrementalHash hash,ReadOnlySpan<byte> bytes){
  Span<byte> length=stackalloc byte[4];
  BinaryPrimitives.WriteInt32LittleEndian(length,bytes.Length);
  hash.AppendData(length);hash.AppendData(bytes);
 }
 // Advance when welding, Recess.Touch, SolveStrapPositions or MovedNormals changes.
 static readonly byte[] strapRevision=Encoding.UTF8.GetBytes("ratkin/strap-over-single-support/1\n"+
  ClothingFitCache59.SolverRevision+"\n"+typeof(IsoRim.Api).Assembly.ManifestModule.ModuleVersionId);
 internal static string StrapDiskKey(StrapInput input){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  Field(hash,strapRevision);
  Field(hash,input.Outer.Digest.Value);
  Field(hash,input.Inner.Digest.Value);
  Span<byte> bounds=stackalloc byte[8];
  BinaryPrimitives.WriteSingleLittleEndian(bounds,input.Bounds.min.y);
  BinaryPrimitives.WriteSingleLittleEndian(bounds.Slice(4),input.Bounds.size.y);
  Field(hash,bounds);
  // A null mask means all cloth. An empty or populated mask is a distinct contract.
  hash.AppendData(input.Flexible==null?new byte[]{0}:new byte[]{1});
  if(input.Flexible!=null)Field(hash,MemoryMarshal.AsBytes(input.Flexible.AsSpan()));
  return Convert.ToHexString(hash.GetHashAndReset());
 }
 internal sealed partial class StrapSolution {
  internal bool DiskHit {get;}
  internal bool Durable {get;private set;}
  internal StrapSolution(int vertices,byte[] packed){
   DiskHit=Durable=true;
   if(packed.Length==0)return;
   positions=new Vector3[vertices];normals=new Vector3[vertices];
   var vectors=MemoryMarshal.Cast<byte,Vector3>(packed.AsSpan());
   vectors.Slice(0,vertices).CopyTo(positions);vectors.Slice(vertices).CopyTo(normals);
  }
  internal void Persist(FitStore store,string key,long epoch,int vertices,CancellationToken token){
   if(epoch<0)return;
   byte[] packed=Array.Empty<byte>();
   if(positions!=null){
    packed=new byte[checked(vertices*24)];
    var vectors=MemoryMarshal.Cast<byte,Vector3>(packed.AsSpan());
    positions.AsSpan().CopyTo(vectors);
    normals.AsSpan().CopyTo(vectors.Slice(vertices));
   }
   Durable=store.WriteContact(key,epoch,vertices,packed,token);
  }
 }
 static bool StrapDiskLayout=>BitConverter.IsLittleEndian&&Unsafe.SizeOf<Vector3>()==12;
 static StrapSolution ReadStrap(StrapInput input,FitStore store,CancellationToken token,out string key,out long epoch,bool useResident=false){
  token.ThrowIfCancellationRequested();
  key=null;epoch=-1;
  if(!StrapDiskLayout)return null;
  key=StrapDiskKey(input);
  var bytes=useResident?store.ReadRuntimeContact(key,input.Basis.Length,out epoch):store.ReadContact(key,input.Basis.Length,out epoch);
  token.ThrowIfCancellationRequested();
  return bytes==null?null:new StrapSolution(input.Basis.Length,bytes);
 }
 internal static StrapSolution ResolveStrap(StrapInput input,FitStore store,CancellationToken token,OutfitKey? menuOutfit=null,bool useResident=false){
  var result=ReadStrap(input,store,token,out var key,out long epoch,useResident);
  if(result==null){
   result=SolveStrap(input,token);
   token.ThrowIfCancellationRequested();
   result.Persist(store,key,epoch,input.Basis.Length,token);
  }
  if(menuOutfit is {} outfit&&result.Durable)store.RememberContactHint(outfit,key,input.Basis.Length,false,epoch,token);
  token.ThrowIfCancellationRequested();
  return result;
 }
}
