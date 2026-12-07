using AlienRace;
using AlienRace.ExtendedGraphics;
using Verse;

namespace RatkinFacePlaybackTest;

// HAR body attachment identity is semantic anatomy + optional source gene.
// A texture patch can change either path without changing the attachment.
static class HarAnatomicalAddon {
 public static AlienPartGenerator.BodyAddon FindUnique(IEnumerable<AlienPartGenerator.BodyAddon> source,
   string part, string label, string gene, string excludedGenePrefix = null) {
  AlienPartGenerator.BodyAddon found=null;
  foreach(var addon in source.Distinct()){
   if(addon.conditions==null)continue;
   bool anatomy=false, hasGene=false, hasOtherGene=false;
   foreach(var c in addon.conditions){
    if(c is ConditionBodyPart b && !b.drawWithoutPart && b.bodyPart?.defName==part &&
       string.Equals(b.bodyPartLabel,label,StringComparison.OrdinalIgnoreCase))anatomy=true;
    if(c is ConditionGene g){
     var key=g.gene?.defName;
     if(key==gene)hasGene=true;
     else if(excludedGenePrefix!=null&&key?.StartsWith(excludedGenePrefix,StringComparison.Ordinal)==true)hasOtherGene=true;
    }
   }
   if(!anatomy||hasOtherGene||(gene!=null&&!hasGene))continue;
   if(found!=null)return null; // Ambiguous identity must not steal a foreign addon.
   found=addon;
  }
  return found;
 }
}
