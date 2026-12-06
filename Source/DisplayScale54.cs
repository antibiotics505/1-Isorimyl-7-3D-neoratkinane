using HarmonyLib;
using Verse;
using IsoRim;
using UnityEngine;
namespace RatkinFacePlaybackTest;

// The native shadow is outside FigureParts. Scope its scale to a successfully
// replaced figure; nested figures and fallback rendering restore their context.
static class DisplayScale54 {
 [ThreadStatic] static Pawn drawing;
 [ThreadStatic] static float factor;
 [ThreadStatic] static bool childLying;
 [ThreadStatic] static Vector3 childShadow;
 [ThreadStatic] static float childWidth,childLength;
 public readonly record struct Scope(Pawn Pawn,float Factor,bool Child,Vector3 Position,float Width,float Length);
 public static readonly Dictionary<int,float> ReviewShadow=new();
 public static void Init(Harmony h){
  if(!BodyProfile53.Requested)return;
  h.Patch(AccessTools.Method(AccessTools.TypeByName("IsoRim.People"),"Draw"),prefix:new HarmonyMethod(typeof(DisplayScale54),nameof(Begin)),finalizer:new HarmonyMethod(typeof(DisplayScale54),nameof(End)));
  h.Patch(AccessTools.Method(AccessTools.TypeByName("IsoRim.GroundShadows"),"Blob"),prefix:new HarmonyMethod(typeof(DisplayScale54),nameof(Shadow)));
 }
 static void Begin(Pawn pawn,out Scope __state){__state=new(drawing,factor,childLying,childShadow,childWidth,childLength);drawing=pawn;factor=1;childLying=false;}
 static void End(Scope __state){drawing=__state.Pawn;factor=__state.Factor;childLying=__state.Child;childShadow=__state.Position;childWidth=__state.Width;childLength=__state.Length;}
 public static void MarkDraw(Pawn pawn){if(drawing==pawn)factor=BodyProfile53.Relative(pawn);}
 public static void ChildPose(FigureFrame f,Matrix4x4 root){if(drawing!=f.Pawn||!ChildBody57.GroundLying(f))return;childLying=true;childShadow=root.MultiplyPoint3x4(new Vector3(0,.46f,0));float scale=f.Size*factor;childWidth=.18f*scale;childLength=.48f*scale;}
 public static void BabyPose(FigureFrame f,Matrix4x4 root){if(drawing!=f.Pawn||!BabyBody58.GroundLying(f))return;childLying=true;childShadow=root.MultiplyPoint3x4(new Vector3(0,.38f,0));float scale=f.Size*factor;childWidth=.15f*scale;childLength=.39f*scale;}
 static void Shadow(ref Vector3 position,ref float halfWidth,ref float halfLength){
  if(drawing==null)return;halfWidth*=factor;halfLength*=factor;
  if(childLying){position.x=childShadow.x;position.z=childShadow.z;halfWidth=childWidth;halfLength=childLength;}
  if(ProductionOnly.Inactive)ReviewShadow[drawing.thingIDNumber]=factor;
 }
}
