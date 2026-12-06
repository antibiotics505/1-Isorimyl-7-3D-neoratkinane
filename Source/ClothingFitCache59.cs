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
 public static string DirectoryPath=>Path.Combine(GenFilePaths.SaveDataFolderPath,"ClothingFitCache59");
 internal static readonly ClothingCache.FitStore Store=new(GenFilePaths.SaveDataFolderPath);
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Part,string> fingerprints=new();
 public static string Fingerprint(Part part){
  if(fingerprints.TryGetValue(part,out var hash))return hash;
  using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.UTF8,true);
  writer.Write(part.anchor);writer.Write(part.basis.Length);
  Vectors(writer,part.basis);Vectors(writer,part.normals);
  foreach(var uv in part.mesh.uv){writer.Write(uv.x);writer.Write(uv.y);}
  foreach(var uv in part.mesh.uv2){writer.Write(uv.x);writer.Write(uv.y);}
  writer.Write(part.mesh.subMeshCount);
  var indices=new List<int>();
  for(int s=0;s<part.mesh.subMeshCount;s++){writer.Write(part.materialIds[s]);part.mesh.GetTriangles(indices,s);writer.Write(indices.Count);foreach(int index in indices)writer.Write(index);}
  writer.Flush();hash=Convert.ToHexString(SHA256.HashData(stream.ToArray()));fingerprints.Add(part,hash);return hash;
 }
 public static string Key(string def,string shape,string profile,Part source,Part body,IReadOnlyList<Part> lower,bool covered){
  string input=string.Join("\n",SolverRevision,typeof(IsoRim.Api).Assembly.ManifestModule.ModuleVersionId,def,shape,profile,Fingerprint(source),Fingerprint(body),string.Join("/",lower.Select(Fingerprint)),covered);
  return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
 }
 public static AutomaticClothingFit59.Result ReadSheet(string key,Part source,bool covered,long epoch,ClothingCache.FitSlot slot=null){
  try{
   byte[] file=Store.ReadSheet(key,epoch,slot);if(file==null)return null;
   if(file.Length<32||!SHA256.HashData(file.AsSpan(32)).AsSpan().SequenceEqual(file.AsSpan(0,32)))throw new InvalidDataException("checksum");
   using var reader=new BinaryReader(new MemoryStream(file,32,file.Length-32,false));
   if(reader.ReadInt32()!=1||reader.ReadString()!=key||reader.ReadInt32()!=source.basis.Length)throw new InvalidDataException("identity/count");
   if(reader.ReadBoolean())throw new InvalidDataException("Unexpected sheet pose");
   var result=new AutomaticClothingFit59.Result{Pass=true,CacheKey=key,Origin="disk",MaxMove=reader.ReadSingle(),MaxStretch=reader.ReadSingle(),Changed=reader.ReadInt32(),SourceSize=source.mesh.bounds.size};
   result.Poses=JsonSerializer.Deserialize<object[]>(reader.ReadString());
   Vector3[] ReadVectors(){var v=new Vector3[source.basis.Length];for(int i=0;i<v.Length;i++){v[i]=new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());if(!float.IsFinite(v[i].x)||!float.IsFinite(v[i].y)||!float.IsFinite(v[i].z))throw new InvalidDataException("nonfinite geometry");}return v;}
   var points=ReadVectors();var normals=ReadVectors();
   if(reader.BaseStream.Position!=reader.BaseStream.Length||!float.IsFinite(result.MaxMove)||!float.IsFinite(result.MaxStretch))throw new InvalidDataException("payload");
   result.Part=new Part(source,points,normals,"Clothing59_Cached_"+key);
   result.Envelope=new GarmentEnvelope59(result.Part,coveredTailRoot:covered,rearRootBarrier:false);
   result.FittedSize=result.Part.mesh.bounds.size;return result;
  }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
   Log.Warning("[Clothing59] Ignoring local fit cache "+key+": "+e.Message);return null;
  }
 }
 public static void WriteSheet(AutomaticClothingFit59.Result result,Part source,long epoch,ClothingCache.FitReceipt receipt=null){
  if(!result.Pass||result.Part==null||result.Downed!=null||!result.Part.SameImmutableTopology(source)||!result.Part.mesh.uv2.SequenceEqual(source.mesh.uv2))return;
  try{
   bool Valid(byte[] file){
    using var read=new BinaryReader(new MemoryStream(file,32,file.Length-32,false));
    try{
     if(read.ReadInt32()!=1||read.ReadString()!=result.CacheKey||read.ReadInt32()!=result.Part.basis.Length)return false;
     if(read.ReadBoolean())return false;
     if(!float.IsFinite(read.ReadSingle())||!float.IsFinite(read.ReadSingle()))return false;
     read.ReadInt32();JsonSerializer.Deserialize<object[]>(read.ReadString());
     if(24L*result.Part.basis.Length!=read.BaseStream.Length-read.BaseStream.Position)return false;
     while(read.BaseStream.Position<read.BaseStream.Length)if(!float.IsFinite(read.ReadSingle()))return false;
     return true;
    }catch(Exception e) when(e is IOException or JsonException or FormatException){return false;}
   }
   Store.WriteSheet(result.CacheKey,epoch,Valid,()=>{
   using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.UTF8,true);
   writer.Write(1);writer.Write(result.CacheKey);writer.Write(result.Part.basis.Length);writer.Write(false);
   writer.Write(result.MaxMove);writer.Write(result.MaxStretch);writer.Write(result.Changed);writer.Write(JsonSerializer.Serialize(result.Poses));
   Vectors(writer,result.Part.basis);Vectors(writer,result.Part.normals);
   writer.Flush();
    return stream.ToArray();
   },receipt);
  }catch(Exception e) when(e is IOException or UnauthorizedAccessException or OperationCanceledException){
   Log.Warning("[Clothing59] Could not save local fit; current in-memory fit retained: "+e.Message);
  }
 }
 static void Vectors(BinaryWriter writer,Vector3[] values){foreach(var v in values){writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);}}
 public static object Snapshot()=>new{SolverRevision,DirectoryPath,Store.OpenAttempts,Store.WrittenBytes,Store.Commits,Store.Failures};
}
