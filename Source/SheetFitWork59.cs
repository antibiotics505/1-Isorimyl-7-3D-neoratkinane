using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;

namespace RatkinFacePlaybackTest;

static partial class AutomaticClothingFit59 {
 // Part keeps rest geometry separate from the animation upload buffers. Capture only managed
 // rest data for workers. Mesh getters, mesh construction and invalidation belong to the owner.
 sealed class SheetSurface {
  internal readonly Vector3[] Points,Normals;
  internal readonly Lazy<int[]> Topology;
  internal readonly Lazy<GarmentEnvelope59> Surface;
  internal SheetSurface(Part part){
   Points=part.basis;Normals=part.normals;
   var topology=part.Topology;
   Topology=new(()=>topology.SelectMany(t=>t).ToArray());
   Surface=new(()=>new GarmentEnvelope59(Points,Topology.Value,false,false,true,default));
  }
 }
 sealed record SheetInput(string Key,SheetSurface Source,SheetSurface[] Supports,int[] SolverIndices,
  float FixedAbove,float Clearance,float Transport,float Move,float Stretch,bool Covered,bool HitCovered,FitReceipt Receipt);
 sealed record SheetData(Vector3[] Points,Vector3[] Normals,bool Pass,string Reason,float MaxMove,float MaxStretch,int Changed,object[] Poses);
 sealed record SheetAnswer(SheetData Data,GarmentEnvelope59 Envelope,bool Hit,long Epoch,double Milliseconds,long Allocated,SheetPublication Publication);
 sealed class SheetJob {
  internal SheetInput Input;
  internal Part Source;
  internal readonly List<Action> Listeners=new();
  internal readonly CancellationTokenSource Stop=new();
  internal Task<SheetAnswer> Running;
  internal long Reserved;
  internal bool CanPublish=true;
  internal string Address;
 }
 const int MaxSheetRequests=24;
 const long ReadyBytes=16L*1024*1024;
 static long reservedSheetBytes;
 // A cold solve can occupy a worker for a long time. Keep disk hits independently
 // schedulable even when both cold workers are busy.
 static readonly ConcurrentExclusiveSchedulerPair sheetReads=new(TaskScheduler.Default,2);
 static readonly ConcurrentExclusiveSchedulerPair sheetSolves=new(TaskScheduler.Default,2);
 static readonly ConditionalWeakTable<Part,SheetSurface> sheetSurfaces=new();
 static readonly ConditionalWeakTable<Part,int[]> sheetIndices=new();
 static readonly Dictionary<string,SheetJob> sheetJobs=new();
 static readonly List<SheetJob> sheetActive=new();
 sealed record SheetRetry(string Address, WeakReference<Result> Result, WeakReference<SheetSurface> Source,
     FitReceipt Receipt, OutfitKey[] History, long Bytes);
 static readonly LinkedList<SheetRetry> sheetReplay=new();
 static readonly Dictionary<string,LinkedListNode<SheetRetry>> replayByAddress=new();
 static long replayBytes;
 internal static long UntrackedSheetWrites {get;private set;}
 internal static int PendingSheetWrites=>sheetReplay.Count;
 internal static int PeakSheetReplay {get;private set;}

 static void MarkLatest(SheetJob latest){
  foreach(var prior in sheetActive)
   if(prior.Address==latest.Address)prior.CanPublish=ReferenceEquals(prior,latest);
  latest.CanPublish=true;
  if(replayByAddress.TryGetValue(latest.Address,out var replay))ForgetRetry(replay,true);
 }
 static void ForgetRetry(LinkedListNode<SheetRetry> node,bool cancelled){
  sheetReplay.Remove(node);replayByAddress.Remove(node.Value.Address);replayBytes-=node.Value.Bytes;
  if(cancelled&&node.Value.Result.TryGetTarget(out var fitted))
   fitted.WriteCompletion=Task.FromResult(FitWriteOutcome.Cancelled);
 }


