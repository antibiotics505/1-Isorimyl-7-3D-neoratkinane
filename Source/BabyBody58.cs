using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Baby-only assembly. Immutable shared meshes, no cloth or adult motion solver.
static class BabyBody58 {
 public const float HeadScale=.60f;
 public static readonly Vector3 Neck=new(0,1.12f*.46f,-.03344717f*.46f);
 public static readonly Matrix4x4 Head=Matrix4x4.Translate(Neck)*Matrix4x4.Scale(Vector3.one*HeadScale)*Matrix4x4.Translate(-ChildBody57.AdultNeck);
 public static readonly Vector3 WrappedTail=new(0,.59f*.46f,-.18039223f*.46f);
 public static readonly Vector3 BareTail=new(0,.59f*.46f,-.12483863f*.46f);
 public static Vector3 TailAnchor(Pawn p)=>Wrapped(p)?WrappedTail:BareTail;
 static readonly Quaternion GroundTail=Quaternion.FromToRotation(new Vector3(-.44287536f,.55382320f,-.70508246f),Vector3.forward);
 public static Part Body,NeckPart,Shell;
 static Material skin,cloth,outline;static int skinMode=-1,lightMode=-1;
 sealed class Tint {public Color Color,Fallback;public ColorDef Favorite;public MaterialPropertyBlock Block=new();}
 static readonly ConditionalWeakTable<Pawn,Tint> tints=new();
 public static bool Ready=>Body!=null&&NeckPart!=null&&Shell!=null&&skin!=null&&cloth!=null;
 public static bool IsBaby(Pawn p)=>BodyProfile53.Enabled&&BodyProfile53.Read(p) is {Ready:true,Shape:"Baby"};
 public static bool Wrapped(Pawn p)=>IsBaby(p)&&p.SwaddleBaby();
 public static int Draws,ColorBuilds;
 public static void Init(Part template,Material source){
  string dir=Path.Combine(PlaybackMod.Pack.RootDir,"BodyAssets58");
  if(!Directory.Exists(dir)||new[]{"body-baby.bin","baby-neck.bin","swaddle.bin"}.Any(n=>!File.Exists(Path.Combine(dir,n))))return;
  var masks=ContentFinder<Texture2D>.Get("Body58/baby-masks",false);var control=ContentFinder<Texture2D>.Get("Body58/baby-control",false);var fabric=ContentFinder<Texture2D>.Get("Body58/swaddle-albedo",false);
  if(masks==null||control==null||fabric==null)return;
  Part Load(string file)=>new(Path.Combine(dir,file+".bin"),new MeshInfo{name="Baby58_"+file,anchor="body"}){module=template.module};
  Body=Load("body-baby");NeckPart=Load("baby-neck");Shell=Load("swaddle");
  skin=new Material(source){name="Baby58 skin"};skin.mainTexture=masks;skin.SetTexture("_SkinControl",control);skin.SetFloat("_BodyForm53",0);
  cloth=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackSolid").Shader){name="Baby58 favorite-colour swaddle"};cloth.mainTexture=fabric;cloth.SetFloat("_HasTexture",1);cloth.SetFloat("_Opacity",1);cloth.SetFloat("_RecolorKind",4);cloth.SetVector("_UvST",new Vector4(0,0,1,1));
  outline=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinCharacterSilhouette").Shader){name="Baby58 swaddle outline"};outline.SetColor("_Color",new Color(.16f,.17f,.17f));outline.SetFloat("_DepthPush",.03f);
  NeckPose53.Register(Body,Path.Combine(dir,"body-baby.bin"),5);NeckPose53.Register(NeckPart,Path.Combine(dir,"baby-neck.bin"),6);
 }
 public static Material MaterialFor(Part p,Material fallback){
  if(!ReferenceEquals(p,Body)&&!ReferenceEquals(p,NeckPart))return fallback;
  if(skinMode!=PlaybackMod.SkinMode){skinMode=PlaybackMod.SkinMode;skin.SetFloat("_SkinMode",skinMode);}
  if(lightMode!=PlaybackMod.SkinLightMode){lightMode=PlaybackMod.SkinLightMode;skin.SetFloat("_SkinLightMode",lightMode);}
  return skin;
 }
 public static bool GroundLying(FigureFrame f)=>IsBaby(f.Pawn)&&f.Lying&&!f.Crawling&&!f.Carried&&f.Pawn.Spawned&&f.Pawn.CurrentBed()==null;
 public static Matrix4x4 GroundRoot(FigureFrame f,Matrix4x4 root,float ratio)=>!GroundLying(f)?root:root*Matrix4x4.Translate(new Vector3(0,.55f/ratio-.38f,.105f-.15f/ratio));
 public static Matrix4x4 TailMatrix(FigureFrame f){var root=BodyProfile53.Root(f);return root*Matrix4x4.Translate(TailAnchor(f.Pawn))*Matrix4x4.Scale(Vector3.one*.62f)*Matrix4x4.Rotate(GroundLying(f)?GroundTail:Quaternion.AngleAxis(38,Vector3.right))*Matrix4x4.Translate(-ChildBody57.AdultTail);}
 static Tint MakeTint(Pawn p){
  // Same installed Core swaddle colour rule, once per pawn, no global RNG drift.
  Rand.PushState(p.thingIDNumber);Color c;try{float b=Rand.Range(.6f,.89f);c=new(b+Rand.Range(-.1f,.1f),b+Rand.Range(-.1f,.1f),b+Rand.Range(-.1f,.1f));}finally{Rand.PopState();}
  var t=new Tint{Color=c,Fallback=c};t.Block.SetVector("_HairTone",new Vector4(c.r,c.g,c.b,1));ColorBuilds++;return t;
 }
 public static Color ColorFor(Pawn p){var t=tints.GetValue(p,MakeTint);var favorite=p.story?.favoriteColor;if(t.Favorite!=favorite){t.Favorite=favorite;t.Color=favorite?.color??t.Fallback;t.Block.SetVector("_HairTone",new Vector4(t.Color.r,t.Color.g,t.Color.b,1));}return t.Color;}
 public static void Draw(FigureFrame f,Matrix4x4 root){
  if(!Wrapped(f.Pawn)||!f.BodyShown)return;
  ColorFor(f.Pawn);var tint=tints.GetValue(f.Pawn,MakeTint);outline.SetFloat("_Width",Mathf.Clamp(2f*Find.CameraDriver.RootSize/Math.Max(1,Screen.height)*PlaybackMod.BodyOutlinePixels,.0023f,.016f)*PlaybackMod.OutlineScale);
  if(PlaybackMod.ShowCharacterOutline)ElasticMotion52.Draw(Shell.mesh,root,outline,0);
  ElasticMotion52.Draw(Shell.mesh,root,cloth,0,null,0,tint.Block);Draws++;
 }
}
