using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Rebuildable local results, separate from authored assets and registry files.
static class ClothingFitCache59 {
 // Advance whenever fitting or collision-envelope semantics change.
 public const string SolverRevision="clothing59-fit-4-layer-support";
 public static string DirectoryPath=>Store.DirectoryPath;
 static ClothingCache.FitStore store;
 internal static ClothingCache.FitStore Store {
  get {
   if(store!=null)return store;
   var candidate=new ClothingCache.FitStore(GenFilePaths.SaveDataFolderPath);
   return Interlocked.CompareExchange(ref store,candidate,null)??candidate;
  }
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Part,string> fingerprints=new();
 public static string Fingerprint(Part part){
  if(fingerprints.TryGetValue(part,out var hash))return hash;
  // Buffer small scalar writes. Large packed vector and index spans go straight
  // into the incremental hash instead of materializing the whole fingerprint wire.
  using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  using var stream=new BufferedStream(new HashSink(digest));
  using var writer=new BinaryWriter(stream,Encoding.UTF8,true);
  writer.Write(part.anchor);writer.Write(part.basis.Length);
  FingerprintVectors(writer,part.basis);FingerprintVectors(writer,part.normals);
  foreach(var uv in part.mesh.uv){writer.Write(uv.x);writer.Write(uv.y);}
  foreach(var uv in part.mesh.uv2){writer.Write(uv.x);writer.Write(uv.y);}
  writer.Write(part.mesh.subMeshCount);
  var indices=new List<int>();
  for(int s=0;s<part.mesh.subMeshCount;s++){writer.Write(part.materialIds[s]);part.mesh.GetTriangles(indices,s);writer.Write(indices.Count);
   if(BitConverter.IsLittleEndian)writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(indices)));
   else foreach(int index in indices)writer.Write(index);
  }
  writer.Flush();hash=Convert.ToHexString(digest.GetHashAndReset());fingerprints.Add(part,hash);return hash;
 }
 // BufferedStream forwards large spans to this overload. No TransformBlock
 // destination or per-thread pooled buffer proportional to vertex count is needed.
 sealed class HashSink(IncrementalHash digest):Stream {
  public override bool CanRead=>false;
  public override bool CanSeek=>false;
  public override bool CanWrite=>true;
  public override long Length=>throw new NotSupportedException();
  public override long Position {get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
  public override void Flush(){}
  public override void Write(byte[] buffer,int offset,int count)=>digest.AppendData(buffer,offset,count);
  public override void Write(ReadOnlySpan<byte> buffer)=>digest.AppendData(buffer);
  public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
  public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
  public override void SetLength(long value)=>throw new NotSupportedException();
 }
 // The canonical fingerprint writes three little-endian IEEE floats per vertex.
 // A compatibility runtime can expose a padded or reordered vector layout.
 static readonly bool packedXyz=PackedXyz();
 static bool PackedXyz(){
  if(!BitConverter.IsLittleEndian||RuntimeHelpers.IsReferenceOrContainsReferences<Vector3>()||
     Unsafe.SizeOf<Vector3>()!=12)return false;
  var probe=new[]{new Vector3(1f,2f,3f)};
  var words=MemoryMarshal.Cast<Vector3,float>(probe.AsSpan());
  return words[0]==probe[0].x&&words[1]==probe[0].y&&words[2]==probe[0].z;
 }
 static void FingerprintVectors(BinaryWriter writer,Vector3[] values){
  if(packedXyz)writer.Write(MemoryMarshal.AsBytes(values.AsSpan()));
  else Vectors(writer,values);
 }
 public static string Key(string def,string shape,string profile,Part source,Part body,IReadOnlyList<Part> lower,bool covered){
  string input=string.Join("\n",SolverRevision,FitEngineIdentity59.Text,def,shape,profile,Fingerprint(source),Fingerprint(body),string.Join("/",lower.Select(Fingerprint)),covered);
  return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
 }
 internal static void Vectors(BinaryWriter writer,Vector3[] values){foreach(var v in values){writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);}}
 public static object Snapshot()=>new{SolverRevision,DirectoryPath,Store.OpenAttempts,Store.WrittenBytes,Store.Commits,Store.Failures,writes=Store.Writer.Snapshot(),AutomaticClothingFit59.PendingSheetWrites,AutomaticClothingFit59.PeakSheetReplay,AutomaticClothingFit59.UntrackedSheetWrites};
}

// The loaded engine boundary is part of all three existing wire identities. A new
// MVID has no portable equivalence guarantee; retain the exact-key miss on rebuild.
internal static class FitEngineIdentity59 {
    static readonly Guid module = typeof(IsoRim.Api).Assembly.ManifestModule.ModuleVersionId;
    static readonly byte[] bytes = module.ToByteArray();
    internal static readonly string Text = module.ToString("D");
    internal static void AppendTo(BinaryWriter writer) => writer.Write(bytes);
}
