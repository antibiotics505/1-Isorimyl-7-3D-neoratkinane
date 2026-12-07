using IsoRim;
using UnityEngine;
using Verse;
using System.Reflection;
namespace RatkinFacePlaybackTest;

// The fitted standing mesh already carries the actual body, underlayer and
// equipment placement. The crown follows the head, the long hem rests on
// the outfit. Contact queries use the existing cached triangle envelopes.
sealed partial class VeilContact59 {
 readonly Part basis,neutral;
 readonly GarmentEnvelope59[] supports;
 readonly float[] supportTops;
 readonly int[] moving;
 readonly float[] weights,freeHem,tuck;
 readonly float[][] restGaps;
 readonly record struct FitKey(Part Standing,Part Body,string Supports,string Attachments);
 static readonly Dictionary<FitKey,VeilContact59> fits=new();
 static readonly List<Motion> active=new();
 static readonly Action<Mesh,Vector3[],Vector3[],Vector4[]> upload=typeof(Mesh)
  .GetMethod("WriteSkinned",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(Vector3[]),typeof(Vector3[]),typeof(Vector4[])},null)
  ?.CreateDelegate<Action<Mesh,Vector3[],Vector3[],Vector4[]>>();
 static int lastSweep;
 int users;
 public static int FitCount=>fits.Count;
 public static int ActiveCount=>active.Count;
 public static string UploadPath=>upload==null?"Part.Upload":"installed WriteSkinned";
 public static void Retire(bool clear=false){
  int frame=Time.frameCount;
  if(!clear&&(active.Count==0||frame-lastSweep<150))return;
  lastSweep=frame;
  for(int i=active.Count-1;i>=0;i--)if(clear||frame-active[i].Seen>300)active[i].Release();
 }
 VeilContact59(Part part,Part[] layers,Part[] attachments) {
  basis=part;supports=layers.Select(AutomaticClothingFit59.Envelope).ToArray();
  supportTops=layers.Select(layer=>layer.mesh.bounds.max.y).ToArray();
  moving=Enumerable.Range(0,part.basis.Length).Where(i=>part.basis[i].y<.89f).ToArray();
  tuck=new float[moving.Length];weights=new float[moving.Length];freeHem=new float[moving.Length];restGaps=new float[layers.Length][];
  for(int j=0;j<layers.Length;j++)restGaps[j]=new float[moving.Length];
  static float Smooth(float t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
  var attachmentBounds=attachments.Select(attachment=>attachment.mesh.bounds).Where(bounds=>bounds.extents.x>0&&bounds.center.z<0).ToArray();
  var packed=attachmentBounds.Length==0?null:(Vector3[])part.basis.Clone();
  for(int k=0;k<moving.Length;k++) {
   var p=part.basis[moving[k]];float t=Math.Clamp((.89f-p.y)/.20f,0,1);
   weights[k]=t*t*(3-2*t);freeHem[k]=1;
   for(int j=0;j<layers.Length;j++) {
    float support=supports[j].SurfaceRadius(p);
    restGaps[j][k]=support>0?Radius(p)-support:float.PositiveInfinity;
    // A hem held under the backpack lid cannot billow through its front.
    freeHem[k]=Math.Min(freeHem[k],Math.Clamp(restGaps[j][k]/.032f,0,1));
   }
   // Thread the central back panel under the worn pack. Its side panels are
   // outside the pack and must retain their independent drape.
   float cover=0;
   if(packed!=null){
    foreach(var obstacle in attachmentBounds){
     float lateral=MathF.Abs(p.x-obstacle.center.x)/obstacle.extents.x;
     float overlap=(1-Smooth((lateral-.55f)/.24f))*Smooth((obstacle.max.y-p.y)/.045f)
          *Smooth((p.y-obstacle.min.y)/.04f)*Smooth((obstacle.max.z-p.z)/.06f);
     cover=Math.Max(cover,overlap);
    }
    tuck[k]=.018f*cover;packed[moving[k]].z+=tuck[k];
   }
   freeHem[k]=1-cover+cover*freeHem[k];
  }
  neutral=packed==null?part:new Part(part,packed,part.normals,part.mesh.name+"_UnderBackpack");
 }
 static float Radius(Vector3 p)=>MathF.Sqrt(p.x*p.x+p.z*p.z);
 public sealed class Motion {
  readonly Part standing,body;
  readonly List<Part> lower;
  readonly Part[] attachments;
  readonly VeilContact59 prepared;
  FitKey key;
  VeilContact59 fit;
  public Part Display;
  public Part Shown=>fit==null?null:Neutral?fit.neutral:Display;
  public Vector3[] Guide,Direction;
  public bool Neutral;public int Seen,Corrected,Updates,ContactBuilds;public float MaxCorrection,PeakDisplacement;
  public float Clock=float.NaN,Lift,Velocity,LastLift=float.NaN,LastPitch=float.NaN;
  public Motion(Part standing,Part body,List<Part> lower,Part[] attachments){
   this.standing=standing;this.body=body;this.lower=lower;this.attachments=attachments;
  }
  internal Motion(VeilContact59 restored){prepared=restored;}
  internal RestRecord CaptureRest(Func<Part,int> index)=>RestRecord.Freeze(new VeilContact59(standing,
    lower.Prepend(body).ToArray(),attachments),index);
  public Part Draw(Matrix4x4 head,float pitch){
   Seen=Time.frameCount;
   if(fit==null){
    if(prepared!=null)fit=prepared;
    else {
    key=new(standing,body,string.Join(",",lower.Select(part=>part.mesh.GetInstanceID())),
     string.Join(",",attachments.Select(part=>part.mesh.GetInstanceID()).Order()));
    if(!fits.TryGetValue(key,out fit)){
     fit=new VeilContact59(standing,lower.Prepend(body).ToArray(),attachments);fits.Add(key,fit);
    }
    }
    fit.users++;active.Add(this);
   }
   var part=fit.Pose(head,pitch,this);Neutral=part==fit.neutral;return part;
  }
  public void Release(){
   if(fit==null)return;
   if(Display!=null){ElasticMotion52.ForgetMesh(Display.mesh);UnityEngine.Object.Destroy(Display.mesh);Display=null;}
   Guide=Direction=null;
   if(--fit.users==0&&prepared==null){
    if(fit.neutral!=fit.basis){ElasticMotion52.ForgetMesh(fit.neutral.mesh);UnityEngine.Object.Destroy(fit.neutral.mesh);}
    fits.Remove(key);
   }
   active.Remove(this);fit=null;Clock=LastLift=LastPitch=float.NaN;Lift=Velocity=PeakDisplacement=MaxCorrection=0;Corrected=0;
  }
 }
 Part Pose(Matrix4x4 head,float pitch,Motion state) {
  // The same tick clock and damped response are used by the existing body motion.
  // Standing movement comes from the actual pawn signal. Dropping the head
  // creates a small outward release, which settles again on recovery.
  float now=BodyPartMotion.Clock/60f;
  float target=Math.Clamp(MathF.Abs(pitch)*.00055f+MathF.Abs(ElasticMotion52.Current.z)*.10f,0,.022f);
  float dt=now-state.Clock;
  if(!float.IsFinite(dt)||dt<0||dt>.25f){state.Lift=target;state.Velocity=0;}
  else if(dt>0)ElasticSignal52.Spring(ref state.Lift,ref state.Velocity,target,14,.7f,dt);
  state.Clock=now;
  float lift=MathF.Round(state.Lift*2400f)/2400f;
  if(pitch==0&&lift==0){state.LastLift=float.NaN;state.PeakDisplacement=0;return neutral;}
  if(pitch==state.LastPitch&&lift==state.LastLift)return state.Display;
  if(state.Display==null){
   state.Display=new Part(basis,basis.basis,basis.normals,basis.mesh.name+"_VeilContact");
   state.Guide=new Vector3[moving.Length];state.Direction=new Vector3[moving.Length];
  }
  var display=state.Display;
  if(pitch!=state.LastPitch){
   var inverse=head.inverse;
   state.Corrected=0;state.MaxCorrection=0;state.ContactBuilds++;
   for(int k=0;k<moving.Length;k++) {
   int i=moving[k];var rest=basis.basis[i];float w=weights[k];
   // Work in the torso frame. This keeps the supported hem near the backpack
   // during head tuck while the fixed hood and face opening follow the hair.
   var p=Vector3.Lerp(head.MultiplyPoint3x4(rest),rest,w);
   float r=Radius(p);
   float required=r,originalHeight=p.y;
   for(int j=0;j<supports.Length;j++) {
    float gap=restGaps[j][k];
    // A rucksack can legitimately cover the hem. Only the original outer
    // branch must stay outside. Keep the initial clearance up to 4 mm.
    if(gap<0)continue;
    float surface=supports[j].SurfaceRadius(p);
    if(surface<=0)continue;
    float outside=surface+Math.Min(.004f,gap);
    // Crossing the upper edge of a backpack calls for resting on its lid,
    // rather than moving the panel out to the far wall of the bag.
    float top=supportTops[j]+.002f;
    if(rest.y>=supportTops[j]&&p.y<top&&top-p.y<outside-r)p.y=top;
    else required=Math.Max(required,outside);
   }
   float correction=required-r;
   float vertical=p.y-originalHeight;
   if(correction>0||vertical>0){state.Corrected++;state.MaxCorrection=Math.Max(state.MaxCorrection,MathF.Sqrt(correction*correction+vertical*vertical));}
   var direction=r>0?new Vector3(p.x/r,0,p.z/r):Vector3.zero;
   p+=direction*correction;p.z+=tuck[k];
   state.Guide[k]=inverse.MultiplyPoint3x4(p);
   state.Direction[k]=inverse.MultiplyVector(direction)*(w*freeHem[k]);
   var n=basis.normals[i];
   display.currentNormals[i]=Vector3.Lerp(n,inverse.MultiplyVector(n),w).normalized;
   }
  }
  state.PeakDisplacement=0;
  for(int k=0;k<moving.Length;k++){
   int i=moving[k];display.points[i]=state.Guide[k]+state.Direction[k]*lift;
   state.PeakDisplacement=Math.Max(state.PeakDisplacement,(display.points[i]-basis.basis[i]).magnitude);
  }
  if(upload!=null)upload(display.mesh,display.points,display.currentNormals,Array.Empty<Vector4>());
  else display.Upload();
  state.Updates++;state.LastPitch=pitch;state.LastLift=lift;return display;
 }
}

// Run the light retirement check even when the last veil wearer is offscreen.
public sealed class VeilLifetime59:GameComponent {
 public VeilLifetime59(Game game){VeilContact59.Retire(true);}
 public override void GameComponentUpdate()=>VeilContact59.Retire();
}
