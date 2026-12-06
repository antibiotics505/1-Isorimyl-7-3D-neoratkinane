"""Replay the registered figure hook and the deferred native equipment hooks on one frame."""
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
src = repo / "Source"
playback = (src / "Playback.cs").read_text()
gear = (src / "WeaponEquipment59.cs").read_text()
modern = (src / "WeaponEquippedHost59.cs").read_text()

def between(source, first, after):
    i = source.index(first)
    return source[i:source.index(after, i + len(first))]

# Keep the real eligibility gate, f.Hide call, and dispatch even when drawing declines
# or faults. Native geometry/registration and the pixel renderer are host substitutes.
entry = between(playback, " static void DrawOwnedFigure(", "   using var ownedShadow")
# End the equipment probe at native body takeover, before publishing a sleeper pose.
takeover = between(playback, "   f.Hide(", "   DisplayScale54.MarkDraw")
entry += takeover.split("   if(f.Lying&&recorded)BedRest.PublishPatientBody(",1)[0]
entry += "   SubmitBody(f);\n" + playback[playback.rindex('  }catch(Exception e){AssetCompatibility.Fault("figure"'):]
observation = between(gear, " internal static void ObserveTakenOverFigure(", " static EquipmentGrip? Grip(")
eligibility = between(gear, " static State Pose(", "  var asset=ForWeapon")
submit = " static EquipmentVisualPart SubmitFigureParts("
legacy = between(gear, submit if submit in gear else " static bool NativePrefix(", " static void ConfigurePartDrawing(")
surface_install = " static bool InstallSurfaceWitness("
witness = between(modern, " static void EquippedEnter(", surface_install if surface_install in modern else
                  " static IEnumerable<CodeInstruction> ObserveSurfaceSubmission(")
aim = between(modern, " static EquipmentSubmissionReceipt EquippedSubmit(", " static void EquippedRest(")
receipts = modern[modern.index("[Flags]\ninternal enum EquipmentVisualPart"):]

with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    (out / "Figure.cs").write_text("static partial class PlaybackMod {\n" + entry)
    pass_file = src / "WeaponFigurePass59.cs"
    context = ""
    if pass_file.exists():
        context = pass_file.read_text().split("public static partial class WeaponEquipment59 {",1)[1].rsplit("}",1)[0]
    palm = between(modern," internal static void ObserveDrawnRightHand(", " static void InstallNativeGripBridge(")
    slab = between(modern," static bool DrawSlabAtRecoveredGrip(", " static void EquippedEnter(")
    (out / "Gear.cs").write_text("static partial class WeaponEquipment59 {\n" + context + palm + slab + observation + eligibility +
        "return Sample(p,item);\n}\n" + legacy + witness + aim + "\n}\n" + receipts)
    for host in ("Host.cs","ScopeHost.cs"):
        shutil.copyfile(here / host, out / host)
    program = "DrawScope.cs" if "--scope" in sys.argv[2:] else "Program.cs"
    shutil.copyfile(here / program, out / "Program.cs")
    shutil.copyfile(here.parent / "DailyHands/test.csproj", out / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp,
                             "-p:NuGetAudit=false", "-p:DefineConstants="+("EQUIPMENT_FIGURE_PASS" if pass_file.exists() else "")]).returncode)
