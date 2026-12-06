"""Run the selected checkout's queue, compositor and budget with an instrumented graphics host."""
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

with TemporaryDirectory(prefix="composite-refresh-") as tmp:
    out = Path(tmp)
    source = (repo / "Source/EmoteComposite.cs").read_text(encoding="utf-8")
    parts = [block(source, declaration) for declaration in (
        "sealed class Slot", "sealed class CarryNameplateAnchor", "internal static void Queue(", "static void Composite(",
        "static void Enter(", "static void Capture(", "static void Submit(", "static void SyncMap(", "static void ChangeMap(")]
    if "static void SyncLabelMap(" in source:
        parts.append(block(source, "static void SyncLabelMap("))
        parts.append("static Map pawnLabelMap;")
    parts.append(next(line for line in source.splitlines() if "record struct Surface(" in line))
    if "readonly record struct CompositeInputs(" in source:
        start = source.index("readonly record struct CompositeInputs(")
        parts.append(source[start:source.index("static CompositeInputs lastComposite;",start)+len("static CompositeInputs lastComposite;")])
    (out / "Compositor.cs").write_text(
        "using RimWorld; using UnityEngine; using Verse; namespace RatkinFacePlaybackTest;\n"
        "static partial class EmoteComposite {\n" + "\n".join(parts) + "\n}", encoding="utf-8")
    shutil.copyfile(repo / "Source/EmoteBudget.cs", out / "EmoteBudget.cs")
    shutil.copyfile(here.parent / "EmoteEpisodes/Regression.csproj", out / "Regression.csproj")
    proof = "DepthProof.cs" if sys.argv[2:] == ["--depth"] else "Proof.cs"
    for file in ("Host.cs", proof):
        shutil.copyfile(here / file, out / file)
    sys.exit(subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", str(out / "Regression.csproj")]).returncode)
