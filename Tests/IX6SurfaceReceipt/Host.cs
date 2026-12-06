using System.Runtime.CompilerServices;
record struct Vector3(float x,float y,float z){
    public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
    public static Vector3 operator *(Vector3 a,float k)=>new(a.x*k,a.y*k,a.z*k);
}
record struct Matrix4x4(int Value) {
    public static Matrix4x4 Scale(Vector3 _)=>default;
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(a.Value+b.Value);
    public Vector3 MultiplyPoint3x4(Vector3 p)=>p;
}
class Mesh {}
class Material(string name){public readonly string Name=name;}
class MaterialPropertyBlock {}
[Flags] enum FigureMeshFlags { LightPass=1,Outline=2 }
class Thing {public object DrawColor;}
class Pawn{
    public Tracker equipment=new();public Outfit apparel=new();
    public class Tracker {public Thing Primary=new();}
    public class Outfit {public List<Extra> WornApparel=[];}
    public class Extra {public void DrawWornExtras(){}}
}
static class Time {public static int frameCount=35;}
static class PlaybackMod {public static bool ShowCharacterOutline=true;}
static class FigureWeapons {public static bool Capturing=true;}
static class AssetCompatibility {
    public static void Fault(string topic,string key,Exception e){}
    public static void Note(string topic,string key,object value){}
}

static class Api {
    public const float HeightSquash=1;
    public static int Reports;
    public static void ReportMuzzle(Pawn p,Thing t,Vector3 point,Vector3 end)=>Reports++;
    public static void SubmitFigureMesh(Mesh mesh, Material mat,Matrix4x4 mx, MaterialPropertyBlock props,FigureMeshFlags flags,int slot)=>
        WeaponEquipment59.HostSubmit(mesh,mat,mx,props,flags,slot);
}

