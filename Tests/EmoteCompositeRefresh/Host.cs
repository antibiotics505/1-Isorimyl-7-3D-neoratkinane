using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace UnityEngine {
    record struct Vector2(float x,float y){
        public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.x-b.x,a.y-b.y);
        public float sqrMagnitude=>x*x+y*y;
    }
    record struct Vector3(float x,float y,float z){public static Vector3 zero=>default;}
    record struct Vector4(float x,float y,float z,float w);
    record struct Rect(float x,float y,float width,float height) {
        public bool Overlaps(Rect b)=>x<b.x+b.width&&b.x<x+width&&y<b.y+b.height&&b.y<y+height;
    }
    record struct Matrix4x4(Vector3 Position) {
        public float m00,m11,m03,m13;
        public static Matrix4x4 identity=>new(Vector3.zero);
        public Vector3 MultiplyPoint3x4(Vector3 v)=>Position;
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>a;
    }
    static class Time {public static int frameCount;}
    static class Screen {public const int width=800,height=600;}
    static class Mathf {public static float Min(float a,float b)=>Math.Min(a,b);}
    record Texture2D(int Id);
    class Mesh {}
    class MaterialPropertyBlock {
        readonly Dictionary<string,Vector4> vectors=new();
        readonly Dictionary<string,float> floats=new();
        public void SetVector(string key,Vector4 value)=>vectors[key]=value;
        public Vector4 GetVector(string key)=>vectors.GetValueOrDefault(key);
        public void SetFloat(string key,float value)=>floats[key]=value;
        public float GetFloat(string key)=>floats.GetValueOrDefault(key);
    }
    record Shader(string name);
    class Material : MaterialPropertyBlock {
        public Texture2D mainTexture;public Shader shader;
        public bool SetPass(int index){Graphics.Current=this;return true;}
    }
    static class Graphics {
        public static Material Current;
        public static RenderTexture Target;
        public static void DrawMeshNow(Mesh mesh,Matrix4x4 pose){
            if(Current.shader?.name=="TerrainHard"){
                Target.DepthDraws++;
                Target.LastSurface=(mesh,pose,Current);
            }
            if(Current.mainTexture!=null)Target.Art=Current.mainTexture.Id;
        }
    }
    class RenderTexture {
        public int Art,Renders,DepthDraws;
        public (Mesh, Matrix4x4, Material)? LastSurface;
    }
    enum CameraClearFlags { Color }
    record struct Color {public static Color clear=>default;}
    class Camera {
        public Rect pixelRect=new(0,0,800,600);
        public RenderTexture targetTexture;
        public Action Render;
        public bool enabled;
        public int cullingMask;
        public Matrix4x4 projectionMatrix,worldToCameraMatrix;
        public CameraClearFlags clearFlags;
        public Color backgroundColor;
        public void CopyFrom(Camera camera){}
        public Vector3 WorldToScreenPoint(Vector3 p)=>new(p.x+worldToCameraMatrix.Position.x+pixelRect.x,p.y,p.z);
    }
    enum EventType { Repaint }
    class Event {public static Event current=new(); public EventType type=EventType.Repaint;}
    static class GUI {
        public static readonly List<(int Art,float X)> Draws=new();
        public static int LastDepth;
        public static (Mesh, Matrix4x4, Material)? LastSurface;
        public static void DrawTexture(Rect rect,RenderTexture target){Draws.Add((target.Art,rect.x));LastDepth=target.DepthDraws;LastSurface=target.LastSurface;}
    }
}
namespace Verse {
    static class Prefs {public static float UIScale=1;}
    class Map {}
    record struct Cell {public bool InBounds(Map m)=>true;public Vector3 ToVector3Shifted()=>default;}
    class Job {public object def;public (Cell Cell, object Thing) targetB;}
    class Pawn {public int thingIDNumber;public Job CurJob;public Map Map=Find.CurrentMap;}
    static class Find {public static Map CurrentMap=new();public static Camera Camera=new();}
}
namespace RimWorld {static class JobDefOf {public static object HaulToCell=new();}}
namespace RatkinFacePlaybackTest {
    class FaceLive47 {
        public class State {public Tracker emote=new();}
        public class Tracker {
            public int start,row,reason;public bool socialPlaying;
            public Variants variants=new();public Chat playingNativeChat;
        }
        public class Chat {public int NativeDrawFrame;}
        public class Variants {
            public int Draws;
            public void AfterDraw(int reason,int row,bool social)=>Draws++;
        }
    }
    class Preferences {public int MaxEmotes;}
    static class PlaybackMod {public static Preferences Preferences=new();}
    static class PersonalOutcomes {public const int WitnessReason=20;public static bool Work(int row)=>false;}
    static class RatkinEmotes {public static void BeginHead(object face){}}
    static class NativeEmotePages {
        public static void Clear(){}
        public static bool TryGet(int row,int phase,int capacity,out Texture2D native,out Vector4 tile){
            native=null;tile=default;return false;
        }
    }
    static partial class EmoteComposite {
        const int Size=320,JoyClip=0,LoadClip=4,MaxDraws=4096;
        static readonly List<Surface> surfaces=new();
        static readonly Material erase=new();
        static bool structural;
        static int surfaceFrame,labelSnapshotFrame,worldChatLabelFrame;
        static readonly List<object> lastPawnLabels=new(),currentPawnLabels=new(),shiftedLabels=new(),
            externalPlacements=new(),crowdRows=new(),worldChatLabels=new();
        static bool Enabled=true,overflow;
        static int guiFrame,requestsFrame,geometryReady,pawnLabelFrame,externalDrawFrame,count,rendering,renderingView;
        static int ViewGeneration=1;
        static Map map=Find.CurrentMap;
        static readonly Camera camera=new();
        static Mesh quad;
        static readonly List<Rect> pawnLabels=new(),externalBubbleRects=new();
        static readonly List<Slot> slots=new();
        static readonly ConditionalWeakTable<Pawn,CarryNameplateAnchor> carryAnchors=new();
        static bool IsApparelReaction(int row)=>false;
        static void Reset()=>throw new InvalidOperationException();
        static bool IsCurrentView(int view)=>view==ViewGeneration;
        static void ResolvePlacement(Slot slot,Camera src,Vector3 at,float w,float h,Rect bounds,List<Rect> labels,
            bool hasLabels,out float x,out float y,out float screenX,out float screenY,out Rect rect){
            x=at.x;y=at.y;screenX=screenY=0;rect=new Rect(x,y,w,h);
        }
        public static void Begin(int capacity){
            map=Find.CurrentMap;Find.Camera=new();ViewGeneration=1;surfaces.Clear();surfaceFrame=-1;
            Time.frameCount=11;geometryReady=11;requestsFrame=guiFrame=-100;count=0;
            slots.Clear();GUI.Draws.Clear();EmoteBudget.Reset();PlaybackMod.Preferences.MaxEmotes=capacity;
            for(int i=0;i<capacity;i++)slots.Add(new Slot{Target=new RenderTexture(),Art=new Material()});
            camera.Render=()=>{
                camera.targetTexture.DepthDraws=0;camera.targetTexture.LastSurface=null;
                Graphics.Target=camera.targetTexture;
                Submit(camera);
                camera.targetTexture.Renders++;
            };
        }
        public static int Generation=>ViewGeneration;
        public static void CaptureDepth()=>CaptureDepth(new Mesh(),Matrix4x4.identity,new Material{shader=new("TerrainHard")});
        public static void CaptureDepth(Mesh mesh,Matrix4x4 pose,Material ink){
            Enter(true,out var previous);
            Capture(mesh,pose,ink);
            structural=previous;
        }
        public static int Renders=>slots.Sum(slot=>slot.Target.Renders);
        public static void Repaint()=>Composite();
    }
}
