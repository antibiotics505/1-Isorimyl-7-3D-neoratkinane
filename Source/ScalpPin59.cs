using System.Numerics;

namespace RatkinFacePlaybackTest;

// All values are in canonical FPL1 head-local units. A pin is a rigid accessory,
// mounted to a measured point on the skull with clearance for the scalp cap.
sealed class ScalpPin59 {
 public float[] sourceContact{get;set;}
 public float[] skullContact{get;set;}
 public float[] outward{get;set;}
 public float clearance{get;set;}

 static Vector3 Vector(float[] a)=>new(a[0],a[1],a[2]);
 static bool Coordinate(float[] a)=>a?.Length==3&&a.All(float.IsFinite);

 public Vector3 Translation(){
  if(!Coordinate(sourceContact)||!Coordinate(skullContact)||!Coordinate(outward)||
     !float.IsFinite(clearance)||clearance<0||clearance>.075f)
   throw new InvalidDataException("Invalid scalp pin coordinates or clearance");
  var source=Vector(sourceContact);var skull=Vector(skullContact);var direction=Vector(outward);
  if(MathF.Abs(direction.LengthSquared()-1)>.002f||MathF.Abs(skull.X)<.015f||
     source.X*skull.X<=0||direction.X*skull.X<=0)
   throw new InvalidDataException("Scalp pin is on the wrong side or has a non-unit normal");
  var delta=skull+direction*clearance-source;
  if(delta.LengthSquared()>.16f*.16f)
   throw new InvalidDataException("Scalp pin is outside the authored head region");
  return delta;
 }
}
