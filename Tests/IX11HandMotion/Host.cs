namespace UnityEngine {
    public record struct Vector3(float x,float y,float z){
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 Scale(Vector3 a,Vector3 b)=>new(a.x*b.x,a.y*b.y,a.z*b.z);
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>new(Mathf.Lerp(a.x,b.x,t),Mathf.Lerp(a.y,b.y,t),Mathf.Lerp(a.z,b.z,t));
    }
    static class Mathf {
        public static float Lerp(float a,float b,float t)=>a+(b-a)*Math.Clamp(t,0,1);
        public static float Repeat(float t,float n)=>Math.Clamp(t-MathF.Floor(t/n)*n,0,n);
    }
    static class Time { internal static double realtimeSinceStartupAsDouble; }
}
namespace Verse {
    class Map {}
    class Pawn {
        public int thingIDNumber=42;
        public Map MapHeld=new();
        public Pather pather=new();public Jobs jobs=new();
        public object CurJobDef; public Job CurJob;
    }
    class Pather { public bool Moving; }
    class Jobs { public Driver curDriver; }
    class Driver { public bool asleep; }
    class Job { public AI.LocomotionUrgency locomotionUrgency; }
    class TickManager { public int TicksGame;public bool Paused; }
    static class Find { public static TickManager TickManager; }
}
namespace Verse.AI {enum LocomotionUrgency {Walk,Jog,Sprint}}
namespace RimWorld { static class JobDefOf {public static object Wait=new(),Wait_MaintainPosture=new(),Wait_Wander=new();}}
namespace IsoRim {
    static class Api {}
    static class Animals {
        public static float Phase,Amount;
        internal static bool LastState(Verse.Pawn p,out float yaw,out float phase,out float gait){yaw=0;phase=Phase;gait=Amount;return true;}
    }
    class FigureFrame { public Verse.Pawn Pawn=new();public bool Dead,Seated,Lying,Carried,Crawling; }
}
namespace RatkinFacePlaybackTest {
    class Part {}
    static class ElasticMotion52 {
        public static bool Enabled=>true;
        public readonly record struct IdleSample(float Amount);
        public static IdleSample Idle(Verse.Pawn p)=>default;
    }
}
