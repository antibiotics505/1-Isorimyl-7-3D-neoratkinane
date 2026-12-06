using HarmonyLib;
using RatkinFacePlaybackTest;
using Verse;

int failures = 0;
void Check(string name, bool passes) {
    Console.WriteLine($"{(passes ? "PASS" : "FAIL")} {name}");
    if (!passes) failures++;
}
var pawn = new Pawn { def = new() { defName = "Ratkin" } };
var set = pawn.health.hediffSet;
UnsupportedParts.Install(new Harmony());
static Hediff_MissingPart Loss(string category, string sourceLabel, string displayLabel) => new() {
    Part = new() { def = new() { defName = category }, untranslatedCustomLabel = sourceLabel, customLabel = displayLabel }
};
var eye = Loss("Eye", "right eye", "右眼");
var hand = Loss("Hand", "left hand", "左手");
set.hediffs.AddRange([eye, hand]);
bool RightEyeAndLeftHand() {
    int bits = UnsupportedParts.For(pawn);
    return bits == 9 && UnsupportedParts.HideEye(bits, "Iris_Module_R") && !UnsupportedParts.HideEye(bits, "Eye_Sclera_L");
}
Check("first query uses the original part names with localized display labels", RightEyeAndLeftHand());
eye.Part.customLabel = "오른쪽 눈";
hand.Part.customLabel = "왼손";
Check("display language change preserves the visible side on the existing health set", RightEyeAndLeftHand());
set.DirtyCache();
Check("health invalidation resolves the same sides from the original names", RightEyeAndLeftHand());
var fresh = new HediffSet();
fresh.hediffs.AddRange([eye, hand]);
pawn.health.hediffSet = fresh;
Check("first query of a new health set in the changed language preserves the sides", RightEyeAndLeftHand());
fresh.hediffs.Clear();
fresh.hediffs.Add(Loss("Hand", null, "right hand"));
fresh.DirtyCache();
Check("an original English custom label still works without an untranslated copy", UnsupportedParts.For(pawn) == 2);
fresh.hediffs.Clear();
fresh.hediffs.Add(Loss("Eye", null, null));
fresh.DirtyCache();
int unlabeled = UnsupportedParts.For(pawn);
Check("a record without either side label suppresses neither natural eye",
    !UnsupportedParts.HideEye(unlabeled, "Iris_Module_L") && !UnsupportedParts.HideEye(unlabeled, "Iris_Module_R"));
return failures == 0 ? 0 : 1;
