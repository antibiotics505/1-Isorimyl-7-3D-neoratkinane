using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RatkinFacePlaybackTest;

public enum WeaponReloadPhase59 { Idle, Started, Active, Completed, Cancelled }
public readonly record struct WeaponReloadState59(WeaponReloadPhase59 Phase,float Progress=0,
 string Stage=null,Thing Ammo=null,bool UseWeaponVisuals=true);
public readonly record struct WeaponReloadFrame59(string Owner,WeaponReloadState59 State) {
 public bool HasAuthority=>Owner!=null;
 public bool AllowsFallback=>Owner==null;
}

// Read-only authority: an owned Idle still excludes the future fallback.
// Neither movement nor combat overrides an external/native reload driver.
public static class WeaponReloadAnimations59 {
 public delegate WeaponReloadState59? Provider(Pawn pawn,Thing weapon);
 static readonly Dictionary<string,(string Owner,Provider Read)> providers=new();
 sealed class NativeEnd { public Pawn Pawn;public int Tick;public JobCondition Condition; }
 static readonly ConditionalWeakTable<Thing,NativeEnd> nativeEnds=new();
 // A provider may reject a particular instance while serving another copy of
 // the same Def. A freshly deserialized Thing is eligible for a new attempt.
 static readonly ConditionalWeakTable<Thing,object> failedExternalReloads=new();
 static readonly object failedMarker=new();
 public static void Register(string defName,string owner,Provider provider){
  if(string.IsNullOrWhiteSpace(defName)||string.IsNullOrWhiteSpace(owner)||provider==null)
   throw new ArgumentException("Reload registration requires a Def, owner and provider");
  providers.Add(defName,(owner,provider));
 }
 public static WeaponReloadFrame59 Read(Pawn pawn,Thing weapon){
  if(providers.TryGetValue(weapon.def.defName,out var provider)&&!failedExternalReloads.TryGetValue(weapon,out _)){
   try{
    if(provider.Read(pawn,weapon) is {} state){
     if(!float.IsFinite(state.Progress)||state.Progress<0||state.Progress>1)
      throw new ArgumentOutOfRangeException(nameof(state.Progress),state.Progress,"Reload progress must be finite and within 0..1");
     return new(provider.Owner,state);
    }
   }catch(Exception error){
    failedExternalReloads.GetValue(weapon,static _=>failedMarker);
    AssetCompatibility.Fault("weapon asset",weapon.def.defName,error);
   }
  }
  var comp=weapon.TryGetComp<CompEquippableAbilityReloadable>();
  if(comp?.AmmoDef==null)return default;
  const string native="native:JobDriver_Reload";
  if(pawn.jobs?.curDriver is not JobDriver_Reload driver||driver.ended||pawn.CurJob.targetA.Thing!=weapon){
   if(nativeEnds.TryGetValue(weapon,out var end)&&end.Pawn==pawn&&end.Tick==Find.TickManager.TicksGame)
    return new(native,new(end.Condition==JobCondition.Succeeded?WeaponReloadPhase59.Completed:WeaponReloadPhase59.Cancelled,
     Stage:"end:"+end.Condition));
   return new(native,new(WeaponReloadPhase59.Idle));
  }
  var carried=pawn.carryTracker?.CarriedThing;var toil=WorkToolHands.currentToil(driver);
  if(carried==null||carried.def!=comp.AmmoDef||toil?.defaultCompleteMode!=ToilCompleteMode.Delay
   ||toil.defaultDuration!=comp.BaseReloadTicks||toil.defaultDuration<=0)
   return new(native,new(WeaponReloadPhase59.Started,Stage:"collect"));
  return new(native,new(WeaponReloadPhase59.Active,
   Mathf.Clamp01(1f-(float)driver.ticksLeftThisToil/toil.defaultDuration),"load",carried));
 }
 internal static void Init(Harmony harmony)=>harmony.Patch(AccessTools.Method(typeof(JobDriver),nameof(JobDriver.Cleanup)),
  prefix:new HarmonyMethod(typeof(WeaponReloadAnimations59),nameof(NativeCleanup)));
 static void NativeCleanup(JobDriver __instance,JobCondition condition){
  if(__instance is not JobDriver_Reload||__instance.job.targetA.Thing is not {} weapon
   ||weapon.TryGetComp<CompEquippableAbilityReloadable>()==null)return;
  var end=nativeEnds.GetValue(weapon,static _=>new NativeEnd());
  end.Pawn=__instance.pawn;end.Tick=Find.TickManager.TicksGame;end.Condition=condition;
 }
}

