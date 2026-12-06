using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// Flat body-local part poses: a detached part keeps its identity and draw owner.
// Author parent/rest transforms are resolved once when the candidate is packaged.
public sealed class WeaponPartPose59 {
 public Matrix4x4 BodyLocal;
 public bool Visible;public int FrameIndex;
 public Matrix4x4 DrawingWorld(Matrix4x4 body)=>body*BodyLocal;
 public void SetDrawingWorld(Matrix4x4 body,Matrix4x4 world)=>BodyLocal=body.inverse*world;
}
public sealed class WeaponPose59 {
 public readonly Dictionary<string,WeaponPartPose59> Parts=new();
 public string LeftGrip,RightGrip;
 public bool Held,Aiming;public string MuzzleSocket="muzzle";
 public WeaponReloadFrame59 Reload;public float ReloadProgress=-1;public Thing CarriedItem;public string CarriedPart;
 public string LeftGripBlendTarget;public float LeftGripBlend;
 internal float LeftGripWeight=1f,RightGripWeight=1f;
 public WeaponState59 State;public string MainPart,SheathPart;public Verb ActiveVerb;public Vector3 AimDirection;
 public Matrix4x4 RootBodyLocal,StowedBodyLocal;
 public string ResolvedStowedMountSlot { get; internal set; }
 public int AttackTick=-1,AttackAgeTicks=-1;public float AttackProgress=-1,WarmupProgress=-1,DrawProgress;
}
public static class WeaponAnimations59 {
 public delegate void Animator(FigureFrame figure,Thing weapon,WeaponPose59 pose);
 static readonly Dictionary<string,Animator> callbacks=new();
 public static void Register(string defName,Animator callback){
  ArgumentException.ThrowIfNullOrWhiteSpace(defName);ArgumentNullException.ThrowIfNull(callback);
  if(!callbacks.TryAdd(defName,callback))throw new ArgumentException("Weapon animator already registered: "+defName,nameof(defName));
 }
 internal static void RegisterBuiltIn(string defName,Animator callback){
  if(!callbacks.TryAdd(defName,callback))AssetCompatibility.Fault("weapon asset",defName,new InvalidOperationException("Animator already registered"));
 }
 internal static bool Apply(FigureFrame f,Thing item,WeaponPose59 pose){
  string id=item.def.defName;
  if(!callbacks.TryGetValue(id,out var callback))return true;
  try{callback(f,item,pose);return true;}
  catch(Exception e) when(e is not OutOfMemoryException){callbacks.Remove(id);AssetCompatibility.Fault("weapon asset",id,e);return false;}
 }
}

