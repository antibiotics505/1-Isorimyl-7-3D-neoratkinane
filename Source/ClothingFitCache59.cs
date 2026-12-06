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
  using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.UTF8,true);
  writer.Write(part.anchor);writer.Write(part.basis.Length);
  FingerprintVectors(writer,part.basis);FingerprintVectors(writer,part.normals);
  foreach(var uv in part.mesh.uv){writer.Write(uv.x);writer.Write(uv.y);}
  foreach(var uv in part.mesh.uv2){writer.Write(uv.x);writer.Write(uv.y);}
  writer.Write(part.mesh.subMeshCount);
  var indices=new List<int>();
  for(int s=0;s<part.mesh.subMeshCount;s++){writer.Write(part.materialIds[s]);part.mesh.GetTriangles(indices,s);writer.Write(indices.Count);foreach(int index in indices)writer.Write(index);}
  writer.Flush();hash=Convert.ToHexString(SHA256.HashData(stream.GetBuffer().AsSpan(0,checked((int)stream.Length))));fingerprints.Add(part,hash);return hash;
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
