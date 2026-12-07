using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

// Native progress toils run on the main thread, where mesh creation is valid.
// Work happens at the first delay tick, before native Wear can drop an item.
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
  foreach(var toil in original){
   if(!hooked&&toil.defaultCompleteMode==ToilCompleteMode.Delay){
    hooked=true;bool prepared=false;
    Clothing59.StrapPreparation contact=null;
    toil.AddFinishAction(()=>contact?.Stop());
    toil.AddPreTickAction(()=>{
     CarryWearHands.ObserveWear(driver);
     if(prepared){contact?.Tick();return;}
     prepared=true;
     if(driver.job.GetTarget(TargetIndex.A).Thing is not Apparel target)return;
     bool wear=driver is JobDriver_Wear;
     if(wear)contact=new Clothing59.StrapPreparation(driver,target);
     int before=AutomaticClothingFit59.Builds;
     Clothing59.PrepareChange(driver.pawn,target,wear,contact,false);
     PreparedJobs++;LastTick=Find.TickManager.TicksGame;LastTicksRemaining=driver.ticksLeftThisToil;LastBuilds=AutomaticClothingFit59.Builds-before;
    });
   }
   yield return toil;
  }
 }
}
