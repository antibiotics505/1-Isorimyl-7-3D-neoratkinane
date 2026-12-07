using System.Text.Json;
using UnityEngine;
namespace RatkinFacePlaybackTest;

// Retained stage22 cue timing, evaluated independently for each pawn.
static class FaceEffects47 {
 const float DrawCutoff=.025f;
 #pragma warning disable CS0649
 sealed class Row {public string name,style,state,file;public float[] origin;}
 #pragma warning restore CS0649
 sealed class Entry {public Part part;public Vector3 origin;public int group;public bool sweat,bead,trail;}
 public sealed class Cue {
  public float start,stop;public bool active,started;
  public void Request(bool on,float t){if(on&&!active){start=t;started=true;}if(!on&&active)stop=t;active=on;}
  public float Release(float t,float duration)=>active?1:1-Ease((t-stop)/duration);
 }
 public sealed class State {
  public readonly Cue tears=new(),sweat=new();public readonly MaterialPropertyBlock tearBlock=new(),trailBlock=new(),sweatBlock=new();
  public readonly float[] size=new float[5],travel=new float[5];public float tearsAlpha,sweatAlpha;
  internal bool Visible=>tearsAlpha>DrawCutoff || sweatAlpha>DrawCutoff;
 }
 static readonly Dictionary<(string,string,string),Entry> entries=new();
 public static int Draws;public static long UpdateBytes;public static readonly HashSet<int> DrawnPawns=new();
 public static void Init(Part[] original){
  string dir=Path.Combine(PlaybackMod.Pack.RootDir,"FaceAssets47");var source=original.ToDictionary(p=>p.mesh.name);
  Row[] rows;
  try{rows=JsonSerializer.Deserialize<Row[]>(File.ReadAllText(Path.Combine(dir,"effects.json")),new JsonSerializerOptions{IncludeFields=true})??Array.Empty<Row>();}
  catch(Exception error){AssetCompatibility.Fault("face mesh","effects.json",error);return;}
  foreach(var r in rows)try{
   if(string.IsNullOrWhiteSpace(r?.file)||Path.GetFileName(r.file)!=r.file||r.origin?.Length!=3||r.origin.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid face effect");
   var parent=source[r.name];bool sweat=r.name.StartsWith("FX_Sweat",StringComparison.Ordinal),bead=r.name.StartsWith("FX_TearBead",StringComparison.Ordinal);
   var p=new Part(Path.Combine(dir,r.file),new MeshInfo{name=r.name,anchor=parent.anchor}){module=parent.module};
   entries[(r.name,r.style,r.state)]=new(){part=p,origin=new(r.origin[0],r.origin[1],r.origin[2]),sweat=sweat,bead=bead,trail=r.name.StartsWith("FX_TearTrail",StringComparison.Ordinal),group=sweat?(r.name.EndsWith("R_small",StringComparison.Ordinal)?1:r.name.EndsWith("_R",StringComparison.Ordinal)?0:2):(r.name.EndsWith("_L",StringComparison.Ordinal)?3:4)};
  }catch(Exception error){AssetCompatibility.Fault("face mesh",r?.file,error);}
  // Placement uses canonical effect bounds, not the zero-scale authored frame.
  SweatPlacement.Init(original.Select(p=>entries.TryGetValue((p.mesh.name,"Base","normal"),out var e)?e.part:p).ToArray());
 }
 static float Ease(float v){v=Mathf.Clamp01(v);return v*v*(3-2*v);}
 static void Drop(State s,Cue cue,int group,float tick,float delay,float period,float life,float peak,float release){
  s.size[group]=0;s.travel[group]=0;if(!cue.started)return;
  float n=Mathf.Floor((tick-cue.start-delay)/period),born=cue.start+delay+n*period,age=tick-born;
  if(n<0||(!cue.active&&born>=cue.stop)||age<0||age>=life)return;
  float p=age/life;s.size[group]=Ease(p/(group<3?.17f:.18f))*(1-Ease((p-(group<3?.65f:.72f))/(group<3?.35f:.28f)))*peak*release;s.travel[group]=Ease(p);
 }
 public static void Update(FaceLive47.State f){
  long allocation=GC.GetAllocatedBytesForCurrentThread();var s=f.effects;float t=f.source.tick;
  s.tears.Request(f.source.channels[6].shape=="tear",t);s.sweat.Request(f.mouthShape=="puzzle",t);
  s.tearsAlpha=s.tears.started?s.tears.Release(t,20):0;s.sweatAlpha=s.sweat.started?s.sweat.Release(t,18)*.85f:0;
  if(!s.Visible)return;
  Drop(s,s.sweat,0,t,0,108,48,1,s.sweatAlpha/.85f);Drop(s,s.sweat,1,t,7,108,48,.68f,s.sweatAlpha/.85f);Drop(s,s.sweat,2,t,28,108,48,.82f,s.sweatAlpha/.85f);
  Drop(s,s.tears,3,t,21,94,65,1,s.tearsAlpha);Drop(s,s.tears,4,t,38,94,65,1,s.tearsAlpha);
  s.tearBlock.SetFloat("_Opacity",s.tearsAlpha);s.trailBlock.SetFloat("_Opacity",s.tearsAlpha*.75f);s.sweatBlock.SetFloat("_Opacity",s.sweatAlpha);
  UpdateBytes+=GC.GetAllocatedBytesForCurrentThread()-allocation;
 }
 public static void Draw(Part original,FaceLive47.State f,Matrix4x4 head,Material[] mats){
  var s=f.effects;if(!s.Visible)return;
  string name=original.mesh.name;bool dynamic=name.StartsWith("FX_Sweat",StringComparison.Ordinal)||name.StartsWith("FX_TearBead",StringComparison.Ordinal);
  if(!entries.TryGetValue((name,dynamic?"Base":f.lidStyle,dynamic?"normal":f.lidShape),out var e))return;
  float alpha=e.sweat?s.sweatAlpha:s.tearsAlpha;if(alpha<=DrawCutoff)return;
  var matrix=head;
  if(dynamic){
   float size=s.size[e.group],travel=s.travel[e.group];if(size<.002f)return;
   var movement=e.sweat?new Vector3((e.group==2?-.043f:e.group==1?.027f:.043f)*travel*.46f,(.014f*Mathf.Sin(travel*Mathf.PI)-.040f*travel)*.46f,0):new Vector3(0,-.065f*travel*.46f,0);
   if(e.sweat)matrix=SweatPlacement.Place(e.part,matrix);
   matrix*=Matrix4x4.Translate(e.origin+movement)*Matrix4x4.Scale(new(size,size,size))*Matrix4x4.Translate(-e.origin);
  }
  var block=e.sweat?s.sweatBlock:e.trail?s.trailBlock:s.tearBlock;
  for(int i=0;i<e.part.materialIds.Length;i++)ElasticMotion52.Draw(e.part.mesh,matrix,mats[e.part.materialIds[i]],0,null,i,block);
  Draws++;DrawnPawns.Add(f.source.pawn);
 }
}
