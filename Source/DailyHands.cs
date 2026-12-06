using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

static class DailyHands {
 internal enum Act { None, Sow, Reap, Build, Floor, Roof, Remove, Cook, Carve, Sew, Stone, Hammer, Craft, Research, Eat, Feed, Tend, Rescue, Lift, Speak, Listen, Pray, Board, Throw, Billiards, Music, Read, Draw, Teach, Watch, Fire, Offer, Signal, Milk, Shear, Dose }
 sealed class State {
  public Act Kind;
  public JobDriver Driver;public Building Station;public CellRect StationRect;public float StationHeight; public Thing Ingredient;
  public int Toil=-1, Start, Style, SocialTick=-1000, Installed=-1000,FireHit=-1000, DrawnFrame=-1, HoldFrame=-1;
  public bool HoldSubmitted;
  public bool Speaker;public Vector3 EventSpot;public Pawn DosePatient;public int DoseTick=-1000;
  public Plant FieldTarget;public Vector3 FieldStep;public Pawn Partner;public Thing Held;public int AimTick=-1000;public float Facing,CarryYaw;public Vector3 HipOffset,ShoulderOffset;public bool MeasuredPassenger;public Vector3 PalmA,PalmB;public float PalmRadius,PassengerError;
  public Model Source;public ModelHandle Tool;public Vector3 Tip,WorkContact;public float WorkContactGap;public bool MeasuredContact;
  public Vector3 Left,Right,Hold,ApproachOffset,ApproachGoal;
  public float PlatformHeight,LiftGoal,MealScale,AimYaw;
  public Building PlacedStoolFor;
  public IntVec3 StoolCell;
  public Vector3 StoolPosition,StoolApproach,StoolBase,IncomingDrawPosition,StoolDrawPosition;
  public int StoolBaselineTick;public bool StoolFixed;
  public float StoolWidth,StoolHeight,StoolYaw;
  public int StoolLastUsed=-10000;public bool AimAtTarget;public int LiftTick;
  public float Weight;
  public double Time=double.NaN;
 }
 internal static Vector3 Mouth;
 internal sealed class BackContacts {
  internal Vector3[] Hip=new Vector3[5],Shoulder=new Vector3[5];
  internal BackContacts(HandPlacement.Result fit){
   for(int i=0;i<5;i++){
    float x=(i-2)*fit.BodySize.x*.17f;
    Hip[i]=new Vector3(x,fit.BodySize.y*.33f,float.PositiveInfinity);
    Shoulder[i]=new Vector3(x,fit.BodySize.y*.80f,float.PositiveInfinity);
   }
   var indices=new List<int>();
   foreach(var part in fit.Sources)for(int sub=0;sub<part.mesh.subMeshCount;sub++){
    part.mesh.GetTriangles(indices,sub);var verts=part.basis;
    for(int i=0;i<indices.Count;i+=3){
     var v=verts[indices[i]];var ab=verts[indices[i+1]]-v;var ac=verts[indices[i+2]]-v;
     float det=ab.x*ac.y-ab.y*ac.x;if(Math.Abs(det)<1e-9f)continue;
     Slice(Hip);Slice(Shoulder);
     void Slice(Vector3[] ring){
      float dy=ring[0].y-v.y;
      if(dy<Math.Min(0,Math.Min(ab.y,ac.y))||dy>Math.Max(0,Math.Max(ab.y,ac.y)))return;
      for(int j=0;j<ring.Length;j++){float dx=ring[j].x-v.x,u=(dx*ac.y-dy*ac.x)/det,w=(ab.x*dy-ab.y*dx)/det;
       if(u>=0&&w>=0&&u+w<=1)ring[j].z=Math.Min(ring[j].z,v.z+u*ab.z+w*ac.z);
      }
     }
    }
   }
   foreach(var ring in new[]{Hip,Shoulder}){
    if(!float.IsFinite(ring[2].z))ring[2].z=-fit.BodySize.z*.35f;
    for(int i=0;i<5;i++)if(!float.IsFinite(ring[i].z))ring[i]=ring[2];
   }
  }
  internal float Height(Vector3[] ring,Matrix4x4 physical){
   float y=float.MaxValue;foreach(var v in ring)y=Math.Min(y,physical.MultiplyPoint3x4(v).y);return y;
  }
 }
 static readonly ConditionalWeakTable<HandPlacement.Result,BackContacts> backs=new();
 internal static BackContacts BackOf(HandPlacement.Result fit)=>backs.GetValue(fit,static f=>new BackContacts(f));
 internal static Matrix4x4 PassengerBody(FigureFrame f,Matrix4x4 body){
  if(f.Pawn.CarriedBy is not {} carrier||!states.TryGetValue(carrier,out var s)||s.Held!=f.Pawn||!CurrentHold(carrier,s))return body;
  var fit=Clothing59.HandPlacementFor(f.Pawn);if(fit==null)return body;
  var physical=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;
  var scale=new Vector3(physical.MultiplyVector(Vector3.right).magnitude,physical.MultiplyVector(Vector3.up).magnitude,physical.MultiplyVector(Vector3.forward).magnitude);
  float side=s.Style==1?-1:1;
  // A diagonal cradle across the carrier's chest, following its actual facing.
  // Keep the passenger's own scale; head higher than legs, face gently upward.
  var turn=Quaternion.AngleAxis(s.CarryYaw,Vector3.up)*Quaternion.AngleAxis(side*(s.Style==2?64:67),Vector3.forward)*Quaternion.AngleAxis(side*32,Vector3.up);
  return Matrix4x4.Scale(new Vector3(1,1/Api.HeightSquash,1))*Matrix4x4.TRS(s.Hold,turn,scale)*Matrix4x4.Translate(new Vector3(0,-fit.BodySize.y*.565f,0));
 }
 internal static void Passenger(FigureFrame f,Matrix4x4 body){
  if(f.Pawn.CarriedBy is not {} carrier||!states.TryGetValue(carrier,out var s)||s.Held!=f.Pawn||!CurrentHold(carrier,s))return;
  var outfit=Clothing59.HandPlacementFor(f.Pawn);if(outfit==null)return;
  var rest=BackOf(outfit);
  var physical=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;
  var hip=physical.MultiplyPoint3x4(rest.Hip[2]);var shoulder=physical.MultiplyPoint3x4(rest.Shoulder[2]);
  // Cache offsets in the carrier's facing space, so turns do not leave grips a frame behind.
  var inverse=Quaternion.AngleAxis(-s.CarryYaw,Vector3.up);
  s.HipOffset=inverse*(hip-s.Hold);s.ShoulderOffset=inverse*(shoulder-s.Hold);s.MeasuredPassenger=true;
  var a=hip-Vector3.up*s.PalmRadius;var b=shoulder-Vector3.up*s.PalmRadius;
  s.PassengerError=Math.Min(Math.Max((a-s.PalmA).magnitude,(b-s.PalmB).magnitude),Math.Max((a-s.PalmB).magnitude,(b-s.PalmA).magnitude));
 }
 static readonly ConditionalWeakTable<Pawn,State> states=new();
 static readonly Func<Model,ModelHandle> modelHandle=AccessTools.Method(typeof(Api),"HandleOf").CreateDelegate<Func<Model,ModelHandle>>();
 internal static void Init(Harmony h){
  h.Patch(AccessTools.Method(typeof(Bill_Medical),nameof(Bill_Medical.Notify_BillWorkStarted)),postfix:new HarmonyMethod(typeof(DailyHands),nameof(Dosed)));
  h.Patch(AccessTools.Method(typeof(Blueprint_Install),nameof(Blueprint_Install.TryReplaceWithSolidThing)),postfix:new HarmonyMethod(typeof(DailyHands),nameof(Installed)));
  h.Patch(AccessTools.Method(typeof(Pawn_NativeVerbs),nameof(Pawn_NativeVerbs.TryBeatFire)),postfix:new HarmonyMethod(typeof(DailyHands),nameof(BeatFire)));
  InitSocial();
 }
 internal static void InitSocial(){
  var original=AccessTools.Method(typeof(Pawn_InteractionsTracker),nameof(Pawn_InteractionsTracker.TryInteractWith));
  var postfix=AccessTools.Method(typeof(DailyHands),nameof(Interacted));
  var installed=Harmony.GetPatchInfo(original);
  if(installed!=null&&System.Linq.Enumerable.Any(installed.Postfixes,patch=>patch.PatchMethod==postfix))return;
  new Harmony("rimmod.ratkin.dailyhands.social").Patch(original,postfix:new HarmonyMethod(postfix));
 }
 static void Installed(bool __result,Pawn workerPawn){
  if(!__result||workerPawn==null||!PlaybackMod.InScope(workerPawn))return;
  var s=states.GetOrCreateValue(workerPawn);s.Installed=Find.TickManager.TicksGame;s.EventSpot=workerPawn.DrawPos;
  if(ProductionOnly.Inactive)Log.Message($"[DailyHands event] install {s.Installed} {workerPawn.CurJobDef}");
 }
 // Native anesthesia is administered in Notify_BillWorkStarted, before the
 // zero-work recipe can leave its work toil or switch the patient to Wait_Downed.
 static void Dosed(Bill_Medical __instance,Pawn billDoer){
  if(__instance.recipe.workAmount>0||billDoer==null||!PlaybackMod.InScope(billDoer))return;
  var s=states.GetOrCreateValue(billDoer);s.DoseTick=Find.TickManager.TicksGame;s.DosePatient=__instance.GiverPawn;
  s.EventSpot=billDoer.DrawPos;
  if(ProductionOnly.Inactive)Log.Message($"[DailyHands event] dose {s.DoseTick} {billDoer.CurJobDef}");
 }
 static void BeatFire(bool __result,Pawn ___pawn){
  if(__result&&PlaybackMod.InScope(___pawn))states.GetOrCreateValue(___pawn).FireHit=Find.TickManager.TicksGame;
 }
 static void Interacted(bool __result,Pawn ___pawn,Pawn recipient,InteractionDef intDef){
  if(!__result||!PlaybackMod.Ready||!PlaybackMod.Enabled||!PlaybackMod.ShowHands||!___pawn.RaceProps.Humanlike||!recipient.RaceProps.Humanlike)return;
  Observe(___pawn,recipient,true);Observe(recipient,___pawn,false);
  static void Observe(Pawn p,Pawn partner,bool speaker){
   if(!PlaybackMod.InScope(p)||BabyBody58.IsBaby(p))return;
   var s=states.GetOrCreateValue(p);s.SocialTick=Find.TickManager.TicksGame;s.Speaker=speaker;s.Partner=partner;
  }
 }
 internal static void BeginToolPass(Pawn pawn){
  if(states.TryGetValue(pawn,out var s))s.DrawnFrame=-1;
 }
 static ModelHandle ToolHandle(State s,Model model){
  if(model==null)return null;
  if(s.Source!=model){s.Source=model;s.Tool=modelHandle(model);}
  return s.Tool;
 }
 internal static void NativeOffer(Pawn p,Model model){
  WorkToolHands.OfferDailyTool(p,model,ToolHandle(states.GetOrCreateValue(p),model));
 }
 static readonly Func<string,Model> part=AccessTools.Method(AccessTools.TypeByName("IsoRim.People"),"Part").CreateDelegate<Func<string,Model>>();
 static Model footstool,hammer;
 // The native standing draw computes ground height before invoking the figure hook.
 // Lift the complete figure once. The existing stool is a visual aid at tall benches.
 static void DrawStool(Vector3 origin,float yaw,float width,float height){
  if(height<=.012f)return;
  footstool??=part("stool");
  if(footstool==null)return;
  var stretch=new Vector3(width/(footstool.maxX-footstool.minX),height/footstool.maxY,width/(footstool.maxZ-footstool.minZ));
  DynamicModels.Draw(footstool,origin,yaw,stretch,Color.white,"Wood");
 }
 internal static (Vector3 pos,float scale,float height,float yaw,int id) StoolFor(Pawn p)=>states.TryGetValue(p,out var s)&&s.StoolFixed&&s.PlacedStoolFor!=null?
  (s.StoolPosition,s.StoolWidth,s.StoolHeight,s.StoolYaw,s.PlacedStoolFor.thingIDNumber):(Vector3.zero,0,0,0,0);
 // Independent, narrow newer-host compatibility. Reuse native lift and only
 // alter rendering of a verified Ratkin recipe/stone station or construction frame.
 static bool AtRecipeStool(Pawn p,State s){
  return s.PlacedStoolFor is {Spawned:true} bench&&p.Spawned&&!p.Downed&&!p.Drafted&&!p.pather.Moving
   &&p.Position==s.StoolCell&&p.jobs?.curDriver is {} driver&&driver==s.Driver
   &&p.CurJob.targetA.Thing==bench&&WorkToolHands.currentToil(driver)?.debugName=="DoRecipeWork";
 }
 static void AnchorStoolDrawOrigin(Pawn p,State s,ref Vector3 pos){
  s.IncomingDrawPosition=pos;
  if(!s.StoolFixed)return;
  if(!AtRecipeStool(p,s)){
   s.StoolFixed=false;s.PlacedStoolFor=null;s.LiftGoal=0;s.ApproachGoal=Vector3.zero;
   // A paused job handoff removes the stool before another simulation step.
   if(Find.TickManager.Paused){s.PlatformHeight=0;s.ApproachOffset=Vector3.zero;}
   return;
  }
  // The host may displace a standing figure as another pawn crosses its cell.
  // Keep the worker on the fixed prop during this native working toil only.
  pos.x=s.StoolDrawPosition.x;pos.z=s.StoolDrawPosition.z;
 }
 internal static float StationLift(Pawn pawn,ref Vector3 pos){
  float native=Carried.LiftOf(pawn,ref pos);
  if(!PlaybackMod.DailyActive||!PlaybackMod.ShowHands||!PlaybackMod.Enabled||!states.TryGetValue(pawn,out var s))return native;
  AnchorStoolDrawOrigin(pawn,s,ref pos);
  bool work=s.Kind is Act.Cook or Act.Carve or Act.Build && pawn.Spawned&&s.Driver==pawn.jobs?.curDriver&&!pawn.Downed&&!pawn.Drafted&&!pawn.pather.Moving;
  int tick=Find.TickManager.TicksGame,dt=s.LiftTick<=0?0:Math.Clamp(tick-s.LiftTick,0,10);s.LiftTick=tick;
  s.PlatformHeight=Mathf.MoveTowards(s.PlatformHeight,work?s.LiftGoal:0,dt*.026f);
  s.ApproachOffset=Vector3.MoveTowards(s.ApproachOffset,work?s.ApproachGoal:Vector3.zero,dt*.027f);
  pos+=s.ApproachOffset;
  return native+s.PlatformHeight;
 }
 internal static float WorkLift(Pawn pawn,ref Vector3 pos){
  float native=Carried.LiftOf(pawn,ref pos);if(BedRest.Place(pawn,ref pos,ref native))return native;
  if(!states.TryGetValue(pawn,out var s)||!PlaybackMod.ShowHands||!PlaybackMod.Enabled)return native;
  int tick=Find.TickManager.TicksGame,dt=Math.Clamp(tick-s.LiftTick,0,12);s.LiftTick=tick;
  AnchorStoolDrawOrigin(pawn,s,ref pos);
  bool working=pawn.Spawned&&s.Driver==pawn.jobs?.curDriver&&!pawn.Downed&&!pawn.pather.Moving;
  s.PlatformHeight=Mathf.MoveTowards(s.PlatformHeight,working?s.LiftGoal:0,dt*.024f);
  s.ApproachOffset=Vector3.MoveTowards(s.ApproachOffset,working?s.ApproachGoal:Vector3.zero,dt*.025f);
  pos+=s.ApproachOffset;return native+s.PlatformHeight;
 }
 internal static void FaceSubject(Pawn pawn,ref float yaw){
  if(pawn.Spawned&&states.TryGetValue(pawn,out var s)&&s.AimAtTarget&&s.Driver==pawn.jobs?.curDriver&&!pawn.pather.Moving){
   int tick=Find.TickManager.TicksGame,dt=Math.Clamp(tick-s.AimTick,0,7);if(tick-s.AimTick>14)s.Facing=yaw;
   s.Facing=Mathf.MoveTowardsAngle(s.Facing,s.AimYaw,dt*8f);s.AimTick=tick;yaw=s.Facing;
  }
 }
 internal static bool DrawHeldItem(Pawn p,Vector3 location,float yaw){
  if(!states.TryGetValue(p,out var s)||!CurrentHold(p,s)||s.Kind is not (Act.Eat or Act.Feed or Act.Offer or Act.Read or Act.Build or Act.Tend or Act.Dose))return false;
  Thing t=p.carryTracker?.CarriedThing;if(t==null||s.Kind is not (Act.Read or Act.Tend or Act.Build or Act.Dose)&&!t.def.IsIngestible)return false;
  if(s.Kind==Act.Read){
   var open=OpenBooks.For(t);if(open==null)return false;
   float size=Math.Min(.8f,s.MealScale/Math.Max(.03f,open.maxX-open.minX));
   DynamicModels.Draw(open,location,yaw,Vector3.one*size,SpriteColors.MeanFor(t),null);return true;
  }
  var vanilla=p.DrawPos;bool flip=false;
  if(p.jobs?.curDriver?.ModifyCarriedThingDrawPos(ref vanilla,ref flip)==true&&vanilla.ToIntVec3() is var cell&&cell!=p.Position&&cell.InBounds(p.Map)&&cell.HasEatSurface(p.Map))return false;
  var form=Forms.For(t.def);
  if(form.form==Form3D.Model&&form.model?.HasModel==true){
   var m=form.model.Pick(t);float size=s.MealScale/Math.Max(.01f,Math.Max(m.maxX-m.minX,m.maxZ-m.minZ));
   DynamicModels.Draw(m,location,yaw+form.model.def.rotation,Vector3.one*Math.Min(size,form.model.def.scale*.8f),form.model.def.spriteTint?SpriteColors.MeanFor(t):t.DrawColor,R3DTextures.StuffSwatch(t));return true;
  }
  float k=Math.Min(.8f,s.MealScale/Math.Max(.05f,Math.Max(t.Graphic.drawSize.x,t.Graphic.drawSize.y)));
  return SpriteSolids.DrawLying(t,location,Mathf.Clamp(Forms.ItemThickness(t.def)*k,.015f,.08f),k);
 }

