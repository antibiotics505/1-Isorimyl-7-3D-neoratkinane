using UnityEngine;

namespace RatkinFacePlaybackTest;

public readonly record struct EquipmentMountComposition59(EquipmentMountBody59 Body,EquipmentMountPlacement59 Item,
 IReadOnlyList<EquipmentMountPlacement59> Neighbours);
public readonly record struct EquipmentMountOrientation59(Quaternion Rotation,float Preference);

public static partial class EquipmentMountSlots59 {
 public delegate IEnumerable<EquipmentMountOrientation59> CompositionRule(EquipmentMountComposition59 input);
 public const string BackComposition="ratkin.back-diagonal";
 static readonly Dictionary<string,CompositionRule> compositions=new(StringComparer.Ordinal);

 public static void RegisterComposition(string id,CompositionRule rule){
  ArgumentException.ThrowIfNullOrWhiteSpace(id);
  ArgumentNullException.ThrowIfNull(rule);
  compositions.Add(id,rule);Version++;
 }

 static bool Compose(EquipmentMountBody59 body,Prepared item,IReadOnlyList<Bounds> obstacles,
   IReadOnlyList<PlacedMount> siblings,out EquipmentMountPlacement59 placement){
  var slot=item.Slot;
  var existing=new EquipmentMountOrientation59(item.Rest.Anchor.Rotation,0);
  var choices=slot.Composition!=null&&compositions.TryGetValue(slot.Composition,out var rule)?
   rule(new(body,item.Rest,siblings.Select(sibling=>sibling.Placement).ToArray())):new[]{existing};
  placement=default;
  float best=float.PositiveInfinity;
  foreach(var choice in choices){
   var anchor=item.Rest.Anchor with{Rotation=choice.Rotation};
   if(!Valid(anchor)||!float.IsFinite(choice.Preference))continue;
   var proposed=anchor.Equals(item.Rest.Anchor)?item.Rest:new EquipmentMountPlacement59(anchor,item.Item.Shape(anchor));
   if(proposed.Shape==null||proposed.Shape.Count==0||proposed.Shape.Any(box=>!Finite(box.center)||!Finite(box.size)))continue;
   var oriented=item with {Rest=proposed};
   var input=new EquipmentMountClearance59(body,proposed,obstacles,slot.Travel,siblings.Count>0);
   if(!TryPlace(slot,input,offset=>AllowsBackDepth(oriented,offset,siblings),out var current))continue;
   if(slot.Composition==null){placement=current;return true;}
   var offset=current.Anchor.Position-item.Rest.Anchor.Position;
   float score=2.4f*Mathf.Abs(offset.z)+.65f*Mathf.Abs(offset.x)+.65f*Mathf.Abs(offset.y)+choice.Preference;
   if(score>=best)continue;
   best=score;placement=current;
  }
  return float.IsFinite(best);
 }

 static IEnumerable<EquipmentMountOrientation59> RearComposition(EquipmentMountComposition59 input){
  var rotation=input.Item.Anchor.Rotation;
  bool parallel=LongAxis(input.Item.Shape,input.Body.CurrentBody.size.y,out var axis)&&input.Neighbours.Any(other=>
   LongAxis(other.Shape,input.Body.CurrentBody.size.y,out var prior)&&Mathf.Abs(Vector3.Dot(axis,prior))>.94f&&
   input.Item.Shape.Any(part=>other.Shape.Any(otherPart=>ProjectionOverlaps(part,Vector3.zero,otherPart))));
  yield return new(rotation,parallel?.11f:0);
  if(!parallel)yield break;
  foreach(float roll in new[]{12f,-12f,22f,-22f})
   yield return new(Quaternion.AngleAxis(roll,Vector3.forward)*rotation,Mathf.Abs(roll)*.002f);
 }

 static bool LongAxis(IReadOnlyList<Bounds> shape,float bodyHeight,out Vector3 axis){
  axis=Vector3.zero;
  if(shape.Count<3)return false;
  var low=shape[0];var high=shape[0];float width=0;
  foreach(var part in shape){
   if(part.center.y<low.center.y)low=part;
   if(part.center.y>high.center.y)high=part;
   width+=part.size.x;
  }
  var line=high.center-low.center;line.z=0;
  float length=MathF.Sqrt(line.x*line.x+line.y*line.y);
  if(length<bodyHeight*.51f||width/shape.Count>length*.49f)return false;
  axis=line*(1/length);
  return true;
 }
}
