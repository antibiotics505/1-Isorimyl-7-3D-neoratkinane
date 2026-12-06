using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// Item declarations refer to a role on the body. Slot rules receive no weapon category.
public sealed class EquipmentMountSlotExtension59 : DefModExtension {
 public string stowedMountSlot;
}

public readonly record struct EquipmentMountAnchor59(Vector3 Position, Quaternion Rotation);
public readonly record struct EquipmentMountBody59(Bounds ReferenceBody,Bounds CurrentBody,IReadOnlyList<Bounds> Movement=null);

public static partial class EquipmentMountSlots59 {
 public delegate EquipmentMountAnchor59 FitRule(EquipmentMountAnchor59 anchor, EquipmentMountBody59 body);

 public const string BodyRelativeRule="ratkin.body-relative";
 public const string BackSlot="ratkin.back";
 sealed record Slot(EquipmentMountAnchor59 Anchor,string Rule,string Area=null,string Clearance=null,Vector3 Travel=default,string ExclusivePoint=null,string Composition=null);
 internal static int Version {get;private set;}
 static readonly Dictionary<string,FitRule> rules=new(StringComparer.Ordinal);
 static readonly Dictionary<string,Slot> slots=new(StringComparer.Ordinal);
 internal static int OccupancyRevision=>SharedApparel.Revision();

 public static void RegisterOccupancySlot(string slotId,bool exclusive)=>RegisterOccupancySlot(slotId,exclusive,null);
 public static void RegisterOccupancySlot(string slotId,bool exclusive,double? layer)=>
  SharedApparel.RegisterSlot(slotId,exclusive,layer);
 internal static double? DeclaredClothingLayer(IEnumerable<string> slots)=>SharedApparel.DeclaredLayer(slots);

 static EquipmentMountSlots59(){
  RegisterRule(BodyRelativeRule,FitToBody);
  RegisterClearance(BackClearance,BackOffsets);
  RegisterClearance(SideClearance,WaistOffsets);
  RegisterComposition(BackComposition,RearComposition);
  // Reference mount from the authored ordinary crossbow. Only opt-in items use it.
  RegisterSlot(BackSlot,BodyRelativeRule,
   new EquipmentMountAnchor59(new Vector3(.054274135f,.49631616f,-.28f),Quaternion.Euler(18.615692f,-90f,90f)),
   "ratkin.back-area",BackClearance,new Vector3(.22f,0,.105f),null,BackComposition);
  RegisterSlot(AutoSide,BodyRelativeRule,new EquipmentMountAnchor59(Vector3.zero,Quaternion.identity),
   "ratkin.waist-area",SideClearance,new Vector3(.14f,.12f,0));
 }

 public static void RegisterRule(string ruleId,FitRule fit){
  ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
  ArgumentNullException.ThrowIfNull(fit);
  rules.Add(ruleId,fit);Version++;
 }

 public static void RegisterSlot(string slotId,string ruleId,EquipmentMountAnchor59 anchor){
  ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
  ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
  if(!Valid(anchor))throw new ArgumentException("Invalid mount anchor",nameof(anchor));
  AddSlot(slotId,new Slot(anchor,ruleId));
 }

 static void AddSlot(string slotId,Slot slot){
  slots.Add(slotId,slot);
  Version++;
 }

 static bool Valid(EquipmentMountAnchor59 anchor){
  var p=anchor.Position;
  var q=anchor.Rotation;
  return float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z)&&
   float.IsFinite(q.x)&&float.IsFinite(q.y)&&float.IsFinite(q.z)&&float.IsFinite(q.w)&&
   (q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w) is >1e-8f and <float.PositiveInfinity;
 }

 static EquipmentMountAnchor59 FitToBody(EquipmentMountAnchor59 anchor,EquipmentMountBody59 body){
  var reference=body.ReferenceBody;
  var current=body.CurrentBody;
  var size=reference.size;
  if(size.x<=0||size.y<=0||size.z<=0)return anchor;
  var relative=anchor.Position-reference.center;
  var next=current.size;
  return anchor with { Position=current.center+Vector3.Scale(relative,
   new Vector3(next.x/size.x,next.y/size.y,next.z/size.z)) };
 }

 internal static string Declaration(string authoredSlot,string assetDef,string itemDef,string extensionSlot)=>
  string.Equals(assetDef,itemDef,StringComparison.Ordinal)?authoredSlot??extensionSlot:extensionSlot;

 internal static bool TryResolve(string slotId,EquipmentMountBody59 body,out EquipmentMountAnchor59 anchor){
  anchor=default;
  if(slotId==null||!slots.TryGetValue(slotId,out var slot)||!rules.TryGetValue(slot.Rule,out var fit)||
   (slot.Clearance!=null&&!clearanceRules.ContainsKey(slot.Clearance))||
   (slot.Composition!=null&&!compositions.ContainsKey(slot.Composition)))return false;
  try{
   var candidate=fit(slot.Anchor,body);
   if(!Valid(candidate))return false;
   var q=candidate.Rotation;
   var length=MathF.Sqrt(q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w);
   anchor=candidate with {Rotation=new Quaternion(q.x/length,q.y/length,q.z/length,q.w/length)};
   return true;
  }catch(Exception error) when(error is not OutOfMemoryException){
   AssetCompatibility.Fault("weapon mount slot",slotId,error);
   return false;
  }
 }
}