 // Publish a hold only after all the skin meshes needed to support it were drawn.
 internal static void BeginFigure(Pawn pawn){
  if(states.TryGetValue(pawn,out var state))state.HoldSubmitted=false;
 }
 internal static void ConfirmHold(Pawn pawn,int submittedHands){
  if(!states.TryGetValue(pawn,out var state)||state.HoldFrame!=Time.frameCount)return;
  int required=state.Kind is Act.Read or Act.Rescue or Act.Lift?3:state.Style==1?2:1;
  state.HoldSubmitted=(submittedHands&required)==required;
 }

 // Native carried draws may follow a second figure pass or a job/item transfer in the same frame.
 static bool CurrentHold(Pawn p,State s)=>
  PlaybackMod.Enabled&&PlaybackMod.DailyActive&&PlaybackMod.ShowHands&&s.HoldSubmitted&&s.HoldFrame==Time.frameCount&&
  s.Held!=null&&ReferenceEquals(s.Held,p.carryTracker?.CarriedThing)&&
  ReferenceEquals(s.Driver,p.jobs?.curDriver)&&s.Toil==(p.jobs?.curDriver?.CurToilIndex??-1);

 internal static bool HeldAnchor(Pawn p,ref Vector3 hold){
  if(!states.TryGetValue(p,out var s)||!CurrentHold(p,s))return false;
  hold=s.Hold;return true;
 }

