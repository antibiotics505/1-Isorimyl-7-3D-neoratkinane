using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

static class WorkToolHands {
 internal enum Action { None, Chop, Mine, Sweep }
 sealed class Grip {
  internal JobDriver Driver;
  internal Thing Target;
  internal ModelHandle Tool;
  internal Model Source;
  internal HandPlacement.Result Fit;
  internal float Extension;
  internal bool SurfaceSampled, BarkAim;
  internal float ActualBarkGap;
  internal Action Action;
  internal int Start, Period, Style, Frame=-1;
  internal Grip ForNestedDraw()=>(Grip)MemberwiseClone();
  internal float Weight, Phase;internal double LastTime=double.NaN;
  internal Vector3 Left, Right, Step, StepGoal, ContactPoint;
  internal int LastStepTick;
 }
 // The engine may skip Animate, or draw the same pawn recursively before it
 // finishes its first tool. Keep the offer and submission inside People.Draw.
 struct DrawPass {
  internal Pawn Pawn;
  internal Grip Grip;
  internal Model Offered,Submitted,DailySource;
  internal ModelHandle DailyTool;
  internal bool Entered,Observed;
 }
 [ThreadStatic] static DrawPass pass;
 [ThreadStatic] static Stack<DrawPass> parents;
 static void EnterDraw(Pawn __0,out bool __state){
  __state=true;
  if(pass.Entered)(parents??=new()).Push(pass);
  pass=new DrawPass{Pawn=__0,Entered=true};
  if(__0==null)return;
  DailyHands.BeginToolPass(__0);
  grips.TryGetValue(__0,out pass.Grip);
  if(parents==null)return;
  foreach(var outer in parents){
   if(outer.Pawn!=__0)continue;
   // Inner sampling may rebind the shaft, target and phase. Keep those changes
   // in the inner draw and resume the already sampled outer geometry on return.
   pass.Grip=outer.Grip?.ForNestedDraw()??new Grip();
   break;
  }
 }
 static void LeaveDraw(bool __state){
  if(__state)pass=parents is {Count:>0}?parents.Pop():default;
 }
 internal static ModelHandle DailyToolFor(Pawn pawn)=>pass.Pawn==pawn?pass.DailyTool:null;
 internal static void OfferDailyTool(Pawn pawn,Model model,ModelHandle tool){
  if(pass.Pawn!=pawn||!pass.Observed)return;
  pass.DailySource=model;pass.DailyTool=tool;
 }
 internal static void SubmittedDailyTool(Pawn pawn,ModelHandle tool){
  if(pass.Pawn==pawn&&ReferenceEquals(pass.DailyTool,tool)&&ReferenceEquals(pass.DailySource,pass.Offered))pass.Submitted=pass.Offered;
 }
 static readonly ConditionalWeakTable<Pawn,Grip> grips=new();
 static readonly Dictionary<(Model,int),ModelHandle> shafts=new();
 internal static readonly Func<JobDriver,Toil> currentToil=AccessTools.PropertyGetter(typeof(JobDriver),"CurToil").CreateDelegate<Func<JobDriver,Toil>>();
 static readonly AccessTools.FieldRef<JobDriver_Mine,int> pickCountdown=AccessTools.FieldRefAccess<JobDriver_Mine,int>("ticksToPickHit");
 static Func<Model,ModelHandle> handle;

 internal static int ReviewStyle=-1;
 internal static int CachedShafts=>shafts.Count;
 internal static float WeightForReview(Pawn pawn)=>grips.TryGetValue(pawn,out var grip)?grip.Weight:0;
 internal static Vector3 StepForReview(Pawn pawn)=>grips.TryGetValue(pawn,out var grip)?grip.Step:Vector3.zero;
 // These are private host seams, not IsoRim's promised API. Keep the public
 // FigureFrame attachment for drawing, and bridge the native work pass only
 // if its input/output sites and ordering are present in the installed build.
 const string Owner = "rimmod.ratkin.workhands";
 static bool legacyLift;
 static bool initializing;
 internal static bool BridgeActive { get; private set; }

