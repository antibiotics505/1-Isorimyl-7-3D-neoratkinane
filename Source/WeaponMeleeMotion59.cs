using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 // Four authored arcs share the same native event, hand and part pipeline.
 // These are visual variations; no extra attacks, damage or gameplay combo state.
 static readonly Vector2[] meleeWind={new(-78,-18),new(86,24),new(-62,-72),new(18,-112)};
 static readonly Vector2[] meleeFollow={new(104,12),new(-108,-24),new(80,58),new(-24,66)};
 static int MeleeDuration(Asset asset)=>asset.Motion.Data.combatLeftGrip!=null?30:24;
 static int MeleeVariant(CombatMotion c,int tick) {
  if(c.MeleeEventTick!=tick){c.MeleeEventTick=tick;c.MeleeIndex=(c.MeleeIndex+1)%4;}
  return c.MeleeIndex;
 }
 static Vector2 MeleeArc(int variant,float q) {
  if(q<.22f)return Vector2.Lerp(Vector2.zero,meleeWind[variant],Mathf.SmoothStep(0,1,q/.22f));
  if(q<.56f)return Vector2.Lerp(meleeWind[variant],meleeFollow[variant],Mathf.SmoothStep(0,1,(q-.22f)/.34f));
  if(q<.70f)return meleeFollow[variant]*Mathf.Lerp(1,1.08f,Mathf.Sin((q-.56f)/.14f*Mathf.PI*.5f));
  return Vector2.Lerp(meleeFollow[variant]*1.08f,Vector2.zero,Mathf.SmoothStep(0,1,(q-.70f)/.30f));
 }
 static void ApplyMeleeArc(Pawn pawn,State s,float q,ref Vector3 contact,ref Quaternion rotation) {
  var c=CombatFor(pawn,s.Item);int variant=MeleeVariant(c,s.Pose.AttackTick);
  var direction=s.Pose.AimDirection;direction.y=0;direction.Normalize();
  if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
  var side=Vector3.Cross(Vector3.up,direction);
  float drive=Mathf.Sin(Mathf.PI*Mathf.Clamp01((q-.18f)/.6f));
  if(s.Asset.Motion.Data.attackKind=="thrust") {
   float thrust=q<.22f?-.08f*Mathf.SmoothStep(0,1,q/.22f):q<.52f?
    Mathf.Lerp(-.08f,.28f,Mathf.SmoothStep(0,1,(q-.22f)/.3f)):
    .28f*(1-Mathf.SmoothStep(0,1,(q-.52f)/.48f));
   float level=variant%3==0?0:variant%3==1?-.07f:.09f;
   contact+=direction*thrust+Vector3.up*(level*drive);
   rotation=Quaternion.AngleAxis((variant%3-1)*12*drive,side)*rotation;
   return;
  }
  var angles=MeleeArc(variant,q);
  // Rotate in the attack plane, rather than repeating the weapon's local Z wiggle.
  rotation=Quaternion.AngleAxis(angles.x,Vector3.up)*Quaternion.AngleAxis(angles.y,side)*rotation;
  contact+=side*(Mathf.Sin(angles.x*Mathf.Deg2Rad)*.17f)
   +direction*(.11f*drive)+Vector3.up*(-Mathf.Sin(angles.y*Mathf.Deg2Rad)*.13f);
 }
 static Matrix4x4 MeleeBody(CombatMotion c,Asset asset,Pawn pawn,double clock) {
  if(asset.Motion?.Data.attackKind is not ("swing" or "thrust")
     ||pawn.stances?.curStance is not Stance_Cooldown stance||!MatchesWeapon(stance.verb,c.Item)
     ||!stance.verb.verbProps.IsMeleeAttack)return Matrix4x4.identity;
  int variant=MeleeVariant(c,stance.startedTick);
  float duration=Math.Min(MeleeDuration(asset),stance.ticksLeft+Math.Max(0,Find.TickManager.TicksGame-stance.startedTick));
  float q=Mathf.Clamp01((float)(clock-stance.startedTick)/Math.Max(1,duration));
  var angles=MeleeArc(variant,q);float drive=Mathf.Sin(Mathf.PI*q);
  float twist=asset.Motion.Data.attackKind=="thrust"?(variant%2==0?1:-1)*8*drive:angles.x*.18f;
  var side=Vector3.Cross(Vector3.up,c.Direction);
  return Matrix4x4.TRS(c.Direction*(.025f*drive)+Vector3.down*(.025f*drive),
   Quaternion.AngleAxis(twist,Vector3.up)*Quaternion.AngleAxis(8*drive,side),Vector3.one);
 }
}
