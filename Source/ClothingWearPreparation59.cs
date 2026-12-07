using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

// Native jobs retain their own progress and finish actions. The approach may
// give the same predicted inventory more time before the delay completes.
static class ClothingWearPreparation59 {
 public static int PreparedJobs,LastTick,LastTicksRemaining,LastBuilds;
 public static void Init(Harmony h){
  var patch=new HarmonyMethod(typeof(ClothingWearPreparation59),nameof(Postfix));
  h.Patch(AccessTools.Method(typeof(JobDriver_Wear),"MakeNewToils"),postfix:patch);
  h.Patch(AccessTools.Method(typeof(JobDriver_RemoveApparel),"MakeNewToils"),postfix:patch);
 }
 static void Postfix(JobDriver __instance,ref IEnumerable<Toil> __result)=>__result=PrepareDuringDelay(__instance,__result);
 static IEnumerable<Toil> PrepareDuringDelay(JobDriver driver,IEnumerable<Toil> original){
  bool hooked=false;
  Clothing59.StrapPreparation contact=null;
  void StartWear(){
   if(contact!=null||driver.job.GetTarget(TargetIndex.A).Thing is not Apparel target)return;
   contact=new Clothing59.StrapPreparation(driver,target);
   Clothing59.PrepareChange(driver.pawn,target,true,contact,false);
  }
  foreach(var toil in original){
   if(!hooked&&toil.defaultCompleteMode==ToilCompleteMode.Delay){
    hooked=true;bool prepared=false;
    toil.AddFinishAction(()=>contact?.EndDelay());
    toil.AddPreTickAction(()=>{
     CarryWearHands.ObserveWear(driver);
     if(prepared)return;
     prepared=true;
     if(driver.job.GetTarget(TargetIndex.A).Thing is not Apparel target)return;
     int before=AutomaticClothingFit59.Builds;
     if(driver is JobDriver_Wear)StartWear();
     else Clothing59.PrepareChange(driver.pawn,target,false);
     PreparedJobs++;LastTick=Find.TickManager.TicksGame;LastTicksRemaining=driver.ticksLeftThisToil;LastBuilds=AutomaticClothingFit59.Builds-before;
    });
   }else if(!hooked&&driver is JobDriver_Wear)toil.AddPreTickAction(StartWear);
   yield return toil;
  }
 }
}
