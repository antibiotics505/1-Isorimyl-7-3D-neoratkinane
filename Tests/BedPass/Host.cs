using N = System.Numerics;

public record struct Vector3(float x,float y,float z) {
    public static readonly Vector3 zero=new(), right=new(1,0,0), up=new(0,1,0), forward=new(0,0,1);
    public N.Vector3 V=>new(x,y,z);
    public static Vector3 From(N.Vector3 v)=>new(v.X,v.Y,v.Z);
    public float magnitude=>V.Length();
    public static Vector3 operator +(Vector3 a,Vector3 b)=>From(a.V+b.V);
    public static Vector3 operator -(Vector3 a,Vector3 b)=>From(a.V-b.V);
    public static Vector3 operator -(Vector3 a)=>From(-a.V);
    public static Vector3 operator *(Vector3 a,float b)=>From(a.V*b);
    public static float Dot(Vector3 a,Vector3 b)=>N.Vector3.Dot(a.V,b.V);
}
record struct Quaternion(N.Quaternion Q) {
    public static Quaternion identity=>new(N.Quaternion.Identity);
    public static Quaternion AngleAxis(float a,Vector3 axis)=>new(N.Quaternion.CreateFromAxisAngle(axis.V,a*Mathf.Deg2Rad));
    public static Vector3 operator *(Quaternion q,Vector3 v)=>Vector3.From(N.Vector3.Transform(v.V,q.Q));
}
record struct Matrix4x4(N.Matrix4x4 M) {
    public static Matrix4x4 identity=>new(N.Matrix4x4.Identity);
    public static Matrix4x4 Scale(Vector3 v)=>new(N.Matrix4x4.CreateScale(v.V));
    public static Matrix4x4 Translate(Vector3 v)=>new(N.Matrix4x4.CreateTranslation(v.V));
    public static Matrix4x4 Rotate(Quaternion q)=>new(N.Matrix4x4.CreateFromQuaternion(q.Q));
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(b.M*a.M);
    public Vector3 MultiplyVector(Vector3 p)=>Vector3.From(N.Vector3.TransformNormal(p.V,M));
    public Vector3 MultiplyPoint3x4(Vector3 p)=>Vector3.From(N.Vector3.Transform(p.V,M));
}
static class Mathf {
    public const float Deg2Rad=MathF.PI/180;
    public static float Sin(float n)=>MathF.Sin(n);
    public static float Lerp(float a,float b,float k)=>a+(b-a)*Math.Clamp(k,0,1);
    public static float InverseLerp(float a,float b,float v)=>Math.Clamp((v-a)/(b-a),0,1);
    public static float SmoothStep(float a,float b,float t)=>Lerp(a,b,t*t*(3-2*t));
    public static float MoveTowards(float a,float b,float d)=>a+Math.Clamp(b-a,-d,d);
}
public class JobDriver { public bool asleep; }
public class Jobs { public JobDriver curDriver=new(){asleep=true}; }
public record struct IntVec3 {public Vector3 ToVector3()=>Vector3.forward;}
public record struct Rot4 { public IntVec3 FacingCell=>default; }
public class Building_Bed { public Rot4 Rotation; public int SleepingSlotsCount=2; }
public enum PawnPosture { Standing, Lying }
public class Pawn {
#if PAIRED
    public ThingDef def=new();public object story=new();
#endif
    public int thingIDNumber=1; public bool Downed,Dead,Spawned=true; public Jobs jobs=new();
    public Building_Bed Bed=new(); public int? Slot=0;
    public PawnPosture GetPosture()=>PawnPosture.Lying;
    public Building_Bed CurrentBed()=>Bed;
}
public class FigureFrame { public Pawn Pawn=new(); public bool BodyShown,Lying=true,Dead,Crawling,Carried; }
static class Api { public static class Dev {public const bool View3DActive=true;} public static float HeightSquash=1; }
static class Time {public static int frameCount=2;}
class TickManager {public int TicksGame;}
static class Find {public static TickManager TickManager=new();}
static class RestUtility { public static Building_Bed CurrentBed(Pawn pawn,out int? slot){slot=pawn.Slot;return pawn.Bed;} }
static class ChildBody57 {
    public static Vector3 AdultNeck=>new(0,.7f,0); public static Vector3 Neck=>AdultNeck;
    public const float HeadScale=1; public static bool IsChild(Pawn p)=>false;
}
static class BabyBody58 {
    public static Vector3 Neck=>ChildBody57.AdultNeck; public const float HeadScale=1; public static bool IsBaby(Pawn p)=>false;
}
class Fit {public float Radius; public Vector3 BodySize;}
class Contact {public Vector3[] Hip,Shoulder; public float Height(Vector3[] v,Matrix4x4 m)=>throw new NotSupportedException();}
static class Clothing59 {
    public static bool CanDraw(Pawn p)=>true; public static bool Scoped(Pawn p)=>PlaybackMod.InScope(p);
#if PAIRED
    public static bool Fallback(Pawn p)=>false;
#endif
    public static Fit HandPlacementFor(Pawn p)=>null;
}
static class DailyHands {
    public static Vector3 Mouth=>new(); public static Contact BackOf(Fit f)=>throw new NotSupportedException();
    public static void BeginFigure(Pawn p){}
}
static class BodyProfile53 {
#if PAIRED
    public static bool ReadyForRender(Pawn pawn)=>true;
#endif
    public static Matrix4x4 UnposedRoot(FigureFrame f)=>Matrix4x4.identity; }
static partial class PlaybackMod {
    public static bool Ready=true,Enabled=true; public static bool ReviewSession;
#if PAIRED
    static HashSet<int> TestPawns=new();
    public static void Register(ThingDef race)=>RegisterSharedFigure(race);
    public static int Draws;
    static void DrawOwnedFigure(FigureFrame f){Draws++;Draw(f);}
#else
    public static bool InScope(Pawn p)=>true;
#endif
    public static Matrix4x4 HeadPose(FigureFrame f)=>BedRest.Head(f.Pawn,Matrix4x4.identity);
}
static partial class BedRest {
    // Synthetic two-slot bed. No asset loader or mattress mesh is required.
    static Rest Resolve(Pawn pawn,Building_Bed bed,int slot) {
        var s=states.GetOrCreateValue(pawn);s.Bed=bed;s.Slot=slot;s.Pillow=new(6+slot,0,9);return s;
    }
    public static Vector3 Blanket(FigureFrame f,Building_Bed bed,Vector3 origin) {
        AlignBlanket(f.Pawn,bed,ref origin,0,1);return origin;
    }
    public static Vector3 LastMeasured(Pawn p)=>states.GetOrCreateValue(p).HeadOffset;
}
