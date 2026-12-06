using System.Runtime.CompilerServices;
using static Fixture.ReloadTypes;
namespace Fixture;

[Flags] enum FigureParts { Body=1 }
static class FigureWeapons { public static bool Capturing=true; }

static partial class WeaponEquipment59 {
    internal partial class State {
        public Matrix4x4 Body;
        public int TakeoverFrame=-1, DrawFrame=-1, NativeSuppressions;
        public int ClaimFrame=-1;public Thing LeftOwner,RightOwner;
    }
    internal partial class Asset {
        public Dictionary<string,object> Parts = new() { ["round"]=new(), ["body"]=new() };
        public Sprite Sprite;
        public Def Data = new();
    }
    internal class Sprite { public bool Failed; }
    static readonly HashSet<Asset> equippedFailures=new();
    static readonly ConditionalWeakTable<Pawn,State> states=new();
    static readonly Asset model=new();
    static bool VisualScope(Pawn p)=>true;
    static bool InScope(Pawn p)=>true;
    static Asset ForWeapon(Pawn p,Thing t)=>model;
    static bool GroundPartReady(object part)=>true;
    record struct Capture(long Number,EquipmentSubmissionReceipt Receipt);
    static Capture equipped=new(1,default);
    public static int Builds,Submits;
    static EquipmentVisualPart Draw(Pawn pawn,State s,bool requireWitness=false){
        Submits++;
#if EQUIPMENT_CARRIED_RECEIPT
        var parts=EquipmentVisualPart.Main;
        if(s.Pose.CarriedPart is {} carried&&s.Pose.Parts[carried].Visible)parts|=EquipmentVisualPart.Carried;
        return parts;
#else
        return EquipmentVisualPart.Main;
#endif
    }
    static Action finishFigure;
    public static bool Resample(FigureFrame f){
#if EQUIPMENT_FIGURE_PASS
        finishFigure?.Invoke();
        BeginEquipmentFigure(f.Pawn,out var current);
        finishFigure=()=>EndEquipmentFigure(current);
#endif
        var s=Pose(f,default);
#if EQUIPMENT_FIGURE_PASS
        figurePass.Owner=s;figurePass.Sample=s;figurePass.Item=s.Item;
#else
        s.TakeoverFrame=Time.frameCount;
#endif
        return s.Pose.Parts["round"].Visible;
    }
    public static void ClaimHands(Pawn p){
        var s=states.GetOrCreateValue(p);s.ClaimFrame=Time.frameCount;s.LeftOwner=s.RightOwner=s.Item;
        s.Pose.LeftGripWeight=.4f;s.Pose.RightGripWeight=.6f;
    }
    public static bool CarrierUsesNative(Pawn pawn)=>CarriedPrefix(pawn,default,0);
    public static bool LegacyUsesNative(Pawn pawn){bool result=true;return NativePrefix(pawn,ref result);}
    public static bool ModernSubmits(Pawn pawn){
        var receipt=EquippedSubmit(pawn,states.GetOrCreateValue(pawn));
        return receipt.Owns(pawn.equipment.Primary,Time.frameCount,equipped.Number,EquipmentVisualPart.Main);
    }
    public static (float Progress,float Blend) Geometry(Pawn pawn){
        var pose=states.GetOrCreateValue(pawn).Pose;
        return (pose.ReloadProgress,pose.LeftGripBlend);
    }
    public static void NextCapture()=>equipped=new(equipped.Number+1,default);
}
partial class FigureFrame { public FigureParts Hidden=FigureParts.Body; }
partial class Def { public string mainPart="body",sheathPart; }
partial class Pawn { public ApparelTracker apparel; }
class ApparelTracker { public List<Wearable> WornApparel=new(); }
class Wearable { public void DrawWornExtras(){} }

// Distinct instance identity remains significant even if a mod type supplies value equality.
class ComparableAmmo : Thing {
    public override bool Equals(object other)=>other is ComparableAmmo ammo&&ReferenceEquals(ammo.def,def);
    public override int GetHashCode()=>def.GetHashCode();
}
