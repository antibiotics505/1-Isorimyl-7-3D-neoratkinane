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
 // Only completed digests are shared between owner and worker. A draw never joins
 // a Lazy evaluation that another subscriber started.
 sealed class ContactDigests {
  byte[] outer,inner;
  public byte[] Read(bool isOuter)=>isOuter?Volatile.Read(ref outer):Volatile.Read(ref inner);
  public byte[] Publish(bool isOuter,byte[] digest)=>isOuter?
   Interlocked.CompareExchange(ref outer,digest,null)??digest:Interlocked.CompareExchange(ref inner,digest,null)??digest;
 }
 static readonly ConditionalWeakTable<Part,ContactDigests> contactDigests=new();

 // The wire has one flat native index field, followed (outer only) by a separate
 // length-delimited field for each authored material slot. These are distinct inputs.
 static byte[] SurfaceDigest(Vector3[] basis,Vector3[] normals,int[] native,int[][] ranges,int[][] topology){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  Field(hash,MemoryMarshal.AsBytes(basis.AsSpan()));
  if(normals!=null)Field(hash,MemoryMarshal.AsBytes(normals.AsSpan()));
  if(native!=null)Field(hash,MemoryMarshal.AsBytes(native.AsSpan()));
  else{
   int bytes=0;foreach(var range in ranges)bytes=checked(bytes+checked(range.Length*sizeof(int)));
   FieldLength(hash,bytes);
   foreach(var range in ranges)hash.AppendData(MemoryMarshal.AsBytes(range.AsSpan()));
  }
  if(topology!=null)foreach(var slot in topology)Field(hash,MemoryMarshal.AsBytes(slot.AsSpan()));
  return hash.GetHashAndReset();
 }
 internal static byte[] OwnerSurfaceDigest(Part part,bool isOuter){
  var holder=contactDigests.GetOrCreateValue(part);
  if(holder.Read(isOuter) is {} done)return done;
  if(isOuter&&capturedStraps.TryGetValue(part,out var outer))
   return holder.Publish(true,SurfaceDigest(outer.Basis,outer.Normals,outer.Triangles,null,outer.Topology));
  if(!isOuter&&capturedSupports.TryGetValue(part,out var inner))
   return holder.Publish(false,SurfaceDigest(inner.Basis,null,inner.Triangles,null,null));
  int[] native=null;int[][] ranges=null;
  if(GarmentTopology59.TryGetGeometry(part,out var known))native=known.Triangles;
  else {
   ranges=new int[part.mesh.subMeshCount][];
   for(int i=0;i<ranges.Length;i++)ranges[i]=part.mesh.GetIndices(i);
  }
  return holder.Publish(isOuter,SurfaceDigest(part.basis,isOuter?part.normals:null,native,ranges,isOuter?part.Topology:null));
 }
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
   var holder=contactDigests.GetOrCreateValue(part);
   Digest=new(()=>holder.Read(true)??holder.Publish(true,SurfaceDigest(Basis,Normals,Triangles,null,Topology)));
  }
 }
 internal sealed class CapturedSupport {
  internal readonly Vector3[] Basis;
  internal readonly int[] Triangles;
  internal readonly Lazy<byte[]> Digest;
  internal CapturedSupport(Part part,GarmentTopology59.Geometry known){
   Basis=(Vector3[])part.basis.Clone();
   Triangles=known?.Triangles??GarmentTopology59.ReadTriangles(part);
   var holder=contactDigests.GetOrCreateValue(part);
   Digest=new(()=>holder.Read(false)??holder.Publish(false,SurfaceDigest(Basis,null,Triangles,null,null)));
  }
 }
 static void FieldLength(IncrementalHash hash,int count){
  Span<byte> length=stackalloc byte[4];
  BinaryPrimitives.WriteInt32LittleEndian(length,count);
  hash.AppendData(length);
 }
 static void Field(IncrementalHash hash,ReadOnlySpan<byte> bytes){
  FieldLength(hash,bytes.Length);hash.AppendData(bytes);
 }
 // Advance when welding, Recess.Touch, SolveStrapPositions or MovedNormals changes.
 static readonly byte[] strapRevision=Encoding.UTF8.GetBytes("ratkin/strap-over-single-support/1\n"+
  ClothingFitCache59.SolverRevision+"\n"+typeof(IsoRim.Api).Assembly.ManifestModule.ModuleVersionId);
 internal static string StrapDiskKey(StrapInput input)=>
  StrapDiskKey(input.Outer.Digest.Value,input.Inner.Digest.Value,input.Bounds,input.Flexible);
 internal static string OwnerStrapKey(Part outer,Part inner,bool[] flexible)=>
  StrapDiskKey(OwnerSurfaceDigest(outer,true),OwnerSurfaceDigest(inner,false),outer.mesh.bounds,flexible);
 static string StrapDiskKey(byte[] outer,byte[] inner,Bounds actualBounds,bool[] flexible){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  Field(hash,strapRevision);
  Field(hash,outer);
  Field(hash,inner);
  Span<byte> bounds=stackalloc byte[8];
  BinaryPrimitives.WriteSingleLittleEndian(bounds,actualBounds.min.y);
  BinaryPrimitives.WriteSingleLittleEndian(bounds.Slice(4),actualBounds.size.y);
  Field(hash,bounds);
  // A null mask means all cloth. An empty or populated mask is a distinct contract.
  hash.AppendData(flexible==null?new byte[]{0}:new byte[]{1});
  if(flexible!=null)Field(hash,MemoryMarshal.AsBytes(flexible.AsSpan()));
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
  var found=ReadStrapRecord(key,input.Basis.Length,store,out epoch,useResident);
  token.ThrowIfCancellationRequested();
  return found;
 }
 static StrapSolution ReadStrapRecord(string key,int count,FitStore store,out long epoch,bool useResident){
  var bytes=useResident?store.ReadRuntimeContact(key,count,out epoch):store.ReadContact(key,count,out epoch);
  return bytes==null?null:new StrapSolution(count,bytes);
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
