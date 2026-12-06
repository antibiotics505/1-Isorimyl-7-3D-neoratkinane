using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class BodyPartMotion {
 public static float ReviewTick=float.NaN;
 static TickManager clockOwner;
 static int lastTick;
 static double lastRealTime, fraction;
 static bool wasPaused;

 public static float Clock=>(float)PreciseClock;
 internal static int ClockDomain{get;private set;}
 internal static double PreciseClock=>ReadClock();

 // The fractional render sample belongs to the current integer simulation interval.
 static double ReadClock(){
  if(float.IsFinite(ReviewTick))return ReviewTick;
  var manager=Find.TickManager;
  int tick=manager.TicksGame;
  bool paused=manager.Paused;
  double realTime=Time.realtimeSinceStartupAsDouble;
  if(!ReferenceEquals(manager,clockOwner)||tick!=lastTick){
   if(!ReferenceEquals(manager,clockOwner)||tick<lastTick)ClockDomain++;
   clockOwner=manager;
   lastTick=tick;
   fraction=0;
  }else if(!paused&&!wasPaused){
   fraction=Math.Clamp(fraction+60*(realTime-lastRealTime),0,1);
  }
  // Hold the last drawn fraction on both edges of an observed pause.
  // The first resumed draw can be minutes after the last paused draw.
  lastRealTime=realTime;
  wasPaused=paused;
  return tick+fraction;
 }
}
