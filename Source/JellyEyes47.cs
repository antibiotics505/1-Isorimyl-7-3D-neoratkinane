using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

static class JellyEyes47 {
 static readonly bool captureFlag=GenCommandLine.CommandLineArgPassed("ratkinjellyeyes47");
 static bool testEnabled=true;
 internal static readonly bool ExternalLidSurface=GenCommandLine.CommandLineArgPassed("ratkinexternaleye47");
 static float fixtureTime=float.NaN;
 internal static void ReviewExternalTime(float seconds){if(ExternalLidSurface)fixtureTime=seconds;}
 internal static bool Requested=>PlaybackMod.Preferences!=null||captureFlag;
 internal static float Intensity=>!testEnabled?0:
  PlaybackMod.Preferences is {JellyEyes:true} prefs?RatkinRenderSettings.SanitizeJellyIntensity(prefs.JellyEyeIntensity):captureFlag?1:0;
 internal static bool Enabled=>Intensity>0;
 static float Scaled(float scale)=>Intensity==1f?scale:1f+(scale-1f)*Intensity;
 internal static void ReviewEnable(bool enabled){testEnabled=enabled;}
 internal struct Eye {
  internal JellyEyeSpring47 Spring;
  internal float LastTime,Open,Coverage,CoverageEdge;
  internal int Frame;
  internal bool Initialized,Hidden;
  internal void Update(string lid,bool left,EyeLidOverlap47.Contact contact,bool? actualClosed,FaceLive47.State owner=null){
   bool local=owner?.previewAmount!=null;bool enabled=local?owner.previewAmount.Value>0:Enabled;
   int frame=local?owner.frame:Time.frameCount;
   if(Frame==frame&&Initialized)return;
   Open=lid switch {"close"=>0,"wink" when left=>0,"half"=>.5f,_=>1};
   Hidden=(actualClosed.HasValue||enabled)&&(actualClosed??Open<=0); Coverage=Hidden?0:contact.Overlap; CoverageEdge=contact.Edge;
   float now=local?owner.previewTime:ExternalLidSurface&&float.IsFinite(fixtureTime)?fixtureTime:Time.unscaledTime;
   if(!enabled||lid=="ratdown") Spring.Reset();
   else Spring.Step(Coverage,Hidden,lid=="normal",Initialized?now-LastTime:1f);
   LastTime=now;Frame=frame;Initialized=true;
  }
 }
 internal static Matrix4x4 Matrix(Part p,FaceLive47.State s,Matrix4x4 matrix){
  if(s==null||!((s.previewAmount??Intensity)>0)||!s.valid||p.module.Owner.slot!="iris"||s.lidShape=="ratdown")return matrix;
  float raw=p.mesh.name.EndsWith("_L",StringComparison.Ordinal)?s.jellyLeft.Spring.Scale:s.jellyRight.Spring.Scale;
  float scale=s.previewAmount.HasValue?1+(raw-1)*s.previewAmount.Value:Scaled(raw);
  float width=GetWidth(scale);
  var bounds=p.mesh.bounds; var center=bounds.center; center.y=Math.Clamp(bounds.min.y+bounds.size.y*.24f,bounds.min.y,bounds.center.y);
  return matrix*Matrix4x4.Translate(center)*Matrix4x4.Scale(new Vector3(width,scale,1))*Matrix4x4.Translate(-center);
 }
 internal static bool Hidden(Part p,FaceLive47.State s)=>s!=null&&s.valid&&p.module.Owner.slot=="iris"&&
  (p.mesh.name.EndsWith("_L",StringComparison.Ordinal)?s.jellyLeft.Hidden:s.jellyRight.Hidden);
 static float GetWidth(float y)=>1+Math.Clamp((1-y)*.18f,-.009f,.032f);
 // The optional residual is authored only for explicitly verified source atlas regions. No synthetic catchlight.
 internal static bool HasCatchlight(string style)=>EyeAssetContract47.TryHighlight(style,out _);
 internal static Vector2 CatchlightOffset(FaceLive47.State s,bool left){
  if(!((s.previewAmount??Intensity)>0)||s.lidShape=="ratdown"||!HasCatchlight(s.irisStyle))return Vector2.zero;
  float drag=left?s.jellyLeft.Spring.GlossDrag:s.jellyRight.Spring.GlossDrag; drag*=s.previewAmount??Intensity;
  return new Vector2(Mathf.Abs(drag)*.041f,drag*.18f);
 }
 internal static object Evidence(Pawn pawn){
  var s=FaceLive47.Read(pawn);if(s==null)return null;
  return new{active=Enabled,intensity=Intensity,valid=s.valid,apertureL=s.aperturePhaseL,apertureR=s.aperturePhaseR,irisStyle=s.irisStyle,splitCatchlight=Enabled&&HasCatchlight(s.irisStyle),glintLeft=CatchlightOffset(s,true).ToString("F5"),lid=s.lidShape,lidNative=s.source.channels[2].shape,lidSteps=NormalBlinkLadder47.Active(s)?s.lidStep:-1,browSync=NormalBlinkLadder47.BrowSyncEnabled,browVariants=NormalBlinkLadder47.BrowVariants,browStyle=s.browStyle,browShape=s.browShape,left=new{open=s.jellyLeft.Open,hidden=s.jellyLeft.Hidden,coverage=s.jellyLeft.Coverage,releasing=s.jellyLeft.Spring.Releasing,releaseAge=s.jellyLeft.Spring.ReleaseAge,edge=s.jellyLeft.CoverageEdge,scale=Scaled(s.jellyLeft.Spring.Scale),width=GetWidth(Scaled(s.jellyLeft.Spring.Scale))},right=new{open=s.jellyRight.Open,hidden=s.jellyRight.Hidden,coverage=s.jellyRight.Coverage,releasing=s.jellyRight.Spring.Releasing,releaseAge=s.jellyRight.Spring.ReleaseAge,edge=s.jellyRight.CoverageEdge,scale=Scaled(s.jellyRight.Spring.Scale),width=GetWidth(Scaled(s.jellyRight.Spring.Scale))}};
 }
}











