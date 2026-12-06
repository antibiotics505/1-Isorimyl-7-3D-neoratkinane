using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

internal static class FaceSelfShadowOwners{
 // Provisional assembly default: no global setting mutation. 0=stock,
 // 1=original + remove gains only, 2=original + exact self-only filter,
 // 3=combined. The QA observer selects modes in its isolated process.
 public static int Mode=2;
 const int Capacity=32;
 static readonly Dictionary<int,int> Owners=new(Capacity);
 static int frame=-1,current;
 internal readonly struct Scope(int before):IDisposable {
  public void Dispose(){current=before;}
 }
 internal static Scope Enter(Pawn pawn){
  var before=current;
  current=0;
  if((Mode&2)==0||pawn==null)return new Scope(before);
  var n=Time.frameCount;
  if(frame!=n){Owners.Clear();frame=n;}
  if(Owners.TryGetValue(pawn.thingIDNumber,out var owner))current=owner;
  else if(Owners.Count<Capacity){current=Owners.Count+1;Owners.Add(pawn.thingIDNumber,current);}
  return new Scope(before);
 }
 internal static Vector4 Pack(Vector4 elastic){
  // Preserve XYZ and the existing boolean response at W>=.5. Exact
  // IEEE fractions stay below .375, even with all 32 visible owner slots.
  elastic.w=(elastic.w>=.5f?1:0)+(current+64*(Mode&1))/256f;
  return elastic;
 }
}
