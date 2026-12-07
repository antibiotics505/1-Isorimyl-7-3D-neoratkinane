namespace RatkinFacePlaybackTest;

static partial class RigidClothingFit59 {
 public sealed class Labels {public string sourceSHA256{get;set;} public int[] panels{get;set;}}
 public sealed class PanelRule {
  internal PanelRule Copy()=>(PanelRule)MemberwiseClone();
  public int id{get;set;} public int axis{get;set;}=2;public int sign{get;set;}=1;
  public string pivot{get;set;}="top";public int rotationSign{get;set;}
  public int angleMin{get;set;}=-36;public int angleMax{get;set;}=36;public int angleStep{get;set;}=3;
  public float clearance{get;set;}=.0064f;public bool shortenToHem{get;set;}
 }
 public sealed class JointRule {
  internal JointRule Copy()=>(JointRule)MemberwiseClone();
  public int outer{get;set;} public int inner{get;set;}
  public float minOverlap{get;set;}=.0055f;public float clearance{get;set;}=.0037f;
  public float maxShift{get;set;}=.037f;public float halfWidth{get;set;}=.115f;
 }
}
