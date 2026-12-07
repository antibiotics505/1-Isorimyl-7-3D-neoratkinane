using System.Text.Json;
using UnityEngine;
using Verse;
using RimWorld;
namespace RatkinFacePlaybackTest;

// Runtime mapping is read-only with respect to Pawn.story. Tests set fixtures separately.
[StaticConstructorOnStartup]
static class HairAssetCatalog {
 sealed class Entry {public string hairDef{get;set;}public string mesh{get;set;}public string textures{get;set;}public string authoredTextures{get;set;}public bool hairRoughnessFromControl{get;set;}public string sourceSha256{get;set;}public string placementRevision{get;set;}public string meshSHA256{get;set;}public float[] accessoryColor{get;set;}public volatile FinalHairStyle59 finalStyle;public volatile Mesh loaded;public volatile string loadError;public int reportedSession=-1;public Material[] materials,authoredMaterials;}
 static readonly Dictionary<string,Entry> entries=new(StringComparer.Ordinal);
 static readonly MaterialPropertyBlock hair=new(),clothOutline=new();
 public static readonly Dictionary<int,string> DrawnHairByPawn=new();
 public static bool Ready{get;private set;}public static int DrawCalls;
 static int debugMode;
 static bool authoredComparison=true;
 // Review toggle only selects cached material sets; it never loads textures.
 public static void SetAuthoredComparison(bool enabled){authoredComparison=enabled;}
 public static void SetDebug(int mode){if(mode==debugMode)return;debugMode=mode;foreach(var e in entries.Values){if(e.materials!=null)foreach(var m in e.materials)m.SetFloat("_DebugMode",mode);if(e.authoredMaterials!=null)foreach(var m in e.authoredMaterials)m.SetFloat("_DebugMode",mode);}}
 public static string[] HairDefs=>entries.Keys.ToArray();
 internal static IEnumerable<string> RegisteredStyles=>entries.Keys;
 public static bool Has(string def)=>def!=null&&entries.ContainsKey(def);
 public static string SourceHash(string def)=>def!=null&&entries.TryGetValue(def,out var e)?e.sourceSha256:null;
 public static string MeshHash(string def)=>def!=null&&entries.TryGetValue(def,out var e)?e.meshSHA256:null;
 public static string PlacementRevision(string def)=>def!=null&&entries.TryGetValue(def,out var e)?e.placementRevision:null;
 public static void Init(){
  string dir=Path.Combine(PlaybackMod.Pack.RootDir,"HairAssets");
  Entry[] list;
  try{list=JsonSerializer.Deserialize<Entry[]>(File.ReadAllText(Path.Combine(dir,"catalog.json")))??throw new InvalidDataException("Missing hair catalog");}
  catch(Exception error){AssetCompatibility.Fault("hair asset","catalog.json",error);return;}
  foreach(var e in list){try{
   if(DefDatabase<HairDef>.GetNamedSilentFail(e.hairDef)==null)throw new Exception("Unknown HairDef "+e.hairDef);
   if(Path.GetFileName(e.mesh)!=e.mesh||!File.Exists(Path.Combine(dir,e.mesh)))throw new Exception("Invalid hair asset "+e.hairDef);
   if(e.meshSHA256!=null){
    using var stream=File.OpenRead(Path.Combine(dir,e.mesh));
    if(!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)),e.meshSHA256,StringComparison.OrdinalIgnoreCase))
     throw new InvalidDataException("Hair geometry revision mismatch");
   }
   if(e.hairRoughnessFromControl&&string.IsNullOrWhiteSpace(e.authoredTextures))throw new Exception("Hair roughness requires authoredTextures "+e.hairDef);
   if(e.accessoryColor!=null&&(e.accessoryColor.Length!=3||e.accessoryColor.Any(v=>!float.IsFinite(v))))throw new InvalidDataException("Invalid accessory colour");
   var textureRoot=e.authoredTextures??e.textures;
   foreach(string channel in new[]{"detail","normal","control"})if(ContentFinder<Texture2D>.Get(textureRoot+"/"+channel,false)==null)
    throw new InvalidDataException("Missing hair texture "+channel);
   entries.Add(e.hairDef,e);
   }catch(Exception error){AssetCompatibility.Fault("hair asset",e?.hairDef,error);}
  }
  clothOutline.SetColor("_Color",new Color(.065f,.055f,.07f,1));Ready=entries.Count>0;
  Log.Message($"[RatkinHairCatalog] READY {entries.Count} HairDefs; automatic Pawn.story.hairDef/HairColor; meshes loaded once on demand.");
 }
 static void Load(Entry e){
  if(e.loaded!=null)return;
  var parsed=ParseHairBinary(File.ReadAllBytes(Path.Combine(PlaybackMod.Pack.RootDir,"HairAssets",e.mesh)),e.hairDef,e.meshSHA256);
  var mesh=new Mesh{name=e.hairDef,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  mesh.vertices=parsed.Vertices;mesh.normals=parsed.Normals;mesh.uv=parsed.Uv;mesh.tangents=parsed.Tangents;mesh.subMeshCount=parsed.Slots.Length;
  for(int s=0;s<parsed.Slots.Length;s++)mesh.SetTriangles(parsed.Slots[s],s);
  mesh.RecalculateBounds();FinalShellHair59.RegisterHair(mesh,parsed.Vertices,parsed.Slots,parsed.Normals,parsed.Uv,parsed.Tangents);e.finalStyle=new(e.hairDef,parsed.Sha256,mesh);
  e.loaded=mesh;Log.Message($"[RatkinHairCatalog] LOADED {e.hairDef}; vertices={parsed.Vertices.Length}; source={e.sourceSha256}");
 }
 internal readonly record struct ParsedHairBinary(Vector3[] Vertices,Vector3[] Normals,Vector2[] Uv,Vector4[] Tangents,int[][] Slots,string Sha256);
 internal static ParsedHairBinary ParseHairBinary(byte[] raw,string hairDef,string expectedSha256){
  string verified=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw));
  if(expectedSha256!=null&&!StringComparer.OrdinalIgnoreCase.Equals(expectedSha256,verified))
   throw new InvalidDataException("Hair geometry changed since registration");
  if(raw.Length<12)throw new EndOfStreamException("Truncated hair mesh "+hairDef);
  int pos=0;
  int ReadInt(){if(pos+4>raw.Length)throw new EndOfStreamException("Truncated hair mesh "+hairDef);int val=System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(pos,4));pos+=4;return val;}
  if(ReadInt()!=0x524B4831)throw new Exception("Invalid hair mesh "+hairDef);
  int n=ReadInt(),subs=ReadInt();if(n<1||n>500000||subs!=2)throw new Exception("Unexpected hair counts");
  bool fastLe=BitConverter.IsLittleEndian&&!System.Runtime.CompilerServices.RuntimeHelpers.IsReferenceOrContainsReferences<Vector3>()&&
   System.Runtime.CompilerServices.Unsafe.SizeOf<Vector3>()==12&&System.Runtime.CompilerServices.Unsafe.SizeOf<Vector2>()==8&&System.Runtime.CompilerServices.Unsafe.SizeOf<Vector4>()==16;
  Vector3[] ReadV3(){
   int bytes=checked(n*12);if(pos+bytes>raw.Length)throw new EndOfStreamException("Truncated hair mesh "+hairDef);
   var a=new Vector3[n];
   if(fastLe){System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector3>(raw.AsSpan(pos,bytes)).CopyTo(a);pos+=bytes;}
   else{for(int i=0;i<n;i++){float x=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos,4));float y=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos+4,4));float z=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos+8,4));a[i]=new(x,y,z);pos+=12;}}
   return a;
  }
  Vector2[] ReadV2(){
   int bytes=checked(n*8);if(pos+bytes>raw.Length)throw new EndOfStreamException("Truncated hair mesh "+hairDef);
   var a=new Vector2[n];
   if(fastLe){System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector2>(raw.AsSpan(pos,bytes)).CopyTo(a);pos+=bytes;}
   else{for(int i=0;i<n;i++){float x=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos,4));float y=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos+4,4));a[i]=new(x,y);pos+=8;}}
   return a;
  }
  Vector4[] ReadV4(){
   int bytes=checked(n*16);if(pos+bytes>raw.Length)throw new EndOfStreamException("Truncated hair mesh "+hairDef);
   var a=new Vector4[n];
   if(fastLe){System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector4>(raw.AsSpan(pos,bytes)).CopyTo(a);pos+=bytes;}
   else{for(int i=0;i<n;i++){float x=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos,4));float y=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos+4,4));float z=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos+8,4));float w=System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(pos+12,4));a[i]=new(x,y,z,w);pos+=16;}}
   return a;
  }
  var v=ReadV3();var normal=ReadV3();var uv=ReadV2();var tan=ReadV4();
  var fitSlots=new int[subs][];
  for(int s=0;s<subs;s++){
   int count=ReadInt();if(count<0||count>360000||count%3!=0)throw new Exception("Invalid hair indices");
   int bytes=checked(count*4);if(pos+bytes>raw.Length)throw new EndOfStreamException("Truncated hair mesh "+hairDef);
   var a=new int[count];
   if(BitConverter.IsLittleEndian){System.Runtime.InteropServices.MemoryMarshal.Cast<byte,int>(raw.AsSpan(pos,bytes)).CopyTo(a);pos+=bytes;}
   else{for(int i=0;i<count;i++)a[i]=ReadInt();}
   for(int i=0;i<count;i++)if((uint)a[i]>=(uint)n)throw new Exception("Invalid hair index");
   for(int i=0;i<count;i+=3)(a[i+1],a[i+2])=(a[i+2],a[i+1]);
   fitSlots[s]=a;
  }
  if(pos!=raw.Length)throw new Exception("Trailing hair data");
  return new(v,normal,uv,tan,fitSlots,verified);
 }
 // Headwear fitting can request geometry from ParallelPreRender. ContentFinder
 // stays on the render thread: Draw or the main-thread review snapshot only.
 static Material[] LoadMaterials(Entry e){
  bool authored=authoredComparison&&!string.IsNullOrWhiteSpace(e.authoredTextures);
  var cached=authored?e.authoredMaterials:e.materials;if(cached!=null)return cached;
  string textures=authored?e.authoredTextures:e.textures;
  var shader=DefDatabase<ShaderDef>.GetNamed("RatkinHairShared").Shader;
  var materials=new Material[2];for(int i=0;i<2;i++){
   var m=new Material(shader){name=e.hairDef+(i==0?" hair":" independent accessory")+(authored?" authored":"")};
   m.mainTexture=ContentFinder<Texture2D>.Get(textures+"/detail",true);
   m.SetTexture("_NormalTex",ContentFinder<Texture2D>.Get(textures+"/normal",true));m.SetTexture("_ControlTex",ContentFinder<Texture2D>.Get(textures+"/control",true));
   var ac=e.accessoryColor??new[]{.24f,.22f,.25f};m.SetVector("_Surface",new Vector4(.25f,i==0?.45f:.025f,3,i));m.SetVector("_AccessoryColor",new Vector4(ac[0],ac[1],ac[2],1));m.SetVector("_ShadowTint",new Vector4(.52f,.48f,.60f,1));m.SetFloat("_DebugMode",debugMode);
   m.SetFloat("_HairRoughnessFromControl",authored&&e.hairRoughnessFromControl&&i==0?1:0);materials[i]=m;
  }
  if(authored)e.authoredMaterials=materials;else e.materials=materials;
  Log.Message($"[RatkinHairCatalog] MATERIALS {e.hairDef}; authored={authored}; render-thread textures loaded");return materials;
 }
 // Call on the main thread. Sampling describes bound textures, not GPU texel readback.
 public static object ReviewMaterial(Pawn pawn){
  string def=pawn.story?.hairDef?.defName;if(!Ready||def==null||!entries.TryGetValue(def,out var e))return null;
  var materials=LoadMaterials(e);bool authored=authoredComparison&&!string.IsNullOrWhiteSpace(e.authoredTextures);
  string textures=authored?e.authoredTextures:e.textures;
  object Sampling(Texture texture)=>texture is Texture2D t?new{t.name,t.width,t.height,t.mipmapCount,filter=t.filterMode.ToString(),t.anisoLevel,gpuFormat=t.GpuTexture?.GetType().GetProperty("Format").GetValue(t.GpuTexture)?.ToString()}:null;
  return new{hairDef=def,requestedAuthored=authoredComparison,effectiveAuthored=authored,textureRoot=textures,legacyTextures=e.textures,authoredTextures=e.authoredTextures,roughnessDeclared=e.hairRoughnessFromControl,
   slots=materials.Select((m,i)=>new{slot=i,material=m.name,shader=m.shader.name,texturePath=textures+"/detail",normalPath=textures+"/normal",controlPath=textures+"/control",roughnessFromControl=m.GetFloat("_HairRoughnessFromControl"),mainSampling=Sampling(m.mainTexture),normalSampling=Sampling(m.GetTexture("_NormalTex")),controlSampling=Sampling(m.GetTexture("_ControlTex"))}).ToArray()};
 }
 internal static bool Empty(Pawn p)=>p.story?.hairDef==null||p.story.hairDef==HairDefOf.Bald;
 internal static string Selected(Pawn p)=>Selected(p,true);
 internal static FinalHairStyle59 FinalStyle(string id)=>id!=null&&Valid(id)?entries[id].finalStyle:null;
 static bool Valid(string id){
  int session=AssetCompatibility.Session;
   if(!entries.TryGetValue(id,out var entry))return false;
   if(entry.loaded!=null)return true;
   var error=entry.loadError;
   if(error==null){
    lock(entry){
     error=entry.loadError;
     if(error==null){
      try{Load(entry);return true;}
      catch(Exception failure){entry.loadError=error=failure.GetBaseException().Message;}
     }
    }
   }
   AssetCompatibility.ObserveCachedFault("hair asset",id,error,session,ref entry.reportedSession);
   return false;
 }
 static string Selected(Pawn p,bool allowReplacement){
  if(!Ready||Empty(p))return null;
  var requested=p.story.hairDef.defName;
  if(Valid(requested))return requested;
  if(!allowReplacement)return null;
  return AssetCompatibility.Pick(p.thingIDNumber,"hair",requested,"head",entries.Keys,Valid);
 }

 internal static bool BookHair(Pawn pawn,out Mesh mesh,out Material[] palette){
  mesh=null;palette=null;var id=Selected(pawn,false);if(id==null)return false;
  var e=entries[id];palette=LoadMaterials(e);mesh=e.loaded;return mesh!=null;
 }
 internal static Mesh LoadedFinalSource(Pawn pawn)=>pawn.story?.hairDef?.defName is {} id&&entries.TryGetValue(id,out var entry)?entry.loaded:null;
 internal static Mesh FinalSourceMesh(string id){
  if(!entries.TryGetValue(id,out var entry))return null;
  lock(entry){Load(entry);return entry.loaded;}
 }
 public static Mesh SourceMesh(Pawn pawn)=>Selected(pawn) is {} id?entries[id].loaded:null;
 public static bool Draw(Pawn pawn,Matrix4x4 matrix,Material outline,MaterialPropertyBlock hairOutline,bool showOutline)=>
  DrawCore(pawn,matrix,outline,hairOutline,showOutline,default,default,false);

 internal static bool DrawMotion(Pawn pawn,Matrix4x4 matrix,Material outline,MaterialPropertyBlock hairOutline,
  bool showOutline,System.Numerics.Vector3 motion,Matrix4x4 hairToBody)=>
  DrawCore(pawn,matrix,outline,hairOutline,showOutline,motion,hairToBody,true);

 static readonly MaterialPropertyBlock trimMotion=new();
 static bool DrawCore(Pawn pawn,Matrix4x4 matrix,Material outline,MaterialPropertyBlock hairOutline,bool showOutline,
  System.Numerics.Vector3 motion,Matrix4x4 hairToBody,bool animate){
  var def=Selected(pawn);if(def==null)return false;var e=entries[def];
  var materials=LoadMaterials(e);var drawMesh=HeadwearRuntime59.Hair(pawn,e.loaded);RatkinEmotes.IncludeHead(drawMesh,matrix);var c=pawn.story.HairColor;hair.SetVector("_HairTone",new Vector4(c.r,c.g,c.b,1));
  var pose=animate?HairMotionRuntime.Fit(pawn,drawMesh,motion,HeadwearRuntime59.HairPinHeight(pawn),hairToBody,Clothing59.FigureEnvelopes(pawn)):default;
  pose.Bind(hair);pose.Bind(hairOutline);pose.Bind(clothOutline);pose.Bind(trimMotion);
  int Submit(int slot,Material material,MaterialPropertyBlock properties){
   // Fitting may leave either catalog slot empty. Preserve the normal submission
   // route for other layouts and check the current mesh directly before each draw.
   if(drawMesh!=null&&drawMesh.subMeshCount==2&&drawMesh.GetIndexCount(slot)==0)return 0;
   ElasticMotion52.Draw(drawMesh,matrix,material,0,null,slot,properties);return 1;
  }
  if(showOutline){
   int outlined=Submit(0,outline,hairOutline)+Submit(1,outline,clothOutline);
   DrawCalls+=outlined;
  }
  int surfaces=Submit(0,HeadwearRuntime59.HairContactMaterial(pawn,materials[0]),hair)+Submit(1,materials[1],trimMotion);
  DrawCalls+=surfaces;
  default(HairMotionRuntime.Pose).Bind(hairOutline);
  DrawnHairByPawn[pawn.thingIDNumber]=def;return true;
 }
}
