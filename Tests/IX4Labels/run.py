"""Repaint map labels using the selected checkout's Harmony hooks and layout code."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
repo = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / "EmoteEpisodes"))
from run import block

source = (repo / "Source/EmoteComposite.cs").read_text(encoding="utf-8")
declarations = (
    "static void SyncMap(", "static void ChangeMap(", "static void BeginPawnLabels(",
    "static void EnterIsoNameplate(", "static void RecordPawnLabel(", "static Rect IsoNameplateInk(", "static void ShiftIsoNameplate(",
    "static void ShiftExternalBubble(", "static void RecordExternalBubble(", "static float PlaceOverlayRow(",
    "static float PawnLabelDisplacement(", "static float SeparatePawnLabel(", "static float SeparateReactionLabel(",
    "sealed class CarryNameplateAnchor", "internal static bool TryDrawNativeChat(",
)
parts = [block(source, name) for name in declarations]
parts.append(source[source.index("static bool overflow"):source.index("    const int LoadClip")])
for expression in ("static void EndPawnLabels(", "static void LeaveIsoNameplate(", "static bool Track =>", "static bool ExternalBubbleLayout =>"):
    parts.extend(line for line in source.splitlines() if expression in line)
if "static void SyncLabelMap(" in source:
    parts.append(block(source, "static void SyncLabelMap("))
    start = source.index("static bool CapturingLabel(")
    parts.append(source[start:source.index(";", start) + 1])

with TemporaryDirectory(prefix="ix4-map-labels-") as temp:
    out = Path(temp)
    (out / "Layout.cs").write_text("using System.Reflection;\nstatic partial class EmoteComposite {\n"
                                  + "\n".join(parts) + "\n}", encoding="utf-8")
    shutil.copyfile(here / "Program.cs", out / "Program.cs")
    shutil.copyfile(here.parent / "EmoteEpisodes/Regression.csproj", out / "Regression.csproj")
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", temp, "--", *sys.argv[2:]]).returncode)
