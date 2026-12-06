"""Run the checked-out garment declaration and sorting methods using stand-ins for game-owned types."""
import os, subprocess, sys, tempfile
from pathlib import Path

repo = Path(sys.argv[1]).resolve()
shared = Path(sys.argv[2]).resolve()
def member(file, start, optional=False):
    text = file.read_text(encoding="utf-8")
    i = text.find(start)
    if i < 0 and optional:
        return ''
    if i < 0:
        raise ValueError(start)
    body = text.index('{', i)
    arrow = text.find('=>', i, body)
    if arrow >= 0:
        return text[i:text.index(';', arrow)+1]
    depth = 1
    for end in range(body+1, len(text)):
        depth += (text[end] == '{') - (text[end] == '}')
        if depth == 0:
            return text[i:end+1]
    raise ValueError(start)
garment = repo/'Source/BaseGarment59.cs'
runtime = shared/'SharedCore/Source/ApparelRuntime.cs'
functions = '\n'.join([member(garment,'static bool LoadBaseModel'),
                       member(garment,'static bool NativeHeadLayer'),
                       member(garment,'static double FittingLayer'),
                       member(garment,'internal static int NativeLayerOrder', True)])
engine = '\n'.join(member(runtime, sig) for sig in ['internal static void RegisterSlot','internal static double? DeclaredLayer'])
support = """
using System.Collections.Concurrent;
class DefDatabase<T> where T:new() { public static T Def = new(); public static T GetNamedSilentFail(string _) => Def; }
class Mesh { public int subMeshCount = 1; }
class Part { public Mesh mesh = new(); public string anchor; }
class ApparelLayerDef { public int drawOrder; }
class ApparelLayerDefOf { public static ApparelLayerDef Overhead=new(){drawOrder=30}, EyeCover=new(){drawOrder=40}; }
class ApparelProperties { public List<ApparelLayerDef> layers=new(); public List<string> bodyPartGroups=new(); }
class ThingDef { public ApparelProperties apparel=new(); }
static class Extensions { public static bool NullOrEmpty<T>(this List<T> list)=>list==null||list.Count==0; }
class Definition { public string[] occupies;public string baseModel,anchor,equipmentMount,type,defName;public string[] surfaces;public bool breastMotion; }
class Asset {public string[] Occupies=Array.Empty<string>(); public Part BaseModel; public string FitType;public Dictionary<string,Part> Fits=new();}
static class EquipmentMountSlots59 {
    sealed record Slot(bool Exclusive, double? Layer);
    static readonly ConcurrentDictionary<string,Slot> slots=new(StringComparer.Ordinal);
    static int revision;
    internal static double? DeclaredClothingLayer(IEnumerable<string> slots)=>DeclaredLayer(slots);
ENGINE
}
class Clothing59 {
static Dictionary<Part,object> breastParts =new();static object breastMotionMarker=new();
static Part ReadFit(string root,string model,string name,string anchor,string defName,string shape)=>new(){anchor=anchor};
METHODS
static int Main(){
    int failures=0;
    void Case(string name, Action action){try{action();Console.WriteLine("PASS "+name);}catch(Exception e){failures++;Console.WriteLine("FAIL "+name+": "+e.GetType().Name+" "+e.Message);}}
    static void Equal(double actual, double expected){if(actual!=expected)throw new Exception($"expected {expected}, got {actual}");}
    EquipmentMountSlots59.RegisterSlot("occupancy",true,null);
    EquipmentMountSlots59.RegisterSlot("declared",false,12.5);
    var def = DefDatabase<ThingDef>.Def;
    Asset Declared(string slot){
        var asset = new Asset(); var entry = new Definition{defName="sample",anchor="body",baseModel="mesh",type="cloth",occupies=new[]{slot}};
        if(!LoadBaseModel(".",entry,asset))throw new Exception("asset not loaded");return asset;
    }
    var occupancy=Declared("occupancy");var declared=Declared("declared");
    Case("no layer, no slot fails admission",()=>{
        try{LoadBaseModel(".",new Definition{anchor="body",baseModel="mesh",type="cloth"},new());}
        catch(InvalidDataException){return;}throw new Exception("expected invalid asset");
    });
    Case("occupancy-only layerless garment loads and sorts at 0",()=>Equal(FittingLayer(occupancy,def),0));
    Case("layerless garment uses declared fraction",()=>Equal(FittingLayer(declared,def),12.5));
    def.apparel.layers.Add(new(){drawOrder=-5});def.apparel.layers.Add(new(){drawOrder=-2});
    Case("negative native order preserved",()=>Equal(FittingLayer(occupancy,def),-2));
    Case("declared order overrides single-region native layers",()=>Equal(FittingLayer(declared,def),12.5));
    def.apparel.layers.Add(ApparelLayerDefOf.Overhead);
    Case("mixed-region head",()=>Equal(FittingLayer(declared,def,new Part{anchor="head"}),30));
    Case("mixed-region body",()=>Equal(FittingLayer(declared,def,new Part{anchor="body"}),-2));
    return failures>0?1:0;
}
}
""".replace('ENGINE', engine).replace('METHODS', functions)
with tempfile.TemporaryDirectory() as directory:
    out=Path(directory)
    (out/'Check.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><WarningLevel>0</WarningLevel></PropertyGroup></Project>')
    (out/'Program.cs').write_text(support)
    env={**os.environ, 'DOTNET_NOLOGO':'1','DOTNET_CLI_TELEMETRY_OPTOUT':'1'}
    cmd=[os.environ.get('DOTNET','dotnet'),'run','--project',str(out/'Check.csproj'),'--configuration','Release','-p:NuGetAudit=false']
    sys.exit(subprocess.run(cmd,env=env).returncode)
