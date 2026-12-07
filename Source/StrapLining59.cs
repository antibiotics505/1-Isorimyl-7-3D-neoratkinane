using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;

namespace RatkinFacePlaybackTest;

static partial class CapeCollarCoverage59 {
 // The lining consumes the original cloth and the placed strap. Neither change of
 // support identity nor a coincident outfit name is a substitute for those numbers.
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,LiningInput>> liningInputs=new();
 static byte[] LiningRevisionBytes()=>Encoding.UTF8.GetBytes("ratkin/strap-lining/1\n"+
    ClothingFitCache59.SolverRevision+"\n"+CacheCompatibility59.StrapLiningVersion+"\n"+
    CacheCompatibility59.SharedSolverVersion);

 sealed class LiningInput {
  internal readonly CapturedStrap Source;
  internal readonly Vector3[] Fitted;
  internal readonly GarmentTopology59.Geometry Known;
  internal readonly Lazy<string> Key;
  public LiningInput(CapturedStrap source,Vector3[] fitted,GarmentTopology59.Geometry known){
   Known=known;Source=source;Fitted=fitted;
   Key=new(()=>LiningKey(Source.Digest.Value,Fitted));
  }
 }
 static string LiningKey(byte[] outerDigest,Vector3[] fitted){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  Field(hash,LiningRevisionBytes());Field(hash,outerDigest);
  Field(hash,MemoryMarshal.AsBytes(fitted.AsSpan()));
  return Convert.ToHexString(hash.GetHashAndReset());
 }
 static LiningInput CaptureLining(Part source,Part fitted)=>
  liningInputs.GetOrCreateValue(source).GetValue(fitted,part=>{
   GarmentTopology59.TryGetGeometry(source,out var known);
   var values=capturedStraps.GetValue(source,p=>new CapturedStrap(p,known));
   return new LiningInput(values,(Vector3[])part.basis.Clone(),known);
  });

 internal sealed partial class StrapSolution {
  LiningResult preparedLining;
  internal void PrepareLining(StrapInput input,FitStore store,CancellationToken token){
   if(positions!=null)preparedLining=ResolveLining(new LiningInput(input.Outer,positions,input.KnownStrap),store,token,useResident:true);
  }
  internal void InstallPreparedLining(Part source,Part raw){
   if(!ReferenceEquals(source,raw))preparedLining?.Install(source,raw);
  }
 }
 internal static StrapSolution ResolveWearStrap(StrapInput input,FitStore store,CancellationToken token){
  var raw=ResolveStrap(input,store,token,useResident:true);
  raw.PrepareLining(input,store,token);
  token.ThrowIfCancellationRequested();
  return raw;
 }

 internal sealed class LiningResult(Vector3[] points,bool hit,bool durable):IFitInstallData {
  internal bool DiskHit=>hit;
  internal bool Durable=>durable;
  internal Part Install(Part source,Part fitted)=>fittedLinings.GetOrCreateValue(source).GetValue(fitted,
   part=>points==null?part:Part.CreateResult(part,points,part.normals,part.Name+"_LiningInside"));
 }
 static LiningResult LoadLining(LiningInput input,FitStore store,out long epoch,bool useResident=false){
  epoch=-1;
  if(!StrapDiskLayout)return null;
  return ReadLiningRecord(input.Key.Value,input.Fitted.Length,store,out epoch,useResident);
 }
 static LiningResult ReadLiningRecord(string key,int count,FitStore store,out long epoch,bool useResident){
  var packed=useResident?store.ReadRuntimeContact(key,count,out epoch,positionsOnly:true):
   store.ReadContact(key,count,out epoch,positionsOnly:true);
  return packed==null?null:new LiningResult(packed.Length==0?null:MemoryMarshal.Cast<byte,Vector3>(packed.AsSpan()).ToArray(),true,true);
 }
 internal static Func<CancellationToken,IFitInstallData> PrepareStrapLining(Part source,Part fitted,FitStore store,OutfitKey? menuOutfit=null,bool useResident=false){
  var input=CaptureLining(source,fitted);
  return token=>ResolveLining(input,store,token,menuOutfit,useResident);
 }
 static LiningResult ResolveLining(LiningInput input,FitStore store,CancellationToken token,OutfitKey? menuOutfit=null,bool useResident=false){
  token.ThrowIfCancellationRequested();
  var hit=LoadLining(input,store,out long epoch,useResident);
  token.ThrowIfCancellationRequested();
  if(hit!=null){
   if(menuOutfit is {} warm)store.RememberContactHint(warm,input.Key.Value,input.Fitted.Length,true,epoch,token);
   return hit;
  }
  var geometry=input.Known??new GarmentTopology59.Geometry(input.Source.Basis,input.Source.Triangles);
  var points=LiningPositions(input.Source.Basis,input.Source.Normals,input.Fitted,geometry,new Recess(geometry,token),token);
  token.ThrowIfCancellationRequested();
  bool durable=epoch>=0&&store.WriteContact(input.Key.Value,epoch,input.Fitted.Length,
    points==null?Array.Empty<byte>():MemoryMarshal.AsBytes(points.AsSpan()).ToArray(),token,positionsOnly:true);
  if(durable&&menuOutfit is {} outfit)store.RememberContactHint(outfit,input.Key.Value,input.Fitted.Length,true,epoch,token);
  return new LiningResult(points,false,durable);
 }
 internal static bool TryGetLining(Part source,Part fitted,out Part lining){
  lining=fitted;
  if(ReferenceEquals(source,fitted)||source.basis.Length!=fitted.basis.Length)return true;
  return fittedLinings.TryGetValue(source,out var results)&&results.TryGetValue(fitted,out lining);
 }
 internal static Part ReadStrapLining(Part source,Part fitted){
  if(TryGetLining(source,fitted,out var known))return known;
  if(!StrapDiskLayout)return KeepLiningInside(source,fitted);
  string key=LiningKey(OwnerSurfaceDigest(source,true),fitted.basis);
  var hit=ReadLiningRecord(key,fitted.basis.Length,ClothingFitCache59.Store,out _,useResident:true);
  return hit?.Install(source,fitted)??KeepLiningInside(source,fitted);
 }
}
