using UnityEngine;
using Verse;
using RimWorld;
namespace UnityEngine {
    public record struct Vector2(float x,float y) {
        public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.x-b.x,a.y-b.y);
        public float sqrMagnitude=>x*x+y*y;
    }
    public record struct Vector3(float x,float y,float z) {
        public static Vector3 right=>new(1,0,0);
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
    }
    public record struct Vector4(float x,float y,float z,float w);
    public record struct Rect(float x,float y,float width,float height) {
        public Vector2 center=>new(x+width/2,y+height/2);
        public bool Contains(Vector2 p)=>p.x>=x&&p.x<=x+width&&p.y>=y&&p.y<=y+height;
        public bool Overlaps(Rect r)=>x<r.x+r.width&&r.x<x+width&&y<r.y+r.height&&r.y<y+height;
    }
    public class Camera {
        public Matrix4x4 worldToCameraMatrix=new();
        public Vector3 WorldToScreenPoint(Vector3 p)=>p;
        public Rect pixelRect=>new(0,0,800,600);
    }
    public record struct Matrix4x4 {
        public Matrix4x4 inverse=>this;
        public Vector3 MultiplyVector(Vector3 p)=>p;
        public static Matrix4x4 Translate(Vector3 p)=>new();
    }
    public static class Screen { public static int width=800,height=600; }
    public static class Time { public static int frameCount; }
    public static class Mathf {
        public static float Min(float a,float b)=>Math.Min(a,b);
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static float Abs(float f)=>Math.Abs(f);
        public static float Clamp01(float f)=>Math.Clamp(f,0,1);
    }
    public class MaterialPropertyBlock {
        public void SetFloat(string name,float v){}
        public void SetVector(string name,Vector4 v){}
    }
}
namespace Verse.AI {
    public class JobDriver { public bool asleep; }
    public class MentalState {}
    public class MentalState_SocialFighting:MentalState {}
}
namespace RimWorld {
    public class Inspiration {}
    public static class RestUtility { public static bool ShouldWakeUp(Pawn p)=>false; }
    public static class JobDefOf { public static readonly JobDef Wear=new(),RemoveApparel=new(); }
}
namespace Verse {
    public class Thing {}
    public class Map {}
    public class JobDef { public string defName; }
    public class Job { public int loadID; public bool forceSleep; }
    public class Jobs { public AI.JobDriver curDriver; }
    public struct Cell { public int x,z; public bool Fogged(Map m)=>false; }
    public struct Rotation { public Cell FacingCell=>new(); }
    public class Pawn {
        public int thingIDNumber;
        public Pawn Partner;
        public bool Spawned=true;
        public Map Map=Find.CurrentMap;
        public Cell Position;
        public Jobs jobs=new();
        public Job CurJob;
        public JobDef CurJobDef;
        public Rotation Rotation;
        public AI.MentalState MentalState;
        public Vector3 DrawPos=new(400,300,1);
    }
    public static class Prefs { public const float UIScale=1; }
    public class TickManager { public int TicksGame; }
    public static class Find { public static Camera Camera=new(); public static TickManager TickManager=new(); public static Map CurrentMap=new(); }
}
namespace RatkinFacePlaybackTest {
    static class EmoteSession { public static int epoch=1; }
    class Settings { public bool Emotes=true,NonSocialFaces=true,SocialFaces=true; public int EmoteLoops=2,MaxEmotes=1;}
    static class PlaybackMod { public static Settings Preferences=new(); }
    static class NativeEmotePages { public static bool Enabled=>false; }
    static class FaceLive47 { public class State { internal RatkinEmotes.Tracker emote; public int Cue; } }
    static class NativeChatReplacement { public class Episode { public bool Retired; } }
    static class SocialEmotes { public static bool Responsive(Pawn p)=>true; }
    static class PairedAffection { public static Pawn Partner(Pawn p)=>p.Partner; }
    static partial class RatkinEmotes {
        static object activeAtlas=new(),material=new(),frames=new();
        static MaterialPropertyBlock atlasProperties=new();
        static Camera edgeCamera=null;
        static float rightEdge,leftEdge;
        static int Signals(Pawn p,FaceLive47.State f,ref Tracker t,int tick)=>f.Cue;
        static Vector4 AtlasTile(int tile)=>default;
    }
    static class EmoteComposite {
        public static int ViewGeneration=>1;
        public static bool IsCurrentView(int view)=>view==ViewGeneration;
        public static void Queue(Pawn p,FaceLive47.State f,object frames,Matrix4x4 model,object m,MaterialPropertyBlock b,int phase,object atlas,int view){}
    }
}
