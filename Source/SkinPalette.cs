using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// A saved visual identity, independent of chest rolls, jobs and game Rand.
// These six sRGB tones deliberately avoid changing the existing soft skin shader.
static class SkinPalette {
 public static long Assignments;
 public static readonly int[] V1={0xF4D8C5,0xE8BE9E,0xD0A07A,0xB27F58,0x89593E,0x5E3B2C};
 // New identities only: 23%,23%,23%,23%,5%,3%. Saved RGB is never rerolled.
 public static int Index(uint seed){int roll=(int)(seed%100);return roll<92?roll/23:roll<97?4:5;}
 public static Color Colour(int rgb)=>new(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f);
 // The saved palette belongs to this renderer. Native story and HAR channels
 // remain available to the host, portraits, other mods and a later uninstall.
 static readonly ConditionalWeakTable<Pawn,CompRatkinAppearance54> components=new();
 public static Color ForFigure(Pawn pawn){
  var comp=components.GetValue(pawn,static p=>p.GetComp<CompRatkinAppearance54>());
  return comp?.skinAssigned==true?Colour(comp.skinRgb):pawn.story.SkinColor;
 }
 public static void Ensure(CompRatkinAppearance54 c,bool _=false){
  if(!Appearance54.Enabled||c.parent is not Pawn p||!BodyProfile53.IsRace(p.def)||p.story==null)return;
  if(!c.skinAssigned){
   uint seed=Appearance54.StableHash("skin-palette-v1|"+(Find.World?.info?.seedString??""),p.GetUniqueLoadID());
   c.skinIndex=Index(seed);c.skinPaletteVersion=1;c.skinRgb=V1[c.skinIndex];c.skinAssigned=true;
   Assignments++;
  }

 }
}
