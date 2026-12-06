using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// Local exterior animation only. The common layer owns states/root/grips;
// the native Verb owns shooting and cooldown. Nothing here launches a shot.
[StaticConstructorOnStartup]
public static class WeaponCrossbowFirearmsAnimations59 {
 static WeaponCrossbowFirearmsAnimations59(){
  foreach(var name in new[]{"RK_Crossbow","RK_AutoCrossBow","RK_Weapon_Arbalest","RK_Rifle","RK_SniperRifle","RK_Weapon_SawedOff","RK_Weapon_Bolter"})
   WeaponAnimations59.RegisterBuiltIn(name,Animate);
 }
 static void Animate(FigureFrame frame,Thing weapon,WeaponPose59 pose){
  if(!pose.Held)return;
  if(weapon.def.defName=="RK_Weapon_Bolter"){
   if(!pose.Reload.State.UseWeaponVisuals||pose.ReloadProgress<0)return;
   float distance=.23f*Mathf.Sin(Mathf.PI*pose.ReloadProgress);
   pose.Parts["magazine"].BodyLocal*=Matrix4x4.Translate(new Vector3(0,-distance,0));
   pose.LeftGrip="magazine";pose.RightGrip="main";
   return;
  }
  int age=pose.AttackAgeTicks;
  float trigger=age>=0&&age<4?1-age/4f:pose.WarmupProgress>.85f?(pose.WarmupProgress-.85f)/.15f:0;
  pose.Parts["trigger"].BodyLocal*=Matrix4x4.Rotate(Quaternion.AngleAxis(8*trigger,Vector3.back));
  string name=weapon.def.defName;
  if(name=="RK_Weapon_SawedOff"){
   // Shot feedback only. Barrel opening belongs to the shared reload interface,
   // driven by actual reload or the separately scheduled post-combat fallback.
   float kick=age>=0&&age<4?1-age/4f:0;
   pose.Parts["external_hammer"].BodyLocal*=Matrix4x4.Rotate(Quaternion.AngleAxis(-15*kick,Vector3.back));
   return;
  }
 }
}
