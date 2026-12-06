global using SharedApparel = SharedFigureRuntime.Contracts.ApparelV1;
using System.Runtime.CompilerServices;
using System.Text.Json;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
 sealed record SlotDefinition(string id,bool exclusive,double? layer);
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Part>> baseFits=new();

 static void LoadApparelSlots(){
  foreach(var pack in LoadedModManager.RunningModsListForReading){
   var file=Path.Combine(pack.RootDir,"ClothingAssets59","slots.json");
   ApparelAssetRows59.Read(pack.PackageId,file,element=>{
    var slot=element.Deserialize<SlotDefinition>();
    EquipmentMountSlots59.RegisterOccupancySlot(slot.id,slot.exclusive,slot.layer);
   });
  }
 }

 static bool LoadBaseModel(string root,Definition entry,Asset asset){
  if(entry.occupies!=null){
   if(entry.occupies.Any(string.IsNullOrWhiteSpace)||entry.occupies.Distinct(StringComparer.Ordinal).Count()!=entry.occupies.Length)
    throw new InvalidDataException("A garment must declare distinct slot IDs");
   asset.Occupies=entry.occupies;
  }
  if(entry.baseModel==null)return true;
  var native=DefDatabase<ThingDef>.GetNamedSilentFail(entry.defName)?.apparel;
  if(entry.anchor is not ("body" or "head")||entry.equipmentMount!=null||entry.type is not ("cloth" or "rigid")||
     (asset.Occupies.Length==0&&(native==null||native.bodyPartGroups.NullOrEmpty()||native.layers.NullOrEmpty()))||
     Path.GetFileName(entry.baseModel)!=entry.baseModel)
   throw new InvalidDataException("A base garment requires a local model, a fitting type and native or registered slots");
  asset.BaseModel=ReadFit(root,entry.baseModel,"Clothing59_"+entry.defName+"_BaseModel",entry.anchor,entry.defName,"reference");
  if(asset.BaseModel==null||asset.BaseModel.mesh.subMeshCount!=(entry.surfaces?.Length??1))return false;
  asset.FitType=entry.type;
  if(entry.breastMotion)breastParts.TryAdd(asset.BaseModel,breastMotionMarker);
  return true;
 }
 static bool NativeHeadLayer(ApparelLayerDef layer)=>
  layer==ApparelLayerDefOf.Overhead||layer==ApparelLayerDefOf.EyeCover;

 internal static int NativeLayerOrder(ThingDef def){
  var layers=def.apparel.layers;
  return layers.Count==0?0:layers.Max(layer=>layer.drawOrder);
 }

 static double FittingLayer(Asset asset,ThingDef def,Part part=null){
  var native=def.apparel.layers;
  if(native.Any(NativeHeadLayer)&&native.Any(layer=>!NativeHeadLayer(layer))){
   bool head=(part??asset.BaseModel??asset.Fits.Values.FirstOrDefault())?.anchor=="head";
   // A higher layer on another part of the body does not bind this surface.
   // Slot IDs still participate in native occupancy validation.
   return native.Where(layer=>NativeHeadLayer(layer)==head).Max(layer=>layer.drawOrder);
  }
  return EquipmentMountSlots59.DeclaredClothingLayer(asset.Occupies)??NativeLayerOrder(def);
 }

 internal static void RegisterSharedApparel(ThingDef race)=>SharedApparel.Register(race,
    ()=>Enabled&&PlaybackMod.Ready&&PlaybackMod.Enabled,
    def=>assets.TryGetValue(def.defName,out var asset)?asset.Occupies:null,Draw);

 static Part FitBaseModel(Asset asset,Part body,Part region=null){
  var source=region??asset.BaseModel;
  // A head-local base starts in the shared head binding. Assembly uses that
  // actual head and material surface after the outfit has been resolved.
  if(source.anchor=="head")return source;
  var reference=BodyVariants53.ReferenceBody("Thin");
  if(reference==null||body==null)return null;
  return baseFits.GetOrCreateValue(source).GetValue(body,destination=>{
   bool rigid=asset.FitType=="rigid";
   var (points,normals)=SharedApparel.FitBaseModel(source.basis,source.normals,source.mesh.bounds,
    reference.mesh.bounds,destination.mesh.bounds,rigid,ReferenceEquals(reference,destination));
   if(points==null)return null;
   var fit=ReferenceEquals(points,source.basis)?source:
    new Part(source,points,normals,source.mesh.name+"_AutomaticBody");
   if(!rigid){
    var flexible=asset.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
    fit=CapeCollarCoverage59.FitCoveringLayer(fit,destination,flexible);
   }
   if(FollowsBreast(source))breastParts.TryAdd(fit,breastMotionMarker);
   return fit;
  });
 }
}
