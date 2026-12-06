using IsoRim;
using UnityEngine;
namespace RatkinFacePlaybackTest;

// Existing sphere/shell meshes stay immutable. Pose coordinates use the same
// feet-origin body space as the selected adult/child body and clothes.
static class HandPoses {
 public static int OverridePose=-1; // -1: stable per pawn; 0: sides; 1: folded; 2: narrow; 3: cupped paws; old fixture 4 maps to narrow.
 public const float OutlineWidth=.009f; // Original shell gap was .0060835.
 public static long Draws;
 public static int LastPose;
 public static Vector3 LastLeft,LastRight;
 public static Part BaseBody;
 public static float HeadOverhang;
 public static float CollisionRadius=>radius+OutlineWidth;
 // Measure the unclothed model once while building its outfit cache. Native
 // life-stage/gene size already belongs to the shared Body transform.
 public static float RadiusFor(Part body)=>CollisionRadius*body.mesh.bounds.size.x/BaseBody.mesh.bounds.size.x;
 static readonly Dictionary<Part,HandPlacement.Result> barePoses=new();
 static Part[] hands;
 static Vector3[] centres;
 static Material skin,outline;
 static float radius,shellScale;
 public static void Init(Part[] parts,Material[] materials){
  hands=parts.Where(p=>p.module.Owner.slot=="hands").OrderBy(p=>p.module.meshId).ToArray();
  if(hands.Length!=4||!hands.Select(p=>p.module.meshId).SequenceEqual(new[]{35,36,37,38}))throw new InvalidDataException("Unexpected sphere-hand asset layout");
  centres=hands.Select(p=>p.mesh.bounds.center).ToArray();
  // Work uses a verified capability bridge. Bed and daily-lift callbacks keep their former legacy scope.
  WorkToolHands.Init(false);
  DailyHands.InitSocial();
  BedRest.HookBlanket();
  BaseBody=parts[0];
  DailyHands.Mouth=parts.First(p=>p.mesh.name=="Mouth_Module").mesh.bounds.center;
  HeadOverhang=parts.Where(p=>p.module.Owner.slot=="head").Max(p=>p.mesh.bounds.max.y)-BaseBody.mesh.bounds.max.y;
  radius=hands[0].mesh.bounds.extents.x;shellScale=(radius+OutlineWidth)/hands[1].mesh.bounds.extents.x;
  skin=new Material(materials[hands[0].materialIds[0]]){name="Sphere hands - shared skin shading"};
  // Body controls contain knee/abdomen marks. Spheres use the same skin shader
  // and pawn colour, with neutral control inputs instead of those body UV masks.
  skin.mainTexture=Texture2D.whiteTexture;skin.SetFloat("_HasTexture",0);
  skin.SetTexture("_SkinControl",Texture2D.blackTexture);
  skin.SetFloat("_BodyForm53",0);skin.SetFloat("_InterfaceFix",0);skin.SetFloat("_NeckFix",0);
  outline=new Material(materials[hands[1].materialIds[0]]){name="Sphere hands - shared skin outline colour"};
 }
 internal static void BookHands(Verse.Pawn pawn,float seconds,float idleAmount,Part source,Part clothing,bool folded,ref HandPlacement.Result placement,MaterialPropertyBlock colour,MaterialPropertyBlock contour,ref BookHandBlend blend,BookTake take=default,float phase=0,WeaponEquipment59.BookWeapon weapon=null,HandPlacement.Result solved=null){
  if(!PlaybackMod.ShowHands)return;
  source??=BaseBody;
  bool changedPlacement=solved!=null?!ReferenceEquals(placement,solved):placement==null||!ReferenceEquals(placement.Sources[0],source)||
     (placement.Sources.Length>1?placement.Sources[1]:null)!=clothing;
  if(changedPlacement)
   placement=solved??HandPlacement.Build(source,clothing==null?Array.Empty<Part>():new[]{clothing},folded,RadiusFor(source),source.mesh.bounds.size);
  HandMotion.SampleBook(pawn,placement,seconds,idleAmount,out var left,out var right);
  bool daily=take.Feature==BookFeature.Daily&&take.Enabled;
  if(daily){
   float cue=Mathf.Repeat(phase,1.8f)/.9f;
   float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.24f,cue))*
       (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.72f,cue)));
   left=placement.NarrowLeft;
   right=Vector3.Lerp(placement.NarrowRight,placement.RaisedRight,reach);
  }
  if(take.UsesWeapon&&take.UsesModel&&take.UsesGrip)weapon?.PlaceHands(placement.Radius,ref left,ref right);
  blend.Apply(seconds,daily,take.UsesWeapon,changedPlacement,ref left,ref right);
  colour.SetFloat("_SkinMode",PlaybackMod.SkinMode);
  colour.SetFloat("_SkinLightMode",PlaybackMod.SkinLightMode);
  for(int i=0;i<hands.Length;i++){
   bool shell=(i&1)!=0;
   if(shell&&!PlaybackMod.ShowCharacterOutline)continue;
   var point=i<2?left:right;
   var matrix=Matrix4x4.Translate(point)*Matrix4x4.Scale(Vector3.one*(shell?shellScale:1)*placement.Scale)*Matrix4x4.Translate(-centres[i]);
   Graphics.DrawMesh(hands[i].mesh,matrix,shell?outline:skin,0,null,0,shell?contour:colour);
  }
 }

 internal struct BookHandBlend {
  const float BlendSeconds=.26f;
  bool seen,wasDaily,wasWeapon;
  float lastSample,elapsed;
  Vector3 left,right,fromLeft,fromRight;

  internal void Apply(float seconds,bool daily,bool weapon,bool changedPlacement,ref Vector3 targetLeft,ref Vector3 targetRight){
   if(!seen||changedPlacement||weapon||wasWeapon||seconds<lastSample)elapsed=BlendSeconds;
   else if(daily!=wasDaily){
    // Continue from the hands drawn in the last photo, even if a selection reverses mid-gesture.
    fromLeft=left;
    fromRight=right;
    elapsed=0;
   }else if(elapsed<BlendSeconds)elapsed=Mathf.Min(BlendSeconds,elapsed+Mathf.Min(.05f,seconds-lastSample));

   if(elapsed<BlendSeconds){
    float progress=Mathf.SmoothStep(0,1,elapsed/BlendSeconds);
    targetLeft=Vector3.Lerp(fromLeft,targetLeft,progress);
    targetRight=Vector3.Lerp(fromRight,targetRight,progress);
   }
   left=targetLeft;
   right=targetRight;
   lastSample=seconds;
   wasDaily=daily;
   wasWeapon=weapon;
   seen=true;
  }
 }
 [ThreadStatic] static bool drawingHands;
 public static void Draw(FigureFrame f,Matrix4x4 body,MaterialPropertyBlock colour){
  bool nested=drawingHands;
  var previous=(LastPose,LastLeft,LastRight);
  drawingHands=true;
  try{DrawHands(f,body,colour);}
  finally{
   drawingHands=nested;
   // Carry, daily actions and optional grip providers inspect the current sample
   // as it changes. Return that exact in-flight sample to the outer callback.
   if(nested)(LastPose,LastLeft,LastRight)=previous;
  }
 }
 static void DrawHands(FigureFrame f,Matrix4x4 body,MaterialPropertyBlock colour){
  if(!PlaybackMod.ShowHands||!f.BodyShown||BabyBody58.IsBaby(f.Pawn))return;
  var placement=Clothing59.HandPlacementFor(f.Pawn);
  if(placement==null){
   var source=BodyVariants53.ForPawn(f.Pawn)??BaseBody;
   if(!barePoses.TryGetValue(source,out placement)){placement=HandPlacement.Build(source,Array.Empty<Part>(),false,RadiusFor(source),source.mesh.bounds.size);barePoses.Add(source,placement);}
  }
  int style=OverridePose>=0?OverridePose:HandMotion.AutomaticPose(f.Pawn,placement.PreferFolded);
  bool hidesIdleHands=style==HandMotion.HiddenHandsPose;
  LastPose=hidesIdleHands?HandMotion.VisiblePose(f.Pawn,placement.PreferFolded):style;
  if(LastPose==4||f.Lying||f.Carried||f.Dead)LastPose=2;
  HandMotion.Sample(f,placement,LastPose,out LastLeft,out LastRight);
  if(f.Lying&&BedRest.InBed(f.Pawn)){
   if(f.Pawn.jobs?.curDriver?.asleep!=true){LastLeft=placement.SleepHighLeft;LastRight=placement.SleepLowRight;}
   float roll=BedRest.AngleFor(f.Pawn)/48f;
   if(roll>0)LastLeft=Vector3.Lerp(LastLeft,placement.SleepHighLeft,roll);
   else LastRight=Vector3.Lerp(LastRight,placement.SleepHighRight,-roll);
   
  }
  var driver=f.Pawn.jobs?.curDriver;
  var action=!PlaybackMod.DailyActive||driver==null||f.Carried||f.Dead||!f.Pawn.Spawned?DailyHands.Act.None:DailyHands.Select(f.Pawn,WorkToolHands.currentToil(driver));
  bool weaponOwnsLoad=f.Pawn.carryTracker?.CarriedThing!=null&&WeaponEquipment59.OwnsCarried(f,body);
  bool gripped=CarryWearHands.Apply(f,placement,body,ref LastLeft,ref LastRight,weaponOwnsLoad||DailyHands.OwnsItem(action));
  bool leftHeld=false,rightHeld=false;
  bool handsBusy=weaponOwnsLoad||gripped||CarryWearHands.LastWeight>0;
  bool working=PlaybackMod.DailyActive&&WorkToolHands.Apply(f,placement,body,handsBusy,ref LastLeft,ref LastRight);
  bool daily=PlaybackMod.DailyActive&&DailyHands.Apply(f,placement,body,action,working||handsBusy,ref LastLeft,ref LastRight);
  working|=daily;
  if(!working)EquipmentHands.Apply(f,body,ref LastLeft,ref LastRight,out leftHeld,out rightHeld);
  gripped|=working;
  // Resolve every existing owner first: equipment on a mount supplies no hand grip.
  // Keep pose/owner state current while the unoccupied meshes are hidden.
  if(hidesIdleHands&&!SharedFigureRuntime.Contracts.HandVisibilityV1.ShouldSubmit(
     hidesIdleHands,gripped||leftHeld||rightHeld||f.Crawling||CarryWearHands.LastWeight>0||
     !f.Dead&&!f.Carried&&(action!=DailyHands.Act.None||f.Pawn.carryTracker?.CarriedThing!=null)))return;
  skin.SetFloat("_SkinMode",PlaybackMod.SkinMode);skin.SetFloat("_SkinLightMode",PlaybackMod.SkinLightMode);
  int unsupported=UnsupportedParts.For(f.Pawn),submittedHands=0;
  for(int i=0;i<4;i++){
   int hand=i<2?1:2;
   if((unsupported&hand)!=0)continue;
   bool shell=(i&1)==1;if(shell&&!PlaybackMod.ShowCharacterOutline)continue;
   var target=i<2?LastLeft:LastRight;
   var matrix=body*Matrix4x4.Translate(target)*Matrix4x4.Scale(Vector3.one*((shell?shellScale:1)*placement.Scale))*Matrix4x4.Translate(-centres[i]);
   if(i==2)WeaponEquipment59.ObserveDrawnRightHand(f.Pawn,matrix.MultiplyPoint3x4(centres[i]));
   var block=shell?PlaybackMod.SkinOutlineProperties:colour;
   if(gripped||(i<2?leftHeld:rightHeld)){block.SetVector("_Elastic52",FaceSelfShadowOwners.Pack(Vector4.zero));Graphics.DrawMesh(hands[i].mesh,matrix,shell?outline:skin,0,null,0,block);}
   else ElasticMotion52.Draw(hands[i].mesh,matrix,shell?outline:skin,0,null,0,block);
   Draws++;
   if(!shell)submittedHands|=hand;
  }
  if(daily)DailyHands.ConfirmHold(f.Pawn,submittedHands);
 }
}
