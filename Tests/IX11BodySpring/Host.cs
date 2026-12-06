using N = System.Numerics;

namespace IsoRim {}
namespace RimWorld {}
namespace Verse {
    class Map { public int uniqueID; }
    class Age { public int AgeBiologicalYears=25; }
    class Pawn { public Map MapHeld=new(); public Age ageTracker=new(); }
    class TickManager { public int TicksGame; public bool Paused; }
    static class Find { public static TickManager TickManager; public static CameraDriver CameraDriver=new(); }
    class CameraDriver { public float RootSize=2; }
    static class GenCommandLine { public static bool CommandLineArgPassed(string arg)=>false; }
}
namespace UnityEngine {
    public struct Vector3(float x,float y,float z) {
        public float x=x,y=y,z=z;
        N.Vector3 Value=>new(x,y,z);
        internal static Vector3 From(N.Vector3 v)=>new(v.X,v.Y,v.Z);
        public static Vector3 zero=>default;
        public static Vector3 down=>new(0,-1,0);
        public float sqrMagnitude=>Value.LengthSquared();
        public float magnitude=>Value.Length();
        public Vector3 normalized=>From(N.Vector3.Normalize(Value));
        public static Vector3 operator +(Vector3 a,Vector3 b)=>From(a.Value+b.Value);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>From(a.Value-b.Value);
        public static Vector3 operator -(Vector3 a)=>From(-a.Value);
        public static Vector3 operator *(Vector3 a,float k)=>From(a.Value*k);
        public static Vector3 operator /(Vector3 a,float k)=>From(a.Value/k);
        public static bool operator ==(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<1e-10f;
        public static bool operator !=(Vector3 a,Vector3 b)=>!(a==b);
        public override bool Equals(object obj)=>obj is Vector3 v&&Value.Equals(v.Value);
        public override int GetHashCode()=>Value.GetHashCode();
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>From(N.Vector3.Lerp(a.Value,b.Value,Math.Clamp(t,0,1)));
    }
    readonly record struct Matrix4x4(N.Matrix4x4 M) {
        public static Matrix4x4 Translate(float x)=>new(N.Matrix4x4.CreateTranslation(x,0,0));
        public static Matrix4x4 Scale(Vector3 v)=>new(N.Matrix4x4.CreateScale(v.x,v.y,v.z));
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(b.M*a.M);
        public Vector3 MultiplyPoint3x4(Vector3 v)=>Vector3.From(N.Vector3.Transform(new(v.x,v.y,v.z),M));
        public Vector3 MultiplyVector(Vector3 v)=>Vector3.From(N.Vector3.TransformNormal(new(v.x,v.y,v.z),M));
        public Matrix4x4 inverse=>N.Matrix4x4.Invert(M,out var m)?new(m):throw new InvalidOperationException();
    }
    record struct Vector4(float x,float y,float z,float w);
    class Material {}
    class MaterialPropertyBlock {}
    static class Time {
        public static int frameCount;
        public static double realtimeSinceStartupAsDouble;
        public static float realtimeSinceStartup=>(float)realtimeSinceStartupAsDouble;
    }
}
namespace RatkinFacePlaybackTest {
    using UnityEngine;
    using Verse;
    static class PlaybackMod { public static bool ReviewSession=>false; }
    static class Api { public const float HeightSquash=.85f; }
    class FigureFrame { public Pawn Pawn=new(); public bool BodyShown=true,Dead=false; public Matrix4x4 Body; }
    static class BodyProfile53 {
        public static (bool Ready,string Shape) Read(Pawn pawn)=>(true,"Thin");
        public static Matrix4x4 Root(FigureFrame frame)=>frame.Body;
    }
    static class ElasticMotion52 { public static Vector3 Current=>default; }
}
