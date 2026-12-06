using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// Keep the same original picture when a fallback weapon lies on the map or is
// hauled. Owned ground items use the same real-time route as authored models.
public static partial class WeaponEquipment59 {
 static readonly Dictionary<Asset,ThingForm> spriteLooseForms=new();
 static Thing spriteCarriedItem;static int spriteCarriedFrame;static Matrix4x4 spriteCarriedMatrix;
 static readonly Dictionary<Asset,(Vector3 Size,Vector3 Offset)> spriteCarryGeometry=new();
 static readonly System.Reflection.MethodInfo spriteSolidFor=AccessTools.Method(typeof(SpriteSolids),"For");
 static readonly System.Reflection.FieldInfo spriteSolidSides=AccessTools.Field(AccessTools.Inner(typeof(SpriteSolids),"Solid"),"sides");
 internal static bool SpriteCarryGeometry(Pawn pawn,Thing item,out Vector3 size,out Vector3 offset){
  size=offset=default;if(!VisualScope(pawn)||ForWeapon(pawn,item) is not {Sprite:not null} asset)return false;
  if(!spriteCarryGeometry.TryGetValue(asset,out var geometry)){
   var solid=spriteSolidFor.Invoke(null,new object[]{item.Graphic.MatSingleFor(item)});if(solid==null)return false;
   // The same cached outline mesh and drawSize used by DrawLying, no new pixels.
   var b=((Mesh)spriteSolidSides.GetValue(solid)).bounds;var draw=asset.Sprite.Size;
   geometry=(new(b.size.x*draw.x*.8f,asset.Sprite.Thickness,b.size.y*draw.y*.8f),new(b.center.x*draw.x*.8f,0,b.center.y*draw.y*.8f));
   spriteCarryGeometry.Add(asset,geometry);
  }
  size=geometry.Size;offset=geometry.Offset;return true;
 }
 static void InitSpriteLoose(Harmony harmony){
  InitGroundDispatch(harmony);
  harmony.Patch(AccessTools.Method(typeof(Forms),nameof(Forms.For),new[]{typeof(Thing)}),
   postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(SpriteGroundForm)));
  harmony.Patch(AccessTools.Method(typeof(Carried),nameof(Carried.Draw)),
   prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(SpriteCarriedPrefix)));
  harmony.Patch(AccessTools.Method(typeof(PlaybackMod),nameof(PlaybackMod.SetEnabled)),
   prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(SpriteToggleBefore)),
   postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(SpriteToggleAfter)));
 }
 static void SpriteGroundForm(Thing t,ref ThingForm __result){
  if(!Enabled||!PlaybackMod.Ready||!PlaybackMod.Enabled||!Api.Dev.View3DActive||t?.def.IsWeapon!=true)return;
  var asset=ForWeapon(null,t);if(asset?.Sprite==null)return;
  if(!spriteLooseForms.TryGetValue(asset,out var form))
   spriteLooseForms.Add(asset,form=new ThingForm{form=Form3D.Extruded,height=asset.Sprite.Thickness});
  // Never change the engine's cached ThingForm object in place.
  __result=form;
 }
 static bool SpriteCarriedPrefix(Pawn carrier,Vector3 hold,float yaw){
  var item=carrier.carryTracker?.CarriedThing;
  if(!VisualScope(carrier)||item==null||ForWeapon(carrier,item)?.Sprite is not {} sprite)return true;
  CarryWearHands.CarriedAnchor(carrier,ref hold);
  Vector3 native=carrier.DrawPos;bool flip=false;
  if(carrier.jobs?.curDriver?.ModifyCarriedThingDrawPos(ref native,ref flip)==true){
   hold.x=native.x;hold.z=native.z;
   var cell=native.ToIntVec3();var table=carrier.Map!=null&&cell.InBounds(carrier.Map)?cell.GetEdifice(carrier.Map):null;
   if(table!=null&&cell!=carrier.Position)hold.y=Forms.HeightOf(table);
  }
  // Preserve the engine's normal carried-item size; only its form changes.
  bool drawn=SpriteSolids.DrawLying(item,hold,sprite.Thickness,.8f,yaw);
  if(drawn){spriteCarriedItem=item;spriteCarriedFrame=Time.frameCount;
   spriteCarriedMatrix=Api.DrawnMatrix(Matrix4x4.Translate(new(hold.x,(hold.y+sprite.Thickness*.5f)/Api.HeightSquash,hold.z))
    *Matrix4x4.Scale(new(1,1/Api.HeightSquash,1))*Matrix4x4.Rotate(Quaternion.AngleAxis(yaw,Vector3.up))
    *Matrix4x4.Rotate(Quaternion.Euler(90,0,0))*Matrix4x4.Scale(new(sprite.Size.x*.8f,sprite.Size.y*.8f,sprite.Thickness)));}
  return !drawn;
 }
 static void SpriteToggleBefore(out bool __state)=>__state=PlaybackMod.Enabled;
 static void SpriteToggleAfter(bool __state){
  if(__state==PlaybackMod.Enabled||Current.ProgramState!=ProgramState.Playing)return;
  foreach(var map in Find.Maps)foreach(var item in map.listerThings.AllThings)
   if(groundDispatch.Contains(item.def))map.mapDrawer.MapMeshDirty(item.Position,MapMeshFlagDefOf.Things);
 }
}
