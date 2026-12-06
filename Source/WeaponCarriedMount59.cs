global using SharedInventoryMount = SharedFigureRuntime.Contracts.InventoryMountV1;

using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 sealed record CarriedMount(State State,string Slot,Matrix4x4 Local,bool ClearanceMet){
  public Thing Item=>State.Item;
  public Asset Asset=>State.Asset;
 }
 sealed record CarriedLayout(Thing Primary,Asset PrimaryAsset,Part Body,
   HandPlacement.Result Outfit,int RegistryVersion,Thing[] Inventory,CarriedMount[] Mounts,
   Clothing59.WornMount[] Worn,Dictionary<Apparel,Matrix4x4> WornLocal,string PrimarySlot,Matrix4x4? PrimaryLocal);
 sealed class CarriedCache {
  public CarriedLayout Layout;
  public readonly MaterialPropertyBlock Block=new(),Ink=new();
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn,CarriedCache> carriedMounts=new();

 internal static void RegisterSharedInventoryMount(ThingDef race)=>SharedInventoryMount.Register(race,DrawCarriedMounts);

 static string MountKey(Thing item)=>item.thingIDNumber.ToString("D10",System.Globalization.CultureInfo.InvariantCulture);

 static bool SeenOnInventoryMount(Pawn pawn,Thing item,Asset model){
  if(!carriedMounts.TryGetValue(pawn,out var cache)||cache.Layout==null)return false;
  foreach(var mount in cache.Layout.Mounts)
   if(ReferenceEquals(mount.Item,item)&&ReferenceEquals(mount.Asset,model)&&
      Time.frameCount-mount.State.InventoryDrawFrame is >=0 and <=1)return true;
  return false;
 }

 static CarriedLayout CarriedLayoutFor(FigureFrame f,State primary){
  var pawn=f.Pawn;
  var body=BodyVariants53.ForPawn(pawn)??HandPoses.BaseBody;
  var outfit=Clothing59.HandPlacementFor(pawn);
  var worn=Clothing59.StowedApparel(pawn);
  var primaryItem=primary?.Item;
  var primaryAsset=primary?.Asset;
  var cache=carriedMounts.GetValue(pawn,static _=>new CarriedCache());
  var inventory=pawn.inventory?.innerContainer;
  if(cache.Layout is {} previous&&ReferenceEquals(primaryItem,previous.Primary)&&
    ReferenceEquals(primaryAsset,previous.PrimaryAsset)&&
    ReferenceEquals(body,previous.Body)&&ReferenceEquals(outfit,previous.Outfit)&&
    previous.RegistryVersion==EquipmentMountSlots59.Version&&ReferenceEquals(worn,previous.Worn)&&
    (inventory==null?previous.Inventory.Length==0:inventory.SequenceEqual(previous.Inventory)))return previous;
  var contents=inventory?.ToArray()??Array.Empty<Thing>();
  var frame=new EquipmentMountBody59(HandPoses.BaseBody.mesh.bounds,body.mesh.bounds,WaistMovement(outfit));
  var nearby=new List<Bounds>();
  if(outfit!=null)foreach(var part in outfit.Sources.Skip(1))
   nearby.AddRange(MountBands(part.basis));
  var requests=new List<EquipmentMountRequest59>();
  var localById=new Dictionary<string,CarriedMount>(StringComparer.Ordinal);
  var apparelById=new Dictionary<string,Apparel>(StringComparer.Ordinal);
  var wornLocal=new Dictionary<Apparel,Matrix4x4>();
  foreach(var mount in worn){
   var declared=mount.Item.def.GetModExtension<EquipmentMountSlotExtension59>()?.stowedMountSlot;
   var rest=new EquipmentMountAnchor59((Vector3)mount.Rest.GetColumn(3),mount.Rest.rotation);
   bool explicitSlot=EquipmentMountSlots59.TryResolve(declared,frame,out _);
   string slot=explicitSlot?declared:EquipmentMountSlots59.AutomaticLayoutSlot(rest.Position);
   var id=MountKey(mount.Item);
   apparelById.Add(id,mount.Item);
   requests.Add(new(id,slot,anchor=>MountBands(mount.Points.Select(MountTransform(anchor).MultiplyPoint3x4)),
    explicitSlot?null:rest));
  }
  string primarySlot=null;Matrix4x4? primaryLocal=null;
  // Reserve the closed anchor across both hands and storage animation. The
  // existing primary pose alone decides which parts actually draw each phase.
  var primaryKey=primary==null?null:MountKey(primaryItem);
  if(primaryKey!=null)Add(primaryKey,primaryItem,primaryAsset,primary);
  foreach(var item in SharedInventoryMount.OrderedStored(pawn,contents)){
   if(ForWeapon(pawn,item) is not {} asset)continue;
   Add(MountKey(item),item,asset,
     new State{Item=item,Asset=asset});
  }
  var accepted=new HashSet<string>(StringComparer.Ordinal);
  var placements=EquipmentMountSlots59.PlaceCompletedOutfit(frame,requests,nearby,KeepAutomaticMount,fittedLayers:nearby);
  foreach(var resolved in placements){
   accepted.Add(resolved.ItemId);
   if(apparelById.TryGetValue(resolved.ItemId,out var apparel)){
    wornLocal[apparel]=MountTransform(resolved.Placement.Anchor);
    continue;
   }
   var mount=localById[resolved.ItemId];
   localById[resolved.ItemId]=mount with { Local=MatrixFor(mount.Asset,resolved.Placement.Anchor),ClearanceMet=resolved.ClearanceMet };
  }
  foreach(var key in localById.Keys.Where(key=>!accepted.Contains(key)).ToArray())localById.Remove(key);
  if(primaryKey!=null&&localById.Remove(primaryKey,out var main)){
   primarySlot=main.Slot;
   if(main.Slot!=null||localById.Count!=0||wornLocal.Count!=0||primary.FromInventoryMount)primaryLocal=main.Local;
  }
  return cache.Layout=new(primaryItem,primaryAsset,body,outfit,EquipmentMountSlots59.Version,contents,
   localById.Values.ToArray(),worn,wornLocal,primarySlot,primaryLocal);

  // A failed add-on strategy must not erase the actual inventory item.
  void KeepAutomaticMount(string key){
   if(!localById.TryGetValue(key,out var mount))return;
   localById[key]=mount with { Slot=null,Local=AutomaticStow(mount.State) };
   accepted.Add(key);
  }

  Matrix4x4 AutomaticStow(State state)=>
   state.Asset.Sprite==null?EquippedStowMatrix(f,state):SpriteMountFor(f,state).Stowed;

  void Add(string key,Thing item,Asset asset,State state){
   var declared=DeclaredSlot(item,asset);
   var automatic=AutomaticStow(state);
   var automaticAnchor=new EquipmentMountAnchor59((Vector3)automatic.GetColumn(3),automatic.rotation);
   var slot=EquipmentMountSlots59.TryResolve(declared,frame,out var anchor)?declared:null;
   var initial=slot==null?automatic:MatrixFor(asset,anchor);
   var policy=slot??EquipmentMountSlots59.AutomaticLayoutSlot(automaticAnchor.Position);
   localById.Add(key,new(state,slot,initial,false));
   requests.Add(new(key,policy,a=>StoredShape(asset,MatrixFor(asset,a)),
    slot==null?automaticAnchor:null,SupportPreference:a=>StoredSupport(asset,MatrixFor(asset,a))));
  }
 }


 static Matrix4x4 MountTransform(EquipmentMountAnchor59 anchor)=>
  Matrix4x4.TRS(anchor.Position,anchor.Rotation,Vector3.one);

 internal static Matrix4x4 ResolveWornStow(FigureFrame frame,Matrix4x4 body,Apparel item,Matrix4x4 fallback)=>
  CarriedLayoutFor(frame,Pose(frame,body)).WornLocal.GetValueOrDefault(item,fallback);

 static Bounds[] WaistMovement(HandPlacement.Result outfit){
  if(outfit==null)return Array.Empty<Bounds>();
  var diameter=Vector3.one*(outfit.Radius*2);
  return new[]{outfit.MotionLeft,outfit.MotionRight,outfit.RunLeft,outfit.RunRight,outfit.NarrowLeft,outfit.NarrowRight}
   .Select(hand=>new Bounds(hand,diameter)).ToArray();
 }

 static Matrix4x4 MatrixFor(Asset asset,EquipmentMountAnchor59 anchor)=>
  Matrix4x4.TRS(anchor.Position,anchor.Rotation,Vector3.one*asset.Data.scale);
 static string DeclaredSlot(Thing item,Asset asset)=>
  EquipmentMountSlots59.Declaration(asset.Data.stowedMountSlot,asset.Data.defName,item.def.defName,
   item.def.GetModExtension<EquipmentMountSlotExtension59>()?.stowedMountSlot);
 static bool IsClosedPart(Asset asset,string part)=>
  part!=asset.Data.projectile?.partId&&part is not ("round" or "bolt");

 // Scores larger continuous planar contact as an inner layer without inferring
 // category from a Def, a name, or the mesh bounding rectangle.
 static float StoredSupport(Asset asset,Matrix4x4 root){
  var surface=new List<WeaponBackSupport59.Triangle>();
  foreach(var pair in asset.Parts){
   if(!IsClosedPart(asset,pair.Key))continue;
   var part=pair.Value;
   var local=root*part.Rest;
   var points=part.Mesh.basis.Select(local.MultiplyPoint3x4).ToArray();
   for(int index=0;index<part.Mesh.mesh.subMeshCount;index++){
    var triangles=part.Mesh.mesh.GetIndices(index);
    for(int i=0;i+2<triangles.Length;i+=3)
     surface.Add(new(points[triangles[i]],points[triangles[i+1]],points[triangles[i+2]]));
   }
  }
  return -WeaponBackSupport59.Area(surface);
 }

 static IReadOnlyList<Bounds> StoredShape(Asset asset,Matrix4x4 root){
  if(asset.Sprite!=null){
   var bounds=SpriteBounds(asset);
   var box=new Bounds(root.MultiplyPoint3x4(bounds.center),Vector3.zero);
   for(int mask=0;mask<8;mask++)box.Encapsulate(root.MultiplyPoint3x4(new Vector3(
    (mask&1)==0?bounds.min.x:bounds.max.x,(mask&2)==0?bounds.min.y:bounds.max.y,
    (mask&4)==0?bounds.min.z:bounds.max.z)));
   return new[]{box};
  }
  return asset.Parts.Where(pair=>IsClosedPart(asset,pair.Key))
   .SelectMany(pair=>{
    var local=root*pair.Value.Rest;
    return MountBands(pair.Value.Mesh.basis.Select(local.MultiplyPoint3x4));
   }).ToArray();
 }

 // Height slices distinguish the narrow shaft of a weapon from a broad pack.
 // Bounds are rebuilt only on actual inventory, outfit or attachment changes.
 static Bounds[] MountBands(IEnumerable<Vector3> vertices){
  var points=vertices as Vector3[]??vertices.ToArray();
  if(points.Length==0)return Array.Empty<Bounds>();
  const int count=15;
  float low=points.Min(v=>v.y),step=Mathf.Max(.0001f,(points.Max(v=>v.y)-low)/count);
  var bands=new Bounds?[count];
  foreach(var point in points){
   int index=Mathf.Clamp(Mathf.FloorToInt((point.y-low)/step),0,count-1);
   var band=bands[index]??new Bounds(point,Vector3.zero);
   band.Encapsulate(point);
   bands[index]=band;
  }
  return bands.Select((band,index)=>(band,index)).Where(row=>row.band.HasValue).Select(row=>{
   var band=row.band.Value;
   return new Bounds(new Vector3(band.center.x,low+(row.index+.5f)*step,band.center.z),
    new Vector3(band.size.x,step,band.size.z));
  }).ToArray();
 }

 public static object CarriedMountSnapshot(Pawn pawn){
  if(pawn==null||!carriedMounts.TryGetValue(pawn,out var cache)||cache.Layout==null)return Array.Empty<object>();
  return cache.Layout.Mounts.Where(mount=>SharedInventoryMount.IsStored(pawn,mount.Item))
   .Select(mount=>new {id=mount.Item.thingIDNumber,def=mount.Item.def.defName,slot=mount.Slot,
    clear=mount.ClearanceMet,position=new[]{mount.Local.m03,mount.Local.m13,mount.Local.m23},
    orientation=new[]{mount.Local.rotation.x,mount.Local.rotation.y,mount.Local.rotation.z,mount.Local.rotation.w}}).ToArray();
 }

 static void DrawCarriedMounts(FigureFrame f,Matrix4x4 body){
  if(!VisualScope(f.Pawn)||(f.Hidden&FigureParts.Body)==0)return;
  var layout=CarriedLayoutFor(f,Pose(f,body));
  if(layout.Mounts.Length==0)return;
  var cache=carriedMounts.GetValue(f.Pawn,static _=>new CarriedCache());
  var root=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;
  foreach(var mount in layout.Mounts){
   if(!SharedInventoryMount.IsStored(f.Pawn,mount.Item))continue;
   if(mount.Asset.Sprite!=null){
    if(!mount.Asset.Sprite.Failed&&DrawSprite(mount.State,root*mount.Local))mount.State.InventoryDrawFrame=Time.frameCount;
    continue;
   }
   ConfigurePartDrawing(mount.Item.DrawColor,cache.Block,cache.Ink);
   foreach(var part in mount.Asset.Parts){
    if(!IsClosedPart(mount.Asset,part.Key)||!GroundPartReady(part.Value))continue;
    if(DrawPart(part.Value,root*mount.Local*part.Value.Rest,cache.Block,cache.Ink,attached:true)>0)
     mount.State.InventoryDrawFrame=Time.frameCount;
   }
  }
 }
}
