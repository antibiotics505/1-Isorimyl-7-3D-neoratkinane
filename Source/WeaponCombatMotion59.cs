using System.Runtime.CompilerServices;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

public static partial class WeaponEquipment59 {
 public static bool CombatMotionEnabled => modernEquipped || GenCommandLine.CommandLineArgPassed("ratkincombat59");
 sealed class CombatMotion {
  public Thing Item; public Map Map; public WeaponCombatSignal59 Signal = new();
  public Vector3 Direction = Vector3.forward, Clearance;
  public double FitTime = -1; public int ClockDomain, MeleeTick = -1, MeleeEventTick = -1, MeleeIndex = -1;
  public HandPlacement.Result Placement; public GarmentEnvelope59[] Envelopes;
  public Vector3 LastLeft, LastRight, LeftOffset, RightOffset;
  public string LeftGrip, RightGrip; public double LeftChanged, RightChanged; public bool HandsSeen;
  public int HandFrame = -1;
  public long ShotSequence;
  public CombatMotion Fork(){
   var copy=(CombatMotion)MemberwiseClone();
   copy.Signal=Signal.Fork();
   return copy;
  }
 }
 static readonly ConditionalWeakTable<Pawn, CombatMotion> combatMotions = new();
 // Shared resolution keeps authored/external-model priority and the existing
 // Ratkin body eligibility. Reuse the current sprite cache, not a second analyser.
 static Asset CombatAsset(Pawn pawn,Thing item) {
  if(!CombatMotionEnabled||pawn==null||!VisualScope(pawn)||item==null||pawn.equipment?.Primary!=item)return null;
  if(modernEquipped||assets.TryGetValue(item.def.defName,out var authored)&&!equippedFailures.Contains(authored))
   return ForWeapon(pawn,item);
  if(states.TryGetValue(pawn,out var s)&&s.Item==item&&s.Asset?.Sprite?.Failed==false
     &&Time.frameCount-s.TakeoverFrame is 0 or 1)return s.Asset;
  return ForWeapon(pawn,item);
 }
 static bool OwnsCombatBody(Pawn pawn) => CombatMotionEnabled && pawn != null && VisualScope(pawn)
  && pawn.equipment?.Primary is { } item && (figurePass.Number!=0
   ? FigureOwner(pawn) is {} owner && owner.Asset.Sprite?.Failed!=true
   : states.TryGetValue(pawn,out var s) && s.Item==item && s.Asset.Sprite?.Failed!=true && Time.frameCount-s.TakeoverFrame is 0 or 1);
 static void InitCombatCompatibility(Harmony harmony) {
  if (!CombatMotionEnabled) return;
  // Optional runtime adapter; no assembly dependency or edits to Workshop files.
  // SQUISHY's native 2D body channels must not be added to our 3D root a second time.
  var type = AccessTools.TypeByName("GunRecoil.GunAnimEngine");
  if (type != null) foreach (var method in AccessTools.GetDeclaredMethods(type))
   if (method.Name == "TryGetFrame") harmony.Patch(method,
    prefix: new HarmonyMethod(typeof(WeaponEquipment59), nameof(SquishyFramePrefix)));
 }
 static bool SquishyFramePrefix(Pawn pawn, ref bool __result) {
  if (!OwnsCombatBody(pawn)) return true;
  __result = false; return false;
 }
 partial struct EquipmentFigurePass {internal CombatMotion Motion;}
 static CombatMotion FigureMotion(Pawn pawn,bool create){
  if(!InFigurePass(pawn)||!figurePass.NestedPawn){
   if(create)return combatMotions.GetValue(pawn,static _=>new CombatMotion());
   combatMotions.TryGetValue(pawn,out var existing);return existing;
  }
  combatMotions.TryGetValue(pawn,out var world);
  if(figurePass.Motion==null){
   var seed=world;
   foreach(var outer in suspendedFigures){
    if(ReferenceEquals(outer.Pawn,pawn)&&outer.Motion!=null){seed=outer.Motion;break;}
   }
   if(seed==null&&!create)return null;
   figurePass.Motion=seed?.Fork()??new CombatMotion();
  }
  var c=figurePass.Motion;
  // A real discharge may occur while this view is suspended. Bring only the
  // native impulse forward; hand history, clearance and orientation stay local.
  if(world!=null&&ReferenceEquals(c.Item,world.Item)&&c.Map==world.Map&&c.ClockDomain==world.ClockDomain&&c.ShotSequence!=world.ShotSequence){
   c.Signal=world.Signal.Fork();
   c.ShotSequence=world.ShotSequence;
  }
  return c;
 }
 static CombatMotion CombatFor(Pawn p, Thing item,bool drawing=false) {
  var c = drawing?FigureMotion(p,true):combatMotions.GetValue(p, static _ => new CombatMotion());
  double now = BodyPartMotion.PreciseClock;
  if (c.Item != item || c.Map != p.Map || c.ClockDomain != BodyPartMotion.ClockDomain) {
   c.Item = item; c.Map = p.Map; c.ClockDomain = BodyPartMotion.ClockDomain; c.Signal.Reset(now / 60);
   c.Clearance = Vector3.zero; c.FitTime = -1; c.MeleeTick = c.MeleeEventTick = c.MeleeIndex = -1;
   c.HandsSeen = false; c.LeftGrip = c.RightGrip = null;
   c.LeftOffset = c.RightOffset = Vector3.zero; c.HandFrame = -1;
   if(drawing&&InFigurePass(p)&&figurePass.NestedPawn&&combatMotions.TryGetValue(p,out var world)&&
      ReferenceEquals(world.Item,item)&&world.Map==p.Map&&world.ClockDomain==c.ClockDomain){
    c.Signal=world.Signal.Fork();c.ShotSequence=world.ShotSequence;
   }
  }
  return c;
 }
 static void CombatShot(Pawn pawn, Thing item) {
  var asset=CombatAsset(pawn,item);if(asset==null||asset.Sprite?.Kind=="thrown")return;
  var c = CombatFor(pawn, item);
  var motion = asset.Motion;
  float travel = Mathf.Clamp(motion?.Data.attackTravel ?? .035f, .018f, .085f);
  float rise = Mathf.Clamp(motion?.AttackAngles.magnitude ?? 2, 1, 7);
  // Bows use the same impulse path with a lighter stock/string response.
  float weight = asset.Data.projectile != null || asset.Sprite?.Kind=="bow" ? .3f : 1;
  if(c.Signal.Shot(Find.TickManager.TicksGame, BodyPartMotion.PreciseClock / 60,
   travel * weight, rise * weight, travel * .22f * weight))c.ShotSequence++;
 }
 // Applied before ElasticMotion52.Begin and BreastMotion54.Begin. Both sample
 // this same root; no second chest oscillator or changes to accepted tuning.
 public static Matrix4x4 CombatBodyRoot(FigureFrame f, Matrix4x4 root) {
  var p = f.Pawn;
  if (!CombatMotionEnabled || !VisualScope(p)) return root;
  var item=p.equipment?.Primary;
  var asset=CombatAsset(p,item);
  if (asset==null
      || !f.BodyShown || f.Lying || f.Carried || f.Dead || p.jobs?.curDriver?.asleep == true
      || p.CurJob?.def.neverShowWeapon == true || p.carryTracker?.CarriedThing != null) {
   if (FigureMotion(p,false) is {} old) { old.Item = null; old.Signal.Reset(BodyPartMotion.PreciseClock / 60); }
   return root;
  }
  var c = CombatFor(p, item,drawing:true); double clock = BodyPartMotion.PreciseClock, now = clock / 60;
  c.Signal.Advance(now);
  if (p.stances?.curStance is Stance_Busy busy && MatchesWeapon(busy.verb, item)) {
   if (busy.focusTarg.IsValid) {
    var target = busy.focusTarg.HasThing ? busy.focusTarg.Thing.DrawPos : busy.focusTarg.Cell.ToVector3Shifted();
    var direction = root.inverse.MultiplyVector(Api.DrawnDelta(p.DrawPos, target)); direction.y = 0;
    if (direction.sqrMagnitude > .0001f) c.Direction = direction.normalized;
   }
   if (busy is Stance_Cooldown && busy.verb.verbProps.IsMeleeAttack && c.MeleeTick != busy.startedTick
       && clock - busy.startedTick >= 3 && clock - busy.startedTick < 8) {
    c.MeleeTick = busy.startedTick;
    // The actual cooldown includes misses. This is exertion, never an impact/damage event.
    c.Signal.Shot(busy.startedTick, now, 0, 0, -.006f);
   }
  }
  var signal = c.Signal;
  var backward = -c.Direction;
  return root * Matrix4x4.TRS(backward * signal.Body,
   Quaternion.AngleAxis(signal.Lean, Vector3.Cross(Vector3.up, backward)), Vector3.one)*MeleeBody(c,asset,p,clock);
 }
 const float GripContactBlendTicks=6f;
 static void CombatWeaponPose(FigureFrame f, State s, bool mounted) {
  if (!CombatMotionEnabled || !VisualScope(f.Pawn)) return;
  var pose = s.Pose; var c = CombatFor(f.Pawn, s.Item,drawing:true); double now = BodyPartMotion.PreciseClock / 60;
  c.Signal.Advance(now);
  if (!pose.Parts[s.Asset.Data.mainPart].Visible) { c.Clearance = Vector3.zero; c.FitTime = now; return; }
  var root = pose.RootBodyLocal; var main = s.Asset.Grips["main"];
  var contact = root.MultiplyPoint3x4(main.Point);
  var forward = root.MultiplyVector(s.Asset.Forward).normalized;
  var axis = Vector3.Cross(forward, Vector3.up);
  if (axis.sqrMagnitude < .01f) axis = Vector3.right;
  var recoil = pose.Held ? Matrix4x4.Translate(-forward * c.Signal.Kick)
   * Matrix4x4.Translate(contact) * Matrix4x4.Rotate(Quaternion.AngleAxis(c.Signal.Rise, axis.normalized))
   * Matrix4x4.Translate(-contact) : Matrix4x4.identity;
  foreach (var entry in pose.Parts) if (entry.Key != pose.SheathPart) entry.Value.BodyLocal = recoil * entry.Value.BodyLocal;
  pose.RootBodyLocal = recoil * root;

  var placement = Clothing59.HandPlacementFor(f.Pawn);
  if (placement != c.Placement) {
   c.Placement = placement;
   c.Envelopes = placement?.Sources.Select(AutomaticClothingFit59.Envelope).ToArray();
  }
  if (c.Envelopes == null) return;
  // A few actual grip/body samples, using the existing immutable outfit cache.
  // No per-frame mesh scans and no requirement for hidden intersections to be zero.
  var correction = Vector3.zero;
  Probe(pose.RightGrip); Probe(pose.LeftGrip);
  float dt = c.FitTime < 0 ? 0 : (float)(now - c.FitTime);
  c.Clearance = c.FitTime < 0 || dt < 0 || dt > .25f ? correction
   : Vector3.Lerp(c.Clearance, correction, 1 - Mathf.Exp(-dt * 22));
  c.FitTime = now;
  var fit = Matrix4x4.Translate(c.Clearance*(mounted?Mathf.SmoothStep(0,1,pose.DrawProgress):1));
  // Keep blade/sheath together during withdrawal so their common contact stays stable.
  foreach (var part in pose.Parts.Values) part.BodyLocal = fit * part.BodyLocal;
  pose.RootBodyLocal = fit * pose.RootBodyLocal; pose.StowedBodyLocal = fit * pose.StowedBodyLocal;

  void Probe(string id) {
   if (id == null) return;
   var grip = s.Asset.Grips[id]; var part = pose.Parts[grip.Part]; if (!part.Visible) return;
   var point = part.BodyLocal.MultiplyPoint3x4(grip.Point)
    - part.BodyLocal.MultiplyVector(grip.Palm).normalized * (placement.Radius * grip.Radius) + correction;
   var radial = new Vector3(point.x, 0, point.z); float distance = radial.magnitude;
   if (distance < .001f) return;
   float surface = 0; foreach (var envelope in c.Envelopes) surface = Mathf.Max(surface, envelope.SurfaceRadius(point));
   // Permit a small rear overlap, as requested, and cap the whole correction.
   float extra = surface > 0 ? Mathf.Max(0, surface + placement.Radius * .45f - distance) : 0;
   correction = Vector3.ClampMagnitude(correction + radial / distance * extra, .065f * placement.Scale);
  }
 }
 internal static void CombatFreeHands(FigureFrame f, Vector3 autoLeft, Vector3 autoRight,
  ref Vector3 left, ref Vector3 right, bool leftHeld, bool rightHeld) {
  if (!CombatMotionEnabled || !VisualScope(f.Pawn) || !TryPlacedState(f.Pawn, out var s)
      || s.Frame != Time.frameCount || !s.Pose.Held&&!s.UsesResolvedMount
      || FigureMotion(f.Pawn,false) is not {} c || c.Item != s.Item || c.Placement == null) return;
  c.HandFrame = Time.frameCount;
  float weight = s.Pose.State == WeaponState59.Combat ? .65f : .15f;
  weight *= Mathf.SmoothStep(0, 1, s.Pose.DrawProgress);
  // Use existing outfit-fitted poses. A shield, work or carry hand is never reclaimed.
  if (!leftHeld) left = Vector3.Lerp(left, c.Placement.MotionFoldedLeft, weight);
  if (!rightHeld) right = Vector3.Lerp(right, c.Placement.MotionFoldedRight, weight);
  double now = BodyPartMotion.PreciseClock;
  if(s.Pose.ActiveVerb?.verbProps.IsMeleeAttack==true&&s.Pose.AttackProgress is >=0 and <=1) {
   float q=s.Pose.AttackProgress, counter=Mathf.Sin(q*Mathf.PI);
   var side=Vector3.Cross(Vector3.up,c.Direction);
   // An unclaimed hand opens for balance and returns; two-handed grips stay locked.
   if(!leftHeld)left+=(-side*.055f-c.Direction*.12f+Vector3.up*.055f)*counter;
   if(!rightHeld)right+=(side*.055f-c.Direction*.12f+Vector3.up*.055f)*counter;
  }
  string leftGrip = s.LeftOwner == s.Item ? s.Pose.LeftGrip : null;
  string rightGrip = s.RightOwner == s.Item ? s.Pose.RightGrip : null;
  // A cold, fully presented weapon has no displayed reach to interpolate from.
  // Real draw/stow and support-hand changes still blend their existing contacts.
  bool initiallyHeld = !c.HandsSeen && s.Pose.Held && (s.Asset.Motion == null || s.Pose.DrawProgress >= 1);
  // Only smooth a change of contact. An established grip remains exactly locked.
  // Apparel-owned hands are excluded from the residual, even during a weapon switch.
  if (!leftHeld || s.LeftOwner == s.Item) Blend(ref left, autoLeft, ref c.LastLeft,
   ref c.LeftOffset, leftGrip, ref c.LeftGrip, ref c.LeftChanged);
  if (!rightHeld || s.RightOwner == s.Item) Blend(ref right, autoRight, ref c.LastRight,
   ref c.RightOffset, rightGrip, ref c.RightGrip, ref c.RightChanged);
  c.HandsSeen = true;
  void Blend(ref Vector3 point, Vector3 automatic, ref Vector3 previous, ref Vector3 offset,
   string grip, ref string oldGrip, ref double changed) {
   if (oldGrip != grip) {
    offset = initiallyHeld && grip != null ? Vector3.zero : (c.HandsSeen ? previous : automatic) - point;
    changed = now; oldGrip = grip;
   }
   point += offset * (1 - Mathf.SmoothStep(0, 1, (float)(now - changed) / GripContactBlendTicks));
   previous = point;
  }
 }
 public static Thing CombatHandWeapon(Pawn p)=>combatMotions.TryGetValue(p,out var c)?c.Item:null;
 public static int CombatHandFrame(Pawn p) => combatMotions.TryGetValue(p, out var c) ? c.HandFrame : -1;
 public static object CombatSnapshot(Pawn p) => combatMotions.TryGetValue(p, out var c)
  ? new { enabled = CombatMotionEnabled, weapon = c.Item?.thingIDNumber, c.Signal.Shots,
    c.Signal.Kick, c.Signal.Rise, c.Signal.Body, c.Signal.Lean, c.HandFrame, c.MeleeEventTick, c.MeleeIndex,
    clearance = new[] { c.Clearance.x, c.Clearance.y, c.Clearance.z } } : null;
}
