// Host substitutes cover asset discovery, a neutral melee stance and the native
// translation component of a standing shooter's body matrix. The sampled shot,
// spring, grip transition, nested entry and unwind all run production code.
using System.Runtime.CompilerServices;
using N=System.Numerics;
struct Vector3(float x,float y,float z){
 public float x=x,y=y,z=z;N.Vector3 V=>new(x,y,z);
 public static Vector3 forward=>new(0,0,1);
 public static Vector3 right=>new(1,0,0);
 public static Vector3 up=>new(0,1,0);
 public static Vector3 one=>new(1,1,1);
 public static Vector3 zero=>default;
 public float magnitude=>V.Length();
 public float sqrMagnitude=>V.LengthSquared();
 public Vector3 normalized=>From(N.Vector3.Normalize(V));static Vector3 From(N.Vector3 v)=>new(v.X,v.Y,v.Z);
 public static Vector3 operator +(Vector3 a,Vector3 b)=>From(a.V+b.V);
 public static Vector3 operator -(Vector3 a,Vector3 b)=>From(a.V-b.V);
 public static Vector3 operator -(Vector3 a)=>From(-a.V);
 public static Vector3 operator *(Vector3 a,float s)=>From(a.V*s);
 public static Vector3 Cross(Vector3 a,Vector3 b)=>From(N.Vector3.Cross(a.V,b.V));
 public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>From(N.Vector3.Lerp(a.V,b.V,t));
}
struct Quaternion {public static Quaternion AngleAxis(float angle,Vector3 axis)=>new();}
record struct Matrix4x4(Vector3 Offset){
 public static Matrix4x4 TRS(Vector3 p,Quaternion q,Vector3 scale)=>new(p);
 public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(a.Offset+b.Offset);
 public Matrix4x4 inverse=>new(-Offset);
 public Vector3 MultiplyVector(Vector3 v)=>v;
}
static class Mathf {public static float Clamp(float x,float lo,float hi)=>Math.Clamp(x,lo,hi);
 public const float PI=MathF.PI;
 public static float Sin(float a)=>MathF.Sin(a); public static float SmoothStep(float a,float b,float t)=>a+(b-a)*(3-2*Math.Clamp(t,0,1))*Math.Clamp(t,0,1)*Math.Clamp(t,0,1);}
class Pawn{public Jobs jobs=new();
 public Job CurJob;
 public Map Map=new();
 public Carry carryTracker=new();
 public Equipment equipment=new();
 public Stances stances=new();
 public Vector3 DrawPos;}
class Thing{public Vector3 DrawPos;public ThingDef def=new();}
class ThingDef{public string defName;}
class Map{}
class Equipment{public Thing Primary=new();}
class Carry{public Thing CarriedThing;}
class Jobs{public Driver curDriver;}
class Driver{public bool asleep;}
class Job{public JobDef def;}
class JobDef{public bool neverShowWeapon;}
class FigureFrame{public Pawn Pawn;
 public bool BodyShown=true,Lying,Carried,Dead;}
class Stances{public object curStance;}
class Stance_Busy{public Verb verb;
 public Target focusTarg;
 public int startedTick;}
class Stance_Cooldown:Stance_Busy{}
class Verb{public Props verbProps;public Thing EquipmentSource;}
class Props{public bool IsMeleeAttack;}
class Target{public bool IsValid,HasThing;
 public Thing Thing;
 public Cell Cell;}
class Cell{public Vector3 ToVector3Shifted()=>default;}
class HandPlacement{public class Result{public Vector3 MotionFoldedLeft,MotionFoldedRight;}}class GarmentEnvelope59{}
static class Api{public static Vector3 DrawnDelta(Vector3 a,Vector3 b)=>b-a;}static class Time{public static int frameCount=43;public static double realtimeSinceStartupAsDouble;}
enum EquipmentVisualPart {None=0,Main=1,Sheath=2,Carried=4}
enum WeaponState59{Normal,Combat}
static partial class WeaponEquipment59{
 static readonly ConditionalWeakTable<Pawn,State> states=new();
 sealed class State {public Thing Item,RightOwner,LeftOwner;
 public int TakeoverFrame=-1,Frame=Time.frameCount;
 public Pose Pose=new();
 public Asset Asset=new();
 public bool UsesResolvedMount;}
 sealed class Pose{public bool Held=true;
 public float DrawProgress=1,AttackProgress;
 public Verb ActiveVerb;
 public WeaponState59 State;
 public string LeftGrip,RightGrip;}
 sealed class MotionData {public float attackTravel=.05f;}
 sealed class Motion {public MotionData Data=new();
 public Vector3 AttackAngles;}
 sealed class Sprite {public string Kind;}
 sealed class Def {public object projectile;}
 sealed class Asset{public Motion Motion;
 public Sprite Sprite;
 public Def Data=new();}
 const bool CombatMotionEnabled=true;

 static bool VisualScope(Pawn p)=>true;
 static Asset CombatAsset(Pawn p,Thing t)=>t==null?null:new(){Motion=new()};
 static bool MatchesWeapon(Verb v,Thing t)=>v?.EquipmentSource==t;static Matrix4x4 MeleeBody(CombatMotion c,Asset a,Pawn p,double clk)=>default;
 static bool TryPlacedState(Pawn p,out State s)=>states.TryGetValue(p,out s);
 public static void Pass(Pawn p,Action draw){
#if FIGURE_PASS
  BeginEquipmentFigure(p,out var prev);try{draw();}finally{EndEquipmentFigure(prev);}
#else
  draw();
#endif
 }
 public static void Shot(Pawn p)=>CombatShot(p,p.equipment.Primary);
 public static int ObservedShots(Pawn p){
#if MOTION_SCOPE
  return FigureMotion(p,false)?.Signal.Shots??0;
#else
  return Read(p).Shots;
#endif
 }
 public static (int Shots,float Body) Read(Pawn p)=>combatMotions.TryGetValue(p,out var c)?(c.Signal.Shots,c.Signal.Body):default;
 public static float Hand(FigureFrame f,float local,bool grip){
  var p=f.Pawn;var s=states.GetOrCreateValue(p);s.Frame=Time.frameCount;s.Item=p.equipment.Primary;s.LeftOwner=s.Item;s.Pose.LeftGrip=grip?"contact":null;
#if MOTION_SCOPE
  var c=CombatFor(p,s.Item,drawing:true);
#else
  var c=CombatFor(p,s.Item);
#endif
  c.Placement??=new HandPlacement.Result();
  var left=new Vector3(local,0,0);var right=default(Vector3);var automatic=left;
  CombatFreeHands(f,automatic,right,ref left,ref right,true,false);
  return left.x;
 }
}
class TickManager{public int TicksGame=100;public bool Paused;}
static class Find { public static TickManager TickManager=new(); }
static class SharedIdleMotion { public static float Clip(float t)=>throw new NotSupportedException(); }
