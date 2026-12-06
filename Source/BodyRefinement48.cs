using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// User-selected current Thin: v9 geometry plus its matching control map.
// The historical review flag only enables the old/current A/B fixture.
static class BodyRefinement48 {
 public static readonly bool Review=GenCommandLine.CommandLineArgPassed("ratkinbody48review");
 public static bool Enabled=>parts!=null;
 static Part[] parts;static Part original,candidate;static int index;
 static Material skin;static Texture2D oldControl,newControl;
 public static bool Candidate {get;private set;}
 public static int Draws {get;private set;}
 public static void Init(Part[] all,Material[] materials){
  parts=all;
  index=Array.FindIndex(PlaybackMod.Data.meshes,m=>m.name=="Body_FINAL_UNCHANGED");
  if(index<0)throw new Exception("Body48 original body not found");
  original=all[index];candidate=new Part(Path.Combine(PlaybackMod.Pack.RootDir,"BodyAssets48/body-abdomen-v9.bin"),PlaybackMod.Data.meshes[index]){module=original.module};
  if(candidate.basis.Length!=original.basis.Length)throw new Exception("Body48 vertex layout changed");
  skin=materials[original.materialIds[0]];oldControl=ContentFinder<Texture2D>.Get("FacePlayback/body-skin43-control",true);newControl=ContentFinder<Texture2D>.Get("Body48/body-control-v9",true);
  if(newControl==null)throw new Exception("Body48 control map missing");
  SetVariant(true);
 }
 public static void SetVariant(bool value){if(!Enabled)return;Candidate=value;Draws=0;parts[index]=value?candidate:original;skin.SetTexture("_SkinControl",value?newControl:oldControl);}
 public static void RecordDraw(Part part){if(Enabled&&ReferenceEquals(part,Candidate?candidate:original))Draws++;}
}
