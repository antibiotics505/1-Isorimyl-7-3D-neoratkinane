namespace Fixture {
    class Mesh(int index) { public int Index=index; public Bounds bounds; }
    struct Bounds { public Vector3 size; }
    class Part(int index) { public Mesh mesh=new(index); }
    class Material { public void SetFloat(string property,float value){} }
    class MaterialPropertyBlock { public void SetVector(string property,Vector4 value){} }
    struct Vector4 { public static Vector4 zero=>default; }
    static class FaceSelfShadowOwners { public static Vector4 Pack(Vector4 v)=>v; }
    static class Graphics {
        public static int SkinMask, ThrowOnMesh=-1;
        public static Action WhileDrawing;
        public static Action<int,Vector3> OnSubmit;
        public static void DrawMesh(Mesh mesh,Matrix4x4 matrix,Material material,int layer,object camera,int index,MaterialPropertyBlock properties) {
            WhileDrawing?.Invoke();
            if(mesh.Index==ThrowOnMesh)throw new DrawFailure();
            OnSubmit?.Invoke(mesh.Index,matrix.MultiplyPoint3x4(default));
            if((mesh.Index&1)==0)SkinMask|=mesh.Index==0?1:2;
        }
    }
    class DrawFailure : Exception {}
    static class ElasticMotion52 {
        public static void Draw(Mesh mesh,Matrix4x4 matrix,Material material,int layer,object camera,int index,MaterialPropertyBlock properties) =>
            Graphics.DrawMesh(mesh,matrix,material,layer,camera,index,properties);
    }
    static partial class HandPoses {
        public static int OverridePose=0;
        public static Vector3 LastLeft,LastRight;
        public static int Draws;
        static readonly Vector3[] centres=new Vector3[4];
        static readonly Part[] hands=[new(0),new(1),new(2),new(3)];
        static readonly Part BaseBody=hands[0];
        static readonly Material skin=new(),outline=new();
        static readonly Dictionary<Part,HandPlacement.Result> barePoses=new();
        static float shellScale=1;
        static float RadiusFor(Part source)=>throw new NotSupportedException();
    }
    partial class HandPlacement {
        public static Result Build(Part source,Part[] clothes,bool folded,float radius,Vector3 size)=>throw new NotSupportedException();
    }
    static partial class Clothing59 {
        public static HandPlacement.Result Fit=new();
        public static HandPlacement.Result HandPlacementFor(Pawn p)=>Fit;
    }
    static class BodyVariants53 { public static Part ForPawn(Pawn p)=>throw new NotSupportedException(); }
    static class BabyBody58 { public static Vector3 Neck=>ChildBody57.Neck; public const float HeadScale=1; public static bool IsBaby(Pawn p)=>false; }
    static partial class HandMotion {
        public const int HiddenHandsPose=5;
        public static int AutomaticPose(Pawn p,bool folded)=>0;
        public static int VisiblePose(Pawn p,bool folded)=>0;
        public static void Sample(FigureFrame f,HandPlacement.Result fit,int pose,out Vector3 l,out Vector3 r) {
            l=new(-.4f,.2f,0);r=new(.4f,.2f,0);
        }
    }
    static class UnsupportedParts { public static int Missing; public static int For(Pawn pawn)=>Missing; }
    #if !NESTED_HANDS
    static class CarryWearHands {
        public static float LastWeight=>0;
        public static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,ref Vector3 l,ref Vector3 r,bool owns)=>false;
    }
    #endif
    #if !RELOAD_HANDOFF
    static class WorkToolHands {
        internal static ModelHandle DailyToolFor(Pawn p)=>null;
        internal static void SubmittedDailyTool(Pawn p,ModelHandle tool){}
        #if STATION_STOOL
        public static Toil currentToil(JobDriver driver)=>driver.Current;
        #else
        public static object currentToil(JobDriver driver)=>null;
        #endif
        public static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,bool busy,ref Vector3 l,ref Vector3 r)=>false;
    }
    #if !STATION_STOOL
    static partial class DailyHands {
        public static Act Selected;
        internal static Act Select(Pawn p,object toil)=>Selected;
    }
    #endif
    #if !NESTED_HANDS
    static class EquipmentHands {
        public static void Apply(FigureFrame f, Matrix4x4 body,ref Vector3 l,ref Vector3 r,out bool leftHeld,out bool rightHeld) {
            leftHeld=rightHeld=false;
        }
    }
    #endif
    static partial class WeaponEquipment59 {
        public static bool OwnsCarried(FigureFrame f,Matrix4x4 body)=>false;
        public static void ObserveDrawnRightHand(Pawn p,Vector3 point){}
    }
    #endif
    static partial class PlaybackMod {
        public static bool Ready=true,ReviewSession=false,ShowCharacterOutline;
        internal static bool InScope(Pawn p)=>true;
        public static float SkinMode=>0; public static float SkinLightMode=>0;
        public static MaterialPropertyBlock SkinOutlineProperties=new();
    }
}
namespace SharedFigureRuntime.Contracts {
    static class HandVisibilityV1 { public static bool ShouldSubmit(bool hidden,bool active)=>!hidden||active; }
}
