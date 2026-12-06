using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 const string EquippedOwner="rimmod.ratkin.equipped.authored";
 static bool modernEquipped;
 [ThreadStatic] static EquippedCapture equipped;
 [ThreadStatic] static long captureNumber;
 static bool surfaceWitnessReady;
 static readonly HashSet<Asset> equippedFailures=new();
 readonly record struct EquippedCapture(Pawn Pawn,bool Measure,long Number,EquipmentSubmissionReceipt Receipt,long Figure,NativeAimCapture Recovered=default,Material RecoveredMaterial=null);

 // Adopt the host which actually exposes the verified equipment-capture route.
 // Unsupported/overridden routes do not replace native equipment.
 static bool InstallEquippedHost(){
  var h=new Harmony(EquippedOwner);
  MethodInfo draw=null,aim=null,sheath=null,sysAim=null,submitOwn=null,sceneDraw=null;
  try{
   var type=typeof(Api).Assembly.GetType("IsoRim.FigureWeapons",true);
   draw=AccessTools.DeclaredMethod(type,"Draw",new[]{typeof(Pawn),typeof(bool),typeof(Vector3),typeof(Vector3),typeof(float),typeof(Matrix4x4),typeof(float),typeof(float),typeof(float),typeof(bool)});
   var drawParams=draw?.GetParameters();
   var equipment=AccessTools.DeclaredMethod(typeof(PawnRenderUtility),"DrawEquipmentAndApparelExtras",new[]{typeof(Pawn),typeof(Vector3),typeof(Rot4),typeof(PawnRenderFlags)});
   aim=AccessTools.DeclaredMethod(typeof(PawnRenderUtility),"DrawEquipmentAiming",new[]{typeof(Thing),typeof(Vector3),typeof(float)});
   var carried=AccessTools.DeclaredMethod(typeof(PawnRenderUtility),"DrawCarriedWeapon",new[]{typeof(ThingWithComps),typeof(Vector3),typeof(Rot4),typeof(float)});
   if(draw?.ReturnType!=typeof(void)||drawParams[9].Name!="measure"||equipment?.ReturnType!=typeof(void)||
      aim?.ReturnType!=typeof(void)||carried?.ReturnType!=typeof(void)||
      PatchProcessor.GetOriginalInstructions(draw).Count(i=>i.Calls(equipment))!=1||
      !PatchProcessor.GetOriginalInstructions(equipment).Any(i=>i.Calls(aim))||
      !PatchProcessor.GetOriginalInstructions(equipment).Any(i=>i.Calls(carried))||
      !PatchProcessor.GetOriginalInstructions(carried).Any(i=>i.Calls(aim)))return false;
   // An active SYS override can draw a sheath directly, bypassing the verified
   // native aim seam. Keep native on that host rather than drawing two meshes.
   if(Harmony.GetPatchInfo(equipment)?.Prefixes.Any(p=>p.PatchMethod.DeclaringType?.FullName=="SYS.DrawEquipment_WeaponBackPatch")==true)return false;
   var sys=AccessTools.TypeByName("SYS.DrawEquipment_WeaponBackPatch");
   if(sys!=null){
    sheath=AccessTools.DeclaredMethod(sys,"DrawSheath",new[]{typeof(Pawn),typeof(Thing),typeof(Vector3),typeof(float),typeof(Graphic)});
    // SYS also has a direct 2D aim path that bypasses PawnRenderUtility.
    var direct=AccessTools.DeclaredMethod(sys,"DrawEquipmentAiming",new[]{typeof(Thing),typeof(Vector3),typeof(float),typeof(bool)});
    if(direct?.ReturnType==typeof(void)&&PatchProcessor.GetOriginalInstructions(direct).Any(i=>
       i.operand is MethodInfo m&&m.DeclaringType==typeof(Graphics)&&m.Name=="DrawMesh"))
     sysAim=direct;
    if(sheath?.ReturnType!=typeof(void)||!PatchProcessor.GetOriginalInstructions(sheath).Any(i=>i.operand is MethodInfo m&&m.DeclaringType==typeof(Graphics)&&m.Name=="DrawMesh"))return false;
   }
   if(!InstallSurfaceWitness(h,out submitOwn,out sceneDraw))return false;
   var scope=typeof(WeaponEquipment59);
   if(sheath!=null)h.Patch(sheath,prefix:new HarmonyMethod(scope,nameof(EquippedSheath)));
   h.Patch(draw,prefix:new HarmonyMethod(scope,nameof(EquippedEnter)),postfix:new HarmonyMethod(scope,nameof(EquippedRest)),finalizer:new HarmonyMethod(scope,nameof(EquippedExit)));
   h.Patch(aim,prefix:new HarmonyMethod(scope,nameof(EquippedAim)));
   if(sysAim!=null)h.Patch(sysAim,prefix:new HarmonyMethod(scope,nameof(EquippedAim)));
   InstallNativeAimBridge(h,type,aim);
   InstallNativeGripBridge(h,type);
   Log.Message("[WeaponEquipment59] Verified authored equipped/stow capture installed.");
   return true;
  }catch(Exception e){
   if(sheath!=null)h.Unpatch(sheath,HarmonyPatchType.All,EquippedOwner);
   if(draw!=null)h.Unpatch(draw,HarmonyPatchType.All,EquippedOwner);
   if(aim!=null)h.Unpatch(aim,HarmonyPatchType.All,EquippedOwner);
   if(sysAim!=null)h.Unpatch(sysAim,HarmonyPatchType.All,EquippedOwner);
   RemoveSurfaceWitness(h,submitOwn,sceneDraw);
   Log.Warning("[WeaponEquipment59] Keeping native equipment: "+e.GetBaseException().Message);return false;
  }
 }
 // Adopt only the renderer's stock equipment plane during a native aim
 // transaction. A replacement prefix may submit it directly instead of
 // passing through FigureWeapons' sprite capture.
 readonly record struct NativeAimCapture(Pawn Pawn,Thing Item,int Frame,long Figure);
 [ThreadStatic] static NativeAimCapture nativeAim;
 static AccessTools.FieldRef<Thing> nativeCaptureItem;
 static AccessTools.FieldRef<bool> nativeCaptureOwn;
 static Action<Mesh,Matrix4x4,Material,int> captureNativeAim;

 static void InstallNativeAimBridge(Harmony harmony,Type figures,MethodInfo aim){
  var core=AccessTools.DeclaredMethod(typeof(Graphics),"DrawMeshCore",new[]{typeof(Mesh),typeof(Matrix4x4),
   typeof(Material),typeof(int),typeof(int),typeof(MaterialPropertyBlock),typeof(int)});
  var capture=AccessTools.DeclaredMethod(figures,"DrawOrCatchWeapon",new[]{typeof(Mesh),typeof(Matrix4x4),typeof(Material),typeof(int)});
  var item=AccessTools.DeclaredField(figures,"drawingWeapon");
  var own=AccessTools.DeclaredField(figures,"catchingOwn");
  if(core?.ReturnType!=typeof(void)||capture?.ReturnType!=typeof(void)||item?.FieldType!=typeof(Thing)||own?.FieldType!=typeof(bool)
     ||!item.IsStatic||!own.IsStatic)return;
  try{
   nativeCaptureItem=AccessTools.StaticFieldRefAccess<Thing>(item);
   nativeCaptureOwn=AccessTools.StaticFieldRefAccess<bool>(own);
   captureNativeAim=capture.CreateDelegate<Action<Mesh,Matrix4x4,Material,int>>();
   var scope=typeof(WeaponEquipment59);
   harmony.Patch(aim,prefix:new HarmonyMethod(scope,nameof(NativeAimBegin)){priority=Priority.First},
    finalizer:new HarmonyMethod(scope,nameof(NativeAimEnd)));
   harmony.Patch(core,prefix:new HarmonyMethod(scope,nameof(OwnNativeAimPlane)));
  }catch(Exception e){
   harmony.Unpatch(aim,AccessTools.DeclaredMethod(typeof(WeaponEquipment59),nameof(NativeAimBegin)));
   harmony.Unpatch(aim,AccessTools.DeclaredMethod(typeof(WeaponEquipment59),nameof(NativeAimEnd)));
   harmony.Unpatch(core,HarmonyPatchType.All,EquippedOwner);
   Log.Warning("[WeaponEquipment59] Native aim capture bridge unavailable: "+e.GetBaseException().Message);
  }
 }
 static void NativeAimBegin(Thing __0,out NativeAimCapture __state){
  __state=nativeAim;
  var pawn=equipped.Pawn;
  nativeAim=pawn!=null&&__0!=null&&!__0.Spawned&&ReferenceEquals(pawn.equipment?.Primary,__0)&&
   FigureWeapons.Capturing&&!equipped.Measure?new(pawn,__0,Time.frameCount,equipped.Number):default;
 }
 static void NativeAimEnd(NativeAimCapture __state){nativeAim=__state;}

 static bool OwnNativeAimPlane(Mesh __0,Matrix4x4 __1,Material __2,int __3,int __4,MaterialPropertyBlock __5){
  var aim=nativeAim;
  if(aim.Item==null||!FigureWeapons.Capturing||aim.Frame!=Time.frameCount||aim.Figure!=equipped.Number||
     !InFigurePass(aim.Pawn)||equipped.Figure!=figurePass.Number||!ReferenceEquals(aim.Pawn,equipped.Pawn)||!ReferenceEquals(aim.Item,aim.Pawn.equipment?.Primary)||
     aim.Item.Spawned||!VisualScope(aim.Pawn)||__4!=0||__5!=null||
     (!ReferenceEquals(__0,MeshPool.plane10)&&!ReferenceEquals(__0,MeshPool.plane10Flip))||
     __2==null||!ReferenceEquals(__2,aim.Item.Graphic?.MatSingleFor(aim.Item)))return true;
  if(EquippedState(aim.Pawn) is {} s&&EquippedSubmit(aim.Pawn,s).Owns(aim.Item,aim.Frame,aim.Figure,EquipmentVisualPart.Main)){
   s.NativeSuppressions++;return false;
  }
  var previousItem=nativeCaptureItem();
  var previousOwn=nativeCaptureOwn();
  nativeCaptureItem()=aim.Item;
  try{captureNativeAim(__0,__1,__2,__3);equipped=equipped with {Recovered=aim,RecoveredMaterial=__2};}
  finally{nativeCaptureItem()=previousItem;nativeCaptureOwn()=previousOwn;}
  return false;
 }

 // Keep the main-hand centre inside this native pawn draw, in the draw
 // space of its final slab matrix.
 static MethodInfo nativeSlabDraw;
 static FieldInfo nativeCaughtWeapon;
 static Func<Material,Matrix4x4,bool> drawNativeSlab;
 static readonly Dictionary<SpriteKey,Vector2?> nativeGrips=new();

 internal static void ObserveDrawnRightHand(Pawn pawn,Vector3 centre){
  if(InFigurePass(pawn))figurePass.RightPalm=centre;
 }

 static void InstallNativeGripBridge(Harmony harmony,Type figures){
  var piece=AccessTools.Inner(figures,"Caught");
  if(piece==null)return;
  var draw=AccessTools.DeclaredMethod(figures,"DrawPiece",new[]{piece,typeof(Matrix4x4),typeof(bool)});
  nativeSlabDraw=AccessTools.DeclaredMethod(typeof(SpriteSolids),"DrawSlab",new[]{typeof(Material),typeof(Matrix4x4)});
  nativeCaughtWeapon=AccessTools.DeclaredField(piece,"weapon");
  if(draw?.ReturnType!=typeof(bool)||nativeSlabDraw?.ReturnType!=typeof(bool)||nativeCaughtWeapon?.FieldType!=typeof(Thing))return;
  try{
   if(PatchProcessor.GetOriginalInstructions(draw).Count(i=>i.Calls(nativeSlabDraw))!=1)return;
   drawNativeSlab=nativeSlabDraw.CreateDelegate<Func<Material,Matrix4x4,bool>>();
   harmony.Patch(draw,transpiler:new HarmonyMethod(typeof(WeaponEquipment59),nameof(ConnectNativeGrip)));
  }catch(Exception e){
   harmony.Unpatch(draw,HarmonyPatchType.All,EquippedOwner);
   Log.Warning("[WeaponEquipment59] Keeping native fallback grip: "+e.GetBaseException().Message);
  }
 }
 static IEnumerable<CodeInstruction> ConnectNativeGrip(IEnumerable<CodeInstruction> instructions){
  foreach(var i in instructions){
   if(!i.Calls(nativeSlabDraw)){yield return i;continue;}
   yield return new CodeInstruction(OpCodes.Ldarga_S,(byte)0).MoveLabelsFrom(i).MoveBlocksFrom(i);
   yield return new CodeInstruction(OpCodes.Ldfld,nativeCaughtWeapon);
   yield return CodeInstruction.Call(typeof(WeaponEquipment59),nameof(DrawSlabAtRecoveredGrip));
  }
 }
 static Vector2? NativeGrip(Thing item,Material material){
  var graphic=item.Graphic;var size=graphic.drawSize;
  var texture=material.mainTexture;
  if(texture==null||size.x<=0||size.y<=0)return null;
  var key=new SpriteKey(item.def,texture,size);
  if(nativeGrips.TryGetValue(key,out var cached))return cached;
  const int resolution=96;
  var rule=item.def.GetModExtension<WeaponSpriteOverride59>();
  if(rule?.disabled==true)return null;
  var authored=rule?.grip;
  if(authored==null&&Api.ReadSpritePixels(texture,resolution) is {} pixels){
   var kind=rule?.kind??(item.def.IsRangedWeapon?"gun":VisualKind(item.def)=="pole"?"pole":"melee");
   var art=SpriteWeaponAnalysis59.Analyse(pixels.Select(p=>p.a).ToArray(),resolution,size.x,size.y,rule?.angle??item.def.equippedAngleOffset,kind);
   if(art!=null)authored=new Vector2(art.Grip.X,art.Grip.Y);
  }
  return nativeGrips[key]=authored is {} p?new Vector2(p.x/size.x,p.y/size.y):null;
 }
 static bool DrawSlabAtRecoveredGrip(Material material,Matrix4x4 matrix,Thing item){
  var aim=equipped.Recovered;
  if(item!=null&&ReferenceEquals(item,aim.Item)&&ReferenceEquals(material,equipped.RecoveredMaterial)&&
     aim.Frame==Time.frameCount&&aim.Figure==equipped.Number&&equipped.Figure==figurePass.Number&&InFigurePass(aim.Pawn)&&
     figurePass.RightPalm is {} palm&&ReferenceEquals(aim.Pawn,equipped.Pawn)&&
     (aim.Pawn.Drafted||aim.Pawn.stances?.curStance is Stance_Busy)&&
     aim.Pawn.GetPosture()==PawnPosture.Standing&&aim.Pawn.carryTracker?.CarriedThing==null&&
     NativeGrip(item,material) is {} grip){
   var delta=palm-matrix.MultiplyPoint3x4(new Vector3(grip.x,grip.y,0));
   matrix.m03+=delta.x;matrix.m13+=delta.y;matrix.m23+=delta.z;
  }
  return drawNativeSlab(material,matrix);
 }

 static void EquippedEnter(Pawn __0,bool __9,out EquippedCapture __state){
  __state=equipped;equipped=new EquippedCapture(__0,__9,++captureNumber,default,figurePass.Number);
 }
 static void EquippedExit(EquippedCapture __state){equipped=__state;}
 static State EquippedState(Pawn pawn){
  if(!modernEquipped||equipped.Measure||!ReferenceEquals(equipped.Pawn,pawn)||equipped.Figure!=figurePass.Number||pawn==null||!VisualScope(pawn)
     ||FigureOwner(pawn) is not {} s||equippedFailures.Contains(s.Asset))return null;
  return s;
 }
 static bool InstallSurfaceWitness(Harmony harmony,out MethodInfo submitOwn,out MethodInfo sceneDraw){
  submitOwn=sceneDraw=null;
   var models=typeof(Api).Assembly.GetType("IsoRim.DynamicModels",true);
   var glow=typeof(Api).Assembly.GetType("IsoRim.IsoGlow",true);
   submitOwn=AccessTools.DeclaredMethod(models,"SubmitOwn",new[]{typeof(Mesh),typeof(Material),typeof(Matrix4x4),
    typeof(MaterialPropertyBlock),typeof(FigureMeshFlags),typeof(int),typeof(float)});
   var drawLit=AccessTools.DeclaredMethod(glow,"DrawLit",new[]{typeof(Mesh),typeof(Matrix4x4),typeof(Material),
    typeof(int),typeof(MaterialPropertyBlock),typeof(int),typeof(bool)});
   sceneDraw=drawLit;
   if(submitOwn?.ReturnType!=typeof(void)||drawLit?.ReturnType!=typeof(void)||
      PatchProcessor.GetOriginalInstructions(submitOwn).Count(i=>i.Calls(drawLit))!=1)return false;
  harmony.Patch(submitOwn,prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(EnterSurface)){priority=Priority.First},
   finalizer:new HarmonyMethod(typeof(WeaponEquipment59),nameof(LeaveSurface)));
  harmony.Patch(sceneDraw,postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(RecordSceneSurface)));
  surfaceWitnessReady=true;return true;
 }
 static void RemoveSurfaceWitness(Harmony harmony,MethodInfo submitOwn,MethodInfo sceneDraw){
  surfaceWitnessReady=false;
  if(submitOwn!=null)harmony.Unpatch(submitOwn,HarmonyPatchType.All,EquippedOwner);
  if(sceneDraw!=null)harmony.Unpatch(sceneDraw,HarmonyPatchType.All,EquippedOwner);
 }
 static void InstallLegacySurfaceWitness(){
  var harmony=new Harmony(EquippedOwner);
  MethodInfo submitOwn=null,sceneDraw=null;
  try{InstallSurfaceWitness(harmony,out submitOwn,out sceneDraw);}
  catch(Exception e){
   RemoveSurfaceWitness(harmony,submitOwn,sceneDraw);
   Log.Warning("[WeaponEquipment59] Cannot verify authored equipment submissions: "+e.GetBaseException().Message);
  }
 }
 struct SurfaceRequest {
  internal Mesh Mesh;
  internal Material Material;
  internal int Slot,Depth;
  internal bool Matched,Accepted;
 }
 [ThreadStatic] static SurfaceRequest requestedSurface;
 static void EnterSurface(Mesh __0,Material __1,FigureMeshFlags __4,int __5,out bool __state){
  __state=requestedSurface.Mesh is not null;
  if(!__state)return;
  if(++requestedSurface.Depth==1)requestedSurface.Matched=ReferenceEquals(requestedSurface.Mesh,__0)&&
   ReferenceEquals(requestedSurface.Material,__1)&&requestedSurface.Slot==__5&&(__4&FigureMeshFlags.LightPass)==FigureMeshFlags.LightPass;
 }
 static void LeaveSurface(ref bool __state){
  // Harmony retains this call's state local if it repeats the finalizers.
  if(!__state)return;
  __state=false;
  requestedSurface.Depth--;
 }
 static void RecordSceneSurface(Mesh __0,Material __2,bool __runOriginal){
  if(__runOriginal&&requestedSurface.Depth==1&&requestedSurface.Matched&&
     ReferenceEquals(requestedSurface.Mesh,__0)&&ReferenceEquals(requestedSurface.Material,__2))requestedSurface.Accepted=true;
 }
 static bool SubmitEquippedSurface(Mesh mesh,Material material,Matrix4x4 matrix,MaterialPropertyBlock block,int slot){
  if(!surfaceWitnessReady)return false;
  var previous=requestedSurface;
  requestedSurface=new SurfaceRequest{Mesh=mesh,Material=material,Slot=slot};
  try{
   Api.SubmitFigureMesh(mesh,material,matrix,block,FigureMeshFlags.LightPass,slot);
   return requestedSurface.Accepted;
  }finally{requestedSurface=previous;}
 }
 static EquipmentSubmissionReceipt EquippedSubmit(Pawn pawn,State s){
  int frame=Time.frameCount;
  long scene=equipped.Number;
  if(equipped.Receipt.Matches(s.Item,frame,scene))return equipped.Receipt;
  if(!ReloadCurrent(pawn,s))return default;
  foreach(var pair in s.Asset.Parts){
   if(s.Asset.Sprite==null&&s.Pose.Parts[pair.Key].Visible&&!GroundPartReady(pair.Value)){equippedFailures.Add(s.Asset);AssetCompatibility.Note("weapon draw",s.Asset.Data.defName+"/mesh",null);return default;}
  }
  var parts=SubmitFigureParts(pawn,s);
  var receipt=new EquipmentSubmissionReceipt(s.Item,frame,scene,parts);
  equipped=equipped with {Receipt=receipt};
  return receipt;
 }
 static bool EquippedAim(Thing __0){
  var pawn=equipped.Pawn;
  if(!FigureWeapons.Capturing||EquippedState(pawn) is not { } s||!ReferenceEquals(s.Item,__0))return true;
  if(!EquippedSubmit(pawn,s).Owns(__0,Time.frameCount,equipped.Number,EquipmentVisualPart.Main))return true;
  s.NativeSuppressions++;return false;
 }
 static bool EquippedSheath(Pawn __0,Thing __1){
  if(!FigureWeapons.Capturing||EquippedState(__0) is not {} s||!ReferenceEquals(s.Item,__1)||s.Asset.Data.sheathPart==null)return true;
  return !EquippedSubmit(__0,s).Owns(__1,Time.frameCount,equipped.Number,EquipmentVisualPart.Sheath);
 }
 static void EquippedRest(Pawn __0,bool __9){
  if(__9||EquippedState(__0) is not { } s||s.Pose.Held||equipped.Receipt.Matches(s.Item,Time.frameCount,equipped.Number))return;
  EquippedSubmit(__0,s);
 }
}

[Flags]
internal enum EquipmentVisualPart { None=0, Main=1, Sheath=2, Carried=4 }

internal readonly record struct EquipmentSubmissionReceipt(object Item,int Frame,long Scene,EquipmentVisualPart Parts){
 internal bool Matches(object item,int frame,long scene)=>
  item!=null&&ReferenceEquals(Item,item)&&Frame==frame&&Scene==scene;
 internal bool Owns(object item,int frame,long scene,EquipmentVisualPart part)=>
  part!=EquipmentVisualPart.None&&Matches(item,frame,scene)&&(Parts&part)==part;
}
