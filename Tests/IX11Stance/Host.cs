using N = System.Numerics;

readonly record struct Vector2(float x,float y) {
    public static Vector2 zero=>default;
    public static Vector2 Lerp(Vector2 a,Vector2 b,float t)=>new(Mathf.Lerp(a.x,b.x,t),Mathf.Lerp(a.y,b.y,t));
    public static Vector2 operator *(Vector2 a,float k)=>new(a.x*k,a.y*k);
}
record struct Vector3(float x,float y,float z) {
    internal N.Vector3 V=>new(x,y,z);
    internal static Vector3 Of(N.Vector3 v)=>new(v.X,v.Y,v.Z);
    public static Vector3 forward=>new(0,0,1);public static Vector3 up=>new(0,1,0);public static Vector3 one=>new(1,1,1);
    public float sqrMagnitude=>V.LengthSquared();
    public void Normalize(){if(sqrMagnitude>0)this=Of(N.Vector3.Normalize(V));}
    public static Vector3 Cross(Vector3 a,Vector3 b)=>Of(N.Vector3.Cross(a.V,b.V));
    public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>Of(N.Vector3.Lerp(a.V,b.V,Mathf.Clamp01(t)));
    public static Vector3 operator *(Vector3 a,float k)=>Of(a.V*k);
    public static Vector3 operator +(Vector3 a,Vector3 b)=>Of(a.V+b.V);
    public static Vector3 operator -(Vector3 a,Vector3 b)=>Of(a.V-b.V);
}
readonly record struct Quaternion(N.Quaternion Q){
    public static Quaternion identity=>new(N.Quaternion.Identity);
    public static Quaternion Euler(Vector3 degrees)=>new(N.Quaternion.CreateFromYawPitchRoll(degrees.y*Mathf.Deg2Rad,degrees.x*Mathf.Deg2Rad,degrees.z*Mathf.Deg2Rad));
    public static Quaternion AngleAxis(float degrees,Vector3 axis)=>new(N.Quaternion.CreateFromAxisAngle(axis.V,degrees*Mathf.Deg2Rad));
    public static Quaternion operator *(Quaternion a,Quaternion b)=>new(a.Q*b.Q);
    public static Vector3 operator *(Quaternion a,Vector3 v)=>Vector3.Of(N.Vector3.Transform(v.V,a.Q));
    public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>new(N.Quaternion.Slerp(a.Q,b.Q,Mathf.Clamp01(t)));
}
readonly record struct Matrix4x4(N.Matrix4x4 M){
    public Vector3 GetColumn(int i)=>i==3?Vector3.Of(M.Translation):throw new NotSupportedException();
    public Quaternion rotation=>new(N.Quaternion.CreateFromRotationMatrix(M));
    public Matrix4x4 inverse=>N.Matrix4x4.Invert(M,out var m)?new(m):throw new InvalidOperationException();
    public static Matrix4x4 identity=>new(N.Matrix4x4.Identity);
    public static Matrix4x4 TRS(Vector3 pos,Quaternion rot,Vector3 scale)=>new(N.Matrix4x4.CreateScale(scale.V)*N.Matrix4x4.CreateFromQuaternion(rot.Q)*N.Matrix4x4.CreateTranslation(pos.V));
    public static Matrix4x4 Translate(Vector3 v)=>new(N.Matrix4x4.CreateTranslation(v.V));
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(b.M*a.M);
}
static class Mathf {
    public const float PI=MathF.PI,Deg2Rad=PI/180f;
    public static float Exp(float v)=>MathF.Exp(v);public static float Sin(float v)=>MathF.Sin(v);
    public static float Min(float a,float b)=>Math.Min(a,b);public static float Clamp01(float a)=>Math.Clamp(a,0,1);
    public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
    public static float SmoothStep(float a,float b,float t){t=Clamp01(t);return Lerp(a,b,t*t*(3-2*t));}
    public static float InverseLerp(float a,float b,float v)=>Clamp01((v-a)/(b-a));
    public static float MoveTowards(float a,float b,float d)=>Math.Abs(a-b)<=d?b:a+Math.Sign(b-a)*d;
}
class TickManager {public int TicksGame;public bool Paused;}
static class Find {public static TickManager TickManager;}
static class Time {public static double realtimeSinceStartupAsDouble;}
enum WeaponState59 {Normal,Ready,Combat}
enum PawnPosture {Standing}
class Stance_Busy {public int ticksLeft,startedTick;}
class Stance_Cooldown:Stance_Busy {}
class Stance_Warmup:Stance_Busy {}
class Stances {public Stance_Busy curStance;}
class Job {public Def def=new();}
class Def {public bool neverShowWeapon;}
class Pawn {public Stances stances=new();public Job CurJob;public PawnPosture GetPosture()=>PawnPosture.Standing;}
static class RestUtility {public static bool InBed(Pawn p)=>false;}
class FigureFrame {public Pawn Pawn=new();}
static partial class WeaponEquipment59 {
    static bool CombatMotionEnabled=true; static bool VisualScope(Pawn p)=>true;
    static float CombatClock=>BodyPartMotion.Clock;
    const float GripContactBlendTicks=6;
    class RangedActionData {}
    class VerbProps {public bool IsMeleeAttack;}
    class Verb {public VerbProps verbProps=new();public int LastShotTick;}
    class Pose {
        public bool Aiming,Held; public Verb ActiveVerb;public WeaponState59 State;public string MainPart,SheathPart,LeftGrip,RightGrip;
        public int AttackTick,AttackAgeTicks;
        public float AttackProgress,WarmupProgress,DrawProgress,LeftGripWeight,RightGripWeight;
        public Vector3 AimDirection=Vector3.forward;
        public Matrix4x4 StowedBodyLocal,RootBodyLocal;public Dictionary<string,Part> Parts=new(){{"body",new()}};
    }
    class Part {public bool Visible;public Matrix4x4 BodyLocal,Rest=Matrix4x4.identity;}
    class Grip {public Vector3 Point;}
    class Data {public string mainPart="body",sheathPart,heldLeftGrip,heldRightGrip="main";public float scale=1;}
    class Asset {
        public Motion Motion=new(){Data=new(),Waypoints=[]};public object Sprite;public Vector3 Forward=Vector3.forward;
        public Data Data=new();public Dictionary<string,Part> Parts=new(){{"body",new()}};public Dictionary<string,Grip> Grips=new(){{"main",new()}};
    }
    class State {public Asset Asset=new();public Pose Pose=new();public StanceVisual Visual=new();public object Item=new();}
    class Mount {public Matrix4x4 Stowed;public (Vector3 Contact,Quaternion Rotation)[] Path;}
    class CombatMotion {public int MeleeEventTick=-1,MeleeIndex;}
    static readonly CombatMotion combat=new();
    static CombatMotion CombatFor(Pawn pawn,object item)=>combat;
    static Mount SpriteMountFor(FigureFrame f,State s)=>null;
    static Matrix4x4 EquippedStowMatrix(FigureFrame f,State s)=>Matrix4x4.identity;
}
