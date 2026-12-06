namespace RatkinFacePlaybackTest;

// Visual impulses share Elastic52's analytic solver. Time is game seconds.
// One weapon/tick is one discharge: shotgun pellets must not multiply recoil.
internal sealed class WeaponCombatSignal59 {
 public float Kick, Rise, Body, Lean;
 float kickVelocity, riseVelocity, bodyVelocity, leanVelocity;
 double time = -1;
 int lastShot = -1;
 public int Shots { get; private set; }
 internal WeaponCombatSignal59 Fork()=>(WeaponCombatSignal59)MemberwiseClone();
 public void Reset(double now) {
  Kick = Rise = Body = Lean = kickVelocity = riseVelocity = bodyVelocity = leanVelocity = 0;
  time = now; lastShot = -1; Shots = 0;
 }
 public void Advance(double now) {
  float dt = (float)(now - time);
  if (time < 0 || dt < 0 || dt > .25f) { Reset(now); return; }
  if (dt == 0) return;
  ElasticSignal52.Spring(ref Kick, ref kickVelocity, 0, 32, .67f, dt);
  ElasticSignal52.Spring(ref Rise, ref riseVelocity, 0, 27, .62f, dt);
  ElasticSignal52.Spring(ref Body, ref bodyVelocity, 0, 20, .68f, dt);
  ElasticSignal52.Spring(ref Lean, ref leanVelocity, 0, 18, .64f, dt);
  Limit(ref Kick, ref kickVelocity, .17f);
  Limit(ref Rise, ref riseVelocity, 12);
  Limit(ref Body, ref bodyVelocity, .03f);
  Limit(ref Lean, ref leanVelocity, 7.5f);
  time = now;
 }
 static void Limit(ref float value, ref float velocity, float bound) {
  if (value > bound) { value = bound; velocity = Math.Min(velocity, 0); }
  else if (value < -bound) { value = -bound; velocity = Math.Max(velocity, 0); }
 }
 public bool Shot(int tick, double now, float travel, float rise, float load) {
  Advance(now);
  if (tick <= lastShot) return false;
  lastShot = tick; Shots++;
  // Velocity impulses preserve the return stroke during bursts.
  kickVelocity = Math.Clamp(kickVelocity + travel * 64, -8, 8);
  riseVelocity = Math.Clamp(riseVelocity + rise * 54, -600, 600);
  bodyVelocity = Math.Clamp(bodyVelocity + load * 40, -1.6f, 1.6f);
  leanVelocity = Math.Clamp(leanVelocity + load * 5000, -180, 180);
  return true;
 }
}
