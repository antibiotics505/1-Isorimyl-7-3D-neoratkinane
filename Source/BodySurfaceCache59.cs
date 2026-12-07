using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;

namespace RatkinFacePlaybackTest;

static partial class CapeCollarCoverage59 {
 // The two addresses distinguish the two possible mesh derivations on the same input.
 // Both use the existing checked record of positions+normals; zero bytes mean the source itself.
 static byte[] BodyRevisionBytes()=>Encoding.UTF8.GetBytes("ratkin/fit-body-surface/1\n"+
    ClothingFitCache59.SolverRevision+"\n"+CacheCompatibility59.BodySurfaceVersion+"\n"+
    CacheCompatibility59.SharedSolverVersion);
 internal readonly record struct BodyKeys(string Contact,string Lined);
 internal sealed record BodyRecordResult(bool Durable,bool DiskHit):IFitInstallData;
 internal sealed record BodyReadResult(BodyKeys Keys,long Generation,byte[] Bytes,bool Lined,
    bool Computed=false,Vector3[] Positions=null,Vector3[] Normals=null,bool NeedsSolve=false):IFitInstallData;
 internal static long BodyResidentInstalls,BodyDirectDiskInstalls,BodyWorkerInstalls,BodyWorkerEvaluations,BodyOwnerFallbacks;
 static readonly object bodySurfaceSync=new();

