using System.Runtime.CompilerServices;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 sealed class RangedActionData {
  public string action{get;set;}
  public string part{get;set;}
  public string companion{get;set;}
  public string grip{get;set;}
  public string hand{get;set;}
 }

 static void ValidateRangedAction(Asset asset,AnimationData animation){
  var action=animation.rangedAction;
  if(action==null)return;
  string problem=null;
  if(string.IsNullOrWhiteSpace(action.part)||!asset.Parts.TryGetValue(action.part,out var part)){
   problem="Unknown ranged animation part: "+action.part;
  }else if(action.action=="releaseFrames"){
   if(string.IsNullOrWhiteSpace(action.companion)||action.companion==action.part
      ||!asset.Parts.TryGetValue(action.companion,out var other)||part.Frames is not {Length:>=2}
      ||other.Frames?.Length!=part.Frames.Length)
    problem="Release needs two distinct parts with matching animation frames: "+action.part+" / "+action.companion;
  }else if(action.action=="boltCycle"){
   if(action.hand is not ("right" or "left")||string.IsNullOrWhiteSpace(action.grip)
      ||!asset.Grips.TryGetValue(action.grip,out var grip)||grip.Part!=action.part
      ||(action.hand=="right"?animation.combatRightGrip:animation.combatLeftGrip)==null)
    problem="Invalid bolt contact binding: "+action.hand+" / "+action.grip+" / "+action.part;
  }else problem="Unknown ranged action: "+action.action;
  if(problem==null)return;
  animation.rangedAction=null;
  AssetCompatibility.Fault("weapon asset",asset.Data.defName+"/rangedAction",new InvalidDataException(problem));
 }

 sealed class ReleaseShot {
  internal readonly System.WeakReference<Pawn> Shooter=new(null);
  internal int Tick;
 }
 static readonly ConditionalWeakTable<Thing,ReleaseShot> releaseShots=new();

 static void RecordReleaseShot(Pawn shooter,Thing weapon){
  if(weapon==null||!assets.TryGetValue(weapon.def.defName,out var asset)||
     asset.Motion?.Data.rangedAction?.action!="releaseFrames")return;
  var shot=releaseShots.GetValue(weapon,static _=>new ReleaseShot());
  shot.Shooter.SetTarget(shooter);
  shot.Tick=Find.TickManager.TicksGame;
 }
 static void ApplyRangedAction(FigureFrame f,State state){
  var pose=state.Pose;
  var data=state.Asset.Motion?.Data.rangedAction;
  if(data==null||!pose.Held||pose.ReloadProgress>=0||data.part==null
     ||!pose.Parts.TryGetValue(data.part,out var animated)||!animated.Visible)return;
  var verb=state.Item.TryGetComp<CompEquippable>()?.PrimaryVerb;
  if(verb==null||verb.EquipmentSource!=state.Item||verb.LastShotTick<0)return;
  int age=Find.TickManager.TicksGame-verb.LastShotTick;
  if(age<0)return;
  if(data.action=="releaseFrames"){
   // The projectile event exists during a burst as well as in its final cooldown.
   if(age>=8||!ReferenceEquals(verb.CasterPawn,f.Pawn)||
      !releaseShots.TryGetValue(state.Item,out var shot)||shot.Tick!=verb.LastShotTick||
      !shot.Shooter.TryGetTarget(out var shooter)||!ReferenceEquals(shooter,f.Pawn))return;
   if(data.companion==null||!pose.Parts.TryGetValue(data.companion,out var companion))return;
   var a=state.Asset.Parts[data.part].Frames;
   var b=state.Asset.Parts[data.companion].Frames;
   if(a==null||b==null||a.Length!=b.Length)return;
   float release=1-Mathf.SmoothStep(0,1,Mathf.Max(0,age-1)/7f);
   animated.FrameIndex=companion.FrameIndex=Mathf.RoundToInt(release*(a.Length-1));
   return;
  }
  if(data.action!="boltCycle"||f.Pawn.stances?.curStance is not Stance_Cooldown cooldown
     ||cooldown.verb!=verb||pose.ActiveVerb!=verb)return;
  float q=age/(float)Mathf.Max(1,age+cooldown.ticksLeft);
  float lift=Mathf.SmoothStep(0,1,(q-.14f)/.12f)*(1-Mathf.SmoothStep(0,1,(q-.70f)/.12f));
  float slide=Mathf.SmoothStep(0,1,(q-.26f)/.16f)*(1-Mathf.SmoothStep(0,1,(q-.54f)/.16f));
  animated.BodyLocal*=Matrix4x4.TRS(new Vector3(-.035f*slide,0,0),
   Quaternion.AngleAxis(-25*lift,Vector3.right),Vector3.one);
  // Only claim a hand already on this weapon. Existing grip transitions smooth
  // the approach, cancellation and return. A missing contact keeps the usual grip.
  if(q<.055f||q>=.84f||data.grip==null||!state.Asset.Grips.TryGetValue(data.grip,out var grip)
     ||grip.Part!=data.part)return;
  if(data.hand=="right"&&pose.RightGrip!=null)pose.RightGrip=data.grip;
  else if(data.hand=="left"&&pose.LeftGrip!=null)pose.LeftGrip=data.grip;
 }
}
