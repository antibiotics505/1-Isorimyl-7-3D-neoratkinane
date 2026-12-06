namespace Fixture;

class Game {}
static class Current {public static Game Game=new();}
record struct Rot4(int AsInt){public IntVec3 FacingCell=>default;}
class Building_Bed:Building {
    public int SleepingSlotsCount=2;
    public IntVec3 Position;
    public Rot4 Rotation;
    public IntVec3 GetSleepingSlotPos(int slot)=>new(Position.x+slot,Position.z);
}
partial class Pawn {
    public Building_Bed Bed;
    public int? Slot;
    public bool DrawEligible=true,Dead;
    public PawnPosture GetPosture()=>Bed==null?PawnPosture.Standing:PawnPosture.Lying;
    public Building_Bed CurrentBed()=>Bed;
}
static class RestUtility {
    public static Building_Bed CurrentBed(Pawn p,out int? slot){slot=p.Slot;return p.Bed;}
}
static partial class Api { public static class Dev {public static bool View3DActive=true;} }
static partial class Clothing59 {
    public static bool Scoped(Pawn p)=>true;
    public static bool CanDraw(Pawn p)=>p.DrawEligible;
}
static class Poses {
    public static float FlatLyingHeight(Building_Bed bed,Pawn p)=>.35f;
    public static float SleeperHeight(Pawn p,Building_Bed bed)=>.35f;
}
static partial class BedRest {
    static Matrix4x4 BedRotation(Quaternion q,Pawn p)=>Matrix4x4.identity;
    static void MeasureHead(Pawn pawn,Vector3 at,Matrix4x4 basis,Matrix4x4 head){}
}
static partial class BodyProfile53 {
    public static Matrix4x4 UnposedRoot(FigureFrame f)=>Matrix4x4.Translate(f.Pawn.DrawPos);
    public static Matrix4x4 Root(FigureFrame f)=>BedRest.FigureRoot(f,UnposedRoot(f));
}
static partial class DailyHands {
    // Patient is lying directly on the bed with no carrier.
    internal static Matrix4x4 PassengerBody(FigureFrame f,Matrix4x4 body)=>body;
    internal static (Vector3[] Shoulder,int dummy) BackOf(HandPlacement.Result fit)=>(new Vector3[5],0);
}
static partial class PlaybackMod {internal static Matrix4x4 HeadPose(FigureFrame f)=>Matrix4x4.identity;}

class FixtureDrawError:Exception {}
[Flags] enum FigureParts { Head=1,Face=2,Hair=4,Beard=8,Headgear=16,EyeWear=32,MouthWear=64,
    Body=128,Clothes=256,Gear=512,Legs=1024,Shield=2048,Addons=4096 }
partial class FigureFrame {
    internal Action BeforeRemember;
    internal bool BodyHidden;
    internal void Hide(FigureParts parts){
        BodyHidden=(parts&FigureParts.Body)!=0;
    }
}
static partial class Clothing59 {
    internal static void PrepareCartonMotion(FigureFrame f,Matrix4x4 body)=>f.BeforeRemember?.Invoke();
}
static partial class BedRest {
    internal static void NativeDraw(Pawn p,Action provider){
#if NATIVE_BED_SCOPE
        BeginNativeDraw(p,out var state);
        try{provider?.Invoke();}finally{EndNativeDraw(p,state);}
#else
        provider?.Invoke();
#endif
    }
}
// Story hair color is read after remembering the body and before hiding it.
class Story {
    internal Action BeforeColor;
    internal Color HairColor { get {BeforeColor?.Invoke();return default;} }
}
partial class Pawn {internal Story story=new();}
class GameComponent { public virtual void LoadedGame(){} }
static partial class BodyProfile53 {
    internal static bool Requested=>false;
    internal static void ResetCache(){}
}
