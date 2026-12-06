using HarmonyLib;
using RatkinFacePlaybackTest;
using Verse;

int failures = 0;
void Check(string name, bool passes) {
    Console.WriteLine($"{(passes ? "PASS" : "FAIL")} {name}");
    if (!passes) failures++;
}
static BodyPartRecord Part(string def, string label) =>
    new() { def = new() { defName = def }, untranslatedCustomLabel = label, customLabel = "translated label" };

var pawn = new Pawn { def = new() { defName = "Ratkin" } };
var set = pawn.health.hediffSet;
UnsupportedParts.Install(new Harmony());
var loss = new Hediff_MissingPart { Part = Part("Shoulder", "right shoulder") };
var eye = new Hediff_MissingPart { Part = Part("Eye", "left eye") };
set.hediffs.AddRange([loss, eye]);
int bits = UnsupportedParts.For(pawn);
Check("first draw with an absent shoulder suppresses only its hand", (bits & 3) == 2);
Check("absent eye suppresses its sclera and iris",
    UnsupportedParts.HideEye(bits, "Eye_Sclera_L") && UnsupportedParts.HideEye(bits, "Iris_Module_L"));
Check("other eye and unrelated face mesh remain visible",
    !UnsupportedParts.HideEye(bits, "Eye_Sclera_R") && !UnsupportedParts.HideEye(bits, "Brow_Module_L"));

set.hediffs.Remove(loss);
set.hediffs.Remove(eye);
set.hediffs.Add(new Hediff { Part = Part("Hand", "right hand") });
set.hediffs.Add(new Hediff_MissingPart { Part = Part("Finger", "left finger") });
set.DirtyCache();
Check("restored hand and eye are visible despite unrelated injuries", UnsupportedParts.For(pawn) == 0);

set.hediffs.Add(new Hediff_AddedPart { Part = Part("Arm", "left arm") });
set.DirtyCache();
Check("existing artificial arm policy remains in force", UnsupportedParts.For(pawn) == 1);
set.hediffs.Add(new Hediff_MissingPart { Part = Part("Hand", "right hand") });
set.DirtyCache();
Check("new loss combines with an existing prosthesis on the next draw", UnsupportedParts.For(pawn) == 3);
var other = new Pawn { def = new() { defName = "Other" } };
other.health.hediffSet.hediffs.Add(eye);
Check("another race keeps its own rendering policy", UnsupportedParts.For(other) == 0);
return failures == 0 ? 0 : 1;
