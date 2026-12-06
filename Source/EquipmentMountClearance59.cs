using UnityEngine;

namespace RatkinFacePlaybackTest;

// Bounds are in the same body-local space as the resolved anchor, after rotation.
public readonly record struct EquipmentMountPlacement59(EquipmentMountAnchor59 Anchor,IReadOnlyList<Bounds> Shape);
public readonly record struct EquipmentMountRequest59(string ItemId,string SlotId,
 Func<EquipmentMountAnchor59,IReadOnlyList<Bounds>> Shape,EquipmentMountAnchor59? ExistingAnchor=null,float? OverlapPreference=null,Func<EquipmentMountAnchor59,float> SupportPreference=null);
public readonly record struct EquipmentMountResult59(string ItemId,string SlotId,EquipmentMountPlacement59 Placement,bool ClearanceMet);
public readonly record struct EquipmentMountClearance59(EquipmentMountBody59 Body,EquipmentMountPlacement59 Item,
 IReadOnlyList<Bounds> Neighbours,Vector3 Travel,bool HasOtherMounts);

public static partial class EquipmentMountSlots59 {
 public delegate IEnumerable<Vector3> ClearanceRule(EquipmentMountClearance59 input);
 public const string BackClearance="ratkin.back-offset";
 public const string SideClearance="ratkin.waist-offset";
 const string AutoSide="ratkin.auto-waist";
 internal static string AutomaticLayoutSlot(Vector3 anchor)=>
  anchor.z<-.12f&&-anchor.z>=Mathf.Abs(anchor.x)*.52f?BackSlot:AutoSide;
 sealed record PlacedMount(Slot Slot,float Preference,EquipmentMountPlacement59 Placement);
 sealed record Prepared(EquipmentMountRequest59 Item,Slot Slot,EquipmentMountPlacement59 Rest,float Preference);
 static readonly Dictionary<string,ClearanceRule> clearanceRules=new(StringComparer.Ordinal);

 public static bool TryGetSlot(string slotId,out string areaId,out string exclusivePoint){
  areaId=exclusivePoint=null;
  if(slotId==null||!slots.TryGetValue(slotId,out var slot))return false;
  areaId=slot.Area;exclusivePoint=slot.ExclusivePoint;return true;
 }

 public static void RegisterClearance(string id,ClearanceRule rule){
  ArgumentException.ThrowIfNullOrWhiteSpace(id);
  ArgumentNullException.ThrowIfNull(rule);
  clearanceRules.Add(id,rule);Version++;
 }

 // Travel is the maximum absolute X/Y/Z offset in body space. Only explicit
 // exclusive points participate in the slot conflict check.
 public static void RegisterSlot(string slotId,string ruleId,EquipmentMountAnchor59 anchor,
   string areaId,string clearanceId,Vector3 travel,string exclusivePoint=null)=>
  RegisterSlot(slotId,ruleId,anchor,areaId,clearanceId,travel,exclusivePoint,null);

 public static void RegisterSlot(string slotId,string ruleId,EquipmentMountAnchor59 anchor,
   string areaId,string clearanceId,Vector3 travel,string exclusivePoint,string compositionId){
  ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
  ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
  ArgumentException.ThrowIfNullOrWhiteSpace(areaId);
  ArgumentException.ThrowIfNullOrWhiteSpace(clearanceId);
  if(exclusivePoint!=null)ArgumentException.ThrowIfNullOrWhiteSpace(exclusivePoint);
  if(compositionId!=null)ArgumentException.ThrowIfNullOrWhiteSpace(compositionId);
  if(!Valid(anchor)||!Finite(travel)||travel.x<0f||travel.y<0f||travel.z<0f)
   throw new ArgumentException("Invalid mount anchor or travel");
  AddSlot(slotId,new Slot(anchor,ruleId,areaId,clearanceId,travel,exclusivePoint,compositionId));
 }