static partial class WeaponEquipment59 {
#if SURFACE_WITNESS
    static bool surfaceWitnessReady=true;
#endif
    public enum Delivery { Accept,Drop,SkipOriginal,ForeignNested,Throw }
    public static readonly Dictionary<string,Delivery> Policy=new();
    public static readonly List<string> Seen=[];
    static readonly Material outline=new("outline");
    static readonly ConditionalWeakTable<Pawn,State> states=new();
    static readonly HashSet<Asset> equippedFailures=[];
    record struct Cap(long Number,Pawn Pawn,EquipmentSubmissionReceipt Receipt);
    static Cap equipped;
    sealed class LoadedPart(string id){
        public Mesh Mesh=new(); public Material[] Surfaces=[new(id)];
        public bool[] Outline=[true],HiddenAttachedSlots=[false];
    }
    class Asset {
        public Dictionary<string,LoadedPart> Parts=new(){["body"]=new("body"),["sheath"]=new("sheath"),["load"]=new("load")};
        public Data Data=new(); public Sprite Sprite;
        public Dictionary<string,(string Part,Vector3 Point,Vector3 Axis)> Sockets=new(){["tip"]=("body",default,new(0,0,1))};
    }
    class Sprite { public bool Failed; }
    class Data { public string mainPart="body",sheathPart="sheath",defName="fixture"; }
    class PartPose { public bool Visible=true; public Matrix4x4 BodyLocal; public int FrameIndex; }
    class PoseData {
        public bool Held=true;public string CarriedPart="load",MuzzleSocket="tip";
        public Dictionary<string,PartPose> Parts=new(){["body"]=new(),["sheath"]=new(),["load"]=new()};
    }
    class State {
        public Thing Item;public Matrix4x4 Body; public int TakeoverFrame,DrawFrame=-1,PartDraws,SurfaceDraws,NativeSuppressions;
        public Asset Asset=new();public PoseData Pose=new();public MaterialPropertyBlock Block=new(),Ink=new();
    }
    static Mesh FrameMesh(LoadedPart p,int frame)=>p.Mesh;
    static bool DrawSprite(State s,Matrix4x4 m)=>throw new NotSupportedException();
    static void ConfigurePartDrawing(object colour,MaterialPropertyBlock props,MaterialPropertyBlock ink){}
    static void UpdateLoadedProjectile(Pawn pawn,State s){}
#if SURFACE_PLACEMENT
    readonly record struct EquipmentPlacement(Matrix4x4 Body){
        public EquipmentPlacement Physical()=>this;
        public Matrix4x4 Root(State s,string part)=>Body;
    }
    static EquipmentPlacement PlacementFor(Pawn pawn,State s)=>new(s.Body);
    static void DrawCombatEffects(Pawn pawn,State s,EquipmentPlacement placement){}
#else
    static void DrawCombatEffects(Pawn pawn,State s,Matrix4x4 trueBody){}
#endif
    static bool GroundPartReady(LoadedPart part)=>true;
    static bool VisualScope(Pawn p)=>true;
    static bool InScope(Pawn p)=>true;
    static bool ReloadCurrent(Pawn p,State s)=>true;
    static bool OwnsCarried(State s,Pawn pawn)=>s.Pose.CarriedPart!=null;
    static State EquippedState(Pawn pawn)=>states.GetOrCreateValue(pawn);
#if SURFACE_PRESENTATION
    // The separate event suite drives published effects. This host counts only scene submissions.
    sealed class PresentedEquipment { public bool Held,HasMuzzle; public string Muzzle; }
    static PresentedEquipment BeginPresentation(Pawn pawn,State s)=>new(){Held=s.Pose.Held};
    static void RecordPresentedPart(PresentedEquipment shown,string id,Matrix4x4 drawing,Matrix4x4 physical){}
    static void FinishPresentation(Pawn pawn,PresentedEquipment shown,bool main){}
    static void DrawCombatEffects(Pawn p,State state,EquipmentPlacement placed,PresentedEquipment shown){}
#endif
    public static void HostSubmit(Mesh mesh,Material mat,Matrix4x4 mx,MaterialPropertyBlock props,FigureMeshFlags flags,int slot){
        void Scene(bool run){
            if(run)Seen.Add(mat.Name);
#if SURFACE_WITNESS
            RecordSceneSurface(mesh,mat,run);
#else
            NoteSurfaceSubmission();
#endif
        }
#if SURFACE_WITNESS
        EnterSurface(mesh,mat,flags,slot,out var state);
#endif
        try{
            switch(Policy.GetValueOrDefault(mat.Name)){
                case Delivery.Drop:return;
                case Delivery.SkipOriginal:Scene(false);return;
                case Delivery.ForeignNested:
                    HostSubmit(new Mesh(),new("neighbour"),mx,props,FigureMeshFlags.LightPass,slot);
                    return;
                case Delivery.Throw:throw new InvalidOperationException("injected scene fault");
                default:Scene(true);return;
            }
        }finally{
#if SURFACE_WITNESS
#if SURFACE_RELEASE_ONCE
            LeaveSurface(ref state);
#else
            LeaveSurface(state);
#endif
#endif
        }
    }
    static Pawn pawn;
    public static void Begin(){
        Policy.Clear();Seen.Clear();Api.Reports=0;pawn=new();
        var s=states.GetOrCreateValue(pawn);s.Item=pawn.equipment.Primary;s.TakeoverFrame=Time.frameCount;
        equipped=new(equipped.Number+1,pawn,default);
#if FIGURE_RECEIPT || FIGURE_OWNER
        figurePass=default;
#endif
    }
    public static void TwoSurfaces(bool hideSecond=false){
        var p=states.GetOrCreateValue(pawn).Asset.Parts["body"];
        p.Surfaces=[new("first"),new("second")];p.HiddenAttachedSlots=[false,hideSecond];p.Outline=[true,true];
    }
    public static void Hide(string part)=>states.GetOrCreateValue(pawn).Pose.Parts[part].Visible=false;
    public static bool Main()=>EquippedAim(pawn.equipment.Primary);
    public static bool Sheath()=>EquippedSheath(pawn,pawn.equipment.Primary);
    public static bool Legacy(){bool result=true;return NativePrefix(pawn,ref result);}
    public static bool Carried()=>CarriedPrefix(pawn,default,0);
#if FIGURE_OWNER
    static State FigureOwner(Pawn p)=>states.GetOrCreateValue(p); // prior body/provider acceptance is fixed in this suite
#endif
#if FIGURE_OWNER || FIGURE_RECEIPT
    struct Pass { public bool Drawn;public EquipmentVisualPart Parts; }
    static Pass figurePass;
#endif
}
