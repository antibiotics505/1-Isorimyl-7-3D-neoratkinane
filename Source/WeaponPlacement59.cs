using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 // The local animation sample belongs to the pawn and its clock. Placement
 // belongs to the current draw, including a second drawing of the same pawn.
 readonly record struct EquipmentPlacement(Matrix4x4 Body,Matrix4x4 HeldBody) {
  internal Matrix4x4 Root(State state,string part)=>part==state.Asset.Data.sheathPart?Body:HeldBody;
  internal EquipmentPlacement Physical(){
   var scale=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1));
   return new(scale*Body,scale*HeldBody);
  }
 }
 partial struct EquipmentFigurePass {
  internal EquipmentPlacement Placement;
  internal bool HasState,Placed;
 }
 static State StateForFigure(Pawn pawn){
  if(!InFigurePass(pawn))return states.GetValue(pawn,static _=>new State());
  if(!figurePass.HasState){
   var seed=figurePass.Sample??states.GetValue(pawn,static _=>new State());
   figurePass.Sample=figurePass.NestedPawn?seed.Fork():seed;
   figurePass.HasState=true;
  }
  return figurePass.Sample;
 }
 static bool TryPlacedState(Pawn pawn,out State state){
  if(!InFigurePass(pawn))return states.TryGetValue(pawn,out state);
  state=figurePass.Placed?figurePass.Sample:null;
  return state!=null;
 }
 static EquipmentPlacement PlacementFor(Pawn pawn,State s)=>InFigurePass(pawn)?figurePass.Placement:s.LastPlacement;
 static State PlaceSample(Pawn pawn,State s,Matrix4x4 body){
  var held=body;
  if(s.Pose.Aiming&&(!body.GetColumn(0).Equals(s.Body.GetColumn(0))||
     !body.GetColumn(1).Equals(s.Body.GetColumn(1))||!body.GetColumn(2).Equals(s.Body.GetColumn(2)))){
   // Keep the sampled world aim (including any animated offset about it)
   // while the main grip follows this body. The sheath stays on the body.
   var aim=s.Pose.AimDirection;
   var next=body.inverse.MultiplyVector(s.Body.MultiplyVector(aim)).normalized;
   if(aim.sqrMagnitude>0&&next.sqrMagnitude>0){
    var main=s.Asset.Grips["main"];
    var pivot=s.Pose.Parts[main.Part].BodyLocal.MultiplyPoint3x4(main.Point);
    held=body*Matrix4x4.Translate(pivot)*Matrix4x4.Rotate(Quaternion.FromToRotation(aim,next))*Matrix4x4.Translate(-pivot);
   }
  }
  var placed=new EquipmentPlacement(body,held);
  if(InFigurePass(pawn)){figurePass.Placement=placed;figurePass.Placed=true;}
  s.LastPlacement=placed;
  return s;
 }
}
