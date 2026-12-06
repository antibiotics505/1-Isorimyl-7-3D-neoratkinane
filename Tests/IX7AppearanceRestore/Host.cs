global using RatkinFacePlaybackTest;
using System.Globalization;
using System.Xml.Linq;

namespace UnityEngine {}
namespace RimWorld {}
namespace Verse {}
public class ThingComp {
    public Pawn parent;
    public virtual void PostSpawnSetup(bool respawningAfterLoad) {}
    public virtual void PostExposeData() {}
}
public class Pawn {
    public string Id; public ThingDef def; public Gender gender=Gender.Female;
    public Age ageTracker=new(); public Story story=new(); public Genes genes;
    public CompRatkinAppearance54 Comp;
    public T GetComp<T>() where T:ThingComp => Comp as T;
    public string GetUniqueLoadID() => Id;
}
public enum Gender { Female, Male }
public record struct Color(float r,float g,float b);
public class Age { public LifeStageDef CurLifeStage=new(){defName="HumanlikeAdult"}; public int AgeBiologicalYears=24; }
public class Story { public BodyTypeDef bodyType=BodyTypeDefOf.Thin; public Color SkinColor=new(.11f,.22f,.33f); }
public class Genes { public XenotypeDef Xenotype; public List<Gene> GenesListForReading=new(); }
public class Gene { public bool Active; public GeneDef def; }
public class Def { public string defName; public ModContentPack modContentPack; }
public class ModContentPack { public string PackageId; }
public class LifeStageDef:Def {}
public class ThingDef:Def { public List<CompProperties> comps; }
public class CompProperties { public Type compClass; }
public class BodyTypeDef:Def {}
public class GeneDef:Def {}
public class XenotypeDef:Def {}
static class XenotypeDefOf { public static readonly XenotypeDef Baseliner=new(); }
static class BodyTypeDefOf {
    public static readonly BodyTypeDef Thin=new(){defName="Thin"},Fat=new(),Hulk=new(),Female=new(),Male=new();
}
static class DefDatabase<T> where T:Def {
    public static T GetNamedSilentFail(string name)=>null;
}
enum LoadSaveMode { Inactive,LoadingVars,ResolvingCrossRefs,PostLoadInit,Saving }
static class Scribe { public static LoadSaveMode mode; public static XElement Node; }
static class Scribe_Values {
    // Only the named field boundary and defaults are simulated, without a game save loader.
    public static void Look<T>(ref T field,string key,T defaultValue=default) {
        if(Scribe.mode==LoadSaveMode.LoadingVars) {
            var value=Scribe.Node.Element(key);
            field=value==null ? defaultValue : (T)Convert.ChangeType(value.Value,typeof(T),CultureInfo.InvariantCulture);
        } else if(Scribe.mode==LoadSaveMode.Saving && !EqualityComparer<T>.Default.Equals(field,defaultValue))
            Scribe.Node.SetElementValue(key,field);
    }
}
class WorldInfo { public string seedString; }
class World { public WorldInfo info=new(){seedString="sample-world"}; }
static class Find { public static World World=new(); }
static class UnityData { public static bool IsInMainThread=true; }
static class GenCommandLine { public static bool CommandLineArgPassed(string key)=>false; }
static class PlaybackMod { public const bool ReviewSession=false; }
static class BodyVariants53 { public static bool Has(string shape)=>true; }
namespace RatkinFacePlaybackTest {
    static partial class BodyProfile53 {
        public static void SelectRace(ThingDef def) { race=def; Appearance54.Init(def); }
    }
}
