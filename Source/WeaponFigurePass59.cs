using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 // The body hook and the later native equipment capture share the enclosing
 // People.Draw, including when the host declines to run the body hook at all.
 partial struct EquipmentFigurePass {
  internal Pawn Pawn;
  internal State Owner,Sample;
  internal Thing Item;
  internal bool NestedPawn,Drawn;
  internal EquipmentVisualPart Parts;
  internal long Number;
  internal Vector3? RightPalm;
 }
 [ThreadStatic] static EquipmentFigurePass figurePass;
 [ThreadStatic] static Stack<EquipmentFigurePass> suspendedFigures;
 [ThreadStatic] static long nextFigureNumber;

 static bool InFigurePass(Pawn pawn)=>pawn!=null&&ReferenceEquals(figurePass.Pawn,pawn);
 static State FigureOwner(Pawn pawn)=>InFigurePass(pawn)&&figurePass.Owner is {} owner&&
  ReferenceEquals(figurePass.Item,pawn.equipment?.Primary)&&ReferenceEquals(figurePass.Item,owner.Item)?owner:null;

 static void BeginEquipmentFigure(Pawn __0,out (Pawn Pawn,long Number) __state){
  __state=(__0,++nextFigureNumber);
  if(figurePass.Number!=0)(suspendedFigures??=new()).Push(figurePass);
  figurePass=new EquipmentFigurePass{Pawn=__0,Number=__state.Number};
  if(__0==null||suspendedFigures==null)return;
  foreach(var outer in suspendedFigures){
   if(!ReferenceEquals(outer.Pawn,__0))continue;
   figurePass.NestedPawn=true;
   figurePass.Sample=outer.Sample;
   break;
  }
 }
 static void EndEquipmentFigure((Pawn Pawn,long Number) __state,Exception __exception=null){
  if(__state.Number==0)return;
  if(figurePass.Number!=__state.Number){
   // A later finalizer fault can re-enter after this call restored its parent.
   if(__exception!=null)RetireFailedPresentation(__state.Pawn,__state.Number);
   return;
  }
  // Simulation hooks outside drawing can consult the most recent completed
  // top-level draw. A skipped provider explicitly retires that observation.
  if(figurePass.Pawn!=null&&!figurePass.NestedPawn&&states.TryGetValue(figurePass.Pawn,out var last))
   last.TakeoverFrame=ReferenceEquals(last,figurePass.Owner)?Time.frameCount:-1;
  CompletePresentation(__exception==null);
  figurePass=suspendedFigures is {Count:>0}?suspendedFigures.Pop():default;
 }

 static partial void CompletePresentation(bool clean);
 static partial void RetireFailedPresentation(Pawn pawn,long number);

 static bool InstallFigurePass(Harmony harmony){
  var people=typeof(Api).Assembly.GetType("IsoRim.People");
  var draw=people==null?null:AccessTools.DeclaredMethod(people,"Draw",new[]{typeof(Pawn),typeof(Vector3),typeof(bool)});
  if(draw?.ReturnType!=typeof(bool))return false;
  harmony.Patch(draw,prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(BeginEquipmentFigure)){priority=Priority.First},
   finalizer:new HarmonyMethod(typeof(WeaponEquipment59),nameof(EndEquipmentFigure)));
  return true;
 }
}
