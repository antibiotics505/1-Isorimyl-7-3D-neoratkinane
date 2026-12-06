using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// One immutable attachment transform for the entire shared head assembly.
// Hair, ears, face and effects retain their original fit to the visible head.
static class ChildBody57 {
 public const float HeadScale=.90f,Drop=.2666f*.46f;
 public static readonly Vector3 AdultNeck=new(0,1.744f*.46f,.014f);
 public static readonly Vector3 Neck=AdultNeck-new Vector3(0,Drop,0);
 public static readonly Vector3 AdultTail=new(0,.55608115673f,-.06194464445f);
 public static readonly Vector3 Tail=new(0,(1.2088720798f-.2666f)*.46f,-(-.03f+(.1346622705f+.03f)*.72f)*.46f);
 public static readonly Matrix4x4 Head=Matrix4x4.Translate(Neck)*Matrix4x4.Scale(Vector3.one*HeadScale)*Matrix4x4.Translate(-AdultNeck);
 public static readonly Matrix4x4 ElasticSpace=Matrix4x4.Scale(new Vector3(1,AdultNeck.y/Neck.y,1));
 // Fit the existing posed tail's plane to the ground, preserving its full
 // length/weights. A 90-degree Y turn cleared the floor but stood the tip up.
 static readonly Quaternion GroundTail=Quaternion.FromToRotation(new Vector3(-.44287536f,.55382320f,-.70508246f),Vector3.forward);
 public static bool IsChild(Pawn p)=>BodyProfile53.Enabled&&BodyProfile53.Read(p) is {Ready:true,Shape:"Child"};
 public static bool GroundLying(FigureFrame f)=>IsChild(f.Pawn)&&f.Lying&&!f.Crawling&&!f.Carried&&f.Pawn.Spawned&&f.Pawn.CurrentBed()==null;
 public static Matrix4x4 GroundRoot(FigureFrame f,Matrix4x4 root,float ratio){
  if(!GroundLying(f))return root;
  // Installed People.cs applies .15*size lift and .55*size centre shift
  // before our display scale. Replace that lift with the assembled Child's
  // support depth; undo the unscaled centre shift. No mesh/UV modification.
  return root*Matrix4x4.Translate(new Vector3(0,.55f*(1-ratio)/ratio,.077f-.15f/ratio));
 }
 public static Matrix4x4 TailMatrix(FigureFrame f){
  var root=BodyProfile53.Root(f);if(!IsChild(f.Pawn))return root;
  // Match installed People.SizeFor: counter only the life-stage factor, retaining
  // native gene scale and the common .60 presentation scale exactly once.
  float ageScale=Mathf.Lerp(.5f,1,Mathf.Clamp01(f.Pawn.ageTracker.CurLifeStage.bodySizeFactor));
  var rotation=GroundLying(f)?GroundTail:Quaternion.AngleAxis(38,Vector3.right);
  return root*Matrix4x4.Translate(Tail)*Matrix4x4.Scale(Vector3.one/ageScale)*Matrix4x4.Rotate(rotation)*Matrix4x4.Translate(-AdultTail);
 }
}
