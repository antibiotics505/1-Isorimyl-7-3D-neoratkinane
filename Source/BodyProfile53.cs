using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Current Ratkin art policy only. This is not a global BodyType rewrite.
static class BodyProfile53 {
 public static readonly bool Requested=(!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinbodyprofile53"));
 public static bool Bypass=default; // Disposable A/B review. Production routing never uses this.
 public static bool Enabled=>Requested&&!Bypass;
 public const float BaselineGeneScale=.80f;
 public sealed record Selection(bool Target,bool Ready,string Family,string Shape,string Fit,string Reason,
   string BodyType,string LifeStage,string Gender,string Xenotype,float GeneScale,float RelativeScale,
   string ScaleGene,string[] ActiveGenes,int Revision);
 sealed class Entry {public volatile bool Dirty=true;public ThingDef Race;public BodyTypeDef Body;public LifeStageDef Life;public Gender Gender;public XenotypeDef Xeno;public bool Adult;public volatile Selection Value;}
 static ConditionalWeakTable<Pawn,Entry> cache=new();
 static ThingDef race;static readonly Dictionary<GeneDef,float> scaleDefs=new();
 static readonly HashSet<XenotypeDef> xenos=new();
 static readonly HashSet<GeneDef> knownScales=new();
 public static long Reads,Rebuilds,GeneVisits,Invalidations;
 public static int Generation;
 public static void Init(Harmony harmony){
  if(!Requested){
   if(Clothing59.Enabled)WatchAppearanceChanges(harmony);
   return;
  }
  // API64 retains age/HAR scale in FigureFrame.Body; gene/display scale remains ours.
  // Source and installed DLL audit: art/clothing-59/work/finish-existing/engine-api64/audit.json.
  SynchronizeNativeScaleCache(harmony);
  race=FigureRace()??throw new InvalidDataException("Unrecognized Ratkin race source");
  Appearance54.Init(race);
  DisplayScale54.Init(harmony);
  var scaleType=AccessTools.TypeByName("NewRatkin.GeneDrawScaleDef");
  var field=scaleType==null?null:AccessTools.Field(scaleType,"drawScale");
  if(field==null)throw new InvalidDataException("Missing installed NewRatkin draw scale definition");
  foreach(var d in DefDatabase<GeneDef>.AllDefs)if(scaleType.IsInstanceOfType(d))scaleDefs.Add(d,Math.Max(.01f,(float)field.GetValue(d)));
  AddScale("RK_Gene_SmallBody","solaris.ratkinracemod");
  AddScale("OARK_Gene_OberoniaBody","oark.ratkinfaction.oberoniaaurea");
  AddXeno("RK_XenoType_Ratkin","solaris.ratkinracemod");
  foreach(string name in new[]{"OAGene_RatkinBase","OAGene_PrimordialRatkin","OAGene_WhiteRatkin","OAGene_TravelRatkin","OAGene_RockRatkin","OAGene_SnowRatkin","OAGene_LowlandRatkin","OAGene_BiochemicalRatkinI","OAGene_BiochemicalRatkinII","OAGene_BiochemicalRatkinIII","OAGene_BiochemicalRatkinIV"})AddXeno(name,"oark.ratkinfaction.geneexpand");
  AddXeno("Ratkin_OA","oark.ratkinfaction.oberoniaaurea");
  var normal=DefDatabase<GeneDef>.GetNamed("RK_Gene_SmallBody");
  if(!scaleDefs.TryGetValue(normal,out float value)||Math.Abs(value-BaselineGeneScale)>1e-6)throw new InvalidDataException("Current Thin scale baseline changed");
  WatchAppearanceChanges(harmony);
 }
 static void WatchAppearanceChanges(Harmony harmony){
  harmony.Patch(AccessTools.Method(typeof(Pawn_GeneTracker),"Notify_GenesChanged"),postfix:new HarmonyMethod(typeof(BodyProfile53),nameof(GenesChanged)));
  harmony.Patch(AccessTools.Method(typeof(PawnRenderTree),"SetDirty"),postfix:new HarmonyMethod(typeof(BodyProfile53),nameof(TreeDirty)));
  harmony.Patch(AccessTools.Method(typeof(PawnRenderer),"SetAllGraphicsDirty"),
   prefix:new HarmonyMethod(typeof(BodyProfile53),nameof(EnterGraphicsDirty)),
   postfix:new HarmonyMethod(typeof(BodyProfile53),nameof(GraphicsDirty)),
   finalizer:new HarmonyMethod(typeof(BodyProfile53),nameof(LeaveGraphicsDirty)));
 }
 static readonly object nativeScaleGate=new();
 static void ScaleEnter(out bool __state){__state=false;System.Threading.Monitor.Enter(nativeScaleGate,ref __state);}
 static void ScaleExit(bool __state){if(__state)System.Threading.Monitor.Exit(nativeScaleGate);}
 static void SynchronizeNativeScaleCache(Harmony harmony){
  var type=AccessTools.TypeByName("NewRatkin.GeneDrawScaleCache");
  var field=type==null?null:AccessTools.Field(type,"drawScaleByPawn");
  if(field?.FieldType!=typeof(Dictionary<Pawn,float>))return;
  var methods=AccessTools.GetDeclaredMethods(type).Where(m=>m.IsStatic&&PatchProcessor.GetOriginalInstructions(m).Any(i=>Equals(i.operand,field))).ToArray();
  foreach(var m in methods)harmony.Patch(m,prefix:new HarmonyMethod(typeof(BodyProfile53),nameof(ScaleEnter)),finalizer:new HarmonyMethod(typeof(BodyProfile53),nameof(ScaleExit)));
 }
 static void AddScale(string name,string source){var d=DefDatabase<GeneDef>.GetNamedSilentFail(name);if(d?.modContentPack?.PackageId?.ToLowerInvariant()==source)knownScales.Add(d);}
 static void AddXeno(string name,string source){var d=DefDatabase<XenotypeDef>.GetNamedSilentFail(name);if(d?.modContentPack?.PackageId?.ToLowerInvariant()==source)xenos.Add(d);}
 internal static ThingDef FigureRace(){
  var candidate=DefDatabase<ThingDef>.GetNamedSilentFail("Ratkin");
  return candidate?.modContentPack?.PackageId?.Equals("solaris.ratkinracemod",StringComparison.OrdinalIgnoreCase)==true?candidate:null;
 }
 public static bool IsRace(ThingDef d)=>Requested?race!=null&&ReferenceEquals(d,race):d?.defName=="Ratkin";
 static void GenesChanged(Pawn_GeneTracker __instance)=>Invalidate(__instance?.pawn);
 sealed class GraphicsDirtyCall(Pawn pawn, GraphicsDirtyCall parent){
  internal readonly Pawn Pawn=pawn;
  internal readonly GraphicsDirtyCall Parent=parent;
  internal bool Invalidated;
 }
 [ThreadStatic] static GraphicsDirtyCall graphicsDirtyCall;
 static void EnterGraphicsDirty(Pawn ___pawn,out GraphicsDirtyCall __state){
  __state=null;
  if(!Requested||___pawn==null||!ReferenceEquals(___pawn.def,race))return;
  __state=graphicsDirtyCall=new GraphicsDirtyCall(___pawn,graphicsDirtyCall);
 }
 static void TreeDirty(PawnRenderTree __instance)=>InvalidateGraphics(__instance?.pawn);
 static void GraphicsDirty(GraphicsDirtyCall __state,Pawn ___pawn){
  if(__state!=null)InvalidateGraphics(__state.Pawn);
  else Clothing59.EarInputsChanged(___pawn);
 }
 static Exception LeaveGraphicsDirty(GraphicsDirtyCall __state,Exception __exception){
  if(__state!=null)graphicsDirtyCall=__state.Parent;
  return __exception;
 }
 static void InvalidateGraphics(Pawn pawn){
  if(pawn==null)return;
  bool invalidated=false;
  for(var call=graphicsDirtyCall;call!=null;call=call.Parent){
   if(!ReferenceEquals(call.Pawn,pawn))continue;
   invalidated|=call.Invalidated;
   call.Invalidated=true;
  }
  if(!invalidated)Invalidate(pawn);
 }
 public static void Invalidate(Pawn p){
  Clothing59.EarInputsChanged(p);
  if(!Requested||p==null||!ReferenceEquals(p.def,race))return;
  if(cache.TryGetValue(p,out var e))e.Dirty=true;
  Invalidations++;Api.RefreshApparelDecals(p);
 }
 public static void ResetCache(){cache=new();Generation++;}
 // The host also asks on parallel pre-render workers. Only the game thread
 // resolves genes, appearance assignment and cold selections.
 public static bool ReadyForRender(Pawn p){
  if(UnityData.IsInMainThread&&Scribe.mode==LoadSaveMode.Inactive)return Read(p).Ready;
  return cache.TryGetValue(p,out var entry)&&!entry.Dirty&&entry.Value?.Ready==true;
 }
 public static Selection Read(Pawn p){
  Reads++;
  var e=cache.GetValue(p,static _=>new Entry());
  var life=p.ageTracker?.CurLifeStage;var body=p.story?.bodyType;var xeno=p.genes?.Xenotype;
  bool adult=p.ageTracker?.AgeBiologicalYears>=18;
  if(!e.Dirty&&e.Race==p.def&&e.Body==body&&e.Life==life&&e.Gender==p.gender&&e.Xeno==xeno&&e.Adult==adult)return e.Value;
  bool target=ReferenceEquals(p.def,race);string family="none",shape="none",reason="outside-current-ratkin";
  float scale=1;string scaleGene=null,tendency=null;bool scaleKnown=true;
  var names=new List<string>();
  if(target&&p.genes!=null)foreach(var g in p.genes.GenesListForReading){GeneVisits++;if(!g.Active)continue;names.Add(g.def.defName);if(scaleGene==null&&scaleDefs.TryGetValue(g.def,out float s)){scale=s;scaleGene=g.def.defName;scaleKnown=knownScales.Contains(g.def);tendency=Appearance54.Driver(g.def);}}
  bool knownXeno=xeno==null||xeno==XenotypeDefOf.Baseliner||xenos.Contains(xeno);
  if(target){
   family=life?.defName switch {"HumanlikeBaby"=>"Baby","HumanlikeChild" or "HumanlikePreTeenager"=>"Child","HumanlikeTeenager"=>"Teenager","HumanlikeAdult"=>"Adult",_=>"Unknown"};
   shape=family switch {
    "Baby"=>"Baby", "Child"=>"Child", "Unknown"=>"Unknown",
    _ when !adult=>"Thin",
    _ when body==BodyTypeDefOf.Fat=>"FatChest", _ when body==BodyTypeDefOf.Hulk=>"HulkChest",
    _ when body==BodyTypeDefOf.Thin||body==BodyTypeDefOf.Female||body==BodyTypeDefOf.Male=>"Thin",
    _=>"Unknown"
   };
   if(adult&&p.gender is (Gender.Female or Gender.Male)&&knownXeno&&scaleKnown)shape=Appearance54.Resolve(p,shape,scaleGene,tendency);
   reason=!knownXeno?"unregistered-xenotype":!scaleKnown?"unregistered-scale-gene":shape=="Thin"?"ready-current-thin":BodyVariants53.Has(shape)?"ready-body53-variant":"asset-not-yet-made";
  }
  bool supported82=p.gender is (Gender.Female or Gender.Male)&&
   (family is ("Baby" or "Child")||family=="Teenager"&&shape=="Thin"||family=="Adult"&&adult&&shape is ("Thin" or "FatChest" or "HulkChest"));
  bool ready=target&&knownXeno&&scaleKnown&&supported82&&BodyVariants53.Has(shape);
  if(target && !supported82) reason="unsupported-body-family";
  e.Race=p.def;e.Body=body;e.Life=life;e.Gender=p.gender;e.Xeno=xeno;e.Adult=adult;
  e.Value=new(target,ready,family,shape,shape,reason,body?.defName,life?.defName,p.gender.ToString(),xeno?.defName,
    scale,scale/BaselineGeneScale,scaleGene,names.ToArray(),checked((int)++Rebuilds));
  e.Dirty=false;return e.Value;
 }
 public static bool OriginalSizeForReview=default; // Isolated before/after only; never saved.
 public static float Relative(Pawn p){if(!Enabled)return 1;var state=Read(p);return state.Target?state.RelativeScale*(OriginalSizeForReview?1:Appearance54.DisplayScale):1;}
 public static Matrix4x4 Root(FigureFrame f)=>BedRest.FigureRoot(f,UnposedRoot(f));
 internal static Matrix4x4 UnposedRoot(FigureFrame f){float ratio=Relative(f.Pawn);var root=ratio==1?f.Body:f.Body*Matrix4x4.Scale(Vector3.one*ratio);return WeaponEquipment59.CombatBodyRoot(f,BabyBody58.GroundRoot(f,ChildBody57.GroundRoot(f,root,ratio),ratio));}
 // Physical BodySize, f.Size and f.BodyScale are deliberately not multiplied here.
 // API33 has age/HAR size already in f.Body; native gene debugScale is absent there.
}

public sealed class BodyProfileLifecycle53:GameComponent {
 public BodyProfileLifecycle53(Game game){if(BodyProfile53.Requested)BodyProfile53.ResetCache();}
 public override void LoadedGame(){PlaybackMod.ResetBodyFrames();if(BodyProfile53.Requested)BodyProfile53.ResetCache();}
}