 // Caller supplies currently established items, including hidden attachments.
 // Additional bounds can describe clothing or articulation keep-out space;
 // these never own or reserve an exclusive mount point.
 public static IReadOnlyList<EquipmentMountResult59> Place(EquipmentMountBody59 body,
    IEnumerable<EquipmentMountRequest59> requests,IReadOnlyList<Bounds> nearby)=>
  Place(body,requests,nearby,null);

 internal static IReadOnlyList<EquipmentMountResult59> Place(EquipmentMountBody59 body,
    IEnumerable<EquipmentMountRequest59> requests,IReadOnlyList<Bounds> nearby,Action<string> onPlacementFault){
  ArgumentNullException.ThrowIfNull(requests);
  ArgumentNullException.ThrowIfNull(nearby);
  var occupiedPoints=new HashSet<string>(StringComparer.Ordinal);
  var usedItems=new HashSet<string>(StringComparer.Ordinal);
  var obstacles=new List<Bounds>(nearby);
  var results=new List<EquipmentMountResult59>();
  var placed=new List<PlacedMount>();
  var prepared=new List<Prepared>();
  foreach(var item in requests.OrderBy(item=>item.ItemId,StringComparer.Ordinal)){
   if(string.IsNullOrWhiteSpace(item.ItemId)||!usedItems.Add(item.ItemId)||
    !TryResolve(item.SlotId,body,out var anchor))continue;
   try{
    anchor=item.ExistingAnchor??anchor;
    var shape=item.Shape?.Invoke(anchor);
    if(shape==null||shape.Count==0||shape.Any(box=>!Finite(box.center)||!Finite(box.size)))continue;
    var rest=new EquipmentMountPlacement59(anchor,shape);
    var slot=slots[item.SlotId];
    float preference=slot.Clearance==BackClearance?item.OverlapPreference??
     item.SupportPreference?.Invoke(anchor)??VisibilityCost(shape):0;
    prepared.Add(new(item,slot,rest,float.IsFinite(preference)?preference:0));
   }catch(Exception error) when(error is not OutOfMemoryException){
    AssetCompatibility.Fault("weapon mount geometry",item.SlotId,error);
   }
  }

  // Keep other regions and exclusive points in identity order. Within a
  // shared rear area, suitable support surfaces sit close when silhouettes coincide.
  var ranked=prepared.Where(IsRankedBack).GroupBy(entry=>entry.Slot.Area)
   .ToDictionary(group=>group.Key,group=>new Queue<Prepared>(group.OrderBy(entry=>entry.Preference)));
  foreach(var entry in prepared){
   var item=IsRankedBack(entry)?ranked[entry.Slot.Area].Dequeue():entry;
   var slot=item.Slot;
   if(slot.ExclusivePoint is { } point&&occupiedPoints.Contains(point))continue;
   try{
    var siblings=slot.Area==null?Array.Empty<PlacedMount>():placed.Where(other=>other.Slot.Area==slot.Area).ToArray();
    bool clear=Compose(body,item,obstacles,siblings,out var placement);
    if(!clear)placement=item.Rest;
    if(slot.ExclusivePoint!=null)occupiedPoints.Add(slot.ExclusivePoint);
    results.Add(new(item.Item.ItemId,item.Item.SlotId,placement,clear));
    obstacles.AddRange(placement.Shape);
    if(slot.Area!=null)placed.Add(new(slot,item.Preference,placement));
   }catch(Exception error) when(error is not OutOfMemoryException){
    AssetCompatibility.Fault("weapon mount placement",item.Item.SlotId,error);
    onPlacementFault?.Invoke(item.Item.ItemId);
   }
  }
  return results;
 }

 static bool IsRankedBack(Prepared item)=>item.Slot.Clearance==BackClearance&&item.Slot.ExclusivePoint==null;

 // Penalize breadth and depth relative to vertical reach. This uses the
 // actual oriented shape, so the same mesh can pack differently at another slot.
 static float VisibilityCost(IReadOnlyList<Bounds> shape){
  float low=float.PositiveInfinity,high=float.NegativeInfinity,breadth=0,solid=0;
  foreach(var part in shape){
   low=Math.Min(low,part.min.y);high=Math.Max(high,part.max.y);
   breadth=Math.Max(breadth,part.size.x);
   solid=Math.Max(solid,part.size.z);
  }
  return (breadth+solid)/Math.Max(.004f,high-low);
 }

