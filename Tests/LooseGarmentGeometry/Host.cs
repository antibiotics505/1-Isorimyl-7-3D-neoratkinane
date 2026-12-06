using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;
using Numerics = System.Numerics;

namespace UnityEngine {
    public record struct Vector2(float x, float y);
    public record struct Vector4(float x, float y, float z, float w);
    public record struct Color(float r,float g,float b);
    public record struct Vector3(float x,float y,float z) {
        public static Vector3 zero => default;
        public static Vector3 one => new(1,1,1);
        public static Vector3 right => new(1,0,0);
        public static Vector3 up => new(0,1,0);
        public static Vector3 Scale(Vector3 a,Vector3 b) => new(a.x*b.x,a.y*b.y,a.z*b.z);
        public static Vector3 Max(Vector3 a,Vector3 b) => new(Math.Max(a.x,b.x),Math.Max(a.y,b.y),Math.Max(a.z,b.z));
        public static Vector3 operator *(Vector3 v,float scale) => new(v.x*scale,v.y*scale,v.z*scale);
        public static Vector3 operator -(Vector3 v) => v*-1;
        public static Vector3 operator +(Vector3 a,Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
        internal Numerics.Vector3 N => new(x,y,z);
        internal static Vector3 From(Numerics.Vector3 v) => new(v.X,v.Y,v.Z);
    }
    public record struct Quaternion(Numerics.Quaternion N) {
        public static Quaternion AngleAxis(float angle,Vector3 axis) =>
            new(Numerics.Quaternion.CreateFromAxisAngle(axis.N,angle*MathF.PI/180));
    }
    public record struct Matrix4x4(Numerics.Matrix4x4 N) {
        public static Matrix4x4 Translate(Vector3 v) => new(Numerics.Matrix4x4.CreateTranslation(v.N));
        public static Matrix4x4 Scale(Vector3 s) => new(Numerics.Matrix4x4.CreateScale(s.N));
        public static Matrix4x4 Rotate(Quaternion q) => new(Numerics.Matrix4x4.CreateFromQuaternion(q.N));
        // Numerics transforms row vectors. Reverse the multiplication to expose the host's column-vector API.
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b) => new(b.N*a.N);
        public Vector3 MultiplyPoint3x4(Vector3 v) => Vector3.From(Numerics.Vector3.Transform(v.N,N));
        public Vector3 MultiplyVector(Vector3 v) => Vector3.From(Numerics.Vector3.TransformNormal(v.N,N));
    }
    public record struct Bounds(Vector3 center,Vector3 size) { public Vector3 extents => size*.5f; }
    public class Mesh { public Bounds bounds; }
    public class Material {}
    public class MaterialPropertyBlock {
        public void SetColor(string id,Color colour) {}
        public void SetVector(string id,Vector4 value) {}
        public void SetFloat(string id,float value) {}
    }
    public static class Graphics {
        public static readonly List<Matrix4x4> Submissions=new();
        public static void DrawMesh(Mesh m,Matrix4x4 x,Material a,int layer,object camera,int sub,MaterialPropertyBlock b) => Submissions.Add(x);
    }
    static class Mathf { public static float Clamp(float x,float lo,float hi)=>Math.Clamp(x,lo,hi); public static float Lerp(float a,float b,float t)=>a+(b-a)*t; }
    static class Screen { public const int height=1000; }
}
namespace Verse {
    public class Thing { public ThingDef def; }
    public class Pawn {}
    public class ThingComp { public virtual void PostExposeData(){} }
    public class CompProperties { public Type compClass; }
    public enum DrawerType { RealtimeOnly }
    public enum DevelopmentalStage { Child }
    public class Stage { public float bodySizeFactor; public DevelopmentalStage developmentalStage; }
    public class Age { public Stage def; }
    public class Race { public List<Age> lifeStageAges; }
    public class ThingDef { public Race race; public List<CompProperties> comps; public DrawerType drawerType; }
    public static class DefDatabase<T> {
        public static Dictionary<string,T> Defs=new();
        public static T GetNamed(string key)=>Defs[key]; public static T GetNamedSilentFail(string key)=>Defs.GetValueOrDefault(key);
    }
    public static class Scribe_Values {
        public static bool Loading;
        public static readonly Dictionary<string,object> Values=new();
        public static void Look<T>(ref T value,string key,T fallback=default){
            if(Loading)value=Values.TryGetValue(key,out var saved)?(T)saved:fallback;
            else Values[key]=value;
        }
    }
    static class Find { public static (float RootSize,bool ok) CameraDriver= (10,true); }
}
namespace RimWorld {
    public class Apparel : Thing {
        public CompLooseApparel59 Saved=new(); public Color DrawColor;
        public T GetComp<T>() where T:ThingComp => Saved as T;
    }
}
namespace IsoRim {
    public class FigureFrame { public Pawn Pawn=new(); public float Size; }
    static class Api { public static class Dev { public static bool View3DActive=>true; } public static bool FloorShown(Vector3 v)=>true; public static Matrix4x4 DrawnMatrix(Matrix4x4 m)=>m; public static float HeightSquash=>1; }
}
namespace RatkinFacePlaybackTest {
    public class Part { public Mesh mesh; public Vector3[] basis; }
    public class GarmentSurface59 { public class Definition { public bool outline; } }
    public class PickupContact {}
    static class Clothing59 { public static Color OutlineColour(Color c)=>c; }
    static class Appearance54 { public const float DisplayScale=.6f; }
    static class BodyProfile53 { public static float Relative(Pawn p)=>1; }
    static class ChildBody57 { public static bool IsChild(Pawn p)=>false; public const float HeadScale=1; }
    static class PlaybackMod { public const bool Ready=true,Enabled=true,ShowCharacterOutline=false; public const float HairOutlinePixels=2,HairOutlineMaxWidth=.01f,OutlineScale=1; }
    static class WeaponEquipment59 {
        public static bool DrawGroundWeapon(Thing thing,Vector3 pos,float yaw,float scale)=>false;
        public static bool DrawLooseAmmo(Thing thing,Vector3 pos,float yaw,float scale)=>false;
    }
}
namespace HarmonyLib { }
