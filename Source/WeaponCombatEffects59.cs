using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// Ratkin visual effects use the shared Core shaders and native combat clock.
// Slash mask: VRLabs Weapon-Slash (MIT); see WeaponEffects59/VRLabs-LICENSE.txt.
public static partial class WeaponEquipment59 {
 public static bool CombatEffectsEnabled=>PlaybackMod.EffectsActive;
 sealed class CombatFx {
  public Thing Item; public Map Map; public int Seen, ClockDomain, Attack=-1, FlashTick=-1;
  public double Flash=-1, LastTime=-1; public float FlashScale=1; public Material FlashMaterial;
  public readonly Vector3[] Base=new Vector3[12],Tip=new Vector3[12];
  public readonly double[] Times=new double[12]; public int Count;
  public RibbonUpload Ribbon,UploadedRibbon;
  public List<RibbonUpload> ExtraRibbons;
  public int MeshFrame=-1,MeshesUsed,HistoryVersion,UploadedVersion;
  public double UploadedAt;
  public readonly Vector3[] Vertices=new Vector3[24];
  public readonly Color[] Colours=new Color[24];
  public readonly Vector2[] Uv=new Vector2[24];
  public readonly MaterialPropertyBlock Block=new();
  public int RibbonDraws,FlashDraws,DistortionDraws,FlameDraws;
 }
 // Each upload owns the heat parameters that vary with its sampled fade.
 sealed class RibbonUpload {
  public readonly Mesh Mesh;public Vector3 Pivot;
  public readonly MaterialPropertyBlock Heat=new();
  public static readonly MaterialPropertyBlock Light=CreateLight();
  public RibbonUpload(Mesh mesh){
   Mesh=mesh;Heat.SetColor(fxSecond,Color.white);Heat.SetFloat(fxDistortion,.022f);
  }
  static MaterialPropertyBlock CreateLight(){
   var block=new MaterialPropertyBlock();
   block.SetColor(fxSecond,Color.white);block.SetFloat(fxDistortion,.022f);
   block.SetColor(fxColour,new Color(CombatTrailBrightness,CombatTrailBrightness,CombatTrailBrightness,1));
   return block;
  }
 }
 sealed class CombatTracer { public Color Colour; public int DrawFrame=-1,Draws; }
 static readonly Dictionary<Pawn,CombatFx> combatFx=new();
 static ConditionalWeakTable<Projectile,CombatTracer> combatTracers=new();
 public static int CombatTracerDrawCount { get; private set; }
 const float CombatTrailLifetime=.09f,CombatTrailBrightness=.95f;
 static Material slashMaterial,tracerMaterial,flameMaterial,heatMaterial; static int fxSweepFrame;
 static readonly MaterialPropertyBlock tracerBlock=new();
 static readonly int fxColour=Shader.PropertyToID("_Color"),fxDistortion=Shader.PropertyToID("_distortionIntensity"),
  fxSecond=Shader.PropertyToID("_Color2");
 static void InitCombatEffects(Harmony harmony) {
  if(!CombatEffectsEnabled)return;
  tracerMaterial=new Material(DefDatabase<FleckDef>.GetNamed("PlainFlash").graphicData.Graphic.MatSingle);
  slashMaterial=new Material(tracerMaterial){name="Ratkin VRLabs slash",mainTexture=ContentFinder<Texture2D>.Get("WeaponEffects59/SlashMask")};
  slashMaterial.renderQueue=3152; // Render the light after Core's queue-3151 background refraction.
  flameMaterial=CreateMuzzleFlame();
  heatMaterial=new Material(DefDatabase<ShaderTypeDef>.GetNamed("MoteGlowDistortBackground").Shader) {
   name="Ratkin swept refraction",mainTexture=ContentFinder<Texture2D>.Get("Things/Mote/Black")};
  // Core's Fleck parameter path starts with '/'; load this texture through ContentFinder directly.
  heatMaterial.SetTexture("_DistortionTex",ContentFinder<Texture2D>.Get("Things/Mote/MoteHellfireCannon_HeatWaveDistortion"));
  heatMaterial.SetFloat("_brightnessMultiplier",1);
  // Own material instances; never mutate the native Fleck material pool.
  foreach(var material in new[]{tracerMaterial,slashMaterial,flameMaterial,heatMaterial}) {
   material.SetColor(fxSecond,Color.white);
  }
  harmony.Patch(AccessTools.Method(typeof(Map),nameof(Map.Dispose)),
   postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(ReleaseMapEffects)));
  harmony.Patch(AccessTools.Method(typeof(Projectiles),nameof(Projectiles.ShotFlash)),
   prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(CombatFlashPrefix)));
  harmony.Patch(AccessTools.Method(typeof(Projectiles),nameof(Projectiles.DrawAt)),
   postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(CombatTracerDraw)));
 }
 static CombatFx FxFor(Pawn pawn,Thing item) {
  if(!combatFx.TryGetValue(pawn,out var fx))combatFx.Add(pawn,fx=new());
  if(fx.Item!=item||fx.Map!=pawn.Map||fx.ClockDomain!=BodyPartMotion.ClockDomain) {
   fx.Item=item;fx.Map=pawn.Map;fx.ClockDomain=BodyPartMotion.ClockDomain;fx.Count=0;fx.Attack=-1;fx.Flash=-1;fx.LastTime=-1;fx.FlashTick=-1;
  }
  fx.Seen=Time.frameCount;return fx;
 }
 // A second view may project a live effect, but cannot replace the pawn's
 // primary effect owner. A real discharge from a temporary item stays native.
 static CombatFx NestedEffectHistory(Pawn pawn,Thing item)=>
  combatFx.TryGetValue(pawn,out var fx)&&ReferenceEquals(fx.Item,item)&&ReferenceEquals(fx.Map,pawn.Map)&&fx.ClockDomain==BodyPartMotion.ClockDomain?fx:null;
 static bool CombatFlashPrefix(Map map,FleckDef fleck,float scale,Verb verb) {
  if(!CombatEffectsEnabled||verb?.CasterPawn is not {} p||!CombatMotionEnabled||
     !ReferenceEquals(map,p.Map)||!TryPresentation(p,verb.EquipmentSource,out var shown)||!shown.Held||!shown.HasMuzzle||
     shown.Asset.Sprite?.Kind is "bow" or "thrown"||shown.Asset.Data.projectile!=null)return true;
  double now=BodyPartMotion.PreciseClock;
  var fx=InFigurePass(p)&&figurePass.NestedPawn?NestedEffectHistory(p,shown.Item):FxFor(p,shown.Item);
  if(fx==null)return true;
  int tick=Find.TickManager.TicksGame;
  if(fx.FlashTick!=tick) {
   fx.FlashTick=tick;fx.Flash=now;fx.FlashScale=Mathf.Clamp(scale,.2f,1.1f);
   fx.FlashMaterial=fleck.graphicData.Graphic.MatSingle;
  }
  // Preserve IsoRim's observation counters. Only this successfully owned flash is replaced.
  Projectiles.Flashes++;Projectiles.LastFlasher=p;return false;
 }
 static void CombatProjectileFx(Projectile p) {
  if(!CombatEffectsEnabled||p.Launcher is not Pawn pawn||!CombatMotionEnabled
     ||!TryPresentation(pawn,projectileEquipment(p),out var shown)||!shown.Held
     ||p.def.projectile.flyOverhead||p.def.projectile.spinRate!=0)return;
  var asset=shown.Asset;
  if(asset.Data.projectile!=null||asset.Sprite?.Kind is "bow" or "thrown")return;
  combatTracers.Add(p,new(){Colour=p.EquipmentDef?.GetModExtension<WeaponSpriteOverride59>()?.tracerColor
   ??WeaponSpriteOverride59.DefaultTracerColor});
 }
 static void CombatTracerDraw(Projectile p) {
  if(!CombatEffectsEnabled||!Api.ViewReady||!PlaybackMod.Enabled||p.Map!=Find.CurrentMap
     ||!combatTracers.TryGetValue(p,out var tracer)||tracer.DrawFrame==Time.frameCount)return;
  if(Floors.On&&!Floors.RowMatrix(p.Position.z,out _))return;
  var path=Projectiles.PathOf(p,out float flown);if(path==null||path.lobbed)return;
  float length=(path.destination-path.origin).magnitude;
  if(length<.01f)return;
  float tail=Mathf.Max(0,flown-Mathf.Min(.9f,p.def.projectile.SpeedTilesPerTick*1.3f)/length);
  var a=path.Point(tail);var b=path.Point(flown);var delta=b-a;
  if(delta.sqrMagnitude<.0001f)return;
  // PathOf is already floor remapped; SubmitFigureMesh applies the floor itself.
  var row=Floors.On?Floors.RowOffset(p.Position.z):Vector3.zero;
  tracerBlock.SetColor(fxColour,tracer.Colour);
  FxCard((a+b)*.5f-row,delta,.025f,delta.magnitude,tracerMaterial,tracerBlock);
  tracer.DrawFrame=Time.frameCount;tracer.Draws++;CombatTracerDrawCount++;
 }
 static bool TrailSockets(Asset asset,out Socket bottom,out Socket top) {
  foreach(var pair in trailSocketPairs)
   if(asset.Sockets.TryGetValue(pair.Item1,out bottom)&&asset.Sockets.TryGetValue(pair.Item2,out top))return true;
  if(asset.Sprite?.Kind is "melee" or "pole") {
   top=asset.Sockets["muzzle"];
   bottom=new(top.Part,Vector3.Lerp(asset.Grips["main"].Point,top.Point,asset.Sprite.Kind=="pole"?.82f:.35f),top.Axis);
   return true;
  }
  bottom=top=default;return false;
 }
 static readonly (string,string)[] trailSocketPairs={
  ("trailBase","bladeTip"),("trailBase","tip"),("blade_trail_base","blade_trail_tip"),
  ("blade_trail_base","melee_tip"),("trailLower","trailUpper"),("trailHeel","trailTip"),
  ("trailBottom","trailTop"),("trailLeft","trailRight")};
 static void DrawCombatEffects(Pawn pawn,State s,EquipmentPlacement placed,PresentedEquipment shown) {
  if(!CombatEffectsEnabled||!OwnsCombatBody(pawn))return;
  bool nested=InFigurePass(pawn)&&figurePass.NestedPawn;
  if(!s.Pose.Held||pawn.Dead||pawn.Downed||pawn.jobs?.curDriver?.asleep==true) {
   if(!nested&&combatFx.TryGetValue(pawn,out var previous)){previous.Count=0;previous.Flash=-1;}return;
  }
  double now=BodyPartMotion.PreciseClock;
  var fx=nested?NestedEffectHistory(pawn,s.Item):FxFor(pawn,s.Item);
  float age=EffectAge(now,fx?.Flash??-1);
  if(fx!=null&&fx.Flash>=0&&MuzzleVisible(age)&&s.Asset.Sockets.TryGetValue(s.Pose.MuzzleSocket,out var muzzle)
     &&shown.Parts.ContainsKey(muzzle.Part)) {
   var m=placed.Root(s,muzzle.Part)*s.Pose.Parts[muzzle.Part].BodyLocal;
   MuzzleRay(m,muzzle,out var at,out var axis);
   DrawMuzzleFlash(age,fx.FlashScale,at,axis,View3D.Forward,fx.FlashMaterial,flameMaterial,fx.Block,SubmitMapCard);
   fx.FlashDraws++;
  }
  bool swinging=s.Pose.ActiveVerb?.verbProps.IsMeleeAttack==true
   &&s.Pose.AttackProgress is >=.18f and <=.72f;
  if(fx!=null&&TrailSockets(s.Asset,out var rootSocket,out var tipSocket)) {
   // The history advances with animation in its sampled world coordinates.
   // Reproject the entire sweep together when a second figure draws it here.
   var sampledBody=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*s.Body;
   if(!nested){
    if(s.Pose.AttackTick>=0&&fx.Attack!=s.Pose.AttackTick||now<fx.LastTime||EffectAge(now,fx.LastTime)>.2f)fx.Count=0;
    if(s.Pose.AttackTick>=0)fx.Attack=s.Pose.AttackTick;
    if(swinging&&(fx.Count==0||EffectAge(now,fx.Times[fx.Count-1])>=1f/120f)
       &&shown.Parts.ContainsKey(rootSocket.Part)&&shown.Parts.ContainsKey(tipSocket.Part)) {
     var a=(sampledBody*s.Pose.Parts[rootSocket.Part].BodyLocal).MultiplyPoint3x4(rootSocket.Point);
     var b=(sampledBody*s.Pose.Parts[tipSocket.Part].BodyLocal).MultiplyPoint3x4(tipSocket.Point);
     if(fx.Count==12){Array.Copy(fx.Base,1,fx.Base,0,11);Array.Copy(fx.Tip,1,fx.Tip,0,11);Array.Copy(fx.Times,1,fx.Times,0,11);fx.Count--;}
     fx.Base[fx.Count]=a;fx.Tip[fx.Count]=b;fx.Times[fx.Count++]=now;fx.HistoryVersion++;
    }
    fx.LastTime=now;
   }
   bool currentAttack=s.Pose.AttackTick<0||s.Pose.AttackTick==fx.Attack;
   if(currentAttack&&fx.Count>1&&EffectAge(now,fx.Times[fx.Count-1]) is >=0 and <CombatTrailLifetime){
    var bladeRoot=placed.Root(s,tipSocket.Part);
    var projection=bladeRoot==sampledBody?Matrix4x4.identity:bladeRoot*sampledBody.inverse;
    DrawCombatRibbon(fx,now,projection);
   }
  }
  // Decorative flame follows the authored region during native melee only.
  // It does not create Fire things or repeat the weapon's actual Burn damage.
  if(swinging&&s.Asset.Sockets.TryGetValue("flame_effect_region",out var flame)&&shown.Parts.ContainsKey(flame.Part)) {
   var m=placed.Root(s,flame.Part)*s.Pose.Parts[flame.Part].BodyLocal;var at=m.MultiplyPoint3x4(flame.Point);
   var along=m.MultiplyVector(flame.Axis).normalized;var block=fx?.Block??tracerBlock;
   for(int i=0;i<3;i++) {
    float wave=.5f+.5f*(float)Math.Sin(now/60*37+i*2.1f);
    block.SetColor(fxColour,new Color(1,.8f,.48f,.65f+wave*.25f));
    FxCard(at+along*((i-1)*.13f)+Vector3.up*.06f,Vector3.up,.14f,.18f+wave*.12f,flameMaterial,block);if(fx!=null)fx.FlameDraws++;
   }
  }
 }
 static void DrawCombatRibbon(CombatFx fx,double now,Matrix4x4 projection) {
  if(fx.MeshFrame!=Time.frameCount){fx.MeshFrame=Time.frameCount;fx.MeshesUsed=0;}
  var upload=fx.UploadedRibbon;
  if(fx.MeshesUsed==0||fx.UploadedVersion!=fx.HistoryVersion||fx.UploadedAt!=now){
   // Keep each submitted Mesh unchanged for this frame. Views of the same
   // upload share a slot, and later frames can reuse all of the slots.
   if(fx.MeshesUsed==0)upload=fx.Ribbon??=CreateRibbon(fx);
   else{
    var extra=fx.ExtraRibbons??=new();
    int slot=fx.MeshesUsed-1;
    if(slot==extra.Count)extra.Add(CreateRibbon(fx));
    upload=extra[slot];
   }
   upload.Pivot=UploadRibbon(fx,upload.Mesh,now);
   float fade=Mathf.Clamp01(1-EffectAge(now,fx.Times[fx.Count-1])/CombatTrailLifetime);
   upload.Heat.SetColor(fxColour,new Color(1,1,1,.9f*fade));
   fx.UploadedAt=now;fx.UploadedVersion=fx.HistoryVersion;fx.UploadedRibbon=upload;fx.MeshesUsed++;
  }
  // A submission can enter another view. Both layers belong to this upload and projection.
  var placement=projection*Matrix4x4.Translate(upload.Pivot);
  Api.SubmitFigureMesh(upload.Mesh,heatMaterial,placement*Matrix4x4.Scale(Vector3.one*1.22f),upload.Heat,FigureMeshFlags.None);fx.DistortionDraws++;
  Api.SubmitFigureMesh(upload.Mesh,slashMaterial,placement,RibbonUpload.Light,FigureMeshFlags.None);fx.RibbonDraws++;
 }
 static RibbonUpload CreateRibbon(CombatFx fx) {
  var mesh=new Mesh{name="Ratkin combat trail"};mesh.MarkDynamic();
  var triangles=new int[11*12];
  for(int i=0;i<11;i++) {
   int n=i*2,j=i*12;
   int[] quad={n,n+1,n+2,n+1,n+3,n+2,n+2,n+1,n,n+2,n+3,n+1};
   Array.Copy(quad,0,triangles,j,12);
  }
  mesh.vertices=fx.Vertices;mesh.uv=fx.Uv;mesh.triangles=triangles;
  return new RibbonUpload(mesh);
 }
 static Vector3 UploadRibbon(CombatFx fx,Mesh mesh,double now) {
  // Keep mesh coordinates near the pawn; the submission pivot identifies its floor.
  var pivot=fx.Base[fx.Count-1];
  for(int i=0;i<12;i++) {
   int sample=Math.Min(i,fx.Count-1);float alpha=Mathf.Clamp01(1-EffectAge(now,fx.Times[sample])/CombatTrailLifetime);
   var blade=fx.Tip[sample]-fx.Base[sample];
   fx.Vertices[i*2]=fx.Base[sample]-pivot;fx.Vertices[i*2+1]=fx.Tip[sample]+blade*.14f-pivot;
   fx.Colours[i*2]=fx.Colours[i*2+1]=new Color(.65f,.85f,1,alpha);
   // Unwrap the author's curved streak onto the actual swept blade surface.
   float theta=Mathf.Lerp(.15f,.85f,sample/(float)(fx.Count-1))*Mathf.PI;
   var radial=new Vector2(Mathf.Cos(theta),-Mathf.Sin(theta)); // Author mask occupies the lower image half (low Unity V).
   fx.Uv[i*2]=new Vector2(.5f,.5f)+radial*.12f;
   fx.Uv[i*2+1]=new Vector2(.5f,.5f)+radial*.48f;
  }
  mesh.vertices=fx.Vertices;mesh.colors=fx.Colours;mesh.uv=fx.Uv;mesh.RecalculateBounds();
  return pivot;
 }
 delegate void SubmitCard(Matrix4x4 matrix,Material material,MaterialPropertyBlock block);
 static void SubmitMapCard(Matrix4x4 matrix,Material material,MaterialPropertyBlock block)=>
  Api.SubmitFigureMesh(MeshPool.plane10,material,matrix,block,FigureMeshFlags.None);
 static Material CreateMuzzleFlame()=>new Material(DefDatabase<FleckDef>.GetNamed("BlastFlame").graphicData.Graphic.MatSingle);
 static void MuzzleRay(Matrix4x4 part,Socket socket,out Vector3 at,out Vector3 axis){
  at=part.MultiplyPoint3x4(socket.Point);axis=part.MultiplyVector(socket.Axis).normalized;
 }
 // Store render samples in simulation ticks, then convert only their local age to seconds.
 static float EffectAge(double now,double then)=>(float)((now-then)/60);
 const float MuzzleDuration=.10f;
 static bool MuzzleVisible(float age)=>age>=0&&age<MuzzleDuration;
 static void DrawMuzzleFlash(float age,float scale,Vector3 at,Vector3 axis,Vector3 cameraForward,
    Material flash,Material flame,MaterialPropertyBlock block,SubmitCard submit){
  if(!MuzzleVisible(age))return;
  float alpha=1-Mathf.SmoothStep(0,1,age/MuzzleDuration),size=scale*.20f;
  block.SetColor(fxColour,new Color(1,.92f,.8f,alpha));
  FxCard(at+axis*size*.35f,axis,size*.6f,size,flash,block,cameraForward,submit);
  block.SetColor(fxColour,new Color(1,1,1,alpha*.7f));
  FxCard(at+axis*size*.5f,axis,size*.45f,size*1.3f,flame,block,cameraForward,submit);
 }
 static void FxCard(Vector3 at,Vector3 along,float width,float length,Material material,MaterialPropertyBlock block)=>
  FxCard(at,along,width,length,material,block,View3D.Forward,SubmitMapCard);
 static void FxCard(Vector3 at,Vector3 along,float width,float length,Material material,MaterialPropertyBlock block,
    Vector3 forward,SubmitCard submit){
  block.SetColor(fxSecond,Color.white);
  along.Normalize();
  var face=-forward+along*Vector3.Dot(forward,along);
  if(face.sqrMagnitude<.0001f)face=Vector3.up;
  var matrix=Matrix4x4.TRS(at,Quaternion.LookRotation(along,face.normalized),new Vector3(width,1,length));
  submit(matrix,material,block);
 }
 static void ReleaseCombatFx(KeyValuePair<Pawn,CombatFx> pair) {
  if(pair.Value.Ribbon!=null)UnityEngine.Object.Destroy(pair.Value.Ribbon.Mesh);
  if(pair.Value.ExtraRibbons is {} extra)foreach(var upload in extra)UnityEngine.Object.Destroy(upload.Mesh);
  combatFx.Remove(pair.Key);
 }
 static void ReleaseMapEffects(Map __instance) {
  foreach(var pair in combatFx)
   if(ReferenceEquals(pair.Value.Map,__instance))ReleaseCombatFx(pair);
 }
 public static void RetireCombatEffects(bool all=false) {
  if(!all&&(!CombatEffectsEnabled||Time.frameCount-fxSweepFrame<120))return;
  fxSweepFrame=Time.frameCount;
  // .NET 10 permits removing entries during Dictionary enumeration.
  foreach(var pair in combatFx)
   if(all||!pair.Key.Spawned||pair.Key.Map!=pair.Value.Map||Time.frameCount-pair.Value.Seen>180)ReleaseCombatFx(pair);
  if(all)combatTracers=new();
 }
 // Review-only material readback, called once by the existing fixture outside timing.
 public static void RecordCombatFxMaterials(string directory) {
  foreach(var pair in new[]{("trail",slashMaterial),("flame",flameMaterial),("heat",heatMaterial)}) {
   var mat=pair.Item2;var colour=mat.GetColor("_Color");var second=mat.GetColor("_Color2");var uv=mat.GetVector("_MainTex_ST");
   var pixels=Api.ReadSpritePixels(mat.mainTexture,64);
   File.WriteAllText(Path.Combine(directory,"fx-material-"+pair.Item1+".json"),System.Text.Json.JsonSerializer.Serialize(new {
    revision="crisp-r9",trailLifetime=CombatTrailLifetime,trailBrightness=CombatTrailBrightness,shader=mat.shader.name,texture=mat.mainTexture.name,colour=new[]{colour.r,colour.g,colour.b,colour.a},
    second=new[]{second.r,second.g,second.b,second.a},uv=new[]{uv.x,uv.y,uv.z,uv.w},
    distortionTexture=mat.GetTexture("_DistortionTex")?.name,
    pixels=pixels?.Select(c=>new[]{c.r,c.g,c.b,c.a}).ToArray()}));
  }
 }
 public static object CombatRibbonSnapshot(Pawn p) {
  if(!combatFx.TryGetValue(p,out var fx)||fx.Count==0)return null;
  float area=0;for(int i=1;i<fx.Count;i++)area+=Vector3.Cross(fx.Tip[i-1]-fx.Base[i-1],fx.Base[i]-fx.Base[i-1]).magnitude;
  return new{fx.Count,age=EffectAge(BodyPartMotion.PreciseClock,fx.Times[fx.Count-1]),area,
   first=new[]{fx.Base[0].x,fx.Base[0].y,fx.Base[0].z},last=new[]{fx.Tip[fx.Count-1].x,fx.Tip[fx.Count-1].y,fx.Tip[fx.Count-1].z},
   indices=fx.Ribbon?.Mesh.GetIndexCount(0),vertices=fx.Ribbon?.Mesh.vertexCount};
 }
 public static object CombatEffectsSnapshot(Pawn p)=>combatFx.TryGetValue(p,out var fx)
  ?new{fx.Count,fx.Attack,fx.FlashTick,fx.RibbonDraws,fx.FlashDraws,fx.DistortionDraws,fx.FlameDraws}:null;
}
public sealed class CombatEffectsLifetime59:GameComponent {
 public CombatEffectsLifetime59(Game game){WeaponEquipment59.RetireCombatEffects(true);}
 public override void GameComponentUpdate()=>WeaponEquipment59.RetireCombatEffects();
}
