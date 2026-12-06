using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// The equipment renderer owns the item's current pose. Both grip positions are
// sphere centres in drawing-world coordinates, using the matrix that draws it.
public readonly record struct EquipmentGrip(Vector3 Position, Vector3 PalmDirection);
public readonly record struct EquipmentGrips(Thing Item, EquipmentGrip? Left, EquipmentGrip? Right);

public static class EquipmentHands {
 public delegate EquipmentGrips GripResolver(FigureFrame figure, Matrix4x4 body);
 public static GripResolver Resolve { get; set; }

 internal static void Apply(FigureFrame figure, Matrix4x4 body, ref Vector3 left, ref Vector3 right,
                            out bool leftHeld, out bool rightHeld){
  leftHeld=rightHeld=false;
  if(!PlaybackMod.GripActive||Resolve==null||figure.Lying||figure.Carried||figure.Dead||figure.Pawn.jobs?.curDriver?.asleep==true)return;
  var grips=Resolve(figure,body);
  if((figure.Pawn.carryTracker?.CarriedThing!=null||CarryWearHands.LastWeight>0)
     &&!WeaponEquipment59.OwnsCarried(figure,body))return;
  if(grips.Item==null||(!grips.Left.HasValue&&!grips.Right.HasValue))return;
  var autoLeft=left;var autoRight=right;
  var worldToBody=body.inverse;
  var weights=WeaponEquipment59.GripWeights(figure.Pawn);
  if(grips.Left is { } l){
   var resolved=worldToBody.MultiplyPoint3x4(l.Position);
   left=weights.Left<1f?Vector3.Lerp(autoLeft,resolved,weights.Left):resolved;
   leftHeld=true;
  }
  if(grips.Right is { } r){
   var resolved=worldToBody.MultiplyPoint3x4(r.Position);
   right=weights.Right<1f?Vector3.Lerp(autoRight,resolved,weights.Right):resolved;
   rightHeld=true;
  }
  WeaponEquipment59.CombatFreeHands(figure,autoLeft,autoRight,ref left,ref right,leftHeld,rightHeld);
 }
}