 internal static void Init(bool initializeLegacyBedLift){
  if(initializing)return;
  initializing=true;
  var h=new Harmony(Owner);
  MethodInfo draw=null;
  bool attempted=false;
  try{
   var host=typeof(Api).Assembly;
   var people=host.GetType("IsoRim.People");
   draw=Require(people,"Draw",typeof(bool),typeof(Pawn),typeof(Vector3),typeof(bool));
   legacyLift=initializeLegacyBedLift;
   // Resolve every directly substituted method and shared model prerequisite before
   // Harmony touches the native draw method. This does not call engine rendering.
   handle=Require(typeof(Api),"HandleOf",typeof(ModelHandle),typeof(Model)).CreateDelegate<Func<Model,ModelHandle>>();
   _=currentToil;
   _=pickCountdown;
   var contract=FindContract(PatchProcessor.GetOriginalInstructions(draw));
   attempted=true;
   h.Patch(draw,prefix:new HarmonyMethod(typeof(WorkToolHands),nameof(EnterDraw)){priority=Priority.First},
    transpiler:new HarmonyMethod(typeof(WorkToolHands),nameof(WorkCalls)),
    finalizer:new HarmonyMethod(typeof(WorkToolHands),nameof(LeaveDraw)));
   var patch=Harmony.GetPatchInfo(draw);
   if(patch==null||!patch.Prefixes.Any(p=>p.owner==Owner)||!patch.Transpilers.Any(p=>p.owner==Owner)||!patch.Finalizers.Any(p=>p.owner==Owner))
    throw new InvalidOperationException("Harmony did not register the work renderer");
   BridgeActive=true;
   Log.Message($"[Ratkin3D] Work tool bridge active (IsoRim API {AssetCompatibility.HostVersion}; verified Animate → FigureHook → native tool, legacy lift={legacyLift}; station lift={!legacyLift&&contract.Lift>=0}).");
  }catch(Exception e){
   // Roll back the complete bridge if any of its three hooks failed.
   if(attempted&&draw!=null){
    try{h.Unpatch(draw,HarmonyPatchType.All,Owner);}
    catch(Exception cleanup){Log.Error("[Ratkin3D] Work bridge rollback failed: "+cleanup.Message);}
   }
   BridgeActive=false;
   Log.Warning($"[Ratkin3D] Using IsoRim's native work tool rendering (API {AssetCompatibility.HostVersion}): {e.GetBaseException().Message}. No work override installed.");
  }
  if(initializeLegacyBedLift&&BridgeActive){
   // Keep unrelated legacy callbacks on their existing opt-in and ownership.
   // The independently validated new-version work bridge does not enable them.
   var legacy=new Harmony(Owner+".legacy");
   if(PlaybackMod.DailyActive)DailyHands.Init(legacy);
   BedRest.Init(legacy);
  }
 }