 static Result FitSheet(string key,Part source,Part body,IReadOnlyList<Part> lower,bool hitCovered,bool covered,
   Profile profile,FitReceipt receipt,Action changed){
  if(changed!=null&&sheetJobs.TryGetValue(key,out var existing)){
   if(existing.Listeners.Count>=MaxSheetRequests)return new(){Pending=true,Retry=true};
   MarkLatest(existing);existing.Listeners.Add(changed);
   return new(){Pending=true};
  }
  long reserved=64L*1024+48L*source.basis.Length;
  if(changed!=null&&(sheetActive.Count>=MaxSheetRequests||
     sheetActive.Count!=0&&reserved>ReadyBytes-reservedSheetBytes))return new(){Pending=true,Retry=true};
  static SheetSurface Capture(Part p)=>sheetSurfaces.GetValue(p,static part=>new SheetSurface(part));
  var supports=new SheetSurface[lower.Count+1];
  supports[0]=Capture(body);
  for(int i=0;i<lower.Count;i++)supports[i+1]=Capture(lower[i]);
  var input=new SheetInput(key,Capture(source),supports,
    sheetIndices.GetValue(source,static part=>part.mesh.subMeshCount==1?part.mesh.GetIndices(0):
     Enumerable.Range(0,part.mesh.subMeshCount).SelectMany(part.mesh.GetIndices).ToArray()),
    profile.fixedAbove,profile.clearance,profile.transportRadius,profile.maxMove,profile.maxStretch,covered,hitCovered,receipt);
  var disk=ClothingFitCache59.Store;
  if(changed==null){
   // Keep the original synchronous contract for callers without a repaint hook.
   // The live outfit and headwear paths both supply that hook.
   var probe=TryReadSheet(input,disk,default);
   var answer=probe.Answer??ComputeSheet(input,disk,probe.Epoch,default);
   var fitted=cache[key]=InstallSheet(input,source,answer);
   if(answer.Publication!=null)
    fitted.WriteCompletion=answer.Publication.Submit(disk.ReceiptHistory(),deferred:false);
   else if(answer.Data.Pass&&answer.Epoch<0)fitted.WriteCompletion=disk.Writer.MissingEpoch();
   return fitted;
  }
  var job=new SheetJob{Input=input,Source=source,Reserved=reserved,Address=FitStore.WriteAddress(receipt?.Slot,key)};
  MarkLatest(job);
  var token=job.Stop.Token;
  job.Running=RunSheet(input,disk,token);
  job.Listeners.Add(changed);sheetJobs.Add(key,job);sheetActive.Add(job);reservedSheetBytes+=reserved;
  return new(){Pending=true};
 }

 internal static long PresentationEpoch {get;private set;}
 internal static void CancelSheets(){
  ++PresentationEpoch;
  sheetJobs.Clear();
  while(sheetReplay.First!=null)ForgetRetry(sheetReplay.First,true);
  foreach(var job in sheetActive){
   job.Stop.Cancel();job.Listeners.Clear();job.Source=null;
  }
 }

 internal static void PumpSheets(){
  // Drain already-ready work within a small owner-thread slice. Workers can start the
  // next read without waiting for a render tick. Each native mesh install is indivisible.
  long start=Stopwatch.GetTimestamp();
  while(true){
   int index=sheetActive.FindIndex(static j=>j.Running.IsCompleted);
   if(index<0){PumpSheetReplay();return;}
   FinishSheet(index);
   if((Stopwatch.GetTimestamp()-start)*1000.0>=Stopwatch.Frequency*.5)return;
  }
 }
 static void FinishSheet(int index){
  var job=sheetActive[index];
  sheetActive.RemoveAt(index);reservedSheetBytes-=job.Reserved;
  try{
   if(job.Stop.IsCancellationRequested){_ = job.Running.Exception;return;}
   sheetJobs.Remove(job.Input.Key);
   if(job.Running.IsFaulted){
    Verse.Log.Warning("[Clothing59] Sheet worker failed: "+job.Running.Exception.GetBaseException().Message);
   }else if(job.Running.IsCompletedSuccessfully){
    var answer=job.Running.Result;
    var fitted=cache[job.Input.Key]=InstallSheet(job.Input,job.Source,answer);
    if(job.CanPublish&&answer.Publication!=null){
     fitted.WriteEpoch=answer.Epoch;
     OfferSheet(fitted,job.Input.Source,job.Input.Receipt,answer.Publication);
    }else if(job.CanPublish&&answer.Data.Pass&&answer.Epoch<0)
     fitted.WriteCompletion=ClothingFitCache59.Store.Writer.MissingEpoch();
   }
   foreach(var notify in job.Listeners)notify();
  }finally{job.Stop.Dispose();}
 }

