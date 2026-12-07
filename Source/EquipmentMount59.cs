using System.Text.Json;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// All socket data here is equipment-local. EquipmentHands still receives world coordinates.
public readonly record struct ApparelGripSocket(Vector3 Contact,Vector3 Palm,float RadiusOffset){
 internal EquipmentGrip World(Matrix4x4 pose,float radius){
  var dir=Palm.normalized;
  return new EquipmentGrip(pose.MultiplyPoint3x4(Contact-dir*(radius*RadiusOffset)),pose.MultiplyVector(dir).normalized);
 }
}
public struct HeldApparelPose {
 public Matrix4x4 Mount;
 public ApparelGripSocket? Left,Right;
}
public static class HeldApparelAnimations {
 public delegate void Animator(FigureFrame figure,Apparel item,ref HeldApparelPose pose);
 static readonly Dictionary<string,Animator> byDef=new();
 public static void Register(string defName,Animator animate){
  ArgumentNullException.ThrowIfNull(animate);
  lock(byDef) byDef.Add(defName,animate);
 }
 internal static bool TryGet(string defName,out Animator animate){
  lock(byDef) return byDef.TryGetValue(defName,out animate);
 }
}

// Registered apparel with a rigid in-hand / back mount. The original game
// drawer still handles native pawns, 2D, and unsupported outfits.
static partial class Clothing59 {
 internal readonly record struct WornMount(Apparel Item,Matrix4x4 Rest,Vector3[] Points);

 internal static WornMount[] StowedApparel(Pawn pawn)=>
  Scoped(pawn)&&pawn.apparel!=null&&!Fallback(pawn)?Get(pawn).StowedMounts:Array.Empty<WornMount>();

 sealed class EquipmentMount {
  public sealed class GripData {
   public float[] contact{get;set;}
   public float[] palm{get;set;}
   public float radiusOffset{get;set;}
  }
  public sealed class Data {
   public float[] heldPosition{get;set;}
   public float[] heldRotation{get;set;}
   public float[] stowedPosition{get;set;}
   public float[] stowedRotation{get;set;}
   public int[] heldSlots{get;set;}
   public int[] stowedSlots{get;set;}
   public string ideologyEmblem{get;set;}
   public GripData left{get;set;}
   public GripData right{get;set;}
  }
  readonly Matrix4x4 heldPose,stowedPose;
  readonly ApparelGripSocket? left,right;
  readonly int[] heldSlots,stowedSlots;
  readonly Mesh emblem;
  readonly Material emblemMaterial;
  readonly MaterialPropertyBlock emblemProperties;

  static Vector3 ReadVector(float[] value){
   if(value==null||value.Length!=3||!value.All(float.IsFinite))throw new InvalidDataException("Expected three finite equipment coordinates");
   return new(value[0],value[1],value[2]);
  }
  static ApparelGripSocket? ReadGrip(GripData data){
    if(data==null)return null;
    var palm=ReadVector(data.palm);
    if(palm.sqrMagnitude<1e-8f||!float.IsFinite(data.radiusOffset))throw new InvalidDataException("Invalid authored grip");
    return new ApparelGripSocket(ReadVector(data.contact),palm.normalized,data.radiusOffset);
  }
  public EquipmentMount(string path){
   var data=JsonSerializer.Deserialize<Data>(File.ReadAllText(path));
   heldPose=Matrix4x4.TRS(ReadVector(data.heldPosition),Quaternion.Euler(ReadVector(data.heldRotation)),Vector3.one);
   stowedPose=Matrix4x4.TRS(ReadVector(data.stowedPosition),Quaternion.Euler(ReadVector(data.stowedRotation)),Vector3.one);
   left=ReadGrip(data.left);right=ReadGrip(data.right);
   heldSlots=data.heldSlots;stowedSlots=data.stowedSlots;
   StowedSlotIdentity=JsonSerializer.Serialize(stowedSlots);
   if(data.ideologyEmblem!=null){
    if(data.ideologyEmblem!=Path.GetFileName(data.ideologyEmblem))throw new InvalidDataException("Invalid equipment emblem path");
    var part=new Part(Path.Combine(Path.GetDirectoryName(path),data.ideologyEmblem),new MeshInfo{name="Equipment ideology print",anchor="body"});
    emblem=part.mesh;
    emblemMaterial=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackAlpha").Shader);
    emblemMaterial.SetFloat("_HasTexture",1);emblemMaterial.SetFloat("_Opacity",1);emblemMaterial.SetFloat("_RecolorKind",4);
    emblemMaterial.SetVector("_UvST",new Vector4(0,0,1,1));emblemProperties=new MaterialPropertyBlock();
   }
  }
  readonly System.Runtime.CompilerServices.ConditionalWeakTable<Part,Vector3[]> stowedVertexCache=new();
  internal string StowedSlotIdentity {get;}
  public Matrix4x4 StowedPose=>stowedPose;
  public Vector3[] StowedVertices(Part part)=>stowedVertexCache.GetValue(part,p=>{
   var basis=p.basis;
   var seen=new bool[basis.Length];
   int count=0;
   for(int slot=0;slot<p.Topology.Length;slot++){
    if(!ShowsSlot(false,slot))continue;
    var indices=p.Topology[slot];
    for(int i=0;i<indices.Length;i++){
     int idx=indices[i];
     if((uint)idx<(uint)seen.Length&&!seen[idx]){seen[idx]=true;count++;}
    }
   }
   var result=new Vector3[count];
   int at=0;
   for(int slot=0;slot<p.Topology.Length;slot++){
    if(!ShowsSlot(false,slot))continue;
    var indices=p.Topology[slot];
    for(int i=0;i<indices.Length;i++){
     int idx=indices[i];
     if((uint)idx<(uint)seen.Length&&seen[idx]){seen[idx]=false;result[at++]=basis[idx];}
    }
   }
   return result;
  });

