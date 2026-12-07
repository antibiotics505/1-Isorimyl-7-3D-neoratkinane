using RimWorld;
using Verse;
namespace RatkinFacePlaybackTest;

// Persistent adult visual identity. It never writes story.bodyType or game Rand.
public sealed class CompRatkinAppearance54 : ThingComp {
 public int schema=1,ruleVersion=1,seed;
 public bool assigned;
 public double roll=-1;
 public string chest,driver,source;
 public bool skinAssigned;
 public int skinPaletteVersion=1,skinIndex=-1;
 public int skinRgb;
 public override void PostSpawnSetup(bool respawningAfterLoad){
  SkinPalette.Ensure(this);
  if(respawningAfterLoad&&parent is Pawn pawn)Clothing59.HintLoadedOutfit(pawn);
 }
 public override void PostExposeData(){
  // Assign even never-rendered world/caravan pawns at their first save, after
  // generation has finalized genes. LoadingVars must not inspect other comps.
  if(Scribe.mode==LoadSaveMode.Saving&&Appearance54.Enabled&&parent is Pawn p)BodyProfile53.Read(p);
  if(Scribe.mode==LoadSaveMode.Saving)SkinPalette.Ensure(this);
  Scribe_Values.Look(ref schema,"rkAppearance54_schema",1);
  Scribe_Values.Look(ref ruleVersion,"rkAppearance54_rules",1);
  Scribe_Values.Look(ref assigned,"rkAppearance54_assigned",false);
  Scribe_Values.Look(ref seed,"rkAppearance54_seed",0);
  Scribe_Values.Look(ref roll,"rkAppearance54_roll",-1d);
  Scribe_Values.Look(ref chest,"rkAppearance54_chest");
  Scribe_Values.Look(ref driver,"rkAppearance54_driver");
  Scribe_Values.Look(ref source,"rkAppearance54_source");
  Scribe_Values.Look(ref skinAssigned,"rkAppearance54_skinAssigned",false);
  Scribe_Values.Look(ref skinPaletteVersion,"rkAppearance54_skinPaletteVersion",1);
  Scribe_Values.Look(ref skinIndex,"rkAppearance54_skinIndex",-1);
  Scribe_Values.Look(ref skinRgb,"rkAppearance54_skinRgb",0);
 }
 public object Evidence()=>new{assigned,schema,ruleVersion,seed,roll,chest,driver,source};
}

static class Appearance54 {
 public static readonly bool Enabled=BodyProfile53.Requested&&!GenCommandLine.CommandLineArgPassed("ratkinappearance54bypass");
 public const float DisplayScale=.60f;
 static readonly Dictionary<GeneDef,string> drivers=new();
 public static long Assignments,Remaps;
 public static void Init(ThingDef race){
  if(!Enabled)return;
  race.comps??=new();
  if(!race.comps.Any(c=>c.compClass==typeof(CompRatkinAppearance54)))race.comps.Add(new CompProperties{compClass=typeof(CompRatkinAppearance54)});
  Register("RK_Gene_SmallBody","solaris.ratkinracemod","small");
  Register("OARK_Gene_OberoniaBody","oark.ratkinfaction.oberoniaaurea","medium");
 }
 static void Register(string name,string package,string tendency){
  var d=DefDatabase<GeneDef>.GetNamedSilentFail(name);
  if(d?.modContentPack?.PackageId?.ToLowerInvariant()==package)drivers[d]=tendency;
 }
 public static string Driver(GeneDef d)=>d!=null&&drivers.TryGetValue(d,out var s)?s:null;
 public static bool Valid(string value)=>value is "Small" or "Medium" or "Large";
 public static string Shape(string value)=>value switch{"Small"=>"Thin","Medium"=>"HulkChest","Large"=>"FatChest",_=>null};
 public static string Class(string shape)=>shape switch{"Thin"=>"Small","HulkChest"=>"Medium","FatChest"=>"Large",_=>null};
 // Preserve v1 forever: new defaults require a new version, never edit old rows.
 public static string ChooseV1(string tendency,double u)=>tendency switch {
  "small"=>u<.80?"Small":u<.95?"Medium":"Large",
  "medium"=>u<.35?"Small":u<.85?"Medium":"Large",
  "large"=>u<.10?"Small":u<.20?"Medium":"Large",
  _=>throw new ArgumentOutOfRangeException(nameof(tendency))
 };
 public static uint StableHash(string world,string id){
  unchecked {uint h=2166136261;foreach(char c in "ratkin-appearance-54-v1|"+world+"|"+id){h^=c;h*=16777619;}h^=h>>16;h*=0x7feb352d;h^=h>>15;h*=0x846ca68b;return h^(h>>16);}
 }
 public static string Resolve(Pawn p,string fallback,string gene,string tendency){
  if(!Enabled||!Valid(Class(fallback)))return fallback;
  var c=p.GetComp<CompRatkinAppearance54>();if(c==null)return fallback;
  // Unknown future saved versions retain the last valid result without migration.
  if(c.assigned&&(c.schema!=1||c.ruleVersion!=1))return Shape(c.chest)??fallback;
  string key=tendency==null?"body:"+p.story.bodyType.defName:"gene:"+gene;
  if(c.assigned&&c.driver==key&&Valid(c.chest))return Shape(c.chest);
  if(Scribe.mode is LoadSaveMode.LoadingVars or LoadSaveMode.ResolvingCrossRefs or LoadSaveMode.PostLoadInit)return Shape(c.chest)??fallback;
  if(!c.assigned){
   uint seed=StableHash(Find.World?.info?.seedString??"",p.GetUniqueLoadID());c.seed=unchecked((int)seed);c.roll=seed/4294967296d;Assignments++;
  }else Remaps++;
  // A corrupt roll does not cause a new random draw; recover from the saved seed.
  if(!(c.roll>=0&&c.roll<1))c.roll=unchecked((uint)c.seed)/4294967296d;
  c.chest=tendency==null?Class(fallback):ChooseV1(tendency,c.roll);
  c.driver=key;c.source=tendency==null?"native-body":"active-size-gene";c.assigned=true;
  return Shape(c.chest);
 }
}
