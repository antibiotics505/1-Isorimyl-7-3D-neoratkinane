using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

/// <summary>One adapter per motion system. Call before the pawn's figure is drawn,
/// with the current root offset in physical game units (Y up), not projected screen
/// coordinates. No clip names or squash/impact event timestamps are required.</summary>
public static class ElasticMotionInput {
 public static void SubmitPose(Pawn pawn,Vector3 localRootOffset,bool grounded){
  if(pawn!=null)ElasticMotion52.SubmitPose(pawn,localRootOffset,grounded);
 }
}
