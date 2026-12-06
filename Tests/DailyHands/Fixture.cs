namespace Fixture;

// Test inputs for the managed daily-hands path. Unsupported draw/geometry branches throw.
partial class Thing {
    public Def def = new(); public Vector3 DrawPos; public bool Spawned;
    public Graphic Graphic => throw new NotSupportedException();
    public Color DrawColor => default;
}
partial class Def { public string defName; public bool IsIngestible; }
class Graphic { public Vector3 drawSize; }
class Building : Thing {
    public CellRect? Rect;
    public CellRect OccupiedRect() => Rect ?? throw new NotSupportedException();
}
class Frame : Building {}
class Plant : Thing {}
class Corpse : Thing {}
partial class JobDriver {
    public bool asleep; public int CurToilIndex, ticksLeftThisToil;
    public bool ModifyCarriedThingDrawPos(ref Vector3 pos, ref bool flip) => false;
}
class Jobs { public JobDriver curDriver = new(); }
class Carry { public Thing CarriedThing; }
partial class Path { public bool Moving; }
partial class Job { public Def def; public Target targetA = new(), targetB = new(); }
class Target { public Thing Thing; public IntVec3 Cell; }
partial class Pawn : Thing {
    public int thingIDNumber; public Jobs jobs = new(); public Carry carryTracker = new();
    public Path pather = new(); public Job CurJob = new(); public object Map = new();
    public IntVec3 Position; public float BodySize = 1; public bool Drafted, Downed;
    #if !PATIENT_CONTACT
    public Building CurrentBed() => null;
    public PawnPosture GetPosture() => default;
    #endif
}
#if !PATIENT_CONTACT
static class RestUtility {
    public static Building CurrentBed(Pawn p,out int? slot){slot=null;return p.CurrentBed();}
}
#endif
enum PawnPosture { Standing, Lying }
partial class FigureFrame {
    public Pawn Pawn; public bool BodyShown=true,Crawling; public bool Dead, Carried, Lying, Seated; public float Yaw, Size=1;
    public void AttachToBody(ModelHandle m, Matrix4x4 x, Color c, string material) => throw new NotSupportedException();
}
readonly record struct IntVec3(int x=0, int z=0) {
    public Vector3 ToVector3() => new(x,0,z);
    public Vector3 ToVector3Shifted() => new(x+.5f,0,z+.5f);
    public List<Thing> GetThingList(object map) => map is Dictionary<IntVec3,List<Thing>> grid
        ? grid[this] : throw new NotSupportedException();
    public bool HasEatSurface(object map) => false;
    public bool InBounds(object map) => true;
}
struct CellRect { public int minX, maxX, minZ, maxZ; public IntVec3[] Cells => Contents ?? throw new NotSupportedException(); public IntVec3[] Contents; }
partial struct Vector3(float x,float y,float z) {
    public float x=x,y=y,z=z;
    public static Vector3 Max(Vector3 a,Vector3 b)=>new(MathF.Max(a.x,b.x),MathF.Max(a.y,b.y),MathF.Max(a.z,b.z));
    public static Vector3 forward=>new(0,0,1); public static Vector3 up=>new(0,1,0); public static Vector3 right=>new(1,0,0);
    public static Vector3 one=>new(1,1,1); public static Vector3 zero=>default;
    public float sqrMagnitude => x*x+y*y+z*z; public float magnitude => MathF.Sqrt(sqrMagnitude);
    public Vector3 normalized => this*(1/magnitude);
    public float MagnitudeHorizontal()=>MathF.Sqrt(x*x+z*z);
    public IntVec3 ToIntVec3()=>default;
    public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
    public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
    public static Vector3 operator -(Vector3 a)=>a*-1;
    public static Vector3 operator *(Vector3 a,float t)=>new(a.x*t,a.y*t,a.z*t);
    public static Vector3 operator /(Vector3 a,float t)=>a*(1/t);
    public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>a+(b-a)*Math.Clamp(t,0,1);
    public static Vector3 Scale(Vector3 a,Vector3 b)=>new(a.x*b.x,a.y*b.y,a.z*b.z);
    public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
    public static Vector3 ClampMagnitude(Vector3 a,float m)=>a.magnitude>m?a.normalized*m:a;
}
struct Quaternion {
    public static Quaternion identity=>default;
    public static Quaternion Euler(float x,float y,float z)=>throw new NotSupportedException();
    public static Quaternion AngleAxis(float a,Vector3 v)=>a==0?default:throw new NotSupportedException();
    public static Quaternion FromToRotation(Vector3 a,Vector3 b)=>throw new NotSupportedException();
    public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>throw new NotSupportedException();
    public static Quaternion operator *(Quaternion a,Quaternion b)=>throw new NotSupportedException();
    public static Vector3 operator *(Quaternion a,Vector3 b)=>b;
}
struct Matrix4x4 {
    public static Matrix4x4 Rotate(Quaternion q)=>throw new NotSupportedException();
    public static Matrix4x4 identity=>default;
    public static Matrix4x4 Scale(Vector3 v)=>v.x==1 && v.y==1 && v.z==1?default:throw new NotSupportedException();
    public static Matrix4x4 TRS(Vector3 v,Quaternion q,Vector3 s)=>throw new NotSupportedException();
    public static Matrix4x4 Translate(Vector3 v)=>new(){offset=v};
    Vector3 offset;
    public Vector3 GetColumn(int axis)=>axis switch {0=>Vector3.right,1=>Vector3.up,2=>Vector3.forward,3=>offset,_=>throw new ArgumentOutOfRangeException(nameof(axis))};
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(){offset=a.offset+b.offset};
    public Matrix4x4 inverse=>Translate(-offset);
    public Vector3 MultiplyPoint3x4(Vector3 v)=>v+offset; public Vector3 MultiplyVector(Vector3 v)=>v;
}
static class Mathf {
    public const float PI=MathF.PI, Deg2Rad=PI/180, Rad2Deg=180/PI;
    public static float Min(float a,float b)=>Math.Min(a,b);
    public static float Max(float a,float b)=>Math.Max(a,b);
    public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
    public static float Sqrt(float f)=>MathF.Sqrt(f);
    public static float Sin(float f)=>MathF.Sin(f); public static float Cos(float f)=>MathF.Cos(f);
    public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b); public static float Clamp01(float v)=>Clamp(v,0,1);
    public static float Repeat(float t,float length)=>t-length*MathF.Floor(t/length);
    public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
    public static float InverseLerp(float a,float b,float v)=>a==b?0:Clamp01((v-a)/(b-a));
    public static float SmoothStep(float a,float b,float t){ t=Clamp01(t);return Lerp(a,b,t*t*(3-2*t)); }
    public static float MoveTowards(float a,float b,float d)=>a+Math.Clamp(b-a,-d,d);
}
partial class HandPlacement { public class Result {
    public float Scale=1;
    public Vector3 BodySize=new(.6f,1,.4f), MotionScale=Vector3.one;
    public Vector3 SleepHighRight,SleepHighLeft,SleepLowLeft,SleepLowRight,MotionRight,MotionLeft,NarrowRight,NarrowLeft,RaisedRight,RaisedLeft;
    public float WorkFront=.25f, Radius=.05f, TransitFront=.4f, TransitLeftX=-.4f, TransitRightX=.4f;
    public bool PreferFolded;
} }
class Model { public float maxX,minX,maxY,maxZ,minZ; }
class ModelHandle {}
struct Color { public static Color white=>default; }
class ModelDef { public float rotation,scale; public bool spriteTint; }
class PickModel { public bool HasModel; public Model Pick(Thing t)=>throw new NotSupportedException(); public ModelDef def; }
class Form { public Form3D form; public PickModel model; }
enum Form3D { Model }
static class Forms {
    public static Form For(Def d)=>throw new NotSupportedException();
    public static Func<Building,float> Height = _ => throw new NotSupportedException();
    public static float HeightOf(Building b)=>Height(b);
    public static float ItemThickness(Def d)=>throw new NotSupportedException();
}
static class DynamicModels {
    public static Action<Model,Vector3,float,Vector3> Submit = (_,_,_,_) => throw new NotSupportedException();
    public static void Draw(Model m,Vector3 p,float yaw,Vector3 scale,Color c,object swatch)=>Submit(m,p,yaw,scale);
}
static class SpriteColors { public static Color MeanFor(Thing t)=>throw new NotSupportedException(); }
static class R3DTextures { public static object StuffSwatch(Thing t)=>throw new NotSupportedException(); }
static class SpriteSolids { public static bool DrawLying(Thing t,Vector3 p,float thickness,float k)=>throw new NotSupportedException(); }
static class OpenBooks { public static Model For(Thing t)=>throw new NotSupportedException(); }
class TickManager { public int TicksGame; public bool Paused; }
static class Find { public static TickManager TickManager=new(); }
static class Time { public static int frameCount; public static double realtimeSinceStartupAsDouble; }
static partial class Api { public const float HeightSquash=1; }
static partial class HandPoses { public static int LastPose; }
#if !HAND_GAME_CLOCK
static class BodyPartMotion { public static float Clock; public static double PreciseClock=>Clock; }
#endif
static class ChildBody57 { public static Vector3 AdultNeck=>new(0,.7f,0); public static Vector3 Neck=>AdultNeck; public const float HeadScale=1; public static bool IsChild(Pawn p)=>false; public static Matrix4x4 Head=>default; }
static partial class BedRest {
    #if !PATIENT_CONTACT
    public static void BeginFigure(Pawn p){}
    public static bool TryGetPatientBody(Pawn p,Building bed,int? slot,out Matrix4x4 body){body=default;return false;}
    public static bool InBed(Pawn p)=>false;
    #endif
    public static float AngleFor(Pawn p)=>0;
}
static partial class BodyProfile53 { public static float Relative(Pawn p)=>1; }
static class Gen { public static int HashOffset(Pawn p)=>p.thingIDNumber; }
static class BenchTops { public static float TopOf(Building b)=>Forms.HeightOf(b); }
static class JobDefOf { public static Def HaulToContainer=new(), Lessontaking=new(); }
static partial class PlaybackMod { public static bool ShowHands=true, DailyActive=true, Enabled=true;
    #if !PATIENT_CONTACT
    public static bool TryGetBodyFrame(Pawn p,out Matrix4x4 m){m=default;return false;}
    #endif
}
static partial class DailyHands {
    static Vector3 Mouth; static Model hammer;
    #if !STATION_STOOL
    static bool AtRecipeStool(Pawn p,State s)=>throw new NotSupportedException();
    static void DrawStool(Vector3 o,float y,float w,float h)=>throw new NotSupportedException();
    #endif
    static ModelHandle modelHandle(Model model)=>new();
    static void NativeOffer(Pawn p,Model m)=>throw new NotSupportedException();
    #if !STATION_STOOL
    static Model part(string id)=>throw new NotSupportedException();
    #endif
}
