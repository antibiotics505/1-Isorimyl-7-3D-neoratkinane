using System.Runtime.CompilerServices;

class Model(string name) { public readonly string Name=name; }
record ModelHandle(Model Source);
class FigureFrame(Pawn pawn) {
    public readonly Pawn Pawn=pawn;
    public bool Lying,Carried,Dead;
    public readonly List<Model> Attached=new();
    public void AttachToBody(ModelHandle model,Matrix4x4 pose,Color tint,string material)=>Attached.Add(model.Source);
}
static class DynamicModels {
    public static readonly List<Model> Drawn=new();
    public static void DrawLocal(Model m,Vector3 pos,float yaw,Matrix4x4 matrix,Color tint,string swatch)=>Drawn.Add(m);
}
static class WorkAnimations {
    internal static bool Animate(Pawn p,Vector3 pos,ref float yaw,out Model tool,out Matrix4x4 matrix,out float lean,out float dip){
        tool=p.Offer; matrix=default; lean=dip=0;
        return tool!=null;
    }
}
static partial class DailyHands {
    sealed class State {
        internal int ToolFrame=-1,ClaimFrame=-1,DrawnFrame=-1;
        internal float Weight;
        internal Model Source;
        internal ModelHandle Tool;
    }
    static readonly ConditionalWeakTable<Pawn,State> states=new();
    static ModelHandle modelHandle(Model model)=>new(model);
    internal static void FaceSubject(Pawn pawn,ref float yaw){}
}
static partial class WorkToolHands {
    static readonly ConditionalWeakTable<Pawn,Grip> grips=new();
    static bool legacyLift;
    static int ReviewStyle=-1;
    static Toil currentToil(JobDriver driver)=>new();
    static int pickCountdown(JobDriver_Mine d)=>5;
    static ModelHandle handle(Model model)=>new(model);
    public static void Offer(Pawn pawn,Model model){
        pawn.Offer=model;
        float yaw=0;
        Observe(pawn,default,ref yaw,out _,out _,out _,out _);
    }
    public static int StrokeStart(Pawn pawn)=>grips.GetOrCreateValue(pawn).Start;
    public static void MarkShaftFitted(Pawn pawn,HandPlacement.Result fit)=>grips.GetOrCreateValue(pawn).Fit=fit;
    public static HandPlacement.Result CurrentFit(Pawn pawn)=>grips.GetOrCreateValue(pawn).Fit;
    public static void Finish(Pawn pawn,Model model)=>NativeTool(model,default,0,default,default,"Wood",pawn);
}
class Pawn {
    public int thingIDNumber;
    public bool InScope=true;
    public Model Offer;
    public Job CurJob=new();
    public Jobs jobs=new();
    public Vector3 DrawPos;
    public Position Position;
    public Faction Faction;
    public float GetStatValue(object stat)=>1;
}
class Job { public Target targetA=new(); }
class Target { public Thing Thing=new(); }
class Thing { public Vector3 DrawPos; }
class Plant:Thing { public Def def=new(); }
class Def { public PlantDef plant=new(); }
class PlantDef { public bool IsTree; }
class Jobs { public JobDriver curDriver=new(); }
class JobDriver {}
class JobDriver_Mine:JobDriver {}
class JobDriver_PlantWork:JobDriver {}
class JobDriver_CleanFilth:JobDriver {}
class Faction { public static Faction OfPlayer=new(); }
class StatDefOf { public static object MiningSpeed=new(); }
class Toil { public ToilCompleteMode defaultCompleteMode=ToilCompleteMode.Never;public object tickIntervalAction=new(); }
enum ToilCompleteMode { Never }
static class Time { public static int frameCount; public static double realtimeSinceStartupAsDouble; }
static class Find { public static TickManager TickManager=new(); }
class TickManager { public int TicksGame; public bool Paused; }
struct Position { public Vector3 ToVector3Shifted()=>default; }
struct Vector3 {
    public float y;
    public float magnitude=>0;
    public static Vector3 up=>default;
    public static Vector3 one=>default;
    public static Vector3 forward=>default;
    public static Vector3 operator -(Vector3 a,Vector3 b)=>default;
    public static Vector3 operator *(Vector3 a,float b)=>default;
}
struct Quaternion {
    public static Quaternion AngleAxis(float a,Vector3 b)=>default;
    public static Vector3 operator *(Quaternion a,Vector3 b)=>default;
}
struct Matrix4x4 {
    public static Matrix4x4 Scale(Vector3 scale)=>default;
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>default;
}
struct Color { public static Color white=>default; }
class Mathf { public static float MoveTowards(float a,float b,float max)=>Math.Abs(b-a)<=max?b:a+Math.Sign(b-a)*max;public static float Repeat(float v,float period)=>0;public static float Clamp01(float value)=>Math.Clamp(value,0,1); }
class HandPlacement { public class Result {} }
static class PlaybackMod {
    public static bool DailyActive=true,Ready=true,Enabled=true,ShowHands=true;
    public static bool InScope(Pawn pawn)=>pawn.InScope;
}
static class BabyBody58 { public static bool IsBaby(Pawn pawn)=>false; }
static class BodyProfile53 {
    internal static bool Enabled=true;
    internal static (bool Ready,int Version) Read(Pawn pawn)=>(true,1);
    internal static float Relative(Pawn pawn)=>1;
}
static class Clothing59 { internal static bool CanDraw(Pawn pawn)=>true; }
