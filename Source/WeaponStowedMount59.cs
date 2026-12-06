using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 sealed record RearMountProfile(Matrix4x4 Local,Vector3 Centre,Vector3 Outward,float Low,bool Waist,Vector3[] Samples);
 sealed record RearMountFit(Asset Asset,HandPlacement.Result Outfit,Matrix4x4 Local);
 static readonly Dictionary<Asset,RearMountProfile> rearMountProfiles=new();

 // This observation is the resolved attachment for the item, independent of draw masks.
 public static bool TryGetStowedMountSlot(Pawn pawn,Thing item,out string slotId){
  slotId=null;
  if(pawn==null||item==null||!VisualScope(pawn))return false;
  if(!ReferenceEquals(pawn.equipment?.Primary,item)){
   if(!SharedInventoryMount.IsStored(pawn,item)||!carriedMounts.TryGetValue(pawn,out var cache))return false;
   slotId=cache.Layout?.Mounts.FirstOrDefault(mount=>ReferenceEquals(mount.Item,item))?.Slot;
   return slotId!=null;
  }
  if(!states.TryGetValue(pawn,out var s)||
   s.Frame!=Time.frameCount||!ReferenceEquals(s.Item,item)||!ReloadCurrent(pawn,s))return false;
  slotId=s.Pose.ResolvedStowedMountSlot;
  return slotId!=null;
 }

 static Matrix4x4 EquippedStowMatrix(FigureFrame f,State s){
  var asset=s.Asset;
  if(!modernEquipped||asset.Sprite!=null)return asset.Stowed;
  if(!rearMountProfiles.TryGetValue(asset,out var profile)){
   profile=BuildRearMountProfile(asset);
   rearMountProfiles.Add(asset,profile);
  }
  if(profile==null)return asset.Stowed; // Preserve the accepted melee waist/sheath poses.
  var fit=Clothing59.HandPlacementFor(f.Pawn);
  if(s.RearFit is { } cached&&cached.Asset==asset&&ReferenceEquals(cached.Outfit,fit))return cached.Local;
  var local=profile.Local;
  var body=fit?.Sources is {Length:>0} available?available[0].mesh.bounds:HandPoses.BaseBody.mesh.bounds;
  float lowTarget=body.min.y+body.size.y*.13f;
  float centreMin=body.min.y+body.size.y*(profile.Waist?.47f:.24f);
  float height=Mathf.Max(lowTarget-profile.Low,Mathf.Clamp(profile.Centre.y,centreMin,body.min.y+body.size.y*.82f)-profile.Centre.y);
  float clearance=0;
  if(fit?.Sources is {Length:>0} sources){
   // Reuse the outfit's immutable envelopes. The most restrictive contact
   // sample sets the closest safe position, not only an outward correction.
   var supports=sources.Select(AutomaticClothingFit59.Envelope).ToArray();
   float closest=float.NegativeInfinity;
   foreach(var point in profile.Samples){
    var p=point+Vector3.up*height;
    var radial=new Vector3(p.x,0,p.z);float distance=radial.magnitude;
    if(distance<1e-5f)continue;
    float along=Vector3.Dot(radial/distance,profile.Outward);
    if(along<.45f)continue;
    float radius=0;
    foreach(var support in supports)radius=Mathf.Max(radius,support.SurfaceRadius(p));
    if(radius>.025f)closest=Mathf.Max(closest,(radius-distance-.008f)/along);
   }
   if(float.IsFinite(closest))clearance=Mathf.Clamp(closest,-(profile.Waist?.24f:.10f)*fit.Scale,.12f*fit.Scale);
  }
  local=Matrix4x4.Translate(Vector3.up*height+profile.Outward*clearance)*local;
  s.RearFit=new RearMountFit(asset,fit,local);return local;
 }
 static RearMountProfile BuildRearMountProfile(Asset a){
  var origin=(Vector3)a.Stowed.GetColumn(3);
  bool rear=origin.z<=-.12f&&-origin.z>=Mathf.Abs(origin.x)*.52f;
  bool waist=!rear&&Mathf.Abs(origin.x)>.14f&&DefDatabase<ThingDef>.GetNamedSilentFail(a.Data.defName)?.IsRangedWeapon==true;
  if(!rear&&!waist)return null;
  var all=new List<Vector3>();
  foreach(var pair in a.Parts){
   if(pair.Key==a.Data.projectile?.partId||pair.Key is "round" or "bolt")continue;
   var part=pair.Value;
   foreach(var vertex in part.Mesh.basis)all.Add(part.Rest.MultiplyPoint3x4(vertex));
  }
  if(all.Count==0)return null;
  var bounds=new Bounds(all[0],Vector3.zero);
  foreach(var pt in all)bounds.Encapsulate(pt);
  // Forward is the same model-local direction already used for held aim.
  var axis=a.Parts[a.Data.mainPart].Rest.MultiplyVector(a.Forward).normalized;
  if(axis.sqrMagnitude<.5f)return null;
  var centre=a.Stowed.MultiplyPoint3x4(bounds.center);
  var local=a.Stowed;
  if(rear){
   var original=a.Stowed.MultiplyVector(axis).normalized;
   var slide=new Vector3(original.x,original.y,0);
   if(slide.y>0)slide=-slide;
   float minimum=float.PositiveInfinity,maximum=float.NegativeInfinity;
   foreach(var p in all){
    float q=Vector3.Dot(axis,p);
    minimum=Mathf.Min(minimum,q);maximum=Mathf.Max(maximum,q);
   }
   float length=(maximum-minimum)*a.Data.scale;
   float maxVertical=Mathf.Clamp(HandPoses.BaseBody.mesh.bounds.size.y*.68f/Mathf.Max(.0001f,length),.49f,1);
   float lateral=Mathf.Min(.87f,Mathf.Max(Mathf.Abs(slide.x),Mathf.Sqrt(1-maxVertical*maxVertical)))*Mathf.Sign(slide.x);
   var down=new Vector3(lateral,-Mathf.Sqrt(1-lateral*lateral),0);
   var rotation=Quaternion.FromToRotation(original,down);
   local=Matrix4x4.Translate(centre)*Matrix4x4.Rotate(rotation)*Matrix4x4.Translate(-centre)*a.Stowed;
  }
  var outward=waist?Vector3.right*Mathf.Sign(origin.x):new Vector3(origin.x,0,origin.z).normalized;
  // Per-height contact-side support of the rotated assembly, including
  // magazine/barrel group/sheath rest. Enough to fit the silhouette without
  // querying every vertex for every outfit.
  const int bands=17;
  Bounds fitBounds=new Bounds(local.MultiplyPoint3x4(all[0]),Vector3.zero);
  for(int i=1;i<all.Count;i++)fitBounds.Encapsulate(local.MultiplyPoint3x4(all[i]));
  var nearest=new float[bands];
  var points=new Vector3[bands];
  Array.Fill(nearest,float.PositiveInfinity);
  foreach(var pt in all){
   var p=local.MultiplyPoint3x4(pt);
   int band=Mathf.Clamp(Mathf.FloorToInt((p.y-fitBounds.min.y)/Mathf.Max(.0001f,fitBounds.size.y)*(bands-1)),0,bands-1);
   float projection=Vector3.Dot(p,outward);
   if(projection>=nearest[band])continue;
   nearest[band]=projection;points[band]=p;
  }
  return new RearMountProfile(local,centre,outward,fitBounds.min.y,waist,points.Where((_,i)=>float.IsFinite(nearest[i])).ToArray());
 }
}
