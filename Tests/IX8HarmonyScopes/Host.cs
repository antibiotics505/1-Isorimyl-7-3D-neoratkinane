using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace UnityEngine {
    class Mesh {}
    class Material {}
    struct Matrix4x4 {
        public Vector3 MultiplyPoint3x4(Vector3 p)=>p;
        public Vector3 MultiplyVector(Vector3 v)=>v;
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>a;
    }
    public record struct Vector3(float x,float y,float z) {
        public static Vector3 right=>new(1,0,0);public static Vector3 up=>new(0,1,0);public static Vector3 forward=>new(0,0,1);
        public float magnitude=>MathF.Sqrt(x*x+y*y+z*z);
        public Vector3 normalized=>this;
    }
    class MaterialPropertyBlock {}
    static class Time { public const int frameCount=16; }
}
namespace Verse {
    public class Thing {}
    class Map {}
    class Equipment { public Thing Primary=new(); }
    class Worn { public void DrawWornExtras(){} }
    class Apparel { public Worn[] WornApparel=[]; }
    public class Pawn { internal Equipment equipment=new(); internal Apparel apparel; internal Map Map=new(); }
}
namespace IsoRim {
    class FigureFrame(Pawn p) { public Pawn Pawn=p; }
    [Flags] enum FigureMeshFlags { LightPass=1 }
    static class People {
        public static Action<Pawn> Original;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Draw(Pawn pawn,Vector3 position,bool other){Original(pawn);return true;}
    }
    static class FigureWeapons { public static bool Capturing=>true; }
    static class Api {
        public static void SubmitFigureMesh(Mesh mesh,Material material,Matrix4x4 matrix,MaterialPropertyBlock props,FigureMeshFlags flags,int slot)
            =>DynamicModels.SubmitOwn(mesh,material,matrix,props,flags,slot,0);
    }
    static class DynamicModels {
        public static Action<Mesh,Material> BeforeScene;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SubmitOwn(Mesh mesh,Material material,Matrix4x4 matrix,MaterialPropertyBlock props,FigureMeshFlags flags,int slot,float height){
            BeforeScene(mesh,material);
            IsoGlow.DrawLit(mesh,matrix,material,slot,props,0,false);
        }
    }
    static class IsoGlow {
        public static List<Mesh> Draws=new();
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void DrawLit(Mesh mesh,Matrix4x4 matrix,Material material,int slot,MaterialPropertyBlock props,int layer,bool outline){
            Draws.Add(mesh);
        }
    }
}
namespace RatkinFacePlaybackTest {
    static class AssetCompatibility { internal static void Fault(string module,string item,Exception fault)=>throw fault; }
    static class SharedInventoryMount {internal static void Draw(FigureFrame f,Matrix4x4 matrix){}}
    public static partial class WeaponEquipment59 {
        class Projectile { public string partId; }
        class Descriptor {public string defName="fixture",mainPart="main",sheathPart,reloadPart;public Projectile projectile;}
        class Motion {public Descriptor Data=new();}
        record Socket(string Part,Vector3 Point,Vector3 Axis);
        readonly record struct ReloadInput {public bool SameAuthority(ReloadInput other)=>true;}
        static ReloadInput ObserveReload(Pawn p,Thing t)=>default;
        const bool CombatMotionEnabled=true;
        class Sprite {public bool Failed;}
        class Asset {
            public Sprite Sprite;
            public Descriptor Data=new();public Motion Motion;
            public Dictionary<string,Socket> Sockets=new(){{"muzzle",new("main",default,Vector3.forward)}};
        }
        class Part {public bool Visible=true;public Matrix4x4 BodyLocal;}
        class PoseData {public bool Held=true;public string MuzzleSocket="muzzle";public Dictionary<string,Part> Parts=new(){{"main",new()}};}
        class State {
            public Asset Asset=new();public PoseData Pose=new();public Thing Item;
            public int TakeoverFrame,DrawFrame,NativeSuppressions,Frame;public ReloadInput ObservedReload;
        }
        static readonly ConditionalWeakTable<Pawn,State> states=new();
        static bool surfaceWitnessReady;
        static State Pose(FigureFrame f,Matrix4x4 matrix){var s=states.GetOrCreateValue(f.Pawn);s.Item=f.Pawn.equipment.Primary;return s;}
        static bool VisualScope(Pawn p)=>true;
        static bool ReloadCurrent(Pawn p,State s)=>true;
        static EquipmentVisualPart Draw(Pawn p,State s,bool requireWitness){
            var receipt=BeginPresentation(p,s);
            RecordPresentedPart(receipt,"main",default,default);
            FinishPresentation(p,receipt,true);
            return EquipmentVisualPart.Main;
        }
        record struct Placement {public Matrix4x4 Root(State s,string part)=>default;}
        static Placement PlacementFor(Pawn p,State s)=>default;
        static bool TryPlacedState(Pawn p,out State s)=>states.TryGetValue(p,out s);
        internal static bool CanOwnCombat(Pawn p)=>OwnsCombatBody(p);
        internal static bool HasSocket(Pawn p)=>TrySocketDrawingWorld(p,p.equipment.Primary,"muzzle",out _,out _);
        public static void Install(Harmony harmony){
            if(!InstallFigurePass(harmony)||!InstallSurfaceWitness(harmony,out _,out _))throw new Exception("Production hook installation failed");
        }
        internal static void Claim(Pawn p)=>ObserveTakenOverFigure(new(p),true,default);
        internal static bool UsesReplacement(Pawn p){bool native=true;return !NativePrefix(p,ref native)&&!native;}
        internal static bool Submit(Mesh mesh,Material material)=>SubmitEquippedSurface(mesh,material,default,new(),0);
    }
}
