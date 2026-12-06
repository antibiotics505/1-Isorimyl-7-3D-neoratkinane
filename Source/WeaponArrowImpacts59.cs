using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 // Ephemeral appearance only: native Impact still destroys the projectile and
 // applies damage once. Twelve game seconds, with a two-second final fade.
 sealed class StuckArrow {
  public FlightPart Flight;public Thing Hit;
  public Matrix4x4 Matrix,HitLocal,DrawingMatrix;public Bounds Bounds;
  public bool SurfacePending;public int SurfaceTriangles,SurfaceModel;public float SurfaceShift;
  public Vector3 SurfaceOrigin,SurfaceDirection;
  public int Tick,ProjectileId,DrawFrame=-1;public string HitDef;public float Alpha=1;
 }
 static readonly ConditionalWeakTable<Map,List<StuckArrow>> stuckArrows=new();
 static readonly Dictionary<LoadedPart,Material[]> arrowFadeMaterials=new();
 static int arrowImpacts,arrowExpirations,lastImpactTick=-1;
 public static string ReviewLastImpactHitDef{get;private set;}
 public static int ReviewImpactCount=>arrowImpacts;
 public static int ReviewLastImpactAge=>lastImpactTick<0?-1:Find.TickManager.TicksGame-lastImpactTick;
 static Matrix4x4 ImpactTargetPose(Thing target){
  float yaw=target.Rotation.AsAngle;
  if(target is Pawn pawn){var drawn=Api.Dev.DrawnYaw(pawn,out int age);if(drawn.HasValue&&age<=1)yaw=drawn.Value;}
  return Matrix4x4.TRS(new Vector3(target.DrawPos.x,0,target.DrawPos.z),Quaternion.Euler(0,yaw,0),Vector3.one);
 }
 static void InitArrowImpacts(Harmony harmony){
  InitAnimalArrowSurface(harmony);
  harmony.Patch(AccessTools.DeclaredMethod(typeof(Projectile),"Impact"),
   prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(ArrowImpactPrefix)));
  harmony.Patch(AccessTools.Method(typeof(DynamicDrawManager),nameof(DynamicDrawManager.DrawDynamicThings)),
   postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(DrawStuckArrows)));
 }
 static void ArrowImpactPrefix(Projectile __instance,Thing hitThing,bool blockedByShield){
  var p=__instance;
  if(blockedByShield||!Enabled||!Api.ViewReady||!PlaybackMod.Enabled||!PlaybackMod.Ready
    ||!projectileParts.TryGetValue(p,out var flight))return;
  var path=Projectiles.PathOf(p,out float flown);if(path==null)return;
  var nock=Api.DrawnStart(p);path.lead=new Vector3(nock.x-path.origin.x,0,nock.z-path.origin.z);
  var row=Floors.On?Floors.RowOffset(p.Position.z):Vector3.zero;
  float t=flown;
  if(hitThing is Building){
   // The native collision is cell based. Put the visual tip on that building's
   // entered face, not at the cell centre behind the wall.
   var rect=hitThing.OccupiedRect();var origin=path.origin+path.lead;
   var delta=path.destination-origin;delta.y=0;
   var bounds=new Bounds(new Vector3((rect.minX+rect.maxX+1)*.5f,0,(rect.minZ+rect.maxZ+1)*.5f),new Vector3(rect.Width,100,rect.Height));
   if(bounds.IntersectRay(new Ray(new Vector3(origin.x,0,origin.z),delta.normalized),out float distance))t=Mathf.Clamp01(distance/delta.magnitude);
  }
  var tip=path.Point(t)-row;
  var direction=(path.Point(Mathf.Min(1,t+.001f))-path.Point(Mathf.Max(0,t-.001f))).normalized;
  if(hitThing==null){tip.y=.015f;direction=new Vector3(direction.x,-.32f,direction.z).normalized;}
  var part=flight.Asset.Parts[flight.Asset.Data.projectile.partId];
  var matrix=Matrix4x4.TRS(tip-direction*(part.Mesh.mesh.bounds.max.x*flight.Scale.x-.04f),Quaternion.FromToRotation(Vector3.right,direction),flight.Scale);
  stuckArrows.GetValue(p.Map,static _=>new()).Add(new StuckArrow{Flight=flight,Hit=hitThing,HitDef=hitThing?.def.defName,SurfacePending=hitThing is Pawn animal&&animal.RaceProps.Animal,
   HitLocal=hitThing==null?matrix:ImpactTargetPose(hitThing).inverse*matrix,Matrix=matrix,Bounds=part.Mesh.mesh.bounds,Tick=Find.TickManager.TicksGame,ProjectileId=p.thingIDNumber});
  arrowImpacts++;lastImpactTick=Find.TickManager.TicksGame;ReviewLastImpactHitDef=hitThing?.def.defName;
 }
 static void DrawStuckArrows(Map ___map){
  if(!stuckArrows.TryGetValue(___map,out var arrows))return;
  int tick=Find.TickManager.TicksGame;
  arrowExpirations+=arrows.RemoveAll(a=>tick-a.Tick>=720);
  if(!Enabled||!Api.ViewReady||!PlaybackMod.Enabled||!PlaybackMod.Ready||!DebugViewSettings.drawThingsDynamic)return;
  foreach(var a in arrows){
   // Any actual native hit Thing uses its own local attachment: this includes
   // pawns, animals, plants, loose items and buildings, without a Def allowlist.
   // If it is destroyed/despawned, retain the last visible world position.
   if(a.Hit?.Spawned==true&&a.Hit.Map==___map)a.Matrix=ImpactTargetPose(a.Hit)*a.HitLocal;
   var matrix=a.Matrix;
   var cell=((Vector3)matrix.GetColumn(3)).ToIntVec3();
   if(!cell.InBounds(___map)||cell.Fogged(___map)||Floors.On&&!Floors.RowMatrix(cell.z,out _))continue;
   var f=a.Flight;var part=f.Asset.Parts[f.Asset.Data.projectile.partId];
   ConfigurePartDrawing(f.Weapon.DrawColor,f.Block,f.Ink);
   a.Alpha=1-Mathf.Clamp01((tick-a.Tick-600)/120f);
   if(a.Alpha>=1)DrawPart(part,matrix,f.Block,f.Ink);
   else{
    // Use the existing public alpha material and its existing _Opacity channel.
    // Cache one material set per arrow asset, never per impact or frame.
    if(!arrowFadeMaterials.TryGetValue(part,out var materials)){
     materials=part.Surfaces.Select(m=>{var copy=new Material(m);copy.shader=DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackAlpha").Shader;return copy;}).ToArray();
     arrowFadeMaterials.Add(part,materials);
    }
    f.Block.SetFloat("_Opacity",a.Alpha);
    for(int i=0;i<materials.Length;i++)Api.SubmitFigureMesh(part.Mesh.mesh,materials[i],matrix,f.Block,FigureMeshFlags.LightPass,i);
    f.Block.SetFloat("_Opacity",1);
   }
   a.DrawingMatrix=Floors.DrawnMatrix(Matrix4x4.Scale(new Vector3(1,1/Api.HeightSquash,1))*matrix);a.DrawFrame=Time.frameCount;
  }
 }
 // Observe the existing animal draw once after a real native hit. Never call
 // FigureBounds/DrawFigure: those would re-enter drawing and mutate frame caches.
 static readonly List<StuckArrow> animalSurfaceWork=new();
 static void InitAnimalArrowSurface(Harmony harmony){
  Api.AddFigureDrawer(ObserveAnimalSurface,FigureKinds.Animals);
  harmony.Patch(AccessTools.Method(typeof(DynamicModels),nameof(DynamicModels.DrawLocal)),
   prefix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(ReadAnimalSurface)));
  harmony.Patch(AccessTools.Method(typeof(Animals),nameof(Animals.Draw)),
   postfix:new HarmonyMethod(typeof(WeaponEquipment59),nameof(FinishAnimalSurface)));
 }
 static bool ObserveAnimalSurface(FigureDrawContext context){
  animalSurfaceWork.Clear();
  if(context.ForOtherMod||context.Measuring||!Enabled||!PlaybackMod.Enabled||!PlaybackMod.Ready)return false;
  var pawn=context.Pawn;
  if(pawn?.Map is not {} map||!stuckArrows.TryGetValue(map,out var arrows))return false;
  foreach(var a in arrows){
   if(!a.SurfacePending||a.Hit!=pawn)continue;
   a.SurfaceShift=0;a.SurfaceTriangles=0;animalSurfaceWork.Add(a);
  }
  return false; // IsoRim still draws the entire animal normally.
 }
 static void ReadAnimalSurface(Model m,Vector3 position,float yaw,Matrix4x4 local){
  if(animalSurfaceWork.Count==0||m==null)return;
  // DrawLocal receives actual body pose, size and yaw. This is its pre-squash,
  // pre-floor matrix; Model.positions is the actual triangle soup, not its box.
  var inverse=(Matrix4x4.TRS(position,Quaternion.Euler(0,yaw,0),Vector3.one)*local).inverse;
  foreach(var a in animalSurfaceWork){
   // Observe is called before Animals.Advance. Use DrawLocal's newly advanced
   // yaw here, not the preceding frame's DrawnYaw.
   var root=Matrix4x4.TRS(new Vector3(position.x,0,position.z),Quaternion.Euler(0,yaw,0),Vector3.one);
   var matrix=root*a.HitLocal;
   a.SurfaceDirection=matrix.MultiplyVector(Vector3.right).normalized;
   a.SurfaceOrigin=matrix.MultiplyPoint3x4(new Vector3(a.Bounds.max.x,0,0))-a.SurfaceDirection*.04f;
   var origin=inverse.MultiplyPoint3x4(a.SurfaceOrigin);
   var direction=inverse.MultiplyVector(-a.SurfaceDirection);
   var vertices=m.positions;a.SurfaceTriangles+=vertices.Length/3;
   for(int i=0;i<vertices.Length;i+=3){
    var v=vertices[i];var edge1=vertices[i+1]-v;var edge2=vertices[i+2]-v;
    var p=Vector3.Cross(direction,edge2);float determinant=Vector3.Dot(edge1,p);
    if(Mathf.Abs(determinant)<1e-7f)continue;
    float inv=1/determinant;var offset=origin-v;float u=Vector3.Dot(offset,p)*inv;
    if(u<0||u>1)continue;
    var q=Vector3.Cross(offset,edge1);float w=Vector3.Dot(direction,q)*inv;
    if(w<0||u+w>1)continue;
    float distance=Vector3.Dot(edge2,q)*inv;
    // Farthest backward intersection is the incoming face, including when the
    // native cell-based endpoint has passed through the visible model.
    if(distance>a.SurfaceShift){a.SurfaceShift=distance;a.SurfaceModel=m.id;}
   }
  }
 }
 static void FinishAnimalSurface(Pawn pawn){
  foreach(var a in animalSurfaceWork){
   if(a.Hit!=pawn)continue;
   // No readable native mesh: keep the previous endpoint, without a retry loop.
   a.SurfacePending=false;
   if(a.SurfaceShift<=0)continue;
   a.Matrix=Matrix4x4.Translate(-a.SurfaceDirection*a.SurfaceShift)*ImpactTargetPose(pawn)*a.HitLocal;
   a.HitLocal=ImpactTargetPose(pawn).inverse*a.Matrix;
  }
  animalSurfaceWork.Clear();
 }
 public static object ArrowImpactSnapshot(Map map)=>new{arrowImpacts,arrowExpirations,
  arrows=stuckArrows.TryGetValue(map,out var list)?list.Select(a=>new{a.ProjectileId,a.HitDef,a.Tick,age=Find.TickManager.TicksGame-a.Tick,a.DrawFrame,a.Alpha,a.SurfacePending,a.SurfaceTriangles,a.SurfaceModel,a.SurfaceShift,
   matrix=Enumerable.Range(0,16).Select(i=>a.Matrix[i]).ToArray()}).ToArray():null};
 public static Vector3[] ReviewImpactCorners(Map map){
  if(!stuckArrows.TryGetValue(map,out var arrows))return Array.Empty<Vector3>();
  var points=new List<Vector3>();
  foreach(var a in arrows){
   if(Time.frameCount-a.DrawFrame>1)continue;
   var b=a.Bounds;
   foreach(float x in new[]{b.min.x,b.max.x})foreach(float y in new[]{b.min.y,b.max.y})foreach(float z in new[]{b.min.z,b.max.z})points.Add(a.DrawingMatrix.MultiplyPoint3x4(new Vector3(x,y,z)));
  }
  return points.ToArray();
 }
}