 internal static bool BodySurfaceEligible(Part garment,Part skin,bool[] flexible)=>
  skin!=null&&garment.CachedBounds.Intersects(skin.CachedBounds)&&
  (flexible==null||flexible.Length==garment.Topology.Length);
 static string BodyMask(bool[] flexible)=>flexible==null?"cloth":string.Concat(flexible.Select(flag=>flag?'1':'0'));
 internal static BodyKeys BodyAddresses(Part garment,Part skin,bool[] flexible){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  Field(hash,BodyRevisionBytes());
  Field(hash,OwnerSurfaceDigest(garment,true));
  Field(hash,OwnerSurfaceDigest(skin,false));
  var clothBounds=garment.CachedBounds;var skinBounds=skin.CachedBounds;
  Span<Vector3> limits=stackalloc Vector3[]{clothBounds.min,clothBounds.max,skinBounds.min,skinBounds.max};
  Field(hash,MemoryMarshal.AsBytes(limits));
  hash.AppendData(flexible==null?new byte[]{0}:new byte[]{1});
  if(flexible!=null)Field(hash,MemoryMarshal.AsBytes(flexible.AsSpan()));
  byte[] contact=hash.GetHashAndReset();
  Field(hash,"lining"u8);Field(hash,contact);
  return new(Convert.ToHexString(contact),Convert.ToHexString(hash.GetHashAndReset()));
 }
 internal static string BodyWorkKey(Part garment,Part skin,bool[] flexible)=>
  StrapDiskLayout?BodyAddresses(garment,skin,flexible).Contact:null;
 static bool InstalledBody(Part garment,Part skin,bool[] flexible,out Part placed){
  placed=garment;
  if(!BodySurfaceEligible(garment,skin,flexible))return true;
  bool found;
  lock(bodySurfaceSync){
   found=bodySurfaceFits.TryGetValue(garment,out var skins)&&skins.TryGetValue(skin,out var fits)&&
    fits.TryGetValue(BodyMask(flexible),out placed);
  }
  if(found&&placed!=null&&!placed.HasMesh&&Verse.UnityData.IsInMainThread)placed.EnsureMesh();
  return found;
 }
 static Part InstallBodyBytes(Part garment,Part skin,bool[] flexible,byte[] packed,bool lined){
  if(packed.Length>0){
   int count=garment.basis.Length;
   var values=MemoryMarshal.Cast<byte,Vector3>(packed.AsSpan());
   return InstallBodyGeometry(garment,skin,flexible,values[..count].ToArray(),values[count..].ToArray(),lined);
  }
  return InstallBodyGeometry(garment,skin,flexible,null,null,false);
 }
 static Part InstallBodyGeometry(Part garment,Part skin,bool[] flexible,Vector3[] positions,Vector3[] normals,bool lined){
  var result=positions==null?garment:Part.CreateResult(garment,positions,normals,
   garment.Name+(lined?"_Contact_LiningInside":"_Contact"));
  if(lined&&positions!=null)MarkBodyLining(result);
  lock(bodySurfaceSync){
   bodySurfaceFits.GetOrCreateValue(garment).GetOrCreateValue(skin)[BodyMask(flexible)]=result;
  }
  return result;
 }
 internal static bool TryReadyBodySurface(Part garment,Part skin,bool[] flexible,out Part placed)=>
  TryReadyBodySurface(garment,skin,flexible,out placed,out _);
 static bool TryReadyBodySurface(Part garment,Part skin,bool[] flexible,out Part placed,out BodyKeys keys){
  keys=default;
  if(InstalledBody(garment,skin,flexible,out placed))return true;
  if(!StrapDiskLayout)return false;
  keys=BodyAddresses(garment,skin,flexible);
  int count=garment.basis.Length;
  var store=ClothingFitCache59.Store;
  byte[] bytes=store.ReadResidentContact(keys.Contact,count,out _);
  bool lined=bytes==null;
  if(lined)bytes=store.ReadResidentContact(keys.Lined,count,out _);
  if(bytes==null)bytes=store.RecentBodyAtDraw(keys.Contact,keys.Lined,count,out lined);
  if(bytes==null)return false;
  placed=InstallBodyBytes(garment,skin,flexible,bytes,lined);
  BodyResidentInstalls++;
  return true;
 }
 internal static Part ResolveBodyForWorker(Part garment,Part skin,bool[] flexible,CancellationToken token){
  if(InstalledBody(garment,skin,flexible,out var existing))return existing;
  token.ThrowIfCancellationRequested();
  SolvePacer59.PaceWorker(token);
  var store=ClothingFitCache59.Store;
  long gen=store.ContactGeneration;
  var work=CaptureBodyWork(garment,skin,flexible,null);
  var outcome=ResolveBodyWork(work,store,gen,token);
  token.ThrowIfCancellationRequested();
  return PublishBodyWork(garment,skin,flexible,outcome);
 }
 internal static Part FitWornBodySurface(Part garment,Part skin,bool[] flexible,bool lastChance=true){
  if(TryReadyBodySurface(garment,skin,flexible,out var placed,out var keys))return placed;
  if(lastChance&&keys.Contact!=null){
   var bytes=ClothingFitCache59.Store.ReadBodyAtDraw(keys.Contact,keys.Lined,garment.basis.Length,out bool lined);
   if(bytes!=null){
    BodyDirectDiskInstalls++;
    return InstallBodyBytes(garment,skin,flexible,bytes,lined);
   }
  }
  BodyOwnerFallbacks++;
  return FitBodySurface(garment,skin,flexible);
 }
 internal static Func<CancellationToken,IFitInstallData> PrepareBodyRead(Part garment,Part skin,bool[] flexible,FitStore store){
  if(!StrapDiskLayout)return _=>new BodyReadResult(default,-1,null,false);
  var keys=BodyAddresses(garment,skin,flexible);int count=garment.basis.Length;
  long generation=store.ContactGeneration;
  return token=>{
   token.ThrowIfCancellationRequested();
   byte[] bytes=store.ReadRuntimeContact(keys.Contact,count,out long firstEpoch);
   bool lined=bytes==null;
   long lastEpoch=firstEpoch;
   if(lined)bytes=store.ReadRuntimeContact(keys.Lined,count,out lastEpoch);
   token.ThrowIfCancellationRequested();
   bool missing=bytes==null&&firstEpoch>=0&&firstEpoch==lastEpoch&&generation==store.ContactGeneration;
   return new BodyReadResult(keys,generation,bytes,lined,NeedsSolve:missing);
  };
 }
 // Only a confirmed body-record miss may capture a detached solver snapshot.
 internal static Func<CancellationToken,IFitInstallData> PrepareBodySolve(Part garment,Part skin,bool[] flexible,FitStore store){
  var keys=BodyAddresses(garment,skin,flexible);
  var snapshot=CaptureStrapInput(garment,skin,flexible);
  long generation=store.ContactGeneration;
  return token=>{
   token.ThrowIfCancellationRequested();
   var result=SolveBodySurface(snapshot,token);
   token.ThrowIfCancellationRequested();
   Interlocked.Increment(ref BodyWorkerEvaluations);
   return new BodyReadResult(keys,generation,null,result.Lined,true,result.Positions,result.Normals);
  };
 }
 internal static Part InstallBodyRead(Part garment,Part skin,bool[] flexible,BodyReadResult read){
  if(InstalledBody(garment,skin,flexible,out var placed))return placed;
  if((read.Bytes!=null||read.Computed)&&ClothingFitCache59.Store.ContactGeneration==read.Generation&&
     BodyAddresses(garment,skin,flexible)==read.Keys){
   if(read.Computed)return InstallBodyGeometry(garment,skin,flexible,read.Positions,read.Normals,read.Lined);
   placed=InstallBodyBytes(garment,skin,flexible,read.Bytes,read.Lined);
   BodyWorkerInstalls++;
   return placed;
  }
  return FitWornBodySurface(garment,skin,flexible,lastChance:false);
 }
 internal sealed record DetachedBodyWork(BodyKeys Keys,StrapInput Snapshot,int VertexCount,OutfitKey? HintOutfit);
 internal sealed record DetachedBodyOutcome(Vector3[] Positions,Vector3[] Normals,bool Lined,bool DiskHit,bool Durable);
 internal static bool TryInstalledBody(Part garment,Part skin,bool[] flexible,out Part placed)=>
  InstalledBody(garment,skin,flexible,out placed);
 internal static DetachedBodyWork CaptureBodyWork(Part garment,Part skin,bool[] flexible,OutfitKey? hintOutfit){
  var keys=StrapDiskLayout?BodyAddresses(garment,skin,flexible):default;
  var snapshot=CaptureStrapInput(garment,skin,flexible);
  return new(keys,snapshot,garment.basis.Length,hintOutfit);
 }
 internal static DetachedBodyOutcome ResolveBodyWork(DetachedBodyWork work,FitStore store,long generation,CancellationToken token){
  token.ThrowIfCancellationRequested();
  long epoch=-1;
  if(StrapDiskLayout&&work.Keys.Contact!=null){
   byte[] bytes=store.ReadRuntimeContact(work.Keys.Contact,work.VertexCount,out long firstEpoch);
   bool lined=bytes==null;
   long lastEpoch=firstEpoch;
   if(lined)bytes=store.ReadRuntimeContact(work.Keys.Lined,work.VertexCount,out lastEpoch);
   token.ThrowIfCancellationRequested();
   if(bytes!=null&&store.ContactGeneration==generation){
    if(bytes.Length==0)return new(null,null,false,true,true);
    var values=MemoryMarshal.Cast<byte,Vector3>(bytes.AsSpan());
    return new(values[..work.VertexCount].ToArray(),values[work.VertexCount..].ToArray(),lined,true,true);
   }
   epoch=firstEpoch==lastEpoch?firstEpoch:-1;
  }
  var solved=SolveBodySurface(work.Snapshot,token);
  token.ThrowIfCancellationRequested();
  Interlocked.Increment(ref BodyWorkerEvaluations);
  bool durable=false;
  if(StrapDiskLayout&&work.Keys.Contact!=null&&epoch>=0&&store.ContactGeneration==generation){
   string key=solved.Positions!=null&&solved.Lined?work.Keys.Lined:work.Keys.Contact;
   byte[] packed=Array.Empty<byte>();
   if(solved.Positions!=null){
    packed=new byte[checked(work.VertexCount*24)];
    var vectors=MemoryMarshal.Cast<byte,Vector3>(packed.AsSpan());
    solved.Positions.AsSpan().CopyTo(vectors[..work.VertexCount]);
    solved.Normals.AsSpan().CopyTo(vectors[work.VertexCount..]);
   }
   durable=store.WriteContact(key,epoch,work.VertexCount,packed,token);
   if(durable&&work.HintOutfit is {} outfit)store.RememberContactHint(outfit,key,work.VertexCount,false,epoch,token);
  }
  return new(solved.Positions,solved.Normals,solved.Lined,false,durable);
 }
 internal static Part PublishBodyWork(Part garment,Part skin,bool[] flexible,DetachedBodyOutcome outcome){
  if(InstalledBody(garment,skin,flexible,out var existing))return existing;
  if(outcome.DiskHit)BodyWorkerInstalls++;
  return InstallBodyGeometry(garment,skin,flexible,outcome.Positions,outcome.Normals,outcome.Lined);
 }
 // Called at the exact completed menu row. The closure contains immutable derived arrays
 // and scalar identities; no game object, native mesh, pawn, or live draw buffer.
 internal static Func<CancellationToken,IFitInstallData> PrepareBodyRecord(Part garment,Part skin,bool[] flexible,
   Part placed,FitStore store,OutfitKey outfit){
  if(!StrapDiskLayout)return _=>new BodyRecordResult(false,false);
  var keys=BodyAddresses(garment,skin,flexible);
  bool identity=ReferenceEquals(placed,garment);
  bool lined=!identity&&linedBodySurfaces.TryGetValue(placed,out _);
  string key=lined?keys.Lined:keys.Contact;
  int count=garment.basis.Length;
  var points=identity?null:placed.basis;var normals=identity?null:placed.normals;
  long generation=store.ContactGeneration;
  return token=>{
   token.ThrowIfCancellationRequested();
   if(store.ContactGeneration!=generation)return new BodyRecordResult(false,false);
   bool hit=store.ReadContact(key,count,out long epoch)!=null;
   bool durable=hit;
   if(!hit&&epoch>=0&&store.ContactGeneration==generation){
    byte[] packed=Array.Empty<byte>();
    if(points!=null){
     packed=new byte[checked(count*24)];
     var vectors=MemoryMarshal.Cast<byte,Vector3>(packed.AsSpan());
     points.AsSpan().CopyTo(vectors[..count]);normals.AsSpan().CopyTo(vectors[count..]);
    }
    durable=store.WriteContact(key,epoch,count,packed,token);
   }
   if(durable)store.RememberContactHint(outfit,key,count,false,epoch,token);
   token.ThrowIfCancellationRequested();
   return new BodyRecordResult(durable&&store.ContactGeneration==generation,hit);
  };
 }
}
