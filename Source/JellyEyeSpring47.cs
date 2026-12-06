namespace RatkinFacePlaybackTest;

// Iris closure still follows measured physical cover. A previously covered
// iris can ring only after it is uncovered (first release frame starts at 1).
// The glint has a separate lag channel, regardless of the iris rebound.
internal struct JellyEyeSpring47 {
 internal float Position,GlossFollow,ReleaseAge;
 internal bool HadCover,Releasing;
 internal void Reset(){Position=GlossFollow=1;ReleaseAge=0;HadCover=Releasing=false;}
 internal void Step(float coverage,bool hidden,bool allowRelease,float seconds){
  float baseHeight=1f-Math.Clamp(coverage,0,1)*.19f;
  Position=baseHeight;
  if(seconds>.12f){ReleaseAge=0;HadCover=false;Releasing=false;GlossFollow=baseHeight;}
  bool blocked=hidden||coverage>0;
  if(blocked){HadCover=true;Releasing=false;ReleaseAge=0;}
  else if(allowRelease&&HadCover){HadCover=false;Releasing=true;ReleaseAge=0;}
  else if(!allowRelease){HadCover=Releasing=false;ReleaseAge=0;}
  else if(Releasing){ReleaseAge+=Math.Max(0,seconds);if(ReleaseAge>=.207f)Releasing=false;}
  if(Releasing)Position=1f+.143f*MathF.Exp(-16f*ReleaseAge)*MathF.Sin(48f*ReleaseAge);
  if(seconds>0&&seconds<=.12f)GlossFollow+=(Position-GlossFollow)*(1-MathF.Exp(-15f*seconds));
 }
 internal float Scale=>Math.Clamp(Position,.81f,1.095f);
 internal float GlossDrag=>Math.Clamp(GlossFollow-Position,-.15f,.15f);
}
