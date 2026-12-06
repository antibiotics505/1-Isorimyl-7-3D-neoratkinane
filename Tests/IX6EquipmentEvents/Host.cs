using System.Runtime.CompilerServices;
public readonly partial record struct Vector3(float x,float y,float z) {
    public Vector3 normalized=>this*(1/magnitude);
    public float magnitude=>MathF.Sqrt(x*x+y*y+z*z);
    public static Vector3 right=>new(1,0,0);
    public static Vector3 up=>new(0,1,0);
    public static Vector3 forward=>new(0,0,1);
    public static Vector3 operator *(Vector3 a,float b)=>new(a.x*b,a.y*b,a.z*b);
    public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
}
public readonly partial record struct Matrix4x4(float Size) {
    public static Matrix4x4 Scale(Vector3 scale)=>new(scale.x);
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(a.Size*b.Size);
    public Vector3 MultiplyPoint3x4(Vector3 point)=>point*Size;
    public Vector3 MultiplyVector(Vector3 axis)=>axis*Size;
}
public class Map {}
public class ThingDef {public string defName;}
public class Thing {public ThingDef def=new(){defName="test-item"};public int DrawColor;}
public class Equipment {public Thing Primary=new();}
public partial class Pawn {public Map Map=new();public Equipment equipment=new();}
public class Verb {public Pawn CasterPawn;public Thing EquipmentSource;}
public partial class Projectile {public Pawn Launcher; public Thing Weapon; public ThingDef EquipmentDef=>Weapon.def;public ThingDef def=new(){defName="test-flight"};}
public class FleckDef {public FleckGraphic graphicData=new();}
public class FleckGraphic {public Picture Graphic=new();} public class Picture {public object MatSingle;}
static class Time { public static int frameCount=10; }
static class Find { public static Ticks TickManager=new(); public class Ticks{public int TicksGame=17;} }
static partial class Mathf {public static float Clamp(float n,float min,float max)=>Math.Clamp(n,min,max);}
static partial class Projectiles {public static int Flashes;public static Pawn LastFlasher;}
static partial class Api {
    public const float HeightSquash=1;
    public static bool ViewReady=true;
    public static int Reports;
    public static void ReportMuzzle(Pawn p,Thing t,Vector3 at,Vector3 back)=>Reports++;
}
[Flags] enum EquipmentVisualPart {None=0,Main=1,Sheath=2,Carried=4}
static partial class WeaponEquipment59 {
    static bool CombatEffectsEnabled=>true;
    static bool CombatMotionEnabled=>true;
    static bool VisualScope(Pawn p)=>true;
#if !LAUNCH
    static bool InScope(Pawn p)=>true;
#endif
    sealed partial class FlightPart {public Asset Asset;public Thing Weapon; public int LaunchTick;public Vector3 Scale;}
    sealed class SpriteAsset {public string Kind; public bool Failed;}
    sealed class ProjectileData {public string partId="flying",defName="test-flight";}
    sealed class Def {public string mainPart="body",sheathPart;public ProjectileData projectile;}
    sealed class MotionData {public object reloadPart;} sealed class Motion {public MotionData Data;}
    sealed class Asset {public Motion Motion;
        public SpriteAsset Sprite; public Def Data=new();
        public Dictionary<string,Surface> Parts=new(){["body"]=new(),["barrel"]=new(),["flying"]=new()};
        public Dictionary<string,Socket> Sockets=new(){["muzzle"]=new("barrel",Vector3.forward,Vector3.forward)};
    }
    sealed partial class Surface {public bool Accepted=true,Fault;public bool[] HiddenAttachedSlots=[false];}
    readonly record struct Socket(string Part,Vector3 Point,Vector3 Axis);
    sealed class PartPose {public bool Visible=true;public int FrameIndex;public Matrix4x4 BodyLocal=new(1);}
    sealed class Pose {public bool Held=true;public string MuzzleSocket="muzzle",CarriedPart;public Thing CarriedItem;public Dictionary<string,PartPose> Parts=new(){["body"]=new(),["barrel"]=new(),["flying"]=new()};}
    readonly record struct ReloadInput {public bool SameAuthority(ReloadInput other)=>true;}
    sealed class State {public Thing Item;public Asset Asset;public Pose Pose=new();public int Frame,TakeoverFrame=-1,SurfaceDraws,PartDraws,Block,Ink;public ReloadInput ObservedReload;public Matrix4x4 Body=new(1);public EquipmentPlacement LastPlacement;public State Fork()=>(State)MemberwiseClone();}
    sealed class Fx {public int FlashTick=-1;public float FlashScale;public double Flash;public object FlashMaterial;}
    static readonly Dictionary<string,Asset> assets=new();
    static readonly ConditionalWeakTable<Pawn,State> states=new();
    static readonly ConditionalWeakTable<Projectile,FlightPart> projectileParts=new();
    static readonly Fx fx=new();
    static Fx FxFor(Pawn pawn,Thing item)=>fx;
    static Fx NestedEffectHistory(Pawn pawn,Thing item)=>fx;
    static float CombatClock=>600;
    static int projectileLaunches;
    static void RecordReleaseShot(Pawn p,Thing weapon){}
    static void CombatShot(Pawn p,Thing weapon){}
    static void CombatProjectileFx(Projectile p){}
    static Thing projectileEquipment(Projectile projectile)=>projectile.Weapon;
    static ReloadInput ObserveReload(Pawn p,Thing item)=>default;
    static bool ReloadCurrent(Pawn p,State s)=>true;
    static void UpdateLoadedProjectile(Pawn p,State s){}
    static void ConfigurePartDrawing(int color,int block,int ink){}
    static bool DrawSprite(State s,Matrix4x4 m)=>throw new NotSupportedException();
    static int DrawPart(Surface part,Matrix4x4 matrix,int block,int ink,int frameIndex,bool attached,bool requireWitness)=>part.Fault?throw new ArithmeticException("injected equipment draw failure"):part.Accepted?1:0;
    static void DrawCombatEffects(Pawn p,State s,Matrix4x4 body)=>EffectCalls++;
    static void DrawCombatEffects(Pawn p,State s,EquipmentPlacement placed)=>EffectCalls++;
#if PRESENTATION
    static void DrawCombatEffects(Pawn p,State s,EquipmentPlacement placed,PresentedEquipment shown)=>EffectCalls++;
#endif
    public static int EffectCalls;
    readonly record struct EquipmentPlacement(Matrix4x4 Body) {public EquipmentPlacement Physical()=>this;public Matrix4x4 Root(State s,string id)=>Body;}
    static State SampleFor(Pawn p){
#if PLACEMENT
        return StateForFigure(p);
#else
        return states.GetOrCreateValue(p);
#endif
    }
    public static Pawn Pawn(bool arrow=false){
        var pawn=new Pawn();var asset=new Asset();
        if(arrow)asset.Data.projectile=new();
        assets["test-item"]=asset;states.Add(pawn,new State{Item=pawn.equipment.Primary,Asset=asset,Frame=Time.frameCount});
        return pawn;
    }
    public static void Pass(Pawn p,Action body){
#if FIGURE_PASS
        BeginEquipmentFigure(p,out var scope);
#if PRESENTATION
        Exception fault=null;
        try{body();}catch(Exception e){fault=e;throw;}finally{EndEquipmentFigure(scope,fault);}
#else
        try{body();}finally{EndEquipmentFigure(scope);}
#endif
#else
        states.GetOrCreateValue(p).TakeoverFrame=-1;
        body();
#endif
    }
    public static void Observe(Pawn p,float size=1){
        var s=SampleFor(p);s.Body=new(size);s.Frame=Time.frameCount;s.TakeoverFrame=Time.frameCount;
#if FIGURE_PASS
        figurePass.Owner=s;figurePass.Item=s.Item;
#if PLACEMENT
        figurePass.Placement=s.LastPlacement=new(s.Body);
        figurePass.Placed=true;
#endif
#endif
    }
    public static void Draw(Pawn p,bool main=true,bool muzzle=true,bool flight=true,bool fault=false){
        var s=SampleFor(p);
        s.Asset.Parts["body"].Accepted=main;s.Asset.Parts["barrel"].Accepted=muzzle;s.Asset.Parts["flying"].Accepted=flight;
        s.Asset.Parts["body"].Fault=fault;
        try{Draw(p,s,true);}finally{s.Asset.Parts["body"].Fault=false;}
    }
    public static float? SocketDepth(Pawn p)=>TrySocketDrawingWorld(p,p.equipment.Primary,"muzzle",out var at,out _)?at.z:null;
    public static bool NativeFlash(Pawn p)=>CombatFlashPrefix(p.Map,new FleckDef(),1,new Verb{CasterPawn=p,EquipmentSource=p.equipment.Primary});
    public static float? Flight(Pawn p){
        var projectile=new Projectile{Weapon=p.equipment.Primary,Launcher=p};
        ProjectileLaunched(projectile);
        return projectileParts.TryGetValue(projectile,out var flight)?flight.Scale.x:null;
    }
}

static class BodyPartMotion {public static double PreciseClock=>600;}
