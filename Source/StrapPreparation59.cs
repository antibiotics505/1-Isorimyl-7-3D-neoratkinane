using System.Runtime.CompilerServices;
using RatkinFacePlaybackTest.ClothingCache;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
 // This continuation owns the predicted native inventory, its current input
 // and just one listener. It never owns the displayed Outfit or the worker.
 internal sealed class StrapPreparation(JobDriver driver,Apparel target) {
  sealed class PartIdentity {
   static long next;
   internal readonly long Value=Interlocked.Increment(ref next);
  }
  static readonly ConditionalWeakTable<Part,PartIdentity> identities=new();
  static readonly Queue<StrapPreparation> pending=new();
  static int lastFrame=int.MinValue;
  readonly Game game=Current.Game;
  readonly Map map=driver.pawn.Map;
  IEnumerator<FitInput> assembly;
  FitInput panel;
  string finalKey,hairKey;
  Func<CancellationToken,IFitInstallData> hairRead;
  Part outer,inner;
  bool[] mask;
  bool lining,body,stopped;
  int eligibleFrame;
  FitSubscription subscription;
  WorkResult missingBody;
  internal WorkResult Previous {get;private set;}
  internal Pawn OwnerPawn=>driver.pawn;
  bool CurrentWear=>!stopped&&NativeCurrent;
  internal bool NativeCurrent=>!driver.ended&&ReferenceEquals(Current.Game,game)&&
   ReferenceEquals(driver.pawn.Map,map)&&ReferenceEquals(driver.pawn.jobs?.curDriver,driver)&&
   ReferenceEquals(driver.job.GetTarget(TargetIndex.A).Thing,target);

  internal void Start(IEnumerator<FitInput> plan){
   assembly=plan;
   eligibleFrame=Time.frameCount+1;
   pending.Enqueue(this);
  }
  internal void EndDelay(){
   EndFinalPreparation(driver.pawn,this,driver.ticksLeftThisToil<=0||ReferenceEquals(target.Wearer,driver.pawn));
   StopProducer();
  }
  internal void Stop(){
   EndFinalPreparation(driver.pawn,this,false);
   StopProducer();
  }
  void StopProducer(){
   if(stopped)return;
   stopped=true;
   if(subscription!=default)ClothingWarmMenu59.CancelRuntime(subscription);
   subscription=default;
   assembly?.Dispose();assembly=null;
   panel=null;outer=inner=null;mask=null;finalKey=hairKey=null;hairRead=null;missingBody=Previous=default;
  }

  // All Wear jobs share a round-robin allowance. A single native capture or
  // owner installation is indivisible; do not multiply it by the pawn count.
  internal static void PumpFrame(){
   if(lastFrame==Time.frameCount)return;
   lastFrame=Time.frameCount;
   SweepFinalPreparations();
   if(pending.Count==0)return;
   // Prune ended wear jobs cheaply first and determine whether any eligible preparation is ready before consuming a frame slice.
   int scanCount=pending.Count;
   bool anyEligible=false;
   bool anyVisibleEligible=false;
   for(int i=0;i<scanCount;i++){
    var item=pending.Dequeue();
    if(!item.CurrentWear){item.Stop();continue;}
    if(item.subscription==default&&Time.frameCount>=item.eligibleFrame){
     anyEligible=true;
     if(IsPawnVisible(item.OwnerPawn))anyVisibleEligible=true;
    }
    pending.Enqueue(item);
   }
   if(!anyEligible)return;
   if(!SolvePacer59.TryReserveMainThreadSlice(visiblePriority:anyVisibleEligible))return;
   long start=System.Diagnostics.Stopwatch.GetTimestamp();
   int idle=0;
   while(pending.Count>0&&idle<pending.Count){
    var current=pending.Dequeue();
    if(!current.CurrentWear){current.Stop();idle=0;}
    else if(current.subscription==default&&Time.frameCount>=current.eligibleFrame){
     try{current.Advance();}
     catch(Exception error) when(error is not OutOfMemoryException){
      current.Stop();
      Log.Warning("[Clothing59] Wear preparation stopped: "+error.Message);
     }
     idle=0;
    }else idle++;
    if(!current.stopped)pending.Enqueue(current);
    if(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds>=1)return;
   }
  }

  void Advance(){
   if(panel==null&&(outer==null&&finalKey==null&&hairRead==null||Previous.Install!=null)){
    if(!assembly.MoveNext()){StopProducer();return;}
    panel=assembly.Current;
    Previous=default;
   }
   if(panel==null&&outer==null&&finalKey==null&&hairRead==null){eligibleFrame=Time.frameCount+1;return;}
   var placed=outer;var support=inner;var flexible=mask;bool settle=lining;bool readBody=body;
   var store=ClothingFitCache59.Store;
   bool solveBody=readBody&&missingBody.Install is CapeCollarCoverage59.BodyReadResult {NeedsSolve:true} miss&&
    miss.Generation==store.ContactGeneration;
   if(solveBody&&CapeCollarCoverage59.TryReadyBodySurface(placed,support,flexible,out _)){
    // A different Wear or the actual first draw completed the same part between the read and capture.
    Previous=missingBody;missingBody=default;return;
   }
   var bounds=placed==null?default:BoundsKey(placed);
   void Complete(WorkResult result){
    subscription=default;
    if(!CurrentWear||placed!=null&&bounds!=BoundsKey(placed)){Stop();return;}
    if(result.State is WorkState.Cancelled or WorkState.Deadline or WorkState.NoCapacity or WorkState.Unready){
     eligibleFrame=Time.frameCount+2;return;
    }
    if(panel==null&&result.Install==null){Stop();return;}
    if(readBody&&!solveBody&&result.Install is CapeCollarCoverage59.BodyReadResult {NeedsSolve:true}){
     missingBody=result;eligibleFrame=Time.frameCount+1;return;
    }
    Previous=result;
    panel=null;
   }
   WorkState status;
   if(panel!=null)status=ClothingWarmMenu59.EnqueueRuntime(panel,Complete,out subscription);
   else if(hairRead!=null){
    var reader=hairRead;
    status=ClothingWarmMenu59.EnqueueContact("final-hair-read/"+hairKey,()=>reader,Complete,out subscription);
   }
   else if(finalKey!=null){
    string address=finalKey;
    status=ClothingWarmMenu59.EnqueueContact("outfit-read/"+address,()=>PrepareFinalRead(address),Complete,out subscription);
   }
   else{
    string key=(readBody?CapeCollarCoverage59.BodyWorkKey(placed,support,flexible):null)
     ??InMemoryContactKey(placed,support,flexible);
    string stage=solveBody?"body-solve/":readBody?"body-read/":settle?"lining/":"";
    status=ClothingWarmMenu59.EnqueueContact(stage+key,()=>{
     if(solveBody)return CapeCollarCoverage59.PrepareBodySolve(placed,support,flexible,store);
     if(readBody)return CapeCollarCoverage59.PrepareBodyRead(placed,support,flexible,store);
     if(settle)return CapeCollarCoverage59.PrepareStrapLining(placed,support,store,useResident:true);
     var input=CapeCollarCoverage59.CaptureStrapInput(placed,support,flexible);
     return token=>CapeCollarCoverage59.ResolveWearStrap(input,store,token);
    },Complete,out subscription);
   }
   if(status!=WorkState.Queued)eligibleFrame=Time.frameCount+2;
  }

  internal void StageShellHair(string key,Func<CancellationToken,IFitInstallData> read){
   hairKey=key;hairRead=read;
  }
  internal void FinishShellHair(){
   hairKey=null;hairRead=null;
  }
  internal void StageFinal(string address)=>finalKey=address;
  internal IFitInstallData FinishFinal(){
   finalKey=null;
   return Previous.Install is FinalReadResult read&&read.Generation==ClothingFitCache59.Store.ContactGeneration?read:null;
  }
  internal void StageBody(Part garment,Part skin,bool[] slots){outer=garment;inner=skin;mask=slots;body=true;missingBody=default;}
  internal Part InstallBody(){
   var result=CapeCollarCoverage59.InstallBodyRead(outer,inner,mask,(CapeCollarCoverage59.BodyReadResult)Previous.Install);
   outer=inner=null;mask=null;body=false;missingBody=default;
   return result;
  }
  internal void Stage(Part placed,Part armor,bool[] slots){outer=placed;inner=armor;mask=slots;lining=false;}
  internal void StageLining(Part source,Part fitted){outer=source;inner=fitted;mask=null;lining=true;}
  internal Part InstallContact(){
   Part result;
   if(lining)result=((CapeCollarCoverage59.LiningResult)Previous.Install).Install(outer,inner);
   else{
    var ready=(CapeCollarCoverage59.StrapSolution)Previous.Install;
    result=CapeCollarCoverage59.InstallStrap(outer,inner,mask,ready);
    ready.InstallPreparedLining(outer,result);
   }
   outer=inner=null;mask=null;lining=false;
   return result;
  }
  internal static string InMemoryContactKey(Part outer,Part inner,bool[] mask){
   var bounds=BoundsKey(outer);
   var maskKey=mask==null?"*":string.Concat(mask.Select(x=>x?'1':'0'));
   return identities.GetValue(outer,_=>new()).Value+"/"+identities.GetValue(inner,_=>new()).Value+"/"+
    bounds.MinY+"/"+bounds.Height+"/"+maskKey;
  }
  static (int MinY,int Height) BoundsKey(Part outer){
   var bounds=outer.mesh.bounds;
   return (BitConverter.SingleToInt32Bits(bounds.min.y),BitConverter.SingleToInt32Bits(bounds.size.y));
  }
 }
}
