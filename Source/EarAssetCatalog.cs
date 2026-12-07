using System.Text.Json;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// One shared pair, one tiny pose record per HairDef. No scene mesh queries,
// geometry copies, per-frame searches or camera-facing rotations.
static class EarAssetCatalog {
 sealed class Fit {public string hair{get;set;}public string hairSHA256{get;set;}public string hairRevision{get;set;}public string headRevision{get;set;}public string earRevision{get;set;}public bool compatible{get;set;}public string visualReview{get;set;}public float[] hairTranslation{get;set;}public Ear[] ears{get;set;}}
 sealed class Ear {public float[] correction{get;set;}public float[][] rigidMatrix{get;set;}}
 sealed class Manifest {public string algorithm{get;set;}public string variant{get;set;}public string headRevision{get;set;}public string earRevision{get;set;}public float[] bareLeftTranslation{get;set;}public string[] meshHashes{get;set;}public Fit[] results{get;set;}}
 sealed class Loaded {public Matrix4x4 Left,Right,Hair;public string Sha,HairRevision,HeadRevision,EarRevision,Key;}
 sealed class Asset {public string Variant;public Loaded Bare;public readonly Dictionary<string,Loaded> Fits=new(StringComparer.Ordinal);public readonly Mesh[] Meshes=new Mesh[2];public readonly Material[] Materials=new Material[2];public readonly Vector3[] Pivots=new Vector3[2];public readonly float[] Heights=new float[2];}
 static readonly Dictionary<string,Asset> assets=new(StringComparer.Ordinal);
 public static readonly Dictionary<int,EarSides> LastDrawn=new();
 public static readonly Dictionary<int,EarRenderRoute> LastRoute=new();
 public sealed record Placement(string Key,string Variant,string Hair,string HairRevision,string HeadRevision,string EarRevision,int Side,float[] Offset,float[] WorldCenter,float[] Pose);
 public static readonly Dictionary<(int,int),Placement> LastPlacement=new();
 public static readonly Dictionary<(int,int),Vector4> LastCoatTone=new();
 public static bool Requested=>!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinroundears") || GenCommandLine.CommandLineArgPassed("ratkinearvariants");
 public static bool Ready{get;private set;}
 public static int DrawCalls;
 static Material earOutline;
 static Matrix4x4 Offset(float[] v)=>Matrix4x4.Translate(new Vector3(-v[0],v[2],-v[1])*.46f);
 static Matrix4x4 Pose(Ear e){
  if(e.rigidMatrix==null){if(e.correction?.Length!=3||e.correction.Any(v=>!float.IsFinite(v)))throw new Exception("Invalid ear translation");return Offset(e.correction);}
  var rows=e.rigidMatrix;if(rows.Length!=4||rows.Any(r=>r?.Length!=4||r.Any(v=>!float.IsFinite(v))))throw new Exception("Invalid ear pose matrix");
  var m=Matrix4x4.identity;for(int i=0;i<4;i++)for(int j=0;j<4;j++)m[i,j]=rows[i][j];
  if(Math.Abs(m.m30)+Math.Abs(m.m31)+Math.Abs(m.m32)+Math.Abs(m.m33-1)>1e-5)throw new Exception("Invalid ear affine row");
  for(int i=0;i<3;i++)for(int j=0;j<3;j++){float dot=0;for(int k=0;k<3;k++)dot+=m[k,i]*m[k,j];if(Math.Abs(dot-(i==j?1:0))>1e-5)throw new Exception("Ear pose must remain rigid");}
  float determinant=m.m00*(m.m11*m.m22-m.m12*m.m21)-m.m01*(m.m10*m.m22-m.m12*m.m20)+m.m02*(m.m10*m.m21-m.m11*m.m20);
  if(determinant<.9999f)throw new Exception("Ear pose reflection is not allowed");
  var b=Matrix4x4.identity;b.m00=-.46f;b.m11=0;b.m12=.46f;b.m21=-.46f;b.m22=0;
  return b*m*b.inverse;
 }
 public static void Init(){
  if(!Requested)return;
  LoadOne("Round");
  if((!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinearvariants")))foreach(var v in new[]{"Lowland","Snow","Rock","Bat"})LoadOne(v);
  Ready=assets.Count>0;Log.Message("[RatkinMouseEars] READY types="+string.Join(",",assets.Keys)+"; shared type meshes; per-side HAR visibility; no runtime geometry queries.");
 }
 static void LoadOne(string variant){try{Load(variant);}catch(Exception error){AssetCompatibility.Fault("ear asset",variant,error);}}
 static void Load(string variant){
  string root=Path.Combine(PlaybackMod.Pack.RootDir,"EarAssets");
  if(variant!="Round")root=Path.Combine(root,variant);
  var asset=new Asset{Variant=variant};var fits=asset.Fits;var meshes=asset.Meshes;var materials=asset.Materials;
  var manifest=JsonSerializer.Deserialize<Manifest>(File.ReadAllText(Path.Combine(root,"fits.json")));
  if((manifest.algorithm!="symmetric-height42-v2"&&manifest.algorithm!="symmetric-buried-cut-v4"&&manifest.algorithm!="symmetric-complete-root42-v7"&&manifest.algorithm!="symmetric-ear-angle42-v14")||manifest.variant!=variant||manifest.headRevision!=PlaybackMod.Catalog.headFitRevision){AssetCompatibility.Note("ear asset",variant,null);return;}
  foreach(var e in manifest.results){try{
   // Explicit disposable position-mapping fixture. This never grants visual
   // approval or changes the production acceptance flag in the asset manifest.
   bool candidateFixture=ProductionOnly.Inactive&&GenCommandLine.CommandLineArgPassed("ratkinearpositioncandidates")&&GenFilePaths.SaveDataFolderPath.Contains("ratkin-face-playback-");
   if(!e.compatible||(e.visualReview!="agent-reviewed-colored-multi-angle"&&!candidateFixture))continue;
   if(e.headRevision!=manifest.headRevision||e.earRevision!=manifest.earRevision||string.IsNullOrEmpty(e.hairRevision)||e.ears?.Length!=2)continue;
   var left=Pose(e.ears[0]);var right=Pose(e.ears[1]);var reflection=Matrix4x4.Scale(new Vector3(-1,1,1));var mirrored=reflection*left*reflection;
   for(int i=0;i<4;i++)for(int j=0;j<4;j++)if(Math.Abs(mirrored[i,j]-right[i,j])>1e-5)throw new Exception("Asymmetric ear placement "+e.hair);
   if(e.hairTranslation?.Length!=3||e.hairTranslation.Any(x=>x!=0))throw new Exception("Height42 hair transforms must be baked once");
   var fit=new Loaded{Sha=e.hairSHA256,HairRevision=e.hairRevision,HeadRevision=e.headRevision,EarRevision=e.earRevision,Key=variant+"/"+e.hair+"/"+e.hairRevision+"/"+e.headRevision+"/"+e.earRevision,Left=left,Right=right,Hair=Matrix4x4.identity};
   fits.Add(e.hair,fit);
   }catch(Exception error){AssetCompatibility.Fault("ear asset",variant+"/"+e?.hair,error);}
  }
  for(int side=0;side<2;side++){
   string name="RK_"+variant+"Ear_"+(side==0?"L":"R");string meshPath=Path.Combine(root,name+".rke");
   if(manifest.meshHashes?.Length!=2||Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(meshPath))).ToLowerInvariant()!=manifest.meshHashes[side])throw new Exception("Ear geometry revision mismatch "+name);
   using var br=new BinaryReader(File.OpenRead(meshPath));
   if(br.ReadInt32()!=0x524B4531)throw new Exception("Invalid ear mesh");int count=br.ReadInt32();if(count<1||count>50000)throw new Exception("Invalid ear vertex count");
   Vector3[] V(){var a=new Vector3[count];for(int i=0;i<count;i++)a[i]=new(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());return a;}
   var v=V();var n=V();var uv=new Vector2[count];for(int i=0;i<count;i++)uv[i]=new(br.ReadSingle(),br.ReadSingle());
   int len=br.ReadInt32();if(len<3||len>100000||len%3!=0)throw new Exception("Invalid ear index count");var tri=new int[len];for(int i=0;i<len;i++){tri[i]=br.ReadInt32();if(tri[i]<0||tri[i]>=count)throw new Exception("Invalid ear index");}
   for(int i=0;i<len;i+=3)(tri[i+1],tri[i+2])=(tri[i+2],tri[i+1]);
   if(br.BaseStream.Position!=br.BaseStream.Length)throw new Exception("Trailing ear mesh data");
   var mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.vertices=v;mesh.normals=n;mesh.uv=uv;mesh.SetTriangles(tri,0);mesh.RecalculateBounds();meshes[side]=mesh;
   float low=v.Min(p=>p.y),high=v.Max(p=>p.y);var roots=v.Where(p=>p.y<=low+(high-low)*.12f).ToArray();var pivot=Vector3.zero;foreach(var point in roots)pivot+=point;asset.Pivots[side]=pivot/roots.Length;asset.Heights[side]=high-low;
   var detail=ContentFinder<Texture2D>.Get("RatkinMouseEars/"+name+"/detail",false);
   var mask=ContentFinder<Texture2D>.Get("RatkinMouseEars/"+name+"/mask",false);
   if(detail==null||mask==null)throw new InvalidDataException("Missing ear detail or mask");
   var mat=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinMouseEar").Shader){name=name+" animal material",mainTexture=detail};mat.SetTexture("_MaskTex",mask);materials[side]=mat;
  }
  // Each ear mesh has its own scalp attachment. Hair fits remain independently authored.
  var bare=manifest.bareLeftTranslation;
  var bareLeft=bare is {Length:3}?new Vector3(bare[0],bare[1],bare[2]):Vector3.zero;
  if(bare is {Length:3}&&bare.All(float.IsFinite)&&bareLeft.magnitude<=Math.Min(asset.Heights[0],asset.Heights[1])){
   asset.Bare=new Loaded{Key=variant+"/<bare>",HeadRevision=manifest.headRevision,EarRevision=manifest.earRevision,
    Left=Matrix4x4.Translate(bareLeft),Right=Matrix4x4.Translate(new Vector3(-bareLeft.x,bareLeft.y,bareLeft.z)),Hair=Matrix4x4.identity};
  }else AssetCompatibility.Note("ear asset",variant+"/<bare>",null);
  assets.Add(variant,asset);
 }
 static Loaded CompatibleFit(Asset asset,string hair){
  if(hair==null)return asset.Bare;
  return asset.Fits.TryGetValue(hair,out var fit)&&HairAssetCatalog.SourceHash(hair)==fit.Sha&&
   HairAssetCatalog.PlacementRevision(hair)==fit.HairRevision&&PlaybackMod.Catalog.headFitRevision==fit.HeadRevision?fit:null;
 }
 static Loaded Find(Pawn p,out Asset asset){
  asset=null;
  if(!Ready)return null;
  string hair=HairAssetCatalog.Selected(p);
  string requested=EarSourceVisibility.Variant(p)??EarSourceVisibility.ExpectedVariant(p);
  if(requested!=null&&assets.TryGetValue(requested,out asset)&&CompatibleFit(asset,hair) is {} native)return native;
  return Replacement(p,requested,hair,out asset);
 }
 static Loaded Replacement(Pawn p,string requested,string hair,out Asset asset){
  string selected=AssetCompatibility.Pick(p.thingIDNumber,"ears",requested,hair??"<bare>",assets.Keys,name=>CompatibleFit(assets[name],hair)!=null);
  if(selected==null){asset=null;return null;}
  asset=assets[selected];return CompatibleFit(asset,hair);
 }
 static Loaded Find(Pawn p)=>Find(p,out _);
 static Loaded BookFit(Pawn pawn,out Asset asset){
  asset=null;
  if(!Ready || !assets.TryGetValue(EarSourceVisibility.ExpectedVariant(pawn),out asset))return null;
  return CompatibleFit(asset,pawn.story.hairDef?.defName);
 }
 internal static bool BookHairFit(Pawn pawn,out Matrix4x4 matrix){
  var fit=BookFit(pawn,out _);matrix=fit?.Hair??Matrix4x4.identity;return fit!=null;
 }
 internal static bool BookEar(Pawn pawn,int side,out Mesh mesh,out Material material,out Matrix4x4 local){
  mesh=null;material=null;local=Matrix4x4.identity;
  var fit=BookFit(pawn,out var asset);if(fit==null)return false;
  local=side==0?fit.Left:fit.Right;mesh=asset.Meshes[side];material=asset.Materials[side];
  return mesh!=null && material!=null;
 }
 public static bool HasFit(Pawn p)=>Find(p)!=null;
 internal static IEnumerable<Matrix4x4> FinalHairBindings(string hair){
  yield return Matrix4x4.identity;
  if(!Requested||!Ready)yield break;
  foreach(var asset in assets.Values)if(CompatibleFit(asset,hair) is {} fit)yield return Matrix4x4.identity*fit.Hair;
 }
 public static Matrix4x4 HairMatrix(Pawn p,Matrix4x4 m){var f=Find(p);return f==null?m:m*f.Hair;}
 public static void DrawSide(Pawn p,int side,EarSides shown,Matrix4x4 matrix,Material outline,MaterialPropertyBlock hair,bool drawOutline){
  var required=side==0?EarSides.Left:EarSides.Right;if((shown&required)==0)return;
  var fit=Find(p,out var asset);if(fit==null)return;var local=HeadwearRuntime59.EarPose(p,side,side==0?fit.Left:fit.Right,asset.Variant);matrix*=local;
  var meshes=asset.Meshes;var materials=asset.Materials;
  matrix*=BodyPartMotion.EarPose(p,side,asset.Pivots[side],asset.Heights[side]);RatkinEmotes.IncludeHead(meshes[side],matrix);
  if(ProductionOnly.Inactive){var center=matrix.MultiplyPoint3x4(meshes[side].bounds.center);var pose=new float[16];for(int i=0;i<4;i++)for(int j=0;j<4;j++)pose[i*4+j]=local[i,j];LastPlacement[(p.thingIDNumber,side)]=new(fit.Key,EarSourceVisibility.Variant(p),p.story?.hairDef?.defName,fit.HairRevision,fit.HeadRevision,fit.EarRevision,side,new[]{local.m03,local.m13,local.m23},new[]{center.x,center.y,center.z},pose);}
  if(drawOutline){
   // Independent material: changing ear width must not mutate the shared
   // character/hair outline while queued draw calls still reference it.
   if(earOutline==null){earOutline=new Material(outline){name="Ear dedicated bold outline"};earOutline.SetColor("_Color",new Color(.12f,.06f,.045f,1));}
   float pixel=2f*Verse.Find.CameraDriver.RootSize/Math.Max(1,Screen.height);
   earOutline.SetFloat("_Width",Mathf.Clamp(pixel*2.6f,.0035f,.012f));
   ElasticMotion52.Draw(meshes[side],matrix,earOutline,0);DrawCalls++;
  }
  // Reuse this pawn's existing hair property block. Do not mutate the shared
  // ear material, cache a skin tint, or allocate a new block on every draw.
  if(ProductionOnly.Inactive)LastCoatTone[(p.thingIDNumber,side)]=hair.GetVector("_HairTone");
  ElasticMotion52.Draw(meshes[side],matrix,materials[side],0,null,0,hair);DrawCalls++;
 }
}
