using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// The item keeps its last wearing size across dropping, hauling and a real load.
// Meshes and material slots remain the existing clothing registry's resources.
public sealed class CompLooseApparel59 : ThingComp {
 public string shape;
 public float size;
 public Vector3 dimensions;
 public override void PostExposeData(){
  Scribe_Values.Look(ref shape,"rkLooseApparel_shape");
  Scribe_Values.Look(ref size,"rkLooseApparel_size",0f);
  Scribe_Values.Look(ref dimensions,"rkLooseApparel_dimensions");
 }
}

static class LooseApparel59 {
 sealed class Asset {
  public Dictionary<string,Part> Fits;
  public Dictionary<string,Material> Surfaces;
  public Material[] Slots;
  public GarmentSurface59.Definition[] Definitions;
  public Material Surface,Outline;
  public bool Head;
  public float Compression,Pitch,DefaultSize;
  public string DefaultShape;
 }
 sealed class Item {
  public Dictionary<Vector2,PickupContact> Supports;public Asset Asset;public Part Part;public string Shape;public float Size;
  public Matrix4x4 Local;public Vector3 Dimensions,WornDimensions,SideLeft,SideRight;public long Draws;
  public MaterialPropertyBlock Colour=new(),Ink=new();public Color Tint;public bool Tinted;
 }
 static readonly Dictionary<ThingDef,Asset> assets=new();
 static readonly ConditionalWeakTable<Apparel,Item> items=new();
 public static long Draws,Builds;
 public static IEnumerable<ThingDef> Registered=>assets.Keys;
 public static void Register(string name,string anchor,Dictionary<string,Part> fits,Dictionary<string,Material> surfaces,Material surface,Material outline,Material[] slots,GarmentSurface59.Definition[] definitions){
  var def=DefDatabase<ThingDef>.GetNamedSilentFail(name);
  if(def==null||fits.Count==0)return;
  bool head=anchor=="head",rigid=name is "RK_Plate" or "RK_Backpack" or "RK_Sack" or "RK_SantaSack";
  assets[def]=new Asset{Fits=fits,Surfaces=surfaces,Surface=surface,Outline=outline,Slots=slots,Definitions=definitions,Head=head,
   Compression=head||rigid?1:.42f,Pitch=head?0:-90,DefaultShape=fits.ContainsKey("Thin")?"Thin":fits.Keys.First()};
  // A hanging fabric veil loses its head support when taken off.
  if(name=="RK_SistersVeil"){assets[def].Compression=.42f;assets[def].Pitch=-90;}
  // Glasses lie on their back; shaped hats keep their crown and brim.
  if(name=="RK_ResearchGlasses")assets[def].Pitch=-90;
  // Current Ratkin default HAR draw multiplier is one. Use the native life-stage
  // factor once; a previously worn item's exact measured dimensions take over.
  float age=fits.ContainsKey("Child")&&fits.Count==1?Mathf.Lerp(.5f,1,DefDatabase<ThingDef>.GetNamed("Ratkin").race.lifeStageAges.First(a=>a.def.developmentalStage==DevelopmentalStage.Child).def.bodySizeFactor):1;
  assets[def].DefaultSize=Appearance54.DisplayScale*age;
  def.comps??=new();
  if(!def.comps.Any(c=>c.compClass==typeof(CompLooseApparel59)))def.comps.Add(new CompProperties{compClass=typeof(CompLooseApparel59)});
  // RealtimeOnly also draws the original Graphic normally with the 3D view off.
  // It avoids retaining a baked sprite under the replacement when an item moves.
  def.drawerType=DrawerType.RealtimeOnly;
 }
 public static void Init(Harmony h){
  h.Patch(AccessTools.Method(AccessTools.TypeByName("IsoRim.ItemDraw"),"Draw"),prefix:new HarmonyMethod(typeof(LooseApparel59),nameof(ItemPrefix)));
  h.Patch(AccessTools.Method(typeof(Carried),nameof(Carried.Draw)),prefix:new HarmonyMethod(typeof(LooseApparel59),nameof(CarriedPrefix)));
 }
 public static void Remember(FigureFrame f,Apparel apparel,string shape,Part part){
  if(!assets.TryGetValue(apparel.def,out var asset))return;
  var saved=apparel.GetComp<CompLooseApparel59>();
  saved.shape=shape;
  saved.size=f.Size*BodyProfile53.Relative(f.Pawn)*(asset.Head&&ChildBody57.IsChild(f.Pawn)?ChildBody57.HeadScale:1);
  saved.dimensions=part.mesh.bounds.size*saved.size;
 }
 readonly record struct LooseLayoutKey(Asset Asset,string Shape,int SizeBits,int Wx,int Wy,int Wz);
 sealed record LooseLayoutValue(Part Part,Vector3 Dimensions,Matrix4x4 Local,Vector3 SideLeft,Vector3 SideRight);
 static readonly Dictionary<LooseLayoutKey,LooseLayoutValue> looseLayoutCache=new();
 static Item Get(Apparel apparel){
  var asset=assets[apparel.def];var saved=apparel.GetComp<CompLooseApparel59>();
  string shape=saved?.shape!=null&&asset.Fits.ContainsKey(saved.shape)?saved.shape:asset.DefaultShape;
  float size=saved?.size>0?saved.size:asset.DefaultSize;
  var worn=saved?.dimensions??Vector3.zero;
  var item=items.GetOrCreateValue(apparel);
  if(item.Asset!=asset||item.Shape!=shape||item.Size!=size||item.WornDimensions!=worn){
   item.Supports?.Clear();item.Asset=asset;item.Shape=shape;item.Size=size;item.WornDimensions=worn;
   var layoutKey=new LooseLayoutKey(asset,shape,BitConverter.SingleToInt32Bits(size),
    BitConverter.SingleToInt32Bits(worn.x),BitConverter.SingleToInt32Bits(worn.y),BitConverter.SingleToInt32Bits(worn.z));
   if(!looseLayoutCache.TryGetValue(layoutKey,out var cached)){
    var part=asset.Fits[shape];
    var bounds=part.mesh.bounds;
    var fit=worn==Vector3.zero?Vector3.one:new Vector3(worn.x/bounds.size.x/size,worn.y/bounds.size.y/size,worn.z/bounds.size.z/size);
    var turn=Matrix4x4.Rotate(Quaternion.AngleAxis(asset.Pitch,Vector3.right))*Matrix4x4.Scale(Vector3.Scale(fit,new Vector3(1,1,asset.Compression)));
    // One bounds transform per asset/size change, never a frame-time mesh scan.
    Vector3 half=Vector3.zero;
    for(int i=0;i<8;i++){
     var p=turn.MultiplyVector(Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
     half=Vector3.Max(half,new Vector3(Math.Abs(p.x),Math.Abs(p.y),Math.Abs(p.z)));
    }
    var dimensions=half*2*size;
    var local=Matrix4x4.Translate(new Vector3(0,half.y*size+.004f,0))*Matrix4x4.Scale(Vector3.one*size)*turn*Matrix4x4.Translate(-bounds.center);
    // Exact extreme points on the transformed cloth, once at this existing
    // item-size cache boundary. A box corner is not a sloping garment edge.
    var sideLeft=new Vector3(float.PositiveInfinity,0,0);var sideRight=new Vector3(float.NegativeInfinity,0,0);
    var basis=part.basis;
    for(int i=0;i<basis.Length;i++){
     var p=local.MultiplyPoint3x4(basis[i]);
     if(p.x<sideLeft.x)sideLeft=p;
     if(p.x>sideRight.x)sideRight=p;
    }
    cached=new LooseLayoutValue(part,dimensions,local,sideLeft,sideRight);
    if(looseLayoutCache.Count<256)looseLayoutCache[layoutKey]=cached;
   }
   item.Part=cached.Part;item.Dimensions=cached.Dimensions;item.Local=cached.Local;
   item.SideLeft=cached.SideLeft;item.SideRight=cached.SideRight;
   Builds++;
  }
  if(!item.Tinted||item.Tint!=apparel.DrawColor){
   item.Tint=apparel.DrawColor;item.Tinted=true;var c=item.Tint;
   // RGB is the tint; negative W identifies loose items for the scene-AO receiver.
   item.Colour.SetVector("_HairTone",new Vector4(c.r,c.g,c.b,-1));
   item.Ink.SetColor("_Color",Clothing59.OutlineColour(c));
   item.Ink.SetFloat("_MouthPatch",-1f); // Loose outline: no mouth clipping, full world AO.
  }
  return item;
 }
 static bool ItemPrefix(Thing t,Vector3 bottom,float yaw,float scale,ref bool __result){
  if(!Draw(t,bottom,yaw,scale))return true;
  __result=true;return false;
 }
 static bool CarriedPrefix(Pawn carrier,ref Vector3 hold,float yaw){
  bool held=DailyHands.HeldAnchor(carrier,ref hold)||CarryWearHands.CarriedAnchor(carrier,ref hold);
  if(held&&Api.Dev.View3DActive&&DailyHands.DrawHeldItem(carrier,hold,yaw))return false;
  if(Clothing59.Scoped(carrier)&&carrier.carryTracker?.CarriedThing is { } looseWeapon&&looseWeapon.def.IsWeapon&&WeaponEquipment59.DrawGroundWeapon(looseWeapon,hold,yaw,1))return false;
  if(!Api.Dev.View3DActive||carrier.carryTracker?.CarriedThing is not Apparel apparel||!assets.ContainsKey(apparel.def))return true;
  if(!held&&Clothing59.Scoped(carrier)&&PlaybackMod.TryGetBodyFrame(carrier,out var body)&&Clothing59.HandPlacementFor(carrier) is { } fit){
   // Native carried height belongs to the native human figure. Our smaller
   // figure uses its actual cached body frame, with the item's rear edge clear.
   var anchor=(Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body).MultiplyPoint3x4(new Vector3(0,fit.NarrowLeft.y,fit.TransitFront));
   hold=anchor+Quaternion.AngleAxis(yaw,Vector3.up)*Vector3.forward*(Get(apparel).Dimensions.z*.5f+.01f);
  }
  Vector3 native=carrier.DrawPos;bool flip=false;
  if(carrier.jobs?.curDriver?.ModifyCarriedThingDrawPos(ref native,ref flip)==true){
   hold.x=native.x;hold.z=native.z;
   var cell=native.ToIntVec3();var table=carrier.Map!=null&&cell.InBounds(carrier.Map)?cell.GetEdifice(carrier.Map):null;
   if(table!=null&&cell!=carrier.Position)hold.y=Forms.HeightOf(table);
  }
  return !Draw(apparel,hold,yaw,1);
 }
 public static bool Draw(Thing thing,Vector3 bottom,float yaw=0,float scale=1){
  if(WeaponEquipment59.DrawGroundWeapon(thing,bottom,yaw,scale)||WeaponEquipment59.DrawLooseAmmo(thing,bottom,yaw,scale))return true;
  if(!PlaybackMod.Ready||!PlaybackMod.Enabled||!Api.Dev.View3DActive||thing is not Apparel apparel||!assets.ContainsKey(apparel.def))return false;
  if(!Api.FloorShown(bottom))return true;
  var item=Get(apparel);var a=item.Asset;
  var matrix=Api.DrawnMatrix(WorldMatrix(bottom,yaw,scale)*item.Local);
  ConfigureOutline(item.Ink);
  // Static shared shaders: no elastic/breast state can leak from a pawn draw.
  for(int sub=0;sub<(a.Slots?.Length??1);sub++){
   DrawSurface(item.Part.mesh,matrix,a.Slots==null?a.Surfaces.GetValueOrDefault(item.Shape,a.Surface):a.Slots[sub],
    a.Outline,a.Definitions==null||a.Definitions[sub].outline,sub,item.Colour,item.Ink);
  }
  Draws++;item.Draws++;return true;
 }
 internal static Matrix4x4 WorldMatrix(Vector3 bottom,float yaw,float scale){
  float squash=Api.HeightSquash;
  return Matrix4x4.Translate(new Vector3(bottom.x,bottom.y/squash,bottom.z))*Matrix4x4.Scale(new Vector3(1,1/squash,1))
   *Matrix4x4.Rotate(Quaternion.AngleAxis(yaw,Vector3.up))*Matrix4x4.Scale(Vector3.one*scale);
 }
 internal static void ConfigureOutline(MaterialPropertyBlock ink){
  float width=Mathf.Clamp(2f*Find.CameraDriver.RootSize/Math.Max(1,Screen.height)*PlaybackMod.HairOutlinePixels,.0023f,PlaybackMod.HairOutlineMaxWidth)*PlaybackMod.OutlineScale;
  ink.SetFloat("_Width",width);ink.SetFloat("_DepthPush",Mathf.Clamp(width*12,.03f,.18f));
 }
 internal static void DrawSurface(Mesh mesh,Matrix4x4 matrix,Material material,Material outline,bool outlined,int sub,MaterialPropertyBlock colour,MaterialPropertyBlock ink){
  if(PlaybackMod.ShowCharacterOutline&&outlined)Graphics.DrawMesh(mesh,matrix,outline,0,null,sub,ink);
  Graphics.DrawMesh(mesh,matrix,material,0,null,sub,colour);
 }
 // Find a point on the real lower surface below each palm. The carrier asks once on
 // pickup. A sloping hem is usually above the bottom plane of the item's bounds.
 public readonly record struct PickupContact(Vector3 Point,Vector3 Normal);
 public static PickupContact UnderContact(Apparel apparel,float x,float z){
  var item=Get(apparel);var key=new Vector2(x,z);item.Supports??=new();if(item.Supports.TryGetValue(key,out var cached))return cached;
  var query=new Vector3(x,0,z);
  float best=float.MaxValue,bottom=float.PositiveInfinity;var nearest=query;var normal=Vector3.down;
  var mesh=item.Part.mesh;var vertices=item.Part.basis;var indices=new List<int>();
  for(int sub=0;sub<mesh.subMeshCount;sub++){
   mesh.GetTriangles(indices,sub);
   for(int i=0;i<indices.Count;i+=3){
    var a=item.Local.MultiplyPoint3x4(vertices[indices[i]]);
    var b=item.Local.MultiplyPoint3x4(vertices[indices[i+1]]);
    var c=item.Local.MultiplyPoint3x4(vertices[indices[i+2]]);
    var ab=b-a;var ac=c-a;float dx=x-a.x,dz=z-a.z,det=ab.x*ac.z-ab.z*ac.x;
    if(Math.Abs(det)>1e-9f){
     float u=(dx*ac.z-dz*ac.x)/det,v=(ab.x*dz-ab.z*dx)/det;
     float y=a.y+u*ab.y+v*ac.y;
     if(u>=0&&v>=0&&u+v<=1&&y<bottom){
      bottom=y;normal=Vector3.Cross(ab,ac).normalized;if(normal.y>0)normal=-normal;
     }
    }
    float distance=dx*dx+dz*dz;
    if(distance<best){best=distance;nearest=a;}
   }
  }
  return item.Supports[key]=float.IsFinite(bottom)?new PickupContact(new Vector3(x,bottom,z),normal):new PickupContact(nearest,Vector3.down);
 }
 public static bool CarryGeometry(Apparel apparel,out Vector3 dimensions,out Vector3 left,out Vector3 right){dimensions=left=right=Vector3.zero;if(!assets.ContainsKey(apparel.def))return false;var item=Get(apparel);dimensions=item.Dimensions;left=item.SideLeft;right=item.SideRight;return true;}
 public static object Snapshot(Apparel apparel){var i=Get(apparel);return new{apparel.thingIDNumber,def=apparel.def.defName,i.Shape,i.Size,mesh=i.Part.mesh.name,
  compression=i.Asset.Compression,pitch=i.Asset.Pitch,dimensions=new[]{i.Dimensions.x,i.Dimensions.y,i.Dimensions.z},wornDimensions=new[]{i.WornDimensions.x,i.WornDimensions.y,i.WornDimensions.z},draws=i.Draws,Builds,
  materials=(i.Asset.Slots??new[]{i.Asset.Surfaces.GetValueOrDefault(i.Shape,i.Asset.Surface)}).Select(m=>new{m.name,texture=m.mainTexture?.name,kind=m.GetFloat("_RecolorKind"),control=m.GetTexture("_ArtControl")?.name}).ToArray()};}
}