// Optional binding to the actual carried ammo; native jobs own all transfers.
public static partial class WeaponEquipment59 {
 static bool ReloadPhase(FigureFrame figure,Thing item,Asset asset,out WeaponReloadFrame59 frame,out float progress,out Thing ammo,WeaponReloadFrame59? authority=null){
  var pawn=figure.Pawn;frame=authority??WeaponReloadAnimations59.Read(pawn,item);frame=SpriteReload(figure,item,asset,frame);progress=-1;ammo=null;
  if(asset.Motion?.Data.reloadPart==null||!frame.State.UseWeaponVisuals||!FrameAllowsReload(figure)||!PawnAllowsReload(pawn))return false;
  if(pawn.carryTracker?.CarriedThing is {} carried&&frame.State.Ammo!=carried)return false;
  if(frame.State.Phase==WeaponReloadPhase59.Active){
   progress=frame.State.Progress;
   if(frame.State.Ammo==pawn.carryTracker?.CarriedThing)ammo=frame.State.Ammo;
  }
  return frame.State.Phase is WeaponReloadPhase59.Started or WeaponReloadPhase59.Active;
 }
 // Reload providers can withdraw authority while both the simulation tick and render frame stand still.
 internal readonly record struct ReloadInput(WeaponReloadFrame59 Authority,Thing Carried,bool Available){
  // Geometry is sampled once per render frame. A later continuous progress value
  // does not withdraw the already resolved grips or the attachment they support.
  internal bool SameAuthority(ReloadInput sample)=>Available==sample.Available&&ReferenceEquals(Carried,sample.Carried)&&
   Authority.Owner==sample.Authority.Owner&&Authority.State.Phase==sample.Authority.State.Phase&&
   Authority.State.UseWeaponVisuals==sample.Authority.State.UseWeaponVisuals&&ReferenceEquals(Authority.State.Ammo,sample.Authority.State.Ammo);
  internal bool SamePose(ReloadInput sample)=>SameAuthority(sample)&&Authority.State.Stage==sample.Authority.State.Stage;
 }
 static bool FrameAllowsReload(FigureFrame figure)=>figure.BodyShown&&!figure.Lying&&!figure.Carried&&!figure.Dead;
 static bool PawnAllowsReload(Pawn pawn)=>pawn.jobs?.curDriver?.asleep!=true&&pawn.CurJob?.def.neverShowWeapon!=true;
 static ReloadInput ObserveReload(Pawn pawn,Thing item)=>new(WeaponReloadAnimations59.Read(pawn,item),
  pawn.carryTracker?.CarriedThing,PawnAllowsReload(pawn));
 static bool ReloadCurrent(Pawn pawn,State s)=>s.Asset?.Motion?.Data.reloadPart==null||s.ObservedReload.SameAuthority(ObserveReload(pawn,s.Item));

 static bool OwnsCarried(State s,Pawn pawn,bool sampled=false)=>s?.Frame==Time.frameCount&&s.Item==pawn.equipment?.Primary
  &&s.Pose.ReloadProgress>=0&&s.Pose.CarriedItem!=null&&s.Pose.CarriedItem==pawn.carryTracker?.CarriedThing
  &&s.Pose.CarriedPart!=null&&s.Pose.Parts[s.Pose.CarriedPart].Visible&&(sampled||ReloadCurrent(pawn,s));
 internal static bool OwnsCarried(FigureFrame figure,Matrix4x4 body)=>
  !figure.Lying&&!figure.Carried&&!figure.Dead&&figure.BodyShown&&figure.Pawn.jobs?.curDriver?.asleep!=true
  &&OwnsCarried(Pose(figure,body),figure.Pawn,sampled:true);
 static void InitReloadVisual(Harmony harmony){
  WeaponReloadAnimations59.Init(harmony);InitLooseAmmo();
  harmony.Patch(AccessTools.Method(typeof(Carried),nameof(Carried.Draw)),
   prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(CarriedPrefix)));
 }
 static bool CarriedPrefix(Pawn carrier,Vector3 hold,float yaw){
  if(InScope(carrier)&&states.TryGetValue(carrier,out var s)
   &&s.TakeoverFrame==Time.frameCount&&OwnsCarried(s,carrier)){
   if(s.DrawFrame!=Time.frameCount){Draw(carrier,s);s.DrawFrame=Time.frameCount;}
   return false;
  }
  var item=carrier.carryTracker?.CarriedThing;
  if(!LooseAmmoGeometry(item,out _))return true;
  CarryWearHands.CarriedAnchor(carrier,ref hold);
  Vector3 native=carrier.DrawPos;bool flip=false;
  if(carrier.jobs?.curDriver?.ModifyCarriedThingDrawPos(ref native,ref flip)==true){
   hold.x=native.x;hold.z=native.z;
   var cell=native.ToIntVec3();var table=carrier.Map!=null&&cell.InBounds(carrier.Map)?cell.GetEdifice(carrier.Map):null;
   if(table!=null&&cell!=carrier.Position)hold.y=Forms.HeightOf(table);
  }
  return !DrawLooseAmmo(item,hold,yaw,1);
 }
}