 static MethodInfo Require(Type type,string name,Type result,params Type[] args){
  var m=type?.GetMethod(name,BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,args,null);
  if(m==null||m.ReturnType!=result)
   throw new MissingMethodException($"Required work signature {type?.FullName ?? "missing type"}.{name}({string.Join(", ",args.Select(a=>a.Name))}) -> {result.Name}");
  return m;
 }
 static int FindLocal(CodeInstruction instruction,bool address){
  var op=instruction.opcode;
  if(address){if(op!=OpCodes.Ldloca&&op!=OpCodes.Ldloca_S)return -1;}
  else{
   if(op==OpCodes.Ldloc_0)return 0;
   if(op==OpCodes.Ldloc_1)return 1;
   if(op==OpCodes.Ldloc_2)return 2;
   if(op==OpCodes.Ldloc_3)return 3;
   if(op!=OpCodes.Ldloc&&op!=OpCodes.Ldloc_S)return -1;
  }
  return instruction.operand switch {
   LocalBuilder b=>b.LocalIndex, LocalVariableInfo v=>v.LocalIndex,
   byte b=>b, sbyte b=>b, short s=>s, int i=>i, _=>-1
  };
 }
 static (int Animate,int Native,int Lift) FindContract(IReadOnlyList<CodeInstruction> stream){
  var host=typeof(Api).Assembly;
  var animate=Require(host.GetType("IsoRim.WorkAnimations"),"Animate",typeof(bool),
   typeof(Pawn),typeof(Vector3),typeof(float).MakeByRefType(),typeof(Model).MakeByRefType(),
   typeof(Matrix4x4).MakeByRefType(),typeof(float).MakeByRefType(),typeof(float).MakeByRefType());
  var native=Require(host.GetType("IsoRim.DynamicModels"),"DrawLocal",typeof(void),
   typeof(Model),typeof(Vector3),typeof(float),typeof(Matrix4x4),typeof(Color),typeof(string));
  var drawSites=Enumerable.Range(0,stream.Count).Where(i=>stream[i].Calls(native)&&i>0&&
   stream[i-1].opcode==OpCodes.Ldstr&&string.Equals(stream[i-1].operand as string,"Wood",StringComparison.Ordinal)).ToArray();
  var animSites=Enumerable.Range(0,stream.Count).Where(i=>stream[i].Calls(animate)).ToArray();
  var figureSites=Enumerable.Range(0,stream.Count).Where(i=>(stream[i].opcode==OpCodes.Call||stream[i].opcode==OpCodes.Callvirt)&&
   stream[i].operand is MethodInfo m&&m.Name=="Raise"&&m.DeclaringType?.FullName=="IsoRim.FigureHooks"&&
   m.DeclaringType.Assembly==host&&m.ReturnType==typeof(FigureParts)).ToArray();
  if(animSites.Length!=1||drawSites.Length!=1||figureSites.Length!=1)
   throw new InvalidOperationException($"Required one animation producer, one figure hook and one wooden work-tool draw; got {animSites.Length}/{figureSites.Length}/{drawSites.Length}");
  int a=animSites[0],d=drawSites[0];
  // The model output passed by reference to Animate must also be the model
  // actually rendered later. Unrelated DrawLocal calls are left untouched.
  if(a<7||d<8||!(a<figureSites[0]&&figureSites[0]<d)||
     stream[a-7].opcode!=OpCodes.Ldarg_0||stream[a-6].opcode!=OpCodes.Ldarg_1||
     FindLocal(stream[a-4],true)<0||FindLocal(stream[a-4],true)!=FindLocal(stream[d-8],false))
   throw new InvalidOperationException("Work tool data flow or FigureHook placement changed");
  int lift=-1;
  var carried=host.GetType("IsoRim.Carried")?.GetMethod("LiftOf",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{typeof(Pawn),typeof(Vector3).MakeByRefType()},null);
  if(carried?.ReturnType==typeof(float)){
   var liftSites=Enumerable.Range(0,stream.Count).Where(i=>stream[i].Calls(carried)).ToArray();
   if(liftSites.Length==1&&liftSites[0]>=2&&liftSites[0]<a){
    int i=liftSites[0];
    if(legacyLift||stream[i-2].opcode==OpCodes.Ldarg_0&&stream[i-1].opcode is var op&&(op==OpCodes.Ldarga||op==OpCodes.Ldarga_S))lift=i;
   }
  }
  if(legacyLift&&lift<0)throw new InvalidOperationException("Legacy carry-lift data flow changed");
  return (a,d,lift);
 }

 static IEnumerable<CodeInstruction> WorkCalls(IEnumerable<CodeInstruction> instructions){
  // Harmony can compose with other mods. Revalidate the actual stream before
  // editing any instruction, and preserve incoming branches/exception markers.
  var stream=instructions.ToList();
  var (animate,native,lift)=FindContract(stream);
  var observe=AccessTools.Method(typeof(WorkToolHands),nameof(Animate));
  var finish=AccessTools.Method(typeof(WorkToolHands),nameof(NativeTool));
  var workLift=lift<0?null:AccessTools.Method(typeof(DailyHands),legacyLift?nameof(DailyHands.WorkLift):nameof(DailyHands.StationLift));
  return Rewrite();

  IEnumerable<CodeInstruction> Rewrite(){
   for(int i=0;i<stream.Count;i++){
    var instruction=stream[i];
    if(i==lift){instruction.operand=workLift;}
    else if(i==animate||i==native){
     var argument=i==animate?new CodeInstruction(OpCodes.Ldarga_S,(byte)1):new CodeInstruction(OpCodes.Ldarg_0);
     yield return argument.MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
     instruction.operand=i==animate?observe:finish;
    }
    yield return instruction;
   }
  }
 }

