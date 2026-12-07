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
  w.Write("Ratkin shell hair/1");w.Write(CacheCompatibility59.ShellHairVersion);w.Write(CacheCompatibility59.SharedSolverVersion);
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

 static ShellHairGeometry59 FindResident(string key,long generation){
  for(int i=0;i<resident.Length;i++){
   var slot=Volatile.Read(ref resident[i]);
   if(slot?.Epoch==generation&&slot.Key==key&&ClothingFitCache59.Store.ContactGeneration==generation)return slot.Result;
  }
  return null;
 }
 internal static ShellHairGeometry59 Load(string key,Hair hair,long gen,CancellationToken token)=>Load(key,hair,gen,token,out _);
 static ShellHairGeometry59 Load(string key,Hair hair,long gen,CancellationToken token,out string route){
  route="resident";
  var store=ClothingFitCache59.Store;
  if(FindResident(key,gen) is {} cached)return cached;
  route="disk";
  if(!token.CanBeCanceled&&Verse.UnityData.IsInMainThread)Interlocked.Increment(ref DirectReads);
  var result=ShellHairGeometry59.Read(store.ReadFinal(key,out _,token),hair.Points.Length,hair.Slots.Length);
  token.ThrowIfCancellationRequested();
  if(store.ContactGeneration!=gen||result==null)return null;
  int index=(int)((uint)Interlocked.Increment(ref next)%(uint)resident.Length);
  Volatile.Write(ref resident[index],new(key,gen,result));Interlocked.Increment(ref DiskHits);return result;
 }

 internal enum DrawRead { Pending, Ready, LiveFit }
 readonly record struct Binding(ulong Slots,Matrix4x4 Ear,Matrix4x4 Placement,string Shell,string Head,string Hair,long Generation);
 // Offscreen pawns do not extend the residency of decoded meshes or retain retired Unity sources.
 sealed class ReadResult(ShellHairGeometry59 geometry,string route):IFitInstallData {
  internal readonly WeakReference<ShellHairGeometry59> Hit=geometry==null?null:new(geometry);
  internal readonly string Route=route;
 }
 sealed class Request(Binding binding,Part shell,Part head,Mesh source,object style,string key){
  readonly WeakReference<Part> shellPart=new(shell),headPart=new(head);
  readonly WeakReference<Mesh> sourceMesh=new(source);
  internal readonly string Key=key;
  internal long Session;
  internal (bool Ready,long Revision)? WaitingForCapacity;
  internal FitSubscription Subscription;
  internal ReadResult Result;
  static bool Same<T>(WeakReference<T> expected,T current) where T:class=>
   expected.TryGetTarget(out var actual)&&ReferenceEquals(actual,current);
  internal bool UsesShell(Part current,object currentStyle)=>Same(shellPart,current)&&ReferenceEquals(style,currentStyle);
  internal bool Matches(Binding current,Part currentShell,Part currentHead,Mesh currentSource,object currentStyle)=>
   binding==current&&UsesShell(currentShell,currentStyle)&&Same(headPart,currentHead)&&Same(sourceMesh,currentSource);
  internal void Schedule(Hair hair){
   var address=Key;long gen=binding.Generation;
   IFitInstallData Read(CancellationToken token){
    var geometry=Load(address,hair,gen,token,out string route);
    return new ReadResult(geometry,route);
   }
   var state=ClothingWarmMenu59.EnqueueContact("shell-hair/"+gen+"/"+address,()=>Read,Finish,out Subscription);
   // EnqueueContact synchronizes the game and may start a new session.
   Session=ClothingWarmMenu59.ContactSession;
   WaitingForCapacity=state==WorkState.Queued?null:ClothingWarmMenu59.ContactAdmission;
  }
  void Finish(WorkResult result){
   Subscription=default;
   Result=result.Install as ReadResult??new ReadResult(null,"failed");
  }
 }
 static readonly ConditionalWeakTable<Verse.Pawn,Request> requests=new();
 static void Discard(Verse.Pawn pawn,Request request){
  if(request.Subscription!=default)ClothingWarmMenu59.CancelRuntime(request.Subscription);
  requests.Remove(pawn);
 }
 internal static void RetireDrawRead(Verse.Pawn pawn,Part keepShell=null){
  if(requests.TryGetValue(pawn,out var request)&&(keepShell==null||!request.UsesShell(keepShell,pawn.story?.hairDef)))
   Discard(pawn,request);
 }
 internal static DrawRead ReadForDraw(Verse.Pawn pawn,Part shell,ulong slots,Mesh mesh,Part head,Matrix4x4 ear,Matrix4x4 placement,
     out ShellHairGeometry59 hit,out Hair original,out string key,out string route){
  hit=null;original=null;key=null;route=null;
  if(!shellIds.TryGetValue(shell,out var data)||!data.TryGetValue(slots,out var digest)||
     !headIds.TryGetValue(head,out var neutral)||!FinalFitWire.Same(neutral.Center,head.mesh.bounds.center)||!TrySource(mesh,out original)){
   RetireDrawRead(pawn);
   return DrawRead.LiveFit;
  }
  long generation=ClothingFitCache59.Store.ContactGeneration;
  var binding=new Binding(slots,ear,placement,digest,neutral.Key,original.Digest,generation);
  var style=pawn.story?.hairDef;
  if(requests.TryGetValue(pawn,out var request)&&request.Session==ClothingWarmMenu59.ContactSession&&
     request.Matches(binding,shell,head,mesh,style)){
   key=request.Key;
   if(request.Result is {} result){
    if(result.Hit==null){requests.Remove(pawn);return DrawRead.LiveFit;}
    if(result.Hit.TryGetTarget(out hit)){requests.Remove(pawn);route=result.Route;return DrawRead.Ready;}
    request.Result=null; // Long offscreen: the bounded resident ring and then the GC released this hit.
   }else if(request.WaitingForCapacity is not {} previous||ClothingWarmMenu59.ContactAdmission==previous){
    return DrawRead.Pending;
   }
  }else{
   if(request!=null)Discard(pawn,request);
   request=null;
   key=Address(digest,slots,neutral.Key,original,ear,placement);
  }
  hit=FindResident(key,generation);
  if(hit!=null){
   if(request!=null)requests.Remove(pawn);
   route="resident";
   return DrawRead.Ready;
  }
  if(request==null){request=new Request(binding,shell,head,mesh,style,key);requests.Add(pawn,request);}
  request.Schedule(original);
  return DrawRead.Pending;
 }
}
