using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// Optional projectile appearance for the existing modular weapon renderer.
// Projectile/Verb retain all launch, time, collision, damage and save data.
public static partial class WeaponEquipment59 {
 sealed class ProjectileData {
  public string defName{get;set;}
  public string partId{get;set;}
 }
 sealed class FlightPart {
  public Asset Asset;public Thing Weapon;public Vector3 Scale;
  public int LaunchTick,DrawFrame=-1,Draws;
  public Vector3 LastPoint,LastDirection;public Matrix4x4 LastDrawingMatrix;public Bounds LastBounds;
  public readonly MaterialPropertyBlock Block=new(),Ink=new();
 }
 static readonly ConditionalWeakTable<Projectile,FlightPart> projectileParts=new();
 // A live launch that selected native art keeps that choice. Projectiles read
 // from a save have no launch observation and may still bind on their first draw.
 static readonly ConditionalWeakTable<Projectile,object> nativeLaunches=new();
 static readonly object nativeLaunch=new();
 static readonly AccessTools.FieldRef<Projectile,Thing> projectileEquipment=AccessTools.FieldRefAccess<Projectile,Thing>("equipment");
 static readonly Action<ThingWithComps> projectilePostDraw=AccessTools.MethodDelegate<Action<ThingWithComps>>(AccessTools.Method(typeof(ThingWithComps),"Comps_PostDraw"));
 static int projectileLaunches;
 static void InitProjectiles(Harmony harmony){
  bool arrows=assets.Values.Any(a=>a.Data.projectile!=null);
  if(!arrows&&!CombatMotionEnabled)return;
  if(arrows)InitArrowImpacts(harmony);
  harmony.Patch(AccessTools.Method(typeof(Projectile),nameof(Projectile.Launch),new[]{typeof(Thing),typeof(Vector3),typeof(LocalTargetInfo),typeof(LocalTargetInfo),typeof(ProjectileHitFlags),typeof(bool),typeof(Thing),typeof(ThingDef)}),
   postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(ProjectileLaunched)));
  // IsoRim 62/63 has a card-matrix hook but no mesh replacement hook. This
  // version-pinned adapter replaces only its draw; unsupported shots pass through.
  harmony.Patch(AccessTools.Method(typeof(Projectiles),nameof(Projectiles.DrawAt)),
   prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(ProjectileDrawPrefix)));
 }
 static FlightPart BindProjectile(Projectile projectile,bool atLaunch=false){
  if(nativeLaunches.TryGetValue(projectile,out _))return null;
  if(projectile.Launcher is not Pawn pawn
     ||projectile.EquipmentDef==null||!assets.TryGetValue(projectile.EquipmentDef.defName,out var asset)
     ||asset.Data.projectile is not {} binding||binding.defName!=projectile.def.defName)return null;
  var item=projectileEquipment(projectile);
  // Use the actual weapon instance and a recent drawn scale, including the body
  // profile. Without a measured weapon pose retain IsoRim's native appearance.
  if(!InScope(pawn)||!Api.ViewReady||!TryPresentation(pawn,item,out var shown)||!ReferenceEquals(shown.Asset,asset)||!shown.Held||
     shown.FlightScale is not {} scale){
   if(atLaunch)nativeLaunches.GetValue(projectile,static _=>nativeLaunch);
   return null;
  }
  var flight=new FlightPart{Asset=asset,Weapon=item,LaunchTick=Find.TickManager.TicksGame,Scale=scale};
  projectileParts.Add(projectile,flight);return flight;
 }
 static void ProjectileLaunched(Projectile __instance){
  CombatProjectileFx(__instance);
  if(__instance.Launcher is Pawn shooter){
   var weapon=projectileEquipment(__instance);
   RecordReleaseShot(shooter,weapon);
   CombatShot(shooter,weapon);
  }
  if(projectileParts.TryGetValue(__instance,out _))return;
  var flight=BindProjectile(__instance,atLaunch:true);if(flight==null)return;
  projectileLaunches++;
  // Launch can happen after this frame's pose was cached. Transfer draw ownership
  // now, before either later draw can display the loaded copy again.
  if(__instance.Launcher is Pawn p&&TryPlacedState(p,out var s)&&ReferenceEquals(s.Item,flight.Weapon)&&ReferenceEquals(s.Asset,flight.Asset))
   s.Pose.Parts[flight.Asset.Data.projectile.partId].Visible=false;
 }
 static void UpdateLoadedProjectile(Pawn pawn,State s){
  var binding=s.Asset.Data.projectile;if(binding==null||s.Asset.Data.defName!=s.Item.def.defName)return;
  var verb=s.Item.TryGetComp<CompEquippable>()?.PrimaryVerb;
  // The native saved cooldown controls visual reloading. The last two ticks show
  // the next arrow seated, including the native 13-tick automatic burst interval.
  // No independent ammo counter or wall-clock timer is introduced.
  bool recovering=verb!=null&&verb.LastShotTick>=0&&pawn.stances?.curStance is Stance_Cooldown c&&c.verb==verb&&c.ticksLeft>2;
  s.Pose.Parts[binding.partId].Visible&=!recovering;
 }
 static bool ProjectileDrawPrefix(Projectile p,ref bool __result){
  if(!Enabled||!Api.ViewReady||!PlaybackMod.Enabled||!PlaybackMod.Ready)return true;
  if(!projectileParts.TryGetValue(p,out var flight))flight=BindProjectile(p);
  if(flight==null)return true;
  if(Floors.On&&!Floors.RowMatrix(p.Position.z,out _)){__result=false;return false;}
  var path=Projectiles.PathOf(p,out float flown);if(path==null)return true;
  // The existing sprite path includes half a sprite behind its centre. Our mesh
  // origin is the nock, so use the reported nock muzzle without that sprite offset.
  var nock=Api.DrawnStart(p);
  path.lead=new Vector3(nock.x-path.origin.x,0,nock.z-path.origin.z);
  var point=path.Point(flown);
  var direction=(path.Point(Mathf.Min(1,flown+.001f))-path.Point(Mathf.Max(0,flown-.001f))).normalized;
  // PathOf is already floor remapped. SubmitFigureMesh expects map rows and adds
  // that floor itself: undo precisely this offset before submitting the mesh.
  var row=Floors.On?Floors.RowOffset(p.Position.z):Vector3.zero;
  var part=flight.Asset.Parts[flight.Asset.Data.projectile.partId];
  // Keep the nock at the muzzle at release, then bring the real tip to the
  // native destination by impact rather than overshooting it by one arrow.
  point-=direction*(part.Mesh.mesh.bounds.max.x*flight.Scale.x*flown);
  var matrix=Matrix4x4.TRS(point-row,Quaternion.FromToRotation(Vector3.right,direction),flight.Scale);
  ConfigurePartDrawing(flight.Weapon.DrawColor,flight.Block,flight.Ink);
  // Cache the same submitted mesh bounds and the exact SubmitFigureMesh
  // squash/floor conversion while this draw's floor context is active.
  flight.LastBounds=part.Mesh.mesh.bounds;
  flight.LastDrawingMatrix=Floors.DrawnMatrix(Matrix4x4.Scale(new Vector3(1,1/Api.HeightSquash,1))*matrix);
  DrawPart(part,matrix,flight.Block,flight.Ink);
  projectilePostDraw(p);
  flight.DrawFrame=Time.frameCount;flight.Draws++;flight.LastPoint=point;flight.LastDirection=direction;
  __result=false;return false;
 }
 public static bool TryReviewProjectileDrawingBounds(Projectile p,out Vector3[] points){
  points=Array.Empty<Vector3>();
  if(!Enabled||!Api.ViewReady||!PlaybackMod.Enabled||!PlaybackMod.Ready
    ||!projectileParts.TryGetValue(p,out var flight)||flight.DrawFrame<0||Time.frameCount-flight.DrawFrame>1)return false;
  var bounds=flight.LastBounds;var matrix=flight.LastDrawingMatrix;var corners=new List<Vector3>(8);
  foreach(float x in new[]{bounds.min.x,bounds.max.x})foreach(float y in new[]{bounds.min.y,bounds.max.y})foreach(float z in new[]{bounds.min.z,bounds.max.z})
   corners.Add(matrix.MultiplyPoint3x4(new Vector3(x,y,z)));
  points=corners.ToArray();return true;
 }
 public static object ProjectileSnapshot(Projectile p){
  if(!projectileParts.TryGetValue(p,out var f))return new{active=false,projectile=p.thingIDNumber};
  return new{active=f.DrawFrame==Time.frameCount,projectile=p.thingIDNumber,weapon=f.Weapon.thingIDNumber,def=p.def.defName,
   f.LaunchTick,f.DrawFrame,f.Draws,projectileLaunches,point=new[]{f.LastPoint.x,f.LastPoint.y,f.LastPoint.z},
   direction=new[]{f.LastDirection.x,f.LastDirection.y,f.LastDirection.z},scale=new[]{f.Scale.x,f.Scale.y,f.Scale.z}};
 }
}
