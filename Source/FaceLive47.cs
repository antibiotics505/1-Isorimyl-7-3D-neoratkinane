using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Diagnostics;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

static class FaceLive47 {
 #pragma warning disable CS0649 // These DTO fields are populated by JsonSerializer.
 public sealed class Row {public string part,style,state,file;public int vertices,triangles;}
 public sealed class Art {public string part,style,texture;public int baseMaterial,flatArt;public float[] uv,gazeX,gazeZ,alarm;}
 sealed class EdgeArt {public string part,style,texture;public int kind;public int[] pixels;}
 sealed class Data {public Row[] rows;public Art[] textures,irises;public string[] lidStylesReady,mouthStylesReady,browStylesReady;}
 #pragma warning restore CS0649
 sealed class ArtMaterial {public Material material;public Art art;}
 public sealed class State { internal float? previewAmount; internal float previewTime; internal RatkinEmotes.Tracker emote;
  public readonly FaceSource47.Snapshot source=FaceSource47.CreateSnapshot();public int frame=-1;public bool valid,noBrow,noIris,noMouth,noLid;
  public string browStyle,browShape,browPose,lidStyle,lidShape,irisStyle,mouthStyle,mouthShape,mouthCoverShape;public Vector4 expression;
  public readonly MaterialPropertyBlock left=new(),right=new(),closedLash=new(); internal MaterialPropertyBlock apertureL,apertureR; internal float aperturePhaseL,aperturePhaseR;public Color browColor;
  public readonly FaceEffects47.State effects=new();public float postureGaze;
  internal JellyEyes47.Eye jellyLeft,jellyRight; internal float lidProgress,lidTime;internal bool lidStarted;internal int lidStep;
 }
 static readonly Dictionary<(string,string,string),Part> poses=new();
 static readonly Dictionary<(string,string,string),Part> beforeForehead55=new();
 static readonly Dictionary<(string,string),ArtMaterial> art=new();
 static readonly Dictionary<(string,string),Material> closedArt=new();
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn,State> states=new();
 internal static void NoteInnerRemoval(Pawn pawn) {
  if(!states.TryGetValue(pawn,out var face)||!face.emote.initialized||
     face.emote.epoch!=EmoteSession.epoch||!RatkinEmotes.DisturbanceInView(pawn))return;
  int view=EmoteComposite.ViewGeneration;
  if(!EmoteComposite.IsCurrentView(view))return;
  int row=PersonalOutcomes.RemovalRow(pawn);
  if(row<0)return;
  ref var t=ref face.emote;
  RatkinEmotes.StageRemovalRequest(ref t.removalRequest,ref t.removalBurstView,ref t.innerRemovalUntil,
   view,Find.TickManager.TicksGame,UnityEngine.Time.frameCount,row);
 }
 internal static void NoteCompleted(Pawn p,PersonalOutcomes.Event kind){
  if(!states.TryGetValue(p,out var face))return;
  ref var t=ref face.emote;
  if(!t.initialized || t.epoch!=EmoteSession.epoch || UnityEngine.Time.frameCount-t.frame>2 ||
     t.outcome!=PersonalOutcomes.Event.None || t.pendingSocial>0 || t.seriousInjury || t.playing)return;
  int tick=Find.TickManager.TicksGame;
  if(tick<t.next || tick<t.repeat.Until(kind))return;
  t.repeat.Set(kind,tick+600);
  t.outcome=kind;
 }
 internal static void NoteTamed(Pawn p){
  if(states.TryGetValue(p,out var face) && face.emote.initialized && face.emote.epoch==EmoteSession.epoch &&
     UnityEngine.Time.frameCount-face.emote.frame<=2 && face.emote.outcome==PersonalOutcomes.Event.None)
   face.emote.outcome=PersonalOutcomes.Event.Tamed;
 }
 internal static void NoteBreak(Pawn p,Verse.AI.MentalState state,PersonalOutcomes.Event kind){
  if(p.def?.defName!="Ratkin" || !states.TryGetValue(p,out var face) || !face.emote.initialized ||
     face.emote.epoch!=EmoteSession.epoch || UnityEngine.Time.frameCount-face.emote.frame>2 ||
     face.emote.lastBreak==state || !SocialEmotes.Responsive(p))return;
  face.emote.lastBreak=state;face.emote.outcome=kind;
 }
 internal static void NoteMemory(RimWorld.Thought_Memory memory,PersonalOutcomes.Event kind,int source){
  var p=memory.pawn;
  var prefs=PlaybackMod.Preferences;
  if(p?.def?.defName!="Ratkin" || prefs?.Emotes!=true || !(PersonalOutcomes.Social(kind)?prefs.SocialFaces:prefs.NonSocialFaces) ||
     Scribe.mode!=LoadSaveMode.Inactive || Current.ProgramState!=ProgramState.Playing ||
     !states.TryGetValue(p,out var face) || !face.emote.initialized || face.emote.epoch!=EmoteSession.epoch ||
     UnityEngine.Time.frameCount-face.emote.frame>2)return;
  PersonalOutcomes.Note(ref face.emote,memory,kind,source,Find.TickManager.TicksGame);
 }
 internal static void ClearFightEnd(Pawn pawn){
  if(states.TryGetValue(pawn,out var face))face.emote.fightQuietAt=0;
 }
 internal static void NoteFightEnd(Pawn pawn){
  if(states.TryGetValue(pawn,out var face) && face.emote.initialized && face.emote.epoch==EmoteSession.epoch &&
      UnityEngine.Time.frameCount-face.emote.frame<=2)
   face.emote.fightQuietAt=Find.TickManager.TicksGame+8;
 }
 internal static void NoteSocial(Pawn pawn,int row,NativeChatReplacement.Episode native=null){
  if(states.TryGetValue(pawn,out var face) && face.emote.initialized && face.emote.epoch==EmoteSession.epoch && UnityEngine.Time.frameCount-face.emote.frame<=2)
   (face.emote.pendingSocial,face.emote.pendingNativeChat)=(row+1,native);
 }
 internal static void NoteVomit(Pawn pawn,int job) {
  if(states.TryGetValue(pawn,out var face) && face.emote.initialized &&
     face.emote.epoch==EmoteSession.epoch && UnityEngine.Time.frameCount-face.emote.frame<=2 && face.emote.vomitJob!=job) {
   face.emote.vomitJob=job;face.emote.vomited=true;
  }
 }
 static readonly Dictionary<(string,string,string),string> browPoseNames=new();
 static readonly Dictionary<(string,string),string> suffixes=new(),effectiveNames=new();
 public static long ReadAllocatedBytes;public static double ReadMilliseconds;
 static readonly HashSet<(string,string)> usableLids=new();
 static readonly HashSet<string> mouthStates=new(),irisStyles=new(),browStyles=new();
 static Data data;static Material closedSide;public static bool Ready;public static int Reads,Unsupported;
 public static int EdgeMode=1;public static int ToothDraws;
 public static readonly List<object> TextureEvidence=new();
 public static void SetEdgeMode(int mode){
  EdgeMode=mode;
  foreach(var pair in art){var m=pair.Value.material;bool edge=pair.Key.Item1.StartsWith("Brow_");
   if(edge)m.shader=DefDatabase<ShaderDef>.GetNamed(mode==0?"RatkinPlaybackSolid":"RatkinPlaybackAlpha").Shader;
   m.SetFloat("_FaceArtAA",mode);
  }
 }
 public static bool Requested=>FaceSource47.Requested&&!ProductionOnly.Inactive;
 // Manifest rows are relative to this installed FaceAssets47 directory. Inspect
 // each component once on load so nested artwork cannot escape through a link.
 static string ResolveRowPath(string directory,string file){
  if(string.IsNullOrWhiteSpace(file)||Path.IsPathRooted(file)||!file.EndsWith(".bin",StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("Expected a relative face mesh filename");
  if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)
   throw new InvalidDataException("Linked face mesh directory");
  var path=directory;
  foreach(var segment in file.Replace('\\','/').Split('/')){
   if(segment.Length==0||segment.EndsWith('.')||segment.EndsWith(' ')||segment.IndexOfAny(Path.GetInvalidFileNameChars())>=0||segment.Contains(':'))
    throw new InvalidDataException("Invalid face mesh path component");
   path=Path.Combine(path,segment);
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
    throw new InvalidDataException("Linked face mesh path component");
  }
  return path;
 }
 public static void Init(Part[] original,Material[] mats){
  if(!Requested)return;
  string dir=Path.Combine(PlaybackMod.Pack.RootDir,"FaceAssets47");
  try{
   data=JsonSerializer.Deserialize<Data>(File.ReadAllText(Path.Combine(dir,"manifest.json")),new JsonSerializerOptions{IncludeFields=true});
   if(data?.rows==null||data.irises==null||data.textures==null||data.browStylesReady==null||data.lidStylesReady==null||data.mouthStylesReady==null)
    throw new InvalidDataException("Incomplete face manifest");
  }catch(Exception error){AssetCompatibility.Fault("face mesh","manifest.json",error);return;}
  var source=original.ToDictionary(p=>p.mesh.name);
  var files=new Dictionary<string,Part>();
  var rejectedMeshFiles=new HashSet<string>();
  foreach(var row in data.rows){
   if(row==null||string.IsNullOrEmpty(row.file)||string.IsNullOrEmpty(row.part)||string.IsNullOrEmpty(row.state)||string.IsNullOrEmpty(row.style)||
      !source.TryGetValue(row.part=="Mouth_Tooth_47"?"Mouth_Module":row.part,out var parent)){
    AssetCompatibility.Note("face mesh",row?.file,null);continue;
   }
   if(rejectedMeshFiles.Contains(row.file))continue;
   if(!files.TryGetValue(row.file,out var mesh)){
        try{
     mesh=new Part(ResolveRowPath(dir,row.file),new MeshInfo{name=row.part,anchor=parent.anchor}){module=parent.module};
     if(mesh.materialIds.Any(id=>id<0||id>=mats.Length))
      throw new InvalidDataException("Material index outside loaded palette");
    }
    catch(Exception e) when(e is not OutOfMemoryException){
     rejectedMeshFiles.Add(row.file);AssetCompatibility.Fault("face mesh",row.file,e);continue;
    }
    files.Add(row.file,mesh);
   }
   if(!poses.TryAdd((row.part,row.style,row.state),mesh))AssetCompatibility.Note("face mesh",row.file,null);
  }
  foreach(var row in data.rows)if(row?.part!=null&&row.part.StartsWith("Lash_Upper_",StringComparison.Ordinal)&&(row.state=="close"||(row.state=="wink"&&row.part.EndsWith("_L",StringComparison.Ordinal)))){var key=(row.part,row.style,row.state);
    if(poses.TryGetValue(key,out var closed))try{FaceLashCoverage47.Prepare(closed);}
    catch(Exception error){poses.Remove(key);AssetCompatibility.Fault("face mesh",row.file,error);}}
  closedSide=new Material(mats[source["Lash_Upper_L"].materialIds[1]]){name="Face47 closed lash side coverage",shader=DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackAlpha").Shader};
  foreach(var a in data.textures.Concat(data.irises)){
   bool Vec(float[] v)=>v?.Length==4&&Array.TrueForAll(v,float.IsFinite);
   if(a==null||string.IsNullOrWhiteSpace(a.texture)||string.IsNullOrEmpty(a.style)||!source.ContainsKey(a.part??"")||
      a.baseMaterial<0||a.baseMaterial>=mats.Length||!Vec(a.uv)||a.part.StartsWith("Iris_")&&(!Vec(a.gazeX)||!Vec(a.gazeZ)||!Vec(a.alarm))){
    AssetCompatibility.Note("face texture",a?.texture,null);continue;
   }
   var texture=ContentFinder<Texture2D>.Get(a.texture,false);
   if(texture==null||art.ContainsKey((a.part,a.style))){AssetCompatibility.Note("face texture",a.texture,null);continue;}
   var m=new Material(mats[a.baseMaterial]){name="Face47 "+a.part+" "+a.style,mainTexture=texture};
   m.SetVector("_UvST",V(a.uv));m.SetFloat("_FlatArt",a.flatArt);
   if(a.part.StartsWith("Iris_"))m.SetFloat("_RecolorKind",3);
   art.Add((a.part,a.style),new(){material=m,art=a});
  }
  foreach(string part in new[]{"Brow_Module_L","Brow_Module_R","Lash_Upper_L","Lash_Upper_R"}){
   int mid=source[part].materialIds[0];var a=new Art{part=part,style="Normal",baseMaterial=mid};
   art[(part,"Normal")]=new(){material=new Material(mats[mid]){name="Face47 "+part+" Normal"},art=a};
  }
  var retention=new HashSet<(string,string)>();
  EdgeArt[] edges;
  try{edges=JsonSerializer.Deserialize<EdgeArt[]>(File.ReadAllText(Path.Combine(dir,"edge-controls.json")),new JsonSerializerOptions{IncludeFields=true})??Array.Empty<EdgeArt>();}
  catch(Exception error){AssetCompatibility.Fault("face texture","edge-controls.json",error);edges=Array.Empty<EdgeArt>();}
  foreach(var edge in edges){
   if(edge==null||edge.pixels?.Length!=2||string.IsNullOrEmpty(edge.texture)){AssetCompatibility.Note("face texture",edge?.texture,null);continue;}
   if(!art.TryGetValue((edge.part,edge.style),out var entry))continue;var m=entry.material; var control=ContentFinder<Texture2D>.Get(edge.texture,false);if(control!=null&&edge.kind==3)retention.Add((edge.part,edge.style));m.SetTexture("_ArtControl",control);m.SetFloat("_ArtKind",edge.kind);m.SetVector("_ArtPixels",new(edge.pixels[0],edge.pixels[1],0,0));
  }
  foreach(var pair in art){if(pair.Value.material.mainTexture is Texture2D t)TextureEvidence.Add(new{part=pair.Key.Item1,style=pair.Key.Item2,t.width,t.height,t.mipmapCount,filter=t.filterMode.ToString(),t.anisoLevel});}
  SetEdgeMode(EdgeMode);
  foreach(var pair in art)if(pair.Key.Item1.StartsWith("Lash_",StringComparison.Ordinal))closedArt[pair.Key]=new Material(pair.Value.material){shader=DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackAlpha").Shader};
  EyeAssetContract47.Load(PlaybackMod.Pack.RootDir,data.irises.Where(a=>a?.style!=null).ToArray(),poses,retention);NormalBlinkLadder47.Init(poses);BrowSurfaceContact47.Init(poses);BrowBlinkMotion47.Init(poses);FaceEffects47.Init(original);FaceClock47.Init();
  foreach(var style in data.browStylesReady)if(art.ContainsKey(("Brow_Module_L",style))&&art.ContainsKey(("Brow_Module_R",style)))browStyles.Add(style);
  var lashStyles=data.lidStylesReady.Where(style=>art.ContainsKey(("Lash_Upper_L",style))&&art.ContainsKey(("Lash_Upper_R",style))).ToHashSet();
  foreach(var key in poses.Keys){
   if(key.Item1=="Mouth_Module")mouthStates.Add(key.Item3);
   if(key.Item1=="Head_Skin"&&lashStyles.Contains(key.Item2)&&new[]{"Lash_Upper_L","Lash_Upper_R","Eye_Sclera_L","Eye_Sclera_R"}.All(part=>poses.ContainsKey((part,key.Item2,key.Item3))))usableLids.Add((key.Item2,key.Item3));
  }
  foreach(var k in art.Keys)if(k.Item1=="Iris_Module_L"&&art.ContainsKey(("Iris_Module_R",k.Item2)))irisStyles.Add(k.Item2);
  Ready=true;
 }
 static bool UsableBrow(string style,string shape,string lid)=>browStyles.Contains(style)&&BrowBlinkMotion47.HasPair(style,shape,lid);
 static Vector4 V(float[] a)=>new(a[0],a[1],a[2],a[3]);
 static string TypeSuffix(string value,string prefix){if(value==null)return null;var key=(value,prefix);if(suffixes.TryGetValue(key,out var v))return v;v=value.StartsWith(prefix,StringComparison.Ordinal)?value.Substring(prefix.Length):null;suffixes[key]=v;return v;}
 static string Effective(string path,string logical){if(path==null)return logical;var key=(path,logical);if(effectiveNames.TryGetValue(key,out var v))return v;int slash=path.LastIndexOf('/');v=path.Substring(slash+1);if(v.EndsWith("_cover",StringComparison.Ordinal))v=v.Substring(0,v.Length-6);effectiveNames[key]=v;return v;}
 public static State Read(Pawn pawn){
  if(!Ready)return null;
  var s=states.GetOrCreateValue(pawn);
  if(s.frame==Time.frameCount)return s;
  long began=Stopwatch.GetTimestamp(),allocation=GC.GetAllocatedBytesForCurrentThread();
  s.frame=Time.frameCount;FaceClock47.Ensure(pawn);FaceSource47.Fill(pawn,s.source);Reads++;
  return ResolveChannels(pawn,s,began,allocation,null,0,0);
 }
 internal static State ReadBook(Pawn pawn,State s,int tick,float seconds,int width,int height){
  if(!Ready || !FaceSource47.ReadBookChannels(pawn,s.source,tick).complete)return null;
  s.frame=tick;s.previewTime=seconds;
  return ResolveChannels(pawn,s,Stopwatch.GetTimestamp(),GC.GetAllocatedBytesForCurrentThread(),seconds,width,height);
 }
 static State ResolveChannels(Pawn pawn,State s,long began,long allocation,float? seconds,int width,int height){
  var c=s.source.channels;var brow=c[1];var lid=c[2];var eye=c[3];var mouth=c[4];
  s.browStyle=brow.type=="Ratkin_Futomayu"?"Futomayu":TypeSuffix(brow.type,"Ratkin_Brow");s.browShape=Effective(brow.basicPath,brow.shape);
  s.lidStyle=TypeSuffix(lid.type,"Ratkin_Lid");
  // Use the game's actual sleep flag. A pawn can be lying in bed and awake.
  s.lidShape=!pawn.Dead&&pawn.jobs?.curDriver?.asleep==true?"close":lid.shape=="ratdown"?"ratdown":Effective(lid.coverMask,lid.shape);
  // The installed controller sometimes reuses its normal cover mask for
  // its real half state; opt-in A/B uses the existing authored half mesh
  // for both arms rather than treating that reused mask as open.
  if((JellyEyes47.Enabled||s.lidStyle=="Normal"&&NormalBlinkLadder47.Requested)&&s.lidShape=="normal"&&lid.shape=="half"&&poses.ContainsKey(("Head_Skin",s.lidStyle,"half")))
   s.lidShape="half";
  s.irisStyle=TypeSuffix(eye.type,"Ratkin_Eye");s.mouthStyle=TypeSuffix(mouth.type,"Ratkin_Mouth");s.mouthShape=Effective(mouth.basicPath,mouth.shape);s.browColor=brow.color;
  s.mouthCoverShape=Effective(mouth.coverPath,null);
  if(!usableLids.Contains((s.lidStyle,s.lidShape))||!irisStyles.Contains(s.irisStyle)||!poses.ContainsKey(("Mouth_Module",s.mouthStyle,s.mouthShape))||!UsableBrow(s.browStyle,s.browShape,s.lidStyle))
  {
   if(seconds.HasValue)return null;
   SelectCompatible(pawn,s,brow,lid,eye,mouth);
  }
  else s.noBrow=s.noIris=s.noLid=s.noMouth=false;
  var browPoseKey=(s.browShape,s.lidStyle,s.lidShape);if(!browPoseNames.TryGetValue(browPoseKey,out s.browPose)){s.browPose=s.browShape+"__"+s.lidStyle+"__"+s.lidShape;browPoseNames.Add(browPoseKey,s.browPose);}

  s.valid=s.lidStyle!=null;
  if(!s.valid){Unsupported++;FinishRead(began,allocation);return s;}
  // The fourth expression component is a live skin cue mask; replay uses zero.
  const int coldSkin=1, fearInk=2;
  int skinCues=(c[0].shape=="cold"?coldSkin:0) |
      (c[5].shape=="gloomy"&&s.mouthShape=="puzzle"?fearInk:0);
  s.expression=new(c[0].shape is "blush" or "hot"?.72f:c[5].shape=="cheerful"?.22f:0,c[5].shape=="gloomy"?.6f:0,0,skinCues);
  NormalBlinkLadder47.Update(s,seconds??Time.unscaledTime);UpdateIris(s,true);UpdateIris(s,false);FaceEffects47.Update(s);s.closedLash.SetVector("_LashCoverage",new(EdgeMode>0?1:0,seconds.HasValue?width:Screen.width,seconds.HasValue?height:Screen.height,0));FinishRead(began,allocation);return s;
 }
 static void SelectCompatible(Pawn pawn,State s,FaceSource47.Channel brow,FaceSource47.Channel lid,FaceSource47.Channel eye,FaceSource47.Channel mouth){
  static bool Empty(string kind)=>kind!=null&&(kind.Equals("None",StringComparison.OrdinalIgnoreCase)||kind.EndsWith("_None",StringComparison.OrdinalIgnoreCase));
  s.noBrow=Empty(brow.type);s.noIris=Empty(eye.type);s.noMouth=Empty(mouth.type);s.noLid=Empty(lid.type);
  if(!s.noLid&&!usableLids.Contains((s.lidStyle,s.lidShape))){
   if(!usableLids.Any(x=>x.Item2==s.lidShape))s.lidShape="normal";
   s.lidStyle=AssetCompatibility.Pick(pawn.thingIDNumber,"lid",lid.type,s.lidShape,data.lidStylesReady,k=>usableLids.Contains((k,s.lidShape)));
  }
  // With no lid model the packaged base head still supports independent mouth, iris and brow layers.
  if(s.noLid||s.lidStyle==null){s.lidStyle="Normal";s.lidShape="normal";}
  if(!s.noMouth&&!poses.ContainsKey(("Mouth_Module",s.mouthStyle,s.mouthShape))){
   if(!mouthStates.Contains(s.mouthShape))s.mouthShape="normal";
   s.mouthStyle=AssetCompatibility.Pick(pawn.thingIDNumber,"mouth",mouth.type,s.mouthShape,data.mouthStylesReady,k=>poses.ContainsKey(("Mouth_Module",k,s.mouthShape)));
  }
  if(!s.noIris&&!irisStyles.Contains(s.irisStyle))
   s.irisStyle=AssetCompatibility.Pick(pawn.thingIDNumber,"iris",eye.type,"both",irisStyles,k=>true);
  if(!s.noBrow&&!UsableBrow(s.browStyle,s.browShape,s.lidStyle)){
   if(s.browShape is not ("normal" or "angled" or "flat" or "s-shaped"))s.browShape="normal";
   s.browStyle=AssetCompatibility.Pick(pawn.thingIDNumber,"brow",brow.type,s.browShape+"/"+s.lidStyle,data.browStylesReady,k=>UsableBrow(k,s.browShape,s.lidStyle));
  }
 }
 static void FinishRead(long began,long allocation){ReadAllocatedBytes+=GC.GetAllocatedBytesForCurrentThread()-allocation;ReadMilliseconds+=(Stopwatch.GetTimestamp()-began)*1000.0/Stopwatch.Frequency;}
 public static void SetPostureGaze(State s,float gaze){
  if(s==null||s.postureGaze==gaze)return;
  s.postureGaze=gaze;UpdateIris(s,true);UpdateIris(s,false);
 }
 static void UpdateIris(State s,bool left){
  bool active=(s.previewAmount??JellyEyes47.Intensity)>0;
  if(s.noIris||s.irisStyle==null)return;
    if(JellyEyes47.Requested){
   var side=left?"_L":"_R"; var contact=default(EyeLidOverlap47.Contact);
   if(active&&EyeAssetContract47.IsLidDeclared(s.lidStyle)&&(NormalBlinkLadder47.Transition(s)||s.lidShape is not ("ratdown" or "close" or "wink"))&&
      poses.TryGetValue(("Iris_Module"+side,"Base","normal"),out var iris)&&
      poses.TryGetValue(("Lash_Upper"+side,s.lidStyle,"normal"),out var rest)&&
      poses.TryGetValue(("Lash_Upper"+side,s.lidStyle,s.lidShape),out var lid))
    contact=JellyEyes47.ExternalLidSurface?EyeLidOverlap47.Measure(iris,rest,Resolve(lid,s),true):EyeLidOverlap47.Measure(iris,rest,NormalBlinkLadder47.Surface("Lash_Upper"+side,s,lid));
   if(left)s.jellyLeft.Update(s.lidShape,true,contact,NormalBlinkLadder47.Active(s)?NormalBlinkLadder47.Closed(s):null,s);else s.jellyRight.Update(s.lidShape,false,contact,NormalBlinkLadder47.Active(s)?NormalBlinkLadder47.Closed(s):null,s);
  }
  var suffix=left?"_L":"_R";var fit=default(TerminalEyeAperture47.Fit);Part irisPart=null;
  if(s.valid&&s.lidStyle=="Normal"&&s.lidShape is ("normal" or "half" or "close")&&
     (JellyEyes47.ExternalLidSurface||NormalBlinkLadder47.Transition(s))&&
     poses.TryGetValue(("Iris_Module"+suffix,"Base","normal"),out irisPart)&&
     poses.TryGetValue(("Lash_Upper"+suffix,"Normal","normal"),out var upperRest)&&
     poses.TryGetValue(("Lash_Upper"+suffix,"Normal","close"),out var upperClosed)&&
     poses.TryGetValue(("Lash_Upper"+suffix,"Normal",s.lidShape),out var upperCurrent)&&poses.TryGetValue(("Eye_Sclera"+suffix,"Normal","normal"),out var scleraRest)&&poses.TryGetValue(("Eye_Sclera"+suffix,"Normal","close"),out var scleraClosed)){
   if(JellyEyes47.ExternalLidSurface)fit=TerminalEyeAperture47.Resolve(upperRest,upperClosed,Resolve(upperCurrent,s),scleraRest,scleraClosed,left,-1f);
   else fit=TerminalEyeAperture47.Resolve(upperRest,upperClosed,NormalBlinkLadder47.Surface("Lash_Upper"+suffix,s,upperCurrent),scleraRest,scleraClosed,left,s.lidStep/(float)NormalBlinkLadder47.Last);
  }
  var priorPhase=left?s.aperturePhaseL:s.aperturePhaseR; if(left)s.aperturePhaseL=fit.Phase;else s.aperturePhaseR=fit.Phase;
  var irisBlock=left?s.left:s.right;
  if(fit.Phase>0||priorPhase>0)TerminalEyeAperture47.Apply(irisBlock,fit,fit.Phase>0&&irisPart!=null?JellyEyes47.Matrix(irisPart,s,Matrix4x4.identity):Matrix4x4.identity);
  if(fit.Phase>0)TerminalEyeAperture47.Apply(left?(s.apertureL??=new()):(s.apertureR??=new()),fit,Matrix4x4.identity,true);
  var a=art[(left?"Iris_Module_L":"Iris_Module_R",s.irisStyle)].art;var eye=s.source.channels[3];var gaze=eye.offset+(left?eye.left:eye.right);var uv=V(a.uv)+V(a.gazeX)*Mathf.Clamp(gaze.x/.02f,-1,1)+V(a.gazeZ)*Mathf.Clamp((gaze.z+s.postureGaze)/.02f,-1,1)+V(a.alarm)*(s.lidShape=="ratdown"?1:0);
  var block=left?s.left:s.right;block.SetVector("_UvST",uv);if(JellyEyes47.Requested){var delta=JellyEyes47.CatchlightOffset(s,left);bool motionGlint=EyeAssetContract47.TryHighlight(s.irisStyle,out var rect)&&active;block.SetFloat("_ArtKind",motionGlint?4:3);block.SetVector("_ArtPixels",new(delta.x,delta.y,fit.Phase,2));if(motionGlint)block.SetVector("_Expression",rect);}var c=left?eye.resolvedColor:eye.resolvedColor2;if(c.a==0)c=Color.white;block.SetVector("_HairTone",new(c.r,c.g,c.b,1));
 }
 internal static IEnumerable<Part> FinalNeutralHeads(Part[] original){
  foreach(var authored in original.Where(part=>part.module.Owner.slot=="head")){
   yield return authored;
   foreach(var row in poses)
    if(row.Key.Item1==authored.mesh.name&&row.Key.Item3=="normal")yield return row.Value;
  }
 }
 internal static Part ResolveHeadBinding(Part authored,State state){
  // A change in eyelid pose must not replace the head used for static hat and hair fitting.
  return state?.lidStyle!=null&&poses.TryGetValue((authored.mesh.name,state.lidStyle,"normal"),out var neutral)
   ?neutral:authored;
 }
 public static Part Resolve(Part p,State s){
  if(s==null)return p;string name=p.mesh.name;
  var key=p.module.Owner.slot switch {"brows"=>(name,s.browStyle,s.browPose),"head" or "sclera" or "lids"=>(name,s.lidStyle,s.lidShape),"mouth"=>(name,s.mouthStyle,s.mouthShape),"iris"=>(name,"Base","normal"),_=>(name,"","")};
  var raw=poses.TryGetValue(key,out var result)?result:p;
  if(!NormalBlinkLadder47.Active(s)&&BrowSurfaceContact47.NativeDiscrete(name,s) is Part fixedBrow)return fixedBrow;
  return NormalBlinkLadder47.Surface(name,s,raw);
 }
 public static Material MaterialFor(Part p,int sub,State s,Material original){
  if(s==null)return original;if(sub!=0)return EdgeMode>0&&FaceLashCoverage47.Closed(p,s)?closedSide:original;var style=p.module.Owner.slot=="brows"?s.browStyle:p.module.Owner.slot=="iris"?s.irisStyle:p.module.Owner.slot=="lids"?s.lidStyle:null;
  if(EdgeMode>0&&FaceLashCoverage47.Closed(p,s)&&closedArt.TryGetValue((p.mesh.name,style),out var closed))return closed;
  return style!=null&&art.TryGetValue((p.mesh.name,style),out var a)?a.material:original;
 }
 public static MaterialPropertyBlock Properties(Part p,State s,MaterialPropertyBlock original)=>s!=null&&p.module.Owner.slot=="iris"?(p.mesh.name.EndsWith("_L")?s.left:s.right):s!=null&&p.module.Owner.slot=="sclera"?(p.mesh.name.EndsWith("_L")?(s.aperturePhaseL>0?s.apertureL:original):(s.aperturePhaseR>0?s.apertureR:original)):FaceLashCoverage47.Closed(p,s)?s.closedLash:original;
 public static bool DrawVisible(Part p,State s){
  if(s!=null&&(p.module.Owner.slot switch {"brows"=>s.noBrow,"iris"=>s.noIris,"mouth"=>s.noMouth,"lids"=>s.noLid,_=>false}))return false;
  if(JellyEyes47.Hidden(p,s))return false;
  if(s==null)return true;
  if(s.lidStyle=="Pointy"&&p.mesh.name.StartsWith("Eye_Corner",StringComparison.Ordinal))return false;
  // A shut eye has no visible sclera. Never infer terminal coverage from
  // a requested Normal state when its actual rendered ladder is still moving.
  if(s.valid&&p.module.Owner.slot=="sclera"){
   bool closed=NormalBlinkLadder47.Active(s)?NormalBlinkLadder47.Closed(s):s.lidShape=="close";
   bool winkLeft=s.lidShape=="wink"&&p.mesh.name=="Eye_Sclera_L";
   if(closed||winkLeft)return false;
  }
  return true;
 }
 public static void DrawTooth(Part p,State s,Matrix4x4 matrix,Material[] mats){
  if(s==null||s.mouthStyle!="Tooth"||s.mouthCoverShape!=s.mouthShape||p.mesh.name!="Mouth_Module"||!poses.TryGetValue(("Mouth_Tooth_47","Tooth",s.mouthShape),out var tooth))return;
  for(int i=0;i<tooth.materialIds.Length;i++)ElasticMotion52.Draw(tooth.mesh,matrix,mats[tooth.materialIds[i]],0,null,i);
  ToothDraws++;
 }
}

