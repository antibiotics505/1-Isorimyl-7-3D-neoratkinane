using System.Runtime.CompilerServices;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// The existing loading round also represents the real ammo Thing when loose.
// No new mesh, material, ammo count or native transfer logic.
public static partial class WeaponEquipment59 {
 static ThingDef looseAmmoDef;
 static LoadedPart looseAmmoPart;
 static Matrix4x4 looseAmmoLocal;
 static Vector3 looseAmmoSize;
 sealed class LooseAmmoDraw {
  public readonly MaterialPropertyBlock Colour=new(),Ink=new();
  public int Frame=-1;public long Draws;public Vector3 Bottom;public Matrix4x4 Matrix;
 }
 static readonly ConditionalWeakTable<Thing,LooseAmmoDraw> looseAmmoDraws=new();
 static void InitLooseAmmo(){
  if(!assets.TryGetValue("RK_Weapon_Gunlance",out var gun)||!gun.Parts.TryGetValue("round",out looseAmmoPart))return;
  looseAmmoDef=DefDatabase<ThingDef>.GetNamed("RK_Ammo_WyvernFire");
  var bounds=looseAmmoPart.Mesh.mesh.bounds;
  float size=Appearance54.DisplayScale*gun.Data.scale;
  looseAmmoSize=bounds.size*size;
  looseAmmoLocal=Matrix4x4.Scale(Vector3.one*size)*Matrix4x4.Translate(-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
  looseAmmoDef.drawerType=DrawerType.RealtimeOnly;
 }
 internal static bool LooseAmmoGeometry(Thing item,out Vector3 dimensions){
  dimensions=looseAmmoSize;
  return Enabled&&PlaybackMod.Ready&&PlaybackMod.Enabled&&Api.Dev.View3DActive&&looseAmmoDef!=null&&item?.def==looseAmmoDef;
 }
 internal static bool DrawLooseAmmo(Thing item,Vector3 bottom,float yaw,float scale){
  if(!LooseAmmoGeometry(item,out _))return false;
  if(!Api.FloorShown(bottom))return true;
  var draw=looseAmmoDraws.GetValue(item,static _=>new LooseAmmoDraw());
  var colour=item.DrawColor;ConfigurePartDrawing(colour,draw.Colour,draw.Ink);
  draw.Colour.SetVector("_HairTone",new Vector4(colour.r,colour.g,colour.b,-1));
  draw.Ink.SetFloat("_MouthPatch",-1);
  var matrix=Matrix4x4.TRS(bottom,Quaternion.AngleAxis(yaw,Vector3.up),Vector3.one*scale)*looseAmmoLocal;
  DrawPart(looseAmmoPart,matrix,draw.Colour,draw.Ink);
  draw.Frame=Time.frameCount;draw.Draws++;draw.Bottom=bottom;draw.Matrix=matrix;return true;
 }
 internal static Vector3[] LooseAmmoReviewPoints(Thing item){
  if(item==null||!looseAmmoDraws.TryGetValue(item,out var draw)||Time.frameCount-draw.Frame>1)return Array.Empty<Vector3>();
  var matrix=Api.DrawnMatrix(Matrix4x4.Scale(new Vector3(1,1/Api.HeightSquash,1))*draw.Matrix);
  var bounds=looseAmmoPart.Mesh.mesh.bounds;var points=new List<Vector3>();
  foreach(float x in new[]{bounds.min.x,bounds.max.x})foreach(float y in new[]{bounds.min.y,bounds.max.y})foreach(float z in new[]{bounds.min.z,bounds.max.z})
   points.Add(matrix.MultiplyPoint3x4(new Vector3(x,y,z)));
  return points.ToArray();
 }
 internal static object LooseAmmoSnapshot(Thing item){
  if(item==null||!looseAmmoDraws.TryGetValue(item,out var draw))return null;
  return new{item=item.thingIDNumber,frame=draw.Frame,draws=draw.Draws,
   dimensions=new[]{looseAmmoSize.x,looseAmmoSize.y,looseAmmoSize.z},
   bottom=new[]{draw.Bottom.x,draw.Bottom.y,draw.Bottom.z},mesh=looseAmmoPart.Mesh.mesh.name};
 }
}