 static bool AllowsBackDepth(Prepared item,Vector3 offset,IReadOnlyList<PlacedMount> siblings){
  if(item.Slot.Clearance!=BackClearance)return true;
  foreach(var other in siblings){
   if(other.Slot.Clearance!=BackClearance||other.Preference>=item.Preference||
    item.Rest.Anchor.Position.z+offset.z<=other.Placement.Anchor.Position.z-.004f)continue;
   if(item.Rest.Shape.Any(part=>other.Placement.Shape.Any(against=>ProjectionOverlaps(part,offset,against))))return false;
  }
  return true;
 }

 static bool ProjectionOverlaps(Bounds part,Vector3 shift,Bounds other){
  var delta=part.center+shift-other.center;
  var limit=part.extents+other.extents;
  return Mathf.Abs(delta.x)<limit.x+.004f&&Mathf.Abs(delta.y)<limit.y+.004f;
 }

 static bool TryPlace(Slot slot,EquipmentMountClearance59 input,Func<Vector3,bool> order,out EquipmentMountPlacement59 placement){
  placement=default;
  var offsets=slot.Clearance==null?new[]{Vector3.zero}:
   clearanceRules.TryGetValue(slot.Clearance,out var rule)?rule(input):Array.Empty<Vector3>();
  foreach(var offset in offsets){
   if(!Finite(offset)||Mathf.Abs(offset.x)>input.Travel.x||Mathf.Abs(offset.y)>input.Travel.y||
    Mathf.Abs(offset.z)>input.Travel.z)continue;
   if(input.Item.Shape.Any(part=>input.Neighbours.Any(other=>Intersects(part,offset,other)))||!order(offset))continue;
   placement=new(input.Item.Anchor with {Position=input.Item.Anchor.Position+offset},
    input.Item.Shape.Select(part=>new Bounds(part.center+offset,part.size)).ToArray());
   return true;
  }
  return false;
 }

 static bool Finite(Vector3 p)=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z);

 static bool Intersects(Bounds part,Vector3 shift,Bounds other){
  const float gap=.004f;
  var distance=part.center+shift-other.center;
  var limit=part.extents+other.extents;
  return Mathf.Abs(distance.x)<limit.x+gap&&Mathf.Abs(distance.y)<limit.y+gap&&
   Mathf.Abs(distance.z)<limit.z+gap;
 }

 // Back: favour stagger across the torso before adding depth.
 static readonly int[] DepthOnlyOrder={0,1,2,3,4};
 static readonly int[] StaggeredDepthOrder={2,3,1,4,0};
 static IEnumerable<Vector3> BackOffsets(EquipmentMountClearance59 input){
  var travel=input.Travel;
  for(int depth=0;depth<=3;depth++)
   foreach(int offset in depth>0&&input.HasOtherMounts?StaggeredDepthOrder:DepthOnlyOrder){
    var next=new Vector3(travel.x*offset/4,0,-travel.z*depth/3);
    yield return next;
    if(offset!=0)yield return new Vector3(-next.x,next.y,next.z);
   }
 }

 // Waist: preserve arm clearance by moving down first and staying on the same
 // side. Walk-space or other keep-outs supplied by the caller still apply.
 static IEnumerable<Vector3> WaistOffsets(EquipmentMountClearance59 input){
  var travel=input.Travel;
  var side=input.Item.Anchor.Position.x<0?-1f:1f;
  for(int lateral=0;lateral<=3;lateral++)
   for(int drop=0;drop<=4;drop++)
   {
    var offset=new Vector3(side*travel.x*lateral/3,-travel.y*drop/4,0);
    var movement=input.Body.Movement;
    if(movement==null||!input.Item.Shape.Any(part=>movement.Any(other=>Intersects(part,offset,other))))
     yield return offset;
   }
 }
}
