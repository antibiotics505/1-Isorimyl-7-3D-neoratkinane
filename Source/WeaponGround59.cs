using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 sealed record GroundPart(LoadedPart Part,Matrix4x4 Local);
 sealed record GroundAsset(GroundPart[] Parts);
 sealed class GroundDraw {
  public readonly MaterialPropertyBlock Colour=new(),Ink=new();
  public Color Tint;
  public bool Tinted;
 }
 static readonly Dictionary<ThingDef,GroundAsset> groundAssets=new();
 static readonly ConditionalWeakTable<Thing,GroundDraw> groundDraws=new();

 static void RegisterGroundWeapon(Asset asset){
  var def=DefDatabase<ThingDef>.GetNamedSilentFail(asset.Data.defName);
  if(!GroundEligible(def)||asset.Sprite!=null)return;
  // Reassemble the manifest's structural parts, including moving parts at
  // their authored rest positions. Exclude detachable fired ammunition.
  var parts=asset.Parts.Where(kv=>kv.Key==asset.Data.mainPart
   ||kv.Key!=asset.Data.projectile?.partId&&kv.Key!="round"&&kv.Key!="bolt")
   .Select(kv=>kv.Value).ToArray();
  if(parts.Any(p=>!GroundPartReady(p)))return;
  float size=Appearance54.DisplayScale*asset.Data.scale;
  if(!float.IsFinite(size)||size<=0)return;

  // Pick the thinnest rest-pose axis that isn't the weapon's forward axis.
  // Build once from the same closed assembly and map the true mesh minimum to the ground.
  var points=new List<Vector3>();
  foreach(var p in parts){
   var triangles=new List<int>();
   var mesh=p.Mesh.mesh;
   var needed=new HashSet<int>();
   for(int sub=0;sub<p.Surfaces.Length;sub++)if(!p.HiddenAttachedSlots[sub]){
    triangles.Clear();mesh.GetTriangles(triangles,sub);
    foreach(int index in triangles)needed.Add(index);
   }
   foreach(int index in needed)points.Add(p.Rest.MultiplyPoint3x4(p.Mesh.basis[index]));
  }
  if(points.Count==0)return;
  Bounds b=new Bounds(points[0],Vector3.zero);
  foreach(var pt in points)b.Encapsulate(pt);
  Vector3 forward=asset.Forward;
  var candidateAxes=new[]{Vector3.right,Vector3.up,Vector3.forward};
  Vector3 thickness=candidateAxes.OrderBy(axis=>Mathf.Abs(Vector3.Dot(axis,forward))>.7071f?1:0)
   .ThenBy(axis=>Vector3.Dot(b.size,axis)).First();
  var flat=Quaternion.FromToRotation(thickness,Vector3.up);
  var flatForward=flat*forward;
  var rotate=Quaternion.AngleAxis(-Mathf.Atan2(flatForward.x,flatForward.z)*Mathf.Rad2Deg,Vector3.up)*flat;
  Bounds flatBounds=new Bounds(rotate*points[0],Vector3.zero);
  foreach(var pt in points)flatBounds.Encapsulate(rotate*pt);
  var center=flatBounds.center;
  var local=Matrix4x4.Translate(new Vector3(-center.x,-flatBounds.min.y+.004f,-center.z)*size)
   *Matrix4x4.TRS(Vector3.zero,rotate,Vector3.one*size);
  groundAssets.Add(def,new GroundAsset(parts.Select(p=>new GroundPart(p,local*p.Rest)).ToArray()));
  def.drawerType=DrawerType.RealtimeOnly;
 }
 static readonly HashSet<ThingDef> groundDispatch=new();
 static void InitGroundDispatch(Harmony harmony){
  var custom=new HashSet<System.Reflection.MethodInfo>();
  foreach(var def in DefDatabase<ThingDef>.AllDefsListForReading){
   if(!GroundEligible(def)||!modernEquipped&&!groundAssets.ContainsKey(def))continue;
   // Static item sections never call ItemDraw. Enrol before the first map loads, so a drop,
   // haul or reload cannot bake a second flat sprite into a section behind the owned mesh.
   def.drawerType=DrawerType.RealtimeOnly;
   groundDispatch.Add(def);
   var draw=AccessTools.Method(def.thingClass,"DrawAt",new[]{typeof(Vector3),typeof(bool)});
   if(draw!=null&&draw.DeclaringType!=typeof(Thing)&&draw.DeclaringType!=typeof(ThingWithComps))custom.Add(draw);
  }
  // LiveItems routes plain items through ItemDraw but rejects custom DrawAt overrides.
  foreach(var draw in custom)harmony.Patch(draw,prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(CustomGroundBefore)));
  // The host's separate realtime-body section tests its Def-based form and may bake
  // a second model even though LiveItems drew the actual weapon. Ownership must also
  // be honoured when that section regenerates on pickup, drop and save reload.
  var handles=AccessTools.Method(typeof(SectionLayer_IsoRimBodies),nameof(SectionLayer_IsoRimBodies.Handles),new[]{typeof(Thing)});
  if(handles?.ReturnType==typeof(bool))harmony.Patch(handles,postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(GroundSectionAfter)));
 }
 static void GroundSectionAfter(Thing __0,ref bool __result){
  if(__result&&Enabled&&PlaybackMod.Enabled&&PlaybackMod.Ready&&__0!=null&&groundDispatch.Contains(__0.def))__result=false;
 }
 static bool CustomGroundBefore(Thing __instance,Vector3 __0){
  if(!__instance.Spawned||!groundDispatch.Contains(__instance.def))return true;
  return !DrawGroundWeaponAt(__instance,__0,0,1,useGroundHeight:true);
 }
 static bool GroundPartReady(LoadedPart p){
  if(p?.Mesh?.mesh==null||p.Mesh.basis==null||p.Surfaces==null||p.Outline==null||p.HiddenAttachedSlots==null
   ||p.Surfaces.Length==0||p.Surfaces.Length!=p.Mesh.mesh.subMeshCount
   ||p.HiddenAttachedSlots.Length!=p.Surfaces.Length||p.Outline.Length!=p.Surfaces.Length)return false;
  bool visible=false;
  for(int slot=0;slot<p.Surfaces.Length;slot++){
   if(p.Surfaces[slot]==null)return false;
   visible|=!p.HiddenAttachedSlots[slot];
  }
  return visible;
 }
 internal static bool DrawGroundWeapon(Thing item,Vector3 bottom,float yaw,float scale)
  =>DrawGroundWeaponAt(item,bottom,yaw,scale,useGroundHeight:false);
 static bool DrawGroundWeaponAt(Thing item,Vector3 bottom,float yaw,float scale,bool useGroundHeight){
  if(item==null||!PlaybackMod.Ready||!PlaybackMod.Enabled||!Api.Dev.View3DActive
   ||!float.IsFinite(yaw)||!float.IsFinite(scale)||scale<=0||outline==null)return false;
  if(useGroundHeight)bottom.y=Forms.BaseUnder(item,true);
  if(!groundAssets.TryGetValue(item.def,out var asset)){
   if(!modernEquipped||!groundDispatch.Contains(item.def)||!GroundEligible(item.def))return false;
   var standIn=ForWeapon(null,item);
   if(standIn?.Sprite is {} sprite)return !Api.FloorShown(bottom)||SpriteSolids.DrawLying(item,bottom,sprite.Thickness,scale,yaw);
   var model=standIn==null?null:DefDatabase<ThingDef>.GetNamedSilentFail(standIn.Data.defName);
   if(model==null||!groundAssets.TryGetValue(model,out asset)){
    var replacement=Substitute(item,true);
    if(replacement==null||!groundAssets.TryGetValue(DefDatabase<ThingDef>.GetNamed(replacement.Data.defName),out asset))return false;
   }
  }
  // A viewer-hidden floor owns the draw without submitting its models or the stock picture.
  if(!Api.FloorShown(bottom))return true;
  var draw=groundDraws.GetValue(item,static _=>new GroundDraw());
  if(!draw.Tinted||draw.Tint!=item.DrawColor){
   draw.Tint=item.DrawColor;draw.Tinted=true;
   var colour=draw.Tint;
   draw.Colour.SetVector("_HairTone",new Vector4(colour.r,colour.g,colour.b,-1));
   draw.Ink.SetColor("_Color",Clothing59.OutlineColour(colour));
   draw.Ink.SetFloat("_MouthPatch",-1);
  }
  LooseApparel59.ConfigureOutline(draw.Ink);
  var matrix=LooseApparel59.WorldMatrix(bottom,yaw,scale);
  int drawn=0;
  foreach(var pair in asset.Parts){
   var p=pair.Part;var partMatrix=Api.DrawnMatrix(matrix*pair.Local);
   for(int slot=0;slot<p.Surfaces.Length;slot++){
    if(p.HiddenAttachedSlots[slot])continue;
    LooseApparel59.DrawSurface(p.Mesh.mesh,partMatrix,p.Surfaces[slot],outline,p.Outline[slot],slot,draw.Colour,draw.Ink);
    drawn++;
   }
  }
  return drawn!=0;
 }
}

