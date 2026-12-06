namespace RatkinFacePlaybackTest;

// Deliberately independent of meshes, cameras and world collision. Visibility
// is decided before selecting an appearance fit. Unknown is never "push out".
public enum EarRenderRoute { OriginalRenderer, Hidden, FittedEars }
[System.Flags]
public enum EarSides { None=0, Left=1, Right=2, Both=Left|Right }
public readonly record struct EarDisplayState(
 bool SourceKnown, bool LeftShown, bool RightShown, bool PawnInWorld,
 bool HeadSuppressed, bool ForeignRendererClaimsPawn, bool GearShown,
 bool FitValidated, bool GearAdapted=false);
public static class EarVisibilityPolicy {
 public static EarSides DrawSides(in EarDisplayState s) {
  if(Resolve(s)!=EarRenderRoute.FittedEars)return EarSides.None;
  return (s.LeftShown?EarSides.Left:EarSides.None)|(s.RightShown?EarSides.Right:EarSides.None);
 }
 public static EarRenderRoute Resolve(in EarDisplayState s) {
  if(!s.SourceKnown || !s.PawnInWorld || s.HeadSuppressed || s.ForeignRendererClaimsPawn)
   return EarRenderRoute.OriginalRenderer;
  // Only registered clothing with an independent head mesh can use this route.
  // Unknown headgear keeps the original renderer and source visibility rules.
  if(s.GearShown&&!s.GearAdapted) return EarRenderRoute.OriginalRenderer;
  if(!s.LeftShown && !s.RightShown) return EarRenderRoute.Hidden;
  return s.FitValidated?EarRenderRoute.FittedEars:EarRenderRoute.OriginalRenderer;
 }
}
