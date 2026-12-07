using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;

namespace RatkinFacePlaybackTest;

static partial class CapeCollarCoverage59 {
 // The two addresses distinguish the two possible mesh derivations on the same input.
 // Both use the existing checked record of positions+normals; zero bytes mean the source itself.
 static readonly byte[] bodyRevision=Encoding.UTF8.GetBytes("ratkin/fit-body-surface/1\n"+
    ClothingFitCache59.SolverRevision+"\n"+typeof(IsoRim.Api).Assembly.ManifestModule.ModuleVersionId+"\n"+
    typeof(Vector3).Assembly.ManifestModule.ModuleVersionId);
 internal readonly record struct BodyKeys(string Contact,string Lined);
 internal sealed record BodyRecordResult(bool Durable,bool DiskHit):IFitInstallData;
 internal sealed record BodyReadResult(BodyKeys Keys,long Generation,byte[] Bytes,bool Lined,
    bool Computed=false,Vector3[] Positions=null,Vector3[] Normals=null,bool NeedsSolve=false):IFitInstallData;
 internal static long BodyResidentInstalls,BodyDirectDiskInstalls,BodyWorkerInstalls,BodyWorkerEvaluations,BodyOwnerFallbacks;

 internal static bool BodySurfaceEligible(Part garment,Part skin,bool[] flexible)=>
  skin!=null&&garment.mesh.bounds.Intersects(skin.mesh.bounds)&&
  (flexible==null||flexible.Length==garment.Topology.Length);
 static string BodyMask(bool[] flexible)=>flexible==null?"cloth":string.Concat(flexible.Select(flag=>flag?'1':'0'));
 static BodyKeys BodyAddresses(Part garment,Part skin,bool[] flexible){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  Field(hash,bodyRevision);
  Field(hash,OwnerSurfaceDigest(garment,true));
  Field(hash,OwnerSurfaceDigest(skin,false));
  var clothBounds=garment.mesh.bounds;var skinBounds=skin.mesh.bounds;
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
  return bodySurfaceFits.TryGetValue(garment,out var skins)&&skins.TryGetValue(skin,out var fits)&&
   fits.TryGetValue(BodyMask(flexible),out placed);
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
  var result=positions==null?garment:new Part(garment,positions,normals,
   garment.mesh.name+(lined?"_Contact_LiningInside":"_Contact"));
  if(lined&&positions!=null)MarkBodyLining(result);
  bodySurfaceFits.GetOrCreateValue(garment).GetOrCreateValue(skin)[BodyMask(flexible)]=result;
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
