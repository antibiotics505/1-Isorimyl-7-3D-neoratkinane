using System.Runtime.CompilerServices;
using System.Linq.Expressions;
using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Calls the installed controller's original rules and clock. Deduplicates the
// original 3D/portrait render paths: native SetLerpOffset advances on each call.
static class FaceClock47 {
 static Type type;static Action<object,int> updateStatus;static Action<object> update;
 // Pawn equality is save-ID based. Bind native components to this live object.
 static readonly ConditionalWeakTable<Pawn,object> controllers=new();
 sealed class FrameStamp {internal int frame=-1;}
 static readonly ConditionalWeakTable<object,FrameStamp> lastFrame=new();
 public static readonly HashSet<int> Fixtures=new();
 public static int OriginalUpdates,DuplicateUpdatesAvoided;
 public static void Init(){
  type=AccessTools.TypeByName("FacialAnimation.FacialAnimationControllerComp");if(type==null)throw new Exception("Actual FA controller unavailable");
  var p=Expression.Parameter(typeof(object));var t=Expression.Parameter(typeof(int));
  updateStatus=Expression.Lambda<Action<object,int>>(Expression.Call(Expression.Convert(p,type),AccessTools.Method(type,"UpdateStatus"),t),p,t).Compile();
  update=Expression.Lambda<Action<object>>(Expression.Call(Expression.Convert(p,type),AccessTools.Method(type,"UpdateAnimation")),p).Compile();
  new Harmony("rimmod.ratkinface.live47.clock").Patch(AccessTools.Method(type,"UpdateAnimation"),prefix:new HarmonyMethod(typeof(FaceClock47),nameof(Before)));
 }
 static bool Before(ThingComp __instance){
  if(!FaceLive47.Ready||!PlaybackMod.Enabled||(__instance.parent is not Pawn pawn || !PlaybackMod.InScope(pawn)))return true;
  if(Fixtures.Contains(__instance.parent.thingIDNumber))return false;
  if(!Api.Dev.View3DActive)return true;
  int f=Time.frameCount;var stamp=lastFrame.GetOrCreateValue(__instance);if(stamp.frame==f){DuplicateUpdatesAvoided++;return false;}
  stamp.frame=f;OriginalUpdates++;return true;
 }
 public static void Ensure(Pawn p){
  if(Fixtures.Contains(p.thingIDNumber))return;
  var c=controllers.GetValue(p,static pawn=>pawn.AllComps.FirstOrDefault(type.IsInstanceOfType));
  if(c==null)return;
  if(lastFrame.TryGetValue(c,out var stamp)&&stamp.frame==Time.frameCount)return;
  updateStatus(c,Find.TickManager.TicksGame);update(c);
 }
}
