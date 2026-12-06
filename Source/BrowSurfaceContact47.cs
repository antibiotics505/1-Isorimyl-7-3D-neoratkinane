namespace RatkinFacePlaybackTest;

// Routes ordinary and externally timed brows to the same authored pose recipes.
static class BrowSurfaceContact47 {
 static Dictionary<(string,string,string),Part> authored;
 internal static void Init(Dictionary<(string,string,string),Part> source)=>authored=source;
 internal static Part External(Part original,FaceLive47.State s,float phase)
  => JellyEyes47.ExternalLidSurface&&original!=null ? Resolve(original.mesh.name,s,phase) : null;
 internal static Part NativeDiscrete(string name,FaceLive47.State s)
 {
  if(JellyEyes47.ExternalLidSurface||s==null||!name.StartsWith("Brow_Module_",StringComparison.Ordinal))return null;
  if(BrowBlinkMotion47.NativeAlternate(name,s) is Part alternate)return alternate;
  return s.lidShape is ("half" or "close" or "wink")?Resolve(name,s,s.lidShape=="half"?.5f:1f):null;
 }
 internal static Part Resolve(string name,FaceLive47.State s,float phase){
  if(authored==null||s==null||s.lidStyle==null||s.browStyle==null||s.browShape==null
    ||!name.StartsWith("Brow_Module_",StringComparison.Ordinal))return null;
  var moved=BrowBlinkMotion47.Resolve(name,s,phase);if(moved!=null)return moved;
  return null; // The caller retains the actual authored pose for an isolated recipe.
 }
}


