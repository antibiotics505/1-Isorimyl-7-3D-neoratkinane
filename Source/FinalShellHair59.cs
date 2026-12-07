using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;
using RatkinFacePlaybackTest.ClothingCache;

namespace RatkinFacePlaybackTest;

// Registered identities belong to catalog and hydrated shells. Late/replaced render geometry
// keeps the normal live fit as soon as any binding is unrecognized.
static class FinalShellHair59 {
 internal sealed record Hair(string Digest,Vector3[] Points,int[][] Slots,Vector3[] Normals,Vector2[] Uv,Vector4[] Tangents);
 static readonly ConditionalWeakTable<Mesh,Hair> hairs=new();
 sealed record Neutral(string Key,Vector3 Center);
 static readonly ConditionalWeakTable<Part,Neutral> headIds=new();
 static readonly ConditionalWeakTable<Part,Dictionary<ulong,string>> shellIds=new();
 sealed class LastHead { public Part Part; }
 static readonly ConditionalWeakTable<Verse.Pawn,LastHead> lastHeads=new();
 internal static void ObserveHead(Verse.Pawn pawn,Part part)=>lastHeads.GetOrCreateValue(pawn).Part=part;
 internal static string CurrentHead(Verse.Pawn pawn)=>lastHeads.TryGetValue(pawn,out var last)&&last.Part!=null&&headIds.TryGetValue(last.Part,out var id)?id.Key:null;
 internal static void RegisterHead(Part head,string digest)=>headIds.AddOrUpdate(head,new(digest,head.mesh.bounds.center));
 internal static void RegisterShell(Part shell,ulong mask,string digest)=>shellIds.GetOrCreateValue(shell)[mask]=digest;
 internal static void RegisterHair(Mesh mesh,Vector3[] points,int[][] slots,Vector3[] normals,Vector2[] uv,Vector4[] tangents){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  void Count(int value){Span<byte> n=stackalloc byte[4];System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(n,value);hash.AppendData(n);}
  Count(points.Length);hash.AppendData(MemoryMarshal.AsBytes(points.AsSpan()));
  foreach(var s in slots){Count(s.Length);hash.AppendData(MemoryMarshal.AsBytes(s.AsSpan()));}
  hairs.AddOrUpdate(mesh,new(Convert.ToHexString(hash.GetHashAndReset()),points,slots,normals,uv,tangents));
 }
 internal static bool TrySource(Mesh mesh,out Hair data)=>hairs.TryGetValue(mesh,out data);
 internal static string Address(string shell,ulong slots,string head,Hair hair,Matrix4x4 binding,Matrix4x4 placement){
  using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
  w.Write("Ratkin shell hair/1");w.Write(typeof(FinalShellHair59).Module.ModuleVersionId.ToByteArray());w.Write(typeof(Mesh).Module.ModuleVersionId.ToByteArray());
  w.Write(shell);w.Write(slots);w.Write(head);w.Write(hair.Digest);
  foreach(var m in new[]{binding,placement})for(int r=0;r<4;r++)for(int c=0;c<4;c++)w.Write(m[r,c]);
  w.Flush();return Convert.ToHexString(SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length)));
 }
 sealed record Resident(string Key,long Epoch,ShellHairGeometry59 Result);
 static readonly Resident[] resident=new Resident[16];static int next;
 internal static long DiskHits,DirectReads;
 public sealed record Witness(int Frame,string Route,string Key,ulong Slots,string Shell,string Head,string Hair,bool UsesOriginal);
 static readonly ConditionalWeakTable<Verse.Pawn,Witness> observed=new();
 internal static Witness Review(Verse.Pawn pawn)=>observed.TryGetValue(pawn,out var w)?w:null;
 internal static void Mark(Verse.Pawn pawn,string route,string key,ulong slots,Part shell,Part head,Mesh hair,Mesh shown)=>
  observed.AddOrUpdate(pawn,new(UnityEngine.Time.frameCount,route,key,slots,shell.mesh.name,head.mesh.name,hair.name,ReferenceEquals(hair,shown)));

 internal static ShellHairGeometry59 Load(string key,Hair hair,long gen,CancellationToken token)=>Load(key,hair,gen,token,out _);
 static ShellHairGeometry59 Load(string key,Hair hair,long gen,CancellationToken token,out string route){
  route="resident";
  var store=ClothingFitCache59.Store;
  for(int i=0;i<resident.Length;i++){var slot=Volatile.Read(ref resident[i]);if(slot?.Epoch==gen&&slot.Key==key&&gen==store.ContactGeneration)return slot.Result;}
  route="disk";
  if(!token.CanBeCanceled&&Verse.UnityData.IsInMainThread)Interlocked.Increment(ref DirectReads);
  var result=ShellHairGeometry59.Read(store.ReadFinal(key,out _,token),hair.Points.Length,hair.Slots.Length);
  token.ThrowIfCancellationRequested();
  if(store.ContactGeneration!=gen||result==null)return null;
  int index=(int)((uint)Interlocked.Increment(ref next)%(uint)resident.Length);
  Volatile.Write(ref resident[index],new(key,gen,result));Interlocked.Increment(ref DiskHits);return result;
 }
 internal static bool TryRead(Part shell,ulong slots,Mesh mesh,Part head,Matrix4x4 ear,Matrix4x4 placement,out ShellHairGeometry59 hit,out Hair original,out string key,out string route){
  hit=null;original=null;key=null;route="unbound";
  if(!shellIds.TryGetValue(shell,out var data)||!data.TryGetValue(slots,out var digest)||
     !headIds.TryGetValue(head,out var neutral)||!FinalFitWire.Same(neutral.Center,head.mesh.bounds.center)||!TrySource(mesh,out original))return false;
  key=Address(digest,slots,neutral.Key,original,ear,placement);var store=ClothingFitCache59.Store;
  hit=Load(key,original,store.ContactGeneration,CancellationToken.None,out route);return hit!=null;
 }
}