 static bool Animate(Pawn pawn,Vector3 pos,ref float yaw,out Model tool,out Matrix4x4 local,out float lean,out float dip,ref Vector3 renderPos){
  bool working=Observe(pawn,pos,ref yaw,out tool,out local,out lean,out dip);
  if(pass.Pawn==pawn&&pass.Grip is { } g&&PlaybackMod.Enabled&&PlaybackMod.ShowHands){
   // Take the final fraction of the occupied cell at the start of work; plant
   // the feet there through all strokes. The original path and job stay intact.
   int tick=Find.TickManager.TicksGame;
   int dt=Math.Clamp(tick-g.LastStepTick,0,12);g.LastStepTick=tick;
   g.Step=Vector3.MoveTowards(g.Step,g.Frame==Time.frameCount?g.StepGoal:Vector3.zero,.032f*dt);
   renderPos+=g.Step;
  }
  return working;
 }
 static bool Observe(Pawn pawn,Vector3 pos,ref float yaw,out Model tool,out Matrix4x4 local,out float lean,out float dip){
  bool working=WorkAnimations.Animate(pawn,pos,ref yaw,out tool,out local,out lean,out dip);
  if(pass.Pawn!=pawn)return working;
  pass.Observed=true;pass.Offered=tool;pass.Submitted=null;pass.DailyTool=null;pass.DailySource=null;
  var grip=pass.Grip;
  if(grip!=null)grip.Frame=-1;
  if(!PlaybackMod.DailyActive||!PlaybackMod.Ready||!PlaybackMod.Enabled||!PlaybackMod.ShowHands||!PlaybackMod.InScope(pawn))return working;
  if(legacyLift)DailyHands.FaceSubject(pawn,ref yaw);
  if(!working||tool==null||BabyBody58.IsBaby(pawn))return working;
  var driver=pawn.jobs.curDriver;
  var target=pawn.CurJob.targetA.Thing;
  var action=driver switch {
   JobDriver_Mine => Action.Mine,
   JobDriver_CleanFilth => Action.Sweep,
   JobDriver_PlantWork when target is Plant {def.plant.IsTree:true} => Action.Chop,
   _ => Action.None
  };
  if(PlaybackMod.DailyActive&&action==Action.None&&Clothing59.CanDraw(pawn))DailyHands.NativeOffer(pawn,tool);
  if(action==Action.None||!Clothing59.CanDraw(pawn)||(BodyProfile53.Enabled&&!BodyProfile53.Read(pawn).Ready))return working;
  grip??=pass.Grip=grips.GetOrCreateValue(pawn);
  var toil=currentToil(driver);
  if(toil?.defaultCompleteMode!=ToilCompleteMode.Never||toil.tickIntervalAction==null){
   // The engine can already face the target on an instant/arrival toil.
   // There is no stroke or tool in hand before the work begins.
   return working;
  }
  int tick=Find.TickManager.TicksGame;
  bool newWork=grip.Driver!=driver||grip.Target!=target;
  if(newWork||!ReferenceEquals(grip.Source,tool)){
   grip.Source=tool;grip.Tool=handle(tool);grip.Fit=null;grip.Extension=0;
   grip.SurfaceSampled=false;grip.BarkAim=false;grip.ActualBarkGap=float.NaN;
  }
  if(newWork){
   grip.Driver=driver;grip.Target=target;grip.Action=action;grip.Start=tick;
   var towards=target.DrawPos-(action==Action.Chop?pawn.Position.ToVector3Shifted():pawn.DrawPos);towards.y=0;
   float inset=Math.Clamp(towards.magnitude-(action==Action.Mine?.82f:.67f),0,.42f);
   grip.StepGoal=(Quaternion.AngleAxis(yaw,Vector3.up)*Vector3.forward)*inset;grip.LastStepTick=tick;
   grip.Style=ReviewStyle>=0?ReviewStyle:(int)((unchecked((uint)pawn.thingIDNumber*747796405u+(uint)action*2891336453u)>>8)%3);
   grip.Period=action switch {
    Action.Mine => Math.Max(1,(int)Math.Round(100f/Math.Max(pawn.Faction==Faction.OfPlayer?.01f:.6f,pawn.GetStatValue(StatDefOf.MiningSpeed)))),
    Action.Chop => grip.Style switch {0=>69,1=>80,_=>74},
    _ => grip.Style switch {0=>60,1=>72,_=>65}
   };
  }
  grip.Frame=Time.frameCount;
  grip.Phase=action==Action.Mine?1-Mathf.Clamp01((float)Math.Max(0,pickCountdown((JobDriver_Mine)driver))/grip.Period):
   Mathf.Repeat((tick-grip.Start)/(float)grip.Period,1);
  lean*=.32f;dip*=.22f;
  return working;
 }
 static bool sampleUnavailable;
 static float ContactExtension(Thing target,Vector3 edge,Vector3 axis,float fallback,out bool sampled){
  sampled=false;
  if(sampleUnavailable)return fallback;
  try{return SampleContact(target,edge,axis,fallback,out sampled);}
  catch(Exception e) when(e is TypeLoadException or MissingMemberException or TypeInitializationException){
   sampleUnavailable=true;
   Log.Warning("[Ratkin3D] Optional work target mesh sampler unavailable; using stock shaft fit: "+e.GetBaseException().Message);
   return fallback;
  }
 }
 [MethodImpl(MethodImplOptions.NoInlining)]
 static float SampleContact(Thing target,Vector3 edge,Vector3 axis,float fallback,out bool sampled)=>
  WorkToolContact.ShaftExtension(target,edge,axis,fallback,out sampled);
 [MethodImpl(MethodImplOptions.NoInlining)]
 static bool TryBark(Plant target,Vector3 origin,out Vector3 point){
  try{return WorkToolContact.TreeSurface(target,origin,out point);}
  catch(Exception e) when(e is TypeLoadException or MissingMemberException or TypeInitializationException){point=Vector3.zero;return false;}
 }
 static void NativeTool(Model model,Vector3 pos,float yaw,Matrix4x4 local,Color tint,string swatch,Pawn pawn){
  if(pass.Pawn==pawn&&model!=null&&ReferenceEquals(model,pass.Submitted))return;
  DynamicModels.DrawLocal(model,pos,yaw,local,tint,swatch);
 }

