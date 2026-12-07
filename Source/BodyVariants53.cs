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
 // The runtime selector and title-menu catalog share the same registered forms.
 // Thin can also use the native base body if its adult mesh is unavailable.
 [Flags] enum Stages { Baby=1, Child=2, Teen=4, Adult=8 }
 sealed record Form(Stages Stages,Func<Part> Reference,Func<bool,bool,Part> Select,bool Wrapped=false,bool BaseFallback=false){
  internal bool Available=>BaseFallback||Select(true,false)!=null;
 }
 static readonly Dictionary<string,Form> forms=new(StringComparer.Ordinal){
  ["Thin"]=new(Stages.Teen|Stages.Adult,()=>adultThin,(adult,_)=>adult&&!BypassThin?adultThin:null,BaseFallback:true)
 };
 static readonly Dictionary<RimWorld.BodyTypeDef,string> nativeForms=new();
 static void RegisterFixed(string shape,Part part,Stages stages){
  forms[shape]=new(stages,()=>part,(_,_)=>part);
 }
 // Only a body already registered for this live figure can expand menu coverage.
 // Resolving the same BodyTypeDef in the renderer makes the new row naturally reachable.
 internal static void RegisterAdultForm(RimWorld.BodyTypeDef native,string shape,Part loaded){
  if(native==null||string.IsNullOrEmpty(shape))throw new ArgumentException("A registered native body is required");
  RegisterFixed(shape,loaded,Stages.Adult);nativeForms[native]=shape;
 }
 internal static string NativeForm(RimWorld.BodyTypeDef native)=>native==null?null:nativeForms.GetValueOrDefault(native);
 internal static bool Admits(string shape,string family,bool age18){
  if(shape==null||!forms.TryGetValue(shape,out var form))return false;
  var stage=family switch {"Baby"=>Stages.Baby,"Child"=>Stages.Child,"Teenager"=>Stages.Teen,"Adult" when age18=>Stages.Adult,_=>(Stages)0};
  return (form.Stages&stage)!=0;
 }
 public static bool Has(string shape)=>shape!=null&&forms.TryGetValue(shape,out var form)&&form.Available;
 public static void Init(Part[] all,Material[] materials){
  if(!BodyProfile53.Requested)return;
  int i=Array.FindIndex(PlaybackMod.Data.meshes,m=>m.name=="Body_FINAL_UNCHANGED");thin=all[i];
  NeckPose53.Register(thin,Path.Combine(PlaybackMod.Pack.RootDir,"BodyAssets48/body-abdomen-v9.bin"),0);
  Load("hulk",1,materials,out hulk,out hulkSkin);Load("fat",2,materials,out fat,out fatSkin);Load("thin",3,materials,out adultThin,out thinSkin);Load("child",4,materials,out child,out childSkin);
  RegisterAdultForm(RimWorld.BodyTypeDefOf.Hulk,"HulkChest",hulk);
  RegisterAdultForm(RimWorld.BodyTypeDefOf.Fat,"FatChest",fat);
  nativeForms[RimWorld.BodyTypeDefOf.Thin]=nativeForms[RimWorld.BodyTypeDefOf.Female]=nativeForms[RimWorld.BodyTypeDefOf.Male]="Thin";
  RegisterFixed("Child",child,Stages.Child);
  BabyBody58.Init(thin,materials[thin.materialIds[0]]);
  forms["Baby"]=new(Stages.Baby,()=>null,(_,wrapped)=>BabyBody58.Ready?(wrapped?BabyBody58.NeckPart:BabyBody58.Body):null,Wrapped:true);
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
 internal static IEnumerable<string> ClothingShapes=>forms.Where(pair=>pair.Value.Available).Select(pair=>pair.Key);
 internal static Part ReferenceBody(string shape)=>shape!=null&&forms.TryGetValue(shape,out var form)?form.Reference():null;
 static Part SelectedBody(string shape,bool adult,bool wrapped)=>shape!=null&&forms.TryGetValue(shape,out var form)?form.Select(adult,wrapped):null;
 public static Part ForPawn(Pawn pawn){
  if(!BodyProfile53.Enabled)return null;
  var state=BodyProfile53.Read(pawn);
  return state.Ready?SelectedBody(state.Shape,pawn.ageTracker.AgeBiologicalYears>=18,state.Shape=="Baby"&&BabyBody58.Wrapped(pawn)):null;
 }
 // Use the actual race's life-stage definitions and the same body selector as a live pawn.
 internal static IEnumerable<(Part Body,DevelopmentalStage Stage)> StandingBodies(string shape,ThingDef race){
  var ages=race?.race?.lifeStageAges;
  if(ages==null||!Has(shape))yield break;
  var seen=new HashSet<(Part,DevelopmentalStage)>();
  for(int i=0;i<ages.Count;i++){
   var life=ages[i].def;
   float end=i+1<ages.Count?ages[i+1].minAge:float.PositiveInfinity;
   string family=BodyProfile53.LifeFamily(life);
   foreach(bool age18 in new[]{false,true}){
    if((age18?end<=18:ages[i].minAge>=18)||!Admits(shape,family,age18))continue;
    foreach(bool wrapped in forms[shape].Wrapped?new[]{false,true}:new[]{false}){
     var body=(BodyProfile53.Enabled?SelectedBody(shape,age18,wrapped):null)??HandPoses.BaseBody;
     var pair=(body,life.developmentalStage);
     if(body!=null&&seen.Add(pair))yield return pair;
    }
   }
  }
 }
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
