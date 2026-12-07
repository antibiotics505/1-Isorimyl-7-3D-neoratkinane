using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
 sealed record RegionalParts(Part Body,Part Crown);
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,RegionalParts>> regionalParts=new();
 static readonly ConditionalWeakTable<Part,ConditionalWeakTable<Part,Dictionary<Matrix4x4,Part>>> regionalDraws=new();

 static bool OccupiesCrown(ThingDef def)=>def.apparel.bodyPartGroups.Any(group=>
  group==BodyPartGroupDefOf.UpperHead||group==BodyPartGroupDefOf.FullHead);

 static RegionalParts SeparateCrown(ThingDef def,Part source){
  var reference=BodyVariants53.ReferenceBody("Thin");
  if(source?.anchor!="body"||reference==null||!OccupiesCrown(def)||
     !def.apparel.layers.Any(NativeHeadLayer)||!def.apparel.layers.Any(layer=>!NativeHeadLayer(layer)))return null;
  return regionalParts.GetOrCreateValue(source).GetValue(reference,body=>{
   var topology=GarmentTopology59.GeometryFor(source);
   var roots=Enumerable.Range(0,topology.Points.Length).ToArray();
   int Root(int i){
    while(roots[i]!=i){roots[i]=roots[roots[i]];i=roots[i];}
    return i;
   }
   foreach(var edge in topology.Edges)roots[Root(edge.B)]=Root(edge.A);
   var bodyBounds=body.mesh.bounds;
   // Leave the neckline clear of the seam between the body and head regions.
   float crownStart=bodyBounds.max.y+bodyBounds.size.y*.08f;
   var crownRoots=new HashSet<int>();
   for(int i=0;i<topology.Points.Length;i++)
    if(topology.Points[i].y>crownStart)crownRoots.Add(Root(i));
   if(crownRoots.Count==0)return new(null,null);
   var crown=new int[source.Topology.Length][];
   var torso=new int[source.Topology.Length][];
   for(int s=0;s<source.Topology.Length;s++){
    var capFaces=new List<int>();var bodyFaces=new List<int>();
    var faces=source.Topology[s];
    for(int i=0;i<faces.Length;i+=3){
     var output=crownRoots.Contains(Root(topology.Weld[faces[i]]))?capFaces:bodyFaces;
     output.Add(faces[i]);output.Add(faces[i+1]);output.Add(faces[i+2]);
    }
    crown[s]=capFaces.ToArray();torso[s]=bodyFaces.ToArray();
   }
   // Keep connected cloth intact when no independent crown section exists.
   if(torso.All(slot=>slot.Length==0)||crown.All(slot=>slot.Length==0))return new(null,null);
   var bodySection=source.SlicePose(source,torso,0);
   var crownSection=source.SlicePose(source,crown,0);
   bodySection.mesh.name=source.mesh.name+"_BodyRegion";
   crownSection.mesh.name=source.mesh.name+"_CrownRegion";
   if(FollowsBreast(source))breastParts.TryAdd(bodySection,breastMotionMarker);
   return new(bodySection,crownSection);
  });
 }

 static double CrownLayer(Item item)=>item.Definition.apparel.layers.Where(NativeHeadLayer).Max(layer=>layer.drawOrder);

 static void FitCrownContacts(Outfit outfit,Item[] items,Part body,Part baseBody,List<Part> lowerParts,GarmentEnvelope59[] envelopes){
  foreach(var item in items){
   var crown=item.CrownRegion;
   if(crown==null)continue;
   double crownLayer=CrownLayer(item);
   var supports=Enumerable.Range(0,items.Length).Where(i=>{
    var lower=items[i];
    return lower.Part?.anchor=="body"&&lower.Asset.Mount==null&&lower.FitLayer<crownLayer&&
     !(lower.Apparel!=null&&outfit.Replacements.ContainsKey(lower.Apparel))&&crown.mesh.bounds.Intersects(lower.Part.mesh.bounds);
   }).ToArray();
   if(supports.Length==0)continue;
   var cloth=item.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
   if(!(cloth?.Any(canMove=>canMove)??(item.Asset.YieldingCloth||item.Asset.FitType=="cloth")))continue;
   // The hanging edges meet the finished body outfit as an outer layer.
   var settled=CapeCollarCoverage59.SettleOuter(crown,crown,supports.Select(i=>items[i].Part).ToArray(),cloth,exactResidual:true);
   foreach(int index in supports){
    var support=items[index];
    if(ReferenceEquals(support,item)||IsRigidFit(support))continue;
    var flexible=support.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
    if(!(flexible?.Any(canMove=>canMove)??(support.Asset.YieldingCloth||support.Asset.FitType=="cloth")))continue;
    var previous=support.Part;
    var fitted=CapeCollarCoverage59.SettleCoveredPair(previous,settled,body,baseBody,flexible);
    if(ReferenceEquals(previous,fitted))continue;
    var supportIndex=lowerParts.IndexOf(previous);
    if(supportIndex>=0)lowerParts[supportIndex]=fitted;
    support.Part=fitted;
    envelopes[index]=TailEnvelope(fitted,support.CoveredTailRoot,support.SurfaceDefinitions);
    if(FollowsBreast(previous))breastParts.TryAdd(fitted,breastMotionMarker);
    if(downedParts.TryGetValue(previous,out var downed))downedParts.AddOrUpdate(fitted,downed);
   }
   item.CrownRegion=settled;
  }
 }
 static Part CropUnderCrown(Part visible,Item below,Item[] items,Outfit outfit,bool[] solid){
  foreach(var cover in items){
   var crown=cover.CrownRegion;
   if(crown==null||ReferenceEquals(cover,below)||below.FitLayer>=CrownLayer(cover)||
      (cover.Apparel!=null&&outfit.Replacements.ContainsKey(cover.Apparel))||!visible.mesh.bounds.Intersects(crown.mesh.bounds))continue;
   var opaque=cover.SurfaceDefinitions?.Select(surface=>surface.opacity==1&&
    (OpaqueCloth(surface.material)||surface.material=="metal")).ToArray();
   if(!(opaque?.Any(value=>value)??cover.Asset.YieldingCloth))continue;
   // Test actual covered triangles. A free opening between the drape edges
   // must not remove any part of the supporting garment.
   visible=CapeCollarCoverage59.CropCoveredDraw(visible,crown,solid,opaque);
  }
  return visible;
 }
 static Part AssembleRegions(Part body,Part crown,Matrix4x4 headPose){
  var byPose=regionalDraws.GetOrCreateValue(body).GetOrCreateValue(crown);
  if(byPose.TryGetValue(headPose,out var assembled))return assembled;
  // Positions can follow two bindings while retaining a single submission per material.
  int offset=body.basis.Length;
  var points=body.basis.Concat(crown.basis.Select(headPose.MultiplyPoint3x4)).ToArray();
  var normals=body.normals.Concat(crown.normals.Select(n=>headPose.MultiplyVector(n).normalized)).ToArray();
  assembled=new Part(body,points,normals,body.mesh.name+"_Regions",
    body.mesh.uv.Concat(crown.mesh.uv).ToArray(),body.mesh.uv2.Concat(crown.mesh.uv2).ToArray(),
    body.Topology.Select((indices,s)=>indices.Concat(crown.Topology[s].Select(i=>i+offset)).ToArray()).ToArray());
  if(FollowsBreast(body))breastParts.TryAdd(assembled,breastMotionMarker);
  byPose.Add(headPose,assembled);
  return assembled;
 }
}
