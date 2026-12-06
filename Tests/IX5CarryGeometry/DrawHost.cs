namespace Fixture {
    static partial class Clothing59 {
        public static HandPlacement.Result Fit=new(){TransitLeftX=-.7f,TransitRightX=.7f};
        public static HandPlacement.Result HandPlacementFor(Pawn pawn)=>Fit;
    }
    static partial class PlaybackMod {
        public const bool DailyActive=false,ShowCharacterOutline=false;
        public const float SkinMode=0,SkinLightMode=0;
        public static MaterialPropertyBlock SkinOutlineProperties=new();
    }
    static partial class WeaponEquipment59 {
        public static void ObserveDrawnRightHand(Pawn pawn,Vector3 point){}
    }
    static class BedRest {
        public static bool InBed(Pawn p)=>false;
        public static float AngleFor(Pawn p)=>0;
    }
    static class DailyHands {
        internal enum Act {None}
        internal static Act Select(Pawn pawn,object toil)=>throw new NotSupportedException();
        internal static bool OwnsItem(Act a)=>false;
        internal static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,Act a,bool busy,ref Vector3 l,ref Vector3 r)=>throw new NotSupportedException();
        internal static void ConfirmHold(Pawn pawn,int submitted)=>throw new NotSupportedException();
    }
    static class WorkToolHands {
        internal static object currentToil(JobDriver d)=>throw new NotSupportedException();
        internal static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,bool busy,ref Vector3 l,ref Vector3 r)=>throw new NotSupportedException();
    }
}
namespace SharedFigureRuntime.Contracts {
    static class HandVisibilityV1 {public static bool ShouldSubmit(bool hidden,bool active)=>!hidden||active;}
}
