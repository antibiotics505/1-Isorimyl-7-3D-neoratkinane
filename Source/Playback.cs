using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using SharedFigureRuntime.Contracts;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

public class MatInfo {public int id,kind;public string name,texture;public float[] color;public float unlit,alpha;public bool outline,blend,textureClip;}
public class MeshInfo {public int id,vertices,triangles;public string name,file,anchor;public bool dynamic;}
public class Manifest {public int version,frames,fps;public float scale;public string source,source_sha256,purpose;public MatInfo[] materials;public MeshInfo[] meshes;}
sealed class Part {
 public ModulePart module;
 public Mesh mesh;public Vector3[] basis,normals,points,currentNormals;public int[] previous=Array.Empty<int>(),materialIds;public string anchor;
 internal Bounds CachedBounds;
 internal string Name;
 internal Vector2[] CachedUv,CachedDetailUv;
 internal int[][] CachedNativeIndices;
 internal bool HasMesh=>mesh!=null;
 readonly int[][] triangles;
 byte[] encodedDelta=Array.Empty<byte>();
 internal static Bounds ComputeBounds(Vector3[] v){
  if(v==null||v.Length==0)return default;
  var min=v[0];var max=v[0];
  for(int i=1;i<v.Length;i++){var p=v[i];min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
  var b=new Bounds();b.SetMinMax(min,max);return b;
 }
 public Part(string file,MeshInfo info):this(File.OpenRead(file),info){}
 public Part(Stream source,MeshInfo info){
  using var br=new BinaryReader(source);if(br.ReadInt32()!=0x46504C31)throw new InvalidDataException("Wrong mesh format: "+info.name);
  int n=br.ReadInt32(),sub=br.ReadInt32();basis=ReadV3(br,n);normals=ReadV3(br,n);points=(Vector3[])basis.Clone();currentNormals=(Vector3[])normals.Clone();
  var uv=new Vector2[n];for(int i=0;i<n;i++)uv[i]=new(br.ReadSingle(),br.ReadSingle());
  var ink=new Vector2[n];for(int i=0;i<n;i++)ink[i]=new(br.ReadSingle(),0);
  mesh=new Mesh{name=info.name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  mesh.vertices=points;mesh.normals=currentNormals;mesh.uv=uv;mesh.uv2=ink;mesh.subMeshCount=sub;
  materialIds=new int[sub];triangles=new int[sub][];for(int s=0;s<sub;s++){materialIds[s]=br.ReadInt32();int count=br.ReadInt32();int[] t=new int[count];for(int i=0;i<count;i++)t[i]=br.ReadInt32();for(int i=0;i<count;i+=3)(t[i+1],t[i+2])=(t[i+2],t[i+1]);triangles[s]=t;mesh.SetTriangles(t,s);}
  mesh.RecalculateBounds();anchor=info.anchor;
  Name=info.name;CachedBounds=mesh.bounds;CachedUv=uv;CachedDetailUv=ink;CachedNativeIndices=triangles;
 }
 // The pose owns its mutable streams. Its authored rest geometry is shared with the loaded body.
 internal Part(Part rest,string name){
  module=rest.module;anchor=rest.anchor;Name=name;basis=rest.basis;normals=rest.normals;
  points=new Vector3[basis.Length];currentNormals=new Vector3[normals.Length];
  materialIds=rest.materialIds;triangles=rest.triangles;CachedNativeIndices=triangles;
  CachedUv=rest.CachedUv;CachedDetailUv=rest.CachedDetailUv;CachedBounds=rest.CachedBounds;
 }
 public Part(Part source,Vector3[] fitted,Vector3[] fittedNormals,string name)
  :this(source,fitted,fittedNormals,name,source.CachedUv??source.mesh.uv,source.CachedDetailUv??source.mesh.uv2,source.triangles){}
 internal Part(Part source,Vector3[] fitted,Vector3[] fittedNormals,string name,Vector2[] uv,Vector2[] detailUv,int[][] topology)
  :this(source,fitted,fittedNormals,name,uv,detailUv,topology,materialize:true){}
 Part(Part source,Vector3[] fitted,Vector3[] fittedNormals,string name,Vector2[] uv,Vector2[] detailUv,int[][] topology,bool materialize){
  module=source.module;anchor=source.anchor;materialIds=source.materialIds;triangles=topology;
  basis=fitted;normals=fittedNormals;points=(Vector3[])basis.Clone();currentNormals=(Vector3[])normals.Clone();
  Name=name;CachedUv=uv;CachedDetailUv=detailUv;CachedNativeIndices=triangles;
  if(materialize){
   mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
   // The native host rebuilds engine storage on a vertex stream write. Assign
   // both UV channels before installing the material partitions.
   mesh.vertices=points;mesh.normals=currentNormals;mesh.uv=uv;mesh.uv2=detailUv;mesh.subMeshCount=triangles.Length;
   for(int s=0;s<triangles.Length;s++)mesh.SetTriangles(triangles[s],s);
   mesh.RecalculateBounds();
   CachedBounds=mesh.bounds;
  }else{
   CachedBounds=ComputeBounds(basis);
  }
 }
 internal static Part CreateResult(Part source,Vector3[] fitted,Vector3[] fittedNormals,string name,Vector2[] uv=null,Vector2[] detailUv=null,int[][] topology=null)=>
  new(source,fitted,fittedNormals,name,uv??source.CachedUv,detailUv??source.CachedDetailUv,topology??source.triangles,UnityData.IsInMainThread);
 internal void Rename(string name){Name=name;if(mesh!=null)mesh.name=name;}
 internal void EnsureMesh(){
  if(mesh!=null)return;
  var m=new Mesh{name=Name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  m.vertices=points;m.normals=currentNormals;m.uv=CachedUv;m.uv2=CachedDetailUv;m.subMeshCount=triangles.Length;
  for(int s=0;s<triangles.Length;s++)m.SetTriangles(triangles[s],s,false);
  m.RecalculateBounds();
  CachedBounds=m.bounds;
  mesh=m;
 }
 internal int[][] ReadNativeIndices(){
  if(CachedNativeIndices!=null)return CachedNativeIndices;
  int count=mesh.subMeshCount;
  var res=new int[count][];
  for(int s=0;s<count;s++)res[s]=mesh.GetIndices(s);
  CachedNativeIndices=res;
  return res;
 }
 internal int[][] Topology=>triangles;
 internal bool SameImmutableTopology(Part b)=>anchor==b.anchor&&basis.Length==b.basis.Length&&materialIds.SequenceEqual(b.materialIds)&&
  (CachedUv??mesh.uv).SequenceEqual(b.CachedUv??b.mesh.uv)&&triangles.Length==b.triangles.Length&&triangles.Select((t,i)=>t.SequenceEqual(b.triangles[i])).All(x=>x);
 internal Part SlicePose(Part endpoint,int[][] topology,float amount)=>new(this,endpoint,topology,amount);
 Part(Part source,Part endpoint,int[][] topology,float phase){
  module=source.module;anchor=source.anchor;materialIds=source.materialIds;
  var map=new int[source.basis.Length];Array.Fill(map,-1);var keep=new List<int>();
  triangles=new int[topology.Length][];
  for(int k=0;k<topology.Length;k++){var from=topology[k];var dst=new int[from.Length];for(int i=0;i<from.Length;i++){int j=from[i];
   if(map[j]<0){map[j]=keep.Count;keep.Add(j);}dst[i]=map[j];}triangles[k]=dst;}
  var uv0=source.CachedUv??source.mesh.uv;var uv20=source.CachedDetailUv??source.mesh.uv2;var uv=new Vector2[keep.Count];var uv2=new Vector2[keep.Count];
  basis=new Vector3[keep.Count];normals=new Vector3[keep.Count];
  for(int i=0;i<keep.Count;i++){int j=keep[i];basis[i]=Vector3.Lerp(source.basis[j],endpoint.basis[j],phase);
   var a=source.normals[j];var b=endpoint.normals[j];normals[i]=(a-b).sqrMagnitude<=1e-12f?a:Vector3.Lerp(a,b,phase).normalized;
   uv[i]=uv0[j];uv2[i]=uv20[j];}
  // Immutable shared preview; no per-pawn buffers or skin vertex uploads.
  points=basis;currentNormals=normals;
  Name=source.Name;CachedUv=uv;CachedDetailUv=uv2;CachedNativeIndices=triangles;
  if(UnityData.IsInMainThread){
   mesh=new Mesh{name=Name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
   mesh.vertices=basis;mesh.normals=normals;mesh.uv=uv;mesh.uv2=uv2;mesh.subMeshCount=triangles.Length;
   for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i,false);mesh.RecalculateBounds();
   CachedBounds=mesh.bounds;
  }else{
   CachedBounds=ComputeBounds(basis);
  }
 }
 static Vector3[] ReadV3(BinaryReader b,int n){var a=new Vector3[n];for(int i=0;i<n;i++)a[i]=new(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());return a;}
 public void Reset(){foreach(int i in previous){points[i]=basis[i];currentNormals[i]=normals[i];}previous=Array.Empty<int>();encodedDelta=Array.Empty<byte>();}
 public bool ReadDelta(BinaryReader br){
  int count=br.ReadInt32();var encoded=br.ReadBytes(checked(count*16));
  if(encoded.Length!=count*16)throw new EndOfStreamException("Incomplete animation delta");
  if(PlaybackMod.SkipUnchangedUploads&&encoded.AsSpan().SequenceEqual(encodedDelta)){PlaybackMod.UnchangedUploadsSkipped++;return false;}
  Reset();encodedDelta=encoded;
  using var data=new BinaryReader(new MemoryStream(encoded,false));
  previous=new int[count];for(int i=0;i<count;i++)previous[i]=data.ReadInt32();
  foreach(int i in previous)points[i]=basis[i]+new Vector3(data.ReadInt16()*.00001f,data.ReadInt16()*.00001f,data.ReadInt16()*.00001f);
  foreach(int i in previous)currentNormals[i]=(normals[i]+new Vector3(data.ReadInt16()/16000f,data.ReadInt16()/16000f,data.ReadInt16()/16000f)).normalized;
  return true;
 }
 public void Upload(){
  mesh.vertices=points;mesh.normals=currentNormals;
  // Installed Waylith Mesh.RebuildEngineStorage reconstructs only compat submesh 0.
  // Restore the unchanged extra index ranges after vertex/normal uploads.
  int beforeRestore=mesh.subMeshCount;
  for(int s=1;s<triangles.Length;s++)mesh.SetTriangles(triangles[s],s,false);
  mesh.RecalculateBounds();
  CheckPartitions(beforeRestore);
 }
 internal void CheckPartitions(int? beforeRestore=null){
  if(mesh.subMeshCount!=triangles.Length)throw new Exception("Material partitions lost: "+mesh.name);
  for(int s=0;s<triangles.Length;s++)if(mesh.GetIndexCount(s)!=triangles[s].Length)throw new Exception("Index range changed: "+mesh.name);
  if(triangles.Length>1){
   PlaybackMod.PartitionChecks++;
   var counts=string.Join(",",triangles.Select(t=>t.Length));
   PlaybackMod.PartitionEvidence[mesh.name]=beforeRestore is int previousCount
    ?$"after vertex upload: {previousCount}; restored: {mesh.subMeshCount}; index counts: {counts}"
    :$"installed partitions: {mesh.subMeshCount}; index counts: {counts}";
  }
 }
}

[StaticConstructorOnStartup]
public partial class PlaybackMod:Mod {
 public static ModContentPack Pack;public static bool Ready,Enabled=true;public static Manifest Data;
 public static ModuleCatalog Catalog;
 // User default: show the retained sphere hands; toggle off for hidden-hand regression.
 public static bool ShowHands=true;
 public static int SkinMode=3;
 public static int SkinLightMode=0;
 public static float DownedHeadTuck=24;
 public const float CrawlHeadLift=20;
 public static float LastHeadPitch,LastPostureGaze;
 public static bool GroundHeadAllowed(FigureFrame f)=>!f.Dead&&!f.Carried&&f.Pawn.CurrentBed()==null;
 public static Matrix4x4 HeadPose(FigureFrame f){
  bool baby=BabyBody58.IsBaby(f.Pawn);
  var local=baby?BabyBody58.Head:ChildBody57.IsChild(f.Pawn)?ChildBody57.Head:Matrix4x4.identity;
  bool ground=GroundHeadAllowed(f);
  float pitch=ground&&f.Crawling&&!baby?-CrawlHeadLift:ground&&f.Lying&&!f.Crawling&&f.Pawn.Downed?(baby?18:DownedHeadTuck):0;
  LastHeadPitch=pitch;LastPostureGaze=ground&&!baby&&(f.Crawling||f.Lying&&f.Pawn.Downed)?.008f:0;
  if(pitch!=0){var neck=ChildBody57.AdultNeck;local*=Matrix4x4.Translate(neck)*Matrix4x4.Rotate(Quaternion.AngleAxis(pitch,Vector3.right))*Matrix4x4.Translate(-neck);}
  return f.Lying?BedRest.Head(f.Pawn,local):local;
 }
 public static bool ShowCharacterOutline=true;
 public static float OutlineScale=1;
 static Material silhouette,bodySilhouette,headSilhouette,mouthSilhouette,hairSilhouette;
 public static Color SkinOutlineColor(Color skin)=>new(skin.r*.24f,skin.g*.20f,skin.b*.18f,1);
 public static readonly MaterialPropertyBlock SkinOutlineProperties=new();
 public static float BodyOutlinePixels=2.1f;
 public static float HairOutlinePixels=2.1f;
 public static float HairOutlineMaxWidth=.016f;
 public static float HeadOutlineDepth=.10f;
 public static bool OutlineMouthPatch=true;
 static readonly MaterialPropertyBlock skinProperties=new();
 static readonly MaterialPropertyBlock hairProperties=new(),browProperties=new(),hairOutlineProperties=new();
 public static readonly Dictionary<int,Color> BrowOverrides=new();
 static bool IsSkin(int mid)=>Catalog.Roles[mid]=="skinBody"||Catalog.Roles[mid]=="skinFace";
 static float Linear(float v)=>v<=.04045f?v/12.92f:MathF.Pow((v+.055f)/1.055f,2.4f);
 // Keep the legacy observation surface; product readers use the current game boundary.
 public static readonly Dictionary<int,Matrix4x4> BodyFrames=new();
 static readonly System.WeakReference<Game> bodyFrameGame=new(null);
 static bool UseCurrentBodyFrames(){
  var game=Current.Game;
  if(game!=null&&bodyFrameGame.TryGetTarget(out var owner)&&ReferenceEquals(owner,game))return true;
  BodyFrames.Clear();
  bodyFrameGame.SetTarget(game);
  return game!=null;
 }
 internal static void ResetBodyFrames(){
  BodyFrames.Clear();
  bodyFrameGame.SetTarget(Current.Game);
 }
 internal static bool RememberBodyFrame(Pawn pawn,Matrix4x4 body){
  if(!UseCurrentBodyFrames())return false;
  BodyFrames[pawn.thingIDNumber]=body;
  return true;
 }
 internal static bool TryGetBodyFrame(Pawn pawn,out Matrix4x4 body){
  if(UseCurrentBodyFrames())return BodyFrames.TryGetValue(pawn.thingIDNumber,out body);
  body=default;
  return false;
 }
 public static int DrawCalls,MeshUpdates,LastFrame=-1,FramesRead;public static double MaxUpdateMs,TotalUpdateMs;
 public static bool SkipUnchangedUploads=true;public static int UnchangedUploadsSkipped;
 public static readonly Dictionary<int,int> DrawByPawn=new();
 public static readonly Dictionary<int,Vector3> FaceFocus=new();
 public static int PartitionChecks;public static readonly Dictionary<string,string> PartitionEvidence=new();
 public static readonly HashSet<int> TestPawns=new();
 static Part[] parts;static Material[] materials;static float[] opacity;static ZipArchive frames;
 internal static readonly bool ReviewSession = false;
 static FigureRegistrationV1 ratkinFigure;
 static void RegisterSharedFigure(ThingDef race){
  ratkinFigure=FigureRegistrationV1.Register(race,pawn=>Ready&&Enabled&&pawn.story!=null&&BodyProfile53.ReadyForRender(pawn),
   pawn=>Clothing59.Fallback(pawn)?FigureMode.Card:FigureMode.Human,DrawOwnedFigure);
 }
 internal static bool InScope(Pawn pawn) => ReviewSession ? TestPawns.Contains(pawn.thingIDNumber) : ratkinFigure?.Owns(pawn)==true;
 public PlaybackMod(ModContentPack pack):base(pack){
  Pack=pack; Preferences=LoadPreferences(pack); DailyActive=Preferences.Daily; GripActive=Preferences.Grip; EffectsActive=Preferences.Effects;
  
  LongEventHandler.ExecuteWhenFinished(InitWithCompatibleStereoisomer);
 }
 static void InitWithCompatibleStereoisomer(){
  if(!HasStereoisomerBehaviorContract()){
   Log.ErrorOnce("[RatkinFacePlayback] Stereoisomer does not provide the required apparel contact V1 contract. Install a compatible Stereoisomer package. The original renderer remains active.",unchecked((int)0xA97C9762));
   return;
  }
  Init();
 }
 // Probe only the published signature before JIT-compiling code that uses the new contracts.
 internal static bool HasStereoisomerBehaviorContract(){
  var contact=Type.GetType("SharedFigureRuntime.Contracts.ApparelContactV1, SharedFigureRuntime",throwOnError:false);
  var diagnostic=contact?.Assembly.GetType("SharedFigureRuntime.Contracts.RigidPoseDiagnosticV1",throwOnError:false);
  if(diagnostic==null)return false;
  var parameterTypes=new[]{typeof(object),typeof(Vector3[]),typeof(Vector3[]),typeof(int[]),typeof(int[]),
   typeof(IEnumerable<(object,Func<(Vector3[],int[])>)>),typeof(string),typeof(string),typeof(System.Threading.CancellationToken)};
  var method=contact.GetMethod("FitRigid",BindingFlags.Public|BindingFlags.Static,null,parameterTypes,null);
  var result=typeof(ValueTuple<,,,,>).MakeGenericType(typeof(Vector3[]),typeof(Vector3[]),diagnostic.MakeArrayType(),typeof(bool),typeof(string));
  return method?.ReturnType==result;
 }
 static void Init(){try{
  var figureRace=BodyProfile53.FigureRace();if(figureRace==null)return;
  if(!typeof(Api).GetMethods().Any(m=>m.Name==nameof(Api.AddFigureHook)))throw new MissingMethodException("IsoRim.AddFigureHook");
  string path=Path.Combine(Pack.RootDir,"Playback");
  Data=JsonSerializer.Deserialize<Manifest>(File.ReadAllText(Path.Combine(path,"manifest.json")),new JsonSerializerOptions{IncludeFields=true});
  Catalog=ModuleCatalog.Load(path,Data);
  materials=new Material[Data.materials.Length];opacity=new float[materials.Length];
  foreach(var m in Data.materials){
   string def=m.outline?"RatkinPlaybackOutline":m.blend?"RatkinPlaybackAlpha":"RatkinPlaybackSolid";
   var shader=DefDatabase<ShaderDef>.GetNamed(def).Shader;if(shader==null)throw new Exception("Missing shader "+def);
   var mat=new Material(shader){name=m.name};
   mat.SetColor("_Color",new Color(m.color[0],m.color[1],m.color[2],m.color[3]));mat.SetFloat("_Kind",m.kind);mat.SetFloat("_Unlit",m.unlit);mat.SetFloat("_Opacity",m.alpha);mat.SetVector("_UvST",new Vector4(0,0,1,1));
   mat.SetFloat("_ClipTexture",m.textureClip?1:0);
   mat.SetFloat("_HasTexture",m.texture==null?0:1);if(m.texture!=null){var tex=ContentFinder<Texture2D>.Get(m.texture,true);if(tex==null)throw new Exception("Missing texture "+m.texture);mat.mainTexture=tex;}
   bool body=Catalog.Roles[m.id]=="skinBody";
   bool skin=IsSkin(m.id);
   mat.SetFloat("_Skin",skin?(body?2:1):0);mat.SetFloat("_SkinMode",SkinMode);
   mat.SetFloat("_SkinLightMode",SkinLightMode);
   if(skin){var control=ContentFinder<Texture2D>.Get(body?"FacePlayback/body-skin43-control":"FacePlayback/face-skin43-control",true);if(control==null)throw new Exception("Missing stage43 skin control map");mat.SetTexture("_SkinControl",control);}
   mat.SetFloat("_RecolorKind",Catalog.Roles[m.id]=="brow"?1:Catalog.Roles[m.id]=="hair"?2:0);
   if(body){mat.mainTexture=ContentFinder<Texture2D>.Get("FacePlayback/body-skin-masks",true);if(mat.mainTexture==null)throw new Exception("Missing packed skin mask");mat.SetFloat("_HasTexture",2);}
   materials[m.id]=mat;
  }
  SetPaleSweat(true);
  parts=Data.meshes.Select(m=>new Part(PlaybackMeshRecovery.Open(path,Catalog.Parts[m.id]),m){module=Catalog.Parts[m.id]}).ToArray();
  BodyRefinement48.Init(parts,materials);
  BodyVariants53.Init(parts,materials);
  SweatPlacement.Init(parts);
  HairMaterialPilot.Init();
  EarAssetCatalog.Init();
  BodyPartMotion.Init();
  HandPoses.Init(parts,materials);
  TailRuntime.Init();
  silhouette=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinCharacterSilhouette").Shader){name="Character warm silhouette"};
  silhouette.SetColor("_Color",SkinOutlineColor(new Color(1,.79f,.68f,1)));
  silhouette.SetFloat("_DepthPush",.10f);
  // A separate material prevents later hair-width changes from affecting queued skin draws.
  bodySilhouette=new Material(silhouette){name="Character same-color bold silhouette"};
  hairSilhouette=new Material(silhouette){name="Hair dedicated same-color clear silhouette"};
  headSilhouette=new Material(silhouette){name="Head same-color silhouette"};
  mouthSilhouette=new Material(silhouette){name="Mouth skin silhouette with protected aperture"};
  mouthSilhouette.SetFloat("_MouthPatch",1);
  frames=ZipFile.OpenRead(Path.Combine(path,Catalog.framesFile));if(frames.Entries.Count!=Data.frames)throw new Exception("Incomplete animation cache");
  ApplyFrame(0);FaceLive47.Init(parts,materials);
  FinalHeadPlacements59.LoadHeads(FaceLive47.FinalNeutralHeads(parts));
  var h=new Harmony("rimmod.ratkinface.playbacktest");VomitEmote.Install(h);InnerApparelPopup.Install(h);SocialEmotes.Install(h);NativeChatReplacement.Install(h);RatkinEmotes.InstallAtlasReload(h);EmoteComposite.Install(h);UnsupportedParts.Install(h);if(Preferences?.Emotes==true)RatkinEmotes.Prepare();BodyProfile53.Init(h);RigidClothingFit59.Provider=figureRace;Clothing59.Init(h);DyeInitialize59.Install(h);Ready=true;
  if(Clothing59.Enabled)Clothing59.RegisterSharedApparel(figureRace);
  if(ReviewSession)Api.AddFigureHook(DrawOwnedFigure);
  else try{RegisterSharedFigure(figureRace);}catch(Exception e){AssetCompatibility.Fault("figure","pawn figure selection",e);}
  try{WeaponEquipment59.RegisterSharedInventoryMount(figureRace);WeaponEquipment59.Init(h);}catch(Exception e){AssetCompatibility.Fault("weapon asset","equipment",e);}
  Log.Message($"[RatkinFacePlayback] READY API={AssetCompatibility.HostVersion}; meshes={parts.Length}; triangles={Data.meshes.Sum(m=>m.triangles)}; frames={Data.frames}; source={Data.source_sha256}. Authored playback, not live FA selection.");
 }catch(Exception e){Ready=false;Log.Error("[RatkinFacePlayback] Disabled before replacing original renderer: "+e);}}
 public static void SetEnabled(bool value){if(Enabled==value)return;Enabled=value;ratkinFigure?.Refresh();}
 public static void SetSkinMode(int mode){SkinMode=mode;foreach(var m in materials)m.SetFloat("_SkinMode",mode);}
 public static void SetSkinLightMode(int mode){SkinLightMode=mode;foreach(var m in materials)m.SetFloat("_SkinLightMode",mode);}
 public static void SetPaleSweat(bool pale)=>SweatAppearance.Apply(materials,Data.materials,pale);
 public static void SetInterfaceFix(bool enabled){foreach(var m in materials)m.SetFloat("_InterfaceFix",enabled?1:0);BodyVariants53.Diagnostic("_InterfaceFix",enabled?1:0);}
 public static void SetSkinDebug(int mode){foreach(var m in materials)m.SetFloat("_DebugSkin",mode);BodyVariants53.Diagnostic("_DebugSkin",mode);}
 public static void SetNeckFix(bool enabled){foreach(var m in materials)m.SetFloat("_NeckFix",enabled?1:0);BodyVariants53.Diagnostic("_NeckFix",enabled?1:0);}
 public static void ApplyFrame(int frame){
  if(frame==LastFrame)return;var sw=Stopwatch.StartNew();
  var changed=new HashSet<int>();var present=new HashSet<int>();
  using var st=frames.GetEntry(frame.ToString("D4")).Open();using var br=new BinaryReader(st);
  int count=br.ReadInt32(),uCount=br.ReadInt32();float[] u=new float[uCount];for(int i=0;i<u.Length;i++)u[i]=br.ReadSingle();
  for(int i=0;i<materials.Length;i++){
   int j=3+i*5;materials[i].SetVector("_UvST",new Vector4(u[j],u[j+1],u[j+2],u[j+3]));opacity[i]=u[j+4];materials[i].SetFloat("_Opacity",opacity[i]);materials[i].SetVector("_Expression",new Vector4(u[0],u[1],u[2],0));
  }
  for(int p=0;p<count;p++){int id=br.ReadInt32();present.Add(id);if(parts[id].ReadDelta(br))changed.Add(id);}
  // Absent records return to Basis. Exact encoded equality is the only skip
  // condition; animated sweat/morphs still upload every changed source sample.
  for(int i=0;i<parts.Length;i++)if(!present.Contains(i)&&parts[i].previous.Length>0){parts[i].Reset();changed.Add(i);}
  foreach(int id in changed){parts[id].Upload();MeshUpdates++;}
  LastFrame=frame;FramesRead++;TotalUpdateMs+=sw.Elapsed.TotalMilliseconds;MaxUpdateMs=Math.Max(MaxUpdateMs,sw.Elapsed.TotalMilliseconds);
 }
 internal static void SubmitFigureSurface(Part p,Part surfacePart,Mesh drawMesh,Part lidStaticHead,
     FaceLive47.State face,Matrix4x4 matrix,MaterialPropertyBlock skin,MaterialPropertyBlock brow,
     MaterialPropertyBlock hair,bool mapMotion){
  for(int i=0;i<p.materialIds.Length;i++){
   int mid=p.materialIds[i];if(opacity[mid]<=.025f)continue;
   var mat=BodyVariants53.MaterialFor(surfacePart,FaceLive47.MaterialFor(p,i,face,materials[mid]));
   if(mapMotion)mat=BreastMotion54.MaterialFor(surfacePart,mat);
   var block=FaceLive47.Properties(p,face,IsSkin(mid)?skin:Catalog.Roles[mid]=="brow"?brow:Catalog.Roles[mid]=="hair"?hair:null);
   if(mapMotion){
    block=BreastMotion54.Properties(surfacePart,block);
    ElasticMotion52.Draw(drawMesh,JellyEyes47.Matrix(p,face,matrix),mat,0,null,i,block);
    if(lidStaticHead!=null)ElasticMotion52.Draw(lidStaticHead.mesh,matrix,mat,0,null,i,block);
   }else{
    Graphics.DrawMesh(drawMesh,JellyEyes47.Matrix(p,face,matrix),mat,0,null,i,block);
    if(lidStaticHead!=null)Graphics.DrawMesh(lidStaticHead.mesh,matrix,mat,0,null,i,block);
   }
  }
 }
 // Observe equipment after this provider has hidden the original body in the same figure pass.
 static void DrawOwnedFigure(FigureFrame frame){
  Draw(frame);
  if(WeaponEquipment59.Enabled)WeaponEquipment59.ObserveTakenOverFigure(frame);
 }
 static void Draw(FigureFrame f){
  BedRest.BeginFigure(f.Pawn);
  if(!Ready||!Enabled||ReviewSession&&!InScope(f.Pawn))return;
  try{
   if(BodyProfile53.Enabled&&!BodyProfile53.Read(f.Pawn).Ready)return;
   if(!Clothing59.CanDraw(f.Pawn))return;
   using var ownedShadow=FaceSelfShadowOwners.Enter(f.Pawn);
   HeadwearRuntime59.Begin(f);
   var tailState=TailRuntime.Requested?TailSourceVisibility.Read(f):null;
   if(tailState!=null&&!tailState.Known)AssetCompatibility.Note("tail",tailState.Reason,null);
   EarSides earSides=EarSides.None;
   if(EarAssetCatalog.Requested){
    var state=EarSourceVisibility.Read(f,false,Clothing59.SkipsHead(f.Pawn));
    state=state with {FitValidated=EarAssetCatalog.HasFit(f.Pawn),GearAdapted=Clothing59.HeadgearAdapted(f.Pawn),GearShown=state.GearShown&&!Clothing59.SkipsHead(f.Pawn)};
    var route=EarVisibilityPolicy.Resolve(state);EarAssetCatalog.LastRoute[f.Pawn.thingIDNumber]=route;
    earSides=EarVisibilityPolicy.DrawSides(state);EarAssetCatalog.LastDrawn[f.Pawn.thingIDNumber]=earSides;
    if(route==EarRenderRoute.OriginalRenderer&&(state.ForeignRendererClaimsPawn||!state.PawnInWorld))return;
   }
   var face=FaceLive47.Read(f.Pawn);if(face!=null&&!face.valid)face=null;
   if(f.Lying)BedRest.PrepareFigure(f,BodyProfile53.UnposedRoot(f));
   var body=DailyHands.PassengerBody(f,BodyProfile53.Root(f));var head=HeadPose(f);FaceLive47.SetPostureGaze(face,LastPostureGaze);ElasticMotion52.Begin(f);BreastMotion54.Begin(f);
   Clothing59.PrepareCartonMotion(f,body);bool recorded=RememberBodyFrame(f.Pawn,body);if(f.Carried)DailyHands.Passenger(f,body);
   var nx=body.MultiplyVector(Vector3.right);nx.y*=Api.HeightSquash;nx.Normalize();
   var ny=body.MultiplyVector(Vector3.up);ny.y*=Api.HeightSquash;ny.Normalize();
   var nz=body.MultiplyVector(Vector3.forward);nz.y*=Api.HeightSquash;nz.Normalize();
   bool child57=ChildBody57.IsChild(f.Pawn),baby58=BabyBody58.IsBaby(f.Pawn);
   var neckOrigin=body.MultiplyPoint3x4(baby58?BabyBody58.Neck:child57?ChildBody57.Neck:ChildBody57.AdultNeck);neckOrigin.y*=Api.HeightSquash;
   skinProperties.Clear();
   if(face!=null){var expression=face.expression;skinProperties.SetVector("_Expression",expression);}
   skinProperties.SetVector("_NeckX",new Vector4(nx.x,nx.y,nx.z,0));skinProperties.SetVector("_NeckY",new Vector4(ny.x,ny.y,ny.z,0));skinProperties.SetVector("_NeckZ",new Vector4(nz.x,nz.y,nz.z,0));
   skinProperties.SetVector("_NeckOrigin",new Vector4(neckOrigin.x,neckOrigin.y,neckOrigin.z,f.Size*BodyProfile53.Relative(f.Pawn)*.46f*(baby58?BabyBody58.HeadScale:child57?ChildBody57.HeadScale:1)));
   // Same public game color read as installed IsoRim People.Look; HAR patches this getter.
   if(f.Pawn.story!=null){
    var c=SkinPalette.ForFigure(f.Pawn);
    skinProperties.SetVector("_SkinTone",new Vector4(Linear(c.r),Linear(c.g),Linear(c.b),1));skinProperties.SetFloat("_UseSkinTone",1);
    SkinOutlineProperties.SetColor("_Color",SkinOutlineColor(c));
   }
   var hc=f.Pawn.story?.HairColor??new Color(.78f,.17f,.06f);
   var bc=face!=null?face.browColor:BrowOverrides.TryGetValue(f.Pawn.thingIDNumber,out var customBrow)?customBrow:hc;
   hairProperties.SetVector("_HairTone",new Vector4(hc.r,hc.g,hc.b,1));
   browProperties.SetVector("_HairTone",new Vector4(bc.r,bc.g,bc.b,1));
   hairOutlineProperties.SetColor("_Color",new Color(.02f+hc.r*.22f,.015f+hc.g*.22f,.015f+hc.b*.22f,1));
   var focus=(body*head).MultiplyPoint3x4(new Vector3(0,.91f,0));
   var emoteAnchor=focus;RatkinEmotes.BeginHead(face);focus.y*=Api.HeightSquash;FaceFocus[f.Pawn.thingIDNumber]=focus;if(f.Lying)BedRest.MeasureHead(f.Pawn,focus,body,head);
   f.Hide(FigureParts.Head|FigureParts.Face|FigureParts.Hair|FigureParts.Beard|FigureParts.Headgear|FigureParts.EyeWear|FigureParts.MouthWear|FigureParts.Body|FigureParts.Clothes|FigureParts.Gear|FigureParts.Legs|FigureParts.Shield|FigureParts.Addons);
   if(f.Lying&&recorded)BedRest.PublishPatientBody(f.Pawn,body);
   DisplayScale54.MarkDraw(f.Pawn);DisplayScale54.ChildPose(f,body);DisplayScale54.BabyPose(f,body);
   int unsupported=UnsupportedParts.For(f.Pawn);
   var bodyVariant53=BodyVariants53.ForPawn(f.Pawn);
   bool groundHead=GroundHeadAllowed(f),tucked=groundHead&&f.Lying&&!f.Crawling&&f.Pawn.Downed;
   bool bodyVisible=BedRest.BodyUnderCover(f);
   foreach(var originalPart in parts){try{
    var p=BodyVariants53.Resolve(FaceLive47.Resolve(originalPart,face),bodyVariant53);if(!FaceLive47.DrawVisible(p,face) || UnsupportedParts.HideEye(unsupported,originalPart.mesh.name))continue;
    var slot=p.module.Owner.slot;
    if(slot=="head")HeadwearRuntime59.HeadSurface(f.Pawn,BodyVariants53.Resolve(FaceLive47.ResolveHeadBinding(originalPart,face),bodyVariant53));
    if((slot=="hair"&&!f.HairShown&&!HeadwearRuntime59.KeepHair&&!Clothing59.SkipsHead(f.Pawn))||
       HeadwearRuntime59.CoversSlot(slot)){
     if(slot=="hair")HairMotionRuntime.ClearHiddenHair(f.Pawn);
     continue;
    }
    if(p.module.Owner.slot=="hands")continue; // Draw once through the static hand poses below.
    if(!p.module.Owner.defaultVisible&&!(p.module.Owner.slot=="hands"&&ShowHands))continue;
    if(p.anchor=="head"&&f.HeadHidden&&!Clothing59.SkipsHead(f.Pawn)){
     if(slot=="hair")HairMotionRuntime.ClearHiddenHair(f.Pawn);
     continue;
    }
    if(p.anchor=="body"&&!bodyVisible)continue;
    if(BodyRefinement48.Enabled)BodyRefinement48.RecordDraw(p);
    BodyVariants53.RecordDraw(p);
    var surfacePart=p;p=NeckPose53.Resolve(Clothing59.BodyFor(f.Pawn,p),tucked,groundHead&&f.Crawling&&!baby58);
    // The exported model is already assembled in one feet-origin space. API 25
    // Head includes HAR's fit for IsoRim's own head, which would fit it a second time.
    // Shared neck pose keeps the face, hair, ears and headgear assembled.
    var matrix=p.anchor=="head"?body*head:body;
    var drawMesh=p.anchor=="body"&&!f.BodyShown?BedRest.CollarMesh(f.Pawn,p):p.mesh;
    if(drawMesh==null)continue;
    if(face!=null&&p.module.Owner.slot=="effects"){FaceEffects47.Draw(p,face,matrix,materials);continue;}
    matrix=SweatPlacement.Place(p,matrix);
    if(EarAssetCatalog.Requested&&p.module.Owner.slot=="ears"){
     int side=p.mesh.name=="Ear_Module_L"?0:p.mesh.name=="Ear_Module_R"?1:throw new Exception("Unknown anatomical ear side");
    EarAssetCatalog.DrawSide(f.Pawn,side,earSides,matrix,silhouette,hairProperties,ShowCharacterOutline);continue;
    }
    if(p.module.Owner.slot=="hair"&&HairAssetCatalog.Empty(f.Pawn)){
     HairMotionRuntime.ClearHiddenHair(f.Pawn);
     continue;
    }
    if(p.module.Owner.slot=="hair"&&HairMaterialPilot.Ready){
     var fit=EarAssetCatalog.Requested?EarAssetCatalog.HairMatrix(f.Pawn,Matrix4x4.identity):Matrix4x4.identity;
     matrix*=fit;
     float hairPixel=2f*Find.CameraDriver.RootSize/Math.Max(1,Screen.height);
     hairSilhouette.SetFloat("_Width",Mathf.Clamp(hairPixel*HairOutlinePixels,.0023f,HairOutlineMaxWidth)*OutlineScale);
     if(HairAssetCatalog.Ready){
      var motion=HairMotionRuntime.Figure(f,body*head);
      if(HairAssetCatalog.DrawMotion(f.Pawn,matrix,hairSilhouette,hairOutlineProperties,ShowCharacterOutline,motion,head*fit))continue;
     }else if(HairMaterialPilot.Draw(f.Pawn,matrix,hairSilhouette,hairOutlineProperties,ShowCharacterOutline))continue;
    }
    if(p.anchor=="head" && (p.module.Owner.slot=="head" || p.module.Owner.slot=="hair" || p.module.Owner.slot=="ears"))RatkinEmotes.IncludeHead(p.mesh,matrix);
    var lidStaticHead=NormalBlinkLadder47.StaticHead(p,face);
    if(ShowCharacterOutline&&(p.module.silhouette||(OutlineMouthPatch&&p.module.Owner.slot=="mouth"))){
     // Reuse current animated buffers; no copied mesh, readback or outline cache updates.
     float worldPerPixel=2f*Find.CameraDriver.RootSize/Math.Max(1,Screen.height);
     bool fur=p.module.hairOutline;
     var shell=fur?silhouette:p.module.Owner.slot=="mouth"?mouthSilhouette:p.anchor=="head"?headSilhouette:bodySilhouette;
     if(shell==headSilhouette||shell==mouthSilhouette)shell.SetFloat("_DepthPush",HeadOutlineDepth);
     shell.SetFloat("_Width",Mathf.Clamp(worldPerPixel*(fur?1.15f:BodyOutlinePixels),.0023f,fur?.008f:.016f)*OutlineScale);
     for(int i=0;i<p.materialIds.Length;i++)if(p.module.Owner.slot!="mouth"||IsSkin(p.materialIds[i])){var mat=BreastMotion54.MaterialFor(surfacePart,shell,true);var props=BreastMotion54.Properties(surfacePart,fur?hairOutlineProperties:SkinOutlineProperties);ElasticMotion52.Draw(drawMesh,matrix,mat,0,null,i,props);if(lidStaticHead!=null)ElasticMotion52.Draw(lidStaticHead.mesh,matrix,mat,0,null,i,props);}
    }
    SubmitFigureSurface(p,surfacePart,drawMesh,lidStaticHead,face,matrix,
        skinProperties,browProperties,hairProperties,true);
    FaceLive47.DrawTooth(p,face,matrix,materials);
    }catch(Exception e){AssetCompatibility.Fault("mesh",originalPart.mesh.name,e);}
   }
   RatkinEmotes.Draw(f.Pawn,face,emoteAnchor,f.HeadHidden || f.Carried);
   HandPoses.Draw(f,body,skinProperties);
   BabyBody58.Draw(f,body);SharedApparel.Draw(f,body);
   if(tailState!=null)TailRuntime.Draw(f,tailState,silhouette,hairProperties,hairOutlineProperties,ShowCharacterOutline);
   DrawCalls++;DrawByPawn.TryGetValue(f.Pawn.thingIDNumber,out int num);DrawByPawn[f.Pawn.thingIDNumber]=num+1;
  }catch(Exception e){AssetCompatibility.Fault("figure",f.Pawn.def.defName,e);}
 }
}

