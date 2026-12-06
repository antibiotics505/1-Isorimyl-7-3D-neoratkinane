using System.Runtime.CompilerServices;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 // An event can run after the figure is gone. Keep the submitted geometry
 // independently of the sampled pose, which the next draw is free to change.
 sealed class PresentedEquipment {
  internal Thing Item;
  internal Map Map;
  internal Asset Asset;
  internal int Frame;
  internal long Figure;
  internal bool Held;
  internal string Muzzle;
  internal ReloadInput Reload;
  internal Vector3? FlightScale;
  internal readonly Dictionary<string,Matrix4x4> Parts=new();
  internal bool HasMuzzle=>Muzzle!=null&&Asset.Sockets.TryGetValue(Muzzle,out var socket)&&Parts.ContainsKey(socket.Part);
 }
 sealed class Presentations {internal PresentedEquipment Last,Spare;}
 static readonly ConditionalWeakTable<Pawn,Presentations> presentations=new();
 partial struct EquipmentFigurePass {internal PresentedEquipment Presented;internal bool PresentationAttempted;}

 static PresentedEquipment BeginPresentation(Pawn pawn,State s){
  var bank=presentations.GetValue(pawn,static _=>new());
  if(InFigurePass(pawn)){
   figurePass.PresentationAttempted=true;
   bank.Spare=figurePass.Presented??bank.Spare;
   figurePass.Presented=null;
  }
  var shown=bank.Spare??new();bank.Spare=null;
  shown.Figure=InFigurePass(pawn)?figurePass.Number:0;
  shown.Item=s.Item;shown.Asset=s.Asset;shown.Map=pawn.Map;shown.Frame=Time.frameCount;
  shown.Held=s.Pose.Held;shown.Muzzle=s.Pose.MuzzleSocket;shown.Reload=s.ObservedReload;
  shown.FlightScale=null;shown.Parts.Clear();
  return shown;
 }
 static void RecordPresentedPart(PresentedEquipment shown,string id,Matrix4x4 drawing,Matrix4x4 physical){
  shown.Parts[id]=drawing;
  if(shown.Asset.Data.projectile?.partId==id)
   shown.FlightScale=new Vector3(physical.MultiplyVector(Vector3.right).magnitude,physical.MultiplyVector(Vector3.up).magnitude,
    physical.MultiplyVector(Vector3.forward).magnitude);
 }
 static void FinishPresentation(Pawn pawn,PresentedEquipment shown,bool main){
  var bank=presentations.GetValue(pawn,static _=>new());
  if(!main){bank.Spare=shown;return;}
  if(InFigurePass(pawn)){bank.Spare=figurePass.Presented;figurePass.Presented=shown;}
  else{bank.Spare=bank.Last;bank.Last=shown;}
 }
 static partial void CompletePresentation(bool clean){
  var pawn=figurePass.Pawn;
  if(pawn==null||!presentations.TryGetValue(pawn,out var bank))return;
  if(figurePass.NestedPawn){bank.Spare=figurePass.Presented??bank.Spare;return;}
  bank.Spare=bank.Last??(clean?null:figurePass.Presented)??bank.Spare;
  bank.Last=clean?figurePass.Presented:null;
 }
 static partial void RetireFailedPresentation(Pawn pawn,long number){
  if(pawn==null||!presentations.TryGetValue(pawn,out var bank)||bank.Last?.Figure!=number)return;
  bank.Spare=bank.Last;bank.Last=null;
 }
 static bool TryPresentation(Pawn pawn,Thing item,out PresentedEquipment shown){
  shown=InFigurePass(pawn)?figurePass.Presented:
   pawn!=null&&presentations.TryGetValue(pawn,out var bank)?bank.Last:null;
  return shown!=null&&ReferenceEquals(shown.Item,item)&&ReferenceEquals(pawn.equipment?.Primary,item)&&
   ReferenceEquals(shown.Map,pawn.Map)&&Time.frameCount-shown.Frame is 0 or 1&&VisualScope(pawn)&&
   (shown.Asset.Motion?.Data.reloadPart==null||shown.Reload.SameAuthority(ObserveReload(pawn,item)));
 }
}
