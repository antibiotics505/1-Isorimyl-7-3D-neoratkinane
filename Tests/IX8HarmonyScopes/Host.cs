using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace UnityEngine {
    class Mesh {}
    class Material {}
    struct Matrix4x4 {}
    struct Vector3 {}
    class MaterialPropertyBlock {}
    static class Time { public const int frameCount=16; }
}
namespace Verse {
    class Thing {}
    class Equipment { public Thing Primary=new(); }
    class Worn { public void DrawWornExtras(){} }
    class Apparel { public Worn[] WornApparel=[]; }
    class Pawn { public Equipment equipment=new(); public Apparel apparel; }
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
        class Descriptor {public string defName="fixture",mainPart="main",sheathPart;}
        class Asset {public Descriptor Data=new();}
        class Part {public bool Visible=true;}
        class PoseData {public Dictionary<string,Part> Parts=new(){{"main",new()}};}
        class State {
            public Asset Asset=new();public PoseData Pose=new();public Thing Item;
            public int TakeoverFrame,DrawFrame,NativeSuppressions;
        }
        static readonly ConditionalWeakTable<Pawn,State> states=new();
        static bool surfaceWitnessReady;
        static State Pose(FigureFrame f,Matrix4x4 matrix){var s=states.GetOrCreateValue(f.Pawn);s.Item=f.Pawn.equipment.Primary;return s;}
        static bool VisualScope(Pawn p)=>true;
        static bool ReloadCurrent(Pawn p,State s)=>true;
        static EquipmentVisualPart Draw(Pawn p,State s,bool requireWitness)=>EquipmentVisualPart.Main;
        public static void Install(Harmony harmony){
            if(!InstallFigurePass(harmony)||!InstallSurfaceWitness(harmony,out _,out _))throw new Exception("Production hook installation failed");
        }
        internal static void Claim(Pawn p)=>ObserveTakenOverFigure(new(p),true,default);
        internal static bool UsesReplacement(Pawn p){bool native=true;return !NativePrefix(p,ref native)&&!native;}
        internal static bool Submit(Mesh mesh,Material material)=>SubmitEquippedSurface(mesh,material,default,new(),0);
    }
}