 // The source names below are from the installed toil factories. Collection waits,
 // pathing and instantaneous transfer toils are distinct from doing the recipe.
 internal static Act Select(Pawn p,Toil toil){
  var action=SelectToil(p,toil);
  // Resolve short native events before item ownership, so a carried-item
  // fade cannot swallow the gesture. Real work always keeps its own action.
  if((action is Act.None or Act.Pray or Act.Watch)&&!p.Drafted&&states.TryGetValue(p,out var s)){
   int tick=Find.TickManager.TicksGame;
   if((p.DrawPos-s.EventSpot).MagnitudeHorizontal()<.66f){
    if(tick-s.DoseTick is >=0 and <35)return Act.Dose;
    if(tick-s.Installed is >=0 and <31)return Act.Build;
   }
  }
  return action;
 }
 static Act SelectToil(Pawn p,Toil toil){
  var job=p.CurJob;if(job==null||toil==null)return Act.None;
  string n=toil.debugName,def=job.def.defName;
  if(def=="HaulToContainer"&&job.targetB.Thing is Blueprint_Install&&p.carryTracker?.CarriedThing!=null&&
    (job.targetB.Cell.ToVector3Shifted()-p.DrawPos).MagnitudeHorizontal()<1.65f)return Act.Lift;
  if(p.jobs.curDriver is JobDriver_TakeToBed){
   if(p.carryTracker?.CarriedThing is Pawn)return Act.Rescue;
   if(job.targetA.Thing is Pawn {Spawned:true} patient&&p.pather.Moving&&(p.DrawPos-patient.DrawPos).MagnitudeHorizontal()<1.55f)return Act.Lift;
  }
  // Zero-work medicine is applied immediately on arrival. Prepare during the
  // final approach to the patient, not while fetching ingredients elsewhere.
  if(!p.Drafted&&def=="DoBill"&&job.bill is Bill_Medical&&job.RecipeDef.workAmount==0&&
    job.targetA.Thing is Pawn {Spawned:true} recipient&&p.pather.Destination.Cell==recipient.InteractionCell&&
    (p.DrawPos-recipient.DrawPos).MagnitudeHorizontal()<1.8f)return Act.Dose;
  if(p.pather.Moving||p.Drafted||toil.defaultCompleteMode is not (ToilCompleteMode.Delay or ToilCompleteMode.Never or ToilCompleteMode.FinishedBusy))return Act.None;
  if(def=="DoBill"&&n=="DoRecipeWork"){
   var station=job.targetA.Thing;
   if(station is Pawn||job.bill is Bill_Medical)return job.RecipeDef?.workAmount==0?Act.Dose:Act.Tend;
   string bench=station?.def.defName??"";
   if(bench.Contains("Butcher"))return Act.Carve;
   if(bench=="DrugLab")return Act.Craft;
   if(bench.Contains("Stove")||bench.Contains("Campfire")||job.RecipeDef?.workSkill==SkillDefOf.Cooking)return Act.Cook;
   if(bench.Contains("Tailor")||bench.Contains("Sew"))return Act.Sew;
   if(bench.Contains("Stonecutt"))return Act.Stone;
   if(bench.Contains("Smithy")||bench.Contains("Machining")||bench.Contains("Fabrication")||bench.Contains("Smelter")||bench.Contains("Sculpt")||bench.Contains("Crafting"))return Act.Hammer;
   return Act.Craft;
  }
  if(n=="Reading"&&def=="Reading")return Act.Read;
  if(n=="UninstallIfMinifiable"&&job.targetA.Thing is Building)return Act.Remove;
  if(n=="ChewIngestible")return def=="FeedPatient"?Act.Feed:def=="Ingest"?Act.Eat:Act.None;
  if(def=="TendPatient"&&toil.handlingFacing&&toil.tickIntervalAction!=null&&n is "Wait" or "WaitWith")return Act.Tend;
  if(def is "Tame" or "Train")return n=="StartFeedAnimal"?Act.Offer:n=="TalkToAnimal"?Act.Signal:Act.None;
  if(def=="FixBrokenDownBuilding"&&n=="Wait")return Act.Build;
  if(n=="LayDown"&&def is "WatchTelevision" or "Skygaze" or "Pray")return def=="Pray"?Act.Pray:Act.Watch;
  if(n!="MakeNewToils")return Act.None;
  return def switch{
   "Sow"=>Act.Sow,"Harvest" or "HarvestDesignated" or "CutPlant" or "CutPlantDesignated" when job.targetA.Thing is Plant {def.plant.IsTree:false}=>Act.Reap,
   "FinishFrame" or "Repair" or "SmoothWall"=>Act.Build,"BuildRoof" or "RemoveRoof"=>Act.Roof,
   "SmoothFloor" or "RemoveFloor"=>Act.Floor,"Uninstall" or "Deconstruct" or "DeconstructForBlueprint"=>Act.Remove,
   "Research"=>Act.Research,"Play_Chess" or "Play_GameOfUr" or "Play_Poker"=>Act.Board,"Play_Billiards"=>Act.Billiards,
   "Play_Horseshoes" or "Play_Hoopstone"=>Act.Throw,"Play_MusicalInstrument"=>Act.Music,"Reading"=>Act.Read,
   "Pray" or "Meditate" or "MeditatePray"=>Act.Pray,"Floordrawing"=>Act.Draw,"Lessongiving"=>Act.Teach,
   "Lessontaking" or "Workwatching" or "Skydreaming" or "Skygaze" or "WatchTelevision"=>Act.Watch,
   "BeatFire"=>Act.Fire,"Milk"=>Act.Milk,"Shear"=>Act.Shear,_=>Act.None
  };
 }
 internal static int StyleFor(Pawn p,Act a)=>(int)((unchecked((uint)p.thingIDNumber*747796405u+(uint)a*2891336453u)>>12)%3);
 internal static bool OwnsItem(Act a)=>a is Act.Eat or Act.Feed or Act.Offer or Act.Read or Act.Tend or Act.Rescue or Act.Build or Act.Lift or Act.Dose;
 internal static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,Act a,bool busy,ref Vector3 left,ref Vector3 right){
  var p=f.Pawn;int tick=Find.TickManager.TicksGame;
  states.TryGetValue(p,out var s);
  bool hadHold=s?.HoldFrame>=0;
  if(s!=null){
   s.HoldFrame=-1;
   if(!ReferenceEquals(s.Held,p.carryTracker?.CarriedThing)){s.Held=null;s.MeasuredPassenger=false;}
  }
  if((f.Dead||f.Carried||!p.Spawned)){if(s!=null){s.Weight=0;s.Kind=Act.None;s.LiftGoal=0;s.ApproachGoal=Vector3.zero;}return false;}
  if(a==Act.None&&s!=null&&tick-s.SocialTick is >=0 and <54&&!p.pather.Moving&&!p.Drafted)a=s.Speaker?Act.Speak:Act.Listen;
  if(p.jobs?.curDriver?.asleep==true||(f.Lying&&a is not (Act.None or Act.Watch or Act.Pray or Act.Read))||busy){if(s!=null){s.Weight=0;s.Kind=Act.None;s.LiftGoal=0;s.ApproachGoal=Vector3.zero;}return false;}
  if(s!=null){s.LiftGoal=0;s.ApproachGoal=Vector3.zero;s.AimAtTarget=false;
   if(a is (Act.Cook or Act.Carve)&&s.StoolFixed&&AtRecipeStool(p,s))
      DrawStool(s.StoolPosition,s.StoolYaw,s.StoolWidth,s.StoolHeight);
   else if(s.PlatformHeight>.012f&&s.PlacedStoolFor==null&&a==s.Kind&&a is not (Act.None or Act.Cook or Act.Carve)
      &&!p.pather.Moving&&s.Driver==p.jobs?.curDriver){
    // Legacy other jobs keep the existing transition; recipe stool is never animated.
    var origin=body.MultiplyPoint3x4(Vector3.zero);origin.y=0;
    float width=Math.Clamp(Math.Max(s.PlatformHeight*1.12f,fit.BodySize.x*body.MultiplyVector(Vector3.right).magnitude*1.5f),.23f,.58f);
    DrawStool(origin,f.Yaw,width,s.PlatformHeight);
   }
  }
  if(a==Act.None&&hadHold&&Find.TickManager.Paused)s.Weight=0;
  if(a==Act.None&&(s==null||s.Weight==0)){
   if(s!=null)s.Kind=Act.None;
   return false;
  }
  s??=states.GetOrCreateValue(p);
  var d=p.jobs?.curDriver;
  if(a!=Act.None&&(a!=s.Kind||d!=s.Driver||s.Toil!=d?.CurToilIndex)){
   if(s.Weight==0)s.Time=BodyPartMotion.PreciseClock;
   s.Start=tick;s.Driver=d;s.Toil=d?.CurToilIndex??-1;
   s.Station=null;s.Ingredient=null;s.FieldTarget=null;
   s.Style=StyleFor(p,a);
  }
  s.Kind=a;
  double time=BodyPartMotion.PreciseClock;
  float dt=double.IsFinite(s.Time)?(float)Math.Clamp(time-s.Time,0,12):0;s.Time=time;
  s.Weight=Mathf.MoveTowards(s.Weight,a==Act.None?0:1,dt/(a==Act.None?17f:11f));
  var physical=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;
  if(a!=Act.None){
   int age=tick-s.Start,style=s.Style;
   float h=fit.BodySize.y,w=fit.BodySize.x,r=fit.Radius,z=fit.WorkFront;
   float hand=Math.Max(r*1.18f,w*.26f),side=style==1?-1:1;
   // A stroke includes preparation, contact, and time to rest. Identity changes
   // the hand doing the work and the stroke shape, never the random state per frame.
   float phase=Mathf.Repeat(age/(style==2?77f:65f),1);
   float press=Beat(phase,.14f,.48f,.64f,.88f),draw=Mathf.Sin(phase*Mathf.PI*2),reach=0;
   var lead=new Vector3(side*hand,h*.69f,z+r*.35f);
   var support=new Vector3(-side*hand,h*.64f,z+r*.20f);
   var job=p.CurJob;
   var target=a==Act.Dose&&tick-s.DoseTick is >=0 and <35?s.DosePatient:job==null?null:(a==Act.Feed?job.targetB:job.targetA).Thing;
   if(a is Act.Speak or Act.Listen or Act.Fire){
    var facingTarget=a==Act.Fire?target:s.Partner;
    if(facingTarget?.Spawned==true){var direction=facingTarget.DrawPos-p.DrawPos;
     if(direction.MagnitudeHorizontal()>.12f){s.AimYaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;s.AimAtTarget=true;}
    }
   }
   bool desk=target is Building && a is Act.Cook or Act.Carve or Act.Sew or Act.Stone or Act.Hammer or Act.Craft or Act.Research or Act.Board or Act.Billiards or Act.Music;
   if(desk){
    var bench=(Building)target;
    if(s.Station!=bench){
     s.Station=bench;s.StationRect=bench.OccupiedRect();
     s.StationHeight=Forms.HeightOf(bench);
     if(a is Act.Cook or Act.Carve){
      try{float worktop=BenchTops.TopOf(bench);if(worktop>0)s.StationHeight=worktop;}
      catch(Exception e) when(e is TypeLoadException or MissingMemberException){}
      if(p.Map!=null)
       foreach(var cell in s.StationRect.Cells){
        foreach(var thing in cell.GetThingList(p.Map))
         if(a==Act.Carve?thing is Corpse:thing.def.IsIngestible){s.Ingredient=thing;break;}
        if(s.Ingredient!=null)break;
       }
     }
     if(a==Act.Music)s.StationHeight=Math.Min(s.StationHeight,.48f);
    }
    var rect=s.StationRect;
    var origin=physical.MultiplyPoint3x4(Vector3.zero);
    var edge=new Vector3(Math.Clamp(origin.x,rect.minX+.03f,rect.maxX+.97f),s.StationHeight,Math.Clamp(origin.z,rect.minZ+.03f,rect.maxZ+.97f));
    if(s.Ingredient is {Spawned:true} ingredient){
     // Game placed this real corpse on the bench. Prefer a bounded lateral adjustment,
     // rather than targeting a prop model that may not belong to the bill.
     var sideAlongEdge=Math.Abs(origin.x-edge.x)>Math.Abs(origin.z-edge.z)?Vector3.forward:Vector3.right;
     edge+=sideAlongEdge*Math.Clamp(Vector3.Dot(ingredient.DrawPos-edge,sideAlongEdge),-.43f,.43f);
    }
    var top=physical.inverse.MultiplyPoint3x4(edge);
    if(!f.Seated&&edge.y>.18f){
     var handLevel=physical.MultiplyPoint3x4(new Vector3(0,h*.84f,z+r*.7f));
     s.LiftGoal=Math.Clamp(s.PlatformHeight+edge.y-handLevel.y,0,a is Act.Cook or Act.Carve?.62f:.43f);
     var gap=edge-handLevel+s.ApproachOffset;gap.y=0;
     s.ApproachGoal=Vector3.ClampMagnitude(gap,a is Act.Cook or Act.Carve?.44f:.36f);
     if(a is Act.Cook or Act.Carve){
      // Place once in the map space of this working cell. No body matrix,
      // breath/IK/cloth animation or per-frame grip may rescale/rotate the prop.
      if(s.PlacedStoolFor!=bench||s.StoolCell!=p.Position||tick-s.StoolLastUsed>18){
       s.PlacedStoolFor=bench;s.StoolCell=p.Position;
       s.StoolFixed=false;s.StoolBaselineTick=tick;s.StoolBase=new Vector3(origin.x-s.ApproachOffset.x,0,origin.z-s.ApproachOffset.z);
      }
      if(!s.StoolFixed){
       var basePoint=new Vector3(origin.x-s.ApproachOffset.x,0,origin.z-s.ApproachOffset.z);
       if((basePoint-s.StoolBase).sqrMagnitude>.0001f){s.StoolBaselineTick=tick;s.StoolBase=basePoint;}
       if(tick-s.StoolBaselineTick>=12){
       s.StoolFixed=true;s.StoolDrawPosition=s.IncomingDrawPosition;
       s.StoolHeight=s.LiftGoal;
       s.StoolApproach=s.ApproachGoal;
       s.StoolPosition=origin-s.ApproachOffset+s.StoolApproach;s.StoolPosition.y=0;
       s.StoolWidth=Math.Clamp(Math.Max(s.StoolHeight*1.12f,fit.BodySize.x*f.Size*BodyProfile53.Relative(p)*1.5f),.25f,.56f);
       s.StoolYaw=f.Yaw;
       }
      }
      s.StoolLastUsed=tick;
      s.LiftGoal=s.StoolFixed?s.StoolHeight:0;
      s.ApproachGoal=s.StoolFixed?s.StoolApproach:Vector3.zero;
     }
    }
    lead.y=support.y=Math.Clamp(top.y+r*.62f,h*.51f,h*.95f);
    lead.z=support.z=Math.Clamp(top.z+r*.55f,z,z+w*.62f);
    if(a is Act.Cook or Act.Carve)lead.x+=Math.Clamp(top.x-lead.x,-r*.55f,r*.55f);
   }
   s.MeasuredContact=false;
   Vector3? frameEdge=null;
   if(a==Act.Build&&target is Frame build){
    var rect=build.OccupiedRect();
    var origin=physical.MultiplyPoint3x4(Vector3.zero);
    // The visible construction base is on the ground even for future tall buildings.
    const float y=.052f;
    frameEdge=new Vector3(Math.Clamp(origin.x,rect.minX+.019f,rect.maxX+.981f),y,Math.Clamp(origin.z,rect.minZ+.019f,rect.maxZ+.981f));
    var handLevel=physical.MultiplyPoint3x4(new Vector3(0,h*.57f,z+r*.9f));
    var gap=frameEdge.Value-handLevel+s.ApproachOffset;gap.y=0;
    s.ApproachGoal=Vector3.ClampMagnitude(gap,.45f);
   }
   bool tool=a is Act.Sow or Act.Reap or Act.Build or Act.Roof or Act.Floor or Act.Remove or Act.Carve or Act.Stone or Act.Hammer;
   // Native WorkAnimations supplies a hammer for Uninstall/Deconstruct, but
   // not for the uninstall subtoil of a furniture relocation job.
   var dailyTool=WorkToolHands.DailyToolFor(p);
   if(a==Act.Remove&&job?.def==JobDefOf.HaulToContainer&&dailyTool==null){
    hammer??=part("tool_hammer");dailyTool=ToolHandle(s,hammer);
   }
   if(tool&&dailyTool!=null){
    bool shaft=a is Act.Sow or Act.Reap;
    float scale=h/.80f,mid=shaft?.255f:a==Act.Carve?.035f:.075f;
    bool low=shaft||a==Act.Floor;
    float pitch=a switch {Act.Reap=>111,Act.Sow=>Mathf.Lerp(112,138,press),Act.Carve=>Mathf.Lerp(78,112,press),Act.Roof=>Mathf.Lerp(64,33,press),_=>Mathf.Lerp(low?103:62,low?140:99,press)};
    if(a==Act.Sow&&style==2)pitch=Mathf.Lerp(110,139,Beat(phase,.25f,.56f,.65f,.88f));
    float yaw=side*(a==Act.Reap?Mathf.Lerp(-23,21,press):style==2?14:5);
    var rot=Quaternion.Euler(pitch,yaw,side*(shaft?18:7));var pivot=lead;
    if(low)pivot.y=h*(a==Act.Reap?.46f:.43f);
    if(a==Act.Roof)pivot.y=h*.91f;
    if(a==Act.Remove)pivot.y=h*.56f;
    pivot.y-=r*.25f*press;pivot.z+=r*(.35f+press*.33f);
    if(shaft){pivot.x=side*w*.09f;pivot.z+=r*1.35f;}
    var tip=a switch {Act.Sow=>new Vector3(0,.62f,.07f),Act.Reap=>new Vector3(0,.74f,.38f),Act.Carve=>new Vector3(0,.26f,.014f),_=>new Vector3(0,.36f,.095f)};
    if(low||desk){
     float endPitch=a switch {Act.Sow=>style==2?139:138,Act.Reap=>111,Act.Floor=>140,Act.Carve=>112,_=>99};
     var impact=Quaternion.Euler(endPitch,yaw,side*(shaft?18:7));
     float goal=desk?s.StationHeight+.005f:a==Act.Reap?.085f:.008f;
     float yAtImpact=physical.MultiplyPoint3x4(pivot+impact*((tip-Vector3.up*mid)*scale)).y;
     pivot.y=Math.Clamp(pivot.y+(goal-yAtImpact)/physical.MultiplyVector(Vector3.up).y,h*.32f,h*1.08f);
    }
    if(frameEdge is Vector3 buildPoint){
     pivot.y=Mathf.Lerp(pivot.y,h*.30f,press);
     var edgeVector=(tip-Vector3.up*mid)*scale;
     var goal=physical.inverse.MultiplyPoint3x4(buildPoint)-pivot;
     if(goal.sqrMagnitude>.003f){
      var adjustment=Quaternion.FromToRotation(rot*edgeVector,goal);
      rot=Quaternion.Slerp(rot,adjustment*rot,press);
      pivot+=Vector3.ClampMagnitude(goal-rot*edgeVector,.14f)*press;
     }
    }
    var matrix=Matrix4x4.TRS(pivot,rot,Vector3.one*scale)*Matrix4x4.Translate(-Vector3.up*mid);
    s.Tip=physical.MultiplyPoint3x4(matrix.MultiplyPoint3x4(tip));
    if(frameEdge is Vector3 contactPoint){s.MeasuredContact=true;s.WorkContact=contactPoint;s.WorkContactGap=(s.Tip-contactPoint).magnitude;}
    if(shaft&&target is Plant crop){
     if(s.FieldTarget!=crop){
      float down=a==Act.Sow?138:111;
      var atContact=physical.MultiplyPoint3x4(pivot+Quaternion.Euler(down,0,side*18)*((tip-Vector3.up*mid)*scale));
      var delta=crop.DrawPos-atContact+s.ApproachOffset;delta.y=0;
      s.FieldTarget=crop;s.FieldStep=Vector3.ClampMagnitude(delta,.32f);
     }
     s.ApproachGoal=s.FieldStep;
    }
    if(shaft){float span=r*(style==2?1.32f:1.16f)/scale;lead=matrix.MultiplyPoint3x4(Vector3.up*(mid+span));support=matrix.MultiplyPoint3x4(Vector3.up*(mid-span));}
    else{lead=pivot;support.x=-side*hand;support.y-=r*.12f;}
    s.DrawnFrame=Time.frameCount;
    if(s.Weight>=1){
     f.AttachToBody(dailyTool,Matrix4x4.Scale(Vector3.one*BodyProfile53.Relative(p))*matrix,Color.white,"Wood");
     WorkToolHands.SubmittedDailyTool(p,dailyTool);
    }
   }else switch(a){
    case Act.Sow:case Act.Reap:case Act.Floor:case Act.Draw:
     lead.y=h*.40f+r*.35f*press;lead.x+=side*r*.55f*draw;lead.z+=r*.60f*press;support.y=h*.51f;break;
    case Act.Cook:
     // Quick small circular prep movement at the actual recipe work surface.
     lead.x+=side*r*.85f*draw;lead.y+=r*.32f*(1+Mathf.Sin(phase*Mathf.PI*2+.5f));
     lead.z+=r*(.48f+.62f*Mathf.Cos(phase*Mathf.PI*2));support.z+=r*.30f;break;
    case Act.Craft:
     if(style==2){float scoop=Beat(phase,.03f,.30f,.45f,.78f);lead.y+=r*.62f*scoop;support.x-=side*r*.16f*scoop;}
     lead.x+=side*r*.44f*draw;lead.z+=r*(style==2?.85f:.54f)*press;support.z+=r*.16f*press;break;
    case Act.Sew:case Act.Research:
     if(style==2){support.x-=side*r*.27f*press;lead.y+=r*(a==Act.Sew?.39f:.24f)*(1-press);}
     lead.z+=r*.55f*press;lead.x+=side*r*.42f*draw;lead.y+=r*(a==Act.Sew?.42f:.15f)*press;support.z+=r*.14f*(1-press);break;
    case Act.Eat:case Act.Feed:case Act.Offer:
     reach=Beat(Mathf.Repeat(age/(style==2?119f:99f),1),.10f,.35f,.55f,.83f);
     if(a==Act.Eat){
      support.x*=.76f;support.y=h*.77f;
      var mouth=(ChildBody57.IsChild(p)?ChildBody57.Head:Matrix4x4.identity).MultiplyPoint3x4(Mouth);
      var bite=mouth+new Vector3(side*r*.38f,0,r*1.08f);
      lead=Vector3.Lerp(new Vector3(side*hand,h*.83f,z+r*.22f),bite,reach);
     }
     else{lead.y=h*(a==Act.Feed?.62f:.53f)+r*.25f*reach;lead.z+=r*(.35f+1.18f*reach);}
     if(a!=Act.Eat)support.y=h*.60f;break;
    case Act.Dose:case Act.Tend:case Act.Milk:case Act.Shear:case Act.Signal:case Act.Fire:
     lead.y=h*(a==Act.Fire?.48f:a==Act.Milk?.46f:.61f);support.y=lead.y+r*.18f;
     lead.z+=r*(.3f+.82f*press);support.z+=r*(a==Act.Milk?.72f*(1-press):.25f);
     lead.y+=r*(a==Act.Fire?1.12f*(1-press):a==Act.Milk?-.55f*press:.33f*draw);
     if(a==Act.Fire){float impact=Beat(Math.Clamp((tick-s.FireHit)/42f,0,1),0,.18f,.31f,.88f);
      lead.z=z+r*(.30f+impact);lead.y=h*.50f+r*(.42f-impact);}
     if(a==Act.Dose){
      int since=tick-s.DoseTick;
      float touch=since is >=0 and <12?Beat(since/12f,0,.17f,.34f,1):0;
      lead.y=h*.61f;lead.z=z+r*(.35f+.65f*touch);support.z=z+r*.25f;
     }
     if(a==Act.Shear)lead.x+=side*r*.48f*draw;
     if(a==Act.Signal){
      float cue=Beat(Mathf.Clamp01(age/67f),.06f,.29f,.47f,.88f);
      lead.y=h*.62f+r*.88f*cue;lead.z=z+r*(.32f+.62f*cue);
     }break;
    case Act.Rescue:case Act.Lift:{
     float lower=a==Act.Lift?1:Mathf.InverseLerp(2,.65f,(job.targetB.Cell.ToVector3Shifted()-p.DrawPos).MagnitudeHorizontal());
     lead.y=support.y=h*(.61f-.15f*lower);lead.z=support.z=z+r*1.10f;lead.y+=r*.20f;
     if(a==Act.Rescue||a==Act.Lift&&p.carryTracker?.CarriedThing!=null){
      if(s.Held!=p.carryTracker.CarriedThing){s.Held=p.carryTracker.CarriedThing;s.MeasuredPassenger=false;}
      s.CarryYaw=f.Yaw;
      var middle=(lead+support)*.5f;
      s.Hold=physical.MultiplyPoint3x4(middle+Vector3.up*r*.80f);
      if(a==Act.Rescue&&s.MeasuredPassenger){
       var turn=Quaternion.AngleAxis(s.CarryYaw,Vector3.up);var hipOffset=turn*s.HipOffset;var shoulderOffset=turn*s.ShoulderOffset;
       var half=physical.inverse.MultiplyVector((shoulderOffset-hipOffset)*.5f);
       middle.z+=Math.Abs(half.z);float worldR=r*physical.MultiplyVector(Vector3.right).magnitude;
       s.Hold=physical.MultiplyPoint3x4(middle)+Vector3.up*worldR-(hipOffset+shoulderOffset)*.5f;
       var hip=physical.inverse.MultiplyPoint3x4(s.Hold+hipOffset-Vector3.up*worldR);
       var shoulder=physical.inverse.MultiplyPoint3x4(s.Hold+shoulderOffset-Vector3.up*worldR);
       bool shoulderOnLead=(shoulder.x>=hip.x)==(side>0);lead=shoulderOnLead?shoulder:hip;support=shoulderOnLead?hip:shoulder;
      }
      s.PalmA=physical.MultiplyPoint3x4(lead);s.PalmB=physical.MultiplyPoint3x4(support);s.PalmRadius=r*physical.MultiplyVector(Vector3.right).magnitude;
      s.HoldFrame=Time.frameCount;
     }
     break;}
    case Act.Pray:
     lead=side>0?fit.SleepHighRight:fit.SleepHighLeft;
     support=side>0?(style==2?fit.SleepHighLeft:fit.SleepLowLeft):fit.SleepLowRight;break;
    case Act.Watch when f.Lying&&!BedRest.InBed(p):
     // Ground relaxation follows the body length, not a standing social gesture.
     // These flank anchors already clear the full walking height/depth sweep.
     float restPhase=age*Mathf.PI*2/(150+12*style);
     float drift=(1-Mathf.Cos(restPhase))*.5f,follow=(1-Mathf.Cos(restPhase-.16f))*.5f;
     lead=side>0?fit.MotionRight:fit.MotionLeft;
     support=side>0?fit.MotionLeft:fit.MotionRight;
     lead+=Vector3.Scale(new Vector3(side*.006f*Mathf.Sin(drift*Mathf.PI),.006f+.074f*drift,0),fit.MotionScale);
     support+=Vector3.Scale(new Vector3(-side*.006f*Mathf.Sin(follow*Mathf.PI),.008f+.069f*follow,0),fit.MotionScale);
     break;
    case Act.Speak:case Act.Listen:case Act.Teach:case Act.Watch:
     float gesture=a is Act.Speak or Act.Listen?Mathf.Clamp01((tick-s.SocialTick)/54f):Mathf.Repeat(age/(style==2?245f:210f),1);
     if(a==Act.Teach||a==Act.Watch&&job?.def==JobDefOf.Lessontaking)gesture=Math.Clamp(Math.Min(age,tick-s.SocialTick)/66f,0,1);
     reach=Beat(gesture,.02f,.24f,.42f,.72f);
     var rest=side>0?fit.NarrowRight:fit.NarrowLeft;var raised=side>0?fit.RaisedRight:fit.RaisedLeft;
     lead=Vector3.Lerp(rest,raised,(a==Act.Listen||a==Act.Watch?.5f:1)*reach);
     support=side>0?fit.NarrowLeft:fit.NarrowRight;break;
    case Act.Board:case Act.Throw:case Act.Billiards:case Act.Music:case Act.Read:
     if(a==Act.Throw){
      long strokeTick=(long)tick+Gen.HashOffset(p)+33;
      phase=Mathf.Repeat((strokeTick%400)/400f,1);reach=Beat(phase,0,.075f,.09f,.18f);
     }
     else if(a==Act.Billiards)reach=Beat(Mathf.Clamp01((340-d.ticksLeftThisToil)/90f),0,.42f,.50f,1);
     else reach=Beat(Mathf.Repeat(age/(a==Act.Music?76f:183f),1),.08f,.25f,.38f,.58f);
     lead.z+=r*(a==Act.Music?.45f:1.0f)*reach;lead.y+=r*(a==Act.Throw?1.25f:.38f)*reach;
     if(a==Act.Music)support.z+=r*.42f*(1-reach);break;
    default:lead.z+=r*.67f*press;lead.y+=r*.55f*(1-press);break;
   }
   if(target is Pawn subject&&subject!=p&&subject.Spawned&&a is Act.Dose or Act.Tend or Act.Feed or Act.Offer or Act.Signal or Act.Milk or Act.Shear){
    // Aim for the near surface. A reclining patient and a standing animal have different
    // heights. Clamp the reach in body units so a large animal never pulls a hand away.
    var origin=physical.MultiplyPoint3x4(Vector3.zero);var at=subject.DrawPos;at.y=origin.y;
    var toward=at-origin;toward.y=0;
    float breadth=Mathf.Clamp(Mathf.Sqrt(subject.BodySize)*.27f,.12f,.5f);
    at-=toward.normalized*Math.Min(toward.magnitude,breadth);
    var bed=RestUtility.CurrentBed(subject,out var slot);
    at.y+=bed!=null?Forms.HeightOf(bed)+.09f:subject.GetPosture()!=PawnPosture.Standing?.13f:breadth*(a==Act.Milk?.9f:1.6f);
    if(bed!=null&&BedRest.TryGetPatientBody(subject,bed,slot,out var patientBody)){
     var face=(ChildBody57.IsChild(subject)?ChildBody57.Head:Matrix4x4.identity).MultiplyPoint3x4(Mouth);
     var contact=patientBody.MultiplyPoint3x4(a==Act.Feed?face:new Vector3(0,fit.BodySize.y*.73f,.08f));
     contact.y*=Api.HeightSquash;at=contact;
    }
    var aim=at-origin;aim.y=0;
    if(aim.sqrMagnitude>.01f){s.AimAtTarget=true;s.AimYaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;}
    var handAt=physical.MultiplyPoint3x4(new Vector3(0,lead.y,z+r*1.6f));
    var gap=at-handAt+s.ApproachOffset;gap.y=0;
    s.ApproachGoal=Vector3.ClampMagnitude(gap,a is Act.Feed or Act.Tend or Act.Dose?.46f:.27f);
    var local=physical.inverse.MultiplyPoint3x4(at);
    lead.x+=Math.Clamp(local.x,-w*.16f,w*.16f);lead.z+=Math.Clamp(local.z-lead.z,0,w*.48f);
    lead.y+=Math.Clamp(local.y-lead.y,-h*.13f,h*.23f);
    if(a==Act.Feed){
     var offered=new Vector3(Math.Clamp(local.x,-w*.51f,w*.51f),Math.Clamp(local.y,h*.45f,h*1.02f),Math.Clamp(local.z,z+.2f*r,z+w*.80f));
     lead=Vector3.Lerp(lead,offered,reach);
    }support.z+=Math.Clamp(local.z-support.z,0,w*.30f);
   }
   // Native carried items are rendered after the figure. Place the held food/book
   // at its support hand unless the native job explicitly sets it on a table.
   if(p.carryTracker?.CarriedThing is {} item&&a is Act.Eat or Act.Feed or Act.Offer or Act.Read or Act.Build or Act.Tend or Act.Dose){
    s.Held=item;
    s.MealScale=physical.MultiplyVector(Vector3.right).magnitude*(hand*2+r*1.65f);
    s.HoldFrame=Time.frameCount;
   }
   s.Left=side>0?support:lead;s.Right=side>0?lead:support;
  }
  bool holding=s.HoldFrame==Time.frameCount;
  bool supportingLoad=holding&&a is (Act.Rescue or Act.Lift);
  if(s.Weight<=0&&!holding)return false;
  // A passenger or lifted load is already placed against its two support points.
  if(supportingLoad||s.Weight>=1){left=s.Left;right=s.Right;}
  else if(s.Weight>0){
   if(HandPoses.LastPose==0&&!fit.PreferFolded){
    left=HandMotion.TransitionFromSide(left,s.Left,s.Weight,fit.TransitFront,fit.TransitLeftX);right=HandMotion.TransitionFromSide(right,s.Right,s.Weight,fit.TransitFront,fit.TransitRightX);
   }else{left=HandMotion.Transition(left,s.Left,s.Weight,fit.WorkFront);right=HandMotion.Transition(right,s.Right,s.Weight,fit.WorkFront);}
  }
  if(holding&&!supportingLoad){
   // The prop follows the submitted hand pose throughout the normal reach.
   var support=s.Style==1?right:left;
   var anchor=a==Act.Read?(left+right)*.5f+Vector3.up*fit.Radius*.5f:support+Vector3.up*fit.Radius*.80f;
   s.Hold=physical.MultiplyPoint3x4(anchor);
  }
  return true;
 }
 static float Beat(float t,float start,float contact,float hold,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,contact,t))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(hold,end,t)));
 internal static float RescueError(Pawn p)=>states.TryGetValue(p,out var s)&&s.MeasuredPassenger?s.PassengerError:float.PositiveInfinity;
 internal static int DoseAge(Pawn p)=>states.TryGetValue(p,out var s)?Find.TickManager.TicksGame-s.DoseTick:int.MaxValue;
 internal static (Vector3 tip,float lift,bool tool) ContactFor(Pawn p)=>states.TryGetValue(p,out var s)?(s.Tip,s.PlatformHeight,s.DrawnFrame==Time.frameCount):(Vector3.zero,0,false);
 internal static (Act kind,int style,float weight) SampleFor(Pawn p)=>states.TryGetValue(p,out var s)?(s.Kind,s.Style,s.Weight):(Act.None,-1,0);
}







