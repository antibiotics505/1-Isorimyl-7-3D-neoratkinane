using System.Text.Json;
using System.Security.Cryptography;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

static class TailRuntime {
 public static bool Requested=>(!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkintailpilot"));
 public static bool Ready{get;private set;}
 static Material outline;
 sealed class Manifest {public string sha256{get;set;}public string lyingCorrectionSHA256{get;set;}public float[] anchor{get;set;}public int tipIndex{get;set;}public int[] rootIndices{get;set;}public float[][] restWorld{get;set;}public float[][] restLocal{get;set;}public float[][] naturalLocal{get;set;}public float[][] lyingLocal{get;set;}public float[][] inverseRest{get;set;}public float length{get;set;}}
 readonly record struct Influence(int A,int B,float WA,float WB);
 sealed class Instance {
  public Pawn Owner; public Mesh Mesh;public Vector3[] Points,Normals;public float[] ChildThickness;public readonly Matrix4x4[] World=new Matrix4x4[11],Skin=new Matrix4x4[11];public readonly TailMotionDriver Motion=new();public readonly TailClearance59 Clearance=new();public GarmentEnvelope59[] Envelopes=Array.Empty<GarmentEnvelope59>();public BodyPartMotion.Sample Side,Front;public bool Initialized,Lying,ClearanceSuppressed,MotionDirty,SourceActive;public int LastSeen,UpdateStride;public long UpdateSlot;public float RootDrift,Elastic,RootSurfaceMove;public int RootSurfacePoints;
 }
 static readonly float[] clearanceRadii=new float[11];
 static bool[] pinnedRoot;
 static Manifest meta;static Material material;static Vector3[] basis,normals,lyingBasis,lyingNormals;static Vector2[] uv;static int[] triangles;static Influence[] influence;static Matrix4x4[] restLocal,lyingLocal,inverseRest;
 static readonly Dictionary<int,Instance> instances=new();static readonly List<int> expired=new();static int lastClean;
 static readonly System.WeakReference<Game> inGame=new(null);
 static Action<Mesh,Vector3[],Vector3[],Vector4[]> writeSkinned;
 public static string UploadPath=>writeSkinned==null?"compatibility arrays":"installed Waylith WriteSkinned";
 public static readonly HashSet<int> BenchmarkPawns=new();
 public sealed record DrawInfo(int Frame,float RootDrift,float LyingLocalFloorClearance,float[] Anchor,float[] Tip,float[] LocalTip,float[] Bend,float[] Curl,string Motion,float MovingBlend,float Speed,float[] HairColor,bool BodyShown,bool Lying);
 public static readonly Dictionary<int,DrawInfo> LastDraw=new();
 public static int DrawCalls,MeshUpdates;public static double SkinMilliseconds;public static long SkinAllocatedBytes;
 public static readonly Dictionary<int,object> ClearanceEvidence=new();
 static Matrix4x4[] Matrices(float[][] data){var a=new Matrix4x4[data.Length];for(int i=0;i<a.Length;i++)for(int r=0;r<4;r++)for(int c=0;c<4;c++)a[i][r,c]=data[i][r*4+c];return a;}
 static Mesh fallbackStanding,fallbackLying;
 internal static bool Available=>Ready||fallbackStanding!=null||fallbackLying!=null;
 static readonly string[] restNames={"standing","lying"};
 static void SetMaterial(){material=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinMouseEar").Shader){name="Tail shell"};material.mainTexture=Texture2D.whiteTexture;material.SetTexture("_MaskTex",Texture2D.blackTexture);}
 public static void Init(){
  try{LoadAnimated();}catch(Exception e){
   AssetCompatibility.Fault("tail asset","Thin",e);
   string root=Path.Combine(PlaybackMod.Pack.RootDir,"TailAssets");
   Mesh ReadRest(string name){try{return new Part(Path.Combine(root,"tail-"+name+".bin"),new MeshInfo{name="Tail "+name,anchor="body"}).mesh;}
    catch(Exception error){AssetCompatibility.Fault("tail asset",name,error);return null;}}
   fallbackStanding=ReadRest("standing");fallbackLying=ReadRest("lying");SetMaterial();
  }
 }
 static void LoadAnimated(){
  if(!Requested)return;string dir=Path.Combine(PlaybackMod.Pack.RootDir,"TailAssets");meta=JsonSerializer.Deserialize<Manifest>(File.ReadAllText(Path.Combine(dir,"manifest.json")));restLocal=Matrices(meta.naturalLocal);lyingLocal=Matrices(meta.lyingLocal);inverseRest=Matrices(meta.inverseRest);
  string path=Path.Combine(dir,"Thin.rkt");if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant()!=meta.sha256)throw new Exception("Tail export checksum mismatch");
  using var br=new BinaryReader(File.OpenRead(path));if(br.ReadInt32()!=0x524B5431)throw new Exception("Invalid tail format");int n=br.ReadInt32(),count=br.ReadInt32(),bones=br.ReadInt32(),samples=br.ReadInt32();if(n<3||n>20000||count<3||count%3!=0||bones!=11||samples!=121)throw new Exception("Invalid tail counts");
  Vector3[] V(){var v=new Vector3[n];for(int i=0;i<n;i++)v[i]=new(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());return v;}
  basis=V();normals=V();pinnedRoot=new bool[n];foreach(int i in meta.rootIndices)pinnedRoot[i]=true;uv=new Vector2[n];for(int i=0;i<n;i++)uv[i]=new(br.ReadSingle(),br.ReadSingle());influence=new Influence[n];
  for(int i=0;i<n;i++){float sum=0,wa=0,wb=0;int a=0,b=0,used=0;for(int j=0;j<bones;j++){float w=br.ReadSingle();if(!float.IsFinite(w)||w<0||w>1)throw new Exception("Invalid tail weight");sum+=w;if(w>0){if(used++==0){a=j;wa=w;}else{b=j;wb=w;}}}if(Math.Abs(sum-1)>1e-5||used>2)throw new Exception("Tail weight contract");influence[i]=new(a,b,wa,wb);}
  for(int bone=0;bone<11;bone++)for(int i=0;i<n;i++){var w=influence[i];if(w.A==bone||w.WB>0&&w.B==bone){var local=inverseRest[bone].MultiplyPoint3x4(basis[i]);clearanceRadii[bone]=Math.Max(clearanceRadii[bone],new Vector2(local.x,local.y).magnitude);}}
  triangles=new int[count];for(int i=0;i<count;i++){triangles[i]=br.ReadInt32();if(triangles[i]<0||triangles[i]>=n)throw new Exception("Tail index range");}for(int i=0;i<count;i+=3)(triangles[i+1],triangles[i+2])=(triangles[i+2],triangles[i+1]);
  // Diagnostic cycle is retained as evidence; consume without using it.
  for(int i=0;i<samples*bones*16;i++)if(!float.IsFinite(br.ReadSingle()))throw new Exception("Tail matrix nonfinite");if(br.BaseStream.Position!=br.BaseStream.Length)throw new Exception("Trailing tail bytes");
  var lyingBytes=File.ReadAllBytes(Path.Combine(dir,"Thin-Lying.rkl"));if(Convert.ToHexString(SHA256.HashData(lyingBytes)).ToLowerInvariant()!=meta.lyingCorrectionSHA256)throw new Exception("Lying tail correction checksum mismatch");using(var lb=new BinaryReader(new MemoryStream(lyingBytes))){if(lb.ReadInt32()!=0x524B4C31||lb.ReadInt32()!=n)throw new Exception("Lying tail format mismatch");lyingBasis=new Vector3[n];lyingNormals=new Vector3[n];for(int i=0;i<n;i++)lyingBasis[i]=new(lb.ReadSingle(),lb.ReadSingle(),lb.ReadSingle());for(int i=0;i<n;i++)lyingNormals[i]=new(lb.ReadSingle(),lb.ReadSingle(),lb.ReadSingle());if(lb.BaseStream.Position!=lb.BaseStream.Length)throw new Exception("Trailing lying tail bytes");}
  material=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinMouseEar").Shader){name="Tail outer-ear shell / pawn HairColor"};material.mainTexture=Texture2D.whiteTexture;material.SetTexture("_MaskTex",Texture2D.blackTexture);
  var upload=typeof(Mesh).GetMethod("WriteSkinned",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,null,new[]{typeof(Vector3[]),typeof(Vector3[]),typeof(Vector4[])},null);
  if(upload!=null)writeSkinned=(Action<Mesh,Vector3[],Vector3[],Vector4[]>)Delegate.CreateDelegate(typeof(Action<Mesh,Vector3[],Vector3[],Vector4[]>),upload);
  Ready=true;Log.Message($"[RatkinTail44] READY vertices={n} triangles={count/3} bones={bones}; optional DG source / neutral fallback; Body anchor.");
 }
 internal static void UseGame(Game game){
  inGame.TryGetTarget(out var previous);
  if(ReferenceEquals(previous,game))return;
  foreach(var instance in instances.Values)DestroyMesh(instance.Mesh);
  instances.Clear();
  expired.Clear();
  LastDraw.Clear();
  ClearanceEvidence.Clear();
  lastClean=0;
  inGame.SetTarget(game);
 }

 static void DestroyMesh(Mesh mesh){
  ElasticMotion52.ForgetMesh(mesh);
  UnityEngine.Object.Destroy(mesh);
 }

 static void Release(int id){
  DestroyMesh(instances[id].Mesh);
  instances.Remove(id);
  LastDraw.Remove(id);
  ClearanceEvidence.Remove(id);
 }

 static Instance For(Pawn pawn){
  UseGame(Current.Game);
  int frame=Time.frameCount,id=pawn.thingIDNumber;
  if(frame-lastClean>300){
   expired.Clear();
   foreach(var entry in instances)if(frame-entry.Value.LastSeen>300)expired.Add(entry.Key);
   foreach(int unused in expired)Release(unused);
   lastClean=frame;
  }
  if(instances.TryGetValue(id,out var instance)&&!ReferenceEquals(instance.Owner,pawn)){
   Release(id);
   instance=null;
  }
  if(instance==null){
   instance=new Instance{
    Owner=pawn,Points=new Vector3[basis.Length],Normals=new Vector3[basis.Length],
    Mesh=new Mesh{name="Thin Tail pawn "+id,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32}
   };
   instance.Mesh.vertices=basis;
   instance.Mesh.normals=normals;
   instance.Mesh.uv=uv;
   instance.Mesh.SetTriangles(triangles,0);
   instance.Mesh.RecalculateBounds();
   instances.Add(id,instance);
  }
  instance.LastSeen=frame;
  return instance;
 }
 static float[] A(Vector3 p)=>new[]{p.x,p.y,p.z};
 public static void Draw(FigureFrame f,TailSourceVisibility.State visibility,Material sourceOutline,MaterialPropertyBlock hair,MaterialPropertyBlock hairOutline,bool drawOutline){
  if(!visibility.Shown)return;
  if(!Ready){
   bool resting=f.Lying&&!f.Crawling;string key=resting?"lying":"standing";
   var rest=resting?fallbackLying:fallbackStanding;
   var selected=AssetCompatibility.Pick(f.Pawn.thingIDNumber,"tail","Thin",key,restNames,id=>id==key&&rest!=null);
   if(selected!=null){
    var root=BabyBody58.IsBaby(f.Pawn)?BabyBody58.TailMatrix(f):ChildBody57.TailMatrix(f);
    if(drawOutline)ElasticMotion52.Draw(rest,root,sourceOutline,0,null,0,hairOutline);
    ElasticMotion52.Draw(rest,root,material,0,null,0,hair);DrawCalls++;
   }
   return;
  }
  var p=For(f.Pawn);var side=BodyPartMotion.Read(f.Pawn,2);var front=BodyPartMotion.Read(f.Pawn,3);
  bool lying=f.Lying&&!f.Crawling&&f.Pawn.CurrentBed()==null;
  p.MotionDirty|=p.Motion.Update(f,side,front);float elastic=ElasticMotion52.Current.z;var envelopes=Clothing59.TailEnvelopes(f.Pawn);
  // Advance the small motion state every draw; only distant mesh uploads are
  // held. No extrapolated pose can cross the envelope between constrained poses.
  // Stagger by pawn ID, so a crowd does not upload in one synchronized burst.
  int stride=Find.CameraDriver.RootSize>6?4:Find.CameraDriver.RootSize>2?2:1;
  long slot=(long)Math.Floor((BodyPartMotion.Clock+(f.Pawn.thingIDNumber&3))/stride);
  bool structural=!p.Initialized||p.Lying!=lying||p.SourceActive!=p.Motion.Active||p.ClearanceSuppressed!=TailClearance59.SuppressedForReview||!ReferenceEquals(p.Envelopes,envelopes)||p.UpdateStride!=stride;
  if(structural||slot!=p.UpdateSlot&&(p.Side!=side||p.Front!=front||p.MotionDirty||p.Elastic!=elastic)){
   long start=System.Diagnostics.Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
   // C=(-x,z,-y): the bone's longitudinal Y axis became local -Z.
   // Bend around local Y and curl around X; no runtime length scaling.
   var neutral=lying?lyingLocal:restLocal;
   var vertices=lying?lyingBasis:basis;var sourceNormals=lying?lyingNormals:normals;
   for(int b=0;b<11;b++){var rotation=Matrix4x4.Rotate(Quaternion.AngleAxis(p.Motion.Bend[b],Vector3.up)*Quaternion.AngleAxis(p.Motion.Curl[b]+elastic*5*b/10f,Vector3.right));p.World[b]=b==0?neutral[0]:p.World[b-1]*neutral[b]*rotation;p.Skin[b]=p.World[b]*inverseRest[b];}
   p.Clearance.RootCover=null;p.RootSurfacePoints=0;p.RootSurfaceMove=0;
   var toClothing=Matrix4x4.identity;var fromClothing=Matrix4x4.identity;
   if(!TailClearance59.SuppressedForReview&&envelopes.Length>0&&!BabyBody58.IsBaby(f.Pawn)){
    var tip=p.Skin[10].MultiplyPoint3x4(vertices[meta.tipIndex]);
    if(ChildBody57.IsChild(f.Pawn)){
     // Child tail retains adult size, with its own attachment rotation/scale.
     // Compare it with clothing in body space, then return the bones to tail space.
     var toBody=BodyProfile53.Root(f).inverse*ChildBody57.TailMatrix(f);var fromBody=toBody.inverse;toClothing=toBody;fromClothing=fromBody;
     p.ChildThickness??=new float[11];float scale=toBody.MultiplyVector(Vector3.right).magnitude;
     for(int b=0;b<11;b++){p.World[b]=toBody*p.World[b];p.ChildThickness[b]=clearanceRadii[b]*scale;}
     p.Clearance.Solve(envelopes,p.World,toBody.MultiplyPoint3x4(tip),p.ChildThickness,preserveLength:true);
     for(int b=0;b<11;b++)p.World[b]=fromBody*p.World[b];
    }else p.Clearance.Solve(envelopes,p.World,tip,clearanceRadii);
    for(int b=0;b<11;b++)p.Skin[b]=p.World[b]*inverseRest[b];
   }
   p.Envelopes=envelopes;p.UpdateSlot=slot;p.UpdateStride=stride;p.ClearanceSuppressed=TailClearance59.SuppressedForReview;p.SourceActive=p.Motion.Active;p.MotionDirty=false;
   for(int i=0;i<basis.Length;i++){var w=influence[i];p.Points[i]=p.Skin[w.A].MultiplyPoint3x4(vertices[i])*w.WA+p.Skin[w.B].MultiplyPoint3x4(vertices[i])*w.WB;p.Normals[i]=(p.Skin[w.A].MultiplyVector(sourceNormals[i])*w.WA+p.Skin[w.B].MultiplyVector(sourceNormals[i])*w.WB).normalized;
    // Bone 0 includes skin beyond the fixed attachment ring. Keep that covered
    // skin inside the cached inner cloth surface after linear skinning. This
    // is a hidden root-only correction; source weights, anchor and chain stay exact.
    if(w.A==0&&!pinnedRoot[i]&&p.Clearance.RootCover!=null){
     var point=toClothing.MultiplyPoint3x4(p.Points[i]);float r=p.Clearance.RootCover.InsideRadius(point),d=new Vector2(point.x,point.z).magnitude;
     if(r>0&&d>r-.004f){float factor=(r-.004f)/d;var corrected=new Vector3(point.x*factor,point.y,point.z*factor);p.RootSurfaceMove=Math.Max(p.RootSurfaceMove,(corrected-point).magnitude);p.RootSurfacePoints++;p.Points[i]=fromClothing.MultiplyPoint3x4(corrected);}
    }
   }
   float rootError=0;foreach(int i in meta.rootIndices)rootError=Math.Max(rootError,(p.Points[i]-basis[i]).magnitude);p.RootDrift=rootError;if(rootError>2e-6)throw new Exception("Tail root drift");
   if(writeSkinned!=null)writeSkinned(p.Mesh,p.Points,p.Normals,Array.Empty<Vector4>());else{p.Mesh.vertices=p.Points;p.Mesh.normals=p.Normals;p.Mesh.RecalculateBounds();}p.Initialized=true;p.Side=side;p.Front=front;p.Lying=lying;p.Elastic=elastic;MeshUpdates++;
   SkinMilliseconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;SkinAllocatedBytes+=GC.GetAllocatedBytesForCurrentThread()-allocated;
  }
  var bodyRoot=BabyBody58.IsBaby(f.Pawn)?BabyBody58.TailMatrix(f):ChildBody57.TailMatrix(f);
  if(drawOutline){if(outline==null)outline=new Material(sourceOutline){name="Tail independent same-colour outline"};float pixel=2f*Find.CameraDriver.RootSize/Math.Max(1,Screen.height);outline.SetFloat("_Width",Mathf.Clamp(pixel*1.15f,.0015f,.005f));ElasticMotion52.Draw(p.Mesh,bodyRoot,outline,0,null,0,hairOutline);}
  ElasticMotion52.Draw(p.Mesh,bodyRoot,material,0,null,0,hair);DrawCalls++;
  if(ProductionOnly.Inactive){
   if(ProductionOnly.Inactive){
    var diagnosticSpace=ChildBody57.IsChild(f.Pawn)?BodyProfile53.Root(f).inverse*ChildBody57.TailMatrix(f):Matrix4x4.identity;
    int inside=0;float worst=0;for(int i=0;i<p.Points.Length;i++)if(influence[i].A>=3){var point=diagnosticSpace.MultiplyPoint3x4(p.Points[i]);float r=0;foreach(var e in envelopes)r=Math.Max(r,e.Radius(point));float penetration=r-new Vector2(point.x,point.z).magnitude;if(r>0&&penetration>.001f){inside++;worst=Math.Max(worst,penetration);}}
    ClearanceEvidence[f.Pawn.thingIDNumber]=new{tip=A(p.Points[meta.tipIndex]),bend=(float[])p.Motion.Bend.Clone(),curl=(float[])p.Motion.Curl.Clone(),state=p.Motion.State,p.Motion.Speed,p.Motion.MovingBlend,p.RootDrift,p.UpdateStride,p.Clearance.Contacts,p.Clearance.Iterations,p.Clearance.MaxLengthError,p.RootSurfacePoints,p.RootSurfaceMove,coveredRoot=p.Clearance.RootCover!=null,insideVertices=inside,worstPenetration=worst};
   }
  }
  if(ProductionOnly.Inactive||ProductionOnly.Inactive||ProductionOnly.Inactive){var anchor=meta.anchor;var tone=hair.GetVector("_HairTone");float floor=float.MaxValue;foreach(var point in p.Points)floor=Math.Min(floor,.15f+point.z);LastDraw[f.Pawn.thingIDNumber]=new(Find.TickManager.TicksGame,p.RootDrift,floor,A(f.Body.MultiplyPoint3x4(new Vector3(anchor[0],anchor[1],anchor[2]))),A(f.Body.MultiplyPoint3x4(p.Points[meta.tipIndex])),A(p.Points[meta.tipIndex]),(float[])p.Motion.Bend.Clone(),(float[])p.Motion.Curl.Clone(),p.Motion.State,p.Motion.MovingBlend,p.Motion.Speed,new[]{tone.x,tone.y,tone.z},f.BodyShown,f.Lying);}
 }
 public static object VerifyBuffers(){
  float positionError=0,normalError=0;int count=0;
  foreach(var p in instances.Values){if(!p.Initialized)continue;var v=p.Mesh.vertices;var n=p.Mesh.normals;var actualUV=p.Mesh.uv;var tri=p.Mesh.triangles;if(v.Length!=basis.Length||!tri.SequenceEqual(triangles)||!actualUV.SequenceEqual(uv))throw new Exception("Tail topology/UV upload changed");for(int i=0;i<v.Length;i++){positionError=Math.Max(positionError,(v[i]-p.Points[i]).magnitude);normalError=Math.Max(normalError,(n[i]-p.Normals[i]).magnitude);}count++;}
  if(positionError>1e-6||normalError>1e-6)throw new Exception("Tail GPU-facing buffer mismatch");return new{instances=count,positionError,normalError,uvAndIndicesUnchanged=true,upload=UploadPath};
 }
 internal static (Vector3[] Points,bool Active,int Stride,long Slot) ReviewSnapshot(Pawn pawn){
  var p=instances[pawn.thingIDNumber];return ((Vector3[])p.Points.Clone(),p.SourceActive,p.UpdateStride,p.UpdateSlot);
 }
 internal static object ReviewClearance(Pawn pawn){
  var p=instances[pawn.thingIDNumber];return new{p.RootDrift,p.SourceActive,p.UpdateStride,p.RootSurfacePoints,p.RootSurfaceMove,coveredRoot=p.Clearance.RootCover!=null,chain=p.Clearance.ReviewPoints(),points=p.Points.Select(A).ToArray(),bones=p.World.Select(m=>A(m.MultiplyPoint3x4(Vector3.zero))).ToArray(),bend=(float[])p.Motion.Bend.Clone(),curl=(float[])p.Motion.Curl.Clone(),buffers=VerifyBuffers()};
 }
}

public sealed class TailRuntimeLifecycle : GameComponent {
 readonly Game owner;
 public TailRuntimeLifecycle(Game game){owner=game;}
 public override void FinalizeInit()=>TailRuntime.UseGame(owner);
}
