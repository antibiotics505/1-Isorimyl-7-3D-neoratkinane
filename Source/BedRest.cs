using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

static class BedRest {
 sealed class Rest {
  public Building_Bed Bed;public IntVec3 Cell;public Rot4 Facing;public int Slot,PlacedFrame=-1;public Vector3 Pillow,Origin,HeadOffset;public float Padding,Top,PillowTop,Sink,AppliedSink,HipGap,ShoulderGap,MouthGap;
  public Vector3 CoverEdge;public float CollarBase;
  public Matrix4x4 InputRoot,PosedRoot;public int PoseFrame=-1;
  public bool Drawing,PatientBodyPublished;
  public Rest Nested()=>(Rest)MemberwiseClone();
  public JobDriver Driver;public bool Sleeping;public int Started,LastTick;public float Roll,HeadLead;
 }
 static readonly ConditionalWeakTable<Pawn,Rest> states=new();
 internal static bool InBed(Pawn p)=>Api.Dev.View3DActive&&p.Spawned&&!p.Dead&&p.GetPosture()!=PawnPosture.Standing&&p.CurrentBed()!=null;
 static bool Ours(Pawn p)=>PlaybackMod.Ready&&Clothing59.Scoped(p)&&InBed(p)&&Clothing59.CanDraw(p);
 // A pawn may render twice in one frame. Only the current figure can publish
 // a bed root, blanket edge or head measurement; keep the tick-based roll.
 internal static void BeginFigure(Pawn pawn){
  if(states.TryGetValue(pawn,out var s)){s.PoseFrame=-1;s.PlacedFrame=-1;s.PatientBodyPublished=false;}
 }
 static int SleepingSlot(Building_Bed bed,int? index)=>index??(bed.SleepingSlotsCount==1?0:-1);
 // Keep the native tessellated cover and its mattress/material sampling.
 // The host normally starts this mesh relative to its own head-only figure.
 internal static void HookBlanket(){
  var draw=AccessTools.Method(typeof(Api).Assembly.GetType("IsoRim.SleeperBlanket"),"Draw",
   new[]{typeof(Pawn),typeof(Building_Bed),typeof(Vector3),typeof(float),typeof(float),typeof(float)});
  var people=AccessTools.Method(typeof(Api).Assembly.GetType("IsoRim.People"),"Draw",
   new[]{typeof(Pawn),typeof(Vector3),typeof(bool)});
  if(draw==null||people?.ReturnType!=typeof(bool))return;
  try{
   var harmony=new Harmony("rimmod.ratkin.bed.blanket");
   harmony.Patch(people,prefix:new HarmonyMethod(typeof(BedRest),nameof(BeginNativeDraw)),
    finalizer:new HarmonyMethod(typeof(BedRest),nameof(EndNativeDraw)));
   harmony.Patch(draw,prefix:new HarmonyMethod(typeof(BedRest),nameof(AlignBlanket)));
  }
  catch(Exception e){Log.Warning("[Ratkin3D] Sleeper blanket attachment unavailable: "+e.GetBaseException().Message);}
 }
 // The host can choose its own figure without calling our provider. Open an
 // empty placement at the native entry even when the provider will be skipped.
 readonly record struct DrawScope(Rest Active,Rest Outer);
 static void BeginNativeDraw(Pawn __0,out DrawScope __state){
  __state=default;
  if(__0==null)return;
  if(!states.TryGetValue(__0,out var s)){
   if(!InBed(__0)||!PlaybackMod.InScope(__0))return;
   s=states.GetOrCreateValue(__0);
  }
  var outer=s.Drawing?s:null;
  if(outer!=null){
   // Only recursive draws of this sleeper need a copy. Restore the parent's
   // pillow, roll and measurements together when the nested call unwinds.
   s=s.Nested();states.AddOrUpdate(__0,s);
  }
  __state=new(s,outer);s.Drawing=true;BeginFigure(__0);
 }
 static void EndNativeDraw(Pawn __0,DrawScope __state){
  if(__state.Outer!=null)states.AddOrUpdate(__0,__state.Outer);
  else if(__state.Active!=null)__state.Active.Drawing=false;
 }
 static void AlignBlanket(Pawn __0,Building_Bed __1,ref Vector3 __2,float __3,float __4){
  if(!states.TryGetValue(__0,out var s)||s.Bed!=__1||s.PoseFrame!=Time.frameCount||!Ours(__0))return;
  var bed=RestUtility.CurrentBed(__0,out var index);
  if(bed!=__1||s.Slot!=SleepingSlot(bed,index)||s.Slot>=bed.SleepingSlotsCount)return;
  // API 82 starts its raised cover contour 0.14 native body units footward
  // of this origin. Keep its size, material, mesh builder and depth rules.
  var along=Quaternion.AngleAxis(__3,Vector3.up)*Vector3.forward;
  __2.x=s.CoverEdge.x-along.x*.14f*__4;
  __2.z=s.CoverEdge.z-along.z*.14f*__4;
 }
 internal static void Init(Harmony h){
  var people=AccessTools.TypeByName("IsoRim.People");
  h.Patch(AccessTools.Method(people,"BedHidesHeadgear"),postfix:new HarmonyMethod(typeof(BedRest),nameof(BedHeadgear)));
  h.Patch(AccessTools.Method(people,"Draw"),transpiler:new HarmonyMethod(typeof(BedRest),nameof(BedDraw)));
  h.Patch(AccessTools.Method(people,"MouthHeight"),transpiler:new HarmonyMethod(typeof(BedRest),nameof(BedMouth)));
 }
 static IEnumerable<CodeInstruction> BedDraw(IEnumerable<CodeInstruction> instructions)=>PatchBed(instructions,true);
 static IEnumerable<CodeInstruction> BedMouth(IEnumerable<CodeInstruction> instructions)=>PatchBed(instructions,false);
 static IEnumerable<CodeInstruction> PatchBed(IEnumerable<CodeInstruction> instructions,bool pose){
  var field=AccessTools.Field(typeof(BuildingProperties),"bed_showSleeperBody");
  var rotate=AccessTools.Method(typeof(Matrix4x4),nameof(Matrix4x4.Rotate),new[]{typeof(Quaternion)});
  int fields=0,turns=0;bool nextTurn=false;
  foreach(var i in instructions){
   if(i.LoadsField(field)){
    yield return i;yield return new CodeInstruction(OpCodes.Ldarg_0);
    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(BedRest),nameof(ShowBody)));fields++;nextTurn=pose;
   }else if(nextTurn&&i.Calls(rotate)){
    yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(i);
    i.operand=AccessTools.Method(typeof(BedRest),nameof(BedRotation));yield return i;turns++;nextTurn=false;
   }else yield return i;
  }
  if(fields!=1||turns!=(pose?1:0))throw new InvalidOperationException("Unexpected IsoRim bed pose sites");
 }
 static void BedHeadgear(Pawn pawn,ref bool __result){if(!__result&&PlaybackMod.Ready&&Clothing59.Scoped(pawn)&&InBed(pawn))__result=true;}
 // Placement prepares a root before the provider can claim the native body.
 // Publish it to other pawns only after both the body record and takeover succeed.
 internal static void PublishPatientBody(Pawn pawn,Matrix4x4 body){
  if(states.TryGetValue(pawn,out var s)&&s.PoseFrame==Time.frameCount&&s.PosedRoot.Equals(body))
   s.PatientBodyPublished=true;
 }
 // A caregiver may draw before a patient has been drawn in their new bed.
 internal static bool TryGetPatientBody(Pawn pawn,Building_Bed bed,int? index,out Matrix4x4 body){
  int slot=SleepingSlot(bed,index);
  if(slot>=0&&slot<bed.SleepingSlotsCount&&states.TryGetValue(pawn,out var s)&&s.PatientBodyPublished
     &&s.Bed==bed&&s.Slot==slot&&s.Cell==bed.Position&&s.Facing==bed.Rotation&&Ours(pawn)&&PlaybackMod.TryGetBodyFrame(pawn,out _)){
   body=s.PosedRoot;return true;
  }
  body=default;return false;
 }
 internal static bool Place(Pawn p,ref Vector3 drawLoc,ref float lift){
  if(!Ours(p))return false;
  var bed=RestUtility.CurrentBed(p,out var slotIndex);if(bed==null)return false;
  var s=Resolve(p,bed,slotIndex??0);
  drawLoc.x=s.Pillow.x-s.HeadOffset.x;drawLoc.z=s.Pillow.z-s.HeadOffset.z;
  s.Origin=drawLoc;s.PlacedFrame=Time.frameCount;s.AppliedSink=s.Sink;lift+=s.Padding-s.AppliedSink;return true;
 }
 static Rest Resolve(Pawn p,Building_Bed bed,int slot){
  var s=states.GetOrCreateValue(p);
  if(s.Bed!=bed||s.Slot!=slot||s.Facing!=bed.Rotation||s.Cell!=bed.Position){
   s.PatientBodyPublished=false;
   s.Bed=bed;s.Slot=slot;s.Cell=bed.Position;s.Facing=bed.Rotation;s.HeadOffset=Vector3.zero;
   s.Pillow=bed.GetSleepingSlotPos(slot).ToVector3Shifted();s.Sink=0;s.Top=Poses.FlatLyingHeight(bed,p);s.PillowTop=s.Top;
   s.Padding=Math.Clamp(Poses.FlatLyingHeight(bed,p)-Poses.SleeperHeight(p,bed),0,.15f);
   var form=Forms.For(bed);var entry=ModelLibrary.StyledEntry(bed)??form.model;
   if(form.form==Form3D.Model&&entry?.HasModel==true&&entry.Pick(bed) is {} mesh){
    ModelBaker.StartPlace(bed,entry,out float size,out float yaw);float baseY=0;
    ModelBaker.Place(bed,entry,mesh,size,ref yaw,ref baseY,out var center,out var fit,out _);
    var rotation=Quaternion.AngleAxis(yaw,Vector3.up);
    var matrix=Matrix4x4.TRS(new Vector3(center.x,baseY,center.z)+rotation*entry.def.offset,rotation,fit);
    var low=Vector3.one*float.MaxValue;var high=-low;
    // Pick this occupant's actual cushion on double beds. Models without a
    // named pillow use the game's native sleeping slot, including sleeping spots.
    for(int i=0;i<mesh.positions.Length;i++){
     if(mesh.materials[mesh.material[i]].name!="pillow")continue;
     var v=matrix.MultiplyPoint3x4(mesh.positions[i]);int owner=0;float distance=float.MaxValue;
     for(int j=0;j<bed.SleepingSlotsCount;j++){
      var at=bed.GetSleepingSlotPos(j).ToVector3Shifted();float dx=v.x-at.x,dz=v.z-at.z;
      if(dx*dx+dz*dz<distance){distance=dx*dx+dz*dz;owner=j;}
     }
     if(owner!=slot)continue;
     low=Vector3.Min(low,v);high=Vector3.Max(high,v);
    }
    if(high.x>=low.x){s.Pillow=(low+high)*.5f;s.PillowTop=high.y;}
   }
  }
  return s;
 }
 // Figure hooks run after the host has applied its own bed shift. Place the
 // owned model here and leave the native bed, blanket and other pawns alone.
 internal static void PrepareFigure(FigureFrame f,Matrix4x4 root){
  var pawn=f.Pawn;
  if(!f.Lying||f.Dead||f.Crawling||f.Carried||!Ours(pawn))return;
  var bed=RestUtility.CurrentBed(pawn,out var index);
  if(bed==null)return;
  int slot=SleepingSlot(bed,index);
  if(slot<0||slot>=bed.SleepingSlotsCount)return;
  var s=Resolve(pawn,bed,slot);
  float squash=Api.HeightSquash;
  if(!(squash>0))return;
  var posed=root*BedRotation(Quaternion.identity,pawn);
  s.PlacedFrame=Time.frameCount;
  var head=PlaybackMod.HeadPose(f);
  var face=(posed*head).MultiplyPoint3x4(new Vector3(0,.91f,0));
  var shift=new Vector3(s.Pillow.x-face.x,s.Padding/squash,s.Pillow.z-face.z);
  posed=Matrix4x4.Translate(shift)*posed;
  s.Origin=posed.MultiplyPoint3x4(Vector3.zero);
  s.AppliedSink=0;
  var at=(posed*head).MultiplyPoint3x4(new Vector3(0,.91f,0));at.y*=squash;
  MeasureHead(pawn,at,posed,head);
  s.AppliedSink=s.Sink;
  s.InputRoot=root;
  s.PosedRoot=Matrix4x4.Translate(new Vector3(0,-s.AppliedSink/squash,0))*posed;
  var localNeck=BabyBody58.IsBaby(pawn)?BabyBody58.Neck:ChildBody57.IsChild(pawn)?ChildBody57.Neck:ChildBody57.AdultNeck;
  var neck=s.PosedRoot.MultiplyPoint3x4(localNeck);
  // The throat-to-face distance follows the authored age-specific head.
  s.CollarBase=localNeck.y-(.91f-ChildBody57.AdultNeck.y)
   *(BabyBody58.IsBaby(pawn)?BabyBody58.HeadScale:ChildBody57.IsChild(pawn)?ChildBody57.HeadScale:1f);
  var fit=Clothing59.HandPlacementFor(pawn);
  var shoulder=fit==null?neck:s.PosedRoot.MultiplyPoint3x4(DailyHands.BackOf(fit).Shoulder[2]);
  var axis=bed.Rotation.FacingCell.ToVector3();
  s.CoverEdge=s.Pillow+axis*Math.Max(Vector3.Dot(neck-s.Pillow,axis),Vector3.Dot((neck+shoulder)*.5f-s.Pillow,axis));
  s.PoseFrame=Time.frameCount;
 }
 internal static bool BodyUnderCover(FigureFrame f)=>f.BodyShown||
  (f.Lying&&!f.Dead&&states.TryGetValue(f.Pawn,out var s)&&s.PoseFrame==Time.frameCount);
 // Only the upper body surface is exposed above a native head-only duvet.
 // Each immutable source has at most one cut for each of the three head sizes.
 static readonly ConditionalWeakTable<Part,Dictionary<float,Mesh>> collars=new();
 internal static Mesh CollarMesh(Pawn pawn,Part part){
  if(!states.TryGetValue(pawn,out var rest)||rest.PoseFrame!=Time.frameCount)return null;
  var cache=collars.GetOrCreateValue(part);
  float level=rest.CollarBase;
  if(cache.TryGetValue(level,out var mesh))return mesh;
  var bounds=part.mesh.bounds;
  if(bounds.max.y<level){cache.Add(level,null);return null;}
  if(bounds.min.y>=level){cache.Add(level,part.mesh);return part.mesh;}
  var indices=new int[part.Topology.Length][];bool any=false;
  for(int sub=0;sub<indices.Length;sub++){
   var src=part.Topology[sub];var kept=new List<int>();
   for(int i=0;i<src.Length;i+=3){
    int a=src[i],b=src[i+1],c=src[i+2];
    if(part.basis[a].y<level||part.basis[b].y<level||part.basis[c].y<level)continue;
    kept.Add(a);kept.Add(b);kept.Add(c);
   }
   indices[sub]=kept.ToArray();any|=indices[sub].Length>0;
  }
  mesh=any?part.SlicePose(part,indices,0).mesh:null;
  cache.Add(level,mesh);return mesh;
 }
 internal static Matrix4x4 FigureRoot(FigureFrame f,Matrix4x4 root){
  if(f.Lying&&states.TryGetValue(f.Pawn,out var s)&&s.PoseFrame==Time.frameCount&&s.InputRoot.Equals(root))return s.PosedRoot;
  return root;
 }
 internal static void MeasureHead(Pawn p,Vector3 point,Matrix4x4 body,Matrix4x4 head){
  if(!states.TryGetValue(p,out var s)||s.PlacedFrame!=Time.frameCount)return;
  s.HeadOffset=point-s.Origin;
  var physical=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;float unit=physical.MultiplyVector(Vector3.right).magnitude;
  var fit=Clothing59.HandPlacementFor(p);if(fit==null){s.Sink=.045f*unit;return;}
  var contact=DailyHands.BackOf(fit);
  s.HipGap=contact.Height(contact.Hip,physical)-s.Top;s.ShoulderGap=contact.Height(contact.Shoulder,physical)-s.Top;
  s.MouthGap=(physical*head).MultiplyPoint3x4(DailyHands.Mouth).y-s.PillowTop;
  float radius=unit*fit.Radius;
  float near=Math.Min(s.HipGap,s.ShoulderGap),far=Math.Max(s.HipGap,s.ShoulderGap);
  // Let the mattress take a little of the sleeper's weight, using the actual
  // back and side of the worn model. Keep the mouth clear of the cushion.
  float contactDepth=s.AppliedSink+near*.65f+far*.35f+radius*.40f;
  float maxDepth=Math.Min(unit*fit.BodySize.y*.22f,s.AppliedSink+s.MouthGap-radius*.42f);
  maxDepth=Math.Min(maxDepth,Math.Max(radius*.66f,s.AppliedSink+near+radius*.92f));
  s.Sink=Math.Clamp(Math.Max(radius*.66f,contactDepth),0,Math.Max(0,maxDepth));
 }
 internal static (float sink,float hip,float shoulder,float mouth) ContactFor(Pawn p)=>states.TryGetValue(p,out var s)?(s.AppliedSink,s.HipGap,s.ShoulderGap,s.MouthGap):default;
 internal static Vector3 PillowFor(Pawn p)=>states.TryGetValue(p,out var s)?s.Pillow:Vector3.zero;
 static bool ShowBody(bool original,Pawn pawn)=>original||Ours(pawn);
 // Rotate once around the sleeper's long axis. FigureHook, hands, apparel, ears
 // and tail all receive the same rotated body. Bed slot, facing and native height
 // remain the game's. Game ticks freeze both the pause and the turn.
 static Matrix4x4 BedRotation(Quaternion lying,Pawn p){
  var basis=Matrix4x4.Rotate(lying);
  if(!Ours(p))return basis;
  var driver=p.jobs?.curDriver;bool sleeping=driver?.asleep==true;int tick=Find.TickManager.TicksGame;
  var s=states.GetOrCreateValue(p);int delta=Math.Clamp(tick-s.LastTick,0,60);
  if(s.Driver!=driver){s.Driver=driver;s.Started=tick;s.Sleeping=false;s.Roll=0;s.HeadLead=0;}
  if(s.Sleeping!=sleeping){s.Sleeping=sleeping;s.Started=tick;}
  s.LastTick=tick;
  uint id=unchecked((uint)p.thingIDNumber*747796405u);
  int period=1480+(int)((id>>11)%740),duration=78+(int)((id>>7)%38);
  int age=Math.Max(0,tick-s.Started),initial=380+(int)((id>>16)%360);
  float first=(id&1)==0?1:-1,angle=39+(id%10);
  if(!sleeping||age<initial){
   // A conscious patient may settle one shoulder occasionally. An unconscious
   // patient stays still. Wake-up blends out the previous sleeping position.
   float t=(age%period)/(float)period;
   float adjust=sleeping||p.Downed?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.51f,.56f,t))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.67f,.74f,t)));
   s.Roll=Mathf.MoveTowards(s.Roll,first*7*adjust,delta*.75f);
   s.HeadLead=Mathf.MoveTowards(s.HeadLead,sleeping?0:-s.Roll*.16f,delta*.38f);
  }
  else{
   int t=age-initial,segment=t/period;
   float from=Angle(segment%4),to=Angle((segment+1)%4);
   float u=Math.Min(1,(t%period)/(float)duration);
   s.Roll=Mathf.Lerp(from,to,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.96f,u)));
   // The face begins to turn before the trunk, and rests slightly nearer the pillow.
   s.HeadLead=Math.Clamp(Mathf.Lerp(from,to,Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.79f,u)))*.82f-s.Roll,-12,12);
  }
  // A little movement towards the supporting flank as the weight settles.
  float roll=Mathf.Sin(s.Roll*Mathf.Deg2Rad);
  return basis*Matrix4x4.Translate(new Vector3(roll*.034f,0,Math.Abs(roll)*.014f))*Matrix4x4.Rotate(Quaternion.AngleAxis(s.Roll,Vector3.up));
  float Angle(int slot)=>slot switch {1=>first*angle,3=>-first*(angle-3),_=>0};
 }
 internal static Matrix4x4 Head(Pawn p,Matrix4x4 local){
  if(!states.TryGetValue(p,out var s)||s.PlacedFrame!=Time.frameCount||s.LastTick!=Find.TickManager.TicksGame||s.HeadLead==0)return local;
  var neck=ChildBody57.AdultNeck;
  return local*Matrix4x4.Translate(neck)*Matrix4x4.Rotate(Quaternion.AngleAxis(s.HeadLead,Vector3.up))*Matrix4x4.Translate(-neck);
 }
 internal static float AngleFor(Pawn pawn)=>states.TryGetValue(pawn,out var s)&&s.PlacedFrame==Time.frameCount&&s.LastTick==Find.TickManager.TicksGame&&InBed(pawn)?s.Roll:0;
}

