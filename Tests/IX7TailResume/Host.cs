global using RatkinFacePlaybackTest;
using N = System.Numerics;

namespace IsoRim {}
namespace Verse {}
namespace UnityEngine {
    static class Object { public static void Destroy(Mesh mesh) => mesh.Destroyed = true; }
    namespace Rendering { enum IndexFormat { UInt32 } }
}
public partial record struct Vector3 {
    public Vector3 normalized => From(N.Vector3.Normalize(V));
}
partial record struct Quaternion {
    public static Quaternion operator *(Quaternion a, Quaternion b) => new(a.Q * b.Q);
}
partial record struct Matrix4x4 {
    public Matrix4x4 inverse => N.Matrix4x4.Invert(M, out var result) ? new(result) : throw new InvalidOperationException();
}
static partial class Mathf {
    public const float Rad2Deg = 180 / MathF.PI;
    public static float Atan2(float y, float x) => MathF.Atan2(y, x);
    public static float Clamp01(float x)=>Math.Clamp(x,0,1);
    public static float Clamp(float x, float lo, float hi) => Math.Clamp(x, lo, hi);
    public static float DeltaAngle(float a, float b) => (((b-a) % 360 + 540) % 360) - 180;
}
record struct Vector2(float x, float y) {
    public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.x+b.x,a.y+b.y);
    public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.x-b.x,a.y-b.y);
    public static Vector2 operator *(Vector2 v,float t)=>new(v.x*t,v.y*t);
    public static Vector2 one=>new(1,1); public float magnitude => MathF.Sqrt(x*x + y*y); }
record struct Vector4(float x, float y, float z, float w);
class Map { static int nextId; public readonly int uniqueID = ++nextId; }
class Game {}
static class Current { public static Game Game = new(); }
static class Time { public static int frameCount; public static double realtimeSinceStartupAsDouble; }
class TickManager { public int TicksGame; public bool Paused; }
class CameraDriver { public (float min,float max) sizeRange=>(0,20);public CameraDriver config=>this; public float RootSize = 7; }
static class Find { public static TickManager TickManager = new(); public static CameraDriver CameraDriver = new(); }
static class Screen { public static int height = 800; }
enum Rot4 { South,West }
class Pawn { public bool Dead;public Rot4 Rotation;public int GetPosture()=>0;
    public int thingIDNumber; public Vector3 DrawPos; public Map MapHeld = new();
    public Path pather = new(); public object CurrentBed() => null;
}
class Path { public bool Moving; }
class FigureFrame { public Pawn Pawn; public bool Lying, Crawling, BodyShown=true; public float Yaw; public Matrix4x4 Body=Matrix4x4.identity; }
class Mesh {
    public bool Destroyed; public string name; public UnityEngine.Rendering.IndexFormat indexFormat;
    Vector3[] points;
    public Vector3[] vertices { get => points.ToArray(); set => points=value.ToArray(); }
    public Vector3[] normals; public Vector2[] uv;
    public void SetTriangles(int[] indices, int submesh) {} public void RecalculateBounds() {}
}
class Material { public Material(Material source) {} public string name; public void SetFloat(string prop,float value) {} }
class MaterialPropertyBlock { public Vector4 GetVector(string prop) => default; }
static class TailSourceVisibility { public record State(bool Shown); }
static class ProductionOnly { public static bool Inactive => false; }
static class AssetCompatibility {
    public static string Pick(int id, string part, string name, string key, string[] kinds, Func<string,bool> allowed)
        => throw new NotSupportedException();
}
class GarmentEnvelope59 {
    public float InsideRadius(Vector3 point) => throw new NotSupportedException();
    public float Radius(Vector3 point) => throw new NotSupportedException();
}
class TailClearance59 {
    public GarmentEnvelope59 RootCover; public int Contacts, Iterations; public float MaxLengthError;
    public static bool SuppressedForReview => false;
    public void Solve(GarmentEnvelope59[] covers, Matrix4x4[] bones, Vector3 tip, float[] radii, bool preserveLength=false)
        => throw new NotSupportedException();
}
static class Clothing59 { public static GarmentEnvelope59[] TailEnvelopes(Pawn pawn) => Array.Empty<GarmentEnvelope59>(); }
static class BabyBody58 {
    public static bool IsBaby(Pawn p) => false;
    public static Matrix4x4 TailMatrix(FigureFrame f) => throw new NotSupportedException();
}
static class ChildBody57 {
    public static bool IsChild(Pawn p) => false;
    public static Matrix4x4 TailMatrix(FigureFrame f) => Matrix4x4.identity;
}
static class BodyProfile53 { public static Matrix4x4 Root(FigureFrame f) => f.Body; }
static class ElasticMotion52 {
    public static Vector3 Current => default;
    public static Mesh Submitted;
    public static void Draw(Mesh mesh, Matrix4x4 body, Material material, int layer, object camera, int submesh, MaterialPropertyBlock props)
        => Submitted = !mesh.Destroyed ? mesh : throw new Exception("Destroyed mesh submitted");
}
namespace RatkinFacePlaybackTest {
    static partial class BodyPartMotion {
#if !DG_SAMPLE
        public readonly record struct Sample(Vector3 Offset, float Angle, Vector2 Scale);
#endif
        public static bool Allowed = true;
        public static bool TailAllowed(Pawn pawn) => Allowed;
#if !DG_SAMPLE
        public static Sample Read(Pawn pawn, int channel) => new(default, 0, new(1, 1));
#endif
    }
    static partial class TailRuntime {
        public static bool Ready => true;
        public static void LoadTestMesh() {
            basis = [Vector3.zero, Vector3.right, Vector3.forward];
            normals = [Vector3.up, Vector3.up, Vector3.up];
            uv = new Vector2[3];
            triangles = [0, 1, 2];
            meta = new Manifest { rootIndices = [0], tipIndex = 2 };
            pinnedRoot = [true, false, false];
            influence = [new(0, 0, 1, 0), new(1, 0, 1, 0), new(10, 0, 1, 0)];
            inverseRest = lyingLocal = restLocal = Enumerable.Repeat(Matrix4x4.identity, 11).ToArray();
            lyingBasis = basis;
            lyingNormals = normals;
        }
    }
}