 static async Task<SheetAnswer> RunSheet(SheetInput input,FitStore disk,CancellationToken token){
  var probe=await Task.Factory.StartNew(()=>TryReadSheet(input,disk,token,true),token,
    TaskCreationOptions.DenyChildAttach,sheetReads.ConcurrentScheduler).ConfigureAwait(false);
  if(probe.Answer!=null)return probe.Answer;
  return await Task.Factory.StartNew(()=>ComputeSheet(input,disk,probe.Epoch,token),token,
    TaskCreationOptions.DenyChildAttach,sheetSolves.ConcurrentScheduler).ConfigureAwait(false);
 }

 static (SheetAnswer Answer,long Epoch) TryReadSheet(SheetInput input,FitStore disk,CancellationToken token,bool worker=false){
  token.ThrowIfCancellationRequested();
  long started=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
  long epoch=-1;
  try{
   var file=disk.ReadSheet(input.Key,input.Receipt?.Slot,null,out epoch,worker?token:null);
   var saved=file==null?null:DecodeSheet(file,input.Key,input.Source.Points.Length);
   if(saved!=null){
    disk.Writer.TryPendingPanel(FitStore.WriteAddress(input.Receipt?.Slot,input.Key),input.Key,epoch,out _,out _,out bool repairOrder,format:15);
    return (WithEnvelope(input,disk,saved,true,epoch,repairOrder,started,allocated,token),epoch);
   }
  }catch(SharedFigureRuntime.Contracts.FitCacheBusyException e){
   // The current lookup missed. A last-seen epoch can only authorize a subsequent
   // guarded write, once SQLite rechecks that generation in its transaction.
   epoch=e.ObservedEpoch??-1;
  }catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException){epoch=-1;}
  return (null,epoch);
 }

 static SheetAnswer ComputeSheet(SheetInput input,FitStore disk,long epoch,CancellationToken token){
  token.ThrowIfCancellationRequested();
  long started=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
  var src=input.Source;
  var supports=input.Supports.Select(surface=>surface.Surface.Value).ToArray();
  var self=src.Surface.Value;
  float Radius(Vector3 p){float r=0;foreach(var env in supports)r=Math.Max(r,env.Radius(p));return r;}
  var (points,normals,pass,reason,move,stretch,changed)=SharedFigureRuntime.Contracts.ApparelContactV1.FitSoft(
   src.Points,src.Normals,input.SolverIndices,self.SurfaceRadius,self.Radius,Radius,
   input.FixedAbove,input.Clearance,input.Transport,input.Move,input.Stretch);
  return WithEnvelope(input,disk,new(points,normals,pass,reason,move,stretch,changed,null),false,epoch,false,started,allocated,token);
 }

 static SheetAnswer WithEnvelope(SheetInput input,FitStore disk,SheetData data,bool hit,long epoch,bool repairOrder,long started,long allocated,CancellationToken token){
  token.ThrowIfCancellationRequested();
  var envelope=data.Pass?new GarmentEnvelope59(data.Points,input.Source.Topology.Value,
   hit?input.HitCovered:input.Covered,false,false,token):null;
  // Prepare persistence on the existing read/solve worker. The owner alone admits it
  // after installation, when it knows this slot still belongs to the completed job.
  var publication=epoch>=0&&data.Pass&&(!hit||repairOrder)
   ?new SheetPublication(disk,input.Key,input.Receipt,input.Source.Points,input.Source.Normals,data,epoch):null;
  return new(data,envelope,hit,epoch,Stopwatch.GetElapsedTime(started).TotalMilliseconds,
   GC.GetAllocatedBytesForCurrentThread()-allocated,publication);
 }

 static Result InstallSheet(SheetInput input,Part source,SheetAnswer answer){
  long started=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
  var d=answer.Data;
  var result=new Result{Pass=d.Pass,Reason=d.Reason,CacheKey=input.Key,Origin=answer.Hit?"disk":"solve",
   MaxMove=d.MaxMove,MaxStretch=d.MaxStretch,Changed=d.Changed,Poses=d.Poses,SourceSize=source.mesh.bounds.size};
  if(d.Pass){
   result.Part=new Part(source,d.Points,d.Normals,"Clothing59_Cached_"+input.Key);
   result.FittedSize=result.Part.mesh.bounds.size;result.Envelope=answer.Envelope;
  }else Failures++;
  if(!answer.Hit){
   Builds++;result.Milliseconds=answer.Milliseconds+Stopwatch.GetElapsedTime(started).TotalMilliseconds;
   result.Allocated=answer.Allocated+GC.GetAllocatedBytesForCurrentThread()-allocated;
   Milliseconds+=result.Milliseconds;Allocated+=result.Allocated;
  }
  return result;
 }

 static SheetData DecodeSheet(byte[] file,string key,int count){
  if(file.Length<32||!SHA256.HashData(file.AsSpan(32)).AsSpan().SequenceEqual(file.AsSpan(0,32)))return null;
  try{
   using var r=new BinaryReader(new MemoryStream(file,32,file.Length-32,false));
   if(r.ReadInt32()!=1||r.ReadString()!=key||r.ReadInt32()!=count||r.ReadBoolean())return null;
   float move=r.ReadSingle(),stretch=r.ReadSingle();int changed=r.ReadInt32();
   var poseJson=r.ReadString();
   var poses=poseJson=="null"?null:JsonSerializer.Deserialize<object[]>(poseJson);
   if(!float.IsFinite(move)||!float.IsFinite(stretch)||24L*count!=r.BaseStream.Length-r.BaseStream.Position)return null;
   Vector3[] Read(){
    var vectors=new Vector3[count];
    for(int i=0;i<count;i++){
     var v=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
     if(!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z))throw new InvalidDataException();
     vectors[i]=v;
    }
    return vectors;
   }
   return new(Read(),Read(),true,null,move,stretch,changed,poses);
  }catch(Exception e) when(e is InvalidDataException or IOException or JsonException or FormatException){return null;}
 }

 // The retry list owns metadata and weak references, not meshes. When persistence is
 // backpressured a later update retries resident results even if the pawn never redraws.
 static void OfferSheet(Result fitted,SheetSurface source,FitReceipt receipt,SheetPublication publication){
  var disk=ClothingFitCache59.Store;
  var history=receipt==null?Array.Empty<OutfitKey>():disk.ReceiptHistory();
  fitted.WriteCompletion=publication.Submit(history,deferred:true);
  if(!fitted.WriteCompletion.IsCompletedSuccessfully||fitted.WriteCompletion.Result!=FitWriteOutcome.Busy)return;
  long bytes=publication.MetadataBytes(history);
  if(sheetReplay.Count>=128||bytes>512L*1024-replayBytes){UntrackedSheetWrites++;return;}
  string address=publication.Address;
  var retry=new SheetRetry(address,new(fitted),new(source),receipt,history,bytes);
  replayByAddress.Add(address,sheetReplay.AddLast(retry));replayBytes+=bytes;
  PeakSheetReplay=Math.Max(PeakSheetReplay,sheetReplay.Count);
 }
 static void PumpSheetReplay(){
  if(sheetReplay.First is not {} node)return;
  var retry=node.Value;
  if(!retry.Result.TryGetTarget(out var fitted)){ForgetRetry(node,false);return;}
  var disk=ClothingFitCache59.Store;
  retry.Source.TryGetTarget(out var source); // Absolute encoding also preserves every bit.
  if(!disk.Writer.CanAdmit((source==null?24L:48L)*fitted.Part.basis.Length+retry.Bytes))return;
  var part=fitted.Part;
  var data=new SheetData(part.basis,part.normals,true,null,fitted.MaxMove,fitted.MaxStretch,fitted.Changed,fitted.Poses);
  var publication=new SheetPublication(disk,fitted.CacheKey,retry.Receipt,source?.Points,source?.Normals,data,fitted.WriteEpoch);
  fitted.WriteCompletion=publication.Submit(retry.History,deferred:true);
  if(!fitted.WriteCompletion.IsCompletedSuccessfully||fitted.WriteCompletion.Result!=FitWriteOutcome.Busy)
   ForgetRetry(node,false);
 }
 // Holds only managed, immutable rest arrays and scalar fit data. Submission binds the
 // write-time receipt history once, before the bounded writer publishes the delegate.
 sealed class SheetPublication {
  readonly FitStore disk;
  readonly string key;
  readonly FitReceipt receipt;
  readonly Vector3[] points,normals;
  readonly SheetData data;
  readonly long epoch,metadataBytes;
  readonly Func<CancellationToken,bool> persist;
  internal readonly string Address;
  OutfitKey[] history;
  bool deferred;

  internal SheetPublication(FitStore disk,string key,FitReceipt receipt,Vector3[] points,
      Vector3[] normals,SheetData data,long epoch){
   this.disk=disk;this.key=key;this.receipt=receipt;this.points=points;this.normals=normals;
   this.data=data;this.epoch=epoch;persist=Persist;Address=FitStore.WriteAddress(receipt?.Slot,key);
   metadataBytes=768;
   if(receipt!=null){
    var slot=receipt.Slot;
    metadataBytes+=2L*(receipt.Signature.Length+slot.Target.Length+slot.Context.Length+slot.Outfit.Shape.Length+slot.Outfit.OrderedDefs.Length);
   }
  }
  internal long MetadataBytes(OutfitKey[] recent){
   long bytes=metadataBytes;
   foreach(var item in recent)bytes+=32L+2L*(item.Shape.Length+item.OrderedDefs.Length);
   return bytes;
  }
  internal Task<FitWriteOutcome> Submit(OutfitKey[] history,bool deferred){
   this.history=history;this.deferred=deferred;
   if(!deferred)return Task.FromResult(Persist(default)?FitWriteOutcome.Saved:FitWriteOutcome.Unavailable);
   long retained=(points==null?24L:48L)*data.Points.Length+MetadataBytes(history);
   disk.Writer.TryEnqueue(Address,key,epoch,retained,persist,out var completion,format:15);
   return completion;
  }
  bool Persist(CancellationToken cancel)=>disk.WriteSheet(key,epoch,file=>DecodeSheet(file,key,data.Points.Length)!=null,
   Encode,receipt,Source,cancel,history,deferred);
  byte[] Source(){
   if(points==null)return null;
   using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
   ClothingFitCache59.Vectors(w,points);ClothingFitCache59.Vectors(w,normals);return stream.ToArray();
  }
  byte[] Encode(){
   using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
   w.Write(1);w.Write(key);w.Write(data.Points.Length);w.Write(false);w.Write(data.MaxMove);w.Write(data.MaxStretch);w.Write(data.Changed);
   w.Write(JsonSerializer.Serialize(data.Poses));
   ClothingFitCache59.Vectors(w,data.Points);ClothingFitCache59.Vectors(w,data.Normals);
   return stream.ToArray();
  }
 }
}
