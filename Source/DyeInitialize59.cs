using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RatkinFacePlaybackTest;

static class DyeInitialize59 {
 // A newly created garment has no wearer. Preserve native generation for a
 // different race when its generator supplies that ownership explicitly.
 [ThreadStatic] static bool generatingForOtherRace;

 internal static void Install(Harmony harmony){
  harmony.Patch(AccessTools.Method(typeof(PawnApparelGenerator),nameof(PawnApparelGenerator.GenerateStartingApparelFor)),
   prefix:new(typeof(DyeInitialize59),nameof(BeginGear)),finalizer:new(typeof(DyeInitialize59),nameof(EndGear)));
  harmony.Patch(AccessTools.Method(typeof(PawnApparelGenerator),"GenerateApparelOfDefFor"),
   prefix:new(typeof(DyeInitialize59),nameof(BeginGear)),finalizer:new(typeof(DyeInitialize59),nameof(EndGear)));
  harmony.Patch(AccessTools.Method(typeof(PawnApparelGenerator),"PostProcessApparel"),
   transpiler:new(typeof(DyeInitialize59),nameof(ReplaceGeneratedColour)));
  harmony.Patch(AccessTools.Method(typeof(CompColorable),nameof(CompColorable.Initialize)),
   transpiler:new(typeof(DyeInitialize59),nameof(ReplaceInitialWrite)));
  var recipe=AccessTools.Method(typeof(GenRecipe),nameof(GenRecipe.MakeRecipeProducts));
  harmony.Patch(AccessTools.EnumeratorMoveNext(recipe),transpiler:new(typeof(DyeInitialize59),nameof(ReplaceMaterialCopy)));
 }

 static void BeginGear(Pawn pawn,out bool __state){
  __state=generatingForOtherRace;
  generatingForOtherRace=pawn!=null&&!BodyProfile53.IsRace(pawn.def);
 }
 static void EndGear(bool __state)=>generatingForOtherRace=__state;

 static bool Managed(Thing item)=>PlaybackMod.Enabled&&Clothing59.Enabled&&
  item is Apparel&&Clothing59.HasNativeDyeAsset(item.def);

 // Single colours authored on the item itself form part of its appearance.
 static bool VariablePalette(ColorGenerator generator){
  if(generator is ColorGenerator_StandardApparel)return true;
  if(generator is not ColorGenerator_Options palette)return false;
  UnityEngine.Color? first=null;
  foreach(var entry in palette.options){
   if(entry.weight<=0)continue;
   var fixedColour=entry.only;
   if(fixedColour.a<0){
    if(entry.min!=entry.max)return true;
    fixedColour=entry.min;
   }
   if(first.HasValue&&first.Value!=fixedColour)return true;
   first=fixedColour;
  }
  return false;
 }

 // Keep the native random draw and its RNG progression, skipping only the
 // standard initial pigment write for apparel within the mod's scope.
 static void WriteColor(CompColorable comp,UnityEngine.Color color){
  if(generatingForOtherRace||!Managed(comp.parent)||!VariablePalette(comp.parent.def.colorGenerator))comp.SetColor(color);
 }

 static void CopyMaterialColor(Thing item,UnityEngine.Color color,bool reportFailure){
  if(!generatingForOtherRace&&Managed(item)&&item.TryGetComp<CompColorable>() is {Active:false}&&
     item.Stuff?.stuffProps is {} stuff&&color==stuff.color&&color==item.DrawColor)return;
  CompColorableUtility.SetColor(item,color,reportFailure);
 }

 // PostProcessApparel applies the pawn kind's outfit-wide or selected
 // requirement colour after creation. A uniform tint is distinct from an
 // item's own fixed colour. Leave all style, locking and biocoding calls intact.
 static void ApplyGeneratedColour(Thing item,UnityEngine.Color color,bool reportFailure,Pawn pawn){
  if(pawn!=null&&BodyProfile53.IsRace(pawn.def)&&Managed(item))return;
  CompColorableUtility.SetColor(item,color,reportFailure);
 }

 static IEnumerable<CodeInstruction> ReplaceGeneratedColour(IEnumerable<CodeInstruction> source){
  var original=AccessTools.Method(typeof(CompColorableUtility),nameof(CompColorableUtility.SetColor));
  var guarded=AccessTools.Method(typeof(DyeInitialize59),nameof(ApplyGeneratedColour));
  foreach(var instruction in source){
   if(!instruction.Calls(original)){yield return instruction;continue;}
   var owner=new CodeInstruction(OpCodes.Ldarg_1);
   owner.MoveLabelsFrom(instruction);
   yield return owner;
   instruction.opcode=OpCodes.Call;instruction.operand=guarded;
   yield return instruction;
  }
 }

 static IEnumerable<CodeInstruction> ReplaceInitialWrite(IEnumerable<CodeInstruction> source)=>
  ReplaceCall(source,AccessTools.Method(typeof(CompColorable),nameof(CompColorable.SetColor)),nameof(WriteColor));

 static IEnumerable<CodeInstruction> ReplaceMaterialCopy(IEnumerable<CodeInstruction> source)=>
  ReplaceCall(source,AccessTools.Method(typeof(CompColorableUtility),nameof(CompColorableUtility.SetColor)),nameof(CopyMaterialColor));

 static IEnumerable<CodeInstruction> ReplaceCall(IEnumerable<CodeInstruction> source,MethodInfo original,string replacement){
  var guarded=AccessTools.Method(typeof(DyeInitialize59),replacement);
  foreach(var instruction in source){
   if(instruction.Calls(original)){instruction.opcode=OpCodes.Call;instruction.operand=guarded;}
   yield return instruction;
  }
 }
}
