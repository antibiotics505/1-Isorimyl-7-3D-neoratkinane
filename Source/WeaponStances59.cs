using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public enum WeaponState59 { Normal, Ready, Combat }

// Native stance/Verb clocks drive appearance only. No attack, ammo or damage events.
public static partial class WeaponEquipment59 {
 sealed class DrawWaypointData {
  public float[] contact{get;set;}public float[] rotation{get;set;}
 }
 sealed class AnimationData {
  public bool stowedVisible{get;set;}
  public string reloadPart{get;set;}
  public RangedActionData rangedAction{get;set;}
  public float[] combatContact{get;set;} public float[] combatRotation{get;set;}
  public string combatLeftGrip{get;set;} public string combatRightGrip{get;set;}="main";
  public float[] combatSupportRelease{get;set;}
  public float[] combatPrimaryGripBlend{get;set;}
  public int transitionTicks{get;set;}=24;
  public float[] drawAxis{get;set;}=new float[]{0,1,0};public float drawDistance{get;set;}
  public string drawAssistGrip{get;set;}
  public float[] drawViaContact{get;set;}public float[] drawViaRotation{get;set;}
  public DrawWaypointData[] drawWaypoints{get;set;}
  public string attackKind{get;set;}="swing";public int attackDurationTicks{get;set;}=18;
  public float[] attackAngles{get;set;}=new float[]{0,0,0};public float attackTravel{get;set;}
  public float[] readySway{get;set;}=new float[]{0,0,0};
 }
 sealed class Motion {
  public AnimationData Data;public Vector3 CombatContact,DrawAxis,AttackAngles,ReadySway;
  public Quaternion CombatRotation;
  public (Vector3 Contact,Quaternion Rotation)[] Waypoints;
 }
 sealed class StanceVisual {
  internal StanceVisual Fork()=>(StanceVisual)MemberwiseClone();
  public int Tick=-1;public float Deploy,AimPitch;public double Clock=-1,AimClock=-1;
  public Vector3 AimContact;public Quaternion AimRotation;
  public Stance_Busy Stance;public int StanceTicks;
  public bool CombatSupportEngaged,RequestedHeld;
  public double GripReadyClock=-1;
 }
 sealed class AbilityShot {
  public readonly WeakReference<Pawn> Caster=new(null);
  public Verb_CastAbility Verb;public int Tick;public LocalTargetInfo Target;
 }
 static readonly ConditionalWeakTable<Thing,AbilityShot> abilityShots=new();
 static bool MatchesWeapon(Verb verb,Thing item)=>verb!=null&&(verb.EquipmentSource==item||
  verb is Verb_CastAbility cast&&item.TryGetComp<CompEquippableAbility>()?.AbilityForReading==cast.ability);
 static void InitAbilityShots(Harmony harmony)=>harmony.Patch(
  AccessTools.DeclaredMethod(typeof(Verb_CastAbility),"TryCastShot"),
  postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(AbilityShotPostfix)));
 static void AbilityShotPostfix(Verb_CastAbility __instance,bool __result){
  if(!__result)return;
  var pawn=__instance.CasterPawn;
  if(pawn?.equipment?.Primary is not { } item||!MatchesWeapon(__instance,item))return;
  var asset=CombatMotionEnabled?CombatAsset(pawn,item):
   InScope(pawn)&&assets.TryGetValue(item.def.defName,out var authored)?authored:null;
  if(asset?.Motion==null)return;
  var shot=abilityShots.GetValue(item,static _=>new AbilityShot());
  shot.Caster.SetTarget(pawn);
  shot.Verb=__instance;shot.Tick=Find.TickManager.TicksGame;shot.Target=__instance.CurrentTarget;
  CombatShot(pawn,item);
 }
 static Verb ResolveWeaponVerb(Pawn pawn,Thing item,Asset asset,Stance_Busy stance,out LocalTargetInfo target,out int abilityTick){
  target=stance?.focusTarg??LocalTargetInfo.Invalid;abilityTick=-1;
  // Wyvern replaces its post-shot stance with a cooldown whose verb/target are null.
  // Only a recorded successful cast from this equipment's actual Ability may bridge it.
  if(stance is Stance_Cooldown&&abilityShots.TryGetValue(item,out var shot)
   &&shot.Caster.TryGetTarget(out var caster)&&ReferenceEquals(caster,pawn)
   &&Find.TickManager.TicksGame-shot.Tick>=0&&Find.TickManager.TicksGame-shot.Tick<=asset.Motion.Data.attackDurationTicks
   &&(stance.verb==null||stance.verb==shot.Verb)&&MatchesWeapon(shot.Verb,item)){
   target=shot.Target;abilityTick=shot.Tick;return shot.Verb;
  }
  return MatchesWeapon(stance?.verb,item)?stance.verb:null;
 }
 static Motion LoadMotion(Asset asset){
  var a=asset.Data.animation;if(a==null)return null;
  ValidateGripBlend(a.combatSupportRelease,a.combatLeftGrip,asset);
  ValidateGripBlend(a.combatPrimaryGripBlend,a.combatRightGrip,asset);
  ValidateRangedAction(asset,a);
  if(a.reloadPart!=null&&!asset.Parts.ContainsKey(a.reloadPart))throw new InvalidDataException("Unknown reload part");
  if(a.transitionTicks<=0||a.attackDurationTicks<=0||!float.IsFinite(a.drawDistance)||a.drawDistance<0
    ||!float.IsFinite(a.attackTravel)||a.attackTravel<0||a.attackKind is not ("swing" or "thrust" or "recoil" or "custom"))
   throw new InvalidDataException("Invalid weapon animation parameters");
  foreach(var grip in new[]{a.combatLeftGrip,a.combatRightGrip,a.drawAssistGrip})
   if(grip!=null&&!asset.Grips.ContainsKey(grip))throw new InvalidDataException("Unknown animation grip: "+grip);
  var axis=V(a.drawAxis);if(axis.sqrMagnitude<1e-8f)throw new InvalidDataException("Invalid draw axis");
  if(a.drawDistance>0&&asset.Data.sheathPart==null)throw new InvalidDataException("Draw path requires sheath");
  if((a.drawViaContact==null)!=(a.drawViaRotation==null))throw new InvalidDataException("Draw via requires contact and rotation");
  if(a.drawWaypoints!=null&&a.drawViaContact!=null)throw new InvalidDataException("Choose drawWaypoints or legacy drawVia");
  var path=a.drawWaypoints??(a.drawViaContact==null?Array.Empty<DrawWaypointData>():
   new[]{new DrawWaypointData{contact=a.drawViaContact,rotation=a.drawViaRotation}});
  return new Motion{Data=a,CombatContact=V(a.combatContact),CombatRotation=Quaternion.Euler(V(a.combatRotation)),
   DrawAxis=axis.normalized,AttackAngles=V(a.attackAngles),ReadySway=V(a.readySway),
   Waypoints=path.Select(v=>(V(v.contact),Quaternion.Euler(V(v.rotation)))).ToArray()};
 }
 static double StanceClock(bool detailed,int tick)=>detailed?BodyPartMotion.PreciseClock:tick;
 static void ApplyStances(FigureFrame f,State s,bool shown,Vector3 contact,Quaternion rotation,int abilityShotTick,Matrix4x4? declaredStowed){
  var asset=s.Asset;var m=asset.Motion;if(m==null)return;
  var a=m.Data;var d=asset.Data;var p=f.Pawn;var pose=s.Pose;var visual=s.Visual;
  int tick=Find.TickManager.TicksGame;
  bool detailed=CombatMotionEnabled&&VisualScope(p);
  double clock=StanceClock(detailed,tick);
  if(detailed){
   float dt=(float)(clock-visual.AimClock);
   float follow=visual.AimClock<0||dt<0||dt>15?1:1-Mathf.Exp(-dt*.32f);
   visual.AimContact=Vector3.Lerp(visual.AimContact,contact,follow);
   visual.AimRotation=visual.AimClock<0?rotation:Quaternion.Slerp(visual.AimRotation,rotation,follow);
   visual.AimClock=clock;contact=visual.AimContact;rotation=visual.AimRotation;
  }
  var stance=p.stances?.curStance as Stance_Busy;
  bool combat=pose.Aiming&&pose.ActiveVerb!=null;
  pose.State=combat?WeaponState59.Combat:pose.Held?WeaponState59.Ready:WeaponState59.Normal;
  var mount=asset.Sprite==null?null:SpriteMountFor(f,s);var stowed=declaredStowed??mount?.Stowed??EquippedStowMatrix(f,s);
  var waypoints=mount?.Path??m.Waypoints;
  pose.MainPart=d.mainPart;pose.SheathPart=d.sheathPart;pose.StowedBodyLocal=stowed;
  pose.AttackTick=-1;pose.AttackAgeTicks=-1;pose.AttackProgress=-1;pose.WarmupProgress=-1;
  if(visual.Stance!=stance){
   visual.Stance=stance;
   visual.StanceTicks=stance==null?0:Math.Max(1,stance.ticksLeft+Math.Max(0,tick-stance.startedTick));
  }
  if(combat&&stance is Stance_Warmup)
   pose.WarmupProgress=Mathf.Clamp01(1f-(float)stance.ticksLeft/visual.StanceTicks);
  if(combat&&stance is Stance_Cooldown){
   bool melee=pose.ActiveVerb.verbProps.IsMeleeAttack;
   // A miss/dodge still creates the native cooldown; success-only notifications
   // omit those real swings. Ranged bursts use the saved LastShotTick per shot.
   pose.AttackTick=abilityShotTick>=0?abilityShotTick:melee?stance.startedTick:pose.ActiveVerb.LastShotTick;
   pose.AttackAgeTicks=abilityShotTick<0&&melee?visual.StanceTicks-stance.ticksLeft:tick-pose.AttackTick;
   int duration=Math.Min(detailed&&melee&&a.attackKind is "swing" or "thrust"?MeleeDuration(asset):a.attackDurationTicks,visual.StanceTicks);
   if(pose.AttackAgeTicks>=0&&pose.AttackAgeTicks<=duration){
    float q=pose.AttackProgress=Mathf.Clamp01((pose.AttackAgeTicks+(float)(clock-tick))/duration);
    float pulse=Mathf.Sin(q*Mathf.PI);
    if(detailed&&melee&&a.attackKind is "swing" or "thrust"){
     ApplyMeleeArc(p,s,q,ref contact,ref rotation);
    }else if(a.attackKind=="swing"){
     float angle=q<.25f?-.45f*Mathf.SmoothStep(0,1,q/.25f):q<.65f?
      Mathf.Lerp(-.45f,1,Mathf.SmoothStep(0,1,(q-.25f)/.4f)):
      1-Mathf.SmoothStep(0,1,(q-.65f)/.35f);
     contact+=rotation*asset.Forward*(a.attackTravel*pulse);
     rotation*=Quaternion.Euler(m.AttackAngles*angle);
    }else if(a.attackKind!="custom"&&!(detailed&&a.attackKind=="recoil")){
     contact+=rotation*asset.Forward*(a.attackTravel*pulse*(a.attackKind=="recoil"?-1:1));
     rotation*=Quaternion.Euler(m.AttackAngles*pulse);
    }
   }
  }
  if(pose.State==WeaponState59.Ready)
   rotation*=Quaternion.Euler(m.ReadySway*(float)Math.Sin(clock*.065f));
  float target=pose.Held?1:0;
  // The existing hand reach gets to the resolved mount before the weapon starts moving.
  if(detailed&&declaredStowed.HasValue&&visual.Tick>=0&&visual.Deploy<=0&&target>0&&!visual.RequestedHeld&&!combat)
   visual.GripReadyClock=clock+GripContactBlendTicks;
  visual.RequestedHeld=target>0;
  if(target==0&&visual.Deploy<=0)visual.GripReadyClock=-1;
  if(visual.Tick<0)visual.Deploy=target;
  else if(target==0||clock>=visual.GripReadyClock||combat)visual.Deploy=Mathf.MoveTowards(visual.Deploy,target,
   detailed?(float)Math.Max(0,clock-visual.Clock)/Math.Max(18,a.transitionTicks):Math.Max(0,tick-visual.Tick)/(float)a.transitionTicks);
  // Never launch from a half-drawn storage pose when an instant native attack
  // interrupts a transition. The actual Verb remains authoritative.
  if(combat&&pose.AttackAgeTicks==0)visual.Deploy=1;
  visual.Tick=tick;visual.Clock=clock;pose.DrawProgress=visual.Deploy;
  var main=asset.Grips["main"];
  var heldRoot=Matrix4x4.TRS(contact-rotation*(main.Point*d.scale),rotation,Vector3.one*d.scale);
  var closed=stowed*asset.Parts[d.mainPart].Rest;
  Vector3 start=closed.GetColumn(3);Quaternion startRotation=closed.rotation;
  float blend=visual.Deploy;
  if(a.drawDistance>0){
   // Keep the grip within a reachable lift. Long blades may pass through the sheath.
   float extraction=detailed?Mathf.Min(a.drawDistance,.28f/d.scale):a.drawDistance;
   var opened=closed*Matrix4x4.Translate(m.DrawAxis*extraction);
   if(blend<.55f){
    start=Vector3.Lerp(start,opened.GetColumn(3),Mathf.SmoothStep(0,1,blend/.55f));blend=0;
   }else{start=opened.GetColumn(3);blend=Mathf.SmoothStep(0,1,(blend-.55f)/.45f);}
  }else blend=Mathf.SmoothStep(0,1,blend);
  Vector3 finish=heldRoot.GetColumn(3);Quaternion finishRotation=heldRoot.rotation;
  if(waypoints.Length>0){
   float position=blend*(waypoints.Length+1);
   int segment=Math.Min((int)position,waypoints.Length);blend=position-segment;
   if(detailed)blend=Mathf.SmoothStep(0,1,blend);
   if(segment>0){
    var point=waypoints[segment-1];
    start=point.Contact-point.Rotation*(main.Point*d.scale);startRotation=point.Rotation;
   }
   if(segment<waypoints.Length){
    var point=waypoints[segment];
    finish=point.Contact-point.Rotation*(main.Point*d.scale);finishRotation=point.Rotation;
   }
  }
  var root=Matrix4x4.TRS(Vector3.Lerp(start,finish,blend),Quaternion.Slerp(startRotation,finishRotation,blend),Vector3.one*d.scale);
  pose.RootBodyLocal=root;
  bool visible=shown&&p.CurJob?.def.neverShowWeapon!=true&&!RestUtility.InBed(p)&&p.GetPosture()==PawnPosture.Standing;
  foreach(var part in asset.Parts){
   var v=pose.Parts[part.Key];bool sheath=part.Key==d.sheathPart;
   v.Visible=visible&&(pose.Held||visual.Deploy>0||a.stowedVisible||sheath);
   if(sheath){v.BodyLocal=stowed*part.Value.Rest;continue;}
   // Closed main rest is already included in root; other parts retain their
   // own assembly rest relative to the main component.
   v.BodyLocal=part.Key==d.mainPart?root:root*asset.Parts[d.mainPart].Rest.inverse*part.Value.Rest;
  }
  pose.LeftGrip=visible&&(pose.Held||visual.Deploy>0)?combat?a.combatLeftGrip:d.heldLeftGrip:null;
  pose.RightGrip=visible&&(pose.Held||visual.Deploy>0)?combat?a.combatRightGrip:d.heldRightGrip:null;
  if(visible&&a.drawDistance>0&&visual.Deploy>0&&visual.Deploy<.55f)pose.LeftGrip=a.drawAssistGrip;
  if(a.combatSupportRelease is { } support){
   if(combat)visual.CombatSupportEngaged=visible&&pose.LeftGrip==a.combatLeftGrip;
   else if(!visible||pose.Held||visual.Deploy<=support[0])visual.CombatSupportEngaged=false;
   else if(visual.CombatSupportEngaged)pose.LeftGrip=a.combatLeftGrip;
   if(visual.CombatSupportEngaged)
    pose.LeftGripWeight=GripBlend(support,visual.Deploy);
  }
  if(a.combatPrimaryGripBlend is { } primary&&pose.RightGrip==a.combatRightGrip)
   pose.RightGripWeight=GripBlend(primary,visual.Deploy);
 }
 static void ValidateGripBlend(float[] span,string grip,Asset asset){
  if(span!=null&&(span.Length!=2||!float.IsFinite(span[0])||!float.IsFinite(span[1])||
     span[0]<0||span[0]>=span[1]||span[1]>1||grip==null||!asset.Grips.ContainsKey(grip)))
   throw new InvalidDataException("Invalid weapon hand blend");
 }
 static float GripBlend(float[] span,float deploy)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(span[0],span[1],deploy));
}
