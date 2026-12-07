using System.Runtime.CompilerServices;
using RatkinFacePlaybackTest.ClothingCache;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
 // The wait belongs to one native Wear delay. Geometry is shared only at the existing
 // contact cache boundary (the two immutable Part instances and the flexible slots).
 internal sealed class StrapPreparation(JobDriver driver,Apparel target) {
  sealed class PartIdentity {
   static long next;
   internal readonly long Value=Interlocked.Increment(ref next);
  }
  static readonly ConditionalWeakTable<Part,PartIdentity> identities=new();
  readonly Game game=Current.Game;
  readonly Map map=driver.pawn.Map;
  Part strap,support;
  bool[] flexible;
  bool stopped,rebuild;
  int nextFrame=Time.frameCount+1;
  FitSubscription subscription;
  internal bool PrefixOnly {get;private set;}
  bool CurrentWear=>!stopped&&!driver.ended&&ReferenceEquals(Current.Game,game)&&
   ReferenceEquals(driver.pawn.Map,map)&&ReferenceEquals(driver.pawn.jobs?.curDriver,driver)&&
   ReferenceEquals(driver.job.GetTarget(TargetIndex.A).Thing,target);
  internal void PanelChanged(int delay=1){
   if(!CurrentWear)return;
   rebuild=true; nextFrame=Time.frameCount+delay;
  }
  internal void Stage(Part placed,Part armor,bool[] slots){
   strap=placed;support=armor;flexible=slots;
  }
  internal void Stop(){
   stopped=true;
   if(subscription!=default)ClothingWarmMenu59.CancelRuntime(subscription);
   subscription=default;strap=null;support=null;flexible=null;
  }
  internal void Tick(){
   if(stopped||strap==null&&!rebuild)return;
   if(!CurrentWear){Stop();return;}
   if(subscription!=default||Time.frameCount<nextFrame)return;
   if(strap==null){
    if(!rebuild)return;
    rebuild=false;PrefixOnly=true;
    PrepareChange(driver.pawn,target,true,this,true);
    return;
   }
   if(CapeCollarCoverage59.TryGetStrap(strap,support,flexible,out _)){Stop();return;}
   var outer=strap;var inner=support;var mask=flexible;
   var bounds=BoundsKey(outer);
   var key=InMemoryContactKey(outer,inner,mask);
   var store=ClothingFitCache59.Store;
   var status=ClothingWarmMenu59.EnqueueContact(key,
    ()=>Solver(CapeCollarCoverage59.CaptureStrapInput(outer,inner,mask),store),result=>{
     subscription=default;
     if(!CurrentWear){Stop();return;}
     if(bounds!=BoundsKey(outer)){Stop();return;}
     if(result.State==WorkState.MemoryOnly&&result.Install is CapeCollarCoverage59.StrapSolution ready){
      var raw=CapeCollarCoverage59.InstallStrap(outer,inner,mask,ready);
      ready.InstallPreparedLining(outer,raw);
      Stop();
     }else nextFrame=Time.frameCount+8;
    },out subscription);
   if(status!=WorkState.Queued)nextFrame=Time.frameCount+4;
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
  static Func<CancellationToken,IFitInstallData> Solver(CapeCollarCoverage59.StrapInput snapshot,FitStore store)=>
   token=>CapeCollarCoverage59.ResolveWearStrap(snapshot,store,token);
 }
}
