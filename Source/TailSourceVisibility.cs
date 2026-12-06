using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using Verse;
using AlienRace;
namespace RatkinFacePlaybackTest;

// Tail-specific HAR source identity and live ancestor visibility. The body,
// not the head, owns the attachment. No camera-facing or mech relocation.
static class TailSourceVisibility {
 const string Source="Things/Ratkin/BodyAddon/RK_Texture_Tail";
 sealed class Nodes {public PawnRenderNode Root;public PawnRenderNode[] Path;public AlienPartGenerator.BodyAddon Def;public bool Mismatch;}
 static readonly ConditionalWeakTable<Pawn,Nodes> cache=new();
 static readonly string[] thin={"Thin"};
 delegate void AdjustCall(PawnRenderTree tree,ref PawnDrawParms parms);
 static readonly AdjustCall adjust=(AdjustCall)Delegate.CreateDelegate(typeof(AdjustCall),null,AccessTools.Method(typeof(PawnRenderTree),"AdjustParms"));
 public sealed record State(bool Known,bool Shown,string Reason);
 public static readonly Dictionary<int,State> Last=new();
 static void Walk(PawnRenderNode node,List<PawnRenderNode> path,Nodes n){
  if(node==null)return;path.Add(node);
  if(node is AlienPawnRenderNode_BodyAddon a&&a.props.addon.path==Source){n.Path=path.ToArray();n.Def=a.props.addon;n.Mismatch=a.PrimaryGraphic!=null&&a.PrimaryGraphic.path!=Source;}
  if(node.children!=null)foreach(var child in node.children)Walk(child,path,n);path.RemoveAt(path.Count-1);
 }
 public static State Read(FigureFrame f){
  var p=f.Pawn;State Finish(bool known,bool shown,string why){var s=new State(known,shown,why);Last[p.thingIDNumber]=s;return s;}
  if(!(p.Spawned||p.ParentHolder is Corpse corpse&&corpse.Spawned||p.CarriedBy?.Spawned==true))return Finish(true,false,"contained/off-map");
  if(!f.BodyShown||(f.Hidden&(FigureParts.Body|FigureParts.Addons))!=0)return Finish(true,false,"body/ancestor suppressed");
  var tree=p.Drawer?.renderer?.renderTree;if(tree==null)return Finish(false,false,"no render tree");
  if(!tree.Resolved)tree.EnsureInitialized(PawnRenderFlags.Clothes|PawnRenderFlags.Headgear);
  if(!tree.Resolved||tree.rootNode==null)return Finish(false,false,"unresolved render tree");
  var n=cache.GetOrCreateValue(p);
  if(n.Root!=tree.rootNode){
   n.Root=tree.rootNode;n.Path=null;n.Def=null;n.Mismatch=false;
   var defs=Utilities.UniversalBodyAddons.AsEnumerable();if(p.def is ThingDef_AlienRace race)defs=race.alienRace.generalSettings.alienPartGenerator.bodyAddons.Concat(defs);
   n.Def=defs.FirstOrDefault(d=>d.path==Source);Walk(n.Root,new List<PawnRenderNode>(),n);
  }
  if(n.Def==null)return Finish(false,false,"unrecognized source graphic");
  if(!n.Def.CanDrawAddonStatic(p))return Finish(true,false,"HAR static condition");
  if(n.Path==null)return Finish(false,false,"missing expected source node");
  var parms=PawnDrawParms.Default;parms.pawn=p;parms.dead=p.Dead;parms.posture=p.GetPosture();parms.bed=p.CurrentBed();parms.facing=p.Rotation;parms.flags=PawnRenderFlags.Clothes|PawnRenderFlags.Headgear;adjust(tree,ref parms);
  foreach(var node in n.Path)if(!node.Worker.CanDrawNow(node,parms))return Finish(true,false,"HAR live condition/ancestor");
  if(n.Mismatch)AssetCompatibility.Pick(p.thingIDNumber,"tail","HAR replacement","thin",thin,_=>TailRuntime.Available);
  return Finish(true,true,"HAR visible thin tail");
 }
}
