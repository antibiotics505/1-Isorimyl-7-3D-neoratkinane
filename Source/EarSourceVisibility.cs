using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using Verse;
using AlienRace;
namespace RatkinFacePlaybackTest;

// Follow the installed game's real render-node workers, including mod patches.
// Cache only node identity/ancestry, never the mutable visibility decision.
static class EarSourceVisibility {
 sealed class Nodes { public PawnRenderNode Root; public PawnRenderNode[] Left,Right; public AlienPartGenerator.BodyAddon LeftDef,RightDef; public bool DefsRead; public string ExpectedLeft,ExpectedRight; public string Variant="Round"; }
 static readonly ConditionalWeakTable<Pawn,Nodes> cache=new();
 delegate void AdjustCall(PawnRenderTree tree,ref PawnDrawParms parms);
 static readonly AdjustCall adjust=CreateAdjust();
 public static int TreeBuilds,DecisionCalls;
 public static EarDisplayState LastState;
 public static string Variant(Pawn p)=>cache.TryGetValue(p,out var n)?n.Variant:null;
 // Equipment preflight runs before FigureFrame/native node visibility exists.
 // Active genes select the expected asset; Read still verifies the actual HAR nodes.
 public static string ExpectedVariant(Pawn p){
  string variant="Round";
  foreach(var name in new[]{"Lowland","Snow","Rock","Bat"})
   if(p.genes?.GenesListForReading.Any(g=>g.Active&&g.def.defName=="OAGene_"+name+"RatkinEar")==true)variant=name;
  return variant;
 }
 static string SourceDef(Nodes n,bool left)=>"Things/Ratkin/BodyAddon/"+(n.Variant=="Round"?"RK_Texture_Ear":"DummyEar")+(left?"Left":"Right");
 static string SourceGraphic(Nodes n,bool left)=>n.Variant=="Round"?SourceDef(n,left):"Things/Ratkin/BodyAddon/OARK_"+n.Variant+"RatkinEar"+(left?"Left":"Right");
 public static object Diagnose(Pawn p){
  var tree=p.Drawer.renderer.renderTree;var found=new List<object>();
  void Visit(PawnRenderNode n){if(n==null)return;if(n is AlienPawnRenderNode_BodyAddon a)found.Add(new{a.props.addon.path,graphic=a.PrimaryGraphic?.path,staticVisible=a.props.addon.CanDrawAddonStatic(p),dynamicVisible=a.props.addon.CanDrawAddon(p)});if(n.children!=null)foreach(var c in n.children)Visit(c);}
  Visit(tree.rootNode);var cached=cache.GetOrCreateValue(p);
  return new{state=LastState,tree.Resolved,nodes=found,
   leftDef=cached.LeftDef?.path,rightDef=cached.RightDef?.path,
   leftStatic=cached.LeftDef?.CanDrawAddonStatic(p),rightStatic=cached.RightDef?.CanDrawAddonStatic(p),
   cachedLeft=cached.Left?.Length,cachedRight=cached.Right?.Length,
   raceAddons=(p.def as ThingDef_AlienRace)?.alienRace.generalSettings.alienPartGenerator.bodyAddons.Select(a=>a.path).ToArray(),
   universalAddons=Utilities.UniversalBodyAddons.Select(a=>a.path).ToArray()};
 }
 static AdjustCall CreateAdjust(){
  var m=AccessTools.Method(typeof(PawnRenderTree),"AdjustParms");
  return m==null?null:(AdjustCall)Delegate.CreateDelegate(typeof(AdjustCall),null,m);
 }
 static void Walk(PawnRenderNode node,List<PawnRenderNode> path,Nodes result){
  if(node==null)return;path.Add(node);
  // Bind the actual source node; don't guess from ear meshes or helmet bounds.
  if(node is AlienPawnRenderNode_BodyAddon addonNode){
   // Missing body parts deliberately have no graphic. Bind identity to the
   // source addon definition, then let CanDrawNow decide the current visibility.
   string texture=addonNode.props.addon.path;
   if(texture==SourceDef(result,true)){result.Left=path.ToArray();result.LeftDef=addonNode.props.addon;}
   if(texture==SourceDef(result,false)){result.Right=path.ToArray();result.RightDef=addonNode.props.addon;}
  }
  if(node.children!=null)foreach(var child in node.children)Walk(child,path,result);
  path.RemoveAt(path.Count-1);
 }
 static bool SourceMatches(PawnRenderNode[] path,string expected){
  var graphic=((AlienPawnRenderNode_BodyAddon)path[^1]).PrimaryGraphic;
  return graphic==null||graphic.path==expected;
 }
 static bool Drawn(PawnRenderNode[] path,PawnDrawParms parms){
  // Parent suppression is essential: an addon worker alone can say true while
  // a cockpit/replacement renderer has hidden the pawn's whole head branch.
  foreach(var n in path)if(!n.Worker.CanDrawNow(n,parms))return false;
  return true;
 }
 public static EarDisplayState Read(FigureFrame f,bool fitValidated,bool omittedHeadwear=false){
  DecisionCalls++;var p=f.Pawn;
  bool inWorld=p.Spawned||(p.ParentHolder is Corpse corpse&&corpse.Spawned)||p.CarriedBy?.Spawned==true;
  bool claimed=(f.Hidden&(FigureParts.Head|FigureParts.Addons))!=0;
  bool suppressed=f.HeadHidden&&!omittedHeadwear||f.Headless||f.Skull;
  bool left=false,right=false,known=false;
  // Native carried pawns already have a real FigureFrame from Carried.Draw.
  // Other containers still defer to their vehicle/mech/portrait renderer.
  if(inWorld&&!claimed&&!suppressed&&adjust!=null){
   var tree=p.Drawer?.renderer?.renderTree;
   // Same installed IsoRim AlienCards contract: a fresh dirty tree may not yet
   // be initialized by2D drawing, especially immediately after a2D/3D switch.
   if(tree!=null&&!tree.Resolved)tree.EnsureInitialized(PawnRenderFlags.Clothes|PawnRenderFlags.Headgear);
   if(tree?.Resolved==true&&tree.rootNode!=null){
    var n=cache.GetOrCreateValue(p);
    if(n.Root!=tree.rootNode){
     n.DefsRead=false;n.LeftDef=n.RightDef=null;
     // Genes select the expected source family only. Actual HAR graphics below
     // must agree; an unknown patched graphic falls back instead of guessing.
     n.Variant=ExpectedVariant(p);
     n.ExpectedLeft=SourceGraphic(n,true);n.ExpectedRight=SourceGraphic(n,false);
    }
    if(!n.DefsRead){
     n.DefsRead=true;
     // Match HAR CompRenderNodes: race addons AND universal addons. Starting
     // with a missing ear must work without first seeing its render node.
     var definitions=Utilities.UniversalBodyAddons.AsEnumerable();
     if(p.def is ThingDef_AlienRace race)definitions=race.alienRace.generalSettings.alienPartGenerator.bodyAddons.Concat(definitions);
     foreach(var addon in definitions){
      if(addon.path==SourceDef(n,true))n.LeftDef=addon;
      if(addon.path==SourceDef(n,false))n.RightDef=addon;
     }
    }
    if(n.Root!=tree.rootNode){n.Root=tree.rootNode;n.Left=n.Right=null;Walk(n.Root,new List<PawnRenderNode>(),n);TreeBuilds++;}
    // HAR AlienComp.CompRenderNodes omits addons whose STATIC source condition
    // is false (including missing anatomical parts). That is a known hidden
    // ear, not a missing adapter. An unexplained absent node still falls back.
    known=(n.Left!=null||(n.LeftDef!=null&&!n.LeftDef.CanDrawAddonStatic(p)))
       &&(n.Right!=null||(n.RightDef!=null&&!n.RightDef.CanDrawAddonStatic(p)));
    if(known){
     var parms=PawnDrawParms.Default;parms.pawn=p;parms.dead=p.Dead;
     parms.posture=p.GetPosture();parms.bed=p.CurrentBed();parms.facing=p.Rotation;
     parms.flags=PawnRenderFlags.Clothes|PawnRenderFlags.Headgear;
     adjust(tree,ref parms);if(omittedHeadwear)parms.skipFlags&=~(ulong)RenderSkipFlagDefOf.Head;left=n.Left!=null&&Drawn(n.Left,parms);right=n.Right!=null&&Drawn(n.Right,parms);
     known=(!left||SourceMatches(n.Left,n.ExpectedLeft))&&(!right||SourceMatches(n.Right,n.ExpectedRight));
    }
   }
  }
  return LastState=new(known,left,right,inWorld,suppressed,claimed,f.HeadgearShown,fitValidated);
 }
}
