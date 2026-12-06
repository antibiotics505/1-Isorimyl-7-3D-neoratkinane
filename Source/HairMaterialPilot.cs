using System.Text.Json;
using UnityEngine;
using Verse;
using RimWorld;
namespace RatkinFacePlaybackTest;

// Isolated opt-in material experiment. It does not change the existing animation
// manifest or any normal game character. Missing/other HairDefs use the old module.
static class HairMaterialPilot {
 public static bool Enabled=>(!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinnewhairmaterials"));
 static Mesh mesh;static Material[] mats;static readonly MaterialPropertyBlock hair=new(),clothOutline=new();
 public static bool Ready{get;private set;} public static int DrawCalls;public static string SourceSha;
 public static void Init(){
  if(!Enabled)return;
  if(File.Exists(Path.Combine(PlaybackMod.Pack.RootDir,"HairAssets","catalog.json"))){HairAssetCatalog.Init();Ready=HairAssetCatalog.Ready;SourceSha="per-asset catalog";return;}
  string dir=Path.Combine(PlaybackMod.Pack.RootDir,"HairAssets");
  if(!File.Exists(Path.Combine(dir,"pilot.json"))){AssetCompatibility.Note("hair asset","catalog.json",null);return;}
  try{
  using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"pilot.json")));SourceSha=doc.RootElement.GetProperty("sourceSha256").GetString();
  using var br=new BinaryReader(File.OpenRead(Path.Combine(dir,"RK_side_tail.rkh")));
  if(br.ReadInt32()!=0x524B4831)throw new Exception("Invalid hair pilot mesh");
  int n=br.ReadInt32(),subs=br.ReadInt32();if(n<1||n>500000||subs!=2)throw new Exception("Unexpected hair pilot counts");
  Vector3[] Read3(){var a=new Vector3[n];for(int i=0;i<n;i++)a[i]=new(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());return a;}
  var v=Read3();var normal=Read3();var uv=new Vector2[n];for(int i=0;i<n;i++)uv[i]=new(br.ReadSingle(),br.ReadSingle());
  var tan=new Vector4[n];for(int i=0;i<n;i++)tan[i]=new(br.ReadSingle(),br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
  mesh=new Mesh{name="RK_side_tail 60k MATERIAL PILOT",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  mesh.vertices=v;mesh.normals=normal;mesh.uv=uv;mesh.tangents=tan;mesh.subMeshCount=subs;
  for(int s=0;s<subs;s++){int count=br.ReadInt32();if(count<1||count>180000)throw new Exception("Invalid hair index range");var a=new int[count];for(int i=0;i<count;i++){a[i]=br.ReadInt32();if(a[i]<0||a[i]>=n)throw new Exception("Invalid hair index");}for(int i=0;i<count;i+=3)(a[i+1],a[i+2])=(a[i+2],a[i+1]);mesh.SetTriangles(a,s);}
  if(br.BaseStream.Position!=br.BaseStream.Length)throw new Exception("Trailing hair mesh data");mesh.RecalculateBounds();
  var shader=DefDatabase<ShaderDef>.GetNamed("RatkinHairShared").Shader;if(shader==null)throw new Exception("Missing hair material shader");
  mats=new Material[2];for(int i=0;i<2;i++){
   var m=new Material(shader){name=i==0?"Ratkin shared anime hair":"Ratkin independent cloth tie"};
   m.mainTexture=ContentFinder<Texture2D>.Get("RatkinHair/detail",true);
   m.SetTexture("_NormalTex",ContentFinder<Texture2D>.Get("RatkinHair/normal",true));m.SetTexture("_ControlTex",ContentFinder<Texture2D>.Get("RatkinHair/control",true));
   m.SetVector("_Surface",new Vector4(.45f,i==0?.42f:.025f,6,i));m.SetVector("_AccessoryColor",new Vector4(.24f,.22f,.25f,1));m.SetVector("_ShadowTint",new Vector4(.52f,.48f,.60f,1));m.SetFloat("_DebugMode",0);mats[i]=m;
  }
  clothOutline.SetColor("_Color",new Color(.065f,.055f,.07f,1));Ready=true;
  Log.Message($"[RatkinHairPilot] READY vertices={n}; submeshes={subs}; tangents={mesh.tangents.Length}; source={SourceSha}; separate hair and cloth; 60k pilot, not final budget.");
 }
 catch(Exception error){Ready=false;AssetCompatibility.Fault("hair asset","pilot.json",error);}
 }
 public static bool Draw(Pawn pawn,Matrix4x4 matrix,Material outline,MaterialPropertyBlock hairOutline,bool showOutline){
  if(HairAssetCatalog.Ready)return HairAssetCatalog.Draw(pawn,matrix,outline,hairOutline,showOutline);
  if(!Ready||pawn.story?.hairDef?.defName!="RK_side_tail")return false;
  var c=pawn.story.HairColor;hair.SetVector("_HairTone",new Vector4(c.r,c.g,c.b,1));
  if(showOutline){ElasticMotion52.Draw(mesh,matrix,outline,0,null,0,hairOutline);ElasticMotion52.Draw(mesh,matrix,outline,0,null,1,clothOutline);DrawCalls+=2;}
  ElasticMotion52.Draw(mesh,matrix,mats[0],0,null,0,hair);ElasticMotion52.Draw(mesh,matrix,mats[1],0,null,1);DrawCalls+=2;return true;
 }
}
