using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// E/F appearance only. The shared stance layer owns state and attack timing.
// Native Verbs/Comps keep all damage, effects, ammunition and cooldowns.
[StaticConstructorOnStartup]
public static class WeaponSpecialAnimations59 {
 sealed class RotaryVisual { public int Tick=-1;public float Rotor,Crank; }
 static readonly ConditionalWeakTable<Thing,RotaryVisual> rotary=new();
 static readonly HediffDef spool=DefDatabase<HediffDef>.GetNamedSilentFail("RK_Hediff_RatHolicGunSpooling");
 static readonly string[] muzzles={"muzzle_1","muzzle_2","muzzle_3","muzzle_4","muzzle_5","muzzle_6"};
 static WeaponSpecialAnimations59(){
  WeaponAnimations59.RegisterBuiltIn("RK_Weapon_ProtoChainSword",Animate);
  WeaponAnimations59.RegisterBuiltIn("RK_Weapon_ProtoFlameChainSword",Animate);
  WeaponAnimations59.RegisterBuiltIn("RK_Weapon_RatHolicGun",Animate);
  WeaponAnimations59.RegisterBuiltIn("RK_Weapon_Gunlance",Animate);
 }
 static void Animate(FigureFrame figure,Thing weapon,WeaponPose59 pose){
  // Heavy E/F weapons keep both real grips throughout draw/store transitions.
  // Normal fully stored state releases hands through the shared stance layer.
  string name=weapon.def.defName;
  if(name is "RK_Weapon_ProtoChainSword" or "RK_Weapon_ProtoFlameChainSword"){
   if(pose.State==WeaponState59.Combat)pose.Parts["chain"].FrameIndex=Find.TickManager.TicksGame%8;
   return;
  }
  if(name=="RK_Weapon_RatHolicGun"){
   var visual=rotary.GetValue(weapon,static _=>new RotaryVisual());
   int tick=Find.TickManager.TicksGame,elapsed=visual.Tick<0?0:Math.Max(0,tick-visual.Tick);
   visual.Tick=tick;
   bool active=pose.State==WeaponState59.Combat&&pose.ActiveVerb?.EquipmentSource==weapon;
   float severity=spool==null?0:figure.Pawn.health.hediffSet.GetFirstHediffOfDef(spool)?.Severity??0;
   float amount=spool==null?0:Mathf.Clamp01(severity/spool.maxSeverity);
   if(active){
    // Visual angular phases only; speed follows the native spooling Hediff.
    float speed=3+5*amount;
    visual.Rotor=Mathf.Repeat(visual.Rotor+elapsed*speed*4,360);
    visual.Crank=Mathf.Repeat(visual.Crank+elapsed*speed,360);
   }
   pose.Parts["rotor"].BodyLocal*=Matrix4x4.Rotate(Quaternion.AngleAxis(visual.Rotor,Vector3.right));
   // The finished model uses body-local -Z as its forward axis.
   pose.Parts["crank"].BodyLocal*=Matrix4x4.Rotate(Quaternion.AngleAxis(visual.Crank,Vector3.back));
   if(active){
    float sway=Mathf.Sin(visual.Crank*Mathf.Deg2Rad);
    pose.Parts["belt"].FrameIndex=sway<-.35f?1:sway>.35f?2:0;
   }
   // Select the barrel nearest the original firing position after rotation.
   pose.MuzzleSocket=muzzles[((int)Mathf.Round(-visual.Rotor/60)%6+6)%6];
   return;
  }
  if(name!="RK_Weapon_Gunlance")return;
  pose.Parts["round"].Visible=false;
  if(pose.ReloadProgress>=0){
   float t=pose.ReloadProgress;
   float open=75*Mathf.SmoothStep(0,1,t/.20f)*(1-Mathf.SmoothStep(0,1,(t-.80f)/.20f));
   float withdrawal=.08f*(1-Mathf.SmoothStep(0,1,(t-.25f)/.50f));
   var carrier=pose.RootBodyLocal*Matrix4x4.Translate(new Vector3(.22f,-.105f,.075f));
   pose.Parts["carrier"].BodyLocal=carrier*Matrix4x4.Rotate(Quaternion.AngleAxis(open,Vector3.right));
   // The loose round waits outside the fully-open carrier, then follows its
   // original insertion axis. The native carried Thing is the only ammo owner.
   float roundAngle=t<.75f?75:open;
   pose.Parts["round"].BodyLocal=carrier*Matrix4x4.Rotate(Quaternion.AngleAxis(roundAngle,Vector3.right))
    *Matrix4x4.Translate(new Vector3(.026f-withdrawal,.07736546f,-.12112634f));
   pose.Parts["round"].Visible=pose.Parts["body"].Visible;
   pose.CarriedPart="round";pose.LeftGrip="ammo_contact";pose.RightGrip="main";
   pose.LeftGripBlendTarget="support";pose.LeftGripBlend=Mathf.SmoothStep(0,1,(t-.72f)/.20f);
   return;
  }
  if(pose.State!=WeaponState59.Combat)return;
  // The common context has already matched this Ability instance to this weapon.
  bool cannon=pose.ActiveVerb?.GetType().FullName=="NewRatkin.Verb_GunlanceFiring"
   ||pose.ActiveVerb is Verb_CastAbility cast&&cast.ability.GetType().FullName=="NewRatkin.Ability_WyvernFire";
  var root=pose.RootBodyLocal;
  var forward=root.MultiplyVector(Vector3.right).normalized;
  var delta=Matrix4x4.identity;
  if(cannon){
   // Exact main grip from this candidate's immutable Gunlance weapon.json.
   var contact=root.MultiplyPoint3x4(new Vector3(0,0,-.0357046574f));
   var aim=Quaternion.FromToRotation(forward,pose.AimDirection);
   delta=Matrix4x4.Translate(contact)*Matrix4x4.Rotate(aim)*Matrix4x4.Translate(-contact);
   forward=pose.AimDirection;
  }
  if(pose.AttackProgress>=0&&!(WeaponEquipment59.CombatMotionEnabled&&cannon)){
   float pulse=Mathf.Sin(pose.AttackProgress*Mathf.PI);
   delta=Matrix4x4.Translate(forward*(pulse*(cannon?-.04f:.10f)))*delta;
  }
  pose.RootBodyLocal=delta*root;
  foreach(var part in pose.Parts.Values)part.BodyLocal=delta*part.BodyLocal;
 }
}
