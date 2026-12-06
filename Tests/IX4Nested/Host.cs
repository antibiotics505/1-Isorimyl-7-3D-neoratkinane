using System.Runtime.CompilerServices;

[Flags] enum FigureParts { Head=1, Face=2, Hair=4, Beard=8, Headgear=16, EyeWear=32, MouthWear=64,
    Body=128, Clothes=256, Gear=512, Legs=1024, Shield=2048, Addons=4096 }
class Thing {}
class Pawn {
    public Equipment equipment=new();
    public ApparelTracker apparel;
    public Def def=new();
    public bool Drafted=true;
    public (Thing CarriedThing,Thing Other)? carryTracker;
    public Stances stances;
    public PawnPosture GetPosture()=>PawnPosture.Standing;
    public bool FigureAvailable=true;
}
class Def { public string defName="fixture",mainPart="main",sheathPart="cover"; }
class Stances { public object curStance; }
class Stance_Busy {}
enum PawnPosture { Standing }
class Equipment { public Thing Primary=new(); }
class ApparelTracker { public Wearable[] WornApparel=Array.Empty<Wearable>(); }
class Wearable { public void DrawWornExtras(){} }
class FigureFrame(Pawn pawn,FigureParts hidden) {
    public Pawn Pawn=pawn;
    public FigureParts Hidden=hidden;
    public void Hide(FigureParts bits)=>Hidden|=bits;
}
static class Clothing59 { public static bool CanDraw(Pawn pawn)=>pawn.FigureAvailable; }
static class BodyProfile53 {
    public static bool Enabled;
    public static (bool Ready, int Revision) Read(Pawn p)=>(true,0);
    public static Matrix4x4 Root(FigureFrame f)=>default;
}
static class BedRest { public static void BeginFigure(Pawn p){} }
static class DailyHands {
    public static void BeginFigure(Pawn p){}
    public static Matrix4x4 PassengerBody(FigureFrame f,Matrix4x4 body)=>body;
}
struct Matrix4x4 {
    internal float m03,m13,m23;
    internal Vector3 MultiplyPoint3x4(Vector3 p)=>new(p.x+m03,p.y+m13,p.z+m23);
}
record struct Vector3(float x,float y,float z) {
    public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
}
record struct Vector2(float x,float y);
class Material {}
static class Time { public static int frameCount=12; }
static class FigureWeapons { public static bool Capturing=true; }
static class SharedInventoryMount {
    public static int Draws;
    public static void Draw(FigureFrame f,Matrix4x4 body){
        if((f.Hidden&FigureParts.Body)!=0)Draws++;
    }
}
static class AssetCompatibility {
    public static void Note(string kind,string name,object detail)=>throw new NotSupportedException();
    public static void Fault(string kind,string name,Exception error){
        if(kind!="figure"||error is not BodyFault)throw error;
    }
}
class BodyFault : Exception {}
static partial class PlaybackMod {
    static bool Ready=true,Enabled=true,ReviewSession=false;
    static bool InScope(Pawn pawn)=>true;
    internal static bool FailAfterBody;
    static void SubmitBody(FigureFrame f){if(FailAfterBody)throw new BodyFault();}
    internal static void Figure(Pawn pawn,FigureParts prehidden=0)=>DrawOwnedFigure(new(pawn,prehidden));
}
static partial class WeaponEquipment59 {
    public static bool Enabled=true;
    static bool modernEquipped=true;
    sealed class Sprite { public bool Failed; }
    sealed class Asset {
        public Dictionary<string,object> Parts=new() { ["main"]=new(), ["cover"]=new() };
        public Sprite Sprite;
        public Def Data=new();
    }
    sealed class Part { public bool Visible=true; }
    sealed class WeaponPose { public Dictionary<string,Part> Parts=new(){["main"]=new(), ["cover"]=new()}; }
    sealed class State {
        public Thing Item; public Asset Asset=new(); public WeaponPose Pose=new();
        public int TakeoverFrame=-1,DrawFrame=-1,NativeSuppressions;
    }
    static readonly ConditionalWeakTable<Pawn,State> states=new();
    static readonly HashSet<Asset> equippedFailures=new();
    static State Sample(Pawn pawn,Thing primary){
        var s=states.GetOrCreateValue(pawn);
        s.Item=primary;
        return s;
    }
    static bool ReloadCurrent(Pawn pawn,State s)=>true; // no reload, carried ammo or provider
    static bool VisualScope(Pawn pawn)=>true;
    static bool GroundPartReady(object part)=>true;
    public static void Pass(Pawn pawn,Action body){
#if EQUIPMENT_FIGURE_PASS
        if(IsoRim.People.Begin==null&&!InstallFigurePass(new Harmony()))
            throw new InvalidOperationException("Missing public candidate scope");
#endif
        IsoRim.People.InDraw(pawn,body);
    }
    public static int Submits;
    static EquipmentVisualPart Draw(Pawn pawn,State state,bool requireWitness=false){
        Submits++;return EquipmentVisualPart.Main|EquipmentVisualPart.Sheath;
    }
    readonly record struct NativeAimCapture(Pawn Pawn,Thing Item,int Frame,long Figure);
    readonly record struct EquippedCapture(Pawn Pawn,bool Measure,long Number,EquipmentSubmissionReceipt Receipt,long Figure=0,NativeAimCapture Recovered=default,Material RecoveredMaterial=null);
#if !EQUIPMENT_FIGURE_PASS
    readonly record struct DrawnPalm(Pawn Pawn,int Frame,long Figure,Vector3 Centre);
    static DrawnPalm drawnPalm;
    static NativeAimCapture recoveredAim;
    static Material recoveredAimMaterial;
#endif
    internal static void Palm(Pawn pawn,float x)=>ObserveDrawnRightHand(pawn,new(x,0,0));
    static float lastPlane;
    static readonly Material material=new();
    static bool drawNativeSlab(Material mat,Matrix4x4 m){lastPlane=m.m03;return true;}
    static Vector2? NativeGrip(Thing item,Material mat)=>new(0,0);
    internal static void Capture(Pawn pawn,Action body){
        EquippedEnter(pawn,false,out var previous);
        try{body();}finally{EquippedExit(previous);}
    }
    internal static bool NativeActive(Pawn pawn)=>EquippedAim(pawn.equipment.Primary);
    internal static void Recover(Pawn pawn){
        var aim=new NativeAimCapture(pawn,pawn.equipment.Primary,Time.frameCount,equipped.Number);
#if EQUIPMENT_FIGURE_PASS
        equipped=equipped with {Recovered=aim,RecoveredMaterial=material};
#else
        recoveredAim=aim;recoveredAimMaterial=material;
#endif
    }
    internal static float Slab(Pawn pawn){
        DrawSlabAtRecoveredGrip(material,default,pawn.equipment.Primary);return lastPlane;
    }
    static EquippedCapture equipped;
    static long captureNumber;
    public static bool UseNative(Pawn pawn,bool measure=false){
        EquippedEnter(pawn,measure,out var state);
        try{return EquippedAim(pawn.equipment.Primary);}
        finally{EquippedExit(state);}
    }
    public static bool NativeSheath(Pawn pawn){
        EquippedEnter(pawn,false,out var state);
        try{return EquippedSheath(pawn,pawn.equipment.Primary);}
        finally{EquippedExit(state);}
    }
    public static bool Legacy(Pawn pawn){bool result=true;return NativePrefix(pawn,ref result);}
}
