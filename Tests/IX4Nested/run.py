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
entry += between(playback, "   f.Hide(", "   DisplayScale54.MarkDraw")
entry += "   SubmitBody(f);\n" + playback[playback.rindex('  }catch(Exception e){AssetCompatibility.Fault("figure"'):]
observation = between(gear, " internal static void ObserveTakenOverFigure(", " static EquipmentGrip? Grip(")
eligibility = between(gear, " static State Pose(", "  var asset=ForWeapon")
legacy = between(gear, " static bool NativePrefix(", " static void ConfigurePartDrawing(")
end = " static bool InstallSurfaceWitness(" if " static bool InstallSurfaceWitness(" in modern else " static IEnumerable<CodeInstruction> ObserveSurfaceSubmission("
witness = between(modern, " static void EquippedEnter(", end)
aim = between(modern, " static EquipmentSubmissionReceipt EquippedSubmit(", " static void EquippedRest(")
receipts = modern[modern.index("[Flags]\ninternal enum EquipmentVisualPart"):]

with tempfile.TemporaryDirectory() as tmp:
    out = Path(tmp)
    (out / "Figure.cs").write_text("static partial class PlaybackMod {\n" + entry)
    (out / "Gear.cs").write_text("static partial class WeaponEquipment59 {\n" + observation + eligibility +
        "return Sample(p,item);\n}\n" + legacy + witness + aim + "\n}\n" + receipts)
    for name in ("Host.cs", "Program.cs"):
        shutil.copyfile(here / name, out / name)
    shutil.copyfile(here.parent / "DailyHands/test.csproj", out / "Test.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", tmp,
                             "-p:NuGetAudit=false"]).returncode)
