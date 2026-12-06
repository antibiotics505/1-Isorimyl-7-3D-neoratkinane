global using RatkinFacePlaybackTest;
using N = System.Numerics;
namespace Verse {}
namespace UnityEngine {}
public partial record struct Vector3 { public Vector3 normalized => From(N.Vector3.Normalize(V)); }
partial record struct Quaternion { public static Quaternion Inverse(Quaternion q)=>new(N.Quaternion.Inverse(q.Q)); }
partial record struct Matrix4x4 {
    public Matrix4x4 inverse=>N.Matrix4x4.Invert(M,out var inverted)?new(inverted):throw new InvalidOperationException();
    public float m13=>M.M42;
}
record struct Vector4(float x,float y,float z,float w) { public static Vector4 zero=>default; }
class TickManager { public int TicksGame; public bool Paused; public float TickRateMultiplier=>1; }
static class Find { public static TickManager TickManager=new(); }
static class Time {
    public static int frameCount;
    public static double realtimeSinceStartupAsDouble;
    public static float unscaledDeltaTime=>1f/60;
}
class Map {static int next;public readonly int uniqueID=++next;}
public class Pawn {
    public int thingIDNumber=17;internal Map MapHeld=new();public Vector3 DrawPos;
    internal Path pather=new(); internal Story story=new();
}
class Story {public HairDef hairDef=new();}
class HairDef {public string defName="test style";}
static class AssetCompatibility {public static int Session=>1;}
class Path {public bool Moving;}
class FigureFrame {public Pawn Pawn=new();public Matrix4x4 Body;public float Yaw,Size=1;public bool Lying,Seated,Carried,Dead,BodyShown=true;}
static class ChildBody57 {public static bool IsChild(Pawn p)=>false;public static Matrix4x4 ElasticSpace=>Matrix4x4.identity;}
static class BabyBody58 {public static bool IsBaby(Pawn p)=>false;}
static class BodyProfile53 {public static Matrix4x4 Root(FigureFrame f)=>f.Body;public static float Relative(Pawn p)=>1;}
static class Api {public const float HeightSquash=1;}
static class PlaybackMod {public static bool ReviewSession=>false;}
static class GenCommandLine {public static bool CommandLineArgPassed(string arg)=>false;}
