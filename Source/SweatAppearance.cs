using UnityEngine;
namespace RatkinFacePlaybackTest;

// Linear RGB: pale water tint, muted blue-gray edge, near-white highlight.
// Only these three runtime materials change; the source blend/cache stays intact.
static class SweatAppearance {
 public static bool Pale=true;
 public static void Apply(Material[] materials,MatInfo[] info,bool pale){
  if(Pale==pale&&initialized)return;Pale=pale;initialized=true;
  foreach(var m in info){
   Color? tint=m.name switch {
    "FX_Sweat_Outline"=>new Color(.20f,.29f,.34f,1),
    "FX_Sweat_Fill"=>new Color(.55f,.74f,.80f,1),
    "FX_Sweat_Highlight"=>new Color(.94f,.98f,1f,1),
    _=>null
   };
   if(tint.HasValue)materials[m.id].SetColor("_Color",pale?tint.Value:new Color(m.color[0],m.color[1],m.color[2],m.color[3]));
  }
 }
 static bool initialized;
}
