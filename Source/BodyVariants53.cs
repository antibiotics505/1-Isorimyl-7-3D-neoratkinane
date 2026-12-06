using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Shared immutable meshes/materials. Native body/equipment semantics stay unchanged.
static class BodyVariants53 {
 static Part thin,hulk,fat,adultThin,child;static Material hulkSkin,fatSkin,thinSkin,childSkin;static int skinMode=-1,lightMode=-1;
 public static bool BypassThin=default; // Isolated old/new comparison; missing asset also retains old Thin.
 public static int Loads {get;private set;}
 public static int HulkDraws {get;private set;}
 public static int FatDraws {get;private set;}
 public static int ThinDraws {get;private set;}
 public static int ChildDraws {get;private set;}
 public static bool HasAdultThin=>adultThin!=null;
 public static bool Has(string shape)=>shape=="Baby"&&BabyBody58.Ready||shape=="Child"&&child!=null||shape=="Thin"||shape=="HulkChest"&&hulk!=null||shape=="FatChest"&&fat!=null;
 public static void Init(Part[] all,Material[] materials){
  if(!BodyProfile53.Requested)return;
  int i=Array.FindIndex(PlaybackMod.Data.meshes,m=>m.name=="Body_FINAL_UNCHANGED");thin=all[i];
  NeckPose53.Register(thin,Path.Combine(PlaybackMod.Pack.RootDir,"BodyAssets48/body-abdomen-v9.bin"),0);
  Load("hulk",1,materials,out hulk,out hulkSkin);Load("fat",2,materials,out fat,out fatSkin);Load("thin",3,materials,out adultThin,out thinSkin);Load("child",4,materials,out child,out childSkin);
  BabyBody58.Init(thin,materials[thin.materialIds[0]]);
 }
 static void Load(string name,int slot,Material[] materials,out Part part,out Material skin){
  part=null;skin=null;string file=Path.Combine(PlaybackMod.Pack.RootDir,"BodyAssets53/body-"+name+".bin");if(!File.Exists(file))return;
  var masks=ContentFinder<Texture2D>.Get("Body53/"+name+"-masks",false);var control=ContentFinder<Texture2D>.Get("Body53/"+name+"-control",false);
  if(masks==null||control==null){Log.Warning("Body53 "+name+" maps missing; native fallback retained");return;}
  part=new Part(file,new MeshInfo{name="Body53_"+name,anchor=thin.anchor}){module=thin.module};
  if(part.materialIds.Length!=1||part.materialIds[0]!=thin.materialIds[0])throw new InvalidDataException("Unexpected Body53 material contract: "+name);
  NeckPose53.Register(part,file,slot);skin=new Material(materials[thin.materialIds[0]]){name="Body53 "+name+" baked skin"};
  skin.SetFloat("_BodyForm53",name=="child"?0:1);skin.mainTexture=masks;skin.SetTexture("_SkinControl",control);Loads++;
 }
 internal static IEnumerable<string> ClothingShapes=>new[]{"Thin","Child","FatChest","HulkChest"}.Where(shape=>ReferenceBody(shape)!=null);
 internal static Part ReferenceBody(string shape)=>shape switch{"Thin"=>adultThin,"Child"=>child,"FatChest"=>fat,"HulkChest"=>hulk,_=>null};
 public static Part ForPawn(Pawn pawn){if(!BodyProfile53.Enabled)return null;var state=BodyProfile53.Read(pawn);return state.Ready?(state.Shape=="Baby"?(BabyBody58.Wrapped(pawn)?BabyBody58.NeckPart:BabyBody58.Body):state.Shape=="Child"?child:state.Shape=="HulkChest"?hulk:state.Shape=="FatChest"?fat:state.Shape=="Thin"&&pawn.ageTracker.AgeBiologicalYears>=18&&!BypassThin?adultThin:null):null;}
 public static Part Resolve(Part original,Part variant)=>variant!=null&&ReferenceEquals(original,thin)?variant:original;
 public static Material MaterialFor(Part p,Material fallback){
  var baby=BabyBody58.MaterialFor(p,null);if(baby!=null)return baby;
  var skin=ReferenceEquals(p,child)?childSkin:ReferenceEquals(p,hulk)?hulkSkin:ReferenceEquals(p,fat)?fatSkin:ReferenceEquals(p,adultThin)?thinSkin:null;if(skin==null)return fallback;
  if(skinMode!=PlaybackMod.SkinMode){skinMode=PlaybackMod.SkinMode;hulkSkin?.SetFloat("_SkinMode",skinMode);fatSkin?.SetFloat("_SkinMode",skinMode);thinSkin?.SetFloat("_SkinMode",skinMode);childSkin?.SetFloat("_SkinMode",skinMode);}
  if(lightMode!=PlaybackMod.SkinLightMode){lightMode=PlaybackMod.SkinLightMode;hulkSkin?.SetFloat("_SkinLightMode",lightMode);fatSkin?.SetFloat("_SkinLightMode",lightMode);thinSkin?.SetFloat("_SkinLightMode",lightMode);childSkin?.SetFloat("_SkinLightMode",lightMode);}
  return skin;
 }
 public static void RecordDraw(Part p){if(ReferenceEquals(p,child))ChildDraws++;else if(ReferenceEquals(p,hulk))HulkDraws++;else if(ReferenceEquals(p,fat))FatDraws++;else if(ReferenceEquals(p,adultThin))ThinDraws++;}
 public static void Diagnostic(string property,float value){hulkSkin?.SetFloat(property,value);fatSkin?.SetFloat(property,value);thinSkin?.SetFloat(property,value);childSkin?.SetFloat(property,value);}
}
