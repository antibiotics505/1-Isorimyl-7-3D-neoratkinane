using System.Reflection;

namespace HarmonyLib {
    static class AccessTools {
        public static MethodInfo Method(Type type,string name)=>type.GetMethod(name);
        public static FieldInfo Field(Type type,string name)=>type.GetField(name);
        public static Type Inner(Type type,string name)=>type.GetNestedType(name);
    }
}
namespace Verse.AI {}
namespace Verse {}
namespace RimWorld {}
namespace IsoRim {}
namespace UnityEngine {}

namespace Fixture {
    class Thing {
        public Graphic Graphic; public bool Spawned; public IntVec3 Position; public Vector3 DrawPos;
        public object def=new();
        public T TryGetComp<T>() where T:class=>null;
    }
    class Corpse:Thing {} class Apparel:Thing {} class CompPushable {}
    class Graphic {
        public Vector3 drawSize=new(1,1,0);
        public object Material;
        public object MatSingleFor(Thing item)=>Material;
    }
    class Mesh(int index=0) { public int Index=index; public (Vector3 size,Vector3 center) bounds=(new(2,1,0),default); }
    static class SpriteSolids {
        public class Solid { public Mesh sides=new(); }
        internal static int Reads;
        public class Deferred { public Solid Surface; }
        public static Solid For(object material){
            Reads++;
            return material is Deferred pending?pending.Surface:material as Solid;
        }
    }
    class Carry { public Thing CarriedThing; }
    class Jobs { public JobDriver curDriver; }
    class Target { public Thing Thing; public IntVec3 Cell; }
    class Job { public Target targetA=new(),targetB=new(); }
    class Path { public bool Moving; }
    class Map {static int next; public readonly int uniqueID=++next;}
    class Pawn:Thing {
        public Map MapHeld=new();
        public int thingIDNumber=3;
        public Carry carryTracker=new(); public Jobs jobs=new(); public Path pather=new();
        public object CurJobDef; public Job CurJob;
    }
    class JobDriver {
        public Pawn pawn; public bool asleep; public int ticksLeftThisToil,CurToilIndex;
        public bool ModifyCarriedThingDrawPos(ref Vector3 pos,ref bool flip)=>false;
    }
    class JobDriver_RemoveApparel:JobDriver {}
    static class JobDefOf { public static readonly object HaulToCell=new(); }
    class FigureFrame { public Pawn Pawn=new(); public bool Dead,Lying,Carried,Seated,Crawling; public bool BodyShown=true; public float Yaw; }
    static class Time { public static int frameCount=1; public static double realtimeSinceStartupAsDouble; }
    static class Find { public static TickManager TickManager=new(); }
    class TickManager { public bool Paused=true; public int TicksGame=300; }
    #if !CARGO_DRAW
    static class BodyPartMotion {
        public static float Clock=>Find.TickManager.TicksGame;
        public static double PreciseClock=>Find.TickManager.TicksGame;
        public static int ClockDomain=>0;
    }
    #endif
    static class Api { public const float HeightSquash=1; }
    static partial class PlaybackMod { public static bool ShowHands=>true; public static bool GripActive=>true; }
    static partial class Clothing59 { public static bool Scoped(Pawn pawn)=>throw new NotSupportedException(); }
    static class BabyBody58 { public static bool IsBaby(Pawn p)=>false; }
    static partial class WeaponEquipment59 {
        public static bool OwnsCarried(FigureFrame figure,Matrix4x4 body)=>false;
        public static (float Left,float Right) GripWeights(Pawn p)=>(1,1);
        public static void CombatFreeHands(FigureFrame f,Vector3 l,Vector3 r,ref Vector3 left,ref Vector3 right,bool lh,bool rh){}
        public static bool SpriteCarryGeometry(Pawn p,Thing t,out Vector3 s,out Vector3 o){s=o=default;return false;}
        public static bool LooseAmmoGeometry(Thing t,out Vector3 size){size=default;return false;}
    }
    static class LooseApparel59 {
        public record struct PickupContact(Vector3 Point,Vector3 Normal);
        public static bool CarryGeometry(Apparel a,out Vector3 d,out Vector3 l,out Vector3 r)=>throw new NotSupportedException();
        public static PickupContact UnderContact(Apparel a,float x,float z)=>throw new NotSupportedException();
    }
    enum Form3D { Sprite,Model }
    class Model { public float minX,maxX,minZ,maxZ,maxY; }
    class Models {
        public bool HasModel; public (float scale,float rotation) def;
        public Model Pick(Thing t)=>throw new NotSupportedException();
    }
    static class Forms {
        public static (Form3D form,Models model) For(object def)=>(Form3D.Sprite,null);
        public static float ItemThickness(object def)=>.1f;
    }
    static partial class HandPoses { public static int LastPose; }
    #if !CARGO_DRAW
    static class HandMotion {
        public static Vector3 TransitionFromSide(Vector3 a,Vector3 b,float t,float front,float x)=>Vector3.Lerp(a,b,t);
        public static Vector3 Transition(Vector3 a,Vector3 b,float t,float front)=>Vector3.Lerp(a,b,t);
    }
    #endif
}
