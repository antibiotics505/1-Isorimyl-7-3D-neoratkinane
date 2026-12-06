using static Fixture.ReloadTypes;
namespace Fixture;

partial class Thing {
    internal CompEquippableAbilityReloadable Reloadable;
    public T TryGetComp<T>() where T : class => Reloadable as T;
}
partial class Def { public bool neverShowWeapon; public PlantProperties plant; }
class PlantProperties { public bool IsTree; }
partial class Pawn {
    public Equipment equipment = new();
    public Def CurJobDef => CurJob?.def;
    public IntVec3 InteractionCell;
}
class Equipment { public Thing Primary; }
partial class Path { public Target Destination = new(); }
partial class Job { public Bill_Medical bill; public Recipe RecipeDef; }
partial class JobDriver { public bool ended; public Toil toil; }
class JobDriver_Reload : JobDriver {}
class JobDriver_TakeToBed : JobDriver {}
class Blueprint_Install : Building {}
class Recipe { public int workAmount; public object workSkill; }
class Bill_Medical { public Recipe recipe = new(); public Pawn GiverPawn; }
class CompEquippableAbilityReloadable { public Def AmmoDef; public int BaseReloadTicks; }
class Toil {
    public ToilCompleteMode defaultCompleteMode;
    public string debugName;
    public int defaultDuration;
    public bool handlingFacing;
    public object tickIntervalAction;
}
enum ToilCompleteMode { Delay, Never, FinishedBusy }
enum JobCondition { Succeeded }
static class SkillDefOf { public static object Cooking = new(); }
static class Log { public static void Message(string value) {} }
static class ProductionOnly { public static bool Inactive => false; }
static class AssetCompatibility {
    public static void Note(string category,string name,string value) => throw new InvalidOperationException(name);
    public static void Fault(string category,string name,Exception error) => throw error;
}
static class WorkToolHands {
    internal static ModelHandle DailyToolFor(Pawn p)=>null;
    internal static void SubmittedDailyTool(Pawn p,ModelHandle tool){}
    public static Toil currentToil(JobDriver driver) => driver.toil;
    public static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,bool busy,ref Vector3 left,ref Vector3 right) => false;
}
static class EquipmentHands {
    public static bool Visited;
    public static void Apply(FigureFrame f,Matrix4x4 body,ref Vector3 left,ref Vector3 right,out bool leftHeld,out bool rightHeld) {
        Visited = true;
        leftHeld = rightHeld = false;
    }
}
static partial class DailyHands {
    public static void ObserveMedicalEvent(Pawn pawn) => Dosed(new Bill_Medical(),pawn);
}

// Transform values are opaque because this suite observes ownership and dispatch.
// The authored binding's real visibility and grip assignments execute as shipped.
static partial class ReloadAttachment {
    internal readonly record struct Vector3(float x,float y,float z) { public static Vector3 right => new(1,0,0); }
    internal struct Quaternion { public static Quaternion AngleAxis(float angle,Vector3 axis) => default; }
    internal struct Matrix4x4 {
        public static Matrix4x4 Translate(Vector3 shift) => default;
        public static Matrix4x4 Rotate(Quaternion rotation) => default;
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b) => default;
    }
}
static partial class WeaponEquipment59 {
    internal partial class Asset { public AuthoredMotion Motion = new(); }
    internal class AuthoredMotion { public MotionData Data = new(); }
    internal class MotionData { public string reloadPart = "fixture"; }
    internal class WeaponPart { public bool Visible; public ReloadAttachment.Matrix4x4 BodyLocal; }
    internal class WeaponPose {
        public bool Aiming;
        public WeaponReloadFrame59 Reload; public bool Held;
        public float ReloadProgress,LeftGripBlend,LeftGripWeight,RightGripWeight;
        public Thing CarriedItem;
        public string CarriedPart,LeftGrip,RightGrip,LeftGripBlendTarget;
        public ReloadAttachment.Matrix4x4 RootBodyLocal;
        public Dictionary<string,WeaponPart> Parts = new() { ["round"]=new(), ["carrier"]=new(), ["body"]=new() };
    }
    internal partial class State { public int Frame=-1; public Thing Item; public Asset Asset; public WeaponPose Pose = new(); }
    public static bool ShowPart = true;
    public static void ObserveDrawnRightHand(Pawn pawn,Vector3 position) {}
    static WeaponReloadFrame59 SpriteReload(FigureFrame f,Thing item,Asset asset,WeaponReloadFrame59 native) => native;
#if !RELOAD_CANCELLATION
    static State Pose(FigureFrame f,Matrix4x4 body) {
        var weapon = f.Pawn.equipment.Primary;
        var state = new State { Frame=Time.frameCount, Item=weapon };
        ReloadPhase(f,weapon,new Asset(),out _,out float progress,out var ammo);
        state.Pose.ReloadProgress=progress;
        state.Pose.CarriedItem=ammo;
        state.Pose.Parts["body"].Visible=ShowPart;
        ReloadAttachment.Bind(state.Pose);
        return state;
    }
#endif
}