 internal static bool Apply(FigureFrame frame,HandPlacement.Result fit,Matrix4x4 body,bool handsBusy,ref Vector3 left,ref Vector3 right){
  var grip=pass.Pawn==frame.Pawn?pass.Grip:null;
  if(grip==null&&!grips.TryGetValue(frame.Pawn,out grip))return false;
  bool active=pass.Pawn==frame.Pawn&&pass.Observed&&grip.Frame==Time.frameCount&&!frame.Lying&&!frame.Carried&&!frame.Dead;
  // Keep the native tool until the replacement was actually attached.
  double time=BodyPartMotion.PreciseClock;
  float delta=double.IsFinite(grip.LastTime)?(float)Math.Clamp(time-grip.LastTime,0,12):0;
  grip.LastTime=time;
  if(handsBusy||frame.Lying||frame.Carried||frame.Dead){grip.Weight=0;return false;}
  grip.Weight=Mathf.MoveTowards(grip.Weight,active?1:0,delta/(active?10f:16f));
  if(grip.Weight<=0)return false;
  if(active){
   int style=grip.Style;float phase=grip.Phase;
   bool sweep=grip.Action==Action.Sweep,mine=grip.Action==Action.Mine;
   float height=fit.BodySize.y,scale=height/.80f;
   // The middle of the grip is the pivot. A small hand arc gives the working
   // end a longer stroke. These marks are inside the wooden shaft on all three OBJs.
   bool underfoot=sweep&&frame.Pawn.Position==grip.Target.Position;
   float middle=underfoot?.44f:.144f;
   float halfSpan=(style switch {0=>1.17f,1=>1.35f,_=>1.23f})*fit.Radius/scale;
   float side=style==1?-1:1;
   float roll=side*(sweep?18:mine?20:27);
   float y=height*(sweep?.55f:mine?.68f:.64f);
   float yaw,pitch,push;
   if(sweep){
    float wave=style==2?Mathf.Sin(Math.Min(1,phase/.82f)*2*Mathf.PI):Mathf.Sin(phase*2*Mathf.PI);
    yaw=side*(20+(style switch {0=>18,1=>14,_=>12})*wave);
    push=(style==2?.021f:.008f)*wave;
    // Hay ends at y=.98; hold its tip at floor height as the shaft travels across the floor.
    pitch=0; // evaluated below once the effective shaft length is known
   }else{
    float wind=style==1?.69f:style==2?.76f:.72f;
    float stroke=phase<.13f?1-.05f*Mathf.Sin(phase/.13f*Mathf.PI):
      phase<wind?1-Mathf.SmoothStep(0,1,(phase-.13f)/(wind-.13f)):
      Mathf.SmoothStep(0,1,(phase-wind)/(1-wind));
    float raised=mine?(style switch {0=>36,1=>45,_=>54}):(style==2?57:50);
    float contact=mine?(style switch {0=>86,1=>94,_=>84}):(style==2?80:84);
    pitch=Mathf.Lerp(raised,contact,stroke);
    yaw=Mathf.Lerp(mine?side*(style==1?-12:3):side*(style==2?-11:-18),roll,stroke);
    push=.018f*stroke;
   }
   var pivot=new Vector3(side*fit.BodySize.x*.10f,y,fit.WorkFront+halfSpan*scale+push*fit.MotionScale.z);
   var mapBody=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;
   mapBody.m13-=body.m13*Api.HeightSquash;
   if(grip.Fit!=fit){
    grip.Fit=fit;
    // A small Ratkin stops at the same adjacent cell as a full-size colonist.
    // Extend only the shaft above the grip to reach the near side of the target.
    // The blade/pick keeps its original shape. Reuse length grades across pawns.
    float contact=mine?(style switch {0=>86,1=>94,_=>84}):(style==2?80:84);
    var strike=Quaternion.AngleAxis(roll,Vector3.up)*Quaternion.AngleAxis(contact,Vector3.right)*Quaternion.AngleAxis(roll,Vector3.forward);
    var axis=body.MultiplyVector(strike*Vector3.up*scale);axis.y=0;
    var to=grip.Target.DrawPos-body.MultiplyPoint3x4(pivot)-(grip.StepGoal-grip.Step);to.y=0;
    var forward=to.normalized;
    float near=mine?.48f/Math.Max(.7f,Math.Max(Math.Abs(forward.x),Math.Abs(forward.z))):.24f;
    var edge=mine?new Vector3(-.0012f,.4837f,.2507f):new Vector3(0,.455f,.14f);
    var offset=body.MultiplyVector(strike*((edge-Vector3.up*middle)*scale));offset.y=0;
    float extra=(to.magnitude-near-Vector3.Dot(offset,forward))/Math.Max(.1f,Vector3.Dot(axis,forward));
    if(sweep){
     var horizontalUnit=body.MultiplyVector(Vector3.forward);horizontalUnit.y=0;
     float reach=Math.Max(0,to.magnitude-.24f)/Math.Max(.1f,horizontalUnit.magnitude);
     extra=MathF.Sqrt(y*y+reach*reach)/scale-(.98f-middle);
    }else{
     var contactPivot=pivot+Vector3.forward*((.018f-push)*fit.MotionScale.z);
     var point=body.MultiplyPoint3x4(contactPivot+strike*((edge-Vector3.up*middle)*scale))+grip.StepGoal-grip.Step;
     point.y=(point.y-body.MultiplyPoint3x4(Vector3.zero).y)*Api.HeightSquash;
     var shaft=body.MultiplyVector(strike*Vector3.up*scale);shaft.y*=Api.HeightSquash;
     extra=ContactExtension(grip.Target,point,shaft,extra,out grip.SurfaceSampled);
     grip.ContactPoint=point+shaft*(extra-.012f);
     if(grip.Target is Plant tree&&!mine&&!sampleUnavailable){
      var planted=frame.Pawn.Position.ToVector3Shifted();
      var strikeOrigin=mapBody.MultiplyPoint3x4(contactPivot);
      strikeOrigin.x=planted.x;strikeOrigin.z=planted.z;
      if(TryBark(tree,strikeOrigin,out var bark)){
       grip.BarkAim=true;grip.SurfaceSampled=true;grip.ContactPoint=bark;
      }
     }
    }
    // An axe remains the same asset length. If a trunk is far away, step
    // into a valid work stance rather than drawing a longer weapon.
    int grade=!mine&&!sweep?0:Math.Clamp(Mathf.CeilToInt(extra*32),sweep?0:-3,64);
    grip.Extension=grade/32f;
    if(grade!=0){
     var key=(grip.Source,grade);
     if(!shafts.TryGetValue(key,out grip.Tool)){
      float length=grip.Extension;
      var model=ObjLoader.Transformed(grip.Source,v=>v+Vector3.up*(length*Mathf.InverseLerp(.22f,.36f,v.y)),n=>n);
      shafts.Add(key,grip.Tool=handle(model));
     }
    }else grip.Tool=handle(grip.Source);
   }
   var turn=Quaternion.AngleAxis(yaw,Vector3.up);
   if(sweep){
    // Solve height in the leaning body's actual frame. With a longer broom,
    // a couple degrees of the original body lean can bury the bristles.
    float up=body.MultiplyVector(Vector3.up).y;
    float forward=body.MultiplyVector(turn*Vector3.forward).y,rightward=body.MultiplyVector(turn*Vector3.right).y;
    float end=(.98f+grip.Extension-middle)*scale;
    float drop=(up*.007f*fit.MotionScale.y-body.MultiplyVector(pivot).y)/end;
    float cosine=(drop+Mathf.Sin(roll*Mathf.Deg2Rad)*rightward)/(Mathf.Cos(roll*Mathf.Deg2Rad)*MathF.Sqrt(up*up+forward*forward));
    pitch=(MathF.Acos(Math.Clamp(cosine,-1,1))+Mathf.Atan2(forward,up))*Mathf.Rad2Deg;
   }
   var rotation=turn*Quaternion.AngleAxis(pitch,Vector3.right)*Quaternion.AngleAxis(roll,Vector3.forward);
   if(grip.BarkAim){
    float approach=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.023f,.17f,Math.Min(phase,1-phase)));
    var edge=scale*new Vector3(0,.455f-middle,.14f);
    var localBark=mapBody.inverse.MultiplyPoint3x4(grip.ContactPoint);
    float strikeHeight=Math.Clamp(localBark.y+edge.magnitude*.42f-pivot.y,-.16f,.07f);
    var strikePivot=pivot+Vector3.up*strikeHeight;
    var strikeDelta=localBark-strikePivot;
    var planar=new Vector3(strikeDelta.x,0,strikeDelta.z);
    if(planar.sqrMagnitude>1e-5f){
     // Solve in tool coordinates. The body already contains this frame's step.
     // Reserve part of the two-hand grip travel for the actual contact stroke.
     float reach=edge.magnitude+.04f;
     float radius=Mathf.Sqrt(Math.Max(0,reach*reach-strikeDelta.y*strikeDelta.y));
     var adjustment=mapBody.MultiplyVector(planar-planar.normalized*radius);
     adjustment.y=0;
     var baseline=frame.Pawn.Position.ToVector3Shifted()-frame.Pawn.DrawPos;
     baseline.y=0;
     grip.StepGoal=baseline+Vector3.ClampMagnitude(grip.Step+adjustment-baseline,.90f);
    }
    pivot.y+=strikeHeight*approach;
    var to=localBark-pivot;
    if(to.sqrMagnitude>.008f){
     var natural=rotation*edge;
     var correction=Quaternion.FromToRotation(natural,to);
     rotation=Quaternion.Slerp(rotation,correction*rotation,approach);
     // Refine the grip only inside its reach envelope; do not fake long contact.
     pivot+=Vector3.ClampMagnitude(to-rotation*edge,.085f)*approach;
    }
    grip.ActualBarkGap=(mapBody.MultiplyPoint3x4(pivot+rotation*edge)-grip.ContactPoint).magnitude;
   }
   var pose=Matrix4x4.TRS(pivot,rotation,Vector3.one*scale)*Matrix4x4.Translate(-Vector3.up*middle);
   var leftOnHandle=Vector3.up*(middle+side*halfSpan);var rightOnHandle=Vector3.up*(middle-side*halfSpan);
   grip.Left=pose.MultiplyPoint3x4(leftOnHandle);grip.Right=pose.MultiplyPoint3x4(rightOnHandle);
   if(grip.Weight>=1){
    // Standing body root includes the native life-stage transform exactly once.
    var attachment=Matrix4x4.Scale(Vector3.one*BodyProfile53.Relative(frame.Pawn))*pose;
    frame.AttachToBody(grip.Tool,attachment,Color.white,"Wood");
    pass.Submitted=grip.Source;
   }
  }
  if(grip.Weight>=1){left=grip.Left;right=grip.Right;}
  else{
   left=HandMotion.Transition(left,grip.Left,grip.Weight,fit.WorkFront);
   right=HandMotion.Transition(right,grip.Right,grip.Weight,fit.WorkFront);
  }
  return true;
 }
}