// Registered modular weapons; the existing adult Thin pilot scope remains. No equipment permissions, verbs, ammunition,
// attack events, private shader or alternative hand renderer are changed here.
public static partial class WeaponEquipment59 {
 sealed class PartData {
  public string partId{get;set;} public string mesh{get;set;}public string[] frames{get;set;}
  public GarmentSurface59.Definition[] surfaces{get;set;}
  public int[] hiddenAttachedSlots{get;set;}
  public float[] restPosition{get;set;} public float[] restRotation{get;set;}
 }
 sealed class GripData {public string id{get;set;} public string partId{get;set;} public float[] contact{get;set;} public float[] palm{get;set;} public float radiusOffset{get;set;}=1;}
 sealed class SocketData {public string id{get;set;} public string partId{get;set;} public float[] position{get;set;} public float[] axis{get;set;}}
 sealed class Definition {
  public string defName{get;set;} public string mainPart{get;set;} public string sheathPart{get;set;}
  public string heldLeftGrip{get;set;} public string heldRightGrip{get;set;}="main";
  public float scale{get;set;} public float[] heldContact{get;set;} public float[] heldRotation{get;set;}
  public string stowedMountSlot{get;set;}
  public float[] stowedPosition{get;set;} public float[] stowedRotation{get;set;} public float[] forward{get;set;}
  public PartData[] parts{get;set;} public GripData[] grips{get;set;} public SocketData[] sockets{get;set;}
  public ProjectileData projectile{get;set;}
  public Dictionary<string,string> files{get;set;}
  public AnimationData animation{get;set;}
 }
 sealed class LoadedPart {public Part Mesh;public Mesh[] Frames;public Material[] Surfaces;public bool[] Outline,HiddenAttachedSlots;public Matrix4x4 Rest;}
 readonly record struct Contact(string Part,Vector3 Point,Vector3 Palm,float Radius);
 readonly record struct Socket(string Part,Vector3 Point,Vector3 Axis);
 sealed class Asset {
  public Definition Data;public readonly Dictionary<string,LoadedPart> Parts=new();
  public readonly Dictionary<string,Contact> Grips=new();public readonly Dictionary<string,Socket> Sockets=new();
  public Matrix4x4 Stowed;public Vector3 HeldContact,Forward;public Quaternion HeldRotation;public Motion Motion;public SpriteAsset Sprite;
 }
 sealed class State {
  public Thing Item;public Asset Asset;public WeaponPose59 Pose;public Matrix4x4 Body;
  public ReloadInput ObservedReload;public bool ReloadFigureVisible;
  public bool FromInventoryMount,UsesResolvedMount;public int InventoryDrawFrame=-1;
  public int Frame=-1,TakeoverFrame=-1,DrawFrame=-1,ClaimFrame=-1;public Thing LeftOwner,RightOwner;
  public int PartDraws,SurfaceDraws,NativeSuppressions;public StanceVisual Visual=new();public SpriteMount SpriteMount;public RearMountFit RearFit;
  public MaterialPropertyBlock Block=new(),Ink=new();
  public EquipmentPlacement LastPlacement;
  public bool SharedSample,Sampling;
  public State Fork(){
   var copy=(State)MemberwiseClone();
   copy.Block=new();copy.Ink=new();
   copy.SharedSample=true;
   return copy;
  }
 }
 static readonly Dictionary<string,Asset> assets=new();
 static readonly ConditionalWeakTable<Pawn,State> states=new();
 static Material outline;
 public static bool Enabled;
 static Vector3 V(float[] a){
  if(a==null||a.Length!=3||!a.All(float.IsFinite))throw new InvalidDataException("Expected three finite weapon coordinates");
  return new(a[0],a[1],a[2]);
 }
 static Asset LoadRegisteredAsset(string root,string name){
   var asset=new Asset();
   try{
    var d=JsonSerializer.Deserialize<Definition>(File.ReadAllText(Path.Combine(root,name,"weapon.json")));asset.Data=d;
    if(d.defName!=name||!(d.scale>0&&float.IsFinite(d.scale))||d.parts==null||d.parts.Length<1)throw new InvalidDataException("Invalid modular weapon definition");
    foreach(var file in d.files){
     if(Path.IsPathRooted(file.Key)||file.Key.Split('/','\\').Contains(".."))throw new InvalidDataException("Weapon path outside pack");
     using var stream=File.OpenRead(Path.Combine(PlaybackMod.Pack.RootDir,file.Key));
     if(!Convert.ToHexString(SHA256.HashData(stream)).Equals(file.Value,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Weapon hash mismatch: "+file.Key);
    }
    foreach(var p in d.parts){
     if(!d.files.ContainsKey(p.mesh)||p.surfaces==null)throw new InvalidDataException("Unbound weapon asset");
     foreach(var s in p.surfaces)foreach(string path in new[]{s.texture,s.control}.Where(x=>x!=null))
      if(!d.files.ContainsKey("Textures/"+path+".png"))throw new InvalidDataException("Unbound weapon surface: "+path);
     var loaded=new LoadedPart{Mesh=new Part(Path.Combine(PlaybackMod.Pack.RootDir,p.mesh),new MeshInfo{name=name+"/"+p.partId,anchor="body"}),Rest=Matrix4x4.TRS(V(p.restPosition),Quaternion.Euler(V(p.restRotation)),Vector3.one)};
     asset.Parts.Add(p.partId,loaded);
     loaded.Surfaces=GarmentSurface59.Load(p.surfaces,new[]{loaded.Mesh.mesh.subMeshCount});
     if(loaded.Surfaces==null)throw new InvalidDataException("Weapon material load failed");
     loaded.Outline=p.surfaces.Select(s=>s.outline).ToArray();
     loaded.HiddenAttachedSlots=new bool[p.surfaces.Length];
     if(p.hiddenAttachedSlots!=null)foreach(int slot in p.hiddenAttachedSlots){
      if(slot<0||slot>=p.surfaces.Length||loaded.HiddenAttachedSlots[slot])throw new InvalidDataException("Invalid hidden attached surface slot");
      loaded.HiddenAttachedSlots[slot]=true;
     }
     LoadFrames(d,p,loaded,name);
    }
    foreach(var g in d.grips){
     var palm=V(g.palm);if(!asset.Parts.ContainsKey(g.partId)||palm.sqrMagnitude<1e-8f||!float.IsFinite(g.radiusOffset))throw new InvalidDataException("Invalid weapon grip");
     asset.Grips.Add(g.id,new(g.partId,V(g.contact),palm.normalized,g.radiusOffset));
    }
    foreach(var s in d.sockets){
     var axis=V(s.axis);if(!asset.Parts.ContainsKey(s.partId)||axis.sqrMagnitude<1e-8f)throw new InvalidDataException("Invalid weapon socket");
     asset.Sockets.Add(s.id,new(s.partId,V(s.position),axis.normalized));
    }
    if(!asset.Parts.ContainsKey(d.mainPart)||!asset.Grips.ContainsKey("main")||d.sheathPart!=null&&!asset.Parts.ContainsKey(d.sheathPart))throw new InvalidDataException("Missing primary part/contact");
    if(d.heldLeftGrip!=null&&!asset.Grips.ContainsKey(d.heldLeftGrip)||d.heldRightGrip!=null&&!asset.Grips.ContainsKey(d.heldRightGrip))
     throw new InvalidDataException("Unknown default weapon grip");
    asset.HeldContact=V(d.heldContact);asset.HeldRotation=Quaternion.Euler(V(d.heldRotation));asset.Forward=V(d.forward).normalized;
    asset.Stowed=Matrix4x4.TRS(V(d.stowedPosition),Quaternion.Euler(V(d.stowedRotation)),Vector3.one*d.scale);
    if(d.projectile!=null&&(!asset.Parts.ContainsKey(d.projectile.partId)||!asset.Sockets.ContainsKey("muzzle")||DefDatabase<ThingDef>.GetNamedSilentFail(d.projectile.defName)?.projectile==null))
     throw new InvalidDataException("Invalid projectile part/Def/muzzle binding");
    if(d.sheathPart!=null&&d.animation?.transitionTicks==1 && name is ("RK_TwoHanded" or "RK_OneHanded"))d.animation.transitionTicks=name=="RK_TwoHanded"?26:18;
    asset.Motion=LoadMotion(asset);
    return asset;
   }catch{
    foreach(var part in asset.Parts.Values){UnityEngine.Object.Destroy(part.Mesh.mesh);if(part.Frames!=null)foreach(var mesh in part.Frames)if(mesh!=null&&mesh!=part.Mesh.mesh)UnityEngine.Object.Destroy(mesh);if(part.Surfaces!=null)foreach(var m in part.Surfaces)UnityEngine.Object.Destroy(m);}
    throw;
   }
 }
 public static void Init(Harmony harmony){
  if(!PlaybackMod.Preferences.Weapons)return;
  bool equipped=GenCommandLine.CommandLineArgPassed("ratkinweapons59")&&AccessTools.TypeByName("IsoRim.FigureWeapons")?.GetMethod("Draw",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)==null;
  var native=AccessTools.DeclaredMethod(AccessTools.TypeByName("SYS.DrawEquipment_WeaponBackPatch"),"DrawEquipmentAndApparelExtrasPrifix");
  if(equipped&&native==null){Log.Warning("[WeaponEquipment59] Installed SYS prefix unavailable; original equipped weapons retained");equipped=false;}
  string root=Path.Combine(PlaybackMod.Pack.RootDir,"WeaponAssets59");
  string[] names;
  try{
   names=JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(root,"registry.json")))??throw new InvalidDataException("Empty registry");
  }catch(Exception e) when(e is IOException or JsonException or InvalidDataException or UnauthorizedAccessException){
   AssetCompatibility.Fault("weapon asset","registry.json",e);
   names=Directory.Exists(root)?Directory.GetDirectories(root).Where(dir=>File.Exists(Path.Combine(dir,"weapon.json")))
    .Select(Path.GetFileName).OrderBy(id=>id,StringComparer.Ordinal).ToArray():Array.Empty<string>();
  }
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string name in names){
   if(string.IsNullOrWhiteSpace(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or ".."||!seen.Add(name)){
    AssetCompatibility.Fault("weapon asset",name,new InvalidDataException("Invalid or duplicate registry entry"));continue;
   }
   registeredWeaponDefs.Add(name);
   try{assets.Add(name,LoadRegisteredAsset(root,name));}
   catch(Exception e){AssetCompatibility.Fault("weapon asset",name,e);}
  }
  // Sprite fallback also works when no authored weapon package is present.
  outline=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinCharacterSilhouette").Shader);
  foreach(var asset in assets.Values)try{RegisterGroundWeapon(asset);}catch(Exception e){AssetCompatibility.Fault("weapon asset",asset.Data.defName,e);}
  Log.Message("[WeaponGround59] Shared ground mesh registrations: "+string.Join(",",groundAssets.Keys.Select(d=>d.defName)));
  if(!InstallFigurePass(harmony)){
   Log.Warning("[WeaponEquipment59] Native figure draw scope unavailable; keeping host equipment.");
   return;
  }
  if(!equipped){
   if(!InstallEquippedHost())return;
   modernEquipped=true;Enabled=true;
   EquipmentHands.Resolve=Clothing59.ResolveEquipmentHands;
   InitAbilityShots(harmony);
   InitReloadVisual(harmony);
   InitProjectiles(harmony);
   InitCombatCompatibility(harmony);
   InitCombatEffects(harmony);
   // Held/ground sprite fallback uses the host's original art only when no owned
   // compatible model exists. Bind each optional loose-path signature before hooking.
   if(AccessTools.Method(typeof(Forms),nameof(Forms.For),new[]{typeof(Thing)})!=null&&AccessTools.Method(typeof(Carried),nameof(Carried.Draw))!=null)InitSpriteLoose(harmony);
   return;
  }
  EquipmentHands.Resolve=Clothing59.ResolveEquipmentHands;
  InstallLegacySurfaceWitness();
  harmony.Patch(native,prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(NativePrefix)));
  Enabled=true;InitCombatCompatibility(harmony);InitCombatEffects(harmony);InitProjectiles(harmony);InitAbilityShots(harmony);InitReloadVisual(harmony);InitSpriteLoose(harmony);
  Log.Message("[WeaponEquipment59] Candidate loaded: "+string.Join(",",assets.Keys));
 }
 static bool InScope(Pawn p)=>Enabled&&Api.Dev.View3DActive&&PlaybackMod.Ready&&PlaybackMod.Enabled
  &&p.Spawned&&PlaybackMod.InScope(p)&&BodyProfile53.IsRace(p.def)
  &&p.ageTracker.AgeBiologicalYears>=18&&BodyProfile53.Read(p).Shape=="Thin";
 static State Pose(FigureFrame f,Matrix4x4 body){
  var p=f.Pawn;
  if(!VisualScope(p)||(f.Hidden&FigureParts.Body)==0||p.equipment?.Primary is not { } item)return null;

  var asset=ForWeapon(p,item);if(asset==null)return null;
  var s=StateForFigure(p);
  if(s.Sampling)return null;
  bool tracksReload=asset.Motion?.Data.reloadPart!=null;
  var reloadInput=tracksReload?ObserveReload(p,item):default;
  bool reloadFigureVisible=FrameAllowsReload(f);
  if(s.Frame==Time.frameCount&&s.Item==item&&s.Asset==asset&&
     (!tracksReload||s.ObservedReload.SamePose(reloadInput)&&s.ReloadFigureVisible==reloadFigureVisible))return PlaceSample(p,s,body);
  s.Sampling=true;
  try{return SampleFigure(f,body,p,item,asset,s,tracksReload,reloadInput,reloadFigureVisible);}
  catch{s.Frame=-1;throw;}
  finally{s.Sampling=false;}
 }
 static State SampleFigure(FigureFrame f,Matrix4x4 body,Pawn p,Thing item,Asset asset,State s,
  bool tracksReload,ReloadInput reloadInput,bool reloadFigureVisible){
  if(s.SharedSample){
   // Only a divergent nested observation needs writable part poses. A cache
   // hit reads the completed sample without running animation callbacks again.
   s.SharedSample=false;
   if(s.Item==item&&s.Asset==asset){
    s.Pose=new WeaponPose59();s.Visual=s.Visual.Fork();
    foreach(string id in asset.Parts.Keys)s.Pose.Parts.Add(id,new WeaponPartPose59());
   }
  }
  s.ObservedReload=reloadInput;s.ReloadFigureVisible=reloadFigureVisible;
  if(s.Item!=item||s.Asset!=asset){
   s.Item=item;s.Asset=asset;s.Pose=new WeaponPose59();s.Visual=new StanceVisual();
   s.FromInventoryMount=SeenOnInventoryMount(p,item,asset);
   if(s.FromInventoryMount){
    int tick=Find.TickManager.TicksGame;
    s.Visual.Tick=tick;s.Visual.Clock=StanceClock(CombatMotionEnabled,tick);
   }
   foreach(string id in asset.Parts.Keys)s.Pose.Parts.Add(id,new WeaponPartPose59());
  }
  s.Frame=Time.frameCount;s.Body=body;s.TakeoverFrame=-1;s.DrawFrame=-1;s.PartDraws=0;s.SurfaceDraws=0;
  s.ClaimFrame=-1;s.LeftOwner=null;s.RightOwner=null;
  bool available=!p.Dead&&p.CurJob?.def.neverShowWeapon!=true;
  var stance=p.stances?.curStance as Stance_Busy;
  var aimTarget=stance?.focusTarg??LocalTargetInfo.Invalid;int abilityShotTick=-1;
  var activeVerb=asset.Motion==null?stance?.verb:ResolveWeaponVerb(p,item,asset,stance,out aimTarget,out abilityShotTick);
  bool aiming=available&&stance!=null&&!stance.neverAimWeapon&&aimTarget.IsValid&&(asset.Motion==null||activeVerb!=null);
  bool reloading=ReloadPhase(f,item,asset,out var reloadFrame,out float reloadProgress,out var reloadAmmo,tracksReload?reloadInput.Authority:null);
  bool held=SharedInventoryMount.ShouldHold(p,available,reloading,aiming);
  bool sheathed=available&&!held&&!RestUtility.InBed(p)&&p.GetPosture()==PawnPosture.Standing;
  bool shown=f.BodyShown&&!f.Carried&&!f.Dead;
  var pose=s.Pose;pose.Held=held;pose.Aiming=aiming;pose.LeftGrip=shown&&held?asset.Data.heldLeftGrip:null;pose.RightGrip=shown&&held?asset.Data.heldRightGrip:null;
  pose.ActiveVerb=activeVerb;pose.Reload=reloadFrame;pose.ReloadProgress=reloadProgress;pose.CarriedItem=reloadAmmo;pose.CarriedPart=null;pose.LeftGripBlendTarget=null;pose.LeftGripBlend=0;
  pose.LeftGripWeight=pose.RightGripWeight=1f;
  pose.State=aiming?WeaponState59.Combat:held?WeaponState59.Ready:WeaponState59.Normal;pose.AimDirection=Vector3.zero;
  Vector3 heldContact=asset.HeldContact;
  Quaternion rotation=asset.HeldRotation;
  if(aiming&&asset.Motion!=null){heldContact=asset.Motion.CombatContact;rotation=asset.Motion.CombatRotation;}
  if(asset.Sprite!=null)heldContact=SpriteHeldContact(f);
  if(aiming){
   var target=aimTarget.HasThing?aimTarget.Thing.DrawPos:aimTarget.Cell.ToVector3Shifted();
   var delta=Api.DrawnDelta(p.DrawPos,target);
   float yaw=activeVerb?.AimAngleOverride??delta.AngleFlat();
   float pitch=Api.AimPitch(p,heldContact.y*f.Size*BodyProfile53.Relative(p));
   if(abilityShotTick>=0&&!stance.focusTarg.IsValid)pitch=s.Visual.AimPitch;else s.Visual.AimPitch=pitch;
   var world=Quaternion.AngleAxis(yaw,Vector3.up)*Quaternion.AngleAxis(-pitch,Vector3.right)*Vector3.forward;
   var trueBody=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;
   var direction=trueBody.inverse.MultiplyVector(world).normalized;
   pose.AimDirection=direction;
   rotation=asset.Motion==null?Quaternion.FromToRotation(asset.Forward,direction):activeVerb.verbProps.IsMeleeAttack?
    Quaternion.AngleAxis(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,Vector3.up)*rotation:
    Quaternion.FromToRotation(rotation*asset.Forward,direction)*rotation;
  }
  var main=asset.Grips["main"];
  var heldRoot=SharedInventoryMount.GripMatrix(heldContact,main.Point,rotation,asset.Data.scale);
  var layout=SharedInventoryMount.HasStored(p)||Clothing59.StowedApparel(p).Length!=0||s.FromInventoryMount||
   DeclaredSlot(item,asset)!=null?CarriedLayoutFor(f,s):null;
  var declaredStowed=layout?.PrimaryLocal;
  s.UsesResolvedMount=declaredStowed.HasValue;
  var resolvedSlot=layout?.PrimarySlot;
  var stowedBase=declaredStowed??asset.Stowed;

  pose.StowedBodyLocal=stowedBase;
  foreach(var part in asset.Parts){
   var v=pose.Parts[part.Key];v.FrameIndex=0;
   bool isSheath=part.Key==asset.Data.sheathPart;
   v.Visible=shown&&(isSheath?(held||sheathed):held||sheathed&&asset.Data.sheathPart!=null);
   v.BodyLocal=held&&!isSheath?heldRoot*part.Value.Rest:stowedBase*part.Value.Rest;
  }
  // Main rest offset belongs to the closed assembly only; its held origin is the grip.
  if(held)pose.Parts[asset.Data.mainPart].BodyLocal=heldRoot;
  pose.MuzzleSocket="muzzle";
  ApplyStances(f,s,shown,heldContact,rotation,abilityShotTick,declaredStowed);
  if(shown){AnimateSprite(f,s);if(asset.Data.defName==item.def.defName&&asset.Sprite==null){if(!WeaponAnimations59.Apply(f,item,pose)){
    // Restore this item only. A foreign callback may already have altered its parts.
    pose.Parts.Clear();foreach(var pair in asset.Parts)pose.Parts[pair.Key]=new WeaponPartPose59{
     Visible=held||sheathed&&(pair.Key==asset.Data.sheathPart||asset.Data.sheathPart==null),
     BodyLocal=(held&&(!declaredStowed.HasValue||pair.Key!=asset.Data.sheathPart)?heldRoot:stowedBase)*pair.Value.Rest};
    pose.Held=held;pose.Aiming=aiming;pose.CarriedItem=reloadAmmo;pose.CarriedPart=null;pose.MuzzleSocket="muzzle";
    pose.LeftGrip=held?asset.Data.heldLeftGrip:null;pose.RightGrip=held?asset.Data.heldRightGrip:null;
    pose.LeftGripBlendTarget=null;pose.LeftGripBlend=0;
    ApplyStances(f,s,shown,heldContact,rotation,abilityShotTick,declaredStowed);
   }ApplyRangedAction(f,s);}}
  pose.ResolvedStowedMountSlot=(sheathed||available&&asset.Data.sheathPart!=null)&&
   (asset.Data.sheathPart!=null||pose.DrawProgress<=0)?resolvedSlot:null;
  CombatWeaponPose(f,s,s.UsesResolvedMount);
  UpdateLoadedProjectile(p,s);
  return PlaceSample(p,s,body);
 }
 // Native callbacks following this figure must earn their own submission.
 internal static void ObserveTakenOverFigure(FigureFrame f,bool replacedBody,Matrix4x4 body){
  if(InFigurePass(f.Pawn)){figurePass.Owner=null;figurePass.Item=null;figurePass.Drawn=false;}

  if(!replacedBody)return;
  var s=Pose(f,body);
  SharedInventoryMount.Draw(f,body);
  if(s!=null&&InFigurePass(f.Pawn)){
   figurePass.Owner=s;figurePass.Sample=s;figurePass.Item=s.Item;
  }
 }
 static EquipmentGrip? Grip(State s,EquipmentPlacement placed,string id,float radius){
  if(id==null)return null;
  var g=s.Asset.Grips[id];var part=s.Pose.Parts[g.Part];if(!part.Visible)return null;
  var palm=part.BodyLocal.MultiplyVector(g.Palm).normalized;
  // Contact is scaled with the weapon; the already-measured body-local hand radius is not.
  var centre=part.BodyLocal.MultiplyPoint3x4(g.Point)-palm*(radius*g.Radius);
  var root=placed.Root(s,g.Part);
  return new EquipmentGrip(root.MultiplyPoint3x4(centre),root.MultiplyVector(palm).normalized);
 }
 internal static EquipmentGrips Resolve(FigureFrame f,Matrix4x4 body){
  var s=Pose(f,body);if(s==null)return default;
  float radius=Clothing59.HandPlacementFor(f.Pawn)?.Radius??HandPoses.RadiusFor(BodyVariants53.ForPawn(f.Pawn)??HandPoses.BaseBody);
  var placed=PlacementFor(f.Pawn,s);
  var left=Grip(s,placed,s.Pose.LeftGrip,radius);
  if(s.Pose.LeftGripBlendTarget!=null&&left is { } from&&Grip(s,placed,s.Pose.LeftGripBlendTarget,radius) is { } to)
   left=new EquipmentGrip(Vector3.Lerp(from.Position,to.Position,s.Pose.LeftGripBlend),Vector3.Slerp(from.PalmDirection,to.PalmDirection,s.Pose.LeftGripBlend));
  return new EquipmentGrips(s.Item,left,Grip(s,placed,s.Pose.RightGrip,radius));
 }
 internal static (float Left,float Right) GripWeights(Pawn pawn){
  if(!TryPlacedState(pawn,out var s)||s.Item==null||s.ClaimFrame!=Time.frameCount||!ReloadCurrent(pawn,s))return (1f,1f);
  return (s.LeftOwner==s.Item?s.Pose.LeftGripWeight:1f,s.RightOwner==s.Item?s.Pose.RightGripWeight:1f);
 }
 internal static EquipmentGrips Merge(FigureFrame f,EquipmentGrips apparel,EquipmentGrips weapon){
  if(!Enabled)return apparel;
  // Existing shield/flag has first claim on the left; the primary weapon on the right.
  var left=apparel.Left??weapon.Left;var right=weapon.Right??apparel.Right;
  var s=StateForFigure(f.Pawn);s.ClaimFrame=Time.frameCount;
  s.LeftOwner=apparel.Left.HasValue?apparel.Item:weapon.Left.HasValue?weapon.Item:null;
  s.RightOwner=weapon.Right.HasValue?weapon.Item:apparel.Right.HasValue?apparel.Item:null;
  return new EquipmentGrips(s.RightOwner??s.LeftOwner,left,right);
 }
 static EquipmentVisualPart SubmitFigureParts(Pawn pawn,State s){
  if(figurePass.Drawn)return figurePass.Parts;
  figurePass.Drawn=true;
  figurePass.Parts=EquipmentVisualPart.None;
  try{
   figurePass.Parts=Draw(pawn,s,requireWitness:true);
   if(figurePass.Parts!=EquipmentVisualPart.None)s.DrawFrame=Time.frameCount;
  }catch(Exception e){AssetCompatibility.Fault("weapon draw",s.Asset.Data.defName,e);}
  return figurePass.Parts;
 }
 static bool NativePrefix(Pawn pawn,ref bool __result){
  // This is a prefix of SYS's bool prefix, not a prefix of the game's original.
  // Returning false below must leave SYS's upstream suppression result false too.
  if(!FigureWeapons.Capturing||!VisualScope(pawn)||FigureOwner(pawn) is not {} s||!ReloadCurrent(pawn,s))return true;
  var parts=SubmitFigureParts(pawn,s);
  var required=EquipmentVisualPart.None;
  if(!s.Pose.Parts.TryGetValue(s.Asset.Data.mainPart,out var main))return true;
  if(main.Visible)required|=EquipmentVisualPart.Main;
  if(s.Asset.Data.sheathPart is {} sheath){
   if(!s.Pose.Parts.TryGetValue(sheath,out var cover))return true;
   if(cover.Visible)required|=EquipmentVisualPart.Sheath;
  }
  if(required==EquipmentVisualPart.None||(parts&required)!=required)return true;
  if(pawn.apparel!=null)foreach(var apparel in pawn.apparel.WornApparel)apparel.DrawWornExtras();
  s.NativeSuppressions++;__result=false;return false;
 }
 static void ConfigurePartDrawing(Color colour,MaterialPropertyBlock block,MaterialPropertyBlock ink){
  float width=Mathf.Clamp(2*Find.CameraDriver.RootSize/Math.Max(1,Screen.height)*PlaybackMod.HairOutlinePixels,.0023f,PlaybackMod.HairOutlineMaxWidth)*PlaybackMod.OutlineScale;
  outline.SetFloat("_Width",width);outline.SetFloat("_DepthPush",Mathf.Clamp(width*12,.03f,.18f));
  block.SetVector("_HairTone",new Vector4(colour.r,colour.g,colour.b,1));block.SetVector("_Elastic52",Vector4.zero);
  ink.SetColor("_Color",Clothing59.OutlineColour(colour));ink.SetVector("_Elastic52",Vector4.zero);
 }
 static int DrawPart(LoadedPart p,Matrix4x4 matrix,MaterialPropertyBlock block,MaterialPropertyBlock ink,int frameIndex=0,bool attached=false,bool requireWitness=false){
  if(requireWitness&&!surfaceWitnessReady)return 0;
  var mesh=FrameMesh(p,frameIndex);int drawn=0;
  for(int i=0;i<p.Surfaces.Length;i++){
   if(attached&&p.HiddenAttachedSlots[i])continue;
   if(PlaybackMod.ShowCharacterOutline&&p.Outline[i])Api.SubmitFigureMesh(mesh,outline,matrix,ink,FigureMeshFlags.Outline,i);
   if(requireWitness){
    if(SubmitEquippedSurface(mesh,p.Surfaces[i],matrix,block,i))drawn++;
   }else{
    Api.SubmitFigureMesh(mesh,p.Surfaces[i],matrix,block,FigureMeshFlags.LightPass,i);
    drawn++;
   }
  }
  return drawn;
 }
 static EquipmentVisualPart Draw(Pawn pawn,State s,bool requireWitness=false){
  var submitted=EquipmentVisualPart.None;
  var shown=BeginPresentation(pawn,s);
  UpdateLoadedProjectile(pawn,s);
  ConfigurePartDrawing(s.Item.DrawColor,s.Block,s.Ink);
  // Body is drawn space, before floor remapping. Undo only height squash here;
  // SubmitFigureMesh applies it and the actual floor exactly once.
  var drawing=PlacementFor(pawn,s);
  var placed=drawing.Physical();
  foreach(var part in s.Asset.Parts){
   var pose=s.Pose.Parts[part.Key];if(!pose.Visible)continue;s.PartDraws++;
   var matrix=placed.Root(s,part.Key)*pose.BodyLocal;var p=part.Value;
   int count=s.Asset.Sprite!=null?(DrawSprite(s,matrix)?2:0):DrawPart(p,matrix,s.Block,s.Ink,pose.FrameIndex,attached:true,requireWitness:requireWitness);
   s.SurfaceDraws+=count;
   if(count==0||requireWitness&&s.Asset.Sprite==null&&count<p.HiddenAttachedSlots.Length&&count!=p.HiddenAttachedSlots.Count(hidden=>!hidden))continue;
   if(part.Key==s.Pose.CarriedPart)submitted|=EquipmentVisualPart.Carried;
   RecordPresentedPart(shown,part.Key,drawing.Root(s,part.Key)*pose.BodyLocal,matrix);
   if(part.Key==s.Asset.Data.mainPart)submitted|=EquipmentVisualPart.Main;
   if(part.Key==s.Asset.Data.sheathPart)submitted|=EquipmentVisualPart.Sheath;
  }
  bool main=(submitted&EquipmentVisualPart.Main)!=0;
  if(main)DrawCombatEffects(pawn,s,placed,shown);
  if(main&&shown.Held&&shown.HasMuzzle){
   var socket=s.Asset.Sockets[shown.Muzzle];
   var m=placed.Root(s,socket.Part)*s.Pose.Parts[socket.Part].BodyLocal;
   Api.ReportMuzzle(pawn,s.Item,m.MultiplyPoint3x4(socket.Point),m.MultiplyPoint3x4(socket.Point-socket.Axis*.1f));
  }
  FinishPresentation(pawn,shown,main);
  return submitted;
 }
 public static bool TrySocketDrawingWorld(Pawn pawn,Thing item,string id,out Vector3 point,out Vector3 axis){
  point=axis=default;
  if(!InFigurePass(pawn)||figurePass.PresentationAttempted){
   if(!TryPresentation(pawn,item,out var shown)||shown.Frame!=Time.frameCount||
      !shown.Asset.Sockets.TryGetValue(id,out var bound)||!shown.Parts.TryGetValue(bound.Part,out var part))return false;
   point=part.MultiplyPoint3x4(bound.Point);axis=part.MultiplyVector(bound.Axis).normalized;return true;
  }
  if(!VisualScope(pawn)||item!=pawn.equipment?.Primary||!TryPlacedState(pawn,out var s)||s.Frame!=Time.frameCount||s.Item!=item||!ReloadCurrent(pawn,s)||!s.Asset.Sockets.TryGetValue(id,out var socket)||!s.Pose.Parts[socket.Part].Visible)return false;
  var m=PlacementFor(pawn,s).Root(s,socket.Part)*s.Pose.Parts[socket.Part].BodyLocal;point=m.MultiplyPoint3x4(socket.Point);axis=m.MultiplyVector(socket.Axis).normalized;return true;
 }
 public static bool TryReviewDrawingBounds(Pawn pawn,out Vector3[] points){
  points=Array.Empty<Vector3>();
  if(!VisualScope(pawn)||!TryPlacedState(pawn,out var s)||Time.frameCount-s.Frame>1||s.Item!=pawn.equipment?.Primary||!ReloadCurrent(pawn,s))return false;
  var corners=new List<Vector3>();
  foreach(var part in s.Asset.Parts){
   var pose=s.Pose.Parts[part.Key];if(!pose.Visible)continue;
   var bounds=s.Asset.Sprite==null?FrameMesh(part.Value,pose.FrameIndex).bounds:SpriteBounds(s.Asset);var matrix=PlacementFor(pawn,s).Root(s,part.Key)*pose.BodyLocal;
   foreach(float x in new[]{bounds.min.x,bounds.max.x})foreach(float y in new[]{bounds.min.y,bounds.max.y})foreach(float z in new[]{bounds.min.z,bounds.max.z})corners.Add(matrix.MultiplyPoint3x4(new Vector3(x,y,z)));
  }
  points=corners.ToArray();return true;
 }
 internal static bool TryReadPopupWeapon(Pawn pawn,out bool held,out bool reloading) {
  held=false;reloading=false;
  if(!states.TryGetValue(pawn,out var state) || state.Item!=pawn.equipment?.Primary ||
     state.Asset==null || state.Pose==null || Time.frameCount-state.Frame is <0 or >1 || !ReloadCurrent(pawn,state))return false;
  held=state.Pose.Held;reloading=state.Pose.ReloadProgress>=0;
  return true;
 }
 public static object Snapshot(Pawn pawn){
  if(!states.TryGetValue(pawn,out var s)||s.Asset==null||s.Pose==null)return new{active=false};
  bool active=VisualScope(pawn)&&s.Frame==Time.frameCount&&s.Item==pawn.equipment?.Primary&&ReloadCurrent(pawn,s);
  bool claims=active&&s.ClaimFrame==Time.frameCount&&(pawn.carryTracker?.CarriedThing==null||OwnsCarried(s,pawn))&&pawn.jobs?.curDriver?.asleep!=true;
  return new{active,reloadOwner=s.Pose?.Reload.Owner,reloadPhase=s.Pose?.Reload.State.Phase.ToString(),reloadStage=s.Pose?.Reload.State.Stage,reloadAllowsFallback=s.Pose?.Reload.AllowsFallback,reloadProgress=s.Pose?.ReloadProgress,carriedItem=s.Pose?.CarriedItem?.thingIDNumber,carriedPart=s.Pose?.CarriedPart,frame=s.Frame,frameAge=Time.frameCount-s.Frame,drawFrame=s.DrawFrame,claimFrame=s.ClaimFrame,item=s.Item?.thingIDNumber,held=s.Pose?.Held,aiming=s.Pose?.Aiming,stance=s.Pose?.State.ToString(),attackTick=s.Pose?.AttackTick,attackAge=s.Pose?.AttackAgeTicks,attackProgress=s.Pose?.AttackProgress,drawProgress=s.Pose?.DrawProgress,takenOver=s.TakeoverFrame==Time.frameCount,
   lastLeftOwner=s.LeftOwner?.thingIDNumber,lastRightOwner=s.RightOwner?.thingIDNumber,
   leftOwner=claims?s.LeftOwner?.thingIDNumber:null,rightOwner=claims?s.RightOwner?.thingIDNumber:null,s.PartDraws,s.SurfaceDraws,s.NativeSuppressions,loadedProjectile=s.Asset.Data.projectile is {} binding?(bool?)s.Pose.Parts[binding.partId].Visible:null};
 }
}
