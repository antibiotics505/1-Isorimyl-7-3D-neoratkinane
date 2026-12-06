using HarmonyLib;
using RimWorld;
using Verse;
using System.Reflection.Emit;

namespace RatkinFacePlaybackTest;

static class VomitEmote {
 internal static void Install(Harmony harmony) {
  var toil=AccessTools.DeclaredMethod(typeof(JobDriver_Vomit),"<MakeNewToils>b__4_1");
  if(toil==null) { Log.Warning("[Ratkin3D] Vomit emote unavailable for this game version."); return; }
  harmony.Patch(toil,transpiler:new HarmonyMethod(typeof(VomitEmote),nameof(ObserveFilth)));
 }
 static IEnumerable<CodeInstruction> ObserveFilth(IEnumerable<CodeInstruction> instructions) {
  var native=AccessTools.Method(typeof(FilthMaker),"TryMakeFilth",new[]{typeof(IntVec3),typeof(Map),typeof(ThingDef),typeof(string),typeof(int),typeof(FilthSourceFlags)});
  foreach(var code in instructions) {
   if(code.Calls(native)) {
    var driver=new CodeInstruction(OpCodes.Ldarg_0);driver.labels.AddRange(code.labels);
    code.labels.Clear(); yield return driver;
    code.operand=AccessTools.Method(typeof(VomitEmote),nameof(Emit));
   }
   yield return code;
  }
 }
 static bool Emit(IntVec3 cell,Map map,ThingDef filth,string source,int amount,FilthSourceFlags flags,JobDriver_Vomit driver) {
  bool success=FilthMaker.TryMakeFilth(cell,map,filth,source,amount,flags);
  if(success && filth==ThingDefOf.Filth_Vomit && PlaybackMod.Preferences?.Emotes==true)
   FaceLive47.NoteVomit(driver.pawn,driver.job.loadID);
  return success;
 }
}
