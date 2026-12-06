using System.Runtime.CompilerServices;
using N = System.Numerics;

public readonly record struct Vector3(float x,float y,float z){
    internal N.Vector3 V=>new(x,y,z);
    internal static Vector3 Of(N.Vector3 v)=>new(v.X,v.Y,v.Z);
    public static Vector3 right=>new(1,0,0);
    public float magnitude=>V.Length();
    public static Vector3 up=>new(0,1,0);
    public static Vector3 forward=>new(0,0,1);
    public float sqrMagnitude=>V.LengthSquared();
    public static float Dot(Vector3 a,Vector3 b)=>N.Vector3.Dot(a.V,b.V);
    public static Vector3 operator +(Vector3 a,Vector3 b)=>Of(a.V+b.V);
    public static Vector3 operator -(Vector3 a)=>Of(-a.V);
    public static Vector3 one=>new(1,1,1);
    public Vector3 normalized=>Of(N.Vector3.Normalize(V));
    public static Vector3 operator -(Vector3 a,Vector3 b)=>Of(a.V-b.V);
    public static Vector3 operator *(Vector3 a,float n)=>Of(a.V*n);
    public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>Of(N.Vector3.Lerp(a.V,b.V,t));
    public static Vector3 Slerp(Vector3 a,Vector3 b,float t)=>throw new NotSupportedException();
}
public readonly record struct Matrix4x4(N.Matrix4x4 M){
    public N.Vector4 GetColumn(int axis)=>axis switch {
        0=>new(M.M11,M.M12,M.M13,M.M14),1=>new(M.M21,M.M22,M.M23,M.M24),
        2=>new(M.M31,M.M32,M.M33,M.M34),3=>new(M.M41,M.M42,M.M43,M.M44),_=>throw new ArgumentOutOfRangeException(nameof(axis))
    };
    public static Matrix4x4 TRS(Vector3 v,Quaternion r,Vector3 scale)=>Translate(v)*Rotate(r)*Scale(scale);
    public static Matrix4x4 Rotate(Quaternion q)=>new(N.Matrix4x4.CreateFromQuaternion(q.Value));
    public static Matrix4x4 identity=>new(N.Matrix4x4.Identity);
    public static Matrix4x4 Scale(Vector3 v)=>new(N.Matrix4x4.CreateScale(v.V));
    public static Matrix4x4 Translate(Vector3 v)=>new(N.Matrix4x4.CreateTranslation(v.V));
    public static Matrix4x4 RotateY(float rad)=>new(N.Matrix4x4.CreateRotationY(rad));
    public Matrix4x4 inverse=>N.Matrix4x4.Invert(M,out var inv)?new(inv):throw new InvalidOperationException();
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(b.M*a.M);
    public Vector3 MultiplyPoint3x4(Vector3 v)=>Vector3.Of(N.Vector3.Transform(v.V,M));
    public Vector3 MultiplyVector(Vector3 v)=>Vector3.Of(N.Vector3.TransformNormal(v.V,M));
}
public class Thing { public int DrawColor; }
public class Map {}
public class Pawn {public Map Map=new();public bool Dead,Downed;public bool Spawned=true;
    public Equipment equipment=new(); public Jobs jobs=new(); public Carry carryTracker=new();
    public float Relative=1; public bool Aiming;
}
public class Carry { public Thing CarriedThing; }
public class Jobs { public Driver curDriver=new(); }
public class Driver { public bool asleep; }
public class Equipment { public Thing Primary=new(); }
[Flags] public enum FigureParts { Body=1 }
public class FigureFrame {
    public Pawn Pawn; public FigureParts Hidden=FigureParts.Body; public bool Lying,Carried,Dead;
    public Matrix4x4 Body;
}
class TickManager {public int TicksGame=100;public bool Paused;}
static class Find { public static TickManager TickManager=new(); }
static class Time { public static int frameCount=72;public static double realtimeSinceStartupAsDouble; }
static class Api {
    public static readonly List<Vector3> Cards=new();
    public static readonly List<Vector3[]> Ribbons=new();
    public static readonly List<(Mesh Mesh,Matrix4x4 Root)> QueuedRibbons=new();
    public static void SubmitFigureMesh(object mesh,Material material,Matrix4x4 matrix,MaterialPropertyBlock props,FigureMeshFlags flags){
        if(mesh is Mesh ribbon){
#if FX_LAYERS
            LayerSink.Submit(ribbon,material,matrix,props);
#endif
            QueuedRibbons.Add((ribbon,matrix));Ribbons.Add(ribbon.vertices.Select(matrix.MultiplyPoint3x4).ToArray());
        }
        else Cards.Add(matrix.MultiplyPoint3x4(default));
    }
    public const float HeightSquash=.5f;
    public static Vector3 ReportedMuzzle;
    public static void ReportMuzzle(Pawn pawn,Thing item,Vector3 at,Vector3 back)=>ReportedMuzzle=at;
}
static class PlaybackMod { public const bool GripActive=true; }
static class CarryWearHands { public static float LastWeight=>0; }
static class Appearance54 { public const float DisplayScale=.60f; }
static partial class BodyProfile53 {
    public static bool Enabled=true,OriginalSizeForReview;
    public static (bool Target,float RelativeScale) Read(Pawn p)=>(true,p.Relative);
}
static class BedRest { public static Matrix4x4 FigureRoot(FigureFrame f,Matrix4x4 root)=>root; }
static class ChildBody57 { public static Matrix4x4 GroundRoot(FigureFrame f,Matrix4x4 root,float ratio)=>root; }
static class BabyBody58 { public static Matrix4x4 GroundRoot(FigureFrame f,Matrix4x4 root,float ratio)=>root; }
static class BodyVariants53 { public static object ForPawn(Pawn p)=>null; }
static class HandPoses { public static object BaseBody; public static float RadiusFor(object model)=>throw new NotSupportedException(); }
static class Clothing59 {
    public class Fit { public float Radius=.125f; }
    static readonly Fit fit=new();
    public static Fit HandPlacementFor(Pawn pawn)=>fit;
}
[Flags] enum EquipmentVisualPart { None=0,Main=1,Sheath=2,Carried=4 }
static partial class WeaponEquipment59 {
    readonly record struct GripDef(string Part,Vector3 Point,Vector3 Palm,float Radius);
    readonly record struct Socket(string Part,Vector3 Point,Vector3 Axis);
    sealed class ProjectileData {public string partId;}
    sealed class Def {public ProjectileData projectile; public string mainPart="body",sheathPart="cover"; }
    sealed class MotionDef { public object reloadPart; }
    sealed class Motion { public MotionDef Data; }
    sealed class LoadedPart {public bool[] HiddenAttachedSlots={false};}
    sealed class SpriteDef {public string Kind;public bool Failed;}
    sealed class Asset {
        public SpriteDef Sprite; public Motion Motion; public Def Data=new();
        public Dictionary<string,LoadedPart> Parts=new(){["body"]=new(),["cover"]=new()};
        public Dictionary<string,GripDef> Grips=new(){["main"]=new("body",new(0,1,0),new(0,0,1),1)};
        public Dictionary<string,Socket> Sockets=new(){["muzzle"]=new("body",new(0,1,2),new(0,0,1)),["stowed"]=new("cover",new(0,0,0),new(1,0,0))};
    }
    readonly record struct ReloadInput { public bool SamePose(ReloadInput sample)=>true; public bool SameAuthority(ReloadInput other)=>true; }
    sealed class WeaponPartPose59 { public bool Visible=true; public Matrix4x4 BodyLocal; public int FrameIndex; }
    sealed class WeaponPose59 {
        public string CarriedPart,LeftGrip,RightGrip="main",LeftGripBlendTarget,MuzzleSocket="muzzle";
        public Verb ActiveVerb; public float AttackProgress; public int AttackTick=-1;
        public float LeftGripBlend; public bool Held=true,Aiming; public Vector3 AimDirection;
        public Dictionary<string,WeaponPartPose59> Parts=new();
    }
    sealed class StanceVisual { public int Tick; public double Clock; public StanceVisual Fork()=>(StanceVisual)MemberwiseClone(); }
    static double StanceClock(bool detailed,int tick)=>detailed?CombatClock:tick;
    static bool SeenOnInventoryMount(Pawn pawn,Thing item,Asset asset)=>false;
    sealed partial class State {
        public Thing Item,LeftOwner,RightOwner; public Asset Asset; public WeaponPose59 Pose; public StanceVisual Visual; public bool FromInventoryMount;
        public bool ReloadFigureVisible; public ReloadInput ObservedReload;
        public int Frame=-1,TakeoverFrame=-1,DrawFrame=-1,PartDraws,SurfaceDraws,ClaimFrame=-1,Block,Ink;
        public Matrix4x4 Body;
    }
    static readonly ConditionalWeakTable<Pawn,State> states=new();
    static readonly Asset model=new();
    static Asset ForWeapon(Pawn pawn,Thing item)=>model;
    static bool VisualScope(Pawn p)=>true;
    static bool FrameAllowsReload(FigureFrame f)=>true;
    static ReloadInput ObserveReload(Pawn p,Thing item)=>throw new NotSupportedException();
    static bool ReloadCurrent(Pawn p,State s)=>true;
    public static int Samples;
    static void BuildLocalPose(State s,Pawn pawn) {
        Samples++;s.Pose.Aiming=pawn.Aiming;
        if(Swinging){s.Pose.ActiveVerb=new();s.Pose.AttackProgress=.4f;s.Pose.AttackTick=599;}
        var rotation=pawn.Aiming?AimLocal(s,s.Body,new(0,0,1)):Matrix4x4.identity;
        s.Pose.Parts["cover"].BodyLocal=Matrix4x4.Translate(new(-2,.5f,0));
        s.Pose.Parts["body"].BodyLocal=Matrix4x4.Translate(new(1,0,0))*rotation;
    }
    static void UpdateLoadedProjectile(Pawn p,State s){}
    static void ConfigurePartDrawing(int color,int block,int ink){}

    public static Matrix4x4 Mesh;
    static int DrawPart(object part,Matrix4x4 matrix,int block,int ink,int frame,bool attached,bool requireWitness){
        if(ReferenceEquals(part,model.Parts["body"]))Mesh=matrix;
        return 1;
    }
    static bool DrawSprite(State s,Matrix4x4 matrix)=>throw new NotSupportedException();
    internal static bool OwnsCarried(FigureFrame f,Matrix4x4 m)=>false;
    internal static (float Left,float Right) GripWeights(Pawn p)=>(1,1);
    public static void CombatFreeHands(FigureFrame f,Vector3 al,Vector3 ar,ref Vector3 l,ref Vector3 r,bool lh,bool rh){}
    public static Matrix4x4 CombatBodyRoot(FigureFrame f,Matrix4x4 root)=>root;
    public static bool Submit(Pawn pawn){
#if PLACEMENT
        return TryPlacedState(pawn,out var s)&&(Draw(pawn,s,true)&EquipmentVisualPart.Main)!=0;
#else
        return (Draw(pawn,states.GetOrCreateValue(pawn),true)&EquipmentVisualPart.Main)!=0;
#endif
    }
}
