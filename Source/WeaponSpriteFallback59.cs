using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RatkinFacePlaybackTest;

// Optional author override. No entry is needed for ordinary unmapped weapons.
// Contacts use the original centred picture, X right/Y up (drawSize included).
public sealed class WeaponSpriteOverride59 : DefModExtension {
 public bool disabled;public string kind;public bool? twoHands;
 // Read when an eligible projectile launches, for authored models and sprite weapons alike.
 internal static readonly Color DefaultTracerColor=new(1f,.8f,.4f,.72f);
 public Color tracerColor=DefaultTracerColor;
 public Vector2? grip,support,tip;public float? angle;public float thickness=.05f;
}

public static partial class WeaponEquipment59 {
 sealed class SpriteAsset {
  public SpriteWeaponAnalysis59.Result Analysis;public string Kind;
  public Vector2 Size;public float Thickness;public bool TwoHands,Failed;public System.WeakReference<Game> ReportedTo;
 }
 sealed class SpriteClock {
  public Thing Item;public int LastShot=-1,LastCombat=-1,Start=-1;public bool Dirty;
 }
 readonly record struct SpriteKey(ThingDef Def,Texture Texture,Vector2 Size);
 static readonly Dictionary<SpriteKey,Asset> spriteAssets=new();
 static readonly ConditionalWeakTable<Pawn,SpriteClock> spriteClocks=new();
 // API64 exposes registration but no reader for this policy. Bind the same
 // installed Ask method used by WeaponModels; do not reconstruct its rule list.
 static readonly Func<ThingDef,bool?> readSpriteModelPolicy=AccessTools.Method("IsoRim.WeaponRules:Ask") is {} ask
  ?AccessTools.MethodDelegate<Func<ThingDef,bool?>>(ask):null;
 static bool? spriteModelPolicy(ThingDef def)=>readSpriteModelPolicy?.Invoke(def);
 static readonly HashSet<string> registeredWeaponDefs=new(StringComparer.Ordinal);
 static bool GroundEligible(ThingDef def){
  if(def?.IsWeapon!=true||def.destroyOnDrop||def.GetModExtension<WeaponSpriteOverride59>()?.disabled==true)return false;
  if(registeredWeaponDefs.Contains(def.defName))return true;
  // RimWorld also lets a pawn pick up a log or a bottle as an improvised weapon.
  // Preserve their resource form unless their author explicitly provides weapon art.
  if(def.equipmentType!=EquipmentType.Primary||ThingCategoryDefOf.Weapons==null||!def.IsWithinCategory(ThingCategoryDefOf.Weapons))return false;
  if(spriteModelPolicy(def)==true)return false;
  return !ModelLibrary.TryGet(def,out var entry)||entry?.def==null||
   (!((Api.HowBound(def)??"").StartsWith("rule:",StringComparison.Ordinal))&&
    string.Equals(entry.def.modContentPack?.PackageIdPlayerFacing,"Peren.IsoRim17",StringComparison.OrdinalIgnoreCase));
 }
 public static int SpriteBuilds,SpriteReads,SpriteMisses;
 static bool VisualScope(Pawn p)=>Enabled&&Api.Dev.View3DActive&&PlaybackMod.Ready&&PlaybackMod.Enabled
  &&p.Spawned&&PlaybackMod.InScope(p)&&BodyProfile53.IsRace(p.def)
  &&BodyProfile53.Read(p).Shape is "Thin" or "HulkChest" or "FatChest" or "Child";
 static readonly ConditionalWeakTable<Thing,Asset> substitutes=new();
 static readonly Dictionary<ThingDef,string> kinds=new();
 static string VisualKind(ThingDef def){
  if(kinds.TryGetValue(def,out var kind))return kind;
  string tags=(def.defName+" "+string.Join(" ",def.weaponTags??new())).ToLowerInvariant();
  bool Tag(params string[] values)=>values.Any(value=>tags.Contains(value,StringComparison.Ordinal));
  assets.TryGetValue(def.defName,out var authored);
  bool Part(string name)=>authored?.Parts.ContainsKey(name)==true;
  if(Tag("gunlance","gunblade"))kind="gunblade";
  else if(Tag("crossbow","arbalest"))kind="crossbow";
  else if(Tag("throw","grenade","beer"))kind="thrown";
  else if(def.IsRangedWeapon){
   if(Tag("bow"))kind="bow";
   else if(Part("crank")||Tag("crank","gattling","gatling","ratholic"))kind="crank";
   else if(Part("feed")||Tag("heavy","launcher","minigun","cannon","bfr"))kind="heavy";
   else if(Tag("pulse","charge","laser","plasma","energy"))kind="energy";
   else if(Part("barrel_group")||Tag("shotgun","sawedoff"))kind="shotgun";
   else if(Part("external_bolt")||Tag("rifle","carbine","musket","smg"))kind="shoulder";
   else if(Tag("pistol","sidearm","revolver","bolter","handgun")||authored?.Data.heldLeftGrip==null&&authored!=null)kind="sidearm";
   else kind="unclassified-ranged";
  }else if(Tag("knife","dagger","shiv"))kind="knife";
  else if(Tag("spear","lance","halberd","pike","fork"))kind="pole";
  else if(Tag("sword","handed","cleaver"))kind="blade";
  else if(Tag("pickaxe","hatchet","axe"))kind="axe";
  else if(Tag("maul","hammer","mace","club","hockey"))kind="blunt";
  else if(Tag("wand","staff"))kind="staff";
  else kind="melee";
  kinds[def]=kind;return kind;
 }
 static bool CompatibleWeapon(Asset asset,string kind,bool one,bool two){
  var candidate=DefDatabase<ThingDef>.GetNamedSilentFail(asset.Data.defName);
  return candidate!=null&&!equippedFailures.Contains(asset)&&VisualKind(candidate)==kind
   &&(!two||asset.Data.heldLeftGrip!=null)&&(!one||two||asset.Data.heldLeftGrip==null);
 }
 static Asset Substitute(Thing item,bool groundOnly=false){
  if(substitutes.TryGetValue(item,out var cached)&&!equippedFailures.Contains(cached)&&(!groundOnly||groundAssets.ContainsKey(DefDatabase<ThingDef>.GetNamed(cached.Data.defName))))return cached;
  substitutes.Remove(item);
  string kind=VisualKind(item.def);
  var tags=item.def.weaponTags;
  bool one=tags?.Any(t=>t.Contains("OneHand",StringComparison.OrdinalIgnoreCase))==true;
  bool two=tags?.Any(t=>t.Contains("TwoHand",StringComparison.OrdinalIgnoreCase))==true;
  string selected=AssetCompatibility.Pick(item.thingIDNumber,"weapon",item.def.defName,kind+"/"+one+"/"+two+"/"+equippedFailures.Count+(groundOnly?"/ground":""),assets.Keys,id=>{
   return CompatibleWeapon(assets[id],kind,one,two)&&(!groundOnly||groundAssets.ContainsKey(DefDatabase<ThingDef>.GetNamed(id)));
  });
  if(selected==null)return null;var result=assets[selected];substitutes.Add(item,result);return result;
 }
 static Asset ReportSprite(ThingDef def,Asset asset){
  var sprite=asset?.Sprite;
  if(sprite==null||sprite.Failed)return null;
  if(modernEquipped&&Current.Game is {} game){
   if(sprite.ReportedTo!=null&&sprite.ReportedTo.TryGetTarget(out var previous)&&ReferenceEquals(previous,game))return asset;
   if(sprite.ReportedTo==null)sprite.ReportedTo=new System.WeakReference<Game>(game);else sprite.ReportedTo.SetTarget(game);
   AssetCompatibility.Note("weapon",def.defName,"sprite/"+sprite.Kind);
  }
  return asset;
 }
 static bool HasNativeWeaponModel(Thing item){
  bool? policy=spriteModelPolicy(item.def);
  if(policy.HasValue)return policy.Value;
  if(!ModelLibrary.TryGet(item.def,out var entry))return false;
  var graphicModel=GraphicModels.For(item,entry);
  var selected=graphicModel!=null?entry:ModelLibrary.StyledEntry(item)??entry;
  var model=graphicModel?.model??selected.Pick(item);
  return model!=null&&(Api.HowBound(item.def)?.StartsWith("rule:",StringComparison.Ordinal)==true||
   !string.Equals(selected.def.modContentPack?.PackageIdPlayerFacing,"Peren.IsoRim17",StringComparison.OrdinalIgnoreCase));
 }
 static Asset ForWeapon(Pawn pawn,Thing item){
  if(item==null||(pawn!=null&&!VisualScope(pawn)))return null;
  var def=item.def;
  bool primary=ReferenceEquals(pawn?.equipment?.Primary,item);
  // The native tracker owns the legality of an equipped weapon. Map items
  // and other carried objects retain their separate admission rule.
  if(!primary&&!GroundEligible(def))return null;
  var rule=def.GetModExtension<WeaponSpriteOverride59>();
  if(rule?.disabled==true)return null;
  if(assets.TryGetValue(def.defName,out var authored)&&!equippedFailures.Contains(authored))return authored;
  if(primary&&HasNativeWeaponModel(item))return null;
  if(modernEquipped&&Substitute(item) is {} substitute)return substitute;
  if(!primary&&HasNativeWeaponModel(item))return null;
  var graphic=item.Graphic;
  var material=graphic?.MatSingleFor(item);
  if(material?.mainTexture==null||material.mainTexture==BaseContent.BadTex){
   if(primary)AssetCompatibility.Note("weapon sprite: missing source texture",def.defName,null);
   return null;
  }
  var key=new SpriteKey(item.def,material.mainTexture,graphic.drawSize);
  if(spriteAssets.TryGetValue(key,out var known)){
   if(primary&&known==null)AssetCompatibility.Note("weapon sprite: source geometry unavailable",def.defName,null);
   return ReportSprite(def,known);
  }
  const int n=96;SpriteReads++;
  Color32[] pixels;
  try{pixels=Api.ReadSpritePixels(material.mainTexture,n);}
  catch(Exception e) when(e is not OutOfMemoryException){
   spriteAssets[key]=null;SpriteMisses++;
   AssetCompatibility.Fault("weapon sprite source",def.defName,e);
   return null;
  }
  if(pixels==null){
   spriteAssets[key]=null;SpriteMisses++;
   AssetCompatibility.Note("weapon sprite: source pixels unavailable",def.defName,null);
   return null;
  }
  string hints=(def.defName+" "+string.Join(" ",def.weaponTags??new List<string>())).ToLowerInvariant();
  bool ranged=def.IsRangedWeapon,thrown=item.TryGetComp<CompEquippable>()?.AllVerbs.Any(v=>v.GetType().Name.Contains("Throw",StringComparison.OrdinalIgnoreCase))==true;
  string kind=rule?.kind??(thrown?"thrown":ranged?(hints.Contains("bow")?"bow":"gun"):
   hints.Contains("spear")||hints.Contains("lance")||hints.Contains("pike")?"pole":"melee");
  float angle=rule?.angle??def.equippedAngleOffset;
  var a=SpriteWeaponAnalysis59.Analyse(pixels.Select(p=>p.a).ToArray(),n,graphic.drawSize.x,graphic.drawSize.y,angle,kind);
  if(a==null){
   spriteAssets[key]=null;SpriteMisses++;
   AssetCompatibility.Note("weapon sprite: source silhouette unavailable",def.defName,null);
   return null;
  }
  bool two=rule?.twoHands??(!hints.Contains("onehand")&&(hints.Contains("twohand")||kind is "pole" or "bow"||kind=="gun"&&a.Length>.65f));
  var sprite=new SpriteAsset{Analysis=a,Size=graphic.drawSize,Kind=kind,TwoHands=two,Thickness=rule?.thickness??.05f};
  if(!(sprite.Thickness>0&&sprite.Thickness<=.2f)||kind is not ("gun" or "bow" or "thrown" or "pole" or "melee")){
   Log.Warning("[WeaponSpriteFallback59] Invalid override: "+def.defName);spriteAssets[key]=null;return null;
  }
  Vector3 P(SpriteWeaponAnalysis59.Point p)=>new(p.X,p.Y,0);
  Vector3 Override(Vector2? point,SpriteWeaponAnalysis59.Point fallback)=>point is {} v?new(v.x,v.y,0):P(fallback);
  var forward=new Vector3(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad),0);
  var held=Quaternion.Euler(0,-65,0)*Quaternion.FromToRotation(forward,Vector3.right);
  var combat=Quaternion.Euler(0,-90,0)*Quaternion.FromToRotation(forward,Vector3.right);
  var motion=new AnimationData{stowedVisible=true,reloadPart=ranged&&!thrown?"sprite":null,
   combatContact=new[]{.19f,.55f,.37f},combatRotation=new[]{combat.eulerAngles.x,combat.eulerAngles.y,combat.eulerAngles.z},
   combatLeftGrip=two?"support":null,transitionTicks=24,attackKind=kind=="gun"?"recoil":kind=="pole"?"thrust":kind=="bow"?"custom":"swing",
   attackAngles=kind=="gun"?new[]{0f,0f,5f}:kind=="pole"||kind=="bow"?new[]{0f,0f,0f}:new[]{0f,0f,-65f},
   attackTravel=kind=="gun"?.035f:kind=="pole"?.15f:.04f,attackDurationTicks=18,readySway=new[]{0f,1.5f,.8f}};
  var data=new Definition{defName=def.defName,mainPart="sprite",heldRightGrip="main",heldLeftGrip=two?"support":null,scale=.72f,animation=motion};
  var asset=new Asset{Data=data,Sprite=sprite,Forward=forward,HeldRotation=held,HeldContact=new(.19f,.55f,.37f)};
  asset.Parts.Add("sprite",new LoadedPart{Rest=Matrix4x4.identity,Surfaces=Array.Empty<Material>(),Outline=Array.Empty<bool>(),HiddenAttachedSlots=Array.Empty<bool>()});
  float half=sprite.Thickness*.5f;
  var grip=Override(rule?.grip,a.Grip);grip.z=half;
  var support=Override(rule?.support,a.Support);support.z=-half;
  // Thin handles sit within the palm; broad handles retain their measured face.
  asset.Grips.Add("main",new("sprite",grip,Vector3.back,.48f));
  asset.Grips.Add("support",new("sprite",support,Vector3.forward,.48f));
  asset.Sockets.Add("muzzle",new("sprite",Override(rule?.tip,a.Tip),forward));
  asset.Motion=LoadMotion(asset);spriteAssets.Add(key,asset);SpriteBuilds++;return ReportSprite(def,asset);
 }
 sealed class SpriteMount {
  public Asset Asset;public HandPlacement.Result Fit;public Part Body;public Matrix4x4 Stowed;
  public (Vector3 Contact,Quaternion Rotation)[] Path;
 }
 static SpriteMount SpriteMountFor(FigureFrame f,State state){
  var asset=state.Asset;
  var fit=Clothing59.HandPlacementFor(f.Pawn);var body=BodyVariants53.ForPawn(f.Pawn)??HandPoses.BaseBody;
  if(state.SpriteMount is {} cached&&cached.Asset==asset&&ReferenceEquals(cached.Fit,fit)&&cached.Body==body)return cached;
  float back=body.mesh.bounds.min.z;
  if(fit!=null)foreach(var part in fit.Sources)back=Math.Min(back,part.mesh.bounds.min.z);
  var rotation=Quaternion.AngleAxis(-25,Vector3.forward)*Quaternion.FromToRotation(asset.Forward,Vector3.up);
  var centre=asset.Sprite.Analysis.Centre;
  var anchor=new Vector3(0,body.mesh.bounds.center.y+.10f*(fit?.Scale??1),back-.045f-asset.Sprite.Thickness*asset.Data.scale*.5f);
  var stowed=Matrix4x4.TRS(anchor-rotation*(new Vector3(centre.X,centre.Y,0)*asset.Data.scale),rotation,Vector3.one*asset.Data.scale);
  float side=Math.Max(body.mesh.bounds.max.x,fit?.NarrowRight.x??0)+.16f*(fit?.Scale??1);
  var held=SpriteHeldContact(f);var rear=stowed.MultiplyPoint3x4(asset.Grips["main"].Point);rear.x=side;
  return state.SpriteMount=new(){Asset=asset,Fit=fit,Body=body,Stowed=stowed,
   Path=new[]{(rear,rotation),(new Vector3(side,held.y,held.z),asset.HeldRotation)}};
 }
 static Vector3 SpriteHeldContact(FigureFrame f){
  var fit=Clothing59.HandPlacementFor(f.Pawn);
  if(fit==null)return new(.19f,.55f,.37f);
  return new(Math.Max(.16f*fit.Scale,fit.NarrowRight.x),fit.NarrowRight.y+.04f*fit.MotionScale.y,
   Math.Max(fit.WorkFront+.065f*fit.Scale,fit.NarrowRight.z+.04f*fit.Scale));
 }
 static WeaponReloadFrame59 SpriteReload(FigureFrame f,Thing item,Asset asset,WeaponReloadFrame59 driver){
  if(asset.Sprite==null||asset.Motion.Data.reloadPart==null)return driver;
  var pawn=f.Pawn;int tick=Find.TickManager.TicksGame;
  var clock=spriteClocks.GetValue(pawn,static _=>new SpriteClock());
  int shot=item.TryGetComp<CompEquippable>()?.PrimaryVerb?.LastShotTick??-1;
  if(clock.Item!=item){clock.Item=item;clock.LastShot=shot;clock.Dirty=false;clock.Start=-1;clock.LastCombat=tick;}
  if(driver.HasAuthority){clock.Start=-1;clock.Dirty=false;clock.LastShot=shot;return driver;}
  if(shot!=clock.LastShot){clock.Dirty=true;clock.LastShot=shot;clock.LastCombat=tick;}
  bool combat=pawn.IsFighting()||pawn.stances?.curStance is Stance_Busy busy&&MatchesWeapon(busy.verb,item);
  // This fallback is for a quiet interval, not work/wear/haul. These are the
  // actual pawn's idle and movement jobs; no last-drawn-pawn diagnostic state.
  var job=pawn.CurJobDef;
  bool quiet=job==null||job==JobDefOf.Goto||job==JobDefOf.Wait||job==JobDefOf.Wait_MaintainPosture||job==JobDefOf.Wait_Combat;
  bool available=!f.Lying&&!f.Carried&&!f.Dead&&f.BodyShown&&pawn.jobs?.curDriver?.asleep!=true
   &&pawn.carryTracker?.CarriedThing==null&&pawn.CurJob?.def.neverShowWeapon!=true&&quiet;
  if(combat||!available){clock.LastCombat=tick;clock.Start=-1;return driver;}
  if(clock.Dirty&&clock.Start<0&&tick-clock.LastCombat>=90)clock.Start=tick;
  if(clock.Start<0)return driver;
  float progress=(tick-clock.Start)/90f;
  if(progress>=1){clock.Start=-1;clock.Dirty=false;return new("sprite:postcombat",new(WeaponReloadPhase59.Completed,1,"settled"));}
  return new("sprite:postcombat",new(WeaponReloadPhase59.Active,progress,"generic-hand-check"));
 }
 static void AnimateSprite(FigureFrame f,State s){
  if(s.Asset.Sprite==null||s.Pose.ReloadProgress<0)return;
  float pulse=Mathf.Sin(s.Pose.ReloadProgress*Mathf.PI);
  var pose=s.Pose;var main=s.Asset.Grips["main"].Point;var root=pose.Parts["sprite"].BodyLocal;
  root*=Matrix4x4.Translate(main)*Matrix4x4.Rotate(Quaternion.AngleAxis(14*pulse,s.Asset.Forward))*Matrix4x4.Translate(-main);
  pose.Parts["sprite"].BodyLocal=root;pose.RootBodyLocal=root;
  pose.LeftGrip="support";pose.LeftGripBlendTarget="main";pose.LeftGripBlend=.65f*pulse;
 }
 static Bounds SpriteBounds(Asset asset){
  var a=asset.Sprite.Analysis;return new(new((a.Min.X+a.Max.X)/2,(a.Min.Y+a.Max.Y)/2,0),new(a.Max.X-a.Min.X,a.Max.Y-a.Min.Y,asset.Sprite.Thickness));
 }
 static bool DrawSprite(State state,Matrix4x4 trueMatrix){
  var asset=state.Asset;var sprite=asset.Sprite;var mat=state.Item.Graphic?.MatSingleFor(state.Item);
  // DrawSlab consumes drawing space with floor already applied; same transform
  // as the grips, with height squash undone exactly once by the common draw.
  var matrix=Api.DrawnMatrix(Matrix4x4.Scale(new Vector3(1,1/Api.HeightSquash,1))*trueMatrix
   *Matrix4x4.Scale(new Vector3(sprite.Size.x,sprite.Size.y,sprite.Thickness/.05f)));
  bool ok=SpriteSolids.DrawSlab(mat,matrix);sprite.Failed=!ok;return ok;
 }
 public static object SpriteSnapshot(Pawn pawn){
  if(!states.TryGetValue(pawn,out var s)||s.Asset?.Sprite is not {} sprite)return new{fallback=false};
  var a=sprite.Analysis;return new{fallback=true,sprite.Kind,sprite.TwoHands,sprite.Thickness,a.Confidence,
   grip=new[]{a.Grip.X,a.Grip.Y},support=new[]{a.Support.X,a.Support.Y},tip=new[]{a.Tip.X,a.Tip.Y},
   texture=s.Item.Graphic?.MatSingleFor(s.Item)?.mainTexture?.name,SpriteBuilds,SpriteReads,SpriteMisses,defaultStorage="back",
   nativeGraphicsPreserved=true,animation=s.Asset.Motion.Data.attackKind};
 }
}
