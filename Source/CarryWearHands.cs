using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace RatkinFacePlaybackTest;

// Native jobs own item transfers, timing and cancellation. These spheres convey
// support and contact through their positions; there is no finger/wrist gesture.
static class CarryWearHands {
 enum Contact { None, PickupReach, Carry, Wear }
 sealed class State {
  public JobDriver Wear;public int WearToil,WearDuration,WearTick=-1;
  public Thing Item;public Vector3 Size,Offset,Left,Right,Hold,SideLeft,SideRight;public LooseApparel59.PickupContact UnderLeft,UnderRight;public bool Rotated,Valid,ClothContacts,Sprite;
  public int MapId=-1,ClockDomain,Frame=-1;public double LastTick=double.NaN;
  public float Weight,Lower;public string Kind="none";
  public Contact Committed;
 }
 static readonly ConditionalWeakTable<Pawn,State> states=new();
 static readonly MethodInfo spriteFor=AccessTools.Method(typeof(SpriteSolids),"For");
 static readonly FieldInfo spriteSides=AccessTools.Field(AccessTools.Inner(typeof(SpriteSolids),"Solid"),"sides");
 public static int ReviewStyle=-1,LastStyle;
 public static string LastKind="none";public static float LastProgress,LastWeight;
 public static long GeometryBuilds;
 static int Style(Pawn p)=>ReviewStyle>=0?ReviewStyle:(int)((unchecked((uint)p.thingIDNumber*747796405u)>>12)%3);
 public static void ObserveWear(JobDriver driver){
  var p=driver.pawn;
  if(!PlaybackMod.ShowHands||!Clothing59.Scoped(p)||BabyBody58.IsBaby(p))return;
  var s=states.GetOrCreateValue(p);
  if(s.Wear!=driver||s.WearToil!=driver.CurToilIndex){s.Wear=driver;s.WearToil=driver.CurToilIndex;s.WearDuration=driver.ticksLeftThisToil;}
  s.WearTick=Find.TickManager.TicksGame;
 }
 public static bool CarriedAnchor(Pawn pawn,ref Vector3 hold){
  if(!states.TryGetValue(pawn,out var s)||s.Frame!=Time.frameCount||s.Committed!=Contact.Carry||
     s.MapId!=(pawn.MapHeld?.uniqueID??-1)||
     !ReferenceEquals(s.Item,pawn.carryTracker?.CarriedThing))return false;
  // The carried item can draw before the first hand pass after a clock replacement.
  if(BodyPartMotion.PreciseClock<s.LastTick||s.ClockDomain!=BodyPartMotion.ClockDomain)return false;
  hold=s.Hold;return true;
 }
 public static bool Apply(FigureFrame f,HandPlacement.Result fit,Matrix4x4 body,ref Vector3 left,ref Vector3 right,bool otherOwner){
  LastKind="none";LastProgress=LastWeight=0;
  var p=f.Pawn;var s=states.GetOrCreateValue(p);int style=Style(p);
  s.Frame=-1;
  if(otherOwner){
   s.Weight=0;s.Item=null;s.Kind="none";s.Committed=Contact.None;return false;
  }
  var attachedItem=p.carryTracker?.CarriedThing;
  var item=attachedItem;
  bool eligible=!f.Lying&&!f.Carried&&!f.Dead&&!f.Seated;
  bool wear=eligible&&s.Wear==p.jobs?.curDriver&&s.WearToil==s.Wear?.CurToilIndex&&Find.TickManager.TicksGame-s.WearTick<=1;
  // RimWorld transfers the item instantly at touch range. Prepare the grip
  // during the final step and lower it again as the real drop cell approaches.
  bool hauling=eligible&&p.CurJobDef==JobDefOf.HaulToCell;
  float reach=0,lower=0;
  if(hauling){
   var job=p.CurJob;
   if(item==null&&p.pather.Moving&&job.targetA.Thing is {Spawned:true} target&&target.Position!=job.targetB.Cell){
    float distance=(target.DrawPos-p.DrawPos).MagnitudeHorizontal();
    reach=Ease(Mathf.InverseLerp(2.25f,1.40f,distance));
    if(reach>0){item=target;lower=1;}
   }else if(item!=null){
    float distance=(job.targetB.Cell.ToVector3Shifted()-p.DrawPos).MagnitudeHorizontal();
    lower=Ease(Mathf.InverseLerp(2.1f,.9f,distance));
   }
  }
  bool carry=eligible&&item!=null&&item is not Pawn&&item is not Corpse&&item.TryGetComp<CompPushable>()==null;
  Vector3 native=p.DrawPos;bool flip=false;
  if(carry&&p.jobs?.curDriver?.ModifyCarriedThingDrawPos(ref native,ref flip)==true)carry=false;
  double now=BodyPartMotion.PreciseClock;
  int mapId=p.MapHeld?.uniqueID??-1;
  if(s.MapId!=mapId||s.ClockDomain!=BodyPartMotion.ClockDomain||now<s.LastTick){
   s.MapId=mapId;s.ClockDomain=BodyPartMotion.ClockDomain;s.LastTick=double.NaN;
   s.Item=null;s.Lower=s.Weight=0;s.Committed=Contact.None;s.Kind="none";
  }
  float dt=double.IsFinite(s.LastTick)?(float)Math.Clamp((now-s.LastTick)/60d,0,.1d):0;
  s.LastTick=now;
  bool sprite=carry&&WeaponEquipment59.SpriteCarryGeometry(p,item,out _,out _);
  if(carry&&(s.Item!=item||s.Sprite!=sprite)){
   s.Item=item;s.Offset=Vector3.zero;s.Rotated=true;s.Valid=true;s.ClothContacts=false;s.Sprite=sprite;
   if(item is Apparel a&&LooseApparel59.CarryGeometry(a,out var dims,out var sideLeft,out var sideRight)){s.Size=dims;s.SideLeft=sideLeft;s.SideRight=sideRight;s.ClothContacts=true;
    if(style!=1){float width=dims.x*.24f,stagger=style==2?dims.z*.14f:0;
     s.UnderLeft=LooseApparel59.UnderContact(a,-width,stagger);s.UnderRight=LooseApparel59.UnderContact(a,width,-stagger);}
   }
   else if(WeaponEquipment59.LooseAmmoGeometry(item,out var ammoSize))s.Size=ammoSize;
   else if(sprite){WeaponEquipment59.SpriteCarryGeometry(p,item,out s.Size,out s.Offset);}
   else{
    var form=Forms.For(item.def);
    if(form.form==Form3D.Model&&form.model?.HasModel==true){
     var model=form.model.Pick(item);float k=form.model.def.scale*.8f;
     var rotation=Matrix4x4.Rotate(Quaternion.AngleAxis(form.model.def.rotation,Vector3.up));
     var half=Vector3.zero;
     for(int i=0;i<4;i++){var v=rotation.MultiplyVector(new Vector3((i&1)==0?model.minX:model.maxX,0,(i&2)==0?model.minZ:model.maxZ))*k;half=Vector3.Max(half,new(Math.Abs(v.x),0,Math.Abs(v.z)));}
     s.Size=new(half.x*2,model.maxY*k,half.z*2);
    }else{
     var g=item.Graphic;var mat=g?.MatSingleFor(item);var solid=mat==null?null:spriteFor.Invoke(null,new object[]{mat});
     if(solid==null){
      // A carried graphic may become available after the first figure draw.
      s.Item=null;s.Valid=false;
     }
     else{
      var b=((Mesh)spriteSides.GetValue(solid)).bounds;var draw=g.drawSize;
      s.Size=new(b.size.x*draw.x*.8f,Mathf.Clamp(Forms.ItemThickness(item.def),.04f,.2f),b.size.y*draw.y*.8f);
      s.Offset=new(b.center.x*draw.x*.8f,0,b.center.y*draw.y*.8f);s.Rotated=false;
     }
    }
   }
   GeometryBuilds++;
  }
  carry&=s.Valid;
  if(item==null)s.Item=null;
  s.Lower=Mathf.MoveTowards(s.Lower,carry?lower:0,dt*4);
  bool attached=carry&&attachedItem!=null;
  // An interrupted reach must release its hands even before the item changes owner.
  var contact=attached?Contact.Carry:carry?Contact.PickupReach:wear?Contact.Wear:Contact.None;
  float targetWeight=carry&&!attached?reach:wear||attached?1f:0f;
  // The item is already submitted at the hold anchor after a native pickup.
  // Between ticks, a committed change can also end a paused grip or wear pose.
  if(attached)s.Weight=1f;
  else if(Find.TickManager.Paused&&contact!=s.Committed)s.Weight=contact==Contact.Wear?1f:0f;
  else s.Weight=Mathf.MoveTowards(s.Weight,targetWeight,dt*7);
  s.Committed=contact;
  var physical=Matrix4x4.Scale(new Vector3(1,Api.HeightSquash,1))*body;
  if(carry){
   float unit=physical.MultiplyVector(Vector3.up).magnitude,radius=fit.Radius*unit;
   // Tilt is owned by the native body; the carried object stays level. Its exact
   // cached extent determines separation, rather than the carrier's hand size.
   var yaw=Quaternion.AngleAxis(f.Yaw,Vector3.up);
   float depth=s.Rotated?s.Size.z:Math.Abs(MathF.Sin(f.Yaw*Mathf.Deg2Rad))*s.Size.x+Math.Abs(MathF.Cos(f.Yaw*Mathf.Deg2Rad))*s.Size.z;
   float height=fit.BodySize.y*((style==1?.64f:style==2?.58f:.60f)-.12f*s.Lower);
   s.Hold=physical.MultiplyPoint3x4(new Vector3(0,height,fit.WorkFront))+yaw*Vector3.forward*(depth*.5f+.008f);
   var center=s.Hold+(s.Rotated?yaw*s.Offset:s.Offset);
   var rotation=s.Rotated?yaw:Quaternion.identity;
   float width=Math.Min(s.Size.x*.30f,fit.BodySize.x*unit*.75f),stagger=style==2?s.Size.z*.17f:0;
   var l=center+rotation*new Vector3(-width,-radius*.82f,stagger);
   var r=center+rotation*new Vector3(width,-radius*.82f,-stagger);
   if(style==1){l=center+rotation*new Vector3(-s.Size.x*.5f-radius*.80f,s.Size.y*.35f,0);r=center+rotation*new Vector3(s.Size.x*.5f+radius*.80f,s.Size.y*.35f,0);}
   if(!s.ClothContacts&&s.Rotated&&s.Size.x>fit.BodySize.x*unit*1.65f&&s.Size.x>3*s.Size.z){
    // A long beam is supported across its lower flange, well within arm span.
    float lip=s.Size.z*.5f+radius*.26f;
    l=center+rotation*new Vector3(-width,-radius*.78f,lip);r=center+rotation*new Vector3(width,-radius*.78f,style==1?-lip:lip);
   }
   if(style!=1&&s.ClothContacts){l=s.Hold+yaw*(s.UnderLeft.Point+s.UnderLeft.Normal*radius);r=s.Hold+yaw*(s.UnderRight.Point+s.UnderRight.Normal*radius);}
   if(style==1&&s.ClothContacts){l=s.Hold+yaw*(s.SideLeft-Vector3.right*radius);r=s.Hold+yaw*(s.SideRight+Vector3.right*radius);}
   s.Left=physical.inverse.MultiplyPoint3x4(l);s.Right=physical.inverse.MultiplyPoint3x4(r);
   if(attached)s.Frame=Time.frameCount;
   s.Kind=attached?"carry":"pickup-reach";
  }else if(wear){
   float progress=1-Math.Clamp((float)s.Wear.ticksLeftThisToil/Math.Max(1,s.WearDuration),0,1);LastProgress=progress;
   float t=progress*MathF.Tau;
   // Reach to opposite sides of the cloth, draw it upward, hold, then smooth
   // down. Three distinct paths remain readable using only two round contacts.
   float lift=progress<.28f?Ease(progress/.28f):progress<.50f?1:1-Ease((progress-.50f)/.50f);
   float answer=Ease((progress-.08f)/.28f)*(1-Ease((progress-.56f)/.44f));
   float z=Math.Max(Math.Max(fit.NarrowLeft.z,fit.NarrowRight.z),Math.Max(fit.RaisedLeft.z,fit.RaisedRight.z));
   s.Left=Vector3.Lerp(fit.NarrowLeft,fit.RaisedLeft,style==2?answer:lift);
   s.Right=Vector3.Lerp(fit.NarrowRight,fit.RaisedRight,style==0?lift:answer);
   s.Left.z=s.Right.z=z;
   float spread=(style==2?.015f:.008f)*MathF.Sin(MathF.PI*progress)*fit.Scale;
   s.Left.x-=spread;s.Right.x+=spread;
   if(style==1){s.Left.y+=.025f*MathF.Sin(t)*fit.MotionScale.y;s.Right.y-=.025f*MathF.Sin(t)*fit.MotionScale.y;}
   s.Kind=s.Wear is JobDriver_RemoveApparel?"remove":"wear";
  }
  if(s.Weight<=0){
   if(contact==Contact.None&&!carry)s.Kind="none";
   return false;
  }
  if(attached){
   left=s.Left;right=s.Right;
   LastKind=s.Kind;LastStyle=style;LastWeight=s.Weight;
   return true;
  }
  float front=Math.Max(fit.TransitFront,Math.Max(s.Left.z,s.Right.z));
  if(HandPoses.LastPose==0&&!fit.PreferFolded){
   left=HandMotion.TransitionFromSide(left,s.Left,s.Weight,front,fit.TransitLeftX);right=HandMotion.TransitionFromSide(right,s.Right,s.Weight,front,fit.TransitRightX);
  }else {left=HandMotion.Transition(left,s.Left,s.Weight,front);right=HandMotion.Transition(right,s.Right,s.Weight,front);}
  LastKind=s.Kind;LastStyle=style;LastWeight=s.Weight;
  return false;
 }
 static float Ease(float x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
}