  public bool ShowsSlot(bool held,int sub){
   var slots=held?heldSlots:stowedSlots;
   return slots==null||Array.IndexOf(slots,sub)>=0;
  }
  public void DrawEmblem(Pawn pawn,Matrix4x4 matrix){
   if(emblem==null||!ModsConfig.IdeologyActive||pawn.Ideo?.Icon is not { } icon||icon==BaseContent.BadTex)return;
   var c=pawn.Ideo.Color;
   emblemProperties.SetTexture("_MainTex",icon);emblemProperties.SetVector("_HairTone",new Vector4(c.r,c.g,c.b,1));
   DrawMountedPart(emblem,matrix,emblemMaterial,0,emblemProperties);
  }
  // Original CompExtraDrawer.ShouldShowOnArm and standing back branch, verified
  // with the installed original on the same pawn in both states.
  public bool Pose(FigureFrame frame,Item item,Matrix4x4 body,out Matrix4x4 matrix,out bool held,out HeldApparelPose authored){
   var p=frame.Pawn;
   held=!frame.Dead&&!frame.Lying&&!p.Downed&&
    (p.Drafted||p.InAggroMentalState||p.CurJob?.def.alwaysShowWeapon==true||p.mindState.duty?.def.alwaysShowWeapon==true);
   authored=new HeldApparelPose{Mount=held?heldPose:stowedPose,Left=held?left:null,Right=held?right:null};
   if(held&&HeldApparelAnimations.TryGet(item.Apparel.def.defName,out var animate)){
    if(item.AnimationFrame!=Time.frameCount){
     animate(frame,item.Apparel,ref authored);
     item.AnimationPose=authored;item.AnimationFrame=Time.frameCount;
    }else authored=item.AnimationPose;
   }
   matrix=body*authored.Mount;
   if(!frame.BodyShown||frame.Carried||frame.Dead||(!held&&p.GetPosture()!=PawnPosture.Standing))return false;
   if(!held)matrix=body*WeaponEquipment59.ResolveWornStow(frame,body,item.Apparel,stowedPose);
   return true;
  }
 }
 static void DrawMountedPart(Mesh mesh,Matrix4x4 matrix,Material material,int submesh,MaterialPropertyBlock properties){
  // This is a rigid prop. Shader-side body elasticity would move the image
  // away from the world-space handle after the hand had been positioned.
  properties.SetVector("_Elastic52",Vector4.zero);
  Graphics.DrawMesh(mesh,matrix,material,0,null,submesh,properties);
 }
 internal static EquipmentGrips ResolveEquipmentHands(FigureFrame frame,Matrix4x4 body){
  EquipmentGrips apparel=default;
  if(Scoped(frame.Pawn)&&frame.Pawn.apparel!=null&&!Fallback(frame.Pawn)){
   var outfit=Get(frame.Pawn);
   if(outfit.Hands!=null)foreach(var item in outfit.MountedItems){
    if(!item.Asset.Mount.Pose(frame,item,body,out var pose,out bool held,out var authored)||!held||
       (!authored.Left.HasValue&&!authored.Right.HasValue))continue;
    apparel=new EquipmentGrips(item.Apparel,authored.Left?.World(pose,outfit.Hands.Radius),authored.Right?.World(pose,outfit.Hands.Radius));
    break;
   }
  }
  return WeaponEquipment59.Merge(frame,apparel,WeaponEquipment59.Resolve(frame,body));
 }
 static void InstallEquipmentMounts(Harmony harmony){
  EquipmentHands.Resolve=ResolveEquipmentHands;
  var type=AccessTools.TypeByName("NewRatkin.CompExtraDrawer");
  if(type!=null)harmony.Patch(AccessTools.DeclaredMethod(type,"CompDrawWornExtras"),
   prefix:new HarmonyMethod(typeof(Clothing59),nameof(DrawNativeEquipment)));
 }
 static bool DrawNativeEquipment(ThingComp __instance){
  if(!Api.Dev.View3DActive||__instance.parent is not Apparel apparel||apparel.Wearer is not { } p||!Scoped(p))return true;
  return ShowsNativeItem(p,apparel)&&(!assets.TryGetValue(apparel.def.defName,out var asset)||asset.Mount==null);
 }
}
